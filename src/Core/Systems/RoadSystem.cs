using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The Great Road as a living thing (docs/GREAT_ROAD.md; the owner, 2026-12-27: "Can we expand flavor for the great road? Events, wars,
/// should be an important piece for strategy and trade. Important for an empire"). The Road is one line of stations from end to end of a
/// laid-out galaxy (<see cref="Galaxy.Galaxy.RoadLine"/>).
/// <list type="bullet">
/// <item><b>Trade.</b> A peopled world on it, or a lane or two off it, earns by how much of it its ships can come to (<see cref="Reach"/>), and nothing past a
/// place where the Road is cut (<see cref="Cuts"/>) or closed to its house (<see cref="ClosedTo"/>).</item>
/// <item><b>Gates.</b> The holder of a key on it sets what passing costs (<see cref="Rate"/>), and may bar it to a house (<see cref="Barred"/>).</item>
/// <item><b>War.</b> Supply runs along it (<see cref="Feeds"/>), a key on it counts for more in a war, and an enemy's stretch of it is closed.</item>
/// <item><b>The realm.</b> Regions it still joins to the capital are the more loyal for it, and those cut off the less
/// (<see cref="Loyalty"/>); it pays whoever holds the capital by how far it runs open.</item>
/// <item><b>The Keeper.</b> The house that holds the most of it inside the Reach (<see cref="World.RoadKeeper"/>).</item>
/// </list>
/// Deterministic and RNG-free. On a written chart there is no Road, and nothing here does anything.
/// </summary>
public static class RoadSystem
{
    public const string Light = "light", Customary = "", Heavy = "heavy";
    /// <summary>What a world on the Road earns a year in credits (hundreds) with the whole of it open, by the share of it its ships can come to; how
    /// many lanes off it a world may lie and still trade by it, for a credit less a lane.</summary>
    public const int TradeMost = 3, OffRoad = 2;
    /// <summary>Wreckers settle on a station of the Reach nobody watches where the region is this lawless, one place at a time and at least this many years apart, and leave after so many.</summary>
    public const int WreckLawlessness = 38, WreckEvery = 3, WreckYears = 4, ClearedLegitimacy = 1, ClearedRegard = 3;
    public const string WreckCounter = "road_wreck:", LastWreck = "road_wreck_last";
    public const int RateStep = 2, SupplyStations = 4, Thrives = 5, CutOff = 5, LoyalJoined = 5, LoyalCut = 10, KeeperLeast = 2, KeeperLegitimacy = 2, CapitalPer = 10, KeyScore = 1;
    public const int BarRegard = -12, HeavyRegard = -2, LightRegard = 1, RegardMost = 16, RateYears = 2, BarsMost = 3, BarBelow = -40, LiftAbove = -20;
    public const string LedgerKind = "road", RateCounter = "road_rate_set:", DarkCounter = "road_dark:", TradeWas = "road_trade_was", RateFelt = "road_felt:";

    /// <summary>The stations, end to end; empty where the galaxy has no Road.</summary>
    public static IReadOnlyList<string> Line(World w) => w.Galaxy?.RoadLine() ?? Array.Empty<string>();
    public static bool Any(World w) => Line(w).Count > 1;
    public static string NameOf(World w, string systemId) => w.Galaxy?.System(systemId)?.Name ?? systemId;
    public static bool IsKey(World w, string systemId) => w.Galaxy is { } g && g.OnRoad(systemId) && g.IsChokepoint(systemId);

    // ---- where it is cut ----

    /// <summary>One place the Road is cut for everybody, and by what: "raiders", "siege", "fleet" (an enemy's, over a world whose holder has none there), "dark", "wreckers".</summary>
    public sealed record Cut(string SystemId, string Kind, string By)
    {
        public string Says(World w) => Kind switch
        {
            "raiders" => "raiders lie across it",
            "siege" => $"{w.House(By)?.Name ?? "an enemy"} has {NameOf(w, SystemId)} under siege",
            "fleet" => $"a fleet of {w.House(By)?.Name ?? "an enemy"} lies across it",
            "wreckers" => "wreckers work it, putting out false lights",
            _ => "its lamps are out"
        };
    }

    public static Dictionary<string, Cut> Cuts(World w)
    {
        var cuts = new Dictionary<string, Cut>(StringComparer.Ordinal); var g = w.Galaxy; if (g == null || !Any(w)) return cuts;
        foreach (var s in Line(w)) if (w.Counter(DarkCounter + s) > w.Turn) cuts[s] = new Cut(s, "dark", ""); else if (w.Counter(WreckCounter + s) > 0) cuts[s] = new Cut(s, "wreckers", "");
        foreach (var s in w.Sieges.Values.OrderBy(s => s.HoldingId, StringComparer.Ordinal)) if (w.Holding(s.HoldingId) is { } h && g.OnRoad(h.SystemId)) cuts[h.SystemId] = new Cut(h.SystemId, "siege", s.BesiegerId);
        foreach (var f in w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.Strength > 0 && g.OnRoad(f.SystemId)).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            if (cuts.TryGetValue(f.SystemId, out var had) && had.Kind is not ("dark" or "wreckers")) continue;
            if (PirateSystem.IsPirate(f.OwnerId)) { cuts[f.SystemId] = new Cut(f.SystemId, "raiders", f.OwnerId); continue; }
            if (w.PlanetHolder(f.SystemId) is { } holder && holder != f.OwnerId && w.AtWar(holder, f.OwnerId) && !w.Fleets.Values.Any(o => o.OwnerId == holder && !o.Moving && !o.IsAway && o.Strength > 0 && o.SystemId == f.SystemId))
                cuts[f.SystemId] = new Cut(f.SystemId, "fleet", f.OwnerId);
        }
        return cuts;
    }

    // ---- the gates ----

    /// <summary>What a house takes at its keys on the Road: "light", "" (the customary toll) or "heavy".</summary>
    public static string Rate(World w, string houseId) => w.RoadRates.GetValueOrDefault(houseId, Customary);
    public static int RateMoves(string rate) => rate == Heavy ? RateStep : rate == Light ? -RateStep : 0;
    private static string BarKey(string holder, string house) => holder + ">" + house;
    /// <summary>Whether <paramref name="holder"/> has barred its stretch of the Road to <paramref name="house"/>.</summary>
    public static bool Barred(World w, string holder, string house) => w.RoadBars.ContainsKey(BarKey(holder, house));
    public static IEnumerable<string> BarredBy(World w, string holder) => w.RoadBars.Keys.Where(k => k.StartsWith(holder + ">", StringComparison.Ordinal)).Select(k => k[(holder.Length + 1)..]).OrderBy(k => k, StringComparer.Ordinal);

    /// <summary>Why the Road is closed to a house at a system, or null: cut there, held by an enemy, or barred to it at a key.</summary>
    public static string? ClosedTo(World w, string systemId, string houseId, IReadOnlyDictionary<string, Cut> cuts)
    {
        if (cuts.TryGetValue(systemId, out var cut)) return cut.Says(w);
        if (w.PlanetHolder(systemId) is not { } holder || holder == houseId) return null;
        if (w.AtWar(holder, houseId)) return $"{w.House(holder)?.Name ?? "an enemy"} holds it, and is at war with {(houseId == w.Protagonist?.HouseId ? "you" : w.House(houseId)?.Name ?? "the house")}";
        return IsKey(w, systemId) && Barred(w, holder, houseId) ? $"{w.House(holder)?.Name ?? "its holder"} has barred the gate to {(houseId == w.Protagonist?.HouseId ? "you" : w.House(houseId)?.Name ?? "the house")}" : null;
    }

    // ---- trade ----

    /// <summary>What the Road is to one world: the stations its ships can come to, the heavy gates of other houses on the way, what it earns
    /// in credits (hundreds) a year, and the first place it is closed to them each way (empty where it runs to the end).</summary>
    public sealed record Trade(string SystemId, int Stations, int HeavyGates, int Credits, IReadOnlyList<(string at, string why)> Stops);

    public static Trade Reach(World w, string systemId, string houseId, IReadOnlyDictionary<string, Cut>? cuts = null)
    {
        cuts ??= Cuts(w); var line = Line(w); int at = -1; for (int i = 0; i < line.Count; i++) if (line[i] == systemId) { at = i; break; }
        var stops = new List<(string, string)>(); if (at < 0) return new Trade(systemId, 0, 0, 0, stops);
        if (cuts.TryGetValue(systemId, out var here)) { stops.Add((systemId, here.Says(w))); return new Trade(systemId, 0, 0, 0, stops); }
        int stations = 0, heavy = 0;
        foreach (int step in new[] { -1, 1 })
            for (int i = at + step; i >= 0 && i < line.Count; i += step)
            {
                if (ClosedTo(w, line[i], houseId, cuts) is { } why) { stops.Add((line[i], why)); break; }
                stations++; if (IsKey(w, line[i]) && w.PlanetHolder(line[i]) is { } o && o != houseId && Rate(w, o) == Heavy) heavy++;
            }
        return new Trade(systemId, stations, heavy, Math.Max(0, (TradeMost * stations * 2 + line.Count - 1) / (2 * (line.Count - 1)) - heavy), stops);
    }

    /// <summary>The station a system trades by: itself on the Road, else the nearest within <see cref="OffRoad"/> lanes; null further off.</summary>
    public static (string station, int lanes)? StationOf(World w, string systemId)
    {
        var g = w.Galaxy; if (g == null || !Any(w) || systemId.Length == 0) return null; if (g.OnRoad(systemId)) return (systemId, 0);
        var seen = new HashSet<string>(StringComparer.Ordinal) { systemId }; var edge = new List<string> { systemId };
        for (int d = 1; d <= OffRoad; d++) { edge = edge.SelectMany(g.Neighbors).Where(seen.Add).OrderBy(s => s, StringComparer.Ordinal).ToList(); if (edge.FirstOrDefault(g.OnRoad) is { } s) return (s, d); }
        return null;
    }
    /// <summary>What the Road brings a world a year, by the station it trades by: a credit less for every lane it lies off.</summary>
    public static Trade TradeAt(World w, Holding h, IReadOnlyDictionary<string, Cut>? cuts = null)
    {
        if (StationOf(w, h.SystemId) is not { } by) return new Trade(h.SystemId, 0, 0, 0, Array.Empty<(string, string)>());
        var t = Reach(w, by.station, h.OwnerId, cuts); return by.lanes == 0 ? t : t with { Stations = t.Stations, Credits = Math.Max(0, t.Credits - by.lanes) };
    }

    /// <summary>The house's quiet, peopled worlds that trade by the Road, in the order of their stations on it.</summary>
    public static List<Holding> WorldsOn(World w, string houseId)
    {
        var line = Line(w); if (line.Count < 2) return new List<Holding>(); int At(string s) { for (int i = 0; i < line.Count; i++) if (line[i] == s) return i; return 0; }
        return w.HoldingsOf(houseId).Where(h => h.IsPlanet && !h.InRebellion && h.Population > 0).Select(h => (h, s: StationOf(w, h.SystemId))).Where(x => x.s != null).OrderBy(x => At(x.s!.Value.station)).ThenBy(x => x.s!.Value.lanes).ThenBy(x => x.h.Id, StringComparer.Ordinal).Select(x => x.h).ToList();
    }
    /// <summary>The yearly lines of the house's ledger: the trade of each world on the Road, what it brings whoever holds the capital, and the Keeper's voice.</summary>
    public static IEnumerable<(string source, Resources delta)> Lines(World w, string houseId)
    {
        if (!Any(w)) yield break; var cuts = Cuts(w);
        foreach (var h in WorldsOn(w, houseId)) if (TradeAt(w, h, cuts).Credits is > 0 and var c) yield return ($"the Great Road at {h.Name}", new Resources { Credits = c });
        if (w.Galaxy is { Capital.Length: > 0 } g && w.PlanetHolder(g.Capital) == houseId && FromCapital(w, cuts).Count / CapitalPer is > 0 and var due) yield return ("the Great Road, open from the capital", new Resources { Credits = due });
        if (w.RoadKeeper == houseId) yield return ("the Keeper of the Great Road", new Resources { Influence = 1 });
    }
    /// <summary>What the Road brings a house in trade a year, all its worlds together.</summary>
    public static int TradeOf(World w, string houseId) { var cuts = Cuts(w); return WorldsOn(w, houseId).Sum(h => TradeAt(w, h, cuts).Credits); }

    // ---- the realm ----

    /// <summary>The stations that can still be come to from the capital by the Road, the capital with them.</summary>
    public static HashSet<string> FromCapital(World w, IReadOnlyDictionary<string, Cut>? cuts = null)
    {
        var open = new HashSet<string>(StringComparer.Ordinal); var line = Line(w); if (w.Galaxy is not { Capital.Length: > 0 } g || line.Count < 2) return open;
        cuts ??= Cuts(w); int at = -1; for (int i = 0; i < line.Count; i++) if (line[i] == g.Capital) at = i;
        if (at < 0 || cuts.ContainsKey(g.Capital)) return open;
        string holder = w.PlanetHolder(g.Capital) ?? ""; open.Add(g.Capital);
        foreach (int step in new[] { -1, 1 }) for (int i = at + step; i >= 0 && i < line.Count; i += step) { if (holder.Length > 0 ? ClosedTo(w, line[i], holder, cuts) != null : cuts.ContainsKey(line[i])) break; open.Add(line[i]); }
        return open;
    }
    /// <summary>What the Road does to a region's loyalty to the capital: more where it runs open to it, less where it lies on the Road and is cut off, nothing off the Road.</summary>
    public static int Loyalty(World w, string regionId)
    {
        if (!Any(w) || w.Galaxy is not { } g) return 0; var here = Line(w).Where(s => g.System(s)?.RegionId == regionId).ToList(); if (here.Count == 0) return 0;
        var open = FromCapital(w); return here.Any(open.Contains) ? LoyalJoined : -LoyalCut;
    }
    /// <summary>What the Road does for a world's prosperity: more while its ships come and go, less while it is cut at the world or on both sides of it.</summary>
    public static (string what, int by) Prosperity(World w, Holding h)
    {
        if (!h.IsPlanet || h.SystemId.Length == 0 || !Any(w) || !w.Galaxy!.OnRoad(h.SystemId)) return ("", 0);
        int n = Reach(w, h.SystemId, h.OwnerId).Stations; return n * 2 >= Line(w).Count ? ("the traffic of the Great Road", Thrives) : n <= 1 ? ("the Great Road is cut here", -CutOff) : ("", 0);
    }

    // ---- war ----

    /// <summary>The world that feeds a system along the Road: one of the house's own on it, no more than <see cref="SupplyStations"/> stations off with nothing closed between, or null.</summary>
    public static Holding? Feeds(World w, string houseId, string systemId)
    {
        if (w.Galaxy?.OnRoad(systemId) != true) return null;
        var line = Line(w); int at = -1; for (int i = 0; i < line.Count; i++) if (line[i] == systemId) { at = i; break; }
        var worlds = w.HoldingsOf(houseId).Where(h => h.IsPlanet && !h.InRebellion).GroupBy(h => h.SystemId).ToDictionary(x => x.Key, x => x.OrderBy(h => h.Id, StringComparer.Ordinal).First()); if (at < 0 || worlds.Count == 0) return null;
        Dictionary<string, Cut>? cuts = null;
        for (int far = 1; far <= SupplyStations; far++) foreach (int step in new[] { -1, 1 })
        {
            int i = at + step * far; if (i < 0 || i >= line.Count || !worlds.TryGetValue(line[i], out var h)) continue;
            cuts ??= Cuts(w); bool open = true; for (int k = i; k != at && open; k -= step) open = ClosedTo(w, line[k], houseId, cuts) == null;   // the system itself may be the enemy's: it is where the fleet has come to
            if (open) return h;
        }
        return null;
    }
    /// <summary>The systems a house's supply reaches along the Road.</summary>
    public static IEnumerable<string> FedAlong(World w, string houseId) => Line(w).Where(s => Feeds(w, houseId, s) != null);

    // ---- the year ----

    /// <summary>The house that holds the most stations inside the Reach, if it holds enough of them and more than any other; the one who keeps the Road now keeps it on a tie.</summary>
    public static (string houseId, int held) Leader(World w)
    {
        var g = w.Galaxy; if (g == null || !Any(w)) return ("", 0);
        var held = Line(w).Where(s => g.RingOf(s) != Galaxy.Ring.Beyond).Select(s => w.PlanetHolder(s)).Where(h => h != null && !World.Outsider(h) && w.House(h) != null).GroupBy(h => h!).Select(x => (id: x.Key, n: x.Count())).OrderByDescending(x => x.n).ThenBy(x => x.id == w.RoadKeeper ? 0 : 1).ThenBy(x => x.id, StringComparer.Ordinal).ToList();
        if (held.Count == 0 || held[0].n < KeeperLeast || (held.Count > 1 && held[1].n == held[0].n && held[0].id != w.RoadKeeper)) return ("", held.Count > 0 ? held[0].n : 0);
        return held[0];
    }

    /// <summary>The year turns on the Road: who keeps it, what the other houses take and whom they bar, what the traders think of it, and what the player is told.</summary>
    public static void Tick(World w)
    {
        if (!Any(w)) return; var mine = w.Protagonist?.HouseId ?? "";
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(DarkCounter, StringComparison.Ordinal) && w.Counter(k) <= w.Turn).ToList()) w.WorldCounters.Remove(k);
        Wreckers(w, mine); Gates(w, mine); Felt(w); Keep(w, mine); News(w, mine); WriteFlags(w);
    }

    /// <summary>Wreckers: they come where the Reach's stretch of the Road is lawless and no fleet lies, and go when one comes to them, or when they have taken what there was.</summary>
    private static void Wreckers(World w, string mine)
    {
        var g = w.Galaxy!; Fleet? At(string s) => w.Fleets.Values.Where(f => f.SystemId == s && !f.Moving && !f.IsAway && f.Strength > 0 && !PirateSystem.IsPirate(f.OwnerId)).OrderBy(f => f.OwnerId == mine ? 0 : 1).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WreckCounter, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            string s = k[WreckCounter.Length..];
            if (At(s) is { } f && w.House(f.OwnerId) is { } h)
            {
                w.WorldCounters.Remove(k); h.Legitimacy = Math.Clamp(h.Legitimacy + ClearedLegitimacy, 0, 100); int thanks = 0;
                if (Economy.HeadOf(w, h) is { } head) foreach (var o in w.Houses.Values.Where(o => o.Id != h.Id && !World.Outsider(o.Id) && !w.AtWar(o.Id, h.Id) && WorldsOn(w, o.Id).Count > 0).OrderBy(o => o.Id, StringComparer.Ordinal)) if (Economy.HeadOf(w, o) is { } oh) { RegardBook.Move(w, oh, head, ClearedRegard, RegardBook.Road, "wreckers cleared off it"); thanks++; }
                w.Log($"{f.Name} of {h.Name} cleared the wreckers off the Great Road at {NameOf(w, s)}, and lit the true lamps again.");
                w.Tell(h.Id == mine ? "good" : "info", h.Id == mine ? $"{f.Name} has cleared the wreckers off the Great Road at {NameOf(w, s)}: legitimacy +{ClearedLegitimacy}, and the {Counted.Of(thanks, "house")} that trade on it think {ClearedRegard} the better of you" : $"{h.Name} has cleared the wreckers off the Great Road at {NameOf(w, s)}", "galaxy:road", h.Id);
            }
            else if (w.Turn - w.Counter(k) >= WreckYears) { w.WorldCounters.Remove(k); w.Log($"The wreckers at {NameOf(w, s)} had taken what there was to take, and left the Great Road to whoever would use it."); }
        }
        if (w.Turn < 3 || w.Turn - w.Counter(LastWreck) < WreckEvery || w.WorldCounters.Keys.Any(k => k.StartsWith(WreckCounter, StringComparison.Ordinal))) return;
        int Law(string s) => g.System(s) is { RegionId.Length: > 0 } sys && g.RingOf(s) != Galaxy.Ring.Beyond ? RegionSystem.StateOf(w, sys.RegionId).Lawlessness : 0;
        uint Mix(string s) { uint h = (uint)w.Turn * 2654435761u; foreach (char c in s) h = (h ^ c) * 16777619u; return h; }
        var spots = Line(w).Where(s => s != g.Capital && Law(s) >= WreckLawlessness && At(s) == null && w.PlanetOf(s)?.OwnerId != mine).ToList(); if (spots.Count == 0) return;   // not over the player's own world, unasked
        string at = spots.OrderBy(Mix).ThenBy(s => s, StringComparer.Ordinal).First(); w.WorldCounters[WreckCounter + at] = w.Turn; w.WorldCounters[LastWreck] = w.Turn;
        w.Log($"Wreckers put out false lights on the Great Road at {NameOf(w, at)}, and ships stopped going that way.");
        w.Tell("warn", $"Wreckers have closed the Great Road at {NameOf(w, at)}: a fleet lying there would clear them", "galaxy:road");
    }

    private static void Keep(World w, string mine)
    {
        var (who, held) = Leader(w); if (who == w.RoadKeeper) return;
        string was = w.RoadKeeper; bool first = w.RoadKeptSince == 0; w.RoadKeeper = who; w.RoadKeptSince = w.Turn;
        if (first || w.Turn <= 1) return;   // who kept it as the story opened is no news
        if (who.Length == 0) { w.Log($"{w.House(was)?.Name ?? "The house that kept it"} no longer held the most of the Great Road, and nobody else did: it had no Keeper."); if (was == mine) w.Tell("warn", "Your house no longer keeps the Great Road: it does not hold the most of its stations", "galaxy:road"); return; }
        var h = w.House(who)!; h.Legitimacy = Math.Clamp(h.Legitimacy + KeeperLegitimacy, 0, 100);
        w.Log($"{h.Name} held {Counted.Of(held, "station")} of the Great Road, more than any other house, and was named its Keeper{(w.House(was) is { } old ? $" after {old.Name}" : "")}.");
        w.Tell(who == mine ? "good" : was == mine ? "warn" : "info", who == mine ? $"Your house is Keeper of the Great Road: it holds {Counted.Of(held, "station")} of it, more than any other" : $"{h.Name} is now Keeper of the Great Road{(was == mine ? ", which was yours" : "")}", "galaxy:road", who);
    }

    /// <summary>The other houses at their gates: one short of money takes the heavy toll until it is not, and one whose head hates another's bars the gate to them.</summary>
    private static void Gates(World w, string mine)
    {
        var holders = Line(w).Where(s => IsKey(w, s)).Select(s => w.PlanetHolder(s)).Where(h => h != null && !World.Outsider(h) && w.House(h) != null).Select(h => h!).Distinct().OrderBy(h => h, StringComparer.Ordinal).ToList();
        foreach (var gone in w.RoadRates.Keys.Where(k => !holders.Contains(k)).ToList()) w.RoadRates.Remove(gone);
        foreach (var k in w.RoadBars.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) { var p = k.Split('>'); if (!holders.Contains(p[0]) || w.House(p[1]) == null) w.RoadBars.Remove(k); }
        var traders = w.Houses.Values.Where(h => !World.Outsider(h.Id) && WorldsOn(w, h.Id).Count > 0).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var id in holders.Where(h => h != mine))
        {
            var house = w.House(id)!; if (Economy.HeadOf(w, house) is not { } head) continue;
            string rate = Rate(w, id), want = house.Treasury.Credits < 10 ? Heavy : house.Treasury.Credits > 40 ? Customary : rate;
            if (want != rate && w.Turn - w.Counter(RateCounter + id) >= RateYears) { Set(w, id, want); if (w.Turn > 1 && WorldsOn(w, mine).Any(h => Passes(w, StationOf(w, h.SystemId)!.Value.station, mine, id))) w.Tell(want == Heavy ? "warn" : "good", want == Heavy ? $"{house.Name} has put its gates on the Great Road at the heavy toll: your ships pay it" : $"{house.Name} has gone back to the customary toll on the Great Road", "galaxy:road", id); }
            foreach (var t in traders.Where(t => t.Id != id))
            {
                int regard = Opinion.OfHouse(w, house, t); bool barred = Barred(w, id, t.Id);
                if (!barred && regard <= BarBelow && w.Turn > 3 && BarredBy(w, id).Count() < BarsMost && !w.AtWar(id, t.Id)) Bar(w, id, t.Id, true);
                else if (barred && (regard >= LiftAbove || w.AtWar(id, t.Id))) Bar(w, id, t.Id, false);
            }
        }
    }
    private static bool Passes(World w, string systemId, string houseId, string holder)
    {   // whether the ships of a world come by a gate of the holder's before they are stopped
        var line = Line(w); var cuts = Cuts(w); int at = -1; for (int i = 0; i < line.Count; i++) if (line[i] == systemId) { at = i; break; }
        if (at < 0 || cuts.ContainsKey(systemId)) return false;
        foreach (int step in new[] { -1, 1 }) for (int i = at + step; i >= 0 && i < line.Count && ClosedTo(w, line[i], houseId, cuts) == null; i += step) if (IsKey(w, line[i]) && w.PlanetHolder(line[i]) == holder) return true;
        return false;
    }

    /// <summary>A house sets what it takes at its keys on the Road.</summary>
    public static void Set(World w, string houseId, string rate) { if (rate.Length == 0) w.RoadRates.Remove(houseId); else w.RoadRates[houseId] = rate; w.WorldCounters[RateCounter + houseId] = w.Turn; }
    /// <summary>A house bars its keys on the Road to another, or opens them again; the other's head takes it as it is meant.</summary>
    public static void Bar(World w, string holder, string house, bool shut)
    {
        string k = BarKey(holder, house); if (shut == w.RoadBars.ContainsKey(k)) return; var h = w.House(holder); var o = w.House(house); var mine = w.Protagonist?.HouseId;
        if (shut) w.RoadBars[k] = w.Turn; else w.RoadBars.Remove(k);
        if (h == null || o == null || w.AtWar(holder, house)) return;   // a war says it better, and ends it
        var hh = Economy.HeadOf(w, h); var oh = Economy.HeadOf(w, o);
        if (hh != null && oh != null) RegardBook.Move(w, oh, hh, shut ? BarRegard : -BarRegard / 3, RegardBook.Road, shut ? "barred from the Great Road" : "the gate opened again");
        if (holder == mine || house == mine) w.Log(shut ? $"{h.Name} barred its gates on the Great Road to the ships of {o.Name}." : $"{h.Name} opened its gates on the Great Road to {o.Name} again.");
        if (house == mine) w.Tell(shut ? "bad" : "good", shut ? $"{h.Name} has barred its gates on the Great Road to your ships" : $"{h.Name} has opened its gates on the Great Road to you again", "galaxy:road", holder);
    }

    /// <summary>What the houses that trade on the Road think of whoever takes the heavy toll, or the light one, year by year, up to <see cref="RegardMost"/> in all.</summary>
    private static void Felt(World w)
    {
        foreach (var (id, rate) in w.RoadRates.OrderBy(k => k.Key, StringComparer.Ordinal).ToList())
        {
            if (w.House(id) is not { } h || Economy.HeadOf(w, h) is not { } head || RateMoves(rate) == 0) continue; int by = rate == Heavy ? HeavyRegard : LightRegard;
            foreach (var o in w.Houses.Values.Where(o => o.Id != id && !World.Outsider(o.Id)).OrderBy(o => o.Id, StringComparer.Ordinal))
            {
                string key = RateFelt + rate + ":" + id + ">" + o.Id; if (w.Counter(key) >= RegardMost || w.AtWar(id, o.Id) || !WorldsOn(w, o.Id).Any(x => Passes(w, StationOf(w, x.SystemId)!.Value.station, o.Id, id)) || Economy.HeadOf(w, o) is not { } oh) continue;
                RegardBook.Move(w, oh, head, by, RegardBook.Road, rate == Heavy ? "the heavy toll" : "the light toll"); w.WorldCounters[key] = w.Counter(key) + Math.Abs(by);
            }
        }
    }

    private static void News(World w, string mine)
    {
        if (mine.Length == 0) return; int now = TradeOf(w, mine), was = w.Counter(TradeWas) - 1; w.WorldCounters[TradeWas] = now + 1;   // one more than it is, so nought is not "never reckoned"
        if (was < 0 || now == was || WorldsOn(w, mine).Count == 0) return;
        var stop = FirstStop(w, mine);
        if (now < was) w.Tell("warn", $"Your trade on the Great Road has fallen by {Money.Credits(was - now)} a year{(stop is { } s ? $": it is closed at {NameOf(w, s.at)}, where {s.why}" : "")}", "galaxy:road");
        else w.Tell("good", $"Your trade on the Great Road is up by {Money.Credits(now - was)} a year: your ships go further along it", "galaxy:road");
    }
    /// <summary>The place nearest the house's worlds where the Road is closed to it, and why.</summary>
    public static (string at, string why)? FirstStop(World w, string houseId)
    {
        var cuts = Cuts(w); var line = Line(w).ToList(); (string, string)? best = null; int near = int.MaxValue;
        foreach (var h in WorldsOn(w, houseId)) foreach (var s in TradeAt(w, h, cuts).Stops) { int d = Math.Abs(line.IndexOf(s.at) - line.IndexOf(StationOf(w, h.SystemId)!.Value.station)); if (d < near) { near = d; best = s; } }
        return best;
    }

    // ---- for the reports ----

    public static readonly string[] Flags = { "road_runs", "on_road", "road_key_ours", "road_open", "road_cut", "road_barred", "road_we_bar", "road_heavy_ours", "road_keeper_ours", "road_kept_by_other", "road_war", "road_capital_cut", "road_dark", "road_wrecked" };
    /// <summary>And who is who on it, on the heads of the other houses: one that bars it to us, its Keeper, an enemy of ours who holds some of it, and two at war with each other whose way lies by it.</summary>
    public const string BarsChar = "bars_our_road", KeeperChar = "keeps_the_road", FoeChar = "road_foe", HostChar = "road_host", HostFoeChar = "road_host_foe";
    /// <summary>What the Road is to the player's house this year, for the reports (docs/GREAT_ROAD.md, "Reports").</summary>
    public static void WriteFlags(World w)
    {
        foreach (var f in Flags) w.WorldFlags.Remove(f); foreach (var c in w.Characters.Values) foreach (var f in new[] { BarsChar, KeeperChar, FoeChar, HostChar, HostFoeChar }) c.Flags.Remove(f);
        if (!Any(w) || w.Protagonist?.HouseId is not { } mine) return;
        void Put(string f, bool on) { if (on) w.WorldFlags.Add(f); }
        var cuts = Cuts(w); bool on = WorldsOn(w, mine).Count > 0, key = Line(w).Any(s => IsKey(w, s) && w.PlanetHolder(s) == mine), cut = on && WorldsOn(w, mine).Any(h => TradeAt(w, h, cuts).Stops.Any(s => cuts.TryGetValue(s.at, out var c) && c.Kind != "dark"));
        Put("road_runs", true); Put("on_road", on); Put("road_key_ours", key); Put("road_cut", cut); Put("road_open", on && !cut); Put("road_barred", on && w.RoadBars.Keys.Any(k => k.EndsWith(">" + mine, StringComparison.Ordinal)));
        Put("road_we_bar", BarredBy(w, mine).Any()); Put("road_heavy_ours", key && Rate(w, mine) == Heavy); Put("road_keeper_ours", w.RoadKeeper == mine); Put("road_kept_by_other", w.RoadKeeper.Length > 0 && w.RoadKeeper != mine);
        Put("road_war", on && w.Wars.Any(x => x.Involves(mine) && Line(w).Any(s => w.PlanetHolder(s) == x.Other(mine)))); Put("road_dark", cuts.Values.Any(c => c.Kind == "dark"));
        void Mark(string? house, string flag) { if (house != null && house != mine && !World.Outsider(house) && w.House(house) is { } h && Economy.HeadOf(w, h) is { } c) c.Flags.Add(flag); }
        foreach (var k in w.RoadBars.Keys.Where(k => k.EndsWith(">" + mine, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).Take(1)) Mark(k.Split('>')[0], BarsChar);
        Mark(w.RoadKeeper, KeeperChar);
        foreach (var x in w.Wars.Where(x => x.Involves(mine) && Line(w).Any(s => w.PlanetHolder(s) == x.Other(mine))).Take(1)) Mark(x.Other(mine), FoeChar);
        foreach (var x in w.Wars.Where(x => !x.Involves(mine) && !w.AtWar(x.HouseA, mine) && !w.AtWar(x.HouseB, mine) && !World.Outsider(x.HouseA) && !World.Outsider(x.HouseB)).OrderBy(x => x.HouseA, StringComparer.Ordinal).Take(1)) { Mark(x.HouseA, HostChar); Mark(x.HouseB, HostFoeChar); }
        Put("road_wrecked", cuts.Values.Any(c => c.Kind == "wreckers"));
        Put("road_capital_cut", w.Galaxy!.Capital.Length > 0 && FromCapital(w, cuts).Count * 2 < Line(w).Count);
    }

    /// <summary>What a report does to the Road (docs/GREAT_ROAD.md): "dark" (the lamps go out for so many years at the next stations in from the end furthest from the capital), "lit" (every
    /// lamp is lit again), "rate" (what the head's house takes at its gates), "bar" and "open" (its gates, to another house).</summary>
    public static void Act(World w, string houseId, string act, int n, string what, string otherHouse)
    {
        switch (act)
        {
            case "dark": foreach (var s in Dimmed(w).Take(Math.Max(1, n))) w.WorldCounters[DarkCounter + s] = w.Turn + 3; break;
            case "lit": foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(DarkCounter, StringComparison.Ordinal) || k.StartsWith(WreckCounter, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k); break;
            case "rate": Set(w, houseId, what == Customary || what == "customary" ? Customary : what); break;
            case "bar": Bar(w, houseId, otherHouse, true); break;
            case "open": Bar(w, houseId, otherHouse, false); break;
            case "let": Bar(w, otherHouse, houseId, false); break;
        }
        WriteFlags(w);
    }
    public static readonly string[] Acts = { "dark", "lit", "rate", "bar", "open", "let" };
    /// <summary>The stations whose lamps would go out next, in order: from the end of the Road furthest from the capital inward, past those already dark.</summary>
    public static IEnumerable<string> Dimmed(World w)
    {
        var line = Line(w).ToList(); if (line.Count == 0) return line; int cap = line.IndexOf(w.Galaxy!.Capital); if (cap >= 0 && cap < line.Count - 1 - cap) line.Reverse();
        return line.Where(s => w.Counter(DarkCounter + s) <= w.Turn && s != w.Galaxy.Capital);
    }
}
