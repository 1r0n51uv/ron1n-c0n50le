using System.Diagnostics;
using Microsoft.UI.Dispatching;

namespace C0n50le.Services;

/// <summary>Writes in the log when the interface stops answering, and for how long, so a freeze leaves a trace.</summary>
internal static class UiWatchdog
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(4), Every = TimeSpan.FromSeconds(2);

    public static void Start(DispatcherQueue queue) =>
        new Thread(() =>
        {
            while (true)
            {
                var answered = new ManualResetEventSlim();
                var watch = Stopwatch.StartNew();
                if (!queue.TryEnqueue(answered.Set)) return;
                if (!answered.Wait(Limit))
                {
                    AppLog.Write($"Interfaccia bloccata da oltre {Limit.TotalSeconds:0} s");
                    answered.Wait();
                    AppLog.Write($"Interfaccia di nuovo attiva dopo {watch.Elapsed.TotalSeconds:0} s");
                }
                Thread.Sleep(Every);
            }
        }) { IsBackground = true, Name = "UI watchdog" }.Start();
}
