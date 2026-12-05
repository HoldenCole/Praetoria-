using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>A free company of the Reach as the content gives it (content/fleets/companies.json; docs/MILITARY.md, "Free companies"):
/// its name, its captain and the captain's skill, its hulls, what it asks a year, its temper and the harbour it waits at.</summary>
public sealed class FreeCompanyDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Captain { get; init; } = "";
    /// <summary>"female" or "male": how the captain is spoken of.</summary>
    public string Sex { get; init; } = "";
    public int Tactics { get; init; }
    public int Gunnery { get; init; }
    public int Leadership { get; init; }
    /// <summary>Its hulls by ship class, as it waits at full strength.</summary>
    public IReadOnlyDictionary<string, int> Ships { get; init; } = new Dictionary<string, int>();
    /// <summary>Credits a year at full strength and with no scars.</summary>
    public int Price { get; init; }
    /// <summary>"steady" (never changes sides), "greedy" (changes for a quarter more), "fickle" (for a tenth more).</summary>
    public string Temper { get; init; } = "steady";
    /// <summary>The system it waits at between hires.</summary>
    public string Harbour { get; init; } = "";
    public string Description { get; init; } = "";
    public int Hulls => Ships.Values.Sum();
}

public sealed class FreeCompanyCatalog
{
    public static readonly string[] Tempers = { "steady", "greedy", "fickle" };
    private readonly Dictionary<string, FreeCompanyDef> _byId;
    public FreeCompanyCatalog(IEnumerable<FreeCompanyDef> defs) { Defs = defs.ToList(); _byId = Defs.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First()); }
    public static FreeCompanyCatalog Empty { get; } = new(Array.Empty<FreeCompanyDef>());
    public IReadOnlyList<FreeCompanyDef> Defs { get; }
    public FreeCompanyDef? Def(string id) => _byId.TryGetValue(id, out var d) ? d : null;
    public bool IsEmpty => Defs.Count == 0;

    /// <summary>Every "companies" array in content/fleets/*.json.</summary>
    public static FreeCompanyCatalog LoadFromDirectory(string contentRoot)
    {
        var dir = Path.Combine(contentRoot, "fleets"); if (!Directory.Exists(dir)) return Empty;
        var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var defs = new List<FreeCompanyDef>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), opts);
            if (!doc.RootElement.TryGetProperty("companies", out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                var ships = new Dictionary<string, int>();
                if (el.TryGetProperty("ships", out var s) && s.ValueKind == JsonValueKind.Object)
                    foreach (var p in s.EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.Number) ships[p.Name] = p.Value.GetInt32();
                var captain = el.TryGetProperty("captain", out var c) && c.ValueKind == JsonValueKind.Object ? c : default;
                defs.Add(new FreeCompanyDef
                {
                    Id = ConditionParser.Str(el, "id"),
                    Name = ConditionParser.OptStr(el, "name", ""),
                    Captain = captain.ValueKind == JsonValueKind.Object ? ConditionParser.OptStr(captain, "name", "") : "",
                    Sex = captain.ValueKind == JsonValueKind.Object ? ConditionParser.OptStr(captain, "sex", "") : "",
                    Tactics = captain.ValueKind == JsonValueKind.Object ? ConditionParser.Int(captain, "tactics", 0) : 0,
                    Gunnery = captain.ValueKind == JsonValueKind.Object ? ConditionParser.Int(captain, "gunnery", 0) : 0,
                    Leadership = captain.ValueKind == JsonValueKind.Object ? ConditionParser.Int(captain, "leadership", 0) : 0,
                    Ships = ships,
                    Price = ConditionParser.Int(el, "price", 0),
                    Temper = ConditionParser.OptStr(el, "temper", "steady"),
                    Harbour = ConditionParser.OptStr(el, "harbour", ""),
                    Description = ConditionParser.OptStr(el, "description", "")
                });
            }
        }
        return new FreeCompanyCatalog(defs);
    }

    /// <summary>What is wrong with the companies against the ship classes and the systems of the Reach (the validator's word).</summary>
    public IEnumerable<string> Problems(IEnumerable<string> classIds, Func<string, bool> isSystem)
    {
        var classes = classIds.ToHashSet(StringComparer.Ordinal); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in Defs)
        {
            if (!seen.Add(d.Id)) yield return $"{d.Id}: two companies have this id";
            if (string.IsNullOrWhiteSpace(d.Name)) yield return $"{d.Id}: no name";
            if (string.IsNullOrWhiteSpace(d.Captain)) yield return $"{d.Id}: no captain";
            if (d.Sex is not ("female" or "male")) yield return $"{d.Id}: the captain's sex is \"female\" or \"male\"";
            if (d.Tactics is < 0 or > 10 || d.Gunnery is < 0 or > 10 || d.Leadership is < 0 or > 10) yield return $"{d.Id}: a captain's skill is 0 to 10";
            if (d.Ships.Count == 0 || d.Hulls < 2) yield return $"{d.Id}: a company has two hulls or more";
            foreach (var (cls, n) in d.Ships) { if (!classes.Contains(cls)) yield return $"{d.Id}: no ship class \"{cls}\""; if (n <= 0) yield return $"{d.Id}: {cls} must be one or more"; }
            if (d.Price <= 0) yield return $"{d.Id}: a price above nothing";
            if (!Tempers.Contains(d.Temper)) yield return $"{d.Id}: temper is one of {string.Join(", ", Tempers)}";
            if (!isSystem(d.Harbour)) yield return $"{d.Id}: no system \"{d.Harbour}\" for its harbour";
        }
    }
}
