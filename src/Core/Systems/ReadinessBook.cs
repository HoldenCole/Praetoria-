using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The account of a fleet's readiness (docs/MILITARY.md, "Readiness and its causes"): each time something moves it, the cause and the
/// figure are written down, so the fleet card can say what brought a fleet from 100 to 44 and the staff can say what a voyage will
/// cost. Kept for the fleets of the player's house only; a fleet that passes to another house starts a fresh account when it comes
/// back. A change nobody wrote down is found when the book is next settled and put to the cause the settling names (a battle, after
/// the battles; otherwise "other causes").
/// </summary>
public static class ReadinessBook
{
    /// <summary>How many years of moves are kept, and how many moves at most.</summary>
    public const int YearsKept = 8, MovesKept = 16;

    public const string UnderWay = "underway", Anchor = "anchor", Supply = "supply", Fuel = "fuel", Unpaid = "unpaid", Battle = "battle",
        Refit = "refit", LaidUp = "laidup", Commission = "commission", Merged = "merged", Raised = "raised", Office = "office",
        Yard = "yard", Committee = "committee", Crisis = "crisis", Other = "other";

    /// <summary>A battle, named by where it was fought (round 1, J-07: "'other causes −20'. The cause was the battle of Ember Shoal"):
    /// "battle:Ember Shoal", said "the battle of Ember Shoal".</summary>
    public static string BattleAt(string place) => place.Length == 0 ? Battle : Battle + ":" + place;
    /// <summary>A storm of a world, named by the world: "storm:Ember Shoal", said "the storm of Ember Shoal".</summary>
    public static string StormOf(string place) => "storm:" + place;
    /// <summary>A battle beyond the Reach, named by the power fought: "abroad:the Vashti", said "a battle beyond the Reach against the Vashti".</summary>
    public static string AbroadAgainst(string power) => "abroad:" + power;

    /// <summary>The words for a cause, as they follow the figure's name on the fleet card ("dry tanks −45", "the battle of Ember Shoal −20").</summary>
    public static string Decree(string name) => "decree:" + name;
    public static string Words(string cause) => cause.StartsWith("decree:", StringComparison.Ordinal) ? cause[7..] : cause.StartsWith(Battle + ":", StringComparison.Ordinal) ? "the battle of " + cause[(Battle.Length + 1)..]
        : cause.StartsWith("storm:", StringComparison.Ordinal) ? "the storm of " + cause[6..]
        : cause.StartsWith("abroad:", StringComparison.Ordinal) ? "a battle beyond the Reach against " + cause[7..]
        : cause switch
    {
        UnderWay => "under way",
        Anchor => "rest and drill at anchor",
        Supply => "short supply",
        Fuel => "dry tanks",
        Unpaid => "unpaid crews",
        Battle => "battle",
        Refit => "a refit",
        LaidUp => "laid up",
        Commission => "back in commission with new crews",
        Merged => "merged with another fleet",
        Raised => "newly raised",
        Office => "the office short of crews",
        Yard => "the shipwright's yard",
        Committee => "the committee's inspection",
        Crisis => "the crisis",
        _ => "other causes"
    };

    /// <summary>Is this fleet's account kept? The fleets of the player's house, and a free company it has hired.</summary>
    public static bool Kept(World w, Fleet f) => w.Protagonist?.HouseId is { Length: > 0 } mine && f.OwnerId == mine;

    /// <summary>Write down a move made by <paramref name="cause"/>: the fleet stood at <paramref name="before"/> and stands now at its
    /// readiness. A change before it that nobody wrote down goes to "other causes" first, so the account always adds up.</summary>
    public static void Note(World w, Fleet f, string cause, int before)
    {
        if (!Kept(w, f)) { Forget(f); return; }
        if (f.ReadinessKnown >= 0 && f.ReadinessKnown != before) Add(w, f, Other, before - f.ReadinessKnown, before);
        if (f.Readiness != before) Add(w, f, cause, f.Readiness - before, f.Readiness);
        f.ReadinessKnown = f.Readiness;
    }

    /// <summary>Settle every fleet's account: a change since the book last looked is put to <paramref name="cause"/>. A fleet seen for
    /// the first time starts its account where it stands.</summary>
    public static void Settle(World w, string cause = Other)
    {
        foreach (var f in w.Fleets.Values)
        {
            if (!Kept(w, f)) { Forget(f); continue; }
            if (f.ReadinessKnown < 0) { f.ReadinessKnown = f.Readiness; continue; }
            if (f.ReadinessKnown != f.Readiness) { Add(w, f, cause, f.Readiness - f.ReadinessKnown, f.Readiness); f.ReadinessKnown = f.Readiness; }
        }
    }

    /// <summary>A new fleet's account begins with how it was made: raised, detached, or by a merger, from <paramref name="from"/>.</summary>
    public static void Begin(World w, Fleet f, string cause, int from)
    {
        f.ReadinessLog.Clear(); f.ReadinessKnown = -1;
        if (!Kept(w, f)) return;
        if (f.Readiness != from) Add(w, f, cause, f.Readiness - from, f.Readiness);
        f.ReadinessKnown = f.Readiness;
    }

    private static void Forget(Fleet f) { if (f.ReadinessKnown >= 0 || f.ReadinessLog.Count > 0) { f.ReadinessKnown = -1; f.ReadinessLog.Clear(); } }

    private static void Add(World w, Fleet f, string cause, int delta, int after)
    {
        if (delta == 0) return;
        var last = f.ReadinessLog.Count > 0 ? f.ReadinessLog[^1] : null;
        if (last != null && last.Turn == w.Turn && last.Cause == cause) { last.Delta += delta; last.After = after; if (last.Delta == 0) f.ReadinessLog.RemoveAt(f.ReadinessLog.Count - 1); }
        else f.ReadinessLog.Add(new ReadinessMove { Turn = w.Turn, Cause = cause, Delta = delta, After = after });
        while (f.ReadinessLog.Count > MovesKept || (f.ReadinessLog.Count > 1 && f.ReadinessLog[0].Turn < w.Turn - YearsKept)) f.ReadinessLog.RemoveAt(0);
    }

    /// <summary>The causes, each with its figure over the years the account keeps, the largest first: what the fleet card lists.</summary>
    public sealed record Cause(string Key, string Words, int Delta, int Years);

    /// <summary>Where the account starts (the readiness before its first move, and the year), the causes since, and whether a change
    /// is still to be settled (the remainder, put to "other causes").</summary>
    public sealed record Account(int Now, int From, int Since, IReadOnlyList<Cause> Causes);

    public static Account? Read(World w, Fleet f)
    {
        if (f.ReadinessLog.Count == 0 && (f.ReadinessKnown < 0 || f.ReadinessKnown == f.Readiness)) return null;
        var moves = f.ReadinessLog.ToList();
        int from = moves.Count > 0 ? moves[0].After - moves[0].Delta : f.ReadinessKnown, since = moves.Count > 0 ? moves[0].Turn : w.Turn;
        int known = moves.Count > 0 ? moves[^1].After : f.ReadinessKnown;
        if (known != f.Readiness) moves.Add(new ReadinessMove { Turn = w.Turn, Cause = Other, Delta = f.Readiness - known, After = f.Readiness });
        var causes = moves.GroupBy(m => m.Cause).Select(g => new Cause(g.Key, Words(g.Key), g.Sum(m => m.Delta), g.Select(m => m.Turn).Distinct().Count()))
            .Where(c => c.Delta != 0).OrderByDescending(c => Math.Abs(c.Delta)).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();
        return new Account(f.Readiness, from, since, causes);
    }

    /// <summary>"It was 100 in year 9. Since then: dry tanks −45 (three years), battle −20, under way −15 (three years), rest and drill at
    /// anchor +24 (two years)." The figures add up to the readiness it has now.</summary>
    public static string Says(World w, Fleet f)
    {
        var a = Read(w, f);
        if (a == null) return f.LaidUp ? "Laid up: no crews, no readiness." : $"Readiness {f.Readiness}: unchanged in the years the staff has kept its account.";
        string Year(int t) => t == w.Turn ? "this year" : $"in year {t}";
        return $"Readiness {a.Now}. It was {a.From} {Year(a.Since)}. Since then: " + string.Join(", ", a.Causes.Select(Part)) + ".";
    }

    /// <summary>One cause with its figure: "dry tanks −45 (three years)".</summary>
    public static string Part(Cause c) => $"{c.Words} {Signed(c.Delta)}" + (c.Years > 1 ? $" ({Counted.Years(c.Years)})" : "");

    /// <summary>A figure with its sign, the true minus for a fall.</summary>
    public static string Signed(int n) => n < 0 ? "−" + (-n) : "+" + n;

    /// <summary>The causes in short, for a line on a card: where the account starts, the two largest, and the rest in one figure, so that
    /// they add up to the readiness it has now ("from 60 in year 6: a refit +79, rest and drill at anchor +34 and 4 other causes −131"; round 3, the war
    /// gamer: "readiness 42 (a refit +79, rest and drill at anchor +34)" did not sum).</summary>
    public static string Short(World w, Fleet f, int most = 2)
    {
        var a = Read(w, f); if (a == null) return "";
        var top = a.Causes.Take(most).ToList(); int rest = a.Now - a.From - top.Sum(c => c.Delta), others = a.Causes.Count - top.Count;
        string year = a.Since == w.Turn ? "this year" : $"in year {a.Since}";
        var parts = top.Select(c => $"{c.Words} {Signed(c.Delta)}").ToList();
        if (rest != 0) parts.Add($"{(others == 1 ? "one other cause" : $"{others} other causes")} {Signed(rest)}");
        return $"from {a.From} {year}: " + (parts.Count > 1 ? string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1] : parts.FirstOrDefault() ?? "");
    }
}
