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
        string best = w.House(houseId) is { } h && h.Treasury.Influence > BestAt && Best(w, content, h) is { } b ? $" With {h.Treasury.Influence} in store, the best use now: {b.says}." : "";
        return $"It is spent to {string.Join("; to ", uses)}.{sale}{best} Decrees, edicts, motions and the choices of the year's reports spend influence, which grows each year to a cap, not clout.";
    }

    /// <summary>The store past which the house is told its clout's best use (the persona loop, round 2, L-08: "Clout piled up to 62 with
    /// nothing I needed to spend it on").</summary>
    public const int BestAt = 20;
    /// <summary>What a unit of clout fetches sold to the brokers, in single credits: the figure a house's worth counts it at (<see cref="Wealth.FetchOf"/>).</summary>
    public static long Fetches(World w, ContentDatabase content, string houseId) => Wealth.FetchExact(w, houseId, Resource.Influence, content.Trade, content.Holdings);

    /// <summary>The best use of the store now, as a spend and its target, and in words: a restless world calmed; a governor who thinks
    /// ill of you won; a vote for a motion your house has before the Senate, from the house most likely to vote against it; the estates'
    /// backing where one stands against your laws; else a favour from the greatest house that does not owe you one; else what the store
    /// past what a house keeps by would fetch at the brokers. Null when nothing is to be done.</summary>
    public static (string kind, string target, string says)? Best(World w, ContentDatabase content, House house)
    {
        var head = Economy.HeadOf(w, house); if (head == null) return null;
        bool Can(string kind, string target) => new SpendCloutCommand(head.Id, kind, target, content.Policies).RefusalIn(w) == null;
        if (w.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.Unrest >= 40).OrderByDescending(h => h.Unrest).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h => Can(SpendCloutCommand.Calm, h.Id)) is { } restless)
            return (SpendCloutCommand.Calm, restless.Id, $"calm {restless.Name}, whose unrest is {restless.Unrest} ({SpendCloutCommand.Price(SpendCloutCommand.Calm)} clout: −{SpendCloutCommand.CalmUnrest})");
        if (w.HoldingsOf(house.Id).Where(h => h.GovernorId.Length > 0 && h.GovernorId != head.Id && (w.GetRelationship(h.GovernorId, head.Id)?.Disposition ?? 0) < 0).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h => Can(SpendCloutCommand.Governor, h.Id)) is { } sour)
            return (SpendCloutCommand.Governor, sour.Id, $"win the governor of {sour.Name}, who thinks ill of you ({SpendCloutCommand.Price(SpendCloutCommand.Governor)} clout)");
        if (w.Motions.Any(m => m.Open && m.ProposerHouseId == house.Id)
            && TheHouses.Of(w).Where(h => h.Id != house.Id && Economy.HeadOf(w, h) != null).OrderBy(h => DealingsSystem.RegardOf(w, h, house)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h => Can(SpendCloutCommand.Vote, h.Id)) is { } voter)
            return (SpendCloutCommand.Vote, voter.Id, $"buy the vote of {voter.Name} for your motion before the Senate ({SpendCloutCommand.Price(SpendCloutCommand.Vote)} clout)");
        if (content.Policies.Estates.Any(e => w.Counter("estate_offset:" + e.Id) < 0) && Can(SpendCloutCommand.Estates, ""))
            return (SpendCloutCommand.Estates, "", $"win the estates' backing for your laws ({SpendCloutCommand.Price(SpendCloutCommand.Estates)} clout: +{SpendCloutCommand.EstatesPush} each)");
        if (TheHouses.Of(w).Where(h => h.Id != house.Id && Economy.HeadOf(w, h) != null).OrderByDescending(h => h.Wealth).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h => Can(SpendCloutCommand.Vote, h.Id)) is { } great)
            return (SpendCloutCommand.Vote, great.Id, $"have {great.Name}, the richest house that owes you nothing, owe you its vote for your next motion ({SpendCloutCommand.Price(SpendCloutCommand.Vote)} clout)");
        int spare = house.Treasury.Influence - NpcPurse.CloutKept; long each = Fetches(w, content, house.Id);
        return spare > 0 && each > 0 ? ("", "", $"sell {spare} to the brokers for {Money.Exact(spare * each)} credits, at {Money.Exact(each)} a unit, and keep {NpcPurse.CloutKept} for suits") : null;
    }
}
