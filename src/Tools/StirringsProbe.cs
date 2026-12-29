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
                    if (i > 1 && w.House(w.Protagonist!.HouseId) is { } seatOf)   // a council, as anybody's would be: every empty post filled by whoever is best at it
                        foreach (var role in HouseholdSystem.Roles.Where(r => seatOf.Duties.All(d => d.Role != r)))
                            if (w.LivingCharacters().Where(m => m.HouseId == seatOf.Id && m.Age >= 18 && m.Id != w.ProtagonistId && seatOf.Duties.All(d => d.HolderId != m.Id)).OrderByDescending(m => HouseholdSystem.Fit(m, role)).ThenBy(m => m.Id, StringComparer.Ordinal).FirstOrDefault() is { } who) seatOf.Duties.Add(new Duty { Role = role, HolderId = who.Id, Since = w.Turn });
                    var opened = tc.BeginTurn().ToList(); if (loud) Console.WriteLine($"y{w.Turn} waiting: {string.Join(" ", Deeds.Due(w))}; could go to a hall {HallSystem.CouldGo(w).Count}");
                    foreach (var b in opened)
                    {
                        if (b.Fired.Def.Id is var id && Ids.Contains(id)) { told[id] = told.GetValueOrDefault(id) + 1; lines.Add($"y{w.Turn} {id}"); if (loud) { var ctx = new EvalContext(w, b.Fired.Binding, new Praetoria.Core.Rng.SplitMix64Rng(0), content); Console.WriteLine($"  y{w.Turn} {id}: {TextRenderer.Substitute(content.Texts[id].BodyOf(b.Fired.Version), ctx)}"); foreach (var ch in tc.Offer(b)) Console.WriteLine($"      [{(ch.Available ? "x" : " ")}] {ch.Choice.Id}: {ChoiceStakes.Of(ch.Choice, ctx, w.Protagonist!)}{(ch.Available ? "" : " | " + ChoiceStakes.Unmet(ch.Choice, ctx))}"); } }
                        var open = tc.Offer(b).Where(x => x.Available).ToList(); var c = last ? open.LastOrDefault() : open.FirstOrDefault(); if (c != null) tc.Resolve(b, c.Choice.Id);
                    }
                    tc.EndTurn();
                }
                Console.WriteLine($"{start} {seed}: {played} years, {clock.Elapsed.TotalSeconds:0}s; guests {w.Counter("guests")}, habits {w.WorldCounters.Where(k => k.Key.StartsWith(CompanyHabits.CaughtKey)).Sum(k => k.Value)}, sheets {w.Counter(BandSystem.CountKey)}, murmurs {w.Counter(MurmurSystem.CountKey)}, civil wars {w.Counter("civil_wars")}, states {w.Counter("polities_founded")}, captains {w.Counter("hunters")}, towns {w.Counter("towns")} ({w.Towns.Count} now, {w.Towns.Count(t => t.Stage == 3)} free{(w.League is { } l ? $", {l.Name}: {(l.Settled.Length > 0 ? l.Settled : "not settled")}" : "")})");
                Console.WriteLine($"   purses {string.Join(" ", w.EstatePurses.Select(x => x.Key + " " + x.Value.Money + "/" + PolicySystem.Approval(w, w.Protagonist?.HouseId ?? "", x.Key) + " " + x.Value.Did))}; council quarrel {w.CouncilQuarrel}; picket {w.Picket?.Name} {w.Picket?.State} crew {w.Picket?.Crew} stores {w.Picket?.Stores}" + (w.Berth is { } bt ? $"; berth {bt.State} rung {bt.Rung} noticed {bt.Noticed} crew {bt.Crew}\n      " + string.Join("\n      ", bt.Record) : ""));
                Console.WriteLine($"   kinds held {w.HoldingsOf(w.Protagonist?.HouseId ?? "").Count(h => h.IsPlanet && WorldKinds.Of(w, h.SystemId) != null)} of {w.HoldingsOf(w.Protagonist?.HouseId ?? "").Count(h => h.IsPlanet)}, in all {w.Galaxy!.Systems.Keys.Count(s => WorldKinds.Of(w, s) != null)} of {w.Galaxy.Systems.Count}; leave {string.Join(" ", w.Passages.Select(p => p.NationId + ":" + p.Kind))} bargains {w.Counter("pass_bargains")} nations {string.Join(" ", w.Nations.Where(n => n.OnMap).Select(n => n.Id + " " + n.Disposition + "/" + PassageSystem.Times(w, n)))}; halls {string.Join(" ", w.Halls.Select(h => h.Id + " " + h.Regard + "/" + h.Members.Count + "/" + h.With))}");
                if (w.Speaker is { } sp) Console.WriteLine($"   speaker of {sp.RegionId}: got {string.Join(" ", sp.Got)}, refused {sp.Refused}, shut {sp.Shut}, regard {sp.Regard}, seat with {sp.SeatWith}"); if (w.Vast is { } vw) Console.WriteLine($"   vast {vw.Id} at {vw.SystemId} {vw.State} stage {vw.Stage} feeling {vw.Feeling} given {vw.Given}: {string.Join(" | ", vw.Log)}");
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
        // the council, the purses and the station (docs/CABINET.md, ESTATES.md, PICKET.md)
        foreach (var role in HouseholdSystem.Roles) if (mine.Duty(role) == null && w.LivingCharacters().FirstOrDefault(c => c.HouseId == mine.Id && c.Age >= 18 && c.Id != w.ProtagonistId && mine.Duties.All(d => d.HolderId != c.Id)) is { } sits) mine.Duties.Add(new Duty { Role = role, HolderId = sits.Id, Since = w.Turn });
        var two = CabinetSystem.Seats(w, mine); if (two.Count > 2) { RegardBook.Move(w, two[0].Who.Id, two[1].Who.Id, -90, RegardBook.Office); RegardBook.Move(w, two[1].Who.Id, two[0].Who.Id, -90, RegardBook.Office); RegardBook.Move(w, two[1].Who.Id, two[2].Who.Id, 90, RegardBook.Office); RegardBook.Move(w, two[2].Who.Id, two[1].Who.Id, 90, RegardBook.Office); }
        if (w.CouncilQuarrel == null) { w.WorldCounters["council_quarrel_last"] = 0; CabinetSystem.Tick(w); }
        if (w.EstatePurses.TryGetValue("merchants", out var ledger)) { ledger.Money = 60; w.EstateMeans = new EstateIntent { Estate = "merchants", Way = "against", Since = w.Turn }; }
        if (w.Picket == null) PicketSystem.Tick(w);
        if (w.Picket is { } lamp) { if (lamp.State == "dark") { lamp.State = "standing"; lamp.Crew = 35; lamp.Stores = 20; } lamp.Warned = true; lamp.Due = w.Turn + 2; w.Unlit?.Dark.Remove(lamp.SystemId); Console.WriteLine($"picket {lamp.Name} at {lamp.SystemId}"); }
        // the batch of the far worlds (docs/WORLD_KINDS.md, PASSAGE.md, HALLS.md, SPEAKER.md, VAST_WORK.md)
        var odd = w.HoldingsOf(mine.Id).FirstOrDefault(h => h.IsPlanet && WorldKinds.Of(w, h.SystemId) != null) ?? w.Holdings.Values.Where(h => h.IsPlanet && WorldKinds.Of(w, h.SystemId) != null && w.OfTheReach(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).First(); odd.OwnerId = mine.Id;
        if (WorldKinds.Trouble(w, odd.Id) == null) w.WorldTroubles.Add(new WorldTrouble { HoldingId = odd.Id, Kind = WorldKinds.Of(w, odd.SystemId)!.Id, Since = w.Turn });
        int keep = w.Turn; for (int i = 0; i < 40 && (w.Speaker == null || w.Vast == null); i++) { w.Turn = keep + i; SpeakerSystem.Tick(w); VastSystem.Tick(w); } w.Turn = keep; if (w.Speaker is { } voice) voice.Since = voice.AskedIn = keep; if (w.Vast is { } big) { big.Since = keep - 6; big.Taken = keep; big.Stage = 3; big.Done = 1; big.Feeling = -22; big.Log.Clear(); big.Log.Add($"Year {keep - 6}: begun."); }
        if (w.Halls.Count == 0) HallSystem.Tick(w); if (w.Halls.Count > 1) w.Halls[1].Regard = 62; var nation = PassageSystem.Skies(w).FirstOrDefault(); if (nation != null) { w.WorldCounters["pass_insults:" + nation.Id] = 1; w.WorldCounters["pass_offer:" + nation.Id] = w.Turn; }
        Console.WriteLine($"odd world {odd.Name} at {odd.SystemId}; vast at {w.Vast?.SystemId}; halls at {string.Join(" ", w.Halls.Select(h => h.SystemId))}; nation {nation?.Id} at {(nation == null ? "" : w.HoldingsOf(nation.HouseId).FirstOrDefault()?.SystemId)}");
        SaveSystem.Save(w, path); Console.WriteLine($"saved year {w.Turn}: towns {string.Join(", ", w.Towns.Select(t => t.Name + " " + t.SystemId + " " + t.Stage))}; league {w.League?.Name}"); return 0;
    }
    private static readonly HashSet<string> Ids = ReadIds();
    private static HashSet<string> ReadIds()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in new[] { "stirrings.json", "stations.json", "far_worlds.json" }) { using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "events", file))); foreach (var e in d.RootElement.GetProperty("events").EnumerateArray()) ids.Add(e.GetProperty("id").GetString()!); }
        return ids;
    }
}
