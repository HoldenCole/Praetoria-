using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The empty country and what is in it (docs/UNLIT.md). The wilds are dark on the player's map until a ship of the house has been there. There are named places to find.
/// Animals live in the unlit part of them: they want nothing and take no side, they are drawn to heat, and they keep off the lit lanes. A fleet that lets its fires go down is passed
/// by. Deterministic and RNG-free; a written chart, and a saga begun before there was an empty country, have none of it.
/// </summary>
public static class UnlitSystem
{
    public const string ThereFlag = "unlit_there", VoyageFlag = "unlit_voyage", HomeFlag = "unlit_home", LostFlag = "unlit_never_home", MetFlag = "unlit_met", PassedFlag = "unlit_passed", PlacePrefix = "unlit_at:", ManyLostFlag = "unlit_many_lost", InsideFlag = "unlit_seen_in", ShutterFlag = "unlit_knows_shutter";
    /// <summary>On whoever commands the fleet that is in there.</summary>
    public const string CaptainChar = "unlit_captain";
    public static readonly string[] Acts = { "lost", "guns", "dark", "run", "chart", "hold", "hulls", "back", "shutter" };
    /// <summary>How many lanes off heat is felt; how many lanes they go in a year; how much slower a fleet with its fires down is; how long a sounding of them stays on the map.</summary>
    public const int Feels = 4, Goes = 2, HeardYears = 3;
    /// <summary>What a jump takes a fleet with its fires down, in hundredths; and once the house knows the count of the shutter, so that it need not stop dead.</summary>
    public const int DarkPct = 200, ShutterPct = 150;
    /// <summary>What an unlit star is called on the player's map and in a fleet's orders.</summary>
    public const string Uncharted = "An uncharted star";

    public static Unlit? Of(World w) => w.Unlit is { } u && w.Galaxy?.Region(OpenCountry.Unlit) != null ? u : null;
    public static bool InUnlit(World w, string systemId) => w.Galaxy?.System(systemId)?.RegionId == OpenCountry.Unlit;
    public static bool IsDark(World w, string systemId) => w.Unlit is { } u && u.Dark.Contains(systemId);
    /// <summary>A star nobody of the house has been to, with a lane to one it knows: as far into the dark as an order can send a ship.</summary>
    public static bool Edge(World w, string systemId) => IsDark(w, systemId) && w.Galaxy!.Neighbors(systemId).Any(n => !w.Unlit!.Dark.Contains(n));
    /// <summary>The systems a house's course may not run through because it does not know them: for the player's house, the dark. No other house's charts are kept.</summary>
    public static HashSet<string>? Unknown(World w, string houseId) => w.Unlit is { Dark.Count: > 0 } u && houseId == w.Protagonist?.HouseId ? u.Dark : null;
    /// <summary>A system's name as the house knows it.</summary>
    public static string Name(World w, string systemId) => IsDark(w, systemId) ? Uncharted : w.Galaxy?.System(systemId)?.Name ?? systemId;
    /// <summary>The same in the middle of a sentence: "an uncharted star".</summary>
    public static string Mid(World w, string systemId) => IsDark(w, systemId) ? "an uncharted star" : w.Galaxy?.System(systemId)?.Name ?? systemId;
    public static WildPlace? PlaceAt(World w, string systemId) => Of(w)?.Places.FirstOrDefault(p => p.SystemId == systemId && p.Found > 0);

    private static uint Sum(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; h ^= h >> 13; h *= 0x5bd1e995; return h ^ (h >> 15); }

    // ---- as a game begins ----

    /// <summary>Lay out what there is to find, once for a map.</summary>
    public static void Open(World w, ContentDatabase content)
    {
        if (w.Unlit != null || w.Galaxy is not { } g || g.Region(OpenCountry.Unlit) == null || content.Growth.Places.Count == 0) return;
        string salt = w.RngState.ToString(); var u = w.Unlit = new Unlit(); var wild = NationSystem.Wilds(w); wild.UnionWith(OpenCountry.Regions(g, content).SelectMany(r => g.SystemsIn(r)).Select(s => s.Id));
        foreach (var nation in content.Nations.Defs.SelectMany(d => d.Worlds)) if (g.System(nation.System) is { } ns) wild.RemoveWhere(s => g.System(s)!.RegionId == ns.RegionId);   // the nations are not on the map yet when it is laid
        foreach (var s in wild) if (InUnlit(w, s) || (!g.OnRoad(s) && g.Neighbors(s).All(wild.Contains))) u.Dark.Add(s);   // the lit way, and what can be seen from a settled world
        var free = u.Dark.OrderBy(s => Sum(salt + s)).ToList(); var deep = free.Where(s => InUnlit(w, s)).ToList(); var outer = free.Where(s => !InUnlit(w, s)).ToList();
        Back(w, u, g, wild, free);
        foreach (var p in content.Growth.Places)
        {
            var from = p.Where == "edge" ? deep.Where(s => g.Neighbors(s).Any(n => !InUnlit(w, n))).ToList() : p.Where == "unlit" ? deep : p.Where == "back" ? (u.BackA.Length > 0 ? new List<string> { u.BackA } : new List<string>()) : outer.Count > 0 ? outer : deep;
            // each as far as may be from the others, so that no one voyage finds them all
            var at = from.Where(s => !u.Places.Any(x => x.SystemId == s) && (p.Where == "back" || s != u.BackA)).Take(12).OrderByDescending(s => Math.Min(4, u.Places.Select(x => g.Hops(s, x.SystemId)).Where(h => h > 0).DefaultIfEmpty(9).Min())).FirstOrDefault(); if (at == null) continue;
            u.Places.Add(new WildPlace { Id = p.Id, Name = p.Name, Says = p.Says, SystemId = at });
        }
        u.Names = content.Growth.Ships.OrderBy(s => Sum(salt + "ship" + s)).ToList();
        var lair = deep.Where(s => Home(w, g, s)).ToList(); int herds = Math.Clamp(deep.Count / 9, 3, 7);
        for (int i = 0; i < herds && lair.Count > 0; i++) u.Herds.Add(new Herd { Id = "herd_" + i, SystemId = lair[(i * 7) % lair.Count], Count = 1 + (int)(Sum(salt + i) % 3) });
        WriteFlags(w);
    }

    /// <summary>The lane nobody charted: from an unseen star to a held one that is near it in the sky and far from it by the lanes, and not the player's own.</summary>
    private static void Back(World w, Unlit u, Galaxy.Galaxy g, HashSet<string> wild, List<string> free)
    {
        string mine = w.Protagonist?.HouseId ?? ""; double Far(string a, string b) { var (p, q) = (g.Systems[a], g.Systems[b]); return Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)); }
        var held = g.Systems.Keys.Where(s => !wild.Contains(s) && s != g.Capital && w.PlanetHolder(s) != mine).ToList();
        foreach (var (a, b, _) in free.SelectMany(a => held.Select(b => (a, b, d: Far(a, b)))).OrderBy(x => x.d).ThenBy(x => x.a, StringComparer.Ordinal).ThenBy(x => x.b, StringComparer.Ordinal).Take(400))
            if (g.Hops(a, b) >= 7) { u.BackA = a; u.BackB = b; return; }
    }

    // ---- the year ----

    /// <summary>The year turns, after the fleets have moved and fought: what the house's ships have seen, who has found whom, and which report is due.</summary>
    public static void Tick(World w)
    {
        foreach (var c in w.Characters.Values) c.Flags.Remove(CaptainChar);
        if (Of(w) is not { } u || w.Galaxy is not { } g || w.Protagonist?.HouseId is not { } mine) return;
        w.WorldFlags.RemoveWhere(f => f == u.Moment && f.Length > 0); u.Moment = ""; u.MomentFleet = ""; var wild = NationSystem.Wilds(w);
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine && !f.IsAway && f.Strength > 0 && f.SystemId.Length > 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList(); int before = u.Dark.Count;
        foreach (var f in ours)
            foreach (var at in f.Track.Select(t => t.SystemId).Append(f.SystemId).Distinct().ToList())
            {
                See(w, at);
                foreach (var p in u.Places) if (p.Found == 0 && (p.SystemId == at || g.Neighbors(at).Contains(p.SystemId))) {   // one lane off is near enough to see there is something there, and a boat goes over
                     p.Found = w.Turn; w.Tell("good", $"{f.Name} found something at {g.System(p.SystemId)!.Name}: {p.Name}", "galaxy:" + p.SystemId); w.Log($"{f.Name} came on {Counted.Mid(p.Name)} at {g.System(p.SystemId)!.Name}, where no chart had anything."); }
            }
        int charted = before - u.Dark.Count; if (charted > 0) w.Tell("good", $"{Counted.Of(charted, "star")} of the empty country {(charted == 1 ? "is" : "are")} on your charts that {(charted == 1 ? "was" : "were")} not", "galaxy:" + (ours.FirstOrDefault(f => wild.Contains(f.SystemId) || f.Track.Any(t => wild.Contains(t.SystemId))) ?? ours[0]).SystemId);   // a fleet at the edge sees two lanes in, and need not have been in the wilds itself
        foreach (var f in ours) if (f.Dark && !wild.Contains(f.SystemId) && !(f.Moving && wild.Contains(f.DestinationId))) { f.Dark = false; w.Tell("good", $"{f.Name} is out of the dark, and has lit its fires again", "galaxy:" + f.SystemId); }
        Sail(w, u, ours, charted); Roam(w, u, g, wild, ours); Ledger(w, u);
        // one report a year of it, the most pressing: they have found you, then what was found, then the ship that is home, then word from inside
        if (u.Moment.Length == 0 && u.Places.FirstOrDefault(p => p.Found > 0 && !p.Told) is { } next) { u.Moment = PlacePrefix + next.Id; bool By(string s) => s == next.SystemId || g.Neighbors(s).Contains(next.SystemId); u.MomentFleet = ours.FirstOrDefault(f => By(f.SystemId))?.Id ?? ours.FirstOrDefault(f => f.Track.Any(t => By(t.SystemId)))?.Id ?? ""; }
        if (u.Voyage is { } v)
        {
            if (u.Moment.Length == 0) { u.Moment = !v.Over ? w.Turn > v.Began ? VoyageFlag : "" : w.Fleets.ContainsKey(v.FleetId) ? HomeFlag : LostFlag; u.MomentFleet = v.FleetId; }
        }
        if (u.Moment.Length > 0) w.WorldFlags.Add(u.Moment);
        WriteFlags(w); Facts(w, u); if (w.Fleets.TryGetValue(u.MomentFleet, out var of) && Commander(w, of) is { } who) who.Flags.Add(CaptainChar);
    }
    /// <summary>A ship of the house is at a system: it, and all that lies within two lanes of it, are on the charts.</summary>
    public static void See(World w, string systemId) { if (w.Unlit is not { } u || w.Galaxy is not { } g) return; u.Dark.Remove(systemId); foreach (var n in g.Neighbors(systemId)) { u.Dark.Remove(n); foreach (var m in g.Neighbors(n)) u.Dark.Remove(m); } }
    /// <summary>The nearest star to a fleet that nobody of its house has been to, or null where there is none it can come to.</summary>
    public static string? Next(World w, Fleet f)
    {
        if (Of(w) is not { } u || w.Galaxy is not { } g) return null; var far = new Dictionary<string, int> { [f.SystemId] = 0 }; var q = new Queue<string>(); q.Enqueue(f.SystemId); string? first = null;
        while (q.Count > 0)
        {
            var s = q.Dequeue(); if (first != null && far[s] > far[first]) break;   // one of the Unlit's own is worth a lane more
            foreach (var n in g.Neighbors(s).OrderBy(n => n, StringComparer.Ordinal)) { if (!far.TryAdd(n, far[s] + 1)) continue; if (!u.Dark.Contains(n)) q.Enqueue(n); else if (InUnlit(w, n)) return n; else first ??= n; }
        }
        return first;
    }
    private static Character? Commander(World w, Fleet f) => new[] { f.AdmiralId, f.CaptainId }.Select(id => id.Length > 0 ? w.Char(id) : null).FirstOrDefault(c => c?.Alive == true && c.Id != w.ProtagonistId);

    /// <summary>The voyage: begun when a fleet of the house is in the Unlit, or in the wilds with orders to go on into the dark; over when it is out of the wilds, or is no more.</summary>
    private static void Sail(World w, Unlit u, List<Fleet> ours, int charted)
    {
        if (u.Voyage is { Over: false } v)
        {
            var f = ours.FirstOrDefault(x => x.Id == v.FleetId); v.Charted += charted;
            if (f == null) { v.Over = true; Lose(w, u, v.FleetName, true); }
            else if (!NationSystem.Wild(w, f.SystemId))
            {
                v.Over = true; if (v.Exotics > 0 && w.House(f.OwnerId) is { } h) { h.Treasury.Add(Resource.Exotics, v.Exotics); w.Tell("good", $"{f.Name} is home from the empty country with {v.Exotics} exotics aboard", "galaxy:" + f.SystemId); }
                w.Log($"{f.Name} came home from the empty country after {Counted.Years(Math.Max(1, w.Turn - v.Began))}, with {Counted.Hulls(f.Strength)} of the {v.Hulls} that went in.");
            }
            else v.Exotics += InUnlit(w, f.SystemId) ? 1 + charted / 2 : charted / 4;   // there is little enough where others may have been
        }
        else if (u.Voyage == null && ours.FirstOrDefault(x => InUnlit(w, x.SystemId) || (x.Then == FleetSystem.Explore && NationSystem.Wild(w, x.SystemId))) is { } f)
        {
            u.Voyage = new UnlitVoyage { FleetId = f.Id, FleetName = f.Name, Captain = Commander(w, f)?.Name ?? "", Began = w.Turn, Hulls = f.Strength, Charted = charted };
            w.Log($"{f.Name} went past the last lamp with {Counted.Hulls(f.Strength)}, and was not looked for soon.");
        }
    }

    /// <summary>Whether they will go to a system: never on a lit way, and never beside a settled world.</summary>
    private static bool Home(World w, Galaxy.Galaxy g, string s) => !g.OnRoad(s) && (InUnlit(w, s) || (NationSystem.Wild(w, s) && g.Neighbors(s).All(n => NationSystem.Wild(w, n))));

    /// <summary>What a fleet gives off: its engines, and one ship is still a fire in an empty room.</summary>
    public static int Heat(Fleet f) => f.Dark || f.LaidUp ? 0 : 4 + f.Strength;

    /// <summary>They move, each toward the most heat it can feel, or adrift where it feels none; and find what they find.</summary>
    private static void Roam(World w, Unlit u, Galaxy.Galaxy g, HashSet<string> wild, List<Fleet> ours)
    {
        var fires = w.Fleets.Values.Where(f => !f.IsAway && f.SystemId.Length > 0 && f.Strength > 0 && wild.Contains(f.SystemId) && Heat(f) > 0).GroupBy(f => f.SystemId).ToDictionary(x => x.Key, x => x.Sum(Heat));
        foreach (var h in u.Herds)
        {
            var back = new Dictionary<string, string> { [h.SystemId] = "" }; var q = new Queue<string>(); var far = new Dictionary<string, int> { [h.SystemId] = 0 }; q.Enqueue(h.SystemId);
            while (q.Count > 0) { var s = q.Dequeue(); if (far[s] >= Feels) continue; foreach (var n in g.Neighbors(s)) if (!far.ContainsKey(n) && (Home(w, g, n) || fires.ContainsKey(n) && !g.OnRoad(n) && wild.Contains(n))) { far[n] = far[s] + 1; back[n] = s; q.Enqueue(n); } }
            string to = "", was = h.SystemId; bool scared = h.Away > w.Turn;
            if (scared) to = far.Keys.OrderByDescending(s => far[s] - (fires.ContainsKey(s) ? 9 : 0)).ThenBy(s => s, StringComparer.Ordinal).First();
            else if (far.Keys.Where(fires.ContainsKey).OrderByDescending(s => fires[s] / (1.0 + far[s])).ThenBy(s => s, StringComparer.Ordinal).FirstOrDefault() is { } hot) to = hot;
            else { var near = g.Neighbors(h.SystemId).Where(s => far.ContainsKey(s) && Home(w, g, s)).ToList(); uint roll = Sum(h.Id + ":" + w.Turn + ":" + h.SystemId); if (near.Count > 0 && roll % 100 < 60) to = near[(int)(roll / 100 % near.Count)]; }
            if (to.Length > 0 && to != h.SystemId)
            {
                var way = new List<string>(); for (string s = to; s != h.SystemId; s = back[s]) way.Insert(0, s); int go = Math.Min(Goes, way.Count);
                // heard before it is seen: the first time, it stops a lane short
                if (h.Heard == 0 && ours.Any(f => f.SystemId == way[go - 1])) go--; if (go > 0) h.SystemId = way[go - 1];
            }
            var here = ours.Where(f => f.SystemId == h.SystemId || (f.Dark && f.SystemId == was)).ToList(); bool known = h.Heard > 0;   // one that is dark is gone by whether they come or go
            foreach (var f in ours) if (f.SystemId == h.SystemId || g.Neighbors(f.SystemId).Contains(h.SystemId))
            {
                if (h.Heard != w.Turn && !here.Contains(f)) { w.Tell("bad", $"The crews of {f.Name} hear singing through the hull, from {Name(w, h.SystemId)}, one lane off", "galaxy:" + f.SystemId); if (!known) w.Log($"The crews of {f.Name} heard something sing through the hull, where there was nothing to sing."); }
                h.Heard = w.Turn; h.HeardAt = h.SystemId;
            }
            foreach (var f in here)
            {
                if (Heat(f) == 0) { if (u.Passed == 0) { u.Passed = w.Turn; u.Moment = PassedFlag; u.MomentFleet = f.Id; } else w.Tell("good", $"They went by {f.Name} in the dark, and did not stop", "galaxy:" + f.SystemId); }
                else if (known && u.Moment != MetFlag)
                {
                    if (u.Met == 0 || w.Turn - u.Met >= 3) { u.Met = w.Turn; u.Moment = MetFlag; u.MomentFleet = f.Id; }
                    else { Drop(w, u, f, 1); w.Tell("bad", $"They came to the fires of {f.Name} at {Name(w, f.SystemId)}, and a ship of it is gone", "galaxy:" + f.SystemId); }
                }
            }
        }
    }

    /// <summary>The ships of others that go out by the long way and are not heard of: one in every three years or so.</summary>
    private static void Ledger(World w, Unlit u) { if (w.Turn > 1 && Sum("lost:" + w.Turn + u.Names.Count) % 3 == 0) Lose(w, u, "", false); }
    public static void Lose(World w, Unlit u, string name, bool ours)
    {
        if (name.Length == 0) { if (u.Names.Count == 0) return; name = u.Names[0]; u.Names.RemoveAt(0); } u.Lost.Add(new LostShip { Turn = w.Turn, Name = name, Ours = ours });
    }

    /// <summary>Hulls of a fleet gone, never the last of them: somebody comes home to say so.</summary>
    private static int Drop(World w, Unlit u, Fleet f, int n)
    {
        int lost = 0; var names = new List<string>();
        while (lost < n && f.Strength > 1)
        {
            if (f.Ships.Count > 0) { var cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key; string name = HullBook.Name(w, f.Id, cls, f.Ships[cls] - 1); if (name.Length > 0) names.Add(name); f.Ships[cls]--; if (f.Ships[cls] == 0) f.Ships.Remove(cls); f.Recount(); }
            else f.Strength--; lost++; Lose(w, u, names.Count >= lost ? names[^1] : "", true);
        }
        HullBook.Retire(w, f.OwnerId, names, w.Turn); return lost;
    }

    // ---- what a report's answer does ----

    public static void Act(World w, string act, int n, string what)
    {
        if (Of(w) is not { } u || w.Galaxy is not { } g) return; w.Fleets.TryGetValue(u.MomentFleet, out var f); var them = f == null ? null : u.Herds.FirstOrDefault(h => h.SystemId == f.SystemId);
        switch (act)
        {
            case "lost": for (int i = 0; i < Math.Max(1, n); i++) Lose(w, u, i == 0 ? what : "", false); break;
            case "guns": if (f != null) { Drop(w, u, f, 1); if (them != null) them.Away = w.Turn + 2; foreach (var h in u.Herds.Where(h => h != them).OrderBy(h => g.Hops(h.SystemId, f.SystemId)).Take(2)) h.Count++; } break;   // it goes; and the noise is heard
            case "dark": if (f != null) f.Dark = true; break;
            case "run": if (f != null) { Drop(w, u, f, 1); f.Readiness = Math.Max(0, f.Readiness - 20); } break;
            case "chart":
            {
                var edge = new List<string> { f?.SystemId ?? u.Places.LastOrDefault(p => p.Told)?.SystemId ?? "" }; var wild = NationSystem.Wilds(w); var seen = edge.ToHashSet();
                for (int d = 0; d < n; d++) { var next = edge.SelectMany(s => g.Neighbors(s)).Where(s => wild.Contains(s) && seen.Add(s)).ToList(); u.Dark.ExceptWith(next); edge = next; }
                break;
            }
            case "hold": if (u.Voyage != null) u.Voyage.Exotics = Math.Max(0, u.Voyage.Exotics + n); else if (w.Protagonist is { } p && w.House(p.HouseId) is { } home) home.Treasury.Add(Resource.Exotics, Math.Max(-home.Treasury.Exotics, n)); break;
            case "hulls": if (f != null) { if (n < 0) Drop(w, u, f, -n); else { string cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key).FirstOrDefault() ?? ""; if (cls.Length > 0) { f.Ships[cls] += n; f.Recount(); } else f.Strength += n; } } break;
            case "shutter": w.WorldFlags.Add(ShutterFlag); break;
            case "back":
                if (!u.BackOpen && u.BackA.Length > 0) { u.BackOpen = true; g.Lanes.Add(new Hyperlane { A = u.BackA, B = u.BackB, Back = true }); g.Redrawn(); u.Dark.Remove(u.BackA); w.Log($"A lane that was on no chart was found between {g.System(u.BackA)!.Name} and {g.System(u.BackB)!.Name}."); }
                break;
        }
        Facts(w, u);
    }

    // ---- what the reports read ----

    private static void WriteFlags(World w)
    {
        foreach (var f in new[] { ThereFlag, ManyLostFlag, InsideFlag }) w.WorldFlags.Remove(f); if (Of(w) is not { } u) return;
        w.WorldFlags.Add(ThereFlag); if (u.Lost.Count >= 5) w.WorldFlags.Add(ManyLostFlag); if (w.Galaxy!.SystemsIn(OpenCountry.Unlit).Any(s => !u.Dark.Contains(s.Id))) w.WorldFlags.Add(InsideFlag);
    }
    private static void Facts(World w, Unlit u)
    {
        void Say(string key, string words) { if (words.Length > 0) Presentation.Said.Keep(w, key, words); }
        w.Fleets.TryGetValue(u.MomentFleet, out var f); Say("unlit_fleet", f?.Name ?? u.Voyage?.FleetName ?? ""); Say("unlit_captain", f != null && Commander(w, f) is { } c ? c.Name : u.Voyage?.Captain is { Length: > 0 } v ? v : "the senior captain");
        if (f != null) { Say("unlit_star", w.Galaxy!.System(u.Moment.StartsWith(PlacePrefix) ? u.Places.First(p => p.Id == u.Moment[PlacePrefix.Length..]).SystemId : f.SystemId)?.Name ?? ""); Say("unlit_hulls", Counted.Hulls(f.Strength)); }
        if (u.Voyage is { } y) Say("unlit_years", Counted.Years(Math.Max(1, w.Turn - y.Began))); if (u.Lost.Count > 0) { Say("unlit_ship", u.Lost[^1].Name); Say("unlit_lost", Counted.Of(u.Lost.Count, "ship")); }
        if (u.BackB.Length > 0) Say("unlit_back", w.Galaxy!.System(u.BackB)?.Name ?? "");
    }

    /// <summary>The year's report of it has been dealt: what it told is told. One kept back by a funeral waits a year.</summary>
    public static void Dealt(World w)
    {
        if (Of(w) is not { } u) return; if (u.Moment.StartsWith(PlacePrefix) && u.Places.FirstOrDefault(p => PlacePrefix + p.Id == u.Moment) is { } place) place.Told = true;
        if (u.Moment is HomeFlag or LostFlag) u.Voyage = null;
    }

    /// <summary>The years with a report of it that comes whatever else the year holds, by the flag it is drawn on.</summary>
    public static string? Due(World w) => Of(w) is { Moment.Length: > 0 } u && w.HasFlag(u.Moment) ? u.Moment : null;
}
