namespace Praetoria.Core.State;

/// <summary>The empty country as the player's house knows it (Systems.UnlitSystem, docs/UNLIT.md): what it has seen of the wilds, the places there are to find in
/// them, the animals and where each was last heard, the ships that did not come home, and the voyage under way. Null on a map without it.</summary>
public sealed class Unlit
{
    /// <summary>The systems of the wilds no ship of the house has been to or beside, and that lie on no lit way: dark on its map until one has.</summary>
    public HashSet<string> Dark { get; set; } = new();
    public List<WildPlace> Places { get; set; } = new();
    public List<Herd> Herds { get; set; } = new();
    public List<LostShip> Lost { get; set; } = new();
    /// <summary>Names of ships not yet lost, in the order they will be.</summary>
    public List<string> Names { get; set; } = new();
    /// <summary>The lane nobody charted: its two ends, and whether it has been found and opened.</summary>
    public string BackA { get; set; } = ""; public string BackB { get; set; } = ""; public bool BackOpen { get; set; }
    public UnlitVoyage? Voyage { get; set; }
    /// <summary>The year's moment, by its flag, or "" for none; and the fleet it is of.</summary>
    public string Moment { get; set; } = ""; public string MomentFleet { get; set; } = "";
    /// <summary>The year a fleet of the house was last found by them, and the year they first went by one that was dark.</summary>
    public int Met { get; set; } public int Passed { get; set; }
}

/// <summary>One of the named places of the wilds: what it is, where, and the year the house found it (0 for not yet) and was told of it.</summary>
public sealed class WildPlace { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Says { get; set; } = ""; public string SystemId { get; set; } = ""; public int Found { get; set; } public bool Told { get; set; } }

/// <summary>A herd of the animals: where it is, how many, and where and when the house last heard it.</summary>
public sealed class Herd { public string Id { get; set; } = ""; public string SystemId { get; set; } = ""; public int Count { get; set; } = 1; public int Away { get; set; } public string HeardAt { get; set; } = ""; public int Heard { get; set; } }

public sealed class LostShip { public int Turn { get; set; } public string Name { get; set; } = ""; public bool Ours { get; set; } }

/// <summary>A fleet of the house in the Unlit: who commands it, when it went in, with how many hulls, and what it has aboard.</summary>
public sealed class UnlitVoyage { public string FleetId { get; set; } = ""; public string FleetName { get; set; } = ""; public string Captain { get; set; } = ""; public int Began { get; set; } public int Hulls { get; set; } public int Exotics { get; set; } public int Charted { get; set; } public bool Over { get; set; } }
