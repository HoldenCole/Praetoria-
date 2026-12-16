using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The economy's quality of life (docs/QOL_PLAYTEST.md 8, 18 and 20, and the map's playtest): what a building yields and when it
/// pays back, the steward and the head's purse, repeating trades on the Exchange, buying the shortfall, a stalled site that starts again,
/// the ledger's goods at their worth, and the year's turn besides broken into its lines.</summary>
public class MoneyQolTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w, Character me, House mine) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, Ctx(w));
    private static Character Kin(World w, House h, Character head, string id)
    {
        var c = new Character { Id = id, Name = "Able Kinsman", HouseId = h.Id, Age = 30, Sex = "male", CareerTrack = "stewardship", CareerRank = 0 };
        c.Skills["administration"] = 2; c.Skills["command"] = 2;
        w.Characters[id] = c; h.Members.Add(id); w.Relationship(id, head.Id).Disposition = 40; return c;
    }

    // ---------------- item 8: what a building yields, its keep, and when it pays back ----------------

    [Fact]
    public void A_building_yields_what_the_ledger_then_shows_and_says_when_it_pays_back()
    {
        var (tc, w, _, mine) = Start(); var eco = tc.Economy!;
        var home = w.HoldingsOf(mine.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var def = Content.Holdings.Buildings.First(b => !b.Megastructure && b.RequiresDeposit == null && b.Yield.Credits > b.Upkeep.Credits && b.FitsSpecialization(home.Specialization) && !home.Buildings.Contains(b.Id));
        var y = BuildYields.OfBuilding(w, home, def);
        Assert.Equal(def.Yield.Credits, y.Yield.Credits); Assert.Equal(def.Upkeep.Credits, y.Upkeep.Credits);
        int before = eco.Compute(w, mine.Id).Lines.Where(l => l.Source == home.Name).Sum(l => l.Delta.Credits);
        home.Buildings.Add(def.Id);
        int after = eco.Compute(w, mine.Id).Lines.Where(l => l.Source == home.Name).Sum(l => l.Delta.Credits);
        Assert.InRange(after - before - y.Net.Credits, -1, 1);   // the world's line is scaled whole, so a hundred may round either way
        // its worth at this year's prices, and the years to pay for itself
        Assert.Equal(Economy.WorthOf(w, y.Net), y.Worth, 6); Assert.Equal(Economy.WorthOf(w, def.Cost), y.CostWorth, 6);
        Assert.True(y.Pays); Assert.Equal((int)Math.Ceiling(y.CostWorth / y.Worth - 1e-9), y.PaybackYears); Assert.Equal(Counted.Years(y.PaybackYears), y.PaysBack);
        // one that costs more to keep than it brings never pays back
        var never = new BuildYield(new Resources(), new Resources { Credits = 2 }, new Resources { Credits = -2 }, -2, 10);
        Assert.False(never.Pays); Assert.Equal("never", never.PaysBack); Assert.Equal(int.MaxValue, never.PaybackYears);
    }

    [Fact]
    public void A_work_brings_up_richness_many_of_its_deposit_less_its_keep()
    {
        var (_, w, _, _) = Start();
        var d = Content.Holdings.Works.First(x => x.Deposit.Length > 0 && x.Yield.Get(x.Deposit) > 0);
        var sys = w.Galaxy!.Systems.Values.OrderBy(s => s.Id, StringComparer.Ordinal).First(s => s.Deposit(d.Deposit) >= 2);
        var y = BuildYields.OfWork(w, sys, d);
        Assert.Equal(d.Yield.Get(d.Deposit) * sys.Deposit(d.Deposit), y.Yield.Get(d.Deposit));
        Assert.Equal(y.Yield.Get(d.Deposit) - d.Upkeep.Get(d.Deposit), y.Net.Get(d.Deposit));
        Assert.Equal(-d.Upkeep.Credits + d.Yield.Credits, y.Net.Credits);
        Assert.Equal(2 * y.Net.Get(d.Deposit), BuildYields.OfWork(w, sys, d, 2).Net.Get(d.Deposit));
    }

    // ---------------- item 18: the steward and the head's purse ----------------

    [Fact]
    public void The_steward_draws_on_the_purse_only_with_the_heads_leave_and_keeps_the_reserve()
    {
        var (tc, w, me, mine) = Start(); var s = Kin(w, mine, me, "steward_kin");
        Assert.True(Do(w, new DelegateCommand(me.Id, HouseholdSystem.Steward, s.Id, 20))); var d = mine.Duty(HouseholdSystem.Steward)!;
        mine.Treasury.Credits = 5; mine.Treasury.Materials = 400; me.Purse = 600; var ctx = Ctx(w);

        // without leave: nothing is begun, and the warning says the purse would answer it
        Assert.Equal(0, HouseholdSystem.PurseOpen(w, mine));
        Assert.Null(tc.Household.StewardPlan(w, mine, ctx).next);
        var warn = tc.Household.PurseWouldHelp(w, mine, ctx); Assert.NotNull(warn);
        Assert.Contains("purse holds 60,000", warn); Assert.Contains("With leave", warn);
        var with = tc.Household.StewardPlan(w, mine, ctx, asIfLeave: true); Assert.NotNull(with.next); Assert.True(with.draw > 0);

        // leave is the head's to give; given, the plan draws on the purse, and the warning is gone
        Assert.NotNull(new WealthCommand(s.Id, WealthCommand.PurseLeave, "", "on").Refusal(ctx));
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.PurseLeave, "", "on"))); Assert.Equal(me.Id, mine.PurseLeaveOf);
        Assert.Equal(600, HouseholdSystem.PurseOpen(w, mine)); Assert.Null(tc.Household.PurseWouldHelp(w, mine, ctx));
        var plan = tc.Household.StewardPlan(w, mine, ctx); Assert.Equal(with.next, plan.next); Assert.Equal(with.draw, plan.draw);
        Assert.Equal(d.Reserve + plan.cost!.Credits - 5, plan.draw);   // exactly what keeps the reserve after the thing's cost

        int log = w.History.Count; tc.EndTurn();
        Assert.True(d.LastReport.Contains("drew"), d.LastReport); Assert.Contains(w.History.Skip(log), e => e.Text.Contains("draws") && e.Text.Contains("with leave"));

        // the leave is the head's who gave it: another head has not given it
        mine.PurseLeaveOf = "someone_else"; Assert.Equal(0, HouseholdSystem.PurseOpen(w, mine));
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.PurseLeave, "", "off"))); Assert.Equal("", mine.PurseLeaveOf);
    }

    [Fact]
    public void Idle_wealth_names_what_coin_buys_besides_more_coin_the_dearest_open_first()
    {
        var (_, w, me, mine) = Start(); Assert.Equal(me.Id, Economy.HeadOf(w, mine)?.Id);
        mine.Treasury.Credits = 0;
        Assert.Empty(MoneyTrap.Buys(w, mine, me, Content.Policies)); Assert.Equal("", MoneyTrap.BuysSays(new List<string>()));
        mine.Treasury.Credits = 1000;   // 100,000 credits: the round-5 players' piles
        var buys = MoneyTrap.Buys(w, mine, me, Content.Policies);
        Assert.Equal(MoneyTrap.BuysMost, buys.Count);
        Assert.StartsWith($"a hall of the house at the capital ({Money.Credits(LateSinks.HallCost)}", buys[0]);   // the dearest first
        Assert.Contains(buys, b => b.StartsWith(LateSinks.EndowName(w, LateSinks.Great)));
        string says = MoneyTrap.BuysSays(buys); Assert.StartsWith("Or it buys what coin alone does not: a hall of the house", says); Assert.Contains(" and ", says); Assert.EndsWith(").", says);
        // built, the hall is not named again
        LateSinks.BuildHall(w, mine);
        Assert.DoesNotContain(MoneyTrap.Buys(w, mine, me, Content.Policies), b => b.StartsWith("a hall of the house"));
        // and only the head buys in the house's name
        var other = new Character { Id = "not_head", Name = "Kin Not Head", HouseId = mine.Id, Age = 30, Sex = "male" }; w.Characters[other.Id] = other; mine.Members.Add(other.Id);
        Assert.Empty(MoneyTrap.Buys(w, mine, other, Content.Policies));
    }

    [Fact]
    public void Idle_wealth_is_noted_and_a_project_the_year_cannot_carry_is_warned_of_with_its_whole_cost()
    {
        var (tc, w, me, mine) = Start(); var ahead = YearAhead.For(tc, Content)!;
        mine.Debt = 0; mine.Treasury.Credits = 10; me.Purse = 0;
        Assert.Null(MoneyTrap.Idle(w, mine, me, ahead));
        int spends = Math.Max(1, MoneyTrap.YearSpends(ahead)); mine.Treasury.Credits = Math.Max(MoneyTrap.IdleFloor, spends * MoneyTrap.IdleYears) + 1;
        var idle = MoneyTrap.Idle(w, mine, me, ahead); Assert.NotNull(idle); Assert.Contains("brings nothing in", idle);

        mine.Treasury.Credits = 100000; mine.Treasury.Materials = 100000; ahead = YearAhead.For(tc, Content)!;
        int net = ahead.Net.Credits;
        Assert.Null(MoneyTrap.Shares(w, mine, ahead, new Resources { Credits = 30 }, 1));               // paid at once: nothing to carry
        Assert.Null(MoneyTrap.Shares(w, mine, ahead, new Resources { Credits = 3 }, 3) is { } small && net >= 1 ? small : null);
        var big = new Resources { Credits = 3 * (Math.Abs(net) + 50) };
        var says = MoneyTrap.Shares(w, mine, ahead, big, 3); Assert.NotNull(says);
        Assert.Contains("In all", says); Assert.Contains(Money.Show(big.Credits), says); Assert.Contains("year ahead", says);
        mine.Treasury.Credits = big.Credits / 3;   // the first share leaves nothing: the next would stall it
        Assert.Contains("would stall", MoneyTrap.Shares(w, mine, ahead, big, 3));
    }

    [Fact]
    public void A_stalled_site_starts_again_by_itself_once_there_is_money()
    {
        var (_, w, _, mine) = Start(); mine.Treasury.Credits = 1000; mine.Treasury.Materials = 1000;
        var p = ProjectSystem.Start(w, mine.Id, Project.Building, "test", "nowhere", "a test hall", new Resources { Credits = 30, Materials = 30 }, 3)!;
        p.Stalled = true; int left = p.TurnsLeft;
        mine.Treasury.Credits = 5; Assert.Equal(0, ProjectSystem.Restart(w)); Assert.True(p.Stalled);
        mine.Treasury.Credits = 15;   // the missed share, but not the year's own after it: it would stall again, so it waits
        Assert.Equal(0, ProjectSystem.Restart(w)); Assert.True(p.Stalled);
        mine.Treasury.Credits = 100; Assert.Equal(1, ProjectSystem.Restart(w));
        Assert.False(p.Stalled); Assert.Equal(left - 1, p.TurnsLeft); Assert.Equal(90, mine.Treasury.Credits);
        p.Stalled = true; p.Paused = true; Assert.Equal(0, ProjectSystem.Restart(w));   // a paused site waits
    }

    // ---------------- item 20: repeating trades and the shortfall ----------------

    [Fact]
    public void A_standing_order_buys_every_year_and_the_year_ahead_counts_it()
    {
        var (tc, w, me, mine) = Start(); var t = Content.Trade; var ctx = Ctx(w);
        mine.Treasury.Credits = 5000; mine.Treasury.Helium3 = 0;
        Assert.NotNull(new StandingOrderCommand(me.Id, Resource.Helium3, false, StandingOrders.Most + 1, t).Refusal(ctx));
        Assert.NotNull(new StandingOrderCommand(me.Id, Resource.Helium3, false, 0, t).Refusal(ctx));   // nothing to stop
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, 5, t)));
        var o = StandingOrders.Find(w, mine.Id, Resource.Helium3)!; Assert.Equal(5, o.Units); Assert.False(o.Sell);

        // the top bar's year ahead counts it: the helium-3 in, the credits out
        var ahead = YearAhead.For(tc, Content)!;
        var line = Assert.Single(ahead.Orders); Assert.Equal(5, line.delta.Helium3); Assert.True(line.delta.Credits < 0);
        Assert.Equal(5, ahead.ByOrders(Resource.Helium3));
        var (n, exact, _) = StandingOrders.Preview(w, t, o); Assert.Equal(5, n);
        // the order's price to the single credit, as the year books it. Moved 2026-12-05 from the price rounded up to the next hundred:
        // the year ahead now keeps single credits, so what it foretells is what the order costs (docs/MONEY.md, "One ledger")
        Assert.Equal(-exact, (long)line.delta.Credits * Money.PerUnit + line.delta.Coin); Assert.Equal(-exact, ahead.ByOrdersExact);

        long total = mine.Treasury.Total; StandingOrders.Run(w, t);
        Assert.Equal(5, mine.Treasury.Helium3); Assert.Equal(total - exact, mine.Treasury.Total);
        Assert.Equal(w.Turn, o.LastTurn); Assert.Equal(5, o.LastUnits); Assert.StartsWith("Bought 5 in year", o.LastSays);

        // a sale of more than is held sells what is held, and says so
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, true, 8, t)));
        StandingOrders.Run(w, t); Assert.Equal(0, mine.Treasury.Helium3); Assert.StartsWith("Sold 5 of 8", o.LastSays);
        // a purchase the treasury cannot pay for in full buys what it can
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, 20, t))); mine.Treasury.Credits = 0; mine.Treasury.Coin = 0;
        var (few, _, why) = StandingOrders.Preview(w, t, o); Assert.Equal(0, few); Assert.NotNull(why);
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, 0, t))); Assert.Null(StandingOrders.Find(w, mine.Id, Resource.Helium3));
    }

    [Fact]
    public void A_standing_order_for_the_sites_buys_what_they_want_beyond_the_stores_and_nothing_when_the_stores_hold_enough()
    {
        // docs/ALIVE_PLAN.md, item 4: "materials as a problem solved once: a standing buy for the shortfall"
        var (_, w, me, mine) = Start(); var t = Content.Trade; var ctx = Ctx(w);
        mine.Treasury.Credits = 20000; mine.Treasury.Materials = 0;
        foreach (var p in w.Projects.Where(p => p.OwnerId == mine.Id).ToList()) w.Projects.Remove(p);
        var cost = new Resources(); cost.Set(Resource.Materials, 12); cost.Credits = 30;
        w.Projects.Add(new Project { Id = "proj_test", OwnerId = mine.Id, Kind = Project.Building, Name = "the test works", TurnsTotal = 3, TurnsLeft = 3, Cost = cost, Started = w.Turn });
        Assert.Equal(4, StandingOrders.BuildsWant(w, mine.Id, Resource.Materials));      // a third of 12, with none in the stores

        Assert.Contains("buys; it does not sell", new StandingOrderCommand(me.Id, Resource.Materials, true, 10, t, forBuilds: true).Refusal(ctx));
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Materials, false, 10, t, forBuilds: true)));
        var o = StandingOrders.Find(w, mine.Id, Resource.Materials)!; Assert.True(o.ForBuilds); Assert.Equal(10, o.Units);
        Assert.Equal("Buy up to 10 materials a year, as the building sites want", StandingOrders.Name(o));
        Assert.StartsWith("The building sites want 4 units more than the stores hold. At this year's price they would cost ", StandingOrders.PreviewSays(w, t, o));
        StandingOrders.Run(w, t);
        Assert.Equal(4, mine.Treasury.Materials); Assert.StartsWith("Bought 4 in year " + w.Turn + " for the building sites", o.LastSays);

        // the stores hold enough: it buys nothing, quietly, and is not idle
        int news = w.News.Count; StandingOrders.Run(w, t);
        Assert.Equal(4, mine.Treasury.Materials); Assert.Equal(0, o.Idle); Assert.Equal(news, w.News.Count);
        Assert.Equal($"Nothing wanted in year {w.Turn}: {StandingOrders.NoneWanted}.", o.LastSays);
        Assert.Equal($"It would buy nothing now: {StandingOrders.NoneWanted}.", StandingOrders.PreviewSays(w, t, o));
        // the cap holds: a great want is bought up to the order's units
        mine.Treasury.Materials = 0; w.Projects[^1].Cost.Set(Resource.Materials, 90);
        Assert.Equal(10, StandingOrders.Preview(w, t, o).units);
        // a paused site wants nothing
        w.Projects[^1].Paused = true; Assert.Equal(0, StandingOrders.BuildsWant(w, mine.Id, Resource.Materials));
    }

    [Fact]
    public void The_marshal_buys_only_the_fuel_a_standing_order_has_left_short()
    {
        var (tc, w, me, mine) = Start();
        if (!w.Fleets.Values.Any(f => f.OwnerId == mine.Id)) return;   // a house that keeps no ships buys no fuel
        var m = Kin(w, mine, me, "marshal_kin"); Assert.True(Do(w, new DelegateCommand(me.Id, HouseholdSystem.Marshal, m.Id, 1))); var d = mine.Duty(HouseholdSystem.Marshal)!;
        int need = Math.Max(1, FleetSystem.FuelBillFor(w, mine.Id, Content.Fleets.FuelHullsPerUnit)); Assert.True(need <= StandingOrders.Most);
        mine.Treasury.Credits = 20000; mine.Treasury.Helium3 = 0; tc.EndTurn();
        Assert.True(d.LastReport.Contains("bought fuel", StringComparison.OrdinalIgnoreCase), d.LastReport);   // no order: the marshal buys it
        tc.BeginTurn(); mine.Treasury.Credits = 20000; mine.Treasury.Helium3 = 0;
        need = Math.Max(1, FleetSystem.FuelBillFor(w, mine.Id, Content.Fleets.FuelHullsPerUnit));
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, need, Content.Trade)));
        tc.EndTurn();
        Assert.False(d.LastReport.Contains("bought fuel", StringComparison.OrdinalIgnoreCase), d.LastReport);   // the order bought it first, before the marshal looked
        Assert.Equal(need, StandingOrders.Find(w, mine.Id, Resource.Helium3)!.LastUnits);
    }

    [Fact]
    public void Buying_the_shortfall_buys_the_goods_a_thing_lacks_at_the_exchanges_price()
    {
        var (_, w, me, mine) = Start(); var t = Content.Trade; var ctx = Ctx(w);
        var cost = new Resources { Credits = 10, Materials = 6 };
        mine.Treasury.Credits = 500; mine.Treasury.Coin = 0; mine.Treasury.Materials = 2;
        var q = Shortfall.Quote(w, t, mine.Id, cost);
        Assert.Null(q.Refusal); Assert.Equal(4, q.Missing.Materials); Assert.Equal(0, q.Missing.Credits); Assert.Equal("4 materials", q.Says);
        Assert.Equal(MarketSystem.QuoteBuy(w, t, mine.Id, Resource.Materials, 4).Exact, q.Exact);
        Assert.True(Shortfall.ForWant(mine, cost, mine.Treasury.Short(cost))); Assert.False(Shortfall.ForWant(mine, cost, "the world is besieged"));

        long total = mine.Treasury.Total; Assert.True(Do(w, new BuyShortfallCommand(me.Id, cost, t)));
        Assert.Equal(6, mine.Treasury.Materials); Assert.Equal(total - q.Exact, mine.Treasury.Total); Assert.True(mine.Treasury.CanAfford(cost));
        Assert.Equal("nothing is missing", Shortfall.Quote(w, t, mine.Id, cost).Refusal);

        // the treasury must still hold the credits the thing costs once the goods are bought
        mine.Treasury.Materials = 0; var q2 = Shortfall.Quote(w, t, mine.Id, cost);
        mine.Treasury.Credits = (int)(q2.Exact / Money.PerUnit) + 1; mine.Treasury.Coin = 0;
        Assert.Contains("would not then hold", Shortfall.Quote(w, t, mine.Id, cost).Refusal);
        mine.Treasury.Credits = 0; Assert.Contains("the goods cost", Shortfall.Quote(w, t, mine.Id, cost).Refusal);
        Assert.False(Shortfall.ForWant(mine, new Resources { Credits = 10 }, mine.Treasury.Short(new Resources { Credits = 10 })));   // credits alone: nothing to buy
    }

    // ---------------- the map's playtest: the ledger's goods, and the turn besides ----------------

    [Fact]
    public void A_ventures_line_in_the_ledger_is_worth_what_the_exchange_says_it_earns()
    {
        var (tc, w, _, _) = Start(); var eco = tc.Economy!;
        var some = w.Businesses.Values.OrderBy(b => b.Id, StringComparer.Ordinal).Take(6).ToList(); Assert.NotEmpty(some);
        foreach (var b in some)
        {
            var (credits, goods, whole) = Economy.LineWorth(w, eco.VentureLine(w, b));
            Assert.Equal(eco.VentureEarnings(w, b), whole); Assert.Equal(eco.VentureLine(w, b).Credits, credits);
            Assert.InRange(whole - credits - goods, -1, 1);
        }
    }

    [Fact]
    public void The_years_turn_besides_is_broken_into_lines_that_add_up_to_it()
    {
        var (tc, w, me, mine) = Start();
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, 3, Content.Trade)));
        for (int y = 0; y < 3; y++) { tc.EndTurn(); tc.BeginTurn(); }
        var acc = YearInBrief.Accounts(w, Resource.Credits)!; Assert.True(acc.Foretold);
        var lines = TurnStages.Besides(w, acc.Besides);
        Assert.Equal(acc.Besides, lines.Sum(l => l.By));
        if (acc.Besides != 0) Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.NotEqual(0, l.By));
        Assert.All(lines.Take(lines.Count - 1), l => Assert.NotEqual(TurnStages.RestSays, l.What));   // the rest comes last, if at all
        // a save from before the parts were kept says nothing of them
        w.WorldCounters["year_last:stage:kept"] = 0; Assert.Empty(TurnStages.Besides(w, acc.Besides));
    }

    [Fact]
    public void The_lines_of_a_turn_besides_are_joined_as_one_sentence_a_name_kept_as_it_is()
    {
        // "The year's turn besides: The fleets cost more than foretold −100; The standing ledger ..." read as capitals in mid-sentence (the playthrough, year IV)
        Assert.Equal("the fleets cost more than foretold", YearInBrief.InSentence("The fleets cost more than foretold"));
        Assert.Equal("everything else at the turn", YearInBrief.InSentence(TurnStages.RestSays));
        Assert.Equal("House Corwin's tribute", YearInBrief.InSentence("House Corwin's tribute"));
        Assert.Equal("", YearInBrief.InSentence(""));
    }
}
