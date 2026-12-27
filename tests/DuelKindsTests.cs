using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The five kinds of duel, and what each decides (docs/MILITARY.md, "Kinds of duel").</summary>
public class DuelKindsTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent; return Path.Combine(d!.FullName, "content");
    }
    private static CommandContext Ctx(World w) => new(w, new SplitMix64Rng(1));
    /// <summary>A duel under the key, played to the end the test wants.</summary>
    private static DuelFight Fight(World w, string key, bool win, string end = "")
    {
        for (int seed = 1; seed < 6000; seed++)
        {
            var d = DuelCalls.Build(w, key)!; d.Seed = (ulong)seed * 7919; while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Own(d)); if (d.Mercy) DuelSystem.Decide(d, end == "killed");
            if ((d.Winner == 0) == win && (end.Length == 0 ? d.End != "killed" : d.End == end)) return d;
        }
        throw new InvalidOperationException($"no such end for {key}");
    }
    private static (World W, Character Me, Character Foe) Set()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_risen_officer"), 7); var me = w.Protagonist!; me.Age = 30; me.Health = 90; w.Turn = 6;
        // the head of a house with ships, fit to take the field, and no friend of the player's
        var foe = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && PolitySystem.InReach(w, h.Id) && FleetSystem.StrengthOf(w, h.Id) > 0 && !w.AtWar(h.Id, me.HouseId)).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => Economy.HeadOf(w, h)).OfType<Character>().First();
        foe.Age = 35; foe.Health = 90; foe.NatureTraits.Add("Proud"); RegardBook.Set(w, foe.Id, me.Id, -60, RegardBook.Slight); w.House(me.HouseId)!.Treasury.Credits = 500; Assert.True(DuelCalls.CanMarch(w, w.House(foe.HouseId))); return (w, me, foe);
    }
    private static OfficeBusiness Suit(World w, Character me, Character foe)
    {
        var b = new OfficeBusiness { Id = "case:kind", RungId = LadderSystem.Praetor, Kind = LadderSystem.Case, Turn = w.Turn, HolderId = foe.Id, HouseA = foe.HouseId, HouseB = me.HouseId, RightId = foe.HouseId, Matter = "debt", Weight = LadderSystem.Plain, Stake = 20, Held = true, PlaintiffId = foe.HouseId };
        w.OfficeWork.Add(b); return b;
    }

    [Fact]
    public void EachKindHasItsPlaceAndItsTerms()
    {
        var (w, me, foe) = Set(); var b = Suit(w, me, foe); w.WorldFlags.Add(DuelCalls.Agreed + "suit:" + b.Id);
        foreach (var (key, kind, scene, terms) in new[] { ("bout:" + foe.Id, DuelKind.Training, "drill", "touch"), ("slight:" + foe.Id, DuelKind.Honour, "yard", "blood"), ("suit:" + b.Id, DuelKind.Dispute, "circle", "line"), ("war:" + foe.Id, DuelKind.War, "stake", "yield") })
        {
            var d = DuelCalls.Build(w, key)!; Assert.Equal((kind, scene, terms), (d.Kind, d.Scene, d.Terms)); Assert.NotEmpty(DuelCalls.Brief(w, key)); Assert.NotEmpty(DuelProse.Terms(d));
            if (kind is DuelKind.Dispute or DuelKind.War) { Assert.NotEmpty(DuelCalls.Spare(w, key)); Assert.NotEmpty(DuelCalls.Kill(w, key)); }
        }
    }

    [Fact]
    public void AFriendIsEasierToRead_AndSaysWhatWentWrong()
    {
        var (w, _, foe) = Set(); int easy = 0, hard = 0; for (int i = 0; i < 200; i++) { w.Turn++; easy += DuelCalls.Build(w, "bout:" + foe.Id)!.Doubt.Length == 0 ? 1 : 0; hard += DuelCalls.Build(w, "slight:" + foe.Id)!.Doubt.Length == 0 ? 1 : 0; }
        Assert.True(easy > hard + 30, $"{easy} against {hard}"); var d = Fight(w, "bout:" + foe.Id, false); Assert.NotEmpty(DuelProse.Lesson(d)); Assert.DoesNotContain("{", DuelProse.Lesson(d)); Assert.Empty(DuelProse.Lesson(DuelCalls.Build(w, "slight:" + foe.Id)!));
    }

    [Fact]
    public void WhoeverIsDrivenOverTheLineHasLost()
    {
        var (w, me, foe) = Set(); var b = Suit(w, me, foe); string key = "suit:" + b.Id; foreach (bool win in new[] { true, false })
        { var d = Fight(w, key, win, "out"); var lost = d.Sides[win ? 1 : 0]; Assert.Equal(0, lost.Ground); Assert.DoesNotContain("{", DuelProse.Ending(d)); Assert.NotEmpty(DuelProse.Ending(d)); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADisputeInTheCircle_SettlesTheSuitWhateverTheLawSays(bool win)
    {
        var (w, me, foe) = Set(); foe.NatureTraits.Add("Rash"); var b = Suit(w, me, foe); var cmd = new SuitCommand(me.Id, SuitCommand.Blade, b.Id); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w)); string key = "suit:" + b.Id; Assert.Equal(key, DuelCalls.Owed(w));
        int mine = w.House(me.HouseId)!.Treasury.Credits; DuelCalls.Settle(w, key, Fight(w, key, win)); Assert.Null(DuelCalls.Owed(w)); var j = w.Judgments.Last(); Assert.True(LadderSystem.ByBlade(j)); Assert.False(LadderSystem.OnTerms(j));
        Assert.Equal(win ? me.HouseId : foe.HouseId, j.WinnerId); Assert.True(win ? w.House(me.HouseId)!.Treasury.Credits > mine : w.House(me.HouseId)!.Treasury.Credits < mine); Assert.NotEmpty(b.Choice); Assert.DoesNotContain("praetor", LadderSystem.RulingSays(w, j, me.HouseId));
    }

    [Fact]
    public void ToSpareTheOtherHeadKeepsThePeace_AndToKillThemStartsTheWar()
    {
        foreach (bool kill in new[] { false, true })
        {
            var (w, me, foe) = Set(); foe.NatureTraits.Add("Rash"); var cmd = new GloveCommand(me.Id, foe.Id); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w)); string key = "war:" + foe.Id; Assert.Equal(key, DuelCalls.Owed(w));
            DuelCalls.Settle(w, key, Fight(w, key, true, kill ? "killed" : "")); Assert.Equal(kill, w.AtWar(foe.HouseId, me.HouseId)); Assert.Equal(!kill, foe.Alive); Assert.Equal(!kill, DuelCalls.OathUntil(w, foe.HouseId) > w.Turn);
            Assert.NotNull(cmd.Refusal(Ctx(w)));   // not two years running
        }
    }

    [Fact]
    public void AWarCanBeEndedBetweenTwoPeople_AndTheLoserPays()
    {
        foreach (bool win in new[] { true, false })
        {
            var (w, me, foe) = Set(); foe.NatureTraits.Add("Rash"); new FleetSystem(FleetRules.Default).DeclareWar(w, foe.HouseId, me.HouseId, foe.Id); Assert.True(w.AtWar(foe.HouseId, me.HouseId)); var cmd = new GloveCommand(me.Id, foe.Id); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w));
            string key = "war:" + foe.Id; int mine = w.House(me.HouseId)!.Treasury.Credits; DuelCalls.Settle(w, key, Fight(w, key, win)); Assert.False(w.AtWar(foe.HouseId, me.HouseId)); if (!win) Assert.True(w.House(me.HouseId)!.Treasury.Credits < mine);
        }
    }

    [Fact]
    public void ACallCanCarryAWar_AndEachAnswerDoesWhatItSays()
    {
        foreach (string how in new[] { AnswerCallCommand.Meet, AnswerCallCommand.Amends, AnswerCallCommand.No })
        {
            var (w, me, foe) = Set(); w.WorldFlags.Add(DuelCalls.Calling + foe.Id); w.WorldFlags.Add(DuelCalls.CallIsWarFlag); Assert.True(DuelCalls.CallIsWar(w)); int mine = w.House(me.HouseId)!.Treasury.Credits;
            new AnswerCallCommand(me.Id, how).Execute(Ctx(w)); Assert.False(w.HasFlag(DuelCalls.CallIsWarFlag)); Assert.Equal(how == AnswerCallCommand.No, w.AtWar(foe.HouseId, me.HouseId));
            if (how == AnswerCallCommand.Meet) Assert.Equal("war:" + foe.Id, DuelCalls.Owed(w)); if (how == AnswerCallCommand.Amends) Assert.True(w.House(me.HouseId)!.Treasury.Credits < mine);
        }
    }

    [Fact]
    public void ToKillTheHeadOfAHouseOverHonourBringsTheirHouseDownOnYou()
    {
        var (w, me, foe) = Set(); foe.NatureTraits.Add("Cruel"); string key = "calling:" + foe.Id; w.WorldFlags.Add(DuelCalls.Agreed + key); Assert.Contains("go to war", DuelCalls.Kill(w, key)); DuelCalls.Settle(w, key, Fight(w, key, true, "killed")); Assert.False(foe.Alive); Assert.True(w.AtWar(foe.HouseId, me.HouseId));
    }

    [Fact]
    public void TwoOthersMeetNowAndThen_AndADeathStartsAWar()
    {
        bool met = false, war = false; for (int s = 0; s < 40 && !war; s++)
        {
            var (w, me, _) = Set(); var heads = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id)).Select(h => Economy.HeadOf(w, h)).OfType<Character>().ToList();
            foreach (var a in heads) { a.Age = 35; a.Health = 90; a.NatureTraits.Add("Proud"); a.NatureTraits.Add("Rash"); foreach (var b in heads) if (a != b) RegardBook.Set(w, a.Id, b.Id, -80, RegardBook.Slight); }
            w.Turn = 6 + s; int wars = w.Wars.Count; DuelCalls.Tick(w); met |= w.Counter(DuelCalls.OthersKey) > 0; war = w.Wars.Count > wars && w.News.Any(n => n.Text.Contains("in a duel", StringComparison.Ordinal));
        }
        Assert.True(met); Assert.True(war);
    }

    [Fact]
    public void TheYearAsksForThem_WhetherOrNotAFeudEnds()
    {
        var (w, me, foe) = Set(); w.WorldFlags.Add(DuelCalls.Calling + foe.Id); FeudSystem.Tick(w); Assert.Contains(w.History, h => h.Text.Contains("had no answer at all", StringComparison.Ordinal));
    }
}
