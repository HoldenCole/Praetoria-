using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>How the house presses a siege it lays at the next turn of the year (docs/MILITARY.md, "Storm, starve or bribe"): starve it
/// (the blockade, the order a siege stands under), storm it, or buy its governor. Nothing is paid now: a storm's manpower and hulls, or a
/// bribe's purse, go when the year turns and the thing is tried. Given on the world's card or the fleet card; it may be changed until then.</summary>
public sealed class SiegeOrderCommand : ICommand
{
    private readonly string _holdingId, _way; private readonly FleetSystem _fleets;
    public SiegeOrderCommand(string actorId, string holdingId, string way, FleetSystem fleets) { ActorId = actorId; _holdingId = holdingId; _way = way; _fleets = fleets; }
    public string ActorId { get; }
    public string Describe() => $"siege of {_holdingId}: {_way}";
    public string Said(World w) => (_way == FleetSystem.Storm ? "storm " : _way == FleetSystem.Bribe ? "offer a purse to the governor of " : "starve ") + (w.Holding(_holdingId)?.Name ?? _holdingId);
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to give the order";
        return _fleets.SiegeOrderRefusal(w, w.Holding(_holdingId), actor.HouseId, _way);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var s = w.Sieges[_holdingId]; var h = w.Holding(_holdingId)!;
        s.Way = _way == FleetSystem.Starve ? "" : _way;
        w.Log(_way == FleetSystem.Storm ? $"Orders are given to storm {h.Name} when the year turns." : _way == FleetSystem.Bribe ? $"A purse is made up for the governor of {h.Name}, to go when the year turns." : $"The blockade of {h.Name} is to be kept, and the world starved.");
    }
}
