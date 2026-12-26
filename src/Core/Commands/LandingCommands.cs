using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>What the head may order for a landing that waits (docs/GROUND.md, "A landing in the war").</summary>
public abstract class LandingCommand : ICommand
{
    protected readonly string LandingId; protected readonly FleetSystem Fleets;
    protected LandingCommand(string actorId, string landingId, FleetSystem fleets) { ActorId = actorId; LandingId = landingId; Fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"{GetType().Name} {LandingId}";
    public abstract string Said(World w);
    protected static string At(World w, string id) => FleetSystem.LandingOf(w, id)?.Place ?? "the world";
    protected virtual string? Why(World w, Landing l, Character me) => null;
    protected abstract void Do(World w, Landing l, Character me);
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var me = w.Char(ActorId); if (me?.Alive != true) return "no one to give the order"; if (me.Id != w.ProtagonistId) return "the order is the head's to give";
        var l = FleetSystem.LandingOf(w, LandingId); return Fleets.LandingRefusal(w, l, me.HouseId) ?? Why(w, l!, me);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { if (FleetSystem.LandingOf(ctx.World, LandingId) is { } l) Do(ctx.World, l, ctx.World.Char(ActorId)!); }
}

/// <summary>Name who leads the house's side of a landing.</summary>
public sealed class LandingLeaderCommand : LandingCommand
{
    private readonly string _who; public LandingLeaderCommand(string actorId, string landingId, string who, FleetSystem fleets) : base(actorId, landingId, fleets) => _who = who;
    public override string Said(World w) => $"have {w.Char(_who)?.Name ?? "them"} lead at {At(w, LandingId)}";
    protected override string? Why(World w, Landing l, Character me) => l.Leads[l.Mine] == _who ? "they lead it already" : FleetSystem.LandingLeaders(w, l, l.Mine).Any(c => c.Id == _who) ? null : "they cannot be sent";
    protected override void Do(World w, Landing l, Character me) => l.Leads[l.Mine] = _who;
}

/// <summary>Send surgeons ashore with the companies: more of those who fall are only hurt.</summary>
public sealed class LandingSurgeonsCommand : LandingCommand
{
    public LandingSurgeonsCommand(string actorId, string landingId, FleetSystem fleets) : base(actorId, landingId, fleets) { }
    public override string Said(World w) => $"send surgeons to {At(w, LandingId)}";
    protected override string? Why(World w, Landing l, Character me) => l.Edges.Contains("surgeons") ? "they are sent already" : w.House(me.HouseId) is { } h && h.Treasury.Credits < FleetSystem.SurgeonsCost ? $"they want {Money.Credits(FleetSystem.SurgeonsCost)}, and the treasury holds {Money.Held(h.Treasury)}" : null;
    protected override void Do(World w, Landing l, Character me) { w.House(me.HouseId)!.Treasury.Credits -= FleetSystem.SurgeonsCost; l.Edges.Add("surgeons"); }
}

/// <summary>Leave the landing to whoever has been named to lead it: it is fought at once.</summary>
public sealed class LeaveLandingCommand : LandingCommand
{
    public LeaveLandingCommand(string actorId, string landingId, FleetSystem fleets) : base(actorId, landingId, fleets) { }
    public override string Said(World w) => $"leave the landing at {At(w, LandingId)} to those who lead it";
    protected override void Do(World w, Landing l, Character me) => Fleets.LeaveLanding(w, l);
}

/// <summary>Call the house's own landing off: the companies go back aboard, and their manpower home.</summary>
public sealed class CallOffLandingCommand : LandingCommand
{
    public CallOffLandingCommand(string actorId, string landingId, FleetSystem fleets) : base(actorId, landingId, fleets) { }
    public override string Said(World w) => $"call off the landing at {At(w, LandingId)}";
    protected override string? Why(World w, Landing l, Character me) => l.Mine == 0 ? null : "they are the ones who are landing";
    protected override void Do(World w, Landing l, Character me) => Fleets.CallOffLanding(w, l);
}

/// <summary>The landing has been fought by hand, in the ground window: what came of it is written into the world.</summary>
public sealed class FoughtLandingCommand : LandingCommand
{
    private readonly GroundBattle _battle; public FoughtLandingCommand(string actorId, string landingId, GroundBattle battle, FleetSystem fleets) : base(actorId, landingId, fleets) => _battle = battle;
    public override string Said(World w) => $"fight for {At(w, LandingId)}";
    protected override string? Why(World w, Landing l, Character me) => _battle.Over && _battle.Id == "landing:" + l.Id ? null : "it is not fought out";
    protected override void Do(World w, Landing l, Character me) => Fleets.EndLanding(w, l, _battle);
}
