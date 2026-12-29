using C0n50le.Services;
using Microsoft.UI.Xaml;

namespace C0n50le;

/// <summary>
/// "--tray" starts hidden in the notification area; "--startup" (the Run entry) follows System → Start. A second start
/// never gets here: see <see cref="Program"/>.
/// </summary>
public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        UnhandledException += (_, args) => AppLog.Write("Errore: " + args.Exception);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var arguments = Environment.GetCommandLineArgs().Skip(1).ToArray();
        var start = arguments.Contains(StartupRegistration.TrayArgument, StringComparer.OrdinalIgnoreCase) ? StartMode.Tray
            : arguments.Contains("--startup", StringComparer.OrdinalIgnoreCase) ? StartMode.Startup : StartMode.Normal;
        var window = _window = new MainWindow(start);
        Program.OnShow(() => window.DispatcherQueue.TryEnqueue(() => window.ShowHome()));
        window.Start();
    }
}

public enum StartMode
{
    /// <summary>Opened by the user: the home shows.</summary>
    Normal,
    /// <summary>Opened at sign-in: full screen or tray, as chosen in System → Start.</summary>
    Startup,
    /// <summary>Hidden in the notification area.</summary>
    Tray
}
