using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A battle on the ground (docs/GROUND.md). Time runs: everybody marches, turns, shoots, breaks and rallies at once, a tenth of a second at a time, and an order may be given at
/// any moment to go anywhere. Nothing on the field is worth points. A company is worth most where it can shoot at a side or a back; it holds longest behind something, facing what is coming.
/// The attacker wins at the citadel's gate or by breaking the other side's will; the defender, by breaking theirs or by holding until dark.</summary>
public static class GroundSystem
{
    public const string Line = "line", Assault = "assault", Guns = "guns";
    public const double Step = 0.1, Dark = 480, GateTime = 15, Contact = 9;
    /// <summary>Will lost for each man, for a company that breaks, for one that will not be back, and for a captain.</summary>
    public const double WillMan = .085, WillBreak = 3, WillLost = 5, WillCaptain = 10;
    /// <summary>What each grade of a company that has been through it before is worth: it shoots that much better, and bears that much more (docs/CONQUEST.md).</summary>
    public const double GradeFire = .06, GradeBear = .07;
    public const double SkyRadius = 15, SkyDelay = 3.5, ShellRadius = 9, CaptainNear = 38;

    /// <summary>How far each kind shoots, its pace, the men it fells in a second at its best, and the share of hurt it takes.</summary>
    public static (double Range, double Pace, double Fire, double Takes) Of(string kind) => kind switch { Assault => (27, 8.2, 1.75, .85), Guns => (125, 3.6, .30, 1.15), _ => (46, 5.6, 1.0, 1.0) };
    /// <summary>What a world does: how much of the fire cover stops there, what guns do, and the will the cold takes in a minute.</summary>
    public static (double Cover, double Guns, double Cold) World(string kind) => kind switch { "forge" => (1.15, .85, 0), "farm" => (.95, 1.2, 0), "ice" => (1, 1, 3.5), _ => (1.1, 1, 0) };

    private static double Turn(double a) { while (a > Math.PI) a -= 2 * Math.PI; while (a < -Math.PI) a += 2 * Math.PI; return a; }
    private static double Angle(GroundPoint a, GroundPoint b) => Math.Atan2(b.Y - a.Y, b.X - a.X);
    public static double Pace(GroundBattle b, GroundCompany c) => Of(c.Kind).Pace * (b.Field.Cover(c.X, c.Y) >= .4 ? .78 : 1);
    public static GroundPoint Home(GroundBattle b, int side) => side == 0 ? new(b.Field.Land, -78) : new(0, 88);

    // --- orders -----------------------------------------------------------------------------------------------------------------------------
    /// <summary>Go this way: through each of the points in turn, round whatever stands between. Several companies keep the places they have beside one another.</summary>
    public static void March(GroundBattle b, IReadOnlyList<string> ids, IReadOnlyList<GroundPoint> way, bool add = false)
    {
        var L = ids.Select(b.Of).Where(c => c is { Fights: true }).Select(c => c!).ToList(); if (L.Count == 0 || way.Count == 0) return; double mx = L.Average(c => c.X), my = L.Average(c => c.Y);
        var last = way[^1]; var spots = Beside(L, mx, my, last, way.Count > 1 ? Angle(way[^2], last) : Angle(new(mx, my), last));
        for (int i = 0; i < L.Count; i++)
        {
            var c = L[i]; var from = add && c.Path.Count > 0 ? c.Path[^1] : c.At; if (!add) c.Path.Clear(); c.Target = null;
            for (int k = 0; k < way.Count; k++)
            {
                double t = (k + 1.0) / way.Count; var p = new GroundPoint(way[k].X + (spots[i].X - last.X) * t, way[k].Y + (spots[i].Y - last.Y) * t); if (k < way.Count - 1 && !b.Field.Open(p.X, p.Y)) continue;
                var leg = b.Field.Way(from, p); if (leg.Count == 0) continue; c.Path.AddRange(leg); from = leg[^1];
            }
        }
    }
    /// <summary>Where each of several is to stand about a point: in a line across the way they come, each keeping to the side it is on.</summary>
    private static List<GroundPoint> Beside(List<GroundCompany> L, double mx, double my, GroundPoint at, double way)
    {
        if (L.Count == 1) return new() { at }; double ux = -Math.Sin(way), uy = Math.Cos(way); var order = L.OrderBy(c => (c.X - mx) * ux + (c.Y - my) * uy).ToList();
        return L.Select(c => { bool g = c.Kind == Guns; double k = (order.IndexOf(c) - (L.Count - 1) / 2.0) * 17, back = g ? -12 : 0; return new GroundPoint(at.X + ux * k + Math.Cos(way) * back, at.Y + uy * k + Math.Sin(way) * back); }).ToList();
    }
    public static void Charge(GroundBattle b, IReadOnlyList<string> ids, string target) { foreach (var c in ids.Select(b.Of).Where(c => c is { Fights: true })) if (b.Of(target) is { } t && t.Side != c!.Side) { c!.Target = target; c.Path.Clear(); } }
    public static void Halt(GroundBattle b, IReadOnlyList<string> ids) { foreach (var c in ids.Select(b.Of).Where(c => c is { Fights: true })) { c!.Path.Clear(); c.Target = null; } }
    public static void Ride(GroundBattle b, int side, IReadOnlyList<GroundPoint> way) { var s = b.Sides[side]; if (s.Fallen) return; s.Path.Clear(); var from = new GroundPoint(s.X, s.Y); foreach (var p in way) { var leg = b.Field.Way(from, p); if (leg.Count == 0) continue; s.Path.AddRange(leg); from = leg[^1]; } }
    public static bool Sky(GroundBattle b, int side, double x, double y)
    {
        if (!b.Sides[side].SkyStrike || b.Over) return false; b.Sides[side].SkyStrike = false; b.Shells.Add(new GroundShell { Side = side, X0 = x, Y0 = y, X = x, Y = y, Fired = b.Time, Lands = b.Time + SkyDelay, Sky = true }); return true;
    }

    // --- what a shot does -------------------------------------------------------------------------------------------------------------------
    /// <summary>How open a company is to somebody at a point: 1 from in front, 1.35 from the side, 1.8 from behind.</summary>
    public static double Bared(GroundCompany t, GroundPoint from) { double a = Math.Abs(Turn(Angle(t.At, from) - t.Face)); return t.Broken ? 1.8 : a > 2.15 ? 1.8 : a > 1.1 ? 1.35 : 1; }
    public static double Shelter(GroundBattle b, GroundCompany t) => Math.Min(.65, b.Field.Cover(t.X, t.Y) * World(b.Kind).Cover * (t.Kind == Assault ? .6 : 1) * (t.Moving ? .6 : 1));
    /// <summary>Men felled in a second by one company of another, where the two are now; 0 if it cannot.</summary>
    public static double Fire(GroundBattle b, GroundCompany c, GroundCompany t)
    {
        double d = c.At.To(t.At); var k = Of(c.Kind); double range = c.Kind == Guns ? 30 : k.Range; if (d > range || !b.Field.Sees(c.At, t.At)) return 0;
        double near = c.Kind == Assault ? Math.Clamp(1.25 - d / range * .55, .7, 1.25) : Math.Clamp(1.15 - d / range * .5, .65, 1.15);
        double cap = (Led(b, c) ? 1.15 : 1) * (1 + (b.Sides[c.Side].Tactics - 5) * .018) * (1 + c.Grade * GradeFire); return k.Fire * near * Math.Pow(c.Men / 100, .8) * (c.Moving ? c.Kind == Assault ? .65 : .3 : 1) * (1 - Shelter(b, t)) * Bared(t, c.At) * cap * Of(t.Kind).Takes * (c.Kind == Line && c.Still > 8 ? 1.1 : 1);
    }
    /// <summary>The captain is near enough to be seen.</summary>
    public static bool Led(GroundBattle b, GroundCompany c) => !b.Sides[c.Side].Fallen && c.At.To(new(b.Sides[c.Side].X, b.Sides[c.Side].Y)) < CaptainNear;

    // --- time -------------------------------------------------------------------------------------------------------------------------------
    /// <summary>Let so many seconds go by.</summary>
    public static void Run(GroundBattle b, double seconds) { int n = (int)Math.Round(seconds / Step); for (int i = 0; i < n && !b.Over; i++) Tick(b); }

    public static void Tick(GroundBattle b)
    {
        if (b.Over) return; var rng = new SplitMix64Rng(b.Seed ^ (ulong)(Math.Round(b.Time / Step) + 1) * 0xD1B54A32D192ED03UL); b.Time = Math.Round(b.Time + Step, 3); int beat = (int)Math.Round(b.Time / Step);
        for (int s = 0; s < 2; s++) if (s != b.Player || b.Player < 0) GroundCommand.Think(b, s);
        var on = b.Companies.Where(c => !c.Off).ToList(); var hurt = new Dictionary<string, (double Men, double Side, string By)>();
        void Hurt(GroundCompany t, double men, double bared, string by) { hurt.TryGetValue(t.Id, out var h); hurt[t.Id] = (h.Men + men, h.Side + men * (bared - 1) / .8, men > 0 && (h.By == null || h.Men < men * 3) ? by : h.By!); }
        Land(b, on, rng, Hurt);
        foreach (var c in on) Walk(b, c, on, beat);
        foreach (var c in on) Apart(b, c, on);
        foreach (var c in on.Where(c => c.Fights)) Shoot(b, c, on, rng, beat, Hurt);
        foreach (var c in on) Bear(b, c, hurt.TryGetValue(c.Id, out var h) ? h : default);
        for (int s = 0; s < 2; s++) Lead(b, s, on, rng);
        double cold = World(b.Kind).Cold * Step / 60; if (cold > 0) foreach (var s in b.Sides) s.Will -= cold;
        End(b);
    }

    private static void Land(GroundBattle b, List<GroundCompany> on, IRng rng, Action<GroundCompany, double, double, string> hurt)
    {
        foreach (var s in b.Shells.Where(s => s.Lands <= b.Time).ToList())
        {
            b.Shells.Remove(s); double r = s.Sky ? SkyRadius : ShellRadius; int men = 0;
            foreach (var c in on.Where(c => c.Men >= 1 && !c.Off && (s.Sky || c.Side != s.Side)))
            {
                double d = c.At.To(new(s.X, s.Y)); if (d > r + 4) continue; double k = Math.Clamp(1.15 - d / (r + 4), .15, 1), kill = s.Sky ? 34 * k * (1 - Shelter(b, c) * .5) : 8.5 * k * (1 - Shelter(b, c) * .8) * World(b.Kind).Guns * Math.Sqrt((b.Of(s.From)?.Men ?? 100) / 100) * (c.Kind == Assault ? 1.15 : 1) * (.7 + .6 * rng.NextDouble());
                kill = Math.Min(kill, c.Men); hurt(c, kill, 1, s.From); men += (int)Math.Round(kill);
            }
            for (int q = 0; q < 2; q++) { var x = b.Sides[q]; if (!x.Fallen && (s.Sky || q != s.Side) && new GroundPoint(x.X, x.Y).To(new(s.X, s.Y)) < (s.Sky ? 10 : 4) && rng.NextDouble() < (s.Sky ? .6 : .1)) Struck(b, q, rng); }
            if (s.Sky) b.Events.Add(new(b.Time, "sky", s.Side, X: s.X, Y: s.Y, Men: men));
        }
    }

    private static void Walk(GroundBattle b, GroundCompany c, List<GroundCompany> on, int beat)
    {
        c.Moving = false; if (c.Off) return; int no = on.IndexOf(c);
        if (c.Target != null && c.Fights)
        {
            var t = b.Of(c.Target); if (t is not { Fights: true }) { c.Target = null; c.Path.Clear(); }
            else
            {
                double close = c.Kind == Assault ? 11 : c.Kind == Guns ? 95 : 30, d = c.At.To(t.At);
                if (d < close && b.Field.Sees(c.At, t.At)) c.Path.Clear(); else if (c.Path.Count == 0 || (beat + no) % 15 == 0) { c.Path = b.Field.Way(c.At, t.At); }
            }
        }
        if (c.Path.Count == 0) { c.Still += Step; Aim(b, c); if ((c.Broken || c.Lost) && c.Lost) c.Off = true; return; }
        var p = c.Path[0]; double left = c.At.To(p), go = Pace(b, c) * Step * (c.Broken || c.Lost ? 1.5 : 1) * Math.Clamp(.75 + c.Men / 400, .75, 1), way = Angle(c.At, p);
        var foe = c.Fights ? on.Where(e => e.Side != c.Side && e.Fights).OrderBy(e => e.At.To(c.At)).FirstOrDefault() : null; double near = foe == null ? 999 : foe.At.To(c.At);
        if (foe != null && near < Contact && Math.Abs(Turn(Angle(c.At, foe.At) - way)) < 1.2)   // nobody walks through an enemy
        {
            var end = c.Path[^1]; if (c.Target != null || end.To(foe.At) < 14) { c.Still += Step; Aim(b, c); return; }
            // told to go somewhere else, they edge round them, with a side open to their fire all the while
            double at = Angle(c.At, foe.At), slip = at + (Turn(way - at) >= 0 ? 1.75 : -1.75), sx = c.X + Math.Cos(slip) * go * .5, sy = c.Y + Math.Sin(slip) * go * .5; if (!b.Field.Open(sx, sy)) { slip = at + Math.PI; sx = c.X + Math.Cos(slip) * go * .5; sy = c.Y + Math.Sin(slip) * go * .5; }
            c.Moving = true; c.Still = 0; if (b.Field.Open(sx, sy)) { c.X = sx; c.Y = sy; if (!b.Field.Clear(c.At, p)) c.Path = b.Field.Way(c.At, end); } Face(c, slip, 1.2); return;
        }
        bool back = foe != null && near < 55 && Math.Abs(Turn(Angle(c.At, foe.At) - way)) > 1.9 && c.Kind != Guns; if (back) go *= .6;                    // giving ground with their faces to the enemy
        double want = back ? Angle(c.At, foe!.At) : way; Face(c, want, back ? 2.2 : 3.4); c.Moving = true; c.Still = 0;
        if (left <= go) { c.X = p.X; c.Y = p.Y; c.Path.RemoveAt(0); } else { c.X += Math.Cos(way) * go; c.Y += Math.Sin(way) * go; }
        if (c.Lost && c.Path.Count == 0) c.Off = true;
    }
    private static void Face(GroundCompany c, double want, double rate) { double d = Turn(want - c.Face), m = rate * Step; c.Face = Turn(c.Face + Math.Clamp(d, -m, m)); }
    private static void Aim(GroundBattle b, GroundCompany c) { if (c.Fights && c.Firing != null && b.Of(c.Firing) is { Off: false } t) Face(c, Angle(c.At, t.At), c.Kind == Assault ? 1.5 : c.Kind == Guns ? .6 : 1.0); }
    private static void Apart(GroundBattle b, GroundCompany c, List<GroundCompany> on)
    {
        foreach (var o in on)
        {
            if (o == c || o.Broken || o.Lost || c.Lost) continue; double d = c.At.To(o.At), room = c.Side == o.Side ? 11 : 7; if (d >= room) continue; if (c.Side != o.Side && c.Broken) continue;
            double a = d < .05 ? c.Id[^1] : Angle(o.At, c.At), push = (room - d) * (c.Moving ? .04 : .09); double x = c.X + Math.Cos(a) * push, y = c.Y + Math.Sin(a) * push; if (b.Field.Open(x, y)) { c.X = x; c.Y = y; }
        }
    }

    private static void Shoot(GroundBattle b, GroundCompany c, List<GroundCompany> on, IRng rng, int beat, Action<GroundCompany, double, double, string> hurt)
    {
        c.Reload = Math.Max(0, c.Reload - Step); double range = Of(c.Kind).Range; var t = c.Firing == null ? null : b.Of(c.Firing); bool Good(GroundCompany? e, double r) => e is { Off: false, Lost: false } && e.Men >= 1 && c.At.To(e.At) <= r && b.Field.Sees(c.At, e.At);
        if ((beat + on.IndexOf(c)) % 5 == 0 || t == null)
        {
            if (!Good(t, range)) t = null; if (c.Target != null && b.Of(c.Target) is { } told && Good(told, range)) t = told;
            else
            {
                // they shoot at what is nearest and still standing, and do not leave one they are at for another a step nearer
                var best = on.Where(e => e.Side != c.Side && Good(e, range)).OrderBy(e => c.At.To(e.At) + (e.Broken ? 25 : 0) - (e == t ? 9 : 0)).FirstOrDefault(); t = best;
            }
            c.Firing = t?.Id;
        }
        if (t == null || t.Off) return;
        if (c.Kind == Guns && c.At.To(t.At) > 30)
        {
            if (c.Moving || c.Still < 4 || c.Reload > 0 || Math.Abs(Turn(Angle(c.At, t.At) - c.Face)) > .35) return; double d = c.At.To(t.At), fly = .5 + d / 90, off = 1.5 + d * .035 + (t.Moving ? 4 : 0); c.Reload = 5.2 + rng.NextDouble();
            double a = rng.NextDouble() * 6.283, r = Math.Sqrt(rng.NextDouble()) * off; b.Shells.Add(new GroundShell { Side = c.Side, From = c.Id, X0 = c.X, Y0 = c.Y, X = t.X + Math.Cos(a) * r, Y = t.Y + Math.Sin(a) * r, Fired = b.Time, Lands = b.Time + fly }); return;
        }
        if (Math.Abs(Turn(Angle(c.At, t.At) - c.Face)) > (c.Moving ? 1.3 : .9)) return;
        double men = Fire(b, c, t) * Step * (.6 + .8 * rng.NextDouble()); if (men > 0) hurt(t, Math.Min(men, t.Men), Bared(t, c.At), c.Id);
    }

    private static void Bear(GroundBattle b, GroundCompany c, (double Men, double Side, string By) h)
    {
        var s = b.Sides[c.Side]; c.Calm += Step; double was = c.Flanked; c.Flanked = Math.Max(0, c.Flanked - Step * .12);
        if (h.Men > 0)
        {
            c.Calm = 0; double before = c.Men; c.Men = Math.Max(0, c.Men - h.Men); double flank = h.Side / h.Men; c.Flanked = Math.Min(1, c.Flanked + flank * Step * .5); if (was < .8 && c.Flanked >= .8 && !c.Broken && !b.Events.Any(e => e.What == "flank" && e.Company == c.Id && e.Time > b.Time - 45)) b.Events.Add(new(b.Time, "flank", c.Side, c.Id, h.By ?? "", c.X, c.Y));
            c.Spirit -= h.Men * 1.55 * (1 + flank * .9) * (Led(b, c) ? .82 : 1) * (1.12 - s.Tactics * .024) * (1 - c.Grade * GradeBear) * s.Heart * (!c.Moving && b.Field.Cover(c.X, c.Y) >= .2 ? .8 : 1);   // men bear more behind something
            s.Will -= (before - c.Men) * WillMan;
        }
        else if (c.Calm > 3) c.Spirit = Math.Min(25 + c.Men * .75, c.Spirit + Step * (Led(b, c) ? 3.4 : 2) * (c.Moving ? .6 : 1));
        if (!c.Broken && !c.Lost && (c.Spirit <= 0 || c.Men < 12))
        {
            c.Broken = true; c.Breaks++; c.Spirit = 0; c.Target = null; c.Firing = null; c.Path = b.Field.Way(c.At, Home(b, c.Side)); s.Will -= WillBreak; var by = h.By != null ? b.Of(h.By) : null; if (by != null && c.Breaks == 1) by.Won++;
            if (c.Men < 28 || c.Breaks > 2) { c.Lost = true; s.Will -= WillLost; b.Events.Add(new(b.Time, "lost", c.Side, c.Id, h.By ?? "", c.X, c.Y)); } else b.Events.Add(new(b.Time, "broke", c.Side, c.Id, h.By ?? "", c.X, c.Y));
            foreach (var o in b.Companies.Where(o => o.Side == c.Side && o != c && o.Fights && o.At.To(c.At) < 34)) o.Spirit -= 9;   // those who see them go
            foreach (var o in b.Companies.Where(o => o.Side != c.Side && o.Fights && o.At.To(c.At) < 50)) o.Spirit = Math.Min(100, o.Spirit + 8);
        }
        else if (c.Broken && !c.Lost)
        {
            if (c.Men < 12) { c.Lost = true; s.Will -= WillLost; b.Events.Add(new(b.Time, "lost", c.Side, c.Id, h.By ?? "", c.X, c.Y)); }
            else if (c.Spirit >= 42) { c.Broken = false; c.Path.Clear(); c.Still = 0; b.Events.Add(new(b.Time, "rally", c.Side, c.Id, "", c.X, c.Y)); }
        }
        if (c.Men < 1 && !c.Off) { if (!c.Lost) { c.Lost = true; s.Will -= WillLost; b.Events.Add(new(b.Time, "lost", c.Side, c.Id, h.By ?? "", c.X, c.Y)); } c.Off = true; }
    }

    private static void Lead(GroundBattle b, int side, List<GroundCompany> on, IRng rng)
    {
        var s = b.Sides[side]; if (s.Fallen) return; var at = new GroundPoint(s.X, s.Y);
        if (s.Path.Count > 0) { var p = s.Path[0]; double go = 9.5 * Step, d = at.To(p), a = Angle(at, p); if (d <= go) { s.X = p.X; s.Y = p.Y; s.Path.RemoveAt(0); } else { s.X += Math.Cos(a) * go; s.Y += Math.Sin(a) * go; } }
        double foe = on.Where(c => c.Side != side && c.Fights).Select(c => c.At.To(at)).DefaultIfEmpty(999).Min(), friend = on.Where(c => c.Side == side && c.Fights).Select(c => c.At.To(at)).DefaultIfEmpty(999).Min();
        if (foe < 24 && (s.Path.Count == 0 || foe < 16 && friend > 12) && on.Where(c => c.Side == side && c.Fights).OrderBy(c => c.At.To(at)).FirstOrDefault() is { } safe)   // nobody has to tell them that
        {
            var x = on.Where(c => c.Side != side && c.Fights).OrderBy(c => c.At.To(at)).First(); double a = Angle(x.At, safe.At); s.Path = b.Field.Way(at, b.Field.Near(safe.X + Math.Cos(a) * 18, safe.Y + Math.Sin(a) * 18));
        }
        if (foe < 8 && friend > 18 && rng.NextDouble() < Step * .3) { Fall(b, side, "taken"); return; }
        if (foe < 26 && rng.NextDouble() < Step * (foe < 13 ? .012 : .003)) Struck(b, side, rng);
    }
    private static void Struck(GroundBattle b, int side, IRng rng) => Fall(b, side, rng.NextDouble() < .45 ? "killed" : "hit");
    /// <summary>One captain met the other between the lines, and lost: the whole field saw it (GroundDuel).</summary>
    public static void Met(GroundBattle b, int side, string fate, double will) { if (b.Sides[side].Fallen) return; b.Sides[side].Will -= will; Fall(b, side, fate); }
    private static void Fall(GroundBattle b, int side, string fate)
    {
        var s = b.Sides[side]; if (s.Fallen) return; s.Fallen = true; s.Fate = fate; s.Will -= WillCaptain; s.Path.Clear(); b.Events.Add(new(b.Time, "captain", side, X: s.X, Y: s.Y));
        foreach (var c in b.Companies.Where(c => c.Side == side && c.Fights && c.At.To(new(s.X, s.Y)) < 60)) c.Spirit -= 14;
    }

    private static void End(GroundBattle b)
    {
        bool at = b.Companies.Any(c => c.Side == 0 && c.Fights && c.At.To(GroundField.Gate) < GroundField.GateNear), held = b.Companies.Any(c => c.Side == 1 && c.Fights && c.At.To(GroundField.Gate) < 34);
        double was = b.AtGate; b.AtGate = at && !held ? b.AtGate + Step : Math.Max(0, b.AtGate - Step * 2); if (was == 0 && b.AtGate > 0) b.Events.Add(new(b.Time, "gate", 0)); if (was > 0 && b.AtGate == 0) b.Events.Add(new(b.Time, "off", 1));
        for (int s = 0; s < 2; s++) if (b.Companies.All(c => c.Side != s || c.Lost)) b.Sides[s].Will = 0; foreach (var s in b.Sides) s.Will = Math.Max(0, s.Will);
        if (b.AtGate >= GateTime) { b.Winner = 0; b.Ended = "citadel"; }
        else if (b.Sides[0].Will <= 0 || b.Sides[1].Will <= 0) { b.Winner = b.Sides[0].Will > b.Sides[1].Will ? 0 : 1; b.Ended = "will"; }
        else if (b.Time >= Dark) { b.Winner = 1; b.Ended = "dark"; }
    }

    // --- drawing up -----------------------------------------------------------------------------------------------------------------------
    /// <summary>Two armies drawn up: the attacker where its transports came down, the defender where its captain thinks best.</summary>
    public static GroundBattle Draw(string id, ulong seed, GroundField field, IReadOnlyList<string> attackers, IReadOnlyList<string> defenders, GroundSide attacker, GroundSide defender)
    {
        var b = new GroundBattle { Id = id, Seed = seed, Kind = field.Kind, Field = field, Sides = new[] { attacker, defender }, Player = -1 };
        for (int i = 0; i < attackers.Count; i++)
        {
            int row = attackers[i] == Guns ? 1 : 0, n = attackers.Count(k => k == Guns == (row == 1)), no = attackers.Take(i).Count(k => k == Guns == (row == 1)); var p = field.Near(field.Land + (no - (n - 1) / 2.0) * (row == 1 ? 24 : 17), row == 1 ? -74 : -58);
            b.Companies.Add(new GroundCompany { Id = "a" + i, Kind = attackers[i], Side = 0, X = p.X, Y = p.Y, Face = Math.PI / 2 });
        }
        attacker.X = field.Land + 6; attacker.Y = -68;
        for (int i = 0; i < defenders.Count; i++) b.Companies.Add(new GroundCompany { Id = "d" + i, Kind = defenders[i], Side = 1, Face = -Math.PI / 2, Still = 20 });
        GroundCommand.Post(b); var c = field.Near(6, 78); defender.X = c.X; defender.Y = c.Y; return b;
    }
}
