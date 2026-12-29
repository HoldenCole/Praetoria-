using System.Diagnostics;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>How often each of the things that stir of themselves comes, and what comes of it (docs/STIRRINGS.md), in several games of several starts with a player who takes the first open answer (or, with
/// STIR_PICK=last, the last one). STIR_VERBOSE=1 prints each report as it is told. It prints; it does not pass or fail.</summary>
internal static class StirringsProbe
{
    public static int Run(Options o)
    {
        int years = int.TryParse(Environment.GetEnvironmentVariable("STIR_YEARS"), out int y) ? y : 40; bool last = Environment.GetEnvironmentVariable("STIR_PICK") == "last", loud = Environment.GetEnvironmentVariable("STIR_VERBOSE") == "1"; var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        foreach (var start in (Environment.GetEnvironmentVariable("STIR_STARTS") ?? "the_old_lion,the_new_man,the_imperial_court").Split(','))
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var clock = Stopwatch.StartNew(); var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), seed); GalaxyGrowth.Grow(w, content, o.Size, o.Shape); var tc = new TurnController(w, content); var told = new Dictionary<string, int>(StringComparer.Ordinal); var lines = new List<string>(); int played = 0; int log = 0;
                for (int i = 0; i < years && w.Protagonist is { Alive: true }; i++, played++)
                {
                    foreach (var b in tc.BeginTurn().ToList())
                    {
                        if (b.Fired.Def.Id is var id && Ids.Contains(id)) { told[id] = told.GetValueOrDefault(id) + 1; lines.Add($"y{w.Turn} {id}"); if (loud) { var ctx = new EvalContext(w, b.Fired.Binding, new Praetoria.Core.Rng.SplitMix64Rng(0), content); Console.WriteLine($"  y{w.Turn} {id}: {TextRenderer.Substitute(content.Texts[id].BodyOf(b.Fired.Version), ctx)}"); foreach (var ch in tc.Offer(b)) Console.WriteLine($"      [{(ch.Available ? "x" : " ")}] {ch.Choice.Id}: {ChoiceStakes.Of(ch.Choice, ctx, w.Protagonist!)}{(ch.Available ? "" : " | " + ChoiceStakes.Unmet(ch.Choice, ctx))}"); } }
                        var open = tc.Offer(b).Where(x => x.Available).ToList(); var c = last ? open.LastOrDefault() : open.FirstOrDefault(); if (c != null) tc.Resolve(b, c.Choice.Id);
                    }
                    tc.EndTurn();
                }
                Console.WriteLine($"{start} {seed}: {played} years, {clock.Elapsed.TotalSeconds:0}s; guests {w.Counter("guests")}, habits {w.WorldCounters.Where(k => k.Key.StartsWith(CompanyHabits.CaughtKey)).Sum(k => k.Value)}, sheets {w.Counter(BandSystem.CountKey)}, murmurs {w.Counter(MurmurSystem.CountKey)}, civil wars {w.Counter("civil_wars")}, states {w.Counter("polities_founded")}, captains {w.Counter("hunters")}, towns {w.Counter("towns")} ({w.Towns.Count} now, {w.Towns.Count(t => t.Stage == 3)} free{(w.League is { } l ? $", {l.Name}: {(l.Settled.Length > 0 ? l.Settled : "not settled")}" : "")})");
                Console.WriteLine("   " + string.Join(", ", lines));
            }
        return 0;
    }
    private static readonly HashSet<string> Ids = ReadIds();
    private static HashSet<string> ReadIds()
    {
        using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "events", "stirrings.json"))); return d.RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal);
    }
}
