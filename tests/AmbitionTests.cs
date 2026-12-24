using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Ambitions (docs/AMBITIONS.md): the people of the house go after what they want by themselves, ask the head for help
/// now and then, and succeed or are thwarted.</summary>
public class AmbitionTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static Character Kin(World w, House h, Character head, string id, string ambition, int age = 30)
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = age, Sex = "male", Ambition = ambition, CareerTrack = "military", CareerRank = 1, FatherId = head.Sex == "female" ? "" : head.Id, MotherId = head.Sex == "female" ? head.Id : "" };
        w.Characters[id] = c; h.Members.Add(id); w.Relationship(id, head.Id).Disposition = 30; return c;
    }
    /// <summary>Everyone else of the house told not to ask (the head's own "never ask again"), so that the one under test is the only one
    /// who asks: a kin request is not made by another of the house within ten years of the same request (the persona playtest, B-21), and
    /// Corvin Castellan, who wants a command, and Ysolde, who wants a stake, would otherwise ask first.</summary>
    private static void OnlyAsker(World w, House mine, params Character[] askers)
    {
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && askers.All(a => a.Id != o.Id))) w.WorldCounters[AmbitionSystem.HushKey(o.Id)] = int.MaxValue;
    }
    private static void Years(TurnController tc, World w, CommandContext ctx, int n) { for (int i = 0; i < n; i++) { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); } }
    private static bool Do(TurnController tc, World w, CommandContext ctx, ICommand cmd) => tc.Executor.TryExecute(cmd, ctx);

    /* docs/PLAYTHROUGH.md, Medium, Family: "More than yes or no to a relative, and a way to help with what they want" (F36, F88). */
    [Fact]
    public void The_head_may_answer_not_yet_once_and_is_told_what_would_help()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "officer", "command_a_fleet"); c.Skills["tactics"] = 9;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First(); var sitting = Kin(w, mine, me, "sitting", ""); fleet.AdmiralId = sitting.Id;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != fleet.Id)) f.AdmiralId = me.Id;
        Assert.Equal($"{Pronoun.He(c)} {Pronoun.Verb(c, "have", "has")} asked for nothing", new AmbitionCommand(me.Id, AmbitionCommand.Later, c.Id, tc.Ambitions).Refusal(ctx));
        OnlyAsker(w, mine, c);
        Years(tc, w, ctx, 2); Assert.Equal(AmbitionSystem.Command, c.Pursuit!.Request);
        Assert.Contains("under Military", AmbitionSystem.HelpSays(w, c));                         // what would help is said whether or not they ask
        // not yet: the request stands, the wait begins again, and it costs less than a no
        int regard = w.Relationship(c.Id, me.Id).Disposition; int since = c.Pursuit.RequestSince; w.Turn++;
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Later, c.Id, tc.Ambitions)));
        Assert.Equal(AmbitionSystem.Command, c.Pursuit.Request); Assert.True(c.Pursuit.RequestSince > since); Assert.Equal(w.Turn, c.Pursuit.RequestSince); Assert.Equal(regard - AmbitionSystem.DeferRegard, w.Relationship(c.Id, me.Id).Disposition);
        Assert.Equal(0, c.Pursuit.Refused); Assert.True(AmbitionSystem.DeferRegard < 8);
        // once only: after that it is yes or no
        Assert.Contains("yes or no now", new AmbitionCommand(me.Id, AmbitionCommand.Later, c.Id, tc.Ambitions).Refusal(ctx));
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, tc.Ambitions))); Assert.Equal(c.Id, fleet.AdmiralId);
        // each ambition says something, and one that is had says nothing
        foreach (var goal in new[] { "amass_a_fortune", "restore_house_fortunes", "master_the_senate", "outshine_all_rivals", "seize_the_throne", "win_a_great_love" })
        { var k = Kin(w, mine, me, "k_" + goal, goal); k.Pursuit = new Pursuit { Goal = goal }; Assert.True(AmbitionSystem.HelpSays(w, k).Length > 20, goal); k.Pursuit.Fulfilled = true; Assert.Equal("", AmbitionSystem.HelpSays(w, k)); }
    }

    [Fact]
    public void One_who_wants_a_command_asks_for_one_and_having_it_is_content()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "officer", "command_a_fleet"); c.Skills["tactics"] = 9;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First(); var sitting = Kin(w, mine, me, "sitting", ""); fleet.AdmiralId = sitting.Id;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != fleet.Id)) f.AdmiralId = me.Id;
        OnlyAsker(w, mine, c);
        Years(tc, w, ctx, 2);   // not on the first day: they ask once they have been at it a year
        Assert.Equal(AmbitionSystem.Command, c.Pursuit!.Request); Assert.Equal(fleet.Id, c.Pursuit.RequestArg); Assert.True(w.HasFlag(AmbitionSystem.AskingFlag)); Assert.Contains("asks for the command", AmbitionSystem.RequestSays(w, c));
        int regard = w.Relationship(c.Id, me.Id).Disposition;
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, tc.Ambitions)));
        Assert.Equal(c.Id, fleet.AdmiralId); Assert.Equal("", c.Pursuit.Request); Assert.Equal(1, c.Pursuit.Helped); Assert.Equal(regard + 12, w.Relationship(c.Id, me.Id).Disposition);
        Assert.True(w.Relationship(sitting.Id, me.Id).Disposition < 30, "the admiral put out minds it");
        Years(tc, w, ctx, 3);
        Assert.True(c.Pursuit.Fulfilled); Assert.True(w.HasFlag(AmbitionSystem.FulfilledFlag)); Assert.Contains(AmbitionSystem.FulfilledChar, c.Flags);
        // and in time they want something else
        Years(tc, w, ctx, AmbitionSystem.RestYears); Assert.NotEqual("command_a_fleet", c.Ambition); Assert.False(c.Pursuit!.Fulfilled);
    }

    [Fact]
    public void A_refusal_is_remembered_and_so_is_no_answer_at_all()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "clerk", "master_the_senate"); c.CareerTrack = "law";
        Years(tc, w, ctx, 2); Assert.Equal(AmbitionSystem.Word, c.Pursuit!.Request);
        int regard = w.Relationship(c.Id, me.Id).Disposition;
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Refuse, c.Id, tc.Ambitions)));
        Assert.Equal(regard - 8, w.Relationship(c.Id, me.Id).Disposition); Assert.Equal(1, c.Pursuit.Refused); Assert.Equal("", c.Pursuit.Request);
        Assert.False(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, tc.Ambitions)));   // nothing is asked now
        Years(tc, w, ctx, AmbitionSystem.AskEvery); Assert.Equal(AmbitionSystem.Word, c.Pursuit.Request);   // they ask again in time
        regard = w.Relationship(c.Id, me.Id).Disposition; Years(tc, w, ctx, AmbitionSystem.RequestYears);
        Assert.Equal("", c.Pursuit.Request); Assert.Equal(2, c.Pursuit.Refused); Assert.Equal(regard - 5, w.Relationship(c.Id, me.Id).Disposition);
    }

    [Fact]
    public void A_word_spoken_for_them_costs_influence_and_raises_them()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "clerk", "master_the_senate"); c.CareerTrack = "law"; c.CareerRank = 1;
        Years(tc, w, ctx, 2); w.PoolsFor(me.Id).Influence = 0;
        Assert.StartsWith("it takes ", new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, tc.Ambitions).Refusal(ctx));
        w.PoolsFor(me.Id).Influence = 3; Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, tc.Ambitions)));
        Assert.Equal(2, c.CareerRank); Assert.Equal(1, w.PoolsFor(me.Id).Influence);
    }

    /* the Old Lion playthrough: "Your daughter and heir asks for the command of The Lion's Fleet.", and not a word more */
    [Fact]
    public void A_command_asked_for_says_the_fleet_who_has_it_how_the_two_measure_and_a_line_of_their_own()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "officer", "command_a_fleet"); c.Skills["tactics"] = 9;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First(); var sitting = Kin(w, mine, me, "sitting", ""); sitting.Skills["tactics"] = 4; fleet.AdmiralId = sitting.Id;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != fleet.Id)) f.AdmiralId = me.Id;
        OnlyAsker(w, mine, c);
        Years(tc, w, ctx, 2); Assert.Equal(fleet.Id, c.Pursuit!.RequestArg);
        var q = Assert.Single(Praetoria.Core.Presentation.Questions.Of(tc, Content), x => x.Key == Praetoria.Core.Presentation.Questions.Request + ":" + c.Id);
        string first = c.Name.Split(' ')[0], hers = sitting.Name.Split(' ')[0];
        Assert.Contains($"asks for the command of {Counted.Mid(fleet.Name)}.", q.Body);
        Assert.Contains($"is {Counted.Hulls(fleet.Strength)}, and {sitting.Name} commands it.", q.Body);
        Assert.Contains($"{first} has 9 in tactics to {hers}'s 4.", q.Body);
        Assert.Contains($"” {first} says", q.Body.Replace(",” " + first + " says", "” " + first + " says"));
        Assert.EndsWith($"{first} commands {Counted.Mid(fleet.Name)}, over {sitting.Name}.", q.Answers.Single(a => a.Id == "grant").Says);
    }

    /* dynast R4: "Edric Asks Something of You" in year 8, word for word as in year 4, though the step of year 4 had been won. */
    [Fact]
    public void A_word_asked_for_names_the_step_and_is_not_asked_once_the_step_is_won()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "clerk", "master_the_senate"); c.CareerTrack = "law"; c.CareerRank = 1; OnlyAsker(w, mine, c);
        Years(tc, w, ctx, 2); Assert.Equal(AmbitionSystem.Word, c.Pursuit!.Request);
        string next = Content.Careers.RankName("law", 2, w.Era)!;
        Assert.Equal($"asks you to speak for his promotion to {next}", AmbitionSystem.RequestSays(w, c));
        Assert.Equal((2, next), AmbitionSystem.WordTo(c.Pursuit.RequestArg));
        // he wins the step by himself before the answer: the request is gone, and nothing is held against the head
        int regard = w.Relationship(c.Id, me.Id).Disposition; c.CareerRank = 2; Years(tc, w, ctx, 1);
        Assert.NotEqual($"asks you to speak for his promotion to {next}", AmbitionSystem.RequestSays(w, c));
        Assert.Equal(0, c.Pursuit.Refused); Assert.True(w.Relationship(c.Id, me.Id).Disposition >= regard);
        // asked again in time, it names the step after
        Years(tc, w, ctx, AmbitionSystem.AskEvery); Assert.Equal(AmbitionSystem.Word, c.Pursuit.Request);
        Assert.EndsWith("promotion to " + Content.Careers.RankName("law", 3, w.Era), AmbitionSystem.RequestSays(w, c));
    }

    [Fact]
    public void One_who_wants_a_fortune_founds_a_venture_with_their_own_money_or_asks_for_a_stake()
    {
        var (tc, w, me, mine, ctx) = Start(); int cheapest = tc.Ambitions.CheapestVenture(); Assert.True(cheapest > 0);
        var rich = Kin(w, mine, me, "rich", "amass_a_fortune"); rich.Purse = cheapest + 10; mine.Treasury.Credits = 300; mine.Treasury.Materials = 200; mine.Treasury.Manpower = 200; mine.Treasury.Influence = 50;
        int ventures = w.Businesses.Values.Count(b => b.OwnerId == mine.Id) + w.Projects.Count(p => p.OwnerId == mine.Id);
        Years(tc, w, ctx, 1);
        Assert.True(w.Businesses.Values.Count(b => b.OwnerId == mine.Id) + w.Projects.Count(p => p.OwnerId == mine.Id) > ventures, rich.Pursuit!.Note);
        Assert.True(rich.Purse < cheapest + 10, "it was their own money"); Assert.Contains("Founded", rich.Pursuit.Note);
        // the founding is told once the venture stands, and not while it is still a work (the Fallen House playthrough)
        Assert.Equal(!w.Founders.Keys.Any(k => !w.Businesses.ContainsKey(k)), w.HasFlag(AmbitionSystem.FoundedFlag));
        Assert.True(w.Founders.Values.Contains(rich.Id) || w.Businesses.Values.Any(b => b.FounderId == rich.Id));
        var again = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.Equal(w.Founders.Count, again.Founders.Count);   // who began it survives a save

        var poor = Kin(w, mine, me, "poor", "amass_a_fortune"); poor.Purse = 0; OnlyAsker(w, mine, rich, poor);
        Years(tc, w, ctx, 2); Assert.Equal(AmbitionSystem.Stake, poor.Pursuit!.Request); int stake = int.Parse(poor.Pursuit.RequestArg); int treasury = mine.Treasury.Credits;
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, poor.Id, tc.Ambitions)));
        Assert.True(mine.Treasury.Credits < treasury, "the house paid"); Assert.True(mine.Treasury.Credits >= treasury - stake); Assert.Equal(1, poor.Pursuit.Helped);
    }

    [Fact]
    public void A_venture_begun_as_a_work_is_told_as_founded_once_it_stands_and_not_while_it_is_building()
    {
        // the Fallen House playthrough: "has the venture running" in the year the shipyard was still building
        var (tc, w, me, mine, ctx) = Start(); int cheapest = tc.Ambitions.CheapestVenture();
        var rich = Kin(w, mine, me, "rich", "amass_a_fortune"); rich.Purse = cheapest + 10; mine.Treasury.Credits = 300; mine.Treasury.Materials = 200; mine.Treasury.Manpower = 200; mine.Treasury.Influence = 50;
        Years(tc, w, ctx, 1); Assert.Contains("Founded", rich.Pursuit!.Note);
        string id = Assert.Single(w.Founders, kv => kv.Value == rich.Id).Key;
        if (w.Businesses.ContainsKey(id)) return;   // opened at once: told at once, as the test above has it
        Assert.False(w.HasFlag(AmbitionSystem.FoundedFlag)); Assert.DoesNotContain(AmbitionSystem.FounderChar, rich.Flags);
        int years = 0;
        for (; years < 8 && !w.HasFlag(AmbitionSystem.FoundedFlag); years++)
        {
            ProjectSystem.Tick(w, Content.Holdings, Content.Businesses);   // the works go on as the years do
            bool stood = w.Businesses.ContainsKey(id); Years(tc, w, ctx, 1);
            Assert.Equal(stood, w.HasFlag(AmbitionSystem.FoundedFlag));
        }
        Assert.True(w.HasFlag(AmbitionSystem.FoundedFlag)); Assert.Contains(AmbitionSystem.FounderChar, rich.Flags); Assert.Equal(rich.Id, w.Businesses[id].FounderId);
    }

    [Fact]
    public void One_who_wants_the_house_restored_puts_their_own_purse_into_it()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "dutiful", "restore_house_fortunes"); mine.Treasury.Credits = 0; int given = 0;
        for (int i = 0; i < 6 && !c.Pursuit?.Fulfilled == true || i == 0; i++) { c.Purse = 45; int before = mine.Treasury.Credits; Years(tc, w, ctx, 1); given += Math.Max(0, mine.Treasury.Credits - before); mine.Treasury.Credits = 0; if (c.Pursuit!.Fulfilled) break; }
        Assert.True(c.Pursuit!.Given >= AmbitionSystem.GivenAt, $"gave {c.Pursuit.Given}"); Assert.True(c.Pursuit.Fulfilled); Assert.True(given > 0);
    }

    [Fact]
    public void One_who_wants_the_seat_asks_to_be_named_heir_and_a_named_heir_stands_first()
    {
        var (tc, w, me, mine, ctx) = Start(); foreach (var k in w.LivingCharacters().Where(k => k.HouseId == mine.Id && k.Id != me.Id).ToList()) k.Alive = false;
        var elder = Kin(w, mine, me, "elder", "", 40); var able = Kin(w, mine, me, "able", "seize_the_throne", 28); able.Skills["tactics"] = 6; able.Skills["oratory"] = 6; able.CareerRank = 3;
        Assert.Equal(elder.Id, DynastySystem.FindHeir(w, me)!.Id);
        Years(tc, w, ctx, 2); Assert.Equal(AmbitionSystem.Heir, able.Pursuit!.Request);
        int legit = mine.Legitimacy; int elderRegard = w.Relationship(elder.Id, me.Id).Disposition;
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.Grant, able.Id, tc.Ambitions)));
        Assert.Equal(able.Id, mine.NamedHeirId); Assert.Equal(able.Id, DynastySystem.FindHeir(w, me)!.Id); Assert.Equal(Math.Max(0, legit - 2), mine.Legitimacy);
        Assert.Equal(elderRegard - 20, w.Relationship(elder.Id, me.Id).Disposition); Assert.True(w.HasFlag(AmbitionSystem.HeirNamedFlag));
        Years(tc, w, ctx, 1); Assert.True(able.Pursuit.Fulfilled);   // they stand to inherit
        // the head may name nobody again, or anyone, without being asked
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.NameHeir, "", tc.Ambitions))); Assert.Equal(elder.Id, DynastySystem.FindHeir(w, me)!.Id);
        Assert.True(Do(tc, w, ctx, new AmbitionCommand(me.Id, AmbitionCommand.NameHeir, able.Id, tc.Ambitions))); able.Alive = false; Years(tc, w, ctx, 1); Assert.Equal("", mine.NamedHeirId);
    }

    [Fact]
    public void Wanting_it_for_years_with_nothing_to_show_and_a_head_who_said_no_leaves_them_thwarted()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "clerk", "master_the_senate"); c.CareerTrack = "law"; c.CareerRank = 0;
        for (int i = 0; i < AmbitionSystem.ThwartedAfter + 2; i++) { Years(tc, w, ctx, 1); c.CareerRank = 0; c.Skills.Clear(); if (c.Pursuit!.Request.Length > 0) tc.Ambitions.Answer(w, me, c, false, tc.Executor, ctx); }
        Assert.Contains(AmbitionSystem.ThwartedChar, c.Flags); Assert.True(w.Relationship(c.Id, me.Id).Disposition < 30); Assert.True(c.Pursuit!.Refused >= 2);
    }

    [Fact]
    public void One_elected_quaestor_lately_is_not_no_nearer_it_until_four_years_pass_with_no_step_further()
    {
        // The New Man playthrough: a sister elected quaestor in year 10 was told in year 12 that she was "no nearer it"
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "clerk", "master_the_senate"); c.CareerTrack = "law"; c.CareerRank = 0;
        void Year() { Years(tc, w, ctx, 1); c.CareerRank = 0; c.Skills.Clear(); if (c.Pursuit!.Request.Length > 0) tc.Ambitions.Answer(w, me, c, false, tc.Executor, ctx); }
        for (int i = 0; i < AmbitionSystem.ThwartedAfter - 1; i++) Year();
        Assert.DoesNotContain(AmbitionSystem.ThwartedChar, c.Flags);
        c.Cursus.Add(LadderSystem.Quaestor);
        for (int i = 0; i < AmbitionSystem.StillFor - 1; i++) { Year(); Assert.DoesNotContain(AmbitionSystem.ThwartedChar, c.Flags); }
        Assert.True(c.Pursuit!.Progress is > 0 and < 30); Assert.True(w.Turn - c.Pursuit.Since >= AmbitionSystem.ThwartedAfter);
        for (int i = 0; i < 2; i++) Year();
        Assert.Contains(AmbitionSystem.ThwartedChar, c.Flags);
    }

    [Fact]
    public void A_deferential_family_pursues_nothing_and_everyone_else_has_something_to_say_for_their_year()
    {
        var (tc, w, me, mine, ctx) = Start(); w.FamilyAutonomy = 0; var c = Kin(w, mine, me, "quiet", "command_a_fleet"); Years(tc, w, ctx, 3); Assert.Null(c.Pursuit);
        var (tc2, w2, me2, mine2, ctx2) = Start(); Years(tc2, w2, ctx2, 2);
        foreach (var k in AmbitionSystem.Members(w2, mine2).Where(k => k.Ambition.Length > 0)) { Assert.NotNull(k.Pursuit); Assert.Equal(k.Ambition, k.Pursuit!.Goal); Assert.InRange(k.Pursuit.Progress, 0, 100); Assert.NotEqual("nothing in particular", AmbitionSystem.Wants(k.Ambition)); }
        _ = me2;
    }
}
