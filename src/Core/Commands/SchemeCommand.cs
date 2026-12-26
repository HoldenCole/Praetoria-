using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// A scheme against a person (docs/LIFE.md, "Schemes"; Systems.SchemeSystem). <see cref="Start"/>: set agents on someone of another house
/// (the id is theirs, the kind one of <see cref="SchemeSystem.Kinds"/>), for <see cref="SchemeSystem.AgentCost"/> agent. <see cref="Abandon"/>:
/// call the agents off a scheme of yours (the id is the scheme's). <see cref="CallIn"/>: call in a hold you won (the id is the scheme's).
/// <see cref="Guard"/>: keep an agent home this year to guard the house (no id; the persona playtest, round 2, E-01). <see cref="Answer"/>:
/// answer a scheme of another house found against yours (the id is the <see cref="SchemeFound"/>'s, the kind one of
/// <see cref="SchemeSystem.Answers"/>; E-04).
/// </summary>
public sealed class SchemeCommand : ICommand
{
    public const string Start = "start", Abandon = "abandon", CallIn = "call_in", Guard = "guard", Answer = "answer";
    private const string GuardSaid = " kept home this year:";
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = SchemeSystem.AgentCost };
    private readonly string _what, _id, _kind;
    public SchemeCommand(string actorId, string what, string id, string kind = "") { ActorId = actorId; _what = what; _id = id; _kind = kind; }
    public string ActorId { get; }
    public string Describe() => $"scheme {_what} {_id} {_kind}".TrimEnd();
    public string Said(World w) => _what switch
    {
        Start => $"{SchemeSystem.Name(_kind)}: {w.Char(_id)?.Name ?? _id}",
        Abandon => $"Call off the scheme against {w.Char(w.Schemes.FirstOrDefault(s => s.Id == _id)?.TargetId ?? "")?.Name ?? "them"}",
        Guard => "Keep an agent home to guard the house",
        Answer => _kind switch
        {
            SchemeSystem.Expose => "Expose the scheme in the Senate",
            SchemeSystem.Buy => "Buy the witness",
            SchemeSystem.InKind => "Answer in kind",
            _ => "Let it be known you know"
        },
        _ => $"Call in the hold over {w.Char(w.Schemes.FirstOrDefault(s => s.Id == _id)?.TargetId ?? "")?.Name ?? "them"}"
    };

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to act";
        switch (_what)
        {
            case Start:
                return SchemeSystem.StartRefusal(w, actor, w.Char(_id), _kind) ?? ctx.PoolsOf(ActorId).Short(CostMap);
            case Abandon:
                return w.Schemes.FirstOrDefault(s => s.Id == _id) is { Held: false } a && a.OwnerId == ActorId ? null : "no such scheme of yours";
            case CallIn:
                return w.Schemes.FirstOrDefault(s => s.Id == _id) is { Held: true } h && h.OwnerId == ActorId ? null : "you hold nobody by it";
            case Guard:
                return SchemeSystem.GuardOf(w, actor.HouseId) >= SchemeSystem.GuardMost ? $"{SchemeSystem.GuardMost} agents are kept home already" : ctx.PoolsOf(ActorId).Short(CostMap);
            case Answer:
                return SchemeSystem.AnswerRefusal(w, actor, SchemeSystem.Waiting(w, _id), _kind, ctx.PoolsOf(ActorId));
            default: return "no such thing";
        }
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        switch (_what)
        {
            case Start:
                ctx.PoolsOf(ActorId).Spend(CostMap);
                var t = w.Char(_id)!; SchemeSystem.Start(w, actor, t, _kind);
                break;
            case Abandon:
                w.Schemes.RemoveAll(s => s.Id == _id);
                break;
            case CallIn:
                if (w.Schemes.FirstOrDefault(s => s.Id == _id) is { } h) SchemeSystem.CallIn(w, h);
                break;
            case Guard:
                ctx.PoolsOf(ActorId).Spend(CostMap); SchemeSystem.KeepGuard(w, actor.HouseId);
                // one line for the year's guard, however many are kept home one at a time (round 4, the veteran, R3: two lines of it)
                w.News.RemoveAll(n => n.Seq > w.NewsFrom && n.Text.Contains(GuardSaid, StringComparison.Ordinal));
                w.Tell("info", $"{Counted.Agents(SchemeSystem.GuardOf(w, actor.HouseId))}{GuardSaid} a scheme against your house works {SchemeSystem.GuardWorks * SchemeSystem.GuardOf(w, actor.HouseId)} in 100 less often, and is found out the oftener", "houses", "");
                break;
            case Answer:
                if (SchemeSystem.Waiting(w, _id) is { } f) SchemeSystem.AnswerFound(w, actor, f, _kind, ctx.PoolsOf(ActorId));
                break;

        }
    }
}

/// <summary>An answer to what the agents of a scheme have written home (Systems.SchemeSteps).</summary>
public sealed class AnswerAgentCommand : ICommand
{
    private readonly string _id, _way;
    public AnswerAgentCommand(string actorId, string id, string way) { ActorId = actorId; _id = id; _way = way; }
    public string ActorId { get; }
    public string Describe() => $"answer the agents of {_id}: {_way}";
    public string Said(World w) => "Answer your agent";
    public string? Refusal(CommandContext ctx) => ctx.World.ProtagonistId != ActorId ? "no one to answer" : SchemeSteps.Refusal(ctx.World, _id, _way);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => SchemeSteps.Answer(ctx.World, _id, _way);
}
