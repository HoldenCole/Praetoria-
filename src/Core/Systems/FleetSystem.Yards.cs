using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The yards' work (docs/MILITARY.md, "The shipyard"; round 1, J-05: "Expected build time, and no building at a yard under the enemy's
/// guns"). A class of hull takes its months to build (a corvette a season, a frigate half a year, a cruiser a year, a carrier a year and a
/// half, a battleship two): the hulls laid down in a year are worked through the months of that year as it turns, and join the squadron
/// in the yard's system in the season they are done. A build of more than a year is paid by the year: one share as it is laid down, one as
/// each later year of work begins; a year the house cannot pay, the yard waits. No hull is laid down at a yard under an enemy's guns (a
/// siege of the holding, or an enemy fleet lying in its system), and a yard under them does no work that year; a yard taken from the house
/// loses what was on its slips. RNG-free.
/// </summary>
public sealed partial class FleetSystem
{
    /// <summary>The counter that numbers the yards' orders.</summary>
    public const string YardOrdersCounter = "yard_orders";

    /// <summary>Why no hull may be laid down at, or built by, the holding's yard now: "The yard at Ember Shoal is under House Thalen's
    /// guns", or null when no enemy's guns are on it.</summary>
    public static string? UnderGuns(World w, Holding h)
    {
        string yard = $"The yard at {w.Galaxy?.System(h.SystemId)?.Name ?? h.Name}";
        if (w.Sieges.TryGetValue(h.Id, out var s)) return $"{yard} is under {Counted.Whose(w.House(s.BesiegerId)?.Name ?? s.BesiegerId)} guns";
        var foe = w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.Strength > 0 && f.SystemId == h.SystemId && f.OwnerId != h.OwnerId && w.AtWar(f.OwnerId, h.OwnerId))
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        return foe != null ? $"{yard} is under {Counted.Whose(w.House(foe.OwnerId)?.Name ?? foe.OwnerId)} guns" : null;
    }

    /// <summary>How many yearly payments a build of <paramref name="months"/> is paid in: one a year of work, one at least.</summary>
    public static int InstalmentsFor(int months) => Math.Max(1, (months + 11) / 12);

    /// <summary>One year's share of <paramref name="price"/> paid in <paramref name="instalments"/>: the price divided, rounded up, so the
    /// shares never come to less than the price.</summary>
    public static Resources Share(Resources price, int instalments)
    {
        var r = new Resources();
        foreach (var k in Resource.All) r.Set(k, (price.Get(k) + instalments - 1) / Math.Max(1, instalments));
        return r;
    }

    /// <summary>When an order's hulls will be done if the yard works without a stop from now: "the summer of year 9". From the action phase
    /// of a year, the work left starts at the year's first month.</summary>
    public static string ReadyWhen(World w, YardOrder o)
    {
        int left = Math.Max(1, o.Months - o.Done), at = left - 1;
        return $"the {Season(at % 12)} of year {w.Turn + at / 12}";
    }

    /// <summary>What the yards of <paramref name="houseId"/> have on their slips, oldest first.</summary>
    public static IEnumerable<YardOrder> OnSlips(World w, string houseId) => w.YardOrders.Where(o => o.HouseId == houseId);

    /// <summary>The orders the yards will launch for a house as the year turns, read ahead as <see cref="Yards"/> will work them: paid for the
    /// year, not under an enemy's guns, and done within it. Their keep is billed that turn, so the year ahead counts it.</summary>
    public static IEnumerable<YardOrder> Launching(World w, string houseId) => w.YardOrders.Where(o => o.HouseId == houseId && o.Count > 0
        && w.Holding(o.HoldingId) is { } h && h.OwnerId == houseId && UnderGuns(w, h) == null && o.Paid * 12 > o.Done && o.Done + 12 >= o.Months);

    /// <summary>The yards' year, as it turns: each order is worked (or waits), paid for its next year, and its hulls join when they are done.</summary>
    public void Yards(World w)
    {
        foreach (var o in w.YardOrders.ToList())
        {
            var h = w.Holding(o.HoldingId); var house = w.House(o.HouseId);
            string yard = w.Galaxy?.System(o.SystemId)?.Name ?? o.SystemId, what = o.Count == 1 ? o.ClassName.ToLowerInvariant() : Counted.Of(o.Count, o.ClassName.ToLowerInvariant());
            bool mine = o.HouseId == w.Protagonist?.HouseId;
            if (house == null || h == null || h.OwnerId != o.HouseId)
            {
                w.YardOrders.Remove(o);
                string lost = $"The {what} on the slips at {yard} {(o.Count == 1 ? "was" : "were")} lost with the yard.";
                w.Log(lost); if (mine) w.Tell("warn", $"The {what} on the slips at {yard} {(o.Count == 1 ? "is" : "are")} lost with the yard.", "military");
                continue;
            }
            if (UnderGuns(w, h) is { } guns) { o.Stopped = guns + ": no work was done there this year"; continue; }
            if (o.Paid * 12 <= o.Done) { o.Stopped = "the yard waited for its pay"; Due(w, o, house, yard, what, mine); continue; }   // the year's share was not paid: no work, and it is asked again
            int at = Math.Min(12, o.Months - o.Done) - 1;   // the month of the year the work is done, when it is done this year
            o.Done = Math.Min(o.Months, o.Done + 12); o.Stopped = "";
            if (o.Done >= o.Months) { w.YardOrders.Remove(o); Launch(w, o, house, h, Season(at)); continue; }
            if (o.Paid * 12 <= o.Done) Due(w, o, house, yard, what, mine);   // the next year's share is due as that year of work begins
        }
    }

    /// <summary>Ask the next year's share of an order: paid when the treasury holds it, else the yard waits a year and says so.</summary>
    private static void Due(World w, YardOrder o, House house, string yard, string what, bool mine)
    {
        if (o.Paid >= o.Instalments) return;
        if (house.Treasury.CanAfford(o.Instalment)) { PayShare(w, house, o); o.Paid++; return; }
        string waits = $"The yard at {yard} waited for the next share of the {what} on its slips: {house.Treasury.Short(o.Instalment)}.";
        w.Log(waits); if (mine) w.Tell("warn", $"The yard at {yard} waits for the next share of the {what} on its slips: {house.Treasury.Short(o.Instalment)}.", "military");
    }

    /// <summary>Pay one share of an order, less what the house's own shipwright saves of its materials (docs/COURT.md).</summary>
    public static void PayShare(World w, House house, YardOrder o)
    {
        long was = house.Treasury.Total;
        house.Treasury.Spend(o.Instalment);
        Presentation.TurnStages.NoteSince(w, house, $"The yard's share of {Counted.Of(o.Count, o.ClassName.ToLowerInvariant())} on the slips", was);   // named in the year's book (J-02)
        house.Treasury.Materials += o.Instalment.Materials * CourtSystem.ShipwrightPct(w, house.Id) / 100;
        house.Treasury.ClampNonCredit();
    }

    /// <summary>The hulls are done: they join the house's squadron lying in the yard's system, or found one there.</summary>
    private void Launch(World w, YardOrder o, House house, Holding h, string season)
    {
        var fleet = Commands.RaiseFleetCommand.Join(w, house, h, o.ClassId, o.Count, _rules.DefaultClass);
        string text = o.Count == 1 ? $"{fleet.Name} took on a {o.ClassName.ToLowerInvariant()} at {h.Name}, built in the {season} ({Counted.Hulls(fleet.Strength)})."
            : $"{fleet.Name} took on {Counted.Of(o.Count, o.ClassName.ToLowerInvariant())} at {h.Name}, built in the {season} ({Counted.Hulls(fleet.Strength)}).";
        w.Log(text);
        if (o.HouseId == w.Protagonist?.HouseId) w.Tell("info", text, "military", fleet.Id);
    }
}
