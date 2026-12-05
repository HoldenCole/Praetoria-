using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>The head plays a tactic in a battle joined this year (docs/MILITARY.md, "A battle in three rounds"): one round is fought, the
/// other admiral playing theirs. A round is final: the client sets it beyond the reach of Undo.</summary>
public sealed class PlayTacticCommand : ICommand
{
    private readonly string _battleId, _tactic; private readonly FleetSystem _fleets;
    public PlayTacticCommand(string actorId, string battleId, string tactic, FleetSystem fleets) { ActorId = actorId; _battleId = battleId; _tactic = tactic; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"play {_tactic} in {_battleId}";
    public string Said(World w) => $"play {BattleTactics.Card(_tactic).Favours} at {FleetSystem.Joined(w, _battleId)?.Place ?? "the battle"}";
    /// <summary>The round this command fought, once it has.</summary>
    public BattleRound? Round { get; private set; }

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (actor.Id != w.ProtagonistId) return "the order is the head's to give";
        if (FleetSystem.Joined(w, _battleId) is not { } b) return "there is no such battle joined";
        return _fleets.PlayRefusal(w, b, actor.HouseId, _tactic);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        if (FleetSystem.Joined(w, _battleId) is { } b) Round = _fleets.PlayRound(w, b, actor.HouseId, _tactic);
    }
}

/// <summary>"Leave it to the admiral": the rest of a battle joined this year is fought by the admirals, at once.</summary>
public sealed class LeaveToAdmiralCommand : ICommand
{
    private readonly string _battleId; private readonly FleetSystem _fleets;
    public LeaveToAdmiralCommand(string actorId, string battleId, FleetSystem fleets) { ActorId = actorId; _battleId = battleId; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"leave {_battleId} to the admiral";
    public string Said(World w) => $"leave the battle at {FleetSystem.Joined(w, _battleId)?.Place ?? "the battle"} to the admiral";

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (actor.Id != w.ProtagonistId) return "the order is the head's to give";
        if (FleetSystem.Joined(w, _battleId) is not { } b) return "there is no such battle joined";
        if (b.HandOf != actor.HouseId) return "it is not your battle to fight";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        if (FleetSystem.Joined(w, _battleId) is { } b) _fleets.LeaveToAdmiral(w, b);
    }
}
