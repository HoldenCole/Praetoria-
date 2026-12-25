using System.Text.Json.Serialization;

namespace Praetoria.Core.State;

/// <summary>A battle for a world, on the ground (docs/GROUND.md): five posts joined by roads, two sides of companies, orders given unseen and played
/// out together, and each side's will, which breaks. It knows nothing of a saga: its two sides, their captains and the world are all it is given.
/// Its chance is drawn from <see cref="Seed"/>, a round at a time.</summary>
public sealed class GroundBattle
{
    public const int Attack = 0, Defend = 1;
    public string Id { get; set; } = "";
    public ulong Seed { get; set; }
    public string World { get; set; } = "";
    /// <summary>The kind of world: "forge", "farm", "ice" or "city" (content/ground/ground.json). It names the posts and bends the rules a little.</summary>
    public string Kind { get; set; } = "city";
    /// <summary>The side the player commands.</summary>
    public int Player { get; set; }
    public GroundSide[] Sides { get; set; } = { new(), new() };
    public List<GroundCompany> Companies { get; set; } = new();
    /// <summary>Who holds each post: 0 the attacker, 1 the defender, −1 nobody yet.</summary>
    public int[] Holder { get; set; } = { 0, -1, -1, 1, 1 };
    public List<GroundRound> Rounds { get; set; } = new();
    /// <summary>The attacker's chance before the first round, in a hundred.</summary>
    public int Chance { get; set; } = 50;
    /// <summary>−1 while it is fought; then the side that won.</summary>
    public int Winner { get; set; } = -1;
    /// <summary>How it ended: "will" (a side gave way), "dark" (the last round was fought), "none" (a side has no company left), "citadel" (the attacker holds both posts before it).</summary>
    public string Ended { get; set; } = "";
    [JsonIgnore] public bool Over => Winner >= 0;
    [JsonIgnore] public int Round => Rounds.Count + 1;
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
    /// <summary>The post the captain stands at; whether they have been struck down.</summary>
    public int CaptainAt { get; set; }
    public bool Fallen { get; set; }
    /// <summary>What became of a captain struck down: "killed", "hit" or "taken".</summary>
    public string Fate { get; set; } = "";
    public int Will { get; set; } = 100;
    /// <summary>The side holds the sky and has not yet used its one strike from it.</summary>
    public bool SkyStrike { get; set; }
}

public sealed class GroundCompany
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"line" (holds), "assault" (takes) or "guns" (strikes a post beside its own).</summary>
    public string Kind { get; set; } = "line";
    public int Side { get; set; }
    /// <summary>Men still fighting, of a hundred.</summary>
    public int Men { get; set; } = 100;
    public int At { get; set; }
    /// <summary>The post the guns go on striking until told otherwise, −1 for none.</summary>
    public int Laid { get; set; } = -1;
    /// <summary>Fights it has come out of with the ground in its hands.</summary>
    public int Won { get; set; }
    /// <summary>It stood where it is, and was not moved, in the round before: dug in.</summary>
    public bool DugIn { get; set; }
    [JsonIgnore] public bool Alive => Men > 0;
}

/// <summary>An order to one company for one round: "go" to a post beside its own (into a fight, if there is an enemy there), "strike" one (guns), or "hold".</summary>
public sealed record GroundOrder(string Company, string Act, int Post = -1);

/// <summary>What a side was told to do in a round: its orders, the post its captain goes to (−1: stays), and the post struck from the sky (−1: none).</summary>
public sealed record GroundPlan(List<GroundOrder> Orders, int Captain = -1, int Sky = -1)
{
    public static readonly GroundPlan Nothing = new(new List<GroundOrder>());
}

/// <summary>One thing that happened in a round, in the order it is shown: "sky", "strike", "meet" (on a road), "walk", "fight", "back" (fell back),
/// "lost" (a company is gone), "take" (a post changed hands), "captain" (one was struck down), "taken" and "away" (one who stood alone was caught, or got away), "idle" (guns that
/// could not fire: Yes if their own post was attacked, else nobody was there).</summary>
public sealed class GroundAct
{
    public string What { get; set; } = "";
    public int Side { get; set; }
    public int Post { get; set; } = -1;
    public int From { get; set; } = -1;
    public List<string> Companies { get; set; } = new();
    /// <summary>Men the act cost the attacker and the defender.</summary>
    public int CostA { get; set; }
    public int CostD { get; set; }
    /// <summary>The men left in each company the act hurt.</summary>
    public Dictionary<string, int> Left { get; set; } = new();
    /// <summary>For a fight: whether the one who came took the post. For a captain: killed.</summary>
    public bool Yes { get; set; }
}

public sealed class GroundRound
{
    public int N { get; set; }
    public GroundPlan[] Plans { get; set; } = { GroundPlan.Nothing, GroundPlan.Nothing };
    public List<GroundAct> Acts { get; set; } = new();
    /// <summary>Each side's will after the round, and what of the loss came from the ground the other holds.</summary>
    public int[] Will { get; set; } = { 0, 0 };
    public int[] WillForGround { get; set; } = { 0, 0 };
    public int[] MenLost { get; set; } = { 0, 0 };
    public int[] Holder { get; set; } = { 0, -1, -1, 1, 1 };
}
