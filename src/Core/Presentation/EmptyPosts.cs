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
            string kind = p.Kind == Vacancies.Governor ? Presentation.Alerts.Governor : p.Kind == Vacancies.Council ? Presentation.Alerts.Council : Presentation.Alerts.Household;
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
        string was = v.Why == "seat" ? $"since {who} took the seat" : v.Why == "taken" ? $"since it was taken{(v.Turn < w.Turn ? $" in year {v.Turn}" : "")} and {who} governed it no more" : $"since {who} died{(v.Turn < w.Turn ? $" in year {v.Turn}" : "")}";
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
            default: return null;
        }
    }
}
