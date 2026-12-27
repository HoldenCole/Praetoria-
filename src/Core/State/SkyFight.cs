using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>A battle between fleets as it is fought (docs/MILITARY.md, "The fleet in hand"): every ship on a field of open space, each turning, closing, firing, burning and being boarded, all of it
/// at once. It is drawn up from a joined battle and settled back into it (Systems.FleetSystem.Fight); it knows nothing of a saga itself. Distances are such that a corvette is ten long
/// and a battleship twenty-four; time is in seconds. The side that attacks (0) comes from the left.</summary>
public sealed class SkyFight
{
    public string Id { get; set; } = "";
    public ulong Seed { get; set; }
    public string Place { get; set; } = "";
    /// <summary>"giant" (haze: nobody can shoot far), "belt" (rocks to go round, that stop fire) or "" (open space).</summary>
    public string Ground { get; set; } = "";
    /// <summary>The class of the world it is fought over, for the picture.</summary>
    public string Planet { get; set; } = "";
    /// <summary>The side the player commands; −1 for neither.</summary>
    public int Player { get; set; } = -1;
    public SkySide[] Sides { get; set; } = { new(), new() };
    public List<SkyShip> Ships { get; set; } = new();
    public List<SkyRock> Rocks { get; set; } = new();
    /// <summary>What is on its way: torpedoes, and the craft of the carriers.</summary>
    public List<SkyShot> Shots { get; set; } = new();
    public List<SkyEvent> Events { get; set; } = new();
    public double Time { get; set; }
    /// <summary>The attacker's chance before the first shot, in a hundred.</summary>
    public int Chance { get; set; } = 50;
    public int Winner { get; set; } = -1;
    /// <summary>How it ended: "will" (a side gave way), "none" (it had no ship left), "off" (it broke off when it was told to), "time" (neither would give way, and the holder kept the field, or whoever had done the more harm).</summary>
    public string Ended { get; set; } = "";
    [JsonIgnore] public bool Over => Winner >= 0;
    private Dictionary<string, SkyShip>? _by;
    public SkyShip? Of(string? id) { if (id == null) return null; _by ??= Ships.ToDictionary(s => s.Id); return _by.GetValueOrDefault(id); }
}

public sealed class SkySide
{
    public string Name { get; set; } = "";
    public string Colour { get; set; } = "#888888";
    /// <summary>Who leads it, "" where its captains fight it without anybody over them.</summary>
    public string Captain { get; set; } = "";
    public string Sex { get; set; } = "";
    public int Age { get; set; } = 45;
    public int Tactics { get; set; }
    public bool Bold { get; set; }
    /// <summary>The ship the commander is aboard, "" for none; and what became of them: "killed", "hit" or "taken".</summary>
    public string Flag { get; set; } = "";
    public string Fate { get; set; } = "";
    /// <summary>The flagship that went down with the commander getting off her unhurt, the last of them; "" for none.</summary>
    public string Left { get; set; } = "";
    public double Will { get; set; } = 100;
    /// <summary>How good the commander is with a blade, and what is left of them: for the boardings they lead themselves (Systems.SkyDuel).</summary>
    public int Hand { get; set; } = 8;
    public double Blood { get; set; } = 100;
    /// <summary>How hard they are to beat: what makes the odds the staff's own (SkySystem.Hearten).</summary>
    public double Heart { get; set; } = 1;
    /// <summary>What it weighed before a shot was fired: its own ships, without its friends'.</summary>
    public double Weight { get; set; }
    /// <summary>Spreads of torpedoes and boarding parties it has left.</summary>
    public int Spreads { get; set; }
    public int Parties { get; set; }
    /// <summary>It is breaking off: everybody makes for home. The time it was told to.</summary>
    public double Off { get; set; } = -1;
    /// <summary>Their signal book is open on its bridge: it sees what the other side has been told to do. And the time until which this side goes at whatever is in front of it, having been led on.</summary>
    public bool Book { get; set; }
    public double Lured { get; set; }
    [JsonIgnore] public SkyMind? Mind { get; set; }
}

public readonly record struct SkyPoint(double X, double Y)
{
    public double To(SkyPoint q) => Math.Sqrt((X - q.X) * (X - q.X) + (Y - q.Y) * (Y - q.Y));
}

public sealed class SkyShip
{
    public string Id { get; set; } = "";
    public int Side { get; set; }
    /// <summary>Its place in its side's line (<see cref="BattleSide.Worth"/>); −1 for a friend's ship, which fights and is not lost here.</summary>
    public int No { get; set; } = -1;
    public string Class { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>What it weighs in the fight: what it strikes with, and what it takes to sink it.</summary>
    public double Worth { get; set; } = 1;
    public double X { get; set; }
    public double Y { get; set; }
    public double Face { get; set; }
    public double Speed { get; set; }
    /// <summary>What is left of its hull, from 1 to nothing; and how fiercely it burns.</summary>
    public double Hull { get; set; } = 1;
    public double Fire { get; set; }
    public List<SkyPoint> Path { get; set; } = new();
    /// <summary>The enemy it has been told to go for, and whether it is to board it.</summary>
    public string? Target { get; set; }
    public bool Board { get; set; }
    /// <summary>It was told to leave the battle, and is making for its own edge of the field.</summary>
    public bool Home { get; set; }
    public string? Firing { get; set; }
    public double Reload { get; set; }
    /// <summary>The ship it is alongside of, and how the fight on the decks goes: 0 the boarders are thrown back, 1 the ship is theirs.</summary>
    public string? Held { get; set; }
    public bool Boarding { get; set; }
    public double Decks { get; set; }
    /// <summary>How long since it was hit, and how badly it has lately been raked from behind.</summary>
    public double Calm { get; set; } = 99;
    public double Raked { get; set; }
    public bool Sunk { get; set; }
    public bool Taken { get; set; }
    /// <summary>It has left the field.</summary>
    public bool Away { get; set; }
    /// <summary>What it has done today.</summary>
    public int Kills { get; set; }
    public double Harm { get; set; }
    [JsonIgnore] public bool Friend => No < 0;
    [JsonIgnore] public bool Fights => !Sunk && !Taken && !Away;
    [JsonIgnore] public SkyPoint At => new(X, Y);
    /// <summary>It passed its enemy, and is coming round again: until when.</summary>
    [JsonIgnore] public double Wide { get; set; }
}

public readonly record struct SkyRock(double X, double Y, double R);

/// <summary>A torpedo, or a flight of craft from a carrier.</summary>
public sealed class SkyShot
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "torpedo";
    public int Side { get; set; }
    public string From { get; set; } = "";
    public string Target { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Face { get; set; }
    public double Left { get; set; }
    public double Harm { get; set; }
}

/// <summary>Something that happened: "sunk", "taken", "repelled", "grapple", "rake", "fire", "flag" (a commander struck down), "off", "gone" (a ship got away), "spread", "blast" (torpedoes went home), "shot" (they were shot down), "led" (the player's commander fought on the decks; Count, 1 for won).</summary>
public sealed record SkyEvent(double Time, string What, int Side, string Ship = "", string By = "", double X = 0, double Y = 0, int Count = 0);

/// <summary>What a commander who is not the player means to do, kept between one thought and the next.</summary>
public sealed class SkyMind
{
    public double Next { get; set; }
    public int Wing { get; set; }
    public HashSet<string> Round { get; } = new();
}
