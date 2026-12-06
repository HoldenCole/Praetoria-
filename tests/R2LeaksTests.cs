using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2: developer text the players saw on screen. The Undo said "hire ceremonies ret ec72ef4e" after
/// hiring a master of ceremonies (the Paradox veteran); the great war's lines on the Office card began "[The War of the Reach]".</summary>
public class R2LeaksTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static readonly Regex Id = new(@"\bret_[0-9a-f]{8}\b|\bret [0-9a-f]{8}\b|\[[A-Z][^\]]*\]");

    [Fact]
    public void A_court_hire_on_the_Undo_says_the_person_and_the_post()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var offer = CourtSystem.Offers(w, Content.Names, house, CourtSystem.Ceremonies)[0];
        string hire = CommandWords.Of(w, Content, new RetainerCommand(me.Id, RetainerCommand.Hire, CourtSystem.Ceremonies, offer.Id, Content.Names));
        Assert.Equal($"hire {offer.Name} as master of ceremonies", hire);
        Assert.False(Id.IsMatch(hire), hire);
        Assert.Equal("let the physician go", CommandWords.Of(w, Content, new RetainerCommand(me.Id, RetainerCommand.Dismiss, CourtSystem.Physician, "", Content.Names)));
    }

    // ---------------- N-01: the sweep of everything the Core gives the player ----------------

    /// <summary>What is not for the player, wherever it stands in what the Core gives the screens: Razor's own syntax, a comment, a note of
    /// the playtest ("E-05"), the hire's undo id ("ret ec72ef4e"), a bare hex id, an id with an underscore ("the_old_lion", "supply_depot"),
    /// a [Tag] heading a line, a brace of a template, and what a sum gone wrong prints.</summary>
    public static readonly (string rule, Regex bad)[] Rules =
    {
        ("Razor syntax", new Regex(@"@if\b|@foreach\b|@\(")),
        ("a comment", new Regex(@"//")),
        ("a note of the playtest", new Regex(@"\bE-0\d")),
        ("an undo id", new Regex(@"\bret[_ ][0-9a-f]{8}\b")),
        ("a hex id", new Regex(@"\b(?=[0-9a-f]*[a-f])(?=[0-9a-f]*[0-9])[0-9a-f]{8,}\b")),
        ("an id with an underscore", new Regex(@"\b[a-z][a-z0-9]*_[a-z0-9_]*[a-z0-9]\b")),
        ("a [Tag] heading a line", new Regex(@"(?m)^\[[A-Z][^\]]*\]")),
        ("a template's brace", new Regex(@"[{}]")),
        ("a sum gone wrong", new Regex(@"\bNaN\b|\bundefined\b|\bInfinity\b")),
    };
    private static IEnumerable<string> Broken(string text) => Rules.Where(r => r.bad.IsMatch(text)).Select(r => r.rule);

    /// <summary>The rules catch what the players saw, and pass the game's own words (the true minus, "1 of 4", a name with an apostrophe).</summary>
    [Fact]
    public void The_rules_catch_what_the_players_saw()
    {
        foreach (var bad in new[] { "hire ceremonies ret ec72ef4e", "[The War of the Reach] Harrow holds the line", "Cinder Gate belt@if (k.Mine) { yours }", "chance 98 in 100@(why)",
                     "// every claim carries its tag (the economic player E-05)", "the house of the_old_lion", "a supply_depot at Vell", "worth NaN credits", "id 3fa9c2e1b7" })
            Assert.True(Broken(bad).Any(), "not caught: " + bad);
        foreach (var good in new[] { "The treasury stands at −1,200 credits.", "Siege of Anvil's Rest: 1 of 4 years.", "House Severin declares war.", "Year XIII · 3 more", "Marcus, 62, died at Vell." })
            Assert.False(Broken(good).Any(), "caught, wrongly: " + good + " (" + string.Join(", ", Broken(good)) + ")");
    }

    /// <summary>The properties of the projections that are not words for the player: ids and keys, icons and tones, scenes, the names of
    /// screens and tabs a link goes to, the kinds a screen sorts by. Each was read before it was put here.</summary>
    private static readonly HashSet<string> NotWords = new(StringComparer.Ordinal)
    {
        "Id", "Key", "Kind", "Icon", "Glyph", "Tone", "Scene", "Class", "Url", "Accent", "AccentColor", "HouseAccent", "Color", "Colour", "Go", "Goto", "Screen", "Tab",
        "Code", "Spec", "Era", "Mode", "Tier", "Sigil", "Arms", "Pattern", "Theme", "Track", "Where", "Link", "To", "Target", "Slot", "Role", "Stance", "State", "Status",
        "Category", "Group", "Part", "Section", "Field", "Look", "Portrait", "Picture", "Subject", "Question", "Choice", "Option", "Policy", "Law", "Edict", "Good",
        "Building", "Type", "Bloc", "Ring", "Office", "Post", "Duty", "Ancestry", "Sex", "Career", "CareerTrack", "Spec", "Specialization", "Seat", "Desk",
    };
    private static bool IsWords(string property) =>
        !NotWords.Contains(property) && !property.EndsWith("Id", StringComparison.Ordinal) && !property.EndsWith("Ids", StringComparison.Ordinal) && !property.EndsWith("Key", StringComparison.Ordinal)
        && !property.EndsWith("Keys", StringComparison.Ordinal) && !property.EndsWith("Icon", StringComparison.Ordinal) && !property.EndsWith("Tone", StringComparison.Ordinal) && !property.EndsWith("Kind", StringComparison.Ordinal);

    /// <summary>Every string of a projection the screens read, by the path it stands at: records of Presentation walked by their public
    /// properties, lists and dictionaries' values by their items; the world's own state and the content's definitions are not walked
    /// (they are what the projections are made from, with ids in them by design).</summary>
    public static void Walk(object? o, string path, List<(string path, string text)> into, HashSet<object>? seen = null, int depth = 0)
    {
        seen ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (o == null || depth > 14) return;
        if (o is string s) { if (s.Length > 0) into.Add((path, s)); return; }
        var t = o.GetType();
        if (t.IsPrimitive || t.IsEnum || o is decimal) return;
        if (!t.IsValueType && !seen.Add(o)) return;
        if (o is System.Collections.IDictionary d) { int n = 0; foreach (System.Collections.DictionaryEntry e in d) { if (n++ > 300) break; Walk(e.Value, path + "[]", into, seen, depth + 1); } return; }
        if (o is System.Collections.IEnumerable en) { int n = 0; foreach (var x in en) { if (n++ > 300) break; Walk(x, path + "[]", into, seen, depth + 1); } return; }
        if (t.IsGenericType && t.FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal))
        {
            foreach (var f in t.GetFields()) Walk(f.GetValue(o), path + "." + f.Name, into, seen, depth + 1);
            return;
        }
        if (t.Namespace != "Praetoria.Core.Presentation") return;
        foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (p.GetIndexParameters().Length > 0 || p.Name == "EqualityContract" || !IsWords(p.Name)) continue;
            object? v; try { v = p.GetValue(o); } catch { continue; }
            Walk(v, path + "." + p.Name, into, seen, depth + 1);
        }
    }

    /// <summary>What a start gives the player over ten years, each year: the court's projection (every window's figures and tooltips that
    /// stand in it, the reports and their choices), the alerts, the aim, the year in brief, the year's moments, the chronicle and the
    /// news. Each report is answered with its first choice that can be taken.</summary>
    private static List<(string start, int year, string path, string text)> Played(string start, int years = 10)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), 11);
        var tc = new TurnController(w, Content); var said = new List<(string, int, string, string)>();
        int hist = 0, news = 0;
        void Add(object? o, string path) { var into = new List<(string, string)>(); Walk(o, path, into); foreach (var (p, t) in into) said.Add((start, w.Turn, p, t)); }
        for (int y = 0; y < years && !w.IsDynastyDead; y++)
        {
            var items = tc.BeginTurn();
            if (w.Protagonist != null)
            {
                var court = CourtProjection.Build(tc, Content);
                Add(court, "court");
                Add(Alerts.For(w, Content, court, tc.Progression), "alerts");
                Add(Goals.For(tc, Content), "aim");
                Add(YearInBrief.For(w, Content), "brief");
                Add(YearMoments.For(w, Content), "moments");
            }
            foreach (var i in items) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            if (w.Protagonist != null) Add(CourtProjection.Build(tc, Content).Briefing, "answered");
            tc.EndTurn();
            for (; hist < w.History.Count; hist++) said.Add((start, w.History[hist].Turn, "chronicle", w.History[hist].Text));
            foreach (var n in w.News.Where(n => n.Seq > news)) said.Add((start, n.Turn, "news", n.Text));
            news = w.NewsSeq;
        }
        return said;
    }

    public static readonly string[] Starts = { "the_old_lion", "the_new_man", "the_circling_heir", "the_fallen_house", "the_imperial_court", "the_risen_officer", "custom_republic", "custom_imperium", "the_academy", "the_institute" };

    [Theory]
    [InlineData("the_old_lion")] [InlineData("the_new_man")] [InlineData("the_circling_heir")] [InlineData("the_fallen_house")] [InlineData("the_imperial_court")]
    [InlineData("the_risen_officer")] [InlineData("custom_republic")] [InlineData("custom_imperium")] [InlineData("the_academy")] [InlineData("the_institute")]
    public void Ten_years_of_a_start_give_the_player_no_developer_text(string start)
    {
        var said = Played(start);
        Assert.True(said.Count > 500, $"{start}: only {said.Count} strings were read: the sweep did not reach the screens");
        Assert.Contains(said, x => x.path.StartsWith("court.Briefing[]", StringComparison.Ordinal) && x.path.EndsWith(".Title", StringComparison.Ordinal));   // the reports
        Assert.Contains(said, x => x.path.Contains(".Choices[]", StringComparison.Ordinal));   // and their choices
        Assert.Contains(said, x => x.path == "chronicle");
        var hits = said.Where(x => Read(x.path, x.text)).SelectMany(x => Broken(x.text).Select(rule => $"[{rule}] year {x.year} {x.path}: {Cut(x.text)}")).Distinct().Take(30).ToList();
        Assert.True(hits.Count == 0, $"{start}: developer text for the player:\n" + string.Join("\n", hits));
    }
    private static string Cut(string t) => t.Length > 160 ? t[..160] + "..." : t;

    /// <summary>The properties that are always words for the player, even of one word: a name, a title, a label, a line.</summary>
    private static readonly HashSet<string> Words = new(StringComparer.Ordinal)
    {
        "Name", "Title", "Text", "Label", "Says", "Tip", "Line", "Body", "Why", "Words", "Caption", "Head", "Sub", "Note", "Summary", "Reason", "Answer",
        "Lapse", "Due", "Warn", "Cost", "Stakes", "Detail", "Story", "Message", "Hint", "Close", "Kicker", "Lead", "Short", "Long", "Was", "Now", "Before", "After",
    };
    /// <summary>Whether a string is read as words: a sentence anywhere (an id inside a sentence is the leak this looks for), or anything in a
    /// property that is always words. A lone token elsewhere (a tuple's id beside its name, a flag) is what the screens look things up by.</summary>
    private static bool Read(string path, string text)
    {
        if (path is "chronicle" or "news") return true;
        string last = path[(path.LastIndexOf('.') + 1)..].TrimEnd(']', '[');
        return Words.Contains(last) || text.Trim().Any(char.IsWhiteSpace);
    }

    // ---------------- N-01: every kind of command, as the Undo and the notices say it ----------------

    /// <summary>Every command of the engine, made with real things of a seeded world for its arguments (the person, a house, a world, a fleet,
    /// a region, a nation, a company or a venture, by the name of the argument; a kind of its own by the command's first constant), said as the
    /// Undo says it (<see cref="CommandWords.Of"/>): none says an id, a template or a note. Almost every kind is made: the few whose
    /// arguments a seeded world cannot give are counted, not failed.</summary>
    [Fact]
    public void Every_kind_of_command_is_said_in_words()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; string mine = me.HouseId;
        string other = w.Houses.Keys.Where(h => h != mine && w.OfTheReach(h)).OrderBy(h => h, StringComparer.Ordinal).First();
        string person = w.Characters.Values.Where(c => c.Alive && c.Id != me.Id && c.HouseId == mine).Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault()
            ?? w.Characters.Values.Where(c => c.Alive && c.Id != me.Id).Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).First();
        var hold = w.Holdings.Values.Where(h => h.OwnerId == mine).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        string fleet = w.Fleets.Values.Where(f => f.OwnerId == mine).Select(f => f.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? w.Fleets.Keys.OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "";
        string region = w.Galaxy?.Regions.Select(r => r.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "";
        string nation = w.Nations.Select(n => n.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "";
        string company = w.Companies.Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "";
        string business = w.Businesses.Keys.OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "";

        string Arg(string name, Type command)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("actor")) return me.Id;
            if (n.Contains("house") || n.Contains("rival") || n.Contains("enemy") || n.Contains("ally") || n.Contains("lender") || n.Contains("buyer") || n.Contains("seller") || n.Contains("foe") || n.Contains("partner"))
                return n.Contains("my") || n.Contains("own") ? mine : other;
            if (n.Contains("fleet")) return fleet;
            if (n.Contains("region")) return region;
            if (n.Contains("nation")) return nation;
            if (n.Contains("company")) return company;
            if (n.Contains("business") || n.Contains("venture")) return business;
            if (n.Contains("system") || n.Contains("star") || n.Contains("from") || n.Contains("dest")) return hold.SystemId;
            if (n.Contains("planet") || n.Contains("holding") || n.Contains("world") || n.Contains("site")) return hold.Id;
            if (n.Contains("char") || n.Contains("person") || n.Contains("who") || n.Contains("heir") || n.Contains("spouse") || n.Contains("child") || n.Contains("candidate")
                || n.Contains("nominee") || n.Contains("governor") || n.Contains("admiral") || n.Contains("general") || n.Contains("officer") || n.Contains("accused")
                || n.Contains("suitor") || n.Contains("ward") || n.Contains("member") || n.Contains("kin") || n == "pid" || n.Contains("target") || n.Contains("agent"))
                return person;
            // a kind of the command's own: its first constant ("hire", "dismiss", "settle")
            return command.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!).FirstOrDefault() ?? "";
        }
        object? Value(System.Reflection.ParameterInfo p, Type command)
        {
            var t = Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType;
            if (t == typeof(string)) return Arg(p.Name ?? "", command);
            if (t == typeof(int)) return 1; if (t == typeof(long)) return 1L; if (t == typeof(double)) return 1.0; if (t == typeof(bool)) return false;
            if (t.IsEnum) return Enum.GetValues(t).GetValue(0);
            if (t == typeof(World)) return w;
            if (t == typeof(ContentDatabase)) return Content;
            if (t == typeof(IReadOnlyList<string>) || t == typeof(List<string>) || t == typeof(string[])) return new List<string> { Arg(p.Name ?? "", command) } is var l && t == typeof(string[]) ? l.ToArray() : l;
            foreach (var src in new object?[] { Content, tc })
                foreach (var prop in src!.GetType().GetProperties())
                    if (t.IsAssignableFrom(prop.PropertyType) && prop.GetIndexParameters().Length == 0) { try { if (prop.GetValue(src) is { } v) return v; } catch { } }
            return p.HasDefaultValue ? p.DefaultValue : null;
        }

        var kinds = typeof(ICommand).Assembly.GetTypes().Where(t => typeof(ICommand).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract).OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        Assert.True(kinds.Count > 100, "the commands were not found");
        var hits = new List<string>(); var unsaid = new List<string>(); int said = 0;
        foreach (var k in kinds)
        {
            var ctor = k.GetConstructors().OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
            if (ctor == null) { unsaid.Add(k.Name); continue; }
            string words;
            try { var cmd = (ICommand)ctor.Invoke(ctor.GetParameters().Select(p => Value(p, k)).ToArray()); words = CommandWords.Of(w, Content, cmd); }
            catch { unsaid.Add(k.Name); continue; }
            said++;
            foreach (var rule in Broken(words)) hits.Add($"{k.Name} [{rule}]: {words}");
        }
        Assert.True(hits.Count == 0, "commands said with developer text:\n" + string.Join("\n", hits));
        Assert.True(said >= kinds.Count * 9 / 10, $"only {said} of {kinds.Count} kinds of command could be made and said; not made: {string.Join(", ", unsaid)}");
    }
}
