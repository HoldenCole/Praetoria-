using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest's people, the house and its story (docs/PERSONA_PLAYTEST.md, D1 to D13): each fix read from the world
/// as it stands, not from the one sentence that showed it.</summary>
public class PersonaPeopleDTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static TurnController Start(string scenario, ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed);
        var tc = new TurnController(w, Content);
        tc.BeginTurn();
        return tc;
    }
    private static Character Kin(World w, Character me) =>
        w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Id != me.Id).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).First();
    private static Character Stranger(World w, Character me) =>
        w.LivingCharacters().Where(c => c.HouseId != me.HouseId && c.Age >= 18 && !World.Outsider(c.HouseId)).OrderBy(c => c.Id, StringComparer.Ordinal).First();

    // ---------------- D1: what the dead asked is asked no longer ----------------

    [Fact]
    public void D1_a_petition_and_a_suit_close_the_day_the_one_they_concern_dies()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var asker = Stranger(w, me);
        house.Petitions.Add(new Petition { PersonId = asker.Id, As = HouseholdSystem.Companion, Since = w.Turn });
        var kin = Kin(w, me);
        w.Courtships.Add(new Courtship { Id = "court_d1", SuitorId = asker.Id, TargetId = kin.Id, Incoming = true, Since = w.Turn, Favour = 30, Consent = 100 });
        Assert.Contains(Questions.Of(tc, Content), q => q.Key == Questions.Door + ":" + asker.Id);

        DynastySystem.Die(w, asker.Id);

        Assert.DoesNotContain(house.Petitions, pe => pe.PersonId == asker.Id);
        Assert.DoesNotContain(w.Courtships, c => c.Id == "court_d1");
        var asked = Questions.Of(tc, Content);
        Assert.DoesNotContain(asked, q => q.Key == Questions.Door + ":" + asker.Id);
        Assert.DoesNotContain(asked, q => q.Key == Questions.Suitor + ":court_d1");
    }

    // ---------------- D2: the last world lost is told in the year it falls ----------------

    [Fact]
    public void D2_the_last_world_lost_comes_as_the_year_opens_in_which_it_fell_and_once()
    {
        var tc = Start("the_fallen_house"); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        tc.EndTurn();
        Assert.True(Goals.WorldsHeld(w, house.Id) > 0);
        // lost as the next year opens (where the fleets take worlds): the report is in that year's reports, drawn first
        var other = w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id));
        var lost = w.HoldingsOf(house.Id).First(h => h.IsPlanet);
        foreach (var h in w.HoldingsOf(house.Id).ToList()) { h.FormerOwnerId = house.Id; h.OwnerId = other.Id; }
        var reports = tc.BeginTurn();
        Assert.Equal(w.Turn, w.Counter("mark:" + FallenHouse.Flag));
        Assert.Contains(reports, b => b.Fired.Def.Id == "the_last_world_lost");
        Assert.False(FallenHouse.Untold(w));
        // the loss is in the head's life, with the world's name
        Assert.Contains(me.Life!.Deeds, d => d.Kind == LifeSystem.FallKind && d.Text == $"Lost {lost.Name}, the last world of the house.");
        // and it is not told again the year after
        tc.EndTurn(); var next = tc.BeginTurn();
        Assert.DoesNotContain(next, b => b.Fired.Def.Id == "the_last_world_lost");
    }

    [Fact]
    public void D2_the_last_world_and_the_great_seat_lost_stand_in_front_as_cards()
    {
        Assert.True(YearMoments.LastWorldLost >= YearMoments.CardAt);
        Assert.True(YearMoments.GreatSeatLost >= YearMoments.CardAt);
        Assert.True(YearMoments.GrandchildBorn < YearMoments.CardAt);   // a grandchild's birth is still a notice, not a card
        Assert.True(YearMoments.ChildBorn >= YearMoments.CardAt);       // but a child of your own is a card (the persona round: the heir born unannounced)
        Assert.True(Content.Events.Single(e => e.Id == "the_last_world_lost").Moment);
    }

    // ---------------- D3: restored and great are read from the house as it stands ----------------

    [Fact]
    public void D3_a_house_with_no_world_is_not_rich_again_however_its_worth_is_reckoned()
    {
        var tc = Start("the_fallen_house"); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        me.Ambition = "restore_house_fortunes"; house.Wealth = AmbitionSystem.RestoredBar(w) * 2; house.Debt = 0; house.Treasury.Credits = 100;
        Assert.True(OwnAim.For(w, me)!.Had);
        var other = w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id));
        foreach (var h in w.HoldingsOf(house.Id).ToList()) h.OwnerId = other.Id;
        var aim = OwnAim.For(w, me)!;
        Assert.False(aim.Had); Assert.True(aim.Progress < 100); Assert.Contains("holds no world", aim.Stands);
        Assert.False(Goals.Own(w, me, w.Start)!.Done);
    }

    [Fact]
    public void D3_the_head_of_a_house_that_holds_no_world_is_not_called_the_Great()
    {
        var tc = Start("the_fallen_house"); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        me.NatureTraits.Clear(); me.Age = 50; me.Life = new Life();
        for (int i = 0; i < 14; i++) me.Life.Deeds.Add(new Deed { Turn = 1, Age = 40, Kind = "mastery", Text = "Mastered something." });
        Assert.True(LifeSystem.Renown(me) >= 70);
        Assert.Equal("the Great", LifeSystem.Epithet(me, w));
        var other = w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id));
        foreach (var h in w.HoldingsOf(house.Id).ToList()) h.OwnerId = other.Id;
        Assert.NotEqual("the Great", LifeSystem.Epithet(me, w));
    }

    // ---------------- D4: an old name fallen low is not a parvenu ----------------

    [Fact]
    public void D4_an_old_house_looked_down_on_is_not_marked_parvenu_but_a_new_one_is()
    {
        var tc = Start("the_fallen_house"); var w = tc.World; var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        Assert.Equal("old", house.Origin);
        house.Legitimacy = 0; w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id)).Legitimacy = 90;
        var dyn = new DynastySystem { Content = Content };
        dyn.Tick(w, TestContent.Rng(5));
        Assert.DoesNotContain(DynastySystem.ParvenuFlag, me.Flags);
        house.Origin = "new"; house.Legitimacy = 0;
        dyn.Tick(w, TestContent.Rng(6));
        Assert.Contains(DynastySystem.ParvenuFlag, me.Flags);
    }

    // ---------------- D5: confirming the law's heir is not naming one over it ----------------

    [Fact]
    public void D5_naming_the_laws_own_heir_raises_no_report_of_an_heir_named_over_the_law()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        var lawful = DynastySystem.FindHeir(w, me)!;
        AmbitionSystem.NameHeir(w, me, lawful);
        Assert.Equal(lawful.Id, w.House(me.HouseId)!.NamedHeirId);
        Assert.False(w.HasFlag(AmbitionSystem.HeirNamedFlag));
        var other = AmbitionSystem.HeirChoices(w, me).Where(x => x.No == null && x.Who.Id != lawful.Id).Select(x => x.Who).FirstOrDefault();
        if (other == null) Assert.Fail("no other");
        AmbitionSystem.NameHeir(w, me, other);
        Assert.True(w.HasFlag(AmbitionSystem.HeirNamedFlag));
    }

    // ---------------- D6: what is had is said as had ----------------

    [Fact]
    public void D6_an_ambition_won_is_said_as_won_in_the_aim()
    {
        var tc = Start("the_risen_officer"); var w = tc.World; var me = w.Protagonist!;
        me.Ambition = "command_a_fleet";
        var fleet = w.Fleets.Values.FirstOrDefault(f => f.OwnerId == me.HouseId) ?? w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal).First();
        fleet.AdmiralId = me.Id; fleet.Ships.Clear(); fleet.Strength = OwnAim.SquadronAt; w.WorldCounters[LadderSystem.SquadronYearsKey(me.Id)] = OwnAim.CommandYears;   // a squadron, not one frigate (round 2, B-20), and two years at its head
        var own = Goals.Own(w, me, w.Start)!;
        Assert.True(own.Done);
        Assert.Equal("For yourself: you command a fleet of your own", own.Text);
    }

    // ---------------- D7: health no better than the age allows ----------------

    [Fact]
    public void D7_a_birthday_lowers_health_to_what_the_new_age_allows()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var kin = Kin(w, w.Protagonist!);
        kin.Age = 46; kin.Health = LifeSystem.Cap(46);
        new DynastySystem { Content = Content }.Tick(w, TestContent.Rng(3));
        if (!kin.Alive) Assert.Fail("dead");
        Assert.Equal(47, kin.Age);
        Assert.True(kin.Health <= LifeSystem.Cap(47), $"{kin.Health} above {LifeSystem.Cap(47)}");
    }

    // ---------------- D8: the in-laws are another house ----------------

    [Fact]
    public void D8_the_in_laws_ask_only_where_the_spouses_family_is_another_house()
    {
        var def = Content.Events.Single(e => e.Id == "the_in_laws_ask_a_favour");
        Assert.Contains(def.Roles, r => r.Name == "in_law");
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        var spouse = DynastySystem.Spouse(w, me);
        if (spouse == null) Assert.Fail("no spouse");
        // a spouse of the player's own house, born to no other: there are no in-laws to lend to
        spouse.HouseId = me.HouseId; spouse.BornHouseId = "";
        CourtshipSystem.Tick(w);
        Assert.DoesNotContain(w.Characters.Values, c => c.Flags.Contains(CourtshipSystem.InLawChar));
        w.Turn = Math.Max(w.Turn, 5); w.House(me.HouseId)!.Treasury.Credits = 1000;
        var engine = new Praetoria.Core.Events.EventEngine(Content, TestContent.Rng(2));
        Assert.DoesNotContain(engine.GatherEligible(w), e => e.def.Id == def.Id);
        // born to another house, with a head of its own: the in-laws are that house, and they may ask
        var family = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        spouse.BornHouseId = family.Id;
        CourtshipSystem.Tick(w);
        var asks = engine.GatherEligible(w).Where(e => e.def.Id == def.Id).ToList();
        Assert.NotEmpty(asks);
        Assert.All(asks, e => Assert.Equal(family.Id, w.Char(e.binding.Resolve("in_law"))!.HouseId));
    }

    // ---------------- D10: the record in order, and the big deeds in it ----------------

    [Fact]
    public void D10_deeds_are_newest_first_by_year_then_by_age()
    {
        var life = new Life();
        life.Deeds.Add(new Deed { Turn = 5, Age = 36, Kind = "rank", Text = "a" });
        life.Deeds.Add(new Deed { Turn = 5, Age = 37, Kind = "rank", Text = "b" });
        life.Deeds.Add(new Deed { Turn = 4, Age = 36, Kind = "rank", Text = "c" });
        life.Deeds.Add(new Deed { Turn = 5, Age = 37, Kind = "rank", Text = "d" });
        Assert.Equal(new[] { "d", "b", "a", "c" }, LifeSystem.Newest(life).Select(d => d.Text));
    }

    [Fact]
    public void D10_a_full_record_keeps_a_fall_and_a_killing_before_small_things()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!; me.Life = new Life();
        LifeSystem.Note(w, me, LifeSystem.FallKind, "Lost a world.");
        LifeSystem.Note(w, me, LifeSystem.BloodKind, "Had someone killed.");
        for (int i = 0; i < LifeSystem.MaxDeeds + 5; i++) LifeSystem.Note(w, me, "rank", "Rose.");
        Assert.Contains(me.Life.Deeds, d => d.Kind == LifeSystem.FallKind);
        Assert.Contains(me.Life.Deeds, d => d.Kind == LifeSystem.BloodKind);
    }

    [Fact]
    public void D10_a_killing_the_head_arranged_is_a_deed_and_not_an_enemy_outlived()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
            var target = Stranger(w, me); me.Life = new Life(); me.Life.Enemies[target.Id] = w.Turn - 20;
            me.Skills["intrigue"] = 9; w.PoolsFor(me.Id).Agents = 10;
            var ctx = new CommandContext(w, new SplitMix64Rng(seed));
            var cmd = new AssassinateCommand(me.Id, target.Id);
            Assert.True(cmd.CanExecute(ctx));
            cmd.Execute(ctx);
            if (target.Alive) continue;
            Assert.Contains(me.Life.Deeds, d => d.Kind == LifeSystem.BloodKind && d.Text.StartsWith($"Had {target.Name}", StringComparison.Ordinal));
            Assert.DoesNotContain(me.Life.Deeds, d => d.Text.StartsWith("Outlived", StringComparison.Ordinal));
            Assert.False(w.HasFlag(LifeSystem.EnemyDiedFlag));
            return;
        }
        Assert.Fail("no seed in forty carried the knife home");
    }

    // ---------------- D13: a refused suitor does not ask again soon, and says so when he does ----------------

    [Fact]
    public void D13_a_refused_suitor_waits_ten_years_and_then_says_he_asked_before()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        w.Courtships.Clear();
        var kin = Kin(w, me); var suitor = Stranger(w, me);
        Assert.True(CourtshipSystem.Intercept(w, suitor, kin));
        var suit = Assert.Single(w.Courtships, c => c.Incoming && c.TargetId == kin.Id);
        CourtshipSystem.RefuseSuit(w, suit);
        Assert.True(CourtshipSystem.Intercept(w, suitor, kin));   // turned away: he does not ask again so soon
        Assert.DoesNotContain(w.Courtships, c => c.Incoming && c.TargetId == kin.Id);
        w.Turn += CourtshipSystem.RefusedYears;
        Assert.True(CourtshipSystem.Intercept(w, suitor, kin));
        Assert.Single(w.Courtships, c => c.Incoming && c.TargetId == kin.Id && c.SuitorId == suitor.Id);
        Assert.Contains("asked again", w.History.Last().Text);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Suitor);
        Assert.Contains("asked once before", q.Body);
    }
}
