using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The QA pass of the Dynasty and Chronicle windows (The Old Lion, twelve years in, every window photographed): the tree drew
/// Corvin under his uncle, the marriage was younger than its eldest child, an ambition that was had asked for a fleet, the dead left out the
/// old head, the counts said "1 time" and "1 of the house is married" of two, and a life named five children beside four faces.</summary>
public class QaDynastyChronicleTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w) Start(string scenario = "the_old_lion")
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        return (tc, w);
    }
    private static string Web(params string[] path) => File.ReadAllText(Path.Combine(new[] { ContentLocator.FindContentDir(), "..", "src", "Web" }.Concat(path).ToArray()));
    /// <summary>The blood of the head's house, as the Dynasty window reckons it for the tree.</summary>
    private static List<Character> Kin(World w) => w.Characters.Values.Where(x => x.HouseId == w.Protagonist!.HouseId && !HouseholdSystem.IsFound(x)).ToList();

    [Fact]
    public void The_tree_draws_a_child_from_between_its_own_parents_when_both_are_dead()
    {
        var (_, w) = Start();
        // Helene dies, then Bastien, then the old head: no marriage of record is left between Aurel and Helene
        DynastySystem.Die(w, "helene_castellan"); DynastySystem.Die(w, "bastien_castellan"); DynastySystem.Die(w, "aurel_castellan");
        Assert.Equal("corvin_castellan", w.ProtagonistId);
        Assert.DoesNotContain(w.Marriages, m => m.Has("aurel_castellan"));
        Assert.Equal("helene_castellan", FamilyTree.Spouse(w, w.Char("aurel_castellan")!)?.Id);   // the bond of marriage outlasts the record

        var tree = FamilyTree.Lay(w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, Kin(w));
        var at = tree.Nodes.ToDictionary(n => n.Id);
        var aurel = at["aurel_castellan"]; var helene = at["helene_castellan"]; var corvin = at["corvin_castellan"];
        // the couple stand side by side, nobody between them on their row
        Assert.Equal(aurel.Y, helene.Y);
        Assert.DoesNotContain(tree.Nodes, n => n.Y == aurel.Y && n.X > Math.Min(aurel.X, helene.X) && n.X < Math.Max(aurel.X, helene.X));
        // the double line joins them, and Corvin's line falls from between the two of them
        Assert.Contains(tree.Spouses, s => s.X1 == Math.Min(aurel.X, helene.X) && s.X2 == Math.Max(aurel.X, helene.X) && s.Y == aurel.Y);
        var line = Assert.Single(tree.Links, l => l.X2 == corvin.X && l.Y2 == corvin.Y);
        Assert.Equal((aurel.X + helene.X) / 2, line.X1, 3); Assert.True(line.Two);
        Assert.NotEqual(at["bastien_castellan"].X, line.X1);
        // and the window draws the Core's tree
        Assert.Contains("FamilyTree.Lay(w, p, house, kin)", Web("Components", "DynastyScreen.razor"));
    }

    [Fact]
    public void A_marriage_the_world_opens_with_is_older_than_its_eldest_child()
    {
        var (_, w) = Start();
        foreach (var (a, b) in new[] { ("corvin_castellan", "ysolde_castellan"), ("aurel_castellan", "helene_castellan") })
        {
            var m = Assert.Single(w.Marriages, x => x.Has(a) && x.Has(b));
            int eldest = w.Characters.Values.Where(k => (k.FatherId == a && k.MotherId == b) || (k.FatherId == b && k.MotherId == a)).Max(k => k.Age);
            Assert.Equal(-(eldest + 1), m.Since);   // the world opened in year 0: wed the year before the eldest was born
            Assert.Equal($"for {Counted.Years(w.Turn - m.Since)}", CourtshipSystem.WedSays(w, m));   // never "since year −10"
        }
        // the card's figure runs ahead of the eldest child's age, and both rise a year a year (the QA picture, year 13: "13 years", Tamsin 21)
        var cy = w.Marriages.Single(x => x.Has("corvin_castellan"));
        Assert.True(w.Turn - cy.Since > w.Char("tam_castellan")!.Age);
        // a marriage made in play is dated the year it is made
        var x = new Character { Id = "x_wed", Name = "X Wed", HouseId = "castellan", Age = 30, Sex = "male" }; var y = new Character { Id = "y_wed", Name = "Y Wed", HouseId = "castellan", Age = 28, Sex = "female" };
        w.Characters[x.Id] = x; w.Characters[y.Id] = y; w.Relationship(x.Id, y.Id).Bond = BondType.Marriage; w.Relationship(y.Id, x.Id).Bond = BondType.Marriage;
        CourtshipSystem.Sync(w, announce: true);
        var made = w.Marriages.Single(m => m.Has(x.Id)); Assert.Equal(w.Turn, made.Since); Assert.Equal($"since year {w.Turn}", CourtshipSystem.WedSays(w, made));
        // a childless couple the world opens with: wed when the younger came of age
        Assert.Equal(28 - DynastySystem.AgeOfMajority, CourtshipSystem.WedBefore(w, x, y));
    }

    [Fact]
    public void One_who_commands_what_she_asked_for_is_told_what_is_left_not_to_find_a_fleet()
    {
        var (tc, w) = Start(); var me = w.Protagonist!; var mine = w.House(me.HouseId)!; var ctx = new CommandContext(w, TestContent.Rng());
        var c = new Character { Id = "tam_test", Name = "Tam Test", HouseId = mine.Id, Age = 21, Sex = "female", Ambition = "command_a_fleet", CareerTrack = "military", CareerRank = 1, FatherId = me.Id };
        w.Characters[c.Id] = c; mine.Members.Add(c.Id);
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        c.Pursuit = new Pursuit { Goal = "command_a_fleet", Since = w.Turn, Progress = 8 };
        Assert.Contains("under Military", AmbitionSystem.HelpSays(w, c));   // with no command, a fleet is what would help
        fleet.AdmiralId = c.Id;
        int Tick() { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); return c.Pursuit!.Progress; }
        Assert.Equal(42, Tick()); Assert.Equal($"Commands {fleet.Name}.", c.Pursuit!.Note);
        string says = AmbitionSystem.HelpSays(w, c);
        Assert.DoesNotContain("A fleet to command", says); Assert.Contains($"leave her in command of {fleet.Name}", says); Assert.Contains("after 2 more years in it", says);
        Assert.Equal(76, Tick()); Assert.Contains("after 1 more year in it", AmbitionSystem.HelpSays(w, c));
        Tick(); Assert.True(c.Pursuit.Fulfilled); Assert.Equal("", AmbitionSystem.HelpSays(w, c));   // as it said: two more years, and she has it
    }

    [Fact]
    public void How_often_the_head_helped_and_the_seat_passed_is_said_in_counted_words()
    {
        Assert.Equal(new[] { "never", "once", "twice", "3 times" }, new long[] { 0, 1, 2, 3 }.Select(Counted.Often));
        Assert.Equal("you have never helped, and have said no twice", AmbitionSystem.AnsweredSays(new Pursuit { Helped = 0, Refused = 2 }));
        Assert.Equal("you have helped once, and never said no", AmbitionSystem.AnsweredSays(new Pursuit { Helped = 1, Refused = 0 }));
        Assert.Equal("you have helped twice and said no 3 times", AmbitionSystem.AnsweredSays(new Pursuit { Helped = 2, Refused = 3 }));
        Assert.Equal("", AmbitionSystem.AnsweredSays(new Pursuit()));
        Assert.Contains("AmbitionSystem.AnsweredSays(u)", Web("Components", "AmbitionsPanel.razor"));
        Assert.DoesNotContain("you have helped {Counted.Times", Web("Components", "AmbitionsPanel.razor"));
        Assert.Contains("The seat has passed {Counted.Often(w.Successions.Count)}", Web("Components", "DynastyScreen.razor"));
    }

    [Fact]
    public void The_marriages_lede_counts_the_people_of_the_house_who_are_married()
    {
        string src = Web("Components", "CourtshipPanel.razor");
        Assert.Contains("int wed = marriages.Sum(m => new[] { m.A, m.B }.Count(id => w.Char(id)?.HouseId == house.Id));", src);
        Assert.Contains("{wed} of the house {(wed == 1 ? \"is\" : \"are\")} married", src);
        Assert.DoesNotContain("{marriages.Count} of the house", src);
        // The Old Lion opens with two marriages wholly of the house: four of it are married
        var (_, w) = Start(); var house = w.Protagonist!.HouseId;
        Assert.Equal(4, w.Marriages.Where(m => w.Char(m.A)?.HouseId == house || w.Char(m.B)?.HouseId == house).Sum(m => new[] { m.A, m.B }.Count(id => w.Char(id)?.HouseId == house)));
    }

    [Fact]
    public void The_old_heads_death_stands_with_the_houses_dead_and_is_told_once()
    {
        var (_, w) = Start(); w.Turn = 3;
        DynastySystem.Die(w, "helene_castellan"); w.Turn = 4; DynastySystem.Die(w, "bastien_castellan"); w.Turn = 5; DynastySystem.Die(w, "aurel_castellan", "of old age");
        var rec = Assert.Single(w.Deaths, d => d.PersonId == "aurel_castellan");
        Assert.True(rec.Head); Assert.False(rec.Heir); Assert.Equal(5, rec.Turn); Assert.Equal("of old age", rec.How);
        Assert.Contains("The seat came to you, and his purse and what he held went as his will said.", rec.Passed);
        Assert.DoesNotContain(rec.Passed, p => p.Contains("comes to you"));   // the will, not the rule for the house's other dead, says where the purse went
        // the list, the count and the tab agree: every dead one of the blood has a record
        var deadKin = Kin(w).Where(k => !k.Alive).Select(k => k.Id).OrderBy(x => x).ToList();
        Assert.Equal(deadKin, w.Deaths.Select(d => d.PersonId).OrderBy(x => x).ToList());
        Assert.DoesNotContain(w.News, n => n.SubjectId == "aurel_castellan" && n.Text.Contains("of your house has died"));   // told by the seat's passing
        // the year's report says it once, as the seat's passing, and the year's cards stage it once
        w.Turn = 6;
        var brief = YearInBrief.For(w, Content);
        Assert.Single(brief, l => l.Text.Contains("Aurel Castellan"));
        Assert.Contains(brief, l => l.Text.StartsWith("Aurel Castellan, head of the house, died at", StringComparison.Ordinal));
        Assert.Single(YearMoments.For(w, Content), m => m.Subject == "aurel_castellan");
    }

    [Fact]
    public void The_chronicles_six_tabs_close_up_before_one_runs_under_the_frame()
    {
        // the House's rule for its six (house.css) is not the Chronicle's: its own close up under 52rem, the docked window being 46rem at
        // 1600 by 1000, and lose their icons under 44rem; the shared rules, which the House keeps its icons by, are untouched
        string css = Web("wwwroot", "css", "win", "chronicle.css");
        Assert.Contains("@container tabs (max-width: 52rem) { .chron-win .ui-tabs[data-n=\"6\"] .ui-tab { padding: 0 .6rem; gap: .4rem; } }", css);
        Assert.Contains("@container tabs (max-width: 44rem) { .chron-win .ui-tabs[data-n=\"6\"] .ui-tab > .icon { display: none; } }", css);
        Assert.Contains("@container tabs (max-width: 40rem) { .ui-tabs[data-n=\"6\"] .ui-tab > .icon { display: none; } }", Web("wwwroot", "css", "app.css"));
        Assert.Contains("<div class=\"chron-win\"", Web("Components", "ChronicleScreen.razor"));
        Assert.Contains("The seat has passed {Counted.Often(w.Successions.Count)}", Web("Components", "ChronicleScreen.razor"));
    }

    [Fact]
    public void A_life_shows_a_face_for_each_child_it_names_or_how_many_more()
    {
        var (_, w) = Start();
        DynastySystem.Die(w, "aurel_castellan");
        var corvin = w.Char("corvin_castellan")!;
        foreach (var (id, age) in new[] { ("tib_test", 3), ("otti_test", 2), ("rafe_test", 1) })
        { w.Characters[id] = new Character { Id = id, Name = id + " Castellan", HouseId = corvin.HouseId, Age = age, Sex = "male", FatherId = corvin.Id, MotherId = "ysolde_castellan" }; }
        var row = LifePage.For(w, Content, corvin.Id)!.Of(LifePage.Children)!;
        Assert.StartsWith("Five: ", row.Text); Assert.Equal(5, row.Faces.Count);
        string src = Web("Components", "LifePages.razor");
        Assert.Contains("LifePage.FacesShown", src); Assert.Contains("class=\"cb-more\"", src);
        Assert.Contains(".cb-more {", Web("wwwroot", "css", "win", "chronicle.css"));
    }

    [Fact]
    public void The_household_list_says_a_marriage_the_world_opened_with_in_years_not_a_year_before_the_first()
    {
        // a marriage the world opens with is dated before year 1, so "since year {Since}" could read "since year -14"
        string src = Web("Components", "HouseholdPanel.razor");
        Assert.Contains("CourtshipSystem.WedSays(w, mar)", src);
        Assert.DoesNotContain("since year {mar.Since}", src);
        var w = new World { Turn = 13 };
        Assert.Equal("for 27 years", CourtshipSystem.WedSays(w, new Marriage { Since = -14 }));
        Assert.Equal("since year 4", CourtshipSystem.WedSays(w, new Marriage { Since = 4 }));
    }
}
