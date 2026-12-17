using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The war beyond, fought (round 2, H-12; docs/BEYOND.md, "Strike across the march"): a fleet of the Reach at a nation's door, its march or
/// a lane from it, may strike across the march at a named host of the nation or at one of its worlds near the march. The order sails the
/// fleet there by the lanes; the battle is fought as any battle on the map is, and its points go in the tally (Tally) and in the war's
/// account. And a host that will not come on says why: a host bound for a world of the Reach that finds it guarded by more than it will
/// face turns to another world, or waits at its march, with a line.
/// </summary>
public sealed partial class NationSystem
{
    /// <summary>A place across the march a fleet may strike at: a host of the nation where it lies, or a world of its near the march.</summary>
    public sealed record StrikeTarget(string SystemId, string Name, string What, string HostId, int Hulls, int Hops);

    /// <summary>How far past the march a strike may go, in lanes.</summary>
    public const int StrikeReach = 3;
    public const string StrikesCounter = "strikes_across_the_march";

    /// <summary>Whether a fleet lies at the nation's door: at one of its march systems or a lane from one.</summary>
    public static bool AtDoor(World w, NationDef d, Fleet f) =>
        w.Galaxy != null && !f.Moving && !f.IsAway && f.SystemId.Length > 0 && Marches(w, d).Any(m => m == f.SystemId || w.Galaxy.Hops(f.SystemId, m) == 1);

    /// <summary>The house's fleet at the nation's door that would make a strike: its strongest there of two hulls or more, free to sail.</summary>
    public static Fleet? AtTheDoor(World w, NationDef d, string houseId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && f.Strength >= 2 && !f.LaidUp && f.Company.Length == 0 && AtDoor(w, d, f))
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Where a fleet at the door may strike across the march: each host of the nation in the field (not its guard) that lies within
    /// <see cref="StrikeReach"/> lanes of the march, and each world of its own space within that reach, the nearest first.</summary>
    public static List<StrikeTarget> StrikeTargets(World w, Nation n, NationDef d)
    {
        var list = new List<StrikeTarget>(); var g = w.Galaxy; if (g == null || !n.OnMap || !n.AtWar || n.Fallen) return list;
        var marches = Marches(w, d); if (marches.Count == 0) return list;
        int Far(string sys) => marches.Select(m => g.Hops(m, sys)).Where(h => h >= 0).DefaultIfEmpty(99).Min();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == n.HouseId && !IsGuard(n, f) && !f.Moving && !f.IsAway && f.Strength > 0 && Far(f.SystemId) <= StrikeReach)
                     .OrderBy(f => Far(f.SystemId)).ThenBy(f => f.Id, StringComparer.Ordinal))
            list.Add(new StrikeTarget(f.SystemId, g.System(f.SystemId)?.Name ?? f.SystemId, $"{f.Name}, {Counted.Hulls(f.Strength)}", f.Id, f.Strength, Far(f.SystemId)));
        var own = Own(w, d);
        foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId == n.HouseId && own.Contains(h.SystemId) && Far(h.SystemId) <= StrikeReach && list.All(x => x.SystemId != h.SystemId))
                     .OrderBy(h => Far(h.SystemId)).ThenBy(h => h.Id, StringComparer.Ordinal))
        {
            int guard = FleetSystem.StrengthAt(w, n.HouseId, h.SystemId);
            list.Add(new StrikeTarget(h.SystemId, h.Name, guard > 0 ? $"a world of theirs, {Counted.Hulls(guard)} over it" : "a world of theirs, no fleet over it", "", guard, Far(h.SystemId)));
        }
        return list;
    }

    /// <summary>The world of the Reach a fit host would have gone for, nearest first, that it passes over because more stand guard there than
    /// it will face: by its staff's chance, below <see cref="HostSeek"/> in 100 (round 3), or without a staff by the hulls. Null when it goes
    /// for the nearest, or has none in reach. For the line that says why a host turns aside or waits.</summary>
    public static (Holding world, int guard, int chance)? HeldOff(World w, Nation n, NationDef d, Fleet host, FleetSystem? staff = null)
    {
        var g = w.Galaxy; if (g == null || host.Moving || IsGuard(n, host) || host.Id == n.Invasion || !n.AtWar) return null;
        if (host.Strength < HostLeast || host.Supply < HostSupplied || host.Readiness < HostRested || w.Counter(SortieKey(host)) > 0) return null;
        string home = Border(w, n, d); var own = Own(w, d); bool comesOut = ComesOut(n, d);
        if (w.Holdings.Values.Any(h => h.IsPlanet && h.SystemId == host.SystemId && Foe(w, n, h.OwnerId))) return null;   // it sits over one already
        var first = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && Foe(w, n, h.OwnerId) && (comesOut || own.Contains(h.SystemId)) && g.Hops(home, h.SystemId) is var reach && reach >= 0 && reach <= HostReach + (Great(n) ? GreatReach : 0))
            .OrderBy(h => g.Hops(host.SystemId, h.SystemId) is var hp && hp >= 0 ? hp : 99).ThenBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        if (first == null) return null;
        int guard = FleetSystem.StrengthAt(w, first.OwnerId, first.SystemId);   // the measure the host's order takes (HostOrder)
        if (staff != null)
        {
            if (staff.ReadinessOnArrival(w, host, first.SystemId) < HostArrive) return null;   // out of its crews' reach: not held off by the guard
            int chance = staff.OddsAt(w, n.HouseId, new[] { host }, first.SystemId, seeAll: true)?.Chance ?? 100;
            return chance < HostSeek ? (first, w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.SystemId == first.SystemId && Foe(w, n, f.OwnerId)).Sum(f => f.Strength), chance) : null;
        }
        return guard >= host.Strength ? (first, guard, -1) : null;
    }

    private static string HeldOffKey(Fleet f) => "host_held_off:" + f.Id;

    /// <summary>Say why a host does not come on (round 2, H-12: "the host sat two jumps from Drydock Nine for a whole year and never came while
    /// my fleet was there"): it turns aside to another world, or waits at its march, because the world it would have gone for is guarded by
    /// more than it will face. Once a year a host; the player is told when the guard is theirs or the world is.</summary>
    private static void SayHeldOff(World w, Nation n, NationDef d, Fleet host, string? to, FleetSystem? staff = null)
    {
        if (HeldOff(w, n, d, host, staff) is not { } off || w.Counter(HeldOffKey(host)) == w.Turn) return;
        w.WorldCounters[HeldOffKey(host)] = w.Turn;
        string at = w.Galaxy!.System(host.SystemId)?.Name ?? host.SystemId, place = off.world.Name;
        bool turns = to != null && to != host.SystemId && to != off.world.SystemId;
        string odds = off.chance >= 0 ? $": against them its staff gives it {off.chance} in 100, and it goes at no less than {HostSeek}" : "";
        string text = turns
            ? $"{host.Name} turned aside from {place}, where {Counted.Hulls(off.guard)} of the Reach stood guard against its {host.Strength}{odds}, and made for {w.Galaxy.System(to!)?.Name ?? to} instead."
            : off.chance >= 0 ? $"{host.Name}, {Counted.Hulls(host.Strength)}, waited at {at}: {Counted.Hulls(off.guard)} of the Reach stood guard over {place}{odds}."
            : $"{host.Name}, {Counted.Hulls(host.Strength)}, waited at {at}: the {Counted.Hulls(off.guard)} of the Reach over {place} were more than it would face.";
        w.Log(text);
        if (w.Protagonist?.HouseId is { } mine && (off.world.OwnerId == mine || FleetSystem.StrengthAt(w, mine, off.world.SystemId) > 0))
            w.Tell("info", text + (FleetSystem.StrengthAt(w, mine, off.world.SystemId) > 0 ? " Your fleet there holds it off; from the door, a fleet may strike across the march at it (Military, Beyond)." : ""), "galaxy:" + off.world.SystemId, n.HouseId);
    }
}
