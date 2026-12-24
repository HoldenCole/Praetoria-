using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>How a plot of the player's ends, as a scene (docs/EVENTS.md, "How a plot ends").</summary>
public class SchemeEndsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Lion() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5);
    private static Character Foe(World w) => w.Characters.Values.First(c => c.Alive && c.HouseId == "oriel" && c.Age >= 25);
    private static List<EventDef> Reports => Content.Events.Where(e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag == SchemeEnds.Flag)).ToList();

    [Fact]
    public void EveryEnding_HasAReport_AndNoReportNeedsMore()
    {
        foreach (var end in SchemeEnds.Order) Assert.Contains(Reports, e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag == SchemeEnds.Prefix + end));
        Assert.All(Reports, e => Assert.All(e.Choices, c => Assert.Empty(c.Requirements)));
    }

    [Fact]
    public void AFinishedPlot_RaisesItsEnding_ByWhatCameOfIt()
    {
        foreach (var kind in new[] { SchemeSystem.Befriend, SchemeSystem.Secret, SchemeSystem.Steal, SchemeSystem.Spy, SchemeSystem.Discredit })
        {
            var seen = new HashSet<string>();
            for (int n = 0; n < 60; n++)
            {
                var w = Lion(); w.Feuds.Clear(); var t = Foe(w); w.House(t.HouseId)!.Treasury.Credits = 90; w.Turn = 3;
                w.Schemes.Clear(); w.Schemes.Add(new Scheme { Id = "s" + n, Kind = kind, OwnerId = w.ProtagonistId, TargetId = t.Id, Since = 1, Progress = 99 }); SchemeSystem.Tick(w);
                string end = Assert.Single(w.WorldFlags, f => f.StartsWith(SchemeEnds.Prefix, StringComparison.Ordinal))[SchemeEnds.Prefix.Length..]; seen.Add(end); Assert.Contains(SchemeEnds.TargetChar, t.Flags);
                if (end == SchemeSystem.Steal) Assert.Equal("900 credits", w.Facts[SchemeEnds.LootFact]);
                if (end == SchemeSystem.Secret) { Assert.Single(w.Characters.Values, c => c.Flags.Contains(SchemeEnds.DoerChar)); Assert.NotEmpty(w.Facts[SchemeEnds.DeedFact]); }
            }
            Assert.Contains(kind, seen); Assert.Contains(SchemeEnds.Lost, seen); Assert.Contains(kind == SchemeSystem.Befriend ? SchemeEnds.FoundFriend : SchemeEnds.Traced, seen); Assert.Equal(3, seen.Count);
        }
    }

    [Fact]
    public void TheWeightiest_IsTold_AndTheMarksGo()
    {
        var w = Lion(); var t = Foe(w); var other = w.Characters.Values.First(c => c.Alive && c.HouseId != t.HouseId && c.HouseId != w.Protagonist!.HouseId && c.Age >= 25);
        SchemeEnds.Raise(w, SchemeEnds.Lost, t); SchemeEnds.Raise(w, SchemeEnds.Traced, other); SchemeEnds.Raise(w, SchemeSystem.Spy, t);
        Assert.True(w.HasFlag(SchemeEnds.Prefix + SchemeEnds.Traced)); Assert.Contains(SchemeEnds.TargetChar, other.Flags); Assert.DoesNotContain(SchemeEnds.TargetChar, t.Flags); Assert.False(Marks.Shown(SchemeEnds.TargetChar));
        SchemeEnds.Lower(w); Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(SchemeEnds.Flag, StringComparison.Ordinal)); Assert.DoesNotContain(SchemeEnds.TargetChar, other.Flags);
    }

    [Fact]
    public void ThePlotThatEnded_OpensTheNextYear_AndIsNotToldTwice()
    {
        var t = new TurnController(Lion(), Content); t.BeginTurn(); var w = t.World; SchemeEnds.Raise(w, SchemeSystem.Befriend, Foe(w)); w.Turn++;
        var told = t.BeginTurn(); Assert.Single(told, b => Reports.Contains(b.Fired.Def)); Assert.False(w.HasFlag(SchemeEnds.Flag));
    }
}
