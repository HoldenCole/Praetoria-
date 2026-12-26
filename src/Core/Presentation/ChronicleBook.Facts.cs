using System.Text.RegularExpressions;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What the book reads out of a year (docs/WRITING.md, "The chronicle as a book"): each line of the history that is a fact of note, as a
/// clause in the past tense with its people as tokens, weighed, and marked as the house's own or the rest of the Reach's. Deaths, births,
/// weddings, successions, offices, wars, convictions and ranks are read from the lines that write them and from the record of each life of
/// the house; the wars and battles of the house from the war ledger; a line a report wrote is kept whole. The navy's small business, the
/// decrees, companies, dues and fleet orders are routine and are not read at all. Read only.
/// </summary>
public static partial class ChronicleBook
{
    /// <summary>One fact of a year. <see cref="Says"/> is a clause in the past tense with no full stop, its people as tokens: {0} a name,
    /// {0's} a name's, {0.he} {0.him} {0.his} a pronoun, {0&amp;1} two names (see <see cref="Pen"/>). <see cref="Who"/> holds character ids, or
    /// a plain name where the person is not one of the world's. <see cref="Key"/> is what makes two facts the same fact.</summary>
    public sealed record Fact(string Kind, int Weight, string Says, IReadOnlyList<string> Who, bool Own, int Order, string Key = "", bool Whole = false);

    /// <summary>How much a fact weighs, heaviest first (the owner's order: deaths and births in the house, marriages, offices won and lost,
    /// wars declared and won, convictions, rank gained). A fact of the rest of the Reach is weighed <see cref="ReachLess"/> lighter when the
    /// year's lead is chosen; one under <see cref="MinorAt"/> is routine and is left out; the house's own from <see cref="MajorAt"/> has a
    /// sentence of its own, under it it is joined with the others.</summary>
    public const int DeathW = 100, SuccessionW = 98, GreatW = 95, WarW = 92, WorldW = 90, BirthW = 88, WedW = 86, OfficeW = 84, JudgedW = 82,
        RankW = 80, BattleW = 72, StepW = 60, AgeW = 50, ReportW = 45, MajorAt = 40, MinorAt = 8, ReachAt = 22, ReachLess = 15;

    public const string DeathKind = "death", SuccessionKind = "succession", BirthKind = "birth", WedKind = "wed", OfficeKind = "office", JudgedKind = "judged",
        RankKind = "rank", StepKind = "step", WarKind = "war", PeaceKind = "peace", BattleKind = "battle", WorldKind = "world", AgeKind = "age",
        ReportKind = "report", SlightKind = "slight", SuitKind = "suit", GreatKind = "great", CrisisKind = "crisis", MinorKind = "minor";

    private const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant;
    private static Regex R(string p) => new(p, Opt);

    /// <summary>What the book knows while it reads: the house, the people by their full names, and the records of the seat's passing and
    /// of the deaths of the house.</summary>
    private sealed class Ctx
    {
        public readonly World W; public readonly ContentDatabase C; public readonly House House; public readonly string Id, Said;
        public readonly Dictionary<string, Character> ByName = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Character>> _byFirst = new(StringComparer.Ordinal);
        public Ctx(World w, ContentDatabase c, House house)
        {
            W = w; C = c; House = house; Id = house.Id; Said = CourtshipSystem.HouseSaid(house);
            foreach (var p in w.Characters.Values.OrderByDescending(p => p.HouseId == house.Id).ThenByDescending(p => p.Alive).ThenBy(p => p.Id, StringComparer.Ordinal))
            {
                if (p.Name.Length == 0 || ByName.ContainsKey(p.Name)) continue;
                ByName[p.Name] = p;
                int sp = p.Name.IndexOf(' '); if (sp <= 0) continue;
                string first = p.Name[..sp]; if (!_byFirst.TryGetValue(first, out var l)) _byFirst[first] = l = new(); l.Add(p);
            }
            foreach (var l in _byFirst.Values) l.Sort((a, b) => b.Name.Length.CompareTo(a.Name.Length));
        }
        public Character? Who(string name) => ByName.TryGetValue(name.Trim(), out var c) ? c : null;
        public bool Mine(Character? c) => c != null && c.HouseId == Id;
        public bool OwnHouse(string name) => name == House.Name || name == Said;
        /// <summary>Everyone of the world named in full in a line, in the order they stand in it.</summary>
        public List<Character> In(string text)
        {
            var found = new List<(int at, Character c)>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            int i = 0;
            while (i < text.Length)
            {
                if (char.IsUpper(text[i]) && (i == 0 || !char.IsLetter(text[i - 1])))
                {
                    int end = i; while (end < text.Length && (char.IsLetter(text[end]) || text[end] is '\'' or '-')) end++;
                    string word = text[i..end];
                    if (_byFirst.TryGetValue(word, out var l))
                        foreach (var c in l)
                            if (string.CompareOrdinal(text, i, c.Name, 0, c.Name.Length) == 0 && (i + c.Name.Length == text.Length || !char.IsLetter(text[i + c.Name.Length])))
                            { if (seen.Add(c.Id)) found.Add((i, c)); i += c.Name.Length - 1; break; }
                    i = Math.Max(i + 1, end);
                    continue;
                }
                i++;
            }
            return found.OrderBy(x => x.at).Select(x => x.c).ToList();
        }
    }

    private static readonly Regex Dies = R(@"^(?<who>[^.:;]+?) (?:dies|died) at (?<age>\d+)\.$");
    private static readonly Regex Succeeds = R(@"^(?:(?<prev>[^;]+?) (?:yields|yielded) the seat; )?(?<who>[^;]+?) (?:succeeds|succeeded) as head of (?<house>.+?)\.$");
    private static readonly Regex Leads = R(@"^(?:(?<old>[^,]+?) (?:is|was) dead, and )?(?<who>[^,]+?) (?:now leads|led) (?<house>.+?)(?: now)?, as (?<why>.+?)\.$");
    private static readonly Regex Born = R(@"^A child, (?<child>[^,]+), (?:is|was) born to (?<a>.+?) and (?<b>[^.]+)\.$");
    private static readonly Regex Weds = R(@"^(?<a>[^.;]+?) of (?<ha>[^.;]+?) (?:weds|wed) (?<b>[^.;]+?) of (?<hb>[^.;,]+?)(?<rest>[,;].*)?\.$");
    private static readonly Regex Eloped = R(@"^(?<a>[^.;]+?) of (?<ha>[^.;]+?) and (?<b>[^.;]+?) of (?<hb>[^.;]+?) (?:have|had) married without anyone's leave\.$");
    private static readonly Regex ComesOfAge = R(@"^(?<who>[^:]+?) (?:comes|came) of age: [^,]+, bound for (?<where>[^.]+)\.$");
    private static readonly Regex Magistrates = R(@"^The Reach (?:elects|elected) its magistrates: (?<list>.+)\.$");
    private static readonly Regex Consuls = R(@"^The Senate (?:elects|elected) its consuls: (?<list>.+?)\.(?: Also standing: (?<also>.+?)\.)?$");
    private static readonly Regex Suffect = R(@"^The Senate (?:elects|elected) a suffect consul: (?<who>.+?) of (?<house>.+?) as (?<chair>.+?), with \d+\.$");
    private static readonly Regex Commissioned = R(@"^(?<who>[^.,]+?) (?:is|was) commissioned (?<office>[^.]+)\.$");
    private static readonly Regex TookMoney = R(@"^It (?:comes|came) out that (?<who>.+?) of (?<house>House [^,]+), (?<office>\w+), took money in office\. .+? may not stand again for (?<n>\d+) years\.$");
    private static readonly Regex Charged = R(@"(?:^(?<by>.+?) (?:charges|charged) (?<who>.+?) of (?<house>[^,]+), who |^The charge (?<by>.+?) brought against (?<who>.+?) of (?<house>[^,]+), who )");
    private static readonly Regex Proved = R(@"(?:finds|found) it proved");
    private static readonly Regex LetGo = R(@" (?:lets|let) (?<who>.+?) go[.,]");
    private static readonly Regex BarYears = R(@"may not stand for (?<n>\d+) years");
    private static readonly Regex Suit = R(@"^(?<judge>[^,]+), praetor, (?:finds|found) for (?<win>.+?) against (?<lose>.+?)(?:, against the plain reading of the law)?\. (?<payer>.+?) (?:pays|paid) (?<sum>[\d,]+) credits\.$");
    private static readonly Regex Granted = R(@"^(?<who>.+?) (?:is|was) (?:GRANTED|granted) the (?:rank|title) of (?<rank>.+?)(?: by vote of the Senate, (?<f>\d+) to (?<a>\d+)| by (?<by>.+?))?\.$");
    private static readonly Regex Refused = R(@"^The Senate (?:throws|threw) it out, (?<f>\d+) to (?<a>\d+): (?<house>.+?) (?:petitions|petitioned) the Senate that .+? be raised to the rank of (?<rank>.+?)\.$");
    private static readonly Regex Censure = R(@"^The Senate (?<v>throws it out|threw it out|carries it|carried it), (?<f>\d+) to (?<a>\d+): (?<by>.+?) (?:moves|moved) that the Senate censure (?<t>.+?) for ");
    private static readonly Regex ReachWar = R(@"^The Reach (?:is|was) at war with (?<n>.+?), on the motion of (?<h>[^.]+)\.");
    private static readonly Regex ReachPeace = R(@"^(?:A white peace with (?<n>[^:]+):|The fleets (?:come|came) home: the Senate's peace with (?<n2>.+?) (?:is|was) made\.)");
    private static readonly Regex CrisisOut = R(@"^Crisis: (?<what>.+?) (?:breaks|broke) out(?: at the hand of (?<who>.+?))?\.$");
    private static readonly Regex Destroyed = R(@"^(?<fleet>.+?) (?:is|was) destroyed\.$");
    private static readonly Regex Wanted = R(@"^(?<who>.+?) (?:has|had) what (?:he|she|they) wanted: (?<what>.+?)\.");
    private static readonly Regex Ill = R(@"^(?<who>.+?) (?:is|was) ill\.$");
    private static readonly Regex Toll = R(@"^The years (?:take|took) their toll: (?<who>.+?)'s (?<what>\w+) (?:dulls?|dulled)\.$");
    private static readonly Regex Hand = R(@"^(?<s>.+?) of (?<h>.+?) (?:asks|asked) for the hand of (?<who>.+?)\.");
    private static readonly Regex Courts = R(@"^(?<who>.+?) (?:has|had) begun, of (?:his|her|their) own accord, to pay court to (?<t>.+?) of (?<h>.+?)\.$");
    private static readonly Regex Leave = R(@"^(?<who>.+?) (?:asks|asked) (?<head>.+?)'s leave to marry (?<t>.+?) of (?<h>.+?)\.$");
    private static readonly Regex StruckOut = R(@"^(?<head>.+?) (?:strikes|struck) (?<who>.+?) out of the line of (?<h>[^:]+): ");
    private static readonly Regex Governs = R(@"^(?<who>.+?) (?:has|had) taken up the governing of (?<w>.+?), which had no governor\.$");
    private static readonly Regex Commands = R(@"^(?<who>.+?) (?:has|had) taken command of (?<f>.+?), which had no admiral\.$");
    private static readonly Regex Invested = R(@"^(?<who>.+?) (?:is invested as|was invested as|was given the(?= Order of the Burning Lance| Grand Admiralty)|was made(?= Keeper of| Voice of| Shield of| Peacemaker of| Protector of)) (?<h>.+?)\.$");
    private static readonly Regex Absent = R(@"^(?<who>.+?) (?:has|had) (?:still )?not been seen in the Senate");
    private static readonly Regex Rolls = R(@"^The name of (?<h>.+?) (?:passes|passed) out of the rolls of the Reach");
    private static readonly Regex Crosses = R(@"^(?<who>.+?) of (?<h>.+?) (?:CROSSES|CROSSED) THE LINE\.");
    private static readonly Regex Powers = R(@"^THE SENATE (?:VOTES|VOTED) EMERGENCY POWERS to (?<who>.+?) of (?<h>.+?), for (?<why>.+?), until year");
    private static readonly Regex ForLife = R(@"^THE SENATE (?:VOTES|VOTED) (?<who>.+?) THE EMERGENCY POWERS FOR LIFE\.");
    private static readonly Regex Standard = R(@"^(?<who>.+?) of (?<h>.+?) (?:RAISES|RAISED) A STANDARD AGAINST THE THRONE\.");
    private static readonly Regex Seizes = R(@"^(?<who>.+?) (?:SEIZES|SEIZED) THE THRONE\.");
    private static readonly Regex Proclaims = R(@"^(?<who>.+?) (?:PROCLAIMS|PROCLAIMED) THE IMPERIUM");
    private static readonly Regex Empty = R(@"^The throne (?:stands|stood) empty, and (?<who>.+?) (?:takes|took) it\.$");
    private static readonly Regex Broken = R(@"^The rising of (?<who>.+?) (?:is|was) broken: ");
    private static readonly Regex MarchOver = R(@"^The march on the capital (?:is|was) over: ");
    private static readonly Regex Triumph = R(@"^(?<who>.+?) of (?<h>.+?) (?:rides|rode) in triumph through the capital\.");
    private static readonly Regex Invades = R(@"^(?<n>.+?) (?:invades|invaded) the Reach ");
    private static readonly Regex Beaten = R(@"^The invasion of (?<n>.+?) (?:is|was) beaten: ");
    private static readonly Regex Declared = R(@"^.+ declared war on (?:the )?House [^.,]+\.$");
    private static readonly Regex YouWord = R(@"\b[Yy]ou(?:r|rs|rself)?\b");

    /// <summary>Whether a text speaks to the player ("you", "your"): the book is third person, and leaves such a line out.</summary>
    public static bool SaysYou(string text) => YouWord.IsMatch(text);

    /// <summary>The facts of one year of the house's book, in the order the history wrote them, with the same fact said once.</summary>
    private static List<Fact> Facts(Ctx x, int year, IReadOnlyList<HistoryEntry> lines)
    {
        var list = new List<Fact>(); int order = 0;
        foreach (var h in lines)
        {
            order++;
            if (SaysYou(h.Text)) continue;
            if (h.EventId != null) { if (Report(x, h, order) is { } r) list.Add(r); continue; }
            foreach (var f in Read(x, year, h.Text, order)) list.Add(f);
        }
        Deeds(x, year, list, ref order);
        Wars(x, year, list, ref order);
        // the same fact said once, at its heaviest: a death read from its line and from the seat's passing, an office from its count and
        // from the life it went into
        return list.Where(f => f.Key.Length == 0).Concat(list.Where(f => f.Key.Length > 0).GroupBy(f => f.Key).Select(g => g.OrderByDescending(f => f.Weight).ThenBy(f => f.Order).First()))
            .OrderBy(f => f.Order).ToList();
    }

    /// <summary>A line a report wrote: the house's own, kept whole, its people as tokens. A set piece weighs a little more.</summary>
    private static Fact? Report(Ctx x, HistoryEntry h, int order)
    {
        var people = x.In(h.Text);
        int wgt = ReportW + (x.C.Event(h.EventId!)?.Tier == EventTier.Setpiece ? 5 : 0);
        return new Fact(ReportKind, wgt, Tokens(h.Text.TrimEnd('.', ' '), people), people.Select(p => p.Id).ToList(), true, order, Whole: true);
    }

    /// <summary>A text with the full names of its people as tokens, a name's possessive as {i's}.</summary>
    private static string Tokens(string text, IReadOnlyList<Character> people)
    {
        for (int i = 0; i < people.Count; i++)
            text = text.Replace(people[i].Name + "'s", "{" + i + "'s}", StringComparison.Ordinal).Replace(people[i].Name, "{" + i + "}", StringComparison.Ordinal);
        return text;
    }

    private static IEnumerable<Fact> Read(Ctx x, int year, string t, int order)
    {
        if (Declared.IsMatch(t)) yield break;   // the war itself is the line (Wars): "The house declared war on House Marrow. Ilan Corvane declared war on House Marrow."
        var w = x.W; Match m;
        if ((m = Dies.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (c == null) yield break;
            if (x.Mine(c))
            {
                bool head = w.Successions.Any(s => s.DeceasedId == c.Id && s.Cause == "death") || (w.IsDynastyDead && c.Id == w.ProtagonistId);
                string how = HowDied(w, c, year);
                yield return new Fact(DeathKind, DeathW, (head ? "{0}, head of the house, died at " : "{0} died at ") + m.Groups["age"].Value + (how.Length > 0 ? ", " + how : ""), new[] { c.Id }, true, order, "death:" + c.Id);
            }
            yield break;
        }
        if ((m = Succeeds.Match(t)).Success)
        {
            if (!x.OwnHouse(m.Groups["house"].Value)) yield break;
            var heir = x.Who(m.Groups["who"].Value); if (heir == null) yield break;
            var rec = w.Successions.LastOrDefault(s => s.HeirId == heir.Id);
            var prev = rec != null && rec.DeceasedId.Length > 0 ? w.Char(rec.DeceasedId) : m.Groups["prev"].Success ? x.Who(m.Groups["prev"].Value) : null;
            bool yielded = rec?.Cause == "abdication" || m.Groups["prev"].Success;
            string rel = prev != null ? Rel(w, prev, heir) : "";
            yield return prev == null ? new Fact(SuccessionKind, SuccessionW, "{0} succeeded as head of the house", new[] { heir.Id }, true, order, "succession:" + heir.Id)
                : yielded ? new Fact(SuccessionKind, SuccessionW, "{1} yielded the seat in life to " + (rel.Length > 0 ? rel + ", " : "") + "{0}", new[] { heir.Id, prev.Id }, true, order, "succession:" + heir.Id)
                : new Fact(SuccessionKind, SuccessionW, (rel.Length > 0 ? "{0}, " + rel + ", " : "{0} ") + "succeeded {1.him} as head of the house", new[] { heir.Id, prev.Id }, true, order, "succession:" + heir.Id);
            yield break;
        }
        if ((m = Leads.Match(t)).Success)
        {
            if (x.OwnHouse(m.Groups["house"].Value)) yield break;
            var who = x.Who(m.Groups["who"].Value); var old = m.Groups["old"].Success ? x.Who(m.Groups["old"].Value) : null; if (who == null) yield break;
            yield return old != null && old.Name == who.Name ? new Fact(SuccessionKind, 26, "another of the name of {0} took up the headship of " + m.Groups["house"].Value + " on {0's} death", new[] { old.Id }, false, order)
                : old != null ? new Fact(SuccessionKind, 26, "{0} took up the headship of " + m.Groups["house"].Value + " on {1's} death", new[] { who.Id, old.Id }, false, order)
                : new Fact(SuccessionKind, 20, "{0} took up the headship of " + m.Groups["house"].Value, new[] { who.Id }, false, order);
            yield break;
        }
        if ((m = Born.Match(t)).Success)
        {
            var child = x.Who(m.Groups["child"].Value); var a = x.Who(m.Groups["a"].Value); var b = x.Who(m.Groups["b"].Value);
            if (child == null || a == null || b == null || !(x.Mine(child) || x.Mine(a) || x.Mine(b))) yield break;
            string word = child.Sex == "female" ? "daughter" : child.Sex == "male" ? "son" : "child";
            yield return new Fact(BirthKind, BirthW, $"{Counted.A(word)}, {{0}}, was born to {{1&2}}", new[] { child.Id, a.Id, b.Id }, true, order, "birth:" + child.Id);
            yield break;
        }
        if ((m = Weds.Match(t)).Success || (m = Eloped.Match(t)).Success)
        {
            var a = x.Who(m.Groups["a"].Value); var b = x.Who(m.Groups["b"].Value); if (a == null || b == null) yield break;
            bool aOurs = x.OwnHouse(m.Groups["ha"].Value) || x.Mine(a), bOurs = x.OwnHouse(m.Groups["hb"].Value) || x.Mine(b);
            if (!aOurs && !bOurs) yield break;
            var (ours, theirs, theirHouse) = aOurs ? (a, b, m.Groups["hb"].Value) : (b, a, m.Groups["ha"].Value);
            bool eloped = t.Contains("without anyone's leave", StringComparison.Ordinal);
            string rest = m.Groups["rest"].Success ? m.Groups["rest"].Value : "";
            bool love = rest.StartsWith(", and ", StringComparison.Ordinal) || rest.Contains("for love", StringComparison.Ordinal);
            string of = aOurs && bOurs ? "" : " of " + theirHouse;
            yield return new Fact(WedKind, WedW, "{0} married {1}" + of + (eloped ? ", without the leave of either house" : love ? ", for love" : ""), new[] { ours.Id, theirs.Id }, true, order, "wed:" + ours.Id);
            yield break;
        }
        if ((m = ComesOfAge.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (!x.Mine(c)) yield break;
            yield return new Fact(AgeKind, AgeW, "{0} came of age, bound for " + m.Groups["where"].Value, new[] { c!.Id }, true, order, "age:" + c.Id);
            yield break;
        }
        if ((m = Magistrates.Match(t)).Success)
        {
            bool any = false;
            foreach (var part in m.Groups["list"].Value.Split("; "))
            {
                int sp = part.IndexOf(' '); if (sp <= 0) continue;
                string rung = Singular(part[..sp]);
                foreach (Match n in Regex.Matches(part[(sp + 1)..], @"(?<name>[^,(]+?) \(\d+\)"))
                    if (x.Who(n.Groups["name"].Value) is { } c && x.Mine(c)) { any = true; yield return new Fact(OfficeKind, OfficeW, "{0} was elected " + rung, new[] { c.Id }, true, order, "office:" + c.Id + ":" + rung.ToLowerInvariant()); }
            }
            if (!any) yield return new Fact(OfficeKind, 6, "the Reach elected its magistrates", Array.Empty<string>(), false, order);
            yield break;
        }
        if ((m = Consuls.Match(t)).Success)
        {
            var chairs = Regex.Matches(m.Groups["list"].Value, @"(?<h>.+?) \(\d+\) as (?<chair>[^,]+)(?:, |$)").Select(n => (h: n.Groups["h"].Value, chair: n.Groups["chair"].Value)).ToList();
            var mine = chairs.FirstOrDefault(c => x.OwnHouse(c.h));
            if (mine.h != null) { yield return new Fact(OfficeKind, OfficeW - 1, "the Senate gave the house the chair of " + Counted.Lower(mine.chair), Array.Empty<string>(), true, order, "consul"); yield break; }
            if (m.Groups["also"].Success && Regex.IsMatch(m.Groups["also"].Value, Regex.Escape(x.House.Name) + @" \(\d+\)"))
                yield return new Fact(OfficeKind, 62, "the house stood for the consulship and was not chosen", Array.Empty<string>(), true, order, "consul");
            if (chairs.Count > 0) yield return new Fact(OfficeKind, 30, "the Senate chose " + Counted.Mid(chairs[0].h) + (chairs.Count > 1 ? " and " + Counted.Mid(chairs[1].h) : "") + " as its consuls", Array.Empty<string>(), false, order);
            yield break;
        }
        if ((m = Suffect.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (c == null) yield break;
            yield return x.Mine(c) ? new Fact(OfficeKind, OfficeW, "{0} was chosen " + Counted.Lower(m.Groups["chair"].Value) + " in an empty chair", new[] { c.Id }, true, order, "consul")
                : new Fact(OfficeKind, 22, "the Senate filled an empty consul's chair with {0} of " + m.Groups["house"].Value, new[] { c.Id }, false, order);
            yield break;
        }
        if ((m = Commissioned.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (c == null) yield break;
            string office = m.Groups["office"].Value;
            if (x.Mine(c)) yield return new Fact(OfficeKind, OfficeW, "{0} was made " + office, new[] { c.Id }, true, order, office.Contains("Consul", StringComparison.Ordinal) ? "consul" : "office:" + c.Id + ":" + office);
            else if (office.Contains("Speaker", StringComparison.Ordinal)) yield return new Fact(OfficeKind, 22, "{0} was made " + office, new[] { c.Id }, false, order);
            yield break;
        }
        if ((m = TookMoney.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (c == null) yield break;
            if (x.Mine(c)) yield return new Fact(OfficeKind, OfficeW, "{0} was found to have taken money as " + m.Groups["office"].Value + ", and was put out of office for " + Counted.Years(int.Parse(m.Groups["n"].Value)), new[] { c.Id }, true, order, "office_lost:" + c.Id);
            yield break;
        }
        if ((m = Charged.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (c == null) yield break;
            string by = m.Groups["by"].Value; bool proved = Proved.IsMatch(t), let = LetGo.IsMatch(t); if (!proved && !let) yield break;
            var bar = BarYears.Match(t);
            if (x.Mine(c))
                yield return proved ? new Fact(JudgedKind, JudgedW, "{0} was convicted on the charge " + Counted.Mid(by) + " brought" + (bar.Success ? ", and barred from office for " + Counted.Years(int.Parse(bar.Groups["n"].Value)) : ""), new[] { c.Id }, true, order, "judged:" + c.Id)
                    : new Fact(JudgedKind, 70, "{0} was acquitted of the charge " + Counted.Mid(by) + " brought", new[] { c.Id }, true, order, "judged:" + c.Id);
            else if (x.OwnHouse(by)) yield return new Fact(JudgedKind, 42, proved ? "the house's charge against {0} of " + m.Groups["house"].Value + " was found proved" : "the house's charge against {0} of " + m.Groups["house"].Value + " failed", new[] { c.Id }, true, order, "judged:" + c.Id);
            yield break;
        }
        if ((m = Suit.Match(t)).Success)
        {
            string win = m.Groups["win"].Value, lose = m.Groups["lose"].Value, sum = m.Groups["sum"].Value;
            if (x.OwnHouse(lose)) yield return new Fact(SuitKind, 24, Counted.Mid(win) + " won a suit against the house for " + sum + " credits", Array.Empty<string>(), true, order);
            else if (x.OwnHouse(win)) yield return new Fact(SuitKind, 24, "the house won a suit against " + Counted.Mid(lose) + " for " + sum + " credits", Array.Empty<string>(), true, order);
            else if (x.Who(m.Groups["judge"].Value) is { } judge && x.Mine(judge)) yield return new Fact(SuitKind, 12, "{0} sat in judgement as praetor", new[] { judge.Id }, true, order, "bench:" + judge.Id);
            yield break;
        }
        if ((m = Granted.Match(t)).Success)
        {
            string who = m.Groups["who"].Value, rank = m.Groups["rank"].Value; var c = x.Who(who);
            bool own = x.OwnHouse(who) || x.Mine(c);
            string vote = m.Groups["f"].Success ? " by " + m.Groups["f"].Value + " votes to " + m.Groups["a"].Value : "";
            yield return own ? new Fact(RankKind, RankW, "the house was raised to the rank of " + rank + vote, Array.Empty<string>(), true, order, "rank")
                : new Fact(RankKind, 24, (c != null ? Counted.Mid(w.House(c.HouseId)?.Name ?? who) : Counted.Mid(who)) + " was raised to the rank of " + rank, Array.Empty<string>(), false, order);
            yield break;
        }
        if ((m = Refused.Match(t)).Success)
        {
            if (x.OwnHouse(m.Groups["house"].Value)) yield return new Fact(RankKind, 58, "the Senate refused to raise the house to " + m.Groups["rank"].Value + " by " + m.Groups["f"].Value + " votes to " + m.Groups["a"].Value, Array.Empty<string>(), true, order, "rank");
            yield break;
        }
        if ((m = Censure.Match(t)).Success)
        {
            if (!x.OwnHouse(m.Groups["t"].Value)) yield break;
            bool carried = m.Groups["v"].Value is "carries it" or "carried it"; string by = Counted.Whose(Counted.Mid(m.Groups["by"].Value));
            yield return carried ? new Fact(JudgedKind, 76, "the Senate censured the house on " + by + " motion by " + m.Groups["f"].Value + " votes to " + m.Groups["a"].Value, Array.Empty<string>(), true, order, "censure")
                : new Fact(JudgedKind, 44, "the Senate threw out " + by + " motion to censure the house by " + m.Groups["f"].Value + " votes to " + m.Groups["a"].Value, Array.Empty<string>(), true, order, "censure");
            yield break;
        }
        if ((m = ReachWar.Match(t)).Success)
        {
            bool own = x.OwnHouse(m.Groups["h"].Value);
            yield return new Fact(WarKind, own ? WarW : 60, "the Reach went to war with " + Counted.Mid(m.Groups["n"].Value) + (own ? ", on the house's motion" : " on " + Counted.Whose(Counted.Mid(m.Groups["h"].Value)) + " motion"), Array.Empty<string>(), own, order, "reachwar");
            yield break;
        }
        if ((m = ReachPeace.Match(t)).Success)
        {
            string n = m.Groups["n"].Success ? m.Groups["n"].Value : m.Groups["n2"].Value;
            yield return new Fact(PeaceKind, 55, "the Reach made peace with " + Counted.Mid(n), Array.Empty<string>(), false, order, "reachpeace");
            yield break;
        }
        if ((m = Invades.Match(t)).Success) { yield return new Fact(WarKind, 62, Counted.Mid(m.Groups["n"].Value) + " invaded the Reach", Array.Empty<string>(), false, order, "invasion"); yield break; }
        if ((m = Beaten.Match(t)).Success) { yield return new Fact(PeaceKind, 55, "the invasion of " + Counted.Mid(m.Groups["n"].Value) + " was beaten", Array.Empty<string>(), false, order, "invasion"); yield break; }
        if ((m = CrisisOut.Match(t)).Success)
        {
            var c = m.Groups["who"].Success ? x.Who(m.Groups["who"].Value) : null; string what = m.Groups["what"].Value;
            if (c != null && x.Mine(c)) yield return new Fact(CrisisKind, 70, what + " broke out at the hand of {0}", new[] { c.Id }, true, order);
            else yield return new Fact(CrisisKind, 40, what + " broke out" + (c != null ? " at the hand of {0}" : ""), c != null ? new[] { c.Id } : Array.Empty<string>(), false, order);
            yield break;
        }
        if ((m = Destroyed.Match(t)).Success)
        {
            string fleet = m.Groups["fleet"].Value;
            bool own = w.Fleets.Values.Any(f => f.Name == fleet && f.OwnerId == x.Id) || fleet.Contains(x.House.Name.Replace("House ", ""), StringComparison.Ordinal);
            if (own) yield return new Fact(BattleKind, 74, "the house lost " + Counted.Mid(fleet) + ", destroyed", Array.Empty<string>(), true, order);
            yield break;
        }
        if ((m = Rolls.Match(t)).Success) { yield return new Fact(GreatKind, 34, "the name of " + m.Groups["h"].Value + " passed out of the rolls of the Reach", Array.Empty<string>(), false, order); yield break; }
        if (Great(x, t, order) is { } g) { yield return g; yield break; }
        if ((m = Wanted.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (!x.Mine(c)) yield break;
            yield return new Fact(MinorKind, 42, "{0} had what {0.he} had wanted: " + m.Groups["what"].Value, new[] { c!.Id }, true, order, "fulfilled:" + c.Id);
            yield break;
        }
        if ((m = StruckOut.Match(t)).Success)
        {
            var who = x.Who(m.Groups["who"].Value); var head = x.Who(m.Groups["head"].Value); if (who == null || head == null) yield break;
            if (x.Mine(who)) yield return new Fact(MinorKind, 60, "{1} struck {0} out of the line", new[] { who.Id, head.Id }, true, order, "struck:" + who.Id);
            yield break;
        }
        if ((m = Invested.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); if (!x.Mine(c)) yield break;
            string honour = m.Groups["h"].Value;
            yield return new Fact(MinorKind, 48, "{0} was " + (honour.StartsWith("The ", StringComparison.Ordinal) ? "given " + Counted.Mid(honour) : honour.StartsWith("Order ", StringComparison.Ordinal) || honour == "Grand Admiralty" ? "given the " + honour : "made " + honour), new[] { c!.Id }, true, order, "honour:" + c.Id);
            yield break;
        }
        if ((m = Ill.Match(t)).Success) { var c = x.Who(m.Groups["who"].Value); if (x.Mine(c)) yield return new Fact(MinorKind, 9, "{0} fell ill", new[] { c!.Id }, true, order, "ill:" + c.Id); yield break; }
        if ((m = Toll.Match(t)).Success) { var c = x.Who(m.Groups["who"].Value); if (x.Mine(c)) yield return new Fact(MinorKind, 9, "the years began to tell on {0}", new[] { c!.Id }, true, order, "toll:" + c.Id); yield break; }
        if ((m = Hand.Match(t)).Success)
        {
            var s = x.Who(m.Groups["s"].Value); var c = x.Who(m.Groups["who"].Value); if (s == null || !x.Mine(c)) yield break;
            yield return new Fact(MinorKind, 14, "{0} of " + m.Groups["h"].Value + " asked for {1's} hand", new[] { s.Id, c!.Id }, true, order, "hand:" + c.Id);
            yield break;
        }
        if ((m = Courts.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); var o = x.Who(m.Groups["t"].Value); if (!x.Mine(c) || o == null) yield break;
            yield return new Fact(MinorKind, 15, "{0} began to court {1} of " + m.Groups["h"].Value, new[] { c!.Id, o.Id }, true, order, "court:" + c.Id);
            yield break;
        }
        if ((m = Leave.Match(t)).Success)
        {
            var c = x.Who(m.Groups["who"].Value); var o = x.Who(m.Groups["t"].Value); if (!x.Mine(c) || o == null) yield break;
            yield return new Fact(MinorKind, 16, "{0} asked leave to marry {1} of " + m.Groups["h"].Value, new[] { c!.Id, o.Id }, true, order, "court:" + c.Id);
            yield break;
        }
        if ((m = Governs.Match(t)).Success) { var c = x.Who(m.Groups["who"].Value); if (x.Mine(c)) yield return new Fact(MinorKind, 14, "{0} took up the governing of " + m.Groups["w"].Value, new[] { c!.Id }, true, order); yield break; }
        if ((m = Commands.Match(t)).Success) { var c = x.Who(m.Groups["who"].Value); if (x.Mine(c)) yield return new Fact(MinorKind, 16, "{0} took command of " + Counted.Mid(m.Groups["f"].Value), new[] { c!.Id }, true, order); yield break; }
        if ((m = Absent.Match(t)).Success) { var c = x.Who(m.Groups["who"].Value); if (x.Mine(c)) yield return new Fact(MinorKind, 10, "{0} was not seen in the Senate", new[] { c!.Id }, true, order, "absent:" + c.Id); yield break; }
        // a slight: one of the world's people does a small cruelty to another, and says something about it. The deed before the speech,
        // to its first comma, is the clause ("Maren Oriel seated Corvin Castellan below the salt at a feast")
        int q = t.IndexOf('“');
        if (q > 0)
        {
            var people = x.In(t[..q]);
            if (people.Count >= 2 && t.StartsWith(people[0].Name, StringComparison.Ordinal) && (x.Mine(people[0]) || x.Mine(people[1])))
            {
                string deed = t[..q].Trim().TrimEnd('.'); int comma = deed.IndexOf(", ", StringComparison.Ordinal); if (comma > 0) deed = deed[..comma];
                var two = people.Take(2).ToList(); deed = Tokens(deed, two);
                if (deed.StartsWith("{0}", StringComparison.Ordinal) && deed.Contains("{1", StringComparison.Ordinal))
                    yield return new Fact(SlightKind, x.Mine(people[1]) ? 12 : 10, deed, two.Select(p => p.Id).ToList(), true, order, "slight:" + people[0].Id + ":" + people[1].Id);
            }
        }
    }

    /// <summary>The great turns of the Reach, each a line in capitals or close to it: a general over the line, the emergency powers, a
    /// standard raised against the throne, the throne taken or proclaimed, a triumph.</summary>
    private static Fact? Great(Ctx x, string t, int order)
    {
        Match m;
        Fact Of(string says, Character? c, string? house = null, int weight = GreatW)
        {
            bool own = x.Mine(c) || (house != null && x.OwnHouse(house));
            return new Fact(GreatKind, own ? weight : weight - 5, says, c != null ? new[] { c.Id } : Array.Empty<string>(), own, order);
        }
        Character? Up(string name) => x.Who(name) ?? x.ByName.Values.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        if ((m = Crosses.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of(c != null ? "{0} crossed the line, and turned the fleets toward the capital" : m.Groups["who"].Value + " crossed the line, and turned the fleets toward the capital", c, m.Groups["h"].Value); }
        if ((m = Powers.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of((c != null ? "the Senate voted {0}" : "the Senate voted " + m.Groups["who"].Value) + " the emergency powers, for " + m.Groups["why"].Value, c, m.Groups["h"].Value, 90); }
        if ((m = ForLife.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of((c != null ? "the Senate voted {0}" : "the Senate voted " + m.Groups["who"].Value) + " the emergency powers for life, and the Republic ended by its own vote", c); }
        if ((m = Standard.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of((c != null ? "{0} of " : m.Groups["who"].Value + " of ") + m.Groups["h"].Value + " raised a standard against the throne", c, m.Groups["h"].Value, 90); }
        if ((m = Seizes.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of(c != null ? "{0} seized the throne" : Counted.Mid(m.Groups["who"].Value) + " seized the throne", c, m.Groups["who"].Value); }
        if ((m = Proclaims.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of(c != null ? "{0} proclaimed the Imperium, and the houses of the Reach knelt" : Counted.Mid(m.Groups["who"].Value) + " proclaimed the Imperium, and the houses of the Reach knelt", c, m.Groups["who"].Value); }
        if ((m = Empty.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of(c != null ? "{0} took the empty throne" : m.Groups["who"].Value + " took the empty throne", c, null, 90); }
        if ((m = Broken.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of(c != null ? "the rising of {0} was broken" : "the rising of " + m.Groups["who"].Value + " was broken", c, null, 80); }
        if (MarchOver.IsMatch(t)) return Of("the march on the capital failed, and the Republic stood", null, null, 85);
        if ((m = Triumph.Match(t)).Success) { var c = Up(m.Groups["who"].Value); return Of("{0} of " + m.Groups["h"].Value + " rode in triumph through the capital", c, m.Groups["h"].Value, 75); }
        return null;
    }

    /// <summary>The deeds of the house's people in the year, from the record of each life (docs/LIFE.md): a rank, an office, a victory, a
    /// wound, what they had wanted. Each deed is a clause already ("Rose to Admiral."), and is said with its doer's name before it.</summary>
    private static void Deeds(Ctx x, int year, List<Fact> list, ref int order)
    {
        foreach (var c in x.W.Characters.Values.Where(c => c.HouseId == x.Id && c.Life != null).OrderBy(c => c.Id, StringComparer.Ordinal))
            foreach (var d in c.Life!.Deeds.Where(d => d.Turn == year))
            {
                if (SaysYou(d.Text) || d.Text.Length < 3) continue;
                var (w, key) = DeedWeight(c, d); if (w < MinorAt) continue;
                string text = d.Text.TrimEnd('.', ' ');
                text = text.StartsWith("Elected ", StringComparison.Ordinal) ? "was elected " + text[8..] : text.StartsWith("Wounded ", StringComparison.Ordinal) ? "was wounded " + text[8..]
                    : text.StartsWith("Caught ", StringComparison.Ordinal) ? "was caught " + text[7..] : text.StartsWith("Made ", StringComparison.Ordinal) ? "was made " + text[5..]
                    : text.StartsWith("Given ", StringComparison.Ordinal) ? "was given " + text[6..] : text.StartsWith("Named ", StringComparison.Ordinal) ? "was named " + text[6..]
                    : char.ToLowerInvariant(text[0]) + text[1..];
                var people = new List<Character> { c }; people.AddRange(x.In(text).Where(p => p.Id != c.Id));
                string says = "{0} " + Shift(Tokens(text, people.Skip(1).ToList()), 1);
                string kind = key.StartsWith("judged:", StringComparison.Ordinal) ? JudgedKind : d.Kind == "rank" ? StepKind : key.StartsWith("office:", StringComparison.Ordinal) ? OfficeKind : d.Kind is "wed" or "love" ? WedKind : MinorKind;
                list.Add(new Fact(kind, w, says, people.Select(p => p.Id).ToList(), true, ++order, key));
            }
    }

    /// <summary>What a deed weighs in the book, and the key that makes it the same fact as a line of the history ("" for none). The work of
    /// an office year by year (a judge's rulings, the year's returns) is routine and weighs nothing.</summary>
    private static (int weight, string key) DeedWeight(Character c, Deed d)
    {
        string t = d.Text, id = c.Id;
        bool Starts(string s) => t.StartsWith(s, StringComparison.Ordinal);
        bool Has(string s) => t.Contains(s, StringComparison.Ordinal);
        if (Starts("Convicted") || Starts("Was convicted")) return (JudgedW - 1, "judged:" + id);
        return d.Kind switch
        {
            "head" or "child" => (0, ""),   // the seat's passing and the birth are read from their lines
            "wed" or "love" => (WedW - 1, "wed:" + id),
            "rank" => (StepW, "rank:" + id),
            "office" when Starts("Elected ") => (OfficeW, "office:" + id + ":" + t[8..].TrimEnd('.').ToLowerInvariant()),
            "office" when Has("emergency powers") || Has("standard against the throne") => (90, ""),
            "office" when Starts("Went up a step") => (StepW - 5, "rank:" + id),
            "office" when Starts("Was spoken for by") => (20, "rank:" + id),
            "office" when Starts("Answered") => (70, "judged:" + id),
            "office" when Has("against the throne") || Has("by the throne") => (60, ""),
            "office" when Has("casting vote") => (30, ""),
            "office" when Starts("Took ") && Has(" credits from ") || Starts("Told the Senate what") => (28, ""),
            "office" when Starts("Sued that the will") => (22, ""),
            "office" when Has("found for a friend") || Starts("Pleaded") || Starts("Won a case") => (16, ""),
            "office" when Starts("Was taken up by") || Starts("Went with ") => (12, ""),
            "office" => (0, ""),   // the year's work of an office: a judge's rulings, the returns across a desk
            "victory" => (BattleW, ""),
            LifeSystem.BloodKind => (76, ""),
            "throne" => (GreatW, ""),
            "disgrace" => (70, ""),
            "adopted" => (60, ""),
            "struck" => (60, "struck:" + id),
            "triumph" => (72, ""),
            "recall" => (50, ""),
            "wound" => (30, "wound:" + id),
            "took_in" => (42, ""),
            "retired" => Has("headship") ? (0, "") : (40, ""),
            "deed" => Starts("Built") || Starts("Made the seat") ? (48, "") : (20, ""),
            "fulfilled" => (42, "fulfilled:" + id),
            "failure" => Has("standard against the throne") ? (85, "") : (24, ""),
            "triumph_declined" => (40, ""),
            "venture" => (30, ""),
            "post" => (15, ""),
            "court" => (14, ""),
            "mastery" => Has("master") ? (14, "") : (0, ""),
            _ => (12, "")
        };
    }

    /// <summary>The house's wars in the year, from the war ledger the Wars tab reads: a war declared by it or on it, the year's battles and
    /// worlds won and lost, a war ended and how; and the greatest war among the other houses begun in the year.</summary>
    private static void Wars(Ctx x, int year, List<Fact> list, ref int order)
    {
        var w = x.W; string mine = x.Id;
        string Nm(War war, string id) => WarFoe(w, war, id);
        foreach (var war in w.Wars.Concat(w.PastWars).Distinct().Where(v => v.Involves(mine)).OrderBy(v => v.Since))
        {
            string foe = Nm(war, war.Other(mine));
            if (war.SinceYear == year && !war.Great)   // the great war's wars are written as the great war, once (GreatCrisisSystem's own lines)
                list.Add(new Fact(WarKind, WarW, war.HouseA == mine ? (war.Paid ? "the house took gold from " + Nm(war, war.ForAlly) + ", and went to war with " + foe : war.ForAlly.Length > 0 ? "the house kept its pact with " + Nm(war, war.ForAlly) + ", and went to war with " + foe : "the house declared war on " + foe)
                    : foe + " declared war on the house", Array.Empty<string>(), true, ++order, "war:" + war.Since + ":" + war.Other(mine)));
            var y = war.Years.FirstOrDefault(v => v.Year == year);
            if (y != null)
            {
                bool a = war.HouseA == mine; int won = a ? y.WonA : y.WonB, fought = y.Battles;
                if (fought > 0)
                    list.Add(new Fact(BattleKind, BattleW, fought == 1 ? (won == 1 ? "the house won a battle against " + foe : "the house lost a battle to " + foe)
                        : $"the house fought {Counted.Word(fought)} battles against {foe}, and won {(won == fought ? (fought == 2 ? "both" : "all of them") : won == 0 ? "none" : Counted.Word(won))}", Array.Empty<string>(), true, ++order, "battles:" + war.Since + ":" + year));
                foreach (var ch in y.Changed.Where(v => v.World))
                    if (ch.ToId == mine) list.Add(new Fact(WorldKind, WorldW, "the house took " + ch.Name + " from " + foe, Array.Empty<string>(), true, ++order, "world:" + ch.HoldingId + ":" + year));
                    else if (ch.FromId == mine) list.Add(new Fact(WorldKind, WorldW + 1, foe + " took " + ch.Name + " from the house" + (ch.Seat ? ", its seat" : ""), Array.Empty<string>(), true, ++order, "world:" + ch.HoldingId + ":" + year));
                // a siege stormed is a year of war, though no fleet met another (the persona round, the war gamer: "A quiet year" while the
                // house was storming worlds and massing hulls)
                foreach (var st in y.Events.Where(e => e.Kind == "storm"))
                    list.Add(new Fact(BattleKind, BattleW - 2, st.By == mine ? "the house stormed " + st.Place + (st.Carried ? ", and carried it" : ", and was thrown back")
                        : foe + " stormed " + st.Place + (st.Carried ? ", and carried it" : ", and was thrown back"), Array.Empty<string>(), true, ++order, "storm:" + st.Place + ":" + year));
                // and a year at war with nothing fought is still a year at war, not a quiet one
                if (fought == 0 && !war.Great && !y.Changed.Any(v => v.World) && !y.Events.Any(e => e.Kind == "storm") && war.SinceYear != year && !(war.Ended > 0 && war.EndedYear == year))
                    list.Add(new Fact(WarKind, MajorAt - 10, "the house was at war with " + foe + " all year, and no battle was fought", Array.Empty<string>(), true, ++order, "atwar:" + war.Since + ":" + year));
            }
            if (war.Ended > 0 && war.EndedYear == year && !war.Great)
            {
                int outcome = WarLedger.Outcome(war, mine);
                list.Add(new Fact(PeaceKind, WarW - 1, outcome > 0 ? "the war with " + foe + " ended, and the house had the better of it" : outcome < 0 ? "the war with " + foe + " ended, and the house had the worse of it"
                    : "the war with " + foe + " ended, and neither side had won it", Array.Empty<string>(), true, ++order, "peace:" + war.Since + ":" + war.Other(mine)));
            }
        }
        // the great war of the blocs, once: its beginning, a year of it with nothing fought, and its end (the persona round 5, the war gamer)
        var great = w.Wars.Concat(w.PastWars).Distinct().Where(v => v.Involves(mine) && v.Great).ToList();
        string GreatName(War v) { var n = GreatCrisisSystem.WarNameOf(w, v.Since); return n.StartsWith("The ", StringComparison.Ordinal) ? "the " + n[4..] : n; }
        if (great.Where(v => v.SinceYear == year).ToList() is { Count: > 0 } begun)
            list.Add(new Fact(WarKind, WarW, $"the house went to war in {GreatName(begun[0])}, against {Counted.Of(begun.Select(v => v.Other(mine)).Distinct().Count(), "house")}", Array.Empty<string>(), true, ++order, "war:great:" + begun[0].Since));
        else if (great.Where(v => v.Ended == 0 || v.EndedYear > year).Where(v => v.SinceYear < year).ToList() is { Count: > 0 } standing
                 && standing.All(v => v.Years.FirstOrDefault(y => y.Year == year) is not { } y || (y.Battles == 0 && !y.Changed.Any(c => c.World) && !y.Events.Any(e => e.Kind == "storm"))))
            list.Add(new Fact(WarKind, MajorAt - 10, $"the house was at war in {GreatName(standing[0])} all year, and no battle was fought", Array.Empty<string>(), true, ++order, "atwar:great:" + standing[0].Since + ":" + year));
        if (great.Where(v => v.Ended > 0 && v.EndedYear == year).ToList() is { Count: > 0 } ended)
            list.Add(new Fact(PeaceKind, WarW - 1, $"the house's {(ended.Count == 1 ? "war" : "wars")} with {Counted.Of(ended.Count, "house")} in {GreatName(ended[0])} ended", Array.Empty<string>(), true, ++order, "peace:great:" + ended[0].Since));
        // the greatest war among the others begun this year: the one with the most battles in all, then the first declared
        var others = w.Wars.Concat(w.PastWars).Distinct().Where(v => !v.Involves(mine) && v.SinceYear == year && !World.Outsider(v.HouseA) && !World.Outsider(v.HouseB))
            .OrderByDescending(v => v.Years.Sum(y => y.Battles)).ThenBy(v => v.HouseA, StringComparer.Ordinal).ToList();
        if (others.Count > 0)
        {
            var v = others[0];
            list.Add(new Fact(WarKind, others.Count > 1 ? 36 : 32, others.Count > 1 ? Counted.Word(others.Count) + " wars were begun among the houses, the first of them " + Counted.Whose(Nm(v, v.HouseA)) + " on " + Nm(v, v.HouseB) : Nm(v, v.HouseA) + " went to war with " + Nm(v, v.HouseB), Array.Empty<string>(), false, ++order, "otherwar"));
        }
    }

    /// <summary>How someone of the house died, where it is known: "of old age", "in battle", "by a knife in the dark".</summary>
    public static string HowDied(World w, Character c, int year = 0)
    {
        var s = w.Successions.LastOrDefault(s => s.DeceasedId == c.Id && s.Cause == "death");
        if (s != null && s.How.Length > 0) return s.How;
        var d = w.Deaths.LastOrDefault(d => d.PersonId == c.Id);
        return d?.How ?? "";
    }

    /// <summary>How one stands to another in the third person: "his son", "her niece", "his wife's brother"; "" for no tie of blood or
    /// marriage (Kinship's words, with the one they stand to in place of "your").</summary>
    public static string Rel(World w, Character to, Character who)
    {
        string k = Kinship.Of(w, to, who);
        if (!k.StartsWith("your ", StringComparison.Ordinal)) return k == "adopted by you" ? "adopted by " + Pronoun.Him(to) : "";
        return Pronoun.His(to) + " " + k[5..];
    }

    /// <summary>A house of a war by its name, as it was when the war ended where the house is no more.</summary>
    public static string WarFoe(World w, War war, string id)
    {
        string n = w.House(id)?.Name ?? (war.HouseA == id ? war.NameA : war.NameB);
        return Counted.Mid(n.Length > 0 ? n : "another house");
    }

    private static string Singular(string plural) => plural.EndsWith("s", StringComparison.Ordinal) ? plural[..^1] : plural;

    private static readonly Regex TokenIndex = R(@"\{(\d+)(?:&(\d+))?");
    /// <summary>A clause's tokens moved up by <paramref name="by"/>, so it can stand after the people of another clause in one sentence.</summary>
    private static string Shift(string says, int by) => by == 0 ? says
        : TokenIndex.Replace(says, m => "{" + (int.Parse(m.Groups[1].Value) + by) + (m.Groups[2].Success ? "&" + (int.Parse(m.Groups[2].Value) + by) : ""));
}
