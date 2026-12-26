using System.Globalization;

namespace Praetoria.Web.Components;

/// <summary>
/// The hulls of the battle window's field (round 2, G-01, the war gamer: "A ship. Any ship: a silhouette per hull class in the battle
/// strip"). One modelled ship a class, side-on with its bow to the right, cut out (img/hulls, drawn by tools/art/sets/hulls.py): a corvette
/// small and sleek, a frigate, a cruiser with its tail and turrets, a carrier with its flat deck and lit hangars, a battleship stepped with
/// three turrets, and a plain hull for any other class. Each is bare steel with a mask of the plates that carry the house's colour, sized
/// in one unit across classes (a battleship is twice a corvette's length); the field mirrors the enemy's line, so it faces the
/// other way.
/// </summary>
public static class HullShapes
{
    /// <summary>A class's ship: its length and height in the common unit (the picture's own proportions), and where its drive glows at
    /// the stern (its place along and down the picture, and its half height).</summary>
    public sealed record Shape(string Class, double Length, double Height, double GlowX, double GlowY, double GlowR)
    {
        /// <summary>The class's modelled ship, side-on and cut out, in bare steel (tools/art/sets/hulls.py); "-m" beside it is the mask of its painted plates.</summary>
        public string Picture => $"img/hulls/{Class}.webp";
    }

    // as tools/art/sets/hulls.py --webp prints them, measured from the pictures
    private static readonly Shape Corvette = new("corvette", 40, 10.8, 0, 7.3, 0.8);
    private static readonly Shape Frigate = new("frigate", 52, 18.0, 0, 11.4, 1.8);
    private static readonly Shape Cruiser = new("cruiser", 66, 23.4, 0, 14.5, 2.3);
    private static readonly Shape Carrier = new("carrier", 76, 24.8, 0, 16.6, 2.7);
    private static readonly Shape Battleship = new("battleship", 88, 35.4, 0, 21.5, 5.1);
    private static readonly Shape Plain = new("hull", 48, 15.9, 0, 10.5, 1.6);

    /// <summary>The ship of a class; any class without one of its own (a modded class) is a plain hull.</summary>
    public static Shape Of(string cls) => cls switch
    {
        "corvette" => Corvette, "frigate" => Frigate, "cruiser" => Cruiser, "carrier" => Carrier, "battleship" => Battleship, _ => Plain,
    };

    /// <summary>A number for a style or an SVG attribute: invariant, three places at most.</summary>
    public static string F(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>
/// Where each hull of the field stands (round 2, G-01: "after round 1 the strip shrinks and my row is cut off"; "with 1 against 1 it is
/// two dots in an empty field"). The field is 100 units wide; its height follows from the lines. Both lines are drawn at one scale, the
/// largest at which each fits in as few lines as reads well and the field stays under <see cref="MaxHeight"/> units tall: one against one
/// is two large ships, centred; twenty-seven wrap to two or three lines of the same scale. Theirs is the upper row, facing left; yours the
/// lower, facing right; in each, the hull lost first stands at the front, nearest the other line's, and the hulls fill the line nearest
/// the fire first. The prizes a side's crews take stand at the rear of its last line, and room for one is kept from the start where the
/// side can board, so the rows keep the height of round 0 to the end and nothing moves when a round is fought.
/// </summary>
public sealed class FieldLayout
{
    public const double Pad = 2.5, Side = 3, Band = 7, MaxScale = 0.3, MaxHeight = 32, LinePad = 2.2;
    /// <summary>A hull's place: the centre, the box (in field units: width of 100), whether it faces left, and its line.</summary>
    public readonly record struct Spot(double X, double Y, double W, double H, bool Mirror, int Line);

    public double Scale { get; private set; }
    public double Height { get; private set; }
    public int TheirLines { get; private set; }
    public int OurLines { get; private set; }
    /// <summary>Each row's hulls in their line order (the order they are lost), then its prizes.</summary>
    public List<Spot> Ours { get; } = new();
    public List<Spot> Theirs { get; } = new();
    /// <summary>The allies' ships, smaller, on the far side of the line they stand in (docs/MILITARY.md, "Allies in the line").</summary>
    public List<Spot> OurWing { get; } = new();
    public List<Spot> TheirWing { get; } = new();
    public const double WingScale = 0.62;
    /// <summary>The line between the rows, where the fire crosses: its top and bottom.</summary>
    public double BandTop { get; private set; }
    public double BandBottom { get; private set; }

    private static double Gap(double s) => 1 + 4 * s;

    /// <summary>The lines a row takes at a scale: items in order, a new line where the next does not fit.</summary>
    private static List<int> Break(IReadOnlyList<double> lengths, double s)
    {
        var lineOf = new List<int>(); double avail = 100 - 2 * Side, used = 0; int line = 0;
        foreach (var len in lengths)
        {
            double l = len * s;
            if (used > 0 && used + Gap(s) + l > avail) { line++; used = 0; }
            used += (used > 0 ? Gap(s) : 0) + l;
            lineOf.Add(line);
        }
        return lineOf;
    }
    private static int Lines(IReadOnlyList<double> lengths, double s) { var b = Break(lengths, s); return b.Count == 0 ? 1 : b[^1] + 1; }

    /// <param name="ours">Our hulls' classes in line order.</param>
    /// <param name="theirs">Theirs.</param>
    /// <param name="ourPrizes">The classes of the hulls our crews have taken so far.</param>
    /// <param name="ourRoom">Room kept at the rear of our row for prizes, in hulls (one where we can board), whatever is taken.</param>
    public FieldLayout(IReadOnlyList<string> ours, IReadOnlyList<string> theirs, IReadOnlyList<string> ourPrizes, IReadOnlyList<string> theirPrizes, int ourRoom, int theirRoom, IReadOnlyList<string>? ourWing = null, IReadOnlyList<string>? theirWing = null)
    {
        double Len(string c) => HullShapes.Of(c).Length;
        var wo = ourWing ?? Array.Empty<string>(); var wt = theirWing ?? Array.Empty<string>();
        // the wings' lines at a scale of the field: what they stand taller by
        double Wing(IReadOnlyList<string> wing, double s) => wing.Count == 0 ? 0 : Lines(wing.Select(Len).ToList(), s * WingScale) * (wing.Max(c => HullShapes.Of(c).Height) * s * WingScale + LinePad);
        double maxH = ours.Concat(theirs).Select(c => HullShapes.Of(c).Height).DefaultIfEmpty(15).Max();
        double maxTheirs = theirs.Select(Len).DefaultIfEmpty(52).Max(), maxOurs = ours.Select(Len).DefaultIfEmpty(52).Max();
        // the rows as they are measured: the hulls, then the room kept for prizes (the larger of the room and what is taken), each the
        // other side's longest class
        List<double> Measure(IReadOnlyList<string> row, IReadOnlyList<string> prizes, int room, double longest) =>
            row.Select(Len).Concat(Enumerable.Repeat(longest, Math.Max(room, prizes.Count))).ToList();
        var mo = Measure(ours, ourPrizes, ourRoom, maxTheirs); var mt = Measure(theirs, theirPrizes, theirRoom, maxOurs);

        double best = 0; int bestN = 1;
        for (int n = 1; n <= 5; n++)
        {
            // the largest scale at which both rows fit in n lines
            double lo = 0.01, hi = MaxScale;
            if (Lines(mo, hi) <= n && Lines(mt, hi) <= n) lo = hi;
            else for (int k = 0; k < 30; k++) { double mid = (lo + hi) / 2; if (Lines(mo, mid) <= n && Lines(mt, mid) <= n) lo = mid; else hi = mid; }
            double s = lo;
            int lines = Lines(mo, s) + Lines(mt, s);
            double wings = Wing(wo, s) + Wing(wt, s), tall = 2 * Pad + Band + lines * (maxH * s + LinePad);
            if (tall + wings > MaxHeight) s = Math.Max(0.01, (MaxHeight - wings - 2 * Pad - Band - lines * LinePad) / (lines * maxH));
            if (s > best * 1.06) { best = s; bestN = n; }   // more lines only where they draw the hulls clearly larger
        }
        Scale = best;
        OurLines = Lines(mo, best); TheirLines = Lines(mt, best);
        double lh = maxH * best + LinePad;
        double wingT = Wing(wt, best), wingO = Wing(wo, best);
        BandTop = Pad + wingT + TheirLines * lh; BandBottom = BandTop + Band;
        Height = BandBottom + OurLines * lh + wingO + Pad;
        if (wt.Count > 0) { int n = Lines(wt.Select(Len).ToList(), best * WingScale); Place(TheirWing, wt.ToList(), mirror: true, line => Pad + wingT - (line + 0.5) * wingT / n, best * WingScale); }
        if (wo.Count > 0) { int n = Lines(wo.Select(Len).ToList(), best * WingScale); Place(OurWing, wo.ToList(), mirror: false, line => Height - Pad - wingO + (line + 0.5) * wingO / n, best * WingScale); }

        Place(Theirs, theirs.Concat(theirPrizes).ToList(), mirror: true, line => BandTop - (line + 0.5) * lh);
        Place(Ours, ours.Concat(ourPrizes).ToList(), mirror: false, line => BandBottom + (line + 0.5) * lh);
    }

    public const double WingGap = 1.5, WingsMaxHeight = 27, Lap = 0.72, Tall = 1.45, WingPad = 0.9, WingBand = 6, WingEdge = 1.4;
    /// <summary>Whether the field is drawn in three wings, each a column over the wing it faces.</summary>
    public bool InWings { get; private set; }
    /// <summary>The field of a battle in three wings (docs/MILITARY.md, "The wings"): each row in three columns, a hull in its wing's, in the order
    /// it was drawn up in, whatever order the hulls are lost in. A prize stands with the wings in turn.</summary>
    /// <param name="ours">Our hulls in the order they are lost: the class, the wing, the place in the row.</param>
    public FieldLayout(IReadOnlyList<(string Class, int Wing, int Place)> ours, IReadOnlyList<(string Class, int Wing, int Place)> theirs, IReadOnlyList<string> ourPrizes, IReadOnlyList<string> theirPrizes, IReadOnlyList<string>? ourWing = null, IReadOnlyList<string>? theirWing = null)
    {
        InWings = true;
        double Len(string c) => HullShapes.Of(c).Length;
        var wo = ourWing ?? Array.Empty<string>(); var wt = theirWing ?? Array.Empty<string>();
        double Allies(IReadOnlyList<string> wing, double s) => wing.Count == 0 ? 0 : Lines(wing.Select(Len).ToList(), s * WingScale) * (wing.Max(c => HullShapes.Of(c).Height) * s * WingScale + LinePad);
        double room = (100 - 2 * Side - 2 * WingGap) / 3;
        // the hulls of each wing, by their places, then its prizes: what stands in it, as (index in the row, class)
        List<(int I, string C)>[] Cols(IReadOnlyList<(string Class, int Wing, int Place)> row, IReadOnlyList<string> prizes) => Enumerable.Range(0, 3).Select(l =>
            row.Select((h, i) => (h, i)).Where(x => x.h.Wing == l).OrderBy(x => x.h.Place).Select(x => (x.i, x.h.Class)).Concat(prizes.Select((c, k) => (I: row.Count + k, C: c, K: k)).Where(x => 2 - x.K % 3 == l).Select(x => (x.I, x.C))).ToList()).ToArray();
        var co = Cols(ours, ourPrizes); var ct = Cols(theirs, theirPrizes);
        List<List<(int I, string C)>> Rows(List<(int I, string C)> col, double s)
        {
            var rows = new List<List<(int, string)>>(); double used = 0;
            // the ships of a wing lap one another, one up and one down, so they are drawn as large as the room allows (26 December 2026: "tiny ships in an empty field")
            foreach (var h in col) { double l = Len(h.C) * s; if (rows.Count == 0 || used + l * Lap > room) { rows.Add(new()); used = l * (1 - Lap); } rows[^1].Add(h); used += l * Lap; }
            return rows;
        }
        int Deep(List<(int I, string C)>[] cols, double s) => Math.Max(1, cols.Max(c => Rows(c, s).Count));
        // room for a line of prizes is not kept: a prize comes in where there is room, and the hulls are drawn a little smaller for it
        double maxH = ours.Concat(theirs).Select(h => HullShapes.Of(h.Class).Height).DefaultIfEmpty(15).Max(), longest = ours.Concat(theirs).Select(h => Len(h.Class)).Concat(ourPrizes.Concat(theirPrizes).Select(Len)).DefaultIfEmpty(52).Max();
        double best = 0.01;
        for (double s = Math.Min(MaxScale, room / longest); s > 0.01; s *= 0.98)
        {
            double tall = 2 * WingEdge + WingBand + (Deep(co, s) + Deep(ct, s)) * (maxH * s * Tall + WingPad) + Allies(wo, s) + Allies(wt, s);
            if (tall <= WingsMaxHeight) { best = s; break; }
        }
        Scale = best; OurLines = Deep(co, best); TheirLines = Deep(ct, best);
        double lh = maxH * best * Tall + WingPad, allyT = Allies(wt, best), allyO = Allies(wo, best), lines = (OurLines + TheirLines) * lh, spare = WingsMaxHeight - (2 * WingEdge + WingBand + lines + allyT + allyO);
        Height = WingsMaxHeight;   // one height whatever is lost or taken: nothing moves when a round is fought
        double pad = WingEdge + spare * 0.2;
        BandTop = pad + allyT + TheirLines * lh; BandBottom = Height - pad - allyO - OurLines * lh;
        if (wt.Count > 0) { int n = Lines(wt.Select(Len).ToList(), best * WingScale); Place(TheirWing, wt.ToList(), mirror: true, line => pad + allyT - (line + 0.5) * allyT / n, best * WingScale); }
        if (wo.Count > 0) { int n = Lines(wo.Select(Len).ToList(), best * WingScale); Place(OurWing, wo.ToList(), mirror: false, line => Height - pad - allyO + (line + 0.5) * allyO / n, best * WingScale); }
        void Set(List<Spot> into, List<(int I, string C)>[] cols, bool mirror, int count)
        {
            var spots = new Spot[count];
            for (int l = 0; l < 3; l++)
            {
                double mid = Side + room / 2 + l * (room + WingGap); var rows = Rows(cols[l], best);
                for (int n = 0; n < rows.Count; n++)
                {
                    double width = rows[n].Sum(h => Len(h.C) * best * Lap) + Len(rows[n][^1].C) * best * (1 - Lap), front = mirror ? mid - width / 2 : mid + width / 2;
                    int k = 0;
                    foreach (var (i, c) in rows[n])
                    {
                        double step = rows[n].Count < 2 ? 0 : (k++ % 2 == 0 ? 1 : -1) * maxH * best * (Tall - 1) / 2;
                        var sh = HullShapes.Of(c); double w = sh.Length * best, h = sh.Height * best;
                        spots[i] = new Spot(mirror ? front + w / 2 : front - w / 2, (mirror ? BandTop - (n + 0.5) * lh : BandBottom + (n + 0.5) * lh) + (mirror ? step : -step), w, h, mirror, n);
                        front += (mirror ? 1 : -1) * w * Lap;
                    }
                }
            }
            into.AddRange(spots);
        }
        Set(Theirs, ct, true, theirs.Count + theirPrizes.Count); Set(Ours, co, false, ours.Count + ourPrizes.Count);
    }

    /// <summary>A row's hulls placed: each line centred on what stands in it, the first of the line at its front (the right for ours, which
    /// faces right; the left for theirs).</summary>
    private void Place(List<Spot> into, List<string> row, bool mirror, Func<int, double> lineY, double at = 0)
    {
        double s = at > 0 ? at : Scale, g = Gap(s);
        var lineOf = Break(row.Select(c => HullShapes.Of(c).Length).ToList(), s);
        var spots = new Spot[row.Count];
        foreach (var line in lineOf.Distinct())
        {
            var idx = Enumerable.Range(0, row.Count).Where(i => lineOf[i] == line).ToList();
            double width = idx.Sum(i => HullShapes.Of(row[i]).Length * s) + g * (idx.Count - 1);
            double front = mirror ? 50 - width / 2 : 50 + width / 2;   // theirs runs left to right from its front, ours right to left
            foreach (var i in idx)
            {
                var sh = HullShapes.Of(row[i]); double w = sh.Length * s, h = sh.Height * s;
                double x = mirror ? front + w / 2 : front - w / 2;
                spots[i] = new Spot(x, lineY(line), w, h, mirror, line);
                front = mirror ? front + w + g : front - w - g;
            }
        }
        into.AddRange(spots);
    }
}
