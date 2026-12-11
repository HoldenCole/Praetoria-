using System.Text;
using System.Text.RegularExpressions;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The chronicle as a book (the persona loop, round 3, the science-fiction reader's sixth wish: "a chronicle composed into years and lives:
/// one paragraph a year from the notable lines, and a page for a life at its end"). Each year of the house is a short paragraph in the third
/// person and the past tense, made from that year's notable lines: it leads with the year's weightiest fact (a death in the house, a birth,
/// a wedding, an office won or lost, a war, a conviction, a rank), gives the next few their own sentences, keeps the best line a report wrote
/// whole, joins the small things in one sentence, and ends with the Reach's own news of the year. Routine lines are left out; the full log is
/// the Chronicle's other tabs. A person is named in full the first time, by the given name after, and as he or she where a sentence would
/// name them twice. Read only; docs/WRITING.md, "The chronicle as a book".
/// </summary>
public static partial class ChronicleBook
{
    /// <summary>One year of the book: its number and numeral, its paragraph, the faces of those it is chiefly about (at most three), the
    /// fact it leads with (null for a year with nothing of note), and how many lines the history wrote in it.</summary>
    public sealed record YearPage(int Number, string Numeral, string Text, IReadOnlyList<string> Faces, Fact? Lead, int Written);

    /// <summary>The house the book is of: the player's.</summary>
    private static House? Own(World w) => w.Protagonist is { } p ? w.House(p.HouseId) : null;

    /// <summary>One year of the house's book.</summary>
    public static YearPage Year(World w, ContentDatabase c, int year) => Years(w, c, year, year).FirstOrDefault() ?? new YearPage(year, Roman(year), Quiet, Array.Empty<string>(), null, 0);

    /// <summary>The years from <paramref name="from"/> to <paramref name="to"/>, oldest first; a year in which nothing at all was written is
    /// left out.</summary>
    public static List<YearPage> Years(World w, ContentDatabase c, int from, int to)
    {
        var house = Own(w); var list = new List<YearPage>(); if (house == null) return list;
        var x = new Ctx(w, c, house);
        var byYear = w.History.Where(h => h.Turn >= Math.Max(1, from) && h.Turn <= to).GroupBy(h => h.Turn).ToDictionary(g => g.Key, g => (IReadOnlyList<HistoryEntry>)g.ToList());
        for (int y = Math.Max(1, from); y <= to; y++)
            if (byYear.TryGetValue(y, out var lines)) list.Add(Compose(x, y, lines));
        return list;
    }

    /// <summary>The paragraph of a year with nothing of note in it.</summary>
    public const string Quiet = "A quiet year: nothing of note was written of the house.";

    private static YearPage Compose(Ctx x, int year, IReadOnlyList<HistoryEntry> lines, List<Fact>? read = null)
    {
        var facts = read ?? Facts(x, year, lines);
        var own = facts.Where(f => f.Own && f.Weight >= MinorAt).ToList();
        var reach = facts.Where(f => !f.Own && f.Weight >= ReachAt).ToList();
        var lead = own.Concat(reach).OrderByDescending(f => f.Own ? f.Weight : f.Weight - ReachLess).ThenBy(f => f.Order).FirstOrDefault();
        var pen = new Pen(x.W, facts.SelectMany(f => f.Who).Concat(x.W.Characters.Values.Where(c => c.HouseId == x.Id).Select(c => c.Id)));
        var used = new HashSet<Fact>(); var faces = new List<string>();
        void Face(Fact f) { foreach (var id in f.Who) if (x.W.Char(id) != null && !faces.Contains(id) && faces.Count < 3) faces.Add(id); }
        int v = (int)(Hash(x.Id + ":" + year) % 4);
        if (lead == null) return new YearPage(year, Roman(year), Quiet, faces, null, lines.Count);

        // the lead: the death of a head is told with the seat's passing, in one sentence
        used.Add(lead); Face(lead);
        var partner = lead.Kind == DeathKind ? own.FirstOrDefault(f => f.Kind == SuccessionKind && f.Who.Count > 1 && f.Who[1] == lead.Who[0])
            : lead.Kind == SuccessionKind && lead.Who.Count > 1 ? own.FirstOrDefault(f => f.Kind == DeathKind && f.Who[0] == lead.Who[1]) : null;
        if (partner != null && !partner.Says.Contains("yielded", StringComparison.Ordinal))
        {
            var death = lead.Kind == DeathKind ? lead : partner; var heir = x.W.Char((lead.Kind == SuccessionKind ? lead : partner).Who[0]); var dead = x.W.Char(death.Who[0]);
            used.Add(partner); Face(partner);
            string rel = heir != null && dead != null ? Rel(x.W, dead, heir) : "";
            pen.Sentence(death.Says + ", and " + (rel.Length > 0 ? "{1}, " + rel + ", succeeded {0.him}" : "{1} succeeded {0.him} as head of the house"), new[] { death.Who[0], heir?.Id ?? "" });
        }
        else pen.Sentence(lead.Says, lead.Who);
        if (!lead.Own && !own.Any()) pen.Sentence("Nothing of note was written of the house", Array.Empty<string>());

        // the next of the house's own, each a sentence; then the best line a report wrote, whole
        var majors = own.Where(f => !used.Contains(f) && !f.Whole && f.Weight >= MajorAt).OrderByDescending(f => f.Weight).ThenBy(f => f.Order).ToList();
        foreach (var f in majors.Take(2)) { used.Add(f); Face(f); pen.Sentence(f.Says, f.Who); }
        var report = own.Where(f => f.Whole && !used.Contains(f)).OrderByDescending(f => f.Weight).ThenBy(f => f.Order).FirstOrDefault();
        if (report != null && !Repeats(x.W, pen, report)) { used.Add(report); Face(report); pen.Sentence(report.Says, report.Who); }

        // the small things of the house, joined; never one person twice in the sentence
        var minors = own.Where(f => !used.Contains(f) && !f.Whole).OrderByDescending(f => f.Weight).ThenBy(f => f.Order).ToList();
        var joined = Disjoint(minors, 3);
        if (joined.Count > 0) { foreach (var f in joined) used.Add(f); var (says, who) = Join(joined); pen.Sentence(MinorOpen[v] + says, who); }

        // the Reach's own news of the year
        var news = Disjoint(reach.Where(f => !used.Contains(f)).OrderByDescending(f => f.Weight).ThenBy(f => f.Order), 2);
        if (news.Count > 0) { var (says, who) = Join(news); pen.Sentence(ReachOpen[v] + says, who); }

        return new YearPage(year, Roman(year), pen.Text, faces, lead, lines.Count);
    }

    private static readonly string[] MinorOpen = { "Besides, ", "Of smaller things, ", "For the rest, ", "In lesser matters, " };
    private static readonly string[] ReachOpen = { "Beyond the house, ", "In the Reach, ", "Elsewhere, ", "Beyond its doors, " };

    /// <summary>Up to <paramref name="most"/> facts, heaviest first, no two of which name the same person, so a sentence that joins them
    /// names nobody twice.</summary>
    private static List<Fact> Disjoint(IEnumerable<Fact> facts, int most)
    {
        var list = new List<Fact>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in facts)
        {
            if (list.Count >= most) break;
            if (f.Who.Any(seen.Contains)) continue;
            list.Add(f); foreach (var id in f.Who) seen.Add(id);
        }
        return list;
    }

    /// <summary>Clauses joined as one: "A, B and C", the tokens of each moved past the people of those before it.</summary>
    private static (string says, List<string> who) Join(IReadOnlyList<Fact> facts)
    {
        var parts = new List<string>(); var who = new List<string>();
        foreach (var f in facts) { parts.Add(Shift(f.Says, who.Count)); who.AddRange(f.Who); }
        // a clause with a comma or a colon of its own is set off by semicolons, so the list still reads as a list
        bool marks = parts.Any(p => p.Contains(',') || p.Contains(':') || p.Contains(';'));
        string says = parts.Count == 1 ? parts[0] : marks ? string.Join("; ", parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
        return (says, who);
    }

    /// <summary>Whether a line a report wrote names someone twice in one of its sentences by the given name alone, which the pen cannot
    /// mend: the book leaves such a line out rather than say a name twice.</summary>
    private static bool Repeats(World w, Pen pen, Fact f)
    {
        foreach (var id in f.Who.Distinct())
        {
            if (w.Char(id) is not { } c) continue;
            string first = TextRenderer.First(c.Name);
            foreach (var sentence in Sentences(f.Says))
            {
                int tokens = Regex.Matches(sentence, @"\{" + f.Who.ToList().IndexOf(id) + @"(?:'s)?\}").Count;
                int bare = Regex.Matches(Regex.Replace(sentence, @"\{[^}]*\}", ""), @"(?<!House )\b" + Regex.Escape(first) + @"\b").Count;
                if (bare > 0 && tokens + bare > 1) return true;
            }
        }
        return false;
    }

    /// <summary>A text cut into its sentences at a full stop, a question or an exclamation mark followed by a space, outside speech.</summary>
    public static List<string> Sentences(string text)
    {
        var list = new List<string>(); var sb = new StringBuilder(); bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i]; sb.Append(ch);
            if (ch == '“') quoted = true; else if (ch == '”') quoted = false;
            bool end = (ch is '.' or '?' or '!' || (ch == '”' && i > 0 && text[i - 1] is '.' or '?' or '!')) && (i + 1 == text.Length || text[i + 1] == ' ');
            if (end && !quoted) { list.Add(sb.ToString().Trim()); sb.Clear(); }
        }
        if (sb.ToString().Trim().Length > 0) list.Add(sb.ToString().Trim());
        return list;
    }

    /// <summary>A year in Roman numerals, as the date plate shows it: "XXIII".</summary>
    public static string Roman(int n)
    {
        if (n <= 0 || n >= 4000) return n.ToString();
        var sb = new StringBuilder();
        foreach (var (v, s) in new (int, string)[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") })
            while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }

    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }

    /// <summary>
    /// Writes a paragraph from clauses with their people as tokens: a person's full name the first time the paragraph names them, the given
    /// name after (the full name again where two of the paragraph's people share a given name), and he or she, him or her, his or her where a
    /// sentence would name someone it has named already. A sentence opens with a capital and ends with a full stop.
    /// Tokens: {0} a name, {0's} a name's, {0.he} {0.him} {0.his} a pronoun, {0&amp;1} two names ("Corvin and Ysolde Castellan").
    /// </summary>
    public sealed class Pen
    {
        private readonly World _w; private readonly HashSet<string> _named = new(StringComparer.Ordinal), _here = new(StringComparer.Ordinal), _clash = new(StringComparer.Ordinal);
        private readonly List<string> _sentences = new();
        private static readonly Regex Token = new(@"\{(\d+)(?:&(\d+))?(?:\.(he|him|his))?('s)?\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <param name="cast">Everyone the paragraph may name: two of them who share a given name are named in full each time.</param>
        public Pen(World w, IEnumerable<string> cast)
        {
            _w = w;
            foreach (var g in cast.Distinct().Select(id => w.Char(id)).Where(c => c != null).GroupBy(c => TextRenderer.First(c!.Name)).Where(g => g.Count() > 1)) _clash.Add(g.Key);
        }

        /// <summary>The paragraph so far.</summary>
        public string Text => string.Join(" ", _sentences);
        /// <summary>Whether the paragraph has named someone.</summary>
        public bool HasNamed(string id) => _named.Contains(id);

        /// <summary>Write one sentence (or a line of several, kept whole) from a clause and its people.</summary>
        public string Sentence(string says, IReadOnlyList<string> who)
        {
            _here.Clear();
            var sb = new StringBuilder(); int at = 0;
            foreach (Match m in Token.Matches(says))
            {
                string before = says[at..m.Index];
                sb.Append(before);
                if (EndsSentence(sb)) _here.Clear();
                int i = int.Parse(m.Groups[1].Value); string id = i < who.Count ? who[i] : "";
                bool start = AtStart(sb);
                string text;
                if (m.Groups[2].Success) text = Pair(id, int.Parse(m.Groups[2].Value) < who.Count ? who[int.Parse(m.Groups[2].Value)] : "");
                else if (m.Groups[3].Success) text = PronounOf(id, m.Groups[3].Value);
                else text = Name(id, m.Groups[4].Success, Subject(sb));
                sb.Append(start ? Cap(text) : text);
                at = m.Index + m.Length;
            }
            sb.Append(says[at..]);
            string s = Cap(sb.ToString().Trim());
            if (s.Length > 0 && !(s.EndsWith('.') || s.EndsWith('?') || s.EndsWith('!') || s.EndsWith('”'))) s += ".";
            if (s.Length > 0) _sentences.Add(s);
            return s;
        }

        private string Name(string id, bool possessive, bool subject)
        {
            var c = _w.Char(id);
            if (c == null) return possessive ? id + "'s" : id;
            if (_here.Contains(id)) return possessive ? Pronoun.His(c) : subject ? Pronoun.He(c) : Pronoun.Him(c);
            string first = TextRenderer.First(c.Name);
            string name = _named.Contains(id) && !_clash.Contains(first) ? first : c.Name;
            _named.Add(id); _here.Add(id);
            return possessive ? name + "'s" : name;
        }

        private string PronounOf(string id, string form)
        {
            var c = _w.Char(id); if (c == null) return form == "his" ? "their" : form == "him" ? "them" : "they";
            return form == "he" ? Pronoun.He(c) : form == "him" ? Pronoun.Him(c) : Pronoun.His(c);
        }

        /// <summary>Two people: "Corvin and Ysolde Castellan" the first time, when they share a name; else each as a name.</summary>
        private string Pair(string a, string b)
        {
            var ca = _w.Char(a); var cb = _w.Char(b);
            if (ca != null && cb != null && !_named.Contains(a) && !_named.Contains(b) && !_here.Contains(a) && !_here.Contains(b))
            {
                int sa = ca.Name.IndexOf(' '), sb = cb.Name.IndexOf(' ');
                if (sa > 0 && sb > 0 && ca.Name[(sa + 1)..] == cb.Name[(sb + 1)..])
                { _named.Add(a); _named.Add(b); _here.Add(a); _here.Add(b); return ca.Name[..sa] + " and " + cb.Name; }
            }
            return Name(a, false, false) + " and " + Name(b, false, false);
        }

        private static bool AtStart(StringBuilder sb) { string s = sb.ToString().TrimEnd(); return s.Length == 0 || s.EndsWith('.') || s.EndsWith('?') || s.EndsWith('!') || s.EndsWith(".”"); }
        private static bool EndsSentence(StringBuilder sb) { string s = sb.ToString(); return s.EndsWith(". ") || s.EndsWith("? ") || s.EndsWith("! ") || s.EndsWith(".” "); }
        /// <summary>A pronoun in a name's place is the subject at the head of a sentence or a clause ("and he"), the object elsewhere.</summary>
        private static bool Subject(StringBuilder sb) { string s = sb.ToString().TrimEnd(); return AtStart(sb) || s.EndsWith(" and") || s.EndsWith(",") || s.EndsWith(";") || s.EndsWith(":"); }
        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    }
}
