using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Where the head's duels come from and what they leave (docs/MILITARY.md, "Blade to blade").</summary>
public class DuelCallsTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent; return Path.Combine(d!.FullName, "content");
    }
    private static CommandContext Ctx(World w) => new(w, new SplitMix64Rng(1));
    private static DuelFight Fight(World w, string key, bool win, bool kill = false)
    {
        for (int seed = 1; ; seed++) { var d = DuelCalls.Build(w, key)!; d.Seed = (ulong)seed * 7919; while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Own(d)); if (d.Mercy) DuelSystem.Decide(d, kill); if ((d.Winner == 0) == win && (!kill || d.End == "killed") && (kill || d.End != "killed")) return d; Assert.True(seed < 4000); }
    }
    private static (World W, Character Me, Character Foe) Set()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_risen_officer"), 7); var me = w.Protagonist!; me.Age = Math.Clamp(me.Age, 25, 40); me.Health = 90;
        var foe = w.LivingCharacters().Where(c => c.HouseId.Length > 0 && c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && !Nation.IsHouse(c.HouseId) && c.Age is >= 20 and <= 50 && !RegardDeeds.CloseKin(w, c, me)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        foe.Health = 90; foe.NatureTraits.Add("Proud"); RegardBook.Set(w, foe.Id, me.Id, -60, RegardBook.Slight); return (w, me, foe);
    }

    [Fact]
    public void SomebodyWhoHatesTheHeadCallsThemOut_AndEachAnswerDoesWhatItSays()
    {
        foreach (string how in new[] { AnswerCallCommand.Meet, AnswerCallCommand.Amends, AnswerCallCommand.No })
        {
            var (w, me, foe) = Set(); for (int y = 0; y < 30 && DuelCalls.Caller(w) == null; y++) { w.Turn++; DuelCalls.Tick(w); }
            Assert.NotNull(DuelCalls.Caller(w)); w.WorldFlags.RemoveWhere(f => f.StartsWith(DuelCalls.Calling)); w.WorldFlags.Add(DuelCalls.Calling + foe.Id); int leg = w.House(me.HouseId)!.Legitimacy, was = Opinion.Of(w, foe.Id, me.Id);
            var cmd = new AnswerCallCommand(me.Id, how); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w)); Assert.Null(DuelCalls.Caller(w));
            if (how == AnswerCallCommand.Meet) { Assert.Equal("calling:" + foe.Id, DuelCalls.Owed(w)); Assert.NotEmpty(DuelCalls.Brief(w, "calling:" + foe.Id)); }
            else { Assert.Null(DuelCalls.Owed(w)); Assert.True(w.House(me.HouseId)!.Legitimacy < leg); if (how == AnswerCallCommand.Amends) Assert.True(Opinion.Of(w, foe.Id, me.Id) > was); }
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AMeetingFought_LeavesItsMark(bool win, bool kill)
    {
        var (w, me, foe) = Set(); if (kill) foe.NatureTraits.Add("Cruel"); string key = "calling:" + foe.Id; w.WorldFlags.Add(DuelCalls.Agreed + key); int leg = w.House(me.HouseId)!.Legitimacy, said = w.History.Count;
        var cmd = new FoughtDuelCommand(me.Id, key, Fight(w, key, win, kill)); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w));
        Assert.Null(DuelCalls.Owed(w)); Assert.Equal(!kill, foe.Alive); Assert.True(me.Alive); Assert.Equal(win ? leg + DuelCalls.WonStanding : leg - DuelCalls.LostStanding, w.House(me.HouseId)!.Legitimacy); Assert.True(w.History.Count > said); Assert.Equal(win ? 1 : 0, w.Counter(DuelCalls.WonKey));
    }

    [Fact]
    public void AMeetingAgreedToAndNeverFought_IsSettledAtTheYearsEnd()
    {
        var (w, me, foe) = Set(); w.WorldFlags.Add(DuelCalls.Agreed + "slight:" + foe.Id); Assert.Equal("slight:" + foe.Id, DuelCalls.Owed(w)); DuelCalls.Tick(w); Assert.Null(DuelCalls.Owed(w)); Assert.True(me.Alive && foe.Alive);   // first blood kills nobody
    }

    [Fact]
    public void BoutsMakeABetterHand_AndHurtNobody()
    {
        var (w, me, _) = Set(); var kin = w.LivingCharacters().First(c => c.HouseId == me.HouseId && c.Id != me.Id && c.Age is >= 18 and <= 60); kin.Health = 90; int was = FeudSystem.Prowess(me);
        for (int i = 0; i < 8; i++)
        {
            w.Turn++; string key = "bout:" + kin.Id; var d = DuelCalls.Build(w, key)!; while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Own(d)); Assert.True(d.Over); Assert.Equal(100, d.Me.Blood); Assert.NotEmpty(DuelProse.Ending(d));
            var cmd = new FoughtDuelCommand(me.Id, key, d); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w)); Assert.NotNull(cmd.Refusal(Ctx(w)));
        }
        Assert.Equal(was + DuelCalls.BoutSteps, FeudSystem.Prowess(me)); Assert.Equal(90, me.Health); Assert.Equal(90, kin.Health);
    }

    [Fact]
    public void ASlightCanBeAnsweredOnTheField_AndACowardLosesByIt()
    {
        foreach (bool comes in new[] { true, false })
        {
            var (w, me, foe) = Set(); if (!comes) { foe.NatureTraits.Clear(); foe.CareerTrack = "politics"; } SlightSystem.Dealt(w, foe, me, $"{foe.Name} was rude about {me.Name}."); int theirs = w.House(foe.HouseId)!.Legitimacy;
            var cmd = new AnswerSlightCommand(me.Id, foe.Id, me.Id, SlightSystem.Field); Assert.Null(cmd.Refusal(Ctx(w))); cmd.Execute(Ctx(w)); Assert.Equal(comes, DuelCalls.Owed(w) != null); Assert.Equal(comes ? theirs : theirs - SlightSystem.FieldRefused, w.House(foe.HouseId)!.Legitimacy);
        }
    }

    [Fact]
    public void WhatIsSaidInADuel_IsFilledInAndDoesNotRepeatItself()
    {
        var (w, _, foe) = Set(); var said = new HashSet<string>(); string last = "";
        foreach (string kind in new[] { "calling", "bout" }) for (int i = 0; i < 40; i++)
        {
            var d = DuelCalls.Build(w, kind + ":" + foe.Id)!; d.Seed = (ulong)(i + 1) * 104729; said.Clear(); last = "";
            while (d.Winner < 0) { string t = DuelProse.Tell(d, said); Assert.DoesNotContain("{", t); Assert.NotEqual(last, t); last = t; string b = DuelProse.Beat(d, DuelSystem.Play(d, DuelSystem.Own(d)), said); Assert.DoesNotContain("{", b); Assert.NotEmpty(b); }
            string end = DuelProse.Ending(d); Assert.NotEmpty(end); Assert.DoesNotContain("{", end); if (d.Mercy) { DuelSystem.Decide(d, i % 2 == 0); Assert.DoesNotContain("{", DuelProse.Ending(d)); }
        }
    }
}
