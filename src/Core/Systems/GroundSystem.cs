using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The rules of a battle on the ground (docs/GROUND.md). Pure: a battle and two plans go in, the battle a round older comes out.</summary>
public static class GroundSystem
{
    public const int Posts = 5, Landing = 0, NearLeft = 1, NearRight = 2, FarLeft = 3, FarRight = 4;
    /// <summary>The roads: the landing field to both near posts, the near posts to each other and each to the far one behind it, and the far ones, either side of the citadel, to each other.</summary>
    public static readonly int[][] Roads = { new[] { 1, 2 }, new[] { 0, 2, 3 }, new[] { 0, 1, 4 }, new[] { 1, 4 }, new[] { 2, 3 } };
    /// <summary>A world's own roads: each kind but the city lacks one of the six (tools/art/sets/fields.py draws the same). On a forge world the bridge
    /// road to the far right post is down; on a farm the two far posts are not joined; on ice the two near ones are not.</summary>
    public static int[][] RoadsOf(string kind) => kind switch { "forge" => Forge, "farm" => Farm, "ice" => Ice, _ => Roads };
    private static readonly int[][] Forge = Without(2, 4), Farm = Without(3, 4), Ice = Without(1, 2);
    private static int[][] Without(int a, int b) => Roads.Select((r, i) => r.Where(q => !(i == a && q == b || i == b && q == a)).ToArray()).ToArray();
    public static bool Beside(GroundBattle b, int a, int q) => a >= 0 && a < Posts && RoadsOf(b.Kind)[a].Contains(q);

    public const string Line = "line", Assault = "assault", Guns = "guns", Go = "go", Strike = "strike", Hold = "hold";
    /// <summary>Companies of one side that a post has room for, and rounds until dark.</summary>
    public const int Room = 3, Rounds = 7;
    /// <summary>What a hundred men of each kind do to an enemy, coming on and standing.</summary>
    public static double Coming(string kind) => kind switch { Assault => 1.45, Guns => 0.35, _ => 1.0 };
    public static double Standing(string kind) => kind switch { Assault => 1.0, Guns => 0.45, _ => 1.7 };
    public const double Dug = 1.2, TwoRoads = 1.2, CaptainAdds = 1.15, SkillPerPoint = 0.045, Cost = 0.34, StrikeMen = 24, SkyMen = 16, DiceLow = 0.7, DiceHigh = 1.3;
    /// <summary>Will lost for a hundred men, for a company gone, for a captain, and each round for each post the other holds beyond two.</summary>
    public const double WillForMen = 9, WillForCompany = 5, WillForCaptain = 8, WillForPost = 6;
    /// <summary>The chance that a captain is taken who stood alone at a post the other side walks into.</summary>
    public const double Caught = 0.5;

    /// <summary>What the world does: to the one who stands in a post, and to guns; and the will it wears from both sides each round.</summary>
    public static (double Stands, double Guns, int Wears) Of(string world) => world switch
    { "forge" => (1.12, 0.8, 0), "farm" => (0.9, 1.25, 0), "ice" => (1.0, 1.0, 4), _ => (1.05, 1.0, 0) };

    public static int OrdersA(GroundSide s) => s.Fallen ? 2 : s.Tactics >= 6 ? 4 : 3;
    public static IEnumerable<GroundCompany> At(GroundBattle b, int post, int side) => b.Companies.Where(c => c.Alive && c.At == post && c.Side == side);
    public static int Held(GroundBattle b, int side) => b.Holder.Count(h => h == side);

    /// <summary>Why a company may not be given an order, or null.</summary>
    public static string? Refusal(GroundBattle b, int side, GroundOrder o)
    {
        var c = b.Companies.FirstOrDefault(x => x.Id == o.Company);
        if (b.Over) return "the battle is over";
        if (c == null || c.Side != side) return "that company is not yours";
        if (!c.Alive) return "nobody of that company is left";
        if (o.Act == Hold) return null;
        if (o.Act is not (Go or Strike)) return "there is no such order";
        if (!Beside(b, c.At, o.Post)) return "no road goes there from where they stand";
        return o.Act == Strike && c.Kind != Guns ? "only guns can strike a post from the one beside it" : null;
    }
    public static string? PlanRefusal(GroundBattle b, int side, GroundPlan p)
    {
        var s = b.Sides[side];
        if (p.Orders.Count > OrdersA(s)) return $"{OrdersA(s)} orders can reach the companies in a round";
        if (p.Orders.Select(o => o.Company).Distinct().Count() < p.Orders.Count) return "a company can be given one order";
        foreach (var o in p.Orders) if (Refusal(b, side, o) is { } no) return no;
        foreach (int q in p.Orders.Where(o => o.Act == Go).Select(o => o.Post).Distinct()) if (After(b, side, p, q) > Room) return $"no more than {Room} companies can be at a post you send one to, counting those already there";
        if (p.Captain >= 0 && (s.Fallen || p.Captain >= Posts || b.Holder[p.Captain] != side)) return "the captain cannot go there";
        if (p.Sky >= 0 && (!s.SkyStrike || p.Sky >= Posts)) return "there is no strike from the sky to be had";
        return null;
    }
    /// <summary>How many of a side's companies would stand at a post if all its orders were carried out.</summary>
    public static int After(GroundBattle b, int side, GroundPlan p, int post) => b.Companies.Count(c => c.Alive && c.Side == side && (p.Orders.FirstOrDefault(o => o.Company == c.Id) is { Act: Go } o ? o.Post : c.At) == post);

    /// <summary>One round: the strike from the sky, the guns, those who meet on a road, the fights at the posts, who falls back, who holds what, and
    /// the will of both. Orders that may not be given are passed over.</summary>
    public static GroundRound Play(GroundBattle b, GroundPlan attacker, GroundPlan defender)
    {
        var rng = new SplitMix64Rng(b.Seed ^ ((ulong)b.Round * 0xD1B54A32D192ED03UL)); double Die() => DiceLow + (DiceHigh - DiceLow) * rng.NextDouble();
        var plans = new[] { PlanRefusal(b, 0, attacker) == null ? attacker : GroundPlan.Nothing, PlanRefusal(b, 1, defender) == null ? defender : GroundPlan.Nothing };
        var r = new GroundRound { N = b.Round, Plans = plans }; var (_, gunsAre, wears) = Of(b.Kind);
        var by = b.Companies.ToDictionary(c => c.Id); var from = b.Companies.ToDictionary(c => c.Id, c => c.At); var held = b.Holder.ToArray(); var moved = new HashSet<string>();
        double will0 = 0, will1 = 0; void Will(int side, double x) { if (side == 0) will0 += x; else will1 += x; }
        double Skill(int side) => GroundSystem.Skill(b, side);
        // men lost by a side's companies at a place, shared by their numbers; a company with under ten left is finished
        int Hurt(List<GroundCompany> who, double men, GroundAct act)
        {
            int all = who.Sum(c => c.Men), took = 0; if (all == 0) return 0; double k = Math.Min(1, men / all);
            foreach (var c in who)
            {
                int d = (int)Math.Round(c.Men * k); if (c.Men - d < 10) d = c.Men; c.Men -= d; took += d; act.Left[c.Id] = c.Men;
                Will(c.Side, d / 100.0 * WillForMen); r.MenLost[c.Side] += d;
                if (c.Men == 0) { Will(c.Side, WillForCompany); }
            }
            if (who[0].Side == 0) act.CostA += took; else act.CostD += took;
            var gone = who.Where(c => c.Men == 0).Select(c => c.Id).ToList(); if (gone.Count > 0) r.Acts.Add(new GroundAct { What = "lost", Side = who[0].Side, Post = who[0].At, Companies = gone });
            return took;
        }
        void Do(GroundAct act, Action<GroundAct> what) { r.Acts.Add(act); what(act); }

        for (int s = 0; s < 2; s++)
        {
            if (plans[s].Captain >= 0) b.Sides[s].CaptainAt = plans[s].Captain;
            foreach (var o in plans[s].Orders) { var c = by[o.Company]; c.Laid = o.Act == Strike ? o.Post : -1; }
        }
        // who goes where: both sides leave together
        var going = plans.SelectMany(p => p.Orders).Where(o => o.Act == Go).ToDictionary(o => o.Company, o => o.Post);

        // 1. from the sky, on whoever stands at the post as the round begins
        for (int s = 0; s < 2; s++) if (plans[s].Sky >= 0)
        {
            b.Sides[s].SkyStrike = false; int q = plans[s].Sky; var hit = At(b, q, 1 - s).ToList();
            Do(new GroundAct { What = "sky", Side = s, Post = q }, a => { if (hit.Count > 0) Hurt(hit, SkyMen * hit.Count * Die(), a); foreach (var c in hit) c.DugIn = false; });
        }
        // 2. two bodies who set out along one road from its two ends meet on it, and one of them goes home
        foreach (var (p, q) in new[] { (0, 1), (0, 2), (1, 2), (1, 3), (2, 4), (3, 4) }) foreach (var (x, y) in new[] { (p, q), (q, p) })
        {
            var a = b.Companies.Where(c => c.Alive && c.Side == 0 && c.At == x && going.GetValueOrDefault(c.Id, -1) == y).ToList(); var d = b.Companies.Where(c => c.Alive && c.Side == 1 && c.At == y && going.GetValueOrDefault(c.Id, -1) == x).ToList();
            if (a.Count == 0 || d.Count == 0) continue;
            double pa = a.Sum(c => c.Men * Coming(c.Kind)) * Skill(0) * Die(), pd = d.Sum(c => c.Men * Coming(c.Kind)) * Skill(1) * Die(); bool on = pa > pd;
            Do(new GroundAct { What = "meet", Side = on ? 0 : 1, From = x, Post = y, Companies = a.Concat(d).Select(c => c.Id).ToList() }, act => { Hurt(a, pd * Cost, act); Hurt(d, pa * Cost, act); });
            foreach (var c in on ? d : a) going.Remove(c.Id);
        }
        // 3. they walk; a company that goes digs no hole
        foreach (var g in going.Where(g => by[g.Key].Alive).GroupBy(g => (by[g.Key].Side, From: by[g.Key].At, To: g.Value)).OrderBy(g => g.Key.Side).ThenBy(g => g.Key.From).ToList())
            r.Acts.Add(new GroundAct { What = "walk", Side = g.Key.Side, From = g.Key.From, Post = g.Key.To, Companies = g.Select(x => x.Key).ToList() });
        foreach (var (id, to) in going) { var c = by[id]; if (!c.Alive) continue; c.At = to; moved.Add(id); c.DugIn = false; c.Laid = -1; }
        // 4. the guns, on whoever is there now; guns with an enemy come to their own post look to themselves
        foreach (var c in b.Companies.Where(c => c.Alive && c.Kind == Guns && c.Laid >= 0 && !moved.Contains(c.Id)).ToList())
        {
            var hit = At(b, c.Laid, 1 - c.Side).ToList(); bool pressed = At(b, c.At, 1 - c.Side).Any();
            if (pressed || hit.Count == 0) { r.Acts.Add(new GroundAct { What = "idle", Side = c.Side, From = c.At, Post = c.Laid, Companies = { c.Id }, Yes = pressed }); if (!pressed) c.Laid = -1; continue; }
            Do(new GroundAct { What = "strike", Side = c.Side, From = c.At, Post = c.Laid, Companies = { c.Id } }, a => Hurt(hit, StrikeMen * Math.Sqrt(hit.Count) * c.Men / 100.0 * gunsAre * Skill(c.Side) * Die(), a));
        }
        // 5. the fights
        for (int q = 0; q < Posts; q++)
        {
            var a = At(b, q, 0).ToList(); var d = At(b, q, 1).ToList(); if (a.Count == 0 || d.Count == 0) continue;
            double pa = Power(b, q, a, c => moved.Contains(c.Id) ? from[c.Id] : -1, b.Sides[0].CaptainAt) * Die(), pd = Power(b, q, d, c => moved.Contains(c.Id) ? from[c.Id] : -1, b.Sides[1].CaptainAt) * Die(); int came = a.All(c => moved.Contains(c.Id)) ? 0 : 1; bool aWins = pa > pd;
            Do(new GroundAct { What = "fight", Side = came, Post = q, Yes = aWins == (came == 0), Companies = a.Concat(d).Select(c => c.Id).ToList() }, act =>
            {
                Hurt(a, pd * Cost, act); Hurt(d, pa * Cost, act);
                // nobody is thrown back by the dead: if one side has nobody left standing, the other has the post
                if (a.Any(c => c.Alive) != d.Any(c => c.Alive)) { aWins = a.Any(c => c.Alive); act.Yes = aWins == (came == 0); }
            });
            // the side that had the worse of it leaves: back the way it came, or to a post of its own beside this one with room; if there is none, it lays down its arms
            var out_ = aWins ? d : a; var stay = aWins ? a : d;
            foreach (var c in stay.Where(c => c.Alive)) c.Won++;
            foreach (var c in out_.Where(c => c.Alive).ToList())
            {
                int s = c.Side, home = moved.Contains(c.Id) ? from[c.Id] : -1;
                bool Can(int t) => t >= 0 && !At(b, t, 1 - s).Any() && (t == Landing || At(b, t, s).Count() < Room + 1) && (held[t] == s || t == home);
                int to = Can(home) ? home : RoadsOf(b.Kind)[q].Where(Can).OrderBy(t => At(b, t, s).Count()).ThenBy(t => t).Cast<int?>().FirstOrDefault() ?? -1;
                if (to >= 0) { r.Acts.Add(new GroundAct { What = "back", Side = s, From = q, Post = to, Companies = { c.Id } }); c.At = to; c.DugIn = false; c.Laid = -1; moved.Add(c.Id); }
                else { r.MenLost[s] += c.Men; Will(s, c.Men / 100.0 * WillForMen + WillForCompany); c.Men = 0; if (r.Acts[^1] is { What: "lost", Yes: true } l && l.Side == s && l.Post == q) l.Companies.Add(c.Id); else r.Acts.Add(new GroundAct { What = "lost", Side = s, Post = q, Companies = { c.Id }, Yes = true }); }
            }
            // the captain who stood there: struck down now and then, the oftener if the post was lost
            for (int s = 0; s < 2; s++)
            {
                var side = b.Sides[s]; if (side.Fallen || side.CaptainAt != q) continue; bool lost = aWins != (s == 0);
                if (rng.NextDouble() < (lost ? 0.3 : 0.06)) { side.Fallen = true; Will(s, WillForCaptain); bool dead = rng.NextDouble() < 0.35; side.Fate = dead ? "killed" : "hit"; r.Acts.Add(new GroundAct { What = "captain", Side = s, Post = q, Yes = dead }); }
            }
        }
        // 6. who holds what
        for (int q = 0; q < Posts; q++)
        {
            int now = At(b, q, 0).Any() ? 0 : At(b, q, 1).Any() ? 1 : b.Holder[q];
            if (now != b.Holder[q]) { b.Holder[q] = now; r.Acts.Add(new GroundAct { What = "take", Side = now, Post = q }); }
        }
        foreach (var c in b.Companies.Where(c => c.Alive)) c.DugIn = !moved.Contains(c.Id);
        for (int s = 0; s < 2; s++) if (!b.Sides[s].Fallen && b.Holder[b.Sides[s].CaptainAt] != s)   // the captain goes with the companies; one who stood alone may be caught
        {
            int was = b.Sides[s].CaptainAt; bool alone = !r.Acts.Any(a => a.What == "fight" && a.Post == was);
            // by a road there is, to ground of their own; with no such road they are taken
            int to = RoadsOf(b.Kind)[was].Where(q => b.Holder[q] == s).OrderByDescending(q => At(b, q, s).Count()).ThenBy(q => q).Cast<int?>().FirstOrDefault() ?? -1;
            if (to < 0 || alone && rng.NextDouble() < Caught) { b.Sides[s].Fallen = true; b.Sides[s].Fate = "taken"; Will(s, WillForCaptain); r.Acts.Add(new GroundAct { What = "taken", Side = s, Post = was }); continue; }
            b.Sides[s].CaptainAt = to;
            if (alone) r.Acts.Add(new GroundAct { What = "away", Side = s, From = was, Post = b.Sides[s].CaptainAt });
        }
        // 7. will. If both give way in the same round, the one that would have gone the less far below nothing holds out by a hair (the defender, if they are even)
        var raw = new int[2]; for (int s = 0; s < 2; s++) raw[s] = b.Sides[s].Will - (int)Math.Round(s == 0 ? will0 : will1) - (int)(WillForPost * Math.Max(0, Held(b, 1 - s) - 2)) - wears;
        int hair = raw[0] <= 0 && raw[1] <= 0 ? raw[0] > raw[1] ? 0 : 1 : -1;
        for (int s = 0; s < 2; s++)
        {
            int ground = (int)(WillForPost * Math.Max(0, Held(b, 1 - s) - 2)); r.WillForGround[s] = ground;
            b.Sides[s].Will = Math.Max(s == hair ? 1 : 0, raw[s]);
            r.Will[s] = b.Sides[s].Will;
        }
        r.Holder = b.Holder.ToArray(); b.Rounds.Add(r);
        End(b); return r;
    }

    private static double Skill(GroundBattle b, int side) { int T(int s) => b.Sides[s].Fallen ? 0 : b.Sides[s].Tactics; return 1 + SkillPerPoint * Math.Max(0, T(side) - T(1 - side)); }
    /// <summary>What a side's companies are worth in the fight for a post, before the dice: from says which post each came from this round, −1 for one that stood there.</summary>
    private static double Power(GroundBattle b, int post, List<GroundCompany> who, Func<GroundCompany, int> from, int captainAt)
    {
        int s = who[0].Side; double sum = who.Sum(c => c.Men * (from(c) >= 0 ? Coming(c.Kind) : Standing(c.Kind) * (c.DugIn ? Dug : 1) * Of(b.Kind).Stands));
        if (who.All(c => from(c) >= 0) && who.Select(from).Distinct().Count() > 1) sum *= TwoRoads;
        if (!b.Sides[s].Fallen && captainAt == post) sum *= CaptainAdds;
        return sum * Skill(b, s);
    }

    /// <summary>The chance, in a hundred, that a plan's fight for a post is won if the other side stands as it stands now and the guns take their
    /// usual toll; null where there would be no fight.</summary>
    public static int? OddsAt(GroundBattle b, int side, GroundPlan plan, int post)
    {
        var goes = plan.Orders.Where(o => o.Act == Go).ToDictionary(o => o.Company, o => o.Post);
        var mine = b.Companies.Where(c => c.Alive && c.Side == side && goes.GetValueOrDefault(c.Id, c.At) == post).ToList(); var c2 = Copy(b, 1); var theirs = At(c2, post, 1 - side).ToList();
        if (mine.Count == 0 || theirs.Count == 0) return null;
        void Toll(double men) { int all = theirs.Sum(c => c.Men); if (all > 0) foreach (var c in theirs) c.Men -= (int)Math.Round(c.Men * Math.Min(1, men / all)); }
        if (plan.Sky == post) { Toll(SkyMen * theirs.Count); foreach (var c in theirs) c.DugIn = false; }
        foreach (var g in b.Companies.Where(c => c.Alive && c.Side == side && c.Kind == Guns && !goes.ContainsKey(c.Id) && (plan.Orders.FirstOrDefault(o => o.Company == c.Id) is { } o ? o.Act == Strike ? o.Post : -1 : c.Laid) == post)) Toll(StrikeMen * Math.Sqrt(theirs.Count) * g.Men / 100.0 * Of(b.Kind).Guns);
        theirs = theirs.Where(c => c.Men >= 10).ToList(); if (theirs.Count == 0) return 99;
        double p = Power(b, post, mine, c => goes.ContainsKey(c.Id) ? c.At : -1, plan.Captain >= 0 ? plan.Captain : b.Sides[side].CaptainAt), q = Power(b, post, theirs, _ => -1, b.Sides[1 - side].CaptainAt);
        return Chance(p, q);
    }

    /// <summary>The most that could come at a post of one side's this round: the three strongest who stand beside it, as far as their orders go.</summary>
    public static GroundPlan WorstAt(GroundBattle b, int side, int post)
    {
        var come = b.Companies.Where(c => c.Alive && c.Side != side && c.Kind != Guns && Beside(b, c.At, post)).OrderByDescending(c => c.Men * Coming(c.Kind)).ThenBy(c => c.Id).Take(Math.Min(Room, OrdersA(b.Sides[1 - side])));
        return new GroundPlan(come.Select(c => new GroundOrder(c.Id, Go, post)).ToList());
    }
    /// <summary>The chance, in a hundred, that a post is held against that; null where nobody can come, or where none of this side's would be standing.</summary>
    public static int? HoldAt(GroundBattle b, int side, GroundPlan plan, int post)
    {
        var goes = plan.Orders.Where(o => o.Act == Go).ToDictionary(o => o.Company, o => o.Post); var mine = b.Companies.Where(c => c.Alive && c.Side == side && goes.GetValueOrDefault(c.Id, c.At) == post).ToList();
        var come = WorstAt(b, side, post).Orders.Select(o => b.Companies.First(c => c.Id == o.Company)).ToList(); if (mine.Count == 0 || come.Count == 0 || At(b, post, 1 - side).Any()) return null;
        return Chance(Power(b, post, mine, c => goes.ContainsKey(c.Id) ? c.At : -1, plan.Captain >= 0 ? plan.Captain : b.Sides[side].CaptainAt), Power(b, post, come, c => c.At, b.Sides[1 - side].CaptainAt));
    }
    private static int Chance(double p, double q)
    {
        int won = 0; const int n = 40; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (p * (DiceLow + (DiceHigh - DiceLow) * (i + .5) / n) > q * (DiceLow + (DiceHigh - DiceLow) * (j + .5) / n)) won++;
        return Math.Clamp((int)Math.Round(100.0 * won / (n * n)), 1, 99);
    }

    private static void End(GroundBattle b)
    {
        bool goneA = !b.Companies.Any(c => c.Alive && c.Side == 0), goneD = !b.Companies.Any(c => c.Alive && c.Side == 1); int wa = b.Sides[0].Will, wd = b.Sides[1].Will;
        if (goneA || goneD) { b.Winner = goneA ? 1 : 0; b.Ended = "none"; }
        else if (b.Holder[FarLeft] == 0 && b.Holder[FarRight] == 0) { b.Winner = 0; b.Ended = "citadel"; }   // both posts before the citadel are the attacker's: it opens its gates
        else if (wa <= 0 || wd <= 0) { b.Winner = wa > wd ? 0 : 1; b.Ended = "will"; }
        else if (b.Rounds.Count >= Rounds) { b.Winner = wa > wd ? 0 : 1; b.Ended = "dark"; }   // at dark the one with the more will left has the field; the defender on a tie
    }

    public static GroundBattle Copy(GroundBattle b, ulong seed) => new()
    {
        Id = b.Id, Seed = seed, Kind = b.Kind, Player = b.Player, Holder = b.Holder.ToArray(), Winner = b.Winner, Rounds = b.Rounds.ToList(), Chance = b.Chance,
        Sides = b.Sides.Select(s => new GroundSide { Tactics = s.Tactics, CaptainAt = s.CaptainAt, Fallen = s.Fallen, Will = s.Will, SkyStrike = s.SkyStrike }).ToArray(),
        Companies = b.Companies.Select(c => new GroundCompany { Id = c.Id, Kind = c.Kind, Side = c.Side, Men = c.Men, At = c.At, Laid = c.Laid, Won = c.Won, DugIn = c.DugIn }).ToList(),
    };

    // ---- the other captain ----

    /// <summary>A plan a sensible sergeant might make: guns strike what is beside them, a company or two goes for the weakest post in reach, the rest
    /// hold. What both sides do in the staff's reckoning, and what a captain expects of the other.</summary>
    public static GroundPlan Plain(GroundBattle b, int side, IRng rng, double bold = 0.5)
    {
        var s = b.Sides[side]; var orders = new List<GroundOrder>(); int most = OrdersA(s);
        foreach (var c in b.Companies.Where(c => c.Alive && c.Side == side).OrderBy(_ => rng.NextDouble()).ToList())
        {
            if (orders.Count >= most) break;
            if (c.Kind == Guns)
            {
                var mark = RoadsOf(b.Kind)[c.At].Where(q => At(b, q, 1 - side).Any()).OrderByDescending(q => At(b, q, 1 - side).Count() + rng.NextDouble()).Cast<int?>().FirstOrDefault();
                if (mark is { } m) { if (c.Laid != m) orders.Add(new(c.Id, Strike, m)); continue; }
            }
            if (rng.NextDouble() > bold + (c.Kind == Assault ? 0.2 : 0)) continue;
            double Worth(int q) { int foe = At(b, q, 1 - side).Sum(x => x.Men); return (b.Holder[q] == side ? (foe == 0 && !At(b, q, side).Any() ? 0.3 : -0.6) : 1.0) - foe / 200.0 + orders.Count(o => o.Act == Go && o.Post == q) * 0.5 + rng.NextDouble() * 0.8 - (c.Kind == Guns && foe > 0 ? 2 : 0); }
            int to = RoadsOf(b.Kind)[c.At].OrderByDescending(Worth).First();
            if (Worth(to) < 0.2) continue;
            orders.Add(new(c.Id, Go, to)); if (PlanRefusal(b, side, new GroundPlan(orders)) != null) orders.RemoveAt(orders.Count - 1);
        }
        int sky = -1;
        if (s.SkyStrike) { int q = Enumerable.Range(0, Posts).OrderByDescending(q => At(b, q, 1 - side).Count()).First(); if (At(b, q, 1 - side).Count() >= 2 && rng.NextDouble() < 0.5) sky = q; }
        int cap = s.Fallen ? -1 : Enumerable.Range(0, Posts).Where(q => b.Holder[q] == side).OrderByDescending(q => After(b, side, new GroundPlan(orders), q) + rng.NextDouble()).Cast<int?>().FirstOrDefault() ?? -1;
        var plan = new GroundPlan(orders, cap, sky); return PlanRefusal(b, side, plan) == null ? plan : new GroundPlan(orders);
    }

    /// <summary>How well a side stands: its will and its men against the other's, and the ground.</summary>
    private static double Standing(GroundBattle b, int side)
    {
        if (b.Over) return b.Winner == side ? 200 : -200;
        double men = b.Companies.Where(c => c.Alive).Sum(c => (c.Side == side ? 1 : -1) * c.Men) / 100.0;
        double gates = (b.Holder[FarLeft] == 0 ? 3 : 0) + (b.Holder[FarRight] == 0 ? 3 : 0);   // on the way to the citadel
        return b.Sides[side].Will - b.Sides[1 - side].Will + 7 * men + 7 * (Held(b, side) - Held(b, 1 - side)) + (side == 0 ? gates : -gates);
    }

    /// <summary>The plan the other captain gives this round: of some that come to mind, the one that stands best against what they expect. The more
    /// skilled think of more. By the battle's own draw, so it is the same however often it is asked.</summary>
    public static GroundPlan TheirPlan(GroundBattle b, int side)
    {
        var rng = new SplitMix64Rng(b.Seed ^ (ulong)(b.Round * 7919 + side * 104729 + 17)); int skill = b.Sides[side].Fallen ? 0 : b.Sides[side].Tactics;
        int ideas = 5 + 2 * skill, foes = 7; GroundPlan best = GroundPlan.Nothing; double top = double.MinValue;
        var expected = Enumerable.Range(0, foes).Select(_ => Plain(b, 1 - side, rng)).ToList();
        for (int k = 0; k < ideas; k++)
        {
            var plan = k == 0 ? GroundPlan.Nothing : Plain(b, side, rng, 0.25 + 0.7 * rng.NextDouble()); double x = 0;
            var lost = plan.Orders.Where(o => o.Act == Go).Select(o => o.Post).Distinct().Where(q => OddsAt(b, side, plan, q) < Hopeless).ToHashSet();   // nobody is sent where they cannot win
            if (lost.Count > 0) { plan = plan with { Orders = plan.Orders.Where(o => o.Act != Go || !lost.Contains(o.Post)).ToList() }; if (PlanRefusal(b, side, plan) != null) continue; }
            for (int f = 0; f < foes; f++) { var c = Copy(b, b.Seed + (ulong)(f * 31 + 1)); Play(c, side == 0 ? plan : expected[f], side == 0 ? expected[f] : plan); x += Standing(c, side); }
            if (x > top) { top = x; best = plan; }
        }
        return best;
    }

    /// <summary>What is seen of a post the other side holds companies at: whether they look set to leave it, and how likely that is, in ten.</summary>
    public sealed record GroundSign(int Post, bool Stirring, int InTen);
    private const int Hopeless = 12;
    public const double SignTrue = 0.85;
    public static List<GroundSign> SignsOf(GroundBattle b, int viewer)
    {
        int foe = 1 - viewer; var signs = new List<GroundSign>(); if (b.Over) return signs; var plan = TheirPlan(b, foe);
        for (int q = 0; q < Posts; q++)
        {
            var here = At(b, q, foe).ToList(); if (here.Count == 0) continue;
            bool truth = plan.Orders.Any(o => o.Act == Go && here.Any(c => c.Id == o.Company)); var u = new SplitMix64Rng(b.Seed ^ (ulong)(b.Round * 6151 + q * 389 + 5)).NextDouble();
            bool says = u < SignTrue ? truth : !truth; double before = foe == 0 ? 0.52 : 0.40, yes = before * (says ? SignTrue : 1 - SignTrue), no = (1 - before) * (says ? 1 - SignTrue : SignTrue);
            signs.Add(new(q, says, (int)Math.Round(10 * yes / (yes + no))));   // what the sign is worth, given how often a side of that kind leaves a post at all (measured; GroundTests holds it to that)
        }
        return signs;
    }

    /// <summary>The attacker's chance from where the battle stands, in a hundred: fought out by two plain captains, a hundred times.</summary>
    public static int ChanceOf(GroundBattle b, int trials = 100)
    {
        if (b.Over) return b.Winner == 0 ? 100 : 0; int won = 0;
        for (int k = 0; k < trials; k++) { var c = Copy(b, b.Seed ^ (ulong)(k * 15485863 + 29)); var rng = new SplitMix64Rng(c.Seed + 3); while (!c.Over) Play(c, Plain(c, 0, rng), Plain(c, 1, rng)); if (c.Winner == 0) won++; }
        return Math.Clamp((int)Math.Round(100.0 * won / trials), 1, 99);
    }

    /// <summary>A battle drawn up: the attacker's companies on the landing field, the defender's two and two beside the citadel, with one at each post ahead of them.</summary>
    public static GroundBattle Draw(string id, ulong seed, string kind, IReadOnlyList<string> attackers, IReadOnlyList<string> defenders, GroundSide attacker, GroundSide defender)
    {
        var b = new GroundBattle { Id = id, Seed = seed, Kind = kind, Sides = new[] { attacker, defender } };
        for (int i = 0; i < attackers.Count; i++) b.Companies.Add(new GroundCompany { Id = "a" + i, Kind = attackers[i], Side = 0, At = Landing });
        for (int i = 0; i < defenders.Count; i++) b.Companies.Add(new GroundCompany { Id = "d" + i, Kind = defenders[i], Side = 1, At = i switch { 0 => NearLeft, 1 => NearRight, _ => i % 2 == 0 ? FarLeft : FarRight }, DugIn = true });
        b.Holder = new[] { 0, 1, 1, 1, 1 }; attacker.CaptainAt = Landing; defender.CaptainAt = FarLeft;
        return b;
    }
}
