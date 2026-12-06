namespace Praetoria.Core.State;

/// <summary>
/// The names of a fleet's hulls (round 2, G-05; Systems/HullBook): a list a class, in the order the hulls were counted. The last counted is
/// the first lost, as the wrecks are counted, so the k-th hull of a class (from nought) bears the k-th name of its list, and a hull keeps
/// its name for life.
/// </summary>
public sealed class HullRoll
{
    /// <summary>The house the fleet belongs to: when the fleet is gone, its names go back to that house's other fleets, or are freed.</summary>
    public string Owner { get; set; } = "";
    public Dictionary<string, List<string>> Names { get; set; } = new();
}

/// <summary>A name lost in battle: not given again for <see cref="Systems.HullBook.RestYears"/> years, and never again by the house that lost it.</summary>
public sealed class LostHull
{
    public string Name { get; set; } = "";
    public string HouseId { get; set; } = "";
    public int Turn { get; set; }
}
