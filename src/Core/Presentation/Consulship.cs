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
}
