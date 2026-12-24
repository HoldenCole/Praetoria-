using System.Text.Json;
using Praetoria.Core.Events;

namespace Praetoria.Core.Data;

/// <summary>One way of acting that a head of a house comes to be known for: the trait it ends in, "nature" or "aptitude", the ways an answer of
/// this one takes a step back from, and what it comes to in a line.</summary>
public sealed record ConductWay(string Id, string Kind, IReadOnlyList<string> Against, string Says);

/// <summary>Which answers show which nature (content/conduct.json; docs/EVENTS.md, "What they say of you").</summary>
public sealed class ConductCatalog
{
    private readonly List<ConductWay> _ways = new();
    private readonly Dictionary<string, string> _of = new(StringComparer.Ordinal);
    private Dictionary<Choice, string> _byChoice = new(ReferenceEqualityComparer.Instance);
    public static ConductCatalog Empty { get; } = new();
    public IReadOnlyList<ConductWay> Ways => _ways;
    /// <summary>"event:choice" to the way it shows.</summary>
    public IReadOnlyDictionary<string, string> Answers => _of;
    /// <summary>After this many answers of a way, an answer kept for that nature opens; after this many, people call the head by it.</summary>
    public int Opens { get; private set; } = 2;
    public int Known { get; private set; } = 4;
    public ConductWay? Way(string id) => _ways.FirstOrDefault(w => w.Id == id);

    /// <summary>The way an answer shows: the one it is written under, else the nature it is kept for.</summary>
    public string WayOf(Choice choice) => _byChoice.TryGetValue(choice, out var way) ? way : "";

    /// <summary>Each written answer matched to its report's, so that a chip can be drawn from the answer alone.</summary>
    internal ConductCatalog Bind(IEnumerable<EventDef> events)
    {
        var by = new Dictionary<Choice, string>(ReferenceEqualityComparer.Instance);
        foreach (var e in events)
            foreach (var c in e.Choices)
            {
                if (e.Id.StartsWith(Presentation.Conduct.CalledPrefix, StringComparison.Ordinal)) continue;
                if (_of.TryGetValue(e.Id + ":" + c.Id, out var way)) by[c] = way;
                else if (c.Requirements.OfType<TraitCondition>().FirstOrDefault(t => t is { Present: true, Role: "self" } && Way(t.Trait) != null) is { } kept) by[c] = kept.Trait;
            }
        _byChoice = by; return this;
    }

    public static ConductCatalog LoadFromDirectory(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "conduct.json"); if (!File.Exists(path)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement; var cat = new ConductCatalog { Opens = root.GetProperty("opens").GetInt32(), Known = root.GetProperty("known").GetInt32() };
        static List<string> List(JsonElement o, string k) => o.GetProperty(k).EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        foreach (var w in root.GetProperty("ways").EnumerateArray())
        {
            string id = ConditionParser.Str(w, "id"); cat._ways.Add(new ConductWay(id, ConditionParser.Str(w, "kind"), List(w, "against"), ConditionParser.Str(w, "says")));
            foreach (var a in List(w, "answers")) cat._of[a] = id;
        }
        return cat;
    }
}
