using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>A war to be fought by itself (content/conquest; docs/CONQUEST.md): its map, its two sides, its people, and its one rule of its own.</summary>
public sealed record WarDef(string Id, string Name, string When, string Line, int Seasons, int First, string Prize, int Need, WarRule Rule, IReadOnlyList<WarSideDef> Sides, IReadOnlyList<WarWorldDef> Worlds, IReadOnlyList<(string A, string B)> Lanes, IReadOnlyList<WarPersonDef> People)
{
    public WarWorldDef World(string id) => Worlds.First(w => w.Id == id);
    /// <summary>The blood a person's face is painted from: their own, or their side's.</summary>
    public string Blood(string person) => Person(person) is { } p ? p.Blood.Length > 0 ? p.Blood : Sides[p.Side].Blood : "";
    public WarPersonDef? Person(string id) => People.FirstOrDefault(p => p.Id == id);
    private Dictionary<string, List<string>>? _next;
    /// <summary>The worlds a lane away.</summary>
    public IReadOnlyList<string> Next(string id)
    {
        if (_next == null) { var n = Worlds.ToDictionary(w => w.Id, _ => new List<string>()); foreach (var (a, b) in Lanes) { n[a].Add(b); n[b].Add(a); } _next = n; }
        return _next.TryGetValue(id, out var l) ? l : Array.Empty<string>();
    }
}

/// <summary>What only this war has. Kind "yard": whoever holds World gets a hull there every Every seasons. "engines": every Every seasons the side's own engines strike a hull of its lists.</summary>
public sealed record WarRule(string Kind, int Side, string World, int Every, string Class, string Text, string Says);

/// <summary>A side: how it opens, what it must do, how its war is told when it is won or lost; its fleets; and the names it gives to what it builds.</summary>
public sealed record WarSideDef(string House, string Short, string Colour, string Blood, string Seat, int Supply, string Opening, string Aim, string Won, string Lost, IReadOnlyList<WarFleetDef> Fleets, IReadOnlyList<string> Ships, IReadOnlyList<string> Companies);
public sealed record WarFleetDef(string Id, string Name, string At, string Admiral, string Captain, IReadOnlyList<(string Class, string Name)> Ships, IReadOnlyList<(string Kind, string Name)> Companies);

/// <summary>A world of the war. Mirror: its field is the painted one the other way about. Places: what its own people call the parts of it, in the order of ground.json. Opens: how it took it when the first fleet came, while it was nobody's. Kind: "open" (falls to whoever comes, unless somebody is left to hold it), "fort" or "seat". Planet: the look of it. Ground: the field it is fought over on.</summary>
public sealed record WarWorldDef(string Id, string Name, double X, double Y, string Planet, string Ground, string Kind, int Worth, int Owner, int Belt, bool Giant, string Line, string Warden, IReadOnlyList<(string Kind, string Name)> Garrison, bool Mirror, string Opens, IReadOnlyList<string> Places);
public sealed record WarPersonDef(string Id, int Side, string Role, string Name, string Sex, int Age, int Tactics, string Line, GroundVoice? Voice, string Won, string Lost, string Blood = "");

public sealed class ConquestCatalog
{
    public IReadOnlyList<WarDef> Wars { get; }
    public ConquestCatalog(IEnumerable<WarDef> w) => Wars = w.ToList();
    public static ConquestCatalog Empty { get; } = new(Array.Empty<WarDef>());
    public WarDef? Def(string id) => Wars.FirstOrDefault(w => w.Id == id);

    public static ConquestCatalog LoadFromDirectory(string contentRoot)
    {
        var dir = Path.Combine(contentRoot, "conquest"); if (!Directory.Exists(dir)) return Empty;
        return new(Directory.EnumerateFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal).Select(Read).OrderBy(x => x.Order).Select(x => x.War));
    }
    private static (int Order, WarDef War) Read(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var r = doc.RootElement;
        static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetString() ?? "" : ""; static int I(JsonElement e, string k, int or = 0) => e.TryGetProperty(k, out var v) ? v.GetInt32() : or;
        static List<JsonElement> A(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.EnumerateArray().ToList() : new();
        static List<string> L(JsonElement e, string k) => A(e, k).Select(x => x.GetString() ?? "").ToList();
        static List<(string, string)> P(JsonElement e, string k) => A(e, k).Select(x => (x[0].GetString() ?? "", x[1].GetString() ?? "")).ToList();
        static GroundVoice? V(JsonElement e) => e.TryGetProperty("voice", out var v) ? new(L(v, "took"), L(v, "lost"), S(v, "low"), S(v, "won"), S(v, "fell"), S(v, "last")) : null;
        var u = r.GetProperty("rule");
        return (I(r, "order"), new WarDef(S(r, "id"), S(r, "name"), S(r, "when"), S(r, "line"), I(r, "seasons"), I(r, "first"), S(r, "prize"), I(r, "need"), new(S(u, "kind"), I(u, "side", -1), S(u, "world"), I(u, "every", 2), S(u, "class"), S(u, "text"), S(u, "says")),
            A(r, "sides").Select(s => new WarSideDef(S(s, "house"), S(s, "short"), S(s, "colour"), S(s, "blood"), S(s, "seat"), I(s, "supply"), S(s, "opening"), S(s, "aim"), S(s, "won"), S(s, "lost"),
                A(s, "fleets").Select(f => new WarFleetDef(S(f, "id"), S(f, "name"), S(f, "at"), S(f, "admiral"), S(f, "captain"), P(f, "ships"), P(f, "companies"))).ToList(), L(s, "ships"), L(s, "companies"))).ToList(),
            A(r, "worlds").Select(w => new WarWorldDef(S(w, "id"), S(w, "name"), w.GetProperty("x").GetDouble(), w.GetProperty("y").GetDouble(), S(w, "planet"), S(w, "ground"), S(w, "kind"), I(w, "worth"), I(w, "owner", -1), I(w, "belt"), w.TryGetProperty("giant", out var g) && g.GetBoolean(), S(w, "line"), S(w, "warden"), P(w, "garrison"), w.TryGetProperty("mirror", out var m) && m.GetBoolean(), S(w, "opens"), L(w, "places"))).ToList(),
            P(r, "lanes"), A(r, "people").Select(p => new WarPersonDef(S(p, "id"), I(p, "side"), S(p, "role"), S(p, "name"), S(p, "sex"), I(p, "age"), I(p, "tactics"), S(p, "line"), V(p), S(p, "won") is { Length: > 0 } a ? a : V(p)?.Won ?? "", S(p, "lost") is { Length: > 0 } b ? b : V(p)?.Fell ?? "", S(p, "blood"))).ToList()));
    }
}
