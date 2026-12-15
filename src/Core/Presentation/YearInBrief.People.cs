using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The lines of the year in brief about people beyond the house, under The people (the persona loop, round 2; docs/EVENTS.md, "Deaths that
/// change your world"): a death of one the head had a recorded tie with, with the reason between them in words (B-01), and every slight
/// given or taken by the house in the year, in its own words, with the person's portrait (B-16: "none was ever told to me when it
/// happened"). Quiet: a line, never a pop-up. Read only.
/// </summary>
public static partial class YearInBrief
{
    /// <summary>The slights of the year told at most this many, the latest first.</summary>
    public const int SlightsTold = 6;

    private static IEnumerable<BriefLine> PeopleLines(World w, ContentDatabase content, int year, string mine)
    {
        var p = w.Protagonist; if (p == null) yield break;
        // a death of one the head had a tie with: the reason between them, as it was kept when they died (the regard book lets it go)
        foreach (var (key, _) in w.WorldCounters.Where(kv => kv.Key.StartsWith(YearMoments.TieDiedPrefix, StringComparison.Ordinal) && kv.Value == year).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
        {
            if (w.Char(key[YearMoments.TieDiedPrefix.Length..]) is not { Alive: false } dead) continue;
            if (w.WorldCounters.ContainsKey(YearMoments.ChiefFoeDiedPrefix + dead.Id)) continue;   // the enemy's own moment says it
            if (p.Life?.Deeds.Any(d => d.Kind == "friend" && d.About == dead.Id && d.Turn == year) == true) continue;   // and the old friend's
            if (YearMoments.WasMourned(w, dead.Id)) continue;   // and a death in the spouse's family, told as the family's news (round 3)
            if (w.Counter(YearMoments.FallenPrefix + dead.Id) == year) continue;   // and a death that changes your world, its moment's line (round 4, dynast R6)
            string why = YearMoments.DiedWhy(w, dead, p), of = w.House(dead.HouseId) is { } theirs ? " of " + theirs.Name : "";
            // with no reason between you, who they were to you, as it was kept when they died ("of your year at the Academy")
            if (why.Length == 0 && w.Facts.TryGetValue(YearMoments.DiedTieFact + dead.Id, out var tie) && tie.Length > 0) why = tie;
            yield return new BriefLine(People, "info", $"{dead.Name}{of}{(why.Length > 0 ? ", " + why + "," : "")} died at {dead.Age}.", "person:" + dead.Id, dead.Id);
        }
        // the slights of the year: each is kept on both sides with the same words, so it is told once, from the side of the one slighted
        var told = new HashSet<string>(StringComparer.Ordinal); var slights = new List<(int at, BriefLine line)>();
        for (int i = 0; i < w.RegardNotes.Count; i++)
        {
            var n = w.RegardNotes[i];
            if (n.Cause != RegardBook.Slight || n.Deeds is not { Count: > 0 } deeds) continue;
            var a = w.Char(n.FromId); var b = w.Char(n.ToId); if (a == null || b == null || a.HouseId != mine && b.HouseId != mine) continue;
            foreach (var d in deeds.Where(d => d.Turn == year))
            {
                if (!told.Add(d.Text)) continue;
                var other = a.HouseId == mine ? b : a; bool byUs = n.Detail.Length > 0 && w.Char(n.Detail)?.HouseId == mine;
                if (other.HouseId == mine) continue;   // between two of the house: the family's business, not the people's
                slights.Add((i, new BriefLine(People, byUs ? "info" : "warn", d.Text, "person:" + other.Id, other.Id)));
            }
        }
        foreach (var (_, line) in slights.OrderByDescending(s => s.at).Take(SlightsTold)) yield return line;
    }
}
