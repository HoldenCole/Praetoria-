using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The parts of the game a newcomer never finds by themselves, each pointed at once, in the year in brief of the first year it matters
/// (the persona loop, round 4, newcomer C11, C16 and D16: the council's six posts left empty for eleven years, an heir of eleven with no
/// tutor, 53,100 credits lying still for twenty-five years). One line each, said once in a game and never again, so the game stays quiet:
/// the council when all of it is still empty after a year, a tutor when a child of the house is of an age to learn and none is paid for,
/// idle money when the Ledger's own note on it (<see cref="MoneyTrap.Idle"/>) first holds. Kept as the year opens
/// (<see cref="Point"/>): the year in a counter, the line in the world's facts, so the brief reads the same when it is opened again.
/// </summary>
public static partial class YearInBrief
{
    public const string PointedPrefix = "pointed:";
    public const string PointCouncil = "council", PointTutor = "tutor", PointIdle = "idle";

    /// <summary>Called as a year opens, with the year ahead the top bar shows: each pointer whose time has come and that was never said is
    /// kept for the brief of the year just ended.</summary>
    public static void Point(World w, YearAhead? ahead)
    {
        if (w.InAcademy || w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } house) return;
        int year = w.Turn - 1; if (year < 1) return;
        void Note(string what, string? text)
        {
            if (text == null || w.WorldCounters.ContainsKey(PointedPrefix + what)) return;
            w.WorldCounters[PointedPrefix + what] = year; w.Facts[PointedPrefix + what] = text;
        }
        // the first year's brief is long enough: the council and a tutor are pointed at from the second year on, once a year has gone without
        if (year >= 2) Note(PointCouncil, CouncilSays(w, head, house));
        if (year >= 2) Note(PointTutor, TutorSays(w, house));
        Note(PointIdle, MoneyTrap.Idle(w, house, head, ahead) is { } idle ? idle + " The Exchange's ventures say what each would earn, and when it pays back; the Ledger's To spend on, what coin buys besides more coin: a hall of the house, a foundation, games for the capital, a world a house would sell." : null);
    }

    /// <summary>"The council's six posts are all empty ...", when nobody of the house holds any of them and one of the house could; else null.</summary>
    public static string? CouncilSays(World w, Character head, House house)
    {
        if (house.Duties.Any(d => HouseholdSystem.Roles.Contains(d.Role))) return null;
        if (!HouseholdSystem.Eligible(w, house).Any(c => HouseholdSystem.AssignRefusal(w, head, HouseholdSystem.Steward, c) == null)) return null;
        return $"The council's {Praetoria.Core.Counted.Word(HouseholdSystem.Roles.Length)} posts are all empty, and an empty post is work you do yourself or work nobody does. "
             + "The House window's Council tab says who of the house could take each.";
    }

    /// <summary>"Lucan is 11 and has no tutor ...", for the house's child of an age to learn with no tutor paid, fostered nowhere and taught
    /// by no court tutor (the heir before the rest, then the eldest); else null.</summary>
    public static string? TutorSays(World w, House house)
    {
        if (EducationSystem.CourtTutor(w, house) != null) return null;
        var line = w.Protagonist is { } head ? DynastySystem.FindHeir(w, head)?.Id ?? "" : "";
        var child = w.LivingCharacters()
            .Where(c => c.HouseId == house.Id && c.Age >= EducationSystem.SchoolAge && c.Age < EducationSystem.Adult && c.Tutor == 0 && EducationSystem.FosteredIn(w, c) == null)
            .OrderByDescending(c => c.Id == line).ThenByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        if (child == null) return null;
        return $"{child.Name} is {child.Age} and has no tutor. A tutor adds a point a year to what {Pronoun.He(child)} is learning, for "
             + $"{Praetoria.Core.Money.Credits(EducationSystem.GoodTutorCredits)} a year, or {Praetoria.Core.Money.Credits(EducationSystem.BestTutorCredits)} for the best. One is chosen on the Dynasty window's Upbringing tab.";
    }

    /// <summary>The year's pointers, for the brief of <paramref name="year"/>: each said once, in the year it was kept for.</summary>
    private static IEnumerable<BriefLine> Pointers(World w, ContentDatabase content, int year, string mine)
    {
        foreach (var (what, kind, target) in new[] { (PointCouncil, Other, "house:council"), (PointTutor, Family, "dynasty:upbringing"), (PointIdle, Money, "exchange:ventures") })
            if (w.WorldCounters.TryGetValue(PointedPrefix + what, out int at) && at == year && w.Facts.TryGetValue(PointedPrefix + what, out var text) && text.Length > 0)
                yield return new BriefLine(kind, "info", text, target);
    }
}
