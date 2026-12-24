using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The capital of the Republic taken by a house's fleet (docs/MILITARY.md, "The capital taken"; the price trend, 2026-12-23: "the fall of the
/// capital was a small news box and the General page still said the Republic was sound"). The other houses take sides the day it falls: those who
/// think well of the taker send to them, and the rest send to each other. The taker answers for it before the Senate (the_keys_of_the_house), and
/// one who means to keep it finds the strongest of the others in arms by the year's end. The Republic is not sound for four years after.
/// </summary>
public static class CapitalFall
{
    public const string YearKey = "capital_taken_year", TakenFlag = "capital_taken_by_us", LeagueFlag = "capital_league_forms", SidesFact = "capital_sides", AgainstChar = "against_you_at_the_capital";
    /// <summary>Who thinks this well of the taker stands with them; how long the thing is fresh.</summary>
    public const int WithAt = 25, Fresh = 4;
    public const int WithGains = 4, AgainstLoses = 14, GivenBack = 12, KeptLoses = 8, League = 2;

    public static bool Is(World w, Holding h) => h.IsPlanet && !w.IsImperium && w.Galaxy is { } g && g.Capital == h.SystemId && w.PlanetHolder(h.SystemId) == h.OwnerId;
    public static bool Recent(World w) => w.Counter(YearKey) is > 0 and var y && w.Turn + 1 - y < Fresh;

    private static List<(House House, Character Head)> Others(World w, string taker, string from) =>
        w.Houses.Values.Where(h => h.Id != taker && h.Id != from && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any()).OrderBy(h => h.Id, StringComparer.Ordinal)
            .Select(h => (h, Economy.HeadOf(w, h))).Where(x => x.Item2 is { Alive: true }).Select(x => (x.h, x.Item2!)).ToList();

    /// <summary>The capital has changed hands by force.</summary>
    public static void Taken(World w, Holding h, string taker, string from)
    {
        if (!Is(w, h) || !w.OfTheReach(taker) || w.Protagonist is not { } me) return;
        bool again = Recent(w); w.WorldCounters[YearKey] = w.Turn + 1;
        if (taker != me.HouseId) { if (!again) w.Tell("warn", $"{h.Name} has fallen: {w.House(taker)?.Name ?? taker} holds the capital of the Republic, and the Senate sits under its guns.", "galaxy:" + h.SystemId, h.Id); return; }
        if (again) return;   // taken, lost and taken again: the houses chose their sides the first time
        var with = new List<string>(); var against = new List<(House House, Character Head)>();
        foreach (var (house, head) in Others(w, taker, from))
        {
            var r = w.Relationship(head.Id, me.Id);
            if (r.Disposition >= WithAt) { with.Add(house.Name); r.Disposition = Math.Min(100, r.Disposition + WithGains); }
            else { against.Add((house, head)); r.Disposition = Math.Max(-100, r.Disposition - AgainstLoses); head.Flags.Add(AgainstChar); }
        }
        w.Facts[SidesFact] = Sides(with, against.Select(x => x.House.Name).ToList()); w.WorldFlags.Add(TakenFlag);
        w.Log($"{h.Name}, the capital of the Republic, fell to {w.House(taker)?.Name ?? taker}. " + w.Facts[SidesFact]);
    }

    /// <summary>Who has sent to whom, as the report and the chronicle say it.</summary>
    internal static string Sides(IReadOnlyList<string> with, IReadOnlyList<string> against)
    {
        string List(IReadOnlyList<string> n) => n.Count <= 3 ? (n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1]) : $"{n[0]}, {n[1]} and {Counted.Word(n.Count - 2)} more";
        string a = with.Count == 0 ? "No house had sent word to yours by noon" : $"{List(with)} had sent word to yours by noon";
        return against.Count == 0 ? a + ", and nobody spoke against it." : $"{a}. {List(against)} had sent word to each other.";
    }

    public const string Give = "give", Hold = "hold", Rule = "rule";
    /// <summary>The ones who set themselves against the taker the day it fell, and are there still.</summary>
    public static List<Character> Against(World w) => w.Characters.Values.Where(c => c.Alive && c.Flags.Contains(AgainstChar)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
    public static int Moves(string terms) => terms switch { Give => GivenBack, Rule => -KeptLoses, _ => 0 };

    /// <summary>What the taker told the Senate: the capital's keys given back, held until the peace, or kept.</summary>
    public static void Answer(World w, string terms)
    {
        if (w.Protagonist is not { } me) return;
        foreach (var c in Against(w)) { var r = w.Relationship(c.Id, me.Id); r.Disposition = Math.Clamp(r.Disposition + Moves(terms), -100, 100); }
        if (terms == Rule) w.WorldFlags.Add(LeagueFlag); else foreach (var c in Against(w)) c.Flags.Remove(AgainstChar);
    }

    /// <summary>The year's turn: the league of those against one who kept the capital takes the field, its strongest first.</summary>
    public static void Tick(World w, FleetSystem fleets)
    {
        w.WorldFlags.Remove(TakenFlag);
        if (!w.WorldFlags.Remove(LeagueFlag) || w.Protagonist is not { } me) return;
        var league = Against(w); foreach (var c in league) c.Flags.Remove(AgainstChar);
        int Guns(string id) => w.Fleets.Values.Where(f => f.OwnerId == id).Sum(f => f.Strength);
        var arms = league.Select(c => c.HouseId).Distinct().Where(id => id != me.HouseId && !w.AtWar(id, me.HouseId) && Guns(id) > 0).OrderByDescending(Guns).ThenBy(x => x, StringComparer.Ordinal).Take(League).ToList();
        foreach (var id in arms) fleets.DeclareWar(w, id, me.HouseId);
        if (arms.Count == 0) return;
        string who = string.Join(" and ", arms.Select(id => w.House(id)?.Name ?? id));
        w.Log($"{who} declared for the Senate, and went to war with the house that held the capital.");
        w.Tell("bad", $"{who} {(arms.Count == 1 ? "has" : "have")} declared for the Senate: {(arms.Count == 1 ? "it is" : "they are")} at war with your house until the capital is given up or a peace is made.", "military", arms[0]);
    }
}
