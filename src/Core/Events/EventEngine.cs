using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Events;

/// <summary>A fired event with its resolved binding, ready to present to the player, and the version of its words it was drawn in
/// (0 is the text's own body; docs/EVENTS.md, "Versions").</summary>
public sealed record FiredEvent(EventDef Def, Binding Binding, int Version = 0);

/// <summary>An option as offered to the player: the choice plus whether its requirements are met.</summary>
public sealed record OfferedChoice(Choice Choice, bool Available);

/// <summary>
/// The heart of the simulation (BuildSpec §4). Each turn it gathers eligible events (roles
/// bindable + conditions hold), lets the Director pick one, and applies the chosen choice's
/// consequences back into State. Because a consequence can arm a flag/relationship that makes a
/// previously-impossible event eligible, unscripted storylines chain — the Milestone-1
/// acceptance property. The engine owns no Godot types and is driven entirely by data + RNG.
/// </summary>
public sealed class EventEngine
{
    private readonly ContentDatabase _content;
    private readonly Director _director;
    public IRng Rng { get; }

    /// <summary>Told of every event that was eligible but held back because fewer than two of its answers were open (the events audit
    /// counts them, docs/TOOLS.md). Draws nothing and changes nothing.</summary>
    public Action<EventDef, Binding>? HeldForOneAnswer { get; set; }

    public EventEngine(ContentDatabase content, IRng rng, Director? director = null)
    {
        _content = content;
        Rng = rng;
        _director = director ?? new Director();
    }

    /// <summary>
    /// All events that could fire right now, each paired with a concrete binding. An event is
    /// eligible iff: it isn't a spent non-repeatable, it is not waiting out its time since it last came to this head, every role
    /// binds, every condition holds, and at least two of its answers are open (one, for an event that has only one).
    /// </summary>
    public List<(EventDef def, Binding binding)> GatherEligible(World world) => GatherEligible(world, null);

    /// <summary>The eligible events among those <paramref name="only"/> admits (asked before any role is bound, so the others draw no dice).</summary>
    public List<(EventDef def, Binding binding)> GatherEligible(World world, Func<EventDef, bool>? only)
    {
        var result = new List<(EventDef, Binding)>();
        foreach (var def in _content.Events)
        {
            if (only != null && !only(def)) continue;
            if (only == null && Systems.ImperialCourt.Reports.Contains(def.Id)) continue;   // a court report is drawn by the court alone (ImperialCourt.Check), so the deck binds none of its roles and draws no dice for it (round 2, F-01)
            if (!def.Repeatable && world.HasFlag(EventFlags.Fired(def.Id))) continue;
            if (Waiting(def, world)) continue;   // it came to this head too lately (docs/EVENTS.md, "Waiting times")
            // the Academy is apart from the world (docs/ACADEMY.md): in session, only its own events; out of it, none of them
            if (world.InAcademy != def.Conditions.Any(c => c is AcademyCondition)) continue;

            var binding = Binder.TryBind(def, world, Rng);
            if (binding == null) continue;

            var ctx = new EvalContext(world, binding, Rng, _content);
            if (!Binder.AllHold(def.Conditions, ctx)) continue;
            // never fewer than two answers open: a card with one open answer is no choice at all (docs/EVENTS.md, "Two answers open")
            if (OpenAnswers(def, ctx, world) < Math.Min(2, def.Choices.Count)) { HeldForOneAnswer?.Invoke(def, binding); continue; }
            result.Add((def, binding));
        }
        return result;
    }

    /// <summary>Is this card waiting out its time since it last came to the head of the house now? (docs/EVENTS.md, "Waiting times")</summary>
    public static bool Waiting(EventDef def, World world) =>
        world.Cards.TryGetValue(CardSeen.Key(def.Id, world.ProtagonistId), out var seen) && seen.Times > 0 && world.Turn - seen.Turn < WaitAfter(def, seen.Times);

    /// <summary>How long a card waits after it has come to the same head <paramref name="times"/> times: its waiting time after the first, and
    /// each time it comes back the wait is that much longer again (twice after the second, three times after the third, and so on), so a card
    /// that is always eligible does not come back every decade of a long life (docs/EVENTS.md, "Waiting times").</summary>
    public static int WaitAfter(EventDef def, int times) => def.WaitYears * Math.Max(1, times);

    /// <summary>How many of the event's answers are open to the head under this binding: requirements met, and the pools it costs there
    /// to pay as the pools stand (a head with no pools can pay for nothing, as <see cref="Systems.TurnController.Offer"/> has it).</summary>
    public static int OpenAnswers(EventDef def, EvalContext ctx, World world)
    {
        world.Pools.TryGetValue(world.ProtagonistId, out var pools);
        int open = 0;
        foreach (var choice in def.Choices)
            if (Binder.AllHold(choice.Requirements, ctx) && (choice.Cost.Count == 0 || (pools != null && pools.CanAfford(choice.Cost)))) open++;
        return open;
    }

    /// <summary>Whether a report binds one of the head's house buried in the last two years who was the head's father or mother, husband or
    /// wife, son or daughter, brother or sister, or the head of the house before.</summary>
    private static bool BuriesNearest(World world, Binding binding)
    {
        if (world.Protagonist is not { } head) return false;
        foreach (var id in binding.BoundCharIds)
            if (world.Char(id) is { Alive: false } dead && world.Funerals.Any(f => f.PersonId == dead.Id && f.Turn >= world.Turn - 2) && Nearest(world, head, dead)) return true;
        return false;
    }
    /// <summary>The head before, or one of the head's nearest: a parent, a spouse, a child, a brother or a sister.</summary>
    private static bool Nearest(World world, Character head, Character dead) =>
        world.Successions.Any(r => r.DeceasedId == dead.Id && r.HeirId == head.Id)
        || Presentation.YearMoments.Tie(world, head, dead) is "your father" or "your mother" or "your wife" or "your husband" or "your son" or "your daughter" or "your brother" or "your sister";

    /// <summary>Whether the burial of one of the head's nearest, or of the head before, is still to be told: buried this year or the two before,
    /// not yet mourned, and the funeral the news of the year or the last. The household at your table waits a year behind it, so the year's
    /// one report is the steward with the arrangements half made (the Old Lion playthrough of 2026-12-17: the old head died in year I, his
    /// widow-in-law's scene took year II's report, and he was buried in year III). Without the dice: the year's draws stay as they were.</summary>
    public static bool BurialWaiting(World world) =>
        world.Protagonist is { } head && world.WorldFlags.Contains(Systems.LifeSystem.FuneralFlag)
        && world.Funerals.Any(f => f.Turn >= world.Turn - 2 && world.Char(f.PersonId) is { Alive: false } dead && !dead.Flags.Contains(Presentation.YearMoments.Mourned) && Nearest(world, head, dead)
            && !(world.WorldCounters.TryGetValue(Director.LastFiredCounter(FuneralReport), out int told) && told > f.Turn));   // a burial drawn since the death is told, answered or not
    /// <summary>The report of a burial in the house: A Death in the House.</summary>
    public const string FuneralReport = "a_death_in_the_house";

    /// <summary>Whether a report is an envoy of the enemy's waiting on the head's answer to a peace: one that sues, or the victor's terms.</summary>
    private static bool Envoy(EventDef def) => def.Id is Presentation.ReportFacts.EnvoyReport or Presentation.ReportFacts.VictorReport;

    /// <summary>Gather + Director-select a single event for this turn, or null if nothing is eligible.</summary>
    public FiredEvent? NextEvent(World world)
    {
        var pool = GatherEligible(world);
        var picked = _director.Select(pool, world, Rng);
        return picked is { } p ? new FiredEvent(p.def, p.binding) : null;
    }

    /// <summary>
    /// Director-select up to <paramref name="count"/> distinct events for a turn's Briefing
    /// (GDD §9). Each pick is removed (by id) before the next, so a turn surfaces a spread of
    /// reports rather than one event — the "briefing feed" the Court UI will render later.
    /// </summary>
    public List<FiredEvent> SelectBriefing(World world, int count)
    {
        var pool = GatherEligible(world);
        // the household's long stories are dealt by FamilyThread alone, and a year that has a scene of one has none of the start's own plot
        bool home = world.Counter(Systems.FamilyThread.DealtKey) is > 0 and var dealt && dealt == world.Turn;
        pool.RemoveAll(x => Systems.FamilyThread.NameOf(x.def) != null || Systems.Upheaval.NameOf(x.def) != null || home && Systems.StartPlot.NameOf(x.def) != null);
        // while a card the house has not had, or news of this year or last, can come, the year's reports are of those: a card the house
        // has had comes again only in a year with nothing new to tell, and then alone (docs/EVENTS.md, "Waiting times")
        var had = Director.HadByTheHouse(world);
        if (pool.Any(x => New(x.def, world, had))) pool.RemoveAll(x => !New(x.def, world, had) && !Envoy(x.def) && x.def.Id != Systems.FeudSystem.HallReport);
        // the burial of one of the head's nearest, or of the head before, is the year's first report while it can come: the steward with the
        // arrangements half made does not wait a year behind a reactor's log (the Old Lion playthrough, 2026-12-16: the old head's funeral came
        // the year after his death, behind "Patches on the Patches"). So is an envoy waiting on the answer to a war's peace (the New Man
        // playthrough, 2026-12-16: a war in its ninth year with the enemy suing since its sixth, and the envoy never shown in, behind a dinner
        // placement and a whip), and the hall asking what is to be done about blood owed to the house (the same playthrough: a sister knifed,
        // and her funeral took the year the hall had). A burial comes before either. One roll either way, so the dice of the rest are as they were.
        var first = pool.Where(x => BuriesNearest(world, x.binding)).ToList();
        if (first.Count == 0) first = pool.Where(x => Envoy(x.def) || x.def.Id == Systems.FeudSystem.HallReport).ToList();
        var result = new List<FiredEvent>();
        while (result.Count < count && pool.Count > 0)
        {
            var picked = _director.Select(result.Count == 0 && first.Count > 0 ? first : pool, world, Rng);
            if (picked is not { } p) break;
            pool.RemoveAll(x => x.def.Id == p.def.Id);
            // One set-piece per briefing: dramatic peaks don't collide (GDD §15 "suppress nearby collisions").
            if (p.def.Tier == EventTier.Setpiece) pool.RemoveAll(x => x.def.Tier == EventTier.Setpiece);
            // At most one ambient beat while weightier reports wait: texture fills gaps, it doesn't crowd the feed.
            if (p.def.Tier == EventTier.Ambient && pool.Any(x => x.def.Tier != EventTier.Ambient)) pool.RemoveAll(x => x.def.Tier == EventTier.Ambient);
            int version = PickVersion(p.def, world, p.binding);
            result.Add(new FiredEvent(p.def, p.binding, version));
            Remember(p.def, p.binding, world, version);
            MarkFired(p.def, world);   // presented is fired: a report read and set aside still happened (GDD §9 "reading is free")
            // after the year's first report, a card the house has had before comes only as news: a year with nothing new is a quieter year,
            // not one of old cards (docs/EVENTS.md, "Waiting times")
            if (result.Count == 1)
            {
                var now = Director.HadByTheHouse(world);
                pool.RemoveAll(x => !New(x.def, world, now));
            }
        }
        // the lull clock: reset when the briefing carries anything above ambient, else lengthen
        world.WorldCounters[Director.LullCounter] = result.Any(f => f.Def.Tier != EventTier.Ambient) ? 0 : world.Counter(Director.LullCounter) + 1;
        return result;
    }

    /// <summary>A card the house has not had under any head, or news of this year or last, or one whose author named its own waiting time:
    /// a card meant to come back after that time (a campaign each time the head stands, a censure each time one is moved) is not held to
    /// the rule that the new comes first.</summary>
    private static bool New(EventDef def, World world, Dictionary<string, int> had) => !had.ContainsKey(def.Id) || Director.IsNews(def, world) || def.Cooldown >= 0;

    /// <summary>A moment of the year (docs/EVENTS.md, "Moments in the year"): the head's own act has just raised the world flags in
    /// <paramref name="fresh"/>. Draws, from the reports that say they answer a moment and read one of those flags, one to add to the year's
    /// reports at once; none of those already in the year's reports. Null when none is eligible.</summary>
    public FiredEvent? DrawMoment(World world, IReadOnlySet<string> fresh, IEnumerable<string> already, IRng? dice = null)
    {
        var skip = already.ToHashSet(StringComparer.Ordinal);
        var pool = GatherEligible(world, def => def.Moment && !skip.Contains(def.Id) && def.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value && fresh.Contains(c.Flag)));
        if (_director.Select(pool, world, dice ?? Rng) is not { } p) return null;   // a scene dealt with dice of its own moves none of the saga's
        int version = PickVersion(p.def, world, p.binding);
        Remember(p.def, p.binding, world, version);
        MarkFired(p.def, world);
        return new FiredEvent(p.def, p.binding, version);
    }

    /// <summary>A version for somebody whose house has no world left: "if": "landless:calderon" (they do not receive anyone at home).</summary>
    public const string Landless = "landless:";
    /// <summary>The version of its words a card is drawn in (docs/EVENTS.md, "Versions"): for a text with one body, its own; otherwise one
    /// chosen by the world's dice among those this head has not yet read (round 2, B-09: "no report text twice in one life"), and when all
    /// have been read, never the one the card last came in, so a card that returns does not return word for word. One throw of the dice
    /// either way, so the first card of a game opens on a version of its own seed.</summary>
    private static bool Remembers(string flag, World world, Binding with) => flag.StartsWith(Landless, StringComparison.Ordinal) ? with.TryGet(flag[Landless.Length..], out var id) && world.Char(id) is { HouseId.Length: > 0 } c && !world.Holdings.Values.Any(h => h.OwnerId == c.HouseId && h.IsPlanet) : world.HasFlag(flag);
    private int PickVersion(EventDef def, World world, Binding with)
    {
        int n = _content.Text(def.Id)?.VersionCount ?? 1;
        if (n <= 1) return 0;
        // the system that raised the card has named the version for what it is about (the court's commission, one scene to each place on its
        // ladder: the persona loop, round 3, "the same letter word for word, a third time"); no dice are thrown for it
        if (world.WorldCounters.TryGetValue(VersionKey(def.Id), out int named) && named >= 0 && named < n) return named;
        // a scene that remembers: the version for the first flag that is set, else its own words (TextVersion.If)
        if (_content.Text(def.Id) is { } told && told.Versions.Any(v => v.If.Length > 0))
        {
            for (int v = 0; v < told.Versions.Count; v++) if (told.Versions[v].If.Length > 0 && Remembers(told.Versions[v].If, world, with)) return v + 1;
            return 0;
        }
        int last = LastVersion(def.Id, world), shown = ShownVersions(def.Id, world);
        var fresh = Enumerable.Range(0, Math.Min(n, 30)).Where(v => (shown & (1 << v)) == 0).ToList();
        if (fresh.Count > 0 && fresh.Count < n) return fresh[Rng.NextInt(0, fresh.Count)];
        int pick = Rng.NextInt(0, last >= 0 ? n - 1 : n);
        return last >= 0 && pick >= last ? pick + 1 : pick;
    }

    /// <summary>The world counter by which the system that raises a card names the version of its words it is to be drawn in.</summary>
    public static string VersionKey(string eventId) => "card_version:" + eventId;

    /// <summary>The versions of a card this head has read (<see cref="CardSeen.Shown"/>; a card kept before that, by the one it last came in).</summary>
    private static int ShownVersions(string eventId, World world) =>
        world.Cards.TryGetValue(CardSeen.Key(eventId, world.ProtagonistId), out var seen) && seen.Times > 0 ? seen.Shown | (1 << Math.Clamp(seen.Version, 0, 30)) : 0;

    /// <summary>The version the card last came in, to any head, or -1 if it has not come.</summary>
    private static int LastVersion(string eventId, World world)
    {
        string prefix = eventId + "|"; int turn = int.MinValue, version = -1;
        foreach (var kv in world.Cards)
            if (kv.Value.Times > 0 && kv.Key.StartsWith(prefix, StringComparison.Ordinal) && kv.Key.IndexOf('|', prefix.Length) < 0 && kv.Value.Turn >= turn)
            { turn = kv.Value.Turn; version = kv.Value.Version; }
        return version;
    }

    /// <summary>The choices of a fired event, each flagged with whether its requirements are met (trait/skill/rank gates).</summary>
    public List<OfferedChoice> OfferChoices(FiredEvent fired, World world)
    {
        var ctx = new EvalContext(world, fired.Binding, Rng, _content);
        var list = new List<OfferedChoice>(fired.Def.Choices.Count);
        foreach (var choice in fired.Def.Choices)
        {
            // an aim not offered this time is no choice that is locked: it is not on the card (docs/GOALS.md, "When an aim is met")
            if (choice.Requirements.OfType<WorldFlagCondition>().Any(c => c.Value && c.Flag.StartsWith(Presentation.AimPayoff.OfferPrefix, StringComparison.Ordinal) && !world.HasFlag(c.Flag))) continue;
            list.Add(new OfferedChoice(choice, Binder.AllHold(choice.Requirements, ctx)));
        }
        return list;
    }

    /// <summary>True if the choice exists and its requirements (trait/skill/rank gates) hold.
    /// Non-throwing — the command layer uses this to decide availability before spending pools.</summary>
    public bool IsChoiceAvailable(FiredEvent fired, World world, string choiceId)
    {
        var choice = fired.Def.Choice(choiceId);
        if (choice == null) return false;
        var ctx = new EvalContext(world, fired.Binding, Rng, _content);
        return Binder.AllHold(choice.Requirements, ctx);
    }

    /// <summary>
    /// Apply a choice (BuildSpec §4 "Consequence applier"). Writes every effect into State,
    /// records the firing (for non-repeatable suppression and Director memory), and logs it.
    /// Throws if the choice id is unknown or its requirements aren't met — callers should only
    /// pass an available choice.
    /// </summary>
    public void Resolve(FiredEvent fired, World world, string choiceId)
    {
        var choice = fired.Def.Choice(choiceId)
            ?? throw new ArgumentException($"Event '{fired.Def.Id}' has no choice '{choiceId}'.");

        var ctx = new EvalContext(world, fired.Binding, Rng, _content) { EventId = fired.Def.Id };
        if (!Binder.AllHold(choice.Requirements, ctx))
            throw new InvalidOperationException($"Choice '{choiceId}' requirements are not met.");

        string head = world.ProtagonistId;   // the head the card came to: a choice that hands the seat on does not make it the heir's card
        int before = world.History.Count;
        foreach (var effect in choice.Effects)
            effect.Apply(ctx);
        Systems.VoteMarks.Bargains(world, world.Protagonist?.HouseId);   // a vote given or promised in the choice is owed from now, so the whip count and the reminder have it (docs/events/votes.md, "Promises")
        Systems.ImperialCourt.Answered(world, fired.Def.Id, choiceId, fired.Binding);   // what the throne does with a court report's answer (round 2, F-01)
        for (int i = before; i < world.History.Count; i++) world.History[i].EventId ??= fired.Def.Id;   // the chronicle knows which report wrote each line
        Again(world, before);

        Remember(fired.Def, fired.Binding, world, fired.Version, head);
        MarkFired(fired.Def, world);
    }

    /// <summary>The chronicle never writes the same paragraph twice (round 2, B-09: "wrote the same chronicle paragraph twice"): a line a report
    /// has just written that the chronicle holds already, word for word, keeps its first sentence and says it was answered as in that year.</summary>
    public static void Again(World world, int from)
    {
        for (int i = from; i < world.History.Count; i++)
        {
            var line = world.History[i]; HistoryEntry? earlier = null;
            for (int j = from - 1; j >= 0; j--) if (world.History[j].Text == line.Text) { earlier = world.History[j]; break; }
            if (earlier == null) continue;
            int stop = line.Text.IndexOf(". ", StringComparison.Ordinal);
            string first = stop > 0 ? line.Text[..(stop + 1)] : line.Text.TrimEnd('.') + ".";
            line.Text = $"{first} It was answered as it had been in year {earlier.Turn}.";
        }
    }

    /// <summary>The card has come to the head (docs/EVENTS.md, "Waiting times"): when, how often, in which words, and, for a role that binds
    /// each person once, who. Called as a card is drawn, and again as it is answered, which adds nothing for a card drawn this year.</summary>
    private static void Remember(EventDef def, Binding binding, World world, int version, string? headId = null)
    {
        string key = CardSeen.Key(def.Id, headId ?? world.ProtagonistId);
        if (!world.Cards.TryGetValue(key, out var seen)) world.Cards[key] = seen = new CardSeen();
        if (seen.Times == 0 || seen.Turn != world.Turn) { seen.Times++; seen.Turn = world.Turn; seen.Version = version; }
        if (version is >= 0 and < 31) seen.Shown |= 1 << version;
        foreach (var role in def.Roles)
            if (role.Once && binding.TryGet(role.Name, out var id)) world.CardsMet.TryAdd(CardSeen.Met(def.Id, role.Name, id), world.Turn);
    }

    private static void MarkFired(EventDef def, World world)
    {
        if (!def.Repeatable)
            world.WorldFlags.Add(EventFlags.Fired(def.Id));

        world.WorldCounters[Director.LastFiredCounter(def.Id)] = world.Turn;
        if (world.RecentEventIds.Count > 0 && world.RecentEventIds[^1] == def.Id) return;   // already recorded this briefing
        world.RecentEventIds.Add(def.Id);
        const int memory = 16;
        if (world.RecentEventIds.Count > memory)
            world.RecentEventIds.RemoveRange(0, world.RecentEventIds.Count - memory);
    }
}
