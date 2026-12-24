using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Round 3 of the persona loop, the war: the triumph to the house whose fleets won the war by its own tally, fleets that come to a
/// battle joined fight in it, the best commander (or the flag) leads, the opening odds kept, the war's cost with its companies' wages, the
/// slips in the year ahead, one rule for a company's pay, prose that agrees with the sums, the offices of war, a broken truce paid for, and
/// houses that fight battles they can win.</summary>
public class R3WarTests
{
    private readonly ITestOutputHelper _out;
    public R3WarTests(ITestOutputHelper output) => _out = output;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction);

    private static Fleet Post(World w, string id, string houseId, string systemId, int hulls, string admiralId = "")
    { var f = new Fleet { Id = id, Name = "the " + id, OwnerId = houseId, SystemId = systemId, Strength = hulls, Supply = 100, Readiness = 100, Loyalty = 80, Stance = "line", AdmiralId = admiralId }; f.Ships["frigate"] = hulls; w.Fleets[id] = f; return f; }

    private static Character Officer(World w, string id, string houseId, int tactics, string sex = "male")
    {
        var c = new Character { Id = id, Name = "Officer " + id, Sex = sex, HouseId = houseId, Age = 40, Alive = true, CareerTrack = "military" };
        c.Skills["tactics"] = tactics; w.Characters[id] = c; return c;
    }

    // ---------------- 1. the triumph goes to the house whose fleets won the war, by its own tally ----------------

    [Fact]
    public void Triumph_GoesToTheHouseWithMostPointsInTheWarsOwnTally_AndTheBeatenHostIsCountedToWhoeverBeatIt()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false;
        var fs = Fleets(); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        var mine = w.House(w.Protagonist!.HouseId)!;
        // the other house sorts before ours, as House Calderon did before House Vane: a tie in battles won went to it by its name
        var other = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        n.AtWar = true; n.WarSince = w.Turn; n.ScoreReach = 0; n.ScoreNation = 0; n.WarOf = ""; n.LastBattleTurn = w.Turn;
        NationSystem.BattleOnMap(w, other.Id, n.HouseId, "The Veil", 1);   // one battle, one hull of theirs beaten, won by the other house: 2
        NationSystem.BattleOnMap(w, mine.Id, n.HouseId, "Drydock Nine", 13); // and ours, that broke the host: 13 hulls beaten, 4 (the playtest of 2026-12, D11)
        Assert.Equal(1, w.Counter(NationSystem.WinsKey(other.Id, n.Id))); Assert.Equal(1, w.Counter(NationSystem.WinsKey(mine.Id, n.Id)));
        Assert.Equal(6, n.ScoreReach);
        // the host is gone: the invasion is beaten, and the war is reckoned the same year on the tally the battles made, with no points for it
        n.Invasion = "a_host_that_is_no_more"; n.InvasionTarget = "";
        w.Turn++;
        ns.Tick(w);
        var rec = w.BeyondWars.Last(r => r.NationId == "vashti");
        Assert.DoesNotContain(rec.Events, e => e.What == "beaten");
        Assert.Equal(6, rec.Events.Sum(e => e.Reach));
        Assert.False(n.AtWar);   // it sues in the year it is beaten, not a year later (the war gamer's 3: "the game forgot to end it")
        Assert.True(w.HasFlag("triumph"));
        Assert.Contains(w.History, l => l.Text.Contains($"The laurel of the war was {mine.Name}'s") || l.Text.Contains($"{mine.Name}, whose fleets won it"));
        Assert.DoesNotContain(w.History, l => l.Text.Contains($"The laurel of the war was {other.Name}'s"));   // (it read "The triumph is", round 4, area G, W16)
    }

    [Fact]
    public void Victor_IsByPointsWrittenAgainstEachHouse_ThenBattlesWon_ThenTheLatest()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        NationSystem.Seed(w, Content.Nations);
        var houses = w.Houses.Values.Where(h => w.OfTheReach(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).Take(2).ToList();
        string a = houses[0].Id, b = houses[1].Id;
        var n = w.Nation("concord")!; n.AtWar = true; n.WarSince = w.Turn;
        NationSystem.Tally(w, n, 2, 0, "battle", "X", a); w.WorldCounters[NationSystem.WinsKey(a, n.Id)] = 2;
        NationSystem.Tally(w, n, 2, 0, "battle", "Y", a);
        NationSystem.Tally(w, n, 3, 0, "world", "Z", b); w.WorldCounters[NationSystem.WinsKey(b, n.Id)] = 2;   // a world is worth more than a battle
        Assert.Equal(a, NationSystem.Victor(w, n));   // 4 to 3
        NationSystem.Tally(w, n, 2, 0, "battle", "Q", b);
        Assert.Equal(b, NationSystem.Victor(w, n));   // 4 to 5
        NationSystem.Tally(w, n, 0, 3, "battle", "R", b);   // a battle lost takes nothing from what it won
        Assert.Equal(b, NationSystem.Victor(w, n));
    }

    // ---------------- 2. fleets that come to a battle joined fight in it ----------------

    [Fact]
    public void AFleetThatComesBeforeTheFirstRound_IsInTheLine_AndTheStaffsChanceIsDrawnAgain()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(ourHulls: 3, theirHulls: 6);
        var b = w.Joined.Single(); int was = b.Side(mine.Id).Hulls, chance = b.Attacker.HouseId == mine.Id ? b.Chance : 100 - b.Chance;
        var come = Post(w, "r3_come", mine.Id, b.SystemId, 4);
        Assert.Equal($"it stands in the line of the battle joined at {b.Place}, and is counted in it: fight the battle first", FleetSystem.InBattleRefusal(w, come));
        var said = tc.Fleets.Muster(w, b);
        Assert.Contains(said, s => s.Contains("the r3_come joined") && s.Contains("before a shot was fired"));
        Assert.Equal(was + 4, b.Side(mine.Id).Hulls);
        Assert.Contains("r3_come", b.Side(mine.Id).Fleets);
        int now = b.Attacker.HouseId == mine.Id ? b.Chance : 100 - b.Chance;
        Assert.True(now > chance, $"{chance} -> {now}");
        Assert.Contains(b.Notes, n => n.Contains("the r3_come joined"));
        Assert.Contains(FleetSystem.ChanceWorking(w, b, mine.Id), l => l.Contains("the r3_come"));
        Assert.Empty(tc.Fleets.Muster(w, b));   // said once
    }

    [Fact]
    public void AFleetThatComesAfterARound_JoinsTheEndOfItsLine_IsCountedInTheRoundsAfter_AndTheOpeningOddsStand()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(ourHulls: 4, theirHulls: 4);
        var b = w.Joined.Single();
        var r1 = tc.Fleets.PlayRound(w, b, mine.Id, BattleTactics.Line); Assert.NotNull(r1);
        if (b.Over) return;   // the first round decided it: nothing to join
        var side = b.Side(mine.Id); int hulls = side.Hulls, left = side.Left; double power = side.Power();
        var opening = FleetSystem.ChanceWorking(w, b, mine.Id).Take(6).ToList();
        Post(w, "r3_late", mine.Id, b.SystemId, 3);
        tc.Fleets.Muster(w, b);
        Assert.Equal(hulls + 3, side.Hulls); Assert.Equal(left + 3, side.Left);
        Assert.True(side.Power() > power);
        Assert.Equal(new[] { "r3_late", "r3_late", "r3_late" }, side.Fleets.TakeLast(3));   // lost last
        var working = FleetSystem.ChanceWorking(w, b, mine.Id);
        Assert.Contains(working, l => l.StartsWith("Came to your line after the first shot") && l.Contains("the r3_late, 3 hulls, after round 1"));
        Assert.Equal(opening[0], working[0]);   // the opening strength is what it was before a shot was fired
        var ourElsewhere = w.Fleets.Values.FirstOrDefault(f => f.OwnerId == mine.Id && f.SystemId != b.SystemId && !f.Moving);
        int readyElsewhere = ourElsewhere?.Readiness ?? 0;
        tc.Fleets.LeaveToAdmiral(w, b);
        var rec = w.Battles.Last();
        Assert.Equal(side.Hulls, b.Attacker.HouseId == mine.Id ? rec.AttackerHulls : rec.DefenderHulls);
        if (ourElsewhere != null && w.Fleets.ContainsKey(ourElsewhere.Id)) Assert.Equal(readyElsewhere, ourElsewhere.Readiness);   // no fleet outside the line pays for the battle
    }

    [Fact]
    public void ABattleCarriedOverTheYear_TakesTheFleetsThatSailedIntoIt()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(ourHulls: 3, theirHulls: 5);
        var b = w.Joined.Single(); b.Carried = true;
        Post(w, "r3_drydock", mine.Id, b.SystemId, 3);
        tc.Fleets.ResolveBattles(w, WorldBuilder.RngFor(w));
        Assert.Contains(b, w.Joined);   // it still waits for the player
        Assert.Contains("r3_drydock", b.Side(mine.Id).Fleets);
    }

    [Fact]
    public void LossesFallOnTheFleetsOfTheLine_HullByHull_AsTheRoundsNamedThem()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(ourHulls: 2, theirHulls: 8);
        var b = w.Joined.Single();
        tc.Fleets.LeaveToAdmiral(w, b);
        var side = b.Side(mine.Id);
        int lostOfOurs = side.Fleets.Take(side.Lost).Count(id => id == ours.Id);
        int left = w.Fleets.TryGetValue(ours.Id, out var f) ? f.Strength : 0;
        Assert.Equal(2 - lostOfOurs, left);
    }

    [Fact]
    public void ACompanyHiredAwayBeforeTheFirstShot_LeavesTheEnemysLineForOurs_AndCannotChangeSidesBetweenRounds()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(ourHulls: 2, theirHulls: 4);
        var b = w.Joined.Single();
        FreeCompanySystem.Ensure(w, Content.Companies);
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies["grey_wake"];
        FreeCompanySystem.Hire(w, d, c, foe);
        var wake = w.Fleets[c.FleetId]; wake.SystemId = b.SystemId; wake.DestinationId = ""; wake.Eta = 0;
        tc.Fleets.Muster(w, b);
        Assert.Contains(wake.Id, b.Side(foe.Id).Fleets);
        int foeHulls = b.Side(foe.Id).Hulls, ourHulls = b.Side(mine.Id).Hulls;
        mine.Treasury.Credits = 100_000;
        Assert.Null(FreeCompanySystem.HireRefusal(w, Content.Companies, w.Protagonist, "grey_wake"));
        FreeCompanySystem.Hire(w, d, c, mine);
        var said = tc.Fleets.Muster(w, b);
        Assert.Contains(said, s => s.Contains("changed sides before a shot was fired"));
        Assert.DoesNotContain(wake.Id, b.Side(foe.Id).Fleets);
        Assert.Contains(wake.Id, b.Side(mine.Id).Fleets);
        Assert.Equal(foeHulls - wake.Strength, b.Side(foe.Id).Hulls);
        Assert.Equal(ourHulls + wake.Strength, b.Side(mine.Id).Hulls);
        // once a round is fought it fights the battle out where it stands
        tc.Fleets.PlayRound(w, b, mine.Id, BattleTactics.Line);
        if (!b.Over)
        {
            var d2 = Content.Companies.Def("free_lances")!; var c2 = w.FreeCompanies["free_lances"];
            FreeCompanySystem.Hire(w, d2, c2, foe); var lances = w.Fleets[c2.FleetId]; lances.SystemId = b.SystemId; lances.DestinationId = ""; lances.Eta = 0;
            tc.Fleets.Muster(w, b);
            Assert.Contains("fighting in the battle at", FreeCompanySystem.HireRefusal(w, Content.Companies, w.Protagonist, "free_lances") ?? "");
        }
    }

    // ---------------- 3. the best commander, or the flag, leads; the opening odds stay ----------------

    [Fact]
    public void TheBestCommanderInTheLineLeads_NotTheCommanderOfTheLargestFleet_AndTheFlagIsTheHousesChoice()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        var weak = Officer(w, "r3_weak", mine.Id, 3); var best = Officer(w, "r3_best", mine.Id, 6, "female"); var flag = Officer(w, "r3_flag", mine.Id, 4);
        Post(w, "r3_big", mine.Id, seat, 12, weak.Id);
        Post(w, "r3_small", mine.Id, seat, 4, best.Id);
        Post(w, "r3_theirs", foe.Id, seat, 10);
        var b = fs.Engage(w, seat, mine.Id, foe.Id, 5);
        var us = b.Side(mine.Id);
        Assert.Equal(best.Id, us.CommanderId); Assert.Equal(6, us.Tactics);
        string note = b.Notes.Single(n => n.StartsWith(mine.Name + ":"));
        _out.WriteLine(note);
        Assert.Contains($"led by {best.Name} (tactics 6), with {weak.Name} (tactics 3) commanding their own ships under her", note);
        // a commander set to command from the flag leads the line: the house's choice
        flag.Flags.Add(FleetSystem.FlagFlag); Post(w, "r3_flagship", mine.Id, seat, 2, flag.Id);
        b = fs.Engage(w, seat, mine.Id, foe.Id, 5);
        Assert.Equal(flag.Id, b.Side(mine.Id).CommanderId);
        Assert.Contains($"led by {flag.Name} (tactics 4, from the flag)", b.Notes.Single(n => n.StartsWith(mine.Name + ":")));
        Assert.Equal(4, FleetSystem.LeadTactics(w, w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.SystemId == seat)));
    }

    [Fact]
    public void ALevyWithAnAdmiralLeads_ALargerFleetWithNone()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        var adm = Officer(w, "r3_levyadm", mine.Id, 2);
        Post(w, "r3_bare", mine.Id, seat, 8);
        var levy = Post(w, "r3_levy", mine.Id, seat, 3, adm.Id); levy.LevyOf = "someone";
        Post(w, "r3_theirs", foe.Id, seat, 6);
        var b = fs.Engage(w, seat, mine.Id, foe.Id, 5);
        Assert.Equal(adm.Id, b.Side(mine.Id).CommanderId);   // paradox 16: "No admiral aboard" while the levy had one
        Assert.False(b.Side(mine.Id).Unled);
    }

    [Fact]
    public void TheSumsOfTheBattle_SayTheOpeningOdds_AfterACommanderFalls()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        var theirAdm = Officer(w, "r3_theirs_adm", foe.Id, 8);
        Post(w, "r3_ours", mine.Id, seat, 6, Officer(w, "r3_ours_adm", mine.Id, 3).Id);
        Post(w, "r3_theirs", foe.Id, seat, 6, theirAdm.Id);
        var b = fs.Engage(w, seat, mine.Id, foe.Id, 5);
        var before = FleetSystem.ChanceWorking(w, b, mine.Id);
        var them = b.Side(foe.Id); them.Tactics = 0; them.Unled = true; them.FallenId = theirAdm.Id;   // wounded in round 2
        var after = FleetSystem.ChanceWorking(w, b, mine.Id);
        Assert.Equal(before, after);
        Assert.Contains(after, l => l.Contains("theirs tactics 8"));
    }

    // ---------------- helpers ----------------

    /// <summary>The player's house at war with another at the player's seat, both lines empty of officers, nothing joined.</summary>
    // ---------------- 8. the AI fights a campaign: fit, together, and where it can win ----------------

    private static (World w, FleetSystem fs, NationSystem ns, House mine, Nation n, NationDef d, Fleet host) HostAtWar()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false;
        var fs = Fleets(); fs.Bind(w); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        var mine = w.House(w.Protagonist!.HouseId)!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId != n.HouseId).ToList()) w.Fleets.Remove(f.Id);
        var host = w.Fleets.Values.Single(f => f.OwnerId == n.HouseId && !f.Id.StartsWith(n.HouseId + "_guard"));
        host.Readiness = 100; host.Supply = 100;
        return (w, fs, ns, mine, n, d, host);
    }

    [Fact]
    public void AHost_MeetsAFleetOnlyWhereItsStaffGivesItSixtyInAHundred_AndGoesOnlyWhereItsCrewsComeFit()
    {
        var (w, fs, _, mine, n, d, host) = HostAtWar();
        var target = NationSystem.HostOrder(w, n, d, host, staff: fs);
        Assert.NotNull(target);   // nothing stands in its way: it comes on
        Assert.True(fs.ReadinessOnArrival(w, host, target!) >= NationSystem.HostArrive);
        // a guard over the world that its staff gives it less than sixty in a hundred against: it does not go there
        var guard = Post(w, "reach_guard", mine.Id, target!, 3 * host.Strength);
        int against = fs.OddsAt(w, n.HouseId, new[] { host }, target!, seeAll: true)!.Chance;
        _out.WriteLine($"against {guard.Strength} hulls: {against} in 100");
        Assert.True(against < NationSystem.HostSeek);
        Assert.NotEqual(target, NationSystem.HostOrder(w, n, d, host, staff: fs));
        // a guard of fewer hulls, on its own ground: by the old reckoning of hulls alone it would have gone; its staff weighs the ground too
        guard.Ships["frigate"] = host.Strength - 1; guard.Recount();
        int close = fs.OddsAt(w, n.HouseId, new[] { host }, target!, seeAll: true)!.Chance;
        _out.WriteLine($"against {guard.Strength} hulls: {close} in 100");
        Assert.Equal(close >= NationSystem.HostSeek, NationSystem.HostOrder(w, n, d, host, staff: fs) == target);
        // a guard it can beat: it goes
        guard.Ships["frigate"] = 1; guard.Recount();
        Assert.True(fs.OddsAt(w, n.HouseId, new[] { host }, target!, seeAll: true)!.Chance >= NationSystem.HostSeek);
        Assert.Equal(target, NationSystem.HostOrder(w, n, d, host, staff: fs));
        // its crews would come worn (a long voyage at the readiness it rests to): it does not go
        int hops = w.Galaxy!.Hops(host.SystemId, target!);
        Assert.True(hops > 0);
        Assert.True(fs.ReadinessOnArrival(w, host, target!) < host.Readiness);   // each jump of the voyage wears the crews
        host.Readiness = NationSystem.HostArrive;   // fit where it lies, worn where it would come
        Assert.True(fs.ReadinessOnArrival(w, host, target!) < NationSystem.HostArrive);
        Assert.NotEqual(target, NationSystem.HostOrder(w, n, d, host, staff: fs));
    }

    [Fact]
    public void AHost_WornInTheField_GoesForNothingNew_ButRestsWhereItLies()
    {
        var (w, fs, _, _, n, d, host) = HostAtWar();
        string home = NationSystem.Border(w, n, d);
        // a system out of its own space with no world of the Reach to sit over
        var g = w.Galaxy!;
        string field = g.Neighbors(home).Concat(g.Neighbors(home).SelectMany(g.Neighbors)).Distinct()
            .Where(s => s != home && !w.Holdings.Values.Any(h => h.IsPlanet && h.SystemId == s && w.OfTheReach(h.OwnerId))).OrderBy(s => s, StringComparer.Ordinal).First();
        host.SystemId = field;
        host.Readiness = NationSystem.HostRested - 10;
        Assert.Null(NationSystem.HostOrder(w, n, d, host, staff: fs));   // the war gamer's host came on at readiness 10
        host.Readiness = 100;
        Assert.NotNull(NationSystem.HostOrder(w, n, d, host, staff: fs));
    }

    [Fact]
    public void AnInvasionHost_WaitsShortOfAWorldItsStaffGivesItLessThanSixtyAt_AndSaysSo()
    {
        var (w, fs, ns, mine, n, d, host) = HostAtWar();
        var target = NationSystem.InvasionTargetFor(w, d, NationSystem.Border(w, n, d))!;
        n.Invasion = host.Id; n.InvasionTarget = target.Id; n.InvasionAim = "world"; n.BeganIt = true;
        host.SystemId = NationSystem.Border(w, n, d); host.DestinationId = ""; host.Route.Clear();
        Post(w, "reach_guard", mine.Id, target.SystemId, 4 * host.Strength).Orders = "hold";
        w.Turn++; ns.Tick(w);
        Assert.NotEqual(target.SystemId, host.DestinationId);
        Assert.Contains(w.History, l => l.Text.Contains("waited at") && l.Text.Contains("it went at no less than 60"));
        // the guard gone, it comes on
        w.Fleets.Remove("reach_guard");
        w.Turn++; ns.Tick(w);
        Assert.True(host.Moving); Assert.Equal(target.SystemId, host.DestinationId);
    }

    [Fact]
    public void AGarrisonThatWouldBeThrownAway_FallsBackBeforeAnEnemyBoundForIt_AndOneThatCanFightStands()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        foreach (var f in w.Fleets.Values.ToList()) w.Fleets.Remove(f.Id);
        var g = w.Galaxy!;
        var post = w.Holdings.Values.Where(h => h.OwnerId == foe.Id && h.IsPlanet && h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First().SystemId;
        var garrison = Post(w, "garrison", foe.Id, post, 1);
        foe.Treasury.Helium3 = 100;
        var host = Post(w, "host", mine.Id, g.Neighbors(post).OrderBy(s => s, StringComparer.Ordinal).First(), 14);
        Assert.True(FleetSystem.SetCourse(w, host, post, Content.Fleets));
        var head = Economy.HeadOf(w, foe)!; var ai = new NpcAi { ShipClasses = Content.ShipClasses, Staff = fs };
        var ctx = new Praetoria.Core.Commands.CommandContext(w, new SplitMix64Rng(1)); var ex = new Praetoria.Core.Commands.CommandExecutor();
        ai.FallBack(w, foe, head, Content.Fleets, ex, ctx);
        Assert.True(garrison.Moving, "one hull against fourteen falls back");
        Assert.NotEqual(post, garrison.DestinationId);
        Assert.StartsWith("to fall back on", garrison.Errand);
        Assert.Equal(1, w.Counter(NpcAi.FellBackCounter));
        // a garrison that can fight stands
        var stout = Post(w, "stout", foe.Id, post, 20);
        ai.FallBack(w, foe, head, Content.Fleets, ex, ctx);
        Assert.False(stout.Moving);
    }

    [Fact]
    public void AFleetsWayToARaid_IsNotThroughABattleItWouldLose()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        foreach (var f in w.Fleets.Values.ToList()) w.Fleets.Remove(f.Id);
        var g = w.Galaxy!;
        // three systems in a line: the raid's fleet at one end, the enemy holding the middle
        string from = seat, mid = g.Neighbors(from).OrderBy(s => s, StringComparer.Ordinal).First();
        string to = g.Neighbors(mid).Where(s => s != from && g.Hops(from, s) == 2).OrderBy(s => s, StringComparer.Ordinal).First();
        var raid = Post(w, "raid", foe.Id, from, 2);
        var block = Post(w, "block", mine.Id, mid, 20); block.Orders = "hold";
        var ai = new NpcAi { ShipClasses = Content.ShipClasses, Staff = fs };
        Assert.Equal(mid, g.Path(from, to)[1]);
        Assert.False(ai.WayClear(w, foe.Id, raid, to));
        block.Ships["frigate"] = 1; block.Recount();
        Assert.True(ai.WayClear(w, foe.Id, raid, to));
    }

    // ---------------- 9. the staff's odds in the Move drawer when the course sails into a fleet ----------------

    [Fact]
    public void TheMoveEstimate_GivesTheStaffsOdds_WhereTheCourseMeetsAnEnemyFleet_AndOnTheWayWhereOneWouldStopIt()
    {
        var (w, fs, mine, foe, seat) = AtHome();
        foreach (var f in w.Fleets.Values.ToList()) w.Fleets.Remove(f.Id);
        var g = w.Galaxy!;
        string mid = g.Neighbors(seat).OrderBy(s => s, StringComparer.Ordinal).First();
        string far = g.Neighbors(mid).Where(s => s != seat && g.Hops(seat, s) == 2).OrderBy(s => s, StringComparer.Ordinal).First();
        var ours = Post(w, "ours", mine.Id, seat, 4);
        var legsFar = FleetSystem.Plan(w, Content.Fleets, ours, far);
        Assert.Equal("", StaffEstimate.Odds(w, fs, ours, legsFar));   // nothing there that the staff knows of
        var theirs = Post(w, "theirs", foe.Id, far, 3); w.Intel[theirs.Id] = new FleetIntel { FleetId = theirs.Id, SystemId = far, Strength = 3, Confidence = 90, TurnObserved = w.Turn };
        string says = StaffEstimate.Odds(w, fs, ours, FleetSystem.Plan(w, Content.Fleets, ours, far));
        _out.WriteLine(says);
        var o = fs.OddsAt(w, mine.Id, new[] { ours }, far)!;
        Assert.Equal($"At {g.System(far)!.Name}: " + FleetSystem.Say(o), says);
        Assert.Contains($"the staff gives you {o.Chance} in 100", says);
        // a fleet that holds the system on the way stops it there: the odds are those of that fight
        var block = Post(w, "block", foe.Id, mid, 6); block.Orders = "hold"; w.Intel[block.Id] = new FleetIntel { FleetId = block.Id, SystemId = mid, Strength = 6, Confidence = 90, TurnObserved = w.Turn };
        says = StaffEstimate.Odds(w, fs, ours, FleetSystem.Plan(w, Content.Fleets, ours, far));
        Assert.StartsWith($"It would be stopped at {g.System(mid)!.Name} on its way, and fight there: ", says);
        Assert.Contains($"the staff gives you {fs.OddsAt(w, mine.Id, new[] { ours }, mid)!.Chance} in 100", says);
    }

    [Fact]
    public void The_staffs_odds_count_every_fleet_of_the_house_bound_to_the_same_battle()
    {
        // docs/ALIVE_PLAN.md, item 3: one forecast for every fleet bound to the same battle
        var (w, fs, mine, foe, seat) = AtHome();
        foreach (var f in w.Fleets.Values.ToList()) w.Fleets.Remove(f.Id);
        var g = w.Galaxy!; string far = g.Neighbors(seat).OrderBy(s => s, StringComparer.Ordinal).First();
        var ours = Post(w, "ours", mine.Id, seat, 3);
        var theirs = Post(w, "theirs", foe.Id, far, 6); w.Intel[theirs.Id] = new FleetIntel { FleetId = theirs.Id, SystemId = far, Strength = 6, Confidence = 90, TurnObserved = w.Turn };
        var also = Post(w, "also", mine.Id, seat, 4); also.DestinationId = far; also.Eta = 1;
        string says = StaffEstimate.Odds(w, fs, ours, FleetSystem.Plan(w, Content.Fleets, ours, far));
        var both = fs.OddsAt(w, mine.Id, new[] { ours, also }, far)!;
        Assert.Equal($"At {g.System(far)!.Name}, with {also.Name} bound there too: " + FleetSystem.Say(both), says);
        Assert.True(both.Chance > fs.OddsAt(w, mine.Id, new[] { ours }, far)!.Chance);
    }

    [Fact]
    public void Several_fleets_may_be_sent_to_one_rally_point_in_one_order()
    {
        // docs/ALIVE_PLAN.md, item 3: one action to send several fleets to one rally point
        var (w, fs, mine, foe, seat) = AtHome();
        foreach (var f in w.Fleets.Values.ToList()) w.Fleets.Remove(f.Id);
        var g = w.Galaxy!; string far = g.Neighbors(seat).OrderBy(s => s, StringComparer.Ordinal).First();
        var ours = Post(w, "ours", mine.Id, seat, 3); var second = Post(w, "second", mine.Id, seat, 5); var idle = Post(w, "idle", mine.Id, seat, 2); idle.LaidUp = true;
        var head = Economy.HeadOf(w, mine)!; var ctx = new Praetoria.Core.Commands.CommandContext(w, TestContent.Rng());
        w.PoolsFor(head.Id).Treasury = 0;   // the actions are counted as they sail: the choice is offered all the same
        var with = StaffEstimate.SendWith(w, ctx, Content.Fleets, head.Id, ours, new[] { far });
        Assert.Equal(new[] { "second" }, with.Select(f => f.Id));   // not the one laid up, nor the fleet itself
        var theirs = Post(w, "theirs", foe.Id, far, 6); w.Intel[theirs.Id] = new FleetIntel { FleetId = theirs.Id, SystemId = far, Strength = 6, Confidence = 90, TurnObserved = w.Turn };
        string says = StaffEstimate.Odds(w, fs, ours, FleetSystem.Plan(w, Content.Fleets, ours, far), with);
        Assert.StartsWith($"At {g.System(far)!.Name}, with {second.Name} bound there too: ", says);
        string razor = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "FleetMove.razor"));
        // one order sends them all for one treasury action (the price trend, 2026-12-24: "three fleets sent are three actions, and that is the whole year")
        w.PoolsFor(head.Id).Treasury = 1; var all = new Praetoria.Core.Commands.MoveFleetCommand(head.Id, ours.Id, far, Content.Fleets, null, "hold", with.Select(f => f.Id).ToList());
        Assert.Null(all.Refusal(ctx)); all.Execute(ctx); Assert.True(ours.Moving && second.Moving && !idle.Moving); Assert.Equal(0, w.PoolsFor(head.Id).Treasury); Assert.Equal(("hold", far), (second.Then, second.DestinationId));
        Assert.Contains("StaffEstimate.SendWith(", razor); Assert.Contains("data-move-with-fleet", razor);
    }

    [Fact]
    public void TheMapsOdds_AreTheBattlesFigure_TheAdmiralsTacticsCounted()
    {
        // the lead, round 3: the order bar on the map read OddsAt, which left out the admirals' tactics; the battle window counted them
        var (w, fs, mine, foe, seat) = AtHome();
        var ours = Post(w, "r3_odds_ours", mine.Id, seat, 6, Officer(w, "r3_odds_adm", mine.Id, 8).Id);
        Post(w, "r3_odds_theirs", foe.Id, seat, 6, Officer(w, "r3_odds_foe", foe.Id, 1).Id);
        int map = fs.OddsAt(w, mine.Id, new[] { ours }, seat)!.Chance, battle = fs.ForecastChance(w, seat, mine.Id, foe.Id);
        _out.WriteLine($"map {map}, battle {battle}");
        Assert.Equal(battle, map);
        var b = fs.Engage(w, seat, mine.Id, foe.Id, 3);
        Assert.Equal(battle, b.Attacker.HouseId == mine.Id ? b.Chance : 100 - b.Chance);   // the battle's chance is the attacker's; the house holds here
        Assert.True(map > 50);   // six hulls against six on the house's own ground, and the better admiral: the tactics tell
    }

    [Fact]
    public void TheShortReadinessForm_StartsWhereTheAccountDoes_AndAddsUp()
    {
        var (w, fs, mine, _, seat) = AtHome();
        var f = Post(w, "tempest", mine.Id, seat, 3); f.Readiness = 60;
        int was = f.Readiness;
        foreach (var (why, delta) in new[] { (ReadinessBook.Refit, +40), (ReadinessBook.UnderWay, -20), (ReadinessBook.Supply, -16), (ReadinessBook.Unpaid, -15), (ReadinessBook.Anchor, +10) })
        { int before = f.Readiness; f.Readiness = Math.Clamp(f.Readiness + delta, 0, 100); ReadinessBook.Note(w, f, why, before); }
        string says = ReadinessBook.Short(w, f);
        _out.WriteLine($"readiness {f.Readiness} ({says})");
        Assert.StartsWith($"from {was} ", says);
        var nums = System.Text.RegularExpressions.Regex.Matches(says, @"[+−]\d+").Select(m => int.Parse(m.Value.Replace("−", "-"))).ToList();
        Assert.Equal(f.Readiness, was + nums.Sum());   // the war gamer's 42 (a refit +79, rest and drill at anchor +34) did not sum
        Assert.Contains("other causes", says);
    }

    // ---------------- 4. the war's cost counts its companies' wages; the year ahead counts the slips; one rule for a company's pay ----------------

    [Fact]
    public void ACompanysWages_AreACostOfTheWarItWasHiredFor_AndTheWarSaysSo()
    {
        var (w, fs, mine, foe, _) = AtHome();
        var war = w.Wars.Single(x => x.Between(mine.Id, foe.Id));
        FreeCompanySystem.Ensure(w, Content.Companies);
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies["grey_wake"];
        mine.Treasury.Credits = 100_000;
        var y = WarLedger.Year(w, war); bool first = war.HouseA == mine.Id;
        int creditsBefore = first ? y.CreditsA : y.CreditsB;
        FreeCompanySystem.Hire(w, d, c, mine);
        Assert.Equal(new[] { foe.Id }, c.Against);   // hired for the house's own war, not for a war beyond the Reach every house is in
        y = WarLedger.Year(w, war);
        Assert.Equal(c.Pay, first ? y.WagesA : y.WagesB);
        Assert.Equal(creditsBefore + c.Pay, first ? y.CreditsA : y.CreditsB);
        string says = WarLedger.Say(w, war, y, mine.Id);
        _out.WriteLine(says);
        Assert.Contains($"{Money.Show(c.Pay)} of it the wages of free companies", says);
        Assert.Equal(creditsBefore + c.Pay, WarLedger.Of(w, war, mine.Id).Credits);   // the war's page heads it with the same figure
    }

    [Fact]
    public void ACompanysPay_DoesNotRiseOnAPrizeGivenIt_AndItsTermsSayTheRule()
    {
        var (w, fs, mine, foe, _) = AtHome();
        FreeCompanySystem.Ensure(w, Content.Companies);
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies["grey_wake"];
        Assert.Equal(FreeCompanySystem.Price(d, c, d.Hulls), FreeCompanySystem.Price(d, c, d.Hulls + 2));
        Assert.True(FreeCompanySystem.Price(d, c, d.Hulls - 1) < FreeCompanySystem.Price(d, c, d.Hulls));
        string terms = FreeCompanySystem.Terms(w, d, c);
        Assert.Contains($"{Money.Show(d.Price)} a year at its full strength of {Counted.Hulls(d.Hulls)}, a hull's share of that less for each hull it lacks", terms);   // round 4: the full price, never a hull's rounded share times the hulls
        Assert.Contains("It leaves at the peace with " + foe.Name, terms);
        mine.Treasury.Credits = 100_000; FreeCompanySystem.Hire(w, d, c, mine);
        var f = w.Fleets[c.FleetId]; f.Ships["frigate"] = f.Ships.GetValueOrDefault("frigate") + 2; f.Recount();
        string price = FreeCompanySystem.PriceSays(w, d, c);
        _out.WriteLine(price);
        Assert.Contains("and nothing for the 2 prizes it was given", price);
        Assert.DoesNotContain("of its", price);   // the garbled "for the 7 hulls it has of its 5"
    }

    [Fact]
    public void TheYearAhead_CountsTheKeepOfTheHullsTheSlipsLaunchAsItTurns()
    {
        var (w, fs, mine, _, seat) = AtHome();
        var yard = w.Holdings.Values.First(h => h.OwnerId == mine.Id && h.SystemId == seat && h.IsPlanet);
        int before = Economy.FleetLines(w, mine.Id, fs).Sum(l => l.Delta.Coin);
        w.YardOrders.Add(new YardOrder { Id = "slip_t", HouseId = mine.Id, HoldingId = yard.Id, SystemId = seat, ClassId = "frigate", ClassName = "Frigate", Count = 2, Months = 12, Done = 6, Paid = 1 });
        var lines = Economy.FleetLines(w, mine.Id, fs);
        var slips = Assert.Single(lines, l => l.Source.Contains("from the slips at"));
        _out.WriteLine($"{slips.Source}: {slips.Delta.Coin}");
        Assert.Contains(Resource.All, r => slips.Delta.Get(r) < 0);   // the keep of two frigates, in what a frigate is kept with
        Assert.Equal(before + slips.Delta.Coin, lines.Sum(l => l.Delta.Coin));
        // one that will not be done within the year is not yet a keep
        w.YardOrders.Clear(); w.YardOrders.Add(new YardOrder { Id = "slip_u", HouseId = mine.Id, HoldingId = yard.Id, SystemId = seat, ClassId = "frigate", ClassName = "Frigate", Count = 2, Months = 36, Done = 6, Paid = 1 });
        Assert.DoesNotContain(Economy.FleetLines(w, mine.Id, fs), l => l.Source.Contains("from the slips at"));
    }

    // ---------------- 6. the offices of war ----------------

    [Fact]
    public void AnAdmiraltyWithNoSquadronLeft_IsGivenOneAgain_TwoYearsOn()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var def = Content.Offices.Defs.First(d => d.CommandsFleets);
        var held = OfficeSystem.Holding(w, def.Id);
        if (held == null) { var h0 = w.Houses.Values.First(h => w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null); held = new OfficeHolding { OfficeId = def.Id, HouseId = h0.Id, CharacterId = Economy.HeadOf(w, h0)!.Id, SinceTurn = w.Turn }; w.Offices.Add(held); }
        foreach (var f in w.Fleets.Values.Where(f => f.Office).ToList()) w.Fleets.Remove(f.Id);
        w.CivilWar = null; w.Wars.Clear();
        int t0 = w.Turn;
        OfficeSystem.Tick(w, Content.Offices); Assert.DoesNotContain(w.Fleets.Values, f => f.Office);
        w.Turn = t0 + 1; OfficeSystem.Tick(w, Content.Offices); Assert.DoesNotContain(w.Fleets.Values, f => f.Office);
        w.Turn = t0 + OfficeSystem.OfficeFleetRebuildYears; OfficeSystem.Tick(w, Content.Offices);
        var squadron = Assert.Single(w.Fleets.Values, f => f.Office);
        Assert.Equal(held.HouseId, squadron.OwnerId); Assert.Equal(w.Galaxy!.Capital, squadron.SystemId); Assert.Equal(4, squadron.Strength);
        Assert.Contains(w.History, h => h.Text.Contains("launch") && h.Text.Contains("again"));
        Assert.Equal(new[] { squadron }, OfficeSystem.OfficeFleetsOf(w, held.HouseId));
    }

    [Fact]
    public void TheAdmiralOfTheReach_IsNotGivenTheLoyaltyTestOfAnOfficerWithASuperior()
    {
        var ev = Content.Events.First(e => e.Id == "the_loyalty_test");
        var raw = System.IO.File.ReadAllText(System.IO.Path.Combine(ContentLocator.FindContentDir(), "events", "career_progression.json"));
        int at = raw.IndexOf("\"id\": \"the_loyalty_test\"", StringComparison.Ordinal); Assert.True(at > 0);
        int next = raw.IndexOf("\"id\": ", at + 10, StringComparison.Ordinal); string block = next > 0 ? raw[at..next] : raw[at..];
        Assert.Contains("\"flag\": \"office:admiral\"", block);
        Assert.NotNull(ev);
    }

    [Fact]
    public void ARecall_CountsTheHullsTheGeneralCommands_AndThoseWhoseCrewsWouldFollow()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; w.Recalls.Clear();
        var kin = new Character { Id = "kin_t", Name = "Test kin", HouseId = mine.Id, Age = 40, Sex = "female", Alive = true, CareerTrack = "military", CareerRank = 3 }; w.Characters[kin.Id] = kin; mine.Members.Add(kin.Id);
        string at = w.HoldingsOf(mine.Id).First(x => x.IsPlanet).SystemId;
        foreach (var o in w.Fleets.Values.Where(x => x.AdmiralId == kin.Id)) o.AdmiralId = "";
        var a = new Fleet { Id = "legion_a", Name = "The Tenth", OwnerId = mine.Id, SystemId = at, HomeSystemId = at, AdmiralId = kin.Id, DevotedTo = kin.Id, Devotion = 80 }; a.Ships["frigate"] = 6; a.Recount(); w.Fleets[a.Id] = a;
        var b = new Fleet { Id = "legion_b", Name = "The Eleventh", OwnerId = mine.Id, SystemId = at, HomeSystemId = at, AdmiralId = kin.Id }; b.Ships["frigate"] = 3; b.Recount(); w.Fleets[b.Id] = b;
        w.Recalls.Add(new Recall { CharacterId = kin.Id, HouseId = mine.Id, Since = w.Turn, Deadline = w.Turn + 1 });
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Recall);
        _out.WriteLine(q.Body);
        Assert.Contains("The 9 hulls she commands would be left without an admiral", q.Body);
        int devoted = CaesarSystem.DevotedHulls(w, kin);
        Assert.Contains($"a march takes {CaesarSystem.MarchHulls}", q.Body);
        Assert.Contains(devoted == 0 ? "the crews of none" : devoted == 9 ? "the crews of all of them" : $"the crews of {Counted.Hulls(devoted)}", q.Body);
    }

    [Fact]
    public void ACrisisThatTakesNothingEachYear_SaysWhatItIs_NotNothingMoreOfItself()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var engine = tc.Crises!;
        var def = engine.Def("civil_war")!;
        string all = string.Join("\n", Praetoria.Core.Presentation.CrisisFacts.For(w, engine, def, Content.Recovery).Select(l => l.Label + ": " + l.Text));
        _out.WriteLine(all);
        Assert.DoesNotContain("Nothing more of itself", all);
        Assert.Contains("What it cost was paid when it broke out", all);
        Assert.Contains("keeps the realm from mending", all);
    }

    // ---------------- 7. a truce broken, whichever way, is paid for and told ----------------

    [Fact]
    public void ATruceBrokenToTakeAWorldByForce_IsPaidForByTheHouseThatBrokeIt_AndTheVictimIsTold()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var foe = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        w.Wars.Clear(); ProvinceSystem.Seed(w, Content.Holdings);
        w.PastWars.Add(new War { HouseA = mine.Id, HouseB = foe.Id, Since = w.Turn - 4, Ended = w.Turn - 1, TruceUntil = w.Turn + 3 });
        var planet = w.Holdings.Values.Where(h => h.OwnerId == mine.Id && h.IsPlanet && h.Provinces.Count > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        int legit = foe.Legitimacy;
        var d = new SeatDemand { Id = "demand_t", HoldingId = planet.Id, Province = 0, ById = foe.Id, AgainstId = mine.Id, ForId = foe.Id, Turn = w.Turn };
        ProvinceSystem.Resolve(w, Content.Holdings, d, yields: false);
        var war = Assert.Single(w.Wars, x => x.Between(mine.Id, foe.Id));
        Assert.Equal(w.Turn + 3, war.BrokeTruce);
        Assert.Equal(foe.Id, war.TruceBrokenBy);
        Assert.Contains("by force", war.BrokeTruceWhy);
        Assert.Equal(legit - FleetSystem.TruceLegitimacy, foe.Legitimacy);
        var told = Assert.Single(w.News, n => n.Text.Contains("has broken the truce"));
        _out.WriteLine(told.Text);
        Assert.Contains(foe.Name, told.Text); Assert.Contains($"which ran to year {w.Turn + 3}", told.Text);
    }

    // ---------------- 10. the rest of the war's bookkeeping ----------------

    [Fact]
    public void ACampaign_EndsWhenItsObjectIsTaken_AndAWarOverIsNamedForTheHouseItWasFoughtWith()
    {
        var (w, fs, mine, foe, _) = AtHome();
        var target = w.Holdings.Values.Where(h => h.OwnerId == foe.Id && h.IsPlanet && h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        w.WorldCounters[FleetSystem.CampaignUntilKey(mine.Id)] = w.Turn + 6; w.WorldFlags.Add(FleetSystem.CampaignPrefix(mine.Id) + target.SystemId);
        fs.Tick(w); Assert.Equal(target.SystemId, FleetSystem.CampaignTarget(w, mine.Id));
        foreach (var h in w.Holdings.Values.Where(h => h.SystemId == target.SystemId && h.IsPlanet)) h.OwnerId = mine.Id;
        fs.Tick(w);
        Assert.Null(FleetSystem.CampaignTarget(w, mine.Id));
        Assert.Contains(w.News, n => n.Text.Contains("is yours, and the campaign on it is done"));
        // a campaign whose war was made peace is named for the house it was fought with, not the house that holds its object
        var other = w.Holdings.Values.Where(h => h.OwnerId != mine.Id && h.IsPlanet && h.SystemId.Length > 0 && h.SystemId != target.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        w.WorldCounters[FleetSystem.CampaignUntilKey(mine.Id)] = w.Turn + 6; w.WorldFlags.Add(FleetSystem.CampaignPrefix(mine.Id) + other.SystemId);
        var war = w.Wars.Single(x => x.Between(mine.Id, foe.Id)); w.Wars.Remove(war); war.Ended = Math.Max(1, w.Turn); w.PastWars.Add(war);
        foreach (var n in w.Nations) n.AtWar = false;
        fs.Tick(w);
        foreach (var n in w.News) _out.WriteLine(n.Text);
        Assert.Null(FleetSystem.CampaignTarget(w, mine.Id));
        Assert.Contains(w.News, n => n.Text.Contains($"The war with {foe.Name} is over, and with it your campaign"));
    }

    [Fact]
    public void TheSideBehindInAWar_PresentsNoBillAtThePeace()
    {
        var war = new War { HouseA = "a", HouseB = "b", Since = 1 };
        war.AddScore("b", 2);
        Assert.True(VentureSystem.Beaten(war, "a"));    // behind by any margin: no bill (the war gamer's 21: the beaten billed the victor)
        Assert.False(VentureSystem.Beaten(war, "b"));
        Assert.False(VentureSystem.Beaten(new War { HouseA = "a", HouseB = "b" }, "a"));   // level: nobody beaten
    }

    [Fact]
    public void APeace_SaysThatTheCompaniesHiredForItsWarLeave_AndThatEachSideKeepsWhatItHolds()
    {
        var (w, fs, mine, foe, _) = AtHome();
        FreeCompanySystem.Ensure(w, Content.Companies);
        var d = Content.Companies.Def("grey_wake")!; var c = w.FreeCompanies["grey_wake"];
        mine.Treasury.Credits = 100_000; FreeCompanySystem.Hire(w, d, c, mine);
        w.Wars.Single(x => x.Between(mine.Id, foe.Id)).AddScore(mine.Id, 4);
        var terms = HousePeace.Terms(w, fs, Content.Fleets, mine.Id, foe.Id);
        string name = w.Fleets[c.FleetId].Name;
        foreach (var t in terms) _out.WriteLine($"{t.Label}: {t.What}");
        Assert.All(terms.Where(t => t.What.Length > 0), t => Assert.Contains($"{name} (yours) leaves at the peace, its war over.", t.What));
        Assert.StartsWith("Each side keeps what it holds", terms.First(t => t.Kind == HousePeace.Tribute).What);
    }

    [Fact]
    public void AFleetsMergeList_LeavesOutLeviesCompaniesAndTheOfficeSquadron()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var main = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.LevyOf.Length == 0 && !f.Office).OrderByDescending(f => f.Strength).First();
        var levy = Post(w, "levy_t", mine.Id, main.SystemId, 2); levy.LevyOf = "levy_test";
        var twin = Post(w, "twin_t", mine.Id, main.SystemId, 2);
        var court = CourtProjection.Build(tc, Content);
        var card = court.Fleets.Single(f => f.Id == main.Id);
        Assert.DoesNotContain(card.MergeOptions, o => o.Id == levy.Id);
        Assert.Contains(card.MergeOptions, o => o.Id == twin.Id);
        Assert.Empty(court.Fleets.Single(f => f.Id == levy.Id).MergeOptions);
    }

    private static (World w, FleetSystem fs, House mine, House foe, string seat) AtHome()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var fs = Fleets(); fs.Bind(w);
        var mine = w.House(w.Protagonist!.HouseId)!;
        var seat = w.Holdings.Values.Where(h => h.OwnerId == mine.Id && h.IsPlanet && h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First().SystemId;
        var foe = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && w.Fleets.Values.Any(f => f.OwnerId == h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        string away = w.Galaxy!.Neighbors(seat).OrderBy(x => x, StringComparer.Ordinal).First();
        foreach (var f in w.Fleets.Values.Where(f => f.SystemId == seat).ToList()) f.SystemId = away;
        foreach (var c in w.Characters.Values) { c.Flags.Remove(FleetSystem.FlagFlag); c.Flags.Remove(FleetSystem.FrontFlag); }
        w.Wars.Clear(); fs.DeclareWar(w, mine.Id, foe.Id);
        return (w, fs, mine, foe, seat);
    }

    /// <summary>The player's house at war with another, a fleet of each in one system, the battle joined for the player to fight by hand.</summary>
    private static (World w, TurnController tc, House mine, House foe, Fleet ours, Fleet theirs) Joined(int seed = 7, int ourHulls = 0, int theirHulls = 0)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); tc.Fleets.HandBattles = true;
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Joined.Clear();
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.Moving && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var theirs = w.Fleets.Values.Where(f => f.OwnerId != mine.Id && !World.Outsider(f.OwnerId) && !w.Foreign(f.OwnerId) && w.House(f.OwnerId) != null && !f.IsAway && f.SystemId != ours.SystemId)
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var foe = w.House(theirs.OwnerId)!;
        if (ourHulls > 0) { ours.Ships.Clear(); ours.Ships["frigate"] = ourHulls; ours.Recount(); }
        if (theirHulls > 0) { theirs.Ships.Clear(); theirs.Ships["frigate"] = theirHulls; theirs.Recount(); }
        foreach (var f in w.Fleets.Values.Where(f => f.Id != ours.Id && f.Id != theirs.Id && f.SystemId == ours.SystemId)) f.SystemId = w.Galaxy!.Neighbors(ours.SystemId).First();
        theirs.SystemId = ours.SystemId; theirs.DestinationId = ""; theirs.Eta = 0; theirs.Voyage = 0;
        var adm = w.Char(ours.AdmiralId) ?? me; ours.AdmiralId = adm.Id;
        adm.Flags.Remove(FleetSystem.FrontFlag); adm.Flags.Remove(FleetSystem.FlagFlag);
        tc.Fleets.DeclareWar(w, mine.Id, foe.Id);
        foreach (var war in w.Wars.Where(x => !x.Between(mine.Id, foe.Id)).ToList()) w.Wars.Remove(war);
        tc.Fleets.ResolveBattles(w, WorldBuilder.RngFor(w));
        return (w, tc, mine, foe, ours, theirs);
    }
}
