using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

// Standing orders of a fleet (docs/MILITARY.md, "Hold and intercept"; the war gamer of round 1: "an order to hold a system or a choke point,
// or to intercept a host on its way").

/// <summary>Order a fleet to hold the system it lies in, or to stop holding it. A fleet that holds stops every enemy fleet that comes into
/// the system on its way somewhere else: that fleet is stopped there, and they fight as the year turns. A fleet over a world of its own
/// house holds it without the order; the order is for a gate, open space or another's world. Free; struck out by any order to sail.</summary>
public sealed class HoldFleetCommand : ICommand
{
    private readonly string _fleetId; private readonly bool _on;
    public HoldFleetCommand(string actorId, string fleetId, bool on = true) { ActorId = actorId; _fleetId = fleetId; _on = on; }
    public string ActorId { get; }
    public string Describe() => _on ? $"hold {_fleetId}" : $"stand down {_fleetId}";
    public string Said(World w) => (w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : _fleetId) + (_on ? " holds " + (w.Galaxy?.System(f?.SystemId ?? "")?.Name ?? "where it lies") : " stops holding");
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.IsAway) return "it is beyond the Reach";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (f.Moving) return "it is under way: give it a new course in Move, to hold where it comes";
        if (_on && f.Orders == "hold") return "it holds here already";
        if (!_on && f.Orders != "hold" && !f.Orders.StartsWith("intercept:", StringComparison.Ordinal)) return "it is not holding";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; string where = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId;
        f.Orders = _on ? "hold" : ""; FleetSystem.ClearPlans(f);   // a patrol ends with it (round 2, I-06)
        w.Log(_on ? $"{f.Name} held {where}: an enemy fleet that came into it was stopped there and must fight." : $"{f.Name} stopped holding {where}.");
    }
}

/// <summary>Let a fleet's fires down, or light them again (docs/UNLIT.md): it goes at half its pace, and what lives in the empty country goes by it. Free, and only where there
/// is a reason to: in the wilds, or bound for them. It lights them again by itself when it is out.</summary>
public sealed class GoDarkCommand : ICommand
{
    private readonly string _fleetId; private readonly bool _on; private readonly FleetRules _rules;
    public GoDarkCommand(string actorId, string fleetId, bool on, FleetRules rules) { ActorId = actorId; _fleetId = fleetId; _on = on; _rules = rules; }
    public string ActorId { get; }
    public string Describe() => (_on ? "dark " : "light ") + _fleetId;
    public string Said(World w) => (w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : _fleetId) + (_on ? " lets its fires down" : " lights its fires again");
    /// <summary>Whether the order has a place on a fleet's card at all.</summary>
    public static bool Fits(World w, Fleet f) => UnlitSystem.Of(w) != null && !f.IsAway && (f.Dark || NationSystem.Wild(w, f.SystemId) || (f.Moving && NationSystem.Wild(w, f.DestinationId)));
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid; if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        if (f.Dark == _on) return _on ? "its fires are down already" : "its fires are lit"; return _on && !Fits(w, f) ? "only in the empty country is there a reason to" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; f.Dark = _on; if (f.Moving) FleetSystem.Reckon(w, _rules, f);
        w.Log(_on ? $"{f.Name} let its fires down and went on at half its pace, with the lamps out." : $"{f.Name} lit its fires again.");
    }
}

/// <summary>Send a fleet to meet an enemy fleet on its way (docs/MILITARY.md, "Hold and intercept"): it sails to the first system on that
/// fleet's route it can reach no later than it does, and holds there, so that fleet is stopped and must fight. The Move drawer says where and
/// when they would meet. One treasury action, as any order to sail.</summary>
public sealed class InterceptFleetCommand : ICommand
{
    private readonly string _fleetId, _targetId; private readonly FleetRules _rules;
    public InterceptFleetCommand(string actorId, string fleetId, string targetFleetId, FleetRules rules) { ActorId = actorId; _fleetId = fleetId; _targetId = targetFleetId; _rules = rules; }
    public string ActorId { get; }
    public string Describe() => $"intercept {_targetId} with {_fleetId}";
    public string Said(World w) => $"send {(w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : _fleetId)} to meet {(w.Fleets.TryGetValue(_targetId, out var t) ? t.Name : _targetId)}";

    /// <summary>Whether the actor's house knows where the fleet is: the player's by its intelligence, any other house always.</summary>
    public static bool Known(World w, string houseId, Fleet target) =>
        houseId != w.Protagonist?.HouseId || (w.Intel.TryGetValue(target.Id, out var i) && i.Confidence > 0) || FleetSystem.Watched(w).Contains(target.SystemId);

    /// <summary>Where and when they would meet, or null.</summary>
    public FleetSystem.Meeting? Meeting(World w) => w.Fleets.TryGetValue(_fleetId, out var f) && w.Fleets.TryGetValue(_targetId, out var t) ? FleetSystem.MeetingWith(w, _rules, f, t) : null;

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true || w.Galaxy == null) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.IsAway) return "it is beyond the Reach";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (f.Moving) return "it is under way already: give it a new course in Move, to sail on and meet them when it comes there";
        if (FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;
        if (FleetSystem.Unfuelled(w, f.OwnerId) && FleetSystem.Burns(f)) return "the tanks are dry: helium-3 is bought on the Exchange, and no fleet of the house sails without it";
        if (f.Loyalty < _rules.LoyaltyRefuse && f.Company.Length == 0) return "the crews will not sail: loyalty " + f.Loyalty;
        if (!w.Fleets.TryGetValue(_targetId, out var t) || !Known(w, actor.HouseId, t)) return "no word of where that fleet is";
        if (!w.AtWar(t.OwnerId, f.OwnerId)) return $"you are not at war with {w.House(t.OwnerId)?.Name ?? t.OwnerId}";
        if (!t.Moving || t.IsAway) return $"{t.Name} is not under way: send the fleet to {w.Galaxy.System(t.SystemId)?.Name ?? t.SystemId} to fight it there";
        if (Meeting(w) == null) return $"it cannot reach any system on {t.Name}'s way before {t.Name} has passed it";
        return ctx.PoolsOf(ActorId).Short(new Dictionary<string, int> { [Pool.Treasury] = _rules.MovePoolCost });
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var t = w.Fleets[_targetId]; var m = Meeting(w)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Treasury] = _rules.MovePoolCost });
        f.Waypoints.Clear(); f.Errand = ""; FleetSystem.ClearPlans(f);
        if (m.SystemId == f.SystemId) f.Orders = "hold";
        else FleetSystem.SetCourse(w, f, m.SystemId, _rules, "intercept:" + t.Id);
        w.Log($"{f.Name} sailed to meet {t.Name} of {w.House(t.OwnerId)?.Name ?? t.OwnerId} at {m.Name}: there in {m.Ours.When}, before them ({m.Theirs.When}). It would hold there.");
    }
}

/// <summary>Take a supply ship on with a fleet, at a world, claim or station of the house's own (docs/MILITARY.md, "A refit away from home";
/// round 1, J-12): no hull of the line, it does not fight, but under way and out of supply the fleet's readiness falls half as fast, and the
/// fleet may be refitted where it lies, to <see cref="RefitFleetCommand.FieldReadiness"/>. Paid once from the treasury.</summary>
public sealed class FitTenderCommand : ICommand
{
    /// <summary>What a supply ship costs.</summary>
    public static Resources Price => new() { Materials = 10, Credits = 4, Manpower = 2 };
    private readonly string _fleetId;
    public FitTenderCommand(string actorId, string fleetId) { ActorId = actorId; _fleetId = fleetId; }
    public string ActorId { get; }
    public string Describe() => $"fit a supply ship to {_fleetId}";
    public string Said(World w) => $"give {(w.Fleets.TryGetValue(_fleetId, out var f) ? f.Name : _fleetId)} a supply ship";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.Fleets.TryGetValue(_fleetId, out var f) || f.OwnerId != actor.HouseId) return "not your fleet";
        if (f.Tender) return "it has a supply ship already";
        if (f.Company.Length > 0) return FreeCompanySystem.KeepsItsOwn;
        if (f.IsAway) return "it is beyond the Reach";
        if (f.Moving) return "it is under way: a supply ship joins a fleet in port";
        if (FleetSystem.LaidUpRefusal(f) is { } laid) return laid;
        if (!RefitFleetCommand.InPort(w, f)) return $"only at a world, claim or station of your own: {w.Galaxy?.System(f.SystemId)?.Name ?? "this system"} is not";
        var house = w.House(actor.HouseId); if (house == null) return "no house";
        return house.Treasury.CanAfford(Price) ? null : house.Treasury.Short(Price);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var f = w.Fleets[_fleetId]; var house = w.House(w.Char(ActorId)!.HouseId)!;
        house.Treasury.Spend(Price); house.Treasury.ClampNonCredit();
        f.Tender = true;
        w.Log($"{f.Name} took on a supply ship at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId}.");
    }
}
