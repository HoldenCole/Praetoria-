using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>A war by itself (docs/CONQUEST.md): a small map of worlds and lanes, two sides, a season a turn. Each world is won twice, first the sky and then the ground.
/// It has its own save and knows nothing of a saga. Everybody and everything in it is carried from one battle to the next.</summary>
public sealed class ConquestWar
{
    /// <summary>The written war it is (content/conquest).</summary>
    public string Id { get; set; } = "";
    public ulong Seed { get; set; }
    /// <summary>The side the player has: 0 or 1. −1 when nobody plays.</summary>
    public int Player { get; set; }
    /// <summary>The season, from 1, and whose turn it is in it.</summary>
    public int Season { get; set; } = 1;
    public int Turn { get; set; }
    /// <summary>The side whose turn it is has made its move.</summary>
    public bool Moved { get; set; }
    public List<WarWorld> Worlds { get; set; } = new();
    public List<WarFleet> Fleets { get; set; } = new();
    public List<WarPerson> People { get; set; } = new();
    public WarSide[] Sides { get; set; } = { new(), new() };
    /// <summary>The fight that waits to be fought, or null.</summary>
    public WarFight? Fight { get; set; }
    public List<WarEntry> Log { get; set; } = new();
    /// <summary>Counts every draw, so that a war reloaded goes on as it would have.</summary>
    public int Draws { get; set; }
    public int Winner { get; set; } = -1;
    /// <summary>"seat" (the other side's seat fell), "worlds" (held enough of them at the end) or "time" (kept them from it).</summary>
    public string Ended { get; set; } = "";
    [JsonIgnore] public bool Over => Winner >= 0;
    public WarWorld World(string id) => Worlds.First(w => w.Id == id);
    public WarFleet? Fleet(string id) => Fleets.FirstOrDefault(f => f.Id == id);
    public WarFleet? FleetAt(string world, int side) => Fleets.FirstOrDefault(f => f.Side == side && f.At == world);
    public WarPerson? Person(string id) => People.FirstOrDefault(p => p.Id == id);
    public int Held(int side) => Worlds.Count(w => w.Owner == side);
}

public sealed class WarSide
{
    public int Supply { get; set; }
    /// <summary>Advantages bought and not yet used: "torpedoes", "boarders", "surgeons", "strike".</summary>
    public List<string> Edges { get; set; } = new();
    /// <summary>How many of the written names have been given out.</summary>
    public int Ships { get; set; }
    public int Companies { get; set; }
}

public sealed class WarWorld
{
    public string Id { get; set; } = "";
    /// <summary>Whose it is: 0, 1, or −1 for nobody's.</summary>
    public int Owner { get; set; } = -1;
    /// <summary>The companies on the ground.</summary>
    public List<WarCompany> Garrison { get; set; } = new();
    /// <summary>Who leads the ground there when it is attacked, "" for nobody in particular.</summary>
    public string Warden { get; set; } = "";
    /// <summary>The season it was last taken in, 0 for never.</summary>
    public int Taken { get; set; }
}

public sealed class WarFleet
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Side { get; set; }
    /// <summary>The world it lies at, "" while it has no ship: it can be raised again at the seat.</summary>
    public string At { get; set; } = "";
    public string Came { get; set; } = "";
    public string Admiral { get; set; } = "";
    public string Captain { get; set; } = "";
    public List<WarShip> Ships { get; set; } = new();
    public List<WarCompany> Companies { get; set; } = new();
    /// <summary>0 to 100: what battles and a lane cut behind it take from the crews, and rest at home gives back.</summary>
    public int Ready { get; set; } = 100;
    public int Veterans { get; set; }
    public bool Sailed { get; set; }
}

public sealed class WarShip
{
    public string Class { get; set; } = "frigate";
    public string Name { get; set; } = "";
    public int Fights { get; set; }
}

public sealed class WarCompany
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "line";
    public int Men { get; set; } = 100;
    public int Fights { get; set; }
    public int Won { get; set; }
    /// <summary>Enemy companies it has broken, in all its battles.</summary>
    public int Broke { get; set; }
    /// <summary>What it did, a line each, oldest first.</summary>
    public List<string> Deeds { get; set; } = new();
    /// <summary>The world it is named for, once it has broken three companies: "" until then.</summary>
    public string Honour { get; set; } = "";
    /// <summary>0 raw, 1 seasoned, 2 old soldiers.</summary>
    [JsonIgnore] public int Grade => Won >= 3 ? 2 : Won >= 1 ? 1 : 0;
}

public sealed class WarPerson
{
    public string Id { get; set; } = "";
    public int Side { get; set; }
    /// <summary>"admiral", "captain" or "warden" (who leads the ground where no fleet is).</summary>
    public string Role { get; set; } = "captain";
    /// <summary>Tactics now: a point more for every two battles won.</summary>
    public int Tactics { get; set; }
    public int Won { get; set; }
    public int Lost { get; set; }
    /// <summary>The season they are fit again, 0 for fit.</summary>
    public int Until { get; set; }
    /// <summary>"", "killed" or "taken".</summary>
    public string Fate { get; set; } = "";
    /// <summary>Those of the other side it has fought: where the last time was, and whether it won.</summary>
    public Dictionary<string, WarMeeting> Met { get; set; } = new();
    public List<string> Deeds { get; set; } = new();
}

/// <summary>The last time two commanders met: where, and whether this one had the better of it.</summary>
public sealed record WarMeeting(string Place, bool Won);

/// <summary>A fight that waits: "sky" (two fleets at one world), "land" (the sky is won: land, or hold off?) or "ground".</summary>
public sealed class WarFight
{
    public string Stage { get; set; } = "sky";
    public string World { get; set; } = "";
    /// <summary>The side that came.</summary>
    public int By { get; set; }
    public string Fleet { get; set; } = "";
    public string Other { get; set; } = "";
    public ulong Seed { get; set; }
    /// <summary>The attacker's chance, in a hundred, as the staff has it.</summary>
    public int Chance { get; set; }
    /// <summary>Who leads each side on the ground, "" for nobody known.</summary>
    public string[] Leads { get; set; } = { "", "" };
}

/// <summary>Something that happened in the war. Kind: "season", "move", "took", "sky", "ground", "held", "rule", "person", "company", "end". Good: the side it was good for, −1 for neither.</summary>
public sealed record WarEntry(int Season, string Kind, string Text, string World = "", int Good = -1);
