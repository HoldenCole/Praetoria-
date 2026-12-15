using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

/// <summary>The head chooses what they want next, once their ambition is won: one of the three the You window offers
/// (<see cref="OwnAim.Offered"/>; the persona loop, round 2, B-21). The won ambition stays won in the record of the life; the new one
/// is reckoned from what is already held. Free, and RNG-free.</summary>
public sealed class NextAmbitionCommand : ICommand
{
    private readonly string _ambition;
    public NextAmbitionCommand(string actorId, string ambition) { ActorId = actorId; _ambition = ambition; }
    public string ActorId { get; }
    public string Describe() => $"next ambition: {_ambition}";
    public string Said(World w) => $"Set out {OwnAim.Wants(w, _ambition)}";

    /// <summary>Why the head may not choose it now, or null.</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (w.Protagonist is not { Alive: true } p || p.Id != ActorId) return "only the head of the house chooses this";
        if (OwnAim.WonIn(w, p, p.Ambition) == null) return "your ambition is not yet won";
        return OwnAim.Offered(w, p).Contains(_ambition) ? null : "that is not among what you may want next";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var p = w.Protagonist!; string was = p.Ambition;
        p.Ambition = _ambition; w.WorldCounters[OwnAim.FromKey(p, _ambition)] = w.Turn;   // what counts only from now (a war won) counts from this year
        Systems.LifeSystem.Note(w, p, "aim", $"Had what {Pronoun.He(p)} had wanted, and set out {OwnAim.Wants(w, _ambition).Replace("your ", Pronoun.His(p) + " ")}.");
        w.Log($"{p.Name}, {Pronoun.His(p)} ambition won ({Systems.AmbitionSystem.Wants(was, p)}), sets out {OwnAim.Wants(w, _ambition).Replace("your ", Pronoun.His(p) + " ")}.");
    }
}
