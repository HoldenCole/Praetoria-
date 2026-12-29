using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Galaxy;

/// <summary>
/// The empty country (docs/UNLIT.md; the owner, 2026-12-29: "at least half needs to be unclaimed"). On a map laid out from its seed the wilds between and
/// beyond the realms hold as many systems as all the realms together: they are put on the map before it is laid out (<see cref="GalaxyLayout"/>), so that
/// they get land of their own and not the leavings, and are added to as a larger map grows (<see cref="GalaxyGrowth"/>). One land of it is new, and lies at
/// an edge: the Unlit. The written chart has none of this. Nobody holds a world here, and no charter runs here (<see cref="Systems.NationSystem.Wild"/>).
/// </summary>
public static class OpenCountry
{
    public const string Unlit = "the_unlit";

    /// <summary>The regions past the rim in which no nation's file writes a world.</summary>
    public static HashSet<string> Regions(Galaxy g, ContentDatabase content)
    {
        var theirs = content.Nations.Defs.SelectMany(d => d.Worlds).Select(x => g.System(x.System)?.RegionId ?? "").ToHashSet(StringComparer.Ordinal);
        return g.Regions.Where(r => r.Ring == Ring.Beyond && !theirs.Contains(r.Id)).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>How many systems each wild region is to have, for the systems the realms have: the Unlit its own share, the rest evenly.</summary>
    public static Dictionary<string, int> Wanted(Galaxy g, ContentDatabase content)
    {
        var wild = Regions(g, content); var cat = content.Growth; int realms = g.Systems.Values.Count(s => !wild.Contains(s.RegionId)), all = (realms * cat.OpenShare + 99) / 100;
        int unlit = wild.Contains(Unlit) ? all * cat.UnlitShare / 100 : 0; var rest = wild.Where(r => r != Unlit).OrderBy(r => r, StringComparer.Ordinal).ToList(); var want = new Dictionary<string, int>(StringComparer.Ordinal);
        if (unlit > 0) want[Unlit] = unlit;
        for (int i = 0; i < rest.Count; i++) want[rest[i]] = (all - unlit) / rest.Count + (i < (all - unlit) % rest.Count ? 1 : 0);
        return want;
    }

    /// <summary>What the layout is to make room for: how many new systems each wild region wants. The Unlit is put among the regions. Empty where there is no empty country.</summary>
    internal static Dictionary<string, int> Begin(Galaxy g, ContentDatabase content)
    {
        var cat = content.Growth; if (cat.Unlit is not { } land || cat.OpenShare <= 0) return new();
        if (g.Region(Unlit) == null) g.Regions.Add(new Region { Id = Unlit, Name = land.Name, Description = land.Description, Culture = land.Culture, Ring = Ring.Beyond });
        return Wanted(g, content).ToDictionary(k => k.Key, k => Math.Max(0, k.Value - g.SystemsIn(k.Key).Count()));
    }
    internal static string Blank(int i) => "~" + i;

    /// <summary>The new stars of the wilds, by the land each fell in: a name, a world and what goes round it, in place of the blank the plan carried.</summary>
    internal static void Settle(Galaxy g, ContentDatabase content, List<(int i, string region)> open, Dictionary<string, int> at, List<Hyperlane> lanes, IRng rng)
    {
        if (open.Count == 0) return; var cat = content.Growth; var names = new GalaxyGrowth.Namer(cat, g, rng); var kinds = open.Select(o => o.region).Distinct().ToDictionary(r => r, r => Kinds(g, r)); var called = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (i, region) in open.OrderBy(o => o.i))
        {
            var r = g.Region(region)!; var sys = GalaxyGrowth.Furnish(names.System(r), 0, 0, r, kinds[region], cat, rng); sys.Grown = false; if (cat.Descriptions.TryGetValue("wild_" + sys.PlanetClass, out var empty) && empty.Count > 0) sys.Description = empty[rng.NextInt(0, empty.Count)]; g.Systems[sys.Id] = sys;
            called[Blank(i)] = sys.Id; at.Remove(Blank(i)); at[sys.Id] = i;
        }
        foreach (var l in lanes) { if (called.TryGetValue(l.A, out var a)) l.A = a; if (called.TryGetValue(l.B, out var b)) l.B = b; }
    }

    /// <summary>No plan was found: the chart as written stands, without the Unlit.</summary>
    internal static void Remove(Galaxy g) => g.Regions.RemoveAll(r => r.Id == Unlit);

    /// <summary>The kinds of world a wild region leans to: what it has already; the Unlit, the cold and the dead.</summary>
    internal static List<string> Kinds(Galaxy g, string region) =>
        region == Unlit ? new List<string> { "frozen", "frozen", "frozen", "barren", "barren", "barren", "gas", "gas", "belt" } : g.SystemsIn(region).Take(8).Select(s => s.PlanetClass).ToList();
}
