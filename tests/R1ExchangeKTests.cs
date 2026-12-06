using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 1, area K (the Exchange and ventures): one definition of each price, worth, sale and payback, read
/// by every screen, and every plate's sum the sum charged.</summary>
public class R1ExchangeKTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w, House mine) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content);
        return (tc, w, w.House(w.Protagonist!.HouseId)!);
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static Business Venture(World w, House house, string kind = "trading_company")
    {
        var def = Content.Businesses.Def(kind)!; var sys = w.Galaxy!.System(w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId)!;
        return FoundBusinessCommand.Open(w, house, def, sys);
    }
    private static House Rival(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != PirateSystem.HouseId && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();

    // ---------------------------------------------------------------- K-09, K-10: the plate's sum is the sum charged

    [Fact]
    public void K09_TheBuyAndSellPlates_SayTheSumTheTreasuryIsCharged_ToTheSingleCredit()
    {
        var (_, w, mine) = Start(); mine.Treasury.Credits = 5000;
        var buy = new BuyGoodCommand(w.ProtagonistId, Resource.Materials, 6, Content.Trade); var q = buy.Quote(w);
        Assert.Null(q.Refusal); Assert.Equal((long)q.Unit * 6, q.Exact);
        Assert.Equal($"buy 6 {Resource.Label(Resource.Materials)} for {Money.Exact(q.Exact)} credits", buy.Said(w));
        long before = mine.Treasury.Total; Assert.True(Do(w, buy)); Assert.Equal(before - q.Exact, mine.Treasury.Total);
        var sell = new SellGoodCommand(w.ProtagonistId, Resource.Materials, 3, Content.Trade); var s = sell.Quote(w);
        Assert.Null(s.Refusal);
        Assert.Equal($"sell 3 {Resource.Label(Resource.Materials)} for {Money.Exact(s.Exact)} credits", sell.Said(w));
        before = mine.Treasury.Total; Assert.True(Do(w, sell)); Assert.Equal(before + s.Exact, mine.Treasury.Total);
    }

    [Fact]
    public void K10_ASharePurchaseAndSale_TakeAndPayTheQuotedSum_TheLevyWithIt()
    {
        var (tc, w, mine) = Start(); var cs = tc.Companies!; var co = w.Companies.First(c => c.Chartered); mine.Treasury.Credits = 5000;
        var q = cs.QuoteBuy(w, mine.Id, co, 3); Assert.Null(q.Refusal);
        Assert.Equal((long)q.Unit * 3 + q.LevyExact, q.Exact);   // every share at the tooltip's price, and the levy on the lot
        long before = mine.Treasury.Total; Assert.True(cs.Buy(w, mine.Id, co, 3)); Assert.Equal(before - q.Exact, mine.Treasury.Total);
        co.BoughtThisTurn.Clear();
        var s = cs.QuoteSell(w, mine.Id, co, 2); Assert.Null(s.Refusal);
        Assert.Equal((long)s.Unit * 2 - s.LevyExact, s.Exact);
        before = mine.Treasury.Total; Assert.True(cs.Sell(w, mine.Id, co, 2)); Assert.Equal(before + s.Exact, mine.Treasury.Total);
        Assert.Contains(co.FloatLog, l => l.Contains("bought 3 shares off the float") && l.Contains(Money.Exact(q.Unit)));   // and the float's record says who (K-11)
        Assert.Contains(co.FloatLog, l => l.Contains("sold 2 shares to the float"));
    }

    // ---------------------------------------------------------------- K-05, K-23: one worth, one sale

    [Fact]
    public void K05_AVenturesWorth_IsOneFigure_ForTheCard_TheSale_TheBidsAndTheWealth()
    {
        var (tc, w, mine) = Start(); var vs = tc.Ventures!; var eco = tc.Economy!;
        var b = Venture(w, mine);
        CourtProjection.Build(tc, Content);   // the first reading of a new game settles its regions (their lawlessness), as the screen's first reading does
        int worth = eco.VentureWorth(w, b);
        Assert.Equal(worth, vs.Trading(w, b));
        var card = CourtProjection.Build(tc, Content).Businesses!.Single(c => c.Id == b.Id);
        Assert.Equal(worth, card.Value);
        int price = vs.MarketPrice(w, b);
        Assert.Equal(Math.Max(vs.Salvage(b), worth * VentureSystem.MarketPctFor(w, b) / 100), price);
        Assert.Equal(price, card.MarketPrice); Assert.Contains(Money.Credits(price), card.Sell.Label);
        Assert.Contains(Money.Show(price), card.SaleSays); Assert.Contains($"It is worth {Money.Show(worth)}.", card.WorthSays);
        Assert.All(card.Bids ?? new List<VentureBid>(), bid => Assert.True(bid.Price >= price));   // a private bid is never under the open market
        var parts = Wealth.Parts(w, mine, Content.Holdings, Content.Businesses, eco);
        int ventures = w.BusinessesOf(mine.Id).Where(x => x.CompanyId.Length == 0).Sum(x => eco.VentureWorth(w, x));
        Assert.Contains(parts, p => p.what == "ventures, at what they are worth on the Exchange" && p.worth == ventures);
        // the sale pays what the plate says
        int credits = mine.Treasury.Credits;
        Assert.True(Do(w, new SellVentureCommand(w.ProtagonistId, b.Id, "", vs)));
        Assert.Equal(credits + price, mine.Treasury.Credits);
    }

    [Fact]
    public void K05_AYoungVenture_IsWorthWhatItCost_RisingToItsFullWorth_AndAFailingOneLess()
    {
        var (tc, w, mine) = Start(); var eco = tc.Economy!; var b = Venture(w, mine); var def = Content.Businesses.Def(b.Kind)!;
        int full = eco.VentureValue(w, b), book = def.Value(b.Level), salvage = book * Economy.SalvagePct / 100;
        b.Founded = w.Turn;
        Assert.Equal(full > book ? book : full, eco.VentureWorth(w, b));
        b.Founded = w.Turn - Economy.Seasoning; Assert.Equal(full, eco.VentureWorth(w, b));
        b.LosingYears = 1; int failing = eco.VentureWorth(w, b);
        Assert.Equal(Math.Max(salvage, full > salvage ? salvage + (full - salvage) * (VentureSystem.FailsAfter - 1) / VentureSystem.FailsAfter : full), failing);
        Assert.True(failing >= salvage);
    }

    [Fact]
    public void K23_AVenturesYield_IsSaidToTheSingleCredit_AsItIsBooked()
    {
        var r = new Resources { Credits = 7, Coin = 50 }; r.Set(Resource.Helium3, 2);
        Assert.Equal($"{Money.SignedExact(750)} {Resource.Label(Resource.Credits)}, {Money.SignedOf(Resource.Helium3, 2)} {Resource.Label(Resource.Helium3)}", CourtProjection.SignedBundleExact(r));
    }

    // ---------------------------------------------------------------- K-01, K-02, K-04: paybacks at the price the house would get

    [Fact]
    public void K01_AYearsYield_IsWorthLessThanTheMarketsPrice_ToAHouseThatMustSellIt_AndLessStillIntoItsOwnFlood()
    {
        var (_, w, mine) = Start(); var t = Content.Trade;
        var g = MarketSystem.Of(w, t.Market).Goods[Resource.Helium3];
        var two = new Resources(); two.Set(Resource.Helium3, 2);
        var sold = HouseValue.Of(w, t, mine.Id, new Resources(), two);
        Assert.True(sold.Worth < sold.AtMarket);   // the spread and the order's weight
        Assert.Equal(HouseValue.SaleOf(w, t, mine.Id, Resource.Helium3, 2), sold.Worth, 6);
        var much = new Resources(); much.Set(Resource.Helium3, (int)Math.Max(20, g.LastProduction * 2));
        var flooded = HouseValue.Of(w, t, mine.Id, much, two);
        Assert.True(flooded.Worth < sold.Worth);   // on top of what the house already sells
        Assert.Contains("the further its price falls", flooded.Flood);
        var shortOf = new Resources(); shortOf.Set(Resource.Helium3, -2);
        Assert.Equal(2 * MarketSystem.BuyPrice(w, t, mine.Id, Resource.Helium3), HouseValue.Of(w, t, mine.Id, shortOf, two).Worth, 6);   // what it would otherwise buy
    }

    [Fact]
    public void K02_TheExpandPlate_SaysWhatTheNextLevelEarns_AndWhenItPaysBack()
    {
        var (tc, w, mine) = Start(); var b = Venture(w, mine);
        var card = CourtProjection.Build(tc, Content).Businesses!.Single(c => c.Id == b.Id);
        Assert.StartsWith($"Expand to level {b.Level + 1}: ", card.Expand.Label);
        Assert.Contains("a year at this year's prices", card.Expand.Label);
        Assert.Contains("more", card.Expand.Label);
    }

    [Fact]
    public void K04_ProsperityHasAWorthInCredits_OverTheYearsItLasts()
    {
        var (tc, w, mine) = Start(); var eco = tc.Economy!; var home = w.HoldingsOf(mine.Id).First(h => h.IsPlanet);
        var ledger = eco.Compute(w, mine.Id, tc.Fleets);
        var (worth, years) = eco.ProsperityWorth(w, ledger, home, 15);
        Assert.True(years >= 1); Assert.True(worth > 0);
        Assert.Equal((0.0, 0), eco.ProsperityWorth(w, ledger, home, 0));
        var (less, _) = eco.ProsperityWorth(w, ledger, home, 5); Assert.True(less < worth);
    }

    // ---------------------------------------------------------------- K-06, K-22: the spread and the standing order said truly

    [Fact]
    public void K06_TheTerms_AreThePricesTheMarketCharges_AndSayWhereTheNarrowSpreadIsBuilt()
    {
        var (_, w, mine) = Start(); var t = Content.Trade;
        foreach (var h in w.HoldingsOf(mine.Id)) h.Buildings.RemoveAll(b => t.Holdings.ExchangeBuildings.Contains(b));
        var tt = TradeTermsOf.For(w, t, mine.Id);
        Assert.Equal(MarketSystem.SpreadPct(w, t, mine.Id), tt.SpreadPct);
        Assert.Equal(tt.Raw, tt.Parts.Sum(p => p.Pct));   // every law that moves the price named, the rest as "other terms"
        double price = MarketSystem.PriceOf(w, t.Market, Resource.Materials);
        Assert.Equal(MarketSystem.BuyPrice(w, t, mine.Id, Resource.Materials), price * tt.BuyFactor, 6);
        Assert.Equal(MarketSystem.SellPrice(w, t, mine.Id, Resource.Materials), price * tt.SellFactor, 6);
        if (!tt.OwnMarket)
        {
            foreach (var id in t.Holdings.ExchangeBuildings) Assert.Contains(t.Holdings.Building(id)!.Name, tt.Narrow);
            Assert.Contains("free-port decree is a harbour law", tt.Narrow);
            Assert.Contains(tt.Narrow, tt.Terms);
        }
        Assert.Contains($"{t.Market.Rules.SpreadPct}% spread", TradeTermsOf.Opens(t, "patronage_office"));
        Assert.Equal("", TradeTermsOf.Opens(t, "free_port_nonexistent"));
        // a Patronage Office of the house's own: the narrow spread, said where it comes from, and no line about building one
        w.HoldingsOf(mine.Id).First(h => h.IsPlanet).Buildings.Add("patronage_office");
        var own = TradeTermsOf.For(w, t, mine.Id);
        Assert.True(own.OwnMarket); Assert.Equal(t.Market.Rules.SpreadPct, own.SpreadPct); Assert.Equal("", own.Narrow);
        Assert.Contains(t.Holdings.Building("patronage_office")!.Name, own.Terms);
    }

    [Fact]
    public void K22_AStandingOrderTheHouseCannotPayFor_IsSaidAtItsPrice()
    {
        var (_, w, mine) = Start(); var t = Content.Trade; mine.Treasury.Credits = 0; mine.Treasury.Coin = 0;
        var o = new StandingOrder { HouseId = mine.Id, Good = Resource.Materials, Sell = false, Units = 1 };
        var full = MarketSystem.QuoteBuy(w, t, mine.Id, Resource.Materials, 1);
        Assert.True(full.Exact > 0);
        Assert.Equal($"At this year's price it would cost {Money.Exact(full.Exact)}; the house cannot pay it now.", StandingOrders.PreviewSays(w, t, o));
        mine.Treasury.Credits = 100000;
        Assert.Equal($"At this year's price it would cost {Money.Exact(full.Exact)}.", StandingOrders.PreviewSays(w, t, o));
    }

    // ---------------------------------------------------------------- K-12, K-13, K-14: dividends, bonds and loans to the single credit

    [Fact]
    public void K12_TheDividendForecast_IsTheLedgersLine_ToTheSingleCredit()
    {
        var (tc, w, mine) = Start(); var cs = tc.Companies!; var b = Venture(w, mine); mine.Treasury.Influence = 9;
        Assert.True(Do(w, new IncorporateCommand(w.ProtagonistId, b.Id, "", cs)));
        var co = w.Companies.Single(c => !c.Chartered);
        co.LastDividend = 7; co.Holders.Clear(); co.Holders[mine.Id] = 100; co.Holders[Company.Public] = 3; co.Shares = 103;
        long due = CompanySystem.DividendDue(co, mine.Id); Assert.Equal(7L * 100 * 100 / 103, due);
        var line = tc.Economy!.Compute(w, mine.Id, tc.Fleets).Lines.Single(l => l.Source == $"dividend · {co.Name}");
        Assert.Equal(due, (long)line.Delta.Credits * Money.PerUnit + line.Delta.Coin);
        Assert.Equal(w.Companies.Sum(c => CompanySystem.DividendDue(c, mine.Id)), CourtProjection.Build(tc, Content).Exchange!.DividendsDue);
    }

    [Fact]
    public void K13_AWarBond_PaysItsStatedCoupon_AndIsRepaidInFull_AndListedAsRepaid()
    {
        var (tc, w, mine) = Start(); var cs = tc.Companies!; var chair = RegionSystem.CapitalHolder(w)!;
        Assert.NotEqual(mine.Id, chair.Id);
        var n = w.Nations.OrderBy(x => x.Id, StringComparer.Ordinal).First(); n.AtWar = false; n.SubduedUntil = 0;
        var bond = new Bond { Id = "bond_k13", HolderId = mine.Id, NationId = n.Id, Face = 20, YieldPct = 6, Bought = w.Turn };
        w.Bonds.Add(bond);
        Assert.Equal(120, CompanySystem.Coupon(bond));   // 6% of 2,000 is 120
        var line = tc.Economy!.Compute(w, mine.Id, tc.Fleets).Lines.Single(l => l.Source == "interest on war bonds");
        Assert.Equal(120, (long)line.Delta.Credits * Money.PerUnit + line.Delta.Coin);
        Assert.Equal(20, CompanySystem.RepaidOf(bond, false)); Assert.Equal(22, CompanySystem.RepaidOf(bond, true));
        chair.Treasury.Credits = 100; int before = mine.Treasury.Credits;
        cs.Tick(w);
        Assert.DoesNotContain(bond, w.Bonds); Assert.Contains(bond, w.BondsRepaid);
        Assert.Equal(w.Turn, bond.Repaid); Assert.Equal(20, bond.RepaidSum); Assert.Equal(before + 20, mine.Treasury.Credits);
        var shown = CourtProjection.Build(tc, Content).Exchange!.Bonds.Single(x => x.Id == bond.Id);
        Assert.Equal(w.Turn, shown.Repaid); Assert.Equal(20, shown.RepaidSum);
    }

    [Fact]
    public void K14_ALoanAtTenInTheHundred_OwesTenInTheHundred()
    {
        Assert.Equal(550, Lending.OwedExact(5, 10));
        Assert.Equal(1100, Lending.OwedExact(10, 10));
        Assert.Equal("200 a year for 2 years, then 150 the year after", Lending.Schedule(5, 2, 50));
        Assert.Equal("550 this year clears it", Lending.Schedule(5, 5, 50));
    }

    // ---------------------------------------------------------------- K-15, K-16, K-17: the reports say what they do

    [Fact]
    public void K15_TheOfferForShares_NamesTheVenturesThatPass_AndPaysAQuarterOverTheirWorth()
    {
        var (_, w, mine) = Start(); var me = w.Protagonist!;
        foreach (var kind in new[] { "trading_company", "commodity_warehouse", "insurance_house", "mercenary_company" }) Venture(w, mine, kind);
        var choice = Content.Event("buyout_offer")!.Choice("take_the_shares")!;
        var sale = choice.Effects.OfType<SellVenturesEffect>().Single(); Assert.Equal(3, sale.Of); Assert.Equal(125, sale.Pct);
        var ctx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var own = w.BusinessesOf(mine.Id).Where(b => b.CompanyId.Length == 0).ToList();
        var plan = sale.Plan(ctx);
        Assert.Equal((own.Count + 2) / 3, plan.Count);
        Assert.True(plan.Max(x => x.Worth) <= own.Where(b => plan.All(p => p.Venture.Id != b.Id)).Select(b => new Economy(Content.Holdings, Content.Businesses, Content.Policies).VentureWorth(w, b)).DefaultIfEmpty(int.MaxValue).Min());
        int price = plan.Sum(x => x.Worth) * 125 / 100; Assert.Equal(price, sale.Price(ctx));
        string stakes = ChoiceStakes.Of(choice, ctx, me);
        Assert.All(plan, x => Assert.Contains(x.Venture.Name, stakes));
        Assert.Contains(Money.Show(plan.Sum(x => x.Worth)), stakes);
        int credits = mine.Treasury.Credits;
        sale.Apply(ctx);
        Assert.Equal(credits + price, mine.Treasury.Credits);
        Assert.All(plan, x => Assert.False(w.Businesses.ContainsKey(x.Venture.Id)));
    }

    [Fact]
    public void K16_ReadingTheProspectus_GivesTheCompany_ItsEarnings_ItsPrice_TheFloatAndTheYield()
    {
        var (tc, w, mine) = Start(); var cs = tc.Companies!; var rival = Rival(w, mine);
        var b = Venture(w, rival); var co = cs.Incorporate(w, rival, b);
        co.LastEarnings = 9; co.LastDividend = 4;
        cs.Float(w, co, 10);
        Assert.Contains(CompanySystem.FloatedFlag, w.WorldFlags);
        string p = ReportFacts.Prospectus(w);
        Assert.Contains(co.Name, p); Assert.Contains(rival.Name, p);
        Assert.Contains($"10 of its {co.Shares} shares are on the float", p);
        Assert.Contains(Money.Exact((long)Math.Round(co.Price * Money.PerUnit)), p);
        Assert.Contains("% on what its shares are worth", p);
        var ev = Content.Event("a_rival_lists")!;
        Assert.Equal(p, ReportFacts.ChoiceSays(w, ev, ev.Choice("note_it")!));
        Assert.Equal("", ReportFacts.ChoiceSays(w, Content.Event("buyout_offer")!, Content.Event("buyout_offer")!.Choice("refuse")!));
    }

    [Fact]
    public void K17_TheSkimmerMagnates_PromisesOnlyTheTanksItGives_AndNamesTheVentureThatKeepsThemComing()
    {
        var text = Content.Text("the_skimmer_barons")!.ChoiceOf("raise_skimmers", 0)!;
        Assert.Contains("six tanks this once", text);
        Assert.Contains(Content.Businesses.Def("skimmer_fleet")!.Name, text);
        var gives = Content.Event("the_skimmer_barons")!.Choice("raise_skimmers")!.Effects.OfType<AdjustResourceEffect>().Single(e => e.ResourceKey == Resource.Helium3);
        Assert.Equal(6, gives.Delta);
    }

    // ---------------------------------------------------------------- K-19: one claim a belt, marked

    [Fact]
    public void K19_AStakedBelt_IsMarkedAsTheHouses_AndTheListKeepsItsOrder()
    {
        var (tc, w, mine) = Start(); mine.Treasury.Credits = 5000; mine.Treasury.Materials = 100;
        var before = CourtProjection.Build(tc, Content).Claims!;
        var open = before.First(c => c.Refusal == null && !c.Mine);
        Assert.True(Do(w, new StakeClaimCommand(w.ProtagonistId, open.SystemId, Content.Holdings, Content.Businesses)));
        var after = CourtProjection.Build(tc, Content).Claims!;
        Assert.Equal(before.Select(c => c.SystemId), after.Select(c => c.SystemId));
        var staked = after.Single(c => c.SystemId == open.SystemId);
        Assert.True(staked.Mine); Assert.NotNull(staked.Refusal); Assert.Equal(open.Staked + 1, staked.Staked);
    }
}
