using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Hire a free company for the house's war (docs/MILITARY.md, "Free companies"), or bid it away from the house that has it. The
/// first year is paid at once.</summary>
public sealed class HireFreeCompanyCommand : ICommand
{
    private readonly string _companyId; private readonly FreeCompanyCatalog _cat;
    public HireFreeCompanyCommand(string actorId, string companyId, FreeCompanyCatalog cat) { ActorId = actorId; _companyId = companyId; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"hire the free company {_companyId}";
    public string Said(World w) => $"hire {_cat.Def(_companyId)?.Name ?? _companyId}";
    public string? Refusal(CommandContext ctx) => FreeCompanySystem.HireRefusal(ctx.World, _cat, ctx.World.Char(ActorId), _companyId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var house = w.House(w.Char(ActorId)!.HouseId)!;
        FreeCompanySystem.Hire(w, _cat.Def(_companyId)!, w.FreeCompanies[_companyId], house);
    }
}

/// <summary>Hire a free company at peace for a term of years, to guard a system of the house's or one near it (docs/MILITARY.md, "Free
/// companies"; round 1, J-13). The first year is paid at once, at half as much again as in a war.</summary>
public sealed class HireFreeCompanyToGuardCommand : ICommand
{
    private readonly string _companyId, _systemId; private readonly int _years; private readonly FreeCompanyCatalog _cat; private readonly Systems.FleetRules? _rules;
    public HireFreeCompanyToGuardCommand(string actorId, string companyId, int years, string systemId, FreeCompanyCatalog cat, Systems.FleetRules? rules = null)
    { ActorId = actorId; _companyId = companyId; _years = years; _systemId = systemId; _cat = cat; _rules = rules; }
    public string ActorId { get; }
    public string Describe() => $"hire the free company {_companyId} to guard {_systemId} for {_years}";
    public string Said(World w) => $"hire {_cat.Def(_companyId)?.Name ?? _companyId} to guard {w.Galaxy?.System(_systemId)?.Name ?? _systemId} for {Counted.Years(_years)}";
    public string? Refusal(CommandContext ctx) => FreeCompanySystem.GuardRefusal(ctx.World, _cat, ctx.World.Char(ActorId), _companyId, _years, _systemId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var house = w.House(w.Char(ActorId)!.HouseId)!;
        FreeCompanySystem.HireToGuard(w, _cat.Def(_companyId)!, w.FreeCompanies[_companyId], house, _years, _systemId, _rules);
    }
}

/// <summary>Let a free company go before the peace: it takes no more pay and sails for its harbour. Nothing is owed and nothing is held
/// against the house.</summary>
public sealed class LetGoFreeCompanyCommand : ICommand
{
    private readonly string _companyId; private readonly FreeCompanyCatalog _cat;
    public LetGoFreeCompanyCommand(string actorId, string companyId, FreeCompanyCatalog cat) { ActorId = actorId; _companyId = companyId; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"let the free company {_companyId} go";
    public string Said(World w) => $"let {_cat.Def(_companyId)?.Name ?? _companyId} go";
    public string? Refusal(CommandContext ctx) => _cat.Def(_companyId) == null ? "no such company" : FreeCompanySystem.LetGoRefusal(ctx.World, ctx.World.Char(ActorId), _companyId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { var w = ctx.World; FreeCompanySystem.Leave(w, _cat.Def(_companyId)!, w.FreeCompanies[_companyId], "you let them go"); }
}
