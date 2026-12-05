using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Wish 12 of the persona playtest (P10): each kind of alert set to one of three levels in Options. Stop is a box at the start
/// of the year that must be closed, Alert the alerts row as before, Quiet the chronicle only. Every kind is an Alert until the player
/// says otherwise, so the game behaves as it did (<see cref="AlertLevels"/>).</summary>
public class WishAlertsGTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    private static (TurnController tc, List<Alert> alerts) Year(string scenario, int years)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 5);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        for (int y = 0; y < years; y++) tc.EndTurn();
        return (tc, Alerts.For(tc.World, Content, CourtProjection.Build(tc, Content), tc.Progression));
    }

    [Fact]
    public void EveryKind_IsAnAlertByDefault_AndTheRowIsAsItWas()
    {
        foreach (var kind in Alerts.Kinds) Assert.Equal(AlertLevels.Alert, AlertLevels.Of(kind, None, None));
        Assert.Equal(AlertLevels.Alert, AlertLevels.Default);
        var (_, alerts) = Year("the_old_lion", 2);
        Assert.NotEmpty(alerts);
        var (stops, row, quiet) = AlertLevels.Split(alerts, None, None);
        Assert.Empty(stops);
        Assert.Empty(quiet);
        Assert.Equal(alerts, row);   // the same alerts, in the same order: today's behaviour
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_circling_heir")]
    public void AStopKind_StopsTheYearAndStaysInTheRow_AndAQuietKindGoesOnlyToTheChronicle(string scenario)
    {
        var (_, alerts) = Year(scenario, 2);
        var kinds = alerts.Select(a => a.Kind).Distinct().ToList();
        Assert.True(kinds.Count >= 2, $"{scenario}: two kinds of alert are wanted for this test, found {string.Join(", ", kinds)}");
        string loud = kinds[0], hushed = kinds[1];
        var stop = new HashSet<string> { loud }; var quiet = new HashSet<string> { hushed };
        var (stops, row, q) = AlertLevels.Split(alerts, stop, quiet);

        Assert.Equal(alerts.Where(a => a.Kind == loud).OrderBy(a => Alerts.Rank(a.Severity)), stops);
        Assert.All(stops, a => Assert.Contains(a, row));                       // a stop is in the row as well
        Assert.DoesNotContain(row, a => a.Kind == hushed);                       // quiet: not in the row
        Assert.Equal(alerts.Where(a => a.Kind == hushed), q);                    // and listed for the chronicle, every one
        Assert.Equal(alerts.Count, row.Count + q.Count);                         // nothing is lost between the three
    }

    [Fact]
    public void SettingALevel_MovesTheKindBetweenTheTwoLists_AndAKindIsNeverInBoth()
    {
        var (s, q) = AlertLevels.With(Alerts.War, AlertLevels.Stop, Array.Empty<string>(), new[] { Alerts.News });
        Assert.Equal(new[] { Alerts.War }, s); Assert.Equal(new[] { Alerts.News }, q);
        Assert.Equal(AlertLevels.Stop, AlertLevels.Of(Alerts.War, s, q));

        (s, q) = AlertLevels.With(Alerts.War, AlertLevels.Quiet, s, q);
        Assert.Empty(s); Assert.Equal(new[] { Alerts.News, Alerts.War }, q);
        Assert.Equal(AlertLevels.Quiet, AlertLevels.Of(Alerts.War, s, q));

        (s, q) = AlertLevels.With(Alerts.War, AlertLevels.Alert, s, q);
        Assert.Empty(s); Assert.Equal(new[] { Alerts.News }, q);
        Assert.Equal(AlertLevels.Alert, AlertLevels.Of(Alerts.War, s, q));

        // a kind written into both by hand is read as quiet: never louder than the player asked
        Assert.Equal(AlertLevels.Quiet, AlertLevels.Of(Alerts.Money, new HashSet<string> { Alerts.Money }, new HashSet<string> { Alerts.Money }));
    }

    [Fact]
    public void TheLevels_AreNamedAndSaidPlainly()
    {
        Assert.Equal(new[] { "Stop", "Alert", "Quiet" }, AlertLevels.All.Select(AlertLevels.Name));
        foreach (var l in AlertLevels.All)
        {
            Assert.DoesNotContain("—", AlertLevels.Says(l));
            Assert.DoesNotContain("(s)", AlertLevels.Says(l));
        }
        Assert.Contains("start of the year", AlertLevels.Says(AlertLevels.Stop));
        Assert.Contains("chronicle", AlertLevels.Says(AlertLevels.Quiet));
    }
}
