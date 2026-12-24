using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The scenes of a siege the player's house is pressing (docs/MILITARY.md, "Scenes under the walls"; the price trend, 2026-12-23: "taking Cinder
/// Gate and Aurelia Prime was parking a fleet and ending two years"). Each year, before the reports are drawn, the world the house presses hardest
/// is marked for them: the flag, and whoever holds out in it. A read-only projection of <see cref="World.Sieges"/>; RNG-free.
/// </summary>
public static class SiegeScenes
{
    /// <summary>The house presses a siege; it is in its last year; and the one who holds the world against it.</summary>
    public const string PressedFlag = "siege_pressed", NearFlag = "siege_near_its_end", HolderChar = "holds_out_against_you";

    /// <summary>The siege the scenes are about: of those the player's house presses, the one nearest its end.</summary>
    public static Siege? Pressed(World w) => w.Protagonist is not { } me ? null
        : w.Sieges.Values.Where(s => s.BesiegerId == me.HouseId && w.Holding(s.HoldingId) is { } h && h.OwnerId != me.HouseId)
            .OrderBy(s => s.Required - s.Turns).ThenBy(s => s.HoldingId, StringComparer.Ordinal).FirstOrDefault();

    public static void Project(World w)
    {
        w.WorldFlags.Remove(PressedFlag); w.WorldFlags.Remove(NearFlag); foreach (var c in w.Characters.Values) c.Flags.Remove(HolderChar);
        if (Pressed(w) is not { } s || w.Holding(s.HoldingId) is not { } h) return;
        w.WorldFlags.Add(PressedFlag); if (s.Required - s.Turns <= 1) w.WorldFlags.Add(NearFlag);
        // whoever governs it, if they are of the house that holds it; else its head
        var holder = w.Char(h.GovernorId) is { Alive: true } g && g.HouseId == h.OwnerId ? g : w.House(h.OwnerId) is { } o ? Economy.HeadOf(w, o) : null;
        if (holder is { Alive: true } && holder.HouseId != w.Protagonist!.HouseId) holder.Flags.Add(HolderChar);
    }

    private const string ToldKey = "evt:siege_scene";
    /// <summary>A scene of the siege is due: one is pressed, and none was told this year or last.</summary>
    public static bool Due(World w) => w.HasFlag(PressedFlag) && (w.Counter(ToldKey) == 0 || w.Counter(ToldKey) <= w.Turn - 2);
    public static void Told(World w) => w.WorldCounters[ToldKey] = w.Turn;

    /// <summary>How far <paramref name="years"/> would move the clock of the siege the scenes are about: never to its end, since a world falls at the
    /// turn of the year and not in a letter, and never below nothing.</summary>
    public static int Moves(World w, int years) => Pressed(w) is { } s ? Math.Clamp(s.Turns + years, 0, Math.Max(s.Turns, s.Required - 1)) - s.Turns : 0;
}
