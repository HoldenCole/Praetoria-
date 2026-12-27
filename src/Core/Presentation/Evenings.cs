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
    public const int Courting = 0, Married = 1, Sibling = 2, Child = 3, Parent = 4, Friend = 5, Rival = 6, Across = 7, Warm = 0, Sharp = 1, Quiet = 2, Any = -1;
    /// <summary>What a true friend thinks of you at the least, and what a rival does at the most; and how many years may pass without an evening
    /// with your own before one of them comes to you.</summary>
    public const int FriendAt = 30, RivalAt = -20, OwnUnaskedAfter = 2, OwnRegardEach = 3, WarWeighs = 25;
    /// <summary>What a reply is worth to them, and what it does to the favour or the warmth, and to what they think of you.</summary>
    public const int FavourEach = 3, RegardEach = 2, Grown = 18, UnaskedEvery = 3;
    public sealed record Reply(string Says, int Worth, string Back, string Later);
    public sealed record Scene(string Id, int When, int Temper, string Title, string Art, string Body, Reply A, Reply B, Reply C)
    { public Reply[] Replies { get; } = { A, B, C }; }

    private const string Flag = "evening:", TurnKey = "evening_turn:";
    public static IReadOnlyList<Scene> Scenes => All;
    /// <summary>The evenings with somebody neither courted nor married (Evenings.Own.cs).</summary>
    public static IReadOnlyList<Scene> OwnScenes => Own;
    private const string AskedKey = "evening_asked", WithKey = "evening_with:", SeasonKey = "evening_season";
    /// <summary>A season kept at home, as a husband or wife asked: an evening of it is a scene this year.</summary>
    public static void Season(World w) => w.WorldCounters[SeasonKey] = w.Turn;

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
            if (m.TendedTurn == w.Turn || w.Counter(SeasonKey) == w.Turn && w.Turn > 0 || (!m.Estranged && m.Since > 0 && years > 0 && years % UnaskedEvery == 0)) return (sp, own, null, m);
        }
        // one of your own, a friend or a rival: asked for, or come unasked when no evening of the kind has been for a while
        if (w.InAcademy) return null;
        if (w.Characters.Values.Where(c => c.Alive && w.Counter(WithKey + c.Id) == w.Turn && w.Turn > 0).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() is { } asked && With(w, asked.Id) is { } a && NextOwn(w, me, a) is { } one) return (a, one, null, null);
        return w.Counter(AskedKey) != w.Turn && Unasked(w, me) is { } u ? (u, NextOwn(w, me, u)!, null, null) : null;
    }

    /// <summary>What somebody is to the head, for an evening: their brother or sister, grown child, parent, friend or rival; −1 when none.</summary>
    public static int KindOf(World w, Character me, Character c)
    {
        if (c.Id == me.Id || !c.Alive || c.Age < Grown || Nation.IsHouse(c.HouseId) || World.Outsider(c.HouseId)) return Any;
        if (w.MarriageOf(me.Id)?.Has(c.Id) == true || w.Courtships.Any(s => s.SuitorId == me.Id && s.TargetId == c.Id)) return Any;   // those have evenings of their own
        if (c.MotherId == me.Id || c.FatherId == me.Id) return Child;
        if (me.MotherId == c.Id || me.FatherId == c.Id) return Parent;
        if (Same(me.MotherId, c.MotherId) || Same(me.FatherId, c.FatherId)) return Sibling;
        if (me.Age < Grown) return Any;
        // nobody walks home across the bridges with the one whose army is outside the gate (the Nine Days playthrough, 2026-12-24)
        // (a friend from before the war is another matter: they have evenings of their own, and are not silent when their ships go down)
        if (c.HouseId == me.HouseId && c.JoinedTurn == w.Turn && w.Turn > 0) return Any;   // nobody darns a sock in your room the year they came (the fan's round)
        int thinks = Opinion.Of(w, c.Id, me.Id);
        if (c.HouseId != me.HouseId && w.AtWar(me.HouseId, c.HouseId)) return !CampaignSystem.StoryWar(w, me.HouseId, c.HouseId) && !FleetSystem.Captive(c) && (w.Relationship(c.Id, me.Id)?.Bond == BondType.Sworn || thinks >= FriendAt - WarWeighs) ? Across : Any;
        return thinks >= FriendAt || w.Relationship(c.Id, me.Id)?.Bond == BondType.Sworn ? Friend : thinks <= RivalAt && c.HouseId != me.HouseId ? Rival : Any;
        static bool Same(string? a, string? b) => !string.IsNullOrEmpty(a) && a == b;
    }

    /// <summary>The next scene of the kind; nobody hears the same one twice, whoever it was with.</summary>
    private static Scene? NextOwn(World w, Character me, Character c) => KindOf(w, me, c) is var kind && kind < 0 ? null
        : Own.Where(s => s.When == kind && (s.Id != "the_rival_friend" || !w.IsImperium && c.HouseId != me.HouseId) && !w.WorldFlags.Any(f => f.StartsWith(Flag, StringComparison.Ordinal) && f.Contains(":" + s.Id + ":", StringComparison.Ordinal)))
            .Where(s => s.Id != "the_names" || TheirDead(w, me.HouseId, c.HouseId))   // the list of the lost, when there is one
            .Where(s => s.Id != "same_story" || c.HouseId != me.HouseId)   // "how you two met" is not asked of one of the house
            .OrderBy(s => Hash(c.Id + s.Id)).FirstOrDefault();

    /// <summary>Whether a house has lost ships in the war it is fighting with another.</summary>
    private static bool TheirDead(World w, string ours, string theirs) => w.Wars.Where(x => x.Ended == 0 && x.Between(ours, theirs)).SelectMany(x => x.Years.Select(y => x.HouseA == theirs ? y.LostA : y.LostB)).Sum() > 0;

    /// <summary>Who comes to the head unasked this year: one of their own or a friend, the least lately seen, when there has been no such evening
    /// for <see cref="OwnUnaskedAfter"/> years.</summary>
    private static Character? Unasked(World w, Character me)
    {
        if (w.Turn < 3 || w.Turn - Math.Max(1, w.Counter(AskedKey)) < OwnUnaskedAfter) return null;
        return w.Characters.Values.Where(c => c.Alive && KindOf(w, me, c) is Sibling or Child or Parent or Friend or Across && NextOwn(w, me, c) != null && With(w, c.Id) != null)
            .OrderBy(c => KindOf(w, me, c) == Across ? 0 : 1).ThenBy(c => w.Counter(TurnKey + c.Id)).ThenBy(c => Hash(c.Id + w.Turn)).FirstOrDefault();
    }

    /// <summary>Why the head cannot spend an evening with somebody this year, or null when they can; "" when there is nothing to offer.</summary>
    public static string? AskRefusal(World w, Character c)
    {
        if (w.Protagonist is not { Alive: true } me || w.InAcademy || me.Age < Grown || KindOf(w, me, c) < 0) return "";
        if (w.Counter(AskedKey) == w.Turn) return "one evening of the kind a year; this year's is spent";
        if (Waiting(w) is { Match: null, Suit: null } e) return $"{e.With.Name.Split(' ')[0]} is already waiting to see you";
        return NextOwn(w, me, c) == null ? "you have said what there is to say, for now" : null;
    }
    public static void Ask(World w, Character c) => w.WorldCounters[WithKey + c.Id] = w.Turn;

    private static Character? With(World w, string id) => w.Char(id) is { Alive: true } c && c.Age >= Grown && !FleetSystem.Captive(c) && w.Counter(TurnKey + id) != w.Turn ? c : null;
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
        return last != null && All.Concat(Own).FirstOrDefault(s => s.Id == last[2]) is { } s && int.TryParse(last[3], out int n) && n is >= 0 and < 3 ? Fill(s.Replies[n].Later, c) : "";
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
        bool own = e.Suit == null && e.Match == null; if (own) w.WorldCounters[AskedKey] = w.Turn;
        if (r.Worth != 0) RegardBook.Move(w, e.With.Id, me.Id, r.Worth * (own ? OwnRegardEach : RegardEach), own ? e.Scene.When is Friend or Across ? RegardBook.OldFriend : e.Scene.When is Rival ? RegardBook.Visit : RegardBook.Family : e.Suit != null ? RegardBook.Courtship : RegardBook.Marriage, me.Id, $"An evening with you in year {w.Turn}: {Title(e.Scene, e.With)}.");
        w.WorldFlags.Add($"{Flag}{e.With.Id}:{e.Scene.Id}:{reply}:{w.Turn}"); w.WorldCounters[TurnKey + e.With.Id] = w.Turn;
        w.Log(Told(r.Back, e.With, me));
    }

    /// <summary>A line with the head's own name in it as well ({self}).</summary>
    public static string Told(string s, Character c, Character me) => Fill(s, c).Replace("{self}", me.Name.Split(' ')[0]);
    private static string Fill(string s, Character c) => s.Replace("{T}", c.Name).Replace("{F}", c.Name.Split(' ')[0]).Replace("{himself}", c.Sex == "female" ? "herself" : "himself")
        .Replace("{hers}", c.Sex == "female" ? "hers" : "his").Replace("{he}", Pronoun.He(c)).Replace("{him}", Pronoun.Him(c)).Replace("{his}", Pronoun.His(c)).Replace("{He}", Pronoun.HeCap(c)).Replace("{His}", Pronoun.HisCap(c));
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) { h ^= ch; h *= 16777619; } return h; }
}
