using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The generated cards answered in the head's own voice, and written into the chronicle for what they were (the owner's playtest
/// of 2026-12-17: "Grant it / Not yet / Say no" under a family ask, and "Kessa Vane told Dorn no." in the chronicle; "the same problem the
/// court cases had").</summary>
public class VoicedCardsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static Character Kin(World w, House h, Character head, string id, string ambition)
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 30, Sex = "male", Ambition = ambition, CareerTrack = "military", CareerRank = 1, FatherId = head.Sex == "female" ? "" : head.Id, MotherId = head.Sex == "female" ? head.Id : "" };
        w.Characters[id] = c; h.Members.Add(id); w.Relationship(id, head.Id).Disposition = 30; return c;
    }
    private static void OnlyAsker(World w, House mine, Character asker)
    {
        foreach (var o in w.Characters.Values.Where(o => o.HouseId == mine.Id && o.Id != asker.Id)) w.WorldCounters[AmbitionSystem.HushKey(o.Id)] = int.MaxValue;
    }
    private static void Years(TurnController tc, World w, CommandContext ctx, int n) { for (int i = 0; i < n; i++) { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); } }
    private static int Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>One of the house who has asked for the command of a fleet, with the fleet in another's hands.</summary>
    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, Character c, Fleet fleet) Asking()
    {
        var (tc, w, me, mine, ctx) = Start(); var c = Kin(w, mine, me, "officer", "command_a_fleet"); c.Skills["tactics"] = 9;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).First(); var sitting = Kin(w, mine, me, "sitting", ""); fleet.AdmiralId = sitting.Id;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != fleet.Id)) f.AdmiralId = me.Id;
        OnlyAsker(w, mine, c); Years(tc, w, ctx, 2);
        Assert.Equal(AmbitionSystem.Command, c.Pursuit!.Request);
        return (tc, w, me, mine, ctx, c, fleet);
    }

    [Fact]
    public void A_family_ask_is_answered_in_the_heads_voice_and_each_no_says_what_it_leaves()
    {
        var (tc, w, me, mine, ctx, c, fleet) = Asking();
        var q = Questions.Of(tc, Content).Single(x => x.Key == Questions.Request + ":" + c.Id);
        Assert.Equal(new[] { "grant", "later", "refuse", "refuse_ten", "refuse_never" }, q.Answers.Select(a => a.Id));
        foreach (var a in q.Answers)
        {
            Assert.StartsWith("“", a.Label); Assert.InRange(Words(a.Label), 4, RequestVoice.LabelWords);   // a line said to the one who asks, then the act
            Assert.DoesNotContain("—", a.Label); Assert.DoesNotContain("–", a.Label);
        }
        Assert.EndsWith("Grant it.", q.Answers[0].Label); Assert.EndsWith("Say no.", q.Answers[2].Label); Assert.EndsWith("Never ask again.", q.Answers[4].Label);
        // the no says what stays as it is, not only "will remember it"
        Assert.Contains("stays as it is", q.Answers[2].Says); Assert.Contains(Counted.Mid(fleet.Name), q.Answers[2].Says, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_no_is_written_for_what_was_refused_and_a_not_yet_for_what_waits()
    {
        var (tc, w, me, mine, ctx, c, fleet) = Asking();
        int at = w.History.Count;
        Assert.True(tc.Executor.TryExecute(new AmbitionCommand(me.Id, AmbitionCommand.Later, c.Id, tc.Ambitions), ctx));
        string later = Assert.Single(w.History.Skip(at)).Text;
        Assert.StartsWith($"{me.Name} told {c.Name} not yet, on the command of ", later); Assert.Contains("would want a yes or a no", later);
        at = w.History.Count;
        Assert.True(tc.Executor.TryExecute(new AmbitionCommand(me.Id, AmbitionCommand.Refuse, c.Id, tc.Ambitions), ctx));
        string no = Assert.Single(w.History.Skip(at)).Text;
        Assert.NotEqual($"{me.Name} told {c.Name} no.", no);   // the flat line of the playtest
        Assert.Contains("the command of " + Counted.Mid(fleet.Name), no);
        Assert.True(Words(no) >= 12, no);
    }

    [Fact]
    public void A_slight_let_go_is_written_in_the_chronicle()
    {
        var (_, w, me, _, _) = Start();
        var by = w.Characters.Values.First(x => x.Alive && x.HouseId != me.HouseId && x.Age >= 18);
        for (int turn = 1; turn <= 6; turn++)
        {
            string said = SlightSystem.LetSays(me, by, null, turn);
            Assert.StartsWith(me.Name + " ", said); Assert.Contains(by.Name + "'s slight", said);
        }
        // one of the house slighted, and nobody spoke for them: they noticed
        var kin = w.Characters.Values.First(x => x.Alive && x.HouseId == me.HouseId && x.Id != me.Id);
        Assert.EndsWith($"noticed that nobody had spoken for {Pronoun.Him(kin)}.", SlightSystem.LetSays(me, by, kin, 3));
    }

    [Fact]
    public void A_battle_joined_is_told_as_the_signal_that_brings_it_and_left_to_the_admiral_in_the_heads_voice()
    {
        var (tc, w, me, mine, ctx) = Start();
        foreach (var q in Questions.Of(tc, Content).Where(x => x.Kind == Questions.Battle))
        {
            Assert.DoesNotContain("Fight it yourself", q.Body);   // the card no longer tells the player what to do
            Assert.StartsWith("“Fight it as you see fit", q.Answers.Single().Label);
        }
    }
}
