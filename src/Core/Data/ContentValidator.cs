using System.Text.Json;
using System.Text.RegularExpressions;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Data;

/// <summary>One problem found in the content set.</summary>
public sealed record ContentIssue(string Severity, string Where, string Message)
{
    public override string ToString() => $"[{Severity}] {Where}: {Message}";
}

/// <summary>
/// Lints the loaded content (BuildSpec §7 "Content validation tool"): every event-logic id has
/// matching text, every choice has prose, no orphan text, prose role-tokens reference roles
/// the event actually declares, and the prose reads as written for the game (docs/CONTENT_GUIDE.md,
/// "What the check refuses"): no person named twice in a line, no "stress", no county the Republic
/// would read, no "of age" for a death, no American spelling; <see cref="ValidateFiles"/> reads the
/// rest of /content for the same slips. Designed to run in CI so authoring/AI text mistakes fail fast,
/// long before they reach a player. Returns issues rather than throwing so a tool can list them all.
/// </summary>
public static class ContentValidator
{
    private static readonly Regex TokenRx = new(@"\{([a-zA-Z0-9_]+)\.([a-zA-Z0-9_]+)\}", RegexOptions.Compiled);

    // ---- how the words read (docs/CONTENT_GUIDE.md, "What the check refuses")
    private static readonly Regex NameRx = new(@"\{([a-zA-Z0-9_]+)\.name\}", RegexOptions.Compiled);
    private static readonly Regex EraRx = new(@"\{era:([^|}]*)\|[^}]*\}", RegexOptions.Compiled);
    private static readonly Regex StressRx = new(@"\bstress(es|ed|ful)?\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CountyRx = new(@"\bcount(y|ies)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex OfAgeRx = new(@"\b(die|dies|died|dead)\b,?( at [^,.;]+,?)? of age\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    /// <summary>The common words that America spells its own way. The game is written in British English.</summary>
    private static readonly Regex AmericanRx = new(
        @"(?<![\w-])(" +
        @"(un)?favor(s|ed|ing|ite|ites|able|ably)?|disfavor|(dis)?honor(s|ed|ing|able|ably)?|color(s|ed|ing|ful|less)?|" +
        @"center(s|ed|ing)?|defense(s|less)?|offense(s)?|labor(s|ed|ing|er|ers)?|neighbor(s|ing|hood|hoods|ly)?|harbor(s|ed|ing)?|" +
        @"rumor(s|ed)?|armor(s|ed|y)?|behavior(s|al)?|endeavor(s|ed|ing)?|valor|vigor|humor(s|ed)?|savior|splendor|clamor|rancor|" +
        @"candor|ardor|fervor|parlor|odor|vapor|maneuver(s|ed|ing)?|gray|aging|" +
        @"travel(ed|ing|er|ers)|cancel(ed|ing)|skillful(ly)?|willful(ly)?|fulfill(s|ment)?|enroll(s|ment)?|jewelry|" +
        @"[a-z]{2,}iz(e|es|ed|ing|ation|ations)|[a-z]+yz(e|es|ed|ing)" +
        @")(?![\w-])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    /// <summary>Words spelled with -ize in Britain too.</summary>
    private static readonly HashSet<string> SpelledWithZ = new(StringComparer.OrdinalIgnoreCase)
    {
        "prize", "prizes", "prized", "prizing", "seize", "seizes", "seized", "seizing", "capsize", "capsizes", "capsized", "assize", "assizes",
        "maize", "baize", "oversize", "oversized", "outsize", "outsized", "resize", "resized", "downsize", "downsized"
    };

    /// <summary>What a reader would screenshot in <paramref name="text"/>, one line each: "stress" where the game says Strain, a county
    /// in the Republic (unless <paramref name="countyAllowed"/>), "of age" given as a death, an American spelling. Read by the content
    /// check and by the test that reads the strings of the screens.</summary>
    public static IEnumerable<string> Slips(string text, bool countyAllowed = false)
    {
        if (StressRx.Match(text) is { Success: true } s) yield return $"says \"{s.Value}\": the stat is Strain, and so is the word";
        if (!countyAllowed && County(text) is { } c) yield return c;
        if (OfAgeRx.Match(text) is { Success: true } a) yield return $"gives \"{a.Value}\" as a death: say \"of old age\"";
        foreach (Match m in AmericanRx.Matches(text))
            if (!SpelledWithZ.Contains(m.Value)) yield return $"spells \"{m.Value}\" the American way: the game is written in British English";
    }

    private static string? County(string text) => CountyRx.Match(text) is { Success: true } c
        ? $"says \"{c.Value}\" where the Republic would read it: a county is the Imperium's word, so put it in the Imperium's half of an {{era:...|...}} token"
        : null;

    /// <summary>A line of event prose read the way the player reads it: one person named in full once (then {role.first} or a pronoun),
    /// and none of the <see cref="Slips"/>. A county is the Imperium's word; in an event that can fire in the Republic it must stand in
    /// the Imperium's half of an {era:...|...} token.</summary>
    private static void CheckWords(List<ContentIssue> issues, string where, string text, bool imperiumOnly)
    {
        string severity = HeldElsewhere.Contains(where.Split('.')[0]) ? "warning" : "error";
        foreach (var named in NameRx.Matches(text).GroupBy(m => m.Groups[1].Value).Where(g => g.Count() > 1))
            issues.Add(new(severity, where, $"names {{{named.Key}.name}} {named.Count()} times: say the full name once, then {{{named.Key}.first}} or a pronoun such as {{{named.Key}.he}}."));
        // both halves of an {era:...} token are read for every slip but the county, which only the Republic's reading may not carry
        foreach (var slip in Slips(text, countyAllowed: true)) issues.Add(new(severity, where, slip + "."));
        if (!imperiumOnly && County(EraRx.Replace(text, "$1")) is { } county) issues.Add(new(severity, where, county + "."));
    }

    /// <summary>Reports whose prose another piece of work was rewriting while these checks were written (2026-11-28). Their slips are
    /// warned of, not refused, until that work has landed; then each comes off this list and is held to the rule.</summary>
    private static readonly HashSet<string> HeldElsewhere = new(StringComparer.Ordinal);

    public static IReadOnlyList<ContentIssue> Validate(ContentDatabase db)
    {
        var issues = new List<ContentIssue>();

        // Duplicate event ids.
        var seen = new HashSet<string>();
        foreach (var e in db.Events)
            if (!seen.Add(e.Id))
                issues.Add(new("error", e.Id, "duplicate event id."));

        // Every event needs text; every choice needs choice text; tokens must resolve.
        foreach (var e in db.Events)
        {
            var roles = new HashSet<string> { Binding.Self };
            foreach (var r in e.Roles) roles.Add(r.Name);
            // an event that fires only under the Imperium may say county anywhere in its prose
            bool imperiumOnly = e.Conditions.OfType<EraCondition>().Any(c => c.Era == World.EraImperium ? c.Present : !c.Present);

            var text = db.Text(e.Id);
            if (text == null)
            {
                issues.Add(new("error", e.Id, "event has no matching text entry."));
            }
            else
            {
                CheckTokens(issues, e.Id + ".body", text.Body, roles, imperiumOnly);
                if (text.Title != null) CheckTokens(issues, e.Id + ".title", text.Title, roles, imperiumOnly);

                foreach (var choice in e.Choices)
                {
                    if (!text.Choices.TryGetValue(choice.Id, out var ctext) || string.IsNullOrWhiteSpace(ctext))
                        issues.Add(new("error", $"{e.Id}.{choice.Id}", "choice has no text."));
                    else
                        CheckTokens(issues, $"{e.Id}.{choice.Id}", ctext, roles, imperiumOnly);

                    // Tokens also appear in `log` effect text, which is rendered at runtime against the
                    // same binding — so a bad role token there would silently render unsubstituted.
                    foreach (var effect in choice.Effects)
                        if (effect is LogEffect log)
                            CheckTokens(issues, $"{e.Id}.{choice.Id}.log", log.Text, roles, imperiumOnly);
                }

                // the other versions of the words (docs/EVENTS.md, "Versions"): each has a body, names only the event's own choices, and its
                // tokens resolve like the rest
                var choiceIds = e.Choices.Select(c => c.Id).ToHashSet();
                if (text.Versions.Any(v => v.If.Length > 0) && text.Versions.Any(v => v.If.Length == 0))
                    issues.Add(new("error", e.Id, "some versions name a flag (\"if\") and some do not: those without are never read."));
                foreach (var flag in text.Versions.Where(v => v.If.Length > 0).Select(v => v.If))
                    if (!(flag.StartsWith(Events.EventEngine.Landless, StringComparison.Ordinal) && e.Roles.Any(r => r.Name == flag[Events.EventEngine.Landless.Length..])) && !flag.StartsWith(Presentation.AimPayoff.MetPrefix, StringComparison.Ordinal) && !Systems.Upheaval.Truths.Contains(flag) && flag != Systems.FleetSystem.LedItFlag && !FlagsSetByChoices(db).Contains(flag)) issues.Add(new("error", e.Id, $"a version is for the flag '{flag}', which no choice sets."));
                for (int v = 0; v < text.Versions.Count; v++)
                {
                    var ver = text.Versions[v]; string at = $"{e.Id}.version{v + 2}";
                    if (string.IsNullOrWhiteSpace(ver.Body)) issues.Add(new("error", at, "a version has no body."));
                    CheckTokens(issues, at + ".body", ver.Body, roles, imperiumOnly);
                    if (ver.Title != null) CheckTokens(issues, at + ".title", ver.Title, roles, imperiumOnly);
                    foreach (var (cid, ctext) in ver.Choices)
                    {
                        if (!choiceIds.Contains(cid)) issues.Add(new("error", $"{at}.{cid}", "a version names a choice the event does not have."));
                        CheckTokens(issues, $"{at}.{cid}", ctext, roles, imperiumOnly);
                    }
                }
                if (text.Versions.Count > 0 && !e.Repeatable && text.Versions.Any(v => v.If.Length == 0) && !(db.Tutorial?.Reports.Any(r => r.Event == e.Id && r.Versions.Count > 0) ?? false) && db.Campaigns.ChapterOf(e.Id) == null && e.Id != Systems.FallenHouse.LedgerReport)   // the tutorial names which version its report comes in
                    issues.Add(new("warning", e.Id, "versions of the words on an event that comes once: only the first is ever read."));
            }

            if (e.Choices.Count == 0)
                issues.Add(new("warning", e.Id, "event has no choices."));
            else if (e.Choices.All(c => c.Requirements.Count > 0))
                issues.Add(new("error", e.Id,
                    "every choice is gated by `requires`; a character meeting none of them could never act on " +
                    "the event, and an unresolved briefing item is re-offered every turn. Leave one choice ungated."));
            // never fewer than two answers open (docs/EVENTS.md, "Two answers open"): the engine draws a card only when two of its answers
            // are open, and a card with a single answer is no choice at all
            if (e.Choices.Count == 1)
                issues.Add(new("error", e.Id, "the event has one answer, so it can only ever be shown with one answer open. Give it a second."));
        }

        // Orphan text (text with no matching event).
        foreach (var id in db.Texts.Keys)
            if (db.Event(id) == null)
                issues.Add(new("warning", id, "text entry has no matching event."));

        issues.AddRange(TutorialIssues(db)); issues.AddRange(CampaignIssues(db));
        return issues;
    }

    /// <summary>The campaigns (docs/CAMPAIGNS.md): each chapter names a report of its own, a moment drawn by the chapter's flag; the years
    /// do not run backwards; and a chapter has as many tellings as its text has versions beside its own body.</summary>
    public static IEnumerable<ContentIssue> CampaignIssues(ContentDatabase db)
    {
        foreach (var c in db.Campaigns.All)
        {
            string at = $"campaigns/{c.Id}"; int year = 0;
            foreach (var a in c.Asides)
                if (db.Event(a.Event) is not { Moment: true, Repeatable: false } s || !s.Conditions.OfType<WorldFlagCondition>().Any(x => x.Value && x.Flag == a.Flag)) yield return new("error", at, $"'{a.Event}' must be a moment, told once, drawn by the world flag {a.Flag}.");
            if (c.Name.Length == 0 || c.Line.Length == 0 || c.Pitch.Length == 0) yield return new("error", at, "a campaign needs a name, a line and a pitch.");
            foreach (var ch in c.Chapters)
            {
                if (db.Event(ch.Event) is not { } e) { yield return new("error", at, $"no report '{ch.Event}'."); continue; }
                if (ch.Year < year) yield return new("error", at, $"'{ch.Event}' comes before the chapter it follows."); year = ch.Year;
                if (!e.Moment || e.Repeatable || !e.Conditions.OfType<WorldFlagCondition>().Any(x => x.Value && x.Flag == ch.Flag)) yield return new("error", at, $"'{ch.Event}' must be a moment, told once, drawn by the world flag {ch.Flag}.");
                int told = db.Text(ch.Event)?.VersionCount ?? 1;
                if (told != ch.Tellings.Count + 1) yield return new("error", at, $"'{ch.Event}' has {ch.Tellings.Count} tellings and {told - 1} versions of its words.");
            }
        }
    }

    /// <summary>The acts a tutorial step may wait on ("did:vote"), and the windows and places it may wait to be opened ("seen:house:ledger").</summary>
    public static readonly IReadOnlySet<string> TutorialActs = new HashSet<string>(StringComparer.Ordinal) { "vote", "fleet", "buy", "venture", "build", "law", "battle", "whip", "heir", "save", "report", "post", "dealing", "defended" };
    public static readonly IReadOnlySet<string> TutorialPlaces = new HashSet<string>(StringComparer.Ordinal) { "map", "fleet", "odds", "brief", "character", "dynasty", "house", "planets", "military", "exchange", "senate", "laws", "houses", "chronicle", "office", "key" };
    /// <summary>The names the coach's words may carry (TutorialProjection.Words).</summary>
    public static readonly IReadOnlySet<string> TutorialTokens = new HashSet<string>(StringComparer.Ordinal)
    {
        "house", "rank", "first", "seat", "seatAt", "seatAtId", "fleet", "fleetAt", "fleetAtId", "fleetId", "raiders", "raidersAt", "raidersAtId",
        "heir", "heirFirst", "heir.he", "heir.him", "heir.his", "motion", "motionBy", "motionId", "mentor", "year",
        "gate", "gateId", "gateBy", "rival", "rivalFirst", "rivalHouse", "kin", "kinFirst", "threat", "threatId", "threatBy", "lawHeir", "lawHeirFirst", "lawHeir.him", "struck", "years", "Years"
    };
    private static readonly Regex CoachTokenRx = new(@"\{([a-zA-Z.]+)\}", RegexOptions.Compiled);

    /// <summary>The tutorial (content/tutorial/tutorial.json; docs/TUTORIAL.md): a start to play it from, a mentor to speak it, steps each
    /// with an id of its own, a part it is in, words to say and a thing to do, and an end the engine can read ("next", "report",
    /// "did:act", "seen:place", "year:n"); only the names the coach knows in its words; the box a step is done in named with the words
    /// for it there; the mentor's report there to be drawn; the motion of a kind the Senate knows; and a closing card.</summary>
    public static IEnumerable<ContentIssue> TutorialIssues(ContentDatabase db)
    {
        var cat = db.Tutorial; const string at = "tutorial/tutorial.json";
        if (cat.IsEmpty) yield break;
        if (cat.Start.Length == 0) yield return new("error", at, "the tutorial names no start to be played from.");
        if (cat.Mentor.Name.Length == 0 || cat.Mentor.Title.Length == 0) yield return new("error", at, "the tutorial's mentor needs a name and a title.");
        if (cat.Mentor.Sex is not ("male" or "female")) yield return new("error", at, "the tutorial's mentor is male or female, so the portrait can be drawn.");
        var parts = cat.Parts.Select(p => p.Id).ToHashSet(StringComparer.Ordinal); var ids = new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<ContentIssue> Words(string where, string text)
        {
            foreach (Match m in CoachTokenRx.Matches(text))
                if (!TutorialTokens.Contains(m.Groups[1].Value)) yield return new("error", where, $"the coach does not know the name {{{m.Groups[1].Value}}}.");
            foreach (var slip in Slips(text)) yield return new("error", where, slip + ".");
        }
        // a condition of a line, a step or a report's telling: every word one the engine reads, every event and answer named there to be found
        var answers = cat.Reports.Select(r => r.Event).Append(cat.Opening).Where(e => e.Length > 0).ToDictionary(e => e, e => db.Event(e), StringComparer.Ordinal);
        IEnumerable<ContentIssue> Reads(string where, string condition)
        {
            foreach (var word in condition.Split(new[] { ' ', '|' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimStart('!')))
            {
                if (!Systems.TutorialSystem.Words.Contains(word) && !Systems.TutorialSystem.Named.Any(n => word.StartsWith(n, StringComparison.Ordinal) && word.Length > n.Length))
                    yield return new("error", where, $"the coach cannot read '{word}' in a condition.");
                else if (word.StartsWith("did:answer:", StringComparison.Ordinal) && !answers.Values.Any(e => e?.Choice(word[11..]) != null)) yield return new("error", where, $"no report of the tutorial has the answer '{word[11..]}'.");
                else if ((word.StartsWith("report:", StringComparison.Ordinal) || word.StartsWith("drawn:", StringComparison.Ordinal)) && !answers.ContainsKey(word[(word.IndexOf(':') + 1)..])) yield return new("error", where, $"'{word}' names no report of the tutorial.");
            }
        }
        IEnumerable<ContentIssue> Lines(string where, IEnumerable<TutorialLine> lines)
        {
            foreach (var l in lines)
            {
                if (l.Say.Length == 0) yield return new("error", where, "a line of the mentor's has no words.");
                int n = l.Say.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; if (n > 75) yield return new("error", where, $"the mentor says {n} words: 75 at most.");
                foreach (var i in Words(where, l.Say).Concat(Reads(where, l.If))) yield return i;
            }
        }
        foreach (var r in cat.Reports)
        {
            if (db.Event(r.Event) is not { Moment: true } ev || !ev.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value && c.Flag == r.Flag)) yield return new("error", at, $"the tutorial's report '{r.Event}' must be a moment drawn by its flag '{r.Flag}'.");
            if (!(r.On == "won" || (r.On.StartsWith("year:", StringComparison.Ordinal) && int.TryParse(r.On[5..], out _)) || (r.On.StartsWith("after:", StringComparison.Ordinal) && answers.ContainsKey(r.On[6..])))) yield return new("error", at, $"the tutorial's report '{r.Event}' comes on '{r.On}', which the engine does not read (year:n, won, after:report).");
            if (r.Versions.Count > 0 && db.Text(r.Event)?.VersionCount != r.Versions.Count) yield return new("error", at, $"the tutorial's report '{r.Event}' names {r.Versions.Count} tellings and its text has {db.Text(r.Event)?.VersionCount ?? 0}.");
            foreach (var i in r.Versions.SelectMany(v => Reads(at + " report " + r.Event, v.If))) yield return i;
        }
        foreach (var i in cat.Summary.Story.SelectMany(l => Lines(at + " story", l))) yield return i;
        if (cat.Shape.Length > 0 && !Galaxy.GalaxyLayout.Shapes.Contains(cat.Shape)) yield return new("error", at, $"the tutorial's galaxy '{cat.Shape}' is not a shape there is.");
        foreach (var s in cat.Steps)
        {
            string where = at + " step " + (s.Id.Length > 0 ? s.Id : "(no id)");
            if (s.Id.Length == 0 || !ids.Add(s.Id)) yield return new("error", where, "a step needs an id of its own.");
            if (!parts.Contains(s.Part)) yield return new("error", where, $"the step's part '{s.Part}' is not among the tutorial's parts.");
            if (s.Title.Length == 0 || s.Say.Length == 0 || s.Do.Length == 0) yield return new("error", where, "a step needs a title, the mentor's words and a thing to do.");
            int words = s.Say.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            if (words > 75) yield return new("error", where, $"the mentor says {words} words: a step says one thing, in 75 words at most.");
            foreach (var d in s.Done.Split('|', StringSplitOptions.TrimEntries))
            {
                bool ok = d == "next" ? s.Done == "next"
                    : d == "report" || (d.StartsWith("did:", StringComparison.Ordinal) && TutorialActs.Contains(d[4..]))
                    || (d.StartsWith("seen:", StringComparison.Ordinal) && TutorialPlaces.Contains(d[5..].Split(':')[0]))
                    || (d.StartsWith("poor:", StringComparison.Ordinal) && TutorialPlaces.Contains(d[5..].Split(':')[0]))   // looked at, with nothing left this year to do it with
                    || (d.StartsWith("year:", StringComparison.Ordinal) && int.TryParse(d[5..], out var y) && y >= 2)
                    || (d.StartsWith("past:", StringComparison.Ordinal) && answers.ContainsKey(d[5..]))
                    || (d.StartsWith("did:answered:", StringComparison.Ordinal) && answers.ContainsKey(d[13..]));
                if (!ok) yield return new("error", where, $"the step's end '{d}' is not one the engine reads (next, report, did:act, seen:place, year:n).");
            }
            if (s.In is not ("" or "event" or "brief" or "battle")) yield return new("error", where, $"the step is done in '{s.In}': the coach follows the player into event, brief or battle only.");
            if (s.In.Length > 0 && s.Hint.Length == 0) yield return new("error", where, "a step done in a box needs the words the coach says there (hint).");
            foreach (var i in Lines(where + " sayIf", s.SayIf).Concat(Lines(where + " doIf", s.DoIf)).Concat(Lines(where + " after", s.After)).Concat(Reads(where + " needs", s.Needs))) yield return i;
            foreach (var i in Words(where + " title", s.Title).Concat(Words(where + " say", s.Say)).Concat(Words(where + " do", s.Do)).Concat(Words(where + " hint", s.Hint))
                .Concat(Words(where + " show", s.Show)).Concat(s.Ring.SelectMany(r => Words(where + " ring", r)))) yield return i;
        }
        if (cat.Summary.Title.Length == 0 || cat.Summary.Say.Length == 0 || cat.Summary.Aims.Count == 0) yield return new("error", at, "the tutorial ends on a card with a title, the mentor's words and what to aim for.");
        foreach (var i in Words(at + " summary", cat.Summary.Say).Concat(cat.Summary.Aims.SelectMany(a => Words(at + " summary aim", a))).Concat(Words(at + " sign", cat.Summary.Sign))) yield return i;
        if (cat.Opening.Length > 0 && db.Event(cat.Opening) is not { Moment: true } opening)
            yield return new("error", at, $"the mentor's report '{cat.Opening}' is not a moment among the events.");
        else if (cat.Opening.Length > 0 && !db.Event(cat.Opening)!.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value && c.Flag == Systems.TutorialSystem.OpeningFlag))
            yield return new("error", at, $"the mentor's report '{cat.Opening}' must be drawn by the world flag {Systems.TutorialSystem.OpeningFlag}.");
        if (cat.MotionKind.Length > 0 && db.Motions.Def(cat.MotionKind) == null) yield return new("error", at, $"the tutorial's motion '{cat.MotionKind}' is not a kind the Senate knows.");
    }

    /// <summary>The rest of what a player reads in the content, outside the events: the glossary, the traits, the worlds, the laws, the
    /// nations and every other catalog under <paramref name="contentDir"/>. Each string that is prose (a sentence, or a glossary term)
    /// is read for the <see cref="Slips"/>. A comment ("//") is not read, and a field named for the Imperium (imperiumBrief,
    /// imperialName) may say county. The events and their texts are read by <see cref="Validate"/>.</summary>
    public static IReadOnlyList<ContentIssue> ValidateFiles(string contentDir)
    {
        var issues = new List<ContentIssue>();
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        foreach (var path in Directory.EnumerateFiles(contentDir, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            string rel = Path.GetRelativePath(contentDir, path).Replace('\\', '/');
            if (rel.StartsWith("events/", StringComparison.Ordinal) || rel.StartsWith("text/", StringComparison.Ordinal)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(path), options);
            Read(doc.RootElement, rel, "", "");
        }
        // the free companies (docs/MILITARY.md, "Free companies"): their ship classes and their harbours must be there
        var companies = FreeCompanyCatalog.LoadFromDirectory(contentDir);
        if (!companies.IsEmpty)
        {
            var systems = new HashSet<string>(StringComparer.Ordinal);
            var galaxyDir = Path.Combine(contentDir, "galaxy");
            if (Directory.Exists(galaxyDir))
                foreach (var path in Directory.EnumerateFiles(galaxyDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path), options);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("systems", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var sys in arr.EnumerateArray()) if (sys.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String) systems.Add(id.GetString()!);
                }
            foreach (var problem in companies.Problems(FleetLoader.LoadClasses(contentDir).Defs.Select(c => c.Id), systems.Contains))
                issues.Add(new("error", "fleets/companies.json", problem + "."));
        }
        return issues;

        void Read(JsonElement el, string file, string path, string key)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var p in el.EnumerateObject())
                        if (!p.Name.StartsWith("//", StringComparison.Ordinal)) Read(p.Value, file, path.Length == 0 ? p.Name : path + "." + p.Name, p.Name);
                    break;
                case JsonValueKind.Array:
                    int i = 0; foreach (var v in el.EnumerateArray()) Read(v, file, $"{path}[{i++}]", key);
                    break;
                case JsonValueKind.String:
                    string s = el.GetString() ?? "";
                    if (s.IndexOf(' ') < 0 && key != "term") break;   // an id, a key or a number, not prose
                    foreach (var slip in Slips(s, countyAllowed: key.StartsWith("imperi", StringComparison.OrdinalIgnoreCase)))
                        issues.Add(new("error", $"{file} {path}", slip + "."));
                    break;
            }
        }
    }

    private static readonly Regex FactRx = new(@"\{fact:([a-z_]+)(?:@([a-zA-Z0-9_]+))?(\|[^{}]*)?\}", RegexOptions.Compiled);

    private static void CheckTokens(List<ContentIssue> issues, string where, string text, HashSet<string> roles, bool imperiumOnly)
    {
        // {fact:key@role|words}: a key the game keeps or reads, a role the report binds, and words for where the fact is not to be had (B-19)
        foreach (Match m in FactRx.Matches(text))
        {
            if (!Presentation.Said.Keys.Contains(m.Groups[1].Value)) issues.Add(new("error", where, $"token {m.Value} names no fact the game keeps."));
            if (m.Groups[2].Success && !roles.Contains(m.Groups[2].Value)) issues.Add(new("error", where, $"token {m.Value} references undeclared role '{m.Groups[2].Value}'."));
            if (!m.Groups[3].Success || m.Groups[3].Value.Length < 2) issues.Add(new("error", where, $"token {m.Value} has no words for where the fact is not to be had ({{fact:key|words}})."));
        }
        foreach (Match m in TokenRx.Matches(text))
        {
            string role = m.Groups[1].Value;
            string field = m.Groups[2].Value;
            if (!roles.Contains(role))
                issues.Add(new("error", where, $"token {{{role}.{field}}} references undeclared role '{role}'."));
            else if (!TextRenderer.Fields.Contains(field))
                issues.Add(new("warning", where, $"token {{{role}.{field}}} uses unknown field '{field}'."));
        }
        CheckWords(issues, where, text, imperiumOnly);
    }

    /// <summary>Every world flag some choice of some report sets: what a version of the words may remember (<see cref="Events.TextVersion.If"/>).</summary>
    private static HashSet<string> FlagsSetByChoices(ContentDatabase db) =>
        _flagsOf is { } kept && ReferenceEquals(kept.Db, db) ? kept.Flags : (_flagsOf = (db, db.Events.SelectMany(e => e.Choices).SelectMany(c => c.Effects).OfType<SetWorldFlagEffect>().Select(x => x.Flag).ToHashSet(StringComparer.Ordinal))).Value.Flags;
    [ThreadStatic] private static (ContentDatabase Db, HashSet<string> Flags)? _flagsOf;
}
