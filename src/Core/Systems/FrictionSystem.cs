using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>GDD §18: acting against your nature costs stress. The table (act → nature trait → stress delta) is data in
/// /content/traits/friction.json; the engine calls <see cref="Apply"/> at the acts it recognises.</summary>
public sealed class FrictionTable
{
    private readonly Dictionary<string, Dictionary<string, int>> _table;
    public FrictionTable(Dictionary<string, Dictionary<string, int>> table) => _table = table;
    public static FrictionTable Empty { get; } = new(new());
    public bool IsEmpty => _table.Count == 0;
    public IReadOnlyDictionary<string, int> For(string act) => _table.TryGetValue(act, out var t) ? t : new Dictionary<string, int>();

    /// <summary>Charge (or relieve) stress on a character for an act. Returns the net delta.</summary>
    public int Apply(World w, Character? c, string act)
    {
        if (c is not { Alive: true }) return 0;
        int delta = 0;
        foreach (var kv in For(act)) if (c.NatureTraits.Contains(kv.Key)) delta += kv.Value;
        delta = AttributeSystem.Strain(c, delta);   // Resolve (docs/CHARACTER.md, "Mind and body")
        if (delta == 0) return 0;
        c.Stress = Math.Clamp(c.Stress + delta, 0, 100);
        if (delta > 0) w.Log(Says(c, act, delta));
        return delta;
    }

    /// <summary>The act in a sentence of the chronicle, not its id ("bears the weight of it (battle lost: +8 strain)"): what it was and
    /// what it cost, against the nature of the one who did it.</summary>
    public static string Says(Character c, string act, int delta)
    {
        string n = c.Name, his = Pronoun.His(c), cost = $": +{delta} strain.";
        return act switch
        {
            "declare_war" => $"{n} declared the war against {his} own nature, and felt it" + cost,
            "battle_lost" => $"The battle lost weighed on {n}" + cost,
            "battle_won" => $"Even the battle won weighed on {n}, who took no joy in it" + cost,
            "conquest" => $"The world taken weighed on {n}, against {his} nature" + cost,
            "holding_lost" => $"The world lost weighed on {n}" + cost,
            "sue_for_peace" => $"Suing for peace went hard with {n}" + cost,
            "refuse_peace" => $"The peace refused weighed on {n}, against {his} nature" + cost,
            "plunder" => $"The plunder sat ill with {n}" + cost,
            "assassination" => $"The knife in the dark sat ill with {n}" + cost,
            _ => $"{n} bore the weight of it" + cost,
        };
    }
}
