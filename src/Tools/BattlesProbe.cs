using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// <c>praetoria battles</c>: how the battles the houses fight are weighed (round 3, the war gamer: "the AI marches into fortresses at
/// readiness 0 to 10 and loses at 98 or 99 in 100"). A passive player, the first answer of every report, the player's battles left to the
/// admiral; every battle fought in the run, by the staff's chance of the side it favoured before a shot was fired: a real battle is one the
/// favourite holds at 80 in 100 or less. Also the attackers' readiness as the notes give it, and who attacked.
/// </summary>
internal static class BattlesProbe
{
    public static int Run(Options o)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var scenarios = o.Scenario is "academy_crucible" or "all" ? new List<string> { "the_old_lion", "the_fallen_house", "the_circling_heir" } : new List<string> { o.Scenario };
        int seeds = Math.Max(1, Math.Min(o.Seeds, 10)), turns = o.Turns > 6 ? o.Turns : 20;
        Console.WriteLine($"=== Battles · {Counted.Starts(scenarios.Count)} × {Counted.Seeds(seeds)} × {turns} years ===");
        var fav = new List<int>(); int lowReady = 0, attackerLost = 0, total = 0, nation = 0;
        var readyRx = new Regex(@"readiness (\d+)");
        foreach (var sid in scenarios)
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, sid), seed);
                w.Difficulty = o.Difficulty; w.BeyondAggression = o.Aggression; w.Beyond = o.Beyond; w.CrisisIntensity = o.Intensity; w.FamilyAutonomy = o.Autonomy;
                var tc = new TurnController(w, content); tc.Fleets.HandBattles = false;
                var seen = new HashSet<string>();
                for (int t = 0; t < turns && !w.IsDynastyDead; t++)
                {
                    foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
                    tc.EndTurn();
                    foreach (var b in w.Battles)
                    {
                        string key = $"{b.Turn}|{b.SystemId}|{b.AttackerId}|{b.DefenderId}"; if (!seen.Add(key)) continue;
                        total++; int f = Math.Max(b.Chance, 100 - b.Chance); fav.Add(f);
                        if (w.Foreign(b.AttackerId) || w.Foreign(b.DefenderId)) nation++;
                        if (b.WinnerId != b.AttackerId) attackerLost++;
                        var att = b.Notes.FirstOrDefault(n => n.StartsWith((w.House(b.AttackerId)?.Name ?? b.AttackerId) + ":", StringComparison.Ordinal));
                        if (att != null && readyRx.Match(att) is { Success: true } m && int.Parse(m.Groups[1].Value) <= 20) lowReady++;
                        if (o.Act) Console.WriteLine($"   y{b.Turn} {b.Place}: {w.House(b.AttackerId)?.Name ?? b.AttackerId} {b.AttackerHulls} on {w.House(b.DefenderId)?.Name ?? b.DefenderId} {b.DefenderHulls}, attacker {b.Chance} in 100, won by {w.House(b.WinnerId)?.Name}; {string.Join(" | ", b.Notes)}"
                            + $" || there after: {string.Join("; ", w.Fleets.Values.Where(f => f.SystemId == b.SystemId && (f.OwnerId == b.AttackerId || f.OwnerId == b.DefenderId)).Select(f => $"{f.Name} ({w.House(f.OwnerId)?.Name}) {f.Strength} r{f.Readiness} '{f.Errand}'"))}");
                    }
                }
            }
        if (total == 0) { Console.WriteLine("   no battles"); return 0; }
        int Band(int lo, int hi) => fav.Count(x => x >= lo && x <= hi);
        Console.WriteLine($"   {total} battles ({nation} against a power from outside) · favourite's chance: 50 to 59 {Band(50, 59)}, 60 to 80 {Band(60, 80)}, 81 to 94 {Band(81, 94)}, 95 to 100 {Band(95, 100)} · real (80 or under) {100 * Band(50, 80) / total}% · attackers at readiness 20 or less {lowReady} · attackers beaten {attackerLost}");
        return 0;
    }
}
