using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Speaking to a motion (persona playtest, round 1, C-21: "oratory in the chamber as an act, Cicero's Catilinarians"). Once a year on a
/// motion before the Senate, for one influence, a head speaks for it or against it: their oratory against the best orator among the
/// heads of the houses that lean the other way. Won, the speech moves the WAVERING houses (those counted by their lean, leaning the
/// other way by one or abstaining) by one toward the speaker's side, or by two for a great speech (a margin of <see cref="GreatMargin"/>
/// or more), which also gives the speaker's house <see cref="GreatLegitimacy"/> legitimacy. Lost or level, nobody is moved. The shift
/// is a part of each house's lean (Motion.Speech), said in the roll call's reasons. RNG-free: the forecast is the outcome.
/// </summary>
public static class Speeches
{
    public const int Influence = 1, GreatMargin = 4, GreatLegitimacy = 1;
    public static string SpokeKey(string motionId, string houseId) => $"spoke:{motionId}:{houseId}";

    /// <summary>The best orator among the heads of the houses that lean against <paramref name="side"/> on the motion, or null.</summary>
    public static Character? BestAgainst(World w, SenateSystem senate, Motion m, int side, string speakerHouseId) =>
        w.Houses.Values.Where(h => h.Id != speakerHouseId && !World.Outsider(h.Id) && senate.Weight(w, h.Id) > 0 && Math.Sign(Cast(w, senate, m, h.Id)) == -side)
            .Select(h => Economy.HeadOf(w, h)).OfType<Character>().Where(c => c.Alive)
            .OrderByDescending(c => c.Skill("oratory")).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>How a house stands on the motion: its declared vote, else its lean.</summary>
    private static int Cast(World w, SenateSystem senate, Motion m, string houseId) => m.Votes.TryGetValue(houseId, out var v) ? v : senate.Lean(w, m, houseId);

    /// <summary>What a speech would do, worked out before it is given: the margin of oratory, the shift, and each house it would move
    /// with its seats and its stand before and after (+1 for, −1 against, 0 abstaining). Houses with a declared vote, a bought vote, or
    /// that moved or are named by the motion are not moved by words.</summary>
    public static (int mine, int theirs, Character? rival, int shift, List<(string houseId, int seats, int before, int after)> moved) Forecast(World w, SenateSystem senate, Motion m, Character speaker, int side)
    {
        var rival = BestAgainst(w, senate, m, side, speaker.HouseId);
        int mine = speaker.Skill("oratory"), theirs = rival?.Skill("oratory") ?? 0, margin = mine - theirs;
        int shift = margin <= 0 ? 0 : margin >= GreatMargin ? 2 : 1;
        var moved = new List<(string, int, int, int)>();
        if (shift == 0) return (mine, theirs, rival, 0, moved);
        foreach (var h in w.Houses.Values.Where(h => h.Id != speaker.HouseId && !World.Outsider(h.Id) && h.Id != m.ProposerHouseId && h.Id != m.TargetId && !m.Votes.ContainsKey(h.Id) && !m.Bought.ContainsKey(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            int seats = senate.Weight(w, h.Id); if (seats <= 0) continue;
            int lean = senate.Lean(w, m, h.Id); if (lean * side < -1 || lean * side > 0) continue;   // wavering: against by one, or abstaining
            int after = lean + side * shift; if (Math.Sign(after) == Math.Sign(lean)) continue;
            moved.Add((h.Id, seats, Math.Sign(lean), Math.Sign(after)));
        }
        return (mine, theirs, rival, shift, moved);
    }

    /// <summary>The speech in words, before it is given: whom it is matched against, and what it would move.</summary>
    public static string Says(World w, SenateSystem senate, Motion m, Character speaker, int side)
    {
        var (mine, theirs, rival, shift, moved) = Forecast(w, senate, m, speaker, side);
        var (f, a) = senate.Tally(w, m);
        int nf = f, na = a; foreach (var x in moved) { if (x.before > 0) nf -= x.seats; else if (x.before < 0) na -= x.seats; if (x.after > 0) nf += x.seats; else if (x.after < 0) na += x.seats; }
        string against = rival != null ? $"{rival.Name} of {w.House(rival.HouseId)?.Name}, the best speaker of those {(side > 0 ? "against" : "for")} it (oratory {theirs})" : $"nobody of note, since no house {(side > 0 ? "leans against" : "leans for")} it";
        string head = $"You speak {(side > 0 ? "for" : "against")} it, with oratory {mine}, against {against}. ";
        if (shift == 0) return head + "They would be heard the better: the speech would move no one. It costs 1 influence, once a year on a motion.";
        string who = moved.Count == 0 ? "no house wavers on it today, so it would turn no vote" : "it would turn " + SenateSystem.AndList(moved.Select(x => $"{w.House(x.houseId)?.Name} ({Counted.Seats(x.seats)})").ToList()) + $": the forecast would go from {f} for and {a} against to {nf} for and {na} against";
        return head + $"{(shift >= 2 ? "A great speech: the wavering houses lean two your way, and your house gains " + GreatLegitimacy + " legitimacy" : "The wavering houses lean one your way")}, and {who}. It costs 1 influence, once a year on a motion.";
    }

    /// <summary>The speech given: the shift written into the motion for each house moved, the chronicle line, and a great speech's legitimacy.</summary>
    public static void Give(World w, SenateSystem senate, Motion m, Character speaker, int side, string motionName)
    {
        var (_, _, _, shift, moved) = Forecast(w, senate, m, speaker, side);
        w.WorldCounters[SpokeKey(m.Id, speaker.HouseId)] = w.Turn + 1;
        foreach (var x in moved) m.Speech[x.houseId] = m.Speech.GetValueOrDefault(x.houseId) + side * shift;
        if (moved.Count > 0) m.SpeechSaid = $"it heard {speaker.Name} speak {(side > 0 ? "for" : "against")} it";
        var house = w.House(speaker.HouseId);
        if (shift >= 2 && house != null) LegitimacyBook.Move(w, house, GreatLegitimacy, LegitimacyBook.Senate, "A great speech in the Senate");
        string listened = moved.Count == 0 ? (shift == 0 ? ", and the chamber heard the other side the better" : ", and no house was moved by it") : $", and {SenateSystem.AndList(moved.Select(x => w.House(x.houseId)?.Name ?? x.houseId).ToList())} {(moved.Count == 1 ? "was" : "were")} seen to listen";
        w.Log($"{speaker.Name} spoke {(side > 0 ? "for" : "against")} {motionName}{listened}.");
        w.WorldCounters["speeches"] = w.Counter("speeches") + 1;
        if (speaker.Id == w.ProtagonistId) w.Tell(moved.Count > 0 ? "good" : "info", $"You spoke {(side > 0 ? "for" : "against")} {motionName}{listened}.{(shift >= 2 ? $" A great speech: your house gains {GreatLegitimacy} legitimacy." : "")}", "senate:chamber");
    }
}
