using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// How a war beyond ends when one side wins it (docs/BEYOND.md, "The victor's terms" and "The chair's purchase"; round 1, D-19 and D-21).
/// The house whose fleets are winning sets the terms the nation is made to take when it sues, from a box that says what each gives a year
/// and in all; and before the chair buys peace in a war a house moved, that house is told, and may speak for the peace or ask a year more.
/// </summary>
public sealed partial class NationSystem
{
    /// <summary>A term the victor may set: what it is, what it gives a year and in all, why it cannot be had (or null), and whether it is
    /// the one set now.</summary>
    public sealed record WinTerm(string Kind, string Label, string Gives, string? Refusal, bool Chosen);

    /// <summary>The terms a house winning this war may set for the nation's peace: tribute with what it took, or a client treaty (round 1,
    /// D-19: "a choice between tribute, a client or worlds, as the war's own terms describe"). The one set is imposed when the nation sues.</summary>
    public static List<WinTerm> WinTerms(World w, Nation n, NationDef d, string houseId)
    {
        bool own = n.WarOf == houseId; bool client = w.HasFlag(PlayerClientsFlag);
        var held = n.OnMap ? Worlds(w, d).Where(x => w.Holding(x.Id)?.OwnerId == houseId).Select(x => x.Name).ToList() : new List<string>();
        string keeps = held.Count == 0 ? "and your house keeps any world of theirs it takes by then" : $"and your house keeps what it took: {string.Join(", ", held)}";
        int all = d.Tribute * SubduedTurns;
        string tribute = $"{Money.Credits(d.Tribute)} a year to {(own ? "your house" : "the Reach's chair")} for {SubduedTurns} years, {Money.Credits(all)} in all; {keeps}";
        string clientGives = $"{Money.Credits(d.Tribute)} a year to {(own ? "your house" : "the Reach's chair")} and {Money.Credits(ClientShare(d))} to your house while the treaty holds ({Money.Credits((d.Tribute + ClientShare(d)) * SubduedTurns)} in {SubduedTurns} years, if it holds so long); its ruler keeps the chair, and every world goes back to it";
        // a client is had only of a nation beaten decisively: set now, it is made one if it is beaten so, and otherwise it pays tribute
        string decisive = !n.OnMap || Decisive(w, n, d) ? "" : $". Only if it is beaten decisively (its capital, {w.Galaxy?.System(n.CapitalSystemId)?.Name ?? n.CapitalSystemId}, taken; the tally {2 * SuesAt(n, d)} ahead; or three in four of its hulls gone); otherwise it pays tribute";
        return new List<WinTerm>
        {
            new("tribute", "Tribute, and keep what you took", tribute, null, !client),
            new("client", "A client of the Reach and of your house", clientGives + decisive, n.OnMap ? null : "only a nation on the map can be made a client", client),
        };
    }
    private static string Cap1(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---- the chair's purchase, and the mover's say in it (D-21) ----

    public const string ChairAskKey = "chair_peace_asked:", ChairYearKey = "chair_peace_year:";
    /// <summary>What a year more costs a house that moved or fought the war: influence spent in the Senate to speak against the chair's
    /// purchase and hold its hand a year (round 2, H-13: "accept, or speak against it in the Senate for 1 influence").</summary>
    public const int YearMoreCost = 1;
    public const string ChairKindKey = "chair_peace_kind:";

    /// <summary>What losing a war beyond costs the Reach, as the Beyond tab promises it, the chair's box asks it and the war's end does it:
    /// one reckoning (round 2, H-13: "the tab said the Reach pays it tribute for 10 years; the word said the chair buys peace for 900
    /// credits"). A nation on the map that holds worlds of the Reach's keeps them, and the chair buys the peace once from its own treasury;
    /// one that holds none is paid tribute for <see cref="PaidYears"/> years, from the chair; one off the map is bought off.</summary>
    public sealed record LossTerm(bool Tribute, int Price, string Says);
    /// <summary>The terms of a war lost, as the chronicle tells them afterwards: "the Reach paid it tribute", "bought peace", "they kept".</summary>
    private static string LossWas(string says) => says.Replace("the Reach pays it tribute", "the Reach paid it tribute").Replace(" buys peace for ", " bought peace for ").Replace("and they keep what they hold", "and they kept what they held");
    public static LossTerm LossTerms(World w, Nation n, NationDef d)
    {
        var chair = RegionSystem.CapitalHolder(w); string from = chair != null ? $"the chair of {chair.Name}" : "the chair";
        if (n.OnMap && !Holds(w, n)) return new LossTerm(true, d.Tribute * PaidYears, $"the Reach pays it tribute, {Money.Credits(d.Tribute)} a year for {PaidYears} years ({Money.Credits(d.Tribute * PaidYears)} in all), from {from}");
        return new LossTerm(false, ChairPrice(d), $"{from} buys peace for {Money.Credits(ChairPrice(d))} from its own treasury" + (n.OnMap ? ", and they keep what they hold of the Reach's" : ""));
    }
    /// <summary>What the chair's purchase was said to be when the house was first asked (1 tribute, 2 bought; 0 when not asked).</summary>
    public static int PromisedKind(World w, string nationId) => w.Counter(ChairKindKey + nationId);

    /// <summary>A house of the Reach has a part in a war beyond: it moved it, or its fleets have fought in it. It is heard before the chair
    /// buys the peace (round 2, H-13: "when the chair settles a war the player's house fights in, a box").</summary>
    public static bool HasPart(World w, Nation n, string houseId) => n.MovedBy == houseId || w.Counter(FoughtKey(houseId, n.Id)) > 0;
    public static int ChairAsked(World w, string nationId) => w.Counter(ChairAskKey + nationId);
    public static bool YearMoreAsked(World w, string nationId) => w.Counter(ChairYearKey + nationId) > 0;
    /// <summary>A year more was asked this year: the chair buys at the end of the next, not this one's.</summary>
    public static bool BuysNextYear(World w, string nationId) => YearMoreAsked(w, nationId) && w.Turn <= w.Counter(ChairYearKey + nationId);
    /// <summary>What the chair will pay to buy the peace of a war lost beyond, from its own treasury.</summary>
    public static int ChairPrice(NationDef d) => d.Tribute * 3;

    /// <summary>The war is lost (the nation's tally the threshold ahead): before the chair buys peace in a Senate war a house of the Reach
    /// moved, the mover is told and has a year to speak (the war gamer's W-X5: "I moved that war; my fleet was one jump from its object; the
    /// year in brief said nothing at all"). True while the peace waits on the mover.</summary>
    private static bool WaitsOnMover(World w, Nation n, NationDef d, string? mine)
    {
        if (mine == null || n.WarOf.Length > 0 || !HasPart(w, n, mine)) return false;   // the player's house is heard if it moved the war or fought in it; another has no say to wait on
        var chair = RegionSystem.CapitalHolder(w); string mover = w.House(n.MovedBy)?.Name ?? n.MovedBy;
        string why = $"{d.Name} stands {n.ScoreNation} to {n.ScoreReach}, {n.ScoreNation - n.ScoreReach} ahead of the Reach, and the war counts as lost at {d.Threshold} ahead";
        if (ChairAsked(w, n.Id) > 0)
        {
            // asked once: let go, the chair buys at the year's end it named; a year more asked, it waits out that year too, once
            if (!YearMoreAsked(w, n.Id) || w.Turn > w.Counter(ChairYearKey + n.Id) + 1) return false;
            w.Log($"The chair waited the year {mover} asked for: {why}. It bought peace at this year's end unless the tally turned.");
            w.Tell("warn", $"The chair waits the year you asked for: {why}. It buys peace at this year's end unless the tally turns.", "military:abroad", n.HouseId);
            return true;
        }
        w.WorldCounters[ChairAskKey + n.Id] = w.Turn;
        var loss = LossTerms(w, n, d); w.WorldCounters[ChairKindKey + n.Id] = loss.Tribute ? 1 : 2;   // what it was said to be, set against what is paid when it is
        bool moved = n.MovedBy == mine;
        w.Log($"The war with {Counted.Mid(d.Name)} was going to be lost: {why}. At this year's end, unless the tally turned, {loss.Says}; {(moved ? $"{mover}, who moved the war," : $"{w.House(mine)?.Name ?? mine}, whose fleets fought in it,")} was heard first.");
        w.Tell("warn", $"{(moved ? "You moved" : "Your fleets fought in")} the war with {Counted.Mid(d.Name)}, and it is going to be lost: {why}. The chair would buy peace at this year's end: {loss.Says}. Accept it and the peace is made now, or speak against it in the Senate ({YearMoreCost} influence) and the chair waits a year: if the tally turns, the war goes on. The choice is under Military, Beyond.", "military:abroad", n.HouseId);
        return true;
    }

    /// <summary>The mover's answer: speak for the peace (it is bought now), or ask a year more (the chair waits a year, and buys then
    /// only if the tally still stands against the Reach).</summary>
    public static string? ChairSayRefusal(World w, Nation? n, House? house, string say)
    {
        if (n == null || house == null) return "no such war";
        if (!n.AtWar || ChairAsked(w, n.Id) == 0) return "the chair is buying no peace";
        if (!HasPart(w, n, house.Id)) return "your house neither moved this war nor fought in it";
        if (YearMoreAsked(w, n.Id)) return "you have asked a year more already";
        if (say is not ("peace" or "year")) return "no such answer";
        return null;
    }

    public static void ChairSay(World w, NationCatalog catalog, string nationId, string houseId, string say)
    {
        var n = w.Nation(nationId); var d = catalog.Def(nationId); var house = w.House(houseId);
        if (d == null || ChairSayRefusal(w, n, house, say) != null) return;
        string part = n!.MovedBy == houseId ? "who moved the war" : "whose fleets fought in it";
        if (say == "year") { w.WorldCounters[ChairYearKey + n.Id] = w.Turn; w.Log($"{house!.Name}, {part} with {Counted.Mid(d.Name)}, spoke against the chair's peace in the Senate, and asked a year more to turn it."); return; }
        w.Log($"{house!.Name}, {part} with {Counted.Mid(d.Name)}, accepted the chair's peace: it was made now.");
        LoseWar(w, n, d, $"{house.Name}, {part}, accepted the peace");
    }

    /// <summary>The throne makes peace for the Reach (round 2, F-14): no vote, and no year for the fleets to answer. A war lost is lost on
    /// the terms the Beyond tab and the chair's box show (<see cref="LossTerms"/>); any other is made on the best terms the tally allows.
    /// Not a house's own war.</summary>
    public static void ThronePeace(World w, NationCatalog catalog, string nationId, string how)
    {
        var n = w.Nation(nationId); var d = catalog.Def(nationId); if (n == null || d == null || !n.AtWar || n.WarOf.Length > 0) return;
        if (ThroneWar.Lost(n, d)) { LoseWar(w, n, d, how); return; }
        w.WorldFlags.Add("foreign_peace"); Bump(w, PeaceMadeCounter, n); Mark(w, "peace_made", n); n.Disposition = Math.Min(100, n.Disposition + PeaceRegard);
        w.Log($"{how}: the peace with {Counted.Mid(d.Name)} was made.");
        Unforced(w, n, d);
        EndWar(w, n, d);
    }

    /// <summary>The war lost: the chair pays (or the Reach pays tribute, or what the nation holds is ceded), and the line says who paid,
    /// how much, and why the war counted as lost.</summary>
    private static void LoseWar(World w, Nation n, NationDef d, string said = "")
    {
        var chair = RegionSystem.CapitalHolder(w);
        n.Disposition = Math.Max(-100, n.Disposition - 10);
        w.WorldCounters[LostCounter] = w.Counter(LostCounter) + 1; w.WorldFlags.Add("war_lost_abroad");
        // a nation that holds worlds of the Reach's keeps them, and is bought off once; one that holds none is paid tribute for ten years
        var loss = LossTerms(w, n, d); bool pays = loss.Tribute;   // one reckoning with what the Beyond tab and the chair's box said (round 2, H-13)
        int promised = PromisedKind(w, n.Id); w.WorldCounters.Remove(ChairKindKey + n.Id);
        if (chair != null) { if (!pays) { chair.Treasury.Credits -= ChairPrice(d); Presentation.TurnStages.Note(w, chair, $"Peace bought from {Counted.Mid(d.Name)}, the war lost", -ChairPrice(d)); } LegitimacyBook.Move(w, chair, -LegitimacyDefeat, LegitimacyBook.Beyond, "A war beyond the Reach lost, and the chair blamed"); }
        if (pays) { n.PaidUntil = w.Turn + PaidYears; n.TreatyWith = n.WarOf; Mark(w, "reach_pays_tribute", n); }
        n.LastPeace = pays ? "paid" : n.OnMap ? "ceded" : "bought"; Bump(w, PeaceKindCounter + ":" + n.LastPeace, n);
        string lost = $"they stood {n.ScoreNation} to {n.ScoreReach}, and {d.Threshold} ahead lost it for the Reach";
        string mover = n.MovedBy.Length > 0 && said.Length == 0 && ChairAsked(w, n.Id) > 0
            ? (YearMoreAsked(w, n.Id) ? $" {w.House(n.MovedBy)?.Name ?? n.MovedBy}, who moved the war, asked a year more, and the year did not turn it." : $" {w.House(n.MovedBy)?.Name ?? n.MovedBy}, who moved the war, said nothing.")
            : said.Length > 0 ? $" {Cap1(said)}." : "";
        // what was said when the house was asked, if it has changed since: they took a world of the Reach's in the year (round 2, H-13)
        string changed = promised > 0 && (promised == 1) != pays ? (pays ? " (when the house was asked, they held a world of the Reach's; they held none by the end, so it was tribute)" : " (when the house was asked, it was to be tribute; they had taken a world of the Reach's since, and kept it)") : "";
        w.Log($"The war with {Counted.Mid(d.Name)} was lost: {lost}. {Cap1(LossWas(loss.Says))}{changed}, and the Reach was shamed.{mover}");
        if (n.OnMap) Bump(w, LostOnMapCounter, n);
        // a warlike ruler who has beaten the Reach is acclaimed: the next time they come, they come to stay
        if (n.OnMap && d.GreatOneIn > 0 && d.GreatTitle.Length > 0 && n.Ruler is { Nature: "warlike", Great: false } victor) MakeGreat(w, n, d, victor, acclaimed: true);
        PeaceOnMap(w, n, d, reachWon: false);
        EndWar(w, n, d);
    }
}
