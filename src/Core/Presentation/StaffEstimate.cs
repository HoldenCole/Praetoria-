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
    /// <summary>The years of a route: from where the fleet lies to the destination, then each stop after it.</summary>
    public static int Years(World w, Fleet f, string destinationId, IReadOnlyList<string>? stops = null)
    {
        if (w.Galaxy == null) return 0;
        int years = w.Galaxy.Hops(f.SystemId, destinationId, MoveFleetCommand.Barred(w, f.OwnerId)); if (years <= 0) return 0;
        string from = destinationId;
        foreach (var s in stops ?? Array.Empty<string>()) { int h = w.Galaxy.Hops(from, s); if (h <= 0) return 0; years += h; from = s; }
        return years;
    }

    /// <summary>What readiness falls a year under way for this fleet: the rule, less what its captain keeps back.</summary>
    public static int FallAYear(FleetRules rules, World w, Fleet f) => Math.Max(0, rules.ReadinessDecayMoving - FleetSystem.CaptainHolds(w, f));

    /// <summary>The readiness on arrival after <paramref name="years"/> under way, and the line that says it: "Readiness 80 now (dry tanks −15);
    /// under way it falls 5 a year for 3 years: 65 when it comes there."</summary>
    public static (int Arrive, string Says) Readiness(World w, FleetRules rules, Fleet f, int years)
    {
        int fall = FallAYear(rules, w, f), arrive = Math.Max(0, f.Readiness - fall * Math.Max(0, years));
        string why = ReadinessBook.Short(w, f);
        string now = $"Readiness {f.Readiness} now" + (why.Length > 0 ? $" ({why} in the years kept)" : "");
        if (years <= 0) return (f.Readiness, now + ".");
        string held = FleetSystem.CaptainHolds(w, f) > 0 ? $" ({rules.ReadinessDecayMoving}, less {FleetSystem.CaptainHolds(w, f)} its captain keeps back)" : "";
        return (arrive, $"{now}; under way it falls {fall} a year{held} for {Counted.Years(years)}: {arrive} when it comes there.");
    }

    /// <summary>The estimate for a move: the years, the readiness on arrival, and the fuel.</summary>
    public static string Move(World w, FleetRules rules, Fleet f, string destinationId, IReadOnlyList<string>? stops = null)
    {
        int years = Years(w, f, destinationId, stops); if (years <= 0) return "";
        var (_, ready) = Readiness(w, rules, f, years);
        string last = stops is { Count: > 0 } ? stops[^1] : destinationId;
        return ready + " " + FuelPlan.VoyageOf(w, rules, f, last, years).Says;
    }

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
}
