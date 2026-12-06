using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2, brief K (the Exchange, ventures and companies): the claim's price in parts, a claim's year the same
/// before and after staking, why a venture's yield moved, a range for ventures that swing, a sale price that counts what enlarging adds, the
/// Insurance House's promise, clout for a charter, the embargo's worth, men hired out at a price that falls, projects on a lost world, ventures
/// that lose money kept off the sale list, and the Skimmer Magnates only where nobody skims.</summary>
public class R2ExchangeKTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc) Start(string scenario = "the_old_lion", ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        return (w, new TurnController(w, Content));
    }
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }
    /// <summary>A world so many years on, its last year begun and answered.</summary>
    private static (World w, TurnController tc) Played(int years, string scenario = "the_old_lion")
    {
        var (w, tc) = Start(scenario);
        for (int y = 0; y < years; y++) { AnswerAll(tc, tc.BeginTurn()); if (y < years - 1) tc.EndTurn(); }
        return (w, tc);
    }
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static CommandContext Ctx(World w) => new(w, WorldBuilder.RngFor(w));
    private static Holding HomeWorld(World w, House house) => w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).First();
    private static void Spikes(World w, int n)
    {
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("price_spike:", StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f);
        foreach (var g in new[] { Resource.Materials, Resource.Helium3, Resource.Exotics, Resource.RareEarths, Resource.Isotopes, Resource.Manpower }.Take(n)) w.WorldFlags.Add("price_spike:" + g);
    }
    private static void SameBundle(Resources a, Resources b) { foreach (var r in Resource.All) Assert.True(a.Get(r) == b.Get(r), $"{r}: {a.Get(r)} then {b.Get(r)}"); }

    /// <summary>The claim's price is said part by part (each good at its price, five years of it, the materials, the floor), and a price that
    /// moved since last year says which goods moved it (K-01).</summary>
    [Fact]
    public void K01_TheClaimsPrice_IsSaidPartByPart_AndWhyItMoved()
    {
        var (w, _) = Played(2); var cat = Content.Holdings; var bc = Content.Businesses;
        // prices four times what they were this year and half that last year, so every belt's stake stands well over the least a claim costs
        foreach (var g in w.Market!.Goods.Values) { g.Price *= 4; g.History[^1] = g.Price; Assert.True(g.History.Count >= 2); g.History[^2] = g.Price / 2; }
        var belt = w.Galaxy!.Systems.Values.Where(s => s.Belt > 0).OrderByDescending(s => ClaimSystem.StakeCost(w, cat, bc, s.Id).Credits).ThenBy(s => s.Id, StringComparer.Ordinal).First();
        var cost = ClaimSystem.StakeCost(w, cat, bc, belt.Id); Assert.True(cost.Credits > 3 * bc.Finance.ClaimCredits, $"{cost.Credits}");
        string says = ClaimSystem.StakeSays(w, cat, bc, belt.Id);
        Assert.StartsWith($"A claim costs {ClaimSystem.StakeYears} years of what it would bring up, at this year's prices.", says);
        var y = ClaimSystem.Expected(w, cat, belt.Id);
        foreach (var r in Resource.All.Where(r => r != Resource.Credits && y.Get(r) > 0)) Assert.Contains($"{y.Get(r)} {Resource.Label(r)} at {Money.Show(Economy.WorthOf(w, r))}", says);
        Assert.EndsWith($"so it asks {Money.Show(cost.Credits)} credits and the {bc.Finance.ClaimMaterials} materials.", says);
        string was = ClaimSystem.StakeWas(w, cat, bc, belt.Id);
        Assert.StartsWith("Last year it would have cost ", was); Assert.Contains("doubled", was);
        // where the prices held, nothing is said
        foreach (var g in w.Market.Goods.Values) g.History[^2] = g.Price;
        Assert.Equal("", ClaimSystem.StakeWas(w, cat, bc, belt.Id));
    }

    /// <summary>What a claim brings up a year reads the same before the house stakes it and after (K-02: "+3, then +2 after I staked").</summary>
    [Fact]
    public void K02_AClaimsYear_IsTheSameBeforeAndAfterStaking()
    {
        var (w, tc) = Played(1); var house = Mine(w); var ctx = Ctx(w); var eco = tc.Economy!;
        house.Treasury.Credits += 100_000; house.Treasury.Materials += 500;
        var belt = w.Galaxy!.Systems.Values.Where(s => s.Belt > 0).OrderBy(s => s.Id, StringComparer.Ordinal)
            .FirstOrDefault(s => new StakeClaimCommand(w.Protagonist!.Id, s.Id, Content.Holdings, Content.Businesses).Refusal(ctx) == null);
        Assert.NotNull(belt);
        var before = eco.ClaimYield(w, house.Id, belt!.Id);
        Assert.True(tc.Executor.TryExecute(new StakeClaimCommand(w.Protagonist!.Id, belt.Id, Content.Holdings, Content.Businesses), ctx));
        SameBundle(before, eco.ClaimYield(w, house.Id, belt.Id));
    }

    /// <summary>A venture that earns a tenth or more otherwise than when it was judged says by how much and why, from the parts of its line
    /// (K-03: "the two warehouses that paid 1,400 now pay 700 and 600. The ventures tab does not say why").</summary>
    [Fact]
    public void K03_AVentureWhoseYieldMoved_SaysWhy()
    {
        var (w, tc) = Played(1); var house = Mine(w); var vs = tc.Ventures!; var eco = tc.Economy!;
        var b = new Business { Id = "biz_k03", Name = "K-03 Warehouse", OwnerId = house.Id, Kind = "commodity_warehouse", SystemId = HomeWorld(w, house).SystemId, Level = 1, Founded = w.Turn - 3 };
        w.Businesses[b.Id] = b;
        Spikes(w, 4); b.LastEarned = vs.Earnings(w, b); b.LastJudged = w.Turn - 1; b.LastFacts = eco.VentureFacts(w, b);
        Assert.Equal("", vs.WhyMoved(w, b));   // nothing moved
        Spikes(w, 2); int now = vs.Earnings(w, b);
        Assert.True(now < b.LastEarned);
        string why = vs.WhyMoved(w, b);
        Assert.StartsWith(Money.Signed(now - b.LastEarned) + " since it was judged", why);
        Assert.Contains($"fewer goods spiking this year (2, from 4), {Money.Signed(now - b.LastEarned)}", why);
    }

    /// <summary>A venture that swings is given a range over the last years' prices, wars and spiking goods, and its payback as a range ("4 years
    /// to never"); a positive yield always pays back (K-04).</summary>
    [Fact]
    public void K04_AVentureThatSwings_HasARange_AndItsPaybackIsOne()
    {
        Assert.Equal("2 to 5 years", VentureSystem.PaybackSpan(10, (2, 5, 5)));
        Assert.Equal("2 years to never", VentureSystem.PaybackSpan(10, (0, 5, 5)));
        Assert.Equal("never", VentureSystem.PaybackSpan(10, (-1, 0, 5)));
        Assert.Equal("2 years", VentureSystem.PaybackSpan(10, (5, 5, 5)));
        Assert.False(VentureSystem.Ranges((5, 5.2, 5)));   // moved less than a tenth: the one figure says it
        Assert.True(VentureSystem.Ranges((-1, 4, 5)));
        Assert.Equal("−100 to +400", VentureSystem.RangeSaid((-1, 4, 5)));

        var (w, tc) = Played(4); var house = Mine(w); var vs = tc.Ventures!;
        Assert.NotNull(MarketSystem.SwingOf(w, w.Turn - 1));
        var b = new Business { Id = "biz_k04", Name = "K-04 Warehouse", OwnerId = house.Id, Kind = "commodity_warehouse", SystemId = HomeWorld(w, house).SystemId, Level = 1, Founded = w.Turn - 3 };
        w.Businesses[b.Id] = b;
        // two years ago the Reach had six goods spiking: the warehouse would have earned more then
        Spikes(w, 0); w.WorldCounters[MarketSystem.SwingSpikesKey(w.Turn - 2)] = 6;
        var r = vs.Range(w, b);
        Assert.True(r.years >= 3, $"{r.years} years kept");
        Assert.True(r.high > r.low + 6 * 2 - 1, $"{r.low} to {r.high}");
        Assert.True(VentureSystem.Ranges(r));
        string says = VentureSystem.RangeSays(r, 20, "+100", "20 years");
        Assert.StartsWith($"Over the last {Counted.Years(r.years)}' prices, wars and spiking goods it would have earned {VentureSystem.RangeSaid(r)} a year, paying back in ", says);
    }

    /// <summary>A venture offered for sale is priced from what it would earn the buyer and what enlarging it would add, so a bought and
    /// enlarged one pays back in about the years a founded one does; the owner comes down no further than five years of it (K-05).</summary>
    [Fact]
    public void K05_AVentureForSale_IsPricedWithWhatEnlargingWouldAdd()
    {
        var (w, tc) = Played(1); var house = Mine(w); var vs = tc.Ventures!;
        Spikes(w, 4);
        Business? b = null;
        foreach (var site in w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId.Length > 0 && h.OwnerId != house.Id && !World.Outsider(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var seller = w.House(site.OwnerId); if (seller == null) continue;
            seller.Treasury.Credits = Math.Max(seller.Treasury.Credits, 500); seller.Debt = 0;
            var c = new Business { Id = "biz_k05", Name = "K-05 Warehouse", OwnerId = seller.Id, Kind = "commodity_warehouse", SystemId = site.SystemId, Level = 1, Founded = w.Turn - 5 };
            w.Businesses[c.Id] = c;
            if (vs.Ask(w, c, house.Id).refusal == null) { b = c; break; }
            w.Businesses.Remove(c.Id);
        }
        Assert.NotNull(b);
        int earn = vs.EarningsFor(w, b!, house.Id), more = vs.Enlarging(w, b!, house.Id);
        Assert.True(earn > 0); Assert.True(more > 0, "enlarging a warehouse in a year of four spiking goods pays");
        var (ask, _) = vs.Ask(w, b!, house.Id);
        Assert.InRange(ask, VentureSystem.FairLeastYears * earn + more, VentureSystem.FairMostYears * earn + more);
        Assert.True(vs.Least(w, b!, house.Id) >= VentureSystem.LeastYears * earn + more);
        Assert.Contains("for what enlarging it to level 2 would add", vs.AskSays(w, b!, house.Id));
    }

    /// <summary>The Insurance House's text gives its real rule, and its promise says what may break it: a war begun before it is judged (K-06).</summary>
    [Fact]
    public void K06_TheInsuranceHouse_SaysItsRule_AndWhatMayBreakItsPromise()
    {
        var def = Content.Businesses.Def("insurance_house")!;
        Assert.Equal(1, def.Yield.Credits); Assert.Equal(3, def.PeaceCredits); Assert.Equal(-1, def.WarCredits);
        Assert.Contains("a hundred credits a level", def.Description); Assert.Contains("three hundred more a level in a year when the Reach fights no war", def.Description);
        Assert.Contains("Each war it fights takes a hundred a level instead, up to four", def.Description);

        var (w, tc) = Played(1); var house = Mine(w); var vs = tc.Ventures!;
        var b = new Business { Id = "biz_k06", Name = "K-06 Insurance", OwnerId = house.Id, Kind = "insurance_house", SystemId = HomeWorld(w, house).SystemId, Level = 2, Founded = w.Turn - 3 };
        w.Businesses[b.Id] = b;
        Assert.True(Economy.VentureWars(w) < 4);
        Assert.StartsWith("no new war comes (one would cost it ", vs.MayBreak(w, b));
        Assert.Equal("", vs.MayBreak(w, new Business { Id = "biz_k06b", OwnerId = house.Id, Kind = "trading_company", SystemId = b.SystemId, Level = 1 }));
    }

    /// <summary>Incorporating costs clout, said as clout and charged as clout (K-07: "Incorporate 2 influence" took 2 clout).</summary>
    [Fact]
    public void K07_Incorporating_CostsClout_AsItSays()
    {
        var (w, tc) = Played(1); var house = Mine(w); var cs = tc.Companies!; int need = cs.Rules.IncorporateInfluence;
        var b = new Business { Id = "biz_k07", Name = "K-07 Trading Company", OwnerId = house.Id, Kind = "trading_company", SystemId = HomeWorld(w, house).SystemId, Level = 1, Founded = w.Turn - 3 };
        w.Businesses[b.Id] = b;
        house.Treasury.Influence = need - 1;
        Assert.Equal($"needs {need} clout for the charter (the house has {need - 1})", cs.IncorporateRefusal(w, house.Id, b, ""));
        house.Treasury.Influence = need + 3;
        Assert.True(tc.Executor.TryExecute(new IncorporateCommand(w.Protagonist!.Id, b.Id, "", cs), Ctx(w)));
        Assert.Equal(3, house.Treasury.Influence);
    }

    /// <summary>While an embargo lies on the house, goods it would sell are worth nothing to it (the exchanges will not buy them), and what
    /// an embargo stops includes the standing orders (K-08).</summary>
    [Fact]
    public void K08_UnderAnEmbargo_WhatWouldBeSold_IsWorthNothing()
    {
        var (w, _) = Played(1); var house = Mine(w);
        var added = new Resources { Materials = 5 }; var net = new Resources { Materials = 50 };
        Assert.True(HouseValue.Of(w, Content.Trade, house.Id, net, added).Worth > 0);
        w.WorldCounters["embargo:" + house.Id] = w.Turn + 3;
        var shut = HouseValue.Of(w, Content.Trade, house.Id, net, added);
        Assert.Equal(0, shut.Worth, 6);
        Assert.Contains("worth nothing to you while the Senate's embargo closes the exchanges to you", shut.Says);
        Assert.Contains(SenateSystem.EmbargoStops, s => s.Contains("standing orders"));
    }

    /// <summary>Men hired out fetch the market's price less the brokers' cut and less the glut of men on their hands, which halves as the years
    /// turn; the house may hire men out by hand; and a payback counts men past the muster cap at the hire price (K-09).</summary>
    [Fact]
    public void K09_MenHiredOut_FetchLessTheMoreAreOnTheBrokersHands()
    {
        var (w, tc) = Played(1); var house = Mine(w); var m = Content.Trade.Market;
        w.WorldCounters.Remove(HireOut.GlutKey); w.WorldCounters.Remove(HireOut.YearKey);
        double market = HireOut.MarketPrice(w, m);
        Assert.Equal(market * HireOut.Pct / 100.0, HireOut.UnitPrice(w, m), 9);
        HireOut.Placed(w, HireOut.Depth);
        Assert.Equal(market * HireOut.Pct / 100.0 / 2, HireOut.UnitPrice(w, m), 9);   // as many on their hands as they place in a year: half
        HireOut.Turn(w); Assert.Equal(HireOut.Depth, HireOut.OnHand(w));
        HireOut.Turn(w); Assert.Equal(HireOut.Depth / 2, HireOut.OnHand(w));
        HireOut.Turn(w); Assert.Equal(HireOut.Depth / 4, HireOut.OnHand(w));
        Assert.Contains("The more men are hired out, the less they pay", HireOut.Says(w, m));

        // by hand: the brokers pay to the single credit, and have the men on their hands
        house.Treasury.Manpower = 10; long coin = house.Treasury.Total; int onHand = HireOut.OnHand(w);
        var hire = new HireOutMenCommand(w.Protagonist!.Id, 4, Content.Trade); long fetch = hire.Fetch(w);
        Assert.True(fetch > 0);
        Assert.True(tc.Executor.TryExecute(hire, Ctx(w)));
        Assert.Equal(6, house.Treasury.Manpower); Assert.Equal(coin + fetch, house.Treasury.Total); Assert.Equal(onHand + 4, HireOut.OnHand(w));
        Assert.True(new HireOutMenCommand(w.Protagonist.Id, 4, Content.Trade).Fetch(w) < fetch, "the next four fetch less");
        Assert.Equal("the house holds only 6 manpower", new HireOutMenCommand(w.Protagonist.Id, 20, Content.Trade).Refusal(w));
        Assert.Contains("hire men out", MarketSystem.QuoteSell(w, Content.Trade, house.Id, Resource.Manpower, 1).Refusal);

        // a payback: men the worlds can still muster at the market's price, men past the cap at the hire price
        int cap = Economy.MusterCap(w, house.Id, Content.Holdings);
        house.Treasury.Manpower = 0;
        Assert.Equal(2 * market, HouseValue.Men(w, Content.Trade, house.Id, 0, 2, Content.Holdings).worth, 9);
        house.Treasury.Manpower = cap;
        var past = HouseValue.Men(w, Content.Trade, house.Id, 0, 2, Content.Holdings);
        Assert.Equal(2 * HireOut.UnitPrice(w, m, 2), past.worth, 9); Assert.True(past.worth < 2 * market);
        Assert.Contains("past your worlds' muster cap", past.says);
    }

    /// <summary>A project's card: a paused site owes nothing next year, the shares paid are counted beside the years built, and a site on a
    /// world besieged or lost says its fate with the choice; a lost site cannot be rushed and is not in the year ahead (K-10).</summary>
    [Fact]
    public void K10_AProjectsCard_SaysWhatIsPaid_WhilePaused_AndOnALostWorld()
    {
        var (w, tc) = Played(1); var house = Mine(w); var seat = HomeWorld(w, house);
        var p = new Project { Id = "k10_p", OwnerId = house.Id, Kind = Project.Building, DefId = "x", TargetId = seat.Id, Name = "a test works", TurnsTotal = 4, TurnsLeft = 3,
            Cost = new Resources { Credits = 40, Materials = 20 }, Paid = new Resources { Credits = 20, Materials = 10 }, Paused = true };
        w.Projects.Add(p);
        var card = CourtProjection.Build(tc, Content).Assets!.Projects.Single(c => c.Id == p.Id);
        Assert.Equal("nothing while it is paused", card.Next); Assert.Equal(2, card.SharesPaid); Assert.Equal("", card.Fate);
        p.Paused = false;
        Assert.Contains(HouseAccounts.Works(w, Content.Holdings, house), l => l.what.EndsWith(p.Name, StringComparison.Ordinal));

        w.Sieges[seat.Id] = new Siege { HoldingId = seat.Id, BesiegerId = PirateSystem.HouseId, Required = 99 };
        Assert.Contains("is under siege", ProjectSystem.FateSays(w, p));
        w.Sieges.Remove(seat.Id);

        var other = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        seat.OwnerId = other.Id;
        Assert.StartsWith($"{seat.Name} is no longer your house's", ProjectSystem.FateSays(w, p));
        Assert.Equal("the site is lost with its world: abandon it for half of what was paid", new RushProjectCommand(w.Protagonist!.Id, p.Id).Refusal(Ctx(w)));
        Assert.DoesNotContain(HouseAccounts.Works(w, Content.Holdings, house), l => l.what.EndsWith(p.Name, StringComparison.Ordinal));
    }

    /// <summary>A venture of another house that would lose the house money is not offered to it as an investment, unless it works the
    /// house's own world; and a venture that pays never reads "never" (K-12: "Cask Convoy Guard −300 never", "+100 never").</summary>
    [Fact]
    public void K12_VenturesThatLoseMoney_AreNotOfferedForSale()
    {
        var (w, tc) = Played(1); var house = Mine(w);
        var site = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId.Length > 0 && h.OwnerId != house.Id && !World.Outsider(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        w.Businesses["biz_k12"] = new Business { Id = "biz_k12", Name = "K-12 Salvage Guild", OwnerId = site.OwnerId, Kind = "salvage_guild", SystemId = site.SystemId, Level = 1, Founded = w.Turn - 5 };
        foreach (var g in new[] { Resource.Materials, Resource.Exotics }) { var s = w.Market!.Good(g)!; s.Price = 0.01; s.History[^1] = s.Price; }
        var assets = CourtProjection.Build(tc, Content).Assets!;
        Assert.True(assets.Losing >= 1);
        Assert.DoesNotContain(assets.ForSale, c => c.BusinessId == "biz_k12");
        Assert.All(assets.ForSale, c => Assert.True(c.PerYear > 0 || c.OnYourWorld && c.Why.Length > 0, $"{c.Name}: {c.PerYear} a year offered"));
        Assert.All(assets.ForSale.Where(c => c.PerYear > 0), c => Assert.NotEqual("never", c.Payback));
    }

    /// <summary>The Skimmer Magnates offer to try the clouds only of a giant of the house's that nobody skims yet (K-13: "offers to 'try the
    /// clouds' at The Spire, where my level-3 Skimmer Fleet has worked since year I").</summary>
    [Fact]
    public void K13_TheSkimmerMagnates_ComeOnlyWhereNobodySkims()
    {
        var (w, tc) = Played(1); var house = Mine(w); var eco = tc.Economy!; var bc = Content.Businesses; var cat = Content.Holdings;
        if (Economy.UnskimmedGiant(w, house.Id, bc, cat) == null)
        {
            var sys = w.Galaxy!.Systems.Values.Where(s => s.Deposit(Resource.Helium3) > 0 && !Economy.Skimmed(w, s.Id, bc, cat)).OrderBy(s => s.Id, StringComparer.Ordinal).First();
            w.Holdings["k13_claim"] = new Holding { Id = "k13_claim", OwnerId = house.Id, Name = "K-13 Claim", Specialization = StakeClaimCommand.Spec, SystemId = sys.Id, Kind = Holding.Claim };
        }
        var giant = Economy.UnskimmedGiant(w, house.Id, bc, cat)!;
        eco.Reckon(w); Assert.True(w.HasFlag(Economy.UnskimmedFlag));
        // a skimmer fleet on every giant of the house's: none is left for the Magnates
        for (int n = 0; n < 50 && Economy.UnskimmedGiant(w, house.Id, bc, cat) is { } s; n++)
            w.Businesses["k13_" + s.Id] = new Business { Id = "k13_" + s.Id, Name = "K-13 Skimmers", OwnerId = house.Id, Kind = "skimmer_fleet", SystemId = s.Id, Level = 1 };
        Assert.True(Economy.Skimmed(w, giant.Id, bc, cat));
        eco.Reckon(w); Assert.False(w.HasFlag(Economy.UnskimmedFlag));
        Assert.Contains("\"flag\": \"" + Economy.UnskimmedFlag + "\"", File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "events", "resources.json")));
    }
}
