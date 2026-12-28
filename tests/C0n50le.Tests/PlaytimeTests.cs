using System.Net;
using System.Text.Json;
using C0n50le.Core.Library;
using C0n50le.Core.Localization;
using C0n50le.Core.Settings;
using C0n50le.Core.Widgets;

namespace C0n50le.Tests;

public class PlaytimeTests
{
    private sealed class FakeTime : TimeProvider
    {
        public long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }

    private static Game Exe(string id, string path = @"C:\Games\a.exe", string arguments = "") =>
        new() { Id = id, Name = id, Path = path, Arguments = arguments };

    [Theory]
    [InlineData(0, "")]
    [InlineData(59, "")]
    [InlineData(60, "1 min")]
    [InlineData(3599, "59 min")]
    [InlineData(3600, "1 h")]
    [InlineData(12959, "3.5 h")]
    [InlineData(35999, "9.9 h")]
    [InlineData(43199, "11 h")]
    [InlineData(432000, "120 h")]
    public void Label_rounds_down(int seconds, string expected) =>
        Assert.Equal(expected, Playtime.Label(TimeSpan.FromSeconds(seconds)).Replace(',', '.'));

    [Fact]
    public void Clock_counts_only_while_the_game_runs_and_skips_sleep()
    {
        var time = new FakeTime();
        var clock = new PlayClock(time);
        TimeSpan After(int milliseconds, bool running) { time.Now += milliseconds; return clock.Tick(running); }
        Assert.Equal(TimeSpan.Zero, After(750, false));
        Assert.Equal(TimeSpan.Zero, After(750, true));
        Assert.Equal(TimeSpan.FromMilliseconds(750), After(750, true));
        Assert.Equal(TimeSpan.Zero, After(8 * 3600 * 1000, true));
        Assert.Equal(TimeSpan.FromMilliseconds(750), After(750, true));
        Assert.Equal(TimeSpan.Zero, After(750, false));
        Assert.Equal(TimeSpan.Zero, After(750, true));
    }

    [Fact]
    public void Playtime_adds_up_and_follows_the_exe_but_not_another_game_of_the_same_emulator()
    {
        var preferences = new Preferences();
        preferences.AddPlaytime(Exe("a", arguments: "one.rom"), TimeSpan.FromMinutes(40));
        preferences.AddPlaytime(Exe("a", arguments: "one.rom"), TimeSpan.FromMinutes(30));
        Assert.Equal(TimeSpan.FromMinutes(70), preferences.PlaytimeOf(Exe("a", arguments: "one.rom")));
        Assert.Equal(TimeSpan.FromMinutes(70), preferences.PlaytimeOf(Exe("found-again", @"c:\games\A.exe", "one.rom")));
        Assert.Equal(TimeSpan.Zero, preferences.PlaytimeOf(Exe("b", arguments: "two.rom")));
        var steam = new Game { Id = "steam-1", Source = GameSource.Steam, LaunchUri = "steam://rungameid/1" };
        preferences.AddPlaytime(steam, TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.FromMinutes(5), preferences.PlaytimeOf(steam));
        Assert.Single(preferences.PlaySecondsPaths);
    }

    [Fact]
    public void Broken_values_are_repaired()
    {
        var preferences = new Preferences { PlaySeconds = new() { ["a"] = -5, ["b"] = 1e300, ["c"] = 60 }, PlaySecondsPaths = null!, PanelUrl = "ftp://casa/api/webhook/x" };
        preferences.Normalize();
        Assert.Equal(["c"], preferences.PlaySeconds.Keys);
        Assert.Empty(preferences.PlaySecondsPaths);
        Assert.Equal("", preferences.PanelUrl);
    }

    [Theory]
    [InlineData("http://192.0.2.10:8123/api/webhook/abc", true)]
    [InlineData("https://casa.example/api/webhook/abc", true)]
    [InlineData("http://192.0.2.10:8123/api/webhook/", false)]
    [InlineData("http://192.0.2.10:8123/", false)]
    [InlineData("file:///api/webhook/abc", false)]
    [InlineData("", false)]
    public void Panel_takes_only_webhooks(string url, bool valid) => Assert.Equal(valid, HomePanel.IsValidUrl(url));

    [Fact]
    public void Report_has_the_running_game_first_and_leaves_out_what_was_never_played()
    {
        var preferences = new Preferences();
        var day = new DateTimeOffset(2026, 12, 20, 20, 0, 0, TimeSpan.FromHours(1));
        var games = Enumerable.Range(1, 8).Select(n => Exe($"g{n}", $@"C:\g{n}.exe")).ToList();
        foreach (var (game, index) in games.Take(7).Select((game, index) => (game, index)))
        {
            preferences.MarkPlayed(game, day.AddDays(index));
            preferences.AddPlaytime(game, TimeSpan.FromMinutes(10));
        }
        preferences.Art["g7"] = new Artwork { CardUrl = "https://images.launchbox-app.com/x.jpg" };
        games[5].SteamId = 42;
        var report = HomePanel.Build(preferences, [.. games, PresetGames.All[0]], games[0]);
        Assert.Equal(HomePanel.Playing, report.Stato);
        Assert.Equal(70, report.MinutiTotali);
        Assert.Equal(["g1", "g7", "g6", "g5", "g4"], report.Giochi.Select(game => game.Titolo));
        Assert.Equal("2026-12-20T19:00:00Z", report.Giochi[0].Ultima);
        Assert.Equal("https://images.launchbox-app.com/x.jpg", report.Giochi[1].Copertina);
        Assert.Contains("/42/", report.Giochi[2].Copertina);
        Assert.Null(report.Giochi[3].Copertina);
        Assert.Equal(HomePanel.Open, HomePanel.Build(preferences, games, null).Stato);
        Assert.Equal(HomePanel.Closed, HomePanel.Build(preferences, games, null, closed: true).Stato);
    }

    private sealed class Recorder(HttpStatusCode status) : HttpMessageHandler
    {
        public string Body = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Body = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(status);
        }
    }

    [Fact]
    public async Task Sends_the_names_home_assistant_reads()
    {
        var handler = new Recorder(HttpStatusCode.OK);
        var report = new HomePanel.Report(HomePanel.Playing, 70, [new("Gioco", 70, null, null)]);
        await HomePanel.SendAsync(new HttpClient(handler), "http://192.0.2.10/api/webhook/x", report, default);
        var json = JsonDocument.Parse(handler.Body).RootElement;
        Assert.Equal("in_gioco", json.GetProperty("stato").GetString());
        Assert.Equal(70, json.GetProperty("minutiTotali").GetInt32());
        Assert.Equal("Gioco", json.GetProperty("giochi")[0].GetProperty("titolo").GetString());
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            HomePanel.SendAsync(new HttpClient(new Recorder(HttpStatusCode.NotFound)), "http://192.0.2.10/api/webhook/x", report, default));
    }
}
