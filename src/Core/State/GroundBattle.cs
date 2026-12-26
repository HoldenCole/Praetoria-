using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>A battle for a world, on the ground (docs/GROUND.md): two sides of companies on open ground, each going wherever it is told, all of it happening at
/// once. Distances are the painting's own (a house is a dozen across, the field some three hundred); time is in seconds. It knows nothing of a saga.</summary>
public sealed class GroundBattle
{
    public const int Attack = 0, Defend = 1;
    public string Id { get; set; } = "";
    public ulong Seed { get; set; }
    public string World { get; set; } = "";
    /// <summary>The kind of world: "forge", "farm", "ice" or "city". It is the ground fought over, and bends the rules a little.</summary>
    public string Kind { get; set; } = "city";
    /// <summary>The side the player commands.</summary>
    public int Player { get; set; }
    /// <summary>The player's captain has called the other out, once today (Systems.GroundDuel).</summary>
    public bool Called { get; set; }
    public GroundSide[] Sides { get; set; } = { new(), new() };
    public List<GroundCompany> Companies { get; set; } = new();
    public double Time { get; set; }
    /// <summary>What is in the air: shells, and the one strike from the sky.</summary>
    public List<GroundShell> Shells { get; set; } = new();
    /// <summary>All that has happened worth telling, in order.</summary>
    public List<GroundEvent> Events { get; set; } = new();
    /// <summary>How long the attacker has stood at the gate with nobody to stop them.</summary>
    public double AtGate { get; set; }
    /// <summary>The attacker's chance before the first shot, in a hundred.</summary>
    public int Chance { get; set; } = 50;
    /// <summary>−1 while it is fought; then the side that won.</summary>
    public int Winner { get; set; } = -1;
    /// <summary>How it ended: "will" (a side gave way), "dark" (night came and the defender still held), "citadel" (the attacker stood at the gate).</summary>
    public string Ended { get; set; } = "";
    [JsonIgnore] public bool Over => Winner >= 0;
    /// <summary>The ground it is fought over.</summary>
    [JsonIgnore] public Praetoria.Core.Systems.GroundField Field { get; set; } = null!;
    public GroundCompany? Of(string id) => Companies.FirstOrDefault(c => c.Id == id);
}

public sealed class GroundSide
{
    public string Name { get; set; } = "";
    public string Colour { get; set; } = "#888888";
    public string Captain { get; set; } = "";
    public string Sex { get; set; } = "";
    public int Age { get; set; } = 40;
    /// <summary>The captain's tactics, 0 to 10.</summary>
    public int Tactics { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public List<GroundPoint> Path { get; set; } = new();
    public bool Fallen { get; set; }
    /// <summary>What became of a captain struck down: "killed", "hit" or "taken".</summary>
    public string Fate { get; set; } = "";
    /// <summary>Taken by giving up the blade to the other captain, between the lines, and not caught alone.</summary>
    public bool Yielded { get; set; }
    /// <summary>How hard they are to frighten: 1 as a rule, less for people with a wall or a home behind them, more for the many against the few.</summary>
    public double Heart { get; set; } = 1;
    public double Will { get; set; } = 100;
    /// <summary>How good the captain is with a blade (Systems.GroundDuel).</summary>
    public int Hand { get; set; } = 8;
    /// <summary>The side holds the sky and has not yet used its one strike from it.</summary>
    public bool SkyStrike { get; set; }
    /// <summary>What the captain means to do, when it is not the player: kept between one thought and the next.</summary>
    [JsonIgnore] public GroundIntent? Mind { get; set; }
}

public readonly record struct GroundPoint(double X, double Y)
{
    public double To(GroundPoint q) => Math.Sqrt((X - q.X) * (X - q.X) + (Y - q.Y) * (Y - q.Y));
}

public sealed class GroundCompany
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"line" (stands and shoots), "assault" (quick, and deadly close to) or "guns" (far-reaching, slow, helpless close to).</summary>
    public string Kind { get; set; } = "line";
    public int Side { get; set; }
    /// <summary>Men still fighting, of a hundred.</summary>
    public double Men { get; set; } = 100;
    /// <summary>Men they came with, and what they have been through: 0 raw, 1 seasoned, 2 old soldiers (docs/CONQUEST.md).</summary>
    public double Began { get; set; } = 100;
    public int Grade { get; set; }
    /// <summary>How much more they will bear, of a hundred. At nothing they run.</summary>
    public double Spirit { get; set; } = 100;
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>The way they face, in radians, 0 to the right of the field and a quarter turn up it.</summary>
    public double Face { get; set; }
    /// <summary>The way they have been told to go, and the enemy they have been told to go for.</summary>
    public List<GroundPoint> Path { get; set; } = new();
    public string? Target { get; set; }
    /// <summary>The enemy they are firing on now.</summary>
    public string? Firing { get; set; }
    /// <summary>They have broken and are running. Lost: they will not be back.</summary>
    public bool Broken { get; set; }
    public bool Lost { get; set; }
    /// <summary>They have left the field.</summary>
    public bool Off { get; set; }
    public int Breaks { get; set; }
    /// <summary>Enemy companies that broke under their fire.</summary>
    public int Won { get; set; }
    /// <summary>Seconds they have stood still, and since anybody was hit.</summary>
    public double Still { get; set; }
    public double Calm { get; set; } = 99;
    /// <summary>Seconds until the guns can fire again.</summary>
    public double Reload { get; set; }
    /// <summary>The share of what hits them that comes from the side or behind, lately: 0 to 1.</summary>
    public double Flanked { get; set; }
    public bool Moving { get; set; }
    [JsonIgnore] public bool Fights => !Broken && !Lost && !Off && Men >= 1;
    [JsonIgnore] public GroundPoint At => new(X, Y);
}

public sealed class GroundShell
{
    public int Side { get; set; }
    public string From { get; set; } = "";
    public double X0 { get; set; }
    public double Y0 { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>When it was fired and when it lands.</summary>
    public double Fired { get; set; }
    public double Lands { get; set; }
    public bool Sky { get; set; }
}

/// <summary>Something that happened: "broke" (a company ran; By, who did it), "lost" (it will not be back), "rally", "flank" (caught from the side), "captain" (struck down),
/// "sky" (the strike landed; Men, how many fell), "gate" (the attacker has reached it), "off" (they were thrown back from it), "shy" (a captain was called out, and would not come).</summary>
public sealed record GroundEvent(double Time, string What, int Side, string Company = "", string By = "", double X = 0, double Y = 0, int Men = 0);

/// <summary>What a captain who is not the player has in mind.</summary>
public sealed class GroundIntent
{
    public double Next { get; set; }
    public bool Gone { get; set; }
    public GroundPoint Stage { get; set; }
    public HashSet<string> Main { get; } = new();
    public Dictionary<string, GroundPoint> Station { get; } = new();
    public HashSet<string> Resting { get; } = new();
}
