using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>The saga epilogue (GDD §14): the close of the chronicle's book, made of the book's own pieces (docs/WRITING.md, "The chronicle
/// as a book"). Its title; the opening, of one life or of the generations; each chapter in turn, its title, its arc and the closing line of
/// the head whose years they were; the house's record in the Senate and at war; and the last word. Shown at dynasty death, at a proclaimed
/// throne, or on demand. Prose, not numbers, where it can be.</summary>
public static class Epilogue
{
    /// <summary>The close of the book, in its parts: the title, the opening paragraph, the chapters, the house's record and the last word.</summary>
    public sealed record Saga(string Title, IReadOnlyList<string> Opening, IReadOnlyList<SagaChapter> Chapters, IReadOnlyList<string> Record, string Ending)
    {
        /// <summary>The whole of it as text, a paragraph to a line, with a blank line between the parts.</summary>
        public string Text
        {
            get
            {
                var lines = new List<string> { Title, "" };
                lines.AddRange(Opening);
                foreach (var ch in Chapters) { lines.Add(""); lines.Add(ch.Text); }
                if (Record.Count > 0) { lines.Add(""); lines.AddRange(Record); }
                lines.Add(""); lines.Add(Ending);
                return string.Join("\n", lines);
            }
        }
    }

    /// <summary>One chapter as the close tells it: its title, its arc, and the closing line of the head's life where it is finished.</summary>
    public sealed record SagaChapter(string HeadId, string Title, string Arc, string Closing)
    {
        public string Text => $"{Title}. {Arc}{(Closing.Length > 0 ? " " + Closing : "")}";
    }

    public static string Generate(World w, ContentDatabase content) => Close(w, content).Text;

    /// <summary>The close of the book, in its parts.</summary>
    public static Saga Close(World w, ContentDatabase content)
    {
        var p = w.Protagonist;
        var house = p != null ? w.House(p.HouseId) : null;
        string name = house?.Name ?? "the house";
        var opening = new List<string>();

        var heads = ChronicleBook.Heads(w);
        int generations = Math.Max(w.Counter("generation") + 1, 1);
        string title = content.Titles.NameOf(house?.Title ?? "landless", w.Era);
        int peak = Math.Max(w.Counter("peak_title_rank"), content.Titles.RankOf(house?.Title ?? "landless"));
        string peakName = content.Titles.ByRank.FirstOrDefault(t => t.Rank == peak)?.NameIn(w.Era) ?? title;

        // a founder of the player's own making is named as such, and one made without limits is named as that too (docs/CHARACTER.md)
        if (w.HasFlag(Creation.CharacterWorkshop.CustomFlag))
            opening.Add(w.HasFlag(Creation.CharacterWorkshop.FreeFlag)
                ? $"Its founder was made by the player's own hand, without limits: {Creation.CharacterWorkshop.Rating(w.Counter(Creation.CharacterWorkshop.PowerCounter))} at {w.Counter(Creation.CharacterWorkshop.PowerCounter)} points. Read what follows in that light."
                : $"Its founder was made by the player's own hand within the standard budget ({w.Counter(Creation.CharacterWorkshop.PowerCounter)} points).");
        var first = heads.Count > 0 ? w.Char(heads[0].Id) : p;
        opening.Add(generations == 1
            ? $"For {w.Turn} years {name} was one life: {p?.Name ?? "its head"}, who began as {Began(w, content, p)} and ended as {Ended(w, content, p, house)}."
            : $"Over {w.Turn} years and {generations} generations the seat of {name} passed {(generations == 2 ? "once" : generations == 3 ? "twice" : (generations - 1) + " times")}, from {first?.Name ?? "its first head"}, who began as {Began(w, content, first)}, to {p?.Name ?? "its last"}.");
        opening.Add($"It rose as high as {peakName}{(peakName != title ? $" and ended as {title}" : "")}, with legitimacy {house?.Legitimacy ?? 0} in the eyes of the Reach.");

        // the chapters, as the book names them, each closed by the line of its head's life
        var chapters = new List<SagaChapter>();
        foreach (var ch in ChronicleBook.Chapters(w, content))
        {
            var life = LifePage.For(w, content, ch.HeadId);
            string closing = life == null || life.Alive && life.To == ch.To && ch.Current ? "" : life.Closing;
            chapters.Add(new SagaChapter(ch.HeadId, ch.Title, ch.Arc, closing));
        }

        var record = new List<string>();
        int carried = house != null ? w.Counter("motions_passed:" + house.Id) : 0;
        if (carried > 0) record.Add($"In the Senate it carried {carried} motion{(carried == 1 ? "" : "s")}, and the clerks of the chamber learned to spell its name.");
        // the house's own wars, as the Wars tab counts them (round 2, B-22: "21 battles were fought, 6 of them its victories" where the Wars
        // tab said 6 won and 0 lost; "19 wars were declared in its time" where it declared 2)
        if (house != null && Wars(w, house) is { Length: > 0 } fought) record.Add(fought);
        var sb = new List<string>();
        int births = w.Counter("dynasty_births"), marriages = w.Counter("marriages");
        if (births > 0) sb.Add(births == 1 ? "one child was born to the name" : $"{births} children were born to the name");
        if (marriages > 0) sb.Add(marriages == 1 ? "a marriage bound it to another house" : $"{marriages} marriages bound it to other houses");
        if (w.Counter("honors") > 0) sb.Add($"its heads were invested with {Plural(w.Counter("honors"), "honour")}");
        // only the house's own deeds: a great work it raised, knives it bought, its own people broken (B-22: "knives were bought" by others)
        if (w.Counter(GreatWorksKey) > 0) sb.Add("it raised a great work the whole Reach could see");
        if (w.Counter(KnivesKey) > 0) sb.Add(w.Counter(KnivesFoundKey) > 0 ? "it bought knives, and some found their mark" : "it bought knives, and none found its mark");
        if (w.Counter(BrokenKey) > 0) sb.Add($"{Plural(w.Counter(BrokenKey), "time")} the weight of it broke the one who carried it");
        if (sb.Count > 0) record.Add(Cap(string.Join("; ", sb)) + ".");

        var crises = w.History.Where(h => h.Text.StartsWith("Crisis: ")).Count();
        if (crises > 0) record.Add($"The Reach's weather was never still: {Plural(crises, "crisis")} broke over it.");

        string ending;
        if (w.HasFlag(ThroneSystem.SeizedFlag)) ending = $"In the end {name} took the throne itself, by force, and ruled a powder keg: crowned in law, and in the Reach's memory a usurper until the generations forget.";
        else if (w.HasFlag(ThroneSystem.ProclaimedFlag)) ending = $"In the end {name} proclaimed the Imperium and the houses knelt, some gladly, some not, and an age that had no name was given one.";
        else if (w.IsDynastyDead) ending = $"And then there was no one left to carry the name. {name} ends here, in the {Ordinal(w.Turn)} year. What it built passes to others; what it was, this chronicle keeps.";
        else if (w.HasFlag(DynastySystem.DynastyAdoptedFlag)) ending = $"The blood of the old house failed, and a sworn house took up its banner. The name goes on; the family does not.";
        else ending = $"The story is not over. {name} stands in the {Ordinal(w.Turn)} year, {(w.Era == "imperium" ? "under the Imperium" : "in the Republic")}, and next year's letters are already on the desk.";

        return new Saga($"THE CHRONICLE OF {name.ToUpperInvariant()}", opening, chapters, record, ending);
    }

    /// <summary>The house's own counts, kept where the deed is done: knives it bought and those that found their mark, great works it raised,
    /// its own people broken by the strain; and the first head's rank as the saga opened (TheStart.Open).</summary>
    public const string KnivesKey = "saga_knives_bought", KnivesFoundKey = "saga_knives_found", GreatWorksKey = "saga_great_works", BrokenKey = "saga_broken", FirstRankKey = "saga_first_rank";

    /// <summary>The house's wars in its own words, from the war ledger the Wars tab reads (WarLedger.Totals): "House Voss fought 6 battles
    /// and won all 6; it declared 2 wars and was made war on 17 times." Empty for a house that fought none.</summary>
    public static string Wars(World w, House house)
    {
        var t = WarLedger.Totals(w, house.Id);
        var wars = w.Wars.Concat(w.PastWars).Where(x => x.Involves(house.Id)).Distinct().ToList();
        int declared = wars.Count(x => x.HouseA == house.Id), on = wars.Count - declared;
        if (t.Battles == 0 && wars.Count == 0) return "";
        string battles = t.Battles == 0 ? $"{house.Name} fought no battle"
            : t.Battles == 1 ? $"{house.Name} fought one battle and {(t.BattlesWon == 1 ? "won it" : "lost it")}"
            : $"{house.Name} fought {t.Battles} battles and {(t.BattlesWon == t.Battles ? (t.Battles == 2 ? "won both" : $"won all {t.Battles}") : t.BattlesWon == 0 ? "won none of them" : $"won {t.BattlesWon}")}";
        string began = declared == 0 ? "it declared no war" : declared == 1 ? "it declared one war" : $"it declared {declared} wars";
        string madeOn = on == 0 ? "and was never made war on" : on == 1 ? "and was made war on once" : on == 2 ? "and was made war on twice" : $"and was made war on {on} times";
        string took = t.WorldsTaken == 0 ? "" : $"took {Plural(t.WorldsTaken, "world")} by force", lost = t.WorldsLost == 0 ? "" : $"lost {Plural(t.WorldsLost, "world")}";
        string worlds = took.Length + lost.Length == 0 ? "" : " It " + (took.Length > 0 && lost.Length > 0 ? took + " and " + lost : took + lost) + ".";
        return $"{battles}; {began} {madeOn}.{worlds}";
    }

    /// <summary>The first head's rank as the saga opened, kept by TheStart.Open (B-22: "began as Cadet" for one who began as Ensign).</summary>
    private static string Began(World w, ContentDatabase content, Character? p)
    {
        if (p == null) return "a youth";
        int first = w.WorldCounters.TryGetValue(FirstRankKey, out int r) ? r : 0;
        return content.Careers.RankName(p.CareerTrack, first, w.Era) ?? "a youth";
    }

    /// <summary>The highest the first head rose to: the throne, or the house's title where it is the highest seat there is, else the rank in
    /// the service (B-22: "ended as Admiral" for one who ended as Emperor).</summary>
    private static string Ended(World w, ContentDatabase content, Character? p, House? house)
    {
        if (p == null) return "";
        if (house != null && ThroneSystem.Emperor(w)?.Id == house.Id) return content.Titles.NameOf(Progression.Title.Emperor, World.EraImperium);
        if (house != null && Progression.Title.RankOf(house.Title) >= Progression.Title.RankOf(Progression.Title.Emperor)) return content.Titles.NameOf(house.Title, w.Era);
        return content.Careers.RankName(p.CareerTrack, p.CareerRank, w.Era) ?? "";
    }

    private static string Plural(int n, string noun) => n == 1 ? $"one {noun}" : $"{n} {(noun == "crisis" ? "crises" : noun == "child" ? "children" : noun + "s")}";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Ordinal(int n) => n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };
}
