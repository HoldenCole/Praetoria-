using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A line of battle in three wings (docs/MILITARY.md, "The wings"). A wing faces the wing opposite it, and each round may be ordered to
/// come on, to draw back or to cut across; each of the three beats one of the others. A wing with no order keeps its station: a round in which
/// nobody gives a wing an order is fought exactly as it was before there were wings, and an order against a wing that keeps its station helps
/// neither side.</summary>
public static class Lanes
{
    public const int Count = 3, Left = 0, Centre = 1, Right = 2;
    public const string Keep = "", On = "on", Back = "back", Across = "across";
    public static readonly string[] Orders = { On, Back, Across };
    /// <summary>A battle is one of wings when the longer line joined it with this many hulls and the shorter with <see cref="Least"/>.</summary>
    public const int From = 3, Least = 2;
    /// <summary>What winning a wing's fight does to each side's fire there; what a flagship in the wing makes of it; what the card that suits the order adds.</summary>
    public const double WonStrikes = 0.28, LostStrikes = -0.18, FlagMult = 1.4, CardAdds = 0.10, ShipsAdd = 0.10, FreeStrikes = 0.30, FreeLost = -0.10;
    /// <summary>A commander whose wing is beaten is this much likelier to fall in the round.</summary>
    public const double FallMult = 1.6;
    /// <summary>An admiral of this skill can signal all three wings in a round; a lesser one two; a line with nobody to command it one.</summary>
    public const int AllAt = 5;

    public static bool Known(string o) => o is Keep or On or Back or Across;
    /// <summary>+1 when the first order beats the second, -1 when it is beaten, 0 for neither.</summary>
    public static int Beats(string a, string b) => (a, b) switch
    {
        (Back, On) or (On, Across) or (Across, Back) => 1,
        (On, Back) or (Across, On) or (Back, Across) => -1,
        _ => 0,
    };
    /// <summary>The order that beats this one, "" for a wing that keeps its station.</summary>
    public static string Counter(string o) => o switch { On => Back, Across => On, Back => Across, _ => Keep };
    /// <summary>The order that a card suits: won with that card, it goes further.</summary>
    public static string Suits(string tactic) => tactic switch
    { BattleTactics.Press or BattleTactics.Boarding => On, BattleTactics.Line => Back, BattleTactics.Skirmish or BattleTactics.Torpedoes => Across, _ => "none" };

    /// <summary>What two orders that do not beat one another do to the fire of both: the same to each.</summary>
    internal static double Even(string a, string b)
    {
        double One(string o) => o switch { On => 0.10, Back => -0.12, Across => 0.05, _ => 0 };
        return One(a) + One(b);
    }

    public static string Name(int lane) => lane switch { Left => "left", Right => "right", _ => "centre" };
    public static string Says(string order) => order switch { On => "come on", Back => "draw back", Across => "cut across", _ => "keep station" };

    /// <summary>The wing that hull <paramref name="i"/> of a side is in. The first three to be lost stand one in each.</summary>
    public static int Of(BattleSide s, int i) => i >= 0 && i < s.LaneOf.Count ? s.LaneOf[i] : (i % Count) switch { 0 => Centre, 1 => Left, _ => Right };
    /// <summary>Where the hull stands in its row, which it keeps for the whole battle whatever is lost round it.</summary>
    public static int Place(BattleSide s, int i) => i >= 0 && i < s.Places.Count ? s.Places[i] : i;
    public static int Afloat(BattleSide s, int lane) { int n = 0; for (int i = s.Lost; i < s.Hulls; i++) if (Of(s, i) == lane) n++; return n; }

    /// <summary>Every hull given its wing and its place, a hull that came late to the shortest wing.</summary>
    public static void Form(BattleSide s)
    {
        if (s.LaneOf.Count > s.Worth.Count) { s.LaneOf.Clear(); s.Places.Clear(); }
        while (s.Places.Count < s.LaneOf.Count) s.Places.Add(s.Places.Count);
        bool whole = s.LaneOf.Count == 0;
        while (s.LaneOf.Count < s.Worth.Count)
        {
            int i = s.LaneOf.Count;
            int lane = whole ? (i % Count) switch { 0 => Centre, 1 => Left, _ => Right }
                : new[] { Centre, Left, Right }.OrderBy(l => Enumerable.Range(s.Lost, i - s.Lost).Count(k => s.LaneOf[k] == l)).First();
            s.LaneOf.Add(lane); s.Places.Add(s.Places.Count == 0 ? 0 : s.Places.Max() + 1);
        }
    }
    /// <summary>The hulls of the wing that is hit the hardest stand first in the order they are lost, behind one that is damaged already.</summary>
    internal static void Expose(BattleSide s, int lane)
    {
        int from = s.Lost + (s.Damage > 1e-9 || s.Damage < -1e-9 ? 1 : 0), n = s.Worth.Count;
        if (from >= n || s.LaneOf.Count != n) return;
        var order = Enumerable.Range(from, n - from).OrderBy(i => s.LaneOf[i] == lane ? 0 : 1).ToList();   // a stable sort
        void Re<T>(List<T> list) { if (list.Count != n) return; var was = order.Select(i => list[i]).ToList(); for (int k = 0; k < was.Count; k++) list[from + k] = was[k]; }
        Re(s.Worth); Re(s.Classes); Re(s.Names); Re(s.Fleets); Re(s.LaneOf); Re(s.Places);
    }

    /// <summary>The wing the side's commander is in, or -1: nobody commands it, or they command from well behind the line.</summary>
    public static int FlagIn(BattleSide s)
    {
        if (s.Unled || s.Style == "flag" || s.Left <= 0) return -1;
        if (Afloat(s, s.FlagLane) > 0) return s.FlagLane;
        return new[] { Centre, Left, Right }.OrderByDescending(l => Afloat(s, l)).First();
    }
    /// <summary>A wing beaten in the round before is shaken: it takes no order, unless its commander is in it.</summary>
    public static bool IsShaken(BattleSide s, int lane) => s.Shaken.Contains(lane) && FlagIn(s) != lane;
    /// <summary>How many wings the side can signal in a round.</summary>
    public static int Signals(BattleSide s) => s.Unled ? 1 : s.Tactics >= AllAt ? 3 : 2;
    /// <summary>How each wing stood as a round began, for its record: its order, or that it was shaken, or that no ship was left in it.</summary>
    public const string Shaken = "shaken", Gone = "gone";
    internal static List<string> Stood(BattleSide s) => Enumerable.Range(0, Count).Select(l => Afloat(s, l) == 0 ? Gone : IsShaken(s, l) ? Shaken : OrderIn(s, l)).ToList();
    public static string OrderIn(BattleSide s, int lane) => lane < s.Orders.Count ? s.Orders[lane] : Keep;
}

public sealed partial class FleetSystem
{
    /// <summary>The battle is one of wings: both lines were long enough to form three.</summary>
    public static bool InWings(JoinedBattle b) => b.HandOf.Length > 0 && Math.Max(b.Attacker.Hulls, b.Defender.Hulls) >= Lanes.From && Math.Min(b.Attacker.Hulls, b.Defender.Hulls) >= Lanes.Least;

    /// <summary>Why a wing may not be given an order now, or null.</summary>
    public static string? WingRefusal(JoinedBattle b, string houseId, int lane)
    {
        var s = b.Side(houseId);
        if (!InWings(b)) return "there are too few ships here to fight in wings";
        if (lane is < 0 or >= Lanes.Count) return "there is no such wing";
        if (Lanes.Afloat(s, lane) == 0) return "there is no ship left in that wing";
        if (Lanes.IsShaken(s, lane)) return "that wing was beaten last round and will not answer: it steadies in a round, or at once if the flagship goes to it";
        return null;
    }
    /// <summary>Why these orders, a wing each from left to right, may not be given, or null. <paramref name="flag"/>: the wing the flagship goes to, -1 for where it is.</summary>
    public static string? OrdersRefusal(JoinedBattle b, string houseId, IReadOnlyList<string> orders, int flag = -1)
    {
        var s = b.Side(houseId);
        if (orders.Count > Lanes.Count || orders.Any(o => !Lanes.Known(o))) return "there is no such order";
        if (flag >= Lanes.Count) return "there is no such wing";
        if (orders.All(o => o.Length == 0) && flag < 0) return null;
        if (!InWings(b)) return "there are too few ships here to fight in wings";
        if (flag >= 0 && (Lanes.FlagIn(s) < 0 || Lanes.Afloat(s, flag) == 0)) return "the flagship cannot go there";
        int n = orders.Count(o => o.Length > 0), most = Lanes.Signals(s);
        if (n > most) return $"{(most == 1 ? "one wing" : most + " wings")} can be signalled in a round, and {n} were";
        int was = s.FlagLane; if (flag >= 0) s.FlagLane = flag;
        try { for (int l = 0; l < orders.Count; l++) if (orders[l].Length > 0 && WingRefusal(b, houseId, l) is { } no) return no; }
        finally { s.FlagLane = was; }
        return null;
    }

    /// <summary>How the other admiral is minded to order a wing, as weights: their temper, their numbers, the card they favour, and, with the skill
    /// for it, an answer to what the wing opposite did last. With what chance the wing is signalled at all is in the weight of no order.</summary>
    private List<(string Order, double Weight)> WingLeanings(World? w, JoinedBattle b, BattleSide me, int lane)
    {
        var them = me == b.Attacker ? b.Defender : b.Attacker;
        var free = Enumerable.Range(0, Lanes.Count).Where(l => Lanes.Afloat(me, l) > 0 && !Lanes.IsShaken(me, l)).ToList();
        if (!free.Contains(lane)) return new() { (Lanes.Keep, 1) };
        var c = me.CommanderId.Length > 0 ? w?.Char(me.CommanderId) : null; double ratio = me.Power() / Math.Max(1e-9, them.Power());
        var lean = Lanes.Orders.ToDictionary(o => o, _ => 1.0);
        if (lean.ContainsKey(Lanes.Suits(me.Doctrine))) lean[Lanes.Suits(me.Doctrine)] += 1;
        if (Bold(c) || ratio > 1.5) lean[Lanes.On] += 1;
        if (Careful(c) || ratio < 0.7) lean[Lanes.Back] += 1;
        bool open = Lanes.IsShaken(them, lane) || Lanes.Afloat(them, lane) == 0;
        if (open) { lean[Lanes.Back] = 0; lean[Lanes.On] += 1; }
        else if (me.Tactics >= 4 && b.Rounds.Count > 0)
        {
            string did = b.Rounds[^1].OrderOf(them == b.Attacker, lane);
            if (Lanes.Counter(did) is { Length: > 0 }) lean[Lanes.Counter(did)] += 2;
        }
        double told = Math.Min(1.0, Lanes.Signals(me) / (double)free.Count) * 0.9, sum = lean.Values.Sum();
        var all = Lanes.Orders.Where(o => lean[o] > 0).Select(o => (o, lean[o] / sum * told)).ToList();
        all.Insert(0, (Lanes.Keep, 1 - told));
        return all;
    }

    /// <summary>The other admiral's orders this round, a wing each, by the battle's own draw: the same whenever it is asked.</summary>
    public List<string> TheirOrders(World? w, JoinedBattle b, BattleSide them)
    {
        double U(string k) => new SplitMix64Rng(Hash($"{b.Id}|{b.Seed}|wings|{b.Rounds.Count}|{k}")).NextDouble();
        var free = Enumerable.Range(0, Lanes.Count).Where(l => Lanes.Afloat(them, l) > 0 && !Lanes.IsShaken(them, l)).OrderBy(l => U("told" + l)).Take(Lanes.Signals(them)).ToHashSet();
        var orders = new List<string>();
        for (int l = 0; l < Lanes.Count; l++)
        {
            if (!free.Contains(l) || U("idle" + l) >= 0.9) { orders.Add(Lanes.Keep); continue; }
            orders.Add(Pick(WingLeanings(w, b, them, l).Where(x => x.Order.Length > 0).ToList(), U("order" + l)));
        }
        return orders;
    }

    /// <summary>What is seen of the wing opposite: the order it seems to be about, how likely, in ten, and whether it is shaken or gone. Honest in
    /// the way the read of a card is: of the signs that say "about 7 in 10", seven come true.</summary>
    public sealed record WingSign(int Lane, string Order, int InTen, bool Shaken, bool Gone, bool Flag);

    public List<WingSign> SignsOf(World w, JoinedBattle b, string viewer)
    {
        var signs = new List<WingSign>(); if (!InWings(b)) return signs;
        var them = b.Other(viewer); var truth = TheirOrders(w, b, them); int flag = Lanes.FlagIn(them);
        double r = Math.Clamp(0.15 + 0.5 * Reliability(w, b, viewer), 0.2, 0.7);
        for (int l = 0; l < Lanes.Count; l++)
        {
            if (Lanes.Afloat(them, l) == 0) { signs.Add(new(l, "", 10, false, true, false)); continue; }
            if (Lanes.IsShaken(them, l)) { signs.Add(new(l, "", 10, true, false, false)); continue; }
            var lean = WingLeanings(w, b, them, l); var u = new SplitMix64Rng(Hash($"{b.Id}|{b.Seed}|sign|{b.Rounds.Count}|{l}"));
            string shown = u.NextDouble() < r ? truth[l] : Pick(lean, u.NextDouble());
            double p = lean.Where(x => x.Order == shown).Sum(x => x.Weight);
            signs.Add(new(l, shown, Math.Clamp((int)Math.Round(10 * (r + (1 - r) * p)), 1, 10), false, false, flag == l));
        }
        return signs;
    }

    /// <summary>The other admiral's flagship: in the centre as a rule, on a wing now and then; and, with the skill for it, to a wing that is shaken.</summary>
    private static void PlaceTheirFlag(JoinedBattle b)
    {
        if (b.HandOf.Length == 0) return;
        var them = b.Other(b.HandOf);
        if (b.Rounds.Count == 0) { ulong h = Hash(b.Id + "|flag|" + them.CommanderId) % 5; them.FlagLane = h == 0 ? Lanes.Left : h == 1 ? Lanes.Right : Lanes.Centre; }
        else if (them.Tactics >= 4 && them.Shaken.Where(l => Lanes.Afloat(them, l) > 0).OrderByDescending(l => Lanes.Afloat(them, l)).ThenBy(l => l).Cast<int?>().FirstOrDefault() is { } l) them.FlagLane = l;
    }

    /// <summary>What the wings do to each side's fire in a round, and which side had the better of each (+1 the attacker, -1 the defender). Each
    /// wing's part counts by its share of the side's hulls.</summary>
    private static (double A, double D, int[] Won) WingsFight(JoinedBattle b, string ta, string td)
    {
        var A = b.Attacker; var D = b.Defender; var won = new int[Lanes.Count];
        if (A.Orders.All(o => o.Length == 0) && D.Orders.All(o => o.Length == 0)) return (1, 1, won);
        double Share(BattleSide s, int lane) { double all = 0, here = 0; for (int i = s.Lost; i < s.Worth.Count; i++) { all += s.Worth[i]; if (Lanes.Of(s, i) == lane) here += s.Worth[i]; } return all <= 0 ? 0 : here / all; }
        double xa = 1, xd = 1; int fa = Lanes.FlagIn(A), fd = Lanes.FlagIn(D);
        for (int l = 0; l < Lanes.Count; l++)
        {
            string a = Lanes.OrderIn(A, l), d = Lanes.OrderIn(D, l); if (a.Length == 0 && d.Length == 0) continue;
            double sa = Share(A, l), sd = Share(D, l), oa, od;
            bool openD = sd <= 0 || Lanes.IsShaken(D, l), openA = sa <= 0 || Lanes.IsShaken(A, l);
            bool freeA = openD && a is (Lanes.On or Lanes.Across), freeD = openA && d is (Lanes.On or Lanes.Across);
            if (freeA && freeD) oa = od = Lanes.Even(a, d);
            else if (freeA) { won[l] = 1; oa = Lanes.FreeStrikes; od = Lanes.FreeLost; }
            else if (freeD) { won[l] = -1; od = Lanes.FreeStrikes; oa = Lanes.FreeLost; }
            else
            {
                won[l] = Lanes.Beats(a, d);
                if (won[l] == 0) oa = od = Lanes.Even(a, d);
                else
                {
                    double k = fa == l || fd == l ? Lanes.FlagMult : 1; bool aw = won[l] > 0;
                    double win = (Lanes.WonStrikes + (Lanes.Suits(aw ? ta : td) == (aw ? a : d) ? Lanes.CardAdds : 0) + (ShipRoles.Order(ShipRoles.Most(aw ? A : D, l)) == (aw ? a : d) ? Lanes.ShipsAdd : 0)) * k, lose = Lanes.LostStrikes * k;
                    (oa, od) = aw ? (win, lose) : (lose, win);
                }
            }
            xa += oa * sa; xd += od * sd;
        }
        return (Math.Max(0.4, xa), Math.Max(0.4, xd), won);
    }

    /// <summary>The round that decided a battle: the one in which the winner had the most the better of the exchange, and what won it, from one
    /// side's point of view. "" where the battle was one round, or no round stood out.</summary>
    public static string TurnedIn(BattleRecord rec, string viewer)
    {
        if (rec.Rounds.Count < 2 || rec.Withdrew.Length > 0) return "";
        bool winA = rec.WinnerId == rec.AttackerId, mineWon = rec.WinnerId == viewer, viewA = rec.AttackerId == viewer;
        double Gain(BattleRound r) => winA ? r.DefenderStruck - r.AttackerStruck : r.AttackerStruck - r.DefenderStruck;
        var best = rec.Rounds.OrderByDescending(Gain).First(); if (Gain(best) <= 0) return "";
        var why = new List<string>();
        int wing = Enumerable.Range(0, best.WingWon.Count).Where(l => best.WingWon[l] == (winA ? 1 : -1)).OrderByDescending(l => (winA ? best.DefenderWingLost : best.AttackerWingLost).ElementAtOrDefault(l)).Select(l => l + 1).FirstOrDefault() - 1;
        if ((winA ? 1 : -1) == best.Edge) why.Add($"{(mineWon ? "your" : "their")} {Played(winA ? best.AttackerTactic : best.DefenderTactic)} caught {(mineWon ? "their" : "your")} {Played(winA ? best.DefenderTactic : best.AttackerTactic)}");
        if (wing >= 0 && best.OrderOf(!winA, wing) != Lanes.Gone) why.Add(mineWon ? $"their ships facing your {Lanes.Name(wing)}{(wing == Lanes.Centre ? "" : " wing")} were beaten" : $"your {Lanes.Name(wing)}{(wing == Lanes.Centre ? "" : " wing")} was beaten");
        if (winA ? best.AttackerSent : best.DefenderSent) why.Add($"{(mineWon ? "your" : "their")} reserve went in");
        if (winA ? best.DefenderFell : best.AttackerFell) why.Add($"{(mineWon ? "their" : "your")} commander fell");
        string lead = $"The battle turned {(mineWon ? "your way" : "against you")} in round {best.N}";
        return why.Count == 0 ? lead + ", on the weight of fire alone." : lead + ", when " + SenateSystem.AndList(why) + ".";
    }
}
