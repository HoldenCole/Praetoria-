using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The names of the hulls of the Reach (round 2, G-05; docs/MILITARY.md, "Names kept for life"). The reader of science fiction found
/// two hulls of one name in a battle, and a name lost one year sailing again the next; the names were drawn afresh each battle, by the fleet.
/// Now a hull takes a name when it is first counted (launched, or first seen in a battle) and keeps it for life; no two hulls afloat share a
/// name; a name lost in battle is not given again for <see cref="RestYears"/> years, and never again by the house that lost it.
/// <para>Each fleet keeps a roll (<see cref="World.HullRolls"/>), a list of names a class in the order its hulls were counted. The last
/// counted is the first lost, as the wrecks are counted (FleetSystem.ApplyLosses), so the k-th hull of a class (from nought) bears the k-th
/// name of its list. <see cref="Sync"/> brings a house's rolls to its fleets: hulls gone from a fleet without a battle (merged, split off,
/// deserted, laid down) hand their names to the house's fleets that gained hulls of the class, and the rest are freed; new hulls take the
/// next free name of the class's list, in an order of the house's own. A battle retires its sunk hulls' names first (<see cref="Retire"/>).</para>
/// </summary>
public static class HullBook
{
    public const int RestYears = 20;

    /// <summary>The name of the k-th hull (from nought) of a class in a fleet, or "" where the roll has none.</summary>
    public static string Name(World w, string fleetId, string classId, int k) =>
        w.HullRolls.TryGetValue(fleetId, out var r) && r.Names.TryGetValue(classId, out var l) && k >= 0 && k < l.Count ? l[k] : "";

    /// <summary>A fleet's hulls by class, as the battle counts them: a fleet without a list of classes is that many of the default class.</summary>
    public static Dictionary<string, int> Counts(Fleet f, string defaultClass) =>
        f.Ships.Count > 0 ? f.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value, StringComparer.Ordinal)
        : f.Strength > 0 ? new Dictionary<string, int>(StringComparer.Ordinal) { [defaultClass] = f.Strength } : new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Every name afloat now, in any fleet's roll.</summary>
    public static HashSet<string> Afloat(World w) => w.HullRolls.Values.SelectMany(r => r.Names.Values.SelectMany(l => l)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether a name may be given to a new hull of a house: not afloat, not lost in the last <see cref="RestYears"/> years, and
    /// never lost by this house.</summary>
    public static bool Free(World w, string houseId, string name) => !Taken(w, houseId).Contains(name);
    /// <summary>The names a house may not give a new hull now: those afloat, those lost in the last <see cref="RestYears"/> years, and those
    /// it ever lost.</summary>
    public static HashSet<string> Taken(World w, string houseId)
    {
        var taken = Afloat(w);
        foreach (var x in w.HullsLost) if (x.HouseId == houseId || x.Turn > w.Turn - RestYears) taken.Add(x.Name);
        return taken;
    }

    /// <summary>Bring every house's rolls to its fleets.</summary>
    public static void SyncAll(World w, BattleWords words, string defaultClass)
    {
        var houses = w.Fleets.Values.Select(f => f.OwnerId).Concat(w.HullRolls.Values.Select(r => r.Owner)).Distinct().OrderBy(h => h, StringComparer.Ordinal).ToList();
        foreach (var h in houses) Sync(w, h, words, defaultClass);
    }

    /// <summary>Bring one house's rolls to its fleets: see the class's summary.</summary>
    public static void Sync(World w, string houseId, BattleWords words, string defaultClass)
    {
        // a fleet gone to another house keeps its names: its roll goes with it
        foreach (var (id, r) in w.HullRolls.Where(x => w.Fleets.TryGetValue(x.Key, out var f) && f.OwnerId != x.Value.Owner).ToList()) r.Owner = w.Fleets[id].OwnerId;
        var surplus = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Spare(string cls, IEnumerable<string> names) { if (!surplus.TryGetValue(cls, out var l)) surplus[cls] = l = new(); l.AddRange(names); }
        // a fleet of the house gone (merged into another, or lost without a battle): its names are spare
        foreach (var id in w.HullRolls.Where(x => x.Value.Owner == houseId && !w.Fleets.ContainsKey(x.Key)).Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToList())
        {
            foreach (var (cls, l) in w.HullRolls[id].Names.OrderBy(k => k.Key, StringComparer.Ordinal)) Spare(cls, l);
            w.HullRolls.Remove(id);
        }
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        var want = new List<(HullRoll Roll, string Cls, int Need)>();
        foreach (var f in fleets)
        {
            var counts = Counts(f, defaultClass);
            if (!w.HullRolls.TryGetValue(f.Id, out var roll)) { if (counts.Count == 0) continue; w.HullRolls[f.Id] = roll = new HullRoll { Owner = houseId }; }
            // hulls gone from the fleet: the last counted go first, as they are lost
            foreach (var cls in roll.Names.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
            {
                var l = roll.Names[cls]; int n = counts.GetValueOrDefault(cls);
                if (l.Count > n) { Spare(cls, l.Skip(n).Reverse()); l.RemoveRange(n, l.Count - n); }
                if (l.Count == 0) roll.Names.Remove(cls);
            }
            foreach (var (cls, n) in counts.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                int have = roll.Names.TryGetValue(cls, out var l) ? l.Count : 0;
                if (n > have) want.Add((roll, cls, n - have));
            }
            if (roll.Names.Count == 0 && counts.Count == 0) w.HullRolls.Remove(f.Id);
        }
        if (want.Count == 0) return;
        HashSet<string>? taken = null;
        foreach (var (roll, cls, need) in want)
        {
            if (!roll.Names.TryGetValue(cls, out var l)) roll.Names[cls] = l = new();
            for (int i = 0; i < need; i++)
            {
                // a hull that came from another fleet of the house keeps its name
                if (surplus.TryGetValue(cls, out var spare) && spare.Count > 0) { l.Add(spare[0]); spare.RemoveAt(0); continue; }
                taken ??= Taken(w, houseId);
                string name = Fresh(houseId, cls, words, taken);
                l.Add(name); if (name.Length > 0) taken.Add(name);
            }
        }
    }

    /// <summary>The next free name of a class's list for a house, in an order of the house's own (past the list, a name is joined to a
    /// second, "Grey Kestrel", and past those comes round with a number, "Kestrel II"); "" where the list is empty.</summary>
    public static string Fresh(string houseId, string cls, BattleWords words, HashSet<string> taken)
    {
        var list = words.HullNames.TryGetValue(cls, out var l) && l.Count > 0 ? l : words.HullNames.TryGetValue("hull", out var g) ? g : new List<string>();
        if (list.Count == 0) return "";
        var order = list.OrderBy(n => Hash($"{houseId}|{cls}|{n}")).ThenBy(n => n, StringComparer.Ordinal).ToList();
        foreach (var n in order) if (!taken.Contains(n)) return n;
        // the names joined to a second one: each time round the list the house's order of the seconds has moved on, so no two running are alike
        if ((words.HullSeconds.TryGetValue(cls, out var s) && s.Count > 0) || words.HullSeconds.TryGetValue("hull", out s) && s.Count > 0)
        {
            var seconds = s.OrderBy(x => Hash($"{houseId}|{cls}|{x}")).ThenBy(x => x, StringComparer.Ordinal).ToList();
            for (int lap = 0; lap < seconds.Count; lap++)
                for (int i = 0; i < order.Count; i++) { string name = seconds[(lap + i) % seconds.Count].Replace("{n}", order[i]); if (!taken.Contains(name)) return name; }
        }
        for (int lap = 2; lap <= 12; lap++)
            foreach (var n in order) { string name = n + " " + SystemWorks.Roman(lap); if (!taken.Contains(name)) return name; }
        return "";
    }

    /// <summary>The hulls sunk, taken or scattered in a battle: their names leave their fleets' rolls and are kept as lost.</summary>
    public static void Retire(World w, string houseId, IEnumerable<string> names, int turn)
    {
        foreach (var name in names.Where(n => n.Length > 0))
        {
            foreach (var r in w.HullRolls.Values.Where(r => r.Owner == houseId))
                foreach (var l in r.Names.Values) if (l.Remove(name)) goto done;
            done:
            if (!w.HullsLost.Any(x => x.Name == name && x.HouseId == houseId && x.Turn == turn)) w.HullsLost.Add(new LostHull { Name = name, HouseId = houseId, Turn = turn });
        }
    }

    /// <summary>A fleet lost whole (scattered): every name in its roll is lost.</summary>
    public static void RetireFleet(World w, Fleet f, int turn)
    {
        if (!w.HullRolls.TryGetValue(f.Id, out var r)) return;
        foreach (var name in r.Names.Values.SelectMany(l => l).Where(n => n.Length > 0)) w.HullsLost.Add(new LostHull { Name = name, HouseId = f.OwnerId, Turn = turn });
        w.HullRolls.Remove(f.Id);
    }

    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
}
