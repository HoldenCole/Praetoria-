namespace Praetoria.Core.State;

/// <summary>A ruling of the courts that touched the player's house (docs/PLAYTHROUGH.md 12): who ruled, for whom, against whom,
/// over what, and what was paid. The last forty are kept on the world.</summary>
public sealed class JudgmentRecord
{
    public int Turn { get; set; }
    /// <summary>The praetor's name, or "" when the houses settled it themselves.</summary>
    public string Judge { get; set; } = "";
    public string WinnerId { get; set; } = "";
    public string LoserId { get; set; } = "";
    /// <summary>What was paid.</summary>
    public int Sum { get; set; }
    /// <summary>What the court set, the terms asked or the fine: more than <see cref="Sum"/> when the payer's treasury held less (persona
    /// playtest E1: "paid 0 credits" under "has paid what the court set"). 0 on a ruling kept before this was written down.</summary>
    public int Set { get; set; }
    /// <summary>What was owed: <see cref="Set"/>, or <see cref="Sum"/> on a ruling kept before the sum set was written down.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Owed => Math.Max(Set, Sum);
    public string Matter { get; set; } = "";
    public string How { get; set; } = "";
    /// <summary>"suit" between two houses, or "charge" against one who sat in office.</summary>
    public string Kind { get; set; } = "suit";
    /// <summary>What turned on a suit when it was decided, after any counter-suit had doubled it; 0 for a charge, or a ruling kept before
    /// this was written down (persona playtest round 1, H-15: "I had doubled it to 1,000, and the verdict speaks of 500").</summary>
    public int Stake { get; set; }
    /// <summary>The house that brought the suit, so the case is named plaintiff first (persona playtest, round 2, D-22: "Thalen's suit against
    /// me, called House Corvan against House Thalen"); "" for a charge, or a ruling kept before this was written down.</summary>
    public string PlaintiffId { get; set; } = "";
    /// <summary>Who of the player's house pleaded the suit, or "" for nobody (persona playtest, round 3: "Your advocate gathers up the
    /// papers" when the head had pleaded it in person).</summary>
    public string Pleader { get; set; } = "";
    /// <summary>The year a justice overturned the ruling on appeal, or 0 (persona round 3, politics 19: the record "with no note it was
    /// overturned and repaid").</summary>
    public int Overturned { get; set; }
    /// <summary>What was paid back when it was overturned, in the books' hundreds.</summary>
    public int Repaid { get; set; }
}
