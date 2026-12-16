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
/// <param name="Deeds">What was done, deed by deed, the latest first ("Year 5: Lucius Aurelian had your name left off the list for the
/// consul's dinner."), for a cause told one by one (a slight, a visit); empty for the rest.</param>
public sealed record RegardLine(string Cause, string Text, int Amount, string Lasts, string When, int YearsLeft, IReadOnlyList<string>? Deeds = null)
{
    /// <summary>The deeds, never null.</summary>
    public IReadOnlyList<string> Done => Deeds ?? Array.Empty<string>();
}

/// <summary>
/// Why someone thinks of another as they do, in lines that add up to the figure (docs/QOL_PLAYTEST.md, item 12). Read from the notes
/// <see cref="RegardBook"/> keeps; what no note accounts for (a save from before the notes, someone taken into the house who was
/// thought of before) is one line, "Earlier, not recorded". The profile card, the Houses window and You, Relations show it.
/// </summary>
public static class RegardWhy
{
    /// <summary>The lines shown before the rest are folded into one.</summary>
    public const int Shown = 7;

    /// <summary>A deed under its year: a deed written with its own ", year N." at the end loses it, so the line does not say the year twice
    /// ("Year 2: Voted down our grain dole, year 2.": the persona playtest, round 3).</summary>
    public static string Undated(RegardDeed d)
    {
        // a sentence that ended before the year leaves no ". ," behind it (round 3: "Year 2: Your vote for ... send it., year 2.")
        string tail = $", year {d.Turn}.";
        return d.Text.EndsWith(tail, StringComparison.Ordinal) ? d.Text[..^tail.Length].TrimEnd('.', ' ') + "." : d.Text;
    }

    /// <summary>What <paramref name="fromId"/> thinks of <paramref name="toId"/>, cause by cause, the largest first; they add up to the figure.</summary>
    public static List<RegardLine> Of(World w, string fromId, string toId, ContentDatabase? content = null)
    {
        var lines = new List<RegardLine>();
        int earlier = 0; int earlierSince = -1; bool start = false;
        foreach (var n in RegardBook.Notes(w, fromId, toId))
        {
            if (n.Cause == RegardBook.Earlier) { earlier += n.Amount; earlierSince = n.Since; continue; }
            if (n.Cause == RegardBook.Start) { lines.Add(new RegardLine(RegardBook.Start, n.Detail.Length > 0 ? n.Detail.TrimEnd('.', ' ') : RegardBook.CauseName(RegardBook.Start), n.Amount, "", n.Detail.Length > 0 ? "before your story began" : "", -1)); start = true; continue; }   // the start's own words for it where it wrote them (B-17)
            if (n.Cause == RegardBook.Bought && n.Amount == 0) continue;   // what clout bought, faded away
            var (lasts, left) = Lasting(w, n);
            lines.Add(new RegardLine(n.Cause, Text(w, n, content), n.Amount, lasts, When(n), left, n.Deeds is { Count: > 0 } d ? d.AsEnumerable().Reverse().Select(x => $"Year {x.Turn}: {Undated(x)}").ToList() : null));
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
        // a grievance the start wrote in its own words is a cause like any other, and stands by its size among them, never folded away:
        // the founding grudge leads a later "Resentment of the risen" it outweighs (the persona playtest, round 2, M-12: "his founding
        // grudge has meanwhile vanished from his reasons")
        foreach (var named in before.Where(l => l.Cause == RegardBook.Start && l.When.Length > 0).ToList())
        {
            int at = ordered.FindIndex(l => Math.Abs(l.Amount) < Math.Abs(named.Amount));
            ordered.Insert(at < 0 ? ordered.Count : at, named with { Lasts = "lasting" }); before.Remove(named);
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

    /// <summary>What someone thinks of another as a tooltip, wherever the figure is shown (docs/PERSONA_PLAYTEST.md, wish 5): a head saying
    /// whose regard it is, the figure in words, each part with what it makes, when it came and how it lasts, and the figure the parts come
    /// to. The figure is <see cref="Opinion.Of(World, string, string)"/>, the one every screen shows, and the parts always add up to it.</summary>
    public static string Card(World w, string fromId, string toId, ContentDatabase? content = null)
    {
        var from = w.Char(fromId); var to = w.Char(toId); bool you = toId == w.ProtagonistId; int d = Opinion.Of(w, fromId, toId);
        string who = from?.Name ?? "They", whom = you ? "you" : to?.Name ?? "them";
        var rows = new List<string> { $"[shaking-hands] What {who} {(from == null ? "think" : "thinks")} of {whom}" };
        rows.Add(you ? $"{who} {Regard.Thinks(d)} ({Regard.Signed(d)})." : $"{Regard.Signed(d)}: {Regard.Word(d)}.");
        rows.AddRange(Parts(w, fromId, toId, content, d));
        return string.Join("\n", rows);
    }

    /// <summary>What a house thinks of you as a tooltip: its head's figure, the one the house acts on, with that figure's parts; what the
    /// rest of the house think of you on average, which moves nothing by itself; and a war between the houses, said outright.</summary>
    public static string HouseCard(World w, House house, ContentDatabase? content = null)
    {
        var me = w.Protagonist; var yours = me != null ? w.House(me.HouseId) : null;
        var rows = new List<string> { $"[shaking-hands] What {house.Name} thinks of you" };
        if (me == null || yours == null || house.Id == yours.Id) { rows.Add("Your own house."); return string.Join("\n", rows); }
        var r = Regard.Of(w, house, yours);
        if (w.AtWar(house.Id, yours.Id)) rows.Add("At war with your house.");
        if (r.HasHead)
        {
            rows.Add($"{r.HeadName}, its head, {Regard.Thinks(r.Head)} ({Regard.Signed(r.Head)}): the figure the house acts on, in how it leans on a motion of yours, whether it makes war on you, and the price it trades and lends at.");
            rows.AddRange(Parts(w, r.HeadId!, me.Id, content, r.Head));
        }
        if (r.Others > 0) rows.Add($"The rest of the house, on average, {Regard.Think(r.People)} ({Regard.Signed(r.People)}). It moves nothing by itself.");
        else if (!r.HasHead) rows.Add("No one of the house lives to think anything of you.");
        return string.Join("\n", rows);
    }

    /// <summary>The parts of a figure as tooltip rows, and the figure they make when there is more than one.</summary>
    private static IEnumerable<string> Parts(World w, string fromId, string toId, ContentDatabase? content, int figure)
    {
        var lines = Of(w, fromId, toId, content);
        if (lines.Count == 0) { yield return "Nothing has moved it: it stands at nought."; yield break; }
        foreach (var l in lines) { yield return Row(l); foreach (var d in l.Done.Take(3)) yield return "    " + d; }
        if (lines.Count > 1) yield return $"Stands at {Regard.Signed(figure)}";
    }

    /// <summary>One line in words: the figure, the cause, how it lasts.</summary>
    public static string Row(RegardLine l) => $"{Regard.Signed(l.Amount)} · {l.Text}" + (l.When.Length > 0 ? $", {l.When}" : "") + (l.Lasts.Length > 0 ? $" · {l.Lasts}" : "");

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>When a cause came: a regard handed down came once, the year the house passed, however often it has faded since (the persona
    /// playtest, round 2, M-11: "Handed down from Eamon Thalen 5 times, the last in year 8" of a man dead since year 4).</summary>
    private static string When(RegardNote n) => n.Cause == RegardBook.Inherited ? $"year {n.Since}"
        : n.Cause == RegardBook.Bought && n.Deeds is { Count: > 0 } bought ? (bought.Count > 1 ? $"{Counted.Times(bought.Count)}, the last in year {bought[^1].Turn}" : $"year {bought[^1].Turn}")   // bought, not the years it faded
        : n.Times > 1 ? $"{Counted.Times(n.Times)}, the last in year {n.Turn}" : $"year {n.Turn}";

    private static string Text(World w, RegardNote n, ContentDatabase? content)
    {
        if (n.Cause == RegardBook.Inherited && w.Char(n.Detail) is { } old)
            return w.Char(n.FromId) is { } holder && Kinship.Of(w, holder, old) is { } kin && kin.StartsWith("your ", StringComparison.Ordinal)
                ? $"Handed down from {Pronoun.His(holder)} {kin[5..]}, {old.Name}" : $"Handed down from {old.Name}";   // "from her husband, Eamon Thalen"
        // a visit or a slight is named for who did it (the persona playtest, round 1, I-06: "Visits and amends" stood on the page of one
        // the player never visited, because she had visited the player)
        if (n.Cause is RegardBook.Visit or RegardBook.Slight && n.Detail.Length > 0 && w.Char(n.FromId) is { } from && w.Char(n.ToId) is { } to)
        {
            bool visit = n.Cause == RegardBook.Visit, toYou = to.Id == w.ProtagonistId;
            if (n.Detail == to.Id) return visit ? (toYou ? "Your visits and amends" : $"Visits and amends from {to.Name}") : (toYou ? "Your slights" : $"Slights from {to.Name}");
            if (n.Detail == from.Id) return visit ? $"{Pronoun.HisCap(from)} own visits to {(toYou ? "you" : to.Name)}" : $"Slights {Pronoun.He(from)} dealt {(toYou ? "you" : to.Name)}";
        }
        if (n.Cause == RegardBook.Bought)
            return n.Detail switch { Commands.SpendCloutCommand.Governor => "A governor's loyalty, bought with clout", Commands.SpendCloutCommand.Court => "The ear of the praetors, bought with clout", _ => "Goodwill bought with clout" };
        if (n.Cause == RegardBook.Kin && w.Char(n.Detail) is { } spouse) return $"Kin by marriage: {spouse.Name}";
        if (n.Cause == RegardBook.Report && content?.Text(n.Detail)?.Title is { Length: > 0 } title && !title.Contains('{')) return $"A report answered: {title}";
        if (n.Detail == RegardBook.Refused && n.Cause is RegardBook.Purse or RegardBook.Courtship) return n.Cause == RegardBook.Purse ? "A gift sent back" : "A match turned down";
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
        if (n.Cause == RegardBook.Bought && BoughtRegard.Held(w, n.Detail, n.FromId, n.ToId) > 0)
            return (BoughtRegard.Lasts(w, n.Detail, n.FromId, n.ToId), Math.Max(0, BoughtRegard.GoneIn(w, n.Detail, n.FromId, n.ToId) - w.Turn));
        return (RegardBook.Lasts(n.Cause), -1);
    }
}
