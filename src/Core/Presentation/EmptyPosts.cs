using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>A post a death or a succession emptied (<see cref="Vacancies"/>), as the player is shown it: what it is, who left it and how,
/// the best of the house able to take it and why, the command that names them (<see cref="Fill"/>, null when nobody can), the window where
/// another can be chosen, and whether it is filled already (the succession's checklist ticks it).</summary>
public sealed record EmptyPost(string Key, string Kind, string What, string Was, string Window, Character? Best, string BestSays, ICommand? Fill, bool Filled, string HeldBy);

/// <summary>
/// The posts of the player's house that a death or a succession emptied (docs/HOUSEHOLD.md, "Posts a death empties"; docs/QOL_PLAYTEST.md,
/// item 11): one alert each, which offers the best of the house to take it in one click, and the succession's checklist "What passes, what
/// lapses". Read only, RNG-free: the choice of the best is the same as the window's own order (the council by fitness for the post, a
/// world's governing by administration, the court by what the family brings to the place).
/// </summary>
public static class EmptyPosts
{
    /// <summary>Where an empty post's alert goes: "fill:" and the post's key ("fill:council:steward"); the client offers the best to take it.</summary>
    public const string Go = "fill:";
    /// <summary>Where the box that fills every empty post at once opens ("fill:all").</summary>
    public const string All = Go + "all";

    public static string KeyOf(Vacancy v) => v.Kind + ":" + v.Id;

    /// <summary>The posts emptied and empty still (and, with <paramref name="filled"/>, those filled since), the oldest first.</summary>
    public static List<EmptyPost> Of(World w, ContentDatabase content, bool filled = false, int? turn = null)
    {
        var list = new List<EmptyPost>();
        if (w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } house) return list;
        foreach (var v in w.Vacancies.Where(v => (turn == null || v.Turn == turn) && w.Turn - v.Turn <= Vacancies.Years))
        {
            bool empty = Vacancies.Empty(w, v);
            if (!empty && !filled) continue;
            if (Build(w, content, head, house, v, !empty) is { } post) list.Add(post);
        }
        return list;
    }

    /// <summary>One post by its key, as <see cref="Of"/> gives it.</summary>
    public static EmptyPost? Find(World w, ContentDatabase content, string key) => Of(w, content, filled: true).FirstOrDefault(p => p.Key == key);

    /// <summary>The alerts: one for each post that is empty still, kept in this one place (Alerts.For calls it). A world whose governing a death
    /// emptied is alerted here, with who should take it, and not again as a world with no governor.</summary>
    public static void Alerts(World w, ContentDatabase content, List<Alert> list)
    {
        foreach (var p in Of(w, content))
        {
            string kind = p.Kind == Vacancies.Governor ? Presentation.Alerts.Governor : p.Kind == Vacancies.Council ? Presentation.Alerts.Council : p.Kind == Vacancies.Admiral ? Presentation.Alerts.Fleet : Presentation.Alerts.Household;
            string text = p.Best != null ? $"{p.What} is empty {p.Was}: {p.Best.Name} is the best of the house to take it ({p.BestSays}). Click to name {Pronoun.Him(p.Best)}"
                : $"{p.What} is empty {p.Was}, and {p.BestSays}";
            if (p.Kind == Vacancies.Governor && w.Holding(p.Key[(Vacancies.Governor.Length + 1)..]) is { } h)
                list.RemoveAll(a => a.Kind == Presentation.Alerts.Governor && (a.Text.StartsWith(h.Name + " has no governor", StringComparison.Ordinal) || a.Text.StartsWith(Places.Holding(w, h) + " has no governor", StringComparison.Ordinal)));
            // a world with nobody governing it is a danger, as its own alert was; an empty seat or place is a choice to make
            string severity = p.Kind == Vacancies.Governor ? Presentation.Alerts.Danger : p.Best != null ? Presentation.Alerts.Decision : Presentation.Alerts.Info;
            list.Add(new Alert(kind, severity, Presentation.Alerts.Plain(text), p.Best != null ? Go + p.Key : p.Window));
        }
    }

    private static EmptyPost? Build(World w, ContentDatabase content, Character head, House house, Vacancy v, bool filled)
    {
        var left = w.Char(v.LeftById); string who = left?.Name ?? "its holder";
        string was = v.Why == "seat" ? $"since {who} took the seat" : v.Why == "dismissed" ? $"since {who} left it{(v.Turn < w.Turn ? $" in year {v.Turn}" : "")}" : v.Why == "taken" ? $"since it was taken{(v.Turn < w.Turn ? $" in year {v.Turn}" : "")} and {who} governed it no more" : $"since {who} died{(v.Turn < w.Turn ? $" in year {v.Turn}" : "")}";
        switch (v.Kind)
        {
            case Vacancies.Council:
            {
                string role = v.Id, name = HouseholdSystem.RoleName(role).ToLowerInvariant();
                var d = house.Duty(role);
                var best = HouseholdSystem.Eligible(w, house).Where(k => HouseholdSystem.AssignRefusal(w, head, role, k) == null)
                    .OrderByDescending(k => HouseholdSystem.Fit(k, role)).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault();
                string orders = HouseholdSystem.OrdersSay(w, house, role);
                return new EmptyPost(KeyOf(v), v.Kind, $"The {name}'s seat", was, "house:council", filled ? null : best,
                    best == null ? "nobody grown of the house can take it" : $"skill {HouseholdSystem.Fit(best, role)}; the post's orders stand: {orders}",
                    filled || best == null ? null : new DelegateCommand(head.Id, role, best.Id, HouseholdSystem.OrdersOf(house, role).Reserve), filled, w.Char(d?.HolderId ?? "")?.Name ?? "");
            }
            case Vacancies.Governor:
            {
                if (w.Holding(v.Id) is not { } h) return null;
                var posted = w.Holdings.Values.Where(x => x.Id != h.Id).Select(x => x.GovernorId).Where(id => id.Length > 0).ToHashSet();
                var best = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag)
                        && (c.Id == head.Id || (!c.Flags.Contains(FamilySystem.DefiantFlag) && Opinion.Of(w, c.Id, head.Id) >= FamilySystem.DefyBelow)))
                    .OrderByDescending(c => c.Skill("administration")).ThenBy(c => posted.Contains(c.Id)).ThenByDescending(c => c.Id == head.Id).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                return new EmptyPost(KeyOf(v), v.Kind, $"The governing of {Places.Holding(w, h)}", was, Presentation.Alerts.GovernorChair + h.Id, filled ? null : best,
                    best == null ? "nobody grown of the house can take it" : $"administration {best.Skill("administration")}{(best.Id == head.Id ? ", and you may govern it yourself" : "")}; naming a governor costs 1 influence",
                    filled || best == null ? null : new AppointGovernorCommand(head.Id, h.Id, best.Id), filled, w.Char(h.GovernorId) is { Alive: true } g ? g.Name : "");
            }
            case Vacancies.Court:
            {
                string role = v.Id, name = CourtSystem.Name(role).ToLowerInvariant();
                var best = w.LivingCharacters().Where(k => k.HouseId == house.Id && CourtSystem.AppointRefusal(w, head, role, k) == null)
                    .OrderByDescending(k => CourtSystem.KinFit(k, role)).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault();
                return new EmptyPost(KeyOf(v), v.Kind, $"The place of {name} at court", was, "house:court", filled ? null : best,
                    best == null ? "nobody of the family can take it: one of those who offer can be hired, under House, Court" : $"skill {CourtSystem.KinFit(best, role)}",
                    filled || best == null ? null : new RetainerCommand(head.Id, RetainerCommand.Appoint, role, best.Id, content.Names), filled, house.Position(role)?.Name ?? "");
            }
            case Vacancies.Admiral:
            {
                if (!w.Fleets.TryGetValue(v.Id, out var f)) return null;
                var best = Choices(w, head, house, v).FirstOrDefault().who;
                return new EmptyPost(KeyOf(v), v.Kind, $"The command of {f.Name}", was, "military:deck", filled ? null : best,
                    best == null ? "nobody grown of the house can take it" : $"tactics {best.Skill("tactics")}; naming an admiral costs 1 agent",
                    filled || best == null ? null : new AssignAdmiralCommand(head.Id, f.Id, best.Id), filled, w.Char(f.AdmiralId) is { Alive: true } a ? a.Name : "");
            }
            default: return null;
        }
    }

    // ---------------- all at once (the persona playtest, round 1, I-15) ----------------
    // "She held four posts when she died ... The brief lists each one 'Left empty ... Fill it here'." One box fills them all: each post with
    // the best of the house proposed (no one proposed for two), any of them changed, and one order that names them all (FillPostsCommand).

    /// <summary>One empty post in the box: the post, everyone who may take it with the skill that counts for it (the best first), and who
    /// is proposed ("" when nobody is left to propose).</summary>
    public sealed record PostPlan(EmptyPost Post, IReadOnlyList<(Character who, int skill, string note)> Choices, string Proposed, string SkillName);

    /// <summary>Who may take an empty post, the best first, with the skill that counts for it and a dim note.</summary>
    public static List<(Character who, int skill, string note)> Choices(World w, Character head, House house, Vacancy v)
    {
        var grown = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag)).ToList();
        string Holds(Character c) => house.Duties.FirstOrDefault(d => d.HolderId == c.Id) is { } d ? "holds the " + HouseholdSystem.RoleName(d.Role).ToLowerInvariant() + "'s seat"
            : w.Fleets.Values.FirstOrDefault(x => x.AdmiralId == c.Id) is { } fl ? "commands " + fl.Name : w.Holdings.Values.Count(h => h.GovernorId == c.Id) is > 0 and var n ? "governs " + Counted.Of(n, "world") : "free";
        switch (v.Kind)
        {
            case Vacancies.Council:
                return HouseholdSystem.Eligible(w, house).Where(k => HouseholdSystem.AssignRefusal(w, head, v.Id, k) == null)
                    .OrderByDescending(k => HouseholdSystem.Fit(k, v.Id)).ThenBy(k => k.Id, StringComparer.Ordinal).Select(k => (k, HouseholdSystem.Fit(k, v.Id), Holds(k))).ToList();
            case Vacancies.Governor:
                return grown.Where(c => c.Id == head.Id || (!c.Flags.Contains(FamilySystem.DefiantFlag) && Opinion.Of(w, c.Id, head.Id) >= FamilySystem.DefyBelow))
                    .OrderByDescending(c => c.Skill("administration")).ThenByDescending(c => c.Id == head.Id).ThenBy(c => c.Id, StringComparer.Ordinal)
                    .Select(c => (c, c.Skill("administration"), c.Id == head.Id ? "you govern it yourself" : Holds(c))).ToList();
            case Vacancies.Court:
                return w.LivingCharacters().Where(k => k.HouseId == house.Id && CourtSystem.AppointRefusal(w, head, v.Id, k) == null)
                    .OrderByDescending(k => CourtSystem.KinFit(k, v.Id)).ThenBy(k => k.Id, StringComparer.Ordinal).Select(k => (k, CourtSystem.KinFit(k, v.Id), Holds(k))).ToList();
            case Vacancies.Admiral:
                return grown.Where(c => ChargeSystem.NoCommandSays(w, c, c.Id == head.Id) == null && TriumphSystem.HomeRefusal(w, c) == null && !CaesarSystem.Barred(w, c))
                    .OrderByDescending(c => c.Skill("tactics")).ThenBy(c => w.Fleets.Values.Any(x => x.AdmiralId == c.Id)).ThenBy(c => c.Id, StringComparer.Ordinal)
                    .Select(c => (c, c.Skill("tactics"), Holds(c))).ToList();
            default: return new();
        }
    }

    /// <summary>The skill that counts for a post of this kind, in words.</summary>
    public static string SkillOf(Vacancy v) => v.Kind switch { Vacancies.Governor => "administration", Vacancies.Admiral => "tactics", _ => "skill" };

    /// <summary>The box: every post empty still, each with the best proposed, no one proposed for two posts (but you may govern more than one
    /// world), the oldest first.</summary>
    public static List<PostPlan> Plan(World w, ContentDatabase content)
    {
        var list = new List<PostPlan>(); var taken = new HashSet<string>();
        if (w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } house) return list;
        foreach (var v in w.Vacancies.Where(v => w.Turn - v.Turn <= Vacancies.Years && Vacancies.Empty(w, v)).OrderBy(v => v.Turn).ThenBy(v => v.Kind == Vacancies.Council ? 0 : v.Kind == Vacancies.Governor ? 1 : v.Kind == Vacancies.Admiral ? 2 : 3).ThenBy(v => v.Id, StringComparer.Ordinal))
        {
            if (Build(w, content, head, house, v, false) is not { } post) continue;
            var choices = Choices(w, head, house, v);
            var pick = choices.FirstOrDefault(x => !taken.Contains(x.who.Id) && x.note == "free").who ?? choices.FirstOrDefault(x => !taken.Contains(x.who.Id)).who
                ?? (v.Kind == Vacancies.Governor ? choices.FirstOrDefault().who : null);
            if (pick != null && !(v.Kind == Vacancies.Governor && pick.Id == head.Id)) taken.Add(pick.Id);
            list.Add(new PostPlan(post, choices, pick?.Id ?? "", SkillOf(v)));
        }
        return list;
    }

    /// <summary>The order that names this person to this empty post: the same order the post's own window gives.</summary>
    public static ICommand? FillWith(World w, ContentDatabase content, string key, string personId)
    {
        if (w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } house || personId.Length == 0) return null;
        int i = key.IndexOf(':'); if (i < 0) return null; string kind = key[..i], id = key[(i + 1)..];
        return kind switch
        {
            Vacancies.Council => new DelegateCommand(head.Id, id, personId, HouseholdSystem.OrdersOf(house, id).Reserve),
            Vacancies.Governor => new AppointGovernorCommand(head.Id, id, personId),
            Vacancies.Court => new RetainerCommand(head.Id, RetainerCommand.Appoint, id, personId, content.Names),
            Vacancies.Admiral => new AssignAdmiralCommand(head.Id, id, personId),
            _ => null
        };
    }
}
