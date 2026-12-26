using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The long stories of the household (FamilyThread; docs/EVENTS.md, "Family threads").</summary>
public class FamilyThreadTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Begin(string start, ulong seed = 5) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), seed);

    [Fact]
    public void Every_scene_of_a_thread_is_written_and_every_written_scene_has_its_thread()
    {
        var listed = FamilyThread.All.SelectMany(t => t.Scenes).Concat(FamilyThread.OtherEnd.Values).ToList(); Assert.Equal(listed.Count, listed.Distinct().Count());
        foreach (var (id, _, all) in FamilyThread.All) foreach (var scenes in FamilyThread.OtherEnd.TryGetValue(id, out var other) ? new[] { all, all.SkipLast(1).Append(other).ToArray() } : new[] { all })
            for (int k = 0; k < scenes.Length; k++)
            {
                var def = Content.Event(scenes[k]); Assert.NotNull(def); Assert.True(def!.Moment && !def.Repeatable, scenes[k]);
                Assert.Contains(def.Conditions.OfType<WorldFlagCondition>(), c => c.Value && c.Flag == FamilyThread.Prefix + id);
                if (k > 0) Assert.Contains(def.Conditions.OfType<EventFiredCondition>(), c => c.EventId == scenes[k - 1]);
                // the later scenes remember each answer that was given to the one before
                if (k > 0) Assert.Equal(3, Content.Text(scenes[k])!.Versions.Count(v => v.If.Length > 0));
            }
        Assert.Equal(listed.OrderBy(x => x, StringComparer.Ordinal), Content.Events.Where(e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag.StartsWith(FamilyThread.Prefix, StringComparison.Ordinal))).Select(e => e.Id).OrderBy(x => x, StringComparer.Ordinal));
    }

    // Played for years with each answer: scenes come in their order, one a year at most, never in a year of the start's own plot, always about the same person.
    [Theory]
    [InlineData("the_old_lion", 0)] [InlineData("the_new_man", 1)] [InlineData("the_risen_officer", 2)] [InlineData("the_circling_heir", 0)]
    [InlineData("the_fallen_house", 1)] [InlineData("the_imperial_court", 2)] [InlineData("custom_republic", 0)] [InlineData("custom_imperium", 1)] [InlineData("the_academy", 2)] [InlineData("the_institute", 0)]
    public void A_house_is_told_its_own_long_stories(string start, int pick)
    {
        var w = Begin(start); var t = new TurnController(w, Content); var seen = new List<(string Id, int Year, string Who)>(); var plots = new List<int>();
        for (int y = 0; y < 22 && !w.IsDynastyDead; y++)
        {
            foreach (var i in t.BeginTurn())
            {
                var open = t.Offer(i).Where(x => x.Available).ToList(); if (open.Count == 0) continue;
                bool mine = FamilyThread.NameOf(i.Fired.Def) != null; if (StartPlot.NameOf(i.Fired.Def) != null) plots.Add(w.Turn);
                if (mine) seen.Add((i.Fired.Def.Id, w.Turn, i.Fired.Binding.All.OrderBy(kv => kv.Key == "self").First().Value));
                t.Resolve(i, open[mine ? Math.Min(pick, open.Count - 1) : 0].Choice.Id);
            }
            t.EndTurn();
        }
        string all = start + ": " + string.Join(", ", seen);
        Assert.True(seen.Count >= 4, all); Assert.Equal(seen.Count, seen.Select(s => s.Year).Distinct().Count()); Assert.DoesNotContain(seen, s => plots.Contains(s.Year));
        foreach (var (_, _, scenes) in FamilyThread.All)
        {
            var told = seen.Where(s => scenes.Contains(s.Id)).ToList(); if (told.Count == 0) continue;
            Assert.Equal(scenes.Take(told.Count), told.Select(s => s.Id)); Assert.True(told.Select(s => s.Who).Distinct().Count() <= 1, all);
        }
        Assert.Contains(FamilyThread.All, x => seen.Any(s => s.Id == x.Scenes[1]));   // at least one goes on past its first scene
    }

    [Fact]
    public void A_later_scene_remembers_the_answer_and_a_written_story_has_none()
    {
        var w = Begin("the_loving_cup"); var t = new TurnController(w, Content);
        for (int y = 0; y < 8; y++) { foreach (var i in t.BeginTurn()) { Assert.Null(FamilyThread.NameOf(i.Fired.Def)); if (t.Offer(i).FirstOrDefault(x => x.Available) is { } c) t.Resolve(i, c.Choice.Id); } t.EndTurn(); }
        var beds = Content.Text("eleven_beds")!; Assert.Contains(beds.Versions, v => v.If == "coin_back" && v.Body.Contains("in the hinges"));
    }
}
