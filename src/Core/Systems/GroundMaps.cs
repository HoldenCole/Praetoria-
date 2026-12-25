namespace Praetoria.Core.Systems;

/// <summary>A road between two posts, and the point its bow leans to, in hundredths of the picture (a curve from the one post to the other, drawn toward that point).</summary>
public sealed record GroundRoad(int A, int B, double X, double Y);

/// <summary>The ground of one kind of world: where its posts lie in its picture, in hundredths of it, and its roads. The landing field comes first and the
/// two posts before the citadel last. No two worlds are alike, in number or in shape. tools/art/sets/fields.py draws the same and prints these numbers:
/// change both together (docs/GROUND.md).</summary>
public sealed record GroundMap(string Kind, (double X, double Y)[] At, GroundRoad[] Ways)
{
    public int Posts => At.Length;
    public int[][] Roads { get; } = Enumerable.Range(0, At.Length).Select(i => Ways.Where(w => w.A == i || w.B == i).Select(w => w.A == i ? w.B : w.A).OrderBy(q => q).ToArray()).ToArray();
    /// <summary>The two posts before the citadel: an attacker who holds both has it.</summary>
    public (int Left, int Right) Gates => (Posts - 2, Posts - 1);
    /// <summary>The posts beside the landing field, which the defender meets the landing at.</summary>
    public int[] Front => Roads[0];
    /// <summary>How many posts a side may hold before each one more wears the other's will.</summary>
    public int Fair => Posts / 2;
}

public static class GroundMaps
{
    public static readonly GroundMap City = new("city", new[] { (58.8, 84.5), (29.2, 71.4), (79.3, 65.2), (53.4, 60.8), (24.0, 47.9), (43.8, 37.6), (69.4, 42.3) },
        new GroundRoad[] { new(0, 1, 40.8, 86.9), new(0, 3, 58.8, 72.2), new(0, 2, 73.9, 82.1), new(1, 3, 40.8, 61.7), new(1, 4, 21.9, 61.1), new(3, 2, 66.2, 68.2), new(3, 5, 44.8, 50.0), new(2, 6, 69.6, 54.5), new(4, 5, 35.7, 46.5), new(3, 6, 65.2, 54.6), new(5, 6, 56.7, 36.4) });
    public static readonly GroundMap Forge = new("forge", new[] { (31.1, 84.5), (21.4, 61.5), (56.6, 67.4), (78.9, 54.7), (40.0, 42.8), (64.5, 38.6) },
        new GroundRoad[] { new(0, 1, 19.9, 78.4), new(0, 2, 42.1, 70.4), new(1, 4, 34.3, 55.6), new(2, 4, 43.1, 58.2), new(2, 3, 71.4, 67.6), new(3, 5, 67.1, 50.7), new(4, 5, 53.1, 44.4) });
    public static readonly GroundMap Farm = new("farm", new[] { (68.2, 84.5), (38.0, 76.4), (81.1, 62.2), (21.7, 54.1), (54.3, 54.1), (38.0, 37.6), (67.6, 40.2) },
        new GroundRoad[] { new(0, 1, 54.0, 73.3), new(0, 2, 80.8, 79.7), new(0, 4, 55.7, 72.0), new(1, 3, 34.7, 58.1), new(1, 4, 43.1, 60.1), new(2, 6, 68.6, 53.6), new(3, 5, 33.6, 49.3), new(4, 5, 41.3, 50.6), new(4, 6, 66.0, 52.2) });
    public static readonly GroundMap Ice = new("ice", new[] { (42.6, 84.5), (20.5, 65.9), (69.9, 69.0), (36.5, 43.4), (73.4, 45.0) },
        new GroundRoad[] { new(0, 1, 25.4, 85.2), new(0, 2, 54.1, 70.2), new(1, 3, 34.9, 58.8), new(2, 4, 80.8, 59.7), new(3, 4, 54.8, 36.9), new(2, 3, 48.0, 61.9) });
    public static GroundMap Of(string kind) => kind switch { "forge" => Forge, "farm" => Farm, "ice" => Ice, _ => City };
}
