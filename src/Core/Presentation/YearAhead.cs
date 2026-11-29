using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The year ahead (docs/MONEY.md, "Which year a figure belongs to"): what the turn at the end of this year will add to each of the
/// house's stores or take from it, before anything the head does in the year. It is the standing ledger (worlds, ventures, fleets and
/// their fuel, the loan's instalment, charters and the rest, GDD §17) less what goes out this year only (the next share of what is being
/// built, hastening, tutors, allowances, the household's keep, a relative's own earnings paid over to them), and of manpower no more
/// than the worlds can muster. The top bar's small figures are this; so are "the year ahead" on the House window and the Exchange, the
/// question End Year asks, the warning before ruin, and what the year in brief says the top bar foretold. Its lines add up to its figure
/// for every good (<see cref="Lines"/>). Amounts are in the books' units: hundreds of credits. Read only.
/// </summary>
public sealed class YearAhead
{
    /// <summary>One line of the year ahead for one good: what it is, its kind (a ledger line's kind; <see cref="OnceKind"/> for what goes
    /// out this year only, <see cref="MusterKind"/> for the men the worlds cannot keep), and by how much.</summary>
    public sealed record Line(string What, string Kind, int By)
    {
        /// <summary>It goes out this year only: the work ends, the tutor leaves, the allowance is changed.</summary>
        public bool Once => Kind == OnceKind;
    }
    public const string OnceKind = "once", MusterKind = "muster";

    /// <summary>The standing ledger, fleets and their fuel included: what the house clears each year while nothing changes.</summary>
    public Ledger Ledger { get; }
    /// <summary>What goes out this year only (<see cref="HouseAccounts.Outgoings"/>).</summary>
    public IReadOnlyList<(string what, Resources cost)> Outgoings { get; }
    /// <summary>The year ahead for each good: the standing ledger less this year's outgoings, manpower kept to what the worlds can muster.
    /// The top bar's small figures.</summary>
    public Resources Net { get; }
    /// <summary>Manpower the year would bring that the worlds cannot keep, or that stands down from more than they can (0 or more).</summary>
    public int Unmustered { get; }
    /// <summary>What the house's worlds can muster.</summary>
    public int Muster { get; }

    private YearAhead(House house, HoldingCatalog holdings, World w, Ledger ledger, List<(string what, Resources cost)> outs)
    {
        Ledger = ledger; Outgoings = outs;
        var net = new Resources();
        foreach (var r in Resource.All) net.Set(r, ledger.Net.Get(r) - outs.Sum(o => o.cost.Get(r)));
        Muster = Economy.MusterCap(w, house.Id, holdings);
        int settled = Economy.MusterSettle(house.Treasury.Manpower, net.Manpower, Muster) - house.Treasury.Manpower;
        Unmustered = net.Manpower - settled; net.Manpower = settled;
        Net = net;
    }

    /// <summary>The year ahead of a house, or null in a game with no economy (the Academy, a hand-built test world).</summary>
    public static YearAhead? For(World w, HoldingCatalog holdings, Economy? economy, FleetSystem? fleets, House house)
    {
        if (economy == null) return null;
        return new YearAhead(house, holdings, w, economy.Compute(w, house.Id, fleets), HouseAccounts.Outgoings(w, holdings, house, economy));
    }
    /// <summary>The year ahead of the player's house in a running game.</summary>
    public static YearAhead? For(TurnController tc, ContentDatabase content) =>
        tc.World.Protagonist is { } p && tc.World.House(p.HouseId) is { } house ? For(tc.World, content.Holdings, tc.Economy, tc.Fleets, house) : null;

    /// <summary>What the standing ledger clears a year of a good, the loan's instalment and the fleets included, before what goes out
    /// this year only.</summary>
    public int Standing(string resource) => Ledger.Net.Get(resource);
    /// <summary>What goes out this year only of a good (0 or more).</summary>
    public int ThisYearOnly(string resource) => Outgoings.Sum(o => o.cost.Get(resource));
    /// <summary>The loan's instalment this year (0 or more), one of the standing ledger's lines.</summary>
    public int Instalment => -Ledger.Lines.Where(l => l.Kind == "loan" && l.Source == "loan instalment").Sum(l => l.Delta.Credits);

    /// <summary>Every line that moves a good in the year ahead, the largest first: the standing ledger's, what goes out this year only, and
    /// for manpower what the worlds cannot keep. They add up to <see cref="Net"/> for that good.</summary>
    public IReadOnlyList<Line> Lines(string resource)
    {
        var list = new List<Line>();
        foreach (var l in Ledger.Lines) { int by = l.Delta.Get(resource); if (by != 0) list.Add(new Line(l.Source, l.Kind, by)); }
        foreach (var (what, cost) in Outgoings) { int by = -cost.Get(resource); if (by != 0) list.Add(new Line(what, OnceKind, by)); }
        if (resource == Resource.Manpower && Unmustered != 0) list.Add(new Line("more than your worlds can muster", MusterKind, -Unmustered));
        return list.OrderByDescending(l => Math.Abs(l.By)).ThenBy(l => l.What, StringComparer.Ordinal).ToList();
    }

    /// <summary>The lines of a good for a tooltip, at most <paramref name="most"/> of them: the largest each on its own, and the smallest
    /// together as one line with their sum (its count in <see cref="Line.What"/>), so a long ledger still adds up on a screen.</summary>
    public IReadOnlyList<Line> Shown(string resource, int most = 12)
    {
        var all = Lines(resource); if (all.Count <= most) return all;
        var kept = all.Take(most - 1).ToList(); var rest = all.Skip(most - 1).ToList();
        kept.Add(new Line(Praetoria.Core.Counted.Of(rest.Count, "smaller", "line"), "rest", rest.Sum(l => l.By)));
        return kept;
    }
}
