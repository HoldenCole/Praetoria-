using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Wealth brings envy (docs/ALIVE_PLAN.md, item 2; docs/LADDER.md, "Envy"): a treasury far ahead of every other house's draws
/// embargoes, the breaking of a company and suits from the houses whose heads are not the player's friends, and says why.</summary>
public class EnvyTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!);
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static int Richest(World w, House mine) => Others(w, mine).Select(h => h.Treasury.Credits).DefaultIfEmpty(0).Max();
    private static void Regard(World w, House mine, Character me, int to)
    {
        foreach (var h in Others(w, mine)) if (Economy.HeadOf(w, h) is { } head) w.Relationship(head.Id, me.Id).Disposition = to;
    }
    // twenty years of the opposition alone, the docket cleared each year so a motion never waits on the last
    private static List<string> Years(TurnController tc, World w, Character me, House mine, int years, Action? each = null)
    {
        var told = new List<string>();
        for (int y = 0; y < years; y++)
        {
            each?.Invoke(); w.Motions.Clear();
            int news = w.News.Count; Opposition.Tick(w, tc.Senate, Offices);
            told.AddRange(w.News.Skip(news).Select(n => n.Text)); w.Turn++;
        }
        return told;
    }

    [Fact]
    public void A_treasury_is_envied_only_when_it_is_large_and_well_ahead_of_the_next_house()
    {
        var (_, w, _, mine) = Start(); Others(w, mine)[0].Treasury.Credits = Opposition.EnvyFloor * 2; int next = Richest(w, mine);
        mine.Treasury.Credits = Opposition.EnvyFloor - 1; Assert.Null(Opposition.Envy(w, mine));   // too little to be noticed
        mine.Treasury.Credits = next; Assert.Null(Opposition.Envy(w, mine));   // no further ahead than the next
        mine.Treasury.Credits = next * 3;
        Assert.NotNull(Opposition.Envy(w, mine)); Assert.True(Opposition.Envy(w, mine) >= Opposition.EnvyRatio);
        Assert.Equal(Opposition.ChanceEnvy, Opposition.EnvyChance(Opposition.EnvyRatio));
        Assert.Equal(Opposition.ChanceEnvyMost, Opposition.EnvyChance(40));
    }

    [Fact]
    public void Envy_says_how_far_ahead_the_treasury_stands_and_who_has_been_saying_so()
    {
        var (_, w, _, mine) = Start(); var head = Economy.HeadOf(w, Others(w, mine)[0])!;
        mine.Treasury.Credits = 300; mine.Treasury.Coin = 0;
        Assert.Equal($"Your treasury holds 30,000 credits, three times what the next house holds, and {head.Name} has been saying so in the chamber.", Opposition.EnvySays(mine, head, 3.4));
        Assert.Equal($"Your treasury holds 30,000 credits, half as much again as the next house's, and {head.Name} has been saying so in the chamber.", Opposition.EnvySays(mine, head, 1.6));
    }

    [Fact]
    public void A_house_far_richer_than_the_rest_draws_motions_and_suits_from_houses_that_are_not_its_friends()
    {
        var (tc, w, me, mine) = Start(); int rich = Math.Max(Opposition.EnvyFloor, Richest(w, mine) * 6);
        w.Turn += Opposition.FirstYears + 1;
        var told = Years(tc, w, me, mine, 20, () => { mine.Treasury.Credits = rich; Regard(w, mine, me, 0); });
        Assert.InRange(Opposition.EnvyActs(w), 3, 14);   // one roll a year, at forty in a hundred: some years, not every year
        Assert.Contains(told, t => t.Contains("Your treasury holds"));
        Assert.Contains(told, t => t.Contains("close the exchanges of the Reach to your house") || t.Contains("break up the greatest company your house directs"));
    }

    [Fact]
    public void Friends_do_not_envy_and_a_treasury_no_richer_than_the_rest_draws_nothing()
    {
        var (tc, w, me, mine) = Start(); int rich = Math.Max(Opposition.EnvyFloor, Richest(w, mine) * 6);
        w.Turn += Opposition.FirstYears + 1;
        Years(tc, w, me, mine, 20, () => { mine.Treasury.Credits = rich; Regard(w, mine, me, Opposition.EnvyRegard + 1); });
        Assert.Equal(0, Opposition.EnvyActs(w));

        var (tc2, w2, me2, mine2) = Start();
        w2.Turn += Opposition.FirstYears + 1;
        Years(tc2, w2, me2, mine2, 20, () => { mine2.Treasury.Credits = Richest(w2, mine2); Regard(w2, mine2, me2, 0); });
        Assert.Equal(0, Opposition.EnvyActs(w2));
    }
}
