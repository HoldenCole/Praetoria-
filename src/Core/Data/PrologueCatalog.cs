using System.Text.Json;
using Praetoria.Core.Events;

namespace Praetoria.Core.Data;

/// <summary>An answer to the last of a start's opening scenes: its words, what is said to it and how their face is set, the line it leaves in
/// "How you came here", and what it does.</summary>
public sealed record PrologueChoice(string Id, string Label, string Mood, string Says, string Came, IReadOnlyList<IEffect> Effects);

/// <summary>One opening scene: its title, its painting, whose face stands beside it ("" for nobody's), its words by paragraph, and on the
/// last its answers. <paramref name="Age"/> is how old they were then, for a scene of years ago; 0 for as they are now. In the words and the effects "who" is that person and "self" the player's.</summary>
public sealed record PrologueScene(string Title, string Scene, string Who, string Text, IReadOnlyList<PrologueChoice> Choices, int Age = 0);

/// <summary>How each start came here, told in scenes before the first year (content/prologue.json; docs/EVENTS.md, "How you came here").</summary>
public sealed class PrologueCatalog
{
    private readonly Dictionary<string, IReadOnlyList<PrologueScene>> _of = new(StringComparer.Ordinal);
    public static PrologueCatalog Empty { get; } = new();
    public IReadOnlyDictionary<string, IReadOnlyList<PrologueScene>> All => _of;
    public IReadOnlyList<PrologueScene> Of(string start) => _of.TryGetValue(start, out var s) ? s : Array.Empty<PrologueScene>();

    public static PrologueCatalog LoadFromDirectory(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "prologue.json"); if (!File.Exists(path)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var cat = new PrologueCatalog();
        foreach (var o in doc.RootElement.GetProperty("openings").EnumerateArray())
            cat._of[ConditionParser.Str(o, "start")] = o.GetProperty("scenes").EnumerateArray().Select(s => new PrologueScene(ConditionParser.Str(s, "title"), ConditionParser.Str(s, "scene"),
                ConditionParser.OptStr(s, "who", ""), ConditionParser.Str(s, "text"),
                s.TryGetProperty("choices", out var cs) ? cs.EnumerateArray().Select(c => new PrologueChoice(ConditionParser.Str(c, "id"), ConditionParser.Str(c, "label"), ConditionParser.OptStr(c, "mood", "calm"),
                    ConditionParser.Str(c, "says"), ConditionParser.Str(c, "came"), EffectParser.ParseList(c.GetProperty("effects")))).ToList() : new List<PrologueChoice>(), ConditionParser.Int(s, "age", 0))).ToList();
        return cat;
    }
}
