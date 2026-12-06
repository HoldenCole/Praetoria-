using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// purses: the other houses' treasuries and incomes over twenty years against the player's, a passive player taking the first choice
/// (the persona loop, round 2, L-01: "Give the other houses incomes and treasuries on the player's scale"). At years 5, 10, 15 and 20 it
/// prints the middle other house's treasury, what it takes in a year and what it clears, the share of its wealth that is coin, how many
/// could pay a judgment of 1,000 credits, and the same figures for the player's house. Amounts in credits.
/// </summary>
internal static class PursesProbe
{
    public static readonly int[] Years = { 5, 10, 15, 20 };

    public sealed record Row(int Year, long Treasury, long Income, long Net, long Wealth, int CoinPct, bool PaysJudgment);

    /// <summary>One game played passively for twenty years: (year, the other houses' rows, the player's row).</summary>
    public static List<(int year, List<Row> others, Row player)> Play(ContentDatabase content, string sid, ulong seed, string size)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), sid), seed);
        Praetoria.Core.Galaxy.GalaxyGrowth.Grow(w, content, size);
        var tc = new TurnController(w, content); var rows = new List<(int, List<Row>, Row)>();
        for (int t = 1; t <= Years[^1] && !w.IsDynastyDead; t++)
        {
            foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
            if (Years.Contains(w.Turn))
            {
                Row Of(House h)
                {
                    var led = tc.Economy!.Compute(w, h.Id, tc.Fleets); long gross = 100L * led.Lines.Where(l => l.Delta.Credits > 0).Sum(l => l.Delta.Credits);
                    long wealth = 100L * h.Wealth; int coinPct = h.Wealth > 0 ? (int)(100L * Math.Max(0, h.Treasury.Credits) / h.Wealth) : 0;
                    return new Row(w.Turn, h.Treasury.Total, gross, led.Exact, wealth, coinPct, h.Treasury.Credits >= 10);
                }
                var mine = w.Protagonist?.HouseId ?? "";
                var others = TheHouses.Of(w).Where(h => h.Id != mine && Economy.HeadOf(w, h) != null).Select(Of).ToList();
                rows.Add((w.Turn, others, w.House(mine) is { } me ? Of(me) : new Row(w.Turn, 0, 0, 0, 0, 0, false)));
                // the other houses' companies a house can buy into: listed, directed by a house not the player's, with shares on the float (L-07)
                if (!Floats.ContainsKey(w.Turn)) Floats[w.Turn] = new();
                Floats[w.Turn].Add(w.Companies.Count(co => !co.Chartered && co.ControllerId.Length > 0 && co.ControllerId != mine && co.HeldBy(Company.Public) > 0));
                if (Verbose && w.Turn == 10)
                {
                    var mid = TheHouses.Of(w).Where(h => h.Id != mine && Economy.HeadOf(w, h) != null).OrderBy(h => h.Treasury.Total).ToList();
                    foreach (var h in mid.Skip(mid.Count / 2 - 1).Take(3))
                    {
                        Console.WriteLine($"   {h.Name}: treasury {Money.Held(h.Treasury)}, worth {Money.Show(h.Wealth)}; " + string.Join("; ", Wealth.Parts(w, h, content.Holdings, content.Businesses, tc.Economy).Select(p => $"{p.what} {Money.Show(p.worth)}")));
                        Console.WriteLine("      stores: " + string.Join(", ", Resource.All.Where(r => r != Resource.Credits && h.Treasury.Get(r) != 0).Select(r => $"{h.Treasury.Get(r)} {r} at {Economy.WorthOf(w, r):F2}")) + $"; muster cap {Economy.MusterCap(w, h.Id, content.Holdings)}");
                        foreach (var l in tc.Economy!.Compute(w, h.Id, tc.Fleets).Lines) Console.WriteLine($"      {l.Kind,-10} {l.Source,-40} {Praetoria.Core.Presentation.CourtProjection.Bundle(l.Delta)}");
                        foreach (var x in w.HoldingsOf(h.Id)) Console.WriteLine($"      holds {x.Name} ({x.Specialization}, prosperity {x.Prosperity}, people {x.Population}): {string.Join(", ", x.Buildings)}");
                    }
                }
            }
            tc.EndTurn();
        }
        return rows;
    }

    public static long Mid(IEnumerable<long> xs) { var v = xs.OrderBy(x => x).ToList(); return v.Count == 0 ? 0 : v[v.Count / 2]; }

    public static bool Verbose;
    /// <summary>By year, in each game: how many of the other houses' companies have shares on the float.</summary>
    public static readonly Dictionary<int, List<int>> Floats = new();
    public static int Run(Options o)
    {
        Verbose = o.Act;
        var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        var scenarios = o.Scenario is "all" or "academy_crucible" ? new[] { "the_fallen_house", "the_imperial_court", "the_circling_heir" } : new[] { o.Scenario };
        int seeds = Math.Max(1, Math.Min(o.Seeds, 6));
        Console.WriteLine($"=== The other houses' purses: {string.Join(", ", scenarios)}, {Counted.Seeds(seeds)}, a {o.Size} map, a passive player; amounts in credits ===\n");
        Console.WriteLine($"{"start",-20} {"year",4} | {"mid treasury",12} {"mid takes in",12} {"mid clears",10} {"mid coin %",10} {"pay 1,000",9} | {"you: treasury",13} {"takes in",9} {"clears",8}");
        var all = new Dictionary<int, List<(List<Row> others, Row player)>>();
        foreach (var sid in scenarios)
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                foreach (var (year, others, player) in Play(content, sid, seed, o.Size))
                {
                    if (!all.ContainsKey(year)) all[year] = new();
                    all[year].Add((others, player));
                    Console.WriteLine($"{sid + " " + seed,-20} {year,4} | {Mid(others.Select(r => r.Treasury)),12:N0} {Mid(others.Select(r => r.Income)),12:N0} {Mid(others.Select(r => r.Net)),10:N0} {Mid(others.Select(r => (long)r.CoinPct)),9}% {others.Count(r => r.PaysJudgment),4} of {others.Count,-2} | {player.Treasury,13:N0} {player.Income,9:N0} {player.Net,8:N0}");
                }
        Console.WriteLine("\n-- every game together --");
        foreach (var (year, games) in all.OrderBy(kv => kv.Key))
        {
            var others = games.SelectMany(g => g.others).ToList();
            Console.WriteLine($"year {year,2}: the middle other house holds {Mid(others.Select(r => r.Treasury)):N0}, takes in {Mid(others.Select(r => r.Income)):N0} and clears {Mid(others.Select(r => r.Net)):N0} a year; coin is {Mid(others.Select(r => (long)r.CoinPct))}% of its wealth; {others.Count(r => r.PaysJudgment)} of {others.Count} could pay 1,000 · the player's house holds {Mid(games.Select(g => g.player.Treasury)):N0}, takes in {Mid(games.Select(g => g.player.Income)):N0} and clears {Mid(games.Select(g => g.player.Net)):N0} · the other houses' companies on the float: {Mid(Floats.GetValueOrDefault(year, new()).Select(x => (long)x))}");
        }
        return 0;
    }
}
