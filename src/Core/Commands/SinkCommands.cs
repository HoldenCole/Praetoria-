using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

// What a rich house can do with its coin late in the game (docs/WEALTH.md, "To spend on, late"; LateSinks; the persona loop, round 2, L-07).

/// <summary>Buy a world or a station of another house that would sell it (<see cref="LateSinks.ForSale"/>), at its asking price.</summary>
public sealed class BuyWorldCommand : ICommand
{
    private readonly string _holdingId; private readonly Economy? _eco; private readonly HoldingCatalog? _cat;
    public BuyWorldCommand(string actorId, string holdingId, Economy? eco, HoldingCatalog? cat) { ActorId = actorId; _holdingId = holdingId; _eco = eco; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"buy the world {_holdingId}";
    public string Said(World w) => $"Buy {w.Holding(_holdingId)?.Name ?? "a world"}";
    public string? Refusal(CommandContext ctx) => LateSinks.BuyRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Holding(_holdingId), _eco, _cat);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var mine = w.House(w.Char(ActorId)!.HouseId)!; var h = w.Holding(_holdingId)!; var seller = w.House(h.OwnerId)!;
        LateSinks.Buy(w, mine, seller, h, LateSinks.Price(w, h, _eco, _cat));
    }
}

/// <summary>Endow the Republic (or, under an Imperium, give to the throne) at one of three sizes (<see cref="LateSinks.Endowment"/>).</summary>
public sealed class EndowReachCommand : ICommand
{
    private readonly string _size; private readonly PolicyCatalog? _policies;
    public EndowReachCommand(string actorId, string size, PolicyCatalog? policies) { ActorId = actorId; _size = size; _policies = policies; }
    public string ActorId { get; }
    public string Describe() => $"endow the Reach: {_size}";
    public string Said(World w) => "Pay for " + LateSinks.EndowName(w, _size);
    public string? Refusal(CommandContext ctx) => LateSinks.EndowRefusal(ctx.World, ctx.World.Char(ActorId), _size, _policies);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.Endow(w, w.House(w.Char(ActorId)!.HouseId)!, _size, _policies); }
}

/// <summary>Lend the Senate a bond of the Reach in a crisis at home (<see cref="LateSinks.Crisis"/>).</summary>
public sealed class LendToSenateCommand : ICommand
{
    public LendToSenateCommand(string actorId) { ActorId = actorId; }
    public string ActorId { get; }
    public string Describe() => "lend to the Senate";
    public string Said(World w) => w.IsImperium ? "Lend to the throne" : "Lend to the Senate";
    public string? Refusal(CommandContext ctx) => LateSinks.LendRefusal(ctx.World, ctx.World.Char(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.Lend(w, w.House(w.Char(ActorId)!.HouseId)!); }
}

/// <summary>A great work of renewal on one of the house's worlds (<see cref="LateSinks.Renew"/>).</summary>
public sealed class RenewWorldCommand : ICommand
{
    private readonly string _holdingId;
    public RenewWorldCommand(string actorId, string holdingId) { ActorId = actorId; _holdingId = holdingId; }
    public string ActorId { get; }
    public string Describe() => $"renew the world {_holdingId}";
    public string Said(World w) => $"Renew {w.Holding(_holdingId)?.Name ?? "a world"}";
    public string? Refusal(CommandContext ctx) => LateSinks.RenewRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Holding(_holdingId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.Renew(w, w.House(w.Char(ActorId)!.HouseId)!, w.Holding(_holdingId)!); }
}

/// <summary>Found an institution in the house's name that one estate owes it to (<see cref="LateSinks.Found"/>).</summary>
public sealed class FoundInstitutionCommand : ICommand
{
    private readonly string _estateId; private readonly PolicyCatalog? _policies;
    public FoundInstitutionCommand(string actorId, string estateId, PolicyCatalog? policies) { ActorId = actorId; _estateId = estateId; _policies = policies; }
    public string ActorId { get; }
    public string Describe() => $"found the institution of {_estateId}";
    public string Said(World w) => "Found " + LateSinks.FoundationName(_estateId);
    public string? Refusal(CommandContext ctx) => LateSinks.FoundRefusal(ctx.World, ctx.World.Char(ActorId), _estateId, _policies);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.Found(w, w.House(w.Char(ActorId)!.HouseId)!, _estateId, _policies!); }
}

/// <summary>Raise a chain of beacons along a region's lanes (<see cref="LateSinks.RaiseBeacons"/>).</summary>
public sealed class RaiseBeaconsCommand : ICommand
{
    private readonly string _regionId;
    public RaiseBeaconsCommand(string actorId, string regionId) { ActorId = actorId; _regionId = regionId; }
    public string ActorId { get; }
    public string Describe() => $"raise beacons in {_regionId}";
    public string Said(World w) => $"Raise beacons along the lanes of {w.Galaxy?.Region(_regionId)?.Name ?? "a region"}";
    public string? Refusal(CommandContext ctx) => LateSinks.BeaconRefusal(ctx.World, ctx.World.Char(ActorId), _regionId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.RaiseBeacons(w, w.House(w.Char(ActorId)!.HouseId)!, _regionId); }
}

/// <summary>Build a hall of the house at the capital (<see cref="LateSinks.BuildHall"/>).</summary>
public sealed class BuildHallCommand : ICommand
{
    public BuildHallCommand(string actorId) { ActorId = actorId; }
    public string ActorId { get; }
    public string Describe() => "build a hall of the house";
    public string Said(World w) => "Build a hall of the house";
    public string? Refusal(CommandContext ctx) => LateSinks.HallRefusal(ctx.World, ctx.World.Char(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; LateSinks.BuildHall(w, w.House(w.Char(ActorId)!.HouseId)!); }
}

/// <summary>Insure the house's ventures with the underwriters of the Exchange (<see cref="Underwriters"/>; docs/ALIVE_PLAN.md, item 3):
/// the premium paid now, one treasury action.</summary>
public sealed class InsureVenturesCommand : ICommand
{
    private readonly Economy? _eco;
    public InsureVenturesCommand(string actorId, Economy? eco) { ActorId = actorId; _eco = eco; }
    public string ActorId { get; }
    public string Describe() => "insure the ventures";
    public string Said(World w) => "Insure the house's ventures";
    public string? Refusal(CommandContext ctx) => Underwriters.Refusal(ctx.World, ctx.World.Char(ActorId), _eco, ctx.PoolsOf(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(Underwriters.Cost);
        Underwriters.Write(ctx.World, _eco!, ctx.World.Char(ActorId)!);
    }
}
