using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The three orders of the Republic (docs/REPUBLIC.md stage 3): the SENATE (rank, office, standing in the chamber), ARMS (fleets,
/// commands, victories) and COMMERCE (wealth, ventures, companies, a cornered good). A house has a standing in each, reckoned every
/// year from what it actually holds and has done, never granted. Most families are known for one: their calling. A few are great in
/// two; almost none in three.
/// <para>Standing is leverage. A great general or a great banker carries weight in the chamber whatever their rank. A house may sit in
/// the Senate by land, by the bench, by the purse (enrolled by the census) or by the sword. And a house that others depend on — its
/// debtors, its clients, the fleets that burn the fuel it corners, the holders of its companies' shares — has SWAY over how they
/// vote. That is how a new man buys his way to a command nobody would have given him: not with a purchase, with the votes of
/// everyone who owes him.</para>
/// RNG-free.
/// </summary>
public sealed class OrderSystem
{
    public const string Senate = "senate", Arms = "arms", Commerce = "commerce";
    public static readonly string[] All = { Senate, Arms, Commerce };
    public const int NotableAt = 20, GreatAt = 44, DominantAt = 64, CallingMargin = 8, CornerPct = 25, CensusFee = 60, ClientGift = 10, ClientStipend = 1,
        CanvassCredits = 10, CanvassCap = 5, GloryFadeEvery = 8, SwayCap = 4, HullsMost = 40;
    public const string SeatBoughtFlag = "seat_bought", ClientTakenFlag = "client_taken", BecameClientFlag = "became_client", ClientLeftFlag = "client_left", PatronLostFlag = "patron_lost",
        TwoOrdersFlag = "house_of_two_orders", ThreeOrdersFlag = "house_of_three_orders", NewManConsulFlag = "new_man_consul", CornerFlag = "cornered_a_good";
    public static string GreatFlag(string order) => "order_great:" + order;
    public const string IsClientFlag = "is_client", IsPatronFlag = "is_patron", NewNameFlag = "new_name", NoSeatFlag = "no_seat";
    private static readonly string[] TickFlags = { IsClientFlag, IsPatronFlag, NewNameFlag, NoSeatFlag, ClientLeftFlag, PatronLostFlag, TwoOrdersFlag, ThreeOrdersFlag, NewManConsulFlag, CornerFlag, "order_great:senate", "order_great:arms", "order_great:commerce" };
    private static readonly string[] DeedFlags = { SeatBoughtFlag, ClientTakenFlag, BecameClientFlag };

    private readonly Economy? _economy; private readonly FleetSystem? _fleets; private readonly TitleCatalog _titles; private readonly OfficeCatalog _offices; private readonly MarketCatalog _market;
    public OrderSystem(Economy? economy, FleetSystem? fleets, TitleCatalog titles, OfficeCatalog offices, MarketCatalog market) { _economy = economy; _fleets = fleets; _titles = titles; _offices = offices; _market = market; }

    public static string Name(string order) => order switch { Senate => "the Senate", Arms => "Arms", Commerce => "Commerce", _ => order };
    public static string CallingName(string order) => order switch { Senate => "a senatorial house", Arms => "a house of arms", Commerce => "a house of commerce", _ => "a house of no order" };
    public static int Tier(int score) => score >= DominantAt ? 3 : score >= GreatAt ? 2 : score >= NotableAt ? 1 : 0;
    public static int Tier(House h, string order) => Tier(h.Order(order));
    public static string TierName(int tier) => tier switch { 3 => "dominant", 2 => "great", 1 => "notable", _ => "of no account" };
    public static int NextAt(int score) => score >= DominantAt ? 0 : score >= GreatAt ? DominantAt : score >= NotableAt ? GreatAt : NotableAt;
    public static IEnumerable<House> ClientsOf(World w, string houseId) => w.Houses.Values.Where(h => h.PatronId == houseId).OrderBy(h => h.Id, StringComparer.Ordinal);
    private static bool Real(House h) => !World.Outsider(h.Id);
    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }
    private static int Regard(World w, House from, House to)
    {
        var a = Economy.HeadOf(w, from); var b = Economy.HeadOf(w, to);
        return a != null && b != null ? w.GetRelationship(a.Id, b.Id)?.Disposition ?? 0 : 0;
    }
    private static void Warm(World w, House from, House to, int delta)
    {
        var a = Economy.HeadOf(w, from); var b = Economy.HeadOf(w, to); if (a == null || b == null || a.Id == b.Id) return;
        RegardBook.Move(w, a.Id, b.Id, delta, RegardBook.Patron);
    }

    // ---------------------------------------------------------------- measuring

    /// <summary>The standing in words: the figure the last count set, which is what the census, the aims and the chamber read, and,
    /// where it differs, what the house would count now and what that is made of (persona playtest, round 1, C-26).</summary>
    public static string StandingSays(int counted, int now, List<(string what, int points)> parts)
    {
        string made = parts.Count == 0 ? "nothing yet" : string.Join(", ", parts.Select(p => $"{p.what} +{p.points}")) + AtMost(parts);
        return now == counted ? $"Standing {counted} of 100, counted at the end of each year: {made}."
            : $"Standing {counted} of 100, as last counted at the end of the year; it is counted again at this year's end, and as things stand it would be {now}: {made}.";
    }
    /// <summary>What a standing is made of on one line under its meter: the greatest parts by name and the rest summed ("and +11 from 2
    /// more"), so that the figures shown add up to the standing (QA, the Senate window: a standing of 54 over "+24, +10, +9", with "leads a
    /// party +5" and "an old name +6" left out unsaid). The tooltip names every part (<see cref="StandingSays"/>), as the Houses window does.</summary>
    public static string PartsLine(List<(string what, int points)> parts, int named = 3)
    {
        if (parts.Count == 0) return "nothing yet";
        int shown = parts.Count <= named + 1 ? parts.Count : named;   // one left over is named, not summed: "and +5 from 1 more" says no less
        string line = string.Join(", ", parts.Take(shown).Select(p => $"{p.what} +{p.points}"));
        if (shown < parts.Count) line += $", and +{parts.Skip(shown).Sum(p => p.points)} from {parts.Count - shown} more";
        return line + AtMost(parts);
    }
    /// <summary>A standing is a score out of 100: parts that add up to more are said to count no further.</summary>
    private static string AtMost(List<(string what, int points)> parts) => parts.Sum(p => p.points) > 100 ? ", counted at 100 at the most" : "";

    /// <summary>Why the hulls a house's standing in arms counts differ from the hulls every screen counts for it (<see cref="FleetSystem.StrengthOf"/>,
    /// the Houses screen's Hulls), or "" when they agree (round 3: the Admiralty's ships were in one and not the other, unsaid). The Reach's
    /// fleets it holds by office are not its own (under a throne, the throne's are, and are counted); laid-up hulls are its own but out of
    /// commission.</summary>
    public static string ArmsCountSays(World w, House h)
    {
        bool throne = ThroneSystem.Emperor(w)?.Id == h.Id;
        int office = throne ? 0 : w.Fleets.Values.Where(f => f.OwnerId == h.Id && f.Office && !f.LaidUp).Sum(f => f.Strength);
        int laid = w.Fleets.Values.Where(f => f.OwnerId == h.Id && !f.Office && f.LaidUp).Sum(f => f.Strength);
        var said = new List<string>();
        if (office > 0) said.Add($"The {Counted.Hulls(office)} it holds by office {Counted.Are(office)} the Reach's, not its own: the hull count has {(office == 1 ? "it" : "them")}, and its standing in arms counts {(office == 1 ? "it" : "them")} only as a command of the Reach.");
        if (laid > 0) said.Add($"Its {Counted.Hulls(laid)} laid up {Counted.Are(laid)} its own and counted here, though not among the hulls in commission.");
        return string.Join(" ", said);
    }

    /// <summary>A house's standing in an order and what it is made of, largest part first.</summary>
    public (int score, List<(string what, int points)> parts) Measure(World w, House h, string order)
    {
        var parts = new List<(string, int)>(); void Add(string what, int pts) { if (pts > 0) parts.Add((what, pts)); }
        var living = w.LivingCharacters().Where(c => c.HouseId == h.Id).ToList();
        int Best(string track) => living.Where(c => c.CareerTrack == track).Select(c => c.CareerRank).DefaultIfEmpty(0).Max();
        var held = OfficeSystem.HeldBy(w, h.Id).Select(o => _offices.Def(o.OfficeId)).Where(d => d != null).Select(d => d!).ToList();
        switch (order)
        {
            case Senate:
                Add($"the rank of {_titles.NameOf(h.Title, w.Era)}", _titles.RankOf(h.Title) * 6);
                Add("legitimacy", h.Legitimacy / 6);
                Add("influence in the chamber", Math.Min(12, h.SphereInfluence.GetValueOrDefault("senate") * 2));
                Add("offices held", Math.Min(18, held.Where(d => d.Track.Length == 0 || d.Elected).Sum(d => 4 + d.Weight * 2)));
                if (w.Factions.Any(f => f.LeaderHouseId == h.Id)) Add("leads a party", 5);
                Add("magistracies its people have held", LadderSystem.SenateStanding(w, _offices, h));
                Add("a name at the bar", Best("law") * 2);
                if (h.Origin == "old") Add("an old name", 6);
                Add("clients", Math.Min(6, ClientsOf(w, h.Id).Count() * 2));
                break;
            case Arms:
                int hulls = w.Fleets.Values.Where(f => f.OwnerId == h.Id && !f.Office).Sum(f => f.Strength), own = Math.Min(HullsMost, hulls * 4);
                Add($"{Counted.Hulls(hulls)} of its own", own);
                // under a throne the state's fleets are the throne's own command, counted as its hulls are (round 3: "Arms 0, of no account"
                // for the Emperor's house with six hulls, which the great-war clock said overshadowed every other house in arms)
                if (ThroneSystem.Emperor(w)?.Id == h.Id && w.Fleets.Values.Where(f => f.OwnerId == h.Id && f.Office && !f.LaidUp).Sum(f => f.Strength) is > 0 and var crown)
                    Add($"{Counted.Hulls(crown)} of the throne's", Math.Min(HullsMost - own, crown * 4));
                Add("rank in the Navy", Best("military") * 5);
                Add("victories beyond the Reach", Math.Min(10, w.Fleets.Values.Where(f => f.OwnerId == h.Id).Sum(f => f.ExpeditionWins) * 2));
                Add("victories still talked about", Math.Min(24, h.Glory * 4));
                Add("a command of the Reach", Math.Min(12, held.Where(d => d.Track == "military").Sum(d => 8) + (OfficeSystem.HeldBy(w, h.Id).Any(o => w.Fleets.Values.Any(f => f.Office && f.OwnerId == h.Id)) ? 4 : 0)));
                int vets = w.Fleets.Values.Where(f => f.OwnerId == h.Id).Select(f => f.Veterancy).DefaultIfEmpty(0).Max(); Add("veteran crews", Math.Min(8, vets * 2));
                break;
            case Commerce:
                Add($"{Wealth.TierFor(w, h.Id)} among the houses", Wealth.TierIndex(Wealth.TierFor(w, h.Id)) * 5);
                var ventures = w.BusinessesOf(h.Id).ToList(); Add($"{Counted.Ventures(ventures.Count)}", Math.Min(14, ventures.Sum(b => 1 + b.Level)));
                Add("companies it directs", Math.Min(12, w.Companies.Count(c => c.ControllerId == h.Id) * 4));
                Add("paper on the Exchange", Math.Min(10, CompanySystem.PaperOf(w, h.Id) / 30));
                Add("houses in its debt", Math.Min(9, w.Houses.Values.Count(o => o.Debt > 0 && o.LenderId == h.Id && o.Id != h.Id) * 3));
                foreach (var g in h.Corners) Add($"making a quarter of the Reach's {Resource.Label(g)}", 8);
                Add("rank in the Administration", Best("stewardship") * 2);
                Add("the Reach's purse", held.Where(d => d.Track == "stewardship").Sum(d => 8));
                break;
        }
        parts.Sort((a, b) => b.Item2.CompareTo(a.Item2));
        return (Math.Min(100, parts.Sum(x => x.Item2)), parts);
    }

    /// <summary>Which houses bring up a quarter or more (<see cref="CornerPct"/>) of the Reach's production of a strategic good. This
    /// is the maker's share, marked on <see cref="House.Corners"/>; a corner in the market, held in store, is <see cref="CornerSystem"/>'s.</summary>
    private void Corner(World w, List<House> houses)
    {
        foreach (var h in houses) h.Corners.Clear();
        if (_economy == null) return;
        var made = houses.ToDictionary(h => h.Id, h => _economy.Compute(w, h.Id, _fleets));
        foreach (var good in _market.Goods.Where(g => Resource.IsStrategic(g.Id)).Select(g => g.Id))
        {
            var by = houses.ToDictionary(h => h.Id, h => made[h.Id].Lines.Where(l => l.Kind != HouseTradeSystem.LedgerKind).Sum(l => Math.Max(0, l.Delta.Get(good)))); int total = by.Values.Sum(); if (total < 6) continue;
            foreach (var h in houses) if (by[h.Id] * 100 >= total * CornerPct) h.Corners.Add(good);
        }
    }

    // ---------------------------------------------------------------- the yearly reckoning

    public void Tick(World w)
    {
        var houses = w.Houses.Values.Where(Real).OrderBy(h => h.Id, StringComparer.Ordinal).ToList(); var mine = w.Protagonist?.HouseId;
        foreach (var f in TickFlags) w.WorldFlags.Remove(f);
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        foreach (var h in houses)
        {
            if (h.Origin.Length == 0) h.Origin = _titles.RankOf(h.Title) >= 2 ? "old" : "new";
            if (w.Turn > 0 && w.Turn % GloryFadeEvery == 0 && h.Glory > 0) h.Glory--;
        }
        var before = houses.ToDictionary(h => h.Id, h => h.Corners.Count);
        Corner(w, houses);
        // patronage: a client who has outgrown the patron, gone to war with them, or whose patron is no more, is a client no longer
        foreach (var c in houses.Where(h => h.PatronId.Length > 0).ToList())
        {
            var patron = w.House(c.PatronId);
            bool ends = patron == null || w.AtWar(c.Id, c.PatronId) || c.Wealth > patron.Wealth || patron.Treasury.Credits < -20;
            if (!ends) continue;
            if (c.Id == mine) w.WorldFlags.Add(PatronLostFlag); else if (c.PatronId == mine) w.WorldFlags.Add(ClientLeftFlag);
            w.Log(patron == null ? $"{c.Name} has no patron now." : $"{c.Name} is no longer the client of {patron.Name}.");
            c.PatronId = "";
        }
        foreach (var h in houses)
        {
            int greatWas = All.Count(o => Tier(h, o) >= 2);
            foreach (var o in All)
            {
                int was = Tier(h, o); int now = Measure(w, h, o).score; h.Orders[o] = now;
                if (h.Id == mine && was < 2 && Tier(now) >= 2 && w.Turn > 1) w.WorldFlags.Add(GreatFlag(o));
            }
            string top = All.OrderByDescending(o => h.Order(o)).ThenBy(o => o == h.Calling ? 0 : 1).ThenBy(o => Array.IndexOf(All, o)).First();
            if (h.Calling.Length == 0 || (top != h.Calling && h.Order(top) >= h.Order(h.Calling) + CallingMargin)) h.Calling = h.Order(top) > 0 ? top : h.Calling;
            int great = All.Count(o => Tier(h, o) >= 2);
            if (h.Id == mine && great > greatWas && w.Turn > 1) { if (great == 2) w.WorldFlags.Add(TwoOrdersFlag); else if (great >= 3) w.WorldFlags.Add(ThreeOrdersFlag); }
            if (h.Id == mine && h.Corners.Count > before.GetValueOrDefault(h.Id) && w.Turn > 1) w.WorldFlags.Add(CornerFlag);
            // a new man in the consul's chair: the first of his name
            if (h.Origin == "new" && !w.WorldFlags.Contains("first_consul:" + h.Id) && OfficeSystem.HeldBy(w, h.Id).Any(o => _offices.Def(o.OfficeId)?.Elected == true))
            {
                w.WorldFlags.Add("first_consul:" + h.Id); LegitimacyBook.Move(w, h, 5, LegitimacyBook.Offices, "The first of the name to be consul"); if (h.Id == mine) w.WorldFlags.Add(NewManConsulFlag);
                w.Log($"{h.Name} holds a consul's chair: the first of that name to do so. The old families take note.");
            }
        }
        // where the player's own house stands, for content to read
        if (mine != null && w.House(mine) is { } me)
        {
            if (me.PatronId.Length > 0) w.WorldFlags.Add(IsClientFlag);
            if (ClientsOf(w, me.Id).Any()) w.WorldFlags.Add(IsPatronFlag);
            if (me.Origin == "new") w.WorldFlags.Add(NewNameFlag);
            if (!w.IsImperium && Door(w, me, _titles, SenateSystem.ProposerTitleRank, SenateSystem.ProposerLawRank) == null) w.WorldFlags.Add(NoSeatFlag);
        }
    }

    // ---------------------------------------------------------------- sway: who votes as you wish, and why

    /// <summary>How far <paramref name="voter"/> leans toward what <paramref name="target"/> wants because it depends on that house.</summary>
    public static (int lean, List<string> why) Sway(World w, House voter, House target)
    {
        var why = new List<string>(); int lean = 0; if (voter.Id == target.Id) return (0, why);
        if (w.AtWar(voter.Id, target.Id)) return (0, why);   // a house at war leans no way of its enemy's, whatever it owes it, as a province held under it does not (persona playtest E10)
        if (voter.PatronId == target.Id) { lean += 3; why.Add("its client"); }
        if (target.PatronId == voter.Id) { lean += 2; why.Add("its patron"); }
        if (voter.PatronId.Length > 0 && voter.PatronId == target.PatronId) { lean += 1; why.Add("a fellow client"); }
        if (voter.Debt > 0 && voter.LenderId == target.Id || DealingsSystem.LoanBetween(w, target.Id, voter.Id) != null) { lean += 2; why.Add("in its debt"); }
        if (ProvinceSystem.LeanUnder(w, voter.Id, target.Id) is > 0 and var under) { lean += under; why.Add(ProvinceSystem.HeldUnderSays(w, voter.Id, target.Id)); }   // (docs/PROVINCES.md), naming the province (persona playtest E11)
        if (target.Corners.Contains(Resource.Helium3) && !voter.Corners.Contains(Resource.Helium3) && w.Fleets.Values.Any(f => f.OwnerId == voter.Id)) { lean += 1; why.Add("its fleets burn that house's fuel"); }
        // a fleet that loads torpedoes arms from isotopes (FleetSystem: a battle burns one), so a house that makes a quarter of the Reach's
        // has those fleets' owners depending on it too (content/text/orders.json, the_corner: "every fleet that burns it or arms from it")
        if (target.Corners.Contains(Resource.Isotopes) && !voter.Corners.Contains(Resource.Isotopes) && w.Fleets.Values.Any(f => f.OwnerId == voter.Id && f.Loadout == "torpedoes")) { lean += 1; why.Add("its fleets arm from that house's isotopes"); }
        if (w.Companies.Any(c => c.ControllerId == target.Id && c.HeldBy(voter.Id) * 10 >= c.Shares)) { lean += 1; why.Add("holds its companies' shares"); }
        return (Math.Min(SwayCap, lean), why);
    }

    /// <summary>The patronage part of <see cref="Sway"/> alone: three for a client of <paramref name="target"/>, two for its patron, one
    /// for a fellow client, with the tie in words. What leans a house the way the player votes on any division (SenateSystem.YourWay).</summary>
    public static int Patronage(House voter, House target, out string tie)
    {
        tie = ""; if (voter.Id == target.Id) return 0;
        if (voter.PatronId == target.Id) { tie = "it is your client"; return 3; }
        if (target.PatronId == voter.Id) { tie = "it is your patron"; return 2; }
        if (voter.PatronId.Length > 0 && voter.PatronId == target.PatronId) { tie = "it is a fellow client of your patron"; return 1; }
        return 0;
    }

    /// <summary>A house swayed, in a line: what pulls it the target's way in a vote, and what its head thinks of the target's when that pulls
    /// against it, so the two are never read as one (the playtest of 2026-12, W2: "+2 House Oriel" from a head at −40).</summary>
    public static string SwaySays(World w, House voter, House target, int lean, IEnumerable<string> why)
    {
        int regard = Opinion.OfHouse(w, voter, target);
        return $"{voter.Name}: +{lean} ({string.Join(", ", why)})" + (regard < 0 ? $", though its head thinks {Counted.Figure(regard)} of you" : "");
    }

    /// <summary>Every house that leans the way this one wants, strongest first.</summary>
    public static List<(House house, int lean, List<string> why)> Swayed(World w, House target) =>
        w.Houses.Values.Where(h => Real(h) && h.Id != target.Id).Select(h => { var s = Sway(w, h, target); return (house: h, s.lean, s.why); }).Where(x => x.lean > 0)
            .OrderByDescending(x => x.lean).ThenBy(x => x.house.Id, StringComparer.Ordinal).ToList();

    /// <summary>What a great general or a great banker adds to a house's voice in the chamber, and what its clients add.</summary>
    public static int WeightOf(World w, House h) => Tier(h, Arms) + Tier(h, Commerce) + Math.Min(2, ClientsOf(w, h.Id).Count() / 2);

    /// <summary>The door by which the house sits in the Senate: land, the bench, the purse, the sword; or none.</summary>
    public static string? Door(World w, House h, TitleCatalog titles, int titleRank, int lawRank)
    {
        if (titles.RankOf(h.Title) >= titleRank) return "land";
        if (Economy.HeadOf(w, h) is { CareerTrack: "law" } head && head.CareerRank >= lawRank) return "the bench";
        if (h.Enrolled) return "the purse";
        return Tier(h, Arms) >= 2 ? "the sword" : null;
    }

    /// <summary>Whether a house sits in the Senate at all (docs/UPSTART.md, "No seat"): under a throne every house is of the court;
    /// in the Republic it has come in by one of the four doors. A house that has not still votes with the assembly, and that is all:
    /// it is given no senator's year, owes no attendance, and has no place on a committee.</summary>
    public static bool Seated(World w, House h) => w.IsImperium || Door(w, h) != null;
    /// <summary>The door by the game's own figures, for the systems that have no title catalog to hand.</summary>
    public static string? Door(World w, House h)
    {
        if (Title.RankOf(h.Title) >= SenateSystem.ProposerTitleRank) return "land";
        if (Economy.HeadOf(w, h) is { CareerTrack: "law" } head && head.CareerRank >= SenateSystem.ProposerLawRank) return "the bench";
        if (h.Enrolled) return "the purse";
        return Tier(h, Arms) >= 2 ? "the sword" : null;
    }

    // ---------------------------------------------------------------- the purse: a seat by the census

    public string? EnrollRefusal(World w, House h, bool seated)
    {
        if (w.IsImperium) return "the throne, not the census, seats a house now";
        if (h.Enrolled || seated) return "the house sits in the Senate already";
        if (Tier(h, Commerce) < 1)
        {
            int now = Measure(w, h, Commerce).score;   // the same two figures the Orders tab shows (C-26)
            return $"the census enrols only a house notable in commerce: that is a standing of {NotableAt}, and the house has {h.Order(Commerce)}"
                + (now != h.Order(Commerce) ? $" as last counted ({now} at this year's count, as things stand)" : "");
        }
        return h.Treasury.Credits >= CensusFee ? null : $"the census asks {Money.Credits(CensusFee)}";
    }
    public void Enroll(World w, House h)
    {
        h.Treasury.Credits -= CensusFee; var chair = RegionSystem.CapitalHolder(w); if (chair != null && chair.Id != h.Id) chair.Treasury.Credits += CensusFee;
        h.Enrolled = true; LegitimacyBook.Move(w, h, 3, LegitimacyBook.Senate, "Enrolled in the Senate by the census");
        if (h.Id == w.Protagonist?.HouseId) Mark(w, SeatBoughtFlag);
        w.Log($"{h.Name} is enrolled in the Senate by the census: a seat held by the purse. The old families say what they always say.");
    }

    // ---------------------------------------------------------------- patrons and clients

    public static int ClientCap(House patron) => 1 + Tier(patron, Commerce) + Tier(patron, Senate);
    public static int ClientCost(House client) => Math.Max(0, client.Debt) + ClientGift;

    /// <summary>A house that could be taken as a client, in a line under its name: what it owes (the gift is the same for every house and
    /// is said once, above the list), its seats, and what its head thinks of the house that would take it (round 4, veteran R1: six rows of
    /// "its debts and a gift come to 1,000 credits", every one the same). <paramref name="seats"/> is the house's weight in the Senate.</summary>
    public static string CouldBeClient(World w, House patron, House client, int seats)
    {
        string owes = client.Debt > 0 ? $"Owes {Money.Credits(client.Debt)}: with the gift, {Money.Credits(ClientCost(client))} takes it." : "Owes nothing.";
        int regard = Regard(w, client, patron);
        string head = Economy.HeadOf(w, client) is { } h ? $" {h.Name} {Presentation.Regard.Thinks(regard)} ({Presentation.Regard.Signed(regard)})." : "";
        return $"{owes} {Counted.Of(seats, "seat")} in the Senate.{head}";
    }

    public string? TakeClientRefusal(World w, House patron, House? client)
    {
        if (client == null || !Real(client) || client.Id == patron.Id) return "no such house";
        if (client.PatronId == patron.Id) return "already your client";
        if (client.PatronId.Length > 0) return $"already the client of {w.House(client.PatronId)?.Name}";
        if (patron.PatronId.Length > 0) return "a client takes no clients";
        if (w.AtWar(patron.Id, client.Id)) return "you are at war with it";
        if (ClientsOf(w, patron.Id).Count() >= ClientCap(patron)) return $"the house can keep {Counted.Clients(ClientCap(patron))} at its standing";
        if (patron.Wealth < client.Wealth * 2 || patron.Wealth < 60) return "a patron must be twice as rich as the client";
        if (ClientsOf(w, client.Id).Any()) return "it is a patron itself";
        bool needy = client.Debt > 0 || client.Treasury.Credits < 20 || Wealth.TierIndex(Wealth.TierFor(w, client.Id)) <= 1 || !w.HoldingsOf(client.Id).Any(x => x.IsPlanet);
        if (!needy) return "it has no need of a patron";
        if (Regard(w, client, patron) <= -30) return "its head would not take your coin";
        return patron.Treasury.Credits >= ClientCost(client) ? null : $"needs {Money.Credits(ClientCost(client))}: its debts and a gift";
    }

    /// <summary>The patron pays the client's debts and a gift; the client is the patron's from now on: its votes, its gratitude.</summary>
    public void TakeClient(World w, House patron, House client)
    {
        int cost = ClientCost(client); patron.Treasury.Credits -= cost;
        if (client.Debt > 0) { if (w.House(client.LenderId) is { } lender && lender.Id != patron.Id) lender.Treasury.Credits += client.Debt; client.Debt = 0; client.LenderId = ""; }
        client.Treasury.Credits += ClientGift; client.PatronId = patron.Id; Warm(w, client, patron, 25);
        var mine = w.Protagonist?.HouseId; if (patron.Id == mine) Mark(w, ClientTakenFlag); else if (client.Id == mine) Mark(w, BecameClientFlag);
        w.Log($"{client.Name} becomes the client of {patron.Name}, which has paid its debts.");
    }

    public string? SeekPatronRefusal(World w, House client, House? patron)
    {
        if (patron == null || !Real(patron) || patron.Id == client.Id) return "no such house";
        if (client.PatronId.Length > 0) return "the house has a patron already";
        if (ClientsOf(w, client.Id).Any()) return "a patron does not seek one";
        if (patron.PatronId.Length > 0) return "it is a client itself";
        if (w.AtWar(patron.Id, client.Id)) return "you are at war with it";
        if (patron.Wealth < client.Wealth * 2 || patron.Wealth < 60) return "it is not rich enough to be your patron";
        if (ClientsOf(w, patron.Id).Count() >= ClientCap(patron)) return "it keeps as many clients as it can";
        return Regard(w, patron, client) >= 10 ? null : "its head does not think well enough of you";
    }
    public void SeekPatron(World w, House client, House patron)
    {
        client.PatronId = patron.Id; Warm(w, patron, client, 10); Warm(w, client, patron, 10);
        if (client.Id == w.Protagonist?.HouseId) Mark(w, BecameClientFlag);
        w.Log($"{client.Name} puts itself under the protection of {patron.Name}.");
    }

    /// <summary>The tie is cut. Whoever cut it is not forgiven quickly.</summary>
    public void Part(World w, House client, bool byClient)
    {
        var patron = w.House(client.PatronId); client.PatronId = ""; if (patron == null) return;
        if (byClient) Warm(w, patron, client, -30); else Warm(w, client, patron, -20);
        w.Log(byClient ? $"{client.Name} leaves the protection of {patron.Name}." : $"{patron.Name} turns {client.Name} away.");
    }

    // ---------------------------------------------------------------- canvassing: coin behind a candidate

    public static string CanvassKey(string nomineeId) => "canvass:" + nomineeId;
    public static string CanvassedKey(string houseId) => "canvassed:" + houseId;
    public string? CanvassRefusal(World w, House h, string nomineeId, IEnumerable<string> nominees)
    {
        if (w.IsImperium) return "there are no elections under the throne";
        if (!nominees.Contains(nomineeId)) return "not a nominee";
        if (w.Counter(CanvassedKey(h.Id)) >= CanvassCap) return $"the house has canvassed all it decently can this election ({CanvassCap})";
        return h.Treasury.Credits >= CanvassCredits ? null : $"needs {Money.Credits(CanvassCredits)}";
    }
    /// <summary>Largesse in the candidate's name: games, grain, debts forgiven. A vote's weight at the next election.</summary>
    public void Canvass(World w, House h, string nomineeId)
    {
        h.Treasury.Credits -= CanvassCredits; w.WorldCounters[CanvassKey(nomineeId)] = w.Counter(CanvassKey(nomineeId)) + 1; w.WorldCounters[CanvassedKey(h.Id)] = w.Counter(CanvassedKey(h.Id)) + 1;
        if (nomineeId != h.Id && w.House(nomineeId) is { } n) Warm(w, n, h, 5);
        if (SenateActs.CoinCanvassRecorded(w)) LadderSystem.BoughtConsulVotes(w, h, nomineeId);   // the strict law writes it down as votes bought (D-12)
        w.Log(nomineeId == h.Id ? $"{h.Name} spends {Money.Credits(CanvassCredits)} on the voters in its own name." : $"{h.Name} spends {Money.Credits(CanvassCredits)} on the voters in the name of {w.House(nomineeId)?.Name}.");
    }
    public static void SweepCanvass(World w) { foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("canvass:") || k.StartsWith("canvassed:")).ToList()) w.WorldCounters.Remove(k); }
}
