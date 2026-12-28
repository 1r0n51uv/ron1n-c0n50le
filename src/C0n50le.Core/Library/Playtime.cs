using System.Globalization;
using C0n50le.Core.Localization;

namespace C0n50le.Core.Library;

/// <summary>How long a game has been played, as shown on its card.</summary>
public static class Playtime
{
    /// <summary>"45 min", "3.5 h", "120 h", always rounded down; "" under a minute, so a card never played has no badge.</summary>
    public static string Label(TimeSpan played)
    {
        if (played < TimeSpan.FromMinutes(1)) return "";
        if (played < TimeSpan.FromHours(1)) return Strings.Format("PlaytimeMinutes", (int)played.TotalMinutes);
        var hours = played.TotalHours < 10 ? Math.Floor(played.TotalHours * 10) / 10 : Math.Floor(played.TotalHours);
        return Strings.Format("PlaytimeHours", hours.ToString("0.#", CultureInfo.GetCultureInfo(Strings.Language)));
    }
}

/// <summary>
/// Measures the time a game runs, one poll at a time. A gap much longer than a poll means the PC was asleep: it is not
/// play and is left out.
/// </summary>
public sealed class PlayClock(TimeProvider time)
{
    public static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(30);
    private long? _last;

    /// <summary>The time played since the previous call; zero on the first one and while the game isn't running.</summary>
    public TimeSpan Tick(bool running)
    {
        var now = time.GetTimestamp();
        var elapsed = running && _last is { } last ? time.GetElapsedTime(last, now) : TimeSpan.Zero;
        _last = running ? now : null;
        return elapsed > LongestGap ? TimeSpan.Zero : elapsed;
    }
}
