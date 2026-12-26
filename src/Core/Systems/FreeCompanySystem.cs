using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Free companies (docs/MILITARY.md, "Free companies"; the wish of 2026-12: "fleets to hire for one's own war"). A few companies of the
/// Reach wait at their harbours (content/fleets/companies.json). A house at war may hire one: it pays the first year at once and then
/// each year, and the company sails as a fleet of the house, at its orders and in its battles, under its own captain. It keeps and
/// fuels itself. Its losses are its own: each hull lost adds <see cref="ScarCredits"/> to its price, and it rebuilds at its harbour a
/// hull a year. It leaves at the peace with the enemies it was hired against, the moment it is made, or the year its pay is not found (and
/// will not serve that house again). At peace a house may hire one for a term of years, at half as much again, to guard a system it names
/// (<see cref="HireToGuard"/>): it sails there, holds it, and leaves when the term ends. A greedy company goes
/// to a house that bids a quarter more, a fickle one for a tenth more; a steady one never changes sides. Another house hires by a simple
/// rule (<see cref="HireForOthers"/>). RNG-free.
/// </summary>
public static class FreeCompanySystem
{
    /// <summary>Credits a year added to a company's price for each hull it has lost in its employers' wars.</summary>
    public const int ScarCredits = 1;
    /// <summary>A scar fades every this many years the company is not hired.</summary>
    public const int ScarFadeYears = 4;
    /// <summary>What a bid must exceed the pay a company has by, of a hundred, for it to change sides: greedy and fickle.</summary>
    public const int GreedyPct = 25, FicklePct = 10;
    /// <summary>Another house hires only with this many years of the price in its treasury, and lets its company go before a year's
    /// pay would leave it with less than <see cref="OthersKeepYears"/> years of it (measured with `praetoria balance`: at three years'
    /// cover and no letting go, the houses' mean wealth at year 60 fell by a fifth to a half on two seeds of three).</summary>
    public const int OthersCoverYears = 5, OthersKeepYears = 2;
    /// <summary>A company's crews come to their employer this ready, and this veteran.</summary>
    public const int ReadinessOnHire = 90, VeterancyOnHire = 1;
    public const string FleetPrefix = "fc_";
    /// <summary>What a company asks a year to guard a system at peace, of a hundred of its war price, and the terms a house may hire it for.</summary>
    public const int PeacePct = 150, TermLeast = 1, TermMost = 5;

    public static string FleetIdOf(string companyId) => FleetPrefix + companyId;
    /// <summary>Why a company's name, captain and hulls are not the employer's to change.</summary>
    public const string KeepsItsOwn = "a free company keeps its own name, captain and hulls: it serves for its pay, and they are not yours to change";

    /// <summary>Every company whose harbour is on this map has its state (a new game, or a save from before there were companies).</summary>
    public static void Ensure(World w, FreeCompanyCatalog cat)
    {
        if (w.Galaxy == null) return;
        foreach (var d in cat.Defs)
        {
            if (!w.FreeCompanies.ContainsKey(d.Id) && w.Galaxy.System(d.Harbour) != null)
                w.FreeCompanies[d.Id] = new FreeCompany { Id = d.Id, Ships = d.Ships.ToDictionary(k => k.Key, k => k.Value), HullsKnown = d.Hulls };
            if (w.FreeCompanies.TryGetValue(d.Id, out var c)) { c.Name = d.Name; c.CaptainFactor = CaptainFactor(d); c.Captain = CaptainSays(d); c.Harbour = d.Harbour; c.CaptainName = d.Captain; c.CaptainSex = d.Sex; c.CaptainTactics = d.Tactics; }
        }
    }

    public static IEnumerable<(FreeCompanyDef Def, FreeCompany State)> All(World w, FreeCompanyCatalog cat) =>
        cat.Defs.Where(d => w.FreeCompanies.ContainsKey(d.Id)).Select(d => (d, w.FreeCompanies[d.Id]));

    public static FreeCompanyDef? DefOf(FreeCompanyCatalog cat, Fleet f) => f.Company.Length > 0 ? cat.Def(f.Company) : null;

    /// <summary>The company's fleet while it is hired.</summary>
    public static Fleet? FleetOf(World w, FreeCompany c) => c.HiredBy.Length > 0 && w.Fleets.TryGetValue(c.FleetId, out var f) ? f : null;

    /// <summary>Its hulls now: in its fleet while hired, at its harbour while it waits.</summary>
    public static int Hulls(World w, FreeCompany c) => FleetOf(w, c)?.Strength ?? c.Ships.Values.Sum();

    /// <summary>What it asks a year: its price for the hulls it has now, up to its full strength (rounded up; a prize given to it is its
    /// own and costs nothing more, round 3, the war gamer's 9), and <see cref="ScarCredits"/> for every hull it has lost in its employers'
    /// wars. Its pay is set at this when it is hired, and stays so while it serves.</summary>
    public static int Price(FreeCompanyDef d, FreeCompany c, int hulls) => (d.Price * Math.Min(hulls, Math.Max(1, d.Hulls)) + d.Hulls - 1) / Math.Max(1, d.Hulls) + c.Scars * ScarCredits;
    /// <summary>What a hull of its full strength is worth of its price, rounded up.</summary>
    public static int PerHull(FreeCompanyDef d) => (d.Price + Math.Max(1, d.Hulls) - 1) / Math.Max(1, d.Hulls);
    public static int Price(World w, FreeCompanyDef d, FreeCompany c) => Price(d, c, Hulls(w, c));

    /// <summary>"900 a year: 900 for its 4 hulls, and 200 more for the 2 hulls it has lost in other houses' wars."</summary>
    public static string PriceSays(World w, FreeCompanyDef d, FreeCompany c)
    {
        int hulls = Hulls(w, c), whole = Price(d, c, hulls) - c.Scars * ScarCredits;
        // more hulls than its own (prizes handed to it) are not "5 of its 3", and cost nothing more (round 3)
        string of = hulls == d.Hulls ? $"{Money.Show(whole)} for its {Counted.Hulls(hulls)}"
            : hulls > d.Hulls ? $"{Money.Show(whole)} for its full strength of {Counted.Hulls(d.Hulls)}, and nothing for the {Counted.Of(hulls - d.Hulls, "prize")} it was given"
            : $"{Money.Show(whole)} for the {Counted.Hulls(hulls)} left of its {d.Hulls} ({Money.Show(d.Price)} at full strength)";
        return $"{Money.Show(Price(d, c, hulls))} a year: {of}" + (c.Scars > 0 ? $", and {Money.Show(c.Scars * ScarCredits)} more for the {Counted.Hulls(c.Scars)} it has lost in its employers' wars" : "") + ".";
    }

    /// <summary>What a house must bid a year to take the company from its employer, or null when it will not change sides.</summary>
    public static int? OutbidPrice(FreeCompanyDef d, FreeCompany c) => d.Temper switch
    {
        "greedy" => c.Pay * (100 + GreedyPct) / 100 + 1,
        "fickle" => c.Pay * (100 + FicklePct) / 100 + 1,
        _ => null
    };

    public static string TemperSays(FreeCompanyDef d) => d.Temper switch
    {
        "greedy" => $"Greedy: it goes over to a house that bids a quarter more than its pay.",
        "fickle" => $"Fickle: it goes over to a house that bids a tenth more than its pay.",
        _ => "Steady: it never changes sides while it is paid."
    };

    /// <summary>The captain with the skill: "Captain Hesper Tolland (tactics 5, gunnery 3, leadership 3)".</summary>
    public static string CaptainSays(FreeCompanyDef d) => $"Captain {d.Captain} (tactics {d.Tactics}, gunnery {d.Gunnery}, leadership {d.Leadership})";

    /// <summary>What the company's captain is worth to the fleet in battle, by the admiral's reckoning (<see cref="FleetSystem.CommandFactor"/>).</summary>
    public static double CaptainFactor(FreeCompanyDef d) => Math.Clamp(1.0 + d.Tactics * 0.05 + d.Gunnery * 0.03 + d.Leadership * 0.02, 0.6, 2.0);

    /// <summary>The terms, said before it is hired: what it costs and what it does.</summary>
    public static string Terms(World w, FreeCompanyDef d, FreeCompany c) =>
        $"Paid a year at a time: the first year when it is hired, which carries it through the turn of this year, and the next at the turn after that. It sails under your colours and orders and fights your battles; it keeps and fuels itself. "
        + $"Its pay is set when it is hired and stays so while it serves: {Money.Show(d.Price)} a year at its full strength of {Counted.Hulls(d.Hulls)}, a hull's share of that less for each hull it lacks, and {Money.Show(ScarCredits)} more for each hull it has lost in its employers' wars. "
        + $"A hull it loses comes off its price the next time it is hired, and {Money.Show(ScarCredits)} goes on it for the loss. It leaves at the peace {AgainstSays(w)}, the moment it is made, and may be hired again for another war. If a year's pay is not found it leaves at once, and will never serve your house again. {TemperSays(d)}";

    /// <summary>The war it would be hired for, in words: "with House Meridian".</summary>
    private static string AgainstSays(World w)
    {
        if (w.Protagonist?.HouseId is not { } mine) return "of the war it is hired for";
        var foes = HiredAgainst(w, mine).Select(e => w.House(e)?.Name ?? w.Nations.FirstOrDefault(n => n.HouseId == e)?.Id ?? e).ToList();
        return foes.Count == 0 ? "of the war it is hired for" : "with " + SenateSystem.AndList(foes);
    }

    /// <summary>Will the company's pay be charged as this year turns (round 2, I-03: "I paid them and they left unpaid at once")? The hire
    /// pays the first year, which carries it through the turn of the year it was hired in; then a year's pay at each turn after, while it
    /// serves. Not for a term of guard that ends at that turn, nor a company abroad with its employer. The forecast (HouseAccounts.Keeps),
    /// the check as the year ends (YearEndCheck) and the charge (<see cref="Tick"/>) all read this.</summary>
    public static bool PayDue(World w, FreeCompany c) =>
        c.HiredBy.Length > 0 && c.Pay > 0 && w.Turn > c.Since && (c.Term == 0 || w.Turn + 1 < c.Term) && FleetOf(w, c) is { IsAway: false };

    /// <summary>The terms of a hire at peace: the price, the term, where it guards and what it does there.</summary>
    public static string GuardTerms(World w, FreeCompanyDef d, FreeCompany c, int years, string systemId) =>
        $"At peace it asks half as much again as in a war: {Money.Credits(GuardPrice(w, d, c))} a year, for {Counted.Years(years)}, the first year when it is hired and the next at the turn after that. "
        + $"It sails from {Harbour(w, d)} to {w.Galaxy?.System(systemId)?.Name ?? systemId} and holds it: a raider or an enemy that comes into it is stopped there and must fight. "
        + $"It keeps and fuels itself, and leaves when the term ends, or the year its pay is not found. {TemperSays(d)}";

    /// <summary>What a year of the company costs to guard a system at peace: half as much again as its price.</summary>
    public static int GuardPrice(World w, FreeCompanyDef d, FreeCompany c) => (Price(w, d, c) * PeacePct + 99) / 100;

    /// <summary>Why the house of <paramref name="actor"/> cannot hire the company now, or null.</summary>
    public static string? HireRefusal(World w, FreeCompanyCatalog cat, Character? actor, string companyId)
    {
        if (actor?.Alive != true) return "no one to give the order";
        var house = w.House(actor.HouseId); if (house == null || !w.OfTheReach(house.Id)) return "no house of the Reach to hire it";
        var d = cat.Def(companyId); if (d == null || !w.FreeCompanies.TryGetValue(companyId, out var c)) return "no such company";
        return Refusal(w, d, c, house);
    }

    /// <summary>Why the house of <paramref name="actor"/> cannot hire the company to guard a system at peace, or null.</summary>
    public static string? GuardRefusal(World w, FreeCompanyCatalog cat, Character? actor, string companyId, int years, string systemId)
    {
        if (actor?.Alive != true) return "no one to give the order";
        var house = w.House(actor.HouseId); if (house == null || !w.OfTheReach(house.Id)) return "no house of the Reach to hire it";
        var d = cat.Def(companyId); if (d == null || !w.FreeCompanies.TryGetValue(companyId, out var c)) return "no such company";
        if (SenateActs.CompaniesForbidden(w, house.Id)) return $"{SenateActs.LawName(w, SenateActs.CompanyBan)} forbids hired companies while it stands";
        if (w.EnemiesOf(house.Id).Any()) return "your house is at war: hire it for the war";
        if (c.HiredBy == house.Id) return "it serves your house already";
        if (c.HiredBy.Length > 0) return $"it serves {w.House(c.HiredBy)?.Name ?? c.HiredBy}";
        if (c.Spurned == house.Id) return "your house left it unpaid once, and it will not serve your house again";
        if (years < TermLeast || years > TermMost) return $"a term of {TermLeast} to {TermMost} years";
        if (w.Galaxy?.System(systemId) == null) return "choose the system it is to guard";
        if (!w.Holdings.Values.Any(h => h.OwnerId == house.Id && h.SystemId.Length > 0 && (h.SystemId == systemId || w.Galaxy.Hops(h.SystemId, systemId) is > 0 and <= 2))) return "it guards a system of your house's, or one within two lanes of it";
        if (Hulls(w, c) == 0) return $"it has no hulls left: it is rebuilding at {Harbour(w, d)}";
        int cost = GuardPrice(w, d, c);
        return house.Treasury.Credits >= cost ? null : $"the first year is {Money.Credits(cost)}, and the house has {Money.Held(house.Treasury)}";
    }

    private static string? Refusal(World w, FreeCompanyDef d, FreeCompany c, House house)
    {
        if (SenateActs.CompaniesForbidden(w, house.Id)) return $"{SenateActs.LawName(w, SenateActs.CompanyBan)} forbids hired companies while it stands";
        if (c.HiredBy == house.Id) return "it serves your house already";
        if (c.Spurned == house.Id) return "your house left it unpaid once, and it will not serve your house again";
        if (!w.EnemiesOf(house.Id).Any()) return "your house is at war with no one: at peace a company is hired for a term, to guard a system";
        int hulls = Hulls(w, c); if (hulls == 0) return $"it has no hulls left: it is rebuilding at {Harbour(w, d)}";
        int cost = CostFor(w, d, c);
        if (c.HiredBy.Length > 0)
        {
            var employer = w.House(c.HiredBy)?.Name ?? c.HiredBy;
            if (OutbidPrice(d, c) == null) return $"it serves {employer}, and a steady company does not change sides while it is paid";
            if (FleetOf(w, c) is { IsAway: true }) return "it is beyond the Reach with its employer";
            if (FleetOf(w, c) is { } inLine && FleetSystem.InBattle(w, inLine) is { Rounds.Count: > 0 } under)
                return $"it is fighting in the battle at {under.Place} for {employer}: a company changes sides before a shot is fired or after the battle, not between its rounds";
        }
        return house.Treasury.Credits >= cost ? null : $"the first year is {Money.Credits(cost)}, and the house has {Money.Held(house.Treasury)}";
    }

    /// <summary>The company this house could hire for its war now and pay for, the one with the most hulls for the price first, or null; and
    /// how many would serve it but cost more than the treasury holds.</summary>
    public static ((FreeCompanyDef Def, FreeCompany State, int Cost)? Best, int Dearer) ForWar(World w, FreeCompanyCatalog cat, House house)
    {
        var open = All(w, cat).Select(x => (x.Def, x.State, Cost: CostFor(w, x.Def, x.State), Why: Refusal(w, x.Def, x.State, house))).ToList();
        var can = open.Where(x => x.Why == null).OrderByDescending(x => Hulls(w, x.State)).ThenBy(x => x.Cost).ThenBy(x => x.Def.Id, StringComparer.Ordinal).ToList();
        int dearer = open.Count(x => x.Why != null && x.Why.StartsWith("the first year is", StringComparison.Ordinal));
        return (can.Count > 0 ? (can[0].Def, can[0].State, can[0].Cost) : null, dearer);
    }

    /// <summary>What a year of the company costs this house: its price while it waits, the bid that would take it while another house has it.</summary>
    public static int CostFor(World w, FreeCompanyDef d, FreeCompany c) => c.HiredBy.Length > 0 ? Math.Max(OutbidPrice(d, c) ?? 0, Price(w, d, c)) : Price(w, d, c);

    public static string Harbour(World w, FreeCompanyDef d) => w.Galaxy?.System(d.Harbour)?.Name ?? d.Harbour;

    /// <summary>Hire the company (or take it from its employer with a higher bid): the first year is paid now.</summary>
    public static void Hire(World w, FreeCompanyDef d, FreeCompany c, House house)
    {
        int pay = CostFor(w, d, c); house.Treasury.Credits -= pay;
        if (FleetOf(w, c) is { } f)
        {
            var old = w.House(c.HiredBy); string oldName = old?.Name ?? c.HiredBy;
            f.OwnerId = house.Id; f.LevyOf = d.Id; f.Errand = ""; f.Waypoints.Clear(); f.Orders = ""; w.Intel.Remove(f.Id);
            ReadinessBook.Begin(w, f, ReadinessBook.Raised, f.Readiness);
            c.HiredBy = house.Id; c.Since = w.Turn; c.Pay = pay; c.Against = HiredAgainst(w, house.Id); c.Term = 0; c.Guards = "";
            w.Log($"{d.Name} left {oldName}'s service for {house.Name}'s, which paid {Money.Credits(pay)} a year against {oldName}'s lesser pay.");
            if (old?.Id == w.Protagonist?.HouseId) w.Tell("bad", $"{d.Name} have gone over to {house.Name}, which bid {Money.Credits(pay)} a year for them. Their {Counted.Hulls(f.Strength)} sail for {house.Name} now.", "military", house.Id);
            if (house.Id == w.Protagonist?.HouseId) w.Tell("good", $"{d.Name} leave {oldName} for your pay: {Money.Credits(pay)} a year. Their {Counted.Hulls(f.Strength)} lie at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId}.", "military", house.Id);
        }
        else
        {
            var fleet = new Fleet
            {
                Id = FleetIdOf(d.Id), Name = d.Name, OwnerId = house.Id, Company = d.Id, LevyOf = d.Id, SystemId = d.Harbour, ArrivedTurn = w.Turn,
                Ships = c.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value), Readiness = ReadinessOnHire, Veterancy = VeterancyOnHire, Loyalty = 70, Supply = 100
            };
            fleet.Recount();
            w.Fleets[fleet.Id] = fleet; c.FleetId = fleet.Id; c.Ships.Clear(); c.HullsKnown = fleet.Strength;
            ReadinessBook.Begin(w, fleet, ReadinessBook.Raised, fleet.Readiness);
            c.HiredBy = house.Id; c.Since = w.Turn; c.Pay = pay; c.Against = HiredAgainst(w, house.Id); c.Term = 0; c.Guards = "";
            w.Log($"{house.Name} hired {Counted.Mid(d.Name)}, {Counted.Hulls(fleet.Strength)} under Captain {d.Captain}, for {Money.Credits(pay)} a year. They wait at {Harbour(w, d)} for orders.");
        }
        w.WorldCounters["free_companies_hired"] = w.Counter("free_companies_hired") + 1;
        WarLedger.Wages(w, house.Id, pay, c.Against);   // the first year's pay is a cost of the war it was hired for (round 3, the war gamer's 11)
        FleetSystem.RefreshAdmiralFlags(w);
    }

    /// <summary>Hire the company at peace for a term, to guard a system (round 1, J-13: "Let me hire them at peace for defence, at a price"):
    /// the first year is paid now, at half as much again as its war price; it sails from its harbour to the system and holds it.</summary>
    public static void HireToGuard(World w, FreeCompanyDef d, FreeCompany c, House house, int years, string systemId, FleetRules? rules = null)
    {
        int pay = GuardPrice(w, d, c); house.Treasury.Credits -= pay;
        var fleet = new Fleet
        {
            Id = FleetIdOf(d.Id), Name = d.Name, OwnerId = house.Id, Company = d.Id, LevyOf = d.Id, SystemId = d.Harbour, ArrivedTurn = w.Turn,
            Ships = c.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value), Readiness = ReadinessOnHire, Veterancy = VeterancyOnHire, Loyalty = 70, Supply = 100
        };
        fleet.Recount();
        w.Fleets[fleet.Id] = fleet; c.FleetId = fleet.Id; c.Ships.Clear(); c.HullsKnown = fleet.Strength;
        ReadinessBook.Begin(w, fleet, ReadinessBook.Raised, fleet.Readiness);
        c.HiredBy = house.Id; c.Since = w.Turn; c.Pay = pay; c.Against = new(); c.Term = w.Turn + years + 1; c.Guards = systemId;   // it serves the turns of `years` years, the first paid now (round 2, I-03)
        string where = w.Galaxy?.System(systemId)?.Name ?? systemId;
        if (fleet.SystemId == systemId) fleet.Orders = "hold"; else FleetSystem.SetCourse(w, fleet, systemId, rules, "guard");
        w.Log($"{house.Name} hired {Counted.Mid(d.Name)}, {Counted.Hulls(fleet.Strength)} under Captain {d.Captain}, for {Counted.Years(years)} at {Money.Credits(pay)} a year, to guard {where}.");
        w.WorldCounters["free_companies_hired"] = w.Counter("free_companies_hired") + 1; w.WorldCounters["free_companies_hired_at_peace"] = w.Counter("free_companies_hired_at_peace") + 1;
        FleetSystem.RefreshAdmiralFlags(w);
    }

    /// <summary>The war a company is hired for: the house's own wars with other houses (a war beyond the Reach that every house is in is not
    /// one the company was hired for, round 3: "the Widows left at the peace, but Callow's and the Grey Wake stayed a year", kept by the
    /// Vashti war); a house in no war of its own hires it for the war beyond.</summary>
    public static List<string> HiredAgainst(World w, string houseId)
    {
        var own = w.Wars.Where(x => x.Involves(houseId)).Select(x => x.Other(houseId)).Distinct().OrderBy(h => h, StringComparer.Ordinal).ToList();
        return own.Count > 0 ? own : w.EnemiesOf(houseId).ToList();
    }

    /// <summary>Is the company's employer still at war with any of the enemies it was hired against? (A company hired before it kept them:
    /// with anyone at all.)</summary>
    public static bool AtWarFor(World w, FreeCompany c) => c.Against.Count == 0 ? w.EnemiesOf(c.HiredBy).Any() : c.Against.Any(e => w.AtWar(c.HiredBy, e));

    /// <summary>A peace is made (FleetSystem.MakePeace, a war beyond the Reach ended): every company hired for a war that is over leaves
    /// at once, as the hire box said, and its pay stops (round 1, J-11).</summary>
    public static void Released(World w)
    {
        foreach (var c in w.FreeCompanies.Values.Where(c => c.HiredBy.Length > 0 && c.Term == 0).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            if (FleetOf(w, c) is { IsAway: true }) continue;   // abroad with its employer: it comes home first
            if (w.House(c.HiredBy) == null || !AtWarFor(w, c)) LeaveNow(w, c, "the war they were hired for is over");
        }
    }

    /// <summary>A company bought out of its employer's service by the other side: it goes home at once.</summary>
    public static void BoughtOff(World w, Fleet f, string why) { if (w.FreeCompanies.TryGetValue(f.Company, out var c)) LeaveNow(w, c, why); }

    /// <summary>The company leaves its employer at once (what <see cref="Leave"/> does, from what its state keeps).</summary>
    private static void LeaveNow(World w, FreeCompany c, string why)
    {
        var employer = w.House(c.HiredBy); string name = employer?.Name ?? c.HiredBy, harbour = w.Galaxy?.System(c.Harbour)?.Name ?? (c.Harbour.Length > 0 ? c.Harbour : "its harbour"), company = c.Name.Length > 0 ? c.Name : "A free company";
        if (FleetOf(w, c) is { } f)
        {
            company = f.Name;
            c.Ships = f.Ships.Count > 0 ? f.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value) : new Dictionary<string, int> { ["frigate"] = f.Strength };
            w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id);
        }
        w.Log($"{company} leave {name}'s service ({why}) and sail for {harbour}.");
        if (c.HiredBy == w.Protagonist?.HouseId) w.Tell("info", $"{company} have left your service: {why}. Their pay stops, and they sail for {harbour}", "military", c.HiredBy);
        c.HiredBy = ""; c.FleetId = ""; c.Pay = 0; c.HullsKnown = c.Ships.Values.Sum(); c.Against = new(); c.Term = 0; c.Guards = "";
        FleetSystem.RefreshAdmiralFlags(w);
    }

    /// <summary>Where the company lies and how far it is from a system (round 1, J-14: "The free company list never shows how far each company
    /// is from my worlds"): the route at a hired company's pace, from its harbour or wherever its fleet is.</summary>
    public static IReadOnlyList<FleetSystem.Leg> Reach(World w, FleetRules r, FreeCompanyDef d, FreeCompany c, string toSystem)
    {
        var from = FleetOf(w, c) ?? new Fleet { Id = FleetIdOf(d.Id), OwnerId = c.HiredBy.Length > 0 ? c.HiredBy : w.Protagonist?.HouseId ?? "", SystemId = d.Harbour, Readiness = ReadinessOnHire, Supply = 100, Company = d.Id };
        if (from.Moving || from.IsAway || from.SystemId == toSystem) return Array.Empty<FleetSystem.Leg>();
        return FleetSystem.Plan(w, r, from, toSystem);
    }

    /// <summary>Why the company cannot be let go, or null: only a house it serves lets it go.</summary>
    public static string? LetGoRefusal(World w, Character? actor, string companyId)
    {
        if (actor?.Alive != true) return "no one to give the order";
        if (!w.FreeCompanies.TryGetValue(companyId, out var c) || c.HiredBy != actor.HouseId) return "it does not serve your house";
        if (FleetOf(w, c) is { } f && FleetSystem.InBattleRefusal(w, f) is { } fighting) return fighting;   // a company in a joined battle is paid to fight it (docs/MILITARY.md, "A battle in three rounds")
        return FleetOf(w, c) is { IsAway: true } ? "it is beyond the Reach" : null;
    }

    /// <summary>The company leaves its employer and goes back to its harbour with the hulls it has.</summary>
    public static void Leave(World w, FreeCompanyDef d, FreeCompany c, string why, bool spurned = false)
    {
        var employer = w.House(c.HiredBy); string name = employer?.Name ?? c.HiredBy;
        if (FleetOf(w, c) is { } f)
        {
            c.Ships = f.Ships.Count > 0 ? f.Ships.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value) : new Dictionary<string, int> { [d.Ships.Keys.OrderBy(k => k, StringComparer.Ordinal).First()] = f.Strength };
            w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id);
        }
        if (spurned) c.Spurned = c.HiredBy;
        w.Log($"{d.Name} leave {name}'s service ({why}) and sail for {Harbour(w, d)}.");
        if (c.HiredBy == w.Protagonist?.HouseId) w.Tell(spurned ? "bad" : "info", $"{d.Name} have left your service: {why}. They sail for {Harbour(w, d)}.", "military", c.HiredBy);
        c.HiredBy = ""; c.FleetId = ""; c.Pay = 0; c.HullsKnown = c.Ships.Values.Sum(); c.Against = new(); c.Term = 0; c.Guards = "";
        FleetSystem.RefreshAdmiralFlags(w);
    }

    /// <summary>The year's reckoning (before the fleets sail): losses counted, pay found or not, the peace, rebuilding and scars at the
    /// harbour, and then the other houses' hiring.</summary>
    public static void Tick(World w, FreeCompanyCatalog cat, FleetRules? rules = null)
    {
        if (cat.IsEmpty) return;
        Ensure(w, cat);
        string? mine = w.Protagonist?.HouseId;
        foreach (var (d, c) in All(w, cat).OrderBy(x => x.Def.Id, StringComparer.Ordinal).ToList())
        {
            if (c.HiredBy.Length > 0)
            {
                var f = FleetOf(w, c); var employer = w.House(c.HiredBy);
                int now = f?.Strength ?? 0, lost = Math.Max(0, c.HullsKnown - now);
                if (lost > 0) c.Scars += lost;
                if (f == null)
                {
                    w.Log($"{d.Name} were broken in {employer?.Name ?? c.HiredBy}'s war: Captain {d.Captain} took the survivors home to {Harbour(w, d)} to build again.");
                    if (c.HiredBy == mine) w.Tell("bad", $"{d.Name} were destroyed in your war. Captain {d.Captain} goes home to {Harbour(w, d)} to build again, and will ask more next time", "military", c.HiredBy);
                    c.HiredBy = ""; c.FleetId = ""; c.Pay = 0; c.Ships.Clear(); c.HullsKnown = 0; c.Against = new(); c.Term = 0; c.Guards = ""; continue;
                }
                c.HullsKnown = now;
                if (f.IsAway) continue;   // abroad with its employer: the reckoning waits
                if (employer == null) { Leave(w, d, c, "the house that hired them is no more"); continue; }
                if (SenateActs.CompaniesForbidden(w, employer.Id)) { Leave(w, d, c, $"{SenateActs.LawName(w, SenateActs.CompanyBan)} forbids hired companies"); continue; }
                if (c.Term > 0) { if (w.Turn >= c.Term) { Leave(w, d, c, $"their term of guard at {w.Galaxy?.System(c.Guards)?.Name ?? c.Guards} is over"); continue; } }
                else if (!AtWarFor(w, c)) { Leave(w, d, c, "the war they were hired for is over"); continue; }
                if (w.Turn <= c.Since + 1) continue;   // the first year was paid when it was hired, and carries it through this turn (round 2, I-03: it was charged again at once, and a company hired with the last credits left unpaid)
                if (employer.Id != mine && employer.Treasury.Credits < c.Pay * OthersKeepYears) { Leave(w, d, c, "there was not enough left in the treasury to pay them"); continue; }
                if (employer.Treasury.Credits < c.Pay) { Leave(w, d, c, $"their pay of {Money.Credits(c.Pay)} was not found", spurned: true); continue; }
                using (Praetoria.Core.Diagnostics.Perf.Time("book:freepay")) employer.Treasury.Credits -= c.Pay;   // quiet: the pay is a line of the year's known outgoings (HouseAccounts.Keeps), booked with the fleets' keep
                if (c.Term == 0) WarLedger.Wages(w, employer.Id, c.Pay, c.Against);   // and a cost of the war it was hired for
            }
            else
            {
                // at the harbour: a hull a year back to full strength, and an old scar fades
                var missing = d.Ships.Select(k => (cls: k.Key, gap: k.Value - c.Ships.GetValueOrDefault(k.Key))).Where(x => x.gap > 0).OrderByDescending(x => x.gap).ThenBy(x => x.cls, StringComparer.Ordinal).FirstOrDefault();
                if (missing.gap > 0) c.Ships[missing.cls] = c.Ships.GetValueOrDefault(missing.cls) + 1;
                if (c.Scars > 0 && w.Turn % ScarFadeYears == 0) c.Scars -= 1;
                c.HullsKnown = c.Ships.Values.Sum();
            }
        }
        HireForOthers(w, cat, mine);
    }

    /// <summary>The other houses' rule, said simply: a house of the Reach at war whose navy is under three quarters of its strongest enemy's, with no
    /// company yet and <see cref="OthersCoverYears"/> years of the price in hand, hires the cheapest free company it may; if none is free
    /// it outbids its enemy for one that will change sides. One company a house, one hire a year.</summary>
    private static void HireForOthers(World w, FreeCompanyCatalog cat, string? mine)
    {
        foreach (var house in w.Houses.Values.Where(h => h.Id != mine && w.OfTheReach(h.Id) && w.Wars.Any(x => x.Involves(h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            if (w.FreeCompanies.Values.Any(c => c.HiredBy == house.Id)) continue;
            var foes = w.EnemiesOf(house.Id).ToList(); if (foes.Count == 0) continue;
            int ours = FleetSystem.StrengthOf(w, house.Id), theirs = foes.Max(e => FleetSystem.StrengthOf(w, e));
            if (ours * 4 >= theirs * 3) continue;
            var pick = All(w, cat).Where(x => Refusal(w, x.Def, x.State, house) == null && (x.State.HiredBy.Length == 0 || foes.Contains(x.State.HiredBy)))
                .Select(x => (x.Def, x.State, cost: CostFor(w, x.Def, x.State)))
                .Where(x => house.Treasury.Credits >= x.cost * OthersCoverYears)
                .OrderBy(x => x.State.HiredBy.Length > 0 ? 1 : 0).ThenBy(x => x.cost).ThenBy(x => x.Def.Id, StringComparer.Ordinal).FirstOrDefault();
            if (pick.Def != null) { Hire(w, pick.Def, pick.State, house); pick.State.Since = w.Turn - 1; }   // hired as the year turned: its pay found this turn, the next at the next (round 2, I-03)
        }
    }

    /// <summary>What the fleet is and does, for its card: the company, its captain, its pay and its temper.</summary>
    public static string Doing(World w, FreeCompanyCatalog cat, Fleet f)
    {
        var d = cat.Def(f.Company); if (d == null || !w.FreeCompanies.TryGetValue(f.Company, out var c)) return "A free company.";
        string hired = c.Term > 0 ? $"hired by {w.House(f.OwnerId)?.Name ?? f.OwnerId} in year {c.Since} to guard {w.Galaxy?.System(c.Guards)?.Name ?? c.Guards} through year {c.Term - 1}, for {Money.Credits(c.Pay)} a year"
            : $"hired by {w.House(f.OwnerId)?.Name ?? f.OwnerId} in year {c.Since} for {Money.Credits(c.Pay)} a year" + (c.Against.Count > 0 ? $", for the war with {string.Join(" and ", c.Against.Select(e => w.House(e)?.Name ?? e))}: it leaves at that peace" : "");
        return $"A free company under {CaptainSays(d)}, who commands it in battle, {hired}. It keeps and fuels itself. {TemperSays(d)}";
    }
}
