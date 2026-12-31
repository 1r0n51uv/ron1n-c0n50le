namespace C0n50le.Core.Input;

/// <summary>What is in front while the home isn't.</summary>
public enum FrontWindow
{
    /// <summary>Nothing, or a window that is hidden or minimized: usual right after signing in.</summary>
    None,
    /// <summary>The desktop or the taskbar.</summary>
    Shell,
    /// <summary>A window that lies entirely behind the home.</summary>
    BehindHome,
    /// <summary>A window the user can see: over the home, or on another screen.</summary>
    InUse
}

/// <summary>
/// When the home may take the foreground by itself. Windows can refuse it at sign-in: the home is then on screen but
/// not active, and the controller seems dead. It may only be claimed when nobody else is losing it.
/// </summary>
public static class ForegroundClaim
{
    /// <summary>How often, and how many times, it is tried again after the home was shown.</summary>
    public static readonly TimeSpan RetryEvery = TimeSpan.FromMilliseconds(300);
    public const int Retries = 20;

    /// <summary>The least time between two claims made by pressing the controller.</summary>
    public static readonly TimeSpan PressEvery = TimeSpan.FromSeconds(1);

    public static bool Allowed(bool homeOnTop, bool gameRunning, FrontWindow front) =>
        homeOnTop && !gameRunning && front != FrontWindow.InUse;
}
