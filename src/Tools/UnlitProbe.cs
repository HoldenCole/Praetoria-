using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>unlit: sagas in which the player's first fleet goes into the empty country whenever it is fit to, on the standing order to go on into the dark
/// (docs/UNLIT.md): what it charts, finds, meets, loses and brings home. --dark: with its fires down.</summary>
public static class UnlitProbe
{
    internal static int Run(Options o, bool dark)
    {
        var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir()); int seeds = Math.Max(1, o.Seeds);
        for (ulong seed = o.Seed; seed < o.Seed + (ulong)seeds; seed++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed); GalaxyGrowth.Grow(w, content, o.Size, o.Shape); var tc = new TurnController(w, content); var ctx = new CommandContext(w, new SplitMix64Rng(seed));
            var u = w.Unlit; if (u == null) { Console.WriteLine($"seed {seed}: no empty country"); continue; }
            string mine = w.Protagonist!.HouseId; int first = u.Dark.Count, sent = 0, hulls = 0, reports = 0; var told = new List<string>(); var no = new Dictionary<string, int>(); string start = $"{w.Galaxy!.Shape}, {w.Galaxy.Systems.Count} systems, {first} dark";
            for (int t = 0; t < o.Turns && !w.IsDynastyDead; t++)
            {
                foreach (var i in tc.BeginTurn())
                {
                    if (i.Fired.Def.Conditions.Any(c => c is Praetoria.Core.Events.WorldFlagCondition { Value: true } f && f.Flag.StartsWith("unlit_") && f.Flag is not ("unlit_there" or "unlit_seen_in" or "unlit_many_lost"))) { reports++; told.Add($"{w.Turn}:{i.Fired.Def.Id}"); }
                    var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id);
                }
                var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
                if (w.House(mine) is { } own) { own.Treasury.Helium3 = Math.Max(own.Treasury.Helium3, 30); own.Treasury.Credits = Math.Max(own.Treasury.Credits, 40); }   // a house that pays its way: what is asked here is the voyage
                if (fleet != null)
                {
                    hulls = fleet.Strength;
                    if (!fleet.Moving && !NationSystem.Wild(w, fleet.SystemId) && fleet.Readiness >= 80 && w.Galaxy.Systems.Keys.Where(s => UnlitSystem.Edge(w, s)).OrderBy(s => w.Galaxy.Hops(s, u.Places[0].SystemId)).ThenBy(s => s, StringComparer.Ordinal).FirstOrDefault() is { } next)
                    {
                        var go = new MoveFleetCommand(w.ProtagonistId, fleet.Id, next, content.Fleets, null, FleetSystem.Explore); if (go.Refusal(ctx) is { } why) no[why] = no.GetValueOrDefault(why) + 1; else { go.Execute(ctx); sent++; }
                    }
                    if (dark && !fleet.Dark && GoDarkCommand.Fits(w, fleet)) new GoDarkCommand(w.ProtagonistId, fleet.Id, true, content.Fleets).Execute(ctx);
                }
                if (o.Seeds == 1 && fleet != null) Console.WriteLine($"   year {w.Turn}: {fleet.Name} {fleet.Strength} at {UnlitSystem.Name(w, fleet.SystemId)}{(UnlitSystem.InUnlit(w, fleet.SystemId) ? " (Unlit)" : NationSystem.Wild(w, fleet.SystemId) ? " (wild)" : "")} ready {fleet.Readiness} supply {fleet.Supply} then {fleet.Then} {(fleet.Moving ? "to " + UnlitSystem.Name(w, fleet.DestinationId) : "")}{(fleet.Dark ? " dark" : "")}; {u.Dark.Count} dark; moment {u.Moment} {w.HasFlag(u.Moment)} burial {Praetoria.Core.Events.EventEngine.BurialWaiting(w)} [{string.Join(" ", tc.Briefing.Select(b => b.Fired.Def.Id))}] {ReadinessBook.Short(w, fleet)}");
                if (o.Save is { Length: > 0 } path && !File.Exists(path) && u.Herds.Any(h => h.Heard > 0) && u.Places.Any(p => p.Found > 0) && fleet != null && UnlitSystem.InUnlit(w, fleet.SystemId)) { File.WriteAllText(path, SaveSystem.Serialize(w)); Console.WriteLine($"   saved at year {w.Turn}: {fleet.Name} at {fleet.SystemId}"); }
                tc.EndTurn();
            }
            var h = w.House(mine)!; int wilds = w.Galaxy.Systems.Keys.Count(s => NationSystem.Wild(w, s)), taken = w.Galaxy.Systems.Keys.Count(s => NationSystem.Wild(w, s) && w.PlanetHolder(s) != null);
            Console.WriteLine($"seed {seed} ({start}): sent {sent}; {first - u.Dark.Count} charted; {u.Places.Count(p => p.Found > 0)} of {u.Places.Count} places; lost {u.Lost.Count(l => l.Ours)} of ours, {u.Lost.Count(l => !l.Ours)} of others; exotics {h.Treasury.Exotics}; hulls {hulls}; {reports} reports; {wilds} wild now, {taken} held; lane {(u.BackOpen ? "open" : "shut")}");
            Console.WriteLine("   " + string.Join(" ", told)); foreach (var (why, n) in no) Console.WriteLine($"   refused x{n}: {why}");
        }
        return 0;
    }
}
