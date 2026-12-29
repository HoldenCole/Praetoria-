using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The decrees of every level and every job (docs/LAW_AND_OFFICE.md). Beside the head of a house, the state, the ladder and the powers
/// (EdictSystem.cs) a decree may hang on being the first house of a region, the leader of a bench, the Admiral, the Treasurer or the
/// Speaker, a quaestor, a judge, a governor, an officer of the navy, a member of a house's council, or the throne. Those of a region fall
/// on that region alone; those of a bench or a council on the house's own worlds and people. A decree of no years is a decision: it is
/// done, and nothing stands. What one asks (<see cref="Asks"/>) is a list the player reads, each part met or not.
/// </summary>
public static partial class EdictSystem
{
    public const string Region = "region", Bench = "bench", Admiral = "admiral", Treasurer = "treasurer", Speaker = "speaker", Quaestor = LadderSystem.Quaestor,
        Judge = "judge", Governor = "governor", Officer = "officer", Throne = "throne", PostPrefix = "post:", RegionPrefix = "region:";
    /// <summary>Effects of its own: the part of the danger to a convoy taken away, in the hundred (docs/REGIONS_TRADE.md).</summary>
    public const string ConvoySafety = "convoy_safety";
    /// <summary>How often others with a job decree something when they have a reason: a region's first house and a bench's leader, one year in this many; a judge, a governor or an officer, one in this many.</summary>
    public const int RegionOneIn = 5, BenchOneIn = 5, PostOneIn = 6, CareerOneIn = 14;

    /// <summary>The kinds that hang on a rank in a service, and fall on the region of the house's seat.</summary>
    public static bool OfARank(string issuer) => issuer is Judge or Governor or Officer;
    public static bool OfAPost(string issuer) => issuer.StartsWith(PostPrefix, StringComparison.Ordinal);
    private static string PostOf(string issuer) => issuer[PostPrefix.Length..];
    /// <summary>Where a decree of this kind falls: "house", "region" or "reach".</summary>
    public static string Falls(string issuer) => issuer == Region || OfARank(issuer) ? "region" : issuer is Head or Bench || OfAPost(issuer) ? "house" : "reach";

    private static string JobName(string issuer) => issuer switch
    {
        Region => "the first house of a region, in that region",
        Bench => "the leader of a bench", Admiral => "the Admiral", Treasurer => "the Treasurer", Speaker => "the Speaker", Quaestor => "a sitting quaestor",
        Judge => "a judge or a justice, in the region of the house's seat", Governor => "a governor or a minister, in the region of the house's seat",
        Officer => "a commander of the navy or above, in the region of the house's seat", Throne => "the Emperor",
        _ when OfAPost(issuer) => $"a house whose council has {(PostOf(issuer) is var p && "aeiou".Contains(p[0]) ? "an" : "a")} {p}", _ => issuer
    };

    private static string RegionName(World w, string regionId) => w.Galaxy?.Region(regionId)?.Name is { } n ? Counted.Mid(n) : "the region";
    /// <summary>The regions a person may decree for from this kind of position.</summary>
    public static List<string> RegionsOf(World w, Character c, string issuer) => issuer == Region ? PolicySystem.RegionsDominated(w, c.HouseId).OrderBy(r => r, StringComparer.Ordinal).ToList()
        : RegionMarket.HomeOf(w, c.HouseId) is { Length: > 0 } home ? new List<string> { home } : new List<string>();

    private static string? JobOf(World w, Character c, House house, string issuer)
    {
        bool reach = PolitySystem.InReach(w, house.Id), head = Economy.HeadOf(w, house)?.Id == c.Id;
        switch (issuer)
        {
            case Region: return head && RegionsOf(w, c, Region) is { Count: > 0 } rs ? "first house of " + string.Join(" and ", rs.Take(2).Select(r => RegionName(w, r))) + (rs.Count > 2 ? " and more" : "") : null;
            case Bench: return head && w.Factions.FirstOrDefault(f => f.LeaderHouseId == house.Id) is { } bench ? "leader of " + Counted.Mid(bench.Name) : null;
            case Admiral: case Treasurer: case Speaker: return reach && OfficeSystem.Holding(w, issuer) is { } o && o.CharacterId == c.Id && o.HouseId == house.Id ? issuer switch { Admiral => "the Admiral", Treasurer => "the Treasurer", _ => "the Speaker" } : null;
            case Quaestor: return !w.IsImperium && LadderSystem.Seat(w, c.Id)?.OfficeId == Quaestor ? Quaestor : null;
            case Judge: return reach && LadderSystem.OnTheBench(c) && RegionsOf(w, c, Judge) is { Count: > 0 } j ? "judge in " + RegionName(w, j[0]) : null;
            case Governor: return reach && LadderSystem.AtADesk(c) && RegionsOf(w, c, Governor) is { Count: > 0 } d ? "governor in " + RegionName(w, d[0]) : null;
            case Officer: return reach && c.CareerTrack == "military" && c.CareerRank >= LadderSystem.PostingRank && !c.Flags.Contains(LifeSystem.RetiredChar) && !c.Flags.Contains(DynastySystem.HiddenFlag) && RegionsOf(w, c, Officer) is { Count: > 0 } n ? "officer of the navy in " + RegionName(w, n[0]) : null;
            case Throne: return EmperorHead(w)?.Id == c.Id ? "the " + Pronoun.Monarch(c) : null;
        }
        if (!OfAPost(issuer) || house.Duty(PostOf(issuer)) is not { } duty || w.Char(duty.HolderId) is not { Alive: true } holder) return null;
        string post = PostOf(issuer);
        return holder.Id == c.Id ? $"{post} of {house.Name}" : head ? $"head of {house.Name}, by {Pronoun.His(c)} {post}" : null;
    }

    /// <summary>The domain of a decree: "" for the whole Reach, the house's id, or "region:" and the region's.</summary>
    private static string DomainOf(World w, Character actor, EdictDef d, string targetId)
    {
        if (d.Reach) return ""; if (!d.Regional) return actor.HouseId;
        var may = RegionsOf(w, actor, d.Issuer); return may.Count == 0 ? RegionPrefix : RegionPrefix + (may.Contains(targetId) ? targetId : may[0]);
    }
    public static string? RegionIn(Edict e) => e.Domain.StartsWith(RegionPrefix, StringComparison.Ordinal) ? e.Domain[RegionPrefix.Length..] : null;
    /// <summary>What the decrees in force in one region add to an effect there, on the worlds of whichever house (read beside a house's own law).</summary>
    public static int InRegion(World w, string? regionId, string key)
    {
        if (string.IsNullOrEmpty(regionId)) return 0; int sum = 0;
        foreach (var e in w.Edicts) if (e.Effects.TryGetValue(key, out int v) && RegionIn(e) == regionId) sum += v;
        return sum;
    }
    /// <summary>The same, decree by decree, for a list of causes.</summary>
    public static IEnumerable<(string what, int by)> CausesIn(World w, string? regionId, string key) =>
        string.IsNullOrEmpty(regionId) ? Enumerable.Empty<(string, int)>() : w.Edicts.Where(e => RegionIn(e) == regionId && e.Effects.GetValueOrDefault(key) != 0).Select(e => (Lower(e.Name), e.Effects[key]));
    /// <summary>In words, where a decree in force falls.</summary>
    public static string Over(World w, Edict e) => e.Domain.Length == 0 ? "the whole Reach" : RegionIn(e) is { } r ? RegionName(w, r) : "the worlds of " + (w.House(e.Domain)?.Name ?? e.Domain);

    // ---------------------------------------------------------------- what one asks

    /// <summary>What a decree asks beside its price, each part in words and whether it is so today.</summary>
    public static List<(string what, bool met)> Asks(World w, ContentDatabase content, Character actor, EdictDef d, string targetId = "")
    {
        var list = new List<(string, bool)>(); if (d.Needs.Count == 0 || w.House(actor.HouseId) is not { } house) return list;
        string domain = DomainOf(w, actor, d, targetId); var worlds = WorldsIn(w, domain); var regions = RegionsIn(w, domain, worlds);
        foreach (var (k, n) in d.Needs)
            list.Add(k switch
            {
                "worlds" => ($"{Counted.Of(n, "world")} of the house", w.HoldingsOf(house.Id).Count(h => h.IsPlanet) >= n),
                "legitimacy" => ($"{n} legitimacy", house.Legitimacy >= n),
                "unrest" => ($"a world there at {n} unrest or more", worlds.Any(h => h.Unrest >= n)),
                "calm" => ($"no world there at {n} unrest or more", worlds.All(h => h.Unrest < n)),
                "lawless" => ($"{n} lawlessness or more there", regions.Any(r => RegionSystem.StateOf(w, r).Lawlessness >= n)),
                "orderly" => ($"under {n} lawlessness there", regions.All(r => RegionSystem.StateOf(w, r).Lawlessness < n)),
                "at_war" => ("the house at war", w.Wars.Any(x => x.Involves(house.Id))),
                "at_peace" => ("the house at peace", !w.Wars.Any(x => x.Involves(house.Id))),
                "ships" => ("a fleet of the house's own", w.Fleets.Values.Any(f => f.OwnerId == house.Id && f.Strength > 0)),
                "manpower" => ($"{n} manpower in hand", house.Treasury.Manpower >= n),
                "bench" => ($"{Counted.Of(n, "house")} on the bench", (w.Factions.FirstOrDefault(f => f.LeaderHouseId == house.Id)?.Members.Count ?? 0) >= n),
                "court" => ($"{Counted.Of(n, "place")} filled at the house's court", house.Court.Count >= n),
                "trust_under" => ($"the Reach's trust in its magistrates under {n}", LadderSystem.Trust(w) < n),
                "act" => ("an Act of the Senate that a house may break, in force", content.Policies.Laws.Any(l => LawLife.CanBeBroken(l) && PolicySystem.ReachOption(w, content.Policies, l) is { } o && o.Id != l.DefaultOption.Id)),
                _ => (k.Replace('_', ' ') + " " + n, false)
            });
        return list;
    }
    /// <summary>The most decrees one may have in force from one position: two, and one more for a head whose word is law.</summary>
    public static int MostFor(World w, Character actor, string issuer) => MaxPerIssuer + (issuer == Head ? PolicySystem.Modifier(w, SenateActs.Of(w), actor.HouseId, LawLife.EdictLimit) : 0);

    private static List<Holding> WorldsIn(World w, string domain)
    {
        string? region = domain.StartsWith(RegionPrefix, StringComparison.Ordinal) ? domain[RegionPrefix.Length..] : null;
        return w.Holdings.Values.Where(h => h.IsPlanet && !h.InRebellion && (region != null ? w.Galaxy?.System(h.SystemId)?.RegionId == region : domain.Length > 0 ? h.OwnerId == domain : w.OfTheReach(h.OwnerId))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    }
    private static List<string> RegionsIn(World w, string domain, List<Holding> worlds) =>
        w.Galaxy == null ? new List<string>() : domain.StartsWith(RegionPrefix, StringComparison.Ordinal) ? new List<string> { domain[RegionPrefix.Length..] }
            : domain.Length == 0 ? w.Galaxy.ReachRegions.Select(r => r.Id).OrderBy(r => r, StringComparer.Ordinal).ToList()
            : worlds.Select(h => w.Galaxy.System(h.SystemId)?.RegionId ?? "").Where(r => r.Length > 0).Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();

    // ---------------------------------------------------------------- done at once

    /// <summary>In words, the parts of a decree the new positions brought; null for one said in EdictSystem.cs.</summary>
    private static string? JobSays(string k, int v) => k switch
    {
        "credits" => $"the issuer's house {(v > 0 ? "takes in" : "pays")} {Money.Credits(Math.Abs(v))}",
        "manpower" => $"{Signed(v)} manpower for the issuer's house",
        "materials" => $"{Signed(v)} materials for the issuer's house",
        "readiness" => $"every fleet of the issuer's house {Signed(v)} readiness",
        "readiness_all" => $"every fleet of the houses of the Reach {Signed(v)} readiness",
        "regard_region" => $"every other head with a world there thinks {Signed(v)} of the issuer",
        "regard_bench" => $"every other head on the bench thinks {Signed(v)} of the issuer",
        "court_loyalty" => $"the loyalty of everyone at the house's court {Signed(v)}",
        "find_breakers" => $"every house breaking an Act is looked for, and {v} in the hundred of them are found: each pays its fine and keeps the law",
        "find_skimmer" => "whoever on the house's council has been keeping money back is found",
        _ => null
    };
    /// <summary>Do one of them. False for a key this file does not know.</summary>
    private static bool JobDoes(World w, ContentDatabase content, Edict e, string k, int v, List<Holding> worlds, Character actor, House house)
    {
        switch (k)
        {
            case "credits": house.Treasury.Credits += v; Presentation.TurnStages.Note(w, house, e.Name, v); return true;
            case "manpower": house.Treasury.Manpower = Math.Max(0, house.Treasury.Manpower + v); return true;
            case "materials": house.Treasury.Materials = Math.Max(0, house.Treasury.Materials + v); return true;
            case "readiness": case "readiness_all":
                foreach (var f in w.Fleets.Values.Where(f => k == "readiness" ? f.OwnerId == house.Id : w.OfTheReach(f.OwnerId)).OrderBy(f => f.Id, StringComparer.Ordinal))
                { int was = f.Readiness; f.Readiness = Math.Clamp(f.Readiness + v, 0, 100); ReadinessBook.Note(w, f, ReadinessBook.Decree(Lower(e.Name)), was); }
                return true;
            case "regard_region": foreach (var h in worlds.Select(x => x.OwnerId).Distinct().Where(id => id != house.Id && w.OfTheReach(id)).OrderBy(id => id, StringComparer.Ordinal)) Regard(w, w.House(h)!, actor, v); return true;
            case "regard_bench": foreach (var h in (w.Factions.FirstOrDefault(f => f.LeaderHouseId == house.Id)?.Members ?? new()).Where(id => id != house.Id && w.House(id) != null).OrderBy(id => id, StringComparer.Ordinal)) Regard(w, w.House(h)!, actor, v); return true;
            case "court_loyalty": foreach (var r in house.Court) r.Loyalty = Math.Clamp(r.Loyalty + v, 0, 100); return true;
            case "find_breakers":
                foreach (var (h, law) in LawLife.Breakers(w, content.Policies)) if (h.Id != house.Id && Hash($"summons:{h.Id}:{law.Id}:{w.Turn}") / 7 % 100 < v) { LawLife.Found(w, content.Policies, h.Id, law, $"{actor.Name}, {e.Position},"); Regard(w, h, actor, -8); }
                return true;
            case "find_skimmer": HouseholdSystem.FindSkimmer(w, house, actor.Name); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- others with a job

    /// <summary>The reason others with one of these jobs decree this now, or null; and the region it is for.</summary>
    private static string? JobReason(World w, ContentDatabase content, EdictDef d, Character who, House house, out string target)
    {
        target = "";
        bool War() => w.Wars.Any(x => x.Involves(house.Id));
        if (d.Regional)
        {
            foreach (var r in RegionsOf(w, who, d.Issuer))
            {
                var worlds = WorldsIn(w, RegionPrefix + r); int lawless = RegionSystem.StateOf(w, r).Lawlessness; target = r;
                string? why = d.When switch
                {
                    "region_unrest" => worlds.Any(h => h.Unrest >= 25) ? $"the worlds of {RegionName(w, r)} were restless" : null,
                    "region_lawless" => lawless >= 40 ? $"raiders worked the lanes of {RegionName(w, r)}" : null,
                    "region_quiet" => lawless < 30 && worlds.All(h => h.Unrest < 25) && house.Treasury.Credits >= 40 ? $"{RegionName(w, r)} was quiet, and there was money for it" : null,
                    "region_poor" => worlds.Count > 0 && worlds.Average(h => h.Prosperity) < 55 ? $"trade was slack in {RegionName(w, r)}" : null,
                    "region_war" => War() ? "the house was at war, and short of men" : null, _ => null
                };
                if (why != null) return why;
            }
            target = ""; return null;
        }
        return d.When switch
        {
            "bench_slack" => (w.Factions.FirstOrDefault(f => f.LeaderHouseId == house.Id)?.Members.Count ?? 0) >= 3 ? "the bench had grown slack" : null,
            "bench_rich" => house.Treasury.Credits >= 60 ? "the bench wanted feeding, and its leader could afford it" : null,
            "region_war" => War() ? "the house was at war" : null,
            "reach_war" => NationSystem.AtWar(w) != null || w.Wars.Count > 0 ? "there was war in the Reach" : null,
            "reach_peace" => NationSystem.AtWar(w) == null && w.Wars.Count == 0 ? "the fleets had lain idle" : null,
            "reach_lawless" => w.Galaxy is { } g && g.ReachRegions.Any(r => RegionSystem.StateOf(w, r.Id).Lawlessness >= 40) ? "convoys were being lost" : null,
            "broken" => LawLife.Breakers(w, content.Policies).Count > 0 ? "it was common talk that the Acts were not kept" : null,
            "trust_low" => LadderSystem.Trust(w) < 50 ? "the Reach thought little of its magistrates" : null,
            "docket" => w.Motions.Count(m => m.Open) >= 3 ? "the order of business was long" : null,
            "court_sour" => house.Court.Count > 0 && house.Court.Average(r => r.Loyalty) < 45 ? "the household was sour" : null,
            "slack" => War() ? null : "the year was a quiet one",
            _ => null
        };
    }
    private static uint OneIn(string kind) => (uint)(kind == Head ? HeadOneIn : kind == Region ? RegionOneIn : kind == Bench ? BenchOneIn : OfAPost(kind) ? PostOneIn : OfARank(kind) ? CareerOneIn : OfficeOneIn);
    /// <summary>The others who hold a job a decree hangs on.</summary>
    private static void JobHolders(World w, Action<Character?, string> add)
    {
        string mine = w.Protagonist?.HouseId ?? "";
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)))
        {
            var head = Economy.HeadOf(w, h); if (h.Id != mine) { add(head, Region); add(head, Bench); foreach (var duty in h.Duties) add(head, PostPrefix + duty.Role); }
        }
        foreach (var kind in new[] { Admiral, Treasurer, Speaker }) if (OfficeSystem.Holding(w, kind) is { } o) add(w.Char(o.CharacterId), kind);
        foreach (var m in w.Magistrates.Where(m => m.OfficeId == Quaestor)) add(w.Char(m.CharacterId), Quaestor);
        if (EmperorHead(w) is { } emp) add(emp, Throne);
        foreach (var c in w.LivingCharacters().Where(c => c.CareerTrack.Length > 0 && c.CareerRank >= LadderSystem.JudgeRank).ToList()) add(c, c.CareerTrack == "law" ? Judge : c.CareerTrack == "stewardship" ? Governor : Officer);
    }
}
