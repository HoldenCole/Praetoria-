using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The side of a war that is not the player's (docs/CONQUEST.md). It knows what the player can see and does what the player can do. It weighs each order it could give by where the war would
/// stand after it, won or lost, and by what the other side could then do about it.</summary>
public sealed class ConquestMind
{
    private readonly ConquestSystem _r; private readonly ConquestWar _c; private readonly int _me; private readonly IRng _rng; private readonly Dictionary<string, double> _worth;
    public ConquestMind(ConquestSystem rules, ConquestWar c, int side)
    {
        _r = rules; _c = c; _me = side; _rng = new SplitMix64Rng(c.Seed ^ (ulong)(c.Season * 2 + side) * 0x9E3779B97F4A7C15UL); double late = c.Season / (double)rules.Def.Seasons;
        _worth = rules.Def.Worlds.ToDictionary(w => w.Id, w => w.Worth + .4 * rules.Def.Next(w.Id).Count + (w.Kind == ConquestSystem.Seat ? 40 : 0) + (w.Id == rules.Def.Prize ? 22 + 10 * late : 0));
    }

    /// <summary>The whole of a turn, but for a battle that has to be fought: call again when it has been, until it says that it is done.</summary>
    public bool Act()
    {
        if (_c.Over || _c.Turn != _me) return true;
        if (_c.Fight is { } x) { if (x.Stage != "land" || x.By != _me) return false; var f = _c.Fleet(x.Fleet)!; if (x.Chance >= Dare(x.World)) _r.Land(_c); else _r.HoldOff(_c); return _c.Fight == null && Act(); }
        if (!_c.Moved)
        {
            Garrison(); Spend(true); if (Best() is { } go) { Prepare(go.F, go.To); _r.Move(_c, go.F, go.To); if (_c.Fight != null) return _c.Fight.Stage == "land" && Act(); } else _c.Moved = true;
        }
        Garrison(); Spend(false); return true;
    }
    private double Dare(string world) => world == _r.Def.Prize && _c.Season >= _r.Def.Seasons - 1 || _r.Def.World(world).Kind == ConquestSystem.Seat ? 25 : world == _r.Def.Prize ? 22 : 40;

    // --- where the war would stand ------------------------------------------------------------------------------------------------------------
    private sealed class Piece { public WarFleet F = null!; public string At = ""; public double Sky = 1, Land = 1; }
    private sealed class Board { public Dictionary<string, int> Own = new(); public Dictionary<string, double> Hold = new(); public List<Piece> Fleets = new(); }
    private Board Now() => new() { Own = _c.Worlds.ToDictionary(w => w.Id, w => w.Owner), Hold = _c.Worlds.ToDictionary(w => w.Id, w => ConquestSystem.Strength(w.Garrison)), Fleets = _c.Fleets.Where(f => f.At.Length > 0 && f.Ships.Count > 0).Select(f => new Piece { F = f, At = f.At }).ToList() };
    private static Board Copy(Board b) => new() { Own = new(b.Own), Hold = new(b.Hold), Fleets = b.Fleets.Select(p => new Piece { F = p.F, At = p.At, Sky = p.Sky, Land = p.Land }).ToList() };

    private readonly Dictionary<(string, string, string), int> _sky = new();
    private static double Shift(double p, double ratio) { p = Math.Clamp(p, .02, .98); double z = Math.Log(p / (1 - p)) + 3.4 * Math.Log(Math.Max(.05, ratio)); return 1 / (1 + Math.Exp(-z)); }
    private double Sky(Piece a, Piece d, string at) { if (!_sky.TryGetValue((a.F.Id, d.F.Id, at), out int p)) _sky[(a.F.Id, d.F.Id, at)] = p = _r.SkyChance(_c, a.F, d.F, at); return Shift(p / 100.0, a.Sky / Math.Max(.05, d.Sky)); }
    private double Ground(Board b, Piece a, string at) { if (b.Hold[at] <= 0) return 1; int s = a.F.Side; return ConquestSystem.GroundChance(ConquestSystem.Strength(a.F.Companies) * a.Land, b.Hold[at], _r.Tactics(_c, _r.Leader(_c, s, at, a.F)), _r.Tactics(_c, _r.Leader(_c, 1 - s, at, null)), _r.Def.World(at).Ground, _r.Def.World(at).Kind, false) / 100.0; }

    /// <summary>The chance that a fleet takes a world, coming to it now.</summary>
    private double Takes(Board b, Piece a, string to) { double p = 1; if (b.Own[to] == 1 - a.F.Side && b.Hold[to] > 0 && (!_r.Def.Next(to).Any(n => b.Own[n] == a.F.Side) || _r.Def.World(to).Kind == ConquestSystem.Seat && _r.Def.Prize.Length > 0 && b.Own[_r.Def.Prize] != a.F.Side || _r.SeatShut(to, id => b.Own[id], a.F.Side))) return 0; var foe = b.Fleets.FirstOrDefault(x => x.At == to && x.F.Side != a.F.Side); if (foe != null) p *= Sky(a, foe, to); if (b.Own[to] != a.F.Side) p *= a.F.Companies.Count == 0 && b.Hold[to] > 0 ? 0 : Ground(b, a, to); return p; }
    private double Score(Board b)
    {
        double v = 0; foreach (var (id, o) in b.Own) if (o >= 0) v += (o == _me ? 1 : -1) * _worth[id];
        if (_r.Def.Need > 0) { int n = b.Own.Values.Count(o => o == 0) - _r.Def.Need; v += (_me == 0 ? 1 : -1) * (n >= 0 ? 45 : n == -1 ? 12 : n == -2 ? 4 : 0); }
        foreach (var p in b.Fleets) v += (p.F.Side == _me ? 1 : -1) * (5 + p.F.Ships.Count * 1.8 * p.Sky + p.F.Companies.Count * 1.3 * p.Land);
        // what each could do next: the other side moves first
        for (int s = 0; s < 2; s++)
        {
            var L = new List<double>(); foreach (var p in b.Fleets.Where(p => p.F.Side == s))
            {
                double most = 0; foreach (var to in _r.Def.Next(p.At).Append(p.At)) { if (b.Own[to] == s || b.Fleets.Any(x => x != p && x.F.Side == s && x.At == to)) continue; most = Math.Max(most, Takes(b, p, to) * _worth[to] * (b.Own[to] < 0 ? 1 : 1.7)); foreach (var far in _r.Def.Next(to)) if (far != p.At && b.Own[far] == 1 - s && _worth[far] > 10) most = Math.Max(most, .3 * Takes(b, p, to) * Takes(b, p, far) * _worth[far] * 1.7); }
                L.Add(most);
            }
            L.Sort(); L.Reverse(); double sum = 0, k = s == _me ? .7 : .85; foreach (var x in L) { sum += x * k; k *= .35; } v += (s == _me ? 1 : -1) * sum;
        }
        return v;
    }
    private (WarFleet F, string To)? Best()
    {
        var b = Now(); double top = Score(b) + .4; (WarFleet, string)? best = null;
        foreach (var p in b.Fleets.Where(p => p.F.Side == _me)) foreach (var to in _r.Def.Next(p.At).Append(p.At))
        {
            if (_r.MoveRefusal(_c, p.F, to) != null) continue; var foe = b.Fleets.FirstOrDefault(x => x.At == to && x.F.Side != _me); double ps = foe == null ? 1 : Sky(p, foe, to), v = 0; if (ps < (to == _r.Def.Prize ? .2 : _c.Season >= _r.Def.Seasons - 1 && to == _r.Def.Prize ? .12 : .28)) continue;
            Board After(bool sky, bool land)
            {
                var a = Copy(b); var me = a.Fleets.First(x => x.F == p.F); var him = foe == null ? null : a.Fleets.First(x => x.F == foe.F);
                if (him != null) { if (sky) { me.Sky *= .74; him.Sky *= .4; string back = _r.Def.Next(to).FirstOrDefault(n => a.Own[n] == 1 - _me && a.Fleets.All(x => x.At != n)) ?? ""; if (back.Length == 0) a.Fleets.Remove(him); else him.At = back; } else { me.Sky *= .4; him.Sky *= .74; return a; } }
                me.At = to; if (a.Own[to] == _me) return a; if (land) { a.Own[to] = _me; if (a.Hold[to] > 0) me.Land *= .72; a.Hold[to] = 0; } else { me.Land *= .3; a.Hold[to] *= .6; me.At = p.At == to ? p.F.Came : p.At; } return a;
            }
            if (ps < 1) v += (1 - ps) * Score(After(false, false)); double pg = b.Own[to] == _me ? 1 : b.Hold[to] > 0 && _r.LandRefusal(_c, p.F, to) != null ? 0 : p.F.Companies.Count == 0 && b.Hold[to] > 0 ? 0 : Ground(b, p, to); if (b.Own[to] != _me && b.Hold[to] > 0 && pg * 100 < Dare(to)) { var over = After(true, true); over.Own[to] = b.Own[to]; over.Hold[to] = b.Hold[to] * .8; v += ps * (Score(over) - 1); }   // over it, and nobody landed
            else v += ps * (pg * Score(After(true, true)) + (pg < 1 ? (1 - pg) * Score(After(true, false)) : 0));
            if (p.F.Ready < 55) v -= (55 - p.F.Ready) * .12; v += (_rng.NextDouble() - .5) * 1.6; if (v > top) { top = v; best = (p.F, to); }
        }
        return best;
    }

    // --- spending -----------------------------------------------------------------------------------------------------------------------------
    /// <summary>Something for the battle it is going to, when the battle is near enough to be turned by it.</summary>
    private void Prepare(WarFleet f, string to)
    {
        if (_c.FleetAt(to, 1 - _me) is { Ships.Count: > 0 } foe && _r.SkyChance(_c, f, foe, to) is > 25 and < 75) _r.Buy(_c, _me, _rng.NextDouble() < .5 ? "torpedoes" : "boarders", null);
        if (_c.World(to).Owner != _me && _c.World(to).Garrison.Count > 2 && _r.GroundChance(_c, f, to) is > 30 and < 75) _r.Buy(_c, _me, _rng.NextDouble() < .6 ? "strike" : "surgeons", null);
    }
    /// <summary>It has been come upon: something for the battle that is about to be fought, if the odds are such that it would tell.</summary>
    public void Brace() { if (_c.Fight is not { } x) return; int p = x.By == _me ? x.Chance : 100 - x.Chance; if (p is < 22 or > 74) return; _r.Buy(_c, _me, x.Stage == "sky" ? _rng.NextDouble() < .5 ? "torpedoes" : "boarders" : "surgeons", null); }
    private bool Near(string id, int jumps) { var at = new HashSet<string> { id }; for (int i = 0; i <= jumps; i++) { if (_c.Fleets.Any(f => f.Side != _me && f.At.Length > 0 && at.Contains(f.At))) return true; foreach (var x in at.ToList()) at.UnionWith(_r.Def.Next(x)); } return false; }
    private void Garrison()
    {
        // a world worth keeping, with an enemy near and nobody on it, is left a company by a fleet that can spare one
        foreach (var f in _c.Fleets.Where(f => f.Side == _me && f.At.Length > 0 && f.Companies.Count > 3)) { var w = _c.World(f.At); if (w.Owner != _me || w.Garrison.Count >= (w.Id == _r.Def.Prize ? 3 : f.Companies.Count > 4 ? 2 : 1) || !Near(w.Id, 1)) continue; _r.Post(_c, f, f.Companies.OrderBy(x => x.Kind == "line" ? 0 : 1).ThenBy(x => x.Men).First(), true); if (w.Id == _r.Def.Prize && f.Companies.Count > 3) _r.Post(_c, f, f.Companies.OrderBy(x => x.Kind == "line" ? 0 : 1).ThenBy(x => x.Men).First(), true); }
    }
    private void Spend(bool before)
    {
        int keep = before ? 3 : 0; int Have() => _c.Sides[_me].Supply - keep; var home = _r.Supplied(_c, _me);
        foreach (var id in home.Where(id => _worth[id] > 10 && Near(id, 1)).OrderByDescending(id => _worth[id])) { var w = _c.World(id); if (Have() >= 3 && ConquestSystem.FillCost(w.Garrison) > 1) _r.Fill(_c, _me, w.Garrison, id); while (w.Garrison.Count < 5 && Have() >= 4 && _r.Buy(_c, _me, w.Garrison.Any(x => x.Kind == "guns") ? "line" : "guns", null, id)) { } }
        for (int n = 0; n < 12 && Have() >= 3; n++)
        {
            // the fleet that has the least of what it needs; companies enough to land with first, and then the biggest ship there is money for
            var f = _c.Fleets.Where(f => f.Side == _me && f.At.Length > 0 && home.Contains(f.At) && (f.Ships.Count < ConquestSystem.MostShips || f.Companies.Count < 5 || ConquestSystem.FillCost(f.Companies) > 0)).OrderBy(f => f.Ships.Count == 0 ? 0 : 1).ThenBy(f => f.Ships.Sum(x => Heavy(x.Class)) + f.Companies.Count + (Near(f.At, 1) ? 0 : 4)).FirstOrDefault(); if (f == null) break;
            double hulls = f.Ships.Sum(x => Heavy(x.Class)); if (f.Ships.Count > 0 && ConquestSystem.FillCost(f.Companies) >= 2 && f.Companies.Count >= 3 && _r.Fill(_c, _me, f.Companies, f.At)) continue;
            string what = hulls >= 9 && f.Companies.Count < 5 || hulls >= 5 && f.Companies.Count < 3 || f.Ships.Count >= ConquestSystem.MostShips ? f.Companies.Count(x => x.Kind == "guns") == 0 && f.Companies.Count > 1 ? "guns" : f.Companies.Count(x => x.Kind == "assault") < 2 ? "assault" : "line" : Have() >= 13 ? "battleship" : Have() >= 7 ? "cruiser" : "frigate";
            if (what == "frigate" && hulls > 14 && _c.Season < _r.Def.Seasons - 2) break;   // better to wait for something larger
            if (ConquestSystem.Price[what] > Have() || !_r.Buy(_c, _me, what, f)) break;
        }
    }
    private static double Heavy(string cls) => cls switch { "corvette" => 1, "frigate" => 2, "cruiser" => 3.5, "carrier" => 5, _ => 7 };
}
