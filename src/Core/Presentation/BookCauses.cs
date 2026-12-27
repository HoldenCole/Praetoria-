using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// Why a line of the standing ledger, or a fleet's keep, came out otherwise than the top bar foretold (the persona loop, round 2, J-01:
/// "Split 'The standing ledger as the year turned' into what fell short ... with amounts"). As the head ends the year, every line of the
/// standing ledger is kept by name with what it was foretold at, and beside it what each stood on: a world's prosperity, a blockade, the
/// raiders on its lanes, a venture's level, a war over its world, the Senate's embargo, the laws on ventures, worlds, charters and the
/// fleets' keep, a fleet's hulls and whether it lies laid up. As the year turns and books each line, the two are laid side by side, and
/// each line that came out otherwise is said with how much and why, as a part of the turn besides (<see cref="TurnStages.Otherwise"/>).
/// Read only but for the book. RNG-free.
/// </summary>
public static class BookCauses
{
    private const string LedgerAccount = "ledger_foretold", CondAccount = "cond_foretold";
    private const char Sep = '\u001f';

    /// <summary>As the head ends the year: the standing ledger's lines by name, each with what it was foretold at (single credits), and
    /// what each stood on. The fleets' lines are the fleets' keep's, the rest the year's income's.</summary>
    public static void Foretell(World w, Ledger ledger, Economy? economy, FleetSystem? fleets)
    {
        var house = w.Protagonist != null ? w.House(w.Protagonist.HouseId) : null; if (house == null) return;
        int year = w.Turn; w.Book.RemoveAll(b => b.Turn == year && (b.Account == LedgerAccount || b.Account == CondAccount));
        foreach (var l in ledger.Lines)
        {
            long x = (long)l.Delta.Credits * Money.PerUnit + l.Delta.Coin;
            Add(w, year, LedgerAccount, PartOfKind(l.Kind), l.Source, x == 0 ? Zero : x);   // a line of goods only is kept, so it is not taken for new
            Add(w, year, CondAccount, "", l.Source + Sep + "kind:" + l.Kind, 1);
        }
        foreach (var (key, v) in Of(w, economy, fleets, house.Id)) Add(w, year, CondAccount, "", key, v == 0 ? Zero : v);
    }
    /// <summary>What stands for nought in the book, which keeps no line of nought.</summary>
    private const long Zero = long.MinValue;
    private static void Add(World w, int year, string account, string part, string what, long by)
    {
        var e = w.Book.FirstOrDefault(b => b.Turn == year && b.Account == account && b.Part == part && b.What == what);
        if (e != null) e.By = e.By == Zero ? by : by == Zero ? e.By : e.By + by; else w.Book.Add(new BookEntry { Turn = year, Account = account, Part = part, What = what, By = by });
    }
    private static long Val(long v) => v == Zero ? 0 : v;
    /// <summary>The part of the turn a line of the standing ledger is booked in: the fleets and their fuel in the fleets' keep, the rest in the income.</summary>
    public static string PartOfKind(string kind) => kind is "fleet" or "fuel" ? "upkeep" : "income";

    /// <summary>As the year turns and a part books the standing ledger's lines (the income as the economy accrues, the fleets as they are
    /// billed): each line laid against what was foretold of it, and each that came out otherwise named with how much and why.</summary>
    public static void Booked(World w, House house, string part, IEnumerable<(string what, string kind, long credits)> booked, Economy? economy, FleetSystem? fleets)
    {
        if (!TurnStages.Watching(w, house.Id)) return;
        int year = w.Counter("year_stage_at");
        var foretold = w.Book.Where(b => b.Turn == year && b.Account == LedgerAccount && b.Part == part).GroupBy(b => b.What).ToDictionary(g => g.Key, g => g.Sum(b => Val(b.By)));
        var was = w.Book.Where(b => b.Turn == year && b.Account == CondAccount).GroupBy(b => b.What).ToDictionary(g => g.Key, g => Val(g.Last().By));
        if (foretold.Count == 0 && was.Count == 0) return;   // the year was ended before the lines were kept (an older save)
        var now = Of(w, economy, fleets, house.Id);
        var got = new Dictionary<string, (string kind, long credits)>();
        foreach (var (what, kind, credits) in booked) got[what] = (kind, got.TryGetValue(what, out var g) ? g.credits + credits : credits);
        foreach (var name in foretold.Keys.Union(got.Keys).OrderBy(n => n, StringComparer.Ordinal))
        {
            long f = foretold.GetValueOrDefault(name), b = got.TryGetValue(name, out var gb) ? gb.credits : 0, d = b - f;
            if (d == 0) continue;
            string kind = got.TryGetValue(name, out var gk) ? gk.kind : was.Keys.FirstOrDefault(k => k.StartsWith(name + Sep + "kind:", StringComparison.Ordinal))?[(name.Length + 6)..] ?? "";
            bool newLine = !foretold.ContainsKey(name), gone = !got.ContainsKey(name);
            var why = Why(name, kind, was, now, newLine, gone);
            TurnStages.Otherwise(w, house, part, Says(name, f, b, d, newLine, gone, why), d);
        }
    }

    /// <summary>A line that came out otherwise, said: what it is, by how much against the forecast, and why where the book can tell.</summary>
    public static string Says(string name, long foretold, long booked, long by, bool newLine, bool gone, IReadOnlyList<string> why)
    {
        string because = why.Count > 0 ? ": " + string.Join("; ", why) : "";
        string Name() => char.ToUpperInvariant(name[0]) + name[1..];
        if (newLine) return $"{Name()}, not foretold{(why.Count > 0 ? because : ": new since you ended the year")}";
        if (gone) return $"{Name()}, foretold at {Money.SignedExact(foretold)}, booked nothing{(why.Count > 0 ? because : "")}";
        bool cost = foretold <= 0 && booked <= 0;
        string how = cost ? (by > 0 ? $"cost {Money.Exact(by)} less than foretold" : $"cost {Money.Exact(-by)} more than foretold")
            : by > 0 ? $"brought {Money.Exact(by)} more than foretold" : $"brought {Money.Exact(-by)} less than foretold";
        return $"{Name()} {how}{because}";
    }

    /// <summary>Why a line came out otherwise: each of the things it stands on that moved between the forecast and the booking, in words.</summary>
    private static List<string> Why(string name, string kind, IReadOnlyDictionary<string, long> was, IReadOnlyDictionary<string, long> now, bool newLine, bool gone)
    {
        var why = new List<string>();
        string own = name.StartsWith(CharterLead, StringComparison.Ordinal) ? name[CharterLead.Length..] : name.StartsWith(PaidCharterLead, StringComparison.Ordinal) ? Before(name[PaidCharterLead.Length..]) : name;
        foreach (var key in was.Keys.Concat(now.Keys).Distinct().Where(k => k.StartsWith(own + Sep, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal))
        {
            string what = key[(own.Length + 1)..]; if (what.StartsWith("kind:", StringComparison.Ordinal)) continue;
            long a = was.GetValueOrDefault(key), b = now.GetValueOrDefault(key);
            if (a != b && Word(what, a, b, newLine, gone) is { Length: > 0 } s) why.Add(s);
        }
        // what bears on every line of a kind: the embargo, the wars, the spikes, a law
        string[] global = kind switch
        {
            "venture" => new[] { "embargo", "wars", "spikes", "vyp" },
            "world" or "station" => new[] { "cpw" },
            "charter" => new[] { "charterpct" },
            "fleet" => new[] { "fleetpct" },
            "tolls" => new[] { "tolls" },
            Systems.RoadSystem.LedgerKind => new[] { "road" },
            _ => Array.Empty<string>(),
        };
        foreach (var g in global)
        {
            long a = was.GetValueOrDefault(Sep + g), b = now.GetValueOrDefault(Sep + g);
            if (a != b && Word(g, a, b, false, false) is { Length: > 0 } s) why.Add(s);
        }
        return why;
    }
    private static string Before(string s) { int i = s.IndexOf(", to ", StringComparison.Ordinal); return i > 0 ? s[..i] : s; }
    private static string Pct(long n) => (n > 0 ? "+" : n < 0 ? "−" : "") + Math.Abs(n) + "%";

    private static string Word(string what, long was, long now, bool newLine, bool gone) => what switch
    {
        "own" => now == 0 ? "no longer yours" : "yours since you ended the year",
        "prosperity" => newLine || gone ? "" : $"the prosperity of its world went from {was} to {now}",
        "siege" => now != 0 ? "a blockade halves what gets out" : "the blockade was lifted",
        "lawless" => newLine || gone ? "" : $"the lawlessness on its lanes went from {was} to {now}",
        "rebellion" => now != 0 ? "it rose in rebellion: only its keep is paid" : "its rebellion ended",
        "governor" => newLine || gone ? "" : now > was ? "an able governor took it in hand" : now < was ? "its governor, who thinks ill of you, keeps a credit of it" : "its governor changed",
        "level" => newLine || gone ? "" : now > was ? $"it was enlarged to level {now}" : $"it went down to level {now}",
        "troubled" => now != 0 ? "a war over its world halves it" : "the war over its world ended",
        "hulls" => newLine || gone ? "" : now > was ? $"it took on {Counted.Hulls(now - was)}, {Counted.Hulls(now)} now" : $"it lost {Counted.Hulls(was - now)}, {Counted.Hulls(now)} now",
        "atwar" => now != 0 ? "your house and the other house of that world went to war: nothing is paid while it lasts" : "the war between your house and the other house of that world ended",
        "withheld" => now != 0 ? "its dues were withheld" : "its dues are paid again",
        "dues" => newLine || gone ? "" : $"its dues went from {ProvinceSystem.DuesName((int)was)} to {ProvinceSystem.DuesName((int)now)}",
        "levy" => now != 0 ? "the house that holds its world went to war, and the levy is owed with the dues" : "the house that holds its world is at peace, and the levy is no longer owed",
        "laidup" => now != 0 ? "it was laid up: only its caretakers are paid" : "it was put back into commission",
        "embargo" => now != 0 ? "the Senate's embargo began: the factors cannot sell" : "the Senate's embargo was lifted",
        "wars" => $"the wars in the Reach went from {was} to {now}",
        "spikes" => $"the goods whose prices spiked went from {was} to {now}",
        "vyp" => $"the laws on ventures' yields went from {Pct(was)} to {Pct(now)}",
        "cpw" => $"the laws on what a world yields went from {Money.Signed(was)} to {Money.Signed(now)} a world",
        "charterpct" => $"the law on charters went from {Pct(was)} to {Pct(now)}",
        "fleetpct" => $"the laws on the fleets' keep went from {Pct(was)} to {Pct(now)}",
        "road" => now > was ? "the Great Road was closed in more places than when it was foretold" : "the Great Road was opened again where it had been closed",
        "tolls" => $"the Senate's law on tolls went from {Money.Signed(was)} to {Money.Signed(now)} a chokepoint",
        _ => "",
    };

    /// <summary>How a charter received is named on the standing ledger, and how one paid is (J-04).</summary>
    public const string CharterLead = "charter · ", PaidCharterLead = "the charter of the ";

    /// <summary>What each line of the house's standing ledger stands on now, keyed by the line's name and the thing ("Sorrow␟prosperity"),
    /// and what bears on all of a kind ("␟embargo"). Values are whole numbers; a yes is 1.</summary>
    public static Dictionary<string, long> Of(World w, Economy? economy, FleetSystem? fleets, string houseId)
    {
        var c = new Dictionary<string, long>(StringComparer.Ordinal);
        var pol = economy?.Policies ?? fleets?.Policies;
        int Law(string key) => pol == null || pol.IsEmpty ? 0 : PolicySystem.Modifier(w, pol, houseId, key) + PolicySystem.ReachModifierFor(w, pol, key, houseId);
        var head = w.House(houseId) is { } house ? Economy.HeadOf(w, house) : null;
        foreach (var h in w.HoldingsOf(houseId).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            string n = h.Name + Sep; c[n + "own"] = 1; c[n + "prosperity"] = h.Prosperity; c[n + "siege"] = w.Sieges.ContainsKey(h.Id) ? 1 : 0;
            c[n + "rebellion"] = h.InRebellion ? 1 : 0;
            c[n + "lawless"] = w.Galaxy?.System(h.SystemId) is { } hs && w.Regions.TryGetValue(hs.RegionId, out var rs) ? rs.Lawlessness : 0;
            int gov = 0;
            if (h.GovernorId.Length > 0 && h.IsPlanet && (w.Char(h.GovernorId)?.Skill("administration") ?? 0) >= Economy.AbleGovernorAdministration) gov++;
            if (head != null && h.GovernorId.Length > 0 && h.GovernorId != head.Id && (w.GetRelationship(h.GovernorId, head.Id)?.Disposition ?? 0) <= Economy.GovernorSkimThreshold) gov--;
            c[n + "governor"] = gov;
            // what is built on the bodies of its system goes with the world, and a blockade halves what gets out of it
            if (economy != null && h.IsPlanet && SystemWorks.Any(w) && w.PlanetOf(h.SystemId) == h)
                foreach (var (work, _) in SystemWorks.Lines(w, economy.Catalog, h.SystemId)) { c[work + Sep + "own"] = 1; c[work + Sep + "siege"] = c[n + "siege"]; }
        }
        foreach (var b in w.BusinessesOf(houseId).OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            string n = b.Name + Sep; c[n + "own"] = 1; c[n + "level"] = b.Level;
            var planet = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId == b.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
            if (planet != null) { c[n + "prosperity"] = planet.Prosperity; c[n + "troubled"] = w.Sieges.ContainsKey(planet.Id) || w.AtWar(houseId, planet.OwnerId) ? 1 : 0; }
            c[n + "lawless"] = w.Galaxy?.System(b.SystemId) is { } vs && w.Regions.TryGetValue(vs.RegionId, out var vr) ? vr.Lawlessness : 0;
        }
        // the provinces of its worlds held under it by others, which pay it dues, and those it holds under others, which pay it what is
        // left of their yield (docs/PROVINCES.md): nothing while the two houses are at war or the world is in revolt
        void Prov(string name, Holding h, Province p, string other)
        {
            string n = name + Sep; c[n + "own"] = 1; c[n + "rebellion"] = h.InRebellion ? 1 : 0; c[n + "atwar"] = w.AtWar(houseId, other) ? 1 : 0;
            c[n + "withheld"] = p.Withheld ? 1 : 0; c[n + "dues"] = ProvinceSystem.DuesOf(w, p); c[n + "levy"] = !w.AtWar(houseId, other) && w.EnemiesOf(h.OwnerId).Any() ? 1 : 0;
        }
        foreach (var h in w.HoldingsOf(houseId).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal))
            for (int i = 1; i < h.Provinces.Count; i++) if (h.Provinces[i].HolderId.Length > 0 && h.Provinces[i].HolderId != houseId) Prov("Dues of " + h.Provinces[i].Name, h, h.Provinces[i], h.Provinces[i].HolderId);
        foreach (var (h, i) in w.ProvincesOf(houseId)) if (i < h.Provinces.Count && h.OwnerId != houseId) Prov(h.Provinces[i].Name, h, h.Provinces[i], h.OwnerId);
        // the ventures of others on the house's worlds, whose charters it takes
        foreach (var b in w.Businesses.Values.Where(x => x.OwnerId != houseId && w.PlanetHolder(x.SystemId) == houseId).OrderBy(x => x.Id, StringComparer.Ordinal))
            c[b.Name + Sep + "level"] = b.Level;
        if (fleets != null)
        {
            var chairId = RegionSystem.CapitalHolder(w)?.Id;
            foreach (var f in w.Fleets.Values.Where(f => FleetSystem.BilledTo(f, chairId) == houseId).OrderBy(f => f.Id, StringComparer.Ordinal))
            {
                string n = FleetName(f) + Sep; c[n + "own"] = 1; c[n + "hulls"] = f.Strength; c[n + "laidup"] = f.LaidUp ? 1 : 0;
            }
        }
        c[Sep + "embargo"] = SenateSystem.Embargoed(w, houseId) ? 1 : 0;
        c[Sep + "wars"] = Math.Min(4, w.Wars.Count + (NationSystem.AtWar(w) != null ? 1 : 0));
        c[Sep + "spikes"] = w.WorldFlags.Count(f => f.StartsWith("price_spike:", StringComparison.Ordinal));
        c[Sep + "vyp"] = Law("venture_yield_pct"); c[Sep + "cpw"] = Law("credits_per_world"); c[Sep + "charterpct"] = Law("charter_pct"); c[Sep + "fleetpct"] = Law("fleet_upkeep_pct");
        c[Sep + "road"] = Systems.RoadSystem.Cuts(w).Count + w.RoadBars.Count + w.RoadRates.Count(k => k.Value == Systems.RoadSystem.Heavy) + w.Wars.Count;
        c[Sep + "tolls"] = pol == null || pol.IsEmpty ? 0 : PolicySystem.ReachModifierFor(w, pol, "tolls_bonus", houseId);
        return c;
    }
    /// <summary>A fleet as the standing ledger names it.</summary>
    public static string FleetName(Fleet f) => f.Office ? f.Name + " (office)" : f.Name;
}
