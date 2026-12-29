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
        if (Environment.GetEnvironmentVariable("STIR_SAVE") is { Length: > 0 } path) return Shown(o, content, path);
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
    /// <summary>STIR_SAVE=path: one game with all six under way at once, saved for the windows to be looked at.</summary>
    private static int Shown(Options o, ContentDatabase content, string path)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 5); GalaxyGrowth.Grow(w, content, o.Size, o.Shape); var tc = new TurnController(w, content);
        for (int i = 0; i < 11 || w.League == null && i < 20; i++) { foreach (var b in tc.BeginTurn().ToList()) if (tc.Offer(b).LastOrDefault(x => x.Available) is { } c) tc.Resolve(b, c.Choice.Id); tc.EndTurn(); }
        tc.BeginTurn(); var mine = w.House(w.Protagonist!.HouseId)!; mine.Treasury.Credits = 90; mine.Treasury.Manpower = 40; w.PoolsFor(w.ProtagonistId).Influence = 8; var others = Deeds.Reach(w).Where(h => h.Id != mine.Id && h.Id != Deeds.Chair(w)?.Id).ToList();
        w.Guest = null; GuestSystem.Comes(w, "admiral"); w.Guest!.Since = w.Turn + 1; w.Banding = null; foreach (var h in others) if (BandSystem.Open(w, h).FirstOrDefault(x => x.Signers.Count >= 3) is { Signers: not null } x) { BandSystem.Sign(w, h, x.Signers, x.Law.Id, x.Option.Id); break; }
        if (w.Murmur == null) { MurmurSystem.Begin(w, others[1], Economy.HeadOf(w, others[1])!, "sword", ""); w.Murmur!.Stage = 2; w.Murmur.Heat = 63; w.Murmur.Friends = others.Skip(2).Take(2).Select(h => h.Id).ToList(); }
        if (w.Hunter == null) HunterSystem.Hire(w, others[0]); foreach (var t in w.Towns) w.Unlit?.Dark.Remove(t.SystemId);
        SaveSystem.Save(w, path); Console.WriteLine($"saved year {w.Turn}: towns {string.Join(", ", w.Towns.Select(t => t.Name + " " + t.SystemId + " " + t.Stage))}; league {w.League?.Name}"); return 0;
    }
    private static readonly HashSet<string> Ids = ReadIds();
    private static HashSet<string> ReadIds()
    {
        using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "events", "stirrings.json"))); return d.RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal);
    }
}
