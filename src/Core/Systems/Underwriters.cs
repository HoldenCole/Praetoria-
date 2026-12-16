using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Insurance on the ventures (docs/ALIVE_PLAN.md, item 3: "a house without a fleet fights with money: convoys and insurance"; the economic
/// player, round 5: "let a merchant fight with money"). The head of a house insures every venture it holds outright (not those of a
/// company, which the company carries), each at what it is worth now, for <see cref="Years"/> years. The underwriters of the Exchange ask
/// <see cref="PeacePct"/> in the hundred of the sum insured a year, or <see cref="WarPct"/> while the house is at war, all of it paid when
/// the policy is written; they write none while a world where its ventures work is under siege. When a venture on the policy is sacked
/// as its world falls (<see cref="VentureSystem.Sack"/>), the underwriters pay its sum at once, and the bill against the taker is theirs:
/// the house lays none for it before the peace. A venture founded or bought after the policy was written is not on it. The underwriters
/// are no house: what they take and pay is the Exchange's. Deterministic and RNG-free.
/// </summary>
public static class Underwriters
{
    public const int Years = 3, PeacePct = 2, WarPct = 8;
    public const string PaidCounter = "insurance_paid", PremiumsCounter = "insurance_premiums", PoliciesCounter = "insurance_policies", PaidFlag = "insurance_paid_you";
    /// <summary>One treasury action: the house's factor at the underwriters' table.</summary>
    public static readonly IReadOnlyDictionary<string, int> Cost = new Dictionary<string, int> { [Pool.Treasury] = 1 };

    public static string UntilKey(string houseId) => "insured_until:" + houseId;
    public static string CoverKey(string houseId, string businessId) => $"insured:{houseId}:{businessId}";

    /// <summary>The last year the house's policy covers, or 0.</summary>
    public static int Until(World w, string houseId) => w.Counter(UntilKey(houseId));
    public static bool Insured(World w, string houseId) => w.WorldCounters.TryGetValue(UntilKey(houseId), out int until) && until >= w.Turn;
    /// <summary>What a venture is insured for under the house's policy now, or 0.</summary>
    public static int Cover(World w, Business b) => Insured(w, b.OwnerId) ? w.Counter(CoverKey(b.OwnerId, b.Id)) : 0;

    /// <summary>The ventures a policy would cover: those the house holds outright, as the storming of a world sacks them.</summary>
    public static List<Business> Coverable(World w, string houseId) =>
        w.Businesses.Values.Where(b => b.OwnerId == houseId && b.CompanyId.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
    /// <summary>The sum a policy written now would insure: what each venture is worth now, in the books' hundreds.</summary>
    public static int Sum(World w, Economy eco, string houseId) => Coverable(w, houseId).Sum(b => Math.Max(1, eco.VentureWorth(w, b)));
    /// <summary>The premium a year, in the hundred: dearer while the house is at war.</summary>
    public static int Rate(World w, string houseId) => FleetSystem.AtWarAny(w, houseId) ? WarPct : PeacePct;
    /// <summary>The whole premium, paid when the policy is written.</summary>
    public static int Premium(World w, Economy eco, string houseId) => Math.Max(1, (int)Math.Ceiling(Sum(w, eco, houseId) * Rate(w, houseId) * Years / 100.0 - 1e-9));

    /// <summary>Said after a warning that war is near, where the house holds ventures and no policy covers them: while it is at peace the
    /// premium is the peace rate. "" otherwise.</summary>
    public static string Before(World w, string houseId) =>
        houseId.Length > 0 && !Insured(w, houseId) && !FleetSystem.AtWarAny(w, houseId) && Coverable(w, houseId).Count is > 0 and var n
            ? $". Your {(n == 1 ? "venture is" : "ventures are")} not insured: the underwriters ask {PeacePct} in the hundred a year at peace and {WarPct} at war (the House window, To spend on)"
            : "";

    /// <summary>Why the house may not insure its ventures now, or null.</summary>
    public static string? Refusal(World w, Character? me, Economy? eco, ActionPools pools)
    {
        var mine = me != null ? w.House(me.HouseId) : null;
        if (me?.Alive != true || mine == null || Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house insures its ventures";
        if (eco == null) return "the underwriters cannot price it";
        if (Insured(w, mine.Id)) return $"the ventures are insured through year {Until(w, mine.Id)}";
        var list = Coverable(w, mine.Id);
        if (list.Count == 0) return "the house holds no venture of its own to insure";
        foreach (var sys in list.Select(b => b.SystemId).Distinct().OrderBy(s => s, StringComparer.Ordinal))
            if (w.Sieges.Values.FirstOrDefault(x => w.Holding(x.HoldingId)?.SystemId == sys) is { } siege && w.Holding(siege.HoldingId) is { } held)
                return $"{held.Name} is under siege: the underwriters write no policy on a house already under the guns";
        int premium = Premium(w, eco, mine.Id);
        if (mine.Treasury.Credits < premium) return $"the premium is {Money.Credits(premium)}, and the house has {Money.Held(mine.Treasury)}";
        return pools.Short(Cost);
    }

    /// <summary>What insuring would do, said before it is done.</summary>
    public static string Says(World w, Economy eco, House mine)
    {
        int n = Coverable(w, mine.Id).Count, sum = Sum(w, eco, mine.Id), rate = Rate(w, mine.Id), premium = Premium(w, eco, mine.Id);
        return $"The underwriters of the Exchange insure the house's {Counted.Of(n, "venture")} for {Counted.Years(Years)}, for {Money.Credits(sum)} in all, "
            + $"what each is worth now. If one is sacked as its world falls, they pay what it is insured for at once, and the bill against the taker is theirs. "
            + $"The premium is {Money.Credits(premium)}, {rate} in the hundred a year{(rate == WarPct ? ", the rate for a house at war" : "")}, paid now. "
            + "A venture founded or bought later is not on the policy. One treasury action.";
    }

    /// <summary>The policy is written: the premium paid, and each venture held outright insured for what it is worth now.</summary>
    public static void Write(World w, Economy eco, Character me)
    {
        var mine = w.House(me.HouseId)!; int premium = Premium(w, eco, mine.Id);
        mine.Treasury.Add(Resource.Credits, -premium);
        string prefix = $"insured:{mine.Id}:";
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(key);
        foreach (var b in Coverable(w, mine.Id)) w.WorldCounters[CoverKey(mine.Id, b.Id)] = Math.Max(1, eco.VentureWorth(w, b));
        int until = w.Turn + Years - 1; w.WorldCounters[UntilKey(mine.Id)] = until;
        w.WorldCounters[PremiumsCounter] = w.Counter(PremiumsCounter) + premium;
        w.WorldCounters[PoliciesCounter] = w.Counter(PoliciesCounter) + 1;
        w.Log($"{mine.Name} insures its ventures with the underwriters of the Exchange, through year {until}.");
    }

    /// <summary>A venture is sacked: what the underwriters pay its house under the policy, or 0. Called by <see cref="VentureSystem.Sack"/>
    /// before the venture is gone; where it pays, the bill against the taker is the underwriters', not the house's.</summary>
    public static int Pay(World w, Business b)
    {
        var owner = w.House(b.OwnerId); int sum = Cover(w, b); if (owner == null || sum <= 0) return 0;
        w.WorldCounters.Remove(CoverKey(owner.Id, b.Id));
        owner.Treasury.Add(Resource.Credits, sum);
        w.WorldCounters[PaidCounter] = w.Counter(PaidCounter) + sum;
        Presentation.TurnStages.Note(w, owner, $"The underwriters, for the {b.Name}, sacked", sum);
        if (owner.Id == w.Protagonist?.HouseId) { w.WorldFlags.Add(PaidFlag); w.Log($"The underwriters of the Exchange pay {Money.Credits(sum)} for the {b.Name}, as the policy says."); }
        return sum;
    }
}
