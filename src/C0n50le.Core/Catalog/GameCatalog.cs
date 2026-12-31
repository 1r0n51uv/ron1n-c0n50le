namespace C0n50le.Core.Catalog;

/// <summary>
/// The one source of what the home knows about a game: the LaunchBox Games Database, by title, for its logo, pictures and
/// facts; the text is the publisher's own Italian one when there is one (see <see cref="DescriptionFinder"/>).
/// </summary>
public sealed class GameCatalog
{
    /// <summary>How many background pictures a game should have: with fewer, its other platforms are looked at too.</summary>
    private const int WantedBackgrounds = 5;
    private const int MaximumImageBytes = 10 * 1024 * 1024;
    private readonly HttpClient _client;
    private readonly DescriptionFinder _descriptions;

    public GameCatalog(HttpClient client)
    {
        _client = client;
        _descriptions = new DescriptionFinder(client);
    }

    public GameCatalog(string version)
        : this(new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(8) })
    {
        _client.DefaultRequestHeaders.UserAgent.ParseAdd($"c0n50le/{version} (+https://github.com/1r0n51uv/ron1n-c0n50le)");
    }

    public async Task<List<CatalogMatch>> SearchAsync(string title, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return [];
        var html = await PageAsync(new Uri(LaunchBoxParser.Site, "/games/results/" + Uri.EscapeDataString(title.Trim())), token);
        var normalized = LaunchBoxParser.Normalize(title);
        return LaunchBoxParser.Collapse(LaunchBoxParser.ParseSearch(html))
            .OrderByDescending(match => LaunchBoxParser.Normalize(match.Title) == normalized).ToList();
    }

    /// <summary>
    /// Everything about a matched title. The logo and the backgrounds its own page lacks come from the same title on the
    /// other platforms (FC 27 has no logo for Windows but has one for Switch).
    /// </summary>
    public async Task<CatalogEntry> GetAsync(CatalogMatch match, string language, uint? steamId = null, CancellationToken token = default)
    {
        if (!LaunchBoxParser.IsDetailsPage(match.Page)) throw new ArgumentException("Not a LaunchBox page.", nameof(match));
        var details = await PageAsync(match.Page, token);
        var entry = LaunchBoxParser.ParseEntry(details, await PageAsync(GalleryOf(match.Page), token), language);
        var text = DescribeAsync(match.Title, entry.Info, entry.Description, match.Page, steamId, language, token);
        var completed = entry.Logo is null || entry.Backgrounds.Count() < WantedBackgrounds ? await CompleteAsync(match, entry, token) : entry;
        return completed with { Text = await text };
    }

    /// <summary>The text for a language: the official Italian one, else LaunchBox's English.</summary>
    public async Task<LocalizedDescription> DescribeAsync(string title, GameInfo info, string english, Uri page, uint? steamId,
        string language, CancellationToken token = default)
    {
        var official = await _descriptions.FindAsync(title, info, steamId, language, token);
        return official.Text.Length > 0 ? official : new(english, page.AbsoluteUri, "LaunchBox") { Complete = official.Complete };
    }

    private readonly SemaphoreSlim _turn = new(1, 1);
    private DateTimeOffset _next;

    /// <summary>
    /// A LaunchBox page, one at a time and never in a burst: the site refuses for a while whoever asks too much at once,
    /// as a whole library being looked up does. When it does refuse, it is asked again after the pause it wants.
    /// </summary>
    private async Task<string> PageAsync(Uri uri, CancellationToken token)
    {
        await _turn.WaitAsync(token);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                if (_next - DateTimeOffset.UtcNow is { Ticks: > 0 } wait) await Task.Delay(wait, token);
                using var response = await _client.GetAsync(uri, token);
                _next = DateTimeOffset.UtcNow + Spacing;
                if (response.StatusCode != System.Net.HttpStatusCode.TooManyRequests || attempt == Attempts)
                {
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsStringAsync(token);
                }
                var pause = response.Headers.RetryAfter?.Delta ?? Pause * attempt;
                _next = DateTimeOffset.UtcNow + (pause < LongestPause ? pause : LongestPause);
            }
        }
        finally { _turn.Release(); }
    }

    private const int Attempts = 4;
    private static readonly TimeSpan LongestPause = TimeSpan.FromMinutes(1);

    /// <summary>The time between two pages, and the first pause after a refusal (settable for the tests).</summary>
    internal TimeSpan Spacing { get; init; } = TimeSpan.FromMilliseconds(400);
    internal TimeSpan Pause { get; init; } = TimeSpan.FromSeconds(15);

    private static Uri GalleryOf(Uri page) => new(LaunchBoxParser.Site, "/games/images/" + page.Segments[^1]);

    private async Task<CatalogEntry> CompleteAsync(CatalogMatch match, CatalogEntry entry, CancellationToken token, int pages = 4)
    {
        var found = new List<ArtCandidate>();
        try
        {
            var html = await PageAsync(new Uri(LaunchBoxParser.Site, "/games/results/" + Uri.EscapeDataString(match.Title)), token);
            foreach (var other in LaunchBoxParser.OtherPlatforms(LaunchBoxParser.ParseSearch(html), match.Title, match.Id).Take(pages))
                found.AddRange(ArtSources.ParseLaunchBoxGallery(await PageAsync(GalleryOf(other.Page), token)));
        }
        // The title's own page is enough to go on.
        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException) { }
        var backgrounds = entry.Backgrounds.Concat(ArtSources.For(ArtUse.Background, found).Select(picture => picture.Url))
            .Distinct().Take(WantedBackgrounds).ToArray();
        return entry with
        {
            Logo = entry.Logo ?? ArtSources.For(ArtUse.Logo, found).FirstOrDefault()?.Url,
            Background = backgrounds.FirstOrDefault(), MoreBackgrounds = [.. backgrounds.Skip(1)]
        };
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
