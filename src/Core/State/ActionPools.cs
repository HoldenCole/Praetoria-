namespace Praetoria.Core.State;

/// <summary>Canonical action-pool keys (GDD §9). Match the keys used in a Choice's cost map.</summary>
public static class Pool
{
    public const string Influence = "influence"; // plots, Senate maneuvers, favors
    public const string Treasury = "treasury";   // fleet orders, seizing a rank or the throne, some answers (never building or the market)
    /// <summary>What a treasury action buys, in a sentence, for the warnings that say the pool is full.</summary>
    public const string TreasuryBuys = "A treasury action pays for a fleet order (sending a fleet, intercepting, laying one up, an expedition beyond the Reach) or for seizing a rank or the throne by force; building and the market never spend one";
    public const string Agents = "agents";       // advisor attention / concurrent schemes
}

/// <summary>
/// A party's finite per-turn action economy (GDD §9: "unlimited interaction per turn; limited
/// resources to act with"). The player gets a generous set; NPC houses act on lighter, abstracted
/// budgets (GDD §3). Pools regenerate each turn — they are spend-down, not accumulating wealth
/// (that's the §17 resource economy, Milestone 4). Plain data, serialised with the World.
/// </summary>
public sealed class ActionPools
{
    public int Influence { get; set; }
    public int Treasury { get; set; }
    public int Agents { get; set; }

    public int InfluenceRegen { get; set; }
    public int TreasuryRegen { get; set; }
    public int AgentsRegen { get; set; }

    /// <summary>Soft cap so unspent pools don't snowball across idle turns.</summary>
    public int Cap { get; set; } = 6;

    public int Get(string pool) => pool switch
    {
        Pool.Influence => Influence,
        Pool.Treasury => Treasury,
        Pool.Agents => Agents,
        _ => 0
    };

    private void Set(string pool, int value)
    {
        switch (pool)
        {
            case Pool.Influence: Influence = value; break;
            case Pool.Treasury: Treasury = value; break;
            case Pool.Agents: Agents = value; break;
        }
    }

    /// <summary>What a cost is short by, in words, or null when it can be met: "needs 2 influence this year (1 left)". A refusal
    /// says the number wanted and the number in hand, not "no influence" (docs/PLAYTHROUGH.md, "Refusals that say the wrong thing").</summary>
    public string? Short(IReadOnlyDictionary<string, int> cost)
    {
        var lacks = cost.Where(kv => Get(kv.Key) < kv.Value).Select(kv => $"{kv.Value} {(kv.Key == Pool.Treasury ? "treasury action" + (kv.Value == 1 ? "" : "s") : kv.Key == Pool.Agents ? "agent" + (kv.Value == 1 ? "" : "s") : "influence")} this year ({Get(kv.Key)} left)").ToList();
        return lacks.Count == 0 ? null : "needs " + string.Join(" and ", lacks);
    }

    public bool CanAfford(IReadOnlyDictionary<string, int> cost)
    {
        foreach (var kv in cost)
            if (Get(kv.Key) < kv.Value) return false;
        return true;
    }

    public void Spend(IReadOnlyDictionary<string, int> cost)
    {
        foreach (var kv in cost)
            Set(kv.Key, Math.Max(0, Get(kv.Key) - kv.Value));
    }

    /// <summary>Top up each pool by its regen, clamped to <see cref="Cap"/>. Called each turn.</summary>
    public void Regenerate()
    {
        Influence = Math.Min(Cap, Influence + InfluenceRegen);
        Treasury = Math.Min(Cap, Treasury + TreasuryRegen);
        Agents = Math.Min(Cap, Agents + AgentsRegen);
    }

    /// <summary>A pool's refill a year.</summary>
    public int RegenOf(string pool) => pool switch
    {
        Pool.Influence => InfluenceRegen,
        Pool.Treasury => TreasuryRegen,
        Pool.Agents => AgentsRegen,
        _ => 0
    };

    /// <summary>What a pool will hold when the next year begins if nothing more is spent: its refill added and held to the cap, as
    /// <see cref="Regenerate"/> does it (a pool over the cap, from a duty's reward, comes back down to it).</summary>
    public int NextYear(string pool) => Math.Min(Cap, Get(pool) + RegenOf(pool));

    /// <summary>A pool's refill in words, for the top bar beside the figure and in its tooltip (the persona loop, G-05): "+2 next year,
    /// to 6"; "full: stays at 6 next year" when the cap takes the whole refill; "−1 next year, back to the cap of 6" when a reward put it
    /// over the cap. The figure is <see cref="NextYear"/> less what it holds now, so the bar and the tooltip cannot disagree.</summary>
    public string RefillSays(string pool)
    {
        int now = Get(pool), next = NextYear(pool), by = next - now;
        if (by > 0) return $"+{by} next year, to {next}";
        if (by < 0) return $"−{-by} next year, back to the cap of {next}";
        return now >= Cap ? $"full: stays at {next} next year" : $"nothing comes back next year: stays at {next}";
    }

    /// <summary>How much of next year's refill is lost to the cap if nothing more is spent this year.</summary>
    public int LostAtRefill(string pool) => Math.Max(0, Math.Min(RegenOf(pool), Get(pool) + RegenOf(pool) - Cap));

    /// <summary>A pool that is full, or so near it that next year's refill would be lost in part, said in a line ("Influence is full:
    /// next year's refill is lost"); null otherwise (docs/QOL_PLAYTEST.md, item 6). The pools' tooltips and End Year's say it.</summary>
    public string? FullLine(string pool)
    {
        int lost = LostAtRefill(pool); if (lost <= 0) return null;
        var (name, are) = pool switch { Pool.Treasury => ("Treasury actions", "are"), Pool.Agents => ("Agents", "are"), _ => ("Influence", "is") };
        // and what one buys, said with the warning wherever it is read (round 4, the dynast, D8: "Actions 6" full for 33 years, warned of
        // every year, and no screen that said what an action buys)
        return (Get(pool) >= Cap ? $"{name} {are} full: next year's refill is lost"
            : $"{name} {are} nearly full: {lost} of next year's refill of {RegenOf(pool)} is lost unless {(pool == Pool.Influence ? "some is" : "some are")} spent")
            + (pool == Pool.Treasury ? ". " + Pool.TreasuryBuys : "");
    }

    /// <summary>The <see cref="FullLine"/> of every pool that has one, influence first. Treasury actions are left out when nothing the
    /// party has could spend one (<paramref name="treasuryOfUse"/> false): they pay for fleet orders and the seizing of a rank or the
    /// throne, never for building or the market, so a house without a fleet is not warned each year of a refill it could not have used
    /// (docs/PERSONA_PLAYTEST.md B1).</summary>
    public List<string> FullLines(bool treasuryOfUse = true) =>
        new[] { Pool.Influence, Pool.Treasury, Pool.Agents }.Where(p => treasuryOfUse || p != Pool.Treasury).Select(FullLine).OfType<string>().ToList();

    public ActionPools Clone() => new()
    {
        Influence = Influence, Treasury = Treasury, Agents = Agents,
        InfluenceRegen = InfluenceRegen, TreasuryRegen = TreasuryRegen, AgentsRegen = AgentsRegen,
        Cap = Cap
    };

    /// <summary>A player-scale budget.</summary>
    public static ActionPools ForPlayer() => new()
    {
        Influence = 2, Treasury = 2, Agents = 2,
        InfluenceRegen = 2, TreasuryRegen = 2, AgentsRegen = 2
    };

    /// <summary>A lean, abstracted budget for an NPC house (GDD §3). One Treasury point a turn lets a rival
    /// house issue a fleet order (GDD §9 "fleet orders" spend Treasury) without matching the player's reach.</summary>
    public static ActionPools ForNpc() => new()
    {
        Influence = 2, Treasury = 1, Agents = 1,
        InfluenceRegen = 2, TreasuryRegen = 1, AgentsRegen = 1
    };
}
