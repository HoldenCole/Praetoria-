using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A sword bought (docs/MILITARY.md, "A sword bought"; docs/ALIVE_PLAN.md, item 3; the economic player, round 5: "my only lever was
/// renting a free company and paying tribute ... let a merchant fight with money"). The head of a house at war pays a third house of
/// the Reach to make war on its enemy: the gold goes to that house's treasury, and it is at war with the enemy for the house that paid
/// (<see cref="War.ForAlly"/>, <see cref="War.Paid"/>), as a house in pact would be. It takes the gold when its head thinks
/// <see cref="RegardAt"/> or better of the one who offers it and less than <see cref="FriendOfFoe"/> of the enemy's, it has a third of
/// the enemy's hulls or more, and no truce or pact binds it to the enemy. The price is the house's hulls at <see cref="PerHull"/>, never
/// under <see cref="Least"/>. Its head thinks <see cref="Thanks"/> the better of the payer, and the enemy's head <see cref="Foe"/> the
/// worse. The war is its own from then on: it ends by its own peace, not by yours. Deterministic and RNG-free.
/// </summary>
public static class Subsidy
{
    public const int PerHull = 25, Least = 100, RegardAt = 0, FriendOfFoe = 25, Thanks = 10, Foe = -15;
    public const string Counter = "swords_bought";
    /// <summary>One treasury action: the envoy with the gold.</summary>
    public static readonly IReadOnlyDictionary<string, int> Cost = new Dictionary<string, int> { [Pool.Treasury] = 1 };

    /// <summary>What the house asks to make war: its hulls in commission at <see cref="PerHull"/>, never under <see cref="Least"/>.</summary>
    public static int Price(World w, string houseId) => Math.Max(Least, FleetSystem.StrengthOf(w, houseId) * PerHull);

    /// <summary>The houses of the Reach that could be asked to make war on <paramref name="enemyId"/> for <paramref name="mineId"/>: not
    /// either house, not at war with either, with a living head and a fleet. Most hulls first.</summary>
    public static List<House> Swords(World w, string mineId, string enemyId) =>
        w.Houses.Values.Where(h => h.Id != mineId && h.Id != enemyId && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true }
                                   && !w.AtWar(h.Id, mineId) && !w.AtWar(h.Id, enemyId) && FleetSystem.StrengthOf(w, h.Id) > 0)
                       .OrderByDescending(h => FleetSystem.StrengthOf(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();

    /// <summary>Why the house may not pay <paramref name="allyId"/> to make war on <paramref name="enemyId"/> now, or null.</summary>
    public static string? Refusal(World w, Character? me, string allyId, string enemyId, ActionPools pools)
    {
        var mine = me != null ? w.House(me.HouseId) : null;
        if (me?.Alive != true || mine == null || Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house pays another to make war";
        if (w.House(enemyId) is not { } enemy || World.Outsider(enemyId) || !w.AtWar(mine.Id, enemyId)) return "your house is not at war with that house";
        if (w.House(allyId) is not { } ally || allyId == mine.Id || allyId == enemyId || World.Outsider(allyId) || !PolitySystem.InReach(w, allyId) || Economy.HeadOf(w, ally) is not { Alive: true } head)
            return "there is no such house to pay";
        if (w.AtWar(allyId, mine.Id)) return $"you are at war with {ally.Name}";
        if (w.AtWar(allyId, enemyId)) return $"{ally.Name} is at war with {enemy.Name} already";
        if (FleetSystem.Truce(w, allyId, enemyId) is { } t) return $"a truce binds it to {enemy.Name} to year {t.TruceUntil}";
        if (HousePacts.Between(w, allyId, enemyId) != null) return $"it is in pact with {enemy.Name}";
        int ours = FleetSystem.StrengthOf(w, allyId), theirs = FleetSystem.StrengthOf(w, enemyId);
        if (ours == 0 || ours * HousePacts.JoinMeansShare < theirs) return $"it has {Counted.Hulls(ours)} to {enemy.Name}'s {theirs}: it will not go to war with less than a third of them";
        int regard = Opinion.Of(w, head, me);
        if (regard < RegardAt) return $"{head.Name} thinks {Counted.Signed(regard)} of you: it takes your gold from {Counted.Signed(RegardAt)} or better";
        int friend = Opinion.OfHouse(w, ally, enemy);
        if (friend >= FriendOfFoe) return $"{head.Name} thinks {Counted.Signed(friend)} of {enemy.Name}'s head: it will not make war on a friend";
        int price = Price(w, allyId);
        if (mine.Treasury.Credits < price) return $"it asks {Money.Credits(price)}, and the house has {Money.Held(mine.Treasury)}";
        return pools.Short(Cost);
    }

    /// <summary>What paying would do, said before it is done.</summary>
    public static string Says(World w, House ally, House enemy) =>
        $"{ally.Name} takes {Money.Credits(Price(w, ally.Id))} into its treasury and makes war on {enemy.Name} for you, with {Counted.Hulls(FleetSystem.StrengthOf(w, ally.Id))} to {enemy.Name}'s {FleetSystem.StrengthOf(w, enemy.Id)}. "
        + $"Its head thinks {Thanks} the better of you, and {enemy.Name}'s {-Foe} the worse. {enemy.Name} weighs its hulls with yours when it weighs a peace with you, and the war is its own: it ends by its own peace, not by yours. One treasury action.";

    /// <summary>The gold is paid, and the house is at war with the enemy for the house that paid.</summary>
    public static void Pay(World w, Character me, House ally, House enemy)
    {
        var mine = w.House(me.HouseId)!; int price = Price(w, ally.Id);
        mine.Treasury.Add(Resource.Credits, -price); ally.Treasury.Add(Resource.Credits, price);
        w.Wars.Add(new War { HouseA = ally.Id, HouseB = enemy.Id, Since = w.Turn, ClosedThrough = w.Turn, DeclaredHullsA = FleetSystem.StrengthOf(w, ally.Id), DeclaredHullsB = FleetSystem.StrengthOf(w, enemy.Id),
                             BegunAtTurn = w.Turning, ForAlly = mine.Id, Paid = true, Why = $"the gold of {mine.Name}", DeclaredBy = FleetSystem.HeadIdOf(w, ally.Id) });
        w.WorldCounters[FleetSystem.WarsDeclaredCounter] = w.Counter(FleetSystem.WarsDeclaredCounter) + 1;
        w.WorldCounters[Counter] = w.Counter(Counter) + 1;
        FleetSystem.RefreshWarFlags(w);
        if (Economy.HeadOf(w, ally) is { } head) RegardBook.Move(w, head.Id, me.Id, Thanks, RegardBook.Gift, "", $"You paid {ally.Name} {Money.Credits(price)} to make war on {enemy.Name}, in year {w.Turn}.");
        if (Economy.HeadOf(w, enemy) is { } foe) RegardBook.Move(w, foe.Id, me.Id, Foe, RegardBook.War, "", $"You paid {ally.Name} to make war on {enemy.Name}, in year {w.Turn}.");
        w.Log($"{ally.Name} made war on {enemy.Name}, paid by {mine.Name}.");
        w.Tell("good", $"{ally.Name} takes your {Money.Credits(price)} and makes war on {enemy.Name}, for you, with {Counted.Hulls(FleetSystem.StrengthOf(w, ally.Id))} to its {FleetSystem.StrengthOf(w, enemy.Id)}", "military", ally.Id);
        HousePacts.Attacked(w, ally.Id, enemy.Id);   // the enemy's pact, if it has one, is called against the house that took the gold
    }

    /// <summary>The houses at war with <paramref name="enemyId"/> for <paramref name="mineId"/>, by a pact or for its gold: "House Lyle (by its
    /// pact)", "House Voss (for your gold)".</summary>
    public static List<string> AlliesAgainst(World w, string mineId, string enemyId) =>
        w.Wars.Where(x => x.ForAlly == mineId && x.Involves(enemyId) && !x.Involves(mineId))
              .Select(x => $"{w.House(x.HouseA == enemyId ? x.HouseB : x.HouseA)?.Name ?? "a house"} ({(x.Paid ? "for your gold" : x.Side ? "by its own choice" : "by its pact")})")
              .OrderBy(s => s, StringComparer.Ordinal).ToList();
}
