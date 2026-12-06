using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Words and screens (docs/PERSONA_PLAYTEST.md, A): a named man is "he", a named woman "she", and only a person whose sex
/// is not known is "they"; counts agree with their nouns; a name is not given a second "the".</summary>
public class PersonaWordsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private sealed class Fixed : IRng { private readonly double _d; public Fixed(double d) => _d = d; public ulong State => 0; public double NextDouble() => _d; public int NextInt(int lo, int hi) => hi <= lo ? lo : lo + (int)(_d * (hi - lo)); }
    private static House Other(World w) => w.Houses.Values.Where(h => h.Id != w.Protagonist!.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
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

    // ---------------- A4: a report names its subject ----------------

    private static Motion Act(World w, string law, string option, string proposer, bool resolved, params (string house, int vote)[] votes)
    {
        var m = new Motion { Id = "act_" + law, Kind = "act", LawId = law, LawOption = option, ProposerHouseId = proposer, ProposedTurn = w.Turn - 1, Resolved = resolved, Passed = resolved, ResolvedTurn = resolved ? w.Turn : 0, ForWeight = 40, AgainstWeight = 22 };
        foreach (var (h, v) in votes) m.Votes[h] = v;
        w.Motions.Add(m); return m;
    }

    [Fact]
    public void A4_The_Act_that_carried_is_named_with_who_moved_it_and_how_the_house_voted()
    {
        var w = NewWorld(); string mine = w.Protagonist!.HouseId; var other = Other(w);
        Act(w, "reach_tolls", "heavy", other.Id, resolved: true, (mine, 1), (other.Id, 1));
        string facts = ReportFacts.For(w, Content.Events.First(e => e.Id == "the_act_carries"), Content);
        Assert.Equal($"The Act, carried in year {w.Turn} by 40 to 22: the Tolls of the Reach, now heavy tolls throughout the Reach. {other.Name} moved it, and your house voted for it.", facts);
    }

    [Fact]
    public void A4_An_Act_before_the_Senate_is_named()
    {
        // the report "An Act Before the Senate" is retired: it sold for 1 influence what the chamber shows free (persona playtest, round 2,
        // C-12). The open Act is named on the chamber's own card, by its description, and the report of one carried names it as before
        var w = NewWorld(); w.Turn = 5; var other = Other(w);
        Assert.DoesNotContain(Content.Events, e => e.Id == "an_act_before_the_senate");
        Act(w, "letters_of_marque", "sanctioned", other.Id, resolved: true);
        string facts = ReportFacts.For(w, Content.Events.First(e => e.Id == "the_act_carries"), Content);
        Assert.Contains("Letters of Marque, now sanctioned throughout the Reach.", facts);
        // and an option that names the Reach is not said "throughout the Reach" twice
        Assert.Equal("", SenateSystem.Throughout("Citizenship for the whole Reach"));
        Assert.Equal(" throughout the Reach", SenateSystem.Throughout("Sanctioned"));
    }

    [Fact]
    public void A4_The_Act_that_fell_on_a_friend_is_the_one_the_friends_house_voted_against()
    {
        var w = NewWorld(); string mine = w.Protagonist!.HouseId; var other = Other(w); var friend = Economy.HeadOf(w, other)!;
        Act(w, "reach_tolls", "heavy", mine, resolved: true, (mine, 1), (other.Id, -1));
        Act(w, "letters_of_marque", "forbidden", mine, resolved: true, (mine, 1), (other.Id, 1));
        var def = Content.Events.First(e => e.Id == "the_senates_act_falls_on_a_friend");
        string facts = ReportFacts.For(w, def, Content, new Binding(w.ProtagonistId).With("friend", friend.Id));
        Assert.Contains("the Tolls of the Reach, now heavy tolls", facts); Assert.DoesNotContain("Letters of Marque", facts);
    }

    [Fact]
    public void A4_The_enemy_who_died_is_named_and_forgotten_with_the_news()
    {
        var w = NewWorld(); var me = w.Protagonist!; var other = Other(w); var enemy = Economy.HeadOf(w, other)!;
        me.Life ??= new Life(); me.Life.Enemies[enemy.Id] = w.Turn - LifeSystem.OldTieYears;
        enemy.Alive = false; LifeSystem.Died(w, enemy);
        var def = Content.Events.First(e => e.Id == "the_enemy_is_dead");
        Assert.Equal($"Who died: {enemy.Name} of {other.Name}, at {enemy.Age}.", ReportFacts.For(w, def, Content));
        w.Turn += 2; LifeSystem.Tick(w);
        Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(LifeSystem.EnemyDiedFlag, StringComparison.Ordinal));
    }

    [Fact]
    public void A4_The_knife_traced_home_names_the_one_who_sent_it_and_the_house()
    {
        var w = NewWorld(); var other = Other(w); var target = Person(w, "target", "female");
        var knife = new Character { Id = "knife", Name = "Test knife", HouseId = other.Id, Age = 40, Sex = "male" }; w.Characters[knife.Id] = knife; other.Members.Add(knife.Id);
        w.PoolsFor(knife.Id).Agents = 9;
        Assert.True(new CommandExecutor().TryExecute(new AssassinateCommand(knife.Id, target.Id), new CommandContext(w, new Fixed(0.99))));
        Assert.True(target.Alive); Assert.Contains(AssassinateCommand.KnifeChar, knife.Flags); Assert.True(w.HasFlag("assassin_any"));

        var def = Content.Events.First(e => e.Id == "the_knife_traced_home");
        var binding = Binder.TryBind(def, w, TestContent.Rng())!; Assert.True(binding.TryGet("sender", out var sender)); Assert.Equal(knife.Id, sender);
        var text = Content.Text(def.Id)!; var ctx = new EvalContext(w, binding, TestContent.Rng(), Content);
        Assert.Contains($"traced to {knife.Name} of {other.Name}", TextRenderer.Substitute(text.Body, ctx));
        Assert.Equal($"Lay the proof before the chamber and name {other.Name}.", TextRenderer.Substitute(text.Choices["name_them"], ctx));

        // a knife between two other houses is not one the player's steward traces
        knife.Flags.Remove(AssassinateCommand.KnifeChar); Assert.Null(Binder.TryBind(def, w, TestContent.Rng()));
    }

    // ---------------- A5: Undo says what it would take back in the player's words ----------------

    [Fact]
    public void A5_A_command_says_itself_by_the_names_on_the_screen()
    {
        var w = NewWorld(); var me = w.Protagonist!; var cat = Content.Holdings;
        var seat = w.HoldingsOf(me.HouseId).First(h => h.IsPlanet); var sys = w.Galaxy!.System(seat.SystemId)!;
        int primary = sys.Bodies.FindIndex(b => b.IsPrimary); var work = cat.Works.First(x => !x.Name.StartsWith("The ", StringComparison.Ordinal));
        string build = ((ICommand)new BuildWorkCommand(me.Id, sys.Id, primary, work.Id, cat)).Said(w);
        Assert.Equal($"build the {work.Name} at {seat.Name}", build); Assert.DoesNotContain("body", build);
        var track = cat.Infrastructure.First();
        Assert.Equal($"lay {track.Name.ToLowerInvariant()} {SystemWorks.Roman(SystemWorks.Level(w, sys.Id, track.Id) + 1)} at {sys.Name}", ((ICommand)new InvestInfrastructureCommand(me.Id, sys.Id, track.Id, cat)).Said(w));

        // clout sold without a market of the house's own: what was had for it, and the good by its name on the screen
        var rate = new ExchangeRate(Resource.Influence, Resource.Credits, 1, 4);
        string sold = ((ICommand)new ExchangeCommand(me.Id, rate, cat)).Said(w);
        Assert.StartsWith("exchange 1 clout for ", sold); Assert.EndsWith(" credits", sold); Assert.DoesNotContain("influence", sold); Assert.DoesNotContain("→", sold);
        Assert.Contains(Money.Of(Resource.Credits, ExchangeCommand.Received(w, me.HouseId, rate, cat, 1)), sold);
    }

    // ---------------- A6: an answer's price is said by the name of what it takes ----------------

    /// <summary>"(1 influence)" is the year's influence, the pool an answer's cost draws on; "(1 clout)" is the house's store, which an
    /// answer takes by an effect. An answer that says one and takes the other was the playtest's "(1 influence)" charged in clout.</summary>
    [Fact]
    public void A6_An_answer_that_names_its_price_names_what_it_takes()
    {
        var price = new System.Text.RegularExpressions.Regex(@"\((\d+) (influence|clout)\b");
        var wrong = new List<string>();
        foreach (var def in Content.Events)
        {
            if (Content.Text(def.Id) is not { } text) continue;
            foreach (var choice in def.Choices)
            {
                var said = new List<string>(); if (text.Choices.TryGetValue(choice.Id, out var s)) said.Add(s);
                foreach (var v in text.Versions) if (v.Choices.TryGetValue(choice.Id, out var vs)) said.Add(vs);
                int pool = choice.Cost.GetValueOrDefault(Pool.Influence), clout = -choice.Effects.OfType<AdjustResourceEffect>().Where(e => e.ResourceKey == Resource.Influence).Sum(e => e.Delta);
                foreach (var line in said)
                    foreach (System.Text.RegularExpressions.Match m in price.Matches(line))
                        if (int.Parse(m.Groups[1].Value) != (m.Groups[2].Value == "influence" ? pool : clout)) wrong.Add($"{def.Id}/{choice.Id}: {m.Value} (influence {pool}, clout {clout})");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    // ---------------- A8: one who is ill is not called hale ----------------

    [Fact]
    public void A8_One_who_is_ill_is_said_to_be_ill_not_hale_or_sound()
    {
        var w = NewWorld(); var c = Person(w, "patient", "female"); c.Health = 90;
        Assert.Equal("hale", LifeSystem.HealthName(c)); Assert.False(LifeSystem.IllBesides(c));
        c.Flags.Add(LifeSystem.IllChar);
        Assert.Equal("ill", LifeSystem.HealthName(c)); Assert.False(LifeSystem.IllBesides(c));
        c.Health = LifeSystem.Sound; Assert.Equal("ill", LifeSystem.HealthName(c));
        c.Health = LifeSystem.Frail - 1; Assert.Equal("frail", LifeSystem.HealthName(c)); Assert.True(LifeSystem.IllBesides(c));   // "frail, and ill"
        c.Health = 90; var profile = ProfileProjection.Build(w, Content, c.Id)!; Assert.Equal("ill", profile.HealthName); Assert.Contains("Ill, and", profile.Story);
    }
}
