using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

// Light, abstracted intents an NPC house (or the player) can spend a pool on (GDD §3, §9).
// These are the Academy-era verbs; the galaxy-scale command set grows in later milestones, but the
// shape is fixed here: cost-gated, deterministic, routed through the executor.

/// <summary>A season of hard study. Cost: 1 agent (attention). Effect: learning toward the next step of the named skill
/// (docs/EDUCATION.md); nothing past the person's ceiling in it.</summary>
public sealed class TrainCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = 1 };
    private readonly string _skill;

    public TrainCommand(string actorId, string skill) { ActorId = actorId; _skill = skill; }

    public string ActorId { get; }
    public string Describe() => $"train {_skill}";

    public bool CanExecute(CommandContext ctx) =>
        Alive(ctx, ActorId) && ctx.PoolsOf(ActorId).CanAfford(CostMap) && ctx.World.Char(ActorId) is { } who && who.Skill(_skill) < Systems.EducationSystem.Ceiling(who, _skill);

    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var c = ctx.World.Char(ActorId)!;
        Systems.EducationSystem.Gain(ctx.World, c, _skill, Systems.EducationSystem.TrainPoints);
    }

    private static bool Alive(CommandContext ctx, string id) => ctx.World.Char(id)?.Alive == true;
}

/// <summary>Undermine a rival. Cost: 1 influence. Effect: sours the rival's view of the actor, and the actor's of the rival. Each slight is a
/// deed of its own, drawn from the capital's small cruelties and kept with its year under the note on both sides (RegardDeeds); one that
/// touches the player's house is written into the chronicle.</summary>
public sealed class NeedleRivalCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 1 };
    private readonly string _targetId;

    public NeedleRivalCommand(string actorId, string targetId) { ActorId = actorId; _targetId = targetId; }

    public string ActorId { get; }
    public string Describe() => $"needle {_targetId}";

    // one fled abroad slights nobody at the capital's dinners, and is slighted at none (round 4, the politician, W28: "Pell Ferro flees
    // the Reach", and in the next briefs he "came to your birthday dinner in mourning grey")
    public bool CanExecute(CommandContext ctx) =>
        ctx.World.Char(ActorId) is { Alive: true } by && !Systems.ChargeSystem.Abroad(ctx.World, by) &&
        ctx.World.Char(_targetId) is { Alive: true } to && !Systems.ChargeSystem.Abroad(ctx.World, to) &&
        ctx.PoolsOf(ActorId).CanAfford(CostMap);

    /// <summary>What the one slighted thinks the worse of the slighter, each time. What the slighter thinks the worse of them is less for
    /// each slight lately (<see cref="Systems.RegardDeeds.NeedleCost"/>).</summary>
    public const int TheyThink = 10;

    /// <summary>The most slights the Reach deals one person in a year. Past it the others hold their tongues till next year (round 3: after a
    /// seizure, twenty houses each slighted the new Emperor in one year, and the chronicle was a page of insults).</summary>
    public const int MostAYear = 3;
    /// <summary>Done before people: an answer in kind, "before the same people", is never a letter sent back (the price trend of 2026-12-24).</summary>
    public bool InCompany { get; init; }
    private const string SlightedKey = "slighted_this_year:";
    /// <summary>How many slights have been dealt to this person this year.</summary>
    public static int SlightedThisYear(World w, string id) => w.Counter(SlightedKey + id) is var v && v / 100 == w.Turn ? v % 100 : 0;

    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var w = ctx.World; var by = w.Char(ActorId)!; var to = w.Char(_targetId)!;
        w.WorldCounters[SlightedKey + _targetId] = w.Turn * 100 + SlightedThisYear(w, _targetId) + 1;
        var (deed, record) = Systems.RegardDeeds.SlightTold(w, by, to, InCompany);   // kept with "you"; the chronicle's in the third person
        Systems.RegardBook.Move(w, _targetId, ActorId, -TheyThink, Systems.RegardBook.Slight, ActorId, deed);
        Systems.RegardBook.Move(w, ActorId, _targetId, -Systems.RegardDeeds.NeedleCost(w, ActorId, _targetId), Systems.RegardBook.Slight, ActorId, deed);   // the less for each lately
        Systems.RegardDeeds.Needled(w, ActorId, _targetId);
        if (Systems.RegardDeeds.Ours(w, by, to)) w.Log(record);
        Systems.SlightSystem.Dealt(w, by, to, record);   // one against the head or the head's close family waits on the answer (docs/ALIVE_PLAN.md, item 1)
    }
}

/// <summary>Answer a slight dealt the head, or the head's close family, by one of another house (SlightSystem): in kind (1 influence, a slight
/// of the head's own), before the Senate (2 influence; their house loses legitimacy and the head's gains), with a gift that shames (4 credits),
/// or let go. The rest of the Reach reads it, and the one slighted, where it was not the head, sees whether the head stood up for them.</summary>
public sealed class AnswerSlightCommand : ICommand
{
    private readonly string _byId, _toId, _how;
    public AnswerSlightCommand(string actorId, string byId, string toId, string how) { ActorId = actorId; _byId = byId; _toId = toId; _how = how; }
    public string ActorId { get; }
    public string Describe() => $"answer slight {_byId} {_toId} {_how}";
    public string Said(World w)
    {
        string by = w.Char(_byId)?.Name ?? "them";
        return _how switch
        {
            Systems.SlightSystem.InKind => $"Answer {by}'s slight in kind",
            Systems.SlightSystem.Senate => $"Lay {by}'s slight before the Senate",
            Systems.SlightSystem.Gift => $"Answer {by}'s slight with a gift",
            Systems.SlightSystem.Ask => $"Ask {by} what the slight was for",
            Systems.SlightSystem.Field => $"Call {by} out over the slight",
            Systems.SlightSystem.Joke => $"Tell {by}'s slight as your own story",
            _ => $"Let {by}'s slight go",
        };
    }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World;
        if (w.Char(ActorId) is not { Alive: true } me || me.Id != w.ProtagonistId) return "no one to answer";
        return Systems.SlightSystem.Refusal(w, me, Systems.SlightSystem.Waiting(w, _byId, _toId), _how, ctx.PoolsOf(ActorId));
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        if (Systems.SlightSystem.Waiting(w, _byId, _toId) is { } s) Systems.SlightSystem.Answer(ctx, w.Char(ActorId)!, s, _how);
    }
}

/// <summary>Court an ally, or make amends. Cost: 1 influence. Effect: warms disposition both ways, by less for each visit to the same person
/// within a few years (RegardDeeds.VisitWorth: +10, +6, +3, +1), and by half to one who hates the visitor. The visit is kept as a deed under
/// the note on both sides, named for who paid it.</summary>
public sealed class SeekAllyCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 1 };
    private readonly string _targetId;

    public SeekAllyCommand(string actorId, string targetId) { ActorId = actorId; _targetId = targetId; }

    public string ActorId { get; }
    public string Describe() => $"seek ally {_targetId}";

    /// <summary>The head's one visit a year to someone of their own house asks no influence (the price trend, 2026-12-24: "influence starves
    /// the people part"). The year it was last paid.</summary>
    public const string AtHomeKey = "visited_at_home";
    /// <summary>Whether this visit would be the year's free one.</summary>
    public static bool Free(World w, string actorId, string targetId) => actorId == w.ProtagonistId && w.Counter(AtHomeKey) != Math.Max(1, w.Turn)
        && w.Char(actorId) is { } by && w.Char(targetId) is { } to && by.Id != to.Id && by.HouseId == to.HouseId;

    public bool CanExecute(CommandContext ctx) =>
        ctx.World.Char(ActorId)?.Alive == true &&
        ctx.World.Char(_targetId)?.Alive == true &&
        (Free(ctx.World, ActorId, _targetId) || ctx.PoolsOf(ActorId).CanAfford(CostMap));

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        if (Free(w, ActorId, _targetId)) w.WorldCounters[AtHomeKey] = Math.Max(1, w.Turn); else ctx.PoolsOf(ActorId).Spend(CostMap);
        var by = w.Char(ActorId)!; var to = w.Char(_targetId)!;
        int worth = Systems.RegardDeeds.VisitWorth(w, ActorId, _targetId);
        string deed = Systems.RegardDeeds.Visit(w, by, to, amends: Systems.Opinion.Of(w, _targetId, ActorId) < 0);
        foreach (var (a, b) in new[] { (ActorId, _targetId), (_targetId, ActorId) })
            Systems.RegardBook.Move(w, a, b, worth, Systems.RegardBook.Visit, ActorId, deed);
        Systems.RegardDeeds.Visited(w, ActorId, _targetId);
    }
}
