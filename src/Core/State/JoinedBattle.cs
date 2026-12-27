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
    /// <summary>A battle is three rounds, four where both lines have six hulls or more and five where both have ten, unless a side withdraws or has no hull left first (docs/MILITARY.md, "Long battles").</summary>
    public const int RoundCount = 3;
    public const int FourFrom = 6, FiveFrom = 10;
    public static int LengthFor(int a, int d) => Math.Min(a, d) >= FiveFrom ? 5 : Math.Min(a, d) >= FourFrom ? 4 : RoundCount;
    /// <summary>How many rounds this one is, settled as the lines are drawn up. Three in a save from before.</summary>
    public int Length { get; set; } = RoundCount;
    /// <summary>What a round of a longer battle does, against one of three: each is lighter, and all of them together are heavier.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public double Pace => Length >= 5 ? 0.74 : Length == 4 ? 0.85 : 1.0;
    /// <summary>"battle:&lt;turn&gt;:&lt;system&gt;": one battle a system a year.</summary>
    public string Id { get; set; } = "";
    /// <summary>The turn it was joined, as the year turned: its record is dated so (<see cref="BattleRecord.Turn"/>).</summary>
    public int Turn { get; set; }
    /// <summary>The month (0 to 11) the fleets met, -1 when they lay there together all year: when the map's playback shows it (docs/GALAXY.md).</summary>
    public int Month { get; set; } = -1;
    public string SystemId { get; set; } = "";
    public string Place { get; set; } = "";
    public BattleSide Attacker { get; set; } = new();
    public BattleSide Defender { get; set; } = new();
    /// <summary>Where each round's chance comes from: the dice, the hulls lost by a fraction, the other admiral's pick, the read.</summary>
    public ulong Seed { get; set; }
    /// <summary>The house whose head plays it by hand, or "" for one the admirals fight.</summary>
    public string HandOf { get; set; } = "";
    /// <summary>The ground it is fought on (LineOut): "giant", "belt", or "" for open space.</summary>
    public string Ground { get; set; } = "";
    /// <summary>The attacker's chance before a shot was fired, in a hundred, by the staff's reckoning of the rounds.</summary>
    public int Chance { get; set; }
    /// <summary>The ground, the commanders and the crews, said once: as the battle report always said them.</summary>
    public List<string> Notes { get; set; } = new();
    /// <summary>How many of the <see cref="Notes"/> the drawing of the lines wrote (the ground, and each side's commanders and crews): drawn
    /// again, those are written afresh and what was noted after them (a fleet that came or went) is kept. -1 in a save from before.</summary>
    public int DrawnNotes { get; set; } = -1;
    public List<BattleRound> Rounds { get; set; } = new();
    /// <summary>The side that withdrew ("attacker", "defender"), or "".</summary>
    public string Withdrew { get; set; } = "";
    /// <summary>Which way this field leans, ship by ship, beyond what <see cref="Systems.FleetSystem.Lean"/> can tell: measured for a written battle, 0 for any other.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double Tilt { get; set; }
    /// <summary>The house that won a battle fought ship by ship (Systems.SkySystem), "" for one fought in rounds: it is over, and the harm done is not weighed again.</summary>
    public string WonBy { get; set; } = "";
    /// <summary>A battle of the player's left unfought at the year's end, with "fight them yourself" set: it waited through the turn of the
    /// year into the next, once (round 2, the war gamer's W-23: "fought for me as the year turned, though I chose Fight them yourself").
    /// Left a second year, the admiral fights it.</summary>
    public bool Carried { get; set; }

    public BattleSide Side(string houseId) => Attacker.HouseId == houseId ? Attacker : Defender;
    public BattleSide Other(string houseId) => Attacker.HouseId == houseId ? Defender : Attacker;
    public bool Involves(string houseId) => Attacker.HouseId == houseId || Defender.HouseId == houseId;
    /// <summary>The battle is over: its rounds fought, a side withdrawn, or a side with no hull left.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Over => WonBy.Length > 0 || Rounds.Count >= Length || Withdrew.Length > 0 || Attacker.Left <= 0 || Defender.Left <= 0;
}

/// <summary>One side of a battle in three rounds: its house, its hulls and what each is worth in the order they are lost (the most
/// numerous, cheapest class of its largest fleet first, as the wrecks are counted), who leads it, and its hand.</summary>
/// <summary>An ally's ships in somebody else's line: whose, and the class of each hull.</summary>
public sealed class AllyWing
{
    public string HouseId { get; set; } = "";
    public List<string> Classes { get; set; } = new();
}

public sealed class BattleSide
{
    public string HouseId { get; set; } = "";
    /// <summary>What a side with no house is called: the raiders' own name ("The Greywater Raiders"). "" for a house, and in an old save.</summary>
    public string Called { get; set; } = "";
    /// <summary>Hulls at the start, and hulls left.</summary>
    public int Hulls { get; set; }
    public int Left { get; set; }
    /// <summary>What each hull weighs in the fight (its class's attack or defence × readiness, supply, the commander, veterancy, the
    /// ground and the flag, as the battle's weight always counted), in the order the hulls are lost.</summary>
    public List<double> Worth { get; set; } = new();
    /// <summary>The guns of other houses of the Reach behind it, against a power from outside: their weight fights, and their hulls are
    /// not lost here.</summary>
    public double Support { get; set; }
    /// <summary>The houses whose guns those are, and the class of each hull they stand with (docs/MILITARY.md, "Allies in the line").</summary>
    public List<AllyWing> Wings { get; set; } = new();
    /// <summary>What is left of the side's command: 1, until its commander falls; then what the one who takes over is worth against them.</summary>
    public double Command { get; set; } = 1.0;
    /// <summary>Who leads the side: the commander of its largest fleet ("" for none), their tactics, and how they command.</summary>
    public string CommanderId { get; set; } = "";
    public int Tactics { get; set; }
    /// <summary>A free company's own captain who leads the side, when no admiral of the house does (round 2, I-02): named, and counted by
    /// <see cref="Tactics"/>, as an admiral is. "" otherwise.</summary>
    public string CaptainName { get; set; } = "";
    public string CaptainSex { get; set; } = "";
    /// <summary>"front", "flag" or "" (the captains fight the ships).</summary>
    public string Style { get; set; } = "";
    /// <summary>The order of battle of its largest fleet: the tactic its admiral favours.</summary>
    public string Doctrine { get; set; } = "line";
    /// <summary>The tactics it may play only once, once played.</summary>
    public List<string> Spent { get; set; } = new();
    /// <summary>It may board (the house has the manpower), and fire torpedoes (a fleet loaded with them, and an isotope in store).</summary>
    public bool CanBoard { get; set; }
    public bool CanTorpedo { get; set; }
    /// <summary>Their signal book is open on this side's bridge: it knows the other's card, and hides its own (Systems.Ruses). And the round in which this side will press, having been led on; 0 for none.</summary>
    public bool Book { get; set; }
    public int Lured { get; set; }
    /// <summary>The battle is long enough to fall back into order in (BattleTactics.Dress).</summary>
    public bool CanDress { get; set; }
    /// <summary>A third of the line kept out of the opening ("held"), sent in ("sent"), or never kept back (""); whether it goes in this round;
    /// what the line fires at ("" the hulls, "flagship", "guns"); and whether its own gun decks were hit in the round before (LineOut).</summary>
    public string Reserve { get; set; } = "";
    public bool SendNow { get; set; }
    public string Aim { get; set; } = "";
    public bool GunsHit { get; set; }
    /// <summary>The wing each hull is in and the place it stands in its row, beside <see cref="Worth"/> (Systems.Lanes): empty in a save from before.
    /// The orders given to the wings this round, the wing the flagship is in, and the wings beaten in the round before.</summary>
    public List<int> LaneOf { get; set; } = new();
    public List<int> Places { get; set; } = new();
    public List<string> Orders { get; set; } = new();
    public int FlagLane { get; set; } = 1;
    public List<int> Shaken { get; set; } = new();
    /// <summary>The commander struck down in the battle, and whether killed (else wounded). Done to them when the battle ends.</summary>
    public string FallenId { get; set; } = "";
    /// <summary>The one who took the command when <see cref="FallenId"/> fell, "" for none (the playtest of 2026-12, W6: "Tiberius Calderon has
    /// the command", and the window still named Juno for round 3). <see cref="CommanderId"/> stays the one who led the line into it.</summary>
    public string NowId { get; set; } = "";
    /// <summary>Who commands the side now: the one who took over from the fallen, else the one who led it in ("" for none).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string LeadsNowId => FallenId.Length > 0 ? NowId : CommanderId;
    public bool Killed { get; set; }
    /// <summary>The one who fell was taken with the ship, and the field was lost: they are held, and not home with a wound.</summary>
    public bool Captured { get; set; }
    /// <summary>Hulls taken by prize crews.</summary>
    public int Prizes { get; set; }
    /// <summary>The class of each hull, in the order they are lost (beside <see cref="Worth"/>): the battle window draws one mark a hull, sized by it.</summary>
    public List<string> Classes { get; set; } = new();
    /// <summary>The name of each hull, in the order they are lost: a hull hit or lost is named (the reader of science fiction's wish 7).</summary>
    public List<string> Names { get; set; } = new();
    /// <summary>The fleet each hull is of, in the order they are lost (beside <see cref="Worth"/>): the line is these fleets and no others, its
    /// losses are theirs, and a fleet that comes to the battle or leaves it is added or struck out (docs/MILITARY.md, "Reinforcements"; round
    /// 3, the war gamer's 1 and 7). Empty in a save from before.</summary>
    public List<string> Fleets { get; set; } = new();
    /// <summary>What the staff reckoned with before a shot was fired: the leader's tactics, whether it was led, and its weight. The sums of
    /// the battle say these after it, not what a commander's fall or a late arrival made of them (round 3, the war gamer's 6). -1, null and 0
    /// in a save from before: then what it has now.</summary>
    public int OpenTactics { get; set; } = -1;
    public bool? OpenUnled { get; set; }
    public double OpenWeight { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int TacticsAtOpen => OpenTactics >= 0 ? OpenTactics : Tactics;
    [System.Text.Json.Serialization.JsonIgnore] public bool UnledAtOpen => OpenUnled ?? Unled;
    public double WeightAtOpen() => OpenWeight > 0 ? OpenWeight : Weight();
    /// <summary>The ones who came to the line after the first round, in words ("the Salt Widows, 3 hulls, after round 1"), for the sums.</summary>
    public List<string> Joined { get; set; } = new();
    /// <summary>Damage carried on the next hull to be lost: a blow that does not cover a hull's weight leaves it damaged, and the next blow
    /// finishes it (the war gamer's W-4: "ten times the blow and an even trade"). It counts against the side's weight.</summary>
    public double Damage { get; set; }
    /// <summary>What the side's weight is made of, a line a fleet and one for the house: the staff's working (FleetSystem.ChanceWorking).</summary>
    public List<string> Makeup { get; set; } = new();
    /// <summary>No admiral leads it: it came without one, or the one who led it fell and none took over. Its captains fight it.</summary>
    public bool Unled { get; set; }
    /// <summary>The side gave way with a hull burning (damage carried on it) and that hull could not get away: lost after the third round,
    /// counted with the hulls lost (round 2, the war gamer's W-30: "three rounds and nothing sunk ... a wasted battle window").</summary>
    public int Abandoned { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int Lost => Hulls - Left;
    /// <summary>The side's weight now: the hulls it has left, less the damage on the next to go, and the guns behind it.</summary>
    public double Power() { double p = 0; for (int i = Hulls - Left; i < Worth.Count; i++) p += Worth[i]; return Math.Max(0, p - (Left > 0 ? Damage : 0)) * Command + Support; }
    /// <summary>The class and the name of the hull lost <paramref name="i"/>-th (from nought), or "" where none was kept.</summary>
    public string ClassAt(int i) => i >= 0 && i < Classes.Count ? Classes[i] : "";
    public string NameAt(int i) => i >= 0 && i < Names.Count ? Names[i] : "";
    /// <summary>The side's weight before a shot was fired: all its hulls, and the guns behind it.</summary>
    public double Weight() => Worth.Sum() + Support;
}

/// <summary>A round as it was fought: the two tactics, who had the edge, the dice, the blows and the hulls each side lost.</summary>
public sealed class BattleRound
{
    public int N { get; set; }
    /// <summary>The battle as it went, a sentence at a time, where it was fought ship by ship and not in rounds: then this one round is all of it, and its tactics are "".</summary>
    public List<string> Told { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public bool Live => Told.Count > 0;
    public string AttackerTactic { get; set; } = "";
    public string DefenderTactic { get; set; } = "";
    /// <summary>+1 the attacker's tactic had the edge, -1 the defender's, 0 neither.</summary>
    public int Edge { get; set; }
    /// <summary>The dice, 0.5 to 1.5 (0.8 to 1.2 until round 2), as hundredths.</summary>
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
    /// <summary>Hulls taken by prize crews in the round, and by whose: the attacker's crews took <see cref="AttackerPrizes"/> of the
    /// defender's hulls lost in it, and so on (a round of a save before round 2 has only the total).</summary>
    public int Prizes { get; set; }
    public int AttackerPrizes { get; set; }
    public int DefenderPrizes { get; set; }
    /// <summary>What struck home on each side: the other side's blow × what this side's own tactic takes of it. Hulls are sunk from it
    /// whole, in the order they are lost, and what is left of it is carried as damage on the next.</summary>
    public double AttackerStruck { get; set; }
    public double DefenderStruck { get; set; }
    /// <summary>The damage each side carries on its next hull after the round.</summary>
    public double AttackerDamage { get; set; }
    public double DefenderDamage { get; set; }
    /// <summary>What a hull of each side weighed, the first that the round struck at: so the screen can say how the blow became losses.</summary>
    public double AttackerHullWeight { get; set; }
    public double DefenderHullWeight { get; set; }
    /// <summary>What else bore on each side's fire, in words ("the reserve goes in ×1.35, the ground ×1.25"), and what each fired at; "" for nothing.</summary>
    public string AttackerHow { get; set; } = "";
    public string DefenderHow { get; set; } = "";
    public string AttackerAim { get; set; } = "";
    public string DefenderAim { get; set; } = "";
    /// <summary>Whose commander fell in the round.</summary>
    public bool AttackerFell { get; set; }
    public bool DefenderFell { get; set; }
    /// <summary>The reserve went in this round.</summary>
    public bool AttackerSent { get; set; }
    public bool DefenderSent { get; set; }
    /// <summary>The order each side's wings had, left to right as the player sees them ("on", "back", "across", ""), who had the better of each
    /// (+1 the attacker, -1 the defender), the wing each flagship was in (-1 for none), and the hulls each wing lost. Empty for a round fought with no order to a wing.</summary>
    public List<string> AttackerOrders { get; set; } = new();
    public List<string> DefenderOrders { get; set; } = new();
    public List<int> WingWon { get; set; } = new();
    public int AttackerFlag { get; set; } = -1;
    public int DefenderFlag { get; set; } = -1;
    public List<int> AttackerWingLost { get; set; } = new();
    public List<int> DefenderWingLost { get; set; } = new();
    public string OrderOf(bool attacker, int lane) { var o = attacker ? AttackerOrders : DefenderOrders; return lane >= 0 && lane < o.Count ? o[lane] : ""; }
}
