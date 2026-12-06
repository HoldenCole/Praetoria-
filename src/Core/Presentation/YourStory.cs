using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// "Your story so far" on the You window (the persona loop, round 2, B-14: "lists only years 9 to 20; The First Case (year 1) and The Great
/// Trial (year 8) are gone from it"): the whole of a life, newest first, by the year. Every line the chronicle wrote of the head from a
/// report, and from the record of the life the deeds that turn it (a rank, an office, the headship, a victory, a wedding, a child, a fall).
/// A turning point is a set piece's line or one of those deeds; the window shows only those when the list is long, and all at a toggle.
/// Read only.
/// </summary>
public static class YourStory
{
    /// <summary>One line of the story: its year, its words, and whether it is a turning point.</summary>
    public sealed record Line(int Year, string Text, bool Turning);
    /// <summary>One year of the story, its lines in the order they were written, the latest last.</summary>
    public sealed record Year(int Number, IReadOnlyList<Line> Lines);

    /// <summary>A story of more lines than this opens on its turning points only.</summary>
    public const int LongAt = 24;

    /// <summary>The kinds of deed in the record of a life that turn it.</summary>
    public static readonly HashSet<string> TurningDeeds = new(StringComparer.Ordinal)
        { "head", "victory", "office", "fulfilled", "rank", "wed", "child", "retired", "adopted", "venture", Systems.LifeSystem.FallKind, Systems.LifeSystem.BloodKind, "disgrace", "wound" };

    /// <summary>Every line of the head's story, newest year first.</summary>
    public static List<Year> For(World w, ContentDatabase content, Character p, bool turningOnly = false)
    {
        var lines = new List<(int year, int order, Line line)>(); int order = 0;
        var said = new HashSet<string>(StringComparer.Ordinal);
        foreach (var h in w.History)
        {
            order++;
            if (h.EventId == null || !h.Text.Contains(p.Name, StringComparison.Ordinal) || !said.Add(h.Text)) continue;
            bool turning = content.Event(h.EventId)?.Tier == EventTier.Setpiece;
            lines.Add((h.Turn, order, new Line(h.Turn, h.Text, turning)));
        }
        if (p.Life != null)
            foreach (var d in p.Life.Deeds.Where(d => TurningDeeds.Contains(d.Kind)))
                if (said.Add(d.Text)) lines.Add((d.Turn, int.MaxValue / 2 + order++, new Line(d.Turn, d.Text, true)));
        return lines.Where(x => !turningOnly || x.line.Turning)
            .GroupBy(x => x.year).OrderByDescending(g => g.Key)
            .Select(g => new Year(g.Key, g.OrderBy(x => x.order).Select(x => x.line).ToList())).ToList();
    }

    /// <summary>How many lines the whole story holds.</summary>
    public static int Count(IEnumerable<Year> years) => years.Sum(y => y.Lines.Count);
}
