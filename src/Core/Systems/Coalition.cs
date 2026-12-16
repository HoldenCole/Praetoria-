using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The coalition against a leading house votes as one (docs/ALIVE_PLAN.md, item 2; docs/SENATE.md, "The coalition votes"; the persona
/// playtest, round 5: "emergency powers carried 236 to 4 while a coalition stood against me"). Once the coalition has formed (the flag
/// <see cref="Flag"/>, which SphereSystem sets while the player's house is over-mighty and keeps until the pressure is spent, and the
/// pressure at <see cref="VotesAt"/>), every house
/// of the Reach that is not the player's friend (its head thinks less than <see cref="FriendAt"/> of the player) and does not depend on
/// the player's house leans <see cref="Against"/> against what the player's house moves or asks for itself, <see cref="AgainstPowers"/>
/// against emergency powers or powers for life for it, and <see cref="Against"/> for what is aimed at it. The term sits in the lean, so
/// the forecast counts it as the count does, and each house says it among its reasons; after the count, the player is told who voted
/// together, and with how many seats.
/// </summary>
public static class Coalition
{
    public const string Flag = "coalition_forming";
    public const int Against = 2, AgainstPowers = 3, FriendAt = 20;
    /// <summary>The coalition pressure (SphereSystem: one a year while the house is over-mighty, less one a year while it is not) at which
    /// the coalition votes: the third year of it, as the coalition's crisis waits for it, so a house over-mighty from the start has time.</summary>
    public const int VotesAt = 3;
    public const string PressureKey = "coalition_pressure";
    public const string Why = "it stands with the coalition against your house";

    /// <summary>Whether a coalition stands against the player's house: the flag, a Republic, a living player.</summary>
    public static bool Stands(World w) => !w.IsImperium && w.WorldFlags.Contains(Flag) && w.Counter(PressureKey) >= VotesAt && w.Protagonist is { Alive: true } && !w.InAcademy;

    /// <summary>Whether this house is of the coalition: a house of the Reach other than the player's, its head alive and no friend of the
    /// player, and no client, debtor or other dependent of the player's house.</summary>
    public static bool Member(World w, string houseId)
    {
        if (!Stands(w) || w.Protagonist is not { } me || houseId == me.HouseId || World.Outsider(houseId) || !PolitySystem.InReach(w, houseId)) return false;
        if (w.House(houseId) is not { } h || w.House(me.HouseId) is not { } mine || Economy.HeadOf(w, h) is not { Alive: true } head) return false;
        return Opinion.Of(w, head, me) < FriendAt && OrderSystem.Sway(w, h, mine).lean <= 0;
    }

    /// <summary>The houses of the coalition now, by name.</summary>
    public static List<House> Members(World w) =>
        !Stands(w) ? new() : w.Houses.Values.Where(h => Member(w, h.Id)).OrderBy(h => h.Name, StringComparer.Ordinal).ToList();

    /// <summary>The coalition's lean for this house on this motion: against the player's business and powers, for what strikes at the
    /// player's house; 0 for a house not of it, or a motion that is not about the player's house.</summary>
    public static int Lean(World w, MotionDef def, Motion m, string houseId)
    {
        if (!Stands(w) || w.Protagonist is not { } me) return 0;
        int toward = Toward(def, m, me.HouseId); return toward == 0 || !Member(w, houseId) ? 0 : toward;
    }
    /// <summary>Which way, and how hard, the coalition leans on a motion, whoever is of it.</summary>
    private static int Toward(MotionDef def, Motion m, string mine)
    {
        bool aimed = def.Target == "house" && m.TargetId == mine;
        if (aimed && SenateSystem.StrikesKinds.Contains(m.Kind)) return m.ProposerHouseId == mine ? 0 : Against;
        if (aimed && def.Interest is "emergency" or "for_life") return -AgainstPowers;
        return aimed || m.ProposerHouseId == mine ? -Against : 0;
    }

    /// <summary>After a count about the player's house: the coalition's houses that voted the coalition's way, and their seats, said in one
    /// line where two or more did; "" otherwise.</summary>
    public static string Seen(World w, MotionDef def, Motion m, Func<string, int> seats)
    {
        if (!Stands(w) || w.Protagonist is not { } me) return "";
        int way = Math.Sign(Toward(def, m, me.HouseId)); if (way == 0) return "";
        var stood = Members(w).Where(h => m.Votes.TryGetValue(h.Id, out var v) && v == way).ToList();
        if (stood.Count < 2) return "";
        int n = stood.Sum(h => seats(h.Id));
        string names = stood.Count <= 4 ? SenateSystem.AndList(stood.Select(h => h.Name).ToList()) : $"{string.Join(", ", stood.Take(3).Select(h => h.Name))} and {Counted.Word(stood.Count - 3)} more";
        return $"The coalition against your house voted as one: {names}, {Counted.Figure(n)} seats {(way < 0 ? "against" : "for")}.";
    }
}
