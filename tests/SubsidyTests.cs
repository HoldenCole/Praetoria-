using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A sword bought (docs/MILITARY.md, "A sword bought"; the economic player, round 5: "my only lever was renting a free company
/// and paying tribute ... let a merchant fight with money"): the head of a house at war pays a third house to make war on its enemy.</summary>
public class SubsidyTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, House enemy, House ally) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true } && !w.AtWar(h.Id, mine.Id))
                                    .OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        var enemy = others[0];
        var ally = others.Skip(1).First(h => !w.AtWar(h.Id, enemy.Id) && FleetSystem.Truce(w, h.Id, enemy.Id) == null && HousePacts.Between(w, h.Id, enemy.Id) == null);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == ally.Id || f.OwnerId == enemy.Id).ToList()) w.Fleets.Remove(f.Id);
        Hulls(w, enemy, 9); Hulls(w, ally, 6);
        new FleetSystem(Content.Fleets).DeclareWar(w, enemy.Id, mine.Id);
        w.Relationship(Economy.HeadOf(w, ally)!.Id, me.Id).Disposition = 5;
        w.Relationship(Economy.HeadOf(w, ally)!.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = 0;
        mine.Treasury.Credits = 5000; w.PoolsFor(me.Id).Treasury = 2;
        return (tc, w, me, mine, new CommandContext(w, TestContent.Rng()), enemy, ally);
    }

    private static void Hulls(World w, House h, int n)
    {
        var sys = w.Holdings.Values.Where(x => x.OwnerId == h.Id && x.SystemId != "").OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault()?.SystemId ?? w.Galaxy!.Systems.Keys.First();
        w.Fleets["test_" + h.Id] = new Fleet { Id = "test_" + h.Id, Name = "the Test Fleet", OwnerId = h.Id, SystemId = sys, Strength = n, Supply = 100, Readiness = 100, Loyalty = 80 };
    }

    [Fact]
    public void A_house_paid_makes_war_on_the_enemy_for_the_house_that_paid()
    {
        var (tc, w, me, mine, ctx, enemy, ally) = Start();
        var allyHead = Economy.HeadOf(w, ally)!; var foeHead = Economy.HeadOf(w, enemy)!;
        int price = Subsidy.Price(w, ally.Id); Assert.Equal(Math.Max(Subsidy.Least, 6 * Subsidy.PerHull), price);
        int before = mine.Treasury.Credits, theirs = ally.Treasury.Credits, thanks = w.GetRelationship(allyHead.Id, me.Id)!.Disposition, foe = w.GetRelationship(foeHead.Id, me.Id)?.Disposition ?? 0;
        Assert.Contains(ally, Subsidy.Swords(w, mine.Id, enemy.Id));
        var cmd = new BuySwordCommand(me.Id, ally.Id, enemy.Id);
        Assert.Null(cmd.Refusal(ctx)); Assert.True(tc.Executor.TryExecute(cmd, ctx));

        Assert.Equal(before - price, mine.Treasury.Credits); Assert.Equal(theirs + price, ally.Treasury.Credits);
        Assert.Equal(1, w.PoolsFor(me.Id).Treasury);
        var war = Assert.Single(w.Wars, x => x.Between(ally.Id, enemy.Id));
        Assert.True(war.Paid); Assert.Equal(mine.Id, war.ForAlly); Assert.Equal(ally.Id, war.HouseA);
        Assert.Equal(thanks + Subsidy.Thanks, w.GetRelationship(allyHead.Id, me.Id)!.Disposition);
        Assert.Equal(foe + Subsidy.Foe, w.GetRelationship(foeHead.Id, me.Id)!.Disposition);
        Assert.Equal(new[] { $"{ally.Name} (for your gold)" }, Subsidy.AlliesAgainst(w, mine.Id, enemy.Id));
        Assert.Contains(w.News, n => n.Text.StartsWith($"{ally.Name} takes your {Money.Credits(price)} and makes war on {enemy.Name}, for you"));
        Assert.DoesNotContain(ally, Subsidy.Swords(w, mine.Id, enemy.Id));             // at war with them already
        Assert.Contains("is at war with", cmd.Refusal(ctx));
    }

    [Fact]
    public void An_enemy_weighs_the_hulls_of_the_houses_at_war_with_it_for_you_when_it_weighs_a_peace()
    {
        var (tc, w, me, mine, ctx, enemy, ally) = Start();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id).ToList()) w.Fleets.Remove(f.Id);
        Hulls(w, mine, 3);
        var fleets = new FleetSystem(Content.Fleets);
        Assert.False(fleets.WouldAcceptPeace(w, enemy.Id, mine.Id));                        // 9 to 3: it smells victory
        Assert.StartsWith("9 hulls to your 3, twice yours or more", fleets.DeafWhy(w, enemy.Id, mine.Id));
        Assert.True(tc.Executor.TryExecute(new BuySwordCommand(me.Id, ally.Id, enemy.Id), ctx));
        Assert.Equal(new[] { ally.Id }, FleetSystem.Allies(w, mine.Id, enemy.Id));
        Assert.Equal(9, FleetSystem.SideOf(w, mine.Id, enemy.Id));
        Assert.True(fleets.WouldAcceptPeace(w, enemy.Id, mine.Id));                         // 9 to the 9 of the house and its ally
        Assert.Equal("", fleets.DeafWhy(w, enemy.Id, mine.Id));
        w.Fleets["test_" + enemy.Id].Strength = 20;
        Assert.StartsWith("20 hulls to the 9 of your house and its allies, twice yours or more", fleets.DeafWhy(w, enemy.Id, mine.Id));
    }

    [Fact]
    public void A_house_refuses_the_gold_by_its_regard_its_friends_its_means_its_truce_and_the_purse()
    {
        var (_, w, me, mine, ctx, enemy, ally) = Start();
        var allyHead = Economy.HeadOf(w, ally)!; var cmd = new BuySwordCommand(me.Id, ally.Id, enemy.Id);
        Assert.Null(cmd.Refusal(ctx));

        w.Relationship(allyHead.Id, me.Id).Disposition = -5;
        Assert.Contains($"thinks −5 of you: it takes your gold from {Counted.Signed(Subsidy.RegardAt)} or better", cmd.Refusal(ctx));
        w.Relationship(allyHead.Id, me.Id).Disposition = 5;

        w.Relationship(allyHead.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = Subsidy.FriendOfFoe;
        Assert.Contains("it will not make war on a friend", cmd.Refusal(ctx));
        w.Relationship(allyHead.Id, Economy.HeadOf(w, enemy)!.Id).Disposition = 0;

        w.Fleets["test_" + ally.Id].Strength = 2;                                            // 2 to 9: less than a third
        Assert.Contains("less than a third of them", cmd.Refusal(ctx));
        w.Fleets["test_" + ally.Id].Strength = 6;

        mine.Treasury.Credits = Subsidy.Price(w, ally.Id) - 1;
        Assert.Contains($"it asks {Money.Credits(Subsidy.Price(w, ally.Id))}", cmd.Refusal(ctx));
        mine.Treasury.Credits = 5000;

        w.PoolsFor(me.Id).Treasury = 0;
        Assert.Contains("treasury action", cmd.Refusal(ctx));
        w.PoolsFor(me.Id).Treasury = 2;

        w.PastWars.Add(new War { HouseA = ally.Id, HouseB = enemy.Id, Since = w.Turn - 4, Ended = w.Turn - 1, TruceUntil = w.Turn + 3 });
        Assert.Contains($"a truce binds it to {enemy.Name} to year {w.Turn + 3}", cmd.Refusal(ctx));
        w.PastWars.Clear();

        var other = w.Houses.Values.First(h => h.Id != mine.Id && h.Id != enemy.Id && h.Id != ally.Id && !World.Outsider(h.Id) && !w.AtWar(h.Id, mine.Id));
        Assert.Contains("not at war with that house", new BuySwordCommand(me.Id, ally.Id, other.Id).Refusal(ctx));
    }

    [Fact]
    public void The_war_row_offers_the_swords_and_says_who_fights_for_you()
    {
        var root = ContentLocator.FindContentDir();
        var razor = File.ReadAllText(Path.Combine(root, "..", "src", "Web", "Components", "BuySword.razor"));
        Assert.Contains("new BuySwordCommand(me.Id, h.Id, enemy.Id)", razor);
        Assert.Contains("data-swords-open", razor); Assert.Contains("data-allies", razor);
        Assert.Contains("<BuySword EnemyId=\"@war.EnemyHouseId\" />", File.ReadAllText(Path.Combine(root, "..", "src", "Web", "Components", "MilitaryScreen.razor")));
    }
}
