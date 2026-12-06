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
    /// <summary>The small cruelties a slight is made of, in the past tense: {By}/{by} the one who did it, {to} the one it was done to, and
    /// {by's}/{to's} their possessives.</summary>
    public static readonly string[] Slights =
    {
        "{By} had {to's} name left off the list for the consul's dinner.",
        "{By} laughed aloud at {to's} speech in the chamber.",
        "{By} kept {to} waiting an hour in an anteroom, and then did not come.",
        "{By} let it be known that {to's} house had bought its seats.",
        "{By} seated {to} below the salt at a feast, before half the Senate.",
        "{By} sent {to's} letter back unopened.",
        "{By} called {to} a clerk's child in the hearing of the Senate's ushers.",
        "{By} turned away from {to} on the Senate's steps, before witnesses.",
        "{By} toasted everyone at the table but {to}.",
        "{By} gave out that {to} owes money all over the capital.",
        "{By} repeated a cruel joke about {to's} family at the baths.",
        "{By} cut {to} dead at the games.",
    };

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
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(VisitedKey, StringComparison.Ordinal)).ToList())
        {
            if (w.Turn - w.WorldCounters[key] < VisitSpan) continue;
            w.WorldCounters.Remove(key); w.WorldCounters.Remove(VisitsKey + key[VisitedKey.Length..]);
        }
    }

    /// <summary>The slight <paramref name="by"/> deals <paramref name="to"/> this year, in a sentence: one of <see cref="Slights"/>, drawn
    /// by a hash and never the same as the last between the two.</summary>
    public static string Slight(World w, Character by, Character to)
    {
        int told = w.Counter(ToldKey); w.WorldCounters[ToldKey] = told + 1;
        uint h = 2166136261; foreach (char ch in by.Id + ">" + to.Id + ":" + w.Turn + ":" + told) h = (h ^ ch) * 16777619;
        return Fill(w, Slights[h % (uint)Slights.Length], by, to);
    }

    /// <summary>A visit in a sentence: "Vera Serval paid you a visit.", or amends made where the one visited thought ill of the visitor.</summary>
    public static string Visit(World w, Character by, Character to, bool amends) =>
        Fill(w, amends ? "{By} went to {to} to make amends." : "{By} paid {to} a visit.", by, to);

    /// <summary>A sentence of the pool with the two people in it: "you" for the player.</summary>
    public static string Fill(World w, string template, Character by, Character to)
    {
        bool byYou = by.Id == w.ProtagonistId, toYou = to.Id == w.ProtagonistId;
        return template.Replace("{By}", byYou ? "You" : by.Name).Replace("{by's}", byYou ? "your" : by.Name + "'s").Replace("{by}", byYou ? "you" : by.Name)
            .Replace("{to's}", toYou ? "your" : to.Name + "'s").Replace("{to}", toYou ? "you" : to.Name);
    }

    /// <summary>Whether a deed between the two touches the player's house, and so goes into the chronicle.</summary>
    public static bool Ours(World w, Character a, Character b) => w.Protagonist?.HouseId is { } mine && (a.HouseId == mine || b.HouseId == mine);

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", _ => $"{n}th" };
}
