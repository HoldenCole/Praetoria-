using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Senate shows what decides a vote (docs/QOL_PLAYTEST.md, item 14): a whip's swing is the count's own, read before the
/// whip is paid for; every motion says who minds how you vote and what each would think of it; the docket remembers whom the house
/// sent to plead; and a year before each count the head is told who of the house may stand and what bars the rest.</summary>
public class SenateSaysTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, Character me, House mine) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!; return (w, tc, me, w.House(me.HouseId)!);
    }
    private static List<House> Others(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();

    [Fact]
    public void A_whips_swing_is_what_the_whip_would_do_to_the_count_and_leaves_no_lobbying_behind()
    {
        var (w, tc, _, mine) = Start(); var senate = tc.Senate; var others = Others(w, mine);
        var m = new Motion { Id = "says_censure", Kind = "censure", ProposerHouseId = others[0].Id, TargetId = others[1].Id, ProposedTurn = w.Turn };
        w.Motions.Add(m);
        int moved = 0;
        foreach (var h in others)
            foreach (int side in new[] { 1, -1 })
            {
                int swing = senate.WhipSwing(w, m, h.Id, side);
                Assert.Empty(m.Lobby);
                var (f0, a0) = senate.Tally(w, m);
                m.Lobby[h.Id] = side * SenateSystem.LobbyWeight; var (f1, a1) = senate.Tally(w, m); m.Lobby.Remove(h.Id);
                Assert.Equal(side * ((f1 - a1) - (f0 - a0)), swing);
                if (swing != 0) moved++;
            }
        Assert.True(moved > 0, "some whip moves the count");
        m.Votes[others[2].Id] = 1; Assert.Equal(0, senate.WhipSwing(w, m, others[2].Id, -1));   // a vote declared is not moved by a whip
    }

    [Fact]
    public void Every_motion_says_who_minds_your_vote_and_what_each_would_think_of_it()
    {
        var (w, tc, me, mine) = Start(); var senate = tc.Senate; var others = Others(w, mine);
        var plain = new Motion { Id = "says_plain", Kind = "censure", ProposerHouseId = others[0].Id, TargetId = others[1].Id, ProposedTurn = w.Turn };
        w.Motions.Add(plain); mine.PatronId = "";
        var stakes = VoteStakes.Of(w, senate, plain, Content.Holdings);
        var mover = Assert.Single(stakes, s => s.Kind == "mover"); Assert.Equal(others[0].Id, mover.HouseId); Assert.Equal(1, mover.Wants);
        var named = Assert.Single(stakes, s => s.Kind == "target"); Assert.Equal(others[1].Id, named.HouseId); Assert.Equal(-1, named.Wants);
        // the house a censure names keeps account of a vote for it (round 2, C-17); a house a motion names for its good does not
        Assert.Equal(-SenateSystem.CensureVotedRegard, named.IfFor); Assert.Contains($"If you vote for it: −{SenateSystem.CensureVotedRegard} with its head", named.Says);
        var kind = new Motion { Id = "says_kind", Kind = "recognition", ProposerHouseId = others[0].Id, TargetId = others[1].Id, ProposedTurn = w.Turn };
        Assert.Contains("keeps no account", Assert.Single(VoteStakes.Of(w, senate, kind, Content.Holdings), s => s.Kind == "target").Says);

        // the patron moves it, and the house's word is given to a third house on it
        mine.PatronId = others[0].Id;
        w.VotePledges.Add(new VotePledge { ByHouseId = mine.Id, ToHouseId = others[2].Id, MotionId = plain.Id, Side = -1, Turn = w.Turn });
        stakes = VoteStakes.Of(w, senate, plain, Content.Holdings);
        var patron = Assert.Single(stakes, s => s.Kind == "patron"); Assert.Equal(SenateSystem.ObligeRegard, patron.IfFor); Assert.Equal(SenateSystem.DefyRegard, patron.IfAgainst);
        Assert.DoesNotContain(stakes, s => s.Kind == "mover");   // the patron is the mover: said once
        var word = Assert.Single(stakes, s => s.Kind == "pledge"); Assert.Equal(-1, word.Wants);
        Assert.Equal(DealingsSystem.PledgeKeptRegard, word.IfAgainst); Assert.Equal(-DealingsSystem.PledgeBrokenRegard, word.IfFor); Assert.Equal(-DealingsSystem.PledgeBrokenRegard, word.IfAbstain);
        Assert.Contains("−15", word.Says);
        Assert.All(stakes, s => Assert.DoesNotContain("—", s.Says));
    }

    [Fact]
    public void The_docket_offers_first_the_one_the_house_sent_to_plead_last()
    {
        var (w, _, me, mine) = Start(); var others = Others(w, mine);
        var kin = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Age >= DynastySystem.AgeOfMajority).OrderBy(LadderSystem.Craft).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        Assert.True(kin.Count >= 2);
        var weakest = kin[0]; Assert.NotEqual(weakest.Id, LadderSystem.Pleaders(w, mine)[0].Id);
        var suit = new OfficeBusiness { Id = "says_suit", Kind = LadderSystem.Case, HouseA = mine.Id, HouseB = others[0].Id, RightId = mine.Id, Held = true, Turn = w.Turn };
        LadderSystem.SendPleader(w, me, suit, weakest);
        Assert.Equal(weakest.Id, mine.LastPleaderId);
        var offered = LadderSystem.Pleaders(w, mine); Assert.Equal(weakest.Id, offered[0].Id); Assert.Equal(Math.Min(4, kin.Count), offered.Count);
        Assert.Equal(offered.Count, offered.Select(c => c.Id).Distinct().Count());
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.Equal(weakest.Id, back.House(mine.Id)!.LastPleaderId);
    }

    [Fact]
    public void A_year_before_the_count_the_house_is_told_who_may_stand_and_what_bars_the_rest()
    {
        var (w, _, me, mine) = Start(); var offices = Content.Offices;
        Assert.True(LadderSystem.Active(w, offices));
        while (LadderSystem.CountIn(w, offices) != ElectionWatches.Ahead) w.Turn++;
        var first = offices.Rungs[0]; int asked = SenateActs.AgeFor(w, first.MinAge);
        var soon = new Character { Id = "says_soon", Name = "Livia Castellan", Sex = "female", HouseId = mine.Id, Age = asked - 1, CareerTrack = "law", CareerRank = Math.Max(1, first.MinRank) };
        var late = new Character { Id = "says_late", Name = "Tiber Castellan", Sex = "male", HouseId = mine.Id, Age = Math.Max(DynastySystem.AgeOfMajority, asked - 6), CareerTrack = "law", CareerRank = Math.Max(1, first.MinRank) };
        foreach (var c in new[] { soon, late }) { w.Characters[c.Id] = c; mine.Members.Add(c.Id); }
        var watch = Assert.Single(ElectionWatches.Of(w, offices), x => x.Kind == "ladder");
        Assert.Equal(w.Turn + ElectionWatches.Ahead, watch.Year);
        if (watch.Lines.Any(l => l.CharacterId == me.Id)) Assert.Equal(me.Id, watch.Lines[0].CharacterId);   // the head is said first, where the ladder has a rung left for them
        var s = Assert.Single(watch.Lines, l => l.CharacterId == soon.Id); Assert.Equal("in_time", s.Status); Assert.Contains($"is {asked} in year {w.Turn + 1}, in time", s.Says);
        if (watch.Lines.FirstOrDefault(l => l.CharacterId == late.Id) is { } l2) { Assert.Equal("barred", l2.Status); Assert.Contains("too late", l2.Says); }
        Assert.All(watch.Lines, l => Assert.DoesNotContain(" they ", " " + l.Says + " "));
        int news = w.News.Count; ElectionWatches.Warn(w, offices);
        Assert.Contains(w.News.Skip(news), n => n.Text.StartsWith("The magistrates are elected", StringComparison.Ordinal) && n.Target == LadderSystem.CountGo);   // filed with the offices, not the courts (round 2, D-26)
        w.Turn++; news = w.News.Count; ElectionWatches.Warn(w, offices);
        Assert.DoesNotContain(w.News.Skip(news), n => n.Text.StartsWith("The magistrates are elected", StringComparison.Ordinal));   // told once, not every year
    }
}
