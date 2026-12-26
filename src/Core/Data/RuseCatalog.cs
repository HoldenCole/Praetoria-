using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>What a ruse of war is, in words: its name, what is done and what for, the picture, how it goes when it works and when it does not, and how it is found out.</summary>
public sealed record RuseDef(string Id, string Name, string Icon, string Scene, string What, string When, string Works, string Fails, string Found, string Traced, string Again = "", string FailsAgain = "");

/// <summary>The ruses of war (content/war/ruses.json; docs/MILITARY.md, "Ruses of war").</summary>
public sealed class RuseCatalog
{
    public IReadOnlyList<RuseDef> Defs { get; }
    public RuseCatalog(IEnumerable<RuseDef> d) => Defs = d.ToList();
    public static RuseCatalog Empty { get; } = new(Array.Empty<RuseDef>());
    public RuseDef? Def(string id) => Defs.FirstOrDefault(d => d.Id == id);
    public static RuseCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "war", "ruses.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? "";
        return new RuseCatalog(doc.RootElement.GetProperty("ruses").EnumerateArray().Select(e => new RuseDef(S(e, "id"), S(e, "name"), S(e, "icon"), S(e, "scene"), S(e, "what"), S(e, "when"), S(e, "works"), S(e, "fails"), S(e, "found"), S(e, "traced"), e.TryGetProperty("again", out var a) ? a.GetString() ?? "" : "", e.TryGetProperty("failsAgain", out var g) ? g.GetString() ?? "" : "")));
    }
}
