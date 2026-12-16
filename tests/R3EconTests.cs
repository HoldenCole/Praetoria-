using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 3 of the persona loop, the economy's brief: one price a good in a moment, read alike by every screen (the Paradox
/// player's bugs 11 to 15); money that adds up (a stake paid in shares, the quaestor's accounts, a gift's favour, an appeal that pays
/// back what was paid and is written on the record: the political player's 18, 19, 28, 33 and 35, the war player's 13); a world's growth
/// held to the rule (the Paradox player's 26); and what lasts to spend on late (a foundation, beacons on the lanes, a hall of the house).</summary>
public class R3EconTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private const string He = Resource.Helium3, Mat = Resource.Materials;
    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != PirateSystem.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static void Year(TurnController tc) { tc.EndTurn(); foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); } }
    private static string Razor(string name) => File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", name));
    private static Edict Ceiling(World w, string good, int pct) =>
        new() { Id = "r3_" + good, DefId = "price_edict", Name = "An edict of maximum prices", TargetId = good, Since = w.Turn, Until = w.Turn + 2, Effects = new() { [EdictSystem.PriceCeiling] = pct } };

    // ---------------------------------------------------------------- paradox 11 and 12: one price a good, every screen

    [Fact]
    public void P12_UnderAPriceCeiling_TheTopBarTheExchangeAndTheWorthReadOnePrice_AndAStoreIsItsCountTimesTheUnitShown()
    {
        var (tc, w, _, _, _) = Start();
        var d = Content.Market.Good(He)!; var g = MarketSystem.Of(w, Content.Market).Goods[He]; g.Price = d.Base * 2.5;
        w.Edicts.Add(Ceiling(w, He, 125));
        double settled = MarketSystem.PriceOf(w, Content.Market, He);
        Assert.Equal(d.Base * 1.25, settled, 9);
        // the Exchange's Goods tab, the top bar, the worth of a bundle and what it was worth "this year" all read the one figure
        Assert.Equal(settled, Economy.WorthOf(w, He), 9);
        var ahead = YearAhead.For(tc, Content)!; Assert.Equal(settled, ahead.PriceOf(He), 9);
        var line = CourtProjection.Build(tc, Content).Market!.Goods.Single(x => x.Id == He); Assert.Equal(settled, line.Price, 9);
        var bundle = new Resources(); bundle.Set(He, 3);
        Assert.Equal(Economy.WorthOf(w, bundle), MarketSystem.WorthAgo(w, bundle, 0), 9);
        // a stock is the unit shown times its count: 2 at 763 is 1,526, not 1,527 (paradox 11)
        long unit = (long)Math.Round(settled * Money.PerUnit, MidpointRounding.AwayFromZero);
        Assert.Equal(unit, ahead.UnitOf(He)); Assert.Equal(unit, Economy.UnitExact(w, He)); Assert.Equal(2 * unit, ahead.WorthOfStock(He, 2));
        string says = ahead.WorthSays(He, 2);
        Assert.Contains($"a unit is worth {Money.Exact(unit)} credits", says); Assert.Contains($"come to {Money.Exact(2 * unit)}", says);
        // a world loaded from a save that kept no base price is given it, and the ceiling holds there too
        g.Base = 0; Assert.Equal(d.Base * 2.5, Economy.WorthOf(w, He), 9);
        _ = new TurnController(w, Content);
        Assert.Equal(d.Base, w.Market!.Goods[He].Base, 9); Assert.Equal(settled, Economy.WorthOf(w, He), 9);
    }

    // ---------------------------------------------------------------- paradox 13: a payback at one price

    [Fact]
    public void P13_AFoundableVenturesPaybackRange_IsAtTheHousesPrice_AndHoldsTheOneFigurePayback()
    {
        var (tc, w, _, mine, _) = Start(); mine.Treasury.Credits = 100_000;
        for (int y = 0; y < 3; y++) Year(tc);
        var options = CourtProjection.Build(tc, Content).Ventures!;
        Assert.NotEmpty(options);
        foreach (var o in options.Where(o => o.RangeSays.Length > 0))
        {
            // the range is reckoned at the house's price, as the column's one figure is, and names that figure as this year's
            Assert.Contains("at the price your house would get", o.RangeSays);
            if (o.PaybackYears < int.MaxValue) Assert.Contains($"{Money.SignedExact(o.EarnsExact)}, {o.Payback}.", o.RangeSays);
        }
    }

    // ---------------------------------------------------------------- paradox 14 and 15: a staked belt, the levy on the button

    [Fact]
    public void P14_AStakedBelt_ShowsNoPriceOnItsButton()
    {
        string page = Razor("ExchangeVentures.razor");
        Assert.Contains("@if (claim.Mine) { <Plate Label=\"Staked\"", page);
    }

    [Fact]
    public void P15_ASaleToAnotherHouse_SaysTheLevy_AndTheButtonShowsWhatComesToTheHouse()
    {
        var (tc, w, me, mine, ctx) = Start(); var t = tc.HouseTrade;
        if (!w.Laws.TryGetValue(PolicySystem.SenateHolder, out var set)) w.Laws[PolicySystem.SenateHolder] = set = new Dictionary<string, string>();
        set["navigation_act"] = "levy";
        var chair = RegionSystem.CapitalHolder(w)!; Assert.NotEqual(chair.Id, mine.Id);
        foreach (var h in Others(w, mine)) { h.Treasury.Materials = 0; h.Treasury.Credits = Math.Max(h.Treasury.Credits, 5000); }
        mine.Treasury.Materials = 50;
        var buyer = Others(w, mine).First(h => h.Id != chair.Id && HouseTradeSystem.WontTrade(w, mine, h) == null && t.SellQuote(w, me, h, Mat, 5).Refusal == null);
        var q = t.SellQuote(w, me, buyer, Mat, 5); Assert.Null(q.Refusal);
        long levy = HouseTradeSystem.Levy(w, mine, q.Exact); Assert.True(levy > 0);
        Assert.Equal(levy, q.Levy); Assert.Equal(q.Exact - levy, q.Net);
        Assert.Contains($"for {Money.Exact(q.Exact)} credits", t.SellSays(w, mine, buyer, Mat, 5));
        Assert.Contains($"The chair's levy takes {Money.Exact(levy)} of it, so {Money.Exact(q.Exact - levy)} comes to your house.", t.SellSays(w, mine, buyer, Mat, 5));
        long before = mine.Treasury.Total;
        Assert.True(tc.Executor.TryExecute(new HouseTradeCommand(me.Id, HouseTradeCommand.Sell, buyer.Id, t, Mat, 5), ctx));
        Assert.Equal(before + q.Net, mine.Treasury.Total);   // the button's figure is what came to the treasury
        Assert.Contains("Money.Exact(sq.Net)", Razor("HousesScreen.razor"));
    }

    [Fact]
    public void P15_AHousesWordOfABargain_IsSentAtTheYearsPrice_TheOneItsPageShows()
    {
        var (tc, w, me, mine, _) = Start(); var t = tc.HouseTrade;
        string? told = null; House? from = null;
        for (int y = 0; y < 12 && told == null; y++)
        {
            foreach (var h in Others(w, mine)) { h.Treasury.Helium3 = 0; h.Treasury.Credits = Math.Max(h.Treasury.Credits, 3000); w.Relationship(Economy.HeadOf(w, h)!.Id, me.Id).Disposition = 40; }
            mine.Treasury.Helium3 = 200; int had = w.Counter(HouseTradeSystem.OffersKey);
            Year(tc);
            if (w.Counter(HouseTradeSystem.OffersKey) > had && w.News.LastOrDefault(n => n.Text.Contains("is short of helium-3") && n.Text.Contains("under Trade")) is { } n)
            { told = n.Text; from = w.House(n.SubjectId); }
        }
        Assert.True(told != null && from != null, "no house sent word of a bargain in twelve years");
        // the year's prices were set before the word was sent: the price in it is the one its page shows now
        Assert.Contains($"at {Money.Exact(t.UnitPays(w, from!, mine, He))} a unit", told);
    }

    // ---------------------------------------------------------------- politics 28: a stake paid in shares

    [Fact]
    public void Pol28_AStakeForAVentureBuiltOverYears_SaysItIsPaidAShareAYear()
    {
        var def = Content.Businesses.Def("shipyard_company")!; Assert.Equal(2, def.BuildTurns);
        string shares = AmbitionSystem.StakeShares(def);
        Assert.StartsWith("paid a share a year over the 2 years it takes to build (", shares);
        Assert.EndsWith($"{Money.Credits(ProjectSystem.Schedule(def.Cost, 2)[0].Credits)} now)", shares);
        Assert.Equal(def.Cost.Credits, ProjectSystem.Schedule(def.Cost, 2).Sum(s => s.Credits));   // the shares come to the stake
        Assert.Contains("paid a share a year as it was built", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "AmbitionSystem.cs")));
    }

    // ---------------------------------------------------------------- politics 33: nothing over, nothing to take

    [Fact]
    public void Pol33_AccountsThatBalance_HaveNoFavourToTake()
    {
        var (_, w, me, _, _) = Start();
        var b = new OfficeBusiness { Id = "acc_r3", RungId = "quaestor", HolderId = me.Id, Kind = LadderSystem.Accounts, Turn = w.Turn, Stake = 0 };
        w.OfficeWork.RemoveAll(x => x.HolderId == me.Id); w.OfficeWork.Add(b);
        Assert.Equal(0, LadderSystem.FavourSum(b));
        Assert.Equal("the accounts balance to the credit: there is nothing over to take", LadderSystem.DecideRefusal(w, me, LadderSystem.Favour));
        Assert.StartsWith("The accounts balance to the credit", LadderSystem.ChoiceSays(w, b, LadderSystem.Favour));
        Assert.Null(LadderSystem.DecideRefusal(w, me, LadderSystem.Straight));
        // a grasping holder does not take what is not there
        var grasping = new Character { Id = "q_r3", Name = "Quintus", HouseId = me.HouseId, Alive = true }; grasping.NatureTraits.Add("Ruthless");
        Assert.NotEqual(LadderSystem.Favour, LadderSystem.Inclination(w, grasping, b));
        // with a surplus, the favour is the surplus, and the words say it
        b.Stake = 6; Assert.Null(LadderSystem.DecideRefusal(w, me, LadderSystem.Favour)); Assert.Equal(6, LadderSystem.FavourSum(b));
        Assert.Contains(Money.Credits(6), LadderSystem.ChoiceSays(w, b, LadderSystem.Favour));
    }

    // ---------------------------------------------------------------- politics 35: a gift is never had back whole

    [Fact]
    public void Pol35_AFavourAGiftMade_IsCalledInForAQuarterOfTheGift_AndSaysSo()
    {
        var (tc, w, me, mine, _) = Start(); var ds = tc.Dealings; mine.Treasury.Credits = 20_000;
        var theirs = Others(w, mine).First(h => ds.GiftOwes(w, h, 40) && !WealthSystem.FavourOwed(w, h.Id, mine.Id));
        Assert.Contains($"Called in for coin, that favour fetches {Money.Credits(10)}, a quarter of the gift, and no more.", ds.GiftSays(w, theirs, 40));
        ds.Gift(w, me, theirs, 40);
        Assert.True(WealthSystem.FavourOwed(w, theirs.Id, mine.Id));
        Assert.Equal(10, WealthSystem.CoinCall(w, theirs.Id, mine.Id));   // a quarter of 4,000
        Assert.Equal($", a quarter of the {Money.Credits(40)} your house gave as a gift", WealthSystem.CoinCallWhy(w, theirs.Id, mine.Id, owerIsYou: false));
        theirs.Treasury.Credits = 5000; long before = mine.Treasury.Total;
        WealthSystem.Call(w, me, theirs, WealthSystem.ForMoney);
        Assert.Equal(before + 10 * Money.PerUnit, mine.Treasury.Total); Assert.False(WealthSystem.FavourOwed(w, theirs.Id, mine.Id));
        // a later favour owed for something else is not capped by the old gift
        WealthSystem.OweFor(w, theirs.Id, mine.Id); Assert.Equal(WealthSystem.FavourCredits, WealthSystem.CoinCall(w, theirs.Id, mine.Id));
        // the plate on the purse panel names the true figure, not the one for a favour asked as a vote
        Assert.Contains("WealthSystem.CoinCall(w, ohid, w.Protagonist!.HouseId)", Razor("WealthPanel.razor"));
    }

    // ---------------------------------------------------------------- politics 18 and 19, war 13: an appeal pays back what was paid

    [Fact]
    public void Pol18_AnOverturnedRuling_PaysBackWhatWasPaid_AndTheRecordSaysItWasOverturned()
    {
        var (tc, w, me, mine, ctx) = Start(); me.CareerTrack = "law"; me.CareerRank = LadderSystem.JusticeRank;
        var houses = Others(w, mine); var wronged = houses[0]; var winner = houses[1];
        var praetor = w.Characters.Values.First(c => c.Alive && c.HouseId == houses[2].Id);
        // a ruling against the law: 1,500 turned on it, and the loser's treasury held 300
        var bent = new OfficeBusiness { Id = "bent_r3", RungId = "praetor", HolderId = praetor.Id, Kind = LadderSystem.Case, Turn = w.Turn, HouseA = wronged.Id, HouseB = winner.Id, RightId = wronged.Id,
            Choice = LadderSystem.Gift, WinnerId = winner.Id, Stake = 15, Paid = 3, Weight = 3 };
        w.OfficeWork.Add(bent);
        var ruled = new JudgmentRecord { Turn = w.Turn, Judge = praetor.Name, WinnerId = winner.Id, LoserId = wronged.Id, Sum = 3, Set = 15, Kind = "suit", Stake = 15, How = "ruled against the plain reading of the law" };
        w.Judgments.Add(ruled);
        w.Turn++; LadderSystem.Tick(w, Content.Offices, Content.Policies);
        var appeal = LadderSystem.DutyOf(w, me.Id, LadderSystem.Appeal)!; Assert.NotNull(appeal);
        Assert.Equal(3, appeal.Paid); Assert.Equal(3, LadderSystem.PaidBack(appeal));
        Assert.Contains($"pays back the {Money.Credits(3)} {wronged.Name} paid of the {Money.Credits(15)} it was ordered to pay", LadderSystem.DutyChoiceSays(w, Content.Policies, appeal, LadderSystem.Overturn));
        wronged.Treasury.Credits = 20; winner.Treasury.Credits = 40;
        Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.Appeal, LadderSystem.Overturn, Content.Offices, Content.Policies), ctx));
        Assert.Equal(23, wronged.Treasury.Credits); Assert.Equal(37, winner.Treasury.Credits);   // 300 back, not 3,000
        Assert.Equal(w.Turn, ruled.Overturned); Assert.Equal(3, ruled.Repaid);
        Assert.Equal($"overturned on appeal in year {w.Turn}: you were paid back {Money.Credits(3)}", LadderSystem.OverturnedSays(ruled, wronged.Id));
        Assert.Equal($"overturned on appeal in year {w.Turn}: you paid back {Money.Credits(3)}", LadderSystem.OverturnedSays(ruled, winner.Id));
        Assert.Contains("LadderSystem.OverturnedSays", Razor("CourtsPanel.razor"));
        Assert.DoesNotContain("as much again", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "text", "ladder.json")));
    }

    // ---------------------------------------------------------------- paradox 26: a world's growth

    [Fact]
    public void P26_AWorldOfFifteenPoints_IsHeldToThreeInTheHundred_AndAColonyStillFillsBySettlers()
    {
        // Lesser Marrow: 456 million, about fifteen points, with the laws of a free port (a growth of four)
        var marrow = new Holding { Population = 15 };
        Assert.Equal(45, Economy.GrowthHundredths(marrow, 4));   // 0.45 of a point, where it was a whole point
        Assert.Equal(45, Economy.GrowthHundredths(marrow, 2));   // and at the usual two, a little less than 0.5
        for (int y = 0; y < 15; y++) marrow.Population += Economy.Grow(marrow, 4);
        Assert.InRange(marrow.Population, 20, 23);   // was 30 in fifteen years: 456 million to 1.8 billion; now about a doubling of the citizens
        // a colony of ten points or fewer fills as before
        Assert.Equal(4 * Economy.GrowthFloor, Economy.GrowthHundredths(new Holding { Population = Economy.SettledAt }, 4));
        Assert.Equal(33, Economy.GrowthHundredths(new Holding { Population = Economy.SettledAt + 1 }, 4));
        // a world of forty at the usual growth is as it was
        Assert.Equal(80, Economy.GrowthHundredths(new Holding { Population = 40 }, 2));
    }

    // ---------------------------------------------------------------- what lasts, late

    [Fact]
    public void Late_AFoundation_RaisesItsEstatesMarkForGood_OneOfEachAndOneAYear()
    {
        var (tc, w, me, mine, ctx) = Start(); mine.Treasury.Credits = 50_000; var cat = Content.Policies;
        var found = new FoundInstitutionCommand(me.Id, "merchants", cat); Assert.Null(found.Refusal(ctx));
        Assert.StartsWith($"A school of navigation, kept in your house's name, for {Money.Credits(LateSinks.FoundationCost)}: the merchants think {LateSinks.FoundationMark} the better of your house", LateSinks.FoundSays(w, mine, "merchants", cat));
        int legit = mine.Legitimacy; long before = mine.Treasury.Total;
        Assert.True(tc.Executor.TryExecute(found, ctx));
        Assert.Equal(before - LateSinks.FoundationCost * Money.PerUnit, mine.Treasury.Total); Assert.Equal(Math.Min(100, legit + LateSinks.FoundationLegitimacy), mine.Legitimacy);
        Assert.StartsWith("your house founded a school of navigation in year", new FoundInstitutionCommand(me.Id, "merchants", cat).Refusal(ctx));
        Assert.Equal("your house has founded one this year", new FoundInstitutionCommand(me.Id, "commons", cat).Refusal(ctx));
        // the approval moves toward a mark 15 higher, 3 a year, and stays there
        w.WorldCounters["estate_offset:merchants"] = 0;
        int mark = Math.Clamp(PolicySystem.LawOpinion(w, cat, mine.Id, "merchants") + LateSinks.FoundationMark, -100, 100);
        for (int y = 0; y < 70; y++) PolicySystem.Tick(w, cat);
        Assert.Equal(mark, PolicySystem.Approval(w, mine.Id, "merchants"));
        // the Chancery's estate card says why
        var chancery = CourtProjection.Build(tc, Content).Chancery!; var card = chancery.Estates.Single(e => e.Id == "merchants");
        Assert.Contains("a school of navigation your house founded in year", card.LawsSay);
        w.Turn++; Assert.Null(new FoundInstitutionCommand(me.Id, "commons", cat).Refusal(new CommandContext(w, TestContent.Rng())));
    }

    [Fact]
    public void Late_BeaconsOnALanesRegion_LowerItsLawlessnessAtOnceAndEveryYear_TwoToARegion()
    {
        var (tc, w, me, mine, ctx) = Start(); mine.Treasury.Credits = 50_000;
        var region = w.Galaxy!.ReachRegions.OrderBy(r => r.Id, StringComparer.Ordinal).First(); var state = RegionSystem.StateOf(w, region.Id); state.Lawlessness = 50;
        var raise = new RaiseBeaconsCommand(me.Id, region.Id); Assert.Null(raise.Refusal(ctx));
        Assert.StartsWith($"A chain of beacons and watch-stations along the lanes of {region.Name}, for {Money.Credits(LateSinks.BeaconCost)}: its lawlessness falls by 5 at once, from 50 to 45", LateSinks.BeaconSays(w, mine, region.Id));
        long before = mine.Treasury.Total;
        Assert.True(tc.Executor.TryExecute(raise, ctx));
        Assert.Equal(45, state.Lawlessness); Assert.Equal(1, LateSinks.Beacons(w, region.Id)); Assert.Equal(before - LateSinks.BeaconCost * Money.PerUnit, mine.Treasury.Total);
        Assert.Equal(LateSinks.BeaconMoreCost, LateSinks.BeaconCostIn(w, region.Id));
        Assert.Equal("your house has raised a chain this year", new RaiseBeaconsCommand(me.Id, region.Id).Refusal(ctx));
        // a year with the chain against the same year without it: two less
        int allegiance = state.Allegiance;
        state.Lawlessness = 50; tc.Regions.Tick(w); int with = state.Lawlessness;
        w.WorldCounters.Remove(LateSinks.BeaconsKey(region.Id)); state.Lawlessness = 50; state.Allegiance = allegiance; tc.Regions.Tick(w); int without = state.Lawlessness;
        Assert.Equal(without - LateSinks.BeaconRelief, with);
        // two chains to a region
        w.WorldCounters[LateSinks.BeaconsKey(region.Id)] = LateSinks.BeaconsMost; w.Turn++;
        Assert.Equal($"{region.Name} has its {LateSinks.BeaconsMost} chains of beacons already", new RaiseBeaconsCommand(me.Id, region.Id).Refusal(new CommandContext(w, TestContent.Rng())));
    }

    [Fact]
    public void Late_AHallOfTheHouse_HoldsItsLegitimacyAtTheFloorAsEachYearOpens()
    {
        var (tc, w, me, mine, ctx) = Start(); mine.Treasury.Credits = 50_000;
        var hall = new BuildHallCommand(me.Id); Assert.Null(hall.Refusal(ctx));
        int legit = mine.Legitimacy;
        Assert.True(tc.Executor.TryExecute(hall, ctx));
        Assert.Equal(Math.Min(100, legit + LateSinks.HallLegitimacy), mine.Legitimacy); Assert.True(LateSinks.HasHall(w, mine.Id));
        Assert.StartsWith("your house built its hall in year", new BuildHallCommand(me.Id).Refusal(ctx));
        // ruin: the hall holds it up as the year opens, entered in the book under Works
        mine.Legitimacy = 10; LateSinks.Year(w);
        Assert.Equal(LateSinks.HallFloor, mine.Legitimacy);
        Assert.Equal(mine.Legitimacy, mine.LegitimacyRecord.Reckoned);
        mine.Legitimacy = 40; LateSinks.Year(w); Assert.Equal(40, mine.Legitimacy);   // above the floor it does nothing
    }

    [Fact]
    public void Late_TheSpendsTab_DrawsAgainAfterEveryAct_AndTheEndowmentsSayTheyShareTheYear()
    {
        var (_, w, _, _, _) = Start();
        Assert.EndsWith("One gift a year, of whichever size.", LateSinks.EndowSays(w, LateSinks.Small));
        string page = Razor("Spends.razor");
        Assert.Contains("@implements IDisposable", page); Assert.Contains("G.Changed += Redraw", page);
        Assert.Contains("FoundInstitutionCommand", page); Assert.Contains("RaiseBeaconsCommand", page); Assert.Contains("BuildHallCommand", page);
    }
    // ---------------------------------------------------------------- war player, round 3: fuel at the price it is bought at

    [Fact]
    public void Fuel_ThePlannersPrice_IsWhatTheLedgersBuyButtonCharges()
    {
        var (_, w, me, mine, _) = Start(); mine.Treasury.Credits = 50_000;
        long button = new BuyGoodCommand(me.Id, He, 3, Content.Trade).Quote(w).Exact;
        Assert.True(button > 0); Assert.Equal(button, FuelPlan.BuyExact(w, Content.Trade, mine.Id, 3));
        Assert.True(button / 3 > (long)Math.Round(MarketSystem.PriceOf(w, Content.Market, He) * Money.PerUnit), "the house buys above the market's price, with its spread");
        var plan = FuelPlan.For(w, Content.Fleets, mine.Id, 0);
        string says = FuelPlan.PriceSays(w, Content.Trade, mine.Id, plan);
        Assert.StartsWith($"Bought on the Exchange now, 3 units cost {Money.Exact(button)}, {Money.Exact(button / 3)} a unit with your house's spread", says);
        Assert.Contains($"a year at war {Money.Exact(FuelPlan.BuyExact(w, Content.Trade, mine.Id, plan.BillAtWar))}", says);
        Assert.Contains("FuelPlan.PriceSays(w, c.Trade, house.Id, plan)", Razor("FuelPlanner.razor"));
    }
    // ---------------------------------------------------------------- politics 32: a dowry her purse could no longer meet

    [Fact]
    public void Pol32_ABridesShare_IsSaidAsHerPurseStandsNow_AndABrokePurseIsNamedOnTheBooksLine()
    {
        var (_, w, _, mine, _) = Start();
        var theirs = Others(w, mine)[0];
        var bride = new Character { Id = "r3_bride", Name = "Test Bride", HouseId = mine.Id, Age = 22, Sex = "female", Purse = 6 }; w.Characters[bride.Id] = bride; mine.Members.Add(bride.Id);
        mine.Treasury.Credits = 5000; mine.DowryFromPurse = false;
        var pay = CourtshipSystem.DowryPays(w, bride, 25);
        Assert.Equal(3, pay.Hers); Assert.Equal(22, pay.Treasury);
        Assert.Equal($"The dowry of {bride.Name}, to {theirs.Name}", CourtshipSystem.DowryBooked(w, bride, mine, theirs, pay));
        // lost at the tables before the wedding: nothing of her own, and the line in the book says why the treasury paid it all
        bride.Purse = -3; pay = CourtshipSystem.DowryPays(w, bride, 25);
        Assert.Equal(0, pay.Hers); Assert.Equal(25, pay.Treasury);
        Assert.Equal($"The dowry of {bride.Name}, to {theirs.Name}, all from the treasury: {bride.Name}'s own purse is in debt", CourtshipSystem.DowryBooked(w, bride, mine, theirs, pay));
        Assert.Contains("of her own toward it, as her purse stands now", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Core", "Systems", "CourtshipSystem.cs")));
    }
}
