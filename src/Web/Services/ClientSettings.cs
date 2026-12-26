using System.Text.Json;

namespace Praetoria.Web.Services;

/// <summary>The settings a browser keeps for the game (docs/WEB_CLIENT.md, "Settings"): the text size, which keys act, and whether the
/// rail's sockets carry their names under them (docs/VISUAL_SYSTEM.md 3.3, "Show rail labels"). <see cref="RailLabels"/> is what the page
/// shows; <see cref="RailLabelsChosen"/> is what the player chose in Options, or null while they have not, when a first game shows the
/// labels until the player turns them off. <see cref="Guided"/> is the guidance (docs/GOALS.md,
/// "Guided or sandbox"): on, the map shows the player's aim; off (a sandbox) it shows only the warning before ruin. <see cref="Motion"/> is
/// the motion chosen in Options, "full" or "reduced" (docs/WEB_CLIENT.md, "Settings"; docs/VISUAL_SYSTEM.md 2.8), or null while the player
/// has not chosen, when the page follows the system's own preference (index.html sets &lt;html data-motion&gt; from either).
/// <see cref="HideAlerts"/> and <see cref="StopAlerts"/> are each kind of alert's level (Core's AlertLevels; the persona playtest, wish 12):
/// the kinds set to Quiet, kept as "hideAlerts" (the old "never show this kind", docs/QOL_PLAYTEST.md item 2, which was quiet in all but
/// name), and the kinds set to Stop, kept as "stopAlerts"; each a list of Core's Alerts.Kinds, here joined by commas so that two settings
/// alike are equal. A kind in neither is an Alert, the default. <see cref="HandBattles"/> is "Your battles" (docs/MILITARY.md, "A battle in
/// three rounds"): on, the player's battles wait to be fought by hand in the battle window; off, the admirals fight them at once. <see cref="StewardKeeps"/>
/// is "The accounts" (docs/HOUSEHOLD.md, "Kept by your steward"): on, a steward builds and buys for the house; off, the player does. <see cref="HideStakes"/> is "What an answer will do"
/// (docs/WEB_CLIENT.md, "Settings"; the price trend of 2026-12-24): on, an answer shows only what it costs before it is given; off, all it will move.</summary>
public sealed record ClientSettings(string Text, bool EnterEnds, bool NumberKeys, bool RailLabels = false, bool? RailLabelsChosen = null, bool Guided = true, string? Motion = null, string HideAlerts = "", string StopAlerts = "", bool HandBattles = true, bool StewardKeeps = false, bool HideStakes = false)
{
    /// <summary>The kinds of alert set to Quiet: the chronicle only.</summary>
    public HashSet<string> HiddenAlerts => HideAlerts.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    /// <summary>The kinds of alert set to Stop: a box at the start of the year, and the alerts row.</summary>
    public HashSet<string> StoppingAlerts => StopAlerts.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    /// <summary>A kind's level: Stop, Alert or Quiet (Core's AlertLevels).</summary>
    public string AlertLevel(string kind) => Praetoria.Core.Presentation.AlertLevels.Of(kind, StoppingAlerts, HiddenAlerts);
    public static ClientSettings Default { get; } = new("normal", false, true, true);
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
            string Kinds(string name) => r.TryGetProperty(name, out var ha) && ha.ValueKind == JsonValueKind.Array
                ? string.Join(",", ha.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Where(k => k.Length > 0 && !k.Contains(',')).Distinct().OrderBy(k => k, StringComparer.Ordinal)) : "";
            return new ClientSettings(text, r.TryGetProperty("enterEnds", out var en) && en.ValueKind == JsonValueKind.True, B("numberKeys"), chosen ?? true, chosen, B("guided"), motion, Kinds("hideAlerts"), Kinds("stopAlerts"), B("handBattles"), r.TryGetProperty("stewardKeeps", out var sk) && sk.ValueKind == JsonValueKind.True, r.TryGetProperty("hideStakes", out var hs) && hs.ValueKind == JsonValueKind.True);
        }
        catch { return Default; }
    }
    /// <summary>The settings with the rail's labels as they are to be shown: the player's choice, and on while there is none (the persona loop,
    /// G-20: they went by themselves after a first game's first years, and the player "could not find why").</summary>
    public ClientSettings WithLabels() => this with { RailLabels = RailLabelsChosen ?? true };
}
