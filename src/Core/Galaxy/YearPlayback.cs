using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Galaxy;

/// <summary>One step of a fleet's way through the year as the map plays it back: where, when (half-months, 0 to 24), and whether the
/// player's house could see it there.</summary>
public sealed record MapStep(string SystemId, int Half, bool Seen);
/// <summary>A fleet's way through the year that ended, for the map's playback (docs/GALAXY.md, "The year played back").</summary>
public sealed record MapTrack(string FleetId, string Name, string OwnerId, string OwnerName, string Accent, int Strength, bool IsPlayer, bool Raider, string Side, IReadOnlyList<MapStep> Steps);
/// <summary>A thing that happened at a place in the year, as the map marks it.</summary>
public sealed record MapYearMark(string Kind, string SystemId, int Half, string HouseId, string OtherId, string Text, bool Ours);
/// <summary>The year that ended, as the map plays it back: the fleets' ways and what happened where.</summary>
public sealed record MapYear(int Turn, int Year, IReadOnlyList<MapTrack> Tracks, IReadOnlyList<MapYearMark> Marks)
{
    public bool Empty => Tracks.Count == 0 && Marks.Count == 0;
}

/// <summary>The year played back on the map (docs/GALAXY.md, "The year played back"): the player's own fleets' ways in full; another
/// house's only where the player could see it (the systems it holds and those next to them, and those its own fleets lay in or passed
/// through, with theirs next to them), as the intel picture sees fleets; raiders, who are talked about on every lane, in full. What
/// happened where is public: battles, worlds taken, sieges laid, risings, raids, colonies, great works.</summary>
public static class YearPlayback
{
    /// <summary>The year the playback is of: the one that ended as this one began (as a battle's year is, BattleRecord.Year).</summary>
    public static int Played(World w) => Math.Max(1, w.Turn - 1);

    public static MapYear For(World w)
    {
        var player = w.Protagonist?.HouseId;
        var tracks = new List<MapTrack>(); var marks = new List<MapYearMark>();
        if (w.Galaxy == null || player == null) return new MapYear(w.Turn, Played(w), tracks, marks);
        var seen = FleetSystem.Watched(w);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == player && f.Track.Count > 0))
            foreach (var st in f.Track) { seen.Add(st.SystemId); foreach (var n in w.Galaxy.Neighbors(st.SystemId)) seen.Add(n); }
        foreach (var f in w.Fleets.Values.Where(f => f.Track.Count > 1 && !f.IsAway).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            bool mine = f.OwnerId == player, raider = f.OwnerId == PirateSystem.HouseId || World.Outsider(f.OwnerId);
            var steps = f.Track.Select(s => new MapStep(s.SystemId, s.Half, mine || raider || seen.Contains(s.SystemId))).ToList();
            if (!mine && !raider)
            {
                // a lane is seen when both its ends are: a fleet that only skirted the watch is not shown at all
                bool any = false; for (int i = 1; i < steps.Count; i++) if (steps[i].Seen && steps[i - 1].Seen) { any = true; break; }
                if (!any) continue;
            }
            var house = w.House(f.OwnerId);
            int strength = mine || raider ? f.Strength : w.Intel.TryGetValue(f.Id, out var intel) && intel.Confidence > 0 ? intel.Strength : f.Strength;
            string side = mine ? "mine" : w.AtWar(player, f.OwnerId) ? "foe" : "other";
            tracks.Add(new MapTrack(f.Id, f.Name, f.OwnerId, house?.Name ?? f.OwnerId, raider ? "#a3324a" : house?.AccentColor ?? GalaxyProjection.UnclaimedAccent, strength, mine, raider, side, steps));
        }
        foreach (var m in w.MapMarks.OrderBy(m => m.Half).ThenBy(m => m.SystemId, StringComparer.Ordinal))
            if (w.Galaxy.System(m.SystemId) != null)
                marks.Add(new MapYearMark(m.Kind, m.SystemId, m.Half, m.HouseId, m.OtherId, m.Text, m.HouseId == player || m.OtherId == player));
        return new MapYear(w.Turn, Played(w), tracks, marks);
    }
}
