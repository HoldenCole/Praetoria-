using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The one reckoning of what one person thinks of another, and of what a house thinks of another house or of a person
/// (docs/PERSONA_PLAYTEST.md, wish 5; docs/LIFE.md, "Opinion, and why"). Before it, nine rules and screens each worked the figure out for
/// themselves (the dealings, the envoy, the ladder, the provinces, the asking above, the fief, the system's window, the Military
/// window's navies), and a player saw a house's head at −40 on one screen and −60 on another.
/// <para>A person's figure is the regard they hold, from −100 to +100, moved only through <see cref="RegardBook.Move"/>, which notes its
/// cause; its parts are <see cref="Presentation.RegardWhy.Of"/>, and they always add up to it. A house's figure is its head's: what the
/// head thinks of the other house's head (for the player's house, the player), the figure the house acts on. Every rule and every
/// screen reads these, and nothing else, so the same total stands everywhere. Deterministic and RNG-free; it changes nothing.</para>
/// </summary>
public static class Opinion
{
    /// <summary>What <paramref name="fromId"/> thinks of <paramref name="toId"/>, from −100 to +100: nought for no one, or for oneself.</summary>
    public static int Of(World w, string fromId, string toId) =>
        fromId.Length == 0 || toId.Length == 0 || fromId == toId ? 0 : w.GetRelationship(fromId, toId)?.Disposition ?? 0;

    /// <summary>The same between two people, either of whom may be missing.</summary>
    public static int Of(World w, Character? from, Character? to) => from == null || to == null ? 0 : Of(w, from.Id, to.Id);

    /// <summary>What someone thinks of the player.</summary>
    public static int OfYou(World w, string fromId) => Of(w, fromId, w.ProtagonistId);

    /// <summary>The one whose regard a house acts on: its head (the player, for the player's house); none for a nation beyond the Reach or a
    /// house with no one left.</summary>
    public static Character? Voice(World w, House? house) => house == null ? null : Economy.HeadOf(w, house);

    /// <summary>What a house thinks of another: its head's regard of the other's head. Nought when either has no head, or both the same.</summary>
    public static int OfHouse(World w, House? of, House? toward) => Of(w, Voice(w, of), Voice(w, toward));

    /// <summary>What a house thinks of a person: its head's regard of them.</summary>
    public static int OfHouse(World w, House? of, Character? toward) => Of(w, Voice(w, of), toward);

    /// <summary>What a house thinks of the player: the figure every screen shows beside a house's name.</summary>
    public static int HouseOfYou(World w, House? house) => OfHouse(w, house, w.Protagonist);
}
