using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The long stories of the household (docs/EVENTS.md, "Family threads"; the price trend, 2026-12-24: "a long family thread for every start,
/// three to five linked scenes coming back every year or two", and "a personal scene every year that follows up an earlier answer"). Seven
/// threads of four scenes each: five for any house that has somebody to play them (a child of the head's, an old one of the house, the one
/// the head married, a grown one of the blood, a friend who has the keys), and two for a head with nobody (a stranger in a window, a dead ship). A scene is dealt as the year opens in the years a start's own plot (<see cref="StartPlot"/>)
/// leaves free; the later scenes remember the answers to the earlier ones. A thread belongs to the head it began under: it falls silent
/// when either of the two is gone. No dice are thrown for who or when, so a saga replays as it was.
/// </summary>
public static class FamilyThread
{
    public const string Prefix = "thread:", CastPrefix = "thread_", DealtKey = "thread_dealt";
    /// <summary>The thread that needs nobody but the head: for a house of one, and for any other when the rest are told or have nobody.</summary>
    private const string Alone = "slate", Hulk = "hulk";
    private const string HeadKey = "thread_head:", LastKey = "thread_last:";
    /// <summary>The first year a thread may begin; how long after one scene the next may come while a start's plot is being told, and after it;
    /// and how many threads run at once.</summary>
    public const int FromTurn = 3, AgainFrom = 9, Every = 2, EveryAlone = 1, AtOnce = 2;
    /// <summary>Each thread, what it is called over its scenes, and its scenes in order.</summary>
    public static readonly IReadOnlyList<(string Id, string Name, string[] Scenes)> All = new (string, string, string[])[]
    {
        ("hulk", "The ship on the tide", new[] { "a_ship_on_the_tide", "for_getting_home", "somebody_who_knew_her", "what_to_call_her" }),
        ("keys", "Nine keys", new[] { "one_thing_while_im_here", "a_better_coat", "the_wrong_nail", "the_door_was_open" }),
        ("forty", "Forty credits", new[] { "forty_credits", "in_small_coin", "eleven_beds", "a_bed_for_nobody" }),
        ("boat", "The ship in the garden", new[] { "a_ship_in_the_onions", "she_has_a_crew", "was_it_finished", "the_board_with_the_name" }),
        ("viol", "The viol", new[] { "a_noise_in_the_night", "an_honest_opinion", "nearly_to_the_end", "with_the_mistake_in" }),
        ("flood", "The story of the flood", new[] { "three_in_the_boat", "slips_of_paper", "waiting_for_the_ferry", "two_sugars" }),
        (Alone, "The light across the court", new[] { "the_light_across_the_court", "what_do_you_do_all_night", "no_light", "only_the_names" }),
    };

    /// <summary>The other last scene of a thread that can end in two ways: the friend with the keys sells the house, or was only seeing whether you would notice, by how you dealt with them in the three before.</summary>
    public static readonly IReadOnlyDictionary<string, string> OtherEnd = new Dictionary<string, string> { ["keys"] = "what_the_coat_cost" };
    private static bool Told(World w, string id, string[] scenes) => w.HasFlag(EventFlags.Fired(scenes[^1])) || OtherEnd.TryGetValue(id, out var o) && w.HasFlag(EventFlags.Fired(o));

    /// <summary>The name of the thread a report is a scene of, or null.</summary>
    public static string? NameOf(EventDef def) => All.Where(t => t.Scenes.Contains(def.Id) || OtherEnd.TryGetValue(t.Id, out var o) && o == def.Id).Select(t => t.Name).FirstOrDefault();

    /// <summary>The scene of a family thread this year opens on, or null: the next of the threads under way, the one longest left first; else the
    /// first of a new one. None while a written story is told, in a year that has a scene of the start's own plot, or on the eve of a burial.</summary>
    public static FiredEvent? Open(World w, EventEngine engine, bool story, IReadOnlyCollection<string> already)
    {
        if (story || w.InAcademy || w.Turn < FromTurn || w.Start == "the_old_lion" && w.Turn < 6 || w.Protagonist is not { } me || EventEngine.BurialWaiting(w)) return null;
        int plot = w.Counter(StartPlot.DealtKey), last = w.Counter(DealtKey);
        if (plot == w.Turn || last > 0 && w.Turn - last < (plot > 0 && w.Turn - plot <= StartPlot.Every ? Every : EveryAlone)) return null;
        var running = All.Where(t => w.HasFlag(Prefix + t.Id) && !Told(w, t.Id, t.Scenes) && CastOf(w, t.Id) is { } c && Holds(w, t.Id, me, c)).ToList();
        foreach (var t in running.OrderBy(t => w.Counter(LastKey + t.Id)).ThenBy(t => t.Id, StringComparer.Ordinal))
            if (Deal(w, engine, t.Id, already) is { } next) return next;
        if (running.Count >= AtOnce) return null;
        // one the player had in a saga before comes after those they have not had, and not in the first years (World.SeenBefore)
        bool Had((string Id, string Name, string[] Scenes) t) => w.SeenBefore.Contains(t.Scenes[0]);
        foreach (var t in All.Where(t => !w.HasFlag(Prefix + t.Id) && (!Had(t) || w.Turn >= AgainFrom)).OrderBy(Had))
        {
            if (Find(w, t.Id, me) is not { } who) continue;
            who.Flags.Add(CastPrefix + t.Id); w.WorldFlags.Add(Prefix + t.Id); w.WorldFlags.Add(HeadKey + t.Id + ":" + me.Id);
            if (Deal(w, engine, t.Id, already) is { } first) return first;
            who.Flags.Remove(CastPrefix + t.Id); w.WorldFlags.Remove(Prefix + t.Id); w.WorldFlags.Remove(HeadKey + t.Id + ":" + me.Id);
        }
        return null;
    }

    /// <summary>A thread that has begun, and has waited longer than it should for its next scene: it is told even in a year that has a great turn.</summary>
    public static bool Overdue(World w) => w.Counter(DealtKey) is var last && last > 0 && w.Turn - last >= Waited;
    private const int Waited = 3;

    private static FiredEvent? Deal(World w, EventEngine engine, string thread, IReadOnlyCollection<string> already)
    {
        if (engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { Prefix + thread }, already, new Rng.SplitMix64Rng((ulong)w.Turn)) is not { } step) return null;
        w.WorldCounters[DealtKey] = w.Turn; w.WorldCounters[LastKey + thread] = w.Turn; return step;
    }

    /// <summary>Who plays a thread, once it has begun.</summary>
    public static Character? CastOf(World w, string thread) => w.LivingCharacters().Where(c => c.Flags.Contains(CastPrefix + thread)).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>Whether a thread under way can go on: under the head it began with, whose house its other still lives in.</summary>
    private static bool Holds(World w, string thread, Character me, Character c) =>
        (thread is Alone or Hulk ? c.Id == me.Id : c.Id != me.Id && c.HouseId == me.HouseId) && w.HasFlag(HeadKey + thread + ":" + me.Id) && (thread != "viol" || w.MarriageOf(me.Id)?.Has(c.Id) == true);

    /// <summary>Whom a thread would begin with: nobody who has a part in the start's own plot, or in another thread.</summary>
    private static Character? Find(World w, string thread, Character me)
    {
        bool Mine(Character c) => c.FatherId == me.Id || c.MotherId == me.Id;
        bool Free(Character c) => c.Id != me.Id && c.HouseId == me.HouseId && !StartPlot.InPlot(w, c) && !c.Flags.Any(f => f.StartsWith(CastPrefix, StringComparison.Ordinal));
        bool Wed(Character c) => w.MarriageOf(me.Id)?.Has(c.Id) == true;
        var free = w.LivingCharacters().Where(Free).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        return thread switch
        {
            "boat" => free.Where(c => Mine(c) && c.Age is >= 5 and <= 10).OrderBy(c => c.Age).FirstOrDefault(),
            "viol" => free.FirstOrDefault(c => Wed(c) && w.MarriageOf(me.Id) is { } m && w.Turn - m.Since >= 2),
            "flood" => free.Where(c => !Wed(c) && c.Age >= 62 && DynastySystem.OfTheBlood(c, me)).OrderByDescending(c => c.Age).FirstOrDefault(),
            "forty" => free.Where(c => !Wed(c) && c.Age is >= 18 and <= 48 && DynastySystem.OfTheBlood(c, me)).OrderBy(c => c.CareerRank).ThenBy(c => c.Age).FirstOrDefault(),
            // the one with the keys: no kin and not the one the head married, but a grown one who came into the house and stayed
            "keys" => free.Where(c => !Wed(c) && !DynastySystem.OfTheBlood(c, me) && c.Age is >= 20 and <= 62 && c.MotherId != me.Id && c.FatherId != me.Id).OrderByDescending(c => Opinion.Of(w, c.Id, me.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault(),
            Alone or Hulk => me,
            _ => null
        };
    }
}
