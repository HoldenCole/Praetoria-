using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Something done, from a window, about one of the things that stir of themselves (docs/STIRRINGS.md). The same deed is an answer to a report through the "deed" effect.</summary>
public sealed class DeedCommand : ICommand
{
    private readonly string _of, _act, _target;
    public DeedCommand(string actorId, string of, string act, string target = "") { ActorId = actorId; _of = of; _act = act; _target = target; }
    public string ActorId { get; }
    public string Describe() => $"{_of}: {_act}{(_target.Length > 0 ? " " + _target : "")}";
    public string Said(State.World w) => Deeds.Get(w, _of, _act, _target)?.Said is { Length: > 0 } s ? s : "see to it";
    public string? Refusal(CommandContext ctx) => ActorId != ctx.World.ProtagonistId ? "it is the head's to do" : Deeds.Refusal(ctx.World, _of, _act, _target);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Deeds.Do(ctx.World, _of, _act, _target);
}
