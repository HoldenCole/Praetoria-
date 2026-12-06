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
    /// <summary>What a year more costs the house that moved the war: influence spent in the Senate to hold the chair's hand.</summary>
    public const int YearMoreCost = 2;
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
        if (mine == null || n.WarOf.Length > 0 || n.MovedBy != mine) return false;   // the player's house is heard; another mover has no say to wait on
        var chair = RegionSystem.CapitalHolder(w); string mover = w.House(n.MovedBy)?.Name ?? n.MovedBy;
        string why = $"{d.Name} stands {n.ScoreNation} to {n.ScoreReach}, {n.ScoreNation - n.ScoreReach} ahead of the Reach, and the war counts as lost at {d.Threshold} ahead";
        if (ChairAsked(w, n.Id) > 0)
        {
            // asked once: let go, the chair buys at the year's end it named; a year more asked, it waits out that year too, once
            if (!YearMoreAsked(w, n.Id) || w.Turn > w.Counter(ChairYearKey + n.Id) + 1) return false;
            w.Log($"The chair waits the year {mover} asked for: {why}. It buys peace at this year's end unless the tally turns.");
            w.Tell("warn", $"The chair waits the year you asked for: {why}. It buys peace at this year's end unless the tally turns.", "military:abroad", n.HouseId);
            return true;
        }
        w.WorldCounters[ChairAskKey + n.Id] = w.Turn;
        w.Log($"The war with {d.Name} is going to be lost: {why}. The chair{(chair != null ? $" of {chair.Name}" : "")} will buy peace for {Money.Credits(ChairPrice(d))} at this year's end, unless the tally turns; {mover}, who moved the war, is heard first.");
        if (n.MovedBy == mine)
            w.Tell("warn", $"You moved the war with {d.Name}, and it is going to be lost: {why}. The chair{(chair != null ? $" of {chair.Name}" : "")} will buy peace for {Money.Credits(ChairPrice(d))} at this year's end. Speak for the peace and it is made now, or ask a year more ({YearMoreCost} influence): if the tally turns, the war goes on. The choice is under Military, Beyond.", "military:abroad", n.HouseId);
        return true;
    }

    /// <summary>The mover's answer: speak for the peace (it is bought now), or ask a year more (the chair waits a year, and buys then
    /// only if the tally still stands against the Reach).</summary>
    public static string? ChairSayRefusal(World w, Nation? n, House? house, string say)
    {
        if (n == null || house == null) return "no such war";
        if (!n.AtWar || ChairAsked(w, n.Id) == 0) return "the chair is buying no peace";
        if (n.MovedBy != house.Id) return "you did not move this war";
        if (YearMoreAsked(w, n.Id)) return "you have asked a year more already";
        if (say is not ("peace" or "year")) return "no such answer";
        return null;
    }

    public static void ChairSay(World w, NationCatalog catalog, string nationId, string houseId, string say)
    {
        var n = w.Nation(nationId); var d = catalog.Def(nationId); var house = w.House(houseId);
        if (d == null || ChairSayRefusal(w, n, house, say) != null) return;
        if (say == "year") { w.WorldCounters[ChairYearKey + n!.Id] = w.Turn; w.Log($"{house!.Name}, who moved the war with {d.Name}, asks the chair a year more to turn it before the peace is bought."); return; }
        w.Log($"{house!.Name}, who moved the war with {d.Name}, speaks for the peace: the chair buys it now.");
        LoseWar(w, n!, d, $"{house.Name}, who moved the war, spoke for the peace");
    }

    /// <summary>The war lost: the chair pays (or the Reach pays tribute, or what the nation holds is ceded), and the line says who paid,
    /// how much, and why the war counted as lost.</summary>
    private static void LoseWar(World w, Nation n, NationDef d, string said = "")
    {
        var chair = RegionSystem.CapitalHolder(w);
        n.Disposition = Math.Max(-100, n.Disposition - 10);
        w.WorldCounters[LostCounter] = w.Counter(LostCounter) + 1; w.WorldFlags.Add("war_lost_abroad");
        // a nation that holds worlds of the Reach's keeps them, and is bought off once; one that holds none is paid tribute for ten years
        bool pays = n.OnMap && !Holds(w, n);
        if (chair != null) { if (!pays) { chair.Treasury.Credits -= ChairPrice(d); Presentation.TurnStages.Note(w, chair, $"Peace bought from {d.Name}, the war lost", -ChairPrice(d)); } LegitimacyBook.Move(w, chair, -LegitimacyDefeat, LegitimacyBook.Beyond, "A war beyond the Reach lost, and the chair blamed"); }
        if (pays) { n.PaidUntil = w.Turn + PaidYears; n.TreatyWith = n.WarOf; Mark(w, "reach_pays_tribute", n); }
        n.LastPeace = pays ? "paid" : n.OnMap ? "ceded" : "bought"; Bump(w, PeaceKindCounter + ":" + n.LastPeace, n);
        string lost = $"they stand {n.ScoreNation} to {n.ScoreReach}, and {d.Threshold} ahead loses it for the Reach";
        string mover = n.MovedBy.Length > 0 && said.Length == 0 && ChairAsked(w, n.Id) > 0
            ? (YearMoreAsked(w, n.Id) ? $" {w.House(n.MovedBy)?.Name ?? n.MovedBy}, who moved the war, asked a year more, and the year did not turn it." : $" {w.House(n.MovedBy)?.Name ?? n.MovedBy}, who moved the war, said nothing.")
            : said.Length > 0 ? $" {Cap1(said)}." : "";
        w.Log(pays ? $"The war with {d.Name} is lost: {lost}. They hold nothing of the Reach's to keep, so the Reach pays: {Money.Credits(d.Tribute)} a year for {PaidYears} years, from the chair{(chair != null ? $" of {chair.Name}" : "")}, and the Reach is shamed.{mover}"
            : $"The war with {d.Name} is lost: {lost}. The chair{(chair != null ? $" of {chair.Name}" : "")} buys peace for {Money.Credits(ChairPrice(d))} from its own treasury, and the Reach is shamed.{mover}");
        if (n.OnMap) Bump(w, LostOnMapCounter, n);
        // a warlike ruler who has beaten the Reach is acclaimed: the next time they come, they come to stay
        if (n.OnMap && d.GreatOneIn > 0 && d.GreatTitle.Length > 0 && n.Ruler is { Nature: "warlike", Great: false } victor) MakeGreat(w, n, d, victor, acclaimed: true);
        PeaceOnMap(w, n, d, reachWon: false);
        EndWar(w, n, d);
    }
}
