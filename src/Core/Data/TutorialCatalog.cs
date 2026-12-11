using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>A step of the tutorial (docs/TUTORIAL.md): the part of the game it belongs to; its title; what the mentor says (<see cref="Say"/>,
/// with tokens such as {house} and {raiders}); the one thing to do, in a line (<see cref="Do"/>); what finishes it (<see cref="Done"/>:
/// "next" for a step that is only read, "report", "did:vote", "seen:house:ledger", "seen:odds", "year:2", alternatives split by "|");
/// where Show me goes (<see cref="Show"/>: a window id, with its tab after a colon, "galaxy:{raidersAt}", "fleet:{fleet}", "brief");
/// what the coach rings (<see cref="Ring"/>: the names the first years know, such as "rail:house", "tab:ledger", "top:treasury", or a
/// selector of the screen); and the window the step is done in, when the coach's words must follow the player into it (<see cref="In"/>:
/// "event", "brief", "battle"), with the words the coach says there (<see cref="Hint"/>).</summary>
public sealed record TutorialStep(string Id, string Part, string Title, string Say, string Do, string Done, string Show, IReadOnlyList<string> Ring, string In = "", string Hint = "");

/// <summary>The one who speaks the tutorial: an old servant of the house, drawn as a portrait and named on the coach. Not a person of the
/// world: nothing in the rules knows them.</summary>
public sealed record TutorialMentor(string Name, string Title, string Sex, int Age, string Career, string Sign);

/// <summary>The card the tutorial ends on: what to aim for, now the player knows enough to play.</summary>
public sealed record TutorialSummary(string Title, string Say, IReadOnlyList<string> Aims, string Sign);

/// <summary>The tutorial (content/tutorial/tutorial.json; docs/TUTORIAL.md): the start and the seed it is played from, the mentor, the
/// parts and steps in order, the closing card, and what is set up so that what it teaches happens: raiders a lane from the house's
/// fleet, a motion before the Senate, and the mentor's own report in the first year.</summary>
public sealed class TutorialCatalog
{
    public string Start { get; init; } = "";
    public ulong Seed { get; init; }
    public TutorialMentor Mentor { get; init; } = new("", "", "male", 60, "", "");
    /// <summary>The parts of the game in the order the steps take them, by id, with their names ("map": "The map and the top bar").</summary>
    public IReadOnlyList<(string Id, string Name)> Parts { get; init; } = Array.Empty<(string, string)>();
    public IReadOnlyList<TutorialStep> Steps { get; init; } = Array.Empty<TutorialStep>();
    public TutorialSummary Summary { get; init; } = new("", "", Array.Empty<string>(), "");
    /// <summary>The system the raiders are set in for the first battle, and what they are called.</summary>
    public string RaidersAt { get; init; } = "";
    public string RaidersName { get; init; } = "";
    /// <summary>The motion moved for the first vote: its kind, the house that moves it, and what it names (a region, a house).</summary>
    public string MotionKind { get; init; } = "";
    public string MotionBy { get; init; } = "";
    public string MotionTarget { get; init; } = "";
    /// <summary>The report the mentor brings in the first year (an event id, drawn by its world flag).</summary>
    public string Opening { get; init; } = "";

    public static TutorialCatalog Empty { get; } = new();
    public bool IsEmpty => Steps.Count == 0;

    public TutorialStep? Step(string id) => Steps.FirstOrDefault(s => s.Id == id);
    public int IndexOf(string id) { for (int i = 0; i < Steps.Count; i++) if (Steps[i].Id == id) return i; return -1; }
    public string PartName(string id) { foreach (var p in Parts) if (p.Id == id) return p.Name; return ""; }

    public static TutorialCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "tutorial", "tutorial.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement;
        static List<string> Strings(JsonElement el, string name) =>
            el.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : new List<string>();
        var mentor = root.TryGetProperty("mentor", out var m) && m.ValueKind == JsonValueKind.Object
            ? new TutorialMentor(ConditionParser.OptStr(m, "name", ""), ConditionParser.OptStr(m, "title", ""), ConditionParser.OptStr(m, "sex", "male"),
                ConditionParser.Int(m, "age", 60), ConditionParser.OptStr(m, "career", ""), ConditionParser.OptStr(m, "sign", ""))
            : new TutorialMentor("", "", "male", 60, "", "");
        var parts = new List<(string, string)>();
        if (root.TryGetProperty("parts", out var ps) && ps.ValueKind == JsonValueKind.Array)
            foreach (var p in ps.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object)) parts.Add((ConditionParser.OptStr(p, "id", ""), ConditionParser.OptStr(p, "name", "")));
        var steps = new List<TutorialStep>();
        if (root.TryGetProperty("steps", out var st) && st.ValueKind == JsonValueKind.Array)
            foreach (var el in st.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
                steps.Add(new TutorialStep(ConditionParser.OptStr(el, "id", ""), ConditionParser.OptStr(el, "part", ""), ConditionParser.OptStr(el, "title", ""),
                    ConditionParser.OptStr(el, "say", ""), ConditionParser.OptStr(el, "do", ""), ConditionParser.OptStr(el, "done", ""),
                    ConditionParser.OptStr(el, "show", ""), Strings(el, "ring"), ConditionParser.OptStr(el, "in", ""), ConditionParser.OptStr(el, "hint", "")));
        var summary = root.TryGetProperty("summary", out var su) && su.ValueKind == JsonValueKind.Object
            ? new TutorialSummary(ConditionParser.OptStr(su, "title", ""), ConditionParser.OptStr(su, "say", ""), Strings(su, "aims"), ConditionParser.OptStr(su, "sign", ""))
            : new TutorialSummary("", "", Array.Empty<string>(), "");
        var setup = root.TryGetProperty("setup", out var se) && se.ValueKind == JsonValueKind.Object ? se : default;
        bool has = setup.ValueKind == JsonValueKind.Object;
        var motion = has && setup.TryGetProperty("motion", out var mo) && mo.ValueKind == JsonValueKind.Object ? mo : default;
        bool hasMotion = motion.ValueKind == JsonValueKind.Object;
        return new TutorialCatalog
        {
            Start = ConditionParser.OptStr(root, "start", ""),
            Seed = root.TryGetProperty("seed", out var sd) && sd.ValueKind == JsonValueKind.Number && sd.TryGetUInt64(out var seed) ? seed : 1,
            Mentor = mentor, Parts = parts, Steps = steps, Summary = summary,
            RaidersAt = has ? ConditionParser.OptStr(setup, "raidersAt", "") : "",
            RaidersName = has ? ConditionParser.OptStr(setup, "raidersName", "") : "",
            Opening = has ? ConditionParser.OptStr(setup, "opening", "") : "",
            MotionKind = hasMotion ? ConditionParser.OptStr(motion, "kind", "") : "",
            MotionBy = hasMotion ? ConditionParser.OptStr(motion, "by", "") : "",
            MotionTarget = hasMotion ? ConditionParser.OptStr(motion, "target", "") : "",
        };
    }
}
