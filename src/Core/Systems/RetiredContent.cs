using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What the content no longer has, as a game saved before it was taken out may still hold it (docs/CITIES.md, "Kinds taken out";
/// the owner, 2026-12-05: "the game has no religion. Remove the holy cities and the temples, and every other trace of religion").
/// Run each time a game is opened, before anything reads the world; a world that holds none of it is not touched. This file is
/// the one place the old ids are named (tests/NoReligionHTests.cs looks for the words everywhere else). A city of a kind taken
/// out is laid out again by <see cref="CitySystem.Seed"/>, by the rule that lays out every city.
/// <list type="bullet">
/// <item>A work that was recast under a new id keeps its place, its level and its holder.</item>
/// <item>A work taken out comes down, and the house that holds it is paid back what it cost to build, every level of it, at the
/// game's setting for how easy money is. One still being built stops, and what was paid on it is handed back.</item>
/// <item>The edict recast under a new id: one in force takes the new name, and the years before it may be issued again carry over.</item>
/// <item>The kind of heirloom recast: the thing keeps its holder and its worth, and takes the new kind and name.</item>
/// <item>A save made in the middle of the year: an answer already given under an old id is kept under the new one.</item>
/// </list>
/// </summary>
public static class RetiredContent
{
    /// <summary>Works recast under a new id: old id, new id.</summary>
    public static readonly IReadOnlyDictionary<string, string> WorksRecast = new Dictionary<string, string> { ["hermitage"] = "retreat", ["ice_choir"] = "singing_hall" };
    /// <summary>Works taken out, and what one cost at its first level when it was in the game (credits in hundreds, as content prices).</summary>
    public static readonly IReadOnlyDictionary<string, Resources> WorksTakenOut = new Dictionary<string, Resources>
    {
        ["great_temple"] = new Resources { Credits = 22, Materials = 16 },
        ["pilgrim_basilica"] = new Resources { Credits = 16, Materials = 12 },
    };
    /// <summary>Edicts recast under a new id.</summary>
    public static readonly IReadOnlyDictionary<string, string> EdictsRecast = new Dictionary<string, string> { ["thanksgiving"] = "public_holiday" };
    /// <summary>Kinds of heirloom recast: old kind, new kind. A thing made to order is named for its kind ("the Vega statue"), and the name changes with it.</summary>
    public static readonly IReadOnlyDictionary<string, string> HeirloomsRecast = new Dictionary<string, string> { ["shrine"] = WealthSystem.Statue };
    /// <summary>World flags renamed.</summary>
    public static readonly IReadOnlyDictionary<string, string> FlagsRenamed = new Dictionary<string, string> { ["kin_asks_blessing"] = CourtshipSystem.KinAsksFlag };
    /// <summary>Answers to the year's reports recast under a new id (a save made in the middle of the year keeps the answers given).</summary>
    public static readonly IReadOnlyDictionary<string, string> ChoicesRecast = new Dictionary<string, string>
    { ["send_your_blessing"] = "send_your_good_wishes", ["bless_it_before_the_house"] = "approve_it_before_the_house" };
    /// <summary>The answer to a question of leave to marry recast under a new id, and the words an answered one keeps.</summary>
    public static readonly IReadOnlyDictionary<string, string> LeaveAnswersRecast = new Dictionary<string, string> { ["bless"] = "give" };
    /// <summary>Systems grown under a name of religion, renamed in a game saved with them (the persona loop, round 2, A-05: "Parson's
    /// Light"). The system keeps its id, so whatever stands there or sails to it is where it was.</summary>
    public static readonly IReadOnlyDictionary<string, string> SystemsRenamed = new Dictionary<string, string> { ["Parson's Light"] = "Pedlar's Light" };
    public static readonly IReadOnlyDictionary<string, string> LeaveWordsRecast = new Dictionary<string, string> { ["your blessing"] = "your leave" };

    /// <summary>What a work taken out is paid back at: its first level's price at this game's setting, times the levels paid for
    /// (a level costs the price times the level it leaves, so the third level stands on four prices).</summary>
    public static Resources Refund(World w, Resources price, int level)
    {
        int pct = MoneySettings.ReturnPct(w.MoneyEase), levels = 1 + Math.Max(0, level - 1) * Math.Max(1, level) / 2;
        var back = new Resources();
        foreach (var r in Resource.All) { int n = price.Get(r); if (n > 0) back.Set(r, Math.Max(1, (int)Math.Ceiling(n * 100.0 / pct)) * levels); }
        return back;
    }

    public static void Apply(World w, ContentDatabase content)
    {
        var cat = content.Holdings;
        void Pay(string houseId, Resources r) { if (w.House(houseId) is { } h) h.Treasury.Add(r); }

        foreach (var h in w.Holdings.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            Recast(h.Buildings, h.Upgrades);
            foreach (var id in h.Buildings.Where(WorksTakenOut.ContainsKey).ToList())
            { Pay(h.OwnerId, Refund(w, WorksTakenOut[id], h.LevelOf(id))); h.Buildings.Remove(id); h.Upgrades.Remove(id); }
            for (int i = 0; i < h.Provinces.Count; i++)
            {
                var p = h.Provinces[i]; Recast(p.Buildings, p.BuildingLevels);
                string holder = i == 0 || p.HolderId.Length == 0 ? h.OwnerId : p.HolderId;
                foreach (var id in p.Buildings.Where(WorksTakenOut.ContainsKey).ToList())
                { Pay(holder, Refund(w, WorksTakenOut[id], p.LevelOf(id))); p.Buildings.Remove(id); p.BuildingLevels.Remove(id); }
            }
        }
        foreach (var x in w.BodyWorks.ToList())
        {
            if (WorksRecast.TryGetValue(x.DefId, out var now)) { if (x.Id.EndsWith("_" + x.DefId, StringComparison.Ordinal)) x.Id = x.Id[..^x.DefId.Length] + now; x.DefId = now; }
            else if (WorksTakenOut.TryGetValue(x.DefId, out var price)) { Pay(w.PlanetHolder(x.SystemId) ?? x.BuiltBy, Refund(w, price, x.Level)); w.BodyWorks.Remove(x); }
        }
        foreach (var p in w.Projects.ToList())
        {
            if (WorksRecast.TryGetValue(p.DefId, out var now)) { p.DefId = now; if (cat.Work(now) is { } def) p.Name = def.Name; }
            else if (WorksTakenOut.ContainsKey(p.DefId)) { Pay(p.OwnerId, p.Paid); w.Projects.Remove(p); }
        }

        foreach (var e in w.Edicts)
            if (EdictsRecast.TryGetValue(e.DefId, out var now)) { e.DefId = now; if (content.Edicts.Def(now) is { } d) e.Name = d.Name; }
        foreach (var (was, now) in EdictsRecast)
            foreach (var key in w.WorldCounters.Keys.Where(k => (k.StartsWith("edict_again:", StringComparison.Ordinal) || k.StartsWith("edicts_of:", StringComparison.Ordinal)) && k.EndsWith(":" + was, StringComparison.Ordinal)).ToList())
            { w.WorldCounters[key[..^was.Length] + now] = w.WorldCounters[key]; w.WorldCounters.Remove(key); }

        foreach (var item in w.Heirlooms)
            if (HeirloomsRecast.TryGetValue(item.Kind, out var now))
            { if (item.Name.EndsWith(" " + item.Kind, StringComparison.Ordinal)) item.Name = item.Name[..^item.Kind.Length] + now; item.Kind = now; }

        if (w.Galaxy != null)
            foreach (var s in w.Galaxy.Systems.Values)
                if (SystemsRenamed.TryGetValue(s.Name, out var named)) s.Name = named;

        foreach (var (was, now) in FlagsRenamed)
        {
            if (w.WorldFlags.Remove(was)) w.WorldFlags.Add(now);
            if (w.WorldCounters.Remove("mark:" + was, out int at)) w.WorldCounters["mark:" + now] = at;
        }

        if (w.MidYear is { } mid)
        {
            foreach (var r in mid.Reports) if (ChoicesRecast.TryGetValue(r.ChosenId, out var now)) r.ChosenId = now;
            foreach (var q in mid.Questions.Where(q => q.Kind == Presentation.Questions.Leave))
            {
                if (LeaveAnswersRecast.TryGetValue(q.ChosenId, out var now)) q.ChosenId = now;
                foreach (var (was, said) in LeaveWordsRecast) { q.Body = q.Body.Replace(was, said, StringComparison.Ordinal); q.Answer = q.Answer.Replace(was, said, StringComparison.Ordinal); }
            }
        }
    }

    /// <summary>A place's buildings and their levels, the recast ones under their new ids.</summary>
    private static void Recast(List<string> buildings, Dictionary<string, int> levels)
    {
        for (int i = 0; i < buildings.Count; i++) if (WorksRecast.TryGetValue(buildings[i], out var now)) buildings[i] = now;
        foreach (var (was, now) in WorksRecast) if (levels.Remove(was, out int lv)) levels[now] = lv;
    }
}
