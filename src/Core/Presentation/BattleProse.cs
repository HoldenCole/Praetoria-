using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The battle as a scene (docs/MILITARY.md, "The battle as a scene"; the reader of science fiction's wish 7): the field named before the
/// first round, a line of prose for each round from the pool in content/fleets/battle_words.json keyed to the cards and the edge, the hulls
/// hit and lost by name, and how each side's blow became the hulls it sank (the war gamer's W-4). Told from the viewer's side. Every line is
/// picked by a hash of the battle and the round, so a battle reads the same each time it is opened.
/// </summary>
public static class BattleProse
{
    /// <summary>The rule a round's losses follow, for the hover beside them. A side brings strength; what it takes is damage (round 2, G-07:
    /// "strength" for what a side brings, "damage" for what it takes, on every screen).</summary>
    public const string Rule = "A side's fire is its strength now × its card's strike × the edge (half again for the card that beats the other's, half less for the card beaten) "
        + "× its admiral's tactics over the other's (3% a point) × the dice (0.5 to 1.5). "
        + "The damage it does is that fire × what the other side's card lets through: the press and boarding add a fifth (×1.2), the line and torpedoes take it all (×1), skirmish lets 0.7 of it through, dressing the line three quarters, withdrawing half. A battle of four rounds or five is fought at a lighter pace a round. "
        + "Hulls go whole, in the order they are lost, while the damage and what was already carried cover their strength; what is left over is carried on the next hull, for the next fire to finish. "
        + "Where both lines stand after the last round, the side that took the more damage gives way, whichever was the stronger, and a hull of it already burning cannot get away and is lost.";

    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
    private static string Pick(BattleWords words, string key, string seed) =>
        words.Rounds.TryGetValue(key, out var l) && l.Count > 0 ? l[(int)(Hash(seed + "|" + key) % (ulong)l.Count)] : "";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Hull names in a phrase: "the Ardent", "the Ardent and the Vigil", "the Ardent, the Vigil and 2 more".</summary>
    public static string Hulls(IReadOnlyList<string> names)
    {
        var n = names.Where(x => x.Length > 0).Select(x => "the " + x).ToList();
        if (n.Count == 0) return "";
        if (n.Count == 1) return n[0];
        if (n.Count <= 3) return string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1];
        return string.Join(", ", n.Take(2)) + $" and {n.Count - 2} more";
    }

    /// <summary>Where in the system a battle is fought: at its gas giant, in its belt, or over its first world (by its class). The ground of the
    /// battle is the same (<see cref="FleetSystem.GroundOf"/>).</summary>
    public const string NarrowsField = "narrows";
    public static string FieldKey(World w, string systemId, string seed)
    {
        var s = w.Galaxy?.System(systemId); if (s == null) return "any"; if (Systems.NarrowsSystem.At(w, systemId)) return NarrowsField;
        var keys = new List<string>();
        if (s.Bodies.Any(b => b.Class == "gas" && !b.IsPrimary)) keys.Add("giant");
        if (s.Belt > 0 || s.Bodies.Any(b => b.Class == "belt")) keys.Add("belt");
        keys.Add(s.Primary.Class);
        return keys[(int)(Hash(seed + "|field") % (ulong)Math.Min(2, keys.Count))];   // the first two that fit: the giant or the belt, else the world
    }

    /// <summary>The field before the first round: by the system's primary world, a gas giant there, or a belt.</summary>
    public static string Field(World w, BattleWords words, string systemId, string seed)
    {
        var s = w.Galaxy?.System(systemId); if (s == null) return "";
        var giant = s.Bodies.FirstOrDefault(b => b.Class == "gas" && !b.IsPrimary);
        string key = FieldKey(w, systemId, seed);
        if (!words.Fields.TryGetValue(key, out var said) || said.Count == 0) key = "any";
        if (!words.Fields.TryGetValue(key, out said) || said.Count == 0) return "";
        var lines = words.Fields[key];
        string line = lines[(int)(Hash(seed + "|" + key) % (ulong)lines.Count)]; if (s.Name == s.Primary.Name) line = line.Replace(", at {place}.", ".");   // "High over the green of Aurelia Prime, at Aurelia Prime"
        if (s.Primary.Name.EndsWith(s.Name, StringComparison.OrdinalIgnoreCase) || s.Name.EndsWith(s.Primary.Name, StringComparison.OrdinalIgnoreCase)) line = line.Replace("{world}, at {place}", "{world}");   // "in the bands of Kettle Deep, at Kettle Deep"
        return line.Replace("{place}", s.Name).Replace("{world}", s.Primary.Name).Replace("{giant}", giant?.Name ?? s.Name);
    }

    /// <summary>Who had the better of a round, from the viewer's side: +1 the viewer, −1 the other, 0 neither. By the hulls each lost in it; with
    /// as many lost, by the damage each took, where one took a quarter more than the other.</summary>
    public static int Outcome(BattleRound r, bool viewerAttacks)
    {
        int lostMine = viewerAttacks ? r.AttackerLost : r.DefenderLost, lostTheirs = viewerAttacks ? r.DefenderLost : r.AttackerLost;
        if (lostMine != lostTheirs) return lostTheirs > lostMine ? 1 : -1;
        double onMine = viewerAttacks ? r.AttackerStruck : r.DefenderStruck, onTheirs = viewerAttacks ? r.DefenderStruck : r.AttackerStruck;
        return onTheirs > 1.25 * onMine + 0.05 ? 1 : onMine > 1.25 * onTheirs + 0.05 ? -1 : 0;
    }

    /// <summary>What the orders of a round came to besides its cards: the reserves that went in, and what each line's fire was kept for. "" for none.</summary>
    public static string OrdersSay(BattleRound r, bool viewerAttacks)
    {
        var said = new List<string>(); bool us = viewerAttacks ? r.AttackerSent : r.DefenderSent, them = viewerAttacks ? r.DefenderSent : r.AttackerSent;
        string aim = viewerAttacks ? r.AttackerAim : r.DefenderAim; string card = viewerAttacks ? r.AttackerTactic : r.DefenderTactic;
        if (us && them) said.Add("Both reserves went in at the same moment, and met in the middle.");
        else if (us) said.Add("Your reserve came out from behind the line and went in fresh.");
        else if (them) said.Add("The ships that they had kept back came in, all together, with their guns cold and full racks.");
        if (card != BattleTactics.Withdraw && aim == LineOut.Flagship) said.Add(r.Fell.Length > 0 && (viewerAttacks ? r.DefenderFell : r.AttackerFell) ? "Every gun that would bear was laid on their flagship, and it told." : "Every gun that would bear was laid on their flagship. It is still signalling.");
        else if (card != BattleTactics.Withdraw && aim == LineOut.Guns) said.Add("Your gunners went for their gun decks. They will be slower to answer next time.");
        return string.Join(" ", said);
    }

    /// <summary>What the wings did in a round, a sentence each for those that had orders: "On the left you drew back as they came on, and had the
    /// better of it: 2 of theirs were lost there."</summary>
    public static List<string> WingsSay(BattleRound r, bool viewerAttacks)
    {
        var said = new List<string>();
        for (int l = 0; l < r.WingWon.Count; l++)
        {
            string mine = r.OrderOf(viewerAttacks, l), theirs = r.OrderOf(!viewerAttacks, l); bool Idle(string o) => o is Lanes.Keep or Lanes.Shaken or Lanes.Gone; if (Idle(mine) && Idle(theirs)) continue;
            int won = viewerAttacks ? r.WingWon[l] : -r.WingWon[l]; var lostUs = viewerAttacks ? r.AttackerWingLost : r.DefenderWingLost; var lostThem = viewerAttacks ? r.DefenderWingLost : r.AttackerWingLost;
            static bool Lone(string a, string b) => a == Lanes.Gone || b == Lanes.Gone;
            static string Did(string o) => o switch { Lanes.On => "came on", Lanes.Back => "drew back", Lanes.Across => "cut across", Lanes.Shaken => "were shaken still", _ => "kept station" };
            string where = l == Lanes.Centre ? "In the centre" : "On the " + Lanes.Name(l), what = theirs == Lanes.Gone ? $"you {Did(mine)}, with none of theirs left to stop it" : mine == Lanes.Gone ? $"they {Did(theirs)}, with none of yours left to stop it" : mine == theirs ? $"both sides {Did(mine)}" : $"you {Did(mine)} as they {Did(theirs)}";
            int u = l < lostUs.Count ? lostUs[l] : 0, t = l < lostThem.Count ? lostThem[l] : 0;
            string cost = u + t == 0 ? "" : (won > 0 && u > t || won < 0 && t > u || won == 0 && !Lone(mine, theirs) ? ", though " : ": ") + (t == 0 ? $"you lost {Counted.Hulls(u)} there" : u == 0 ? $"they lost {Counted.Hulls(t)} there" : $"{Counted.Hulls(t)} of theirs and {u} of yours were lost there");
            bool empty = mine == Lanes.Gone || theirs == Lanes.Gone;
            said.Add($"{where} {what}{(empty ? "" : won > 0 ? ", and yours had the better of it" : won < 0 ? ", and theirs had the better of it" : ", and neither gave way")}{cost}.");
        }
        return said;
    }

    /// <summary>The pool the round's first sentence is drawn from: the cards and the edge, where the round went as the edge would have it;
    /// "edge_lost" where the viewer had the edge and the other side had the better of the round, "edge_beaten" the other way about (round 2,
    /// G-04: the sentence said their press broke on the line, and the line lost two hulls to none). With neither edge, the cards' line,
    /// and the round's result after it.</summary>
    public static string CardKey(string mine, string theirs, int edge, int outcome) =>
        mine == BattleTactics.Withdraw ? "you_withdraw" : theirs == BattleTactics.Withdraw ? "they_withdraw"
        : edge > 0 ? (outcome < 0 ? "edge_lost" : $"{mine}>{theirs}")
        : edge < 0 ? (outcome > 0 ? "edge_beaten" : $"{mine}<{theirs}")
        : $"{mine}={theirs}";

    /// <summary>Whose card beat whose in a round, from the viewer's side. With neither, it says what decided the round instead, so it does not
    /// read against the round's own line (the playtest of 2026-12, W6: "The round went your way ... Neither had the edge").</summary>
    public static string EdgeSays(string ours, string theirs, int edge) =>
        edge > 0 ? $"The edge was yours: {BattleTactics.Card(ours).Favours} beats {BattleTactics.Card(theirs).Favours}, and a ship caught out of place is easily lost."
        : edge < 0 ? $"The edge was theirs: {BattleTactics.Card(theirs).Favours} beats {BattleTactics.Card(ours).Favours}."
        : ours == theirs ? $"Both played {BattleTactics.Card(ours).Favours}, and neither card beat the other: the round went by the dice and the weight of fire."
        : $"Neither card beat the other: {BattleTactics.Card(ours).Favours} against {BattleTactics.Card(theirs).Favours} went by the dice and the weight of fire.";

    /// <summary>A round in a line or two of prose, from the viewer's side: what the cards did, as the round went, then the hulls lost and hit,
    /// by name. A side's "line" is said only where it played the line (G-04); a hull hit is said to keep her place, and one hit again to be hit
    /// again. <paramref name="myDamageBefore"/> and <paramref name="theirDamageBefore"/> are the damage each side carried into the round.</summary>
    public static string Round(BattleWords words, string battleId, BattleRound r, bool viewerAttacks, IReadOnlyList<string> myNames, IReadOnlyList<string> theirNames, int myLostBefore, int theirLostBefore,
        double myDamageBefore = 0, double theirDamageBefore = 0)
    {
        string seed = battleId + "|" + r.N;
        string mine = viewerAttacks ? r.AttackerTactic : r.DefenderTactic, theirs = viewerAttacks ? r.DefenderTactic : r.AttackerTactic;
        int edge = viewerAttacks ? r.Edge : -r.Edge, outcome = Outcome(r, viewerAttacks);
        string key = CardKey(mine, theirs, edge, outcome);
        static string Played(string who, string t) => who + " " + FleetSystem.Played(t);
        string said = Pick(words, key, seed).Replace("{Yours}", Played("Your", mine)).Replace("{yours}", Played("your", mine)).Replace("{Theirs}", Played("Their", theirs)).Replace("{theirs}", Played("their", theirs));
        bool withdrew = mine == BattleTactics.Withdraw || theirs == BattleTactics.Withdraw;
        if (said.Length == 0 && edge == 0 && mine == BattleTactics.Torpedoes) said = Pick(words, "torpedoes=any", seed);
        if (said.Length == 0 && edge == 0 && theirs == BattleTactics.Torpedoes) said = Pick(words, "any=torpedoes", seed);
        if (said.Length == 0 && mine == BattleTactics.Dress) said = Pick(words, "dress=any", seed); if (said.Length == 0 && theirs == BattleTactics.Dress) said = Pick(words, "any=dress", seed);
        string result = Pick(words, outcome > 0 ? "win" : outcome < 0 ? "lose" : "even", seed);
        var parts = new List<string> { said };
        if (!withdrew && (said.Length == 0 || edge == 0)) parts.Add(result);   // the cards' line says nothing of who had the better of it: the result does
        int lostMine = viewerAttacks ? r.AttackerLost : r.DefenderLost, lostTheirs = viewerAttacks ? r.DefenderLost : r.AttackerLost;
        double dmgMine = viewerAttacks ? r.AttackerDamage : r.DefenderDamage, dmgTheirs = viewerAttacks ? r.DefenderDamage : r.AttackerDamage;
        // a hull is said to be hit only in a round that struck it: damage carried from before is not a new hit (round 3: "was hit again"
        // for 0.0 damage)
        double struckMine = viewerAttacks ? r.AttackerStruck : r.DefenderStruck, struckTheirs = viewerAttacks ? r.DefenderStruck : r.AttackerStruck;
        string Names(IReadOnlyList<string> all, int from, int n) => Hulls(all.Skip(from).Take(n).ToList());
        // the hulls lost in the round, sunk and taken apart: the last of those lost in it are the ones the other side's prize crews took,
        // as the result and the record count them (round 3, the war gamer: "Their prize crews took 1 hull of yours", then "3 of yours sunk")
        void Lost(string side, IReadOnlyList<string> names, int before, int lost, int taken, string you)
        {
            if (lost <= 0) return;
            taken = Math.Clamp(taken, 0, lost); int sunk = lost - taken;
            if (sunk > 0) { var h = Names(names, before, sunk); parts.Add(h.Length > 0 ? Cap(Pick(words, side + "_lost", seed).Replace("{hulls}", h)) : $"{you} lost {Counted.Hulls(sunk)}."); }
            if (taken > 0)
            {
                var h = Names(names, before + sunk, taken); string key = side + "_taken";
                parts.Add(h.Length > 0 && words.Rounds.ContainsKey(key) ? Cap(Pick(words, key, seed).Replace("{hulls}", h)) : $"{(side == "yours" ? "Their" : "Your")} prize crews took {Counted.Hulls(taken)}.");
            }
        }
        Lost("yours", myNames, myLostBefore, lostMine, viewerAttacks ? r.DefenderPrizes : r.AttackerPrizes, "You");
        Lost("theirs", theirNames, theirLostBefore, lostTheirs, viewerAttacks ? r.AttackerPrizes : r.DefenderPrizes, "They");
        if (lostMine == 0 && lostTheirs == 0) parts.Add(Pick(words, "none_lost", seed));
        // the hull carrying damage after the round, said as hard as it was hit (round 3, the war gamer: "was hit hard" for 0.4 of a 5.5 hull,
        // "hit again" for nothing): grazed under a quarter of what she weighs, hit to three in five, hit hard past it; hit again only where
        // she carried damage into the round, none of her side was lost and the round added a twentieth of her weight or more
        double weightMine = viewerAttacks ? r.AttackerHullWeight : r.DefenderHullWeight, weightTheirs = viewerAttacks ? r.DefenderHullWeight : r.AttackerHullWeight;
        string Hit(string side, double before, int lost, double after, double weight)
        {
            string Has(string key, string fallback) => words.Rounds.ContainsKey(key) ? key : fallback;
            bool again = before > 0.005 && lost == 0;
            if (weight <= 0) return again ? Has(side + "_hit_again", side + "_hit") : side + "_hit";   // a round of a save from before, without the weight
            if (again) return (after - before) / weight < 0.05 ? "" : Has(side + "_hit_again", side + "_hit");
            double share = after / weight;
            return share < 0.25 ? Has(side + "_grazed", side + "_hit") : share < 0.6 ? side + "_hit" : Has(side + "_hit_hard", side + "_hit");
        }
        // and only where the round struck at all (a round that struck nothing says no hull was hit)
        void Damaged(string side, IReadOnlyList<string> names, int at, double before, int lost, double after, double weight, double struck)
        {
            if (after <= 0 || struck <= 0.005 || at >= names.Count || names[at] is not { Length: > 0 } hull) return;
            string key = Hit(side, before, lost, after, weight); if (key.Length == 0) return;
            parts.Add(Cap(Pick(words, key, seed).Replace("{hull}", "the " + hull)));
        }
        Damaged("yours", myNames, myLostBefore + lostMine, myDamageBefore, lostMine, dmgMine, weightMine, struckMine);
        Damaged("theirs", theirNames, theirLostBefore + lostTheirs, theirDamageBefore, lostTheirs, dmgTheirs, weightTheirs, struckTheirs);
        return string.Join(" ", parts.Where(p => p.Length > 0));
    }

    /// <summary>How a side's fire became the hulls the other lost, in a sentence (the war gamer's W-4 and the Paradox player's "blows to hulls
    /// is not shown anywhere"): the fire, what the other side's card did to it (round 2, G-07: "their Press adds a fifth: ×1.2", "their
    /// Skirmish lets 0.7 of it through"), the damage with what was already carried, the hulls it sank and what is carried on the next.</summary>
    public static string Blow(bool yours, double blow, string targetTactic, double struck, double carriedBefore, int sunk, double hullWeight, double carriedAfter)
    {
        var card = BattleTactics.Card(targetTactic);
        string who = yours ? "Your" : "Their", target = yours ? "their" : "your";
        string home = $"{struck:0.0} damage" + (carriedBefore > 0.005 ? $", with {carriedBefore:0.0} already carried" : "");
        string result = sunk > 0 ? $"{Counted.Hulls(sunk)} sunk" : $"short of a hull (one is {hullWeight:0.0} strong)";
        string after = carriedAfter > 0.005 ? $", {carriedAfter:0.0} carried on the next" : "";
        return $"{who} fire {blow:0.0}; {target} {card.Name} {Through(card.Takes)}: {home}; {result}{after}.";
    }

    /// <summary>What a card does to the fire it meets, in words with the figure: "adds a fifth: ×1.2", "takes it all: ×1", "lets 0.7 of it
    /// through", "lets half of it through: ×0.5".</summary>
    public static string Through(double takes) =>
        Math.Abs(takes - 1) < 1e-9 ? "takes it all: ×1"
        : Math.Abs(takes - 1.2) < 1e-9 ? "adds a fifth: ×1.2"
        : Math.Abs(takes - 0.5) < 1e-9 ? "lets half of it through: ×0.5"
        : takes > 1 ? $"adds {Math.Round(100 * (takes - 1))}%: ×{takes:0.0#}"
        : $"lets {takes:0.0#} of it through";

    /// <summary>The staff's chance as a read, before a round (round 2, G-02): "about 55 in 100: 45 if he keeps the line, 65 if he presses".
    /// Where what they play moves it less than three points, the figure alone. <paramref name="admiral"/> is the other side's, or null where
    /// their captains fight it.</summary>
    public static string SpanSays(FleetSystem.ChanceSpan span, Character? admiral)
    {
        string by = SpanBy(span, admiral);
        return $"about {span.About} in 100" + (by.Length > 0 ? ": " + by : "");
    }

    /// <summary>The span alone, "45 if he keeps the line, 65 if he presses", for the battle window's line "The staff gives you about 55 in 100
    /// of holding the field: ..."; "" where what they play moves the chance less than three points.</summary>
    public static string SpanBy(FleetSystem.ChanceSpan span, Character? admiral)
    {
        if (!span.Matters) return "";
        var (lt, lc) = span.Low; var (ht, hc) = span.High;
        return $"{lc} if {Plays(admiral, lt)}, {hc} if {Plays(admiral, ht)}";
    }

    /// <summary>"he keeps the line", "she presses", "their captains board".</summary>
    public static string Plays(Character? c, string tactic)
    {
        string who = c == null ? "their captains" : Pronoun.He(c);
        string V(string plain, string withS) => c == null ? plain : Pronoun.Verb(c, plain, withS);
        string does = tactic switch
        {
            BattleTactics.Line => V("keep", "keeps") + " the line", BattleTactics.Press => V("press", "presses"), BattleTactics.Skirmish => V("skirmish", "skirmishes"),
            BattleTactics.Boarding => V("board", "boards"), BattleTactics.Torpedoes => V("fire", "fires") + " torpedoes", BattleTactics.Withdraw => V("withdraw", "withdraws"), BattleTactics.Dress => V("dress", "dresses") + " the line",
            _ => V("play", "plays") + " " + BattleTactics.Card(tactic).Favours,
        };
        return who + " " + does;
    }

    /// <summary>"one jump", "three jumps".</summary>
    public static string Jumps(int n) => $"{Counted.Word(n)} jump{(n == 1 ? "" : "s")}";

    /// <summary>Where what was left of the beaten side went, in a sentence from the viewer's side (round 2, G-10 and G-11: "had no port to run to"
    /// over its own seat; "withdrew, and the fleet stayed under a siege with no word of where it stood"): the port it fell back to, how far
    /// and when it comes there; the world of its own it sheltered at, and why; or that it scattered. "" where the viewer won and nothing of
    /// theirs was left, or the record has none of it (one kept before round 2).</summary>
    public static string FallBack(BattleRecord rec, string viewer)
    {
        bool beaten = rec.WinnerId != viewer, drew = rec.DrewOff(viewer);
        int left = beaten ? (rec.AttackerId == viewer ? rec.AttackerHulls - rec.AttackerLost : rec.DefenderHulls - rec.DefenderLost) : 0;
        if (rec.FellBackTo.Length > 0)
        {
            string where = $"{rec.FellBackPlace}, {Jumps(rec.FellBackJumps)}" + (rec.FellBackWhen.Length > 0 ? $"; there in {rec.FellBackWhen}" : "");
            if (!beaten) return $"What was left of theirs fell back to {where}.";
            return rec.Withdrew.Length > 0 && (rec.Withdrew == "attacker") == (rec.AttackerId == viewer)
                ? (drew ? $"Withdrew to {where}." : $"Withdrew with the {Counted.Hulls(left)} left to you to {where}.")
                : $"The {Counted.Hulls(left)} left to you fell back to {where}.";
        }
        if (rec.Sheltered.Length > 0)
            return beaten ? $"The {Counted.Hulls(left)} left to you sheltered under the guns of {rec.Sheltered}: no other port of yours or your friends' was within reach."
                : $"What was left of theirs sheltered under the guns of {rec.Sheltered}: they had no other port within reach.";
        if (rec.Scattered > 0)
            return beaten ? $"What was left to you had no port within reach, and scattered: {Counted.Hulls(rec.Scattered)} lost." : $"What was left of theirs had no port to run to, and scattered: {Counted.Hulls(rec.Scattered)} lost.";
        return "";
    }

    /// <summary>The hulls of one side taken by the other's prize crews, by their place in the side's line (the order they are lost): in each
    /// round, the last of those the side lost in it, as many as the other's crews took. At most <paramref name="cap"/>, the prizes the taker
    /// kept (<see cref="BattleRecord.PrizesBy"/>). The battle window draws these crossing to the taker's row (round 2, G-01).</summary>
    public static List<int> TakenFrom(IReadOnlyList<BattleRound> rounds, bool attacker, int cap = int.MaxValue)
    {
        var taken = new List<int>(); int before = 0;
        foreach (var r in rounds)
        {
            int lost = attacker ? r.AttackerLost : r.DefenderLost, by = Math.Clamp(attacker ? r.DefenderPrizes : r.AttackerPrizes, 0, lost);
            for (int i = before + lost - by; i < before + lost && taken.Count < cap; i++) taken.Add(i);
            before += lost;
        }
        return taken;
    }

    /// <summary>The result's head, from the viewer's side: "You hold the field", "You withdrew", "The day is theirs".</summary>
    public static string Head(BattleRecord rec, string viewer) =>
        rec.WinnerId == viewer ? "You hold the field"
        : rec.Withdrew.Length > 0 && (rec.Withdrew == "attacker") == (rec.AttackerId == viewer) ? "You withdrew"
        : "The day is theirs";

    /// <summary>What each side lost, in one line, the other side's first where the viewer won: "3 of theirs sunk, 1 taken;
    /// none of yours lost". The figures are the record's (<see cref="BattleRecord.LostBy"/>): sunk, taken by prize crews and scattered add up
    /// to the hulls lost every other screen gives.</summary>
    public static string Tally(BattleRecord rec, string viewer)
    {
        string foe = rec.AttackerId == viewer ? rec.DefenderId : rec.AttackerId;
        string Side(string house, string by, string whose)
        {
            int all = rec.LostBy(house), gone = rec.ScatteredBy(house), taken = Math.Clamp(rec.PrizesBy(by), 0, all - gone), sunk = all - taken - gone;
            if (all == 0) return $"none of {whose} lost";
            var parts = new List<string>();
            if (sunk > 0) parts.Add($"{sunk} sunk"); if (taken > 0) parts.Add($"{taken} taken"); if (gone > 0) parts.Add($"{gone} scattered");
            int sp = parts[0].IndexOf(' ');
            parts[0] = parts[0][..sp] + $" of {whose}" + parts[0][sp..];
            return string.Join(", ", parts);
        }
        string theirs = Side(foe, viewer, "theirs"), yours = Side(viewer, foe, "yours");
        return rec.WinnerId == viewer ? theirs + "; " + yours : yours + "; " + theirs;
    }

    /// <summary>The battle in one line under the final strip (round 2, G-01: "the result itself is a long scroll of text with no summary"):
    /// "You hold the field: 3 of theirs sunk, 1 taken; none of yours lost".</summary>
    public static string Summary(BattleRecord rec, string viewer) => Head(rec, viewer) + ": " + Tally(rec, viewer);

    /// <summary>The hull of the beaten side left burning after the third round (G-08), in a sentence from the viewer's side, or "". It is
    /// lost when the rounds are over, not in one of them, and it says so (persona playtest, round 3: three rounds of "You lost no hull",
    /// then a hull lost "as your line gave way"); a side of one hull has no line to give way.</summary>
    public static string Burning(BattleRecord rec, string viewer)
    {
        if (rec.LeftBehind.Length == 0) return "";
        bool theirs = rec.WinnerId == viewer; string loser = theirs ? (rec.AttackerId == viewer ? rec.DefenderId : rec.AttackerId) : viewer;
        int hulls = loser == rec.AttackerId ? rec.AttackerHulls : rec.DefenderHulls;
        string gave = hulls > 1 ? $" as {(theirs ? "their" : "your")} line gave way" : "";
        return $"When the rounds were done, the {rec.LeftBehind}{(theirs ? " of theirs" : "")}, burning, could not get away{gave}, and was lost.";
    }
}
