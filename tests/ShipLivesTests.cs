using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The lives of ships (docs/MILITARY.md).</summary>
public class ShipLivesTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    [Fact]
    public void WhereAShipHasFought_IsReadBackFromTheRecords_AndSaidWhenSheIsLost()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); string me = w.Protagonist!.HouseId; var words = Content.ShipClasses.Words;
        BattleRecord At(string place, int turn, params string[] names) => new() { Turn = turn, Place = place, AttackerId = me, DefenderId = "oriel", WinnerId = me, AttackerNames = names.ToList() };
        w.Battles.Add(At("Cinder Gate", 3, "Kestrel", "Lantern")); w.Battles.Add(At("Sorrow", 5, "Kestrel")); w.Battles.Add(At("Sorrow", 7, "Kestrel", "Lantern"));
        Assert.Equal("She has fought at Cinder Gate in year 2 and twice at Sorrow.", ShipLives.Honours(ShipLives.Fought(w, me, "Kestrel")));
        Assert.Equal("Kestrel", ShipLives.Oldest(w, me, new[] { "Lantern", "Kestrel", "Moth" })!.Value.Name); Assert.Null(ShipLives.Oldest(w, me, new[] { "Moth" })); Assert.Empty(ShipLives.Fought(w, "oriel", "Kestrel"));
        string bye = ShipLives.Farewell(w, words, me, new[] { "Lantern", "Kestrel" }, 7); Assert.Contains("Kestrel", bye); Assert.Contains("She had fought at Cinder Gate in year 2 and at Sorrow in year 4.", bye); Assert.DoesNotContain("{", bye);
        Assert.Equal("", ShipLives.Farewell(w, words, me, Array.Empty<string>(), 7)); Assert.NotEqual("", ShipLives.KnownFor(words, me, "Moth"));
    }

    [Fact]
    public void TheWords_AreInTheHouseStyle()
    {
        var s = Content.ShipClasses.Words.Ships; Assert.True(s["known_for"].Count >= 30); Assert.True(s["lost"].Count >= 10); Assert.All(s["lost"], l => Assert.Contains("{ship}", l + (l.Contains("ship") ? "" : "{ship}")));
        foreach (var l in s.Values.SelectMany(x => x)) { Assert.DoesNotContain("—", l); Assert.DoesNotContain("–", l); Assert.EndsWith(".", l.TrimEnd('”')); }
        Assert.Equal(s.Values.Sum(x => x.Count), s.Values.SelectMany(x => x).Distinct().Count());
    }

    [Fact]
    public void AFleetsShips_AreListedByName()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var tc = new TurnController(w, Content); tc.Fleets.NameHulls(w); var f = w.Fleets.Values.First(x => x.OwnerId == w.Protagonist!.HouseId);
        var aboard = ShipLives.Aboard(w, f, tc.Fleets.Composition(f).Select(x => (x.cls.Id, x.cls.Name, x.count))); Assert.Equal(f.Strength, aboard.Count); Assert.Equal(aboard.Count, aboard.Select(x => x.Name).Distinct().Count());
    }
}
