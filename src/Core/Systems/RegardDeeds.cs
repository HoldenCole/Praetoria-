using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a slight or a visit was, in a sentence (docs/LIFE.md, "Why they think it"; the persona playtest, round 1, I-04: "'Slights 5
/// times': I do not know what any of the five slights were"). Every slight, the player's or anyone's, is one deed drawn from a pool of
/// the small cruelties of the capital, and every visit is said as what it was; the sentence is kept under the note it moved (with its
/// year) on both sides, and a slight that touches the player's house is written into the chronicle, quietly. The person is "you" where
/// it is the player. Drawn by a hash of the two people, the year and how many deeds have been told, never by chance: a reloaded game says
/// the same. Visits made again soon are worth less (<see cref="VisitWorth"/>).
/// </summary>
public static class RegardDeeds
{
    /// <summary>The small cruelties a slight is made of, in the past tense, each with the words that went with it (the persona loop, round 3:
    /// "Lucan Corwin hated me for nineteen years ... and in all that time he did not say one line"): {By}/{by} the one who did it, {to} the one
    /// it was done to, {by's}/{to's} their possessives, and {he}/{him}/{his} the one who did it, in the speech's tag. The deed itself is the
    /// first sentence, up to the speech (<see cref="Deed"/>), which is what a reason quotes.</summary>
    public static readonly string[] Slights =
    {
        "{By} had {to's} name left off the list for the Landing Day dinner. “The table seats forty,” {he} told the steward, “and I counted.”",
        "{By} laughed aloud at {to's} speech in the chamber. “Forgive me,” {he} said afterwards. “I thought it was meant to be funny.”",
        "{By} kept {to} waiting an hour in an anteroom, and then did not come. “Was that today?” {he} asked a secretary the next morning.",
        "{By} let it be known that {to's} house had bought its seats. “Every one of them,” {he} said at dinner. “I have seen the receipts.”",
        "{By} seated {to} below the salt at a feast, before half the Senate. “There was nowhere else,” {he} said, beside an empty chair.",
        "{By} sent {to's} letter back unopened. “I know what it says,” {he} had written on the outside.",
        "{By} called {to} a clerk's child in the hearing of the Senate's ushers. “One can always tell,” {he} said. “It is the cuffs.”",
        "{By} turned away from {to} on the Senate's steps, before witnesses. “I thought I saw somebody,” {he} said to {his} secretary. “I was wrong.”",
        "{By} toasted everyone at the table but {to}. “To the houses that matter,” {he} said, and sat down.",
        "{By} spread a tale of {to's} debts all over the capital, true or not. “Lend them nothing,” {he} told a banker of the Concourse, “and tell your friends.”",
        "{By} repeated a cruel joke about {to's} family at the baths. “It is not mine,” {he} said. “I only tell it better.”",
        "{By} cut {to} dead at the games. “I don't believe we have met,” {he} said to the box at large.",
        "{By} asked after {to's} health in the Senate's hall, loudly, as one asks after an invalid. “You look tired,” {he} said. “Is the house too much for you?”",
        "{By} corrected {to's} figures in front of a committee. “Only a slip,” {he} said, “but you do make so many.”",
        "{By} came to {to's} birthday dinner in mourning grey. “I was told it was a funeral,” {he} said to the steward. “It felt like one.”",
        "{By} gave {to's} seat in the box at the regatta to a junior clerk. “The clerk asked first,” {he} said.",
        "{By} told the Senate's ushers to show {to} up to the visitors' gallery. “An honest mistake,” {he} said, and smiled at it.",
        "{By} had a hired chair sent to carry {to} home from a dinner. “You looked as if you might fall,” {he} said at the door, for the street to hear.",
        "{By} talked over {to} in the chamber, as one talks over a child. “Do sit down,” {he} said. “We will call you when we need you.”",
        "{By} sent {to} a book of manners, bound in good leather. “Chapter four,” {he} had written inside. “You will know why.”",
        "{By} left a dinner the moment {to} arrived at it. “I find I have another engagement,” {he} said, still holding a full glass.",
        "{By} told the Senate's clerks that {to} could not read a ledger. “Somebody does the sums for that house,” {he} said. “I wonder who.”",
        "{By} named a racing yacht after {to}, and saw to it that it lost. “It runs true to its name,” {he} said at the finish.",
        "{By} had {to's} portrait in the Senate's gallery moved to a corridor by the kitchens. “The light is better there,” {he} said.",
    };
    /// <summary>A slight is not drawn again between the same two people within this many years, nor twice against one person within
    /// <see cref="FreshYears"/>, while the pool allows (the persona loop, round 3: "his slights repeat word for word ... 'sent your letter back unopened' in X, XI, XII").</summary>
    public const int SlightRestYears = 10;
    private const string SaidKey = "slight_said:", AtKey = "slight_at:";

    /// <summary>The deed of a slight without the words that went with it: its first sentence, up to the speech, without its full stop
    /// ("Lucan Corwin cut you dead at the games"). A reason that quotes the deed quotes this.</summary>
    public static string Deed(string text)
    {
        int at = text.IndexOf(" \u201c", StringComparison.Ordinal); string d = at > 0 ? text[..at] : text;
        return d.TrimEnd().TrimEnd('.', ':', ';', ',');
    }

    /// <summary>The worth of a visit, by how many were paid to the same person in the years before: the first is worth
    /// <see cref="VisitWorths"/>[0], the next less, and so on; after <see cref="VisitSpan"/> years with no visit it is worth the whole again.</summary>
    public static readonly int[] VisitWorths = { 10, 6, 3, 1 };
    public const int VisitSpan = 5;
    /// <summary>One who thinks this ill of you or worse is not won by a visit: it is worth half (deep hatred wants a deed).</summary>
    public const int DeepHatredAt = -50;
    private const string VisitsKey = "visits_n:", VisitedKey = "visits_y:", ToldKey = "slights_told";

    private static string CountKey(string byId, string toId) => VisitsKey + byId + ">" + toId;
    private static string YearKey(string byId, string toId) => VisitedKey + byId + ">" + toId;

    /// <summary>How many visits <paramref name="byId"/> has paid <paramref name="toId"/> lately: nought after <see cref="VisitSpan"/>
    /// years with none.</summary>
    public static int RecentVisits(World w, string byId, string toId) =>
        w.WorldCounters.TryGetValue(YearKey(byId, toId), out int last) && w.Turn - last < VisitSpan ? w.Counter(CountKey(byId, toId)) : 0;

    /// <summary>What a visit from <paramref name="byId"/> to <paramref name="toId"/> is worth now, both ways: less for each paid lately,
    /// and half to one who thinks <see cref="DeepHatredAt"/> or worse of the visitor.</summary>
    public static int VisitWorth(World w, string byId, string toId)
    {
        int worth = VisitWorths[Math.Min(VisitWorths.Length - 1, RecentVisits(w, byId, toId))];
        if (Opinion.Of(w, toId, byId) <= DeepHatredAt) worth = Math.Max(1, worth / 2);
        return worth;
    }

    /// <summary>Why a visit is worth what it is, in a few words, for the button that pays it: "the second in five years", "and they hate you
    /// too much for a visit to do much", or "".</summary>
    public static string VisitWhy(World w, string byId, string toId)
    {
        int n = RecentVisits(w, byId, toId); var parts = new List<string>();
        if (n > 0) parts.Add($"the {Ordinal(n + 1)} visit within {Counted.Years(VisitSpan)}, and each is worth less ({string.Join(", ", VisitWorths.Select(v => "+" + v))})");
        if (Opinion.Of(w, toId, byId) <= DeepHatredAt) parts.Add($"and at {Counted.Figure(Opinion.Of(w, toId, byId))} a visit does half as much: a hatred this deep wants a deed, not a call");
        return string.Join("; ", parts);
    }

    /// <summary>A visit paid: counted, for the next one's worth.</summary>
    public static void Visited(World w, string byId, string toId)
    {
        int n = RecentVisits(w, byId, toId); w.WorldCounters[CountKey(byId, toId)] = n + 1; w.WorldCounters[YearKey(byId, toId)] = w.Turn;
    }

    /// <summary>The year's turn: the count of visits long past is let go.</summary>
    public static void Sweep(World w)
    {
        // and the slights long rested, or of a year gone, are let go
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(SaidKey, StringComparison.Ordinal) && w.Turn - w.WorldCounters[k] >= SlightRestYears
                     || k.StartsWith(AtKey, StringComparison.Ordinal) && w.Turn - w.WorldCounters[k] >= FreshYears).ToList())
            w.WorldCounters.Remove(key);
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(VisitedKey, StringComparison.Ordinal)).ToList())
        {
            if (w.Turn - w.WorldCounters[key] < VisitSpan) continue;
            w.WorldCounters.Remove(key); w.WorldCounters.Remove(VisitsKey + key[VisitedKey.Length..]);
        }
    }

    /// <summary>The slight <paramref name="by"/> deals <paramref name="to"/> this year, in a sentence: one of <see cref="Slights"/> that
    /// could be true of the two, drawn by a hash and never the same as the last between the two.</summary>
    public static string Slight(World w, Character by, Character to) => SlightTold(w, by, to).Deed;

    /// <summary>The slight, as it is kept (with "you" for the player) and as the chronicle writes it (in the third person). Only one that
    /// could be true of the two (<see cref="Fits"/>; the persona loop, round 3: "laughed aloud at your speech" every year with no speech made,
    /// "word of your debts" with a full treasury); of those, one the two have not had between them in <see cref="SlightRestYears"/> years,
    /// nor dealt anyone against the one slighted in the last <see cref="FreshYears"/> years (a client repeating word for word the joke a war
    /// was declared over), while the pool has one; a slight that touches the player's house is remembered for it.</summary>
    public static (string Deed, string Record) SlightTold(World w, Character by, Character to)
    {
        int told = w.Counter(ToldKey); w.WorldCounters[ToldKey] = told + 1;
        uint h = 2166136261; foreach (char ch in by.Id + ">" + to.Id + ":" + w.Turn + ":" + told) h = (h ^ ch) * 16777619;
        bool ours = Ours(w, by, to);
        var fresh = Enumerable.Range(0, Slights.Length).Where(i => Fits(w, i, by, to)).ToList();
        if (ours)
        {
            bool Rested(int i) => !w.WorldCounters.TryGetValue(SaidKey + by.Id + ">" + to.Id + ":" + i, out int y) || w.Turn - y >= SlightRestYears;
            bool NotLately(int i) => !(w.WorldCounters.TryGetValue(AtKey + to.Id + ":" + i, out int y) && w.Turn - y < FreshYears);
            var both = fresh.Where(i => Rested(i) && NotLately(i)).ToList(); var rested = fresh.Where(Rested).ToList();
            fresh = both.Count > 0 ? both : rested.Count > 0 ? rested : fresh;
        }
        int pick = fresh[(int)(h % (uint)fresh.Count)];
        if (ours) { w.WorldCounters[SaidKey + by.Id + ">" + to.Id + ":" + pick] = w.Turn; w.WorldCounters[AtKey + to.Id + ":" + pick] = w.Turn; }
        return (Fill(w, Slights[pick], by, to), Fill(w, Slights[pick], by, to, third: true));
    }
    /// <summary>The years a slight dealt to someone is not dealt to them again, by anybody, while another fits (round 3).</summary>
    public const int FreshYears = 3;
    /// <summary>The year a person last spoke in the Senate, plus one; 0 for never (Speeches.Give).</summary>
    public static string SpokeKey(string characterId) => "spoke_last:" + characterId;
    /// <summary>Whether a slight could be true of the two (round 3): one about a speech, or about being talked over in the chamber, only of one
    /// who has spoken there in the last two years; about debts only of a house that owes; about bought seats only of a house on the record
    /// for buying votes. The rest could be of anybody.</summary>
    public static bool Fits(World w, int slight, Character by, Character to)
    {
        string t = Slights[slight]; var house = w.House(to.HouseId);
        if (t.Contains("speech", StringComparison.Ordinal) || t.Contains("in the chamber", StringComparison.Ordinal))
            return w.Counter(SpokeKey(to.Id)) > 0 && w.Turn + 1 - w.Counter(SpokeKey(to.Id)) <= 2;
        if (t.Contains("debts", StringComparison.Ordinal)) return house != null && (house.Debt > 0 || house.Treasury.Credits < 0 || w.HouseLoans.Any(l => l.BorrowerId == house.Id && l.Owed > 0));
        if (t.Contains("bought its seats", StringComparison.Ordinal)) return w.OfficeRecord.Any(d => d.HouseId == to.HouseId && d.What == LadderSystem.BoughtElection);
        return true;
    }

    /// <summary>A visit in a sentence: "Vera Serval paid you a visit.", or amends made where the one visited thought ill of the visitor.</summary>
    public static string Visit(World w, Character by, Character to, bool amends) =>
        Fill(w, amends ? "{By} went to {to} to make amends." : "{By} paid {to} a visit.", by, to);

    /// <summary>A sentence of the pool with the two people in it: "you" for the player, or every name in the third person for the chronicle.</summary>
    public static string Fill(World w, string template, Character by, Character to, bool third = false)
    {
        bool byYou = !third && by.Id == w.ProtagonistId, toYou = !third && to.Id == w.ProtagonistId;
        return template.Replace("{By}", byYou ? "You" : by.Name).Replace("{by's}", byYou ? "your" : by.Name + "'s").Replace("{by}", byYou ? "you" : by.Name)
            .Replace("{to's}", toYou ? "your" : to.Name + "'s").Replace("{to}", toYou ? "you" : to.Name)
            .Replace("{he}", byYou ? "you" : Pronoun.He(by)).Replace("{him}", byYou ? "you" : Pronoun.Him(by)).Replace("{his}", byYou ? "your" : Pronoun.His(by));
    }

    /// <summary>A deed as the chronicle writes it, in the third person: "you" and "your" are the player, by name ("Lucan Corwin cut Marcus
    /// Vega dead at the games"; persona playtest, round 3: the record said "cut you dead"). A deed is a sentence in the past tense with the
    /// player in it at most once as "you", so the name stands in its place with no verb to mend.</summary>
    public static string Named(World w, string deed)
    {
        if (w.Protagonist is not { } p) return deed;
        return System.Text.RegularExpressions.Regex.Replace(deed, @"\b(You|you|Your|your|Yourself|yourself)\b", m => m.Value switch
        {
            "You" or "you" => p.Name,
            "Yourself" or "yourself" => Pronoun.Himself(p),
            _ => p.Name + "'s",
        });
    }

    /// <summary>Whether a deed between the two touches the player's house, and so goes into the chronicle.</summary>
    public static bool Ours(World w, Character a, Character b) => w.Protagonist?.HouseId is { } mine && (a.HouseId == mine || b.HouseId == mine);

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", _ => $"{n}th" };
}
