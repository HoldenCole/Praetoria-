using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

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
        "the_middle_watch" => "A ship of the Reach carries four hundred people and one captain, and everybody who has ever been a captain was once the junior who stood the middle watch. The houses would rather that it went by blood, and mostly it does. But a ship that is badly kept comes home on a tow or not at all, and so there has always been a door. It is narrow, and it opens at four in the morning.",
        "the_risen_officer" => "The Senate's first fleets were paid from the houses' own purses and crewed by whoever would come, and the Navy has taken its officers from anywhere ever since. The great houses still command it. Kessa Vane has no name, no land and nobody behind her, and is a better officer than the dukes above her.",
        "the_academy" => "The first Senate founded the Academy of the Reach to train officers who would answer to the Senate and not to the Crown. Every great house sends its young there still, and the lesser houses send theirs to be seen.",
        "the_imperial_court" or "the_institute" => "The Republic ended within living memory: a general of House Aurelian came home with a fleet that would not disband, and the Senate voted the throne rather than fight. The Senate still sits, and under the Signed Hand the Emperor signs like anyone else. House Thorne is a knightly house with one fief, held at the Emperor's sufferance.",
        "the_borrowed_name" => "The great yards were built to pay for the first Senate's fleets, and the people who built them were given berths on the decks and no seat in anything. Highmarch has bought its ploughs from Drydock Nine for two hundred years. In all that time House Corvane never asked who made them, until a lifeboat was opened and somebody at the long table knew.",
        "the_loving_cup" => "There is a light at Midwater because a ship was lost there before there was a Senate, and nobody could agree afterwards who should have lit it. House Lathom built the lamp and House Ostrey laid the cable. Each has a paper that gives it the dues, and both papers are good. In sixty-one years the quarrel has cost more ships than the dark ever did.",
        "nine_days_at_the_gallows" => "The two great cranes on the roof were put there to lift ships out of the lane for mending. No ship has been mended there for a hundred years, and against the light the cranes look like what the place is called. Whoever holds the Gallows can shut the road between Last Harbour and Hollow Reach. In four generations nobody has thought of another reason to live there.",
        "the_long_command" => "Cinder Gate is the one road between the Republic's heart and its eastern worlds, and House Thalen has kept the toll there since before there was a Senate to object. Two years ago the Senate objected. The house broke with it, called home its officers, and burned thirty-two of the forty-one ships that were sent to discuss the matter.",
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
            "An engine may not sign a house's orders: an order nobody signed is the head's own, as if spoken aloud, which is how the Fallen House fell. The Senate counts its votes by hand. A machine made to pass for a person is a forgery, and its maker is tried as a forger.",
            "scroll-quill"),
        new("clause_of_the_answer", "The Clause of the Answer", "A meeting with a mind that is not human is the Senate's, never one house's.",
            "Written into the Senate's charter in its first year. The ruins older than the Reach, walls cut before the Keel came in by hands nobody can name, are the only sign there was ever another mind, and nobody has met one. The founders' point was never the stranger: it was that no one house should hold something the rest could not check, which is what they had just seen of the Crown's engines.",
            "No house may answer such a mind on its own account: none may speak for the Reach to it, trade with it, make war or terms with it, or claim its world. A house that digs in the ruins does so under the Clause, with a praetor's clerk on the site. It has never been used against a house of the Reach.",
            "tied-scroll"),
    };

    /// <summary>The reports of the Reach's past (content/events/lore.json): each counts itself in <see cref="SeenKey"/>, however it is answered.</summary>
    public static readonly string[] Reports = { "the_unsigned_ledger", "a_letter_from_the_spire", "under_the_terraces", "the_keels_captain", "the_engine_in_the_wall",
        "a_deed_from_porphyra", "word_of_the_outrider", "landing_day", "a_hand_that_was_not_there", "a_crown_hull_in_the_belts" };
    /// <summary>The reports that turn on each standing law, the one a law was "last read in".</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ReadIn = new Dictionary<string, string[]>
    {
        ["signed_hand"] = new[] { "the_unsigned_ledger", "the_engine_in_the_wall", "a_hand_that_was_not_there" },
        ["clause_of_the_answer"] = new[] { "a_letter_from_the_spire", "under_the_terraces" },
    };

    // ---------------- the clock of the Reach's past (the persona loop, round 2, B-13) ----------------

    /// <summary>The counter the lore reports count themselves in; the world flags of a report of the past being due, and of the Clause's.</summary>
    public const string SeenKey = "lore_seen", DueFlag = "lore_due", ClauseDueFlag = "lore_due_clause", LastKey = "lore_last", SeenAtKey = "lore_clock_seen";
    /// <summary>How much likelier a report of the past is drawn while one is due (Director), and how much less while none is.</summary>
    public const double DueBias = 40, NotDueFactor = 0.25, ClauseBias = 3;

    /// <summary>The years between one report of the past and the next: five to seven, by the game's own salt and how many have come.</summary>
    public static int Gap(World w, int seen) => (seen == 0 ? 3 : 5) + (int)((uint)(MomentWords.Salt(w) + seen * 7919) % 3u);

    /// <summary>As the year's reports are drawn (TurnController.BeginTurn): a life meets the Reach's past one report every five to seven years,
    /// in every start, the Clause of the Answer among them ("in twenty years no report used the seven ships, the old kings, the Ledger, the
    /// ruins or the Clause"). The clock is due until a report of the past is read. No dice.</summary>
    public static void Tick(World w)
    {
        int seen = w.Counter(SeenKey);
        if (seen != w.Counter(SeenAtKey) || !w.WorldCounters.ContainsKey(LastKey))
        {
            w.WorldCounters[LastKey] = w.WorldCounters.ContainsKey(LastKey) || seen > 0 ? Math.Max(0, w.Turn - 1) : 0;   // read in the year that ended
            w.WorldCounters[SeenAtKey] = seen;
        }
        w.WorldFlags.Remove(DueFlag); w.WorldFlags.Remove(ClauseDueFlag);
        if (w.Turn - w.Counter(LastKey) < Gap(w, seen)) return;
        w.WorldFlags.Add(DueFlag);
        bool clauseMet = ReadIn["clause_of_the_answer"].Any(id => w.WorldFlags.Contains(EventFlags.Fired(id)));
        if (seen >= 1 && !clauseMet) w.WorldFlags.Add(ClauseDueFlag);
    }

    /// <summary>A report of the past's weight in the draw (Director.WeightOf): lifted while the clock is due, the Clause's the more while it
    /// is owed, and lowered while it is not, so the reports come with the clock and not in a cluster.</summary>
    public static double Bias(EventDef def, World w)
    {
        if (Array.IndexOf(Reports, def.Id) < 0) return 1;
        if (!w.WorldFlags.Contains(DueFlag)) return NotDueFactor;
        return w.WorldFlags.Contains(ClauseDueFlag) && ReadIn["clause_of_the_answer"].Contains(def.Id) ? DueBias * ClauseBias : DueBias;
    }

    /// <summary>When a standing law was last read in the courts of this life, in the world's words (B-13: "a designer's note in the law's
    /// text"): "The courts last read it in year 12, in the matter of the Unsigned Ledger", or "Not read in your lifetime".</summary>
    public static string LastRead(World w, ContentDatabase content, StandingLaw law)
    {
        if (!ReadIn.TryGetValue(law.Id, out var ids)) return "";
        int year = 0; string title = "";
        foreach (var (key, seen) in w.Cards)
        {
            int bar = key.IndexOf('|'); if (bar <= 0 || seen.Times <= 0 || Array.IndexOf(ids, key[..bar]) < 0 || seen.Turn < year) continue;
            year = seen.Turn; title = content.Text(key[..bar])?.Title ?? "";
        }
        if (title.Length == 0) return "Not read in your lifetime.";
        string matter = title.StartsWith("The ", StringComparison.Ordinal) ? "the " + title[4..] : title;
        return $"The courts last read it in year {Math.Max(1, year)}, in the matter of {matter}.";
    }

    /// <summary>The written starts that have a past of their own.</summary>
    public static readonly string[] Written =
        { "the_fallen_house", "the_old_lion", "the_circling_heir", "the_new_man", "the_middle_watch", "the_risen_officer", "the_academy", "the_imperial_court", "the_institute", "the_borrowed_name", "the_long_command", "the_loving_cup", "nine_days_at_the_gallows" };
}
