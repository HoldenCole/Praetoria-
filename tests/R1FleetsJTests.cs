using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 1 of the persona loop, area J (fleets, movement and logistics): several jumps a year, the route system by system, holding
/// and intercepting, the shipyard's build time and queue, supply from a claim, readiness booked by its cause, the Old Lion's own fleet,
/// free companies (their captain, their peace, a hire at peace, their distance, their own fuel), a refit away from home, the venture's new
/// name, invasions on Hard, the threat in the Military header and an easier helium-3 bill for a long war (docs/MILITARY.md, docs/BEYOND.md).</summary>
public class R1FleetsJTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    /// <summary>Four systems in a row, prime (core, House Aurelian's) to mid1 (middle, House Corwin's) to tessaly (rim, the player's House
    /// Vega's barony) to empty (rim).</summary>
    private static World Rings() { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; var w = (World)m.Invoke(null, new object[] { 0 })!; w.House("vega")!.Treasury.Credits = 900; w.House("vega")!.Treasury.Helium3 = 80; w.House("vega")!.Treasury.Materials = 400; w.House("vega")!.Treasury.Manpower = 200; return w; }
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls, int readiness = 100) { var f = new Fleet { Id = id, Name = "The " + id, OwnerId = owner, SystemId = sys, Strength = hulls, Readiness = readiness, Supply = 100 }; w.Fleets[id] = f; return f; }
    private static (World w, TurnController tc, House house, Character me, CommandContext ctx) OldLion(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); var me = w.Protagonist!;
        return (w, tc, w.House(me.HouseId)!, me, new CommandContext(w, TestContent.Rng()));
    }

    /// <summary>The Old Lion as it began before round 1 (J-09): his son commands the Lion's Fleet and he commands none. For the tests of
    /// the Senate and the consulship that were written for that start, and are of something else: call it before the turn controller.</summary>
    public static void TheSonCommands(World w)
    {
        if (w.Fleets.TryGetValue("fleet_castellan", out var lion) && lion.AdmiralId == w.ProtagonistId) { lion.AdmiralId = lion.CaptainId; lion.CaptainId = ""; }
    }

    // ---------------- J-01, J-02: several jumps a year, and the route system by system ----------------

    [Fact]
    public void J01_A_fleet_makes_several_jumps_a_year_by_the_lane_and_comes_there_in_a_season_worn_and_fuelled_by_the_jump()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng()); var r = Content.Fleets;
        var f = At(w, "first", "vega", "tessaly", 4);
        // the rim lane into the middle ring is a common one (6 months), the lane from the middle into the core a main one (4)
        var legs = FleetSystem.Plan(w, r, f, "prime");
        Assert.Equal(new[] { "mid1", "prime" }, legs.Select(l => l.SystemId));
        Assert.Equal(new[] { FleetSystem.CommonLane, FleetSystem.MainLane }, legs.Select(l => l.Lane));
        Assert.Equal(new[] { r.MonthsCommonLane - 1, r.MonthsCommonLane + r.MonthsMainLane - 1 }, legs.Select(l => l.Month));
        Assert.Equal("winter", legs[^1].Season); Assert.Equal($"the winter of year {w.YearOfRecord}", legs[^1].When);   // the tenth month: spring is the first three
        Assert.Equal("House Corwin", legs[0].Holder); Assert.False(legs[0].Danger.Any);

        var order = new MoveFleetCommand("self", f.Id, "prime", r);
        Assert.Null(order.Refusal(ctx)); order.Execute(ctx);
        Assert.Equal(new[] { "mid1", "prime" }, f.Route); Assert.Equal(1, f.Eta); Assert.Equal(2, f.JumpsNext);
        Assert.Equal(1 + 2, FleetSystem.FuelWeight(w, f));   // fuel by the jump: one for the hull and one a jump of the year
        int bill = fs.FuelBill(w, "vega"), tanks = w.House("vega")!.Treasury.Helium3;

        w.Turn++; fs.Tick(w);
        Assert.Equal("prime", f.SystemId); Assert.False(f.Moving); Assert.Equal(2, f.Jumps);
        Assert.Contains(w.History, h => h.Text.Contains("arrives at Prime in the winter"));
        Assert.Equal(100 - 2 * r.ReadinessDecayMoving, f.Readiness);   // worn by the jump: two jumps, twice the fall
        Assert.Equal(tanks - bill, w.House("vega")!.Treasury.Helium3);   // the year's bill is the one the forecast gave
    }

    [Fact]
    public void J01_A_lane_into_an_enemys_world_is_a_common_one_into_an_enemy_fleet_takes_a_year_and_a_worn_fleet_goes_half_as_slow_again()
    {
        var w = Rings(); var fs = Fleets(); var r = Content.Fleets; w.Turn = 3; fs.DeclareWar(w, "vega", "corwin"); w.Turn = 4;
        var f = At(w, "first", "vega", "tessaly", 4);
        var held = FleetSystem.Plan(w, r, f, "prime");
        Assert.Equal(FleetSystem.CommonLane, held[0].Lane); Assert.True(held[0].Danger.Hostile); Assert.Equal("held by an enemy", held[0].Danger.Says);
        Assert.Equal(FleetSystem.MainLane, held[1].Lane);   // and on from it into the core, a main lane
        Assert.Equal(FleetSystem.CommonLane, FleetSystem.Plan(w, r, f, "empty")[0].Lane);
        At(w, "theirs", "corwin", "empty", 2);   // an enemy fleet lies there: contested, one a year
        var legs = FleetSystem.Plan(w, r, f, "empty");
        Assert.Equal(FleetSystem.HardLane, legs[0].Lane); Assert.Equal("an enemy fleet lies there", legs[0].Danger.Says);
        Assert.Equal(r.MonthsHardLane - 1, legs[0].Month);
        // worn under fifty, each jump takes half as long again
        f.Readiness = 40;
        var slow = FleetSystem.Plan(w, r, f, "empty");
        Assert.Equal(r.MonthsHardLane * r.SlowPct / 100 - 1, slow[0].Month);
        Assert.True(slow[^1].Month > legs[^1].Month);
    }

    [Fact]
    public void J02_The_staff_estimate_lists_every_system_its_holder_and_the_season_and_the_wear_is_by_the_jump()
    {
        var w = Rings(); var r = Content.Fleets; var f = At(w, "first", "vega", "tessaly", 4);
        var legs = FleetSystem.Plan(w, r, f, "prime");
        Assert.Equal(2, StaffEstimate.Jumps(w, f, "prime", Array.Empty<string>(), r));
        Assert.Equal(2 * r.ReadinessDecayMoving, FleetSystem.WearOf(w, r, f, legs));
        f.Tender = true;   // a supply ship halves the wear
        Assert.Equal(r.ReadinessDecayMoving, FleetSystem.WearOf(w, r, f, legs));
        // under way, the card says where it is bound and the season it comes there
        f.Tender = false; Assert.True(FleetSystem.SetCourse(w, f, "prime", r));
        Assert.Equal($"the winter of year {w.YearOfRecord}", FleetSystem.ThereIn(w, f, r));
        Assert.Contains($"under way and arriving at Prime in the winter of year {w.YearOfRecord}", Fleets().Stands(w, f));
        Assert.Equal(2, FleetSystem.JumpsLeft(f));
    }

    // ---------------- J-03: hold and intercept ----------------

    [Fact]
    public void J03_A_fleet_that_holds_a_system_stops_an_enemy_passing_through_and_they_fight_there()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng()); var r = Content.Fleets;
        w.Turn = 3; fs.DeclareWar(w, "vega", "aurelian"); w.Turn = 4;
        var guard = At(w, "guard", "vega", "mid1", 4);
        var raid = At(w, "raid", "aurelian", "prime", 3);
        Assert.False(FleetSystem.Holds(w, guard));   // over another's world, with no order, it holds nothing
        var hold = new HoldFleetCommand("self", guard.Id);
        Assert.Null(hold.Refusal(ctx)); hold.Execute(ctx);
        Assert.True(FleetSystem.Holds(w, guard)); Assert.Equal("it holds here already", hold.Refusal(ctx));
        Assert.Contains("holding the system", fs.Stands(w, guard));
        Assert.True(FleetSystem.SetCourse(w, raid, "empty", r));

        w.Turn++; fs.Tick(w);
        Assert.Equal("mid1", raid.SystemId); Assert.False(raid.Moving);   // stopped short of where it was bound
        Assert.Contains(w.History, h => h.Text.Contains("is stopped at Midway in the") && h.Text.Contains("by The guard of House Vega"));
        Assert.Equal(1, w.Counter(FleetSystem.InterceptedCounter));
        Assert.Contains(w.News, n => n.Text.Contains("is stopped at Midway"));
        // an order to sail strikes the hold out
        new MoveFleetCommand("self", guard.Id, "tessaly", r).Execute(ctx);
        Assert.Equal("", guard.Orders);
    }

    [Fact]
    public void J03_An_interception_sails_to_the_first_system_on_the_enemys_way_it_reaches_first_and_holds_there()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng()); var r = Content.Fleets;
        w.Turn = 3; fs.DeclareWar(w, "vega", "aurelian"); w.Turn = 4;
        var mine = At(w, "mine", "vega", "empty", 4);
        var raid = At(w, "raid", "aurelian", "prime", 3);
        Assert.True(FleetSystem.SetCourse(w, raid, "empty", r));
        var order = new InterceptFleetCommand("self", mine.Id, raid.Id, r);
        Assert.Equal("no word of where that fleet is", order.Refusal(ctx));   // the player's house must know where it is
        w.Intel[raid.Id] = new FleetIntel { FleetId = raid.Id, SystemId = raid.SystemId, Strength = raid.Strength, Confidence = 80, TurnObserved = w.Turn };
        var meet = order.Meeting(w)!;
        Assert.Equal("tessaly", meet.SystemId); Assert.True(meet.Ours.Month <= meet.Theirs.Month);
        Assert.Null(order.Refusal(ctx)); order.Execute(ctx);
        Assert.Equal("tessaly", mine.DestinationId); Assert.Equal("intercept:raid", mine.Orders);
        Assert.Contains(w.History, h => h.Text.Contains("sails to meet The raid of House Aurelian at Tessaly"));

        w.Turn++; fs.Tick(w);
        Assert.Equal("tessaly", mine.SystemId); Assert.Equal("hold", mine.Orders);   // come there, it holds
        w.Turn++; fs.Tick(w);   // the next year the raid comes into Tessaly on its way to Empty, and is stopped there
        Assert.Equal("tessaly", raid.SystemId); Assert.False(raid.Moving); Assert.Equal(1, w.Counter(FleetSystem.InterceptedCounter));
        Assert.Contains(w.History, h => h.Text.Contains("The raid of House Aurelian, bound for Empty, is stopped at Tessaly"));
        // one not at war, or not under way, cannot be intercepted
        var idle = At(w, "idle", "aurelian", "prime", 2); w.Intel[idle.Id] = new FleetIntel { FleetId = idle.Id, SystemId = "prime", Strength = 2, Confidence = 80, TurnObserved = w.Turn };
        var mine2 = At(w, "mine2", "vega", "tessaly", 2);
        Assert.Contains("is not under way", new InterceptFleetCommand("self", mine2.Id, idle.Id, r).Refusal(ctx));
    }

    // ---------------- J-05: the shipyard ----------------

    [Fact]
    public void J05_Hulls_go_on_the_slips_take_their_time_are_paid_by_the_year_and_none_is_laid_down_under_the_enemys_guns()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng()); var r = Content.Fleets; var house = w.House("vega")!;
        house.Title = "duke"; house.Treasury.Exotics = 10; house.Treasury.RareEarths = 20; house.Treasury.Isotopes = 20;
        var frigate = Content.ShipClasses.ById("frigate")!; var battleship = Content.ShipClasses.ById("battleship")!;
        Assert.Equal(6, frigate.BuildMonths); Assert.Equal(24, battleship.BuildMonths);

        // a frigate: half a year, paid now, built as the year turns and launched in the summer
        int mats = house.Treasury.Materials;
        var lay = new RaiseFleetCommand("self", "barony", r, Content.ShipClasses, "frigate", Content.Titles, 2);
        Assert.Null(lay.Refusal(ctx)); lay.Execute(ctx);
        var o = Assert.Single(w.YardOrders); Assert.Equal(2, o.Count); Assert.Equal(1, o.Instalments);
        Assert.Equal(mats - 2 * frigate.Cost.Materials, house.Treasury.Materials);
        Assert.Empty(w.Fleets.Values.Where(f => f.OwnerId == "vega"));   // nothing joins at once
        Assert.Contains(w.History, h => h.Text.Contains("House Vega lays down 2 frigates at Barony: ready in the summer of year"));

        // a battleship: two years, paid in two yearly shares
        mats = house.Treasury.Materials;
        var big = new RaiseFleetCommand("self", "barony", r, Content.ShipClasses, "battleship", Content.Titles);
        Assert.Contains("two years to build", RaiseFleetCommand.BuildSays(w, battleship)); Assert.Contains("paid in 2 yearly shares", RaiseFleetCommand.BuildSays(w, battleship));
        Assert.Equal(battleship.Cost.Materials / 2, RaiseFleetCommand.DueNow(battleship, 1).Materials);
        Assert.Null(big.Refusal(ctx)); big.Execute(ctx);
        Assert.Equal(mats - battleship.Cost.Materials / 2, house.Treasury.Materials);
        var view = Shipyard.Of(w, Content, ctx);
        Assert.Equal(2, view.Slips.Count); Assert.Contains(view.Slips, s => s.Instalments == 2 && s.Paid == 1);

        w.Turn++; fs.Yards(w);
        var sq = Assert.Single(w.Fleets.Values.Where(f => f.OwnerId == "vega"));
        Assert.Equal(2, sq.Ships["frigate"]); Assert.Equal("tessaly", sq.SystemId);
        Assert.Contains(w.History, h => h.Text.Contains("built in the summer"));
        var bo = Assert.Single(w.YardOrders); Assert.Equal(2, bo.Paid); Assert.Equal(12, bo.Done);   // the second share paid as the next year is worked
        w.Turn++; fs.Yards(w);
        Assert.Empty(w.YardOrders); Assert.Equal(1, sq.Ships["battleship"]);

        // an enemy's fleet at rest in the yard's system: nothing is laid down there, and what is on the slips stops
        w.Turn = 8; fs.DeclareWar(w, "corwin", "vega"); At(w, "foe", "corwin", "tessaly", 3);
        Assert.Equal("The yard at Tessaly is under House Corwin's guns", lay.Refusal(ctx));
    }

    [Fact]
    public void J05_A_yard_that_is_lost_loses_its_slips_and_an_unpaid_share_stops_the_work()
    {
        var w = Rings(); var fs = Fleets(); var ctx = new CommandContext(w, TestContent.Rng()); var r = Content.Fleets; var house = w.House("vega")!;
        house.Title = "duke"; house.Treasury.Exotics = 10; house.Treasury.RareEarths = 20; house.Treasury.Isotopes = 20;
        new RaiseFleetCommand("self", "barony", r, Content.ShipClasses, "battleship", Content.Titles).Execute(ctx);
        house.Treasury.Materials = 0; w.Turn++; fs.Yards(w);   // the first year is worked, and the second share is not found
        Assert.Contains(w.News, n => n.Text.Contains("The yard at Tessaly waits for the next share of the battleship on its slips"));
        w.Turn++; fs.Yards(w);   // so the second year waits
        var o = Assert.Single(w.YardOrders); Assert.Equal(12, o.Done); Assert.True(o.Stopped.Length > 0);
        w.Holding("barony")!.OwnerId = "corwin"; w.Turn++; fs.Yards(w);
        Assert.Empty(w.YardOrders);
        Assert.Contains(w.History, h => h.Text.Contains("The battleship on the slips at Tessaly is lost with the yard"));
    }

    // ---------------- J-06: a claim of the house feeds its own system ----------------

    [Fact]
    public void J06_A_claim_or_station_of_the_house_feeds_a_fleet_in_its_own_system_and_the_card_says_so()
    {
        var w = Rings(); var fs = Fleets();
        var f = At(w, "first", "vega", "empty", 2);
        Assert.False(fs.InSupply(w, "vega", "empty") && w.Galaxy!.Hops("tessaly", "empty") > Content.Fleets.SupplyRange);
        w.Holdings["claim"] = new Holding { Id = "claim", OwnerId = "vega", Name = "Empty Claim", Kind = Holding.Claim, Specialization = "agri", SystemId = "empty", Population = 0 };
        Assert.True(fs.InSupply(w, "vega", "empty"));
        var says = fs.Stands(w, f);
        Assert.Contains("In supply (100): it lies at Empty Claim", says);
        Assert.DoesNotContain("Out of supply", says);
        // a claim without a depot feeds no system beyond its own
        w.Holding("barony")!.OwnerId = "corwin"; w.Holding("barony")!.SystemId = "prime";
        Assert.False(fs.InSupply(w, "vega", "tessaly"));
    }

    // ---------------- J-07: readiness lost to a battle is named ----------------

    [Fact]
    public void J07_Readiness_lost_in_a_battle_is_booked_to_the_battle_by_name()
    {
        Assert.Equal("the battle of Ember Shoal", ReadinessBook.Words(ReadinessBook.BattleAt("Ember Shoal")));
        Assert.Equal("the storm of Ember Shoal", ReadinessBook.Words(ReadinessBook.StormOf("Ember Shoal")));
        Assert.Equal("a battle beyond the Reach against the Vashti", ReadinessBook.Words(ReadinessBook.AbroadAgainst("the Vashti")));
        var w = Rings(); var fs = Fleets(); var rng = TestContent.Rng(); w.Turn = 3; fs.DeclareWar(w, "vega", "corwin"); w.Turn = 4;
        var mine = At(w, "mine", "vega", "mid1", 6); var theirs = At(w, "theirs", "corwin", "mid1", 3);
        ReadinessBook.Settle(w);
        fs.ResolveBattles(w, rng);
        Assert.Contains(mine.ReadinessLog, m => m.Cause == ReadinessBook.BattleAt("Midway") && m.Delta < 0);
        Assert.DoesNotContain(mine.ReadinessLog, m => m.Cause == ReadinessBook.Other);
    }

    // ---------------- J-09: the Old Lion commands his own fleet; a dead admiral's fleet ----------------

    [Fact]
    public void J09_The_Old_Lion_starts_in_command_of_his_fleet_with_his_son_as_captain_and_leave_to_stand_in_absence()
    {
        var (w, _, house, me, _) = OldLion();
        var lion = w.Fleets["fleet_castellan"];
        Assert.Equal(me.Id, lion.AdmiralId); Assert.Equal("corvin_castellan", lion.CaptainId);
        Assert.True(TriumphSystem.HasLeave(w, house.Id));
        Assert.DoesNotContain(WorldBuilder.LeaveToStandFlag, me.Flags);
    }

    [Fact]
    public void J09_When_an_admiral_dies_the_captain_commands_and_with_no_captain_the_house_is_told_at_once()
    {
        var w = Rings(); var f = At(w, "first", "vega", "tessaly", 4); var g = At(w, "second", "vega", "tessaly", 2);
        var adm = new Character { Id = "adm", Name = "Ada Venn", HouseId = "vega", Age = 60, Alive = true, Sex = "female", CareerTrack = "military", CareerRank = 4 };
        var adm2 = new Character { Id = "adm2", Name = "Bram Venn", HouseId = "vega", Age = 60, Alive = true, Sex = "male", CareerTrack = "military", CareerRank = 4 };
        var cap = new Character { Id = "cap", Name = "Cato Venn", HouseId = "vega", Age = 30, Alive = true, Sex = "male", CareerTrack = "military", CareerRank = 2 };
        foreach (var c in new[] { adm, adm2, cap }) { w.Characters[c.Id] = c; w.House("vega")!.Members.Add(c.Id); }
        f.AdmiralId = "adm"; f.CaptainId = "cap"; g.AdmiralId = "adm2";
        adm.Alive = false; adm2.Alive = false;
        FleetSystem.RefreshAdmiralFlags(w);
        Assert.Equal("", f.AdmiralId); Assert.Same(cap, FleetSystem.Commander(w, f));
        Assert.Contains("its captain, Cato Venn, commands", Fleets().Stands(w, f));
        Assert.DoesNotContain(w.News, n => n.Text.Contains("The first has lost its admiral"));
        Assert.Contains(w.News, n => n.Text.Contains("The second has lost its admiral, Bram Venn, and has no captain to take the command"));
    }

    // ---------------- J-10, J-11, J-13, J-14, J-15: free companies ----------------

    [Fact]
    public void J10_A_hired_companys_captain_is_on_the_fleet_card_and_commands_it_in_battle()
    {
        var (w, tc, house, me, ctx) = OldLion();
        var d = Content.Companies.Def("salt_widows")!;
        tc.Fleets.DeclareWar(w, house.Id, "oriel");
        new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        var says = tc.Fleets.Stands(w, f);
        Assert.Contains("Bryn Ashe", says); Assert.Contains("commands it, as the company's captain", says);
        Assert.DoesNotContain("no admiral and no captain", says);
        Assert.Equal(FreeCompanySystem.CaptainFactor(d), FleetSystem.AdmiralFactor(w, f));
        Assert.Contains("who commands it in battle", FreeCompanySystem.Doing(w, Content.Companies, f));
    }

    [Fact]
    public void J11_A_company_hired_against_one_house_leaves_at_that_peace_though_another_war_goes_on()
    {
        var (w, tc, house, me, ctx) = OldLion();
        var d = Content.Companies.Def("iron_lanterns")!; var c = w.FreeCompanies[d.Id];
        tc.Fleets.DeclareWar(w, house.Id, "oriel");
        new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        Assert.Equal(new[] { "oriel" }, c.Against);
        Assert.Contains("for the war with House Oriel: it leaves at that peace", FreeCompanySystem.Doing(w, Content.Companies, w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)]));
        tc.Fleets.DeclareWar(w, house.Id, "marrow");
        tc.Fleets.MakePeace(w, house.Id, "oriel", terms: false);
        Assert.Equal("", c.HiredBy); Assert.False(w.Fleets.ContainsKey(FreeCompanySystem.FleetIdOf(d.Id)));
        Assert.Contains(w.News, n => n.Text.Contains("The Iron Lanterns have left your service: the war it was hired for is over. Their pay stops"));
    }

    [Fact]
    public void J13_At_peace_a_company_is_hired_for_a_term_to_guard_a_system_at_half_as_much_again_and_leaves_when_it_ends()
    {
        var (w, tc, house, me, ctx) = OldLion();
        var d = Content.Companies.Def("iron_lanterns")!; var c = w.FreeCompanies[d.Id]; house.Treasury.Credits = 200;
        Assert.Contains("at peace a company is hired for a term", new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Refusal(ctx));
        Assert.Equal((FreeCompanySystem.Price(w, d, c) * 150 + 99) / 100, FreeCompanySystem.GuardPrice(w, d, c));
        var guard = new HireFreeCompanyToGuardCommand(me.Id, d.Id, 2, "greywater", Content.Companies, Content.Fleets);
        Assert.Contains("a term of 1 to 5 years", new HireFreeCompanyToGuardCommand(me.Id, d.Id, 9, "greywater", Content.Companies).Refusal(ctx));
        Assert.Null(guard.Refusal(ctx));
        int credits = house.Treasury.Credits; guard.Execute(ctx);
        Assert.Equal(credits - FreeCompanySystem.GuardPrice(w, d, c), house.Treasury.Credits);
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        Assert.Equal("greywater", f.DestinationId); Assert.Equal(w.Turn + 2, c.Term); Assert.Equal("greywater", c.Guards);
        Assert.Contains("to guard The Lion's March", FreeCompanySystem.Doing(w, Content.Companies, f).Replace("Greywater", "The Lion's March"));
        // at war it is hired for the war instead
        tc.Fleets.DeclareWar(w, house.Id, "oriel");
        Assert.Equal("your house is at war: hire it for the war", new HireFreeCompanyToGuardCommand(me.Id, "grey_wake", 2, "greywater", Content.Companies).Refusal(ctx));
        tc.Fleets.MakePeace(w, house.Id, "oriel", terms: false);
        Assert.Equal(house.Id, c.HiredBy);   // a guard is not released by a peace: it serves its term
        w.Turn += 1; FreeCompanySystem.Tick(w, Content.Companies); Assert.Equal(house.Id, c.HiredBy);
        w.Turn += 1; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal("", c.HiredBy);
        Assert.Contains(w.News, n => n.Text.Contains("its term of guard at Greywater is over"));
    }

    [Fact]
    public void J14_The_company_list_can_say_how_far_each_company_is_from_a_system()
    {
        var (w, _, house, _, _) = OldLion();
        string seat = w.Holding("castellan_seat")!.SystemId;
        foreach (var d in Content.Companies.Defs)
        {
            var legs = FreeCompanySystem.Reach(w, Content.Fleets, d, w.FreeCompanies[d.Id], seat);
            if (d.Harbour == seat) { Assert.Empty(legs); continue; }
            Assert.NotEmpty(legs); Assert.Equal(seat, legs[^1].SystemId);
            Assert.Equal(w.Galaxy!.Path(d.Harbour, seat).Count - 1, legs.Count);
        }
    }

    [Fact]
    public void J15_A_company_that_fuels_itself_sails_when_the_houses_tanks_are_dry()
    {
        var (w, tc, house, me, ctx) = OldLion();
        var d = Content.Companies.Def("salt_widows")!;
        tc.Fleets.DeclareWar(w, house.Id, "oriel");
        new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        house.Treasury.Helium3 = 0; w.WorldCounters[FleetSystem.FuelShortKey(house.Id)] = 1;
        Assert.True(FleetSystem.Unfuelled(w, house.Id));
        var company = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        string to = w.Galaxy!.Neighbors(company.SystemId).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Null(new MoveFleetCommand(me.Id, company.Id, to, Content.Fleets).Refusal(ctx));
        var lion = w.Fleets["fleet_castellan"]; string near = w.Galaxy.Neighbors(lion.SystemId).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Contains("the tanks are dry", new MoveFleetCommand(me.Id, lion.Id, near, Content.Fleets).Refusal(ctx));
    }

    // ---------------- J-12: a refit away from home ----------------

    [Fact]
    public void J12_A_fleet_with_a_supply_ship_refits_in_the_field_to_eighty_and_a_company_refits_in_port()
    {
        var w = Rings(); var ctx = new CommandContext(w, TestContent.Rng()); var house = w.House("vega")!;
        var f = At(w, "first", "vega", "tessaly", 4, readiness: 50);
        var fit = new FitTenderCommand("self", f.Id);
        Assert.Null(fit.Refusal(ctx)); int mats = house.Treasury.Materials; fit.Execute(ctx);
        Assert.True(f.Tender); Assert.Equal(mats - FitTenderCommand.Price.Materials, house.Treasury.Materials);
        Assert.Equal("it has a supply ship already", fit.Refusal(ctx));
        // away from any holding of the house it may refit, to eighty, at three materials a hull
        f.SystemId = "empty";
        var refit = new RefitFleetCommand("self", f.Id);
        Assert.Equal((RefitFleetCommand.FieldReadiness, RefitFleetCommand.FieldMaterialsPerHull * 4), RefitFleetCommand.Terms(w, f));
        Assert.Null(refit.Refusal(ctx)); mats = house.Treasury.Materials; refit.Execute(ctx);
        Assert.Equal(RefitFleetCommand.FieldReadiness, f.Readiness); Assert.Equal(mats - 12, house.Treasury.Materials);
        Assert.NotNull(refit.Refusal(ctx));   // at eighty, the field can do no more
        // without a supply ship, no refit away from home
        var g = At(w, "second", "vega", "empty", 2, readiness: 40);
        Assert.NotNull(new RefitFleetCommand("self", g.Id).Refusal(ctx));
        Assert.Contains("only at a world, claim or station of your own", new FitTenderCommand("self", g.Id).Refusal(ctx));
        // a hired company in port refits too, at the house's cost
        g.SystemId = "tessaly"; g.Company = "iron_lanterns";
        Assert.Null(new RefitFleetCommand("self", g.Id).Refusal(ctx));
        // under way and out of supply, a supply ship halves the fall
        var fs = Fleets(); var a = At(w, "plain", "vega", "prime", 2, readiness: 30); var b = At(w, "tended", "vega", "prime", 2, readiness: 30); b.Tender = true;   // two lanes from the barony: out of supply
        a.Supply = 30; b.Supply = 30; w.Turn++; fs.Tick(w);
        Assert.Equal(a.Readiness + 3, b.Readiness); Assert.True(b.Supply > a.Supply);
    }

    // ---------------- J-16: the venture's name, and the ventures asked for ----------------

    [Fact]
    public void J16_The_venture_is_the_Convoy_Guard_and_those_of_the_house_ask_for_different_ventures()
    {
        Assert.Equal("Convoy Guard", Content.Businesses.Def("mercenary_company")!.Name);
        Assert.DoesNotContain(Content.Businesses.Defs, d => d.Name == "Free Company");
        var (w, tc, house, me, ctx) = OldLion(); tc.BeginTurn();
        house.Treasury.Manpower = 100; house.Treasury.Materials = 100; house.Treasury.Influence = 20;
        var founds = new HashSet<string>();
        for (int i = 0; i < 8; i++)
        {
            var c = new Character { Id = "kin_" + i, Name = "Kin " + i, HouseId = house.Id, Age = 30, Sex = "male", Ambition = "amass_a_fortune" };
            w.Characters[c.Id] = c; house.Members.Add(c.Id);
            c.Pursuit = new Pursuit { Goal = "amass_a_fortune", Request = AmbitionSystem.Stake, RequestArg = "60" };
            var d = tc.Ambitions.StakeFounds(w, c, ctx); Assert.NotNull(d); Assert.True(d!.Cost.Credits <= 60);
            Assert.Same(d, tc.Ambitions.StakeFounds(w, c, ctx));   // the same answer each time it is asked
            founds.Add(d.Id);
        }
        Assert.True(founds.Count >= 3, string.Join(", ", founds));
    }

    // ---------------- J-17: invasions on Hard and Often ----------------

    private static void Year(TurnController tc) { foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); } tc.EndTurn(); }

    private static string Stats(World w) =>
        $"invasions {w.Counter(NationSystem.InvasionsCounter)}, worlds taken {w.Counter(NationSystem.InvasionWorldsCounter)}, years held {w.Counter(NationSystem.InvasionYearsHeldCounter)}, battles {w.Counter(FleetSystem.BattlesCounter)}, "
        + $"battles with nations {w.Counter(NationSystem.MapBattlesCounter)}, levies {w.Counter("invasion_levies_moved")}, stopped {w.Counter(FleetSystem.InterceptedCounter)}, turn {w.Turn}";

    [Fact]
    public void J17_On_Hard_with_invasions_Often_great_hosts_come_with_an_aim_take_a_world_and_hold_it_and_the_Republic_stands()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        w.Difficulty = 1.5; w.BeyondAggression = "often"; w.Beyond = "harsh";
        Assert.True(NationSystem.InvasionsOn(w));
        var tc = new TurnController(w, Content);
        for (int y = 0; y < 18 && !w.IsDynastyDead; y++) Year(tc);
        string stats = Stats(w);
        Assert.True(w.Counter(NationSystem.InvasionsCounter) >= 2, stats);   // a host three to five years after the last war with beyond is over: one at a time
        Assert.True(w.Counter(NationSystem.InvasionWorldsCounter) >= 1, stats);
        Assert.True(w.Counter(NationSystem.InvasionYearsHeldCounter) >= 2, stats);   // and held, not taken for a season
        Assert.True(w.Counter("invasion_levies_moved") >= 1, stats);   // the Senate is asked to answer it
        Assert.Contains(w.History, h => h.Text.Contains("invades the Reach") && (h.Text.Contains("to take") || h.Text.Contains("for tribute") || h.Text.Contains("to make the march")));
        Assert.Equal(0, w.Counter("republics_ended"));
        Assert.False(w.IsImperium);
    }

    [Fact]
    public void J17_No_invasion_comes_on_Standard_and_one_never_comes_for_the_capital_or_a_house_s_last_world()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        Assert.False(NationSystem.InvasionsOn(w)); w.Difficulty = 1.5; Assert.False(NationSystem.InvasionsOn(w)); w.BeyondAggression = "often"; Assert.True(NationSystem.InvasionsOn(w));
        var plain = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(plain, Content);
        for (int y = 0; y < 8; y++) Year(tc);
        Assert.Equal(0, plain.Counter(NationSystem.InvasionsCounter));
        var tw = new TurnController(w, Content); Year(tw);
        foreach (var d in Content.Nations.Defs)
        {
            var n = w.Nation(d.Id); if (n == null || !n.OnMap) continue;
            var target = NationSystem.InvasionTargetFor(w, d, NationSystem.Border(w, n, d)); if (target == null) continue;
            Assert.NotEqual(w.Galaxy!.Capital, target.SystemId);
            Assert.True(w.Holdings.Values.Count(h => h.OwnerId == target.OwnerId && h.IsPlanet) > 1);
            Assert.InRange(NationSystem.InvasionHulls(w, target), NationSystem.HostLeast + 3, NationSystem.InvasionMost);
        }
    }
}
