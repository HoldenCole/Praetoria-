using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Galaxy;

/// <summary>
/// Lays a game's galaxy out afresh (docs/GALAXY_SHAPES.md). The galaxy file says what there is: the systems, their worlds, the regions and the
/// nations. This says where, from the game's seed: a shape, a scatter of stars in it, which realm holds which stretch of it (the Reach may lie on an
/// arm, at an edge or in the middle), and a web of lanes that is close inside a region, thin between regions and thinner between realms, so that
/// what joins two realms is a gate somebody holds. One road crosses the whole of it. It draws nothing from the world's own dice.
/// </summary>
public static class GalaxyLayout
{
    public const string Written = "written", Any = "random", Spiral = "spiral", Wheel = "ring", Road = "road", Islands = "islands", Rifts = "rifts";
    /// <summary>The shapes a galaxy can be laid out in, "random" aside.</summary>
    public static readonly string[] Shapes = { Spiral, Wheel, Road, Islands, Rifts };
    public static readonly string[] Choices = { Any, Spiral, Wheel, Road, Islands, Rifts };
    public static string Name(string shape) => shape switch { Spiral => "Spiral", Wheel => "Ring", Road => "Road", Islands => "Islands", Rifts => "Rifts", Written => "The old chart", _ => "Random" };
    public static string Note(string shape) => shape switch
    {
        Spiral => "long arms, and little between them",
        Wheel => "a circle of realms round an empty middle",
        Road => "every realm hangs off a single lane that runs the length of the galaxy",
        Islands => "clusters of stars, with one or two lanes from each to the next",
        Rifts => "a broad field of stars, broken by stretches of dark that must be gone round",
        Written => "the chart the lessons are taught on, the same in every game",
        _ => "one of the five, by the seed"
    };

    private const double Spacing = 205; private const int Tries = 26;

    /// <summary>Lay the world's galaxy out in a shape. "written" leaves it as the file has it; an unknown shape is taken as "random".</summary>
    public static void Lay(World w, ContentDatabase content, string shape)
    {
        var g = w.Galaxy; if (g == null || shape == Written || g.Shape.Length > 0 || g.Systems.Count < 30 || g.Capital.Length == 0 || g.Regions.All(r => r.Ring != Ring.Beyond)) return;
        ulong h = 14695981039346656037UL; foreach (char c in "layout") { h ^= c; h *= 1099511628211UL; }
        var rng = new SplitMix64Rng(w.RngState ^ h);
        if (!Shapes.Contains(shape)) shape = Shapes[rng.NextInt(0, Shapes.Length)];
        var more = OpenCountry.Begin(g, content);   // the empty country is laid with the rest, so it has land of its own (docs/UNLIT.md)
        Plan? best = null;
        for (int t = 0; (t < Tries || (best == null && t < Tries * 5)) && (best == null || t < 8 || best.Score > (t - 8) * 0.35); t++) { if (t == Tries * 4 && best == null) shape = Spiral; var p = Draft(g, content, shape, rng, more); if (p != null && (best == null || p.Score < best.Score)) best = p; }
        if (best == null) { OpenCountry.Remove(g); return; }   // never seen; the written chart stands
        OpenCountry.Settle(g, content, best.Open, best.At, best.Lanes, rng);   // each new star of the wilds gets its name by the land it fell in
        foreach (var (id, i) in best.At) { var s = g.Systems[id]; s.X = Math.Round(best.X[i], 1); s.Y = Math.Round(best.Y[i], 1); }
        g.Lanes = best.Lanes; g.Shape = shape; g.Redrawn();
        foreach (var d in content.Nations.Defs) if (Marches(g, d) is { Count: > 0 } m) g.Marches[d.Id] = m;
        var problems = g.Problems().ToList(); if (problems.Count > 0) throw new ContentException($"The laid-out galaxy is broken: {string.Join("; ", problems)}");
    }

    private sealed class Plan { public double[] X = Array.Empty<double>(), Y = Array.Empty<double>(); public Dictionary<string, int> At = new(); public List<Hyperlane> Lanes = new(); public double Score; public List<(int i, string region)> Open = new(); }

    private static Plan? Draft(Galaxy g, ContentDatabase content, string shape, IRng rng, Dictionary<string, int> more)
    {
        int n = g.Systems.Count + more.Values.Sum(); var (x, y, inside) = Scatter(shape, n, rng);
        var web = Web(x, y, inside); var near = new List<int>[n]; for (int i = 0; i < n; i++) near[i] = new List<int>(); foreach (var (a, b, _) in web) { near[a].Add(b); near[b].Add(a); }
        double cx = x.Average(), cy = y.Average(), size = Enumerable.Range(0, n).Max(i => Dist(x[i], y[i], cx, cy));

        // ---- the realms: the Reach, and every region beyond it
        var reach = g.ReachRegions.Select(r => r.Id).OrderBy(r => r, StringComparer.Ordinal).ToList(); var beyond = g.Regions.Where(r => r.Ring == Ring.Beyond).Select(r => r.Id).OrderBy(r => r, StringComparer.Ordinal).ToList();
        var ids = g.Regions.ToDictionary(r => r.Id, r => g.SystemsIn(r.Id).Select(s => s.Id).ToList());
        Shuffle(beyond, rng); if (beyond.Remove(OpenCountry.Unlit)) beyond.Insert(0, OpenCountry.Unlit);   // the Unlit takes its place first, as far from the Reach as there is
        var caps = new List<int> { reach.Sum(r => ids[r].Count) }; caps.AddRange(beyond.Select(b => ids[b].Count + more.GetValueOrDefault(b))); var loose = new List<bool> { false }; loose.AddRange(beyond.Select(more.ContainsKey));
        // the Reach's place is drawn first: anywhere, but seldom the middle
        int first = rng.NextInt(0, n); for (int k = 0; k < 8 && Dist(x[first], y[first], cx, cy) < size * 0.42; k++) first = rng.NextInt(0, n);
        // the nations lie close about the Reach, the warlike closest, and the empty country beyond and between them, the Unlit furthest of all (docs/UNLIT.md)
        var warlike = content.Nations.Defs.Where(d => d.Temper == "aggressive").SelectMany(d => d.Worlds).Select(z => g.System(z.System)?.RegionId ?? "").ToHashSet(); var open = OpenCountry.Regions(g, content);
        List<int>? out_ = null; if (open.Contains(OpenCountry.Unlit)) { var far = Steps(near, first, Enumerable.Range(0, n).ToHashSet()).Values.OrderBy(v => v).ToList(); int edge = far[Math.Min(far.Count - 1, caps[0])], end = far[^1]; out_ = new List<int> { 0 }; out_.AddRange(beyond.Select(b => b == OpenCountry.Unlit ? end : open.Contains(b) ? Math.Min(end, edge + 9) : warlike.Contains(b) ? edge + 2 : edge + 3)); }
        var realm = Part(x, y, near, Enumerable.Range(0, n).ToList(), caps, first, rng, null, out_, loose); if (realm == null) return null;

        // ---- the Reach's own regions, the court in the midst of them
        var mine = Enumerable.Range(0, n).Where(i => realm[i] == 0).ToList(); var inReach = mine.ToHashSet(); var hop = new Dictionary<int, Dictionary<int, int>>(); foreach (var i in mine) hop[i] = Steps(near, i, inReach);
        int court = mine.OrderBy(i => hop[i].Values.Sum()).ThenBy(i => i).First(); string capitalRegion = g.System(g.Capital)!.RegionId;
        int[]? bestPart = null; List<string>? bestNames = null; double bestRing = double.MaxValue;
        for (int t = 0; t < 14; t++)
        {
            var order = reach.Where(r => r != capitalRegion).ToList(); Shuffle(order, rng); order = order.OrderBy(r => Rank(g, r)).ToList(); order.Insert(0, capitalRegion);
            var part = Part(x, y, near, mine, order.Select(r => ids[r].Count).ToList(), court, rng, order.Select(r => Rank(g, r)).ToList()); if (part == null) continue;
            var mean = Enumerable.Range(0, order.Count).Select(k => mine.Where(i => part[i] == k).Average(i => hop[court][i])).ToList(); double bad = 0;
            for (int a = 0; a < order.Count; a++) for (int b = 0; b < order.Count; b++) if (Rank(g, order[a]) < Rank(g, order[b]) && mean[a] > mean[b]) bad += mean[a] - mean[b];
            if (bad < bestRing) { bestRing = bad; bestPart = part; bestNames = order; }
        }
        if (bestPart == null || bestNames == null) return null;
        var region = new string[n]; for (int i = 0; i < n; i++) region[i] = realm[i] == 0 ? bestNames[bestPart[i]] : beyond[realm[i] - 1];

        // ---- which star is which: a capital deep in its own land, a gate where the way to the Reach comes in, the rest as they fall
        var plan = new Plan { X = x, Y = y }; var toReach = StepsFrom(near, mine); var capitals = content.Nations.Defs.SelectMany(d => d.Worlds.Where(z => z.Capital).Select(z => z.System)).ToHashSet(); capitals.Add(g.Capital);
        foreach (var r in g.Regions)
        {
            var spots = Enumerable.Range(0, n).Where(i => region[i] == r.Id).ToList(); var names = ids[r.Id].ToList(); Shuffle(names, rng);
            if (names.FirstOrDefault(capitals.Contains) is { } seat) { int at = seat == g.Capital ? court : spots.OrderByDescending(i => near[i].Count(j => region[j] == r.Id) - 3 * near[i].Count(j => region[j] != r.Id)).ThenBy(i => Dist(x[i], y[i], spots.Average(k => x[k]), spots.Average(k => y[k]))).First(); if (!spots.Contains(at)) at = spots[0]; plan.At[seat] = at; spots.Remove(at); names.Remove(seat); }
            if (r.Ring == Ring.Beyond && names.FirstOrDefault(Gates.Contains) is { } gate) { int at = spots.OrderBy(i => toReach[i]).ThenByDescending(i => near[i].Count(j => region[j] != r.Id)).ThenBy(i => i).First(); plan.At[gate] = at; spots.Remove(at); names.Remove(gate); }
            for (int k = 0; k < Math.Min(names.Count, spots.Count); k++) plan.At[names[k]] = spots[k];
            if (names.Count > spots.Count) return null;   // a wild land smaller than what is written of it
            if (more.ContainsKey(r.Id)) foreach (int i in spots.Skip(names.Count)) plan.Open.Add((i, r.Id));   // what is over is new country, and is named when the plan is chosen
        }
        foreach (var (i, r) in plan.Open) plan.At[OpenCountry.Blank(i)] = i;
        var name = new string[n]; foreach (var (id, i) in plan.At) name[i] = id;

        // ---- the lanes: every region hangs together, then the Reach, then the whole; and past that, few
        var root = Enumerable.Range(0, n).ToArray(); int Find(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
        var kept = new HashSet<(int, int)>(); var sorted = web.OrderBy(e => e.d).ThenBy(e => e.a).ThenBy(e => e.b).ToList();
        int Level(int a, int b) => region[a] == region[b] ? 0 : realm[a] == realm[b] ? 1 : 2;
        double Pull(int a, int b, double d) => d - (Gates.Contains(name[a]) || Gates.Contains(name[b]) ? Spacing * 0.7 : 0);   // a lane between realms goes by a gate where it can
        for (int level = 0; level < 3; level++) foreach (var e in level < 2 ? sorted : sorted.OrderBy(e => Pull(e.a, e.b, e.d)).ToList()) if (Level(e.a, e.b) == level && Find(e.a) != Find(e.b)) { root[Find(e.a)] = Find(e.b); kept.Add((e.a, e.b)); }
        foreach (var e in sorted.Where(e => Level(e.a, e.b) == 0 && !kept.Contains((e.a, e.b)))) if (rng.NextInt(0, 100) < (realm[e.a] == 0 ? 48 : 40)) kept.Add((e.a, e.b));
        foreach (var pair in sorted.Where(e => Level(e.a, e.b) > 0).GroupBy(e => string.CompareOrdinal(region[e.a], region[e.b]) < 0 ? region[e.a] + "|" + region[e.b] : region[e.b] + "|" + region[e.a]).OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (pair.Any(e => kept.Contains((e.a, e.b)))) continue; var e0 = pair.OrderBy(e => Pull(e.a, e.b, e.d)).First();
            int chance = Level(e0.a, e0.b) == 1 ? 62 : shape == Road ? 0 : shape == Islands ? 30 : 38; if (rng.NextInt(0, 100) < chance) kept.Add((e0.a, e0.b));
        }
        var on = new List<int>[n]; for (int i = 0; i < n; i++) on[i] = new List<int>(); foreach (var (a, b) in kept) { on[a].Add(b); on[b].Add(a); }

        // ---- the Great Road: through the court, from one end of the galaxy to the other
        var unlit = Enumerable.Range(0, n).Where(i => region[i] == OpenCountry.Unlit).ToHashSet();   // it has no lamps: the Road stops short of it
        int heart = plan.At[g.Capital]; (List<int> line, int inside) Lay(int by)   // by: the lane it leaves the court by, or -1 for the one to the furthest star
        {
            var fromCourt = Way(on, x, y, heart, unlit); var ends = Enumerable.Range(0, n).Where(i => i != heart && !double.IsInfinity(fromCourt.cost[i]) && Trail(fromCourt.prev, i) is var trail && (by < 0 || trail[1] == by) && (on[heart].Count < 2 || on[heart].Any(q => !trail.Contains(q)))).OrderByDescending(i => fromCourt.cost[i]).ThenBy(i => i).ToList();
            if (ends.Count == 0) return (new List<int>(), 0); int one = ends[0]; var line = Trail(fromCourt.prev, one); line.Reverse();
            var rest = Way(on, x, y, heart, line.Take(line.Count - 1).Concat(unlit).ToHashSet()); var far = Enumerable.Range(0, n).Where(i => !double.IsInfinity(rest.cost[i]) && i != heart).OrderByDescending(i => rest.cost[i] + 0.35 * Dist(x[i], y[i], x[one], y[one])).ThenBy(i => i).ToList();
            if (far.Count > 0) line.AddRange(Trail(rest.prev, far[0]).Skip(1)); return (line, line[^1] == heart ? 0 : line.Count(i => realm[i] == 0));
        }
        var way = Lay(-1);
        // where it would stop at the court, or pass the Reach by, it leaves the court another way, or by a lane made for it: the Road is the Reach's before it is anyone's
        if (way.inside < RoadInReach)
        {
            foreach (int by in on[heart].OrderBy(i => i).ToList()) if (Lay(by) is var w && w.inside > way.inside) way = w;
            if (way.inside < RoadInReach)
            {
                (int, int)? made = null;
                foreach (var e in sorted.Where(e => (e.a == heart || e.b == heart) && Level(e.a, e.b) < 2 && !kept.Contains((e.a, e.b))))
                {
                    int o = e.a == heart ? e.b : e.a; on[heart].Add(o); on[o].Add(heart);
                    foreach (int by in on[heart].OrderBy(i => i).ToList()) if (Lay(by) is var w && w.inside > way.inside) { way = w; made = (e.a, e.b); }
                    on[heart].Remove(o); on[o].Remove(heart);
                }
                if (made is { } m) { kept.Add(m); on[m.Item1].Add(m.Item2); on[m.Item2].Add(m.Item1); }
            }
        }
        var road = way.line.Zip(way.line.Skip(1)).Select(s => (Math.Min(s.First, s.Second), Math.Max(s.First, s.Second))).ToHashSet();
        plan.Lanes = kept.OrderBy(k => name[k.Item1], StringComparer.Ordinal).ThenBy(k => name[k.Item2], StringComparer.Ordinal).Select(k => new Hyperlane { A = name[k.Item1], B = name[k.Item2], Road = road.Contains((Math.Min(k.Item1, k.Item2), Math.Max(k.Item1, k.Item2))) }).ToList();

        // ---- how good it is: the warlike near, no neighbourless Reach, rings that read as rings, realms that are not strings
        var steps = StepsFrom(on, mine); double score = bestRing * 1.5 + (way.inside == 0 ? 30 : way.inside < RoadInReach ? 6 : 0);   // and no Road that stops at the court, or passes the Reach by
        foreach (var d in content.Nations.Defs.Where(d => d.Worlds.Count > 0)) { int door = Enumerable.Range(0, n).Where(i => d.Worlds.Any(z => z.System == name[i])).Select(i => steps[i]).DefaultIfEmpty(9).Min(); score += Math.Max(0, door - (d.Temper == "aggressive" ? 3 : 9)) * (d.Temper == "aggressive" ? 4 : 1); }
        int doors = kept.Count(k => (realm[k.Item1] == 0) != (realm[k.Item2] == 0)); score += Math.Max(0, 3 - doors) * 5 + Math.Max(0, doors - 7) * 2;
        for (int k = 0; k < caps.Count; k++) { var pts = Enumerable.Range(0, n).Where(i => realm[i] == k).ToList(); double mx = pts.Average(i => x[i]), my = pts.Average(i => y[i]), r = Math.Sqrt(pts.Average(i => Math.Pow(Dist(x[i], y[i], mx, my), 2))), fair = Spacing * 0.42 * Math.Sqrt(pts.Count); score += Math.Max(0, r / fair - 1.5) * 3; }
        if (open.Contains(OpenCountry.Unlit)) { int u = beyond.IndexOf(OpenCountry.Unlit) + 1, has = realm.Count(r => r == u); score += Math.Max(0, caps[u] * 3 / 4 - has) + Math.Max(0, 5 - Enumerable.Range(0, n).Where(i => realm[i] == u).Min(i => steps[i])) * 2; }   // and an Unlit worth the name, not at the Reach's door
        plan.Score = score < 1.5 ? 0 : score; return plan;
    }

    /// <summary>The systems beyond the rim that are written as a way in: the first world a fleet of the Reach comes to.</summary>
    private static readonly HashSet<string> Gates = new(StringComparer.Ordinal) { "the_long_grass", "port_meront", "ardent_gate", "the_long_dark", "chalke", "veyra_gate", "karsk_approach", "tallow_gate", "orrins_door", "selk_landing" };

    /// <summary>The fewest stations of the Great Road that lie in the Reach, where the lanes allow it (docs/GREAT_ROAD.md).</summary>
    public const int RoadInReach = 8;

    private static int Rank(Galaxy g, string region) => g.Region(region)!.Ring switch { Ring.Core => 0, Ring.Middle => 1, _ => 2 };

    /// <summary>A nation's march on a laid-out map: the systems of the Reach its fleets come to first, two at most.</summary>
    private static List<string> Marches(Galaxy g, NationDef d)
    {
        var seen = new HashSet<string>(d.Worlds.Select(x => x.System).Where(g.Systems.ContainsKey)); var edge = seen.OrderBy(x => x, StringComparer.Ordinal).ToList();
        while (edge.Count > 0)
        {
            var next = edge.SelectMany(g.Neighbors).Where(seen.Add).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(); var found = next.Where(s => g.RingOf(s) != Ring.Beyond).Take(2).ToList();
            if (found.Count > 0) return found; edge = next;
        }
        return new List<string>();
    }

    // ---- the stars ----

    /// <summary>Stars scattered evenly in a shape: a random fill, then a few rounds of settling so none crowds another.</summary>
    private static (double[] x, double[] y, Func<double, double, bool> inside) Scatter(string shape, int n, IRng rng)
    {
        double R() => rng.NextInt(0, 1_000_000) / 1_000_000.0;
        double area = n * Spacing * Spacing * 1.02, turn = R() * Math.PI * 2; int hand = rng.NextInt(0, 2) == 0 ? 1 : -1; Func<double, double, bool> inside; double w, h;
        const double Wide = 1.28;   // a map is wider than it is tall, as a screen is
        switch (shape)
        {
            case Spiral:
            {
                int arms = rng.NextInt(0, 3) == 0 ? 3 : 2; double tight = arms == 3 ? 2.5 : 4.1, big = Math.Sqrt(area) * (arms == 3 ? 1.02 : 0.98), wide = big * (arms == 3 ? 0.30 : 0.31);
                inside = (px, py) =>
                {
                    double qx = px / 1.14, qy = py * 1.14, r = Math.Sqrt(qx * qx + qy * qy); if (r > big) return false; if (r < big * 0.17) return true;
                    double a = hand * Math.Atan2(qy, qx) - turn - tight * Math.Pow(r / big, 0.8), step = Math.PI * 2 / arms; a -= Math.Round(a / step) * step;
                    return Math.Abs(a) * r < wide * (0.62 + 0.38 * r / big);
                };
                w = big * 1.16; h = big / 1.12; break;
            }
            case Wheel:
            {
                double hole = 0.5 + R() * 0.08, big = Math.Sqrt(area / (Math.PI * (1 - hole * hole))), lean = turn; w = big * Math.Sqrt(Wide) * 1.06; h = big / Math.Sqrt(Wide) * 1.06;
                inside = (px, py) => { double qx = px / Math.Sqrt(Wide), qy = py * Math.Sqrt(Wide), r = Math.Sqrt(qx * qx + qy * qy) / big, a = Math.Atan2(qy, qx); double wave = 0.05 * Math.Sin(3 * a + lean); return r > hole + wave && r < 1 + wave; };
                break;
            }
            case Road:
            {
                double lng = Math.Sqrt(area) * 2.05, swing = Math.Sqrt(area) * (0.38 + R() * 0.12), half = area / lng / 2 * 0.80, waves = 1.15 + R() * 0.45, ph = turn; w = lng / 2 + 40; h = swing + half * 1.7;
                inside = (px, py) => { if (Math.Abs(px) > lng / 2) return false; double t = px / lng * Math.PI * 2 * waves + ph, mid = swing * Math.Sin(t), slope = swing * Math.Cos(t) * Math.PI * 2 * waves / lng; return Math.Abs(py - mid) < half * Math.Sqrt(1 + slope * slope); };
                break;
            }
            case Islands:
            {
                int m = rng.NextInt(5, 8); var at = new List<(double x, double y, double r)>(); double total = 0; var part = Enumerable.Range(0, m).Select(_ => 0.7 + R() * 0.8).ToArray(); total = part.Sum();
                double box = Math.Sqrt(area) * 1.02, bx = box * Math.Sqrt(Wide) * 0.72, by = box / Math.Sqrt(Wide) * 0.72;
                foreach (var p in part.OrderByDescending(p => p)) { double r = Math.Sqrt(area * p / total / Math.PI); (double, double, double) best = (0, 0, r); double score = double.MinValue; for (int k = 0; k < 160; k++) { double px = (R() * 2 - 1) * bx * 1.35, py = (R() * 2 - 1) * by * 1.35; double gap = at.Count == 0 ? 0 : at.Min(q => Dist(px, py, q.x, q.y) - q.r - r); double sc = -Math.Abs(gap - Spacing * 1.15) * (gap < Spacing * 0.9 ? 6 : 1) - 0.12 * Dist(px, py, 0, 0) + (at.Count == 0 ? -Dist(px, py, bx * 0.4, 0) : 0); if (sc > score) { score = sc; best = (px, py, r); } } at.Add(best); }
                w = at.Max(q => Math.Abs(q.x) + q.r); h = at.Max(q => Math.Abs(q.y) + q.r); inside = (px, py) => at.Any(q => Dist(px, py, q.x, q.y) < q.r); break;
            }
            default:
            {
                double big = Math.Sqrt(area * 1.42 / Math.PI), sx = Math.Sqrt(Wide), a0 = turn; w = big * sx * 1.1; h = big / sx * 1.1; var holes = new List<(double x, double y, double r, double e, double a)>();
                int m = rng.NextInt(4, 7); for (int k = 0; k < m; k++) { double a = a0 + k * Math.PI * 2 / m + R() * 0.6, r = big * (0.28 + 0.5 * R()); holes.Add((Math.Cos(a) * r, Math.Sin(a) * r, big * (0.15 + 0.08 * R()), 1.7 + R() * 0.9, R() * Math.PI)); }
                inside = (px, py) => { double qx = px / sx, qy = py * sx, r = Math.Sqrt(qx * qx + qy * qy), a = Math.Atan2(qy, qx); if (r > big * (1 + 0.07 * Math.Sin(3 * a + a0) + 0.05 * Math.Sin(5 * a - a0))) return false; return !holes.Any(o => { double dx = qx - o.x, dy = qy - o.y, u = dx * Math.Cos(o.a) + dy * Math.Sin(o.a), v = -dx * Math.Sin(o.a) + dy * Math.Cos(o.a); return u * u / (o.e * o.e) + v * v < o.r * o.r; }); };
                break;
            }
        }
        var pool = new List<(double x, double y)>(); for (int k = 0; k < 60000 && pool.Count < 3600; k++) { double px = (R() * 2 - 1) * w, py = (R() * 2 - 1) * h; if (inside(px, py)) pool.Add((px, py)); }
        var x = new double[n]; var y = new double[n]; for (int i = 0; i < n; i++) (x[i], y[i]) = pool[i * pool.Count / n];
        var sumX = new double[n]; var sumY = new double[n]; var count = new int[n]; var order = new int[n]; var byX = new double[n]; var byY = new double[n];
        for (int round = 0; round < 9; round++)
        {
            Array.Clear(sumX); Array.Clear(sumY); Array.Clear(count);
            // the nearest star to each point: looked for outward from its own place in the stars' order from left to right, and no further than the best there is (a browser lays this out too)
            for (int i = 0; i < n; i++) { order[i] = i; byX[i] = x[i]; } Array.Sort(byX, order); for (int i = 0; i < n; i++) byY[i] = y[order[i]];
            foreach (var (px, py) in pool)
            {
                int lo = 0, hi = n; while (lo < hi) { int mid = (lo + hi) >> 1; if (byX[mid] < px) lo = mid + 1; else hi = mid; }
                int l = lo - 1, r = lo, at = 0; double least = double.MaxValue;
                while (true)
                {
                    double dl = l >= 0 ? px - byX[l] : double.MaxValue, dr = r < n ? byX[r] - px : double.MaxValue; int j; double dx; if (dl < dr) { j = l--; dx = dl; } else { j = r++; dx = dr; }
                    if (dx == double.MaxValue || dx * dx >= least) break; double dy = py - byY[j], d = dx * dx + dy * dy; if (d < least) { least = d; at = order[j]; }
                }
                sumX[at] += px; sumY[at] += py; count[at]++;
            }
            for (int i = 0; i < n; i++) if (count[i] > 0) { x[i] = sumX[i] / count[i]; y[i] = sumY[i] / count[i]; } else (x[i], y[i]) = pool[rng.NextInt(0, pool.Count)];
        }
        for (int i = 0; i < n; i++) { x[i] += (R() - 0.5) * Spacing * 0.34; y[i] += (R() - 0.5) * Spacing * 0.34; }   // and shaken a little: stars are not planted in rows
        // the scale that sets neighbours a lane's length apart, whatever the shape came to
        var apart = new double[n]; for (int i = 0; i < n; i++) { double least = double.MaxValue; for (int j = 0; j < n; j++) if (j != i) { double dx = x[i] - x[j], dy = y[i] - y[j], d = dx * dx + dy * dy; if (d < least) least = d; } apart[i] = Math.Sqrt(least); } Array.Sort(apart);
        double nearest = apart[n / 2], f = Spacing * 0.92 / nearest;
        for (int i = 0; i < n; i++) { x[i] = x[i] * f + 1400; y[i] = y[i] * f + 900; }
        return (x, y, (px, py) => inside((px - 1400) / f, (py - 900) / f));
    }

    // ---- the web ----

    /// <summary>Every lane there could be: two stars are joined when no third lies in the circle between them (no two such lanes cross), but not over
    /// a stretch of dark unless there is no other way.</summary>
    private static List<(int a, int b, double d)> Web(double[] x, double[] y, Func<double, double, bool> inside)
    {
        int n = x.Length; var all = new List<(int a, int b, double d)>();
        for (int a = 0; a < n; a++) for (int b = a + 1, last = a; b < n; b++)
        {
            double mx = (x[a] + x[b]) / 2, my = (y[a] + y[b]) / 2, hx = x[a] - mx, hy = y[a] - my, r2 = hx * hx + hy * hy, wide = r2 * 1.12; bool free = true, clear = true;
            bool In(int c, out double d) { double dx = x[c] - mx, dy = y[c] - my; d = dx * dx + dy * dy; return d < wide; }
            if (last != a && last != b && In(last, out double d0) && d0 < r2) continue;   // what stood in the way of the one before stands, as a rule, in the way of this
            for (int c = 0; c < n; c++) if (c != a && c != b && In(c, out double d)) { free = false; if (d < r2) { clear = false; last = c; break; } }
            // (a star just outside the circle would sit all but on the lane; the least such lane is kept below if it is needed)
            if (free) all.Add((a, b, Math.Sqrt(r2) * 2));
            else if (clear) all.Add((a, b, Math.Sqrt(r2) * 2 + 100000));
        }
        var root = Enumerable.Range(0, n).ToArray(); int Find(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
        bool Dark(int a, int b) => new[] { 0.3, 0.5, 0.7 }.Any(t => !inside(x[a] + (x[b] - x[a]) * t, y[a] + (y[b] - y[a]) * t));
        var kept = new List<(int a, int b, double d)>();
        foreach (var e in all.OrderBy(e => e.d).ThenBy(e => e.a).ThenBy(e => e.b)) { bool needed = Find(e.a) != Find(e.b); if (needed) root[Find(e.a)] = Find(e.b); double d = Dist(x[e.a], y[e.a], x[e.b], y[e.b]); if (needed || (e.d < 100000 && d < Spacing * 1.75 && !Dark(e.a, e.b))) kept.Add((e.a, e.b, d)); }
        return kept;
    }

    // ---- the lands ----

    /// <summary>Divide some stars into lands of given sizes, each in one piece on the web: every land grows from a seed toward its size, and what is
    /// (<paramref name="steps0"/>: how many lanes from the first each land's seed would best lie.)
    /// over in one is then handed along from neighbour to neighbour to where it is wanting. The first land begins at a given star.</summary>
    private static int[]? Part(double[] x, double[] y, List<int>[] near, List<int> stars, List<int> caps, int first, IRng rng, List<int>? rank = null, List<int>? steps0 = null, List<bool>? loose = null)
    {
        int k = caps.Count; var of = Enumerable.Repeat(-1, x.Length).ToArray(); var set = stars.ToHashSet(); var seeds = new List<int> { first }; var steps = rank == null && steps0 == null ? null : Steps(near, first, set); int span = steps?.Values.Max() ?? 0;
        for (int i = 1; i < k; i++)
        {   // each next seed: the furthest from those there are, among a few drawn; a land of a given ring at about that ring's distance out
            int pick = -1; double top = double.MinValue;
            for (int t = 0; t < (steps0 != null ? 40 : 14); t++) { int s = stars[rng.NextInt(0, stars.Count)]; if (seeds.Contains(s)) continue; double gap = seeds.Select((q, j) => Dist(x[s], y[s], x[q], y[q]) / (Math.Sqrt(caps[j]) + Math.Sqrt(caps[i]))).Min(); if (rank != null) gap = Math.Min(gap, 80) - Math.Abs(steps![s] - span * (rank[i] switch { 0 => 0.2, 1 => 0.45, _ => 0.85 })) * 40; else if (steps0 != null) gap = Math.Min(gap, 125) - Math.Abs(steps![s] - steps0[i]) * 10; if (gap > top) { top = gap; pick = s; } }
            if (pick < 0) return null; seeds.Add(pick);
        }
        var held = new List<int>[k]; for (int i = 0; i < k; i++) { held[i] = new List<int> { seeds[i] }; of[seeds[i]] = i; }
        int left = stars.Count - k;
        while (left > 0)
        {
            bool moved = false;
            foreach (int i in Enumerable.Range(0, k).OrderBy(i => held[i].Count / (double)caps[i] + (loose == null ? 0 : loose[i] ? 1 : held[i].Count >= caps[i] ? 1000 : 0)).ThenBy(i => i))   // the realms to their size first, then the empty country takes the rest
            {
                double mx = held[i].Average(s => x[s]), my = held[i].Average(s => y[s]); int take = -1; double least = double.MaxValue;
                foreach (var s in held[i]) foreach (var t in near[s]) if (set.Contains(t) && of[t] < 0) { double d = Dist(x[t], y[t], mx, my) - 45 * near[t].Count(u => of[u] == i); if (d < least) { least = d; take = t; } }
                if (take < 0) continue; of[take] = i; held[i].Add(take); left--; moved = true; break;
            }
            if (!moved) return null;
        }
        bool Whole(int land, int without) { var keep = held[land].Where(s => s != without).ToHashSet(); return keep.Count > 0 && Steps(near, keep.First(), keep).Count == keep.Count; }
        bool Free(int i) => loose != null && loose[i];   // the empty country takes what is over and gives what is wanting: only the realms are of a set size
        // the shortest chain of neighbours from a land with a star to give to one that takes it; each hands one star on, the last first. False when there is none, or a land would fall in two by it
        bool Hand(int over, Func<int, bool> takes)
        {
            var from = new Dictionary<int, (int land, int star)> { [over] = (-1, -1) }; var queue = new Queue<int>(); queue.Enqueue(over); int want = -1;
            while (queue.Count > 0 && want < 0)
            {
                int a = queue.Dequeue(); double ax = held[a].Average(s => x[s]), ay = held[a].Average(s => y[s]);
                foreach (int b in held[a].SelectMany(s => near[s]).Where(t => set.Contains(t) && of[t] != a).Select(t => of[t]).Distinct().OrderBy(b => b).ToList())
                {
                    if (from.ContainsKey(b)) continue; double bx = held[b].Average(s => x[s]), by = held[b].Average(s => y[s]);
                    int star = held[a].Where(s => near[s].Any(t => set.Contains(t) && of[t] == b)).OrderBy(s => Dist(x[s], y[s], bx, by) - Dist(x[s], y[s], ax, ay)).ThenBy(s => s).Cast<int?>().FirstOrDefault(s => Whole(a, s!.Value)) ?? -1;
                    if (star < 0) continue; from[b] = (a, star); if (takes(b)) { want = b; break; } queue.Enqueue(b);
                }
            }
            if (want < 0) return false; var was = held.Select(h => h.ToList()).ToArray(); bool good = true;
            for (int b = want; good && from[b].land >= 0; b = from[b].land) { var (a, star) = from[b]; if (!held[a].Contains(star) || !Whole(a, star)) { good = false; break; } held[a].Remove(star); held[b].Add(star); of[star] = b; }
            for (int i = 0; good && i < k; i++) if (held[i].Count == 0 || Steps(near, held[i][0], held[i].ToHashSet()).Count != held[i].Count) good = false;
            if (!good) for (int i = 0; i < k; i++) { held[i] = was[i]; foreach (int s in was[i]) of[s] = i; }
            return good;
        }
        for (int guard = 0; guard < 260; guard++)
        {
            int over = Enumerable.Range(0, k).Where(i => !Free(i) && held[i].Count > caps[i]).DefaultIfEmpty(-1).First();
            if (over >= 0) { if (!Hand(over, b => Free(b) || held[b].Count < caps[b]) && !Enumerable.Range(0, k).Any(to => to != over && (Free(to) || held[to].Count < caps[to]) && Hand(over, b => b == to))) return null; continue; }
            int under = Enumerable.Range(0, k).Where(i => !Free(i) && held[i].Count < caps[i]).DefaultIfEmpty(-1).First(); if (under < 0) return of;
            var way = Steps(near, held[under][0], set); if (!Enumerable.Range(0, k).Where(Free).OrderBy(i => held[i].Min(s => way[s])).ThenBy(i => i).Any(i => Hand(i, b => b == under))) return null;
        }
        return null;
    }

    // ---- ways ----

    private static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
    private static void Shuffle<T>(IList<T> list, IRng rng) { for (int i = list.Count - 1; i > 0; i--) { int j = rng.NextInt(0, i + 1); (list[i], list[j]) = (list[j], list[i]); } }
    private static Dictionary<int, int> Steps(List<int>[] near, int from, HashSet<int> within) { var d = new Dictionary<int, int> { [from] = 0 }; var q = new Queue<int>(); q.Enqueue(from); while (q.Count > 0) { int a = q.Dequeue(); foreach (int b in near[a]) if (within.Contains(b) && !d.ContainsKey(b)) { d[b] = d[a] + 1; q.Enqueue(b); } } return d; }
    private static int[] StepsFrom(List<int>[] near, IEnumerable<int> from) { var d = Enumerable.Repeat(99, near.Length).ToArray(); var q = new Queue<int>(); foreach (int f in from) { d[f] = 0; q.Enqueue(f); } while (q.Count > 0) { int a = q.Dequeue(); foreach (int b in near[a]) if (d[b] == 99) { d[b] = d[a] + 1; q.Enqueue(b); } } return d; }
    /// <summary>The shortest ways by length from one star to all, going round some.</summary>
    private static (double[] cost, int[] prev) Way(List<int>[] near, double[] x, double[] y, int from, HashSet<int>? round)
    {
        int n = near.Length; var cost = Enumerable.Repeat(double.PositiveInfinity, n).ToArray(); var prev = Enumerable.Repeat(-1, n).ToArray(); var done = new bool[n]; cost[from] = 0;
        for (int step = 0; step < n; step++)
        {
            int a = -1; for (int i = 0; i < n; i++) if (!done[i] && !double.IsInfinity(cost[i]) && (a < 0 || cost[i] < cost[a])) a = i; if (a < 0) break; done[a] = true;
            foreach (int b in near[a]) { if (round != null && round.Contains(b)) continue; double c = cost[a] + Dist(x[a], y[a], x[b], y[b]); if (c < cost[b]) { cost[b] = c; prev[b] = a; } }
        }
        return (cost, prev);
    }
    private static List<int> Trail(int[] prev, int to) { var t = new List<int> { to }; while (prev[t[^1]] >= 0) t.Add(prev[t[^1]]); t.Reverse(); return t; }
}
