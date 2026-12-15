using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 4 of the playtests, repeated text: the slights a house reads are not read again for twenty years, and come back in other
/// words; the hearings before the house's bench are not the same case twice in a judge's life, nor the same telling year after year; a
/// match is agreed in the head's own way; the start's grudge is said in full once and in brief elsewhere; each client to take says what
/// differs; the chancellor's standing line says "still"; the envoy's line reads; the broker's supper is not "as she does twice a year" on
/// the first time; the chronicle and the Clout tooltip say clout where they mean it.</summary>
public class R4RepeatsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static List<House> Others(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, string sex = "male", int age = 40)
    {
        var c = new Character { Id = id, Name = (sex == "female" ? "Livia " : "Gaius ") + id.Replace("_", ""), HouseId = h.Id, Age = age, Sex = sex };
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static int Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s);
        Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("{", s);
    }

    // ---------------- the slights ----------------

    /// <summary>Which of the pool a slight told is, by its deed.</summary>
    private static int Which(World w, string deed, Character by, Character to) =>
        Enumerable.Range(0, RegardDeeds.Pool.Length).Single(i => deed.StartsWith(RegardDeeds.Fill(w, RegardDeeds.Pool[i].Deed, by, to) + " ", StringComparison.Ordinal));

    [Fact]
    public void The_slight_pool_is_wide_and_every_line_of_it_is_plain_with_two_sayings_a_deed()
    {
        Assert.True(RegardDeeds.Pool.Length >= 60);
        Assert.Equal(RegardDeeds.Pool.Length, RegardDeeds.Pool.Select(p => p.Deed).Distinct().Count());
        var sayings = RegardDeeds.Pool.SelectMany(p => new[] { p.Said, p.Again }).ToList();
        Assert.Equal(sayings.Count, sayings.Distinct().Count());
        foreach (var p in RegardDeeds.Pool)
        {
            Assert.StartsWith("{By} ", p.Deed); Assert.EndsWith(".", p.Deed); Assert.DoesNotContain("“", p.Deed);
            Assert.DoesNotMatch(@"\b(you|your)\b", p.Deed);   // the player is a token in the deed, so the chronicle can name them
            foreach (var said in new[] { p.Said, p.Again }) { Assert.StartsWith("“", said); Plain(said.Replace("{he}", "he").Replace("{his}", "his").Replace("{him}", "him")); }
        }
    }

    [Fact]
    public void A_house_reads_no_slight_twice_in_twenty_years_whoever_deals_it_and_the_next_time_in_its_other_words()
    {
        var (w, _, house, me) = Start();
        house.Debt = 0; house.Treasury.Credits = Math.Max(house.Treasury.Credits, 500); w.HouseLoans.RemoveAll(l => l.BorrowerId == house.Id);
        w.WorldCounters.Remove(RegardDeeds.SpokeKey(me.Id));
        var others = Others(w, house); var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        int fit = Enumerable.Range(0, RegardDeeds.Pool.Length).Count(i => RegardDeeds.Fits(w, i, Economy.HeadOf(w, others[0])!, me));
        Assert.True(fit >= 55, $"{fit} of the pool fit");
        // three a year, from three heads, against the head and a kinsman: every one a deed the house has not read
        var read = new Dictionary<int, int>(); int year0 = w.Turn;
        for (int y = 0; y < RegardDeeds.SlightRestYears && read.Count < fit; y++, w.Turn++)
            for (int n = 0; n < 3 && read.Count < fit; n++)
            {
                var by = Economy.HeadOf(w, others[n % others.Count])!; var to = n == 1 ? kin : me;
                var (deed, record) = RegardDeeds.SlightTold(w, by, to);
                int i = Which(w, deed, by, to);
                Assert.False(read.ContainsKey(i), $"read again in year {w.Turn}: {deed}");
                read[i] = w.Turn; Assert.Contains(RegardDeeds.Fill(w, RegardDeeds.Pool[i].Said, by, to), deed);
                Plain(deed); Plain(record); Assert.Contains(to.Name, record);
            }
        // once every one has been read, the one read longest ago comes back, in its other words
        w.Turn = year0 + RegardDeeds.SlightRestYears + 2;
        var head = Economy.HeadOf(w, others[0])!; var (again, _) = RegardDeeds.SlightTold(w, head, me);
        int j = Which(w, again, head, me);
        Assert.True(read.ContainsKey(j)); Assert.True(w.Turn - read[j] >= RegardDeeds.SlightRestYears, again);
        Assert.Contains(RegardDeeds.Fill(w, RegardDeeds.Pool[j].Again, head, me), again);
        Assert.DoesNotContain(RegardDeeds.Fill(w, RegardDeeds.Pool[j].Said, head, me), again);
    }

    [Fact]
    public void A_slight_about_a_fleet_or_worlds_is_only_of_a_house_that_has_them()
    {
        var (w, _, house, me) = Start();
        var by = Economy.HeadOf(w, Others(w, house)[0])!;
        int fleet = Array.FindIndex(RegardDeeds.Pool, p => p.Deed.Contains("fleet")), worlds = Array.FindIndex(RegardDeeds.Pool, p => p.Deed.Contains("worlds"));
        Assert.True(RegardDeeds.Fits(w, fleet, by, me)); Assert.True(RegardDeeds.Fits(w, worlds, by, me));
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id).ToList()) f.OwnerId = "nobody";
        foreach (var h in w.HoldingsOf(house.Id).ToList()) h.OwnerId = "nobody";
        Assert.False(RegardDeeds.Fits(w, fleet, by, me)); Assert.False(RegardDeeds.Fits(w, worlds, by, me));
    }

    // ---------------- the hearings ----------------

    [Fact]
    public void Every_case_and_every_telling_of_a_hearing_reads_in_sixty_to_a_hundred_and_forty_words_with_short_spoken_choices()
    {
        var (w, _, house, me) = Start();
        var other = Others(w, house)[0]; var matters = new HashSet<string>();
        foreach (var (estate, cases) in LadderSystem.HearingCases)
        {
            Assert.Equal(6, cases.Length);
            for (int i = 0; i < cases.Length; i++)
                for (int t = 0; t < LadderSystem.Tellings; t++)
                {
                    var b = new OfficeBusiness { Id = $"r4_hear_{estate}_{i}_{t}", Kind = LadderSystem.Hearing, HolderId = me.Id, HouseA = other.Id, EstateId = estate, CaseNo = i, Telling = t,
                        RightId = (i + t) % 2 == 0 ? LadderSystem.Estate : other.Id, Turn = w.Turn };
                    var k = LadderSystem.CaseOf(b); Assert.Same(cases[i], k); matters.Add(k.Matter);
                    string says = LadderSystem.HearingSays(w, Content.Policies, b);
                    Assert.Contains("plainly", says); Assert.Contains(k.Matter.Replace("{house}", other.Name), says); Assert.DoesNotContain("have brought", says);
                    Assert.InRange(Words(says), 60, 140); Plain(says);
                    foreach (var choice in LadderSystem.ChoicesOf(Content.Offices, b)) { string label = LadderSystem.HearingLabel(w, b, choice); Assert.InRange(Words(label), 4, LadderSystem.LabelWords); Plain(label); }
                    Assert.EndsWith(" Against " + other.Name, LadderSystem.HearingTitle(w, b));
                    string line = LadderSystem.HearingLine(w, b, me, t % 2 == 0, false); Assert.DoesNotContain(" you", " " + line); Plain(line);
                }
        }
        Assert.Equal(36, matters.Count);
    }

    [Fact]
    public void The_houses_bench_hears_no_case_twice_in_a_judges_life_nor_the_same_telling_within_four_years()
    {
        var (w, _, _, _) = Start();
        var estates = LadderSystem.HearingCases.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var heard = new HashSet<string>(); var told = new List<int>();
        for (int y = 0; y < 36; y++, w.Turn++)
        {
            var (estate, no, telling) = LadderSystem.DrawHearing(w, estates, $"hearing_{w.Turn}_judge");
            Assert.True(heard.Add(estate + ":" + no), $"year {y}: {estate}:{no} heard again");
            Assert.DoesNotContain(telling, told.TakeLast(LadderSystem.TellingRestYears - 1));
            told.Add(telling);
        }
        // the thirty-seventh year: the case heard longest ago
        var (e2, n2, _) = LadderSystem.DrawHearing(w, estates, "hearing_late");
        Assert.Contains(e2 + ":" + n2, heard);
        // a hearing drawn in play keeps its case: the Duties set it, and the card says it
        var b = new OfficeBusiness { Id = "r4_kept", Kind = LadderSystem.Hearing, EstateId = "frontier", CaseNo = 4, Telling = 5 };
        Assert.Equal("frontier:4", LadderSystem.CaseKey(b)); Assert.Equal(5, LadderSystem.TellingOf(b));
        // and one from an old save, with neither kept, is told as it was
        var old = new OfficeBusiness { Id = "r4_old", Kind = LadderSystem.Hearing, EstateId = "frontier" };
        Assert.InRange(LadderSystem.TellingOf(old), 0, 2);
    }

    [Fact]
    public void A_year_in_play_gives_the_judge_of_the_house_a_hearing_with_its_case_kept()
    {
        var (w, tc, house, me) = Start("the_circling_heir", 12);
        for (int y = 0; y < 3; y++)
        {
            var h = w.OfficeWork.FirstOrDefault(b => b.Kind == LadderSystem.Hearing && b.HolderId == me.Id && b.Turn == w.Turn);
            if (h != null) { Assert.True(h.CaseNo >= 0); Assert.InRange(h.Telling, 0, LadderSystem.Tellings - 1); }
            tc.EndTurn(); tc.BeginTurn();
        }
        var keys = w.WorldCounters.Keys.Where(k => k.StartsWith("heard_case:", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(keys);
    }

    // ---------------- a match agreed ----------------

    [Fact]
    public void A_match_is_agreed_in_the_heads_own_way_not_one_sentence_for_every_house()
    {
        var (w, _, house, me) = Start();
        var others = Others(w, house); var said = new HashSet<string>(); var answered = new HashSet<string>();
        string[] natures = { "Greedy", "Honorable", "Paranoid", "Kind" };
        for (int i = 0; i < natures.Length; i++)
        {
            var theirs = others[i]; var head = Economy.HeadOf(w, theirs)!;
            head.NatureTraits.Clear(); head.NatureTraits.Add(natures[i]); w.Relationship(head.Id, me.Id).Disposition = 0;
            var them = Person(w, theirs, $"r4_bride_{i}", "female", 24); var son = Person(w, house, $"r4_son_{i}", "male", 25); son.FatherId = me.Id;
            var c = new Courtship { Id = $"r4_suit_{i}", SuitorId = son.Id, TargetId = them.Id, Since = w.Turn - 2, Favour = 40, Consent = 80 };
            w.Courtships.Add(c);
            string asking = SuitScenes.Asking(w, c), yes = SuitScenes.Answered(w, c, true);
            Assert.DoesNotContain("I have known worse reasons", asking); Plain(asking); Plain(yes);
            Assert.Contains(head.Name, yes);
            said.Add(asking[asking.LastIndexOf('.', asking.Length - 3)..]); answered.Add(yes.Replace(head.Name, "").Replace(them.Name.Split(' ')[0], ""));
        }
        Assert.Equal(natures.Length, said.Count); Assert.Equal(natures.Length, answered.Count);
        // a head who thinks ill of you says so, and agrees
        var cold = Economy.HeadOf(w, others[0])!; w.Relationship(cold.Id, me.Id).Disposition = -40;
        var suit = w.Courtships.First(c => c.Id == "r4_suit_0");
        Assert.Contains("I will not pretend to like your house", SuitScenes.Asking(w, suit));
    }

    // ---------------- the start's grudge ----------------

    [Fact]
    public void The_starts_grudge_is_said_in_full_on_the_breakdown_and_in_brief_on_the_victory_card_and_the_motion()
    {
        var (w, _, house, me) = Start();
        var maren = w.Characters["maren_oriel"];
        var line = RegardWhy.Of(w, maren.Id, me.Id, Content).First(l => l.Cause == RegardBook.Start);
        Assert.Contains("her house has waited for yours to stumble ever since", line.Text);
        string clause = Reasons.Clause(w, maren, me);
        Assert.Equal("whose father lost the Lion's March to you in the Senate thirty years ago", clause);
        Assert.Equal("Maren Oriel's father lost the Lion's March to you in the Senate thirty years ago.", MomentWords.Grudge(w, maren, me));
        var corvin = w.Characters["corvin_castellan"];
        var b = new BattleRecord { Turn = w.Turn, Place = "Cinder Gate", AttackerId = house.Id, DefenderId = maren.HouseId, WinnerId = house.Id, AttackerHulls = 4, DefenderHulls = 1, DefenderLost = 1 };
        string why = YearMoments.BattleWhy(w, me, b, house.Id, corvin, maren, true);
        Assert.StartsWith($"{corvin.Name} commanded your line against Maren Oriel, head of House Oriel, whose father lost the Lion's March to you in the Senate thirty years ago.", why);
        Assert.DoesNotContain("stumble", why);
        Assert.Equal("She wants Highmarch for her house", Reasons.Brief("She wants Highmarch for her house, and won your cousin's ear years ago."));
    }

    // ---------------- the clients to take ----------------

    [Fact]
    public void Each_client_to_take_says_what_it_owes_its_seats_and_its_head_not_the_same_sum_every_row()
    {
        var (w, _, house, _) = Start();
        var a = Others(w, house)[0]; var b = Others(w, house)[1];
        a.Debt = 0; b.Debt = 23;
        string sa = OrderSystem.CouldBeClient(w, house, a, 9), sb = OrderSystem.CouldBeClient(w, house, b, 4);
        Assert.StartsWith("Owes nothing.", sa); Assert.Contains("9 seats in the Senate", sa);
        Assert.StartsWith($"Owes {Money.Credits(23)}: with the gift, {Money.Credits(23 + OrderSystem.ClientGift)} takes it.", sb); Assert.Contains("4 seats", sb);
        Assert.Contains(Economy.HeadOf(w, a)!.Name, sa); Assert.DoesNotContain("a gift come to", sa); Plain(sa); Plain(sb);
    }

    // ---------------- the council ----------------

    [Fact]
    public void The_chancellor_says_still_of_a_rank_that_has_outstripped_the_standing_for_years_and_the_envoys_line_reads()
    {
        var (w, _, _, _) = Start();
        w.WorldCounters[ProgressionSystem.InstabilitySinceKey] = w.Turn; w.WorldCounters[ProgressionSystem.InstabilityTimesKey] = 1;
        string first = AdvisorReports.Outstrips(w, "Proconsul", 2);
        Assert.Equal("Our rank of Proconsul outstrips our standing by 2. The other houses talk of it, and our rivals are keeping count.", first);
        w.Turn += 1; w.WorldCounters[ProgressionSystem.InstabilityWasKey] = 2;
        string second = AdvisorReports.Outstrips(w, "Proconsul", 2); Assert.Contains("still", second); Assert.Contains("the second year running", second);
        w.Turn += 1;
        string third = AdvisorReports.Outstrips(w, "Proconsul", 2); Assert.Contains("still", third); Assert.Contains("the third year running", third); Assert.NotEqual(second, third.Replace("third", "second"));
        Assert.Contains("further behind", AdvisorReports.Outstrips(w, "Proconsul", 4));
        Assert.Contains("closing on", AdvisorReports.Outstrips(w, "Proconsul", 1));
        // a second run is "again", a third the third time
        w.WorldCounters[ProgressionSystem.InstabilitySinceKey] = w.Turn; w.WorldCounters[ProgressionSystem.InstabilityTimesKey] = 2;
        Assert.Contains("again", AdvisorReports.Outstrips(w, "Proconsul", 1));
        w.WorldCounters[ProgressionSystem.InstabilityTimesKey] = 3;
        Assert.Contains("third time", AdvisorReports.Outstrips(w, "Proconsul", 1));

        var envoy = AdvisorReports.Build(w, Content).Single(r => r.Seat == "Envoy");
        Assert.DoesNotContain("Nobody calls on anybody", envoy.Line); Assert.Contains("envoy", envoy.Line); Plain(envoy.Line);
    }

    [Fact]
    public void The_years_turn_keeps_how_long_the_rank_has_outstripped_the_standing()
    {
        var (w, tc, house, _) = Start();
        for (int y = 0; y < 3; y++)
        {
            int inst = w.Counter("title_instability");
            if (inst > 0) Assert.True(w.WorldCounters.ContainsKey(ProgressionSystem.InstabilitySinceKey));
            else Assert.False(w.WorldCounters.ContainsKey(ProgressionSystem.InstabilitySinceKey));
            Assert.Equal(w.Turn, w.Counter(ProgressionSystem.InstabilityAtKey));
            tc.EndTurn(); tc.BeginTurn();
        }
    }

    // ---------------- the broker and clout ----------------

    [Fact]
    public void The_broker_does_not_come_twice_a_year_on_the_first_visit_and_the_chronicle_says_clout_for_clout()
    {
        string body = Content.Text("the_influence_broker")!.Body;
        Assert.DoesNotContain("twice a year", body); Assert.DoesNotContain("same proposition", body);
        var ev = Content.Event("the_influence_broker")!;
        foreach (var ch in ev.Choices)
            foreach (var log in ch.Effects.OfType<Praetoria.Core.Events.LogEffect>())
                Assert.DoesNotMatch(@"\b[Ii]nfluence\b", log.Text);
    }
}
