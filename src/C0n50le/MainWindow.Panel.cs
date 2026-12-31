using System.Diagnostics;
using C0n50le.Core.Library;
using C0n50le.Core.Localization;
using C0n50le.Core.Widgets;
using C0n50le.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace C0n50le;

/// <summary>The time played, counted while a game runs, and the home panel that shows it.</summary>
public sealed partial class MainWindow
{
    private static readonly TimeSpan PlaytimeSave = TimeSpan.FromMinutes(1);
    private readonly PlayClock _playClock = new(TimeProvider.System);
    private readonly SemaphoreSlim _panelGate = new(1, 1);
    private TimeSpan _unsavedPlaytime;
    private DispatcherQueueTimer? _panelTimer;
    private bool? _panelReached;
    private static readonly SolidColorBrush PanelConnected = new(Windows.UI.Color.FromArgb(0xFF, 0x18, 0xBC, 0xF2));

    private string PlaytimeLabel(Game game) => Playtime.Label(_prefs.PlaytimeOf(game));

    /// <summary>Called at every session poll. Saved once a minute, so a crash loses little.</summary>
    private void CountPlaytime(GameSession session)
    {
        var played = _playClock.Tick(session.HasGame);
        if (played <= TimeSpan.Zero) return;
        _prefs.AddPlaytime(session.Game, played);
        _unsavedPlaytime += played;
        if (_unsavedPlaytime >= PlaytimeSave) SavePlaytime();
    }

    private void SavePlaytime()
    {
        if (_unsavedPlaytime <= TimeSpan.Zero) return;
        _unsavedPlaytime = TimeSpan.Zero;
        Save();
    }

    /// <summary>Home Assistant takes a console silent for three minutes as off, so it hears from us every minute.</summary>
    private void StartPanel()
    {
        _panelTimer = DispatcherQueue.CreateTimer();
        _panelTimer.Interval = TimeSpan.FromMinutes(1);
        _panelTimer.Tick += (_, _) => _ = SendPanelAsync();
        _panelTimer.Start();
        _ = SendPanelAsync();
        _shutdownTimer = DispatcherQueue.CreateTimer();
        _shutdownTimer.Interval = ShutdownPoll;
        _shutdownTimer.Tick += (_, _) => _ = CheckRemoteShutdownAsync();
        _shutdownTimer.Start();
        _ = CheckRemoteShutdownAsync();
    }

    private async Task<bool> SendPanelAsync()
    {
        if (_prefs.PanelUrl.Length == 0 || _exiting) return false;
        // One at a time, each with the state of the moment it leaves, so an old one never lands last.
        await _panelGate.WaitAsync();
        try
        {
            if (_prefs.PanelUrl.Length == 0 || _exiting) return false;
            await HomePanel.SendAsync(WidgetHttp, _prefs.PanelUrl, HomePanel.Build(_prefs, _games, _session?.Game), CancellationToken.None);
            if (_panelReached != true) AppLog.Write("Pannello di casa: collegato");
            _panelReached = true;
            RefreshPanelStatus();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            if (_panelReached != false) AppLog.Write($"Pannello di casa: non risponde ({(ex as HttpRequestException)?.StatusCode?.ToString() ?? ex.GetType().Name})");
            _panelReached = false;
            RefreshPanelStatus();
            return false;
        }
        finally { _panelGate.Release(); }
    }

    /// <summary>The Home Assistant icon in the app bar: hidden until the first answer, or when no address is set.</summary>
    private void RefreshPanelStatus()
    {
        if (_prefs.PanelUrl.Length == 0 || _panelReached is not { } reached)
        {
            PanelStatus.Visibility = Visibility.Collapsed;
            return;
        }
        PanelStatusIcon.Foreground = reached ? PanelConnected : (Brush)Application.Current.Resources["TextSecondaryBrush"];
        PanelStatus.Opacity = reached ? 1 : 0.45;
        var text = Strings.Get(reached ? "PanelReached" : "PanelUnreachable");
        AutomationProperties.SetName(PanelStatusIcon, text);
        ToolTipService.SetToolTip(PanelStatus, text);
        PanelStatus.Visibility = Visibility.Visible;
    }

    /// <summary>On exit the panel is told at once; the wait is short because the window is closing.</summary>
    private void ClosePanel()
    {
        _panelTimer?.Stop();
        _shutdownTimer?.Stop();
        _shutdownCountdown?.Stop();
        if (_prefs.PanelUrl.Length == 0) return;
        var url = _prefs.PanelUrl;
        var report = HomePanel.Build(_prefs, _games, running: null, closed: true);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try { Task.Run(() => HomePanel.SendAsync(WidgetHttp, url, report, limit.Token)).Wait(TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { }
    }

    private void PanelRow()
    {
        var host = Uri.TryCreate(_prefs.PanelUrl, UriKind.Absolute, out var address) ? address.Host : Strings.Get("NotSet");
        ActionRow("HomePanel", "HomePanelBody", host, async () =>
        {
            var fields = new StackPanel { Spacing = 14 };
            var field = Field(fields, Strings.Get("FieldPanelUrl"), _prefs.PanelUrl);
            if (await AlertAsync(Strings.Get("HomePanel"), Strings.Get("HomePanelBody"), fields, Strings.Get("Save"), Strings.Get("Cancel")) != 0) return;
            var url = field.Text.Trim();
            if (url.Length > 0 && !HomePanel.IsValidUrl(url)) { ShowToast(Strings.Get("InvalidPanel")); return; }
            _prefs.PanelUrl = url;
            _panelReached = null;
            RefreshPanelStatus();
            Save();
            Rerender();
            if (url.Length > 0) ShowToast(Strings.Get(await SendPanelAsync() ? "PanelReached" : "PanelUnreachable"));
        });
    }

    // ───────── The PC's power button on the panel ─────────

    private static readonly TimeSpan ShutdownPoll = TimeSpan.FromSeconds(5);
    /// <summary>The time Windows gives before shutting down: enough to cancel it from the PC.</summary>
    private const int ShutdownDelaySeconds = 30;
    private readonly ShutdownWatch _shutdownWatch = new();
    private DispatcherQueueTimer? _shutdownTimer, _shutdownCountdown;
    private bool _shutdownChecking;
    /// <summary>What went wrong at the last reading; null when it worked, "" before the first.</summary>
    private string? _shutdownProblem = "";

    private bool RemoteShutdownReady => _prefs.PanelToken.Length > 0 && HomeShutdown.StateUrl(_prefs.PanelUrl, _prefs.PanelShutdownEntity) is not null;

    /// <summary>Reads the button on Home Assistant; a new press starts the shutdown.</summary>
    private async Task CheckRemoteShutdownAsync()
    {
        if (_shutdownChecking || _exiting || _shutdownCountdown?.IsRunning == true || !RemoteShutdownReady) return;
        _shutdownChecking = true;
        try
        {
            var url = HomeShutdown.StateUrl(_prefs.PanelUrl, _prefs.PanelShutdownEntity)!;
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            var pressed = await HomeShutdown.ReadAsync(WidgetHttp, url, _prefs.PanelToken, limit.Token);
            ReportShutdownProblem(null);
            if (_exiting || !_shutdownWatch.IsNewPress(pressed, DateTimeOffset.UtcNow)) return;
            BeginRemoteShutdown();
        }
        catch (HttpRequestException ex)
        {
            ReportShutdownProblem(ex.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized => "token non valido",
                System.Net.HttpStatusCode.NotFound => $"pulsante {_prefs.PanelShutdownEntity} non trovato",
                { } code => $"risposta {(int)code}",
                null => "Home Assistant non risponde"
            });
        }
        catch (Exception ex) when (ex is TaskCanceledException or System.Text.Json.JsonException)
        {
            ReportShutdownProblem(ex is TaskCanceledException ? "Home Assistant non risponde" : "risposta non leggibile");
        }
        finally { _shutdownChecking = false; }
    }

    /// <summary>Writes in the log when the button stops or starts working, not at every reading.</summary>
    private void ReportShutdownProblem(string? problem)
    {
        if (problem == _shutdownProblem) return;
        AppLog.Write(problem is null ? "Spegnimento da Home Assistant: pronto" : $"Spegnimento da Home Assistant: {problem}");
        _shutdownProblem = problem;
    }

    /// <summary>
    /// The press was confirmed on Home Assistant: Windows shuts down in 30 seconds, with its own notice on screen. The home,
    /// if it is in front, offers to cancel or to shut down at once; meanwhile the playtime is saved, and just before the
    /// end c0n50le quits, so the panel hears "off" and a muted game's sound is given back.
    /// </summary>
    private async void BeginRemoteShutdown()
    {
        AppLog.Write("Spegnimento richiesto da Home Assistant");
        SavePlaytime();
        Save();
        if (!RunShutdownCommand($"/s /t {ShutdownDelaySeconds} /c \"{Strings.Get("RemoteShutdownNotice")}\"")) return;
        _shutdownCountdown ??= CreateShutdownCountdown();
        _shutdownCountdown.Start();
        if (!AppWindow.IsVisible || !IsForeground) return;
        _nextAlertTones = new() { [0] = "TvCancelButton", [1] = "TvDangerButton" };
        var choice = await AlertAsync(Strings.Get("RemoteShutdownTitle"), Strings.Format("RemoteShutdownCountdown", ShutdownDelaySeconds), null,
            Strings.Get("CancelShutdown"), Strings.Get("ShutdownNow"));
        if (_exiting || _shutdownCountdown?.IsRunning != true) return;
        if (choice == 1)
        {
            _shutdownCountdown.Stop();
            RunShutdownCommand("/a");
            ShutdownPc();
            return;
        }
        // Cancel, or B / Esc: nobody wants it off while sitting in front of it.
        _shutdownCountdown.Stop();
        if (RunShutdownCommand("/a"))
        {
            AppLog.Write("Spegnimento da Home Assistant annullato dal PC");
            ShowToast(Strings.Get("RemoteShutdownCancelled"));
        }
    }

    private DispatcherQueueTimer CreateShutdownCountdown()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(ShutdownDelaySeconds - 5);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => ExitApp();
        return timer;
    }

    private static bool RunShutdownCommand(string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("shutdown.exe", arguments) { UseShellExecute = false, CreateNoWindow = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            AppLog.Write($"Spegnimento non riuscito: {ex.Message}");
            return false;
        }
    }

    private void RemoteShutdownRow()
    {
        var value = _prefs.PanelToken.Length == 0 ? Strings.Get("NotSet") : _prefs.PanelShutdownEntity;
        ActionRow("RemoteShutdown", "RemoteShutdownBody", value, async () =>
        {
            if (_prefs.PanelUrl.Length == 0) { ShowToast(Strings.Get("RemoteShutdownNeedsPanel")); return; }
            var fields = new StackPanel { Spacing = 14 };
            var token = Field(fields, Strings.Get("FieldPanelToken"), _prefs.PanelToken);
            var entity = Field(fields, Strings.Get("FieldShutdownEntity"), _prefs.PanelShutdownEntity);
            if (await AlertAsync(Strings.Get("RemoteShutdown"), Strings.Get("RemoteShutdownHelp"), fields, Strings.Get("Save"), Strings.Get("Cancel")) != 0) return;
            var name = entity.Text.Trim();
            if (name.Length > 0 && !HomeShutdown.IsValidEntity(name)) { ShowToast(Strings.Get("InvalidShutdownEntity")); return; }
            _prefs.PanelToken = token.Text.Trim();
            _prefs.PanelShutdownEntity = name.Length > 0 ? name : HomeShutdown.DefaultEntity;
            _shutdownWatch.Reset();
            _shutdownProblem = "";
            Save();
            Rerender();
            if (_prefs.PanelToken.Length > 0) await CheckRemoteShutdownAsync();
        });
    }
}
