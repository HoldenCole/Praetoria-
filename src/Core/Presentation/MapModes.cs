using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Praetoria.Core.Galaxy;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The map's six overlays (docs/QOL_PLAYTEST.md, item 21; docs/GALAXY.md, "Map modes"): who is hostile to you, where the deposits lie,
/// where the worlds are restless, how grown they are and how lawless their lanes (docs/ALIVE_PLAN.md, item 5), and the war (round 1, J-04). Each colours a system's cell by what is said here, so the map, its key and its tooltips agree.
/// </summary>
public static class MapModes
{
    /// <summary>A holder's stance toward you, from yours through at war: what the Diplomacy mode colours.</summary>
    public const string Mine = "mine", War = "war", Hostile = "hostile", Cool = "cool", Neutral = "neutral", Warm = "warm", Friend = "friend";
    /// <summary>The ties that stand above a head's regard (docs/ALIVE_PLAN.md, item 5; the map audit, K7: "borders show no alliance, truce
    /// or client"): a house that is your client, your house's patron, a house a peace binds to a truce with yours.</summary>
    public const string Client = "client", Patron = "patron", Truce = "truce";

    /// <summary>The stances in the order the key lists them.</summary>
    public static readonly IReadOnlyList<string> Stances = new[] { Mine, Client, Patron, Friend, Warm, Neutral, Truce, Cool, Hostile, War };

    /// <summary>A tie and not a regard: the key lists it only where some house holds a world with it (<see cref="KeyStances"/>).</summary>
    public static bool Bound(string stance) => stance is Client or Patron or Truce;

    /// <summary>Where a holder stands with your house: yours, at war, your client or your patron, under a truce with you, or else by what
    /// its head thinks of yours (<see cref="DealingsSystem.RegardOf"/>, on the one scale of <see cref="Regard"/>): a friend from 30, well
    /// disposed from 10, cool from −10, hostile from −30. "" for a world nobody holds.</summary>
    public static string Stance(World w, string mine, string? holder)
    {
        if (string.IsNullOrEmpty(holder)) return "";
        if (holder == mine) return Mine;
        if (w.AtWar(mine, holder)) return War;
        var of = w.House(holder); var toward = w.House(mine);
        if (of == null || toward == null) return Neutral;
        if (of.PatronId == mine) return Client;
        if (toward.PatronId == holder) return Patron;
        if (FleetSystem.Truce(w, mine, holder) != null) return Truce;
        int r = DealingsSystem.RegardOf(w, of, toward);
        return r <= -Regard.Friend ? Hostile : r <= -Regard.Disposed ? Cool : r >= Regard.Friend ? Friend : r >= Regard.Disposed ? Warm : Neutral;
    }

    /// <summary>A stance in words, for the key and the tooltip.</summary>
    public static string Say(string stance) => stance switch
    {
        Mine => "yours", War => "at war with you", Hostile => "hostile to you", Cool => "cool toward you",
        Warm => "well disposed to you", Friend => "a friend to you", Neutral => "indifferent to you",
        Client => "your house's client", Patron => "your house's patron", Truce => "under a truce with you", _ => "held by no one"
    };

    /// <summary>A holder's stance in words for a world's note: as <see cref="Say(string)"/>, a truce with the year it runs to.</summary>
    public static string Says(World w, string mine, string? holder, string stance) =>
        stance == Truce && !string.IsNullOrEmpty(holder) && FleetSystem.Truce(w, mine, holder) is { } t ? $"under a truce with you until year {t.TruceUntil}" : Say(stance);

    /// <summary>The stances the key lists: every regard, and a tie only where some house holds a world with it, so the key stays short.</summary>
    public static IEnumerable<string> KeyStances(World? w, string mine)
    {
        var held = w == null ? new HashSet<string>() : w.Holdings.Values.Where(h => h.IsPlanet && !string.IsNullOrEmpty(h.OwnerId)).Select(h => h.OwnerId).Distinct()
            .Select(o => Stance(w, mine, o)).ToHashSet();
        return Stances.Where(st => !Bound(st) || held.Contains(st));
    }

    /// <summary>How rich a system's deposits are, all told: the sum of their richness, each from 1 to 3.</summary>
    public static int Richness(StarSystem s) => s.Deposits.Values.Sum();

    /// <summary>How restless a world is for the Unrest mode, from 0 to 1: the unrest itself, out of 100, any rebellion at the top.</summary>
    public static double Restless(int unrest, bool rebellion) => rebellion ? 1 : Math.Clamp(unrest / 100.0, 0, 1);

    // ---------------- the Prosperity mode (docs/ALIVE_PLAN.md, item 5: "the house's domain visible: its worlds grown, its works standing") ----------------

    /// <summary>How grown a world is, for the Prosperity mode: lean under 35, thriving from 75, middling between.</summary>
    public const string Lean = "lean", Middling = "middling", Thriving = "thriving";
    public const int LeanUnder = 35, ThrivingFrom = Economy.ThrivingAt;   // lean where the steward calls a world in a poor way; thriving where it draws people
    /// <summary>The kinds in the order the key lists them.</summary>
    public static readonly IReadOnlyList<string> GrownKinds = new[] { Thriving, Middling, Lean };
    public static string Grown(int prosperity) => prosperity < LeanUnder ? Lean : prosperity >= ThrivingFrom ? Thriving : Middling;
    /// <summary>A kind in words, for the key.</summary>
    public static string SayGrown(string kind) => kind switch
    {
        Thriving => $"thriving: prosperity {ThrivingFrom} and more", Lean => $"lean: prosperity under {LeanUnder}", _ => "middling"
    };

    /// <summary>A world's prosperity for the mode's note: where it is and where it settles, and on a world of your house's what stands
    /// there, the buildings on the world and the works your house has raised in its system.</summary>
    public static string ProsperitySays(World w, Economy? econ, Holding h, string mine)
    {
        if (w.Galaxy?.RingOf(h.SystemId) == Ring.Beyond && h.OwnerId != mine) return h.Prosperity.ToString();   // a foreign world's prospects are not the Reach's to reckon
        int target = econ?.ProsperityTarget(w, h) ?? h.Prosperity;
        string says = target == h.Prosperity ? $"{h.Prosperity}, and settled there" : $"{h.Prosperity}, settling at {target}";
        if (h.OwnerId != mine) return says;
        int works = SystemWorks.In(w, h.SystemId).Count(x => x.BuiltBy == mine);
        var stands = new List<string>();
        if (h.Buildings.Count > 0) stands.Add(Counted.Of(h.Buildings.Count, "building"));
        if (works > 0) stands.Add(Counted.Of(works, "work") + " in the system");
        return says + (stands.Count == 0 ? "; nothing built there yet" : "; " + string.Join(" and ", stands) + " standing");
    }

    // ---------------- the Lawlessness mode (docs/ALIVE_PLAN.md, item 5: "a lawlessness layer") ----------------

    /// <summary>How lawless a region's lanes are, for the Lawlessness mode: raided where raiders gather (from
    /// <see cref="PirateSystem.SpawnLawlessness"/>), kept where they break up (under <see cref="PirateSystem.DissolveLawlessness"/>), unsettled
    /// between.</summary>
    public const string Kept = "kept", Unsettled = "unsettled", Raided = "raided";
    /// <summary>The kinds in the order the key lists them.</summary>
    public static readonly IReadOnlyList<string> LawKinds = new[] { Raided, Unsettled, Kept };
    /// <summary>The good the Trade mode opens on: the one whose price parts most between the regions.</summary>
    public static string TradeGood(World w, Data.MarketCatalog cat) => cat.Goods.OrderByDescending(d => w.Market?.Good(d.Id) is { Local.Count: > 1 } g ? g.Local.Values.Max() / Math.Max(0.01, g.Local.Values.Min()) : 0).ThenBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
    public static string Lawless(int lawlessness) =>
        lawlessness >= PirateSystem.SpawnLawlessness ? Raided : lawlessness >= PirateSystem.DissolveLawlessness ? Unsettled : Kept;
    /// <summary>A kind in words, for the key.</summary>
    public static string SayLawless(string kind) => kind switch
    {
        Raided => $"raided: lawlessness {PirateSystem.SpawnLawlessness} and more, where raiders gather",
        Unsettled => $"unsettled: lawlessness {PirateSystem.DissolveLawlessness} to {PirateSystem.SpawnLawlessness - 1}",
        _ => $"kept: lawlessness under {PirateSystem.DissolveLawlessness}"
    };

    /// <summary>The share of what a world, a claim or a venture earns in credits and materials that the raiders on its lanes take, in the
    /// hundred: half the lawlessness (<see cref="Economy"/>'s toll, <c>(200 − lawlessness) / 200</c>).</summary>
    public static int RaidersTake(int lawlessness) => Math.Clamp(lawlessness, 0, 100) / 2;

    /// <summary>A region's lanes for the mode's note: the lawlessness and what the raiders take of it, and what keeps it down there now: the
    /// hulls lying in the region (<see cref="RegionSystem.LawlessnessFleetRelief"/> a year each, up to <see cref="RegionSystem.LawlessnessFleetCap"/>)
    /// and the beacons raised on its lanes (<see cref="LateSinks.BeaconRelief"/> a year a chain); and where the lanes are unsettled or raided and
    /// take another chain, what one would do and cost. "" for a region outside the Reach.</summary>
    public static string LawSays(World w, string regionId)
    {
        if (w.Galaxy?.ReachRegions.FirstOrDefault(r => r.Id == regionId) is not { } region) return "";
        int law = RegionSystem.StateOf(w, regionId).Lawlessness;
        string says = $"{region.Name}: lawlessness {law}" + (RaidersTake(law) > 0 ? $"; the raiders take {RaidersTake(law)} in the hundred of what its worlds and ventures earn in credits and materials" : "")
            + (law >= PirateSystem.SpawnLawlessness ? "; raiders gather on its lanes" : "");
        int lying = RegionSystem.ParkedHulls(w, regionId), hulls = Math.Min(RegionSystem.LawlessnessFleetCap, lying), chains = LateSinks.Beacons(w, regionId);
        var eases = new List<string>();
        if (hulls > 0) eases.Add($"{Counted.Hulls(lying)} lying in the region ease it {hulls * RegionSystem.LawlessnessFleetRelief} a year" + (lying > hulls ? $", as much as hulls can" : ""));
        if (chains > 0) eases.Add($"{(chains == 1 ? "a chain" : Counted.Of(chains, "chain"))} of beacons {(chains == 1 ? "eases" : "ease")} it {LateSinks.BeaconReliefIn(w, regionId)} a year");
        // where the lanes want keeping, the late money that keeps them (docs/WEALTH.md, "To spend on, late: what lasts")
        string beacons = law >= PirateSystem.DissolveLawlessness && chains < LateSinks.BeaconsMost
            ? $". A chain of beacons would take it down {Math.Min(LateSinks.BeaconAtOnce, law)} at once and {LateSinks.BeaconRelief} more a year for good, for {Money.Credits(LateSinks.BeaconCostIn(w, regionId))} (the House window, To spend on)" : "";
        return says + (eases.Count > 0 ? "; " + string.Join(", and ", eases) : "") + beacons;
    }

    // ---------------- the Military mode (round 1, J-04) ----------------

    /// <summary>What the Military mode colours a system by, the first that holds: a siege in it, a hostile fleet your captains report there,
    /// a front (a world of yours and an enemy's a lane apart), your fleets' supply, and the reach of the fuel in your tanks.</summary>
    public const string Siege = "siege", Foe = "foe", Front = "front", Supplied = "supply", FuelReach = "fuel";
    /// <summary>The kinds in the order the key lists them.</summary>
    public static readonly IReadOnlyList<string> MilitaryKinds = new[] { Siege, Foe, Front, Supplied, FuelReach };
    /// <summary>One system under the Military mode: its kind, how strongly it is coloured (0 to 1), and the line its note says.</summary>
    public sealed record MilitaryCell(string Kind, double Strength, string Says);
    /// <summary>The lanes a navy at war makes in a year, for the fuel's reach: two, on the rim's common lanes.</summary>
    public const int FuelLanesAYear = 2, FuelReachMost = 8;

    /// <summary>A kind in words, for the key.</summary>
    public static string SayMilitary(string kind) => kind switch
    {
        Siege => "a siege, by its clock", Foe => "hostile fleets, by their hulls as reported", Front => "a front: yours and an enemy's a lane apart",
        Supplied => "your fleets are in supply", FuelReach => "within your fuel's reach at war", _ => ""
    };

    /// <summary>The Military mode's colour for every system it touches (others are left out): sieges with their clock, hostile fleets by
    /// what your captains report (fogged by intelligence, as the map's own marks are), fronts, supply from your worlds, depots and campaign,
    /// and how far the helium-3 in your tanks and depots carries the navy at war (the years it lasts at the war's rate, two lanes a year).</summary>
    public static Dictionary<string, MilitaryCell> Military(World w, FleetSystem fs, string mine)
    {
        var cells = new Dictionary<string, MilitaryCell>(StringComparer.Ordinal); var g = w.Galaxy; if (g == null) return cells;
        var nodes = GalaxyProjection.Nodes(w); var byId = nodes.ToDictionary(n => n.SystemId, StringComparer.Ordinal);
        var enemies = w.EnemiesOf(mine).ToHashSet();
        string Name(string? house) => house == PirateSystem.HouseId ? "Raiders" : w.House(house ?? "")?.Name ?? house ?? "";
        void Put(string sys, string kind, double strength, string says) { if (!cells.ContainsKey(sys)) cells[sys] = new MilitaryCell(kind, Math.Clamp(strength, 0, 1), says); }
        foreach (var s in w.Sieges.Values.OrderBy(s => s.HoldingId, StringComparer.Ordinal))
        {
            if (w.Holding(s.HoldingId) is not { SystemId.Length: > 0 } h) continue;
            Put(h.SystemId, Siege, s.Turns / (double)Math.Max(1, s.Required), $"{Name(s.BesiegerId)} besieges {h.Name}: {FleetSystem.ClockShort(w, s)}, unless the sky is cleared");   // the one clock (round 2, H-06)
        }
        foreach (var at in GalaxyProjection.Fleets(w).Where(f => !f.IsPlayer && (f.OwnerHouseId == PirateSystem.HouseId || enemies.Contains(f.OwnerHouseId))).GroupBy(f => f.SystemId).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            int hulls = at.Sum(f => f.Strength); var top = at.OrderByDescending(f => f.Strength).ThenBy(f => f.FleetId, StringComparer.Ordinal).First();
            Put(at.Key, Foe, 0.25 + hulls / 30.0, $"{Name(top.OwnerHouseId)}: {Counted.Hulls(hulls)} as reported, {top.Confidence} in a hundred sure" + (at.Count() > 1 ? $", in {Counted.Fleets(at.Count())}" : ""));
        }
        foreach (var n in nodes.Where(n => n.OwnerHouseId != null && (n.OwnerHouseId == mine || enemies.Contains(n.OwnerHouseId!))).OrderBy(n => n.SystemId, StringComparer.Ordinal))
        {
            var across = g.Neighbors(n.SystemId).Select(x => byId.GetValueOrDefault(x)).FirstOrDefault(o => o?.OwnerHouseId != null && (n.OwnerHouseId == mine ? enemies.Contains(o.OwnerHouseId!) : o.OwnerHouseId == mine));
            if (across != null) Put(n.SystemId, Front, 0.6, n.OwnerHouseId == mine ? $"A front: {across.Name}, {Name(across.OwnerHouseId)}'s, lies a lane off" : $"A front: {Name(n.OwnerHouseId)}'s, a lane from your {across.Name}");
        }
        var fed = fs.Supplied(w, mine);
        foreach (var n in nodes.Where(n => fed.Contains(n.SystemId)).OrderBy(n => n.SystemId, StringComparer.Ordinal)) Put(n.SystemId, Supplied, 0.5, "In supply: your fleets are fed here");
        // the fuel's reach: from every world of yours, as many lanes as the tanks and depots keep the navy at war, two lanes a year
        var plan = FuelPlan.For(w, fs.Rules, mine, 0);
        int stock = (w.House(mine)?.Treasury.Helium3 ?? 0) + plan.Depot, years = plan.BillAtWar <= 0 ? FuelReachMost : stock / plan.BillAtWar;
        int range = Math.Clamp(years * FuelLanesAYear, 1, FuelReachMost);
        var dist = new Dictionary<string, int>(StringComparer.Ordinal); var q = new Queue<string>();
        foreach (var n in nodes.Where(n => n.OwnerHouseId == mine).OrderBy(n => n.SystemId, StringComparer.Ordinal)) { dist[n.SystemId] = 0; q.Enqueue(n.SystemId); }
        while (q.Count > 0) { var cur = q.Dequeue(); if (dist[cur] >= range) continue; foreach (var x in g.Neighbors(cur).OrderBy(x => x, StringComparer.Ordinal)) if (!dist.ContainsKey(x)) { dist[x] = dist[cur] + 1; q.Enqueue(x); } }
        string reach = plan.BillAtWar <= 0 ? "the navy burns nothing at war" : years == 0 ? "the tanks keep the navy at war less than a year" : $"the tanks keep the navy at war {Counted.Years(years)}";
        foreach (var (sys, d) in dist.OrderBy(x => x.Key, StringComparer.Ordinal)) Put(sys, FuelReach, 0.5 - 0.4 * d / Math.Max(1, range), "Within the fuel's reach, " + (d == 0 ? "at a world of yours" : Counted.Lanes(d) + " out") + $": {reach}");
        return cells;
    }
}
