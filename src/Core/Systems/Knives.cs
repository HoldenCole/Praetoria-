using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The record of the knives that touched the player's house (<see cref="KnifeRecord"/>; docs/EVENTS.md, "The big moments"). Written
/// where a knife is sent (<see cref="Commands.AssassinateCommand"/>, a feud's knife in <see cref="FeudSystem"/>), read by the year's moments.
/// RNG-free: it records what the dice already said.</summary>
public static class Knives
{
    public const int Kept = 20;

    /// <summary>Write down a knife, if it is the player's or was sent at the player's house.</summary>
    public static void Note(World w, Character actor, Character target, bool killed, bool traced, string forWhom = "")
    {
        string? mine = w.Protagonist?.HouseId; if (mine == null) return;
        bool byPlayer = actor.Id == w.ProtagonistId;
        if (!byPlayer && target.HouseId != mine) return;
        w.Knives.Add(new KnifeRecord
        {
            Year = w.YearOfRecord, ActorId = actor.Id, ActorHouseId = actor.HouseId, TargetId = target.Id, TargetHouseId = target.HouseId,
            ByPlayer = byPlayer, Killed = killed, Traced = traced || !killed, For = forWhom,
            TargetWasHead = w.House(target.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == target.Id,
        });
        if (w.Knives.Count > Kept) w.Knives.RemoveRange(0, w.Knives.Count - Kept);
    }
}
