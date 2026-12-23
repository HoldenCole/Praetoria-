using System.Globalization;
using System.Text;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Systems;

/// <summary>`maps`: lays galaxies out over the seeds and says of each how the Reach lies, how it is reached and what its keys are; --save draws them
/// on one sheet (docs/GALAXY_SHAPES.md).</summary>
static class MapSketch
{
    public static int Run(string contentDir, string scenario, string only, int seeds, string size, string? save)
    {
        var content = ContentLoader.LoadFromDirectory(contentDir); var sb = new StringBuilder(); int col = 0, row = 0; const int W = 640, H = 460; string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        foreach (var shape in only is "random" ? GalaxyLayout.Shapes : new[] { only })
        {
            col = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(contentDir, scenario), (ulong)seed); var clock = System.Diagnostics.Stopwatch.StartNew(); GalaxyGrowth.Grow(w, content, size, shape); clock.Stop(); var g = w.Galaxy!;
                double x0 = g.Systems.Values.Min(s => s.X), x1 = g.Systems.Values.Max(s => s.X), y0 = g.Systems.Values.Min(s => s.Y), y1 = g.Systems.Values.Max(s => s.Y), k = Math.Min((W - 40) / (x1 - x0), (H - 50) / (y1 - y0));
                var mine = g.Systems.Values.Where(s => g.RingOf(s.Id) != Ring.Beyond).ToList(); double off = Math.Sqrt(Math.Pow(mine.Average(s => s.X) - (x0 + x1) / 2, 2) + Math.Pow(mine.Average(s => s.Y) - (y0 + y1) / 2, 2)) / Math.Max(x1 - x0, y1 - y0) * 2;
                int doors = g.Lanes.Count(l => (g.RingOf(l.A) == Ring.Beyond) != (g.RingOf(l.B) == Ring.Beyond)), cross = 0; var ls = g.Lanes;
                double Side(StarSystem a, StarSystem b, StarSystem c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                for (int i = 0; i < ls.Count; i++) for (int j = i + 1; j < ls.Count; j++) { var (a, b, c, d) = (ls[i].A, ls[i].B, ls[j].A, ls[j].B); if (a == c || a == d || b == c || b == d) continue; var (p, q, r, s) = (g.Systems[a], g.Systems[b], g.Systems[c], g.Systems[d]); if (Side(p, q, r) * Side(p, q, s) < 0 && Side(r, s, p) * Side(r, s, q) < 0) cross++; }
                int whole = g.Systems.Keys.Count(s => g.Hops(g.Capital, s) >= 0); var keys = g.Chokepoints(); var warlike = content.Nations.Defs.Where(d => d.Temper == "aggressive").Select(d => $"{d.Id} {g.Hops(d.Worlds.First(z => z.Capital).System, g.Capital)}");
                Console.WriteLine($"{shape,-8} seed {seed}: {g.Systems.Count} systems, {ls.Count} lanes, {cross} crossed, {g.Systems.Count - whole} cut off; the Reach {off:P0} off the middle, {doors} doors, {keys.Count(s => g.RingOf(s) != Ring.Beyond)} keys of {keys.Count}, road {ls.Count(l => l.Road)}; to the court from {string.Join(", ", warlike)}; {clock.ElapsedMilliseconds} ms");
                sb.Append($"<g transform='translate({col * W + 20},{row * H + 34})'><text x='0' y='-10' fill='#9ab' font-size='15'>{shape} {seed}</text>"); double X(string s) => (g.Systems[s].X - x0) * k; double Y(string s) => (g.Systems[s].Y - y0) * k;
                foreach (var l in ls) sb.Append($"<line x1='{F(X(l.A))}' y1='{F(Y(l.A))}' x2='{F(X(l.B))}' y2='{F(Y(l.B))}' stroke='{(l.Road ? "#fc6" : "#456")}' stroke-width='{(l.Road ? 3 : 1)}'/>");
                foreach (var s in g.Systems.Values) { var ring = g.RingOf(s.Id); int at = content.Nations.Defs.ToList().FindIndex(d => d.Worlds.Any(z => z.System == s.Id)); string c = ring == Ring.Core ? "#fff" : ring == Ring.Middle ? "#fd8" : ring == Ring.Rim ? "#c83" : $"hsl({Math.Max(0, at) * 36},{(at >= 0 ? 65 : 0)}%,55%)"; sb.Append($"<circle cx='{F(X(s.Id))}' cy='{F(Y(s.Id))}' r='{(s.Id == g.Capital ? 8 : 4.5)}' fill='{c}'/>"); if (keys.Contains(s.Id)) sb.Append($"<circle cx='{F(X(s.Id))}' cy='{F(Y(s.Id))}' r='9' fill='none' stroke='#6cf'/>"); }
                sb.Append("</g>"); col++;
            }
            row++;
        }
        if (save != null) File.WriteAllText(save, $"<svg xmlns='http://www.w3.org/2000/svg' width='{seeds * W}' height='{row * H}' style='background:#0a0d14'>{sb}</svg>");
        return 0;
    }
}
