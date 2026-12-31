using System.Net;
using C0n50le.Core.Widgets;

namespace C0n50le.Tests;

public class HomeShutdownTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("input_button.c0n50le_spegni_pc", true)]
    [InlineData("button.spegni_pc", true)]
    [InlineData("switch.pc", false)]
    [InlineData("input_button.", false)]
    [InlineData("input_button.Spegni", false)]
    [InlineData("input_button.a/../b", false)]
    [InlineData("", false)]
    public void Takes_only_buttons(string entity, bool valid) => Assert.Equal(valid, HomeShutdown.IsValidEntity(entity));

    [Fact]
    public void Reads_the_state_on_the_panel_s_home_assistant()
    {
        Assert.Equal("http://192.168.1.5:8123/api/states/input_button.spegni",
            HomeShutdown.StateUrl("http://192.168.1.5:8123/api/webhook/segreto", "input_button.spegni")?.ToString());
        Assert.Null(HomeShutdown.StateUrl("", "input_button.spegni"));
        Assert.Null(HomeShutdown.StateUrl("http://192.168.1.5:8123/api/webhook/segreto", "switch.pc"));
    }

    [Fact]
    public void A_press_is_the_button_s_timestamp()
    {
        Assert.Equal(Now, HomeShutdown.PressedAt("""{"entity_id":"input_button.x","state":"2026-12-31T18:00:00.000000+00:00"}"""));
        Assert.Null(HomeShutdown.PressedAt("""{"entity_id":"input_button.x","state":"unknown"}"""));
        Assert.Null(HomeShutdown.PressedAt("""{"entity_id":"input_button.x","state":"unavailable"}"""));
    }

    [Fact]
    public void Only_a_new_and_recent_press_counts()
    {
        var watch = new ShutdownWatch();
        var before = Now.AddMinutes(-30);
        // The first reading is only remembered: a press made while c0n50le was closed does nothing.
        Assert.False(watch.IsNewPress(before, Now));
        Assert.False(watch.IsNewPress(before, Now.AddSeconds(5)));
        Assert.False(watch.IsNewPress(null, Now.AddSeconds(10)));
        Assert.True(watch.IsNewPress(Now.AddSeconds(12), Now.AddSeconds(15)));
        Assert.False(watch.IsNewPress(Now.AddSeconds(12), Now.AddSeconds(20)));
        // Found only much later (Home Assistant was unreachable): too old to act on.
        Assert.False(watch.IsNewPress(Now.AddMinutes(1), Now.AddMinutes(10)));
    }

    [Fact]
    public void Reset_starts_again_from_the_next_reading()
    {
        var watch = new ShutdownWatch();
        Assert.False(watch.IsNewPress(Now, Now));
        watch.Reset();
        Assert.False(watch.IsNewPress(Now.AddSeconds(5), Now.AddSeconds(6)));
        Assert.True(watch.IsNewPress(Now.AddSeconds(30), Now.AddSeconds(31)));
    }

    private sealed class Reply(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    [Fact]
    public async Task Asks_with_the_token_and_reports_a_wrong_one()
    {
        var url = new Uri("http://192.0.2.10:8123/api/states/input_button.x");
        var ok = new Reply(HttpStatusCode.OK, """{"state":"2026-12-31T18:00:00+00:00"}""");
        Assert.Equal(Now, await HomeShutdown.ReadAsync(new HttpClient(ok), url, "abc", default));
        Assert.Equal("Bearer", ok.Request!.Headers.Authorization!.Scheme);
        Assert.Equal("abc", ok.Request.Headers.Authorization.Parameter);

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() =>
            HomeShutdown.ReadAsync(new HttpClient(new Reply(HttpStatusCode.Unauthorized, "")), url, "x", default));
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }
}
