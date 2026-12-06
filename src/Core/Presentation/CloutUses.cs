using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What spends the house's clout (influence in store), and at what price: the one list the top bar's tooltip reads (the persona loop's
/// E-17: "the clout tooltip says decrees and the Exchange spend it, but every decree costs influence"). Each price is read from where the
/// act itself charges it, so the list and the act agree. Decrees, edicts, motions and the year's acts spend this year's influence (the
/// action points at the right of the top bar), not clout.
/// </summary>
public static class CloutUses
{
    /// <summary>Each act that takes clout from the store, and how much.</summary>
    public static List<(string what, int clout)> Of(ContentDatabase content) => new List<(string what, int clout)>
    {
        ("bring a suit before the courts", LadderSystem.BringClout),
        ("answer a suit with one of your own", LadderSystem.CounterClout),
        ("demand that the holder of a province make way", content.Holdings.Provinces.DemandInfluence),
        ("demand that the holder of a world make way", content.Holdings.Provinces.DemandInfluenceWorld),
        ("charter one of your ventures as a company on the Exchange", content.Exchange.Rules.IncorporateInfluence),
        ("use a company's golden share", content.Exchange.Rules.GoldenInfluence),
    }.Concat(SpendCloutCommand.Kinds.Select(k => ($"buy {SpendCloutCommand.Name(k)}, once a year", SpendCloutCommand.Price(k)))).ToList();   // what clout buys outright (round 1, F)

    /// <summary>The list in words, with what a unit fetches sold in private: "It is spent to bring a suit before the courts (2 clout); ...
    /// Sold in private, a unit fetches 400 credits. Decrees and edicts spend this year's influence, not clout."</summary>
    public static string Says(World w, ContentDatabase content, string houseId)
    {
        var uses = Of(content).Where(u => u.clout > 0).Select(u => $"{u.what} ({u.clout} clout)");
        string sale = content.Holdings.Rates.FirstOrDefault(r => r.Give == Resource.Influence && r.Get == Resource.Credits) is { } rate
            ? $" Sold in private on the Exchange, a unit fetches {Money.Credits(ExchangeCommand.Received(w, houseId, rate, content.Holdings, 1))}{(ExchangeCommand.HasExchange(w, houseId, content.Holdings) ? "" : ", half the rate, as the house has no exchange of its own")}."
            : "";
        return $"It is spent to {string.Join("; to ", uses)}.{sale} Decrees, edicts, motions and the choices of the year's reports spend influence, which grows each year to a cap, not clout.";
    }
}
