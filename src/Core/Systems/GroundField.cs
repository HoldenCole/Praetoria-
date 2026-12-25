using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The ground a battle is fought over (content/ground/grounds.json, written by tools/art/sets/fields.py from the models themselves): what nobody can walk through, what nobody can
/// see past, and what will shelter a man. Nothing on it is a place anybody has to go.</summary>
public sealed class GroundField
{
    public sealed record Block(double X, double Y, double W, double D, double H, double Turn);
    public sealed record Shelter(double X, double Y, double R, double Stops);
    public string Kind { get; }
    /// <summary>Where along the bottom of the field the attacker came down.</summary>
    public double Land { get; }
    public IReadOnlyList<Block> Solid { get; }
    public IReadOnlyList<Shelter> Soft { get; }
    /// <summary>The citadel's gate, and how near is at it.</summary>
    public static readonly GroundPoint Gate = new(0, 91);
    public const double GateNear = 17;
    private const double Cell = 3, X0 = -198, Y0 = -96; private const int NX = 133, NY = 66;
    private readonly bool[] _shut = new bool[NX * NY], _dark = new bool[NX * NY]; private readonly double[] _cover = new double[NX * NY];

    public GroundField(string kind, double land, IReadOnlyList<Block> solid, IReadOnlyList<Shelter> soft)
    {
        Kind = kind; Land = land; Solid = solid; Soft = soft;
        for (int j = 0; j < NY; j++) for (int i = 0; i < NX; i++)
        {
            double x = X0 + i * Cell, y = Y0 + j * Cell; int k = j * NX + i; double near = 99; if (!Inside(x, y)) _shut[k] = true;
            foreach (var b in solid) { double d = Away(b, x, y); if (d < 3.2) _shut[k] = true; if (d < .6 && b.H >= 4) _dark[k] = true; if (b.H >= 4) near = Math.Min(near, d); }
            double c = near < 7 ? .25 : 0; foreach (var s in soft) if ((s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y) < (s.R + 1.5) * (s.R + 1.5)) c = Math.Max(c, s.Stops);
            _cover[k] = c;
        }
    }
    /// <summary>True for a field that is the painted one the other way about.</summary>
    public bool Mirrored { get; private init; } private GroundField? _mirror;
    /// <summary>The same field with its left and right changed over, for a second world of the kind.</summary>
    public GroundField Mirror() => _mirror ??= new(Kind, -Land, Solid.Select(b => b with { X = -b.X, Turn = -b.Turn }).ToList(), Soft.Select(s => s with { X = -s.X }).ToList()) { Mirrored = true };
    private static double Away(Block b, double x, double y)
    {
        double t = b.Turn * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t), u = Math.Abs((x - b.X) * c + (y - b.Y) * s) - b.W / 2, v = Math.Abs(-(x - b.X) * s + (y - b.Y) * c) - b.D / 2;
        return u <= 0 && v <= 0 ? 0 : Math.Sqrt(Math.Max(0, u) * Math.Max(0, u) + Math.Max(0, v) * Math.Max(0, v));
    }
    /// <summary>What can be seen of the field in the window, less a margin.</summary>
    public static bool Inside(double x, double y) => y > -91 && y < 97 && Math.Abs(x) < 134 + (y + 90) * .37;
    private static int At(double x, double y) { int i = (int)Math.Round((x - X0) / Cell), j = (int)Math.Round((y - Y0) / Cell); return i < 0 || j < 0 || i >= NX || j >= NY ? -1 : j * NX + i; }
    public bool Open(double x, double y) { int k = At(x, y); return k >= 0 && !_shut[k]; }
    public double Cover(double x, double y) { int k = At(x, y); return k < 0 ? 0 : _cover[k]; }
    public bool Sees(GroundPoint a, GroundPoint b)
    {
        double d = a.To(b); int n = (int)(d / 2.5); for (int i = 1; i < n; i++) { double t = (double)i / n; int k = At(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); if (k >= 0 && _dark[k]) return false; }
        return true;
    }
    public bool Clear(GroundPoint a, GroundPoint b)
    {
        double d = a.To(b); int n = Math.Max(1, (int)(d / 1.5)); for (int i = 1; i <= n; i++) { double t = (double)i / n; if (!Open(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t)) return false; }
        return true;
    }
    /// <summary>The nearest open ground to a point.</summary>
    public GroundPoint Near(double x, double y)
    {
        if (Open(x, y)) return new(x, y);
        for (double r = 2; r < 120; r += 2) for (int a = 0; a < 16; a++) { double u = x + r * Math.Cos(a * Math.PI / 8), v = y + r * Math.Sin(a * Math.PI / 8); if (Open(u, v)) return new(u, v); }
        return new(Land, -60);
    }
    /// <summary>The way from a point to another, round whatever stands between them; straight, if nothing does. A company that is itself pressed against a wall may step off it.</summary>
    public List<GroundPoint> Way(GroundPoint from, GroundPoint to)
    {
        to = Near(to.X, to.Y); if (Clear(from, to)) return new() { to };
        var a = Near(from.X, from.Y); int s = At(a.X, a.Y), g = At(to.X, to.Y); if (s < 0 || g < 0 || _shut[s] || _shut[g]) return new() { to };
        var cost = new double[NX * NY]; Array.Fill(cost, double.MaxValue); var back = new int[NX * NY]; var q = new PriorityQueue<int, double>(); cost[s] = 0; back[s] = -1; q.Enqueue(s, 0); int gi = g % NX, gj = g / NX;
        while (q.TryDequeue(out int k, out _))
        {
            if (k == g) break; int i = k % NX, j = k / NX;
            for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
            {
                if (di == 0 && dj == 0) continue; int u = i + di, v = j + dj; if (u < 0 || v < 0 || u >= NX || v >= NY) continue; int m = v * NX + u; if (_shut[m] || _shut[j * NX + u] || _shut[v * NX + i]) continue;
                double c = cost[k] + (di != 0 && dj != 0 ? 1.41421356 : 1); if (c >= cost[m] - 1e-9) continue; cost[m] = c; back[m] = k; q.Enqueue(m, c + Math.Sqrt((u - gi) * (u - gi) + (v - gj) * (v - gj)));
            }
        }
        if (cost[g] == double.MaxValue) return new();
        var all = new List<GroundPoint> { to }; for (int k = back[g]; k >= 0; k = back[k]) all.Add(new(X0 + k % NX * Cell, Y0 + k / NX * Cell)); all.Reverse();
        var way = new List<GroundPoint>(); var p = from; int n = 0;   // and then straight wherever it can be
        while (n < all.Count) { int far = n; for (int m = all.Count - 1; m > n; m--) if (Clear(p, all[m])) { far = m; break; } way.Add(all[far]); p = all[far]; n = far + 1; }
        return way;
    }
}
