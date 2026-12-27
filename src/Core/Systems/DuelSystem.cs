using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What a blow is likely to do, as the player is told it before they choose: the chance in a hundred of touching and of being touched.</summary>
public readonly record struct DuelOdds(int Touch, int Touched, bool Opens, bool Opened);

/// <summary>
/// Two people with blades (docs/MILITARY.md, "Blade to blade"), a beat at a time. In each beat the other's body gives away what they are about to do, and the reading is
/// honest: either it is sure, or it is one of two things and the odds of each are told. The player then chooses. A guard turns a blow and leaves whoever struck it open; a thrust
/// stops somebody coming in; closing breaks a guard, and so does a feint; a feint is nothing against a real blow. Breath, ground and wounds decide the rest.
/// </summary>
public static class DuelSystem
{
    public const int MaxBeats = 40;
    /// <summary>How often each blow lands, before skill: (what A does, what B does) to A's chance of touching B. The other's is read the other way about.</summary>
    private static readonly Dictionary<(string, string), double> Lands = new()
    {
        [("cut", "cut")] = .72, [("cut", "thrust")] = .52, [("cut", "feint")] = 1.2, [("cut", "guard")] = .40, [("cut", "back")] = .32, [("cut", "close")] = .85,
        [("thrust", "cut")] = .85, [("thrust", "thrust")] = .74, [("thrust", "feint")] = 1.1, [("thrust", "guard")] = .50, [("thrust", "back")] = .52, [("thrust", "close")] = 1.3,
        [("close", "cut")] = .45, [("close", "thrust")] = .18, [("close", "feint")] = .8, [("close", "guard")] = .50, [("close", "back")] = .08, [("close", "close")] = .45,
        [("feint", "cut")] = .12, [("feint", "thrust")] = .15, [("feint", "feint")] = 0, [("feint", "guard")] = .14, [("feint", "back")] = 0, [("feint", "close")] = .1,
    };
    private static readonly Dictionary<string, double> Costs = new() { ["cut"] = 12, ["thrust"] = 11, ["feint"] = 7, ["guard"] = 3, ["back"] = 4, ["close"] = 15 };

    public static double Next(DuelFight d) { d.Seed ^= d.Seed << 13; d.Seed ^= d.Seed >> 7; d.Seed ^= d.Seed << 17; return (d.Seed >> 11) / (double)(1UL << 53); }
    public static ulong SeedOf(string key) { ulong h = 14695981039346656037; foreach (char c in key) h = (h ^ c) * 1099511628211; return h == 0 ? 1 : h; }

    /// <summary>A duel to the first deep wound ends when one of them is down to this much blood: two touches as a rule, or one that goes right in.</summary>
    public const int DeepAt = 64;
    /// <summary>How many touches win a bout with blunted blades.</summary>
    public const int Touches = 3;
    /// <summary>In a dispute the circle is small: steps to the line behind each of them; a blow this hard, or a rush that goes home, drives whoever takes it back one.</summary>
    public const int LineSteps = 3, DrivenBy = 17;
    /// <summary>How much more surely a friend is read: they are not trying to hide it.</summary>
    public const double FriendShows = .3;
    public static DuelFight Draw(string id, string scene, string place, string terms, string cause, Duellist me, Duellist foe, string kind = "")
    {
        if (terms == "line") me.Ground = foe.Ground = LineSteps;
        var d = new DuelFight { Kind = kind, Id = id, Scene = scene, Place = place, Terms = terms, Cause = cause, Sides = new[] { me, foe }, Seed = SeedOf(id) }; for (int i = 0; i < 6; i++) Next(d); Read(d); return d;
    }

    /// <summary>Why a blow cannot be chosen now, or null.</summary>
    public static string? Cannot(DuelFight d, int side, string move) => move == Blow.Back && d.Sides[side].Ground <= 0 ? d.Terms == "line" ? "Your heel is on the line. One step back and you have lost." : "There is no more ground behind you to give." : move != Blow.Guard && move != Blow.Back && d.Sides[side].Breath < 8 ? "You have no breath left for it." : null;

    private static bool Strikes(string m) => m is Blow.Cut or Blow.Thrust or Blow.Close;
    /// <summary>The chance that <paramref name="a"/>, doing one thing, touches <paramref name="b"/>, doing another.</summary>
    private static double Touch(Duellist a, Duellist b, string did, string met)
    {
        if (!Lands.TryGetValue((did, met), out double k) || k == 0) return 0;
        double p = .50 + (a.Skill - b.Skill) * .028 + (a.Breath - 60) * .0022 - Math.Max(0, 30 - b.Breath) * -.004 - a.Arm * .06 - (did == Blow.Close ? a.Leg * .08 : 0) - a.Face * .03;
        // what has been seen twice running is looked for
        int same = 0; for (int i = a.Did.Count - 1; i >= 0 && a.Did[i] == did && same < 3; i--) same++; p -= same * .10; return Math.Clamp(p * k + b.Open * .15 * Math.Min(1, k + .45), .01, .95);
    }
    private static int Opens(string mine, string theirs) => (mine, theirs) switch   // how far off balance the one who does the first is thrown by the other's doing the second
    {
        (Blow.Cut, Blow.Guard) or (Blow.Thrust, Blow.Guard) or (Blow.Close, Blow.Back) => 1, (Blow.Guard, Blow.Feint) => 2, (Blow.Guard, Blow.Close) or (Blow.Feint, Blow.Close) => 1, (Blow.Cut, Blow.Back) => 1, _ => 0
    };

    /// <summary>What a choice would do against what the player has been told, in chances out of a hundred.</summary>
    public static DuelOdds Odds(DuelFight d, string move)
    {
        double a = 0, b = 0; foreach (var (t, p) in new[] { (d.Tell, d.Sure), (d.Doubt, 1 - d.Sure) }) if (t.Length > 0 && p > 0) { a += p * Touch(d.Me, d.Foe, move, t); b += p * Touch(d.Foe, d.Me, t, move); }
        return new((int)Math.Round(a * 100), (int)Math.Round(b * 100), Opens(d.Tell, move) > 0, Opens(move, d.Tell) > 0);
    }

    /// <summary>What somebody in this state is likely to do: with breath they come on, without it they wait; hurt they give ground; and each nature has its own way.</summary>
    private static List<(string M, double P)> Leaning(DuelFight d, int side)
    {
        var a = d.Sides[side]; var b = d.Sides[1 - side]; double tired = Math.Clamp((45 - a.Breath) / 45, 0, 1), hurt = Math.Clamp((60 - a.Blood) / 60, 0, 1);
        bool hot = a.Nature is "hot", cold = a.Nature is "cold"; var L = new List<(string, double)>
        {
            (Blow.Cut, (hot ? 1.5 : 1.0) * (1 - tired) + b.Open * .8), (Blow.Thrust, (cold ? 1.3 : .9) * (1 - tired) + b.Open * .9), (Blow.Close, (hot ? .8 : .45) * (1 - tired) * (1 - hurt * .5)),
            (Blow.Feint, (cold ? .85 : .5) * (1 - tired * .7) + (b.Did.Count > 0 && b.Did[^1] == Blow.Guard ? .6 : 0)), (Blow.Guard, .7 + tired * 2.4 + a.Open * .8 + hurt * .3), (Blow.Back, a.Ground > 0 ? .18 + a.Open * .5 + hurt * .3 : 0)
        };
        return L.Select(x => (x.Item1, a.Did.Count > 0 && a.Did[^1] == x.Item1 && x.Item1 != Blow.Guard ? x.Item2 * .55 : x.Item2)).Where(x => x.Item2 > 0 && Cannot(d, side, x.Item1) == null).ToList();
    }
    private static string Pick(DuelFight d, List<(string M, double P)> L) { double r = Next(d) * L.Sum(x => x.P); foreach (var (m, p) in L) if ((r -= p) <= 0) return m; return L[^1].M; }

    /// <summary>The other makes up their mind, and their body says so. A better hand, or an opponent out of breath, is read surely more often; and where there is doubt, the truth is one of the
    /// two that are shown, as often as is said.</summary>
    private static void Read(DuelFight d)
    {
        // they weigh what the player is likely to do, and the better they are the more of it they see
        var mine = Leaning(d, 0); double all = mine.Sum(x => x.P), wit = 1.6 + d.Foe.Skill * .16;
        var L = Leaning(d, 1).Select(x => (x.M, P: x.P * Math.Exp(wit * mine.Sum(y => y.P / all * (Touch(d.Foe, d.Me, x.M, y.M) - Touch(d.Me, d.Foe, y.M, x.M)))))).ToList(); d.Tell = Pick(d, L); d.Doubt = ""; d.Sure = 1; d.Will = d.Tell; double sure = Math.Clamp(.16 + (d.Me.Skill - d.Foe.Skill) * .035 + Math.Max(0, 50 - d.Foe.Breath) * .008 - d.Me.Face * .1 + (d.Kind == DuelKind.Training ? FriendShows : 0), .06, .8);
        if (Next(d) < sure) return; var rest = L.Where(x => x.M != d.Tell).ToList(); if (rest.Count == 0) return; d.Doubt = Pick(d, rest); d.Sure = .5 + .05 * (int)(Next(d) * 4); if (Next(d) > d.Sure) d.Will = d.Doubt;
    }

    /// <summary>What the player's side would do if it were left to itself, for a duel nobody watches.</summary>
    public static string Own(DuelFight d) => Pick(d, Leaning(d, 0));

    /// <summary>One beat: the player does this, and the other does what they were about to.</summary>
    public static DuelBeat Play(DuelFight d, string move)
    {
        var a = d.Me; var b = d.Foe; string his = Cannot(d, 1, d.Will) == null ? d.Will : Blow.Guard; if (Cannot(d, 0, move) != null) move = Blow.Guard;
        double pa = Touch(a, b, move, his), pb = Touch(b, a, his, move); bool ta = Next(d) < pa, tb = Next(d) < pb;
        int most = d.Terms == "line" ? LineSteps * 2 : 3, drive = d.Terms == "line" ? DrivenBy : 24; int over = -1;
        // of two blows that both land, the one that was there first takes most out of the other
        int hb = ta ? Harm(d, move, b.Open) : 0, ha = tb ? Harm(d, his, a.Open) : 0; if (ha > 0 && hb > 0) { if (pa >= pb) ha = ha * 3 / 5; else hb = hb * 3 / 5; }
        string wa = Strike(d, a, ha, his), wb = Strike(d, b, hb, move); int oa = Opens(move, his), ob = Opens(his, move);
        void After(Duellist x, Duellist y, string did, string met, int open, bool struck)
        {
            x.Breath = Math.Clamp(x.Breath - Costs[did] + 4 - x.Body * 1.5 + (did == Blow.Guard && !Strikes(met) ? 15 : 0) - (did == Blow.Guard && met == Blow.Close ? 9 : 0) - (struck ? 4 : 0) + (did == Blow.Back && !Strikes(met) ? 9 : 0), 0, 100 - x.Body * 12);
            x.Open = Math.Clamp(open > 0 ? open + (struck ? 1 : 0) : x.Open - 1 + (struck ? 1 : 0), 0, 2); if (did == Blow.Back) { x.Ground--; if (y.Ground < most) y.Ground++; }
            x.Did.Add(did); if (did == Blow.Guard && Strikes(met) && !struck) x.Turned++;
        }
        After(a, b, move, his, oa, ha > 0); After(b, a, his, move, ob, hb > 0); if (hb > 0) a.Hits++; if (ha > 0) b.Hits++;
        // somebody who is hit hard is driven back a step
        void Drive(Duellist x, Duellist y, int side) { if (x.Ground > 0) { x.Ground--; if (y.Ground < most) y.Ground++; } else if (d.Terms == "line") over = side; }
        bool line = d.Terms == "line", shoveB = line && move == Blow.Close && (hb > 0 || his == Blow.Guard), shoveA = line && his == Blow.Close && (ha > 0 || move == Blow.Guard);
        if ((hb >= drive || shoveB) && !(shoveA && ha > hb)) Drive(b, a, 1); if ((ha >= drive || shoveA) && !(shoveB && hb >= ha)) Drive(a, b, 0);
        var beat = new DuelBeat(d.Beats.Count + 1, move, his, ha, hb, wa, wb, oa, ob, ""); d.Beats.Add(beat); if (over >= 0) { d.Winner = 1 - over; d.End = "out"; } else Judge(d); if (d.Winner < 0) Read(d); return beat;
    }
    private static int Harm(DuelFight d, string by, int open) => (int)((by == Blow.Cut ? 17 : by == Blow.Thrust ? 21 : by == Blow.Feint ? 9 : 11) + Next(d) * 15 + open * 5);
    private static string Strike(DuelFight d, Duellist x, int harm, string by)
    {
        if (harm <= 0) return ""; bool blunt = d.Terms == "touch"; x.Blood -= blunt ? 0 : harm; double r = Next(d); string at = by == Blow.Thrust ? r < .48 ? "body" : r < .78 ? "arm" : "leg" : by == Blow.Close ? r < .6 ? "body" : r < .85 ? "face" : "arm" : r < .36 ? "arm" : r < .64 ? "leg" : r < .84 ? "body" : "face";
        if (harm >= 14 && !blunt) { if (at == "arm") x.Arm = Math.Min(2, x.Arm + 1); else if (at == "leg") x.Leg = Math.Min(2, x.Leg + 1); else if (at == "body") x.Body = Math.Min(2, x.Body + 1); else x.Face = Math.Min(2, x.Face + 1); }
        return at;
    }
    private static void Judge(DuelFight d)
    {
        var a = d.Me; var b = d.Foe; var last = d.Beats[^1];
        if (d.Terms == "touch") { if (a.Hits >= Touches || b.Hits >= Touches || d.Beats.Count >= MaxBeats) { d.Winner = a.Hits > b.Hits || a.Hits == b.Hits && last.HurtB >= last.HurtA ? 0 : 1; d.End = "touches"; } return; }
        if (a.Down || b.Down) { d.Winner = b.Down && (!a.Down || b.Blood < a.Blood) ? 0 : 1; if (d.Sides[d.Winner].Down) d.Sides[d.Winner].Blood = 4; Ended(d, "down"); return; }
        if (d.Terms is "blood" or "line" && (a.Blood <= DeepAt || b.Blood <= DeepAt)) { d.Winner = b.Blood <= a.Blood ? 0 : 1; d.End = "blood"; return; }
        if (d.Beats.Count >= MaxBeats) { d.Winner = b.Blood <= a.Blood ? 0 : 1; d.End = "parted"; return; }
        if (d.Terms != "death" && last.HurtB > 0 && b.Blood < 40 && b.Blood < a.Blood && d.Asks < 0 && b.Nature != "hot" && Next(d) < .6) { d.Asks = 1; d.Winner = 0; Ended(d, "yield"); }
    }
    /// <summary>The loser lies at the winner's feet. The player says what becomes of theirs; of the player, the other's nature says it.</summary>
    private static void Ended(DuelFight d, string how)
    {
        d.End = how; if (d.Winner == 0) { d.Mercy = true; return; }
        // somebody run through deeply enough dies of it, whatever anybody wants
        var me = d.Me; d.End = me.Blood < -20 || (d.Terms == "death" || d.Foe.Nature == "hot") && Next(d) < (d.Terms == "death" ? .75 : .3) ? "killed" : "spared";
    }
    /// <summary>The player asks for quarter: it is over, and lost. To the death it may be refused.</summary>
    public static void Yield(DuelFight d) { if (d.Winner >= 0) return; d.Asks = 0; d.Winner = 1; d.End = d.Terms == "death" && Next(d) < .5 ? "killed" : "spared"; }
    /// <summary>What the player does with the one who has lost: "kill", or let them live.</summary>
    public static void Decide(DuelFight d, bool kill) { if (!d.Mercy) return; d.Mercy = false; d.End = kill ? "killed" : "spared"; }

    /// <summary>The rest of it, fought without anybody's hand on it.</summary>
    public static void Finish(DuelFight d, bool kills = false) { while (d.Winner < 0) Play(d, Own(d)); if (d.Mercy) Decide(d, kills); }

    /// <summary>The best choice by the numbers the player is shown: what a careful player would do, for the tests and for whoever asks advice.</summary>
    public static string Best(DuelFight d) => Blow.All.Where(m => Cannot(d, 0, m) == null).OrderByDescending(m => { var o = Odds(d, m); return o.Touch * (1 + (100 - d.Foe.Blood) / 150) - o.Touched * 1.05 + (o.Opens ? 16 : 0) - (o.Opened ? 14 : 0) - Costs[m] * (d.Me.Breath < 40 ? 1.4 : .5) + (m == Blow.Guard && d.Me.Breath < 45 ? 12 : 0) - (m == Blow.Back && d.Me.Ground < 2 ? 10 : 0); }).First();
}
