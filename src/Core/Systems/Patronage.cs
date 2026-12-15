using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A world given as patronage (docs/WEALTH.md, "A world asked for is patronage"; the persona loop, round 2, L-10: "House Dorne, which likes
/// me, granted The Spire Archive for 3 influence ... Powerful, perhaps too cheap, but it is patronage, and it read well"). Asking a house for
/// a world (<see cref="Commands.PetitionFiefCommand"/>) still costs three influence and the regard of its head; what it is given costs more:
/// <list type="bullet">
/// <item>the granting house's head thinks the less of the house it gave to by the gift's worth (<see cref="RegardFall"/>): a part in the
/// hundred of what the granting house is worth for every point, from <see cref="FallLeast"/> to <see cref="FallMost"/>;</item>
/// <item>the house it gave to owes it a favour, called in at its next motion as a vote (You, Promises);</item>
/// <item>the world is held under the granting house for <see cref="HeldYears"/> years, on a province's terms: its customary dues, a year,
/// for each level of the world's seat (<see cref="Dues"/>), paid to the granting house's treasury. A war between the two ends it.</item>
/// </list>
/// RNG-free.
/// </summary>
public static class Patronage
{
    public const int HeldYears = 10, FallLeast = 5, FallMost = 30;

    /// <summary>What a world would be counted at in its holder's worth, in the books' hundreds: the land, and what is built on it at what
    /// it cost (the reckoning of <see cref="Wealth"/>).</summary>
    public static int Worth(Holding h, HoldingCatalog? cat)
    {
        int land = h.IsPlanet ? Wealth.PlanetValue + h.Prosperity / 5 : h.IsClaim ? Wealth.ClaimValue : Wealth.StationValue, built = 0;
        if (cat != null) foreach (var b in h.Buildings) if (cat.Building(b) is { } d) built += d.Cost.Credits + d.Cost.Materials;
        return land + built;
    }

    /// <summary>How far the granting head's regard falls for the gift: a point for every part in the hundred of the granting house's worth.</summary>
    public static int RegardFall(House grantor, int worth) =>
        Math.Clamp((int)Math.Round(worth * 100.0 / Math.Max(1, grantor.Wealth), MidpointRounding.AwayFromZero), FallLeast, FallMost);

    /// <summary>The dues a world held under a house pays it a year: a province's customary dues for each level of its seat.</summary>
    public static Resources Dues(Holding h, HoldingCatalog? cat)
    {
        var d = new Resources(); var tithe = cat?.Provinces.Tithe; int level = Math.Max(1, h.Provinces.Count > 0 ? h.Provinces[0].Level : 1);
        foreach (var r in Resource.All) d.Set(r, (tithe?.Get(r) ?? (r == Resource.Credits ? 1 : 0)) * level);
        return d;
    }

    /// <summary>The house a world is held under now, or null: until its term ends, while the two are at peace.</summary>
    public static House? Under(World w, Holding h) =>
        h.HeldUnderId.Length > 0 && h.HeldUnderUntil >= w.Turn && w.House(h.HeldUnderId) is { } over && over.Id != h.OwnerId && !w.AtWar(over.Id, h.OwnerId) ? over : null;

    /// <summary>The ledger's lines for the worlds held under another house: what the holder pays, and what the house over it is paid.</summary>
    public static IEnumerable<(string source, Resources delta)> Lines(World w, HoldingCatalog cat, string houseId)
    {
        foreach (var h in w.Holdings.Values.Where(h => h.HeldUnderId.Length > 0 && (h.OwnerId == houseId || h.HeldUnderId == houseId)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (Under(w, h) is not { } over || h.InRebellion) continue;
            var dues = Dues(h, cat); bool pays = h.OwnerId == houseId;
            if (pays) { var d = new Resources(); foreach (var r in Resource.All) d.Set(r, -dues.Get(r)); yield return ($"dues to {over.Name} for {h.Name}", d); }
            else yield return ($"dues from {w.House(h.OwnerId)?.Name ?? "a house"} for {h.Name}", dues);
        }
    }

    /// <summary>What a grant would cost the house given the world, in a sentence for the confirm and the plate.</summary>
    public static string Says(World w, House grantor, Holding world, HoldingCatalog? cat)
    {
        int worth = Worth(world, cat), fall = RegardFall(grantor, worth); var dues = Dues(world, cat);
        string head = Economy.HeadOf(w, grantor)?.Name ?? "its head";
        return $"{world.Name} is worth about {Money.Credits(worth)}, and patronage is not free: {head} thinks {fall} the less of you for so great a gift; "
            + $"your house owes {grantor.Name} a favour, which it calls in {WealthSystem.CalledInSays(WealthSystem.CoinCallSays(0))} (You, Promises); and you hold the world under {grantor.Name} "
            + $"for {Counted.Years(HeldYears)}, on a province's terms: {Presentation.CourtProjection.Bundle(dues)} a year in dues to it. A war between your houses ends that.";
    }

    /// <summary>The grant is made: the head's regard falls by the gift's worth, a favour is owed, and the world is held under the grantor.</summary>
    public static void Granted(World w, House grantor, House to, string askerId, Holding world, int worth)
    {
        if (Economy.HeadOf(w, grantor) is { } head) RegardBook.Move(w, head.Id, askerId, -RegardFall(grantor, worth), RegardBook.Throne);
        WealthSystem.OweFor(w, to.Id, grantor.Id);
        world.HeldUnderId = grantor.Id; world.HeldUnderUntil = w.Turn + HeldYears;
    }
}
