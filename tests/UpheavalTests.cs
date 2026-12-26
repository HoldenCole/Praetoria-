using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The great turns of a saga (Upheaval; docs/EVENTS.md, "Great turns").</summary>
public class UpheavalTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Begin(string start, ulong seed = 5) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), seed);

    private static (List<(string Id, int Year)> Seen, World W) Play(string start, ulong seed, int pick, int years, string? only = null, string? truth = null)
    {
        var w = Begin(start, seed); var t = new TurnController(w, Content); var seen = new List<(string, int)>();
        if (only != null) foreach (var x in Upheaval.All.Where(x => x.Id != only)) { w.WorldFlags.Add(Upheaval.Prefix + x.Id); w.WorldFlags.Add(Upheaval.OverPrefix + x.Id); }
        for (int y = 0; y < years && !w.IsDynastyDead; y++)
        {
            var queue = new Queue<BriefingItem>(t.BeginTurn()); var done = new HashSet<string>();
            while (queue.Count > 0)
            {
                var i = queue.Dequeue(); if (!done.Add(i.Fired.Def.Id)) continue;
                if (truth != null && i.Fired.Def.Id == Upheaval.All.First(x => x.Id == only).First) { w.WorldFlags.ExceptWith(Upheaval.All.First(x => x.Id == only).Truths); w.WorldFlags.Add(truth); }
                var open = t.Offer(i).Where(x => x.Available).ToList(); if (open.Count == 0) continue;
                bool mine = Upheaval.NameOf(i.Fired.Def) != null; if (mine) { seen.Add((i.Fired.Def.Id, w.Turn)); string body = Words(w, i); Assert.DoesNotContain("{", body); Assert.DoesNotContain("  ", body); var names = i.Fired.Binding.All.Select(b => b.Value).Distinct().Where(id => id.StartsWith("upheaval_", StringComparison.Ordinal) || w.Char(id)!.HouseId.Length > 0).Select(id => w.Char(id)!).ToList(); if (names.Any(c => c.Id.StartsWith("upheaval_", StringComparison.Ordinal)) && i.Fired.Def.Id == Upheaval.All.First(x => x.Name == Upheaval.NameOf(i.Fired.Def)).First) Assert.Equal(names.Count, names.Select(c => TextRenderer.First(c.Name)).Distinct().Count()); Told.Add(i.Fired.Def.Id + "\n" + body); }
                t.Resolve(i, open[mine ? Math.Min(pick, open.Count - 1) : 0].Choice.Id);
                foreach (var more in t.Briefing.Where(b => !done.Contains(b.Fired.Def.Id) && !queue.Contains(b))) queue.Enqueue(more);
            }
            t.EndTurn();
        }
        return (seen, w);
    }

    public static readonly System.Collections.Concurrent.ConcurrentBag<string> Told = new();
    private static string Words(World w, BriefingItem i)
    {
        var text = Content.Text(i.Fired.Def.Id)!; string body = i.Fired.Version > 0 ? text.Versions[i.Fired.Version - 1].Body : text.Body;
        return TextRenderer.Substitute(body, new EvalContext(w, i.Fired.Binding, WorldBuilder.RngFor(w), Content) { EventId = i.Fired.Def.Id });
    }

    [Fact]
    public void Every_scene_belongs_to_a_turn_and_reads_only_what_is_there()
    {
        var scenes = Content.Events.Where(e => Upheaval.NameOf(e) != null).ToList(); Assert.True(scenes.Count >= 38);
        foreach (var t in Upheaval.All) Assert.Equal(t.Name, Upheaval.NameOf(Content.Event(t.First)!));
        foreach (var e in scenes)
        {
            Assert.True(e.Moment && !e.Repeatable, e.Id); Assert.InRange(e.Choices.Count, 2, 4);
            foreach (var c in e.Choices) Assert.True(c.Effects.OfType<LogEffect>().Any(), e.Id + "." + c.Id + " leaves nothing in the chronicle");
            Assert.All(e.Choices, c => Assert.Contains(Content.Text(e.Id)!.Replies.Keys, k => k == c.Id));
        }
    }

    [Theory]
    [InlineData("the_old_lion", 0)] [InlineData("the_new_man", 1)] [InlineData("the_risen_officer", 2)] [InlineData("the_circling_heir", 0)]
    [InlineData("the_fallen_house", 1)] [InlineData("the_imperial_court", 2)] [InlineData("custom_republic", 0)] [InlineData("custom_imperium", 1)] [InlineData("the_academy", 2)]
    public void A_saga_has_great_turns_one_at_a_time_and_each_comes_to_an_end(string start, int pick)
    {
        var (seen, w) = Play(start, 11, pick, 24); string all = start + ": " + string.Join(", ", seen);
        var told = Upheaval.All.Where(t => seen.Any(s => s.Id == t.First)).ToList(); Assert.True(told.Count >= 2, all); Assert.True(seen.Count >= 7, all);
        // no scene of one between the scenes of another
        string Of(string id) => Upheaval.NameOf(Content.Event(id)!)!; var order = seen.Select(s => Of(s.Id)).ToList();
        Assert.Equal(order.Distinct().Count(), order.Where((n, i) => i == 0 || order[i - 1] != n).Count());
        Assert.True(seen.Select(s => s.Id).Distinct().Count() == seen.Count, all);
    }

    // every turn under each of its truths, with each run of answers, comes to a last scene that ends it
    public static IEnumerable<object[]> Truths() => Upheaval.All.SelectMany(t => t.Truths.Where(x => !x.StartsWith("nobody") && !x.StartsWith("letters")).Select(x => new object[] { t.Id, x }));
    [Theory] [MemberData(nameof(Truths))]
    public void Each_truth_can_be_told_to_its_end(string id, string truth)
    {
        int ended = 0; string all = "";
        for (int pick = 0; pick < 3; pick++)
        {
            var (seen, w) = Play("the_old_lion", (ulong)(3 + pick), pick, 14, id, truth); all += string.Join(", ", seen) + " | ";
            if (seen.Count == 0) continue;
            if (w.HasFlag(Upheaval.OverPrefix + id) && Content.Event(seen[^1].Id)!.Choices.Any(c => c.Effects.OfType<UpheavalEffect>().Any(u => u.Act == "end"))) ended++;
        }
        Assert.True(ended >= 2, all);
    }

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void Nobody_is_told_to_the_end(int pick)
    {
        int ended = 0; string all = ""; var ends = new HashSet<string> { "what_the_air_costs", "nobody_on_the_steps", "a_wall_with_nothing_on_it" };
        for (ulong seed = 1; seed <= 4; seed++) { var (seen, w) = Play("the_old_lion", seed, pick, 14, "nobody"); all += string.Join(", ", seen) + " | "; if (seen.Any(s => ends.Contains(s.Id))) ended++; }
        Assert.True(ended >= 2, all);
    }

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void The_letters_are_told_to_their_end(int pick)
    {
        int ended = 0; string all = "";
        for (ulong seed = 1; seed <= 4; seed++) { var (seen, w) = Play("the_old_lion", seed, pick, 14, "letters"); all += string.Join(", ", seen) + " | "; if (seen.Any(s => s.Id == "the_readers_bill")) ended++; }
        Assert.True(ended >= 2, all);
    }

    [Fact]
    public void A_sun_that_fails_empties_a_world_and_the_ships_fill_another()
    {
        var w = Begin("the_old_lion"); var me = w.Protagonist!; var h = w.Holdings.Values.Where(x => x.OwnerId != me.HouseId && x.IsPlanet && x.Population > 10).OrderBy(x => x.Id, StringComparer.Ordinal).First();
        w.Facts["up_world"] = h.Name; w.WorldCounters["sun_moved"] = 8; var home = Upheaval.HomeFor(w, me.HouseId)!; int had = home.Population;
        Upheaval.Act(w, Content.Fleets, "exodus", 100, null, null, ""); Assert.Equal(had + 8, home.Population);
        int fleets = w.Fleets.Count; Upheaval.Act(w, Content.Fleets, "muster", 5, null, null, ""); Assert.Equal(fleets + 1, w.Fleets.Count); Assert.Equal(5, w.Fleets["seventh_fleet"].Strength); Assert.Equal(me.HouseId, w.Fleets["seventh_fleet"].OwnerId);
        Upheaval.Act(w, Content.Fleets, "muster", 5, null, null, ""); Assert.Equal(fleets + 1, w.Fleets.Count);
    }

    [Fact]
    public void Every_chip_of_a_great_turn_says_something()
    {
        var w = Begin("the_old_lion"); var heads = w.Houses.Values.Where(h => h.Id != w.Protagonist!.HouseId).Select(h => Economy.HeadOf(w, h)).OfType<Character>().Take(2).Select(c => c.Id).ToList(); w.WorldCounters["sun_moved"] = 8;
        var ctx = new EvalContext(w, new Binding(w.ProtagonistId).With("a", heads[0]).With("b", heads[1]), WorldBuilder.RngFor(w), Content);
        foreach (var act in Upheaval.Acts.Where(a => a is not ("end" or "then" or "restore" or "mend")))
        {
            var items = ChoiceStakes.Items(new Choice { Id = "x", Effects = new IEffect[] { new UpheavalEffect(act, 5, "a", "b", "") } }, ctx, w.Protagonist!); var it = Assert.Single(items);
            Assert.False(string.IsNullOrEmpty(it.Figure), act); if (int.TryParse(it.Figure.TrimStart('+'), out _)) Assert.False(string.IsNullOrEmpty(FigureWords.Of(it)), act);
        }
    }

    [Fact]
    public void The_same_saga_is_told_the_same_and_two_sagas_are_not()
    {
        var a = Play("the_new_man", 21, 0, 14).Seen; Assert.Equal(a, Play("the_new_man", 21, 0, 14).Seen);
        var firsts = Enumerable.Range(1, 8).Select(s => Play("the_new_man", (ulong)s * 7, 0, 7).Seen.FirstOrDefault().Id).ToHashSet(); Assert.True(firsts.Count >= 2, string.Join(",", firsts));
    }
}
