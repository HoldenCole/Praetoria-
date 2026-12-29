using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>landscape: does the political and economic country move? Sagas with a passive player, a line every five years: what each party weighs in
/// the chamber, who is consul, what law of the Reach has changed, how far prices stand from their usual level, who is richest and who has changed
/// places, and the wars, embargoes, corners and companies there are.</summary>
public static class LandscapeProbe
{
    internal static int Run(Options o)
    {
        string sid = o.Scenario == "academy_crucible" ? "the_old_lion" : o.Scenario; int years = Math.Max(20, o.Turns);
        for (ulong seed = o.Seed; seed < o.Seed + (ulong)Math.Max(1, o.Seeds); seed++)
        {
            var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir()); var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), sid), seed);
            GalaxyGrowth.Grow(w, content, o.Size, o.Shape); var tc = new TurnController(w, content); var worth = new Dictionary<string, long>(); var law = new Dictionary<string, string>(); var kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var changed = new List<string>(); var consuls = new List<string>(); var party = new Dictionary<string, string>(); int crossed = 0, moved = 0, wars = 0, corners = 0; var seen = new HashSet<string>(); var swing = new Dictionary<string, (double lo, double hi)>();
            List<House> Houses() => TheHouses.Of(w).Where(h => Economy.HeadOf(w, h) != null).ToList(); string PartyOf(string h) => w.Factions.FirstOrDefault(f => f.Members.Contains(h) || f.LeaderHouseId == h)?.Name ?? "none";
            Dictionary<string, string> Law() => w.Laws.GetValueOrDefault(PolicySystem.SenateHolder)?.ToDictionary(k => k.Key, k => k.Value) ?? new();
            Console.WriteLine($"\n== {sid}, seed {seed}, {w.Galaxy!.Shape}, {w.Galaxy.Systems.Count} systems, {Houses().Count} houses of the Reach");
            var leaders = new Dictionary<string, string>(); var row = new SortedDictionary<string, List<string>>(StringComparer.Ordinal); var rushes = new Dictionary<string, Rush>(); double fell = 0, spread = 1;
            for (int t = 0; t <= years && !w.IsDynastyDead; t++)
            {
                foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
                foreach (var h in Houses()) { string p = PartyOf(h.Id); if (party.TryGetValue(h.Id, out var was) && was != p) crossed++; party[h.Id] = p; }
                var now = Law(); foreach (var (k, v) in now) if (law.TryGetValue(k, out var was) && was != v) changed.Add($"{w.Turn}:{k}={v}"); else if (t > 0 && !law.ContainsKey(k)) changed.Add($"{w.Turn}:{k}={v}"); law = now;
                foreach (var f in w.Factions) { if (leaders.TryGetValue(f.Id, out var l) && l != f.LeaderHouseId) moved++; leaders[f.Id] = f.LeaderHouseId; }
                foreach (var x in w.Wars) if (seen.Add("w" + x.GetHashCode()) && !World.Outsider(x.HouseA) && !World.Outsider(x.HouseB)) wars++;
                foreach (var g in w.Market?.Goods.Values ?? Enumerable.Empty<GoodState>()) { double r = g.Price / Math.Max(0.01, g.Base); var s = swing.GetValueOrDefault(g.Id, (r, r)); swing[g.Id] = (Math.Min(s.Item1, r), Math.Max(s.Item2, r)); if (g.Cornered && seen.Add($"c{g.Id}{g.CornerSince}")) corners++; }
                foreach (var m in w.Motions.Where(m => m.Resolved && seen.Add("m" + m.Id))) { string k = m.Kind + (m.Passed ? " yes" : " no"); kinds[k] = kinds.GetValueOrDefault(k) + 1; }
                foreach (var g in w.Market?.Goods.Values ?? Enumerable.Empty<GoodState>()) { (row.TryGetValue(g.Id, out var l1) ? l1 : row[g.Id] = new()).Add((100 * g.Price / Math.Max(0.01, g.Base)).ToString("F0")); if (g.Local.Count > 0) spread = Math.Max(spread, g.Local.Values.Max() / g.Local.Values.Min()); }
                if (w.Market is { } mk) { foreach (var x in mk.Rushes) rushes[x.Id] = x; var ih = mk.IndexHistory; if (ih.Count > 2) fell = Math.Max(fell, 100 * (1 - ih[^1] / ih[^3])); }
                string c2 = string.Join(" + ", w.Offices.Where(x => x.OfficeId.StartsWith("consul", StringComparison.Ordinal)).OrderByDescending(x => x.OfficeId, StringComparer.Ordinal).Select(x => $"{w.House(x.HouseId)?.Name.Replace("House ", "")} ({PartyOf(x.HouseId).Replace("The ", "")})"));
                if (c2.Length > 0 && (consuls.Count == 0 || !consuls[^1].EndsWith(c2, StringComparison.Ordinal))) consuls.Add($"{w.Turn}: {c2}");
                if (t % 5 == 0)
                {
                    var hs = Houses(); long all = Math.Max(1, hs.Sum(h => (long)h.Wealth)); var top = hs.OrderByDescending(h => h.Wealth).ToList(); double total = Math.Max(1, hs.Sum(h => Math.Max(0, tc.Senate!.Weight(w, h.Id))));
                    string parties = string.Join(" ", hs.GroupBy(h => PartyOf(h.Id)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key.Replace("The ", "")[..Math.Min(5, g.Key.Replace("The ", "").Length)]} {100 * g.Sum(h => Math.Max(0, tc.Senate!.Weight(w, h.Id))) / total:F0}%/{g.Count()}"));
                    int half = top.Count / 2; string climb = worth.Count == 0 ? "" : $"; of the ten richest at the start {top.Take(10).Count(h => worth.OrderByDescending(x => x.Value).Take(10).Any(x => x.Key == h.Id))} still are";
                    if (worth.Count == 0) foreach (var h in hs) worth[h.Id] = h.Wealth;
                    Console.WriteLine($"  {w.Turn,3} | {parties} | richest {top[0].Name.Replace("House ", "")} {100 * top[0].Wealth / all}%, top five {100 * top.Take(5).Sum(h => (long)h.Wealth) / all}%{climb} | prices {string.Join(" ", (w.Market?.Goods.Values ?? Enumerable.Empty<GoodState>()).Select(g => $"{g.Id[..Math.Min(4, g.Id.Length)]} {100 * g.Price / Math.Max(0.01, g.Base):F0}"))} | index {w.Market?.Index:F0} | wars {w.Wars.Count} | companies {w.Companies.Count} | houses {hs.Count}");
                }
                if (w.Turn == 20 && o.Save is { Length: > 0 } path && !File.Exists(path)) { File.WriteAllText(path, SaveSystem.Serialize(w)); }
                tc.EndTurn();
            }
            Console.WriteLine($"  consuls: {string.Join("; ", consuls)}");
            Console.WriteLine($"  crossed the floor {crossed}; benches changed leader {moved}; wars between houses begun {wars}; goods cornered {corners}; the Reach's law changed {changed.Count} times: {string.Join(", ", changed)}");
            foreach (var (k, v) in row) Console.WriteLine($"  each year, {k,-11}: {string.Join(" ", v)}");
            Console.WriteLine($"  rushes begun {rushes.Count}: {string.Join("; ", rushes.Values.Select(x => $"{x.Started}-{x.Ended} {x.Good} to {Math.Max(x.Peak, x.Worth):F2}{(x.Broke ? " BROKE, " + w.House(x.RuinedId ?? "")?.Name : "")}"))}; most the index fell in two years {fell:F0}%; convoys sent {(w.Market?.TradeSeq ?? 0) - rushes.Count}; widest region {spread:F2}; wars for fuel {w.Counter(FuelWar.WarsKey)}");
            Console.WriteLine($"  prices over the whole game, of a usual 100: {string.Join(", ", swing.Select(s => $"{s.Key} {100 * s.Value.lo:F0} to {100 * s.Value.hi:F0}"))}");
            Console.WriteLine($"  motions: {string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))}");
        }
        return 0;
    }
}
