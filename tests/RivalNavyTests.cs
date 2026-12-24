using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Rivals that fight back (docs/MILITARY.md): the other houses arm to their worlds, rebuild after a beating, and fight each other.</summary>
public class RivalNavyTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());

    private static (World w, TurnController t) Begin(string start, ulong seed) { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), start), seed); return (w, new TurnController(w, Content)); }
    private static void Year(TurnController t)
    {
        foreach (var i in t.BeginTurn()) { var c = t.Offer(i).FirstOrDefault(x => x.Available); if (c != null) t.Resolve(i, c.Choice.Id); }
        t.EndTurn();
    }
    private static List<House> Landed(World w) => w.Houses.Values.Where(h => h.Id != w.Protagonist?.HouseId && !World.Outsider(h.Id) && h.Id != PirateSystem.HouseId && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).ToList();

    [Theory] [InlineData("the_old_lion", 1)] [InlineData("the_fallen_house", 2)]
    public void Twenty_years_on_the_houses_have_navies_and_have_fought(string start, ulong seed)
    {
        var (w, t) = Begin(start, seed);
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++) Year(t);
        var hulls = Landed(w).Select(h => FleetSystem.StrengthOf(w, h.Id)).OrderByDescending(n => n).ToList();
        Assert.True(hulls[0] >= 8, $"the greatest has {hulls[0]}"); 
        // measured on 2026-12-24 over twelve sagas, before and after the orders in battle: 1,561 hulls and 1,567, with the middle house anywhere from 2 to 8.
        // So the houses together are held to three hulls each, and the middle one to two
        Assert.True(hulls.Sum() >= 3 * hulls.Count, $"{hulls.Sum()} hulls among {hulls.Count} houses"); Assert.True(hulls[hulls.Count / 2] >= 2, "half of them have under two");
        Assert.True(w.Counter(NpcAi.QuarrelsKey) >= 2, "no neighbours fell out");
        Assert.True(Landed(w).Count(h => h.Treasury.Credits < 0) <= 2, "arming put houses in debt");
    }

    [Fact]
    public void A_house_beaten_at_war_builds_again()
    {
        var (w, t) = Begin("the_old_lion", 1); for (int y = 0; y < 3; y++) Year(t);
        var h = Landed(w).OrderByDescending(x => FleetSystem.StrengthOf(w, x.Id)).ThenBy(x => x.Id, StringComparer.Ordinal).Skip(1).First(); int was = FleetSystem.StrengthOf(w, h.Id);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == h.Id).ToList()) w.Fleets.Remove(f.Id);
        h.Treasury.Credits += 100; h.Treasury.Materials += 60; h.Treasury.Manpower += 40; h.Treasury.Helium3 += 20;
        for (int y = 0; y < 5; y++) Year(t);
        Assert.True(w.Counter(NpcAi.BeatenKey + h.Id) > 0, $"{h.Id} was not counted as beaten"); Assert.True(FleetSystem.StrengthOf(w, h.Id) >= 4, $"it had {was} and has {FleetSystem.StrengthOf(w, h.Id)}");
    }

    [Fact]
    public void The_navy_wanted_grows_with_worlds_and_with_war()
    {
        var (w, _) = Begin("the_old_lion", 1); var h = Landed(w).First(x => !w.EnemiesOf(x.Id).Any()); int peace = NpcAi.NavyWanted(w, h, Content.Titles);
        w.WorldCounters[NpcAi.BeatenKey + h.Id] = Math.Max(1, w.Turn); if (w.Turn < 1) w.Turn = 1;
        Assert.Equal(peace + NpcAi.WarHulls, NpcAi.NavyWanted(w, h, Content.Titles));
        Assert.True(peace >= NpcAi.FirstSquadron + NpcAi.HullsAWorld);
    }
}
