using Praetoria.Core.Commands;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Evenings (docs/MARRIAGE.md, "Evenings"): time together opens a scene, the person answers what you say, and brings it up again.</summary>
public class EveningTests
{
    private static readonly string Root = Praetoria.Core.Data.ContentLocator.FindContentDir();
    private static readonly Praetoria.Core.Data.ContentDatabase Content = Praetoria.Core.Data.ContentLoader.LoadFromDirectory(Root);
    private static World Begin(string id) => Praetoria.Core.Data.WorldBuilder.FromScenario(Praetoria.Core.Data.ScenarioLoader.LoadFromContent(Root, id), 1);

    [Fact]
    public void Every_scene_is_whole_and_leaves_no_placeholder()
    {
        var w = Begin("the_circling_heir"); var her = w.Protagonist!; var him = w.Char("edric_thalen")!;
        Assert.Equal(36, Evenings.Scenes.Select(s => s.Id).Distinct().Count());
        for (int when = 0; when < 2; when++) for (int temper = 0; temper < 3; temper++) Assert.Equal(when == 0 ? 4 : 8, Evenings.Scenes.Count(s => s.When == when && s.Temper == temper));
        foreach (var s in Evenings.Scenes) foreach (var c in new[] { her, him })
        {
            Assert.DoesNotContain("{", Evenings.Title(s, c) + Evenings.Body(w, s, c));
            Assert.Contains(s.Replies, r => r.Worth == 2); Assert.Contains(s.Replies, r => r.Worth <= 0);
            foreach (var r in s.Replies) { Assert.DoesNotContain("{", Evenings.Says(r, c)); Assert.InRange(Evenings.Says(r, c).Split(' ').Length, 1, 16); }
        }
    }

    [Fact]
    public void Time_together_opens_a_scene_and_it_is_remembered()
    {
        var w = Begin("the_circling_heir"); var t = new TurnController(w, Content); t.BeginTurn(); var me = w.Protagonist!; var him = w.Char("edric_thalen")!;
        Assert.DoesNotContain(t.Questions, q => q.Question!.Kind == Questions.Evening);
        var ctx = new CommandContext(w, new Praetoria.Core.Rng.SplitMix64Rng(1));
        Assert.True(t.Executor.TryExecute(new CourtCommand(me.Id, me.Id, him.Id), ctx)); var suit = w.Courtships.Single(c => c.TargetId == him.Id);
        Assert.True(t.Executor.TryExecute(new WooCommand(me.Id, suit.Id, CourtshipSystem.ActTime), ctx));
        var q = t.Questions.Single(x => x.Question!.Kind == Questions.Evening); Assert.Equal(3, q.Question!.Answers.Count); int before = suit.Favour;
        string key = q.Question.Key; Assert.Contains(Alerts.For(w, Content, CourtProjection.Build(t, Content), t.Progression), a => a.Go == Alerts.Report + key);
        Assert.True(t.Answer(q, "reply_0")); Assert.NotEqual(before, suit.Favour); Assert.True(q.Resolved);
        Assert.Null(Evenings.Waiting(w)); Assert.Contains(w.WorldFlags, f => f.StartsWith("evening:" + him.Id));
        string first = q.Question.Title; t.EndTurn(); t.BeginTurn();
        if (w.Courtships.FirstOrDefault(c => c.TargetId == him.Id) is not { } still) return;
        Assert.True(t.Executor.TryExecute(new WooCommand(me.Id, still.Id, CourtshipSystem.ActTime), ctx));
        var next = t.Questions.Single(x => x.Question!.Kind == Questions.Evening); Assert.NotEqual(first, next.Question!.Title);
        Assert.Contains("\n", next.Question.Body);   // what was said last time comes up first
    }

    [Fact]
    public void Tending_a_marriage_opens_one_too()
    {
        var w = Begin("the_old_lion"); var t = new TurnController(w, Content); t.BeginTurn();
        Assert.True(t.Executor.TryExecute(new MarriageCommand(w.ProtagonistId, w.ProtagonistId, MarriageCommand.Tend), new CommandContext(w, new Praetoria.Core.Rng.SplitMix64Rng(1))));
        var q = t.Questions.Single(x => x.Question!.Kind == Questions.Evening); Assert.Contains("Helene", q.Question!.Body); Assert.True(t.Answer(q, "reply_1"));
    }

    [Fact]
    public void Every_evening_with_your_own_is_whole()
    {
        var w = Begin("the_old_lion"); var me = w.Protagonist!; var one = w.LivingCharacters().First(c => c.Sex == "female" && c.Id != me.Id); var other = w.LivingCharacters().First(c => c.Sex == "male" && c.Id != me.Id);
        Assert.Equal(30, Evenings.OwnScenes.Select(s => s.Id).Distinct().Count()); Assert.Empty(Evenings.OwnScenes.Select(s => s.Id).Intersect(Evenings.Scenes.Select(s => s.Id)));
        foreach (int kind in new[] { Evenings.Sibling, Evenings.Child, Evenings.Parent, Evenings.Friend, Evenings.Rival }) Assert.True(Evenings.OwnScenes.Count(s => s.When == kind) >= 5);
        var bad = new List<string>();
        foreach (var s in Evenings.OwnScenes)
        {
            if (!SceneArt.Scenes.Contains(s.Art)) bad.Add($"{s.Id}: no painting {s.Art}");
            int words = s.Body.Split(' ').Length, title = s.Title.Split(' ').Length; if (words is < 60 or > 120) bad.Add($"{s.Id}: {words} words"); if (title is < 2 or > 6) bad.Add($"{s.Id}: title of {title}");
            if (!s.Replies.Any(r => r.Worth == 2) || !s.Replies.Any(r => r.Worth <= 0)) bad.Add($"{s.Id}: worths");
            foreach (var c in new[] { one, other }) foreach (var line in new[] { Evenings.Title(s, c), Evenings.Body(w, s, c) }.Concat(s.Replies.SelectMany(r => new[] { Evenings.Says(r, c), Evenings.Told(r.Back, c, me), Evenings.Told(r.Later, c, me) }))) if (line.Contains('{')) bad.Add($"{s.Id}: {line}");
            foreach (var r in s.Replies) if (r.Says.Split(' ').Length > 16) bad.Add($"{s.Id}: long reply {r.Says}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void An_evening_may_be_asked_of_your_own_once_a_year()
    {
        var w = Begin("the_old_lion"); var t = new TurnController(w, Content); t.BeginTurn(); var me = w.Protagonist!; var ctx = new CommandContext(w, new Praetoria.Core.Rng.SplitMix64Rng(1));
        var own = w.LivingCharacters().Where(c => Evenings.KindOf(w, me, c) is Evenings.Sibling or Evenings.Child).OrderBy(c => c.Id, StringComparer.Ordinal).ToList(); Assert.NotEmpty(own);
        var act = PersonActs.Of(w, Content, ctx, t.Dealings, own[0].Id).Single(a => a.Id == "evening"); Assert.Null(act.Refusal);
        Assert.True(t.Executor.TryExecute(act.Command!, ctx));
        var q = t.Questions.Single(x => x.Question!.Kind == Questions.Evening); Assert.DoesNotContain("{", q.Question!.Facts); int before = Opinion.Of(w, own[0].Id, me.Id);
        Assert.True(t.Answer(q, "reply_0")); Assert.NotEqual(before, Opinion.Of(w, own[0].Id, me.Id)); Assert.Null(Evenings.Waiting(w));
        Assert.NotNull(PersonActs.Of(w, Content, ctx, t.Dealings, own[^1].Id).Single(a => a.Id == "evening").Refusal);   // one a year
    }

    [Fact]
    public void One_of_your_own_comes_to_you_unasked()
    {
        var w = Begin("the_old_lion"); var t = new TurnController(w, Content); int came = 0;
        for (int y = 0; y < 7; y++)
        {
            foreach (var item in t.BeginTurn()) if (t.Offer(item).FirstOrDefault(o => o.Available) is { } pick) t.Resolve(item, pick.Choice.Id);
            foreach (var q in t.Questions.Where(x => !x.Resolved && x.Question!.Kind == Questions.Evening).ToList()) { if (q.Question!.Go.StartsWith("person:", StringComparison.Ordinal)) came++; t.Answer(q, "reply_0"); }
            t.EndTurn();
        }
        Assert.InRange(came, 1, 3);
    }
}
