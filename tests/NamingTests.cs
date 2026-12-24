using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A child of the head's is named by the head (docs/LIFE.md, "A name for them").</summary>
public class NamingTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());

    /// <summary>A saga played until the head has a child, with the question of its name on the table.</summary>
    private static (World w, TurnController tc, BriefingItem asked, Character child) Born(ulong seed = 3)
    {
        for (; seed < 40; seed++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_borrowed_name"), seed); var tc = new TurnController(w, Content); tc.BeginTurn();
            CourtshipSystem.Wed(w, w.Protagonist!, w.Char("marrow_isaura")!, CourtshipSystem.Love);
            for (int y = 0; y < 6; y++)
            {
                foreach (var i in tc.Briefing.ToList()) if (!i.Resolved && tc.Offer(i).FirstOrDefault(o => o.Available) is { } open) tc.Resolve(i, open.Choice.Id);
                tc.EndTurn(); tc.BeginTurn();
                if (tc.Questions.FirstOrDefault(i => i.Question?.Kind == Questions.Naming) is { } q) return (w, tc, q, NamingSystem.Waiting(w)!);
            }
        }
        throw new InvalidOperationException("no child in forty sagas");
    }

    [Fact]
    public void The_card_has_a_scene_a_reason_for_each_name_and_plain_words()
    {
        var (w, _, item, child) = Born(); var q = item.Question!;
        Assert.InRange(q.Answers.Count, 2, 3); Assert.InRange(q.Body.Split(' ').Length, 55, 150); Assert.DoesNotContain("{", q.Body);
        Assert.Equal(q.Answers.Count, q.Answers.Select(a => a.Label).Distinct().Count());
        foreach (var a in q.Answers) { Assert.InRange(a.Label.Split(' ').Length, 4, RequestVoice.LabelWords); Assert.Null(a.Refusal); }
        Assert.Contains(NamingSystem.Given(child), q.Body);
    }

    [Fact]
    public void A_name_of_the_players_own_is_the_childs_everywhere_the_birth_was_written()
    {
        var (w, tc, item, child) = Born(); string was = child.Name;
        Assert.False(tc.Answer(item, Questions.OwnName + "12")); Assert.True(tc.Answer(item, Questions.OwnName + "marisol"));
        Assert.StartsWith("Marisol ", child.Name); Assert.Null(NamingSystem.Waiting(w));
        Assert.DoesNotContain(w.History, e => e.Text.Contains(was, StringComparison.Ordinal)); Assert.Contains(w.History, e => e.Text.Contains(child.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(w.News, n => n.Text.Contains(was, StringComparison.Ordinal));
        Assert.DoesNotContain(tc.Questions, i => !i.Resolved && i.Question?.Kind == Questions.Naming);
    }

    [Fact]
    public void The_other_parents_name_pleases_them_and_a_child_left_unnamed_keeps_the_nurses()
    {
        var (w, tc, item, child) = Born(); var other = NamingSystem.Other(w, child)!; int before = Opinion.Of(w, other.Id, w.ProtagonistId);
        Assert.True(tc.Answer(item, "theirs")); Assert.True(Opinion.Of(w, other.Id, w.ProtagonistId) > before || before >= 100);
        var (w2, tc2, _, child2) = Born(); string name = child2.Name; tc2.EndTurn(); tc2.BeginTurn();
        Assert.Equal(name, child2.Name); Assert.True(NamingSystem.Waiting(w2)?.Id != child2.Id);
    }
}
