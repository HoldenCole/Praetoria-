using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The general's playtest of 2026-12 (brief G, the war): a battle is won by the one commander the battle window names, once, in
/// every count; the sums read the admirals as they stand when it is fought; a battle joined between sides that have made peace is not
/// fought; a nation's tally follows the fleets, an invasion that ends ends on the tally as it stands, and the worlds that go back at a
/// peace are named; a service lapses when its war is over and not before; and an envoy who comes after the peace is thanked and sent home.</summary>
public class PlaytestWarLedgerTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static Character Officer(World w, string id, string houseId, int tactics)
    {
        var c = new Character { Id = id, Name = "Officer " + id, Sex = "male", HouseId = houseId, Age = 40, Alive = true, CareerTrack = "military" };
        c.Skills["tactics"] = tactics; c.Skills["gunnery"] = 3; w.Characters[id] = c; return c;
    }

    /// <summary>The player's house at war with another, a fleet of each in one system, the battle joined for the player to fight by hand
    /// (as tests/R3WarTests.cs joins one).</summary>
    private static (World w, TurnController tc, House mine, House foe, Fleet ours, Fleet theirs) Joined(int ourHulls, int theirHulls, int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); tc.Fleets.HandBattles = true;
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Joined.Clear();
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.Moving && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var theirs = w.Fleets.Values.Where(f => f.OwnerId != mine.Id && !World.Outsider(f.OwnerId) && !w.Foreign(f.OwnerId) && w.House(f.OwnerId) != null && !f.IsAway && f.SystemId != ours.SystemId)
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var foe = w.House(theirs.OwnerId)!;
        ours.Ships.Clear(); ours.Ships["frigate"] = ourHulls; ours.Recount();
        theirs.Ships.Clear(); theirs.Ships["frigate"] = theirHulls; theirs.Recount();
        foreach (var f in w.Fleets.Values.Where(f => f.Id != ours.Id && f.Id != theirs.Id && f.SystemId == ours.SystemId)) f.SystemId = w.Galaxy!.Neighbors(ours.SystemId).First();
        theirs.SystemId = ours.SystemId; theirs.DestinationId = ""; theirs.Eta = 0; theirs.Voyage = 0;
        var adm = Officer(w, "lead_officer", mine.Id, 8); ours.AdmiralId = adm.Id; ours.CaptainId = "";
        foreach (var c in w.Characters.Values) { c.Flags.Remove(FleetSystem.FrontFlag); c.Flags.Remove(FleetSystem.FlagFlag); }
        tc.Fleets.DeclareWar(w, mine.Id, foe.Id);
        foreach (var war in w.Wars.Where(x => !x.Between(mine.Id, foe.Id)).ToList()) w.Wars.Remove(war);
        tc.Fleets.ResolveBattles(w, WorldBuilder.RngFor(w));
        return (w, tc, mine, foe, ours, theirs);
    }

    private static int Deeds(Character c, string kind) => c.Life?.Deeds.Count(d => d.Kind == kind) ?? 0;

    // B6, I33, B4, I13, I40: one battle, one victory, to the one the window names

    [Fact]
    public void A_battle_won_by_two_fleets_is_one_victory_for_the_one_who_led_it()
    {
        var (w, tc, mine, _, ours, _) = Joined(30, 2);
        var b = Assert.Single(w.Joined);
        var lead = w.Char(ours.AdmiralId)!; var second = Officer(w, "second_officer", mine.Id, 2);
        var squadron = new Fleet { Id = "second_squadron", Name = "the Second Squadron", OwnerId = mine.Id, SystemId = ours.SystemId, Supply = 100, Readiness = 100, Loyalty = 80, Stance = "line", AdmiralId = second.Id };
        squadron.Ships["frigate"] = 6; squadron.Recount(); w.Fleets[squadron.Id] = squadron;
        tc.Fleets.Muster(w, b);
        Assert.Contains(squadron.Id, b.Side(mine.Id).Fleets);
        Assert.Equal(lead.Id, b.Side(mine.Id).CommanderId);                        // the window names the better tactician

        int before = w.LivingCharacters().Sum(c => CaesarSystem.Victories(w, c));   // the victories of the scenario's past
        tc.Fleets.HandBattles = false; tc.Fleets.LeaveToAdmiral(w, b);
        Assert.Equal(mine.Id, FleetSystem.WinnerOf(b));
        Assert.Equal(1, CaesarSystem.Victories(w, lead)); Assert.Equal(1, CaesarSystem.Laurels(w, lead));
        Assert.Equal(0, CaesarSystem.Victories(w, second)); Assert.Equal(0, CaesarSystem.Laurels(w, second));   // in the line, but not in command
        Assert.Equal(1, Deeds(lead, "victory")); Assert.Equal(0, Deeds(second, "victory"));
        Assert.Equal(before + 1, w.LivingCharacters().Sum(c => CaesarSystem.Victories(w, c)));   // one battle, one victory, across the whole Reach
    }

    [Fact]
    public void Caesars_count_names_one_commander_a_battle_and_nobody_when_told_nobody()
    {
        var (w, _, mine, _, ours, _) = Joined(30, 2); w.Joined.Clear();
        var lead = w.Char(ours.AdmiralId)!; var second = Officer(w, "second_officer", mine.Id, 2);
        var squadron = new Fleet { Id = "second_squadron", Name = "the Second Squadron", OwnerId = mine.Id, SystemId = ours.SystemId, AdmiralId = second.Id, Strength = 6 };
        w.Fleets[squadron.Id] = squadron;
        CaesarSystem.Victory(w, mine.Id, "nobody", ours.SystemId);                   // who leads the line there: the better tactician
        Assert.Equal(1, CaesarSystem.Victories(w, lead)); Assert.Equal(0, CaesarSystem.Victories(w, second));
        CaesarSystem.Victory(w, mine.Id, "nobody", ours.SystemId, second.Id);        // the battle's own record says who commanded
        Assert.Equal(1, CaesarSystem.Victories(w, lead)); Assert.Equal(1, CaesarSystem.Victories(w, second));
        CaesarSystem.Victory(w, mine.Id, "nobody", ours.SystemId, "");               // nobody in command: nobody's laurel
        Assert.Equal(1, CaesarSystem.Victories(w, lead)); Assert.Equal(1, CaesarSystem.Victories(w, second));
        Assert.True(squadron.Devotion > 0);                                          // the crews still take to the admiral they won with
    }

    [Fact]
    public void A_fleet_given_a_new_admiral_before_the_first_round_is_fought_under_them()
    {
        var (w, tc, mine, _, ours, _) = Joined(12, 10);
        var b = Assert.Single(w.Joined); string was = b.Side(mine.Id).CommanderId;
        var fresh = Officer(w, "fresh_officer", mine.Id, 9); ours.AdmiralId = fresh.Id;   // the commands changed at the turn of the year
        var said = tc.Fleets.Muster(w, b);
        Assert.NotEqual(was, b.Side(mine.Id).CommanderId);
        Assert.Equal(fresh.Id, b.Side(mine.Id).CommanderId); Assert.Equal(9, b.Side(mine.Id).Tactics);
        Assert.Contains(b.Side(mine.Id).Makeup, m => m.Contains(fresh.Name));
        Assert.Contains(said, s => s.Contains("drawn again"));
        Assert.Empty(tc.Fleets.Muster(w, b));                                        // nothing changed since: drawn once
    }

    // B7, I38, B5: the peace dissolves what the war joined

    [Fact]
    public void A_battle_joined_between_sides_that_have_made_peace_is_not_fought()
    {
        var (w, tc, mine, foe, _, _) = Joined(12, 10);
        var b = Assert.Single(w.Joined); int before = w.LivingCharacters().Sum(c => CaesarSystem.Victories(w, c));
        foreach (var war in w.Wars.Where(x => x.Between(mine.Id, foe.Id)).ToList()) w.Wars.Remove(war);   // the peace is made
        Assert.False(w.AtWar(mine.Id, foe.Id));
        tc.Fleets.MusterAll(w);
        Assert.Empty(w.Joined);
        Assert.Contains(w.History, e => e.Text.Contains("is not fought") && e.Text.Contains("at peace"));
        Assert.Equal(before, w.LivingCharacters().Sum(c => CaesarSystem.Victories(w, c)));
    }

    // D11, I16, I30, I44, W20: the tally follows the fleets, and the worlds that go back are said

    [Fact]
    public void A_battle_with_a_nation_counts_by_the_hulls_beaten_as_a_battle_between_houses_does()
    {
        Assert.Equal(NationSystem.ScorePerBattle, NationSystem.BeatenPoints(-1));   // not known: as before
        Assert.Equal(2, NationSystem.BeatenPoints(0)); Assert.Equal(2, NationSystem.BeatenPoints(1)); Assert.Equal(3, NationSystem.BeatenPoints(2));
        Assert.Equal(WarLedger.BattleMost, NationSystem.BeatenPoints(19));          // nineteen of a host sunk is not 2, as three of a remnant were
    }

    [Fact]
    public void An_invasion_that_spends_itself_makes_peace_on_the_tally_as_it_stands_and_the_worlds_it_held_go_back()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); fs.Bind(w); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        var mine = w.House(w.Protagonist!.HouseId)!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId != n.HouseId).ToList()) w.Fleets.Remove(f.Id);
        var host = w.Fleets.Values.Single(f => f.OwnerId == n.HouseId && !f.Id.StartsWith(n.HouseId + "_guard"));
        var target = NationSystem.InvasionTargetFor(w, d, NationSystem.Border(w, n, d))!;
        var held = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId == mine.Id && h.Id != target.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        held.OwnerId = n.HouseId; held.FormerOwnerId = mine.Id;                     // it took a world it did not come for
        n.Invasion = host.Id; n.InvasionTarget = target.Id; n.InvasionAim = "world"; n.BeganIt = true;
        n.ScoreReach = 0; n.ScoreNation = 0;
        NationSystem.Tally(w, n, 4, 0, "battle", "Castrum", mine.Id); NationSystem.Tally(w, n, 0, 4, "world", held.Name);
        n.WarSince = w.Turn - NationSystem.InvasionSpent;
        w.Turn++; ns.Tick(w);

        Assert.False(n.AtWar);
        var rec = w.BeyondWars.Last(r => r.NationId == "vashti");
        Assert.DoesNotContain(rec.Events, e => e.What == "beaten");                  // no swing for it: the tally is what the fleets did
        Assert.Equal(4, rec.Events.Sum(e => e.Reach)); Assert.Equal(4, rec.Events.Sum(e => e.Nation));
        Assert.Contains(w.History, l => l.Text.Contains("makes its peace on the tally as it stands, 4 to 4") && l.Text.Contains("though it holds " + held.Name));
        Assert.DoesNotContain(w.History, l => l.Text.Contains("taken nothing"));
        Assert.Equal(mine.Id, held.OwnerId);
        Assert.Contains(w.News, x => x.Text.Contains("go back") && x.Text.Contains(held.Name + " to your house"));
    }

    [Fact]
    public void An_invasion_does_not_end_on_its_timer_with_a_fleet_of_the_Reach_closing_on_it_but_a_year_later_it_does()
    {
        // docs/ALIVE_PLAN.md, item 3 (the persona playtest, round 5: "the invasion ended on its timer with my fleet a month out")
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); fs.Bind(w); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        var mine = w.House(w.Protagonist!.HouseId)!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId != n.HouseId).ToList()) w.Fleets.Remove(f.Id);
        var host = w.Fleets.Values.Single(f => f.OwnerId == n.HouseId && !f.Id.StartsWith(n.HouseId + "_guard"));
        var target = NationSystem.InvasionTargetFor(w, d, NationSystem.Border(w, n, d))!;
        n.Invasion = host.Id; n.InvasionTarget = target.Id; n.InvasionAim = "world"; n.BeganIt = true;
        var seat = w.Holdings.Values.First(h => h.IsPlanet && h.OwnerId == mine.Id);
        var relief = new Fleet { Id = "relief", Name = "The Relief", OwnerId = mine.Id, Strength = 6, SystemId = seat.SystemId, DestinationId = target.SystemId, Eta = 1 };
        w.Fleets[relief.Id] = relief;
        Assert.Same(relief, NationSystem.Relief(w, n));

        n.WarSince = w.Turn + 1 - NationSystem.InvasionSpent;
        w.Turn++; ns.Tick(w);
        Assert.True(n.AtWar); Assert.Equal(host.Id, n.Invasion);
        Assert.Contains(w.News, x => x.Text.Contains("it will not leave with The Relief closing on it: it waits for the battle"));

        w.Turn++; ns.Tick(w);                                                        // a year more, and no battle: it goes
        Assert.False(n.AtWar);

        relief.DestinationId = ""; Assert.Null(NationSystem.Relief(w, n));             // a fleet lying at home relieves nobody
    }

    [Fact]
    public void A_nation_on_the_map_is_said_to_hold_the_hulls_its_fleets_have_now()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        var tc = new TurnController(w, Content); tc.BeginTurn();
        NationSystem.Seed(w, Content.Nations);
        var n = w.Nation("vashti")!; Assert.True(n.OnMap);
        var host = w.Fleets.Values.Where(f => f.OwnerId == n.HouseId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        int before = n.Strength;
        host.Ships.Clear(); host.Ships["frigate"] = 2; host.Recount();               // a battle has sunk most of it since the nation's year was kept
        int now = FleetSystem.StrengthOf(w, n.HouseId);
        Assert.NotEqual(before, now);
        Assert.Equal(now, NationSystem.Hulls(w, n));
        var card = CourtProjection.Build(tc, Content).Military!.Nations!.Single(x => x.Id == "vashti");
        Assert.Equal(now, card.Strength);                                              // the Beyond tab says what The Navies says (I21)
    }

    [Fact]
    public void A_navy_that_burns_nothing_is_not_held_by_dry_tanks()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var mine = w.House(w.Protagonist!.HouseId)!;
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && FleetSystem.Burns(f)).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        foreach (var f in ours.Skip(1)) w.Fleets.Remove(f.Id);
        var last = ours[0]; last.Ships.Clear(); last.Ships["corvette"] = 1; last.Recount();
        mine.Treasury.Helium3 = 0; w.WorldCounters[FleetSystem.FuelShortKey(mine.Id)] = 1;   // the tanks ran dry while it had two hulls
        Assert.Equal(0, FleetSystem.FuelBillFor(w, mine.Id, Content.Fleets.FuelHullsPerUnit));
        Assert.False(FleetSystem.Unfuelled(w, mine.Id));                                       // one hull burns nothing, and sails (I9)
        Assert.False(FleetSystem.DryTanks(w, mine.Id));
        last.Ships["corvette"] = 2; last.Recount();
        Assert.True(FleetSystem.Unfuelled(w, mine.Id));                                        // two burn, and dry tanks hold them
    }

    [Fact]
    public void A_service_lapses_when_its_war_is_over_and_not_while_a_nations_war_goes_on()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        NationSystem.Seed(w, Content.Nations); var mine = w.House(w.Protagonist!.HouseId)!;
        w.Wars.Clear(); foreach (var n in w.Nations) n.AtWar = false;
        var other = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null);
        var officer = Officer(w, "lent_officer", other.Id, 5);
        var f = new Fleet { Id = "lent_fleet", Name = "the Lent Fleet", OwnerId = mine.Id, SystemId = w.HoldingsOf(mine.Id).First(h => h.IsPlanet).SystemId, Strength = 6, AdmiralId = officer.Id };
        w.Fleets[f.Id] = f;
        var s = new ServiceCommand { FleetId = f.Id, FleetName = f.Name, CommanderId = officer.Id, CommanderHouseId = other.Id, OwnerId = mine.Id, Kind = ServiceSystem.Lent, Authority = "war", EnemyId = "nation_vashti", Since = w.Turn };
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        Assert.Null(ServiceSystem.Lapsed(w, Content.Offices, s));                                       // the Khanates' war goes on: the officer stays
        w.Nation("vashti")!.AtWar = false; FleetSystem.RefreshWarFlags(w);
        Assert.Contains("war is over", ServiceSystem.Lapsed(w, Content.Offices, s));
    }

    [Fact]
    public void A_campaign_on_a_nations_world_ends_with_the_war_with_that_nation_not_an_old_war_of_the_houses()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); fs.Bind(w);
        NationSystem.Seed(w, Content.Nations); var mine = w.House(w.Protagonist!.HouseId)!;
        var old = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id));
        w.Wars.Clear(); w.PastWars.Add(new War { HouseA = mine.Id, HouseB = old.Id, Since = w.Turn - 12, Ended = w.Turn - 9 });   // the Calderon war, long over
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var n = w.Nation("vashti")!; string target = w.HoldingsOf(n.HouseId).First(h => h.IsPlanet).SystemId;
        w.WorldCounters[FleetSystem.CampaignUntilKey(mine.Id)] = w.Turn + 6; w.WorldFlags.Add(FleetSystem.CampaignPrefix(mine.Id) + target);
        fs.Tick(w); Assert.Equal(target, FleetSystem.CampaignTarget(w, mine.Id));
        n.AtWar = false; FleetSystem.RefreshWarFlags(w);
        fs.Tick(w);
        Assert.Null(FleetSystem.CampaignTarget(w, mine.Id));
        Assert.Contains(w.History, h => h.Text.Contains("is over, and with it the campaign") && h.Text.Contains("Vashti"));
        Assert.DoesNotContain(w.History, h => h.Text.Contains($"The war with {old.Name} is over"));
    }

    [Fact]
    public void An_envoy_who_comes_after_the_peace_is_thanked_and_sent_home()
    {
        var root = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1);
        var fs = new FleetSystem(content.Fleets, content.Holdings);
        w.Relationship("corwin_lucan", "vega_marcus").Disposition = -80;
        var exec = new Praetoria.Core.Commands.CommandExecutor();
        new NpcAi().Act(exec, new Praetoria.Core.Commands.CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.True(w.AtWar("corwin", "vega"));
        w.Fleets["fleet_corwin"].Strength = 1; w.Fleets["fleet_vega"].Strength = 4;
        foreach (var pools in w.Pools.Values) pools.Regenerate();
        new NpcAi().Act(exec, new Praetoria.Core.Commands.CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.Contains(FleetSystem.SuingForPeaceFlag, w.Char("corwin_lucan")!.Flags);
        var engine = new EventEngine(content, WorldBuilder.RngFor(w));
        var envoy = engine.GatherEligible(w).First(e => e.def.Id == "the_envoy_of_peace");
        var fired = new FiredEvent(envoy.def, envoy.binding);
        Assert.True(engine.IsChoiceAvailable(fired, w, "accept_peace")); Assert.True(engine.IsChoiceAvailable(fired, w, "send_home"));
        fs.MakePeace(w, "corwin", "vega");                                            // the peace is made before the envoy is heard
        Assert.False(engine.IsChoiceAvailable(fired, w, "accept_peace"));
        Assert.False(engine.IsChoiceAvailable(fired, w, "refuse_terms"));
        Assert.True(engine.IsChoiceAvailable(fired, w, "send_home"));                  // the one answer that is true either way
        engine.Resolve(fired, w, "send_home");
        Assert.DoesNotContain(FleetSystem.SuingForPeaceFlag, w.Char("corwin_lucan")!.Flags);
        Assert.False(w.AtWar("corwin", "vega"));
    }

    [Fact]
    public void The_envoys_choices_ask_the_war_and_the_thanks_asks_the_peace()
    {
        var ev = Content.Events.Single(e => e.Id == "the_envoy_of_peace");
        foreach (var id in new[] { "accept_peace", "refuse_terms", "demand_tribute", "demand_world" })
            Assert.Contains(ev.Choice(id)!.Requirements, r => r is AtWarCondition { Role: "envoy", Present: true });
        Assert.Empty(ev.Choice("send_home")!.Requirements);                          // left open, so the card can always be answered
    }

    // the triumph's alert counts the house's general as they stand, not a flag from last year's end

    [Fact]
    public void The_triumph_alert_names_the_general_who_has_the_victories()
    {
        var (w, _, mine, _, ours, _) = Joined(30, 2); w.Joined.Clear();
        var lead = w.Char(ours.AdmiralId)!;
        foreach (var f in w.Fleets.Values.Where(f => f.Id != ours.Id && f.OwnerId == mine.Id)) f.AdmiralId = "";   // the lead officer is the house's general
        for (int i = 0; i < CaesarSystem.TriumphLaurels; i++) CaesarSystem.Victory(w, mine.Id, "nobody", ours.SystemId, lead.Id);
        Assert.Equal(lead.Id, CaesarSystem.GeneralOf(w, mine)?.Id);
        var tc = new TurnController(w, Content);
        var said = Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression).Select(a => a.Text).ToList();
        Assert.Contains(said, t => t.Contains("triumph asks " + CaesarSystem.TriumphLaurels) && t.Contains(lead.Name));
    }

    // C16, W21: a motion aimed at the house's general is seen, and a feared general is watched

    private static (World w, TurnController tc, House mine, Character dorn, House foe) General()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var mine = w.House(w.Protagonist!.HouseId)!; var dorn = Officer(w, "dorn", mine.Id, 6);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id)) f.AdmiralId = "";
        w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First().AdmiralId = dorn.Id;
        var foe = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        return (w, tc, mine, dorn, foe);
    }

    [Fact]
    public void A_recall_of_the_houses_general_is_news_when_moved_and_stays_in_the_alerts_once_the_house_is_declared()
    {
        var (w, tc, mine, dorn, foe) = General();
        Assert.Equal(dorn.Id, CaesarSystem.GeneralOf(w, mine)?.Id);
        var m = tc.Senate.Add(w, foe.Id, "recall", mine.Id);
        var told = Assert.Single(w.NewsNow(), n => n.Text.StartsWith(foe.Name + " moves that", StringComparison.Ordinal));
        Assert.Contains($"moves that {dorn.Name}, the general of your house, lay down the command", told.Text);
        Assert.Contains($"counted at the end of year {w.Turn + 1}", told.Text); Assert.Contains("as the houses lean now it stands", told.Text);
        Assert.Equal("warn", told.Tone); Assert.Equal("senate:chamber", told.Target);

        string Said() => Alerts.VotesToDeclare(w, mine, CourtProjection.Build(tc, Content)).Single(x => x.text.StartsWith("A motion against your house", StringComparison.Ordinal)).text;
        Assert.Contains($"of {dorn.Name}, your house's general, moved by {foe.Name}", Said()); Assert.Contains("as the houses lean now", Said());
        m.Votes[mine.Id] = -1;                                                         // the chancellor declares the house against it
        Assert.Contains("your chancellor has declared your house against it", Said());   // and the alert stays until the count
        // a motion that does not strike at the house leaves the alerts once declared, as before
        var rec = tc.Senate.Add(w, foe.Id, "recognition", mine.Id); rec.Votes[mine.Id] = 1;
        Assert.DoesNotContain(Alerts.VotesToDeclare(w, mine, CourtProjection.Build(tc, Content)), x => x.text.StartsWith("A motion on your house", StringComparison.Ordinal));
        Assert.DoesNotContain(w.NewsNow(), n => n.Text.Contains("recognise"));          // and is no warning when moved
    }

    [Fact]
    public void The_names_the_senate_watches_include_the_houses_own_general_when_feared()
    {
        var (w, _, mine, dorn, _) = General();
        w.WorldCounters[CaesarSystem.VictoryKey(dorn.Id)] = 5;   // five battles won in command: sway 30
        dorn.Flags.Add(FleetSystem.AchillesFlag); dorn.CareerRank = 4;                     // and a name, and rank: 48
        int sway = CaesarSystem.Sway(w, dorn); Assert.True(sway >= CaesarSystem.FearedSway);
        Assert.Contains(CaesarSystem.Watched(w, mine), x => x.General.Id == dorn.Id);
        Assert.Contains($"{dorn.Name}, your house's general (sway {sway}, feared", CaesarSystem.WatchedSays(w, mine));
        Assert.True(CaesarSystem.Watched(w, mine).Count(x => x.House.Id != mine.Id) <= 3);
    }

    // item 5: one set of war numbers

    [Fact]
    public void The_flag_and_the_commanders_weight_are_said_by_the_rule_the_sums_use()
    {
        var (w, tc, mine, _, ours, _) = Joined(12, 10);
        var b = Assert.Single(w.Joined); var lead = w.Char(ours.AdmiralId)!;
        var flag = Officer(w, "flag_officer", mine.Id, 8); flag.Flags.Add(FleetSystem.FlagFlag);   // 8 points at 3% is 24%: the flag gives at most 15%
        Assert.Equal(0.15, tc.Fleets.FlagFactor(w, mine.Id), 3);
        Assert.Contains("3% a point of tactics, at most 15%", tc.Fleets.StyleSays("flag"));
        var come = new Fleet { Id = "come", Name = "the Come", OwnerId = mine.Id, SystemId = ours.SystemId, Supply = 100, Readiness = 100, Loyalty = 80, Stance = "line" };
        come.Ships["frigate"] = 2; come.Recount(); w.Fleets[come.Id] = come;
        tc.Fleets.Muster(w, b);                                                         // the lines drawn again, with the flag
        var makeup = b.Side(mine.Id).Makeup;
        Assert.Contains(makeup, m => m.Contains($"{flag.Name} at the flag, tactics 8 at 3% a point of tactics, at most 15%, +15%"));
        Assert.Contains(makeup, m => m.Contains($"for {lead.Name} commanding (tactics 8 at 5% a point, gunnery 3 at 3%)"));   // C12: the ×1.49 explained
        Assert.Equal("tactics 8 at 5% a point, gunnery 3 at 3%", FleetSystem.CommandSays(lead));
    }

    [Fact]
    public void The_names_sunk_and_taken_are_the_counts_and_the_hull_left_burning_is_lost_not_taken()
    {
        var rec = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a", AttackerHulls = 6, DefenderHulls = 6, DefenderLost = 4, AttackerPrizes = 1, LeftBehind = "Tenacious III",
            DefenderNames = new() { "Keen III", "Dauntless III", "Sentinel III", "Tenacious III", "Spirited III", "Vigil III" } };
        rec.Rounds.Add(new BattleRound { N = 1, DefenderLost = 2, AttackerPrizes = 1 });   // the second hull it lost in round 1 was boarded
        rec.Rounds.Add(new BattleRound { N = 2, DefenderLost = 1 });
        // and the fourth, burning after the rounds, was lost as the line gave way
        Assert.Equal(3, rec.SunkBy("d")); Assert.Equal(1, rec.TakenFrom("d"));
        Assert.Equal(new[] { "Keen III", "Sentinel III", "Tenacious III" }, rec.SunkNames("d"));   // I26: as many names as sunk
        Assert.Equal(new[] { "Dauntless III" }, rec.TakenNames("d"));                             // I25, I31: the boarded hull, not the burning one
        Assert.Equal(new[] { 1 }, rec.TakenAt("d"));
        Assert.Equal(Praetoria.Core.Presentation.BattleProse.TakenFrom(rec.Rounds, attacker: false, rec.PrizesBy("a")), rec.TakenAt("d"));   // as the window draws them
    }

    [Fact]
    public void A_white_peace_says_no_tribute_is_paid_not_that_nothing_is()
    {
        var (w, tc, mine, foe, _, _) = Joined(12, 10);
        var white = HousePeace.Terms(w, tc.Fleets, tc.Fleets.Rules, mine.Id, foe.Id).First(t => t.Kind == HousePeace.White);
        Assert.Contains("no tribute is paid", white.What); Assert.DoesNotContain("nothing is paid", white.What);
    }

    [Fact]
    public void The_service_tab_says_truly_why_nobody_takes_an_officer_on()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL); w.BeyondVaries = false;
        NationSystem.Seed(w, Content.Nations); var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Wars.Clear(); foreach (var n in w.Nations) n.AtWar = false;
        var admiralty = Content.Offices.Defs.First(d => d.CommandsFleets);
        w.Offices.RemoveAll(h => h.OfficeId == admiralty.Id); w.Offices.Add(new OfficeHolding { OfficeId = admiralty.Id, HouseId = mine.Id, CharacterId = me.Id, SinceTurn = w.Turn });
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        string said = ServiceSystem.NoTakersSays(w, Content.Offices, Content.Nations, me);
        Assert.StartsWith($"Nobody gives commands to others now but you: you hold the {admiralty.Name}", said);   // I23: not "no Admiral sits"
        Assert.Contains("no house is at war with another: the war with the Vashti Khanates is the Reach's", said);   // and not "no house is at war"
        Assert.DoesNotContain("no consul, Admiral or holder", said);
    }

    [Fact]
    public void A_triumph_answered_in_the_year_after_the_vote_lays_the_command_down_to_that_years_end()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var vote = new TriumphVote { CharacterId = w.ProtagonistId, HouseId = w.Protagonist!.HouseId, Turn = w.Turn };
        Assert.Equal(w.Turn + TriumphSystem.HomeYears, TriumphSystem.HomeUntilFor(w, vote));   // a general who answers at the vote
        w.Turn++;
        Assert.Equal(w.Turn, TriumphSystem.HomeUntilFor(w, vote));                             // the player, the year after: that year, not two (I37)
    }

    [Fact]
    public void The_laurel_of_a_war_beyond_is_not_called_the_generals_triumph()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        w.WorldFlags.Add("triumph"); w.WorldFlags.Add("nation_subdued:vashti");
        var said = Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression).Select(a => a.Text).ToList();
        Assert.Contains(said, t => t.StartsWith("The laurel of the war is your house's: the Vashti Khanates pays tribute", StringComparison.Ordinal));
        Assert.DoesNotContain(said, t => t.StartsWith("The triumph is yours", StringComparison.Ordinal));   // W16
    }
}
