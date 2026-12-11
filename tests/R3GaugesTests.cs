using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 3 of the persona loop, the gauges: the figures on the Houses screen agree with the engine. A house's standing in arms
/// counts what it commands (the Paradox player: "'Arms 0, of no account' for the Emperor's house, which has 6 hulls"), says what it is
/// made of, and says why the hulls held by office are not in it.</summary>
public class R3GaugesTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    // ---------------- the Houses screen: what a house's standing in arms counts ----------------

    [Fact]
    public void UnderAThrone_TheEmperorsHouse_CountsTheThronesFleetsInArms_AndThePartsAddUp()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_imperial_court"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var throne = ThroneSystem.Emperor(w)!; int crown = w.Fleets.Values.Where(f => f.OwnerId == throne.Id && f.Office && !f.LaidUp).Sum(f => f.Strength);
        Assert.True(crown > 0);
        var (score, parts) = tc.Orders.Measure(w, throne, OrderSystem.Arms);
        Assert.Contains(parts, p => p.what == $"{Counted.Hulls(crown)} of the throne's" && p.points == Math.Min(OrderSystem.HullsMost, crown * 4));
        Assert.Equal(score, Math.Min(100, parts.Sum(p => p.points)));
        Assert.True(throne.Order(OrderSystem.Arms) > 0);   // the count the Houses screen shows, made as the year began: not "Arms 0, of no account"
        Assert.Equal(throne.Order(OrderSystem.Arms), score);
        Assert.Contains($"Standing {score} of 100", OrderSystem.StandingSays(throne.Order(OrderSystem.Arms), score, parts));
        // in the Republic the Reach's fleets held by office are not a house's own, nor any throne's
        var r = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7UL);
        var rc = new TurnController(r, Content); rc.BeginTurn();
        foreach (var h in TheHouses.Of(r)) Assert.DoesNotContain(rc.Orders.Measure(r, h, OrderSystem.Arms).parts, p => p.what.Contains("throne"));
        Assert.Equal("", OrderSystem.ArmsCountSays(w, throne));   // the throne's are counted: the hull count and the standing agree
    }

    [Fact]
    public void WhereTheHullCountAndTheStandingInArmsDiffer_TheHousePageSaysWhy()
    {
        var r = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7UL);
        var rc = new TurnController(r, Content); rc.BeginTurn();
        foreach (var h in TheHouses.Of(r))
        {
            var fleets = r.Fleets.Values.Where(f => f.OwnerId == h.Id).ToList();
            int office = fleets.Where(f => f.Office && !f.LaidUp).Sum(f => f.Strength), laid = fleets.Where(f => !f.Office && f.LaidUp).Sum(f => f.Strength);
            int own = fleets.Where(f => !f.Office).Sum(f => f.Strength);
            // the standing counts its own hulls, laid up or not; the Houses screen counts every hull in commission, office's among them
            Assert.Contains(rc.Orders.Measure(r, h, OrderSystem.Arms).parts.Select(p => p.what).Append(Counted.Hulls(0) + " of its own"), x => own == 0 || x == $"{Counted.Hulls(own)} of its own");
            Assert.Equal(FleetSystem.StrengthOf(r, h.Id), own - laid + office);
            string why = OrderSystem.ArmsCountSays(r, h);
            if (office == 0 && laid == 0) Assert.Equal("", why);
            if (office > 0) Assert.Contains($"The {Counted.Hulls(office)} it holds by office", why);
            if (laid > 0) Assert.Contains($"Its {Counted.Hulls(laid)} laid up", why);
        }
        Assert.Contains(TheHouses.Of(r), h => OrderSystem.ArmsCountSays(r, h).Length > 0);   // the Reach Squadron, held by office
    }

    /// <summary>The House screen names the fear the other houses have of yours as the Senate's chip does, marks it at the mark (25, not
    /// 60), and gives its parts (round 3: "How dangerous others think us" turned ember at 60 and said nothing of what it was made of).</summary>
    [Fact]
    public void The_house_screen_says_fear_of_you_at_its_mark_with_its_parts()
    {
        string src = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "HouseScreen.razor"));
        Assert.Contains("Fear of you<span class=\"ui-mute\">, mark @SphereSystem.CoalitionThreshold", src);
        Assert.Contains("SphereSystem.ThreatBookSays(w)", src);
        Assert.DoesNotContain("s.Threat >= 60", src);
        Assert.DoesNotContain("How dangerous others think us", src);
    }

    [Fact]
    public void The_chronicle_shows_the_lines_written_before_the_first_year()
    {
        // the header counts every line; the five notes on the nations beyond the Reach are written as the first year opens, dated year 0,
        // and the years' view now reads them under "Before the first year" rather than leaving them out of its sums
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        new TurnController(w, Content).BeginTurn();
        Assert.Contains(w.History, h => h.Turn == 0 && h.Text.StartsWith("Beyond ", StringComparison.Ordinal));
        string src = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", "ChronicleScreen.razor"));
        Assert.Contains("h.Turn >= (vol.from <= 1 ? 0 : vol.from)", src);
        Assert.Contains("\"Before the first year\"", src);
    }
}
