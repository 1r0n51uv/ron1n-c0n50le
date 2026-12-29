namespace C0n50le.Core.Catalog;

/// <summary>Searches the LaunchBox Games Database and downloads covers and backgrounds.</summary>
public sealed class GameCatalog
{
    private const int MaximumImageBytes = 10 * 1024 * 1024;
    private readonly HttpClient _client;

    public GameCatalog(string version)
    {
        _client = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(8) };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd($"c0n50le/{version} (+https://github.com/1r0n51uv/ron1n-c0n50le)");
    }

    public async Task<List<CatalogMatch>> SearchAsync(string title, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return [];
        var html = await _client.GetStringAsync(new Uri(LaunchBoxParser.Site, "/games/results/" + Uri.EscapeDataString(title.Trim())), token);
        var normalized = LaunchBoxParser.Normalize(title);
        return LaunchBoxParser.Collapse(LaunchBoxParser.ParseSearch(html))
            .OrderByDescending(match => LaunchBoxParser.Normalize(match.Title) == normalized).ToList();
    }

    /// <summary>
    /// The pictures of the same title on the other platforms, for when the matched release has none (a game with no
    /// logo for Windows may have one for Switch). At most <paramref name="pages"/> other releases are looked at.
    /// </summary>
    public async Task<List<ArtCandidate>> OtherPlatformArtAsync(CatalogMatch match, string title, int pages = 4, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return [];
        var html = await _client.GetStringAsync(new Uri(LaunchBoxParser.Site, "/games/results/" + Uri.EscapeDataString(title.Trim())), token);
        var found = new List<ArtCandidate>();
        foreach (var other in LaunchBoxParser.OtherPlatforms(LaunchBoxParser.ParseSearch(html), match.Title, match.Id).Take(pages))
        {
            try { found.AddRange(await GalleryAsync(other.Page, token)); }
            catch (HttpRequestException) { }
        }
        return found;
    }

    /// <summary>
    /// A game's logos and heroes from SteamGridDB (its Steam app id if it has one, else the best match of the title).
    /// Needs the user's own API key; with none, nothing is asked and nothing is sent.
    /// </summary>
    public async Task<List<ArtCandidate>> SteamGridDbArtAsync(string key, uint? steamId, string title, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(key) || (steamId is null && string.IsNullOrWhiteSpace(title))) return [];
        const string api = "https://www.steamgriddb.com/api/v2/";
        async Task<string?> Get(string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, api + path);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key.Trim());
            using var response = await _client.SendAsync(request, token);
            // A refused key or a missing game is "nothing found", never an error to show.
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(token) : null;
        }
        var id = steamId is { } app ? ArtSources.ParseSteamGridDbGame(await Get($"games/steam/{app}")) : null;
        if (id is null && !string.IsNullOrWhiteSpace(title))
            id = ArtSources.ParseSteamGridDbGame(await Get("search/autocomplete/" + Uri.EscapeDataString(title.Trim())), title);
        if (id is not { } game) return [];
        // Still pictures only. The grids are asked in the two wide sizes (Steam's 920x430 and 460x215): without that
        // filter almost all of them are the tall 600x900 ones, which a wide card shows badly.
        const string filter = "nsfw=false&humor=false&types=static";
        var logos = Get($"logos/game/{game}?{filter}");
        var heroes = Get($"heroes/game/{game}?{filter}");
        var grids = Get($"grids/game/{game}?dimensions=460x215,920x430&{filter}");
        await Task.WhenAll(logos, heroes, grids);
        return [.. ArtSources.ParseSteamGridDb(await logos, "Logo"), .. ArtSources.ParseSteamGridDb(await heroes, "Hero"),
            .. ArtSources.ParseSteamGridDb(await grids, "Grid")];
    }

    /// <summary>Every picture in the LaunchBox gallery of an assigned title.</summary>
    public async Task<List<ArtCandidate>> GalleryAsync(Uri page, CancellationToken token = default)
    {
        if (!LaunchBoxParser.IsDetailsPage(page)) return [];
        var gallery = new Uri(LaunchBoxParser.Site, "/games/images/" + page.Segments[^1]);
        return ArtSources.ParseLaunchBoxGallery(await _client.GetStringAsync(gallery, token));
    }

    /// <summary>The Steam store art of the game: its own app id, else the store app whose name is the title.</summary>
    public async Task<List<ArtCandidate>> SteamArtAsync(uint? appId, string title, CancellationToken token = default)
    {
        appId ??= DescriptionParser.ParseSteamSearch(await _client.GetStringAsync(
            $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(title)}&l=english&cc=US", token), title);
        if (appId is not { } id) return [];
        string? details = null;
        try { details = await _client.GetStringAsync($"https://store.steampowered.com/api/appdetails?appids={id}&filters=screenshots", token); }
        catch (HttpRequestException) { }
        return ArtSources.ParseSteam(id, details);
    }

    public async Task<CatalogEntry> GetAsync(CatalogMatch match, string language, CancellationToken token = default)
    {
        if (!LaunchBoxParser.IsDetailsPage(match.Page)) throw new ArgumentException("Not a LaunchBox page.", nameof(match));
        var gallery = new Uri(LaunchBoxParser.Site, "/games/images/" + match.Page.Segments[^1]);
        var details = _client.GetStringAsync(match.Page, token);
        var images = _client.GetStringAsync(gallery, token);
        await Task.WhenAll(details, images);
        return LaunchBoxParser.ParseEntry(await details, await images, language);
    }

    /// <summary>Downloads a picture to a temporary file, or null when it isn't an allowed, reasonably sized image.</summary>
    public async Task<string?> DownloadAsync(Uri? uri, CancellationToken token)
    {
        if (!ArtSources.IsAllowed(uri)) return null;
        using var response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        var extension = response.Content.Headers.ContentType?.MediaType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => null
        };
        if (!response.IsSuccessStatusCode || extension is null || response.RequestMessage?.RequestUri is not { } final
            || !ArtSources.IsAllowed(final)
            || response.Content.Headers.ContentLength > MaximumImageBytes) return null;
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var contents = new MemoryStream();
        var buffer = new byte[65536];
        int count;
        while ((count = await stream.ReadAsync(buffer, token)) != 0)
        {
            if (contents.Length + count > MaximumImageBytes) return null;
            contents.Write(buffer, 0, count);
        }
        var path = Path.Combine(Path.GetTempPath(), "c0n50le-" + Guid.NewGuid().ToString("N") + extension);
        await File.WriteAllBytesAsync(path, contents.ToArray(), token);
        return path;
    }
}
