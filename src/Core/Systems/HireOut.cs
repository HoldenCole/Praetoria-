using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Men hired out (docs/ECONOMY_MARKET.md, "Manpower past the cap"; the persona loop, round 2, K-09). Manpower is not sold on the exchanges:
/// the brokers hire men out to the free companies and the houses. A house's worlds that raise more than they can muster hire the rest out
/// as the year turns, and a house may hire out men it holds at any time from the Exchange's manpower row. Either way they fetch the hire
/// price: the market's price of manpower (held under any edict's ceiling) less the brokers' cut, and less again the more men the brokers
/// have on their hands. Every man hired out across the Reach is on their hands for a while (half of them are still unhired a year later),
/// so a house that hires out men year after year finds the price falling: it is a small line, not a house's living. RNG-free.
/// </summary>
public static class HireOut
{
    /// <summary>The brokers' cut is what is left of the market's price: they pay this share of it, a man, with no men on their hands.</summary>
    public const int Pct = Economy.HirePct;
    /// <summary>How many men the brokers can place in a year before the price they pay falls by half: what the free companies and the
    /// houses take on.</summary>
    public const int Depth = 60;
    /// <summary>The men on the brokers' hands as the year opened (half of last year's, and those hired out in it), and those hired out
    /// since, across the Reach.</summary>
    public const string GlutKey = "hire_glut", YearKey = "hire_glut_year";

    /// <summary>The men the brokers have on their hands now: what was left as the year opened, and what has been hired out since.</summary>
    public static int OnHand(World w) => w.Counter(GlutKey) + w.Counter(YearKey);

    /// <summary>The market's price of a man, held under an edict of maximum prices where one stands on manpower.</summary>
    public static double MarketPrice(World w, MarketCatalog? m)
    {
        double price = Economy.WorthOf(w, Resource.Manpower);   // the settled price, under any edict's ceiling
        return m?.Good(Resource.Manpower) is { } d ? EdictSystem.Capped(w, d, price) : price;
    }
    /// <summary>The share of the brokers' best price they pay with so many men on their hands, in the hundred: all of it with none, half
    /// with <see cref="Depth"/>.</summary>
    public static double GlutShare(double onHand) => Depth / (Depth + Math.Max(0, onHand));
    /// <summary>What the brokers pay a man in a lot of <paramref name="units"/>, in the books' hundreds: the market's price, less their cut,
    /// less the glut, the lot's own men counted half (the first of them is placed before the last).</summary>
    public static double UnitPrice(World w, MarketCatalog? m, int units = 1) =>
        MarketPrice(w, m) * Pct / 100.0 * GlutShare(OnHand(w) + Math.Max(0, units - 1) / 2.0);
    /// <summary>What hiring out so many men fetches now, in the books' hundreds, rounded.</summary>
    public static int Fetch(World w, MarketCatalog? m, int units) => units <= 0 ? 0 : (int)Math.Round(units * UnitPrice(w, m, units));
    /// <summary>The same to the single credit, as a plate shows what the click pays.</summary>
    public static long FetchExact(World w, MarketCatalog? m, int units) => units <= 0 ? 0 : (long)Math.Floor(units * UnitPrice(w, m, units) * Money.PerUnit + 1e-6);

    /// <summary>As the year turns, before the houses' worlds raise their men: half of what was on the brokers' hands goes to the companies,
    /// and last year's hires are on their hands now.</summary>
    public static void Turn(World w)
    {
        int left = w.Counter(GlutKey) / 2 + w.Counter(YearKey);
        if (left > 0) w.WorldCounters[GlutKey] = left; else w.WorldCounters.Remove(GlutKey);
        w.WorldCounters.Remove(YearKey);
    }
    /// <summary>Men hired out across the Reach: the brokers have them on their hands.</summary>
    public static void Placed(World w, int units) { if (units > 0) w.WorldCounters[YearKey] = w.Counter(YearKey) + units; }

    /// <summary>Why the house cannot hire out so many men now, or null.</summary>
    public static string? Refusal(World w, House? house, int units)
    {
        if (house == null) return "no house";
        if (units <= 0) return "nothing to hire out";
        if (house.Treasury.Manpower <= 0) return "the house has no men to hire out";
        if (house.Treasury.Manpower < units) return $"the house holds only {house.Treasury.Manpower} manpower";
        return w.Market == null ? "there are no brokers in this age" : null;
    }
    /// <summary>The house hires out men it holds, now: the brokers pay the hire price to the single credit, and have the men on their hands.</summary>
    public static long Hire(World w, House house, MarketCatalog? m, int units)
    {
        long paid = FetchExact(w, m, units);
        house.Treasury.Manpower -= units; house.Treasury.AddCoin((int)paid); Placed(w, units);
        w.Log($"{house.Name} hires out {Men(units)} to the free companies for {Money.Exact(paid)} credits.");
        return paid;
    }
    /// <summary>"1 man", "9 men".</summary>
    public static string Men(long n) => n == 1 ? "1 man" : $"{Counted.Figure(n)} men";

    /// <summary>The rule in words, for the manpower row and the build list: what a man fetches now and why.</summary>
    public static string Says(World w, MarketCatalog? m)
    {
        double market = MarketPrice(w, m), each = UnitPrice(w, m); int onHand = OnHand(w);
        return $"The brokers pay {Money.Show(each)} a man now: the market's {Money.Show(market)}, less their cut of {100 - Pct} in the hundred"
            + (onHand > 0 ? $", and less again for the {Men(onHand)} hired out across the Reach they still have on their hands ({(int)Math.Round(100 * GlutShare(onHand))} in the hundred of their best price)" : "")
            + ". The more men are hired out, the less they pay: half of those on their hands are placed each year.";
    }
}
