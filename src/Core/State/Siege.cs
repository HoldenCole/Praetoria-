namespace Praetoria.Core.State;

/// <summary>A holding under blockade by an enemy fleet (GDD §6). Conquest lands when the siege clock reaches the
/// holding's resistance; meanwhile the blockade halves its yield. Lifted the moment the sky is contested again.
/// The besieger chooses how to press it each year (docs/MILITARY.md, "Storm, starve or bribe"): starve it (the clock, and a chance
/// each year that it yields sooner), storm it, or buy its governor.</summary>
public sealed class Siege
{
    public string HoldingId { get; set; } = "";
    public string BesiegerId { get; set; } = "";
    public int Turns { get; set; }
    public int Required { get; set; }
    /// <summary>Somebody inside will open a gate to the next storm of the player's (Systems.Ruses).</summary>
    public bool Gate { get; set; }
    /// <summary>What the besieger has ordered for the turn of the year: "" or "starve" (the blockade), "storm", or "bribe". A storm or a
    /// bribe is tried once, at the next turn of the year, and the order goes back to the blockade.</summary>
    public string Way { get; set; } = "";
    /// <summary>Storms thrown back from its walls in this siege.</summary>
    public int StormsFailed { get; set; }
    /// <summary>The governor has been offered a purse and has not taken it: nobody will carry another offer in this siege.</summary>
    public bool BribeRefused { get; set; }
    /// <summary>The chance shown when the storm or the purse was ordered, and the hulls over the world then: the figure rolled at the turn
    /// of the year, so long as the hulls are the same (round 1, D-24: "shown at 56 in 100 and carried at 59"). 0 with no order.</summary>
    public int OrderedChance { get; set; }
    public int OrderedHulls { get; set; }
    /// <summary>The last storm of this siege: the year, the chance it was made at, the hulls that made it and those lost, and whether it
    /// carried, so the sums after it say what it left (round 1, D-25: "after the failed storm the text still said 10 hulls at readiness 80").</summary>
    public int LastStormTurn { get; set; }
    public int LastStormChance { get; set; }
    public int LastStormHulls { get; set; }
    public int LastStormLost { get; set; }
}
