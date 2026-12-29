namespace C0n50le.Core.Startup;

/// <summary>
/// One c0n50le at a time. The lock belongs to the thread that took it and Windows frees it only when the process is
/// really gone, however it ends; a closed window is not enough. A start that finds it taken asks the running one to
/// come forward, or, when that one is leaving, waits for its end. When in doubt it gives up: never two.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultName = @"Local\c0n50le";
    private readonly Mutex _lock;
    private readonly EventWaitHandle _show;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex taken, EventWaitHandle show) => (_lock, _show) = (taken, show);

    /// <summary>
    /// Null when another one is running (and was asked to show). Call it on the main thread, which has to outlive
    /// everything else. <paramref name="beforeShow"/> runs just before the running one is asked to show.
    /// </summary>
    public static SingleInstance? Enter(string name, TimeSpan patience, Action? beforeShow = null)
    {
        var deadline = DateTime.UtcNow + patience;
        Mutex mutex;
        try { mutex = new Mutex(false, name); }
        // Running as administrator, out of reach of this one.
        catch (UnauthorizedAccessException) { return null; }
        while (true)
        {
            var taken = Take(mutex, TimeSpan.FromMilliseconds(100));
            // Up to 0.4.0 the lock was never owned: its signal still tells it is running.
            if (AskToShow(name, beforeShow))
            {
                if (taken) mutex.ReleaseMutex();
                mutex.Dispose();
                return null;
            }
            if (taken) return new SingleInstance(mutex, new EventWaitHandle(false, EventResetMode.AutoReset, ShowName(name)));
            if (DateTime.UtcNow < deadline) continue;
            mutex.Dispose();
            return null;
        }
    }

    /// <summary>Calls back, on another thread, each time another start asks this one to show.</summary>
    public void OnShow(Action show) =>
        _wait ??= ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, false);

    /// <summary>From here on a new start waits for this process to end instead of asking a closing window to show.</summary>
    public void Leaving()
    {
        _wait?.Unregister(null);
        _show.Dispose();
    }

    /// <summary>Frees the lock; the app never calls it, the end of its process does.</summary>
    public void Dispose()
    {
        Leaving();
        _lock.ReleaseMutex();
        _lock.Dispose();
    }

    private static string ShowName(string name) => name + ".Show";

    private static bool Take(Mutex mutex, TimeSpan wait)
    {
        try { return mutex.WaitOne(wait); }
        // The previous one ended without letting go, as it always does: it is ours now.
        catch (AbandonedMutexException) { return true; }
    }

    private static bool AskToShow(string name, Action? beforeShow)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(ShowName(name), out var show)) return false;
            using (show)
            {
                beforeShow?.Invoke();
                show.Set();
            }
            return true;
        }
        catch (UnauthorizedAccessException) { return true; }
    }
}
