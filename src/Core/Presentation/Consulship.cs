using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The consulship as the Senate says it, from what the engine does (docs/STEAM_REVIEW.md, item 8). Under the Imperium no consul is
/// elected: <see cref="ElectionSystem.Due"/> is never true, standing is refused ("the Emperor holds every office"), and the throne takes
/// up every office of the Reach each year but the two consulships, whose terms end at the throne (<see cref="OfficeSystem.TakeAll"/>). The Senate used to count
/// down to an election all the same ("Consuls elected in 8 years") while the Imperium's lecture said there were none. While emergency
/// powers run no election is held either, and one that fell due is held the year after they are laid down.
/// </summary>
public static class Consulship
{
    /// <summary>Is a consul elected in this age at all.</summary>
    public static bool Elected(World w, OfficeCatalog offices) => !w.IsImperium && ElectionSystem.ConsulOffices(offices).Any();

    /// <summary>The consulship in a few words for the Senate's header, and its tooltip.</summary>
    public static (string fact, string tip) Fact(World w, OfficeCatalog offices, string houseId)
    {
        var defs = ElectionSystem.ConsulOffices(offices).ToList();
        if (defs.Count == 0) return ("No consulship", "The Senate of this age elects no consuls.");
        if (w.IsImperium) return ("No consuls elected", ImperiumSays(w, offices));
        int term = defs[0].TermTurns > 0 ? defs[0].TermTurns : ElectionSystem.Every;
        string every = $"Two consuls are elected every {Counted.Years(term)}, by the weight of the houses that vote for them.";
        if (ElectionSystem.IsConsul(w, offices, houseId)) return ("You hold the consulship", every);
        if (w.Emergency is { } em && em.Terms != ConsulSystem.Narrow) return ("No election while the powers run", $"{every} No election is held while a consul holds emergency powers: one that falls due is held the year after they are laid down.");
        int n = ElectionSystem.CountIn(w);
        if (w.Counter(ElectionSystem.OwedKey) > 0) n = 0;
        return (n == 0 ? "Consuls elected this year" : n == 1 ? "Consuls elected next year" : $"Consuls elected in {Counted.Years(n)}", every);
    }

    /// <summary>The Imperium's consulship in a sentence: no consul is elected, and who holds the two chairs now.</summary>
    public static string ImperiumSays(World w, OfficeCatalog offices)
    {
        var held = ElectionSystem.ConsulOffices(offices).Select(d => (d, h: OfficeSystem.Holding(w, d.Id))).ToList();
        string now = held.All(x => x.h == null) ? "Both chairs stand empty."
            : string.Join(" ", held.Select(x => x.h is { } h ? $"{x.d.Name}: {w.Char(h.CharacterId)?.Name ?? "no one"} of {w.House(h.HouseId)?.Name ?? h.HouseId}." : $"{x.d.Name}: empty."));
        return "Under the Imperium no consul is elected and no election is held: "
            + (ThroneSystem.Emperor(w) is { } throne ? $"the consuls' terms ended at the throne, which holds every other office of the Reach, and {throne.Name} holds the throne. " : "the throne that would hold every office of the Reach stands empty. ") + now;
    }
    /// <summary>Where the count for consul stands today, for the Senate's consulship box: who would be elected and how far the player's house
    /// is from it. While a chair is owed a suffect and the regular count is not this year (<see cref="ElectionSystem.HoldSuffect"/>), the
    /// count at the year's end is the suffect's: only the empty chairs are filled, and no house that sits in the other stands (the persona
    /// loop, round 3, politics 14: "2 are chosen, the most votes first" for one empty chair).</summary>
    public static string Chances(World w, OfficeCatalog offices, ElectionCard el)
    {
        string mine = w.Protagonist?.HouseId ?? "";
        var empty = ElectionSystem.CountIn(w) != 0 && w.Emergency == null ? ElectionSystem.SuffectChairs(w, offices) : new List<OfficeDef>();
        bool suffect = empty.Count > 0; int seats = suffect ? empty.Count : ElectionSystem.ConsulOffices(offices).Count();
        var sitting = suffect ? ElectionSystem.ConsulOffices(offices).Select(d => OfficeSystem.HolderHouse(w, d.Id)).Where(x => x != null).ToHashSet() : new HashSet<string?>();
        var order = el.Nominees.Where(n => !sitting.Contains(n.HouseId)).OrderByDescending(n => n.Tally).ThenBy(n => n.HouseId, StringComparer.Ordinal).ToList();
        var winners = order.Take(seats).ToList();
        string chairs = SenateSystem.AndList(empty.Select(d => d.Name).ToList());
        string said = (winners.Count == 0 ? (suffect ? $"No house of standing has a candidate yet for the empty chair of {chairs}. " : "No house of standing has a candidate yet. ")
                : suffect ? $"As the houses would vote today, {SenateSystem.AndList(winners.Select(n => $"{n.HouseName} ({n.Tally})").ToList())} would be elected suffect: {(seats == 1 ? "one is chosen" : $"{Counted.Word(seats)} are chosen")}, to the empty chair{(seats == 1 ? "" : "s")} of {chairs} for the rest of the term{(sitting.Count > 0 ? ", and the house that sits in the other chair does not stand" : "")}. "
                : $"As the houses would vote today, {SenateSystem.AndList(winners.Select(n => $"{n.HouseName} ({n.Tally})").ToList())} would be elected: {(seats == 1 ? "one is chosen" : $"{Counted.Word(seats)} are chosen, the most votes first")}. ")
            + "A house votes for its own candidate, else the one it has pledged its seats to, else its patron's, else its bench's; a house on no bench for the candidate whose head it likes best.";
        int at = order.FindIndex(n => n.HouseId == mine);
        if (at < 0) return said + (el.Standing ? "" : " Your house has no candidate in the count.");
        if (at < seats) { int next = order.Count > seats ? order[seats].Tally : 0; return said + $" Your house is {(at == 0 ? "first" : "second")} with {order[at].Tally}, {order[at].Tally - next} clear of the first house left out."; }
        return said + $" Your house is {OverTime.Ordinal(at + 1)} with {order[at].Tally}: {winners[^1].Tally - order[at].Tally + 1} more would put it among the elected. A canvass adds one; a house that comes over to your bench, or takes you for patron, brings its seats.";
    }
}
