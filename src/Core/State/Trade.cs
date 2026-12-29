using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>Works opened to bring up more of a good while it was dear, and the year they begin to bring it up (docs/BOOMS.md).</summary>
public sealed class WorksOrder
{
    public int Due { get; set; }
    public double Units { get; set; }
}

/// <summary>
/// A rush (docs/BOOMS.md): money going into new diggings for a good that has stood dear. A share in it is worth <see cref="Worth"/>, 1 when it began, and
/// climbs while the good stays dear; when the new works bring the price down, or the fools run out, it ends, and one that had gone too far breaks.
/// </summary>
public sealed class Rush
{
    public string Id { get; set; } = "";
    public string Good { get; set; } = "";
    /// <summary>Where the diggings are.</summary>
    public string SystemId { get; set; } = "";
    /// <summary>The house that began it and has the most in it.</summary>
    public string LeaderId { get; set; } = "";
    public int Started { get; set; }
    public double Worth { get; set; } = 1;
    /// <summary>What a share was worth each year, from its first.</summary>
    public List<double> History { get; set; } = new();
    /// <summary>What each house holds, in shares of 100 credits as they stood when it began.</summary>
    public Dictionary<string, double> Shares { get; set; } = new();
    /// <summary>What each house has put in, in single credits, for its own reckoning.</summary>
    public Dictionary<string, int> Paid { get; set; } = new();
    /// <summary>The year it ended (0: it runs yet), and whether it broke.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Ended { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Broke { get; set; }
    /// <summary>What it stood at in the year it ended, before it did.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Peak { get; set; }
    /// <summary>The house it ruined, if it did.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? RuinedId { get; set; }
    [JsonIgnore] public bool Runs => Ended == 0;
}

/// <summary>Goods on the lanes from a region where they are cheap to one where they are dear (docs/REGIONS_TRADE.md).</summary>
public sealed class Convoy
{
    public string Id { get; set; } = "";
    public string HouseId { get; set; } = "";
    public string Good { get; set; } = "";
    public int Units { get; set; }
    public string FromRegion { get; set; } = "";
    public string ToRegion { get; set; } = "";
    /// <summary>Every system it passes, first to last.</summary>
    public List<string> Path { get; set; } = new();
    public int Sent { get; set; }
    public int Due { get; set; }
    /// <summary>Bought abroad and coming home to the house's stores; otherwise it is sold where it lands.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Home { get; set; }
    /// <summary>What it cost, in single credits, for one bought abroad.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Paid { get; set; }
}
