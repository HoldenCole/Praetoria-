using Praetoria.Core;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>
/// The counts and facts that must agree (docs/STEAM_REVIEW.md, item 8, "Numbers disagree"): one way of counting the houses on every
/// screen; words for what someone thinks of you that follow the figure beside them, and a house's two figures said apart, the one it acts
/// on first; the consulship under the Imperium as the engine has it; the Academy's cadet one age on the start card, in its words and in
/// the game; and the number words of the lectures and the first steps against the engine and the starts they describe.
/// </summary>
public class FactsTests
{
    private static readonly Lazy<(string root, ContentDatabase content)> Loaded = new(() => { var root = ContentLocator.FindContentDir(); return (root, ContentLoader.LoadFromDirectory(root)); });
    private static ContentDatabase Content => Loaded.Value.content;
    private static TurnController Start(string scenario, ulong seed = 1)
    {
        var (root, content) = Loaded.Value;
        var tc = new TurnController(WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, scenario), seed), content);
        tc.BeginTurn(); return tc;
    }
    private static House Mine(World w) => w.House(w.Protagonist!.HouseId)!;
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    // ---------------- 1. the houses, counted one way

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_imperial_court")]
    [InlineData("the_academy")]
    public void TheHouses_LeaveOutTheNationsAndTheRaiders_AndThatIsTheWholeDifference(string scenario)
    {
        var w = Start(scenario).World;
        Assert.All(TheHouses.Of(w), h => { Assert.False(w.Foreign(h.Id)); Assert.NotEqual(PirateSystem.HouseId, h.Id); });
        Assert.All(TheHouses.Nations(w), h => Assert.True(w.Foreign(h.Id)));
        Assert.Equal(Content.Nations.Defs.Count, TheHouses.Nations(w).Count());
        // the review's 31 and 36 in one game: the five nations were counted by the Senate and the Houses window, not by the House window
        Assert.Equal(w.Houses.Count, TheHouses.Count(w) + TheHouses.Nations(w).Count() + (w.Houses.ContainsKey(PirateSystem.HouseId) ? 1 : 0));
        Assert.Equal(TheHouses.Count(w), TheHouses.Of(w).Count());
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_imperial_court")]
    public void EveryCountOfTheHouses_IsTheOneCount(string scenario)
    {
        var tc = Start(scenario); var w = tc.World; int n = TheHouses.Count(w);
        var m = CourtProjection.Build(tc, Content);
        Assert.Equal(n, m.Ledger!.Houses);                       // the House window: "the 5th richest of N houses", the wealth table
        Assert.Equal(n, m.Ledger.Table.Count);
        Assert.Equal(n, Wealth.Ranked(w).Count);
        Assert.InRange(Wealth.RankOf(w, Mine(w).Id), 1, n);
        // the Senate: every one of the houses sits while none has broken away, and no nation has a seat
        Assert.Equal(n, TheHouses.Sitting(w).Count());
        Assert.All(TheHouses.Sitting(w), h => Assert.True(tc.Senate.Weight(w, h.Id) > 0));
        Assert.All(TheHouses.Nations(w), h => Assert.Equal(0, tc.Senate.Weight(w, h.Id)));
        // the adviser's line on the treasury counts the same houses
        foreach (var r in AdvisorReports.Build(w, Content).Where(r => r.Line.Contains(" in wealth among ", StringComparison.Ordinal)))
            Assert.Contains($" in wealth among {n} houses", r.Line);
        Assert.Equal($"{n} houses, and {TheHouses.Nations(w).Count()} nations beyond the Reach", TheHouses.Says(w));
    }

    [Fact]
    public void AHouseThatBreaksAway_IsStillAHouse_ButNoLongerSits_AndTheRaidersAreNoHouse()
    {
        var tc = Start("the_old_lion"); var w = tc.World; int n = TheHouses.Count(w);
        var gone = TheHouses.Of(w).First(h => h.Id != Mine(w).Id);
        gone.PolityId = "a_state_of_its_own";
        Assert.Equal(n, TheHouses.Count(w));
        Assert.Equal(n - 1, TheHouses.Sitting(w).Count());
        Assert.Equal(0, tc.Senate.Weight(w, gone.Id));
        w.Houses[PirateSystem.HouseId] = new House { Id = PirateSystem.HouseId, Name = "The raiders" };
        Assert.Equal(n, TheHouses.Count(w));
        Assert.DoesNotContain(TheHouses.Of(w), h => h.Id == PirateSystem.HouseId);
    }

    [Fact]
    public void ARank_AmongTheHouses_CountsNoNation()
    {
        var w = Start("the_old_lion").World; var mine = Mine(w);
        int before = TheHouses.RankBy(w, mine, h => h.Legitimacy);
        foreach (var nation in TheHouses.Nations(w)) nation.Legitimacy = 100;
        Assert.Equal(before, TheHouses.RankBy(w, mine, h => h.Legitimacy));
        Assert.InRange(before, 1, TheHouses.Count(w));
    }

    // ---------------- 2. what someone thinks of you, in words that follow the figure

    private static readonly string[] Warm = { "devoted", "a friend", "well disposed", "leaning your way" };
    private static readonly string[] Cold = { "leaning against you", "cool", "hostile", "an enemy" };

    [Fact]
    public void ARegardWord_NeverContradictsItsFigure()
    {
        for (int d = -100; d <= 100; d++)
        {
            string word = Regard.Word(d);
            if (d > 0) Assert.Contains(word, Warm); else if (d < 0) Assert.Contains(word, Cold); else Assert.Equal("indifferent", word);
            Assert.Equal(word, ProfileProjection.RegardWord(d));   // the profile card reads the same scale
            // the sentence forms lean the same way as the word
            string thinks = Regard.Thinks(d), think = Regard.Think(d);
            bool warm = thinks.Contains("devoted") || thinks.Contains("friend") || thinks.Contains("well disposed") || thinks.Contains("your way");
            bool cold = thinks.Contains("enemy") || thinks.Contains("hostile") || thinks.Contains("cool") || thinks.Contains("against you");
            Assert.Equal(d > 0, warm); Assert.Equal(d < 0, cold);
            Assert.Equal(d == 0, thinks == "is indifferent to you"); Assert.Equal(d == 0, think == "are indifferent to you");
            Assert.DoesNotContain("nothing", thinks);
            Assert.Equal(Regard.Tone(d) == "up", d >= Regard.Disposed); Assert.Equal(Regard.Tone(d) == "down", d <= -Regard.Disposed);
        }
        Assert.Equal("is well disposed to you", Regard.Thinks(11));   // the review's "+11", once beside "thinks nothing of you"
        Assert.Equal("thinks you an enemy", Regard.Thinks(-78));
        Assert.Equal("+11", Regard.Signed(11)); Assert.Equal("−78", Regard.Signed(-78)); Assert.Equal("0", Regard.Signed(0));
    }

    /// <summary>A house of the Old Lion's Reach with a head and two more of its people, the head set at −78 toward you and the others at +11.</summary>
    private static (TurnController tc, House house, Character head) AHouseOfTwoMinds()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        var house = TheHouses.Sitting(w).First(h => h.Id != me.HouseId && Economy.HeadOf(w, h) is { } hd && w.LivingCharacters().Count(c => c.HouseId == h.Id && c.Id != hd.Id) >= 2);
        var head = Economy.HeadOf(w, house)!;
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id)) w.Relationship(c.Id, me.Id).Disposition = c.Id == head.Id ? -78 : 11;
        return (tc, house, head);
    }

    [Fact]
    public void AHousesTwoFigures_AreSaidApart_TheHeadsFirst_AndTheHeadsIsTheOneTheRulesRead()
    {
        var (tc, house, head) = AHouseOfTwoMinds(); var w = tc.World; var mine = Mine(w);
        var r = Regard.Of(w, house, mine);
        Assert.Equal(-78, r.Head); Assert.Equal(11, r.People); Assert.True(r.Others >= 2); Assert.Equal(head.Name, r.HeadName);
        Assert.Equal(DealingsSystem.RegardOf(w, house, mine), r.Head);   // what trade, loans and gifts read
        Assert.Equal($"{head.Name}, its head, thinks you an enemy (−78); the rest of the house, on average, are well disposed to you (+11).", Regard.Line(r));
        Assert.StartsWith(head.Name, Regard.Line(r));
        Assert.Contains("acts on", Regard.Decides);
    }

    [Fact]
    public void HowAHouseLeansOnYourMotion_FollowsItsHead_NotItsPeople()
    {
        var (tc, house, head) = AHouseOfTwoMinds(); var w = tc.World; var me = w.Protagonist!;
        var motion = new Motion { Id = "facts_levy", Kind = "levy", ProposerHouseId = me.HouseId, ProposedTurn = w.Turn };
        var why = new List<(string why, int by)>(); tc.Senate.RawLean(w, motion, house.Id, false, why);
        Assert.Contains(why, x => x.why.StartsWith("what its head thinks of", StringComparison.Ordinal) && x.by < 0);   // −78 leans it against you
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id)) w.Relationship(c.Id, me.Id).Disposition = c.Id == head.Id ? 40 : -90;
        why.Clear(); tc.Senate.RawLean(w, motion, house.Id, false, why);
        Assert.Contains(why, x => x.why.StartsWith("what its head thinks of", StringComparison.Ordinal) && x.by > 0);   // and +40 for it, whatever the others think
    }

    [Fact]
    public void AHouseWithNoOneElse_IsSaidByItsHeadAlone()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        var lone = TheHouses.Of(w).FirstOrDefault(h => h.Id != me.HouseId && Economy.HeadOf(w, h) is { } hd && !w.LivingCharacters().Any(c => c.HouseId == h.Id && c.Id != hd.Id));
        Assert.NotNull(lone);
        var r = Regard.Of(w, lone!, Mine(w));
        Assert.Equal(0, r.Others);
        Assert.DoesNotContain("rest of the house", Regard.Line(r));
        Assert.EndsWith($"({Regard.Signed(r.Head)}).", Regard.Line(r));
    }

    // ---------------- 4. the consulship under the Imperium

    [Fact]
    public void UnderTheImperium_NoConsulIsElected_AndTheSenateAndTheLectureSaySo()
    {
        var tc = Start("the_imperial_court"); var w = tc.World; var mine = Mine(w);
        Assert.True(w.IsImperium);
        for (int t = 1; t <= 40; t++) { w.Turn = t; Assert.False(ElectionSystem.Due(w)); }   // the engine never holds one
        w.Turn = 1;
        var m = CourtProjection.Build(tc, Content);
        Assert.Null(m.Senate!.Election);   // no count to an election that will not be held
        var (fact, tip) = Consulship.Fact(w, Content.Offices, mine.Id);
        Assert.Equal("No consuls elected", fact);
        Assert.Contains("no consul is elected", tip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("elected in", fact + tip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("elected every", fact + tip, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("the Emperor holds every office", new Praetoria.Core.Commands.StandForConsulCommand(w.ProtagonistId, Content.Offices).Refusal(new Praetoria.Core.Commands.CommandContext(w, TestContent.Rng())));
        // the lecture, in full and folded, says the same thing
        var senate = Content.Academy.Lessons.Single(l => l.Id == "the_senate");
        string full = string.Join(" ", AcademyCatalog.Read(senate, imperium: true).paragraphs), folded = Content.Academy.FirstYears.Lectures["the_senate"].For(imperium: true);
        foreach (var said in new[] { full, folded })
        {
            Assert.Contains("no consul is elected", said, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("elect two consuls", said, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("tenth year", said, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void InTheRepublic_TheConsulLine_IsTheElectionCardsCount()
    {
        var tc = Start("the_old_lion"); var w = tc.World; var mine = Mine(w);
        var el = CourtProjection.Build(tc, Content).Senate!.Election!;
        var (fact, tip) = Consulship.Fact(w, Content.Offices, mine.Id);
        Assert.Equal(el.NextIn == 0 ? "Consuls elected this year" : el.NextIn == 1 ? "Consuls elected next year" : $"Consuls elected in {Counted.Years(el.NextIn)}", fact);
        Assert.Contains($"every {Counted.Years(el.TermTurns)}", tip);
        // while emergency powers run, no election is held, and the line says so
        var holder = w.LivingCharacters().First(c => c.HouseId == mine.Id);
        w.Emergency = new EmergencyPowers { HolderId = holder.Id, HouseId = mine.Id, Cause = "a test", Since = w.Turn, Until = w.Turn + 3 };
        Assert.Equal("No election while the powers run", Consulship.Fact(w, Content.Offices, mine.Id).fact);
    }

    // ---------------- 5. the Academy's age

    [Fact]
    public void AStartAtTheAcademy_GivesItsCadetOneAge_InTheData_OnTheCard_InItsWords_AndInTheGame()
    {
        var (root, _) = Loaded.Value; int starts = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(root, "scenarios"), "*.json"))
        {
            var sc = ScenarioLoader.LoadFile(file); if (!sc.Academy) continue; starts++;
            Assert.Equal(AcademySystem.EntryAge, sc.Protagonist!.Age);   // the file says what the game plays
            Assert.Equal(AcademySystem.EntryAge, sc.AgeAtStart);         // the card and the creator read this
            var w = WorldBuilder.FromScenario(sc, 1);
            Assert.Equal(sc.AgeAtStart, w.Protagonist!.Age);               // and the game opens on it
        }
        Assert.True(starts >= 2);   // The Academy and The Institute
        Assert.Equal("sixteen", Counted.Word(AcademySystem.EntryAge));
        Assert.Equal(AcademySystem.EntryAge, CharacterWorkshop.AcademyAge);   // a cadet of one's own making enters at the same age
    }

    [Fact]
    public void ANumberInWords_IsMadeFromTheFigure()
    {
        Assert.Equal("nought", Counted.Word(0)); Assert.Equal("sixteen", Counted.Word(16)); Assert.Equal("forty", Counted.Word(40));
        Assert.Equal("sixty-eight", Counted.Word(68)); Assert.Equal("a hundred", Counted.Word(100)); Assert.Equal("101", Counted.Word(101));
        Assert.Equal("tenth", Counted.Nth(10)); Assert.Equal("fifth", Counted.Nth(5)); Assert.Equal("twentieth", Counted.Nth(20));
        Assert.Equal("twenty-first", Counted.Nth(21)); Assert.Equal("101st", Counted.Nth(101)); Assert.Equal("112th", Counted.Nth(112));
        Assert.Equal("1 nation", Counted.Nations(1)); Assert.Equal("5 nations", Counted.Nations(5));
    }

    // ---------------- 6. the number words of the lectures and the first steps, against the engine and the starts

    private static string Lecture(string id, bool imperium = false) => string.Join(" ", AcademyCatalog.Read(Content.Academy.Lessons.Single(l => l.Id == id), imperium).paragraphs);
    private static string Brief(string id) => Content.Academy.Lessons.Single(l => l.Id == id).Brief;
    private static string Folded(string id) => Content.Academy.FirstYears.Lectures[id].Republic;

    [Fact]
    public void TheLecturesFigures_AreTheEngines()
    {
        var consuls = ElectionSystem.ConsulOffices(Content.Offices).ToList();
        Assert.All(consuls, d => Assert.Equal(ElectionSystem.Every, d.TermTurns));
        Assert.Contains($"Every {Counted.Nth(ElectionSystem.Every)} year the parties elect {Counted.Word(consuls.Count)} consuls", Lecture("the_senate"));
        Assert.Contains($"{Counted.Word(consuls.Count)} consuls elected every {Counted.Word(ElectionSystem.Every)} years", Brief("the_senate"));
        Assert.Contains($"every {Counted.Nth(ElectionSystem.Every)} year they elect {Counted.Word(consuls.Count)} consuls", Folded("the_senate"));
        int parties = Start("the_old_lion").World.Factions.Count;
        Assert.Contains($"{Cap(Counted.Word(parties))} parties sit in the chamber", Lecture("the_senate"));
        Assert.Contains($"{Counted.Word(parties)} parties", Brief("the_senate"));
        Assert.Contains($"{Cap(Counted.Word(parties))} parties sit in the chamber", Folded("the_senate"));
        int estates = Content.Policies.Estates.Count;
        Assert.Contains($"{Cap(Counted.Word(estates))} estates", Lecture("estates_and_law"));
        Assert.Contains($"{Cap(Counted.Word(estates))} estates", Folded("estates_and_law"));
        int nations = Content.Nations.Defs.Count;
        Assert.Contains($"Beyond the rim are {Counted.Word(nations)} nations", Lecture("beyond_the_reach"));
        Assert.Contains($"{Counted.Word(nations)} nations lie beyond it on the map", Brief("beyond_the_reach"));
        Assert.Contains($"{Cap(Counted.Word(nations))} nations lie beyond the rim", Folded("beyond_the_reach"));
        Assert.Contains($"tribute to the chair for {Counted.Word(NationSystem.SubduedTurns)} years", Lecture("beyond_the_reach"));
        Assert.Contains($"pays it for {Counted.Word(NationSystem.PaidYears)} years", Lecture("beyond_the_reach"));
        Assert.Contains($"If nobody fights for {Counted.Word(NationSystem.ExhaustionTurns)} years", Lecture("beyond_the_reach"));
        Assert.Contains($"come of age at {Counted.Word(DynastySystem.AgeOfMajority)}", Lecture("the_dynasty"));
        Assert.Contains($"under {Counted.Word(DynastySystem.AgeOfMajority)}, a regent", Lecture("the_dynasty"));
        int cap = ActionPools.ForPlayer().Cap;
        Assert.Contains($"holds {Counted.Word(cap)} at most", Lecture("the_turn"));
        Assert.Contains($"hold {cap} at most", Folded("the_turn"));
        Assert.Equal(2, AcademySystem.StandingWeight);
        Assert.StartsWith("Standing counts twice in the order of merit", Content.Academy.FirstYears.Tip("standing"));
    }

    [Fact]
    public void TheNationsAreOnTheMap_AsTheLectureNowSays()
    {
        var w = Start("the_old_lion").World;
        Assert.All(w.Nations, n => Assert.True(n.OnMap));
        Assert.All(w.Nations, n => Assert.Contains(w.Holdings.Values, h => h.IsPlanet && h.OwnerId == n.HouseId));
        string beyond = Lecture("beyond_the_reach") + " " + Brief("beyond_the_reach");
        Assert.DoesNotContain("not on the map", beyond); Assert.DoesNotContain("off the map", beyond); Assert.DoesNotContain("leaves the map", beyond);
    }

    [Fact]
    public void TheFirstStepsFigures_AreTheStarts()
    {
        string Steps(string start) => string.Join(" ", Content.Academy.FirstYears.Starts[start].Select(s => s.Text));
        var lion = Start("the_old_lion").World;
        Assert.Contains($"You are {Counted.Word(lion.Protagonist!.Age)}.", Steps("the_old_lion"));
        foreach (var start in new[] { "the_old_lion", "the_circling_heir" })
        {
            var w = start == "the_old_lion" ? lion : Start(start).World;
            Assert.Contains($"one of your {Counted.Word(w.HoldingsOf(Mine(w).Id).Count(h => h.IsPlanet))} worlds", Steps(start));
        }
        var fallen = Start("the_fallen_house"); Assert.Contains($"{Cap(Counted.Word(fallen.Senate.Weight(fallen.World, Mine(fallen.World).Id)))} seats are few", Steps("the_fallen_house"));
        var newMan = Start("the_new_man"); Assert.Equal(1, newMan.Senate.Weight(newMan.World, Mine(newMan.World).Id)); Assert.Contains("Your house has one seat", Steps("the_new_man"));
    }
}
