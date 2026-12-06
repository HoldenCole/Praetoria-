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
    public const string Press = "press", Line = "line", Skirmish = "skirmish", Boarding = "boarding", Torpedoes = "torpedoes", Withdraw = "withdraw";

    public static readonly IReadOnlyList<TacticCard> Cards = new[]
    {
        new TacticCard(Press, "Press", "the press", 0.14, 1.2, false, "Close and hit hard, and take more in return. Beats skirmish; the line beats it. Any round."),
        new TacticCard(Line, "Line", "the line", 0.11, 1.0, true, "Hold the line of battle. Beats the press; skirmish beats it. Once a battle."),
        new TacticCard(Skirmish, "Skirmish", "skirmish", 0.08, 0.7, true, "Stand off and harry: give less and take less. Beats the line and torpedoes; the press beats it. Once a battle."),
        new TacticCard(Boarding, "Boarding", "boarding", 0.14, 1.2, true, "Fights as the press, and prize crews take some of the hulls the enemy loses. Costs manpower. Once a battle."),
        new TacticCard(Torpedoes, "Torpedoes", "torpedoes", 0.21, 1.0, true, "A heavy blow, for an isotope. Skirmish beats it: the skirmishers scatter before the spread. Once a battle."),
        new TacticCard(Withdraw, "Withdraw", "withdrawing", 0.04, 0.5, false, "Break off after this round: take a parting blow, lose the battle, keep the hulls left. Any round."),
    };

    public static TacticCard Card(string id) => Cards.FirstOrDefault(c => c.Id == id) ?? Cards[0];
    public static bool Known(string id) => Cards.Any(c => c.Id == id);

    /// <summary>Who has the edge in a round: +1 the first tactic, −1 the second, 0 neither.</summary>
    public static int Edge(string a, string b)
    {
        if (a == Withdraw || b == Withdraw) return 0;
        if (a == Torpedoes || b == Torpedoes) return a == Skirmish ? 1 : b == Skirmish ? -1 : 0;
        return FleetSystem.StanceEdgeOf(a, b);
    }

    /// <summary>The tactic that has the edge on this one, or "".</summary>
    public static string Counter(string t) => t switch { Press or Boarding => Line, Line => Skirmish, Skirmish => Press, Torpedoes => Skirmish, _ => "" };
}

public sealed partial class FleetSystem
{
    // ---------------- a battle in three rounds (docs/MILITARY.md, "A battle in three rounds") ----------------

    /// <summary>The edge in a round: the side whose tactic beats the other's strikes this much harder, and the other this much softer.</summary>
    public const double RoundEdge = 0.3;
    /// <summary>What each point of tactics an admiral has over the other adds to the blow.</summary>
    public const double SkillPerPoint = 0.03;
    /// <summary>The dice on a blow.</summary>
    public const double DiceLow = 0.8, DiceHigh = 1.2;
    /// <summary>A commander in the line falls in a round with this chance for each share of the side's hulls lost in it (twice at the front;
    /// never from the flag), at most <see cref="FallMax"/>; of those who fall, <see cref="KilledShare"/> are killed and the rest wounded.</summary>
    public const double HitPerLoss = 0.6, FallMax = 0.5, KilledShare = 0.3;
    /// <summary>A side whose commander falls fights at what the one who takes over is worth against them, never below this.</summary>
    public const double CommandFloor = 0.75;
    /// <summary>The turn at which a battle fought by hand in the year that ended keeps its marks through the year's turn, for its reports.</summary>
    public const string BattleMarksHeldKey = "battle_marks_held";
    private static readonly string[] HeldFlags = { "battle_won", "battle_lost", "fought_at_the_front", "hulls_captured", "became_achilles" };
    private static readonly string[] BoldNature = { "Ambitious", "Arrogant", "Cruel", "Proud", "Ruthless", "Vengeful" };

    /// <summary>The player's battles are joined and wait for the player to fight them by hand (the Options: "Your battles"). Off for a game
    /// run without a player at the screen, whose battles are all fought by the admirals at once.</summary>
    public bool HandBattles { get; set; }

    /// <summary>A battle joined at this system, or null.</summary>
    public static JoinedBattle? BattleAt(World w, string systemId) => w.Joined.FirstOrDefault(b => b.SystemId == systemId);
    /// <summary>The battle a fleet stands in, or null: its fleets cannot be ordered away until it is fought.</summary>
    public static JoinedBattle? InBattle(World w, Fleet f) => f.Moving || f.IsAway ? null : w.Joined.FirstOrDefault(b => b.SystemId == f.SystemId && b.Involves(f.OwnerId));
    public static string? InBattleRefusal(World w, Fleet f) => InBattle(w, f) is { } b ? $"it is in the battle joined at {b.Place}: fight it first" : null;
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
        var bt = new JoinedBattle { Id = $"battle:{w.Turn}:{systemId}", Turn = w.Turn, SystemId = systemId, Place = w.Galaxy?.System(systemId)?.Name ?? systemId, Seed = seed };
        bt.Attacker = SideOf(w, attacker, defender, systemId, defending: false);
        bt.Defender = SideOf(w, defender, attacker, systemId, defending: ground);
        if (bt.Attacker.Support + bt.Defender.Support > 0) w.Log($"At {bt.Place} the fleets of the Reach stand together behind {w.House(bt.Attacker.Support > 0 ? attacker : defender)?.Name}.");
        if (ground) bt.Notes.Add($"{w.House(defender)?.Name ?? defender} fought on its own ground: +{(int)Math.Round(100 * (_rules.DefenderBonus + Defense(w, systemId, defender)))}% for the ground and its works");
        foreach (var side in new[] { attacker, defender })
        {
            var led = Admirals(w, side, systemId); var here = Here(w, side, systemId);
            int ready = here.Count == 0 ? 0 : (int)here.Average(f => f.Readiness);
            bt.Notes.Add($"{w.House(side)?.Name ?? side}: " + (led.Count > 0 ? "led by " + string.Join(" and ", led.Select(c => $"{c.Name} ({(here.Any(f => f.CaptainId == c.Id) ? "its captain, " : "")}tactics {c.Skill("tactics")})")) : "no admiral aboard") + $", readiness {ready}"
                + (here.Any(f => f.Supply < _rules.SupplyLow) ? ", short of supply" : "") + (here.Any(f => f.Loadout == "torpedoes") ? ", torpedoes loaded" : ""));
        }
        double pa = PowerWith(w, attacker, systemId, Here(w, attacker, systemId), defending: false, tactics: false) + bt.Attacker.Support;
        double pd = PowerWith(w, defender, systemId, Here(w, defender, systemId), defending: ground, tactics: false) + bt.Defender.Support;
        bt.Chance = ChanceOf(pa, pd);
        return bt;
    }

    private BattleSide SideOf(World w, string house, string foe, string systemId, bool defending)
    {
        var here = Here(w, house, systemId);
        var lead = here.OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        var c = lead == null ? null : Commander(w, lead);
        var t = w.House(house)?.Treasury;
        // the other houses of the Reach in the system lend their guns against a power from outside; the losses are the leader's
        double behind = !w.Foreign(foe) ? 0 : w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.SystemId == systemId && f.OwnerId != house && w.AtWar(f.OwnerId, foe))
            .Select(f => f.OwnerId).Distinct().OrderBy(h => h, StringComparer.Ordinal).Sum(h => Power(w, h, systemId, defending: false, tactics: false));
        var s = new BattleSide
        {
            HouseId = house, Worth = Worths(w, house, systemId, here, defending), Support = behind,
            CommanderId = c?.Id ?? "", Tactics = c?.Skill("tactics") ?? 0,
            Style = c == null ? "" : c.Flags.Contains(FrontFlag) ? "front" : c.Flags.Contains(FlagFlag) ? "flag" : "",
            Doctrine = lead?.Stance is { Length: > 0 } st && BattleTactics.Known(st) ? st : BattleTactics.Line,
            CanBoard = (t?.Manpower ?? 0) >= _rules.BoardingManpower,
            CanTorpedo = here.Any(f => f.Loadout == "torpedoes") && (t?.Isotopes ?? 0) > 0,
        };
        s.Hulls = s.Left = s.Worth.Count;
        return s;
    }

    /// <summary>What each hull of a side weighs, in the order the wrecks are counted (<see cref="ApplyLosses"/>): its class's attack or defence
    /// × the fleet's readiness, commander, captain, veterancy and depth (not its order of battle, which is the tactic now) × the house's
    /// ground, flag, campaign and temper. They sum to the side's power.</summary>
    private List<double> Worths(World w, string houseId, string systemId, List<Fleet> here, bool defending)
    {
        double house = HouseFactor(w, houseId, systemId, defending);
        var per = here.ToDictionary(f => f.Id, f => (0.5 + f.Readiness / 200.0) * AdmiralFactor(w, f) * CaptainFactor(w, f) * (1 + f.Veterancy * _rules.VeterancyBonus) * DepthFactor(w, f, tactics: false) * house);
        var ships = here.ToDictionary(f => f.Id, f => f.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value));
        var strength = here.ToDictionary(f => f.Id, f => f.Strength);
        var list = new List<double>();
        while (true)
        {
            var f = here.Where(f => strength[f.Id] > 0).OrderByDescending(f => strength[f.Id]).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (f == null) break;
            var cls = DefaultClass; var left = ships[f.Id];
            if (f.Ships.Count > 0)
            {
                if (left.Count == 0) { strength[f.Id] = 0; continue; }
                var key = left.OrderByDescending(k => k.Value).ThenBy(k => Class(k.Key).Attack).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
                left[key] -= 1; if (left[key] == 0) left.Remove(key);
                strength[f.Id] = left.Values.Sum(); cls = Class(key);
            }
            else strength[f.Id] -= 1;
            list.Add((defending ? cls.Defense : cls.Attack) * per[f.Id]);
        }
        return list;
    }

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
        hand.Add(BattleTactics.Withdraw);
        return hand;
    }

    /// <summary>Why a side may not play a tactic now, or null.</summary>
    public string? TacticRefusal(World w, BattleSide s, string tactic)
    {
        if (!BattleTactics.Known(tactic)) return "no such tactic";
        if (Hand(w, s).Contains(tactic)) return null;
        if (s.Spent.Contains(tactic)) return $"{BattleTactics.Card(tactic).Name} is played once a battle, and it has been played";
        return tactic switch
        {
            BattleTactics.Boarding => $"boarding takes {_rules.BoardingManpower} manpower, and the house has {w.House(s.HouseId)?.Treasury.Manpower ?? 0}",
            BattleTactics.Torpedoes => s.CanTorpedo ? "there is no isotope in store for the torpedoes" : "no fleet here is loaded with torpedoes, with an isotope in store",
            _ => "it is not in the hand",
        };
    }

    /// <summary>What an admiral is minded to play this round, as weights over the hand: their order of battle, their temper (the bold
    /// press, the careful hold the line), torpedoes early, the press when far the stronger and skirmish when the weaker, an answer to what
    /// the other side played in the last round; a skilled admiral
    /// (tactics 4 or more, or a Tactician) plays against what the other side most likely plays; and a beaten side withdraws.</summary>
    public List<(string Tactic, double Weight)> Leanings(World? w, JoinedBattle b, bool attacker, bool lookAhead = true)
    {
        var me = attacker ? b.Attacker : b.Defender; var them = attacker ? b.Defender : b.Attacker;
        var hand = Hand(w, me);
        var c = me.CommanderId.Length > 0 ? w?.Char(me.CommanderId) : null;
        bool bold = c != null && BoldNature.Any(c.NatureTraits.Contains);
        bool careful = c != null && !bold && (c.AptitudeTraits.Contains("Paranoid") || c.AptitudeTraits.Contains("Strategist"));
        int n = b.Rounds.Count + 1;
        double ratio = me.Power() / Math.Max(1e-9, them.Power());
        var lean = hand.ToDictionary(t => t, t => t == BattleTactics.Withdraw ? 0.0 : 1.0);
        void Add(string t, double x) { if (t != BattleTactics.Withdraw && lean.ContainsKey(t)) lean[t] += x; }
        Add(me.Doctrine == BattleTactics.Boarding && !lean.ContainsKey(BattleTactics.Boarding) ? BattleTactics.Press : me.Doctrine, 2);
        if (bold) Add(BattleTactics.Press, 1);
        if (careful) Add(BattleTactics.Line, 1);
        if (n == 1) Add(BattleTactics.Torpedoes, 2);
        if (ratio > 1.5) Add(BattleTactics.Press, 1);
        if (ratio < 0.8) Add(BattleTactics.Skirmish, 1);
        if (b.Rounds.Count > 0) { var last = b.Rounds[^1]; Add(BattleTactics.Counter(attacker ? last.DefenderTactic : last.AttackerTactic), 1); }   // an answer to what the other played last
        if (lookAhead && (me.Tactics >= 4 || c?.AptitudeTraits.Contains("Tactician") == true))
        {
            var theirs = Leanings(w, b, !attacker, lookAhead: false);
            Add(BattleTactics.Counter(theirs.OrderByDescending(x => x.Weight).First().Tactic), 2);
        }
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
    public sealed record BattleRead(string Tactic, int InTen, double Reliability, List<string> Why)
    {
        public string Says => $"Their admiral favours {BattleTactics.Card(Tactic).Favours} (about {InTen} in 10)";
    }

    public BattleRead ReadOf(World w, JoinedBattle b, string viewer)
    {
        bool att = b.Attacker.HouseId == viewer;
        var why = new List<string>();
        double r = Reliability(w, b, viewer, why);
        var (shown, inTen, _) = Read(Leanings(w, b, attacker: !att), r, b.Seed, b.Rounds.Count + 1, att);
        return new BattleRead(shown, inTen, r, why);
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
        double r = Math.Clamp(0.10 + 0.30 * conf / 100.0 + 0.06 * edge + (counted ? 0.25 : 0), 0.05, 0.9);
        if (why != null)
        {
            why.Add(conf >= _rules.ConfidenceInTerritory ? $"In your own space the house sees their line whole (intelligence {conf})" : $"Beyond your own space the house sees less of their line (intelligence {conf})");
            why.Add(edge == 0 ? $"Your admiral's tactics match theirs ({me.Tactics})" : $"Your admiral's tactics ({me.Tactics}) against theirs ({them.Tactics}): {(edge > 0 ? "a truer read" : "a poorer read")}");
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
        double blowA = A.Power() * ca.Strike * (1 + RoundEdge * edge) * (1 + SkillPerPoint * Math.Max(0, A.Tactics - D.Tactics)) * da;
        double blowD = D.Power() * cd.Strike * (1 - RoundEdge * edge) * (1 + SkillPerPoint * Math.Max(0, D.Tactics - A.Tactics)) * dd;
        int beforeA = A.Left, beforeD = D.Left;
        int lostA = Struck(A, blowD * ca.Takes, u[UFracA]), lostD = Struck(D, blowA * cd.Takes, u[UFracD]);
        A.Left -= lostA; D.Left -= lostD;
        int prizes = 0;
        if (ta == BattleTactics.Boarding) { int p = Fraction(lostD / (double)Math.Max(1, _rules.BoardingCapturePer), u[UPrizeA]); A.Prizes += p; prizes += p; }
        if (td == BattleTactics.Boarding) { int p = Fraction(lostA / (double)Math.Max(1, _rules.BoardingCapturePer), u[UPrizeD]); D.Prizes += p; prizes += p; }
        var fell = new List<string>();
        if (w != null) { Fall(w, b, A, lostA, beforeA, u[UHitA], u[UKillA], fell); Fall(w, b, D, lostD, beforeD, u[UHitD], u[UKillD], fell); }
        if (ta == BattleTactics.Withdraw) b.Withdrew = "attacker"; else if (td == BattleTactics.Withdraw) b.Withdrew = "defender";   // both: the attacker draws off, and the holder keeps the field
        var r = new BattleRound
        {
            N = n, AttackerTactic = ta, DefenderTactic = td, Edge = edge, AttackerDice = (int)Math.Round(100 * da), DefenderDice = (int)Math.Round(100 * dd),
            AttackerBlow = Math.Round(blowA, 2), DefenderBlow = Math.Round(blowD, 2), AttackerLost = lostA, DefenderLost = lostD, AttackerLeft = A.Left, DefenderLeft = D.Left,
            Fell = string.Join(" ", fell), Prizes = prizes,
        };
        b.Rounds.Add(r);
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

    /// <summary>The hulls a blow sinks: whole hulls while it covers their weight, in the order they are lost, and the next by the fraction left.</summary>
    private static int Struck(BattleSide s, double blow, double u)
    {
        int k = 0, i = s.Hulls - s.Left;
        while (i < s.Worth.Count && blow >= s.Worth[i]) { blow -= s.Worth[i]; i++; k++; }
        if (i < s.Worth.Count && s.Worth[i] > 0 && u < blow / s.Worth[i]) k++;
        return k;
    }
    private static int Fraction(double x, double u) { int k = (int)Math.Floor(x); return k + (u < x - k ? 1 : 0); }

    /// <summary>A commander in the line may fall in a round, the likelier the harder the side was hit, and twice as likely at the front; one
    /// commanding from the flag is not in the line. The one who takes over is the fleet's captain (or its admiral, where the captain commanded),
    /// or none; the side fights the rest at what they are worth against the fallen.</summary>
    private void Fall(World w, JoinedBattle b, BattleSide s, int lost, int before, double uHit, double uKill, List<string> said)
    {
        if (lost <= 0 || before <= 0 || s.FallenId.Length > 0 || s.CommanderId.Length == 0 || s.Style == "flag") return;
        double chance = Math.Min(FallMax, HitPerLoss * lost / before * (s.Style == "front" ? _rules.FrontDeathMult : 1.0));
        if (uHit >= chance || w.Char(s.CommanderId) is not { Alive: true } c) return;
        s.FallenId = c.Id; s.Killed = uKill < KilledShare;
        var here = Here(w, s.HouseId, b.SystemId);
        var led = here.Where(f => f.AdmiralId == c.Id || f.CaptainId == c.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        Character? next = led == null ? null : led.AdmiralId == c.Id ? CaptainOf(w, led) : AdmiralOf(w, led);
        if (next != null && (next.Id == c.Id || Captive(next))) next = null;
        double was = CommandFactor(c), now = next != null ? CommandFactor(next) : 0.85;
        s.Command *= Math.Clamp(now / was, CommandFloor, 1.0);
        s.Tactics = next?.Skill("tactics") ?? 0;
        said.Add($"{c.Name} is {(s.Killed ? "killed" : "wounded")}{(next != null ? $", and {next.Name} has the command" : ", and the captains fight on without a commander")}.");
    }

    /// <summary>Who holds the field: the side that did not withdraw; the side with hulls left where the other has none; else the side with
    /// more power left, the holder on a tie.</summary>
    public static string WinnerOf(JoinedBattle b)
    {
        if (b.Withdrew == "attacker") return b.Defender.HouseId;
        if (b.Withdrew == "defender") return b.Attacker.HouseId;
        if (b.Defender.Left <= 0 && b.Attacker.Left > 0) return b.Attacker.HouseId;
        if (b.Attacker.Left <= 0) return b.Defender.HouseId;
        return b.Attacker.Power() > b.Defender.Power() ? b.Attacker.HouseId : b.Defender.HouseId;
    }

    /// <summary>A round fought by the admirals on both sides.</summary>
    private BattleRound AutoRound(World w, JoinedBattle b)
    {
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        string ta = Pick(Leanings(w, b, attacker: true), u[UAtt]), td = Pick(Leanings(w, b, attacker: false), u[UDef]);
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

    /// <summary>A round played by hand: the house plays its tactic, the other admiral theirs, by the same draw the read was made from. The round
    /// is final. When it ends the battle, the battle is concluded, as it would have been as the year turned.</summary>
    public BattleRound? PlayRound(World w, JoinedBattle b, string houseId, string tactic)
    {
        if (PlayRefusal(w, b, houseId, tactic) != null) return null;
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        bool att = b.Attacker.HouseId == houseId;
        string other = Pick(Leanings(w, b, attacker: !att), u[att ? UDef : UAtt]);
        var r = att ? Fight(w, b, tactic, other, u) : Fight(w, b, other, tactic, u);
        if (b.Over) Finish(w, b);
        return r;
    }

    /// <summary>"Leave it to the admiral": the rest of a joined battle fought by the admirals, and concluded.</summary>
    public BattleReport? LeaveToAdmiral(World w, JoinedBattle b)
    {
        if (!w.Joined.Contains(b)) return null;
        while (!b.Over) AutoRound(w, b);
        return Finish(w, b);
    }

    /// <summary>The battles still joined at the year's end are fought by the admirals before the year's other business (TurnController.EndTurn).</summary>
    public List<BattleReport> FightJoined(World w)
    {
        var done = new List<BattleReport>();
        foreach (var b in w.Joined.OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            while (!b.Over) AutoRound(w, b);
            done.Add(Finish(w, b));
        }
        return done;
    }

    private BattleReport Finish(World w, JoinedBattle b)
    {
        w.Joined.Remove(b);
        var report = Conclude(w, b);
        PirateSystem.AfterBattles(w, new[] { report }); PirateSystem.WriteFlags(w);
        w.WorldCounters[BattleMarksHeldKey] = b.Turn + 1;   // its reports come as the next year opens, as a battle's always did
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
        string Nm(string h) => w.House(h)?.Name ?? h;
        var notes = new List<string>(b.Notes);
        if (attackerWins ? b.Chance < 40 : b.Chance > 60) notes.Add($"The weaker side won: at these odds that happens {(attackerWins ? b.Chance : 100 - b.Chance)} times in 100");
        if (b.Withdrew.Length > 0) notes.Add(L.Left > 0 ? $"{Nm(loser)} withdrew after round {b.Rounds.Count}, and kept the {Counted.Hulls(L.Left)} left to it" : $"{Nm(loser)} withdrew after round {b.Rounds.Count} with no hull left");
        int winnerLosses = W.Lost, loserLosses = L.Lost;

        var loserAdmirals = Admirals(w, loser, systemId); var winnerAdmirals = Admirals(w, winner, systemId);
        // who of the player's house stood in the line, and the captains of the beaten line, before the wrecks are counted (docs/events/war.md)
        string? player = w.Protagonist?.HouseId; bool ourBattle = player != null && (winner == player || loser == player);
        var oursIn = ourBattle ? OfficersIn(w, player!, systemId) : new(); var theirCaptains = ourBattle && winner == player ? CaptainsIn(w, loser, systemId) : new();
        ApplyLosses(w, loser, systemId, loserLosses, _rules.LoserReadinessCost);
        ApplyLosses(w, winner, systemId, winnerLosses, _rules.WinnerReadinessCost);
        foreach (var s in new[] { W, L }.Where(s => s.Prizes > 0)) TakePrizes(w, s.HouseId, s == W ? loser : winner, systemId, s.Prizes, player);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == winner && !f.Moving && f.SystemId == systemId))
        { f.Veterancy = Math.Min(_rules.VeterancyMax, f.Veterancy + 1); f.Loyalty = Math.Min(100, f.Loyalty + _rules.LoyaltyWin); }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == loser && !f.Moving && f.SystemId == systemId)) f.Loyalty = Math.Max(0, f.Loyalty - _rules.LoyaltyLoss);
        if (ourBattle)
        {
            w.WorldFlags.Add(winner == player ? "battle_won" : "battle_lost");
            if (winnerAdmirals.Concat(loserAdmirals).Any(c => c.Id == w.ProtagonistId && c.Flags.Contains(FrontFlag))) w.WorldFlags.Add("fought_at_the_front");
        }
        CaesarSystem.Victory(w, winner, loser, systemId);   // the crews take to the one who led them; a victory to his name (docs/CAESAR.md)
        ServiceSystem.Fought(w, winner, loser, systemId);   // and to a commander of another house, by service, the same (docs/MILITARY.md, "A command by service")
        NationSystem.BattleOnMap(w, winner, loser);        // and if it was fought against a nation, it counts in that war (docs/BEYOND.md)
        var ledBefore = w.Fleets.Values.Where(f => !f.Moving && f.SystemId == systemId && (f.OwnerId == winner || f.OwnerId == loser)).ToDictionary(f => f.Id, f => Commander(w, f)?.Id ?? "");
        RoundOutcomes(w, b, winnerAdmirals, loserAdmirals, winner);
        CaptainsTakeOver(w, ledBefore, player);
        if (ourBattle) MarkTheBattle(w, player!, oursIn, theirCaptains, loser, loserLosses, sys);
        int scattered = Retreat(w, loser, systemId);   // what was left of the beaten line, where it had no port to run to (the playtest of 2026-12, C3)
        if (scattered > 0) notes.Add($"{Nm(loser)} had no port to run to: the {Counted.Hulls(scattered)} left to it scattered and {(scattered == 1 ? "was" : "were")} lost");

        w.Log($"Battle of {sys}: {Nm(winner)} defeats {Nm(loser)} ({Nm(attacker)} attacking, {Nm(defender)} holding). " +
              $"Hulls lost: {Nm(attacker)} {b.Attacker.Lost}, {Nm(defender)} {b.Defender.Lost}.");
        w.Log(RoundsSaid(w, b));
        int turn = b.HandOf.Length > 0 ? b.Turn + 1 : w.Turn;   // a battle fought by hand in the year is the year's, as one fought as it turned is the year that ended's (BattleRecord.Year)
        double pa = Math.Round(b.Attacker.Weight(), 1), pd = Math.Round(b.Defender.Weight(), 1);
        w.Battles.Add(new BattleRecord { Turn = turn, SystemId = systemId, Place = sys, AttackerId = attacker, DefenderId = defender, WinnerId = winner, AttackerHulls = b.Attacker.Hulls, DefenderHulls = b.Defender.Hulls,
            AttackerLost = b.Attacker.Lost, DefenderLost = b.Defender.Lost, Scattered = scattered, AttackerPower = pa, DefenderPower = pd, Notes = notes,
            Rounds = b.Rounds.ToList(), Withdrew = b.Withdrew, Chance = b.Chance });
        if (w.Battles.Count > 60) w.Battles.RemoveRange(0, w.Battles.Count - 60);
        var report = new BattleReport(systemId, attacker, defender, winner, b.Attacker.Lost, b.Defender.Lost, pa, pd, turn);

        WealthSystem.StandardWon(w, winner, loser, systemId, Admirals(w, winner, systemId));   // sometimes a standard comes home (docs/WEALTH.md)
        w.WorldCounters[BattlesCounter] = w.Counter(BattlesCounter) + 1;
        if (w.House(winner) is { } victor && !World.Outsider(victor.Id)) victor.Glory = Math.Min(12, victor.Glory + 1);   // a victory is talked about (docs/REPUBLIC.md stage 3)
        var scored = w.Wars.FirstOrDefault(x => x.Between(attacker, defender));
        if (scored != null) { WarLedger.Battle(w, scored, winner, winnerLosses, loserLosses); scored.AddScore(winner, 2); scored.LastBattleTurn = w.Turn; }   // raiders have no war to score
        if (ourBattle)
        {
            w.WorldFlags.Add(BattleFoughtFlag);
            bool won = winner == player;
            w.WorldCounters[won ? BattlesWonCounter : BattlesLostCounter] = w.Counter(won ? BattlesWonCounter : BattlesLostCounter) + 1;
            _friction.Apply(w, w.Protagonist, won ? "battle_won" : "battle_lost");
        }
        return report;
    }

    /// <summary>The battle by rounds, in a line of the chronicle: each round's two tactics and the hulls each side lost in it.</summary>
    public static string RoundsSaid(World w, JoinedBattle b) => RoundsSaid(b.Place, w.House(b.Attacker.HouseId)?.Name ?? b.Attacker.HouseId, w.House(b.Defender.HouseId)?.Name ?? b.Defender.HouseId, b.Rounds, b.Withdrew);
    public static string RoundsSaid(string place, string attacker, string defender, IReadOnlyList<BattleRound> rounds, string withdrew)
    {
        var parts = rounds.Select(r => $"{r.N}: {BattleTactics.Card(r.AttackerTactic).Favours} against {BattleTactics.Card(r.DefenderTactic).Favours}, hulls lost {attacker} {r.AttackerLost}, {defender} {r.DefenderLost}" + (r.Fell.Length > 0 ? ". " + r.Fell.TrimEnd('.') : ""));
        string end = withdrew == "attacker" ? $" {attacker} withdrew." : withdrew == "defender" ? $" {defender} withdrew." : "";
        return $"The rounds at {place}. " + string.Join(". ", parts) + "." + end;
    }

    /// <summary>The prize crews' hulls join the taker's largest fleet in the system, as hulls of the default class.</summary>
    private void TakePrizes(World w, string taker, string from, string systemId, int prizes, string? player)
    {
        var into = w.Fleets.Values.Where(f => f.OwnerId == taker && !f.Moving && f.SystemId == systemId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        if (into == null) return;   // (the side that took them has no hull left to crew them from)
        if (into.Ships.Count == 0) into.Ships[_rules.DefaultClass] = into.Strength;
        into.Ships[_rules.DefaultClass] = into.Ships.GetValueOrDefault(_rules.DefaultClass) + prizes; into.Recount();
        w.Log($"Prize crews of {into.Name} take {Counted.Hulls(prizes)} of the enemy as their own.");
        WarLedger.Prizes(w, taker, from, prizes);
        if (taker == player) w.WorldFlags.Add("hulls_captured");
    }

    /// <summary>After a battle in rounds: the victors' commanders learn; the beaten side's take the defeat to heart; a commander who fell in a
    /// round is killed or wounded now, the battle over (a death in the head's near blood is a blood debt, docs/FEUD.md).</summary>
    private void RoundOutcomes(World w, JoinedBattle b, List<Character> winners, List<Character> losers, string winnerHouseId)
    {
        var fallen = new[] { b.Attacker, b.Defender }.Where(s => s.FallenId.Length > 0).ToDictionary(s => s.FallenId, s => s);
        foreach (var c in winners.Where(c => c.Alive && !(fallen.TryGetValue(c.Id, out var s) && s.Killed))) Learn(w, c);
        foreach (var c in losers.Where(c => c.Alive && !fallen.ContainsKey(c.Id)))
        { c.Stress = Math.Min(100, c.Stress + 6); AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet."); }
        foreach (var (id, s) in fallen.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (w.Char(id) is not { Alive: true } c) continue;
            bool lost = s.HouseId != winnerHouseId; var other = lost ? winners : losers;
            if (s.Killed)
            {
                w.Log(lost ? $"{c.Name} goes down with the line." : $"{c.Name} falls at {b.Place}, in the hour of victory.");
                string killers = b.Other(s.HouseId).HouseId;
                if (killers.Length > 0 && FeudSystem.BattleDeathBinds(w, c)) FeudSystem.Blood(w, c, killers, other.Where(x => x.Alive).OrderByDescending(a => a.CareerRank).ThenBy(a => a.Id, StringComparer.Ordinal).FirstOrDefault()?.Id, "battle");
                DynastySystem.Die(w, c.Id, "in battle");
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

    private static double[]? _chances;
    private static readonly object ChanceLock = new();
    /// <summary>The ratios of power the staff's table is reckoned at; between them it is read along the line, beyond the last it holds.</summary>
    private static readonly double[] ChanceRatios = { 1.0, 1.05, 1.1, 1.15, 1.2, 1.25, 1.3, 1.4, 1.5, 1.65, 1.8, 2.0, 2.5, 3.0, 4.0 };
    public const int ChanceHulls = 8, ChanceTrials = 600;

    /// <summary>The attacker's chance, in a hundred, of holding the field at these powers, by the staff's reckoning of the rounds: battles of
    /// <see cref="ChanceHulls"/> hulls a side fought out by the admirals at each ratio of power, once, by a fixed seed. Between 1 and 99, and the
    /// same seen from either side (the chance of one is a hundred less the other's).</summary>
    public static int ChanceOf(double pa, double pd)
    {
        if (pa <= 0 && pd <= 0) return 50; if (pd <= 0) return 99; if (pa <= 0) return 1;
        double hi = Math.Max(pa, pd), lo = Math.Min(pa, pd), r = hi / lo;
        var t = ChanceTable(); double p;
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

    private static double[] ChanceTable()
    {
        lock (ChanceLock)
        {
            if (_chances != null) return _chances;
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
                    bool tie = b.Withdrew.Length == 0 && (b.Attacker.Left <= 0) == (b.Defender.Left <= 0) && Math.Abs(b.Attacker.Power() - b.Defender.Power()) < 1e-9;
                    wins += tie ? 0.5 : WinnerOf(b) == b.Attacker.HouseId ? 1 : 0;
                }
                t[i] = Math.Max(t[i - 1], wins / ChanceTrials);
            }
            return _chances = t;
        }
    }

    /// <summary>A battle of plain hulls, for the staff's reckoning and for the measures (tests): each side's hulls of one weight, no commander,
    /// the order of battle given, no boarding or torpedoes unless asked for.</summary>
    public JoinedBattle Sample(int hullsA, double worthA, int hullsD, double worthD, string doctrineA, string doctrineD, ulong seed, bool boardA = false, bool boardD = false, bool torpA = false, bool torpD = false)
    {
        BattleSide Side(string id, int n, double q, string doc, bool board, bool torp) => new() { HouseId = id, Hulls = n, Left = n, Worth = Enumerable.Repeat(q, n).ToList(), Doctrine = doc, CanBoard = board, CanTorpedo = torp };
        return new JoinedBattle { Id = "sample", Seed = seed, Attacker = Side("a", hullsA, worthA, doctrineA, boardA, torpA), Defender = Side("d", hullsD, worthD, doctrineD, boardD, torpD) };
    }

    /// <summary>A battle's rounds fought out by the admirals on both sides, and nothing after them: no hull is struck from a fleet and no one
    /// dies (the staff's reckoning, and the measures). With no world, no treasury is spent and no commander falls.</summary>
    public void FightOutAlone(JoinedBattle b, World? w = null)
    {
        while (!b.Over)
        {
            var u = Draws(b.Seed, b.Rounds.Count + 1);
            string ta = Pick(Leanings(w, b, attacker: true), u[UAtt]), td = Pick(Leanings(w, b, attacker: false), u[UDef]);
            Fight(w, b, ta, td, u);
        }
    }

    /// <summary>A round of a sample battle with the attacker's tactic chosen and the defender's by its leanings, by the same draw a read of
    /// it is made from: for measuring what a read is worth to a player who plays against it (tests).</summary>
    public BattleRound SampleRound(JoinedBattle b, string attackerTactic)
    {
        var u = Draws(b.Seed, b.Rounds.Count + 1);
        return Fight(null, b, attackerTactic, Pick(Leanings(null, b, attacker: false), u[UDef]), u);
    }
}
