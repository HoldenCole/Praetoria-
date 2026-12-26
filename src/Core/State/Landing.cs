using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>A storm of a besieged world, drawn up and not yet fought (docs/GROUND.md, "A landing in the war"). It stands in <see cref="World.Landings"/> through the year for the player to
/// lead by hand, on either side of it; left alone, those named to lead it fight it as the year ends.</summary>
public sealed class Landing
{
    public string Id { get; set; } = "";
    public int Turn { get; set; }
    public string HoldingId { get; set; } = "";
    public string Place { get; set; } = "";
    public string BesiegerId { get; set; } = "";
    public string HolderId { get; set; } = "";
    /// <summary>The house whose choice it is how the landing is fought: the player's.</summary>
    public string HandOf { get; set; } = "";
    public ulong Seed { get; set; }
    /// <summary>The storm's chance as it was ordered, and what it was reckoned from: the walls left, the hulls over it, the manpower landed.</summary>
    public int Chance { get; set; }
    public int Walls { get; set; }
    public int Hulls { get; set; }
    public int Manpower { get; set; }
    public string Changed { get; set; } = "";
    /// <summary>The kind of ground ("forge", "farm", "ice", "city"), whether it lies the other way about, and what kind of world holds it ("open" or "fort").</summary>
    public string Ground { get; set; } = "city";
    public bool Mirror { get; set; }
    public string Walled { get; set; } = "open";
    /// <summary>Who leads each side, the attacker first: a character, or "" for an officer nobody has named.</summary>
    public string[] Leads { get; set; } = { "", "" };
    public List<WarCompany> Attack { get; set; } = new();
    public List<WarCompany> Defend { get; set; } = new();
    /// <summary>What has been done for the player's side of it: "surgeons" (more of the hurt come back), and what a stratagem has won.</summary>
    public HashSet<string> Edges { get; set; } = new();
    /// <summary>Once it is fought: whether the storm carried, and what came of it, a line each.</summary>
    public bool Fought { get; set; }
    public bool Carried { get; set; }
    public List<string> Told { get; set; } = new();
    [JsonIgnore] public int Mine => HandOf == BesiegerId ? 0 : 1;
    public string House(int side) => side == 0 ? BesiegerId : HolderId;
    public List<WarCompany> Of(int side) => side == 0 ? Attack : Defend;
}
