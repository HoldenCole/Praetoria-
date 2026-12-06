namespace Praetoria.Core.Creation;

/// <summary>Given names by culture and sex (/content/names). Children born in play are named from here.</summary>
public sealed class NameCatalog
{
    private readonly Dictionary<string, (IReadOnlyList<string> male, IReadOnlyList<string> female)> _cultures;
    public NameCatalog(Dictionary<string, (IReadOnlyList<string>, IReadOnlyList<string>)> cultures) => _cultures = cultures;
    public static NameCatalog Empty { get; } = new(new());
    public bool IsEmpty => _cultures.Count == 0;
    public IEnumerable<string> Cultures => _cultures.Keys.OrderBy(k => k, StringComparer.Ordinal);

    /// <summary>A given name for the culture (falls back to the first culture, then to a numbered name).</summary>
    public string Pick(string culture, string sex, Rng.IRng rng)
    {
        if (!_cultures.TryGetValue(culture, out var lists) && _cultures.Count > 0)
            lists = _cultures[Cultures.First()];
        var list = sex == "female" ? lists.female : lists.male;
        if (list == null || list.Count == 0) return "Scion";
        return list[rng.NextInt(0, list.Count)];
    }

    /// <summary>The given names a culture gives to one sex, in the order the content lists them (the first culture's for one not listed).</summary>
    public IReadOnlyList<string> Pool(string culture, string sex)
    {
        if (!_cultures.TryGetValue(culture, out var lists) && _cultures.Count > 0) lists = _cultures[Cultures.First()];
        return (sex == "female" ? lists.female : lists.male) ?? Array.Empty<string>();
    }

    /// <summary>The given names in use among the living: the first word of each living person's name (the persona playtest, B-23: "two
    /// Octavias, two Livias, two Fennas"). A name picked for someone new walks on from these where it can.</summary>
    public static HashSet<string> InUse(State.World w) => w.LivingCharacters().Select(c => Given(c.Name)).ToHashSet(StringComparer.Ordinal);
    private static string Given(string name) { int sp = name.IndexOf(' '); return sp < 0 ? name : name[..sp]; }

    /// <summary><paramref name="picked"/>, or where someone living has it already (<paramref name="taken"/>), the next name of the same list
    /// that nobody has; the name picked where every name of the list is in use. Draws no dice, so a world's dice fall as they did before.
    /// A name someone was given (a child named by the player) is never changed: this is only asked of a name being given.</summary>
    public string Free(string culture, string sex, string picked, ISet<string> taken)
    {
        if (!taken.Contains(picked)) return picked;
        if (!_cultures.TryGetValue(culture, out var lists) && _cultures.Count > 0) lists = _cultures[Cultures.First()];
        var list = sex == "female" ? lists.female : lists.male;
        if (list == null || list.Count == 0) return picked;
        int at = 0; for (int i = 0; i < list.Count; i++) if (list[i] == picked) { at = i; break; }
        for (int k = 1; k <= list.Count; k++) { string next = list[(at + k) % list.Count]; if (!taken.Contains(next)) return next; }
        return picked;
    }

    /// <summary><see cref="Pick"/>, walked on to a name nobody living has where one is free (<see cref="Free"/>).</summary>
    public string PickFree(string culture, string sex, Rng.IRng rng, State.World w) => Free(culture, sex, Pick(culture, sex, rng), InUse(w));

    /// <summary>"male" or "female" when some culture gives this name to one sex only, else "". Prose asks it of a person whose sex
    /// was never set, so that a pronoun follows the name.</summary>
    public string SexOf(string given)
    {
        bool m = false, f = false;
        foreach (var (male, female) in _cultures.Values) { m |= male.Contains(given); f |= female.Contains(given); }
        return m == f ? "" : m ? "male" : "female";
    }
}
