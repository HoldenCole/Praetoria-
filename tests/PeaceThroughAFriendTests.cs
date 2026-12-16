using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Peace through a friend (docs/MILITARY.md, "Peace through a friend"; the economic player, round 5: "buying peace through Senate
/// allies"): a house that will not hear of peace hears it from a house whose head thinks well of both, for that house's fee.</summary>
public class PeaceThroughAFriendTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, House enemy, House friend) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true } && !w.AtWar(h.Id, mine.Id))
                                    .OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        var enemy = others[0]; var friend = others.Skip(1).First(h => !w.AtWar(h.Id, enemy.Id));
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id || f.OwnerId == enemy.Id).ToList()) w.Fleets.Remove(f.Id);
        Hulls(w, enemy, 8); Hulls(w, mine, 2);
        new FleetSystem(Content.Fleets).DeclareWar(w, enemy.Id, mine.Id);
        w.Wars.Single(x => x.Between(enemy.Id, mine.Id)).AddScore(enemy.Id, 2);               // behind by 2
        foreach (var h in others) if (Economy.HeadOf(w, h) is { } head) { w.Relationship(head.Id, me.Id).Disposition = 0; }
        var fh = Economy.HeadOf(w, friend)!;
        w.Relationship(fh.Id, me.Id).Disposition = HousePeace.MediatorFriend;
        w.Relationship(fh.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = HousePeace.MediatorHeard;
        mine.Treasury.Credits = 5000; w.PoolsFor(me.Id).Influence = 3;
        return (tc, w, me, mine, new CommandContext(w, TestContent.Rng()), enemy, friend);
    }

    private static void Hulls(World w, House h, int n)
    {
        var sys = w.Holdings.Values.Where(x => x.OwnerId == h.Id && x.SystemId != "").OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault()?.SystemId ?? w.Galaxy!.Systems.Keys.First();
        w.Fleets["test_" + h.Id] = new Fleet { Id = "test_" + h.Id, Name = "the Test Fleet", OwnerId = h.Id, SystemId = sys, Strength = n, Supply = 100, Readiness = 100, Loyalty = 80 };
    }

    private static List<HousePeace.Term> Terms(World w, House mine, House enemy) => HousePeace.Terms(w, new FleetSystem(Content.Fleets), Content.Fleets, mine.Id, enemy.Id);

    [Fact]
    public void A_friend_of_both_carries_a_peace_the_enemy_will_not_hear_from_you_for_its_fee_and_the_tribute()
    {
        var (tc, w, me, mine, ctx, enemy, friend) = Start();
        Assert.False(new FleetSystem(Content.Fleets).WouldAcceptPeace(w, enemy.Id, mine.Id));   // 8 to 2: deaf
        Assert.Same(friend, HousePeace.Mediator(w, mine.Id, enemy.Id));
        int fee = HousePeace.Fee(w, enemy.Id), owed = 2 * Content.Fleets.TributePerScore;
        Assert.Equal(Math.Max(HousePeace.FeeLeast, 8 * HousePeace.FeePerHull), fee);
        var t = Assert.Single(Terms(w, mine, enemy), x => x.Kind == HousePeace.Mediated);
        Assert.True(t.Accepted); Assert.Equal(friend.Id, t.HoldingId);
        Assert.Equal($"Peace through {friend.Name} ({Money.Show(fee)})", t.Label);
        Assert.Contains($"asks {Money.Credits(fee)} for it", t.What); Assert.Contains($"you owe {Money.Show(owed)} in tribute as well", t.What);
        var pays = HousePeace.PaymentsSay(w, mine.Id, HousePeace.Payments(w, Content.Fleets, mine.Id, enemy.Id, t.Kind, t.HoldingId));
        Assert.Equal($"You pay {friend.Name} {Money.Credits(fee)} for carrying the peace", pays.Lines[0]);
        Assert.StartsWith($"You pay {enemy.Name} {Money.Credits(owed)} in tribute", pays.Lines[1]);

        int before = mine.Treasury.Credits, theirs = friend.Treasury.Credits;
        var sue = new SueForPeaceCommand(me.Id, enemy.Id, Content.Fleets, HousePeace.Mediated, friend.Id);
        Assert.True(tc.Executor.TryExecute(sue, ctx));
        Assert.False(w.AtWar(mine.Id, enemy.Id));
        Assert.Equal(before - fee - owed, mine.Treasury.Credits); Assert.Equal(theirs + fee, friend.Treasury.Credits);
        Assert.Contains(w.News, n => n.Text.StartsWith($"{enemy.Name} takes the peace {friend.Name} carried, for tribute."));
        Assert.Equal(HousePeace.Tribute, w.PastWars.Last(x => x.Between(mine.Id, enemy.Id)).Terms);
    }

    [Fact]
    public void No_friend_of_both_or_no_fee_and_the_peace_through_a_friend_says_why()
    {
        var (_, w, me, mine, _, enemy, friend) = Start();
        var fh = Economy.HeadOf(w, friend)!;
        w.Relationship(fh.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = HousePeace.MediatorHeard - 1;   // not heard there
        var none = Assert.Single(Terms(w, mine, enemy), x => x.Kind == HousePeace.Mediated);
        Assert.False(none.Accepted); Assert.Equal("Peace through a friend", none.Label);
        Assert.Contains($"thinks +{HousePeace.MediatorFriend} or better of you and +{HousePeace.MediatorHeard} or better of {enemy.Name}'s", none.Why);
        w.Relationship(fh.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = HousePeace.MediatorHeard;
        mine.Treasury.Credits = HousePeace.Fee(w, enemy.Id) - 1;
        var poor = Assert.Single(Terms(w, mine, enemy), x => x.Kind == HousePeace.Mediated);
        Assert.False(poor.Accepted); Assert.StartsWith($"{friend.Name} asks {Money.Credits(HousePeace.Fee(w, enemy.Id))} to carry it", poor.Why);
        // a house that would hear of peace from you needs no friend to carry it
        w.Fleets["test_" + enemy.Id].Strength = 2;
        Assert.DoesNotContain(Terms(w, mine, enemy), x => x.Kind == HousePeace.Mediated);
    }
}
