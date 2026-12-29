namespace Praetoria.Core.State;

/// <summary>One good on the Reach's commodity market as it stands (docs/ECONOMY_MARKET.md stage A): its price, the merchants' stock,
/// the running averages of demand and supply the price is read from, this turn's orders, and a short history. Serialised with the World.</summary>
public sealed class GoodState
{
    public string Id { get; set; } = "";
    /// <summary>Credits a unit, before the spread and any tariff. The market's own figure: what every screen reads is the settled price,
    /// this held under any edict's ceiling (<see cref="Systems.Economy.WorthOf(World, string)"/>, <see cref="Systems.MarketSystem.PriceOf"/>).</summary>
    public double Price { get; set; }
    /// <summary>The good's usual price, as the catalogue sets it (written when the market opens and each time it is read), so that an edict's
    /// ceiling, which is set in the hundred of it, can be read from the state alone (the Paradox player's round 3, bug 12: helium at 500 on
    /// the Exchange, 763 in the top bar and 782 on the Ventures tab in one year). 0 on a good no catalogue has seen yet.</summary>
    public double Base { get; set; }
    /// <summary>What the merchants hold. Orders draw it down or fill it at once; it drifts back to its target over years.</summary>
    public double Stock { get; set; }
    /// <summary>The stock when this turn's trading opened: the yardstick an order's weight is measured against.</summary>
    public double StockRef { get; set; }
    public double DemandShort { get; set; }
    public double DemandLong { get; set; }
    public double SupplyShort { get; set; }
    public double SupplyLong { get; set; }
    /// <summary>Units the houses bought and sold this turn so far.</summary>
    public double Bought { get; set; }
    public double Sold { get; set; }
    /// <summary>The house that bought most this turn, for the cause line.</summary>
    public string TopBuyer { get; set; } = "";
    public double TopBought { get; set; }
    /// <summary>The Reach's total holdings of the good at the last reckoning, from which consumption is read.</summary>
    public int LastTotal { get; set; }
    public double LastProduction { get; set; }
    public double LastConsumption { get; set; }
    /// <summary>The share of the Reach's need that its own production and imports do not meet, 0..1.</summary>
    public double Deficit { get; set; }
    /// <summary>Why the price moved this year, in the world's terms.</summary>
    public string Cause { get; set; } = "";
    /// <summary>Recent prices, oldest first.</summary>
    public List<double> History { get; set; } = new();
    /// <summary>Where the market aimed the price at the last reckoning, and the factor of each cause in it (as logarithms), so the next
    /// year's move can be split into what changed (docs/ECONOMY_MARKET.md, "Why a price moved").</summary>
    public double Target { get; set; }
    public Dictionary<string, double> Factors { get; set; } = new();
    /// <summary>The year's move by cause, in whole per cent of last year's price, largest first: they add up to the move the note says.</summary>
    public Dictionary<string, int> Parts { get; set; } = new();

    // ---- supply that answers the price (docs/BOOMS.md)
    /// <summary>What works opened while the good was dear bring up in a year, over and above what the houses' own bring.</summary>
    public double Works { get; set; }
    /// <summary>Works being opened.</summary>
    public List<WorksOrder> Opening { get; set; } = new();
    /// <summary>How many years together it has stood dear.</summary>
    public int DearYears { get; set; }
    /// <summary>What each region's price is against the Reach's: 1.2 where it is a fifth dearer (docs/REGIONS_TRADE.md). Empty before the first reckoning.</summary>
    public Dictionary<string, double> Local { get; set; } = new();
    /// <summary>What each region's own worlds and ventures bring up of it in a year, and what it uses.</summary>
    public Dictionary<string, double> LocalMade { get; set; } = new();
    public Dictionary<string, double> LocalNeed { get; set; } = new();

    // ---- cornering (docs/ECONOMY_MARKET.md, "Cornering a good"): who held the most of all there is at the last reckoning
    /// <summary>The house that held the largest share of all there is of the good, if that share was a third or more; "" otherwise.</summary>
    public string CornerHouse { get; set; } = "";
    /// <summary>That house's share of all there is (the merchants' stock and every house's store), 0..1.</summary>
    public double CornerShare { get; set; }
    /// <summary>Whether that house holds half or more: the good is cornered.</summary>
    public bool Cornered { get; set; }
    /// <summary>The turn the corner that stands was made (-1 = no corner stands).</summary>
    public int CornerSince { get; set; } = -1;
    /// <summary>What the holding adds to the price the market aims at, as a share of it: 0 = nothing, 0.5 = half as much again.</summary>
    public double CornerPremium { get; set; }
}

/// <summary>The Reach's markets: the commodity prices now, and (stage C) the Exchange's confidence and index.</summary>
public sealed class MarketState
{
    public Dictionary<string, GoodState> Goods { get; set; } = new();
    /// <summary>The turn the markets were last reckoned.</summary>
    public int LastTick { get; set; } = -1;
    /// <summary>Everyone on the Reach's worlds when the markets opened: the Reach's own demand grows with its people from here (0 = not yet counted).</summary>
    public int PopRef { get; set; }
    public GoodState? Good(string id) => Goods.TryGetValue(id, out var g) ? g : null;

    /// <summary>The rushes that run, and those of the last few years (docs/BOOMS.md); the goods on the lanes (docs/REGIONS_TRADE.md).</summary>
    public List<Rush> Rushes { get; set; } = new();
    public List<Convoy> Convoys { get; set; } = new();
    public int TradeSeq { get; set; }
    /// <summary>The year a rush last broke (0: never).</summary>
    public int BrokeTurn { get; set; }

    // ---- the Exchange (stage C): one number for how the Reach's money feels, and an index of every listed share
    /// <summary>Confidence in the Reach as a whole, about 0.6..1.25: down with war and crisis and debt, up with years of peace.</summary>
    public double Confidence { get; set; } = 1;
    /// <summary>All listed shares together, 100 when the Exchange opened.</summary>
    public double Index { get; set; } = 100;
    public List<double> IndexHistory { get; set; } = new();
    /// <summary>Years in a row with no war in the Reach or abroad.</summary>
    public int PeaceYears { get; set; }
    /// <summary>What moved the market this year, in the world's terms.</summary>
    public List<string> Movers { get; set; } = new();
    /// <summary>The turn the Treasurer last steadied the market from the Reach's purse (-1 = never).</summary>
    public int SteadiedTurn { get; set; } = -1;
    /// <summary>The turn the Exchange was last reckoned.</summary>
    public int LastExchangeTick { get; set; } = -1;
    /// <summary>Repeating trades: a good bought or sold every year at the turn of the year (docs/ECONOMY_MARKET.md, "Standing orders").</summary>
    public List<StandingOrder> Standing { get; set; } = new();
}

/// <summary>A house's order to buy or sell a good every year, as Stellaris's market has (docs/QOL_PLAYTEST.md 20). It runs at the turn
/// of the year, before the house's marshal buys fuel, and says what it did the last time.</summary>
public sealed class StandingOrder
{
    public string HouseId { get; set; } = "";
    public string Good { get; set; } = "";
    /// <summary>True to sell, false to buy.</summary>
    public bool Sell { get; set; }
    /// <summary>How many units a year.</summary>
    public int Units { get; set; }
    /// <summary>The year it was given.</summary>
    public int Since { get; set; }
    /// <summary>The year it last ran (-1 = not yet), how many units it moved and for how many single credits.</summary>
    public int LastTurn { get; set; } = -1;
    public int LastUnits { get; set; }
    public long LastExact { get; set; }
    /// <summary>What it did the last time, in words.</summary>
    public string LastSays { get; set; } = "";
    /// <summary>The years running it has bought or sold nothing.</summary>
    public int Idle { get; set; }
    /// <summary>A purchase for the building sites (docs/ECONOMY_MARKET.md, "Standing orders"; docs/ALIVE_PLAN.md, item 4: "materials as a
    /// problem solved once"): it buys what the house's sites will want of the good at their next instalments beyond what the stores hold,
    /// up to <see cref="Units"/>, and nothing when the stores hold enough.</summary>
    public bool ForBuilds { get; set; }
}
