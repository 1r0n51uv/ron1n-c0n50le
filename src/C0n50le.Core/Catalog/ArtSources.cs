using System.Net;
using System.Text.RegularExpressions;

namespace C0n50le.Core.Catalog;

/// <summary>What a picture is for: the logo, or one of the backgrounds behind the home.</summary>
public enum ArtUse { Background, Logo }

/// <summary>A picture of a game in the catalog, before it is downloaded.</summary>
public sealed record ArtCandidate(Uri Url, string Source, string Label, int Width, int Height)
{
    public double Aspect => Height > 0 ? (double)Width / Height : 0;
}

/// <summary>
/// The pictures a game can use, from the LaunchBox galleries of its title, filtered by what they are for. Pure, so it is
/// tested on saved pages.
/// </summary>
public static class ArtSources
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(1);

    /// <summary>Only https pictures from the catalog's image host are downloaded.</summary>
    public static bool IsAllowed(Uri? uri) => uri is { Scheme: "https", Host: "images.launchbox-app.com" };

    /// <summary>Every picture of a LaunchBox gallery page, with its type ("Fanart - Background", "Box - Front"…).</summary>
    public static List<ArtCandidate> ParseLaunchBoxGallery(string gallery)
    {
        var images = Regex.Matches(gallery,
            """<a\b[^>]*href="(https://images\.launchbox-app\.com/[^"]+)"[^>]*?data-title="([^"]+)"[^>]*?data-footer="(\d+) x (\d+)\b""",
            RegexOptions.IgnoreCase, Limit);
        var result = new List<ArtCandidate>();
        foreach (Match image in images)
        {
            if (!Uri.TryCreate(WebUtility.HtmlDecode(image.Groups[1].Value), UriKind.Absolute, out var url) || !IsAllowed(url)) continue;
            if (!int.TryParse(image.Groups[3].Value, out var width) || !int.TryParse(image.Groups[4].Value, out var height)) continue;
            result.Add(new ArtCandidate(url, "LaunchBox", Kind(WebUtility.HtmlDecode(image.Groups[2].Value)), width, height));
        }
        return result.DistinctBy(candidate => candidate.Url).ToList();
    }

    /// <summary>"Game - Fanart - Background Image (Europe)" → "Fanart - Background".</summary>
    private static string Kind(string title)
    {
        var match = Regex.Match(title, @" - (.+?) Image\b", RegexOptions.None, Limit);
        return match.Success ? match.Groups[1].Value : title;
    }

    /// <summary>
    /// The pictures that suit a use, best first. A logo is a transparent title, the worldwide one first; a background
    /// fills the screen: wide fanart, then screenshots of a decent size.
    /// </summary>
    public static List<ArtCandidate> For(ArtUse use, IEnumerable<ArtCandidate> candidates) => use == ArtUse.Logo
        ? candidates.Where(IsLogo)
            .OrderByDescending(candidate => candidate.Label.Contains("World", StringComparison.OrdinalIgnoreCase)
                || candidate.Label.Contains("North America", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(candidate => candidate.Width).ToList()
        : candidates
            .Where(candidate => candidate.Aspect >= 1.4 && candidate.Width >= 1200
                && (IsFanart(candidate) || candidate.Label.Contains("Screenshot", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(IsFanart).ThenByDescending(candidate => candidate.Width).ToList();

    private static bool IsLogo(ArtCandidate candidate) => candidate.Label.Contains("Logo", StringComparison.OrdinalIgnoreCase);

    private static bool IsFanart(ArtCandidate candidate) => candidate.Label.Contains("Fanart - Background", StringComparison.OrdinalIgnoreCase);
}
