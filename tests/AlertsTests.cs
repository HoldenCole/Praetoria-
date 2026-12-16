using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The alerts row (docs/VISUAL_SYSTEM.md 3.5): every alert carries a kind and a severity the client draws from, the most
/// pressing come first, and what the outliner used to alert is still alerted, now with its kind.</summary>
public class AlertsTests
{
    private static (ContentDatabase content, TurnController tc) Start(string scenario, ulong seed = 1)
    {
        var root = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, scenario), seed);
        var tc = new TurnController(w, content);
        tc.BeginTurn();
        return (content, tc);
    }

    private static List<Alert> Now(ContentDatabase content, TurnController tc) => Alerts.For(tc.World, content, CourtProjection.Build(tc, content), tc.Progression);

    [Fact]
    public void A_siege_the_house_lays_is_an_alert_with_its_clock()
    {
        // docs/ALIVE_PLAN.md, item 3: "a siege laid is said before End Year"
        var (content, tc) = Start("the_old_lion"); var w = tc.World; var mine = w.Protagonist!.HouseId;
        var target = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != mine && w.Houses.ContainsKey(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var siege = new Siege { HoldingId = target.Id, BesiegerId = mine, Turns = 1, Required = 3 }; w.Sieges[target.Id] = siege;
        var alert = Assert.Single(Now(content, tc), a => a.Text.StartsWith("Your siege of "));
        Assert.Equal(Alerts.Info, alert.Severity); Assert.EndsWith(FleetSystem.ClockShort(w, siege), alert.Text); Assert.Equal("galaxy:" + target.SystemId, alert.Go);
    }

    [Fact]
    public void A_house_near_to_war_is_said_before_it_declares_and_not_once_it_is_far_or_bound()
    {
        // docs/ALIVE_PLAN.md, item 3: "a war that comes out of nowhere" (round 5); the warning keeps the rule the houses keep (NpcAi.Sail)
        var (content, tc) = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!; var mine = me.HouseId;
        var h = w.Houses.Values.Where(x => x.Id != mine && !World.Outsider(x.Id) && PolitySystem.InReach(w, x.Id) && Economy.HeadOf(w, x) is { Alive: true } && !w.AtWar(x.Id, mine))
                               .OrderBy(x => x.Id, StringComparer.Ordinal).First();
        var head = Economy.HeadOf(w, h)!; int at = NpcAi.WarAppetite(w);
        int ours = FleetSystem.StrengthOf(w, mine);
        var f = new Fleet { Id = "test_host", Name = "the Test Host", OwnerId = h.Id, SystemId = w.Fleets.Values.First(x => x.OwnerId == mine).SystemId, Strength = ours + 20, Supply = 100, Readiness = 100, Loyalty = 80 };
        w.Fleets[f.Id] = f; int theirs = FleetSystem.StrengthOf(w, h.Id);
        bool Said(string start) => Now(content, tc).Any(a => a.Text.StartsWith(h.Name + start) && a.Go == "houses:" + h.Id && a.Kind == Alerts.War && a.Severity == Alerts.Danger);

        w.Relationship(head.Id, me.Id).Disposition = at + NpcAi.WarNearBy;
        Assert.False(Said(" is near to war"));                    // far enough
        w.Relationship(head.Id, me.Id).Disposition = at + 5;
        Assert.True(Said(" is near to war with you"));
        var line = Now(content, tc).Single(a => a.Text.StartsWith(h.Name + " is near")).Text;
        Assert.Contains($"{head.Name} thinks {Regard.Signed(at + 5)} of you, a house goes to war below {Regard.Signed(at)}, and it has {Counted.Hulls(theirs)} to your {ours}", line);
        w.Relationship(head.Id, me.Id).Disposition = at - 1;
        Assert.True(Said(" is ready for war with you"));

        f.Strength = 0;                                           // it does not outgun you: no war by the rule
        Assert.False(Said(" is ready for war")); f.Strength = ours + 20;
        w.PastWars.Add(new War { HouseA = h.Id, HouseB = mine, Since = w.Turn - 3, Ended = w.Turn - 1, TruceUntil = w.Turn + 2 });
        Assert.False(Said(" is ready for war"));                  // a truce binds it past this year
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_circling_heir")]
    [InlineData("the_risen_officer")]
    [InlineData("the_imperial_court")]
    public void EveryAlert_HasAKnownKind_ASeverity_AndNoEmDash(string scenario)
    {
        var (content, tc) = Start(scenario);
        for (int year = 0; year < 3; year++)
        {
            var list = Now(content, tc);
            foreach (var a in list)
            {
                Assert.Contains(a.Kind, Alerts.Kinds);
                Assert.Contains(a.Severity, Alerts.Severities);
                Assert.False(string.IsNullOrWhiteSpace(a.Text));
                Assert.False(string.IsNullOrWhiteSpace(a.Go));
                Assert.DoesNotContain("—", a.Text);
                Assert.False(string.IsNullOrWhiteSpace(Alerts.Title(a.Kind)));
            }
            // the most pressing first
            for (int i = 1; i < list.Count; i++) Assert.True(Alerts.Rank(list[i - 1].Severity) <= Alerts.Rank(list[i].Severity), $"{list[i - 1].Severity} before {list[i].Severity}");
            tc.EndTurn(); tc.BeginTurn();
        }
    }

    [Fact]
    public void AnEmptyGovernorsChair_IsADangerOfTheGovernorKind_ThatOpensTheChairOnTheEstate()
    {
        var (content, tc) = Start("the_old_lion"); var w = tc.World;
        var world = w.HoldingsOf(w.Protagonist!.HouseId).First(h => h.IsPlanet); world.GovernorId = "";
        var a = Assert.Single(Now(content, tc), x => x.Text.StartsWith(Places.Holding(w, world) + " has no governor"));   // named with its system
        Assert.Equal(Alerts.Governor, a.Kind); Assert.Equal(Alerts.Danger, a.Severity); Assert.Equal(Alerts.GovernorChair + world.Id, a.Go);
    }

    [Fact]
    public void DryTanks_AndAWarAbroad_HaveTheirKinds_AndTheWarHasNoEmDash()
    {
        var (content, tc) = Start("the_old_lion"); var w = tc.World;
        // round 2, I-01: the dry tanks alert reads the tanks themselves (empty, short a year, a fleet of the house's own that burns), not the flag alone
        var house = w.House(w.Protagonist!.HouseId)!; w.WorldCounters[FleetSystem.FuelShortKey(house.Id)] = 1; house.Treasury.Helium3 = 0;
        w.WorldFlags.Add("fuel_short"); w.WorldFlags.Add("foreign_war_declared"); w.WorldFlags.Add("market_crash"); w.WorldFlags.Add("election_near");
        var list = Now(content, tc);
        var fuel = Assert.Single(list, x => x.Text.StartsWith("The tanks are dry"));
        Assert.Equal((Alerts.Fleet, Alerts.Danger, "exchange:goods:helium3"), (fuel.Kind, fuel.Severity, fuel.Go));
        var war = Assert.Single(list, x => x.Text.StartsWith("The Senate has made war on"));
        Assert.Equal(Alerts.Beyond, war.Kind); Assert.Contains(": fleets may be sent", war.Text);
        Assert.Equal(Alerts.Exchange, Assert.Single(list, x => x.Text.StartsWith("The Exchange has fallen")).Kind);
        var vote = Assert.Single(list, x => x.Text.StartsWith("The consuls are elected"));
        Assert.Equal((Alerts.Vote, Alerts.Decision), (vote.Kind, vote.Severity));
        // dangers stand before decisions
        Assert.True(list.IndexOf(fuel) < list.IndexOf(vote));
    }

    [Fact]
    public void News_TakesItsKindFromWhereItOpens_AndAnIllnessIsHealth()
    {
        var (_, tc) = Start("the_old_lion"); var w = tc.World; var me = w.Protagonist!;
        Assert.Equal(Alerts.Houses, Alerts.FromNews(w, new NewsItem { Tone = "info", Text = "A house rose", Target = "houses", SubjectId = me.HouseId }).Kind);
        Assert.Equal("houses:" + me.HouseId, Alerts.FromNews(w, new NewsItem { Tone = "info", Text = "A house rose", Target = "houses", SubjectId = me.HouseId }).Go);
        Assert.Equal(Alerts.Money, Alerts.FromNews(w, new NewsItem { Tone = "warn", Text = "Short", Target = "house:ledger" }).Kind);
        Assert.Equal(Alerts.Court, Alerts.FromNews(w, new NewsItem { Tone = "info", Text = "A suit", Target = "senate:ladder" }).Kind);
        Assert.Equal(Alerts.Vote, Alerts.FromNews(w, new NewsItem { Tone = "good", Text = "Carried", Target = "senate:chamber" }).Kind);
        Assert.Equal(Alerts.Good, Alerts.FromNews(w, new NewsItem { Tone = "good", Text = "Carried", Target = "senate:chamber" }).Severity);
        var kin = w.Characters.Values.First(c => c.Alive && c.HouseId == me.HouseId && c.Id != me.Id); kin.Flags.Add(LifeSystem.IllChar);
        var ill = Alerts.FromNews(w, new NewsItem { Tone = "warn", Text = kin.Name + " is ill", Target = "dynasty", SubjectId = kin.Id });
        Assert.Equal((Alerts.Health, Alerts.Danger, Alerts.Person(kin.Id)), (ill.Kind, ill.Severity, ill.Go));
        Assert.Equal("Wars: at an end", Alerts.FromNews(w, new NewsItem { Text = "Wars — at an end", Target = "" }).Text);
    }

    [Fact]
    public void AStackedBadge_TakesTheWorstSeverity()
    {
        var a = new[] { new Alert(Alerts.Vote, Alerts.Info, "a", "senate"), new Alert(Alerts.Vote, Alerts.Decision, "b", "senate"), new Alert(Alerts.Vote, Alerts.Good, "c", "senate") };
        Assert.Equal(Alerts.Decision, Alerts.Worst(a));
        Assert.Equal(Alerts.Info, Alerts.Worst(Array.Empty<Alert>()));
    }
}
