using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

public sealed partial class FleetSystem
{
    /// <summary>A house's hulls in commission as every screen counts them (<see cref="StrengthOf"/>), with what the count holds, in words
    /// (round 1, D-13: "My hulls: 12 on Houses, 16 on the Command Deck, levies counted on one only, unlabelled"): "16 hulls in commission:
    /// 10 of the house's own, 4 held by office, 2 hired or levied. 3 more are laid up and not counted."</summary>
    public static string HullsSays(World w, string houseId)
    {
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId).ToList();
        int all = StrengthOf(w, houseId);
        int office = fleets.Where(f => !f.LaidUp && f.Office).Sum(f => f.Strength);
        int hired = fleets.Where(f => !f.LaidUp && !f.Office && f.LevyOf.Length > 0).Sum(f => f.Strength);
        int laid = fleets.Where(f => f.LaidUp).Sum(f => f.Strength), own = all - office - hired;
        var parts = new List<string>();
        if (office > 0 || hired > 0)
        {
            parts.Add($"{own} of the house's own");
            if (office > 0) parts.Add($"{office} held by office");
            if (hired > 0) parts.Add($"{hired} hired or levied");
        }
        string head = $"{Counted.Hulls(all)} in commission" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "") + ".";
        return head + (laid > 0 ? $" {laid} more {(laid == 1 ? "is" : "are")} laid up and not counted." : "");
    }
}
