using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 3: the Imperial Court start as the Paradox veteran played it (persona3/paradox.md). The Imperium
/// still spoke the Republic; two Speakers; a vote screen that said nobody minds what the throne then thanked; a career clock that never
/// moved; a favour that bought three rungs of the court's ladder; gauges with no sources; letters that came word for word.</summary>
public class R3ImperiumTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    /// <summary>The Republic's words, which no screen of an Imperium may show the player.</summary>
    private static readonly Regex Republic = new(@"\b[Cc]onsul(s|ship|ships|ar|'s)?\b|\bRepublic\b");

    /// <summary>What the player is shown over a number of years of the court start, each year: the court's projection, the alerts, the
    /// aims, the year in brief, the moments, the chronicle and the news. The player's house is raised to Baron in the third year, so
    /// the Senate's motions are open to it, and every report is answered with its first open choice.</summary>
    private static List<(int year, string path, string text)> Played(int years, int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_imperial_court"), (ulong)seed);
        var tc = new TurnController(w, Content); var said = new List<(int, string, string)>();
        int hist = 0, news = 0;
        void Add(object? o, string path) { var into = new List<(string, string)>(); R2LeaksTests.Walk(o, path, into); foreach (var (p, t) in into) said.Add((w.Turn, p, t)); }
        for (int y = 0; y < years && !w.IsDynastyDead; y++)
        {
            var items = tc.BeginTurn();
            if (y == 2 && w.Protagonist is { } me && w.House(me.HouseId) is { } mine && Title.RankOf(mine.Title) < 2) mine.Title = Title.OfRank(2);
            if (w.Protagonist != null)
            {
                var court = CourtProjection.Build(tc, Content);
                Add(court, "court");
                Add(Alerts.For(w, Content, court, tc.Progression), "alerts");
                Add(Goals.For(tc, Content), "aim");
                Add(YearInBrief.For(w, Content), "brief");
                Add(YearMoments.For(w, Content), "moments");
            }
            foreach (var i in items) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            if (w.Protagonist != null) Add(CourtProjection.Build(tc, Content).Briefing, "answered");
            tc.EndTurn();
            for (; hist < w.History.Count; hist++) said.Add((w.History[hist].Turn, "chronicle", w.History[hist].Text));
            foreach (var n in w.News.Where(n => n.Seq > news)) said.Add((n.Turn, "news", n.Text));
            news = w.NewsSeq;
        }
        return said;
    }

    [Theory]
    [InlineData(7)] [InlineData(11)]
    public void Imperium_twenty_years_speak_no_Republic(int seed)
    {
        var said = Played(20, seed);
        Assert.True(said.Count > 1000, $"only {said.Count} strings were read");
        var hits = said.Where(x => Republic.IsMatch(x.text)).GroupBy(x => (x.path, x.text)).Select(g => $"year {g.First().year} {g.Key.path}: {Cut(g.Key.text)}").Take(200).ToList();
        Assert.True(hits.Count == 0, "Republic words under the Imperium:\n" + string.Join("\n", hits));
    }
    private static string Cut(string t) { var m = Republic.Match(t); int at = Math.Max(0, m.Index - 90); return (at > 0 ? "..." : "") + t[at..Math.Min(t.Length, m.Index + 90)]; }

    private static (TurnController tc, World w, Character me, House mine) Court(int seed = 7) => R2ImperiumFTests.Court(seed);
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());

    // ---------------- 1. the Republic's machinery, gone where a throne rules ----------------

    [Fact]
    public void The_throne_bars_the_Republics_motions_and_its_words()
    {
        var (tc, w, me, mine) = Court();
        var court = CourtProjection.Build(tc, Content);
        var kinds = court.Senate!.Proposals.Select(x => x.KindId).ToList();
        foreach (var barred in new[] { "emergency", "for_life", "recall_consul", "absence" }) Assert.DoesNotContain(barred, kinds);
        Assert.DoesNotContain(court.Senate.Offices!, o => o.Elected);
        // the censure's words, the slights' table, the great war's guard and the Senate's header speak of the throne
        Assert.DoesNotContain("consul", SenateSystem.CensureDoesIn(w));
        Assert.Contains("may not stand for consul", SenateSystem.CensureDoes);   // the Republic's own words are kept where it rules
        var gc = tc.GreatCrisis; Assert.Contains("test the throne", gc.NearnessSays(w)); Assert.DoesNotContain("Republic", gc.NearnessSays(w));
        var (fact, tip) = ImperialCourt.Fact(w, me);
        Assert.DoesNotMatch(Republic, fact + " " + tip);
        Assert.Equal("No place at court", fact);
        // the veto is refused in the throne's words, not a consul's
        var m = new Motion { Id = "m_v", Kind = "censure", ProposerHouseId = "valmont", TargetId = mine.Id, Said = "Censure" }; w.Motions.Add(m);
        string? no = new VetoCommand(me.Id, m.Id, Content.Offices, tc.Senate).Refusal(Ctx(w));
        Assert.NotNull(no); Assert.DoesNotMatch(Republic, no!);
    }

    // ---------------- 2. one Speaker; a place at court counts as an office ----------------

    [Fact]
    public void A_place_at_court_counts_as_an_office_and_the_Voice_is_not_the_Speaker()
    {
        var (tc, w, me, _) = Court();
        Assert.DoesNotContain("Speaker", ImperialCourt.PlaceName(w, me, 3));
        Assert.Contains("Voice in the Senate", ImperialCourt.PlaceName(w, me, 3));
        Assert.False(ImperialCourt.HoldsOffice(w, me));
        w.WorldCounters[ImperialCourt.PlaceKey(me.Id)] = 4;
        Assert.True(ImperialCourt.HoldsOffice(w, me));
        Assert.Equal("Hold an office or a place at court", ImperialCourt.OfficeStep(w));
        Assert.Contains("counts as an office", ImperialCourt.OfficeSays(w, me));
        // the aim's step ticks, and the Duties header names the place
        var steps = Goals.For(tc, Content)?.Steps ?? new List<GoalStep>();
        Assert.DoesNotContain(steps, s => s.Text.StartsWith("Hold an office", StringComparison.Ordinal) && !s.Done);
        Assert.Equal("First of the council", LadderSystem.OfficeNow(w, Content.Offices, me));
        var (fact, tip) = ImperialCourt.Fact(w, me);
        Assert.Equal("First of the council", fact); Assert.Contains("count as an office", tip);
    }

    // ---------------- 3. the vote screen says what the throne will think ----------------

    [Fact]
    public void The_vote_screen_says_the_throne_keeps_account_of_a_vote_on_its_motion()
    {
        var (tc, w, me, mine) = Court();
        var monarch = ImperialCourt.Monarch(w)!;
        var m = new Motion { Id = "m_throne", Kind = "censure", ProposerHouseId = monarch.HouseId, TargetId = "valmont", Said = "Censure House Valmont" };
        w.Motions.Add(m);
        var stakes = VoteStakes.Of(w, tc.Senate, m);
        var throne = Assert.Single(stakes, s => s.Kind == "throne");
        Assert.Equal(ImperialCourt.ThanksRegard, throne.IfFor); Assert.Equal(ImperialCourt.AngerRegard, throne.IfAgainst);
        Assert.Contains($"+{ImperialCourt.ThanksRegard} with the throne", throne.Says);
        Assert.Contains("keeps account", throne.Says);
        Assert.DoesNotContain("keeps no account", string.Join(" ", stakes.Select(s => s.Says)));
        Assert.DoesNotContain("Nobody minds", VoteStakes.PriceSays(stakes, 1));
        Assert.Contains($"{ImperialCourt.Styled(w, monarch)}, +{ImperialCourt.ThanksRegard}", VoteStakes.PriceSays(stakes, 1));
        // what the screen says is what the count does
        int before = Opinion.Of(w, monarch, me); m.Votes[mine.Id] = 1;
        ImperialCourt.Voted(w, m, mine.Id, cast: true, close: false);
        Assert.Equal(before + throne.IfFor, Opinion.Of(w, monarch, me));
        Assert.Contains(w.News, n => n.Text.Contains(ImperialCourt.StyledThen(w, monarch) + " thanks you"));   // "Livia Aurelian, Empress, thanks you": the second comma
    }

    // ---------------- 4. the career clock moves under a throne ----------------

    [Fact]
    public void Under_a_throne_the_years_at_a_rank_are_counted()
    {
        var (tc, w, me, _) = Court();
        me.CareerTrack = "law"; me.CareerRank = 1; me.Age = 31;
        Assert.Equal(LadderSystem.Brief, LadderSystem.JuniorKind(w, me));
        string before = LadderSystem.NextStepSays(w, Content.Careers, me);
        Assert.Contains("(0 of 4", before);
        Assert.DoesNotContain("'s word for you", before);   // a senior's word is the Republic's road: under a throne no duty is raised for it
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(1, w.Counter(LadderSystem.ServedKey(me.Id, 1)));
        Assert.Contains("(1 of 4", LadderSystem.NextStepSays(w, Content.Careers, me));
        for (int y = 0; y < 3; y++) { tc.EndTurn(); tc.BeginTurn(); }
        Assert.Equal(2, me.CareerRank);   // four years' work, and the age allowing: a step
        // the Duties page says why no senator's year is asked, not "The Senate has not yet sat"
        var (says, state) = LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me);
        if (state != "outside" && state != "unseated") { Assert.Equal("throne", state); Assert.DoesNotContain("has not yet sat", says); }
    }

    // ---------------- 5. a favour bought: capped, fading, named ----------------

    [Fact]
    public void A_favour_bought_with_clout_does_not_stack_fades_and_is_named_with_its_year()
    {
        var (tc, w, me, mine) = Court();
        var monarch = ImperialCourt.Monarch(w)!; var throne = w.House(monarch.HouseId)!;
        // the favour is bought of this monarch and read two years on: held below the age of natural death, so the throne does not pass
        // to an heir the favour was never bought of (it did, in year 2, once the year's births moved the dice)
        monarch.Age = Math.Min(monarch.Age, DynastySystem.MortalityAge - 5);
        mine.Treasury.Influence = 60; int before = Opinion.Of(w, monarch, me);
        var favour = new SpendCloutCommand(me.Id, SpendCloutCommand.Favour, throne.Id, Content.Policies);
        Assert.Null(favour.Refusal(Ctx(w))); favour.Execute(Ctx(w));
        Assert.Equal(before + SpendCloutCommand.FavourRegard, Opinion.Of(w, monarch, me));
        // named in the breakdown by what it was and the year, not "Earlier, not recorded"
        var lines = RegardWhy.Of(w, monarch.Id, me.Id, Content);
        var bought = Assert.Single(lines, l => l.Cause == RegardBook.Bought);
        Assert.Equal("Goodwill bought with clout", bought.Text); Assert.Equal($"year {w.Turn}", bought.When); Assert.Equal(SpendCloutCommand.FavourRegard, bought.Amount);
        Assert.Contains("fades by 4 a year", bought.Lasts);
        Assert.Contains(bought.Done, d => d.Contains($"Year {w.Turn}") && d.Contains($"spent {SpendCloutCommand.Price(SpendCloutCommand.Favour)} clout"));
        Assert.DoesNotContain(lines, l => l.Cause == RegardBook.Earlier && l.Amount == SpendCloutCommand.FavourRegard);
        // it stands whole through the next year, and cannot be bought again while it does
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(SpendCloutCommand.FavourRegard, BoughtRegard.Held(w, SpendCloutCommand.Favour, monarch.Id, me.Id));
        Assert.Contains("has your goodwill still", new SpendCloutCommand(me.Id, SpendCloutCommand.Favour, throne.Id, Content.Policies).Refusal(Ctx(w)));
        // a year on it has faded a fifth, and a second favour only tops it back up: never past the figure
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(SpendCloutCommand.FavourRegard - BoughtRegard.Step(SpendCloutCommand.Favour), BoughtRegard.Held(w, SpendCloutCommand.Favour, monarch.Id, me.Id));
        var again = new SpendCloutCommand(me.Id, SpendCloutCommand.Favour, throne.Id, Content.Policies);
        Assert.Contains("thinks 4 better of you", again.Gives(w));
        int was = Opinion.Of(w, monarch, me); Assert.Null(again.Refusal(Ctx(w))); again.Execute(Ctx(w));
        Assert.True(Opinion.Of(w, monarch, me) - was <= BoughtRegard.Step(SpendCloutCommand.Favour), "a second favour stacked");
        Assert.Equal(SpendCloutCommand.FavourRegard, BoughtRegard.Held(w, SpendCloutCommand.Favour, monarch.Id, me.Id));
        // and by the end of the fifth year after the last, nothing of it is left
        for (int y = 0; y <= BoughtRegard.FadeYears; y++) { tc.EndTurn(); tc.BeginTurn(); }
        Assert.Equal(0, BoughtRegard.Held(w, SpendCloutCommand.Favour, monarch.Id, me.Id));
        Assert.DoesNotContain(RegardWhy.Of(w, monarch.Id, me.Id, Content), l => l.Cause == RegardBook.Bought);
    }

    // ---------------- 6. the gauges, source by source ----------------

    [Fact]
    public void Fear_of_you_is_itemised_and_the_lines_add_up_to_it()
    {
        var (tc, w, me, mine) = Court();
        var spheres = tc.Spheres!;
        // a house with worlds beyond its first and a seizure in the Reach: lines for each
        w.WorldCounters["seizures"] = 1;
        foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != mine.Id && h.OwnerId.Length > 0).Take(2)) h.OwnerId = mine.Id;
        var parts = spheres.ThreatParts(w, mine.Id);
        Assert.Equal(spheres.Threat(w, mine.Id), parts.Sum(x => x.points));
        Assert.Contains(parts, x => x.key == "seizures" && x.points == SphereSystem.SeizureThreat);
        Assert.Contains(parts, x => x.key == "worlds" && x.points % SphereSystem.WorldThreat == 0 && x.points > 0);
        spheres.Recompute(w);
        Assert.Equal(w.Counter("threat"), SphereSystem.ThreatBook(w).Sum(x => x.points));
        Assert.DoesNotContain(SphereSystem.ThreatBook(w), x => x.what.StartsWith("Earlier", StringComparison.Ordinal));
        Assert.Contains("taken by force", SphereSystem.ThreatBookSays(w));
    }

    [Fact]
    public void The_great_war_clock_is_itemised_and_its_book_adds_up_to_it()
    {
        var (tc, w, _, _) = Court();
        var gc = tc.GreatCrisis; Assert.NotNull(gc.Def);
        w.Turn = Math.Max(w.Turn, gc.Def!.StartTurn);   // the clock runs from its start year
        w.WorldCounters["coalition_pressure"] = 4; w.WorldCounters["seizures"] = 2;
        int clock0 = gc.StageClock(w).clock, next = gc.ClockNext(w);
        var year = gc.ThisYear(w);
        Assert.Equal(next - clock0, year.Sum(x => x.adds));   // what each source adds this year is the year's own sum
        for (int y = 0; y < 3; y++) { tc.EndTurn(); tc.BeginTurn(); w.WorldCounters["coalition_pressure"] = 4; w.WorldCounters["seizures"] = 2; }
        int clock = gc.StageClock(w).clock;
        Assert.True(clock > 0);
        var book = GreatCrisisSystem.ClockBook(w);
        Assert.Equal(clock, book.Sum(x => x.points));
        Assert.Contains(book, x => x.key == GreatCrisisSystem.BySeizures && x.points > 0);
        Assert.Contains($"Of its {clock}:", gc.NearnessSays(w));
        // quiet years ease it back, and say so
        w.WorldCounters.Remove("coalition_pressure"); w.WorldCounters.Remove("seizures");
        if (GreatCrisisSystem.Pressure(w).Count == 0 && !GreatCrisisSystem.AtWar(w))
        {
            tc.EndTurn(); tc.BeginTurn();
            Assert.Equal(gc.StageClock(w).clock, GreatCrisisSystem.ClockBook(w).Sum(x => x.points));
        }
        Assert.Equal(new List<int> { 2, 1, 1 }, GreatCrisisSystem.Apportion(new[] { 5, 3, 3 }, 4));
        Assert.Equal(7, GreatCrisisSystem.Apportion(new[] { 7, 7, 6, 3 }, 7).Sum());
    }

    // ---------------- 7. a letter for each place; a tale once in a life ----------------

    [Fact]
    public void The_throne_neither_deals_nor_takes_a_houses_petty_slights()
    {
        // the Imperial Court playthrough, 2026-12-17: the Empress slighted the head, and the card offered to "answer her in kind"
        var (_, w, me, _) = Court();
        var monarch = ImperialCourt.Monarch(w)!;
        var choose = typeof(NpcAi).GetMethod("ChooseAction", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static, new[] { typeof(Character), typeof(World) })!;
        monarch.NatureTraits.Clear(); monarch.NatureTraits.Add("Arrogant");
        foreach (var c in w.LivingCharacters().Where(c => c.Id != monarch.Id)) w.Relationship(monarch.Id, c.Id).Disposition = 0;
        w.Relationship(monarch.Id, me.Id).Disposition = -90;
        Assert.IsNotType<NeedleRivalCommand>(choose.Invoke(null, new object[] { monarch, w }));
        // and a head who hates the throne most slights the next it hates, not the throne
        var head = w.LivingCharacters().First(c => c.Id != monarch.Id && c.Id != me.Id && c.HouseId != me.HouseId && c.HouseId != monarch.HouseId && Economy.HeadOf(w, w.House(c.HouseId)!)?.Id == c.Id);
        head.NatureTraits.Clear(); head.NatureTraits.Add("Arrogant");
        foreach (var c in w.LivingCharacters().Where(c => c.Id != head.Id)) w.Relationship(head.Id, c.Id).Disposition = 0;
        w.Relationship(head.Id, monarch.Id).Disposition = -100; w.Relationship(head.Id, me.Id).Disposition = -50;
        var n = Assert.IsType<NeedleRivalCommand>(choose.Invoke(null, new object[] { head, w }));
        Assert.Equal("needle " + me.Id, n.Describe());
    }

    [Fact]
    public void Each_place_at_court_has_its_own_commission_and_each_tale_is_told_once()
    {
        var (tc, w, me, _) = Court();
        var monarch = ImperialCourt.Monarch(w)!;
        w.WorldCounters["court_audience:" + me.Id + ":" + monarch.Id] = 1;   // heard already
        var titles = new List<string>(); var logs = new List<string>();
        var text = Content.Text(ImperialCourt.CommissionId)!;
        Assert.True(text.VersionCount >= ImperialCourt.Ladder.Length - 1);
        for (int place = 0; place < ImperialCourt.Ladder.Length; place++)
        {
            w.WorldCounters[ImperialCourt.PlaceKey(me.Id)] = place; w.WorldCounters.Remove("court_offered:" + me.Id);
            RegardBook.Set(w, monarch.Id, me.Id, ImperialCourt.Ladder[place].Regard, RegardBook.Court);
            Assert.Equal(ImperialCourt.CommissionFlag, ImperialCourt.Check(w));
            Assert.Equal(Math.Min(place, text.VersionCount - 1), w.Counter(EventEngine.VersionKey(ImperialCourt.CommissionId)));
            var fired = tc.Engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { ImperialCourt.CommissionFlag }, Array.Empty<string>());
            Assert.Equal(ImperialCourt.CommissionId, fired?.Def.Id);
            Assert.Equal(Math.Min(place, text.VersionCount - 1), fired!.Version);
            titles.Add(text.TitleOf(fired.Version));
            ImperialCourt.Drawn(w, ImperialCourt.CommissionFlag, true);
        }
        Assert.Equal(titles.Count, titles.Distinct().Count());
        // a tale once told is not told again to the same head
        ImperialCourt.Drawn(w, ImperialCourt.ConsortFlag, true);
        Assert.True(w.WorldCounters.ContainsKey(ImperialCourt.ToldKey(ImperialCourt.ConsortFlag, me.Id)));
    }

    // ---------------- 9. the rest of the court ----------------

    [Fact]
    public void The_court_names_its_sovereign_and_its_breakdowns_add_up()
    {
        var (tc, w, me, _) = Court();
        var monarch = ImperialCourt.Monarch(w)!; string word = Pronoun.Monarch(monarch);
        Assert.Contains($"{monarch.Name}, {word}, thinks", LateSinks.EndowSays(w, LateSinks.Great));
        Assert.Contains($"in the {word}'s name", LateSinks.EndowName(w, LateSinks.Great));
        Assert.DoesNotContain(word == "Empress" ? "emperor" : "empress", LateSinks.EndowSays(w, LateSinks.Great), StringComparison.OrdinalIgnoreCase);
        // the ambition is named as the age has it on every screen
        me.Ambition = "master_the_senate";
        var court = CourtProjection.Build(tc, Content);
        Assert.Equal("Rise at Court", AmbitionSystem.NameIn(w, "master_the_senate", "Master the Senate"));
        Assert.Equal("Rise at Court", court.Character.AmbitionName);   // the Office card and the You window name it alike (round 3: "two ambitions")
        Assert.Contains("One gift a year, of whichever size", LateSinks.EndowSays(w, LateSinks.Small));   // the three sizes share the year's one gift
        // the hold on the throne adds up on its face: the base, and the parts
        Assert.Equal(ThroneSystem.Hold(w), Math.Clamp(ThroneSystem.HoldBase + ThroneSystem.HoldParts(w).Sum(x => x.points), 0, 100));
    }

    [Fact]
    public void A_vote_on_the_throne_s_motion_is_one_sentence_with_its_year_said_once()
    {
        var (_, w, me, mine) = Court();
        var monarch = ImperialCourt.Monarch(w)!;
        var m = new Motion { Id = "m_war", Kind = "war", ProposerHouseId = monarch.HouseId, Said = "House Aurelian moves that the Reach make war upon The Vashti Khanates, and that every house with a fleet send it." };
        m.Votes[mine.Id] = 1;
        ImperialCourt.Voted(w, m, mine.Id, cast: true, close: false);
        var deeds = RegardWhy.Of(w, monarch.Id, me.Id, Content).SelectMany(l => l.Done).ToList();
        var deed = Assert.Single(deeds, d => d.Contains("Your vote for"));
        Assert.Equal($"Year {w.Turn}: Your vote for the throne's motion.", deed);   // the motion's name, never its whole sentence
        Assert.DoesNotContain(", year", deed); Assert.DoesNotContain(".,", deed); Assert.DoesNotContain("the House", deed);
        // a deed whose sentence ended before its year says the year once and leaves no ". ," behind
        Assert.Equal("Every house with a fleet sent it.", RegardWhy.Undated(new RegardDeed { Turn = 2, Text = "Every house with a fleet sent it., year 2." }));
    }

    [Fact]
    public void Slights_another_dealt_you_are_said_as_theirs()
    {
        var (_, w, me, _) = Court();
        var other = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id)).Select(h => Economy.HeadOf(w, h))
            .First(c => c is { Alive: true } && Opinion.Of(w, c, me) >= 0 && RegardBook.Notes(w, c.Id, me.Id).All(n => n.Amount > -30))!;
        // they slight the player twice: the player thinks less of them, and they of the player (ActorCommands, SlightCommand)
        for (int i = 0; i < 2; i++) { RegardBook.Move(w, me.Id, other.Id, -10, RegardBook.Slight, other.Id, "a slight"); RegardBook.Move(w, other.Id, me.Id, -15, RegardBook.Slight, other.Id, "a slight"); }
        string grudge = MomentWords.Grudge(w, other, me);
        Assert.DoesNotContain("your slights", grudge);
        Assert.Contains($"{other.Name} has slighted you", grudge);
    }

    /// <summary>The court's aim says what its figure is (round 3, paradox: "You hold no place at court yet, 3 of 100" said nothing of what
    /// the 3 was): before a place, a third of the throne's regard of you; with one, where that place stands on the ladder.</summary>
    [Fact]
    public void The_court_aim_says_what_its_figure_is()
    {
        var (_, w, me, _) = R2ImperiumFTests.Court();
        var aim = OwnAim.For(w, me, "master_the_senate");
        Assert.NotNull(aim);
        Assert.True(aim!.Stands.Contains("a third of the throne's regard of you", StringComparison.Ordinal) || aim.Stands.Contains("stands on the court's ladder", StringComparison.Ordinal) || aim.Stands.Contains("no place at court above it", StringComparison.Ordinal) || aim.Stands.Contains("the top of the court's ladder", StringComparison.Ordinal), aim.Stands);
    }
}
