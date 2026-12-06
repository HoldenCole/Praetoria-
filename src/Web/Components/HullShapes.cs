using System.Globalization;

namespace Praetoria.Web.Components;

/// <summary>
/// The hulls of the battle window's field, drawn (round 2, G-01, the war gamer: "A ship. Any ship: a silhouette per hull class in the
/// battle strip"). One side-on silhouette a class, bow to the right, in one place: a corvette small and sleek, a frigate with its turret,
/// a cruiser with its tower, a carrier with its flat deck and hangar, a battleship stepped with two turrets, and a plain hull for any other
/// class. Each is a single outline with its windows and hangar cut out of it, sized in one unit across classes (a battleship is twice a
/// corvette's length and height); the field mirrors the enemy's line, so it faces the other way.
/// </summary>
public static class HullShapes
{
    /// <summary>A class's outline: its length and height in the common unit, the path (bow at the right), and where its drive glows at the
    /// stern (the height of its middle and its half height).</summary>
    public sealed record Shape(string Class, double Length, double Height, string Path, double GlowY, double GlowR);

    private static readonly Shape Corvette = new("corvette", 40, 12,
        "M1 5 L4 4 L15 3.5 L19 1 L25 1 L27 3.5 L33 4.5 L39 6.2 L33 8 L24 9.5 L6 10.5 L4 9.5 L1 9 Z M8 6 L22 6 L22 7 L8 7 Z", 7, 1.7);
    private static readonly Shape Frigate = new("frigate", 52, 15,
        "M1 5.5 L5 4.5 L17 4.5 L20 2 L23 2 L24 0.8 L29 0.8 L31 3 L37 3.5 L37 2.5 L42 2.5 L42 4 L46 5 L51 7.5 L46 9.5 L40 11 L10 12.5 L5 12 L1 10.5 Z "
        + "M9 7.3 L34 7.3 L34 8.2 L9 8.2 Z", 8, 2.2);
    private static readonly Shape Cruiser = new("cruiser", 66, 19,
        "M1 7 L6 5.5 L20 5.5 L22 3.5 L26 3.5 L27 1.5 L30 0.5 L36 0.5 L38 2.5 L40 4.5 L46 4.5 L46 3.2 L52 3.2 L52 5 L57 6 L65 9.5 L57 13 L48 15 L12 16.5 L6 16 L3 14.5 L1 13.5 Z "
        + "M10 9.5 L44 9.5 L44 10.5 L10 10.5 Z M31 2.2 L35 2.2 L35 3.2 L31 3.2 Z", 10.2, 2.8);
    private static readonly Shape Carrier = new("carrier", 76, 22,
        "M1 6 L4 5 L50 5 L52 1 L58 1 L59 3 L60 5 L70 5 L75 7.5 L72 12 L66 17 L54 20 L14 20.5 L7 19.5 L3 17.5 L1 16 Z "
        + "M12 9 L56 9 L56 13 L12 13 Z M53 2.3 L57 2.3 L57 3.2 L53 3.2 Z", 11, 3.2);
    private static readonly Shape Battleship = new("battleship", 88, 24,
        "M1 9 L6 7.5 L16 7.5 L16 5.8 L23 5.8 L23 7 L30 7 L32 4.5 L36 4.5 L37 2.5 L40 1 L48 1 L50 3 L51 5 L56 5 L56 4 L63 4 L63 5.8 L70 6.5 L79 8.5 L87 12 "
        + "L79 15.5 L70 18 L56 20.5 L16 22 L8 21.5 L4 19.5 L1 18 Z M12 12 L66 12 L66 13 L12 13 Z M41 2.5 L47 2.5 L47 3.5 L41 3.5 Z", 13.5, 3.6);
    private static readonly Shape Plain = new("hull", 48, 14,
        "M1 4 L8 3 L30 3 L32 1 L38 1 L40 3 L44 3.5 L47 7 L44 11 L8 12 L1 11 Z M6 6.5 L36 6.5 L36 7.5 L6 7.5 Z", 7.5, 2.6);

    /// <summary>The outline of a class; any class without one of its own (a modded class) is a plain hull.</summary>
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
    public FieldLayout(IReadOnlyList<string> ours, IReadOnlyList<string> theirs, IReadOnlyList<string> ourPrizes, IReadOnlyList<string> theirPrizes, int ourRoom, int theirRoom)
    {
        double Len(string c) => HullShapes.Of(c).Length;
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
            double tall = 2 * Pad + Band + lines * (maxH * s + LinePad);
            if (tall > MaxHeight) s = Math.Max(0.01, (MaxHeight - 2 * Pad - Band - lines * LinePad) / (lines * maxH));
            if (s > best * 1.06) { best = s; bestN = n; }   // more lines only where they draw the hulls clearly larger
        }
        Scale = best;
        OurLines = Lines(mo, best); TheirLines = Lines(mt, best);
        double lh = maxH * best + LinePad;
        BandTop = Pad + TheirLines * lh; BandBottom = BandTop + Band;
        Height = BandBottom + OurLines * lh + Pad;

        Place(Theirs, theirs.Concat(theirPrizes).ToList(), mirror: true, line => BandTop - (line + 0.5) * lh);
        Place(Ours, ours.Concat(ourPrizes).ToList(), mirror: false, line => BandBottom + (line + 0.5) * lh);
    }

    /// <summary>A row's hulls placed: each line centred on what stands in it, the first of the line at its front (the right for ours, which
    /// faces right; the left for theirs).</summary>
    private void Place(List<Spot> into, List<string> row, bool mirror, Func<int, double> lineY)
    {
        double s = Scale, g = Gap(s);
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
