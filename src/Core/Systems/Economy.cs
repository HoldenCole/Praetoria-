using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>One line of a house's ledger: where a delta comes from (a holding, a venture, a charter, the loan, a fleet).</summary>
public sealed record LedgerLine(string Source, string Kind, Resources Delta);

/// <summary>A house's per-turn ledger: every line and the net (GDD §17). Forecast and accrual read the same arithmetic.</summary>
public sealed class Ledger
{
    public List<LedgerLine> Lines { get; } = new();
    public Resources Net { get; } = new();
    /// <summary>Single credits over and above <see cref="Net"/> (docs/MONEY.md): what a percentage of a small sum comes to when the
    /// books are in hundreds. A tenth more of a venture that pays 400 is 40, which is no whole hundred and used to be lost.</summary>
    public int Coin { get; private set; }
    /// <summary>What the ledger clears in credits to the single credit: its hundreds and its single credits (docs/MONEY.md, "One ledger").</summary>
    public long Exact => (long)Net.Credits * Praetoria.Core.Money.PerUnit + Coin;
    /// <summary>A line is kept when it moves a good or a single credit: a fleet's keep under a law that takes a quarter off it is 75
    /// credits, no whole hundred, and was left out of the forecast while the fleets were billed it (docs/MONEY.md, "One ledger").</summary>
    public void Add(string source, string kind, Resources d) { Coin += d.Coin; if (d.IsEmpty() && d.Coin == 0) return; Lines.Add(new LedgerLine(source, kind, d)); Net.Add(d); }
}

/// <summary>
/// The domain economy (GDD §17, BuildSpec §97): per-turn accrual and upkeep applied on turn advance.
/// Every holding feeds its owner's treasury by its specialization yield plus its buildings' yields, less upkeep,
/// scaled by the holding's <see cref="Holding.Prosperity"/>; every venture pays its owner and a charter to the
/// world's holder; loans are paid down; and each house's wealth is reckoned and ranked. Populated holdings grow and
/// carry <em>unrest</em>: when a house is insolvent unrest climbs and suppresses Manpower; when solvent it decays.
/// Deliberately <b>RNG-free and order-stable</b> (houses, holdings and ventures in id order) so a turn cycle stays
/// exactly reproducible from a seed. A no-op when the holdings catalog is empty.
/// </summary>
public sealed class Economy
{
    public const int UnrestStep = 5;   // per-turn unrest gain while the owner is insolvent
    public const int UnrestDecay = 3;  // per-turn unrest relief while the owner is solvent
    /// <summary>A public granary keeps a world fed: its unrest eases this much more each year (docs/PLAYTHROUGH.md: the building said
    /// only what it cost, and did nothing).</summary>
    public const string GranaryId = "granary_relief"; public const int GranaryCalm = 2;
    public const int ProsperityStep = 5;          // how far prosperity moves toward its target in a turn
    public const int ProsperityPerBuilding = 3;
    public const int ProsperityPerAdministration = 4;
    public const int ProsperitySiege = 30;
    public const int ProsperityPerVentureLevel = 2;
    public const int GovernorSkimThreshold = -20;
    public const int GovernorSabotageThreshold = -40; // a governor who hates the head this much lets the world slide
    public const int AbleGovernorAdministration = 3;
    /// <summary>What a key of the lanes takes in tolls a year before the law: twice as much where the Great Road runs through it (docs/GALAXY_SHAPES.md).</summary>
    public static int TollAt(World w, string systemId) => w.Galaxy is { } g && g.OnRoad(systemId) ? TollCredits * 2 : TollCredits;
    public const int TollCredits = 2;             // a chokepoint's holder taxes the lane
    public const int EscortFeeCap = 3;            // a fortress world escorts its neighbours' shipping for a credit a lane
    public const double FortressDefense = 0.4;    // a specialization this defensive is a fortress // a governor who dislikes the head this much pockets a credit a turn

    private readonly HoldingCatalog _catalog;
    private readonly BusinessCatalog _ventures;

    public Economy(HoldingCatalog catalog, BusinessCatalog? ventures = null, PolicyCatalog? policies = null) { _catalog = catalog; _ventures = ventures ?? BusinessCatalog.Empty; Policies = policies ?? PolicyCatalog.Empty; }
    /// <summary>Laws and estates (PolicySystem); empty when the content has none.</summary>
    public PolicyCatalog Policies { get; set; }
    /// <summary>The goods of the exchanges, for an edict's ceiling on what men hired out fetch (<see cref="HireOut"/>); null in a bare test.</summary>
    public MarketCatalog? Market { get; set; }
    /// <summary>The exchanges' goods and rules, for what a house's stores would fetch (<see cref="Wealth.FetchOf"/>); null where none is set,
    /// and the stores are then counted at the market's price.</summary>
    public TradeRules? Trade { get; set; }
    // one table of the house's laws for the length of a ledger: a ledger asks for dozens of keys
    private PolicySystem.HouseLaw? _law; private string _lawHouse = "";
    private int Law(World w, string houseId, string key, string? regionId = null) => EdictSystem.InRegion(w, regionId, key) + (   // and the decrees of the region (docs/LAW_AND_OFFICE.md)
        _law != null && _lawHouse == houseId ? _law.Get(key, regionId) : PolicySystem.Modifier(w, Policies, houseId, key, regionId));
    /// <summary>The law of the Reach on a house: it falls only on the houses of the Reach, laws and Reach-wide edicts alike, and not on one
    /// that has broken away (docs/BREAKAWAY.md, docs/EDICTS.md).</summary>
    private int ReachLaw(World w, string key, string houseId) => PolicySystem.ReachModifierFor(w, Policies, key, houseId);
    public BusinessCatalog Ventures => _ventures;
    /// <summary>The holdings' catalog the ledger reckons with.</summary>
    public HoldingCatalog Catalog => _catalog;

    /// <summary>What a house's domain will net next turn — the same arithmetic accrual applies, as the resource strip's deltas.
    /// Fleet upkeep is subtracted when the fleet system is given.</summary>
    public Resources Forecast(World world, string houseId, FleetSystem? fleets = null) => Compute(world, houseId, fleets).Net;

    /// <summary>What one holding yields of each good a year before the law of the house and its governor: its kind's yield less its keep,
    /// its buildings, a belt's rock, its people's manpower, the house's tax and its neighbours in credits, then prosperity, a blockade, the
    /// raiders on the lanes and unrest. The ledger books this (<see cref="Compute"/>), and a belt claim's card reads it
    /// (<see cref="ClaimYield"/>), so the card and the ledger say one thing.</summary>
    private Resources HoldingYield(World world, Holding holding, HoldingSpec spec, string houseId, TaxPolicy? tax)
    {
        var d = new Resources(); bool besieged = world.Sieges.ContainsKey(holding.Id);
        int belt = holding.IsClaim ? world.Galaxy?.System(holding.SystemId)?.Belt ?? 0 : 0;
        var ring = world.Galaxy != null && holding.SystemId.Length > 0 ? world.Galaxy.RulesFor(world.Galaxy.RingOf(holding.SystemId)) : null;
        int lawless = Lawlessness(world, holding);
        // each further claim in a belt yields less (docs/BUILDINGS.md, "Belt claims"); a claim not yet staked (a probe) counts itself, so the
        // card's figure is what the ledger books once it stands (ClaimSystem.Expected)
        int crowd = holding.IsClaim ? ClaimsIn(world, holding.SystemId) + (world.Holdings.ContainsKey(holding.Id) ? 0 : 1) : 1;
        var depSys = world.Galaxy?.System(holding.SystemId);
        foreach (var r in Resource.All)
        {
            int v = spec.BaseYield.Get(r) - spec.Upkeep.Get(r);
            // a building that works a deposit brings up richness-many of what it yields (GDD §17 "not every world has everything")
            foreach (var bid in holding.Buildings) { var b = _catalog.Building(bid); if (b != null) v += ((b.RequiresDeposit == r ? b.Yield.Get(r) * Math.Max(1, depSys?.Deposit(r) ?? 0) : b.Yield.Get(r)) - b.Upkeep.Get(r)) * (holding.Upgrades.Count == 0 ? 1 : holding.LevelOf(bid)); }
            if (r == Resource.RareEarths && holding.IsClaim) v += ((depSys?.Deposit(r) ?? 0) + 1) / 2;   // a belt claim brings up some of the rare earths the belt holds (1 at richness 1–2, 2 at 3)
            if (r == Resource.Manpower && spec.PopManpower > 0) v += holding.Population / spec.PopManpower;
            // the house's tax and its neighbours are a world's or a station's: a claim is a hole in the rock, and its keep is taken as it is
            // written (the economic player's E-05: "the 100 upkeep is never charged", the tithe and a neighbour paying it)
            if (r == Resource.Credits && !holding.IsClaim)
            {
                v += tax?.CreditsBonus ?? 0;
                if (_catalog.ContiguityBonus > 0 && world.Galaxy != null && holding.SystemId != "")
                    v += _catalog.ContiguityBonus * world.Galaxy.Neighbors(holding.SystemId).Count(n => world.Holdings.Values.Any(o => o.OwnerId == houseId && o.SystemId == n));
                if (ring != null && holding.IsPlanet && holding.Population > 0) v += ring.TradeBonus;          // the core is where the commerce is (GDD §19)
            }
            // a belt claim brings up what the belt holds (GDD §17 asteroids): richer belts, more rock; the richest hide exotics
            if (r == Resource.Materials) v += belt;
            if (r == Resource.Exotics && belt >= 3) v += 1;
            // prosperity scales the economic output (credits, materials) — par at 50
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0) v = v * (50 + holding.Prosperity) / 100;
            if (v > 0 && besieged) v /= 2;                                            // a blockade halves what gets through (GDD §6)
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0 && lawless > 0) v = v * (200 - lawless) / 200;   // raiders on the lanes take their cut (GDD §19 the rim)
            if (r == Resource.Manpower && v > 0) v = v * (100 - holding.Unrest) / 100; // unrest taxes people (GDD §17)
            if (v > 0 && crowd > 1) v = ClaimShare(v, crowd);
            d.Add(r, v);
        }
        return d;
    }
    private static int Lawlessness(World world, Holding holding) =>
        world.Galaxy?.System(holding.SystemId) is { } hs && world.Regions.TryGetValue(hs.RegionId, out var rs) ? rs.Lawlessness : 0;

    /// <summary>What a belt claim staked now in a system would bring the house a year, every good, its keep among them: the ledger's own
    /// reckoning of a claim (<see cref="HoldingYield"/>) for one new-staked, at par prosperity (the economic player's E-05: the card said
    /// "+5 materials", and the claim booked 4 materials, an exotic and 2 rare earths, with no keep).</summary>
    /// <summary>What one world, station or claim brings its holder a year, in the books' hundreds at the year's prices: its own line and the
    /// works of its system, as the ledger books them (a world's price when it is sold: <see cref="LateSinks.Price"/>).</summary>
    public double HoldingNet(World world, Holding holding)
    {
        var spec = _catalog.Spec(holding.Specialization); var house = world.House(holding.OwnerId); if (spec == null || house == null || holding.InRebellion) return 0;
        var d = HoldingYield(world, holding, spec, house.Id, _catalog.Tax(house.TaxPolicy));
        if (holding.IsPlanet && SystemWorks.Any(world) && world.PlanetOf(holding.SystemId) == holding) foreach (var (_, net) in SystemWorks.Lines(world, _catalog, holding.SystemId)) d.Add(net);
        return WorthOf(world, d);
    }
    /// <summary>The same bundle, before it is priced: what it brings up and what it uses, for the regions' own prices (<see cref="RegionMarket"/>).</summary>
    public Resources HoldingGoods(World world, Holding holding)
    {
        var spec = _catalog.Spec(holding.Specialization); var house = world.House(holding.OwnerId); if (spec == null || house == null || holding.InRebellion) return new Resources();
        var d = HoldingYield(world, holding, spec, house.Id, _catalog.Tax(house.TaxPolicy));
        if (holding.IsPlanet && SystemWorks.Any(world) && world.PlanetOf(holding.SystemId) == holding) foreach (var (_, net) in SystemWorks.Lines(world, _catalog, holding.SystemId)) d.Add(net);
        return d;
    }
    public Resources ClaimYield(World world, string houseId, string systemId)
    {
        var spec = _catalog.Spec(Commands.StakeClaimCommand.Spec); if (spec == null || world.House(houseId) is not { } house) return new Resources();
        // a belt the house has staked already: its own claim, counted once among the belt's claims, so the figure is the same before the
        // claim is staked and after (the persona loop, round 2, K-02: "+3, then +2 after I staked, then +3")
        string own = world.Holdings.Values.Where(h => h.IsClaim && h.SystemId == systemId && h.OwnerId == houseId).Select(h => h.Id).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault() ?? "claim_probe";
        var probe = new Holding { Id = own, OwnerId = houseId, Specialization = spec.Id, SystemId = systemId, Kind = Holding.Claim };
        return HoldingYield(world, probe, spec, houseId, _catalog.Tax(house.TaxPolicy));
    }
    /// <summary>Why a claim brings up the materials it does, step by step, by the reckoning the ledger uses: what a claim and the belt's
    /// richness give, then what prosperity, a blockade and the raiders on its lanes make of it (the economic player's E-05: "claim yields
    /// drift, Sorrow +4 to +3 materials, with no note why"). Empty for anything but a claim.</summary>
    public string ClaimSays(World world, Holding claim)
    {
        var spec = _catalog.Spec(claim.Specialization); if (spec == null || !claim.IsClaim) return "";
        int belt = world.Galaxy?.System(claim.SystemId)?.Belt ?? 0, lawless = Lawlessness(world, claim);
        int v = spec.BaseYield.Materials - spec.Upkeep.Materials + belt;
        var steps = new List<string> { $"{spec.BaseYield.Materials - spec.Upkeep.Materials} materials for a claim and {belt} for the belt's richness" };
        if (v > 0) { int was = v; v = v * (50 + claim.Prosperity) / 100; if (v != was) steps.Add($"prosperity {claim.Prosperity} makes it {v} (it is {was} at 50)"); }
        if (v > 0 && world.Sieges.ContainsKey(claim.Id)) { v /= 2; steps.Add($"a blockade halves it to {v}"); }
        if (v > 0 && lawless > 0) { int was = v; v = v * (200 - lawless) / 200; if (v != was) steps.Add($"the raiders on its lanes (lawlessness {lawless}) take it to {v}"); }
        int crowd = ClaimsIn(world, claim.SystemId);
        if (v > 0 && crowd > 1) { int was = v; v = ClaimShare(v, crowd); if (v != was) steps.Add($"{crowd} claims share the belt, which takes it to {v}"); }
        return string.Join("; ", steps) + ".";
    }

    /// <summary>The full ledger for a house this turn (GDD §17): holdings, ventures, charters paid and received, the loan,
    /// interest earned, fleet upkeep. Read-only.</summary>
    /// <param name="ahead">The year ahead (YearAhead): with the fleets, what the turn will raise and keep from that turn as well, the
    /// provinces' levies (round 4).</param>
    public Ledger Compute(World world, string houseId, FleetSystem? fleets = null, bool ahead = false)
    {
        var ledger = new Ledger();
        var house = world.House(houseId); if (house == null) return ledger;
        _law = Policies.IsEmpty ? null : PolicySystem.For(world, Policies, houseId); _lawHouse = houseId;
        var tax = _catalog.Tax(house.TaxPolicy);
        var head = HeadOf(world, house);

        foreach (var (name, net) in ProvinceSystem.GivenLines(world, _catalog, houseId)) ledger.Add(name, "province", net);   // the provinces it was given on worlds, its own or another's (docs/PROVINCES.md)
        foreach (var holding in world.HoldingsOf(houseId).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var spec = _catalog.Spec(holding.Specialization); if (spec == null) continue;
            if (holding.InRebellion) { ledger.Add(holding.Name, "rebellion", new Resources { Credits = -spec.Upkeep.Credits }); continue; }
            var depSys = world.Galaxy?.System(holding.SystemId); bool besieged = world.Sieges.ContainsKey(holding.Id);
            var d = HoldingYield(world, holding, spec, houseId, tax);
            if (holding.IsPlanet && !Policies.IsEmpty)   // the law of the house, and the estates' regard (PolicySystem)
            {
                string? rid = depSys?.RegionId;
                d.Add(Resource.Credits, Law(world, houseId, "credits_per_world", rid) + ReachLaw(world, "credits_per_world", houseId) + LocalLawSystem.Effect(Policies, holding, "credits_per_world")); d.Add(Resource.Materials, Law(world, houseId, "materials_per_world", rid) + LocalLawSystem.Effect(Policies, holding, "materials_per_world")); d.Add(Resource.Manpower, Law(world, houseId, "manpower_per_world", rid) + ReachLaw(world, "manpower_per_world", houseId) + LocalLawSystem.Effect(Policies, holding, "manpower_per_world"));   // the house's own levies, the Levy of the Reach and the Corn Law where the Senate has carried them, and the law of this one world
            }
            // a governor who hates the head skims; an able one finds a credit the ledger did not know it had
            if (holding.GovernorId.Length > 0 && (world.Char(holding.GovernorId)?.Skill("administration") ?? 0) >= AbleGovernorAdministration && holding.IsPlanet) d.Add(Resource.Credits, 1);
            if (head != null && holding.GovernorId.Length > 0 && holding.GovernorId != head.Id && (world.GetRelationship(holding.GovernorId, head.Id)?.Disposition ?? 0) <= GovernorSkimThreshold) d.Add(Resource.Credits, -1);
            ledger.Add(holding.Name, holding.IsClaim ? "claim" : holding.IsPlanet ? "world" : "station", d);
            if (holding.IsPlanet && holding.Provinces.Count > 0) foreach (var (name, net) in ProvinceSystem.OwnLines(world, _catalog, holding)) ledger.Add(name, "province", net);   // its seat (docs/PROVINCES.md)
            // what is built on the bodies of its system (docs/SYSTEMS.md): the works go with the world, and a blockade halves what gets out
            if (holding.IsPlanet && SystemWorks.Any(world) && world.PlanetOf(holding.SystemId) == holding)
                foreach (var (name, net) in SystemWorks.Lines(world, _catalog, holding.SystemId))
                {
                    if (besieged) foreach (var r in Resource.All) if (net.Get(r) > 0) net.Set(r, net.Get(r) / 2);
                    ledger.Add(name, "work", net);
                }
        }

        // ventures: what they pay, less upkeep, less the charter owed to the world's holder. A venture incorporated in a company pays
        // the company, not the house (docs/ECONOMY_MARKET.md stage C): the house sees its dividends instead
        foreach (var b in world.BusinessesOf(houseId))
        {
            if (b.CompanyId.Length > 0 || _ventures.Def(b.Kind) == null) continue;
            if (head != null && b.HeldById == head.Id && VentureSystem.HolderOf(world, b) != null) continue;   // the head's own, apart from the house: paid to the purse (VentureSystem.OwnOfHead)
            // the charter owed to the house whose world it stands on is a line of its own (the persona loop, round 2, J-04: "a charter paid to
            // another house is its own line in the ledger, the year ahead and the brief"); the venture's line is what it earns before it
            var line = VentureLine(world, b); int paid = CharterPaid(world, b);
            if (paid > 0 && world.House(VenturePlanet(world, b)?.OwnerId ?? "") is { } holder)
            {
                line.Add(Resource.Credits, paid);
                ledger.Add(b.Name, "venture", line);
                ledger.Add($"{Presentation.BookCauses.PaidCharterLead}{b.Name}, to {holder.Name}", CharterPaidKind, new Resources { Credits = -paid });
            }
            else ledger.Add(b.Name, "venture", line);
        }
        // patronage (docs/REPUBLIC.md stage 3): a patron keeps its clients, a credit a year each
        int kept = world.Houses.Values.Count(o => o.PatronId == houseId);
        if (kept > 0) ledger.Add($"{Counted.Clients(kept)} kept", "clients", new Resources { Credits = -kept * OrderSystem.ClientStipend });
        if (house.PatronId.Length > 0 && world.House(house.PatronId) is { } patron) ledger.Add($"the bounty of {patron.Name}", "clients", new Resources { Credits = OrderSystem.ClientStipend });
        // dividends: what each company declared last year, by the shares held now; and the yearly coupon on the Reach's war bonds
        foreach (var co in world.Companies.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            long due = CompanySystem.DividendDue(co, houseId);   // to the single credit, as the Exchange foretells it (K-12)
            if (due > 0) ledger.Add($"dividend · {co.Name}", "dividend", new Resources { Credits = (int)(due / Praetoria.Core.Money.PerUnit), Coin = (int)(due % Praetoria.Core.Money.PerUnit) });
        }
        long coupons = world.Bonds.Where(b => b.HolderId == houseId).Sum(CompanySystem.Coupon);   // 6% of 2,000 is 120, not 100 (K-13)
        if (coupons > 0) ledger.Add(world.Bonds.Any(b => b.HolderId == houseId && b.NationId.Length > 0) ? "interest on war bonds" : "interest on loans to the Senate", "interest", new Resources { Credits = (int)(coupons / Praetoria.Core.Money.PerUnit), Coin = (int)(coupons % Praetoria.Core.Money.PerUnit) });
        if (world.Bonds.Count > 0 && RegionSystem.CapitalHolder(world)?.Id == houseId)
        {
            long owed = world.Bonds.Where(b => b.HolderId != houseId).Sum(CompanySystem.Coupon);
            if (owed > 0) ledger.Add("coupons on the Reach's war bonds", "loan", new Resources { Credits = -(int)(owed / Praetoria.Core.Money.PerUnit), Coin = -(int)(owed % Praetoria.Core.Money.PerUnit) });
        }
        // charters received from others' ventures on our worlds
        foreach (var b in world.Businesses.Values.Where(x => x.OwnerId != houseId).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var def = _ventures.Def(b.Kind); if (def == null || def.Charter == 0) continue;
            if (world.PlanetHolder(b.SystemId) != houseId || world.AtWar(houseId, b.OwnerId)) continue;   // none while the two are at war (W11)
            int charter = (def.Charter + (world.Galaxy?.RulesFor(world.Galaxy.RingOf(b.SystemId)).CharterBonus ?? 0)) * b.Level; int cp = Law(world, houseId, "charter_pct"); if (cp != 0) charter = Math.Max(0, charter * (100 + cp) / 100);
            ledger.Add($"charter · {b.Name}", "charter", new Resources { Credits = charter });
        }
        // tolls: whoever holds a chokepoint's world taxes what passes (GDD §19 "a key system along a route")
        if (world.Galaxy != null)
            foreach (var h in world.HoldingsOf(houseId).Where(h => h.IsPlanet && !h.InRebellion && world.Galaxy.IsChokepoint(h.SystemId)).OrderBy(h => h.Id, StringComparer.Ordinal))
                ledger.Add($"tolls at {world.Galaxy.System(h.SystemId)?.Name ?? h.SystemId}", "tolls", new Resources { Credits = Math.Max(0, TollAt(world, h.SystemId) + ReachLaw(world, "tolls_bonus", houseId) + (world.Galaxy.OnRoad(h.SystemId) ? RoadSystem.RateMoves(RoadSystem.Rate(world, houseId)) : 0)) });
        foreach (var (source, delta) in RoadSystem.Lines(world, houseId)) ledger.Add(source, RoadSystem.LedgerKind, delta);   // the trade of the Great Road (docs/GREAT_ROAD.md)
        // escort fees (GDD §17 "a fortress is marginal in most runs"): a fortress world earns a credit for every neighbouring system
        // another house holds and is at peace with — ships pass under its guns and pay for the privilege — up to the cap
        if (world.Galaxy != null)
            foreach (var h in world.HoldingsOf(houseId).Where(h => !h.InRebellion && h.SystemId.Length > 0 && (_catalog.Spec(h.Specialization)?.Defense ?? 0) >= FortressDefense).OrderBy(h => h.Id, StringComparer.Ordinal))
            {
                int fees = Math.Min(EscortFeeCap, world.Galaxy.Neighbors(h.SystemId).Select(n => world.PlanetHolder(n)).Count(o => o != null && o != houseId && !world.AtWar(o, houseId)));
                if (fees > 0) ledger.Add($"escort fees · {h.Name}", "escort", new Resources { Credits = fees });
            }
        // the court: whoever holds the capital keeps it, and it pays (GDD §19 "where the capital is")
        if (world.Galaxy is { Capital.Length: > 0 } cg && world.PlanetHolder(cg.Capital) == houseId) ledger.Add($"the {(world.IsImperium ? "court" : "capital")} at {cg.System(cg.Capital)?.Name ?? cg.Capital}", "court", new Resources { Credits = 2, Influence = 1 });
        // the loan
        if (house.Debt > 0 && Lending.InstalmentOf(world, house, _ventures.Finance) > 0) ledger.Add("loan instalment", "loan", new Resources { Credits = -Lending.InstalmentOf(world, house, _ventures.Finance) });
        int interest = EdictSystem.DebtsAreStayed(world) ? 0 : world.Houses.Values.Count(h => h.Debt > 0 && h.LenderId == houseId && h.Id != houseId);   // no lender is paid under a moratorium (docs/EDICTS.md)
        if (interest > 0) ledger.Add("interest on loans", "interest", new Resources { Credits = interest });
        // what one house has lent another (docs/WEALTH.md, "Dealings between houses"): the year's instalment, where the borrower has it
        foreach (var l in world.HouseLoans.Where(l => l.Owed > 0 && (l.LenderId == houseId || l.BorrowerId == houseId)).OrderBy(l => l.LenderId, StringComparer.Ordinal).ThenBy(l => l.BorrowerId, StringComparer.Ordinal))
        {
            int due = _dues != null ? _dues.GetValueOrDefault(l) : DealingsSystem.Due(world, l); if (due <= 0) continue;
            int coin = DealingsSystem.CoinWith(l, due);   // the odd single credits of the interest, with the payment that clears it (K-14)
            if (l.BorrowerId == houseId) ledger.Add($"instalment to {world.House(l.LenderId)?.Name}", "loan", new Resources { Credits = -due, Coin = -coin });
            else ledger.Add($"instalment from {world.House(l.BorrowerId)?.Name}", "interest", new Resources { Credits = due, Coin = coin });
        }
        // standing trade deals between houses (docs/WEALTH.md, "Trade between houses"): the year's goods one way, the credits the other
        foreach (var (source, delta) in HouseTradeSystem.LedgerLines(world, houseId, _deliveries)) ledger.Add(source, HouseTradeSystem.LedgerKind, delta);
        foreach (var (source, delta) in Presentation.AimPayoff.Lines(world, houseId)) ledger.Add(source, Presentation.AimPayoff.Kind, delta);   // what the house is known for since its aims were met (docs/GOALS.md)
        foreach (var (source, delta) in Patronage.Lines(world, _catalog, houseId)) ledger.Add(source, "province", delta);   // a world held under the house that gave it, on a province's terms (L-10)
        foreach (var (source, kind, delta) in GreatWorks.Lines(world, _catalog, houseId)) ledger.Add(source, kind, delta);   // a bank's interest, an exchange's fee, a hub's trade (docs/BUILDINGS.md)

        foreach (var (source, delta) in WorldKinds.Lines(world, houseId)) ledger.Add(source, "world", delta);     // what a world of an uncommon kind makes well (docs/WORLD_KINDS.md)
        foreach (var (source, delta) in PassageSystem.Lines(world, houseId)) ledger.Add(source, "tolls", delta);   // cargo sold under leave to pass (docs/PASSAGE.md)
        foreach (var (source, delta) in VastSystem.Lines(world, houseId)) ledger.Add(source, "work", delta);       // the work that divides the Reach: its cost, and in time its yield (docs/VAST_WORK.md)

        if (fleets != null) foreach (var l in FleetLines(world, houseId, fleets, ahead ? _catalog : null)) ledger.Add(l.Source, l.Kind, l.Delta);
        // the men raised last year past what the worlds can muster were hired out to the free companies and the houses: what they fetch,
        // at the market's price less the brokers' cut, is this year's (docs/ECONOMY_MARKET.md, "Manpower past the cap"). Known before the
        // year is foretold, so the reckoning and the books agree to the credit whatever the worlds grow by as the year turns.
        // priced when they were hired out, so a price the exchange moves to as the year turns does not move it (round 1: foretold 1520, booked 1850)
        if (house != null && !World.Outsider(houseId) && world.Counter(HiredKey(houseId)) is > 0 and var men && (world.Counter(HiredFetchKey(houseId)) is > 0 and var at ? at : HireFetch(world, men, Market)) is > 0 and var fetch)
            ledger.Add(HireLine(men), HireKind, new Resources { Credits = fetch });
        // a boost the game was begun with: the player's house takes in its credits twice (docs/MONEY.md, "Settings")
        if (world.Boosts.Contains(MoneySettings.DoubleIncome) && world.Protagonist?.HouseId == houseId)
        { int again = ledger.Lines.Where(l => l.Delta.Credits > 0).Sum(l => l.Delta.Credits); if (again > 0) ledger.Add("a second income (begun with)", "boost", new Resources { Credits = again }); }
        _law = null;
        return ledger;
    }

    public const int ClusterPct = 10, ClusterCap = 3, EarningsMultiple = 6, SalvagePct = 50;

    /// <summary>What a venture nets its owner this turn (GDD §17; docs/ECONOMY_MARKET.md stage B): its yield by level (richness-many where
    /// it works a deposit), scaled by the world's prosperity, halved under siege or in the holder's war, cut by lawless lanes and an
    /// embargo, moved by the tariff law; ten per cent more for each other kind of venture working the same system (three at most: a
    /// forge beside a mine and a shipping line pays more than a forge alone); what it earns from wars, from peace and from spiking
    /// prices; less upkeep and the charter owed to the world's holder.</summary>
    public Resources VentureLine(World world, Business b) => VentureLine(world, b, null);
    /// <summary>What the state of the Reach was in a year, as a venture's line reads it: the wars being fought (four at most) and the goods
    /// whose price was spiking. A year gone by is read from the market's record of it (<see cref="MarketSystem.SwingOf"/>).</summary>
    public sealed record Times(int Wars, int Spikes);
    /// <summary>The wars a venture's line counts this year: those between houses and the Reach's own beyond it, four at most.</summary>
    public static int VentureWars(World world) => Math.Min(4, world.Wars.Count + (NationSystem.AtWar(world) != null ? 1 : 0));
    public static int Spikes(World world) => world.WorldFlags.Count(f => f.StartsWith("price_spike:", StringComparison.Ordinal));
    /// <summary>The same line as it would have been in a year of <paramref name="at"/>'s wars and spiking goods (null: this year's).</summary>
    public Resources VentureLine(World world, Business b, Times? at)
    {
        var d = new Resources(); var def = _ventures.Def(b.Kind); if (def == null) return d; string houseId = b.OwnerId;
        var planet = world.Holdings.Values.Where(h => h.IsPlanet && h.SystemId == b.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        bool troubled = planet != null && (world.Sieges.ContainsKey(planet.Id) || world.AtWar(houseId, planet.OwnerId));
        int cluster = Math.Min(ClusterCap, world.Businesses.Values.Where(o => o.SystemId == b.SystemId && o.Id != b.Id && o.Kind != b.Kind).Select(o => o.Kind).Distinct().Count());
        foreach (var r in Resource.All)
        {
            int v = (def.RequiresDeposit == r ? def.Yield.Get(r) * Math.Max(1, world.Galaxy?.System(b.SystemId)?.Deposit(r) ?? 0) : def.Yield.Get(r)) * b.Level + def.FlatYield.Get(r) - def.Upkeep.Get(r) * b.Level;
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0 && planet != null) v = v * (50 + planet.Prosperity) / 100;
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0 && cluster > 0) v = v * (100 + ClusterPct * cluster) / 100;
            if (v > 0 && troubled) v /= 2;
            d.Add(r, v);
        }
        // what the state of the Reach does to this kind of business
        int wars = at?.Wars ?? VentureWars(world);
        if (def.WarCredits != 0 && wars > 0) d.Credits += def.WarCredits * wars * b.Level;
        if (def.PeaceCredits != 0 && wars == 0) d.Credits += def.PeaceCredits * b.Level;
        if (def.SpikeCredits != 0) d.Credits += def.SpikeCredits * b.Level * (at?.Spikes ?? Spikes(world));
        if (SenateSystem.Embargoed(world, houseId) && d.Credits > 0) d.Credits /= 2;                      // the Senate's embargo: the factors cannot sell
        int vyp = Law(world, houseId, "venture_yield_pct") + ReachLaw(world, "venture_yield_pct", houseId); if (vyp != 0 && d.Credits > 0) { int raw = d.Credits * Math.Max(0, 100 + vyp); d.Credits = raw / 100; d.Coin = raw % 100; }   // tariffs and the merchants' regard; what is under a hundred is kept as single credits
        int vl = world.Galaxy?.System(b.SystemId) is { } vs && world.Regions.TryGetValue(vs.RegionId, out var vr) ? vr.Lawlessness : 0;
        if (vl > 0) { foreach (var r in new[] { Resource.Credits, Resource.Materials }) if (d.Get(r) > 0) d.Set(r, d.Get(r) * (200 - vl) / 200); d.Coin = d.Coin * (200 - vl) / 200; }
        d.Add(Resource.Credits, -CharterPaid(world, b));
        return d;
    }
    private static Holding? VenturePlanet(World world, Business b) => world.Holdings.Values.Where(h => h.IsPlanet && h.SystemId == b.SystemId).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>What a venture's line stood on, by name, as it is judged (<see cref="Business.LastFacts"/>): so a card can say why it earns
    /// otherwise now (the persona loop, round 2, K-03: "the two warehouses that paid 1,400 now pay 700 and 600. The ventures tab does not
    /// say why").</summary>
    public Dictionary<string, int> VentureFacts(World world, Business b)
    {
        var planet = VenturePlanet(world, b); int lawless = world.Galaxy?.System(b.SystemId) is { } vs && world.Regions.TryGetValue(vs.RegionId, out var vr) ? vr.Lawlessness : 0;
        return new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["level"] = b.Level, ["wars"] = VentureWars(world), ["spikes"] = Spikes(world), ["prosperity"] = planet?.Prosperity ?? 0,
            ["troubled"] = planet != null && (world.Sieges.ContainsKey(planet.Id) || world.AtWar(b.OwnerId, planet.OwnerId)) ? 1 : 0,
            ["embargo"] = SenateSystem.Embargoed(world, b.OwnerId) ? 1 : 0, ["charter"] = CharterPaid(world, b), ["lawless"] = lawless,
        };
    }
    /// <summary>How a charter paid to another house is kinded on the standing ledger.</summary>
    public const string CharterPaidKind = "charter_paid";
    /// <summary>What a venture pays the house whose world it stands on a year, in the books' hundreds: its charter by the level, and the
    /// ring's bonus. Nothing on the house's own world, and nothing while the two houses are at war, as a province's dues are not paid
    /// (the playtest of 2026-12, politician W11: "I paid Aurelian's charter through the war while he paid me nothing").</summary>
    public int CharterPaid(World world, Business b)
    {
        var def = _ventures.Def(b.Kind); if (def == null || def.Charter <= 0) return 0;
        var planet = VenturePlanet(world, b);
        return planet != null && planet.OwnerId != b.OwnerId && !world.AtWar(b.OwnerId, planet.OwnerId) ? (def.Charter + (world.Galaxy?.RulesFor(world.Galaxy.RingOf(b.SystemId)).CharterBonus ?? 0)) * b.Level : 0;
    }

    /// <summary>What a point of a world's growth is worth a year, in hundredths of a point of its people: <see cref="GrowthPctOfPeople"/>
    /// in the hundred of the people it has, never less than <see cref="GrowthFloor"/> (a new colony fills by settlers), never more than
    /// a whole point. A world of 20 with the growth of 2 gains half a point a year, its citizens about five in the hundred; one of 40
    /// gains 0.8, its citizens four in the hundred. Before, every point of growth was a whole point, and a world of 20 grew by a fifth a
    /// year in citizens, under a siege as well (docs/PERSONA_PLAYTEST.md B13: 842 million to 2.16 billion in seven years).</summary>
    public const int GrowthPctOfPeople = 1, GrowthFloor = 25;
    /// <summary>The most a settled world's points grow in a year, in the hundred of them: three, about six in the hundred of its citizens
    /// (the census is the square of the points), a doubling in twelve years. Laws, estates, an edict and a thriving world stacked to a
    /// growth of five or six made a world of 2.62 billion one of 5.7 billion in seven years, docs/PERSONA_PLAYTEST.md B13 over again
    /// (docs/ECONOMY.md, "The scale of things"). A new colony under the floor still fills by settlers as fast as before.</summary>
    public const int MostGrowthPctOfPeople = 3;
    /// <summary>The scale past which a world is settled and held to <see cref="MostGrowthPctOfPeople"/>: ten points, two hundred
    /// million people on a terran world of the middle ring. Below it a colony fills by settlers. The cap was once kept for worlds past
    /// the settlers' floor of 25 points alone, and a world of 456 million with the laws of a free port grew by 14 in the hundred of
    /// its citizens in a year, 456 million to 1.07 billion in fifteen (persona round 3, paradox 26).</summary>
    public const int SettledAt = 10;
    /// <summary>The prosperity from which a world thrives and draws people: a point more of growth a year on a world of a kind that grows.</summary>
    public const int ThrivingAt = 75;
    /// <summary>How a law's points of growth are said: a point is a share of a world's people, not a number of them, so the words say
    /// which way and how hard ("faster", "much slower"), never "+1 people a year".</summary>
    public static string GrowthSaid(int points) => (Math.Abs(points) > 1 ? "much " : "") + (points > 0 ? "faster" : "slower");
    /// <summary>What one point of growth adds to a world a year, in hundredths of a point of its people (<see cref="GrowthPctOfPeople"/>).</summary>
    public static int GrowthShare(Holding holding) => Math.Clamp(holding.Population * GrowthPctOfPeople, GrowthFloor, 100);
    /// <summary>What a world grows or shrinks by this year, in whole points, at <paramref name="growth"/>: each point of it is
    /// <see cref="GrowthShare"/>, and what is less than a whole point is carried in <see cref="Holding.GrowthCarry"/> to the next year.
    /// A law that slows the people slows them by the same share as one that speeds them. A settled world (past the settlers' floor) never
    /// gains more than <see cref="MostGrowthPctOfPeople"/> in the hundred of its points a year, whatever its laws, estates and edicts add.</summary>
    public static int Grow(Holding holding, int growth)
    {
        int share = GrowthHundredths(holding, growth);
        int carried = Math.Clamp(holding.GrowthCarry, 0, 99) + share;
        int whole = (int)Math.Floor(carried / 100.0);
        holding.GrowthCarry = carried - whole * 100;
        return whole;
    }

    /// <summary>What a world's people grow by in a year at <paramref name="growth"/>, in hundredths of a point of its scale: each point of
    /// growth is <see cref="GrowthShare"/>, a settled world (past <see cref="SettledAt"/>) never more than <see cref="MostGrowthPctOfPeople"/> in the hundred. Read only.</summary>
    public static int GrowthHundredths(Holding holding, int growth)
    {
        int share = growth * GrowthShare(holding);
        if (holding.Population > SettledAt) share = Math.Min(share, holding.Population * MostGrowthPctOfPeople);
        return share;
    }

    /// <summary>The points of growth a world has this year (the persona loop's E-15: "3.66 million to 7.17 million in seventeen years, about
    /// 4 in the hundred a year, more than the 1 in the hundred promised"): its kind's, halved while it is restless, with the laws of its
    /// house, of the Reach and of the world itself, one more on a thriving world, none under a siege. The accrual grows the world by
    /// this, and the world's panel says it.</summary>
    public int GrowthPoints(World world, Holding holding, string houseId, HoldingSpec spec)
    {
        string? lawRegion = world.Galaxy?.System(holding.SystemId)?.RegionId;
        int growth = holding.Unrest > 50 ? spec.PopGrowth / 2 : spec.PopGrowth;      // the restless do not settle
        growth += Law(world, houseId, "pop_growth", lawRegion) + ReachLaw(world, "pop_growth", houseId) + LocalLawSystem.Effect(Policies, holding, "pop_growth");   // homesteads, bonded labour, the commons' regard, the law of this one world
        if (holding.Prosperity >= ThrivingAt && spec.PopGrowth > 0) growth += 1;     // a thriving world draws people
        if (world.Sieges.ContainsKey(holding.Id)) growth = Math.Min(growth, 0);       // a blockaded world takes in nobody and raises fewer
        return growth;
    }

    /// <summary>The most people a world of this kind holds on its scale, with the colonies of its moons and sister-worlds; int.MaxValue
    /// for a kind with no ceiling.</summary>
    public int MostPeople(World world, Holding holding, HoldingSpec spec) =>
        spec.MaxPopulation <= 0 ? int.MaxValue : spec.MaxPopulation + (holding.IsPlanet && SystemWorks.Any(world) ? SystemWorks.Population(world, _catalog, holding.SystemId) : 0);

    /// <summary>How a world's people grow this year, as it will be applied: the hundredths of a point of its scale it gains, and what that
    /// is in the hundred of its citizens (the census goes by the square of the scale, so a point in the hundred of the scale is about two
    /// of the citizens). Null for a world with no people or no kind.</summary>
    public (int growth, int hundredths, double citizensPct, bool full)? GrowthAYear(World world, Holding holding)
    {
        var spec = _catalog.Spec(holding.Specialization); if (spec == null || holding.Population <= 0) return null;
        int growth = GrowthPoints(world, holding, holding.OwnerId, spec), share = GrowthHundredths(holding, growth);
        bool full = share > 0 && holding.Population >= MostPeople(world, holding, spec); if (full) share = 0;
        double p = holding.Population, after = p + share / 100.0;
        return (growth, share, (after * after / (p * p) - 1) * 100, full);
    }

    /// <summary>A world's growth in words, as the accrual applies it: "Its people grow by about 4 in the hundred a year: 2 points of growth,
    /// each 1 in the hundred of its scale, and the citizens go by the square of the scale."</summary>
    public string GrowthSays(World world, Holding holding)
    {
        if (GrowthAYear(world, holding) is not { } g) return "";
        if (g.full) return "It holds as many people as it can: it grows no more until it can hold more.";
        if (g.hundredths == 0) return g.growth < 0 ? "Its people are not growing: it has no growth this year." : "Its people are not growing this year.";
        string pct = Math.Abs(g.citizensPct) < 1 ? "less than 1" : Math.Round(Math.Abs(g.citizensPct)).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        string scale = (Math.Abs(g.hundredths) / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        string besides = (world.Sieges.ContainsKey(holding.Id) ? " Under the siege it loses a twentieth of its scale a year besides." : "") + (holding.Unrest >= 80 ? " People flee its revolt besides, 2 points of its scale a year." : "");
        return $"Its people {(g.hundredths > 0 ? "grow" : "shrink")} by about {pct} in the hundred a year: {scale} of a point of its scale of {holding.Population}, from {Praetoria.Core.Counted.Of(Math.Abs(g.growth), "point")} of growth{(g.hundredths < g.growth * GrowthShare(holding) ? ", held to " + MostGrowthPctOfPeople + " in the hundred of the scale" : "")}; the citizens go by the square of the scale.{besides}";
    }

    /// <summary>What a unit of a resource is worth in credits now: the market's settled price where the market trades it (its price held under
    /// any edict's ceiling, as the Exchange shows it: <see cref="MarketSystem.PriceOf"/>), a fixed weight where it does not. One price a good
    /// in a year, which every screen reads (the Paradox player's round 3, bug 12: helium at 500 on the Exchange and 763 in the top bar).</summary>
    public static double WorthOf(World world, string resource) => resource switch
    {
        Resource.Credits => 1,
        Resource.Influence => 4,
        _ => world.Market?.Good(resource) is { } g ? EdictSystem.UnderCeiling(world, g.Id, g.Base, g.Price)
            : resource switch { Resource.Materials => 1.5, Resource.Manpower => 2, Resource.Exotics => 7, Resource.Helium3 => 6, Resource.RareEarths => 9, Resource.Isotopes => 12, _ => 0 }
    };
    /// <summary>What a unit of a good is worth at this year's settled price, to the single credit, as a screen writes it: the price rounded once,
    /// so that a stock is so many times the unit a screen shows (the Paradox player's round 3, bug 11: "a unit is worth 148 credits: the 6
    /// held come to 890").</summary>
    public static long UnitExact(World world, string resource) => resource == Resource.Credits ? 1 : (long)Math.Round(WorthOf(world, resource) * Praetoria.Core.Money.PerUnit, MidpointRounding.AwayFromZero);
    /// <summary>What so many of a good come to at this year's settled price, in single credits: the count times <see cref="UnitExact"/>.</summary>
    public static long StockExact(World world, string resource, long units) => units * UnitExact(world, resource);
    /// <summary>A bundle at this year's prices, in credits.</summary>
    public static double WorthOf(World world, Resources bundle) { double sum = bundle.Coin / (double)Praetoria.Core.Money.PerUnit; foreach (var r in Resource.All) sum += bundle.Get(r) * WorthOf(world, r); return sum; }   // its single credits with it: a tariff's tenth is worth what it is (docs/MONEY.md, "One ledger")

    /// <summary>A line of the ledger at this year's prices (docs/QOL_PLAYTEST.md, the map's playtest: "the ledger counts credits only"): its
    /// credits, what its goods are worth, and the whole, each to the nearest hundred. The whole of a venture's line is its earnings as the
    /// Exchange gives them (<see cref="VentureEarnings"/>), so the two windows agree.</summary>
    public static (int credits, int goods, int whole) LineWorth(World world, Resources delta)
    {
        double whole = WorthOf(world, delta);
        return (delta.Credits, (int)Math.Round(whole - delta.Credits), (int)Math.Round(whole));
    }
    /// <summary>The same to the single credit (the persona loop's E-14: "numbers round to hundreds except some (+227, +330, +880)"): the
    /// line's credits with its single credits, its goods at this year's prices rounded once to the credit, and the two together. The
    /// ledger's lines, its bars and its goods are all said by this one rule.</summary>
    public static (long credits, long goods, long whole) LineWorthExact(World world, Resources delta)
    {
        long credits = (long)delta.Credits * Praetoria.Core.Money.PerUnit + delta.Coin;
        long goods = (long)Math.Round((WorthOf(world, delta) - delta.Credits) * Praetoria.Core.Money.PerUnit, MidpointRounding.AwayFromZero);
        return (credits, goods, credits + goods);
    }

    /// <summary>A venture's earnings this year at this year's prices, in credits: every resource it nets, valued on the market.</summary>
    public int VentureEarnings(World world, Business b) => (int)Math.Round(WorthOf(world, VentureLine(world, b)));

    /// <summary>What a venture would be worth once it has a record (docs/ECONOMY_MARKET.md stage B): six years of its earnings at this
    /// year's prices, never less than half its book value. A helium skimmer is worth more in a fuel shortage. Its full worth: what it is
    /// worth now is <see cref="VentureWorth"/>.</summary>
    public int VentureValue(World world, Business b)
    {
        var def = _ventures.Def(b.Kind); if (def == null) return 0;
        return Math.Max(def.Value(b.Level) * SalvagePct / 100, VentureEarnings(world, b) * EarningsMultiple);
    }

    /// <summary>Years before a venture is worth what it earns and not what it cost.</summary>
    public const int Seasoning = 5;
    /// <summary>What a venture is worth now: the one figure the Exchange's card, its sale, a buyer's bid and the house's wealth all read
    /// (docs/PERSONA_PLAYTEST.md, round 1, K-05: "three rules for one number"). Its full worth (<see cref="VentureValue"/>), but a venture
    /// founded lately has no record and is reckoned at what it cost, rising to its full worth over its first <see cref="Seasoning"/>
    /// years; and one that has gone years without a profit loses a share of what it is worth above its salvage for each of them, as a
    /// buyer sees it may be wound up. Never less than its salvage, half what it cost.</summary>
    public int VentureWorth(World world, Business b)
    {
        var def = _ventures.Def(b.Kind); if (def == null) return 0;
        int full = VentureValue(world, b), book = def.Value(b.Level), salvage = book * SalvagePct / 100;
        int held = world.Turn - b.Founded;
        int worth = b.Founded <= 0 || held >= Seasoning || full <= book ? full : book + (full - book) * Math.Max(0, held) / Seasoning;
        if (b.LosingYears > 0 && worth > salvage) worth = salvage + (worth - salvage) * Math.Max(0, VentureSystem.FailsAfter - b.LosingYears) / VentureSystem.FailsAfter;
        return Math.Max(salvage, worth);
    }

    /// <summary>The house head: the protagonist for the player's house, else the head it is recorded as having, or its eldest.</summary>
    public static Character? HeadOf(World w, House house)
    {
        if (w.Protagonist is { } p && p.HouseId == house.Id) return p;
        if (State.Nation.IsHouse(house.Id)) return null;   // a nation's ruler is not of the Reach (World.LivingCharacters leaves its people out)
        return HeadSystem.HeadOf(w, house);   // its eldest, kept until death or a challenge (docs/HOUSEHOLD.md, "Who leads another house")
    }

    /// <summary>Where a holding's prosperity is heading (GDD §17): the governor's administration, what is built, the dues,
    /// unrest, a blockade, the ventures working the world.</summary>
    /// <summary>The manpower the ledgers of the Reach showed in a year that no house could keep, because it was past the cap.</summary>
    public static string UnmusteredKey(int turn) => "unmustered:" + turn;
    /// <summary>Whether the cap is news: never told, or changed by a tenth or more since the player was last told it.</summary>
    public static bool MusterNews(int told, int cap) => told <= 0 ? cap > 0 : Math.Abs(cap - told) * 10 >= told;
    /// <summary>The most the player's worlds could muster when the player was last told they can muster no more.</summary>
    public const string MusterToldKey = "muster_cap_told";
    /// <summary>A house with no world can still keep this many under arms: its household and its hired hands.</summary>
    public const int MusterFloor = 20;
    /// <summary>Men beyond the cap (a world lost, an older game) stand down this share of the excess each year.</summary>
    public const int StandDownShare = 4;
    /// <summary>The most manpower a house can hold: one for each of the people of its worlds, and never less than
    /// <see cref="MusterFloor"/>. One world does not keep a hundred million under arms.</summary>
    public const string HireKind = "hire"; public const int HirePct = 60;
    /// <summary>The ledger's line for the men raised past the cap and hired out, said for what it is (round 4, the veteran, W34: "the hire
    /// of 22 men raised past the muster cap last year", the house's largest line, and nothing said what it was).</summary>
    public static string HireLine(int men) => $"the hire of {(men == 1 ? "1 man" : $"{men} men")} raised last year past the muster cap, hired out to the brokers";
    /// <summary>The men a house's worlds raised past the muster cap in the last year's reckoning, to be hired out this year.</summary>
    public static string HiredKey(string houseId) => "hired:" + houseId;
    /// <summary>What those men fetched, at the price of the day they were hired out: this year's ledger line pays that, whatever the price does since.</summary>
    public static string HiredFetchKey(string houseId) => "hired_fetch:" + houseId;
    /// <summary>What hiring out so many men fetches: the market's price of manpower (under any edict's ceiling, given the goods), less the
    /// brokers' cut, less the glut of men on their hands (<see cref="Systems.HireOut"/>; the persona loop, round 2, K-09).</summary>
    public static int HireFetch(World world, int units, MarketCatalog? market = null) => Systems.HireOut.Fetch(world, market, units);
    /// <summary>The men the house's worlds raise this year past what they can muster (none kept above the cap, none lost), and what hiring
    /// them out fetches (<see cref="HireFetch"/>).</summary>
    public static (int units, int credits) HireOut(World world, House house, int net, int cap, MarketCatalog? market = null)
    {
        int had = house.Treasury.Manpower, units = Math.Max(0, had + net - Math.Max(cap, had));
        return (units, HireFetch(world, units, market));
    }
    /// <summary>The claims staked in a system's belt, by every house.</summary>
    public static int ClaimsIn(World world, string systemId) => world.Holdings.Values.Count(h => h.IsClaim && h.SystemId == systemId);
    /// <summary>What a claim brings up of a good when <paramref name="crowd"/> claims share its belt: all of it alone, three quarters of it
    /// with two, three fifths with three, half with four (to the nearest unit, never nothing).</summary>
    public static int ClaimShare(int units, int crowd) => crowd <= 1 ? units : Math.Max(1, (int)Math.Round(units * 3.0 / (crowd + 2), MidpointRounding.AwayFromZero));
    /// <summary>What the house is told when its manpower stands at the most it can keep under arms (B-11): of its worlds' citizens when it
    /// holds worlds, and of the household and hired hands when it holds none; a number of nought said in words.</summary>
    public static string MusterSays(World world, string houseId, int cap)
    {
        long citizens = Presentation.Census.CitizensOf(world, houseId);
        string stands = cap == 0 ? "no manpower at all" : $"manpower at {cap}";
        if (!world.HoldingsOf(houseId).Any(h => h.IsPlanet))
            return $"Your house holds no world to muster from: it can keep {stands} under arms, the household and the hands it hires. It grows only as worlds are won.";
        // a world held with nobody on it musters nobody, and is not "no world" (round 4, the newcomer, I15)
        if (citizens <= 0)
            return $"Your worlds have no citizens to muster from: they can keep {stands} under arms, the household and the hands it hires. It grows only as they are peopled.";
        return $"Your worlds can muster no more: they can keep {stands} under arms, what their {Presentation.Census.Say(citizens)} citizens can spare. It grows only as they do.";
    }
    public static int MusterCap(World world, string houseId) => Math.Max(MusterFloor, world.HoldingsOf(houseId).Where(h => h.IsPlanet).Sum(h => h.Population));
    /// <summary>The same, with what the garrison cities and breadbasket cities of its worlds add (docs/CITIES.md).</summary>
    public static int MusterCap(World world, string houseId, Data.HoldingCatalog? cat) => MusterCap(world, houseId) + (cat != null ? CitySystem.Muster(world, cat, houseId) : 0) + GreatWorks.MusterBonus(world, houseId);
    /// <summary>Where a house's manpower stands after a year: what it had and what the year brought, but not past the cap by
    /// the year's gain, and with a share of any excess already held standing down.</summary>
    public static int MusterSettle(int had, int net, int cap)
    {
        int raw = had + net; if (raw <= cap) return raw;
        int kept = Math.Max(cap, Math.Min(had, raw));
        if (kept > cap) kept -= Math.Max(1, (kept - cap + StandDownShare - 1) / StandDownShare);
        return Math.Max(cap, kept);
    }

    public int ProsperityTarget(World world, Holding holding) => Math.Clamp(ProsperityWhy(world, holding).Sum(x => x.by), 0, 100);

    /// <summary>What raising a world's prosperity by <paramref name="points"/> would bring its house in credits over the years it lasts, at
    /// this year's prices, and how many years that is (docs/PERSONA_PLAYTEST.md, round 1, K-04: "it never says what +15 prosperity is
    /// worth in credits"). Prosperity scales the credits and materials of the world's own line and of the house's ventures in its system
    /// (par at 50), so a point is worth a share of what those bring now; the rise is read each year as the year turns and then drifts
    /// back toward the world's settling point by <see cref="ProsperityStep"/> a year, as it would have without it.</summary>
    public (double worth, int years) ProsperityWorth(World world, Ledger? ledger, Holding h, int points)
    {
        if (points <= 0 || !h.IsPlanet || ledger == null) return (0, 0);
        double Scaled(Resources r) => Math.Max(0, r.Credits) + Math.Max(0, r.Materials) * WorthOf(world, Resource.Materials);
        double now = ledger.Lines.Where(l => l.Source == h.Name).Sum(l => Scaled(l.Delta))
            + world.Businesses.Values.Where(b => b.OwnerId == h.OwnerId && b.SystemId == h.SystemId && b.CompanyId.Length == 0).Sum(b => Scaled(VentureLine(world, b)));
        int target = ProsperityTarget(world, h), was = h.Prosperity, with = Math.Min(100, h.Prosperity + points), years = 0; double sum = 0;
        int Drift(int p) => Math.Clamp(p + Math.Clamp(target - p, -ProsperityStep, ProsperityStep), 0, 100);
        while (with > was && years < 40) { sum += now * (with - was) / Math.Max(1.0, 50 + h.Prosperity); years++; was = Drift(was); with = Drift(with); }
        return (sum, years);
    }

    /// <summary>What a lasting rise of <paramref name="points"/> in where a world's prosperity settles is worth to its house a year, once the
    /// world has climbed to it, at this year's prices and lines; and where it settles without the rise and with it (the persona round 5,
    /// the economic player: "world buildings pay back in 12 to 27 years", reckoned on their own line alone, while every one of them lifts
    /// the world's prosperity, which scales the world's own line and the house's ventures in its system). Nothing where the world already
    /// settles at the height.</summary>
    /// <para>Reckoned for <paramref name="houseId"/> (the world's own house when it is not given): the world's own line where the world is
    /// the house's, and the house's ventures in its system wherever it is.</para>
    public (double worth, int from, int to) ProsperityLift(World world, Ledger? ledger, Holding h, int points, string? houseId = null)
    {
        houseId ??= h.OwnerId;
        int target = ProsperityTarget(world, h), from = Math.Clamp(target, 0, 100), to = Math.Clamp(target + points, 0, 100);
        if (points <= 0 || !h.IsPlanet || ledger == null || to <= from) return (0, from, to);
        double Scaled(Resources r) => Math.Max(0, r.Credits) + Math.Max(0, r.Materials) * WorthOf(world, Resource.Materials);
        double now = (h.OwnerId == houseId ? ledger.Lines.Where(l => l.Source == h.Name).Sum(l => Scaled(l.Delta)) : 0)
            + world.Businesses.Values.Where(b => b.OwnerId == houseId && b.SystemId == h.SystemId && b.CompanyId.Length == 0).Sum(b => Scaled(VentureLine(world, b)));
        return (now * (to - from) / Math.Max(1.0, 50 + h.Prosperity), from, to);
    }

    /// <summary>What a world's prosperity settles at, cause by cause (docs/PLAYTHROUGH.md, Medium: "why loyalty and prosperity are what
    /// they are"). The target is the sum of these, held between 0 and 100: there is one reckoning, and the screen shows it.</summary>
    public List<(string what, int by)> ProsperityWhy(World world, Holding holding)
    {
        var why = new List<(string, int)>(); void Add(string what, int by) { if (by != 0) why.Add((what, by)); }
        var house = world.House(holding.OwnerId); var tax = house != null ? _catalog.Tax(house.TaxPolicy) : null;
        var governor = holding.GovernorId.Length > 0 ? world.Char(holding.GovernorId) : null;
        Add("where any world begins", 50);
        Add(governor != null ? $"{governor.Name}'s administration ({governor.Skill("administration")})" : "the governor's administration", (governor?.Skill("administration") ?? 0) * ProsperityPerAdministration);
        Add($"{Counted.Buildings(holding.Buildings.Count)} standing", holding.Buildings.Count * ProsperityPerBuilding);
        Add($"unrest of {holding.Unrest}", -(holding.Unrest / 2));
        Add((tax?.Name ?? "Customary dues").ToLowerInvariant(), -(tax?.CreditsBonus ?? 0) * 4);
        if (house != null) Add("the laws in force", (Law(world, house.Id, "prosperity_drift", world.Galaxy?.System(holding.SystemId)?.RegionId) + ReachLaw(world, "prosperity_drift", house.Id)) * 2);   // justice, settlement, the magistrates' regard
        foreach (var (what, by) in LocalLawSystem.Causes(Policies, holding, "prosperity_drift", 2)) Add(what, by);   // the law of this one world (docs/POLITICS.md, "Local law")
        var headOf = house != null ? HeadOf(world, house) : null;
        if (governor != null && headOf != null && governor.Id != headOf.Id && (world.GetRelationship(governor.Id, headOf.Id)?.Disposition ?? 0) <= GovernorSabotageThreshold) Add("a governor who is hostile to you lets it slide", -10);
        if (world.Sieges.ContainsKey(holding.Id)) Add("under siege", -ProsperitySiege);
        if (world.Galaxy != null && holding.SystemId.Length > 0) Add($"where it lies (the {world.Galaxy.RingOf(holding.SystemId)})", world.Galaxy.RulesFor(world.Galaxy.RingOf(holding.SystemId)).Prosperity);
        if (holding.InRebellion) Add("in revolt", -20);
        if (world.Galaxy != null && holding.IsPlanet && world.Galaxy.Capital == holding.SystemId) Add("the capital draws trade", 5);   // (GDD §19)
        { var (road, by) = RoadSystem.Prosperity(world, holding); Add(road, by); }   // the Great Road's traffic, or the want of it (docs/GREAT_ROAD.md)
        if (holding.IsPlanet) Add("the ventures in the system, by their levels", ProsperityPerVentureLevel * world.Businesses.Values.Where(b => b.SystemId == holding.SystemId).Sum(b => b.Level));
        if (holding.IsPlanet && SystemWorks.Any(world)) Add("the works of the system", SystemWorks.Prosperity(world, _catalog, holding.SystemId));   // a trade station, the garden estates (docs/SYSTEMS.md)
        if (holding.IsPlanet) foreach (var (city, pr, _) in CitySystem.OnWorld(_catalog, holding)) Add(city, pr);   // a resort, a market city (docs/CITIES.md)
        return why;
    }

    /// <summary>What moves a peopled world's unrest each year, cause by cause: the same sum the year's turn applies.</summary>
    public List<(string what, int by)> UnrestWhy(World world, Holding holding) =>
        world.House(holding.OwnerId) is { } owner ? UnrestCauses(world, holding, owner, owner.Treasury.Credits < 0) : new List<(string, int)>();
    private List<(string what, int by)> UnrestCauses(World world, Holding holding, House house, bool insolvent)
    {
        var why = new List<(string, int)>(); void Add(string what, int by) { if (by != 0) why.Add((what, by)); }
        var tax = _catalog.Tax(house.TaxPolicy); string? lawRegion = world.Galaxy?.System(holding.SystemId)?.RegionId;
        if (insolvent) Add("the house is insolvent", UnrestStep); else Add("a solvent house: it settles", -UnrestDecay);
        Add((tax?.Name ?? "Customary dues").ToLowerInvariant(), tax?.UnrestDrift ?? 0);
        if (world.Galaxy != null && holding.SystemId.Length > 0) Add($"where it lies (the {world.Galaxy.RingOf(holding.SystemId)})", world.Galaxy.RulesFor(world.Galaxy.RingOf(holding.SystemId)).UnrestDrift);
        if (holding.Buildings.Contains(GranaryId)) Add("the public granary", -GranaryCalm);
        Add("the laws of the house", Law(world, house.Id, "unrest_drift", lawRegion) - EdictSystem.InRegion(world, lawRegion, "unrest_drift"));
        foreach (var (decree, by) in EdictSystem.CausesIn(world, lawRegion, "unrest_drift")) Add(decree, by);
        foreach (var defied in LawLife.DefiedLaws(world, Policies, house.Id)) Add($"{Counted.Lower(defied.Name)}, defied", LawLife.UnrestEach);   // docs/LAW_AND_OFFICE.md
        Add("the law of the Reach", ReachLaw(world, "unrest_drift", house.Id));
        foreach (var (what, by) in LocalLawSystem.Causes(Policies, holding, "unrest_drift")) Add(what, by);   // the law of this one world (docs/POLITICS.md, "Local law")
        if (holding.IsPlanet && world.PlanetOf(holding.SystemId) == holding) Add("the works of the system", SystemWorks.Unrest(world, _catalog, holding.SystemId));
        if (holding.IsPlanet) foreach (var (city, _, un) in CitySystem.OnWorld(_catalog, holding)) Add(city, un);   // a resort, a company town (docs/CITIES.md)
        return why;
    }

    /// <summary>Apply one turn of accrual to every house. Call on turn advance.</summary>
    public void Accrue(World world)
    {
        if (_catalog.IsEmpty || (world.Holdings.Count == 0 && world.Businesses.Count == 0)) return;
        // the brokers place half the men on their hands, and last year's hires are on them now; every house's men raised past its cap this
        // year are priced before any of them weighs (the order of the roll does not set the price), and weigh from next year (K-09)
        Systems.HireOut.Turn(world); int hiredThisTurn = 0;

        // interest flows to lenders out of this turn's instalments, so snapshot who is paying before anyone's debt moves
        var paying = world.Houses.Values.Where(h => h.Debt > 0).Select(h => h.Id).ToHashSet();
        // what each house-to-house loan pays this year is settled before anyone's treasury moves, so that lender and borrower agree
        _dues = world.HouseLoans.ToDictionary(l => l, l => DealingsSystem.Due(world, l));
        _deliveries = HouseTradeSystem.Due(world);   // and what each standing trade deal delivers
        var drifting = new List<Holding>();
        foreach (var house in world.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var holdings = world.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
            if (holdings.Count == 0 && !world.BusinessesOf(house.Id).Any() && house.Debt == 0 && !world.Businesses.Values.Any(b => world.PlanetHolder(b.SystemId) == house.Id) && !world.Houses.Values.Any(h => h.LenderId == house.Id && paying.Contains(h.Id))
                && !_dues.Keys.Any(l => l.LenderId == house.Id || l.BorrowerId == house.Id) && !_deliveries.Keys.Any(d => d.SellerId == house.Id || d.BuyerId == house.Id)
                && !world.ProvincesOf(house.Id).Any() && Compute(world, house.Id).Lines.Count == 0
                && world.Counter(HiredKey(house.Id)) <= 0) continue;   // a house that holds only a province given it on another's world books it too, as its year ahead foretells (docs/MONEY.md, "One ledger");
                // and one with no land at all books what its ledger has (a patron's bounty, a dividend, a coupon): the year ahead foretold it (the persona loop, round 2, J-01);
                // and so does one that lost its last world with men past the muster cap hired out: the year ahead foretold what they fetch, and
                // it was never booked nor cleared (round 2: the_fallen_house, seed 5, Greywater lost in year 10, "foretold 500 and booked 0")

            // Snapshot solvency once, before this turn's income, so all of a house's holdings react
            // to the position the player left them in (deterministic regardless of holding order).
            bool insolvent = house.Treasury.Credits < 0;
            var tax = _catalog.Tax(house.TaxPolicy);

            // the people move first — unrest reacts to the position the house is in, population settles or flees, prosperity
            // drifts — and this turn's yield is then read from the holdings as they now stand
            foreach (var holding in holdings)
            {
                var spec = _catalog.Spec(holding.Specialization);
                if (spec == null) continue;
                if (spec.Populated || holding.Population > 0)
                {
                    int ringDrift = world.Galaxy != null && holding.SystemId.Length > 0 ? world.Galaxy.RulesFor(world.Galaxy.RingOf(holding.SystemId)).UnrestDrift : 0;
                    holding.Unrest = Math.Clamp(holding.Unrest + UnrestCauses(world, holding, house, insolvent).Sum(x => x.by), 0, 100);   // one reckoning: the screen shows the same causes
                    int growth = GrowthPoints(world, holding, house.Id, spec);                        // one reckoning: the world's panel says the same (E-15)
                    bool besieged = world.Sieges.ContainsKey(holding.Id);
                    int pop = holding.Population + Grow(holding, growth);                             // a share of the people it has, not whole points
                    if (besieged) pop -= Math.Max(1, pop / 20);                                       // a blockade starves (GDD §6)
                    if (holding.Unrest >= 80) pop -= 2;                                               // flight from a world in revolt
                    if (spec.MaxPopulation > 0) pop = Math.Min(pop, MostPeople(world, holding, spec));   // colonies on its moons and sister-worlds hold more (docs/SYSTEMS.md)
                    holding.Population = Math.Max(0, pop); if (holding.Population == 0) holding.GrowthCarry = 0;
                }
            }

            var ledger = Compute(world, house.Id);
            // each line laid against what the top bar foretold of it, and each that came out otherwise named with why (J-01)
            Presentation.BookCauses.Booked(world, house, "income", ledger.Lines.Select(l => (l.Source, l.Kind, (long)l.Delta.Credits * Praetoria.Core.Money.PerUnit + l.Delta.Coin)), this, null);
            int manpowerBefore = house.Treasury.Manpower;
            house.Treasury.Add(ledger.Net); if (ledger.Coin != 0) house.Treasury.AddCoin(ledger.Coin);
            GreatWorks.Booked(world, _catalog, house.Id);   // what a bank brought the house this year, for its card (the persona loop, round 2, L-09)
            // a house keeps under arms no more than its worlds can muster (the owner, 2026-11-21: "there should 100% be a cap")
            int cap = MusterCap(world, house.Id, _catalog), settled = MusterSettle(manpowerBefore, ledger.Net.Manpower, cap);
            int unmusteredHere = 0;
            if (settled != house.Treasury.Manpower)
            {
                // said once, and again only when the most the worlds can muster has changed by a tenth (docs/QOL_PLAYTEST.md, item 2: it
                // came every year; docs/PERSONA_PLAYTEST.md, wish 7: and then every year the worlds grew by a little)
                if (house.Id == world.Protagonist?.HouseId && manpowerBefore < cap && MusterNews(world.Counter(MusterToldKey), cap))
                {
                    world.WorldCounters[MusterToldKey] = cap;
                    world.Tell("info", MusterSays(world, house.Id, cap) + " The men raised past it are hired out, and what they fetch comes in next year.", "planets", house.Id);   // under Works and worlds in the year in brief (the persona playtest, B-11)
                }
                // what the worlds could not muster was never made: the exchanges are told, or they would read it as men used up
                int unmustered = house.Treasury.Manpower - settled; if (unmustered > 0) world.WorldCounters[UnmusteredKey(world.Turn)] = world.Counter(UnmusteredKey(world.Turn)) + unmustered;
                house.Treasury.Manpower = settled; unmusteredHere = Math.Max(0, unmustered);
            }
            Presentation.TheStart.Booked(world, house.Id, ledger);   // the first turn's ledger, line by line, for the start explained (E-10)
            // and hired out: what they fetch is next year's ledger line (above)
            if (unmusteredHere > 0 && !World.Outsider(house.Id)) { world.WorldCounters[HiredKey(house.Id)] = unmusteredHere; world.WorldCounters[HiredFetchKey(house.Id)] = HireFetch(world, unmusteredHere, Market); hiredThisTurn += unmusteredHere; }
            else { world.WorldCounters.Remove(HiredKey(house.Id)); world.WorldCounters.Remove(HiredFetchKey(house.Id)); }
            if (house.Id == world.Protagonist?.HouseId) { Booked = ledger; BookedTurn = world.Turn; }   // the year's books by source, for the charts (AnnalsSystem)
            if (house.Id == world.Protagonist?.HouseId) foreach (var r in Resource.All) world.WorldCounters[Presentation.YearInBrief.LedgerKey(r)] = ledger.Net.Get(r);   // what the standing ledger really brought this year: last year's accounts read it
            if (house.Debt > 0) house.Debt = Math.Max(0, house.Debt - Lending.InstalmentOf(world, house, _ventures.Finance));
            if (house.Debt == 0) { house.LenderId = ""; house.LoanInstalment = 0; }

            drifting.AddRange(holdings);

            house.Treasury.ClampNonCredit();
            if (tax is { LegitimacyPerTurn: not 0 } && holdings.Count > 0) LegitimacyBook.Move(world, house, tax.LegitimacyPerTurn, LegitimacyBook.Laws, "The dues the house takes from its worlds");
        }

        // prosperity is the slow variable: it drifts after the yield is read, so a decree is felt next turn. Every house's yield is read
        // before any world's prosperity drifts: before 2026-12-05 each house's worlds drifted as soon as it was booked, and a venture on
        // another house's world was read at the year's prosperity or the next year's by which house came first in the roll, so what the
        // year booked was not what the year ahead foretold (docs/MONEY.md, "One ledger")
        foreach (var holding in drifting)
        {
            if (_catalog.Spec(holding.Specialization) == null) continue;
            int target = ProsperityTarget(world, holding);
            holding.Prosperity = Math.Clamp(holding.Prosperity + Math.Clamp(target - holding.Prosperity, -ProsperityStep, ProsperityStep), 0, 100);
        }

        Systems.HireOut.Placed(world, hiredThisTurn);
        DealingsSystem.Paid(world, _dues); _dues = null;
        HouseTradeSystem.Settled(world, _deliveries); _deliveries = null;
        Reckon(world);
    }
    /// <summary>The ledger the player's house was booked as the year last turned, and the turn it was: what the charts' income by source
    /// reads (AnnalsSystem). Not saved: the books close it into the annals within the same turn.</summary>
    public Ledger? Booked { get; private set; }
    public int BookedTurn { get; private set; } = -1;

    /// <summary>The fleets a house is billed for, one line each, and their fuel: the ledger's lines of kind "fleet" and "fuel", as
    /// FleetSystem.Tick bills them as the year turns.</summary>
    /// <param name="levies">Where given, the year ahead: the levies the house's provinces will send it as the year turns are kept from
    /// that turn, and are foretold with their fuel (ProvinceSystem.LeviesComing; round 4).</param>
    public static List<LedgerLine> FleetLines(World world, string houseId, FleetSystem fleets, HoldingCatalog? levies = null)
    {
        var lines = new List<LedgerLine>(); var chairId = RegionSystem.CapitalHolder(world)?.Id;
        foreach (var f in world.Fleets.Values.Where(f => FleetSystem.BilledTo(f, chairId) == houseId).OrderBy(f => f.Id, StringComparer.Ordinal)) { var up = fleets.Upkeep(f); var d = new Resources { Coin = -up.Coin }; foreach (var r in Resource.All) d.Add(r, -up.Get(r)); lines.Add(new LedgerLine(f.Office ? f.Name + " (office)" : f.Name, "fleet", d)); }
        // the hulls the yards launch as the year turns are kept from that turn: their keep is in the year ahead (round 3, the war gamer's 12:
        // "laying down hulls doesn't move the forecast; the turn then books 'The fleets cost more than foretold'")
        foreach (var o in FleetSystem.Launching(world, houseId))
        {
            var up = fleets.Upkeep(new Fleet { Id = "slips", OwnerId = houseId, Strength = o.Count, Ships = new Dictionary<string, int> { [o.ClassId] = o.Count } });
            var d = new Resources { Coin = -up.Coin }; foreach (var r in Resource.All) d.Add(r, -up.Get(r));
            lines.Add(new LedgerLine($"{Counted.Of(o.Count, o.ClassName.ToLowerInvariant())} from the slips at {world.Galaxy?.System(o.SystemId)?.Name ?? o.SystemId}", "fleet", d));
        }
        var coming = levies != null ? ProvinceSystem.LeviesComing(world, levies, houseId) : new List<(string Name, int Hulls, string SystemId)>();
        foreach (var (name, hulls, _) in coming)
        {
            var up = fleets.Upkeep(new Fleet { Id = "levy", OwnerId = houseId, Strength = hulls });
            var d = new Resources { Coin = -up.Coin }; foreach (var r in Resource.All) d.Add(r, -up.Get(r));
            lines.Add(new LedgerLine(name, "fleet", d));
        }
        int fuel = fleets.FuelBill(world, houseId, coming.Select(c => (c.Hulls, c.SystemId)).ToList()); if (fuel > 0) lines.Add(new LedgerLine("fuel for the fleet", "fuel", new Resources { Helium3 = -fuel }));
        return lines;
    }
    /// <summary>What each house-to-house loan pays in the year being accrued; null outside it, when a ledger is a forecast.</summary>
    private Dictionary<HouseLoan, int>? _dues;
    /// <summary>What each standing trade deal delivers in the year being accrued; null outside it.</summary>
    private Dictionary<TradeDeal, Delivery>? _deliveries;

    /// <summary>Reckon and rank every house's wealth; write the flags and counters content reads
    /// (<c>richest:&lt;house&gt;</c>, <c>wealth_rank</c>, <c>in_debt</c>, <c>business:&lt;kind&gt;</c>, <c>claim_holder</c>).</summary>
    public void Reckon(World world)
    {
        foreach (var h in world.Houses.Values) h.Wealth = Wealth.Of(world, h, _catalog, _ventures, this);
        // what the player's house was worth as the saga began, the first time it is reckoned (AmbitionSystem.RestoredBar)
        if (world.Turn <= 1 && !world.WorldCounters.ContainsKey(Presentation.Goals.StartWorthKey) && world.Protagonist is { } first && world.House(first.HouseId) is { } began) { world.WorldCounters[Presentation.Goals.StartWorthKey] = began.Wealth; AmbitionSystem.SetRestoredBar(world); }
        if (world.Start == "the_fallen_house" && world.Turn > 1 && world.Protagonist is { } filler && world.House(filler.HouseId) is { Debt: <= 0 } full && full.Treasury.Credits >= Presentation.Goals.FallenTreasury) world.WorldCounters.TryAdd(Presentation.Goals.FilledKey, world.Turn);
        var ranked = Wealth.Ranked(world);
        foreach (var f in world.WorldFlags.Where(f => f.StartsWith("richest:") || f.StartsWith("business:") || f == "in_debt" || f == "claim_holder").ToList()) world.WorldFlags.Remove(f);
        if (ranked.Count > 0) world.WorldFlags.Add("richest:" + ranked[0].house.Id);
        var p = world.Protagonist; var mine = p != null ? world.House(p.HouseId) : null;
        if (mine == null) return;
        world.WorldCounters["wealth_rank"] = Wealth.RankOf(world, mine.Id);
        world.WorldCounters["wealth"] = mine.Wealth;
        if (mine.Debt > 0) world.WorldFlags.Add("in_debt");
        foreach (var b in world.BusinessesOf(mine.Id)) world.WorldFlags.Add("business:" + b.Kind);
        if (world.BusinessesOf(mine.Id).Any()) world.WorldFlags.Add("business:any");
        if (world.HoldingsOf(mine.Id).Any(h => h.IsClaim)) world.WorldFlags.Add("claim_holder");
        // the strategic three: deposit:<res> where a world or claim of yours sits on one, strategic:<res> when you hold a unit
        foreach (var f in world.WorldFlags.Where(f => f.StartsWith("deposit:") || f.StartsWith("strategic:")).ToList()) world.WorldFlags.Remove(f);
        var deposits = Deposits(world, mine.Id); world.WorldCounters["deposits_held"] = deposits.Count;
        foreach (var r in deposits) world.WorldFlags.Add("deposit:" + r);
        // and a gas giant of the house's that nobody skims yet: the Skimmer Magnates offer to try its clouds only there (round 2, K-13:
        // "offers to 'try the clouds' at The Spire, where my level-3 Skimmer Fleet has worked since year I")
        world.WorldFlags.Remove(UnskimmedFlag);
        if (UnskimmedGiant(world, mine.Id, _ventures, _catalog) != null) world.WorldFlags.Add(UnskimmedFlag);
        foreach (var r in Resource.Strategic) if (mine.Treasury.Get(r) > 0) world.WorldFlags.Add("strategic:" + r);
    }

    public const string UnskimmedFlag = "unskimmed:helium3";
    /// <summary>Whether anyone skims a system's helium-3 already: a venture of any house that works the deposit there, a work on one of its
    /// bodies, or a building on its world (the persona loop, round 2, K-13). The helium fields a world's province works are its own small take,
    /// not a fleet in the clouds: every world over a giant has them, so they do not count.</summary>
    public static bool Skimmed(World world, string systemId, BusinessCatalog? ventures, HoldingCatalog? cat) =>
        world.Businesses.Values.Any(b => b.SystemId == systemId && (ventures?.Def(b.Kind)?.RequiresDeposit == Resource.Helium3 || b.Kind == "skimmer_fleet"))
        || world.BodyWorks.Any(x => x.SystemId == systemId && cat?.Work(x.DefId)?.Deposit == Resource.Helium3)
        || world.Holdings.Values.Any(h => h.IsPlanet && h.SystemId == systemId && h.Buildings.Any(id => cat?.Building(id)?.RequiresDeposit == Resource.Helium3));
    /// <summary>The first system (by id) where the house holds a world or a claim over helium-3 that nobody skims yet; null where there is none.</summary>
    public static Galaxy.StarSystem? UnskimmedGiant(World world, string houseId, BusinessCatalog? ventures, HoldingCatalog? cat) =>
        world.Galaxy == null ? null : world.HoldingsOf(houseId).Where(h => h.IsPlanet || h.IsClaim).Select(h => world.Galaxy.System(h.SystemId))
            .Where(s => s != null && s.Deposit(Resource.Helium3) > 0 && !Skimmed(world, s.Id, ventures, cat)).OrderBy(s => s!.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>The strategic resources a house sits on: every deposit in a system where it holds a world or a claim.</summary>
    public static HashSet<string> Deposits(World world, string houseId)
    {
        var set = new HashSet<string>(); var g = world.Galaxy; if (g == null) return set;
        foreach (var h in world.HoldingsOf(houseId)) if ((h.IsPlanet || h.IsClaim) && g.System(h.SystemId) is { } s) foreach (var kv in s.Deposits) if (kv.Value > 0) set.Add(kv.Key);
        return set;
    }

    /// <summary>Houses that actually bring a strategic resource up: a worked deposit (building or venture), or a claim in a rare-earth belt.</summary>
    public static int Producers(World world, string resource, HoldingCatalog catalog, BusinessCatalog ventures)
    {
        var g = world.Galaxy; if (g == null) return 0; var set = new HashSet<string>();
        foreach (var h in world.Holdings.Values)
        {
            if (g.System(h.SystemId)?.Deposit(resource) is not > 0) continue;
            if (resource == Resource.RareEarths && h.IsClaim) set.Add(h.OwnerId);
            if (h.Buildings.Any(b => catalog.Building(b)?.RequiresDeposit == resource)) set.Add(h.OwnerId);
        }
        foreach (var b in world.Businesses.Values) if (ventures.Def(b.Kind)?.RequiresDeposit == resource && g.System(b.SystemId)?.Deposit(resource) is > 0) set.Add(b.OwnerId);
        return set.Count;
    }
}
