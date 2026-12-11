using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The game remembering who people are (the persona loop, round 3, the reader of science fiction, "What would make it a 10", 2: "A layer of
/// callbacks: when the game knows a relationship (wife, in-law, nemesis, Academy year-mate, friend), the card says it. 'Your wife's name is
/// read fifth.' 'House Corwin is before your bench. Lucan sits in the gallery.'"). Each is one sentence a generated card adds where a person
/// or a house it names has a true tie to the head (<see cref="Ties"/>): the count, the war declared, the vote on a house, a motion carried
/// against one, a face under a card. Quiet otherwise: "" where there is no tie worth saying, so a card about strangers reads as it did.
/// Read only; no dice: a choice among words is a hash of what it is about, so a reloaded game says the same.
/// </summary>
public static class Callbacks
{
    /// <summary>The words under a face on a card, with the tie first where there is one: "your wife's brother · head of House Lucent".</summary>
    public static string Face(World w, Character head, Character? who, string says)
    {
        if (who == null || who.Id == head.Id) return says;
        string tie = Ties.Worth(w, head, who);
        return tie.Length > 0 ? tie + (says.Length > 0 ? " · " + says : "") : says;
    }

    // ---------------- the count ----------------

    /// <summary>One of the head's ties who stood in the same count, and how it went for them, in a sentence (round 3: "My wife stood for
    /// quaestor against me and lost by one vote, and the game, which knows she is my wife, says it as a name and a number"): the spouse
    /// first, then the nearest tie of record. "Your wife stood in the same count and came fifth, with 14: one vote short of the last seat."
    /// A spouse who lost by a little says so on the steps. "" where nobody tied to the head stood.</summary>
    public static string InTheCount(World w, Character head, CountRecord mine, IReadOnlyList<CountRecord> rivals)
    {
        var field = rivals.Append(mine).OrderByDescending(x => x.Votes).ThenBy(x => x.CharacterId, StringComparer.Ordinal).ToList();
        var tied = rivals.Where(r => r.CharacterId != head.Id).Select(r => (r, who: w.Char(r.CharacterId))).Where(x => x.who != null)
            .Select(x => (x.r, who: x.who!, tie: Ties.Of(w, head, x.who!))).Where(x => x.tie.Any && Ties.Worth(w, head, x.who).Length > 0)
            .OrderBy(x => x.tie.Kind).ThenByDescending(x => x.r.Votes).ThenBy(x => x.r.CharacterId, StringComparer.Ordinal).FirstOrDefault();
        if (tied.who == null) return "";
        var (r, who, tie) = tied; int place = field.IndexOf(r) + 1;
        var won = field.Where(x => x.Won).ToList(); int last = won.Count > 0 ? won.Min(x => x.Votes) : 0, gap = last - r.Votes;
        string tail = r.Won ? (mine.Won ? ", and was chosen with you" : ", and was chosen")
            : won.Count == 0 ? "" : gap <= 0 ? ", and was left out on the count" : gap == 1 ? ": one vote short of the last seat" : $": {Counted.Of(gap, "vote")} short of the last seat";
        string came = $"came {Ordinal(place)}, with {Counted.Figure(r.Votes)}{tail}";
        if (tie.Kind == Ties.Spouse)
        {
            string he = Pronoun.He(who), His = Pronoun.HisCap(who), His2 = Pronoun.His(who);
            string said = $"{Cap(tie.Words)} stood in the same count and {came}.";
            if (!r.Won && gap is > 0 and <= 3)
                said += (Hash(r.CharacterId + ":" + r.Turn + ":steps") % 3) switch
                {
                    0 => $" “Next time,” {he} says on the steps, and takes your arm before anyone can see {His2} face.",
                    1 => $" {His} hand is the first to find yours on the steps, which the gallery notices.",
                    _ => $" “I counted them twice,” {he} says at supper. “So did the tellers, unfortunately.”",
                };
            else if (r.Won && mine.Won) said += $" Two of the year's {mine.Rung.ToLowerInvariant()}s will dine at one table.";
            return said;
        }
        return $"{who.Name}, {tie.Words}, stood in the same count and {came}.";
    }

    // ---------------- war ----------------

    /// <summary>A war declared by a house the head has a tie to, in a sentence (round 3): the spouse's family, kin by marriage, the Academy
    /// year, a friend, an oath, a mentor. "" for an enemy, whose grudge the card says already, and for a stranger.</summary>
    public static string War(World w, Character head, House foe, Character? foeHead)
    {
        string fam = Ties.FamilyOf(w, head, foe.Id);
        if (fam.Length > 0 && DynastySystem.Spouse(w, head) is { Alive: true } sp && fam.StartsWith("your " + Pronoun.Spouse(head) + "'s", StringComparison.Ordinal))
        {
            string first = sp.Name.Split(' ')[0], he = Pronoun.He(sp), his = Pronoun.His(sp);
            return (Hash(foe.Id + ":" + w.Turn + ":war-kin") % 3) switch
            {
                0 => $"{foe.Name} is {fam}. {first} reads the declaration twice, and goes up to {his} rooms without a word.",
                1 => $"{foe.Name} is {fam}. {first} has had a letter from home the same morning, and will not say what is in it.",
                _ => $"{foe.Name} is {fam}. “They will expect me to choose,” {first} says. “I chose when I married you.” Then {he} leaves the room.",
            };
        }
        if (foeHead == null) return fam.Length > 0 ? $"{foe.Name} is {fam}, and kin by marriage is no bar to a war." : "";
        var t = Ties.Of(w, head, foeHead); string name = foeHead.Name, firstName = name.Split(' ')[0], He = Pronoun.HeCap(foeHead), him = Pronoun.Him(foeHead), hePlain = Pronoun.He(foeHead);
        if (!t.Any || t.Hostile || t.Words == "no friend of yours") return fam.Length > 0 ? $"{foe.Name} is {fam}, and kin by marriage is no bar to a war." : "";
        return t.Kind switch
        {
            Ties.YearMate => $"{name} sat your year at {(w.Academy?.IsImperium == true ? "the Institute" : "the Academy")}, and has signed the declaration in the same hand {hePlain} wrote the papers in.",
            Ties.Friend => $"{name} has been {(t.Words == "your old friend" ? "your friend for years" : t.Words)}. The declaration does not mention it, and neither, you notice, does {firstName}.",
            Ties.Sworn => $"{name} is sworn to you. The oath, it seems, was not meant to reach this far.",
            Ties.Mentor => $"{name}, {t.Words}, taught you most of what you know. You are about to learn what {hePlain} kept back.",
            Ties.Household or Ties.Family => fam.Length > 0 ? $"{foe.Name} is {fam}, and kin by marriage is no bar to a war." : "",
            _ => $"{name} is {t.Words}. {He} has signed it all the same, and sealed it with the family's seal.",
        };
    }

    // ---------------- the Senate ----------------

    /// <summary>A vote on a house the head has a tie to, in a sentence (round 3: "a vote on a house" names what the house is to you): "House
    /// Lucent is your wife's family. You voted against it all the same." <paramref name="vote"/> is the head's house's vote: below nought
    /// against, above for, nought for none. "" where the house is nothing to the head.</summary>
    public static string Vote(World w, Character head, House target, int vote)
    {
        string words = Ties.HouseWords(w, head, target); if (words.Length == 0) return "";
        bool kin = Ties.FamilyOf(w, head, target.Id).Length > 0, hostile = words.EndsWith("enemy's house", StringComparison.Ordinal);
        string said = $"{target.Name} is {words}.";
        if (vote < 0) said += kin ? " You voted against it all the same, and the family will hear of it before the chamber empties."
            : hostile ? " Nobody in the chamber thought your vote a surprise." : " You voted against it all the same.";
        else if (vote > 0) said += kin ? " You voted for it, as the family will have expected." : hostile ? " You voted for it, and the chamber is still talking about that." : " You voted for it.";
        return said;
    }

    /// <summary>The house that spoke against the head's motion, and what it is to the head where it is anything: "House Lucent, your wife's
    /// family,". The name alone otherwise.</summary>
    public static string Against(World w, Character head, House against) => Ties.HouseNamed(w, head, against);

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", 8 => "eighth", 9 => "ninth", 10 => "tenth", 11 => "eleventh", 12 => "twelfth", _ => Counted.Nth(n) };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static uint Hash(string s) => FaceCast.Hash(s);
}
