using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace C0n50le.Core.Widgets;

/// <summary>
/// The PC's power button on the home panel: a Home Assistant button helper (input_button) that c0n50le reads every few
/// seconds through Home Assistant's REST API, with a long-lived access token. Pressing it (Home Assistant asks for
/// confirmation on the dashboard) shuts the PC down. Only outgoing requests, like the panel's reports: nothing listens
/// on this PC. Off until both the panel's address and the token are set.
/// </summary>
public static class HomeShutdown
{
    public const string DefaultEntity = "input_button.c0n50le_spegni_pc";
    /// <summary>A press older than this, found only now (c0n50le was off, Home Assistant unreachable), is not acted on.</summary>
    public static readonly TimeSpan Freshness = TimeSpan.FromMinutes(2);

    public static bool IsValidEntity(string? entity) =>
        entity is { Length: > 0 } && entity.Split('.') is [var domain, var name]
        && domain is "input_button" or "button" && name.Length > 0 && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');

    /// <summary>The state address on the same Home Assistant as the panel's webhook.</summary>
    public static Uri? StateUrl(string panelUrl, string entity) =>
        HomePanel.IsValidUrl(panelUrl) && IsValidEntity(entity) && Uri.TryCreate(panelUrl, UriKind.Absolute, out var webhook)
            ? new Uri(webhook, "/api/states/" + entity)
            : null;

    /// <summary>A button's state is the time of its last press; anything else (unknown, unavailable) is null.</summary>
    public static DateTimeOffset? PressedAt(string stateJson)
    {
        using var document = JsonDocument.Parse(stateJson);
        return document.RootElement.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(state.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                ? at : null;
    }

    public static async Task<DateTimeOffset?> ReadAsync(HttpClient client, Uri stateUrl, string token, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, stateUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancel);
        response.EnsureSuccessStatusCode();
        return PressedAt(await response.Content.ReadAsStringAsync(cancel));
    }
}

/// <summary>
/// Tells a new press from the one already seen. The first reading is only remembered, so a press made while c0n50le
/// was closed never shuts the PC down when it opens; a press found late (Home Assistant unreachable for a while) neither.
/// </summary>
public sealed class ShutdownWatch
{
    private DateTimeOffset? _seen;
    private bool _started;

    public bool IsNewPress(DateTimeOffset? pressedAt, DateTimeOffset now)
    {
        if (pressedAt is not { } at) return false;
        if (!_started)
        {
            _started = true;
            _seen = at;
            return false;
        }
        if (_seen == at) return false;
        _seen = at;
        return (now - at).Duration() <= HomeShutdown.Freshness;
    }

    /// <summary>Address, token or entity changed: start over from the next reading.</summary>
    public void Reset()
    {
        _started = false;
        _seen = null;
    }
}
