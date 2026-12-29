using System.Text.Json;

namespace Praetoria.Core.Data;

/// <summary>A good the Reach trades (content/market/goods.json).</summary>
public sealed class GoodDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public double Base { get; init; } = 1;
    public double Sensitivity { get; init; } = 2;
    public int WarPct { get; init; }
    public double MinDemand { get; init; } = 4;
    public double MinStock { get; init; } = 6;
    public bool Buy { get; init; } = true;
    public bool Sell { get; init; } = true;
    /// <summary>A law effect of the Reach that must be in force for a house to buy this good; "" for none.</summary>
    public string License { get; init; } = "";
    /// <summary>The good's own cap, in the hundred of its base, under the market's: no house pays more for a unit, spread and law and all;
    /// 0 for the market's cap alone (round 2, I-12: helium-3 at twice its base, so a war does not ground the fleets of a house that cannot
    /// pay 3× for it).</summary>
    public int CapPct { get; init; }
}

/// <summary>The market's numbers (the `rules` object): see the content file for what each does.</summary>
public sealed class MarketRules
{
    public int SharePct { get; init; } = 25;
    public double CoverYears { get; init; } = 3;
    public int RelaxPct { get; init; } = 20;
    /// <summary>How fast stock above what the merchants like to hold leaves the Reach each year: the caravans carry a glut beyond the border.</summary>
    public int ExcessRelaxPct { get; init; } = 20;
    public int ShortPct { get; init; } = 50;
    public int LongPct { get; init; } = 8;
    public int EasePct { get; init; } = 50;
    public int SpreadPct { get; init; } = 10;
    public int CaravanSpreadPct { get; init; } = 30;
    public int ImpactPct { get; init; } = 100;
    /// <summary>The same for a sale: a lot thrown on the exchanges falls faster than a lot bought rises (the price trend, 2026-12-24: "I sold 5
    /// helium-3 and 10 men for about 3,800 credits in half a minute, against 700 a year from the estate").</summary>
    public int SellImpactPct { get; init; } = 100;
    public int DepthPct { get; init; } = 100;
    public int DeficitPct { get; init; } = 100;
    public int FloorPct { get; init; } = 50;
    public int CapPct { get; init; } = 300;
    public int HistoryKept { get; init; } = 12;
    public int SpikePct { get; init; } = 150;
    public int SlumpPct { get; init; } = 70;

    // ---- supply that answers the price (docs/BOOMS.md); 0 in worksPct and nothing answers it
    /// <summary>A good at this much of its usual price or more, for <see cref="DearYears"/> years together, has works opened for it, which bring it up <see cref="WorksYears"/> years on;
    /// at <see cref="CheapPct"/> or less, <see cref="ClosePct"/> of them close in a year.</summary>
    public int DearPct { get; init; } = 125;
    public int DearYears { get; init; } = 2;
    public int WorksPct { get; init; }
    public int WorksYears { get; init; } = 3;
    public int CheapPct { get; init; } = 90;
    public int ClosePct { get; init; } = 22;
    /// <summary>What a year's glut takes off the price, at the most.</summary>
    public int GlutPct { get; init; } = 45;
}

public sealed class MarketCatalog
{
    private readonly List<GoodDef> _goods;
    public MarketCatalog(MarketRules rules, IEnumerable<GoodDef> goods) { Rules = rules; _goods = goods.ToList(); }
    public static MarketCatalog Empty { get; } = new(new MarketRules(), Array.Empty<GoodDef>());
    public MarketRules Rules { get; }
    public IReadOnlyList<GoodDef> Goods => _goods;
    public GoodDef? Good(string id) => _goods.FirstOrDefault(g => g.Id == id);
    public bool IsEmpty => _goods.Count == 0;

    public static MarketCatalog LoadFromDirectory(string contentRoot)
    {
        var file = Path.Combine(contentRoot, "market", "goods.json"); if (!File.Exists(file)) return Empty;
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement;
        static double D(JsonElement el, string name, double fallback) => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
        var rules = new MarketRules();
        if (root.TryGetProperty("rules", out var r) && r.ValueKind == JsonValueKind.Object)
            rules = new MarketRules
            {
                SharePct = ConditionParser.Int(r, "sharePct", 25), CoverYears = D(r, "coverYears", 3), RelaxPct = ConditionParser.Int(r, "relaxPct", 20), ExcessRelaxPct = ConditionParser.Int(r, "excessRelaxPct", ConditionParser.Int(r, "relaxPct", 20)), ShortPct = ConditionParser.Int(r, "shortPct", 50),
                LongPct = ConditionParser.Int(r, "longPct", 8), EasePct = ConditionParser.Int(r, "easePct", 50), SpreadPct = ConditionParser.Int(r, "spreadPct", 10), CaravanSpreadPct = ConditionParser.Int(r, "caravanSpreadPct", 30),
                ImpactPct = ConditionParser.Int(r, "impactPct", 100), SellImpactPct = ConditionParser.Int(r, "sellImpactPct", ConditionParser.Int(r, "impactPct", 100)), DepthPct = ConditionParser.Int(r, "depthPct", 100), DeficitPct = ConditionParser.Int(r, "deficitPct", 100), FloorPct = ConditionParser.Int(r, "floorPct", 50),
                CapPct = ConditionParser.Int(r, "capPct", 300), HistoryKept = ConditionParser.Int(r, "historyKept", 12), SpikePct = ConditionParser.Int(r, "spikePct", 150), SlumpPct = ConditionParser.Int(r, "slumpPct", 70),
                DearPct = ConditionParser.Int(r, "dearPct", 125), DearYears = ConditionParser.Int(r, "dearYears", 2), WorksPct = ConditionParser.Int(r, "worksPct", 0), WorksYears = ConditionParser.Int(r, "worksYears", 3), CheapPct = ConditionParser.Int(r, "cheapPct", 90), ClosePct = ConditionParser.Int(r, "closePct", 22), GlutPct = ConditionParser.Int(r, "glutPct", 45)
            };
        var goods = new List<GoodDef>();
        if (root.TryGetProperty("goods", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var el in arr.EnumerateArray())
                if (el.ValueKind == JsonValueKind.Object)
                    goods.Add(new GoodDef
                    {
                        Id = ConditionParser.Str(el, "id"), Name = ConditionParser.OptStr(el, "name", ConditionParser.Str(el, "id")), Base = D(el, "base", 1), Sensitivity = D(el, "sensitivity", 2),
                        WarPct = ConditionParser.Int(el, "warPct", 0), MinDemand = D(el, "minDemand", 4), MinStock = D(el, "minStock", 6), Buy = ConditionParser.Bool(el, "buy", true), Sell = ConditionParser.Bool(el, "sell", true),
                        License = ConditionParser.OptStr(el, "license", ""), CapPct = ConditionParser.Int(el, "capPct", 0)
                    });
        return new MarketCatalog(rules, goods);
    }
}

/// <summary>What a trade needs to be priced: the goods and rules, the holdings catalog (which buildings are a market), the laws (tariffs, licences).</summary>
public sealed record TradeRules(MarketCatalog Market, HoldingCatalog Holdings, PolicyCatalog Policies)
{
    public static TradeRules Empty { get; } = new(MarketCatalog.Empty, HoldingCatalog.Empty, PolicyCatalog.Empty);
}
