using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>
/// Wish 7 of the persona playtest (docs/PERSONA_PLAYTEST.md; docs/EVENTS.md, "Fewer repeats"): a lawsuit every single year, the same
/// suitor three times, and lines the chronicle and the alerts said again word for word in close years. The bench rests the player's
/// house five years after a suit that names it and draws it in over a matter it was not at law over lately; a suitor refused one hand
/// asks for no other of the house for ten years, and twice refused asks no more; a line that comes again says so, and how often.
/// </summary>
public class WishRepeatsETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static void Bare(World w) { w.Magistrates.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Candidacies.Clear(); w.Indictments.Clear(); w.Judgments.Clear(); }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && w.Wars.All(x => !x.Between(mine.Id, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    /// <summary>An upright praetor of a house, sitting.</summary>
    private static Character Judge(World w, House h, string id)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;   // whoever led the house still leads it
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; c.NatureTraits.Add("Just");
        w.Characters[id] = c; h.Members.Add(id);
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = h.Id, CharacterId = id, SinceTurn = w.Turn }); return c;
    }
    private static void Hate(World w, House of, House toward, int by) => w.Relationship(Economy.HeadOf(w, of)!.Id, Economy.HeadOf(w, toward)!.Id).Disposition = by;
    private static bool Names(OfficeBusiness b, string houseId) => b.Kind == LadderSystem.Case && (b.HouseA == houseId || b.HouseB == houseId);
    private static List<string> Said(World w, int from, string what) => w.History.Skip(from).Select(h => h.Text).Where(t => t.Contains(what, StringComparison.Ordinal)).ToList();

    // ---------------- suits ----------------

    [Fact]
    public void The_bench_draws_the_house_into_a_suit_once_in_five_years_at_most_and_never_over_the_same_matter_twice_in_ten()
    {
        var (_, w, _, mine, _) = Start(); Bare(w); var o = Others(w, mine);
        // three houses whose heads hate the player's, and two upright praetors of others to hear them: the bench drew the house in nearly every year
        Judge(w, o[3], "judge_a"); Judge(w, o[4], "judge_b");
        var seen = new Dictionary<string, OfficeBusiness>(StringComparer.Ordinal);
        for (int y = 0; y < 21; y++)
        {
            foreach (var h in o.Take(3)) { Hate(w, h, mine, -70); Hate(w, mine, h, -40); h.Treasury.Credits = 100; }
            LadderSystem.Tick(w, Offices, Content.Policies);
            foreach (var b in w.OfficeWork.Where(b => Names(b, mine.Id) && !seen.ContainsKey(b.Id))) seen[b.Id] = b;
            if (seen.Count > 0) Assert.False(LadderSystem.Rested(w, mine.Id) && seen.Values.Max(b => b.Turn) == w.Turn);   // the year it is drawn in, it rests
            w.Turn++;
        }
        var suits = seen.Values.OrderBy(b => b.Turn).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
        // still sued, by the houses that hate it; but in twenty-one years five at the most, one every five years
        Assert.InRange(suits.Count, 2, 5);
        for (int i = 1; i < suits.Count; i++) Assert.True(suits[i].Turn - suits[i - 1].Turn >= LadderSystem.SuitRestYears, $"suits in year {suits[i - 1].Turn} and {suits[i].Turn}");
        // and a contract fits any two houses (a debt only two where one owes the other: persona playtest round 1, H-21), so the house is
        // never sued over one matter twice in ten years, whoever brings it
        for (int i = 0; i < suits.Count; i++) for (int j = i + 1; j < suits.Count; j++)
            if (suits[i].Matter == suits[j].Matter) Assert.True(suits[j].Turn - suits[i].Turn >= LadderSystem.SuitYears, $"{suits[i].Matter} in year {suits[i].Turn} and {suits[j].Turn}");
        // the marks of it are let go when they run out
        w.Turn += LadderSystem.SuitYears + 1; LadderSystem.Tick(w, Offices, Content.Policies);
        Assert.DoesNotContain(w.WorldCounters, kv => (kv.Key.StartsWith("at_law:", StringComparison.Ordinal) || kv.Key.StartsWith("law_matter:", StringComparison.Ordinal)) && kv.Value <= w.Turn);
    }

    [Fact]
    public void A_suit_the_house_brings_rests_it_from_the_bench_as_one_it_is_drawn_into_does()
    {
        var (tc, w, me, mine, ctx) = Start(); Bare(w); var o = Others(w, mine);
        Judge(w, o[3], "judge_a"); mine.Treasury.Credits = 100; mine.Treasury.Influence = 5;
        foreach (var h in o.Take(3)) { Hate(w, h, mine, -70); Hate(w, mine, h, -40); }
        var ground = LadderSystem.Grounds(w, mine, o[0])[0]; int brought = w.Turn;
        Assert.True(LadderSystem.Rested(w, mine.Id)); Assert.Equal(0, LadderSystem.RestedFrom(w, mine.Id));
        Assert.True(tc.Executor.TryExecute(new BringSuitCommand(me.Id, o[0].Id, ground.Matter, Offices), ctx));
        Assert.False(LadderSystem.Rested(w, mine.Id)); Assert.Equal(brought + LadderSystem.SuitRestYears, LadderSystem.RestedFrom(w, mine.Id));
        Assert.True(LadderSystem.LatelyOver(w, mine.Id, ground.Matter)); Assert.False(LadderSystem.LatelyOver(w, o[1].Id, ground.Matter));
        // the bench does not draw the house into another while it rests, though two more houses hate it
        for (int y = 0; y < LadderSystem.SuitRestYears; y++)
        {
            foreach (var h in o.Take(3)) { Hate(w, h, mine, -70); Hate(w, mine, h, -40); h.Treasury.Credits = 100; }
            LadderSystem.Tick(w, Offices, Content.Policies);
            Assert.DoesNotContain(w.OfficeWork, b => Names(b, mine.Id) && b.PlaintiffId != mine.Id);
            w.Turn++;
            // the rest is the bench's, not the head's: the house may bring a suit of its own while it rests
            if (y == 1) { mine.Treasury.Credits = 100; mine.Treasury.Influence = 5; Assert.Null(LadderSystem.BringRefusal(w, me, o[1], LadderSystem.Grounds(w, mine, o[1])[0].Matter)); }
        }
        Assert.Equal(brought + LadderSystem.SuitRestYears, w.Turn); Assert.True(LadderSystem.Rested(w, mine.Id));
    }

    // ---------------- suitors ----------------

    [Fact]
    public void A_suitor_refused_one_hand_asks_for_no_other_of_the_house_soon_and_twice_refused_asks_no_more()
    {
        var (tc, w, me, mine, _) = Start(); w.Courtships.Clear();
        var kin = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).Take(2).ToList();
        Assert.Equal(2, kin.Count);
        var strangers = w.LivingCharacters().Where(c => c.HouseId != mine.Id && c.Age >= 18 && !World.Outsider(c.HouseId)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var suitor = strangers[0]; var other = strangers.First(c => c.HouseId != suitor.HouseId);
        bool Asks(Character s, Character t) => w.Courtships.Any(c => c.Incoming && c.SuitorId == s.Id && c.TargetId == t.Id);

        Assert.True(CourtshipSystem.Intercept(w, suitor, kin[0])); Assert.True(Asks(suitor, kin[0]));
        CourtshipSystem.RefuseSuit(w, w.Courtships.Single(c => c.Incoming && c.SuitorId == suitor.Id));
        Assert.Equal(1, CourtshipSystem.TimesRefused(w, suitor.Id, kin[0].Id)); Assert.Equal(w.Turn, CourtshipSystem.RefusedByHouseIn(w, suitor.Id, mine.Id));
        // refused one hand, he does not come for another of the house a few years on (he came for each in turn)
        w.Turn += 3; Assert.True(CourtshipSystem.Intercept(w, suitor, kin[1])); Assert.False(Asks(suitor, kin[1]));
        // another suitor is not barred by it
        Assert.True(CourtshipSystem.Intercept(w, other, kin[1])); Assert.True(Asks(other, kin[1])); w.Courtships.RemoveAll(c => c.SuitorId == other.Id);
        // ten years on he may ask again, and says he asked before (docs/PERSONA_PLAYTEST.md, D13)
        w.Turn += CourtshipSystem.RefusedYears; Assert.True(CourtshipSystem.Intercept(w, suitor, kin[0])); Assert.True(Asks(suitor, kin[0]));
        Assert.Contains("asked again", w.History.Last().Text);
        Assert.Contains("and refused now will not ask again", Assert.Single(Questions.Of(tc, Content), q => q.Kind == Questions.Suitor).Body);
        // refused a second time, he never asks for that hand again
        CourtshipSystem.RefuseSuit(w, w.Courtships.Single(c => c.Incoming && c.SuitorId == suitor.Id));
        Assert.Equal(CourtshipSystem.RefusedTimes, CourtshipSystem.TimesRefused(w, suitor.Id, kin[0].Id));
        w.Turn += 3 * CourtshipSystem.RefusedYears; Assert.True(CourtshipSystem.Intercept(w, suitor, kin[0])); Assert.False(Asks(suitor, kin[0]));
    }

    // ---------------- lines said again ----------------

    [Fact]
    public void The_bench_left_empty_and_the_senate_seat_left_empty_are_said_again_with_how_long()
    {
        var (_, w, me, _, _) = Start(); Bare(w); int from = w.History.Count;
        for (int y = 0; y < 6; y++)
        {
            w.OfficeWork.Add(new OfficeBusiness { Id = $"hear_{y}", RungId = "bench", HolderId = me.Id, Kind = LadderSystem.Hearing, Turn = w.Turn });
            if (!w.OfficeWork.Any(b => b.Kind == LadderSystem.SeatKind && b.HolderId == me.Id && b.Choice.Length == 0))
                w.OfficeWork.Add(new OfficeBusiness { Id = $"seat_{y}", RungId = "senate", HolderId = me.Id, Kind = LadderSystem.SeatKind, Turn = w.Turn });
            LadderSystem.Tick(w, Offices, Content.Policies); w.Turn++;
        }
        var unheard = Said(w, from, "bench went unheard");
        Assert.Equal(6, unheard.Count);
        Assert.Equal($"The matter before {me.Name}'s bench went unheard last year. It was noticed, and held against the house.", unheard[0]);
        Assert.Equal($"The matter before {me.Name}'s bench went unheard again last year, the second year running. It was held against the house.", unheard[1]);
        Assert.Contains("the sixth year running", unheard[5]);
        Assert.Equal(unheard.Count, unheard.Distinct().Count());
        var absent = Said(w, from, "seen in the Senate");
        Assert.Equal(2, absent.Count);
        Assert.StartsWith($"{me.Name} had not been seen in the Senate for {LadderSystem.AbsentYears} years.", absent[0]);
        Assert.StartsWith($"{me.Name} had still not been seen in the Senate: six years now.", absent[1]);
    }

    [Fact]
    public void A_household_unpaid_two_years_running_is_said_as_one()
    {
        var (tc, w, me, mine, ctx) = Start();
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id)) w.Relationship(c.Id, me.Id).Disposition = 60;
        var steward = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        mine.Duties.Add(new Duty { Role = HouseholdSystem.Steward, HolderId = steward.Id, Since = w.Turn, Reserve = 100000 });
        int from = w.History.Count;
        for (int y = 0; y < 3; y++) { mine.Treasury.Credits = 0; tc.Household.Tick(w, tc.Executor, ctx); w.Turn++; }
        var unpaid = Said(w, from, "could not pay for its household");
        Assert.Equal(3, unpaid.Count);
        Assert.EndsWith("of its people went without, and knew it.", unpaid[0]);
        Assert.StartsWith($"{mine.Name} could not pay for its household again, the second year running: ", unpaid[1]);
        Assert.StartsWith($"{mine.Name} could not pay for its household again, the third year running: ", unpaid[2]);
        // a year paid, and the next unpaid is said as a first again
        mine.Treasury.Credits = 1000; tc.Household.Tick(w, tc.Executor, ctx); w.Turn += 2; mine.Treasury.Credits = 0; tc.Household.Tick(w, tc.Executor, ctx);
        Assert.EndsWith("knew it.", Said(w, from, "could not pay for its household").Last());
    }

    [Fact]
    public void One_of_the_house_buying_into_a_company_is_said_and_buying_more_of_it_is_not()
    {
        var (tc, w, me, mine, _) = Start(); var cs = tc.Companies!; foreach (var co in w.Companies) co.LastDividend = co.Shares;
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == mine.Id)) c.Purse = 0;
        var keen = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id && c.Age >= 18).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        keen.Skills["economics"] = 3; keen.Purse = 60; int from = w.History.Count;
        cs.PrivateHolders(w);
        var first = Assert.Single(CompanySystem.HeldPersonally(w, keen.Id)); Assert.Single(Said(w, from, keen.Name + " bought"));
        keen.Purse = 60; w.Turn++; cs.PrivateHolders(w);
        var now = CompanySystem.HeldPersonally(w, keen.Id); Assert.StartsWith("Bought", keen.LastSpend);
        // more of the company already held is on the card (what they did last), not a line in the chronicle; a new company is
        int newCompanies = now.Count(h => h.Co.Id != first.Co.Id);
        Assert.Equal(1 + newCompanies, Said(w, from, keen.Name + " bought").Count);
    }

    [Fact]
    public void One_of_the_house_who_asks_again_says_it_is_again_and_the_how_manyth_time()
    {
        var (tc, w, me, mine, ctx) = Start();
        var c = new Character { Id = "officer", Name = "Test officer", HouseId = mine.Id, Age = 30, Sex = "male", Ambition = "command_a_fleet", CareerTrack = "military", CareerRank = 1, FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; mine.Members.Add(c.Id); w.Relationship(c.Id, me.Id).Disposition = 30; c.Skills["tactics"] = 9;
        // one fleet under a relative who knows less of war than they do: the command they ask for
        var sitting = new Character { Id = "sitting", Name = "Test sitting", HouseId = mine.Id, Age = 50, Sex = "male", CareerTrack = "military", CareerRank = 1 };
        w.Characters[sitting.Id] = sitting; mine.Members.Add(sitting.Id);
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).ToList(); Assert.NotEmpty(fleets);
        foreach (var f in fleets) f.AdmiralId = me.Id; fleets[0].AdmiralId = sitting.Id;
        // everyone else of the house told not to ask, so that the officer is the only one who asks: a kin request is not made by another of the
        // house within ten years of the same request (the persona playtest, B-21), and Corvin Castellan, who wants a command, would ask first
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && o.Id != c.Id)) w.WorldCounters[AmbitionSystem.HushKey(o.Id)] = int.MaxValue;
        int from = w.History.Count;
        for (int i = 0; i < 2 + AmbitionSystem.AskEvery + 1; i++) { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); }
        var asks = Said(w, from, "Test officer asked");
        Assert.True(asks.Count >= 2, string.Join("\n", asks));
        Assert.DoesNotContain("again", asks[0]);
        Assert.EndsWith(" again: the second time of asking.", asks[1]);
    }

    [Fact]
    public void A_speaker_who_shuts_a_house_out_again_is_said_to_and_a_house_that_petitions_again_is_said_to()
    {
        var (tc, w, me, mine, ctx) = Start();
        var houses = w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != PirateSystem.HouseId && Economy.HeadOf(w, h) != null && PolitySystem.InReach(w, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var h in houses) { w.Relationship(me.Id, Economy.HeadOf(w, h)!.Id).Disposition = 0; w.Relationship(Economy.HeadOf(w, h)!.Id, me.Id).Disposition = 0; }
        var foe = houses[0]; var fh = Economy.HeadOf(w, foe)!; int from = w.History.Count;
        for (int y = 0; y < 2; y++)
        {
            w.Turn++; w.Relationship(me.Id, fh.Id).Disposition = -40; w.Relationship(fh.Id, me.Id).Disposition = -40;
            w.Offices.RemoveAll(o => o.OfficeId == "speaker" || o.CharacterId == me.Id);
            w.Offices.Add(new OfficeHolding { OfficeId = "speaker", HouseId = me.HouseId, CharacterId = me.Id, SinceTurn = w.Turn });
            w.OfficeWork.RemoveAll(b => b.Kind == LadderSystem.Charge); LadderSystem.Tick(w, Offices, Content.Policies);
            Assert.Equal(foe.Id, LadderSystem.DutyOf(w, me.Id, LadderSystem.Charge)!.HouseA);
            Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.Charge, LadderSystem.Silence, Offices, Content.Policies), ctx));
        }
        var shut = Said(w, from, "no day in the Senate");
        Assert.Equal(new[] { $"{me.Name} gave {foe.Name} no day in the Senate this year.", $"{me.Name} gave {foe.Name} no day in the Senate again this year, for the second time." }, shut);

        // a house turned away by the chamber that petitions again is said to ask again
        var prog = tc.Progression!; var asker = houses[1]; var head = Economy.HeadOf(w, asker)!; asker.Title = Title.Baron;
        foreach (var open in w.Motions.Where(x => x.Open).ToList()) w.Motions.Remove(open);
        var m = prog.Petition(w, head.Id); Assert.NotNull(m); w.Motions.Remove(m!); w.Turn += ProgressionSystem.AskAgainYears;
        Assert.NotNull(prog.Petition(w, head.Id));
        var said = w.News.Where(n => n.Text.StartsWith($"{asker.Name} petitions the Senate for the rank of", StringComparison.Ordinal)).Select(n => n.Text).ToList();
        Assert.Equal(2, said.Count); Assert.DoesNotContain("again", said[0]); Assert.Contains(" again, the second time of asking.", said[1]);
    }

    [Fact]
    public void Office_business_left_undone_year_after_year_is_said_as_a_run()
    {
        var (_, w, me, _, _) = Start(); Bare(w); int from = w.History.Count;
        foreach (int y in new[] { 0, 1, 2, 4 })   // three years running, a year done, and left again
        {
            while (w.Turn < 10 + y) { LadderSystem.Tick(w, Offices, Content.Policies); w.Turn++; }
            w.OfficeWork.Add(new OfficeBusiness { Id = $"work_{y}", RungId = "aedile", HolderId = me.Id, Kind = "test_work", Turn = w.Turn });
            w.OfficeWork.Add(new OfficeBusiness { Id = $"more_{y}", RungId = "aedile", HolderId = me.Id, Kind = "test_work", Turn = w.Turn });
            LadderSystem.Tick(w, Offices, Content.Policies); w.Turn++;
        }
        var undone = Said(w, from, "office went undone");
        Assert.Equal(4, undone.Count);   // told once a year, though two pieces of it were left
        Assert.Equal($"The business of {me.Name}'s office went undone last year, and the clerks closed it. It was noticed.", undone[0]);
        Assert.Equal($"The business of {me.Name}'s office went undone again last year, the second year running, and the clerks closed it.", undone[1]);
        Assert.Contains("the third year running", undone[2]);
        Assert.Equal(undone[0], undone[3]);   // the run was broken
    }

    private static Character Kin(World w, House h, Character head, string id, int regard)
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 30, Sex = "male", MotherId = head.Sex == "female" ? head.Id : "", FatherId = head.Sex == "female" ? "" : head.Id };
        c.Skills["discipline"] = 3; w.Characters[id] = c; h.Members.Add(id); w.Relationship(id, head.Id).Disposition = regard; return c;
    }
    private static void Alone(World w, House mine, Character me) { foreach (var c in w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id).ToList()) c.Alive = false; }

    [Fact]
    public void A_patron_who_takes_the_same_junior_up_a_second_time_is_said_to_take_them_up_again()
    {
        var (_, w, me, mine, _) = Start(); Alone(w, mine, me);
        var clerk = Kin(w, mine, me, "clerk", 40); w.Relationship(me.Id, clerk.Id).Bond = BondType.Blood; clerk.CareerTrack = "stewardship"; clerk.CareerRank = 0; clerk.Age = 40;
        var senior = LadderSystem.Above(w, clerk)!; w.Relationship(senior.Id, clerk.Id).Disposition = 0; int from = w.History.Count;
        void Year(int n)
        {
            w.OfficeWork.Add(new OfficeBusiness { Id = $"ledgers_e_{n}", RungId = LadderSystem.Ledgers, HolderId = clerk.Id, Kind = LadderSystem.Ledgers, Turn = w.Turn, SubjectId = senior.Id });
            LadderSystem.DecideDuty(w, Offices, Content.Policies, clerk, LadderSystem.Ledgers, LadderSystem.Useful);
        }
        for (int y = 1; y <= 5; y++) Year(y);
        Assert.Equal(senior.Id, clerk.PatronId);
        // the patron was lost a while (gone from the Reach, say) and is back: the junior is taken up again, and it is said so
        clerk.PatronId = ""; Year(6);
        Assert.Equal(senior.Id, clerk.PatronId); Assert.Equal(2, w.Counter(LadderSystem.TakenUpKey(clerk.Id, senior.Id)));
        var said = Said(w, from, $"took {clerk.Name} up");
        Assert.Equal(new[] { $"{senior.Name} took {clerk.Name} up. Where {senior.Name} went from now on, {clerk.Name} went too.",
            $"{senior.Name} took {clerk.Name} up again, the second time. Where {senior.Name} went, {clerk.Name} went too." }, said);
    }

    [Fact]
    public void An_elder_who_sits_the_same_two_down_again_is_said_to_do_it_again()
    {
        var (_, w, me, mine, _) = Start(); Alone(w, mine, me);
        var e = Kin(w, mine, me, "elder", 60); e.Age = 70; e.Health = 80; e.Flags.Add(LifeSystem.RetiredChar); e.Life = new Life(); Assert.Equal(e.Id, LifeSystem.ElderOf(w, mine)!.Id);
        var a = Kin(w, mine, me, "a_kin", 40); var b = Kin(w, mine, me, "b_kin", 40); int from = w.History.Count;
        for (int y = 0; y < 8 && w.Counter(LifeSystem.SatDownKey(e.Id, a.Id, b.Id)) < 3; y++) { e.Health = 100; e.Flags.Remove(LifeSystem.IllChar);   // a year the elder is ill, nobody is sat down
            w.Relationship(a.Id, b.Id).Disposition = -30; w.Relationship(b.Id, a.Id).Disposition = -10; LifeSystem.Tick(w, Content); w.Turn++; }
        var said = Said(w, from, "down together");
        Assert.Equal(3, said.Count); Assert.Equal(3, w.Counter(LifeSystem.SatDownKey(e.Id, a.Id, b.Id)));
        Assert.Equal($"{e.Name} sat {a.Name} and {b.Name} down together, and it was better between them than it was.", said[0]);
        Assert.Equal($"{e.Name} sat {a.Name} and {b.Name} down together again, the second time. It was a little better between them.", said[1]);
        Assert.Contains("again, the third time", said[2]);
    }

    [Fact]
    public void A_want_thwarted_for_years_is_told_once_and_then_not_again_for_six_years()
    {
        var (tc, w, me, mine, ctx) = Start();
        var c = new Character { Id = "clerk", Name = "Test clerk", HouseId = mine.Id, Age = 30, Sex = "male", Ambition = "master_the_senate", CareerTrack = "law", CareerRank = 0, FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; mine.Members.Add(c.Id); w.Relationship(c.Id, me.Id).Disposition = 30; int from = w.History.Count;
        for (int i = 0; i < AmbitionSystem.ThwartedAfter + 3 * AmbitionSystem.ThwartedToldEvery; i++)
        {
            w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); c.CareerRank = 0; c.Skills.Clear();
            if (c.Pursuit!.Request.Length > 0) tc.Ambitions.Answer(w, me, c, false, tc.Executor, ctx);
        }
        var told = w.History.Skip(from).Where(h => h.Text.Contains("no nearer it", StringComparison.Ordinal)).ToList();
        Assert.True(told.Count >= 2, string.Join("\n", told.Select(h => h.Text)));
        Assert.StartsWith($"{c.Name} had wanted ", told[0].Text);
        Assert.All(told.Skip(1), h => Assert.StartsWith($"{c.Name} still wanted ", h.Text));
        for (int i = 1; i < told.Count; i++) Assert.True(told[i].Turn - told[i - 1].Turn >= AmbitionSystem.ThwartedToldEvery, $"told in {told[i - 1].Turn} and {told[i].Turn}");
    }

    // ---------------- alerts ----------------

    [Theory]
    [InlineData(0, 100, true)]      // never told
    [InlineData(100, 100, false)]
    [InlineData(100, 105, false)]   // the worlds grew a little: it is not news
    [InlineData(100, 110, true)]    // by a tenth
    [InlineData(100, 89, true)]     // a world lost
    [InlineData(2000, 2150, false)]
    public void The_muster_cap_is_said_again_only_when_it_has_moved_by_a_tenth(int told, int cap, bool news) => Assert.Equal(news, Economy.MusterNews(told, cap));

    // ---------------- the thing a report is about (what remained of A4 by the events audit's count) ----------------

    private static string Facts(World w, string eventId) => ReportFacts.For(w, Content.Events.First(e => e.Id == eventId), Content);

    [Fact]
    public void A_report_of_a_nation_beyond_the_rim_names_the_nation_and_what_of_it()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); w.BeyondVaries = false;
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        var n = w.Nation("thessar")!; var d = Content.Nations.Def("thessar")!; string was = n.Ruler!.Name; n.Ruler.Age = 79;
        for (int t = 0; t < 30 && w.Counter(NationSystem.SuccessionsCounter) == 0; t++) { w.Turn++; ns.Tick(w); }
        // a new ruler: which nation, who died and who follows, as the chronicle has it
        Assert.Contains(NationSystem.SuccessionFlag + ":thessar", w.WorldFlags);
        Assert.StartsWith($"{d.RulerTitle} {was} of {Counted.Mid(d.Name)} was dead", Facts(w, "a_new_hand_beyond_the_rim"));
        w.Turn++; ns.Tick(w); Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(NationSystem.SuccessionFlag, StringComparison.Ordinal));   // struck out with the year's news

        // a white peace: with whom
        w.WorldFlags.Add("white_peace:thessar"); w.Log($"A white peace with {Counted.Mid(d.Name)}: every world goes back to whoever had it before the war, and nobody pays anybody.");
        Assert.StartsWith($"A white peace with {Counted.Mid(d.Name)}", Facts(w, "a_white_peace"));
        // a world of the Reach taken: which world, and whose it was
        var mine = w.House(w.Protagonist!.HouseId)!; var other = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet));
        var world = w.HoldingsOf(other.Id).First(x => x.IsPlanet); world.OwnerId = n.HouseId; world.FormerOwnerId = other.Id; w.HoldingsChanged();
        w.WorldFlags.Add("reach_world_occupied:thessar");
        Assert.Equal($"{d.Name} holds a world of the Reach: {world.Name}, of {other.Name}.", Facts(w, "a_world_of_the_reach_is_taken"));
        // a host through the march: whose, and where it is bound
        w.WorldFlags.Add("nation_host_sails:thessar");
        Assert.StartsWith($"The host of {Counted.Mid(d.Name)} is bound for", Facts(w, "the_host_is_through_the_march"));
    }

    [Fact]
    public void A_report_of_a_battle_fought_a_day_with_no_hearing_a_company_floated_or_a_skill_mastered_names_it()
    {
        var (_, w, me, mine, _) = Start(); var foe = Others(w, mine)[0];
        // the butcher's bill: the last battle the house fought, won or lost
        w.Battles.Add(new BattleRecord { Turn = w.Turn, Place = "Test Reach", AttackerId = mine.Id, DefenderId = foe.Id, WinnerId = foe.Id, AttackerHulls = 6, DefenderHulls = 4, AttackerLost = 3, DefenderLost = 1 });
        Assert.StartsWith($"The battle of Test Reach, year {Math.Max(1, w.Turn - 1)}: your 6 hulls against 4 of {foe.Name}. You lost 3 hulls, they lost 1 hull.", Facts(w, "the_butchers_bill"));   // one count of hulls lost, in words, on every screen (round 1, D-03)
        // no day in the Senate: who gave it
        string shut = $"Test Speaker, speaker of the senate, gives {mine.Name} no day in the Senate this year.";
        w.Log(shut); Assert.Equal(shut + " What your house had moved waits a year.", Facts(w, "no_day_in_the_senate"));
        // a company floated by another house: which, and whose
        var co = w.Companies.FirstOrDefault(c => c.ControllerId.Length > 0 && c.ControllerId != mine.Id);
        if (co != null) { co.LastFloat = w.Turn; Assert.Contains($"{co.Name}, of {w.House(co.ControllerId)!.Name}", Facts(w, "a_rival_lists")); }
        // a skill mastered: which, and how far
        string line = $"{me.Name} is skilled in tactics now, at 7 of 10."; w.Log(line); Assert.Equal(line, Facts(w, "the_work_of_years"));
    }
}
