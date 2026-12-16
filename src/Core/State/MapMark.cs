namespace Praetoria.Core.State;

/// <summary>A thing that happened at one place on the map in the year that ended (docs/GALAXY.md, "The year played back"): a battle,
/// a world taken, a siege laid, a rising, a raid, a colony founded, a great work raised. The map plays the year back from these and the
/// fleets' tracks (<see cref="Fleet.Track"/>), and leaves each mark standing where it happened until the next year turns. Cleared as each
/// year turns; nothing in the engine reads them.</summary>
public sealed class MapMark
{
    /// <summary>battle, taken, siege, rising, raid, colony, work, broke_away.</summary>
    public string Kind { get; set; } = "";
    public string SystemId { get; set; } = "";
    /// <summary>When in the year, in half-months from 0 (the year's first day) to 24 (its turn).</summary>
    public int Half { get; set; } = 24;
    /// <summary>The house that did it (the victor, the taker, the besieger, the founder), or "".</summary>
    public string HouseId { get; set; } = "";
    /// <summary>The house it was done to, or "".</summary>
    public string OtherId { get; set; } = "";
    /// <summary>One line, as the map's note on it says it.</summary>
    public string Text { get; set; } = "";
}

/// <summary>One step of a fleet's way through the year: the system it lay in or came to, and the half-month (0 to 24) it came there.</summary>
public sealed class TrackStep
{
    public string SystemId { get; set; } = "";
    public int Half { get; set; }
}
