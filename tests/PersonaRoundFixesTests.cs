using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The second batch of what the persona round's players found (docs/PERSONA_PLAYTEST.md, round 5): a war beyond the Reach won with
/// no card and not counted for "Win a War", a triumph voted with a commission's words, a kinswoman's consulship that barred the head for
/// twenty years unsaid, a siege lifted by a fleet sent away without a word, children of a marriage into another house never announced, a
/// suit whose terms were refused against the law without a reason, and a second office's charge never seen.</summary>
public class PersonaRoundFixesTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static (World w, House house, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed);
        new TurnController(w, Content).BeginTurn();
        var me = w.Protagonist!; return (w, w.House(me.HouseId)!, me);
    }
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }

    [Fact]
    public void A_war_beyond_is_won_or_lost_by_its_terms_and_by_the_tally_when_bought()
    {
        Assert.Equal(1, new BeyondWar { Peace = "tribute" }.Outcome);
        Assert.Equal(1, new BeyondWar { Peace = "client" }.Outcome);
        Assert.Equal(1, new BeyondWar { Peace = "territory" }.Outcome);
        Assert.Equal(-1, new BeyondWar { Peace = "paid" }.Outcome);
        Assert.Equal(-1, new BeyondWar { Peace = "ceded" }.Outcome);
        Assert.Equal(0, new BeyondWar { Peace = "white", ScoreReach = 9 }.Outcome);
        Assert.Equal(1, new BeyondWar { Peace = "bought", ScoreReach = 6, ScoreNation = 2 }.Outcome);
        Assert.Equal(-1, new BeyondWar { Peace = "bought", ScoreReach = 1, ScoreNation = 5 }.Outcome);
    }

    [Fact]
    public void A_war_beyond_the_house_fought_and_won_is_a_card_and_wins_a_war()
    {
        var (w, house, me) = Start();
        var nation = w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal).First();
        var b = new BeyondWar { NationId = nation.Id, Name = "The Ardent Concord", Since = w.Turn, Ended = w.Turn, Peace = "tribute", ScoreReach = 8, ScoreNation = 1,
            MovedBy = house.Id, Fought = { [house.Id] = 2 }, Won = { [house.Id] = 2 }, Ending = "The Ardent Concord sues for peace, and pays tribute for twenty years. The Reach keeps what it holds." };
        w.BeyondWars.Add(b);
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Key == $"beyond_over:{nation.Id}:{b.Since}");
        Assert.Equal(YearMoments.WarWon, m.Kind); Assert.Equal(YearMoments.WarEnded, m.Weight); Assert.True(m.Weight >= YearMoments.CardAt);
        Assert.Equal("The war with the Ardent Concord is won", m.Title);
        Assert.Contains("Your house moved it in the Senate.", m.Text); Assert.Contains("Your fleets fought 2 battles in it and won both.", m.Text);
        Assert.Equal("The Ardent Concord sues for peace, and pays tribute for twenty years.", m.Line);
        Assert.DoesNotContain("—", m.Text);
        // and "Win a War" counts it
        me.Ambition = OwnAim.WinWar; w.WorldCounters[OwnAim.FromKey(me, OwnAim.WinWar)] = b.Since;
        var aim = OwnAim.For(w, me)!; Assert.True(aim.Had); Assert.Contains("beyond the Reach", aim.Stands);
    }

    [Fact]
    public void A_war_beyond_the_house_kept_out_of_is_no_card_and_no_war_won()
    {
        var (w, house, me) = Start();
        var nation = w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal).First();
        var b = new BeyondWar { NationId = nation.Id, Name = "The Ardent Concord", Since = w.Turn, Ended = w.Turn, Peace = "tribute", ScoreReach = 8, ScoreNation = 1, Fought = { ["someone_else"] = 3 } };
        w.BeyondWars.Add(b);
        NextYear(w);
        Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Key.StartsWith("beyond_over:", StringComparison.Ordinal));
        me.Ambition = OwnAim.WinWar; w.WorldCounters[OwnAim.FromKey(me, OwnAim.WinWar)] = b.Since;
        Assert.False(OwnAim.For(w, me)!.Had);
    }

    [Fact]
    public void A_triumph_carried_has_its_own_closing_words()
    {
        Assert.Equal(MomentWords.ActTriumph, MomentWords.ActPool("triumph"));
        Assert.Equal(MomentWords.ActCommission, MomentWords.ActPool("commission"));
        Assert.DoesNotContain(MomentWords.Pools[MomentWords.ActTriumph], l => l.Contains("commission", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Putting_one_of_the_house_forward_for_consul_says_what_it_bars()
    {
        var (w, house, me) = Start();
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 16);
        string says = StandAsk.HouseBarSays(w, kin);
        int until = w.Turn + ElectionSystem.CountIn(w) + 2 * ElectionSystem.Every;
        Assert.Contains($"may not stand for consul again until the count of year {until}", says);
        Assert.Contains("you could not stand before then either", says);
        Assert.Equal("", StandAsk.HouseBarSays(w, me));
        // and the ambition says the bar, not "stand at the next election"
        me.Ambition = OwnAim.HoldConsulship; w.WorldCounters["consul_term:" + house.Id] = w.Turn;
        var aim = OwnAim.For(w, me)!;
        Assert.False(aim.Had); Assert.Contains($"may not stand again until the count of year {w.Turn + 2 * ElectionSystem.Every}", aim.Stands);
        Assert.DoesNotContain("next election", aim.Next);
    }

    [Fact]
    public void Sending_away_the_only_fleet_over_a_siege_says_it_is_lifted()
    {
        var (w, house, me) = Start();
        var target = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != house.Id && h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var f = new Fleet { Id = "t_siege", Name = "the Test Squadron", OwnerId = house.Id, SystemId = target.SystemId, Strength = 4, Supply = 100, Readiness = 100, Loyalty = 80 };
        w.Fleets[f.Id] = f;
        w.Sieges[target.Id] = new Siege { HoldingId = target.Id, BesiegerId = house.Id, Turns = 1, Required = 3 };
        string says = StaffEstimate.SiegeLeft(w, f);
        Assert.StartsWith($"Sailing lifts the siege of {target.Name}, 1 of 3 years done", says);
        // another fleet of the house stays over it: nothing is lifted
        w.Fleets["t_siege2"] = new Fleet { Id = "t_siege2", Name = "the Second", OwnerId = house.Id, SystemId = target.SystemId, Strength = 2, Supply = 100, Readiness = 100, Loyalty = 80 };
        Assert.Equal("", StaffEstimate.SiegeLeft(w, f));
    }

    [Fact]
    public void Your_child_born_into_another_house_is_announced()
    {
        var (w, house, me) = Start();
        var other = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var kid = new Character { Id = "t_kid_away", Name = "Tiberius Away", HouseId = other.Id, Age = 0, Sex = "male", Alive = true, Health = 90 };
        if (me.Sex == "female") kid.MotherId = me.Id; else kid.FatherId = me.Id;
        w.Characters[kid.Id] = kid; other.Members.Add(kid.Id);
        NextYear(w);
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Key == "birth:" + kid.Id);
        Assert.Equal(YearMoments.ChildBorn, m.Weight); Assert.Contains($"is of {other.Name}", m.Text);
    }
}
