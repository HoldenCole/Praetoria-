using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Round 1 of the persona loop, brief E (accounts and the ledger): every sum closes. The year's book of the treasury and of the
/// head's purse adds up to the credit every year (open + your own acts + as foretold + every line of the turn besides = close), the close
/// is what the account held as the next year opened, and nothing moves outside every part of the turn without a name; court awards and
/// inheritances are named lines in the year they move; a venture of the head's own is the purse's and not the house's; and the figures one
/// thing is shown by on several screens are read from one source.</summary>
public class R1AccountsETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private readonly ITestOutputHelper _out;
    public R1AccountsETests(ITestOutputHelper output) { _out = output; }
    private static (World w, TurnController tc) Start(string scenario, int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        return (w, new TurnController(w, Content));
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }

    // ---------------- E-01, E-02, E-03: the soak: every year's book closes, for the treasury and for the purse ----------------

    [Theory]
    [InlineData("the_old_lion", 1)]
    [InlineData("the_new_man", 1)]
    [InlineData("the_fallen_house", 1)]
    [InlineData("the_circling_heir", 1)]
    [InlineData("the_risen_officer", 1)]
    [InlineData("the_imperial_court", 1)]
    public void Over_twenty_years_every_years_book_closes_to_the_credit(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed); var reports = tc.BeginTurn();
        int treasuryYears = 0, purseYears = 0, named = 0;
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, reports);
            tc.EndTurn(); if (w.IsDynastyDead) break;
            reports = tc.BeginTurn();
            if (YearInBrief.Closes(w) is { } check)
            {
                var acc = YearInBrief.Accounts(w, Resource.Credits)!; var lines = TurnStages.Besides(w, acc.Besides);
                Assert.Equal(acc.Besides, lines.Sum(l => l.By));   // the lines of the turn besides add up to it, to the single credit
                Assert.True(check.Closes, $"{scenario} year {w.Turn - 1}: {check.Says((w.Turn - 1).ToString(), w.Turn.ToString())}");
                Assert.Equal(acc.Close, w.House(w.Protagonist!.HouseId)!.Treasury.Total);   // and the close is what the top bar shows as the year opens
                treasuryYears++; named += lines.Count(l => TurnStages.Parts.All(p => !l.What.StartsWith(p.says, StringComparison.Ordinal)) && l.What != TurnStages.RestSays);
            }
            if (YearInBrief.PurseCloses(w) is { } purse)
            {
                var y2 = PurseBook.Accounts(w)!;
                Assert.Equal(y2.Besides, PurseBook.Besides(w, y2).Sum(l => l.By));
                Assert.True(purse.Closes, $"{scenario} year {w.Turn - 1}, the purse: {purse.Says((w.Turn - 1).ToString(), w.Turn.ToString())}");
                Assert.Equal(y2.Close, w.Protagonist!.Purse);
                purseYears++;
            }
        }
        _out.WriteLine($"{scenario}: {treasuryYears} years of the treasury and {purseYears} of the purse closed; {named} named lines");
        Assert.True(treasuryYears >= 10, $"only {treasuryYears} years were checked");
    }

    private static long X(Resources r) => (long)r.Credits * Money.PerUnit + r.Coin;
    /// <summary>A year in, so the year's book is kept and the next one can be checked.</summary>
    private static (World w, TurnController tc, Character me, House mine) Begun(string scenario = "the_old_lion", int seed = 7)
    {
        var (w, tc) = Start(scenario, seed); AnswerAll(tc, tc.BeginTurn()); tc.EndTurn(); AnswerAll(tc, tc.BeginTurn());
        w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);   // these are about the books, not about an old head dying in the middle of one
        return (w, tc, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }
    private static void Turn(TurnController tc) { tc.EndTurn(); AnswerAll(tc, tc.BeginTurn()); }
    private static void BookCloses(World w, string what)
    {
        var check = YearInBrief.Closes(w); Assert.NotNull(check);
        Assert.True(check!.Closes, $"{what}: {check.Says((w.Turn - 1).ToString(), w.Turn.ToString())}");
        var acc = YearInBrief.Accounts(w, Resource.Credits)!; Assert.Equal(acc.Besides, TurnStages.Besides(w, acc.Besides).Sum(l => l.By));
    }

    // ---------------- E-01: a court's award and an inheritance are named lines, in the year they move, and the book closes ----------------

    [Fact]
    public void E01_a_court_award_is_a_named_line_of_the_turn_besides_and_the_year_s_book_closes_with_it()
    {
        var (w, tc, me, mine) = Begun();
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && !w.AtWar(mine.Id, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        var them = others[0]; var bench = others[1];
        var judge = new Character { Id = "e_judge", Name = "Test Judge", HouseId = bench.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; judge.NatureTraits.Add("Just");
        w.Characters[judge.Id] = judge; bench.Members.Add(judge.Id); w.Pools[judge.Id] = ActionPools.ForNpc();
        w.Magistrates.RemoveAll(m => m.OfficeId == LadderSystem.Praetor); w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = bench.Id, CharacterId = judge.Id, SinceTurn = w.Turn });
        w.OfficeWork.RemoveAll(b => b.Kind == LadderSystem.Case);
        w.OfficeWork.Add(new OfficeBusiness { Id = "e_case", RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = mine.Id,
            RightId = mine.Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10, Held = true, PlaintiffId = them.Id });
        them.Treasury.Credits = Math.Max(them.Treasury.Credits, 200); them.Treasury.Influence = 0;
        Turn(tc);
        var ruling = w.Judgments.LastOrDefault(j => j.Turn == w.Turn - 1 && j.Kind == "suit" && (j.WinnerId == mine.Id || j.LoserId == mine.Id) && j.Sum > 0);
        Assert.NotNull(ruling);
        var acc = YearInBrief.Accounts(w, Resource.Credits)!; var lines = TurnStages.Besides(w, acc.Besides);
        bool won = ruling!.WinnerId == mine.Id; var other = w.House(won ? ruling.LoserId : ruling.WinnerId)!;
        var line = Assert.Single(lines, l => l.What.Contains(won ? "from " + other.Name : "to " + other.Name) && (l.What.Contains("court") || l.What.Contains("terms")));
        Assert.Equal((won ? 1 : -1) * (long)ruling.Sum * Money.PerUnit, line.By);   // its own line, to the credit, not folded into "offices"
        BookCloses(w, "the year of the award");
    }

    [Fact]
    public void E01_a_purse_left_by_one_who_dies_comes_to_the_head_in_the_year_of_the_death_named_and_the_purse_closes()
    {
        var (w, tc, me, mine) = Begun();
        var aunt = new Character { Id = "e_aunt", Name = "Vera Testa", HouseId = mine.Id, Age = 99, Sex = "female", Purse = 9 };
        w.Characters[aunt.Id] = aunt; mine.Members.Add(aunt.Id); w.Pools[aunt.Id] = ActionPools.ForNpc();
        Turn(tc);
        Assert.False(aunt.Alive);
        var year = PurseBook.Accounts(w); Assert.NotNull(year);
        var left = Assert.Single(PurseBook.Besides(w, year!), l => l.What == "Left to you by Vera Testa");
        Assert.True(left.By >= 9, $"{left.By}");   // all she had the day she died (9 and what came to her in the year), in the books' hundreds
        var check = YearInBrief.PurseCloses(w)!; Assert.True(check.Closes, check.Says("x", "y"));
        Assert.False(YearInBrief.PurseSaidAlready(w, check));   // a named line besides: the brief keeps the check, which names it
        Assert.Equal(year!.Close, me.Purse);
        BookCloses(w, "the year of the death");
    }

    // ---------------- E-05: a claim's card is what the ledger books, its keep charged; and the year's book closes with it ----------------

    [Fact]
    public void E05_a_claim_staked_books_what_its_card_said_its_keep_charged_and_the_year_closes()
    {
        var (w, tc, me, mine) = Begun("the_new_man", 1);
        mine.Treasury.Credits += 100; mine.Treasury.Materials += 50; var ctx = new CommandContext(w, TestContent.Rng());
        var sys = w.Galaxy!.Systems.Values.Where(s => s.Belt > 0).OrderBy(s => s.Id, StringComparer.Ordinal)
            .FirstOrDefault(s => new StakeClaimCommand(me.Id, s.Id, Content.Holdings, Content.Businesses).Refusal(ctx) == null);
        Assert.NotNull(sys);
        var card = tc.Economy!.ClaimYield(w, mine.Id, sys!.Id);
        Assert.True(Do(w, new StakeClaimCommand(me.Id, sys.Id, Content.Holdings, Content.Businesses)));
        var claim = w.Holdings.Values.Single(h => h.IsClaim && h.OwnerId == mine.Id && h.SystemId == sys.Id);
        var line = tc.Economy.Compute(w, mine.Id).Lines.Single(l => l.Source == claim.Name);
        foreach (var r in Resource.All) Assert.Equal(card.Get(r), line.Delta.Get(r));
        var spec = Content.Holdings.Spec(StakeClaimCommand.Spec)!;
        if (spec.Upkeep.Credits > 0) Assert.Equal(-spec.Upkeep.Credits, line.Delta.Credits);   // the keep, not cancelled by a tithe or a bonus
        Assert.Contains("materials", ClaimOption.ClaimYieldSays(card));
        Assert.NotEmpty(tc.Economy.ClaimSays(w, claim));
        Turn(tc);
        BookCloses(w, "the year of the claim");
    }

    // ---------------- E-04: a venture of the head's own is the purse's, and both books close ----------------

    [Fact]
    public void E04_a_venture_settled_on_the_head_is_not_in_the_house_s_ledger_but_in_the_purse_s_year_ahead()
    {
        var (w, tc, me, mine) = Begun("the_new_man", 1);
        var sys = w.HoldingsOf(mine.Id).Select(h => h.SystemId).FirstOrDefault(s => s.Length > 0) ?? w.Galaxy!.Capital;
        var b = FoundBusinessCommand.Open(w, mine, Content.Businesses.Def("trading_company")!, w.Galaxy!.System(sys)!); b.Founded = w.Turn - 1; b.HeldById = me.Id;
        Assert.True(VentureSystem.OwnOfHead(w, b));
        Assert.DoesNotContain(tc.Economy!.Compute(w, mine.Id).Lines, l => l.Source == b.Name);
        Assert.Contains(PurseBook.Ahead(w, me, Content, tc.Economy), l => l.What.Contains(b.Name));
        Turn(tc);
        BookCloses(w, "the year of the head's venture");
        var purse = YearInBrief.PurseCloses(w); Assert.NotNull(purse); Assert.True(purse!.Closes, purse.Says("x", "y"));
        // the purse's year is said once in the brief: with nothing named besides, the check is the purse's own line again, and left out
        if (PurseBook.Besides(w, PurseBook.Accounts(w)!).Count == 0) Assert.True(YearInBrief.PurseSaidAlready(w, purse));
        Assert.False(YearInBrief.PurseSaidAlready(w, YearInBrief.Closes(w)!));   // the treasury's check is always said
        Assert.StartsWith("Over year II your purse went from ", PurseBook.Says(PurseBook.Accounts(w)!, "Over year II"));
    }

    // ---------------- E-11: halves that are halves, the treasury as the top bar says it ----------------

    [Fact]
    public void E11_terms_and_the_purse_s_half_are_halves_or_said_about_one()
    {
        var even = new OfficeBusiness { Stake = 10 }; var odd = new OfficeBusiness { Stake = 15 };
        Assert.Equal(Money.Credits(5) + ", half of the " + Money.Show(10), LadderSystem.HalfSays(even));
        Assert.Equal(Money.Credits(7) + ", about half of the " + Money.Show(15), LadderSystem.HalfSays(odd));
        var (w, _, me, mine) = Begun();
        mine.Treasury.Credits = 5; mine.Treasury.Coin = 50;
        var moves = WealthSystem.MoveChoices(w, me);
        var half = moves.Single(m => m.Id == WealthSystem.TakeHalf); Assert.StartsWith("About half", half.Label); Assert.Contains(Money.Held(mine.Treasury), half.Says);
        var all = moves.Single(m => m.Id == WealthSystem.TakeAll); Assert.Equal(5, all.Amount); Assert.Contains("550", all.Says);
        Assert.Equal("550", Money.HeldOf(mine.Treasury, Resource.Credits));
    }

    // ---------------- E-16: a venture wound up is told where the player looks, and the book closes ----------------

    [Fact]
    public void E16_a_venture_wound_up_is_alerted_by_name_with_what_came_back()
    {
        var (w, tc, me, mine) = Begun("the_new_man", 1);
        var sys = w.HoldingsOf(mine.Id).Select(h => h.SystemId).FirstOrDefault(s => s.Length > 0) ?? w.Galaxy!.Capital;
        var b = FoundBusinessCommand.Open(w, mine, Content.Businesses.Def("commodity_warehouse")!, w.Galaxy!.System(sys)!); b.Founded = w.Turn - 3; b.LosingYears = VentureSystem.FailsAfter - 1;
        b.Level = 0;   // it earns nothing at all
        Turn(tc);
        Assert.Null(w.Business(b.Id));
        Assert.Contains(VentureSystem.WoundUpThisYear(w), x => x.Name == b.Name);
        Assert.Contains(w.News, n => n.Text.Contains(b.Name) && n.Text.Contains("wound up") && n.Target == "exchange:ventures");
        BookCloses(w, "the year of the winding up");
    }

    // ---------------- E-12: one fuel outlook ----------------

    [Fact]
    public void E12_the_fuel_outlook_says_what_comes_up_what_an_order_sells_and_what_is_burned()
    {
        var fill = FleetSystem.Outlook(21, 1, new FleetSystem.FuelFlow(2, 0, 0));
        Assert.Equal(-1, fill.Years); Assert.Equal(1, fill.Net); Assert.Contains("2 come up", fill.Says);   // the count agrees with its verb (round 1, A-07): "1 comes up", "2 come up" Assert.DoesNotContain("none comes up", fill.Says);
        var sold = FleetSystem.Outlook(21, 1, new FleetSystem.FuelFlow(2, -6, 0));
        Assert.Equal(-5, sold.Net); Assert.Equal(-1, sold.Years); Assert.Contains("sells 6", sold.Says);   // only the sale empties the tanks: the fleets are covered
        var dry = FleetSystem.Outlook(10, 4, new FleetSystem.FuelFlow(1, 0, 0));
        Assert.Equal(-3, dry.Net); Assert.Equal(3, dry.Years);
        // the old reckoning from a net figure keeps its answer
        Assert.Equal(FleetSystem.Outlook(10, 4, -3).Years, dry.Years);
    }

    [Fact]
    public void E12_with_a_standing_sell_order_the_fuel_panel_the_top_bar_and_the_alert_read_one_outlook()
    {
        var (w, tc, me, mine) = Begun();
        mine.Treasury.Helium3 = Math.Max(mine.Treasury.Helium3, 20);
        Assert.True(Do(w, new StandingOrderCommand(me.Id, Resource.Helium3, true, 3, Content.Trade)));
        var ya = YearAhead.For(tc, Content)!; var flow = ya.Helium3Flow();
        Assert.True(flow.ByOrders < 0, "the order sells");
        var outlook = AdvisorReports.Helium3Outlook(w, Content, mine, ya);
        Assert.Equal(ya.Net.Helium3, outlook.Net);   // the top bar's figure and the outlook's are one
        Assert.Contains("sells", outlook.Says);
        var plan = FuelPlan.For(w, Content.Fleets, mine.Id, flow);
        Assert.Equal(outlook.Says, plan.Now.Says); Assert.Equal(outlook.Years, plan.Now.Years);
    }

    // ---------------- E-13: what the steward begins is foretold, and booked as foretold ----------------

    [Fact]
    public void E13_what_the_steward_begins_is_foretold_in_the_year_ahead_and_booked_as_foretold()
    {
        var (w, tc, me, mine) = Begun();
        var s = new Character { Id = "e_steward", Name = "Able Steward", HouseId = mine.Id, Age = 30, Sex = "male", CareerTrack = "stewardship" }; s.Skills["administration"] = 3;
        w.Characters[s.Id] = s; mine.Members.Add(s.Id); w.Pools[s.Id] = ActionPools.ForNpc(); w.Relationship(s.Id, me.Id).Disposition = 40;
        mine.Treasury.Credits = Math.Max(mine.Treasury.Credits, 400); mine.Treasury.Materials = Math.Max(mine.Treasury.Materials, 200);
        Assert.True(Do(w, new DelegateCommand(me.Id, HouseholdSystem.Steward, s.Id, 50)));
        var ya = YearAhead.For(tc, Content)!;
        var foretold = ya.Works.Where(x => x.what.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(foretold);
        Turn(tc);
        var item = Assert.Single(TurnStages.Items(w), i => i.Key == TurnStages.StewardPart);
        Assert.Equal(-foretold.Sum(f => X(f.cost)), item.AsForetold);
        Assert.Equal(item.AsForetold, item.AsBooked);
        Assert.NotEmpty(item.Did); Assert.Equal(item.AsBooked, item.Did.Sum(d => d.By));   // each thing begun, by name, and they add up
        BookCloses(w, "the steward's year");
    }

    // ---------------- E-06: a building's yield and its payback from one figure; a schedule that adds up ----------------

    [Fact]
    public void E06_the_build_list_s_yield_is_the_one_the_payback_is_reckoned_from_and_a_schedule_adds_up_to_the_cost()
    {
        var y = new BuildYield(new Resources(), new Resources(), new Resources(), 1.52, 44.0);
        Assert.Equal(2, y.PerYear); Assert.Equal(152, y.PerYearExact); Assert.Equal("+152", Money.SignedExact(y.PerYearExact));
        Assert.Equal((int)Math.Ceiling(44.0 * Money.PerUnit / y.PerYearExact), y.PaybackYears);
        Assert.False(new BuildYield(new Resources(), new Resources(), new Resources(), 0.004, 10).Pays);
        var cost = new Resources { Credits = 17, Materials = 5 };
        foreach (int years in new[] { 1, 2, 3, 4 })
        {
            var shares = ProjectSystem.Schedule(cost, years);
            foreach (var r in Resource.All) Assert.Equal(cost.Get(r), shares.Sum(x => x.Get(r)));
            string said = CourtProjection.SharesSaid(cost, years);
            Assert.Contains(CourtProjection.Bundle(shares[0]), said);
            if (years > 1) Assert.DoesNotContain("the same each year", said);
        }
    }

    // ---------------- E-07: every good in the year's stores ----------------

    [Fact]
    public void E07_the_stores_name_every_good_the_house_holds_or_the_year_moved()
    {
        var (w, tc, me, mine) = Begun();
        mine.Treasury.Isotopes = Math.Max(1, mine.Treasury.Isotopes); mine.Treasury.Exotics = Math.Max(1, mine.Treasury.Exotics);
        var stores = YearInBrief.Stores(w);
        foreach (var r in Resource.All.Where(r => r != Resource.Credits && mine.Treasury.Get(r) != 0)) Assert.Contains(stores, s => s.Resource == r);
        Assert.All(stores, s => Assert.NotEqual(Resource.Credits, s.Resource));
        if (YearInBrief.StoresSay(w) is { } says) foreach (var s in stores) Assert.Contains(s.Label, says);
        // one of a good is said in the singular after its count: "1 exotic", not "1 exotics"
        Assert.Equal("exotic", new YearInBrief.Store(Resource.Exotics, "exotics", "1", null).Named);
        Assert.Equal("exotics", new YearInBrief.Store(Resource.Exotics, "exotics", "4", null).Named);
    }

    // ---------------- E-08, E-09: one wealth figure, to the credit, with parts that add up ----------------

    [Fact]
    public void E08_the_house_s_worth_is_its_parts_added_up_to_the_credit_and_ranked_at_that_figure()
    {
        var (w, tc, me, mine) = Begun();
        var parts = Wealth.PartsExact(w, mine, Content.Holdings, Content.Businesses, tc.Economy);
        long exact = Wealth.Exact(w, mine, Content.Holdings, Content.Businesses, tc.Economy);
        Assert.Equal(exact, parts.Sum(p => p.credits));
        Assert.Equal(mine.Treasury.Total, parts.Single(p => p.what == Wealth.TreasuryPart).credits);
        var hundreds = Wealth.Parts(w, mine, Content.Holdings, Content.Businesses, tc.Economy);
        foreach (var (what, worth) in hundreds) Assert.Equal((int)Math.Round(parts.Single(p => p.what == what).credits / (double)Money.PerUnit, MidpointRounding.AwayFromZero), worth);
        Assert.Equal(1 + TheHouses.Of(w).Count(h => h.Id != mine.Id && (long)h.Wealth * Money.PerUnit > exact), Wealth.RankNow(w, mine.Id, exact));
        var lg = CourtProjection.Build(tc, Content).Ledger;
        if (lg != null) { Assert.Equal(exact, lg.WealthNow); Assert.Equal(exact, lg.WealthParts.Sum(p => p.credits)); Assert.Equal(Wealth.RankNow(w, mine.Id, exact), lg.Rank); }
        var other = TheHouses.Of(w).First(h => h.Id != mine.Id);
        var known = Wealth.Known(w, mine, other); Assert.NotNull(known);
        if (mine.Duty(HouseholdSystem.Spymaster) == null) Assert.False(known!.Value.exact);
    }

    // ---------------- E-10: the start explained ----------------

    private static CustomCharacter Scion()
    {
        var c = CharacterWorkshop.Presets(Content).Single(p => p.name == "The New Man").spec.Clone();
        c.Mode = CustomCharacter.Free; c.Background = "merchant_scion"; c.Worlds = new List<string> { "sorrow" };
        c.Ventures = new List<VentureSpec> { new() { Kind = "trading_company", System = "sorrow" } };
        return c;
    }
    private static World Blank(CustomCharacter c) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), CharacterWorkshop.BaseFor(c)), 1);

    [Fact]
    public void E10_the_venture_picker_says_what_the_venture_earns_in_play_and_the_provinces_a_start_is_given()
    {
        var c = Scion(); Assert.Empty(CharacterWorkshop.Problems(c, Content, Blank(c)));
        var start = CharacterWorkshop.StartWorld(c, Content, Blank(c));
        var inPlay = CharacterWorkshop.VentureInPlay(start, Content, "trading_company", "sorrow", c.Ventures[0]);
        var w = Blank(c); CharacterWorkshop.Apply(w, Content, c); var tc = new TurnController(w, Content); CharacterWorkshop.Finish(tc, c);
        var house = w.House(w.Protagonist!.HouseId)!; var b = w.BusinessesOf(house.Id).Single(x => x.Kind == "trading_company");
        var booked = tc.Economy!.VentureLine(w, b);
        foreach (var r in Resource.All) Assert.Equal(booked.Get(r), inPlay.Get(r));
        Assert.Equal(booked.Coin, inPlay.Coin);
        var says = CharacterWorkshop.VentureInPlaySays(start, Content, c.Ventures[0]);
        Assert.Contains(CourtProjection.Bundle(Content.Businesses.Def("trading_company")!.Yield), says);
        if (Resource.All.Any(r => booked.Get(r) != Content.Businesses.Def("trading_company")!.Yield.Get(r))) Assert.Contains("Here the first year books", says);
        // the provinces the creator shows are the ones the game gives
        var shown = CharacterWorkshop.ProvincesBrought(start, Content).Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var given = w.ProvincesOf(house.Id).Where(x => x.h.OwnerId != house.Id).Select(x => x.h.Provinces[x.i].Name).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(given, shown);
    }

    [Fact]
    public void E10_the_house_page_s_start_adds_up_to_the_coin_in_hand_as_year_one_opens()
    {
        var c = Scion(); var w = Blank(c); CharacterWorkshop.Apply(w, Content, c);
        var tc = new TurnController(w, Content); CharacterWorkshop.Finish(tc, c); tc.BeginTurn();
        var house = w.House(w.Protagonist!.HouseId)!; var bg = Content.Backgrounds.ById("merchant_scion")!;
        var st = TheStart.Of(w); Assert.NotNull(st);
        Assert.Equal((long)c.Treasury["credits"] * Money.PerUnit, st!.Made);
        var given = Assert.Single(st.Given); Assert.Equal(bg.Treasury.Total, given.By); Assert.Contains(bg.Name, given.What);
        Assert.Equal(house.Treasury.Total, st.Opened);   // the coin in hand as year I opens, before anything is done in it
        Assert.Equal(st.Opened, st.Made + st.Given.Sum(l => l.By) + st.Ledger.Sum(l => l.By) + st.Rest);
        Assert.Equal(st.Turn, st.Ledger.Sum(l => l.By) + st.Rest);
        Assert.Contains(st.Ledger, l => l.What.Contains("Trading Company"));   // the venture's first year, named
        tc.EndTurn(); tc.BeginTurn(); Assert.Null(TheStart.Of(w));   // year I only
    }

    // ---------------- E-14: one rounding rule in the ledger ----------------

    [Fact]
    public void E14_each_ledger_line_s_whole_worth_is_its_credits_and_its_goods_to_the_credit()
    {
        var (w, tc, me, mine) = Begun("the_new_man", 1);
        var lg = tc.Economy!.Compute(w, mine.Id);
        foreach (var l in lg.Lines)
        {
            var (credits, goods, whole) = Economy.LineWorthExact(w, l.Delta);
            Assert.Equal(X(l.Delta), credits); Assert.Equal(credits + goods, whole);
            var (_, gH, _) = Economy.LineWorth(w, l.Delta); Assert.InRange(goods - (long)gH * Money.PerUnit, -Money.PerUnit, Money.PerUnit);
            if (Resource.All.Any(r => r != Resource.Credits && l.Delta.Get(r) != 0 && Economy.WorthOf(w, r) > 0)) Assert.NotEqual(0, whole);
        }
        Assert.Equal(lg.Exact, lg.Lines.Sum(l => Economy.LineWorthExact(w, l.Delta).credits));
    }

    // ---------------- E-15: the growth said is the growth applied ----------------

    [Fact]
    public void E15_a_world_s_growth_as_its_panel_says_it_is_what_the_year_applies()
    {
        var (w, tc) = Start("the_old_lion", 7); var eco = tc.Economy!;
        var h = w.Holdings.Values.Where(x => x.IsPlanet && x.Population > 0 && x.Unrest < 20 && !w.Sieges.ContainsKey(x.Id) && w.House(x.OwnerId) != null && !World.Outsider(x.OwnerId))
            .OrderBy(x => x.Id, StringComparer.Ordinal).First(x => eco.GrowthAYear(w, x) is { full: false, hundredths: > 0 });
        var g = eco.GrowthAYear(w, h)!.Value;
        long before = h.Population * 100L + Math.Clamp(h.GrowthCarry, 0, 99);
        eco.Accrue(w);
        long after = h.Population * 100L + h.GrowthCarry;
        if (h.Unrest <= 50) Assert.Equal(g.hundredths, after - before);
        Assert.InRange(g.citizensPct, 0, 100);
        Assert.Contains("in the hundred a year", eco.GrowthSays(w, h));
        var probe = new Holding { Id = "probe", Population = 40, OwnerId = h.OwnerId, Specialization = h.Specialization, SystemId = h.SystemId };
        Assert.Equal(80, Economy.GrowthHundredths(probe, 2));   // a world of 40 with 2 points of growth gains 0.8 of a point: about 4 in the hundred of its citizens
        probe.Population = 10; Assert.Equal(2 * Economy.GrowthFloor, Economy.GrowthHundredths(probe, 2));   // a new colony fills by settlers
    }

    // ---------------- E-17: what spends clout, at the prices the acts charge ----------------

    [Fact]
    public void E17_the_clout_tooltip_lists_what_spends_clout_at_the_prices_charged_and_not_decrees()
    {
        var (w, tc, me, mine) = Begun();
        var uses = CloutUses.Of(Content);
        Assert.Contains(uses, u => u.clout == LadderSystem.BringClout && u.what.Contains("suit"));
        Assert.Contains(uses, u => u.clout == Content.Holdings.Provinces.DemandInfluence);
        Assert.Contains(uses, u => u.clout == Content.Exchange.Rules.IncorporateInfluence);
        string says = CloutUses.Says(w, Content, mine.Id);
        foreach (var (what, clout) in uses) Assert.Contains($"{what} ({clout} clout)", says);
        Assert.Contains("not clout", says); Assert.DoesNotContain("decrees and the Exchange spend it", says);
        var rate = Content.Holdings.Rates.First(r => r.Give == Resource.Influence && r.Get == Resource.Credits);
        Assert.Contains(Money.Credits(ExchangeCommand.Received(w, mine.Id, rate, Content.Holdings, 1)), says);
    }
}
