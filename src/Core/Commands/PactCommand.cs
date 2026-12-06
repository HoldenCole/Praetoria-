using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>
/// A defensive pact between houses (docs/MILITARY.md, "Pacts between houses"; Systems.HousePacts). <see cref="Offer"/>: make a pact with
/// a house whose head thinks well enough of you (the id is the house's), for <see cref="HousePacts.Influence"/> influence. <see cref="Join"/>
/// and <see cref="Refuse"/>: answer the call to arms when the house in pact with yours is attacked (the id is the pact's).
/// </summary>
public sealed class PactCommand : ICommand
{
    public const string Offer = "offer", Join = "join", Refuse = "refuse";
    private static readonly Dictionary<string, int> Cost = new() { [Pool.Influence] = HousePacts.Influence };
    private readonly string _what, _id;
    public PactCommand(string actorId, string what, string id) { ActorId = actorId; _what = what; _id = id; }
    public string ActorId { get; }
    public string Describe() => $"pact {_what} {_id}";
    public string Said(World w) => _what switch
    {
        Offer => $"make a pact with {w.House(_id)?.Name ?? "the house"}",
        Join => "keep the pact, and go to war",
        _ => "refuse the call, and break the pact"
    };

    private HousePact? Called(World w) => w.Pacts.FirstOrDefault(p => p.Id == _id && p.CallTurn > 0 && p.Stands(w.Turn));

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var me = w.Char(ActorId);
        if (me?.Alive != true) return "no one to act";
        if (_what == Offer) return HousePacts.OfferRefusal(w, me, w.House(_id), ctx.PoolsOf(ActorId));
        if (_what is not (Join or Refuse)) return "no such thing";
        if (Called(w) is not { } p || !p.Has(me.HouseId) || p.CallDefender == me.HouseId) return "no call to arms is waiting";
        if (w.House(me.HouseId) is not { } h || Economy.HeadOf(w, h)?.Id != me.Id) return "only the head of a house answers for it";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var me = w.Char(ActorId)!;
        if (_what == Offer)
        {
            ctx.PoolsOf(ActorId).Spend(Cost);
            HousePacts.Make(w, w.House(me.HouseId)!, w.House(_id)!);
            return;
        }
        var p = Called(w)!;
        if (_what == Join) HousePacts.Join(w, p, me.HouseId, p.CallAggressor, p.CallDefender);
        else HousePacts.Refuse(w, p, me.HouseId, p.CallDefender, p.CallAggressor);
    }
}
