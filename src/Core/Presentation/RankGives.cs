using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What each rung of the ladder of titles gives a house (persona playtest, round 1, C-17: "I climbed to both and found no list anywhere
/// of what they grant"): the seats the rank itself brings in the Senate, the voice to move motions, the hull classes, buildings, great
/// works and ventures it opens, the room in the household, the standing in the Senate's order, and what it lets a house do about the
/// throne; then how it is earned. Read from the same rules and content the engine reads (SenateSystem.Weight, the classes' and the
/// buildings' minimum rank, HouseholdSystem.Room, OrderSystem, ThroneSystem), so the list cannot say what the rung does not do.
/// </summary>
public static class RankGives
{
    /// <summary>What reaching <paramref name="t"/> gives over the rung below it, each a short clause, the first the seats.</summary>
    public static List<string> Of(World w, ContentDatabase content, TitleDef t)
    {
        int r = t.Rank; var lines = new List<string>();
        if (r <= 0) { lines.Add("a vote in the Senate, by the house's influence there, but no seat from rank"); return lines; }
        lines.Add($"one more seat in the Senate from the rank itself: {Counted.Seats(r)} in all, and so as many votes more in the consular count");
        if (r == SenateSystem.ProposerTitleRank) lines.Add("a voice in the Senate by its land: the house may move motions");
        var hulls = content.ShipClasses.Defs.Where(c => c.MinTitleRank == r).Select(c => Counted.Lower(c.Name) + "s").ToList();
        if (hulls.Count > 0) lines.Add("its yards may lay down " + SenateSystem.AndList(hulls));
        var builds = content.Holdings.Buildings.Where(b => b.MinTitleRank == r).Select(b => b.Name)
            .Concat(content.Holdings.Works.Where(x => x.MinTitleRank == r).Select(x => x.Name))
            .Concat(content.Businesses.Defs.Where(b => b.MinTitleRank == r).Select(b => b.Name)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (builds.Count > 0) lines.Add($"it may build {(builds.Count > 4 ? SenateSystem.AndList(builds.Take(4).ToList()) + $", and {builds.Count - 4} more" : SenateSystem.AndList(builds))}");
        lines.Add($"room for one more in the household ({HouseholdSystem.Room(new House { Title = t.Id })} with the plainest seat)");
        lines.Add("6 more standing in the Senate's order");
        if (r == Title.RankOf(Title.Duke)) lines.Add("it may raise a standard against a throne, or stand behind a fleet raised for one");
        if (r == Title.RankOf(Title.Archduke)) lines.Add(w.IsImperium ? "it may proclaim itself to the throne" : "it may proclaim the Imperium, and end the Republic by its own act");
        return lines;
    }

    /// <summary>How the rung is had, in one sentence.</summary>
    public static string Earned(TitleDef t)
    {
        if (t.LegitimacyRequirement <= 0) return "Every house starts here.";
        if (t.Id == Title.Emperor) return $"Legitimacy {t.LegitimacyRequirement}; it is not petitioned for: it is proclaimed, or taken.";
        if (t.Rank < ProgressionSystem.LandedFromRank) return $"Legitimacy {t.LegitimacyRequirement}; a petition is granted to a house that has it.";
        return $"Legitimacy {t.LegitimacyRequirement}, and {Counted.Worlds(ProgressionSystem.WorldsFor(t.Rank))} or {Counted.Seats(ProgressionSystem.SeatsFor(t.Rank))} in the Senate, either one enough; a petition for it is voted by the Senate.";
    }
}
