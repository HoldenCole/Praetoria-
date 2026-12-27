using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The account of a war by year (docs/MILITARY.md, "Commanding a navy"; docs/PLAYTHROUGH.md, Hard: "a year-end report of the war").
/// A war's year is closed when the year turns, after the battles are fought and the sieges resolved: the battles and who won them,
/// the hulls each side lost and took, the worlds and stations that changed hands, the score as the year opened and closed, and what
/// each house's fleets in commission cost it in credits and helium-3. What happens after the close (a peace and what it cedes) is
/// written into the next account. Every war between houses is kept this way, the player's or not; a war that ends goes to
/// <see cref="World.PastWars"/> with its account. Wars with the nations beyond the Reach have their own tally (docs/BEYOND.md) and
/// are not kept here. RNG-free; nothing here decides anything.
/// </summary>
public static class WarLedger
{
    /// <summary>How many ended wars are kept: of the player's house, and between other houses.</summary>
    public const int KeptOwn = 40, KeptOthers = 12;

    // ---------------- the score (docs/MILITARY.md, "The war's score") ----------------

    /// <summary>What a battle and a world score. A battle won is worth what it did: one, and one more for each hull the beaten side lost (sunk,
    /// taken or scattered), to <see cref="BattleMost"/>; one the beaten side drew off from with nothing lost, <see cref="DrawnOff"/>; a world
    /// taken, <see cref="WorldTaken"/> (the playtest of 2026-12, I16: one levy frigate sunk scored 2, and a whole navy destroyed 2 as well).</summary>
    public const int BattleMost = 4, DrawnOff = 1, WorldTaken = 3;
    public static int BattlePoints(bool drewOff, int loserLost) => drewOff ? DrawnOff : Math.Clamp(1 + loserLost, 1, BattleMost);
    /// <summary>The rule in words, the same on every screen that says it.</summary>
    public const string ScoreRule = "a battle won is 1, and 1 more for each hull the beaten side lost, to 4; drawn off from, 1; a world taken, 3, and 1 more if it is a key on the Great Road";
    public const string Target = "military:wars";

    /// <summary>The last year whose account is closed: a war's first account is the year after it was declared.</summary>
    public static int Closed(War war) => Math.Max(war.ClosedThrough, war.Since);

    /// <summary>The account that what happens now is written into: this year's until the year's turn closes it, then the next.</summary>
    public static WarYear Year(World w, War war)
    {
        int turn = Closed(war) >= w.Turn ? w.Turn + 1 : w.Turn;
        if (war.Years.Count > 0 && war.Years[^1].Turn >= turn) return war.Years[^1];
        var y = new WarYear { Turn = turn, OpenA = war.ScoreA, OpenB = war.ScoreB, CloseA = war.ScoreA, CloseB = war.ScoreB };
        war.Years.Add(y); return y;
    }

    /// <summary>The accounts that are closed, oldest first.</summary>
    public static IEnumerable<WarYear> ClosedYears(War war) => war.Years.Where(y => y.Turn <= Closed(war) || war.Ended > 0);

    /// <summary>A battle of the war: who won, and what each lost (sunk, scattered and taken as prizes, all told). With its record, it is
    /// written on the war's page by place, with each side's hulls by name, the prizes apart from the sunk, and the score after it; the
    /// <paramref name="points"/> it scores are moved here, after the year's account is opened.</summary>
    public static WarEvent? Battle(World w, War war, string winner, int winnerLost, int loserLost, BattleRecord? rec = null, int points = 0)
    {
        var y = Year(w, war); y.Battles++;
        if (winner == war.HouseA) { y.WonA++; y.LostA += winnerLost; y.LostB += loserLost; } else { y.WonB++; y.LostB += winnerLost; y.LostA += loserLost; }
        if (points > 0) war.AddScore(winner, points);
        if (rec == null) return null;
        string a = war.HouseA, b = war.HouseB;
        var e = new WarEvent
        {
            Kind = "battle", Turn = y.Turn, Place = rec.Place, By = rec.AttackerId, Winner = winner, Chance = rec.AttackerChance(), Points = points,
            LostA = rec.LostBy(a), LostB = rec.LostBy(b), SunkA = rec.SunkBy(a), SunkB = rec.SunkBy(b), ScatteredA = rec.ScatteredBy(a), ScatteredB = rec.ScatteredBy(b),
            TakenA = rec.PrizesBy(a), TakenB = rec.PrizesBy(b), NamesA = rec.SunkNames(a), NamesB = rec.SunkNames(b), PrizeNamesA = rec.TakenNames(a), PrizeNamesB = rec.TakenNames(b),
            ScoreA = war.ScoreA, ScoreB = war.ScoreB,
        };
        y.Events.Add(e);
        return e;
    }

    /// <summary>A storm of a world in the war (round 2, H-02: "hulls lost in storms counted in the war's losses"): who stormed it, at what
    /// chance, whether it carried, the hulls lost under the walls by name, and the manpower it took. A storm that carries is followed by the
    /// world's fall (<see cref="Changed"/>), which moves the score.</summary>
    public static WarEvent? Storm(World w, Holding h, string stormer, bool carried, int chance, List<string> lostNames, int lost, int manpower)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(stormer, h.OwnerId)); if (war == null) return null;
        var y = Year(w, war); bool a = stormer == war.HouseA;
        if (a) { y.StormsA++; if (carried) y.CarriedA++; y.StormLostA += lost; } else { y.StormsB++; if (carried) y.CarriedB++; y.StormLostB += lost; }
        var e = new WarEvent { Kind = "storm", Turn = y.Turn, Place = h.Name, By = stormer, Carried = carried, Chance = chance, Manpower = manpower, ScoreA = war.ScoreA, ScoreB = war.ScoreB };
        if (a) { e.LostA = lost; e.SunkA = lost; e.NamesA = lostNames.ToList(); } else { e.LostB = lost; e.SunkB = lost; e.NamesB = lostNames.ToList(); }
        y.Events.Add(e);
        return e;
    }

    /// <summary>A step of a siege between two houses at war, for the war's page: laid ("siege", its clock in the note), lifted, a purse refused,
    /// or an order that could not be carried out (its reason in the note).</summary>
    public static WarEvent? Siege(World w, Holding h, string besieger, string kind, string note = "", int credits = 0, int chance = -1)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(besieger, h.OwnerId)); if (war == null) return null;
        var y = Year(w, war);
        var e = new WarEvent { Kind = kind, Turn = y.Turn, Place = h.Name, By = besieger, Note = note, Credits = credits, Chance = chance, ScoreA = war.ScoreA, ScoreB = war.ScoreB };
        y.Events.Add(e);
        return e;
    }

    /// <summary>The world a house's head sits at: its seat if it has built one, else the old seat it began with while it holds it, else its
    /// most peopled world. One rule for every screen and every reckoning (the persona round 5, the science fiction reader: "my house's seat
    /// drifted on its own from Tessaly, 1.2 billion people, to the 5-million-person colony, then to the fortress I had just conquered, and
    /// I never learned why": the office took the first world by its id, the map the old seat, the wars the most peopled).</summary>
    public static Holding? SeatOf(World w, string houseId) => SeatAndWhy(w, houseId).seat;

    /// <summary>The seat (<see cref="SeatOf"/>) and why it is the seat, as a clause: "the house built its seat there", "it was the house's
    /// seat before the story began ...", "it is the most peopled of the house's worlds ..."; null and "" when the house holds no world.</summary>
    public static (Holding? seat, string why) SeatAndWhy(World w, string houseId)
    {
        var house = w.House(houseId); if (house == null) return (null, "");
        if (house.SeatGrade > 0 && w.Holding(house.SeatHoldingId) is { } s && s.OwnerId == houseId && s.IsPlanet) return (s, "the house built its seat there");
        var worlds = w.HoldingsOf(houseId).Where(x => x.IsPlanet).ToList();
        if (worlds.FirstOrDefault(x => x.Id == houseId + "_seat") is { } old)
            return (old, "it was the house's seat before the story began, and the house still holds it");
        return (worlds.OrderByDescending(x => x.Population).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault(), "it is the most peopled of the house's worlds, and the house has built no seat of its own");
    }

    /// <summary>Somebody of another house commanded <paramref name="side"/>'s fleet by service in a battle of the war (docs/MILITARY.md, "A command by service").</summary>
    public static void Served(World w, War war, string side, string commanderId)
    {
        var y = Year(w, war); var list = side == war.HouseA ? y.ServedA : y.ServedB;
        if (!list.Contains(commanderId)) list.Add(commanderId);
    }

    /// <summary>Hulls taken as prizes by the boarders of <paramref name="taker"/> from <paramref name="from"/>.</summary>
    public static void Prizes(World w, string taker, string from, int hulls)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(taker, from)); if (war == null || hulls <= 0) return;
        var y = Year(w, war); if (taker == war.HouseA) y.TakenA += hulls; else y.TakenB += hulls;
    }

    /// <summary>A world or a station changed hands between two houses at war (call when it has, before the score is moved): taken by
    /// siege, or ceded at the peace. A peace made this year is still the war's: what it cedes is written into it.
    /// <para><paramref name="seat"/>: it was the losing house's seat (<see cref="SeatOf"/>, read before it changed hands). The
    /// <paramref name="points"/> it scores go to <paramref name="to"/>, moved here; <paramref name="way"/> says how a siege ended it
    /// ("starved", "stormed", "bought"), for the war's page.</para></summary>
    public static void Changed(World w, Holding h, string from, string to, string how, bool seat = false, int points = 0, string way = "")
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(from, to)) ?? w.PastWars.LastOrDefault(x => x.Between(from, to) && x.Ended == w.Turn);
        if (war == null) return;
        var y = Year(w, war);
        bool last = h.IsPlanet && !w.HoldingsOf(from).Any(x => x.IsPlanet && x.Id != h.Id);
        y.Changed.Add(new WarChange { HoldingId = h.Id, Name = h.Name, FromId = from, ToId = to, How = how, World = h.IsPlanet, Seat = seat && h.IsPlanet, Last = last });
        if (points > 0 && w.Wars.Contains(war)) war.AddScore(to, points);
        y.Events.Add(new WarEvent { Kind = how == "ceded" ? "ceded" : "fell", Turn = y.Turn, Place = h.Name, By = to, Winner = to, Points = points, Note = way, ScoreA = war.ScoreA, ScoreB = war.ScoreB });
    }

    /// <summary>A seat on a world (a province of it, docs/PROVINCES.md) passed from one house at war to the other: the house that
    /// held it had no fleet left to keep it.</summary>
    public static void Seat(World w, Holding h, string seat, string from, string to)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(from, to)); if (war == null) return;
        var y = Year(w, war);
        y.Changed.Add(new WarChange { HoldingId = h.Id, Name = seat, FromId = from, ToId = to, How = "taken", World = false });
        y.Events.Add(new WarEvent { Kind = "seat", Turn = y.Turn, Place = seat, By = to, Winner = to, Note = h.Name, ScoreA = war.ScoreA, ScoreB = war.ScoreB });
    }

    /// <summary>What a house's fleets in commission cost it as the year turned, in credits (hundreds) and helium-3. A house in more
    /// wars than one bears it once: it is shared between them, the odd part to the oldest.</summary>
    public static void Cost(World w, string houseId, int credits, int fuel)
    {
        var wars = w.Wars.Where(x => x.Involves(houseId)).ToList(); if (wars.Count == 0 || (credits <= 0 && fuel <= 0)) return;
        credits = Math.Max(0, credits); fuel = Math.Max(0, fuel);
        for (int i = 0; i < wars.Count; i++)
        {
            int c = credits / wars.Count + (i == 0 ? credits % wars.Count : 0), f = fuel / wars.Count + (i == 0 ? fuel % wars.Count : 0);
            var y = Year(w, wars[i]);
            if (houseId == wars[i].HouseA) { y.CreditsA += c; y.FuelA += f; y.SharedA = wars.Count > 1; } else { y.CreditsB += c; y.FuelB += f; y.SharedB = wars.Count > 1; }
        }
    }

    /// <summary>The wages of a free company hired for a war, as they are paid (the first year at the hire, then a year at each turn): booked to
    /// the war the company was hired for, in the year's credits with the keep of the fleets, so the war's page, its victory card and the
    /// chronicle count them (docs/MILITARY.md, "Free companies"). Hired against more than one enemy, the wages are shared as the keep is.</summary>
    public static void Wages(World w, string houseId, int credits, IReadOnlyCollection<string> against)
    {
        if (credits <= 0) return;
        var wars = w.Wars.Where(x => x.Involves(houseId) && (against.Count == 0 || against.Contains(x.Other(houseId)))).OrderBy(x => x.Since).ToList();
        if (wars.Count == 0) return;   // hired for a war beyond the Reach, which keeps no account of credits
        for (int i = 0; i < wars.Count; i++)
        {
            int c = credits / wars.Count + (i == 0 ? credits % wars.Count : 0);
            var y = Year(w, wars[i]);
            if (houseId == wars[i].HouseA) { y.CreditsA += c; y.WagesA += c; } else { y.CreditsB += c; y.WagesB += c; }
        }
    }

    /// <summary>The year turns: every standing war's account for it is closed with the score as it stands, and the next is opened.
    /// Safe to call more than once in a year.</summary>
    public static void Close(World w)
    {
        foreach (var war in w.Wars)
        {
            if (Closed(war) >= w.Turn) continue;
            var y = Year(w, war); y.CloseA = war.ScoreA; y.CloseB = war.ScoreB;
            war.ClosedThrough = w.Turn; Year(w, war);
        }
    }

    /// <summary>A war is over and is struck from the standing wars by the caller: it is kept among the past wars from this moment,
    /// so that what the peace cedes can still be written into it. <see cref="Finish"/> settles it.</summary>
    public static void Archive(World w, War war)
    {
        if (war.Ended > 0 || w.PastWars.Contains(war)) return;
        war.Ended = Math.Max(1, w.Turn); war.EndedAtTurn = w.Turning; war.NameA = w.House(war.HouseA)?.Name ?? war.HouseA; war.NameB = w.House(war.HouseB)?.Name ?? war.HouseB; w.PastWars.Add(war);
    }

    /// <summary>Settle a war that is over: how it ended, its last account closed, the player's house told, and the oldest of the
    /// past wars let go when there are too many.</summary>
    public static void Finish(World w, War war, string how)
    {
        Archive(w, war); war.Ending = how;
        if (war.Years.Count > 0 && war.Years[^1].Turn > Closed(war))
        {
            var last = war.Years[^1];
            if (last.Empty()) war.Years.RemoveAt(war.Years.Count - 1); else { last.CloseA = war.ScoreA; last.CloseB = war.ScoreB; }
        }
        string? mine = w.Protagonist?.HouseId;
        // told as good news or ill by how it went for the house, as its moment of the year says it (docs/EVENTS.md, "The big moments")
        if (mine != null && war.Involves(mine)) w.Tell(Outcome(war, mine) switch { > 0 => "good", < 0 => "warn", _ => "info" }, Over(w, war, mine), Target, war.Other(mine));
        Trim(w, mine);
    }

    /// <summary>How a war that is over went for a house: won (1) when it gained more worlds than it lost, or, the worlds even, when
    /// it ended ahead on the score; lost (−1) the other way; neither (0) when both are even.</summary>
    public static int Outcome(War war, string houseId)
    {
        var worlds = Whole(war).Changed.Where(c => c.World).ToList();
        int net = worlds.Count(c => c.ToId == houseId) - worlds.Count(c => c.FromId == houseId);
        return net != 0 ? Math.Sign(net) : Math.Sign(war.Lead(houseId));
    }

    /// <summary>End every standing war that <paramref name="which"/> picks, without terms: the houses did not make peace, something
    /// else ended it (a house is no more, a throne was taken). <paramref name="how"/> is a clause that stands alone.</summary>
    public static void Strike(World w, Func<War, bool> which, string how)
    {
        foreach (var war in w.Wars.Where(which).ToList()) { w.Wars.Remove(war); Finish(w, war, how); }
        FleetSystem.StandDown(w);   // a battle joined between them is not fought (the playtest of 2026-12, B7)
    }

    private static void Trim(World w, string? mine)
    {
        bool Own(War x) => mine != null && x.Involves(mine);
        while (w.PastWars.Count(Own) > KeptOwn) w.PastWars.Remove(w.PastWars.First(Own));
        while (w.PastWars.Count(x => !Own(x)) > KeptOthers) w.PastWars.Remove(w.PastWars.First(x => !Own(x)));
    }

    // ---------------- in words ----------------

    public static string Words(int n) => n switch { 0 => "no", 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", 10 => "ten", 11 => "eleven", 12 => "twelve", _ => n.ToString() };
    public static string Nth(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", 8 => "eighth", 9 => "ninth", 10 => "tenth", 11 => "eleventh", 12 => "twelfth",
        _ => n % 100 is 11 or 12 or 13 ? n + "th" : (n % 10) switch { 1 => n + "st", 2 => n + "nd", 3 => n + "rd", _ => n + "th" } };
    /// <summary>A house's name, or the name it had when the war ended if it is no more.</summary>
    private static string Nm(World w, War war, string id) => w.House(id)?.Name ?? (id == war.HouseA && war.NameA.Length > 0 ? war.NameA : id == war.HouseB && war.NameB.Length > 0 ? war.NameB : id);

    /// <summary>The side a reader stands on: their own house if the war is theirs, else the first of the two.</summary>
    private static string Side(War war, string viewer) => war.Involves(viewer) ? viewer : war.HouseA;

    /// <summary>The whole of a war in one account: its years added together.</summary>
    public static WarYear Whole(War war)
    {
        var t = new WarYear { OpenA = 0, OpenB = 0, CloseA = war.ScoreA, CloseB = war.ScoreB };
        foreach (var y in war.Years)
        {
            t.Battles += y.Battles; t.WonA += y.WonA; t.WonB += y.WonB; t.LostA += y.LostA; t.LostB += y.LostB; t.TakenA += y.TakenA; t.TakenB += y.TakenB;
            t.CreditsA += y.CreditsA; t.CreditsB += y.CreditsB; t.WagesA += y.WagesA; t.WagesB += y.WagesB; t.FuelA += y.FuelA; t.FuelB += y.FuelB; t.Changed.AddRange(y.Changed);
            t.StormsA += y.StormsA; t.StormsB += y.StormsB; t.CarriedA += y.CarriedA; t.CarriedB += y.CarriedB; t.StormLostA += y.StormLostA; t.StormLostB += y.StormLostB; t.Events.AddRange(y.Events);
            foreach (var id in y.ServedA) if (!t.ServedA.Contains(id)) t.ServedA.Add(id);
            foreach (var id in y.ServedB) if (!t.ServedB.Contains(id)) t.ServedB.Add(id);
        }
        return t;
    }

    private static string BattlesSay(World w, War war, WarYear y, string a, bool mine)
    {
        int won = a == war.HouseA ? y.WonA : y.WonB, lost = y.Battles - won; string b = war.Other(a);
        string storms = StormsSay(w, war, y, a, mine);
        if (y.Battles == 0) return storms.Length > 0 ? "no battle was fought, " + storms : "no battle was fought";
        string said = mine ? (y.Battles == 1 ? (won == 1 ? "one battle, and it was won" : "one battle, and it was lost") : $"{Words(y.Battles)} battles, {(won == y.Battles ? "all" : won == 0 ? "none" : Words(won))} won")
            : y.Battles == 1 ? $"one battle, which {Nm(w, war, won == 1 ? a : b)} won" : $"{Words(y.Battles)} battles, {Nm(w, war, a)} winning {(won == 0 ? "none" : Words(won))} and {Nm(w, war, b)} {(lost == 0 ? "none" : Words(lost))}";
        return storms.Length > 0 ? said + "; " + storms : said;
    }

    /// <summary>The storms of the year, in a clause: "a storm of yours, thrown back", "two storms of theirs, one carried".</summary>
    private static string StormsSay(World w, War war, WarYear y, string a, bool mine)
    {
        bool first = a == war.HouseA; int sa = first ? y.StormsA : y.StormsB, sb = first ? y.StormsB : y.StormsA, ca = first ? y.CarriedA : y.CarriedB, cb = first ? y.CarriedB : y.CarriedA;
        string One(int n, int carried, string whose) => n == 1 ? $"a storm {whose}, {(carried == 1 ? "carried" : "thrown back")}" : $"{Words(n)} storms {whose}, {(carried == n ? "all carried" : carried == 0 ? "none carried" : Words(carried) + " carried")}";
        var parts = new List<string>();
        if (sa > 0) parts.Add(One(sa, ca, mine ? "of yours" : "by " + Nm(w, war, a)));
        if (sb > 0) parts.Add(One(sb, cb, mine ? "of theirs" : "by " + Nm(w, war, war.Other(a))));
        return string.Join(" and ", parts);
    }

    /// <summary>The hulls lost, each side's in one count with its parts beside it (round 2, H-01 to H-03): what the battles cost (the hulls
    /// the other's prize crews took among them, never counted among the sunk) and what the storms cost under the walls.</summary>
    private static string HullsSay(World w, War war, WarYear y, string a, bool mine)
    {
        bool first = a == war.HouseA; string b = war.Other(a);
        int la = first ? y.AllLostA : y.AllLostB, lb = first ? y.AllLostB : y.AllLostA;
        int stormA = first ? y.StormLostA : y.StormLostB, stormB = first ? y.StormLostB : y.StormLostA;
        int takenByA = first ? y.TakenA : y.TakenB, takenByB = first ? y.TakenB : y.TakenA;   // hulls each side's prize crews took from the other
        int sunkB = first ? y.SunkB : y.SunkA;
        if (la + lb == 0) return "";
        // the parts of a side's count: under the walls, and taken by the other's prize crews
        string Parts(int storm, int taken, string whose)
        {
            var p = new List<string>();
            if (storm > 0) p.Add($"{storm} under the walls");
            if (taken > 0) p.Add($"{taken} taken by {whose} prize crews");
            return p.Count == 0 ? "" : $" ({string.Join(", ", p)})";
        }
        if (mine)
        {
            string ours = la == 0 ? "You lost no hull" : $"You lost {Counted.Hulls(la)}{Parts(stormA, takenByB, "their")}";
            if (takenByA == 0 && stormB == 0) return ours + (sunkB == 0 ? " and sank none." : $" and sank {sunkB}.");
            var theirs = new List<string>();
            if (sunkB > 0) theirs.Add($"sank {sunkB}");
            if (takenByA > 0) theirs.Add($"took {Counted.Hulls(takenByA)} as {(takenByA == 1 ? "a prize" : "prizes")}");
            string them = theirs.Count > 0 ? $" Of theirs you {string.Join(" and ", theirs)}." : "";
            if (stormB > 0) them += $" Their storms cost them {Counted.Hulls(stormB)} under your walls.";
            return ours + "." + them;
        }
        string an = Nm(w, war, a), bn = Nm(w, war, b);
        return $"{an} lost {(la == 0 ? "no hull" : Counted.Hulls(la))}{Parts(stormA, takenByB, Counted.Whose(bn))} and {bn} {(lb == 0 ? "none" : lb.ToString())}{Parts(stormB, takenByA, Counted.Whose(an))}.";
    }

    /// <summary>Whether a house holds a world now: "the last world it held" is said only of a house that holds none (round 2, H-18).</summary>
    private static bool HoldsNone(World w, string houseId) => !w.HoldingsOf(houseId).Any(h => h.IsPlanet);

    private static string ChangesSay(World w, War war, WarYear y, string a, bool mine)
    {
        var parts = new List<string>();
        foreach (var c in y.Changed)
        {
            string from = Nm(w, war, c.FromId), to = Nm(w, war, c.ToId); bool last = c.Last && HoldsNone(w, c.FromId);
            if (!mine) { parts.Add((c.How == "ceded" ? $"{from} ceded {c.Name} to {to}." : $"{to} took {c.Name} from {from}.") + (c.Seat ? $" It was {Counted.Whose(from)} seat." : "") + (last ? $" It was the last world {from} held." : "")); continue; }
            bool gained = c.ToId == a; string was = ProvinceSystem.PluralName(c.Name) ? "were" : "was";
            parts.Add((c.How == "ceded" ? (gained ? $"{c.Name} {was} ceded to you." : $"{c.Name} {was} ceded to {to}.") : gained ? $"{c.Name} {was} taken." : $"{c.Name} {was} lost.")
                + (c.Seat ? (gained ? $" It was {Counted.Whose(from)} seat." : " It was your seat.") : "")
                + (last ? (gained ? $" It was the last world {from} held." : " It was the last world you held.") : ""));
        }
        return string.Join(" ", parts);
    }

    /// <summary>Who of other houses commanded either side's fleets by service, by name and house.</summary>
    private static string ServedSay(World w, War war, WarYear y, string a, bool mine)
    {
        bool first = a == war.HouseA; var ours = first ? y.ServedA : y.ServedB; var theirs = first ? y.ServedB : y.ServedA; var parts = new List<string>();
        string Names(List<string> ids) => string.Join(" and ", ids.Select(id => w.Char(id) is { } c ? $"{c.Name} of {w.House(c.HouseId)?.Name ?? c.HouseId}" : id));
        if (ours.Count > 0) parts.Add($"{Names(ours)} commanded {(mine ? "your" : Nm(w, war, a) + "'s")} fleets by service.");
        if (theirs.Count > 0) parts.Add($"{Names(theirs)} commanded {Counted.Whose(Nm(w, war, war.Other(a)))} by service.");
        return string.Join(" ", parts);
    }

    private static string CostSay(World w, War war, WarYear y, string a, bool mine)
    {
        bool first = a == war.HouseA; int ca = first ? y.CreditsA : y.CreditsB, fa = first ? y.FuelA : y.FuelB, cb = first ? y.CreditsB : y.CreditsA, fb = first ? y.FuelB : y.FuelA;
        int wa = first ? y.WagesA : y.WagesB, wb = first ? y.WagesB : y.WagesA;
        string One(int c, int f, int wages) => $"{(c > 0 ? Money.Credits(c) : "no credits")} and {(f > 0 ? f.ToString() : "no")} helium-3" + (wages > 0 ? $" ({Money.Show(wages)} of it the wages of free companies)" : "");
        if (mine) return ca + fa == 0 ? "" : $"It cost {One(ca, fa, wa)}{((first ? y.SharedA : y.SharedB) ? ", the keep of your fleets being shared between your wars" : "")}.";
        return ca + fa + cb + fb == 0 ? "" : $"It cost {Nm(w, war, a)} {One(ca, fa, wa)}, and {Nm(w, war, war.Other(a))} {One(cb, fb, wb)}.";
    }

    /// <summary>One year of a war as a paragraph, for the house that reads it (docs/PLAYTHROUGH.md, Hard): "The war with House Oriel,
    /// its third year: two battles, one won. You lost 3 hulls and sank 5. Cinder Gate was taken. The score stands 7 to 2; it was 4
    /// to 2. It cost 1,400 credits and 3 helium-3." A house that is in neither side reads both by name.</summary>
    public static string Say(World w, War war, WarYear y, string viewer, bool named = true)
    {
        bool mine = war.Involves(viewer); string a = Side(war, viewer), b = war.Other(a); bool first = a == war.HouseA;
        bool atEnd = war.Ended > 0 && y.Turn > war.Ended, latest = war.Ended == 0 && y.Turn == Closed(war);
        int n = war.Years.IndexOf(y) + 1;
        string head = named ? (mine ? $"The war with {Nm(w, war, b)}" : $"The war between {Nm(w, war, a)} and {Nm(w, war, b)}") + (atEnd ? ", at its end" : $", its {Nth(Math.Max(1, n))} year")
            : atEnd ? "At its end" : $"Year {y.Year}, its {Nth(Math.Max(1, n))} year";
        var parts = new List<string>();
        if (!atEnd || y.Battles > 0) parts.Add(BattlesSay(w, war, y, a, mine) + ".");
        foreach (var s in new[] { HullsSay(w, war, y, a, mine), ChangesSay(w, war, y, a, mine), ServedSay(w, war, y, a, mine) }) if (s.Length > 0) parts.Add(s);
        int oa = first ? y.OpenA : y.OpenB, ob = first ? y.OpenB : y.OpenA, ca = first ? y.CloseA : y.CloseB, cb = first ? y.CloseB : y.CloseA;
        string whose = mine ? "" : $" ({Nm(w, war, a)} first)";
        parts.Add(oa == ca && ob == cb ? $"The score {(latest ? "stands" : "stood")} {ca} to {cb}{whose}, as it {(latest ? "did" : "had")}." : $"The score {(latest ? "stands" : "stood")} {ca} to {cb}{whose}; it {(latest ? "was" : "had been")} {oa} to {ob}.");
        string cost = CostSay(w, war, y, a, mine); if (cost.Length > 0) parts.Add(cost);
        return head + ": " + string.Join(" ", parts);
    }

    /// <summary>A war that is over, in a paragraph: how it ended and when, and the whole of it added up.</summary>
    public static string Over(World w, War war, string viewer)
    {
        bool mine = war.Involves(viewer); string a = Side(war, viewer), b = war.Other(a); bool first = a == war.HouseA; var t = Whole(war);
        int years = Math.Max(1, war.EndedYear - war.Since);
        string head = (mine ? $"The war with {Nm(w, war, b)} is over" : $"The war between {Nm(w, war, a)} and {Nm(w, war, b)} is over") + $": {(war.Ending.Length > 0 ? war.Ending : "it ended")} in year {war.EndedYear}, {(war.EndedYear <= war.Since ? "the year it began" : "after " + Counted.Years(years))}.";
        var parts = new List<string> { "In all: " + BattlesSay(w, war, t, a, mine) + "." };
        foreach (var s in new[] { HullsSay(w, war, t, a, mine), ChangesSay(w, war, t, a, mine), ServedSay(w, war, t, a, mine) }) if (s.Length > 0) parts.Add(s);
        parts.Add($"The score stood {(first ? war.ScoreA : war.ScoreB)} to {(first ? war.ScoreB : war.ScoreA)}{(mine ? "" : $" ({Nm(w, war, a)} first)")}.");
        string cost = CostSay(w, war, t, a, mine); if (cost.Length > 0) parts.Add(cost.Replace(", the keep of your fleets being shared between your wars", ""));
        return head + " " + string.Join(" ", parts);
    }

    /// <summary>A standing war in a line: since when, and how the score stands.</summary>
    public static string Standing(World w, War war, string viewer)
    {
        bool mine = war.Involves(viewer); string a = Side(war, viewer), b = war.Other(a); bool first = a == war.HouseA;
        return (mine ? $"At war with {Nm(w, war, b)}" : $"{Nm(w, war, a)} and {Nm(w, war, b)} are at war") + $" since year {war.Since}. The score stands {(first ? war.ScoreA : war.ScoreB)} to {(first ? war.ScoreB : war.ScoreA)}{(mine ? "" : $" ({Nm(w, war, a)} first)")}."
            + (war.Why.Length > 0 && mine ? $" Why it was declared: {war.Why}." : "");
    }

    /// <summary>The paragraphs for the year in brief: each standing war of the house whose account closed as this year opened.</summary>
    public static List<(string tone, string text)> Brief(World w, string houseId)
    {
        var list = new List<(string, string)>();
        foreach (var war in w.Wars.Where(x => x.Involves(houseId)))
        {
            var y = war.Years.LastOrDefault(y => y.Turn == w.Turn && y.Turn <= Closed(war)); if (y == null) continue;
            bool first = houseId == war.HouseA; int won = first ? y.WonA : y.WonB, lost = y.Battles - won;
            // a storm of ours thrown back is a loss of the year, one of theirs thrown back a win
            won += (first ? y.CarriedA : y.CarriedB) + (first ? y.StormsB - y.CarriedB : y.StormsA - y.CarriedA);
            lost += (first ? y.StormsA - y.CarriedA : y.StormsB - y.CarriedB) + (first ? y.CarriedB : y.CarriedA);
            bool gained = y.Changed.Any(c => c.ToId == houseId), gave = y.Changed.Any(c => c.FromId == houseId);
            list.Add((gave || lost > won ? "warn" : gained || won > lost ? "good" : "info", Say(w, war, y, houseId)));
        }
        return list;
    }

    /// <summary>A house's wars between houses added up from their ledgers (round 2, H-01): every screen that totals them reads this, the
    /// Wars tab's lede and the Saga's Turning among them, so that no screen counts apart. Hulls lost are all told (sunk and scattered in
    /// battle, taken by the other's prize crews, lost under the walls in storms), with the parts beside them.</summary>
    public sealed record WarTotals(int Wars, int Standing, int WarsWon, int WarsLost, int Battles, int BattlesWon, int Storms, int StormsCarried,
        int Lost, int LostTaken, int LostUnderWalls, int Sank, int Took, int WorldsTaken, int WorldsLost, int Credits, int Fuel)
    {
        public int BattlesLost => Battles - BattlesWon;
        /// <summary>The house's hulls lost in battle that the other's prize crews did not take: sunk or scattered.</summary>
        public int LostSunk => Lost - LostTaken - LostUnderWalls;
    }

    public static WarTotals Totals(World w, string houseId) => Totals(w, houseId, w.Wars.Concat(w.PastWars).Where(x => x.Involves(houseId)).Distinct().ToList());
    /// <summary>One war added up for a house, as its page heads it.</summary>
    public static WarTotals Of(World w, War war, string houseId) => Totals(w, houseId, new List<War> { war });

    private static WarTotals Totals(World w, string houseId, List<War> wars)
    {
        int battles = 0, won = 0, storms = 0, carried = 0, lost = 0, lostTaken = 0, walls = 0, sank = 0, took = 0, worldsIn = 0, worldsOut = 0, credits = 0, fuel = 0;
        foreach (var war in wars)
        {
            var t = Whole(war); bool a = war.HouseA == houseId;
            battles += t.Battles; won += a ? t.WonA : t.WonB; storms += a ? t.StormsA : t.StormsB; carried += a ? t.CarriedA : t.CarriedB;
            lost += a ? t.AllLostA : t.AllLostB; lostTaken += a ? t.TakenB : t.TakenA; walls += a ? t.StormLostA : t.StormLostB;
            sank += a ? t.SunkB : t.SunkA; took += a ? t.TakenA : t.TakenB;
            worldsIn += t.Changed.Count(c => c.World && c.ToId == houseId); worldsOut += t.Changed.Count(c => c.World && c.FromId == houseId);
            credits += a ? t.CreditsA : t.CreditsB; fuel += a ? t.FuelA : t.FuelB;
        }
        var over = wars.Where(x => x.Ended > 0).ToList();
        return new WarTotals(wars.Count, wars.Count - over.Count, over.Count(x => Outcome(x, houseId) > 0), over.Count(x => Outcome(x, houseId) < 0),
            battles, won, storms, carried, lost, lostTaken, walls, sank, took, worldsIn, worldsOut, credits, fuel);
    }

    /// <summary>What a war cost a house against what it had (round 2, H-16: "It was a costly one" only above a share of the house's hulls
    /// or wealth): 1, costly, when it lost a third of the hulls it had as the war was declared (two at least); 2, dear, when it lost fewer
    /// but spent on its fleets a quarter of what it held (the persona round, the war player: "the yards will be busy for years making good
    /// what it cost" of a war that sank none of his); −1, cheap, when it lost a hull at most and spent a tenth of what it held or less; else 0.</summary>
    public static int Toll(World w, War war, string houseId)
    {
        var t = Whole(war); bool a = war.HouseA == houseId;
        int lost = a ? t.AllLostA : t.AllLostB, credits = a ? t.CreditsA : t.CreditsB;
        int had = a ? war.DeclaredHullsA : war.DeclaredHullsB; if (had < 0) had = FleetSystem.StrengthOf(w, houseId) + lost;
        long wealth = Math.Max(1L, (w.House(houseId)?.Treasury.Credits ?? 0) + (long)credits);
        if (lost >= 2 && lost * 3 >= Math.Max(1, had)) return 1;
        if (lost == 0 && credits >= 10 && credits * 4L >= wealth) return 2;   // its lines say that every hull came home
        return lost <= 1 && credits * 10L <= wealth ? -1 : 0;
    }

    /// <summary>The kind of a war's event as the page heads it.</summary>
    public static string KindSays(WarEvent e) => e.Kind switch
    {
        "battle" => "Battle", "storm" => "Storm", "siege" => "Siege laid", "lifted" => "Siege lifted", "fell" => "World taken", "ceded" => "Ceded",
        "seat" => "Seat taken", "bribe" => "Purse", "notmade" => "No storm", _ => e.Kind,
    };

    /// <summary>One event of a war in a line, for the war's page (round 2, H-01): where, what, what each side lost by name (the prizes named
    /// apart from the sunk), what it cost. The score after it is shown beside it by the page.</summary>
    public static string EventSays(World w, War war, WarEvent e, string viewer)
    {
        bool mine = war.Involves(viewer); string a = Side(war, viewer), b = war.Other(a); bool first = a == war.HouseA;
        string Who(string id) => mine ? (id == a ? "you" : Nm(w, war, id)) : Nm(w, war, id);
        string WhoCap(string id) => mine && id == a ? "You" : Nm(w, war, id);
        string Named(List<string> names) => names.Count == 0 ? "" : ": " + SenateSystem.AndList(names.Where(n => n.Length > 0).Select(n => "the " + n).ToList());
        string SideLost(bool sideA)
        {
            int lost = sideA ? e.LostA : e.LostB, sunk = sideA ? e.SunkA : e.SunkB, gone = sideA ? e.ScatteredA : e.ScatteredB, taken = sideA ? e.TakenB : e.TakenA;
            var names = sideA ? e.NamesA : e.NamesB; var prizes = sideA ? e.PrizeNamesA : e.PrizeNamesB; string who = sideA == (a == war.HouseA) ? WhoCap(a) : WhoCap(b);
            if (lost == 0) return $"{who} lost no hull.";
            var parts = new List<string>();
            if (sunk > 0) parts.Add($"{sunk} sunk{Named(names)}");
            if (taken > 0) parts.Add($"{taken} taken as {(taken == 1 ? "a prize" : "prizes")}{Named(prizes)}");
            if (gone > 0) parts.Add($"{gone} scattered");
            return $"{who} lost {Counted.Hulls(lost)} ({string.Join("; ", parts)}).";
        }
        string chance = e.Chance >= 0 ? $" at {e.Chance} in 100" : "";
        switch (e.Kind)
        {
            case "battle":
            {
                string loser = war.Other(e.Winner);
                string res = mine ? (e.Winner == a ? "won" : "lost") : $"won by {Nm(w, war, e.Winner)}";
                if (e.Points == 1) res += mine ? (loser == a ? ", you drawing off" : ", they drawing off") : $", {Nm(w, war, loser)} drawing off";
                return $"Battle at {e.Place}, {Who(e.By)} attacking{chance}: {res}. {SideLost(first)} {SideLost(!first)}";
            }
            case "storm":
            {
                int lost = e.By == war.HouseA ? e.LostA : e.LostB; var names = (e.By == war.HouseA) ? e.NamesA : e.NamesB;
                return $"{WhoCap(e.By)} stormed {e.Place}{chance}: {(e.Carried ? "carried" : "thrown back")}. "
                    + (lost == 0 ? "No hull was lost under the walls." : $"{Counted.Hulls(lost)} lost under the walls{Named(names)}.")
                    + (e.Manpower > 0 ? $" It took {e.Manpower} manpower." : "");
            }
            case "siege": return $"{WhoCap(e.By)} laid siege to {e.Place}." + (e.Note.Length > 0 ? " " + e.Note : "");
            case "lifted": return $"The siege of {e.Place} was lifted." + (e.Note.Length > 0 ? " " + e.Note : "");
            case "fell": return $"{e.Place} fell to {Who(e.By)}{(e.Note.Length > 0 ? $", {e.Note}" : "")}." + (e.Points > 0 ? $" {Counted.Signed(e.Points)} to {Who(e.By)}." : "");
            case "ceded": return $"{e.Place} was ceded to {Who(e.By)} at the peace.";
            case "seat": return $"The seat of {e.Place} on {e.Note} passed to {Who(e.By)}.";
            case "bribe": return $"{WhoCap(e.By)} offered the governor of {e.Place} {Money.Credits(e.Credits)}{chance}: refused." + (e.Note.Length > 0 ? " " + e.Note : "");
            case "notmade": return $"The storm of {e.Place} was not made: {e.Note}";
            default: return e.Note.Length > 0 ? e.Note : e.Place;
        }
    }

    /// <summary>Every war to show on the Military window: the house's own, standing first and then ended, newest first; and the same
    /// for the wars between other houses.</summary>
    public static (List<War> own, List<War> others) History(World w, string houseId)
    {
        var all = w.Wars.OrderByDescending(x => x.Since).Concat(w.PastWars.AsEnumerable().Reverse()).ToList();
        return (all.Where(x => x.Involves(houseId)).ToList(), all.Where(x => !x.Involves(houseId)).ToList());
    }
}
