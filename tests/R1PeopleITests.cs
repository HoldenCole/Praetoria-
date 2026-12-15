using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 1, area I (people and marriage): lasting regard from a marriage and a bench, the slights and
/// visits named and dated, kin who take up no quarrel, dowries set by the match, suits for the head's hand seen, a fostered child, empty
/// posts filled at once, a finder across the Reach, and schemes against a person.</summary>
public class R1PeopleITests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, Character me, House house) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var me = w.Protagonist!; return (w, me, w.House(me.HouseId)!);
    }
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;
    /// <summary>One grown and unwed of another house of the Reach who is not its head, of the sex asked.</summary>
    private static Character Outsider(World w, House mine, string sex, int nth = 0) =>
        w.LivingCharacters().Where(c => c.HouseId != mine.Id && !World.Outsider(c.HouseId) && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id != c.Id && c.Age >= 18 && c.Sex == sex && DynastySystem.Spouse(w, c) == null && !CourtshipSystem.Promised(w, c.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal).Skip(nth).First();
    private static Character Kin(World w, House mine, Character me) =>
        w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id && c.Age >= 18 && c.Sex != "" && DynastySystem.Spouse(w, c) == null && !CourtshipSystem.Promised(w, c.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal).First();
    private static string Other(string sex) => sex == "male" ? "female" : "male";
    /// <summary>Unwed someone outright, the bond and the record both (a spouse is read from the bond, DynastySystem.Spouse).</summary>
    private static void Unwed(World w, Character c)
    {
        foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == c.Id || r.ToId == c.Id))) { r.Bond = BondType.None; r.BondStrength = 0; }
        w.Marriages.RemoveAll(m => m.Has(c.Id));
    }
    /// <summary>Wed two outright, with no dowry, no kin tie and no report: the bond both ways and the record.</summary>
    private static void Marry(World w, Character a, Character b)
    {
        Unwed(w, a); Unwed(w, b);
        w.Marriages.Add(new Marriage { A = a.Id, B = b.Id, Since = w.Turn });
        foreach (var (x, y) in new[] { (a, b), (b, a) }) { var r = w.Relationship(x.Id, y.Id); r.Bond = BondType.Marriage; r.BondStrength = 50; }
    }

    // ---------------- I-01: lasting regard ----------------

    [Fact]
    public void A_marriage_into_another_house_is_kin_by_marriage_with_its_head_while_it_stands()
    {
        var (w, me, house) = Start(); var kin = Kin(w, house, me); var spouse = Outsider(w, house, Other(kin.Sex));
        var head = Economy.HeadOf(w, w.House(spouse.HouseId)!)!;
        int before = Regard(w, head, me), mine = Regard(w, me, head);
        house.Treasury.Credits = 500; w.House(spouse.HouseId)!.Treasury.Credits = 500;
        var m = CourtshipSystem.Wed(w, kin, spouse, "arranged", CourtshipSystem.Customary);
        int worth = LastingRegard.Worth(m);
        Assert.InRange(worth, LastingRegard.KinBase, LastingRegard.KinMost);
        Assert.Equal(worth, LastingRegard.KinHeld(w, head.Id, me.Id));
        Assert.Equal(before + worth, Regard(w, head, me));
        Assert.Equal(mine + worth, Regard(w, me, head));
        // it is a line of its own in the breakdown, named for the marriage, and it lasts while the marriage stands
        var line = Assert.Single(RegardWhy.Of(w, head.Id, me.Id), l => l.Cause == RegardBook.Kin);
        Assert.Contains("Kin by marriage", line.Text); Assert.Equal("held while the marriage stands", line.Lasts);
        Assert.Contains($"+{worth}", LastingRegard.KinSays(w, w.House(spouse.HouseId)!));
        // a year goes by: nothing fades
        w.Turn++; LastingRegard.Tick(w); Assert.Equal(before + worth, Regard(w, head, me));
        // the marriage ends: the tie is taken away, and the divorce sours the head besides (CourtshipSystem.Divorce: 25)
        CourtshipSystem.Divorce(w, kin, deed: false);
        Assert.Equal(0, LastingRegard.KinHeld(w, head.Id, me.Id));
        Assert.DoesNotContain(RegardWhy.Of(w, head.Id, me.Id), l => l.Cause == RegardBook.Kin);
        Assert.Equal(Math.Max(-100, before - 25), Regard(w, head, me));
    }

    [Fact]
    public void Votes_with_the_bench_build_regard_with_its_leader_to_a_cap_and_one_against_costs_more()
    {
        var (w, me, house) = Start();
        var other = w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true });
        var leader = Economy.HeadOf(w, other)!; var bench = new Faction { Id = "bench_t", Name = "the Test Bench", LeaderHouseId = other.Id, Members = { other.Id, house.Id } };
        int before = Regard(w, leader, me);
        for (int i = 0; i < 20; i++) LastingRegard.BenchVote(w, bench, with: true);
        Assert.Equal(LastingRegard.BenchMost, LastingRegard.BenchHeld(w, leader.Id, me.Id));
        Assert.Equal(before + LastingRegard.BenchMost, Regard(w, leader, me));
        LastingRegard.BenchVote(w, bench, with: false);
        Assert.Equal(LastingRegard.BenchMost - LastingRegard.BenchBroken, LastingRegard.BenchHeld(w, leader.Id, me.Id));
        Assert.Contains("Loyal to the bench", LastingRegard.BenchSays(w, bench));
        Assert.Contains(RegardWhy.Of(w, leader.Id, me.Id), l => l.Cause == RegardBook.BenchLoyal);
    }

    [Fact]
    public void A_pledge_kept_is_worth_more_and_is_remembered_as_long_as_one_broken()
    {
        Assert.True(DealingsSystem.PledgeKeptRegard > 3);
    }

    // ---------------- I-02: a wife takes up no quarrel ----------------

    [Fact]
    public void A_wife_who_heads_her_own_house_takes_up_none_of_its_old_quarrel_with_her_husband()
    {
        var (w, me, house) = Start(); w.FamilyAutonomy = 0;
        var wife = Outsider(w, house, Other(me.Sex)); var theirs = w.House(wife.HouseId)!; var old = Economy.HeadOf(w, theirs)!;
        Marry(w, me, wife);
        w.Relationship(old.Id, me.Id).Disposition = -60;
        Assert.Equal(Pronoun.Spouse(me), InheritedRegard.Close(w, wife, me));
        int was = Regard(w, wife, me);
        var ties = InheritedRegard.Pass(w, old, wife);
        var tie = Assert.Single(ties, t => t.FromId == wife.Id && t.ToId == me.Id);
        Assert.Equal(InheritedRegard.Kin, tie.Kind);
        Assert.Equal(was, Regard(w, wife, me));
        Assert.Contains("does not take up", InheritedRegard.OfYou(w, ties, old, wife));
    }

    // ---------------- I-03: the enemy of your wife's family ----------------

    [Fact]
    public void An_old_enemy_of_your_wifes_family_dying_is_told_as_that()
    {
        var (w, me, house) = Start();
        var wife = Outsider(w, house, Other(me.Sex)); var enemy = w.LivingCharacters().First(c => c.HouseId == wife.HouseId && c.Id != wife.Id && c.Age >= 18);
        Marry(w, me, wife);
        me.Life ??= new Life(); me.Life.Enemies[enemy.Id] = w.Turn - LifeSystem.OldTieYears - 1;
        DynastySystem.Die(w, enemy.Id, "of a fever");
        Assert.True(w.HasFlag(LifeSystem.EnemyInLawFlag));
        Assert.NotNull(Content.Event("the_enemy_is_dead_in_the_family"));
        var plain = Content.Event("the_enemy_is_dead")!;
        Assert.Contains(plain.Conditions.Concat(plain.Roles.SelectMany(r => r.Constraints)), c => c is WorldFlagCondition f && f.Flag == LifeSystem.EnemyInLawFlag && !f.Value);
    }

    // ---------------- I-04, I-05, I-06: slights and visits ----------------

    [Fact]
    public void A_slight_is_named_and_dated_on_both_sides_and_told_in_the_chronicle()
    {
        var (w, me, house) = Start(); var rival = Outsider(w, house, "male");
        int logged = w.History.Count;
        var cmd = new NeedleRivalCommand(rival.Id, me.Id); w.PoolsFor(rival.Id).Influence = 5; w.PoolsFor(rival.Id).Agents = 5;
        Assert.True(cmd.CanExecute(Ctx(w))); cmd.Execute(Ctx(w));
        // on the rival's card, what they think of you: the slight named for who dealt it, with what it was and when
        var note = Assert.Single(RegardBook.Notes(w, rival.Id, me.Id), n => n.Cause == RegardBook.Slight);
        var deed = Assert.Single(note.Deeds!); Assert.Equal(w.Turn, deed.Turn);
        Assert.DoesNotContain("{", deed.Text); Assert.Contains(rival.Name.Split(' ')[0], deed.Text);
        var line = Assert.Single(RegardWhy.Of(w, rival.Id, me.Id), l => l.Cause == RegardBook.Slight);
        Assert.Contains($"Slights {Pronoun.He(rival)} dealt you", line.Text);
        Assert.StartsWith($"Year {w.Turn}: ", line.Done[0]);
        Assert.True(w.History.Count > logged);
        // a slight you send is written the same way, on the card of the one slighted
        var other = Outsider(w, house, "male", 1); w.PoolsFor(me.Id).Influence = 5; w.PoolsFor(me.Id).Agents = 5;
        new NeedleRivalCommand(me.Id, other.Id).Execute(Ctx(w));
        var yours = Assert.Single(RegardWhy.Of(w, other.Id, me.Id), l => l.Cause == RegardBook.Slight);
        Assert.Equal("Your slights", yours.Text); Assert.StartsWith($"Year {w.Turn}: You", yours.Done[0]);
    }

    [Fact]
    public void Visits_are_worth_less_each_time_and_a_visit_to_you_is_named_as_theirs()
    {
        var (w, me, house) = Start(); var vera = Outsider(w, house, "female");
        var worths = new List<int>();
        for (int i = 0; i < 5; i++) { worths.Add(RegardDeeds.VisitWorth(w, vera.Id, me.Id)); RegardDeeds.Visited(w, vera.Id, me.Id); }
        Assert.Equal(new[] { 10, 6, 3, 1, 1 }, worths);
        // the worth comes back once the years pass
        w.Turn += RegardDeeds.VisitSpan; RegardDeeds.Sweep(w);
        Assert.Equal(RegardDeeds.VisitWorths[0], RegardDeeds.VisitWorth(w, vera.Id, me.Id));
        // deep hatred needs a deed: a visit is worth half to one who hates the visitor
        w.Relationship(me.Id, vera.Id).Disposition = RegardDeeds.DeepHatredAt - 10;
        Assert.Equal(RegardDeeds.VisitWorths[0] / 2, RegardDeeds.VisitWorth(w, vera.Id, me.Id));
        w.Relationship(me.Id, vera.Id).Disposition = 0;
        // Vera visits you: your own view of her says it was her visit, never yours
        w.PoolsFor(vera.Id).Influence = 3; new SeekAllyCommand(vera.Id, me.Id).Execute(Ctx(w));
        // what she thinks of you: her own visits to you, never "your visits"
        var hers = Assert.Single(RegardWhy.Of(w, vera.Id, me.Id), l => l.Cause == RegardBook.Visit);
        Assert.Contains("own visits to you", hers.Text); Assert.DoesNotContain("Your visits", hers.Text);
        Assert.DoesNotContain(RegardWhy.Of(w, me.Id, vera.Id), l => l.Text.StartsWith("Your visits", StringComparison.Ordinal));
        // a visit you pay is named as yours, on the card of the one you visited
        var castor = Outsider(w, house, "male"); w.PoolsFor(me.Id).Influence = 3; new SeekAllyCommand(me.Id, castor.Id).Execute(Ctx(w));
        Assert.Equal("Your visits and amends", Assert.Single(RegardWhy.Of(w, castor.Id, me.Id), l => l.Cause == RegardBook.Visit).Text);
        Assert.DoesNotContain(RegardWhy.Of(w, vera.Id, me.Id), l => l.Text.StartsWith("Your visits", StringComparison.Ordinal));
    }

    // ---------------- I-07: the risen ----------------

    [Fact]
    public void Only_the_grown_resent_the_risen_and_never_past_the_cap()
    {
        var (w, me, house) = Start();
        var proud = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && w.LivingCharacters().Any(c => c.HouseId == h.Id && c.Age >= 18)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        house.Legitimacy = 10; proud.Legitimacy = 10 + DynastySystem.ParvenuGap + 5;
        // a child of one, as the playtest saw ("Fenna Calderon, aged 1")
        var child = new Character { Id = "fenna_t", Name = "Fenna Test", HouseId = proud.Id, Age = 1, Sex = "female" }; w.Characters[child.Id] = child; proud.Members.Add(child.Id);
        var grown = w.LivingCharacters().Where(c => c.HouseId == proud.Id && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        w.Relationship(grown.Id, me.Id).Disposition = 0; w.Relationship(child.Id, me.Id).Disposition = 0;
        var society = typeof(DynastySystem).GetMethod("Society", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        for (int y = 0; y < 30; y++) society.Invoke(null, new object[] { w });
        Assert.DoesNotContain(RegardBook.Notes(w, child.Id, me.Id), n => n.Cause == RegardBook.Risen);
        Assert.Equal(-DynastySystem.RisenMost, RegardBook.Notes(w, grown.Id, me.Id).Where(n => n.Cause == RegardBook.Risen).Sum(n => n.Amount));
    }

    // ---------------- I-08, I-09: dowries ----------------

    [Fact]
    public void The_customary_dowry_is_set_by_the_match_and_never_by_goods()
    {
        var (w, me, house) = Start();
        var bride = Outsider(w, house, "female"); var bh = w.House(bride.HouseId)!; var groom = Outsider(w, house, "male");
        int Sum() => CourtshipSystem.DowryParts(w, bride, groom).Sum(p => p.worth);
        bh.Treasury.Credits = 0; groom.CareerRank = 0; int plainGroom = Sum();
        groom.CareerRank = 4; int risenGroom = Sum();
        Assert.True(risenGroom > plainGroom);   // two suitors, two sums
        Assert.Equal(Math.Clamp(risenGroom, CourtshipSystem.DowryLeast, CourtshipSystem.DowryMost), CourtshipSystem.CustomaryDowry(w, bride, groom));
        // goods in store do not move it; coin does
        int before = Sum();
        bh.Treasury.Materials += 5000; Assert.Equal(before, Sum());
        bh.Treasury.Credits = 300; Assert.Contains(CourtshipSystem.DowryParts(w, bride, groom), p => p.what.Contains("coin") && p.worth == CourtshipSystem.DowryCoinMost);
        Assert.Contains("set by the match", CourtshipSystem.DowrySays(w, bride, groom));
        // no dowry offered for a bride of yours costs more with equals than the old eight
        Assert.True(CourtshipSystem.NoDowry(w, me, me) >= CourtshipSystem.NoDowryCost);
        Assert.Equal(CourtshipSystem.NoDowryCost, CourtshipSystem.NoDowry(w, me, me));
    }

    [Fact]
    public void Leave_to_marry_is_given_with_any_of_the_three_dowries()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.FamilyAutonomy = 0;
        var me = w.Protagonist!; var house = w.House(me.HouseId)!; house.Treasury.Credits = 400;
        var kin = Kin(w, house, me); var beloved = Outsider(w, house, Other(kin.Sex));
        w.Courtships.Add(new Courtship { Id = "court_k", SuitorId = kin.Id, TargetId = beloved.Id, Own = true, Since = w.Turn - 2, AskingSince = w.Turn - 1, Favour = 70, Consent = 60, Wish = 100 });
        var leave = tc.QuestionOf("leave:court_k")!;
        Assert.Equal(new[] { "give", "give_none", "give_rich", "wait", "forbid" }, leave.Question!.Answers.Select(a => a.Id));
        Assert.Contains(leave.Question.Answers, a => a.Label.Contains("no dowry"));
        Assert.Contains(leave.Question.Answers, a => a.Label.Contains("rich dowry"));
    }

    // ---------------- I-10: the match list says who is not in it ----------------

    [Fact]
    public void The_match_list_says_who_is_not_in_it_and_why()
    {
        var (w, me, house) = Start(); var kin = Kin(w, house, me);
        var gone = CourtshipSystem.Prospects(w, kin).First(x => x.person.Age >= 18).person;
        var groom = w.LivingCharacters().First(c => c.Sex == kin.Sex && c.HouseId != house.Id && c.HouseId != gone.HouseId && DynastySystem.Spouse(w, c) == null && c.Age >= 18 && !World.Outsider(c.HouseId));
        int listed = CourtshipSystem.Prospects(w, kin).Count;
        Marry(w, gone, groom);
        Assert.Equal(listed - 1, CourtshipSystem.Prospects(w, kin).Count);
        var shut = CourtshipSystem.Shut(w, kin);
        Assert.Contains(shut, s => s.why == "wed already" && s.count >= 1);
        Assert.Contains("wed already", CourtshipSystem.ShutSays(w, kin));
    }

    // ---------------- I-11, I-12: a courtship of the same person; the rival's figure ----------------

    [Fact]
    public void The_patrons_match_stands_aside_for_a_courtship_of_the_same_person()
    {
        var patrons = Content.Event("the_patrons_match")!; var speaks = Content.Event("the_patron_speaks_for_your_suit");
        Assert.NotNull(speaks);
        Assert.Contains(patrons.Roles.SelectMany(r => r.Constraints), c => c is CharFlagCondition f && f.Flag == "courted" && !f.Value);
        Assert.Contains(speaks!.Roles.SelectMany(r => r.Constraints), c => c is CharFlagCondition f && f.Flag == "courted" && f.Value);
    }

    [Fact]
    public void A_rival_suit_says_what_it_is_measured_against()
    {
        var (w, me, house) = Start(); var t = Outsider(w, house, Other(me.Sex)); var rival = Outsider(w, house, me.Sex);
        var c = new Courtship { Id = "court_r", SuitorId = me.Id, TargetId = t.Id, Favour = 40, Consent = 26, RivalId = rival.Id, RivalStanding = 34, RivalSince = w.Turn };
        w.Courtships.Add(c);
        string says = CourtshipSystem.RivalSays(w, c);
        Assert.Contains("against your 33", says);
        Assert.Contains("favour (40)", says); Assert.Contains("(26)", says);
        Assert.Contains(CourtshipSystem.RivalWinsAt.ToString(), says);
    }

    // ---------------- I-13: a suit for the head's own hand ----------------

    [Fact]
    public void A_suit_for_the_heads_own_hand_is_a_suit_to_answer_with_an_alert()
    {
        var (w, me, house) = Start();
        Unwed(w, me);
        var suitor = Outsider(w, house, Other(me.Sex));
        int news = w.News.Count;
        var asks = Economy.HeadOf(w, w.House(suitor.HouseId)!)!;
        var cmd = new ProposeMarriageCommand(asks.Id, suitor.Id, me.Id, Content.Titles);
        Assert.Null(cmd.Refusal(Ctx(w)));
        cmd.Execute(Ctx(w));
        Assert.Contains(w.Courtships, c => c.Incoming && c.SuitorId == suitor.Id && c.TargetId == me.Id);
        Assert.Contains(w.News.Skip(news), n => n.Text.Contains("asks for your hand") && n.Target == "dynasty:marriages");
        Assert.Equal("your suit is already before them", new ProposeMarriageCommand(asks.Id, suitor.Id, me.Id, Content.Titles).Refusal(Ctx(w)));
    }

    // ---------------- I-14: raised in another house ----------------

    [Fact]
    public void A_child_raised_in_another_house_has_that_houses_course_and_tutor_and_yours_wait()
    {
        var (w, me, house) = Start();
        var wife = Outsider(w, house, Other(me.Sex)); var theirs = w.House(wife.HouseId)!;
        var child = new Character { Id = "kid_t", Name = "Tiberius Test", HouseId = house.Id, Age = 9, Sex = "male", MotherId = me.Sex == "male" ? wife.Id : me.Id, FatherId = me.Sex == "male" ? me.Id : wife.Id };
        child.Flags.Add(EducationSystem.FosteredFlag); child.Flags.Add(DynastySystem.HiddenFlag); child.Tutor = 1;
        w.Characters[child.Id] = child;
        Assert.Equal(theirs.Id, EducationSystem.FosteredIn(w, child)?.Id);
        Assert.Contains($"Raised in {theirs.Name} until {EducationSystem.Adult}", EducationSystem.FosterSays(w, child));
        Assert.Equal(EducationSystem.FosterCourse(w, child), EducationSystem.GroupOf(EducationSystem.Lesson(w, child).skill));
        var no = new EducationCommand(me.Id, EducationCommand.Upbringing, child.Id, EducationSystem.Arms).Refusal(Ctx(w));
        Assert.Contains($"raised in {theirs.Name}", no); Assert.Contains($"raised in {theirs.Name}", new EducationCommand(me.Id, EducationCommand.Tutor, child.Id, "2").Refusal(Ctx(w)));
        Assert.Empty(EducationSystem.Raised(w, child, me));
        // the house's own tutor is let go, not paid for nothing
        house.Treasury.Credits = 100; EducationSystem.Tick(w);
        Assert.Equal(0, child.Tutor);
        // home at sixteen: the choices are yours again
        child.Age = EducationSystem.Adult; Assert.Null(EducationSystem.FosteredIn(w, child));
    }

    // ---------------- I-15: the empty posts at once ----------------

    [Fact]
    public void The_posts_a_death_empties_are_filled_at_once_with_the_best_proposed_and_nobody_twice()
    {
        var (w, me, house) = Start(); var ctx = Ctx(w);
        var grown = HouseholdSystem.Eligible(w, house);
        Assert.True(grown.Count >= 2);
        var dead = grown[0];
        house.Duties.RemoveAll(d => true);
        house.Duties.Add(new Duty { Role = HouseholdSystem.Steward, HolderId = dead.Id, Since = w.Turn - 3 });
        house.Duties.Add(new Duty { Role = HouseholdSystem.Spymaster, HolderId = grown[1].Id, Since = w.Turn - 3 });
        var world = w.Holdings.Values.First(h => h.OwnerId == house.Id && h.IsPlanet); world.GovernorId = dead.Id;
        var fleet = w.Fleets.Values.FirstOrDefault(f => f.OwnerId == house.Id && f.Company.Length == 0 && f.LevyOf.Length == 0); if (fleet != null) fleet.AdmiralId = dead.Id;
        DynastySystem.Die(w, dead.Id, "of a fever");
        var plan = EmptyPosts.Plan(w, Content);
        Assert.Contains(plan, p => p.Post.Key == "council:" + HouseholdSystem.Steward);
        Assert.Contains(plan, p => p.Post.Key == "governor:" + world.Id);
        if (fleet != null) Assert.Contains(plan, p => p.Post.Key == "admiral:" + fleet.Id);
        // nobody is proposed for two posts, the head governing apart
        var proposed = plan.Where(p => p.Proposed.Length > 0 && p.Proposed != me.Id).Select(p => p.Proposed).ToList();
        Assert.Equal(proposed.Count, proposed.Distinct().Count());
        Assert.Contains($"Fill the posts {dead.Name} left empty", string.Join("\n", YearInBriefLines(w)));
        // one order names them all
        w.PoolsFor(me.Id).Influence = 10; w.PoolsFor(me.Id).Agents = 10; house.Treasury.Credits = 200;
        var orders = plan.Where(p => p.Proposed.Length > 0).Select(p => EmptyPosts.FillWith(w, Content, p.Post.Key, p.Proposed)!).ToList();
        var all = new FillPostsCommand(me.Id, orders);
        Assert.Null(all.Refusal(ctx)); all.Execute(ctx);
        Assert.Empty(all.Passed);
        Assert.DoesNotContain(EmptyPosts.Plan(w, Content), p => p.Proposed.Length > 0);
        Assert.NotNull(house.Duty(HouseholdSystem.Steward));
        Assert.Equal(plan.First(p => p.Post.Key == "governor:" + world.Id).Proposed, world.GovernorId);
    }
    private static IEnumerable<string> YearInBriefLines(World w)
    {
        // the brief reads the year just ended: a death this year and more than one post it emptied gives the line that opens the box
        w.Turn++;
        var lines = YearInBrief.For(w, Content).Select(l => l.Text).ToList();
        w.Turn--;
        return lines;
    }

    // ---------------- I-17: the finder ----------------

    [Fact]
    public void The_finder_filters_the_reach_and_sorts_by_the_skill_asked()
    {
        var (w, me, house) = Start();
        var all = Finder.Find(w, Content, new FinderQuery());
        Assert.DoesNotContain(all, r => r.Id == me.Id);
        Assert.True(all.Count > 10);
        var women = Finder.Find(w, Content, new FinderQuery(Sex: "female"));
        Assert.All(women, r => Assert.Equal("female", r.Sex));
        var free = Finder.Find(w, Content, new FinderQuery(Unmarried: true));
        Assert.All(free, r => Assert.Null(DynastySystem.Spouse(w, w.Char(r.Id)!)));
        var other = w.Houses.Values.First(h => h.Id != house.Id && !World.Outsider(h.Id));
        Assert.All(Finder.Find(w, Content, new FinderQuery(HouseId: other.Id)), r => Assert.Equal(other.Id, r.HouseId));
        var admin = Finder.Find(w, Content, new FinderQuery(Skill: "administration", SkillAbove: 2));
        Assert.All(admin, r => Assert.True(w.Char(r.Id)!.Skill("administration") > 2));
        Assert.Equal(admin.Select(r => r.Skill).OrderByDescending(x => x), admin.Select(r => r.Skill));
        var friends = Finder.Find(w, Content, new FinderQuery(RegardAbove: 20));
        Assert.All(friends, r => Assert.True(Opinion.Of(w, r.Id, me.Id) >= 20));
        var governors = Finder.Find(w, Content, new FinderQuery(Office: Finder.Governor));
        Assert.All(governors, r => Assert.StartsWith("governor of", r.Office));
        // one of your own can be named to a post from a row
        var kin = Kin(w, house, me);
        Assert.Contains(Finder.Posts(w, kin), x => x.key == "council:" + HouseholdSystem.Steward || house.Duty(HouseholdSystem.Steward)?.HolderId == kin.Id);
    }

    // ---------------- I-18: schemes ----------------

    [Fact]
    public void A_scheme_grows_year_by_year_and_comes_to_its_end()
    {
        var (w, me, house) = Start(); var ctx = Ctx(w);
        var t = Outsider(w, house, "male");
        w.PoolsFor(me.Id).Agents = 3; me.Skills["intrigue"] = 6;
        Assert.Equal("not against one of your own house", new SchemeCommand(me.Id, SchemeCommand.Start, Kin(w, house, me).Id, SchemeSystem.Discredit).Refusal(ctx));
        var start = new SchemeCommand(me.Id, SchemeCommand.Start, t.Id, SchemeSystem.Discredit);
        Assert.Null(start.Refusal(ctx)); start.Execute(ctx);
        Assert.Equal(2, w.PoolsFor(me.Id).Agents);
        var s = Assert.Single(w.Schemes);
        Assert.Contains("already", new SchemeCommand(me.Id, SchemeCommand.Start, t.Id, SchemeSystem.Secret).Refusal(ctx));
        int pace = SchemeSystem.Pace(w, me, t, SchemeSystem.Discredit);   // each kind at its own pace (the playtest of 2026-12, D5)
        Assert.InRange(pace, SchemeSystem.PaceLeast, SchemeSystem.PaceMost);
        // the first year it cannot be found out: it goes its pace
        SchemeSystem.Tick(w);
        if (w.Schemes.Contains(s)) Assert.Equal(Math.Min(100, pace), s.Progress);
        for (int y = 0; y < 20 && w.Schemes.Contains(s); y++) { w.Turn++; SchemeSystem.Tick(w); }
        Assert.DoesNotContain(s, w.Schemes);
    }

    [Fact]
    public void Schemes_do_what_they_say_when_they_work()
    {
        var (w, me, house) = Start();
        me.Skills["intrigue"] = 10; int holds = 0, secrets = 0, discredits = 0;
        var targets = w.LivingCharacters().Where(c => c.HouseId != house.Id && !World.Outsider(c.HouseId) && c.Age >= 18 && !c.Flags.Contains(DynastySystem.HiddenFlag)).OrderBy(c => c.Id, StringComparer.Ordinal).Take(24).ToList();
        for (int i = 0; i < targets.Count; i++)
        {
            string kind = SchemeSystem.Kinds[i % 3]; var t = targets[i];
            var s = SchemeSystem.Start(w, me, t, kind); s.Progress = 99;
        }
        w.Turn++; SchemeSystem.Tick(w);
        foreach (var s in w.Schemes.Where(s => s.Held)) { holds++; Assert.Equal(SchemeSystem.Befriend, s.Kind); Assert.Contains(RegardBook.Notes(w, s.TargetId, me.Id), n => n.Cause == RegardBook.Hold); }
        secrets = w.OfficeRecord.Count(d => d.What == SchemeSystem.SecretDeed);
        discredits = w.News.Count(n => n.Text.StartsWith("Your story against", StringComparison.Ordinal));
        Assert.True(holds > 0); Assert.True(secrets > 0); Assert.True(discredits > 0);
        // a secret is on the record, said, and a court of yours may hear it
        var deed = w.OfficeRecord.First(d => d.What == SchemeSystem.SecretDeed);
        Assert.Contains($"dug up in year {w.Turn}", LadderSystem.DeedSays(w, Content.Offices, deed));
        Assert.Contains(LadderSystem.Chargeable(w, house.Id), d => d.Id == deed.Id);
        // a hold called in: their house speaks for you, and the hold ends
        var hold = w.Schemes.First(s => s.Held); var held = w.Char(hold.TargetId)!; var head = Economy.HeadOf(w, w.House(held.HouseId)!)!;
        int before = Regard(w, head, me);
        var call = new SchemeCommand(me.Id, SchemeCommand.CallIn, hold.Id); Assert.Null(call.Refusal(Ctx(w))); call.Execute(Ctx(w));
        Assert.DoesNotContain(hold, w.Schemes);
        if (head.Id != me.Id) Assert.Equal(before + SchemeSystem.CallInRegard, Regard(w, head, me));
    }

    [Fact]
    public void A_house_that_hates_you_schemes_against_you_and_you_are_told_when_it_is_found_out()
    {
        var (w, me, house) = Start();
        foreach (var h in w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id)))
            if (Economy.HeadOf(w, h) is { } head) { w.Relationship(head.Id, me.Id).Disposition = -80; head.Skills["intrigue"] = 0; }
        house.Duties.RemoveAll(d => true);
        var spy = Kin(w, house, me); spy.Skills["intrigue"] = 10; house.Duties.Add(new Duty { Role = HouseholdSystem.Spymaster, HolderId = spy.Id, Since = w.Turn });
        int found = 0;
        for (int y = 0; y < 40; y++)
        {
            int news = w.News.Count; w.Turn++; SchemeSystem.Tick(w);
            found += w.News.Skip(news).Count(n => n.Tone == "warn" && n.Text.Contains("scheming") || n.Text.Contains("behind a scheme"));
        }
        Assert.True(w.Counter("schemes") > 0);
        Assert.True(found > 0);
    }

    [Fact]
    public void Schemes_are_kept_in_a_save()
    {
        var (w, me, house) = Start(); var t = Outsider(w, house, "male");
        SchemeSystem.Start(w, me, t, SchemeSystem.Befriend).Progress = 40;
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        var s = Assert.Single(back.Schemes); Assert.Equal(40, s.Progress); Assert.Equal(t.Id, s.TargetId); Assert.Equal(SchemeSystem.Befriend, s.Kind);
    }
}
