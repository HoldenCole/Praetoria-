using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>
/// What a player meets again and again (docs/PERSONA_PLAYTEST.md, wish 7; docs/EVENTS.md, "Fewer repeats"): the suits that name the
/// player's house, the suitors who ask for the hands of its people, and the reports, chronicle lines and alerts it reads again in close
/// years. The events audit and the soak each keep one for every game they play: <see cref="Observe"/> once as the year's reports are
/// read and once after the year's end, <see cref="Card"/> for every report shown; <see cref="Print"/> adds the games up. It reads the
/// world and changes nothing.
/// </summary>
internal sealed class Repeats
{
    /// <summary>Years within which a second coming of the same thing is "close": the reader of science fiction's "5 years running".</summary>
    public const int Close = 5;

    private sealed record Suit(string Id, int Turn, string Plaintiff, string Defendant, string Matter);
    private sealed record Suitor(string Id, int Turn, string SuitorId, string TargetId);

    private readonly Dictionary<string, Suit> _suits = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Suitor> _suitors = new(StringComparer.Ordinal);
    private readonly List<(int turn, string eventId, string head)> _cards = new();
    private readonly List<(int turn, string text)> _lines = new(), _news = new();
    private readonly HashSet<string> _houses = new(StringComparer.Ordinal);
    // the slights the house read in its chronicle, by which of the pool and which saying (round 4, dynast R3: the same line with new names
    // escapes a count of lines word for word), and the hearings before its bench, by case and telling (dynast R2)
    private readonly List<(int turn, int slight, string words)> _slights = new();
    private readonly Dictionary<string, (int turn, string judge, string matter, int telling)> _hearings = new(StringComparer.Ordinal);
    private int _history, _newsSeq, _firstYear = -1, _lastYear;
    private string _mine = "";

    public string Label { get; init; } = "";

    private static readonly Regex Digits = new(@"\d+", RegexOptions.Compiled);
    /// <summary>A line with its figures taken out, so "year 12" and "year 13" read the same.</summary>
    private static string Plain(string s) => Digits.Replace(s, "#");

    /// <summary>Each line a slight of the pool can be told in, as a pattern with the people left open: (which of the pool, which saying,
    /// the pattern).</summary>
    private static readonly List<(int slight, int saying, Regex pattern)> SlightPatterns = RegardDeeds.Pool.SelectMany((p, i) => new[] { (i, 0, Pattern(RegardDeeds.Line(i, 0))), (i, 1, Pattern(RegardDeeds.Line(i, 1))) }).ToList();
    private static Regex Pattern(string template) =>
        new(string.Join(".+?", Regex.Split(template, @"\{[A-Za-z']+\}").Select(Regex.Escape)), RegexOptions.Compiled);
    /// <summary>Which slight of the pool a chronicle line tells, and in which saying; null for a line that is not one.</summary>
    private static (int slight, int saying)? SlightIn(string line)
    {
        if (!line.Contains('\u201c')) return null;
        foreach (var (slight, saying, pattern) in SlightPatterns) if (pattern.IsMatch(line)) return (slight, saying);
        return null;
    }

    /// <summary>Read what is new in the world since the last look: suits entered, suitors come, lines written, alerts given.</summary>
    public void Observe(World w)
    {
        if (w.InAcademy || w.Protagonist is not { } p || w.House(p.HouseId) is not { } house) { _history = w.History.Count; _newsSeq = w.NewsSeq; return; }
        _mine = house.Id;
        if (_firstYear < 0) { _firstYear = w.Turn; _history = Math.Min(_history, w.History.Count); }
        _lastYear = Math.Max(_lastYear, w.Turn);
        foreach (var h in w.Houses.Values) if (!World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null) _houses.Add(h.Id);
        foreach (var b in w.OfficeWork)
            if (b.Kind == LadderSystem.Case && b.HouseA.Length > 0 && b.HouseB.Length > 0 && !_suits.ContainsKey(b.Id))
            {
                string plaintiff = LadderSystem.PlaintiffOf(w, b); string defendant = plaintiff == b.HouseA ? b.HouseB : b.HouseA;
                _suits[b.Id] = new Suit(b.Id, b.Turn, plaintiff, defendant, b.Matter);
            }
        foreach (var c in w.Courtships)
            if (c.Incoming && !_suitors.ContainsKey(c.Id)) _suitors[c.Id] = new Suitor(c.Id, c.Since, c.SuitorId, c.TargetId);
        // the chronicle's lines of the house: those that name it, or the family's name
        string family = house.Name.StartsWith("House ", StringComparison.Ordinal) ? house.Name[6..] : house.Name;
        for (int i = Math.Max(0, _history); i < w.History.Count; i++)
        {
            var l = w.History[i];
            if (l.Text.Contains(family, StringComparison.Ordinal)) _lines.Add((l.Turn, Plain(l.Text)));
            if (SlightIn(l.Text) is { } sl) _slights.Add((l.Turn, sl.slight, sl.slight + ":" + sl.saying));
        }
        foreach (var b in w.OfficeWork)
            if (b.Kind == LadderSystem.Hearing && w.Char(b.HolderId)?.HouseId == house.Id && !_hearings.ContainsKey(b.Id))
                _hearings[b.Id] = (b.Turn, b.HolderId, LadderSystem.CaseKey(b), LadderSystem.TellingOf(b));
        _history = w.History.Count;
        foreach (var n in w.News.Where(n => n.Seq > _newsSeq)) _news.Add((n.Turn, Plain(n.Text)));
        _newsSeq = w.NewsSeq;
    }

    /// <summary>A report shown to the head. One raised by something that happened (a flag of the world) is looked at for whether it
    /// names it: someone bound to a role of it, a name in its words, or the line of facts under it (<see cref="ReportFacts"/>).</summary>
    public void Card(World w, ContentDatabase content, FiredEvent fired)
    {
        if (w.InAcademy) return;
        var def = fired.Def; _cards.Add((w.Turn, def.Id, w.ProtagonistId));
        if (!def.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value)) return;
        _happenings++;
        bool roles = def.Roles.Count > 0, words = (content.Text(def.Id)?.Body ?? "").Contains('{');
        if (!roles && !words && ReportFacts.For(w, def, content, fired.Binding).Length == 0) _unnamed[def.Id] = _unnamed.GetValueOrDefault(def.Id) + 1;
    }
    private int _happenings;
    private readonly Dictionary<string, int> _unnamed = new(StringComparer.Ordinal);

    private int Years => _firstYear < 0 ? 0 : _lastYear - _firstYear + 1;

    private IEnumerable<Suit> Ours => _suits.Values.Where(s => s.Plaintiff == _mine || s.Defendant == _mine);

    /// <summary>Things that came again within <see cref="Close"/> years of the last time, by what they were.</summary>
    private static List<(string what, int again)> Again(IEnumerable<(int turn, string key)> items)
    {
        var last = new Dictionary<string, int>(StringComparer.Ordinal); var again = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (turn, key) in items.OrderBy(x => x.turn))
        {
            if (last.TryGetValue(key, out int was) && turn > was && turn - was <= Close) again[key] = again.GetValueOrDefault(key) + 1;
            if (!last.TryGetValue(key, out int w0) || turn > w0) last[key] = turn;
        }
        return again.Select(kv => (kv.Key, kv.Value)).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>The games added up, printed under a heading. Per decade figures are per ten years of play.</summary>
    public static void Print(IReadOnlyList<Repeats> games)
    {
        var played = games.Where(g => g.Years > 0).ToList();
        int years = played.Sum(g => g.Years); if (years == 0) { Console.WriteLine("\n-- Repeats: no years played"); return; }
        double Decade(int n) => 10.0 * n / years;
        string F(double d) => d.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        int brought = played.Sum(g => g.Ours.Count(s => s.Plaintiff == g._mine)), received = played.Sum(g => g.Ours.Count(s => s.Defendant == g._mine));
        int suitYears = played.Sum(g => g.Ours.Select(s => s.Turn).Distinct().Count());
        // the Reach's houses: suits a house is named in, a decade, on average and at the most
        var perHouse = played.SelectMany(g => g._houses.Select(h => (n: g._suits.Values.Count(s => s.Plaintiff == h || s.Defendant == h), years: g.Years))).ToList();
        double reachMean = perHouse.Count == 0 ? 0 : 10.0 * perHouse.Sum(x => x.n) / Math.Max(1, perHouse.Sum(x => x.years));
        double reachMost = perHouse.Count == 0 ? 0 : perHouse.Max(x => 10.0 * x.n / Math.Max(1, x.years));
        var matterAgain = played.SelectMany(g => Again(g.Ours.Select(s => (s.Turn, s.Matter)))).Sum(x => x.again);
        int suitors = played.Sum(g => g._suitors.Count);
        int sameSuitor = played.Sum(g => g._suitors.Values.GroupBy(s => s.SuitorId).Sum(gr => gr.Count() - 1));
        int sameHand = played.Sum(g => g._suitors.Values.GroupBy(s => s.SuitorId + "|" + s.TargetId).Sum(gr => gr.Count() - 1));
        int third = played.Sum(g => g._suitors.Values.GroupBy(s => s.SuitorId).Sum(gr => Math.Max(0, gr.Count() - 2)));
        int sooner = played.Sum(g => g._suitors.Values.GroupBy(s => s.SuitorId).Sum(gr => gr.OrderBy(s => s.Turn).Zip(gr.OrderBy(s => s.Turn).Skip(1), (a, b) => b.Turn - a.Turn).Count(d => d < CourtshipSystem.RefusedYears)));
        int happenings = played.Sum(g => g._happenings);
        var unnamed = played.SelectMany(g => g._unnamed).GroupBy(kv => kv.Key).Select(gr => (what: gr.Key, n: gr.Sum(kv => kv.Value))).OrderByDescending(x => x.n).ThenBy(x => x.what, StringComparer.Ordinal).ToList();
        var cardsAgain = played.SelectMany(g => Again(g._cards.Select(c => (c.turn, c.eventId + "|" + c.head)))).GroupBy(x => x.what.Split('|')[0]).Select(gr => (what: gr.Key, again: gr.Sum(x => x.again)))
            .OrderByDescending(x => x.again).ThenBy(x => x.what, StringComparer.Ordinal).ToList();
        var linesAgain = played.SelectMany(g => Again(g._lines)).GroupBy(x => x.what).Select(gr => (what: gr.Key, again: gr.Sum(x => x.again))).OrderByDescending(x => x.again).ThenBy(x => x.what, StringComparer.Ordinal).ToList();
        var newsAgain = played.SelectMany(g => Again(g._news)).GroupBy(x => x.what).Select(gr => (what: gr.Key, again: gr.Sum(x => x.again))).OrderByDescending(x => x.again).ThenBy(x => x.what, StringComparer.Ordinal).ToList();
        int lines = played.Sum(g => g._lines.Count), news = played.Sum(g => g._news.Count), cards = played.Sum(g => g._cards.Count);
        // the slights and the hearings, the people and the house left aside: the same deed again in a game, the same words again, and the
        // fewest years between two readings of one deed
        int slights = played.Sum(g => g._slights.Count);
        int sameDeed = played.Sum(g => g._slights.GroupBy(x => x.slight).Sum(gr => gr.Count() - 1)), sameWords = played.Sum(g => g._slights.GroupBy(x => x.words).Sum(gr => gr.Count() - 1));
        int deedGap = Gap(played.SelectMany(g => g._slights.GroupBy(x => x.slight).Select(gr => gr.Select(x => x.turn))));
        int hearings = played.Sum(g => g._hearings.Count);
        int sameCase = played.Sum(g => g._hearings.Values.GroupBy(x => x.matter).Sum(gr => gr.Count() - 1));
        int caseGap = Gap(played.SelectMany(g => g._hearings.Values.GroupBy(x => x.matter).Select(gr => gr.Select(x => x.turn))));
        int tellingRunning = played.Sum(g => g._hearings.Values.GroupBy(x => x.judge).Sum(gr => gr.OrderBy(x => x.turn).Zip(gr.OrderBy(x => x.turn).Skip(1), (a, b) => a.telling == b.telling ? 1 : 0).Sum()));

        Console.WriteLine($"\n-- Repeats, over {Counted.Of(played.Count, "game")} and {Counted.Years(years)} of play (\"again\" is within {Counted.Years(Close)} of the last time):");
        Console.WriteLine($"   Suits naming the player's house: {brought + received} ({F(Decade(brought + received))} a decade: brought {F(Decade(brought))}, received {F(Decade(received))}); years with one: {suitYears} of {years} ({100.0 * suitYears / years:0}%); the same matter again: {matterAgain}");
        Console.WriteLine($"   Suits naming a house of the Reach, a decade: {F(reachMean)} on average, {F(reachMost)} at the most");
        Console.WriteLine($"   Suitors asking a hand of the house: {suitors} ({F(Decade(suitors))} a decade); the same suitor again: {sameSuitor} (within {Counted.Years(CourtshipSystem.RefusedYears)}: {sooner}; a third time: {third}); for the same hand again: {sameHand}");
        Console.WriteLine($"   Reports raised by something that happened: {happenings}; naming nothing of it (no one bound, no name in the words, no line of facts): {unnamed.Sum(x => x.n)}{(unnamed.Count > 0 ? " · " + string.Join(", ", unnamed.Take(12).Select(x => $"{x.what} ×{x.n}")) : "")}");
        Console.WriteLine($"   Reports: {cards}; the same report to the same head again: {cardsAgain.Sum(x => x.again)}");
        Console.WriteLine($"   Chronicle lines naming the house: {lines}; the same line again, word for word: {linesAgain.Sum(x => x.again)} ({(lines == 0 ? "0" : F(100.0 * linesAgain.Sum(x => x.again) / lines))}%)");
        Console.WriteLine($"   Alerts: {news}; the same alert again, word for word: {newsAgain.Sum(x => x.again)} ({(news == 0 ? "0" : F(100.0 * newsAgain.Sum(x => x.again) / news))}%)");
        Console.WriteLine($"   Slights the house read: {slights} ({F(Decade(slights))} a decade); the same deed again in a game, whoever dealt it: {sameDeed} (the fewest years between two: {(deedGap < 0 ? "none" : deedGap.ToString())}); the same words again: {sameWords}");
        Console.WriteLine($"   Hearings before the house's bench: {hearings}; the same case again in a game, whichever house: {sameCase} (the fewest years between two: {(caseGap < 0 ? "none" : caseGap.ToString())}); one judge told the same way two years running: {tellingRunning}");
        foreach (var (title, list) in new[] { ("Reports that came again soonest (top 10)", cardsAgain.Take(10).Select(x => $"{x.what} ×{x.again}")),
                     ("Chronicle lines read again (top 12)", linesAgain.Take(12).Select(x => $"×{x.again} {Cut(x.what)}")),
                     ("Alerts read again (top 12)", newsAgain.Take(12).Select(x => $"×{x.again} {Cut(x.what)}")) })
        {
            var l = list.ToList(); Console.WriteLine($"   {title}: {l.Count}");
            foreach (var s in l) Console.WriteLine("      " + s);
        }
    }

    private static string Cut(string s) => s.Length > 150 ? s[..150] + "…" : s;

    /// <summary>The fewest years between two comings of one thing, over every thing's years; −1 where nothing came twice.</summary>
    private static int Gap(IEnumerable<IEnumerable<int>> years)
    {
        int gap = -1;
        foreach (var ys in years)
        {
            var o = ys.OrderBy(y => y).ToList();
            for (int i = 1; i < o.Count; i++) if (gap < 0 || o[i] - o[i - 1] < gap) gap = o[i] - o[i - 1];
        }
        return gap;
    }
}
