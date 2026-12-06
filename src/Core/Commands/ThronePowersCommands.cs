using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

// The throne's acts (the persona playtest, round 2, F-10 and F-14): the player on the throne answers the Senate's advice, declares war and
// makes peace for the Reach, calls the levies and names the admirals of the office squadrons (ThroneWar, SenateSystem.ThroneAnswers).

/// <summary>Confirm or strike a motion the Senate carried under the player's throne. Left unanswered, the throne's silence confirms it at the
/// next count. No cost: it is the throne's word.</summary>
public sealed class ThroneAdviceCommand : ICommand
{
    private readonly string _motionId; private readonly bool _confirm; private readonly SenateSystem _senate;
    public ThroneAdviceCommand(string actorId, string motionId, bool confirm, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _confirm = confirm; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => (_confirm ? "confirm " : "strike ") + _motionId;
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var me = w.Char(ActorId);
        if (ThroneWar.NotTheThrone(w, me) is { } no) return no;
        var m = w.Motions.FirstOrDefault(x => x.Id == _motionId);
        if (m == null) return "no such motion";
        return m.Throne == SenateSystem.Awaits ? null : "the throne has given its word on it already";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var m = w.Motions.First(x => x.Id == _motionId);
        _senate.ThroneAnswers(w, m, _confirm);
    }
}

/// <summary>Declare war for the Reach on a power beyond, from the throne, without the Senate's vote. Influence.</summary>
public sealed class ThroneWarCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = ThroneWar.DeclareCost };
    private readonly string _nationId; private readonly NationCatalog _nations;
    public ThroneWarCommand(string actorId, string nationId, NationCatalog nations) { ActorId = actorId; _nationId = nationId; _nations = nations; }
    public string ActorId { get; }
    public string Describe() => $"declare war on {_nationId} from the throne";
    public string? Refusal(CommandContext ctx) => ThroneWar.DeclareRefusal(ctx.World, _nations, ctx.World.Char(ActorId), _nationId) ?? ctx.PoolsOf(ActorId).Short(CostMap);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.PoolsOf(ActorId).Spend(CostMap); ThroneWar.Declare(ctx.World, _nations, ctx.World.Char(ActorId)!, _nationId); }
}

/// <summary>Make peace for the Reach from the throne, now, on the terms the war allows. Influence.</summary>
public sealed class ThronePeaceCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = ThroneWar.PeaceCost };
    private readonly string _nationId; private readonly NationCatalog _nations;
    public ThronePeaceCommand(string actorId, string nationId, NationCatalog nations) { ActorId = actorId; _nationId = nationId; _nations = nations; }
    public string ActorId { get; }
    public string Describe() => $"make peace with {_nationId} from the throne";
    public string? Refusal(CommandContext ctx) => ThroneWar.PeaceRefusal(ctx.World, _nations, ctx.World.Char(ActorId), _nationId) ?? ctx.PoolsOf(ActorId).Short(CostMap);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.PoolsOf(ActorId).Spend(CostMap); ThroneWar.MakePeace(ctx.World, _nations, ctx.World.Char(ActorId)!, _nationId); }
}

/// <summary>Call the levies of the great houses under the throne's flag until the peace. Influence, and the houses' regard.</summary>
public sealed class CallLeviesCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = ThroneWar.LevyCost };
    public CallLeviesCommand(string actorId) { ActorId = actorId; }
    public string ActorId { get; }
    public string Describe() => "call the levies of the Reach";
    public string? Refusal(CommandContext ctx) => ThroneWar.LevyRefusal(ctx.World, ctx.World.Char(ActorId)) ?? ctx.PoolsOf(ActorId).Short(CostMap);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.PoolsOf(ActorId).Spend(CostMap); ThroneWar.CallLevies(ctx.World, ctx.World.Char(ActorId)!); }
}

/// <summary>Name the admiral of one of the Reach's office squadrons, from the throne: one of the house is given the command as on the
/// fleet's card; one of another house is named legate by the throne's authority (<see cref="ServiceSystem.ByThrone"/>). One agent.</summary>
public sealed class ThroneAdmiralCommand : ICommand
{
    private readonly string _fleetId, _characterId; private readonly OfficeCatalog _offices;
    public ThroneAdmiralCommand(string actorId, string fleetId, string characterId, OfficeCatalog offices) { ActorId = actorId; _fleetId = fleetId; _characterId = characterId; _offices = offices; }
    public string ActorId { get; }
    public string Describe() => $"name {_characterId} admiral of {_fleetId} from the throne";
    private ICommand? Inner(World w)
    {
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || w.Char(_characterId) is not { } c || w.Char(ActorId) is not { } me) return null;
        return c.HouseId == me.HouseId && f.OwnerId == me.HouseId ? new AssignAdmiralCommand(ActorId, _fleetId, _characterId) : new NameLegateCommand(ActorId, _fleetId, _characterId, _offices);
    }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (ThroneWar.NotTheThrone(w, w.Char(ActorId)) is { } no) return no;
        if (!w.Fleets.TryGetValue(_fleetId, out var f)) return "no such fleet";
        if (!f.Office) return $"{f.Name} is not one of the Reach's office squadrons";
        if (w.Char(_characterId) is { } c && FleetSystem.AdmiralOf(w, f)?.Id == c.Id) return $"{c.Name} commands it already";
        return Inner(w) switch { AssignAdmiralCommand a => a.Refusal(ctx), NameLegateCommand n => n.Refusal(ctx), _ => "no such person" };
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Inner(ctx.World)!.Execute(ctx);
}
