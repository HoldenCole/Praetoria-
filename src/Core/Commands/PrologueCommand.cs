using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

/// <summary>The answer given in the last of a start's opening scenes (docs/EVENTS.md, "How you came here"): once, in the first year. What it
/// does is done, and its line is added to "How you came here" on the You window. Leaving the scenes unanswered is no command and does nothing.</summary>
public sealed class PrologueCommand : ICommand
{
    /// <summary>The world flag an answer sets, with its id after it: a later report may ask for it.</summary>
    public const string Flag = "came:";
    private readonly ContentDatabase _content; private readonly string _choice;
    public PrologueCommand(string actorId, ContentDatabase content, string choiceId) { ActorId = actorId; _content = content; _choice = choiceId; }
    public string ActorId { get; }
    public string Describe() => "how you came here: " + _choice;
    public string Said(World w) => "What you said before the first year";

    /// <summary>The scenes a new saga opens on, or none: a start that has them, in its first year, with nothing answered yet.</summary>
    public static IReadOnlyList<PrologueScene> Due(World w, ContentDatabase content) =>
        w.Turn > 1 || w.CameOf.Length == 0 || w.CameOf != w.ProtagonistId || w.WorldFlags.Any(f => f.StartsWith(Flag, StringComparison.Ordinal)) ? Array.Empty<PrologueScene>() : content.Prologue.Of(w.Start);

    /// <summary>Who is in a scene, for its words and its answers.</summary>
    public static EvalContext Context(World w, ContentDatabase content, PrologueScene s, Rng.IRng rng)
    {
        var b = new Binding(w.ProtagonistId); if (s.Who.Length > 0 && w.Char(s.Who) != null) b = b.With("who", s.Who);
        return new EvalContext(w, b, rng, content);
    }

    public bool CanExecute(CommandContext ctx) => ActorId == ctx.World.ProtagonistId && Due(ctx.World, _content).Any(s => s.Choices.Any(c => c.Id == _choice));
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var scene = Due(w, _content).First(s => s.Choices.Any(c => c.Id == _choice)); var choice = scene.Choices.First(c => c.Id == _choice);
        var ec = Context(w, _content, scene, ctx.Rng);
        foreach (var e in choice.Effects) e.Apply(ec);
        w.WorldFlags.Add(Flag + _choice);
        if (w.CameOf == w.ProtagonistId) w.Came += "\n\n" + TextRenderer.Substitute(choice.Came, ec);
    }
}
