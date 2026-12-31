using System.Net;
using System.Text.Json;
using C0n50le.Core.Catalog;
using C0n50le.Core.Library;

namespace C0n50le.Tests;

public sealed class DescriptionTests
{
    private const string Italian = "Sfida il dio dei morti e scappa dagli Inferi a suon di fendenti in un dungeon crawler dei creatori di Pyre.";
    private const string English = "Fight your way out of the underworld in this rogue-like dungeon crawler from the creators of Bastion.";
    private static readonly GameInfo Windows = new() { Platform = "Windows", Year = "2020" };
    private static readonly GameInfo Switch = new() { Platform = "Nintendo Switch 2", Year = "2026" };

    private static string SteamSearch(string name) => JsonSerializer.Serialize(new { items = new[] { new { name, id = 7 } } });
    private static string Steam(string text, string date = "17 set 2020") =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["7"] = new { success = true, data = new { short_description = text, release_date = new { date } } } });
    private static string Nintendo(string title, string text, string date = "05/03/2026", string excerpt = "") =>
        JsonSerializer.Serialize(new { response = new { docs = new[] { new { title, excerpt, product_catalog_description_s = text, pretty_date_s = date, url = "/it-it/x.html" } } } });
    private const string NoSteam = """{"items":[]}""", NoNintendo = """{"response":{"docs":[]}}""";

    private static async Task<(LocalizedDescription Text, string[] Hosts)> Find(string title, GameInfo info, uint? steamId, params string[] replies)
    {
        var handler = new Replies(replies);
        var text = await new DescriptionFinder(new HttpClient(handler)).FindAsync(title, info, steamId, "it-IT", default);
        return (text, handler.Urls.Select(uri => uri.Host).ToArray());
    }

    [Fact]
    public async Task A_PC_game_asks_Steam_first_and_a_Nintendo_game_asks_Nintendo_first()
    {
        var (text, hosts) = await Find("Hades", Windows, null, SteamSearch("Hades™"), Steam(Italian));
        Assert.Equal((Italian, "Steam"), (text.Text, text.SourceName));
        Assert.Equal(["store.steampowered.com", "store.steampowered.com"], hosts);

        (text, hosts) = await Find("Pokémon Pokopia", Switch, null, Nintendo("Pokemon Pokopia", Italian));
        Assert.Equal((Italian, "Nintendo"), (text.Text, text.SourceName));
        Assert.Equal(["searching.nintendo-europe.com"], hosts);
    }

    [Fact]
    public async Task The_other_store_is_asked_when_the_first_has_no_Italian_text()
    {
        var (text, hosts) = await Find("Hades", Windows, null, SteamSearch("Hades"), Steam(English), Nintendo("Hades", Italian, "17/09/2020"));
        Assert.Equal("Nintendo", text.SourceName);
        Assert.Equal(3, hosts.Length);
    }

    [Fact]
    public async Task Another_game_or_a_remake_with_the_same_name_is_not_taken()
    {
        var (text, _) = await Find("Spider-Man", Windows, null, SteamSearch("Spider-Man 2"), Nintendo("Spider-Man 2", Italian, "2020"));
        Assert.Equal("", text.Text);
        Assert.True(text.Complete);
        (text, _) = await Find("Final Fantasy VII", new() { Platform = "Windows", Year = "1998" }, null,
            SteamSearch("FINAL FANTASY VII"), Steam(Italian), Nintendo("FINAL FANTASY VII", Italian, "26/03/2019"));
        Assert.Equal("", text.Text);
        // The app installed from Steam is the game itself, whatever its year.
        (text, _) = await Find("Final Fantasy VII", new() { Platform = "Windows", Year = "1998" }, 7, Steam(Italian));
        Assert.Equal("Steam", text.SourceName);
    }

    [Theory]
    [InlineData("2020", "17 set 2020", true)]
    [InlineData("2020", "2021", true)]
    [InlineData("2007", "14 lug 2020", false)]
    [InlineData("", "2020", true)]
    [InlineData("2026", "Prossimamente", true)]
    [InlineData("2026", null, true)]
    public void Years_are_compared_only_when_both_are_known(string year, string? released, bool same) =>
        Assert.Equal(same, DescriptionParser.SameYear(year, released));

    [Fact]
    public void A_slogan_is_not_a_description()
    {
        Assert.Equal(Italian, DescriptionParser.ParseNintendo(Nintendo("Game", "The World's Game", excerpt: Italian), "Game", "2026").Text);
        Assert.Equal("", DescriptionParser.ParseNintendo(Nintendo("Game", "Il multiplayer è arrivato nella vallata!"), "Game", "2026").Text);
    }

    [Theory]
    [InlineData(Italian, true)]
    [InlineData(English, false)]
    [InlineData("Hades", false)]
    [InlineData("Crea il tuo paradiso Pokémon in Pokémon Pokopia per Nintendo Switch 2.", true)]
    public void Italian_text_is_told_from_English(string text, bool italian) =>
        Assert.Equal(italian, DescriptionParser.LooksItalian(text));

    [Fact]
    public async Task A_store_that_does_not_answer_leaves_the_text_to_ask_again()
    {
        var (text, _) = await Find("Hades", Windows, null, NoSteam);
        Assert.False(text.Complete);
        (text, _) = await Find("Hades", Windows, null, NoSteam, NoNintendo);
        Assert.True(text.Complete);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new DescriptionFinder(new HttpClient(new Replies())).FindAsync("Halo", Windows, null, "it-IT", cancellation.Token));
    }

    [Fact]
    public void Kept_texts_keep_their_language_title_and_source_across_save()
    {
        var art = new Artwork();
        art.Descriptions["it-IT|Halo"] = new("Un videogioco", "https://store.steampowered.com/app/1/", "Steam");
        var loaded = JsonSerializer.Deserialize<Artwork>(JsonSerializer.Serialize(art))!;
        Assert.Equal(art.Descriptions["it-IT|Halo"], loaded.Descriptions["it-IT|Halo"]);
        Assert.Empty(JsonSerializer.Deserialize<Artwork>("{}")!.Descriptions);
    }

    private sealed class Replies(params string[] replies) : HttpMessageHandler
    {
        private readonly Queue<string> _replies = new(replies);
        public List<Uri> Urls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!);
            if (_replies.Count == 0) throw new HttpRequestException("Offline");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_replies.Dequeue()) });
        }
    }
}
