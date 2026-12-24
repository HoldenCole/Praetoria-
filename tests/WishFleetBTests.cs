using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The players' wishes of 2026-12, section B (docs/MILITARY.md): readiness with its causes, fuel a war can bear and its
/// planner, the Move order with waypoints, and free companies to hire for one's own war.</summary>
public class WishFleetBTests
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
    private static void Fill(CommandContext ctx, Character me) { var p = ctx.PoolsOf(me.Id); p.Influence = 6; p.Treasury = 6; p.Agents = 6; }
    private static Fleet Hulls(World w, string houseId, int n, string systemId, string id = "")
    {
        if (id.Length == 0) { foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == houseId).ToList()) w.Fleets.Remove(f.Id); id = "t_" + houseId; }
        var fleet = new Fleet { Id = id, OwnerId = houseId, Name = "The " + id, SystemId = systemId, Ships = new() { ["frigate"] = n }, Strength = n, Supply = 100, Readiness = 100, Loyalty = 80 };
        w.Fleets[id] = fleet; return fleet;
    }
    private static string Seat(World w, string houseId) => w.HoldingsOf(houseId).Where(h => h.IsPlanet).Select(h => h.SystemId).OrderBy(s => s, StringComparer.Ordinal).First();
    /// <summary>A system more than two lanes from every world of the house, but in reach of the lanes.</summary>
    private static string Far(World w, string houseId)
    {
        var mine = w.HoldingsOf(houseId).Where(h => h.IsPlanet).Select(h => h.SystemId).ToList(); string seat = Seat(w, houseId);
        return w.Galaxy!.Systems.Keys.Where(s => w.Galaxy.Hops(seat, s) > 0 && mine.All(m => m != s && w.Galaxy.Hops(m, s) > 2)).OrderBy(s => w.Galaxy.Hops(seat, s)).ThenBy(s => s, StringComparer.Ordinal).First();
    }
    private static int Per => Content.Fleets.FuelHullsPerUnit;

    // ---------------- readiness and its causes ----------------

    [Fact]
    public void Readiness_keeps_its_causes_and_they_add_up_to_where_it_stands()
    {
        var (w, tc, house, _, foe, _) = Start();
        var f = Hulls(w, house.Id, 6, Seat(w, house.Id)); var theirs = Hulls(w, foe.Id, 3, Seat(w, foe.Id));
        ReadinessBook.Settle(w);
        f.DestinationId = Far(w, house.Id); f.Eta = 5; f.Voyage = 5;
        w.Turn++; tc.Fleets.Tick(w); w.Turn++; tc.Fleets.Tick(w);
        var a = ReadinessBook.Read(w, f)!;
        Assert.Equal(100, a.From);
        Assert.Contains(a.Causes, c => c.Key == ReadinessBook.UnderWay && c.Delta == -2 * Content.Fleets.ReadinessDecayMoving && c.Years == 2);
        Assert.Equal(f.Readiness, a.From + a.Causes.Sum(c => c.Delta));
        // the tanks run dry: fifteen a year, put down to them
        house.Treasury.Helium3 = 0; int before = f.Readiness;
        w.Turn++; tc.Fleets.Tick(w);
        a = ReadinessBook.Read(w, f)!;
        Assert.Contains(a.Causes, c => c.Key == ReadinessBook.Fuel && c.Delta == -FleetSystem.FuelReadinessLoss);
        Assert.Equal(f.Readiness, a.From + a.Causes.Sum(c => c.Delta));
        // a battle's cost is found when the book is settled after the battles, and put down to the battle
        int b = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - 20); ReadinessBook.Settle(w, ReadinessBook.Battle);
        Assert.Contains(ReadinessBook.Read(w, f)!.Causes, c => c.Key == ReadinessBook.Battle && c.Delta == f.Readiness - b);
        string says = ReadinessBook.Says(w, f);
        Assert.StartsWith($"Readiness {f.Readiness}. It was 100 in year ", says);
        Assert.Contains("dry tanks −15", says); Assert.Contains("under way −", says);
        Assert.DoesNotContain("—", says); Assert.DoesNotContain("(s)", says);
        Assert.Empty(theirs.ReadinessLog);   // only the player's house keeps the account
    }

    [Fact]
    public void A_whole_year_of_the_game_leaves_every_fleet_account_adding_up()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        tc.Fleets.DeclareWar(w, house.Id, foe.Id); string target = Seat(w, foe.Id);
        for (int t = 0; t < 4; t++)
        {
            foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
            Fill(ctx, me);   // the fleets sail at the enemy, so that their readiness moves
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving && !f.Office).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
                if (new MoveFleetCommand(me.Id, f.Id, target, Content.Fleets) is var mv && mv.CanExecute(ctx)) mv.Execute(ctx);
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id))
                if (ReadinessBook.Read(w, f) is { } a) Assert.Equal(f.Readiness, a.From + a.Causes.Sum(c => c.Delta));
            tc.EndTurn();
        }
        Assert.Contains(w.Fleets.Values, f => f.OwnerId == house.Id && f.ReadinessLog.Count > 0);
    }

    // ---------------- fuel ----------------

    [Fact]
    public void A_hull_at_rest_near_home_is_one_share_and_one_under_way_or_far_off_is_two()
    {
        var (w, _, house, _, _, _) = Start();
        string seat = Seat(w, house.Id), far = Far(w, house.Id);
        string near = w.Galaxy!.Neighbors(seat).Where(n => !w.HoldingsOf(house.Id).Any(h => h.SystemId == n)).OrderBy(n => n, StringComparer.Ordinal).First();
        var a = Hulls(w, house.Id, 6, near);   // at rest near home, a lane from its world: a share a hull
        Assert.Equal((6 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        var b = Hulls(w, house.Id, 9, near, "b");
        Assert.Equal((15 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        a.SystemId = seat; b.SystemId = seat;   // in port at its world, two hulls a share, rounded up (round 1, J-19)
        Assert.Equal((8 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        Assert.Equal(3, FleetSystem.Shares(w, a)); Assert.Equal(5, FleetSystem.Shares(w, b));
        a.SystemId = near; b.SystemId = near;
        b.DestinationId = far; b.Eta = 2;   // under way: two shares a hull
        Assert.Equal((6 + 18 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        b.DestinationId = ""; b.Eta = 0; b.SystemId = far;   // lying far off: two shares a hull
        Assert.Equal((6 + 18 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        a.LaidUp = true;   // laid up: nothing
        Assert.Equal((18 + Per - 1) / Per, FleetSystem.FuelBillFor(w, house.Id, Per));
        b.Company = "grey_wake";   // a free company fuels itself; and a navy of under two hulls burns nothing
        Assert.Equal(0, FleetSystem.FuelBillFor(w, house.Id, Per));
        var one = Hulls(w, house.Id, 1, far, "one"); one.DestinationId = seat; one.Eta = 3;
        Assert.Equal(0, FleetSystem.FuelBillFor(w, house.Id, Per));
    }

    [Fact]
    public void The_fuel_planner_sums_each_fleet_and_says_what_a_war_and_a_voyage_burn()
    {
        var (w, _, house, _, _, _) = Start();
        string seat = Seat(w, house.Id), far = Far(w, house.Id);
        var a = Hulls(w, house.Id, 8, seat); var b = Hulls(w, house.Id, 10, seat, "b"); b.DestinationId = far; b.Eta = 2;
        house.Treasury.Helium3 = 9;
        var plan = FuelPlan.For(w, Content.Fleets, house.Id, -2);
        Assert.Equal(4 + 20, plan.Shares); Assert.Equal(FleetSystem.FuelBillFor(w, house.Id, Per), plan.BillNow);   // in port two hulls are a share (round 1, J-19)
        Assert.Equal(plan.Rows.Sum(r => r.Shares), plan.Shares);
        Assert.Equal(FuelPlan.BillOf(4 + 5, 18, Per), plan.BillAtRest); Assert.Equal(FuelPlan.BillOf(36, 18, Per), plan.BillAtWar);
        Assert.Equal(plan.BillNow - 2, plan.BroughtUp);   // what comes up: the year's net plus what is burned
        Assert.Contains($"{plan.Shares} shares, {Per} to the unit, rounded up: {plan.BillNow} unit", plan.BillSays);
        Assert.Contains($"{plan.SharesAtWar} shares", plan.WarSays);
        // a voyage of three years for the fleet at rest: its hulls count two shares under way
        var v = FuelPlan.VoyageOf(w, Content.Fleets, a, far, 3);
        Assert.Equal(FuelPlan.BillOf(24 - 4 + 16, 18, Per), v.BillUnderWay);
        Assert.Equal(3 * (v.BillUnderWay - v.BillNow), v.Extra);
        Assert.Contains("16 shares, not 4", v.Says);
        foreach (var s in new[] { plan.BillSays, plan.WarSays, v.Says }) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); }
    }

    [Fact]
    public void The_staff_estimate_says_the_readiness_on_arrival_with_its_causes_and_the_fuel_of_the_voyage()
    {
        var (w, _, house, me, foe, _) = Start();
        string seat = Seat(w, house.Id), far = Far(w, house.Id);
        var a = Hulls(w, house.Id, 8, seat);
        ReadinessBook.Begin(w, a, ReadinessBook.Raised, 100);
        int was = a.Readiness; a.Readiness -= 15; ReadinessBook.Note(w, a, ReadinessBook.Fuel, was);
        // round 1, J-01: a fleet makes several jumps a year, so the estimate is by the jump (a jump a lane) and the years are the route's
        var legs = StaffEstimate.Legs(w, a, far, null, Content.Fleets);
        Assert.Equal(w.Galaxy!.Hops(seat, far, MoveFleetCommand.Barred(w, house.Id)), legs.Count);
        int years = StaffEstimate.Years(w, a, far, null, Content.Fleets); Assert.Equal(FleetSystem.YearsOf(legs), years); Assert.True(years <= legs.Count);
        int fall = StaffEstimate.FallAJump(Content.Fleets, w, a);
        var (arrive, says) = StaffEstimate.Readiness(w, Content.Fleets, a, legs);
        int wear = FleetSystem.WearOf(w, Content.Fleets, a, legs); Assert.True(wear >= fall * legs.Count);
        Assert.Equal(Math.Max(0, 85 - wear), arrive);
        Assert.Contains("Readiness 85 now (from 100 ", says); Assert.Contains(": dry tanks −15", says);   // round 3: the short form starts where the account does, and sums
        Assert.Contains($"falls {fall} a jump", says); Assert.Contains($"{arrive} when it comes there", says);
        string move = StaffEstimate.Move(w, Content.Fleets, a, far);
        Assert.StartsWith(says, move); Assert.Contains(FuelPlan.VoyageOf(w, Content.Fleets, a, far, years, FleetSystem.JumpsByYear(legs)).Says, move);
        // with a stop on the way the jumps are the legs' sum
        string stop = w.Galaxy.Path(seat, far)[1];
        Assert.Equal(w.Galaxy.Hops(seat, stop, MoveFleetCommand.Barred(w, house.Id)) + w.Galaxy.Hops(stop, far), StaffEstimate.Jumps(w, a, stop, new[] { far }, Content.Fleets));
        // before a war: each fleet's readiness with its causes, and what a year of war burns
        string war = StaffEstimate.War(w, Content.Fleets, house.Id, 0);
        Assert.Contains($"{a.Name}, readiness 85 (from 100 ", war); Assert.Contains(": dry tanks −15", war); Assert.Contains(FuelPlan.For(w, Content.Fleets, house.Id, 0).WarSays, war);
        foreach (var s in new[] { says, move, war }) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); }
    }

    [Fact]
    public void Fuel_is_cheap_enough_for_a_war_a_hull_at_sea_burns_a_sixth_of_a_unit()
    {
        // the measure (docs/MILITARY.md, "Fuel"): at three hulls a unit, whatever their state, a house at war spent 63% of its income on
        // fuel against 14% on keep. Now a hull at sea is two shares of twelve, at rest one, and helium-3 is valued at four, not six.
        Assert.Equal(12, Per);
        Assert.Equal(4.0, Content.Market.Good(Resource.Helium3)!.Base);
        var (w, _, house, _, _, _) = Start(); string far = Far(w, house.Id);
        var f = Hulls(w, house.Id, 12, far); f.DestinationId = Seat(w, house.Id); f.Eta = 2;
        int bill = FleetSystem.FuelBillFor(w, house.Id, Per), keep = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction).Upkeep(f).Credits;
        Assert.Equal(2, bill);
        Assert.True(bill * Content.Market.Good(Resource.Helium3)!.Base <= keep, $"a year of war burns {bill} units, worth {bill * 4} at the base price, against a keep of {keep}");
    }

    [Fact]
    public void The_fuel_alert_comes_sooner_when_the_fleets_sail()
    {
        var (w, tc, house, _, _, _) = Start();
        var f = Hulls(w, house.Id, 36, Seat(w, house.Id));
        int rest = FleetSystem.FuelBillFor(w, house.Id, Per);
        int net() => CourtProjection.Build(tc, Content).Ledger!.Net.Helium3;
        string? warned() => Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression).FirstOrDefault(a => a.Text.StartsWith("Fuel runs short", StringComparison.Ordinal))?.Text;
        int atRest = net(); Assert.True(atRest < 0, $"net {atRest}");
        house.Treasury.Helium3 = -atRest * (Alerts.FuelWarnYears + 1);   // three years at rest: no word
        Assert.Null(warned());
        f.DestinationId = Far(w, house.Id); f.Eta = 4;   // under way it burns twice as much: the tanks last less, and the alert comes
        Assert.True(FleetSystem.FuelBillFor(w, house.Id, Per) > rest);
        Assert.NotNull(warned());
    }

    // ---------------- the Move order and waypoints ----------------

    private static (string a, string b) Route(World w, string from)
    {
        foreach (var a in w.Galaxy!.Neighbors(from).OrderBy(s => s, StringComparer.Ordinal))
            foreach (var b in w.Galaxy.Neighbors(a).OrderBy(s => s, StringComparer.Ordinal))
                if (b != from && w.Galaxy.Hops(from, b) == 2) return (a, b);
        throw new InvalidOperationException("no route of two legs");
    }

    [Fact]
    public void A_fleet_sails_on_from_each_stop_of_its_route()
    {
        var (w, tc, house, me, _, ctx) = Start(); Fill(ctx, me);
        string seat = Seat(w, house.Id); var (a, b) = Route(w, seat);
        var f = Hulls(w, house.Id, 4, seat);
        var order = new MoveFleetCommand(me.Id, f.Id, a, Content.Fleets, new[] { b });
        Assert.Null(order.Refusal(ctx)); order.Execute(ctx);
        Assert.Equal(new[] { a, b }, f.Waypoints); Assert.Equal(a, f.DestinationId);
        Assert.Contains("then " + w.Galaxy!.System(b)!.Name, order.Said(w));
        // at the pace (round 1, J-01: several jumps a year) it comes to the first stop and sails on in the same year, and comes to the second
        // in the month the staff reckoned: within the year if both jumps fit in it, else the next
        var legs = FleetSystem.Plan(w, Content.Fleets, f, a, new[] { b }); Assert.Equal(new[] { a, b }, legs.Select(l => l.SystemId));
        w.Turn++; tc.Fleets.Tick(w);
        Assert.Contains(w.History, h => h.Text.Contains("sailed on for " + w.Galaxy.System(b)!.Name));
        if (legs[^1].Month >= 12) { Assert.Equal(b, f.DestinationId); Assert.Empty(f.Waypoints); w.Turn++; tc.Fleets.Tick(w); }
        Assert.Equal(b, f.SystemId); Assert.False(f.Moving); Assert.Empty(f.Waypoints);
    }

    [Fact]
    public void A_route_is_struck_out_by_a_recall_or_an_enemy_at_the_stop()
    {
        var (w, tc, house, me, foe, ctx) = Start(); Fill(ctx, me);
        string seat = Seat(w, house.Id); var (a, b) = Route(w, seat);
        var f = Hulls(w, house.Id, 4, seat);
        new MoveFleetCommand(me.Id, f.Id, a, Content.Fleets, new[] { b }).Execute(ctx);
        new RecallFleetCommand(me.Id, f.Id).Execute(ctx);
        Assert.Empty(f.Waypoints);
        // an enemy's fleet lies at the first stop: the fleet holds there to fight
        tc.Fleets.DeclareWar(w, house.Id, foe.Id); Hulls(w, foe.Id, 3, a);
        new MoveFleetCommand(me.Id, f.Id, a, Content.Fleets, new[] { b }).Execute(ctx);
        w.Turn++; tc.Fleets.Tick(w);
        Assert.Equal(a, f.SystemId); Assert.False(f.Moving); Assert.Empty(f.Waypoints);
        Assert.Contains(w.History, h => h.Text.Contains("finds the enemy there and holds to fight"));
        // a route that goes nowhere from a stop is refused before the order is given
        var bad = new MoveFleetCommand(me.Id, f.Id, b, Content.Fleets, new[] { b });
        Assert.Contains("no lane runs on to", bad.Refusal(ctx));
    }

    // ---------------- free companies ----------------

    [Fact]
    public void The_free_companies_of_the_content_wait_at_their_harbours()
    {
        var (w, _, _, _, _, _) = Start();
        Assert.True(Content.Companies.Defs.Count >= 4);
        Assert.Empty(Content.Companies.Problems(Content.ShipClasses.Defs.Select(c => c.Id), s => w.Galaxy!.System(s) != null));
        foreach (var d in Content.Companies.Defs)
        {
            var c = w.FreeCompanies[d.Id];
            Assert.Equal("", c.HiredBy); Assert.Equal(d.Hulls, FreeCompanySystem.Hulls(w, c)); Assert.Equal(d.Price, FreeCompanySystem.Price(w, d, c));
            Assert.True(w.Galaxy!.ReachRegions.Any(r => r.Id == w.Galaxy.System(d.Harbour)!.RegionId), $"{d.Id}'s harbour is in the Reach");
        }
        Assert.Contains(Content.Companies.Defs, d => d.Temper == "steady"); Assert.Contains(Content.Companies.Defs, d => d.Temper == "greedy"); Assert.Contains(Content.Companies.Defs, d => d.Temper == "fickle");
    }

    [Fact]
    public void A_company_is_hired_for_a_war_paid_each_year_and_leaves_at_the_peace()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        var d = Content.Companies.Def("iron_lanterns")!; var c = w.FreeCompanies[d.Id];
        var hire = new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies);
        Assert.Contains("at war with no one", hire.Refusal(ctx));
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        int credits = house.Treasury.Credits;
        Assert.Null(hire.Refusal(ctx)); hire.Execute(ctx);
        Assert.Equal(credits - d.Price, house.Treasury.Credits);   // the first year, at once
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        Assert.Equal(house.Id, f.OwnerId); Assert.Equal(d.Id, f.Company); Assert.Equal(d.Hulls, f.Strength); Assert.Equal(d.Harbour, f.SystemId);
        Assert.Equal(house.Id, c.HiredBy);
        // it counts as the house's in its strength and its battles, and keeps and fuels itself
        Assert.Equal(d.Hulls, FleetSystem.StrengthAt(w, house.Id, d.Harbour));
        Assert.True(tc.Fleets.Upkeep(f).IsEmpty());
        Assert.Equal(FreeCompanySystem.CaptainFactor(d), FleetSystem.AdmiralFactor(w, f));
        Assert.Equal(FreeCompanySystem.KeepsItsOwn, new RenameFleetCommand(me.Id, f.Id, "Mine Now").Refusal(ctx));
        // the next year it is paid again, as the year's known outgoings said it would be. Round 2, I-03: the hire pays the turn of this
        // year, so the year it was hired in the outgoings do not name it, and the turn after next is the first that pays
        Assert.DoesNotContain(HouseAccounts.Keeps(w, house), l => l.what == "the pay of " + d.Name);
        w.Turn++; credits = house.Treasury.Credits; FreeCompanySystem.Tick(w, Content.Companies); Assert.Equal(credits, house.Treasury.Credits);
        Assert.Contains(HouseAccounts.Keeps(w, house), l => l.what == "the pay of " + d.Name && l.cost.Credits == d.Price);
        w.Turn++; credits = house.Treasury.Credits; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal(credits - d.Price, house.Treasury.Credits); Assert.Equal(house.Id, c.HiredBy);
        // the peace: it leaves with its hulls at once, as the hire box says, and is free to be hired again (round 1, J-11: it used to stay
        // until the next turn's reckoning, and longer)
        tc.Fleets.MakePeace(w, house.Id, foe.Id, terms: false);
        Assert.Equal("", c.HiredBy); Assert.False(w.Fleets.ContainsKey(f.Id)); Assert.Equal(d.Hulls, c.Ships.Values.Sum());
        Assert.Contains(w.News, n => n.Text.Contains("have left your service: the war they were hired for is over"));
        credits = house.Treasury.Credits; w.Turn++; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal(credits, house.Treasury.Credits);   // and its pay stops
    }

    [Fact]
    public void Its_losses_are_its_own_and_raise_its_price()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies[d.Id];
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(d.Id)];
        f.Ships["frigate"] -= 2; f.Recount();   // two hulls lost in the year's battles
        w.Turn++; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal(2, c.Scars);
        int hulls = d.Hulls - 2;
        Assert.Equal((d.Price * hulls + d.Hulls - 1) / d.Hulls + 2 * FreeCompanySystem.ScarCredits, FreeCompanySystem.Price(w, d, c));
        Assert.Contains("more for the 2 hulls it has lost", FreeCompanySystem.PriceSays(w, d, c));
        // let go, it rebuilds at its harbour a hull a year
        new LetGoFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        Assert.Equal(hulls, c.Ships.Values.Sum());
        w.Turn++; FreeCompanySystem.Tick(w, Content.Companies); w.Turn++; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal(d.Hulls, c.Ships.Values.Sum());
        Assert.True(FreeCompanySystem.Price(w, d, c) > d.Price);   // whole again, and dearer for the scars
    }

    [Fact]
    public void Unpaid_it_leaves_and_will_not_serve_that_house_again()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        var d = Content.Companies.Def("salt_widows")!; var c = w.FreeCompanies[d.Id];
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Execute(ctx);
        house.Treasury.Credits = d.Price - 1;
        w.Turn++; FreeCompanySystem.Tick(w, Content.Companies); Assert.Equal(house.Id, c.HiredBy);   // round 2, I-03: the hire paid this turn
        w.Turn++; FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal("", c.HiredBy); Assert.Equal(house.Id, c.Spurned); Assert.Equal(d.Price - 1, house.Treasury.Credits);
        house.Treasury.Credits = 500;
        Assert.Contains("will not serve your house again", new HireFreeCompanyCommand(me.Id, d.Id, Content.Companies).Refusal(ctx));
    }

    [Fact]
    public void A_greedy_or_fickle_company_changes_sides_when_outbid_and_a_steady_one_never()
    {
        var (w, tc, house, me, foe, ctx) = Start();
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        foe.Treasury.Credits = 500;
        var greedy = Content.Companies.Def("grey_wake")!; var steady = Content.Companies.Def("iron_lanterns")!;
        FreeCompanySystem.Hire(w, greedy, w.FreeCompanies[greedy.Id], foe);
        FreeCompanySystem.Hire(w, steady, w.FreeCompanies[steady.Id], foe);
        Assert.Contains("does not change sides", new HireFreeCompanyCommand(me.Id, steady.Id, Content.Companies).Refusal(ctx));
        int bid = FreeCompanySystem.CostFor(w, greedy, w.FreeCompanies[greedy.Id]);
        Assert.Equal(greedy.Price * (100 + FreeCompanySystem.GreedyPct) / 100 + 1, bid);
        int credits = house.Treasury.Credits;
        new HireFreeCompanyCommand(me.Id, greedy.Id, Content.Companies).Execute(ctx);
        var f = w.Fleets[FreeCompanySystem.FleetIdOf(greedy.Id)];
        Assert.Equal(house.Id, f.OwnerId); Assert.Equal(house.Id, w.FreeCompanies[greedy.Id].HiredBy); Assert.Equal(bid, w.FreeCompanies[greedy.Id].Pay);
        Assert.Equal(credits - bid, house.Treasury.Credits);
    }

    [Fact]
    public void Another_house_at_war_and_outgunned_hires_the_cheapest_company_it_can_keep()
    {
        var (w, tc, house, _, foe, _) = Start();
        Hulls(w, house.Id, 20, Seat(w, house.Id)); Hulls(w, foe.Id, 4, Seat(w, foe.Id));
        foreach (var h in w.Houses.Values) if (h.Id != house.Id && h.Id != foe.Id) h.Treasury.Credits = 0;   // so that only the one house can pay
        foe.Treasury.Credits = 100;
        FreeCompanySystem.Tick(w, Content.Companies);
        Assert.DoesNotContain(w.FreeCompanies.Values, c => c.HiredBy == foe.Id);   // at peace: no hire
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        FreeCompanySystem.Tick(w, Content.Companies);
        var cheapest = Content.Companies.Defs.OrderBy(d => d.Price).ThenBy(d => d.Id, StringComparer.Ordinal).First();
        Assert.Equal(foe.Id, w.FreeCompanies[cheapest.Id].HiredBy);
        Assert.Equal(1, w.FreeCompanies.Values.Count(c => c.HiredBy == foe.Id));   // one company a house
        Assert.Equal(100 - cheapest.Price, foe.Treasury.Credits);
        // with less than two years of its pay left, it lets the company go rather than empty its treasury, and may hire it again
        foe.Treasury.Credits = cheapest.Price * FreeCompanySystem.OthersKeepYears - 1; w.Turn += 2;   // round 2, I-03: the hire paid the next turn
        FreeCompanySystem.Tick(w, Content.Companies);
        Assert.Equal("", w.FreeCompanies[cheapest.Id].HiredBy); Assert.Equal(cheapest.Price * FreeCompanySystem.OthersKeepYears - 1, foe.Treasury.Credits);
        Assert.NotEqual(foe.Id, w.FreeCompanies[cheapest.Id].Spurned);
    }

    [Fact]
    public void Free_companies_are_the_same_on_the_same_seed()
    {
        string Run()
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 11); w.BeyondVaries = false;
            var tc = new TurnController(w, Content);
            for (int t = 0; t < 6; t++) { foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); } tc.EndTurn(); }
            return string.Join(";", w.FreeCompanies.Values.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => $"{c.Id}:{c.HiredBy}:{c.Pay}:{c.Scars}:{c.Ships.Values.Sum()}"))
                + "|" + string.Join(";", w.Fleets.Values.Where(f => f.ReadinessLog.Count > 0).OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => f.Id + ":" + string.Join(",", f.ReadinessLog.Select(m => $"{m.Turn}{m.Cause}{m.Delta}"))));
        }
        Assert.Equal(Run(), Run());
    }
}
