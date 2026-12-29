using Praetoria.Core.Diagnostics;
using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Laws and estates (GDD §6.1 "legislation", §9 "resource policy"; the owner's ask: when you are head of a house, a world, a region, the
/// chair, an office or the throne, there are laws to set, and groups that like or dislike them). Every house holds an option for every
/// law (<see cref="World.Laws"/>; the default until chosen). A law's <b>scope</b> is the position it needs; its option's <b>effects</b> are
/// modifier keys that the economy, the regions, the fleet and the Senate read through <see cref="Modifier"/> (the house's own laws, plus
/// the estates' loyal or hostile effects for the player's house) and <see cref="ReachModifier"/> (laws marked reach-wide, held by the
/// chair, the Emperor or an office). The six <b>estates</b> hold an approval of the player's house that drifts toward what its laws say
/// (the sum of the options' opinions) plus what events cultivate (<c>estate_offset:&lt;id&gt;</c>, decaying); past +30 they are loyal,
/// under −30 hostile. Flags: <c>estate_loyal:&lt;id&gt;</c>, <c>estate_hostile:&lt;id&gt;</c>, <c>law:&lt;law&gt;:&lt;option&gt;</c>;
/// counters <c>estate:&lt;id&gt;</c>, <c>laws_enacted</c>.
/// </summary>
public static class PolicySystem
{
    public const int Loyal = 30, Hostile = -30, DriftStep = 3, OffsetDecay = 1;

    /// <summary>The counter that holds an estate's approval of a house: the player's are <c>estate:&lt;id&gt;</c> (content reads them), a rival's <c>estate:&lt;house&gt;:&lt;id&gt;</c>.</summary>
    public static string ApprovalKey(World w, string houseId, string estateId) => houseId == w.Protagonist?.HouseId ? "estate:" + estateId : $"estate:{houseId}:{estateId}";
    public static int Approval(World w, string houseId, string estateId) => w.Counter(ApprovalKey(w, houseId, estateId));
    /// <summary>Something a house or one of its people did moves what an estate thinks of it. For the player's house it is also
    /// written to the estate's offset, so that it lasts and fades a point a year instead of being drifted away at once.</summary>
    public static void Sway(World w, string houseId, string estateId, int by)
    {
        if (by == 0 || estateId.Length == 0) return; string key = ApprovalKey(w, houseId, estateId);
        w.WorldCounters[key] = Math.Clamp(w.Counter(key) + by, -100, 100);
        if (houseId == w.Protagonist?.HouseId) { string off = "estate_offset:" + estateId; w.WorldCounters[off] = Math.Clamp(w.Counter(off) + by, -60, 60); }
    }

    /// <summary>Every house begins with its culture's laws (content/politics/cultures.json), the player's too; a law the culture does not name stays at its default.</summary>
    public static void ApplyCultures(World w, PolicyCatalog cat)
    {
        if (cat.IsEmpty) return;
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)))
        {
            if (!cat.Cultures.TryGetValue(h.Culture, out var set)) continue;
            foreach (var (lawId, optionId) in set)
            {
                var law = cat.Law(lawId); if (law?.Option(optionId) == null) continue;
                if (!w.Laws.TryGetValue(h.Id, out var mine)) w.Laws[h.Id] = mine = new Dictionary<string, string>();
                if (!mine.ContainsKey(lawId)) { mine[lawId] = optionId; if (law.TaxPolicy) h.TaxPolicy = optionId; }
            }
        }
    }

    public static string OptionId(World w, PolicyCatalog cat, string houseId, string lawId)
    {
        var law = cat.Law(lawId); if (law == null) return "";
        return w.Laws.TryGetValue(houseId, out var set) && set.TryGetValue(lawId, out var o) && law.Option(o) != null ? o : law.DefaultOption.Id;
    }
    public static LawOptionDef? Option(World w, PolicyCatalog cat, string houseId, string lawId) => cat.Law(lawId)?.Option(OptionId(w, cat, houseId, lawId));

    /// <summary>The option whose effects run: the one in force, or the custom where an estate defies it (<see cref="LawLife"/>).</summary>
    public static LawOptionDef? InEffect(World w, PolicyCatalog cat, string houseId, LawDef law) => LawLife.Defied(w, houseId, law.Id) ? law.DefaultOption : Option(w, cat, houseId, law.Id);

    /// <summary>The dominant house of a region: most worlds there, ties by id. Null for an empty region.</summary>
    public static string? Dominant(World w, string regionId)
    {
        var g = w.Galaxy; if (g == null) return null;
        return DominantByRegion(w).GetValueOrDefault(regionId);
    }
    public static IEnumerable<string> RegionsDominated(World w, string houseId) { var by = DominantByRegion(w); return w.Galaxy?.Regions.Where(r => by.GetValueOrDefault(r.Id) == houseId).Select(r => r.Id) ?? Enumerable.Empty<string>(); }

    /// <summary>Does the house hold the position a scope names?</summary>
    public static bool HoldsScope(World w, string houseId, string scope)
    {
        if (scope == "house") return true;
        if (scope == "world") return w.HoldingsOf(houseId).Any(h => h.IsPlanet);
        if (scope == "region") return RegionsDominated(w, houseId).Any();
        if (scope == "chair") return RegionSystem.CapitalHolder(w)?.Id == houseId;
        if (scope == "emperor") return w.House(houseId)?.Title == Progression.Title.Emperor;
        if (scope == "bench") return FactionSystem.Leads(w, houseId);
        if (scope.StartsWith("office:")) return OfficeSystem.Holds(w, houseId, scope["office:".Length..]);
        if (scope.StartsWith("post:")) return w.House(houseId)?.Duty(scope["post:".Length..]) != null;   // a law that goes with a post of the house's council: in force while somebody holds it
        return false;
    }
    /// <summary>The pseudo-house that holds the Senate's laws: Acts carried by motion (SenateSystem).</summary>
    public const string SenateHolder = "senate";
    public static string ScopeName(string scope) => scope switch
    {
        "senate" => "the Senate, by an Act carried",
        "house" => "the head of a house", "world" => "the holder of a world", "region" => "the dominant house of a region", "chair" => "the chair",
        "emperor" => "the Emperor", "bench" => "the leader of a bench", _ when scope.StartsWith("office:") => "the " + scope["office:".Length..].Replace('_', ' '),
        _ when scope.StartsWith("post:") => "a house that has " + (scope["post:".Length..] is var post && "aeiou".Contains(post[0]) ? "an " : "a ") + post, _ => scope
    };

    /// <summary>A house's own modifier: its non-reach laws in force where it holds the scope, plus the estates' effects if it is the player's house.
    /// <paramref name="regionId"/> limits region-scope laws to a region the house dominates.</summary>
    public static int Modifier(World w, PolicyCatalog cat, string houseId, string key, string? regionId = null) => cat.IsEmpty ? 0 : For(w, cat, houseId).Get(key, regionId);

    /// <summary>Everything a house's own laws and the estates' regard do, summed once: ask it for as many keys as you like. A ledger
    /// asks dozens of times, and working out who dominates which region each time was most of the cost of a turn.</summary>
    public sealed class HouseLaw
    {
        internal readonly Dictionary<string, int> Base = new(); internal readonly Dictionary<string, int> Region = new(); internal HashSet<string>? Dominated;
        public static HouseLaw None { get; } = new();
        public int Get(string key, string? regionId = null) =>
            Base.GetValueOrDefault(key) + (Region.Count > 0 && (regionId == null || Dominated!.Contains(regionId)) ? Region.GetValueOrDefault(key) : 0);
    }

    /// <summary>The region each house dominates, in one pass over the holdings: most worlds there, ties by id.</summary>
    public static Dictionary<string, string> DominantByRegion(World w) => ReadCache.Active ? ReadCache.Get("dominant", () => DominantNow(w)) : DominantNow(w);
    private static Dictionary<string, string> DominantNow(World w)
    {
        var map = new Dictionary<string, string>(); var g = w.Galaxy; if (g == null) return map;
        var counts = new Dictionary<string, Dictionary<string, int>>();
        foreach (var h in w.Holdings.Values)
        {
            if (!h.IsPlanet) continue; var rid = g.System(h.SystemId)?.RegionId; if (rid == null) continue;
            if (!counts.TryGetValue(rid, out var by)) counts[rid] = by = new Dictionary<string, int>();
            by[h.OwnerId] = by.GetValueOrDefault(h.OwnerId) + 1;
        }
        foreach (var (rid, by) in counts)
        {
            string? best = null; int n = -1;
            foreach (var (owner, c) in by) if (c > n || (c == n && string.CompareOrdinal(owner, best) < 0)) { best = owner; n = c; }
            if (best != null) map[rid] = best;
        }
        return map;
    }

    public static HouseLaw For(World w, PolicyCatalog cat, string houseId) => ReadCache.Active ? ReadCache.Get("law:" + houseId, () => ForNow(w, cat, houseId)) : ForNow(w, cat, houseId);
    private static HouseLaw ForNow(World w, PolicyCatalog cat, string houseId)
    {
        if (cat.IsEmpty) return HouseLaw.None; var t = new HouseLaw();
        var scopes = new Dictionary<string, bool>();
        foreach (var law in cat.Laws)
        {
            if (law.Reach) continue;
            if (law.Scope == "region")
            {
                t.Dominated ??= DominantByRegion(w).Where(kv => kv.Value == houseId).Select(kv => kv.Key).ToHashSet();
                if (t.Dominated.Count == 0) continue;
                var ro = InEffect(w, cat, houseId, law); if (ro != null) foreach (var (k, v) in ro.Effects) t.Region[k] = t.Region.GetValueOrDefault(k) + v;
                continue;
            }
            if (!scopes.TryGetValue(law.Scope, out var holds)) scopes[law.Scope] = holds = HoldsScope(w, houseId, law.Scope);
            if (!holds) continue;
            var o = InEffect(w, cat, houseId, law); if (o != null) foreach (var (k, v) in o.Effects) t.Base[k] = t.Base.GetValueOrDefault(k) + v;
        }
        if (!World.Outsider(houseId))   // the estates' regard, for every house
            foreach (var e in cat.Estates)
            {
                int a = Approval(w, houseId, e.Id);
                if (a >= Loyal) foreach (var (k, v) in e.Loyal) t.Base[k] = t.Base.GetValueOrDefault(k) + v;
                else if (a <= Hostile) foreach (var (k, v) in e.Hostile) t.Base[k] = t.Base.GetValueOrDefault(k) + v;
            }
        EdictSystem.Into(w, houseId, t.Base);   // the edicts in force on the house's own worlds (docs/EDICTS.md)
        t.Dominated ??= new HashSet<string>();
        return t;
    }

    /// <summary>Reach-wide laws in force: each held by whoever holds its scope.</summary>
    public static int ReachModifier(World w, PolicyCatalog cat, string key)
    {
        if (cat.IsEmpty) return 0; int sum = 0;
        foreach (var law in cat.Laws.Where(l => l.Reach))
        {
            string? holder = law.Scope == "chair" ? RegionSystem.CapitalHolder(w)?.Id : law.Scope == "emperor" ? ThroneSystem.Emperor(w)?.Id : law.Scope.StartsWith("office:") ? OfficeSystem.HolderHouse(w, law.Scope["office:".Length..]) : law.Scope == "senate" ? SenateHolder : null;
            if (holder != null) sum += Option(w, cat, holder, law.Id)?.Effects.GetValueOrDefault(key) ?? 0;
        }
        return sum + EdictSystem.Reach(w, key);   // and the edicts in force on the whole Reach (docs/EDICTS.md)
    }
    /// <summary>The law of the Reach as it falls on one house: the whole of it on a house of the Reach, and nothing on one that has
    /// broken away or on an outsider, which are bound only by their own laws (docs/BREAKAWAY.md, "A house that has broken away is bound
    /// only by its own laws").</summary>
    public static int ReachModifierFor(World w, PolicyCatalog cat, string key, string houseId) => w.OfTheReach(houseId) ? ReachModifier(w, cat, key) - LawLife.Unfelt(w, cat, key, houseId) : 0;   // and not an Act the house breaks

    /// <summary>The standing a house draws from the Reach-wide laws it holds the position for itself.</summary>
    public static int ReachLegitimacy(World w, PolicyCatalog cat, string houseId)
    {
        int sum = 0; if (!w.OfTheReach(houseId)) return 0;   // a house that has broken away draws nothing from the Reach's positions
        foreach (var law in cat.Laws.Where(l => l.Reach && l.Scope != "senate"))
        {
            string? holder = law.Scope == "chair" ? RegionSystem.CapitalHolder(w)?.Id : law.Scope == "emperor" ? ThroneSystem.Emperor(w)?.Id : law.Scope.StartsWith("office:") ? OfficeSystem.HolderHouse(w, law.Scope["office:".Length..]) : null;
            if (holder == houseId) sum += Option(w, cat, holder, law.Id)?.Effects.GetValueOrDefault("legitimacy_per_5") ?? 0;
        }
        return sum;
    }

    /// <summary>What the player's laws say about an estate: the sum of the options' opinions, where the house holds the scope.</summary>
    public static int LawOpinion(World w, PolicyCatalog cat, string houseId, string estateId) =>
        cat.Laws.Where(l => !l.Reach && HoldsScope(w, houseId, l.Scope)).Sum(l => LawLife.Opinion(w, houseId, l, Option(w, cat, houseId, l.Id), estateId))
        + (w.OfTheReach(houseId) ? ReachCounts(ReachOpinion(w, cat, estateId)) : 0) + LocalLawSystem.Opinion(w, cat, houseId, estateId);   // the Reach's law weighs on the estates of every house of the Reach, at half and within a cap, and not on a house that has broken away; a local law by the share of the house's worlds that keep it

    /// <summary>How much the Reach's law counts in what an estate thinks of a house: half of what it says, rounded away from zero,
    /// and never more than <see cref="ReachCap"/> either way. A house is judged first by what it does itself; the law of the whole Reach
    /// tilts an estate but cannot of itself make it loyal or hostile (docs/LAWS_REVIEW.md, section 6). Both numbers are mine.</summary>
    public static int ReachCounts(int said) => Math.Clamp((int)Math.Round(said / (double)ReachShare, MidpointRounding.AwayFromZero), -ReachCap, ReachCap);
    public const int ReachShare = 2, ReachCap = 15;

    /// <summary>What the laws of the whole Reach — the chair's, the throne's, the offices', the Senate's Acts — say about an estate, for every house alike.</summary>
    public static int ReachOpinion(World w, PolicyCatalog cat, string estateId)
    {
        int sum = 0;
        foreach (var law in cat.Laws.Where(l => l.Reach))
        {
            string? holder = law.Scope == "chair" ? RegionSystem.CapitalHolder(w)?.Id : law.Scope == "emperor" ? ThroneSystem.Emperor(w)?.Id : law.Scope.StartsWith("office:") ? OfficeSystem.HolderHouse(w, law.Scope["office:".Length..]) : law.Scope == "senate" ? SenateHolder : null;
            if (holder != null) sum += Option(w, cat, holder, law.Id)?.Opinions.GetValueOrDefault(estateId) ?? 0;
        }
        return sum;
    }
    /// <summary>The option of a Reach-wide law in force, whoever holds its scope — null when no one does.</summary>
    public static LawOptionDef? ReachOption(World w, PolicyCatalog cat, LawDef law)
    {
        string? holder = law.Scope == "chair" ? RegionSystem.CapitalHolder(w)?.Id : law.Scope == "emperor" ? ThroneSystem.Emperor(w)?.Id : law.Scope.StartsWith("office:") ? OfficeSystem.HolderHouse(w, law.Scope["office:".Length..]) : law.Scope == "senate" ? SenateHolder : null;
        return holder != null ? Option(w, cat, holder, law.Id) : null;
    }

    public static void Enact(World w, PolicyCatalog cat, string houseId, string lawId, string optionId)
    {
        if (!w.Laws.TryGetValue(houseId, out var set)) w.Laws[houseId] = set = new Dictionary<string, string>();
        var law = cat.Law(lawId); var house = w.House(houseId); var from = Option(w, cat, houseId, lawId);
        set[lawId] = optionId;
        if (law is { TaxPolicy: true } && house != null) house.TaxPolicy = optionId;
        w.WorldCounters[$"law_cd:{houseId}:{lawId}"] = w.Turn + (law?.Cooldown ?? 6);
        w.WorldCounters["laws_enacted"] = w.Counter("laws_enacted") + 1;
        if (law != null && house != null && from != null && law.Option(optionId) is { } to && LawLife.CanBeDefied(law)) LawLife.Made(w, cat, houseId, law, from, to);   // kept, or defied (docs/LAW_AND_OFFICE.md)
    }
    public static bool OnCooldown(World w, string houseId, string lawId) => w.Counter($"law_cd:{houseId}:{lawId}") > w.Turn;

    /// <summary>Each turn: the estates drift toward what the laws say, offsets decay, legitimacy moves every fifth turn, flags are written.</summary>
    public static void Tick(World w, PolicyCatalog cat)
    {
        if (cat.IsEmpty) return;
        var mine = w.Protagonist?.HouseId; if (mine == null) return; var house = w.House(mine); if (house == null) return;
        // every house's estates drift toward what its laws say (rivals have no offsets: events speak only to the player)
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
            foreach (var e in cat.Estates)
            {
                string key = ApprovalKey(w, h.Id, e.Id); int a = w.Counter(key); int diff = Math.Clamp(LawOpinion(w, cat, h.Id, e.Id) + LateSinks.FoundationMarkOf(w, h.Id, e.Id), -100, 100) - a;
                if (diff != 0) w.WorldCounters[key] = Math.Clamp(a + Math.Sign(diff) * Math.Min(DriftStep, Math.Abs(diff)), -100, 100);
            }
        w.WorldCounters["rivals_with_hostile_commons"] = w.Houses.Values.Count(h => h.Id != mine && !World.Outsider(h.Id) && Approval(w, h.Id, "commons") <= Hostile);
        // keep the dues in step with the law for every house that chose one
        foreach (var (hid, set) in w.Laws) foreach (var law in cat.Laws.Where(l => l.TaxPolicy)) if (set.TryGetValue(law.Id, out var o) && w.House(hid) is { } hh) hh.TaxPolicy = LawLife.Defied(w, hid, law.Id) ? law.DefaultOption.Id : o;
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("estate_loyal:") || f.StartsWith("estate_hostile:") || f.StartsWith("law:")).ToList()) w.WorldFlags.Remove(f);
        foreach (var e in cat.Estates)
        {
            string offKey = "estate_offset:" + e.Id; int off = w.Counter(offKey);
            if (off != 0) w.WorldCounters[offKey] = off - Math.Sign(off) * Math.Min(OffsetDecay, Math.Abs(off));
            int target = Math.Clamp(LawOpinion(w, cat, mine, e.Id) + off + LateSinks.FoundationMarkOf(w, mine, e.Id), -100, 100);   // and a foundation it keeps the house's name by, for good
            int a = w.Counter("estate:" + e.Id); int diff = target - a;
            a = Math.Clamp(a + Math.Sign(diff) * Math.Min(DriftStep, Math.Abs(diff)), -100, 100);
            w.WorldCounters["estate:" + e.Id] = a;
            if (a >= Loyal) w.WorldFlags.Add("estate_loyal:" + e.Id); else if (a <= Hostile) w.WorldFlags.Add("estate_hostile:" + e.Id);
        }
        foreach (var law in cat.Laws) w.WorldFlags.Add($"law:{law.Id}:{(law.Reach ? (ReachOption(w, cat, law) ?? law.DefaultOption).Id : (InEffect(w, cat, mine, law) ?? law.DefaultOption).Id)}");   // a Reach-wide law reads as the Reach has it
        if (w.Turn > 0 && w.Turn % 5 == 0)
        {
            // every house's own laws and estates move its standing, not the player's alone; and what a Reach-wide law gives in standing
            // (the proscriptions of a throne) goes to whoever holds the position it is made from, not to whoever is reading
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
            {
                int legit = Modifier(w, cat, h.Id, "legitimacy_per_5") + ReachLegitimacy(w, cat, h.Id);
                if (legit != 0) LegitimacyBook.Move(w, h, legit, LegitimacyBook.Laws, "What the estates make of the house's laws");
            }
        }
    }
}
