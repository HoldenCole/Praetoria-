using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>A save with a war at its height in it, for the browser scripts and for looking at the war's windows without playing fifteen years first:
/// <c>warsave --scenario the_old_lion --save out.json --turns 1..4 --shape storm|held|sky</c>. storm: the house's own landing waits. held: one against its world. sky: a battle waits.</summary>
internal static class WarSave
{
    public static int Run(Options o)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root); string start = o.Scenario is "academy_crucible" or "" ? "the_old_lion" : o.Scenario;
        for (ulong seed = o.Seed; seed < o.Seed + 12; seed++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, start), seed); var tc = new TurnController(w, content); tc.Fleets.HandBattles = true;
            for (int t = 0; t < 3; t++) { foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); } tc.EndTurn(); }
            tc.BeginTurn(); string me = w.Protagonist!.HouseId; var foe = w.Houses.Values.Where(h => h.Id != me && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet && x.SystemId.Length > 0) && w.Fleets.Values.Any(f => f.OwnerId == h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
            if (foe == null || w.HoldingsOf(me).FirstOrDefault(x => x.IsPlanet) is not { } home) continue; var mine = w.Fleets.Values.Where(f => f.OwnerId == me).OrderByDescending(f => f.Strength).FirstOrDefault(); var theirs = w.Fleets.Values.Where(f => f.OwnerId == foe.Id).OrderByDescending(f => f.Strength).First(); if (mine == null) continue;
            tc.Fleets.DeclareWar(w, me, foe.Id); w.House(me)!.Treasury.Manpower = foe.Treasury.Manpower = 80; w.House(me)!.Treasury.Credits += 60; string shape = o.Shape is "held" or "sky" ? o.Shape : "storm"; var target = shape == "held" ? home : w.HoldingsOf(foe.Id).First(x => x.IsPlanet && x.SystemId.Length > 0);
            foreach (var f in new[] { mine, theirs }) { f.Ships.Clear(); foreach (var (k, n) in new[] { ("cruiser", 3), ("frigate", 3), ("corvette", 3) }) f.Ships[k] = o.Shape == "held" ? n * 3 : n; f.Recount(); f.Readiness = 95; f.Supply = 100; f.DestinationId = ""; f.Route.Clear(); f.Eta = 0; f.SystemId = target.SystemId; }
            if (shape != "sky")
            {
                foreach (var f in w.Fleets.Values.Where(f => f != mine && f != theirs && (f.OwnerId == me || f.OwnerId == foe.Id)).ToList()) w.Fleets.Remove(f.Id); (shape == "storm" ? theirs : mine).SystemId = shape == "storm" ? home.SystemId : w.HoldingsOf(foe.Id).First(x => x.IsPlanet).SystemId;
                w.Sieges[target.Id] = new Siege { HoldingId = target.Id, BesiegerId = shape == "storm" ? me : foe.Id, Turns = 2, Required = 5, Way = shape == "storm" ? FleetSystem.Storm : "" };
            }
            tc.EndTurn(); tc.BeginTurn();
            if (shape == "held") foreach (var b in w.Joined.ToList()) tc.Fleets.LeaveToAdmiral(w, b);   // a levy of the house's own came up to fight for the sky first
            if (shape == "sky" ? w.Joined.Count == 0 : w.Landings.Count == 0) { Console.WriteLine($"seed {seed}: " + string.Join(" / ", w.News.TakeLast(60).Where(n => n.Text.Contains(target.Name)).TakeLast(3).Select(n => n.Text))); continue; }
            foreach (var kind in shape == "sky" ? new[] { Ruses.Signals, Ruses.Feint } : shape == "storm" ? new[] { Ruses.Gate, Ruses.Yard } : new[] { Ruses.Orders, Ruses.Lanterns })
                if (Ruses.Targets(w, kind, foe.Id) is { Count: > 0 } at) { var r = Ruses.Lay(w, me, kind, foe.Id, kind == Ruses.Gate ? target.Id : at[0].Id, "", Ruses.Leads(w, me).FirstOrDefault()?.Id ?? ""); r.Ready = w.Turn; r.Works = 40; }
            File.WriteAllText(o.Save ?? "war.json", tc.SaveMidYear()); Console.WriteLine($"{start}, seed {seed}, year {w.Turn}: {(shape == "sky" ? "a battle at " + w.Joined[0].Place : $"a landing at {w.Landings[0].Place}, {LandingProse.Mine(w, w.Landings[0])} in 100")}, written to {o.Save ?? "war.json"}"); return 0;
        }
        Console.WriteLine("no such war came of it"); return 1;
    }
}
