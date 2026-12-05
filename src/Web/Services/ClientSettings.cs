using System.Text.Json;

namespace Praetoria.Web.Services;

/// <summary>The settings a browser keeps for the game (docs/WEB_CLIENT.md, "Settings"): the text size, which keys act, and whether the
/// rail's sockets carry their names under them (docs/VISUAL_SYSTEM.md 3.3, "Show rail labels"). <see cref="RailLabels"/> is what the page
/// shows; <see cref="RailLabelsChosen"/> is what the player chose in Options, or null while they have not, when a first game shows the
/// labels by themselves for its first years (<see cref="GameClient.LabelsByThemselves"/>). <see cref="Guided"/> is the guidance (docs/GOALS.md,
/// "Guided or sandbox"): on, the map shows the player's aim; off (a sandbox) it shows only the warning before ruin. <see cref="Motion"/> is
/// the motion chosen in Options, "full" or "reduced" (docs/WEB_CLIENT.md, "Settings"; docs/VISUAL_SYSTEM.md 2.8), or null while the player
/// has not chosen, when the page follows the system's own preference (index.html sets &lt;html data-motion&gt; from either).
/// <see cref="HideAlerts"/> is the kinds of alert the player said never to show (docs/QOL_PLAYTEST.md, item 2), kept as "hideAlerts", a list of
/// Core's Alerts.Kinds; here joined by commas, so that two settings alike are equal. <see cref="HandBattles"/> is "Your battles" (docs/MILITARY.md,
/// "A battle in three rounds"): on, the player's battles wait to be fought by hand in the battle window; off, the admirals fight them at once.</summary>
public sealed record ClientSettings(string Text, bool EnterEnds, bool NumberKeys, bool RailLabels = false, bool? RailLabelsChosen = null, bool Guided = true, string? Motion = null, string HideAlerts = "", bool HandBattles = true)
{
    /// <summary>The kinds of alert never shown.</summary>
    public HashSet<string> HiddenAlerts => HideAlerts.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    public static ClientSettings Default { get; } = new("normal", true, true, false);
    /// <summary>Read what the page's store holds; anything missing or unreadable is the default.</summary>
    public static ClientSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Default;
        try
        {
            using var doc = JsonDocument.Parse(json); var r = doc.RootElement;
            string text = r.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "normal";
            if (text is not ("small" or "normal" or "large" or "larger")) text = "normal";
            bool B(string name) => !r.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.False;
            bool? chosen = r.TryGetProperty("railLabels", out var rl) && rl.ValueKind is JsonValueKind.True or JsonValueKind.False ? rl.ValueKind == JsonValueKind.True : null;
            string? motion = r.TryGetProperty("motion", out var mo) && mo.ValueKind == JsonValueKind.String && mo.GetString() is "full" or "reduced" ? mo.GetString() : null;
            string hide = r.TryGetProperty("hideAlerts", out var ha) && ha.ValueKind == JsonValueKind.Array
                ? string.Join(",", ha.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Where(k => k.Length > 0 && !k.Contains(',')).Distinct().OrderBy(k => k, StringComparer.Ordinal)) : "";
            return new ClientSettings(text, B("enterEnds"), B("numberKeys"), chosen == true, chosen, B("guided"), motion, hide, B("handBattles"));
        }
        catch { return Default; }
    }
    /// <summary>The settings with the rail's labels as they are to be shown: the player's choice, or the first game's own when there is none.</summary>
    public ClientSettings WithLabels(bool byThemselves) => this with { RailLabels = RailLabelsChosen ?? byThemselves };
}
