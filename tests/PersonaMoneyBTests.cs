using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Money, the Exchange and the worlds (docs/PERSONA_PLAYTEST.md, bugs B1 to B14): what the treasury actions pay for, a work's
/// shares, the household's costs, a loan's payments, an edict of maximum prices, a standing order cut short, the marshal's fuel, a
/// stake's hidden manpower, the Fallen House's promise, a tribute in goods, and how fast a world's people grow.</summary>
public class PersonaMoneyBTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, House house, Character me, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); var me = w.Protagonist!;
        return (w, tc, w.House(me.HouseId)!, me, new CommandContext(w, TestContent.Rng()));
    }

    // ---------------------------------------------------------------- B1: what the treasury actions pay for

    [Fact]
    public void B1_full_treasury_actions_are_said_to_be_lost_only_when_the_house_has_a_fleet_to_spend_them_on()
    {
        var (w, tc, house, _, _) = Start(); tc.BeginTurn();
        var pools = tc.PlayerPools; pools.Treasury = pools.Cap;
        Assert.True(tc.TreasuryActionsOfUse);
        Assert.Contains(tc.PlayerFullLines(), l => l.StartsWith("Treasury actions are full"));
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList()) w.Fleets.Remove(f.Id);
        // building, the market, ventures and edicts never spend one: with no fleet, nothing could have, and nothing is said to be lost
        Assert.False(tc.TreasuryActionsOfUse);
        Assert.DoesNotContain(tc.PlayerFullLines(), l => l.StartsWith("Treasury actions"));
        Assert.Contains(pools.FullLines(), l => l.StartsWith("Treasury actions are full"));   // the pool is as full as it was
    }

    // ---------------------------------------------------------------- B2: a work's shares and a venture's yield

    [Fact]
    public void B2_a_works_shares_are_what_each_year_charges_and_add_up_to_its_cost()
    {
        var cost = new Resources { Credits = 23, Materials = 12 };
        var shares = ProjectSystem.Schedule(cost, 2);
        Assert.Equal(new[] { 12, 11 }, shares.Select(s => s.Credits)); Assert.Equal(new[] { 6, 6 }, shares.Select(s => s.Materials));
        // the shares are what the site is charged, year by year, and nothing is left owing
        var site = new Project { Cost = cost, TurnsTotal = 2, TurnsLeft = 2 };
        foreach (var share in shares)
        {
            var due = ProjectSystem.NextInstalment(site);
            Assert.Equal((share.Credits, share.Materials), (due.Credits, due.Materials));
            site.Paid.Add(Resource.Credits, due.Credits); site.Paid.Add(Resource.Materials, due.Materials);
        }
        Assert.True(ProjectSystem.Remaining(site).IsEmpty());
        // and they are said as they are paid: not "1,200 a year" for a second share of 1,100
        Assert.Equal("1,200 credits, 6 materials now, then 1,100 credits, 6 materials the year after", CourtProjection.SharesSaid(cost, 2));
        Assert.Equal("400 credits now and as much each year for 2 more years", CourtProjection.SharesSaid(new Resources { Credits = 12 }, 3));
        Assert.Equal("400 credits now, as much each year for 1 more year, then 300 credits in the last year", CourtProjection.SharesSaid(new Resources { Credits = 11 }, 3));
    }

    [Fact]
    public void B2_a_ventures_prospectus_is_what_its_ledger_line_will_be_worth_and_the_yield_is_signed_with_a_true_minus()
    {
        var (w, tc, house, _, _) = Start(); tc.BeginTurn();
        var vs = tc.Ventures!; var sys = w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId;
        foreach (var def in Content.Businesses.Defs.Where(d => !d.Lender))
        {
            var line = vs.ProspectLine(w, house.Id, def, sys); var (perYear, _) = vs.Prospectus(w, house.Id, def, sys);
            Assert.Equal((int)Math.Round(Economy.WorthOf(w, line)), perYear);
            var founded = new Business { Id = "b2_" + def.Id, OwnerId = house.Id, Kind = def.Id, SystemId = sys, Level = 1 };
            Assert.Equal(tc.Economy!.VentureEarnings(w, founded), perYear);   // the card's figure and the ledger's, at the same prices
        }
        Assert.Equal("+3 helium-3, −100 credits", CourtProjection.SignedBundle(new Resources { Helium3 = 3, Credits = -1 }));
    }

    // ---------------------------------------------------------------- B3: the household's costs come back each year

    [Fact]
    public void B3_the_households_costs_are_said_each_year_and_only_the_works_this_year_only()
    {
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn();
        Assert.True(new CommandExecutor().TryExecute(new WealthCommand(me.Id, WealthCommand.Allowance, "", WealthSystem.Generous), ctx));
        var ya = YearAhead.For(tc, Content)!;
        Assert.Equal(HouseAccounts.Total(ya.Keeps).Credits, ya.EachYear(Resource.Credits));
        Assert.Equal(HouseAccounts.Total(ya.Works).Credits, ya.ThisYearOnly(Resource.Credits));
        Assert.Equal(ya.EachYear(Resource.Credits) + ya.ThisYearOnly(Resource.Credits), ya.GoesOut(Resource.Credits));
        var lines = ya.Lines(Resource.Credits);
        Assert.Contains(lines, l => l.Yearly && l.What.StartsWith("allowances"));
        Assert.DoesNotContain(lines, l => l.Yearly && l.Once);
        Assert.All(lines.Where(l => l.Once), l => Assert.Contains(ya.Works, o => o.what == l.What));
    }

    // ---------------------------------------------------------------- B4: a loan's payments

    [Fact]
    public void B4_a_loan_says_its_payments_as_the_years_will_take_them()
    {
        Assert.Equal("400 a year for 6 years, then 200 the year after", Lending.Schedule(26, 4));
        Assert.Equal("400 a year for 3 years", Lending.Schedule(12, 4));
        Assert.Equal("300 this year clears it", Lending.Schedule(3, 4));
        Assert.Equal("nothing is owed", Lending.Schedule(0, 4));
        // and the years take them so: the instalment, never more than is owed
        var h = new House { Id = "b4", Debt = FinanceRules.Default.LoanRepay, LoanInstalment = FinanceRules.Default.LoanInstalment }; var paid = new List<int>();
        while (h.Debt > 0) { int i = Lending.InstalmentOf(h, FinanceRules.Default); paid.Add(i); h.Debt -= i; }
        Assert.Equal(new[] { 4, 4, 4, 4, 4, 4, 2 }, paid);
    }

    // ---------------------------------------------------------------- B5: an edict of maximum prices

    [Fact]
    public void B5_under_an_edict_of_maximum_prices_no_unit_costs_more_than_the_ceiling_and_the_exchange_shows_the_ceiling()
    {
        var (w, tc, house, _, _) = Start(); tc.BeginTurn();
        var d = Content.Market.Good("helium3")!; var g = MarketSystem.Of(w, Content.Market).Goods["helium3"]; g.Price = d.Base * 2.5; g.Stock = Math.Max(g.Stock, 40);
        double ceiling = d.Base * 125 / 100.0; house.Treasury.Credits = 100_000;
        w.Edicts.Add(new Edict { Id = "b5", DefId = "price_edict", Name = "An edict of maximum prices", TargetId = "helium3", Since = w.Turn, Until = w.Turn + 2, Effects = new() { [EdictSystem.PriceCeiling] = 125 } });
        Assert.True(MarketSystem.BuyPrice(w, Content.Trade, house.Id, "helium3") <= ceiling + 1e-9);
        Assert.True(MarketSystem.SellPrice(w, Content.Trade, house.Id, "helium3") <= ceiling + 1e-9);
        foreach (int n in new[] { 1, 4, 20 })
        {
            var q = MarketSystem.QuoteBuy(w, Content.Trade, house.Id, "helium3", n);
            Assert.Null(q.Refusal); Assert.True(q.Unit <= (int)Math.Ceiling(ceiling * Money.PerUnit), $"{n}: {q.Unit} a unit");   // the player paid 776 to 878 under a ceiling of 750
        }
        // the Exchange's price is the one a house may trade at, and it says what holds it there
        var line = CourtProjection.Build(tc, Content).Market!.Goods.Single(x => x.Id == "helium3");
        Assert.Equal(ceiling, line.Price, 9); Assert.Equal(MarketSystem.PriceOf(w, Content.Market, "helium3"), line.Price, 9);
        Assert.Equal(ceiling, line.Ceiling, 9); Assert.Equal(d.Base * 2.5, line.Uncapped, 9);
    }

    // ---------------------------------------------------------------- B7: a standing order cut short

    [Fact]
    public void B7_a_standing_order_cut_short_says_what_stops_the_next_unit()
    {
        var (w, tc, house, _, _) = Start(); tc.BeginTurn();
        var g = MarketSystem.Of(w, Content.Market).Goods["helium3"]; g.Stock = 3; house.Treasury.Credits = 100_000;
        var order = new StandingOrder { HouseId = house.Id, Good = "helium3", Units = 4 };
        var (n, exact, why) = StandingOrders.Preview(w, Content.Trade, order);
        Assert.Equal(3, n); Assert.True(exact > 0); Assert.Equal("the merchants hold only 3", why);
        // with nothing in the treasury, the treasury is what stops it, not the stock that was never the bar ("0 of 4: the merchants hold only 3")
        house.Treasury.Credits = 0; house.Treasury.Coin = 0;
        (n, _, why) = StandingOrders.Preview(w, Content.Trade, order);
        Assert.Equal(0, n); Assert.StartsWith("needs ", why);
    }

    // ---------------------------------------------------------------- B9: forecasts that agree

    [Fact]
    public void B9_a_treasury_that_has_risen_since_the_year_opened_is_not_falling()
    {
        Assert.NotNull(Goals.Falling(new[] { 47, 34, 21 }, 21, Array.Empty<(string, int)>(), 0));
        Assert.Null(Goals.Falling(new[] { 47, 34, 21 }, 30, Array.Empty<(string, int)>(), 0));
    }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 3)]
    [InlineData("the_fallen_house", 11)]
    public void B9_the_marshal_warns_of_dry_tanks_only_when_the_year_ahead_runs_short(string scenario, int seed)
    {
        var (w, tc, house, _, _) = Start(scenario, seed); tc.BeginTurn();
        house.Treasury.Helium3 = 0; var ya = YearAhead.For(tc, Content)!;
        Assert.Equal(ya.Net.Helium3, AdvisorReports.Helium3AYear(w, Content, house, ya));
        string line = AdvisorReports.Build(w, Content, ya).First(r => r.Seat == "Admiral").Line;
        if (ya.Net.Helium3 >= 0) Assert.DoesNotContain("The tanks hold", line);
        else if (line.Contains("The tanks hold")) Assert.Contains($"run {-ya.Net.Helium3} short a year", line);   // the top bar's figure, not another
    }

    // ---------------------------------------------------------------- B10: a stake's hidden manpower

    [Fact]
    public void B10_granting_a_stake_says_what_the_venture_it_founds_takes_besides_the_credits()
    {
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn();
        house.Treasury.Manpower = 100; house.Treasury.Materials = 100; house.Treasury.Influence = 20;
        var c = new Character { Id = "b10", Name = "Test Stake", HouseId = house.Id, Age = 30, Sex = "male", Ambition = "amass_a_fortune", FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; house.Members.Add(c.Id);
        int budget = Content.Businesses.Def("mercenary_company")!.Cost.Credits;
        c.Pursuit = new Pursuit { Goal = "amass_a_fortune", Request = AmbitionSystem.Stake, RequestArg = budget.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        var founds = tc.Ambitions.StakeFounds(w, c, ctx); Assert.NotNull(founds); Assert.Equal("mercenary_company", founds!.Id);
        var more = tc.Ambitions.StakeAlsoTakes(w, c, ctx); Assert.Equal(6, more.Manpower);
        string says = tc.Ambitions.GrantCosts(w, c, ctx);
        Assert.StartsWith(AmbitionSystem.GrantCosts(w, c), says);
        Assert.EndsWith("and 6 manpower for the Convoy Guard it founds", says);   // round 1, J-16: the venture is no longer named as the hired fleets are
    }

    [Fact]
    public void A_stake_asked_again_is_said_as_asked_again_and_never_in_the_words_of_the_time_before()
    {
        // the Imperial Court playthrough, 2026-12-17: "I have done the sums three times" in years 15, 16 and 19
        var (w, tc, house, me, _) = Start(); tc.BeginTurn();
        var c = new Character { Id = "b10a", Name = "Test Stake", HouseId = house.Id, Age = 30, Sex = "female", Ambition = "amass_a_fortune", FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; house.Members.Add(c.Id);
        c.Pursuit = new Pursuit { Goal = "amass_a_fortune", Request = AmbitionSystem.Stake, RequestArg = "2000" };
        string Asks() => Questions.Of(tc, Content).Single(q => q.Key == Questions.Request + ":" + c.Id).Body;
        string Quote(string body) { int a = body.IndexOf('“'), b = body.LastIndexOf('”'); return body[a..(b + 1)]; }
        var said = new List<string> { Quote(Asks()) };
        c.Pursuit.Deferred = true; said.Add(Quote(Asks())); Assert.Contains("You said not yet", said[^1]);
        for (int i = 1; i <= 3; i++) { c.Pursuit.Deferred = false; c.Pursuit.Refused = i; said.Add(Quote(Asks())); c.Pursuit.Deferred = true; said.Add(Quote(Asks())); }
        for (int i = 1; i < said.Count; i++) Assert.NotEqual(said[i - 1], said[i]);
        Assert.DoesNotContain("asked before", said[0]); Assert.DoesNotContain("last time", said[0]);
    }

    // ---------------------------------------------------------------- B11: the Fallen House's promise

    [Fact]
    public void B11_the_fallen_house_is_asked_to_fill_an_empty_treasury_not_to_clear_debts_it_does_not_have()
    {
        var (w, tc, house, _, _) = Start("the_fallen_house", 11); tc.BeginTurn();
        Assert.Equal(0, house.Debt);
        var goal = Goals.For(tc, Content)!;
        Assert.DoesNotContain("debt", goal.Why);
        var fill = goal.Steps.Single(s => s.Text.StartsWith("Fill the treasury"));
        Assert.Equal(house.Treasury.Credits >= Goals.FallenTreasury, fill.Done);
        Assert.False(fill.Done, "the start's aim is done before the game begins");
    }

    // ---------------------------------------------------------------- B12: a tribute in goods

    [Fact]
    public void B12_a_tribute_paid_in_goods_counts_them_at_this_years_market_price()
    {
        var (w, tc, house, _, _) = Start(); tc.BeginTurn();
        MarketSystem.Of(w, Content.Market).Goods["helium3"].Price = 7.75;
        var t = house.Treasury; t.Credits = 3; t.Materials = 0; t.Helium3 = 5; t.RareEarths = 0; t.Isotopes = 0; t.Exotics = 0;
        var (credits, goods, unpaid) = HousePeace.Payable(w, house.Id, 10);
        Assert.Equal(3, credits); Assert.Equal(0, unpaid);
        Assert.Equal(("helium3", 1), Assert.Single(goods));   // 700 left: one helium-3 at 775 covers it, not seven at a hundred
        Assert.Equal(7.75, HousePeace.UnitWorth(w, "helium3"), 9); Assert.Equal(7.75, HousePeace.GoodsWorth(w, goods), 9);
        // what cannot be covered is left unpaid, at the same price
        t.Credits = 0; t.Helium3 = 1;
        (credits, goods, unpaid) = HousePeace.Payable(w, house.Id, 20);
        Assert.Equal(0, credits); Assert.Equal(("helium3", 1), Assert.Single(goods)); Assert.Equal(20 - 8, unpaid);
    }

    // ---------------------------------------------------------------- B13: how fast a world's people grow

    private static (World w, Economy eco, Holding world) GrowingWorld(int population, int growth = 2, int max = 60)
    {
        var cat = new HoldingCatalog(new[] { new HoldingSpec { Id = "agri", BaseYield = new Resources { Manpower = 3 }, Slots = 1, PopGrowth = growth, MaxPopulation = max, PopManpower = 10 } }, Array.Empty<BuildingDef>());
        var w = TestContent.EconomyWorld(); var h = w.Holding("barony")!; h.Specialization = "agri"; h.Population = population; h.Prosperity = 50;
        return (w, new Economy(cat), h);
    }

    [Fact]
    public void B13_a_world_under_siege_takes_in_nobody_and_starves()
    {
        var (w, eco, h) = GrowingWorld(20);
        w.Sieges[h.Id] = new Siege { HoldingId = h.Id, BesiegerId = "corwin", Turns = 0, Required = 2 };
        for (int y = 0; y < 3; y++) { int before = h.Population; eco.Accrue(w); Assert.True(h.Population < before, $"year {y}: {before} to {h.Population}"); }
        Assert.Equal(0, h.GrowthCarry);
    }

    [Fact]
    public void B13_a_world_grows_by_a_share_of_its_people_and_a_law_slows_it_by_the_same_share()
    {
        // a world of 40 with the growth of 2: 0.8 of a point a year, not 2; in ten years its citizens are under half as many again,
        // where before they were more than twice (3.2 to 6.48 billion)
        var (w, eco, h) = GrowingWorld(40);
        for (int y = 0; y < 10; y++) { h.Prosperity = 50; h.Unrest = 0; eco.Accrue(w); }
        Assert.Equal(48, h.Population);
        Assert.True(Math.Pow(h.Population / 40.0, 2) < 1.5);   // the census is the square of the scale (Census.At)
        // a small world grows by a quarter of a point a point of growth, at the least
        Assert.Equal(25, Economy.GrowthShare(new Holding { Population = 6 })); Assert.Equal(40, Economy.GrowthShare(new Holding { Population = 40 })); Assert.Equal(100, Economy.GrowthShare(new Holding { Population = 300 }));
        // a point less is the same share less: a world of 40 at the growth of minus one loses 0.4 of a point, carried
        var x = new Holding { Population = 40 }; int whole = Economy.Grow(x, -1);
        Assert.Equal(-1, whole); Assert.Equal(60, x.GrowthCarry);
        whole = Economy.Grow(x, 1); Assert.Equal(1, whole); Assert.Equal(0, x.GrowthCarry);
    }

    [Fact]
    public void B13_men_the_worlds_could_not_muster_this_year_are_not_read_as_men_used_up()
    {
        // they were read a year late: every year more went unmustered than the last, the difference was counted as used up, and the
        // price of manpower climbed in a peace while the houses held more than ever (what the old growth of the worlds had hidden)
        var (w, tc, _, _, _) = Start(); tc.BeginTurn();
        var g = MarketSystem.Of(w, Content.Market).Goods["manpower"];
        foreach (var h in w.Houses.Values) h.Treasury.Manpower = Economy.MusterCap(w, h.Id, Content.Holdings);   // every house at its cap: the year's men go unmustered
        w.Turn++; tc.Economy!.Accrue(w);
        int unmustered = w.Counter(Economy.UnmusteredKey(w.Turn)); Assert.True(unmustered > 0);
        tc.Market.Tick(w);
        Assert.Equal(0, w.Counter(Economy.UnmusteredKey(w.Turn)));
        Assert.True(g.LastConsumption < unmustered, $"{g.LastConsumption} used up, of {unmustered} unmustered");
    }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 3)]
    [InlineData("the_fallen_house", 11)]
    public void B13_the_lode_stands_on_a_world_with_people(string scenario, int seed)
    {
        var (w, tc, _, _, _) = Start(scenario, seed); tc.BeginTurn();
        var lode = w.Holdings.Values.Where(h => h.IsPlanet && h.Provinces.Any(p => p.CityKind == "lode_city")).ToList();
        Assert.All(lode, h => Assert.True(h.Population > 0, h.Name + " holds the Lode and nobody"));
    }
}
