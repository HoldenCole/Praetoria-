using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A battle between fleets, fought in time (docs/MILITARY.md, "The fleet in hand"). A ship has way on her and turns as her class allows. She is worst hurt from astern, and least from ahead;
/// a big ship's guns are along her sides and a small one's point ahead. So a fleet that has turned its side to one coming at it strikes harder than it is struck, and a
/// quick ship that has got behind a slow one can kill far above her weight. A battle ends when a side has lost more than it will bear.</summary>
public static class SkySystem
{
    public const double Step = 0.1, Wide = 230, Deep = 140, Long = 540, Alongside = 5;
    /// <summary>What a side's ships strike with in a second, for each point of weight; the share of its will that goes with a ship, and what goes with the flagship.</summary>
    public const double Strike = .0052, WillShip = 175, WillFlag = 14, FlagNear = 75;

    public sealed record Make(double Length, double Range, double Pace, double Turn, double Fire, double Takes, bool Broad, double Crew, int Screen);
    /// <summary>What each class is: its length, how far it shoots, how fast it goes and turns, its fire and what it takes of a hit for its weight, whether its guns are along its sides, its crew, and how well it shoots down what is small.</summary>
    public static Make Of(string cls) => cls switch
    {
        "corvette" => new(10, 40, 15, 1.25, 1.02, .82, false, 1, 3), "frigate" => new(13, 50, 11.5, .85, 1.0, .92, false, 2.2, 2), "cruiser" => new(17, 66, 8.5, .5, 1.04, 1, true, 3.6, 1),
        "carrier" => new(20, 48, 6.4, .34, .5, 1.05, true, 3.2, 1), "battleship" => new(24, 84, 5.4, .27, 1.0, .95, true, 6, 1), _ => new(13, 50, 10.5, .8, 1.0, .95, false, 2.2, 1),
    };
    public static double Turned(double a) { while (a > Math.PI) a -= 2 * Math.PI; while (a < -Math.PI) a += 2 * Math.PI; return a; }
    public static double Angle(SkyPoint a, SkyPoint b) => Math.Atan2(b.Y - a.Y, b.X - a.X);
    private static SkyPoint Off(SkyPoint p, double a, double d) => new(p.X + Math.Cos(a) * d, p.Y + Math.Sin(a) * d);
    public static double Range(SkyFight b, SkyShip s) => Of(s.Class).Range * (b.Ground == "giant" ? Of(s.Class).Broad ? .66 : .84 : 1);
    /// <summary>How open a ship is to somebody at a point: least from ahead, most from astern.</summary>
    public static double Bared(SkyShip t, SkyPoint from) { double a = Math.Abs(Turned(Angle(t.At, from) - t.Face)); return a > 2.3 ? 1.75 : a > .75 ? 1.05 : .72; }
    /// <summary>How much of her fire a ship can bring to bear on a point.</summary>
    public static double Bears(SkyShip s, SkyPoint at)
    {
        double a = Math.Abs(Turned(Angle(s.At, at) - s.Face)); if (s.Class == "carrier") return 1;
        return Of(s.Class).Broad ? a < .55 ? .5 : a < 2.5 ? 1.08 : .4 : a < .8 ? 1.12 : a < 1.7 ? .6 : .2;
    }
    public static bool Clear(SkyFight b, SkyPoint p, SkyPoint q)
    {
        foreach (var r in b.Rocks)
        {
            double dx = q.X - p.X, dy = q.Y - p.Y, l = dx * dx + dy * dy; if (l < 1) continue; double t = Math.Clamp(((r.X - p.X) * dx + (r.Y - p.Y) * dy) / l, 0, 1), x = p.X + dx * t - r.X, y = p.Y + dy * t - r.Y;
            if (x * x + y * y < r.R * r.R * .72) return false;
        }
        return true;
    }
    /// <summary>The commander's ship is near enough for a captain to see her signals.</summary>
    public static bool Led(SkyFight b, SkyShip s) => b.Of(b.Sides[s.Side].Flag) is { Fights: true } f && f.At.To(s.At) < FlagNear;
    /// <summary>What one ship does to another in a second, where the two are now, in weight; 0 where she cannot.</summary>
    public static double Fire(SkyFight b, SkyShip s, SkyShip t)
    {
        double d = s.At.To(t.At), r = Range(b, s); if (d > r || s.Held != null || !Clear(b, s.At, t.At)) return 0; var k = Of(s.Class); var side = b.Sides[s.Side]; var them = b.Sides[t.Side];
        double near = Math.Clamp(1.25 - .5 * d / r, .75, 1.25), small = k.Broad && s.Class != "carrier" && !Of(t.Class).Broad && d > 24 ? .5 : .85;   // great guns miss what is small and quick, unless it is close
        return Strike * s.Worth * k.Fire * (.35 + .65 * s.Hull) * near * small * Bears(s, t.At) * Bared(t, s.At) * Of(t.Class).Takes * (Led(b, s) ? 1.08 : 1) * (1 + .03 * Math.Max(0, side.Tactics - them.Tactics)) * (s.Fire > .3 ? .85 : 1) * (s.Home || side.Off >= 0 ? .6 : 1) * (them.Lured > b.Time ? 1.12 : 1);
    }

    // --- orders -----------------------------------------------------------------------------------------------------------------------------
    private static List<SkyShip> Free(SkyFight b, IEnumerable<string> ids) => ids.Select(b.Of).Where(s => s is { Fights: true } && b.Sides[s.Side].Off < 0).Select(s => s!).ToList();
    /// <summary>Go this way: through each of the points in turn. Several ships keep the places they have beside one another.</summary>
    public static void Sail(SkyFight b, IReadOnlyList<string> ids, IReadOnlyList<SkyPoint> way, bool add = false)
    {
        var L = Free(b, ids); if (L.Count == 0 || way.Count == 0) return; double mx = L.Average(s => s.X), my = L.Average(s => s.Y); var last = way[^1]; double a = way.Count > 1 ? Angle(way[^2], last) : Angle(new(mx, my), last), ux = -Math.Sin(a), uy = Math.Cos(a);
        var order = L.OrderBy(s => (s.X - mx) * ux + (s.Y - my) * uy).ToList(); double gap = L.Count > 8 ? 15 : 19; int row = L.Count > 10 ? (L.Count + 1) / 2 : L.Count;
        for (int i = 0; i < order.Count; i++)
        {
            var s = order[i]; int r = L.Count > row ? i % 2 : 0, n = L.Count > row ? i / 2 : i; double k = L.Count == 1 ? 0 : (n - (row - 1) / 2.0) * gap, back = r * -20; s.Target = null; s.Board = s.Home = false; if (!add) s.Path.Clear();
            var spot = Kept(b, new(last.X + ux * k + Math.Cos(a) * back, last.Y + uy * k + Math.Sin(a) * back));
            for (int j = 0; j < way.Count; j++) { double t = (j + 1.0) / way.Count; s.Path.Add(Kept(b, new(way[j].X + (spot.X - last.X) * t, way[j].Y + (spot.Y - last.Y) * t))); }
        }
    }
    private static SkyPoint Kept(SkyFight b, SkyPoint p)
    {
        p = new(Math.Clamp(p.X, -Wide + 8, Wide - 8), Math.Clamp(p.Y, -Deep + 8, Deep - 8)); foreach (var r in b.Rocks) if (p.To(new(r.X, r.Y)) < r.R + 7) { double a = Angle(new(r.X, r.Y), p); p = new(r.X + Math.Cos(a) * (r.R + 8), r.Y + Math.Sin(a) * (r.R + 8)); } return p;
    }
    public static void Go(SkyFight b, IReadOnlyList<string> ids, string target) { if (b.Of(target) is not { Fights: true } t) return; foreach (var s in Free(b, ids)) if (s.Side != t.Side) { s.Target = t.Id; s.Board = s.Home = false; s.Path.Clear(); s.Wide = 0; } }
    /// <summary>Send one ship alongside another to take her. The nearest of those named goes that has the crew for it.</summary>
    /// <summary>Why none of those named can be sent alongside her, or null.</summary>
    public static string? BoardRefusal(SkyFight b, IReadOnlyList<string> ids, string target) =>
        b.Of(target) is not { Fights: true } t ? "She is out of the fight already." : t.Friend ? "She belongs to a friend of theirs, and is not here to be taken." : t.Held != null ? "She has a ship alongside already."
        : b.Sides[b.Player].Parties == 0 ? "You have no boarding party left." : Free(b, ids).Where(x => x.Side != t.Side).ToList() is not { Count: > 0 } L ? "None of those can be given orders." : L.All(x => x.Held != null) ? "Every ship you picked is alongside somebody already." : null;
    public static SkyShip? BoardHer(SkyFight b, IReadOnlyList<string> ids, string target)
    {
        if (b.Of(target) is not { Fights: true, Friend: false } t) return null; var s = Free(b, ids).Where(x => x.Side != t.Side && x.Held == null && b.Sides[x.Side].Parties > 0).OrderByDescending(x => Math.Min(1.2, Chance(b, x, t)) - x.At.To(t.At) / 220).FirstOrDefault(); if (s == null) return null;
        s.Target = t.Id; s.Board = true; s.Home = false; s.Path.Clear(); return s;
    }
    public static void Hold(SkyFight b, IReadOnlyList<string> ids) { foreach (var s in Free(b, ids)) { s.Path.Clear(); s.Target = null; s.Board = s.Home = false; } }
    /// <summary>Send ships home out of the battle. They are not lost, and they fight no more today.</summary>
    public static void Leave(SkyFight b, IReadOnlyList<string> ids) { foreach (var s in Free(b, ids)) if (s.Held == null) { s.Home = true; s.Target = null; s.Board = false; s.Path.Clear(); } }
    /// <summary>The whole side breaks off.</summary>
    public static void BreakOff(SkyFight b, int side) { var s = b.Sides[side]; if (s.Off >= 0 || b.Over) return; s.Off = b.Time; b.Events.Add(new(b.Time, "off", side)); foreach (var x in b.Ships.Where(x => x.Side == side && x.Fights)) { x.Target = null; x.Path.Clear(); x.Board = false; if (x.Held == null) x.Home = true; } }
    public const int Fish = 6; private const double FishPace = 27, FishLife = 7.5;
    public const double TorpedoReach = 120;
    /// <summary>A spread of torpedoes from one ship toward another. They run on, turn a little after what they were sent at, and hit whatever of the enemy's they meet.</summary>
    public static bool Spread(SkyFight b, string from, string target)
    {
        if (b.Of(from) is not { Fights: true, Held: null } s || b.Of(target) is not { Fights: true } t || s.Side == t.Side || b.Sides[s.Side] is not { Spreads: > 0, Off: < 0 } side || s.At.To(t.At) > TorpedoReach) return false; side.Spreads--;
        double lead = s.At.To(t.At) / FishPace, a = Angle(s.At, new(t.X + Math.Cos(t.Face) * t.Speed * lead, t.Y + Math.Sin(t.Face) * t.Speed * lead)), harm = side.Weight * .13 / Fish;
        for (int i = 0; i < Fish; i++) { double f = a + (i - (Fish - 1) / 2.0) * .075; var p = Off(s.At, f, Of(s.Class).Length * .5); b.Shots.Add(new SkyShot { Id = $"t{b.Shots.Count}:{Math.Round(b.Time * 10)}:{i}:{s.Side}", Side = s.Side, From = s.Id, Target = t.Id, X = p.X, Y = p.Y, Face = f, Left = FishLife, Harm = harm }); }
        b.Events.Add(new(b.Time, "spread", s.Side, s.Id, t.Id, s.X, s.Y)); return true;
    }
    /// <summary>The other side has been led on: for a while it goes at whatever is in front of it, and minds nothing else.</summary>
    public static void Lure(SkyFight b, int side, double seconds = 50) { b.Sides[side].Lured = Math.Max(b.Time, 0) + seconds; if (b.Sides[side].Mind is { } m) m.Next = 0; }

    // --- boarding ---------------------------------------------------------------------------------------------------------------------------
    private static double Hands(SkyShip s) => Of(s.Class).Crew * (.3 + .7 * s.Hull);
    /// <summary>What a boarding is worth trying: 1 is an even fight on the decks.</summary>
    public static double Chance(SkyFight b, SkyShip s, SkyShip t) => Hands(s) * 1.5 * (1 + .03 * (b.Sides[s.Side].Tactics - b.Sides[t.Side].Tactics)) / Math.Max(.1, Hands(t));

    // --- time -------------------------------------------------------------------------------------------------------------------------------
    public static void Run(SkyFight b, double seconds) { int n = (int)Math.Round(seconds / Step); for (int i = 0; i < n && !b.Over; i++) Tick(b); }
    /// <summary>The rest of it, with both sides led by their own commanders.</summary>
    public static void Finish(SkyFight b) { int me = b.Player; b.Player = -1; while (!b.Over) Tick(b); b.Player = me; }

    public static void Tick(SkyFight b)
    {
        if (b.Over) return; int beat = (int)Math.Round(b.Time / Step) + 1; var rng = new SplitMix64Rng(b.Seed ^ (ulong)beat * 0xD1B54A32D192ED03UL); b.Time = Math.Round(b.Time + Step, 3);
        for (int s = 0; s < 2; s++) SkyCommand.Think(b, s);
        var on = b.Ships.Where(s => s.Fights).ToList(); var hurt = new Dictionary<string, (double Harm, string By, double Behind)>();
        void Hurt(SkyShip t, double harm, string by, double behind) { hurt.TryGetValue(t.Id, out var h); hurt[t.Id] = (h.Harm + harm, h.By == null || harm > h.Harm ? by : h.By, h.Behind + harm * behind); if (b.Of(by) is { } s) s.Harm += harm; }
        foreach (var s in on) Steer(b, s, on, beat);
        Fly(b, on, rng, Hurt);
        for (int i = 0; i < on.Count; i++) Shoot(b, on[i], i, on, rng, beat, Hurt);
        foreach (var s in on) Bear(b, s, hurt.TryGetValue(s.Id, out var h) ? h : default, on, rng);
        foreach (var s in on.Where(s => s is { Boarding: true, Held: not null })) Decks(b, s, rng);
        End(b);
    }

    /// <summary>Where a ship would like her head to be, and how much way on her.</summary>
    private static (double Way, double Go) Wants(SkyFight b, SkyShip s, Make k)
    {
        double home = s.Side == 0 ? Math.PI : 0; if (s.Home) return (home, 1.08);
        if (s.Target != null && b.Of(s.Target) is not { Fights: true }) { s.Target = null; s.Board = false; }
        if (s.Target != null && b.Of(s.Target) is { } t)
        {
            double d = s.At.To(t.At), at = Angle(s.At, t.At), r = Range(b, s); if (s.Board) return d < 26 ? (at, d < 12 ? .55 : .8) : (Angle(s.At, new(t.X + Math.Cos(t.Face) * t.Speed * d / k.Pace * .5, t.Y + Math.Sin(t.Face) * t.Speed * d / k.Pace * .5)), 1.1);
            if (s.Class == "carrier") return d < 78 ? (at + Math.PI, 1) : d > 128 ? (at, 1) : (at + Math.PI / 2 * Math.Sign(Turned(s.Face - at) is 0 ? 1 : Turned(s.Face - at)), .45);
            if (k.Broad)
            {
                // a big ship closes until her guns tell, then turns her side to them and keeps it there
                if (d > r * .86 || !Clear(b, s.At, t.At)) return (at, 1); double side = Turned(s.Face - at) >= 0 ? 1 : -1, off = Math.Clamp((d - r * .6) / r, -.35, .35); return (at + side * (1.5 - off * 1.6), .62);
            }
            // a small one goes for the stern, passes, stands off a little and comes round again
            if (b.Time < s.Wide) return (at + Math.PI + .5 * (s.Id[^1] % 2 == 0 ? 1 : -1), 1);
            if (d < Of(t.Class).Length * .5 + 3) { s.Wide = b.Time + 1.6; return (s.Face, 1); }
            double astern = Math.Min(r * .42, 22), quick = k.Pace > Of(t.Class).Pace * 1.15 ? 1 : .4; var p = Off(t.At, t.Face + Math.PI, astern * quick); double bow = Math.Abs(Turned(Angle(t.At, s.At) - t.Face)); if (bow < 1.2 && d < 60 && quick == 1) p = Off(t.At, t.Face + (Turned(Angle(t.At, s.At) - t.Face) >= 0 ? 1.7 : -1.7), 26);   // round her, not into her guns
            return (Angle(s.At, d < r * .5 && bow > 2 ? t.At : p), d < r * .5 && bow > 2.2 ? .7 : 1);
        }
        if (s.Path.Count > 0) { var p = s.Path[0]; double d = s.At.To(p); if (d < (s.Path.Count > 1 ? 9 : 5) + k.Length * .2) { s.Path.RemoveAt(0); if (s.Path.Count == 0) return (s.Face, .3); p = s.Path[0]; } return (Angle(s.At, p), s.Path.Count == 1 && d < 18 ? .55 : 1); }
        // nowhere to be: a ship with an enemy in reach turns as her guns ask
        if (s.Firing != null && b.Of(s.Firing) is { Fights: true } f) { double at = Angle(s.At, f.At); return k.Broad ? (at + (Turned(s.Face - at) >= 0 ? 1.45 : -1.45), .12) : (at, .12); }
        return (s.Face, 0);
    }
    private static void Steer(SkyFight b, SkyShip s, List<SkyShip> on, int beat)
    {
        var k = Of(s.Class); if (s.Held != null) { s.Speed *= .9; if (s.Speed > .3) { s.X += Math.Cos(s.Face) * s.Speed * Step; s.Y += Math.Sin(s.Face) * s.Speed * Step; } if (s.Boarding && b.Of(s.Held) is { } h) { double want = (k.Length + Of(h.Class).Length) * .17 + 2.5, d = s.At.To(h.At), a = Angle(h.At, s.At); s.X += Math.Cos(a) * (want - d) * .08; s.Y += Math.Sin(a) * (want - d) * .08; double al = Turned(h.Face - s.Face), al2 = Turned(h.Face + Math.PI - s.Face); s.Face = Turned(s.Face + (Math.Abs(al) < Math.Abs(al2) ? al : al2) * .06); } return; }
        var (way, go) = Wants(b, s, k); double px = Math.Cos(way), py = Math.Sin(way);
        foreach (var o in on)
        {
            if (o == s || s.Board && o.Id == s.Target) continue; double dx = s.X - o.X, dy = s.Y - o.Y, room = (k.Length + Of(o.Class).Length) * .68 + 4, d2 = dx * dx + dy * dy; if (d2 > room * room) continue; double d = Math.Sqrt(d2) + .01, w = (room - d) / room * 2.4; px += dx / d * w; py += dy / d * w;
            double push = (room * .62 - d) * .05; if (push > 0) { s.X += dx / d * push; s.Y += dy / d * push; }
        }
        foreach (var r in b.Rocks)
        {
            double dx = s.X - r.X, dy = s.Y - r.Y, d = Math.Sqrt(dx * dx + dy * dy) + .01, room = r.R + k.Length * .5 + 9; if (d > room) continue; double w = (room - d) / room * 3.4, tx = -dy / d, ty = dx / d; if (tx * px + ty * py < 0) { tx = -tx; ty = -ty; }
            px += dx / d * w * .6 + tx * w; py += dy / d * w * .6 + ty * w; double push = r.R + k.Length * .3 - d; if (push > 0) { s.X += dx / d * push * .3; s.Y += dy / d * push * .3; s.Speed *= .97; }
        }
        if (!s.Home) { if (s.X < -Wide + 12) px += 1.6; if (s.X > Wide - 12) px -= 1.6; } if (s.Y < -Deep + 12) py += 1.6; if (s.Y > Deep - 12) py -= 1.6;
        double turn = Turned(Math.Atan2(py, px) - s.Face), rate = k.Turn * (.55 + .45 * s.Hull) * Step; if (go > .05 || s.Firing != null) s.Face = Turned(s.Face + Math.Clamp(turn, -rate, rate));
        double pace = k.Pace * (.5 + .5 * Math.Min(1, s.Hull * 1.6)) * go * (b.Sides[s.Side].Off >= 0 ? 1.15 : 1) * (Math.Abs(turn) > 1.2 ? .62 : 1); s.Speed += Math.Clamp(pace - s.Speed, -k.Pace * .05, k.Pace * .045);
        s.X += Math.Cos(s.Face) * s.Speed * Step; s.Y += Math.Sin(s.Face) * s.Speed * Step;
        if (s.Home && (s.Side == 0 ? s.X < -Wide - 14 : s.X > Wide + 14)) { s.Away = true; s.Speed = 0; if (b.Sides[s.Side].Off < 0) { b.Events.Add(new(b.Time, "gone", s.Side, s.Id, "", s.X, s.Y)); if (!s.Friend) b.Sides[s.Side].Will -= WillShip * .4 * s.Worth / b.Sides[s.Side].Weight; } }
        // alongside
        if (s.Board && b.Of(s.Target) is { Fights: true } t && s.At.To(t.At) < (k.Length + Of(t.Class).Length) * .36 + Alongside && t.Speed < k.Pace * 1.05 && t.Held == null && b.Sides[s.Side].Parties > 0)
        {
            b.Sides[s.Side].Parties--; s.Held = t.Id; t.Held = s.Id; s.Boarding = true; t.Boarding = false; s.Decks = .5; s.Path.Clear(); b.Events.Add(new(b.Time, "grapple", s.Side, s.Id, t.Id, s.X, s.Y));
        }
    }

    /// <summary>What is in the air: it runs on, is shot at by whatever is small and near, and goes home.</summary>
    private static void Fly(SkyFight b, List<SkyShip> on, IRng rng, Action<SkyShip, double, string, double> hurt)
    {
        if (b.Shots.Count == 0) return; var gone = new List<SkyShot>();
        foreach (var x in b.Shots)
        {
            x.Left -= Step; if (x.Left <= 0) { gone.Add(x); continue; } var at = new SkyPoint(x.X, x.Y); var t = b.Of(x.Target); bool fish = x.Kind == "torpedo";
            if (t is { Fights: true }) { double w = Turned(Angle(at, t.At) - x.Face), r = (fish ? .3 : 2.4) * Step; x.Face = Turned(x.Face + Math.Clamp(w, -r, r)); } else if (!fish) { gone.Add(x); continue; }
            double pace = fish ? FishPace : 19; x.X += Math.Cos(x.Face) * pace * Step; x.Y += Math.Sin(x.Face) * pace * Step; at = new(x.X, x.Y); if (b.Rocks.Any(r => at.To(new(r.X, r.Y)) < r.R * .8)) { gone.Add(x); continue; }
            bool shot = false; foreach (var e in on) if (e.Side != x.Side && e.Held == null && e.At.To(at) is var near && near < 26 && rng.NextDouble() < Of(e.Class).Screen * (fish ? .11 : .03) * Step * (e.Class is "corvette" or "frigate" ? 1.6 : 1)) { shot = true; break; }
            if (shot) { gone.Add(x); if (fish) b.Events.Add(new(b.Time, "shot", x.Side, "", x.Target, x.X, x.Y)); continue; }
            var hit = fish ? on.FirstOrDefault(e => e.Side != x.Side && e.At.To(at) < Of(e.Class).Length * .36) : t!.At.To(at) < 9 ? t : null; if (hit == null) continue;
            gone.Add(x); hurt(hit, x.Harm * (fish ? 1 : Of(hit.Class).Takes), x.From, 0); if (fish) b.Events.Add(new(b.Time, "blast", x.Side, hit.Id, x.From, x.X, x.Y)); else b.Events.Add(new(b.Time, "craft", x.Side, hit.Id, x.From, x.X, x.Y));
        }
        foreach (var x in gone) b.Shots.Remove(x);
    }

    private static void Shoot(SkyFight b, SkyShip s, int no, List<SkyShip> on, IRng rng, int beat, Action<SkyShip, double, string, double> hurt)
    {
        s.Reload = Math.Max(0, s.Reload - Step); if (s.Held != null) { s.Firing = null; return; } double range = Range(b, s); var t = b.Of(s.Firing); bool Good(SkyShip? e) => e is { Fights: true } && s.At.To(e.At) <= range && !(e.Held is { } h && b.Of(h)?.Side == s.Side) && Clear(b, s.At, e.At);
        if ((beat + no) % 6 == 0 || t is not { Fights: true })
        {
            if (!Good(t)) t = null; if (b.Of(s.Target) is { } told && Good(told)) t = told;
            else { SkyShip? best = t; double top = t == null ? double.MinValue : Worth(t) + .25; double Worth(SkyShip e) => Bears(s, e.At) * Bared(e, s.At) * 1.4 - s.At.To(e.At) / range + (1 - e.Hull) * .7; foreach (var e in on) if (e.Side != s.Side && s.At.To(e.At) <= range && Worth(e) > top && Good(e)) { top = Worth(e); best = e; } t = best; }
            s.Firing = t?.Id;
        }
        if (s.Class == "carrier" && s.Reload <= 0 && !s.Home)
        {
            var at = b.Of(s.Target) is { Fights: true } told && s.At.To(told.At) < 170 ? told : on.Where(e => e.Side != s.Side && s.At.To(e.At) < 170).OrderBy(e => s.At.To(e.At) - (Of(e.Class).Broad ? 40 : 0)).FirstOrDefault();
            if (at != null) { s.Reload = 9; for (int i = 0; i < 2; i++) b.Shots.Add(new SkyShot { Id = $"c{s.Id}:{beat}:{i}", Kind = "craft", Side = s.Side, From = s.Id, Target = at.Id, X = s.X, Y = s.Y, Face = Angle(s.At, at.At) + (i == 0 ? .35 : -.35), Left = 16, Harm = Strike * s.Worth * (.4 + .6 * s.Hull) * 9 * .62 }); }
        }
        if (t is not { Fights: true }) return; double harm = Fire(b, s, t) * Step * (.6 + .8 * rng.NextDouble()); if (harm > 0) hurt(t, harm, s.Id, Bared(t, s.At) > 1.5 ? 1 : 0);
    }

    private static void Bear(SkyFight b, SkyShip s, (double Harm, string By, double Behind) h, List<SkyShip> on, IRng rng)
    {
        if (!s.Fights) return; var side = b.Sides[s.Side]; s.Calm += Step; double was = s.Raked; s.Raked = Math.Max(0, s.Raked - Step * .09); double harm = h.Harm;
        if (s.Fire > 0) { harm += s.Worth * .0022 * s.Fire * Step * 10 * .35; s.Fire = Math.Max(0, s.Fire - Step * (s.Calm > 3 ? .06 : .018)); }
        if (h.Harm > 0)
        {
            s.Calm = 0; if (h.Behind > 0) { s.Raked = Math.Min(1, s.Raked + h.Behind / Math.Max(1e-9, h.Harm) * Step * .45); if (was < .75 && s.Raked >= .75 && !b.Events.Any(e => e.What == "rake" && e.Ship == s.Id && e.Time > b.Time - 40)) b.Events.Add(new(b.Time, "rake", s.Side, s.Id, h.By ?? "", s.X, s.Y)); }
            if (s.Fire < .4 && s.Hull < .6 && rng.NextDouble() < Step * .07) { s.Fire = 1; b.Events.Add(new(b.Time, "fire", s.Side, s.Id, h.By ?? "", s.X, s.Y)); }
            if (side.Fate.Length == 0 && side.Flag == s.Id && rng.NextDouble() < h.Harm / s.Worth * (side.Bold ? .1 : .05)) Struck(b, s.Side, rng.NextDouble() < FleetSystem.KilledShare ? "killed" : "hit", s);
        }
        if (harm <= 0) return; s.Hull -= harm / (s.Worth * side.Heart);
        if (s.Friend && s.Hull < .3) { s.Hull = Math.Max(.05, s.Hull); s.Home = true; s.Target = null; s.Path.Clear(); if (s.Held != null) Part(b, s); return; }   // a friend's ship has done enough
        if (s.Hull > 0) return; s.Hull = 0; Sink(b, s, h.By ?? "", on, rng);
    }
    private static void Sink(SkyFight b, SkyShip s, string by, List<SkyShip> on, IRng rng)
    {
        s.Sunk = true; if (s.Held != null) Part(b, s); var side = b.Sides[s.Side]; side.Will -= WillShip * s.Worth / side.Weight; if (b.Of(by) is { } k && k.Side != s.Side) k.Kills++; b.Events.Add(new(b.Time, "sunk", s.Side, s.Id, by, s.X, s.Y));
        if (side.Flag == s.Id) { side.Will -= WillFlag; if (side.Fate.Length == 0 && rng.NextDouble() < .55) Struck(b, s.Side, rng.NextDouble() < .35 ? "killed" : "hit", s); Shift(b, s.Side); if (side.Fate.Length == 0 && side.Captain.Length > 0) { side.Left = s.Id; b.Events.Add(new(b.Time, "left", s.Side, s.Id, side.Flag, s.X, s.Y)); } }
        foreach (var o in on) if (o != s && o.Fights && o.At.To(s.At) < 17) o.Hull = Math.Max(.03, o.Hull - .22 * s.Worth / Math.Max(s.Worth, o.Worth * 2) * (1 - o.At.To(s.At) / 20));   // they go up, and whoever is close feels it
    }
    public static void Struck(SkyFight b, int side, string fate, SkyShip s) { var x = b.Sides[side]; if (x.Fate.Length > 0 || x.Captain.Length == 0) return; x.Fate = fate; x.Will -= 7; x.Tactics = Math.Max(0, x.Tactics - 3); b.Events.Add(new(b.Time, "flag", side, s.Id, "", s.X, s.Y)); }
    /// <summary>The flag goes over to the best ship left, whoever is alive to fly it.</summary>
    private static void Shift(SkyFight b, int side) => b.Sides[side].Flag = b.Ships.Where(s => s.Side == side && s.Fights && !s.Friend).OrderByDescending(s => s.Worth * s.Hull).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
    private static void Part(SkyFight b, SkyShip s) { var o = b.Of(s.Held); s.Held = null; s.Boarding = s.Board = false; if (o != null) { o.Held = null; o.Boarding = o.Board = false; if (o.Target == s.Id) o.Target = null; if (s.Target == o.Id) s.Target = null; } }

    /// <summary>The fight on the decks. It goes to and fro for a quarter of a minute or so.</summary>
    private static void Decks(SkyFight b, SkyShip s, IRng rng)
    {
        if (!s.Fights || b.Of(s.Held) is not { Fights: true } t) { if (s.Held != null) Part(b, s); return; }
        double edge = Math.Log(Math.Max(.1, Chance(b, s, t))); s.Decks += Step * (edge * .04 + (rng.NextDouble() - .5) * .34);
        s.Hull = Math.Max(.05, s.Hull - Step * .003); t.Hull = Math.Max(.05, t.Hull - Step * .003);
        if (s.Decks >= 1) Carry(b, s, t); else if (s.Decks <= 0) Throw(b, s, t);
    }
    /// <summary>The boarders have her.</summary>
    public static void Carry(SkyFight b, SkyShip s, SkyShip t)
    {
        Part(b, s); t.Taken = true; var side = b.Sides[t.Side]; side.Will -= WillShip * t.Worth / side.Weight + 4; s.Kills++; b.Events.Add(new(b.Time, "taken", t.Side, t.Id, s.Id, t.X, t.Y)); if (side.Flag == t.Id) { side.Will -= WillFlag; if (side.Fate.Length == 0) Struck(b, t.Side, "taken", t); Shift(b, t.Side); }
    }
    /// <summary>They are thrown back into their own ship, and cut loose.</summary>
    public static void Throw(SkyFight b, SkyShip s, SkyShip t) { Part(b, s); s.Hull = Math.Max(.05, s.Hull - .12); s.Wide = b.Time + 4; b.Events.Add(new(b.Time, "repelled", s.Side, s.Id, t.Id, s.X, s.Y)); }

    /// <summary>The harm a side has taken, as a share of what it weighed.</summary>
    public static double Harmed(SkyFight b, int side) => b.Ships.Where(s => s.Side == side && !s.Friend).Sum(s => s.Worth * (s.Sunk || s.Taken ? 1 : 1 - s.Hull)) / Math.Max(1e-9, b.Sides[side].Weight);
    private static void End(SkyFight b)
    {
        for (int s = 0; s < 2; s++) b.Sides[s].Will = Math.Max(0, b.Sides[s].Will); bool Gone(int s) => !b.Ships.Any(x => x.Side == s && x.Fights && !x.Friend);
        for (int s = 0; s < 2; s++) if (Gone(s)) { b.Winner = 1 - s; b.Ended = b.Sides[s].Off >= 0 && b.Ships.Any(x => x.Side == s && x.Away) ? "off" : b.Ships.Any(x => x.Side == s && !x.Friend && x.Away) ? "will" : "none"; return; }
        for (int s = 0; s < 2; s++) if (b.Sides[s].Off >= 0 && b.Time > b.Sides[s].Off + 14 && b.Ships.All(x => x.Side != s || !x.Fights || x.Calm > 4 || b.Time > b.Sides[s].Off + 40)) { b.Winner = 1 - s; b.Ended = "off"; return; }
        if (b.Sides[0].Will <= 0 || b.Sides[1].Will <= 0) { b.Winner = b.Sides[0].Will > b.Sides[1].Will ? 0 : b.Sides[1].Will > b.Sides[0].Will ? 1 : Harmed(b, 0) < Harmed(b, 1) ? 0 : 1; b.Ended = "will"; }
        else if (b.Time >= Long) { b.Winner = Harmed(b, 1) > Harmed(b, 0) + .03 ? 0 : 1; b.Ended = "time"; }
    }

    // --- drawing up -------------------------------------------------------------------------------------------------------------------------
    /// <summary>The rocks of a belt: a dozen and a half great ones, none where the lines form.</summary>
    public static List<SkyRock> Belt(ulong seed)
    {
        var rng = new SplitMix64Rng(seed ^ 0xBE17UL); var L = new List<SkyRock>(); for (int i = 0; i < 400 && L.Count < 17; i++) { double r = 7 + rng.NextDouble() * rng.NextDouble() * 15, x = (rng.NextDouble() * 2 - 1) * 105, y = (rng.NextDouble() * 2 - 1) * (Deep - 18); if (L.All(o => Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y)) > o.R + r + 27)) L.Add(new(x, y, r)); } return L;
    }
    /// <summary>The ships put in their places: the heavy ones in the line, the quick ones on the wings and before it, the carriers behind.</summary>
    public static void Form(SkyFight b)
    {
        for (int side = 0; side < 2; side++)
        {
            double dir = side == 0 ? 1 : -1, x0 = -dir * 128; var L = b.Ships.Where(s => s.Side == side).ToList(); var heavy = L.Where(s => s.Class is "battleship" or "cruiser").OrderByDescending(s => s.Worth).ToList(); var back = L.Where(s => s.Class == "carrier").ToList(); var quick = L.Except(heavy).Except(back).ToList();
            void Row(List<SkyShip> R, double x, double gap, double open) { int n = R.Count; for (int i = 0; i < n; i++) { int k = i % 2 == 0 ? i / 2 : -(i + 1) / 2; if (n % 2 == 0) { } double y = (k + (n % 2 == 0 ? .5 : 0)) * gap; y += Math.Sign(y == 0 ? 1 : y) * open; var s = R[i]; s.X = x + dir * (Math.Abs(k) * -2.5); s.Y = Math.Clamp(y, -Deep + 12, Deep - 12); s.Face = side == 0 ? 0 : Math.PI; } }
            double gapH = heavy.Count > 8 ? 25 : 31; if (heavy.Count > 9) { Row(heavy.Take(heavy.Count / 2 + 1).ToList(), x0, gapH, 0); Row(heavy.Skip(heavy.Count / 2 + 1).ToList(), x0 - dir * 28, gapH, 6); } else Row(heavy, x0, gapH, 0);
            double open = heavy.Count == 0 ? 0 : Math.Min(heavy.Count, 9) * gapH / 2 - 4; for (int r = 0; r * 10 < quick.Count; r++) Row(quick.Skip(r * 10).Take(10).ToList(), x0 + dir * (22 - r * 24), 20, Math.Min(open, r % 2 == 0 ? 48 : 20)); Row(back, x0 - dir * 40, 40, 0);
        }
        foreach (var s in b.Ships) { var p = Kept(b, s.At); s.X = p.X; s.Y = p.Y; }
    }
}
