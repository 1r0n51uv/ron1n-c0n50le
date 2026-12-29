using C0n50le.Core.Startup;
using C0n50le.Core.Updates;

namespace C0n50le.Tests;

/// <summary>Named signals exist only on Windows, where CI runs these. Each "process" is a thread: the lock belongs to one.</summary>
public class SingleInstanceTests
{
    private readonly string _name = @"Local\c0n50le.test." + Guid.NewGuid().ToString("N");
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300), Long = TimeSpan.FromSeconds(20);

    private static T Elsewhere<T>(Func<T> start)
    {
        T result = default!;
        var thread = new Thread(() => result = start());
        thread.Start();
        thread.Join();
        return result;
    }

    [Fact]
    public void A_second_start_asks_the_first_to_show()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var first = SingleInstance.Enter(_name, Short);
        Assert.NotNull(first);
        using var shown = new ManualResetEventSlim();
        first.OnShow(shown.Set);
        var asked = false;
        Assert.True(Elsewhere(() => SingleInstance.Enter(_name, Short, () => asked = true) is null));
        Assert.True(asked);
        Assert.True(shown.Wait(Long));
    }

    [Fact]
    public void While_the_first_is_leaving_a_start_waits_and_gives_up_rather_than_be_the_second()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var first = SingleInstance.Enter(_name, Short)!;
        first.Leaving();
        Assert.True(Elsewhere(() => SingleInstance.Enter(_name, Short) is null));
    }

    [Fact]
    public void Once_the_first_is_gone_the_waiting_start_takes_its_place()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var leaving = new ManualResetEventSlim();
        var old = new Thread(() =>
        {
            // Ends without freeing the lock, like a process that closes or crashes.
            SingleInstance.Enter(_name, Short)!.Leaving();
            leaving.Set();
            Thread.Sleep(700);
        });
        old.Start();
        Assert.True(leaving.Wait(Long));
        using var next = SingleInstance.Enter(_name, Long);
        Assert.NotNull(next);
        Assert.False(old.IsAlive);
    }

    [Fact]
    public void A_version_up_to_0_4_0_counts_as_running()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var mutex = new Mutex(false, _name);
        using (new EventWaitHandle(false, EventResetMode.AutoReset, _name + ".Show"))
            Assert.Null(SingleInstance.Enter(_name, Short));
        using var next = SingleInstance.Enter(_name, Short);
        Assert.NotNull(next);
    }

    [Theory]
    [InlineData("c0n50le", true)]
    [InlineData("ron1n-c0n50le", true)]
    [InlineData("another-name", true)]
    [InlineData("a/b", false)]
    public void Updates_survive_a_renamed_repository(string repository, bool found)
    {
        var json = $$"""
            [{"tag_name":"v9.0.0","draft":false,"prerelease":false,"assets":[{"name":"{{ReleaseFeed.SetupAsset}}","digest":"sha256:{{new string('0', 64)}}",
            "browser_download_url":"https://github.com/1r0n51uv/{{repository}}/releases/download/v9.0.0/{{ReleaseFeed.SetupAsset}}"}]}]
            """;
        Assert.Equal(found, ReleaseFeed.Pick(json, "0.4.0", beta: false, installed: true) is not null);
    }
}
