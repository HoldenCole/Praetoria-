namespace Praetoria.Core.State;

/// <summary>
/// A battle in three rounds (docs/MILITARY.md, "A battle in three rounds"). Two fleets at war that stand in one system as the year turns
/// are joined; the battle is fought round by round, each side playing a tactic from its hand. One of the player's house waits in
/// <see cref="World.Joined"/> for the player to play it by hand (or to leave it to the admiral); every other is fought at once, both
/// sides by the admirals' reckoning, and only its record is kept. Its chance is drawn from <see cref="Seed"/>, a round at a time, so a
/// game reloaded plays the same rounds.
/// </summary>
public sealed class JoinedBattle
{
    /// <summary>A battle is three rounds, unless a side withdraws or has no hull left first.</summary>
    public const int RoundCount = 3;
    /// <summary>"battle:&lt;turn&gt;:&lt;system&gt;": one battle a system a year.</summary>
    public string Id { get; set; } = "";
    /// <summary>The turn it was joined, as the year turned: its record is dated so (<see cref="BattleRecord.Turn"/>).</summary>
    public int Turn { get; set; }
    public string SystemId { get; set; } = "";
    public string Place { get; set; } = "";
    public BattleSide Attacker { get; set; } = new();
    public BattleSide Defender { get; set; } = new();
    /// <summary>Where each round's chance comes from: the dice, the hulls lost by a fraction, the other admiral's pick, the read.</summary>
    public ulong Seed { get; set; }
    /// <summary>The house whose head plays it by hand, or "" for one the admirals fight.</summary>
    public string HandOf { get; set; } = "";
    /// <summary>The attacker's chance before a shot was fired, in a hundred, by the staff's reckoning of the rounds.</summary>
    public int Chance { get; set; }
    /// <summary>The ground, the commanders and the crews, said once: as the battle report always said them.</summary>
    public List<string> Notes { get; set; } = new();
    public List<BattleRound> Rounds { get; set; } = new();
    /// <summary>The side that withdrew ("attacker", "defender"), or "".</summary>
    public string Withdrew { get; set; } = "";

    public BattleSide Side(string houseId) => Attacker.HouseId == houseId ? Attacker : Defender;
    public BattleSide Other(string houseId) => Attacker.HouseId == houseId ? Defender : Attacker;
    public bool Involves(string houseId) => Attacker.HouseId == houseId || Defender.HouseId == houseId;
    /// <summary>The battle is over: three rounds fought, a side withdrawn, or a side with no hull left.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Over => Rounds.Count >= RoundCount || Withdrew.Length > 0 || Attacker.Left <= 0 || Defender.Left <= 0;
}

/// <summary>One side of a battle in three rounds: its house, its hulls and what each is worth in the order they are lost (the most
/// numerous, cheapest class of its largest fleet first, as the wrecks are counted), who leads it, and its hand.</summary>
public sealed class BattleSide
{
    public string HouseId { get; set; } = "";
    /// <summary>Hulls at the start, and hulls left.</summary>
    public int Hulls { get; set; }
    public int Left { get; set; }
    /// <summary>What each hull weighs in the fight (its class's attack or defence × readiness, supply, the commander, veterancy, the
    /// ground and the flag, as the battle's weight always counted), in the order the hulls are lost.</summary>
    public List<double> Worth { get; set; } = new();
    /// <summary>The guns of other houses of the Reach behind it, against a power from outside: their weight fights, and their hulls are
    /// not lost here.</summary>
    public double Support { get; set; }
    /// <summary>What is left of the side's command: 1, until its commander falls; then what the one who takes over is worth against them.</summary>
    public double Command { get; set; } = 1.0;
    /// <summary>Who leads the side: the commander of its largest fleet ("" for none), their tactics, and how they command.</summary>
    public string CommanderId { get; set; } = "";
    public int Tactics { get; set; }
    /// <summary>"front", "flag" or "" (the captains fight the ships).</summary>
    public string Style { get; set; } = "";
    /// <summary>The order of battle of its largest fleet: the tactic its admiral favours.</summary>
    public string Doctrine { get; set; } = "line";
    /// <summary>The tactics it may play only once, once played.</summary>
    public List<string> Spent { get; set; } = new();
    /// <summary>It may board (the house has the manpower), and fire torpedoes (a fleet loaded with them, and an isotope in store).</summary>
    public bool CanBoard { get; set; }
    public bool CanTorpedo { get; set; }
    /// <summary>The commander struck down in the battle, and whether killed (else wounded). Done to them when the battle ends.</summary>
    public string FallenId { get; set; } = "";
    public bool Killed { get; set; }
    /// <summary>Hulls taken by prize crews.</summary>
    public int Prizes { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int Lost => Hulls - Left;
    /// <summary>The side's weight now: the hulls it has left, and the guns behind it.</summary>
    public double Power() { double p = 0; for (int i = Hulls - Left; i < Worth.Count; i++) p += Worth[i]; return p * Command + Support; }
    /// <summary>The side's weight before a shot was fired: all its hulls, and the guns behind it.</summary>
    public double Weight() => Worth.Sum() + Support;
}

/// <summary>A round as it was fought: the two tactics, who had the edge, the dice, the blows and the hulls each side lost.</summary>
public sealed class BattleRound
{
    public int N { get; set; }
    public string AttackerTactic { get; set; } = "";
    public string DefenderTactic { get; set; } = "";
    /// <summary>+1 the attacker's tactic had the edge, -1 the defender's, 0 neither.</summary>
    public int Edge { get; set; }
    /// <summary>The dice, 0.8 to 1.2, as hundredths.</summary>
    public int AttackerDice { get; set; }
    public int DefenderDice { get; set; }
    /// <summary>Each side's blow, in the weight of the hulls it strikes.</summary>
    public double AttackerBlow { get; set; }
    public double DefenderBlow { get; set; }
    public int AttackerLost { get; set; }
    public int DefenderLost { get; set; }
    public int AttackerLeft { get; set; }
    public int DefenderLeft { get; set; }
    /// <summary>A commander struck down in the round, in words, or "".</summary>
    public string Fell { get; set; } = "";
    /// <summary>Hulls taken by prize crews in the round.</summary>
    public int Prizes { get; set; }
}
