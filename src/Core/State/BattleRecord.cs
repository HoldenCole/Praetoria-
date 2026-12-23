using Praetoria.Core;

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
    /// <summary>What a side with no house was called, "" for a house (<see cref="BattleSide.Called"/>).</summary>
    public string AttackerCalled { get; set; } = "";
    public string DefenderCalled { get; set; } = "";
    /// <summary>The name a side fought under: the raiders' own, or the house's.</summary>
    public string NameOf(World w, string id) => (id == AttackerId ? AttackerCalled : id == DefenderId ? DefenderCalled : "") is { Length: > 0 } called ? called : w.House(id)?.Name ?? id;
    /// <summary>Who led each line into the battle ("" for none, or a record kept before this was): a levy's own commander, not the head of
    /// the house it sails for (the playtest of 2026-12, I13: "You commanded your line" of a battle the head was a world away from).</summary>
    public string AttackerCommanderId { get; set; } = "";
    public string DefenderCommanderId { get; set; } = "";
    /// <summary>Who led the house's line into it, or "".</summary>
    public string CommanderOf(string houseId) => AttackerId == houseId ? AttackerCommanderId : DefenderId == houseId ? DefenderCommanderId : "";
    public string WinnerId { get; set; } = "";
    public int AttackerHulls { get; set; }
    public int DefenderHulls { get; set; }
    public int AttackerLost { get; set; }
    public int DefenderLost { get; set; }
    /// <summary>The beaten side's hulls lost after the battle: what was left of its line, with no port to run to, scattered.</summary>
    public int Scattered { get; set; }
    /// <summary>Where what was left of the beaten side went (round 2, G-10 and G-11): the system it fell back to, its name, the jumps and when
    /// it comes there ("the spring of year 20"); or the world of its own it sheltered at, in the system it was beaten in, having no other
    /// port within reach. All empty when nothing was left, or it scattered.</summary>
    public string FellBackTo { get; set; } = "";
    public string FellBackPlace { get; set; } = "";
    public int FellBackJumps { get; set; }
    public string FellBackWhen { get; set; } = "";
    public string Sheltered { get; set; } = "";
    /// <summary>The beaten side's hull left burning after the third round, by name ("" none): counted with its hulls lost (round 2, G-08).</summary>
    public string LeftBehind { get; set; } = "";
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
    /// <summary>The hulls a side lost: in the battle, and, for the beaten side, what scattered after it. The one figure every screen shows
    /// (the war gamer's W-3: "the battle box says Oriel lost 4, the record says 3"), with its parts beside it (<see cref="LostSays"/>).</summary>
    public int LostBy(string houseId) => RoundsLostBy(houseId) + ScatteredBy(houseId);
    /// <summary>The hulls a side lost in the rounds: sunk, and taken by the other's prize crews.</summary>
    public int RoundsLostBy(string houseId) => AttackerId == houseId ? AttackerLost : DefenderId == houseId ? DefenderLost : 0;
    /// <summary>The hulls a side lost in the rounds that the other's prize crews did not take: sunk. Sunk, taken and scattered add up to
    /// <see cref="LostBy"/> (round 2, H-03: "Prizes are counted among the sunk").</summary>
    public int SunkBy(string houseId) => Math.Max(0, RoundsLostBy(houseId) - TakenFrom(houseId));
    /// <summary>The hulls of a side the other's prize crews took.</summary>
    public int TakenFrom(string houseId) => AttackerId == houseId ? DefenderPrizes : DefenderId == houseId ? AttackerPrizes : 0;
    public int ScatteredBy(string houseId) => WinnerId != houseId && Involves(houseId) ? Scattered : 0;
    /// <summary>A side's losses in words, the same everywhere: "no hull", "3 hulls", "5 hulls (3 sunk, 2 scattered)", "4 hulls (3 sunk, 1
    /// taken as a prize)".</summary>
    public string LostSays(string houseId)
    {
        int all = LostBy(houseId), sunk = SunkBy(houseId), gone = ScatteredBy(houseId), taken = TakenFrom(houseId);
        if (all == 0) return "no hull";
        if (gone == 0 && taken == 0) return Counted.Hulls(all);
        var parts = new List<string> { $"{sunk} sunk" };
        if (taken > 0) parts.Add(taken == 1 ? "1 taken as a prize" : $"{taken} taken as prizes");
        if (gone > 0) parts.Add($"{gone} scattered");
        return $"{Counted.Hulls(all)} ({string.Join(", ", parts)})";
    }
    /// <summary>Hulls taken by each side's prize crews, and the credits of plunder its winner took from the wreck (a nation's fleet beaten).</summary>
    public int AttackerPrizes { get; set; }
    public int DefenderPrizes { get; set; }
    public int PrizesBy(string houseId) => AttackerId == houseId ? AttackerPrizes : DefenderId == houseId ? DefenderPrizes : 0;
    public int Plunder { get; set; }
    /// <summary>Each side's line as it joined the battle: the name and the class of each hull, in the order they are lost. The first
    /// <see cref="AttackerLost"/> of the attacker's were sunk in the rounds, and so on; the battle window draws the line from them.</summary>
    public List<string> AttackerNames { get; set; } = new();
    public List<string> DefenderNames { get; set; } = new();
    public List<string> AttackerClasses { get; set; } = new();
    public List<string> DefenderClasses { get; set; } = new();
    /// <summary>The places in a side's line (the order its hulls were lost) of those the other's prize crews took: in each round, the last of
    /// those it lost in that round, as many as were taken in it, up to the prizes kept (<see cref="TakenFrom"/>). The battle window draws the
    /// same ones crossing to the taker's row. A hull left burning after the rounds is lost, never taken. A record kept before there were
    /// rounds: the last of the hulls it lost.</summary>
    public List<int> TakenAt(string houseId)
    {
        bool att = AttackerId == houseId; if (!att && DefenderId != houseId) return new();
        int cap = TakenFrom(houseId);
        if (Rounds.Count == 0) return Enumerable.Range(SunkBy(houseId), cap).ToList();
        var taken = new List<int>(); int before = 0;
        foreach (var r in Rounds)
        {
            int lost = att ? r.AttackerLost : r.DefenderLost, by = Math.Clamp(att ? r.DefenderPrizes : r.AttackerPrizes, 0, lost);
            for (int i = before + lost - by; i < before + lost && taken.Count < cap; i++) taken.Add(i);
            before += lost;
        }
        return taken;
    }
    private List<string> NamesOf(string houseId) => AttackerId == houseId ? AttackerNames : DefenderId == houseId ? DefenderNames : new();
    /// <summary>The names of the hulls a side lost in the battle and that were sunk (the one left burning among them), in the order they went:
    /// every hull it lost but those the other's prize crews took (<see cref="TakenNames"/>), so the names and <see cref="SunkBy"/> agree (the
    /// playtest of 2026-12, I26: "the Keen III, the Sentinel III and 15 more" beside "18 of theirs sunk").</summary>
    public List<string> SunkNames(string houseId)
    {
        var taken = TakenAt(houseId).ToHashSet();
        return NamesOf(houseId).Take(RoundsLostBy(houseId)).Where((n, i) => n.Length > 0 && !taken.Contains(i)).ToList();
    }
    /// <summary>The names of a side's hulls the other's prize crews took, the same in the battle window and the record (I25 and I31: a prize
    /// named otherwise in each, and the hull left burning named a prize as well as lost).</summary>
    public List<string> TakenNames(string houseId) { var names = NamesOf(houseId); return TakenAt(houseId).Where(i => i < names.Count && names[i].Length > 0).Select(i => names[i]).ToList(); }
    /// <summary>The staff's chance in words, its working: each side's weight and what it is made of, and how they combine. Said in the battle
    /// window before the first round and repeated in the record (the war gamer's W-5: "the box where I choose never shows it").</summary>
    public string ChanceWhy { get; set; } = "";
    /// <summary>A side drew off from the battle with nothing lost: its own result, not a defeat (the war gamer's W-25).</summary>
    public bool DrewOff(string houseId) => Involves(houseId) && WinnerId != houseId && Withdrew.Length > 0 && (Withdrew == "attacker") == (AttackerId == houseId) && LostBy(houseId) == 0;
    /// <summary>The battle's result for a side in a word: "won", "withdrew" (drew off with nothing lost) or "lost".</summary>
    public string ResultFor(string houseId) => WinnerId == houseId ? "won" : DrewOff(houseId) ? "withdrew" : "lost";
}
