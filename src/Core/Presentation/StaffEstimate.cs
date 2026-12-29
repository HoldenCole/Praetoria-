using Praetoria.Core.Commands;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The staff's estimate before a move or a war (docs/MILITARY.md, "Readiness and its causes" and "Fuel"): how long the voyage is, the
/// readiness the fleet will have when it comes there and what has moved it, and what the voyage or the war burns of helium-3. Each
/// figure is said with its sum, so the order bar, the Move drawer and the question before a war all say the same.
/// </summary>
public static class StaffEstimate
{
    /// <summary>The route as the staff reckons it, system by system at the fleet's pace (docs/MILITARY.md, "Several jumps a year").</summary>
    public static IReadOnlyList<FleetSystem.Leg> Legs(World w, Fleet f, string destinationId, IReadOnlyList<string>? stops = null, FleetRules? rules = null) =>
        FleetSystem.Plan(w, rules ?? FleetRules.Default, f, destinationId, stops);

    /// <summary>The years of a route: from this year to the year it comes to its last stop, this year counted (round 1, J-01: a fleet makes
    /// several jumps a year, by the lanes).</summary>
    public static int Years(World w, Fleet f, string destinationId, IReadOnlyList<string>? stops = null, FleetRules? rules = null) =>
        FleetSystem.YearsOf(Legs(w, f, destinationId, stops, rules));

    /// <summary>The jumps of a route.</summary>
    public static int Jumps(World w, Fleet f, string destinationId, IReadOnlyList<string>? stops = null, FleetRules? rules = null) => Legs(w, f, destinationId, stops, rules).Count;

    /// <summary>What readiness falls a jump under way for this fleet: the rule, less what its captain keeps back, halved with a supply ship.</summary>
    public static int FallAJump(FleetRules rules, World w, Fleet f, string to = "") => FleetSystem.FallOf(w, rules, f, to) / (FleetSystem.Tender(f) ? 2 : 1);

    /// <summary>The readiness on arrival after a route, and the line that says it: "Readiness 80 now (dry tanks −15); under way it falls
    /// 5 a jump for 3 jumps: 65 when it comes there."</summary>
    public static (int Arrive, string Says) Readiness(World w, FleetRules rules, Fleet f, IReadOnlyList<FleetSystem.Leg> legs)
    {
        int fall = FallAJump(rules, w, f, legs.Count > 0 ? legs[^1].SystemId : ""), wear = FleetSystem.WearOf(w, rules, f, legs), arrive = Math.Max(0, f.Readiness - wear);
        string why = ReadinessBook.Short(w, f);
        string now = $"Readiness {f.Readiness} now" + (why.Length > 0 ? $" ({why})" : "");
        if (legs.Count == 0) return (f.Readiness, now + ".");
        string held = FleetSystem.CaptainHolds(w, f) > 0 ? $", less {FleetSystem.CaptainHolds(w, f)} its captain keeps back" : "";
        string tender = FleetSystem.Tender(f) ? ", halved by its supply ship" : "";
        string idle = wear > fall * legs.Count ? $", and {wear - fall * legs.Count} more for a year spent on a long jump" : "";
        return (arrive, $"{now}; under way it falls {fall} a jump{held}{tender} for {Counted.Jumps(legs.Count)}{idle}: {arrive} when it comes there.");
    }

    /// <summary>The estimate for a move: the readiness on arrival, and the fuel.</summary>
    public static string Move(World w, FleetRules rules, Fleet f, string destinationId, IReadOnlyList<string>? stops = null)
    {
        var legs = Legs(w, f, destinationId, stops, rules); if (legs.Count == 0) return "";
        var (_, ready) = Readiness(w, rules, f, legs);
        string last = stops is { Count: > 0 } ? stops[^1] : destinationId;
        return ready + " " + FuelPlan.VoyageOf(w, rules, f, last, FleetSystem.YearsOf(legs), FleetSystem.JumpsByYear(legs)).Says;
    }

    /// <summary>The staff's odds on a course that sails into an enemy fleet (round 3, the war gamer's 7: "Held by an enemy, an enemy fleet lies
    /// there, a march: still no staff odds when you sail into a fleet"): at the first system on the way where an enemy fleet it knows of
    /// holds and would stop it, or else where it comes to; "" where it meets none it knows of.</summary>
    public static string Odds(World w, FleetSystem staff, Fleet f, IReadOnlyList<FleetSystem.Leg> legs, IReadOnlyList<Fleet>? sentWith = null)
    {
        for (int i = 0; i < legs.Count; i++)
        {
            var l = legs[i]; bool last = i == legs.Count - 1;
            if (!last && !w.Fleets.Values.Any(x => x.SystemId == l.SystemId && x.OwnerId != f.OwnerId && w.AtWar(x.OwnerId, f.OwnerId) && FleetSystem.Holds(w, x))) continue;
            // where it comes to, the house's other fleets bound there too are counted with it: one forecast for every fleet bound to the
            // same battle (docs/ALIVE_PLAN.md, item 3; the persona playtest, round 5: "each fleet got its own odds, none of them the battle's")
            var with = last ? (sentWith ?? Array.Empty<Fleet>()).Where(x => x.Id != f.Id).Concat(Bound(w, f, l.SystemId)).DistinctBy(x => x.Id).ToList() : new List<Fleet>();
            if (staff.OddsAt(w, f.OwnerId, with.Prepend(f).ToList(), l.SystemId) is not { } o) continue;
            string together = with.Count == 0 ? "" : $", with {SenateSystem.AndList(with.Select(x => x.Name).ToList())} bound there too";
            return (last ? $"At {l.Name}{together}: " : $"It would be stopped at {l.Name} on its way, and fight there: ") + FleetSystem.Say(o);
        }
        return "";
    }

    /// <summary>The enemy's fleet a course to this system is given against (docs/MILITARY.md, "The hunt"): of those the house has word of there, or bound
    /// there, the strongest; null for none.</summary>
    public static Fleet? QuarryAt(World w, string houseId, string systemId) => systemId.Length == 0 ? null
        : w.Fleets.Values.Where(f => f.OwnerId != houseId && f.Strength > 0 && !f.IsAway && w.AtWar(f.OwnerId, houseId) && Commands.InterceptFleetCommand.Known(w, houseId, f)
                && (w.Intel.TryGetValue(f.Id, out var seen) ? seen.SystemId == systemId && seen.BoundFor.Length == 0 || seen.BoundFor == systemId : f.SystemId == systemId && !f.Moving))
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>Whether a fleet sent there follows the enemy on if it slips away, unless told otherwise: not where the enemy holds the world, which is
    /// what the fleet was sent for.</summary>
    public static bool HuntsByRule(World w, string houseId, string systemId) => !(w.PlanetHolder(systemId) is { Length: > 0 } holder && w.AtWar(holder, houseId));
    /// <summary>What a fleet sent there does when it comes, as the order says it: hunts the enemy's fleet, or holds.</summary>
    public static string AfterFor(World w, string houseId, string systemId, bool? follow = null) =>
        QuarryAt(w, houseId, systemId) is { } q && (follow ?? HuntsByRule(w, houseId, systemId)) ? FleetSystem.Hunt + q.Id : "hold";

    /// <summary>The house's other fleets that may be sent with this one on the same course, in one order (docs/ALIVE_PLAN.md, item 3: "one
    /// action to send several fleets to one rally point"): lying still, each one's own order allowed but for the treasury action it costs,
    /// which one order pays once for them all.</summary>
    public static List<Fleet> SendWith(World w, CommandContext ctx, FleetRules rules, string actorId, Fleet f, IReadOnlyList<string> route, string after = "")
    {
        if (route.Count == 0) return new();
        // the treasury action is counted as they sail, not here: a refusal for that alone (the last the order checks) lets a fleet be chosen
        string? shortOfPool = ctx.PoolsOf(actorId).Short(new Dictionary<string, int> { [Pool.Treasury] = rules.MovePoolCost });
        return w.Fleets.Values.Where(x => x.Id != f.Id && x.OwnerId == f.OwnerId && !x.Moving && !x.IsAway && !x.LaidUp && x.LevyOf.Length == 0 && x.Company.Length == 0 && x.Strength > 0)
            .Where(x => new MoveFleetCommand(actorId, x.Id, route[0], rules, route.Skip(1).ToList(), after).Refusal(ctx) is not { } no || no == shortOfPool)
            .OrderByDescending(x => x.Strength).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The fleet and every other of the house's under way to the same system: they fight there together, so the map's order bar
    /// counts them together (the price trend, 2026-12-24: "58 for one, 29 for the other to the same target, never the two").</summary>
    public static List<Fleet> Together(World w, Fleet f, string systemId) => Bound(w, f, systemId).Prepend(f).ToList();

    /// <summary>The house's other fleets under way to a system, to fight there with the one being sent: not away, not laid up.</summary>
    public static List<Fleet> Bound(World w, Fleet f, string systemId) => w.Fleets.Values
        .Where(x => x.Id != f.Id && x.OwnerId == f.OwnerId && x.Moving && x.DestinationId == systemId && !x.IsAway && !x.LaidUp && x.Strength > 0)
        .OrderByDescending(x => x.Strength).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();

    /// <summary>The estimate before a war: each fleet's readiness and its two largest causes, and what a year of war burns.</summary>
    public static string War(World w, FleetRules rules, string houseId, int netHelium3) => War(w, rules, houseId, FuelPlan.For(w, rules, houseId, netHelium3));
    /// <summary>The same from the year ahead's helium-3, split as the fuel panel splits it.</summary>
    public static string War(World w, FleetRules rules, string houseId, FleetSystem.FuelFlow flow) => War(w, rules, houseId, FuelPlan.For(w, rules, houseId, flow));
    private static string War(World w, FleetRules rules, string houseId, FuelPlan.Plan plan)
    {
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.IsAway && !f.LaidUp).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        if (fleets.Count == 0) return "Your house has no fleet in commission.";
        string ready = string.Join("; ", fleets.Take(4).Select(f => { string why = ReadinessBook.Short(w, f); return $"{f.Name}, readiness {f.Readiness}" + (why.Length > 0 ? $" ({why})" : ""); }))
            + (fleets.Count > 4 ? $"; and {Counted.Fleets(fleets.Count - 4)} more" : "") + ".";
        return "Your fleets: " + ready + " " + plan.WarSays;
    }

    /// <summary>What sending a fleet away leaves behind: a siege its house lays over the world it lies at, which no other fleet of the house
    /// there would keep, is lifted at the turn of the year (the persona round, the Paradox player: "I besieged Cinder Gate for a year, then
    /// moved the fleets away. The siege was lost, and I only learned from the next year's brief"). "" when nothing is left behind.</summary>
    public static string SiegeLeft(World w, Fleet f)
    {
        if (f.Moving) return "";
        var left = w.Sieges.Values.Where(s => s.BesiegerId == f.OwnerId && w.Holding(s.HoldingId)?.SystemId == f.SystemId).OrderBy(s => s.HoldingId, StringComparer.Ordinal).ToList();
        if (left.Count == 0 || FleetSystem.StrengthAt(w, f.OwnerId, f.SystemId) - f.Strength > 0) return "";
        var s = left[0]; string name = w.Holding(s.HoldingId)?.Name ?? "the world";
        return $"Sailing lifts the siege of {name}, {s.Turns} of {Counted.Years(s.Required)} done, unless another of your fleets is over it at the turn of the year; laid again, its clock begins again.";
    }
}
