using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The war and fleet bugs of the persona playtests of 2026-12 (docs/PERSONA_PLAYTEST.md, "War and fleets (C)"): each test
/// is named for the bug it holds mended.</summary>
public class PersonaWarCTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me, House foe, CommandContext ctx) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false;
        var tc = new TurnController(w, Content); var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var foe = w.Houses.Values.Where(h => h.Id != house.Id && w.OfTheReach(h.Id) && Economy.HeadOf(w, h) != null && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        return (w, tc, house, me, foe, new CommandContext(w, TestContent.Rng()));
    }
    private static void Fill(CommandContext ctx, Character me) { var p = ctx.PoolsOf(me.Id); p.Influence = 6; p.Treasury = 6; p.Agents = 6; }
    private static Fleet Hulls(World w, string houseId, int n, string systemId, string id = "")
    {
        if (id.Length == 0) { foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == houseId).ToList()) w.Fleets.Remove(f.Id); id = "t_" + houseId; }
        var fleet = new Fleet { Id = id, OwnerId = houseId, Name = "The " + id, SystemId = systemId, Strength = n, Supply = 100, Readiness = 100, Loyalty = 80 };
        w.Fleets[id] = fleet; return fleet;
    }
    /// <summary>A house left with nothing: its worlds go to another, its provinces are emptied, its fleets struck out.</summary>
    private static void Strip(World w, string houseId, string toId)
    {
        foreach (var h in w.Holdings.Values)
        {
            if (h.OwnerId == houseId) h.OwnerId = toId;
            foreach (var p in h.Provinces.Where(p => p.HolderId == houseId)) p.HolderId = toId;
        }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == houseId).ToList()) w.Fleets.Remove(f.Id);
        w.HoldingsChanged();
    }

    // ---------------- C2: the Senate's peace before the year's battles ----------------

    private static (World w, TurnController tc, Nation n) AtWarBeyond(bool peace)
    {
        var (w, tc, house, _, _, _) = Start();
        var n = w.Nation("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", house.Id);
        var theirs = w.Fleets.Values.Where(f => f.OwnerId == "nation_vashti" && !f.IsAway).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        theirs.DestinationId = ""; theirs.Eta = 0;
        Hulls(w, house.Id, 30, theirs.SystemId, "mine");
        if (peace) { NationSystem.VotePeace(w, Content.Nations, "vashti", house.Id); w.WorldFlags.Add(NationSystem.PeaceObeyFlag); }   // voted, and the house keeps it
        return (w, tc, n);
    }

    [Fact]
    public void C2_a_peace_the_Senate_voted_is_made_before_the_battles_of_the_turn()
    {
        var (w0, tc0, _) = AtWarBeyond(peace: false);
        tc0.BeginTurn();
        Assert.Contains(w0.Battles, b => b.Turn == w0.Turn && b.Involves("nation_vashti"));   // at war, the fleets that meet fight

        var (w, tc, n) = AtWarBeyond(peace: true);
        tc.BeginTurn();
        Assert.False(n.AtWar);
        Assert.DoesNotContain(w.Battles, b => b.Turn == w.Turn && b.Involves("nation_vashti"));   // the peace came first: no battle after it
    }

    // ---------------- C3: the hulls a beaten fleet loses, scattered ones too ----------------

    [Fact]
    public void C3_hulls_that_scatter_after_a_battle_are_counted_and_said()
    {
        var (w, tc, house, me, foe, _) = Start();
        string at = w.HoldingsOf(foe.Id).First(h => h.IsPlanet).SystemId;
        w.Wars.Add(new War { HouseA = house.Id, HouseB = foe.Id, Since = w.Turn, ClosedThrough = w.Turn });
        Strip(w, foe.Id, house.Id);   // no port of its own to run to
        // Moved from 40 hulls to 12, and to seed 3: forty against six now sink all six in the rounds (docs/MILITARY.md, "A battle in three
        // rounds"), so none is left to scatter; at twelve against six the six withdraw with hulls left, and those have no port to run to
        Hulls(w, foe.Id, 6, at); Hulls(w, house.Id, 12, at);
        tc.Fleets.ResolveBattles(w, TestContent.Rng(3));
        var b = Assert.Single(w.Battles.Where(x => x.Turn == w.Turn && x.Involves(foe.Id)));
        Assert.Equal(house.Id, b.WinnerId);
        int fought = b.AttackerId == foe.Id ? b.AttackerLost : b.DefenderLost;
        Assert.Equal(6 - fought, b.Scattered);
        Assert.Equal(6, b.LostBy(foe.Id)); Assert.True(b.Scattered > 0);
        Assert.DoesNotContain(w.Fleets.Values, f => f.OwnerId == foe.Id);
        Assert.Contains(b.Notes, x => x.Contains("no port to run to") && x.Contains("scattered"));
        Assert.Contains("scattered", ReportFacts.For(w, Content.Event("the_line_holds")!, Content));
        Assert.Contains($"year {b.Year}", ReportFacts.For(w, Content.Event("the_line_holds")!, Content));
    }

    // ---------------- C5: the Senate's peace asked once ----------------

    [Fact]
    public void C5_the_peace_is_not_asked_twice_when_its_report_is_among_the_years()
    {
        var (w, tc, house, _, _, _) = Start();
        NationSystem.DeclareWar(w, Content.Nations, "vashti", house.Id);
        var own = w.Fleets.Values.Where(f => f.OwnerId == "nation_vashti" && !f.IsAway).OrderBy(f => f.Id, StringComparer.Ordinal).First().SystemId;
        // no battle to end it before it is asked: their fleets lie at another world of theirs (with none left they sue at once, and nothing is asked)
        var far = w.Holdings.Values.Where(h => h.OwnerId == "nation_vashti" && h.SystemId != own).OrderBy(h => h.Id, StringComparer.Ordinal).First().SystemId;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == "nation_vashti")) f.SystemId = far;
        Hulls(w, house.Id, 30, own, "mine");
        NationSystem.VotePeace(w, Content.Nations, "vashti", house.Id);
        tc.BeginTurn();
        bool report = tc.Briefing.Any(b => b.Fired.Def.Id == Questions.PeaceReport);
        bool asked = tc.Questions.Any(q => q.Question!.Title == "The Senate Votes Peace");
        Assert.True(report, string.Join(", ", tc.Briefing.Select(b => b.Fired.Def.Id)) + $" vashti {string.Join("/", w.Nations.Where(n => n.Id == "vashti").Select(n => $"{n.AtWar} {n.Strength} {n.ScoreReach}:{n.ScoreNation} {n.LastPeace}"))} flag {w.HasFlag("peace_awaits_us")} turn {w.Turn} questions " + string.Join(", ", tc.Questions.Select(q => q.Question!.Title)));   // the deck's report asks it
        Assert.False(asked);   // and no question of the same title asks it again
    }

    // ---------------- C6: nothing stale after a peace ----------------

    [Fact]
    public void C6_a_campaign_ends_with_the_peace_and_its_news_with_the_year()
    {
        var (w, tc, house, _, foe, _) = Start(); var fleets = tc.Fleets;
        string goal = w.HoldingsOf(foe.Id).First(h => h.IsPlanet).SystemId;
        fleets.DeclareWar(w, house.Id, foe.Id);
        DeclareCampaignCommand.Begin(w, house.Id, goal, Content.Fleets);
        Assert.Equal(goal, FleetSystem.CampaignTarget(w, house.Id));
        Assert.True(w.HasFlag(FleetSystem.CampaignDeclaredFlag));
        fleets.MakePeace(w, house.Id, foe.Id, terms: false);
        Assert.Null(FleetSystem.CampaignTarget(w, house.Id));   // at once, not from the next year

        w.Turn += 2; fleets.Tick(w);
        Assert.False(w.HasFlag(FleetSystem.CampaignDeclaredFlag));   // the opening of a campaign is not news for ever

        Strip(w, foe.Id, house.Id);
        Assert.Contains("holds no world", HousePeace.WhyNoWorld(w, foe.Id));
        Assert.DoesNotContain("last world", HousePeace.WhyNoWorld(w, foe.Id));
    }

    // ---------------- C8: a levy's name is its own ----------------

    [Fact]
    public void C8_two_levies_of_one_house_are_not_called_alike()
    {
        var (w, _, house, _, _, _) = Start();
        Assert.Equal("The Orlov Levy", ProvinceSystem.LevyName(w, "Orlov", "Merion", "Anvil"));
        Hulls(w, house.Id, 2, w.Holdings.Values.First(h => h.IsPlanet).SystemId, "levy_a").Name = "The Orlov Levy";
        Assert.Equal("The Orlov Levy of Merion", ProvinceSystem.LevyName(w, "Orlov", "Merion", "Anvil"));
        Hulls(w, house.Id, 2, w.Holdings.Values.First(h => h.IsPlanet).SystemId, "levy_b").Name = "The Orlov Levy of Merion";
        Assert.Equal("The Orlov Levy of Merion, Anvil", ProvinceSystem.LevyName(w, "Orlov", "Merion", "Anvil"));
    }

    // ---------------- C9: a levy keeps its own house's officers ----------------

    [Fact]
    public void C9_nobody_of_the_house_steps_up_to_a_levy()
    {
        var (w, _, house, _, foe, _) = Start();
        var levy = Hulls(w, house.Id, 3, w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId, "levy_x"); levy.LevyOf = foe.Id; levy.AdmiralId = "";
        var family = new FamilySystem();
        family.Tick(w); w.Turn += 1; family.Tick(w); w.Turn += 1; family.Tick(w);
        Assert.Equal("", levy.AdmiralId);
    }

    // ---------------- C10: a count and a sum of points are said apart ----------------

    [Fact]
    public void C10_the_parts_of_a_generals_sway_say_what_they_count()
    {
        var (w, _, _, me, _, _) = Start();
        w.WorldCounters[CaesarSystem.VictoryKey(me.Id)] = 2;
        var won = Assert.Single(CaesarSystem.SwayParts(w, me).Where(x => x.what.Contains("won in command")));
        Assert.Equal("2 battles won in command", won.what);
        Assert.Equal(12, won.points);
    }

    // ---------------- C11: the odds as the day will be fought ----------------

    [Fact]
    public void C11_the_staffs_odds_count_what_the_voyage_takes_from_the_crews()
    {
        var (w, tc, house, _, foe, _) = Start(); var g = w.Galaxy!;
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        string at = w.HoldingsOf(foe.Id).First(h => h.IsPlanet).SystemId;
        var far = g.Systems.Keys.Where(s => g.Hops(s, at) >= 3).OrderBy(s => s, StringComparer.Ordinal).First();
        var theirs = Hulls(w, foe.Id, 10, at);
        w.Intel[theirs.Id] = new FleetIntel { FleetId = theirs.Id, SystemId = at, Strength = 10, Confidence = 100, TurnObserved = w.Turn };
        // Moved from 10 hulls of ours to 18: the staff's chance is now the rounds' reckoning (FleetSystem.ChanceOf), which is steep, and
        // ten against ten at their own world is at its floor already, where the voyage has nothing left to take; eighteen is in the open middle
        var mine = Hulls(w, house.Id, 18, at);
        int there = tc.Fleets.OddsAt(w, house.Id, new[] { mine }, at)!.Chance;
        mine.SystemId = far;
        int sailing = tc.Fleets.OddsAt(w, house.Id, new[] { mine }, at)!.Chance;
        Assert.True(sailing < there, $"{sailing} after the voyage, {there} already there");
    }

    // ---------------- C12: the Reach's own squadron is fed at the capital ----------------

    [Fact]
    public void C12_the_offices_squadron_is_in_supply_at_the_capital()
    {
        var (w, tc, house, _, foe, _) = Start(); var capital = w.Galaxy!.Capital;
        Strip(w, house.Id, foe.Id);
        var squadron = Hulls(w, house.Id, 4, capital, "office_squadron"); squadron.Office = true; squadron.Supply = 50;
        Assert.False(tc.Fleets.InSupply(w, house.Id, capital));
        Assert.True(tc.Fleets.Fed(w, squadron, capital));
        Assert.Contains("the capital feeds the Reach's own squadron", tc.Fleets.SupplySays(w, squadron, capital));
        var own = Hulls(w, house.Id, 4, capital, "own_squadron");
        Assert.False(tc.Fleets.Fed(w, own, capital));   // a house's own fleet is fed by the house's worlds, as ever
    }

    // ---------------- C13: a war with nothing in it ends, and a broken peace is said ----------------

    [Fact]
    public void C13_a_war_with_a_house_that_has_no_world_and_no_hull_ends()
    {
        var (w, tc, house, _, foe, _) = Start();
        var other = w.Houses.Values.Where(h => h.Id != house.Id && h.Id != foe.Id && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any()).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        tc.Fleets.DeclareWar(w, other.Id, foe.Id); tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        Strip(w, foe.Id, other.Id);
        Assert.True(FleetSystem.Spent(w, foe.Id)); Assert.False(FleetSystem.Spent(w, house.Id));
        tc.Fleets.Tick(w);
        Assert.False(w.AtWar(other.Id, foe.Id)); Assert.False(w.AtWar(house.Id, foe.Id));
        Assert.Contains(w.History, h => h.Text == $"The war between {other.Name} and {foe.Name} was over: {foe.Name} had no world and no hull left to fight it with.");
        Assert.Contains(w.NewsNow(), n => n.Text.StartsWith($"The war between {house.Name} and {foe.Name} is over"));
    }

    [Fact]
    public void C13_a_war_declared_on_you_the_year_of_a_peace_says_the_peace_is_broken()
    {
        var (w, tc, house, _, foe, _) = Start(); w.Turn = 3;
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        Assert.DoesNotContain(w.NewsNow(), n => n.Text.Contains("breaks the peace"));
        tc.Fleets.MakePeace(w, foe.Id, house.Id, terms: false);
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        Assert.Contains(w.NewsNow(), n => n.Text.Contains("has declared war on your house") && n.Text.Contains($"It breaks the peace made in year {w.Turn}."));
        Assert.NotNull(FleetSystem.PeaceBroken(w, w.Wars.Single(x => x.Between(foe.Id, house.Id))));
    }

    // ---------------- C15: a house that paid for the peace does not think the better of the victor ----------------

    [Fact]
    public void C15_a_house_that_pays_tribute_at_the_peace_thinks_the_worse_of_the_one_who_took_it()
    {
        var (w, tc, house, me, foe, ctx) = Start(); var rules = Content.Fleets;
        Hulls(w, house.Id, 10, w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId); Hulls(w, foe.Id, 4, w.HoldingsOf(foe.Id).First(h => h.IsPlanet).SystemId);
        var war = new War { HouseA = house.Id, HouseB = foe.Id, Since = w.Turn }; w.Wars.Add(war); war.AddScore(house.Id, 4); foe.Treasury.Credits = 5000;
        var head = Economy.HeadOf(w, foe)!; int before = w.GetRelationship(head.Id, me.Id)?.Disposition ?? 0;
        Fill(ctx, me); var cmd = new SueForPeaceCommand(me.Id, foe.Id, rules, HousePeace.Tribute); Assert.True(cmd.CanExecute(ctx)); cmd.Execute(ctx);
        Assert.False(w.AtWar(house.Id, foe.Id));
        Assert.True((w.GetRelationship(head.Id, me.Id)?.Disposition ?? 0) < before);
    }

    // ---------------- C16: a command given is a request answered ----------------

    [Fact]
    public void C16_one_given_the_command_they_asked_for_is_not_granted_it_again()
    {
        var (w, _, house, me, _, ctx) = Start();
        var fleet = Hulls(w, house.Id, 4, w.HoldingsOf(house.Id).First(h => h.IsPlanet).SystemId, "asked");
        var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= DynastySystem.AgeOfMajority && w.Fleets.Values.All(f => f.AdmiralId != c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        kin.Pursuit = new Pursuit { Goal = "command_a_fleet", Request = AmbitionSystem.Command, RequestArg = fleet.Id, RequestSince = w.Turn }; kin.Flags.Add(AmbitionSystem.AskingChar);
        Fill(ctx, me); var give = new AssignAdmiralCommand(me.Id, fleet.Id, kin.Id); Assert.Null(give.Refusal(ctx)); give.Execute(ctx);
        Assert.Equal(kin.Id, fleet.AdmiralId);
        Assert.Equal("", kin.Pursuit.Request);
        Assert.DoesNotContain(AmbitionSystem.AskingChar, kin.Flags);
    }

    // ---------------- C17: one year for what happens as the year turns ----------------

    [Fact]
    public void C17_what_happens_as_the_year_turns_is_written_under_the_year_that_ended()
    {
        var (w, tc, house, _, foe, _) = Start();
        w.Turn = 5; w.Log("before"); Assert.Equal(5, w.History[^1].Turn);
        w.Turning = true; w.Log("turning"); Assert.Equal(4, w.History[^1].Turn); Assert.Equal(4, w.YearOfRecord);
        Assert.Equal(4, new BattleRecord { Turn = 5 }.Year);
        Assert.Equal(4, new WarYear { Turn = 5 }.Year);
        tc.Fleets.DeclareWar(w, foe.Id, house.Id); tc.Fleets.MakePeace(w, foe.Id, house.Id, terms: false);
        var ended = w.PastWars.Last(x => x.Between(foe.Id, house.Id));
        Assert.True(ended.EndedAtTurn); Assert.Equal(4, ended.EndedYear);
        w.Turning = false; w.Log("after"); Assert.Equal(5, w.History[^1].Turn);
    }

    // ---------------- C18: the ambition's step leads to the list it names, or says why not ----------------

    [Fact]
    public void C18_the_aim_of_a_command_opens_the_admirals_list_or_says_what_bars_it()
    {
        var (w, _, _, me, _, _) = Start();
        me.Ambition = "command_a_fleet"; foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == me.Id)) f.AdmiralId = "";
        var aim = OwnAim.For(w, me)!;
        Assert.Equal("military:admiral", aim.Target); Assert.Contains("your own name is on the list", aim.Next);
        w.WorldCounters[ChargeSystem.CourtBarKey(me.Id)] = w.Turn + 3;
        aim = OwnAim.For(w, me)!;
        Assert.Equal("military", aim.Target); Assert.StartsWith("No command can be yours for now: a court had you lay a command down", aim.Next);
    }
}
