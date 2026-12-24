using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The question asked before a report's answer ends a war (docs/EVENTS.md, "Before a war is ended"; the price trend, 2026-12-23: "I took the
/// peace with one key and no confirm, one year before the world fell"): what the peace is, how the war stands, and what is given up by it,
/// first of all a world whose siege is nearly done. Read only.
/// </summary>
public static class PeaceAsk
{
    /// <summary>The title, the words and the yes of the question, or null where the answer ends no war.</summary>
    public static (string Title, string Text, string Yes)? For(World w, FiredEvent fired, string choiceId)
    {
        if (w.Protagonist is not { } me || fired.Def.Choice(choiceId)?.Effects.OfType<PeaceTermsEffect>().FirstOrDefault() is not { } peace) return null;
        if (!fired.Binding.TryGet(peace.Role, out var otherId) || w.Char(otherId) is not { } other || w.House(other.HouseId) is not { } foe) return null;
        if (w.Wars.FirstOrDefault(x => x.Between(me.HouseId, foe.Id)) is not { } war) return null;
        var says = new List<string> { peace.Kind switch
        {
            HousePeace.Tribute => $"{foe.Name} pays, and the war is over.",
            HousePeace.Cede => $"{foe.Name} gives up a world, and the war is over.",
            _ => "It is a peace with nothing paid and nothing given on either side.",
        } };
        int lead = war.Lead(me.HouseId), mine = war.Score(me.HouseId), theirs = war.Score(foe.Id);
        says.Add(lead > 0 ? $"You are ahead in the war, {mine} to {theirs}." : lead < 0 ? $"You are behind in the war, {mine} to {theirs}." : $"The war stands level, at {mine} each.");
        foreach (var s in w.Sieges.Values.Where(s => s.BesiegerId == me.HouseId && w.Holding(s.HoldingId)?.OwnerId == foe.Id).OrderBy(s => s.Required - s.Turns).ThenBy(s => s.HoldingId, StringComparer.Ordinal))
        {
            int left = Math.Max(1, s.Required - s.Turns);
            says.Add($"Your siege of {w.Holding(s.HoldingId)!.Name} would be lifted: it needs {Counted.MoreYears(left)}.");
        }
        foreach (var s in w.Sieges.Values.Where(s => s.BesiegerId == foe.Id && w.Holding(s.HoldingId)?.OwnerId == me.HouseId).OrderBy(s => s.HoldingId, StringComparer.Ordinal))
            says.Add($"Their siege of {w.Holding(s.HoldingId)!.Name} would be lifted.");
        return ($"End the war with {foe.Name}?", string.Join(" ", says), "Make peace");
    }
}
