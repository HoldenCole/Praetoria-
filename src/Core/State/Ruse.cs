namespace Praetoria.Core.State;

/// <summary>A ruse of war (docs/MILITARY.md, "Ruses of war"): a trick the player's house has laid against one it is at war with. It is laid in one year, is ready in the next if nobody finds it out,
/// and then waits for the player to say when. It is sprung once.</summary>
public sealed class Ruse
{
    public string Id { get; set; } = "";
    /// <summary>What it is: a key of content/war/ruses.json (Systems.Ruses has them all).</summary>
    public string Kind { get; set; } = "";
    public string FoeId { get; set; } = "";
    /// <summary>What it is laid against: a world, a fleet or a free company, by the kind; "" where the whole of the enemy's house is.</summary>
    public string TargetId { get; set; } = "";
    /// <summary>The house that is to be blamed for it, where the ruse is to have another blamed.</summary>
    public string BlameId { get; set; } = "";
    /// <summary>Who of the house was sent to see to it, or "" for a hired hand.</summary>
    public string LeadId { get; set; } = "";
    public int Since { get; set; }
    /// <summary>It is in place, since this year (0: it is still being laid).</summary>
    public int Ready { get; set; }
    /// <summary>What the one who went has made of it since: added to the chance that it works, and to the chance that it is traced.</summary>
    public int Works { get; set; }
    public int Traced { get; set; }
    /// <summary>Once it is sprung or has come to nothing: the year, how it ended ("worked", "failed", "found", "dropped"), whether it was traced to the house, and what came of it, a line each.</summary>
    public int Over { get; set; }
    public string End { get; set; } = "";
    public bool Known { get; set; }
    public string Where { get; set; } = "";
    public List<string> Told { get; set; } = new();
}
