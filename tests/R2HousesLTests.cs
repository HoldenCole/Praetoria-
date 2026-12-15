using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2, area L (docs/WEALTH.md): the other houses' purses, trade between houses, loans and gifts, what a
/// house's wealth counts, and what a rich house can do with its coin and clout late in the game.</summary>
public class R2HousesLTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private const string Mat = Resource.Materials;
    private sealed record Game(TurnController Tc, World W, House Mine, Character Me, CommandContext Ctx)
    {
        public IEnumerable<House> Others => TheHouses.Of(W).Where(h => h.Id != Mine.Id && Economy.HeadOf(W, h)?.Alive == true).OrderBy(h => h.Id, StringComparer.Ordinal);
        public void Do(ICommand c, string? why) => Assert.True(Tc.Executor.TryExecute(c, Ctx), why);
    }
    private static Game Start(ulong seed = 5, int credits = 100, string scenario = "the_old_lion")
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed); var tc = new TurnController(w, Content);
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; mine.Treasury.Credits = credits; w.Turn = 3;
        return new Game(tc, w, mine, me, new CommandContext(w, WorldBuilder.RngFor(w)));
    }
    private static void Year(TurnController tc) { foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); } tc.EndTurn(); }
    private static void SetLaw(World w, string law, string option)
    {
        if (!w.Laws.TryGetValue(PolicySystem.SenateHolder, out var set)) w.Laws[PolicySystem.SenateHolder] = set = new Dictionary<string, string>();
        set[law] = option;
    }
    private static Project Build(House h, string id, int credits) => new() { Id = id, OwnerId = h.Id, Name = "Shipyard", Cost = new Resources { Credits = credits } };

    // ---------------------------------------------------------------- L-01 · solvent houses

    /// <summary>Ten years played passively: the other houses keep a reserve and spend above it, so most could pay a judgment of 1,000
    /// credits, and coin is a fair part of what they are worth (docs/WEALTH.md, "Houses that keep a reserve").</summary>
    [Fact]
    public void L01_TheOtherHouses_KeepAReserve_AndMostCouldPayAJudgmentOfAThousandByYearTen()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 1); var tc = new TurnController(w, Content);
        while (w.Turn < 10 && !w.IsDynastyDead) Year(tc);
        var mine = w.Protagonist?.HouseId;
        var others = TheHouses.Of(w).Where(h => h.Id != mine && Economy.HeadOf(w, h) != null).ToList();
        Assert.True(others.Count >= 5, $"only {others.Count} other houses");
        int pay = others.Count(h => h.Treasury.Credits >= 10);
        Assert.True(pay * 4 >= others.Count * 3, $"only {pay} of {others.Count} could pay a judgment of 1,000");
        var coin = others.Select(h => h.Wealth > 0 ? 100L * Math.Max(0, h.Treasury.Credits) / h.Wealth : 0).OrderBy(x => x).ToList();
        Assert.True(coin[coin.Count / 2] >= 10, $"coin is {coin[coin.Count / 2]} in the hundred of the middle house's worth");
        Assert.All(others, h => Assert.True(NpcPurse.Reserve(w, h, tc.Economy!, tc.Fleets) >= NpcPurse.Least));
    }

    // ---------------------------------------------------------------- L-02 · one price a unit

    [Fact]
    public void L02_TheTradeTable_TheButtonAndTheDeal_UseOnePriceAUnit_AndTheHeadSaysTheRule()
    {
        var g = Start(credits: 5000); var t = g.Tc.HouseTrade;
        var seller = g.Others.First(h => HouseTradeSystem.WontTrade(g.W, g.Mine, h) == null); seller.Treasury.Materials += 300;
        int unit = t.UnitAsks(g.W, seller, g.Mine, Mat); var q = t.BuyQuote(g.W, g.Me, seller, Mat, 5);
        Assert.Null(q.Refusal);
        Assert.Equal(unit, q.Unit);
        Assert.Equal(5L * unit + t.LotWeight(g.W, seller, g.Mine, Mat, 5), q.Exact);
        Assert.Equal(q.Exact - 5L * unit, q.Weight);
        string says = t.BuySays(g.W, g.Mine, seller, Mat, 5);
        Assert.Contains($"for {Money.Exact(q.Exact)} credits: 5 at {Money.Exact(unit)} a unit, the price it asks", says);
        // the table's head: this house's rule in the hundred of the market's price, and the rule for every house in its tooltip
        int pct = HouseTradeSystem.RegardPct(DealingsSystem.RegardOf(g.W, seller, g.Mine));
        Assert.Equal($"It asks {100 + pct} and pays {100 - HouseTradeSystem.PaysUnderPct - pct} in the hundred of the market's price", HouseTradeSystem.RuleFor(g.W, seller, g.Mine));
        Assert.StartsWith("What each house asks and pays: it asks 95 to 140 in the hundred of the market's price and pays 50 to 95", HouseTradeSystem.TableRule);
        long before = g.Mine.Treasury.Total;
        g.Do(new HouseTradeCommand(g.Me.Id, HouseTradeCommand.Buy, seller.Id, t, Mat, 5, 5), q.Refusal);
        Assert.Equal(before - q.Exact, g.Mine.Treasury.Total);

        // a sale: every unit at the price the table says it pays
        var buyer = g.Others.First(h => h.Id != seller.Id && HouseTradeSystem.WontTrade(g.W, g.Mine, h) == null); buyer.Treasury.Materials = 0; buyer.Treasury.Credits = 500; g.Mine.Treasury.Materials = 50;
        int pays = t.UnitPays(g.W, buyer, g.Mine, Mat); var s = t.SellQuote(g.W, g.Me, buyer, Mat, 5);
        Assert.Null(s.Refusal);
        Assert.Equal(pays, s.Unit); Assert.Equal(5L * pays, s.Exact);
        Assert.Contains($"for {Money.Exact(s.Exact)} credits: 5 at {Money.Exact(pays)} a unit, the price it pays", t.SellSays(g.W, g.Mine, buyer, Mat, 5));
        before = g.Mine.Treasury.Total;
        g.Do(new HouseTradeCommand(g.Me.Id, HouseTradeCommand.Sell, buyer.Id, t, Mat, 5, 5), s.Refusal);
        Assert.Equal(before + s.Exact - HouseTradeSystem.Levy(g.W, g.Mine, s.Exact), g.Mine.Treasury.Total);
    }

    // ---------------------------------------------------------------- L-03 · one loan reckoning

    [Fact]
    public void L03_ALoan_IsReckonedOnce_ThePanelThePlateAndTheRecordAgree()
    {
        var g = Start(credits: 500); var theirs = g.Others.First();
        var (exact, owed, each, coin) = DealingsSystem.Terms(g.W, g.Mine.Id, theirs.Id, 5, 10);
        Assert.Equal(550, exact); Assert.Equal(5, owed); Assert.Equal(50, coin); Assert.Equal(DealingsSystem.InstalmentOf(6), each);
        Assert.StartsWith("it would owe you 550, ", DealingsSystem.TermsSays(g.W, g.Mine.Id, theirs.Id, 5, 10));
        Assert.Contains("would owe you 550 credits", g.Tc.Dealings.LendSays(g.W, theirs, 5, 10));
        Assert.DoesNotContain("600", DealingsSystem.TermsSays(g.W, g.Mine.Id, theirs.Id, 5, 10));
        var loan = DealingsSystem.Make(g.W, g.Mine, theirs, 5, 10);
        Assert.Equal(550, DealingsSystem.OwedExact(loan));
        Assert.Contains(OwedToYou.Of(g.W, g.Mine), l => l.WhoId == theirs.Id && l.Owed == 550);
    }

    // ---------------------------------------------------------------- L-04 · no loan to an enemy; the sum at the stated rate

    [Fact]
    public void L04_NoHouseIsOfferedALoanForItsWarOnTheLender_AndTheSumIsReckonedAtTheRateStated()
    {
        var g = Start(credits: 500); var enemy = g.Others.First(); enemy.Treasury.Credits = 0;
        g.W.Projects.Add(Build(enemy, "p_l04", 60));
        Assert.Contains(Borrowing.Borrowers(g.W, g.Mine.Id), x => x.HouseId == enemy.Id);
        g.W.Wars.Add(new War { HouseA = enemy.Id, HouseB = g.Mine.Id, Since = g.W.Turn });
        Assert.Contains(Borrowing.Borrowers(g.W), x => x.HouseId == enemy.Id);                 // it still wants the coin
        Assert.DoesNotContain(Borrowing.Borrowers(g.W, g.Mine.Id), x => x.HouseId == enemy.Id);   // but is not offered to the house it is at war with
        Assert.DoesNotContain(GreatWorks.Borrowers(g.W, g.Mine.Id), x => x.want.HouseId == enemy.Id);
        Assert.Equal("you are at war with them: no house lends its enemy the coin for its war", g.Tc.Dealings.LendRefusal(g.W, g.Me, enemy, 10, 20));

        // under the Usury Law at a tenth the rate offered is the law's, and the sum is reckoned at it: 2,000 at 10 owe 2,200
        var other = g.Others.First(h => h.Id != enemy.Id); other.Treasury.Credits = -5;
        Assert.Equal(DealingsSystem.BearsInTheRed, DealingsSystem.OfferRate(g.W, g.Mine.Id, other));
        SetLaw(g.W, "usury", "tenth");
        int rate = DealingsSystem.OfferRate(g.W, g.Mine.Id, other);
        Assert.Equal(10, rate);
        Assert.Equal(2200, DealingsSystem.Terms(g.W, g.Mine.Id, other.Id, 20, rate).exact);
        Assert.StartsWith("it would owe you 2,200, ", DealingsSystem.TermsSays(g.W, g.Mine.Id, other.Id, 20, rate));
    }

    // ---------------------------------------------------------------- L-05 · gifts

    [Fact]
    public void L05_AGift_SaysItsTrueShare_AndItsRegardGrowsWithTheGift_ToACap()
    {
        var g = Start(credits: 500); var d = g.Tc.Dealings; var theirs = g.Others.First();
        var regard = DealingsSystem.GiftSizes.Select(x => d.GiftRegard(g.W, theirs, x)).ToList();
        for (int i = 1; i < regard.Count; i++) Assert.True(regard[i] >= regard[i - 1], $"a gift of {DealingsSystem.GiftSizes[i]} buys less than one of {DealingsSystem.GiftSizes[i - 1]}");
        Assert.True(regard[^1] > regard[0]); Assert.All(regard, r => Assert.InRange(r, 1, DealingsSystem.GiftRegardMost));
        foreach (int x in DealingsSystem.GiftSizes)
            Assert.Contains($"{theirs.Name} takes in {Money.Credits(d.Income(g.W, theirs))} a year, and this is {DealingsSystem.ShareSays(d.GiftPct(g.W, theirs, x))}", d.GiftSays(g.W, theirs, x));
        // the share is said uncapped: 4,000 to a house that takes in 200 is twenty times that, not "1000 parts in the hundred"
        Assert.Equal("20 times that", DealingsSystem.ShareSays(2000)); Assert.Equal("25 parts in the hundred of that", DealingsSystem.ShareSays(25));
    }

    // ---------------------------------------------------------------- L-06 · wealth at what it would fetch

    [Fact]
    public void L06_AStore_IsCountedAtWhatItWouldFetch()
    {
        var g = Start(); string id = g.Mine.Id;
        double men = Wealth.FetchOf(g.W, id, Resource.Manpower, Content.Trade, Content.Holdings);
        Assert.Equal((g.W.Market?.Good(Resource.Manpower)?.Price ?? Economy.WorthOf(g.W, Resource.Manpower)) * Economy.HirePct / 100.0, men, 6);
        double mat = Wealth.FetchOf(g.W, id, Mat, Content.Trade, Content.Holdings);
        Assert.Equal(MarketSystem.SellPrice(g.W, Content.Trade, id, Mat), mat, 6);
        // clout at what the brokers give: the figure its best use and the House window name
        Assert.Equal(Wealth.FetchExact(g.W, id, Resource.Influence, Content.Trade, Content.Holdings), CloutUses.Fetches(g.W, Content, id));
        // under the Senate's embargo, through the factors at half
        g.W.WorldCounters["embargo:" + id] = g.W.Turn + 2;
        Assert.Equal(MarketSystem.SellPrice(g.W, Content.Trade, id, Mat) / 2, Wealth.FetchOf(g.W, id, Mat, Content.Trade, Content.Holdings), 6);
        Assert.Contains("at what they would fetch", Wealth.FetchRule);
    }

    // ---------------------------------------------------------------- L-07 · what a rich house's coin buys late

    [Fact]
    public void L07_AWorld_IsBoughtOfAHouseShortOfCoin_AtAboutTenYearsOfWhatItBringsIn()
    {
        var g = Start(); var eco = g.Tc.Economy!;
        int Worlds(House h) => g.W.HoldingsOf(h.Id).Count(x => x.IsPlanet);
        var seller = g.Others.Where(h => Worlds(h) >= 1 && h.Bloc != RegionSystem.FreeholdsBloc && !FeudSystem.Between(g.W, h.Id, g.Mine.Id)).OrderByDescending(Worlds).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        if (Worlds(seller) < 2)   // a house that holds two worlds: one is not sold, its seat
        {
            var more = g.W.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != seller.Id && h.OwnerId != g.Mine.Id && h.SystemId != g.W.Galaxy?.Capital).OrderBy(h => h.Id, StringComparer.Ordinal).First();
            more.OwnerId = seller.Id; g.W.HoldingsChanged();
        }
        Assert.DoesNotContain(LateSinks.ForSale(g.W, g.Mine, eco), x => x.seller.Id == seller.Id && LateSinks.WhySell(g.W, seller, g.Mine, eco) == null);
        seller.Treasury.Credits = 0;
        var (_, world, why) = LateSinks.ForSale(g.W, g.Mine, eco).First(x => x.seller.Id == seller.Id && x.h.IsPlanet);
        Assert.Equal("it is short of coin", why);
        // no house at war with you sells you a world
        var war = new War { HouseA = seller.Id, HouseB = g.Mine.Id, Since = g.W.Turn }; g.W.Wars.Add(war);
        Assert.DoesNotContain(LateSinks.ForSale(g.W, g.Mine, eco), x => x.seller.Id == seller.Id); g.W.Wars.Remove(war);
        Assert.NotEqual(WarLedger.SeatOf(g.W, seller.Id)?.Id, world.Id);
        int price = LateSinks.Price(g.W, world, eco, Content.Holdings);
        Assert.Equal(Math.Max(Patronage.Worth(world, Content.Holdings), (int)Math.Ceiling(LateSinks.YieldYears * LateSinks.YearYield(g.W, world, eco) - 1e-9)), price);
        Assert.StartsWith($"{world.Name} of {seller.Name} for {Money.Credits(price)}: it brings in about", LateSinks.BuySays(g.W, seller, world, eco, Content.Holdings));
        var buy = new BuyWorldCommand(g.Me.Id, world.Id, eco, Content.Holdings);
        g.Mine.Treasury.Credits = price - 1; Assert.StartsWith($"needs {Money.Credits(price)}", buy.Refusal(g.Ctx));
        g.Mine.Treasury.Credits = price + 10; int regard = DealingsSystem.RegardOf(g.W, seller, g.Mine);
        g.Do(buy, buy.Refusal(g.Ctx));
        Assert.Equal(g.Mine.Id, world.OwnerId); Assert.Equal("", world.GovernorId);
        Assert.Equal(10, g.Mine.Treasury.Credits); Assert.Equal(price, seller.Treasury.Credits);
        Assert.Equal(Math.Min(100, regard + LateSinks.SoldRegard), DealingsSystem.RegardOf(g.W, seller, g.Mine));
        Assert.Equal("it is not for sale", buy.Refusal(g.Ctx));
    }

    [Fact]
    public void L07_AnEndowment_GivesLegitimacyWeightAndTheEstatesRegard_OnceAYear()
    {
        var g = Start(credits: 500); g.Mine.Legitimacy = 50; int weight = g.Tc.Senate.Weight(g.W, g.Mine.Id);
        var estates = Content.Policies.Estates.ToDictionary(e => e.Id, e => g.W.Counter("estate_offset:" + e.Id));
        var (price, legit, seats, regard) = LateSinks.Endowment(LateSinks.Great);
        Assert.True(LateSinks.Endowment(LateSinks.Small).price < LateSinks.Endowment(LateSinks.Middle).price && LateSinks.Endowment(LateSinks.Middle).price < price);
        Assert.StartsWith($"A public work at the capital, for {Money.Credits(price)}: legitimacy +{legit}, weight in the Senate +{seats} for 5 years", LateSinks.EndowSays(g.W, LateSinks.Great));
        var great = new EndowReachCommand(g.Me.Id, LateSinks.Great, Content.Policies);
        g.Do(great, great.Refusal(g.Ctx));
        Assert.Equal(500 - price, g.Mine.Treasury.Credits); Assert.Equal(50 + legit, g.Mine.Legitimacy);
        Assert.Equal(seats, LateSinks.Weight(g.W, g.Mine.Id)); Assert.Equal(weight + seats, g.Tc.Senate.Weight(g.W, g.Mine.Id));
        Assert.All(Content.Policies.Estates, e => Assert.Equal(Math.Clamp(estates[e.Id] + regard, -100, 100), g.W.Counter("estate_offset:" + e.Id)));
        Assert.Equal("your house has given this year already", new EndowReachCommand(g.Me.Id, LateSinks.Small, Content.Policies).Refusal(g.Ctx));
        g.W.Turn++; Assert.Null(new EndowReachCommand(g.Me.Id, LateSinks.Small, Content.Policies).Refusal(g.Ctx));
        g.W.Turn += LateSinks.EndowYears; Assert.Equal(0, LateSinks.Weight(g.W, g.Mine.Id));
        // under an Imperium it is a gift to the throne
        g.W.Era = World.EraImperium; Assert.StartsWith("A gift of games to the throne", LateSinks.EndowSays(g.W, LateSinks.Small));
    }

    [Fact]
    public void L07_ALoanToTheSenate_InACrisis_IsOwedToYou_PaysItsRate_AndIsRepaidWhenItsTermIsOut()
    {
        var g = Start(credits: 200); var chair = RegionSystem.CapitalHolder(g.W)!; Assert.NotEqual(g.Mine.Id, chair.Id);
        chair.Treasury.Credits = 500; foreach (var war in g.W.Wars.Where(x => x.Involves(chair.Id)).ToList()) g.W.Wars.Remove(war);
        var lend = new LendToSenateCommand(g.Me.Id);
        Assert.StartsWith("the Reach borrows only in a crisis at home", lend.Refusal(g.Ctx));
        g.W.WorldFlags.Add(CompanySystem.CrashFlag);
        Assert.Equal("the Exchange has crashed", LateSinks.Crisis(g.W));
        g.Do(lend, lend.Refusal(g.Ctx));
        Assert.Equal(200 - LateSinks.LoanFace, g.Mine.Treasury.Credits); Assert.Equal(500 + LateSinks.LoanFace, chair.Treasury.Credits);
        int lent = g.W.Turn;
        var line = Assert.Single(OwedToYou.Of(g.W, g.Mine), l => l.What == $"lent to the Senate in year {lent}");
        Assert.Equal((long)LateSinks.LoanFace * Money.PerUnit, line.Owed);
        Assert.Contains($"the face repaid in year {lent + LateSinks.LoanYears}", line.Terms);
        var coupon = Assert.Single(g.Tc.Economy!.Compute(g.W, g.Mine.Id, g.Tc.Fleets).Lines, l => l.Source == "interest on loans to the Senate");
        Assert.Equal((long)LateSinks.LoanFace * LateSinks.LoanPct, (long)coupon.Delta.Credits * Money.PerUnit + coupon.Delta.Coin);
        // it runs its term, crisis or none, and is repaid as the year its term is out opens
        g.W.WorldFlags.Remove(CompanySystem.CrashFlag); var cs = g.Tc.Companies!;
        g.W.Turn = lent + LateSinks.LoanYears - 1; cs.Tick(g.W);
        Assert.Equal(1, LateSinks.SenateLoans(g.W, g.Mine.Id));
        g.W.Turn = lent + LateSinks.LoanYears; cs.Tick(g.W);
        Assert.Equal(0, LateSinks.SenateLoans(g.W, g.Mine.Id));
        Assert.Contains(g.W.BondsRepaid, b => b.HolderId == g.Mine.Id && b.NationId.Length == 0 && b.RepaidSum == LateSinks.LoanFace);
        // it is listed under what is owed to you, not among the war bonds
        Assert.DoesNotContain(OwedToYou.Of(g.W, g.Mine), l => l.What.StartsWith("lent to the Senate"));
    }

    [Fact]
    public void L07_AWorldRenewed_RisesForGood_AndEachRenewalIsDearer()
    {
        var g = Start(credits: 1000); var world = g.W.HoldingsOf(g.Mine.Id).First(h => h.IsPlanet && !h.InRebellion && !g.W.Sieges.ContainsKey(h.Id));
        world.Prosperity = 50; var renew = new RenewWorldCommand(g.Me.Id, world.Id);
        Assert.Contains("Its prosperity goes from 50 to 60 at once, and never falls below 60 again", LateSinks.RenewSays(g.W, world));
        g.Do(renew, renew.Refusal(g.Ctx));
        Assert.Equal(60, world.Prosperity); Assert.Equal(1000 - 50, g.Mine.Treasury.Credits); Assert.Equal(80, LateSinks.RenewCost(g.W, world));
        world.Prosperity = 40; GreatWorks.Year(g.W, Content.Holdings);
        Assert.Equal(60, world.Prosperity);
        g.Do(renew, renew.Refusal(g.Ctx)); g.Do(renew, renew.Refusal(g.Ctx));
        Assert.Equal(1000 - 50 - 80 - 110, g.Mine.Treasury.Credits); Assert.Equal(LateSinks.RenewMost, LateSinks.Renewed(g.W, world.Id));
        Assert.Equal("it has been renewed 3 times already", renew.Refusal(g.Ctx));
    }

    /// <summary>Another house's company is floated in part once it is a year old, so that the player's house can buy into it.</summary>
    [Fact]
    public void L07_AnotherHousesCompany_IsFloatedInPart_SoThatItCanBeBoughtInto()
    {
        var g = Start(); var cs = g.Tc.Companies!; var owner = g.Others.First(); owner.Treasury.Credits = 500;
        var co = new Company { Id = "co_l07", Name = "The Test Company", FounderId = owner.Id, ControllerId = owner.Id, Sector = Content.Exchange.Sectors.First().Id, Shares = 100, Founded = g.W.Turn - 2, Price = 1 };
        co.Holders[owner.Id] = 100; co.Holders[Company.Public] = 0; g.W.Companies.Add(co);
        Assert.Equal("no shares on the float: its holders are not selling", cs.QuoteBuy(g.W, g.Mine.Id, co, 1).Refusal);
        var npc = new NpcAi { Titles = Content.Titles, Policies = Content.Policies, Nations = Content.Nations, Trade = Content.Trade, VentureTrade = g.Tc.Ventures, Exchange = cs, Orders = g.Tc.Orders, HoldingCatalogForFounding = Content.Holdings, Progression = g.Tc.Progression };
        for (int t = 0; t < 6 && co.FloatedSince == 0; t++) { g.W.Turn++; npc.Act(g.Tc.Executor, g.Ctx, null, Content.Holdings, null, Content.Businesses); }
        Assert.Equal(NpcAi.FloatedPct, co.FloatedSince);
        Assert.True(co.HeldBy(owner.Id) * 100 / co.Shares >= NpcAi.KeptPct);
        Assert.Contains(g.W.Companies, c => c.Id == co.Id && c.ControllerId == owner.Id);
    }

    // ---------------------------------------------------------------- L-08 · clout

    [Fact]
    public void L08_Clout_CalmsAWorld_AndBuysAVote_AndPastTwentyTheStoreSaysItsBestUse()
    {
        var g = Start(); g.Mine.Treasury.Influence = 30;
        var world = g.W.HoldingsOf(g.Mine.Id).First(h => h.IsPlanet); world.Unrest = 0;
        var calm = new SpendCloutCommand(g.Me.Id, SpendCloutCommand.Calm, world.Id, Content.Policies);
        Assert.Equal($"{world.Name} is quiet already", calm.Refusal(g.Ctx));
        world.Unrest = 50;
        var best = CloutUses.Best(g.W, Content, g.Mine);
        Assert.NotNull(best); Assert.Equal(SpendCloutCommand.Calm, best!.Value.kind); Assert.Equal(world.Id, best.Value.target);
        Assert.Contains($"With 30 in store, the best use now: calm {world.Name}, whose unrest is 50", CloutUses.Says(g.W, Content, g.Mine.Id));
        g.Do(calm, calm.Refusal(g.Ctx));
        Assert.Equal(50 - SpendCloutCommand.CalmUnrest, world.Unrest); Assert.Equal(30 - SpendCloutCommand.Price(SpendCloutCommand.Calm), g.Mine.Treasury.Influence);
        // a vote for your next motion: a favour owed, in You, Promises
        var voter = g.Others.First(h => !g.W.AtWar(h.Id, g.Mine.Id) && !WealthSystem.FavourOwed(g.W, h.Id, g.Mine.Id));
        var vote = new SpendCloutCommand(g.Me.Id, SpendCloutCommand.Vote, voter.Id, Content.Policies);
        g.Do(vote, vote.Refusal(g.Ctx));
        Assert.True(WealthSystem.FavourOwed(g.W, voter.Id, g.Mine.Id));
        Assert.Contains(Obligations.Of(g.W, Content), o => o.Kind == Obligations.OwedYou && o.HouseId == voter.Id);
        g.W.Turn++; Assert.Equal($"{voter.Name} owes you a favour already", new SpendCloutCommand(g.Me.Id, SpendCloutCommand.Vote, voter.Id, Content.Policies).RefusalIn(g.W));
        // at twenty or less the store is not pressed on you
        g.Mine.Treasury.Influence = CloutUses.BestAt;
        Assert.DoesNotContain("the best use now", CloutUses.Says(g.W, Content, g.Mine.Id));
        Assert.Contains(SpendCloutCommand.Calm, SpendCloutCommand.Kinds); Assert.Contains(SpendCloutCommand.Vote, SpendCloutCommand.Kinds);
    }

    // ---------------------------------------------------------------- L-09 · who borrows of a House Bank

    [Fact]
    public void L09_AHouseBanksCard_NamesWhoWouldBorrow_AtWhatRate_AndWhatItEarnedLastYear()
    {
        var (w, tc) = R1EconomyFTests.Play(1, seed: 5); var me = w.House(w.Protagonist!.HouseId)!; string home = Home(w, me);
        var bank = Content.Holdings.Work(GreatWorks.HouseBank)!; var sys = w.Galaxy!.System(home)!;
        var b = SystemWorks.Raise(w, me, home, sys.Bodies.FindIndex(x => x.IsPrimary), bank);
        foreach (var h in TheHouses.Of(w)) w.Projects.RemoveAll(p => p.OwnerId == h.Id);
        foreach (var war in w.Wars.ToList()) w.Wars.Remove(war);
        foreach (var m in w.Marriages) m.DowryAgreed = m.Dowry;
        Assert.Contains("Would borrow now: no house wants a loan now", GreatWorks.BankSays(w, bank, b));
        Assert.Contains("it has not yet done a year's lending", GreatWorks.BankSays(w, bank, b));
        var borrower = TheHouses.Of(w).First(h => h.Id != me.Id && Economy.HeadOf(w, h) != null); borrower.Treasury.Credits = 0;
        w.Projects.Add(Build(borrower, "p_l09", 60));
        var want = Borrowing.Want(w, borrower)!; int rate = DealingsSystem.OfferRate(w, me.Id, borrower);
        Assert.Contains($"Would borrow now: {Borrowing.Says(want)}, at {rate} in the hundred.", GreatWorks.BankSays(w, bank, b));
        tc.Economy!.Accrue(w);
        var (earned, year) = GreatWorks.Earned(w, b.Id);
        Assert.Equal(w.Turn, year); Assert.Equal(GreatWorks.Expected(w, bank, home, b.Id), earned);
        Assert.Contains($"it earned {Money.Credits(earned)} in year {year}", GreatWorks.BankSays(w, bank, b));
        // a house at war with the bank's holder is not among them
        w.Wars.Add(new War { HouseA = borrower.Id, HouseB = me.Id, Since = w.Turn });
        Assert.DoesNotContain(Borrowing.Says(want), GreatWorks.BankSays(w, bank, b));
    }
    private static string Home(World w, House me)
    {
        var mine = w.HoldingsOf(me.Id).Where(h => h.IsPlanet && h.SystemId.Length > 0 && w.PlanetOf(h.SystemId) == h).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        if (mine != null) return mine.SystemId;
        var p = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && h.SystemId != w.Galaxy!.Capital && w.PlanetOf(h.SystemId) == h).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        p.OwnerId = me.Id; p.GovernorId = w.ProtagonistId; w.HoldingsChanged(); return p.SystemId;
    }

    // ---------------------------------------------------------------- L-10 · a world asked for is patronage

    private static World Rings() { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; return (World)m.Invoke(null, new object[] { 0 })!; }

    [Fact]
    public void L10_AWorldAskedFor_IsPatronage_RegardByItsWorth_AFavourOwed_AndDuesForYears()
    {
        var w = Rings(); w.Holdings.Remove("barony");
        w.Holdings["corwin_two"] = new Holding { Id = "corwin_two", OwnerId = "corwin", Name = "Corwin's Lesser", Specialization = "agri", SystemId = "empty", Population = 4 };
        var vega = w.House("vega")!; vega.Legitimacy = 25; vega.Title = "landless"; var ctx = new CommandContext(w, TestContent.Rng());
        var corwin = w.House("corwin")!; var world = w.Holding("corwin_two")!; string head = Economy.HeadOf(w, corwin)!.Id;
        w.Relationship(head, "self").Disposition = 40; w.Pools["self"].Influence = 3;
        int worth = Patronage.Worth(world, Content.Holdings), fall = Patronage.RegardFall(corwin, worth);
        Assert.InRange(fall, Patronage.FallLeast, Patronage.FallMost);
        string says = Patronage.Says(w, corwin, world, Content.Holdings);
        Assert.Contains($"thinks {fall} the less of you for so great a gift", says);
        Assert.Contains($"your house owes {corwin.Name} a favour, which it calls in as your vote on the next motion it moves that does not strike at your house, or, short of coin with no motion of its own before the Senate, as {Money.Credits(WealthSystem.FavourCredits)} (You, Promises)", says);   // round 4: every way it is called in, as the Promises and the asking say it
        Assert.Contains($"you hold the world under {corwin.Name} for {Counted.Years(Patronage.HeldYears)}", says);
        Assert.True(new CommandExecutor().TryExecute(new PetitionFiefCommand("self", "", Content.Holdings), ctx));
        Assert.Equal("vega", world.OwnerId);
        Assert.Equal(40 - fall, w.Relationship(head, "self").Disposition);
        Assert.True(WealthSystem.FavourOwed(w, "vega", "corwin"));
        Assert.Same(corwin, Patronage.Under(w, world)); Assert.Equal(w.Turn + Patronage.HeldYears, world.HeldUnderUntil);
        // the dues: a line in each house's books, a province's terms
        var dues = Patronage.Dues(world, Content.Holdings);
        Assert.Contains(Patronage.Lines(w, Content.Holdings, "vega"), l => l.source == $"dues to {corwin.Name} for {world.Name}" && l.delta.Credits == -dues.Credits);
        Assert.Contains(Patronage.Lines(w, Content.Holdings, "corwin"), l => l.source == $"dues from {vega.Name} for {world.Name}" && l.delta.Credits == dues.Credits);
        Assert.Contains(Obligations.Of(w), o => o.What == $"You hold {world.Name} under {corwin.Name}, which gave it to you, until year {world.HeldUnderUntil}");
        Assert.Contains(Obligations.Of(w), o => o.Kind == Obligations.YouOwe && o.HouseId == "corwin" && o.What.StartsWith($"Your house owes {corwin.Name} a favour"));
        // a war between the two ends it, and so does the term
        w.Wars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = w.Turn }); Assert.Null(Patronage.Under(w, world)); Assert.Empty(Patronage.Lines(w, Content.Holdings, "vega"));
        w.Wars.Clear(); w.Turn = world.HeldUnderUntil + 1; Assert.Null(Patronage.Under(w, world));
    }
}
