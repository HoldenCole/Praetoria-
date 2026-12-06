namespace Praetoria.Core.State;

/// <summary>One figure a year, from the year it was first kept (<see cref="From"/>): the value of year <c>From + i</c> is <c>V[i]</c>.
/// A year that was not kept in the middle carries the last figure, so the line never has a hole.</summary>
public sealed class YearLine
{
    public int From { get; set; }
    public List<int> V { get; set; } = new();
    /// <summary>The year after the last kept.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Until => From + V.Count;
    public int? At(int year) => year >= From && year < Until ? V[year - From] : null;
    public void Put(int year, int value)
    {
        if (V.Count == 0) { From = year; V.Add(value); return; }
        if (year < From) return;   // the past is not written over
        while (Until < year) V.Add(V[^1]);
        if (year == Until) V.Add(value); else V[year - From] = value;
    }
}

/// <summary>
/// The saga's books by year, for the charts (docs/ECONOMY_MARKET.md, "Over time"): one figure a year for each thing worth drawing,
/// kept for the whole game and saved with it. Written by <see cref="Systems.AnnalsSystem"/> as each year closes; read by
/// <see cref="Presentation.OverTime"/>. Figures are whole numbers, and each line starts when it was first kept, so a save stays small:
/// a good's price, the merchants' stock and the player's holding; every house's treasury and wealth; and the player's house in full
/// (its purse, its income by source, its goods output, its wealth by part, its seats, legitimacy and war score). Wars are kept by the
/// year with their names; each good's note on why its price moved, by the year.
/// </summary>
public sealed class Annals
{
    /// <summary>Key (<see cref="Systems.AnnalsSystem"/>'s keys) → the figure of each year.</summary>
    public Dictionary<string, YearLine> Lines { get; set; } = new();
    /// <summary>The years the Reach was at war, within it or beyond it: year → the wars' names, joined with "; ". Years of peace are not kept.</summary>
    public Dictionary<int, string> Wars { get; set; } = new();
    /// <summary>Each good's note on why its price moved, by year: good → year → the note.</summary>
    public Dictionary<string, Dictionary<int, string>> Notes { get; set; } = new();
    /// <summary>The last year closed into the books (0 = none yet).</summary>
    public int Closed { get; set; }
    public YearLine? Line(string key) => Lines.TryGetValue(key, out var l) ? l : null;
    public void Put(string key, int year, int value) { if (!Lines.TryGetValue(key, out var l)) Lines[key] = l = new YearLine(); l.Put(year, value); }
}

/// <summary>A company's books for one year (docs/ECONOMY_MARKET.md stage C): what it earned, what it paid out, the cash it kept, its
/// share price as the year closed, the shares in issue and how many were floated or bought back in the year, and how the shares were
/// held (the director's share and the public float, in the hundred).</summary>
public sealed class CompanyYear
{
    public int Year { get; set; }
    public int Earnings { get; set; }
    public int Dividend { get; set; }
    public int Cash { get; set; }
    /// <summary>The share price in single credits.</summary>
    public int Price { get; set; }
    public int Shares { get; set; }
    public int Floated { get; set; }
    public int BoughtBack { get; set; }
    public int DirectorPct { get; set; }
    public int FloatPct { get; set; }
}
