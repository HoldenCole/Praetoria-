using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What they say of you (docs/EVENTS.md; the price trend, 2026-12-24: "the only answer I want is locked: 'needs one who is Honourable', though in
/// year 1 I signed every order my father had not. The game does not notice who I have been"). An answer that shows a nature is kept with the head who
/// gave it. Two of a kind, and an answer kept for that nature opens to them; four, and a card tells them what they are called for it, and asks whether
/// it is true. An answer of the opposite kind takes one back. It is the head's own: an heir begins with nothing said of them. RNG-free.
/// </summary>
public static class Conduct
{
    /// <summary>The reports that say what the head is called, and the world flags that bring them: this and the way's name in small letters.</summary>
    public const string CalledPrefix = "called_", WearIt = "wear_it";
    private const int Kept = 60;

    public static int Count(Character c, string way) => c.Conduct.Count(a => a.Way == way);
    public static bool Has(Character c, string trait) => c.NatureTraits.Contains(trait) || c.AptitudeTraits.Contains(trait);
    /// <summary>Whether the head has acted a nature often enough that an answer kept for it is open to them.</summary>
    public static bool Opens(ContentDatabase? content, World w, Character c, string trait) =>
        content != null && c.Id == w.ProtagonistId && content.Conduct.Way(trait) != null && Count(c, trait) >= content.Conduct.Opens;

    /// <summary>An answer has been given: it is kept if it shows a nature, and what follows from it is done. True when a card is now due.</summary>
    public static bool Given(World w, ContentDatabase content, FiredEvent fired, string choiceId)
    {
        if (w.Protagonist is not { } me || fired.Def.Choice(choiceId) is not { } choice) return false;
        if (fired.Def.Id.StartsWith(CalledPrefix, StringComparison.Ordinal)) { Answered(w, content, me, fired.Def.Id, choiceId); return false; }
        var cat = content.Conduct; if (cat.Way(cat.WayOf(choice)) is not { } way) return false;
        me.Conduct.Add(new Acted { Turn = w.Turn, Way = way.Id, Event = fired.Def.Id });
        if (me.Conduct.Count > Kept) me.Conduct.RemoveAt(0);
        foreach (var against in way.Against) { int i = me.Conduct.FindIndex(a => a.Way == against); if (i >= 0) me.Conduct.RemoveAt(i); }
        if (Has(me, way.Id) || Count(me, way.Id) < cat.Known) return false;
        string flag = CalledPrefix + way.Id.ToLowerInvariant();
        if (content.Event(flag) == null) return false;
        w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; return true;
    }

    private static void Answered(World w, ContentDatabase content, Character me, string eventId, string choiceId)
    {
        w.WorldFlags.Remove(eventId); w.WorldCounters.Remove("mark:" + eventId);
        if (content.Conduct.Ways.FirstOrDefault(x => CalledPrefix + x.Id.ToLowerInvariant() == eventId) is not { } way) return;
        if (choiceId != WearIt) { var one = me.Conduct.LastOrDefault(a => a.Way == way.Id); me.Conduct.RemoveAll(a => a.Way == way.Id && a != one); return; }   // most of it is lived down
        string name = Name(content, way.Id); LifeSystem.Note(w, me, "own", $"Was known by then for {(way.Kind == "aptitude" && way.Id == "Schemer" ? "a schemer" : Counted.Lower(name))}.");
        foreach (var gone in way.Against.Where(x => Has(me, x)))
        {
            me.NatureTraits.Remove(gone); me.AptitudeTraits.Remove(gone); me.Conduct.RemoveAll(a => a.Way == gone);
            w.Log($"Nobody called {me.Name} {(gone == "Schemer" ? "a schemer" : Counted.Lower(Name(content, gone)))} any longer.");
        }
    }

    /// <summary>What an heir is not answerable for: a card waiting to tell a dead head what they were called is put away with them.</summary>
    public static void Settle(World w, ContentDatabase content)
    {
        foreach (var way in content.Conduct.Ways)
        {
            string flag = CalledPrefix + way.Id.ToLowerInvariant();
            if (w.HasFlag(flag) && (w.Protagonist is not { } me || Has(me, way.Id) || Count(me, way.Id) < content.Conduct.Known)) { w.WorldFlags.Remove(flag); w.WorldCounters.Remove("mark:" + flag); }
        }
    }

    public static string Name(ContentDatabase content, string trait) => content.Traits.Nature.Concat(content.Traits.Aptitude).FirstOrDefault(t => t.Id == trait)?.Name ?? trait;

    /// <summary>What the head is on the way to being called, the nearest first, for their own page: the way, how many answers of it, of how many,
    /// and the year of the last.</summary>
    public static List<(string Way, int Count, int Of, string Says)> Toward(ContentDatabase content, Character me) =>
        content.Conduct.Ways.Where(x => !Has(me, x.Id)).Select(x => (x.Id, Count(me, x.Id), content.Conduct.Known, x.Says)).Where(x => x.Item2 > 0)
            .OrderByDescending(x => x.Item2).ThenBy(x => x.Id, StringComparer.Ordinal).Select(x => (x.Id, x.Item2, x.Known, x.Says)).ToList();

    /// <summary>The chip of an answer that shows a nature the head has not: what it is taken for, and how near they stand to being called it.</summary>
    public static StakeItem? Chip(ContentDatabase? content, World w, Choice choice, Character player)
    {
        if (content == null || player.Id != w.ProtagonistId || content.Conduct.WayOf(choice) is not { Length: > 0 } way || Has(player, way)) return null;
        int had = Count(player, way), of = content.Conduct.Known; string name = Name(content, way);
        string next = had + 1 >= of ? "people will begin to call you so" : had + 1 == content.Conduct.Opens ? $"your {Counted.Nth(had + 1)}, and answers kept for the {Counted.Lower(name)} open to you" : $"your {Counted.Nth(had + 1)} of {Counted.Word(of)} before people call you so";
        return new StakeItem("conduct", "sigil", 0, name, $"Shows you {(way == "Schemer" ? "a schemer" : Counted.Lower(name))}: {next}", way is not ("Ruthless" or "Schemer" or "Greedy" or "Vengeful"));
    }

    /// <summary>What a refusal adds, for a nature that can be acted: how far the head has come toward having the answer open.</summary>
    public static string OpensSays(ContentDatabase? content, World w, Character me, string trait)
    {
        if (content == null || me.Id != w.ProtagonistId || content.Conduct.Way(trait) == null) return "";
        int had = Count(me, trait), of = content.Conduct.Opens;
        return had == 0 ? $", or who has acted so {Times(of)}" : $", or who has acted so {Times(of)}: you have {Times(had)}";
    }
    private static string Times(int n) => n == 1 ? "once" : n == 2 ? "twice" : $"{n} times";
}
