using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>An appeal before a justice, told (the owner's playtest of 2026-12-16, on "An Appeal Before Your Bench": "The lines are weak, no
/// context, no content, just a flat line. It's telling you what to do."). The card had said who appealed against whom and then who was in
/// the right. It says now what the quarrel was, what was paid, why the praetor is thought to have ruled as they did, what each side argues,
/// and who is watching; the verdicts are spoken, as a hearing's are; and sending it back gives the praetor a real chance to turn the ruling.</summary>
public static partial class LadderSystem
{
    /// <summary>The tellings of an appeal, and the years before one is told again while another is left.</summary>
    public const int AppealTellings = 6, AppealRestYears = 8;
    private const string AppealToldKey = "appeal_told:";

    /// <summary>A telling for an appeal before the player: the one told longest ago (never told first), by a hash of the appeal among
    /// those; remembered.</summary>
    public static int DrawAppealTelling(World w, string id) => DrawTold(w, AppealToldKey, AppealTellings, id + ":appeal_telling");
    /// <summary>The same for a suit before the player's own court as praetor (LadderSystem.CaseTold.cs).</summary>
    public static int DrawCaseTelling(World w, string id) => DrawTold(w, "case_told:", CaseTellings, id + ":case_telling");
    private static int DrawTold(World w, string key, int count, string seed)
    {
        int Rest(int t) => w.WorldCounters.TryGetValue(key + t, out int y) ? w.Turn - y : int.MaxValue;
        var all = Enumerable.Range(0, count).ToList();
        var fresh = all.Where(t => Rest(t) >= AppealRestYears).ToList();
        if (fresh.Count == 0) { int most = all.Max(Rest); fresh = all.Where(t => Rest(t) == most).ToList(); }
        int telling = fresh[(int)(Hash(seed) % (uint)fresh.Count)];
        w.WorldCounters[key + telling] = w.Turn;
        return telling;
    }
    private static int AppealTellingOf(OfficeBusiness b) => b.Telling >= 0 && b.Telling < AppealTellings ? b.Telling : (int)(Hash(b.Id + ":appeal_telling") % AppealTellings);

    /// <summary>What was paid on the ruling, in a clause: "House Varga paid the 1,200 credits it was ordered to, every credit".</summary>
    private static string PaidClause(World w, OfficeBusiness b)
    {
        string an = w.House(b.HouseA)?.Name ?? "the house"; int stake = StakeOf(b), paid = PaidBack(b);
        return paid <= 0 ? $"{an} was ordered to pay {Money.Credits(stake)}, and has paid none of it"
            : paid >= stake ? $"{an} paid the {Money.Credits(stake)} it was ordered to, every credit"
            : $"{an} paid {Money.Credits(paid)} of the {Money.Credits(stake)} it was ordered to, all its treasury held";
    }

    /// <summary>Why the praetor is thought to have ruled as they did, in a sentence: put out of office since, paid, kin or friend to the house
    /// it went for (or enemy to the other), the better friend to the praetor's own house; or nobody has said.</summary>
    public static string AppealWhy(World w, OfficeBusiness b)
    {
        if (w.Char(b.SubjectId) is not { } pr) return "";
        string prn = pr.Name, he = Pronoun.He(pr), him = Pronoun.Him(pr), his = Pronoun.His(pr);
        var a = w.House(b.HouseA); var bh = w.House(b.HouseB); var ph = w.House(pr.HouseId);
        string an = a?.Name ?? "the house", bn = bh?.Name ?? "the other house";
        if (pr.Flags.Contains(ExposedChar)) return $"{prn} has since been put out of office for taking money, though not, so far as anyone has proved, for this.";
        if (b.Why == Gift) return $"Nobody has written down why {he} found as {he} did. The Concourse says {bn} paid for it, and says it loudly.";
        if (b.Why == Friend)
        {
            string won = Ties.HouseWords(w, pr, bh), lost = Ties.HouseWords(w, pr, a);
            if (won.Length > 0 && !won.Contains("enemy")) return $"{bn} is {Ties.Third(won, pr)}, and everybody in the room knows it.";
            if (lost.Contains("enemy")) return $"{an} is {Ties.Third(lost, pr)}, and everybody in the room knows it.";
            if (ph != null) return $"Of the two houses, {bn} is much the better friend to {ph.Name}, the praetor's own.";
        }
        return $"Why {he} found as {he} did, {prn} has not said, and nobody has asked {him} to {his} face.";
    }

    /// <summary>The appellant's case: the statute, as plainly as it reads.</summary>
    private static string AppealLaw(World w, OfficeBusiness b)
    {
        string an = w.House(b.HouseA)?.Name ?? "The house";
        return WeightOf(b) == Plain ? $"{an}'s case is the statute itself, copied out fair, and read plainly it is with them."
            : $"{an}'s case is the statute. It can be argued, but it leans to them, and most of the bench would read it so.";
    }

    /// <summary>The other side's case, in one of three: the praetor heard witnesses, knew the parties, or the money is spent.</summary>
    private static string AppealCounter(World w, OfficeBusiness b)
    {
        string bn = w.House(b.HouseB)?.Name ?? "The other house";
        int n = PaidBack(b) > 0 ? 3 : 2;
        return (Hash(b.Id + ":counter") % (uint)n) switch
        {
            0 => $"{bn} argues only that the praetor heard witnesses this court has not, and that a bench which second-guesses its praetors will soon have none.",
            1 => $"{bn} answers that the praetor knew the parties and the place, and four lines of statute do not.",
            _ => $"{bn} says only that the ruling was given, paid and spent, and that opening it again helps nobody but the advocates.",
        };
    }

    /// <summary>What the houses in it are to the justice, where they are anything, in a sentence or two that end with a space.</summary>
    private static string AppealTies(World w, OfficeBusiness b)
    {
        if (w.Char(b.HolderId) is not { } justice) return "";
        var said = new List<string>();
        foreach (var id in new[] { b.HouseA, b.HouseB, w.Char(b.SubjectId)?.HouseId ?? "" }.Distinct())
            if (w.House(id) is { } h && Ties.HouseWords(w, justice, h) is { Length: > 0 } t) said.Add($"{h.Name} is {t}");
        return said.Count == 0 ? "" : string.Join(", and ", said) + (said.Count == 1 ? ", and the room knows it. " : ". The room knows both. ");
    }

    /// <summary>The appeal as it stands before the justice, 60 to 140 words: one of six tellings, with the quarrel, what was paid, why the
    /// praetor is thought to have ruled so, each side's case, and what the houses in it are to you. It does not say what to find.</summary>
    public static string AppealSays(World w, OfficeBusiness b)
    {
        var a = w.House(b.HouseA); var bh = w.House(b.HouseB); var pr = w.Char(b.SubjectId); var ph = pr != null ? w.House(pr.HouseId) : null;
        string an = a?.Name ?? "a house", bn = bh?.Name ?? "another house", prn = pr?.Name ?? "the praetor", matter = MatterOf(b);
        string paid = PaidClause(w, b), why = AppealWhy(w, b), law = AppealLaw(w, b), counter = AppealCounter(w, b), ties = AppealTies(w, b);
        string his = pr != null ? Pronoun.His(pr) : "their";
        var head = a != null ? Economy.HeadOf(w, a) : null;
        string body = AppealTellingOf(b) switch
        {
            0 => $"The papers come up from the praetors' court tied in red tape: {an} against {bn}, over {matter}. {prn} found for {bn}, and {paid}. {why} {law} {counter} "
                 + "The tape lies cut on your desk, and the clerk waits to know what to write.",
            1 => (head != null
                    ? $"{head.Name} has come to argue the appeal in person, which heads of houses seldom do. “{prn} heard our suit over {matter},” {Pronoun.He(head)} says, “and found for {bn}.” "
                    : $"{an} has sent its advocate to argue the appeal. “{prn} heard our suit over {matter},” the advocate says, “and found for {bn}.” ")
                 + $"{Cap(paid)}. {why} {law} {counter} The court waits on you.",
            2 => $"{Cap(prn)} has come to hear {his} own ruling argued over, and sits at the end of the front bench with {his} arms folded. It was for {bn}, over {matter}, and {paid}. "
                 + $"{why} {law} {counter} Whatever you find, {prn} will remember who found it.",
            3 => $"{bn}'s advocate has the air of someone who has won once before {prn} and expects to again. “The praetor heard it, Justice. The praetor ruled.” The ruling was over {matter}, and {paid}. "
                 + $"{law} {why} The clerk turns the roll to a clean page.",
            4 => $"Three letters came up with the appeal, and the clerk has laid them out in a row: one from {an}, asking for justice; one from {bn}, asking you to remember who your friends are; "
                 + $"and one from {ph?.Name ?? "the praetor's house"}, asking nothing at all, which is the one people will talk about. {Cap(prn)} heard the case over {matter} and found for {bn}; {paid}. {why} {law}",
            _ => $"The justices' court is small, and today it is full: {an} down one side, {bn} down the other, and a gangway between them that nobody crosses. "
                 + $"{Cap(prn)}'s ruling, over {matter}, is read into the record: {paid}. {why} {law} {counter}",
        };
        return (body.TrimEnd() + " " + ties).TrimEnd();
    }

    /// <summary>The verdict on the appeal's card, 4 to 16 words, spoken and then named, as a hearing's are (<see cref="HearingLabel"/>).</summary>
    public static string AppealLabel(World w, OfficeBusiness b, string choice)
    {
        string an = w.House(b.HouseA)?.Name ?? "the house", bn = w.House(b.HouseB)?.Name ?? "the other house";
        var pr = w.Char(b.SubjectId); bool two = Hash(b.Id + ":label") % 2 == 0;
        string said = choice switch
        {
            Overturn => WeightOf(b) != Plain ? $"“The better reading is {an}'s. The ruling is struck.” Overturn it."
                : two && PaidBack(b) > 0 ? $"“The ruling is struck, and {bn} pays back what it took.” Overturn it."
                : $"“Read plainly, the law was with {an}. Struck.” Overturn the ruling.",
            SendBack => RemandChance(w, b) <= 0 || pr == null ? "“Let the praetors' court look at it again.” Send it back."
                : two ? $"“Let {pr.Name} look at it again, with this court watching.” Send it back."
                : $"“This court cannot say what the praetor heard. Let {Pronoun.Him(pr)} say it again.” Send it back.",
            Uphold => two ? "“The praetor heard the witnesses. This court did not.” Uphold the ruling."
                : PaidBack(b) > 0 ? "“It was heard, it was ruled, and it was paid. It stands.” Uphold the ruling."
                : "“It was heard and it was ruled. It stands.” Uphold the ruling.",
            _ => DutyLabel(choice),
        };
        return said.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= LabelWords ? said : DutyLabel(choice);
    }

    /// <summary>What it concerns, for the appeal's card: what the head of each house in it, and the praetor, think of you.</summary>
    public static string AppealFacts(World w, OfficeBusiness b, Character me)
    {
        var parts = new List<string>();
        foreach (var (id, role) in new[] { (b.HouseA, "who appeals"), (b.HouseB, "who won") })
            if (w.House(id) is { } h && Economy.HeadOf(w, h) is { } head && head.Id != me.Id)
                parts.Add($"{head.Name} of {h.Name}, {role}, {Thinks(Opinion.Of(w, head, me))}");
        if (w.Char(b.SubjectId) is { Alive: true } pr && pr.Id != me.Id)
            parts.Add($"{pr.Name} of {w.House(pr.HouseId)?.Name ?? "no house"}, the praetor, {Thinks(Opinion.Of(w, pr, me))}");
        return parts.Count == 0 ? "" : Cap(string.Join("; ", parts)) + ".";
        static string Thinks(int d) => $"{Presentation.Regard.Thinks(d)} ({Presentation.Regard.Signed(d)})";
    }

    /// <summary>In a hundred, the chance that a praetor sent the ruling back turns it: none for a praetor dead or put out of office; less
    /// for one who was paid for it; more for an honest one, and more where the law reads plainly.</summary>
    public static int RemandChance(World w, OfficeBusiness b)
    {
        if (w.Char(b.SubjectId) is not { Alive: true } pr || pr.Flags.Contains(ExposedChar)) return 0;
        int pct = b.Why == Gift ? 15 : 35;
        if (pr.NatureTraits.Contains("Honorable") || pr.NatureTraits.Contains("Just")) pct += 25;
        if (WeightOf(b) == Plain) pct += 10;
        return Math.Clamp(pct, 0, 90);
    }
    /// <summary>Whether the praetor turns the ruling sent back: by a hash of the appeal against <see cref="RemandChance"/>.</summary>
    public static bool Remanded(World w, OfficeBusiness b) => Hash(b.Id + ":remand") % 100 < (uint)RemandChance(w, b);
}
