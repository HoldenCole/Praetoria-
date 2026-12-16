using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One thing that moves what a house pays on the exchanges: a law, an edict, an estate's temper. <paramref name="Pct"/> is in the
/// hundred, "−10" for ten less; <paramref name="Why"/> says where it comes from ("your tariffs law").</summary>
public sealed record TariffPart(string Name, int Pct, string Why);

/// <summary>The terms a house trades on, said once for every screen (docs/PERSONA_PLAYTEST.md, round 1, K-06: "the quote shows its
/// working ... the headline states the house's spread as it is now, buy and sell sides"). The figures are the ones
/// <see cref="MarketSystem.BuyPrice"/> and <see cref="MarketSystem.SellPrice"/> use: half the spread on each side, the law of trade on the
/// buying side only, and never a price to buy below the price to sell.</summary>
public sealed record TradeTerms(int SpreadPct, int Raw, IReadOnlyList<TariffPart> Parts, bool OwnMarket, string Through, string Narrow, bool Embargoed)
{
    /// <summary>The law of trade as a factor on a purchase: one less a tenth for each ten in the hundred off, and never below a tenth.</summary>
    public double Tariff => Math.Max(0.1, 1 + Raw / 100.0);
    /// <summary>Half the spread, as a share: what is added to the price to buy and taken off the price to sell.</summary>
    public double Half => SpreadPct / 200.0;
    /// <summary>The law takes more off a purchase than half the spread adds: the house pays what it would get.</summary>
    public bool Clamped => (1 + Half) * Tariff < 1 - Half;
    /// <summary>What the house pays against the market's price, as a factor, before an order's own weight.</summary>
    public double BuyFactor => Math.Max((1 + Half) * Tariff, 1 - Half);
    public double SellFactor => 1 - Half;
    /// <summary>What the house pays and gets against the market's price, in the hundred, rounded: "+4" and "−15".</summary>
    public int BuyPct => (int)Math.Round((BuyFactor - 1) * 100, MidpointRounding.AwayFromZero);
    public int SellPct => -(int)Math.Round(Half * 100, MidpointRounding.AwayFromZero);
    /// <summary>The law of trade in the hundred, as <see cref="MarketSystem.TariffPct"/> says it.</summary>
    public int TariffPct => (int)Math.Round((Tariff - 1) * 100);

    /// <summary>The headline figure: "+4% · −15%".</summary>
    public string Short => $"{Sg(BuyPct)}% · {Sg(SellPct)}%";

    /// <summary>The working of the price to buy, from the market's price: "784, +15% for your spread, −10% free trade (your tariffs law)".
    /// Where more than one law of trade moves it, they are one share together, taken off the price with the spread on it, and said so:
    /// "220, +15% for your spread, then −18% by the laws of trade together (−10% open lanes, −8% the aedile's edict)" (round 4, the
    /// general, I17: the parts said one by one gave 213 added or 209 taken in turn, never the 208 paid).</summary>
    public string BuyWorking(double price)
    {
        var bits = new List<string> { Money.Show(price), $"+{Pct(Half)}% for your spread" };
        if (Parts.Count > 1) bits.Add($"then {Sg(Raw)}% by the laws of trade together ({string.Join(", ", Parts.Select(PartSays))})");
        else foreach (var p in Parts) bits.Add(PartSays(p));
        if (Raw != 0 && Tariff <= 0.1 + 1e-9) bits.Add("the law never takes more than nine tenths off");
        if (Clamped) bits.Add("held at what you would get, as the merchants do not sell for less than they buy");
        return string.Join(", ", bits);
    }
    private static string PartSays(TariffPart p) => $"{Sg(p.Pct)}% {Low(p.Name)}{(p.Why.Length > 0 ? $" ({p.Why})" : "")}";
    /// <summary>The working of the price to sell: "784, −15% for your spread".</summary>
    public string SellWorking(double price) => $"{Money.Show(price)}, −{Pct(Half)}% for your spread";

    /// <summary>The sum in plain words, for a tooltip: each side of the spread, each law that moves it, and what it comes to.</summary>
    public string Says()
    {
        if (Embargoed) return "The Senate's embargo closes the exchanges to your house: nothing is bought or sold until it lifts.";
        string laws = Parts.Count == 0 ? "" : Parts.Count == 1 ? $", then {LessOrMore(Parts[0].Pct)} by {Low(Parts[0].Name)}{(Parts[0].Why.Length > 0 ? $" ({Parts[0].Why})" : "")}"
            : $", then {LessOrMore(Raw)} by the laws of trade together ({string.Join(", ", Parts.Select(PartSays))})";
        string pay = $"You pay the market's price, {Pct(Half)}% more for your spread{laws}: {Sg(BuyPct)}% on the market's price in all"
            + (Clamped ? ", which is what you would get for one: the law takes off more than your spread adds, and the merchants do not sell for less than they buy" : "") + ".";
        string get = $" You get the market's price, {Pct(Half)}% less for your spread: {Sg(SellPct)}%. The law of trade falls on buying only.";
        return pay + get;
    }

    /// <summary>The house's terms for the Exchange's opening line: what it pays and gets against the market's price, with the half of the
    /// spread and the laws of trade apart where both move a purchase (round 4, the veteran, I14: "a 10% spread: you pay 10% over", of which
    /// the spread was 5% and the laws of trade the rest). The laws of trade are their own share, taken off the price with the spread on it,
    /// as the working of a purchase says (round 4, the general, I17), and the merchants' floor is named where it holds the price.</summary>
    public string Line(string terms)
    {
        if (Embargoed) return "";
        int half = (int)Math.Round(Half * 100, MidpointRounding.AwayFromZero), law = TariffPct;
        return $"You trade {terms}, at a {SpreadPct}% spread, half of it on each side: you pay {Over(BuyPct)} the market's price"
            + (law != 0 ? $" (your spread {Sg(half)}%, then the laws of trade {Sg(law)}%{(Clamped ? ", held at what you would get" : "")})" : "") + $" and get {Over(SellPct)} it.";
    }
    private static string LessOrMore(int pct) => $"{Math.Abs(pct)}% {(pct < 0 ? "less" : "more")}";
    private static string Over(int pct) => pct == 0 ? "the whole of" : pct > 0 ? $"{pct}% over" : $"{-pct}% under";
    /// <summary>Where the house's narrow spread comes from, or how it could have one, in a line.</summary>
    public string Terms => OwnMarket ? $"Your own market ({Through}): a {SpreadPct}% spread." : $"Through the caravaneers: a {SpreadPct}% spread. {Narrow}";

    private static string Sg(int n) => n > 0 ? "+" + n : n < 0 ? "−" + -n : "0";
    private static string Pct(double share) => (share * 100).ToString("0.#");
    private static string Low(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}

public static class TradeTermsOf
{
    private const string Key = "market_price_pct";

    /// <summary>The terms the house trades on now.</summary>
    public static TradeTerms For(World w, TradeRules t, string houseId)
    {
        var parts = new List<TariffPart>(); var cat = t.Policies;
        if (!cat.IsEmpty)
        {
            if (w.OfTheReach(houseId))
            {
                foreach (var law in cat.Laws.Where(l => l.Reach))
                    if (PolicySystem.ReachOption(w, cat, law) is { } o && o.Effects.GetValueOrDefault(Key) is var v and not 0)
                        parts.Add(new(o.Name, v, $"{law.Name}, the law of the Reach"));
                foreach (var e in w.Edicts)
                    if (e.Domain.Length == 0 && e.Effects.GetValueOrDefault(Key) is var v and not 0) parts.Add(new(e.Name, v, "an edict on the whole Reach"));
            }
            foreach (var law in cat.Laws.Where(l => !l.Reach))
                if (PolicySystem.HoldsScope(w, houseId, law.Scope) && PolicySystem.Option(w, cat, houseId, law.Id) is { } o && o.Effects.GetValueOrDefault(Key) is var v and not 0)
                    parts.Add(new(o.Name, v, $"your {law.Name.ToLowerInvariant()} law"));
            if (!World.Outsider(houseId))
                foreach (var e in cat.Estates)
                {
                    int a = PolicySystem.Approval(w, houseId, e.Id); bool loyal = a >= PolicySystem.Loyal;
                    var fx = loyal ? e.Loyal : a <= PolicySystem.Hostile ? e.Hostile : null;
                    if (fx != null && fx.GetValueOrDefault(Key) is var v and not 0) parts.Add(new($"the {e.Name.ToLowerInvariant()}", v, loyal ? "loyal to your house" : "hostile to your house"));
                }
            foreach (var e in w.Edicts)
                if (e.Domain == houseId && e.Effects.GetValueOrDefault(Key) is var v and not 0) parts.Add(new(e.Name, v, "an edict on your worlds"));
        }
        int raw = cat.IsEmpty ? 0 : PolicySystem.ReachModifierFor(w, cat, Key, houseId) + PolicySystem.Modifier(w, cat, houseId, Key);
        int named = parts.Sum(p => p.Pct); if (raw != named) parts.Add(new("other terms", raw - named, ""));

        bool own = MarketSystem.HasMarket(w, houseId, t.Holdings);
        string through = "";
        if (own)
        {
            var at = w.HoldingsOf(houseId).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => (h, b: h.Buildings.FirstOrDefault(b => t.Holdings.ExchangeBuildings.Contains(b)))).FirstOrDefault(x => x.b != null);
            through = at.b != null ? $"the {t.Holdings.Building(at.b)?.Name ?? at.b} on {at.h.Name}" : "the capital's exchange, as the house holds the capital";
        }
        return new TradeTerms(MarketSystem.SpreadPct(w, t, houseId), raw, parts, own, through, own ? "" : Narrow(w, t, houseId), SenateSystem.Embargoed(w, houseId));
    }

    /// <summary>Which buildings would give the house a market of its own, and where each may be built (K-06: "the 'narrows it to 10%'
    /// line says which building and where to build it").</summary>
    public static string Narrow(World w, TradeRules t, string houseId)
    {
        var worlds = w.HoldingsOf(houseId).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        var each = t.Holdings.ExchangeBuildings.Select(id => t.Holdings.Building(id)).Where(d => d != null).Select(d => d!)
            .OrderBy(d => d.Requires == null ? 1 : 0).ThenBy(d => d.Name, StringComparer.Ordinal).Select(d =>
            {
                if (d.Requires == null) return $"a {Counted.Mid(d.Name)} on any world";
                string spec = t.Holdings.Spec(d.Requires)?.Name ?? d.Requires;
                var fit = worlds.FirstOrDefault(h => h.Specialization == d.Requires);
                return $"a {Counted.Mid(d.Name)} on a {spec} world{(fit != null ? $" (such as {fit.Name})" : "")}";
            }).ToList();
        if (each.Count == 0) return "";
        string list = each.Count == 1 ? each[0] : string.Join(", ", each.Take(each.Count - 1)) + " or " + each[^1];
        return $"Your own market would make it {t.Market.Rules.SpreadPct}%: {list}, built from the world's panel. A world's free-port decree is a harbour law, not a market, and does not narrow it.";
    }

    /// <summary>What a building does on the Exchange, for its card ("" for one that does nothing there).</summary>
    /// <summary>For one not yet built by a house that trades through its own market already, that another adds nothing there (round 4, the
    /// veteran, I21: "opens your own market" on a Patronage Office, with the market open for years).</summary>
    public static string Opens(TradeRules t, string buildingId, World? w = null, string? houseId = null) =>
        !t.Holdings.ExchangeBuildings.Contains(buildingId) ? ""
            : w != null && houseId != null && MarketSystem.HasMarket(w, houseId, t.Holdings) ? "your house trades through its own market already: another adds nothing on the Exchange"
            : $"opens your own market: you trade at a {t.Market.Rules.SpreadPct}% spread, not the caravaneers' {t.Market.Rules.CaravanSpreadPct}%, and sell favours for coin at the full rate";
}
