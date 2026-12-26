using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>One side of a fleet battle by itself: its house, its admiral, its ships by class and what it has in store.</summary>
public sealed record SkySideDef(string House, string Colour, string Blood, string Admiral, string Sex, int Age, int Tactics, string Nature, string Fleet, IReadOnlyDictionary<string, int> Ships, IReadOnlyList<string> Edges)
{ public int Hulls => Ships.Values.Sum(); }

/// <summary>A fleet battle by itself, chosen from the title page (docs/MILITARY.md, "A battle by itself").</summary>
public sealed record SkyBattleDef(string Id, string Name, string Place, string Planet, bool Belt, string When, string Line, IReadOnlyList<SkySideDef> Sides, double Tilt = 0);

public sealed class SkyCatalog
{
    public IReadOnlyList<SkyBattleDef> Battles { get; }
    public SkyCatalog(IEnumerable<SkyBattleDef> b) => Battles = b.ToList();
    public static SkyCatalog Empty { get; } = new(Array.Empty<SkyBattleDef>());
    public static SkyCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "sky", "battles.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? "";
        static SkySideDef Side(JsonElement e) => new(S(e, "house"), S(e, "colour"), S(e, "blood"), S(e, "admiral"), S(e, "sex"), e.GetProperty("age").GetInt32(), e.GetProperty("tactics").GetInt32(), S(e, "nature"), S(e, "fleet"),
            e.GetProperty("ships").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetInt32()), e.GetProperty("edges").EnumerateArray().Select(x => x.GetString() ?? "").ToList());
        return new SkyCatalog(doc.RootElement.GetProperty("battles").EnumerateArray().Select(e => new SkyBattleDef(S(e, "id"), S(e, "name"), S(e, "place"), S(e, "planet"), e.GetProperty("belt").GetBoolean(), S(e, "when"), S(e, "line"), e.GetProperty("sides").EnumerateArray().Select(Side).ToList(), e.TryGetProperty("tilt", out var t) ? t.GetDouble() : 0)));
    }
}
