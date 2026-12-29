using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A war for fuel (docs/BOOMS.md): helium-3 has stood dear for years, and a house whose fleet burns more than it brings up takes a weaker neighbour's gas giants
/// sooner than pay for it. One such war begins in the Reach in <see cref="Every"/> years at the most. Deterministic and RNG-free.</summary>
public static class FuelWar
{
    public const int Every = 7, DearYears = 4, DearPct = 160, Lanes = 4, Hulls = 4, FromTurn = 8;
    public const string LastKey = "fuel_war_turn", WarsKey = "fuel_wars", Flag = "fuel_war", MineFlag = "fuel_war_on_me", HouseChar = "went_for_fuel";

    /// <summary>Whom a house would go for, and where: the richest deposit within reach whose holder is weaker, not its friend and under no truce with it.</summary>
    public static (string holder, string systemId)? Target(World w, House house, string? playerHouse)
    {
        if (w.Turn < FromTurn || w.Galaxy is not { } g || w.Market?.Good(Resource.Helium3) is not { } he || he.DearYears < DearYears || he.Price * 100 < he.Base * DearPct) return null;
        if (w.WorldCounters.ContainsKey(LastKey) && w.Turn - w.Counter(LastKey) < Every || house.Treasury.Helium3 > 4 || w.Wars.Any(x => x.Involves(house.Id)) || World.Outsider(house.Id)) return null;
        int mine = FleetSystem.StrengthOf(w, house.Id); if (mine < Hulls) return null;
        var from = w.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.SystemId.Length > 0).Select(h => h.SystemId).Distinct().ToList(); if (from.Count == 0 || from.Any(s => g.System(s)?.Deposit(Resource.Helium3) >= 2)) return null;
        return g.ReachRegions.SelectMany(r => g.SystemsIn(r.Id)).Where(s => s.Deposit(Resource.Helium3) > 0 && s.Id != g.Capital).Select(s => (s, holder: w.PlanetHolder(s.Id)))
            .Where(x => x.holder is { } o && o != house.Id && !World.Outsider(o) && w.House(o) is { } other && other.PatronId != house.Id && house.PatronId != o && FleetSystem.Truce(w, house.Id, o) == null
                && !w.Wars.Any(y => y.Involves(o)) && FleetSystem.StrengthOf(w, o) * 5 < mine * 4 && DealingsSystem.RegardOf(w, house, other) < (o == playerHouse ? 0 : 15))
            .Select(x => (x.s, x.holder, far: from.Min(f => g.Hops(f, x.s.Id) is >= 0 and var n ? n : 99))).Where(x => x.far <= Lanes)
            .OrderByDescending(x => x.s.Deposit(Resource.Helium3)).ThenBy(x => x.far).ThenBy(x => x.s.Id, StringComparer.Ordinal).Select(x => ((string, string)?)(x.holder!, x.s.Id)).FirstOrDefault();
    }
    public static void Began(World w, House house, string holder, string systemId)
    {
        w.WorldCounters[LastKey] = w.Turn; foreach (var f in w.WorldFlags.Where(f => f.StartsWith(OverPrefix, StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f); w.WorldFlags.Add(OverPrefix + systemId); w.WorldCounters[WarsKey] = w.Counter(WarsKey) + 1; string at = w.Galaxy?.System(systemId)?.Name ?? systemId, whom = w.House(holder)?.Name ?? holder;
        w.Log($"{house.Name} went to war with {whom} for the gas giants of {at}. Helium-3 had stood dear for years, and its tanks were empty.");
        w.WorldFlags.Add(Flag); if (holder == w.Protagonist?.HouseId) w.WorldFlags.Add(MineFlag); if (Economy.HeadOf(w, house) is { } head) head.Flags.Add(HouseChar);
        w.Tell(holder == w.Protagonist?.HouseId ? "bad" : "info", $"{house.Name} is at war with {(holder == w.Protagonist?.HouseId ? "your house" : whom)} for fuel: it means to have the gas giants of {at}", "galaxy:" + systemId);
    }
    private const string OverPrefix = "fuel_war_over:";
    /// <summary>The system the last war for fuel was over.</summary>
    public static string Where(World w) => w.WorldFlags.FirstOrDefault(f => f.StartsWith(OverPrefix, StringComparison.Ordinal))?[OverPrefix.Length..] ?? "";
    /// <summary>Last year's war is news no longer.</summary>
    public static void Sweep(World w) { if (w.Turn > w.Counter(LastKey) + 1) { w.WorldFlags.Remove(Flag); w.WorldFlags.Remove(MineFlag); foreach (var c in w.Characters.Values) c.Flags.Remove(HouseChar); } }
}
