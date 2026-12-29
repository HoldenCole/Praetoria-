using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>Tuning for the fleet layer, loaded from /content/fleets (data, not code).</summary>
public sealed class FleetRules
{
    public Resources ShipCost { get; init; } = new() { Materials = 6, Manpower = 3, Credits = 2 };
    public Resources UpkeepPerStrength { get; init; } = new() { Credits = 1 };
    public int ReadinessRecovery { get; init; } = 10;
    public int ReadinessDecayMoving { get; init; } = 5;
    public int IntelDecay { get; init; } = 15;
    public int ConfidenceInTerritory { get; init; } = 100;
    public int ConfidenceAdjacent { get; init; } = 65;
    public int MovePoolCost { get; init; } = 1;
    /// <summary>What a laid-up fleet costs, of a hundred of its keep (docs/MILITARY.md, "Laid up").</summary>
    public int LaidUpUpkeepPct { get; init; } = 25;
    /// <summary>Hull shares per unit of helium-3 a year (GDD §17 fuel; docs/MILITARY.md, "Fuel"): a hull at rest within two lanes of a
    /// world of its house is one share, a hull under way or further off is two; the house's shares over this, rounded up, is its bill.
    /// Navies under two hulls run on scraps and pay nothing.</summary>
    public int FuelHullsPerUnit { get; init; } = 12;

    // ---- combat (GDD §6) ----
    public double DefenderBonus { get; init; } = 0.25;
    /// <summary>The most a fleet takes from its own ground in a battle: the ground and its works together, never more (round 2, the war
    /// gamer's W-W2: "the home-ground bonus of +85% turned an even 4 against 4 into a 98"). The works beyond it hold the walls in a siege,
    /// not the line (<see cref="FleetSystem.SiegeRequired"/>).</summary>
    public double GroundCap { get; init; } = 0.25;
    public double LoserLossRatio { get; init; } = 0.5;
    public double WinnerLossRatio { get; init; } = 0.3;
    public int WinnerReadinessCost { get; init; } = 20;
    public int LoserReadinessCost { get; init; } = 40;
    public int DeclareWarCost { get; init; } = 2;
    public int PeaceCost { get; init; } = 1;
    public double PeaceRefusalRatio { get; init; } = 2.0;
    public int ConquestUnrest { get; init; } = 20;

    // ---- classes, admirals, sieges, war score ----
    public string DefaultClass { get; init; } = "frigate";
    public int SiegeTurns { get; init; } = 2;
    public int VeterancyMax { get; init; } = 5;
    /// <summary>How far drill alone takes a fleet's veterancy: the rest is learnt only in battle. And how many hulls one
    /// manpower a year keeps at drill.</summary>
    public int DrillCap { get; init; } = 3; public int DrillHullsPerManpower { get; init; } = 2;
    public double VeterancyBonus { get; init; } = 0.05;
    public double AdmiralDeathChance { get; init; } = 0.12;
    public int WarWearinessTurns { get; init; } = 6;
    public int TributePerScore { get; init; } = 3;

    // ---- tactics (docs/MILITARY.md) ----
    public double StanceEdge { get; init; } = 0.15;
    public double PressPower { get; init; } = 1.15; public double PressLosses { get; init; } = 1.3;
    public double SkirmishPower { get; init; } = 0.9; public double SkirmishLosses { get; init; } = 0.6;
    public int BoardingManpower { get; init; } = 2; public int BoardingCapturePer { get; init; } = 4;
    public double TorpedoBonus { get; init; } = 0.25;
    // ---- command ----
    public double FrontBonus { get; init; } = 0.10; public double FrontDeathMult { get; init; } = 2.0; public int AchillesValour { get; init; } = 3; public double AchillesBonus { get; init; } = 0.15;
    public double FlagPerTactics { get; init; } = 0.03; public double FlagMax { get; init; } = 0.15;
    public int CommandCapBase { get; init; } = 2; public int CommandCapPerRank { get; init; } = 3; public double OverCapPenalty { get; init; } = 0.9;
    // ---- supply and campaigns ----
    public int SupplyRange { get; init; } = 1; public int DepotRange { get; init; } = 2; public int SupplyRecover { get; init; } = 25; public int SupplyDrain { get; init; } = 15; public int SupplyDrainNear { get; init; } = 8;
    public int SupplyLow { get; init; } = 40; public double SupplyLowPower { get; init; } = 0.8;
    public int CampaignCost { get; init; } = 2; public int CampaignTurns { get; init; } = 8; public int CampaignRange { get; init; } = 2; public double CampaignBonus { get; init; } = 0.10;
    // ---- pace (docs/MILITARY.md, "Several jumps a year") ----
    /// <summary>The months a jump takes: on a main lane (both ends in the core or middle ring), on a common one (the rim, beyond the Reach,
    /// or into a world an enemy holds), and on a hard one (into a system where an enemy fleet lies, or a lawless region): three jumps a year,
    /// two, and one.</summary>
    public double MonthsMainLane { get; init; } = 1; public double MonthsCommonLane { get; init; } = 1.5; public double MonthsHardLane { get; init; } = 4;
    /// <summary>A fleet under <see cref="SlowReadiness"/>, or short of supply (under <see cref="SupplyLow"/>), takes this many months in a
    /// hundred of the usual for each jump.</summary>
    public int SlowReadiness { get; init; } = 50; public int SlowPct { get; init; } = 150;
    /// <summary>A region at least this lawless is a hard passage.</summary>
    public int LawlessPassage { get; init; } = 60;
    // ---- loyalty ----
    public int LoyaltyStart { get; init; } = 70; public int LoyaltyRefuse { get; init; } = 30; public int LoyaltyMutiny { get; init; } = 15;
    public int LoyaltyWin { get; init; } = 8; public int LoyaltyLoss { get; init; } = 8; public int LoyaltyDrift { get; init; } = 2; public int LoyaltyUnpaid { get; init; } = 4;

    public static FleetRules Default { get; } = new();
}

/// <summary>
/// The fleet layer (GDD §6 military pillar, §8 office/house fleets, §19 map behaviour): transit along lanes,
/// readiness, upkeep by hull class, incursions, the protagonist house's intel, <b>battle</b> (composition ×
/// readiness × admiral × veterancy, defenders fortified by their holdings), <b>sieges</b> that end in conquest,
/// war score and weariness. RNG only where a fight is decided; everything else id-ordered and deterministic.
/// </summary>
public sealed partial class FleetSystem
{
    public const string IncursionsCounter = "incursions";
    public static string IncursionFlag(string houseId) => $"incursion:{houseId}";
    public const string BattlesCounter = "battles";
    public const string BattlesWonCounter = "battles_won";
    public const string BattlesLostCounter = "battles_lost";
    /// <summary>Battles the player's side drew off from with nothing lost: neither won nor lost (round 2, H-01).</summary>
    public const string BattlesDrewOffCounter = "battles_drew_off";
    public const string ConquestsCounter = "conquests";
    public const string BattleFoughtFlag = "battle_fought";
    /// <summary>A battle of the player's house in which it lost a hull or more: the year's news and the next, as the battle's is ("The
    /// Butcher's Bill" reads it, round 3: a casualty list for a battle where "You lost no hull").</summary>
    public const string OurHullsLostFlag = "our_hulls_lost";
    /// <summary>One-turn flags of the military depth (docs/MILITARY.md), cleared at the top of <see cref="Tick"/>.</summary>
    /// <summary>A house has declared war on the player's: raised for the year it happens and the next, for the report of it.</summary>
    public const string DeclaredOnMeFlag = "war_declared_on_me";
    public static readonly string[] DepthTurnFlags = { "battle_won", "battle_lost", LedItFlag, "fought_at_the_front", "hulls_captured", "became_achilles", "fleet_deserts", "campaign_over" };
    public const string FrontFlag = "command:front", FlagFlag = "command:flag", AchillesFlag = "achilles";
    public static string ValourKey(string characterId) => "valour:" + characterId;
    public static string CampaignUntilKey(string houseId) => "campaign_until:" + houseId;
    public static string CampaignPrefix(string houseId) => $"campaign:{houseId}:";
    /// <summary>The system a house's campaign names, or null. A house at war with nobody is on no campaign, from the moment its last
    /// peace is made, not only from the next turn of the year (the playtest of 2026-12, C6: the campaign's object still shown after the
    /// peace).</summary>
    public static string? CampaignTarget(World w, string houseId) => w.Counter(CampaignUntilKey(houseId)) > w.Turn && w.EnemiesOf(houseId).Any()
        && w.WorldFlags.FirstOrDefault(f => f.StartsWith(CampaignPrefix(houseId)))?[CampaignPrefix(houseId).Length..] is { } target && w.PlanetHolder(target) != houseId ? target : null;   // an object taken is no longer the war's object (round 3, war 16)
    /// <summary>The player's house has declared a campaign: a report for the year it is declared in and the next, not for ever.</summary>
    public const string CampaignDeclaredFlag = "campaign_declared";
    public static readonly string[] Stances = { "line", "press", "skirmish", "boarding" };
    public static readonly string[] Loadouts = { "guns", "torpedoes" };
    public const string ConquestMadeFlag = "conquest_made";
    public static string ConqueredKey(string holdingId) => "conquered:" + holdingId;
    public const string HoldingLostFlag = "holding_lost";
    public const string UnderSiegeFlag = "under_siege";          // one of the player's holdings is blockaded
    public const string WarsDeclaredCounter = "wars_declared";
    /// <summary>Wars the player's own house began. <see cref="WarsDeclaredCounter"/> counts every war in the Reach.</summary>
    public const string WarsBegunCounter = "wars_begun";
    public static string AtWarFlag(string houseId) => $"at_war:{houseId}";
    public const string SuingForPeaceFlag = "suing_for_peace";
    /// <summary>On the head of a house ahead in a weary war with the player's: it has sent its terms, and waits on the answer
    /// (docs/MILITARY.md, "A decided war ends"; the_victors_terms in content/events/war_front.json).</summary>
    public const string OfferingTermsFlag = "offering_terms";
    public const string AdmiralFlag = "admiral";                  // the character commands a fleet
    /// <summary>Who was in a battle, for the reports of it (docs/events/war.md). An admiral or captain of the player's house, not the
    /// head, who stood in the line of a battle the house fought this year: until the next year's tick.</summary>
    public const string InTheBattleChar = "in_the_battle";
    /// <summary>The same, by how the battle went for the house: one who stood in a battle won, one who stood in a battle lost. A house that
    /// wins one battle and loses another in a year has officers of each, and a report of the victory names only one of the first.</summary>
    public const string InAWonBattleChar = "in_a_won_battle", InALostBattleChar = "in_a_lost_battle";
    /// <summary>The people of a war who wait for its peace (docs/events/war.md): an officer the house owes or wronged, a relative sent
    /// to the front, one who has been in a battle there (<see cref="BloodedChar"/>) or wounded in one (<see cref="WoundedAtTheFrontChar"/>).
    /// Raised by the reports and the battles; struck out when the house has no war left and the news of its peace is over.</summary>
    public static readonly string[] WarPeopleChars = { "officer_owed", "officer_wronged", "at_the_front", "blooded", "wounded_at_the_front" };
    public const string AtTheFrontChar = "at_the_front", BloodedChar = "blooded", WoundedAtTheFrontChar = "wounded_at_the_front";
    /// <summary>The crews of a war have been paid off, or turned loose, at its peace (the_fleet_paid_off): raised by the report's
    /// choices so it comes once a peace, and struck out while the house is at war again or once the news of the peace is over.</summary>
    public const string CrewsReckonedFlag = "crews_reckoned";
    /// <summary>One in this many relatives at the front is wounded when the house loses a battle (by hash, so a game resumed agrees).</summary>
    public const int FrontWoundOneIn = 3;
    /// <summary>A captain of the beaten line taken by the player's side when it wins a battle that cost the loser
    /// <see cref="PrisonerLosses"/> hulls or more. A prisoner leaves the captaincy and may hold none, and goes home when the two houses
    /// are at peace. <see cref="HeldChar"/>: one the house has said it keeps to the peace (the report about them is answered).
    /// <see cref="ParoleChar"/>: one let go on their word not to fight the house again in this war, cleared with the war.</summary>
    public const string PrisonerChar = "taken_prisoner", HeldChar = "held_to_the_peace", ParoleChar = "on_parole";
    /// <summary>Whose prisoner one of the player's house is, and since when ("held_by:HOUSE@YEAR"): held until that war ends, or until prisoners are exchanged after <see cref="HeldYears"/>.</summary>
    public const string HeldByChar = "held_by:"; public const int HeldYears = 2;
    /// <summary>One of the player's house is taken by an enemy.</summary>
    /// <summary>Taken in the year being played, by a hand-fought day or a ruse: a report still open that has them in it says so.</summary>
    public static bool TakenSince(World w, Character c) => c.Flags.Contains(PrisonerChar) && w.Counter("taken_on:" + c.Id) == w.Turn && w.Turn > 0;
    private static void Taken(World w, Character c) { if (!w.Turning) w.WorldCounters["taken_on:" + c.Id] = w.Turn; }
    public static void Hold(World w, Character c, string captor) { Taken(w, c); c.Flags.Add(PrisonerChar); c.Flags.Remove(ParoleChar); c.Flags.RemoveWhere(f => f.StartsWith(HeldByChar, StringComparison.Ordinal)); c.Flags.Add($"{HeldByChar}{captor}@{w.Turn}"); }
    public const int PrisonerLosses = 2;
    /// <summary>An enemy fleet a year out from a system where a fleet of the player's lies, under way to it: its commander carries
    /// <see cref="BearsDownChar"/> and the world <see cref="BearsDownFlag"/> for the year (the parley before the battle).</summary>
    public const string BearsDownFlag = "enemy_bears_down", BearsDownChar = "bears_down_on_us";
    /// <summary>A commander whose ships the player's side counted at a parley (a_parley_before_the_guns, count_their_ships): the next
    /// year, the year they arrive, their fleet fights at <see cref="CountedPower"/>, its order of battle known. <see cref="ShipsCountedChar"/>
    /// is what the report sets; the next tick turns it into <see cref="ShipsKnownChar"/>, which lasts that year's battles.</summary>
    public const string ShipsCountedChar = "ships_counted", ShipsKnownChar = "ships_known";
    public const double CountedPower = 0.9;
    /// <summary>The player's house has made peace with a house it was at war with: raised from the year it happens for <see cref="PeaceNewsYears"/> more.</summary>
    public const string OurPeaceFlag = "our_peace";
    /// <summary>How many years after the year it is made the peace is still news: a peace made after the year's briefing is read at
    /// the next, and so has two briefings, as one made before it does.</summary>
    public const int PeaceNewsYears = 2;

    private readonly FleetRules _rules;
    private readonly HoldingCatalog _catalog;
    /// <summary>The buildings, works and provinces this fleet system reckons with.</summary>
    public HoldingCatalog Catalog => _catalog;
    private readonly ShipClassCatalog _classes;
    private readonly FrictionTable _friction;

    public FleetSystem(FleetRules rules, HoldingCatalog? catalog = null, ShipClassCatalog? classes = null, FrictionTable? friction = null)
    {
        _rules = rules; _catalog = catalog ?? HoldingCatalog.Empty; _classes = classes ?? ShipClassCatalog.Empty; _friction = friction ?? FrictionTable.Empty;
    }

    public FleetRules Rules => _rules;
    public ShipClassCatalog Classes => _classes;
    public List<BattleReport> LastBattles { get; } = new();

    private ShipClassDef Class(string id) => _classes.Resolve(id);
    private ShipClassDef DefaultClass => _classes.Resolve(_rules.DefaultClass);

    // ---------------- composition ----------------

    /// <summary>Hulls per class, materialising the default class for fleets authored by strength alone.</summary>
    public IEnumerable<(ShipClassDef cls, int count)> Composition(Fleet f)
    {
        if (f.Ships.Count == 0) { if (f.Strength > 0) yield return (DefaultClass, f.Strength); yield break; }
        foreach (var kv in f.Ships.OrderBy(k => k.Key, StringComparer.Ordinal)) if (kv.Value > 0) yield return (Class(kv.Key), kv.Value);
    }

    public string Describe(Fleet f) =>
        string.Join(", ", Composition(f).Select(c => $"{c.count} {c.cls.Name.ToLowerInvariant()}{(c.count == 1 ? "" : "s")}"));

    /// <summary>Per-turn upkeep of a fleet from its classes.</summary>
    /// <summary>Laws and estates (PolicySystem): the household guard, the Admiral's doctrine, the officers' regard.</summary>
    public PolicyCatalog Policies { get; set; } = PolicyCatalog.Empty;
    /// <summary>The Exchange, where a helium depot lays in its helium-3 at peace (round 1, J-19). Null: no depot lays anything in.</summary>
    public TradeRules? Trade { get; set; }
    private World? _world;
    /// <summary>The game this is the navy of. Set when the game is taken up, so that what the laws do to a fleet's keep shows in the
    /// first year's forecast and not only after a year has turned (docs/LAWS_REVIEW.md).</summary>
    public void Bind(World w) => _world = w;
    public Resources Upkeep(Fleet f)
    {
        var r = new Resources(); if (f.Company.Length > 0) return r;   // a free company keeps itself out of its pay (FreeCompanySystem)
        foreach (var (cls, n) in Composition(f)) foreach (var k in Resource.All) r.Add(k, cls.Upkeep.Get(k) * n);
        int pct = _world != null ? PolicySystem.Modifier(_world, Policies, f.OwnerId, "fleet_upkeep_pct") + PolicySystem.ReachModifierFor(_world, Policies, "fleet_upkeep_pct", f.OwnerId) : 0; if (pct != 0 && r.Credits > 0) { int raw = r.Credits * Math.Max(0, 100 + pct); r.Credits = raw / 100; r.Coin = raw % 100; }   // what is under a hundred is billed in single credits (docs/MONEY.md)
        // laid up: the caretakers' part of it, never rounded away to nothing
        if (f.LaidUp) { foreach (var k in Resource.All) { int v = r.Get(k); if (v > 0) r.Set(k, (v * _rules.LaidUpUpkeepPct + 99) / 100); } r.Coin = 0; }
        return r;
    }

    // ---------------- the turn ----------------

    public void Tick(World w)
    {
        _world = w;
        ReadinessBook.Settle(w);   // what moved readiness since last year and was not written down (docs/MILITARY.md, "Readiness and its causes")
        LastBattles.Clear();
        // a battle fought by hand in the year that ended keeps its marks through the year's turn: its reports are drawn as the year opens,
        // as they are for a battle fought as it turns (docs/MILITARY.md, "A battle in three rounds")
        bool held = w.Counter(BattleMarksHeldKey) == w.Turn; if (w.Counter(BattleMarksHeldKey) is > 0 and var hk && hk < w.Turn) w.WorldCounters.Remove(BattleMarksHeldKey);
        foreach (var f in DepthTurnFlags) if (!held || !HeldFlags.Contains(f)) w.WorldFlags.Remove(f);
        WarMarks(w, held);
        if (w.HasFlag(ConquestMadeFlag) && w.Counter("mark:" + ConquestMadeFlag) < w.Turn - 1) { w.WorldFlags.Remove(ConquestMadeFlag); w.WorldCounters.Remove("mark:" + ConquestMadeFlag); }   // a conquest is a report for the year it is made and the next, not for ever
        if (w.HasFlag(DeclaredOnMeFlag) && w.Counter("mark:" + DeclaredOnMeFlag) < w.Turn - 1) { w.WorldFlags.Remove(DeclaredOnMeFlag); w.WorldCounters.Remove("mark:" + DeclaredOnMeFlag); }
        foreach (var mark in new[] { BattleFoughtFlag, OurHullsLostFlag })   // a battle is news for the year it is fought in and the next (round 3)
            if (w.HasFlag(mark) && w.Counter("mark:" + mark) < w.Turn - 1) { w.WorldFlags.Remove(mark); w.WorldCounters.Remove("mark:" + mark); }
        // the opening of a campaign is news in the year it is declared and the next, as a declaration of war is (C6: "The Campaign Opens" came four years late)
        if (w.HasFlag(CampaignDeclaredFlag) && w.Counter("mark:" + CampaignDeclaredFlag) < w.Turn - 1) { w.WorldFlags.Remove(CampaignDeclaredFlag); w.WorldCounters.Remove("mark:" + CampaignDeclaredFlag); }
        if (w.Galaxy == null) { UpdateIntel(w); return; }
        // the year's fuel is what the forecast said: the fleets as they lie as the year turns, each under way charged by the jumps it makes
        // (docs/MILITARY.md, "Fuel"), so the bill and the forecast before it agree
        var bills = w.Houses.Values.ToDictionary(h => h.Id, h => FuelBill(w, h.Id), StringComparer.Ordinal);
        Yards(w);   // the hulls on the slips are worked, paid and launched (docs/MILITARY.md, "The shipyard")
        NameHulls(w);   // each hull launched takes its name, kept for life (round 2, G-05)
        Supply(w);
        Campaigns(w);
        Advance(w);   // the fleets under way at the pace make their jumps, month by month (docs/MILITARY.md, "Several jumps a year")
        GatherNew(w);   // a squadron the yard founded while the house's fleet was away joins it once it lies in port again

        foreach (var f in w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            if (f.IsAway) continue;   // off the map (docs/FOREIGN_NATIONS.md)
            bool paced = f.Jumps > 0 || (f.Moving && f.Route.Count > 0);
            int was = f.Readiness; string why = f.Moving || paced ? ReadinessBook.UnderWay : f.LaidUp ? ReadinessBook.LaidUp : ReadinessBook.Anchor;
            if (!f.Moving && f.Waypoints.Count > 0) f.Waypoints.Clear();   // a route whose fleet was stopped short of it by anything but its arrival
            if (paced)   // under way at the pace: worn by the jump, not the year (a year spent on one long jump wears it as one)
                f.Readiness = Math.Max(0, f.Readiness - Math.Max(1, f.Jumps) * FallOf(w, _rules, f, f.DestinationId) / (Tender(f) ? 2 : 1));
            else if (f.Moving)
            {
                f.Eta -= 1;
                f.Readiness = Math.Max(0, f.Readiness - Math.Max(0, _rules.ReadinessDecayMoving - CaptainHolds(w, f)));   // a captain keeps the crews to their work under way
                if (f.Eta <= 0) { if (f.DestinationId.Length > 0) MapMarks.Step(f, f.SystemId, f.DestinationId, 24); f.SystemId = f.DestinationId; f.DestinationId = ""; f.Eta = 0; f.Voyage = 0; Arrive(w, f); SailOn(w, f); ThenOn(w, f); }
            }
            else if (f.LaidUp) f.Readiness = 0;   // no crews: it gains nothing while it lies there
            else f.Readiness = Math.Clamp(f.Readiness + _rules.ReadinessRecovery + CaptainDrills(w, f) + GreatWorks.Readiness(w, f.OwnerId) + PolicySystem.Modifier(w, Policies, f.OwnerId, "readiness") + PolicySystem.ReachModifierFor(w, Policies, "readiness", f.OwnerId), 0, 100);   // the Reach's law, for the fleets of the Reach: not the raiders', the nations' or a house's that has broken away (docs/SENATE.md, docs/BREAKAWAY.md)
            ReadinessBook.Note(w, f, why, was);
        }

        Drill(w);
        var chairId = RegionSystem.CapitalHolder(w)?.Id;
        foreach (var house in w.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var bill = new Resources();
            int keptAtWar = 0, odd = 0;   // what the fleets in commission cost: a war's account says what the year cost (docs/MILITARY.md, "Commanding a navy")
            var kept = new List<(string, string, long)>();
            foreach (var f in w.Fleets.Values.Where(f => BilledTo(f, chairId) == house.Id)) { var keep = Upkeep(f); bill.Add(keep); odd += keep.Coin; if (!f.LaidUp) keptAtWar += keep.Credits; kept.Add((Presentation.BookCauses.FleetName(f), "fleet", -((long)keep.Credits * Money.PerUnit + keep.Coin))); }
            Presentation.BookCauses.Booked(w, house, "upkeep", kept, null, this);   // each fleet against what the top bar foretold of it, with why (J-02)
            if (odd != 0) house.Treasury.AddCoin(-odd);
            // a house with nothing to keep has nothing to burn: its dry tanks are reckoned all the same, so a mark left from fleets since
            // lost or laid up does not stand over free companies that keep and fuel themselves (round 2, I-01)
            if (bill.IsEmpty()) { Refuel(w, house, bills.GetValueOrDefault(house.Id)); continue; }
            int tanks = house.Treasury.Helium3;
            foreach (var r in Resource.All) house.Treasury.Add(r, -bill.Get(r));
            house.Treasury.ClampNonCredit();
            Desert(w, house);
            Refuel(w, house, bills.GetValueOrDefault(house.Id));
            WarLedger.Cost(w, house.Id, keptAtWar, tanks - house.Treasury.Helium3);
        }
        foreach (var house in w.Houses.Values.Where(h => w.OfTheReach(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal)) LayIn(w, house);
        Loyalty(w);

        RefreshAdmiralFlags(w);
        WarWeariness(w);
        BearingDown(w);
        UpdateIntel(w);
    }

    // ---------------- the people of a war, for its reports (docs/events/war.md) ----------------

    /// <summary>Last year's marks are struck out: who was in the battle, who bore down on the house; a prisoner or a parole whose
    /// war is over goes home; the peace is news for the year it is made and the next.</summary>
    private static void WarMarks(World w, bool battleHeld = false)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var c in w.Characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (!battleHeld) { c.Flags.Remove(InTheBattleChar); c.Flags.Remove(InAWonBattleChar); c.Flags.Remove(InALostBattleChar); }
            c.Flags.Remove(BearsDownChar);
            c.Flags.Remove(ShipsKnownChar); if (c.Flags.Remove(ShipsCountedChar)) c.Flags.Add(ShipsKnownChar);
            if (!c.Flags.Contains(PrisonerChar) && !c.Flags.Contains(ParoleChar)) continue;
            if (c.Alive && mine != null && c.HouseId != mine && w.AtWar(c.HouseId, mine)) continue;
            if (c.Alive && mine != null && c.HouseId == mine && c.Flags.FirstOrDefault(f => f.StartsWith(HeldByChar, StringComparison.Ordinal)) is { } by)
            {
                var at = by[HeldByChar.Length..].Split('@'); string captor = at[0]; int since = at.Length > 1 && int.TryParse(at[1], out int t) ? t : 0;
                if (w.AtWar(captor, mine) && w.Turn - since < HeldYears) continue;
                c.Flags.Remove(by); if (w.AtWar(captor, mine)) { c.Flags.Remove(PrisonerChar); w.Log($"{c.Name} came home from {w.House(captor)?.Name ?? captor} in an exchange of prisoners."); w.Tell("good", $"{c.Name} is home. {w.House(captor)?.Name ?? captor} has exchanged its prisoners, though not its quarrel.", "house", c.Id); continue; }
                w.Tell("good", $"{c.Name} is home from {w.House(captor)?.Name ?? captor}, now that the war is over.", "house", c.Id);
            }
            bool held = c.Flags.Contains(PrisonerChar);
            c.Flags.Remove(PrisonerChar); c.Flags.Remove(HeldChar); c.Flags.Remove(ParoleChar);
            if (held && c.Alive) w.Log($"{c.Name} went home to {w.House(c.HouseId)?.Name ?? c.HouseId}: the war in which {c.Name} was taken was over.");
        }
        if (w.HasFlag(BearsDownFlag)) { w.WorldFlags.Remove(BearsDownFlag); w.WorldCounters.Remove("mark:" + BearsDownFlag); }
        if (w.HasFlag(OurPeaceFlag) && w.Counter("mark:" + OurPeaceFlag) < w.Turn - PeaceNewsYears) { w.WorldFlags.Remove(OurPeaceFlag); w.WorldCounters.Remove("mark:" + OurPeaceFlag); }
        // the war is over and so is the news of its peace: an officer still owed or wronged, a relative still marked at the front, is not
        // left waiting for a peace that has been and gone
        bool atWar = mine != null && w.EnemiesOf(mine).Any(), peaceNews = w.HasFlag(OurPeaceFlag) || w.HasFlag(NationSystem.OurWarOverFlag);
        if (mine != null && !atWar && !peaceNews)
            foreach (var c in w.Characters.Values.Where(c => c.HouseId == mine)) foreach (var f in WarPeopleChars) c.Flags.Remove(f);
        // the crews are reckoned with once a peace: the mark lasts while the news of that peace does, and not into the next war
        if (atWar || !peaceNews) w.WorldFlags.Remove(CrewsReckonedFlag);
    }

    /// <summary>Is this person a prisoner of war? A prisoner may hold no command until the war is over.</summary>
    public static bool Captive(Character c) => c.Flags.Contains(PrisonerChar);

    /// <summary>The admirals and captains of a house who stand in a system with its fleets, in fleet order.</summary>
    private static List<Character> OfficersIn(World w, string houseId, string systemId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && !f.IsAway && f.SystemId == systemId).OrderBy(f => f.Id, StringComparer.Ordinal)
            .SelectMany(f => new[] { AdmiralOf(w, f), CaptainOf(w, f) }).Where(c => c != null && c.HouseId == houseId).Select(c => c!).Distinct().ToList();

    /// <summary>The officers of the beaten line who could be taken: of the loser's own house, not its head and not a nation's. Its
    /// captains, from its strongest fleet in the system first; then the admirals, who are taken only if their fleet goes down.</summary>
    private static List<(Character who, string fleetId, bool captain)> CaptainsIn(World w, string houseId, string systemId)
    {
        if (houseId == PirateSystem.HouseId || w.Foreign(houseId)) return new();
        var head = w.House(houseId) is { } h ? Economy.HeadOf(w, h) : null;
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && !f.IsAway && f.SystemId == systemId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        bool Takeable(Character? c) => c != null && c.HouseId == houseId && c.Id != head?.Id && !c.Flags.Contains(NationSystem.ForeignChar);
        return fleets.Where(f => Takeable(CaptainOf(w, f))).Select(f => (CaptainOf(w, f)!, f.Id, true))
            .Concat(fleets.Where(f => Takeable(AdmiralOf(w, f))).Select(f => (AdmiralOf(w, f)!, f.Id, false))).ToList();
    }

    /// <summary>After a battle the player's house fought: its officers who were in the line are marked, and if it won and the beaten line
    /// lost <see cref="PrisonerLosses"/> hulls or more, the first of its captains still alive is taken prisoner and leaves the captaincy,
    /// or, where none is, an admiral whose fleet went down.</summary>
    private static void MarkTheBattle(World w, string player, List<Character> ours, List<(Character who, string fleetId, bool captain)> theirs, string loser, int loserLosses, string place)
    {
        bool won = loser != player;
        foreach (var c in ours.Where(c => c.Alive && c.Id != w.ProtagonistId)) { c.Flags.Add(InTheBattleChar); c.Flags.Add(won ? InAWonBattleChar : InALostBattleChar); }
        if (!won) WoundTheFront(w, player, "at " + place, place);
        if (loserLosses < PrisonerLosses) return;
        var pick = theirs.FirstOrDefault(x => x.who.Alive && !Captive(x.who) && (x.captain || !w.Fleets.ContainsKey(x.fleetId)));
        if (pick.who is not { } taken) return;
        foreach (var f in w.Fleets.Values.Where(f => f.CaptainId == taken.Id)) f.CaptainId = "";
        foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == taken.Id)) f.AdmiralId = "";   // (an admiral taken commands nothing from a cell)
        Taken(w, taken); taken.Flags.Add(PrisonerChar); taken.Flags.Remove(ParoleChar); taken.Flags.Remove(AdmiralFlag);
        w.Log($"{taken.Name} of {w.House(loser)?.Name ?? loser} was taken from the wrecks at {place} and held by {w.House(player)?.Name ?? player} until the house paid, or the war ended.");
    }

    /// <summary>A relative sent to the front is aboard the house's fleet: a battle lost, here or beyond the Reach, may cost them (docs/events/war.md,
    /// the young one). One in <see cref="FrontWoundOneIn"/> is wounded, by hash, and marked <see cref="WoundedAtTheFrontChar"/> for the report of it.</summary>
    public static void WoundTheFront(World w, string player, string where, string key)
    {
        foreach (var c in w.Characters.Values.Where(c => c.Alive && c.HouseId == player && c.Flags.Contains(AtTheFrontChar)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            uint hash = 2166136261; foreach (var ch in c.Id + ":front:" + w.Turn + ":" + key) hash = (hash ^ ch) * 16777619;
            if (hash % FrontWoundOneIn != 0) continue;
            LifeSystem.Wound(w, c, "aboard the house's fleet " + where); c.Flags.Add(WoundedAtTheFrontChar);
        }
    }

    /// <summary>A battle one of the player's fleets fought beyond the Reach (NationSystem): its admiral and captain, of the house and not
    /// its head, are marked as in a battle won or lost, as at a battle on the map, for the reports of the front; a battle lost may wound a
    /// relative at the front.</summary>
    public static void MarkTheBattleAbroad(World w, Fleet f, bool won, string place)
    {
        var player = w.Protagonist?.HouseId; if (player == null || f.OwnerId != player) return;
        foreach (var c in new[] { AdmiralOf(w, f), CaptainOf(w, f) }.Where(c => c != null && c.HouseId == player && c.Id != w.ProtagonistId).Select(c => c!).Distinct())
        { c.Flags.Add(InTheBattleChar); c.Flags.Add(won ? InAWonBattleChar : InALostBattleChar); }
        if (!won) WoundTheFront(w, player, "beyond the Reach, in the space of " + place, place);
    }

    /// <summary>An enemy fleet under way that comes next year into a system where a fleet of the player's lies: its commander bears down
    /// on the house, and the house has the year to answer (a parley, or the battle).</summary>
    private static void BearingDown(World w)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || w.Galaxy == null) return;
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine && !f.Moving && !f.IsAway && !f.LaidUp).Select(f => f.SystemId).ToHashSet();
        foreach (var f in w.Fleets.Values.Where(f => f.Moving && f.Eta == 1 && ours.Contains(f.DestinationId) && f.OwnerId != PirateSystem.HouseId && w.AtWar(f.OwnerId, mine)).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            if (Commander(w, f) is not { } c || c.HouseId != f.OwnerId) continue;
            c.Flags.Add(BearsDownChar); w.WorldFlags.Add(BearsDownFlag); w.WorldCounters["mark:" + BearsDownFlag] = w.Turn;
        }
    }

    // ---------------- supply, campaigns, loyalty (docs/MILITARY.md) ----------------

    /// <summary>Every system within the house's supply: a world of the house within <see cref="FleetRules.SupplyRange"/> lanes, a supply
    /// depot within <see cref="FleetRules.DepotRange"/>, or the house's campaign target within its range.</summary>
    public HashSet<string> Supplied(World w, string houseId)
    {
        var g = w.Galaxy; var fed = new HashSet<string>(StringComparer.Ordinal); if (g == null) return fed;
        void Walk(string from, int range)
        {   // outward from one place, as many lanes as it feeds
            fed.Add(from); var seen = new HashSet<string>(StringComparer.Ordinal) { from }; var edge = new List<string> { from };
            for (int d = 0; d < range && edge.Count > 0; d++) { var next = new List<string>(); foreach (var s in edge) foreach (var n in g.Neighbors(s)) if (seen.Add(n)) { fed.Add(n); next.Add(n); } edge = next; }
        }
        foreach (var h in w.HoldingsOf(houseId).Where(h => h.SystemId.Length > 0)) Walk(h.SystemId, SupplyReach(w, h));
        if (CampaignTarget(w, houseId) is { } target) Walk(target, _rules.CampaignRange);
        fed.UnionWith(RoadSystem.FedAlong(w, houseId));   // and along the Great Road, while it is open (docs/GREAT_ROAD.md)
        return fed;
    }
    /// <summary>Is one system within the house's supply; for a whole map, ask <see cref="Supplied"/> once.</summary>
    public bool InSupply(World w, string houseId, string systemId)
    {
        var g = w.Galaxy; if (g == null) return true;
        foreach (var h in w.HoldingsOf(houseId).Where(h => h.SystemId.Length > 0))
        {
            if (h.SystemId == systemId) return true;   // a world, claim or station of the house feeds its own system (the playtest of round 1, J-06)
            int range = SupplyReach(w, h); if (range > 0 && g.Hops(h.SystemId, systemId) is > 0 and var d && d <= range) return true;
        }
        var target = CampaignTarget(w, houseId);
        if (target != null && (target == systemId || g.Hops(target, systemId) is > 0 and var cd && cd <= _rules.CampaignRange)) return true;
        return RoadSystem.Feeds(w, houseId, systemId) != null;
    }
    /// <summary>How many lanes a holding of the house feeds beyond its own system: a supply depot's reach, a world's supply range, and a
    /// claim or station without a depot none (it feeds its own system only).</summary>
    private int SupplyReach(World w, Holding h) =>
        h.Buildings.Contains("supply_depot") || (h.IsPlanet && SystemWorks.Any(w) && SystemWorks.Depot(w, _catalog, h.SystemId)) ? _rules.DepotRange : h.IsPlanet ? _rules.SupplyRange : 0;

    /// <summary>Whether a fleet is fed at a system: its house's supply (<see cref="InSupply"/>), or, for the Reach's own squadron (an
    /// office's fleet), the capital's, within the supply range of it, whatever worlds the house of the one who holds the office has (the
    /// playtest of 2026-12, C12: the Reach Squadron, stationed at the capital, lost supply).</summary>
    public bool Fed(World w, Fleet f, string systemId) => KeepsItself(f) || InSupply(w, f.OwnerId, systemId) || (f.Office && ByTheCapital(w, systemId));
    /// <summary>A free company keeps, feeds and fuels itself out of its pay (round 2, I-02: "'Out of supply (85, falling 15 a year)' for a company
    /// that 'keeps and fuels itself'"): it is never out of supply.</summary>
    public static bool KeepsItself(Fleet f) => f.Company.Length > 0;
    private bool ByTheCapital(World w, string systemId) =>
        w.Galaxy is { Capital.Length: > 0 } g && (g.Capital == systemId || g.Hops(g.Capital, systemId) is > 0 and var d && d <= _rules.SupplyRange);

    /// <summary>What a fleet's supply will do at a system, in the figures of the rules: fed there or not, how fast it falls, the year it
    /// begins to tell and the year hulls begin to desert (docs/PLAYTHROUGH.md, War and peace: "supply: how a fleet far away is fed").</summary>
    public string SupplySays(World w, Fleet f, string systemId)
    {
        string where = w.Galaxy?.System(systemId)?.Name ?? systemId;
        if (KeepsItself(f)) return $"A free company keeps and feeds itself out of its pay: its supply is its own wherever it lies, at {where} as anywhere, and stays at 100.";
        if (!InSupply(w, f.OwnerId, systemId) && f.Office && ByTheCapital(w, systemId))
            return $"{where} is in supply: the capital feeds the Reach's own squadron within {Counted.Lanes(_rules.SupplyRange)} of it. Supply recovers {_rules.SupplyRecover} a year there, to 100.";
        if (InSupply(w, f.OwnerId, systemId))
            return $"{where} is in supply: {SupplyWhy(w, f.OwnerId, systemId) ?? $"a world of yours is within {Counted.Lanes(_rules.SupplyRange)}"}. Supply recovers {_rules.SupplyRecover} a year there, to 100.";
        bool near = NearHome(w, f.OwnerId, systemId); int drain = near ? _rules.SupplyDrainNear : _rules.SupplyDrain;
        int toLow = f.Supply < _rules.SupplyLow ? 0 : (f.Supply - _rules.SupplyLow) / drain + 1, toNone = (f.Supply + drain - 1) / drain;
        return $"{where} is out of supply ({(near ? "within two lanes of a world of yours, so the drain is the gentler one" : "more than two lanes from any world of yours")}): supply falls {drain} a year from {f.Supply}. "
            + (toLow == 0 ? $"It is already under {_rules.SupplyLow}: the fleet fights at {_rules.SupplyLowPower * 100:0}% and loses 5 readiness a year. " : $"In {Counted.Years(toLow)} it is under {_rules.SupplyLow}, and the fleet fights at {_rules.SupplyLowPower * 100:0}% and loses 5 readiness a year. ")
            + $"In {Counted.Years(toNone)} it is at nought, and from the year after a hull deserts each year. A holding of yours in the system, a supply depot within {_rules.DepotRange} lanes, or a campaign declared on a system within {_rules.CampaignRange}, would feed it.";
    }

    /// <summary>Within two lanes of a world of the house: out of supply, but near enough that the drain is gentler.</summary>
    private static bool NearHome(World w, string houseId, string systemId) =>
        w.Galaxy != null && w.HoldingsOf(houseId).Any(h => h.IsPlanet && h.SystemId.Length > 0 && (h.SystemId == systemId || w.Galaxy.Hops(h.SystemId, systemId) is > 0 and <= 2));

    private void Supply(World w)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var f in w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
        {
            if (f.OwnerId == PirateSystem.HouseId) { f.Supply = 100; continue; }   // raiders live off the lanes; a nation's host does not, and a season in the Reach is as long as it can stay (docs/BEYOND.md)
            if (f.IsAway) continue;   // an expedition's supply is the NationSystem's to drain
            string at = f.Moving ? f.DestinationId : f.SystemId;
            if (Fed(w, f, at)) f.Supply = Math.Min(100, f.Supply + _rules.SupplyRecover);
            else
            {
                bool starved = f.Supply == 0;   // a fleet that begins the turn with nothing loses a hull; the turn it runs dry it only goes hungry
                f.Supply = Math.Max(0, f.Supply - (NearHome(w, f.OwnerId, at) ? _rules.SupplyDrainNear : _rules.SupplyDrain) / (Tender(f) ? 2 : 1));   // a supply ship with the fleet halves it
                if (f.Supply < _rules.SupplyLow) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - (Tender(f) ? 2 : 5)); ReadinessBook.Note(w, f, ReadinessBook.Supply, was); }
                if (starved && f.Strength > 1) { ShedHull(w, f); w.Log($"{f.Name}, out of supply at {w.Galaxy?.System(at)?.Name ?? at}, lost a hull to desertion."); if (f.OwnerId == mine) w.WorldFlags.Add("fleet_deserts"); }
            }
        }
        foreach (var f in new[] { "out_of_supply", "supply_low" }) w.WorldFlags.Remove(f);
        if (mine != null)
        {
            if (w.Fleets.Values.Any(f => f.OwnerId == mine && f.Supply == 0)) w.WorldFlags.Add("out_of_supply");
            else if (w.Fleets.Values.Any(f => f.OwnerId == mine && f.Supply < _rules.SupplyLow)) w.WorldFlags.Add("supply_low");
        }
    }

    /// <summary>A supply ship sails with the fleet (docs/MILITARY.md, "A refit away from home"): its readiness falls half as fast under way and
    /// out of supply, and it may be refitted in the field.</summary>
    public static bool Tender(Fleet f) => f.Tender;

    /// <summary>A fleet loses a hull: one of the class it has most of. Returns that class, or "" for a fleet counted only by its strength.</summary>
    internal static string ShedHull(World w, Fleet f)
    {
        if (f.Ships.Count > 0) { var cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key; f.Ships[cls] -= 1; if (f.Ships[cls] == 0) f.Ships.Remove(cls); f.Recount(); return cls; }
        f.Strength -= 1; return "";
    }

    /// <summary>Whom the war a campaign was for was fought with, by name: the house that holds the campaign's object, where that is another
    /// house; else the other side of the house's war that ended last. Never the house itself (persona playtest, round 3: "The war with House
    /// Thorne is over", Thorne being the player's house, which had just taken the object), and "" when it cannot be said.</summary>
    public static string CampaignFoe(World w, string houseId, string? holder)
    {
        if (holder != null && holder != houseId && w.House(holder) is { } h) return h.Name;
        var last = w.PastWars.Where(x => x.Involves(houseId)).OrderByDescending(x => x.Ended).ThenByDescending(x => x.Since).FirstOrDefault();
        if (last == null) return "";
        string other = last.Other(houseId);
        return w.House(other)?.Name is { Length: > 0 } n ? n : (last.HouseA == other ? last.NameA : last.NameB);
    }

    private void Campaigns(World w)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith("campaign_until:")).OrderBy(k => k, StringComparer.Ordinal).ToList())   // by name: a dictionary that has had removals does not enumerate as a reloaded one does
        {
            string houseId = key["campaign_until:".Length..];
            // a campaign ends with its term, or with the war it was for: a house at war with nobody is not on campaign (docs/PLAYTHROUGH.md, fleets),
            // nor one whose object is held by a house or nation it is no longer at war with (round 2, H-14: "the campaign on The Long Grass is
            // still listed with '5 years more' after the Vashti war ended", the house being at war with another)
            var enemies = w.EnemiesOf(houseId).ToHashSet();   // (a nation the Reach fights on the map is among a house's enemies)
            string? target = w.WorldFlags.FirstOrDefault(f => f.StartsWith(CampaignPrefix(houseId)))?[CampaignPrefix(houseId).Length..];
            string? holder = target != null ? w.PlanetHolder(target) : null;
            bool atPeace = enemies.Count == 0, itsWarOver = !atPeace && holder != null && holder != houseId && !enemies.Contains(holder);
            // and with its object taken (the persona loop, round 3, war 16 and paradox 31: "The object: Castrum, 6 years more" after Castrum
            // was the house's): the house names another object, if it will
            bool taken = target != null && holder == houseId;
            if (w.WorldCounters[key] > w.Turn && !atPeace && !itsWarOver && !taken) continue;
            foreach (var f in w.WorldFlags.Where(f => f.StartsWith(CampaignPrefix(houseId))).ToList()) w.WorldFlags.Remove(f);
            w.WorldCounters.Remove(key);
            if (houseId == mine) { w.WorldFlags.Add("campaign_over"); w.WorldFlags.Remove(CampaignDeclaredFlag); w.WorldCounters.Remove("mark:" + CampaignDeclaredFlag); }
            // the war that is over is named by the house it was fought with, never by the house that holds the object (round 3, the war
            // gamer's 24: "The war with Vane is over", to House Vane, which had taken it): at peace, the war that ended last is the
            // campaign's; with the house still at war elsewhere, the holder it is no longer at war with is; and where no ended war is on the
            // record, the holder
            string place = target != null ? w.Galaxy?.System(target)?.Name ?? target : "";
            var lastWar = w.PastWars.Where(x => x.Involves(houseId)).OrderByDescending(x => x.Ended).ThenByDescending(x => x.Since).FirstOrDefault();
            // an object a nation holds names the war with that nation, which keeps no war of the houses on the record (the playtest of
            // 2026-12, I38: "The war with House Calderon is over, and with it your campaign on The Long Grass", the Vashti's world, nine
            // years after the Calderon war)
            bool byHolder = itsWarOver || lastWar == null || (holder != null && holder != houseId && w.Foreign(holder));
            string foe = CampaignFoe(w, houseId, byHolder ? holder : null);
            string foeId = byHolder ? (holder != null && holder != houseId && w.House(holder) != null ? holder : "") : lastWar!.Other(houseId);
            if (taken && !atPeace)
            {
                w.Log($"{place} was taken, and the campaign of {w.House(houseId)?.Name ?? houseId} on it was done.");
                if (houseId == mine) w.Tell("info", $"{place} is yours, and the campaign on it is done: its supply and its +{Math.Round(100 * _rules.CampaignBonus)}% end. Another of the enemy's worlds may be named the war's object on the Military window, Wars.", "military:wars", "");
                continue;
            }
            w.Log(atPeace || itsWarOver ? $"The war{(foe.Length == 0 ? "" : foeId == mine && foeId.Length > 0 ? $" between {w.House(houseId)?.Name ?? houseId} and {foe}" : " with " + foe)} was over, and with it the campaign of {w.House(houseId)?.Name ?? houseId}{(place.Length > 0 ? " on " + place : "")}; its fleets were recalled to their stations." : $"The campaign of {w.House(houseId)?.Name ?? houseId} was over; its fleets were recalled to their stations.");
            if (houseId == mine && (atPeace || itsWarOver))
                w.Tell("info", $"The war{(foe.Length > 0 ? " with " + foe : "")} is over, and with it your campaign{(place.Length > 0 ? " on " + place : "")}: its supply ends, and its fleets are recalled to their stations.", "military", foeId);
        }
        foreach (var f in new[] { "campaign_open" }) w.WorldFlags.Remove(f);
        if (mine != null && CampaignTarget(w, mine) != null) w.WorldFlags.Add("campaign_open");
    }

    /// <summary>Loyalty drifts with pay, fuel, supply and the officers' regard (PolicySystem); under the refusal line the crews will not sail
    /// (MoveFleetCommand), under the mutiny line a hull deserts a turn.</summary>
    private void Loyalty(World w)
    {
        var mine = w.Protagonist?.HouseId;
        w.WorldFlags.Remove("fleet_mutinous"); w.WorldFlags.Remove("fleet_restive");
        foreach (var f in w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
        {
            if (World.Outsider(f.OwnerId) || f.Company.Length > 0) continue;   // a free company's crews are loyal to their pay
            var house = w.House(f.OwnerId); if (house == null) continue;
            int d = _rules.LoyaltyDrift;
            if (house.Treasury.Credits < 0) d -= _rules.LoyaltyUnpaid;
            if (w.Counter(FuelShortKey(f.OwnerId)) > 0) d -= 2;
            if (f.Supply < _rules.SupplyLow) d -= 2;
            int officers = PolicySystem.Approval(w, f.OwnerId, "officers");
            if (officers <= PolicySystem.Hostile) d -= 2; else if (officers >= PolicySystem.Loyal) d += 1;
            if (f.AdmiralId.Length > 0 && w.Char(f.AdmiralId) is { Alive: true } adm && adm.Flags.Contains(FrontFlag)) d += 1;   // crews love a commander who shares the line
            if (f.AdmiralId.Length > 0 && w.Char(f.AdmiralId) is { Alive: true } known && AcademySystem.Primus(known)) d += 1;   // and have heard of one who won the Lyceum
            f.Loyalty = Math.Clamp(f.Loyalty + d, 0, 100);
            if (f.Loyalty < _rules.LoyaltyMutiny && f.Strength > 1)
            {
                ShedHull(w, f); w.Log($"A hull of {f.Name} deserted: the crews have had enough of {house.Name}.");
                if (f.OwnerId == mine) { w.WorldFlags.Add("fleet_deserts"); }
            }
            if (f.OwnerId == mine) { if (f.Loyalty < _rules.LoyaltyMutiny) w.WorldFlags.Add("fleet_mutinous"); else if (f.Loyalty < _rules.LoyaltyRefuse) w.WorldFlags.Add("fleet_restive"); }
        }
    }

    /// <summary>The hulls a commander may lead without strain: the base plus the rank's allowance on the military track (any other track, the base alone).</summary>
    public int CommandCap(Character? c) => c == null ? int.MaxValue : _rules.CommandCapBase + (c.CareerTrack == "military" ? c.CareerRank : 0) * _rules.CommandCapPerRank + (AcademySystem.Primus(c) ? _rules.CommandCapPerRank : 0);

    /// <summary>The dominant stance of a house's fleets in a system: the largest fleet's.</summary>
    public static string StanceAt(World w, string houseId, string systemId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault()?.Stance ?? "line";
    /// <summary>Who has the edge: the line beats the press, the press beats the skirmish, the skirmish beats the line; boarding fights as the press.</summary>
    public static int StanceEdgeOf(string a, string b)
    {
        string A = a == "boarding" ? "press" : a, B = b == "boarding" ? "press" : b;
        if (A == B) return 0;
        return (A, B) switch { ("line", "press") => 1, ("press", "skirmish") => 1, ("skirmish", "line") => 1, _ => -1 };
    }

    public const int FuelReadinessLoss = 15, LayUpTurns = 6;
    public static string FuelShortKey(string houseId) => "fuel_short:" + houseId;

    /// <summary>Helium-3 the house's fleets burn this turn: one unit per <see cref="FleetRules.FuelHullsPerUnit"/> hull shares, rounded up
    /// (a hull at rest near home is one share, one under way or far off two); nothing under two hulls, nothing for the Lawless.</summary>
    /// <summary>Who pays a fleet's upkeep: its owner, except an office fleet, which the chair pays for (GDD §8) — the owner if there is no chair.</summary>
    public static string BilledTo(Fleet f, string? chairId) => f.Office && chairId != null ? chairId : f.OwnerId;
    public int FuelBill(World w, string houseId) => FuelBillFor(w, houseId, _rules.FuelHullsPerUnit);
    /// <summary>The same with fleets to come as the year turns (the provinces' levies, at rest where they muster): for the year ahead.</summary>
    public int FuelBill(World w, string houseId, IReadOnlyList<(int Hulls, string SystemId)> coming) => FuelBillFor(w, houseId, _rules.FuelHullsPerUnit, coming);
    /// <summary>How the fuel stands against the years ahead (docs/MILITARY.md, "A forecast of fuel"): what is in the tanks, what the
    /// fleets burn a year, and what the house's accounts leave of helium-3 a year once that is burned (the year's net). <c>Years</c> is
    /// how many whole years the tanks last at that rate; -1 when they do not run down at all.</summary>
    public sealed record FuelOutlook(int InTanks, int Burned, int BroughtUp, int Years, string Says)
    {
        /// <summary>What the standing orders buy (more than nought) or sell (less) of it in the year.</summary>
        public int ByOrders { get; init; }
        /// <summary>What else moves it: a deal's deliveries in or out, a work that takes it.</summary>
        public int Other { get; init; }
        /// <summary>The year's change in the tanks: what comes up, the orders and the rest, less what is burned. The top bar's figure.</summary>
        public int Net => BroughtUp + ByOrders + Other - Burned;
    }
    /// <summary>What a house's helium-3 does in a year beside what its fleets burn (the economic player's E-12: "none comes up and 1 is
    /// burned: 7 short each year" while the skimmers brought up 15 and a standing order sold them): what comes up from its skimmers, claims
    /// and worlds, what its standing orders buy (more than nought) or sell (less), and what else moves it (a deal, a work).</summary>
    public readonly record struct FuelFlow(int BroughtUp, int ByOrders, int Other)
    {
        /// <summary>The flow of a house known only by its net a year after the fleets have burned: what comes up is that and the burn.</summary>
        public static FuelFlow FromNet(int burned, int netAYear) { int up = Math.Max(0, burned + netAYear); return new FuelFlow(up, 0, netAYear + burned - up); }
    }
    public static FuelOutlook Outlook(int inTanks, int burnedAYear, int netAYear) => Outlook(inTanks, burnedAYear, FuelFlow.FromNet(Math.Max(0, burnedAYear), netAYear));
    /// <summary>The one fuel outlook (docs/MONEY.md, "Every credit named"): the panel on Military, the alert, the marshal, the staff's
    /// estimate and the top bar's helium-3 all say this. The tanks run dry only when what the fleets burn is more than comes up and is
    /// bought; a sale sells what is held, and while what comes up covers the fleets the sale empties nothing they need.</summary>
    public static FuelOutlook Outlook(int inTanks, int burned, FuelFlow flow)
    {
        burned = Math.Max(0, burned);
        int up = Math.Max(0, flow.BroughtUp), net = up + flow.ByOrders + flow.Other - burned;
        int forFleets = up + Math.Max(0, flow.ByOrders) + flow.Other - burned;   // what is left for the fleets, a sale left out
        var parts = new List<string> { up > 0 ? $"{up} {Counted.Come(up)} up a year" : "none comes up" };
        if (flow.ByOrders < 0) parts.Add($"your standing order sells {-flow.ByOrders}");
        if (flow.ByOrders > 0) parts.Add($"your standing order buys {flow.ByOrders}");
        if (flow.Other > 0) parts.Add($"{flow.Other} {Counted.Come(flow.Other)} in by your deals");
        if (flow.Other < 0) parts.Add($"{-flow.Other} {(flow.Other == -1 ? "goes" : "go")} to your works and deals");
        parts.Add(burned > 0 ? $"{burned} {Counted.Are(burned)} burned" : "nothing is burning it");
        string said = $"{inTanks} in the tanks · {string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";
        int years = -1; string end;
        if (net > 0) end = $"the tanks fill by {net} a year";
        else if (net == 0) end = "the tanks hold level";
        else if (forFleets >= 0) end = $"the tanks fall by {-net} this year, all of it sold, and what comes up covers the fleets";
        else
        {
            years = inTanks / -net;
            end = $"{-net} short each year, " + (years == 0 ? "dry within the year" : years == 1 ? "dry in a year" : $"dry in {Counted.Years(years)}");
        }
        return new FuelOutlook(inTanks, burned, up, years, $"{said}: {end}") { ByOrders = flow.ByOrders, Other = flow.Other };
    }

    public static int FuelBillFor(World w, string houseId, int hullsPerUnit, IReadOnlyList<(int Hulls, string SystemId)>? coming = null)
    {
        if (World.Outsider(houseId)) return 0;
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId && Burns(f) && !OnTheRation(w, f)).ToList();   // the state's bunkers fuel the office fleets and the Senate's war beyond, a hull laid up burns nothing, and a free company fuels itself
        int hulls = fleets.Sum(f => f.Strength) + (coming?.Sum(c => c.Hulls) ?? 0);
        int shares = fleets.Sum(f => Shares(w, f)) + (coming?.Sum(c => SharesAt(w, houseId, c.SystemId, c.Hulls)) ?? 0);
        return hulls < FuelLeastHulls ? 0 : (shares + hullsPerUnit - 1) / Math.Max(1, hullsPerUnit);
    }

    /// <summary>A fleet's shares of the year's fuel bill (docs/MILITARY.md, "Fuel"): its hulls times <see cref="FuelWeight"/>; but in port,
    /// at rest at a world of its house, two hulls make a share, rounded up (round 1, J-19: a lower burn at rest).</summary>
    public static int Shares(World w, Fleet f) => InPort(w, f) ? (f.Strength + 1) / 2 : f.Strength * FuelWeight(w, f);
    /// <summary>The shares <paramref name="hulls"/> would be at rest in <paramref name="systemId"/>: in port half a share a hull, near home
    /// one, further off two.</summary>
    public static int SharesAt(World w, string houseId, string systemId, int hulls) => Port(w, houseId, systemId) ? (hulls + 1) / 2 : hulls * FuelWeightAt(w, houseId, systemId, false);
    /// <summary>At rest at a world of its house, where its own tanks and crews are: the lower burn at rest.</summary>
    public static bool InPort(World w, Fleet f) => !f.IsAway && !f.Moving && Port(w, f.OwnerId, f.SystemId);
    private static bool Port(World w, string houseId, string systemId) => systemId.Length > 0 && w.Holdings.Values.Any(h => h.OwnerId == houseId && h.SystemId == systemId);

    /// <summary>The Senate's ration (round 1, J-19): a fleet of a house of the Reach sent on the Reach's own war beyond (one the Senate voted
    /// or the nation began, not one house's own): on an expedition against that nation, or lying in or bound for a system beyond the
    /// Reach while such a war stands. The state's bunkers fuel it, as they do the office fleets.</summary>
    public static bool OnTheRation(World w, Fleet f)
    {
        if (!w.OfTheReach(f.OwnerId) || !Burns(f)) return false;
        if (f.IsAway) return w.Nation(f.Away) is { AtWar: true, WarOf.Length: 0 };
        return RationAt(w, f.OwnerId, f.SystemId) || (f.Moving && RationAt(w, f.OwnerId, f.DestinationId));
    }
    /// <summary>A fleet of the house lying in <paramref name="systemId"/> would be on the Senate's ration: a system beyond the Reach, while
    /// the Reach's own war with a nation on the map stands.</summary>
    public static bool RationAt(World w, string houseId, string systemId) =>
        w.Galaxy is { } g && systemId.Length > 0 && w.OfTheReach(houseId) && g.RingOf(systemId) == Galaxy.Ring.Beyond && w.Nations.Any(n => n.AtWar && n.WarOf.Length == 0 && n.OnMap);

    // ---------------- the helium depot (round 1, J-19) ----------------

    public const string DepotId = "helium_depot", DepotKeyPrefix = "helium_depot:", DepotLaidInCounter = "helium_laid_in", DepotDrawnCounter = "helium_drawn", DepotOwnCounter = "helium_laid_in_own";
    /// <summary>The fuel line's word on depots (round 2, I-12: "nothing on the fuel line says a depot exists"): what one does, and how many the
    /// house has and what they hold.</summary>
    public static string DepotSays(World w, string houseId)
    {
        int n = Depots(w, houseId), stock = DepotStock(w, houseId);
        string what = $"A helium depot on a world of yours stores a unit of helium-3 a year at peace, up to {DepotHolds}. {DepotFills}";
        return n == 0 ? what + " None is built." : $"{what} {Counted.Of(n, "depot")} built, holding {stock} of {n * DepotHolds}.";
    }
    /// <summary>Where a depot's helium-3 comes from and when it is burned, in plain words (the QA pass of year 12: "from your own beyond a
    /// year's burning or bought while it is cheap" was hard to read).</summary>
    public const string DepotFills = "It takes the helium-3 you have beyond a year's fuel, or buys it while the price is low, and your fleets burn it first in war.";
    /// <summary>The same for a building's line: "stores 1 helium-3 a year at peace, up to 6: what you have beyond a year's fuel, or bought
    /// while the price is low; your fleets burn it first in war".</summary>
    public static string DepotDoes => $"stores {DepotLaysIn} helium-3 a year at peace, up to {DepotHolds}: what you have beyond a year's fuel, or bought while the price is low; your fleets burn it first in war";
    /// <summary>What a depot holds, what it lays in a year, the dearest it buys at (in the hundred of the good's base price), and the
    /// credits it leaves in the treasury.</summary>
    public const int DepotHolds = 6, DepotLaysIn = 1, DepotCheapPct = 120, DepotFloor = 20;
    public static string DepotKey(string houseId) => DepotKeyPrefix + houseId;
    /// <summary>The helium-3 a house has laid in at its depots: kept apart from the tanks, and burned first in war.</summary>
    public static int DepotStock(World w, string houseId) => w.Counter(DepotKey(houseId));
    public static int Depots(World w, string houseId) => w.Holdings.Values.Count(h => h.OwnerId == houseId && h.Buildings.Contains(DepotId));
    /// <summary>A house at war with a house of the Reach or a nation: its depots lay nothing in, and its fleets burn from them first.</summary>
    public static bool AtWarAny(World w, string houseId) => w.EnemiesOf(houseId).Any();

    /// <summary>At peace each depot lays in <see cref="DepotLaysIn"/> unit a year, up to <see cref="DepotHolds"/> a depot, and keeps it
    /// apart from the tanks for a war: first from the house's own helium-3, what its skimmers have brought up beyond a year's burning
    /// (round 2, I-12: "the depot should store my own skimmers' yield"), then, while helium-3 is cheap (at most <see cref="DepotCheapPct"/>
    /// in the hundred of its base price), bought on the Exchange at the year's price.</summary>
    private void LayIn(World w, House house)
    {
        if (AtWarAny(w, house.Id)) return;
        int depots = Depots(w, house.Id); if (depots == 0) return;
        int units = Math.Min(depots * DepotLaysIn, depots * DepotHolds - DepotStock(w, house.Id)); if (units <= 0) return;
        int own = Math.Min(units, Math.Max(0, house.Treasury.Helium3 - FuelBill(w, house.Id)));
        if (own > 0)
        {
            house.Treasury.Helium3 -= own; units -= own;
            w.WorldCounters[DepotKey(house.Id)] = DepotStock(w, house.Id) + own;
            w.WorldCounters[DepotLaidInCounter] = w.Counter(DepotLaidInCounter) + own;
            w.WorldCounters[DepotOwnCounter] = w.Counter(DepotOwnCounter) + own;
        }
        if (units <= 0 || Trade == null) return;
        if (Trade.Market.Good(Resource.Helium3) is not { } he3 || MarketSystem.PriceOf(w, Trade.Market, Resource.Helium3) > he3.Base * DepotCheapPct / 100.0) return;
        var q = MarketSystem.QuoteBuy(w, Trade, house.Id, Resource.Helium3, units);
        if (q.Refusal != null || house.Treasury.Credits - q.Credits < DepotFloor) return;
        long was = house.Treasury.Total;
        if (!MarketSystem.Buy(w, Trade, house.Id, Resource.Helium3, units)) return;
        Presentation.TurnStages.NoteSince(w, house, $"{Counted.Of(units, "unit")} of helium-3 laid in at your {(depots == 1 ? "depot" : "depots")}, bought on the Exchange", was);
        house.Treasury.Helium3 -= units;
        w.WorldCounters[DepotKey(house.Id)] = DepotStock(w, house.Id) + units;
        w.WorldCounters[DepotLaidInCounter] = w.Counter(DepotLaidInCounter) + units;
    }

    /// <summary>Does this fleet burn its house's helium-3? Not an office fleet, a laid-up one, or a free company (nor one on the Senate's
    /// ration, <see cref="OnTheRation"/>, which needs the world to tell).</summary>
    public static bool Burns(Fleet f) => !f.Office && !f.LaidUp && f.Company.Length == 0;
    /// <summary>What a hull of this fleet counts toward the fuel bill (docs/MILITARY.md, "Fuel"): one at rest within two lanes of a world
    /// of its house, two abroad or lying further off; under way, one and one more for each jump it makes in the year (two for a year of one
    /// jump or less), so that the fuel of a voyage is by its jumps, not its years. <see cref="FuelWeightAt"/> is the same for a place and a
    /// state at rest or under way a jump a year.</summary>
    public static int FuelWeight(World w, Fleet f) => f.IsAway ? FuelAtSea : f.Moving ? FuelAtRest + Math.Max(1, f.Route.Count > 0 ? f.JumpsNext : 1) : FuelWeightAt(w, f.OwnerId, f.SystemId, false);
    public static int FuelWeightAt(World w, string houseId, string systemId, bool underWay) =>
        !underWay && systemId.Length > 0 && (w.Galaxy == null || NearHome(w, houseId, systemId)) ? FuelAtRest : FuelAtSea;
    /// <summary>A hull's share of the bill at rest near home and under way or far off.</summary>
    public const int FuelAtRest = 1, FuelAtSea = 2;

    /// <summary>A house whose tanks have run dry: its fleets ride at anchor (GDD §17 fuel). Counter <c>fuel_short:&lt;house&gt;</c> counts the turns.
    /// A navy of fewer than <see cref="FuelLeastHulls"/> hulls burns nothing, so dry tanks do not hold it either (playtest I9: "under two hulls a
    /// navy burns nothing" beside a one-hull navy that "cannot sail" for the tanks it does not need).</summary>
    public static bool Unfuelled(World w, string houseId) => w.Counter(FuelShortKey(houseId)) > 0 && (w.House(houseId)?.Treasury.Helium3 ?? 0) == 0 && BurningHulls(w, houseId) >= FuelLeastHulls;
    /// <summary>The fewest hulls that burn helium-3: under this a navy runs on scraps.</summary>
    public const int FuelLeastHulls = 2;
    /// <summary>The hulls the house fuels: not a free company, an office fleet, one laid up or one on the Senate's ration.</summary>
    public static int BurningHulls(World w, string houseId) => w.Fleets.Values.Where(f => f.OwnerId == houseId && Burns(f) && !OnTheRation(w, f)).Sum(f => f.Strength);
    /// <summary>The house's tanks are dry and a fleet it fuels is held by it (round 2, I-01: "'Your fleets cannot sail. The tanks are dry' while my
    /// only fleets are two free companies that keep and fuel themselves, and sail"): what the dry-tanks line, its alert and the marshal say.
    /// A free company, an office fleet, a fleet laid up or one on the Senate's ration is fuelled from elsewhere and is not held.</summary>
    public static bool DryTanks(World w, string houseId) => Unfuelled(w, houseId) && w.Fleets.Values.Any(f => f.OwnerId == houseId && Burns(f) && !OnTheRation(w, f));

    /// <summary>The fleet burns helium-3 (GDD §17 "fuel is the other thing you run out of"): paid in full the tanks are fine; short,
    /// readiness slides, the fleets cannot sail, and the player hears of it through <c>fuel_short</c>.</summary>
    private void Refuel(World w, House house, int need)
    {
        string key = FuelShortKey(house.Id); bool mine = house.Id == w.Protagonist?.HouseId;
        int stock = DepotStock(w, house.Id);
        if (stock > 0 && need > 0 && (AtWarAny(w, house.Id) || house.Treasury.Helium3 < need))
        {   // in war, or with the tanks short, the fleets burn what the depots laid in at peace first (round 1, J-19)
            int take = Math.Min(stock, need); need -= take;
            if (stock - take > 0) w.WorldCounters[DepotKey(house.Id)] = stock - take; else w.WorldCounters.Remove(DepotKey(house.Id));
            w.WorldCounters[DepotDrawnCounter] = w.Counter(DepotDrawnCounter) + take;
        }
        if (need == 0 || house.Treasury.Helium3 >= need)
        {
            house.Treasury.Helium3 -= need;
            if (w.WorldCounters.Remove(key) && mine) w.WorldFlags.Remove("fuel_short");
            return;
        }
        house.Treasury.Helium3 = 0;
        int turns = w.Counter(key) + 1; w.WorldCounters[key] = turns;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.Company.Length == 0)) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - FuelReadinessLoss); ReadinessBook.Note(w, f, ReadinessBook.Fuel, was); }
        if (mine) w.WorldFlags.Add("fuel_short");
        if (turns == 1) w.Log($"The tanks of {house.Name} ran dry: its fleets rode at anchor for want of helium-3 ({need} a year).");
        else if (turns % LayUpTurns == 0)   // a navy dry for years is laid up a hull at a time: fewer mouths, a smaller bill, a way back
        {
            var victim = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.Strength > 0 && f.Company.Length == 0).OrderBy(f => f.Readiness).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (victim != null)
            {
                if (victim.Ships.Count > 0) { var cls = victim.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key; victim.Ships[cls] -= 1; if (victim.Ships[cls] == 0) victim.Ships.Remove(cls); victim.Recount(); if (victim.Ships.Count == 0) victim.Strength = 0; }
                else victim.Strength -= 1;
                if (victim.Strength <= 0) { w.Fleets.Remove(victim.Id); w.Intel.Remove(victim.Id); }
                w.WorldCounters["laid_up"] = w.Counter("laid_up") + 1;
                w.Log($"Dry these {Counted.Years(turns)}, {house.Name} laid up a hull of {victim.Name} for want of helium-3.");
            }
        }
    }

    /// <summary>Credits a house is allowed to owe before its unpaid crews start walking (GDD §17 "the one you run out of").</summary>
    public const int DesertionDebt = 20;
    public const int UnpaidReadinessLoss = 10;
    public const string DesertionsCounter = "desertions";

    /// <summary>An insolvent house cannot pay its crews: readiness slides, and past <see cref="DesertionDebt"/> one hull a turn
    /// slips away from the least-ready fleet. Debt is therefore self-limiting — a fleet shrinks until its upkeep is payable —
    /// and the chronicle says why the picket thinned.</summary>
    private void Desert(World w, House house)
    {
        if (house.Treasury.Credits >= 0) return;
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.Company.Length == 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();   // a free company is paid by its own reckoning
        if (fleets.Count == 0) return;
        foreach (var f in fleets) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - UnpaidReadinessLoss); ReadinessBook.Note(w, f, ReadinessBook.Unpaid, was); }
        if (house.Treasury.Credits > -DesertionDebt) return;

        var victim = fleets.OrderBy(f => f.Readiness).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        if (victim.Ships.Count > 0)
        {
            var cls = victim.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
            victim.Ships[cls] -= 1;
            if (victim.Ships[cls] == 0) victim.Ships.Remove(cls);
            victim.Recount();
            if (victim.Ships.Count == 0) victim.Strength = 0;
        }
        else victim.Strength -= 1;
        w.WorldCounters[DesertionsCounter] = w.Counter(DesertionsCounter) + 1;
        if (victim.Strength <= 0)
        {
            w.Fleets.Remove(victim.Id); w.Intel.Remove(victim.Id);
            w.Log($"Unpaid for too long, the last crews of {victim.Name} desert; {house.Name} had no fleet left there.");
        }
        else w.Log($"Unpaid crews desert {victim.Name}: {house.Name} owed {Money.Held(house.Treasury).TrimStart('−', '-')} credits it did not have.");
    }

    /// <summary>A fleet on a route of several stops comes to one (docs/MILITARY.md, "Orders and waypoints"): it sails on to the next if it
    /// may. A fleet that came somewhere else (a retreat, a recall) has its route struck out; so does one that finds an enemy's fleet at the
    /// stop (it holds there to fight), or cannot go on (no lane, dry tanks, crews that will not sail). The chronicle says which.</summary>
    private void SailOn(World w, Fleet f)
    {
        if (f.Waypoints.Count == 0) return;
        if (f.Waypoints[0] != f.SystemId) { f.Waypoints.Clear(); return; }
        f.Waypoints.RemoveAt(0);
        if (f.Waypoints.Count == 0) return;
        string next = f.Waypoints[0], here = w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId, there = w.Galaxy?.System(next)?.Name ?? next;
        int hops = w.Galaxy!.Hops(f.SystemId, next, Commands.MoveFleetCommand.Barred(w, f.OwnerId));
        string? why = w.Fleets.Values.Any(x => x.SystemId == f.SystemId && !x.Moving && x.OwnerId != f.OwnerId && w.AtWar(x.OwnerId, f.OwnerId)) ? "finds the enemy there and holds to fight"
            : hops <= 0 ? $"finds no way on to {there}" : Unfuelled(w, f.OwnerId) && Burns(f) ? "has dry tanks and cannot sail on" : f.Loyalty < _rules.LoyaltyRefuse || f.LaidUp ? "has crews that will not sail on" : null;
        if (why != null) { f.Waypoints.Clear(); w.Log($"{f.Name} came to {here} and {why}: the rest of its route was struck out."); return; }
        SetCourse(w, f, next, _rules);   // the next leg at the pace, from the month it came to this stop
        w.Log($"{f.Name} came to {here} and sailed on for {there} ({Counted.Jumps(hops)}).");
    }

    /// <summary>A squadron founded by the yard (RaiseFleetCommand.Join), its id and the system it was founded in: "new_squadron:{id}@{system}".</summary>
    public const string NewSquadronFlag = "new_squadron:";
    /// <summary>New hulls join the fleet in port (docs/ALIVE_PLAN.md, item 3; the persona playtest, round 5: "new hulls sat as squadrons of
    /// one beside my fleet"): a squadron the yard founded because the house's fleet was away, still lying where it was launched, is folded
    /// into the greatest fleet of the house in commission that lies there too, once one does, and its admiral, if it was given one, serves
    /// under that fleet's. One the house sent elsewhere or laid up is its own, and the mark goes.</summary>
    public static void GatherNew(World w)
    {
        foreach (var flag in w.WorldFlags.Where(x => x.StartsWith(NewSquadronFlag, StringComparison.Ordinal)).OrderBy(x => x, StringComparer.Ordinal).ToList())
        {
            int at = flag.LastIndexOf('@'); string id = at > 0 ? flag[NewSquadronFlag.Length..at] : flag[NewSquadronFlag.Length..], where = at > 0 ? flag[(at + 1)..] : "";
            if (!w.Fleets.TryGetValue(id, out var fresh) || fresh.Moving || fresh.LaidUp || fresh.IsAway || fresh.SystemId != where) { w.WorldFlags.Remove(flag); continue; }
            if (InBattle(w, fresh) != null) continue;
            var into = w.Fleets.Values.Where(f => f.Id != id && f.OwnerId == fresh.OwnerId && !f.Office && f.LevyOf.Length == 0 && f.Company.Length == 0 && !f.Moving && !f.LaidUp && !f.IsAway && f.SystemId == where && InBattle(w, f) == null)
                .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (into == null) continue;
            int hulls = fresh.Strength; string place = w.Galaxy?.System(where)?.Name ?? where;
            Commands.MergeFleetsCommand.Fold(w, fresh, into); w.WorldFlags.Remove(flag);
            if (into.OwnerId == w.Protagonist?.HouseId) w.Tell("info", $"The {(hulls == 1 ? "new hull" : $"{Counted.Word(hulls)} new hulls")} at {place} {(hulls == 1 ? "joins" : "join")} {into.Name}, now {Counted.Hulls(into.Strength)}.", "military", "");
        }
    }

    private static void Arrive(World w, Fleet f, string season = "")
    {
        f.ArrivedTurn = w.Turn; string when = season.Length > 0 ? $" in the {season}" : "";
        string? owner = TerritoryOwner(w, f.SystemId);
        var sys = w.Galaxy!.System(f.SystemId);
        if (f.OwnerId == PirateSystem.HouseId)   // raiders roam every turn; the chronicle hears of them only when they reach someone's world
        {
            if (owner != null && w.PlanetHolder(f.SystemId) == owner) w.Log($"{f.Name} prowl {sys?.Name ?? f.SystemId}, {w.House(owner)?.Name ?? owner}'s world lay under their guns.");
            return;
        }
        if (owner != null && owner != f.OwnerId)
        {
            w.WorldCounters[IncursionsCounter] = w.Counter(IncursionsCounter) + 1;
            w.WorldFlags.Add(IncursionFlag(owner));
            w.Log($"{Commands.FleetNames.Whose(w, f)} arrived at {sys?.Name ?? f.SystemId}{when}, in {Counted.Whose(w.House(owner)?.Name ?? owner)} space.");
            if (owner == w.Protagonist?.HouseId) w.Tell(w.AtWar(owner, f.OwnerId) ? "warn" : "info", $"{Commands.FleetNames.Whose(w, f)} ({Counted.Hulls(f.Strength)}) has come into your space at {sys?.Name ?? f.SystemId}" + (w.AtWar(owner, f.OwnerId) ? ": you are at war with it" : ". You are not at war with it"), "galaxy:" + f.SystemId, f.OwnerId);
        }
        else w.Log($"{f.Name} arrived at {sys?.Name ?? f.SystemId}{when}.");
    }

    /// <summary>A house asked to take its fleet out of another's space is not sent back to stand over it for this many years.</summary>
    public const int AskedOffYears = 5;
    /// <summary>The head of a fleet's house obliges a request to leave when they think at least this well of the one who asks.</summary>
    public const int ObligesAt = -20;
    public static string AskedOffKey(string fleetHouse, string askerHouse) => $"asked_off:{fleetHouse}:{askerHouse}";

    /// <summary>What a fleet of another house is doing where it lies, as the house whose space it is in would be told
    /// (docs/PLAYTHROUGH.md, War and peace: "neutral fleets over your world: what they are doing").</summary>
    public static string Doing(World w, Fleet f, string viewer)
    {
        string owner = w.House(f.OwnerId)?.Name ?? f.OwnerId; int years = Math.Max(0, w.Turn - f.ArrivedTurn);
        string lain = f.Moving ? "" : years <= 0 ? " It came this year." : $" It has lain here {Counted.Years(years)}.";
        if (f.OwnerId == PirateSystem.HouseId) return "Raiders: they take what passes and the yield of the world they sit over." + lain;
        if (w.AtWar(viewer, f.OwnerId))
        {
            var siege = w.Sieges.Values.FirstOrDefault(s => s.BesiegerId == f.OwnerId && w.Holding(s.HoldingId)?.SystemId == f.SystemId);
            string company = f.Company.Length > 0 ? $" It is a free company in {owner}'s pay." : f.HiredFrom.Length > 0 ? $" It is a company hired from {w.House(f.HiredFrom)?.Name ?? f.HiredFrom}, in {owner}'s pay." : "";
            return (siege != null ? $"At war with you, and besieging {w.Holding(siege.HoldingId)?.Name}: {siege.Turns} of {siege.Required} years spent." : "At war with you.") + company + lain;
        }
        if (f.Office) return $"The Reach's own squadron, under {owner}'s colours while it holds the office." + lain;
        if (f.HiredFrom.Length > 0) return $"A company hired from {w.House(f.HiredFrom)?.Name ?? f.HiredFrom}, in {owner}'s pay." + lain;
        if (f.Company.Length > 0) return $"A free company, in {owner}'s pay." + lain;
        if (f.LevyOf.Length > 0) return $"A levy of {w.House(f.LevyOf)?.Name ?? f.LevyOf}, called out by {owner}." + lain;
        string why = f.Errand.Length > 0 ? $"It came {f.Errand}." : $"{owner} has given no reason for it.";
        return $"Not at war with you. {why}{lain} It does not besiege or blockade: only a house at war with you can.";
    }

    public static string? TerritoryOwner(World w, string systemId)
    {
        if (w.PlanetHolder(systemId) is { Length: > 0 } holder) return holder;   /* a system is the space of whoever holds its world; a claim or a station there does not outvote the world */
        var owners = w.Holdings.Values.Where(h => h.SystemId == systemId)
            .GroupBy(h => h.OwnerId).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key).ToList();
        return owners.Count == 0 ? null : owners[0];
    }

    /// <summary>The hulls a house has in commission: what it is counted as having wherever strength is weighed. Hulls laid up are not in it.</summary>
    public static int StrengthOf(World w, string houseId) => w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.LaidUp).Sum(f => f.Strength);
    /// <summary>Why a laid-up fleet may not be given an order that needs crews, or null.</summary>
    public static string? LaidUpRefusal(Fleet f) => f.LaidUp ? "it is laid up, with no crews aboard: put it back in commission first" : null;
    public static int StrengthAt(World w, string houseId, string systemId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId).Sum(f => f.Strength);

    /// <summary>Characters commanding a fleet carry the <c>admiral</c> flag so content can bind "the admiral".</summary>
    public static void RefreshAdmiralFlags(World w)
    {
        var admirals = w.Fleets.Values.Select(f => f.AdmiralId).Where(a => a.Length > 0).ToHashSet();
        foreach (var c in w.Characters.Values)
        {
            if (admirals.Contains(c.Id) && c.Alive) c.Flags.Add(AdmiralFlag); else c.Flags.Remove(AdmiralFlag);
        }
        StandDownTheMarried(w);
        foreach (var f in w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal)) if (f.AdmiralId.Length > 0 && w.Char(f.AdmiralId) is not { Alive: true }) Succeed(w, f);
        // captains: a dead one leaves the post, one made an admiral has left it, and nobody is captain of two fleets or of another house's
        var flags = w.Fleets.Values.Select(f => f.AdmiralId).Where(a => a.Length > 0).ToHashSet(); var captains = new HashSet<string>();
        foreach (var f in w.Fleets.Values.Where(f => f.CaptainId.Length > 0).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            var c = w.Char(f.CaptainId);
            if (c is not { Alive: true } || flags.Contains(c.Id) || (c.HouseId != f.OwnerId && c.HouseId != f.HiredFrom && !ServiceSystem.CommandedBy(w, f, c.HouseId)) || !captains.Add(c.Id)) f.CaptainId = "";
        }
    }

    /// <summary>Someone married into the house their own is at war with takes no command against it ("my wife is the enemy admiral, and nobody
    /// says a word": the price trend, 2026-12-24). The head of a house is spared nothing.</summary>
    public static bool MarriedToTheEnemy(World w, Character c) =>
        DynastySystem.Spouse(w, c) is { Alive: true } s && s.HouseId != c.HouseId && w.Wars.Any(x => x.Ended == 0 && x.Between(c.HouseId, s.HouseId)) && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id != c.Id;

    /// <summary>Those who hold a command of the other houses' fleets and are married to the enemy lay it down, before any battle is joined.</summary>
    public static void StandDownTheMarried(World w)
    {
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId != w.Protagonist?.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            if (AdmiralOf(w, f) is { } a && MarriedToTheEnemy(w, a))
            {
                f.AdmiralId = ""; a.Flags.Remove(AdmiralFlag); var with = DynastySystem.Spouse(w, a)!;
                w.Log($"{a.Name} laid down the command of {f.Name}. {Pronoun.HeCap(a)} would not fight the house of {with.Name}, {Pronoun.His(a)} {(with.Sex == "female" ? "wife" : "husband")}.");
            }
            if (CaptainOf(w, f) is { } cap && MarriedToTheEnemy(w, cap)) f.CaptainId = "";
        }
    }

    /// <summary>A fleet whose admiral is dead (round 1, J-09: "the dead admiral's fleet sat with 'no admiral' until I did"): its captain,
    /// the second, has the command as the rules already have it, and the card says so; with no captain to take it, the player's house is
    /// told at once, with the way to name an admiral, rather than finding the fleet leaderless later.</summary>
    private static void Succeed(World w, Fleet f)
    {
        var dead = w.Char(f.AdmiralId); f.AdmiralId = "";
        if (f.OwnerId != w.Protagonist?.HouseId || f.Company.Length > 0) return;
        if (CaptainOf(w, f) is { } cap && cap.Alive && !Captive(cap)) return;   // the captain commands (Commander)
        w.Tell("warn", $"{f.Name} has lost its admiral, {dead?.Name ?? "who is dead"}, and has no captain to take the command. Name an admiral (Military, the fleet's row: click where its admiral would be) or it fights at 85 in a hundred", "military", f.Id);
    }

    // ---------------- captains (docs/MILITARY.md, "Commanding a navy") ----------------

    /// <summary>The lowest rank of the naval service that may be a fleet's captain: Lieutenant (Cadet 0, Ensign 1, Lieutenant 2).</summary>
    public const int CaptainRank = 2;
    /// <summary>A captain adds a point of readiness a year at anchor for each point of discipline, up to this; and keeps back a point
    /// of what a year under way wears off for every two points, up to <see cref="CaptainHoldsMax"/>.</summary>
    public const int CaptainDrillsMax = 5, CaptainHoldsMax = 3;
    /// <summary>What a captain's gunnery adds to how the fleet fights under its admiral, a point, and at most.</summary>
    public const double CaptainGunnery = 0.01, CaptainGunneryMax = 0.06;

    public static Character? AdmiralOf(World w, Fleet f) => f.AdmiralId.Length > 0 && w.Char(f.AdmiralId) is { Alive: true } c ? c : null;
    public static Character? CaptainOf(World w, Fleet f) => f.CaptainId.Length > 0 && w.Char(f.CaptainId) is { Alive: true } c ? c : null;
    public static int CaptainDrills(World w, Fleet f) => CaptainOf(w, f) is { } c ? Math.Clamp(c.Skill("discipline"), 0, CaptainDrillsMax) : 0;
    public static int CaptainHolds(World w, Fleet f) => CaptainOf(w, f) is { } c ? Math.Clamp(c.Skill("discipline") / 2, 0, CaptainHoldsMax) : 0;

    /// <summary>Who commands the fleet in a fight: its admiral; its captain when it has no admiral; and when the admiral is wounded,
    /// whichever of the two would do the better by it. Null when it has neither.</summary>
    public static Character? Commander(World w, Fleet f)
    {
        var adm = AdmiralOf(w, f); var cap = CaptainOf(w, f);
        if (adm == null) return cap;
        if (cap == null || !adm.Flags.Contains(LifeSystem.WoundedChar)) return adm;
        return CommandFactor(cap) > CommandFactor(adm) ? cap : adm;
    }

    /// <summary>What a captain's gunnery adds while the admiral commands: nothing when the captain is the one commanding, since their
    /// gunnery is then counted as the commander's.</summary>
    public static double CaptainFactor(World w, Fleet f) =>
        CaptainOf(w, f) is { } c && Commander(w, f) != c ? 1 + Math.Min(CaptainGunneryMax, Math.Max(0, c.Skill("gunnery")) * CaptainGunnery) : 1.0;

    /// <summary>Why this person may not be the fleet's captain, or null: a living, grown member of the fleet's house, in the naval
    /// service at the rank of Lieutenant or above, who is admiral of nothing. The same rule for every house.</summary>
    public static string? CaptainRefusal(World w, Fleet f, Character? c)
    {
        if (c is not { Alive: true }) return "no one to appoint";
        if (f.LevyOf.Length > 0) return "a levy keeps the officers its own house gave it";
        if (c.HouseId != f.OwnerId && !ServiceSystem.CommandedBy(w, f, c.HouseId)) return $"{c.Name} is not of the house";   // a legate may bring a captain of their own house
        if (f.CaptainId == c.Id) return $"{c.Name} is its captain already";
        if (c.Age < DynastySystem.AgeOfMajority) return $"{c.Name} is {c.Age}: a captain is a grown officer, {DynastySystem.AgeOfMajority} or older";
        if (c.CareerTrack != "military") return $"{c.Name} is not in the naval service: a captain is an officer of the Navy, a Lieutenant or above";
        if (c.CareerRank < CaptainRank) return $"{c.Name} is not yet a Lieutenant: a captain is an officer of the Navy, a Lieutenant or above";
        if (c.Flags.Contains(LifeSystem.FrailChar)) return $"{c.Name} is too frail for the sea";
        if (w.Fleets.Values.Where(x => x.AdmiralId == c.Id).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault() is { } flag)
            return flag.Id == f.Id ? $"{c.Name} is its admiral: nobody is admiral and captain at once" : $"{c.Name} is admiral of {flag.Name}: nobody is admiral and captain at once";
        if (ChargeSystem.NoCommandSays(w, c) is { } away) return away;   // in exile, or a court's order, said before a year at home
        if (TriumphSystem.HomeRefusal(w, c) is { } home) return home;   // home for a triumph (docs/CAESAR.md)
        if (CaesarSystem.Barred(w, c)) return $"the Senate had {Pronoun.Him(c)} lay a command down";
        if (Captive(c)) return $"{c.Name} is a prisoner of war, and holds no command until the war is over";
        return null;
    }

    /// <summary>Where a fleet stands as a whole, in one line (docs/PLAYTHROUGH.md, Hard: "together they are a system"): in commission
    /// or laid up, in supply or not and why, who commands and who is captain, and its hulls against the commander's cap.</summary>
    public string Stands(World w, Fleet f)
    {
        string Sys(string id) => w.Galaxy?.System(id)?.Name ?? id;
        var parts = new List<string>();
        parts.Add(f.LaidUp ? $"Laid up at {Sys(f.SystemId)}: the hulls are kept and the crews paid off, at {_rules.LaidUpUpkeepPct} in a hundred of the keep."
            : f.IsAway ? "In commission, beyond the Reach."
            : f.Moving ? $"In commission at {Sys(f.SystemId)}, under way and {ArrivalSays(w, f, _rules)}."
            : $"In commission at {Sys(f.SystemId)}{(f.Orders == "hold" && Holds(w, f) ? ", holding the system: an enemy fleet that comes into it is stopped there and must fight" : "")}.");
        if (f.IsAway) parts.Add($"Its supply ({f.Supply}) is the expedition's own, and falls each season abroad.");
        else if (KeepsItself(f)) parts.Add($"In supply ({f.Supply}): a free company keeps and feeds itself out of its pay, wherever it lies.");
        else if (w.Galaxy != null && f.OwnerId != PirateSystem.HouseId)
        {
            string at = f.Moving ? f.DestinationId : f.SystemId; string where = f.Moving ? " where it is bound" : "";
            string? why = SupplyWhy(w, f.OwnerId, at) ?? (f.Office && ByTheCapital(w, at) ? $"the capital feeds the Reach's own squadron within {Counted.Lanes(_rules.SupplyRange)} of it" : null);
            parts.Add(why != null ? $"In supply{where} ({f.Supply}): {why}."
                : $"Out of supply{where} ({f.Supply}, falling {(NearHome(w, f.OwnerId, at) ? _rules.SupplyDrainNear : _rules.SupplyDrain) / (Tender(f) ? 2 : 1)} a year{(Tender(f) ? ", halved by its supply ship" : "")}): no holding of the house is in the system, no world of it within {Counted.Lanes(_rules.SupplyRange)}, no supply depot within {_rules.DepotRange}, and no campaign's object within {_rules.CampaignRange}.");
        }
        var adm = AdmiralOf(w, f); var cap = CaptainOf(w, f); var cmd = Commander(w, f);
        var company = adm == null && cap == null && f.Company.Length > 0 && w.FreeCompanies.TryGetValue(f.Company, out var fc) ? fc : null;
        parts.Add(company != null ? $"{(company.Captain.Length > 0 ? company.Captain : "The company's own captain")} commands it, as the company's captain: it fights at {company.CaptainFactor * 100:0} in a hundred for the captain's skill."
            : adm == null && cap == null ? "It has no admiral and no captain: it fights at 85 in a hundred."
            : adm == null ? $"It has no admiral: its captain, {cap!.Name}, commands."
            : cmd != adm ? $"{adm.Name}, its admiral, is wounded: the captain, {cap!.Name}, commands."
            : $"{adm.Name} commands as admiral{(adm.Flags.Contains(LifeSystem.WoundedChar) ? ", wounded" : "")}{(cap != null ? $", with {cap.Name} as captain" : "; it has no captain")}.");
        if (cmd != null)
        {
            int limit = CommandCap(cmd);
            parts.Add(f.Strength <= limit ? $"{Counted.Hulls(f.Strength)} against a cap of {limit}."
                : $"{Counted.Hulls(f.Strength)} against a cap of {limit}: {f.Strength - limit} more than {cmd.Name} leads without strain, and it fights at {_rules.OverCapPenalty * 100:0} in a hundred.");
        }
        else parts.Add(company != null ? $"{Counted.Hulls(f.Strength)}, the company's own." : $"{Counted.Hulls(f.Strength)}, and nobody whose cap they would strain.");
        return string.Join(" ", parts);
    }

    /// <summary>Why a system is in a house's supply, or null when it is not: the nearest of the reasons <see cref="InSupply"/> counts.</summary>
    public string? SupplyWhy(World w, string houseId, string systemId)
    {
        var g = w.Galaxy; if (g == null) return null;
        (int d, string says)? best = null;
        foreach (var h in w.HoldingsOf(houseId).Where(h => h.SystemId.Length > 0).OrderByDescending(h => h.IsPlanet).ThenBy(h => h.Id, StringComparer.Ordinal))
        {
            int reach = SupplyReach(w, h); bool depot = h.Buildings.Contains("supply_depot") || (h.IsPlanet && SystemWorks.Any(w) && SystemWorks.Depot(w, _catalog, h.SystemId));
            int d = h.SystemId == systemId ? 0 : g.Hops(h.SystemId, systemId);
            if (d < 0 || (d == 0 && h.SystemId != systemId) || (d > 0 && d > reach)) continue;
            if (best != null && best.Value.d <= d) continue;
            string what = h.IsPlanet ? "a world of the house" : HoldingKind(h) + " of the house";
            best = (d, d == 0 ? $"it lies at {h.Name}, {what}" : depot ? $"the supply depot at {h.Name} is {Counted.Lanes(d)} off, and a depot reaches {_rules.DepotRange}" : $"{h.Name}, {what}, is {Counted.Lanes(d)} off");
        }
        if (best != null) return best.Value.says;
        var target = CampaignTarget(w, houseId);
        if (target != null && (target == systemId || g.Hops(target, systemId) is > 0 and var cd && cd <= _rules.CampaignRange))
            return $"the campaign's object, {g.System(target)?.Name ?? target}, is {(target == systemId ? "here" : Counted.Lanes(g.Hops(target, systemId)) + " off")}, and a campaign feeds the fleets within {_rules.CampaignRange}";
        if (RoadSystem.Feeds(w, houseId, systemId) is { } by) return $"supply comes along the Great Road from {by.Name}, and will while the Road is open between";
        return null;
    }

    /// <summary>"the mining claim", "a station": what a holding that is not a world is called in a line about supply.</summary>
    private string HoldingKind(Holding h) => _catalog.Spec(h.Specialization)?.Name is { Length: > 0 } n ? "the " + Counted.Lower(n) : h.Id.Contains("claim", StringComparison.OrdinalIgnoreCase) ? "a claim" : "a station";

    /// <summary>Long wars grind: past the weariness threshold, every holding of a warring house grows restless each turn.</summary>
    public const int ExhaustionTurns = 12;   // a war between rivals with no battle this long ends in a white peace

    /// <summary>A war worn past the weariness threshold (<see cref="FleetRules.WarWearinessTurns"/> years, docs/MILITARY.md, "A decided
    /// war ends"): both sides' worlds grow restless, the side ahead will take its price for a peace rather than hold out for more, and
    /// a house at war with the player's sends its terms or sues.</summary>
    public bool Weary(World w, War war) => w.Turn - war.Since >= _rules.WarWearinessTurns;

    /// <summary>A house with nothing to fight a war with or for: no holding, no province on another's world, and no hull. A war with it
    /// ends (<see cref="WarWeariness"/>), and no rival declares one on it (the playtest of 2026-12, C13).</summary>
    public static bool Spent(World w, string houseId) =>
        !w.Holdings.Values.Any(h => h.OwnerId == houseId || h.Provinces.Any(p => p.HolderId == houseId)) && !w.Fleets.Values.Any(f => f.OwnerId == houseId && f.Strength > 0);

    /// <summary>The war between the same two houses that ended less than a year before <paramref name="war"/> began, or null: a peace
    /// broken as soon as it was made is said with the declaration (the playtest of 2026-12, C13: a white peace with House Lyle, then
    /// House Lyle at war again the same year, with nothing to say the peace was broken).</summary>
    public static War? PeaceBroken(World w, War war) =>
        w.PastWars.Where(p => p != war && p.Between(war.HouseA, war.HouseB) && p.Ended >= war.Since - 1 && p.Ended <= war.Since).OrderByDescending(p => p.Ended).FirstOrDefault();
    public static string PeaceBrokenSays(World w, War war) =>
        war.BrokeTruce > 0 && w.PastWars.Where(p => p != war && p.Between(war.HouseA, war.HouseB) && p.TruceUntil == war.BrokeTruce).OrderByDescending(p => p.Ended).FirstOrDefault() is { } t
            ? $" It breaks the peace made in year {t.EndedYear}. That peace bound both houses to a truce until year {war.BrokeTruce}, and {(w.House(war.TruceBrokenBy.Length > 0 ? war.TruceBrokenBy : war.HouseA)?.Name ?? "the house that broke it")} pays for breaking it: {TruceLegitimacy} legitimacy, and every house's head thinks {TruceRegard} the less of its head."
        : PeaceBroken(w, war) is { } p ? $" It breaks the peace made in year {p.EndedYear}." : "";

    private void WarWeariness(World w)
    {
        foreach (var war in w.Wars)
        {
            if (w.Turn - war.Since < _rules.WarWearinessTurns) continue;
            foreach (var h in w.Holdings.Values.Where(h => war.Involves(h.OwnerId))) h.Unrest = Math.Min(100, h.Unrest + 2);
        }
        // exhaustion (GAP §7 "wars are frequent and bloodless"): two rival houses that have not met in battle for twelve turns go home
        var player = w.Protagonist?.HouseId;
        // a war with nothing left in it (the playtest of 2026-12, C13: eight houses at war with a house that had no world and no hull,
        // and none of them fighting): a side with no holding, no province and no hull can neither be fought nor fight, and the war ends
        // as it stands, the player's as much as any
        foreach (var war in w.Wars.Where(x => (Spent(w, x.HouseA) || Spent(w, x.HouseB)) && !ThroneSystem.ForTheThrone(w, x.HouseA, x.HouseB)).ToList())
        {
            string spent = Spent(w, war.HouseA) ? war.HouseA : war.HouseB, other = spent == war.HouseA ? war.HouseB : war.HouseA;
            string Nm(string id) => w.House(id)?.Name ?? id;
            w.Log($"The war between {Nm(other)} and {Nm(spent)} was over: {Nm(spent)} had no world and no hull left to fight it with.");
            if (player != null && war.Involves(player)) w.Tell("info", $"The war between {Nm(other)} and {Nm(spent)} is over: {Nm(spent)} has no world and no hull left to fight it with.", "military", other == player ? spent : other);
            MakePeace(w, war.HouseA, war.HouseB, terms: false);
        }
        foreach (var war in w.Wars.Where(x => !x.Involves(player ?? "") && w.Turn - Math.Max(x.Since, x.LastBattleTurn) >= ExhaustionTurns).ToList())
        {
            w.Log($"The war between {w.House(war.HouseA)?.Name ?? war.HouseA} and {w.House(war.HouseB)?.Name ?? war.HouseB} ended in exhaustion; no fleet had met another in a dozen turns.");
            MakePeace(w, war.HouseA, war.HouseB, terms: false);
        }
    }

    public static HashSet<string> Watched(World w)
    {
        var set = new HashSet<string>();
        var house = w.Protagonist?.HouseId;
        if (w.Galaxy == null || house == null) return set;
        foreach (var s in w.Holdings.Values.Where(h => h.OwnerId == house && h.SystemId != "").Select(h => h.SystemId).Distinct().ToList())
        { set.Add(s); foreach (var n in w.Galaxy.Neighbors(s)) set.Add(n); }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house && !f.Moving && !f.IsAway)) { set.Add(f.SystemId); foreach (var n in w.Galaxy.Neighbors(f.SystemId)) set.Add(n); }
        return set;
    }

    public void UpdateIntel(World w)
    {
        var house = w.Protagonist?.HouseId;
        if (house == null) return;
        var ownSystems = w.Holdings.Values.Where(h => h.OwnerId == house).Select(h => h.SystemId).ToHashSet();
        var watched = Watched(w);
        // where the house itself stands it can see who is not there: an old report of a fleet that has gone is struck out, and an enemy the
        // house sailed to meet is said to have slipped away, and where to (the price trend, 2026-12-24: three fleets sent to a report a year old,
        // the mark still beside them, and "no battle was fought")
        var here = w.Fleets.Values.Where(f => f.OwnerId == house && !f.Moving && !f.IsAway).Select(f => f.SystemId).Concat(ownSystems).ToHashSet();
        var came = w.Fleets.Values.Where(f => f.OwnerId == house && !f.Moving && !f.IsAway && f.ArrivedTurn == w.Turn).Select(f => f.SystemId).ToHashSet();
        foreach (var f in w.Fleets.Values.OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            if (f.OwnerId == house) continue;
            if (w.Intel.TryGetValue(f.Id, out var last) && last.SystemId.Length > 0 && last.SystemId != f.SystemId && here.Contains(last.SystemId))
            {
                if (came.Contains(last.SystemId) && !World.Outsider(f.OwnerId) && w.AtWar(f.OwnerId, house))
                {
                    string Place(string id) => w.Galaxy?.System(id)?.Name ?? id; bool sighted = watched.Contains(f.SystemId);
                    w.Tell("warn", $"{NameOf(w, f)} had gone from {Place(last.SystemId)} before you came, so there was no battle. " +
                        (sighted ? $"It is at {Place(f.SystemId)} now{(f.Moving ? $", bound for {Place(f.DestinationId)}" : "")}." : last.BoundFor.Length > 0 && last.BoundFor != last.SystemId ? $"It was bound for {Place(last.BoundFor)} when it was last seen." : "Nobody there saw which way it went."), "military:near", f.Id);
                }
                w.Intel.Remove(f.Id);
            }
            bool seen = watched.Contains(f.SystemId) || (f.Moving && watched.Contains(f.DestinationId)) || World.Outsider(f.OwnerId);   // raiders are talked about on every lane
            if (seen)
                w.Intel[f.Id] = new FleetIntel { FleetId = f.Id, SystemId = f.SystemId, Strength = f.Strength,
                    Confidence = ownSystems.Contains(f.SystemId) ? _rules.ConfidenceInTerritory : _rules.ConfidenceAdjacent, TurnObserved = w.Turn,
                    BoundFor = f.Moving && !f.IsAway ? f.DestinationId : "", Eta = f.Moving ? f.Eta : 0 };   // seen under way, where it is bound is seen too
            else if (w.Intel.TryGetValue(f.Id, out var old)) old.Confidence = Math.Max(0, old.Confidence - _rules.IntelDecay);
        }
        foreach (var id in w.Intel.Keys.Where(id => !w.Fleets.ContainsKey(id)).ToList()) w.Intel.Remove(id);
    }

    // ---------------- war & peace ----------------

    /// <summary>The id of the one who heads a house now, "" for none: kept on a war as the one who declared it (<see cref="War.DeclaredBy"/>).</summary>
    public static string HeadIdOf(World w, string houseId) => w.House(houseId) is { } h ? Economy.HeadOf(w, h)?.Id ?? "" : "";

    /// <param name="sent">The Reach or the throne sends <paramref name="a"/>'s fleets: no truce of its own is broken, and it is not told as its declaration.</param>
    /// <param name="rebel"><paramref name="a"/> is in arms against the throne <paramref name="b"/> holds (round 2, F-08).</param>
    /// <param name="great">A war of the blocs in the great war (<see cref="War.Great"/>): no truce is broken, and no one is told it was declared.</param>
    public void DeclareWar(World w, string a, string b, string? byCharacterId = null, bool sent = false, bool rebel = false, bool great = false)
    {
        if (a == b || w.AtWar(a, b)) return;
        w.Wars.Add(new War { HouseA = a, HouseB = b, Since = w.Turn, ClosedThrough = w.Turn, DeclaredHullsA = StrengthOf(w, a), DeclaredHullsB = StrengthOf(w, b), BegunAtTurn = w.Turning, Sent = sent, Rebel = rebel, Great = great, DeclaredBy = HeadIdOf(w, a) });
        if (!sent && !great) TruceBroken(w, w.Wars[^1]);   // a truce the peace bound them to, broken: written on the record, and paid for (round 1, D-23)
        w.WorldCounters[WarsDeclaredCounter] = w.Counter(WarsDeclaredCounter) + 1;
        if (a == w.Protagonist?.HouseId && !sent && !great) w.WorldCounters[WarsBegunCounter] = w.Counter(WarsBegunCounter) + 1;
        RefreshWarFlags(w);
        var who = byCharacterId != null ? w.Char(byCharacterId) : null;
        w.Log(rebel ? $"{w.House(a)?.Name ?? a} would not bend the knee: it was in arms against the throne of {w.House(b)?.Name ?? b}."
            : sent ? $"{w.House(a)?.Name ?? a} was sent against {w.House(b)?.Name ?? b}."
            : great ? $"{w.House(a)?.Name ?? a} and {w.House(b)?.Name ?? b} were at war, on either side of the blocs."
            : $"{(who?.Name ?? w.House(a)?.Name ?? a)} declared war on {w.House(b)?.Name ?? b}.");
        if (great) return;   // the great war's own report says where the house stands (GreatCrisisSystem)
        if (b == w.Protagonist?.HouseId && rebel)
        {
            w.Tell("warn", $"{w.House(a)?.Name ?? a} will not bend the knee: it is in arms against the throne, with {Counted.Hulls(StrengthOf(w, a))} to your {StrengthOf(w, b)} as it rises.", "military", a);
            w.Wars[^1].Why = RebelWhy;   // no herald's report: a rebel reads no declaration at the door, and the year's card says it
        }
        else if (b == w.Protagonist?.HouseId)
        {
            var theirHead = w.House(a) is { } ah ? Economy.HeadOf(w, ah) : null; int regard = theirHead != null ? w.GetRelationship(theirHead.Id, w.ProtagonistId)?.Disposition ?? 0 : 0;
            // the reason in words, the biggest the record keeps, not a figure (round 2, B-08: "thinks ill of you (−28)")
            string why = FeudSystem.Between(w, a, b) ? "there is blood between the houses" : regard <= -20 && theirHead != null && w.Protagonist is { } you ? Presentation.Reasons.IllOfYou(w, theirHead, you)
                : Coveted(w, a, b) ? $"your treasury is rich and your navy small ({Money.Credits(w.House(b)?.Treasury.Credits ?? 0)} against {Counted.Hulls(StrengthOf(w, b))}): it wants what you hold"   // round 2, H-20
                : StrengthOf(w, a) > StrengthOf(w, b) * 2 ? "it has the hulls and you have not" : "it wants what you hold";
            w.Tell("warn", $"{w.House(a)?.Name ?? a} has declared war on your house: {Counted.Hulls(StrengthOf(w, a))} to your {StrengthOf(w, b)} as it declares. Why: {why}.{PeaceBrokenSays(w, w.Wars[^1])}", "military", a);
            w.Wars[^1].Why = why; w.WorldFlags.Add(DeclaredOnMeFlag); w.WorldCounters["mark:" + DeclaredOnMeFlag] = w.Turn;   // and a report comes of it while it is news
            if (w.Wars[^1].BrokeTruce > 0) w.Wars[^1].BrokeTruceWhy = why;
        }
        if (who != null) _friction.Apply(w, who, "declare_war");
    }

    /// <summary>Why a rebel is at war with the player's throne, as the war keeps it.</summary>
    public const string RebelWhy = "it will not bend the knee";
    public const int CessionLead = 10;   // the side this far behind cedes a world at the peace

    public void MakePeace(World w, string a, string b) => MakePeace(w, a, b, terms: true);
    /// <summary>End a war, as <see cref="MakePeace(World, string, string, bool)"/>, with how it ended as the war's account says it (the
    /// march on the capital ends its wars in its own words).</summary>
    public void MakePeace(World w, string a, string b, bool terms, string how) { _how = how; try { MakePeace(w, a, b, terms); } finally { _how = ""; } }
    private string _how = "";
    /// <summary>End a war whose peace the caller tells in its own line ("House Harrow takes the peace for tribute. A truce binds..."): the
    /// chronicle does not say "make peace" as well (the Fallen House playthrough, 2026-12-17: the one peace told three ways).</summary>
    public void MakePeaceTold(World w, string a, string b, bool terms) { _told = true; try { MakePeace(w, a, b, terms); } finally { _told = false; } }
    private bool _told;

    /// <summary>End a war. With <paramref name="terms"/>, the house behind by <see cref="CessionLead"/> or more cedes its least peopled
    /// world (never the capital) to the winner: wars have prizes (GAP §7).</summary>
    public void MakePeace(World w, string a, string b, bool terms)
    {
        if (ThroneSystem.ForTheThrone(w, a, b)) return;   // a war for a throne is not ended by treaty: one of them sits on it at the end (docs/THRONE.md)
        var war = w.Wars.FirstOrDefault(x => x.Between(a, b));
        if (war == null) return;
        // blockades still standing end with the war, and what they cost is billed with the rest
        foreach (var s in w.Sieges.Values.Where(s => war.Involves(s.BesiegerId) && war.Involves(w.Holding(s.HoldingId)?.OwnerId ?? "")).OrderBy(s => s.HoldingId, StringComparer.Ordinal).ToList()) VentureSystem.SiegeLifted(w, s);
        foreach (var l in w.Landings.Where(l => war.Involves(l.BesiegerId) && war.Involves(l.HolderId)).ToList()) StandDown(w, l, "the peace was made first");
        w.Joined.RemoveAll(j => j.Involves(war.HouseA) && j.Involves(war.HouseB));   // a battle joined between them is not fought: the fleets stand down
        war.TruceUntil = w.Turn + TruceYears;   // the peace binds both to a truce (round 1, D-23)
        w.Wars.Remove(war); WarLedger.Archive(w, war);   // kept, with its account by year (docs/MILITARY.md, "Commanding a navy")
        VentureSystem.SettleClaims(w, war, CessionLead);   // the bills for what was sacked are presented (docs/ECONOMY_MARKET.md, section 14)
        if (terms)
        {
            string? loser = war.Lead(a) >= CessionLead ? b : war.Lead(b) >= CessionLead ? a : null;
            if (loser != null)
            {
                string winner = loser == a ? b : a;
                var ceded = w.HoldingsOf(loser).Where(h => h.IsPlanet && !(w.Galaxy is { Capital.Length: > 0 } g && g.Capital == h.SystemId)).OrderBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
                if (ceded != null && w.HoldingsOf(loser).Count(h => h.IsPlanet) > 1) { CedeWorld(w, ceded, loser, winner); war.Terms = HousePeace.Cede; war.TermsBy = winner; }
            }
        }
        foreach (var s in w.Sieges.Values.Where(s => (war.Involves(s.BesiegerId)) && war.Involves(w.Holding(s.HoldingId)?.OwnerId ?? "")).ToList()) w.Sieges.Remove(s.HoldingId);
        foreach (var c in w.Characters.Values.Where(c => war.Involves(c.HouseId))) { c.Flags.Remove(SuingForPeaceFlag); c.Flags.Remove(OfferingTermsFlag); }
        RefreshWarFlags(w);
        RefreshSiegeFlag(w);
        if (!_told) w.Log($"{w.House(a)?.Name ?? a} and {w.House(b)?.Name ?? b} made peace.");
        if (w.Protagonist?.HouseId is { } mine && war.Involves(mine)) { w.WorldFlags.Add(OurPeaceFlag); w.WorldCounters["mark:" + OurPeaceFlag] = w.Turn; }   // news for the year, for the reports of the peace (docs/events/war.md)
        FreeCompanySystem.Released(w);   // a free company hired for the war leaves at its peace, as the hire box says (round 1, J-11)
        WarLedger.Finish(w, war, _how.Length > 0 ? _how : "peace was made");
    }

    /// <summary>A world changes hands at a peace: its new house's head governs it, and its people take it badly for a while.</summary>
    public void CedeWorld(World w, Holding ceded, string loser, string winner)
    {
        bool seat = WarLedger.SeatOf(w, loser)?.Id == ceded.Id;   // read before it changes hands (round 2, H-18)
        ceded.FormerOwnerId = loser; ceded.OwnerId = winner; ceded.Unrest = Math.Min(100, ceded.Unrest + 10);
        var newGov = Economy.HeadOf(w, w.House(winner)!); if (newGov != null) ceded.GovernorId = newGov.Id;
        w.WorldCounters["cessions"] = w.Counter("cessions") + 1;
        var player = w.Protagonist?.HouseId; if (winner == player) w.WorldFlags.Add("won_a_world"); if (loser == player) w.WorldFlags.Add("ceded_a_world");
        WarLedger.Changed(w, ceded, loser, winner, "ceded", seat);
        w.Log($"By the terms of the peace, {w.House(loser)?.Name ?? loser} ceded {ceded.Name} to {w.House(winner)?.Name ?? winner}.");
        // a world that changes hands is news to the house that gains or loses it
        if (winner == player) w.Tell("good", $"By the terms of the peace {w.House(loser)?.Name ?? loser} cedes {ceded.Name} to you. You govern it yourself until you name another, and its people take the change badly for a while.", "galaxy:" + ceded.SystemId, ceded.Id);
        else if (loser == player) w.Tell("warn", $"By the terms of the peace {ceded.Name} is ceded to {w.House(winner)?.Name ?? winner}. It is yours no longer.", WarLedger.Target, ceded.Id);
    }

    /// <summary>Tribute the lower-scoring side pays the higher on peace (credits), from the war's score difference.</summary>
    public int Tribute(World w, string from, string to)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(from, to));
        if (war == null) return 0;
        int lead = war.Lead(to);
        return lead > 0 ? Math.Min(w.House(from)?.Treasury.Credits ?? 0, lead * _rules.TributePerScore) : 0;
    }

    /// <summary>Would NPC house <paramref name="houseId"/> accept peace from <paramref name="from"/>? Not while it smells
    /// victory: ahead on war score, or hulls at the refusal ratio or past it: a house with twice the other's hulls does not take a white
    /// peace at once (round 2, H-21: "accepted at once although they had 4 hulls to my 2"; the ratio was read as "more than twice").
    /// (A war worn past the weariness threshold changes what the side ahead will take, not this: it takes a peace that pays it,
    /// <see cref="HousePeace.Terms"/>.)</summary>
    public bool WouldAcceptPeace(World w, string houseId, string from)
    {
        var war = w.Wars.FirstOrDefault(x => x.Between(houseId, from)); int side = SideOf(w, from, houseId);
        if (war != null && war.Lead(houseId) >= 5 && StrengthOf(w, houseId) >= side) return false;
        return StrengthOf(w, houseId) < Math.Max(1, side) * _rules.PeaceRefusalRatio;
    }

    /// <summary>The hulls in commission on <paramref name="from"/>'s side against <paramref name="against"/>: its own, and those of every house
    /// at war with <paramref name="against"/> for it, by a pact or for its gold (docs/MILITARY.md, "A sword bought"). A house that weighs a
    /// peace weighs the whole of the side it fights.</summary>
    public static int SideOf(World w, string from, string against) =>
        StrengthOf(w, from) + Allies(w, from, against).Sum(a => StrengthOf(w, a));
    /// <summary>The houses at war with <paramref name="against"/> for <paramref name="from"/>, by a pact or for its gold.</summary>
    public static List<string> Allies(World w, string from, string against) =>
        w.Wars.Where(x => x.ForAlly == from && x.Involves(against) && !x.Involves(from)).Select(x => x.Other(against)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();

    /// <summary>Why NPC house <paramref name="houseId"/> will not hear of peace from <paramref name="from"/> (round 2, H-21), or "" when it
    /// would: "4 hulls to your 2, twice yours" or "ahead by 6, with the stronger fleet".</summary>
    public string DeafWhy(World w, string houseId, string from)
    {
        if (WouldAcceptPeace(w, houseId, from)) return "";
        var war = w.Wars.FirstOrDefault(x => x.Between(houseId, from)); int theirs = StrengthOf(w, houseId), mine = SideOf(w, from, houseId), lead = war?.Lead(houseId) ?? 0;
        bool past = theirs >= Math.Max(1, mine) * _rules.PeaceRefusalRatio, allied = Allies(w, from, houseId).Count > 0;
        string ratio = _rules.PeaceRefusalRatio == 2.0 ? "twice" : _rules.PeaceRefusalRatio.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " times";
        string yours = allied ? $"the {mine} of your house and its allies" : $"your {mine}";
        return past ? $"{Counted.Hulls(theirs)} to {yours}, {ratio} yours or more{(lead > 0 ? ", and ahead by " + lead : "")}" : $"ahead by {lead}, with {Counted.Hulls(theirs)} to {yours}";
    }

    /// <summary>The house is in a war of its own: one between it and another house, or one beyond the Reach that is its own (Nation.WarOf),
    /// not only the Reach's war that the Senate voted, in which every house of the Reach stands (the playtest of 2026-12, W28: the Admiral's
    /// temptation called the Reach's war, carried on another house's motion, "the house's war").</summary>
    public const string OwnWarFlag = "at_war_own";
    public static bool OwnWar(World w, string houseId) => w.Wars.Any(x => x.Involves(houseId)) || w.Nations.Any(n => n.AtWar && n.WarOf == houseId);
    public static void RefreshWarFlags(World w)
    {
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("at_war:")).ToList()) w.WorldFlags.Remove(f);
        w.WorldFlags.Remove("at_war_any"); w.WorldFlags.Remove(OwnWarFlag);
        var house = w.Protagonist?.HouseId;
        if (house == null) return;
        foreach (var e in w.EnemiesOf(house)) w.WorldFlags.Add(AtWarFlag(e));
        if (w.EnemiesOf(house).Any()) w.WorldFlags.Add("at_war_any");   // the generic flag content reads (GAP_ANALYSIS §4 item 4)
        if (OwnWar(w, house)) w.WorldFlags.Add(OwnWarFlag);
    }

    private static void RefreshSiegeFlag(World w)
    {
        var house = w.Protagonist?.HouseId;
        bool any = house != null && w.Sieges.Values.Any(s => w.Holding(s.HoldingId)?.OwnerId == house);
        if (any) w.WorldFlags.Add(UnderSiegeFlag); else w.WorldFlags.Remove(UnderSiegeFlag);
    }

    // ---------------- battle ----------------

    /// <summary>Warring fleets that share a system as the year turns join battle (docs/MILITARY.md, "A battle in three rounds"). A battle of the
    /// player's house, while <see cref="HandBattles"/> is on, waits in <see cref="World.Joined"/> to be fought by hand; every other is fought
    /// out at once by the admirals on both sides, round by round, and concluded.</summary>
    public void ResolveBattles(World w, IRng rng)
    {
        LastBattles.Clear();
        if (w.Joined.Count > 0) FightJoined(w, leftOver: true);   // (one left over: the year's end fights them, so only a world put together by hand, or a battle of the player's carried over the turn of the year, is here; the carried one waits)
        // a war with a nation on the map is fought on it (docs/BEYOND.md); with no war at all only the tutorial's raiders are fought, where
        // they are held (docs/TUTORIAL.md)
        string? only = null;
        if (w.Wars.Count == 0 && !w.Nations.Any(n => n.AtWar && n.OnMap)) { if (TutorialSystem.HeldRaiders(w) is { } band) only = band.SystemId; else return; }
        if (w.Galaxy == null) return;
        var player = w.Protagonist?.HouseId; var met = new HashSet<string>();

        foreach (var systemId in w.Fleets.Values.Where(f => !f.Moving && !f.IsAway).Select(f => f.SystemId).Distinct().OrderBy(s => MetMonth(w, s)).ThenBy(s => s, StringComparer.Ordinal).ToList())   // in the order the fleets met (docs/MILITARY.md, "Several jumps a year")
        {
            if (only != null && systemId != only) continue;
            var houses = w.Fleets.Values.Where(f => !f.Moving && f.SystemId == systemId).Select(f => f.OwnerId).Distinct().OrderBy(h => h, StringComparer.Ordinal).ToList();
            for (int i = 0; i < houses.Count; i++)
                for (int j = i + 1; j < houses.Count; j++)
                {
                    string a = houses[i], b = houses[j];
                    if (!w.AtWar(a, b) || StrengthAt(w, a, systemId) == 0 || StrengthAt(w, b, systemId) == 0) continue;
                    if (only != null && a != player && b != player) continue;   // the tutorial's raiders are the player's battle, and no one else's
                    if (BattleAt(w, systemId) != null) continue;   // one battle joined in a system: the rest wait on it
                    // against a power from outside the houses of the Reach stand together (docs/BEYOND.md): one battle a year in a system, led
                    // by the strongest house there, with the others' guns behind it
                    if (w.Foreign(a) || w.Foreign(b))
                    {
                        string them = w.Foreign(a) ? a : b;
                        if (!met.Add(systemId + "|" + them)) continue;
                        string lead = houses.Where(h => h != them && w.AtWar(h, them) && StrengthAt(w, h, systemId) > 0).OrderByDescending(h => StrengthAt(w, h, systemId)).ThenBy(h => h, StringComparer.Ordinal).First();
                        if (string.CompareOrdinal(lead, them) < 0) { a = lead; b = them; } else { a = them; b = lead; }
                    }
                    else
                    {
                        // allies in a war of the Reach stand in one line, and it is one battle: the player's house leads its own, else the
                        // first to come to it, with the others' ships behind (docs/MILITARY.md, "Allies in the line")
                        if (met.Contains($"{systemId}|{a}|{b}")) continue;
                        if (player != null && a != player && b != player && StrengthAt(w, player, systemId) > 0
                            && (StandsWith(w, player, a, b) || StandsWith(w, player, b, a))) continue;
                        foreach (var h in Beside(w, a, b, systemId)) { met.Add($"{systemId}|{h}|{b}"); met.Add($"{systemId}|{b}|{h}"); }
                        foreach (var h in Beside(w, b, a, systemId)) { met.Add($"{systemId}|{h}|{a}"); met.Add($"{systemId}|{a}|{h}"); }
                    }
                    var bt = Engage(w, systemId, a, b, (ulong)(rng.NextDouble() * 9007199254740992.0) ^ Hash(systemId));
                    if (HandBattles && player != null && bt.Involves(player))
                    {
                        bt.HandOf = player; TheirReserve(bt); PlaceTheirFlag(bt); w.Joined.Add(bt);   // the player fights it, in the battle window, this year
                        MapMarks.Add(w, MapMarks.Battle, systemId, MapMarks.HalfOf(bt.Month), a, b, $"Battle joined at {bt.Place}: {NameOf(w, bt.Side(a))} and {Counted.Mid(NameOf(w, bt.Side(b)))}");
                        continue;
                    }
                    while (!bt.Over) AutoRound(w, bt);
                    LastBattles.Add(Conclude(w, bt));
                }
        }
    }

    private static List<Character> Admirals(World w, string houseId, string systemId) =>
        w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId)
            .Select(f => Commander(w, f)).Where(c => c is { Alive: true }).Select(c => c!).Distinct().OrderBy(c => c.Id, StringComparer.Ordinal).ToList();   // (a captain commands a fleet that has no admiral fit to)

    /// <summary>After a battle: where a fleet's admiral fell or was wounded and its captain has the command for it, say so.</summary>
    private static void CaptainsTakeOver(World w, Dictionary<string, string> ledBefore, string? player)
    {
        foreach (var (id, was) in ledBefore.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (!w.Fleets.TryGetValue(id, out var f) || CaptainOf(w, f) is not { } cap || was == cap.Id || Commander(w, f) != cap) continue;
            var adm = w.Char(f.AdmiralId); string why = adm == null ? "it has no admiral" : adm.Alive ? $"{adm.Name} is wounded" : $"{adm.Name} is dead";
            w.Log($"{cap.Name}, captain of {f.Name}, had the command: {why.Replace(" has no admiral", " had no admiral").Replace(" is wounded", " was wounded").Replace(" is dead", " was dead")}.");
            if (f.OwnerId == player) w.Tell("warn", $"{cap.Name}, captain of {f.Name}, has the command: {why}. The fleet fights under the captain until {(adm is { Alive: true } ? "the admiral is well again" : "you name an admiral")}.", "military:deck", f.Id);
        }
    }

    /// <summary>The victor's admiral learns (tactics, then gunnery); the loser's is wounded — or, on a seeded roll, killed
    /// (GDD §5 "losing a Fleet Admiral means the heir starts as a green cadet"; a dead protagonist triggers succession).</summary>
    public void AdmiralOutcomes(World w, IRng rng, List<Character> winners, List<Character> losers, string winnerHouseId = "")
    {
        foreach (var c in winners) Learn(w, c, credited: c == winners[0]);
        foreach (var c in losers)
        {
            if (c.Flags.Contains(FlagFlag)) { c.Stress = Math.Min(100, c.Stress + 6); AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet."); continue; }   // the flag is not in the line
            double death = _rules.AdmiralDeathChance * (c.Flags.Contains(FrontFlag) ? _rules.FrontDeathMult : 1.0);
            if (rng.NextDouble() < death && !CampaignSystem.SparedInBattle(w, c))
            {
                w.Log($"{c.Name} went down with the line.");
                // war is forgotten at the peace, but not the death of a head or of a head's near blood (docs/FEUD.md)
                string killers = winnerHouseId.Length > 0 ? winnerHouseId : winners.FirstOrDefault()?.HouseId ?? "";
                if (killers.Length > 0 && FeudSystem.BattleDeathBinds(w, c)) FeudSystem.Blood(w, c, killers, winners.OrderByDescending(a => a.CareerRank).ThenBy(a => a.Id, StringComparer.Ordinal).FirstOrDefault()?.Id, "battle");
                DynastySystem.Die(w, c.Id, "in battle");
            }
            else
            {
                LifeSystem.Wound(w, c, "when the line broke");   // it costs their health, and it shows (docs/LIFE.md)
                AmbitionSystem.Setback(w, c, "Lost a battle in command of a fleet.");
                c.Stress = Math.Min(100, c.Stress + 10);
            }
        }
    }

    /// <summary>A victory teaches every admiral of the line that won it; the one who commanded the line (<paramref name="credited"/>) has it to
    /// their name, once: a step toward the next rank, the record of their life, and at the front a point of valour, and after enough the name
    /// of Achilles. An admiral who commanded a squadron under another has learned from it, and no more (the playtest of 2026-12, I33).</summary>
    /// <para>The lesson is from <paramref name="from"/>: a victory, or the field held when the other side drew off (the Academy playthrough of
    /// 2026-12-17: “learns from the victory” after a battle the chronicle said was drawn off from).</para>
    private void Learn(World w, Character c, bool credited = true, string from = "the victory")
    {
        // a victory teaches, but only what the commander has it in them to learn (docs/EDUCATION.md): the weaker of the two crafts
        // first, the other if that one is at its ceiling, and nothing once both are
        string skill = c.Skill("tactics") <= c.Skill("gunnery") ? "tactics" : "gunnery", other = skill == "tactics" ? "gunnery" : "tactics";
        if (c.Skill(skill) >= EducationSystem.Ceiling(c, skill)) skill = other;
        if (c.Skill(skill) < EducationSystem.Ceiling(c, skill)) { c.Skills[skill] = c.Skill(skill) + 1; w.Log($"{c.Name} had learned something of {skill} from {from}."); }
        if (!credited) return;
        LadderSystem.WonInCommand(w, c);   // a victory counts toward the next step in the Navy (docs/LADDER.md, "The next step in a service")
        LifeSystem.Note(w, c, "victory", w.Fleets.Values.Where(f => f.CaptainId == c.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault() is { } ship ? $"Won a battle as captain, in command of {ship.Name}."
            : ServiceSystem.Held(w, c) is { } served ? $"Won a battle in command of {served.FleetName}, for {w.House(served.OwnerId)?.Name ?? served.OwnerId}, as {ServiceSystem.KindName(served)}." : "Won a battle in command of a fleet.");
        if (c.Flags.Contains(FrontFlag))
        {
            int v = w.Counter(ValourKey(c.Id)) + 1; w.WorldCounters[ValourKey(c.Id)] = v;
            if (v >= _rules.AchillesValour && !c.Flags.Contains(AchillesFlag))
            {
                c.Flags.Add(AchillesFlag); w.Log($"{c.Name} had led from the front through {v} victories; the Reach began to speak the name the way it spoke of the Outrider's captain.");
                if (c.Id == w.ProtagonistId) w.WorldFlags.Add("became_achilles");
                if (w.House(c.HouseId) is { } ah) LegitimacyBook.Move(w, ah, 2, LegitimacyBook.War, "An admiral of the house whose name the Reach speaks");
            }
        }
    }

    /// <summary>Power = Σ hulls × class stat (attack assaulting, defense holding) × (0.5 + readiness/200) × admiral × veterancy;
    /// defenders × (1 + bonus + the system's holdings' defense).</summary>
    /// With <paramref name="tactics"/> false it leaves out the order of battle and the torpedoes, which a battle in rounds plays as tactics.
    public double Power(World w, string houseId, string systemId, bool defending, bool tactics = true) =>
        PowerWith(w, houseId, systemId, w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId), defending, tactics: tactics);

    /// <summary>What a house would weigh in a system with the fleets named: <see cref="Power"/> for the fleets standing there, and the
    /// staff's estimate for a fleet that has not sailed yet (<see cref="OddsAt"/>).</summary>
    public double PowerWith(World w, string houseId, string systemId, IEnumerable<Fleet> fleets, bool defending, Func<Fleet, int>? readyAt = null, bool tactics = true)
    {
        double p = 0;
        foreach (var f in fleets) p += PowerOf(w, f, defending, readyAt?.Invoke(f), tactics);
        return p * HouseFactor(w, houseId, systemId, defending);
    }

    /// <summary>What the house lends every fleet of it in a system: the ground and its works when it holds there, its best commander at the
    /// flag, its campaign, and a nation's temper.</summary>
    public double HouseFactor(World w, string houseId, string systemId, bool defending)
    {
        double p = 1;
        if (defending) p *= 1 + GroundBonus(w, systemId, houseId);
        p *= 1 + FlagFactor(w, houseId);
        if (CampaignTarget(w, houseId) is { } target && w.Galaxy != null && (target == systemId || w.Galaxy.Hops(target, systemId) is > 0 and var cd && cd <= _rules.CampaignRange)) p *= 1 + _rules.CampaignBonus;
        if (w.NationOfHouse(houseId) is { Mettle: > 0 } nation) p *= nation.Mettle / 100.0;   // a nation's fleets fight by its temper, as they did off the map (docs/BEYOND.md)
        return p;
    }

    /// <summary>What the staff makes of sending fleets to a system: what they would weigh there, what stands there against them, and
    /// the chance of the day (docs/PLAYTHROUGH.md 10: "no way to see the odds before sailing"). It counts only what the house can
    /// see: enemy fleets in a watched system or with a report on file. Null when no enemy is known to be there.</summary>
    public sealed record Odds(int Chance, int MyHulls, int TheirHulls, string Enemies, bool TheyHoldTheGround, int GroundPercent, bool Sighted, int ReportYear);
    /// With <paramref name="seeAll"/> the staff of a house of the AI, or of a power from outside, reckons every fleet there, as its admirals
    /// see their own march (round 3, the war gamer's 4: "the AI marches into my fortress at readiness 10"); and against a power from
    /// outside it counts the guns of the Reach that stand there or are bound there with it, as the battle counts them (Support). The chance
    /// is the battle's own (<see cref="ChanceWith"/>): the two leaders' tactics are counted, as the battle window and the forecast count them.
    public Odds? OddsAt(World w, string houseId, IReadOnlyCollection<Fleet> sailing, string systemId, bool seeAll = false)
    {
        if (w.Galaxy == null) return null;
        var watched = seeAll ? new HashSet<string>() : Watched(w); bool sighted = seeAll || watched.Contains(systemId);
        var there = w.Fleets.Values.Where(f => !f.Moving && !f.IsAway && f.SystemId == systemId && f.OwnerId != houseId && w.AtWar(f.OwnerId, houseId) && (sighted || w.Intel.ContainsKey(f.Id))).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        if (there.Count == 0) return null;
        string? owner = TerritoryOwner(w, systemId);
        var mine = sailing.Concat(w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId && !sailing.Contains(f))).ToList();
        // the day as it will be fought (the playtest of 2026-12, C11: 66 in 100 when the fleet was sent, 61 in the report): the crews of
        // the fleets that sail as the voyage leaves them, those that lie there as the years at rest until then leave them, and each
        // side's order of battle; a fleet under way still has the rest of its voyage to be worn by (the price trend, 2026-12-23: 84 in 100
        // as it sailed, 73 on the day)
        var bar = Commands.MoveFleetCommand.Barred(w, houseId);
        int Hops(Fleet f) => f.SystemId == systemId ? 0 : Math.Max(0, w.Galaxy.Hops(f.SystemId, systemId, bar));
        int voyage = sailing.Select(Hops).DefaultIfEmpty(0).Max();
        int ReadyAt(Fleet f) => sailing.Contains(f) && Hops(f) > 0 ? ReadinessOnArrival(w, f, systemId) : Rested(w, f, voyage);
        // the orders of battle are not counted: in a battle in rounds they are the tactics played, and the staff's chance is the rounds'
        double pm = PowerWith(w, houseId, systemId, mine, defending: owner == houseId, ReadyAt, tactics: false), pt = 0; bool ground = false; double bonus = 0;
        if (there.Any(t => w.Foreign(t.OwnerId) || w.Wars.Any(x => x.ForAlly.Length > 0 && x.Involves(t.OwnerId))))   // the guns of the Reach behind it against a power from outside: there, or bound there, for the player's staff as for the AI's (the lead, round 3: the map and the battle gave two figures)
            foreach (var ally in w.Fleets.Values.Where(f => !f.IsAway && f.OwnerId != houseId && !w.Foreign(f.OwnerId) && !sailing.Contains(f) && (f.Moving ? f.DestinationId == systemId : f.SystemId == systemId)
                         && there.Any(t => StandsWith(w, f.OwnerId, houseId, t.OwnerId))).GroupBy(f => f.OwnerId).OrderBy(g => g.Key, StringComparer.Ordinal))
                pm += PowerWith(w, ally.Key, systemId, ally, defending: false, ReadyAt, tactics: false);
        foreach (var enemy in there.Select(f => f.OwnerId).Distinct().OrderBy(h => h, StringComparer.Ordinal))
        {
            bool holds = owner == enemy; pt += PowerWith(w, enemy, systemId, there.Where(f => f.OwnerId == enemy), defending: holds, ReadyAt, tactics: false);
            if (holds) { ground = true; bonus = GroundBonus(w, systemId, enemy); }
        }
        int year = sighted ? w.Turn : there.Max(f => w.Intel.TryGetValue(f.Id, out var i) ? i.TurnObserved : w.Turn);
        // and the admirals' tactics, as the rounds strike with them: the one who would lead the house's line against the one who would lead
        // the enemy's (the house that holds there, else the strongest), so that the map's figure is the battle window's (ChanceWith)
        string main = there.GroupBy(f => f.OwnerId).OrderByDescending(g => g.Key == owner).ThenByDescending(g => g.Sum(f => f.Strength)).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
        int tm = LeadTactics(w, mine), tt = LeadTactics(w, there.Where(f => f.OwnerId == main));
        return new Odds(ChanceWith(pm, tm, pt, tt), mine.Sum(f => f.Strength), there.Sum(f => f.Strength),
            string.Join(" and ", there.Select((f, i) => i == 0 ? NameOf(w, f) : Counted.Mid(NameOf(w, f))).Distinct(StringComparer.OrdinalIgnoreCase)), ground, (int)Math.Round(100 * bonus), sighted, year);
    }
    /// <summary>What is said of a world where nothing is counted to be fought: never that no enemy is known of there while the map's own tag
    /// says "about 3" (the price trend, 2026-12-24). A report of an enemy fleet there is given with its year, and where it was bound.</summary>
    public static string NoneThere(World w, string houseId, string systemId)
    {
        var seen = w.Intel.Values.Where(i => i.SystemId == systemId && i.Confidence > 0 && w.Fleets.TryGetValue(i.FleetId, out var f) && !f.IsAway && f.OwnerId != houseId && w.AtWar(f.OwnerId, houseId))
            .OrderByDescending(i => i.TurnObserved).ThenBy(i => i.FleetId, StringComparer.Ordinal).ToList();
        if (seen.Count == 0) return "No enemy fleet is known to be there.";
        var last = seen[0]; string name = NameOf(w, w.Fleets[last.FleetId]);
        string bound = last.BoundFor.Length > 0 ? $", bound for {w.Galaxy?.System(last.BoundFor)?.Name ?? last.BoundFor}" : "";
        return $"{name}, about {Counted.Hulls(last.Strength)}, was last seen there in year {last.TurnObserved}{bound}. It is not known to be there now.";
    }

    /// <summary>The odds in a sentence, for a screen.</summary>
    public static string Say(Odds o) => $"{o.Enemies} {(o.Enemies.Contains(" and ") || Counted.Was(o.Enemies) == "were" ? "have" : "has")} {Counted.Hulls(o.TheirHulls)} there{(o.Sighted ? "" : $" by the last report (year {o.ReportYear})")}" +
        (o.TheyHoldTheGround ? $", on their own ground (+{o.GroundPercent}% to them)" : "") + $". With {Counted.Hulls(o.MyHulls)} of yours the staff gives you {o.Chance} in 100" +
        (o.Chance >= 65 ? ": the day should be yours." : o.Chance >= 45 ? ": it could go either way." : o.Chance >= 25 ? ": the odds are against you." : ": it would be thrown away.");

    /// <summary>A fleet's readiness when it comes to a system, the jumps of the voyage taken off it as they will be (<see cref="Tick"/>): what a
    /// house of the AI and a power from outside weigh before they send a fleet (round 3, the war gamer's 4).</summary>
    public int ReadinessOnArrival(World w, Fleet f, string systemId)
    {
        if (w.Galaxy == null || f.SystemId == systemId) return f.Readiness;
        int hops = w.Galaxy.Hops(f.SystemId, systemId, Commands.MoveFleetCommand.Barred(w, f.OwnerId)); if (hops < 0) hops = w.Galaxy.Hops(f.SystemId, systemId);
        return Math.Max(0, f.Readiness - Math.Max(0, hops) * Math.Max(0, _rules.ReadinessDecayMoving - CaptainHolds(w, f)) / (Tender(f) ? 2 : 1));
    }

    /// <summary>A fleet's readiness after <paramref name="years"/> at rest where it lies, as the year's turn gives it back (<see cref="Tick"/>).</summary>
    private int Rested(World w, Fleet f, int years)
    {
        if (f.LaidUp) return 0; if (f.Moving || years <= 0) return f.Readiness;
        int perYear = _rules.ReadinessRecovery + CaptainDrills(w, f) + GreatWorks.Readiness(w, f.OwnerId) + PolicySystem.Modifier(w, Policies, f.OwnerId, "readiness") + PolicySystem.ReachModifierFor(w, Policies, "readiness", f.OwnerId);
        int r = f.Readiness; for (int i = 0; i < years; i++) r = Math.Clamp(r + perYear, 0, 100); return r;
    }

    /// <summary>One fleet's power on its own: hulls × class stat × readiness × admiral × veterancy × the depth factor. The house-wide flag and
    /// campaign factors are added by <see cref="Power"/>; expeditions (NationSystem) read this alone, with the flag factor. The staff's
    /// estimate weighs a fleet at the readiness it will have on the day (<paramref name="readiness"/>).</summary>
    public double PowerOf(World w, Fleet f, bool defending, int? readiness = null, bool tactics = true)
    {
        double hulls = 0;
        foreach (var (cls, n) in Composition(f)) hulls += n * (defending ? cls.Defense : cls.Attack);
        return hulls * (0.5 + (readiness ?? f.Readiness) / 200.0) * AdmiralFactor(w, f) * CaptainFactor(w, f) * (1 + f.Veterancy * _rules.VeterancyBonus) * DepthFactor(w, f, tactics);
    }

    /// <summary>The military depth's per-fleet factor (docs/MILITARY.md): stance, torpedoes with isotopes in store, a commander at the front
    /// (and an Achilles), a fleet over its commander's cap, short supply, restive crews.</summary>
    /// With <paramref name="tactics"/> false, the stance and the torpedoes are left out: in a battle in rounds they are played as tactics.
    public double DepthFactor(World w, Fleet f, bool tactics = true)
    {
        double k = !tactics ? 1.0 : f.Stance switch { "press" => _rules.PressPower, "boarding" => _rules.PressPower, "skirmish" => _rules.SkirmishPower, _ => 1.0 };
        if (tactics && f.Loadout == "torpedoes" && (w.House(f.OwnerId)?.Treasury.Isotopes ?? 0) > 0) k *= 1 + _rules.TorpedoBonus;
        var c = Commander(w, f);
        if (c is { Alive: true })
        {
            if (c.Flags.Contains(FrontFlag)) k *= 1 + _rules.FrontBonus + (c.Flags.Contains(AchillesFlag) ? _rules.AchillesBonus : 0);
            if (f.Strength > CommandCap(c)) k *= _rules.OverCapPenalty;
        }
        if (f.Supply < _rules.SupplyLow) k *= _rules.SupplyLowPower;
        if (f.Loyalty < _rules.LoyaltyRefuse) k *= 0.9;
        if (c is { Alive: true } && c.Flags.Contains(ShipsKnownChar)) k *= CountedPower;   // its order of battle was counted at a parley
        return k;
    }

    /// <summary>A commander who leads from the flag lends every fleet of the house a share of their tactics: the house's best such commander counts.</summary>
    public double FlagFactor(World w, string houseId) => FlagCommander(w, houseId) is { } c ? Math.Min(_rules.FlagMax, c.Skill("tactics") * _rules.FlagPerTactics) : 0;
    /// <summary>The commander at the flag whose tactics the house's fleets have: the best of the house's commanders set to the flag.</summary>
    public static Character? FlagCommander(World w, string houseId) =>
        // a commander by service lends it to the house they fight for, not to their own (docs/MILITARY.md, "A command by service")
        w.Characters.Values.Where(c => c.Alive && c.Flags.Contains(FlagFlag) && (c.HouseId == houseId || w.Service.Count > 0) && ServiceSystem.Serves(w, c) == houseId)
            .OrderByDescending(c => c.Skill("tactics")).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>The rule of the flag in words, the same wherever it is said: "3% a point of tactics, at most 15%" (the playtest of 2026-12,
    /// I29: "+3% per point of tactics" on the order, and "+15%" in the sums at tactics 6, 7 and 8).</summary>
    public string FlagRule => $"{Math.Round(100 * _rules.FlagPerTactics)}% a point of tactics, at most {Math.Round(100 * _rules.FlagMax)}%";
    /// <summary>What each way of commanding does, as the order says it (the Military screen's choice of where a commander stands).</summary>
    public string StyleSays(string style) => style switch
    {
        "front" => $"+{Math.Round(100 * _rules.FrontBonus)}% to this fleet, the crews' love, a point of valour a victory, and twice the risk of dying with the line",
        "flag" => $"Every fleet of the house in a battle stronger by {FlagRule}: the best commander of the house at the flag counts. Never lost with the line; needs the rank of Commander",
        _ => "The captains fight the ships",
    };

    /// <summary>The admiral's skill (GDD §6): tactics 5%, gunnery 3%, leadership 2% per point; Tactician +10%, Strategist +5%;
    /// a wounded or broken admiral −10%. Unled fleets fight at 0.85.</summary>
    public static double AdmiralFactor(World w, Fleet f) => Commander(w, f) is { } c ? CommandFactor(c) : f.Company.Length > 0 && w.FreeCompanies.TryGetValue(f.Company, out var fc) ? fc.CaptainFactor : 0.85;

    /// <summary>What a commander is worth to the fleet they command, by the admiral's reckoning: the same for a captain who commands.</summary>
    public static double CommandFactor(Character c)
    {
        double k = 1.0 + c.Skill("tactics") * CommandPerTactics + c.Skill("gunnery") * CommandPerGunnery + c.Skill("leadership") * CommandPerLeadership;
        if (c.AptitudeTraits.Contains("Tactician")) k += CommandTactician;
        if (c.AptitudeTraits.Contains("Strategist")) k += CommandStrategist;
        if (c.Flags.Contains("wounded") || c.Flags.Contains(DynastySystem.BrokenFlag)) k -= CommandWounded;
        return Math.Clamp(k, CommandLeast, CommandMost);
    }
    public const double CommandPerTactics = 0.05, CommandPerGunnery = 0.03, CommandPerLeadership = 0.02, CommandTactician = 0.10, CommandStrategist = 0.05, CommandWounded = 0.10, CommandLeast = 0.6, CommandMost = 2.0;
    /// <summary>What makes up <see cref="CommandFactor"/>, in words, for the sums beside the battle (the playtest of 2026-12, C12: "×1.28,
    /// ×1.34, ×1.66" for the commanders, never explained): "tactics 4 at 5% a point, gunnery 2 at 3%, leadership 1 at 2%, a Tactician +10%".</summary>
    public static string CommandSays(Character c)
    {
        static string Pct(double k) => Math.Round(100 * k).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        var parts = new List<string>(); bool first = true;
        foreach (var (skill, per) in new[] { ("tactics", CommandPerTactics), ("gunnery", CommandPerGunnery), ("leadership", CommandPerLeadership) })
            if (c.Skill(skill) > 0) { parts.Add($"{skill} {c.Skill(skill)} at {Pct(per)}{(first ? " a point" : "")}"); first = false; }
        if (c.AptitudeTraits.Contains("Tactician")) parts.Add($"a Tactician +{Pct(CommandTactician)}");
        if (c.AptitudeTraits.Contains("Strategist")) parts.Add($"a Strategist +{Pct(CommandStrategist)}");
        if (c.Flags.Contains(DynastySystem.BrokenFlag)) parts.Add($"broken −{Pct(CommandWounded)}"); else if (c.Flags.Contains("wounded")) parts.Add($"wounded −{Pct(CommandWounded)}");
        double raw = 1.0 + c.Skill("tactics") * CommandPerTactics + c.Skill("gunnery") * CommandPerGunnery + c.Skill("leadership") * CommandPerLeadership;
        if (raw > CommandMost) parts.Add($"at most ×{CommandMost:0.00}");
        return string.Join(", ", parts);
    }

    /// <summary>What a house's fleets take from their own ground in a battle there: the ground and its works, at most
    /// <see cref="FleetRules.GroundCap"/> (round 2, G-02). The works count in full for the walls of a siege.</summary>
    public double GroundBonus(World w, string systemId, string houseId) => Math.Min(_rules.GroundCap, _rules.DefenderBonus + Defense(w, systemId, houseId)) + NarrowsSystem.EdgeOf(w, systemId, houseId);
    /// <summary>The ground in a few words, for the battle's note and the staff's working: "its own ground +25%", and where the works would
    /// have given more, that they hold the walls and not the line.</summary>
    public string GroundSays(World w, string systemId, string houseId)
    {
        double all = _rules.DefenderBonus + Defense(w, systemId, houseId), edge = NarrowsSystem.EdgeOf(w, systemId, houseId), got = GroundBonus(w, systemId, houseId);
        return $"its own ground +{Math.Round(100 * got)}%" + (edge > 0 ? $", {Math.Round(100 * edge)} of it the channel of the Narrows" : "") + (all + edge > got + 0.005 ? "; its works hold the walls, not the line" : "");
    }

    public double Defense(World w, string systemId, string houseId)
    {
        double d = 0;
        foreach (var h in w.Holdings.Values.Where(h => h.SystemId == systemId && h.OwnerId == houseId))
        {
            d += _catalog.Spec(h.Specialization)?.Defense ?? 0;
            foreach (var b in h.Buildings) d += _catalog.Building(b)?.Defense ?? 0;
        }
        if (w.PlanetOf(systemId) is { } seat && seat.OwnerId == houseId && seat.Provinces.Count > 0) d += ProvinceSystem.Defense(_catalog, seat);   // a march (docs/PROVINCES.md)
        if (SystemWorks.Any(w) && w.PlanetHolder(systemId) == houseId) d += SystemWorks.Defense(w, _catalog, systemId);   // batteries, a fortress moon (docs/SYSTEMS.md)
        return d;
    }

    /// <summary>Hulls are lost screen-first: the most numerous (cheapest) class in the largest fleet goes first.</summary>
    private void ApplyLosses(World w, string houseId, string systemId, int losses, int readinessCost)
    {
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId).ToList();
        string place = w.Galaxy?.System(systemId)?.Name ?? systemId;
        foreach (var f in fleets) { int was = f.Readiness; f.Readiness = Math.Max(0, f.Readiness - readinessCost); ReadinessBook.Note(w, f, ReadinessBook.BattleAt(place), was); }   // booked by name (round 1, J-07)
        while (losses > 0 && fleets.Any(f => f.Strength > 0))
        {
            var f = fleets.Where(f => f.Strength > 0).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
            if (f.Ships.Count > 0)
            {
                var cls = f.Ships.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => Class(k.Key).Attack).ThenBy(k => k.Key, StringComparer.Ordinal).First().Key;
                f.Ships[cls] -= 1;
                if (f.Ships[cls] == 0) f.Ships.Remove(cls);
                f.Recount();
                if (f.Ships.Count == 0) f.Strength = 0;
            }
            else f.Strength -= 1;
            losses -= 1;
        }
        foreach (var f in fleets.Where(f => f.Strength <= 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())   // in id order: the fleets' own order is not kept by a save
        {
            w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id);
            w.Log($"{f.Name} {Counted.Was(f.Name)} destroyed.");
        }
    }

    /// <summary>Where what was left of a beaten (or withdrawn) side went: the hulls that scattered, or the port it fell back to (its system,
    /// its name, the jumps and the season it comes there), or the world of its own it sheltered at where it was beaten.</summary>
    public readonly record struct FallBack(int Scattered, string To, string Place, int Jumps, string When, string Shelter)
    {
        public static readonly FallBack None = new(0, "", "", 0, "", "");
    }

    /// <summary>The houses whose ports a beaten fleet may run to: its own, its patron's and its clients' (any not at war with it).</summary>
    public static IEnumerable<string> FriendlyHouses(World w, string houseId)
    {
        yield return houseId;
        if (w.House(houseId)?.PatronId is { Length: > 0 } patron && !w.AtWar(patron, houseId)) yield return patron;
        foreach (var c in OrderSystem.ClientsOf(w, houseId)) if (!w.AtWar(c.Id, houseId)) yield return c.Id;
    }

    /// <summary>The beaten side's fleets fall back to the nearest port of their own house, its patron or its clients that an open way reaches
    /// (round 2, G-10 and G-11: "withdrew, and the fleet stayed under a siege with no word of where it stood"); with none, a fleet beaten at
    /// a world of its own shelters there, under its guns (G-10: "had no port to run to" over its own seat, depot and all); only one with
    /// neither scatters and is lost. Each fleet goes its own way; the first that sails, or shelters, is the one the report names.</summary>
    private FallBack Retreat(World w, string houseId, string systemId)
    {
        var survivors = w.Fleets.Values.Where(f => f.OwnerId == houseId && !f.Moving && f.SystemId == systemId).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        if (survivors.Count == 0 || w.Galaxy == null) return FallBack.None;
        var friends = FriendlyHouses(w, houseId).ToHashSet(StringComparer.Ordinal);
        var havens = w.Holdings.Values.Where(h => friends.Contains(h.OwnerId) && h.SystemId != "" && h.SystemId != systemId)
            .Select(h => h.SystemId).Distinct().Select(s => (s, hops: w.Galaxy.Hops(systemId, s))).Where(x => x.hops > 0)
            .OrderBy(x => x.hops).ThenBy(x => x.s, StringComparer.Ordinal).ToList();
        var home = w.Holdings.Values.Where(h => h.OwnerId == houseId && h.SystemId == systemId).OrderByDescending(h => h.IsPlanet).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        int scattered = 0; FallBack said = FallBack.None;
        foreach (var f in survivors)
        {
            ClearPlans(f);   // beaten, it gives up what it meant to do next, and any patrol (round 2, I-06)
            string? to = havens.Select(x => x.s).FirstOrDefault(s => SetCourse(w, f, s, _rules));
            if (to != null)
            {
                string name = w.Galaxy.System(to)?.Name ?? to, when = ThereIn(w, f, _rules);
                w.Log($"{f.Name} fell back to {name} ({Counted.Jumps(f.Route.Count)}{(when.Length > 0 ? ", there in " + when : "")}).");
                if (said.To.Length == 0 && said.Shelter.Length == 0) said = said with { To = to, Place = name, Jumps = f.Route.Count, When = when };
                continue;
            }
            if (home != null)
            {
                f.Orders = "hold";
                w.Log($"{f.Name} sheltered under the guns of {home.Name}: no other port of its own was near enough.");
                if (said.To.Length == 0 && said.Shelter.Length == 0) said = said with { Shelter = home.Name };
                continue;
            }
            scattered += f.Strength; HullBook.RetireFleet(w, f, w.Turn); w.Fleets.Remove(f.Id); w.Intel.Remove(f.Id); w.Log($"{f.Name}, with no port to run to, scattered and was lost.");
        }
        return said with { Scattered = scattered };
    }

    // ---------------- siege & conquest ----------------

    /// <summary>The most years a siege takes of a world with no works of defence (no building, system work or province that adds to its
    /// walls): what its kind adds is capped here, so that a house war for one world ends in two to four years when one side commits
    /// (round 2, H-10). A besieger with <see cref="SiegeOutnumber"/> times the holder's hulls takes a year off, never under
    /// <see cref="SiegeFloor"/>.</summary>
    public const int SiegeBareCap = 3, SiegeOutnumber = 2, SiegeFloor = 2;

    /// <summary>Turns a blockade needs to take a holding: the base plus two per point of its defence; for a world with no works, never over
    /// <see cref="SiegeBareCap"/>; a year less for a besieger <see cref="SiegeOutnumber"/> times as strong as the holder.</summary>
    /// <param name="more">Defence a work not yet built would add, to say what it would do (<see cref="SiegeLongerSays"/>).</param>
    public int SiegeRequired(World w, Holding h, string? besieger = null, double more = 0)
    {
        double works = more + h.Buildings.Sum(b => _catalog.Building(b)?.Defense ?? 0) + (h.IsPlanet && SystemWorks.Any(w) ? SystemWorks.Defense(w, _catalog, h.SystemId) : 0) + (h.IsPlanet && h.Provinces.Count > 0 ? ProvinceSystem.Defense(_catalog, h) : 0);
        int years = _rules.SiegeTurns + (int)Math.Ceiling(2 * ((_catalog.Spec(h.Specialization)?.Defense ?? 0) + works));
        if (works <= 0) years = Math.Min(years, Math.Max(_rules.SiegeTurns, SiegeBareCap));
        if (h.IsPlanet) years = Math.Max(1, years + PolicySystem.Modifier(w, Policies, h.OwnerId, "siege_years"));   // a people under arms, or one disarmed (docs/LAW_AND_OFFICE.md)
        if (besieger != null && w.OfTheReach(besieger) && w.OfTheReach(h.OwnerId) && StrengthOf(w, besieger) >= SiegeOutnumber * Math.Max(1, StrengthOf(w, h.OwnerId))) years = Math.Max(Math.Min(years, SiegeFloor), years - 1);
        return years;
    }

    /// <summary>What a work of defence would do to a siege of the world, said where it is offered (docs/ALIVE_PLAN.md, item 4: "defence felt
    /// in a war"): "a siege of Tessaly takes 4 years, not 3". "" where it would not change the years.</summary>
    public string SiegeLongerSays(World w, Holding h, double more)
    {
        if (!h.IsPlanet || more <= 0) return "";
        int now = SiegeRequired(w, h), with = SiegeRequired(w, h, null, more);
        return with > now ? $"a siege of {h.Name} takes {Counted.Years(with)}, not {now}" : "";
    }

    /// <summary>What a year at drill costs a fleet's house in manpower.</summary>
    public int DrillCost(Fleet f) => Math.Max(1, (f.Strength + _rules.DrillHullsPerManpower - 1) / Math.Max(1, _rules.DrillHullsPerManpower));
    /// <summary>Why a fleet would not drill this year, or null: it must lie at a world or station of its house's own, below what
    /// drill can teach, and the house must have the men.</summary>
    public string? DrillStops(World w, Fleet f)
    {
        if (f.Veterancy >= _rules.DrillCap) return $"it is as well drilled as drill makes a fleet (veterancy {f.Veterancy}): the rest is learnt in battle";
        if (f.IsAway || f.Moving) return "it is under way: a fleet drills where it lies";
        if (!w.Holdings.Values.Any(h => h.OwnerId == f.OwnerId && h.SystemId == f.SystemId)) return $"it drills only at a world or station of its house's own: {w.Galaxy?.System(f.SystemId)?.Name ?? "this system"} is not";
        int need = DrillCost(f), have = w.House(f.OwnerId)?.Treasury.Manpower ?? 0;
        return have >= need ? null : $"a year's drill is {need} manpower, and the house has {have}";
    }
    /// <summary>The year at drill: each fleet kept at it that can drill takes its manpower and gains a step of veterancy.</summary>
    private void Drill(World w)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var f in w.Fleets.Values.Where(f => f.Drilling).OrderBy(f => f.Id, StringComparer.Ordinal).ToList())
        {
            var house = w.House(f.OwnerId); if (house == null) { f.Drilling = false; continue; }
            string? stops = DrillStops(w, f);
            if (stops != null)
            {
                if (f.Veterancy >= _rules.DrillCap) { f.Drilling = false; if (f.OwnerId == mine) w.Tell("good", $"{f.Name} is as well drilled as drill makes a fleet (veterancy {f.Veterancy}, each step worth {_rules.VeterancyBonus * 100:0}% in a fight). The drill is ended; the rest is learnt in battle", "military", f.Id); }
                else if (f.OwnerId == mine) w.Tell("warn", $"{f.Name} did not drill this year: {stops}", "military", f.Id);
                continue;
            }
            house.Treasury.Manpower -= DrillCost(f); f.Veterancy += 1;
            w.Log($"{f.Name} was a year at drill and was the better for it (veterancy {f.Veterancy}).");
        }
    }

    /// <summary>Where the taking of a world of a house at war with <paramref name="attacker"/> stands now, in a sentence: the siege and its
    /// years, another's siege, a fleet of the holder's to beat first, the attacker's fleet over it with the siege to begin, or none there.
    /// The system's card says it under "At war" (the playtest of 2026-12, C3), and the way to take it ends with it.</summary>
    public static string SiegeNow(World w, Holding h, string attacker)
    {
        string them = w.House(h.OwnerId)?.Name ?? h.OwnerId;
        bool theirs = StrengthAt(w, h.OwnerId, h.SystemId) > 0, mine = StrengthAt(w, attacker, h.SystemId) > 0;
        return w.Sieges.TryGetValue(h.Id, out var s) ? (s.BesiegerId == attacker ? $"Your siege stands at {s.Turns} of {s.Required} years." : $"{w.House(s.BesiegerId)?.Name ?? s.BesiegerId} is besieging it ({s.Turns} of {s.Required}): while its fleet stays, the siege and the world are its.")
            : theirs ? $"A fleet of {them}'s is over it now: it must be beaten or drawn off first." : mine ? "Your fleet is over it: the siege begins when the year turns." : "No fleet of yours is there.";
    }

    /// <summary>How a world of a house you are at war with is taken, as these rules have it, or "" when you are not at war with its
    /// holder or it is a nation's (docs/PLAYTHROUGH.md, War and peace: "how to attack a world in a war between houses").</summary>
    public string HowToTake(World w, Holding h, string attacker)
    {
        if (h.OwnerId == attacker || !w.AtWar(attacker, h.OwnerId) || w.Foreign(h.OwnerId) || h.SystemId.Length == 0) return "";
        string them = w.House(h.OwnerId)?.Name ?? h.OwnerId; int years = SiegeRequired(w, h, attacker);
        string now = SiegeNow(w, h, attacker);
        return $"To take {h.Name}: keep a fleet over it while none of {them}'s is there. That is a siege. It takes {Counted.Years(years)} here ({_rules.SiegeTurns} for any world, and more for its defences), and while it lasts the world sends out half its yield and loses people. "
            + $"When the years are spent the world is yours. If a fleet of {them}'s is over it when a year turns, the siege is lifted and its years are lost. There is no separate raid or blockade between houses: the siege is both. "
            + $"Once it has stood a year you choose how to press it, here and on the fleet's card: starve it (it may yield sooner each year), storm it (manpower and hulls), or buy its governor (credits). {now}";
    }

    /// <summary>Whose siege it is when the holder has no fleet over the world: the house already pressing it while it
    /// keeps a fleet there; else, of the holder's enemies in the sky, the one that came first (then the stronger).</summary>
    public string? Besieger(World w, Holding h)
    {
        var there = w.EnemiesOf(h.OwnerId).Distinct().Where(e => StrengthAt(w, e, h.SystemId) > 0).ToList();
        if (there.Count == 0) return null;
        if (w.Sieges.TryGetValue(h.Id, out var s) && there.Contains(s.BesiegerId)) return s.BesiegerId;
        int Came(string e) => w.Fleets.Values.Where(f => f.OwnerId == e && !f.Moving && f.SystemId == h.SystemId).Select(f => f.ArrivedTurn).DefaultIfEmpty(int.MaxValue).Min();
        return there.OrderBy(Came).ThenByDescending(e => StrengthAt(w, e, h.SystemId)).ThenBy(e => e, StringComparer.Ordinal).First();
    }

    /// <summary>Advance sieges: an enemy fleet alone in the sky over a holding tightens the blockade; when the clock
    /// reaches the holding's resistance it changes hands (GDD §13 Military — "take it"). A contested sky lifts the siege.</summary>
    public void ResolveConquests(World w)
    {
        if (w.Galaxy == null) return;
        var player = w.Protagonist?.HouseId;

        foreach (var h in w.Holdings.Values.Where(h => h.SystemId != "").OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            if (BattleAt(w, h.SystemId) != null)
            {
                // a battle is joined in the sky over it: the siege's year waits on it, and is counted when it is fought (round 2, H-09: "I
                // ordered a storm ... Nothing happened, no line was written, and the clock stood at 1 of 4 years for a second year")
                if (w.Sieges.TryGetValue(h.Id, out var waits))
                {
                    w.WorldCounters[SiegeWaitsKey(h.Id)] = w.Turn;
                    if (waits.BesiegerId == player || h.OwnerId == player)
                        w.Tell("info", $"The siege of {h.Name} waits on the battle joined over it: its year is counted{(waits.BesiegerId == player && waits.Way is Storm or Bribe ? ", and the " + (waits.Way == Storm ? "storm" : "purse") + " you ordered tried," : "")} once the battle is fought.", "galaxy:" + h.SystemId, h.Id);
                }
                continue;
            }
            ConquestStep(w, h, player);
        }
        RefreshSiegeFlag(w);
        EndBeatenWars(w);     // a house left with no world and no hull sues at once (round 1, D-22)
        EndLostWars(w);       // and one that has had enough of a war it is losing (round 2, H-10)
        WarLedger.Close(w);   // the year's fighting is done: each war's account for the year is closed (docs/MILITARY.md, "Commanding a navy")
    }

    public static string SiegeWaitsKey(string holdingId) => "siege_waits:" + holdingId;

    /// <summary>A battle joined over a besieged world has been fought: the siege's year that waited on it is counted now, and what was
    /// ordered for it tried (round 2, H-09).</summary>
    public void SiegesAfterBattle(World w, string systemId)
    {
        var player = w.Protagonist?.HouseId; bool any = false;
        foreach (var h in w.Holdings.Values.Where(h => h.SystemId == systemId).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            if (!w.WorldCounters.TryGetValue(SiegeWaitsKey(h.Id), out var t)) continue;
            w.WorldCounters.Remove(SiegeWaitsKey(h.Id));
            if (t != w.Turn || BattleAt(w, systemId) != null) continue;
            ConquestStep(w, h, player); any = true;
        }
        if (any) { RefreshSiegeFlag(w); EndBeatenWars(w); }
    }

    /// <summary>One world's siege for the year: laid, pressed, lifted or ended in its fall.</summary>
    private void ConquestStep(World w, Holding h, string? player)
    {
        var besieger = StrengthAt(w, h.OwnerId, h.SystemId) > 0 ? null : Besieger(w, h);
        if (besieger == null)
        {
            if (w.Sieges.TryGetValue(h.Id, out var lifted))
            {
                VentureSystem.SiegeLifted(w, lifted); w.Sieges.Remove(h.Id); w.Log($"The blockade of {h.Name} was lifted.");   // what it cost is written down for the peace
                w.WorldCounters[BrokenKey(h.Id)] = w.Turn;   // if it is laid again soon, its clock begins again, and is said to (round 2, H-06)
                bool held = StrengthAt(w, h.OwnerId, h.SystemId) > 0;
                string why = held ? $"a fleet of {w.House(h.OwnerId)?.Name ?? h.OwnerId}'s holds the sky over it" : $"no fleet of {w.House(lifted.BesiegerId)?.Name ?? lifted.BesiegerId}'s is over it";
                WarLedger.Siege(w, h, lifted.BesiegerId, "lifted", Cap(why) + $", at {lifted.Turns} of {Counted.Years(lifted.Required)}.");
                // the house that laid it is told, with what it had ordered that was not tried (round 2, H-09)
                if (lifted.BesiegerId == player) w.Tell("warn", $"The siege of {h.Name} is lifted: {(held ? why : "no fleet of yours is over it")}. {(lifted.Turns > 0 ? $"The {Counted.Years(lifted.Turns)} it had stood, of the {lifted.Required} it needed, {Counted.Are(lifted.Turns)} lost" : "It had not stood a year")}{(lifted.Way is Storm or Bribe ? $", and the {(lifted.Way == Storm ? "storm" : "purse")} you ordered was not tried" : "")}.", "galaxy:" + h.SystemId, h.Id);
                else if (h.OwnerId == player) w.Tell("good", $"The siege of {h.Name} is lifted: {why}.", "galaxy:" + h.SystemId, h.Id);
            }
            return;
        }
        // a house that raids a nation sacks its world and goes home (docs/BEYOND.md, "Whose war"): a season's work, and not again for years
        bool sack = NationSystem.Sacks(w, h, besieger);
        if (sack && NationSystem.Sacked(w, h)) { w.Sieges.Remove(h.Id); return; }
        if (w.Sieges.TryGetValue(h.Id, out var left) && left.BesiegerId != besieger && !sack)
        {
            // the house that pressed it has gone, and another at war with the holder is still in the sky: the walls are no
            // stronger for the change of flag, so the years already spent stand (docs/PLAYTHROUGH.md: an ally's fleet took a siege over and its years were lost)
            string was = w.House(left.BesiegerId)?.Name ?? left.BesiegerId, now = w.House(besieger)?.Name ?? besieger;
            left.BesiegerId = besieger; left.Way = ""; left.OrderedChance = 0; left.LastStormTurn = 0; w.Log($"{was} left the siege of {h.Name}; {now} took it up at {left.Turns} of {left.Required}.");
            if (besieger == player) w.Tell("good", $"{was} has left the siege of {h.Name}. It is yours now, with {left.Turns} of {left.Required} years already spent.", "galaxy:" + h.SystemId, h.Id);
        }
        if (!w.Sieges.TryGetValue(h.Id, out var siege) || siege.BesiegerId != besieger)
        {
            siege = new Siege { HoldingId = h.Id, BesiegerId = besieger, Turns = 0, Required = sack ? NationSystem.SackTurns(w, h) : SiegeRequired(w, h, besieger) + (w.Foreign(besieger) && w.NationOfHouse(besieger)?.InvasionTarget != h.Id ? NationSystem.SiegeSlow : 0) + (w.NationOfHouse(h.OwnerId)?.Walls ?? 0) };   // a host from beyond the rim is slow at walls (docs/BEYOND.md), but not an invasion's at the world it came for
            w.Sieges[h.Id] = siege;
            w.Log($"{w.House(besieger)?.Name ?? besieger} laid siege to {h.Name} ({Counted.Years(siege.Required)} to fall).");
            MapMarks.Add(w, MapMarks.Siege, h.SystemId, MapMarks.HalfOf(MetMonth(w, h.SystemId)), besieger, h.OwnerId, $"{w.House(besieger)?.Name ?? besieger} lays siege to {h.Name}: {Counted.Years(siege.Required)} to fall");
            if (!sack) WarLedger.Siege(w, h, besieger, "siege", $"{Counted.Years(siege.Required)} to fall.");
        }
        siege.Turns += 1;
        if (siege.Turns < siege.Required && (sack || !SiegeYear(w, h, siege, player))) return;   // storm, starve or bribe (FleetSystem.Siege.cs)

        Falls(w, h, siege, player, siege.Turns >= siege.Required ? "starved out" : _fellBy, sack);
    }

    /// <summary>The end of a siege: the world changes hands, or, where a written story is told in it, does not.</summary>
    private void Falls(World w, Holding h, Siege siege, string? player, string way, bool sack = false)
    {
        string besieger = siege.BesiegerId; w.Sieges.Remove(h.Id); w.WorldCounters.Remove(BrokenKey(h.Id));
        if (!sack && CampaignSystem.Kept(w, h))   // the world a written story is told in is not lost out from under it (docs/CAMPAIGNS.md)
        {
            string by = w.House(besieger)?.Name ?? besieger; w.Log($"{h.Name} should have fallen to {by} that year, and did not. The guns stopped on the last night, and nobody inside could say why.");
            if (h.OwnerId == player) w.Tell("good", $"{h.Name} should have fallen to {by} this year, and did not. Its guns stopped on the last night, and nobody can say why. The siege begins again", "galaxy:" + h.SystemId, h.Id);
            return;
        }
        if (sack) NationSystem.Sack(w, h, besieger); else Conquer(w, h, besieger, player, way);
    }

    private void Conquer(World w, Holding h, string conqueror, string? player, string way = "")
    {
        string old = h.OwnerId, before = h.FormerOwnerId;
        bool seat = WarLedger.SeatOf(w, old)?.Id == h.Id;   // read before it changes hands (round 2, H-18)
        // what a nation took from a house of the Reach, and another house of the Reach takes back, goes home to the house it was taken from (docs/BEYOND.md)
        string? freedFor = w.Foreign(old) && before.Length > 0 && w.OfTheReach(before) && w.OfTheReach(conqueror) ? before : null;
        if (freedFor != null)
        {
            h.OwnerId = freedFor; h.FormerOwnerId = ""; h.Unrest = Math.Clamp(h.Unrest + _rules.ConquestUnrest / 2, 0, 100); Vacancies.Taken(w, h, h.GovernorId);   // (round 1, D-27)
            NationSystem.WorldTaken(w, h, conqueror, old, freedFor);
            if (conqueror == player && freedFor != player) NationSystem.Mark(w, "world_freed_by_us", w.NationOfHouse(old)); if (freedFor == player && conqueror != player) NationSystem.Mark(w, "world_freed_for_us", w.NationOfHouse(old));
            MapMarks.Add(w, MapMarks.Taken, h.SystemId, 24, conqueror, old, freedFor == conqueror ? $"{w.House(conqueror)?.Name ?? conqueror} takes {h.Name} back from {w.House(old)?.Name ?? old}" : $"{w.House(conqueror)?.Name ?? conqueror} frees {h.Name} from {w.House(old)?.Name ?? old}");
            w.Log(freedFor == conqueror ? $"{w.House(conqueror)?.Name ?? conqueror} took {h.Name} back from {w.House(old)?.Name ?? old}." : $"{w.House(conqueror)?.Name ?? conqueror} freed {h.Name} from {w.House(old)?.Name ?? old}; it was {w.House(freedFor)?.Name ?? freedFor}'s again.");
            return;
        }
        h.OwnerId = conqueror; h.FormerOwnerId = old; w.WorldFlags.RemoveWhere(f => f.StartsWith(LedPrefix + h.Id + ":", StringComparison.Ordinal));
        string oldGovernor = h.GovernorId; Vacancies.Taken(w, h, oldGovernor);   // the house it was taken from governs it no more (round 1, D-27)
        if (h.IsPlanet) { WealthSystem.Plunder(w, old, conqueror, h, Admirals(w, conqueror, h.SystemId)); VentureSystem.Sack(w, h.SystemId, conqueror); }   // some of the enemy's ventures there do not survive the storming (docs/ECONOMY_MARKET.md)
        h.Unrest = Math.Clamp(h.Unrest + _rules.ConquestUnrest, 0, 100);
        WarLedger.Changed(w, h, old, conqueror, "taken", seat, points: WarLedger.WorldTaken + (h.IsPlanet && RoadSystem.IsKey(w, h.SystemId) ? RoadSystem.KeyScore : 0), way: way);   // written into the war's account, and the three it scores moved there
        NationSystem.WorldTaken(w, h, conqueror, old, null);
        MapMarks.Add(w, MapMarks.Taken, h.SystemId, 24, conqueror, old, $"{h.Name} is taken from {w.House(old)?.Name ?? old} by {w.House(conqueror)?.Name ?? conqueror}");   // for the map's playback of the year (docs/GALAXY.md)
        // a world taken or lost is news (docs/playthroughs/soldier.md 27: a world fell with no report)
        bool scores = w.Wars.Any(x => x.Between(old, conqueror));
        if (conqueror == player) w.Tell("good", $"{h.Name} is taken from {w.House(old)?.Name ?? old}: it is yours. Its people take it badly (unrest {h.Unrest}){(scores ? ", and it counts three in the war's score" : "")}.{(h.IsPlanet && w.Char(oldGovernor) is { } og ? $" {og.Name} governs it no more: name a governor of your house." : h.IsPlanet ? " Name a governor of your house for it." : "")}", "galaxy:" + h.SystemId, h.Id);
        else if (old == player) w.Tell("warn", $"{h.Name} is lost: {w.House(conqueror)?.Name ?? conqueror} has taken it{(scores ? ", and it counts three for them in the war's score" : "")}.", WarLedger.Target, h.Id);
        CapitalFall.Taken(w, h, conqueror, old);   // the capital of the Republic: the houses take sides (docs/MILITARY.md, "The capital taken")
        if (conqueror == player)
        {
            w.WorldCounters[ConquestsCounter] = w.Counter(ConquestsCounter) + 1;
            // news the year it falls, and the report can say which world, dated as the chronicle dates it (round 1, A-10); the report of its
            // council come to hear its terms only for a world with people on it (round 3, the Paradox player's 7: "a council of six for a world
            // of nobody")
            if (h.IsPlanet && Presentation.Census.Citizens(w, h) > 0) { w.WorldFlags.Add(ConquestMadeFlag); w.WorldCounters["mark:" + ConquestMadeFlag] = w.Turn; }
            w.WorldCounters[ConqueredKey(h.Id)] = w.YearOfRecord;
            w.WorldCounters["seizures"] = w.Counter("seizures") + 1;
            _friction.Apply(w, w.Protagonist, "conquest");
        }
        if (old == player) { w.WorldFlags.Add(HoldingLostFlag); _friction.Apply(w, w.Protagonist, "holding_lost"); }
        w.Log($"{w.House(conqueror)?.Name ?? conqueror} took {h.Name} from {w.House(old)?.Name ?? old}.");

        // titles follow the land (GDD §13): a house stripped of its last holding falls to landless, and the
        // conqueror gains a claim to the rung it held — pressable through the Intrigue path.
        var loser = w.House(old);
        if (World.Outsider(old)) return;   // a nation that loses its last world is dealt with by its own rules, and leaves no rank to claim
        if (loser != null && !w.HoldingsOf(old).Any() && loser.Title != "landless" && World.Outsider(conqueror))
        {
            // taken by a power from outside: the house is landless, and nobody of the Reach has a claim by it. A throne left empty is filled by the Reach (docs/THRONE.md)
            loser.Title = "landless"; w.Log($"{loser.Name} held nothing now: its last world was in foreign hands.");
        }
        else if (loser != null && !w.HoldingsOf(old).Any() && loser.Title != "landless")
        {
            string fallen = loser.Title;
            if (fallen == Progression.Title.Emperor && w.House(conqueror) is { } taker)
            {
                // a throne does not stand empty: whoever takes the last world of the house that sat on it has taken it (docs/THRONE.md)
                ThroneSystem.Enthrone(w, conqueror, seized: true, Economy.HeadOf(w, taker)?.Id);
                loser.Title = "landless";
                w.Log($"{loser.Name} held nothing now but its claim.");
            }
            else
            {
                loser.Title = "landless";
                w.House(conqueror)?.Claims.Add(fallen);
                w.Log($"{loser.Name}, landless, lost the rank of {Progression.Title.StyleOf(fallen, w.Era)}; {w.House(conqueror)?.Name ?? conqueror} held a claim to it.");
            }
        }
    }
}
