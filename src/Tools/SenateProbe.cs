using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// senate: how often the Senate is of one mind (docs/SENATE.md, "Votes by interest"; the reader of science fiction's S5: "107 to 0,
/// 133 to 0, 139 to 0 is not a Senate"). Each start is played for thirty years by a passive player (the first choice of every report, no
/// orders), and every motion the Senate decides is counted by how large its minority was: none (unanimous), under a tenth of the votes
/// cast (near-unanimous), or a quarter and more (a real opposition). By kind as well. It prints; it does not pass or fail.
/// </summary>
internal static class SenateProbe
{
    private static void PassiveTurn(TurnController tc)
    {
        foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
        tc.EndTurn();
    }

    public static int Run(Options o)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var all = Directory.EnumerateFiles(Path.Combine(root, "scenarios"), "*.json").Select(Path.GetFileNameWithoutExtension).Select(s => s!).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var scenarios = o.Scenario is "academy_crucible" or "all" ? all.Where(s => !ScenarioLoader.LoadFromContent(root, s).Hidden).ToList() : new List<string> { o.Scenario };
        int seeds = Math.Max(1, Math.Min(o.Seeds, 10)), years = o.Years > 0 ? o.Years : 30;
        Console.WriteLine($"=== How often the Senate is of one mind: {scenarios.Count} starts, {seeds} games each of {years} years, a passive player ===\n");
        int total = 0, unanimous = 0, near = 0, real = 0, carried = 0, housesAgainst = 0;
        var byKind = new SortedDictionary<string, int[]>(StringComparer.Ordinal);   // kind -> decided, unanimous, near, real, carried
        foreach (var sid in scenarios)
        {
            int sTotal = 0, sUnan = 0, sNear = 0, sReal = 0;
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, sid), seed); var tc = new TurnController(w, content);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int y = 0; y < years && !w.IsDynastyDead; y++)
                {
                    PassiveTurn(tc);
                    foreach (var m in w.Motions.Where(m => m.Resolved && !m.Vetoed && seen.Add(m.Id)))
                    {
                        int cast = m.ForWeight + m.AgainstWeight; if (cast == 0) continue;
                        int minority = Math.Min(m.ForWeight, m.AgainstWeight);
                        bool u = minority == 0, n = minority * 10 < cast, r = minority * 4 >= cast;
                        sTotal++; if (u) sUnan++; if (n) sNear++; if (r) sReal++; if (m.Passed) carried++;
                        housesAgainst += m.Votes.Count(v => v.Value != 0 && Math.Sign(v.Value) != (m.Passed ? 1 : -1));
                        if (!byKind.TryGetValue(m.Kind, out var k)) byKind[m.Kind] = k = new int[5];
                        k[0]++; if (u) k[1]++; if (n) k[2]++; if (r) k[3]++; if (m.Passed) k[4]++;
                    }
                }
            }
            total += sTotal; unanimous += sUnan; near += sNear; real += sReal;
            Console.WriteLine($"== {sid}: {sTotal} decided · unanimous {Pct(sUnan, sTotal)} · under a tenth against {Pct(sNear, sTotal)} · a quarter or more against {Pct(sReal, sTotal)}");
        }
        Console.WriteLine($"\nAll starts: {total} motions decided, {carried} carried. Unanimous {Pct(unanimous, total)}; near-unanimous (the minority under a tenth of the votes cast, unanimous included) {Pct(near, total)}; a real opposition (a quarter or more) {Pct(real, total)}. Houses on the losing side, on average: {(total > 0 ? (double)housesAgainst / total : 0):0.0}.");
        Console.WriteLine("\nBy kind: decided · carried · unanimous · near-unanimous · a quarter or more against");
        foreach (var (kind, k) in byKind.OrderByDescending(x => x.Value[0])) Console.WriteLine($"   {kind,-14} {k[0],5} · {Pct(k[4], k[0]),5} · {Pct(k[1], k[0]),5} · {Pct(k[2], k[0]),5} · {Pct(k[3], k[0]),5}");
        return 0;
    }

    private static string Pct(int n, int of) => of == 0 ? "-" : $"{100 * n / of}%";
}
