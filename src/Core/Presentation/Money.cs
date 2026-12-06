using System.Globalization;
using Praetoria.Core.State;

namespace Praetoria.Core;

/// <summary>
/// How money is written (docs/MONEY.md; the owner, 2026-11-22: "If you're paying a commoner 1-3 for a position, but your house total
/// is like 24 that math doesn't make sense... the costs and economy for credits needs to be rescaled").
/// <para>A house keeps its books in <b>hundreds of credits</b>. Every amount the rules reckon with (a treasury, a cost, a yield, a
/// purse, a debt, a price, a fee, a bribe, a dowry, a house's wealth) is a whole number of hundreds, as it always was: no rule changed
/// when the scale did. What changed is what a player is shown: 28 in the books is written "2,800".</para>
/// <para>Below a hundred there are single credits: <see cref="Resources.Coin"/>. A servant's wage is 1 to 3 of them a year. Only what is
/// truly small is counted in them.</para>
/// Every amount of credits the game writes for a player goes through here, so that no screen shows the books' own figure.
/// </summary>
public static class Money
{
    /// <summary>Credits in one unit of a house's books.</summary>
    public const int PerUnit = 100;
    /// <summary>A figure with its thousands marked, and the true minus below nought ("−1,000"), never a hyphen (docs/PERSONA_PLAYTEST.md,
    /// round 1, A-02: "brings it -100 credits").</summary>
    private static string N(long credits) => credits < 0 ? "−" + (-credits).ToString("#,0", CultureInfo.InvariantCulture) : credits.ToString("#,0", CultureInfo.InvariantCulture);

    /// <summary>An amount from the books, as the number of credits it is: 28 is "2,800".</summary>
    public static string Show(long units) => N(units * PerUnit);
    /// <summary>The same for a reckoned figure that is not whole (an average, a worth a year): 1.25 is "125".</summary>
    public static string Show(double units) => N((long)Math.Round(units * PerUnit));
    /// <summary>With its sign, for a change: "+800", "−200" (the true minus), "0".</summary>
    public static string Signed(long units) => units > 0 ? "+" + Show(units) : units < 0 ? "−" + Show(-units) : "0";
    /// <summary>With the word: "2,800 credits".</summary>
    public static string Credits(long units) => Show(units) + " credits";
    /// <summary>For a loop over every resource: credits as credits, anything else as the count it is.</summary>
    public static string Of(string resource, long n) => resource == Resource.Credits ? Show(n) : Counted.Figure(n);
    public static string SignedOf(string resource, long n) => n > 0 ? "+" + Of(resource, n) : n < 0 ? "−" + Of(resource, -n) : "0";
    /// <summary>What a treasury holds, to the single credit: its hundreds and its odd coin, with the true minus below nought ("1,925",
    /// "−575"). The one way any screen, report or answer says what a treasury holds (docs/STEAM_REVIEW.md 8: a wedding's answer said
    /// 1,900 from the hundreds and 1,925 two lines down); a test reads the source for a treasury written from its hundreds alone.</summary>
    public static string Held(Resources t) => Exact(t.Total);
    /// <summary>The same with the word: "1,925 credits".</summary>
    public static string HeldCredits(Resources t) => Held(t) + " credits";
    /// <summary>What a treasury holds of one good: credits to the single credit as <see cref="Held"/> says them, a good as its count. A
    /// refusal that says what the house "has" says it this way, so it reads as the top bar does (the economic player's E-11: "needs 600
    /// credits (the house has 300)" with 391 in the treasury).</summary>
    public static string HeldOf(Resources t, string resource) => resource == Resource.Credits ? Held(t) : Of(resource, t.Get(resource));
    /// <summary>What a treasury would hold after a change of <paramref name="units"/> in the books (a cost is negative), to the single
    /// credit and with the true minus: what a treasury of 1,925 would hold after −2,500 is "−575".</summary>
    public static string HeldAfter(Resources t, long units) => Exact(t.Total + units * PerUnit);
    /// <summary>What moved between two states of a treasury, a part for each resource: "−205 credits", "+3 materials". Credits are to the
    /// single credit, so a scene that paid a servant's purse says so.</summary>
    public static List<string> Changed(Resources before, Resources after)
    {
        var parts = new List<string>(); long d = after.Total - before.Total;
        if (d != 0) parts.Add((d > 0 ? "+" : "−") + N(Math.Abs(d)) + " credits");
        foreach (var k in Resource.All) { if (k == Resource.Credits) continue; int by = after.Get(k) - before.Get(k); if (by != 0) parts.Add((by > 0 ? "+" : "−") + Math.Abs(by).ToString(CultureInfo.InvariantCulture) + " " + Resource.Label(k)); }
        return parts;
    }
    /// <summary>A sum a player typed in credits, as the books' hundreds: to the nearest hundred, half up (20,000 is 200; 20,049 is 200;
    /// 20,050 is 201). A box that takes credits gives its command this.</summary>
    public static int ToBooks(long credits) => (int)Math.Clamp((credits + PerUnit / 2) / PerUnit, int.MinValue, int.MaxValue);
    /// <summary>A sum already reckoned in single credits, as a bare number: 2595 is "2,595".</summary>
    public static string Exact(long credits) => credits < 0 ? "−" + N(-credits) : N(credits);
    /// <summary>A change already reckoned in single credits, with its sign and the true minus: "+2,595", "−75", "0".</summary>
    public static string SignedExact(long credits) => credits > 0 ? "+" + N(credits) : credits < 0 ? "−" + N(-credits) : "0";
    /// <summary>An amount that is already in single credits (a servant's wage): "1 credit", "6 credits".</summary>
    public static string Coin(long credits) => credits == 1 ? "1 credit" : N(credits) + " credits";
}
