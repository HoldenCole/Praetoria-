using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The commander who is not the player, and the captains of a friend's ships. They see what the player sees and give the orders the player can give, every few seconds; the better their
/// tactics, the sooner they see a thing, the more of them go for one ship at a time, and the more they think of sterns, of screens, and of ships worth saving.</summary>
public static class SkyCommand
{
    public static void Think(SkyFight b, int side)
    {
        var s = b.Sides[side]; var m = s.Mind ??= new SkyMind(); if (b.Time < m.Next || s.Off >= 0) return; bool all = b.Player != side; int skill = s.Tactics;
        var rng = new SplitMix64Rng(b.Seed ^ (ulong)Math.Round(b.Time * 10) * 7919UL ^ (ulong)(side + 1) * 0x9E3779B97F4A7C15UL); m.Next = b.Time + 3.8 - skill * .22 + rng.NextDouble();
        var us = b.Ships.Where(x => x.Side == side && x.Fights && x.Held == null && !x.Home && (all || x.Friend)).ToList(); var foes = b.Ships.Where(x => x.Side != side && x.Fights).ToList(); if (us.Count == 0 || foes.Count == 0) return;
        var on = new Dictionary<string, double>(); foreach (var x in b.Ships.Where(x => x.Side == side && x.Fights && x.Target != null)) on[x.Target!] = on.GetValueOrDefault(x.Target!) + x.Worth;
        bool lured = s.Lured > b.Time; if (all && b.Time < 1.5) Open(b, side, us, foes, m, skill, rng);
        foreach (var x in us)
        {
            if (!lured && all && x.Hull < .1 + skill * .022 && x.Calm < 4 && !(x.Id == s.Flag && s.Bold) && us.Count > 1 && rng.NextDouble() < .16 + skill * .05) { SkySystem.Leave(b, new[] { x.Id }); continue; }   // a ship worth saving is sent home
            if (m.Round.Contains(x.Id)) { if (x.Path.Count == 0 || foes.Min(f => f.At.To(x.At)) < 34) m.Round.Remove(x.Id); else continue; }
            var t = b.Of(x.Target); bool keep = t is { Fights: true } && (t.Hull < .4 || rng.NextDouble() < .55); if (keep && !lured && !x.Board) { if (all) Try(b, x, t!, s, foes, rng, skill); continue; } if (x.Board && t is { Fights: true }) continue;
            var k = SkySystem.Of(x.Class); SkyShip? best = null; double top = double.MinValue;
            foreach (var f in foes)
            {
                double d = x.At.To(f.At), v = -d / (lured ? 26 : 62) + (rng.NextDouble() - .5) * (1.5 - skill * .12); if (!lured)
                {
                    v += (1 - f.Hull) * (.5 + skill * .1) + (SkySystem.Bared(f, x.At) - 1) * skill * .1; double load = on.GetValueOrDefault(f.Id) / Math.Max(.5, f.Worth); v += load < .1 ? 0 : load < 2.4 ? .1 * skill * .8 : -1.1;   // together, and not all at one
                    var o = SkySystem.Of(f.Class); if (!k.Broad) v += f.Class == "carrier" ? .7 : o.Broad ? (d < 90 ? .1 : -.2) : .45; else v += o.Broad ? .35 : f.Hull < .4 ? .1 : -.15; if (f.Id == b.Sides[1 - side].Flag) v += .2 + (s.Bold ? .25 : 0);
                }
                if (v > top) { top = v; best = f; }
            }
            if (best == null) continue; if (all && side == 1 && b.Time < 40 && !lured && !s.Bold && k.Broad && best.At.To(x.At) > 125) continue;   // whoever holds lets them come
            SkySystem.Go(b, new[] { x.Id }, best.Id); on[best.Id] = on.GetValueOrDefault(best.Id) + x.Worth; if (all && !lured) Try(b, x, best, s, foes, rng, skill);
        }
    }

    /// <summary>How it begins: a commander with some wit sends the quick ships round one end of the other line.</summary>
    private static void Open(SkyFight b, int side, List<SkyShip> us, List<SkyShip> foes, SkyMind m, int skill, IRng rng)
    {
        var quick = us.Where(x => !SkySystem.Of(x.Class).Broad).ToList(); if (quick.Count < 2 || quick.Count == us.Count || rng.NextDouble() > .2 + skill * .08) return; m.Wing = rng.NextDouble() < .5 ? -1 : 1; double dir = side == 0 ? 1 : -1;
        var go = quick.OrderByDescending(x => x.Y * m.Wing).Take(Math.Max(2, quick.Count * 2 / 3)).ToList(); foreach (var x in go) m.Round.Add(x.Id); SkySystem.Sail(b, go.Select(x => x.Id).ToList(), new SkyPoint[] { new(-dir * 40, m.Wing * 104), new(dir * 95, m.Wing * 92) });
    }

    /// <summary>Whether to spend a spread of torpedoes or a boarding party on this one.</summary>
    private static void Try(SkyFight b, SkyShip x, SkyShip t, SkySide s, List<SkyShip> foes, IRng rng, int skill)
    {
        double d = x.At.To(t.At);
        if (s.Spreads > 0 && d is > 22 and < 82 && SkySystem.Of(t.Class).Broad && t.Hull > .3 && SkySystem.Clear(b, x.At, t.At) && Math.Abs(SkySystem.Turned(SkySystem.Angle(x.At, t.At) - x.Face)) < 1.2)
        {
            int screen = foes.Count(f => !SkySystem.Of(f.Class).Broad && f.At.To(t.At) < 34); if (rng.NextDouble() < .16 - screen * .02 * (1 + skill * .2) + (b.Time > 60 ? .1 : 0)) { SkySystem.Spread(b, x.Id, t.Id); return; }
        }
        if (s.Parties > 0 && t is { Friend: false, Held: null } && d < 46 && !x.Friend && x.Hull > .35 && SkySystem.Chance(b, x, t) > 1.9 - skill * .05 && (t.Hull < .45 || x.Hull > .7) && b.Time > 45 && rng.NextDouble() < .05) SkySystem.BoardHer(b, new[] { x.Id }, t.Id);
    }
}
