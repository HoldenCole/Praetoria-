using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 2, area D (offices, elections and the courts): the consulship as an office with a Consul tab of
/// its own (D-01); an office is the person's, and a dead consul's chair is filled by a suffect (D-02); one person, one rung at a count
/// (D-03); every one elected sits, or the reason is said (D-04); one barred leaves a commission the same day (D-05); the count's alert
/// and the watch say the true year (D-07 to D-09); calling in what is owed is once a year (D-10); coin at the consuls' count is written
/// down where the law forbids it (D-12); a rough forecast for every house (D-13); kinds of case that rotate (D-14); hearing choices
/// that differ (D-15); the risk on the button (D-16); the true refusal (D-17, D-18); a kept duty done (D-19); the case named
/// plaintiff first (D-22); a pleading said for this praetor (D-23); damages said as paid (D-24); a box before standing (D-25); the
/// count's news an office's (D-26); and the governor's seat whose answers differ (D-27).</summary>
public class R2OfficesDTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Candidacies.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        mine.Treasury.Credits = 100; mine.Treasury.Influence = 8; w.PoolsFor(me.Id).Influence = 8;
        return (tc, w, me, mine, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && w.Wars.All(x => !x.Between(mine.Id, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 45, Sex = "male", CareerTrack = "law", CareerRank = 3 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Sit(World w, Character c, string rung = LadderSystem.Praetor) { w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = rung, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn }); }
    private static OfficeDef Def(string id) => Offices.Def(id)!;
    /// <summary>A year that is not the consuls' count, nor the ladder's.</summary>
    private static void OffYear(World w) { while (w.Turn % ElectionSystem.Every == 0 || w.Turn % Offices.LadderEvery == 0) w.Turn++; }

    // ---------------- D-02: an office is the person's; a dead consul's chair is filled by a suffect ----------------

    [Fact]
    public void D02_a_dead_consuls_chair_falls_vacant_and_a_suffect_is_elected_at_the_years_end_for_the_rest_of_the_term()
    {
        var (tc, w, me, mine, _) = Start(); OffYear(w); var others = Others(w, mine);
        var consul = Person(w, others[0], "dead_consul"); var heir = Person(w, others[0], "his_heir");
        foreach (var h in w.Offices.Where(o => o.OfficeId.StartsWith("consul", StringComparison.Ordinal)).ToList()) w.Offices.Remove(h);
        OfficeSystem.Grant(w, Def("consul_senior"), others[0].Id, consul); int was = w.Turn - 3; OfficeSystem.Holding(w, "consul_senior")!.SinceTurn = was;
        consul.Alive = false;
        OfficeSystem.Deaths(w, Offices);
        // the chair is empty: it does not pass to the heir of the house
        Assert.Null(OfficeSystem.Holding(w, "consul_senior")); Assert.DoesNotContain("office:consul_senior", heir.Flags);
        Assert.Single(ElectionSystem.SuffectChairs(w, Offices));
        // at the year's end the Senate elects a suffect, who sits from this year
        Func<string, int> weight = id => tc.Senate.Weight(w, id);
        if (ElectionSystem.Nominees(w, Offices, weight).All(n => OfficeSystem.HolderHouse(w, "consul_junior") == n.houseId)) w.WorldFlags.Add(ElectionSystem.StandFlag(mine.Id));
        ElectionSystem.HoldSuffect(w, Offices, weight);
        var seated = OfficeSystem.Holding(w, "consul_senior"); Assert.NotNull(seated);
        Assert.Equal(w.Turn, seated!.SinceTurn);
        Assert.Contains(w.ConsulCounts, c => c.Suffect && c.Won && c.Turn == w.Turn && c.HouseId == seated.HouseId);
        Assert.Empty(ElectionSystem.SuffectChairs(w, Offices));
        // the year in brief calls it what it is
        w.Turn++; Assert.Contains(YearInBrief.For(w, Content).Select(l => l.Text), t => t.StartsWith("The suffect consul, for the rest of the term", StringComparison.Ordinal));
    }

    [Fact]
    public void D02_a_commission_does_not_pass_with_the_house_and_under_a_throne_no_suffect_is_elected()
    {
        var (tc, w, me, mine, _) = Start(); OffYear(w); var others = Others(w, mine);
        var speaker = Person(w, others[1], "the_speaker"); Person(w, others[1], "speakers_kin");
        OfficeSystem.Grant(w, Def("speaker"), others[1].Id, speaker); speaker.Alive = false;
        OfficeSystem.Tick(w, Offices);
        Assert.Null(OfficeSystem.Holding(w, "speaker"));
        // under a throne the Emperor's house holds every office by the throne: no suffect is called for
        var (tc2, w2, _, mine2, _) = Start(); OffYear(w2); var o2 = Others(w2, mine2); var c2 = Person(w2, o2[0], "imp_consul");
        foreach (var h in w2.Offices.Where(o => o.OfficeId.StartsWith("consul", StringComparison.Ordinal)).ToList()) w2.Offices.Remove(h);
        OfficeSystem.Grant(w2, Def("consul_senior"), o2[0].Id, c2); c2.Alive = false; w2.Era = "imperium";
        OfficeSystem.Deaths(w2, Offices);
        Assert.Empty(ElectionSystem.SuffectChairs(w2, Offices));
        ElectionSystem.HoldSuffect(w2, Offices, id => tc2.Senate.Weight(w2, id));
        Assert.DoesNotContain(w2.ConsulCounts, c => c.Suffect);
    }

    // ---------------- D-03: one person, one rung at a count ----------------

    [Fact]
    public void D03_nobody_stands_for_two_rungs_at_one_count_nor_for_consul_the_year_they_stood_for_a_rung()
    {
        var (tc, w, me, mine, _) = Start(); while (w.Turn % Offices.LadderEvery != 0) w.Turn++;
        LadderSystem.Hold(w, Offices, id => tc.Senate.Weight(w, id));
        Assert.NotEmpty(w.Counts);
        foreach (var g in w.Counts.GroupBy(r => r.CharacterId)) Assert.Single(g.Select(r => r.RungId).Distinct());
        // one who stood at this year's count is not the house's candidate for consul as well
        var stood = w.Counts.First(); var house = w.House(stood.HouseId)!;
        var cand = OfficeSystem.Candidate(w, Def("consul_senior"), house.Id); Assert.NotEqual(stood.CharacterId, cand?.Id);
    }

    // ---------------- D-04: every one elected sits, or the reason is said ----------------

    [Fact]
    public void D04_one_too_frail_to_sit_does_not_stand_and_an_empty_seat_says_why()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine); var frail = Person(w, others[0], "frail_one"); frail.Flags.Add(LifeSystem.FrailChar);
        Assert.Equal($"{Pronoun.Says(w, frail, "are", "is")} too frail to sit", LadderSystem.Bar(w, Offices, frail, Offices.Rung(LadderSystem.Quaestor)));   // he or she, or the name, never "they" (the persona loop, round 2, A-01)
        var dead = Person(w, others[1], "dead_quaestor"); dead.Alive = false;
        w.Counts.Add(new CountRecord { Turn = w.Turn, RungId = LadderSystem.Quaestor, Rung = "Quaestor", CharacterId = dead.Id, Name = dead.Name, HouseId = others[1].Id, Votes = 30, Won = true });
        var empty = Assert.Single(LadderSystem.EmptySeats(w, LadderSystem.Quaestor)); Assert.Equal(dead.Id, empty.who.CharacterId); Assert.Equal("he died", empty.why);
    }

    // ---------------- D-05: one barred leaves a commission the same day ----------------

    [Fact]
    public void D05_one_put_out_of_office_and_barred_leaves_the_speakership_the_same_day()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine); var ulric = Person(w, others[0], "ulric");
        OfficeSystem.Grant(w, Def("speaker"), others[0].Id, ulric); Assert.NotNull(OfficeSystem.Holding(w, "speaker"));
        w.WorldCounters[LadderSystem.BarredKey(ulric.Id)] = w.Turn + 5;
        OfficeSystem.Barred(w, Offices, ulric);
        Assert.Null(OfficeSystem.Holding(w, "speaker"));
        Assert.Contains(w.History, h => h.Text.Contains("barred him from office until year " + (w.Turn + 5)));
    }

    // ---------------- D-07 to D-09: the count's alert and the watch say the true year ----------------

    [Fact]
    public void D07_the_consuls_count_alert_names_the_year_of_the_count()
    {
        var (tc, w, _, _, _) = Start(); while (ElectionSystem.CountIn(w) != 1) w.Turn++;
        w.WorldFlags.Add("election_near");
        var alerts = Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression);
        var a = Assert.Single(alerts, x => x.Text.StartsWith("The consuls are elected", StringComparison.Ordinal));
        Assert.Contains($"at the end of next year, year {w.Turn + 1}", a.Text); Assert.DoesNotContain("turn's end", a.Text);
    }

    [Fact]
    public void D08_D09_the_watch_says_why_nobody_stands_and_counts_an_age_from_the_year_it_is_read_in()
    {
        var (_, w, me, mine, _) = Start(); while (LadderSystem.CountIn(w, Offices) != ElectionWatches.Ahead) w.Turn++;
        foreach (var r in Offices.Rungs) if (!me.Cursus.Contains(r.Id)) me.Cursus.Add(r.Id);
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id)) c.Age = Math.Min(c.Age, 10);
        var watch = Assert.Single(ElectionWatches.Of(w, Offices), x => x.Kind == "ladder");
        Assert.Contains("no rung of this count is left to you", watch.Says); Assert.DoesNotContain("of an age to stand", watch.Says);
        // read at the year's end, once the year's birthdays are had, an age is counted from the coming year
        var young = new Character { Id = "y", Name = "Young", Age = 20 };
        Assert.Equal(w.Turn + 5, ElectionWatches.YearOfAge(w, young, 25));
        Assert.Equal(w.Turn + 6, ElectionWatches.YearOfAge(w, young, 25, ended: true));
    }

    // ---------------- D-10: calling in what is owed is once a year ----------------

    [Fact]
    public void D10_calling_in_what_is_owed_is_once_a_year_and_the_plate_says_so()
    {
        var (_, w, me, mine, _) = Start(); w.Turn = Math.Max(w.Turn, 1);
        w.Candidacies.Add(new Candidacy { CharacterId = me.Id, RungId = LadderSystem.Quaestor });
        Assert.Null(LadderSystem.BackRefusal(w, me, me));
        LadderSystem.Back(w, me, me);
        Assert.Equal(LadderSystem.CalledIn, LadderSystem.BackRefusal(w, me, me));
        w.Turn++;
        Assert.Null(LadderSystem.BackRefusal(w, me, me));
    }

    // ---------------- D-12, D-13: coin at the consuls' count; a rough forecast ----------------

    [Fact]
    public void D12_coin_at_the_consuls_count_is_written_on_the_record_where_the_law_forbids_it()
    {
        var (_, w, me, mine, _) = Start();
        LadderSystem.BoughtConsulVotes(w, mine, mine.Id); LadderSystem.BoughtConsulVotes(w, mine, mine.Id);
        var deed = Assert.Single(w.OfficeRecord, d => d.RungId == LadderSystem.ConsulCount);
        Assert.Equal(Economy.HeadOf(w, mine)!.Id, deed.CharacterId); Assert.Equal(LadderSystem.BoughtElection, deed.What);
        Assert.Contains("goes on the record as votes bought", SenateActs.RecordedWarning);
    }

    [Fact]
    public void D13_a_house_without_a_house_at_the_capital_hears_a_rough_forecast()
    {
        var (tc, w, me, mine, _) = Start(); var rung = Offices.Rung(LadderSystem.Quaestor)!;
        var kin = Person(w, mine, "young_kin"); kin.Age = 30; kin.CareerRank = 2; Assert.Null(LadderSystem.Bar(w, Offices, kin, rung));
        Assert.Equal(("unknown", "The clerks have not heard the name yet."), LadderSystem.RoughForecast(w, Offices, rung, kin, id => tc.Senate.Weight(w, id)));
        w.Candidacies.Add(new Candidacy { CharacterId = kin.Id, RungId = rung.Id });
        var (word, says) = LadderSystem.RoughForecast(w, Offices, rung, kin, id => tc.Senate.Weight(w, id));
        Assert.Contains(word, new[] { "likely elected", "on the edge", "unlikely" });
        Assert.StartsWith($"By what the clerks hear, {kin.Name} ", says); Assert.Contains("for " + Counted.Word(rung.Seats), says);
        Assert.DoesNotContain("(s)", says);
    }

    // ---------------- D-15 to D-19: the hearing, the risk, the refusals, a kept duty ----------------

    [Fact]
    public void D15_the_hearings_two_choices_differ_and_a_favour_where_the_friend_has_the_law_is_named_so()
    {
        var hearing = new OfficeBusiness { Kind = LadderSystem.Hearing, RightId = LadderSystem.Estate };
        Assert.Equal(new[] { LadderSystem.Law, LadderSystem.ForHouse }, LadderSystem.ChoicesOf(Offices, hearing));
        hearing.RightId = "some_house";
        Assert.Equal(new[] { LadderSystem.Law, LadderSystem.ForEstate }, LadderSystem.ChoicesOf(Offices, hearing));
        Assert.Equal("Rule for a friend", LadderSystem.BusinessLabel(LadderSystem.Friend));
    }

    [Fact]
    public void D16_D17_D18_the_risk_is_first_on_the_button_and_a_refusal_says_the_true_reason()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine);
        Sit(w, me);
        var gift = new OfficeBusiness { Id = "biz_gift", RungId = LadderSystem.Praetor, HolderId = me.Id, Kind = LadderSystem.Case, Turn = w.Turn, HouseA = others[0].Id, HouseB = others[1].Id, RightId = others[0].Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10 };
        w.OfficeWork.Add(gift);
        var chips = LadderSystem.StakesOf(w, Content, gift, LadderSystem.Gift);
        Assert.Equal("chance", chips[0].Kind); Assert.Equal("1 in 3: " + LadderSystem.OutOfOffice, chips[0].Figure); Assert.False(chips[0].Good);
        w.OfficeWork.Clear();
        // the quaestor's accounts: the one reason that is true
        Sit(w, me, LadderSystem.Quaestor);
        var acc = new OfficeBusiness { Id = "biz_acc", RungId = LadderSystem.Quaestor, HolderId = me.Id, Kind = LadderSystem.Accounts, Turn = w.Turn, Record = LadderSystem.PurseEmpty };
        w.OfficeWork.Add(acc);
        Assert.StartsWith("the capital's purse holds less than", LadderSystem.DecideRefusal(w, me, LadderSystem.Relief));
        acc.Record = LadderSystem.NoLawlessRegion;
        Assert.Equal("no region is lawless enough to need it this year", LadderSystem.DecideRefusal(w, me, LadderSystem.Relief));
        w.OfficeWork.Clear();
        // the aedile's works: no lanes to repair where none are lawless
        Sit(w, me, LadderSystem.Aedile); me.Purse = 100;
        var works = new OfficeBusiness { Id = "biz_works", RungId = LadderSystem.Aedile, HolderId = me.Id, Kind = LadderSystem.Works, Turn = w.Turn, RegionId = "" };
        w.OfficeWork.Add(works);
        Assert.Equal("no lanes of the Reach are lawless enough to want repair this year", LadderSystem.DecideRefusal(w, me, LadderSystem.Lanes));
        Assert.Contains("No lanes of the Reach are lawless enough", LadderSystem.Says(w, Offices, works));
        // D-19: the lanes kept, where none want repair: grain is done instead, and the question does not wait
        mine.StandingDuties[LadderSystem.Works] = LadderSystem.Lanes;
        var (choice, refusal) = LadderSystem.KeptFor(w, Offices, me, works);
        Assert.Equal(LadderSystem.Grain, choice); Assert.Null(refusal);
        me.Purse = 0;
        Assert.Equal((LadderSystem.Nothing, (string?)null), LadderSystem.KeptFor(w, Offices, me, works));
    }

    // ---------------- D-21 to D-24: the words of the suits ----------------

    // ---------------- D-11: a house standing alone is of its bench ----------------

    [Fact]
    public void D11_a_nominee_standing_alone_is_said_of_its_bench_not_independent()
    {
        var (tc, w, me, mine, _) = Start(); var bench = FactionSystem.Of(w, mine.Id);
        Assert.NotNull(bench);
        w.WorldFlags.Add(ElectionSystem.StandFlag(mine.Id));
        var card = CourtProjection.Build(tc, Content).Senate?.Election; Assert.NotNull(card);
        var ours = card!.Nominees.FirstOrDefault(n => n.HouseId == mine.Id);
        if (ours.HouseId == mine.Id) { Assert.NotEqual("independent", ours.Party); Assert.StartsWith(bench!.Name, ours.Party); }
    }

    // ---------------- D-14: kinds of case that rotate, and never the same two houses and kind in a term ----------------

    [Fact]
    public void D14_the_bench_draws_up_cases_of_more_than_one_kind_and_never_the_same_two_houses_and_kind_in_a_term()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine);
        var heads = w.Houses.Values.Select(h => Economy.HeadOf(w, h)).Where(c => c != null).Select(c => c!).ToList();
        foreach (var a in heads) foreach (var b in heads) if (a.Id != b.Id) w.Relationship(a.Id, b.Id).Disposition = -60;
        var judge = Person(w, others[^1], "d14_judge", "Just");
        var seen = new HashSet<string>(); var last = new Dictionary<string, int>(); var heard = new List<string>();
        for (int y = 0; y < 12; y++)
        {
            Sit(w, judge);
            LadderSystem.Tick(w, Offices, Content.Policies);
            foreach (var b in w.OfficeWork.Where(b => b.Kind == LadderSystem.Case && b.HouseA.Length > 0 && !b.Held && seen.Add(b.Id)).ToList())
            {
                string key = string.Join("|", new[] { b.HouseA, b.HouseB }.OrderBy(x => x, StringComparer.Ordinal)) + ":" + b.Matter;
                if (last.TryGetValue(key, out int at)) Assert.True(b.Turn - at >= LadderSystem.SuitYears, $"{key} again after {b.Turn - at} years");
                last[key] = b.Turn;
                if (b.HolderId == judge.Id) heard.Add(b.Matter);
            }
            w.Turn++;
        }
        Assert.NotEmpty(last);
        if (heard.Count >= 3) Assert.True(heard.Distinct().Count() >= 2, "the praetor heard only " + string.Join(", ", heard));
        // every new kind is said in its own words, with its stake
        foreach (var kind in new[] { LadderSystem.Prize, LadderSystem.Charter, LadderSystem.Violence, LadderSystem.AppealMatter })
        {
            var b = new OfficeBusiness { Id = "d14_" + kind, Kind = LadderSystem.Case, HolderId = judge.Id, HouseA = others[0].Id, HouseB = others[1].Id, RightId = others[0].Id, PlaintiffId = others[0].Id, Matter = kind, Weight = LadderSystem.Plain, Stake = 10 };
            string says = LadderSystem.Says(w, Offices, b);
            // the plaintiff named before the defendant, in whichever telling tells it (the owner's playtest of 2026-12-16 gave the card a scene)
            Assert.True(says.IndexOf(others[0].Name, StringComparison.Ordinal) is >= 0 and var at && at < says.IndexOf(others[1].Name, StringComparison.Ordinal), says);
            Assert.Contains(Money.Credits(10) + " turn on it", says);
        }
    }

    // ---------------- D-20, D-22, D-23: the works said true; a case named plaintiff first; a pleading said for its praetor ----------------

    [Fact]
    public void D20_the_works_say_where_your_houses_worlds_are_only_where_they_are()
    {
        var (_, w, me, mine, _) = Start(); Sit(w, me, LadderSystem.Aedile);
        var lawless = w.Regions.OrderBy(kv => kv.Key, StringComparer.Ordinal).First(); lawless.Value.Lawlessness = 40;
        var b = new OfficeBusiness { Id = "d20", RungId = LadderSystem.Aedile, HolderId = me.Id, Kind = LadderSystem.Works, Turn = w.Turn, RegionId = lawless.Key };
        bool home = w.HoldingsOf(mine.Id).Where(h => h.IsPlanet).Any(h => w.Galaxy?.System(h.SystemId)?.RegionId == lawless.Key);
        string says = LadderSystem.Says(w, Offices, b);
        Assert.Contains("falls by " + LadderSystem.ReliefBy, says);
        if (!home) Assert.DoesNotContain("where your house's worlds are", says);
    }

    [Fact]
    public void D22_D23_a_suit_against_the_house_is_named_plaintiff_first_and_the_pleading_is_said_for_its_praetor()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine); var them = others[0];
        var heads = w.Houses.Values.Select(h => Economy.HeadOf(w, h)).Where(c => c != null).Select(c => c!).ToList();
        foreach (var a in heads) foreach (var c in heads) if (a.Id != c.Id) w.Relationship(a.Id, c.Id).Disposition = 20;
        var judge = Person(w, others[2], "d22_judge", "Just"); Sit(w, judge); them.Treasury.Credits = 100;
        var b = new OfficeBusiness { Id = "case_d22", RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = mine.Id,
            RightId = mine.Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10, Held = true, PlaintiffId = them.Id };
        w.OfficeWork.Add(b);
        // D-23: the pleading for this praetor: one who rules on the law needs no pleader to keep him to it
        var pleader = LadderSystem.Advocate(w, mine.Id) ?? me; string pleads = LadderSystem.PleadSays(w, b, pleader);
        Assert.Contains($"against {them.Name}'s ", pleads); Assert.DoesNotContain("partial praetor", pleads);
        if (LadderSystem.Inclination(w, judge, b) == LadderSystem.Law) Assert.Contains($"{judge.Name} would rule on the law as it stands", pleads);
        // D-22: the ruling keeps who brought it, and the report names the plaintiff first, whoever won
        LadderSystem.Tick(w, Offices, Content.Policies);
        var j = w.Judgments.Last(x => x.Kind == "suit"); Assert.Equal(them.Id, j.PlaintiffId);
        string ev = j.WinnerId == mine.Id ? "the_court_finds_for_you" : "the_court_finds_against_you";
        Assert.StartsWith($"The case: {them.Name} against {mine.Name}", ReportFacts.For(w, Content.Events.First(e => e.Id == ev), Content));
    }

    [Fact]
    public void D21_half_of_an_odd_stake_is_about_half()
    {
        Assert.Equal("half", LadderSystem.HalfWord(10)); Assert.Equal("about half", LadderSystem.HalfWord(5));
    }

    [Fact]
    public void D24_damages_are_said_as_they_were_paid()
    {
        var (_, w, me, mine, _) = Start(); var them = Others(w, mine)[0];
        w.WorldFlags.Add("case_won");
        w.Judgments.Add(new JudgmentRecord { Turn = w.Turn, Kind = "suit", WinnerId = mine.Id, LoserId = them.Id, Sum = 0, Set = 15, Matter = "debt" });
        Assert.Equal($"{them.Name} has paid nothing of the {Money.Credits(15)} owed, for its treasury was empty", Said.DamagesPaidSays(w));
        w.Judgments[^1].Sum = 15;
        Assert.Equal($"Damages of {Money.Credits(15)} have been paid over", Said.DamagesPaidSays(w));
        w.WorldFlags.Remove("case_won"); w.WorldFlags.Add("case_lost");
        w.Judgments.Add(new JudgmentRecord { Turn = w.Turn, Kind = "suit", WinnerId = them.Id, LoserId = mine.Id, Sum = 4, Set = 10, Matter = "debt" });
        Assert.StartsWith(Money.Credits(4) + " of the " + Money.Credits(10) + " owed", Said.DamagesPaidSays(w));
    }

    // ---------------- D-25, D-26: a box before standing; the count's news ----------------

    [Fact]
    public void D25_standing_and_buying_a_house_at_the_capital_say_their_cost_first()
    {
        var (tc, w, me, mine, _) = Start();
        Assert.StartsWith($"It costs {ElectionSystem.StandInfluence} influence, and cannot be taken back.", StandAsk.Consul(w, Offices, id => tc.Senate.Weight(w, id)));
        string rung = StandAsk.Rung(w, Offices, Offices.Rung(LadderSystem.Quaestor)!);
        Assert.StartsWith($"It costs {LadderSystem.StandInfluence} influence", rung); Assert.Contains($"end of year {w.Turn + LadderSystem.CountIn(w, Offices)}", rung);
        Assert.StartsWith(Money.Credits(WealthSystem.TownHouseCost(w, me)) + " from the house's treasury", StandAsk.TownHouse(w, me, false));
    }

    [Fact]
    public void D26_the_news_of_a_count_is_an_offices_alert_and_opens_the_ladder()
    {
        var w = new World();
        var a = Alerts.FromNews(w, new NewsItem { Tone = "info", Text = "The Reach has elected its magistrates.", Target = LadderSystem.CountGo });
        Assert.Equal(Alerts.Office, a.Kind); Assert.Equal("senate:ladder", a.Go);
    }

    // ---------------- D-27: the governor's seat ----------------

    [Fact]
    public void D27_each_answer_of_the_governors_seat_buys_something_different()
    {
        var ev = Content.Events.First(e => e.Id == "the_governors_seat");
        var justly = ev.Choices.Single(c => c.Id == "govern_justly"); var efficiently = ev.Choices.Single(c => c.Id == "govern_efficiently");
        Assert.Contains(justly.Effects, e => e is AdjustLegitimacyEffect);
        Assert.Contains(justly.Effects, e => e is AdjustCounterEffect c && c.Key == "estate_offset:commons" && c.Delta > 0);
        Assert.Contains(efficiently.Effects, e => e is AdjustCounterEffect c && c.Key == "estate_offset:commons" && c.Delta < 0);
        Assert.Contains(efficiently.Effects, e => e is AdjustCounterEffect c && c.Key == "estate_offset:merchants" && c.Delta > 0);
        var text = Content.Text("the_governors_seat")!; Assert.DoesNotContain("loyal in crises", text.Choices["govern_justly"]);
    }

    // ---------------- D-01: the consulship as an office ----------------

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, List<House> others) Consul()
    {
        var (tc, w, me, mine, ctx) = Start(); OffYear(w); var others = Others(w, mine);
        foreach (var h in w.Offices.Where(o => o.OfficeId.StartsWith("consul", StringComparison.Ordinal)).ToList()) w.Offices.Remove(h);
        OfficeSystem.Grant(w, Def("consul_senior"), mine.Id, me);
        OfficeSystem.Grant(w, Def("consul_junior"), others[0].Id, Person(w, others[0], "colleague"));
        w.Motions.Clear(); mine.Treasury.Influence = 20; w.PoolsFor(me.Id).Influence = 20;
        return (tc, w, me, mine, ctx, others);
    }

    [Fact]
    public void D01_the_consuls_own_motion_takes_no_place_on_the_docket_is_heard_first_and_is_once_a_year()
    {
        var (tc, w, me, mine, ctx, others) = Consul();
        // the docket is full
        tc.Senate.Add(w, others[1].Id, "relief", ""); tc.Senate.Add(w, others[2].Id, "relief", "");
        Assert.Equal(SenateSystem.DocketSize, SenateSystem.Places(w));
        Assert.True(ConsulSystem.FromChair(w, Offices, mine.Id));
        Assert.Null(ProposeMotionCommand.Barred(w, mine, Offices));
        var move = new ProposeMotionCommand(me.Id, "censure", others[3].Id, tc.Senate);
        Assert.Null(move.Refusal(ctx)); Assert.True(tc.Executor.TryExecute(move, ctx));
        var ours = Assert.Single(w.Motions, m => m.ProposerHouseId == mine.Id); Assert.True(ours.Consular);
        Assert.Equal(SenateSystem.DocketSize, SenateSystem.Places(w));
        Assert.Equal(ours.Id, SenateSystem.Docket(w).First().Id);
        Assert.Same(ours, ConsulSystem.ChairMotion(w, mine.Id));
        // the year's is spent: the next is moved as any house's would be, and the docket is full
        Assert.False(ConsulSystem.FromChair(w, Offices, mine.Id));
        Assert.StartsWith("the docket is full", ProposeMotionCommand.Barred(w, mine, Offices));   // C-08 says when a place opens
        w.Turn++;
        Assert.True(ConsulSystem.FromChair(w, Offices, mine.Id));
    }

    // ---------------- D-05's world: one put out of office and cast out keeps the blood, and the face, they were born to ----------------

    [Fact]
    public void One_cast_out_who_founds_a_name_keeps_the_blood_of_the_house_and_so_do_the_children()
    {
        var (_, w, me, mine, _) = Start(); var cat = Content.Ancestries;
        var house = Others(w, mine).First(h => h.PatronId.Length == 0); var head = Economy.HeadOf(w, house)!;
        var mother = Person(w, house, "cast_mother"); mother.Sex = "female";
        var daughter = Person(w, house, "cast_daughter"); daughter.Sex = "female"; daughter.Age = 20; daughter.MotherId = mother.Id;
        string blood = Lineage.Of(w, cat, mother); Assert.Equal(blood, Lineage.Of(w, cat, daughter));
        var d = DisownSystem.CastOutOf(w, head, mother);
        Assert.Equal(DisownSystem.Alone, d.WentHow); Assert.NotEqual(house.Id, mother.HouseId);   // nowhere to go: a name of her own
        Assert.Equal(blood, Lineage.Of(w, cat, mother)); Assert.Equal(blood, Lineage.Of(w, cat, daughter));
        // whatever the dice of the new name, and after it passes out of the rolls
        w.Houses.Remove(mother.HouseId); mother.Alive = false; d.UndoneTurn = w.Turn; d.Ended = "died";   // and her record ends with her
        Assert.Equal(blood, Lineage.Of(w, cat, daughter));
    }

    [Fact]
    public void D01_the_veto_costs_the_movers_regard_and_says_so_first()
    {
        var (tc, w, me, mine, ctx, others) = Consul(); var moverHouse = others[1]; var mover = Economy.HeadOf(w, moverHouse)!;
        var m = tc.Senate.Add(w, moverHouse.Id, "relief", "");
        Assert.Equal($"{mover.Name} would think {ConsulSystem.VetoRegard:+0;−0;0} of you", ConsulSystem.VetoSays(w, m));
        // a colleague who divided the year's business with you: the broken word is the cost said, and the only one booked
        mover.Flags.Add(ElectionSystem.DividedChar);
        Assert.Equal($"the division of the consulship's business you made with {mover.Name} would be broken, and {Pronoun.He(mover)} would think −{ElectionSystem.DivisionBroken} of you", ConsulSystem.VetoSays(w, m));
        mover.Flags.Remove(ElectionSystem.DividedChar);
        int before = w.GetRelationship(mover.Id, me.Id)?.Disposition ?? 0;
        Assert.True(tc.Executor.TryExecute(new VetoCommand(me.Id, m.Id, Offices, tc.Senate), ctx));
        Assert.True(m.Vetoed);
        Assert.Equal(Math.Clamp(before + ConsulSystem.VetoRegard, -100, 100), w.GetRelationship(mover.Id, me.Id)!.Disposition);
    }

    [Fact]
    public void D01_a_consul_commands_the_office_hulls_for_a_year_in_a_crisis_and_they_go_back()
    {
        var (tc, w, me, mine, ctx, others) = Consul();
        if (!w.Fleets.Values.Any(f => f.Office)) w.Fleets["office_test"] = new Fleet { Id = "office_test", OwnerId = others[2].Id, Office = true, Strength = 4 };
        foreach (var n in w.Nations) n.AtWar = false; w.CivilWar = null; w.Polities.Clear();
        Assert.Null(EmergencySystem.Danger(w));
        Assert.Equal("the Reach is in no danger that would give a consul its fleet", new ConsulFleetCommand(me.Id, Offices).Refusal(ctx));
        Assert.True(w.Nations.Count > 0); w.Nations[0].AtWar = true;
        Assert.NotNull(EmergencySystem.Danger(w));
        Assert.True(tc.Executor.TryExecute(new ConsulFleetCommand(me.Id, Offices), ctx));
        Assert.All(w.Fleets.Values.Where(f => f.Office), f => Assert.Equal(mine.Id, f.OwnerId));
        Assert.Equal(mine.Id, ConsulSystem.FleetHouse(w));
        // the year's session: still the consul's, through the coming year's battles
        OfficeSystem.Tick(w, Offices);
        Assert.All(w.Fleets.Values.Where(f => f.Office), f => Assert.Equal(mine.Id, f.OwnerId));
        Assert.Contains("under the consul's command for the year", OfficeSystem.FleetTerms(w, Offices, w.Fleets.Values.First(f => f.Office)));
        // the next year's session: the command is over and the hulls go back
        w.Turn++; OfficeSystem.Tick(w, Offices);
        Assert.Null(ConsulSystem.FleetHouse(w));
        string back = OfficeSystem.Holding(w, "admiral")?.HouseId ?? OfficeSystem.FleetsDefaultOwner(w) ?? mine.Id;
        Assert.All(w.Fleets.Values.Where(f => f.Office), f => Assert.Equal(back, f.OwnerId));
    }

    [Fact]
    public void D01_the_consul_names_the_emergencys_terms_and_the_senate_grants_them_on_those_terms()
    {
        var (tc, w, me, mine, ctx, others) = Consul(); w.Emergency = null;
        foreach (var n in w.Nations) n.AtWar = false; w.CivilWar = null; w.Polities.Clear();
        Assert.Equal("the Reach is in no danger that calls for the powers", new EmergencyTermsCommand(me.Id, ConsulSystem.Narrow, Offices).Refusal(ctx));
        w.Nations[0].AtWar = true;
        var voter = others[1]; int custom = EmergencySystem.GrantLean(w, voter, mine, 0);
        Assert.True(tc.Executor.TryExecute(new EmergencyTermsCommand(me.Id, ConsulSystem.Narrow, Offices), ctx));
        Assert.Equal("those are the terms you have named", new EmergencyTermsCommand(me.Id, ConsulSystem.Narrow, Offices).Refusal(ctx));
        Assert.Equal(custom + ConsulSystem.NarrowLean, EmergencySystem.GrantLean(w, voter, mine, 0));
        EmergencySystem.GrantVoted(w, mine, mine, Offices, true);
        var e = w.Emergency!; Assert.Equal(ConsulSystem.Narrow, e.Terms); Assert.Equal(w.Turn + ConsulSystem.NarrowYears, e.Until);
        // the Senate keeps its elections and its purse
        Assert.Equal("on the short terms the Senate keeps its purse: no levy without its vote", EmergencySystem.LevyRefusal(w, me));
        while (w.Turn % ElectionSystem.Every != 0) w.Turn++;
        Assert.True(ElectionSystem.Due(w));
        // the wide terms: four years, and the office hulls under the holder
        var (tc2, w2, me2, mine2, ctx2, _) = Consul(); w2.Emergency = null; foreach (var n in w2.Nations) n.AtWar = false; w2.Nations[0].AtWar = true;
        Assert.True(tc2.Executor.TryExecute(new EmergencyTermsCommand(me2.Id, ConsulSystem.Wide, Offices), ctx2));
        EmergencySystem.GrantVoted(w2, mine2, mine2, Offices, true);
        Assert.Equal(w2.Turn + ConsulSystem.WideYears, w2.Emergency!.Until); Assert.Equal(mine2.Id, ConsulSystem.FleetHouse(w2));
        while (w2.Turn % ElectionSystem.Every != 0) w2.Turn++;
        Assert.False(ElectionSystem.Due(w2));
    }

    [Fact]
    public void D01_no_house_but_the_players_moves_from_the_chair_and_under_a_throne_none_does()
    {
        var (tc, w, me, mine, ctx, others) = Consul();
        Assert.False(ConsulSystem.FromChair(w, Offices, others[0].Id));
        w.Era = "imperium";
        Assert.False(ConsulSystem.FromChair(w, Offices, mine.Id));
        Assert.Equal("the throne commands the Reach's fleet", ConsulSystem.FleetRefusal(w, Offices, me));
    }
}
