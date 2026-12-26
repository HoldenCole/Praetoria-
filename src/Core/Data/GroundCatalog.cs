using System.Text.Json;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Data;

/// <summary>One side of a written battle: whose it is, its captain, and its companies as (kind, name).</summary>
public sealed record GroundSideDef(string House, string Colour, string Captain, string Sex, int Age, int Tactics, string Blood, IReadOnlyList<(string Kind, string Name)> Companies, GroundVoice Voice, string Person = "");

/// <summary>What a captain says when a company of the enemy's breaks, or one of their own, and when will runs low; and what became of them if their side won or fell.</summary>
public sealed record GroundVoice(IReadOnlyList<string> Took, IReadOnlyList<string> Lost, string Low, string Won, string Fell, string Last);

/// <summary>What the people there call a part of the field, so that a report can say where a thing happened. It has no edge and is worth nothing.</summary>
public sealed record GroundPlace(string Name, double X, double Y);

/// <summary>A battle on the ground to be fought by itself (content/ground/ground.json; docs/GROUND.md). Sky: the side that holds the sky, −1 for neither. Chance: the attacker's, in a hundred, as measured between two good captains.</summary>
public sealed record GroundBattleDef(string Id, string World, string Name, string When, string Line, string Opening, IReadOnlyList<GroundPlace> Places, int Sky, int Chance, GroundSideDef Attacker, GroundSideDef Defender)
{
    public GroundSideDef Side(int s) => s == 0 ? Attacker : Defender;
    /// <summary>The battle drawn up, the player on the side given.</summary>
    public GroundBattle Start(GroundField field, int player, ulong seed)
    {
        GroundSide Of(GroundSideDef d, int s) => new() { Name = d.House, Colour = d.Colour, Captain = d.Captain, Sex = d.Sex, Age = d.Age, Tactics = d.Tactics, SkyStrike = Sky == s };
        var b = GroundSystem.Draw(Id, seed, field, Attacker.Companies.Select(c => c.Kind).ToList(), Defender.Companies.Select(c => c.Kind).ToList(), Of(Attacker, 0), Of(Defender, 1));
        b.World = Name; b.Player = player; var names = Attacker.Companies.Concat(Defender.Companies).ToList();
        for (int i = 0; i < names.Count; i++) b.Companies[i].Name = names[i].Name;
        b.Chance = Chance; return b;
    }
}

public sealed class GroundCatalog
{
    public IReadOnlyList<GroundBattleDef> Battles { get; }
    /// <summary>The kinds of ground, by the world's kind.</summary>
    public IReadOnlyDictionary<string, GroundField> Fields { get; }
    public GroundCatalog(IEnumerable<GroundBattleDef> b, IReadOnlyDictionary<string, GroundField> f) { Battles = b.ToList(); Fields = f; }
    public static GroundCatalog Empty { get; } = new(Array.Empty<GroundBattleDef>(), new Dictionary<string, GroundField>());
    public GroundBattle Start(GroundBattleDef d, int player, ulong seed) => d.Start(Fields[d.World], player, seed);
    public GroundBattleDef? Def(string id) => Battles.FirstOrDefault(b => b.Id == id);

    public static GroundCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "ground", "ground.json"); if (!File.Exists(file)) return Empty;
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var doc = JsonDocument.Parse(File.ReadAllText(file), options); using var land = JsonDocument.Parse(File.ReadAllText(Path.Combine(contentRoot, "ground", "grounds.json")), options);
        static double D(JsonElement e, int i) => e[i].GetDouble();
        var fields = land.RootElement.EnumerateObject().ToDictionary(o => o.Name, o => new GroundField(o.Name, o.Value.GetProperty("land").GetDouble(),
            o.Value.GetProperty("solid").EnumerateArray().Select(a => new GroundField.Block(D(a, 0), D(a, 1), D(a, 2), D(a, 3), D(a, 4), D(a, 5))).ToList(), o.Value.GetProperty("soft").EnumerateArray().Select(a => new GroundField.Shelter(D(a, 0), D(a, 1), D(a, 2), D(a, 3))).ToList()));
        static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? ""; static int I(JsonElement e, string k) => e.GetProperty(k).GetInt32();
        static GroundSideDef Side(JsonElement e) => new(S(e, "house"), S(e, "colour"), S(e, "captain"), S(e, "sex"), I(e, "age"), I(e, "tactics"), S(e, "blood"),
            e.GetProperty("companies").EnumerateArray().Select(c => (c[0].GetString() ?? "", c[1].GetString() ?? "")).ToList(), Voice(e.GetProperty("voice")), e.TryGetProperty("person", out var who) ? who.GetString() ?? "" : "");
        static List<string> L(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        static GroundVoice Voice(JsonElement e) => new(L(e, "took"), L(e, "lost"), S(e, "low"), S(e, "won"), S(e, "fell"), S(e, "last"));
        return new GroundCatalog(doc.RootElement.GetProperty("battles").EnumerateArray().Select(e => new GroundBattleDef(S(e, "id"), S(e, "world"), S(e, "name"), S(e, "when"), S(e, "line"), S(e, "opening"),
            e.GetProperty("places").EnumerateArray().Select(p => new GroundPlace(p[0].GetString() ?? "", D(p, 1), D(p, 2))).ToList(), I(e, "sky"), I(e, "chance"), Side(e.GetProperty("attacker")), Side(e.GetProperty("defender")))).ToList(), fields);
    }
}
