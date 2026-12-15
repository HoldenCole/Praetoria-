using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 2 of the persona loop, wave 2, area I (fleets, free companies, fuel and the military map): dry tanks that are not, a
/// company's own captain, its pay the turn after it is hired, its arrival kept, a fleet under way given a new course and what it does when
/// it comes there, a quicker pace, a carrier at an orbital yard, an officer lent against a nation, the card's keep as the ledger books
/// it, an admiral relieved, and helium-3 in a long war (docs/MILITARY.md, "Round 2: fleets and fuel").</summary>
public class R2FleetsITests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me, House foe, CommandContext ctx) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false;
        var tc = new TurnController(w, Content); var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var foe = w.Houses.Values.Where(h => h.Id != house.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        house.Treasury.Credits = 500; house.Treasury.Helium3 = 200;
        return (w, tc, house, me, foe, new CommandContext(w, TestContent.Rng()));
    }
    /// <summary>Four systems in a row, prime (core) to mid1 (middle) to tessaly (rim, the player's House Vega's barony) to empty (rim).</summary>
    private static World Rings() { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; var w = (World)m.Invoke(null, new object[] { 0 })!; w.House("vega")!.Treasury.Credits = 900; w.House("vega")!.Treasury.Helium3 = 80; w.House("vega")!.Treasury.Materials = 400; w.House("vega")!.Treasury.Manpower = 200; return w; }
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls, int readiness = 100) { var f = new Fleet { Id = id, Name = "The " + id, OwnerId = owner, SystemId = sys, Ships = new() { ["frigate"] = hulls }, Strength = hulls, Readiness = readiness, Supply = 100 }; w.Fleets[id] = f; return f; }
    private static string Name(World w, string sys) => w.Galaxy!.System(sys)!.Name;
    private static Fleet Hire(World w, House house, Character me, CommandContext ctx, string companyId)
    {
        new HireFreeCompanyCommand(me.Id, companyId, Content.Companies).Execute(ctx);
        return w.Fleets[FreeCompanySystem.FleetIdOf(companyId)];
    }

    // ---------------- I-01: dry tanks with only free companies ----------------

    [Fact]
    public void I01_A_house_whose_only_fleets_are_free_companies_is_never_told_its_tanks_are_dry()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList()) w.Fleets.Remove(f.Id);
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        Hire(w, house, me, ctx, "grey_wake");
        // the mark of dry tanks left from fleets since lost: the companies keep and fuel themselves, and nothing is held by it
        house.Treasury.Helium3 = 0; w.WorldCounters[FleetSystem.FuelShortKey(house.Id)] = 2; w.WorldFlags.Add("fuel_short");
        Assert.False(FleetSystem.Unfuelled(w, house.Id)); Assert.False(FleetSystem.DryTanks(w, house.Id));   // nothing of its own burns, so nothing is unfuelled (the playtest of 2026-12, I9)
        Assert.DoesNotContain(Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression), a => a.Text.StartsWith("The tanks are dry", StringComparison.Ordinal));
        // and the year's reckoning clears the mark: a house with nothing to burn is short of nothing
        w.Turn++; tc.Fleets.Tick(w);
        Assert.False(FleetSystem.Unfuelled(w, house.Id)); Assert.False(w.HasFlag("fuel_short"));
        // a fleet of its own that burns is held by dry tanks, as ever
        At(w, "own", house.Id, w.Fleets[FreeCompanySystem.FleetIdOf("grey_wake")].SystemId, 4);
        w.WorldCounters[FleetSystem.FuelShortKey(house.Id)] = 1; house.Treasury.Helium3 = 0;
        Assert.True(FleetSystem.DryTanks(w, house.Id));
    }

    // ---------------- I-02: a free company's own captain commands it ----------------

    [Fact]
    public void I02_A_free_companys_captain_commands_it_on_its_card_and_in_battle_and_it_is_never_out_of_supply()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies[d.Id];
        var f = Hire(w, house, me, ctx, d.Id);
        Assert.Null(FleetSystem.Commander(w, f));
        Assert.Same(c, FleetSystem.CompanyCaptain(w, new[] { f }));
        Assert.Equal(d.Tactics, FleetSystem.LeadTactics(w, new[] { f }));   // it fights led by its captain's tactics, not by none
        // it keeps and feeds itself: in supply wherever it lies
        string far = w.Galaxy!.Systems.Keys.OrderBy(s => s, StringComparer.Ordinal).Last(s => w.Galaxy.Hops(f.SystemId, s) > 3);
        Assert.True(tc.Fleets.Fed(w, f, far));
        Assert.Contains("keeps and feeds itself", tc.Fleets.SupplySays(w, f, far));
        // the card names the captain who commands it, and says it costs no keep and fuels itself
        var card = FleetCard.Of(w, house, f, tc.Fleets, Content, me, ctx);
        Assert.Equal(d.Captain, card.CompanyCaptain); Assert.Equal(d.Sex, card.CompanyCaptainSex);
        Assert.Contains("the company's own captain commands it", card.CompanyCaptainSays);
        Assert.Equal(0, card.Keep); Assert.Equal("It fuels itself.", card.FuelSays);
        Assert.Null(card.NoAdmiral);   // a company keeps its own officers
        foreach (var s in new[] { card.CompanyCaptainSays, card.KeepSays, card.FuelSays }) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); }
    }

    // ---------------- I-03, I-04: the pay, and the terms ----------------

    [Fact]
    public void I03_A_company_hired_with_just_enough_stays_through_the_turn_of_that_year_and_the_warning_comes_before_it_leaves()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        var d = Content.Companies.Def("salt_widows")!; var c = w.FreeCompanies[d.Id];
        house.Treasury.Credits = FreeCompanySystem.CostFor(w, d, c);   // just enough
        Assert.Null(new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Refusal(ctx));
        Hire(w, house, me, ctx, d.Id);
        Assert.Equal(0, house.Treasury.Credits);
        // the hire paid the first year, through the turn of this one: nothing falls due, nothing is warned of
        Assert.False(FreeCompanySystem.PayDue(w, c));
        Assert.DoesNotContain(HouseAccounts.Keeps(w, house), l => l.what == "the pay of " + d.Name);
        Assert.Empty(YearEndCheck.Unpaid(w, house, -1));
        w.Turn++; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal(house.Id, c.HiredBy); Assert.Equal(0, house.Treasury.Credits);   // it stays: it was not "paid and gone at once"
        // the next turn's pay is due: the year's outgoings name it, and the check before the year ends warns of it when it cannot be found
        Assert.True(FreeCompanySystem.PayDue(w, c));
        Assert.Contains(HouseAccounts.Keeps(w, house), l => l.what == "the pay of " + d.Name);
        var unpaid = Assert.Single(YearEndCheck.Unpaid(w, house, -1)); Assert.Equal(c.Pay, unpaid.Pay);
        Assert.Empty(YearEndCheck.Unpaid(w, house, 0));
    }

    [Fact]
    public void I04_The_terms_say_when_the_pay_falls_due_and_that_a_company_gone_at_the_peace_may_be_hired_again()
    {
        var (w, _, _, _, _, _) = Start();
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies[d.Id];
        string terms = FreeCompanySystem.Terms(w, d, c);
        Assert.Contains("the first year when it is hired, which carries it through the turn of this year, and the next at the turn after that", terms);
        Assert.Matches("It leaves at the peace (with [A-Z][^,]+|of the war it is hired for), the moment it is made, and may be hired again for another war", terms);   // round 3: the war it is hired for is named
        Assert.Contains("will never serve your house again", terms);
        Assert.DoesNotContain("—", terms); Assert.DoesNotContain("(s)", terms);
    }

    // ---------------- I-05: an arrival kept, and why it moves ----------------

    [Fact]
    public void I05_An_arrival_given_is_kept_and_when_something_named_moves_it_the_card_says_what()
    {
        var w = Rings(); var r = Content.Fleets; var ctx = new CommandContext(w, TestContent.Rng());
        var f = At(w, "first", "vega", "tessaly", 4);
        new MoveFleetCommand("self", f.Id, "prime", r).Execute(ctx);
        Assert.True(f.Promised > 0); Assert.Equal(f.Promised, FleetSystem.DueMonth(w, r, f));
        Assert.Equal("", FleetSystem.DelaySays(w, r, f));   // on time: nothing to say
        // worn under fifty, it sails half as slow again: the card says it is late, and why
        f.Readiness = r.SlowReadiness - 10;
        string late = FleetSystem.DelaySays(w, r, f);
        Assert.StartsWith("Delayed: there in the summer of year", late);
        Assert.Contains("as first given", late); Assert.Contains($"Worn to readiness {f.Readiness}, under {r.SlowReadiness}", late);
        Assert.DoesNotContain("—", late);
        // the hire panel says how long the voyage is, not a year that drifts as the years pass
        Assert.Equal("a month's sail", FleetSystem.SailSays(1));
        Assert.Equal("a season's sail", FleetSystem.SailSays(3));
        Assert.Equal("a year's sail", FleetSystem.SailSays(12));
    }

    [Fact]
    public void I05_A_hired_company_comes_in_the_season_first_promised_when_nothing_changes()
    {
        var (w, tc, house, _, _, _) = Start();
        var d = Content.Companies.Def("iron_lanterns")!; var c = w.FreeCompanies[d.Id];
        string seat = FleetSystem.HomeOf(w, new Fleet { OwnerId = house.Id, SystemId = d.Harbour })!;
        Assert.NotEqual(d.Harbour, seat);
        FreeCompanySystem.HireToGuard(w, d, c, house, 3, seat, Content.Fleets);
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        Assert.True(f.Moving); int promised = f.Promised; Assert.True(promised > 0);
        int came = -1;
        for (int i = 0; i < 6 && came < 0; i++)
        {
            int year = w.YearOfRecord; w.Turn++; tc.Fleets.Tick(w);
            Assert.Equal("", FleetSystem.DelaySays(w, Content.Fleets, f));   // nothing named has moved it
            if (!f.Moving) came = year * 12 + f.CameMonth;
        }
        Assert.Equal(seat, f.SystemId);
        Assert.Equal(promised, came);   // the season and the year it was first given, not one that slides as the years pass
    }

    // ---------------- I-06: a new course under way, and what comes after ----------------

    [Fact]
    public void I06_A_fleet_under_way_takes_a_new_course_from_its_next_stop_keeping_what_it_has_sailed()
    {
        var w = Rings(); var r = Content.Fleets; var ctx = new CommandContext(w, TestContent.Rng());
        var f = At(w, "first", "vega", "tessaly", 4);
        new MoveFleetCommand("self", f.Id, "prime", r).Execute(ctx);
        Assert.Equal(new[] { "mid1", "prime" }, f.Route);
        f.Months = 1;   // half a month into the jump to Midway
        Assert.Equal("mid1", FleetSystem.PlansFrom(f));
        Assert.Equal("it is bound there already", new MoveFleetCommand("self", f.Id, "prime", r).Refusal(ctx));
        var turn = new MoveFleetCommand("self", f.Id, "empty", r);
        Assert.Null(turn.Refusal(ctx)); turn.Execute(ctx);
        // it finishes the jump to Midway, then sails back through Tessaly to Empty, and the half month it has sailed stands
        Assert.Equal(new[] { "mid1", "tessaly", "empty" }, f.Route); Assert.Equal("empty", f.DestinationId); Assert.Equal(1, f.Months);
        Assert.Contains(w.History, h => h.Text.Contains($"{f.Name} changes course for {Name(w, "empty")}"));
        // an old voyage of a year a jump, with no route, cannot be turned
        var old = At(w, "old", "vega", "tessaly", 2); old.DestinationId = "prime"; old.Eta = 2;
        Assert.Contains("cannot be turned", new MoveFleetCommand("self", old.Id, "empty", r).Refusal(ctx));
    }

    [Fact]
    public void I06_A_course_says_what_the_fleet_does_when_it_comes_there_hold_sail_home_or_patrol()
    {
        var r = Content.Fleets;
        // hold
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng());
        var f = At(w, "first", "vega", "tessaly", 4);
        var order = new MoveFleetCommand("self", f.Id, "mid1", r, null, "hold");
        Assert.Null(order.Refusal(ctx)); order.Execute(ctx);
        Assert.Equal($"then holds {Name(w, "mid1")}", FleetSystem.ThenSays(w, f));
        w.Turn++; fs.Tick(w);
        Assert.Equal("mid1", f.SystemId); Assert.False(f.Moving); Assert.Equal("hold", f.Orders); Assert.Equal("", f.Then);

        // home: to Prime, then back to the house's seat at Tessaly within the year
        w = Rings(); fs = Fleets(); ctx = new CommandContext(w, TestContent.Rng());
        f = At(w, "first", "vega", "mid1", 4);
        Assert.Equal("tessaly", FleetSystem.HomeOf(w, f));
        new MoveFleetCommand("self", f.Id, "prime", r, null, "home").Execute(ctx);
        Assert.Equal($"then sails home to {Name(w, "tessaly")}", FleetSystem.ThenSays(w, f));
        w.Turn++; fs.Tick(w);
        Assert.Equal("tessaly", f.SystemId); Assert.False(f.Moving);
        Assert.Contains(w.History, h => h.Text.Contains($"comes to {Name(w, "prime")} and turns for home"));

        // patrol: to Midway, then between Midway and Tessaly, a season at each
        w = Rings(); fs = Fleets(); ctx = new CommandContext(w, TestContent.Rng());
        f = At(w, "first", "vega", "tessaly", 4);
        Assert.Contains("no lane runs", new MoveFleetCommand("self", f.Id, "mid1", r, null, "patrol:mid1").Refusal(ctx));   // a beat has two ends
        new MoveFleetCommand("self", f.Id, "mid1", r, null, "patrol:tessaly").Execute(ctx);
        Assert.Equal($"then patrols between {Name(w, "mid1")} and {Name(w, "tessaly")}, a season at each", FleetSystem.ThenSays(w, f));
        w.Turn++; fs.Tick(w);
        Assert.Equal("mid1|tessaly", f.Patrol);
        Assert.Contains(w.History, h => h.Text.Contains($"begins its patrol between {Name(w, "mid1")} and {Name(w, "tessaly")}"));
        Assert.Equal($"on patrol between {Name(w, "mid1")} and {Name(w, "tessaly")}", FleetSystem.PatrolSays(w, f));
        Assert.True(f.Jumps >= 2, $"it sailed its beat: {f.Jumps} jumps");
        // any new order to sail takes it off its beat
        new MoveFleetCommand("self", f.Id, "prime", r).Execute(ctx);
        Assert.Equal("", f.Patrol); Assert.Equal("", f.Then);
    }

    // ---------------- I-07: the pace ----------------

    [Fact]
    public void I07_A_jump_takes_a_month_on_a_main_lane_six_weeks_on_a_common_one_and_four_months_on_a_hard_one()
    {
        var w = Rings(); var r = Content.Fleets;
        Assert.Equal(1.0, r.MonthsMainLane); Assert.Equal(1.5, r.MonthsCommonLane); Assert.Equal(4.0, r.MonthsHardLane);
        var v = new FleetSystem.PaceView(w, r, "vega");
        Assert.Equal(2, v.LaneHalves(FleetSystem.MainLane)); Assert.Equal(3, v.LaneHalves(FleetSystem.CommonLane)); Assert.Equal(8, v.LaneHalves(FleetSystem.HardLane));
        // four common jumps are two seasons at most, four main ones a season and a month; it was sixteen to twenty-four months
        Assert.True(4 * v.LaneHalves(FleetSystem.CommonLane) <= 12); Assert.True(4 * v.LaneHalves(FleetSystem.MainLane) <= 8);
        // a worn fleet goes half as slow again
        var f = At(w, "first", "vega", "tessaly", 4, readiness: r.SlowReadiness - 1);
        Assert.Equal((3 * r.SlowPct + 99) / 100, v.Halves(f, "tessaly", "mid1"));
    }

    // ---------------- I-08: a carrier at an orbital yard ----------------

    [Fact]
    public void I08_A_carrier_is_laid_down_at_a_shipyard_world_or_an_orbital_yard()
    {
        var carrier = Content.ShipClasses.Defs.Single(c => c.Id == "carrier");
        Assert.True(carrier.BuiltAt("shipyard_world")); Assert.True(carrier.BuiltAt("orbital_yard"));
        Assert.False(carrier.BuiltAt("agri_world"));
        Assert.Equal("a shipyard world or an orbital yard", carrier.NeedSays(id => Content.Holdings.Spec(id)?.Name.ToLowerInvariant()));
    }

    // ---------------- I-09: an officer lent against a nation ----------------

    [Fact]
    public void I09_Two_houses_at_war_with_the_same_nation_are_in_the_same_war_and_an_officer_is_lent_at_0()
    {
        var (w, _, house, me, foe, _) = Start();
        var borrower = Economy.HeadOf(w, house)!;
        var lender = w.Houses.Values.Where(h => h.Id != house.Id && h.Id != foe.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null
            && w.LivingCharacters().Any(c => c.HouseId == h.Id && c.Age >= DynastySystem.AgeOfMajority && c.Id != Economy.HeadOf(w, h)!.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var head = Economy.HeadOf(w, lender)!;
        var officer = w.LivingCharacters().Where(c => c.HouseId == lender.Id && c.Age >= DynastySystem.AgeOfMajority && c.Id != head.Id).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        w.Relationship(head.Id, borrower.Id).Disposition = 5; w.Relationship(officer.Id, borrower.Id).Disposition = 0;
        Assert.Contains("lends an officer at 10", ServiceSystem.LeaveRefusal(w, head, borrower, officer, ""));
        // a nation on the map makes war on the Reach: every house of it is at war with the nation, and so in the same war
        var n = w.Nations.Where(x => x.OnMap).OrderBy(x => x.Id, StringComparer.Ordinal).First(); n.AtWar = true; n.WarSince = w.Turn; n.WarOf = "";
        Assert.Equal(n.HouseId, ServiceSystem.EnemyOf(w, house.Id));   // it was "at war with nobody"
        Assert.Equal(n.HouseId, ServiceSystem.CommonEnemy(w, lender.Id, house.Id));
        Assert.Null(ServiceSystem.LeaveRefusal(w, head, borrower, officer, ServiceSystem.EnemyOf(w, house.Id)!));
    }

    // ---------------- I-10: the card's keep is the ledger's ----------------

    [Fact]
    public void I10_A_fleets_card_reads_its_keep_from_the_ledger_line_to_the_single_credit_with_its_fuel_spelled_out()
    {
        var (w, tc, house, me, _, ctx) = Start();
        var lines = Economy.FleetLines(w, house.Id, tc.Fleets);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            var card = FleetCard.Of(w, house, f, tc.Fleets, Content, me, ctx);
            var line = lines.SingleOrDefault(l => l.Kind == "fleet" && (l.Source == f.Name || l.Source == f.Name + " (office)"));
            long booked = line == null ? 0 : -((long)line.Delta.Credits * Money.PerUnit + line.Delta.Coin);
            Assert.Equal(booked, card.Keep);
            if (card.Keep > 0) Assert.Contains(Money.Exact(card.Keep), card.KeepSays);
            if (card.FuelShares > 0) Assert.Contains($"{Counted.Of(card.FuelShares, "share")} of the house's", card.FuelSays);
        }
    }

    // ---------------- I-11: an admiral relieved, and the picker ----------------

    [Fact]
    public void I11_An_admiral_may_be_relieved_without_another_taking_the_command_and_the_picker_offers_every_grown_member()
    {
        var (w, tc, house, me, _, ctx) = Start();
        var f = w.Fleets.Values.Where(x => x.OwnerId == house.Id && x.Company.Length == 0 && x.LevyOf.Length == 0 && x.AdmiralId.Length > 0).OrderBy(x => x.Id, StringComparer.Ordinal).First();
        var admiral = w.Char(f.AdmiralId)!; var captain = FleetSystem.CaptainOf(w, f);
        var card = FleetCard.Of(w, house, f, tc.Fleets, Content, me, ctx);
        Assert.NotNull(card.NoAdmiral); Assert.Null(card.NoAdmiral!.Refusal); Assert.EndsWith("· free", card.NoAdmiral.Label);
        // every grown person of the house, each with their tactics
        var picks = FleetCard.Admirals(w, house, f, me, ctx);
        Assert.Equal(w.LivingCharacters().Count(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority), picks.Count);
        Assert.All(picks, o => Assert.Contains("(tactics ", o.Label));
        // relieved: the admiral is gone and the captain, if any, commands
        var relieve = new RelieveAdmiralCommand(me.Id, f.Id);
        Assert.Null(relieve.Refusal(ctx)); relieve.Execute(ctx);
        Assert.Equal("", f.AdmiralId);
        Assert.Contains(w.History, h => h.Text.Contains($"{admiral.Name} lays down the command of {f.Name}"));
        if (captain != null) Assert.Same(captain, FleetSystem.Commander(w, f));
        Assert.Equal("it has no admiral", relieve.Refusal(ctx));
    }

    // ---------------- I-12: helium-3 in a long war ----------------

    [Fact]
    public void I12_Helium_3_is_never_sold_for_more_than_twice_its_base_and_the_price_note_says_why()
    {
        var (w, tc, house, _, _, _) = Start();
        var d = Content.Market.Good(Resource.Helium3)!; var g = MarketSystem.Of(w, Content.Market).Goods[d.Id];
        Assert.Equal(200, d.CapPct);
        // the merchants hold three in a long war, and the price is far over the cap (as a save from before it might be)
        g.Price = d.Base * 5; g.Stock = 3; g.StockRef = 3;
        Assert.True(MarketSystem.BuyPrice(w, Content.Trade, house.Id, d.Id) <= d.Base * 2 + 1e-9);
        var q = MarketSystem.QuoteBuy(w, Content.Trade, house.Id, d.Id, 2);
        Assert.True(q.Unit <= (int)(d.Base * 2 * Money.PerUnit), $"a unit at {q.Unit}");
        // the year's market, with demand far over supply: the price aims at the cap, and the note says it is held there
        g.DemandShort = 1_000_000; g.DemandLong = 1;
        tc.Market.Tick(w);
        Assert.True(g.Target <= d.Base * 2 + 1e-9); Assert.True(MarketSystem.AtCap(w, d));
        Assert.Contains("at its cap: the factors will not ask more than twice the base", g.Cause);
    }

    [Fact]
    public void I12_A_depot_lays_in_the_houses_own_helium_3_beyond_a_years_burning_and_the_fuel_line_names_it()
    {
        var w = Rings(); var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses) { Trade = Content.Trade };
        var vega = w.House("vega")!;
        // in plain words (the QA pass of year 12: "from your own beyond a year's burning or bought while it is cheap" was hard to read)
        Assert.StartsWith("A helium depot on a world of yours stores a unit of helium-3 a year at peace, up to 6. It takes the helium-3 you have beyond a year's fuel, or buys it while the price is low, and your fleets burn it first in war.", FleetSystem.DepotSays(w, "vega"));
        Assert.EndsWith("None is built.", FleetSystem.DepotSays(w, "vega"));
        Assert.Equal("No helium depot built. One on a world of yours stores a unit of helium-3 a year at peace, up to 6. It takes the helium-3 you have beyond a year's fuel, or buys it while the price is low, and your fleets burn it first in war.", FuelPlan.For(w, Content.Fleets, "vega", 0).DepotSays);
        Assert.Equal("stores 1 helium-3 a year at peace, up to 6: what you have beyond a year's fuel, or bought while the price is low; your fleets burn it first in war", FleetSystem.DepotDoes);
        w.Holding("barony")!.Buildings.Add(FleetSystem.DepotId);
        // helium-3 dear, so nothing is bought: the depot lays in a unit of the house's own, which it has beyond a year's burning
        var he3 = MarketSystem.Of(w, Content.Market).Goods[Resource.Helium3]; he3.Price = Content.Market.Good(Resource.Helium3)!.Base * 2;
        int tanks = vega.Treasury.Helium3, credits = vega.Treasury.Credits, bill = fs.FuelBill(w, "vega");
        Assert.True(tanks > bill + FleetSystem.DepotLaysIn);
        w.Turn++; fs.Tick(w);
        Assert.Equal(FleetSystem.DepotLaysIn, FleetSystem.DepotStock(w, "vega"));
        Assert.Equal(tanks - bill - FleetSystem.DepotLaysIn, vega.Treasury.Helium3); Assert.Equal(credits, vega.Treasury.Credits);
        Assert.Equal(FleetSystem.DepotLaysIn, w.Counter(FleetSystem.DepotOwnCounter));
        Assert.EndsWith($"1 depot built, holding {FleetSystem.DepotLaysIn} of {FleetSystem.DepotHolds}.", FleetSystem.DepotSays(w, "vega"));
        // tanks with no more than a year's burning in them keep it for the fleets
        vega.Treasury.Helium3 = fs.FuelBill(w, "vega");
        w.Turn++; fs.Tick(w);
        Assert.Equal(FleetSystem.DepotLaysIn, FleetSystem.DepotStock(w, "vega"));
    }
}
