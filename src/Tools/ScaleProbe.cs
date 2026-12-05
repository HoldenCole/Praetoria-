using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// `praetoria scale` (docs/ECONOMY.md, "The scale of things"): what a hull costs against what a building costs, all in at the usual
/// prices, with their keep and the years they take; and the people of the Reach over thirty years (or `--years`), a passive player,
/// seeds 1 up to `--seeds` (four at most), every start or `--scenario`: how many points of people a world holds, how many citizens that
/// is, the largest world and the whole Reach, at years 0, 10, 20 and 30. It prints; it does not pass or fail.
/// </summary>
internal static class ScaleProbe
{
    private static void PassiveTurn(TurnController tc)
    {
        foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
        tc.EndTurn();
    }

    /// <summary>A bundle all in at the usual prices, in credits: its credits, and each good at its usual price on the market.</summary>
    public static double AllIn(ContentDatabase c, Resources cost)
    {
        double sum = cost.Credits * 100.0;
        foreach (var r in Resource.All.Where(r => r != Resource.Credits))
            sum += cost.Get(r) * 100.0 * (c.Market.Goods.FirstOrDefault(g => g.Id == r)?.Base ?? (r == Resource.Influence ? 4 : 0));
        return sum;
    }

    public static int Run(Options o)
    {
        string root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        int seeds = Math.Max(1, Math.Min(o.Seeds, 4)), years = o.Years > 0 ? o.Years : 30;
        var scenarios = o.Scenario is "all" or "academy_crucible"
            ? Directory.EnumerateFiles(Path.Combine(root, "scenarios"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(s => s, StringComparer.Ordinal).Where(s => !ScenarioLoader.LoadFromContent(root, s).Hidden).ToList()
            : new List<string> { o.Scenario };

        Console.WriteLine("=== The scale of things: amounts all in at the usual prices, in credits ===\n");
        Console.WriteLine("-- hulls: raised at once --");
        foreach (var s in content.ShipClasses.Defs)
            Console.WriteLine($"   {s.Name,-12} {AllIn(content, s.Cost),8:N0}   keep {AllIn(content, s.Upkeep),5:N0} a year   attack {s.Attack} defence {s.Defense}   {CourtProjection.Bundle(s.Cost)}");
        Console.WriteLine("\n-- buildings on a world: begun, and paid by the year --");
        foreach (var b in content.Holdings.Buildings.OrderBy(b => AllIn(content, b.Cost)))
            Console.WriteLine($"   {b.Name,-28} {AllIn(content, b.Cost),8:N0}   keep {AllIn(content, b.Upkeep),5:N0} a year   {Math.Max(1, b.BuildTurns)} yr   {CourtProjection.Bundle(b.Cost)}");
        Console.WriteLine("\n-- works of a system: the great ones --");
        foreach (var wk in content.Holdings.Works.Where(x => x.Category is WorkDef.Megastructure or WorkDef.Wonder or WorkDef.Military).OrderBy(x => AllIn(content, x.Cost)))
            Console.WriteLine($"   {wk.Name,-28} {AllIn(content, wk.Cost),8:N0}   keep {AllIn(content, wk.Upkeep),5:N0} a year   {Math.Max(1, wk.BuildTurns)} yr");
        // each hull against the military works a reader would weigh it by (docs/ECONOMY.md, "The scale of things"): the barracks of a
        // world's garrison, the slipways that lay a cruiser's keel, the cheapest building, and the least and the middle great work
        var greats = content.Holdings.Works.Where(x => x.IsMegastructure).Select(x => AllIn(content, x.Cost)).OrderBy(x => x).ToList();
        var marks = new List<(string name, double cost)>();
        foreach (var id in new[] { "barracks_quarter", "slipways" })
            if (content.Holdings.Works.FirstOrDefault(x => x.Id == id) is { } wk) marks.Add((wk.Name.ToLowerInvariant(), AllIn(content, wk.Cost)));
        if (content.Holdings.Buildings.Count > 0) marks.Add(("cheapest building", content.Holdings.Buildings.Min(b => AllIn(content, b.Cost))));
        if (greats.Count > 0) { marks.Add(("least great work", greats[0])); marks.Add(("middle great work", greats[greats.Count / 2])); }
        Console.WriteLine($"\n-- each hull against: {string.Join(", ", marks.Select(m => $"{m.name} ({m.cost:N0})"))}; and its price for each point of attack and defence --");
        foreach (var s in content.ShipClasses.Defs)
            Console.WriteLine($"   {s.Name,-12} {string.Join("  ", marks.Select(m => $"{AllIn(content, s.Cost) / m.cost,5:F2}"))}   {AllIn(content, s.Cost) / Math.Max(1, s.Attack + s.Defense),6:N0} a point");

        Console.WriteLine($"\n=== The people of the Reach: {Praetoria.Core.Counted.Seeds(seeds)}, {Praetoria.Core.Counted.Years(years)}, a passive player ===");
        Console.WriteLine($"{"start",-18} {"year",4} | {"worlds",6} {"points: least",13} {"half",5} {"most",5} | {"citizens: half a world",22} {"the largest",12} {"the Reach",11} | {"yours",10} {"at their most",13}");
        foreach (var sid in scenarios)
        {
            var rows = new SortedDictionary<int, List<(int worlds, List<int> points, List<long> citizens, long reach, long mine, int full)>>();
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, sid), seed); var tc = new TurnController(w, content);
                for (int t = 0; t <= years && !w.IsDynastyDead; t++)
                {
                    if (t % 10 == 0 || t == years)
                    {
                        var worlds = w.Holdings.Values.Where(h => h.IsPlanet && h.Population > 0 && !World.Outsider(h.OwnerId)).ToList();
                        int full = worlds.Count(h => content.Holdings.Spec(h.Specialization) is { MaxPopulation: > 0 } sp && h.Population >= sp.MaxPopulation);
                        if (!rows.ContainsKey(t)) rows[t] = new();
                        rows[t].Add((worlds.Count, worlds.Select(h => h.Population).OrderBy(x => x).ToList(), worlds.Select(h => Census.Citizens(w, h)).OrderBy(x => x).ToList(),
                            w.Holdings.Values.Where(h => !World.Outsider(h.OwnerId)).Sum(h => Census.Citizens(w, h)), w.Protagonist != null ? Census.CitizensOf(w, w.Protagonist.HouseId) : 0, full));
                    }
                    if (t < years) PassiveTurn(tc);
                }
            }
            foreach (var (t, list) in rows)
            {
                var pts = list.SelectMany(r => r.points).OrderBy(x => x).ToList(); var cit = list.SelectMany(r => r.citizens).OrderBy(x => x).ToList();
                int At(List<int> v, double q) => v.Count == 0 ? 0 : v[Math.Min(v.Count - 1, (int)(q * v.Count))];
                long AtL(List<long> v, double q) => v.Count == 0 ? 0 : v[Math.Min(v.Count - 1, (int)(q * v.Count))];
                Console.WriteLine($"{sid,-18} {t,4} | {list.Average(r => r.worlds),6:F0} {At(pts, 0),13} {At(pts, 0.5),5} {(pts.Count > 0 ? pts[^1] : 0),5} | {Census.Say(AtL(cit, 0.5)),22} {Census.Say(cit.Count > 0 ? cit[^1] : 0),12} {Census.Say((long)list.Average(r => r.reach)),11} | {Census.Say((long)list.Average(r => r.mine)),10} {list.Sum(r => r.full),5} of {list.Sum(r => r.worlds),-5}");
            }
        }
        return 0;
    }
}
