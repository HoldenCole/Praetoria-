using System.Text.Json;

namespace Praetoria.Core.Presentation;

/// <summary>The size of the web client's interface (docs/WEB_CLIENT.md, "Settings"; docs/VISUAL_SYSTEM.md 2.4). Every size in its
/// stylesheets is in rem, so the root's font size, <see cref="RootPx"/> at 100 percent, scales the whole interface; the map's own
/// drawing does not change. The size is the player's choice, <see cref="Min"/> to <see cref="Max"/> percent, or else
/// <see cref="Fit"/>: the share of the screen the interface was drawn to take at <see cref="DrawnWidth"/> by <see cref="DrawnHeight"/>,
/// to the nearest 5, never under 100 (the text would go under its 12px floor, docs/VISUAL_SYSTEM.md 2.3) and never over
/// <see cref="Hold"/>, the most the screen holds: the screen counted in the interface's own pixels stays at least
/// <see cref="LeastWidth"/> by <see cref="LeastHeight"/>, the smallest the interface is laid out for (tools/browser/sizes.js checks the
/// main screens there). A choice is kept within <see cref="Hold"/> as well. A screen too small to hold even <see cref="Min"/> keeps
/// 100, and the narrow layouts take over.
///
/// The page applies the same rule before Blazor starts, so the title opens at its size: <c>praetoriaScale</c> in
/// src/Web/wwwroot/index.html. tests/InterfaceScaleTests.cs holds the two to the same numbers.</summary>
public static class InterfaceScale
{
    /// <summary>The root's font size at 100 percent, in CSS pixels: every rem in the stylesheets.</summary>
    public const int RootPx = 15;
    public const int Min = 80, Max = 150;
    /// <summary>The screen the interface was drawn for (the mock-ups of docs/VISUAL_SYSTEM.md 0): on a taller screen it takes the same share.</summary>
    public const int DrawnWidth = 1600, DrawnHeight = 1000;
    /// <summary>The smallest screen, in the interface's own pixels, the interface is laid out to hold.</summary>
    public const int LeastWidth = 1280, LeastHeight = 720;

    /// <summary>The sizes Options offers, besides fitting the screen: the steps a browser's own zoom takes between 80 and 150.</summary>
    public static readonly IReadOnlyList<int> Steps = new[] { 80, 90, 100, 110, 125, 150 };

    /// <summary>The text size this setting replaced, kept by browsers that chose one: Small, Large and Larger become a size; Normal was
    /// the default, so it is read as no choice (fit the screen).</summary>
    public static readonly IReadOnlyDictionary<string, int> OldTextSizes = new Dictionary<string, int> { ["small"] = 90, ["large"] = 110, ["larger"] = 120 };

    /// <summary>The most a screen of this many CSS pixels holds: the largest multiple of 5 (at most <see cref="Max"/>) at which the
    /// screen, counted in the interface's pixels, is still <see cref="LeastWidth"/> by <see cref="LeastHeight"/>.</summary>
    public static int Hold(int width, int height) => Math.Min(Max, Down5(100.0 * Math.Min(width / (double)LeastWidth, height / (double)LeastHeight)));

    /// <summary>The size that fits a screen of this many CSS pixels (see the summary of the class).</summary>
    public static int Fit(int width, int height)
    {
        int most = Hold(width, height);
        if (most < Min) return 100;
        int share = Near5(100.0 * Math.Min(width / (double)DrawnWidth, height / (double)DrawnHeight));
        return Math.Min(most, Math.Clamp(share, 100, Max));
    }

    /// <summary>The size the interface takes: the player's choice kept within what the screen holds, or the size that fits it.</summary>
    public static int Applied(int? chosen, int width, int height)
    {
        int most = Hold(width, height);
        if (chosen is not { } c) return Fit(width, height);
        return most < Min ? c : Math.Min(c, most);
    }

    /// <summary>The player's choice in the settings a browser keeps (<c>praetoria.settings</c>): a size kept as <c>scale</c>, null when
    /// they chose to fit the screen; with no <c>scale</c> kept, the old text size (<see cref="OldTextSizes"/>); anything unreadable or out
    /// of range is no choice.</summary>
    public static int? Chosen(string? settingsJson)
    {
        if (string.IsNullOrWhiteSpace(settingsJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(settingsJson);
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) return null;
            if (r.TryGetProperty("scale", out var s))
            {
                // a number, or one kept as a string, as the page's Number() reads it
                double v = s.ValueKind == JsonValueKind.Number && s.TryGetDouble(out var n) ? n
                    : s.ValueKind == JsonValueKind.String && double.TryParse(s.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t2) ? t2 : double.NaN;
                return v >= Min && v <= Max ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : null;
            }
            return r.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String && OldTextSizes.TryGetValue(t.GetString()!, out var old) ? old : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>The root's font size at a size, in CSS pixels.</summary>
    public static double RootAt(int percent) => RootPx * percent / 100.0;

    // the page's own arithmetic, so both round alike: to the nearest 5 (a half goes up), and down to a 5 (a hair under a 5 is that 5)
    private static int Near5(double x) => (int)Math.Floor(x / 5 + 0.5) * 5;
    private static int Down5(double x) => (int)Math.Floor(x / 5 + 1e-9) * 5;
}
