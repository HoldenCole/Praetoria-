namespace Praetoria.Core.Presentation;

/// <summary>
/// The Reach's past where a player meets it first (docs/LORE.md, "Where a player meets it"): a few lines of each written start's past,
/// in the game's plain voice, shown under the creator's header and in the start's plate tip. The Fallen House's says how it fell; the
/// rest say what the start's house is to the Republic and the Republic to the old kings. The first years' report of the fall is
/// <c>how_the_house_fell</c> (content/events/fallen.json). Earth is never named (docs/LORE.md says what else it leaves out).
/// </summary>
public static class Lore
{
    /// <summary>The Reach in a line, for any start that has no past of its own.</summary>
    public const string Reach = "Eleven hundred years ago seven ships came into the Reach. The old kings of the Crown ruled it from Porphyra until their engines struck it from their lists, four hundred years ago; the houses they left behind paid the fleets themselves, and called themselves the Senate.";

    /// <summary>The past of a written start, or the Reach's in a line for one without its own.</summary>
    public static string PastOf(string scenarioId) => scenarioId switch
    {
        "the_fallen_house" => "House Voss held Anvil's Rest, the forge world, for four generations. For twenty years its yard ran on an engine that gave the orders, and Edric Voss signed none of them. Three years ago the engine sent a hull out unfinished, and it broke up on its first lane with two hundred aboard. Under the Signed Hand an order nobody signed is the head's own: Harrow brought the charge, the praetors found it proved, the fines took the fleet and the treasury, and Harrow took Anvil's Rest for the debts. Edric Voss died the winter after.",
        "the_old_lion" => "House Castellan sat in the first Senate at Aurelia Prime, four hundred years ago, when the houses the old kings left behind paid the fleets out of their own purses. It has held a seat in every Senate since. Aurel has held the house's seat for most of his life, and his brother has thought for most of it that the seat should have been his.",
        "the_circling_heir" => "House Serval's money is older than its rank. It lent to the houses that paid the first Senate's fleets, and the Golden Concourse has never let anyone forget it. Money that old draws relatives, and the Servals have plenty.",
        "the_new_man" => "Under the Signed Hand no engine may decide anything, so every bank in the Golden Concourse keeps clerks who sign for it, and a clerk who signs well can go far. The Cranes have no rank, no world and no name anyone's grandfather knew. Marcus signs well.",
        "the_risen_officer" => "The Senate's first fleets were paid from the houses' own purses and crewed by whoever would come, and the Navy has taken its officers from anywhere ever since. The great houses still command it. Kessa Vane has no name, no land and nobody behind her, and is a better officer than the dukes above her.",
        "the_academy" => "The first Senate founded the Academy of the Reach to train officers who would answer to the Senate and not to the Crown. Every great house sends its young there still, and the lesser houses send theirs to be seen.",
        "the_imperial_court" or "the_institute" => "The Republic ended within living memory: a general of House Aurelian came home with a fleet that would not disband, and the Senate voted the throne rather than fight. The Senate still sits, and under the Signed Hand the Emperor signs like anyone else. House Thorne is a knightly house with one fief, held at the Emperor's sufferance.",
        _ => Reach,
    };

    /// <summary>The first sentence of a start's past: what the start's plate says of it when the pointer rests on it.</summary>
    public static string FirstOf(string scenarioId)
    {
        string past = PastOf(scenarioId); int at = past.IndexOf(". ", StringComparison.Ordinal);
        return at < 0 ? past : past[..(at + 1)];
    }

    /// <summary>One of the Reach's standing laws (the persona playtest, B-16): what it says, its history in a paragraph, and what it does in
    /// play. They stand on Laws, The Reach, fixed: no motion of the Senate moves them.</summary>
    public sealed record StandingLaw(string Id, string Name, string Rule, string History, string InPlay, string Icon);

    /// <summary>The Signed Hand and the Clause of the Answer (docs/LORE.md), the two laws of the Reach older than any Act.</summary>
    public static readonly StandingLaw[] Standing =
    {
        new("signed_hand", "The Signed Hand", "Nothing binds a person until a living person has signed it, and the one who signed it answers for it.",
            "The Senate's first law, older than its courts. The old kings governed by the Ledger, counting engines that set every tax and posted every officer; the kings signed what the engines gave them, then stopped reading it, then stopped signing it. Four hundred years ago the Ledger struck the Reach from the Crown's lists. Nobody had decided it, so nobody could undo it. The houses the Crown left behind wrote the Signed Hand in the Senate's first year: a machine may think; it may not decide.",
            "An engine may not sign a house's orders: an order nobody signed is the head's own, as if spoken aloud, which is how the Fallen House fell. The Senate counts its votes by hand. A machine made to pass for a person is a forgery, and its maker is tried as a forger. The report \"The Unsigned Ledger\" turns on it.",
            "scroll-quill"),
        new("clause_of_the_answer", "The Clause of the Answer", "A meeting with a mind that is not human is the Senate's, never one house's.",
            "Written into the Senate's charter in its first year. The ruins older than the Reach, walls cut before the Keel came in by hands nobody can name, are the only sign there was ever another mind, and nobody has met one. The founders' point was never the stranger: it was that no one house should hold something the rest could not check, which is what they had just seen of the Crown's engines.",
            "No house may answer such a mind on its own account: none may speak for the Reach to it, trade with it, make war or terms with it, or claim its world. A house that digs in the ruins does so under the Clause, with a praetor's clerk on the site. It has never been used. The reports \"A Letter From the Spire\" and \"Under the Terraces\" turn on it.",
            "tied-scroll"),
    };

    /// <summary>The written starts that have a past of their own.</summary>
    public static readonly string[] Written =
        { "the_fallen_house", "the_old_lion", "the_circling_heir", "the_new_man", "the_risen_officer", "the_academy", "the_imperial_court", "the_institute" };
}
