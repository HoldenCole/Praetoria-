using System.Text.Json;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Data;

/// <summary>One side of a written battle: whose it is, its captain, and its companies as (kind, name).</summary>
public sealed record GroundSideDef(string House, string Colour, string Captain, string Sex, int Age, int Tactics, string Blood, IReadOnlyList<(string Kind, string Name)> Companies, GroundVoice Voice);

/// <summary>What a captain says when a post is taken or lost and when will runs low; and what became of them if their side won or fell.</summary>
public sealed record GroundVoice(IReadOnlyList<string> Took, IReadOnlyList<string> Lost, string Low, string Won, string Fell, string Last);

/// <summary>A battle on the ground to be fought by itself (content/ground/ground.json; docs/GROUND.md). Sky: the side that holds the sky, −1 for neither. Chance: the attacker's, in a hundred, as measured between two good captains.</summary>
public sealed record GroundBattleDef(string Id, string World, string Name, string When, string Line, string Opening, IReadOnlyList<string> Posts, int Sky, int Chance, GroundSideDef Attacker, GroundSideDef Defender)
{
    public GroundSideDef Side(int s) => s == 0 ? Attacker : Defender;
    /// <summary>The battle drawn up, the player on the side given.</summary>
    public GroundBattle Start(int player, ulong seed)
    {
        GroundSide Of(GroundSideDef d, int s) => new() { Name = d.House, Colour = d.Colour, Captain = d.Captain, Sex = d.Sex, Age = d.Age, Tactics = d.Tactics, SkyStrike = Sky == s };
        var b = GroundSystem.Draw(Id, seed, World, Attacker.Companies.Select(c => c.Kind).ToList(), Defender.Companies.Select(c => c.Kind).ToList(), Of(Attacker, 0), Of(Defender, 1));
        b.World = Name; b.Player = player; var names = Attacker.Companies.Concat(Defender.Companies).ToList();
        for (int i = 0; i < names.Count; i++) b.Companies[i].Name = names[i].Name;
        b.Chance = Chance; return b;
    }
}

public sealed class GroundCatalog
{
    public IReadOnlyList<GroundBattleDef> Battles { get; }
    public GroundCatalog(IEnumerable<GroundBattleDef> b) => Battles = b.ToList();
    public static GroundCatalog Empty { get; } = new(Array.Empty<GroundBattleDef>());
    public GroundBattleDef? Def(string id) => Battles.FirstOrDefault(b => b.Id == id);

    public static GroundCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "ground", "ground.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? ""; static int I(JsonElement e, string k) => e.GetProperty(k).GetInt32();
        static GroundSideDef Side(JsonElement e) => new(S(e, "house"), S(e, "colour"), S(e, "captain"), S(e, "sex"), I(e, "age"), I(e, "tactics"), S(e, "blood"),
            e.GetProperty("companies").EnumerateArray().Select(c => (c[0].GetString() ?? "", c[1].GetString() ?? "")).ToList(), Voice(e.GetProperty("voice")));
        static List<string> L(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        static GroundVoice Voice(JsonElement e) => new(L(e, "took"), L(e, "lost"), S(e, "low"), S(e, "won"), S(e, "fell"), S(e, "last"));
        return new GroundCatalog(doc.RootElement.GetProperty("battles").EnumerateArray().Select(e => new GroundBattleDef(S(e, "id"), S(e, "world"), S(e, "name"), S(e, "when"), S(e, "line"), S(e, "opening"),
            e.GetProperty("posts").EnumerateArray().Select(p => p.GetString() ?? "").ToList(), I(e, "sky"), I(e, "chance"), Side(e.GetProperty("attacker")), Side(e.GetProperty("defender")))).ToList());
    }
}
