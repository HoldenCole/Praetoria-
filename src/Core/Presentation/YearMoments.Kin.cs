using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// A death in the spouse's family, as the spouse takes it (the persona loop, round 3, the reader of science fiction: "Octavia Lucent, Valeria's
/// mother, the old head who poured two glasses and asked what I had to offer, died, and got this: 'You stand at 0 with Lucius Lucent'. A death
/// as a change in a regard figure. Nothing for Valeria."; "What would make it a 10", 5: "kin deaths as moments for the spouse"). As the
/// spouse's parent, sibling or grandparent dies, the family's news says it in the spouse's terms (<see cref="Ties.Grief"/>, LifeSystem.Died),
/// and the next year opens on a report that asks what you do (a_death_in_their_family, content/events/in_laws.json: go with the spouse to
/// the funeral, write, or keep the house). Quiet by default: only where the head was close to the dead (<see cref="Ties.CloseTo"/>) is it a
/// card of its own after End Year, the dead in grey and the spouse beside. What was told is kept as the death is written, since the regard
/// book lets the notes of the dead go. Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Mourned = "mourned";
    /// <summary>The death in the spouse's family of one the head was close to weighs as a card, after the head's own close kin.</summary>
    public const int InLawMourned = 86;
    /// <summary>The keys a death in the spouse's family is kept under: the year it is written under, the spouse who mourns, the line the
    /// family was told, and why the head was close to the dead ("" when not).</summary>
    public const string MournedPrefix = "mourned:", MournedByFact = "mourned_by:", MournedToldFact = "mourned_told:", MournedCloseFact = "mourned_close:";

    /// <summary>Called as one of the spouse's family dies (LifeSystem.Died), with the line the family is told: kept for the year's moments.</summary>
    public static void NoteMourned(World w, Character head, Character spouse, Character dead, string told)
    {
        // what was kept of deaths told some years ago goes as a new one is noted
        foreach (var key in w.WorldCounters.Where(kv => kv.Key.StartsWith(MournedPrefix, StringComparison.Ordinal) && kv.Value < w.Turn - 3).Select(kv => kv.Key).ToList())
        {
            string id = key[MournedPrefix.Length..]; w.WorldCounters.Remove(key);
            w.Facts.Remove(MournedByFact + id); w.Facts.Remove(MournedToldFact + id); w.Facts.Remove(MournedCloseFact + id);
        }
        w.WorldCounters[MournedPrefix + dead.Id] = w.YearOfRecord;
        w.Facts[MournedByFact + dead.Id] = spouse.Id; w.Facts[MournedToldFact + dead.Id] = told;
        string close = Ties.CloseTo(w, head, dead);
        if (close.Length > 0) w.Facts[MournedCloseFact + dead.Id] = close; else w.Facts.Remove(MournedCloseFact + dead.Id);
    }

    /// <summary>Whether the death of this one was told as a loss in the spouse's family.</summary>
    public static bool WasMourned(World w, string deadId) => w.WorldCounters.ContainsKey(MournedPrefix + deadId);

    /// <summary>The deaths in the spouse's family in the year of one the head was close to: a card, the dead in grey and the spouse beside,
    /// the spouse's grief for its words and the head's own loss under it. A death that changes the player's world has its own card
    /// (<see cref="Fallen"/>), which says the grief.</summary>
    private static void MournedCards(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var (key, _) in w.WorldCounters.Where(kv => kv.Key.StartsWith(MournedPrefix, StringComparison.Ordinal) && kv.Value == year).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
        {
            string id = key[MournedPrefix.Length..];
            if (w.Char(id) is not { Alive: false } dead || !w.Facts.TryGetValue(MournedCloseFact + id, out var close) || close.Length == 0) continue;
            if (w.WorldCounters.ContainsKey(FallenPrefix + id)) continue;
            if (!w.Facts.TryGetValue(MournedByFact + id, out var spouseId) || w.Char(spouseId) is not { Alive: true } spouse) continue;
            string told = w.Facts.TryGetValue(MournedToldFact + id, out var t) ? t : "";
            var grief = Ties.Mourned(w, head, dead);
            string rel = grief?.Rel ?? (F(dead) ? "mother" : "father"), first = spouse.Name.Split(' ')[0], tie = Ties.Closest(w, head, dead);
            string of = w.House(dead.HouseId) is { } theirs && theirs.Id != house.Id ? " of " + theirs.Name : "";
            string why = $"{close}, and not only as your {Pronoun.Spouse(head)}'s {rel}: you will miss {Him(dead)} more than you have said. {grief?.Says ?? ""}".TrimEnd();
            list.Add(new Moment(Mourned, "mourned:" + dead.Id, InLawMourned, "In mourning", $"{first} has lost {Pronoun.His(spouse)} {rel}",
                $"{dead.Name}{of}{(tie.Length > 0 ? ", " + tie + "," : "")} died at {dead.Age}.", $"Mourn with {Him(spouse)}", "candle-light",
                new[] { new MomentFace(dead.Id, Join(tie, $"died at {dead.Age}")) }, new[] { new MomentFace(spouse.Id, Tie(w, head, spouse)), new MomentFace(head.Id, "you") },
                dead.HouseId != house.Id ? dead.HouseId : "",
                dead.Id, YearInBrief.Family, "info", told.Length > 0 ? told : $"{dead.Name}{of} died at {dead.Age}.", "dynasty:tree:" + spouse.Id)
            { Why = why, Seq = DiedSeq(w, dead) });
        }
    }

    /// <summary>What the spouse says of a death in the family that has its own card elsewhere (a consul, the head of the bench): the
    /// spouse's sentence, or "".</summary>
    public static string MournedSays(World w, Character head, Character dead) =>
        WasMourned(w, dead.Id) && Ties.Mourned(w, head, dead) is { } m ? $"{m.Spouse.Name.Split(' ')[0]} has lost {Pronoun.His(m.Spouse)} {m.Rel}. {m.Says}" : "";
}
