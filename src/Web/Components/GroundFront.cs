using System.Globalization; using System.Text; using Praetoria.Core.Systems;
namespace Praetoria.Web.Components;

/// <summary>The front: the line between what the one side holds and the other, drawn afresh from who holds which post. Every post pulls the ground round it toward its
/// holder, the citadel pulls for the defender and the landing's edge of the picture for the attacker; the front lies where the pulls are even. (docs/GROUND.md)</summary>
public static class GroundFront
{
    private const int W = 1920, H = 1000, Step = 32;
    private static string F(double v) => v.ToString("0", CultureInfo.InvariantCulture);
    public static (string Attacker, string Defender, string Line) Draw(GroundMap map, double[] sway)
    {
        int nx = W / Step + 3, ny = H / Step + 3; var v = new double[nx, ny]; double X(double i) => (i - 1) * Step; double Y(double j) => (j - 1) * Step;
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
        {
            double sum = 0; void Pull(double x, double y, double w) { double dx = X(i) - x, dy = (Y(j) - y) * 1.65; sum += w / Math.Pow(dx * dx + dy * dy + 900, 1.25); }
            for (int q = 0; q < map.Posts; q++) Pull(map.At[q].X * 19.2, map.At[q].Y * 10, q < sway.Length ? sway[q] : 0);
            Pull(960, 170, -1.1); Pull(300, 40, -.8); Pull(1620, 40, -.8); Pull(map.At[0].X * 19.2, 1080, .9); v[i, j] = sum * 1e6;
        }
        var land = new[] { new StringBuilder(), new StringBuilder() }; var line = new StringBuilder(); var ring = new List<(double X, double Y)>(8);
        for (int j = 0; j < ny - 1; j++)
        {
            int from = -1, of = -1; void Close(int to) { if (from >= 0) land[of].Append($"M{F(X(from))} {F(Y(j))}H{F(X(to))}V{F(Y(j + 1))}H{F(X(from))}z"); from = -1; }
            for (int i = 0; i < nx - 1; i++)
            {
                double[] c = { v[i, j], v[i + 1, j], v[i + 1, j + 1], v[i, j + 1] }; int up = c.Count(z => z >= 0);
                if (up is 0 or 4) { int s = up == 4 ? 0 : 1; if (from < 0 || of != s) { Close(i); from = i; of = s; } continue; }
                Close(i); (double X, double Y)[] p = { (X(i), Y(j)), (X(i + 1), Y(j)), (X(i + 1), Y(j + 1)), (X(i), Y(j + 1)) }; var cut = new List<(double X, double Y)>(4);
                for (int s = 0; s < 2; s++)
                {
                    ring.Clear();
                    for (int k = 0; k < 4; k++)
                    {
                        int n = (k + 1) % 4; bool here = c[k] >= 0 == (s == 0), next = c[n] >= 0 == (s == 0); if (here) ring.Add(p[k]);
                        if (here != next) { double t = c[k] / (c[k] - c[n]); var at = (p[k].X + (p[n].X - p[k].X) * t, p[k].Y + (p[n].Y - p[k].Y) * t); ring.Add(at); if (s == 0) cut.Add(at); }
                    }
                    land[s].Append('M').AppendJoin('L', ring.Select(r => $"{F(r.X)} {F(r.Y)}")).Append('z');
                }
                for (int k = 0; k + 1 < cut.Count; k += 2) line.Append($"M{F(cut[k].X)} {F(cut[k].Y)}L{F(cut[k + 1].X)} {F(cut[k + 1].Y)}");
            }
            Close(nx - 1);
        }
        return (land[0].ToString(), land[1].ToString(), line.ToString());
    }
}
