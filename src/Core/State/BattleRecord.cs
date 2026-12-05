namespace Praetoria.Core.State;

/// <summary>
/// One battle as it is remembered: where, who, how many on each side before it, what each lost, how the two sides weighed, and
/// what told (docs/PLAYTHROUGH.md 10: "a battle is one line in a log: no place, no enemy, no numbers"). Kept on the world, newest
/// last, so the report can be read the year after and later.
/// </summary>
public sealed class BattleRecord
{
    public int Turn { get; set; }
    public string SystemId { get; set; } = "";
    public string Place { get; set; } = "";
    public string AttackerId { get; set; } = "";
    public string DefenderId { get; set; } = "";
    public string WinnerId { get; set; } = "";
    public int AttackerHulls { get; set; }
    public int DefenderHulls { get; set; }
    public int AttackerLost { get; set; }
    public int DefenderLost { get; set; }
    /// <summary>The beaten side's hulls lost after the battle: what was left of its line, with no port to run to, scattered.</summary>
    public int Scattered { get; set; }
    public double AttackerPower { get; set; }
    public double DefenderPower { get; set; }
    /// <summary>What told in it, in words: the ground, the stances, who led, how ready the crews were.</summary>
    public List<string> Notes { get; set; } = new();
    /// <summary>The battle round by round (docs/MILITARY.md, "A battle in three rounds"): empty for one fought before there were rounds.</summary>
    public List<BattleRound> Rounds { get; set; } = new();
    /// <summary>The side that withdrew ("attacker", "defender"), or "".</summary>
    public string Withdrew { get; set; } = "";
    /// <summary>The attacker's chance before a shot was fired, in a hundred, by the staff's reckoning of the rounds; -1 in a record kept
    /// before there were rounds, whose chance was each side's weight against the other's.</summary>
    public int Chance { get; set; } = -1;
    /// <summary>The attacker's chance of winning before a shot was fired, in a hundred.</summary>
    public int AttackerChance() => Chance >= 0 ? Chance : AttackerPower + DefenderPower <= 0 ? 50 : (int)Math.Round(100 * AttackerPower / (AttackerPower + DefenderPower));
    public bool Involves(string houseId) => AttackerId == houseId || DefenderId == houseId;
    /// <summary>The year the battle is written under. Battles are fought as the year turns (<see cref="Turn"/> is the turn they were
    /// fought at, the year that opens), and belong to the year that ended, as everything written at a year's end does and as the
    /// chronicle dates them (the playtest of 2026-12, C17).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Year => Math.Max(1, Turn - 1);
    /// <summary>The hulls a side lost: in the battle, and, for the beaten side, what scattered after it.</summary>
    public int LostBy(string houseId) => (AttackerId == houseId ? AttackerLost : DefenderId == houseId ? DefenderLost : 0) + (WinnerId != houseId && Involves(houseId) ? Scattered : 0);
}
