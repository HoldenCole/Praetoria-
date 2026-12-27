using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>What the head's house takes at its gates on the Great Road (Systems.RoadSystem, docs/GREAT_ROAD.md): the light toll, the customary one or the heavy one. Set again after <see cref="RoadSystem.RateYears"/> years.</summary>
public sealed class RoadRateCommand : ICommand
{
    private readonly string _rate;
    public RoadRateCommand(string actorId, string rate) { ActorId = actorId; _rate = rate; }
    public string ActorId { get; }
    public string Describe() => $"road toll {(_rate.Length == 0 ? "customary" : _rate)}";
    public string Said(World w) => $"take the {(_rate.Length == 0 ? "customary" : _rate)} toll at the house's gates on the Great Road";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (RoadGates.Refusal(w, ActorId) is { } no) return no; string mine = w.Char(ActorId)!.HouseId;
        if (_rate is not (RoadSystem.Light or RoadSystem.Customary or RoadSystem.Heavy)) return "no such toll";
        if (RoadSystem.Rate(w, mine) == _rate) return "that is the toll it takes now";
        int next = w.Counter(RoadSystem.RateCounter + mine) + RoadSystem.RateYears;
        return w.Counter(RoadSystem.RateCounter + mine) > 0 && w.Turn < next ? $"the toll was set in year {next - RoadSystem.RateYears}, and can be set again in year {next}" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var h = w.House(w.Char(ActorId)!.HouseId)!; RoadSystem.Set(w, h.Id, _rate);
        w.Log($"{h.Name} {(_rate == RoadSystem.Heavy ? "put its gates on the Great Road at the heavy toll" : _rate == RoadSystem.Light ? "took the light toll at its gates on the Great Road" : "went back to the customary toll at its gates on the Great Road")}.");
    }
}

/// <summary>Bar the house's gates on the Great Road to another house, or open them to it again.</summary>
public sealed class RoadBarCommand : ICommand
{
    private static readonly Dictionary<string, int> Cost = new() { [Pool.Influence] = 1 };
    private readonly string _house; private readonly bool _shut;
    public RoadBarCommand(string actorId, string houseId, bool shut) { ActorId = actorId; _house = houseId; _shut = shut; }
    public string ActorId { get; }
    public string Describe() => $"road {(_shut ? "bar" : "open")} {_house}";
    public string Said(World w) => _shut ? $"bar the Great Road to {w.House(_house)?.Name ?? "the house"}" : $"open the Great Road to {w.House(_house)?.Name ?? "the house"}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (RoadGates.Refusal(w, ActorId) is { } no) return no; string mine = w.Char(ActorId)!.HouseId;
        if (w.House(_house) == null || _house == mine || World.Outsider(_house)) return "no such house";
        if (RoadSystem.Barred(w, mine, _house) == _shut) return _shut ? "it is barred to them already" : "it is open to them";
        if (_shut && w.AtWar(mine, _house)) return "you are at war: your gates are closed to them already";
        return !_shut || ctx.PoolsOf(ActorId).CanAfford(Cost) ? null : "it takes 1 influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        if (_shut) ctx.PoolsOf(ActorId).Spend(Cost); RoadSystem.Bar(ctx.World, ctx.World.Char(ActorId)!.HouseId, _house, _shut); RoadSystem.WriteFlags(ctx.World);
    }
}

internal static class RoadGates
{
    /// <summary>Why nobody of this house may order its gates on the Road, or null.</summary>
    public static string? Refusal(World w, string actorId)
    {
        if (w.Char(actorId) is not { Alive: true } me) return "no one to act";
        if (w.House(me.HouseId) is not { } h || Economy.HeadOf(w, h)?.Id != me.Id) return "only the head of a house orders its gates";
        return RoadSystem.Line(w).Any(s => RoadSystem.IsKey(w, s) && w.PlanetHolder(s) == h.Id) ? null : "your house holds no key on the Great Road";
    }
}
