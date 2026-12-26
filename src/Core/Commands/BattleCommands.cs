using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>The head plays a tactic in a battle joined this year (docs/MILITARY.md, "A battle in three rounds"): one round is fought, the
/// other admiral playing theirs. A round is final: the client sets it beyond the reach of Undo.</summary>
public sealed class PlayTacticCommand : ICommand
{
    private readonly string _battleId, _tactic, _aim; private readonly bool _send; private readonly IReadOnlyList<string> _orders; private readonly int _flag; private readonly FleetSystem _fleets;
    public PlayTacticCommand(string actorId, string battleId, string tactic, FleetSystem fleets, string aim = "", bool send = false, IReadOnlyList<string>? orders = null, int flag = -1) { ActorId = actorId; _battleId = battleId; _tactic = tactic; _fleets = fleets; _aim = aim; _send = send; _orders = orders ?? Array.Empty<string>(); _flag = flag; }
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
        return _fleets.PlayRefusal(w, b, actor.HouseId, _tactic) ?? FleetSystem.AimRefusal(w, b.Other(actor.HouseId), _aim) ?? (_send && b.Side(actor.HouseId).Reserve != LineOut.Held ? "there is no reserve to send in" : null)
            ?? FleetSystem.OrdersRefusal(b, actor.HouseId, _orders, _flag);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        if (FleetSystem.Joined(w, _battleId) is { } b) Round = _fleets.PlayRound(w, b, actor.HouseId, _tactic, _aim, _send, _orders, _flag);
    }
}

/// <summary>The line drawn up before the first shot of a joined battle: a third of it kept back, or all of it forward (docs/MILITARY.md, "The
/// reserve, the target and the ground"). Nothing is fought by it, and it may be changed until a card is played.</summary>
public sealed class DrawUpCommand : ICommand
{
    private readonly string _battleId; private readonly bool _hold; private readonly FleetSystem _fleets;
    public DrawUpCommand(string actorId, string battleId, bool hold, FleetSystem fleets) { ActorId = actorId; _battleId = battleId; _hold = hold; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"draw up {_battleId}{(_hold ? " with a reserve" : "")}";
    public string Said(World w) => (_hold ? "keep a third of the line back at " : "put the whole line forward at ") + (FleetSystem.Joined(w, _battleId)?.Place ?? "the battle");

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (actor.Id != w.ProtagonistId) return "the order is the head's to give";
        if (FleetSystem.Joined(w, _battleId) is not { } b) return "there is no such battle joined";
        return _fleets.ReserveRefusal(w, b, actor.HouseId);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; if (FleetSystem.Joined(w, _battleId) is { } b) _fleets.DrawUp(w, b, w.Char(ActorId)!.HouseId, _hold); }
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

/// <summary>A battle the head has fought ship by ship (docs/MILITARY.md, "The fleet in hand") is settled: what was lost, taken and burnt there is so. It is final, as a round is.</summary>
public sealed class FoughtBattleCommand : ICommand
{
    private readonly SkyFight _fight; private readonly FleetSystem _fleets;
    public FoughtBattleCommand(string actorId, SkyFight fight, FleetSystem fleets) { ActorId = actorId; _fight = fight; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"fought {_fight.Id}";
    public string Said(World w) => $"fight the battle at {_fight.Place}";
    public BattleReport? Report { get; private set; }
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to give the order"; if (actor.Id != w.ProtagonistId) return "the order is the head's to give";
        if (FleetSystem.Joined(w, _fight.Id) is not { } b) return "there is no such battle joined"; return _fleets.FightRefusal(w, b, actor.HouseId) ?? (_fight.Over ? null : "it is not over");
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { if (FleetSystem.Joined(ctx.World, _fight.Id) is { } b) Report = _fleets.EndFight(ctx.World, b, _fight); }
}
