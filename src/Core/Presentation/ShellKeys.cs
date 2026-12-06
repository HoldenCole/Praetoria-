namespace Praetoria.Core.Presentation;

/// <summary>
/// The keys of the game's shell (docs/WEB_CLIENT.md, "The keys"; docs/QOL_PLAYTEST.md, items 5, 23 and 24). The rail's number keys
/// stand in one order that never changes: the role register (<see cref="RoleTheme.Priority"/>) may put a head's own windows first on the
/// rail, but 1 is You and 5 is Military for every head, so a key learnt in one generation is the same key in the next. The same digit
/// closes the window it opened. Enter, which can end the year, is not heard for a moment after a box closes, so a second press meant
/// for the box does not end the year behind it.
/// </summary>
public static class ShellKeys
{
    /// <summary>The rail's keys, in their order: the first nine windows by number, then 0 and - (= is kept for a twelfth).</summary>
    public const string RailKeys = "1234567890-=";

    /// <summary>The windows in the order of their keys: the rail's own groups as a head with no career has them (You, Dynasty, House /
    /// Worlds, Military, Exchange / Senate, Laws, Houses / Chronicle, Office).</summary>
    public static readonly IReadOnlyList<string> KeyOrder = new[] { "character", "dynasty", "house", "planets", "military", "exchange", "senate", "laws", "houses", "chronicle", "office" };

    /// <summary>The key of a window ("1" for You), or "" for one with no key.</summary>
    public static string KeyOf(string screen) { int i = IndexOf(screen); return i >= 0 && i < RailKeys.Length ? RailKeys[i].ToString() : ""; }

    /// <summary>The window a key opens, or null for a key that opens none.</summary>
    public static string? ScreenOf(string key) { if (key.Length != 1) return null; int i = RailKeys.IndexOf(key[0]); return i >= 0 && i < KeyOrder.Count ? KeyOrder[i] : null; }

    /// <summary>What a rail key does with the window open now: opens its window, or closes it when it is already the one open (back to the
    /// map, "galaxy"). Null when the key is no window's.</summary>
    public static string? Press(string key, string open) => ScreenOf(key) is { } s ? (s == open ? "galaxy" : s) : null;

    private static int IndexOf(string screen) { for (int i = 0; i < KeyOrder.Count; i++) if (KeyOrder[i] == screen) return i; return -1; }

    /// <summary>How long Enter is not heard after a box in front closes (a card, a report, a question, the year in brief).</summary>
    public const int EnterHoldMs = 500;

    /// <summary>Whether an Enter that would act on the desk (open the next report, end the year) comes too soon after a box closed.</summary>
    public static bool EnterHeld(double msSinceBoxClosed) => msSinceBoxClosed >= 0 && msSinceBoxClosed < EnterHoldMs;

    /// <summary>The map's own keys, for the handbook and the console's tooltip: what each does.</summary>
    public static readonly IReadOnlyList<(string Keys, string Does)> MapKeys = new[]
    {
        ("Arrows or W A S D", "move the map"),
        ("Page Up, Page Down", "zoom in and out"),
        ("Home or H", "back to your seat"),
        ("F", "pick your next fleet (Shift with it: the one before)"),
        ("M", "fold the window and the reports column aside for a clear map; again to bring the reports back"),
        ("Ctrl+F", "find a system or a world"),
        ("Right-click", "send the picked fleet to a world"),
    };
}
