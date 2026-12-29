using Praetoria.Core.Diagnostics;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

// The Godot-free model of everything Court mode shows (BuildSpec §1 Pillar 1: the UI reads from Core).
// Plain records; the Godot layer only turns them into nodes. Being in Core, it is unit-tested headless,
// which is how the Court's logic stays verified even when no Godot runtime is at hand.

public sealed record CharacterCard(string Name, string HouseName, string Accent, string TitleName, string RankName, string TrackName,
    int Age, bool Alive, IReadOnlyList<string> Nature, IReadOnlyList<string> Aptitude, string AmbitionName, int Stress, bool Broken,
    bool Regency, string? Background);
public sealed record PoolsLine(int Influence, int Treasury, int Agents);
public sealed record TreasuryLine(int Credits, int Materials, int Manpower, int Influence, int Exotics, bool Insolvent, int Helium3 = 0, int RareEarths = 0, int Isotopes = 0);
public sealed record BuildOption(string HoldingId, string BuildingId, string Label, string Tooltip, bool Available);
public sealed record HoldingCard(string Id, string Name, string SpecName, string? SystemName, int Population, int MaxPopulation, int Unrest,
    int SlotsUsed, int Slots, IReadOnlyList<string> Buildings, IReadOnlyList<BuildOption> Builds, bool CanRaiseShips, string RaiseShipsLabel,
    IReadOnlyList<ShipOption> Ships, bool Besieged, string Kind = "planet", string? GovernorName = null, IReadOnlyList<Option>? GovernorOptions = null, string Culture = "",
    int Prosperity = 50, int ProsperityTarget = 50, Option? Invest = null, int Belt = 0, int GovernorDisposition = 0, int GovernorAdministration = 0, bool GovernorAmbitious = false);
/// <summary>A venture the house owns (GDD §17 businesses) and what can be done with it.</summary>
public sealed record BusinessCard(string Id, string Name, string KindName, string? SystemName, int Level, int MaxLevel, string Yield, string? Charter, int Value, Option Expand, Option Sell,
    int Earnings = 0, int MarketPrice = 0, IReadOnlyList<VentureBid>? Bids = null, string? CompanyName = null, bool Enlarging = false)
{
    /// <summary>The one worth (<see cref="Value"/>, <see cref="Economy.VentureWorth"/>) in words, with why it is less than its full worth
    /// where it is (docs/PERSONA_PLAYTEST.md, round 1, K-05).</summary>
    public string WorthSays { get; init; } = "";
    /// <summary>What the open market pays (<see cref="MarketPrice"/>) and by what rule.</summary>
    public string SaleSays { get; init; } = "";
    /// <summary>What it earned when it was last judged, beside this year's earnings: "" before it has been judged.</summary>
    public string Record { get; init; } = "";
    /// <summary>What it earns a year at this year's prices, to the single credit, its charter taken: the one yield the card's headline and
    /// its lines say (the persona loop, round 2, K-04: "+400 credits a year" over "Pays +450 credits · charter 100").</summary>
    public long EarnsExact { get; init; }
    /// <summary>By how much and why it earns otherwise than when it was judged, where that is a tenth or more (K-03); "" otherwise.</summary>
    public string Moved { get; init; } = "";
    /// <summary>For a venture that swings with the wars and the spiking goods, or whose goods' prices moved: its year over the last five years'
    /// prices, with this year's figure (K-04); "" where there is no range to show.</summary>
    public string RangeSays { get; init; } = "";
    /// <summary>How it swings, in words ("" for one that does not).</summary>
    public string Swing { get; init; } = "";
}
/// <summary>A house that would buy one of your ventures, and what it would pay.</summary>
public sealed record VentureBid(string HouseId, string HouseName, string Accent, int Price, bool HoldsTheWorld);
/// <summary>Something of yours under construction (docs/ECONOMY_MARKET.md stage B).</summary>
public sealed record ProjectCard(string Id, string Name, string Kind, int TurnsLeft, int TurnsTotal, string Paid, string Remaining, string Next, bool Paused, bool Stalled, int RushCredits, string? RushRefusal, string Refund, string? CompanyName)
{
    /// <summary>A great work: it is hastened by the year, not rushed. <see cref="HastenYear"/> is what a hastened year costs, and <see cref="HastenExtra"/> how much of that buys only the speed.</summary>
    public bool Great { get; init; }
    public bool Hastened { get; init; }
    /// <summary>It was to be hastened last year and the treasury could not stand it: it went at its own pace.</summary>
    public bool HastenMissed { get; init; }
    public string HastenYear { get; init; } = "";
    public string HastenExtra { get; init; } = "";
    /// <summary>The shares of its cost paid so far: a year's share is paid as its work begins, so the paying runs a year ahead of the building
    /// (the persona loop, round 2, K-10: "three quarters paid, half built").</summary>
    public int SharesPaid { get; init; }
    /// <summary>Its fate where its world is lost or besieged, with the choice (<see cref="ProjectSystem.FateSays"/>); "" otherwise.</summary>
    public string Fate { get; init; } = "";
}
/// <summary>Another house's venture you could buy, at its asking price, and what it would earn you.</summary>
public sealed record ForSaleCard(string BusinessId, string Name, string KindName, string OwnerId, string OwnerName, string OwnerAccent, string? SystemName, int Level, int PerYear, int Ask, string? Refusal, string Payback, bool Distressed, bool OnYourWorld)
{
    /// <summary>Why one would buy a venture that loses money ("" for one that pays): only one on the buyer's own world is offered (round 2, K-12).</summary>
    public string Why { get; init; } = "";
    /// <summary>What it would pay and take a year once bought, at this year's prices, its range over the last five years' prices and wars
    /// where it moves, and what it would then sell for on the open market (round 4, the politician, I34: listed "+1,500 · 7 years", and the
    /// card said "+85 to +1,468 a year", "−3 manpower" and "Sell 6,100" the moment it was his).</summary>
    public string Detail { get; init; } = "";
    /// <summary>Its payback at the asking price as a range, where what it earns moves ("6 years to never"); "" for the one figure.</summary>
    public string Span { get; init; } = "";
}
/// <summary>A venture offered to you, until the year is out.</summary>
public sealed record OfferCard(string Id, string BusinessName, string KindName, string FromName, string? SystemName, int Price, int PerYear, string Reason, string? Refusal);
/// <summary>The house's assets beyond land: projects under way, ventures for sale in the Reach, offers on the table.</summary>
public sealed record AssetsCard(IReadOnlyList<ProjectCard> Projects, IReadOnlyList<ForSaleCard> ForSale, IReadOnlyList<OfferCard> Offers)
{
    /// <summary>Ventures of other houses that would lose the house money, not offered to it as an investment (round 2, K-12).</summary>
    public int Losing { get; init; }
}
/// <summary>A venture the house could found: a kind in a system, with the reason it cannot (null = it can).</summary>
public sealed record VentureOption(string DefId, string Name, string Description, string SystemId, string SystemName, string Cost, string? Refusal, int PerYear = 0, string Payback = "", int BuildTurns = 0, string First = "", string Sector = "")
{
    /// <summary>What it would bring up and cost a year, good by good, as the ledger will book it once it is founded ("+3 helium-3, −100
    /// credits"); <see cref="PerYear"/> is that at this year's prices (docs/PERSONA_PLAYTEST.md B2).</summary>
    public string Yields { get; init; } = "";
    /// <summary>How its cost is paid, share by share (<see cref="CourtProjection.SharesSaid"/>).</summary>
    public string Shares { get; init; } = "";
    /// <summary>What its earnings swing on, where they do: a war, the peace, a price that is spiking. Empty for a steady trade.</summary>
    public string Swing { get; init; } = "";
    /// <summary>For a kind that swings or floods: its payback over the last five years' prices, wars and spiking goods ("4 years to never"),
    /// and the range in words with this year's figure (the persona loop, round 2, K-04); "" where there is no range to show.</summary>
    public string PaybackSpan { get; init; } = "";
    public string RangeSays { get; init; } = "";
    /// <summary>The region its system lies in, for the filter (docs/QOL_PLAYTEST.md 9).</summary>
    public string RegionId { get; init; } = "";
    public string RegionName { get; init; } = "";
    /// <summary>Years until it has paid for itself, rounded up; <see cref="int.MaxValue"/> when it never does at these prices: a key to sort by.</summary>
    public int PaybackYears { get; init; } = int.MaxValue;
    /// <summary><see cref="PerYear"/> is at the price the house would get, after its spread and its own weight on the market, given what it
    /// makes already (docs/PERSONA_PLAYTEST.md, round 1, K-01); this is the same at the market's price, as the ledger values a line.</summary>
    public int MarketPerYear { get; init; }
    /// <summary>Where the house's own output of a good would weigh on its price, the words for it; "" otherwise.</summary>
    public string Flood { get; init; } = "";
    /// <summary>How <see cref="PerYear"/> is made, good by good.</summary>
    public string SaleSays { get; init; } = "";
    /// <summary><see cref="PerYear"/> and <see cref="MarketPerYear"/> to the single credit, as they are shown: a venture that yields 750
    /// credits earns 750, not 800 (K-23).</summary>
    public long EarnsExact { get; init; }
    public long MarketExact { get; init; }
}
/// <summary>A belt the house could stake a claim in. <paramref name="Lanes"/>: lanes from the nearest system the house holds anything in
/// (0 = one of its own, -1 = none held, so any is in reach); a claim is staked only within one lane.</summary>
public sealed record ClaimOption(string SystemId, string SystemName, int Belt, int Staked, string? Refusal, int Lanes = -1, bool Mine = false)
{
    /// <summary>Within reach: in or next to a system the house holds (or the house holds none).</summary>
    public bool InReach => Lanes <= 1;
    /// <summary>What a claim staked here now would book in the ledger each year, every good and its keep (<see cref="Economy.ClaimYield"/>).</summary>
    public Resources Yield { get; init; } = new();
    /// <summary>What staking a claim here costs in credits now, the parts of it in words, and what it would have cost last year and why it
    /// moved ("" where it held): the price cell and its tooltip (the persona loop, round 2, K-01).</summary>
    public int Stake { get; init; }
    public string StakeSays { get; init; } = "";
    public string StakeWas { get; init; } = "";
    /// <summary>The year's yield in a line, every good it books and its keep as it is taken: "+4 materials, +2 rare earths and +1 exotics
    /// a year; its keep, 100 credits a year, is taken from the treasury" (the economic player's E-05).</summary>
    public string YieldSays => ClaimYieldSays(Yield);
    public static string ClaimYieldSays(Resources y)
    {
        var goods = Resource.All.Where(r => r != Resource.Credits && y.Get(r) > 0).Select(r => $"+{y.Get(r)} {Resource.Label(r).ToLowerInvariant()}").ToList();
        string brings = goods.Count == 0 ? "nothing a year" : (goods.Count == 1 ? goods[0] : string.Join(", ", goods.Take(goods.Count - 1)) + " and " + goods[^1]) + " a year";
        int cr = y.Credits;
        return brings + (cr < 0 ? $"; its keep, {Money.Credits(-cr)} a year, is taken from the treasury" : cr > 0 ? $"; and {Money.Credits(cr)} a year" : "");
    }
}
/// <summary>A world of the house's that broke away and may be bought back.</summary>
public sealed record ReclaimOption(string HoldingId, string HoldingName, string FreeHouseName, int Price, string? Refusal);
/// <summary>The capital: who holds it, and what it gives.</summary>
public sealed record CapitalCard(string SystemName, string? HolderId, string? HolderName, bool Mine);
/// <summary>One house's stance on a motion: declared or predicted, with its weight and whether the player may still whip it.</summary>
public sealed record StanceLine(string HouseId, string HouseName, string Accent, int Weight, int Stance, bool Declared, string? LobbyRefusal, string? BribeRefusal, string? Faction = null, bool FactionLeader = false)
{ /// <summary>What this house's vote would cost to buy (docs/PLAYTHROUGH.md 13).</summary>
  public int BribePrice { get; init; } }
/// <summary>A Senate faction: its name, leader, benches, platform and record, and what the player may do about it.</summary>
public sealed record FactionCard(string Id, string Name, string LeaderHouseId, string LeaderName, string LeaderAccent, IReadOnlyList<(string Id, string Name, string Accent)> Members, int Weight, bool Mine, bool Lead, string Platform, int Record, int Since, string? JoinRefusal,
    string Description = "", string Courts = "", string LawPlatform = "", bool Party = false);
/// <summary>A motion on the docket or in the history.</summary>
public sealed record MotionCard(string Id, string KindId, string KindName, string ProposerName, string ProposerAccent, string? TargetName, string Text, int ProposedTurn, bool Open, bool Passed,
    int ForWeight, int AgainstWeight, int MyStance, bool Mine, bool AgainstMe, IReadOnlyList<StanceLine> Stances, bool Petition = false, string? VetoRefusal = null, bool Vetoed = false, string? VetoedBy = null)
{ /// <summary>Why the count came in far from where it had stood (docs/PLAYTHROUGH.md 13), or "".</summary>
  public string Swing { get; init; } = "";
  /// <summary>How your house votes on it if you do nothing more (SenateSystem.DefaultVote): +1 for, −1 against, 0 aside; and who that vote
  /// comes from ("head", "chancellor" or "lean"). An open motion only.</summary>
  public int Default { get; init; }
  public string DefaultBy { get; init; } = "";
  /// <summary>A close vote: your house's weight could turn it, or it stands within a tenth (SenateSystem.IsClose). An open motion only.</summary>
  public bool Close { get; init; }
  /// <summary>The count is within a tenth of the votes cast, as it stands (SenateSystem.Narrow). An open motion only.</summary>
  public bool Narrow { get; init; }
  /// <summary>Your house's own vote carries it or throws it out, as the others stand (SenateSystem.Decides). An open motion only.</summary>
  public bool Decides { get; init; }
  /// <summary>What the card says of how near it is, for one who has not declared: "It is close: your vote may decide it." only when the
  /// count is close and your vote turns it (persona playtest E8: said of a count of 91 to 50).</summary>
  public string NearSays => !Open ? "" : Narrow && Decides ? "It is close: your vote may decide it." : Narrow ? "It is close, though your vote, and the houses that follow it, would not turn it."
      : Decides ? "It is not close, but your house's weight could still turn it." : "";
  /// <summary>The year it was counted or struck, as the top bar named that year (persona playtest, round 1, C-07: "voted at the end of
  /// year 2, shown as year 1"); the year it was moved while it is open.</summary>
  public int Year { get; init; }
  /// <summary>The roll call of a motion decided (C-04): each house, its seats, its vote and what lay behind it for your house. Empty for
  /// a motion open, struck by a veto, or decided before the roll was kept.</summary>
  public IReadOnlyList<RollLine> Roll { get; init; } = Array.Empty<RollLine>();
  /// <summary>How your house stands, where your head declared it: "Your house: against, declared" (persona playtest, round 2, C-01), or "".</summary>
  public string DeclaredSays { get; init; } = "";
  /// <summary>The houses within one of turning, and their seats (C-02): "Within one of turning: House A, House B (41 seats)." An open motion only.</summary>
  public string Waverers { get; init; } = "";
  /// <summary>The whips you laid on it that may not hold at the count, said before it (round 3), or "". An open motion only.</summary>
  public string SoftWhips { get; init; } = "";
  /// <summary>What it would take from your house if it carries, an office or a consul's chair, said in red (round 3), or "".</summary>
  public string TakesOffice { get; init; } = "";
  /// <summary>The way your whips lean a house on it (C-23): your declared vote, or against a motion aimed at your house, or the way your house
  /// is counted if you say nothing; never the motion's own side.</summary>
  public int WhipSide { get; init; } = 1;
  /// <summary>Why it was withdrawn before the count, its subject gone (C-13), or "".</summary>
  public string Withdrawn { get; init; } = "";
  /// <summary>The chair's word on it: spoken, to be spoken at the count by another house's consul, or the Speaker's hold to come; the count
  /// reckons it (LadderSystem.ChairSays; round 4, politician I26), or "". An open motion only.</summary>
  public string ChairSays { get; init; } = "";
  /// <summary>What your vote moves beyond your own seats, and the count each way (SenateSystem.IfYouVoteSays; round 4, veteran W30), or "".</summary>
  public string VoteSays { get; init; } = ""; }
/// <summary>One house in a roll call: its seats when counted, its vote (+1 for, −1 against, 0 abstained) and the mark for your house
/// ("kept", "broke", "whipped", "bought", "struck", "owed", "traded", or "") with the mark said in words.</summary>
public sealed record RollLine(string HouseId, string HouseName, string Accent, int Seats, int Vote, string Mark, string MarkSays, string? Bench, bool Mine);
/// <summary>A motion the player could move, with its targets.</summary>
public sealed record MotionProposal(string KindId, string KindName, string Description, int Influence, string TargetType, IReadOnlyList<(string Id, string Name)> Targets, string? Refusal, bool NeedsOffice = false, IReadOnlyList<(string Id, string Name)>? Offices = null,
    bool NeedsLaw = false, IReadOnlyList<ActLawChoice>? Laws = null);
/// <summary>A Senate-scoped law an Act may set: its options (the one in force marked), each with its refusal were it moved now.</summary>
public sealed record ActLawChoice(string Id, string Name, string Description, string InForce, IReadOnlyList<(string Id, string Name, string Effects, string? Refusal, string Opinions)> Options, string Category = "");
/// <summary>A law of the whole Reach as it stands: who set it and to what.</summary>
public sealed record ReachLawLine(string Id, string Name, string Category, string OptionName, string Effects, string SetBy, bool Act, bool Mine, int CooldownLeft);
/// <summary>An office of the Reach: who holds it, what it confers, and whether the player has a candidate for it.</summary>
public sealed record OfficeCard(string Id, string Name, string Description, string? HolderHouseId, string? HolderHouse, string? HolderName, string? HolderAccent, int Since, bool Mine, string? MyCandidate, int Hulls, string Track, int MinRank, bool Elected = false)
{
    /// <summary>Why it stands vacant, where its holder died in it (<see cref="OfficeSystem.FellSays"/>), or "".</summary>
    public string Fell { get; init; } = "";
}
/// <summary>The consulship (docs/REPUBLIC.md): the sitting consuls, the next election, the nominees as they stand and the player's candidacy.</summary>
public sealed record ElectionCard(int NextIn, int TermTurns, IReadOnlyList<(string Party, string PartyAccent, string HouseId, string HouseName, string Accent, int Tally)> Nominees, bool Standing, string? StandRefusal, bool AmConsul, bool CanVeto);
/// <summary>The Senate as a place of action (GDD §6.1): the docket, the history, what the player may move, and their weight in the chamber.</summary>
public sealed record SenateCard(IReadOnlyList<MotionCard> Docket, IReadOnlyList<MotionCard> History, IReadOnlyList<MotionProposal> Proposals, int MyWeight, int TotalWeight, bool MayPropose, bool Embargoed, int EmbargoLifts, IReadOnlyList<OfficeCard>? Offices = null,
    IReadOnlyList<FactionCard>? Factions = null, string? FoundRefusal = null, string? LeaveRefusal = null, int Followers = 0, ElectionCard? Election = null,
    string? HeadAbroad = null,   // why the house may move nothing but its own exile's return, said to the player: its head is in exile (docs/LADDER.md, "Exile")
    string? MoveBarred = null);   // why the house may move no motion at all now, said on every Move plate before a motion is written (persona playtest E9)

/// <summary>One option of a law: in force or not, what it does, what the estates think of it, and why it cannot be chosen.</summary>
public sealed record LawOptionCard(string Id, string Name, bool InForce, string Effects, IReadOnlyList<(string Estate, string Name, int Opinion)> Opinions, string? Refusal);
/// <summary>A law: its scope (held or not), its options, its cooldown.</summary>
public sealed record LawCard(string Id, string Name, string Category, string Description, string Scope, string ScopeName, bool Held, int Cost, int CooldownLeft, IReadOnlyList<LawOptionCard> Options);
/// <summary>An estate's regard for the house: approval, where the laws would take it, and what its mood does.</summary>
public sealed record EstateCard(string Id, string Name, string Description, int Approval, int Target, string Mood, string Effects, string LawsSay, string? Petition = null, int HostileIn = 0, string? Wants = null);
/// <summary>The chancery: laws by category and the six estates.</summary>
/// <param name="Bound">The player's house is of the Reach, and its law binds it; false for a house that has broken away (docs/BREAKAWAY.md).</param>
public sealed record ChanceryCard(IReadOnlyList<LawCard> Laws, IReadOnlyList<EstateCard> Estates, int InfluencePool, IReadOnlyList<ReachLawLine>? Reach = null, bool Bound = true)
{
    /// <summary>How many of the laws in the house's gift it can change this year, all together: the cheapest first, while the influence
    /// lasts. Not how many it could change one at a time (round 4, the newcomer: "with 1 influence to spend you can change 8").</summary>
    public int Changeable
    {
        get
        {
            int left = InfluencePool, n = 0;
            foreach (int cost in Laws.Where(l => l.Held && l.CooldownLeft == 0).Select(l => l.Cost).OrderBy(c => c)) { if (cost > left) break; left -= cost; n++; }
            return n;
        }
    }
}
/// <summary>One house on the wealth table.</summary>
public sealed record WealthLine(string HouseId, string Name, string Accent, int Wealth, string Tier, bool Mine);
/// <summary>The house ledger (GDD §17): every per-turn line, the net, wealth and its rank, the loan.</summary>
public sealed record LedgerCard(IReadOnlyList<LedgerLine> Lines, Resources Net, int Wealth, int Rank, int Houses, string Tier, int Debt, string? LenderName, int LoanPrincipal, int LoanRepay, int LoanInstalment,
    Option Loan, Option Repay, IReadOnlyList<WealthLine> Table)
{
    /// <summary>What the house is worth now, to the single credit (<see cref="Wealth.Exact"/>): the one figure the plinth, the table's own
    /// row, the breakdown and the Houses window show for it (the persona loop's E-08). <see cref="Wealth"/> is it to the nearest hundred.</summary>
    public long WealthNow { get; init; }
    /// <summary>The parts it is made of, to the single credit; they add up to <see cref="WealthNow"/>.</summary>
    public IReadOnlyList<(string what, long credits)> WealthParts { get; init; } = Array.Empty<(string, long)>();
}
public sealed record PathOption(string Id, string Label, string Tooltip, bool Available)
{
    /// <summary>What it costs, in words; why it is refused, when it is; and what the player is asked before it is done.</summary>
    public string Cost { get; init; } = ""; public string? Refusal { get; init; } public string Confirm { get; init; } = "";
}
public sealed record StandingCard(int Legitimacy, int Instability, IReadOnlyList<string> Claims, string? NextTitle, int NextRequirement,
    IReadOnlyList<PathOption> Paths, string Spheres, int Threat, IReadOnlyList<string> Honors, string SuccessionLaw, IReadOnlyList<Option> LawOptions,
    string TaxPolicy, IReadOnlyList<Option> TaxOptions, IReadOnlyList<Option> ExchangeOptions, ThroneCard Throne)
{
    /// <summary>What the next rung asks and what the house has of it, one line for each thing; the same in a sentence; and what the
    /// house's legitimacy is made of (docs/TITLES.md, "Rungs that are earned" and "What legitimacy is made of").</summary>
    public IReadOnlyList<RungNeed> Needs { get; init; } = Array.Empty<RungNeed>();
    public string Earned { get; init; } = "";
    public LegitimacyCard? Made { get; init; }
}
public sealed record FleetLine(string Id, string Name, string Where, int Strength, int Readiness, bool Moving, string? Destination, int Eta, bool Office,
    string Composition, string? AdmiralName, int Veterancy, IReadOnlyList<Option> AdmiralOptions, IReadOnlyList<Option> MergeOptions, Option Refit,
    string Stance = "line", string Loadout = "guns", int Loyalty = 70, int Supply = 100, string? AdmiralId = null, string AdmiralStyle = "none", int Cap = 0,
    IReadOnlyList<Option>? StanceOptions = null, IReadOnlyList<Option>? LoadoutOptions = null, IReadOnlyList<Option>? StyleOptions = null, int Valour = 0, bool Achilles = false,
    string Away = "", string AwayName = "", string AwayPhase = "", int AwayTurns = 0, int Plunder = 0, int ExpeditionWins = 0, Option? Expedition = null, Option? Recall = null,
    string? CaptainId = null, string? CaptainName = null, string CaptainSays = "", IReadOnlyList<Option>? CaptainOptions = null, Option? RelieveCaptain = null, string Standing = "")
{
    /// <summary>The card's further words: a company's captain, the keep and fuel, a moved arrival, what comes after the course, no admiral (round 2, I).</summary>
    public FleetCard Card { get; init; } = FleetCard.None;
}
/// <summary>A nation beyond the Reach as the Reach sees it (docs/FOREIGN_NATIONS.md): its strength and regard, the war if there is one, its tribute if it pays.</summary>
public sealed record NationCard(string Id, string Name, string Temper, string Description, string Holds, int Strength, int FullStrength, int Disposition, bool AtWar, int WarSince, int ScoreReach, int ScoreNation,
    int Threshold, int Tribute, int Wealth, int Distance, int SubduedUntil, int Wars, bool RaidedLately, int Expeditions, Option War,
    string Ruler = "", string RulerNature = "", string Commander = "", int CommanderSkill = 0, string Marches = "", string Guard = "", int Nearest = 0,
    bool OnMap = false, bool Fallen = false, string Capital = "", string Worlds = "", string Fleets = "", string Occupied = "", string Lost = "",
    int HoldYears = 3, string Manner = "", string Ransom = "", string Watch = "", string WhoseWar = "", IReadOnlyList<Option>? Orders = null, int LosesAt = 0);
/// <summary>A battle about to be joined at the turn's end: our fleets share a system with an enemy's. <see cref="Chance"/> is ours, in a
/// hundred, by the staff's reckoning of the rounds (docs/MILITARY.md, "A battle in three rounds"); a battle already joined is not here.</summary>
public sealed record BattleBrief(string SystemId, string SystemName, string EnemyHouseId, string EnemyName, int OurHulls, int EnemyHulls, int Confidence, string OurStance, string TheirStance, int Edge, double OurPower, double TheirPower, int Chance = 50);
/// <summary>The campaign of the house, and the enemy worlds it could name (docs/MILITARY.md).</summary>
public sealed record CampaignCard(string? TargetId, string? TargetName, int TurnsLeft, IReadOnlyList<Option> Targets, int Cost);
/// <summary>A good on the Reach's market as the house sees it (docs/ECONOMY_MARKET.md): the price, what this house would pay and get for
/// one unit, the merchants' stock, the last years' prices, why it moved, and what the house holds and makes of it.</summary>
public sealed record GoodLine(string Id, string Name, double Price, double Base, double BuyUnit, double SellUnit, int Stock, int ChangePct, IReadOnlyList<double> History, string Cause,
    int Held, int NetPerTurn, bool CanBuy, bool CanSell, string? BuyRefusal, string? SellRefusal, int Deficit)
{
    /// <summary>The price where the house trades, in its own region (docs/REGIONS_TRADE.md), as it may be traded there, and that region's name; the Reach's own price where the regions have none of their own.</summary>
    public double Here { get; init; }
    public string HereName { get; init; } = "";
    /// <summary>All there is of the good in the Reach: the merchants' stock and every house's store (docs/ECONOMY_MARKET.md, "Cornering a good").</summary>
    public int All { get; init; }
    /// <summary>Who holds the most: the first few, and this house if it holds any.</summary>
    public IReadOnlyList<HolderLine> Holders { get; init; } = Array.Empty<HolderLine>();
    /// <summary>The house that holds a third or more of all there is now, if one does; whether that is half (a corner); its share; what it adds to the price the market aims at.</summary>
    public string CornerHouseId { get; init; } = "";
    public string CornerHouseName { get; init; } = "";
    public bool Cornered { get; init; }
    public bool CornerMine { get; init; }
    public int CornerSharePct { get; init; }
    public int PremiumPct { get; init; }
    /// <summary>The plain word: who holds it, if a house holds a third or more; and what a corner would take this house, or why it cannot be bought.</summary>
    public string CornerHeld { get; init; } = "";
    public string CornerTake { get; init; } = "";
    /// <summary>The ceiling an edict of maximum prices sets a unit (0 when none stands on the good), the year it lapses, and the price
    /// the market would stand at without it. <see cref="Price"/> is already held under it (docs/PERSONA_PLAYTEST.md B5).</summary>
    public double Ceiling { get; init; }
    public int CeilingUntil { get; init; }
    public double Uncapped { get; init; }
}
/// <summary>One house's store of a good and its share of all there is.</summary>
public sealed record HolderLine(string HouseId, string Name, string Accent, int Units, int SharePct, bool Mine);
/// <summary>The markets panel: every good, whether the house trades at the narrow spread, and whether an embargo closes them.</summary>
/// <summary>A house's public stake in a company: a tenth or more.</summary>
public sealed record StakeLine(string HouseId, string HouseName, string Accent, int Pct);
/// <summary>One listed company as the Exchange shows it (docs/ECONOMY_MARKET.md stage C).</summary>
public sealed record CompanyLine(string Id, string Name, string Sector, string SectorName, double Price, int ChangePct, IReadOnlyList<double> History, int Earnings, int Dividend, int YieldPct,
    int Shares, int Float, int Held, int HeldValue, int Cash, int PayoutPct, string ControllerId, string ControllerName, string ControllerAccent, bool Directed, bool Founded, bool Chartered,
    string Cause, IReadOnlyList<StakeLine> Stakes, IReadOnlyList<string> Ventures, string Description, bool GoldenShare, int OutlookPct, int CapValue, string MonopolyName);
/// <summary>The Exchange: the index, confidence, what moved the market, every listed company, and the house's paper.</summary>
public sealed record ExchangeCard(double Index, IReadOnlyList<double> IndexHistory, int IndexChangePct, int ConfidencePct, IReadOnlyList<string> Movers, IReadOnlyList<CompanyLine> Companies,
    int PaperValue, long DividendsDue, int LevyPct, IReadOnlyList<BondLine> Bonds, BondOffer? BondOffer, string? SteadyRefusal, bool IsTreasurer, bool IsEmperor = false, bool Proscribing = false);
/// <summary>A war bond the house holds (stage D), or one repaid as this year opened (<paramref name="Repaid"/> is its turn, -1 while it
/// stands; <paramref name="RepaidSum"/> what came back, in the books' hundreds). <paramref name="Coupon"/> is what it pays a year, to the
/// single credit.</summary>
public sealed record BondLine(string Id, string NationName, int Face, int YieldPct, int Bought, int Repaid = -1, int RepaidSum = 0, long Coupon = 0);
/// <summary>The bond the Reach is selling this year, if it is at war abroad.</summary>
public sealed record BondOffer(string NationId, string NationName, int Face, int YieldPct, int Held, int Cap, string? Refusal);
public sealed record MarketCard(IReadOnlyList<GoodLine> Goods, bool OwnMarket, bool Embargoed, int SpreadPct);
public sealed record MilitaryCard(IReadOnlyList<BattleBrief> Brief, CampaignCard Campaign, string MyStyle, IReadOnlyList<Option> MyStyleOptions, int MyValour, bool MyAchilles, int MyCap, IReadOnlyList<NationCard>? Nations = null);
/// <summary>A generic actionable option: an id the UI turns into a command, a label, and why it is disabled (null = available).</summary>
public sealed record Option(string Id, string Label, string? Refusal);
public sealed record ShipOption(string HoldingId, string ClassId, string Label, string? Refusal);
public sealed record HouseholdLine(string Id, string Name, int Age, string Sex, bool Hidden, bool Married, IReadOnlyList<Option> Actions);
/// <summary>A siege that is the house's business. <paramref name="Laying"/>: the house lays it, and chooses how to press it (FleetSystem.SiegeChoices).</summary>
public sealed record SiegeLine(string HoldingName, string BesiegerName, int Turns, int Required, bool Ours, string HoldingId = "", bool Laying = false);
public sealed record ThroneCard(string? ProclaimRefusal, string? SeizeRefusal, bool HoldsThrone, string? EmperorName);
public sealed record GreatCrisisCard(string Name, string? Stage, int Clock, int? NextAt, string Intensity, string Bloc, bool Resolved, string? HegemonName);
/// <summary>A war with a house. <c>Terms</c> is every peace that could be put to it now, each with what it would do and whether it
/// would be taken (docs/PLAYTHROUGH.md 9).</summary>
public sealed record WarLine(string EnemyHouseId, string EnemyName, int Since, int EnemyHulls, bool PeaceAvailable, string PeaceTooltip, bool TheyAreSuing)
{ public IReadOnlyList<HousePeace.Term> Terms { get; init; } = Array.Empty<HousePeace.Term>(); public int Lead { get; init; } public bool CanPay { get; init; }
  /// <summary>They are ahead and have sent their terms (docs/MILITARY.md, "A decided war ends"); and the year from which the war is weary
  /// and the side ahead takes its price for a peace.</summary>
  public bool TheyOfferTerms { get; init; } public int WearyFrom { get; init; } }
public sealed record BattleLine(string Text);
/// <summary>A choice as offered: <paramref name="Reason"/> is null when available, else why not ("requirements not met" — a trait,
/// skill or rank gate — or "cannot afford: 2 influence").</summary>
/// <summary>One answer to a report. <c>Stakes</c> is what it costs and gives the house in words, <c>Warn</c> what it would overdraw
/// (docs/PLAYTHROUGH.md 8: a choice is not made blind).</summary>
public sealed record ChoiceCard(string Id, string Label, string Cost, bool Available, string? Reason = null, string Stakes = "", string? Warn = null)
{ /// <summary>The same stakes as items, one to a chip (docs/VISUAL_SYSTEM.md 6): the year's pools it spends, then what it does to the
  /// house and the player, each with its icon, signed figure, before and after, and the person it is about.</summary>
  public IReadOnlyList<StakeItem> Items { get; init; } = Array.Empty<StakeItem>();
  /// <summary>Its requirements in words and whether each holds now, for the choice's tooltip.</summary>
  public IReadOnlyList<StakeNeed> Needs { get; init; } = Array.Empty<StakeNeed>();
  /// <summary>What the answer does, in words, for the tooltip: an answer to a question the game is waiting on says it, as its window does.</summary>
  public string Says { get; init; } = ""; }
public sealed record BriefingCard(BriefingItem Item, string Title, string Tier, bool Setpiece, string Body, bool Resolved, IReadOnlyList<ChoiceCard> Choices)
{ /// <summary>The words of the answer that was given, once it has been.</summary>
  public string Answer { get; init; } = "";
  /// <summary>Which occasion this report is of: the battle, the ruling and its sum, the office, the world (docs/PLAYTHROUGH.md, reports).</summary>
  public string Facts { get; init; } = "";
  /// <summary>A question the game is waiting on (docs/EVENTS.md, "Answers the game waits on"), not a report drawn from the deck: its answers
  /// are commands, and it has a deadline of its own.</summary>
  public bool Waiting { get; init; }
  /// <summary>Its deadline, said plainly ("Answer by the end of year 34"), and what comes of leaving it; "" for a report of the deck.</summary>
  public string Due { get; init; } = "";
  public string Lapse { get; init; } = "";
  /// <summary>Where it is answered in full, and the link's words ("dynasty:marriages", "Set other terms in Dynasty, under Marriages").</summary>
  public string Go { get; init; } = "";
  public string GoSays { get; init; } = ""; }
public sealed record MemberLine(string Name, string Detail, bool Alive, int Disposition, string Bond);
public sealed record ConnectionLine(string Id, string Name, string HouseName, string Detail, int Disposition, string Bond, IReadOnlyList<string> Flags, bool Hostile,
    IReadOnlyList<Option> Actions);
public sealed record DamperOption(string CrisisId, string DamperId, string Label, string Tooltip, bool Available);
public sealed record CrisisLine(string Id, string Name, int Severity, int Since, string? Author, IReadOnlyList<DamperOption> Dampers);
public sealed record CrisisClock(string Counters, IReadOnlyList<CrisisLine> Active, IReadOnlyList<string> Causable);
public sealed record CourtModel(int Turn, string Era, string Mode, int Generation, bool DynastyDead, bool Quiet,
    CharacterCard Character, PoolsLine Pools, TreasuryLine Treasury, IReadOnlyList<HoldingCard> Holdings, StandingCard? Standing,
    IReadOnlyList<FleetLine> Fleets, IReadOnlyList<WarLine> Wars, IReadOnlyList<BriefingCard> Briefing, string HouseName, string HouseAccent,
    IReadOnlyList<MemberLine> Members, IReadOnlyList<ConnectionLine> Connections, CrisisClock? Crises, IReadOnlyList<string> Chronicle,
    IReadOnlyList<HouseholdLine> Household, IReadOnlyList<SiegeLine> Sieges, string? EpilogueText,
    IReadOnlyList<AdvisorReport> Advisors, GreatCrisisCard? GreatCrisis,
    LedgerCard? Ledger = null, IReadOnlyList<BusinessCard>? Businesses = null, IReadOnlyList<VentureOption>? Ventures = null, IReadOnlyList<ClaimOption>? Claims = null,
    IReadOnlyList<ReclaimOption>? Reclaims = null, CapitalCard? Capital = null, Option? Petition = null, IReadOnlyList<Option>? Procure = null, IReadOnlyList<string>? Deposits = null, SenateCard? Senate = null, ChanceryCard? Chancery = null, MilitaryCard? Military = null, MarketCard? Market = null, AssetsCard? Assets = null, ExchangeCard? Exchange = null, YearAhead? Ahead = null);

public static class CourtProjection
{
    private static readonly IRng NoRng = new SplitMix64Rng(0);
    public const int ChronicleLines = 10;

    public static CourtModel Build(TurnController tc, ContentDatabase content)
    {
        // nothing changes while a projection is built, so pure questions are answered once (ReadCache)
        bool opened = !ReadCache.Active; if (opened) ReadCache.Open();
        try { return BuildNow(tc, content); } finally { if (opened) ReadCache.Close(); }
    }
    private static CourtModel BuildNow(TurnController tc, ContentDatabase content)
    {
        using var perf_ = Perf.Time("proj:Build");
        var w = tc.World;
        var p = w.Protagonist ?? throw new InvalidOperationException("No protagonist.");
        var house = w.House(p.HouseId) ?? throw new InvalidOperationException($"House '{p.HouseId}' missing.");
        var ctx = new CommandContext(w, NoRng);

        var character = new CharacterCard(
            p.Name, house.Name, house.AccentColor,
            content.Titles.NameOf(house.Title, w.Era),
            content.Careers.RankName(p.CareerTrack, p.CareerRank, w.Era) ?? $"rank {p.CareerRank}",
            content.Careers.ById(p.CareerTrack)?.Name ?? p.CareerTrack,
            p.Age, p.Alive,
            p.NatureTraits.OrderBy(t => t, StringComparer.Ordinal).ToList(),
            p.AptitudeTraits.OrderBy(t => t, StringComparer.Ordinal).ToList(),
            AmbitionSystem.NameIn(w, p.Ambition, content.Traits.AmbitionOf(p.Ambition)?.Name ?? p.Ambition),   // "Rise at Court" under a throne, as the You window has it (round 3: "two ambitions")
            p.Stress, p.Flags.Contains(DynastySystem.BrokenFlag), w.HasFlag(DynastySystem.RegencyFlag),
            p.Flags.FirstOrDefault(f => f.StartsWith("background:")) is { } bg ? content.Backgrounds.ById(bg["background:".Length..])?.Name : null);

        var pools = tc.PlayerPools;
        var t = house.Treasury;

        var holdings = new List<HoldingCard>();
        foreach (var h in w.HoldingsOf(house.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var spec = content.Holdings.Spec(h.Specialization);
            var builds = new List<BuildOption>();
            // a house with fleets that burn helium-3 is shown the helium depot first (round 2, I-12: "the war gamer never found it")
            bool burns = w.Fleets.Values.Any(f => f.OwnerId == house.Id && FleetSystem.Burns(f));
            foreach (var b in content.Holdings.Buildings.OrderBy(b => b.Megastructure).ThenBy(b => burns && b.Id == FleetSystem.DepotId ? 0 : 1).ThenBy(b => b.Id, StringComparer.Ordinal))
            {
                if (!b.FitsSpecialization(h.Specialization) || h.Buildings.Contains(b.Id)) continue;
                if (b.RequiresDeposit != null && (w.Galaxy?.System(h.SystemId)?.Deposit(b.RequiresDeposit) ?? 0) == 0) continue;   // nothing here to work
                var cmd = new BuildCommand(p.Id, h.Id, b.Id, content.Holdings, content.Titles);
                // the prospectus: what it would net a year at this year's prices, and how long until it has paid for itself
                double perYear = Economy.WorthOf(w, b.Yield) * (b.RequiresDeposit != null ? Math.Max(1, w.Galaxy?.System(h.SystemId)?.Deposit(b.RequiresDeposit) ?? 1) : 1) - Economy.WorthOf(w, b.Upkeep); double cost = Economy.WorthOf(w, b.Cost);
                string payback = perYear > 0.5 ? $"pays for itself in {Counted.Years((long)(Math.Ceiling(cost / perYear)))}" : "does not pay in coin";
                string years = b.BuildTurns > 1 ? $" · {b.BuildTurns} years: {SharesSaid(b.Cost, b.BuildTurns)}" : b.BuildTurns == 1 ? " · a year" : "";
                builds.Add(new BuildOption(h.Id, b.Id, $"{(b.Megastructure ? "Raise" : "Build")} {b.Name}  ({Bundle(b.Cost)}{years})",
                    (b.Id == Economy.GranaryId ? $"unrest eases {Economy.GranaryCalm} more each year" : b.Id == "supply_depot" ? "your fleets are in supply within 2 lanes of here, not 1" : b.Id == FleetSystem.DepotId ? FleetSystem.DepotDoes : $"yield {Bundle(b.Yield)}") + (b.Upkeep.IsEmpty() ? "" : $" · upkeep {Bundle(b.Upkeep)}") + $" · worth {Money.Show(perYear)} credits a year now · {payback}" + (b.MinTitleRank > 0 ? $" · needs the rank of {Progression.Title.StyleOf(Progression.Title.OfRank(b.MinTitleRank), w.Era)}" : "") + (cmd.Refusal(ctx) is { } why ? $" · {why}" : ""), cmd.CanExecute(ctx)));
            }
            bool canRaise = new RaiseFleetCommand(p.Id, h.Id, content.Fleets, content.ShipClasses, null, content.Titles).CanExecute(ctx);
            var ships = new List<ShipOption>();
            foreach (var cls in content.ShipClasses.Defs)
            {
                var rc = new RaiseFleetCommand(p.Id, h.Id, content.Fleets, content.ShipClasses, cls.Id, content.Titles);
                // all in at this year's prices beside the bundle, as a building's cost is given in the build table: a hull's credits are the least of
                // its price, and a cruiser read as 400 credits against a barracks quarter's 1,600 (docs/ECONOMY.md, "The scale of things")
                ships.Add(new ShipOption(h.Id, cls.Id, $"Lay down {Counted.A(cls.Name.ToLowerInvariant())}  ({Bundle(cls.Cost)}: about {Money.Show(Economy.WorthOf(w, cls.Cost))} in all at this year's prices) · atk {cls.Attack} / def {cls.Defense}" + (cls.Upkeep.IsEmpty() ? "" : $" · keep {Bundle(cls.Upkeep)} a year") + $" · {2 * content.Fleets.FuelHullsPerUnit} hulls in port burn 1 helium-3 a year, {content.Fleets.FuelHullsPerUnit} at rest near home, {content.Fleets.FuelHullsPerUnit / FleetSystem.FuelAtSea} under way · a new squadron starts at readiness 60", rc.Refusal(ctx)));
            }
            holdings.Add(new HoldingCard(h.Id, h.Name, spec?.Name ?? h.Specialization, w.Galaxy?.System(h.SystemId)?.Name,
                h.Population, spec is { MaxPopulation: > 0 } ? spec.MaxPopulation + (h.IsPlanet && SystemWorks.Any(w) ? SystemWorks.Population(w, content.Holdings, h.SystemId) : 0) : 0, h.Unrest, SystemWorks.WorldSlotsUsed(w, content.Holdings, h), SystemWorks.WorldSlots(w, content.Holdings, h),   // one count, the system panel's: what stands, what is rising and the works on the world (docs/PLAYTHROUGH.md, buildings)
                h.Buildings.Select(b => content.Holdings.Building(b)?.Name ?? b).ToList(), builds,
                canRaise, $"Lay down a hull at {h.Name}  ({Bundle(content.Fleets.ShipCost)})", ships, w.Sieges.ContainsKey(h.Id),
                h.Kind, w.Char(h.GovernorId) is { } gov ? (gov.Alive ? gov.Name : $"nobody: {gov.Name} is dead, and the chair is empty") : null,   // a dead governor is not left in the chair on the screen
                w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority && c.Id != h.GovernorId).OrderByDescending(c => c.Skill("administration")).ThenBy(c => c.Id, StringComparer.Ordinal)
                    .Select(c => new Option(c.Id, $"Name {c.Name} governor of {h.Name}  (1 influence · administration {c.Skill("administration")})", new AppointGovernorCommand(p.Id, h.Id, c.Id).Refusal(ctx))).ToList(),
                h.Culture,
                h.Prosperity, tc.Economy?.ProsperityTarget(w, h) ?? 50,
                new Option("invest", $"Invest in {h.Name}  ({Money.Credits(content.Businesses.Finance.InvestCredits)} for +{content.Businesses.Finance.InvestProsperity} prosperity: the world's yields are scaled by its prosperity, and it drifts back toward what its buildings and governor support by 5 a year)", new InvestCommand(p.Id, h.Id, content.Businesses).Refusal(ctx)),
                w.Galaxy?.System(h.SystemId)?.Belt ?? 0,
                h.GovernorId.Length > 0 && h.GovernorId != p.Id ? Opinion.Of(w, h.GovernorId, p.Id) : 100, w.Char(h.GovernorId)?.Skill("administration") ?? 0, w.Char(h.GovernorId)?.NatureTraits.Contains("Ambitious") == true));
        }

        // the ledger, the ventures and the belts (GDD §17)
        LedgerCard? ledger = null; var businessCards = new List<BusinessCard>(); var ventureOptions = new List<VentureOption>(); var claimOptions = new List<ClaimOption>();
        // the one reckoning of the year (docs/MONEY.md, "One ledger"): the ledger here and each good's year on the Exchange are the top bar's
        var yearAhead = YearAhead.For(w, content.Holdings, tc.Economy, tc.Fleets, house, content.Trade, tc.Household);
        if (tc.Economy is { } eco)
        {
            var bc = content.Businesses; var f = bc.Finance;
            var lg = yearAhead?.Ledger ?? eco.Compute(w, house.Id, tc.Fleets);
            if (house.Wealth == 0 && w.Houses.Values.All(h => h.Wealth == 0)) eco.Reckon(w);
            // the house's own worth as it stands now, to the credit, and the others' as the year opened: one figure for it on every screen (E-08)
            var worthParts = Wealth.PartsExact(w, house, content.Holdings, bc, eco); long worthNow = worthParts.Sum(x => x.credits);
            int worthH = (int)Math.Round(worthNow / (double)Money.PerUnit, MidpointRounding.AwayFromZero);
            var table = Wealth.Ranked(w).Select(x => new WealthLine(x.house.Id, x.house.Name, x.house.AccentColor, x.house.Id == house.Id ? worthH : x.wealth, Wealth.TierFor(w, x.house.Id), x.house.Id == house.Id))
                .OrderByDescending(x => x.Mine ? worthNow : (long)x.Wealth * Money.PerUnit).ThenByDescending(x => x.Mine).ThenBy(x => x.HouseId, StringComparer.Ordinal).ToList();
            var lender = house.LenderId.Length > 0 ? w.House(house.LenderId)?.Name : null;
            var (standLent, standOwes) = SenateActs.StandingLoan(w, f, house.Id); int standEach = Math.Min(standOwes, f.LoanInstalment);   // the standing loan as the Usury Law leaves it
            ledger = new LedgerCard(lg.Lines, lg.Net, worthH, Wealth.RankNow(w, house.Id, worthNow), TheHouses.Count(w), Wealth.TierFor(w, house.Id), house.Debt, lender, standLent, standOwes, house.Debt > 0 ? Lending.InstalmentOf(w, house, f) : standEach,
                new Option("loan", $"Borrow {Money.Credits(standLent)} (owe {Money.Show(standOwes)}, {Money.Show(standEach)} a year)", new TakeLoanCommand(p.Id, bc).Refusal(ctx)),
                new Option("repay", $"Clear the debt ({Money.Credits(house.Debt)})", new RepayLoanCommand(p.Id).Refusal(ctx)), table) { WealthNow = worthNow, WealthParts = worthParts };
            var vs = tc.Ventures;
            foreach (var b in w.BusinessesOf(house.Id))
            {
                var def = bc.Def(b.Kind); if (def == null) continue;
                var delta = eco.VentureLine(w, b);
                var holder = w.PlanetHolder(b.SystemId); int value = eco.VentureWorth(w, b);   // the one worth: card, sale, bid and wealth (K-05)
                var bids = vs == null || b.CompanyId.Length > 0 ? new List<VentureBid>() : vs.Bidders(w, b).Take(3).Select(x => new VentureBid(x.house.Id, x.house.Name, x.house.AccentColor, x.bid, w.PlanetHolder(b.SystemId) == x.house.Id)).ToList();
                bool enlarging = ProjectSystem.Underway(w, house.Id, Project.Expansion, b.Kind, b.Id);
                string expandCost = def.BuildTurns > 1 ? $"{Bundle(def.ExpandCost)} over {def.BuildTurns} years" : Bundle(def.ExpandCost);
                int earnsNow = eco.VentureEarnings(w, b), price = vs != null ? vs.MarketPrice(w, b) : value;
                businessCards.Add(new BusinessCard(b.Id, b.Name, def.Name, w.Galaxy?.System(b.SystemId)?.Name, b.Level, def.MaxLevel, delta.IsEmpty() ? "" : SignedBundleExact(delta),
                    eco.CharterPaid(w, b) is > 0 and var charter ? $"{Money.Credits(charter)} a year to {w.House(holder!)?.Name}" : null, value,
                    new Option("expand", b.Level >= def.MaxLevel ? "At its height" : enlarging ? "Being enlarged" : ExpandSays(w, eco, vs, content.Trade, house, b, def, lg.Net, expandCost, content.Holdings), new ExpandBusinessCommand(p.Id, b.Id, bc).Refusal(ctx)),
                    new Option("sell", $"Sell on the open market for {Money.Credits(price)}", vs == null ? "no market for ventures" : new SellVentureCommand(p.Id, b.Id, "", vs).Refusal(ctx)),
                    Earnings: earnsNow, MarketPrice: price, Bids: bids, CompanyName: b.CompanyId.Length > 0 ? w.Company(b.CompanyId)?.Name : null, Enlarging: enlarging)
                {
                    WorthSays = vs?.WorthSays(w, b) ?? "", SaleSays = vs?.SaleSays(w, b) ?? "",
                    Record = b.LastJudged < 0 ? "" : b.LastEarned > 0 ? $"When it was judged as year {b.LastJudged} opened it earned {Money.Signed(b.LastEarned)} at that year's prices, and paid its way."
                        : $"When it was judged as year {b.LastJudged} opened it earned {Money.Signed(b.LastEarned)} at that year's prices: a year without a profit, {b.LosingYears} of {VentureSystem.FailsAfter}. {(earnsNow > 0 ? $"At this year's prices it earns {Money.Signed(earnsNow)}: if they hold{(vs?.MayBreak(w, b) is { Length: > 0 } mb ? $" and {mb}" : "")}, it pays its way when it is judged next." : "At this year's prices it earns nothing either.")}",
                    EarnsExact = (long)Math.Round(Economy.WorthOf(w, delta) * Money.PerUnit), Moved = vs?.WhyMoved(w, b) ?? "", Swing = SwingOf(def),
                    RangeSays = vs != null && (VentureSystem.Moves(def, delta) || HouseValue.Of(w, content.Trade, house.Id, lg.Net, delta, content.Holdings).Flood.Length > 0) && vs.Range(w, b) is var vr && VentureSystem.Ranges(vr)
                        ? VentureSystem.RangeSays(vr, 0, Money.SignedExact((long)Math.Round(Economy.WorthOf(w, delta) * Money.PerUnit)), "") : ""
                });
            }
            if (w.Galaxy != null)
            {
                var own = w.HoldingsOf(house.Id).Select(h => h.SystemId).ToHashSet();
                var wilds = NationSystem.Wilds(w); var places = w.Galaxy.Systems.Values.Where(s => !wilds.Contains(s.Id) || own.Contains(s.Id)).OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
                foreach (var def in bc.Defs)
                    foreach (var sys in places)
                    {
                        var refusal = new FoundBusinessCommand(p.Id, def.Id, sys.Id, bc, content.Holdings, content.Titles).Refusal(ctx);
                        if (refusal != null && !own.Contains(sys.Id)) continue;
                        var (marketYear, _) = vs != null ? vs.Prospectus(w, house.Id, def, sys.Id) : (0, double.PositiveInfinity);
                        // EARNS and PAYS BACK at the price the house would get, after its spread and its own weight, given what it makes (K-01)
                        var pline = vs != null ? vs.ProspectLine(w, house.Id, def, sys.Id) : new Resources();
                        var sale = vs != null ? HouseValue.Of(w, content.Trade, house.Id, lg.Net, pline, content.Holdings) : new SaleWorth(0, 0, "", "");
                        int perYear = vs != null ? sale.PerYear : 0; double payback = perYear > 0 ? Economy.WorthOf(w, def.Cost) / sale.Worth : double.PositiveInfinity;
                        // a kind that swings or floods: a range over the last five years' prices, wars and spiking goods (round 2, K-04)
                        // at the price the house would get, as EARNS and the one-figure payback are (the Paradox player's round 3, bug 13: "2 to 4
                        // years" at the market's price in the column, 7 years at the house's in the same row's tooltip)
                        var vr = vs != null && (VentureSystem.Moves(def, pline) || sale.Flood.Length > 0) ? vs.ProspectRange(w, house.Id, def, sys.Id, sale.Share) : (0, 0, 0);
                        string span = VentureSystem.RangeSays(vr, Economy.WorthOf(w, def.Cost), Money.SignedExact((long)Math.Round(sale.Worth * Money.PerUnit)), double.IsInfinity(payback) ? "never" : Counted.Years((long)Math.Ceiling(payback)), atHouse: true);
                        var region = w.Galaxy.Region(sys.RegionId);
                        ventureOptions.Add(new VentureOption(def.Id, def.Name, def.Description, sys.Id, sys.Name, Bundle(def.Cost), refusal, perYear, double.IsInfinity(payback) ? "never, at these prices" : $"{Counted.Years((long)(Math.Ceiling(payback)))}",
                            def.BuildTurns, Bundle(ProjectSystem.Split(def.Cost, def.BuildTurns).First), def.Sector)
                        { Swing = SwingOf(def), RegionId = sys.RegionId, RegionName = region?.Name ?? "", PaybackYears = double.IsInfinity(payback) ? int.MaxValue : (int)Math.Min(int.MaxValue - 1, Math.Ceiling(payback)),
                          Yields = vs != null ? SignedBundleExact(pline) : "", Shares = SharesSaid(def.Cost, def.BuildTurns), MarketPerYear = marketYear, Flood = sale.Flood, SaleSays = sale.Says,
                          EarnsExact = (long)Math.Round(sale.Worth * Money.PerUnit), MarketExact = (long)Math.Round(Economy.WorthOf(w, pline) * Money.PerUnit),
                          PaybackSpan = span.Length > 0 && vr.years > 0 ? VentureSystem.PaybackSpan(Economy.WorthOf(w, def.Cost), vr) : "", RangeSays = span });
                    }
                // lanes from the house's own systems, one search from all of them at once: the belts within reach are listed first (docs/QOL_PLAYTEST.md 9)
                var lanes = new Dictionary<string, int>(StringComparer.Ordinal); var frontier = new Queue<string>();
                foreach (var s0 in w.HoldingsOf(house.Id).Where(h => h.SystemId.Length > 0).Select(h => h.SystemId).Distinct().OrderBy(x => x, StringComparer.Ordinal)) { lanes[s0] = 0; frontier.Enqueue(s0); }
                while (frontier.Count > 0) { var cur = frontier.Dequeue(); foreach (var n in w.Galaxy.Neighbors(cur)) if (!lanes.ContainsKey(n)) { lanes[n] = lanes[cur] + 1; frontier.Enqueue(n); } }
                bool holdsNone = lanes.Count == 0;
                foreach (var sys in w.Galaxy.Systems.Values.Where(s => s.Belt > 0).OrderBy(s => s.Id, StringComparer.Ordinal))
                    claimOptions.Add(new ClaimOption(sys.Id, sys.Name, sys.Belt, w.Holdings.Values.Count(h => h.IsClaim && h.SystemId == sys.Id), new StakeClaimCommand(p.Id, sys.Id, content.Holdings, bc).Refusal(ctx),
                        holdsNone ? -1 : lanes.TryGetValue(sys.Id, out int ln) ? ln : int.MaxValue, w.Holdings.Values.Any(h => h.IsClaim && h.SystemId == sys.Id && h.OwnerId == house.Id))
                    { Yield = eco.ClaimYield(w, house.Id, sys.Id), Stake = ClaimSystem.StakeCost(w, content.Holdings, bc, sys.Id).Credits, StakeSays = ClaimSystem.StakeSays(w, content.Holdings, bc, sys.Id), StakeWas = ClaimSystem.StakeWas(w, content.Holdings, bc, sys.Id) });
            }
        }

        StandingCard? standing = null;
        if (tc.Progression is { } prog)
        {
            var next = prog.NextTitle(w, house.Id);
            var paths = new List<PathOption>();
            if (next != null)
            {
                string rung = next.NameIn(w.Era);
                string? Why(string? rule, bool afford, string cost) => rule ?? (afford ? null : "needs " + cost);
                bool sz = new SeizeTitleCommand(p.Id, prog).CanExecute(ctx), pt = new PetitionTitleCommand(p.Id, prog).CanExecute(ctx), cl = new ClaimTitleCommand(p.Id, prog).CanExecute(ctx);
                paths.Add(new PathOption("seize", "Seize it by force", SeizeSays(w, house), sz)
                { Cost = "2 treasury actions and 1 agent", Refusal = sz ? null : Why(prog.SeizeRefusal(w, p.Id), false, "2 treasury actions and 1 agent this year"), Confirm = $"The house takes the rank of {rung} by force. Its legitimacy stays where it is, so the rank stands above what the house is thought to deserve, and every house fears it the more. One rung a year." });
                bool voted = prog.Voted(next);
                // a rank the Senate does not vote on is asked for, and granted, without a vote: the button does not promise one (the playtest of
                // 2026-12, politician W6: "Petition the Senate" granted at once with no vote)
                paths.Add(new PathOption("petition", voted ? "Petition the Senate" : w.IsImperium ? "Petition the throne" : "Ask for it by merit", voted ? "By merit: the petition goes before the Senate, which votes on it at the end of next year. The house rises only if it is carried. It gives no legitimacy." : "By merit: granted to a house thought to deserve it. It gives no legitimacy.", pt)
                {
                    Cost = "2 influence", Refusal = pt ? null : Why(prog.PetitionRefusal(w, p.Id), false, "2 influence"),
                    Confirm = voted ? $"The house's petition for the rank of {rung} goes before the Senate. It is voted at the end of next year like any motion: the houses may be lobbied until then, and the house rises only if it is carried. Thrown out, the house may ask again in {Counted.Years(ProgressionSystem.AskAgainYears - 1)} after the vote. Its legitimacy stays as it is either way."
                        : $"The house is granted the rank of {rung}. Its legitimacy stays as it is. One rung a year."
                });
                paths.Add(new PathOption("claim", "Press a claim", "By a claim the house holds: it launders the rise, and leaves a trail.", cl)
                { Cost = "1 influence, 2 agents", Refusal = cl ? null : Why(prog.ClaimRefusal(w, p.Id), false, "1 influence and 2 agents"), Confirm = $"The house presses its claim and takes the rank of {rung} (+12 legitimacy). The claim is spent, and the way it was pressed leaves a trail. One rung a year." });
            }
            var honors = new HonorSystem(content.Honors).Held(p).Select(h => h.Name).ToList();
            var laws = SetSuccessionLawCommand.Laws.Select(l => new Option(l, l, new SetSuccessionLawCommand(p.Id, l).CanExecute(ctx) ? null : (house.SuccessionLaw == l ? "current law" : "no influence"))).ToList();
            var taxes = content.Holdings.TaxPolicies.Select(t => new Option(t.Id, $"{t.Name} ({Money.Signed(t.CreditsBonus)} credits a holding, unrest {t.UnrestDrift:+#;−#;0})", new SetTaxPolicyCommand(p.Id, t.Id, content.Holdings).CanExecute(ctx) ? null : "current")).ToList();
            var exchange = content.Holdings.Rates.Select(r => new Option($"{r.Give}>{r.Get}", $"{Money.Of(r.Give, r.GiveAmount)} {Resource.Label(r.Give)} for {Money.Of(r.Get, ExchangeCommand.Received(w, house.Id, r, content.Holdings, 1))} {Resource.Label(r.Get)}" + (ExchangeCommand.HasExchange(w, house.Id, content.Holdings) ? "" : " (half: the house has no exchange of its own)"),
                new ExchangeCommand(p.Id, r, content.Holdings).CanExecute(ctx) ? null : $"needs {Money.Of(r.Give, r.GiveAmount)} {Resource.Label(r.Give)} (the house has {Money.HeldOf(house.Treasury, r.Give)})")).ToList();
            var emperor = ThroneSystem.Emperor(w);
            var throne = new ThroneCard(new ProclaimImperiumCommand(p.Id, content.Titles).Refusal(ctx), new SeizeThroneCommand(p.Id, content.Titles, content.Friction).Refusal(ctx),
                house.Title == "emperor", emperor?.Name);
            standing = new StandingCard(house.Legitimacy, w.Counter("title_instability"),
                house.Claims.OrderBy(c => c, StringComparer.Ordinal).ToList(), next?.NameIn(w.Era), next?.LegitimacyRequirement ?? 0, paths,
                string.Join(" · ", house.SphereInfluence.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key} {k.Value}")),
                w.Counter("threat"), honors, house.SuccessionLaw, laws, house.TaxPolicy, taxes, exchange, throne)
            { Needs = LegitimacyProjection.Needs(w, house, prog), Earned = LegitimacyProjection.Says(w, house, prog), Made = LegitimacyProjection.Of(w, house) };
        }

        var fleetSys = tc.Fleets; var abroad = NationSystem.AtWar(w);
        var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id).OrderBy(f => f.Id, StringComparer.Ordinal)
            .Select(f => new FleetLine(f.Id, f.Name, f.IsAway ? "beyond the Reach" : w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId, f.Strength, f.Readiness, f.Moving,
                f.Moving ? w.Galaxy?.System(f.DestinationId)?.Name ?? f.DestinationId : null, f.Eta, f.Office,
                fleetSys.Describe(f), f.AdmiralId.Length > 0 ? w.Char(f.AdmiralId)?.Name : null, f.Veterancy,
                FleetCard.Admirals(w, house, f, p, ctx),   // with each one's tactics, and whether the command keeps them from standing (round 2, I-11)
                FleetCard.MergeCandidates(w, f).OrderBy(o => o.Id, StringComparer.Ordinal)
                    .Select(o => new Option(o.Id, $"Fold {o.Name} into {f.Name} · {((FleetSystem.AdmiralOf(w, f) ?? FleetSystem.AdmiralOf(w, o)) is { } keeps ? keeps.Name + " commands" : "no admiral")}", new MergeFleetsCommand(p.Id, o.Id, f.Id).Refusal(ctx))).ToList(),
                new Option("refit", RefitFleetCommand.Terms(w, f) is { To: > 0 } rt ? $"Refit {f.Name}  ({rt.Materials} materials, to readiness {rt.To}{(rt.To < 100 ? ", in the field" : "")})" : $"Refit {f.Name}  ({RefitFleetCommand.MaterialsPerHull * f.Strength} materials, to readiness 100)", new RefitFleetCommand(p.Id, f.Id).Refusal(ctx)),
                StanceOptions: FleetSystem.Stances.Select(st => new Option(st, st, new SetStanceCommand(p.Id, f.Id, st).Refusal(ctx))).ToList(),
                LoadoutOptions: FleetSystem.Loadouts.Select(l => new Option(l, l, new SetLoadoutCommand(p.Id, f.Id, l).Refusal(ctx))).ToList(),
                Stance: f.Stance, Loadout: f.Loadout, Loyalty: f.Loyalty, Supply: f.Supply, AdmiralId: f.AdmiralId.Length > 0 ? f.AdmiralId : null,
                AdmiralStyle: f.AdmiralId.Length > 0 && w.Char(f.AdmiralId) is { } adm ? SetCommandStyleCommand.StyleOf(adm) : "none", Cap: f.AdmiralId.Length > 0 ? fleetSys.CommandCap(w.Char(f.AdmiralId)) : 0,
                StyleOptions: f.AdmiralId.Length > 0 ? new[] { "front", "flag", "none" }.Select(st => new Option(st, st, new SetCommandStyleCommand(p.Id, f.AdmiralId, st).Refusal(ctx))).ToList() : null,
                Valour: f.AdmiralId.Length > 0 ? w.Counter(FleetSystem.ValourKey(f.AdmiralId)) : 0, Achilles: f.AdmiralId.Length > 0 && (w.Char(f.AdmiralId)?.Flags.Contains(FleetSystem.AchillesFlag) ?? false),
                Away: f.Away, AwayName: f.IsAway ? content.Nations.Def(f.Away)?.Name ?? f.Away : "", AwayPhase: f.AwayPhase, AwayTurns: f.AwayTurns, Plunder: f.Plunder, ExpeditionWins: f.ExpeditionWins,
                Expedition: abroad != null && !f.IsAway && !NationSystem.OnMap(w, abroad.Id) ? new Option(abroad.Id, $"Send against {Counted.Mid(content.Nations.Def(abroad.Id)?.Name ?? abroad.Id)}", new SendExpeditionCommand(p.Id, f.Id, abroad.Id, content.Fleets, content.Nations).Refusal(ctx)) : null,
                Recall: f.IsAway ? new Option(f.Id, "Recall", new RecallExpeditionCommand(p.Id, f.Id, content.Nations).Refusal(ctx)) : null,
                // the captain under the admiral, the officers of the service who could be one, and where the fleet stands as a whole (docs/MILITARY.md, "Commanding a navy")
                CaptainId: FleetSystem.CaptainOf(w, f)?.Id, CaptainName: FleetSystem.CaptainOf(w, f)?.Name,
                CaptainSays: FleetSystem.CaptainOf(w, f) is { } cap ? $"{content.Careers.RankName(cap.CareerTrack, cap.CareerRank, w.Era) ?? "officer"} · discipline {cap.Skill("discipline")}, gunnery {cap.Skill("gunnery")}: readiness +{FleetSystem.CaptainDrills(w, f)} a year at anchor, {FleetSystem.CaptainHolds(w, f)} less lost a year under way"
                    + (FleetSystem.Commander(w, f) == cap ? " · commands the fleet" : $" · +{(FleetSystem.CaptainFactor(w, f) - 1) * 100:0}% in a fight by gunnery") : "",
                CaptainOptions: w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority && c.CareerTrack == "military").OrderByDescending(c => c.CareerRank).ThenByDescending(c => c.Skill("discipline")).ThenBy(c => c.Id, StringComparer.Ordinal)
                    .Select(c => new Option(c.Id, $"Make {c.Name} captain ({content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) ?? "officer"}, {c.Age} · discipline {c.Skill("discipline")}, gunnery {c.Skill("gunnery")}){(w.Fleets.Values.FirstOrDefault(x => x.Id != f.Id && x.CaptainId == c.Id) is { } leaves ? $", who leaves {leaves.Name} without a captain" : "")} · 1 agent", new AppointCaptainCommand(p.Id, f.Id, c.Id).Refusal(ctx))).ToList(),
                RelieveCaptain: new Option("relieve", "Relieve the captain", new RelieveCaptainCommand(p.Id, f.Id).Refusal(ctx)),
                Standing: fleetSys.Stands(w, f)) { Card = FleetCard.Of(w, house, f, fleetSys, content, p, ctx) }).ToList();

        var wars = new List<WarLine>();
        foreach (var enemy in w.EnemiesOf(house.Id))
        {
            var war = w.Wars.FirstOrDefault(x => x.Between(house.Id, enemy)); if (war == null) continue;   // a war with a nation is the Reach's, and is shown with the nations
            var peace = new SueForPeaceCommand(p.Id, enemy, content.Fleets);
            bool can = peace.CanExecute(ctx);
            bool refuses = !tc.Fleets.WouldAcceptPeace(w, enemy, house.Id);
            bool suing = w.LivingCharacters().Any(c => c.HouseId == enemy && c.Flags.Contains(FleetSystem.SuingForPeaceFlag));
            bool offering = w.LivingCharacters().Any(c => c.HouseId == enemy && c.Flags.Contains(FleetSystem.OfferingTermsFlag));
            wars.Add(new WarLine(enemy, w.House(enemy)?.Name ?? enemy, war.Since, FleetSystem.StrengthOf(w, enemy), can,
                can ? "" : refuses ? "They smell victory: their hulls far outnumber yours." : "No Influence left this year.", suing)
                { Terms = HousePeace.Terms(w, tc.Fleets, content.Fleets, house.Id, enemy), Lead = war.Lead(house.Id), CanPay = pools.Get(Pool.Influence) >= content.Fleets.PeaceCost,
                  TheyOfferTerms = offering, WearyFrom = war.Since + content.Fleets.WarWearinessTurns });
        }

        var briefing = new List<BriefingCard>();
        foreach (var item in tc.Briefing)
        {
            var fired = item.Fired;
            var text = content.Text(fired.Def.Id);
            var ectx = new EvalContext(w, fired.Binding, NoRng, content);
            var choices = item.Resolved ? new List<ChoiceCard>() : tc.Offer(item).Select(oc =>
            {
                string cost = oc.Choice.Cost.Count == 0 ? "" : string.Join(", ", oc.Choice.Cost.Select(c => $"{c.Value} {c.Key}"));
                string? reason = oc.Available ? null
                    : !tc.Engine.IsChoiceAvailable(fired, w, oc.Choice.Id) ? ChoiceStakes.Unmet(oc.Choice, ectx)
                    : "this year's " + string.Join(" and ", oc.Choice.Cost.Where(c => pools.Get(c.Key) < c.Value).Select(c => $"{c.Key} is spent ({pools.Get(c.Key)} left of the {c.Value} it takes)"));
                // the stakes as items (docs/VISUAL_SYSTEM.md 6): what the year's pools give up first, then what the choice does
                var items = oc.Choice.Cost.Where(c => c.Value != 0).Select(c => new StakeItem("pool:" + c.Key, ChoiceStakes.PoolIcon(c.Key), -c.Value, Counted.Figure(-c.Value),
                    (c.Key == Pool.Treasury ? Counted.TreasuryActions(c.Value) : c.Key == Pool.Agents ? Counted.Agents(c.Value) : $"{c.Value} {c.Key}") + " this year", false, pools.Get(c.Key).ToString(), Counted.Figure(pools.Get(c.Key) - c.Value))).Concat(ChoiceStakes.Items(oc.Choice, ectx, p)).ToList();
                return new ChoiceCard(oc.Choice.Id,
                    text?.ChoiceOf(oc.Choice.Id, fired.Version) is { } ct ? TextRenderer.Substitute(ct, ectx) : oc.Choice.Id,
                    cost, oc.Available, reason, ChoiceStakes.Of(oc.Choice, ectx, p), oc.Available ? ChoiceStakes.Overdraws(oc.Choice, ectx, p) : null)   // a locked choice says why once, not its overdraft again
                    { Items = items, Needs = ChoiceStakes.Needs(oc.Choice, ectx), Says = ReportFacts.ChoiceSays(w, fired.Def, oc.Choice) };
            }).ToList();
            // the words of the version the card was drawn in (docs/EVENTS.md, "Versions")
            briefing.Add(new BriefingCard(item, TextRenderer.Substitute(text?.TitleOf(fired.Version) ?? fired.Def.Id, ectx), fired.Def.Tier.ToString().ToUpperInvariant(),
                fired.Def.Tier == EventTier.Setpiece, string.IsNullOrWhiteSpace(text?.BodyOf(fired.Version)) ? "" : TextRenderer.Substitute(text!.BodyOf(fired.Version), ectx), item.Resolved, choices)
                { Facts = ReportFacts.For(w, fired.Def, content, fired.Binding), Answer = item.Resolved && item.ChosenId.Length > 0 ? (text?.ChoiceOf(item.ChosenId, fired.Version) is { } answered ? TextRenderer.Substitute(answered, ectx) : item.ChosenId) : "" });
        }
        // the questions the game is waiting on, after the year's reports (docs/EVENTS.md, "Answers the game waits on"): each answer a command
        foreach (var item in tc.Questions)
        {
            var q = item.Question!;
            var choices = item.Resolved ? new List<ChoiceCard>() : q.Answers.Select(a => new ChoiceCard(a.Id, a.Label, "", a.Refusal == null, a.Refusal, string.Join(" · ", a.Items.Select(i => i.Words)), a.Warn)
                { Items = a.Items, Says = a.Says }).ToList();
            briefing.Add(new BriefingCard(item, q.Title, "SITUATION", false, q.Body, item.Resolved, choices)
                { Facts = q.Facts, Waiting = true, Due = Question.DueSays(q.Due, w.Turn), Lapse = q.Lapse, Go = q.Go, GoSays = q.GoSays,
                  Answer = item.Resolved ? q.Answers.FirstOrDefault(a => a.Id == item.ChosenId)?.Label ?? "" : "" });
        }

        var members = house.Members.Select(w.Char).Where(c => c != null && c!.Id != p.Id).Select(c => c!)
            .Select(c => { var rel = w.GetRelationship(c.Id, p.Id); return new MemberLine(c.Name,
                c.Alive ? $"{ImperialCourt.Station(w, c, content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) ?? $"rank {c.CareerRank}")}, {c.Age}" : "dead",
                c.Alive, Opinion.Of(w, c.Id, p.Id), BondName(rel)); }).ToList();

        var suitors = w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age >= DynastySystem.AgeOfMajority && c.Sex != "" && !ProposeMarriageCommand.IsMarried(w, c.Id))
                      .OrderByDescending(c => c.Id == p.Id).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        var suitor = suitors.FirstOrDefault();
        var connections = w.LivingCharacters().Where(c => c.HouseId != house.Id).OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c =>
            {
                var rel = w.GetRelationship(c.Id, p.Id); int d = Opinion.Of(w, c.Id, p.Id);
                var actions = new List<Option>();
                // no match and no knife is offered against a child (GDD §14): the court does not list what the house would not do
                if (c.Age >= DynastySystem.AgeOfMajority)
                {
                    // a choice of who (docs/PLAYTHROUGH.md, Medium, Family, F11): each of the house who could be matched with them, yourself first
                    var could = suitors.Where(s => s.Sex != c.Sex).Take(4).ToList(); if (could.Count == 0 && suitor != null) could.Add(suitor);
                    foreach (var s in could)
                    {
                        var pm = new ProposeMarriageCommand(p.Id, s.Id, c.Id, content.Titles);
                        actions.Add(new Option("marry:" + s.Id, $"Propose {(s.Id == p.Id ? "yourself" : s.Name)} ⚭ {c.Name} by treaty  (2 influence)", pm.Refusal(ctx)));
                    }
                    var kill = new AssassinateCommand(p.Id, c.Id, content.Friction);
                    actions.Add(new Option("assassinate", $"Arrange an accident  (2 agents · {AssassinateCommand.OddsSays(w, p, c)})", kill.CanExecute(ctx) ? null : "unreachable, or no agents"));
                }
                // the one on the throne is the Emperor or the Empress first, the service second (round 2, F-03)
                return new ConnectionLine(c.Id, c.Name, w.House(c.HouseId)?.Name ?? c.HouseId, ImperialCourt.IsMonarch(w, c) ? ImperialCourt.Station(w, c, content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era)) : content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) ?? (c.Age < DynastySystem.AgeOfMajority ? $"child, {c.Age}" : $"{c.Age}, untitled"), d, BondName(rel),
                    c.Flags.Where(f => !f.StartsWith("background:")).OrderBy(f => f, StringComparer.Ordinal).ToList(), d < -20, actions);
            }).ToList();

        var household = w.Characters.Values.Where(c => c.Alive && c.HouseId == house.Id && c.Id != p.Id).OrderBy(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal)
            .Select(c =>
            {
                var acts = new List<Option>();
                if (c.Flags.Contains(FamilySystem.DefiantFlag)) acts.Add(new Option("defiant", $"{c.Name} is defiant; answer it in the briefing", "informational"));
                if (c.Age < DynastySystem.AgeOfMajority)
                    acts.Add(c.Flags.Contains(DynastySystem.HiddenFlag)
                        ? new Option("recall", $"Recall {c.Name} {(w.IsImperium ? "to court" : "home")}", new RecallCommand(p.Id, c.Id).CanExecute(ctx) ? null : "")
                        : new Option("foster", $"Foster {c.Name} away, hidden  (1 agent)", new FosterCommand(p.Id, c.Id).CanExecute(ctx) ? null : "no agents"));
                return new HouseholdLine(c.Id, c.Name, c.Age, c.Sex, c.Flags.Contains(DynastySystem.HiddenFlag), ProposeMarriageCommand.IsMarried(w, c.Id), acts);
            }).ToList();

        /* the sieges that are the house's business: its own worlds invested, and the ones its own fleets are laying. Strangers' sieges are the map's to show. */
        var sieges = w.Sieges.Values.Where(s => s.BesiegerId == house.Id || w.Holding(s.HoldingId)?.OwnerId == house.Id).OrderBy(s => s.HoldingId, StringComparer.Ordinal)
            .Select(s => new SiegeLine(w.Holding(s.HoldingId)?.Name ?? s.HoldingId, w.House(s.BesiegerId)?.Name ?? s.BesiegerId, s.Turns, s.Required, w.Holding(s.HoldingId)?.OwnerId == house.Id, s.HoldingId, s.BesiegerId == house.Id)).ToList();
        // the story is told when the line ends, or while the player's own house sits a throne it took: not because some other house took one (docs/THRONE.md)
        string? epilogue = w.IsDynastyDead || (w.HasFlag(ThroneSystem.ProclaimedFlag) || w.HasFlag(ThroneSystem.SeizedFlag)) && ThroneSystem.Emperor(w)?.Id == house.Id ? Epilogue.Generate(w, content) : null;
        var advisors = AdvisorReports.Build(w, content, YearAhead.For(tc, content), tc.Economy);
        GreatCrisisCard? great = null;
        if (content.GreatCrisis is { } gc)
        {
            var stage = tc.GreatCrisis.CurrentStage(w);
            int idx = w.WorldCounters.TryGetValue(GreatCrisisSystem.StageCounter, out var si) ? si : -1;
            var hegemon = w.Houses.Values.FirstOrDefault(h => h.Bloc == GreatCrisisSystem.HegemonBloc);
            great = new GreatCrisisCard(gc.Name, stage?.Id, w.Counter(GreatCrisisSystem.ClockCounter),
                idx + 1 < gc.Stages.Count ? gc.Stages[idx + 1].At : null, w.CrisisIntensity, house.Bloc, w.HasFlag(GreatCrisisSystem.ResolvedFlag), hegemon?.Name);
        }

        CrisisClock? clock = null;
        if (tc.Crises is { } crises)
        {
            var active = new List<CrisisLine>();
            foreach (var a in w.Crises.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                var def = crises.Def(a.Id);
                var dampers = new List<DamperOption>();
                if (def != null)
                    foreach (var d in def.Dampers)
                    {
                        bool can = new ApplyDamperCommand(p.Id, crises, def, d).CanExecute(ctx);
                        dampers.Add(new DamperOption(def.Id, d.Id, $"{d.Name} (−{d.Relief})" + (d.Cost.Count > 0 ? $"  [{string.Join(", ", d.Cost.Select(c => $"{c.Value} {c.Key}"))}]" : ""),
                            can ? $"Takes {d.Relief} from its severity. It does this: {CrisisFacts.Does(d.Effects)}." : !ctx.PoolsOf(p.Id).CanAfford(d.Cost) ? $"You cannot pay for it this year: it costs {string.Join(", ", d.Cost.Select(c => $"{c.Value} {c.Key}"))}." : "Closed to you now: what it needs does not hold. The lines under the crisis say what.", can));
                    }
                active.Add(new CrisisLine(a.Id, def?.Name ?? a.Id, a.Severity, a.TurnStarted, a.Organic ? null : w.Char(a.AuthorId)?.Name ?? a.AuthorId, dampers));
            }
            clock = new CrisisClock(
                $"unrest {w.Counter("unrest")} · corruption {w.Counter("corruption")} · goodwill {w.Counter("goodwill")} · coalition pressure {w.Counter("coalition_pressure")} · incursions {w.Counter(FleetSystem.IncursionsCounter)} · battles {w.Counter(FleetSystem.BattlesCounter)} · conquests {w.Counter(FleetSystem.ConquestsCounter)}",
                active, crises.Causable(w, NoRng).Select(c => c.Name).ToList());
        }

        var chronicle = w.History.Skip(Math.Max(0, w.History.Count - ChronicleLines)).Reverse().Select(h => $"T{h.Turn}  {h.Text}").ToList();

        return new CourtModel(w.Turn, w.Era, w.Mode, w.Counter("generation") + 1, w.IsDynastyDead, tc.Briefing.Count == 0,
            character, new PoolsLine(pools.Influence, pools.Treasury, pools.Agents),
            new TreasuryLine(t.Credits, t.Materials, t.Manpower, t.Influence, t.Exotics, t.Credits < 0, t.Helium3, t.RareEarths, t.Isotopes),
            holdings, standing, fleets, wars, briefing, house.Name, house.AccentColor, members, connections, clock, chronicle, household, sieges, epilogue, advisors, great,
            ledger, businessCards, ventureOptions, claimOptions,
            w.Holdings.Values.Where(h => h.FormerOwnerId == house.Id && w.House(h.OwnerId)?.Bloc == RegionSystem.FreeholdsBloc).OrderBy(h => h.Id, StringComparer.Ordinal)
                .Select(h => new ReclaimOption(h.Id, h.Name, w.House(h.OwnerId)!.Name, ReclaimFreeholdCommand.Price(w, h, house.Id), new ReclaimFreeholdCommand(p.Id, h.Id).Refusal(ctx))).ToList(),
            w.Galaxy is { Capital.Length: > 0 } cg ? new CapitalCard(cg.System(cg.Capital)?.Name ?? cg.Capital, RegionSystem.CapitalHolder(w)?.Id, RegionSystem.CapitalHolder(w)?.Name, RegionSystem.CapitalHolder(w)?.Id == house.Id) : null,
            new Option("petition_fief", $"Petition {PetitionFiefCommand.Grantor(w, house.Id)?.Name ?? (w.IsImperium ? "the court" : "the chair")} for a {(w.IsImperium ? "fief" : "prefecture")}  (3 influence)", new PetitionFiefCommand(p.Id).Refusal(ctx)),
            Resource.Strategic.Where(r => r != Resource.Isotopes).Select(r => { var bc = new BuyGoodCommand(p.Id, r, 3, content.Trade); var q = bc.Quote(w); return new Option("procure_" + r, $"Buy 3 {Resource.Label(r)} on the market" + (q.Exact > 0 ? $"  ({Money.Exact(q.Exact)} credits)" : ""), q.Refusal); }).ToList(),
            Economy.Deposits(w, house.Id).OrderBy(x => x, StringComparer.Ordinal).ToList(),
            BuildSenate(w, p, house, tc.Senate, ctx, tc.Fleets),
            BuildChancery(w, p, house, content.Policies, ctx, content.Offices, content.Holdings), Military: BuildMilitary(w, p, house, tc.Fleets, content.Fleets, ctx, content.Nations, tc.Senate), Market: BuildMarket(w, p, house, content, tc, yearAhead), Assets: BuildAssets(w, p, house, content, tc, ctx), Exchange: BuildExchange(w, p, house, content, tc), Ahead: yearAhead);
    }

    private static string BondName(Relationship? rel) => rel?.Bond is { } b && b != BondType.None ? b.ToString().ToLowerInvariant() : "";

    private static string HastenYear(Project x, int pct, bool extraOnly)
    {
        var (due, extra) = ProjectSystem.HastenDue(x, pct); if (extraOnly) return Bundle(extra);
        var all = due.Clone(); foreach (var r in Resource.All) all.Add(r, extra.Get(r)); return Bundle(all);
    }
    /// <summary>A venture whose earnings are a bet says what on (docs/UPSTART.md, U2): the figure in the list is this year's, and a
    /// warehouse or a shipyard that shows nothing this year is not broken, it is waiting.</summary>
    public static string SwingOf(BusinessDef def)
    {
        var parts = new List<string>();
        if (def.WarCredits != 0) parts.Add($"{Money.Signed(def.WarCredits)} a level for each war being fought");
        if (def.PeaceCredits > 0) parts.Add($"{Money.Signed(def.PeaceCredits)} a level while there is no war");
        if (def.SpikeCredits > 0) parts.Add($"{Money.Signed(def.SpikeCredits)} a level for each good whose price is spiking");
        return string.Join(" · ", parts);
    }
    /// <summary>How a venture's earnings move with war and peace, in a sentence's words, not the table's signed cells ("+200 a level for each
    /// war being fought", the Old Lion playthrough of 2026-12-17): "200 credits more a year at each level for every war being fought".</summary>
    public static string SwingSaid(BusinessDef def)
    {
        static string By(int c) => $"{Money.Show(Math.Abs(c))} credits {(c > 0 ? "more" : "less")} a year at each level";
        var parts = new List<string>();
        if (def.WarCredits != 0) parts.Add($"{By(def.WarCredits)} for every war being fought");
        if (def.PeaceCredits > 0) parts.Add($"{By(def.PeaceCredits)} while there is no war");
        if (def.SpikeCredits > 0) parts.Add($"{By(def.SpikeCredits)} for every good whose price is spiking");
        return parts.Count <= 1 ? string.Join("", parts) : string.Join(", ", parts.Take(parts.Count - 1)) + ", and " + parts[^1];
    }
    /// <summary>What an empty bundle says: a word, never a dash standing for nothing (the owner's style, docs/VISUAL_SYSTEM.md rule 9).</summary>
    public const string Nothing = "nothing";
    /// <summary>A bundle in words ("1,200 credits, 3 materials"), or <see cref="Nothing"/> when it holds nothing.</summary>
    /// <summary>How a cost is paid over the years, in words whose shares add up to it: "1,200 credits, 6 materials now, then 1,100
    /// credits, 6 materials the year after"; "400 credits now and as much each year for 2 more years" when the shares are even
    /// (<see cref="ProjectSystem.Schedule"/>; docs/PERSONA_PLAYTEST.md B2).</summary>
    public static string SharesSaid(Resources cost, int years)
    {
        var shares = ProjectSystem.Schedule(cost, years); if (shares.Count <= 1) return Bundle(cost) + " at once";
        bool Same(Resources a, Resources b) => Resource.All.All(k => a.Get(k) == b.Get(k));
        int same = shares.Skip(1).TakeWhile(x => Same(x, shares[0])).Count(); var rest = shares.Skip(1 + same).ToList();
        string said = Bundle(shares[0]) + " now" + (same > 0 ? $"{(rest.Count == 0 ? " and" : ",")} as much each year for {Counted.Of(same, "more", "year")}" : "");
        for (int i = 0; i < rest.Count; i++)
            said += $", then {Bundle(rest[i])}" + (i == rest.Count - 1 ? (same == 0 && rest.Count == 1 ? " the year after" : " in the last year") : "");
        return said;
    }
    /// <summary>What the Expand plate of a venture says (docs/PERSONA_PLAYTEST.md, round 1, K-02: "I paid 3,700 for a number I could not
    /// see"): what the next level costs, what the venture would then earn a year at this year's prices and how much more that is, the
    /// more at the price the house would get for it, and when that pays back what the enlargement costs.</summary>
    private static string ExpandSays(World w, Economy eco, VentureSystem? vs, TradeRules t, House house, Business b, BusinessDef def, Resources houseNet, string expandCost, HoldingCatalog? holdings)
    {
        var next = new Business { Id = b.Id, Name = b.Name, OwnerId = b.OwnerId, Kind = b.Kind, SystemId = b.SystemId, Level = b.Level + 1, Founded = b.Founded, CompanyId = b.CompanyId };
        var now = eco.VentureLine(w, b); var then = eco.VentureLine(w, next); var more = new Resources { Coin = then.Coin - now.Coin };
        foreach (var r in Resource.All) more.Set(r, then.Get(r) - now.Get(r));
        // to the single credit, as the card's headline says what it earns now (round 2, K-04: one yield on a card)
        long nowX = (long)Math.Round(Economy.WorthOf(w, now) * Money.PerUnit), nextX = (long)Math.Round(Economy.WorthOf(w, then) * Money.PerUnit);
        var sale = HouseValue.Of(w, t, house.Id, houseNet, more, holdings); long saleX = (long)Math.Round(sale.Worth * Money.PerUnit);
        double cost = Economy.WorthOf(w, def.ExpandCost); int years = sale.Worth > 0 ? Math.Max(1, (int)Math.Ceiling(cost / sale.Worth - 1e-9)) : 0;
        string s = $"Expand to level {b.Level + 1}: {expandCost}; then {Money.SignedExact(nextX)} a year at this year's prices ({Money.SignedExact(nextX - nowX)} more"
            + (saleX != nextX - nowX ? $", {Money.SignedExact(saleX)} more at the price your house would get" : "") + ")"
            + (years > 0 ? $", pays back in {Counted.Years(years)}" : ", and it never pays back at these prices");
        // a venture that swings or floods: the more over the last five years' prices, wars and spiking goods, and its payback as a range
        if (vs != null && (VentureSystem.Swings(def) || sale.Flood.Length > 0) && vs.MoreRange(w, b, sale.Share) is var mr && VentureSystem.Ranges(mr))
            s += $". Over the last {Counted.Years(mr.years)}' prices, wars and spiking goods the more would have been {VentureSystem.RangeSaid(mr)} a year at the price your house would get, paying back in {VentureSystem.PaybackSpan(cost, mr)}";
        return s + (sale.Flood.Length > 0 ? ". " + sale.Flood : "");
    }

    /// <summary>The same with its credits to the single credit, its odd coin and all ("+750 credits, +2 helium-3"): what a venture's line
    /// books, so its words and its worth agree (docs/PERSONA_PLAYTEST.md, round 1, K-23: "Earns +800 ... it yields +700 credits").</summary>
    public static string SignedBundleExact(Resources r)
    {
        long credits = (long)r.Credits * Money.PerUnit + r.Coin;
        var parts = new List<(bool up, string text)>();
        if (credits != 0) parts.Add((credits > 0, $"{Money.SignedExact(credits)} {Resource.Label(Resource.Credits)}"));
        foreach (var k in Resource.All.Where(k => k != Resource.Credits && r.Get(k) != 0)) parts.Add((r.Get(k) > 0, $"{Money.SignedOf(k, r.Get(k))} {Resource.Label(k)}"));
        return parts.Count == 0 ? Nothing : string.Join(", ", parts.OrderByDescending(p => p.up).Select(p => p.text));
    }

    /// <summary>A bundle with its signs, for what a year adds and takes: "+3 helium-3, −100 credits" (the true minus).</summary>
    public static string SignedBundle(Resources r)
    {
        var parts = Resource.All.Where(k => r.Get(k) != 0).OrderByDescending(k => r.Get(k) > 0).Select(k => $"{Money.SignedOf(k, r.Get(k))} {Resource.Label(k)}").ToList();
        return parts.Count == 0 ? Nothing : string.Join(", ", parts);
    }

    /// <summary>A cost in all, every part of it named, for a plate: "2,300 credits and 13 materials in all" (round 4, the newcomer: the
    /// Found button said "2,300 credits in all", and the 13 materials it took were not on it).</summary>
    public static string InAll(Resources cost)
    {
        var parts = Resource.All.Where(k => cost.Get(k) != 0).Select(k => $"{Money.Of(k, cost.Get(k))} {Resource.Label(k)}").ToList();
        return (parts.Count == 0 ? Nothing : SenateSystem.AndList(parts)) + " in all";
    }

    public static string Bundle(Resources r)
    {
        var parts = Resource.All.Where(k => r.Get(k) != 0).Select(k => $"{Money.Of(k, r.Get(k))} {Resource.Label(k)}").ToList();
        return parts.Count == 0 ? Nothing : string.Join(", ", parts);
    }

    /// <summary>What seizing the next rung costs and who would stand against it (persona playtest, round 1, C-19: "I would want to see the
    /// coalition's strength before I try"): the cost in words, the fear of the house as it stands and what a seizure adds to it, the
    /// houses whose heads think ill enough of yours to band against it, with their hulls, and the house's own.</summary>
    public static string SeizeSays(World w, House house)
    {
        var myHead = Economy.HeadOf(w, house); int threat = w.Counter("threat"), mine = FleetSystem.StrengthOf(w, house.Id);
        var against = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { } hh && myHead != null && (w.GetRelationship(hh.Id, myHead.Id)?.Disposition ?? 0) <= SeizeFearAt)
            .Select(h => (h, hulls: FleetSystem.StrengthOf(w, h.Id))).OrderByDescending(x => x.hulls).ThenBy(x => x.h.Id, StringComparer.Ordinal).ToList();
        string who = against.Count == 0 ? "No house thinks ill enough of yours to lead one yet."
            : "Those who would be gladdest to: " + SenateSystem.AndList(against.Take(5).Select(x => $"{x.h.Name} ({Counted.Hulls(x.hulls)})").ToList()) + (against.Count > 5 ? $", and {Counted.Houses(against.Count - 5)} more" : "")
              + $", {Counted.Hulls(against.Sum(x => x.hulls))} between them.";
        return $"By arms: the house's own ships behind it. It costs 2 treasury actions and 1 agent this year. Legitimacy does not rise with the rank, and every house fears you the more: "
            + $"the fear of your house stands at {threat}, a seizure adds {SphereSystem.SeizureThreat}, and at {SphereSystem.CoalitionThreshold} the rivals begin to band together against you. {who} Your own: {Counted.Hulls(mine)}.";
    }
    /// <summary>A head who thinks this ill of yours is counted among those who would band against a seizure.</summary>
    public const int SeizeFearAt = -10;

    /// <summary>How a bench stands on a motion, in one phrase (persona playtest, round 2, C-14: "the Sword divided, 6 for and 0 against"):
    /// for or against with two thirds of its seats; "divided" only when both sides are above nought; otherwise the side it has and the
    /// seats standing aside: "the Sword: 6 for, 30 standing aside".</summary>
    public static string BenchSays(string name, int forW, int againstW, int all)
    {
        int aside = all - forW - againstW;
        if (forW * 3 >= all * 2) return $"{name} for, {forW} of {all} seats";
        if (againstW * 3 >= all * 2) return $"{name} against, {againstW} of {all} seats";
        if (forW + againstW == 0) return $"{name} abstain, {all} seats";
        if (forW > 0 && againstW > 0) return $"{name} divided, {forW} for and {againstW} against of {all}";
        return $"{name}: {(forW > 0 ? forW + " for" : againstW + " against")}, {aside} standing aside";
    }

    /// <summary>The roll call of a motion decided (persona playtest, round 1, C-04): every house that was counted, the heaviest first, with
    /// its seats as counted, its vote and what lay behind it for your house.</summary>
    public static List<RollLine> RollOf(World w, Motion m, string mine)
    {
        if (m.Seats.Count == 0) return new List<RollLine>();   // a motion struck by a veto keeps the roll as it stood when struck (round 2, C-22)
        return m.Seats.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv =>
        {
            var h = w.House(kv.Key); string mark = m.Marks.GetValueOrDefault(kv.Key) ?? ""; bool me = kv.Key == mine;
            int vote = m.Votes.GetValueOrDefault(kv.Key);
            // a house fallen since the count is no longer in the world: named from its id, never the bare id (round 3: "kessler")
            string name = h?.Name ?? GoneName(kv.Key);
            return new RollLine(kv.Key, name, h?.AccentColor ?? "#888", kv.Value, vote, mark, mark == SenateSystem.MarkWhipped && vote == 0 ? "moved by your whip to stand aside" : MarkSays(mark, me), FactionSystem.Of(w, kv.Key)?.Name, me);
        }).ToList();
    }
    /// <summary>A house that has fallen since the roll was called, named as a house from its id: "House Kessler", not "kessler" (persona
    /// playtest, round 3: a raw lowercase id in the roll call).</summary>
    public static string GoneName(string houseId) =>
        "House " + string.Join(" ", houseId.Split('_', '-', ' ').Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    /// <summary>A roll call's mark in words, said of the house to the player (or of the player's own house).</summary>
    public static string MarkSays(string mark, bool mine = false) => mark switch
    {
        SenateSystem.MarkKept => mine ? "you kept your word" : "pledged to you, and kept it",
        SenateSystem.MarkBroke => mine ? "you broke your word" : "pledged to you, and broke it",
        SenateSystem.MarkWhipped => "turned by your whip",
        SenateSystem.MarkBought => "its vote bought by you",
        SenateSystem.MarkStruck => "bought by you, and the purse came out: the vote was struck",
        SenateSystem.MarkOwed => "a favour it owed you, spent",
        SenateSystem.MarkTraded => mine ? "your side of a vote for a vote" : "a vote for a vote with you",
        _ => ""
    };

    /// <summary>The docket and the history with every house's stance, and the motions the player could move with their legal targets.</summary>
    private static SenateCard BuildSenate(World w, Character p, House house, SenateSystem senate, CommandContext ctx, FleetSystem? fleets = null)
    {
        using var perf_ = Perf.Time("proj:BuildSenate");
        int Side(Motion m) => m.Open ? senate.WhipSide(w, m, house.Id) : 1;   // the way the whip button leans a house: the player's declared or leaned side, never the motion's (persona playtest, round 2, C-23)
        MotionCard Card(Motion m)
        {
            var def = senate.Motions.Def(m.Kind); var proposer = w.House(m.ProposerHouseId);
            string? targetName = def?.Target == "house" ? w.House(m.TargetId)?.Name : def?.Target == "region" ? w.Galaxy?.Regions.FirstOrDefault(r => r.Id == m.TargetId)?.Name : def?.Target == "edict" ? EdictSystem.Title(w, m.TargetId) : null;
            var stances = new List<StanceLine>();
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != house.Id).OrderByDescending(h => senate.Weight(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal))
                stances.Add(new StanceLine(h.Id, h.Name, h.AccentColor, senate.Weight(w, h.Id), senate.Stance(w, m, h.Id), m.Votes.ContainsKey(h.Id) || senate.Owes(w, m, h.Id),
                    m.Open ? new LobbyCommand(p.Id, m.Id, h.Id, Side(m)).Refusal(ctx) : "decided", m.Open ? new LobbyCommand(p.Id, m.Id, h.Id, Side(m), bribe: true).Refusal(ctx) : "decided",
                    FactionSystem.Of(w, h.Id)?.Name, FactionSystem.Leads(w, h.Id)) { BribePrice = SenateSystem.BribeCost(w, h, p) });
            var (f, a) = m.Open ? senate.Tally(w, m) : (m.ForWeight, m.AgainstWeight);
            bool againstMe = m.TargetId == house.Id && def != null && (def.LegitimacyTarget < 0 || def.EmbargoTurns > 0);
            var dv = m.Open ? senate.DefaultVote(w, m, house.Id) : (Stance: m.Votes.GetValueOrDefault(house.Id), By: SenateSystem.ByHead);
            return new MotionCard(m.Id, m.Kind, def?.Name ?? m.Kind, senate.ProposerName(w, m), SenateSystem.IsPetition(m) ? SenateSystem.EstateAccent : proposer?.AccentColor ?? "#888", targetName, (!m.Open && m.Said.Length > 0 ? m.Said : senate.Describe(w, m) + (senate.Ground(w, m) is { Length: > 0 } ground ? " " + ground : "")) + (m.Open ? ActToYou(w, house, senate, m, fleets) + senate.AgainSays(w, m) : ""), m.ProposedTurn, m.Open, m.Passed,
                f, a, m.Votes.GetValueOrDefault(house.Id), m.ProposerHouseId == house.Id, againstMe, stances, SenateSystem.IsPetition(m),
                m.Open ? new VetoCommand(p.Id, m.Id, senate.Offices, senate).Refusal(ctx) : "decided", m.Vetoed, m.Vetoed ? w.House(m.VetoedBy)?.Name ?? m.VetoedBy : null)
                { Swing = m.Swing, Default = dv.Stance, DefaultBy = dv.By, Close = m.Open && senate.IsClose(w, m, house.Id), Narrow = m.Open && SenateSystem.Narrow(f, a), Decides = m.Open && senate.Decides(w, m, house.Id),
                  Year = m.Open ? m.ProposedTurn : m.ResolvedTurn, Roll = m.Open ? Array.Empty<RollLine>() : RollOf(w, m, house.Id),
                  DeclaredSays = SenateSystem.DeclaredSays(m, house.Id), Waverers = m.Open ? senate.WaverersSays(w, m) : "", SoftWhips = m.Open ? senate.SoftWhipsSays(w, m, house.Id) : "", TakesOffice = senate.TakesOfficeSays(w, m, house.Id), WhipSide = Side(m), Withdrawn = m.Withdrawn,
                  ChairSays = m.Open ? string.Join(" ", new[] { LadderSystem.ChairSays(w, senate, m), senate.AheadSays(w, m) }.Where(x => x.Length > 0)) : "", VoteSays = m.Open ? senate.IfYouVoteSays(w, m, house.Id) : "" };
        }
        var docket = SenateSystem.Docket(w).Select(Card).ToList();
        var history = w.Motions.Where(m => m.Resolved).OrderByDescending(m => m.ResolvedTurn).ThenBy(m => m.Id, StringComparer.Ordinal).Take(8).Select(Card).ToList();
        var houses = w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Name, StringComparer.Ordinal).Select(h => (Id: h.Id, Name: h.Name)).ToList();
        var regions = w.Galaxy?.ReachRegions.OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => (Id: r.Id, Name: r.Name)).ToList() ?? new List<(string Id, string Name)>();
        var proposals = senate.Motions.Defs.Where(d => d.Id != "petition" && !d.Rank && SenateSystem.ThroneBars(w, d.Id) == null).Select(d =>   // under a throne the Republic's motions are not offered at all (persona loop, round 3: "Recall the Consul" under an Empress)
        {
            List<(string Id, string Name)> targets = d.Target == "house" ? houses.Where(x => (x.Id != house.Id || d.TargetSelfAllowed) && (!d.TargetMustBeAtWar || w.Wars.Any(x2 => x2.Involves(x.Id)))).ToList() : d.Target == "region" ? regions
                : d.Target == "nation" ? senate.Nations.Defs.Where(nd => w.Nation(nd.Id) is { } ns && (d.Interest == "foreign_peace" ? NationSystem.PeaceRefusal(w, senate.Nations, nd.Id) == null : (!ns.AtWar || ns.WarOf.Length > 0) && !ns.Fallen && !ns.Subdued(w.Turn))).OrderBy(nd => nd.Name, StringComparer.Ordinal).Select(nd => (Id: nd.Id, Name: nd.Name)).ToList()
                : d.Target == "edict" ? EdictSystem.Annullable(w).Select(e => (Id: e.Id, Name: EdictSystem.Title(w, e))).ToList() : new List<(string Id, string Name)>();   // the edicts the Senate may strike down (docs/EDICTS.md)
            var commissionable = senate.Offices.Defs.Where(o => !o.Elected).ToList();
            if (d.Office) targets = targets.Where(x => commissionable.Any(o => OfficeSystem.Candidate(w, o, x.Id) != null)).ToList();   // only houses with someone of the rank
            if (d.Interest == SenateSystem.LiftKind) targets = targets.Where(x => SenateSystem.Embargoed(w, x.Id)).ToList();   // only a house under embargo (C-27)
            if (d.Id == SenateSystem.RecallConsulKind) targets = targets.Where(x => w.House(x.Id) is { } th && ReachPeace.RecallRefusal(w, senate.Offices, th) == null).ToList();   // only a consul who made war on a senator (C-15)
            if (d.TargetSelfAllowed) targets = targets.OrderByDescending(x => x.Id == house.Id).ToList();   // your own house first, then the rest by name (docs/QOL_PLAYTEST.md, item 25)
            string firstOffice = d.Office && commissionable.Count > 0 ? commissionable[0].Id : "";
            var probe = new ProposeMotionCommand(p.Id, d.Id, targets.Count > 0 ? targets[0].Id : "", senate, firstOffice).Refusal(ctx);
            if (probe != null && targets.Count > 1 && (probe == "not against yourself" || probe == "already before the Senate" || probe.StartsWith("no one of") || probe.EndsWith("holds it already"))) probe = new ProposeMotionCommand(p.Id, d.Id, targets[1].Id, senate, firstOffice).Refusal(ctx);
            if (targets.Count == 0 && probe != null && probe.StartsWith("choose the ", StringComparison.Ordinal))   // nothing it could name: not "choose one first" (C-10)
                probe = d.Target switch { "house" => d.TargetMustBeAtWar ? "no house is at war" : d.Id == SenateSystem.RecallConsulKind ? "no consul has made war on a house of the Senate" : "there is no house it could name", "nation" => "there is no nation it could name", "edict" => "no edict in force may be struck down", "region" => "there is no region it could name", _ => probe };
            int cost = new ProposeMotionCommand(p.Id, d.Id, "", senate).Cost(w, house.Id, d);
            List<ActLawChoice>? laws = null;
            if (d.Law)
            {
                laws = senate.Policies.Laws.Where(l => l.Scope == "senate" && SenateActs.Dormant(w, l.Id) == null).OrderBy(l => l.Category, StringComparer.Ordinal).ThenBy(l => l.Name, StringComparer.Ordinal).Select(l =>
                {
                    string inForce = (PolicySystem.ReachOption(w, senate.Policies, l) ?? l.DefaultOption).Id;
                    var now = l.Option(inForce) ?? l.DefaultOption;   // what each option would do to the player's own house, in figures (docs/SENATE.md, "The Senate's law, enlarged")
                    return new ActLawChoice(l.Id, l.Name, l.Description, inForce, l.Options.Select(o => (o.Id, o.Name, Effects(o.Effects) + (o.Id != inForce && SenateActs.ToHouse(w, house, now, o, senate.Offices, fleets) is { Length: > 0 } you ? ". " + you.TrimEnd('.') : ""), new ProposeMotionCommand(p.Id, d.Id, "", senate, lawId: l.Id, optionId: o.Id).Refusal(ctx),
                        string.Join(", ", o.Opinions.OrderByDescending(kv => Math.Abs(kv.Value)).Select(kv => $"{(senate.Policies.Estate(kv.Key)?.Name ?? kv.Key).Replace("The ", "")} {(kv.Value > 0 ? "+" : kv.Value < 0 ? "−" : "")}{Math.Abs(kv.Value)}")))).ToList(), l.Category);
                }).ToList();
                var firstOpen = laws.SelectMany(l => l.Options).FirstOrDefault(o => o.Refusal == null); probe = firstOpen.Refusal ?? laws.SelectMany(l => l.Options).Select(o => o.Refusal).FirstOrDefault(r => r != "already the law of the Reach") ?? probe;
                if (laws.SelectMany(l => l.Options).Any(o => o.Refusal == null)) probe = null;
            }
            return new MotionProposal(d.Id, d.Name, d.Description.Replace("{proposer} moves", "You move").Replace("{proposer}", "You").Replace("{target}", d.Target == "house" ? "a house" : d.Target == "region" ? "a region" : d.Target == "nation" ? "a nation beyond the Reach" : d.Target == "edict" ? "an edict in force" : "").Replace("the office of {office}", "an office of the Reach").Replace("{office}", "an office of the Reach").Replace("{law}: {option}, throughout the Reach", "a law of the Reach, set as you choose for the whole Reach").Replace("{law}", "a law of the Reach").Replace("{option}", "so set"), cost, d.Target, targets, probe, d.Office,
                d.Office ? commissionable.Select(o => (Id: o.Id, Name: o.Name)).ToList() : null, d.Law, laws);
        }).ToList();
        int total = w.Houses.Values.Where(h => !World.Outsider(h.Id)).Sum(h => senate.Weight(w, h.Id));
        var offices = senate.Offices.Defs.Where(o => !(w.IsImperium && o.Elected)).Select(o =>   // no consul sits under a throne: the two chairs are not shown (round 3)
        {
            var h = OfficeSystem.Holding(w, o.Id); var hh = h != null ? w.House(h.HouseId) : null; var who = h != null && w.Char(h.CharacterId) is { Alive: true } living ? living : null;   // the living holder, never the dead (persona playtest, round 2, C-16)
            int hulls = o.CommandsFleets ? w.Fleets.Values.Where(f => f.Office).Sum(f => f.Strength) : 0;
            return new OfficeCard(o.Id, o.Name, o.Description, hh?.Id, hh?.Name, who?.Name, hh?.AccentColor, h?.SinceTurn ?? 0, hh?.Id == house.Id, OfficeSystem.Candidate(w, o, house.Id)?.Name, hulls, o.Track, o.MinRank, o.Elected) { Fell = OfficeSystem.FellSays(w, o.Id) };
        }).ToList();
        var factions = w.Factions.OrderByDescending(f => f.Members.Sum(h => senate.Weight(w, h))).ThenBy(f => f.Id, StringComparer.Ordinal).Select(f =>
        {
            var lh = w.House(f.LeaderHouseId);
            string platform = string.Join(" · ", f.Platform.Where(kv => kv.Value != 0).OrderByDescending(kv => Math.Abs(kv.Value)).Take(3).Select(kv => $"{(kv.Value > 0 ? "for" : "against")} {InProse(senate.Motions.Def(kv.Key)?.Name ?? kv.Key)}"));
            return new FactionCard(f.Id, f.Name, f.LeaderHouseId, lh?.Name ?? f.LeaderHouseId, f.Accent.Length > 0 ? f.Accent : lh?.AccentColor ?? "#888",
                f.Members.Select(h => (Id: h, Name: w.House(h)?.Name ?? h, Accent: w.House(h)?.AccentColor ?? "#888")).ToList(), f.Members.Sum(h => senate.Weight(w, h)),
                f.Members.Contains(house.Id), f.LeaderHouseId == house.Id, platform, f.Record, f.FormedTurn, new JoinFactionCommand(p.Id, f.Id).Refusal(ctx),
                f.Description, string.Join(", ", f.Estates.Select(e => senate.Policies.Estate(e)?.Name ?? e)), string.Join(" · ", f.Laws.Select(kv => $"{InProse(senate.Policies.Law(kv.Key)?.Name ?? kv.Key)}: {InProse(senate.Policies.Law(kv.Key)?.Option(kv.Value)?.Name ?? kv.Value)}")), f.PartyId.Length > 0);
        }).ToList();
        ElectionCard? election = null;
        if (Consulship.Elected(w, senate.Offices))   // under the Imperium no consul is elected (ElectionSystem.Due), so there is no count to show (docs/STEAM_REVIEW.md, item 8)
        {
            Func<string, int> wt = id => senate.Weight(w, id);
            var noms = ElectionSystem.Nominees(w, senate.Offices, wt); var tally = ElectionSystem.Tally(w, senate.Offices, wt, noms);
            election = new ElectionCard(ElectionSystem.CountIn(w), ElectionSystem.ConsulOffices(senate.Offices).First().TermTurns,
                noms.Select(n =>
                {
                    // a house standing alone is still of its bench (persona playtest, round 2, D-11: "House Corvan for independent", of the Optimates)
                    var f = n.partyId != null ? w.Factions.FirstOrDefault(x => x.Id == n.partyId) : FactionSystem.Of(w, n.houseId); var nh = w.House(n.houseId);
                    string party = f == null ? "independent" : n.partyId == null && noms.Any(o => o.partyId == f.Id) ? f.Name + ", standing apart from its nominee" : f.Name;
                    return (party, f?.Accent is { Length: > 0 } fa ? fa : "#C9D1DC", n.houseId, nh?.Name ?? n.houseId, nh?.AccentColor ?? "#888", tally.GetValueOrDefault(n.houseId));
                }).OrderByDescending(x => x.Item6).ToList(),
                w.HasFlag(ElectionSystem.StandFlag(house.Id)), new StandForConsulCommand(p.Id, senate.Offices).Refusal(ctx), ElectionSystem.IsConsul(w, senate.Offices, house.Id), ElectionSystem.MayVeto(w, senate.Offices, house.Id));
        }
        return new SenateCard(docket, history, proposals, senate.Weight(w, house.Id), total, senate.HasVoice(w, house.Id), SenateSystem.Embargoed(w, house.Id), Math.Max(0, w.Counter("embargo:" + house.Id) - w.Turn), offices,
            factions, new FoundFactionCommand(p.Id).Refusal(ctx), new LeaveFactionCommand(p.Id).Refusal(ctx), FoundFactionCommand.Followers(w, house.Id).Count, election,
            ChargeSystem.HeadAbroadSays(w, house, p.Id), ProposeMotionCommand.Barred(w, house, senate));
    }

    /// <summary>Battles about to be joined, the campaign, and the protagonist's own command style (docs/MILITARY.md).</summary>
    private static AssetsCard BuildAssets(World w, Character p, House house, ContentDatabase content, TurnController tc, CommandContext ctx)
    {
        using var perf_ = Perf.Time("proj:BuildAssets");
        var bc = content.Businesses; var vs = tc.Ventures;
        var projects = w.ProjectsOf(house.Id).OrderBy(x => x.Id, StringComparer.Ordinal).Select(x =>
        {
            var rush = new RushProjectCommand(p.Id, x.Id);
            return new ProjectCard(x.Id, x.Name, x.Kind, x.TurnsLeft, x.TurnsTotal, Bundle(x.Paid), Bundle(ProjectSystem.Remaining(x)), x.Paused ? "nothing while it is paused" : x.TurnsLeft > 1 ? Bundle(ProjectSystem.NextInstalment(x)) : "nothing more", x.Paused, x.Stalled,
                ProjectSystem.RushPremium(w, x), rush.Refusal(ctx), Bundle(ProjectSystem.Refund(x)), x.CompanyId.Length > 0 ? w.Company(x.CompanyId)?.Name : null)
            { Great = x.Great, Hastened = x.Hastened, HastenMissed = x.Hastened && x.HastenMissedTurn > 0 && x.HastenMissedTurn >= w.Turn - 1, HastenYear = x.Great ? HastenYear(x, content.Holdings.Rules.HastenPct, false) : "", HastenExtra = x.Great ? HastenYear(x, content.Holdings.Rules.HastenPct, true) : "",
              SharesPaid = Economy.WorthOf(w, x.Cost) is > 0 and var cw ? Math.Min(x.TurnsTotal, (int)Math.Round(x.TurnsTotal * Economy.WorthOf(w, x.Paid) / cw)) : x.TurnsTotal - x.TurnsLeft, Fate = ProjectSystem.FateSays(w, x) };
        }).ToList();
        var forSale = new List<ForSaleCard>(); var offers = new List<OfferCard>(); int losing = 0;
        if (vs != null)
        {
            foreach (var b in w.Businesses.Values.Where(b => b.OwnerId != house.Id && b.CompanyId.Length == 0 && bc.Def(b.Kind) != null).OrderBy(b => b.Id, StringComparer.Ordinal))
            {
                var owner = w.House(b.OwnerId); if (owner == null) continue;
                var (ask, refusal) = vs.Ask(w, b, house.Id);
                // what it would earn YOU: charters and the world's holder differ by owner
                var ghost = new Business { Id = b.Id, OwnerId = house.Id, Kind = b.Kind, SystemId = b.SystemId, Level = b.Level };
                var gline = vs.Economy.VentureLine(w, ghost);
                int perYear = (int)Math.Round(Economy.WorthOf(w, gline));
                bool distressed = owner.Treasury.Credits < 0 || owner.Debt > 0, onYours = w.PlanetHolder(b.SystemId) == house.Id;
                // a venture that would lose the buyer money is no investment: not offered, unless it works the buyer's own world, and then
                // with why one would buy it (the persona loop, round 2, K-12: "Cask Convoy Guard −300 never")
                if (perYear <= 0 && !onYours) { losing++; continue; }
                // one the owner will not sell has no price to pay back: its refusal is said, never "+100 never"
                string payback = refusal != null || ask <= 0 ? "not for sale" : perYear > 0 ? Counted.Years((long)Math.Ceiling((double)ask / perYear)) : "never";
                // what it pays and takes, its range and its price once bought, on the listing as on the card it would have (I34)
                bool priced = refusal == null && ask > 0; long perYearX = (long)Math.Round(Economy.WorthOf(w, gline) * Money.PerUnit);
                var gr = VentureSystem.Moves(bc.Def(b.Kind)!, gline) ? vs.Range(w, ghost) : (0.0, 0.0, 0);
                var held = new Business { Id = b.Id, OwnerId = house.Id, Kind = b.Kind, SystemId = b.SystemId, Level = b.Level, Founded = b.Founded, LosingYears = b.LosingYears };
                string ranged = VentureSystem.RangeSays(gr, priced ? ask : 0, Money.SignedExact(perYearX), priced ? payback : "");
                string detail = (gline.IsEmpty() ? "" : $"Bought, it would pay you {SignedBundleExact(gline)} a year at this year's prices, {Money.SignedExact(perYearX)} in all. ")
                    + (ranged.Length > 0 ? ranged + " " : "") + $"It would sell on the open market for {Money.Show(vs.MarketPrice(w, held))}.";
                forSale.Add(new ForSaleCard(b.Id, b.Name, bc.Def(b.Kind)!.Name, owner.Id, owner.Name, owner.AccentColor, w.Galaxy?.System(b.SystemId)?.Name, b.Level, perYear, ask,
                    refusal ?? (house.Treasury.Credits < ask ? $"needs {Money.Credits(ask)}" : null), payback, distressed, onYours)
                    { Why = perYear <= 0 ? $"It loses money at this year's prices: it is offered because it works your world, so its holder would sooner sell it to you: bought, it is yours to enlarge, or to sell to the open market for what its yards and plant fetch." : "", Detail = detail, Span = priced && VentureSystem.Ranges(gr) ? VentureSystem.PaybackSpan(ask, gr) : "" });
            }
            forSale = forSale.OrderBy(x => x.Refusal != null && !x.Refusal.StartsWith("needs ") ? 1 : 0).ThenByDescending(x => x.Distressed).ThenBy(x => x.PerYear > 0 ? (double)x.Ask / x.PerYear : 999).ThenBy(x => x.BusinessId, StringComparer.Ordinal).Take(14).ToList();
            foreach (var o in w.Offers.Where(o => o.ToHouseId == house.Id).OrderBy(o => o.Id, StringComparer.Ordinal))
            {
                var b = w.Business(o.BusinessId); if (b == null) continue;
                var ghost = new Business { Id = b.Id, OwnerId = house.Id, Kind = b.Kind, SystemId = b.SystemId, Level = b.Level };
                offers.Add(new OfferCard(o.Id, b.Name, bc.Def(b.Kind)?.Name ?? b.Kind, w.House(o.FromHouseId)?.Name ?? o.FromHouseId, w.Galaxy?.System(b.SystemId)?.Name, o.Price, (int)Math.Round(Economy.WorthOf(w, vs.Economy.VentureLine(w, ghost))), o.Reason,
                    new AcceptVentureOfferCommand(p.Id, o.Id, vs).Refusal(ctx)));
            }
        }
        return new AssetsCard(projects, forSale, offers) { Losing = losing };
    }

    private static ExchangeCard? BuildExchange(World w, Character p, House house, ContentDatabase content, TurnController tc)
    {
        using var perf_ = Perf.Time("proj:BuildExchange");
        var cs = tc.Companies; if (cs == null || !cs.Open || w.Market == null) return null; var m = w.Market; var r = cs.Rules;
        var lines = new List<CompanyLine>();
        foreach (var co in w.Companies.OrderByDescending(c => c.HeldBy(house.Id) > 0 || c.ControllerId == house.Id ? 1 : 0).ThenByDescending(c => CompanySystem.Cap(c)).ThenBy(c => c.Id, StringComparer.Ordinal))
        {
            var ctl = w.House(co.ControllerId); var h = co.History; int back = Math.Min(5, h.Count - 1);
            int change = back > 0 && h[^(back + 1)] > 0 ? (int)Math.Round((co.Price / h[^(back + 1)] - 1) * 100) : 0;
            var stakes = co.Holders.Where(kv => kv.Key != Company.Public && kv.Value * 100 >= co.Shares * r.PublicStakePct && w.House(kv.Key) != null).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new StakeLine(kv.Key, w.House(kv.Key)!.Name, w.House(kv.Key)!.AccentColor, kv.Value * 100 / co.Shares)).ToList();
            var def = content.Exchange.Charter(co.CharterId); int cap = CompanySystem.Cap(co);
            lines.Add(new CompanyLine(co.Id, co.Name, co.Sector, content.Exchange.Sector(co.Sector)?.Name ?? co.Sector, co.Price, change, h.ToList(), co.LastEarnings, co.LastDividend,
                cap > 0 ? (int)Math.Round(co.LastDividend * 100.0 / cap) : 0, co.Shares, co.HeldBy(Company.Public), co.HeldBy(house.Id), CompanySystem.Value(co, house.Id), co.Cash, co.PayoutPct,
                co.ControllerId, ctl?.Name ?? (co.Chartered ? (w.IsImperium ? "the throne's board" : "the Senate's board") : "its board"), ctl?.AccentColor ?? "#9aa4b5", co.ControllerId == house.Id && !co.Chartered,
                co.FounderId == house.Id, co.Chartered, co.Cause, stakes, CompanySystem.VenturesOf(w, co).Select(b => b.Name).ToList(), def?.Description ?? "",
                !co.Chartered && !co.GoldenShareUsed && co.FounderId.Length > 0 && co.ControllerId == co.FounderId, (int)Math.Round((cs.Outlook(w, co.Sector) - 1) * 100), cap,
                co.MonopolyOf.Length > 0 ? w.House(co.MonopolyOf)?.Name ?? "" : ""));
        }
        long due = w.Companies.Sum(co => CompanySystem.DividendDue(co, house.Id));   // the ledger's own lines, to the single credit (K-12)
        var ih = m.IndexHistory; int ib = Math.Min(5, ih.Count - 1); int ichg = ib > 0 && ih[^(ib + 1)] > 0 ? (int)Math.Round((m.Index / ih[^(ib + 1)] - 1) * 100) : 0;
        int levy = content.Policies.IsEmpty ? 0 : Math.Max(0, PolicySystem.ReachModifier(w, content.Policies, "exchange_levy_pct"));
        var bonds = w.Bonds.Concat(w.BondsRepaid).Where(b => b.HolderId == house.Id && b.NationId.Length > 0).OrderBy(b => b.Repaid >= 0 ? 1 : 0).ThenBy(b => b.Id, StringComparer.Ordinal)
            .Select(b => new BondLine(b.Id, Counted.Mid(content.Nations.Def(b.NationId)?.Name ?? b.NationId), b.Face, b.YieldPct, b.Bought, b.Repaid, b.RepaidSum, CompanySystem.Coupon(b))).ToList();
        BondOffer? offer = NationSystem.AtWar(w) is { } war ? new BondOffer(war.Id, Counted.Mid(content.Nations.Def(war.Id)?.Name ?? war.Id), r.BondFace, cs.BondYield(w), w.Bonds.Count(b => b.HolderId == house.Id && b.NationId == war.Id), r.BondCap, cs.BondRefusal(w, house.Id)) : null;
        bool treasurer = OfficeSystem.Holds(w, house.Id, CompanySystem.TreasurerOffice), emperor = w.IsImperium && ThroneSystem.Emperor(w)?.Id == house.Id;
        return new ExchangeCard(m.Index, ih.ToList(), ichg, (int)Math.Round(m.Confidence * 100), m.Movers.ToList(), lines, CompanySystem.PaperOf(w, house.Id), due, levy,
            bonds, offer, treasurer ? cs.SteadyRefusal(w, house.Id) : null, treasurer, emperor, emperor && PolicySystem.Option(w, content.Policies, house.Id, "imperial_edict")?.Id == "proscriptions");
    }

    private static MarketCard? BuildMarket(World w, Character p, House house, ContentDatabase content, TurnController tc, YearAhead? ahead = null)
    {
        using var perf_ = Perf.Time("proj:BuildMarket");
        var t = content.Trade; if (t.Market.IsEmpty) return null;
        // each good's year is the top bar's: the ledger less what the works take, with the standing orders (docs/MONEY.md, "One ledger")
        var m = MarketSystem.Of(w, t.Market); var net = (ahead ?? YearAhead.For(w, content.Holdings, tc.Economy, tc.Fleets, house, content.Trade))?.Net;
        string hereName = w.Galaxy?.Region(RegionMarket.HomeOf(w, house.Id)) is { } hr && m.Goods.Values.Any(g => g.Local.ContainsKey(hr.Id)) ? Counted.Mid(hr.Name) : "";
        var goods = t.Market.Goods.Select(d =>
        {
            var g = m.Goods[d.Id]; var buy = MarketSystem.QuoteBuy(w, t, house.Id, d.Id, 1); var sell = MarketSystem.QuoteSell(w, t, house.Id, d.Id, 1);
            double then = g.History.Count > 5 ? g.History[^6] : g.History.Count > 0 ? g.History[0] : g.Price;
            var standing = CornerSystem.Standing(w, t.Market, d.Id); var top = standing.Top; bool felt = top != null && CornerSystem.Felt(top.Units, standing.All);
            // the market's price as it may be traded: under an edict of maximum prices, its ceiling (docs/PERSONA_PLAYTEST.md B5)
            double price = MarketSystem.PriceOf(w, t.Market, d.Id); var ceiling = EdictSystem.CeilingOn(w, d);
            return new GoodLine(d.Id, d.Name, price, d.Base, MarketSystem.BuyPrice(w, t, house.Id, d.Id), MarketSystem.SellPrice(w, t, house.Id, d.Id), (int)Math.Floor(g.Stock),
                then <= 0 ? 0 : (int)Math.Round((price - then) / then * 100), g.History.ToList(), g.Cause, house.Treasury.Get(d.Id), net?.Get(d.Id) ?? 0, d.Buy, d.Sell,
                buy.Refusal != null && !buy.Refusal.StartsWith("needs ") ? buy.Refusal : null, sell.Refusal != null && !sell.Refusal.StartsWith("you hold only") ? sell.Refusal : null, (int)Math.Round(g.Deficit * 100))
            {
                All = standing.All, Holders = CornerSystem.Listed(standing, house.Id).Select(h => new HolderLine(h.HouseId, h.Name, h.Accent, h.Units, h.SharePct, h.HouseId == house.Id)).ToList(),
                CornerHouseId = felt ? top!.HouseId : "", CornerHouseName = felt ? top!.Name : "", Cornered = felt && CornerSystem.Cornered(top!.Units, standing.All), CornerMine = felt && top!.HouseId == house.Id,
                CornerSharePct = felt ? top!.SharePct : 0, PremiumPct = felt ? (int)Math.Round(100 * Math.Min(CornerSystem.Premium(top!.Units, standing.All), SenateActs.CornerCap(w, top!.HouseId))) : 0,
                CornerHeld = CornerSystem.Held(w, t, house.Id, d.Id), CornerTake = CornerSystem.Take(w, t, house.Id, d.Id),
                Here = MarketSystem.HerePrice(w, t, house.Id, d), HereName = hereName, Ceiling = ceiling?.ceiling ?? 0, CeilingUntil = ceiling?.edict.Until ?? 0, Uncapped = g.Price,
            };
        }).ToList();
        bool own = MarketSystem.HasMarket(w, house.Id, t.Holdings);
        return new MarketCard(goods, own, SenateSystem.Embargoed(w, house.Id), own ? t.Market.Rules.SpreadPct : t.Market.Rules.CaravanSpreadPct);
    }

    /// <summary>One of the great rules this nation: what that changes, in a line.</summary>
    private static string GreatLine(Nation n, NationDef d) => !NationSystem.Great(n) ? ""
        : $"{NationSystem.Styled(d, n.Ruler, true)} has made it one host: it begins wars itself, three years after the acclamation and every {NationSystem.GreatRest} after a war; its host stays in the field and takes world after world, {NationSystem.GreatReach} lanes deeper; it musters {NationSystem.Cap(n, d)} hulls, half as many again. ";

    /// <summary>What one of the great would make of this nation, and how often one comes in this game.</summary>
    private static string GreatHint(Nation n, NationDef d) => d.GreatOneIn <= 0 || d.GreatTitle.Length == 0 || NationSystem.Great(n) ? ""
        : $" Under a {d.GreatTitle} it would begin its own wars and come to conquer: one is raised at about one accession in {Math.Max(2, NationSystem.ByBoldness(n, d.GreatOneIn))}, or acclaimed when a warlike ruler beats the Reach.";
    /// <summary>A treaty that stands between the Reach and this nation: a client's, or the tribute the Reach pays it.</summary>
    private static string TreatyLine(World w, Nation n, NationDef d) =>
        n.Vassal ? $" A client of the Reach{(w.House(n.PatronId) is { } patron ? $", under {patron.Name}" : "")}: it pays {Money.Credits(d.Tribute)} a year to the chair{(w.House(n.PatronId) != null ? $" and {Money.Show(NationSystem.ClientShare(d))} to its patron" : "")}, raids nobody and wars with nobody, until a warlike ruler with its fleets rebuilt throws the treaty off."
        : n.PaidUntil > w.Turn ? $" The Reach pays it {Money.Credits(d.Tribute)} a year until T{n.PaidUntil}: the price of a war lost." : "";

    private static MilitaryCard BuildMilitary(World w, Character p, House house, FleetSystem fs, FleetRules rules, CommandContext ctx, NationCatalog nations, SenateSystem senate)
    {
        using var perf_ = Perf.Time("proj:BuildMilitary");
        var abroad = nations.Defs.Where(d => w.Nation(d.Id) != null).OrderByDescending(d => w.Nation(d.Id)!.AtWar).ThenByDescending(d => d.Strength).ThenBy(d => d.Name, StringComparer.Ordinal).Select(d =>
        {
            var n = w.Nation(d.Id)!;
            NationSystem.People(w, n, d); var guard = NationSystem.Guard(w, d);
            var marches = NationSystem.Marches(w, d); int nearest = w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.IsAway && f.SystemId.Length > 0).Select(f => NationSystem.OutTurns(w, d, f.SystemId)).DefaultIfEmpty(NationSystem.OutTurns(w, d, "")).Min();
            return new NationCard(d.Id, d.Name, d.Temper, d.Description, d.Holds, NationSystem.Hulls(w, n), NationSystem.Cap(n, d), n.Disposition, n.AtWar, n.WarSince, n.ScoreReach, n.ScoreNation, NationSystem.SuesAt(n, d), d.Tribute, d.Wealth, marches.Count > 0 ? d.Depth : d.Distance,
                n.Subdued(w.Turn) ? n.SubduedUntil : 0, n.Wars, NationSystem.Raided(w, d.Id, 8), NationSystem.Expeditions(w, d.Id).Count(),
                new Option(d.Id, "Move for war", senate.Motions.Def("foreign_war") == null ? "no such motion" : new ProposeMotionCommand(p.Id, "foreign_war", d.Id, senate).Refusal(ctx)),
                NationSystem.Styled(d, n.Ruler, true), n.Ruler?.Nature ?? "", NationSystem.Styled(d, n.Commander, false), n.Commander?.Skill ?? 0,
                string.Join(" and ", marches.Select(m => w.Galaxy?.System(m)?.Name ?? m)), guard != null ? $"{guard.Name} of {w.House(guard.OwnerId)?.Name}" : "", nearest,
                // a nation on the map (docs/BEYOND.md): where its ruler sits, what it holds, where its fleets are, what it has of the Reach's and the Reach of its
                n.OnMap, n.Fallen, n.OnMap ? w.Galaxy?.System(n.CapitalSystemId)?.Name ?? "" : "",
                n.OnMap ? string.Join(", ", w.HoldingsOf(n.HouseId).Where(h => h.IsPlanet && w.Galaxy?.RingOf(h.SystemId) == Galaxy.Ring.Beyond).OrderBy(h => h.Name, StringComparer.Ordinal).Select(h => h.Name)) : "",
                n.OnMap ? string.Join(" · ", w.Fleets.Values.Where(f => f.OwnerId == n.HouseId).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).Select(f => $"{f.Name}, {Counted.Hulls(f.Strength)} {(f.Moving ? $"bound for {w.Galaxy?.System(f.DestinationId)?.Name ?? f.DestinationId}" : $"at {w.Galaxy?.System(f.SystemId)?.Name ?? f.SystemId}")}")) : "",
                n.OnMap ? string.Join(", ", w.HoldingsOf(n.HouseId).Where(h => h.IsPlanet && w.Galaxy?.RingOf(h.SystemId) != Galaxy.Ring.Beyond).OrderBy(h => h.Name, StringComparer.Ordinal).Select(h => h.FormerOwnerId.Length > 0 ? $"{h.Name} (of {w.House(h.FormerOwnerId)?.Name ?? h.FormerOwnerId})" : $"{h.Name} (ceded)")) : "",
                n.OnMap ? string.Join(", ", NationSystem.Worlds(w, d).Select(x => w.Holding(x.Id)).Where(h => h != null && h.OwnerId != n.HouseId).Select(h => $"{h!.Name} ({w.House(h.OwnerId)?.Name ?? h.OwnerId}{(w.Counter(NationSystem.UnheldKey(h.Id)) > 0 ? $", {w.Counter(NationSystem.UnheldKey(h.Id))} of {d.HoldYears} years ungarrisoned" : "")})")) : "",
                d.HoldYears,
                // the manner of a nation on the map: what kind of neighbour it is, in a line
                !n.OnMap || n.Fallen ? "" : GreatLine(n, d) + (NationSystem.Buys(d) ? $"Would rather buy than fight. It sues at {NationSystem.SuesAt(n, d)}, half the usual tally; hires a hull a year while attacked; buys back the worlds it lost when it loses a war, for {Money.Credits(NationSystem.RansomPerWealth * d.Wealth)} each; pays tribute only while watched; and buys off a war nobody presses.{(NationSystem.ComesOut(n, d) ? " Its ruler is warlike: its squadron will come through the march." : " Its squadron stays at home.")} A fleet of its beaten pays {Money.Credits(d.Wealth)}, a world taken {Money.Show(NationSystem.PlunderPerWorld * d.Wealth)}."
                    : d.Strikes ? $"Begins wars itself: when the Reach is divided and it has no love for it, or to take back a world of its own. {(d.Hosts > 1 ? $"{d.Hosts} fleets come through its marches" : "Its fleet comes through its march")}{(d.Campaigns ? " and stay in the field, taking world after world" : "")}. What it takes it keeps until it is beaten; its own worlds do not rise, it comes back for them. A fleet of its beaten pays {Money.Credits(d.Wealth)}, a world taken {Money.Show(NationSystem.PlunderPerWorld * d.Wealth)}."
                    : d.Sorties == "never" ? $"Fights only when invaded: its fleets never leave home. Hull for hull they fight at {NationSystem.MettleOf(d)} in a hundred of a fleet of the Reach's{(d.Walls > 0 ? $", and its worlds take {Counted.Years(d.Walls)} longer to reduce" : "")}. {(d.Yields.Count > 0 ? $"Each of its worlds gives the house that holds it {string.Join(" and ", d.Yields.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{Money.Of(k.Key, k.Value)} {k.Key}"))} a year. " : "")}A fleet of its beaten pays {Money.Credits(d.Wealth)}, a world taken {Money.Show(NationSystem.PlunderPerWorld * d.Wealth)}."
                    : d.Temper == "decaying" ? $"An empire in decay: it strikes a hull from its lists every ten years, replaces none, and does not come back for a world it loses. Its fleets fight at {NationSystem.MettleOf(d)} in a hundred of a fleet of the Reach's. {(n.Treasure > 0 ? $"Its capital holds {Money.Credits(n.Treasure)}{(n.Regalia.Length > 0 ? $" and {n.Regalia}" : "")} for whoever takes it first. " : "Its vaults have been opened. ")}{(NationSystem.ComesOut(n, d) ? "Its ruler is warlike: its fleet will come through the march. " : "")}A fleet of its beaten pays {Money.Credits(d.Wealth)}, a world taken {Money.Show(NationSystem.PlunderPerWorld * d.Wealth)}."
                    : $"{(NationSystem.Great(n) ? "" : NationSystem.ComesOut(n, d) ? "Its host comes through the march in a war, takes one world, and goes home with it. " : "Its host stays at home. ")}A fleet of its beaten pays {Money.Credits(d.Wealth)}, a world taken or sacked {Money.Show(NationSystem.PlunderPerWorld * d.Wealth)}.") + GreatHint(n, d) + TreatyLine(w, n, d),
                n.OnMap ? string.Join(", ", NationSystem.Worlds(w, d).Where(x => w.Counter(NationSystem.RansomKey(x.Id)) > 0).Select(x => $"{Money.Credits(NationSystem.RansomPerWealth * d.Wealth)} for {x.Name}, until T{w.Counter(NationSystem.RansomKey(x.Id)) + NationSystem.RansomWaits}")) : "",
                n.OnMap && NationSystem.Buys(d) && n.Subdued(w.Turn) ? (NationSystem.Watched(w, d) ? "watched: the tribute comes" : $"not watched: {w.Counter(NationSystem.UnwatchedKeyOf(n))} of {NationSystem.UnwatchedYears} years, then it stops paying") : "",
                // whose war it is (docs/BEYOND.md, "Whose war"), and what the player may do about it without waiting on anyone
                !n.AtWar ? "" : (n.Defied ? $"{w.House(n.WarOf)?.Name ?? n.WarOf}'s war, against a peace the Senate voted: it costs that house {NationSystem.DefyYearlyCost(NationSystem.Leeway(w, w.House(n.WarOf)))} standing a year"
                    : n.PeaceVoted > 0 ? "The Senate has voted peace: those in the field are answering"
                    : n.WarOf.Length > 0 ? $"{w.House(n.WarOf)?.Name ?? n.WarOf}'s own war: the Senate voted nothing, and no other house is at war"
                    : n.BeganIt ? "The Reach's war: they began it, and every house may take what it can" : "The Reach's war, voted by the Senate: other houses raid and take nothing") + ". " + NationSystem.PeaceNow(w, n, d, house.Id),
                new List<Option>
                {
                    new Option("peace", "Move for peace", senate.Motions.Def("foreign_peace") == null ? "no such motion" : new ProposeMotionCommand(p.Id, "foreign_peace", d.Id, senate).Refusal(ctx)),
                    new Option("own_war", "Make war on your own account", new RaidNationCommand(p.Id, d.Id, nations).Refusal(ctx)),
                    new Option("obey", "Come home: keep the Senate's peace", !n.AtWar || !(n.PeaceVoted > 0 || n.Defied) ? "no peace is voted" : new AnswerPeaceCommand(p.Id, true).Refusal(ctx)),
                    new Option("defy", $"Fight on, against the Senate's word ({NationSystem.DefyCost(NationSystem.Leeway(w, house))} standing now, {NationSystem.DefyYearlyCost(NationSystem.Leeway(w, house))} a year: your commander is {NationSystem.LeewayName(NationSystem.Leeway(w, house))})", !n.AtWar || n.PeaceVoted <= 0 ? "no peace is voted" : new AnswerPeaceCommand(p.Id, false).Refusal(ctx)),
                    new Option("terms_tribute", "Make your own peace: they pay tribute", n.WarOf != house.Id ? "not your war" : new NegotiateCommand(p.Id, d.Id, "tribute", nations).Refusal(ctx)),
                    new Option("terms_territory", "Make your own peace: keep what you hold", n.WarOf != house.Id ? "not your war" : new NegotiateCommand(p.Id, d.Id, "territory", nations).Refusal(ctx)),
                    new Option("terms_white", "Make your own peace: a white peace", n.WarOf != house.Id ? "not your war" : new NegotiateCommand(p.Id, d.Id, "white", nations).Refusal(ctx)),
                    new Option("terms_ceded", "Make your own peace: they keep what they hold", n.WarOf != house.Id ? "not your war" : NationSystem.WarScore(n, d) >= 0 ? "not offered" : new NegotiateCommand(p.Id, d.Id, "ceded", nations).Refusal(ctx)),   // conceding is offered only when the war is going against you
                    new Option("terms_paid", "Make your own peace: pay them tribute", n.WarOf != house.Id ? "not your war" : NationSystem.WarScore(n, d) >= 0 ? "not offered" : new NegotiateCommand(p.Id, d.Id, "paid", nations).Refusal(ctx)),
                    new Option("client", w.HasFlag(NationSystem.PlayerClientsFlag) ? "Beaten decisively, you would make it a client: say you would keep what you take" : "Beaten decisively, you would keep what you take: say you would make it a client", !n.OnMap ? "not on the map" : null),
                    new Option("raid", w.HasFlag(NationSystem.PlayerRaidsFlag) ? "Order your fleets to take and hold (now they raid)" : "Order your fleets to raid (now they take and hold)", !n.OnMap ? "not on the map" : null),
                }, LosesAt: d.Threshold);   // the lead against the Reach that loses the war, beside Threshold, the lead that wins it (round 1, D-16)
        }).ToList();
        var brief = new List<BattleBrief>();
        if (w.Galaxy != null)
            foreach (var sys in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving && FleetSystem.BattleAt(w, f.SystemId) == null).Select(f => f.SystemId).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                foreach (var enemy in w.Fleets.Values.Where(e => !e.Moving && e.SystemId == sys && e.OwnerId != house.Id && w.AtWar(house.Id, e.OwnerId)).Select(e => e.OwnerId).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                {
                    string? owner = FleetSystem.TerritoryOwner(w, sys);
                    double ours = fs.Power(w, house.Id, sys, defending: owner == house.Id, tactics: false), theirs = fs.Power(w, enemy, sys, defending: owner == enemy, tactics: false);
                    string os = FleetSystem.StanceAt(w, house.Id, sys), ts = FleetSystem.StanceAt(w, enemy, sys);
                    int conf = w.Intel.Values.Where(i => w.Fleets.TryGetValue(i.FleetId, out var ef) && ef.OwnerId == enemy && ef.SystemId == sys).Select(i => i.Confidence).DefaultIfEmpty(50).Max();
                    brief.Add(new BattleBrief(sys, w.Galaxy.System(sys)?.Name ?? sys, enemy, w.House(enemy)?.Name ?? enemy, FleetSystem.StrengthAt(w, house.Id, sys), FleetSystem.StrengthAt(w, enemy, sys), conf, os, ts, FleetSystem.StanceEdgeOf(os, ts), ours, theirs, fs.ForecastChance(w, sys, house.Id, enemy)));   // the battle's own figure (round 1, D-10)
                }
        string? target = FleetSystem.CampaignTarget(w, house.Id);
        var targets = w.EnemiesOf(house.Id).SelectMany(e => w.HoldingsOf(e).Where(h => h.IsPlanet && h.SystemId.Length > 0).Select(h => (h, e))).OrderBy(x => x.h.Name, StringComparer.Ordinal)
            .Select(x => new Option(x.h.SystemId, $"{x.h.Name} ({w.House(x.e)?.Name ?? x.e})", new DeclareCampaignCommand(p.Id, x.h.SystemId, rules).Refusal(ctx))).ToList();
        var campaign = new CampaignCard(target, target != null ? w.Galaxy?.System(target)?.Name ?? target : null, target != null ? Math.Max(0, w.Counter(FleetSystem.CampaignUntilKey(house.Id)) - w.Turn) : 0, targets, rules.CampaignCost);
        var myStyle = new[] { "front", "flag", "none" }.Select(st => new Option(st, st, new SetCommandStyleCommand(p.Id, p.Id, st).Refusal(ctx))).ToList();
        return new MilitaryCard(brief, campaign, SetCommandStyleCommand.StyleOf(p), myStyle, w.Counter(FleetSystem.ValourKey(p.Id)), p.Flags.Contains(FleetSystem.AchillesFlag), fs.CommandCap(p), abroad);
    }

    private static string Prose(string key) => key switch
    {
        "credits_per_world" => "credits a world", DuesCredits => "credits a world and station", "legitimacy_per_turn" => "legitimacy a year", "materials_per_world" => "materials a world", "manpower_per_world" => "manpower a world", "unrest_drift" => "unrest a year",
        "prosperity_drift" => "prosperity drift", "pop_growth" => "population growth", "lawlessness_drift" => "lawlessness a year", "allegiance_drift" => "allegiance a year",
        "venture_yield_pct" => "% venture coin", "charter_pct" => "% charters", "market_price_pct" => "% market prices", "fleet_upkeep_pct" => "% fleet upkeep", "readiness" => "readiness a year",
        "senate_weight" => "Senate weight", "legitimacy_per_5" => "legitimacy every fifth year", "motion_cost" => "influence per motion (others)", "tolls_bonus" => "credits a toll",
        "court_wage" => "credits on each wage of the court", "court_loyalty" => "the court's loyalty a year",
        "law_grip" => "to your grip on the laws", "edict_limit" => "decree in force at once", "siege_years" => "year to a siege of your worlds", "schooling" => "a year to what the young of the house learn", "bench_follow" => "to how far members follow you against their lean",
        "convoy_safety" => "% safety of convoys", "informers_reach" => "to how sure the informers are", "envoy_gain" => "to what each call of the envoy wins", "counsel_edge" => "to every suit the advocate pleads",
        PassageSystem.Sold => "leave to cross a nation's sky, for sale to any house", PassageSystem.OpenSkies => "the skies of every nation that thinks well of the Reach, open to it", PassageSystem.Forbidden => "leave to cross a nation's sky, forbidden to every house", _ => key.Replace('_', ' ')
    };
    /// <summary>What a motion does if it carries: first what the Senate's vote does (the consul recalled, the office given, the law set),
    /// as SenateSystem.Apply does it, then the figures from its own numbers; so that a form says more than its name (docs/PLAYTHROUGH.md,
    /// the Senate: "what each motion does, in a line"; QA, the Senate window: "Recall the Consul: If it carries: the house named loses 4
    /// legitimacy", with the recall itself unsaid).</summary>
    public static string MotionDoes(MotionDef d, World? w = null)
    {
        var parts = new List<string>();
        if (MotionDoesFirst(d, w) is { Length: > 0 } first) parts.Add(first);
        if (d.LegitimacyTarget != 0) parts.Add($"the house named {(d.LegitimacyTarget > 0 ? "gains" : "loses")} {Math.Abs(d.LegitimacyTarget)} legitimacy{(d.Office && d.LegitimacyTarget > 0 ? $", and {OfficeSystem.GrantLegitimacy} more with the office" : "")}");
        if (d.LegitimacyProposer != 0) parts.Add($"the mover {(d.LegitimacyProposer > 0 ? "gains" : "loses")} {Math.Abs(d.LegitimacyProposer)} legitimacy");
        if (d.LevyCredits != 0) parts.Add($"every other house with a world pays {Money.Credits(d.LevyCredits)} to the chair, and the chair gains {SenateSystem.LevyChairLegitimacy} legitimacy");
        if (d.EmbargoTurns > 0) parts.Add(SenateSystem.EmbargoSays(d.EmbargoTurns));   // what an embargo stops, from its rules (C-27)
        if (d.LawlessnessRegion != 0) parts.Add($"the region's lawlessness {(d.LawlessnessRegion < 0 ? "falls" : "rises")} by {Math.Abs(d.LawlessnessRegion)}");
        if (d.AllegianceRegion != 0) parts.Add($"the region's allegiance {(d.AllegianceRegion > 0 ? "rises" : "falls")} by {Math.Abs(d.AllegianceRegion)}");
        if (d.ProsperityRegion != 0) parts.Add($"its worlds' prosperity {(d.ProsperityRegion > 0 ? "rises" : "falls")} by {Math.Abs(d.ProsperityRegion)}");
        if (d.ReliefCost > 0) parts.Add($"the mover pays {Money.Credits(d.ReliefCost)} for it, or it does half as much if the mover cannot");   // the mover's purse, as Apply takes it, never the chair's
        return parts.Count == 0 ? "" : "If it carries: " + string.Join("; ", parts) + ".";
    }
    /// <summary>What the Senate's vote itself does, for each kind of motion, before any figure: "" for a kind whose figures are the whole of it.</summary>
    private static string MotionDoesFirst(MotionDef d, World? w)
    {
        if (d.Law) return d.Id == SenateSystem.PetitionKind
            ? $"the law is set as the estate asks, for the whole Reach, and the estate's regard rises by {SenateSystem.PetitionSwing} in every house of the Reach"
            : "the law named is set to the option named, for the whole Reach";
        if (d.Office) return "the house named takes the office named, held by its best-qualified member, and whoever holds it now is relieved; if none of the house has the rank, the commission lapses";
        if (d.Rank) return "the house named takes the rank it asks, if it still has the land and the seats that rank stands on";
        if (d.Peace) return "every war the house named is fighting ends at once by the Senate's word, and the peace stands: a war on it is an offence";
        if (d.Breakup) return "the greatest company the house named directs is broken up: its ventures sold off, its holders paid what the sale fetches";
        if (d.Rescue) return "the chair pays to make every company in the red whole, and steadies the Exchange's confidence";
        if (d.Target == "region") return "the Senate sends relief to the region named: patrols on the lanes and grain for its worlds";
        return d.Id switch
        {
            "censure" => "the house named is under the Senate's censure: " + SenateSystem.CensureDoesIn(w),   // each consequence of a censure said (persona playtest, round 2, C-18)
            SenateSystem.RecallConsulKind => "the consul of the house named is recalled, and the chair stands empty until the next election",
            "recognition" => "the Senate recognises the title and standing of the house named",
            SenateSystem.LiftKind => "the embargo on the house named ends at once, and the Reach trades with it again",
            "foreign_war" => "the Reach, every house of it, is at war with the nation named; a war one house was fighting alone becomes the Reach's",
            "foreign_peace" => "the Senate votes peace with the nation named; it can order no fleet home: those in the field are told, and answer for themselves",
            TriumphSystem.TriumphKind => "the general of the house named is voted a triumph, and must come home and lay the command down for a year to have it, or may decline it and keep the fleet",
            TriumphSystem.LeaveKind => "those of the house named who command away from the capital may stand for office at the next election without coming home",
            "recall" => $"the general of the house named is ordered to lay down the command and come home within {Counted.Years(CaesarSystem.RecallYears)}, unless the line is crossed already",
            ChargeSystem.HomeKind => $"the exile of the house named longest abroad comes home, free to stand for office and to hold a command again, and the house gains {ChargeSystem.HomeLegitimacy} legitimacy",
            "reconquest" => "the Reach sends its houses to take back the state the house named rules, and the treaty with it counts for nothing",
            "emergency" => $"the consul of the house named holds the Senate's emergency powers on the terms it named ({Counted.Years(EmergencySystem.Years)} by custom), and the other consul's veto is set aside",
            "for_life" => "the consul of the house named holds the emergency powers for life, and the Republic ends: a throne stands in its place",
            EdictSystem.AnnulKind => $"the edict named ends at once, and the house that issued it loses {EdictSystem.AnnulledStanding} legitimacy",
            _ => ""
        };
    }

    public static string Effects(IReadOnlyDictionary<string, int> fx) => fx.Count == 0 ? "changes no yield and no cost: what it moves is how the estates think of you" : string.Join(" · ", fx.Select(kv => SenateActs.Words(kv.Key, kv.Value) ?? $"{(InCredits(kv.Key) ? Money.Signed(kv.Value) : Counted.Signed(kv.Value))} {Prose(kv.Key)}"));
    /// <summary>What an Act before the chamber would do to the player's own house, in figures, for the docket's card.</summary>
    private static string ActToYou(World w, House house, SenateSystem senate, Motion m, FleetSystem? fleets)
    {
        if (m.LawId.Length == 0 || senate.Policies.Law(m.LawId) is not { } law || law.Option(m.LawOption) is not { } next) return "";
        var cur = PolicySystem.ReachOption(w, senate.Policies, law) ?? law.DefaultOption; if (cur.Id == next.Id) return "";
        return SenateActs.ToHouse(w, house, cur, next, senate.Offices, fleets) is { Length: > 0 } you ? " " + you : "";
    }
    /// <summary>What a law's option does, as figures. The Dues carry the house's tax posture (content/holdings/exchange.json), which is not
    /// in the law's own effects: so many credits on every world and station, unrest a year on each peopled one, and the prosperity it settles
    /// at (Economy.HoldingYield, UnrestCauses, ProsperityWhy). Said as Protective tariffs says its own, never "changes no yield" (round 4,
    /// the veteran: Lenient dues took 100 off the year and said it changed nothing).</summary>
    public static IReadOnlyDictionary<string, int> OptionEffects(LawDef law, LawOptionDef option, HoldingCatalog? holdings)
    {
        if (!law.TaxPolicy || holdings?.Tax(option.Id) is not { } tax) return option.Effects;
        var fx = new Dictionary<string, int>();
        if (tax.CreditsBonus != 0) fx[DuesCredits] = tax.CreditsBonus;
        if (tax.UnrestDrift != 0) fx["unrest_drift"] = tax.UnrestDrift;
        if (tax.CreditsBonus != 0) fx["prosperity_drift"] = -tax.CreditsBonus * 2;   // ProsperityWhy counts the dues at four a credit; the words double a law's drift
        if (tax.LegitimacyPerTurn != 0) fx["legitimacy_per_turn"] = tax.LegitimacyPerTurn;
        foreach (var kv in option.Effects) fx[kv.Key] = fx.GetValueOrDefault(kv.Key) + kv.Value;
        return fx;
    }
    /// <summary>The key the Dues' credits are said by: on every world and station, where a law's "credits_per_world" is on worlds alone.</summary>
    public const string DuesCredits = "dues_credits";
    /// <summary>The effects of a law or an estate's mood that are an amount of credits, and so are written as credits are (docs/MONEY.md).
    /// A court's wage ("court_wage") is not one of them: it is in single credits.</summary>
    private static bool InCredits(string key) => key is "credits_per_world" or DuesCredits or "tolls_bonus" or "informers_cost" or "envoy_cost" or "counsel_cost";

    /// <summary>Laws by category with every option's refusal, and the estates with their drift and mood (PolicySystem).</summary>
    private static ChanceryCard? BuildChancery(World w, Character p, House house, PolicyCatalog cat, CommandContext ctx, OfficeCatalog? offices = null, HoldingCatalog? holdings = null)
    {
        using var perf_ = Perf.Time("proj:BuildChancery");
        if (cat.IsEmpty) return null; bool bound = w.OfTheReach(house.Id);   // a house that has broken away is bound only by its own laws
        var laws = cat.Laws.Where(l => SenateActs.Dormant(w, l.Id) == null).Select(l =>   // a law on elections lies dormant under a throne, and is not shown (round 3)
        {
            string inForce = l.Reach ? (PolicySystem.ReachOption(w, cat, l) ?? l.DefaultOption).Id : PolicySystem.OptionId(w, cat, house.Id, l.Id);
            var options = l.Options.Select(o => new LawOptionCard(o.Id, o.Name, o.Id == inForce, Effects(OptionEffects(l, o, holdings)),
                o.Opinions.OrderByDescending(kv => Math.Abs(kv.Value)).Select(kv => (kv.Key, cat.Estate(kv.Key)?.Name ?? kv.Key, kv.Value)).ToList(),
                new EnactLawCommand(p.Id, l.Id, o.Id, cat).Refusal(ctx))).ToList();
            return new LawCard(l.Id, l.Name, l.Category, l.Description, l.Scope, PolicySystem.ScopeName(l.Scope), PolicySystem.HoldsScope(w, house.Id, l.Scope), LawLife.CostOf(w, cat, house.Id, l), Math.Max(0, w.Counter($"law_cd:{house.Id}:{l.Id}") - w.Turn), options);
        }).OrderByDescending(l => l.Held).ThenBy(l => l.Category, StringComparer.Ordinal).ThenBy(l => l.Name, StringComparer.Ordinal).ToList();
        var estates = cat.Estates.Select(e =>
        {
            int a = w.Counter("estate:" + e.Id); int target = Math.Clamp(PolicySystem.LawOpinion(w, cat, house.Id, e.Id) + w.Counter("estate_offset:" + e.Id) + LateSinks.FoundationMarkOf(w, house.Id, e.Id), -100, 100);
            string mood = a >= PolicySystem.Loyal ? "loyal" : a <= PolicySystem.Hostile ? "hostile" : a >= 10 ? "warm" : a <= -10 ? "cool" : "indifferent";
            string fx = a >= PolicySystem.Loyal ? Effects(e.Loyal) : a <= PolicySystem.Hostile ? Effects(e.Hostile) : $"loyal would give {Effects(e.Loyal)}; hostile would cost {Effects(e.Hostile)}";
            var says = cat.Laws.Where(l => !l.Reach && PolicySystem.HoldsScope(w, house.Id, l.Scope)).Select(l => (l, o: PolicySystem.Option(w, cat, house.Id, l.Id))).Select(x => (x.l, x.o, says: LawLife.Opinion(w, house.Id, x.l, x.o, e.Id))).Where(x => x.says != 0)
                .Select(x => $"{x.o!.Name.ToLowerInvariant()}{(x.says != x.o.Opinions[e.Id] ? ", settled," : "")} {Counted.Signed(x.says)}").ToList();
            var reachSays = cat.Laws.Where(l => l.Reach).Select(l => (l, o: PolicySystem.ReachOption(w, cat, l))).Where(x => x.o != null && x.o.Opinions.GetValueOrDefault(e.Id) != 0)
                .Select(x => $"the Reach's {x.o!.Name.ToLowerInvariant()} {Counted.Signed(x.o.Opinions[e.Id])}").ToList();
            if (!bound) { if (reachSays.Count > 0) says.Add("the law of the Reach counts for nothing: your house has broken away, and is bound only by its own laws"); }
            else
            {
                says.AddRange(reachSays);
                if (PolicySystem.ReachOpinion(w, cat, e.Id) is var said && said != 0) { int counts = PolicySystem.ReachCounts(said); says.Add($"the Reach's law in all {Counted.Signed(said)}, counted at half and at most {PolicySystem.ReachCap}: {Counted.Signed(counts)}"); }
            }
            says.AddRange(LocalLawSystem.Says(w, cat, house.Id, e.Id));   // the law of single worlds, by the share of the house's worlds that keep it
            if (LateSinks.Founded(w, house.Id, e.Id)) says.Add($"{LateSinks.FoundationName(e.Id)} your house founded in year {LateSinks.FoundedIn(w, house.Id, e.Id)} {Counted.Signed(LateSinks.FoundationMark)}, for good");
            var pet = w.Motions.FirstOrDefault(m => m.Open && SenateSystem.PetitionEstate(m) == e.Id);
            string? petition = pet != null ? $"petitioning the Senate for an Act on {SenateSystem.ActOn(Counted.Lower(cat.Law(pet.LawId)?.Name ?? pet.LawId), cat.Law(pet.LawId)?.Option(pet.LawOption)?.Name ?? pet.LawOption)}" : null;   // as the chamber names it (QA, the Senate window)
            int hostileIn = w.Houses.Values.Count(h => w.OfTheReach(h.Id) && PolicySystem.Approval(w, h.Id, e.Id) <= PolicySystem.Hostile);   // as SenateSystem.Petition counts them: the houses of the Reach
            // what would warm them most: the single option, among the laws in the player's gift, that raises their opinion furthest over what is in force
            string? wants = null; int bestGain = 0;
            foreach (var l in cat.Laws.Where(l => !l.Reach && PolicySystem.HoldsScope(w, house.Id, l.Scope)))
            {
                var cur = PolicySystem.Option(w, cat, house.Id, l.Id); if (cur == null) continue;
                foreach (var o in l.Options) { int gain = o.Opinions.GetValueOrDefault(e.Id) - LawLife.Opinion(w, house.Id, l, cur, e.Id); if (gain > bestGain) { bestGain = gain; wants = $"{Counted.Lower(l.Name)} set to {Counted.Lower(o.Name)} (+{gain}, {LawLife.CostOf(w, cat, house.Id, l)} influence{(PolicySystem.OnCooldown(w, house.Id, l.Id) ? ", on cooldown" : "")})"; } }
            }
            return new EstateCard(e.Id, e.Name, e.Description, a, target, mood, fx, says.Count == 0 ? "no law moves them" : string.Join(" · ", says), petition, hostileIn, wants);
        }).ToList();
        var reach = cat.Laws.Where(l => l.Reach && SenateActs.Dormant(w, l.Id) == null).OrderBy(l => l.Category, StringComparer.Ordinal).ThenBy(l => l.Name, StringComparer.Ordinal).Select(l =>
        {
            var o = PolicySystem.ReachOption(w, cat, l); bool act = l.Scope == "senate";
            string? holder = l.Scope == "chair" ? RegionSystem.CapitalHolder(w)?.Id : l.Scope == "emperor" ? ThroneSystem.Emperor(w)?.Id : l.Scope.StartsWith("office:") ? OfficeSystem.HolderHouse(w, l.Scope["office:".Length..]) : null;
            // an office by its own name ("the Speaker of the Senate"), and an empty office with the reason the custom stands (persona playtest, round 1, C-13)
            var od = l.Scope.StartsWith("office:") ? offices?.Def(l.Scope["office:".Length..]) : null;
            string scopeSaid = od != null ? "the " + od.Name : PolicySystem.ScopeName(l.Scope);
            string? holderWho = od != null && OfficeSystem.Holding(w, od.Id) is { } held && w.Char(held.CharacterId) is { } hc ? $" ({hc.Name})" : "";
            string setBy = act ? (w.Laws.TryGetValue(PolicySystem.SenateHolder, out var set) && set.ContainsKey(l.Id) ? "by an Act of the Senate" : "the custom, no Act yet carried")
                : holder == null ? (od != null ? $"no one holds the office of {od.Name}: the Senate has commissioned no one to it, and until it does the law stands as it is" : $"no one holds {scopeSaid}")
                : holder == house.Id ? "set by you, as " + scopeSaid : $"set by {w.House(holder)?.Name ?? holder}{holderWho}, as {scopeSaid}";
            return new ReachLawLine(l.Id, l.Name, l.Category, (o ?? l.DefaultOption).Name, Effects((o ?? l.DefaultOption).Effects), setBy, act, holder == house.Id, act ? Math.Max(0, w.Counter($"law_cd:{PolicySystem.SenateHolder}:{l.Id}") - w.Turn) : 0);
        }).ToList();
        return new ChanceryCard(laws, estates, w.PoolsFor(p.Id).Influence, reach, bound);
    }

    /// <summary>A name in the middle of a sentence: lower case, but the Reach keeps its capital ("the levy of the Reach").</summary>
    private static string InProse(string name) => System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), @"\breach\b", "Reach");
}
