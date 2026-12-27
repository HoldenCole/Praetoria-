using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Something done about blood between houses (docs/FEUD.md). As the house that is owed: call the one to blame out (in person, or
/// by a champion of the house), ask the price, or let it lie. As the house that owes: offer the price. And the answers to what another
/// house has asked: pay or refuse a price demanded, take or spurn a price offered, fight or decline when called out. A knife is the
/// ordinary <see cref="AssassinateCommand"/>; the debt is settled by who dies.</summary>
public sealed class FeudCommand : ICommand
{
    public const string Challenge = "challenge", Demand = "demand", Offer = "offer", LetLie = "let_lie", Pay = "pay", Refuse = "refuse", Take = "take", Spurn = "spurn", Fight = "fight", Decline = "decline";
    public static readonly string[] Kinds = { Challenge, Demand, Offer, LetLie, Pay, Refuse, Take, Spurn, Fight, Decline };
    private readonly string _feudId, _what, _championId;
    public FeudCommand(string actorId, string feudId, string what, string championId = "") { ActorId = actorId; _feudId = feudId; _what = what; _championId = championId; }
    public string ActorId { get; }
    public string Describe() => $"{_what} over {_feudId}{(_championId.Length > 0 ? " by " + _championId : "")}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var champion = _championId.Length > 0 ? w.Char(_championId) : null;
        if (_championId.Length > 0 && champion == null) return "no such person";
        return FeudSystem.ActRefusal(w, w.Char(ActorId), w.Feuds.FirstOrDefault(f => f.Id == _feudId), _what, champion);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        FeudSystem.Act(w, w.Char(ActorId)!, w.Feuds.First(f => f.Id == _feudId), _what, _championId.Length > 0 ? w.Char(_championId) : null, ctx.Rng);
    }
}

/// <summary>What the head says to somebody who has called them out (DuelCalls): meet them, send somebody of the house, ask what would mend it, or say no.</summary>
public sealed class AnswerCallCommand : ICommand
{
    public const string Meet = "meet", Champion = "champion", Amends = "amends", No = "no";
    private readonly string _how;
    public AnswerCallCommand(string actorId, string how) { ActorId = actorId; _how = how; }
    public string ActorId { get; }
    public string Describe() => "answer the call: " + _how;
    public string Said(World w) => _how switch { Meet => "Take the field", Champion => "Send somebody to the field in your place", Amends => "Ask what would mend it", _ => "Refuse the field" };
    public string? Refusal(CommandContext ctx) => ctx.World.ProtagonistId != ActorId ? "no one to answer" : DuelCalls.AnswerRefusal(ctx.World, _how);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => DuelCalls.Answer(ctx.World, _how);
}

/// <summary>The head calls another house's head out with a war hanging on it (DuelCalls.Throw): to end a war, or to have one out before it begins.</summary>
public sealed class GloveCommand : ICommand
{
    private readonly string _foeId;
    public GloveCommand(string actorId, string foeId) { ActorId = actorId; _foeId = foeId; }
    public string ActorId { get; }
    public string Describe() => "throw down a glove to " + _foeId;
    public string Said(World w) => $"call {w.Char(_foeId)?.Name} out, with a war on it";
    public string? Refusal(CommandContext ctx) => ctx.World.ProtagonistId != ActorId ? "only the head of a house can" : DuelCalls.GloveRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Char(_foeId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => DuelCalls.Throw(ctx.World, ctx.World.Char(ActorId)!, ctx.World.Char(_foeId)!);
}

/// <summary>A duel the head has fought with their own hand (DuelCalls.Settle). Final: nobody takes back a blow.</summary>
public sealed class FoughtDuelCommand : ICommand
{
    private readonly string _key; private readonly DuelFight _fight;
    public FoughtDuelCommand(string actorId, string key, DuelFight fight) { ActorId = actorId; _key = key; _fight = fight; }
    public string ActorId { get; }
    public string Describe() => "fought " + _key;
    public string Said(World w) => _key.StartsWith("bout:", StringComparison.Ordinal) ? $"Cross blades with {DuelCalls.Foe(w, _key)?.Name}" : $"Fight {DuelCalls.Foe(w, _key)?.Name}";
    public string? Refusal(CommandContext ctx) => !_fight.Over ? "it is not over" : ctx.World.ProtagonistId != ActorId || DuelCalls.Foe(ctx.World, _key) == null ? "there is nobody to fight" : _key.StartsWith("bout:", StringComparison.Ordinal) ? DuelCalls.BoutRefusal(ctx.World, ctx.World.Protagonist, DuelCalls.Foe(ctx.World, _key)) : null;
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => DuelCalls.Settle(ctx.World, _key, _fight);
}
