using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What the drawn-out map says of a nation beyond the Reach (docs/GALAXY.md, "The whole map"): the line under its name, and the
/// rows of the note on its land.</summary>
public sealed record MapNation(string Id, string Name, string Seat, string Tone, string Line, string Manner, string Ruler, string Regard, string Fleets, string March, string Holds);

public static class MapNations
{
    /// <summary>At or under this regard an aggressive or decaying nation raids the rim (docs/FOREIGN_NATIONS.md).</summary>
    public const int Raids = -20;

    public static IReadOnlyList<MapNation> For(World w, NationCatalog nations) => nations.Defs.Where(d => w.Nation(d.Id) is { OnMap: true, Fallen: false }).Select(d =>
    {
        var n = w.Nation(d.Id)!; var (state, tone) = State(w, n, d); int hulls = NationSystem.Hulls(w, n);
        string marches = string.Join(" and ", NationSystem.Marches(w, d).Select(m => Counted.Mid(w.Galaxy?.System(m)?.Name ?? m)));
        return new MapNation(d.Id, d.Name, n.CapitalSystemId, tone, state, Manner(d.Temper), NationSystem.Styled(d, n.Ruler, true), Counted.Signed(n.Disposition) + ", " + Feeling(n.Disposition),
            hulls == 0 ? "none left" : hulls >= NationSystem.Cap(n, d) ? $"{Counted.Hulls(hulls)}, its full strength" : $"{Counted.Hulls(hulls)}, of {NationSystem.Cap(n, d)} at full strength", marches, d.Holds);
    }).ToList();

    /// <summary>How a nation stands with the Reach, in a few words, and the tone it is written in: war, bad, warn, good or plain.</summary>
    public static (string Says, string Tone) State(World w, Nation n, NationDef d) =>
        n.AtWar ? (n.WarOf.Length > 0 && w.House(n.WarOf) is { } of ? $"At war with {of.Name}" : "At war with the Reach", "war")
        : n.Vassal ? ("A client of the Reach", "good")
        : n.SubduedUntil > w.Turn ? ("Pays the Reach tribute", "good")
        : n.Disposition <= Raids && d.Temper is ("aggressive" or "decaying") ? ("Raids the rim", "warn")
        : n.Disposition <= Raids ? ("On bad terms", "warn")
        : n.Disposition >= -Raids ? ("On good terms", "good")
        : ("At peace", "plain");

    private static string Feeling(int regard) => regard <= -60 ? "it hates the Reach" : regard <= Raids ? "it thinks ill of the Reach" : regard < 20 ? "it is wary of the Reach" : regard < 60 ? "it thinks well of the Reach" : "it is a friend of the Reach";

    private static string Manner(string temper) => temper switch
    {
        "aggressive" => "A nation that goes looking for wars", "defensive" => "A nation that keeps to its own space", "mercantile" => "A nation that lives by trade",
        "decaying" => "A nation past its best", _ => "A nation beyond the Reach"
    };
}
