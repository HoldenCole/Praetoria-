using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Praetoria.Core.Galaxy;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The map's three overlays (docs/QOL_PLAYTEST.md, item 21; docs/GALAXY.md, "Map modes"): who is hostile to you, where the deposits lie,
/// and where the worlds are restless. Each colours a system's cell by what is said here, so the map, its key and its tooltips agree.
/// </summary>
public static class MapModes
{
    /// <summary>A holder's stance toward you, from yours through at war: what the Diplomacy mode colours.</summary>
    public const string Mine = "mine", War = "war", Hostile = "hostile", Cool = "cool", Neutral = "neutral", Warm = "warm", Friend = "friend";

    /// <summary>The stances in the order the key lists them.</summary>
    public static readonly IReadOnlyList<string> Stances = new[] { Mine, Friend, Warm, Neutral, Cool, Hostile, War };

    /// <summary>Where a holder stands with your house: yours, at war, or by what its head thinks of yours (<see cref="DealingsSystem.RegardOf"/>,
    /// on the one scale of <see cref="Regard"/>): a friend from 30, well disposed from 10, cool from −10, hostile from −30. "" for a world
    /// nobody holds.</summary>
    public static string Stance(World w, string mine, string? holder)
    {
        if (string.IsNullOrEmpty(holder)) return "";
        if (holder == mine) return Mine;
        if (w.AtWar(mine, holder)) return War;
        var of = w.House(holder); var toward = w.House(mine);
        if (of == null || toward == null) return Neutral;
        int r = DealingsSystem.RegardOf(w, of, toward);
        return r <= -Regard.Friend ? Hostile : r <= -Regard.Disposed ? Cool : r >= Regard.Friend ? Friend : r >= Regard.Disposed ? Warm : Neutral;
    }

    /// <summary>A stance in words, for the key and the tooltip.</summary>
    public static string Say(string stance) => stance switch
    {
        Mine => "yours", War => "at war with you", Hostile => "hostile to you", Cool => "cool toward you",
        Warm => "well disposed to you", Friend => "a friend to you", Neutral => "indifferent to you", _ => "held by no one"
    };

    /// <summary>How rich a system's deposits are, all told: the sum of their richness, each from 1 to 3.</summary>
    public static int Richness(StarSystem s) => s.Deposits.Values.Sum();

    /// <summary>How restless a world is for the Unrest mode, from 0 to 1: the unrest itself, out of 100, any rebellion at the top.</summary>
    public static double Restless(int unrest, bool rebellion) => rebellion ? 1 : Math.Clamp(unrest / 100.0, 0, 1);
}
