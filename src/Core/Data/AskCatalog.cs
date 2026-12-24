using System.Text.Json;
using Praetoria.Core.Events;

namespace Praetoria.Core.Data;

/// <summary>One kind of small thing somebody at the table asks for (content/asks.json): how it is asked, what it comes to, and the thanks.</summary>
public sealed record AskWords(string Do, IReadOnlyList<string> Says, IReadOnlyList<string> Thanks);

/// <summary>The words of the small things asked for, one a year (docs/GOALS.md, "One small thing a year").</summary>
public sealed class AskCatalog
{
    private readonly Dictionary<string, AskWords> _of = new(StringComparer.Ordinal);
    public static AskCatalog Empty { get; } = new();
    public IReadOnlyDictionary<string, AskWords> All => _of;
    public AskWords? Of(string kind) => _of.TryGetValue(kind, out var a) ? a : null;

    public static AskCatalog LoadFromDirectory(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "asks.json"); if (!File.Exists(path)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var cat = new AskCatalog();
        static List<string> Lines(JsonElement o, string k) => o.GetProperty(k).EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        foreach (var p in doc.RootElement.GetProperty("asks").EnumerateObject()) cat._of[p.Name] = new AskWords(ConditionParser.Str(p.Value, "do"), Lines(p.Value, "says"), Lines(p.Value, "thanks"));
        return cat;
    }
}
