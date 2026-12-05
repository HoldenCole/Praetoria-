using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Numbers that disagree (docs/STEAM_REVIEW.md 8, "In a game about money and standing, two numbers for one thing make players
/// distrust all of them"): the top bar's figure is the year ahead and its tooltip adds up to it; the year in brief gives the year just ended
/// in three parts that add up, one of them what the bar foretold; the House window's three yearly figures each add up from their lines;
/// a treasury is said one way; a lot on the Exchange is its unit price times its count; and a sum moves between purse and treasury at once.</summary>
public class NumbersAgreeTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, House house, Character me, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); var me = w.Protagonist!;
        return (w, tc, w.House(me.HouseId)!, me, new CommandContext(w, TestContent.Rng()));
    }
    private static bool Do(CommandContext ctx, ICommand cmd) => new CommandExecutor().TryExecute(cmd, ctx);
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 3)]
    [InlineData("the_fallen_house", 11)]
    public void The_bars_figure_is_the_year_ahead_and_its_lines_add_up_to_it_for_every_good(string scenario, int seed)
    {
        var (w, tc, house, me, ctx) = Start(scenario, seed);
        for (int y = 0; y < 4 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, tc.BeginTurn()); house = w.House(w.Protagonist!.HouseId)!;
            var ya = YearAhead.For(tc, Content)!;
            // the bar as it was reckoned before: the ledger with the fleets, less what goes out this year only, manpower kept to the muster
            var fc = tc.Economy!.Forecast(w, house.Id, tc.Fleets).Clone(); var outs = HouseAccounts.Total(HouseAccounts.Outgoings(w, Content.Holdings, house, tc.Economy));
            foreach (var k in Resource.All) fc.Add(k, -outs.Get(k));
            fc.Manpower = Economy.MusterSettle(house.Treasury.Manpower, fc.Manpower, Economy.MusterCap(w, house.Id, Content.Holdings)) - house.Treasury.Manpower;
            foreach (var r in Resource.All)
            {
                Assert.Equal(fc.Get(r), ya.Net.Get(r));
                Assert.Equal(ya.Net.Get(r), ya.Lines(r).Sum(l => l.By));   // every line, and they add up to the figure
                var shown = ya.Shown(r, 5); Assert.True(shown.Count <= 5);
                Assert.Equal(ya.Net.Get(r), shown.Sum(l => l.By));          // the small lines grouped with their sum: still adds up
            }
            // the House window's figures: what the ledger clears a year is its lines; the year ahead is that less what the household
            // takes each year and what goes out this year only (docs/PERSONA_PLAYTEST.md B3), with the standing orders
            Assert.Equal(ya.Standing(Resource.Credits), ya.Ledger.Lines.Sum(l => l.Delta.Credits));
            Assert.Equal(ya.Net.Credits, ya.Standing(Resource.Credits) - ya.EachYear(Resource.Credits) - ya.ThisYearOnly(Resource.Credits) + ya.ByOrders(Resource.Credits));
            Assert.Equal(ya.GoesOut(Resource.Credits), ya.EachYear(Resource.Credits) + ya.ThisYearOnly(Resource.Credits));
            tc.EndTurn();
        }
    }

    [Fact]
    public void The_house_windows_three_yearly_figures_each_add_up_with_a_loan_and_something_going_out_this_year()
    {
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn();
        house.Treasury.Credits = 40; Assert.True(Do(ctx, new TakeLoanCommand(me.Id, Content.Businesses)), "a loan is taken");
        Assert.True(Do(ctx, new WealthCommand(me.Id, WealthCommand.Allowance, "", WealthSystem.Generous)));
        var ya = YearAhead.For(tc, Content)!;
        Assert.True(ya.Instalment > 0); Assert.True(ya.EachYear(Resource.Credits) > 0);
        // clears a year, after the instalment: every line of the ledger, the instalment among them
        int clears = ya.Standing(Resource.Credits);
        Assert.Equal(clears, ya.Ledger.Lines.Sum(l => l.Delta.Credits));
        Assert.Contains(ya.Ledger.Lines, l => l.Source == "loan instalment" && l.Delta.Credits == -ya.Instalment);
        // before the instalment: every line but it
        Assert.Equal(clears + ya.Instalment, ya.Ledger.Lines.Where(l => l.Source != "loan instalment").Sum(l => l.Delta.Credits));
        // the year ahead: clears a year less what goes out beside it, as the top bar has it; the allowances come back each year, and are
        // not said to go out this year only (docs/PERSONA_PLAYTEST.md B3)
        Assert.Equal(ya.Net.Credits, clears - ya.Outgoings.Sum(o => o.cost.Credits));
        Assert.Contains(ya.Lines(Resource.Credits), l => l.Yearly && !l.Once && l.What.StartsWith("allowances"));
    }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 5)]
    public void The_briefs_change_is_in_three_parts_that_add_up_and_the_second_is_what_the_bar_foretold(string scenario, int seed)
    {
        var (w, tc, house, me, ctx) = Start(scenario, seed); var reports = tc.BeginTurn();
        Assert.Null(YearInBrief.Accounts(w, Resource.Credits));   // no whole year has been played yet
        int checkedYears = 0;
        for (int y = 0; y < 5 && !w.IsDynastyDead; y++)
        {
            me = w.Protagonist!; house = w.House(me.HouseId)!; ctx = new CommandContext(w, TestContent.Rng((ulong)(y + 1)));
            long open = house.Treasury.Total; AnswerAll(tc, reports);   // where the treasury stood as the year opened; answering its reports is the head's own act
            // the head acts in the year: a lot of materials bought, paid to the single credit, and something sold
            Do(ctx, new BuyGoodCommand(me.Id, Resource.Materials, 3, Content.Trade));
            if (house.Treasury.Exotics > 0) Do(ctx, new SellGoodCommand(me.Id, Resource.Exotics, 1, Content.Trade));
            long acted = house.Treasury.Total; long foretold = YearAhead.For(tc, Content)!.Exact;   // what the bar shows as the year is ended, to the single credit
            var goodsAt = YearInBrief.Kept.ToDictionary(r => r, r => house.Treasury.Get(r)); var goodsForetold = YearInBrief.Kept.ToDictionary(r => r, r => YearAhead.For(tc, Content)!.Net.Get(r));
            tc.EndTurn(); if (w.IsDynastyDead) break; reports = tc.BeginTurn();
            if (w.Protagonist!.HouseId != house.Id) break;
            var acc = YearInBrief.Accounts(w, Resource.Credits)!;
            Assert.True(acc.Foretold);
            Assert.Equal(open, acc.Open); Assert.Equal(house.Treasury.Total, acc.Close);
            Assert.Equal(acc.Change, acc.Lines.Sum(l => l.By));                       // the three parts add up to the change, to the single credit
            Assert.Equal(acted - open, acc.Acts);                                       // your own acts
            // the bar's small figure as you ended the year. Moved 2026-12-05 from its hundreds: the bar keeps single credits now, a tariff's
            // tenth and a law's share of a fleet's keep among them, so what it foretold is what the year books (docs/MONEY.md, "One ledger")
            Assert.Equal(foretold, acc.AsForetold);
            Assert.Equal(acc.Change - acc.Acts - acc.AsForetold, acc.Besides);          // and what the turn brought besides
            // the brief says the year it is of and each part; its plinth shows the same change
            string says = YearInBrief.TreasurySays(w)!;
            Assert.StartsWith($"Over year {w.Turn - 1}, the year just ended, the treasury went from {YearInBrief.SaysAt(Resource.Credits, acc.Open)} to {YearInBrief.SaysAt(Resource.Credits, acc.Close)}", says);
            foreach (var l in acc.Lines) Assert.Contains(l.What.ToLowerInvariant() + " " + YearInBrief.SaysBy(Resource.Credits, l.By), says);
            Assert.DoesNotContain("—", says); Assert.DoesNotContain(" -", says);
            if (acc.Change != 0) Assert.Equal(YearInBrief.SaysBy(Resource.Credits, acc.Change), YearInBrief.Moves(w).Single(m => m.Resource == Resource.Credits).Change);
            Assert.Contains(YearInBrief.For(w, Content), l => l.Text == says && l.Kind == YearInBrief.Money);
            // the goods the brief keeps, the same way
            foreach (var r in YearInBrief.Kept.Where(r => r != Resource.Credits))
            {
                var g = YearInBrief.Accounts(w, r)!;
                Assert.Equal(g.Change, g.Lines.Sum(l => l.By)); Assert.Equal(goodsForetold[r], g.AsForetold); Assert.Equal(goodsAt[r] - g.Open, g.Acts);
            }
            checkedYears++;
        }
        Assert.True(checkedYears >= 2, "at least two years were read");
    }

    [Fact]
    public void A_year_turned_before_the_forecast_was_kept_still_adds_up()
    {
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn(); tc.EndTurn(); tc.BeginTurn();
        foreach (var r in YearInBrief.Kept) w.WorldCounters.Remove(YearInBrief.LastKey("foretold", r));   // as a save from before it
        var acc = YearInBrief.Accounts(w, Resource.Credits)!;
        Assert.False(acc.Foretold); Assert.Equal(acc.Change, acc.Lines.Sum(l => l.By)); Assert.Equal("The standing ledger", acc.Lines[1].What);
    }

    [Fact]
    public void What_the_treasury_holds_is_said_one_way_in_an_answers_need_and_its_chip()
    {
        // docs/STEAM_REVIEW.md 8: "A wedding answer says the treasury holds 1,900, and two lines down says 1,925"
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn(); house.Treasury.Credits = 19; house.Treasury.Coin = 25;
        var ectx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var feast = new Choice { Id = "a_feast", Requirements = new ICondition[] { new ResourceCondition("self", Resource.Credits, CompareOp.Gte, 25) },
            Effects = new IEffect[] { new AdjustResourceEffect("self", Resource.Credits, -25) } };
        var need = Assert.Single(ChoiceStakes.Needs(feast, ectx));
        Assert.False(need.Met); Assert.Equal("needs at least 2,500 credits in the treasury (it holds 1,925)", need.Words);
        var chip = Assert.Single(ChoiceStakes.Items(feast, ectx, me), i => i.Kind == "resource:credits");
        Assert.Equal("1,925", chip.Before); Assert.Equal("−575", chip.After); Assert.Equal("−2,500", chip.Figure);
        Assert.Contains("the treasury holds 1,925", ChoiceStakes.Overdraws(feast, ectx, me)); Assert.Contains("575 credits below nought", ChoiceStakes.Overdraws(feast, ectx, me));
        Assert.Equal(Money.Held(house.Treasury), Money.Exact(house.Treasury.Total));
        // credits in hundreds and in single credits are one sum, and one chip
        var both = new Choice { Id = "both", Effects = new IEffect[] { new AdjustResourceEffect("self", Resource.Credits, -2), new AdjustResourceEffect("self", Resource.Coin, -14) } };
        var one = Assert.Single(ChoiceStakes.Items(both, ectx, me), i => i.Icon == "credits");
        Assert.Equal("−214", one.Figure); Assert.Equal("1,925", one.Before); Assert.Equal("1,711", one.After);
        Assert.StartsWith("−214 credits", ChoiceStakes.Of(both, ectx, me));
        // below nought, with the true minus
        house.Treasury.Credits = -6; house.Treasury.Coin = 25; Assert.Equal("−575", Money.Held(house.Treasury)); Assert.Equal("−2,575", Money.HeldAfter(house.Treasury, -20));
    }

    [Fact]
    public void No_screen_says_what_a_treasury_holds_from_its_hundreds_alone()
    {
        // a treasury's figure written from Treasury.Credits drops its single credits (1,900 for 1,925): Money.Held is the one way to say it
        string root = Path.GetFullPath(Path.Combine(ContentLocator.FindContentDir(), "..", "src")); char sep = Path.DirectorySeparatorChar; var bad = new List<string>();
        var held = new Regex(@"Money\.(Show|Credits|Signed|Of\([^,()]+,)\s*\(?\s*(Math\.Max\(0,\s*)?[\w.!?]*Treasury\.(Credits|Get\(Resource\.Credits\))\s*\)?\s*\)");
        foreach (var f in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
        {
            if (!(f.EndsWith(".cs") || f.EndsWith(".razor")) || f.Contains(sep + "obj" + sep) || f.Contains(sep + "bin" + sep)) continue;
            int n = 0; foreach (var line in File.ReadLines(f)) { n++; if (held.IsMatch(line)) bad.Add($"{Path.GetFileName(f)}:{n}"); }
        }
        Assert.True(bad.Count == 0, "a treasury said from its hundreds alone (use Money.Held): " + string.Join(", ", bad));
    }

    [Fact]
    public void A_lots_price_is_the_unit_price_times_the_count_and_the_treasury_pays_it_to_the_credit()
    {
        // docs/STEAM_REVIEW.md 8: "7,500 for five, and 1,489 a unit in the tooltip"
        var (w, tc, house, me, ctx) = Start("the_fallen_house", 1); tc.BeginTurn(); tc.EndTurn(); tc.BeginTurn();
        house.Treasury.Credits = 100000; foreach (var r in Resource.All.Where(r => r != Resource.Credits)) house.Treasury.Set(r, 60);
        var t = Content.Trade; int checks = 0;
        foreach (var good in t.Market.Goods.Select(g => g.Id))
            foreach (int n in new[] { 1, 2, 5, 7, 13 })
            {
                var buy = MarketSystem.QuoteBuy(w, t, house.Id, good, n);
                if (buy.Refusal == null)
                {
                    Assert.Equal((long)buy.Unit * n, buy.Exact); Assert.True(buy.Unit >= buy.UnitPrice * Money.PerUnit - 1e-6, "a purchase's unit is rounded up");
                    long before = house.Treasury.Total; Assert.True(Do(ctx, new BuyGoodCommand(me.Id, good, n, t))); Assert.Equal(before - buy.Exact, house.Treasury.Total); checks++;
                }
                var sell = MarketSystem.QuoteSell(w, t, house.Id, good, n);
                if (sell.Refusal == null)
                {
                    Assert.Equal((long)sell.Unit * n, sell.Exact); Assert.True(sell.Unit <= sell.UnitPrice * Money.PerUnit + 1e-6, "a sale's unit is rounded down");
                    long before = house.Treasury.Total; Assert.True(Do(ctx, new SellGoodCommand(me.Id, good, n, t))); Assert.Equal(before + sell.Exact, house.Treasury.Total); checks++;
                }
            }
        Assert.True(checks > 20);
    }

    [Fact]
    public void The_price_to_buy_is_never_below_the_price_to_sell_so_a_round_trip_never_makes_money()
    {
        // docs/STEAM_REVIEW.md 8: "buy 1,186, sell 1,309". A law of trade took 18 in the hundred off a purchase, more than half the spread:
        // the price to buy fell below the price to sell, and a good bought and sold again at once made money
        var (w, tc, house, me, ctx) = Start("the_fallen_house", 1); tc.BeginTurn(); var t = Content.Trade;
        if (!MarketSystem.HasMarket(w, house.Id, t.Holdings)) w.HoldingsOf(house.Id).First(h => h.IsPlanet).Buildings.Add(t.Holdings.ExchangeBuildings.First());
        PolicySystem.Enact(w, Content.Policies, PolicySystem.SenateHolder, "trade_charter", "open_lanes");
        PolicySystem.Enact(w, Content.Policies, house.Id, "tariffs", "free_trade");
        Assert.True(MarketSystem.SpreadPct(w, t, house.Id) == t.Market.Rules.SpreadPct);
        Assert.True(MarketSystem.TariffPct(w, t, house.Id) <= -10, "the law takes at least a tenth off a purchase: " + MarketSystem.TariffPct(w, t, house.Id));
        house.Treasury.Credits = 100000;
        foreach (var good in t.Market.Goods.Where(g => g.Buy && g.Sell).Select(g => g.Id))
        {
            Assert.True(MarketSystem.BuyPrice(w, t, house.Id, good) >= MarketSystem.SellPrice(w, t, house.Id, good), good);
            foreach (int n in new[] { 1, 3, 8 })
            {
                var buy = MarketSystem.QuoteBuy(w, t, house.Id, good, n); if (buy.Refusal != null) continue;
                long before = house.Treasury.Total; Do(ctx, new BuyGoodCommand(me.Id, good, n, t)); Do(ctx, new SellGoodCommand(me.Id, good, n, t));
                Assert.True(house.Treasury.Total <= before, $"{good} ×{n}: bought and sold at once, {before} became {house.Treasury.Total}");
            }
        }
    }

    [Fact]
    public void Each_purse_move_moves_the_sum_it_says()
    {
        // docs/STEAM_REVIEW.md 8: "moving 20,000 between them took 39 clicks"
        Assert.Equal(200, Money.ToBooks(20000)); Assert.Equal(200, Money.ToBooks(20049)); Assert.Equal(201, Money.ToBooks(20050)); Assert.Equal(0, Money.ToBooks(0)); Assert.Equal(1, Money.ToBooks(70));
        // in debt: the treasury below nought and a loan owed, the purse deep
        (World w, House house, Character me, CommandContext ctx) Fresh(int purse, int credits, int coin, int debt)
        {
            var (w, tc, house, me, ctx) = Start(); tc.BeginTurn(); me.Purse = purse; house.Treasury.Credits = credits; house.Treasury.Coin = coin; house.Debt = debt; house.LenderId = "";
            return (w, house, me, ctx);
        }
        var (w0, house0, me0, _) = Fresh(434, -12, 50, 30);
        Assert.Equal(42, WealthSystem.DebtToClear(house0));
        var picks = WealthSystem.MoveChoices(w0, me0);
        Assert.Equal(new[] { WealthSystem.PutToClear, WealthSystem.PutAll, WealthSystem.PutHalf }, picks.Select(p => p.Id).ToArray());   // nothing to take from a treasury below nought
        Assert.NotNull(WealthSystem.PurseCouldClear(w0, me0)); Assert.Contains("enough to clear it", WealthSystem.PurseCouldClear(w0, me0));
        foreach (var pick in picks)
        {
            var (w, house, me, ctx) = Fresh(434, -12, 50, 30); long total = house.Treasury.Total; int purse = me.Purse;
            if (pick.Id == WealthSystem.PutToClear)
            {
                Assert.True(Do(ctx, new WealthCommand(me.Id, WealthCommand.ClearDebt, "", "")));
                Assert.Equal(purse + pick.Amount, me.Purse); Assert.Equal(0, house.Debt); Assert.Equal(50, house.Treasury.Total);   // owes nothing, and is above nought
                Assert.Null(WealthSystem.PurseCouldClear(w, me));
            }
            else
            {
                Assert.True(Do(ctx, new WealthCommand(me.Id, WealthCommand.Move, "", pick.Amount.ToString())));
                Assert.Equal(purse + pick.Amount, me.Purse); Assert.Equal(total - (long)pick.Amount * Money.PerUnit, house.Treasury.Total);
            }
        }
        Assert.Equal(-434, picks.Single(p => p.Id == WealthSystem.PutAll).Amount); Assert.Equal(-217, picks.Single(p => p.Id == WealthSystem.PutHalf).Amount);
        // a treasury in hand: half and all of it can be taken
        var (w1, house1, me1, ctx1) = Fresh(10, 300, 7, 0);
        var takes = WealthSystem.MoveChoices(w1, me1);
        Assert.Equal(150, takes.Single(p => p.Id == WealthSystem.TakeHalf).Amount); Assert.Equal(300, takes.Single(p => p.Id == WealthSystem.TakeAll).Amount);
        Assert.DoesNotContain(takes, p => p.Id == WealthSystem.PutToClear); Assert.Null(WealthSystem.PurseCouldClear(w1, me1));
        Assert.True(Do(ctx1, new WealthCommand(me1.Id, WealthCommand.Move, "", "200")));   // 20,000 typed is 200 in the books
        Assert.Equal(210, me1.Purse); Assert.Equal(10007, house1.Treasury.Total);
        // a purse too shallow to clear the debt says nothing of clearing it, and cannot
        var (w2, house2, me2, ctx2) = Fresh(20, -12, 50, 30);
        Assert.Null(WealthSystem.PurseCouldClear(w2, me2)); Assert.DoesNotContain(WealthSystem.MoveChoices(w2, me2), p => p.Id == WealthSystem.PutToClear);
        Assert.False(Do(ctx2, new WealthCommand(me2.Id, WealthCommand.ClearDebt, "", "")));
    }

    [Fact]
    public void The_insolvency_alert_says_when_the_purse_could_clear_it_and_no_new_alert_is_added()
    {
        var (w, tc, house, me, ctx) = Start(); tc.BeginTurn(); me.Purse = 50; house.Treasury.Credits = -12; house.Treasury.Coin = 50;
        var m = CourtProjection.Build(tc, Content); var alerts = Alerts.For(w, Content, m, null);
        var money = Assert.Single(alerts, a => a.Kind == Alerts.Money && a.Text.StartsWith("Insolvent"));
        Assert.Contains("the treasury holds −1,150 credits", money.Text); Assert.Contains("enough to clear it", money.Text); Assert.Equal("house:purse", money.Go);
        // with a loan and the treasury above nought, the House window says so (PurseCouldClear) but no alert nags each year
        house.Treasury.Credits = 10; house.Treasury.Coin = 0; house.Debt = 30; house.LenderId = "";
        Assert.NotNull(WealthSystem.PurseCouldClear(w, me));
        m = CourtProjection.Build(tc, Content); Assert.DoesNotContain(Alerts.For(w, Content, m, null), a => a.Text.Contains("enough to clear"));
    }
}
