using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One thing a place is known for: a great work standing or being raised, a great city, a fortress, a yard, a market or a
/// house of study. <see cref="Picture"/> is the picture of it (img/works), empty for the lesser ones, which are drawn as signs.</summary>
public sealed record Landmark(string Kind, string Name, string Picture, bool Rising);

/// <summary>What the map marks each place by (docs/GALAXY.md, "The living map"; the owner, 27 December 2026: "being able to see where
/// certain worlds, fleets, great works, and important locations are"). Read from the world as it stands; nothing is stored.</summary>
public static class MapLandmarks
{
    public const string Work = "work", City = "city", Fortress = "fortress", Yard = "yard", Market = "market", Study = "study", Town = "town", FreeTown = "freetown", Picket = "picket", PicketDark = "picketdark", Hall = "hall", Vast = "vast", VastRuin = "vastruin", Kind = "kind";

    private static readonly Dictionary<string, string> Trades = new(StringComparer.Ordinal)
    { ["fortress"] = Fortress, ["orbital_yard"] = Yard, ["trade_hub"] = Market, ["research_station"] = Study };

    /// <summary>The landmarks of every system that has any, the greatest first.</summary>
    public static Dictionary<string, List<Landmark>> For(World w, HoldingCatalog cat)
    {
        var all = new Dictionary<string, List<Landmark>>(StringComparer.Ordinal);
        void Add(string systemId, Landmark m) { if (systemId.Length == 0) return; if (!all.TryGetValue(systemId, out var l)) all[systemId] = l = new List<Landmark>(); if (!l.Contains(m)) l.Add(m); }

        foreach (var b in w.BodyWorks.OrderBy(b => b.Id, StringComparer.Ordinal))
            if (cat.Work(b.DefId) is { IsMegastructure: true } d) Add(b.SystemId, new Landmark(Work, d.Name, d.Id, false));
        foreach (var p in w.Projects.Where(p => SystemWorks.IsGreat(cat, p)).OrderBy(p => p.TargetId, StringComparer.Ordinal))
            Add(SystemWorks.Parse(p.TargetId).systemId, new Landmark(Work, cat.Work(p.DefId)!.Name, p.DefId, true));
        foreach (var (kind, world, index) in CitySystem.Great(w, cat))
            Add(world.SystemId, new Landmark(City, world.Provinces[index].City + ", " + kind.Name, kind.Building ?? "", false));
        foreach (var h in w.Holdings.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
            if (Trades.TryGetValue(h.Specialization, out var kind)) Add(h.SystemId, new Landmark(kind, cat.Spec(h.Specialization)?.Name ?? h.Name, "", false));
        foreach (var t in w.Towns.Where(t => t.Stage >= 2 && TownSystem.Known(w, t)).OrderBy(t => t.Id, StringComparer.Ordinal)) Add(t.SystemId, new Landmark(t.Stage == 3 ? FreeTown : Town, t.Name, "", false));   // the far country (docs/STIRRINGS.md)
        if (w.Picket is { } pk) Add(pk.SystemId, new Landmark(pk.State == "standing" ? Picket : PicketDark, pk.Name, "", false));   // the posting nobody wants (docs/PICKET.md)
        if (w.Vast is { } v && VastSystem.PlanOf(w) is { } vp) Add(v.SystemId, new Landmark(v.State == "ruin" ? VastRuin : Work, vp.Name, v.State == "ruin" ? "" : vp.Picture, v.State is "building" or "halted"));   // the work that divides the Reach (docs/VAST_WORK.md)
        foreach (var h in w.Halls) if (HallSystem.OrderOf(h.Id) is { } o) Add(h.SystemId, new Landmark(Hall, "The hall of " + Counted.Mid(o.Name), "", false));   // the companies of honour (docs/HALLS.md)
        if (w.Galaxy is { } g) foreach (var s in g.Systems.Keys.Where(s => w.PlanetHolder(s) != null).OrderBy(s => s, StringComparer.Ordinal)) if (WorldKinds.Of(w, s) is { } k) Add(s, new Landmark(Kind + "-" + k.Id, k.Name, "", false));   // worlds of more kinds (docs/WORLD_KINDS.md)
        return all;
    }
}
