using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Set a law to one of its options (GDD §6.1): you must hold the law's scope, the option must differ, the law must be off its
/// cooldown, and the influence must be there.</summary>
public sealed class EnactLawCommand : ICommand
{
    private readonly string _lawId, _optionId; private readonly PolicyCatalog _cat;
    public EnactLawCommand(string actorId, string lawId, string optionId, PolicyCatalog cat) { ActorId = actorId; _lawId = lawId; _optionId = optionId; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"enact {_lawId} = {_optionId}";
    /// <summary>By the law's own name and the option's (round 4, the veteran, I3: the Undo said the law's id and the option's, not their names).</summary>
    public string Said(World w) => _cat.Law(_lawId) is { } law ? $"set {law.Name} to {law.Option(_optionId)?.Name ?? _optionId.Replace('_', ' ')}" : Describe();
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        var law = _cat.Law(_lawId); if (law == null) return "no such law";
        if (law.Option(_optionId) == null) return "no such option";
        if (!PolicySystem.HoldsScope(w, house.Id, law.Scope)) return $"only {PolicySystem.ScopeName(law.Scope)} may set this";
        if (PolicySystem.OptionId(w, _cat, house.Id, _lawId) == _optionId) return "already the law";
        if (PolicySystem.OnCooldown(w, house.Id, _lawId)) return $"changed too lately: {Counted.MoreYears(w.Counter($"law_cd:{house.Id}:{_lawId}") - w.Turn)}";
        if (law.Option(_optionId)!.Legitimacy is > 0 and var asks && house.Legitimacy < asks) return $"needs {asks} legitimacy, and the house has {house.Legitimacy}";
        int cost = LawLife.CostOf(w, _cat, house.Id, law);
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = cost }) ? null : $"needs {cost} influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var law = _cat.Law(_lawId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = LawLife.CostOf(w, _cat, actor.HouseId, law) });
        w.Log($"{w.House(actor.HouseId)?.Name} set {law.Name.ToLowerInvariant()}: {law.Option(_optionId)!.Name.ToLowerInvariant()}.");
        PolicySystem.Enact(w, _cat, actor.HouseId, _lawId, _optionId);
    }
}

/// <summary>Answer an estate that defies a law of the house (docs/LAW_AND_OFFICE.md): force it, bargain, or strike the law.</summary>
public sealed class AnswerDefianceCommand : ICommand
{
    private readonly string _lawId, _how; private readonly PolicyCatalog _cat;
    public AnswerDefianceCommand(string actorId, string lawId, string how, PolicyCatalog cat) { ActorId = actorId; _lawId = lawId; _how = how; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"answer the defiance of {_lawId}: {_how}";
    public string Said(World w) => _cat.Law(_lawId) is { } law ? (_how switch { LawLife.Force => "forced ", LawLife.Bargain => "bargained over ", _ => "struck down " }) + law.Name : Describe();
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (LawLife.AnswerRefusal(w, _cat, house.Id, _lawId, _how) is { } no) return no;
        return _how == LawLife.Force && !ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = LawLife.ForceInfluence }) ? $"needs {LawLife.ForceInfluence} influence" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        if (_how == LawLife.Force) ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = LawLife.ForceInfluence });
        LawLife.Answer(ctx.World, _cat, ctx.World.Char(ActorId)!.HouseId, _lawId, _how);
    }
}

/// <summary>Break an Act of the Senate on the house's own worlds and in its own dealings, or go back to keeping it (docs/LAW_AND_OFFICE.md).
/// It costs nothing to do: the price is the chance of being found.</summary>
public sealed class BreakActCommand : ICommand
{
    private readonly string _lawId; private readonly bool _breaking; private readonly PolicyCatalog _cat;
    public BreakActCommand(string actorId, string lawId, bool breaking, PolicyCatalog cat) { ActorId = actorId; _lawId = lawId; _breaking = breaking; _cat = cat; }
    public string ActorId { get; }
    public string Describe() => $"{(_breaking ? "break" : "keep")} the Act {_lawId}";
    public string Said(World w) => _cat.Law(_lawId) is { } law ? (_breaking ? "set the house to break " : "set the house to keep ") + SenateActs.InASentence(law.Name) : Describe();
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (LawLife.Breaks(w, house.Id, _lawId) == _breaking) return _breaking ? "your house breaks it already" : "your house keeps it already";
        if (_breaking && Economy.HeadOf(w, house)?.Id != actor.Id) return "only the head of the house may decide it";
        return _breaking ? LawLife.BreakRefusal(w, _cat, house.Id, _lawId) : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => LawLife.SetBreaking(ctx.World, ctx.World.Char(ActorId)!.HouseId, _lawId, _breaking);
}
