using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

/// <summary>
/// Fill several empty posts at once (docs/HOUSEHOLD.md, "Posts a death empties"; the persona playtest, round 1, I-15): the orders the
/// "Fill the empty posts" box gathered, one for each post with the person chosen for it (Presentation.EmptyPosts.FillWith), given in one
/// confirmation. Each is the post's own order and is checked as it comes, in turn, so an agent or influence spent on the first is not
/// there for the last: one that can no longer be given is passed over and said, and the rest stand. Refused only when none can be given.
/// </summary>
public sealed class FillPostsCommand : ICommand
{
    private readonly IReadOnlyList<ICommand> _orders;
    public FillPostsCommand(string actorId, IReadOnlyList<ICommand> orders) { ActorId = actorId; _orders = orders; }
    public string ActorId { get; }
    public IReadOnlyList<ICommand> Orders => _orders;
    public string Describe() => $"fill posts: {string.Join("; ", _orders.Select(o => o.Describe()))}";
    public string Said(World w) => _orders.Count == 1 ? _orders[0].Said(w) : $"Fill {Counted.Of(_orders.Count, "empty post")}";

    public string? Refusal(CommandContext ctx)
    {
        if (_orders.Count == 0) return "nobody is named to any post";
        if (_orders.Any(o => o.ActorId != ActorId)) return "not yours to give";
        string? first = null;
        foreach (var o in _orders) { string? no = Why(o, ctx); if (no == null) return null; first ??= no; }
        return first;
    }
    /// <summary>Why one of the orders would be refused, in the order's own words.</summary>
    public static string? Why(ICommand o, CommandContext ctx) => o switch
    {
        DelegateCommand d => d.Refusal(ctx),
        AppointGovernorCommand g => g.Refusal(ctx),
        RetainerCommand r => r.Refusal(ctx),
        AssignAdmiralCommand a => a.Refusal(ctx),
        _ => o.CanExecute(ctx) ? null : "it cannot be given now"
    };
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    /// <summary>The posts given, and those passed over, as the orders went.</summary>
    public List<string> Given { get; } = new();
    public List<string> Passed { get; } = new();

    public void Execute(CommandContext ctx)
    {
        Given.Clear(); Passed.Clear();
        foreach (var o in _orders)
        {
            if (o.CanExecute(ctx)) { o.Execute(ctx); Given.Add(o.Said(ctx.World)); }
            else Passed.Add(o.Said(ctx.World));
        }
        if (Passed.Count > 0) ctx.World.Log($"Of the posts to fill, {Counted.Of(Passed.Count, "order")} could not be given: {string.Join("; ", Passed)}.");
    }
}
