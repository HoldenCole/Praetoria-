using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The book's chapters: each head's time in the seat is a chapter, "The years of Aurel Castellan, I to IV", with its arc in two sentences:
/// how long the head held the seat and where the house stood among the houses at either end of it, then what the years held (children,
/// weddings, wars, worlds, offices) and how they ended. The year of a head's death is the last of that head's chapter. Read only.
/// </summary>
public static partial class ChronicleBook
{
    /// <summary>One chapter: its number, the head whose years they are, the first and last of them, whether it is the chapter now being
    /// written, its title and its arc.</summary>
    public sealed record Chapter(int Number, string HeadId, string HeadName, int From, int To, bool Current, string Title, string Arc);

    /// <summary>The whole book: its chapters, oldest first, and each year of it, oldest first.</summary>
    public sealed record Book(IReadOnlyList<Chapter> Chapters, IReadOnlyList<YearPage> Years)
    {
        /// <summary>The years of a chapter.</summary>
        public IEnumerable<YearPage> Of(Chapter ch) => Years.Where(y => y.Number >= ch.From && y.Number <= ch.To);
        /// <summary>The chapter a year is in.</summary>
        public Chapter? At(int year) => Chapters.FirstOrDefault(c => year >= c.From && year <= c.To) ?? Chapters.LastOrDefault();
    }

    /// <summary>The last year the history has written anything in.</summary>
    public static int LastYear(World w) => w.History.Count > 0 ? Math.Max(1, w.History.Max(h => h.Turn)) : Math.Max(1, w.Turn);

    /// <summary>The heads of the house in turn, with the years that were theirs, oldest first: the first head from year I; each from the
    /// year after the seat passed to them; the last to the latest year written. The record of the passing that closed each, where it did.</summary>
    public static List<(string Id, string Name, int From, int To, SuccessionRecord? End)> Heads(World w)
    {
        var list = new List<(string, string, int, int, SuccessionRecord?)>(); int last = LastYear(w);
        var recs = w.Successions.OrderBy(s => s.Turn).ToList();
        string id = recs.Count > 0 && recs[0].DeceasedId.Length > 0 ? recs[0].DeceasedId : recs.Count > 0 ? recs[0].HeirId : w.ProtagonistId;
        string name = recs.Count > 0 && recs[0].DeceasedName.Length > 0 ? recs[0].DeceasedName : w.Char(id)?.Name ?? "";
        int from = 1;
        foreach (var r in recs)
        {
            if (r.DeceasedId.Length == 0 && list.Count == 0 && r == recs[0]) { id = r.HeirId; name = r.HeirName; continue; }
            list.Add((id, name, from, Math.Max(from, r.Turn), r));
            from = Math.Max(from, r.Turn) + 1; id = r.HeirId; name = r.HeirName;
        }
        list.Add((id, name, Math.Min(from, last), last, null));
        return list;
    }

    /// <summary>The whole book of the player's house: every year composed, and the chapters with their arcs. Kept until the history,
    /// the year, the seat or the content changes, since a long game's book takes a moment to write and the screens ask for it often.</summary>
    public static Book Read(World w, ContentDatabase c)
    {
        string stamp = $"{w.History.Count}:{w.Turn}:{w.Successions.Count}:{w.ProtagonistId}:{w.IsDynastyDead}";
        if (Kept.TryGetValue(w, out var kept) && kept.Stamp == stamp && ReferenceEquals(kept.Content, c)) return kept.Book;
        var book = Write(w, c);
        Kept.AddOrUpdate(w, new KeptBook(stamp, c, book));
        return book;
    }

    private sealed record KeptBook(string Stamp, ContentDatabase Content, Book Book);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, KeptBook> Kept = new();

    private static Book Write(World w, ContentDatabase c)
    {
        var house = Own(w); if (house == null) return new Book(Array.Empty<Chapter>(), Array.Empty<YearPage>());
        var x = new Ctx(w, c, house); int last = LastYear(w);
        var byYear = w.History.Where(h => h.Turn >= 1).GroupBy(h => h.Turn).ToDictionary(g => g.Key, g => (IReadOnlyList<HistoryEntry>)g.ToList());
        var years = new List<YearPage>(); var facts = new Dictionary<int, List<Fact>>();
        for (int y = 1; y <= last; y++)
            if (byYear.TryGetValue(y, out var lines)) { facts[y] = Facts(x, y, lines); years.Add(Compose(x, y, lines, facts[y])); }
        var chapters = new List<Chapter>(); var heads = Heads(w);
        for (int i = 0; i < heads.Count; i++)
        {
            var hd = heads[i]; bool current = i == heads.Count - 1 && !w.IsDynastyDead;
            string title = $"The years of {hd.Name}, {(hd.From == hd.To ? Roman(hd.From) : Roman(hd.From) + " to " + Roman(hd.To))}";
            chapters.Add(new Chapter(i + 1, hd.Id, hd.Name, hd.From, hd.To, current, title, Arc(x, hd.Id, hd.From, hd.To, hd.End, current, facts)));
        }
        return new Book(chapters, years);
    }

    /// <summary>The chapters alone, with their arcs.</summary>
    public static IReadOnlyList<Chapter> Chapters(World w, ContentDatabase c) => Read(w, c).Chapters;

    /// <summary>A chapter's arc in two sentences: the head's years in the seat and where the house stood among the houses at either end of
    /// them; then what the years held, and how they ended.</summary>
    private static string Arc(Ctx x, string headId, int from, int to, SuccessionRecord? end, bool current, Dictionary<int, List<Fact>> facts)
    {
        var w = x.W; var head = w.Char(headId);
        var pen = new Pen(w, new[] { headId }.Concat(end != null ? new[] { end.HeirId } : Array.Empty<string>()));
        if (head == null) return "";
        int years = from == 1 && DynastySystem.SeatedBefore(head) is { } before ? to - before - 1 : to - from + 1;   // the years before the story are his too
        string epithet = LifeSystem.Epithet(head, w);
        string held = current ? $"{{0}}{(epithet.Length > 0 ? ", called " + epithet + "," : "")} has held the seat {(years <= 1 ? "since this year" : "for " + Counted.Word(years) + " years")}"
            : $"{{0}}{(epithet.Length > 0 ? ", called " + epithet + "," : "")} held the seat {(years <= 1 ? "for a single year" : "for " + Counted.Word(years) + " years")}";
        var rank = w.Annals.Line(AnnalsSystem.House(x.Id, AnnalsSystem.Rank));
        int? r0 = rank?.At(Math.Max(rank.From, from - 1)) ?? rank?.At(from), r1 = rank?.At(Math.Min(to, rank.Until - 1));
        string stood = r0 is > 0 && r1 is > 0
            ? r0 == r1 ? (current ? $", and the house stands {Counted.Nth(r1.Value)} of the houses in wealth, as it did when {{0.he}} took the seat" : $", and left the house {Counted.Nth(r1.Value)} of the houses in wealth, where {{0.he}} found it")
            : current ? $", and the house has gone from {Counted.Nth(r0.Value)} of the houses in wealth to {Counted.Nth(r1.Value)}" : $", and the house went from {Counted.Nth(r0.Value)} of the houses in wealth to {Counted.Nth(r1.Value)}"
            : "";
        pen.Sentence(held + stood, new[] { headId });

        // what the years held: the house's own facts of the chapter, counted by kind
        var all = Enumerable.Range(from, Math.Max(0, years)).Where(facts.ContainsKey).SelectMany(y => facts[y]).Where(f => f.Own).ToList();
        var parts = new List<string>();
        int births = all.Count(f => f.Kind == BirthKind), weds = all.Count(f => f.Kind == WedKind), offices = all.Count(f => f.Kind == OfficeKind && f.Weight >= OfficeW - 1 && !f.Says.Contains("put out of office", StringComparison.Ordinal));
        int convicted = all.Where(f => f.Kind == JudgedKind && f.Weight >= JudgedW - 1 && f.Who.Count > 0).Select(f => f.Who[0]).Distinct().Count();
        var wars = w.Wars.Concat(w.PastWars).Distinct().Where(v => v.Involves(x.Id) && v.SinceYear >= from && v.SinceYear <= to).ToList();
        int won = wars.Count(v => v.Ended > 0 && WarLedger.Outcome(v, x.Id) > 0), lost = wars.Count(v => v.Ended > 0 && WarLedger.Outcome(v, x.Id) < 0);
        int taken = all.Count(f => f.Kind == WorldKind && f.Says.StartsWith("the house took", StringComparison.Ordinal)), gone = all.Count(f => f.Kind == WorldKind && !f.Says.StartsWith("the house took", StringComparison.Ordinal));
        if (births > 0) parts.Add(births == 1 ? "a child was born to the house" : $"{Counted.Word(births)} children were born to the house");
        if (weds > 0) parts.Add(weds == 1 ? "one of the house married" : $"{Counted.Word(weds)} of the house married");
        if (wars.Count > 0) parts.Add((wars.Count == 1 ? "the house fought one war" : $"the house fought {Counted.Word(wars.Count)} wars") + (won + lost == 0 ? "" : won > 0 && lost == 0 ? (wars.Count == 1 ? " and won it" : $" and won {Counted.Word(won)}") : lost > 0 && won == 0 ? (wars.Count == 1 ? " and lost it" : $" and lost {Counted.Word(lost)}") : $", won {Counted.Word(won)} and lost {Counted.Word(lost)}"));
        if (taken + gone > 0) parts.Add(taken > 0 && gone > 0 ? $"it took {Plural(taken, "world")} and lost {Plural(gone, "world")}" : taken > 0 ? $"it took {Plural(taken, "world")} by force" : $"it lost {Plural(gone, "world")}");
        if (offices > 0) parts.Add(offices == 1 ? "an office was won" : $"{Counted.Word(offices)} offices were won");
        if (convicted > 0) parts.Add(convicted == 1 ? "one of the house was convicted" : $"{Counted.Word(convicted)} of the house were convicted");
        if (all.Any(f => f.Kind == RankKind && f.Weight == RankW)) parts.Add("the house was raised in rank");
        parts = parts.Take(4).ToList();
        string heldIt = parts.Count == 0 ? "Little of note was written in {0.his} time" : "In {0.his} time " + (parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]);
        string how = end == null ? (current ? ", and the chapter is still being written" : head.Alive ? "" : $", and it ended with {{0.his}} death at {head.Age}, and the line with {{0.him}}")
            : end.Cause == "abdication" ? ", and it ended when {0.he} yielded the seat in life to {1}"
            : end.Cause == "adoption" ? ", and it ended when the blood failed and a sworn house took up the banner"
            : $", and it ended with {{0.his}} death at {end.DeceasedAge}{(end.How.Length > 0 ? ", " + end.How : "")}";
        pen.Sentence(heldIt + how, new[] { headId, end?.HeirId ?? "" });
        return pen.Text;
    }

    private static string Plural(int n, string noun) => n == 1 ? "one " + noun : Counted.Word(n) + " " + noun + "s";
}
