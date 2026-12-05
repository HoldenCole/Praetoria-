using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>The house that moved a war beyond the Reach in the Senate says its say on the peace moved to end it, before the vote
/// (docs/BEYOND.md, "The mover's say in the peace"): support it, ask to keep what it took, ask the tribute, or speak against it.
/// Free: it is the house's word in the chamber. Said once a peace.</summary>
public sealed class PeaceSayCommand : ICommand
{
    private readonly string _motionId, _say; private readonly NationCatalog _nations;
    public PeaceSayCommand(string actorId, string motionId, string say, NationCatalog nations) { ActorId = actorId; _motionId = motionId; _say = say; _nations = nations; }
    public string ActorId { get; }
    public string Describe() => $"say on {_motionId}: {_say}";
    public string Said(World w) => (_say switch { SenatePeace.Support => "speak for", SenatePeace.Keep => "ask to keep what you took in", SenatePeace.Tribute => "ask the tribute of", _ => "speak against" })
        + " the peace with " + (_nations.Def(w.Motions.FirstOrDefault(m => m.Id == _motionId)?.TargetId ?? "")?.Name ?? "the nation");
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true) return "no one to speak";
        return SenatePeace.Refusal(w, _nations, w.Motions.FirstOrDefault(m => m.Id == _motionId), actor.HouseId, _say);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var m = w.Motions.First(x => x.Id == _motionId);
        SenatePeace.Say(w, _nations, m, w.Char(ActorId)!.HouseId, _say);
    }
}
