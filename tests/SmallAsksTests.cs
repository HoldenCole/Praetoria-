using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>One small thing a year (docs/GOALS.md).</summary>
public class SmallAsksTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static TurnController Game(string start) { var tc = new TurnController(WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 5), Content); tc.BeginTurn(); return tc; }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_new_man")]
    [InlineData("the_fallen_house")]
    public void EachYear_SomebodyAsks_AndNothingComesTwiceRunning(string start)
    {
        var tc = Game(start); var kinds = new List<string>();
        for (int i = 0; i < 8; i++)
        {
            tc.EndTurn(); tc.BeginTurn(); if (SmallAsks.For(tc.World, Content) is not { By: { } by } a) continue;
            kinds.Add(tc.World.Ask!.Kind); Assert.True(by.Alive); foreach (var s in new[] { a.Says, a.Do, a.Stands }) { Assert.DoesNotContain("{", s); Assert.NotEqual("", s); } Assert.NotEqual("", a.Target);
        }
        Assert.True(kinds.Count >= 4, $"{kinds.Count} asked in eight years"); Assert.True(kinds.Zip(kinds.Skip(1)).All(p => p.First != p.Second), string.Join(", ", kinds));
    }

    [Fact]
    public void Done_ItIsThankedFor_AndCounts()
    {
        var tc = Game("the_old_lion"); tc.EndTurn(); tc.BeginTurn(); var w = tc.World; var head = w.Protagonist!; var by = TableSystem.Household(w, head).First();
        w.Ask = new SmallAsk { Kind = SmallAsks.Company, ById = by.Id, Turn = w.Turn, Base = Opinion.Of(w, by.Id, head.Id), Want = Opinion.Of(w, by.Id, head.Id) + SmallAsks.Rise }; Assert.False(SmallAsks.For(w, Content)!.Done);
        w.Relationship(by.Id, head.Id).Disposition += SmallAsks.Rise + 2; Assert.True(SmallAsks.For(w, Content)!.Done); int thought = Opinion.Of(w, by.Id, head.Id);
        SmallAsks.Tick(tc, Content); Assert.Equal(1, w.Ask!.Done); Assert.Equal(by.Id, w.Ask.DoneById); Assert.NotEqual("", w.Ask.DoneSays); Assert.True(Opinion.Of(w, by.Id, head.Id) > thought);
        Assert.Equal(w.Ask.DoneSays, SmallAsks.For(w, Content)!.Thanks);
    }
}
