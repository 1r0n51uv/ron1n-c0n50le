using System.Net.Http.Json;
using C0n50le.Core.Library;
using C0n50le.Core.Settings;

namespace C0n50le.Core.Widgets;

/// <summary>
/// Tells the home panel (a Home Assistant webhook on the home network) what is being played and for how long. Off until
/// an address is set. The address contains the webhook's secret: it is never logged or shown whole.
/// </summary>
public static class HomePanel
{
    public const string Playing = "in_gioco";
    public const string Open = "aperta";
    public const string Closed = "spenta";
    /// <summary>The panel shows a few games; Home Assistant doesn't keep the history of longer attributes.</summary>
    public const int MaxGames = 5;

    public sealed record PanelGame(string Titolo, int Minuti, string? Ultima, string? Copertina);
    public sealed record Report(string Stato, int MinutiTotali, IReadOnlyList<PanelGame> Giochi);

    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
        && uri.AbsolutePath.StartsWith("/api/webhook/", StringComparison.Ordinal) && uri.AbsolutePath.Length > "/api/webhook/".Length;

    /// <summary>The running game first, then the ones played last. Starter cards and games never started are left out.</summary>
    public static Report Build(Preferences preferences, IReadOnlyList<Game> games, Game? running, bool closed = false)
    {
        var played = games.Where(game => !game.IsPreset && preferences.LastPlayedAt(game) > DateTimeOffset.MinValue).ToList();
        var shown = (running is null ? [] : new[] { running })
            .Concat(played.Where(game => game.Id != running?.Id).OrderByDescending(preferences.LastPlayedAt))
            .Take(MaxGames)
            .Select(game =>
            {
                var art = preferences.Art.GetValueOrDefault(game.Id);
                var last = preferences.LastPlayedAt(game);
                return new PanelGame(LibraryOrder.DisplayTitle(game, art), (int)preferences.PlaytimeOf(game).TotalMinutes,
                    last > DateTimeOffset.MinValue ? last.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) : null,
                    Cover(game, art));
            })
            .ToList();
        return new Report(closed ? Closed : running is null ? Open : Playing,
            (int)played.Sum(game => preferences.PlaytimeOf(game).TotalMinutes), shown);
    }

    public static async Task SendAsync(HttpClient client, string url, Report report, CancellationToken token)
    {
        using var response = await client.PostAsJsonAsync(url, report, Preferences.Json, token);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>A public address of the cover: the panel can't read the files on this PC.</summary>
    private static string? Cover(Game game, Artwork? art) =>
        art?.CardUrl.Length > 0 ? art.CardUrl
        : game.SteamId is { } id ? $"https://cdn.cloudflare.steamstatic.com/steam/apps/{id}/library_600x900.jpg"
        : null;
}
