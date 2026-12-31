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
}
