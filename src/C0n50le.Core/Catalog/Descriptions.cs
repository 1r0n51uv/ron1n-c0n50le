using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace C0n50le.Core.Catalog;

/// <summary>A game's text in one language, and where it comes from.</summary>
public sealed record LocalizedDescription(string Text = "", string SourceUrl = "", string SourceName = "")
{
    /// <summary>False when a store didn't answer: the text is good to show, but not to keep.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Complete { get; init; } = true;
}

/// <summary>
/// Reads the publisher's own Italian text from the answers of Steam and of Nintendo's Italian site, since LaunchBox has
/// English only. Pure, so it is tested on saved answers; <see cref="DescriptionFinder"/> downloads them.
/// </summary>
public static class DescriptionParser
{
    /// <summary>The Steam app whose name is the title (accents, ™ and punctuation ignored), from a store search.</summary>
    public static uint? ParseSteamSearch(string json, string title)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array) return null;
        var wanted = LaunchBoxParser.Normalize(title);
        foreach (var item in items.EnumerateArray())
        {
            var name = item.TryGetProperty("name", out var value) ? value.GetString() ?? "" : "";
            if (wanted.Length == 0 || LaunchBoxParser.Normalize(name) != wanted) continue;
            if (item.TryGetProperty("id", out var id) && id.TryGetUInt32(out var appId)) return appId;
        }
        return null;
    }

    /// <summary>The short description of a Steam app, as plain text; empty when its year is not the game's.</summary>
    public static string ParseSteamDetails(string json, uint appId, string year = "")
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty(appId.ToString(), out var app)
            || !app.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True
            || !app.TryGetProperty("data", out var data) || !data.TryGetProperty("short_description", out var text)) return "";
        var released = data.TryGetProperty("release_date", out var release) && release.TryGetProperty("date", out var date) ? date.GetString() : "";
        return SameYear(year, released) ? Plain(text.GetString() ?? "") : "";
    }

    /// <summary>The page and text of the game with that very title on Nintendo's site.</summary>
    public static (string Text, string Url) ParseNintendo(string json, string title, string year = "")
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("response", out var response)
            || !response.TryGetProperty("docs", out var games) || games.ValueKind != JsonValueKind.Array) return ("", "");
        var wanted = LaunchBoxParser.Normalize(title);
        foreach (var game in games.EnumerateArray())
        {
            if (wanted.Length == 0 || LaunchBoxParser.Normalize(String(game, "title")) != wanted
                || !SameYear(year, String(game, "pretty_date_s"))) continue;
            // Either may be only a slogan ("The World's Game"): the first real text wins.
            foreach (var field in new[] { "product_catalog_description_s", "excerpt" })
                if (Plain(String(game, field)) is { Length: >= 60 } text && LooksItalian(text))
                    return (text, "https://www.nintendo.com" + String(game, "url"));
        }
        return ("", "");
    }

    private static string String(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    /// <summary>
    /// Whether a store's date is the game's own: a remake with the original's very name is told apart by it. One year of
    /// difference is a normal delay between countries; a date without a year says nothing against it.
    /// </summary>
    public static bool SameYear(string year, string? released)
    {
        var match = Regex.Match(released ?? "", @"\b(?:19|20)\d\d\b");
        return !match.Success || !int.TryParse(year, out var wanted) || Math.Abs(int.Parse(match.Value) - wanted) <= 1;
    }

    private static readonly HashSet<string> ItalianWords =
        ["il", "lo", "la", "gli", "le", "di", "del", "della", "dei", "delle", "che", "e", "è", "un", "una", "per", "con", "nel", "nella", "sono", "suo", "sua", "dal", "alla", "al", "ad", "tra", "fra", "più", "anche", "come", "questo", "ogni", "in", "tuo", "su"];

    private static readonly HashSet<string> EnglishWords =
        ["the", "of", "and", "to", "is", "a", "an", "with", "for", "your", "you", "on", "from", "that", "this", "as", "are", "its", "by"];

    /// <summary>
    /// Whether a text is Italian, by its common short words: a store falls back to English without saying so.
    /// </summary>
    public static bool LooksItalian(string text)
    {
        var words = Regex.Matches(text.ToLowerInvariant(), @"\p{L}+").Select(match => match.Value).ToList();
        if (words.Count < 6) return false;
        var italian = words.Count(ItalianWords.Contains);
        var english = words.Count(EnglishWords.Contains);
        return italian >= 3 && italian > english * 2;
    }

    internal static string Plain(string text)
    {
        var withoutTags = Regex.Replace(text, "<[^>]+>", " ");
        return Regex.Replace(WebUtility.HtmlDecode(withoutTags), @"\s+", " ").Trim();
    }
}

/// <summary>
/// The official Italian text of a game, found by itself: Nintendo's site first for a Nintendo game, Steam first for the
/// others, then the other of the two. Only a text under the very same title, really in Italian, is taken.
/// </summary>
public sealed class DescriptionFinder(HttpClient client)
{
    /// <summary>The official text in <paramref name="language"/>, or an empty one when there is none.</summary>
    public async Task<LocalizedDescription> FindAsync(string title, GameInfo info, uint? steamId, string language, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(title) || !language.StartsWith("it", StringComparison.OrdinalIgnoreCase)) return new();
        Func<Task<LocalizedDescription>> steam = () => SteamAsync(title, info.Year, steamId, token),
            nintendo = () => NintendoAsync(title, info.Year, token);
        var nintendoFirst = steamId is null && info.Platform.Contains("Nintendo", StringComparison.OrdinalIgnoreCase);
        var complete = true;
        foreach (var source in nintendoFirst ? new[] { nintendo, steam } : [steam, nintendo])
        {
            try
            {
                var found = await source();
                if (found.Text.Length > 0) return found;
            }
            catch (Exception ex) when (!token.IsCancellationRequested
                && ex is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException or FormatException)
            {
                complete = false;
            }
        }
        token.ThrowIfCancellationRequested();
        return new() { Complete = complete };
    }

    private async Task<LocalizedDescription> SteamAsync(string title, string year, uint? steamId, CancellationToken token)
    {
        var appId = steamId ?? DescriptionParser.ParseSteamSearch(await client.GetStringAsync(
            $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(title)}&l=italian&cc=IT", token), title);
        if (appId is not { } id) return new();
        var json = await client.GetStringAsync($"https://store.steampowered.com/api/appdetails?appids={id}&l=italian&cc=IT", token);
        // The app installed on this PC is the game: no need to compare the years.
        var text = DescriptionParser.ParseSteamDetails(json, id, steamId is null ? year : "");
        return DescriptionParser.LooksItalian(text) ? new(text, $"https://store.steampowered.com/app/{id}/", "Steam") : new();
    }

    private async Task<LocalizedDescription> NintendoAsync(string title, string year, CancellationToken token)
    {
        var json = await client.GetStringAsync(
            $"https://searching.nintendo-europe.com/it/select?q={Uri.EscapeDataString(title)}&fq=type:GAME&rows=10&wt=json"
            + "&fl=title,excerpt,product_catalog_description_s,pretty_date_s,url", token);
        var (text, url) = DescriptionParser.ParseNintendo(json, title, year);
        return text.Length > 0 ? new(text, url, "Nintendo") : new();
    }
}
