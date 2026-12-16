namespace Praetoria.Core.State;

/// <summary>
/// Canonical resource keys — the five resources of the domain economy (GDD §17). These are
/// deliberately distinct from the per-turn action <see cref="Pool"/>s (§9): pools are spend-down
/// budgets that refill every turn, whereas resources are <em>accumulating wealth</em> banked in a
/// house <see cref="House.Treasury"/>. Note "influence" lives in both worlds — the pool is this
/// turn's political bandwidth; the resource is banked political capital (titles, standing). They
/// never share a container, so the string overlap is harmless.
/// </summary>
public static class Resource
{
    public const string Credits = "credits";     // liquid wealth — upkeep drain; "the one you run out of" (§17)
    public const string Materials = "materials"; // alloys — buildings, ships, fortifications
    public const string Manpower = "manpower";   // population — crews, garrisons; carries unrest
    public const string Influence = "influence"; // political capital — climbs, claims, marriages
    public const string Exotics = "exotics";     // strategic spice — megastructures, Crisis countermeasures
    // The strategic three (GDD §17 "not every world has everything"): dug or skimmed only where the galaxy put them.
    public const string Helium3 = "helium3";         // fusion fuel — fleets burn it; a dry house rides at anchor
    public const string RareEarths = "rare_earths";  // sensors, drives, electronics — the heavy hulls and the clever buildings
    public const string Isotopes = "isotopes";       // weapons-grade — warheads, bastion guns, battleships; never on the open market

    /// <summary>Single credits (docs/MONEY.md): not one of <see cref="All"/>. A scene may pay or take them with adjustResource.</summary>
    public const string Coin = "coin";

    public static readonly string[] All = { Credits, Materials, Manpower, Influence, Exotics, Helium3, RareEarths, Isotopes };
    /// <summary>The resources that come only from deposits.</summary>
    public static readonly string[] Strategic = { Helium3, RareEarths, Isotopes };
    public static bool IsStrategic(string r) => r == Helium3 || r == RareEarths || r == Isotopes;

    /// <summary>How the game writes the resource's name in prose.</summary>
    /// <summary>What a good is called on a screen. The house's store of political capital is "clout": it is not the influence of the
    /// year, which is a pool of actions, and five players took the two for one (docs/PLAYTHROUGH.md, "Two things called influence").</summary>
    /// <summary>A good with its article, for a sentence: "an isotopes deposit", "a helium-3 deposit".</summary>
    public static string A(string r) { string l = Label(r); return ("aeiou".Contains(char.ToLowerInvariant(l[0])) ? "an " : "a ") + l; }
    public static string Label(string r) => r switch { Helium3 => "helium-3", RareEarths => "rare earths", Isotopes => "isotopes", Influence => "clout", _ => r };
    /// <summary>The label after a count of the good: "+1 exotic", "+2 exotics" (the Imperial Court playthrough: "+1 exotics"). Credits are
    /// counted in hundreds, so their label stays as it is.</summary>
    public static string Label(string r, int n) => r != Credits && Math.Abs(n) == 1 && Label(r) is var one && one.EndsWith('s') ? one[..^1] : Label(r);
}

/// <summary>
/// A bundle of the five resources (GDD §17). Used both as a held balance (a house treasury) and as
/// a delta (a per-turn yield, an upkeep bill, a building cost). Plain data, serialised with the
/// World. Mirrors <see cref="ActionPools"/> in shape so the two economies read the same way, but
/// these accumulate. Credits may go negative — insolvency is a deliberate tension lever (§17 "the
/// one you run out of"); the other four are clamped at zero by the systems that mutate them.
/// </summary>
public sealed class Resources
{
    /// <summary>Hundreds of credits: the unit a house's books are kept in, and the one every rule reckons with (docs/MONEY.md).</summary>
    public int Credits { get; set; }
    /// <summary>Single credits below a hundred (docs/MONEY.md): what a servant's wage is paid in. Not one of <see cref="Resource.All"/>,
    /// so no rule that walks the resources sees it. Changed only through <see cref="AddCoin"/>, which keeps it from 0 to 99.</summary>
    public int Coin { get; set; }
    /// <summary>All the credits held, to the single credit.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public long Total => (long)Credits * Money.PerUnit + Coin;
    /// <summary>Pay out or take in single credits. A hundred is broken when the coin runs out, and made when it fills.</summary>
    public void AddCoin(int credits)
    {
        long total = Total + credits; int units = (int)Math.Floor(total / (double)Money.PerUnit);
        Credits = units; Coin = (int)(total - (long)units * Money.PerUnit);
    }
    public int Materials { get; set; }
    public int Manpower { get; set; }
    public int Influence { get; set; }
    public int Exotics { get; set; }
    public int Helium3 { get; set; }
    public int RareEarths { get; set; }
    public int Isotopes { get; set; }

    public int Get(string r) => r switch
    {
        Resource.Credits => Credits,
        Resource.Materials => Materials,
        Resource.Manpower => Manpower,
        Resource.Influence => Influence,
        Resource.Exotics => Exotics,
        Resource.Helium3 => Helium3,
        Resource.RareEarths => RareEarths,
        Resource.Isotopes => Isotopes,
        _ => 0
    };

    public void Set(string r, int value)
    {
        switch (r)
        {
            case Resource.Credits: Credits = value; break;
            case Resource.Materials: Materials = value; break;
            case Resource.Manpower: Manpower = value; break;
            case Resource.Influence: Influence = value; break;
            case Resource.Exotics: Exotics = value; break;
            case Resource.Helium3: Helium3 = value; break;
            case Resource.RareEarths: RareEarths = value; break;
            case Resource.Isotopes: Isotopes = value; break;
        }
    }

    public void Add(string r, int delta) => Set(r, Get(r) + delta);

    /// <summary>Field-wise add another bundle into this one (apply a yield, pay a negated upkeep).</summary>
    public void Add(Resources delta)
    {
        foreach (var r in Resource.All) Add(r, delta.Get(r));
    }

    public bool CanAfford(IReadOnlyDictionary<string, int> cost)
    {
        foreach (var kv in cost)
            if (Get(kv.Key) < kv.Value) return false;
        return true;
    }

    /// <summary>True if this balance covers a cost bundle (every resource ≥ the cost).</summary>
    /// <summary>What is short of a cost, and only that: "3 materials and 2 credits short" (docs/PLAYTHROUGH.md, "Refusals that say the
    /// wrong thing": a refusal used to quote the whole price, leaving the player to work out which part was missing).</summary>
    public string Short(Resources cost)
    {
        var lacks = Resource.All.Where(r => Get(r) < cost.Get(r)).Select(r => $"{Money.Of(r, cost.Get(r) - Get(r))} {Resource.Label(r)}").ToList();
        return lacks.Count == 0 ? "" : string.Join(" and ", lacks) + " short";
    }
    public bool CanAfford(Resources cost)
    {
        foreach (var r in Resource.All)
            if (Get(r) < cost.Get(r)) return false;
        return true;
    }

    public void Spend(IReadOnlyDictionary<string, int> cost)
    {
        foreach (var kv in cost) Add(kv.Key, -kv.Value);
    }

    public void Spend(Resources cost)
    {
        foreach (var r in Resource.All) Add(r, -cost.Get(r));
    }

    /// <summary>Clamp every resource at zero <em>except</em> Credits, which may stay negative so
    /// insolvency can drive its own consequences (GDD §17).</summary>
    public void ClampNonCredit()
    {
        if (Materials < 0) Materials = 0;
        if (Manpower < 0) Manpower = 0;
        if (Influence < 0) Influence = 0;
        if (Exotics < 0) Exotics = 0;
        if (Helium3 < 0) Helium3 = 0;
        if (RareEarths < 0) RareEarths = 0;
        if (Isotopes < 0) Isotopes = 0;
    }

    public bool IsEmpty()
    {
        foreach (var r in Resource.All) if (Get(r) != 0) return false;
        return true;
    }

    public Resources Clone() => new()
    {
        Credits = Credits, Coin = Coin, Materials = Materials, Manpower = Manpower,
        Influence = Influence, Exotics = Exotics, Helium3 = Helium3, RareEarths = RareEarths, Isotopes = Isotopes
    };
}
