using Praetoria.Core.Data;
using Praetoria.Core.Spheres;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The power-balance system (GDD §7) — the strategic counterweight to raw ascent. Imperial power is
/// divided among spheres/estates; each house holds influence in each, and <b>total influence in a
/// sphere is shared</b> (your share is someone else's loss). Influence is <em>derived</em> from the
/// careers of a house's members: a Vega Grand Admiral spikes the family's Navy share. From the share
/// distribution the system computes a house's <b>threat score</b> (sphere-dominance + holdings +
/// recent seizures) and, when the protagonist's house grows over-mighty, accumulates
/// <c>coalition_pressure</c> — the seed a coalition crisis (§16) reads. Pure, deterministic, RNG-free.
/// </summary>
public sealed class SphereSystem
{
    /// <summary>Threat at/above which rivals begin to coordinate (scaled by difficulty).</summary>
    public const int CoalitionThreshold = 25;

    /// <summary>Ceiling on accumulated coalition pressure, so it can't ratchet forever (a coalition
    /// crisis discharges it, letting the crisis then wind down — GDD §7/§16).</summary>
    public const int MaxCoalitionPressure = 6;

    private readonly SphereCatalog _catalog;
    private readonly double _difficulty;

    private readonly OfficeCatalog _offices;
    public SphereSystem(SphereCatalog catalog, double difficulty = 1.0, OfficeCatalog? offices = null)
    {
        _catalog = catalog;
        _difficulty = difficulty <= 0 ? 1.0 : difficulty;
        _offices = offices ?? OfficeCatalog.Empty;
    }

    /// <summary>Recompute every house's sphere influence from member careers, then update the
    /// protagonist house's threat and the coalition pressure against it. Call once per turn.</summary>
    public void Recompute(World w)
    {
        if (_catalog.IsEmpty) return;

        foreach (var house in w.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
            foreach (var sphere in _catalog.Defs)
                house.SphereInfluence[sphere.Id] = DerivedInfluence(w, house, sphere);

        BridgeToPlayerCounters(w);

        var pHouse = w.Protagonist?.HouseId;
        var parts = pHouse != null ? ThreatParts(w, pHouse) : new List<(string key, string what, int points)>();
        int threat = parts.Sum(x => x.points);
        w.WorldCounters["threat"] = threat; KeepThreat(w, parts);   // the figure and what it is made of, kept together

        // Coalition pressure builds while the house is over-mighty and ebbs when it isn't — capped, so
        // it can't ratchet unboundedly, and a coalition crisis (which discharges it on onset) can wind
        // back down once the pressure is spent.
        int effectiveThreshold = (int)Math.Round(CoalitionThreshold / _difficulty);
        int pressure = w.Counter("coalition_pressure") + (threat >= effectiveThreshold ? 1 : -1);
        pressure = Math.Clamp(pressure, 0, MaxCoalitionPressure);
        w.WorldCounters["coalition_pressure"] = pressure;
        if (threat >= effectiveThreshold) w.WorldFlags.Add("coalition_forming");
        else if (pressure == 0) w.WorldFlags.Remove("coalition_forming");
    }

    /// <summary>
    /// Bridge the protagonist house's career-derived sphere influence into the player-facing
    /// <c>{sphere}_influence</c> world counters the coalition event chain reads (e.g. <c>navy_influence</c>).
    /// Only the <em>change</em> since last turn is applied, so the events' own cultivation increments
    /// (a player building influence through choices) accumulate on top of the structural base rather
    /// than being clobbered. So <c>navy_influence</c> = career-derived structural power + cultivated.
    /// House.SphereInfluence stays the authoritative structural value (threat reads it).
    /// </summary>
    private void BridgeToPlayerCounters(World w)
    {
        var prot = w.Protagonist;
        if (prot == null || !w.Houses.TryGetValue(prot.HouseId, out var house)) return;

        foreach (var sphere in _catalog.Defs)
        {
            int structural = house.SphereInfluence.GetValueOrDefault(sphere.Id);
            string counterKey = sphere.Id + "_influence";          // navy_influence, treasury_influence, ...
            string appliedKey = "sphere_applied:" + sphere.Id;     // bookkeeping: structural already folded in
            int applied = w.Counter(appliedKey);
            if (structural != applied)
            {
                w.WorldCounters[counterKey] = w.Counter(counterKey) + (structural - applied);
                w.WorldCounters[appliedKey] = structural;
            }
        }
    }

    /// <summary>A house's influence in a sphere = the summed career ranks of its living members on
    /// that sphere's feeder track (GDD §7 "your career feeds your house's sphere-influence").</summary>
    private int DerivedInfluence(World w, House house, SphereDef sphere)
    {
        int sum = OfficeSystem.SphereBonus(w, _offices, house.Id, sphere.Id);   // the office's weight in its sphere (GDD §8)
        foreach (var id in house.Members)
        {
            var c = w.Char(id);
            if (c is { Alive: true } && c.CareerTrack == sphere.CareerTrack)
                sum += c.CareerRank;
        }
        if (!World.Outsider(house.Id) && LadderSystem.CommitteeSphere(LadderSystem.CommitteeOf(w, house)) == sphere.Id && LadderSystem.ChairOf(w, LadderSystem.CommitteeOf(w, house))?.Id == house.Id) sum += ChairWeight;   // a committee's chair weighs in its estate
        if (sphere.Id == "senate" && RegionSystem.CapitalHolder(w)?.Id == house.Id) sum += CapitalSenateWeight;   // the chair is the capital's (GDD §19)
        if (sphere.Id == "senate") sum += w.Counter("senate_standing:" + house.Id);                                   // motions carried, less motions thrown out (SenateSystem)
        return sum;
    }

    public int Influence(World w, string houseId, string sphereId) =>
        w.House(houseId)?.SphereInfluence.GetValueOrDefault(sphereId) ?? 0;

    public int TotalInfluence(World w, string sphereId)
    {
        int total = 0;
        foreach (var h in w.Houses.Values) total += h.SphereInfluence.GetValueOrDefault(sphereId);
        return total;
    }

    /// <summary>A house's percent share of a sphere (0 if the sphere is empty galaxy-wide).</summary>
    public double Share(World w, string houseId, string sphereId)
    {
        int total = TotalInfluence(w, sphereId);
        return total > 0 ? 100.0 * Influence(w, houseId, sphereId) / total : 0;
    }

    /// <summary>
    /// Threat score (GDD §7 / §16): how alarming this house looks to its rivals. Sums each sphere's
    /// share <em>above an even split</em> (dominance), plus a factor for holdings beyond the first and
    /// recent seizures. Over-concentration in any estate is what frightens the galaxy.
    /// </summary>
    /// <summary>Senate influence the capital's holder carries by right of the chair.</summary>
    public const int CapitalSenateWeight = 2;
    /// <summary>What the chair of a committee adds to its house's weight in that committee's estate.</summary>
    public const int ChairWeight = 1;
    /// <summary>Threat the capital puts on its holder's back.</summary>
    public const int CapitalThreat = 5;

    public int Threat(World w, string houseId) => ThreatParts(w, houseId).Sum(x => x.points);

    /// <summary>What each world beyond a house's first, and each world taken by force in the Reach, adds to its threat.</summary>
    public const int WorldThreat = 5, SeizureThreat = 10;
    /// <summary>The threat score source by source, as the ledger itemises credits (the persona playtest, round 3, the Imperial Court:
    /// "'Fear of you' should be itemised by source"): each estate where the house's weight is more than an even share, the worlds beyond
    /// its first, the worlds taken by force, and the capital. The estates' shares are reckoned to a fraction and rounded together, then
    /// shared out so that each is a whole figure and the lines add up to <see cref="Threat"/> exactly. Lines of nothing are left out.</summary>
    public List<(string key, string what, int points)> ThreatParts(World w, string houseId)
    {
        int houses = Math.Max(1, w.Houses.Count);
        double even = 100.0 / houses;

        var spheres = new List<(SphereDef def, double v)>();
        foreach (var sphere in _catalog.Defs)
        {
            // a share only frightens in proportion to its absolute weight: owning "the whole Navy" of one ensign is not a threat
            double magnitude = Math.Min(1.0, Influence(w, houseId, sphere.Id) / 4.0);
            spheres.Add((sphere, Math.Max(0, Share(w, houseId, sphere.Id) - even) * magnitude));
        }
        // the estates rounded together, as the score always was, then shared out whole: each its floor, the rest to the largest fractions
        int dominance = (int)Math.Round(spheres.Sum(x => x.v));
        var whole = spheres.Select(x => (int)Math.Floor(x.v)).ToList(); int left = dominance - whole.Sum();
        foreach (var i in Enumerable.Range(0, spheres.Count).OrderByDescending(i => spheres[i].v - Math.Floor(spheres[i].v)).ThenBy(i => i).Take(Math.Max(0, left))) whole[i]++;

        var parts = new List<(string, string, int)>();
        for (int i = 0; i < spheres.Count; i++)
            if (whole[i] != 0) parts.Add(("sphere:" + spheres[i].def.Id, $"{Cap(spheres[i].def.Name.Length > 0 ? spheres[i].def.Name : spheres[i].def.Id)}: your weight past an even share", whole[i]));
        int worlds = Math.Max(0, w.HoldingsOf(houseId).Count() - 1);
        if (worlds > 0) parts.Add(("worlds", $"{Counted.Worlds(worlds)} beyond your first, {WorldThreat} each", worlds * WorldThreat));
        int seized = w.Counter("seizures");   // a hook for the military layer to feed later: every seizure in the Reach, whoever made it
        if (seized > 0) parts.Add(("seizures", $"{Counted.Worlds(seized)} taken by force in the Reach, {SeizureThreat} each", seized * SeizureThreat));
        if (RegionSystem.CapitalHolder(w)?.Id == houseId) parts.Add(("capital", "The capital in your hands", CapitalThreat));   // the prize paints a target (GDD §19)
        return parts;
    }

    /// <summary>The player house's threat as the year's count left it, source by source (kept with the figure, so the two always agree):
    /// the lines add up to the "threat" counter, and what none accounts for (a save from before the book) is "Earlier, not recorded".</summary>
    public const string ThreatByPrefix = "threat_by:";
    public static List<(string what, int points)> ThreatBook(World w)
    {
        var lines = w.WorldCounters.Where(kv => kv.Key.StartsWith(ThreatByPrefix, StringComparison.Ordinal) && kv.Value != 0)
            .Select(kv => (key: kv.Key[ThreatByPrefix.Length..], points: kv.Value)).ToList();
        var said = lines.Select(x => (what: w.Facts.GetValueOrDefault(ThreatSaidPrefix + x.key) ?? x.key, x.points)).OrderByDescending(x => x.points).ThenBy(x => x.what, StringComparer.Ordinal).ToList();
        int other = w.Counter("threat") - said.Sum(x => x.points);
        if (other != 0) said.Add(("Earlier, not recorded", other));
        return said;
    }
    private const string ThreatSaidPrefix = "threat_said:";
    /// <summary>Add to the player house's threat between the year's counts, booked under its own line (a rising broken by force).</summary>
    public static void AddThreat(World w, string key, string what, int points)
    {
        w.WorldCounters["threat"] = w.Counter("threat") + points;
        w.WorldCounters[ThreatByPrefix + key] = w.Counter(ThreatByPrefix + key) + points; w.Facts[ThreatSaidPrefix + key] = what;
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static void KeepThreat(World w, List<(string key, string what, int points)> parts)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(ThreatByPrefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        foreach (var k in w.Facts.Keys.Where(k => k.StartsWith(ThreatSaidPrefix, StringComparison.Ordinal)).ToList()) w.Facts.Remove(k);
        foreach (var (key, what, points) in parts) { w.WorldCounters[ThreatByPrefix + key] = points; w.Facts[ThreatSaidPrefix + key] = what; }
    }
    /// <summary>The threat's book in a sentence: "Navy: your weight past an even share +12; 2 worlds beyond your first, 5 each +10." "" when
    /// nothing is feared.</summary>
    public static string ThreatBookSays(World w) =>
        ThreatBook(w) is { Count: > 0 } b ? "What it is made of: " + string.Join("; ", b.Select(x => $"{x.what} {(x.points < 0 ? "\u2212" + (-x.points) : "+" + x.points)}")) + "." : "";
}
