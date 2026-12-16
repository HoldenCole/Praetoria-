using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Marks a command as the Academy's own business: the only kind the bus will run while the cadet is at the Academy (docs/ACADEMY.md).</summary>
public interface IAcademyCommand : ICommand { }

/// <summary>Choose the subject to read this term. Free: a cadet's time is the Academy's, not the house's pools.</summary>
public sealed class ChooseStudyCommand : IAcademyCommand
{
    private readonly string _subject; private readonly AcademyCatalog _cat;
    public ChooseStudyCommand(string actorId, string subject, AcademyCatalog catalog) { ActorId = actorId; _subject = subject; _cat = catalog; }
    public string ActorId { get; }
    public string Describe() => $"read {_subject}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (!w.InAcademy || ActorId != w.ProtagonistId) return "not at the Academy";
        if (_cat.Subject(_subject) == null) return "no such subject";
        return w.Academy!.Focus == _subject ? "already so" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.World.Academy!.Focus = _subject; }
}

/// <summary>How much the Academy teaches: "full" (every lesson, for a first run) or "brief" (the state of the Reach, the houses and the cohort only).</summary>
public sealed class SetTutorialCommand : IAcademyCommand
{
    private readonly string _mode;
    public SetTutorialCommand(string actorId, string mode) { ActorId = actorId; _mode = mode; }
    public string ActorId { get; }
    public string Describe() => $"instruction: {_mode}";
    public bool CanExecute(CommandContext ctx) => ctx.World.Academy != null && ActorId == ctx.World.ProtagonistId && _mode is "full" or "brief";
    public void Execute(CommandContext ctx) { ctx.World.Academy!.Tutorial = _mode; }
}

/// <summary>Ask the commissioning board for a service: the Navy, the Administration or the Courts. Taken at passing out; the board chooses if the cadet does not.</summary>
public sealed class ChooseServiceCommand : IAcademyCommand
{
    private readonly string _track;
    public ChooseServiceCommand(string actorId, string track) { ActorId = actorId; _track = track; }
    public string ActorId { get; }
    public string Describe() => $"ask for {_track}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (!w.InAcademy || ActorId != w.ProtagonistId) return "not at the Academy";
        return AcademySystem.Tracks.Contains(_track) ? null : "no such service";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.World.Academy!.Service = _track; }
}

/// <summary>Name the Blue side's second for the war game (docs/ACADEMY.md, "The war game"): a cadet of the side, whose skill at the table
/// counts with the commander's, and who remembers standing second. Free, and open until the first engagement is fought.</summary>
public sealed class WarGameSecondCommand : IAcademyCommand
{
    private readonly string _cadet;
    public WarGameSecondCommand(string actorId, string cadetId) { ActorId = actorId; _cadet = cadetId; }
    public string ActorId { get; }
    public string Describe() => $"name {_cadet} second";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (!w.InAcademy || ActorId != w.ProtagonistId) return "not at the Academy";
        if (w.Academy!.Game is not { } g) return "the war game is not yet drawn";
        if (g.Rounds.Count > 0) return "the war game has begun: the second stands";
        if (!g.Blue.Contains(_cadet)) return "not of the Blue side";
        return g.Second == _cadet ? "already so" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.World.Academy!.Game!.Second = _cadet; }
}

/// <summary>How to prepare the Blue side in the second term: drill it in the evenings ("drill": the odds better in every engagement, at the
/// cost of marks), have the Red side's plan read ("plan": its orders known, if the umpires do not hear of it), or neither ("").</summary>
public sealed class WarGamePrepareCommand : IAcademyCommand
{
    private readonly string _prep;
    public WarGamePrepareCommand(string actorId, string prep) { ActorId = actorId; _prep = prep; }
    public string ActorId { get; }
    public string Describe() => _prep.Length == 0 ? "prepare nothing" : $"prepare: {_prep}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (!w.InAcademy || ActorId != w.ProtagonistId) return "not at the Academy";
        if (w.Academy!.Game is not { } g) return "the war game is not yet drawn";
        if (w.Academy.Term != AcademySystem.GameDrawnTerm || g.Readied) return "the side is prepared in the second term";
        if (_prep is not (AcademySystem.Drill or AcademySystem.ReadPlan or "")) return "no such preparation";
        return g.Prep == _prep ? "already so" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { ctx.World.Academy!.Game!.Prep = _prep; }
}

/// <summary>Order the next engagement of the war game: press the van, hold the reserve, or draw them on. It is fought at once, at the odds
/// the war game screen shows.</summary>
public sealed class WarGameOrderCommand : IAcademyCommand
{
    private readonly string _order;
    public WarGameOrderCommand(string actorId, string order) { ActorId = actorId; _order = order; }
    public string ActorId { get; }
    public string Describe() => AcademySystem.SayOrder(_order);
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; if (!w.InAcademy || ActorId != w.ProtagonistId) return "not at the Academy";
        if (w.Academy!.Game is not { } g) return "the war game is not yet drawn";
        if (g.Over) return $"the war game is over: the {(g.Result == "won" ? "Blue" : "Red")} side won it";
        if (!AcademySystem.Orders.Contains(_order)) return "no such order";
        if (AcademySystem.NextEngagement(w.Academy) == 0) return w.Academy.Term < AcademySystem.GameFoughtTerm ? "the war game is fought in the third term" : "this term's engagements are fought";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => AcademySystem.Engage(ctx.World, _order);
}
