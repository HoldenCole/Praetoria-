using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Acts on a person in one menu (docs/QOL_PLAYTEST.md, item 17): the visit, the gift, the loan, the physicians, a post and a
/// match, then the harsh acts, each the command the window it came from uses.</summary>
public class PersonActsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, Character me, House mine) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!; return (w, tc, me, w.House(me.HouseId)!);
    }
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());

    [Fact]
    public void One_of_the_house_has_every_kind_act_and_the_harsh_ones_of_the_tree()
    {
        var (w, tc, me, mine) = Start();
        var kin = new Character { Id = "acts_kin", Name = "Livia Castellan", Sex = "female", HouseId = mine.Id, Age = 24, FatherId = me.Id };
        w.Characters[kin.Id] = kin; mine.Members.Add(kin.Id); w.Relationship(kin.Id, me.Id).Disposition = 20; kin.Health = 100; me.Purse = 500;
        var acts = PersonActs.Of(w, Content, Ctx(w), tc.Dealings, kin.Id); var ids = acts.Select(a => a.Id).ToList();
        foreach (var id in new[] { "visit", "gift", "loan", "physician", "match", "slight", "strike", "cast_out" }) Assert.Contains(id, ids);
        Assert.Contains(acts, a => a.Id.StartsWith("post:", StringComparison.Ordinal) && a.Command is DelegateCommand);
        Assert.IsType<WealthCommand>(acts.Single(a => a.Id == "gift").Command);
        Assert.IsType<LifeCommand>(acts.Single(a => a.Id == "physician").Command);
        Assert.Equal("there is nothing for them to treat", acts.Single(a => a.Id == "physician").Refusal);   // a healthy one: the physicians' own refusal
        Assert.Equal("dynasty:marriages", acts.Single(a => a.Id == "match").Go);
        Assert.All(acts.Where(a => a.Group == "harsh"), a => Assert.Equal("plain", a.Ask));
        Assert.DoesNotContain(ids, id => id == "accident");   // no knife for one's own
        Assert.All(acts, a => Assert.DoesNotContain("—", a.Tip + a.Label));
    }

    [Fact]
    public void The_head_of_another_house_has_the_dealings_a_match_by_treaty_and_the_knife()
    {
        var (w, tc, me, mine) = Start();
        var theirs = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && Economy.HeadOf(w, h) is { } hh && !ProposeMarriageCommand.IsMarried(w, hh.Id) && hh.Sex != "")
            .OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        var head = theirs != null ? Economy.HeadOf(w, theirs)! : Economy.HeadOf(w, w.Houses.Values.First(h => h.Id != mine.Id && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && Economy.HeadOf(w, h) != null))!;
        var suitor = new Character { Id = "acts_suitor", Name = "Tiber Castellan", Sex = head.Sex == "female" ? "male" : "female", HouseId = mine.Id, Age = 26, FatherId = me.Id };
        w.Characters[suitor.Id] = suitor; mine.Members.Add(suitor.Id);
        var acts = PersonActs.Of(w, Content, Ctx(w), tc.Dealings, head.Id); var ids = acts.Select(a => a.Id).ToList();
        Assert.IsType<DealingsCommand>(acts.Single(a => a.Id == "gift").Command);
        Assert.IsType<DealingsCommand>(acts.Single(a => a.Id == "loan").Command);
        Assert.IsType<AssassinateCommand>(acts.Single(a => a.Id == "accident").Command); Assert.Equal("accident", acts.Single(a => a.Id == "accident").Ask);
        if (theirs != null) Assert.Contains(acts, a => a.Id.StartsWith("match:", StringComparison.Ordinal) && a.Command is ProposeMarriageCommand && a.Ask == "treaty");
        Assert.DoesNotContain(ids, id => id is "strike" or "cast_out" or "physician");
        // a child of that house: no match and no knife (GDD §14)
        var child = new Character { Id = "acts_child", Name = "Pia Oriel", Sex = "female", HouseId = head.HouseId, Age = 9 };
        w.Characters[child.Id] = child; w.House(head.HouseId)!.Members.Add(child.Id);
        var forChild = PersonActs.Of(w, Content, Ctx(w), tc.Dealings, child.Id).Select(a => a.Id).ToList();
        Assert.DoesNotContain(forChild, id => id == "accident" || id.StartsWith("match", StringComparison.Ordinal));
        Assert.Contains("visit", forChild);
        Assert.Empty(PersonActs.Of(w, Content, Ctx(w), tc.Dealings, me.Id));   // nothing on yourself
    }
}
