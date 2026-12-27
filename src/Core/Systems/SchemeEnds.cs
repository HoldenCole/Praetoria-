using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// How a plot of the player's ends, as a scene (docs/EVENTS.md, "How a plot ends"; the price trend, 2026-12-23: "a pop-up result for every plot
/// the player orders"). <see cref="SchemeSystem"/> says what came of each as the year closes; the weightiest of them is told as the next year
/// opens, by a report that reads <see cref="Flag"/> and <see cref="Prefix"/> with the ending (content/events/scheme_ends.json). Each report comes
/// once in a game: when an ending has none left, the line in the year's news stands alone, as it always did. A knife has its own card
/// (YearMoments.Big.cs). RNG-free.
/// </summary>
public static class SchemeEnds
{
    /// <summary>The flags the reports read, the marks on whom the plot was set on and whom a secret is about, and the facts they quote.</summary>
    public const string Flag = "scheme_end", Prefix = "scheme_end:", TargetChar = "scheme_mark", DoerChar = "scheme_doer", LootFact = "scheme_loot", DeedFact = "scheme_deed";
    /// <summary>The endings that are not simply the kind of the plot, done: it came to nothing; it was traced; a friendship sought by craft was seen through.</summary>
    public const string Lost = "lost", Traced = "traced", FoundFriend = "found_friend";
    /// <summary>The weightiest first: a plot brought back to your door is told before one that went well.</summary>
    public static readonly string[] Order = { Traced, FoundFriend, SchemeSystem.Befriend, SchemeSystem.Secret, SchemeSystem.Steal, SchemeSystem.Spy, SchemeSystem.Discredit, Lost };

    /// <summary>A plot of the player's has ended in this way. A plot traced to you by a house you are at war with is told by the war, not over a dinner;
    /// and nobody whose house is at war with yours asks for a card from you (the fan's round).</summary>
    public static void Raise(World w, string end, Character target, Character? doer = null, string loot = "", string deed = "")
    {
        if (!target.Alive || end is Traced or FoundFriend && w.AtWar(target.HouseId, w.Protagonist?.HouseId ?? "")) return;
        var now = w.WorldFlags.FirstOrDefault(f => f.StartsWith(Prefix, StringComparison.Ordinal));
        if (now != null && Array.IndexOf(Order, now[Prefix.Length..]) <= Array.IndexOf(Order, end)) return;
        Lower(w); w.WorldFlags.Add(Flag); w.WorldFlags.Add(Prefix + end); target.Flags.Add(TargetChar); doer?.Flags.Add(DoerChar);
        if (loot.Length > 0) Said.Keep(w, LootFact, loot);
        if (deed.Length > 0) Said.Keep(w, DeedFact, deed);
    }

    /// <summary>Told, or nothing left to tell it: the marks go. The facts stay, for a report still open on the desk.</summary>
    public static void Lower(World w)
    {
        w.WorldFlags.RemoveWhere(f => f == Flag || f.StartsWith(Prefix, StringComparison.Ordinal));
        foreach (var c in w.Characters.Values) { c.Flags.Remove(TargetChar); c.Flags.Remove(DoerChar); }
    }
}
