using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A tactic of the hand (docs/MILITARY.md, "A battle in three rounds"): how hard it strikes (a share of the side's power), how much of the
/// other side's blow it takes, whether it is played once a battle, and what it says on the card.</summary>
public sealed record TacticCard(string Id, string Name, string Favours, double Strike, double Takes, bool Once, string Says);

/// <summary>The hand of tactics and the triangle that decides the edge in a round: the line beats the press, the press beats skirmish,
/// skirmish beats the line; boarding fights as the press; skirmish beats torpedoes (the skirmishers scatter before the spread).</summary>
public static class BattleTactics
{
    public const string Press = "press", Line = "line", Skirmish = "skirmish", Boarding = "boarding", Torpedoes = "torpedoes", Dress = "dress", Withdraw = "withdraw";

    public static readonly IReadOnlyList<TacticCard> Cards = new[]
    {
        new TacticCard(Press, "Press", "the press", 0.17, 1.2, false, "Close and hit hard, and take more in return. Beats skirmish; the line beats it. Any round."),
        new TacticCard(Line, "Line", "the line", 0.13, 1.0, true, "Hold the line of battle. Beats the press; skirmish beats it. Once a battle."),
        new TacticCard(Skirmish, "Skirmish", "skirmish", 0.10, 0.7, true, "Stand off and harry: give less and take less. Beats the line and torpedoes; the press beats it. Once a battle."),
        new TacticCard(Boarding, "Boarding", "boarding", 0.17, 1.2, true, "Fights as the press, and prize crews take some of the hulls the enemy loses. Costs manpower. Once a battle."),
        new TacticCard(Torpedoes, "Torpedoes", "torpedoes", 0.25, 1.0, true, "A heavy blow, for an isotope. Skirmish beats it: the skirmishers scatter before the spread. Once a battle."),
        new TacticCard(Dress, "Dress the line", "dressing the line", 0.06, 0.75, true, "Fall back into order: wings that were shaken steady, the damaged hull is patched, silenced gun decks fire again, and the line and skirmish are ready to be played again. The press catches a line that is dressing. Once a battle, in a battle of four rounds or more."),
        new TacticCard(Withdraw, "Withdraw", "withdrawing", 0.05, 0.5, false, "Break off after this round: take a parting blow, lose the battle, keep the hulls left. Any round."),
    };

    public static TacticCard Card(string id) => Cards.FirstOrDefault(c => c.Id == id) ?? Cards[0];
    public static bool Known(string id) => Cards.Any(c => c.Id == id);

    /// <summary>Who has the edge in a round: +1 the first tactic, −1 the second, 0 neither.</summary>
    public static int Edge(string a, string b)
    {
        if (a == Withdraw || b == Withdraw) return 0;
        if (a == Dress || b == Dress) return a == b ? 0 : a is Press or Boarding ? 1 : b is Press or Boarding ? -1 : 0;
        if (a == Torpedoes || b == Torpedoes) return a == Skirmish ? 1 : b == Skirmish ? -1 : 0;
        return FleetSystem.StanceEdgeOf(a, b);
    }

    /// <summary>The tactic that has the edge on this one, or "".</summary>
    public static string Counter(string t) => t switch { Press or Boarding => Line, Line => Skirmish, Skirmish => Press, Torpedoes => Skirmish, Dress => Press, _ => "" };
}

public sealed partial class FleetSystem
{
    // ---------------- a battle in three rounds (docs/MILITARY.md, "A battle in three rounds") ----------------

    /// <summary>The edge in a round: the side whose tactic beats the other's strikes this much harder, and the other this much softer. Half
    /// since round 2 (it was 0.3): with the dice at 0.5 to 1.5 it puts an even fight on its own ground at about 69 in 100, not 83, and leaves
    /// the weaker side of two to one about one battle in sixteen (the war gamer's W-W2: "a card duel is tense only between 35 and 65").</summary>
    public const double RoundEdge = 0.5;
    /// <summary>How much of their habits an admiral keeps, once caught by the right card in a battle.</summary>
    public const double CaughtKeeps = 0.2;
    /// <summary>A round won by the right call sinks at least one hull where the damage on it comes to this share of its weight ("guessed right
    /// twice, sank nothing": the war gamer, 2026-12-24). It tells in small battles; in large ones the blow sinks more than one anyway.</summary>
    public const double RightCallSinks = 0.3;
    /// <summary>What each point of tactics an admiral has over the other adds to the blow.</summary>
    public const double SkillPerPoint = 0.03;
    /// <summary>The dice on a blow (0.8 to 1.2 until round 2).</summary>
    public const double DiceLow = 0.5, DiceHigh = 1.5;
    /// <summary>A commander in the line falls in a round with this chance for each share of the side's hulls lost in it (twice at the front;
    /// never from the flag), at most <see cref="FallMax"/>; of those who fall, <see cref="KilledShare"/> are killed and the rest wounded.</summary>
    public const double HitPerLoss = 0.6, FallMax = 0.5, KilledShare = 0.3;
    /// <summary>A side whose commander falls fights at what the one who takes over is worth against them, never below this.</summary>
    public const double CommandFloor = 0.75;
    /// <summary>The turn at which a battle fought by hand in the year that ended keeps its marks through the year's turn, for its reports.</summary>
    public const string BattleMarksHeldKey = "battle_marks_held";
    /// <summary>What the breakers pay the winner of a battle between houses for each wreck, and the most wrecks they buy.</summary>
    public const int SalvagePerHull = 1, SalvageMost = 12;
    private static readonly string[] HeldFlags = { "battle_won", "battle_lost", LedItFlag, "fought_at_the_front", "hulls_captured", "became_achilles" };
    /// <summary>The head commanded the house's line in the battle themself: a report of it does not talk as though they had been at home.</summary>
    public const string LedItFlag = "led_our_battle";
    /// <summary>A commander who goes at things, by nature; and one who weighs them first. It moves what they pick in a battle, and what they say before one.</summary>
    public static bool Bold(Character? c) => c != null && BoldNature.Any(c.NatureTraits.Contains);
    public static bool Careful(Character? c) => c != null && !Bold(c) && (c.AptitudeTraits.Contains("Paranoid") || c.AptitudeTraits.Contains("Strategist"));
    private static readonly string[] BoldNature = { "Ambitious", "Arrogant", "Cruel", "Proud", "Ruthless", "Vengeful" };

    /// <summary>The player's battles are joined and wait for the player to fight them by hand (the Options: "Your battles"). Off for a game
    /// run without a player at the screen, whose battles are all fought by the admirals at once.</summary>
    public bool HandBattles { get; set; }

    /// <summary>A battle joined at this system, or null.</summary>
    public static JoinedBattle? BattleAt(World w, string systemId) => w.Joined.FirstOrDefault(b => b.SystemId == systemId);
    /// <summary>The battle a fleet stands in, or null: its fleets cannot be ordered away until it is fought.</summary>
    public static JoinedBattle? InBattle(World w, Fleet f) => f.Moving || f.IsAway ? null : w.Joined.FirstOrDefault(b => b.SystemId == f.SystemId && b.Involves(f.OwnerId));
    public static string? InBattleRefusal(World w, Fleet f) => InBattle(w, f) is { } b ? $"it stands in the line of the battle joined at {b.Place}, and is counted in it: fight the battle first" : null;
    public static JoinedBattle? Joined(World w, string battleId) => w.Joined.FirstOrDefault(b => b.Id == battleId);

    // the draws of a round, by hash of the battle's seed and the round: a reloaded game plays the same rounds
    private const int UAtt = 0, UDef = 1, URead = 2, UReadPick = 3, UDiceA = 4, UDiceD = 5, UFracA = 6, UFracD = 7, UHitA = 8, UHitD = 9, UKillA = 10, UKillD = 11, UPrizeA = 12, UPrizeD = 13, UCount = 14;
    private static double[] Draws(ulong seed, int round)
    {
        var r = new SplitMix64Rng(seed ^ ((ulong)round * 0xD1B54A32D192ED03UL));
        var u = new double[UCount]; for (int i = 0; i < UCount; i++) u[i] = r.NextDouble();
        return u;
    }
    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }

    /// <summary>The name a side fights under: a house's, or the raiders' own ("The Greywater Raiders", not "The Lawless": the tutorial's proof, finding 8).</summary>
    public static string NameOf(World w, BattleSide s) => s.Called.Length > 0 ? s.Called : w.House(s.HouseId)?.Name ?? s.HouseId;
    /// <summary>The name a fleet goes under, as its side would fight: its house's, or a band of raiders' own.</summary>
    public static string NameOf(World w, Fleet f) => f.OwnerId == PirateSystem.HouseId && f.Name.Length > 0 ? Banded(f.Name) : w.House(f.OwnerId)?.Name ?? f.OwnerId;
    private static string Banded(string name) => name.StartsWith("The ", StringComparison.Ordinal) || !name.EndsWith("s", StringComparison.Ordinal) ? name : "The " + name;

    private static List<Fleet> Here(World w, string houseId, string systemId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();

    /// <summary>Two houses at war whose fleets stand in one system: the battle is joined. Who holds and who attacks, each side's hulls in the
    /// order they are lost and what each weighs, who leads, the hand, and the staff's chance. Nothing is fought yet.</summary>
    public JoinedBattle Engage(World w, string systemId, string a, string b, ulong seed)
    {
        string? owner = TerritoryOwner(w, systemId);
        /* the one whose space it is holds; where it is neither's, the one who was there first holds and the one who came is the attacker */
        int Came(string h) => w.Fleets.Values.Where(f => f.OwnerId == h && !f.Moving && f.SystemId == systemId).Select(f => f.ArrivedTurn).DefaultIfEmpty(0).Max();
        bool aHolds = owner == a || (owner != b && Came(a) < Came(b));
        string attacker = aHolds ? b : a, defender = aHolds ? a : b;
        bool ground = owner == defender;
        NameHulls(w, attacker); NameHulls(w, defender);   // every hull in the line has its name, kept for life (round 2, G-05)
        var bt = new JoinedBattle { Id = $"battle:{w.Turn}:{systemId}", Turn = w.Turn, Month = MetMonth(w, systemId), SystemId = systemId, Place = w.Galaxy?.System(systemId)?.Name ?? systemId, Seed = seed, Ground = GroundOf(w, systemId, $"battle:{w.Turn}:{systemId}") };
        Draw(w, bt, attacker, defender, ground);
        foreach (var s in new[] { bt.Attacker, bt.Defender }.Where(s => s.Support > 0))
            w.Log(w.Foreign(bt.Other(s.HouseId).HouseId) ? $"At {bt.Place} the fleets of the Reach stood together behind {w.House(s.HouseId)?.Name}."
                : $"At {bt.Place} {WingsSay(w, s)} stood in the line of {w.House(s.HouseId)?.Name}.");
        return bt;
    }

    /// <summary>The two lines drawn up: each side's hulls, who leads it and its hand, the notes said once, and the staff's chance. Drawn again
    /// when a fleet comes to the battle or leaves it before the first round (<see cref="Muster"/>).</summary>
    private void Draw(World w, JoinedBattle bt, string attacker, string defender, bool ground)
    {
        string systemId = bt.SystemId;
        string back = bt.HandOf.Length > 0 && bt.Involves(bt.HandOf) ? bt.Side(bt.HandOf).Reserve : "";   // how the player drew the line up stands when it is drawn again
        bool book = bt.HandOf.Length > 0 && bt.Involves(bt.HandOf) && bt.Side(bt.HandOf).Book; int lured = bt.HandOf.Length > 0 && bt.Involves(bt.HandOf) ? bt.Other(bt.HandOf).Lured : 0;   // and so does what a ruse has won (Systems.Ruses)
        bt.Attacker = SideOf(w, attacker, defender, systemId, defending: false);
        bt.Defender = SideOf(w, defender, attacker, systemId, defending: ground);
        if (bt.HandOf.Length > 0 && bt.Involves(bt.HandOf)) { bt.Side(bt.HandOf).Book = book; bt.Other(bt.HandOf).Lured = lured; }
        var kept = bt.DrawnNotes >= 0 && bt.DrawnNotes <= bt.Notes.Count ? bt.Notes.Skip(bt.DrawnNotes).ToList() : new List<string>();   // what was noted since the lines were last drawn
        bt.Notes.Clear();
        if (ground) bt.Notes.Add($"{NameOf(w, bt.Defender)} fought on {GroundSays(w, systemId, defender)}");
        foreach (var side in new[] { bt.Attacker, bt.Defender })
        {
            var here = Here(w, side.HouseId, systemId);
            int ready = here.Count == 0 ? 0 : (int)here.Average(f => f.Readiness);
            bt.Notes.Add($"{NameOf(w, side)}: " + LedSays(w, here) + $", readiness {ready}"
                + (here.Any(f => f.Supply < _rules.SupplyLow) ? ", short of supply" : "") + (here.Any(f => f.Loadout == "torpedoes") ? ", torpedoes loaded" : ""));
        }
        // the staff's chance from the weights the rounds strike with, and the admirals' tactics, which every blow counts (the war gamer's W-5,
        // the Paradox player's P-4: "99 in 100 for 15.9 against 12.2, my tactics 1 against their 7")
        bt.Chance = ChanceWith(bt.Attacker.Weight(), bt.Attacker.Tactics, bt.Defender.Weight(), bt.Defender.Tactics);
        bt.DrawnNotes = bt.Notes.Count; bt.Notes.AddRange(kept);
        bt.Length = JoinedBattle.LengthFor(bt.Attacker.Hulls, bt.Defender.Hulls); foreach (var s in new[] { bt.Attacker, bt.Defender }) s.CanDress = bt.Length > JoinedBattle.RoundCount;
        Lanes.Form(bt.Attacker); Lanes.Form(bt.Defender); PlaceTheirFlag(bt);
        TheirReserve(bt); if (back == LineOut.Held && bt.Side(bt.HandOf) is { } mine && mine.Hulls >= LineOut.ReserveFrom) mine.Reserve = back;
    }

    /// <summary>Whether a side's line, drawn now, would differ from the one drawn when the battle was joined: an admiral put over a fleet of it,
    /// or taken off one, its readiness or its commander's skill changed (the playtest of 2026-12, B4: "x1.28 for Dorn commanding" a squadron
    /// the player had taken over, and "no admiral aboard" one Dorn commanded).</summary>
    private bool Restaffed(World w, JoinedBattle b, BattleSide s, bool defending)
    {
        var now = SideOf(w, s.HouseId, b.Other(s.HouseId).HouseId, b.SystemId, defending);
        return now.CommanderId != s.CommanderId || now.Tactics != s.Tactics || now.Style != s.Style || now.CaptainName != s.CaptainName || !now.Makeup.SequenceEqual(s.Makeup) || Math.Abs(now.Support - s.Support) > 0.01;
    }

    /// <summary>Who leads a line, and who commands under them, in words: "led by Bryn Ashe (tactics 6), with Kessa Vane (tactics 4) and
    /// Captain Idris Callow (the company's captain, tactics 3) commanding their own ships under him". One answer, the one the window, the
    /// sums and the record give (round 3, the war gamer's 5).</summary>
    private static string LedSays(World w, List<Fleet> here)
    {
        var (c, hired, _) = Lead(w, here);
        string Says(Character x) => $"{x.Name} ({(here.Any(f => f.CaptainId == x.Id && f.AdmiralId != x.Id) ? "its captain, " : "")}tactics {x.Skill("tactics")}{(x.Flags.Contains(FlagFlag) ? ", from the flag" : "")})";
        string Cap(FreeCompany fc) => $"Captain {fc.CaptainName} (the company's captain, tactics {fc.CaptainTactics})";
        if (c == null && hired == null) return "no admiral aboard";
        var others = new List<string>();
        foreach (var f in here.Where(f => f.Strength > 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal))
        {
            var o = Commander(w, f);
            if (o != null) { if (o != c && !others.Contains(Says(o))) others.Add(Says(o)); }
            else if (CompanyCaptain(w, new[] { f }) is { } fc && fc != hired && !others.Contains(Cap(fc))) others.Add(Cap(fc));
        }
        string lead = c != null ? Says(c) : Cap(hired!);
        string under = c != null ? Pronoun.Him(c) : hired!.CaptainSex == "female" ? "her" : hired.CaptainSex == "male" ? "him" : "them";
        return $"led by {lead}" + (others.Count > 0 ? $", with {SenateSystem.AndList(others)} commanding their own ships under {under}" : "");
    }

    /// <summary>Who leads a line of fleets in battle (docs/MILITARY.md, "Who leads a battle"): a commander set to command from the flag, where
    /// one is in it (the house's choice); else the best tactician in it, admiral, captain or a free company's own captain; on a tie the one with
    /// the more hulls under them. The fleet they lead (the line's tactic is its order of battle). <paramref name="except"/>: one who has fallen.
    /// Before round 3 it was the commander of the largest fleet, whoever else stood in the line (the war gamer: "Captain Idris Callow (tactics
    /// 3) leads 21 hulls while Bryn Ashe (6) and Kessa (4, set as the flag) are present").</summary>
    public static (Character? C, FreeCompany? Hired, Fleet? Fleet) Lead(World w, IEnumerable<Fleet> fleets, string? except = null)
    {
        var best = ((Character?)null, (FreeCompany?)null, (Fleet?)null); int bestTac = -1; bool bestFlag = false; int bestHulls = -1;
        foreach (var f in fleets.Where(f => f.Strength > 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal))
        {
            var c = Commander(w, f);
            if (c != null && (c.Id == except || Captive(c))) { var other = c.Id == f.AdmiralId ? CaptainOf(w, f) : AdmiralOf(w, f); c = other != null && other.Id != except && !Captive(other) ? other : null; }
            var fc = c == null && except == null ? CompanyCaptain(w, new[] { f }) : null;
            if (c == null && fc == null) continue;
            int tac = c?.Skill("tactics") ?? fc!.CaptainTactics; bool flag = c != null && (c.Flags.Contains(FlagFlag) || c.Id == w.ProtagonistId && c.Flags.Contains(FrontFlag));   // the head who chose to lead, from the flag or the front, leads: no hired captain is put over them
            bool better = best.Item3 == null || (flag && !bestFlag) || (flag == bestFlag && (tac > bestTac || (tac == bestTac && f.Strength > bestHulls)));
            if (better) { best = (c, fc, f); bestTac = tac; bestFlag = flag; bestHulls = f.Strength; }
        }
        return best;
    }

    /// <summary>The fleets a side's line is made of, that still stand in the battle's system: those its hulls are of (a save from before:
    /// every fleet of the house there).</summary>
    public static List<Fleet> LineFleets(World w, JoinedBattle b, BattleSide s) => s.Fleets.Count == 0 ? Here(w, s.HouseId, b.SystemId)
        : s.Fleets.Distinct().Select(id => w.Fleets.GetValueOrDefault(id)).Where(f => f != null && !f.Moving && f.SystemId == b.SystemId).Select(f => f!).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();

    /// <summary>Every battle joined, mustered again (<see cref="Muster"/>): after an order that may have moved a fleet into a battle's line
    /// or out of it (a free company hired away). Battles a side has left before a shot was fired are struck out.</summary>
    public void MusterAll(World w)
    {
        foreach (var b in w.Joined.OrderBy(b => b.Id, StringComparer.Ordinal).ToList()) Muster(w, b);
    }

    /// <summary>A battle joined between two sides that are no longer at war is not fought: the fleets stand down at the peace, whoever made
    /// it and however it ended (the playtest of 2026-12, B7: a battle with the Vashti "joined" a year after they sued, a company that had left
    /// the house's service in its line and the campaign of an ended war in its sums). One whose rounds have begun is fought out.</summary>
    public static void StandDown(World w)
    {
        foreach (var b in w.Joined.Where(b => b.Rounds.Count == 0 && !w.AtWar(b.Attacker.HouseId, b.Defender.HouseId)).OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            w.Joined.Remove(b);
            w.Log($"The battle joined at {b.Place} was not fought: {NameOf(w, b.Attacker)} and {NameOf(w, b.Defender)} were at peace, and the fleets stand down.");
        }
    }

    /// <summary>Reinforcements and departures (docs/MILITARY.md, "Reinforcements"; round 3, the war gamer's 1 and 7): a battle's line is every
    /// fleet of its house that stands in the system, and no other. Before the first round the lines are drawn again with the fleets there
    /// now, and the staff's chance with them. Once a round is fought, a fleet that comes joins the end of its line (its hulls are lost last)
    /// and is counted in every round after; a fleet that has gone takes the hulls of it not yet lost out of the line. A side with no hull left
    /// before a shot is fired has no battle to fight: the battle is struck out. Returns what changed, in words (the battle's notes have it too).</summary>
    public List<string> Muster(World w, JoinedBattle b)
    {
        var said = new List<string>();
        if (b.Over || !w.Joined.Contains(b)) return said;
        if (b.Rounds.Count == 0 && !w.AtWar(b.Attacker.HouseId, b.Defender.HouseId)) { StandDown(w); return said; }   // the war is over: no battle (B7)
        if ((b.Attacker.Fleets.Count == 0 && b.Attacker.Worth.Count > 0) || (b.Defender.Fleets.Count == 0 && b.Defender.Worth.Count > 0)) return said;   // a save from before: its line is not known by fleet
        string Nm(string h) => b.Involves(h) ? NameOf(w, b.Side(h)) : w.House(h)?.Name ?? h;
        string when = b.Rounds.Count == 0 ? "before a shot was fired" : $"after round {b.Rounds.Count}";
        var changes = new List<(BattleSide S, List<Fleet> Come, HashSet<string> Gone)>();
        foreach (var s in new[] { b.Attacker, b.Defender })
        {
            var here = Here(w, s.HouseId, b.SystemId).Where(f => f.Strength > 0 && !f.IsAway).ToList();
            var inLine = s.Fleets.ToHashSet(StringComparer.Ordinal);
            var come = here.Where(f => !inLine.Contains(f.Id)).ToList();
            var gone = inLine.Where(id => !here.Any(f => f.Id == id)).ToHashSet(StringComparer.Ordinal);
            if (come.Count > 0 || gone.Count > 0) changes.Add((s, come, gone));
        }
        if (changes.Count == 0)
        {
            // before a shot is fired the sums read the admirals as they stand: one given a fleet of the line since the battle was joined
            // (a battle waited through the turn of the year, and the commands were changed) commands it in the sums and the window
            if (b.Rounds.Count == 0)
            {
                bool ground = TerritoryOwner(w, b.SystemId) == b.Defender.HouseId;
                if (Restaffed(w, b, b.Attacker, false) || Restaffed(w, b, b.Defender, ground))
                {
                    Draw(w, b, b.Attacker.HouseId, b.Defender.HouseId, ground);
                    said.Add("The lines were drawn again before a shot was fired, with the admirals as they stand now");
                    b.Notes.Add(said[^1]);
                }
            }
            return said;
        }
        var turned = new HashSet<string>(StringComparer.Ordinal);   // a fleet that left one line for the other: said once
        foreach (var (s, come, gone) in changes)
            foreach (var id in gone.OrderBy(x => x, StringComparer.Ordinal))
            {
                var f = w.Fleets.GetValueOrDefault(id); string name = f?.Name ?? "A squadron";
                if (f != null && f.OwnerId == b.Other(s.HouseId).HouseId && f.SystemId == b.SystemId && !f.Moving)
                { turned.Add(id); said.Add($"{name} changed sides {when}: hired by {Nm(f.OwnerId)}, it left {Nm(s.HouseId)}'s line for {Nm(f.OwnerId)}'s"); }
                else said.Add($"{name} left {Nm(s.HouseId)}'s line {when}" + (f != null && f.OwnerId != s.HouseId ? $": it serves {Nm(f.OwnerId)} now" : ""));
            }
        foreach (var (s, come, gone) in changes)
            foreach (var f in come.Where(f => !turned.Contains(f.Id)))
                said.Add($"{f.Name} joined {Nm(s.HouseId)}'s line {when}, {Counted.Hulls(f.Strength)}");
        if (b.Rounds.Count == 0)
        {
            string att = b.Attacker.HouseId, def = b.Defender.HouseId;
            string? none = StrengthAt(w, att, b.SystemId) == 0 ? att : StrengthAt(w, def, b.SystemId) == 0 ? def : null;
            if (none != null)
            {
                w.Joined.Remove(b);
                w.Log($"The battle at {b.Place} was not fought: {string.Join("; ", said)}, and {Nm(none)} had no hull left in the line.");
                if (w.Protagonist?.HouseId is { } mine && b.Involves(mine))
                    w.Tell("info", $"The battle at {b.Place} will not be fought: {string.Join("; ", said)}. {(none == mine ? "Your house has" : Nm(none) + " has")} no hull left there", "military", b.Other(mine).HouseId);
                return said;
            }
            Draw(w, b, att, def, TerritoryOwner(w, b.SystemId) == def);   // the lines drawn again, and the staff's chance with them
            b.Notes.AddRange(said);
            return said;
        }
        foreach (var (s, come, gone) in changes)
        {
            int removed = 0;
            for (int i = Math.Min(s.Worth.Count, s.Fleets.Count) - 1; i >= s.Lost; i--)
            {
                if (!gone.Contains(s.Fleets[i])) continue;
                if (i == s.Lost) s.Damage = 0;   // the damaged hull went with its fleet
                s.Worth.RemoveAt(i); s.Fleets.RemoveAt(i); if (i < s.Classes.Count) s.Classes.RemoveAt(i); if (i < s.Names.Count) s.Names.RemoveAt(i);
                if (i < s.LaneOf.Count) s.LaneOf.RemoveAt(i); if (i < s.Places.Count) s.Places.RemoveAt(i);
                removed++;
            }
            s.Hulls -= removed; s.Left -= removed;
            if (come.Count == 0) continue;
            var line = LineOf(w, s.HouseId, b.SystemId, come, defending: s == b.Defender && TerritoryOwner(w, b.SystemId) == s.HouseId);
            s.Worth.AddRange(line.Worth); s.Classes.AddRange(line.Classes); s.Names.AddRange(line.Names); s.Fleets.AddRange(line.Fleets);
            s.Hulls += line.Worth.Count; s.Left += line.Worth.Count; Lanes.Form(s);
            foreach (var f in come) s.Joined.Add($"{f.Name}, {Counted.Hulls(f.Strength)}, {when}");
            s.Makeup.AddRange(line.Makeup.Where(m => !m.StartsWith("×", StringComparison.Ordinal)).Select(m => $"{m} (joined {when}: not in the opening odds)"));
        }
        b.Notes.AddRange(said);
        return said;
    }

    /// <summary>What a side's admiral's tactics over the other's add to each of its blows (<see cref="SkillPerPoint"/> a point), as a factor.</summary>
    public static double TacticsEdge(int mine, int theirs) => 1 + SkillPerPoint * Math.Max(0, mine - theirs);
    /// <summary>The staff's chance from two weights and two admirals' tactics: the weights as the rounds strike with them, each by what its
    /// admiral's tactics over the other's add to its blows. The one figure the battle window, the forecast and the record all show.</summary>
    public static int ChanceWith(double pa, int ta, double pd, int td) => ChanceOf(pa * TacticsEdge(ta, td), pd * TacticsEdge(td, ta));
    /// <summary>The staff's chance of a battle not yet joined, from the weights and the admirals the rounds will strike with, as
    /// <see cref="Engage"/> reckons it at the year's end (round 1, D-10: the forecast's figure is the battle's).</summary>
    public int ForecastChance(World w, string systemId, string me, string enemy)
    {
        string? owner = TerritoryOwner(w, systemId);
        var mine = SideOf(w, me, enemy, systemId, defending: owner == me);
        var theirs = SideOf(w, enemy, me, systemId, defending: owner == enemy);
        return ChanceWith(mine.Weight(), mine.Tactics, theirs.Weight(), theirs.Tactics);
    }

    /// <summary>A fleet standing in a system with a fleet of a house it is at war with holds there to fight at the year's end: a house's own
    /// order does not take it away first (round 1, D-10: "Battle at Ember Shoal at the year's end, 99 in a hundred"; then no battle was
    /// fought, and it was joined a year later). The lawless are not held: they roam whether a war stands or not.</summary>
    public static bool HoldsToFight(World w, Fleet f) =>
        !f.Moving && !f.IsAway && f.Strength > 0 && f.OwnerId != "pirates" && (w.Wars.Count > 0 || w.Nations.Any(n => n.AtWar && n.OnMap))
        && w.Fleets.Values.Any(x => x.SystemId == f.SystemId && !x.Moving && !x.IsAway && x.Strength > 0 && x.OwnerId != f.OwnerId && x.OwnerId != "pirates" && w.AtWar(x.OwnerId, f.OwnerId));

    /// <summary>The tactics of the one who would lead these fleets in battle (<see cref="Lead"/>), or 0.</summary>
    public static int LeadTactics(World w, IEnumerable<Fleet> fleets)
    {
        var (c, hired, _) = Lead(w, fleets);
        return c?.Skill("tactics") ?? hired?.CaptainTactics ?? 0;
    }

    /// <summary>The free company among these fleets that is led by its own captain, having no admiral or captain of the employer's aboard
    /// (round 2, I-02: "'Captain Bryn Ashe ... commands it' and 'No admiral and no captain: it fights at 85 in a hundred'"): its captain
    /// commands it in battle, and is named and counted as an admiral is.</summary>
    public static FreeCompany? CompanyCaptain(World w, IEnumerable<Fleet> fleets) =>
        fleets.Where(f => f.Company.Length > 0 && Commander(w, f) == null).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal)
            .Select(f => w.FreeCompanies.TryGetValue(f.Company, out var fc) && fc.CaptainName.Length > 0 ? fc : null).FirstOrDefault(fc => fc != null);

    /// <summary>The staff's chance in words, seen from one side: what each side weighs and what it is made of, the admirals' tactics, and how
    /// they combine into the figure (the war gamer's W-5 and the Paradox player's P-4: "a figure I can believe, or its working on hover").</summary>
    public static List<string> ChanceWorking(World w, JoinedBattle b, string viewer)
    {
        var me = b.Side(viewer); var them = b.Other(viewer); bool att = b.Attacker.HouseId == viewer;
        string foe = NameOf(w, them);
        // what the staff reckoned with before a shot was fired: a commander's fall or a late arrival does not rewrite it (round 3, the war gamer's 6)
        var lines = new List<string> { $"Your side brings strength {me.WeightAtOpen():0.0}:" };   // "strength" for what a side brings, "damage" for what it takes (round 2, G-07)
        lines.AddRange(me.Makeup.Select(x => "  " + x));
        if (me.Support > 0) lines.Add(me.Wings.Count > 0 ? $"  and {me.Support:0.0} from {WingsSay(w, me)}, in your line" : $"  and {me.Support:0.0} of the guns of the Reach behind you");
        lines.Add($"{foe} brings {them.WeightAtOpen():0.0}:");
        lines.AddRange(them.Makeup.Select(x => "  " + x));
        if (them.Support > 0) lines.Add(them.Wings.Count > 0 ? $"  and {them.Support:0.0} from {WingsSay(w, them)}, in their line" : $"  and {them.Support:0.0} of the guns of the Reach behind them");
        double ka = TacticsEdge(me.TacticsAtOpen, them.TacticsAtOpen), kt = TacticsEdge(them.TacticsAtOpen, me.TacticsAtOpen);
        string Who(BattleSide s) => s.UnledAtOpen ? "no admiral" : $"tactics {s.TacticsAtOpen}";
        lines.Add(ka > 1 ? $"Admirals: yours {Who(me)}, theirs {Who(them)}: your blows strike {Math.Round(100 * (ka - 1))}% harder ({Math.Round(100 * SkillPerPoint)}% a point over theirs)"
            : kt > 1 ? $"Admirals: yours {Who(me)}, theirs {Who(them)}: their blows strike {Math.Round(100 * (kt - 1))}% harder ({Math.Round(100 * SkillPerPoint)}% a point over yours)"
            : $"Admirals: yours {Who(me)}, theirs {Who(them)}: neither strikes harder for it");
        int chance = att ? b.Chance : 100 - b.Chance;
        lines.Add($"So {me.WeightAtOpen() * ka:0.0} against {them.WeightAtOpen() * kt:0.0}: of battles fought out at that ratio by the staff's table, you hold the field in {chance} of 100");
        foreach (var (s, who) in new[] { (me, "your line"), (them, Counted.Whose(foe) + " line") })
            if (s.Joined.Count > 0) lines.Add($"Came to {who} after the first shot, and counted in every round after it: {SenateSystem.AndList(s.Joined)}");
        lines.Add("Not counted: the cards you play and the read before each round (the staff reckons both admirals play as they lean)");
        return lines;
    }

    /// <summary>Whether a house's ships stand in another's line against a foe (docs/MILITARY.md, "Allies in the line"): both at war with it and
    /// not with each other; and the foe is a power from outside the Reach, or one of the two is in the war for the other's sake, by a pact or for
    /// gold, or both are in it for the same third.</summary>
    public static bool StandsWith(World w, string other, string house, string foe)
    {
        if (other == house || other == foe || w.Foreign(other) || w.Foreign(house) || !w.AtWar(other, foe) || !w.AtWar(house, foe) || w.AtWar(other, house)) return false;
        if (w.Foreign(foe)) return true;
        string For(string h) => w.Wars.FirstOrDefault(x => x.Between(h, foe)) is { ForAlly.Length: > 0 } x && x.HouseA == h ? x.ForAlly : "";
        string a = For(other), b = For(house); return a == house || b == other || (a.Length > 0 && a == b);
    }
    /// <summary>The houses whose ships lie in a system and would stand in a house's line there against a foe.</summary>
    public static List<string> Beside(World w, string house, string foe, string systemId) =>
        w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.SystemId == systemId && f.Strength > 0).Select(f => f.OwnerId).Distinct().Where(h => StandsWith(w, h, house, foe)).OrderBy(h => h, StringComparer.Ordinal).ToList();
    /// <summary>"4 hulls of House Voss and 2 of House Brandt": the allies in a line, in words; "" for none.</summary>
    public static string WingsSay(World w, BattleSide s) => s.Wings.Count == 0 ? "" : SenateSystem.AndList(s.Wings.Select(x => $"{Counted.Hulls(x.Classes.Count)} of {w.House(x.HouseId)?.Name ?? x.HouseId}").ToList());

    private BattleSide SideOf(World w, string house, string foe, string systemId, bool defending)
    {
        var here = Here(w, house, systemId);
        var (c, hired, led) = Lead(w, here);   // the flag, or the best commander in the line (round 3, the war gamer's 5); a free company's own captain counts (round 2, I-02)
        var lead = led ?? here.OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        var t = w.House(house)?.Treasury;
        // the other houses of the Reach in the system lend their guns against a power from outside; the losses are the leader's
        // so does a house in a war of the Reach for the sake of the one whose line it is, or for whose sake that one is in it (StandsWith)
        var wings = Beside(w, house, foe, systemId);
        double behind = wings.Sum(h => Power(w, h, systemId, defending: false, tactics: false));
        var line = LineOf(w, house, systemId, here, defending);
        var s = new BattleSide
        {
            HouseId = house, Called = house == PirateSystem.HouseId && lead != null ? Banded(lead.Name) : "", Worth = line.Worth, Classes = line.Classes, Names = line.Names, Fleets = line.Fleets, Makeup = line.Makeup, Support = behind,
            Wings = wings.Select(h => new AllyWing { HouseId = h, Classes = Here(w, h, systemId).SelectMany(f => Composition(f).SelectMany(k => Enumerable.Repeat(k.cls.Id, k.count))).ToList() }).ToList(), Unled = c == null && hired == null,
            CommanderId = c?.Id ?? "", Tactics = c?.Skill("tactics") ?? hired?.CaptainTactics ?? 0, CaptainName = hired?.CaptainName ?? "", CaptainSex = hired?.CaptainSex ?? "",
            Style = c == null ? "" : c.Flags.Contains(FrontFlag) ? "front" : c.Flags.Contains(FlagFlag) ? "flag" : "",
            Doctrine = lead?.Stance is { Length: > 0 } st && BattleTactics.Known(st) ? st : BattleTactics.Line,
            CanBoard = (t?.Manpower ?? 0) >= _rules.BoardingManpower,
            CanTorpedo = here.Any(f => f.Loadout == "torpedoes") && (t?.Isotopes ?? 0) > 0,
        };
        s.Hulls = s.Left = s.Worth.Count;
        s.OpenTactics = s.Tactics; s.OpenUnled = s.Unled; s.OpenWeight = s.Weight();
        return s;
    }

    /// <summary>What each hull of a side weighs, in the order the wrecks are counted (<see cref="ApplyLosses"/>): its class's attack or defence
    /// × the fleet's readiness, commander, captain, veterancy and depth (not its order of battle, which is the tactic now) × the house's
    /// ground, flag, campaign and temper. They sum to the side's power.</summary>
    /// <para>Beside the weights, each hull's class and its name in the same order, and what the side's weight is made of, a line a fleet and
    /// one for the house (the staff's working, <see cref="ChanceWorking"/>).</para>
    private (List<double> Worth, List<string> Classes, List<string> Names, List<string> Fleets, List<string> Makeup) LineOf(World w, string houseId, string systemId, List<Fleet> here, bool defending)
    {
        double house = HouseFactor(w, houseId, systemId, defending);
        var per = here.ToDictionary(f => f.Id, f => (0.5 + f.Readiness / 200.0) * AdmiralFactor(w, f) * CaptainFactor(w, f) * (1 + f.Veterancy * _rules.VeterancyBonus) * DepthFactor(w, f, tactics: false) * house);
        var ships = here.ToDictionary(f => f.Id, f => f.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value));
        var strength = here.ToDictionary(f => f.Id, f => f.Strength);
        var list = new List<double>(); var classes = new List<string>(); var names = new List<string>(); var ids = new List<string>();
        while (true)
        {
            var f = here.Where(f => strength[f.Id] > 0).OrderByDescending(f => strength[f.Id]).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (f == null) break;
            var cls = DefaultClass; var left = ships[f.Id]; int k;
            if (f.Ships.Count > 0)
            {
                if (left.Count == 0) { strength[f.Id] = 0; continue; }
                var key = left.OrderByDescending(k => k.Value).ThenBy(k => Class(k.Key).Attack).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
                left[key] -= 1; k = left[key]; if (left[key] == 0) left.Remove(key);
                strength[f.Id] = left.Values.Sum(); cls = Class(key);
                classes.Add(key);
            }
            else { strength[f.Id] -= 1; k = strength[f.Id]; classes.Add(cls.Id); }
            names.Add(HullBook.Name(w, f.Id, classes[^1], k));   // the last of a class goes first, so the names of those left stand (each kept for life: HullBook)
            list.Add((defending ? cls.Defense : cls.Attack) * per[f.Id]); ids.Add(f.Id);
        }
        var makeup = new List<string>();
        foreach (var f in here.Where(f => f.Strength > 0))
        {
            var parts = new List<string>();
            void Part(double k, string what) { if (Math.Abs(k - 1) > 0.005) parts.Add($"× {k:0.00} {what}"); }
            Part(0.5 + f.Readiness / 200.0, $"for readiness {f.Readiness}");
            var cmd = Commander(w, f);
            Part(AdmiralFactor(w, f), cmd != null ? $"for {cmd.Name} commanding ({CommandSays(cmd)})" : CompanyCaptain(w, new[] { f }) is { } fc ? $"for Captain {fc.CaptainName}, the company's captain, commanding" : "with no admiral aboard");
            Part(CaptainFactor(w, f), "for the captain's gunnery");
            Part(1 + f.Veterancy * _rules.VeterancyBonus, $"for veterancy {f.Veterancy}");
            Part(DepthFactor(w, f, tactics: false), "for " + string.Join(", ", DepthSays(w, f)));
            double byClass = Composition(f).Sum(c => c.count * (defending ? c.cls.Defense : c.cls.Attack));
            string made = string.Join(" and ", Composition(f).Select(c => Counted.Of(c.count, c.cls.Name.ToLowerInvariant())));
            makeup.Add($"{f.Name}: {made}, {(defending ? "defence" : "attack")} {byClass:0} by class" + (parts.Count > 0 ? ", " + string.Join(", ", parts) : "")
                + $": {byClass * per[f.Id] / house:0.0}");
        }
        var houseParts = HouseSays(w, houseId, systemId, defending);
        if (houseParts.Count > 0) makeup.Add($"× {house:0.00} for the house: {string.Join(", ", houseParts)}");
        return (list, classes, names, ids, makeup);
    }

    /// <summary>What a fleet's state does to its weight in a battle in rounds, in words (the parts of <see cref="DepthFactor"/> without the tactics).</summary>
    private List<string> DepthSays(World w, Fleet f)
    {
        var said = new List<string>(); var c = Commander(w, f);
        if (c is { Alive: true })
        {
            if (c.Flags.Contains(FrontFlag)) said.Add(c.Flags.Contains(AchillesFlag) ? "a commander at the front, spoken of as Achilles" : "a commander at the front");
            if (f.Strength > CommandCap(c)) said.Add("more hulls than its commander can handle");
            if (c.Flags.Contains(ShipsKnownChar)) said.Add("its order of battle counted at a parley");
        }
        if (f.Supply < _rules.SupplyLow) said.Add("short of supply");
        if (f.Loyalty < _rules.LoyaltyRefuse) said.Add("restive crews");
        return said.Count == 0 ? new List<string> { "its state" } : said;
    }

    /// <summary>What the house lends every fleet of it in the system, in words (the parts of <see cref="HouseFactor"/>).</summary>
    private List<string> HouseSays(World w, string houseId, string systemId, bool defending)
    {
        var said = new List<string>();
        if (defending) said.Add(GroundSays(w, systemId, houseId));
        double flag = FlagFactor(w, houseId); if (flag > 0 && FlagCommander(w, houseId) is { } fc) said.Add($"{fc.Name} at the flag, tactics {fc.Skill("tactics")} at {FlagRule}, +{Math.Round(100 * flag)}%");
        if (CampaignTarget(w, houseId) is { } target && w.Galaxy != null && (target == systemId || w.Galaxy.Hops(target, systemId) is > 0 and var cd && cd <= _rules.CampaignRange)) said.Add($"its campaign +{Math.Round(100 * _rules.CampaignBonus)}%");
        if (w.NationOfHouse(houseId) is { Mettle: > 0 } nation && nation.Mettle != 100) said.Add($"its temper ({nation.Mettle} in 100)");
        return said;
    }

    /// <summary>Bring a house's hull names to its fleets (HullBook): before a battle is joined, and as the year turns.</summary>
    public void NameHulls(World w, string houseId) => HullBook.Sync(w, houseId, _classes.Words, DefaultClass.Id);
    public void NameHulls(World w) => HullBook.SyncAll(w, _classes.Words, DefaultClass.Id);

    /// <summary>The tactics a side may play now: the press and withdrawal always; the line and skirmish once a battle; boarding once, while the
    /// house has the manpower; torpedoes once, with a fleet loaded with them and an isotope in store.</summary>
    public List<string> Hand(World? w, BattleSide s)
    {
        var t = w?.House(s.HouseId)?.Treasury;
        var hand = new List<string> { BattleTactics.Press };
        if (!s.Spent.Contains(BattleTactics.Line)) hand.Add(BattleTactics.Line);
        if (!s.Spent.Contains(BattleTactics.Skirmish)) hand.Add(BattleTactics.Skirmish);
        if (s.CanBoard && !s.Spent.Contains(BattleTactics.Boarding) && (w == null || (t?.Manpower ?? 0) >= _rules.BoardingManpower)) hand.Add(BattleTactics.Boarding);
        if (s.CanTorpedo && !s.Spent.Contains(BattleTactics.Torpedoes) && (w == null || (t?.Isotopes ?? 0) > 0)) hand.Add(BattleTactics.Torpedoes);
        if (s.CanDress && !s.Spent.Contains(BattleTactics.Dress)) hand.Add(BattleTactics.Dress);
        hand.Add(BattleTactics.Withdraw);
        return hand;
    }

    /// <summary>Why a side may not play a tactic now, or null.</summary>
    public string? TacticRefusal(World w, BattleSide s, string tactic)
    {
        if (!BattleTactics.Known(tactic)) return "no such tactic";
        if (Hand(w, s).Contains(tactic)) return null;
        if (s.Spent.Contains(tactic) && s.CanDress && tactic is BattleTactics.Line or BattleTactics.Skirmish) return $"{BattleTactics.Card(tactic).Name} has been played: the ships are ready for it again after two more rounds, or as soon as the line is dressed";
        if (s.Spent.Contains(tactic)) return $"{BattleTactics.Card(tactic).Name} is played once a battle, and it has been played";
        return tactic switch
        {
            BattleTactics.Boarding => $"boarding takes {_rules.BoardingManpower} manpower, and the house has {w.House(s.HouseId)?.Treasury.Manpower ?? 0}",
            BattleTactics.Torpedoes => s.CanTorpedo ? "there is no isotope in store for the torpedoes" : "no fleet here is loaded with torpedoes, with an isotope in store",
            BattleTactics.Dress => "a battle of three rounds leaves no time for it",
            _ => "it is not in the hand",
        };
    }

    /// <summary>What an admiral is minded to play this round, as weights over the hand: their order of battle, their temper (the bold
    /// press, the careful hold the line), torpedoes early, the press when far the stronger and skirmish when the weaker, an answer to what
    /// the other side played in the last round; a skilled admiral
    /// (tactics 4 or more, or a Tactician) plays against what the other side most likely plays; and a beaten side withdraws.</summary>
    public List<(string Tactic, double Weight)> Leanings(World? w, JoinedBattle b, bool attacker, bool lookAhead = true)
    {
        if ((attacker ? b.Attacker : b.Defender).Lured == b.Rounds.Count + 1) return new() { (BattleTactics.Press, 1) };   // led on by a feigned retreat (Systems.Ruses)
        var me = attacker ? b.Attacker : b.Defender; var them = attacker ? b.Defender : b.Attacker;
        var hand = Hand(w, me);
        var c = me.CommanderId.Length > 0 ? w?.Char(me.CommanderId) : null;
        bool bold = Bold(c), careful = Careful(c);
        int n = b.Rounds.Count + 1;
        double ratio = me.Power() / Math.Max(1e-9, them.Power());
        var lean = hand.ToDictionary(t => t, t => t == BattleTactics.Withdraw ? 0.0 : 1.0);
        void Add(string t, double x) { if (t != BattleTactics.Withdraw && lean.ContainsKey(t)) lean[t] += x; }
        Add(me.Doctrine == BattleTactics.Boarding && !lean.ContainsKey(BattleTactics.Boarding) ? BattleTactics.Press : me.Doctrine, 2);
        if (bold) Add(BattleTactics.Press, 1);
        if (careful) Add(BattleTactics.Line, 1);
        Add(LineOut.Favoured(b.Ground), 1);   // the ground, as any admiral reads it
        if (n == 1) Add(BattleTactics.Torpedoes, 2);
        if (ratio > 1.5) Add(BattleTactics.Press, 1);
        if (ratio < 0.8) Add(BattleTactics.Skirmish, 1);
        if (b.Rounds.Count > 0) { var last = b.Rounds[^1]; Add(BattleTactics.Counter(attacker ? last.DefenderTactic : last.AttackerTactic), 1); }   // an answer to what the other played last
        if (lookAhead && (me.Tactics >= 4 || c?.AptitudeTraits.Contains("Tactician") == true))
        {
            var theirs = Leanings(w, b, !attacker, lookAhead: false);
            Add(BattleTactics.Counter(theirs.OrderByDescending(x => x.Weight).First().Tactic), 2);
        }
        // one whose card has been caught by the right answer this battle knows that they are being read, and stops keeping to their habits (26 December 2026: a player
        // who answered every read won 87 even battles in 100)
        if (b.Rounds.Any(r => r.Edge == (attacker ? -1 : 1))) foreach (var t in hand) if (t != BattleTactics.Withdraw) lean[t] = 1 + (lean[t] - 1) * CaughtKeeps;
        // an admiral plays to the ships they have; and dresses a line that needs it, and hardly one that does not
        foreach (var t in hand) if (t != BattleTactics.Withdraw) lean[t] *= Math.Pow(ShipRoles.Of(me, t), 3);
        if (lean.ContainsKey(BattleTactics.Dress)) lean[BattleTactics.Dress] = n == 1 || n == b.Length ? 0 : 0.25 + (me.Shaken.Count > 0 ? 0.8 : 0) + (me.GunsHit ? 0.8 : 0) + (me.Spent.Count >= 2 ? 0.5 : 0);
        double breakAt = bold ? 0.25 : careful ? 0.5 : 0.35;
        if (n >= 2 && ratio < breakAt) lean[BattleTactics.Withdraw] = 3;
        return hand.Select(t => (t, lean[t])).ToList();
    }

    private static string Pick(List<(string Tactic, double Weight)> lean, double u)
    {
        double total = lean.Sum(x => x.Weight); if (total <= 0) return lean[0].Tactic;
        double r = u * total;
        foreach (var (t, x) in lean) { r -= x; if (r < 0) return t; }
        return lean.Last(x => x.Weight > 0).Tactic;
    }

    /// <summary>The read of the other admiral before a round: the tactic they favour and how likely, in ten. It names their true pick as often as
    /// the house's intelligence and its admiral's tactics against theirs allow (<see cref="Reliability"/>), and otherwise a pick drawn from
    /// their leanings; the figure is honest either way: of the reads that say "about 6 in 10", six come true.</summary>
    /// <para>A side with no admiral (none aboard, or the one who led it fallen with none to take over) is read as its captains (the reader of
    /// science fiction's S-10: "'No admiral aboard' on their side, and 'Their admiral favours torpedoes'").</para>
    /// <para>"Favours" is said only of a settled habit: the card read is their likeliest and at least 4 in 10; otherwise the read says there is
    /// none ("Their admiral has no settled habit: boarding at most, about 2 in 10"), the war gamer's W-28 (round 2, G-06).</para>
    public sealed record BattleRead(string Tactic, int InTen, double Reliability, List<string> Why, bool Led = true, bool Likeliest = true)
    {
        public const int SettledAt = 4;
        public bool Settled => Likeliest && InTen >= SettledAt;
        public string Says => Reliability >= 1
            ? $"You know what is coming: {(Led ? "their admiral will play" : "their captains will play")} {BattleTactics.Card(Tactic).Favours}"
            : Settled
            ? $"Their {(Led ? "admiral favours" : "captains favour")} {BattleTactics.Card(Tactic).Favours} (about {InTen} in 10)"
            : InTen >= SettledAt + 1   // a likely card that is not their habit is said as this round's, not as a habit they have not (the price trend, 2026-12-23: "no settled habit: perhaps skirmish, about 8 in 10")
            ? $"Their {(Led ? "admiral looks" : "captains look")} set on {BattleTactics.Card(Tactic).Favours} this round (about {InTen} in 10), though it is not their habit"
            : $"Their {(Led ? "admiral has" : "captains have")} no settled habit: {(Likeliest ? BattleTactics.Card(Tactic).Favours + " at most" : "perhaps " + BattleTactics.Card(Tactic).Favours)}, about {InTen} in 10";
    }

    public BattleRead ReadOf(World w, JoinedBattle b, string viewer)
    {
        bool att = b.Attacker.HouseId == viewer;
        var why = new List<string>();
        double r = Reliability(w, b, viewer, why);
        var lean = Leanings(w, b, attacker: !att);
        var (shown, inTen, _) = Read(lean, r, b.Seed, b.Rounds.Count + 1, att);
        double top = lean.Max(x => x.Weight), seen = b.Side(viewer).Book || b.Other(viewer).Lured == b.Rounds.Count + 1 ? 0 : SeesYou(b.Other(viewer)); inTen = r >= 1 ? 10 : Math.Max(1, (int)Math.Round(inTen * (1 - seen)));
        if (seen >= 0.1) why.Add($"Their admiral is reading you as well: about {Math.Round(seen * 10):0} times in 10 they see the card you mean to play, and answer it if they can");
        return new BattleRead(shown, inTen, r, why, !b.Other(viewer).Unled, lean.First(x => x.Tactic == shown).Weight >= top - 1e-9);
    }

    // ---------------- the staff's chance as a read (round 2, G-02) ----------------

    /// <summary>The staff's chance as a span by what the other admiral plays this round: "about 69 in 100: 55 if he keeps the line, 80 if he
    /// presses". <see cref="About"/> is the staff's figure before the first shot (the one every screen shows) and, once rounds are fought, the
    /// battle as it stands; <see cref="ByCard"/> is the chance if they play each card they may this round, the rest fought as both admirals
    /// lean. Reckoned by fighting the battle out from where it stands, <see cref="SpanTrials"/> times a card, by draws hashed from the battle:
    /// the same each time it is asked, and after a reload.</summary>
    public sealed record ChanceSpan(int About, List<(string Tactic, int Chance, double Weight)> ByCard)
    {
        public (string Tactic, int Chance) Low => ByCard.Count == 0 ? ("", About) : ByCard.OrderBy(x => x.Chance).ThenBy(x => x.Tactic, StringComparer.Ordinal).Select(x => (x.Tactic, x.Chance)).First();
        public (string Tactic, int Chance) High => ByCard.Count == 0 ? ("", About) : ByCard.OrderByDescending(x => x.Chance).ThenBy(x => x.Tactic, StringComparer.Ordinal).Select(x => (x.Tactic, x.Chance)).First();
        /// <summary>The span is worth saying: what they play moves the chance by three points or more.</summary>
        public bool Matters => High.Chance - Low.Chance >= 3;
    }
    public const int SpanTrials = 160;
    private readonly Dictionary<string, ChanceSpan> _spans = new(StringComparer.Ordinal);

    public ChanceSpan SpanOf(World w, JoinedBattle b, string viewer)
    {
        bool att = b.Attacker.HouseId == viewer;
        string key = $"{b.Id}|{viewer}|{b.Seed}|{b.Rounds.Count}|{b.Attacker.Left}|{b.Defender.Left}|{b.Attacker.Reserve}|{b.Defender.Reserve}|{b.Attacker.Lured}|{b.Defender.Lured}|{b.Attacker.Book}|{b.Defender.Book}";
        if (_spans.TryGetValue(key, out var kept)) return kept;
        if (_spans.Count > 64) _spans.Clear();
        var theirs = Leanings(w, b, attacker: !att);
        double total = theirs.Sum(x => x.Weight);
        var raw = new List<(string Tactic, double P, double Weight)>();
        foreach (var (t, weight) in theirs.Where(x => total > 0 && x.Weight >= 0.1 * total))
        {
            int won = 0;
            for (int k = 0; k < SpanTrials; k++)
            {
                var c = Copy(b, b.Seed ^ Hash($"{b.Id}|span|{b.Rounds.Count}|{t}|{k}"));
                var u = Draws(c.Seed, c.Rounds.Count + 1);
                string mine = Pick(Leanings(null, c, attacker: att), u[att ? UAtt : UDef]);
                AdmiralsSend(c); if (att) Fight(null, c, mine, t, u); else Fight(null, c, t, mine, u);
                FightOutAlone(c);
                if (WinnerOf(c) == viewer) won++;
            }
            raw.Add((t, won / (double)SpanTrials, weight));
        }
        double avg = raw.Count == 0 ? 0.5 : raw.Sum(x => x.P * x.Weight) / raw.Sum(x => x.Weight);
        int about = b.Rounds.Count == 0 && !b.Side(viewer).Book && b.Other(viewer).Lured != 1 ? (att ? b.Chance : 100 - b.Chance) : Math.Clamp((int)Math.Round(100 * avg), 1, 99);
        var span = new ChanceSpan(about, raw.Select(x => (x.Tactic, Math.Clamp((int)Math.Round(about + 100 * (x.P - avg)), 1, 99), x.Weight)).ToList());
        _spans[key] = span;
        return span;
    }

    /// <summary>A battle as it stands, to be fought out by the staff's reckoning on other draws: the sides' state copied, nothing shared that a
    /// round changes.</summary>
    private static JoinedBattle Copy(JoinedBattle b, ulong seed)
    {
        static BattleSide Side(BattleSide s) => new()
        {
            HouseId = s.HouseId, Hulls = s.Hulls, Left = s.Left, Worth = s.Worth, Support = s.Support, Command = s.Command, CommanderId = s.CommanderId, Tactics = s.Tactics, CaptainName = s.CaptainName, CaptainSex = s.CaptainSex,
            Style = s.Style, Doctrine = s.Doctrine, Spent = s.Spent.ToList(), CanBoard = s.CanBoard, CanTorpedo = s.CanTorpedo, Damage = s.Damage, Unled = s.Unled, Prizes = s.Prizes, Reserve = s.Reserve, GunsHit = s.GunsHit, CanDress = s.CanDress, Classes = s.Classes, Shaken = s.Shaken.ToList(), Book = s.Book,
        };
        return new JoinedBattle { Id = b.Id, Turn = b.Turn, SystemId = b.SystemId, Length = b.Length, Seed = seed, Chance = b.Chance, Ground = b.Ground, HandOf = b.HandOf, Attacker = Side(b.Attacker), Defender = Side(b.Defender), Rounds = b.Rounds.ToList(), Withdrew = b.Withdrew };
    }

    /// <summary>The read's arithmetic, by the round's draws: the other admiral's true pick from their leanings, what the read names (the true
    /// pick with chance <paramref name="reliability"/>, else one drawn from the leanings), and the chance in ten that it comes true.</summary>
    public static (string Shown, int InTen, string Truth) Read(List<(string Tactic, double Weight)> otherLeanings, double reliability, ulong seed, int round, bool viewerAttacks)
    {
        var u = Draws(seed, round);
        string truth = Pick(otherLeanings, u[viewerAttacks ? UDef : UAtt]);
        string shown = u[URead] < reliability ? truth : Pick(otherLeanings, u[UReadPick]);
        double total = otherLeanings.Sum(x => x.Weight), p = total <= 0 ? 0 : otherLeanings.First(x => x.Tactic == shown).Weight / total;
        return (shown, Math.Clamp((int)Math.Round(10 * (reliability + (1 - reliability) * p)), 1, 10), truth);
    }

    /// <summary>How often the read names the other admiral's true pick: 10% and 30% of the house's intelligence on their fleets (100 in its own
    /// space, 65 beyond it), 6% a point of tactics the house's admiral has over theirs (less where they have more), and a quarter more where
    /// their order of battle was counted at a parley. Between 5% and 90%.</summary>
    public double Reliability(World w, JoinedBattle b, string viewer, List<string>? why = null)
    {
        var me = b.Side(viewer); var them = b.Other(viewer);
        int conf = w.Fleets.Values.Where(f => f.OwnerId == them.HouseId && !f.Moving && f.SystemId == b.SystemId)
            .Select(f => w.Intel.TryGetValue(f.Id, out var i) ? i.Confidence : 0).DefaultIfEmpty(0).Max();
        conf = Math.Max(conf, TerritoryOwner(w, b.SystemId) == viewer ? _rules.ConfidenceInTerritory : _rules.ConfidenceAdjacent);
        var foe = them.CommanderId.Length > 0 ? w.Char(them.CommanderId) : null;
        bool counted = foe?.Flags.Contains(ShipsKnownChar) == true;
        int edge = me.Tactics - them.Tactics;
        double r = Math.Clamp(0.10 + 0.30 * conf / 100.0 + 0.06 * edge + (counted ? 0.25 : 0), 0.05, 0.9); if (me.Book || them.Lured == b.Rounds.Count + 1) r = 1;
        if (why != null)
        {
            why.Add(conf >= _rules.ConfidenceInTerritory ? $"In your own space the house sees their line whole (intelligence {conf})" : $"Beyond your own space the house sees less of their line (intelligence {conf})");
            why.Add(edge == 0 ? $"Your admiral's tactics match theirs ({me.Tactics})" : $"Your admiral's tactics ({me.Tactics}) against theirs ({them.Tactics}): {(edge > 0 ? "a truer read" : "a poorer read")}");
            if (them.Unled) why.Add("They have no admiral: their captains fight by their order of battle");
            if (me.Book) why.Add("Their signal book is open on your bridge");
            if (counted) why.Add("Their order of battle was counted at a parley");
        }
        return r;
    }

    /// <summary>One round: both tactics shown, the edge, each side's blow (its power now × the tactic's strike × the edge × its admiral's
    /// tactics over the other's × the dice), the hulls each loses (the blow × what its own tactic takes, in the weight of its hulls, the
    /// fraction by chance), prizes for boarding, and a commander who falls.</summary>
    private BattleRound Fight(World? w, JoinedBattle b, string ta, string td, double[] u)
    {
        var A = b.Attacker; var D = b.Defender; int n = b.Rounds.Count + 1;
        Spend(w, A, ta); Spend(w, D, td);
        int edge = BattleTactics.Edge(ta, td);
        var ca = BattleTactics.Card(ta); var cd = BattleTactics.Card(td);
        double da = DiceLow + (DiceHigh - DiceLow) * u[UDiceA], dd = DiceLow + (DiceHigh - DiceLow) * u[UDiceD];
        var howA = new List<string>(); var howD = new List<string>();
        double outA = LineOut.Strikes(A, b.Ground, ta, howA), outD = LineOut.Strikes(D, b.Ground, td, howD);
        // the wings: a round nobody gave a wing an order in is fought as it was before there were any
        foreach (var (s, t) in new[] { (A, ta), (D, td) }) if (t == BattleTactics.Withdraw) s.Orders = new();
        bool winged = A.Orders.Concat(D.Orders).Any(o => o.Length > 0); int flagA = Lanes.FlagIn(A), flagD = Lanes.FlagIn(D);
        List<string> stoodA = Lanes.Stood(A), stoodD = Lanes.Stood(D);
        var (wingA, wingD, wingWon) = WingsFight(b, ta, td);
        if (winged)
        {
            outA *= wingA; outD *= wingD; if (Math.Abs(wingA - 1) > 0.005) howA.Add($"the wings ×{wingA:0.00}"); if (Math.Abs(wingD - 1) > 0.005) howD.Add($"the wings ×{wingD:0.00}");
            // the fire falls hardest on a wing that is beaten: its hulls go first
            for (int l = Lanes.Count - 1; l >= 0; l--) { if (wingWon[l] > 0) Lanes.Expose(D, l); else if (wingWon[l] < 0) Lanes.Expose(A, l); }
        }
        // the ships themselves: each class has cards it is made for and cards it is not, and small ships screen a line from torpedoes
        double shipsA = ShipRoles.Of(A, ta), shipsD = ShipRoles.Of(D, td); outA *= shipsA * b.Pace; outD *= shipsD * b.Pace;
        if (Math.Abs(shipsA - 1) > 0.005) howA.Add($"the ships it was played with ×{shipsA:0.00}"); if (Math.Abs(shipsD - 1) > 0.005) howD.Add($"the ships it was played with ×{shipsD:0.00}");
        if (ta == BattleTactics.Torpedoes && ShipRoles.Screen(D) is < 0.995 and var sd) { outA *= sd; howA.Add($"their screen of small ships ×{sd:0.00}"); }
        if (td == BattleTactics.Torpedoes && ShipRoles.Screen(A) is < 0.995 and var sa) { outD *= sa; howD.Add($"their screen of small ships ×{sa:0.00}"); }
        double blowA = A.Power() * ca.Strike * outA * (1 + RoundEdge * edge) * (1 + SkillPerPoint * Math.Max(0, A.Tactics - D.Tactics)) * da;
        double blowD = D.Power() * cd.Strike * outD * (1 - RoundEdge * edge) * (1 + SkillPerPoint * Math.Max(0, D.Tactics - A.Tactics)) * dd;
        int beforeA = A.Left, beforeD = D.Left;
        // what struck home: the other's blow × what this side's own tactic takes of it; hulls sunk from it whole, the rest carried as damage
        // on the next (the war gamer's W-4: "ten times the blow and an even trade"; it was a roll on the fraction)
        double homeA = blowD * ca.Takes * LineOut.Takes(A), homeD = blowA * cd.Takes * LineOut.Takes(D);
        int lostA = Struck(A, homeA, out double weightA, edge < 0), lostD = Struck(D, homeD, out double weightD, edge > 0);
        var wingLostA = new int[Lanes.Count]; var wingLostD = new int[Lanes.Count];
        for (int i = 0; i < lostA; i++) wingLostA[Lanes.Of(A, A.Lost + i)]++;
        for (int i = 0; i < lostD; i++) wingLostD[Lanes.Of(D, D.Lost + i)]++;
        A.Left -= lostA; D.Left -= lostD;
        int prizes = 0, prizesA = 0, prizesD = 0;
        if (ta == BattleTactics.Boarding) { int p = Fraction(lostD / (double)Math.Max(1, _rules.BoardingCapturePer), u[UPrizeA]); A.Prizes += p; prizes += p; prizesA = p; }
        if (td == BattleTactics.Boarding) { int p = Fraction(lostA / (double)Math.Max(1, _rules.BoardingCapturePer), u[UPrizeD]); D.Prizes += p; prizes += p; prizesD = p; }
        var fell = new List<string>();
        string wasA = A.FallenId, wasD = D.FallenId;
        if (w != null) { Fall(w, b, A, lostA, beforeA, u[UHitA], u[UKillA], fell, D.Aim == LineOut.Flagship, winged && flagA >= 0 && wingWon[flagA] < 0); Fall(w, b, D, lostD, beforeD, u[UHitD], u[UKillD], fell, A.Aim == LineOut.Flagship, winged && flagD >= 0 && wingWon[flagD] > 0); }
        if (ta == BattleTactics.Withdraw) b.Withdrew = "attacker"; else if (td == BattleTactics.Withdraw) b.Withdrew = "defender";   // both: the attacker draws off, and the holder keeps the field
        var r = new BattleRound
        {
            N = n, AttackerTactic = ta, DefenderTactic = td, Edge = edge, AttackerDice = (int)Math.Round(100 * da), DefenderDice = (int)Math.Round(100 * dd),
            AttackerBlow = Math.Round(blowA, 2), DefenderBlow = Math.Round(blowD, 2), AttackerLost = lostA, DefenderLost = lostD, AttackerLeft = A.Left, DefenderLeft = D.Left,
            Fell = string.Join(" ", fell), Prizes = prizes, AttackerPrizes = prizesA, DefenderPrizes = prizesD,
            AttackerStruck = Math.Round(homeA, 2), DefenderStruck = Math.Round(homeD, 2), AttackerDamage = Math.Round(Math.Max(0, A.Damage), 2), DefenderDamage = Math.Round(Math.Max(0, D.Damage), 2),
            AttackerHullWeight = Math.Round(weightA, 2), DefenderHullWeight = Math.Round(weightD, 2),
        };
        r.AttackerHow = string.Join(", ", howA); r.DefenderHow = string.Join(", ", howD); r.AttackerAim = A.Aim; r.DefenderAim = D.Aim; r.AttackerFell = A.FallenId != wasA; r.DefenderFell = D.FallenId != wasD;
        if (winged)
        {
            r.AttackerOrders = stoodA; r.DefenderOrders = stoodD; r.WingWon = wingWon.ToList(); r.AttackerFlag = flagA; r.DefenderFlag = flagD; r.AttackerWingLost = wingLostA.ToList(); r.DefenderWingLost = wingLostD.ToList();
        }
        // a wing that is beaten is shaken for the next round; one that was shaken already steadies, whatever befell it
        A.Shaken = Enumerable.Range(0, Lanes.Count).Where(l => wingWon[l] < 0 && !A.Shaken.Contains(l)).ToList(); D.Shaken = Enumerable.Range(0, Lanes.Count).Where(l => wingWon[l] > 0 && !D.Shaken.Contains(l)).ToList();
        A.Orders = new(); D.Orders = new();
        b.Rounds.Add(r);
        // the reserve that went in is in the line from now on; gun decks hit are slow in the next round, and no longer; a target is picked a round at a time
        A.GunsHit = D.Aim == LineOut.Guns && td != BattleTactics.Withdraw; D.GunsHit = A.Aim == LineOut.Guns && ta != BattleTactics.Withdraw;
        foreach (var s in new[] { A, D }) { if (s.Reserve == LineOut.Held && s.SendNow) { s.Reserve = LineOut.Sent; if (s == A) r.AttackerSent = true; else r.DefenderSent = true; } s.SendNow = false; s.Aim = ""; }
        foreach (var (s, t) in new[] { (A, ta), (D, td) })
        {
            if (t == BattleTactics.Dress) { s.Shaken = new(); s.GunsHit = false; s.Damage *= 0.25; s.Spent.Remove(BattleTactics.Line); s.Spent.Remove(BattleTactics.Skirmish); }
            // in a long battle the line and skirmish are ready again two rounds after they were played
            else if (s.CanDress) foreach (string card in new[] { BattleTactics.Line, BattleTactics.Skirmish }) if (s.Spent.Contains(card) && b.Rounds.Where(x => (s == A ? x.AttackerTactic : x.DefenderTactic) == card).Select(x => x.N).DefaultIfEmpty(n).Max() <= n - 2) s.Spent.Remove(card);
        }
        return r;
    }

    private void Spend(World? w, BattleSide s, string t)
    {
        if (t == BattleTactics.Press || t == BattleTactics.Withdraw) return;
        if (!s.Spent.Contains(t)) s.Spent.Add(t);
        var house = w?.House(s.HouseId); if (house == null) return;
        if (t == BattleTactics.Boarding) house.Treasury.Manpower = Math.Max(0, house.Treasury.Manpower - _rules.BoardingManpower);
        if (t == BattleTactics.Torpedoes && house.Treasury.Isotopes > 0) house.Treasury.Isotopes -= 1;
    }

    /// <summary>The hulls a blow sinks: with the damage already carried on the next hull, whole hulls while it covers their weight, in the
    /// order they are lost; what is left over is carried as damage on the next hull, for the next blow to finish. No dice here: a side that
    /// lands several times the blows sinks several times the hulls, and three rounds of small blows add up. <paramref name="hullWeight"/> is
    /// the weight of the first hull it struck at.</summary>
    public static int Struck(BattleSide s, double blow, out double hullWeight, bool outplayed = false)
    {
        int k = 0, i = s.Hulls - s.Left;
        hullWeight = i < s.Worth.Count ? s.Worth[i] : 0;
        double d = s.Damage + Math.Max(0, blow);
        while (i < s.Worth.Count && d >= s.Worth[i] - 1e-9) { d -= s.Worth[i]; i++; k++; }
        // caught out of place by the right call: the first hull hit goes down where the damage on it covers this share of its weight. What it had
        // left to give is owed on the next (the damage goes below nothing), so the harm done to a line, and the odds, are what they were
        if (outplayed && k == 0 && i < s.Worth.Count && d >= RightCallSinks * s.Worth[i]) { d -= s.Worth[i]; i++; k++; s.Damage = i < s.Worth.Count ? d : 0; return k; }
        s.Damage = i < s.Worth.Count ? (s.Damage < 0 ? d : Math.Max(0, d)) : 0;
        return k;
    }
    private static int Fraction(double x, double u) { int k = (int)Math.Floor(x); return k + (u < x - k ? 1 : 0); }

    /// <summary>A commander in the line may fall in a round, the likelier the harder the side was hit, and twice as likely at the front; one
    /// commanding from the flag is not in the line. The one who takes over is the best commander left in the line (<see cref="Lead"/>), or none; the side fights the rest at what they are worth against the fallen.</summary>
    private void Fall(World w, JoinedBattle b, BattleSide s, int lost, int before, double uHit, double uKill, List<string> said, bool aimedAt = false, bool beaten = false)
    {
        if ((lost <= 0 && !aimedAt) || before <= 0 || s.FallenId.Length > 0 || s.CommanderId.Length == 0 || s.Style == "flag") return;
        double chance = Math.Min(FallMax, HitPerLoss * lost / before * (s.Style == "front" ? _rules.FrontDeathMult : 1.0));
        if (beaten) chance = Math.Min(FallMax, chance * Lanes.FallMult);   // their own wing was beaten
        if (aimedAt) chance = Math.Min(FallMax, LineOut.FlagshipBase + LineOut.FlagshipMult * chance);
        if (uHit >= chance || w.Char(s.CommanderId) is not { Alive: true } c) return;
        s.FallenId = c.Id; s.Killed = uKill < KilledShare && !CampaignSystem.SparedInBattle(w, c);
        var here = LineFleets(w, b, s);
        Character? next = Lead(w, here, except: c.Id).C;   // the best commander left in the line takes over (round 3: one rule for who leads)
        if (next != null && (next.Id == c.Id || Captive(next))) next = null;
        double was = CommandFactor(c), now = next != null ? CommandFactor(next) : 0.85;
        s.Command *= Math.Clamp(now / was, CommandFloor, 1.0);
        s.Tactics = next?.Skill("tactics") ?? 0; s.NowId = next?.Id ?? ""; if (next == null) s.Unled = true;
        // with no hull left there is no one to fight on (the reader of science fiction's S-10)
        said.Add(s.Left <= 0 ? $"{c.Name} is {(s.Killed ? "killed" : "wounded")} as the last of the line is lost."
            : $"{c.Name} is {(s.Killed ? "killed" : "wounded")}{(next != null ? $", and {next.Name} has the command" : ", and the captains fight on without a commander")}.");
    }

    /// <summary>Who holds the field: the side that did not withdraw; the side with hulls left where the other has none; else the side that
    /// had the better of the exchange, doing more harm than it took (in weight: hulls lost, the damage carried, a fallen commander), the
    /// holder on a tie. The line that bled the more gives way, whichever was the larger: at six hulls against five the weaker side holds the
    /// field about one time in four, at two to one next to never (round 1: by "more power left" it was one in a hundred at six to five, and
    /// the owner's war is "math + skills + rng").</summary>
    /// <summary>Who commanded a side's line in the battle, for the credit of it (the playtest of 2026-12, B6 and I33): the one who led it in, as the
    /// battle window, the record (<see cref="BattleRecord.CommanderOf"/>) and the year's card name them; if they were killed in it, the one who
    /// took the command. Null for a line no admiral led (its captains, or a free company's own captain, fought it).</summary>
    public static Character? InCommand(World w, BattleSide s)
    {
        string id = s.FallenId.Length > 0 && s.FallenId == s.CommanderId && s.Killed ? s.NowId : s.CommanderId;
        return id.Length > 0 ? w.Char(id) : null;
    }

    public static string WinnerOf(JoinedBattle b)
    {
        if (b.WonBy.Length > 0) return b.WonBy;
        if (b.Withdrew == "attacker") return b.Defender.HouseId;
        if (b.Withdrew == "defender") return b.Attacker.HouseId;
        if (b.Defender.Left <= 0 && b.Attacker.Left > 0) return b.Attacker.HouseId;
        if (b.Attacker.Left <= 0) return b.Defender.HouseId;
        return HarmTaken(b.Defender) > HarmTaken(b.Attacker) ? b.Attacker.HouseId : b.Defender.HouseId;
    }
    /// <summary>The harm a side took in a battle, in weight: what it weighed before a shot was fired less what it weighs now.</summary>
    public static double HarmTaken(BattleSide s) => Math.Max(0, s.Weight() - s.Power());

    /// <summary>A round fought by the admirals on both sides.</summary>
    private BattleRound AutoRound(World w, JoinedBattle b)
    {
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        AdmiralsSend(b);
        string ta = Pick(Leanings(w, b, attacker: true), u[UAtt]), td = Pick(Leanings(w, b, attacker: false), u[UDef]);
        if (b.Attacker.Book && BattleTactics.Counter(td) is { Length: > 0 } ca && Hand(w, b.Attacker).Contains(ca)) ta = ca; else if (b.Defender.Book && BattleTactics.Counter(ta) is { Length: > 0 } cd && Hand(w, b.Defender).Contains(cd)) td = cd;   // whoever has the other's signal book answers what is coming
        return Fight(w, b, ta, td, u);
    }

    /// <summary>Why the head of a house may not play a tactic in a joined battle now, or null.</summary>
    public string? PlayRefusal(World w, JoinedBattle b, string houseId, string tactic)
    {
        if (!w.Joined.Contains(b)) return "the battle has been fought";
        if (b.HandOf != houseId) return "it is not your battle to fight";
        if (b.Over) return "the battle is over";
        return TacticRefusal(w, b.Side(houseId), tactic);
    }

    /// <summary>How often the other admiral sees what the player is about, and answers it: more with more tactics; captains with nobody over them never do. The read of
    /// their card is the less sure by as much.</summary>
    public static double SeesYou(BattleSide them) => them.Unled ? 0 : Math.Clamp(SeesPerPoint * them.Tactics, 0, SeesMost);
    public const double SeesPerPoint = 0.05, SeesMost = 0.36;

    /// <summary>A round played by hand: the house plays its tactic, the other admiral theirs, by the same draw the read was made from. The round
    /// is final. When it ends the battle, the battle is concluded, as it would have been as the year turned.</summary>
    public BattleRound? PlayRound(World w, JoinedBattle b, string houseId, string tactic, string aim = "", bool send = false, IReadOnlyList<string>? orders = null, int flag = -1)
    {
        Muster(w, b);   // a fleet that came or went since the last round is in the line, or out of it, before this one (docs/MILITARY.md, "Reinforcements")
        if (b.Over && w.Joined.Contains(b)) { Finish(w, b); return null; }
        if (PlayRefusal(w, b, houseId, tactic) != null) return null;
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        bool att = b.Attacker.HouseId == houseId;
        string other = Pick(Leanings(w, b, attacker: !att), u[att ? UDef : UAtt]), answer = BattleTactics.Counter(tactic);
        if (!b.Side(houseId).Book && b.Other(houseId).Lured != b.Rounds.Count + 1 && other != BattleTactics.Withdraw && answer.Length > 0 && new SplitMix64Rng(Hash($"{b.Id}|{b.Seed}|seen|{b.Rounds.Count}")).NextDouble() < SeesYou(b.Other(houseId)) && Hand(w, b.Other(houseId)).Contains(answer)) other = answer;
        AdmiralsSend(b); var us = b.Side(houseId); Lanes.Form(b.Attacker); Lanes.Form(b.Defender);
        if (InWings(b))
        {
            b.Other(houseId).Orders = TheirOrders(w, b, b.Other(houseId));   // by the wings as they stand, before the player's flagship moves: what the signs were read from
            if (OrdersRefusal(b, houseId, orders ?? Array.Empty<string>(), flag) == null) { if (flag >= 0) us.FlagLane = flag; us.Orders = (orders ?? Array.Empty<string>()).ToList(); }
        }
        us.SendNow = send && us.Reserve == LineOut.Held; us.Aim = AimRefusal(w, b.Other(houseId), aim) == null ? aim : "";
        var r = att ? Fight(w, b, tactic, other, u) : Fight(w, b, other, tactic, u);
        if (b.Over) Finish(w, b); else PlaceTheirFlag(b);
        return r;
    }

    /// <summary>"Leave it to the admiral": the rest of a joined battle fought by the admirals, and concluded.</summary>
    public BattleReport? LeaveToAdmiral(World w, JoinedBattle b)
    {
        if (!w.Joined.Contains(b)) return null;
        Muster(w, b); if (!w.Joined.Contains(b)) return null;
        while (!b.Over) AutoRound(w, b);
        return Finish(w, b);
    }

    /// <summary>The battles still joined at the year's end are fought by the admirals before the year's other business (TurnController.EndTurn).
    /// A battle of the player's left unfought with "fight them yourself" set is not: it waits through the turn of the year, once, and is asked
    /// again as the next year opens (round 2, the war gamer's W-23). Left a second year, the admiral fights it.</summary>
    public List<BattleReport> FightJoined(World w, bool leftOver = false)
    {
        var done = new List<BattleReport>();
        foreach (var b in w.Joined.OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            Muster(w, b); if (!w.Joined.Contains(b)) continue;   // the line as it stands now: the fleets that came to it fight in it (docs/MILITARY.md, "Reinforcements")
            if (leftOver && b.Carried && !b.Over) continue;   // as the year opens a battle carried over waits for the player, as it was carried to
            if (!leftOver && HandBattles && b.HandOf.Length > 0 && b.HandOf == w.Protagonist?.HouseId && !b.Carried && !b.Over)
            {
                b.Carried = true;
                w.Log($"The battle at {b.Place} waited through the turn of the year: the fleets held where they were, and it was to be fought as the year opened.");
                continue;
            }
            while (!b.Over) AutoRound(w, b);
            done.Add(Finish(w, b));
        }
        return done;
    }

    private BattleReport Finish(World w, JoinedBattle b)
    {
        w.Joined.Remove(b);
        // the marks of the battle before are not carried on by this one's: "The Line Breaks" told of a defeat two years old, a victory later
        if (w.Counter(BattleMarksHeldKey) != w.Turn + 1) foreach (var f in HeldFlags) w.WorldFlags.Remove(f);
        var report = Conclude(w, b);
        PirateSystem.AfterBattles(w, new[] { report }); PirateSystem.WriteFlags(w);
        SiegesAfterBattle(w, b.SystemId);   // a siege's year that waited on the battle is counted now (round 2, H-09)
        UpdateIntel(w);                     // what is seen of the enemy is what the battle left (round 2, H-05)
        w.WorldCounters[BattleMarksHeldKey] = w.Turn + 1;   // its reports come as the next year opens, as a battle's always did (the year it is fought in: one carried is fought a year after it was joined)
        return report;
    }

    /// <summary>What the battle leaves: the hulls lost on each side (the wrecks counted in their order), prizes, veterancy and the crews'
    /// loyalty, who learns and who fell, prisoners, the beaten side falling back, the chronicle with its rounds, the record, the standard,
    /// glory, and the war's account and score.</summary>
    private BattleReport Conclude(World w, JoinedBattle b)
    {
        string systemId = b.SystemId, attacker = b.Attacker.HouseId, defender = b.Defender.HouseId, sys = b.Place;
        string winner = WinnerOf(b); bool attackerWins = winner == attacker; string loser = attackerWins ? defender : attacker;
        var W = b.Side(winner); var L = b.Side(loser);
        foreach (var f in w.Fleets.Values) if (f.Hunts.Length > 0 && !f.Moving && f.SystemId == systemId && (!w.Fleets.TryGetValue(f.Hunts, out var q) || q.SystemId == systemId)) f.Hunts = "";   // brought to battle: the hunt is done
        string Mid(string h) => Counted.Mid(Nm(h));
        string Nm(string h) => b.Involves(h) ? NameOf(w, b.Side(h)) : w.House(h)?.Name ?? h;
        var notes = new List<string>(b.Notes);
        if (b.Carried) notes.Add("The battle waited through the turn of the year, the fleets holding where they lay");
        int upset = attackerWins ? b.Chance : 100 - b.Chance;
        if (upset < 40 && b.Withdrew.Length == 0) notes.Add($"The weaker side won: at these odds that happens {(upset <= 1 ? "once" : upset == 2 ? "twice" : upset + " times")} in 100");   // one that withdrew was not beaten by the odds
        // where both lines stood to the end, the field went by the exchange: said in figures, so a day lost with as many hulls left is not a puzzle
        string leftBehind = "";
        if (b.Withdrew.Length == 0 && W.Left > 0 && L.Left > 0)
        {
            notes.Add($"The exchange was {Counted.Mid(Counted.Whose(Nm(winner)))}, and {Mid(loser)} gave way: {Mid(loser)} took {HarmTaken(L):0.0} in damage, {Mid(winner)} {HarmTaken(W):0.0}. The line that takes the more damage gives way, whichever was the stronger");
            // the hull it gave way with burning cannot get away: a battle that sinks nothing in its rounds still costs the beaten side a hull
            // (round 2, the war gamer's W-30: "three rounds and nothing sunk ... a wasted battle window")
            if (L.Lost < L.Worth.Count && L.Damage >= BurningAt * L.Worth[L.Lost])
            {
                leftBehind = L.NameAt(L.Lost);
                L.Left -= 1; L.Abandoned = 1; L.Damage = 0;
                notes.Add($"{(leftBehind.Length > 0 ? "The " + leftBehind : "A hull")} of {Mid(loser)}, burning, could not get away as the line gave way, and was lost");
            }
        }
        if (b.Withdrew.Length > 0) notes.Add(L.Left > 0 ? $"{Nm(loser)} {(b.WonBy.Length > 0 ? "broke off" : $"withdrew after round {b.Rounds.Count}")}, and kept the {Counted.Hulls(L.Left)} left to it"
            : $"{Nm(loser)} tried to break off{(b.WonBy.Length > 0 ? "" : $" in round {b.Rounds.Count}")}, and every hull was lost");
        int winnerLosses = W.Lost, loserLosses = L.Lost;
        // a side that drew off with nothing lost has not been beaten: its own result, not a defeat (the war gamer's W-25); unless what it
        // kept scatters after, for want of a port (then it is a defeat after all, below)
        bool drewOff = b.Withdrew.Length > 0 && loserLosses == 0;

        var loserAdmirals = Admirals(w, loser, systemId); var winnerAdmirals = Admirals(w, winner, systemId);
        // who of the player's house stood in the line, and the captains of the beaten line, before the wrecks are counted (docs/events/war.md)
        string? player = w.Protagonist?.HouseId; bool ourBattle = player != null && (winner == player || loser == player);
        var oursIn = ourBattle ? OfficersIn(w, player!, systemId) : new(); var theirCaptains = ourBattle && winner == player ? CaptainsIn(w, loser, systemId) : new();
        ApplyLine(w, b, L, _rules.LoserReadinessCost);   // the line's own hulls, as they were lost and named: no fleet outside it pays for the battle (round 3, the war gamer's 7)
        ApplyLine(w, b, W, _rules.WinnerReadinessCost);
        // the names of the hulls sunk or taken leave the rolls: not given again for twenty years, nor ever by the house that lost them (G-05)
        HullBook.Retire(w, loser, L.Names.Take(L.Lost), w.Turn); HullBook.Retire(w, winner, W.Names.Take(W.Lost), w.Turn);
        var prizesTaken = new Dictionary<string, int>();
        foreach (var s in new[] { W, L }.Where(s => s.Prizes > 0)) prizesTaken[s.HouseId] = TakePrizes(w, s.HouseId, s == W ? loser : winner, systemId, s.Prizes, player, sys);
        // a prize its crews could not keep (no hull of theirs left to take it home) went down: the rounds say so, as the result and the
        // record count it (round 3: "Their prize crews took 1 hull of yours" in a round, then "3 of yours sunk")
        foreach (var s in new[] { b.Attacker, b.Defender })
        {
            int kept = prizesTaken.GetValueOrDefault(s.HouseId), said = b.Rounds.Sum(r => s == b.Attacker ? r.AttackerPrizes : r.DefenderPrizes);
            for (int k = b.Rounds.Count - 1; k >= 0 && said > kept; k--)
            {
                var r = b.Rounds[k]; int there = s == b.Attacker ? r.AttackerPrizes : r.DefenderPrizes, cut = Math.Min(there, said - kept);
                if (cut <= 0) continue;
                if (s == b.Attacker) r.AttackerPrizes -= cut; else r.DefenderPrizes -= cut;
                r.Prizes = Math.Max(0, r.Prizes - cut); said -= cut;
            }
        }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == winner && !f.Moving && f.SystemId == systemId))
        { f.Veterancy = Math.Min(_rules.VeterancyMax, f.Veterancy + 1); f.Loyalty = Math.Min(100, f.Loyalty + _rules.LoyaltyWin); }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == loser && !f.Moving && f.SystemId == systemId)) f.Loyalty = Math.Max(0, f.Loyalty - _rules.LoyaltyLoss);
        if (ourBattle)
        {
            w.WorldFlags.Add(winner == player ? "battle_won" : drewOff ? WithdrawnFlag : "battle_lost");
            if (b.Side(player!).CommanderId == w.ProtagonistId) w.WorldFlags.Add(LedItFlag);
            if (winnerAdmirals.Concat(loserAdmirals).Any(c => c.Id == w.ProtagonistId && c.Flags.Contains(FrontFlag))) w.WorldFlags.Add("fought_at_the_front");
        }
        var victorAdm = InCommand(w, W);   // who won it in command: the one the window, the record and the year's card name, once (the playtest of 2026-12, B6 and I33)
        CaesarSystem.Victory(w, winner, loser, systemId, victorAdm?.Id ?? "");   // the crews take to the one who led them; the victory to the name of the one who commanded the line (docs/CAESAR.md)
        ServiceSystem.Fought(w, winner, loser, systemId);   // and to a commander of another house, by service, the same (docs/MILITARY.md, "A command by service")
        var ledBefore = w.Fleets.Values.Where(f => !f.Moving && f.SystemId == systemId && (f.OwnerId == winner || f.OwnerId == loser)).ToDictionary(f => f.Id, f => Commander(w, f)?.Id ?? "");
        RoundOutcomes(w, b, winnerAdmirals, loserAdmirals, winner, drewOff, victorAdm?.Id ?? "");
        CaptainsTakeOver(w, ledBefore, player);
        if (ourBattle) MarkTheBattle(w, player!, oursIn, theirCaptains, loser, loserLosses, sys);
        var back = Retreat(w, loser, systemId);   // what was left of the beaten line falls back to a port, shelters at its own, or scatters (the playtest of 2026-12, C3; round 2, G-10 and G-11)
        int scattered = back.Scattered;
        // and if it was fought against a nation, it counts in that war by the hulls beaten, and pays its plunder (docs/BEYOND.md)
        int plunder = NationSystem.BattleOnMap(w, winner, loser, sys, loserLosses + scattered);
        // a house beaten in a battle pays too, by its wrecks (the price trend, 2026-12-24: "a war that pays"): sold to the breakers by whoever holds the field
        if (plunder == 0 && w.NationOfHouse(loser) == null && w.NationOfHouse(winner) == null && !World.Outsider(winner) && !World.Outsider(loser) && w.House(winner) is { } field
            && Math.Min(SalvageMost, loserLosses + scattered - prizesTaken.GetValueOrDefault(winner)) is > 0 and var wrecks)
        { plunder = wrecks * SalvagePerHull; field.Treasury.Credits += plunder; Presentation.TurnStages.Note(w, field, $"Wrecks sold after the battle of {sys}", plunder); }
        if (scattered > 0) notes.Add($"{Nm(loser)} had no port to run to: the {Counted.Hulls(scattered)} left to it scattered and {(scattered == 1 ? "was" : "were")} lost");
        if (back.To.Length > 0) notes.Add($"{Nm(loser)} fell back to {back.Place}, {Counted.Jumps(back.Jumps)}: there in {back.When}");
        else if (back.Shelter.Length > 0) notes.Add($"{Nm(loser)} sheltered under the guns of {back.Shelter}: no other port of its own was near enough");
        if (drewOff && scattered > 0)
        {
            drewOff = false;   // what it kept was lost after all: a defeat
            if (ourBattle && loser == player) { w.WorldFlags.Remove(WithdrawnFlag); w.WorldFlags.Add("battle_lost"); }
        }

        int turn = b.HandOf.Length > 0 ? w.Turn + 1 : w.Turn;   // a battle fought by hand in the year is the year's, as one fought as it turned is the year that ended's (BattleRecord.Year)
        double pa = Math.Round(b.Attacker.Weight(), 1), pd = Math.Round(b.Defender.Weight(), 1);
        var rec = new BattleRecord { Turn = turn, SystemId = systemId, Place = sys, AttackerId = attacker, DefenderId = defender, AttackerCalled = b.Attacker.Called, DefenderCalled = b.Defender.Called, WinnerId = winner, AttackerHulls = b.Attacker.Hulls, DefenderHulls = b.Defender.Hulls,
            AttackerLost = b.Attacker.Lost, DefenderLost = b.Defender.Lost, Scattered = scattered, AttackerPower = pa, DefenderPower = pd, Notes = notes,
            Rounds = b.Rounds.ToList(), Withdrew = b.Withdrew, Chance = b.Chance,
            AttackerPrizes = prizesTaken.GetValueOrDefault(attacker), DefenderPrizes = prizesTaken.GetValueOrDefault(defender), Plunder = plunder,
            AttackerNames = b.Attacker.Names.ToList(), DefenderNames = b.Defender.Names.ToList(), AttackerClasses = b.Attacker.Classes.ToList(), DefenderClasses = b.Defender.Classes.ToList(),
            FellBackTo = back.To, FellBackPlace = back.Place, FellBackJumps = back.Jumps, FellBackWhen = back.When, Sheltered = back.Shelter, LeftBehind = leftBehind,
            AttackerCommanderId = b.Attacker.CommanderId, DefenderCommanderId = b.Defender.CommanderId,
            ChanceWhy = string.Join("\n", ChanceWorking(w, b, ourBattle ? player! : attacker)) };
        // one count of hulls lost on every screen: sunk in the rounds and scattered after, said the same way (the war gamer's W-3)
        w.Log(rec.DrewOff(loser)
            // each name once before the count, and no verb after a name that may be plural ("The Vashti Khanates defeats"; round 3)
            // the side that held the field lost nothing either, or says what it lost ("Hulls lost: House Corwin no hull", the Academy playthrough)
            ? $"Battle of {sys}: {Nm(loser)} drew off from {Mid(winner)}{(b.WonBy.Length > 0 ? "" : $" in round {b.Rounds.Count}")}, {(loser == attacker ? "having attacked" : "having been attacked")}, with nothing lost. "
              + (rec.LostBy(winner) == 0 ? "Neither side lost a hull." : $"{Nm(winner)} lost {rec.LostSays(winner)}.")
            // a sentence, not a table ("Hulls lost: House Harrow no hull, House Voss 1 hull", the Fallen House playthrough of 2026-12-17);
            // past tense, so a plural name takes the same verb as a house
            : $"Battle of {sys}: {Nm(winner)}, {(winner == attacker ? "attacking" : "holding")}, defeated {Mid(loser)}. {LossesSaid(rec, Nm(loser), loser, Nm(winner), winner)}");
        w.Log(RoundsSaid(w, b));   // the chronicle names both houses: it is written in the third person (round 3)
        w.Battles.Add(rec); Presentation.CommandLives.Earn(w, Classes.Words, rec);   // the crews name a commander for what was done (docs/MILITARY.md, "The lives of commanders")
        // where it was fought, for the map's playback of the year (docs/GALAXY.md, "The year played back")
        MapMarks.Add(w, MapMarks.Battle, systemId, MapMarks.HalfOf(b.Month), winner, loser, rec.DrewOff(loser)
            ? $"Battle of {sys}: {Nm(loser)} drew off from {Mid(winner)}"
            : $"Battle of {sys}: {Nm(winner)} defeated {Mid(loser)}. {LossesSaid(rec, Nm(loser), loser, Nm(winner), winner)}".TrimEnd('.'));
        NarrowsSystem.Fought(w, systemId, rec.DrewOff(loser) ? $"{Nm(loser)} came to the channel and drew off from {Mid(winner)}" : $"{Nm(winner)} {(winner == attacker ? "forced the channel against" : "held the channel against")} {Mid(loser)}. {LossesSaid(rec, Nm(loser), loser, Nm(winner), winner)}");
        if (w.Battles.Count > 60) w.Battles.RemoveRange(0, w.Battles.Count - 60);
        var report = new BattleReport(systemId, attacker, defender, winner, b.Attacker.Lost, b.Defender.Lost, pa, pd, turn);

        var standard = Admirals(w, winner, systemId); if (victorAdm is { Alive: true } && standard.Remove(victorAdm)) standard.Insert(0, victorAdm);   // the deed is the one's who commanded the line
        WealthSystem.StandardWon(w, winner, loser, systemId, standard);   // sometimes a standard comes home (docs/WEALTH.md)
        w.WorldCounters[BattlesCounter] = w.Counter(BattlesCounter) + 1;
        if (!drewOff && w.House(winner) is { } victor && !World.Outsider(victor.Id)) victor.Glory = Math.Min(12, victor.Glory + 1);   // a victory is talked about (docs/REPUBLIC.md stage 3)
        var scored = w.Wars.FirstOrDefault(x => x.Between(attacker, defender));
        if (scored != null) { WarLedger.Battle(w, scored, winner, winnerLosses, loserLosses + scattered, rec, WarLedger.BattlePoints(drewOff, rec.LostBy(loser))); scored.LastBattleTurn = w.Turn; }   // raiders have no war to score; the war's page writes it with its names and the score after it (round 2, H-01)
        if (ourBattle)
        {
            w.WorldFlags.Add(BattleFoughtFlag); w.WorldCounters["mark:" + BattleFoughtFlag] = w.Turn;   // news for this year and the next, not for ever (round 3: "The Butcher's Bill" four years late)
            if (rec.LostBy(player!) > 0) { w.WorldFlags.Add(OurHullsLostFlag); w.WorldCounters["mark:" + OurHullsLostFlag] = w.Turn; }
            bool won = winner == player;
            if (won || !drewOff)
            {
                w.WorldCounters[won ? BattlesWonCounter : BattlesLostCounter] = w.Counter(won ? BattlesWonCounter : BattlesLostCounter) + 1;
                _friction.Apply(w, w.Protagonist, won ? "battle_won" : "battle_lost");
            }
            else w.WorldCounters[BattlesDrewOffCounter] = w.Counter(BattlesDrewOffCounter) + 1;   // the house's battles, all told, are won, lost and drawn off from (round 2, H-01)
        }
        return report;
    }

    /// <summary>A side's losses, put to the fleets of its line: each hull lost is taken from the fleet and the class it was of (the names the
    /// rounds gave are the ones struck off), and the battle's cost in readiness falls on the fleets that fought it. A save from before, whose
    /// line is not known by fleet: the losses go to the house's fleets there, the largest first, as they always did.</summary>
    private void ApplyLine(World w, JoinedBattle b, BattleSide s, int readinessCost)
    {
        if (s.Fleets.Count < s.Lost) { ApplyLosses(w, s.HouseId, b.SystemId, s.Lost, readinessCost); return; }
        foreach (var f in LineFleets(w, b, s)) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - readinessCost); ReadinessBook.Note(w, f, ReadinessBook.BattleAt(b.Place), was); }
        var hit = new List<Fleet>();
        for (int i = 0; i < s.Lost; i++)
        {
            if (!w.Fleets.TryGetValue(s.Fleets[i], out var f) || f.Strength <= 0) continue;
            string cls = s.ClassAt(i);
            if (f.Ships.Count > 0)
            {
                if (cls.Length == 0 || f.Ships.GetValueOrDefault(cls) <= 0) cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
                f.Ships[cls] -= 1; if (f.Ships[cls] <= 0) f.Ships.Remove(cls);
                f.Recount(); if (f.Ships.Count == 0) f.Strength = 0;
            }
            else f.Strength -= 1;
            if (!hit.Contains(f)) hit.Add(f);
        }
        foreach (var f in hit.Where(f => f.Strength <= 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
        {
            w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id);
            w.Log($"{f.Name} {Counted.Was(f.Name)} destroyed.");
        }
    }

    /// <summary>What each side lost, the loser first, as a sentence: "House Voss lost 1 hull, and House Harrow none.", "House Voss lost 2
    /// hulls, and House Harrow 1 hull.", "Neither side lost a hull."</summary>
    public static string LossesSaid(BattleRecord rec, string loserName, string loser, string winnerName, string winner)
    {
        int l = rec.LostBy(loser), v = rec.LostBy(winner);
        if (l == 0 && v == 0) return "Neither side lost a hull.";
        if (l == 0) return $"{winnerName} lost {rec.LostSays(winner)}, and {Counted.Mid(loserName)} none.";
        return $"{loserName} lost {rec.LostSays(loser)}, and {Counted.Mid(winnerName)} {(v == 0 ? "none" : rec.LostSays(winner))}.";
    }

    /// <summary>The player's side drew off from a battle with nothing lost: its own result, not a defeat (the war gamer's W-25).</summary>
    public const string WithdrawnFlag = "battle_withdrawn";
    /// <summary>The damage on its next hull, as a share of what that hull is worth, at which a side that gives way leaves that hull behind,
    /// burning (round 2, G-08): a scratch does not count.</summary>
    public const double BurningAt = 0.05;

    /// <summary>The battle by rounds, in a line of the chronicle: each round's two tactics and the hulls each side lost in it. Told from the
    /// player's side where it is the player's battle ("1: your skirmish against their line"), else with both houses named (the Paradox
    /// player's P-27: "told from Thalen's side without saying so").</summary>
    public static string RoundsSaid(World w, JoinedBattle b, string? viewer = null)
    {
        string a = NameOf(w, b.Attacker), d = NameOf(w, b.Defender);
        return viewer != null && b.Involves(viewer) ? RoundsSaidFrom(b.Place, b.Attacker.HouseId == viewer, b.Rounds, b.Withdrew) : RoundsSaid(b.Place, a, d, b.Rounds, b.Withdrew);
    }
    public static string RoundsSaid(string place, string attacker, string defender, IReadOnlyList<BattleRound> rounds, string withdrew)
    {
        if (rounds.Count == 1 && rounds[0].Live) return $"The battle at {place}. " + string.Join(" ", rounds[0].Told);
        var parts = rounds.Select(r => $"{r.N}: {Counted.Whose(attacker)} {Played(r.AttackerTactic)} against {Counted.Mid(Counted.Whose(defender))} {Played(r.DefenderTactic)}, {RoundLost(attacker, r.AttackerLost, defender, r.DefenderLost)}" + (r.Fell.Length > 0 ? ". " + r.Fell.TrimEnd('.') : ""));
        string end = withdrew == "attacker" ? $" {attacker} withdrew." : withdrew == "defender" ? $" {defender} withdrew." : "";
        return $"The rounds at {place}. " + string.Join(". ", parts) + "." + end;
    }
    /// <summary>A round's losses in words, not a table ("hulls lost House Corwin 0, House Vega 0", the Academy playthrough of 2026-12-17):
    /// "and no hull lost", "and House Vega lost 1 hull", "and you lost 1 hull and they 2".</summary>
    public static string RoundLost(string a, int aLost, string b, int bLost) =>
        aLost == 0 && bLost == 0 ? "and no hull lost"
        : bLost == 0 ? $"and {Counted.Mid(a)} lost {Counted.Hulls(aLost)}"
        : aLost == 0 ? $"and {Counted.Mid(b)} lost {Counted.Hulls(bLost)}"
        : $"and {Counted.Mid(a)} lost {Counted.Hulls(aLost)} and {Counted.Mid(b)} {bLost}";
    /// <summary>A tactic as played, in a line of the chronicle: "your press", "their boarders".</summary>
    public static string Played(string tactic) => tactic switch
    {
        BattleTactics.Boarding => "boarders", BattleTactics.Withdraw => "withdrawal", BattleTactics.Torpedoes => "torpedoes",
        _ => BattleTactics.Card(tactic).Name.ToLowerInvariant(),
    };
    /// <summary>The rounds told from one side: "1: your skirmish against their line, and they lost 1 hull".</summary>
    public static string RoundsSaidFrom(string place, bool viewerAttacks, IReadOnlyList<BattleRound> rounds, string withdrew)
    {
        if (rounds.Count == 1 && rounds[0].Live) return $"The battle at {place}. " + string.Join(" ", rounds[0].Told);
        var parts = rounds.Select(r =>
        {
            string mine = viewerAttacks ? r.AttackerTactic : r.DefenderTactic, theirs = viewerAttacks ? r.DefenderTactic : r.AttackerTactic;
            int lostMine = viewerAttacks ? r.AttackerLost : r.DefenderLost, lostTheirs = viewerAttacks ? r.DefenderLost : r.AttackerLost;
            return $"{r.N}: your {Played(mine)} against their {Played(theirs)}, {RoundLost("you", lostMine, "they", lostTheirs)}" + (r.Fell.Length > 0 ? ". " + r.Fell.TrimEnd('.') : "");
        });
        bool youWithdrew = withdrew.Length > 0 && (withdrew == "attacker") == viewerAttacks;
        string end = withdrew.Length == 0 ? "" : youWithdrew ? " You withdrew." : " They withdrew.";
        return $"The rounds at {place}. " + string.Join(". ", parts) + "." + end;
    }

    /// <summary>The prize crews' hulls join the taker's largest fleet in the system, as hulls of the default class: how many were taken (none
    /// where the side that took them has no hull left to crew them from).</summary>
    private int TakePrizes(World w, string taker, string from, string systemId, int prizes, string? player, string place)
    {
        // the prizes are the house's, not a hired company's or a levy's (round 3, the war gamer's 9: "prizes raise its pay"): they go to the
        // house's own largest fleet there, or, where it has none, crew a squadron of their own
        var there = w.Fleets.Values.Where(f => f.OwnerId == taker && !f.Moving && f.SystemId == systemId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        var into = there.FirstOrDefault(f => f.Company.Length == 0 && f.LevyOf.Length == 0 && !f.Office);
        if (into == null && w.House(taker) is { } th && w.OfTheReach(taker))
        {
            int n = w.Counter("fleets_raised") + 1; w.WorldCounters["fleets_raised"] = n;
            into = new Fleet { Id = $"fleet_{taker}_{n}", Name = Praetoria.Core.Commands.FleetNames.Squadron(w, th), OwnerId = taker, Strength = 0, SystemId = systemId, Readiness = 40, ArrivedTurn = w.Turn };
            w.Fleets[into.Id] = into; ReadinessBook.Begin(w, into, ReadinessBook.Raised, into.Readiness);
        }
        into ??= there.FirstOrDefault();
        if (into == null) return 0;
        if (into.Ships.Count == 0) into.Ships[_rules.DefaultClass] = into.Strength;
        into.Ships[_rules.DefaultClass] = into.Ships.GetValueOrDefault(_rules.DefaultClass) + prizes; into.Recount();
        w.Log($"At {place} the prize crews of {into.Name} took {Counted.Hulls(prizes)} of the enemy as their own.");
        WarLedger.Prizes(w, taker, from, prizes);
        if (taker == player) w.WorldFlags.Add("hulls_captured");
        return prizes;
    }

    /// <summary>After a battle in rounds: the victors' commanders learn; the beaten side's take the defeat to heart; a commander who fell in a
    /// round is killed or wounded now, the battle over (a death in the head's near blood is a blood debt, docs/FEUD.md).</summary>
    /// <para>A side that drew off with nothing lost was not beaten: its commanders take no setback for it.</para>
    /// <para>Every admiral of the winning line learns from it; the battle is won in command by one only, <paramref name="victorId"/>.</para>
    private void RoundOutcomes(World w, JoinedBattle b, List<Character> winners, List<Character> losers, string winnerHouseId, bool drewOff = false, string victorId = "")
    {
        var fallen = new[] { b.Attacker, b.Defender }.Where(s => s.FallenId.Length > 0).ToDictionary(s => s.FallenId, s => s);
        foreach (var c in winners.Where(c => c.Alive && !(fallen.TryGetValue(c.Id, out var s) && s.Killed))) Learn(w, c, credited: c.Id == victorId, from: drewOff ? "holding the field" : "the victory");
        if (!drewOff)
            foreach (var c in losers.Where(c => c.Alive && !fallen.ContainsKey(c.Id)))
            { c.Stress = Math.Min(100, c.Stress + 6); AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet."); }
        foreach (var (id, s) in fallen.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (w.Char(id) is not { Alive: true } c) continue;
            bool lost = s.HouseId != winnerHouseId; var other = lost ? winners : losers;
            if (s.Killed)
            {
                w.Log(lost ? $"{c.Name} went down with the line." : $"{c.Name} fell at {b.Place}, in the hour of victory.");
                string killers = b.Other(s.HouseId).HouseId;
                if (killers.Length > 0 && FeudSystem.BattleDeathBinds(w, c)) FeudSystem.Blood(w, c, killers, other.Where(x => x.Alive).OrderByDescending(a => a.CareerRank).ThenBy(a => a.Id, StringComparer.Ordinal).FirstOrDefault()?.Id, "battle");
                DynastySystem.Die(w, c.Id, "in battle");
            }
            else if (s.Captured)
            {
                foreach (var f in w.Fleets.Values) { if (f.AdmiralId == c.Id) f.AdmiralId = ""; if (f.CaptainId == c.Id) f.CaptainId = ""; }
                c.Flags.Remove(AdmiralFlag); Hold(w, c, b.Other(s.HouseId).HouseId); c.Stress = Math.Min(100, c.Stress + 10); AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet.");
                w.Log($"{c.Name} was taken aboard the flagship at {b.Place}, and was held by {w.House(b.Other(s.HouseId).HouseId)?.Name ?? "the enemy"}.");
            }
            else
            {
                LifeSystem.Wound(w, c, lost ? "when the line broke" : "in the line at " + b.Place);   // it costs their health, and it shows (docs/LIFE.md)
                c.Stress = Math.Min(100, c.Stress + 10);
                if (lost) AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet.");
            }
        }
    }

    // ---------------- the staff's chance ----------------

    /// <summary>The ratios of power the staff's table is reckoned at; between them it is read along the line, beyond the last it holds.</summary>
    private static readonly double[] ChanceRatios = { 1.0, 1.05, 1.1, 1.15, 1.2, 1.25, 1.3, 1.4, 1.5, 1.65, 1.8, 2.0, 2.5, 3.0, 4.0 };
    public const int ChanceHulls = 8, ChanceTrials = 2000;

    /// <summary>The attacker's chance, in a hundred, of holding the field at these powers, by the staff's reckoning of the rounds: battles of
    /// <see cref="ChanceHulls"/> hulls a side fought out by the admirals at each ratio of power, once, by a fixed seed. Between 1 and 99, and the
    /// same seen from either side (the chance of one is a hundred less the other's).</summary>
    public static int ChanceOf(double pa, double pd)
    {
        if (pa <= 0 && pd <= 0) return 50; if (pd <= 0) return 99; if (pa <= 0) return 1;
        double hi = Math.Max(pa, pd), lo = Math.Min(pa, pd), r = hi / lo;
        var t = ChanceTable; double p;
        if (r >= ChanceRatios[^1]) p = t[^1];
        else
        {
            int i = 0; while (i + 1 < ChanceRatios.Length && ChanceRatios[i + 1] <= r) i++;
            double x = (r - ChanceRatios[i]) / (ChanceRatios[i + 1] - ChanceRatios[i]);
            p = t[i] + (t[i + 1] - t[i]) * x;
        }
        int c = Math.Clamp((int)Math.Round(100 * p), 50, 99);
        return pa >= pd ? c : 100 - c;
    }

    /// <summary>The table as the battles below come out: written down, since working it out takes a browser three seconds and more (tests/ConquestTests.cs, TheStaffsTable, says when it has to be written down again).</summary>
    public static readonly double[] ChanceTable = { 0.5, 0.5615, 0.5855, 0.6465, 0.6825, 0.709, 0.735, 0.7815, 0.843, 0.874, 0.9125, 0.939, 0.9865, 0.999, 0.9995 };
    public static double[] ReckonChances()
    {
        var fs = new FleetSystem(FleetRules.Default);
        var rng = new SplitMix64Rng(0x5EED0BA77EUL);
        string[] docs = { BattleTactics.Line, BattleTactics.Press, BattleTactics.Skirmish };
        var t = new double[ChanceRatios.Length]; t[0] = 0.5;
        for (int i = 1; i < ChanceRatios.Length; i++)
        {
            double wins = 0;
            for (int k = 0; k < ChanceTrials; k++)
            {
                var b = fs.Sample(ChanceHulls, ChanceRatios[i], ChanceHulls, 1.0, docs[rng.NextInt(0, 3)], docs[rng.NextInt(0, 3)], (ulong)(rng.NextDouble() * 9007199254740992.0));
                fs.FightOutAlone(b);
                bool tie = b.Withdrew.Length == 0 && (b.Attacker.Left <= 0) == (b.Defender.Left <= 0) && Math.Abs(HarmTaken(b.Attacker) - HarmTaken(b.Defender)) < 1e-9;
                wins += tie ? 0.5 : WinnerOf(b) == b.Attacker.HouseId ? 1 : 0;
            }
            t[i] = Math.Max(t[i - 1], wins / ChanceTrials);
        }
        return t;
    }

    /// <summary>A battle of plain hulls, for the staff's reckoning and for the measures (tests): each side's hulls of one weight, no commander,
    /// the order of battle given, no boarding or torpedoes unless asked for.</summary>
    public JoinedBattle Sample(int hullsA, double worthA, int hullsD, double worthD, string doctrineA, string doctrineD, ulong seed, bool boardA = false, bool boardD = false, bool torpA = false, bool torpD = false)
    {
        BattleSide Side(string id, int n, double q, string doc, bool board, bool torp) => new() { HouseId = id, Hulls = n, Left = n, Worth = Enumerable.Repeat(q, n).ToList(), Doctrine = doc, CanBoard = board, CanTorpedo = torp, CanDress = JoinedBattle.LengthFor(hullsA, hullsD) > JoinedBattle.RoundCount };
        return new JoinedBattle { Id = "sample", Length = JoinedBattle.LengthFor(hullsA, hullsD), Seed = seed, Attacker = Side("a", hullsA, worthA, doctrineA, boardA, torpA), Defender = Side("d", hullsD, worthD, doctrineD, boardD, torpD) };
    }

    /// <summary>A battle's rounds fought out by the admirals on both sides, and nothing after them: no hull is struck from a fleet and no one
    /// dies (the staff's reckoning, and the measures). With no world, no treasury is spent and no commander falls.</summary>
    public void FightOutAlone(JoinedBattle b, World? w = null, Action<JoinedBattle>? before = null)
    {
        while (!b.Over)
        {
            var u = Draws(b.Seed, b.Rounds.Count + 1);
            string ta = Pick(Leanings(w, b, attacker: true), u[UAtt]), td = Pick(Leanings(w, b, attacker: false), u[UDef]);
            AdmiralsSend(b); before?.Invoke(b); Fight(w, b, ta, td, u);
        }
    }

    /// <summary>A round of a sample battle with the attacker's tactic chosen and the defender's by its leanings, by the same draw a read of
    /// it is made from: for measuring what a read is worth to a player who plays against it (tests).</summary>
    public BattleRound SampleRound(JoinedBattle b, string attackerTactic, World? w = null)
    {
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        return Fight(w, b, attackerTactic, Pick(Leanings(null, b, attacker: false), u[UDef]), u);
    }
}
