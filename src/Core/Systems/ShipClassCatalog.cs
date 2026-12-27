using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>A hull class (GDD §6 fleet composition) — data from /content/fleets/ship_classes.json.</summary>
public sealed class ShipClassDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public int Attack { get; init; } = 1;
    public int Defense { get; init; } = 1;
    public Resources Cost { get; init; } = new();
    public Resources Upkeep { get; init; } = new();
    /// <summary>Minimum title rank of the building house (0 = anyone).</summary>
    public int MinTitleRank { get; init; }
    /// <summary>Specialization the laying-down holding must have, or null for any. Several may be given, split by "|": a carrier is laid
    /// down at a shipyard world or an orbital yard (round 2, I-08: "the yard is an orbital yard and it will not lay down a carrier").</summary>
    public string? Requires { get; init; }
    /// <summary>The specializations any one of which lays the class down; empty for any world.</summary>
    public IReadOnlyList<string> RequiresAny => Requires == null ? Array.Empty<string>() : Requires.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    /// <summary>May a holding of this specialization lay the class down?</summary>
    public bool BuiltAt(string specialization) => Requires == null || RequiresAny.Contains(specialization);
    /// <summary>The kinds of world that lay the class down, in words: "a shipyard world or an orbital yard". <paramref name="name"/> gives
    /// a specialization's name; without it the id is said in words.</summary>
    public string NeedSays(Func<string, string?>? name = null) =>
        string.Join(" or ", RequiresAny.Select(id => Counted.A((name?.Invoke(id) ?? id.Replace('_', ' ')).ToLowerInvariant())));
    /// <summary>The months a hull of the class takes on the slips (docs/MILITARY.md, "The shipyard"): it joins its fleet at the turn of the
    /// year it is launched in. 0 for a class laid down and ready at once (a class written before the yards kept a queue).</summary>
    public int BuildMonths { get; init; }
}

/// <summary>The battle in words (docs/MILITARY.md, "The battle as a scene"), from /content/fleets/battle_words.json: the names hulls are
/// given at launch, a class a list; the field before the first round, by what the system holds; and a pool of lines for each round, by
/// the cards played and the edge, and for the hulls hit and lost. Picked by a hash of the battle and the round, never by chance.</summary>
public sealed class BattleWords
{
    public Dictionary<string, List<string>> HullNames { get; init; } = new();
    /// <summary>What a class's names are joined to when the list has all been given out: "{n} Hand", "Grey {n}".</summary>
    public Dictionary<string, List<string>> HullSeconds { get; init; } = new();
    public Dictionary<string, List<string>> Fields { get; init; } = new();
    public Dictionary<string, List<string>> Rounds { get; init; } = new();
    /// <summary>What crews say of their ships, and what is said of one lost (docs/MILITARY.md, "The lives of ships").</summary>
    public Dictionary<string, List<string>> Ships { get; init; } = new();
    /// <summary>What the crews come to call those who lead them, and what the other commander says before the first shot (docs/MILITARY.md, "The lives of commanders").</summary>
    public Dictionary<string, List<string>> Commanders { get; init; } = new();
    public static BattleWords Empty { get; } = new();
}

public sealed class ShipClassCatalog
{
    /// <summary>The battle in words, loaded beside the classes.</summary>
    public BattleWords Words { get; init; } = BattleWords.Empty;
    private readonly List<ShipClassDef> _defs;
    private readonly Dictionary<string, ShipClassDef> _byId;
    public ShipClassCatalog(IEnumerable<ShipClassDef> defs) { _defs = defs.ToList(); _byId = _defs.ToDictionary(d => d.Id); }
    public static ShipClassCatalog Empty { get; } = new(Array.Empty<ShipClassDef>());
    public IReadOnlyList<ShipClassDef> Defs => _defs;
    public ShipClassDef? ById(string id) => _byId.TryGetValue(id, out var d) ? d : null;
    public bool IsEmpty => _defs.Count == 0;

    /// <summary>A fallback class when the catalog lacks the rules' default (so fleets always have numbers).</summary>
    public static readonly ShipClassDef Generic = new() { Id = "hull", Name = "Hull", Attack = 2, Defense = 2, Cost = new Resources { Materials = 6, Manpower = 3, Credits = 2 }, Upkeep = new Resources { Credits = 1 } };
    public ShipClassDef Resolve(string id) => ById(id) ?? Generic;
}
