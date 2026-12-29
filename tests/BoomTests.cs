using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Booms, breaks, wars for fuel, prices by region and convoys (docs/BOOMS.md, docs/REGIONS_TRADE.md), and the State of the Reach (docs/LANDSCAPE.md, step 3).</summary>
public class BoomTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static TradeRules T => Content.Trade;
    private static (World w, TurnController tc) Start(ulong seed = 1, string scenario = "the_old_lion") { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed); return (w, new TurnController(w, Content)); }
    /// <summary>The market reckoned for some years with nothing else moving.</summary>
    private static void Years(World w, TurnController tc, int n) { if (w.Turn < MarketSystem.WarmUpTurns + 6) w.Turn = MarketSystem.WarmUpTurns + 6; for (int i = 0; i < n; i++) { w.Turn++; tc.Economy!.Accrue(w); tc.Market.Tick(w); } }
    private static (World w, TurnController tc, Rush x) Rushing(double worth = 1.2)
    {
        var (w, tc) = Start(); Years(w, tc, 1); var lead = w.Houses.Values.First(h => !World.Outsider(h.Id) && h.Id != w.Protagonist!.HouseId && Economy.HeadOf(w, h) != null);
        var g = w.Market!.Goods[Resource.Helium3]; var at = w.Galaxy!.ReachRegions.SelectMany(r => w.Galaxy.SystemsIn(r.Id)).First();
        var x = new Rush { Id = "rush_test", Good = Resource.Helium3, SystemId = at.Id, LeaderId = lead.Id, Started = w.Turn - 2, Worth = worth, History = { 1, worth } }; x.Shares[lead.Id] = 50; x.Paid[lead.Id] = 50 * Money.PerUnit; w.Market.Rushes.Add(x); lead.Treasury.Credits = 90; lead.Debt = 0; g.Price = g.Base;
        return (w, tc, x);
    }

    [Fact]
    public void A_good_that_stays_dear_has_works_ordered_and_they_bring_it_up_years_later()
    {
        var r = T.Market.Rules; Assert.True(r.WorksPct > 0); var (w, _) = Start(); var d = T.Market.Good(Resource.Helium3)!; var g = MarketSystem.Of(w, T.Market).Goods[d.Id]; g.Price = d.Base * 1.8; g.Works = 0; g.DearYears = 0;
        for (int i = 0; i < r.DearYears - 1; i++) RushSystem.Answer(w, r, d, g, 100);
        Assert.Empty(g.Opening); RushSystem.Answer(w, r, d, g, 100); var order = Assert.Single(g.Opening); Assert.True(order.Due >= w.Turn + r.WorksYears);
        RushSystem.Works(w, r, d, g); Assert.Equal(0, g.Works); w.Turn = order.Due; RushSystem.Works(w, r, d, g); Assert.True(g.Works > 0); Assert.Empty(g.Opening);
        double had = g.Works; g.Price = d.Base * 0.6; RushSystem.Works(w, r, d, g); Assert.True(g.Works < had, "works close when it does not pay to keep them");
    }

    [Fact]
    public void A_price_at_its_usual_orders_nothing()
    {
        var (w, _) = Start(); var d = T.Market.Good(Resource.Helium3)!; var g = MarketSystem.Of(w, T.Market).Goods[d.Id]; g.Price = d.Base; g.DearYears = 9; RushSystem.Answer(w, T.Market.Rules, d, g, 100); Assert.Equal(0, g.DearYears); Assert.Empty(g.Opening);
    }

    [Fact]
    public void A_rush_that_went_too_far_breaks_and_ruins_the_house_that_led_it()
    {
        var (w, _, x) = Rushing(2.4); var lead = w.House(x.LeaderId)!; int legit = lead.Legitimacy; w.Market!.Confidence = 1; RushSystem.Tick(w, T);
        Assert.True(x.Broke); Assert.Equal(w.Turn, x.Ended); Assert.True(x.Worth < 2.4 * 0.5); Assert.Equal(lead.Id, x.RuinedId); Assert.True(lead.Debt > 0); Assert.True(lead.Legitimacy < legit || legit == 0);
        Assert.True(w.HasFlag(RushSystem.BrokeFlag)); Assert.True(w.Market.Confidence < 1); Assert.True(RushSystem.Shaken(w) > 0); Assert.Contains(RushSystem.RuinedChar, Economy.HeadOf(w, lead)!.Flags);
        Assert.Contains(ReachView.Issues(w, Content), i => i.Id == "broke");
    }

    [Fact]
    public void A_rush_that_had_not_gone_far_ends_quietly()
    {
        var (w, _, x) = Rushing(1.2); int debt = w.House(x.LeaderId)!.Debt; RushSystem.Tick(w, T); Assert.False(x.Runs); Assert.False(x.Broke); Assert.Null(x.RuinedId); Assert.Equal(debt, w.House(x.LeaderId)!.Debt); Assert.False(w.HasFlag(RushSystem.BrokeFlag));
    }

    [Fact]
    public void Shares_are_bought_and_sold_and_what_goes_in_and_out_adds_up()
    {
        var (w, _, x) = Rushing(1.5); var me = w.House(w.Protagonist!.HouseId)!; me.Treasury.Credits = 100; long had = me.Treasury.Total; var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); var buy = new BuyRushCommand(w.ProtagonistId, x.Id, 10);
        Assert.True(buy.CanExecute(ctx)); buy.Execute(ctx); Assert.Equal(had - 1000, me.Treasury.Total); Assert.InRange(RushSystem.Value(x, me.Id), 999, 1001);
        x.Worth = 3; int fetch = RushSystem.Fetch(x, me.Id); Assert.InRange(fetch, 1890, 1902); new SellRushCommand(w.ProtagonistId, x.Id).Execute(ctx); Assert.Equal(had - 1000 + fetch, me.Treasury.Total); Assert.False(x.Shares.ContainsKey(me.Id));
        Assert.NotNull(RushSystem.BuyRefusal(w, me.Id, x.Id, RushSystem.StakeMost + 1)); x.Ended = w.Turn; Assert.NotNull(RushSystem.BuyRefusal(w, me.Id, x.Id, 5));
    }

    [Fact]
    public void Each_region_has_a_price_and_together_they_come_to_the_Reachs()
    {
        var (w, tc) = Start(); Years(w, tc, 6);
        foreach (var d in T.Market.Goods)
        {
            var g = w.Market!.Goods[d.Id]; Assert.Equal(w.Galaxy!.ReachRegions.Count(), g.Local.Count); Assert.All(g.Local.Values, f => Assert.InRange(f, RegionMarket.Least, RegionMarket.Greatest));
            double weight = g.Local.Keys.Sum(r => g.LocalNeed[r] + 1), mean = g.Local.Sum(x => x.Value * (g.LocalNeed[x.Key] + 1)) / weight; Assert.InRange(mean, 0.85, 1.2);
        }
        Assert.Contains(T.Market.Goods, d => w.Market!.Goods[d.Id].Local.Values.Max() > w.Market.Goods[d.Id].Local.Values.Min() * 1.1);
    }

    [Fact]
    public void A_region_shut_in_by_raiders_grows_dear()
    {
        var (w, tc) = Start(); Years(w, tc, 6); string home = RegionMarket.HomeOf(w, w.Protagonist!.HouseId); var before = T.Market.Goods.Sum(d => RegionMarket.Factor(w, d.Id, home)); Assert.True(RegionMarket.Lanes(w, home).shut < 0.4);
        int n = 0; foreach (var s in w.Galaxy!.SystemsIn(home)) w.Fleets["raid" + n] = new Fleet { Id = "raid" + n++, Name = "Raiders", OwnerId = PirateSystem.HouseId, SystemId = s.Id, Strength = 3 };
        var lanes = RegionMarket.Lanes(w, home); Assert.True(lanes.shut >= 0.4); Assert.NotEmpty(lanes.why); Years(w, tc, 4); Assert.True(T.Market.Goods.Sum(d => RegionMarket.Factor(w, d.Id, home)) > before * 1.08); Assert.Contains(ReachView.Issues(w, Content), i => i.Id == "shut:" + home);
    }

    [Fact]
    public void The_house_buys_and_sells_at_the_price_of_its_own_region()
    {
        var (w, tc) = Start(); Years(w, tc, 4); string mine = w.Protagonist!.HouseId, home = RegionMarket.HomeOf(w, mine); var d = T.Market.Good(Resource.Materials)!; w.Market!.Goods[d.Id].Local[home] = 1; double at = MarketSystem.SellPrice(w, T, mine, d.Id);
        w.Market.Goods[d.Id].Local[home] = 1.5; Assert.Equal(at * 1.5, MarketSystem.SellPrice(w, T, mine, d.Id), 3);
    }

    [Fact]
    public void A_convoy_leaves_the_stores_and_is_sold_where_it_lands()
    {
        var (w, tc) = Start(); Years(w, tc, 4); w.Fleets.Clear(); foreach (var r in w.Galaxy!.ReachRegions) RegionSystem.StateOf(w, r.Id).Lawlessness = 0; var me = w.House(w.Protagonist!.HouseId)!; string home = RegionMarket.HomeOf(w, me.Id), to = w.Galaxy.ReachRegions.First(r => r.Id != home && ConvoySystem.Way(w, home, r.Id, me.Id).years > 0).Id;
        me.Treasury.Set(Resource.Materials, 30); var send = new SendConvoyCommand(w.ProtagonistId, Resource.Materials, 10, to, false, T); var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); Assert.True(send.CanExecute(ctx)); send.Execute(ctx);
        Assert.Equal(20, me.Treasury.Get(Resource.Materials)); var c = Assert.Single(ConvoySystem.Of(w, me.Id)); long had = me.Treasury.Total; while (w.Turn < c.Due) { w.Turn++; ConvoySystem.Tick(w, T); }
        Assert.Empty(ConvoySystem.Of(w, me.Id)); Assert.True(me.Treasury.Total > had); Assert.True(w.HasFlag(ConvoySystem.LandedFlag));
    }

    [Fact]
    public void Raiders_on_the_way_take_a_convoy_and_the_player_is_told_before_and_after()
    {
        var (w, tc) = Start(); Years(w, tc, 4); w.Fleets.Clear(); var me = w.House(w.Protagonist!.HouseId)!; string home = RegionMarket.HomeOf(w, me.Id), to = w.Galaxy!.ReachRegions.First(r => r.Id != home && ConvoySystem.Way(w, home, r.Id, me.Id).years > 0).Id; me.Treasury.Set(Resource.Materials, 30);
        var way = ConvoySystem.Way(w, home, to, me.Id).path; w.Fleets["raid"] = new Fleet { Id = "raid", Name = "Raiders", OwnerId = PirateSystem.HouseId, SystemId = way[^1], Strength = 4 }; Assert.Contains(ConvoySystem.Dangers(w, me.Id, way), s => s.StartsWith("raiders at"));
        Assert.True(ConvoySystem.Send(w, T, me.Id, Resource.Materials, 10, to, false)); int due = w.Market!.Convoys[^1].Due; while (w.Turn < due) { w.Turn++; ConvoySystem.Tick(w, T); }
        Assert.Empty(ConvoySystem.Of(w, me.Id)); Assert.True(w.HasFlag(ConvoySystem.LostFlag)); Assert.Equal(1, w.Counter(ConvoySystem.LostCounter));
    }

    [Fact]
    public void The_State_of_the_Reach_always_has_an_issue_and_never_ranks_a_house_as_both()
    {
        var (w, tc) = Start(3); Assert.NotEmpty(ReachView.Issues(w, Content)); foreach (var h in TheHouses.Of(w)) { w.Annals.Put(AnnalsSystem.House(h.Id, AnnalsSystem.WealthKey), 1, h.Wealth + 100); } w.Turn = 6; int i = 0; foreach (var h in TheHouses.Of(w).ToList()) h.Wealth += (i++ % 3) * 200;
        var up = ReachView.Rising(w, Content.Market); var down = ReachView.Falling(w, Content.Market); Assert.NotEmpty(up); Assert.Empty(up.Select(x => x.House.Id).Intersect(down.Select(x => x.House.Id))); Assert.All(up.Concat(down), x => Assert.NotEmpty(x.Why));
        Assert.All(w.Factions, f => Assert.Contains(ReachView.Parties(w, h => tc.Senate.Weight(w, h)), p => p.Party == f));
    }

    [Fact]
    public void Twenty_five_years_of_a_game_have_booms_and_gluts_and_are_the_same_every_time()
    {
        (string log, bool dear, bool cheap, int rushes) Run() { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); GalaxyGrowth.Grow(w, Content, "small", "random"); var tc = new TurnController(w, Content); bool dear = false, cheap = false; for (int i = 0; i < 25; i++) { tc.BeginTurn(); tc.EndTurn(); foreach (var g in w.Market!.Goods.Values) { dear |= g.Price >= g.Base * 1.5; cheap |= g.Price <= g.Base * 0.75; } } return (string.Join("|", w.Market!.Goods.Values.OrderBy(g => g.Id, StringComparer.Ordinal).Select(g => g.Price.ToString("F4"))), dear, cheap, w.Market.TradeSeq); }
        var a = Run(); var b = Run(); Assert.Equal(a, b); Assert.True(a.dear, "nothing was ever dear"); Assert.True(a.cheap, "nothing was ever cheap"); Assert.True(a.rushes > 0);
    }
}
