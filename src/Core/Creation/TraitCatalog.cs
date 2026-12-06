namespace Praetoria.Core.Creation;

/// <summary>A named, described identity option (GDD §18 — a nature trait, an aptitude trait, or an ambition).</summary>
public sealed class TraitDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    /// <summary>For a temperament or a gift of birth: what it does to the attributes (docs/CHARACTER.md, "Mind and body").</summary>
    public IReadOnlyDictionary<string, int> Mods { get; init; } = new Dictionary<string, int>();
    /// <summary>For a temperament: the traits it stands against; one may not have both.</summary>
    public IReadOnlyList<string> Opposite { get; init; } = Array.Empty<string>();
    /// <summary>For a gift of birth: its price in points in a standard start (an ill one is negative), and its group (one of a group at most).</summary>
    public int Cost { get; init; }
    public string Group { get; init; } = "";
    /// <summary>For an attribute: the skills it governs.</summary>
    public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();
}

/// <summary>
/// The controlled vocabularies as data (BuildSpec §2 /content/traits; docs/PRAETORIA_VOCAB.md §8a/b/d).
/// Until now the engine took traits as bare strings and only the Python pre-flight knew the locked lists;
/// character creation needs names and descriptions to show, so the lists live here. Empty catalog ⇒ no
/// creation-time validation (bare strings, the pre-0.6 behaviour).
/// </summary>
public sealed class TraitCatalog
{
    public IReadOnlyList<TraitDef> Nature { get; }
    public IReadOnlyList<TraitDef> Aptitude { get; }
    public IReadOnlyList<TraitDef> Ambitions { get; }
    /// <summary>The later ambitions: offered to a head whose ambition is won, never chosen at creation nor drawn for a relative (round 2, B-21).</summary>
    public IReadOnlyList<TraitDef> Later { get; private init; } = Array.Empty<TraitDef>();
    /// <summary>The creator's personality besides the natures: each moves the attributes and has an opposite. Never dealt by the dice,
    /// so the houses' people keep the natures they always had.</summary>
    public IReadOnlyList<TraitDef> Temperament { get; init; } = Array.Empty<TraitDef>();
    /// <summary>The six attributes, and the gifts of birth (docs/CHARACTER.md, "Mind and body").</summary>
    public IReadOnlyList<TraitDef> Attributes { get; init; } = Array.Empty<TraitDef>();
    public IReadOnlyList<TraitDef> Gifts { get; init; } = Array.Empty<TraitDef>();

    public TraitCatalog(IEnumerable<TraitDef> nature, IEnumerable<TraitDef> aptitude, IEnumerable<TraitDef> ambitions)
    {
        Nature = nature.ToList();
        Aptitude = aptitude.ToList();
        Ambitions = ambitions.ToList();
    }
    public TraitCatalog(IEnumerable<TraitDef> nature, IEnumerable<TraitDef> aptitude, IEnumerable<TraitDef> ambitions, IEnumerable<TraitDef> later)
        : this(nature, aptitude, ambitions) => Later = later.ToList();

    /// <summary>An ambition by its id, a first one or a later one, or null.</summary>
    public TraitDef? AmbitionOf(string id) => Ambitions.FirstOrDefault(a => a.Id == id) ?? Later.FirstOrDefault(a => a.Id == id);

    public static TraitCatalog Empty { get; } =
        new(Array.Empty<TraitDef>(), Array.Empty<TraitDef>(), Array.Empty<TraitDef>());

    public bool IsEmpty => Nature.Count == 0 && Aptitude.Count == 0 && Ambitions.Count == 0;
    public bool IsNature(string id) => Nature.Any(t => t.Id == id) || Temperament.Any(t => t.Id == id);
    public bool IsTemperament(string id) => Temperament.Any(t => t.Id == id);
    public bool IsGift(string id) => Gifts.Any(t => t.Id == id);
    /// <summary>A nature or a temperament by its id: every trait of personality the creator offers.</summary>
    public TraitDef? Personality(string id) => Nature.FirstOrDefault(t => t.Id == id) ?? Temperament.FirstOrDefault(t => t.Id == id);
    /// <summary>Whether two traits of personality stand against each other.</summary>
    public bool Opposed(string a, string b) => (Personality(a)?.Opposite.Contains(b) ?? false) || (Personality(b)?.Opposite.Contains(a) ?? false);
    public bool IsAptitude(string id) => Aptitude.Any(t => t.Id == id);
    public bool IsAmbition(string id) => Ambitions.Any(t => t.Id == id);
}
