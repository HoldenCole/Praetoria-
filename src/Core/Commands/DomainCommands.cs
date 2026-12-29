using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Commands;

// Domain-economy intents (GDD §17). Like every other command they are cost-gated, deterministic,
// and routed through the executor — the player and (later) NPC stewards share this path. These
// spend a HOUSE TREASURY (accumulating resources), not the per-turn action pools: investment is
// wealth, not bandwidth. The galaxy-scale verbs (move fleet, colonise) grow in a later milestone.

/// <summary>
/// Slot a building into one of an actor's holdings (GDD §17 "boost energy / navy capacity"). Legal
/// only when the holding belongs to the actor's house, has a free slot, the building fits the
/// specialization, it isn't already built, and the house treasury covers the one-time cost.
/// </summary>
public sealed class BuildCommand : ICommand
{
    private readonly string _holdingId;
    private readonly string _buildingId;
    private readonly HoldingCatalog _catalog;
    private readonly Progression.TitleCatalog? _titles;

    public BuildCommand(string actorId, string holdingId, string buildingId, HoldingCatalog catalog, Progression.TitleCatalog? titles = null)
    {
        ActorId = actorId;
        _holdingId = holdingId;
        _buildingId = buildingId;
        _catalog = catalog;
        _titles = titles;
    }

    public string ActorId { get; }
    public string Describe() => $"build {_buildingId} at {_holdingId}";
    public string Said(World w) => $"build the {_catalog.Building(_buildingId)?.Name ?? _buildingId} at {w.Holding(_holdingId)?.Name ?? _holdingId}";

    /// <summary>Why it cannot be built, or null. A building with a build time is begun, not bought: the purse need only meet the first
    /// yearly instalment (docs/ECONOMY_MARKET.md stage B).</summary>
    public string? Refusal(CommandContext ctx) => Refusal(ctx, true);
    /// <summary>The same, without writing out what is lacking when it is only asked whether: the rival stewards ask this of every building on every world, every year.</summary>
    private string? Refusal(CommandContext ctx, bool explain)
    {
        var w = ctx.World; var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        var holding = w.Holding(_holdingId);
        if (holding == null || holding.OwnerId != actor.HouseId) return "not your holding";
        var spec = _catalog.Spec(holding.Specialization); var building = _catalog.Building(_buildingId);
        if (spec == null || building == null) return "no such building";
        if (Systems.SystemWorks.WorldSlotsUsed(w, _catalog, holding) >= Systems.SystemWorks.WorldSlots(w, _catalog, holding)) return holding.IsPlanet ? "no free slot: development, rank and cleared ground open more" : "no free slot";
        if (holding.Buildings.Contains(_buildingId)) return "already built";
        if (Systems.ProjectSystem.Underway(w, actor.HouseId, Project.Building, _buildingId, holding.Id)) return "already being built";
        if (!building.FitsSpecialization(holding.Specialization)) return "does not suit this holding";
        if (building.RequiresDeposit != null && (w.Galaxy?.System(holding.SystemId)?.Deposit(building.RequiresDeposit) ?? 0) == 0) return $"needs {Resource.A(building.RequiresDeposit)} deposit";
        var house = w.House(actor.HouseId); if (house == null) return "no house";
        if (building.MinTitleRank > 0 && (_titles?.RankOf(house.Title) ?? 0) < building.MinTitleRank) return "needs a greater rank";   // megastructures want a seat
        var first = Systems.ProjectSystem.Split(building.Cost, building.BuildTurns).First;
        return house.Treasury.CanAfford(first) ? null : !explain ? "needs more" : $"{house.Treasury.Short(first)}{(building.BuildTurns > 1 ? " to begin" : "")}";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx, false) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var house = w.House(actor.HouseId)!; var holding = w.Holding(_holdingId)!; var building = _catalog.Building(_buildingId)!;
        if (building.BuildTurns <= 0) { house.Treasury.Spend(building.Cost); Raise(w, house, holding, building, actor.Id == w.ProtagonistId); return; }
        Systems.ProjectSystem.Start(w, house.Id, Project.Building, building.Id, holding.Id, $"the {building.Name} at {holding.Name}", building.Cost, building.BuildTurns);
        if (building.Megastructure) w.Log($"{house.Name} began the {building.Name} over {holding.Name}: {Counted.Years(building.BuildTurns)} in the building.");
    }

    /// <summary>The building stands: it is on the holding, and a megastructure is announced.</summary>
    public static void Raise(World w, House house, Holding holding, Data.BuildingDef building, bool byPlayer)
    {
        if (holding.Buildings.Contains(building.Id)) return;
        holding.Buildings.Add(building.Id);
        if (building.Megastructure)
        {
            w.WorldCounters["megastructures"] = w.Counter("megastructures") + 1;
            if (house.Id == w.Protagonist?.HouseId) w.WorldCounters[Presentation.Epilogue.GreatWorksKey] = w.Counter(Presentation.Epilogue.GreatWorksKey) + 1;   // the house's own (round 2, B-22)
            if (byPlayer) w.WorldFlags.Add("megastructure_raised");
            w.Log($"{house.Name} raised the {building.Name} over {holding.Name}, a thing the whole Reach could see.");
        }
    }
}

/// <summary>Convert resources at the Exchange (GDD §17 conversion chains). Needs a market-type building anywhere in
/// the house's domain; rates are data. Spends the house treasury.</summary>
public sealed class ExchangeCommand : ICommand
{
    private readonly ExchangeRate _rate;
    private readonly int _times;
    private readonly HoldingCatalog _catalog;
    public ExchangeCommand(string actorId, ExchangeRate rate, HoldingCatalog catalog, int times = 1) { ActorId = actorId; _rate = rate; _catalog = catalog; _times = Math.Max(1, times); }
    public string ActorId { get; }
    public string Describe() => $"exchange {Money.Of(_rate.Give, _rate.GiveAmount * _times)} {_rate.Give} → {Money.Of(_rate.Get, _rate.GetAmount * _times)} {_rate.Get}";
    /// <summary>What is given and what is had for it, by the names on the screen: a house without a market has half the rate.</summary>
    public string Said(World w) => $"exchange {Money.Of(_rate.Give, _rate.GiveAmount * _times)} {Resource.Label(_rate.Give)} for {Money.Of(_rate.Get, w.Char(ActorId) is { } a ? Received(w, a.HouseId, _rate, _catalog, _times) : _rate.GetAmount * _times)} {Resource.Label(_rate.Get)}";

    public static bool HasExchange(World w, string houseId, HoldingCatalog catalog) =>
        catalog.ExchangeBuildings.Count == 0 || w.HoldingsOf(houseId).Any(h => h.Buildings.Any(b => catalog.ExchangeBuildings.Contains(b)));

    /// <summary>What a house without a market of its own receives: the caravaneers take half (GDD §17 — a market is
    /// worth building, but no house is ever locked out of converting what it has into what it lacks).</summary>
    public static int Received(World w, string houseId, ExchangeRate rate, HoldingCatalog catalog, int times) =>
        HasExchange(w, houseId, catalog) ? rate.GetAmount * times : Math.Max(1, rate.GetAmount * times / 2);

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null || _catalog.Rates.Count == 0) return false;
        return house.Treasury.Get(_rate.Give) >= _rate.GiveAmount * _times;
    }

    public void Execute(CommandContext ctx)
    {
        var house = ctx.World.House(ctx.World.Char(ActorId)!.HouseId)!;
        house.Treasury.Add(_rate.Give, -_rate.GiveAmount * _times);
        house.Treasury.Add(_rate.Get, Received(ctx.World, house.Id, _rate, _catalog, _times));
        house.Treasury.ClampNonCredit();
    }
}

/// <summary>Set the house's tax posture (GDD §17). Free: a decree, not a scheme — but the realm feels it every turn.</summary>
public sealed class SetTaxPolicyCommand : ICommand
{
    private readonly string _policyId;
    private readonly HoldingCatalog _catalog;
    public SetTaxPolicyCommand(string actorId, string policyId, HoldingCatalog catalog) { ActorId = actorId; _policyId = policyId; _catalog = catalog; }
    public string ActorId { get; }
    public string Describe() => $"tax policy → {_policyId}";
    public string Said(World w) => _catalog.Tax(_policyId) is { } t ? $"set The Dues to {t.Name}" : Describe();
    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        return actor?.Alive == true && house != null && _catalog.Tax(_policyId) != null && house.TaxPolicy != _policyId;
    }
    public void Execute(CommandContext ctx)
    {
        var house = ctx.World.House(ctx.World.Char(ActorId)!.HouseId)!;
        house.TaxPolicy = _policyId;
        ctx.World.Log($"{house.Name} decreed the {_catalog.Tax(_policyId)!.Name.ToLowerInvariant()}.");
    }
}


/// <summary>Seat one of your house in the governor's chair of a holding (GDD §13 "a governor of a planet is a bigger deal").
/// Costs 1 Influence; the governor must be a living adult of the owning house who is not already governing it.</summary>
public sealed class AppointGovernorCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 1 };
    private readonly string _holdingId, _governorId;
    public AppointGovernorCommand(string actorId, string holdingId, string governorId) { ActorId = actorId; _holdingId = holdingId; _governorId = governorId; }
    public string ActorId { get; }
    public string Describe() => $"appoint {_governorId} governor of {_holdingId}";
    /// <summary>In words, by name (round 4, the veteran, B2: the fill box's tooltip read "appoint ysolde_castellan governor of oriel_seat").</summary>
    public string Said(World w) => $"name {w.Char(_governorId)?.Name ?? "someone"} governor of {w.Holding(_holdingId)?.Name ?? "a world"}";

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var h = w.Holding(_holdingId); var g = w.Char(_governorId);
        if (actor?.Alive != true || h == null || g?.Alive != true) return "no such person or place";
        if (h.OwnerId != actor.HouseId) return "not your holding";
        if (g.HouseId != actor.HouseId) return "not of your house";
        if (g.Age < Systems.DynastySystem.AgeOfMajority) return "too young";
        if (g.Flags.Contains(Systems.DynastySystem.HiddenFlag)) return "fostered away";
        if (h.GovernorId == g.Id) return "already governs it";
        if (Systems.Deeds.Away(w, g) is { } away) return away;
        return ctx.PoolsOf(ActorId).Short(CostMap);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var h = w.Holding(_holdingId)!; var g = w.Char(_governorId)!;
        var old = w.Char(h.GovernorId);
        if (old != null && old.Id != g.Id && old.Id != w.ProtagonistId) Systems.RegardBook.Move(w, old.Id, ActorId, -10, Systems.RegardBook.Office);   // the displaced resent it
        h.GovernorId = g.Id;
        if (g.Id != ActorId) Systems.RegardBook.Move(w, g.Id, ActorId, 10, Systems.RegardBook.Office);   // the chair is an honour
        w.WorldCounters["appointments"] = w.Counter("appointments") + 1;
        w.Log($"{g.Name} was named governor of {h.Name}{(old != null && old.Id != g.Id ? $", displacing {old.Name}" : "")}.");
    }
}


/// <summary>A landless house petitions for a fief (GAP §4 "a landless house has no way back"): the <b>grantor</b> — the capital's holder
/// if it has two worlds or more, else the greatest landed house at peace with the petitioner — if well disposed, grants its least
/// peopled world. Three influence; the grantor gains legitimacy for the generosity and the petitioner a barony, a governor's chair
/// and a debt of gratitude. In a Reach whose court holds only the capital, the fief comes from a patron, as it did in every feudal age.
/// It is priced as patronage (<see cref="Systems.Patronage"/>; the persona loop, round 2, L-10): the grantor's head thinks the less of the
/// petitioner by the gift's worth, the petitioner's house owes it a favour, and the world is held under it on a province's terms for
/// some years.</summary>
public sealed class PetitionFiefCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 3 };
    private readonly string _grantorId; private readonly HoldingCatalog? _cat;
    /// <summary>The regard a house's head must have for the petitioner before it will grant a world.</summary>
    public const int Need = 10;
    public const int Influence = 3;
    /// <summary>Petition the house the Reach would name (<see cref="Grantor"/>), or (docs/PLAYTHROUGH.md, Medium, P80) one of your choosing.</summary>
    public PetitionFiefCommand(string actorId, string grantorId = "", HoldingCatalog? cat = null) { ActorId = actorId; _grantorId = grantorId; _cat = cat; }
    private House? Chosen(World w, string houseId) => _grantorId.Length == 0 ? Grantor(w, houseId) : Grantors(w, houseId).FirstOrDefault(h => h.Id == _grantorId);
    /// <summary>What the head of a house thinks of a petitioner.</summary>
    public static int RegardOf(World w, House grantor, Character petitioner) => Systems.Opinion.Voice(w, grantor) is { } crown ? Systems.Opinion.Of(w, crown, petitioner) : Need;
    /// <summary>The world a house would part with: its least peopled, never the capital.</summary>
    public static Holding? WouldGrant(World w, House grantor) =>
        w.HoldingsOf(grantor.Id).Where(h => h.IsPlanet && !(w.Galaxy is { Capital.Length: > 0 } g && g.Capital == h.SystemId)).OrderBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    /// <summary>Every house that has a world to spare and could be asked: the one the Reach would name first, then by how many worlds it holds.</summary>
    public static List<House> Grantors(World w, string houseId)
    {
        int Spare(House h) => w.HoldingsOf(h.Id).Count(x => x.IsPlanet);
        string? mine = w.Protagonist?.HouseId is { } pid && pid != houseId ? pid : null; var first = Grantor(w, houseId);
        return w.Houses.Values.Where(h => h.Id != houseId && h.Id != mine && !World.Outsider(h.Id) && h.Bloc != Systems.RegionSystem.FreeholdsBloc && !w.AtWar(houseId, h.Id) && Spare(h) >= 2 && WouldGrant(w, h) != null)
            .OrderByDescending(h => h.Id == first?.Id).ThenByDescending(Spare).ThenByDescending(h => h.Legitimacy).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();
    }
    public string ActorId { get; }
    public string Describe() => "petition for a world to hold";

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (w.HoldingsOf(house.Id).Any(h => h.IsPlanet)) return "you hold land already";
        if (house.Legitimacy < 20) return w.IsImperium ? "no court will hear a house of so little standing" : "the Senate will not entrust a world to a house of so little standing";
        var court = Chosen(w, house.Id);
        if (court == null) return _grantorId.Length == 0 ? "no house has a world to spare" : "that house has no world to spare, or will not hear you";
        int regard = RegardOf(w, court, actor);
        if (regard < Need) return $"{court.Name} does not think well enough of you: {Systems.Economy.HeadOf(w, court)?.Name ?? "its head"} thinks {regard:+0;−0;0} of you, and grants a world at {Need:+0;−0;0} ({Need - regard} short)";
        return ctx.PoolsOf(ActorId).Short(CostMap);
    }

    /// <summary>Who would grant the fief: the court if it holds a world beyond the capital, else the landed house with most worlds (two at
    /// least) that is at peace with the petitioner and is not a free hold. Null when no one can spare a world.</summary>
    public static House? Grantor(World w, string houseId)
    {
        int Spare(House h) => w.HoldingsOf(h.Id).Count(x => x.IsPlanet);
        // The player's worlds are the player's to give: no rival is granted one over the player's head (docs/PLAYTHROUGH.md 1).
        string? mine = w.Protagonist?.HouseId is { } pid && pid != houseId ? pid : null;
        var court = Systems.RegionSystem.CapitalHolder(w);
        if (court != null && court.Id != houseId && court.Id != mine && !w.AtWar(houseId, court.Id) && Spare(court) >= 2) return court;
        return w.Houses.Values.Where(h => h.Id != houseId && h.Id != mine && !World.Outsider(h.Id) && h.Bloc != Systems.RegionSystem.FreeholdsBloc && !w.AtWar(houseId, h.Id) && Spare(h) >= 2)
            .OrderByDescending(Spare).ThenByDescending(h => h.Legitimacy).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var house = w.House(actor.HouseId)!; var court = Chosen(w, house.Id)!;
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var fief = WouldGrant(w, court)!; int worth = Systems.Patronage.Worth(fief, _cat);
        fief.FormerOwnerId = court.Id; fief.OwnerId = house.Id; fief.GovernorId = actor.Id;
        if (Progression.Title.RankOf(house.Title) < Progression.Title.RankOf(Progression.Title.Baron)) house.Title = Progression.Title.Baron;
        Systems.LegitimacyBook.Move(w, house, 3, Systems.LegitimacyBook.Land, "A world granted to the house"); Systems.LegitimacyBook.Move(w, court, 5, Systems.LegitimacyBook.Land, "A world granted to a house that asked for one");
        var crown = Systems.Economy.HeadOf(w, court);
        if (crown != null) Systems.RegardBook.Move(w, actor.Id, crown.Id, 20, Systems.RegardBook.Throne);
        Systems.Patronage.Granted(w, court, house, actor.Id, fief, worth);   // patronage is not free (L-10): regard by the gift's worth, a favour owed, the world held under it
        w.WorldCounters["fiefs_granted"] = w.Counter("fiefs_granted") + 1; if (house.Id == w.Protagonist?.HouseId) w.WorldFlags.Add("fief_granted");
        string style = Progression.Title.StyleOf(house.Title, w.Era); bool patron = court.Id != Systems.RegionSystem.CapitalHolder(w)?.Id;
        w.Log(w.IsImperium
            ? $"{court.Name} granted {fief.Name} to {house.Name} in fief{(patron ? ", as patron" : "")}. {actor.Name} knelt for it, and rose a {style}."
            : $"{court.Name} entrusted {fief.Name} to {house.Name} as a prefecture{(patron ? ", as patron" : "")}. {actor.Name} took the oath for it, and rose a {style}.");
    }
}
