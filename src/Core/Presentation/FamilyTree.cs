using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The Dynasty window's family tree, laid out (docs/DASHBOARDS.md, "A tree that can be read"): generations as rows (a root has no
/// parent in the house; a child sits one row below its deepest parent), siblings by age, a spouse from another house beside their
/// partner, a line from the parents (from between them when both stand on the tree) to each child, and a double line between the wed.
/// The window draws it; every place on it is reckoned here. Read only.
/// </summary>
public static class FamilyTree
{
    /// <summary>One plate on the tree, at (X, Y) in the layout's units.</summary>
    public sealed record Node(string Id, string Name, string Sub, string Accent, bool Me, bool Alive, bool InHouse, string House, double X, double Y);
    /// <summary>The line from the parents (X1, Y1) to a child (X2, Y2); Two when it falls from between two parents side by side.</summary>
    public sealed record Link(double X1, double Y1, double X2, double Y2, bool Two);
    /// <summary>The double line between the wed, from X1 to X2 on the row at Y.</summary>
    public sealed record Wed(double X1, double X2, double Y);
    public sealed record Layout(List<Node> Nodes, List<Link> Links, List<Wed> Spouses, int Rows);

    /// <summary>The height of a generation's row in the tree's units (1 unit = 1px at the normal text size): the plate, its name, its
    /// line and the heir's diamond, and below them room for the line to the children, which never crosses a caption.</summary>
    public const double RowH = 140;
    /// <summary>The generation a layout y stands for (the layout puts a row every RowH units from 50).</summary>
    public static double Row(double y) => Math.Round((y - 50) / RowH);

    /// <summary>Whom the tree joins to someone by the double line: the living spouse; else the marriage of record; else the one they
    /// were wed to by the bond of marriage, which outlasts the record. A death ends the record of a marriage (CourtshipSystem.Bereave),
    /// so a couple both dead has none, and the tree stood them apart with the line to their son falling from another's plate between
    /// them (the QA pass of the Dynasty window: Corvin under his uncle Bastien). Of two dead spouses, the other parent of the most of
    /// their children first. Null for one never wed, or divorced.</summary>
    public static Character? Spouse(World w, Character k)
    {
        if (DynastySystem.Spouse(w, k) is { } living) return living;
        if (w.Marriages.Where(x => x.Has(k.Id)).OrderByDescending(x => x.Since).FirstOrDefault() is { } m) return w.Char(m.Other(k.Id));
        return w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == k.Id || r.ToId == k.Id)).Select(r => r.FromId == k.Id ? r.ToId : r.FromId)
            .Distinct().Select(w.Char).Where(s => s != null).Select(s => s!)
            .OrderByDescending(s => w.Characters.Values.Count(ch => Of(ch, k, s))).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>Whom the tree stands beside someone: their spouse, else the other parent of their eldest child, so a child's line
    /// always falls from between its own two parents.</summary>
    public static Character? Partner(World w, Character k) => Spouse(w, k) ?? CoParent(w, k);
    private static Character? CoParent(World w, Character k)
    {
        var eldest = w.Characters.Values.Where(ch => (ch.MotherId == k.Id && ch.FatherId.Length > 0) || (ch.FatherId == k.Id && ch.MotherId.Length > 0))
            .OrderByDescending(ch => ch.Age).ThenBy(ch => ch.Id, StringComparer.Ordinal).FirstOrDefault();
        return eldest == null ? null : w.Char(eldest.MotherId == k.Id ? eldest.FatherId : eldest.MotherId);
    }
    private static bool Of(Character child, Character a, Character b) => (child.MotherId == a.Id && child.FatherId == b.Id) || (child.MotherId == b.Id && child.FatherId == a.Id);

    /// <summary>The tree of <paramref name="kin"/> (the blood of the house), with <paramref name="p"/> the head.</summary>
    public static Layout Lay(World w, Character p, House house, List<Character> kin)
    {
        var ids = kin.Select(k => k.Id).ToHashSet(); var gen = new Dictionary<string, int>();
        // each asked once: the window draws the tree on every change
        var spouseOf = new Dictionary<string, Character?>(); var partnerOf = new Dictionary<string, Character?>();
        Character? WedTo(Character k) => spouseOf.TryGetValue(k.Id, out var s) ? s : spouseOf[k.Id] = Spouse(w, k);
        Character? Beside(Character k) => partnerOf.TryGetValue(k.Id, out var s) ? s : partnerOf[k.Id] = WedTo(k) ?? CoParent(w, k);
        int Gen(Character ch, int depth)
        {
            if (gen.TryGetValue(ch.Id, out var g)) return g; if (depth > 8) return 0;
            int best = -1;
            // the one who adopted them stands as a parent: an adopted daughter is drawn among her new sisters, not with the founders (the family player)
            foreach (var par in new[] { ch.MotherId, ch.FatherId, ch.AdoptedById }) if (par.Length > 0 && ids.Contains(par) && w.Char(par) is { } pc) best = Math.Max(best, Gen(pc, depth + 1));
            return gen[ch.Id] = Math.Min(6, best + 1);
        }
        foreach (var k in kin) Gen(k, 0);
        // one who married in has no parent in the house: they stand in their partner's generation, not with the founders
        foreach (var k in kin.OrderBy(k => k.Id, StringComparer.Ordinal))
            if (gen[k.Id] == 0 && !ids.Contains(k.MotherId) && !ids.Contains(k.FatherId) && !ids.Contains(k.AdoptedById) && Beside(k) is { } partner && gen.TryGetValue(partner.Id, out var pg) && pg > 0) gen[k.Id] = pg;
        var rows = kin.GroupBy(k => gen[k.Id]).OrderBy(g => g.Key).ToList(); int rowCount = Math.Max(1, (rows.LastOrDefault()?.Key ?? 0) + 1);
        var nodes = new List<Node>(); var pos = new Dictionary<string, (double x, double y)>(); var spouses = new List<Wed>(); var wedPairs = new HashSet<string>();
        foreach (var row in rows)
        {
            // children stand under their parents: a row is ordered by where each one's parents stand in the row above, the eldest of
            // each family leftmost; one who married in stands beside their partner (docs/PLAYTHROUGH.md, Medium, Family, F72)
            double Under(Character k)
            {
                var ps = new[] { k.MotherId, k.FatherId }.Where(x => x.Length > 0 && pos.ContainsKey(x)).Select(x => pos[x].x).ToList();
                if (ps.Count == 0 && k.AdoptedById.Length > 0 && pos.TryGetValue(k.AdoptedById, out var ad)) ps.Add(ad.x);   // under the one who adopted them
                if (ps.Count > 0) return ps.Average();
                if (Beside(k) is { } partner && ids.Contains(partner.Id)) { var pp = new[] { partner.MotherId, partner.FatherId }.Where(x => x.Length > 0 && pos.ContainsKey(x)).Select(x => pos[x].x).ToList(); if (pp.Count > 0) return pp.Average() + 0.5; }
                return double.MaxValue;
            }
            var sorted = row.OrderBy(Under).ThenByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal).ToList();
            // a husband and wife who are both of the house stand side by side, so the line to their children falls between the two of them;
            // the dead as well as the living, and two who had a child unwed
            var members = new List<Character>();
            foreach (var k in sorted)
            {
                if (members.Any(m => m.Id == k.Id)) continue; members.Add(k);
                if (Beside(k) is { } mate && sorted.FirstOrDefault(m => m.Id == mate.Id) is { } inRow && !members.Any(m => m.Id == inRow.Id)) members.Add(inRow);
            }
            // each member may bring a spouse from outside the house; lay the row out as slots
            var slots = new List<(Character ch, bool inHouse)>();
            foreach (var k in members) { slots.Add((k, true)); var sp = Beside(k); if (sp != null && !ids.Contains(sp.Id) && !slots.Any(s => s.ch.Id == sp.Id)) slots.Add((sp, false)); }
            double step = Math.Min(130, 940.0 / Math.Max(1, slots.Count)); double x0 = 500 - step * (slots.Count - 1) / 2; double y = 50 + row.Key * RowH;
            for (int i = 0; i < slots.Count; i++)
            {
                var (ch, inHouse) = slots[i]; double x = x0 + i * step; pos[ch.Id] = (x, y);
                string hn = w.House(ch.HouseId)?.Name ?? "";
                string sub = (ch.Alive ? ch.Age.ToString() : "Remembered") + (inHouse ? "" : " · " + hn.Replace("House ", "")) + (ch.Id == p.Id ? " · you" : "") + (ch.Alive && CourtshipSystem.Promised(w, ch.Id) ? " · promised" : "");
                nodes.Add(new Node(ch.Id, ch.Name, sub, inHouse ? house.AccentColor : (w.House(ch.HouseId)?.AccentColor ?? "#55617a"), ch.Id == p.Id, ch.Alive, inHouse, hn, x, y));
            }
            // the wed joined once the whole row stands (the persona loop, G-22: a partner from another house stands after the one of the
            // house, so a line drawn as the first of them was placed found no partner yet, and no couple wed in from outside was joined)
            foreach (var (ch, _) in slots)
            {
                if (WedTo(ch) is not { } mate || !pos.TryGetValue(mate.Id, out var mp) || Math.Abs(mp.y - y) >= 1) continue;
                string pair = string.CompareOrdinal(ch.Id, mate.Id) < 0 ? ch.Id + "|" + mate.Id : mate.Id + "|" + ch.Id;
                if (wedPairs.Add(pair)) spouses.Add(new Wed(Math.Min(pos[ch.Id].x, mp.x), Math.Max(pos[ch.Id].x, mp.x), y));
            }
        }
        var links = new List<Link>();
        foreach (var k in kin)
        {
            if (!pos.TryGetValue(k.Id, out var me)) continue;
            var parents = new[] { k.MotherId, k.FatherId }.Where(x => x.Length > 0 && pos.ContainsKey(x)).Select(x => pos[x]).ToList();
            if (parents.Count == 0) continue;
            double px = parents.Average(x => x.x), py = parents.Max(x => x.y);
            links.Add(new Link(px, py, me.x, me.y, parents.Count > 1 && Math.Abs(parents[0].y - parents[1].y) < 1));
        }
        return new Layout(nodes, links, spouses, rowCount);
    }
}
