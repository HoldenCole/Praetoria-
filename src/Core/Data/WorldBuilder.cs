using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Data;

/// <summary>Materialises a <see cref="Scenario"/> into a fresh <see cref="World"/> at turn 0,
/// seeding the RNG state so the run is reproducible (BuildSpec §1.5).</summary>
public static class WorldBuilder
{
    /// <summary>A scenario character's flag: the Senate gave their house leave to stand in absence before the start.</summary>
    public const string LeaveToStandFlag = "leave_to_stand_in_absence";

    public static World FromScenario(Scenario scenario, ulong seed)
    {
        var world = new World
        {
            Turn = 0,
            RngState = seed,
            Era = scenario.Era,
            ProtagonistId = scenario.ProtagonistId
        };

        foreach (var h in scenario.Houses)
            world.Houses[h.Id] = h;

        foreach (var c in scenario.Characters)
        {
            world.Characters[c.Id] = c;
            if (world.Houses.TryGetValue(c.HouseId, out var house) && !house.Members.Contains(c.Id))
                house.Members.Add(c.Id);

            // The player gets a full action economy; NPC houses act on abstracted budgets (GDD §3, §9).
            world.Pools[c.Id] = c.Id == scenario.ProtagonistId
                ? ActionPools.ForPlayer()
                : ActionPools.ForNpc();
        }

        foreach (var r in scenario.Relationships)
            world.Relationships.Add(r);

        world.Galaxy = scenario.Galaxy;

        foreach (var holding in scenario.Holdings)
        {
            if (!world.Houses.ContainsKey(holding.OwnerId))
                throw new ContentException(
                    $"Holding '{holding.Id}' is owned by unknown house '{holding.OwnerId}'.");
            if (world.Galaxy != null && !string.IsNullOrEmpty(holding.SystemId) && world.Galaxy.System(holding.SystemId) == null)
                throw new ContentException(
                    $"Holding '{holding.Id}' sits in unknown system '{holding.SystemId}' (galaxy '{world.Galaxy.Id}').");
            if (holding.Culture.Length == 0 && world.Galaxy != null && holding.SystemId.Length > 0) holding.Culture = world.Galaxy.CultureOf(holding.SystemId);
            world.Holdings[holding.Id] = holding;
        }
        foreach (var b in scenario.Businesses)
        {
            if (!world.Houses.ContainsKey(b.OwnerId)) throw new ContentException($"Venture '{b.Id}' is owned by unknown house '{b.OwnerId}'.");
            if (world.Galaxy != null && b.SystemId.Length > 0 && world.Galaxy.System(b.SystemId) == null) throw new ContentException($"Venture '{b.Id}' sits in unknown system '{b.SystemId}'.");
            if (b.Name.Length == 0) b.Name = $"{world.Houses[b.OwnerId].Name.Replace("House ", "")} {b.Kind.Replace('_', ' ')} of {world.Galaxy?.System(b.SystemId)?.Name ?? b.SystemId}";
            world.Businesses[b.Id] = b;
        }
        // Every holding has a governor (GDD §13): the one named, else the house's senior living member.
        foreach (var holding in world.Holdings.Values)
        {
            if (holding.GovernorId.Length > 0 && world.Char(holding.GovernorId)?.Alive == true) continue;
            holding.GovernorId = world.Characters.Values.Where(c => c.Alive && c.HouseId == holding.OwnerId && c.Age >= Systems.DynastySystem.AgeOfMajority)
                .OrderByDescending(c => c.CareerRank).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
        }

        foreach (var fleet in scenario.Fleets)
        {
            if (!world.Houses.ContainsKey(fleet.OwnerId))
                throw new ContentException($"Fleet '{fleet.Id}' is owned by unknown house '{fleet.OwnerId}'.");
            if (world.Galaxy == null)
                throw new ContentException($"Fleet '{fleet.Id}' needs a galaxy to sit in; the scenario names none.");
            if (world.Galaxy.System(fleet.SystemId) == null)
                throw new ContentException($"Fleet '{fleet.Id}' sits in unknown system '{fleet.SystemId}'.");
            world.Fleets[fleet.Id] = fleet;
        }

        // one the Senate gave leave to stand in absence before the start: the house may stand for office while its head commands a fleet
        // away from the capital (round 1, J-09: the Old Lion starts in command of his own fleet, at his seat, and still stands for the chair)
        foreach (var c in world.Characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
            if (c.Flags.Remove(LeaveToStandFlag)) world.WorldCounters[Systems.TriumphSystem.LeaveKey(c.HouseId)] = 0;

        // every navy sails with its tanks part full (GDD §17 fuel): ten helium-3 and two per hull, unless the scenario says more
        foreach (var house in world.Houses.Values)
        {
            int hulls = world.Fleets.Values.Where(f => f.OwnerId == house.Id).Sum(f => f.Strength);
            if (hulls >= 2) house.Treasury.Helium3 = Math.Max(house.Treasury.Helium3, 10 + 2 * hulls);   // a dozen turns or so before the first purchase
        }

        if (world.Protagonist == null)
            throw new ContentException($"Scenario protagonist '{scenario.ProtagonistId}' is not among its characters.");

        // what the start began with, for the goal under the top bar (docs/GOALS.md): its id, and the rank and worlds of the player's house
        world.Start = scenario.Id;
        // and how its protagonist came there, whose child its people are, and why its first regards stand where they do (B-17)
        if (scenario.BerthShip.Length > 0) Systems.BerthSystem.Begin(world, scenario.BerthShip, scenario.BerthCaptain);
        world.Came = scenario.Came; world.CameOf = scenario.Came.Length > 0 ? scenario.ProtagonistId : "";
        foreach (var kv in scenario.Parentage) if (world.Characters.ContainsKey(kv.Key)) world.Parentage[kv.Key] = kv.Value;
        foreach (var kv in scenario.HeadSince)   // the seat taken before the story, written into the life as any succession is
            if (world.Char(kv.Key) is { } held && world.House(held.HouseId) is { } seat && kv.Value < held.Age)
                (held.Life ??= new Life()).Deeds.Add(new Deed { Turn = world.Turn - kv.Value, Age = held.Age - kv.Value, Kind = "head", Text = $"Became head of {seat.Name}." });
        foreach (var kv in scenario.OpeningWhy) world.OpeningWhy[kv.Key] = kv.Value;
        Systems.DynastySystem.GatherStartBlood(world);
        Systems.DynastySystem.MarkMarriedIn(world);   // a wife of the start who married into the house is not of its blood (veteran W1)
        if (world.House(world.Protagonist.HouseId) is { } own)
        {
            world.WorldCounters[Presentation.Goals.StartRankKey] = Progression.Title.RankOf(own.Title);
            world.WorldCounters[Presentation.Goals.StartWorldsKey] = Presentation.Goals.WorldsHeld(world, own.Id);
        }
        Presentation.Palette.AssignHouses(world);   // one bright palette for every house (docs/ART_DIRECTION.md)
        if (scenario.Academy) Systems.AcademySystem.Enter(world);   // the run opens with the Academy year (docs/ACADEMY.md)
        // the wars the start opens in the middle of (docs/CAMPAIGNS.md)
        foreach (var (a, b) in scenario.Wars)
        {
            if (!world.Houses.ContainsKey(a) || !world.Houses.ContainsKey(b)) throw new ContentException($"The start '{scenario.Id}' has a war of '{a}' on '{b}', and one of them is not in it.");
            world.Wars.Add(new War { HouseA = a, HouseB = b, Since = 0, ClosedThrough = 0, DeclaredHullsA = Systems.FleetSystem.StrengthOf(world, a), DeclaredHullsB = Systems.FleetSystem.StrengthOf(world, b), DeclaredBy = Systems.FleetSystem.HeadIdOf(world, a) });
        }
        Systems.LadderSystem.Seed(world);   // those of an age and rank to have climbed some of the ladder have climbed it (docs/LADDER.md)
        return world;
    }

    /// <summary>Construct an <see cref="IRng"/> positioned at the world's current RNG state.</summary>
    public static IRng RngFor(World world) => new SplitMix64Rng(world.RngState);
}
