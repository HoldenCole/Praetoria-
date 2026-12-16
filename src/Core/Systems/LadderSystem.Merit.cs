using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Talent that climbs (docs/LADDER.md, "Merit, and the abler candidate"; the owner, 2026-12-15: "If you have a player that is really good
/// and their character is really good then they shouldn't be held back by some arbitrary rules ... he moved up quickly just based off of
/// how good he was"). A candidate's merit (<see cref="Merit"/>) counted at the ladder's count; now it counts at the consuls' too, a
/// candidate much the abler draws houses away from the one their bench or their liking would have had, and one of great merit may stand
/// for the consulship ten years before its age and without the praetorship, as the Republic has always found a way for its prodigies.
/// What still binds a house: its own candidate, its patron's, a pledge of its seats, leading its bench, war, and a head who thinks
/// ill of the abler. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    /// <summary>Merit at which one is among the ablest of the age (<see cref="Great"/>), and how many years sooner such a one may stand for
    /// the consulship than its age asks.</summary>
    public const int GreatMerit = 45, GreatYounger = 10;
    /// <summary>How much the abler another candidate must be, in merit, before a house leaves the one its bench or its liking would have had
    /// for them: a head who is Just or Honorable sooner, a Loyal one later, and an old family later still for a new name. A head who thinks
    /// this ill of the abler's house, or worse, never does.</summary>
    public const int CrossMargin = 20, CrossMarginFair = 15, CrossMarginLoyal = 30, CrossMarginOld = 10, CrossRegard = -20;

    /// <summary>One of the ablest of the age: merit of <see cref="GreatMerit"/> or more.</summary>
    public static bool Great(Character c) => Merit(c) >= GreatMerit;

    /// <summary>Merit in words, with its parts: "56: oratory 9 and charisma 9, twice over; rank 3, twice over; a sixth of renown 100".</summary>
    public static string MeritSays(Character c)
    {
        int laurels = AcademySystem.Laurels(c);
        return $"{Merit(c)}: oratory {c.Skill("oratory")} and charisma {c.Skill("charisma")}, twice over; rank {c.CareerRank}, twice over; a sixth of renown {LifeSystem.Renown(c)}"
            + (laurels > 0 ? $"; {Counted.Of(laurels, "laurel")}" : "");
    }

    /// <summary>How much the abler <paramref name="abler"/> must be than the one a house would otherwise have, for the house to vote for them
    /// instead: <see cref="int.MaxValue"/> where it never would (at war with their house, its head thinking <see cref="CrossRegard"/> or worse
    /// of it, blood between them, or no head to ask).</summary>
    public static int CrossAt(World w, House h, Character abler)
    {
        var head = Economy.HeadOf(w, h); var ah = w.House(abler.HouseId);
        if (head == null || ah == null || ah.Id == h.Id) return int.MaxValue;
        if (w.AtWar(h.Id, ah.Id) || FeudSystem.Lean(w, h.Id, ah.Id) < 0) return int.MaxValue;
        if (Opinion.OfHouse(w, h, ah) <= CrossRegard) return int.MaxValue;
        int at = head.NatureTraits.Contains("Loyal") ? CrossMarginLoyal : head.NatureTraits.Contains("Just") || head.NatureTraits.Contains("Honorable") ? CrossMarginFair : CrossMargin;
        if (ah.Origin == "new" && h.Origin == "old") at += CrossMarginOld;
        return at;
    }

    /// <summary>The candidate a house leaves <paramref name="bound"/> for, the one its bench or its liking would have had: the ablest of the
    /// rest, of another house, where much the abler by <see cref="CrossAt"/>; else null.</summary>
    public static Character? AblerThan(World w, House h, Character bound, IEnumerable<Character> others)
    {
        var best = others.Where(c => c.HouseId != bound.HouseId && c.HouseId != h.Id).OrderByDescending(Merit).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        if (best == null) return null;
        int at = CrossAt(w, h, best);
        return at != int.MaxValue && Merit(best) - Merit(bound) >= at ? best : null;
    }

    /// <summary>Why a house left the one it would have had for the abler, in words: "it holds Marcus Crane much the abler, merit 56 to Livia Harker's 22".</summary>
    public static string AblerSays(World w, Character abler, Character bound) =>
        $"it holds {(abler.Id == w.ProtagonistId ? "you" : abler.Name)} much the abler, merit {Merit(abler)} to {(bound.Id == w.ProtagonistId ? "your" : bound.Name + "'s")} {Merit(bound)}";

    /// <summary>The count at the end of a year that has both: the ladder's is held first, and one who stands there does not stand for consul
    /// at the same year's count (<see cref="OfficeSystem.Candidate"/>; persona playtest, round 2, D-03). Before the merit rules nobody young
    /// enough for a rung could be consul as well; one of great merit can, so the clash is refused when the name goes down, not found at the
    /// count. Null where the two counts fall in different years.</summary>
    public static int? BothCountsIn(World w, OfficeCatalog offices)
    {
        if (!Active(w, offices) || ElectionSystem.ConsulOffices(offices).FirstOrDefault() is null) return null;
        int ladder = w.Turn + CountIn(w, offices), consul = w.Turn + ElectionSystem.CountIn(w);
        return CountIn(w, offices) >= 0 && ladder == consul ? ladder : null;
    }
    /// <summary>Why this person may not put their name down for a rung: the house stands for consul in their person at the same year's count.</summary>
    public static string? ConsulClash(World w, OfficeCatalog offices, Character who)
    {
        if (BothCountsIn(w, offices) is not { } year || !w.HasFlag(ElectionSystem.StandFlag(who.HouseId))) return null;
        if (OfficeSystem.Candidate(w, ElectionSystem.ConsulOffices(offices).First(), who.HouseId, evenAway: true)?.Id != who.Id) return null;
        return $"{Pronoun.Says(w, who, "stand", "stands")} for consul at the count at the end of year {year}, and the ladder's count is that year too: one person stands at one count a year";
    }
    /// <summary>Why the house may not stand for consul in this person's name: they stand for a rung at the same year's count.</summary>
    public static string? RungClash(World w, OfficeCatalog offices, Character? who)
    {
        if (who == null || BothCountsIn(w, offices) is not { } year || w.Candidacies.FirstOrDefault(cd => cd.CharacterId == who.Id) is not { } cd) return null;
        string rung = (offices.Rung(cd.RungId)?.Name ?? cd.RungId).ToLowerInvariant();
        return $"{Pronoun.Says(w, who, "stand", "stands")} for {rung} at the count at the end of year {year}, the year the consuls are elected too: one person stands at one count a year, so withdraw that name first";
    }

    /// <summary>What one of great merit may do that others may not, said for a screen: "Of great merit (45 or more): you may stand for consul
    /// from 30, and need not have been praetor".</summary>
    public static string GreatSays(World w, OfficeCatalog offices, Character c)
    {
        var consul = ElectionSystem.ConsulOffices(offices).FirstOrDefault(); if (consul == null || !Great(c)) return "";
        bool you = c.Id == w.ProtagonistId; string req = consul.Requires.Length > 0 ? (offices.Rung(consul.Requires)?.Name ?? consul.Requires).ToLowerInvariant() : "";
        return $"Of great merit ({GreatMerit} or more): {(you ? "you" : Pronoun.He(c))} may stand for consul from {OfficeSystem.AgeAsked(w, consul, c)}" + (req.Length > 0 ? $", and need not have been {req}" : "");
    }
}
