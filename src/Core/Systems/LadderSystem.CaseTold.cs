using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A suit before the player's own court as praetor, told (the owner's playtest of 2026-12-16, on the appeal's card, which read as
/// this one did: "The lines are weak, no context, no content, just a flat line. It's telling you what to do."). The card had said who brought
/// whom over what, the sum, and whom the law was with. It sets the room now: each side's case in its own words, the record, the sum, what
/// your clerk makes of the statute, and who has leaned on the court before it sits; the verdicts are spoken.</summary>
public static partial class LadderSystem
{
    /// <summary>The tellings of a suit before your court.</summary>
    public const int CaseTellings = 6;

    /// <summary>What each side says, by the kind of case: the plaintiff's claim and the defendant's answer, each without its full stop.</summary>
    private static (string claim, string answer) Pleas(World w, OfficeBusiness b) => b.Matter switch
    {
        // whose governor it was: the house that brings the appeal is the one the governor ruled against, or the governor's own, holding to it
        AppealMatter when GovernorHouse(w, w.House(b.HouseA), w.House(b.HouseB)) is { } gov && gov == PlaintiffOf(w, b) =>
            ("Our governor ruled on it, and they will not abide by the ruling", "Their governor ruled for their own house, and never heard us"),
        "boundary" => ("The stones were moved in the night, and everyone on the estate knows who moved them", "The stones were wrong for forty years, and now they are right"),
        "debt" => ("It was lent on a handshake, and it is owed to the last credit", "It was paid years ago, in kind, and they have forgotten it"),
        "inheritance" => ("The will is plain, and it names us", "The will was made by a dying man who did not know his own steward"),
        "salvage" => ("We found her drifting with her lights out and brought her in", "She was ours, she was not drifting, and they knew it"),
        Prize => ("Our guns took her, and a prize belongs to the guns that took it", "She struck to our flag before their guns were in range"),
        Charter => ("The charter names our house, and has for a hundred years", "The charter names a house that is gone, and we bought what it left"),
        Violence => ("They came onto our quay with iron bars, and two of ours did not get up", "They came onto ours first, and were sent back the way they came"),
        AppealMatter => ("Their governor ruled for their own house, and never heard us", "Our governor heard enough, and ruled on it"),
        _ => ("We paid, and were not given what we paid for", "What was given was what was agreed, and the rest is regret"),
    };

    /// <summary>Who speaks for a house: its head by name, or its advocate.</summary>
    private static string SpeakerFor(World w, House? h) => h != null && Economy.HeadOf(w, h) is { } head ? head.Name : (h?.Name ?? "a house") + "'s advocate";

    /// <summary>What the clerk makes of the statute: plain, arguable or doubtful, and for whom.</summary>
    private static string ClerkReads(World w, OfficeBusiness b)
    {
        string right = w.House(b.RightId)?.Name ?? "one side";
        return WeightOf(b) == Plain ? $"Your clerk has marked the statute: read plainly, it is with {right}."
            : WeightOf(b) == Arguable ? $"Your clerk has marked the statute: it is arguable, and leans to {right}."
            : $"Your clerk has marked the statute and then marked it again: it is doubtful, and if it leans at all it leans to {right}.";
    }

    /// <summary>Who has leaned on the court before it sits, in a sentence or two that end with a space: the house warmer to yours (the friend
    /// a favour would go to) and the house that has sent a gift (the richer), one house or two.</summary>
    private static string Leaned(World w, OfficeBusiness b)
    {
        var judge = w.Char(b.HolderId); var mine = judge != null ? w.House(judge.HouseId) : null; if (mine == null) return "";
        var friend = w.House(FriendOf(w, b, mine)); var richer = w.House(RicherOf(w, b)); if (friend == null || richer == null) return "";
        bool warm = Regard(w, friend, mine) > 0;
        string friendly = warm ? $"{friend.Name} has been warm to your house all season" : $"Of the two, {friend.Name} is the less cold to your house";
        return friend.Id == richer.Id
            ? $"{friendly}, and last night its steward called with a box and was told to wait in the hall. "
            : $"{friendly}. Last night a steward of {richer.Name} called with a box, and was told to wait in the hall. ";
    }

    /// <summary>What the two houses are to the praetor, where they are anything, in a sentence or two that end with a space.</summary>
    private static string CaseTies(World w, OfficeBusiness b)
    {
        if (w.Char(b.HolderId) is not { } judge) return "";
        var said = new List<string>();
        foreach (var id in new[] { b.HouseA, b.HouseB }) if (w.House(id) is { } h && Ties.HouseWords(w, judge, h) is { Length: > 0 } t) said.Add($"{h.Name} is {t}");
        return said.Count == 0 ? "" : string.Join(", and ", said) + (said.Count == 1 ? ", and the gallery knows it. " : ". The gallery knows both. ");
    }

    /// <summary>A suit before your court as it stands, 60 to 150 words: one of six tellings, with each side's case, the record, the sum, the
    /// clerk's reading of the statute, who has leaned on the court, and what the houses are to you. It does not say what to find.</summary>
    public static string CaseSays(World w, OfficeBusiness b)
    {
        if (b.HouseA.Length == 0) return "No case of weight has come before you this year.";
        string p = PlaintiffOf(w, b), d = OtherIn(b, p); var ph = w.House(p); var dh = w.House(d);
        string pn = ph?.Name ?? "a house", dn = dh?.Name ?? "another house", matter = MatterSays(b).Length > 0 ? MatterSays(b) : "a quarrel between the two houses";
        string record = b.Record.Length > 0 ? $"The record says {b.Record}. " : "", stake = StakeLine(b), law = ClerkReads(w, b), lean = Leaned(w, b), ties = CaseTies(w, b);
        string ps = SpeakerFor(w, ph), ds = SpeakerFor(w, dh); var (claim, answer) = Pleas(w, b);
        int telling = b.Telling >= 0 && b.Telling < CaseTellings ? b.Telling : (int)(Hash(b.Id + ":case_telling") % CaseTellings);
        string body = telling switch
        {
            0 => $"The usher calls it as the lamps are lit: {pn} against {dn}, over {matter}. {record}“{claim},” says {ps}. “{answer},” says {ds}, without standing. {stake} {law} {lean}{ties}The room settles to hear you.",
            1 => $"{ps} has brought the papers in a case under one arm, and lays them before you one at a time. The suit is {pn}'s, against {dn}, over {matter}. {record}“{claim}.” "
                 + $"Across the aisle {ds} waits to be asked, and then says only: “{answer}.” {stake} {law} {lean}{ties}",
            2 => $"It is the third day of the case, and the gallery has thinned to those with money on it: {pn} against {dn}, over {matter}. {record}{ps} has said “{claim}” a dozen ways, and {ds} “{answer}” a dozen more. "
                 + $"{stake} {law} {lean}{ties}You close the papers.",
            3 => $"The crier reads the suit into the record in a voice meant to carry: {pn} against {dn}, over {matter}. {record}{stake} “{claim},” {ps} says. “{answer},” {ds} answers, to the ceiling. {law} {lean}{ties}",
            4 => $"{pn} wanted this heard, and {dn} did not, and it shows: {dn}'s people sit close together and say little. The suit is over {matter}. {record}“{claim},” says {ps}, and “{answer},” says {ds}. {stake} {law} {lean}{ties}",
            _ => $"A small room, a cold morning, and two houses that will not look at one another: {pn} against {dn}, over {matter}. {record}{stake} {ps} puts it in one line: “{claim}.” {ds} puts it in another: “{answer}.” {law} {lean}{ties}",
        };
        return body.TrimEnd();
    }

    /// <summary>The finding on the suit's card, spoken and then named, in sixteen words at most; the short words where it would run longer.</summary>
    public static string CaseLabel(World w, OfficeBusiness b, string choice)
    {
        if (b.Kind != Case || b.HouseA.Length == 0) return BusinessLabel(w, b, choice);
        var judge = w.Char(b.HolderId); var mine = judge != null ? w.House(judge.HouseId) : null;
        string right = w.House(b.RightId)?.Name ?? "one side", wrong = w.House(WrongIn(b))?.Name ?? "the other", friend = w.House(FriendOf(w, b, mine))?.Name ?? "a friend", richer = w.House(RicherOf(w, b))?.Name ?? "the richer house";
        string said = choice switch
        {
            Law => $"“The statute is with {right}, and {wrong} pays.” Rule on the law.",
            Settle => $"“{Cap(HalfWord(StakeOf(b)))}, and both houses go home.” Bring them to terms.",
            Friend => FriendIsRight(w, b) ? $"“The law is with {friend}, and so is this court.” Rule on the law, as a favour." : $"“This court finds for {friend}.” Rule for a friend.",
            Gift => $"“This court finds for {richer}.” Take the gift.",
            _ => BusinessLabel(w, b, choice),
        };
        return said.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= LabelWords ? said : BusinessLabel(w, b, choice);
    }

    /// <summary>What it concerns, for the suit's card: what the head of each house thinks of you.</summary>
    public static string CaseFacts(World w, OfficeBusiness b, Character me)
    {
        if (b.Kind != Case || b.HouseA.Length == 0) return "";
        string p = PlaintiffOf(w, b); var parts = new List<string>();
        foreach (var (id, role) in new[] { (p, "who brings it"), (OtherIn(b, p), "who answers it") })
            if (w.House(id) is { } h && Economy.HeadOf(w, h) is { } head && head.Id != me.Id)
            {
                int d = Opinion.Of(w, head, me);
                parts.Add($"{head.Name} of {h.Name}, {role}, {Presentation.Regard.Thinks(d)} ({Presentation.Regard.Signed(d)})");
            }
        return parts.Count == 0 ? "" : Cap(string.Join("; ", parts)) + ".";
    }
}
