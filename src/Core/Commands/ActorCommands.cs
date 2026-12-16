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
    private const string SlightedKey = "slighted_this_year:";
    /// <summary>How many slights have been dealt to this person this year.</summary>
    public static int SlightedThisYear(World w, string id) => w.Counter(SlightedKey + id) is var v && v / 100 == w.Turn ? v % 100 : 0;

    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var w = ctx.World; var by = w.Char(ActorId)!; var to = w.Char(_targetId)!;
        w.WorldCounters[SlightedKey + _targetId] = w.Turn * 100 + SlightedThisYear(w, _targetId) + 1;
        var (deed, record) = Systems.RegardDeeds.SlightTold(w, by, to);   // kept with "you"; the chronicle's in the third person
        Systems.RegardBook.Move(w, _targetId, ActorId, -TheyThink, Systems.RegardBook.Slight, ActorId, deed);
        Systems.RegardBook.Move(w, ActorId, _targetId, -Systems.RegardDeeds.NeedleCost(w, ActorId, _targetId), Systems.RegardBook.Slight, ActorId, deed);   // the less for each lately
        Systems.RegardDeeds.Needled(w, ActorId, _targetId);
        if (Systems.RegardDeeds.Ours(w, by, to)) w.Log(record);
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

    public bool CanExecute(CommandContext ctx) =>
        ctx.World.Char(ActorId)?.Alive == true &&
        ctx.World.Char(_targetId)?.Alive == true &&
        ctx.PoolsOf(ActorId).CanAfford(CostMap);

    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var w = ctx.World; var by = w.Char(ActorId)!; var to = w.Char(_targetId)!;
        int worth = Systems.RegardDeeds.VisitWorth(w, ActorId, _targetId);
        string deed = Systems.RegardDeeds.Visit(w, by, to, amends: Systems.Opinion.Of(w, _targetId, ActorId) < 0);
        foreach (var (a, b) in new[] { (ActorId, _targetId), (_targetId, ActorId) })
            Systems.RegardBook.Move(w, a, b, worth, Systems.RegardBook.Visit, ActorId, deed);
        Systems.RegardDeeds.Visited(w, ActorId, _targetId);
    }
}
