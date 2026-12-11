using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The smaller things of docs/QOL_PLAYTEST.md, item 25: the rank a voice asks named, the Commission's own house first, and the
/// news of a new head that says who died, where you stand with the successor, and a step of the aim undone.</summary>
public class HouseWordsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(string scenario)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); return (w, tc);
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_imperial_court")]
    public void A_voice_names_the_rank_it_asks(string scenario)
    {
        var (w, _) = Start(scenario);
        string title = SenateSystem.VoiceTitle(w, Content.Titles), needs = SenateSystem.VoiceNeeds(w, Content.Titles, Content.Careers);
        Assert.Equal(Content.Titles.NameOf(Title.OfRank(SenateSystem.ProposerTitleRank), w.Era), title);
        Assert.Contains("the rank of " + title + " or higher", needs);
        string bench = SenateSystem.VoiceBench(w, Content.Careers);
        Assert.Equal(Content.Careers.RankName("law", SenateSystem.ProposerLawRank, w.Era), bench);   // the rank the door really asks, by name
        Assert.Contains(bench + " or higher", needs);
        Assert.Contains(bench + " or higher", SenateSystem.ThroneHears(w));   // the refusal's words stay with the content's
        Assert.DoesNotContain("of rank", needs.Replace("of the rank", ""));
    }

    [Fact]
    public void The_Commission_lists_your_own_house_first()
    {
        var (w, tc) = Start("the_old_lion"); var mine = w.Protagonist!.HouseId;
        var model = CourtProjection.Build(tc, Content);
        var commission = model.Senate!.Proposals.Single(p => p.KindId == "commission");
        Assert.Contains(commission.Targets, t => t.Id == mine);
        Assert.Equal(mine, commission.Targets[0].Id);
        var rest = commission.Targets.Skip(1).Select(t => t.Name).ToList();
        Assert.Equal(rest.OrderBy(n => n, StringComparer.Ordinal), rest);   // the rest by name, as before
    }

    [Fact]
    public void A_new_head_of_the_throne_says_who_died_where_you_stand_and_the_step_undone()
    {
        var (w, _) = Start("the_imperial_court"); var p = w.Protagonist!;
        var throne = ThroneSystem.Emperor(w)!; var old = HeadSystem.HeadOf(w, throne)!;
        HeadSystem.Tick(w);   // the head is recorded
        w.Relationship(old.Id, p.Id).Disposition = 40;
        old.Alive = false;
        var next = HeadSystem.HeadOf(w, throne)!; Assert.NotEqual(old.Id, next.Id);
        w.Relationship(next.Id, p.Id).Disposition = -10;
        int before = w.News.Count;
        HeadSystem.Tick(w);
        var said = w.News.Skip(before).Single(n => n.SubjectId == next.Id && n.Target == "person:" + next.Id).Text;
        Assert.Contains($"{old.Name} is dead, and {next.Name} now leads {throne.Name}", said);
        Assert.Contains($"You stand at {Counted.Figure(w.GetRelationship(next.Id, p.Id)!.Disposition)} with the new head, where the old stood at 40 toward you.", said);   // the names said once (round 3)
        Assert.Contains("“Win the Emperor's favour”, is undone", said);
        Assert.DoesNotContain("—", said);
    }
}
