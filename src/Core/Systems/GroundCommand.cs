using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The captain who is not the player. They see what the player sees and give the orders the player can give, every few seconds: the better their tactics, the sooner they see a
/// thing and the better the ground they choose. An attacker picks a way in, sets the guns where they can see it, pins the front with a few and goes round with the rest. A defender stands behind
/// what there is, sends help where it is wanted, and strikes at a flank that is offered.</summary>
public static class GroundCommand
{
    private const string Assault = GroundSystem.Assault, Guns = GroundSystem.Guns;
    private static double Power(GroundCompany c) => c.Men / 100 * (.45 + c.Spirit / 180) * (c.Kind == Assault ? 1.2 : c.Kind == Guns ? .7 : 1);
    private static GroundPoint Off(GroundPoint p, double a, double d) => new(p.X + Math.Cos(a) * d, p.Y + Math.Sin(a) * d);

    public static void Think(GroundBattle b, int side)
    {
        var s = b.Sides[side]; var m = s.Mind ??= new GroundIntent(); if (b.Time < m.Next) return; int skill = s.Fallen ? 0 : s.Tactics;
        var rng = new SplitMix64Rng(b.Seed ^ (ulong)Math.Round(b.Time * 10) * 7919UL ^ (ulong)(side + 1) * 0x9E3779B97F4A7C15UL); m.Next = b.Time + 4.4 - skill * .28 + rng.NextDouble();
        var us = b.Companies.Where(c => c.Side == side && c.Fights).ToList(); var foes = b.Companies.Where(c => c.Side != side && c.Fights).ToList(); if (us.Count == 0) return;
        foreach (var c in us) Mend(b, c, foes, m, skill, rng);
        var fit = us.Where(c => !m.Resting.Contains(c.Id)).ToList(); if (side == 0) Attack(b, m, fit, foes, skill, rng); else Defend(b, m, fit, foes, skill, rng);
        if (!s.Fallen) Follow(b, side, us, foes); if (s.SkyStrike) Strike(b, side, us, foes, skill, rng);
    }

    /// <summary>A company nearly done is taken out of it before it runs, if its captain has the wit to see it, and comes back when it has its breath.</summary>
    private static void Mend(GroundBattle b, GroundCompany c, List<GroundCompany> foes, GroundIntent m, int skill, IRng rng)
    {
        if (m.Resting.Contains(c.Id)) { if (c.Spirit > 40 + c.Men * .42 || c.Spirit > 78) m.Resting.Remove(c.Id); else if (c.Path.Count == 0 && c.Calm < 2) Back(b, c, foes); return; }
        if (c.Spirit < 30 && c.Calm < 3 && c.Kind != Guns && rng.NextDouble() < .25 + skill * .07) { m.Resting.Add(c.Id); Back(b, c, foes); }
    }
    private static void Back(GroundBattle b, GroundCompany c, List<GroundCompany> foes)
    {
        var near = foes.OrderBy(f => f.At.To(c.At)).FirstOrDefault(); double away = near == null ? 0 : Math.Atan2(c.Y - near.Y, c.X - near.X); var home = GroundSystem.Home(b, c.Side); double toHome = Math.Atan2(home.Y - c.Y, home.X - c.X); GroundPoint best = home; double top = double.MinValue;
        for (int i = -3; i <= 3; i++) foreach (double d in new[] { 30.0, 48 })
        {
            var p = Off(c.At, away + i * .45, d); if (!b.Field.Open(p.X, p.Y)) continue; double seen = foes.Count(f => f.At.To(p) < 55 && b.Field.Sees(f.At, p)), v = -seen * 3 + b.Field.Cover(p.X, p.Y) * 2 + Math.Cos(away + i * .45 - toHome) * 1.2; if (v > top) { top = v; best = p; }
        }
        GroundSystem.March(b, new[] { c.Id }, new[] { best });
    }

    /// <summary>Ground from which to shoot at an enemy: sheltered, off its front, and not under the eyes of its friends.</summary>
    private static GroundPoint? Spot(GroundBattle b, GroundCompany c, GroundCompany t, List<GroundCompany> foes, List<GroundCompany> us, int skill, IRng rng)
    {
        double want = c.Kind == Assault ? 12 : 32; GroundPoint? best = null; double top = double.MinValue; int n = 8 + skill;
        for (int i = 0; i < n; i++)
        {
            double a = Math.Atan2(c.Y - t.Y, c.X - t.X) + (i == 0 ? 0 : (rng.NextDouble() - .5) * (2.2 + skill * .3)); var p = Off(t.At, a, want * (.85 + .3 * rng.NextDouble())); if (!b.Field.Open(p.X, p.Y) || !b.Field.Sees(p, t.At)) continue;
            double v = b.Field.Cover(p.X, p.Y) * (c.Kind == Assault ? .8 : 2.4) + (GroundSystem.Bared(t, p) - 1) * (1 + skill * .16) - c.At.To(p) / 70 - foes.Where(f => f != t).Sum(f => { double d = f.At.To(p); return d < 44 && b.Field.Sees(f.At, p) ? .55 : 0; }) - us.Count(u => u != c && (u.Path.Count > 0 ? u.Path[^1] : u.At).To(p) < 13) * 1.3 + rng.NextDouble() * (.9 - skill * .06);
            if (v > top) { top = v; best = p; }
        }
        return best;
    }
    private static void Engage(GroundBattle b, GroundCompany c, GroundCompany t, List<GroundCompany> foes, List<GroundCompany> us, int skill, IRng rng)
    {
        double d = c.At.To(t.At), range = GroundSystem.Of(c.Kind).Range; bool on = d < range * .85 && b.Field.Sees(c.At, t.At);
        if (on && c.Kind != Assault) { if (c.Path.Count > 0) GroundSystem.Halt(b, new[] { c.Id }); return; }
        if (c.Kind == Assault && d < 24 && b.Field.Sees(c.At, t.At)) { GroundSystem.Charge(b, new[] { c.Id }, t.Id); return; }
        if (c.Path.Count > 0 && c.Path[^1].To(t.At) < range && c.Target == null) return;   // on the way already
        if (Spot(b, c, t, foes, us, skill, rng) is { } p) GroundSystem.March(b, new[] { c.Id }, new[] { p }); else GroundSystem.Charge(b, new[] { c.Id }, t.Id);
    }

    private static void Attack(GroundBattle b, GroundIntent m, List<GroundCompany> us, List<GroundCompany> foes, int skill, IRng rng)
    {
        if (m.Stage == default)
        {
            // which way in: where the fewest are, as this captain judges it
            double top = double.MinValue; foreach (double x in new[] { -112.0, -66, -20, 26, 70, 114 })
            {
                double v = -foes.Sum(f => Power(f) * Math.Exp(-Math.Pow((f.X - x) / 38, 2))) * (.4 + skill * .12) - Math.Abs(x - b.Field.Land) / 160 + rng.NextDouble() * 1.7; if (v <= top) continue;
                double front = foes.Where(f => Math.Abs(f.X - x) < 45).Select(f => f.Y).DefaultIfEmpty(60).Min(); top = v; m.Stage = b.Field.Near(x, Math.Clamp(front - 62, -50, 10));
            }
            var fight = us.Where(c => c.Kind != Guns).OrderByDescending(c => c.Kind == Assault).ThenBy(c => c.At.To(m.Stage)).ToList(); m.Gone = rng.NextDouble() < .6; foreach (var c in fight.Take(Math.Max(2, (int)Math.Ceiling(fight.Count * (m.Gone ? 1 : .66))))) m.Main.Add(c.Id);   // some gather first, and some go straight in with everybody
        }
        var main = us.Where(c => m.Main.Contains(c.Id)).ToList(); var rest = us.Where(c => !m.Main.Contains(c.Id) && c.Kind != Guns).ToList();
        foreach (var g in us.Where(c => c.Kind == Guns)) Lay(b, g, m, foes, us, rng);
        // they have come out to meet us: nobody marches on past them to where they were
        var near = foes.Where(f => f.Kind != Guns && us.Any(u => u.At.To(f.At) < 62)).ToList(); bool out_ = near.Sum(Power) > foes.Sum(Power) * .4 && near.Average(f => f.Y) < 22; if (out_) m.Gone = true;
        if (!m.Gone)
        {
            if (main.Count == 0 || main.Count(c => c.At.To(m.Stage) < 40) >= main.Count * .7 || b.Time > 36 + rng.NextDouble() * 14) m.Gone = true;
            else { var late = main.Where(c => c.Path.Count == 0 && c.At.To(m.Stage) > 30).ToList(); if (late.Count > 0) GroundSystem.March(b, late.Select(c => c.Id).ToList(), new[] { m.Stage }); }
        }
        var line = foes.Where(f => f.Kind != Guns).ToList();
        foreach (var c in rest)   // these keep the front busy, and go in when the rest are in
        {
            var t = (line.Count > 0 ? line : foes).OrderBy(f => f.At.To(c.At)).FirstOrDefault(); if (t == null) { GroundSystem.March(b, new[] { c.Id }, new[] { GroundField.Gate }); continue; }
            if (m.Gone) { Engage(b, c, t, foes, us, skill, rng); continue; }
            // until then they show themselves, just out of reach
            double d = c.At.To(t.At); if (d < 54 && c.Path.Count > 0) GroundSystem.Halt(b, new[] { c.Id }); else if (d > 66 && c.Path.Count == 0) { double a = Math.Atan2(c.Y - t.Y, c.X - t.X); var p = b.Field.Near(t.X + Math.Cos(a) * 58, t.Y + Math.Sin(a) * 58); GroundSystem.March(b, new[] { c.Id }, new[] { p }); }
        }
        if (!m.Gone) return;
        double left = GroundSystem.Dark - b.Time; var mid = main.Count > 0 ? new GroundPoint(main.Average(c => c.X), main.Average(c => c.Y)) : m.Stage;
        double Prize(GroundCompany f, GroundPoint from) => -from.To(f.At) / 34 - Power(f) * 1.1 + (f.Kind == Guns ? .5 : 0) - f.At.To(GroundField.Gate) / 130 - b.Field.Cover(f.X, f.Y) * 1.2 + (GroundSystem.Bared(f, from) - 1);
        if (out_)
        {
            foreach (var c in main)
            {
                var t = near.OrderBy(f => f.At.To(c.At) + Power(f) * 14 - (f.Firing != null && f.Firing != c.Id ? 8 : 0)).First();
                if (c.Kind == Assault && c.At.To(t.At) > 30 && t.Calm > 3) { if (c.Path.Count > 0) GroundSystem.Halt(b, new[] { c.Id }); continue; }   // let them come
                if (c.At.To(t.At) < 60 && c.Kind != Assault && b.Field.Sees(c.At, t.At)) { if (c.Path.Count > 0) GroundSystem.Halt(b, new[] { c.Id }); } else Engage(b, c, t, foes, us, skill, rng);
            }
            return;
        }
        var mark = foes.OrderByDescending(f => Prize(f, mid)).FirstOrDefault(); bool open = !foes.Any(f => f.At.To(GroundField.Gate) < 48);
        foreach (var c in main)
        {
            if (c.Kind != Guns && (mark == null || open || left < 70 && c.At.To(GroundField.Gate) < 90)) { if (c.Path.Count == 0 || c.Path[^1].To(GroundField.Gate) > 12) GroundSystem.March(b, new[] { c.Id }, new[] { GroundField.Gate }); continue; }
            var t = foes.OrderByDescending(f => Prize(f, c.At) + (f == mark ? 1.4 : 0)).First();
            // the assault companies wait until somebody has the enemy's attention
            if (c.Kind == Assault && skill > 2 && t.Calm > 3 && c.At.To(t.At) > 40 && c.At.To(t.At) < 75 && c.Calm > 3 && main.Any(o => o.Kind == GroundSystem.Line)) { if (c.Path.Count > 0 && c.Path[^1].To(t.At) < 40) GroundSystem.Halt(b, new[] { c.Id }); continue; }
            Engage(b, c, t, foes, us, skill, rng);
        }
    }

    /// <summary>Guns go where they can see the most of the enemy and be reached by the fewest, and stay there while there is anything to fire on.</summary>
    private static void Lay(GroundBattle b, GroundCompany g, GroundIntent m, List<GroundCompany> foes, List<GroundCompany> us, IRng rng)
    {
        if (foes.Count == 0 || g.Path.Count > 0) return; double close = foes.Min(f => f.At.To(g.At)); int see = foes.Count(f => f.At.To(g.At) < 118 && b.Field.Sees(g.At, f.At)); if (see > 0 && close > 38 || g.Still < 12 && close > 38) return;
        GroundPoint? best = null; double top = double.MinValue; int up = g.Side == 0 ? 1 : -1;
        for (int i = 0; i < 14; i++)
        {
            var p = new GroundPoint(g.X + (rng.NextDouble() - .5) * 110, g.Y + up * (rng.NextDouble() * 60 - 18)); if (!b.Field.Open(p.X, p.Y)) continue; double d = foes.Min(f => f.At.To(p)); if (d < 46) continue;
            double v = foes.Count(f => f.At.To(p) < 112 && b.Field.Sees(p, f.At)) - g.At.To(p) / 60 + b.Field.Cover(p.X, p.Y) - (us.Any(u => u != g && u.At.To(p) < 14) ? 1 : 0); if (v > top) { top = v; best = p; }
        }
        if (best is { } q) GroundSystem.March(b, new[] { g.Id }, new[] { q });
    }

    private static void Defend(GroundBattle b, GroundIntent m, List<GroundCompany> us, List<GroundCompany> foes, int skill, IRng rng)
    {
        if (m.Station.Count == 0) foreach (var c in b.Companies.Where(c => c.Side == 1)) m.Station[c.Id] = c.At;
        foreach (var g in us.Where(c => c.Kind == Guns)) Lay(b, g, m, foes, us, rng); var free = us.Where(c => c.Kind != Guns).ToList(); if (foes.Count == 0) return;
        bool Busy(GroundCompany c) => c.Calm < 4 || c.Firing != null; double Near(GroundPoint p, IEnumerable<GroundCompany> L, double r) => L.Where(c => c.At.To(p) < r).Sum(Power);
        // the gate before everything
        var threat = foes.Where(f => f.At.To(GroundField.Gate) < 62).OrderBy(f => f.At.To(GroundField.Gate)).FirstOrDefault();
        if (threat != null && Near(GroundField.Gate, us, 48) < Near(GroundField.Gate, foes, 62) * 1.15)
            foreach (var c in free.Where(c => c.At.To(GroundField.Gate) > 30 && c.Target == null).OrderBy(c => c.At.To(GroundField.Gate)).Take(2)) { if (c.At.To(threat.At) < 40 && b.Field.Sees(c.At, threat.At)) continue; GroundSystem.March(b, new[] { c.Id }, new[] { new GroundPoint((rng.NextDouble() - .5) * 26, 80) }); }
        // nor does anybody go so far from it that an enemy could be there first
        var first = foes.OrderBy(f => f.At.To(GroundField.Gate)).First(); double race = first.At.To(GroundField.Gate); bool kept = us.Any(c => c.At.To(GroundField.Gate) < Math.Max(30, race * .8 - 8)); string? goes = null;
        if (!kept && race < 120 && free.OrderBy(c => c.At.To(GroundField.Gate)).FirstOrDefault() is { } back) { goes = back.Id; if (back.Path.Count == 0 || back.Path[^1].To(GroundField.Gate) > 24) GroundSystem.March(b, new[] { back.Id }, new[] { new GroundPoint((rng.NextDouble() - .5) * 22, 80) }); }
        foreach (var c in free.Where(c => c.Id != goes))
        {
            var close = foes.OrderBy(f => f.At.To(c.At)).First(); double d = close.At.To(c.At);
            // a flank offered, an enemy alone, one that is nearly done: the assault companies do not wait to be asked, nor does anybody the better led they are
            var chance = foes.Where(f => f.At.To(c.At) < (c.Kind == Assault ? 95 : 58) && f.Y > -40).Select(f => (F: f, V: (GroundSystem.Bared(f, c.At) - 1) * 1.6 + (f.Firing != null && f.Firing != c.Id ? .5 : 0) + (1 - f.Spirit / 100) - Near(f.At, foes, 36) * .75 + Near(f.At, us, 60) * .35 - f.At.To(c.At) / 110)).OrderByDescending(x => x.V).FirstOrDefault();
            if (chance.F != null && chance.V > (c.Kind == Assault ? .15 : .75) - skill * .02 && (c.Kind == Assault || !Busy(c))) { Engage(b, c, chance.F, foes, us, skill, rng); continue; }
            if (Busy(c)) { if (d < 24 && c.Kind != Assault && Near(c.At, foes, 40) > Near(c.At, us, 30) * 1.7 && c.Spirit < 60 && rng.NextDouble() < .1 + skill * .05) Back(b, c, foes); continue; }
            // where is it going worst, and could this one be there in time
            var need = us.Where(u => u != c && u.Calm < 3 && u.At.To(c.At) < 110).Select(u => (U: u, V: Near(u.At, foes, 52) - Near(u.At, us, 34) - u.At.To(c.At) / 120)).OrderByDescending(x => x.V).FirstOrDefault();
            if (need.U != null && need.V > .25 - skill * .03 && c.Path.Count == 0) { var t = foes.OrderBy(f => f.At.To(need.U.At)).First(); Engage(b, c, t, foes, us, skill, rng); continue; }
            if (c.Path.Count == 0 && m.Station.TryGetValue(c.Id, out var home) && c.At.To(home) > 24 && d > 70) { GroundSystem.March(b, new[] { c.Id }, new[] { home }); continue; }
            // they are coming another way: shift across to meet them
            if (c.Path.Count == 0 && d > 62) { double w = foes.Sum(Power), x = foes.Sum(f => f.X * Power(f)) / Math.Max(.1, w); if (Math.Abs(x - c.X) > 62 && rng.NextDouble() < .12 + skill * .03) { var p = b.Field.Near(c.X + Math.Sign(x - c.X) * 34, c.Y); if (us.All(u => u == c || u.At.To(p) > 18)) { m.Station[c.Id] = p; GroundSystem.March(b, new[] { c.Id }, new[] { p }); } } }
        }
    }

    private static void Follow(GroundBattle b, int side, List<GroundCompany> us, List<GroundCompany> foes)
    {
        var s = b.Sides[side]; var at = new GroundPoint(s.X, s.Y); var hot = us.Where(c => c.Kind != Guns && (c.Calm < 5 || c.Path.Count > 0)).ToList(); if (hot.Count == 0) hot = us;
        // behind the company that matters most, not between two of them
        var c0 = hot.OrderByDescending(c => hot.Where(o => o.At.To(c.At) < 36).Sum(Power) + (c.Calm < 5 ? .5 : 0) - at.To(c.At) / 160).First(); var foe = foes.OrderBy(f => f.At.To(c0.At)).FirstOrDefault(); double a = foe == null ? (side == 0 ? -Math.PI / 2 : Math.PI / 2) : Math.Atan2(c0.Y - foe.Y, c0.X - foe.X); var p = b.Field.Near(c0.X + Math.Cos(a) * 20, c0.Y + Math.Sin(a) * 20);
        if (at.To(p) > 12) GroundSystem.Ride(b, side, new[] { p });
    }
    private static void Strike(GroundBattle b, int side, List<GroundCompany> us, List<GroundCompany> foes, int skill, IRng rng)
    {
        if (b.Time < 35) return; var best = foes.Where(f => f.Still > 3 && us.All(u => u.At.To(f.At) > 26)).Select(f => (F: f, V: foes.Where(o => o.At.To(f.At) < 17).Sum(Power))).OrderByDescending(x => x.V).FirstOrDefault();
        if (best.F != null && (best.V > 1.25 || b.Time > 150) && rng.NextDouble() < .3 + skill * .05) GroundSystem.Sky(b, side, best.F.X, best.F.Y);
    }

    /// <summary>Where the defender stands to begin with: behind what shelter there is, in an arc before the gate, able to see out; the guns behind, the assault companies in hand.</summary>
    public static void Post(GroundBattle b)
    {
        var rng = new SplitMix64Rng(b.Seed * 31 + 7); int skill = b.Sides[1].Tactics; var set = new List<GroundPoint>(); var land = new GroundPoint(b.Field.Land, -60); int n = b.Companies.Count(c => c.Side == 1 && c.Kind == GroundSystem.Line), k = 0;
        foreach (var c in b.Companies.Where(c => c.Side == 1).OrderBy(c => c.Kind == GroundSystem.Line ? 0 : c.Kind == Guns ? 1 : 2))
        {
            double lane = c.Kind == GroundSystem.Line ? ((k++ + .5) / n - .5) * 210 : (rng.NextDouble() - .5) * 110; GroundPoint best = b.Field.Near(lane, 50); double top = double.MinValue;
            for (int i = 0; i < 40 + skill * 6; i++)
            {
                var p = c.Kind == Assault ? new GroundPoint((rng.NextDouble() - .5) * 120, 52 + rng.NextDouble() * 30) : c.Kind == Guns ? new GroundPoint((rng.NextDouble() - .5) * 150, 46 + rng.NextDouble() * 38) : new GroundPoint(lane + (rng.NextDouble() - .5) * 62, -4 + rng.NextDouble() * 62);
                if (!b.Field.Open(p.X, p.Y) || set.Any(q => q.To(p) < 21)) continue; int see = 0; for (int a = -4; a <= 4; a++) for (int r = 1; r <= 3; r++) if (b.Field.Sees(p, Off(p, -Math.PI / 2 + a * .2, r * (c.Kind == Guns ? 30 : 15)))) see++;
                double v = b.Field.Cover(p.X, p.Y) * (c.Kind == Assault ? .5 : 3) + see / 27.0 * (c.Kind == Guns ? 3.5 : 1.6) + rng.NextDouble() * .5; if (v > top) { top = v; best = p; }
            }
            c.X = best.X; c.Y = best.Y; set.Add(best); double f = Math.Atan2(land.Y - c.Y, land.X - c.X); c.Face = f;
        }
    }
}
