namespace Praetoria.Core.Presentation;

/// <summary>
/// How loud each kind of alert is (the persona playtest, wish 12, P10: "alerts by kind with three levels"). In Options each kind of
/// <see cref="Alerts.Kinds"/> is set to one of three levels:
/// <list type="bullet">
/// <item><see cref="Stop"/>: a box at the start of the year that must be closed, listing the alerts of that kind standing then; they
/// stand in the alerts row as well.</item>
/// <item><see cref="Alert"/>: in the alerts row under the top bar, as before. The default for every kind, so nothing changes until the
/// player changes it.</item>
/// <item><see cref="Quiet"/>: the chronicle only. Not in the row and not counted on the rail's pips; the Chronicle window lists them
/// under "Set quiet".</item>
/// </list>
/// The client keeps the kinds set to stop and the kinds set to quiet ("stopAlerts" and "hideAlerts" in the browser's settings: the
/// second is the old "never show this kind", which was quiet in all but name). A kind is in one of the two at most.
/// </summary>
public static class AlertLevels
{
    public const string Stop = "stop", Alert = "alert", Quiet = "quiet";
    /// <summary>The levels, loudest first, as Options offers them.</summary>
    public static readonly string[] All = { Stop, Alert, Quiet };
    /// <summary>Every kind's level until the player sets it: today's behaviour.</summary>
    public const string Default = Alert;

    /// <summary>A kind's level, given the kinds set to stop and the kinds set to quiet. Quiet is read first, so a kind found in both
    /// (a store written by hand) is never louder than the player asked.</summary>
    public static string Of(string kind, IReadOnlySet<string> stop, IReadOnlySet<string> quiet) =>
        quiet.Contains(kind) ? Quiet : stop.Contains(kind) ? Stop : Default;

    /// <summary>The two sets after one kind is set to a level: it leaves both and joins the one its level keeps (none for Alert).</summary>
    public static (SortedSet<string> stop, SortedSet<string> quiet) With(string kind, string level, IEnumerable<string> stop, IEnumerable<string> quiet)
    {
        var s = new SortedSet<string>(stop, StringComparer.Ordinal); var q = new SortedSet<string>(quiet, StringComparer.Ordinal);
        s.Remove(kind); q.Remove(kind);
        if (level == Stop) s.Add(kind); else if (level == Quiet) q.Add(kind);
        return (s, q);
    }

    /// <summary>The year's alerts by where they go: the box at the year's start (the Stop kinds, the gravest first), the alerts row (every
    /// kind but the quiet ones, in the order given) and the chronicle's list (the Quiet kinds).</summary>
    public static (List<Alert> stops, List<Alert> row, List<Alert> quiet) Split(IEnumerable<Alert> alerts, IReadOnlySet<string> stop, IReadOnlySet<string> quiet)
    {
        var list = alerts.ToList();
        var stops = list.Where(a => Of(a.Kind, stop, quiet) == Stop).OrderBy(a => Alerts.Rank(a.Severity)).ThenBy(a => Array.IndexOf(Alerts.Kinds, a.Kind)).ToList();
        var row = list.Where(a => Of(a.Kind, stop, quiet) != Quiet).ToList();
        var hushed = list.Where(a => Of(a.Kind, stop, quiet) == Quiet).ToList();
        return (stops, row, hushed);
    }

    /// <summary>A level's name, as Options writes it.</summary>
    public static string Name(string level) => level switch { Stop => "Stop", Quiet => "Quiet", _ => "Alert" };

    /// <summary>What a level does, said once, for Options' tooltips.</summary>
    public static string Says(string level) => level switch
    {
        Stop => "a box at the start of the year that must be closed, and the alerts row",
        Quiet => "the chronicle only: not in the alerts row, and no count on the rail",
        _ => "the alerts row under the top bar",
    };
}
