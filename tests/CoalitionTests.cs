using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A Senate that pushes back (docs/ALIVE_PLAN.md, item 2; docs/SENATE.md, "The coalition votes"): while a coalition stands
/// against the leading house, the houses of it vote against its business and its powers, as one, and are seen doing so; and "Master the
/// Senate" asks the consulship before the bench.</summary>
public class CoalitionTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!);
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static void Regard(World w, House mine, Character me, int to)
    {
        foreach (var h in Others(w, mine)) if (Economy.HeadOf(w, h) is { } head) w.Relationship(head.Id, me.Id).Disposition = to;
    }
    private static void Coalesce(World w, bool on = true) { if (on) w.WorldFlags.Add(Coalition.Flag); else w.WorldFlags.Remove(Coalition.Flag); w.WorldCounters[Coalition.PressureKey] = on ? Coalition.VotesAt : 0; }
    private static void Danger(World w) { foreach (var n in w.Nations) n.AtWar = false; w.Nations[0].AtWar = true; }
    private static Motion Powers(World w, House mine)
    {
        var m = new Motion { Id = "powers", Kind = "emergency", ProposerHouseId = mine.Id, TargetId = mine.Id, ProposedTurn = w.Turn };
        w.Motions.Add(m); return m;
    }

    [Fact]
    public void Without_a_coalition_nothing_leans_and_with_one_its_houses_lean_against_your_business_and_your_powers()
    {
        var (tc, w, me, mine) = Start(); Regard(w, mine, me, 0); Danger(w);
        var m = Powers(w, mine); var def = Content.Motions.Def("emergency")!; var them = Others(w, mine)[0];
        Coalesce(w, false); Assert.False(Coalition.Stands(w)); Assert.Equal(0, Coalition.Lean(w, def, m, them.Id));
        w.WorldFlags.Add(Coalition.Flag); Assert.False(Coalition.Stands(w));   // forming, but not yet a coalition that votes
        Coalesce(w);
        Assert.True(Coalition.Stands(w)); Assert.True(Coalition.Member(w, them.Id)); Assert.False(Coalition.Member(w, mine.Id));
        Assert.Equal(-Coalition.AgainstPowers, Coalition.Lean(w, def, m, them.Id));
        // a motion of another house about another house is none of the coalition's business; a censure of yours, it is for
        var censure = new Motion { Id = "c", Kind = "censure", ProposerHouseId = them.Id, TargetId = Others(w, mine)[1].Id, ProposedTurn = w.Turn };
        Assert.Equal(0, Coalition.Lean(w, Content.Motions.Def("censure")!, censure, Others(w, mine)[2].Id));
        censure.TargetId = mine.Id; Assert.Equal(Coalition.Against, Coalition.Lean(w, Content.Motions.Def("censure")!, censure, Others(w, mine)[2].Id));
        // and the house says it among its reasons, in the forecast as at the count
        var why = new List<(string why, int by)>(); tc.Senate.RawLean(w, m, them.Id, false, why);
        Assert.Contains(why, x => x.why == Coalition.Why && x.by == -Coalition.AgainstPowers);
    }

    [Fact]
    public void A_friend_or_a_house_that_depends_on_yours_is_not_of_the_coalition()
    {
        var (_, w, me, mine) = Start(); Regard(w, mine, me, 0); Coalesce(w);
        var friend = Others(w, mine)[0]; w.Relationship(Economy.HeadOf(w, friend)!.Id, me.Id).Disposition = Coalition.FriendAt;
        Assert.False(Coalition.Member(w, friend.Id));
        Assert.All(Coalition.Members(w), h => Assert.Equal(0, OrderSystem.Sway(w, h, mine).lean > 0 ? 1 : 0));
    }

    [Fact]
    public void Emergency_powers_do_not_carry_the_Senate_while_a_coalition_stands_and_the_coalition_is_seen_voting_as_one()
    {
        var (tc, w, me, mine) = Start(); Regard(w, mine, me, 0); Danger(w);
        var m = Powers(w, mine); m.Votes[mine.Id] = 1;
        Coalesce(w, false); var (f0, a0) = tc.Senate.Tally(w, m);
        Coalesce(w);
        var (f1, a1) = tc.Senate.Tally(w, m);
        Assert.True(a1 > a0 && f1 < f0, $"before {f0} to {a0}, with the coalition {f1} to {a1}");
        Assert.True(a1 >= f1, $"the powers carried {f1} to {a1} with a coalition standing");
        int news = w.News.Count; w.Turn++; tc.Senate.Tick(w);
        Assert.Contains(w.News.Skip(news), n => n.Text.StartsWith("The coalition against your house voted as one: ") && n.Text.EndsWith(" seats against."));
    }

    [Fact]
    public void Master_the_Senate_asks_the_consulship_before_the_bench()
    {
        var (_, w, me, mine) = Start();
        var bench = FactionSystem.Of(w, mine.Id)!; bench.LeaderHouseId = mine.Id;
        me.Flags.RemoveWhere(f => f.StartsWith(AmbitionSystem.HeldPrefix + "consul", StringComparison.Ordinal)); w.Offices.RemoveAll(o => o.CharacterId == me.Id && o.OfficeId.StartsWith("consul", StringComparison.Ordinal));
        var (score, _, next) = AmbitionSystem.SenateRise(w, me);
        Assert.True(score < 100); Assert.NotEqual("", next);
        me.Flags.Add(AmbitionSystem.HeldPrefix + "consul");
        Assert.Equal((100, AmbitionSystem.Mastered, ""), AmbitionSystem.SenateRise(w, me));
    }

    [Fact]
    public void A_house_of_the_coalition_does_not_follow_the_player_who_leads_its_bench()
    {
        var (tc, w, me, mine) = Start(); Regard(w, mine, me, 0); Coalesce(w);
        var bench = FactionSystem.Of(w, mine.Id)!; bench.LeaderHouseId = mine.Id;
        var member = bench.Members.Where(id => Coalition.Member(w, id)).OrderBy(id => id, StringComparer.Ordinal).First();
        var others = Others(w, mine).Where(h => h.Id != member).ToList();
        var m = new Motion { Id = "c", Kind = "censure", ProposerHouseId = others[0].Id, TargetId = others[1].Id, ProposedTurn = w.Turn };
        w.Motions.Add(m); m.Votes[mine.Id] = 1;
        Assert.DoesNotContain(tc.Senate.Why(w, m, member), x => x.why.StartsWith("it follows " + mine.Name));
        Coalesce(w, false); var plain = tc.Senate.Why(w, m, member);   // without the coalition, the same house follows where its lean is near nought
        if (Math.Abs(tc.Senate.RawLean(w, m, member, true)) == 0) Assert.Contains(plain, x => x.why.StartsWith("it follows " + mine.Name));
    }
}
