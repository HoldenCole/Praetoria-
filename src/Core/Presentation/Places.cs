using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>One place the map's search found: the system the map goes to, the name as the list shows it, a line under it, and whether
/// it is the player's.</summary>
public sealed record PlaceHit(string SystemId, string Label, string Sub, bool Mine);

/// <summary>
/// Places by their names (docs/QOL_PLAYTEST.md, item 5). A holding often has a name of its own that is not its system's: the Old Lion's
/// agri-world is The Lion's March, in Greywater. A player who reads "The Lion's March" in an alert looks for it on the map and finds
/// Greywater, so every row and alert that names a holding names its system after it ("The Lion's March · Greywater"), and the map writes
/// the holding's name under the system's. The map's search finds a place by any of its names.
/// </summary>
public static class Places
{
    /// <summary>The joint between a holding's name and its system's.</summary>
    public const string Joint = " · ";

    /// <summary>A holding with its system: "The Lion's March · Greywater"; the holding's name alone where it already says the system
    /// ("Greywater", "Greywater Station") or the system is not known.</summary>
    public static string Holding(World w, Holding h)
    {
        var sys = w.Galaxy?.System(h.SystemId)?.Name;
        return string.IsNullOrEmpty(sys) || Says(h.Name, sys) ? h.Name : h.Name + Joint + sys;
    }

    /// <summary>The same for a holding named by its id; the id itself when there is no such holding.</summary>
    public static string Holding(World w, string holdingId) => w.Holding(holdingId) is { } h ? Holding(w, h) : holdingId;

    /// <summary>The name of the system's own world where it is not the system's name: what the map writes under the system's label
    /// ("The Lion's March" under Greywater). Empty where the names agree, or nobody holds the world.</summary>
    public static string Under(World w, string systemId)
    {
        var sys = w.Galaxy?.System(systemId)?.Name; var h = w.PlanetOf(systemId);
        return h == null || string.IsNullOrEmpty(sys) || Says(h.Name, sys) ? "" : h.Name;
    }

    /// <summary>Whether a holding's name already says its system's: the same name, or one that holds it as a word ("Greywater Station").</summary>
    private static bool Says(string holding, string system) =>
        holding.Equals(system, StringComparison.OrdinalIgnoreCase)
        || (" " + holding + " ").Contains(" " + system + " ", StringComparison.OrdinalIgnoreCase);

    /// <summary>The map's search (docs/WEB_CLIENT.md, "The map's keys and search"): systems, holdings, the worlds and moons in a system and
    /// the chief cities, by any part of their names, the case not minded. A name that begins with what was typed comes before one that
    /// only holds it, a word that begins with it before a word that holds it, and the player's own before the rest; one row a system,
    /// under the first name of it that matched. Nothing for fewer than two letters.</summary>
    public static IReadOnlyList<PlaceHit> Find(World w, string query, int max = 8)
    {
        var q = (query ?? "").Trim(); if (q.Length < 2 || w.Galaxy == null) return Array.Empty<PlaceHit>();
        string mine = w.Protagonist?.HouseId ?? "";
        var found = new List<(int rank, PlaceHit hit)>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        int Rank(string name)
        {
            if (name.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return 0;
            if (name.Split(' ', '-', '\'').Any(x => x.StartsWith(q, StringComparison.OrdinalIgnoreCase))) return 1;
            return name.Contains(q, StringComparison.OrdinalIgnoreCase) ? 2 : -1;
        }
        void Add(string systemId, string name, string label, string sub, int kind)
        {
            int r = Rank(name); if (r < 0) return;
            bool own = w.PlanetHolder(systemId) == mine && mine.Length > 0;
            found.Add((r * 10 + kind - (own ? 5 : 0), new PlaceHit(systemId, label, sub, own)));
        }
        foreach (var s in w.Galaxy.Systems.Values.OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            var region = w.Galaxy.Region(s.RegionId)?.Name ?? "";
            var held = w.PlanetOf(s.Id); var holder = held != null ? w.House(held.OwnerId)?.Name : null;
            string sub = (holder != null ? (held!.OwnerId == mine ? "yours" : holder) : "held by no one") + (region.Length > 0 ? Joint + region : "");
            Add(s.Id, s.Name, s.Name + (Under(w, s.Id) is { Length: > 0 } u ? Joint + u : ""), sub, 0);
            foreach (var h in w.Holdings.Values.Where(h => h.SystemId == s.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
            {
                Add(s.Id, h.Name, Holding(w, h), (w.House(h.OwnerId)?.Name is { } on ? (h.OwnerId == mine ? "yours" : on) : "held by no one") + (h.IsPlanet ? "" : Joint + "a station"), 1);
                foreach (var p in h.Provinces.Where(p => p.City.Length > 0)) Add(s.Id, p.City, p.City + Joint + s.Name, "a city of " + h.Name, 3);
            }
            foreach (var b in s.Bodies.Where(b => !b.IsSpace && b.Name.Length > 0 && !b.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase))) Add(s.Id, b.Name, b.Name + Joint + s.Name, "in " + s.Name, 4);
        }
        var hits = new List<PlaceHit>();
        foreach (var (_, hit) in found.OrderBy(x => x.rank).ThenBy(x => x.hit.Label, StringComparer.Ordinal))
        {
            if (!seen.Add(hit.SystemId)) continue;
            hits.Add(hit); if (hits.Count >= max) break;
        }
        return hits;
    }
}
