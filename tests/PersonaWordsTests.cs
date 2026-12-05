using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Words and screens (docs/PERSONA_PLAYTEST.md, A): a named man is "he", a named woman "she", and only a person whose sex
/// is not known is "they"; counts agree with their nouns; a name is not given a second "the".</summary>
public class PersonaWordsTests
{
    private static World NewWorld() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
    private static Character Person(World w, string id, string sex, string goal = "")
    {
        var house = w.House(w.Protagonist!.HouseId)!;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = house.Id, Age = 30, Sex = sex, CareerTrack = "law", CareerRank = 1 };
        if (goal.Length > 0) c.Pursuit = new Pursuit { Goal = goal };
        w.Characters[id] = c; house.Members.Add(id); return c;
    }

    /// <summary>The lines the playtest heard as "they" of a named person, built for a man and for a woman (A1).</summary>
    private static string[] Lines(World w, Character c, Character other) =>
    [
        HeadSystem.Cause(c, other) ?? "",
        AmbitionSystem.Wants("command_a_fleet", c),
        AmbitionSystem.Wants("master_the_senate", c),
        AmbitionSystem.HelpSays(w, c),
        Marks.Tip("hidden", c), Marks.Tip("passed_over", c), Marks.Tip("lesser_branch", c), Marks.Tip("skimmed", c),
        Marks.Tip("has_a_patron", c), Marks.Tip("owes_you", c), Marks.Tip("mentor_proud", c),
    ];

    [Fact]
    public void A1_Lines_said_of_a_named_man_or_woman_say_he_or_she_and_never_they()
    {
        var w = NewWorld();
        var man = Person(w, "marcus", "male", "restore_house_fortunes"); var woman = Person(w, "livia", "female", "restore_house_fortunes");
        var high = Person(w, "high", "male"); high.CareerRank = 1 + HeadSystem.RankLead;

        var his = string.Join(" ", Lines(w, man, high)); var hers = string.Join(" ", Lines(w, woman, high));
        foreach (var said in new[] { his, hers })
            foreach (var they in new[] { " they ", " them ", " their ", "themselves", "They ", "Their " })
                Assert.DoesNotContain(they, said);
        Assert.Contains(" him ", his); Assert.Contains(" his ", his); Assert.Contains("himself", his); Assert.DoesNotContain(" her ", his);
        Assert.Contains(" her ", hers); Assert.Contains("herself", hers); Assert.DoesNotContain(" his ", hers); Assert.DoesNotContain("himself", hers);

        Assert.Equal("stands well above him in rank", HeadSystem.Cause(man, high)); Assert.Equal("stands well above her in rank", HeadSystem.Cause(woman, high));
        Assert.Equal("a command of her own", AmbitionSystem.Wants("command_a_fleet", woman));
        Assert.Equal("Fostered away in secret. No report can reach her, and she is still an heir.", Marks.Tip("hidden", woman));
        Assert.Equal("He owes you a turn, and knows it.", Marks.Tip("owes_you", man));
        Assert.Equal("himself", Pronoun.Himself(man)); Assert.Equal("herself", Pronoun.Himself(woman));
    }

    [Fact]
    public void A1_A_request_is_said_of_the_one_who_asks()
    {
        var w = NewWorld(); var woman = Person(w, "livia", "female", "amass_a_fortune"); var man = Person(w, "marcus", "male", "master_the_senate");
        woman.Pursuit!.Request = AmbitionSystem.Stake; woman.Pursuit.RequestArg = "5000";
        man.Pursuit!.Request = AmbitionSystem.Word;
        Assert.StartsWith("asks the house to stake her ", AmbitionSystem.RequestSays(w, woman));
        Assert.Equal("asks you to speak for his promotion", AmbitionSystem.RequestSays(w, man));
    }

    [Fact]
    public void A1_Nobody_in_particular_is_still_they()
    {
        var w = NewWorld(); var nobody = Person(w, "unknown", "");
        Assert.Equal("a command of their own", AmbitionSystem.Wants("command_a_fleet"));
        Assert.Equal("a command of their own", AmbitionSystem.Wants("command_a_fleet", nobody));
        Assert.Equal("themselves", Pronoun.Himself(nobody));
        Assert.Equal("Fostered away in secret. No report can reach them, and they are still an heir.", Marks.Tip("hidden"));
        Assert.Equal("They owe you a turn, and know it.", Marks.Tip("owes_you"));
    }

    /// <summary>A2: granting the command of a fleet nobody commands costs nothing, and says so; it costs the regard of the one who has it.</summary>
    [Fact]
    public void A2_A_command_nobody_holds_costs_nothing_and_one_held_costs_its_holder()
    {
        var w = NewWorld(); var asker = Person(w, "asker", "male", "command_a_fleet"); var sitting = Person(w, "sitting", "female");
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == asker.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        asker.Pursuit!.Request = AmbitionSystem.Command; asker.Pursuit.RequestArg = fleet.Id;
        fleet.AdmiralId = "";
        Assert.Equal("nothing", AmbitionSystem.GrantCosts(w, asker));
        fleet.AdmiralId = sitting.Id;
        Assert.Equal($"the regard of {sitting.Name}, who has the command now", AmbitionSystem.GrantCosts(w, asker));
        fleet.AdmiralId = w.ProtagonistId;
        Assert.Equal("your own command of it", AmbitionSystem.GrantCosts(w, asker));
    }

    /// <summary>A3: a venture named "The Lucent Bank" is said "the Lucent Bank", never "the The Lucent Bank".</summary>
    [Fact]
    public void A3_A_venture_name_carries_no_article_of_its_own()
    {
        Assert.Equal("Lucent Bank", ScenarioLoader.Bare("The Lucent Bank")); Assert.Equal("Theron Yards", ScenarioLoader.Bare("Theron Yards"));
        var w = NewWorld();
        Assert.NotEmpty(w.Businesses);
        Assert.DoesNotContain(w.Businesses.Values, b => b.Name.StartsWith("The ", StringComparison.Ordinal));
    }

    /// <summary>A3: a house that follows the player's vote is named, then said of as "it": "House Harrow: it holds a province under you".</summary>
    [Fact]
    public void A3_A_house_that_follows_your_vote_reads_as_a_sentence()
    {
        var s = new VoteStake("follows", "h", "House Harrow", "", "it holds a province under you", 0, 0, 0, 0, 5);
        Assert.Equal("House Harrow: it holds a province under you, and so it leans 5 the way you vote, for or against.", s.Says);
    }

    [Fact]
    public void A3_One_of_a_thing_is_said_in_the_singular()
    {
        Assert.Equal("1 seat", Counted.Seats(1)); Assert.Equal("2 seats", Counted.Seats(2));
        Assert.Equal("1 hull", Counted.Hulls(1)); Assert.Equal("1 vote", Counted.Of(1, "vote"));
    }
}
