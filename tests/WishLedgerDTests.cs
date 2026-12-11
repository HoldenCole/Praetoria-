using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The players' wish 4 (the Paradox player's P1, docs/MONEY.md "One ledger"): one reckoning of the house's year that every
/// forecast reads; what the year books is what it foretold, item by item, to the single credit; goods counted at one price everywhere;
/// the head's purse reckoned with the treasury. The rounding: none. The year ahead keeps single credits as the books do, so a forecast and
/// its booking are equal to the credit; where they differ it is because the treasury could not pay (said as unpaid) or the world changed
/// in between (a law, a hull raised, one of the household gone), and each test says which it allows and why.</summary>
public class WishLedgerDTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(string scenario, int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        return (w, new TurnController(w, Content));
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }
    private static readonly string[] Household = { "keep", "tutors", "allowances", "holders" };
    /// <summary>What the household and the works will take as the year turns, line by line: when it is the same at the year's close as when
    /// the head ended it, nothing in the year changed what those items read.</summary>
    // the ventures held by a relative are in it too: one founded or given to a relative in the year is paid over at its end, and the bar at the
    // year's opening could not have foretold it (persona loop, round 1: a kinsman's venture founded in year 19 of the_fallen_house, seed 5)
    private static string Signature(World w, House h) =>
        string.Join("|", HouseAccounts.Keeps(w, h, null).Concat(HouseAccounts.Works(w, Content.Holdings, h)).Select(o => $"{o.what}:{o.cost.Credits}.{o.cost.Coin}")
            .Concat(w.Businesses.Values.Where(b => b.OwnerId == h.Id && b.HeldById.Length > 0).OrderBy(b => b.Id, StringComparer.Ordinal).Select(b => $"held:{b.Id}:{b.HeldById}")));
    private static string Fleets(World w, string houseId) =>
        string.Join("|", w.Fleets.Values.Where(f => f.OwnerId == houseId).OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => $"{f.Id}:{f.Ships.Values.Sum()}:{f.LaidUp}"));

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 3)]
    [InlineData("the_fallen_house", 11)]
    public void Each_thing_the_top_bar_foretells_is_booked_to_the_single_credit(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed); AnswerAll(tc, tc.BeginTurn());
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        house.Treasury.Credits += 400;   // enough that nothing foretold goes unpaid
        // give the year one of each kind of thing the top bar foretells beside the standing ledger
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, 2, Content.Trade)));
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Allowance, "", WealthSystem.Generous)));
        var home = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();   // the new man has no world yet
        var slow = home == null ? null : Content.Holdings.Buildings.Where(b => b.BuildTurns > 2 && !b.Megastructure).OrderBy(b => b.Id, StringComparer.Ordinal)
            .FirstOrDefault(b => new BuildCommand(me.Id, home.Id, b.Id, Content.Holdings, Content.Titles).Refusal(new CommandContext(w, TestContent.Rng())) == null);
        if (slow != null) Assert.True(Do(w, new BuildCommand(me.Id, home!.Id, slow.Id, Content.Holdings, Content.Titles)));

        var ya = YearAhead.For(tc, Content)!;   // what the top bar shows as the year is ended
        tc.EndTurn(); tc.BeginTurn();
        var items = TurnStages.Items(w);
        Assert.Equal(ya.Exact, items.Sum(i => i.AsForetold));   // every credit the bar foretold is laid against one item
        Assert.Equal(ya.Exact, YearInBrief.Accounts(w, Resource.Credits)!.AsForetold);
        Assert.Contains(items, i => i.Key == "orders"); Assert.Contains(items, i => i.Key == "allowances");
        if (slow != null) Assert.Contains(items, i => i.Key == "sites");
        foreach (var i in items) Assert.True(i.Off == 0, $"{scenario}/{seed}: {i.Says}: foretold {i.AsForetold}, booked {i.AsBooked}, unpaid {i.Unpaid}");
    }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_old_lion", 2)]
    [InlineData("the_new_man", 9)]
    [InlineData("the_fallen_house", 5)]
    public void Over_twenty_years_what_the_year_books_is_what_the_reckoning_foretold(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed); var reports = tc.BeginTurn();
        int incomeChecked = 0, householdChecked = 0, upkeepChecked = 0;
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, reports);
            var me = w.Protagonist!; var house = w.House(me.HouseId)!;
            var opening = YearAhead.For(tc, Content)!; string sigOpen = Signature(w, house);
            tc.EndTurn(); if (w.IsDynastyDead || w.Protagonist!.HouseId != house.Id) break;
            // the reckoning as the year closes, when the head's year and the other houses' are done and only the turn itself is left
            var closing = TurnStages.ForetoldOf(YearAhead.For(tc, Content)!); string sigClose = Signature(w, house), fleetsClose = Fleets(w, house.Id);
            reports = tc.BeginTurn();
            var items = TurnStages.Items(w).ToDictionary(i => i.Key);
            long Booked(string k) => items.TryGetValue(k, out var i) ? i.AsBooked : 0;
            // all that the bar foretold is laid against the items, and the year in brief says the same figure
            Assert.Equal(opening.Exact, items.Values.Sum(i => i.AsForetold));
            Assert.Equal(opening.Exact, YearInBrief.Accounts(w, Resource.Credits)!.AsForetold);
            // the standing ledger as the year turned: what the closing reckoning foretold, to the single credit, every year
            Assert.True(closing.GetValueOrDefault("income") == Booked("income"), $"{scenario}/{seed} year {w.Turn - 1}: the ledger foretold {closing.GetValueOrDefault("income")} and booked {Booked("income")}");
            incomeChecked++;
            // the fleets' keep: the same, unless a hull was raised, lost or laid up as the year turned (a levy called out by a rising)
            if (Fleets(w, house.Id) == fleetsClose)
            {
                Assert.True(closing.GetValueOrDefault("upkeep") == Booked("upkeep"), $"{scenario}/{seed} year {w.Turn - 1}: the fleets' keep foretold {closing.GetValueOrDefault("upkeep")} and booked {Booked("upkeep")}; fleets {fleetsClose}; "
                    + string.Join("; ", items.TryGetValue("upkeep", out var up) ? up.Changes.Select(c => $"{c.What} {c.By}") : Array.Empty<string>()));
                upkeepChecked++;
            }
            // the standing orders run first, before anything else in the year can move a price: always as foretold
            if (items.TryGetValue("orders", out var o)) Assert.Equal(0, o.Changed);
            // the household and the works, paid in the head's half of the turn: as foretold, or the treasury's shortfall said as unpaid,
            // unless the household or the works changed in the year (one came of age, married out, died; a site finished or abandoned)
            if (sigOpen == sigClose)
            {
                foreach (var k in Household.Append("sites"))
                    if (items.TryGetValue(k, out var it)) Assert.True(it.Changed == 0, $"{scenario}/{seed} year {w.Turn - 1}: {it.Says}: foretold {it.AsForetold}, booked {it.AsBooked}, unpaid {it.Unpaid}");
                householdChecked++;
            }
        }
        Assert.True(incomeChecked >= 10, $"only {incomeChecked} years were read");
        Assert.True(householdChecked >= incomeChecked / 2 && upkeepChecked >= incomeChecked / 2, $"the household was read in {householdChecked} years and the fleets in {upkeepChecked}, of {incomeChecked}");
    }

    [Fact]
    public void What_the_treasury_cannot_pay_is_said_as_unpaid_and_not_as_a_wrong_forecast()
    {
        var (w, tc) = Start("the_old_lion", 7); AnswerAll(tc, tc.BeginTurn());
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Allowance, "", WealthSystem.Generous)));
        var ya = YearAhead.For(tc, Content)!; long allowances = TurnStages.ForetoldOf(ya).GetValueOrDefault("allowances");
        Assert.True(allowances < 0);
        house.Treasury.Credits = -50; house.Treasury.Coin = 0;   // nothing to pay them with
        tc.EndTurn(); tc.BeginTurn();
        var it = TurnStages.Items(w).Single(i => i.Key == "allowances");
        Assert.True(it.Unpaid > 0); Assert.Equal(it.Off, it.Unpaid + it.Changed); Assert.Equal(0, it.Changed);
        Assert.Equal(-it.AsForetold, it.Unpaid - it.AsBooked);   // what was foretold is what was paid and what was not
    }

    [Theory]
    [InlineData("the_old_lion", 7)]
    [InlineData("the_new_man", 3)]
    public void Goods_are_counted_at_one_price_in_the_bar_the_stores_the_ledger_and_the_houses_worth(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed); AnswerAll(tc, tc.BeginTurn());
        var house = w.House(w.Protagonist!.HouseId)!; var ya = YearAhead.For(tc, Content)!;
        house.Treasury.Helium3 += 3; house.Treasury.Materials += 5;
        double goods = 0;
        foreach (var r in Resource.All)
        {
            Assert.Equal(Economy.WorthOf(w, r), ya.PriceOf(r));
            // a store is its count times the unit's price as shown, to the credit (round 3, the Paradox player's bug 11: "2 at 763 is 1,527")
            long unitShown = r == Resource.Credits ? Money.PerUnit : (long)Math.Round(Economy.WorthOf(w, r) * Money.PerUnit, MidpointRounding.AwayFromZero);
            Assert.Equal(house.Treasury.Get(r) * unitShown, ya.WorthOfStock(r, house.Treasury.Get(r)));
            // the stores in the house's worth: at what they would fetch (round 2, L-06), the figure the bar's tooltip says beside the year's price
            long fetch = Wealth.FetchExact(w, house.Id, r, Content.Trade, Content.Holdings); Assert.Equal(fetch, ya.FetchOf(r));
            if (r != Resource.Credits) goods += house.Treasury.Get(r) * fetch / (double)Money.PerUnit;
            if (r != Resource.Credits && ya.Net.Get(r) != 0) Assert.Contains(Money.Exact(ya.WorthOfStock(r, 1)), ya.WorthSays(r, house.Treasury.Get(r)));
            if (r != Resource.Credits && house.Treasury.Get(r) != 0 && fetch != ya.WorthOfStock(r, 1) && ya.PriceOf(r) > 0) Assert.Contains($"count at what they would fetch, {Money.Exact(fetch)} a unit: {Money.Exact(house.Treasury.Get(r) * fetch)}", ya.WorthSays(r, house.Treasury.Get(r)));
        }
        // the house's worth counts the stores at the same price, and its parts add up to it
        var parts = Wealth.Parts(w, house, Content.Holdings, Content.Businesses, tc.Economy);
        Assert.Equal(Wealth.Of(w, house, Content.Holdings, Content.Businesses, tc.Economy), parts.Sum(p => p.worth));
        // one rounding rule (persona loop round 1, E-08: "goods worth 2,593 shown as 2,500"): each good to the credit at the one price, the part to the nearest hundred
        long goodsExact = Resource.All.Where(r => r != Resource.Credits).Sum(r => house.Treasury.Get(r) * Wealth.FetchExact(w, house.Id, r, Content.Trade, Content.Holdings));
        int goodsPart = parts.Single(p => p.what.StartsWith("goods")).worth;
        Assert.Equal((int)Math.Round(goodsExact / (double)Money.PerUnit, MidpointRounding.AwayFromZero), goodsPart);
        Assert.True(Math.Abs(goods - goodsPart) < 1, $"{goods} against {goodsPart}");
        tc.Economy!.Reckon(w); Assert.Equal(house.Wealth, parts.Sum(p => p.worth));
        // the ledger's goods and the Exchange: a venture's earnings are its line at the same prices, single credits and all
        foreach (var b in w.BusinessesOf(house.Id).Take(4)) Assert.Equal((int)Math.Round(Economy.WorthOf(w, tc.Economy.VentureLine(w, b))), tc.Economy.VentureEarnings(w, b));
        // the Exchange's year for each good is the bar's
        var market = CourtProjection.Build(tc, Content).Market;
        if (market != null) foreach (var g in market.Goods) Assert.Equal(ya.Net.Get(g.Id), g.NetPerTurn);
    }

    [Fact]
    public void Every_forecast_reads_the_one_reckoning_the_ruin_warning_with_the_standing_orders()
    {
        var (w, tc) = Start("the_new_man", 3); AnswerAll(tc, tc.BeginTurn());
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, false, StandingOrders.Most, Content.Trade)));
        var ya = YearAhead.For(tc, Content)!; Assert.True(ya.Exact < 0, "a large standing purchase takes the year below nought");
        house.Treasury.Credits = (int)(-ya.Exact / Money.PerUnit) + 1;   // the treasury lasts about a year at this rate
        ya = YearAhead.For(tc, Content)!;   // and the order buys what that treasury can pay for: the reckoning is read again
        var ruin = Goals.Ruin(tc, Content, house, me);
        Assert.NotNull(ruin);
        Assert.Equal((int)Math.Floor(ya.Exact / (double)Money.PerUnit), ruin!.Net);
        Assert.Contains(Money.Coin(-ya.Exact), ruin.Says);
        // the House window's ledger is the bar's
        var lg = CourtProjection.Build(tc, Content).Ledger!;
        Assert.Equal(ya.Ledger.Lines.Count, lg.Lines.Count); Assert.Equal(ya.StandingExact, lg.Lines.Sum(l => (long)l.Delta.Credits * Money.PerUnit + l.Delta.Coin));
        // the warning before a project's shares and the End Year question say the bar's figure to the single credit
        if (MoneyTrap.Shares(w, house, ya, new Resources { Credits = 3000 }, 3) is { } shares && shares.Contains("year ahead from")) Assert.Contains(Money.SignedExact(ya.Exact), shares);
    }

    [Fact]
    public void The_purse_is_reckoned_with_the_treasury_and_its_parts_add_up()
    {
        var (w, tc) = Start("the_fallen_house", 11); AnswerAll(tc, tc.BeginTurn());
        tc.EndTurn(); var reports = tc.BeginTurn(); AnswerAll(tc, reports);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        // a quiet year: the purse takes in what was foretold, and nothing besides
        var last = PurseBook.Accounts(w)!; Assert.NotNull(last);
        Assert.Equal(last.Change, last.Acts + last.AsForetold + last.Besides);
        var lines = PurseBook.Ahead(w, me, Content, tc.Economy); Assert.NotEmpty(lines);
        Assert.Equal(WealthSystem.Pay(me) + WealthSystem.EstateIncome(w, me.Id), lines.Where(l => l.What is "the pay of your service" or "your estates").Sum(l => l.By));
        // the head puts some of the purse into the treasury and takes some back: own acts, and the flows between them
        me.Purse += 10; int at = me.Purse; long foretold = lines.Sum(l => l.By);
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Move, "", "-6")));
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Move, "", "2")));
        tc.EndTurn(); tc.BeginTurn();
        var y = PurseBook.Accounts(w)!;
        Assert.Equal(6, y.IntoTreasury); Assert.Equal(2, y.FromTreasury);
        Assert.Equal(10 - 6 + 2, y.Acts);   // the 10 given above and what was moved each way are the head's own acts
        Assert.Equal(foretold, y.AsForetold);
        Assert.Equal(y.Change, y.Acts + y.AsForetold + y.Besides);
        string says = PurseBook.Says(y);
        Assert.Contains(Money.Show(y.Open), says); Assert.Contains(Money.Show(y.Close), says); Assert.Contains("put into the treasury", says);
        Assert.DoesNotContain("—", says); Assert.DoesNotContain(" -", says);
    }

}
