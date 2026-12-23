using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// `praetoria navies` (docs/MILITARY.md, "Rivals that fight back"): the hulls the other houses of the Reach keep over thirty years (or
/// `--years`), a passive player, seeds 1 up to `--seeds`, every open start or `--scenario`: the houses by hulls, the wars burning, the
/// battles fought, the worlds that changed hands, and for the houses under four hulls what keeps them from laying one. It prints; it does
/// not pass or fail.
/// </summary>
internal static class NavyProbe
{
    public static int Run(Options o)
    {
        string root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        int seeds = Math.Max(1, Math.Min(o.Seeds, 4)), years = o.Years > 0 ? o.Years : 30;
        var starts = o.Scenario is "all" or "academy_crucible" ? new List<string> { "the_old_lion", "the_fallen_house", "the_risen_officer" } : new List<string> { o.Scenario };
        foreach (var sid in starts) for (ulong seed = 1; seed <= (ulong)seeds; seed++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, sid), seed); var tc = new TurnController(w, content);
            var owner = w.Holdings.Values.Where(h => h.IsPlanet).ToDictionary(h => h.Id, h => h.OwnerId); int moved = 0, wars = 0; var seen = new HashSet<string>(); var low = new Dictionary<string, int>(); int rebuilt = 0;
            Console.WriteLine($"\n== {sid}, seed {seed}");
            for (int t = 0; t <= years && !w.IsDynastyDead; t++)
            {
                foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet)) { if (owner.TryGetValue(h.Id, out var was) && was != h.OwnerId) moved++; owner[h.Id] = h.OwnerId; }
                foreach (var x in w.Wars) if (seen.Add(x.HouseA + x.HouseB + x.Since)) wars++;
                var mine = w.Protagonist?.HouseId;
                var great = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && h.Id != PirateSystem.HouseId && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).Select(h => (h, n: FleetSystem.StrengthOf(w, h.Id))).OrderByDescending(x => x.n).ToList();
                foreach (var (h, n) in great) { if (n <= 1) low[h.Id] = low.GetValueOrDefault(h.Id) + 1; else if (n >= 4 && low.Remove(h.Id)) rebuilt++; }
                if (t % 5 == 0)
                {
                    var weak = great.Where(x => x.n < 4).ToList(); double M(Func<House, int> f) => weak.Count == 0 ? 0 : weak.Select(x => (double)f(x.h)).OrderBy(x => x).ElementAt(weak.Count / 2);
                    Console.WriteLine($"  yr {t,2} houses {great.Count,2} hulls {string.Join(' ', great.Take(12).Select(x => x.n)),-34} yours {(mine == null ? 0 : FleetSystem.StrengthOf(w, mine)),2} | wars {w.Wars.Count} of {wars} | worlds moved {moved,2} | rebuilt {rebuilt,2} | under 4: {weak.Count}, middle credits {M(h => h.Treasury.Credits):F0} materials {M(h => h.Treasury.Materials):F0} manpower {M(h => h.Treasury.Manpower):F0} helium {M(h => h.Treasury.Helium3):F0} rare {M(h => h.Treasury.RareEarths):F0} exotics {M(h => h.Treasury.Exotics):F0}");
                    var all = great.Select(x => x.h).ToList(); if (all.Count > 0) Console.WriteLine($"         every house: middle credits {all.Select(h => h.Treasury.Credits).OrderBy(x => x).ElementAt(all.Count / 2)}, in debt {all.Count(h => h.Treasury.Credits < 0)}, worth in all {all.Sum(h => h.Wealth)}, buildings {w.Holdings.Values.Sum(h => h.Buildings.Count)}, materials price {MarketSystem.PriceOf(w, content.Market, Resource.Materials):F2}, helium {MarketSystem.PriceOf(w, content.Market, Resource.Helium3):F2}");
                }
                if (t < years) { foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); } tc.EndTurn(); }
            }
        }
        return 0;
    }
}
