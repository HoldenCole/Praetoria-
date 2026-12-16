using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// rise: how fast talent climbs (the owner, 2026-12-15: "If you have a player that is really good and their character is really good
/// then they shouldn't be held back by some arbitrary rules"). Each start is played down the climber's road (stand for every office,
/// canvass, vote, sit on a bench) three times over with the same dice: the protagonist as written, gifted (an orator, oratory and
/// charisma 6), and brilliant (oratory and charisma 9, the rest of the head's craft 7, Orator and Brilliant). It prints when each first
/// held the ladder's rungs and the consulship, and at every count for consul the house stood in, its votes against the last seat won.
/// It prints; it does not pass or fail.
/// </summary>
internal static class RiseProbe
{
    private sealed class Climb
    {
        public string Label = ""; public int Quaestor = -1, Praetor = -1, Consul = -1, Office = -1, ConsulAge = -1; public bool Ended;
        public List<(int year, int mine, int bar, bool won)> Counts = new();
    }

    private static void Make(World w, string variant)
    {
        var p = w.Protagonist; if (p == null || variant == "plain") return;
        int talk = variant == "brilliant" ? 9 : 6, craft = variant == "brilliant" ? 7 : 0;
        p.Skills["oratory"] = Math.Max(p.Skill("oratory"), talk); p.Skills["charisma"] = Math.Max(p.Skill("charisma"), talk);
        if (craft > 0) foreach (var s in new[] { "law", "administration", "tactics", "leadership", "economics", "intrigue" }) p.Skills[s] = Math.Max(p.Skill(s), craft);
        if (!p.AptitudeTraits.Contains("Orator")) p.AptitudeTraits.Add("Orator");
        if (variant == "brilliant" && !p.AptitudeTraits.Contains("Brilliant")) p.AptitudeTraits.Add("Brilliant");
    }

    public static int Run(Options o)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var starts = o.Scenario is "academy_crucible" or "all" ? new List<string> { "the_new_man", "the_risen_officer" } : new List<string> { o.Scenario };
        int seeds = Math.Max(1, Math.Min(o.Seeds, 12)), years = o.Years > 0 ? o.Years : 40;
        var variants = new[] { "plain", "gifted", "brilliant" };
        Console.WriteLine($"=== How fast talent climbs: {starts.Count} starts, {seeds} games each of {years} years, the climber's road ===\n");
        foreach (var sid in starts)
        {
            var all = variants.ToDictionary(v => v, _ => new List<Climb>());
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                foreach (var v in variants)
                {
                    var r = new Climb { Label = $"{sid} {v} seed {seed}" }; string? mine = null; var consulIds = ElectionSystem.ConsulOffices(content.Offices).Select(d => d.Id).ToHashSet();
                    int lastCount = -1;
                    var res = Scripted.Play(root, content, "climber", sid, seed, years, o, setup: w => { Make(w, v); mine = w.Protagonist?.HouseId; },
                        after: (w, tc) =>
                        {
                            if (mine == null) return;
                            var kin = w.Characters.Values.Where(c => c.HouseId == mine).ToList();
                            if (r.Quaestor < 0 && kin.Any(c => c.Cursus.Contains("quaestor"))) r.Quaestor = w.Turn;
                            if (r.Praetor < 0 && kin.Any(c => c.Cursus.Contains("praetor"))) r.Praetor = w.Turn;
                            if (r.Office < 0 && w.Offices.Any(x => x.HouseId == mine && !consulIds.Contains(x.OfficeId))) r.Office = w.Turn;
                            if (r.Consul < 0 && w.Offices.FirstOrDefault(x => x.HouseId == mine && consulIds.Contains(x.OfficeId)) is { } held)
                            { r.Consul = w.Turn; r.ConsulAge = w.Char(held.CharacterId)?.Age ?? -1; }
                            if (o.Act && w.Protagonist is { Alive: true } me0 && me0.HouseId == mine)
                            {
                                var next = LadderSystem.Next(w, content.Offices, me0); string bar = string.Join(" / ", content.Offices.Rungs.Where(x => !me0.Cursus.Contains(x.Id)).Select(x => x.Id + ": " + (LadderSystem.Bar(w, content.Offices, me0, x) ?? "may stand")));
                                string ladder = string.Join("; ", w.Counts.Where(c => c.Turn == w.Turn - 1 || c.Turn == w.Turn).GroupBy(c => c.RungId).Where(g => g.Any(c => c.HouseId == mine)).Select(g => $"{g.Key}: mine {string.Join("/", g.Where(c => c.HouseId == mine).Select(c => c.Votes + (c.Won ? " won" : "")))}, last seat {g.Where(c => c.Won).Select(c => c.Votes).DefaultIfEmpty(0).Min()}"));
                                string consul = string.Join(", ", w.ConsulCounts.Where(c => c.Turn == w.Turn - 1 || c.Turn == w.Turn).Select(c => $"{c.HouseId}{(c.Suffect ? "*" : "")} {c.Votes}{(c.Won ? " won" : "")}"));
                                if (w.Turn == 1) Console.WriteLine($"  [{r.Label}] deeds: {string.Join(", ", me0.Life?.Deeds.GroupBy(d => d.Kind).Select(g => g.Key + " x" + g.Count()) ?? Array.Empty<string>())}");
                                if (w.ConsulCounts.Any(c => c.Turn == w.Turn - 1 || c.Turn == w.Turn)) Console.WriteLine($"  [{r.Label}] y{w.Turn} chamber {TheHouses.Of(w).Sum(h => tc.Senate.Weight(w, h.Id))}; nominees' merit: {string.Join(", ", w.ConsulCounts.Where(c => c.Turn == w.Turn - 1 || c.Turn == w.Turn).Select(c => $"{c.HouseId} {(w.Char(c.CharacterId) is { } cc ? LadderSystem.Merit(cc) + "/r" + LifeSystem.Renown(cc) + "/age " + cc.Age : "?")}"))}");
                                Console.WriteLine($"  [{r.Label}] y{w.Turn} age {me0.Age} rank {me0.CareerRank} {me0.CareerTrack} merit {LadderSystem.Merit(me0)} renown {LifeSystem.Renown(me0)} cursus {string.Join(",", me0.Cursus)}; next {next?.Id ?? "-"}: {bar}{(ladder.Length > 0 ? " | " + ladder : "")}{(consul.Length > 0 ? " | consul: " + consul : "")}");
                            }
                            var counts = w.ConsulCounts.Where(c => !c.Suffect).ToList();
                            if (counts.Count > 0 && counts[0].Turn != lastCount)
                            {
                                lastCount = counts[0].Turn;
                                if (counts.FirstOrDefault(c => c.HouseId == mine) is { } me)
                                    r.Counts.Add((counts[0].Turn, me.Votes, counts.Where(c => c.Won).Select(c => c.Votes).DefaultIfEmpty(0).Min(), me.Won));
                            }
                        });
                    r.Ended = res.LineEnded; all[v].Add(r);
                    if (o.Act) foreach (var (step, whys) in res.Refused) Console.WriteLine($"  [{r.Label}] refused \"{step}\": {string.Join("; ", whys.OrderByDescending(x => x.Value).Take(4).Select(x => $"{x.Key} ({x.Value})"))}");
                }
            Console.WriteLine($"--- {sid} ---");
            foreach (var v in variants)
            {
                var runs = all[v];
                string Line(string what, Func<Climb, int> f) { var l = runs.Select(f).Where(x => x >= 0).OrderBy(x => x).ToList(); return $"{what} {(l.Count == 0 ? "never" : $"in {l.Count} of {runs.Count}, by year {l[l.Count / 2]}")}"; }
                Console.WriteLine($"  {v,-9} {Line("quaestor", r => r.Quaestor)}; {Line("praetor", r => r.Praetor)}; {Line("an office of the Reach", r => r.Office)}; {Line("consul", r => r.Consul)}"
                    + (runs.Any(r => r.ConsulAge > 0) ? $"; consul at {string.Join(", ", runs.Where(r => r.ConsulAge > 0).Select(r => r.ConsulAge))}" : "") + (runs.Count(r => r.Ended) is > 0 and var e ? $"; line ended in {e}" : ""));
                var stood = runs.SelectMany(r => r.Counts).ToList();
                if (stood.Count > 0)
                    Console.WriteLine($"            stood at {stood.Count} counts, won {stood.Count(c => c.won)}; short of the last seat by {string.Join(", ", stood.Where(c => !c.won).Select(c => c.bar - c.mine).OrderBy(x => x))}");
            }
            Console.WriteLine();
        }
        return 0;
    }
}
