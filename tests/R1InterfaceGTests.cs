using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 1, area G (interface and layout): what the engine says for the screens to show. The top bar's pools
/// say next year's refill beside each figure and in its tooltip from one sum (<see cref="ActionPools.NextYear"/>,
/// <see cref="ActionPools.RefillSays"/>), so the two cannot disagree; the shipyard says what a class lacks once (<see cref="YardBerth.Why"/>).</summary>
public class R1InterfaceGTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    [Fact]
    public void NextYear_IsTheRefillHeldToTheCap_AsRegenerateDoesIt()
    {
        foreach (var (now, regen, cap) in new[] { (2, 2, 6), (5, 2, 6), (6, 2, 6), (8, 2, 6), (0, 0, 6), (3, 0, 6) })
        {
            var p = new ActionPools { Influence = now, InfluenceRegen = regen, Treasury = now, TreasuryRegen = regen, Agents = now, AgentsRegen = regen, Cap = cap };
            int said = p.NextYear(Pool.Influence);
            p.Regenerate();
            Assert.Equal(p.Influence, said);
            Assert.Equal(p.Treasury, said);
        }
    }

    [Fact]
    public void RefillSays_TheSameFigureTheBarShows_InEveryCase()
    {
        var p = new ActionPools { Influence = 2, InfluenceRegen = 2, Treasury = 5, TreasuryRegen = 2, Agents = 6, AgentsRegen = 1, Cap = 6 };
        Assert.Equal("+2 next year, to 4", p.RefillSays(Pool.Influence));
        Assert.Equal("+1 next year, to 6", p.RefillSays(Pool.Treasury));          // the cap takes the rest
        Assert.Equal("full: stays at 6 next year", p.RefillSays(Pool.Agents));
        p.Influence = 8;                                                          // a duty's reward put it over the cap
        Assert.Equal("−2 next year, back to the cap of 6", p.RefillSays(Pool.Influence));
        p.Treasury = 3; p.TreasuryRegen = 0;
        Assert.Equal("nothing comes back next year: stays at 3", p.RefillSays(Pool.Treasury));
        foreach (var pool in new[] { Pool.Influence, Pool.Treasury, Pool.Agents })
        {
            int by = p.NextYear(pool) - p.Get(pool);
            string s = p.RefillSays(pool);
            if (by > 0) Assert.StartsWith("+" + by + " ", s);
            else if (by < 0) Assert.StartsWith("−" + -by + " ", s);
            Assert.DoesNotContain("-", s);                                        // the true minus, never a hyphen
        }
    }

    [Fact]
    public void ABerth_SaysEveryNeedItLacksOnce_OrTheOrdersOwnRefusal()
    {
        Assert.Null(new YardBerth("frigate", null, 3).Why);
        Assert.Equal("needs the rank of Legate and a shipyard world", new YardBerth("carrier", "the rank of Legate is needed", 0, "the rank of Legate and a shipyard world").Why);
        Assert.Equal("the treasury cannot pay for it", new YardBerth("frigate", "the treasury cannot pay for it", 0).Why);

        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "academy_crucible"), 1);
        var ctx = new CommandContext(w, TestContent.Rng());
        var view = Shipyard.Of(w, Content, ctx);
        foreach (var y in view.Yards)
            foreach (var b in y.Berths)
            {
                var cls = view.Class(b.ClassId)!;
                // what a berth lacks is part of what its class needs, in the class's own words and order, and is said once
                if (b.Unmet.Length > 0)
                {
                    foreach (var part in b.Unmet.Split(" and ")) Assert.Contains(part, cls.Needs);
                    Assert.NotNull(b.Refusal);
                    Assert.Equal("needs " + b.Unmet, b.Why);
                }
                if (b.Refusal == null) Assert.Null(b.Why);
                else if (b.Unmet.Length == 0) Assert.Equal(b.Refusal, b.Why);
                if (cls.Needs.Length == 0) Assert.Equal("", b.Unmet);
            }
    }
}
