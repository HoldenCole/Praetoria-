using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The written stories (docs/CAMPAIGNS.md): each is told from its first chapter to its last in the years it names, with the words
/// that follow from what was answered, to each of its endings; and no open start is given any of it.</summary>
public class CampaignTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());

    /// <summary>Plays a story with one answer (its place, 0 to 2) to every chapter and the first open answer to everything else.</summary>
    private static (World w, List<(string id, int year, string body)> told) Play(string start, int answer, ulong seed, int years)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), start), seed);
        var t = new TurnController(w, Content); t.SyncRng(); var told = new List<(string, int, string)>();
        for (int y = 0; y < years; y++)
        {
            t.BeginTurn();
            foreach (var item in t.Briefing.ToList())
            {
                if (Content.Campaigns.ChapterOf(item.Fired.Def.Id) != null)
                {
                    told.Add((item.Fired.Def.Id, w.Turn, TextRenderer.Substitute(Content.Text(item.Fired.Def.Id)!.BodyOf(item.Fired.Version), new EvalContext(w, item.Fired.Binding, t.Engine.Rng, Content))));
                    t.Resolve(item, item.Fired.Def.Choices[answer].Id);
                }
                else if (!item.Resolved) { var open = t.Offer(item).FirstOrDefault(o => o.Available); if (open != null) t.Resolve(item, open.Choice.Id); }
            }
            t.EndTurn();
        }
        return (w, told);
    }

    [Theory]
    [InlineData("the_borrowed_name", 0, "end_true_name")] [InlineData("the_borrowed_name", 1, "end_kept_name")] [InlineData("the_borrowed_name", 2, "end_rising")]
    [InlineData("the_long_command", 0, "end_chair")] [InlineData("the_long_command", 1, "end_home")] [InlineData("the_long_command", 2, "end_charter")]
    [InlineData("the_loving_cup", 0, "end_told")] [InlineData("the_loving_cup", 1, "end_cup")] [InlineData("the_loving_cup", 2, "end_debt")]
    [InlineData("nine_days_at_the_gallows", 0, "end_keys")] [InlineData("nine_days_at_the_gallows", 1, "end_door")] [InlineData("nine_days_at_the_gallows", 2, "end_nine")]
    public void A_story_is_told_to_each_of_its_endings(string start, int answer, string ending)
    {
        var story = Content.Campaigns.OfStart(start)!; int full = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (w, told) = Play(start, answer, seed, story.Chapters[^1].Year + 2);
            Assert.All(told, c => Assert.DoesNotContain("{", c.body));
            if (told.Count == story.Chapters.Count) { full++; Assert.True(w.HasFlag(ending)); Assert.Equal(story.Chapters.Select(c => c.Event), told.Select(c => c.id)); }
            else Assert.True(w.Successions.Count > 0 || told.Count >= story.Chapters.Count - 2, $"seed {seed}: only {string.Join(", ", told.Select(c => c.id + "@" + c.year))}");
        }
        Assert.True(full >= 2, $"told whole in {full} of 3");
    }

    [Fact]
    public void The_long_command_opens_at_war()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), "the_long_command"), 1);
        Assert.True(w.AtWar("orrel", "thalen")); Assert.True(w.AtWar("severin", "thalen"));
    }

    [Fact]
    public void An_open_start_is_told_no_story()
    {
        var (w, told) = Play("the_old_lion", 0, 1, 4);
        Assert.Empty(told); Assert.False(w.HasFlag("campaign_telling"));
        foreach (var c in Content.Campaigns.All) Assert.True(ScenarioLoader.LoadFromContent(Root(), c.Start).Campaign);
    }

    [Theory] [InlineData("", true)] [InlineData("a", true)] [InlineData("!a", false)] [InlineData("b|a", true)] [InlineData("a+b", false)] [InlineData("a+!b", true)]
    public void What_a_chapter_asks_is_read(string when, bool holds)
    {
        var w = new World(); w.WorldFlags.Add("a"); Assert.Equal(holds, CampaignSystem.Holds(w, when));
    }
}
