using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Three more late uses of a rich house's coin, each lasting and each said with its price and what it does before it is paid
/// (docs/WEALTH.md, "To spend on, late: what lasts"; the persona loop, round 3: "late game has nothing to buy"):
/// <list type="bullet">
/// <item><b>A foundation</b> (<see cref="FoundRefusal"/>): an institution kept in the house's name that one estate owes it to, one of
/// each: a hospital for the commons, a school of navigation for the merchants, a home for old crews for the officers, a hall of the
/// founding families for the old blood, a chair of law for the magistrates, a fund for the settlers of the rim for the frontier. That
/// estate's mark rises by <see cref="FoundationMark"/> for good, and its approval moves toward it as it moves toward what the laws say.</item>
/// <item><b>Beacons on the lanes</b> (<see cref="BeaconRefusal"/>): a chain of beacons and watch-stations along a region's lanes, whoever
/// raises it: its lawlessness falls at once and by <see cref="BeaconRelief"/> more every year for good, as a hull parked there keeps it
/// down. Two chains to a region.</item>
/// <item><b>A hall of the house</b> (<see cref="HallRefusal"/>): the house's records, portraits and honours kept at the capital. Its
/// legitimacy never opens a year below <see cref="HallFloor"/>.</item>
/// </list>
/// RNG-free.
/// </summary>
public static partial class LateSinks
{
    // ---------------------------------------------------------------- a foundation for an estate

    public const int FoundationCost = 120, FoundationMark = 15, FoundationLegitimacy = 2;
    public const string FoundationsCounter = "foundations_made";
    public static string FoundedKey(string houseId, string estateId) => $"founded:{houseId}:{estateId}";
    public static string FoundedYearKey(string houseId) => "founded_year:" + houseId;
    /// <summary>The institution an estate owes a house for: named for what it is, with no name of a person in it.</summary>
    public static string FoundationName(string estateId) => estateId switch
    {
        "commons" => "a hospital at the capital",
        "merchants" => "a school of navigation",
        "officers" => "a home for old crews",
        "old_blood" => "a hall of the founding families",
        "magistrates" => "a chair of law at the capital",
        "frontier" => "a fund for the settlers of the rim",
        _ => "a foundation",
    };
    /// <summary>Whether the house has founded the institution of this estate, and the year it did.</summary>
    public static bool Founded(World w, string houseId, string estateId) => w.WorldCounters.ContainsKey(FoundedKey(houseId, estateId));
    public static int FoundedIn(World w, string houseId, string estateId) => w.Counter(FoundedKey(houseId, estateId));
    /// <summary>What a foundation adds to the mark an estate's approval of a house moves toward: <see cref="FoundationMark"/> once founded.</summary>
    public static int FoundationMarkOf(World w, string houseId, string estateId) => Founded(w, houseId, estateId) ? FoundationMark : 0;

    public static string? FoundRefusal(World w, Character? me, string estateId, PolicyCatalog? policies)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house founds in its name";
        if (policies?.Estate(estateId) is null) return "no such estate";
        if (Founded(w, mine.Id, estateId)) return $"your house founded {FoundationName(estateId)} in year {FoundedIn(w, mine.Id, estateId)}";
        if (w.Counter(FoundedYearKey(mine.Id)) == w.Turn + 1) return "your house has founded one this year";
        return mine.Treasury.Credits >= FoundationCost ? null : $"needs {Money.Credits(FoundationCost)} and the house has {Money.Held(mine.Treasury)}";
    }
    /// <summary>The foundation in words, as its confirm says it: the price, what the estate thinks and how fast, and the legitimacy.</summary>
    public static string FoundSays(World w, House mine, string estateId, PolicyCatalog policies)
    {
        var e = policies.Estate(estateId); string who = e != null ? e.Name.ToLowerInvariant() : "the estate", name = FoundationName(estateId);
        int now = PolicySystem.Approval(w, mine.Id, estateId);
        return $"{Cap(name)}, kept in your house's name, for {Money.Credits(FoundationCost)}: {who} think {FoundationMark} the better of your house for as long as it stands, which is for good."
            + $" Their approval moves toward it by {PolicySystem.DriftStep} a year, as it moves toward what your laws say: it is {Counted.Signed(now)} now, and past {PolicySystem.Loyal} they are loyal."
            + $" Legitimacy +{FoundationLegitimacy}. One of each, and one a year.";
    }
    public static void Found(World w, House mine, string estateId, PolicyCatalog policies)
    {
        string name = FoundationName(estateId);
        mine.Treasury.Credits -= FoundationCost; w.WorldCounters[FoundedKey(mine.Id, estateId)] = w.Turn; w.WorldCounters[FoundedYearKey(mine.Id)] = w.Turn + 1;
        LegitimacyBook.Move(w, mine, FoundationLegitimacy, LegitimacyBook.Laws, $"{Cap(name)}, founded in the house's name");
        w.WorldCounters[FoundationsCounter] = w.Counter(FoundationsCounter) + 1;
        w.Log($"{mine.Name} founded {name}, {Money.Credits(FoundationCost)}: {(policies.Estate(estateId)?.Name ?? "the estate").ToLowerInvariant()} would remember whose it was.");
    }

    // ---------------------------------------------------------------- beacons on a region's lanes

    public const int BeaconCost = 100, BeaconMoreCost = 150, BeaconRelief = 2, BeaconsMost = 2, BeaconAtOnce = 5, BeaconRegard = 4, BeaconLegitimacy = 1;
    public const string BeaconsCounter = "beacon_chains_raised";
    public static string BeaconsKey(string regionId) => "beacons:" + regionId;
    public static string BeaconYearKey(string houseId) => "beacons_year:" + houseId;
    /// <summary>The chains of beacons on a region's lanes, whoever raised them.</summary>
    public static int Beacons(World w, string regionId) => w.Counter(BeaconsKey(regionId));
    /// <summary>What the next chain in a region costs, in the books' hundreds: the second is dearer.</summary>
    public static int BeaconCostIn(World w, string regionId) => Beacons(w, regionId) == 0 ? BeaconCost : BeaconMoreCost;
    /// <summary>What a region's beacons keep off its lawlessness every year (RegionSystem.Tick).</summary>
    public static int BeaconReliefIn(World w, string regionId) => Beacons(w, regionId) * BeaconRelief;

    public static string? BeaconRefusal(World w, Character? me, string regionId)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house raises beacons in its name";
        var region = w.Galaxy?.Region(regionId); if (region == null || region.Ring == Galaxy.Ring.Beyond) return "choose a region of the Reach";
        if (Beacons(w, regionId) >= BeaconsMost) return $"{region.Name} has its {BeaconsMost} chains of beacons already";
        if (w.Counter(BeaconYearKey(mine.Id)) == w.Turn + 1) return "your house has raised a chain this year";
        int cost = BeaconCostIn(w, regionId);
        return mine.Treasury.Credits >= cost ? null : $"needs {Money.Credits(cost)} and the house has {Money.Held(mine.Treasury)}";
    }
    /// <summary>The houses whose worlds are in a region, but this one: they think the better of the house that lights its lanes.</summary>
    private static List<House> HousesIn(World w, string regionId, string but) =>
        w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != but && w.Galaxy?.System(h.SystemId)?.RegionId == regionId).Select(h => h.OwnerId).Distinct()
            .Select(w.House).OfType<House>().Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    public static string BeaconSays(World w, House mine, string regionId)
    {
        var region = w.Galaxy?.Region(regionId); string name = region?.Name ?? "the region"; int law = RegionSystem.StateOf(w, regionId).Lawlessness, cost = BeaconCostIn(w, regionId);
        int others = HousesIn(w, regionId, mine.Id).Count;
        return $"A chain of beacons and watch-stations along the lanes of {name}, for {Money.Credits(cost)}: its lawlessness falls by {Math.Min(BeaconAtOnce, law)} at once, from {law} to {Math.Max(0, law - BeaconAtOnce)},"
            + $" and by {BeaconRelief} more every year for good, as much as a hull parked there keeps off."
            + (others > 0 ? $" The {Counted.Of(others, "house")} whose worlds are there think {BeaconRegard} the better of yours." : "")
            + $" Legitimacy +{BeaconLegitimacy}. A region takes {BeaconsMost} chains, the second for {Money.Credits(BeaconMoreCost)}; one a year.";
    }
    public static void RaiseBeacons(World w, House mine, string regionId)
    {
        var region = w.Galaxy?.Region(regionId); int cost = BeaconCostIn(w, regionId); var state = RegionSystem.StateOf(w, regionId);
        mine.Treasury.Credits -= cost; w.WorldCounters[BeaconsKey(regionId)] = Beacons(w, regionId) + 1; w.WorldCounters[BeaconYearKey(mine.Id)] = w.Turn + 1;
        state.Lawlessness = Math.Max(0, state.Lawlessness - BeaconAtOnce);
        if (Economy.HeadOf(w, mine) is { } me) foreach (var h in HousesIn(w, regionId, mine.Id)) if (Economy.HeadOf(w, h) is { } head) RegardBook.Move(w, head.Id, me.Id, BeaconRegard, RegardBook.Province, deed: $"Lit the lanes of {region?.Name ?? "our region"}, year {w.Turn}.");
        LegitimacyBook.Move(w, mine, BeaconLegitimacy, LegitimacyBook.Works, $"Beacons on the lanes of {region?.Name ?? "a region"}");
        w.WorldCounters[BeaconsCounter] = w.Counter(BeaconsCounter) + 1;
        w.Log($"{mine.Name} raised a chain of beacons along the lanes of {region?.Name ?? "a region"}, {Money.Credits(cost)}.");
    }

    // ---------------------------------------------------------------- a hall of the house

    public const int HallCost = 250, HallFloor = 25, HallLegitimacy = 3;
    public static string HallKey(string houseId) => "house_hall:" + houseId;
    public static bool HasHall(World w, string houseId) => w.WorldCounters.ContainsKey(HallKey(houseId));
    public static string? HallRefusal(World w, Character? me)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house builds in its name";
        if (HasHall(w, mine.Id)) return $"your house built its hall in year {w.Counter(HallKey(mine.Id))}";
        return mine.Treasury.Credits >= HallCost ? null : $"needs {Money.Credits(HallCost)} and the house has {Money.Held(mine.Treasury)}";
    }
    public static string HallSays(World w, House mine) =>
        $"A hall of the house at the capital, where its records, its portraits and its honours are kept, for {Money.Credits(HallCost)}: legitimacy +{HallLegitimacy} at once (it is {mine.Legitimacy} now),"
        + $" and as each year opens the house's legitimacy is raised to {HallFloor} if it has fallen below, whatever befalls it. It is built once, and stands for good.";
    public static void BuildHall(World w, House mine)
    {
        mine.Treasury.Credits -= HallCost; w.WorldCounters[HallKey(mine.Id)] = w.Turn;
        LegitimacyBook.Move(w, mine, HallLegitimacy, LegitimacyBook.Works, "The hall of the house, built at the capital");
        w.Log($"{mine.Name} built a hall of the house at the capital, {Money.Credits(HallCost)}.");
    }
    /// <summary>As each year opens: a house with a hall is raised to <see cref="HallFloor"/> legitimacy if it has fallen below.</summary>
    private static void HallYear(World w)
    {
        foreach (var h in w.Houses.Values.Where(h => h.Legitimacy < HallFloor && HasHall(w, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
            LegitimacyBook.Move(w, h, HallFloor - h.Legitimacy, LegitimacyBook.Works, "The hall of the house holds its legitimacy up");
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
