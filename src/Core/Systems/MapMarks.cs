using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The year's marks on the map (docs/GALAXY.md, "The year played back"): what happened where, written by the systems that do it
/// and read only by the map. RNG-free; nothing in the engine reads them back.</summary>
public static class MapMarks
{
    public const string Battle = "battle", Taken = "taken", Siege = "siege", Rising = "rising", Raid = "raid", Colony = "colony", Work = "work", BrokeAway = "broke_away";
    /// <summary>The most a year keeps: past it the oldest of the kind already most often marked gives way.</summary>
    public const int MostAYear = 80;

    /// <summary>As the year turns, last year's marks are struck out.</summary>
    public static void Open(World w) => w.MapMarks.Clear();

    /// <summary>A thing done at a system this year. One of a kind at a system a year: a second only replaces the first's words.</summary>
    public static void Add(World w, string kind, string systemId, int half, string houseId, string otherId, string text)
    {
        if (string.IsNullOrEmpty(systemId)) return;
        half = Math.Clamp(half, 0, 24);
        var same = w.MapMarks.FirstOrDefault(m => m.Kind == kind && m.SystemId == systemId);
        if (same != null) { same.Text = text; same.HouseId = houseId; same.OtherId = otherId; return; }
        if (w.MapMarks.Count >= MostAYear)
        {
            var most = w.MapMarks.GroupBy(m => m.Kind).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
            w.MapMarks.Remove(w.MapMarks.First(m => m.Kind == most));
        }
        w.MapMarks.Add(new MapMark { Kind = kind, SystemId = systemId, Half = half, HouseId = houseId ?? "", OtherId = otherId ?? "", Text = text });
    }

    /// <summary>The half-month of a month (0 to 11) of the year: its middle. -1 (all year) and anything past the year is its turn.</summary>
    public static int HalfOf(int month) => month < 0 || month > 11 ? 24 : 2 * month + 1;

    /// <summary>For a thing the year does not date (a rising, a raid, a work finished): a half-month of the year fixed by the place and the
    /// year, so the playback spreads them through it and shows the same each time it is played.</summary>
    public static int Sometime(World w, string systemId)
    {
        uint h = 2166136261; foreach (var ch in systemId + "|" + w.Turn) h = (h ^ ch) * 16777619;
        return 3 + (int)(h % 19);
    }

    /// <summary>A fleet's step on its way: the first step is where it lay as the year began.</summary>
    public static void Step(Fleet f, string from, string to, int half)
    {
        if (f.Track.Count == 0) f.Track.Add(new TrackStep { SystemId = from, Half = 0 });
        f.Track.Add(new TrackStep { SystemId = to, Half = Math.Clamp(half, 1, 24) });
    }
}
