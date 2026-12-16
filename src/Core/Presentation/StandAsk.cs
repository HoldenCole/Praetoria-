using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The "Before it is done" box for what spends influence or a thousand credits and more and cannot be taken back (persona playtest, round 2,
/// D-25: "Standing for consul (2 influence) ... and buying a 3,000-credit house at the capital have no 'Before it is done' box; motions,
/// petitions and edicts do"): what it costs and what it gives, with the count's year and how the count stands where the house may know it.
/// Read only.
/// </summary>
public static class StandAsk
{
    /// <summary>Standing for consul: the cost, who stands, the year of the count, and the nominees as the count would go today.</summary>
    public static string Consul(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        var me = w.Protagonist; var consul = ElectionSystem.ConsulOffices(offices).FirstOrDefault(); if (me == null || consul == null) return "";
        var who = OfficeSystem.Candidate(w, consul, me.HouseId); int year = w.Turn + ElectionSystem.CountIn(w);
        var noms = ElectionSystem.Nominees(w, offices, weight); var tally = ElectionSystem.Tally(w, offices, weight, noms);
        string poll = tally.Count == 0 ? "no house has a nominee yet" : string.Join(", ", tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(4).Select(kv => $"{w.House(kv.Key)?.Name ?? kv.Key} {kv.Value}"));
        return $"It costs {ElectionSystem.StandInfluence} influence, and cannot be taken back. {(who != null && who.Id != me.Id ? who.Name + " stands" : "You stand")} for the house: your bench nominates {(who != null && who.Id != me.Id ? Pronoun.Him(who) : "you")}, or the house runs alone. "
            + $"{WhichCount(w, offices)}; as it would go today, the nominees stand {poll}.";
    }

    /// <summary>Which count standing for consul now is for (round 4, politician C17: the suffect count of this year shown above the button,
    /// and its confirm said only "the count is at the end of year 30"): "The count is at the end of year 30", or, while a chair waits for a
    /// suffect, "It stands the house at two counts: the suffect count at the end of this year, year 21, for the empty chair of junior
    /// consul, and, not seated there, the consuls' count at the end of year 30".</summary>
    public static string WhichCount(World w, OfficeCatalog offices)
    {
        int year = w.Turn + ElectionSystem.CountIn(w);
        var chairs = ElectionSystem.SuffectChairs(w, offices);
        if (chairs.Count == 0 || year == w.Turn || w.Era == "imperium" || w.Emergency != null) return $"The count is at the end of year {year}";
        return $"It stands the house at two counts: the suffect count at the end of this year, year {w.Turn}, for the empty chair of {Counted.Lower(chairs[0].Name)}, and, not seated there, the consuls' count at the end of year {year}";
    }

    /// <summary>What putting one of the house forward for consul costs the head: a house elected to the consulship may not stand again for
    /// two terms, whoever stood for it (the persona round, the Paradox player: "When I put Vera forward in year 8, I locked my own house, and
    /// so myself, out of the consulship for twenty years. Nothing warned me at the nomination").</summary>
    public static string HouseBarSays(World w, Character who)
    {
        if (w.Protagonist is not { } me || who.Id == me.Id) return "";
        int count = w.Turn + ElectionSystem.CountIn(w), until = count + 2 * ElectionSystem.Every;
        return $"If {Pronoun.He(who)} {Pronoun.Is(who)} elected, your house may not stand for consul again until the count of year {until}, and you could not stand before then either.";
    }

    /// <summary>Standing for a rung of the ladder: the cost, the year of the count, and how many names are down for how many seats.</summary>
    public static string Rung(World w, OfficeCatalog offices, RungDef rung)
    {
        int next = LadderSystem.CountIn(w, offices), year = w.Turn + Math.Max(0, next), names = LadderSystem.Candidates(w, offices, rung).Count;
        return $"It costs {LadderSystem.StandInfluence} influence, and cannot be taken back. Your name goes down for {rung.Name.ToLowerInvariant()} at the count at the end of year {year}, "
            + $"where {Counted.Word(names)} {(names == 1 ? "name is" : "names are")} down so far for {Counted.Seats(rung.Seats)}. Withdrawn, the influence is not given back.";
    }

    /// <summary>A house at the capital: what it costs and from where, and what it gives.</summary>
    public static string TownHouse(World w, Character forWhom, bool fromPurse)
    {
        var me = w.Protagonist; bool you = forWhom.Id == me?.Id; int cost = WealthSystem.TownHouseCost(w, forWhom);
        return $"{Money.Credits(cost)} from {(fromPurse ? "your own purse" : "the house's treasury")}, for good. {(you ? "You are" : forWhom.Name + " is")} at the capital while {(you ? "you hold" : Pronoun.He(forWhom) + " holds")} it: "
            + $"{Counted.Of(WealthSystem.TownHouseVotes, "vote")} more at any count {(you ? "you stand" : Pronoun.He(forWhom) + " stands")} in, and the poll of that count before it is held."
            + (you ? "" : $" {forWhom.Name} thinks {(fromPurse ? WealthSystem.TownHousePurseRegard : WealthSystem.TownHouseRegard)} the better of you for it.");
    }
}
