using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Lay a ruse of war against a house the player's is at war with (docs/MILITARY.md, "Ruses of war").</summary>
public sealed class LayRuseCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = Ruses.AgentCost };
    private readonly string _kind, _foe, _target, _blame, _lead;
    public LayRuseCommand(string actorId, string kind, string foe, string target, string blame, string lead) { ActorId = actorId; _kind = kind; _foe = foe; _target = target; _blame = blame; _lead = lead; }
    public string ActorId { get; }
    public string Describe() => $"lay {_kind} against {_foe}";
    public string Said(World w) => $"lay a ruse against {w.House(_foe)?.Name ?? "the enemy"}";
    public string? Refusal(CommandContext ctx) { var w = ctx.World; var me = w.Char(ActorId); return me?.Alive != true || me.Id != w.ProtagonistId ? "the order is the head's to give" : Ruses.LayRefusal(w, me.HouseId, _kind, _foe, _target, _blame, _lead) ?? ctx.PoolsOf(ActorId).Short(CostMap); }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.PoolsOf(ActorId).Spend(CostMap); Ruses.Lay(ctx.World, ctx.World.Char(ActorId)!.HouseId, _kind, _foe, _target, _blame, _lead); }
}

/// <summary>Give the word: a ruse that is ready is sprung now. It cannot be taken back.</summary>
public sealed class SpringRuseCommand : ICommand
{
    private readonly string _id; private readonly FleetSystem _fleets; public SpringRuseCommand(string actorId, string id, FleetSystem fleets) { ActorId = actorId; _id = id; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"spring {_id}";
    public string Said(World w) => "spring the ruse";
    public string? Refusal(CommandContext ctx) => ctx.World.ProtagonistId != ActorId || ctx.World.Char(ActorId)?.Alive != true ? "the word is the head's to give" : _fleets.RuseRefusal(ctx.World, Ruses.Of(ctx.World, _id));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => _fleets.Spring(ctx.World, Ruses.Of(ctx.World, _id)!);
}

/// <summary>Give a ruse up before it is sprung. What it cost is spent.</summary>
public sealed class DropRuseCommand : ICommand
{
    private readonly string _id; public DropRuseCommand(string actorId, string id) { ActorId = actorId; _id = id; }
    public string ActorId { get; }
    public string Describe() => $"drop {_id}";
    public string Said(World w) => "give the ruse up";
    public string? Refusal(CommandContext ctx) => ctx.World.ProtagonistId == ActorId && Ruses.Of(ctx.World, _id) is { Over: 0 } ? null : "there is no such ruse of yours";
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Ruses.End(ctx.World, Ruses.Of(ctx.World, _id)!, Ruses.Dropped);
}
