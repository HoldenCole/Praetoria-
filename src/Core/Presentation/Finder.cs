using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What the finder is asked: each filter left at its default lets everyone through.</summary>
public sealed record FinderQuery(int AgeMin = 0, int AgeMax = 120, string Sex = "", string HouseId = "", bool Unmarried = false, string Skill = "", int SkillAbove = 0,
    string Trait = "", int RegardAbove = Finder.AnyRegard, string Office = "", string Name = "");

/// <summary>One person the finder found: who, their house, the best of their skills (or the skill asked for), what they think of you,
/// what post or office they hold, and whether they are wed.</summary>
public sealed record FinderRow(string Id, string Name, string Sex, int Age, string HouseId, string HouseName, string Accent, string BestSkill, int Best, int Skill,
    int Regard, string Office, string OfficeKind, string Spouse, string Traits, bool Yours);

/// <summary>
/// Find a person across the Reach (the persona playtest, round 1, I-17: "a character finder ... to look for a spouse, a governor or an
/// admiral across the Reach"): everyone living and known (not one hidden away, nor of the houses beyond the Reach), filtered by age, sex,
/// house, unmarried, a skill above a mark, a trait, what they think of you and the office they hold, with what each row needs to be
/// sorted and acted on. Read only and RNG-free. The window is FinderBox.razor; a row opens the person's card, a courtship
/// (<see cref="CourtCommand"/>) or, for one of your own house, an appointment (<see cref="Posts"/>).
/// </summary>
public static class Finder
{
    public const int AnyRegard = -101;
    /// <summary>The office filter: anyone, no post at all, any post, an office of the Reach, a governor, an admiral, a seat on a council.</summary>
    public const string NoPost = "none", AnyPost = "any", Reach = "office", Governor = "governor", Admiral = "admiral", Council = "council";
    public static readonly (string key, string name)[] Offices =
        { ("", "Any or none"), (NoPost, "Holds no post"), (AnyPost, "Holds a post"), (Reach, "An office of the Reach"), (Governor, "A governor"), (Admiral, "An admiral"), (Council, "A seat on a council") };
    /// <summary>The regard filter: what they think of you, at least.</summary>
    public static readonly (int at, string name)[] Regards = { (AnyRegard, "Any regard"), (50, "Thinks well of you, 50 or more"), (20, "Friendly, 20 or more"), (0, "Not against you, 0 or more"), (-20, "No worse than cool, −20") };

    /// <summary>Who may be found: everyone alive and known, the head of your house apart.</summary>
    public static IEnumerable<Character> Known(World w) =>
        w.LivingCharacters().Where(c => c.Id != w.ProtagonistId && !World.Outsider(c.HouseId) && !c.Flags.Contains(DynastySystem.HiddenFlag) && w.House(c.HouseId) != null);

    /// <summary>The finder's rows for this query, best at the skill asked for first (or at their best skill), then by name.</summary>
    public static List<FinderRow> Find(World w, ContentDatabase content, FinderQuery q)
    {
        var rows = new List<FinderRow>(); var p = w.Protagonist; string mine = p?.HouseId ?? "";
        string name = q.Name.Trim();
        foreach (var c in Known(w))
        {
            if (c.Age < q.AgeMin || c.Age > q.AgeMax) continue;
            if (q.Sex.Length > 0 && c.Sex != q.Sex) continue;
            if (q.HouseId.Length > 0 && c.HouseId != q.HouseId) continue;
            var spouse = DynastySystem.Spouse(w, c);
            if (q.Unmarried && (spouse != null || CourtshipSystem.Promised(w, c.Id))) continue;
            if (q.Skill.Length > 0 && c.Skill(q.Skill) <= q.SkillAbove) continue;
            if (q.Skill.Length == 0 && q.SkillAbove > 0 && (c.Skills.Values.DefaultIfEmpty(0).Max()) <= q.SkillAbove) continue;
            if (q.Trait.Length > 0 && !c.NatureTraits.Contains(q.Trait) && !c.AptitudeTraits.Contains(q.Trait)) continue;
            int regard = p == null ? 0 : Opinion.Of(w, c.Id, p.Id);
            if (q.RegardAbove > AnyRegard && regard < q.RegardAbove) continue;
            var (office, kind) = OfficeOf(w, content, c);
            if (q.Office == NoPost && kind.Length > 0) continue;
            if (q.Office == AnyPost && kind.Length == 0) continue;
            if (q.Office is Reach or Governor or Admiral or Council && kind != q.Office) continue;
            if (name.Length > 0 && !c.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) continue;
            var best = c.Skills.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).FirstOrDefault();
            var house = w.House(c.HouseId)!;
            string traits = string.Join(", ", c.NatureTraits.Concat(c.AptitudeTraits).Select(t => TraitName(content, t)).OrderBy(t => t, StringComparer.Ordinal));
            rows.Add(new FinderRow(c.Id, c.Name, c.Sex, c.Age, c.HouseId, house.Name, house.AccentColor, best.Key ?? "", best.Value, q.Skill.Length > 0 ? c.Skill(q.Skill) : best.Value,
                regard, office, kind, spouse?.Name ?? (CourtshipSystem.Promised(w, c.Id) ? "promised" : ""), traits, c.HouseId == mine));
        }
        return rows.OrderByDescending(r => r.Skill).ThenBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The post or office a person holds, said ("Consul", "governor of Highmarch", "admiral of the 2nd Squadron", "steward of House
    /// Marrow"), and its kind for the filter ("" when they hold none). The highest is said when they hold several.</summary>
    public static (string said, string kind) OfficeOf(World w, ContentDatabase content, Character c)
    {
        if (w.Offices.FirstOrDefault(o => o.CharacterId == c.Id) is { } o) return (content.Offices.Def(o.OfficeId)?.Name ?? o.OfficeId, Reach);
        if (w.Magistrates.FirstOrDefault(m => m.CharacterId == c.Id) is { } m) return (content.Offices.Rungs.FirstOrDefault(r => r.Id == m.OfficeId)?.Name ?? m.OfficeId, Reach);
        if (w.Holdings.Values.Where(h => h.GovernorId == c.Id).OrderBy(h => h.Id, StringComparer.Ordinal).ToList() is { Count: > 0 } held)
            return ("governor of " + held[0].Name + (held.Count > 1 ? $" and {Counted.Of(held.Count - 1, "world")} more" : ""), Governor);
        if (w.Fleets.Values.Where(f => f.AdmiralId == c.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault() is { } fl) return ("admiral of " + fl.Name, Admiral);
        if (w.House(c.HouseId)?.Duties.FirstOrDefault(d => d.HolderId == c.Id) is { } d) return (HouseholdSystem.RoleName(d.Role).ToLowerInvariant() + " of " + w.House(c.HouseId)!.Name, Council);
        return ("", "");
    }

    /// <summary>The post a person holds, short, to stand beside their rank (the QA pass of year 12: Tamsin was "Cadet" in the family list
    /// and the house's admiral and general on the Military window): what <see cref="OfficeOf"/> says, or a fleet's captaincy, or a command
    /// by service; "" for none.</summary>
    public static string PostOf(World w, ContentDatabase content, Character c)
    {
        var (said, _) = OfficeOf(w, content, c); if (said.Length > 0) return said;
        if (w.Fleets.Values.Where(f => f.CaptainId == c.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault() is { } ship) return "captain of " + ship.Name;
        return ServiceSystem.Held(w, c) is { } served ? "in command of " + served.FleetName : "";
    }

    /// <summary>A rank in a service with the post beside it: "Cadet, admiral of The Lion's Fleet", "Cadet", "steward of House Castellan";
    /// "" for neither.</summary>
    public static string RankAndPost(World w, ContentDatabase content, Character c)
    {
        string? rank = content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era); string post = c.Alive ? PostOf(w, content, c) : "";
        return rank != null && post.Length > 0 ? $"{rank}, {post}" : rank ?? post;
    }

    /// <summary>A trait's name as the content gives it.</summary>
    public static string TraitName(ContentDatabase content, string id) =>
        content.Traits.Nature.Concat(content.Traits.Temperament).Concat(content.Traits.Aptitude).FirstOrDefault(t => t.Id == id)?.Name ?? id;

    /// <summary>Every trait a person can have, for the filter, by name.</summary>
    public static List<(string id, string name)> Traits(ContentDatabase content) =>
        content.Traits.Nature.Concat(content.Traits.Temperament).Concat(content.Traits.Aptitude).Select(t => (t.Id, t.Name)).DistinctBy(t => t.Id).OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

    /// <summary>Who of your house could court this person: you, if you are free, and each of the house who is free to; best first.</summary>
    public static List<Character> Suitors(World w)
    {
        if (w.Protagonist is not { Alive: true } p) return new();
        return w.LivingCharacters().Where(c => c.HouseId == p.HouseId && c.Age >= CourtshipSystem.BetrothalAge && DynastySystem.Spouse(w, c) == null && !CourtshipSystem.Promised(w, c.Id) && !c.Flags.Contains(DynastySystem.HiddenFlag))
            .OrderByDescending(c => c.Id == p.Id).ThenByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The posts of your house one of it could be named to from the finder: each seat of the council, the governing of each of your
    /// worlds and the command of each of your fleets, keyed as the empty posts are ("council:steward", "governor:{world}", "admiral:{fleet}").
    /// <see cref="EmptyPosts.FillWith"/> gives the order for any of them.</summary>
    public static List<(string key, string label)> Posts(World w, Character who)
    {
        var list = new List<(string, string)>();
        if (w.Protagonist is not { Alive: true } p || w.House(p.HouseId) is not { } house || who.HouseId != house.Id || who.Age < DynastySystem.AgeOfMajority) return list;
        foreach (var role in HouseholdSystem.Roles)
        {
            var d = house.Duty(role); string holder = d != null ? w.Char(d.HolderId)?.Name ?? "" : "";
            if (d?.HolderId == who.Id) continue;
            list.Add((Vacancies.Council + ":" + role, $"The {HouseholdSystem.RoleName(role).ToLowerInvariant()}'s seat{(holder.Length > 0 ? $", held by {holder}" : ", empty")}"));
        }
        foreach (var h in w.Holdings.Values.Where(h => h.OwnerId == house.Id && h.IsPlanet && h.GovernorId != who.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
            list.Add((Vacancies.Governor + ":" + h.Id, $"The governing of {h.Name}{(w.Char(h.GovernorId) is { Alive: true } g ? $", held by {g.Name}" : ", empty")}"));
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.AdmiralId != who.Id && f.Company.Length == 0 && f.LevyOf.Length == 0).OrderBy(f => f.Id, StringComparer.Ordinal))
            list.Add((Vacancies.Admiral + ":" + f.Id, $"The command of {f.Name}{(w.Char(f.AdmiralId) is { Alive: true } a ? $", held by {a.Name}" : ", empty")}"));
        return list;
    }
}
