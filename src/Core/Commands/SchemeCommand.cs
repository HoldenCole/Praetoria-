using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// A scheme against a person (docs/LIFE.md, "Schemes"; Systems.SchemeSystem). <see cref="Start"/>: set agents on someone of another house
/// (the id is theirs, the kind one of <see cref="SchemeSystem.Kinds"/>), for <see cref="SchemeSystem.AgentCost"/> agent. <see cref="Abandon"/>:
/// call the agents off a scheme of yours (the id is the scheme's). <see cref="CallIn"/>: call in a hold you won (the id is the scheme's).
/// </summary>
public sealed class SchemeCommand : ICommand
{
    public const string Start = "start", Abandon = "abandon", CallIn = "call_in";
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = SchemeSystem.AgentCost };
    private readonly string _what, _id, _kind;
    public SchemeCommand(string actorId, string what, string id, string kind = "") { ActorId = actorId; _what = what; _id = id; _kind = kind; }
    public string ActorId { get; }
    public string Describe() => $"scheme {_what} {_id} {_kind}".TrimEnd();
    public string Said(World w) => _what switch
    {
        Start => $"{SchemeSystem.Name(_kind)}: {w.Char(_id)?.Name ?? _id}",
        Abandon => $"Call off the scheme against {w.Char(w.Schemes.FirstOrDefault(s => s.Id == _id)?.TargetId ?? "")?.Name ?? "them"}",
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
        }
    }
}
