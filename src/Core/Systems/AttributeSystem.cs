using Praetoria.Core.Creation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The six attributes (docs/CHARACTER.md, "Mind and body"): Intellect, Presence, Cunning and Valour each govern skills, lifting their
/// ceiling and the pace they are learnt at above 5 and lowering both below it; Vigour bears on health, Resolve on strain. A person stands
/// at 5 in each unless made otherwise, and at 5 nothing moves, so the houses' people are as they always were. What a person holds is the
/// attribute as it stands: the creator adds what temperament and gifts of birth do to what was chosen (<see cref="Final"/>) when the saga
/// begins.
/// </summary>
public static class AttributeSystem
{
    public const string Intellect = "intellect", Presence = "presence", Cunning = "cunning", Valour = "valour", Vigour = "vigour", Resolve = "resolve";
    public static readonly string[] All = { Intellect, Presence, Cunning, Valour, Vigour, Resolve };
    public const int Middle = 5, Lowest = 0, Highest = 20;

    /// <summary>The skills each attribute governs: every skill under one, none under Vigour and Resolve.</summary>
    public static string[] Governs(string attr) => attr switch
    {
        Intellect => new[] { "administration", "economics", "engineering", "logistics" },
        Presence => new[] { "charisma", "oratory", "diplomacy" },
        Cunning => new[] { "intrigue", "law", "tactics" },
        Valour => new[] { "discipline", "gunnery", "leadership" },
        _ => Array.Empty<string>()
    };
    /// <summary>The attribute that governs a skill, or null.</summary>
    public static string? Governing(string skill) => All.FirstOrDefault(a => Governs(a).Contains(skill));

    /// <summary>The attribute as the person holds it.</summary>
    public static int Of(Character c, string attr) => c.Attributes.TryGetValue(attr, out var v) ? v : Middle;

    /// <summary>What temperament and gifts of birth add to an attribute, cause by cause.</summary>
    public static List<(string why, int by)> Mods(TraitCatalog traits, IEnumerable<string> personality, IEnumerable<string> gifts, string attr)
    {
        var list = new List<(string, int)>();
        foreach (var t in personality) if (traits.Personality(t) is { } d && d.Mods.TryGetValue(attr, out var by) && by != 0) list.Add((d.Name, by));
        foreach (var g in gifts) if (traits.Gifts.FirstOrDefault(x => x.Id == g) is { } d && d.Mods.TryGetValue(attr, out var by) && by != 0) list.Add((d.Name, by));
        return list;
    }
    /// <summary>An attribute as it will stand: what was chosen, with temperament and gifts.</summary>
    public static int Final(TraitCatalog traits, IReadOnlyDictionary<string, int> chosen, IEnumerable<string> personality, IEnumerable<string> gifts, string attr) =>
        Math.Clamp((chosen.TryGetValue(attr, out var v) ? v : Middle) + Mods(traits, personality, gifts, attr).Sum(m => m.by), Lowest, Highest);

    /// <summary>What the governing attribute does to a skill's ceiling: a step for every two from 5, above it or below.</summary>
    public static int CeilingBonus(Character c, string skill) => Governing(skill) is { } a ? (Of(c, a) - Middle) / 2 : 0;

    /// <summary>Learning in a skill at the pace its attribute sets: a tenth faster for each point above 5, a tenth slower for each
    /// below it, never less than a point for any learning at all.</summary>
    public static int Learning(Character c, string skill, int points)
    {
        if (points <= 0 || Governing(skill) is not { } a) return points;
        int v = Of(c, a); if (v == Middle) return points;
        return Math.Max(1, (int)Math.Round(points * Math.Max(1, 10 + (v - Middle)) / 10.0, MidpointRounding.AwayFromZero));
    }

    /// <summary>What Vigour does to the most health an age allows: three a point from 5, above it or below, between 20 and 100.</summary>
    public static int HealthCap(Character c, int cap) { int v = Of(c, Vigour); return v == Middle ? cap : Math.Clamp(cap + (v - Middle) * 3, 20, 100); }

    /// <summary>What Vigour does to the chance of falling ill in a year, in hundredths: a point less for each above 5, one more below.</summary>
    public static int IllnessShift(Character c) => Middle - Of(c, Vigour);

    /// <summary>Strain as Resolve lets it land: a tenth lighter for each point above 5, a tenth heavier for each below. Relief is not changed.</summary>
    public static int Strain(Character c, int delta)
    {
        if (delta <= 0) return delta; int v = Of(c, Resolve); if (v == Middle) return delta;
        return Math.Max(0, (int)Math.Round(delta * Math.Max(0, 10 - (v - Middle)) / 10.0, MidpointRounding.AwayFromZero));
    }

    /// <summary>A word for an attribute's level, as the creator and the character sheet say it.</summary>
    public static string Word(int v) => v <= 1 ? "feeble" : v <= 3 ? "poor" : v == 4 ? "middling" : v == 5 ? "fair" : v <= 7 ? "good" : v <= 9 ? "fine" : v <= 12 ? "exceptional" : "legendary";
}
