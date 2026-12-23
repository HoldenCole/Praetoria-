using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The evenings of a courtship and of a marriage (docs/MARRIAGE.md, "Evenings"; the price trend, 2026-12-23: "courtship and marriage as
/// written scenes", "people answer back, and quote it later"). Time spent together (<see cref="CourtshipSystem.ActTime"/>, or tending your own
/// marriage) opens a scene with the person, in words for their temper, as a question the game waits on for the rest of the year; they answer
/// what you say, the chronicle keeps it, and another evening they bring it up again. Every third year a husband or wife comes to you unasked.
/// What was said is kept in world flags ("evening:person:scene:reply"), so a save and an undo carry it. No dice.
/// </summary>
public static partial class Evenings
{
    public const int Courting = 0, Married = 1, Warm = 0, Sharp = 1, Quiet = 2;
    /// <summary>What a reply is worth to them, and what it does to the favour or the warmth, and to what they think of you.</summary>
    public const int FavourEach = 3, RegardEach = 2, Grown = 18, UnaskedEvery = 3;
    public sealed record Reply(string Says, int Worth, string Back, string Later);
    public sealed record Scene(string Id, int When, int Temper, string Title, string Art, string Body, Reply A, Reply B, Reply C)
    { public Reply[] Replies { get; } = { A, B, C }; }

    private const string Flag = "evening:", TurnKey = "evening_turn:";
    public static IReadOnlyList<Scene> Scenes => All;

    private static readonly string[] WarmOnes = { "Kind", "Generous", "Loyal", "Forgiving", "Gregarious", "Humble", "Just", "Honest", "Honorable" };
    private static readonly string[] SharpOnes = { "Ambitious", "Proud", "Arrogant", "Cruel", "Ruthless", "Schemer", "Deceitful", "Vengeful", "Greedy", "Wrathful", "Impulsive", "Paranoid", "Duelist" };
    /// <summary>Which of the three tempers a person's nature is nearest; the quiet one where neither of the others has the most of it.</summary>
    public static int TemperOf(Character c)
    {
        int warm = c.NatureTraits.Count(WarmOnes.Contains), sharp = c.NatureTraits.Count(SharpOnes.Contains);
        return warm == 0 && sharp == 0 ? c.NatureTraits.Count > 0 ? Quiet : (int)(Hash(c.Id) % 3) : warm >= sharp ? Warm : Sharp;
    }

    /// <summary>The evening that waits on the head this year: who with, and which scene; null when none does.</summary>
    public static (Character With, Scene Scene, Courtship? Suit, Marriage? Match)? Waiting(World w)
    {
        if (w.Protagonist is not { Alive: true } me || me.Age < Grown) return null;
        foreach (var c in w.Courtships.Where(c => !c.Incoming && c.SuitorId == me.Id && c.ActedTurn == w.Turn && c.Acts.LastOrDefault()?.StartsWith(CourtshipSystem.ActTime + ":", StringComparison.Ordinal) == true))
            if (With(w, c.TargetId) is { } t && Next(w, t, Courting) is { } s) return (t, s, c, null);
        if (w.MarriageOf(me.Id) is { } m && With(w, m.Other(me.Id)) is { } sp && Next(w, sp, Married) is { } own)
        {
            int years = w.Turn - m.Since;
            if (m.TendedTurn == w.Turn || (!m.Estranged && m.Since > 0 && years > 0 && years % UnaskedEvery == 0)) return (sp, own, null, m);
        }
        return null;
    }

    private static Character? With(World w, string id) => w.Char(id) is { Alive: true } c && c.Age >= Grown && w.Counter(TurnKey + id) != w.Turn ? c : null;
    /// <summary>The next scene of the kind not yet had with them; nobody has the same evening twice. The order is their own.</summary>
    private static Scene? Next(World w, Character c, int when)
    {
        int temper = TemperOf(c); string had = Flag + c.Id + ":";
        return All.Where(s => s.When == when && s.Temper == temper && !w.WorldFlags.Any(f => f.StartsWith(had + s.Id + ":", StringComparison.Ordinal))).OrderBy(s => Hash(c.Id + s.Id)).FirstOrDefault();
    }

    /// <summary>Something said on an earlier evening, brought up again: each is quoted once, the latest first; "" when there is none.</summary>
    private static string Recalled(World w, Character c)
    {
        string had = Flag + c.Id + ":"; var last = w.WorldFlags.Where(f => f.StartsWith(had, StringComparison.Ordinal)).Select(f => f.Split(':')).Where(p => p.Length == 5)
            .OrderByDescending(p => int.TryParse(p[4], out int t) ? t : 0).FirstOrDefault();
        return last != null && All.FirstOrDefault(s => s.Id == last[2]) is { } s && int.TryParse(last[3], out int n) && n is >= 0 and < 3 ? Fill(s.Replies[n].Later, c) : "";
    }

    public static string Title(Scene s, Character c) => Fill(s.Title, c);
    public static string Body(World w, Scene s, Character c) => Recalled(w, c) is { Length: > 0 } r ? r + "\n" + Fill(s.Body, c) : Fill(s.Body, c);
    public static string Says(Reply r, Character c) => Fill(r.Says, c);

    /// <summary>Give the reply: they answer it, the favour or the warmth moves by what it was worth to them, and it is kept.</summary>
    public static void Answer(World w, int reply)
    {
        if (Waiting(w) is not { } e || w.Protagonist is not { } me) return;
        var r = e.Scene.Replies[reply]; int by = r.Worth * FavourEach;
        if (e.Suit != null) e.Suit.Favour = Math.Clamp(e.Suit.Favour + by, 0, 100);
        if (e.Match != null) e.Match.Warmth = Math.Clamp(e.Match.Warmth + by, 0, 100);
        if (r.Worth != 0) RegardBook.Move(w, e.With.Id, me.Id, r.Worth * RegardEach, e.Suit != null ? RegardBook.Courtship : RegardBook.Marriage, me.Id, $"An evening with you in year {w.Turn}: {Title(e.Scene, e.With)}.");
        w.WorldFlags.Add($"{Flag}{e.With.Id}:{e.Scene.Id}:{reply}:{w.Turn}"); w.WorldCounters[TurnKey + e.With.Id] = w.Turn;
        w.Log(Fill(r.Back, e.With));
    }

    private static string Fill(string s, Character c) => s.Replace("{T}", c.Name).Replace("{F}", c.Name.Split(' ')[0]).Replace("{himself}", c.Sex == "female" ? "herself" : "himself")
        .Replace("{hers}", c.Sex == "female" ? "hers" : "his").Replace("{he}", Pronoun.He(c)).Replace("{him}", Pronoun.Him(c)).Replace("{his}", Pronoun.His(c)).Replace("{He}", Pronoun.HeCap(c)).Replace("{His}", Pronoun.HisCap(c));
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) { h ^= ch; h *= 16777619; } return h; }
}
