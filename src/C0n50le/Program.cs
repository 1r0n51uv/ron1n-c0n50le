using System.Runtime.InteropServices;
using C0n50le.Core.Startup;
using C0n50le.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace C0n50le;

/// <summary>The entry point, in place of the generated one: another start stops here, before any window or interface.</summary>
public static class Program
{
    /// <summary>Longer than <see cref="ExitDeadline"/>, so a start during an exit always finds its place free.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan ExitDeadline = TimeSpan.FromSeconds(15);
    private static SingleInstance? _instance;

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);

    [STAThread]
    private static void Main()
    {
        const int anyProcess = -1;
        // Only the start the user made may pass the foreground on, or Windows would just flash the taskbar.
        _instance = SingleInstance.Enter(SingleInstance.DefaultName, Patience, () => AllowSetForegroundWindow(anyProcess));
        if (_instance is null) return;
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
        Environment.Exit(0);
    }

    public static void OnShow(Action show) => _instance?.OnShow(show);

    /// <summary>
    /// The app is closing: whatever is still running after the deadline is ended with it, or an invisible c0n50le would
    /// keep the next one from opening.
    /// </summary>
    public static void Leaving()
    {
        _instance?.Leaving();
        new Thread(() =>
        {
            Thread.Sleep(ExitDeadline);
            AppLog.Write("Chiusura forzata: il processo non terminava");
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }) { IsBackground = true, Name = "Exit deadline" }.Start();
    }
}
