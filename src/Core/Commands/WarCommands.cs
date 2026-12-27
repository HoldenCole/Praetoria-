using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Declare war on another house (GDD §6/§13 Military path). Costs Influence; sours the two heads. The war's goal may be named
/// in the same order, as a casus belli is (docs/QOL_PLAYTEST.md, item 21): a world of the enemy's, which becomes the object of a campaign
/// at once, as <see cref="DeclareCampaignCommand"/> would make it, for the campaign's own price on top of the declaration's. No goal named,
/// the war is declared as it always was, and a campaign can be declared later.</summary>
public sealed class DeclareWarCommand : ICommand
{
    private readonly string _targetHouseId;
    private readonly FleetRules _rules;
    private readonly string _goalSystemId;
    public DeclareWarCommand(string actorId, string targetHouseId, FleetRules rules, string goalSystemId = "") { ActorId = actorId; _targetHouseId = targetHouseId; _rules = rules; _goalSystemId = goalSystemId ?? ""; }

    public string ActorId { get; }
    public string Describe() => _goalSystemId.Length > 0 ? $"declare war on {_targetHouseId} for {_goalSystemId}" : $"declare war on {_targetHouseId}";
    /// <summary>"declare war on House Oriel, for Oriel's Rest at Cinder Gate" (docs/PERSONA_PLAYTEST.md, round 1, A-03).</summary>
    public string Said(World w)
    {
        string them = w.House(_targetHouseId)?.Name ?? _targetHouseId;
        if (_goalSystemId.Length == 0) return $"declare war on {them}";
        var sys = w.Galaxy?.System(_goalSystemId);
        var world = w.Holdings.Values.Where(h => h.SystemId == _goalSystemId && h.IsPlanet).OrderByDescending(h => h.OwnerId == _targetHouseId).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        string goal = world != null && sys != null && world.Name != sys.Name ? $"{world.Name} at {sys.Name}" : sys?.Name ?? world?.Name ?? _goalSystemId;
        return $"declare war on {them}, for {goal}";
    }

    /// <summary>What the declaration costs in influence: the war's price, and the campaign's with it when a goal is named.</summary>
    public static int Cost(FleetRules rules, bool withGoal) => rules.DeclareWarCost + (withGoal ? rules.CampaignCost : 0);

    /// <summary>Why a system cannot be the goal of a war on <paramref name="targetHouseId"/>, or null when it can: it must be a world the
    /// enemy holds, the house must have a fleet to campaign with, and no campaign of the house's may be under way.</summary>
    public static string? GoalRefusal(World w, string houseId, string targetHouseId, string systemId)
    {
        if (w.Galaxy?.System(systemId) == null) return "no such system";
        if (w.PlanetHolder(systemId) != targetHouseId) return $"not a world of {w.House(targetHouseId)?.Name ?? targetHouseId}";
        if (FleetSystem.CampaignTarget(w, houseId) != null) return "a campaign is already under way";
        if (!w.Fleets.Values.Any(f => f.OwnerId == houseId && !f.Office)) return "no fleet to campaign with";
        return null;
    }

    /// <summary>The worlds a war on <paramref name="targetHouseId"/> could name as its goal, nearest the house's seat first.</summary>
    public static IReadOnlyList<string> Goals(World w, string houseId, string targetHouseId)
    {
        if (w.Galaxy == null) return Array.Empty<string>();
        var seat = SeatSystem(w, houseId);
        return w.Galaxy.Systems.Values.Where(s => GoalRefusal(w, houseId, targetHouseId, s.Id) == null)
            .OrderBy(s => seat != null && w.Galaxy.Hops(seat, s.Id) is var d && d >= 0 ? d : int.MaxValue).ThenBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => s.Id).ToList();
    }

    private static string? SeatSystem(World w, string houseId) =>
        w.Holdings.Values.Where(h => h.OwnerId == houseId && h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => h.SystemId).FirstOrDefault();

    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    /// <summary>Why the war cannot be declared, in words, or null (round 1, D-15: the plate said "No influence left this year" whatever the
    /// reason was).</summary>
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId);
        if (actor?.Alive != true) return "no one to give the order";
        if (actor.HouseId == _targetHouseId) return "it is your own house";
        if (w.House(_targetHouseId) == null || World.Outsider(_targetHouseId)) return "it is not a house of the Reach: war with a nation is the Senate's to vote, or your own on Military, Beyond";   // war with a nation is the Senate's to vote
        if (w.AtWar(actor.HouseId, _targetHouseId)) return $"you are at war with {w.House(_targetHouseId)?.Name ?? _targetHouseId} already";
        if (Systems.PolitySystem.TreatyBetween(w, actor.HouseId, _targetHouseId) != null) return "a treaty stands between your houses";   // a treaty stands (docs/BREAKAWAY.md)
        if (Systems.HousePacts.Between(w, actor.HouseId, _targetHouseId) is { } pact) return $"a pact stands between your houses, to year {pact.Until}";   // pacts between houses (round 2, E-11)
        // a truce binds another house to its year, whatever it thinks of the other; only blood shed since the peace frees it (round 4, W12).
        // The player may break one, and is told the price first (FleetSystem.TruceCostSays).
        if (actor.HouseId != w.Protagonist?.HouseId && Systems.FleetSystem.TruceBinds(w, actor.HouseId, _targetHouseId)) return $"a truce binds the two houses until year {Systems.FleetSystem.Truce(w, actor.HouseId, _targetHouseId)!.TruceUntil}";
        if (actor.Id != w.ProtagonistId && _targetHouseId == w.Protagonist?.HouseId && Systems.HousePacts.MarriageBar(w, actor.HouseId) is { } bound) return Systems.HousePacts.BarSays(w, bound);   // a marriage that binds (E-11)
        if (_targetHouseId == w.Protagonist?.HouseId && Systems.DuelCalls.OathUntil(w, actor.HouseId) is > 0 and var oath) return $"its head swore an oath, blade in hand, to keep the peace until year {oath}";   // a war that was settled between two people (DuelCalls)
        if (_goalSystemId.Length > 0 && GoalRefusal(w, actor.HouseId, _targetHouseId, _goalSystemId) is { } why) return why;
        int cost = Cost(_rules, _goalSystemId.Length > 0);
        if (!ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = cost })) return $"it costs {cost} influence, and you have {ctx.PoolsOf(ActorId).Get(Pool.Influence)} left this year";
        return null;
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = _rules.DeclareWarCost });
        new FleetSystem(_rules).DeclareWar(w, actor.HouseId, _targetHouseId, ActorId);
        foreach (var head in w.LivingCharacters().Where(c => c.HouseId == _targetHouseId))
            Systems.RegardBook.Move(w, head.Id, ActorId, -30, Systems.RegardBook.War);
        Systems.HousePacts.Attacked(w, actor.HouseId, _targetHouseId);   // the house in pact with the one attacked is asked to join (E-11)
        if (_goalSystemId.Length > 0)
        {
            ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = _rules.CampaignCost });
            DeclareCampaignCommand.Begin(w, actor.HouseId, _goalSystemId, _rules);
        }
    }
}

/// <summary>Sue for peace. Costs Influence. Toward an NPC house: refused while it smells victory (its hulls far
/// outnumber yours), otherwise peace at once. Toward the player's house: never auto-resolved — the actor's head is
/// flagged <c>suing_for_peace</c> and the player answers through the envoy event (GDD §15: decisions are scenes).</summary>
public sealed class SueForPeaceCommand : ICommand
{
    private readonly string _targetHouseId, _kind, _holdingId;
    private readonly FleetRules _rules;
    /// <summary>With no <paramref name="kind"/> the peace is the customary one (tribute by the score, a world at a rout), which is what
    /// the other houses ask of each other. With one (<see cref="HousePeace"/>) it is the term named: nothing, tribute, or a world.</summary>
    public SueForPeaceCommand(string actorId, string targetHouseId, FleetRules rules, string kind = "", string holdingId = "") { ActorId = actorId; _targetHouseId = targetHouseId; _rules = rules; _kind = kind; _holdingId = holdingId; }
    private HousePeace.Term? Term(World w, string house) => HousePeace.Terms(w, new FleetSystem(_rules), _rules, house, _targetHouseId).FirstOrDefault(t => t.Kind == _kind && t.HoldingId == _holdingId);

    public string ActorId { get; }
    public string Describe() => $"sue for peace with {_targetHouseId}";
    public string Said(World w) => $"sue {w.House(_targetHouseId)?.Name ?? _targetHouseId} for peace";

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId);
        if (actor?.Alive != true || !w.AtWar(actor.HouseId, _targetHouseId)) return false;
        bool toPlayer = _targetHouseId == w.Protagonist?.HouseId;
        if (toPlayer && actor.Flags.Contains(FleetSystem.SuingForPeaceFlag)) return false;       // offer already on the table
        if (!toPlayer && _kind.Length > 0) { if (Term(w, actor.HouseId) is not { Accepted: true }) return false; }
        else if (!toPlayer && !new FleetSystem(_rules).WouldAcceptPeace(w, _targetHouseId, actor.HouseId)) return false;
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = _rules.PeaceCost });
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = _rules.PeaceCost });
        if (_targetHouseId == w.Protagonist?.HouseId)
        {
            actor.Flags.Add(FleetSystem.SuingForPeaceFlag);                                        // the player decides
            w.Log($"{actor.Name} of {w.House(actor.HouseId)?.Name ?? actor.HouseId} sued for peace.");
            return;
        }
        var fleets = new FleetSystem(_rules);
        if (_kind.Length > 0)
        {
            int lead = w.Wars.FirstOrDefault(x => x.Between(actor.HouseId, _targetHouseId))?.Lead(actor.HouseId) ?? 0;
            HousePeace.Conclude(w, fleets, _rules, actor.HouseId, _targetHouseId, _kind, _holdingId);
            // the house that paid for the peace, a world or a tribute, thinks the worse of the one who took it, not the better (the
            // playtest of 2026-12, C15: Ashgrove's head +10 toward the house that had taken its last world and its tribute)
            bool theyPaid = (_kind == HousePeace.Cede && w.Holding(_holdingId)?.OwnerId == actor.HouseId) || (_kind == HousePeace.Tribute && lead > 0);
            foreach (var head in w.LivingCharacters().Where(c => c.HouseId == _targetHouseId))
                Systems.RegardBook.Move(w, head.Id, ActorId, theyPaid ? -10 : 10, Systems.RegardBook.Peace);
            return;
        }
        int tribute = fleets.Tribute(w, actor.HouseId, _targetHouseId);          // the side behind on score pays
        if (tribute > 0)
        {
            w.House(actor.HouseId)!.Treasury.Add(Resource.Credits, -tribute);
            w.House(_targetHouseId)!.Treasury.Add(Resource.Credits, tribute);
            w.Log($"{w.House(actor.HouseId)?.Name} paid {Money.Credits(tribute)} in tribute.");
            if (w.Wars.FirstOrDefault(x => x.Between(actor.HouseId, _targetHouseId)) is { } paid) { paid.Terms = HousePeace.Tribute; paid.TermsBy = _targetHouseId; }
        }
        fleets.MakePeace(w, actor.HouseId, _targetHouseId);
        foreach (var head in w.LivingCharacters().Where(c => c.HouseId == _targetHouseId))
            Systems.RegardBook.Move(w, head.Id, ActorId, 10, Systems.RegardBook.Peace);
    }
}


/// <summary>A house ahead in a weary war with the player's sends its terms (docs/MILITARY.md, "A decided war ends"): its head is flagged
/// <c>offering_terms</c>, and the player answers through the victor's envoy (the_victors_terms): pay the tribute the score asks, give
/// up a world, or fight on. While the terms stand, the player can also take them from the Military window. Only toward the player's
/// house, and only in a war past the weariness threshold that the actor's house leads; nothing is spent.</summary>
public sealed class OfferTermsCommand : ICommand
{
    private readonly string _targetHouseId;
    private readonly FleetRules _rules;
    public OfferTermsCommand(string actorId, string targetHouseId, FleetRules rules) { ActorId = actorId; _targetHouseId = targetHouseId; _rules = rules; }

    public string ActorId { get; }
    public string Describe() => $"offer terms to {_targetHouseId}";
    public string Said(World w) => $"offer {w.House(_targetHouseId)?.Name ?? _targetHouseId} terms";

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId);
        if (actor?.Alive != true || _targetHouseId != w.Protagonist?.HouseId) return false;
        var war = w.Wars.FirstOrDefault(x => x.Between(actor.HouseId, _targetHouseId));
        if (war == null || war.Lead(actor.HouseId) <= 0 || ThroneSystem.ForTheThrone(w, actor.HouseId, _targetHouseId)) return false;
        if (w.LivingCharacters().Any(c => c.HouseId == actor.HouseId && (c.Flags.Contains(FleetSystem.OfferingTermsFlag) || c.Flags.Contains(FleetSystem.SuingForPeaceFlag)))) return false;   // an envoy is already out
        return new FleetSystem(_rules).Weary(w, war);
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        var actor = w.Char(ActorId)!;
        actor.Flags.Add(FleetSystem.OfferingTermsFlag);
        w.Log($"{actor.Name} of {w.House(actor.HouseId)?.Name ?? actor.HouseId} sent {w.House(_targetHouseId)?.Name ?? _targetHouseId} the terms of a peace.");
    }
}

/// <summary>Buy a free hold back (GAP §6 "free holds are orphans"): a world that broke away from your house swears to it again for
/// a price that rises with its people and its leader's grudge. The free hold's leader comes in as the world's governor; a free
/// house left with nothing is folded away, its militia with it. The other way back is war.</summary>
public sealed class ReclaimFreeholdCommand : ICommand
{
    private readonly string _holdingId;
    public ReclaimFreeholdCommand(string actorId, string holdingId) { ActorId = actorId; _holdingId = holdingId; }
    public string ActorId { get; }
    public string Describe() => $"reclaim {_holdingId}";

    public static int Price(World w, Holding h, string actorHouse)
    {
        var leader = Systems.Economy.HeadOf(w, w.House(h.OwnerId)!); var ours = w.House(actorHouse) is { } ah ? Systems.Economy.HeadOf(w, ah) : null;
        int grudge = leader != null && ours != null ? Math.Max(0, -(w.GetRelationship(leader.Id, ours.Id)?.Disposition ?? 0)) : 0;
        return 15 + h.Population / 2 + grudge / 2;
    }

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var h = w.Holding(_holdingId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || h == null || house == null) return "no such world";
        var free = w.House(h.OwnerId);
        if (free == null || free.Bloc != Systems.RegionSystem.FreeholdsBloc) return "not a free hold";
        if (h.FormerOwnerId != house.Id) return "it was never yours";
        if (w.AtWar(house.Id, free.Id)) return "not while you make war on them";
        if (h.InRebellion) return "it is in revolt";
        if (h.Unrest >= 70) return "its people would not have you back";
        return house.Treasury.Credits >= Price(w, h, house.Id) ? null : $"needs {Money.Credits(Price(w, h, house.Id))}";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var house = w.House(actor.HouseId)!; var h = w.Holding(_holdingId)!; var free = w.House(h.OwnerId)!;
        int price = Price(w, h, house.Id); house.Treasury.Credits -= price;
        var leader = Systems.Economy.HeadOf(w, free);
        h.OwnerId = house.Id; h.FormerOwnerId = free.Id; h.Unrest = Math.Min(100, h.Unrest + 10); h.Prosperity = Math.Min(100, h.Prosperity + 5);
        bool folded = !w.HoldingsOf(free.Id).Any();
        if (leader != null)
        {
            if (folded) { free.Members.Remove(leader.Id); leader.HouseId = house.Id; house.Members.Add(leader.Id); h.GovernorId = leader.Id; Systems.RegardBook.Move(w, leader.Id, actor.Id, 40, Systems.RegardBook.Breakaway); }
            else h.GovernorId = actor.Id;
        }
        if (folded)
        {
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == free.Id)) { f.OwnerId = house.Id; f.Name = f.Name.Replace("Militia", "Levy"); }
            foreach (var b in w.Businesses.Values.Where(b => b.OwnerId == free.Id)) b.OwnerId = house.Id;
            house.Treasury.Add(free.Treasury);
            foreach (var c in w.Characters.Values.Where(c => c.HouseId == free.Id)) { c.HouseId = house.Id; house.Members.Add(c.Id); }
            WarLedger.Strike(w, x => x.Involves(free.Id), "the free hold swore again to the house it had left"); w.Houses.Remove(free.Id);
        }
        LegitimacyBook.Move(w, house, 2, LegitimacyBook.Land, "A lost world bought back"); w.WorldCounters["reclaimed"] = w.Counter("reclaimed") + 1;
        w.Log($"{house.Name} bought {h.Name} back for {Money.Credits(price)}; {(leader != null ? leader.Name + (folded ? " kept the governor's chair under the old banner" : " took the coin and kept the rest") : "the free hold")} swore again.");
        Systems.FleetSystem.RefreshWarFlags(w);
    }
}

/// <summary>Pay a third house of the Reach to make war on the house's enemy (docs/MILITARY.md, "A sword bought"; Systems.Subsidy): its
/// price in credits, and one treasury action.</summary>
public sealed class BuySwordCommand : ICommand
{
    private readonly string _allyId, _enemyId;
    public BuySwordCommand(string actorId, string allyId, string enemyId) { ActorId = actorId; _allyId = allyId; _enemyId = enemyId; }
    public string ActorId { get; }
    public string Describe() => $"pay {_allyId} to make war on {_enemyId}";
    public string Said(World w) => $"pay {w.House(_allyId)?.Name ?? "the house"} to make war on {w.House(_enemyId)?.Name ?? "the enemy"}";
    public string? Refusal(CommandContext ctx) => Subsidy.Refusal(ctx.World, ctx.World.Char(ActorId), _allyId, _enemyId, ctx.PoolsOf(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(Subsidy.Cost);
        Subsidy.Pay(w, w.Char(ActorId)!, w.House(_allyId)!, w.House(_enemyId)!);
    }
}
