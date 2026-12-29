using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Buy a good on the Reach's exchanges (docs/ECONOMY_MARKET.md stage A): credits for units at the market's price, the house's
/// spread, the tariff, and the order's own weight. No pool point: a purser's errand, not a decree.</summary>
public sealed class BuyGoodCommand : ICommand
{
    private readonly string _good; private readonly int _units; private readonly TradeRules _trade;
    public BuyGoodCommand(string actorId, string good, int units, TradeRules trade) { ActorId = actorId; _good = good; _units = Math.Max(1, units); _trade = trade; }
    public string ActorId { get; }
    public string Describe() => $"buy {_units} {Resource.Label(_good)}";
    /// <summary>In the player's words, with the price the plate showed and the treasury is charged, to the single credit (round 1, K-09:
    /// "one price, the price charged"): said before it is done, so it is this order's own price.</summary>
    public string Said(World w) => Quote(w) is { Refusal: null } q ? $"buy {_units} {Resource.Label(_good)} for {Money.Exact(q.Exact)} credits" : Describe();
    private string? HouseOf(World w) => w.Char(ActorId) is { Alive: true } c ? c.HouseId : null;
    public TradeQuote Quote(World w) => HouseOf(w) is { } h ? MarketSystem.QuoteBuy(w, _trade, h, _good, _units) : new TradeQuote(0, 0, "no house");
    public int Cost(World w) => Quote(w).Credits;
    public string? Refusal(CommandContext ctx) => Quote(ctx.World).Refusal;
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { MarketSystem.Buy(ctx.World, _trade, HouseOf(ctx.World)!, _good, _units); }
}

/// <summary>Sell a good on the Reach's exchanges: units for credits, less the spread and the order's own weight.</summary>
public sealed class SellGoodCommand : ICommand
{
    private readonly string _good; private readonly int _units; private readonly TradeRules _trade;
    public SellGoodCommand(string actorId, string good, int units, TradeRules trade) { ActorId = actorId; _good = good; _units = Math.Max(1, units); _trade = trade; }
    public string ActorId { get; }
    public string Describe() => $"sell {_units} {Resource.Label(_good)}";
    /// <summary>In the player's words, with what the sale fetches to the single credit (K-09).</summary>
    public string Said(World w) => Quote(w) is { Refusal: null } q ? $"sell {_units} {Resource.Label(_good)} for {Money.Exact(q.Exact)} credits" : Describe();
    private string? HouseOf(World w) => w.Char(ActorId) is { Alive: true } c ? c.HouseId : null;
    public TradeQuote Quote(World w) => HouseOf(w) is { } h ? MarketSystem.QuoteSell(w, _trade, h, _good, _units) : new TradeQuote(0, 0, "no house");
    public string? Refusal(CommandContext ctx) => Quote(ctx.World).Refusal;
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) { MarketSystem.Sell(ctx.World, _trade, HouseOf(ctx.World)!, _good, _units); }
}

/// <summary>Hire out men the house holds, now (the persona loop, round 2, K-09: "I would still like to choose to sell before the cap"): the
/// brokers pay the hire price (<see cref="HireOut"/>), which falls as more men are on their hands across the Reach.</summary>
public sealed class HireOutMenCommand : ICommand
{
    private readonly int _units; private readonly TradeRules _trade;
    public HireOutMenCommand(string actorId, int units, TradeRules trade) { ActorId = actorId; _units = Math.Max(1, units); _trade = trade; }
    public string ActorId { get; }
    public string Describe() => $"hire out {HireOut.Men(_units)}";
    /// <summary>In the player's words, with what the brokers pay to the single credit.</summary>
    public string Said(World w) => Refusal(w) == null ? $"hire out {HireOut.Men(_units)} for {Money.Exact(Fetch(w))} credits" : Describe();
    private House? HouseOf(World w) => w.Char(ActorId) is { Alive: true } c ? w.House(c.HouseId) : null;
    public long Fetch(World w) => HireOut.FetchExact(w, _trade.Market, _units);
    public string? Refusal(World w) => HireOut.Refusal(w, HouseOf(w), _units);
    public string? Refusal(CommandContext ctx) => Refusal(ctx.World);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => HireOut.Hire(ctx.World, HouseOf(ctx.World)!, _trade.Market, _units);
}

/// <summary>Buy, in one click, the goods a thing needs and the house lacks (docs/QOL_PLAYTEST.md 20: "buy the shortfall on a plate locked
/// for want of goods"): one order a good on the Exchange, at the price the house pays. Refused when a good cannot be had, or the treasury
/// could not then pay the credits the thing costs as well.</summary>
public sealed class BuyShortfallCommand : ICommand
{
    private readonly Resources _cost; private readonly TradeRules _trade;
    public BuyShortfallCommand(string actorId, Resources cost, TradeRules trade) { ActorId = actorId; _cost = cost.Clone(); _trade = trade; }
    public string ActorId { get; }
    public string Describe() => "buy the shortfall";
    private string? HouseOf(World w) => w.Char(ActorId) is { Alive: true } c ? c.HouseId : null;
    public ShortfallQuote Quote(World w) => HouseOf(w) is { } h ? Shortfall.Quote(w, _trade, h, _cost) : new ShortfallQuote(new Resources(), 0, "no house");
    public string? Refusal(CommandContext ctx) => Quote(ctx.World).Refusal;
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => Shortfall.Buy(ctx.World, _trade, HouseOf(ctx.World)!, _cost);
}

/// <summary>Give, change or take away (units 0) a standing order: so many units of a good bought or sold every year at the turn of the
/// year (docs/ECONOMY_MARKET.md, "Standing orders").</summary>
public sealed class StandingOrderCommand : ICommand
{
    private readonly string _good; private readonly bool _sell, _forBuilds; private readonly int _units; private readonly TradeRules _trade;
    /// <param name="forBuilds">Buy what the building sites will want, up to <paramref name="units"/> (<see cref="StandingOrder.ForBuilds"/>).</param>
    public StandingOrderCommand(string actorId, string good, bool sell, int units, TradeRules trade, bool forBuilds = false) { ActorId = actorId; _good = good; _sell = sell; _units = units; _trade = trade; _forBuilds = forBuilds; }
    public string ActorId { get; }
    public string Describe() => _units <= 0 ? $"stop the standing order for {Resource.Label(_good)}" : _forBuilds ? $"buy up to {_units} {Resource.Label(_good)} a year for the building sites" : $"{(_sell ? "sell" : "buy")} {_units} {Resource.Label(_good)} every year";
    private string? HouseOf(World w) => w.Char(ActorId) is { Alive: true } c && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == c.Id ? c.HouseId : null;
    public string? Refusal(CommandContext ctx) => HouseOf(ctx.World) is { } h ? StandingOrders.Refusal(ctx.World, _trade, h, _good, _sell, _units, _forBuilds) : "only the head of a house gives the Exchange its orders";
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; string h = HouseOf(w)!; StandingOrders.Set(w, _trade.Market, h, _good, _sell, _units, _forBuilds);
        w.Log(_units <= 0 ? $"{w.House(h)!.Name} stopped its standing order for {Resource.Label(_good)} on the Exchange."
            : _forBuilds ? $"{w.House(h)!.Name} ordered the Exchange to buy what its building sites wanted of {Resource.Label(_good)}, up to {_units} a year."
            : $"{w.House(h)!.Name} ordered the Exchange to {(_sell ? "sell" : "buy")} {_units} {Resource.Label(_good)} for it every year.");
    }
}

/// <summary>Put money into a rush (docs/BOOMS.md): shares in new diggings, at what they stand at this year.</summary>
public sealed class BuyRushCommand : ICommand
{
    private readonly string _rush; private readonly int _hundreds;
    public BuyRushCommand(string actorId, string rush, int hundreds) { ActorId = actorId; _rush = rush; _hundreds = Math.Max(0, hundreds); }
    public string ActorId { get; }
    public string Describe() => $"put {Money.Credits(_hundreds)} into a rush";
    public string Said(World w) => RushSystem.Find(w, _rush) is { } x ? $"put {Money.Credits(_hundreds)} into {RushSystem.NameOf(w, x)}" : Describe();
    public string? Refusal(CommandContext ctx) => ctx.World.Char(ActorId) is { Alive: true } c ? RushSystem.BuyRefusal(ctx.World, c.HouseId, _rush, _hundreds) : "no house";
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => RushSystem.Buy(ctx.World, ctx.World.Char(ActorId)!.HouseId, _rush, _hundreds);
}

/// <summary>Sell every share the house has in a rush, at what they stand at this year less the brokers' cut.</summary>
public sealed class SellRushCommand : ICommand
{
    private readonly string _rush;
    public SellRushCommand(string actorId, string rush) { ActorId = actorId; _rush = rush; }
    public string ActorId { get; }
    public string Describe() => "sell out of a rush";
    public string Said(World w) => RushSystem.Find(w, _rush) is { } x && w.Char(ActorId) is { } c ? $"sell out of {RushSystem.NameOf(w, x)} for {Money.Exact(RushSystem.Fetch(x, c.HouseId))} credits" : Describe();
    public string? Refusal(CommandContext ctx) => ctx.World.Char(ActorId) is { Alive: true } c && RushSystem.Find(ctx.World, _rush) is { Runs: true } x && x.Shares.GetValueOrDefault(c.HouseId) > 0 ? null : "you have no share in it";
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => RushSystem.Sell(ctx.World, RushSystem.Find(ctx.World, _rush)!, ctx.World.Char(ActorId)!.HouseId);
}

/// <summary>Send a convoy (docs/REGIONS_TRADE.md): goods out to be sold in another region, or money out for goods to be brought home.</summary>
public sealed class SendConvoyCommand : ICommand
{
    private readonly string _good, _region; private readonly int _units; private readonly bool _home; private readonly TradeRules _trade;
    public SendConvoyCommand(string actorId, string good, int units, string region, bool home, TradeRules trade) { ActorId = actorId; _good = good; _units = units; _region = region; _home = home; _trade = trade; }
    public string ActorId { get; }
    public string Describe() => _home ? $"buy {_units} {Resource.Label(_good)} abroad" : $"send {_units} {Resource.Label(_good)} abroad";
    public string Said(World w) { string there = Counted.Mid(w.Galaxy?.Region(_region)?.Name ?? _region); return _home ? $"buy {_units} {Resource.Label(_good)} in {there}, to be brought home" : $"send {_units} {Resource.Label(_good)} to {there}, to be sold there"; }
    public string? Refusal(CommandContext ctx) => ctx.World.Char(ActorId) is { Alive: true } c ? ConvoySystem.Refusal(ctx.World, _trade, c.HouseId, _good, _units, _region, _home) : "no house";
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => ConvoySystem.Send(ctx.World, _trade, ctx.World.Char(ActorId)!.HouseId, _good, _units, _region, _home);
}
