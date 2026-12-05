using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One cause of a regard, as a line of its breakdown: what of the figure it makes, the words for it, how it lasts, and when.</summary>
/// <param name="Cause">The kind of cause (<see cref="RegardBook"/>).</param>
/// <param name="Text">The cause in words, with what it is about ("A report answered: The Enemy's Envoy").</param>
/// <param name="Amount">What of the figure it makes now.</param>
/// <param name="Lasts">How it lasts or fades, in a few words ("lasting", "fades by 2 a year, gone in year 31"), or "" for what came before.</param>
/// <param name="When">When it came, in a few words ("year 12", "4 times, the last in year 20"), or "".</param>
/// <param name="YearsLeft">The years it has left, for one that fades to nothing; −1 for one that lasts.</param>
public sealed record RegardLine(string Cause, string Text, int Amount, string Lasts, string When, int YearsLeft);

/// <summary>
/// Why someone thinks of another as they do, in lines that add up to the figure (docs/QOL_PLAYTEST.md, item 12). Read from the notes
/// <see cref="RegardBook"/> keeps; what no note accounts for (a save from before the notes, someone taken into the house who was
/// thought of before) is one line, "Earlier, not recorded". The profile card, the Houses window and You, Relations show it.
/// </summary>
public static class RegardWhy
{
    /// <summary>The lines shown before the rest are folded into one.</summary>
    public const int Shown = 7;

    /// <summary>What <paramref name="fromId"/> thinks of <paramref name="toId"/>, cause by cause, the largest first; they add up to the figure.</summary>
    public static List<RegardLine> Of(World w, string fromId, string toId, ContentDatabase? content = null)
    {
        var lines = new List<RegardLine>();
        int earlier = 0; int earlierSince = -1; bool start = false;
        foreach (var n in RegardBook.Notes(w, fromId, toId))
        {
            if (n.Cause == RegardBook.Earlier) { earlier += n.Amount; earlierSince = n.Since; continue; }
            if (n.Cause == RegardBook.Start) { lines.Add(new RegardLine(RegardBook.Start, RegardBook.CauseName(RegardBook.Start), n.Amount, "", "", -1)); start = true; continue; }
            var (lasts, left) = Lasting(w, n);
            lines.Add(new RegardLine(n.Cause, Text(w, n, content), n.Amount, lasts, When(n), left));
        }
        earlier += RegardBook.Unnoted(w, fromId, toId);
        if (earlier != 0) lines.Add(new RegardLine(RegardBook.Earlier, RegardBook.CauseName(RegardBook.Earlier), earlier, "", earlierSince > 0 && !start ? $"before year {earlierSince}" : "", -1));
        // the largest first; what came before last
        var ordered = lines.Where(l => l.Cause is not (RegardBook.Start or RegardBook.Earlier)).OrderByDescending(l => Math.Abs(l.Amount)).ThenBy(l => l.Text, StringComparer.Ordinal).ToList();
        var before = lines.Where(l => l.Cause is RegardBook.Start or RegardBook.Earlier).ToList();
        if (ordered.Count > Shown)
        {
            var rest = ordered.Skip(Shown - 1).ToList(); ordered = ordered.Take(Shown - 1).ToList();
            int sum = rest.Sum(l => l.Amount);
            if (sum != 0) ordered.Add(new RegardLine("other", $"{Cap(Counted.Word(rest.Count))} smaller things", sum, "lasting", "", -1));
        }
        ordered.AddRange(before);
        return ordered;
    }

    /// <summary>The breakdown as tooltip rows, one a line, with the figure first: "−40 · Where things stood when your story began".</summary>
    public static string Tip(World w, string fromId, string toId, ContentDatabase? content = null)
    {
        var lines = Of(w, fromId, toId, content);
        if (lines.Count == 0) return "Nothing has moved it: it stands at nought.";
        return string.Join("\n", lines.Select(Row));
    }

    /// <summary>One line in words: the figure, the cause, how it lasts.</summary>
    public static string Row(RegardLine l) => $"{Regard.Signed(l.Amount)} · {l.Text}" + (l.When.Length > 0 ? $", {l.When}" : "") + (l.Lasts.Length > 0 ? $" · {l.Lasts}" : "");

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string When(RegardNote n) => n.Times > 1 ? $"{Counted.Times(n.Times)}, the last in year {n.Turn}" : $"year {n.Turn}";

    private static string Text(World w, RegardNote n, ContentDatabase? content)
    {
        if (n.Cause == RegardBook.Inherited && w.Char(n.Detail) is { } old) return $"Handed down from {old.Name}";
        if (n.Cause == RegardBook.Report && content?.Text(n.Detail)?.Title is { Length: > 0 } title && !title.Contains('{')) return $"A report answered: {title}";
        return RegardBook.CauseName(n.Cause);
    }

    /// <summary>How a note lasts: a regard handed down fades by a tenth of what it was a year, the rest stays until something moves it.</summary>
    private static (string lasts, int left) Lasting(World w, RegardNote n)
    {
        if (n.Cause == RegardBook.Inherited)
        {
            var tie = w.InheritedTies.FirstOrDefault(t => t.FromId == n.FromId && t.ToId == n.ToId && t.OldHeadId == n.Detail);
            if (tie is { Kind: InheritedRegard.Friend or InheritedRegard.Enemy, Left: not 0 })
            {
                int gone = tie.Turn + InheritedRegard.FadeYears, left = Math.Max(0, gone - w.Turn), step = Math.Max(1, Math.Abs(tie.Amount) / InheritedRegard.FadeYears);
                return ($"fades by about {step} a year, gone in year {gone}", left);
            }
            return ("lasting", -1);
        }
        return (RegardBook.Lasts(n.Cause), -1);
    }
}
