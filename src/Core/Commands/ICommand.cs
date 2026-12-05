using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

/// <summary>
/// A player/AI intent that mutates State (BuildSpec §7 "Command pattern"). ALL state mutation
/// flows through commands so the player and NPC houses share one interface — which gives replay,
/// testability, deterministic AI, and (later) undo. A command knows who is acting, whether it can
/// currently act (pools/requirements), and how to apply itself.
/// </summary>
public interface ICommand
{
    /// <summary>The acting character id (the protagonist, or an NPC house's actor).</summary>
    string ActorId { get; }

    /// <summary>Human/debug description of the intent (also the replay-log line).</summary>
    string Describe();

    /// <summary>What it does in the player's words, with the names of things where the replay log has ids: what the Undo button says it
    /// would take back (docs/PERSONA_PLAYTEST.md, A5). Said before it is done. A command that does not say it otherwise is said by
    /// <see cref="Describe"/>, whose ids the client names where it can.</summary>
    string Said(World w) => Describe();

    /// <summary>True if the intent is legal right now: requirements met and pools affordable.
    /// Must not mutate State.</summary>
    bool CanExecute(CommandContext ctx);

    /// <summary>Apply the intent. Deterministic given State + RNG. Callers should check
    /// <see cref="CanExecute"/> first (the executor does).</summary>
    void Execute(CommandContext ctx);
}
