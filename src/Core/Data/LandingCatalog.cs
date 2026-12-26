using System.Text.Json;
using Praetoria.Core.State;

namespace Praetoria.Core.Data;

/// <summary>What is written for a landing in the saga (content/ground/landings.json; docs/GROUND.md, "A landing in the war"): names for the ground, the companies and the garrisons, and what officers say in the field.</summary>
public sealed class LandingCatalog
{
    public IReadOnlyDictionary<string, List<List<string>>> Places { get; private init; } = new Dictionary<string, List<List<string>>>();
    public IReadOnlyDictionary<string, List<string>> Companies { get; private init; } = new Dictionary<string, List<string>>();
    public IReadOnlyDictionary<string, List<string>> Garrison { get; private init; } = new Dictionary<string, List<string>>();
    public IReadOnlyDictionary<string, List<string>> Openings { get; private init; } = new Dictionary<string, List<string>>();
    public IReadOnlyList<GroundVoice> Voices { get; private init; } = Array.Empty<GroundVoice>();
    /// <summary>The kinds of ground a landing may be fought over (content/ground/grounds.json), and where the marks on each stand.</summary>
    public GroundCatalog Ground { get; private init; } = GroundCatalog.Empty;
    /// <summary>Whether landings can be fought at all: the ground and its words were found.</summary>
    public bool Ready => Voices.Count > 0 && Ground.Fields.Count > 0;

    public static LandingCatalog Empty { get; } = new();
    public static LandingCatalog LoadFromDirectory(string contentRoot, GroundCatalog ground)
    {
        var file = Path.Combine(contentRoot, "ground", "landings.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var r = doc.RootElement;
        static List<string> L(JsonElement e) => e.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        static Dictionary<string, List<string>> D(JsonElement e) => e.EnumerateObject().ToDictionary(p => p.Name, p => L(p.Value));
        static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? "";
        return new LandingCatalog
        {
            Ground = ground, Places = r.GetProperty("places").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(L).ToList()),
            Companies = D(r.GetProperty("companies")), Garrison = D(r.GetProperty("garrison")), Openings = D(r.GetProperty("openings")),
            Voices = r.GetProperty("voices").EnumerateArray().Select(v => new GroundVoice(L(v.GetProperty("took")), L(v.GetProperty("lost")), S(v, "low"), S(v, "won"), S(v, "fell"), S(v, "last"))).ToList(),
        };
    }
}
