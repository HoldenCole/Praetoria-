using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 2, area M (people, family and the household): one dowry figure from offer to chronicle, a kinswoman's
/// standing no and her venture's yield, the steward caught keeping two sets of books, a ward called a ward, heads of house never offered as
/// companions, old age only when old, a cousin's defection told in order, the court tutor shown, a wedding chip that names both, a rival
/// suit dropped once the match is made, regard handed down by the living heir, the start's grievance that lasts, capped chips, a wedding
/// remembered on a round year, court wages on the council's scale, the steward who values goods at their price, and a result's chips that
/// name everyone its text names.</summary>
public class R2PeopleMTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45); w.Protagonist.Health = 100;
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static Character Person(World w, House h, string id, string sex, int age = 30)
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = age, Sex = sex }; w.Characters[c.Id] = c; h.Members.Add(c.Id); return c;
    }
    private static House Other(World w, House mine, int nth = 0) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();

    // ---------------- M-01: one dowry figure ----------------

    [Fact]
    public void A_dowry_is_set_when_the_suit_is_begun_and_paid_as_set_whatever_the_treasury_does_meanwhile()
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine); theirs.Treasury.Credits = 0;
        var groom = Person(w, mine, "groom", "male", 24); var bride = Person(w, theirs, "bride", "female", 22);
        var c = CourtshipSystem.Begin(w, groom, bride, own: true);
        int set = c.DowrySum; Assert.True(set > 0); Assert.Equal(w.Turn, c.DowrySetIn);
        Assert.Equal(CourtshipSystem.CustomaryDowry(w, bride, groom), set);
        // their treasury swells: the reckoning today would ask more (the coin in it is a part), the suit's figure holds
        theirs.Treasury.Credits = 5000; Assert.NotEqual(set, CourtshipSystem.CustomaryDowry(w, bride, groom));
        Assert.Equal(set, CourtshipSystem.DowryAmount(w, c, CourtshipSystem.Customary)); Assert.Equal(set * 2, CourtshipSystem.DowryAmount(w, c, CourtshipSystem.Rich));
        Assert.Contains($"in year {c.DowrySetIn}", CourtshipSystem.DowrySays(w, c)); Assert.Contains(Money.Credits(set), CourtshipSystem.DowrySays(w, c));
        // the wedding pays that figure, and the chronicle says it
        c.Consent = 100; c.Favour = 100; long before = mine.Treasury.Credits;
        Assert.True(CourtshipSystem.Propose(w, c, CourtshipSystem.Customary, ""));
        var m = w.MarriageOf(groom.Id)!; Assert.Equal(set, m.Dowry); Assert.Equal(set, m.DowryAgreed); Assert.Equal(before + set, mine.Treasury.Credits);
        Assert.Contains(w.History, e => e.Text.Contains($"paid a dowry of {Money.Credits(set)}"));
    }

    [Fact]
    public void An_offer_from_a_house_that_cannot_pay_says_what_it_can_raise_and_the_chip_shows_what_will_come()
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine); var suitor = Person(w, theirs, "suitor", "male", 26); var kin = Person(w, mine, "kin", "female", 22);
        Assert.True(CourtshipSystem.Intercept(w, suitor, kin));
        var s = w.Courtships.Single(x => x.SuitorId == suitor.Id && x.TargetId == kin.Id);
        Assert.True(s.Incoming); Assert.True(s.DowrySum > 0);
        // the bride is ours: ours to pay. Give her a purse: half of it goes to her portion, and the offer says so
        kin.Purse = 4; mine.Treasury.Credits = 1000;
        var pay = CourtshipSystem.DowryPays(w, s, CourtshipSystem.Customary);
        Assert.Equal(Math.Min(2, s.DowrySum / 2), pay.Hers); Assert.Equal(s.DowrySum - pay.Hers, pay.Treasury); Assert.False(pay.Short);
        Assert.Contains($"{kin.Name} puts {Money.Show(pay.Hers)} of her own toward it", CourtshipSystem.DowryOffer(w, s, CourtshipSystem.Customary));
        var q = tc.QuestionOf(Questions.Suitor + ":" + s.Id)!.Question!;
        Assert.Contains(CourtshipSystem.DowryOffer(w, s, CourtshipSystem.Customary), q.Body);
        var chip = q.Answers.Single(a => a.Id == "accept").Items.Single(i => i.Kind == "resource:credits");
        Assert.Equal(-pay.Treasury, chip.Amount);
        long before = mine.Treasury.Credits;
        Assert.True(tc.Answer(tc.QuestionOf(Questions.Suitor + ":" + s.Id)!, "accept"));
        Assert.Equal(before - pay.Treasury, mine.Treasury.Credits);
        var m = w.MarriageOf(kin.Id)!; Assert.Equal(s.DowrySum, m.Dowry);
        Assert.Contains(w.History, e => e.Text.Contains($"paid a dowry of {Money.Credits(s.DowrySum)}"));
    }

    [Fact]
    public void A_bride_of_a_poor_house_the_offer_says_it_can_raise_only_part_and_the_chip_is_that_part()
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine); var groom = Person(w, mine, "groom2", "male", 24); var bride = Person(w, theirs, "bride2", "female", 22);
        theirs.Treasury.Credits = 0;
        var c = CourtshipSystem.Begin(w, groom, bride, own: true); int set = c.DowrySum;
        theirs.Treasury.Credits = Math.Max(1, set / 2);
        var pay = CourtshipSystem.DowryPays(w, c, CourtshipSystem.Customary);
        Assert.True(pay.Short); Assert.Equal(theirs.Treasury.Credits, pay.Paid);
        Assert.Contains($", of which {CourtshipSystem.HouseSaid(theirs)} can raise {Money.Show(pay.Paid)} now", CourtshipSystem.DowryOffer(w, c, CourtshipSystem.Customary));
        c.Consent = 100; c.Favour = 100; long before = mine.Treasury.Credits;
        Assert.True(CourtshipSystem.Propose(w, c, CourtshipSystem.Customary, ""));
        var m = w.MarriageOf(groom.Id)!; Assert.Equal(pay.Paid, m.Dowry); Assert.Equal(set, m.DowryAgreed); Assert.Equal(before + pay.Paid, mine.Treasury.Credits);
    }

    // ---------------- M-03: "Two Sets of Books" ----------------

    [Theory]
    [InlineData("the_skimming_steward", "quiet_dismissal", true)]
    [InlineData("the_skimming_steward", "make_example", true)]
    [InlineData("the_skimming_steward", "take_a_cut", false)]
    [InlineData("the_accounts_do_not_add_up", "dismiss_them", true)]
    [InlineData("the_accounts_do_not_add_up", "make_them_repay_it", false)]
    public void A_steward_caught_keeping_two_sets_of_books_carries_the_mark_and_leaves_the_post_when_the_answer_says_so(string eventId, string choiceId, bool leaves)
    {
        var (tc, w, me, mine, ctx) = Start();
        var mira = Person(w, mine, "mira_s", "female"); mira.NatureTraits.Add("Just"); mira.NatureTraits.Add("Proud"); mira.Skills["economics"] = 4; w.Pools[mira.Id] = ActionPools.ForNpc();
        Assert.True(tc.Executor.TryExecute(new DelegateCommand(me.Id, HouseholdSystem.Steward, mira.Id, 0), ctx), new DelegateCommand(me.Id, HouseholdSystem.Steward, mira.Id, 0).Refusal(ctx));
        Assert.Equal(mira.Id, mine.Duty(HouseholdSystem.Steward)!.HolderId);
        var choice = Content.Event(eventId)!.Choice(choiceId)!;
        var ectx = new EvalContext(w, new Binding(me.Id).With("steward", mira.Id), TestContent.Rng(), Content);
        // the answer's chips say she leaves, where she does
        Assert.Equal(leaves, ChoiceStakes.Items(choice, ectx, me).Any(i => i.Kind == "post" && i.PersonId == mira.Id));
        foreach (var e in choice.Effects) e.Apply(ectx);
        Assert.Equal(w.Turn, HouseholdSystem.CaughtIn(w, mira));
        Assert.Equal($"caught keeping two sets of books, year {w.Turn}", HouseholdSystem.CaughtSays(w, mira));
        if (leaves)
        {
            Assert.Null(mine.Duty(HouseholdSystem.Steward));
            Assert.Contains(w.History, e => e.Text == $"The steward's seat of {mine.Name} was empty: {mira.Name} had left it, caught keeping two sets of books.");
            Assert.Contains(Vacancies.Open(w), v => v.Kind == Vacancies.Council && v.Id == HouseholdSystem.Steward && v.LeftById == mira.Id);
        }
        else Assert.Equal(mira.Id, mine.Duty(HouseholdSystem.Steward)?.HolderId);
        // her record and her profile carry the mark, and nobody calls her just for ten years; her other nature is still said
        Assert.Contains(mira.Life!.Deeds, d => d.Kind == LifeSystem.Disgrace && d.Text.StartsWith("Caught keeping two sets of books"));
        var profile = ProfileProjection.Build(w, Content, mira.Id)!;
        Assert.Contains($"caught keeping two sets of books, year {w.Turn}", profile.Marks);
        Assert.DoesNotContain(profile.Nature, t => t.Name == "Just"); Assert.Contains(profile.Nature, t => t.Name == "Proud");
        Assert.DoesNotContain("Just", HouseholdSystem.NatureSaid(w, mira));
        w.Turn += HouseholdSystem.CaughtYears; Assert.Contains("Just", HouseholdSystem.NatureSaid(w, mira));
        Assert.Equal($"caught keeping two sets of books, year {w.Turn - HouseholdSystem.CaughtYears}", HouseholdSystem.CaughtSays(w, mira));   // the mark itself stays
    }

    // ---------------- M-05: a head of house is never offered as a companion ----------------

    [Fact]
    public void A_head_of_house_never_asks_for_a_place_in_the_household()
    {
        var (tc, w, me, mine, ctx) = Start();
        var other = Other(w, mine); var head = Economy.HeadOf(w, other)!;
        Assert.Equal("the head of a house does not leave it", HouseholdSystem.TakeInRefusal(w, me, head, HouseholdSystem.Companion));
        // one who asked before becoming head is let go at the year's turn
        mine.Petitions.Add(new Petition { PersonId = head.Id, As = HouseholdSystem.Companion, Since = w.Turn });
        tc.Household.Tick(w, tc.Executor, ctx);
        Assert.DoesNotContain(mine.Petitions, pe => pe.PersonId == head.Id);
        // and the door, over many years, never brings a head
        for (int y = 0; y < 30; y++)
        {
            w.Turn++; mine.Petitions.Clear(); tc.Household.Tick(w, tc.Executor, ctx);
            foreach (var pe in mine.Petitions) Assert.False(w.Char(pe.PersonId) is { } asker && w.House(asker.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == asker.Id, $"{pe.PersonId} heads a house");
        }
    }

    // ---------------- M-17: a confirm before a marriage is made ----------------

    [Fact]
    public void The_confirm_before_a_marriage_names_the_dowry_the_kin_tie_the_childrens_name_and_the_heir()
    {
        var (tc, w, me, mine, ctx) = Start();
        foreach (var m0 in w.Marriages.Where(m => m.Has(me.Id)).ToList()) { var sp = w.Char(m0.Other(me.Id)); if (sp != null) sp.Alive = false; }
        w.Marriages.RemoveAll(m => m.Has(me.Id));
        foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == me.Id || r.ToId == me.Id))) r.Bond = BondType.None;
        var theirs = Other(w, mine); var head = Economy.HeadOf(w, theirs)!;
        var them = Person(w, theirs, "intended", me.Sex == "male" ? "female" : "male", 28);
        var c = CourtshipSystem.Begin(w, me, them, own: true);
        var (title, body, yes) = CourtshipSystem.WeddingConfirm(w, c, CourtshipSystem.None, "");
        Assert.Equal($"Marry {them.Name}?", title); Assert.Equal("Marry", yes);
        Assert.Contains("The dowry: none.", body);
        Assert.Contains($"{head.Name}, who heads {CourtshipSystem.HouseSaid(theirs)}, will think +{LastingRegard.KinBase} of you while the marriage stands", body);
        Assert.Contains("The children will carry the name of", body);
        Assert.Contains(DynastySystem.FindHeir(w, me) is { } heir ? $"Your heir is {heir.Name}" : "You have no heir", body);
        // made, the tie is what the confirm said
        c.Consent = 100; c.Favour = 100; Assert.True(CourtshipSystem.Propose(w, c, CourtshipSystem.None, ""));
        Assert.Equal(LastingRegard.KinBase, LastingRegard.KinHeld(w, head.Id, me.Id));
        Assert.DoesNotContain("—", body);
    }

    // ---------------- M-02: a standing no holds, and a stake shows its venture's yield ----------------

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    public void A_kinswoman_told_not_for_ten_years_asks_no_stake_for_ten_years(string scenario)
    {
        var (tc, w, me, mine, ctx) = Start(scenario);
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && o.Id != me.Id)) w.WorldCounters[AmbitionSystem.HushKey(o.Id)] = int.MaxValue;
        var mira = Person(w, mine, "mira", "female"); mira.Ambition = "amass_a_fortune"; mira.Purse = 0; w.Relationship(mira.Id, me.Id).Disposition = 30;
        mine.Treasury.Credits = 500;
        void Years(int n) { for (int i = 0; i < n; i++) { w.Turn++; mine.Treasury.Credits = 500; mira.Purse = 0; tc.Ambitions.Tick(w, tc.Executor, ctx); } }
        Years(3); Assert.Equal(AmbitionSystem.Stake, mira.Pursuit!.Request);
        // answered from the report, as the player answers it
        var q = tc.QuestionOf(Questions.Request + ":" + mira.Id); Assert.NotNull(q);
        // the request shows the venture's yield and payback beside its cost, as the venture table reckons them
        var open = tc.Ambitions.StakeOpening(w, mira, ctx); Assert.NotNull(open);
        var prospect = VentureProspect.Of(tc, Content, mine, open!.Value.def, open.Value.systemId)!;
        Assert.Contains(prospect.Says, q!.Question!.Facts); Assert.Contains("a year at the price your house would get", q.Question.Facts); Assert.DoesNotContain("credits a year", q.Question.Body);   // the sum stands with the facts, not in the scene (the price trend, 2026-12-24)
        var row = CourtProjection.Build(tc, Content).Ventures!.Single(v => v.DefId == open.Value.def.Id && v.SystemId == open.Value.systemId);
        Assert.Equal(row.EarnsExact, prospect.EarnsExact); Assert.Equal(row.MarketExact, prospect.MarketExact); Assert.Equal(row.PaybackYears, prospect.PaybackYears);
        Assert.True(tc.Answer(q!, "refuse_ten"));
        Assert.Equal("", mira.Pursuit!.Request);
        // whole years go by, the year's turn and all
        int t0 = w.Turn;
        for (int y = 1; y < AmbitionSystem.HushYears; y++)
        {
            mine.Treasury.Credits = 500; mira.Purse = 0; tc.EndTurn(); tc.BeginTurn(); me.Health = 100; me.Age = 40;
            Assert.Equal("", mira.Pursuit?.Request ?? ""); Assert.Null(tc.QuestionOf(Questions.Request + ":" + mira.Id));
        }
        Assert.Equal(t0 + AmbitionSystem.HushYears - 1, w.Turn); Assert.True(mira.Alive);
    }

    // ---------------- M-06: old age only when old ----------------

    [Fact]
    public void A_natural_death_is_of_old_age_only_from_seventy_and_names_an_illness_before()
    {
        var vera = new Character { Id = "vera", Name = "Vera", Sex = "female", Age = 54 };
        string at54 = DynastySystem.NaturalCause(vera, 12);
        Assert.NotEqual("of old age", at54); Assert.StartsWith("of a", at54);
        Assert.Equal(at54, DynastySystem.NaturalCause(vera, 12));   // the same each time it is asked
        vera.Age = DynastySystem.OldAgeFrom - 1; Assert.NotEqual("of old age", DynastySystem.NaturalCause(vera, 12));
        vera.Age = DynastySystem.OldAgeFrom; Assert.Equal("of old age", DynastySystem.NaturalCause(vera, 12));
        vera.Age = 30; Assert.Equal("of what ailed her", DynastySystem.NaturalCause(vera, 12));
    }

    // ---------------- M-07: a cousin's defection told in order, and listed under the new house from that day ----------------

    [Fact]
    public void A_cousin_who_leaves_for_a_rival_house_is_told_in_order_and_is_of_the_new_house_from_that_day()
    {
        var (tc, w, me, mine, ctx) = Start("the_circling_heir");
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && o.Id != me.Id)) w.Relationship(o.Id, me.Id).Disposition = 50;
        var castor = w.Char("serval_castor")!; Assert.Equal(mine.Id, castor.HouseId);
        Assert.Equal("your cousin", Kinship.Said(w, castor));   // the start's own word for him
        castor.NatureTraits.Remove("Loyal"); castor.Flags.Remove(DynastySystem.HiddenFlag);
        w.Relationship(castor.Id, me.Id).Disposition = -100; w.FamilyAutonomy = 1;
        w.Candidacies.Add(new Candidacy { RungId = Content.Offices.Rungs[0].Id, CharacterId = castor.Id }); castor.Flags.Add(LadderSystem.StandingChar);
        new FamilySystem().Tick(w);
        Assert.NotEqual(mine.Id, castor.HouseId);
        var to = w.House(castor.HouseId)!; var head = Economy.HeadOf(w, to)!;
        // the line, in order, among the family's news
        var told = w.News.Single(n => n.SubjectId == castor.Id && n.Text.Contains("has left"));
        Assert.StartsWith($"Your cousin Castor Serval has left {mine.Name} for {to.Name}", told.Text);
        Assert.EndsWith($"{head.Name} has taken him in.", told.Text);
        Assert.Equal("dynasty", told.Target);   // the family's news in the brief, not BESIDES
        // from that day he is of the new house everywhere: not in the house's rolls, nor standing for it, nor in the new house's line
        Assert.DoesNotContain(castor.Id, mine.Members); Assert.Contains(castor.Id, to.Members);
        Assert.DoesNotContain(w.Candidacies, cd => cd.CharacterId == castor.Id); Assert.DoesNotContain(LadderSystem.StandingChar, castor.Flags);
        Assert.False(DisownSystem.OfTheBlood(castor));   // taken in, so the new head has nothing to strike out
        DisownSystem.Tick(w);
        Assert.DoesNotContain(w.Disownings, d => d.PersonId == castor.Id);
    }

    // ---------------- M-08: the court tutor shown where a child has no tutor paid ----------------

    [Fact]
    public void A_child_with_no_tutor_paid_is_shown_taught_by_the_court_tutor_while_one_teaches()
    {
        var (tc, w, me, mine, ctx) = Start();
        mine.Court.RemoveAll(r => r.Role == CourtSystem.Tutor);
        Assert.Null(EducationSystem.CourtTutor(w, mine)); Assert.Equal("No tutor", EducationSystem.UnpaidTutorWord(w, mine));
        mine.Court.Add(new Retainer { Id = "rt_tutor", Role = CourtSystem.Tutor, Name = "Odo Venn", Skill = 4, Wage = 2 });
        var ct = EducationSystem.CourtTutor(w, mine); Assert.NotNull(ct);
        Assert.Equal(CourtSystem.TutorPoints(w, mine.Id), ct!.Value.Points); Assert.Equal("Odo Venn", ct.Value.Name);
        Assert.Equal("Court tutor", EducationSystem.UnpaidTutorWord(w, mine));
        Assert.Contains("Odo Venn teaches every child of the house as the best paid tutor would", EducationSystem.UnpaidTutorSays(w, mine));
        // and the lesson a child with no tutor paid learns is the court tutor's
        var child = Person(w, mine, "pupil", "male", EducationSystem.SchoolAge + 1); child.Tutor = 0;
        var l = EducationSystem.Lesson(w, child); Assert.Equal((l.against ? EducationSystem.AgainstBentPoints : EducationSystem.BentPoints) + ct.Value.Points, l.points);
    }

    // ---------------- M-09: a wedding chip that names both; a death leaves empty only the house's own posts ----------------

    [Fact]
    public void A_wedding_chip_names_both_and_a_death_leaves_empty_only_the_posts_of_your_own_house()
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine);
        var adria = Person(w, mine, "adria", "female", 26); var hadrian = Person(w, theirs, "hadrian", "male", 28);
        var before = Changes.Take(w, Content);
        CourtshipSystem.Wed(w, adria, hadrian, CourtshipSystem.Arranged);
        var chip = Changes.Since(w, Content, before).Single(i => i.Kind == "marriage");
        Assert.Equal(hadrian.Id, chip.PersonId); Assert.Equal("weds " + adria.Name, chip.Figure);   // "Test hadrian weds Test adria" on the chip
        // a world of another house that she governed is not left empty for you to fill
        var foreign = w.Holdings.Values.First(h => h.OwnerId == theirs.Id); foreign.GovernorId = adria.Id;
        var own = w.Holdings.Values.First(h => h.OwnerId == mine.Id && h.IsPlanet); own.GovernorId = adria.Id;
        DynastySystem.Die(w, adria.Id, "of a fever");
        var rec = w.Deaths.Single(d => d.PersonId == adria.Id);
        Assert.Contains(rec.Posts, p => p.What == "the governing of " + own.Name);
        Assert.DoesNotContain(rec.Posts, p => p.What.Contains(foreign.Name));
    }

    // ---------------- M-10: no rival for a hand already won; a sister is your sister ----------------

    [Fact]
    public void A_rival_for_the_hand_does_not_come_once_the_match_is_made_and_names_a_sister_as_your_sister()
    {
        var (tc, w, me, mine, ctx) = Start();
        w.Marriages.RemoveAll(m => m.Has(me.Id)); me.Flags.Remove("wed");
        var theirs = Other(w, mine);
        var kael = Person(w, theirs, "kael", me.Sex == "female" ? "male" : "female", 30);
        var rhea = Person(w, mine, "rhea", "female", 25); rhea.FatherId = me.FatherId.Length > 0 ? me.FatherId : "the_father"; me.FatherId = rhea.FatherId;
        var c = CourtshipSystem.Begin(w, me, kael, own: true); c.RivalId = rhea.Id; c.RivalStanding = 10;
        kael.Flags.Add(CourtshipSystem.CourtedChar); rhea.Flags.Add(CourtshipSystem.RivalChar); w.WorldFlags.Add(CourtshipSystem.RivalFlag);   // as the year's turn marks an open suit with a rival
        Assert.Contains(CourtshipSystem.CourtedChar, kael.Flags); Assert.True(w.HasFlag(CourtshipSystem.RivalFlag));
        var ev = new EventEngine(Content, WorldBuilder.RngFor(w)).GatherEligible(w).FirstOrDefault(e => e.def.Id == "a_rival_for_the_hand");
        Assert.NotNull(ev.def);   // it may come while the suit is open
        if (ev.def != null)
        {
            // the sister is "your sister Rhea", not "Test rhea of House ..."
            var ectx = new EvalContext(w, ev.binding, TestContent.Rng(), Content);
            string body = TextRenderer.Substitute(Content.Text("a_rival_for_the_hand")!.Body, ectx);
            Assert.StartsWith("Your sister Test", body); Assert.DoesNotContain("of " + mine.Name, body);
        }
        Assert.Equal("your sister Test", TextRenderer.Who(w, rhea).Split(' ').Take(3).Aggregate((x, y) => x + " " + y));
        Assert.Equal(kael.Name + " of " + theirs.Name, TextRenderer.Who(w, kael));
        // the match is made that morning: the report does not come after it
        c.Consent = 100; c.Favour = 100; Assert.True(CourtshipSystem.Propose(w, c, CourtshipSystem.None, ""));
        Assert.DoesNotContain(CourtshipSystem.CourtedChar, kael.Flags); Assert.False(w.HasFlag(CourtshipSystem.RivalFlag));
        Assert.DoesNotContain(new EventEngine(Content, WorldBuilder.RngFor(w)).GatherEligible(w), e => e.def.Id == "a_rival_for_the_hand");
    }

    // ---------------- M-11 and M-20: a regard handed down once, in its year; and said from where the heir stood ----------------

    [Fact]
    public void A_regard_handed_down_is_dated_the_year_the_house_passed_however_often_it_fades()
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine); var eamon = Economy.HeadOf(w, theirs)!;
        var widow = Person(w, theirs, "the_widow", "female", 40); widow.NatureTraits.Clear();
        w.Relationship(eamon.Id, me.Id).Disposition = -50; w.Relationship(widow.Id, me.Id).Disposition = 0;
        CourtshipSystem.Wed(w, eamon, widow, CourtshipSystem.Arranged, log: false);
        int year = w.Turn;
        eamon.Alive = false; InheritedRegard.Pass(w, eamon, widow);
        for (int i = 0; i < 4; i++) { w.Turn++; InheritedRegard.Tick(w); }
        var line = RegardWhy.Of(w, widow.Id, me.Id, Content).Single(l => l.Cause == RegardBook.Inherited);
        Assert.Equal($"year {year}", line.When); Assert.DoesNotContain("times", line.When);
        Assert.Equal($"Handed down from her husband, {eamon.Name}", line.Text);
        Assert.Contains("fades", line.Lasts);
    }

    [Theory]
    [InlineData(-80, false)]
    [InlineData(0, true)]
    public void An_heir_who_takes_up_a_good_opinion_is_said_from_where_she_stood_and_a_cold_regard_is_not_called_good(int heirWas, bool good)
    {
        var (tc, w, me, mine, ctx) = Start();
        var theirs = Other(w, mine); var cassian = Economy.HeadOf(w, theirs)!;
        var fenna = Person(w, theirs, "fenna", "female", 30);
        w.Relationship(cassian.Id, me.Id).Disposition = 45; w.Relationship(fenna.Id, me.Id).Disposition = heirWas;
        var made = InheritedRegard.Pass(w, cassian, fenna);
        int now = w.GetRelationship(fenna.Id, me.Id)!.Disposition; Assert.True(now > heirWas);   // above where she was
        string said = InheritedRegard.OfYou(w, made, cassian, fenna);
        Assert.Contains($"from {Counted.Signed(heirWas)} to {Counted.Signed(now)}", said);
        Assert.Equal(good, said.Contains("good opinion"));
        Assert.Contains($"{now - heirWas} the better", said);
    }

    // ---------------- M-12: the start's grievance lasts, and leads the reasons it outweighs ----------------

    [Fact]
    public void The_starts_grievance_lasts_whole_and_stays_named_first_among_the_reasons_it_outweighs()
    {
        var (tc, w, me, mine, ctx) = Start("the_imperial_court");
        var marius = w.Char("marius_valmont")!;
        var start = RegardBook.Notes(w, marius.Id, me.Id).Single(n => n.Cause == RegardBook.Start); int was = start.Amount; Assert.True(was < 0);
        // round 2, wave 2 (I): the quicker fleets moved the dice, and Marius died at 61 in year 14; he is kept in health and at his age as you
        // are, the test being of his grievance, not of his life; and (round 4, the events audit moved the dice again: he went down with the
        // line against the Concord in year 10) he commands from the flag, which is not in the line
        int mariusAge = marius.Age; marius.Flags.Remove(FleetSystem.FrontFlag); marius.Flags.Add(FleetSystem.FlagFlag);
        for (int y = 0; y < 18 && marius.Alive; y++) { tc.EndTurn(); tc.BeginTurn(); me.Health = 100; me.Age = 40; marius.Health = 100; marius.Age = mariusAge; }
        Assert.True(marius.Alive);
        // whole after eighteen years: it fades by less than half in twenty, and here not at all, as nothing has answered it
        Assert.Equal(was, RegardBook.Notes(w, marius.Id, me.Id).Single(n => n.Cause == RegardBook.Start).Amount);
        var lines = RegardWhy.Of(w, marius.Id, me.Id, Content);
        var named = lines.Single(l => l.Cause == RegardBook.Start);
        Assert.Contains("knight's whelp", named.Text);
        // it stands by its size among the later causes, not under them
        int i = lines.IndexOf(named);
        Assert.All(lines.Take(i), l => Assert.True(Math.Abs(l.Amount) >= Math.Abs(named.Amount)));
        Assert.Equal(Opinion.Of(w, marius.Id, me.Id), lines.Sum(l => l.Amount));
    }

    // ---------------- M-13: a chip says what a choice will really do; each answer buys something of its own ----------------

    [Fact]
    public void A_strain_chip_is_capped_at_what_you_have_and_going_away_together_buys_what_sharing_the_weight_does_not()
    {
        var (tc, w, me, mine, ctx) = Start();
        var spouse = DynastySystem.Spouse(w, me); if (spouse == null) { var sp = Person(w, Other(w, mine), "the_spouse", me.Sex == "female" ? "male" : "female", 35); CourtshipSystem.Wed(w, me, sp, CourtshipSystem.Love, log: false); spouse = sp; }
        Assert.NotNull(spouse);
        me.Stress = 7; mine.Treasury.Credits = 5000;
        var ectx = new EvalContext(w, new Binding(me.Id).With("spouse", spouse!.Id), TestContent.Rng(), Content);
        var ev = Content.Event("a_marriage_of_two_minds")!;
        var share = ChoiceStakes.Items(ev.Choice("share_the_weight")!, ectx, me);
        var strain = share.Single(i => i.Kind == "stress");
        Assert.Equal(-7, strain.Amount); Assert.Equal("−7", strain.Figure); Assert.Equal("0", strain.After);
        Assert.Equal("strain, all you have", ChipLines.Beside(w, strain));
        Assert.Contains("strain −7, all you have", ChoiceStakes.Of(ev.Choice("share_the_weight")!, ectx, me));
        // going away buys the marriage's warmth and the spouse's regard, which sharing the weight does not
        var away = ChoiceStakes.Items(ev.Choice("go_away_together")!, ectx, me);
        Assert.Contains(away, i => i.Kind == "warmth" && i.PersonId == spouse.Id && i.Amount > 0);
        Assert.Contains(away, i => i.Kind == "regard" && i.PersonId == spouse.Id && i.Amount > 0);
        Assert.DoesNotContain(share, i => i.Kind is "warmth" or "regard");
        // a strain that has room takes the whole figure
        me.Stress = 50; var whole = ChoiceStakes.Items(ev.Choice("share_the_weight")!, ectx, me).Single(i => i.Kind == "stress");
        Assert.Equal("−12", whole.Figure); Assert.Equal("strain", ChipLines.Beside(w, whole));
    }

    // ---------------- M-14: the wedding remembered in its round year, and the locked answer says why ----------------

    [Fact]
    public void The_wedding_is_remembered_only_in_a_round_year_says_how_many_and_a_locked_answer_says_why()
    {
        var (tc, w, me, mine, ctx) = Start();
        var spouse = DynastySystem.Spouse(w, me); if (spouse == null) { var sp = Person(w, Other(w, mine), "the_spouse", me.Sex == "female" ? "male" : "female", 35); CourtshipSystem.Wed(w, me, sp, CourtshipSystem.Love, log: false); spouse = sp; }
        var m = w.MarriageOf(me.Id)!; int wed = m.Since;
        var remembered = new List<int>();
        for (int y = 1; y <= 26; y++)
        {
            w.Turn = wed + y - 1; CourtshipSystem.Tick(w); w.Turn++;   // the year's turn, then the year that opens
            if (w.HasFlag(CourtshipSystem.RememberedFlag)) { remembered.Add(w.Turn - wed); Assert.Equal(w.Turn - wed, w.Counter(CourtshipSystem.WeddingYearsKey)); }
        }
        Assert.Equal(new[] { 10, 15, 20, 25 }, remembered);
        // the report says the years, not "a round number"
        w.Turn = wed + 14; CourtshipSystem.Tick(w); w.Turn++;
        var ectx = new EvalContext(w, new Binding(me.Id).With("spouse", spouse!.Id), TestContent.Rng(), Content);
        string body = TextRenderer.Substitute(Content.Text("the_wedding_remembered")!.Body, ectx);
        Assert.Contains("fifteen years since you were married", body); Assert.DoesNotContain("round number", body);
        // the answer for a cold marriage, locked in a warm one, says what it needs
        m.Warmth = 70; w.WorldFlags.Remove(CourtshipSystem.ColdFlag);
        var lacks = ChoiceStakes.Unmet(Content.Event("the_wedding_remembered")!.Choice("say_what_has_gone_wrong")!, ectx);
        Assert.Contains("only in a cold marriage: yours is " + CourtshipSystem.WarmthName(m), lacks);
    }

    // ---------------- M-15: the household's money on the council's scale ----------------

    [Fact]
    public void A_court_post_is_paid_100_to_300_by_its_worth_and_a_court_scene_costs_hundreds()
    {
        var (tc, w, me, mine, ctx) = Start();
        // every offer is paid 100 to 300 a year, a physician more than a nurse, and a master the most
        foreach (var role in CourtSystem.Positions)
            Assert.All(CourtSystem.Offers(w, Content.Names, mine, role), o => Assert.InRange(o.Wage, CourtSystem.WageFloor, CourtSystem.WageCeiling));
        Assert.Equal(100, CourtSystem.WageOf(CourtSystem.Nurse, 1)); Assert.Equal(300, CourtSystem.WageOf(CourtSystem.Physician, CourtSystem.MaxSkill));
        Assert.True(CourtSystem.WageOf(CourtSystem.Physician, 2) > CourtSystem.WageOf(CourtSystem.Nurse, 2));
        // a full court costs hundreds, on the scale of a council post's 200, not 17 credits
        mine.Court.Clear(); mine.Treasury.Credits = 100; mine.Treasury.Coin = 0;
        foreach (var role in CourtSystem.Positions) CourtSystem.Hire(w, Content.Names, me, role, CourtSystem.Offers(w, Content.Names, mine, role)[0].Id);
        int due = CourtSystem.WagesDue(w, mine, Content.Policies);
        Assert.InRange(due, 7 * CourtSystem.WageFloor, 7 * CourtSystem.WageCeiling);
        long before = mine.Treasury.Total; CourtSystem.Tick(w, Content.Policies);
        Assert.Equal(before - due, mine.Treasury.Total);
        // a wage of the old scale (a saved game) is raised to the post's worth at the next turn of the year
        var guard = mine.Position(CourtSystem.Guard)!; guard.Wage = 2; w.Turn++; CourtSystem.Tick(w, Content.Policies);
        Assert.Equal(CourtSystem.WageOf(CourtSystem.Guard, guard.Skill), guard.Wage);
        // the law moves each wage by 25
        Assert.Contains("−25 credits a year on the wage", EdictSystem.EffectsSay(new Dictionary<string, int> { ["court_wage"] = -25 }, false, "your worlds"));
        // the nurse's room costs hundreds: "−200 credits", not "−2 credits"
        var nurse = Content.Event("the_nurse_at_the_cradle")!.Choice("keep_her_close")!.Effects.OfType<AdjustResourceEffect>().Single();
        Assert.Equal(Resource.Credits, nurse.ResourceKey); Assert.Equal(-2, nurse.Delta);
        foreach (var id in new[] { "the_physicians_cure", "the_guard_between", "the_nurse_at_the_cradle", "grown_old_in_service", "the_retainer_who_left" })
            Assert.DoesNotContain(Content.Event(id)!.Choices.SelectMany(ch => ch.Effects.OfType<AdjustResourceEffect>()), e => e.ResourceKey == Resource.Coin);
    }

    // ---------------- M-16: the steward told to favour credits values goods at their price ----------------

    [Fact]
    public void A_steward_told_to_favour_credits_begins_what_pays_best_and_says_what_holds_it_back()
    {
        var (tc, w, me, mine, ctx) = Start();
        var s = Person(w, mine, "the_steward", "female", 40); s.Skills["administration"] = 2; w.Relationship(s.Id, me.Id).Disposition = 40;
        mine.Treasury.Credits = 2000; mine.Treasury.Materials = 400;
        HouseholdSystem.Assign(w, me, HouseholdSystem.Steward, s, 0); var d = mine.Duty(HouseholdSystem.Steward)!; d.Favour = Resource.Credits;
        // a world of the house with rare earths in the ground, and rare earths dear on the Exchange: a refinery of them pays, though it
        // brings no credits of its own beyond its keep
        var refinery = Content.Holdings.Buildings.First(b => b.Id == "rare_earth_refinery");
        var world = w.HoldingsOf(mine.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First(h =>
        {
            w.Galaxy!.System(h.SystemId)!.Deposits[Resource.RareEarths] = 3;
            return new BuildCommand(s.Id, h.Id, refinery.Id, Content.Holdings, Content.Titles).CanExecute(ctx);
        });
        w.Market!.Good(Resource.RareEarths)!.Price = 60;
        Assert.True(tc.Household.StewardReturn(w, mine, world, refinery) > 0);
        var plan = tc.Household.StewardPlan(w, mine, ctx);
        Assert.Equal($"began {refinery.Name} on {world.Name}", plan.next);
        Assert.DoesNotContain("Nothing that", plan.says);
        // held back by the materials the first share wants: the card names it and says why, not "nothing that yields credits"
        mine.Treasury.Materials = 0;
        var held = tc.Household.StewardPlan(w, mine, ctx);
        Assert.NotEqual(plan.next, held.next);
        Assert.Contains($"The {refinery.Name} on {world.Name} would pay best, +", held.says);
        Assert.Contains("materials, and the house has 0", held.says);
        Assert.DoesNotContain("yields credits", held.says);
    }

    // ---------------- M-19: everyone a courtship or kin answer says is glad or hurt has a chip ----------------

    private static readonly System.Text.RegularExpressions.Regex Feeling = new(@"\b(glad|pleased|content|angry|hurt|forgive|slight|the worse|the better|disappointed|grateful|delighted|furious|resent|will not forget|offended|insulted|flattered|happy|unhappy|bitter|proud)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    [Fact]
    public void Everyone_a_courtship_or_kin_answer_says_is_glad_or_hurt_has_a_chip_and_the_result_says_it_too()
    {
        var (tc, w, me, mine, ctx) = Start();
        var spouse = DynastySystem.Spouse(w, me);
        if (spouse == null) { spouse = Person(w, Other(w, mine), "the_spouse", me.Sex == "female" ? "male" : "female", 35); CourtshipSystem.Wed(w, me, spouse, CourtshipSystem.Love, log: false); }
        w.MarriageOf(me.Id)!.Warmth = 50;
        string root = ContentLocator.FindContentDir(); int named = 0;
        foreach (var area in new[] { "courtship", "kin" })
        {
            var ids = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(root, "text", area + ".json")), "\"id\": \"(\\w+)\"").Select(m => m.Groups[1].Value);
            foreach (var ev in ids.Select(id => Content.Event(id)).Where(e => e != null).Select(e => e!))
            {
                // every role a person of the house (a child a child), the spouse your own
                var binding = new Binding(me.Id); int n = 0;
                foreach (var role in ev.Roles.Where(r => r.Name != "self"))
                    binding = binding.With(role.Name, role.Name == "spouse" ? spouse!.Id : Person(w, mine, $"m19_{ev.Id}_{role.Name}", n++ % 2 == 0 ? "female" : "male", role.Name == "child" ? 6 : 30).Id);
                var ectx = new EvalContext(w, binding, TestContent.Rng(), Content);
                var text = Content.Text(ev.Id);
                foreach (var choice in ev.Choices)
                {
                    if (text == null || !text.Choices.TryGetValue(choice.Id, out var words)) continue;
                    var chips = ChoiceStakes.Items(choice, ectx, me);
                    foreach (var sentence in System.Text.RegularExpressions.Regex.Split(words, @"(?<=[.!?])\s+").Where(s => Feeling.IsMatch(s)))
                        foreach (var role in System.Text.RegularExpressions.Regex.Matches(sentence, @"\{(\w+)\.\w+\}").Select(m => m.Groups[1].Value).Distinct().Where(r => r != "self" && binding.TryGet(r, out _)))
                        {
                            binding.TryGet(role, out var pid); named++;
                            Assert.True(chips.Any(c => c.PersonId == pid || c.Kind == ChoiceStakes.RegardOf + pid), $"{ev.Id}/{choice.Id}: \"{sentence}\" names {role} with no chip of {role}'s");
                        }
                }
            }
        }
        Assert.True(named >= 8, $"only {named} named");

        // the result says it too: the spouse's warmth, and what one of the house thinks of another
        var fostering = Content.Event("the_other_family_asks_for_the_child")!;
        var child = Person(w, mine, "m19_child", "female", 6); var inLaw = Person(w, Other(w, mine), "m19_in_law", "male", 55);
        var fctx = new EvalContext(w, new Binding(me.Id).With("spouse", spouse!.Id).With("child", child.Id).With("in_law", inLaw.Id), TestContent.Rng(), Content);
        var before = Changes.Take(w, Content);
        foreach (var e in fostering.Choice("keep_them_home")!.Effects) e.Apply(fctx);
        var warmth = Changes.Since(w, Content, before).Single(i => i.Kind == "warmth");
        Assert.Equal(spouse.Id, warmth.PersonId); Assert.Equal(-3, warmth.Amount); Assert.Equal("warmth", ChipLines.Beside(w, warmth));
        var lucia = Person(w, mine, "m19_lucia", "female", 30); var tarquin = Person(w, mine, "m19_tarquin", "male", 30);
        var lctx = new EvalContext(w, new Binding(me.Id).With("other", lucia.Id).With("winner", tarquin.Id), TestContent.Rng(), Content);
        before = Changes.Take(w, Content);
        foreach (var e in Content.Event("kin_left_behind")!.Choice("leave_them_to_it")!.Effects) e.Apply(lctx);
        var between = Changes.Since(w, Content, before).Single(i => i.Kind == ChoiceStakes.RegardOf + tarquin.Id);
        Assert.Equal(lucia.Id, between.PersonId); Assert.Equal(-6, between.Amount); Assert.Equal($"regard of {tarquin.Name}", ChipLines.Beside(w, between));
    }
}
