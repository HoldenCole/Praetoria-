using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

/// <summary>Move a motion before the Senate (GDD §6.1). A baron or better, or a Judge head, for the kind's influence; one open motion
/// a house; the docket holds two. The vote is at the end of the next turn.</summary>
public sealed class ProposeMotionCommand : ICommand
{
    private readonly string _kind, _targetId, _officeId, _lawId, _optionId; private readonly SenateSystem _senate;
    public ProposeMotionCommand(string actorId, string kind, string targetId, SenateSystem senate, string officeId = "", string lawId = "", string optionId = "")
    { ActorId = actorId; _kind = kind; _targetId = targetId; _senate = senate; _officeId = officeId; _lawId = lawId; _optionId = optionId; }
    public string ActorId { get; }
    public string Describe() => $"move {_kind}{(_targetId.Length > 0 ? " on " + _targetId : "")}{(_officeId.Length > 0 ? " for the " + _officeId : "")}{(_lawId.Length > 0 ? $" that {_lawId} be {_optionId}" : "")} before the Senate";
    /// <summary>The motion by its title, and what it is about by name: "move the Rescue of the Exchange before the Senate", "move an Act
    /// that the tolls of the Reach be heavy tolls" (docs/PERSONA_PLAYTEST.md, round 1, A-03: "move rescue before the Senate").</summary>
    public string Said(World w)
    {
        if (_lawId.Length > 0 && _senate.Policies.Law(_lawId) is { } law)
            return $"move an Act that {Counted.Lower(law.Name)} be {(law.Option(_optionId) is { } op ? Counted.Lower(op.Name) : _optionId.Replace('_', ' '))}";
        var def = _senate.Motions.Def(_kind); string name = def != null ? Counted.The(def.Name) : "a motion of " + _kind.Replace('_', ' ');
        string on = _targetId.Length == 0 ? "" : " on " + (w.House(_targetId)?.Name ?? w.Galaxy?.Region(_targetId)?.Name ?? _targetId);
        string office = _officeId.Length == 0 ? "" : " for the " + (_senate.Offices.Def(_officeId)?.Name ?? _officeId.Replace('_', ' '));
        return $"move {name}{on}{office} before the Senate";
    }

    /// <summary>What bars the house from moving any motion at all, whatever it is about: rule by decree, a motion of its own already
    /// before the Senate, or a full docket. The chamber locks its Move plates on it before a motion is written (persona playtest E9).</summary>
    public static string? Barred(World w, House house, OfficeCatalog offices) => Barred(w, house, null, offices);
    public static string? Barred(World w, House house, SenateSystem? senate = null, OfficeCatalog? offices = null)
    {
        offices ??= senate?.Offices;
        // the house asked: the player's own is "your house"; another (a motion asked of it, AskAbove: "House Aurelian cannot move it: ...")
        // is "it", never "your house" (the persona playtest, round 3)
        string who = w.Protagonist?.HouseId == house.Id ? "your house" : "it";
        if (EdictSystem.Cowed(w, house.Id) is { } cowed) return cowed;   // rule by decree (docs/EDICTS.md)
        if (SenateSystem.Censured(w, house.Id)) return $"{who} is under the Senate's censure until year {SenateSystem.CensuredUntil(w, house.Id)}, and moves no motion until then";   // C-18
        if (offices != null && ConsulSystem.FromChair(w, offices, house.Id)) return null;   // the consul's own motion, once a year: no place on the docket (D-01)
        // the motion named, and the year it is voted; a full docket said with the year its first place opens (persona playtest, round 2, C-08; round 3)
        if (w.Motions.FirstOrDefault(m => m.Open && m.ProposerHouseId == house.Id && !m.Consular) is { } own)
            return $"{who} has a motion before the Senate already{(senate?.Motions.Def(own.Kind) is { } od ? ": " + Counted.Lower(Counted.The(od.Name)) + (senate.TargetName(w, own) is { Length: > 0 } on ? " on " + on : "") : "")}, voted at the end of {(own.ProposedTurn < w.Turn ? "this year" : $"year {own.ProposedTurn + 1}")}";
        return SenateSystem.Places(w) >= SenateSystem.DocketSize ? SenateSystem.FullSays(w) : null;
    }

    /// <summary>What is still to be chosen before the motion can be moved at all, or null: the house, the region, the nation or the edict it
    /// names, the office, the law and its setting. Said before any fault of the house's, so that a form half filled is not refused as if it
    /// named "no such house" (persona playtest, round 1, C-10).</summary>
    public static string? Unchosen(MotionDef? def, string targetId, string officeId = "", string lawId = "", string optionId = "")
    {
        if (def == null) return null;
        if (def.Law) return lawId.Length == 0 ? "choose the law first" : optionId.Length == 0 ? "choose what the law should be first" : null;
        if (targetId.Length == 0 && def.Target is "house" or "region" or "nation" or "edict") return def.Target switch { "house" => "choose the house it names first", "region" => "choose the region first", "nation" => "choose the nation first", _ => "choose the edict first" };
        return def.Office && officeId.Length == 0 ? "choose the office first" : null;
    }

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        var def = _senate.Motions.Def(_kind); if (def == null) return "no such motion";
        if (_kind == "petition") return "only an estate brings a petition";
        if (def.Rank) return "a rank is asked for by petition, from the ladder of titles";
        if (def.Law && SenateActs.Dormant(w, _lawId) is { } dormant) return dormant;   // a law on elections, where none is held (round 2, F-02)
        if ((def.Interest != ChargeSystem.HomeKind || _targetId != house.Id) && ChargeSystem.HeadAbroadSays(w, house, ActorId) is { } abroad) return abroad;   // only its own exile's return
        if (SenateSystem.CensureBars(w, house.Id) is { } censured) return censured;   // whatever the motion, and before the door is asked (round 3)
        if (!_senate.HasVoice(w, house.Id) && !TriumphSystem.MayMove(w, actor, def) && !(def.Interest == ChargeSystem.HomeKind && ChargeSystem.MayMoveHome(w, _senate, house, _targetId))) return TriumphSystem.NoVoice(w, actor, def) ?? (w.IsImperium ? SenateSystem.ThroneHears(w) : "the house has its votes but no voice in the Senate: it may not move a motion");
        if (SenateSystem.ThroneBars(w, _kind) is { } throne) return throne;   // for a house the Senate hears: under a throne it advises; it does not grant powers, offices or honours (round 2, F-10)
        if (Barred(w, house, _senate) is { } barred) return barred;
        if (Unchosen(def, _targetId, _officeId, _lawId, _optionId) is { } choose) return choose;   // a form half filled is not "no such house" (C-10)
        string staleOn = def.Law ? _lawId + ":" + _optionId : def.Target == "none" ? "" : def.Office ? _targetId + ":" + _officeId : _targetId;
        if (SenateSystem.Stale(w, house.Id, _kind, staleOn)) return $"the chamber heard that from you lately: it may be moved again in year {SenateSystem.StaleUntil(w, house.Id, _kind, staleOn)}";   // and when (C-08)
        if (def.Law)
        {
            var law = _senate.Policies.Law(_lawId); if (law == null || law.Scope != "senate") return "name a law of the Senate";
            var opt = law.Option(_optionId); if (opt == null) return "name one of its options";
            if ((PolicySystem.ReachOption(w, _senate.Policies, law) ?? law.DefaultOption).Id == opt.Id) return "already the law of the Reach";
            if (PolicySystem.OnCooldown(w, PolicySystem.SenateHolder, law.Id)) return $"the Senate settled that lately: {Counted.MoreYears(w.Counter($"law_cd:{PolicySystem.SenateHolder}:{law.Id}") - w.Turn)}";
            if (w.Motions.Any(m => m.Open && m.LawId == law.Id)) return "that law is already before the Senate";
        }
        if (def.Office)
        {
            var office = _senate.Offices.Def(_officeId); if (office == null) return "name an office";
            if (office.Elected) return "the consuls are elected, not commissioned";
            if (OfficeSystem.Holds(w, _targetId, office.Id)) return $"{w.House(_targetId)?.Name} holds it already";
            if (OfficeSystem.Candidate(w, office, _targetId) == null) return $"no one of {w.House(_targetId)?.Name} has the rank for the {office.Name}";
            if (office.CommandsFleets && RegionSystem.CapitalHolder(w) is { } chair && chair.Id != _targetId && w.AtWar(_targetId, chair.Id)) return "the chair will not arm a house at war with it";
            if (w.Motions.Any(m => m.Open && m.Kind == _kind && m.OfficeId == _officeId)) return "a commission to that office is before the Senate already: vote on it";   // one at a time (persona playtest, round 2, C-07)
        }
        if (def.Target == "house")
        {
            var t = w.House(_targetId); if (t == null || World.Outsider(_targetId)) return "no such house";
            if (_targetId == house.Id && !def.TargetSelfAllowed) return "not against yourself";
            if (def.Interest == SenateSystem.LiftKind && !SenateSystem.Embargoed(w, _targetId)) return "no embargo lies on that house";
            if (def.TargetMustBeAtWar && !w.Wars.Any(x => x.Involves(_targetId))) return $"{t.Name} is at peace";
            if (w.Motions.Any(m => m.Open && m.Kind == _kind && m.TargetId == _targetId && (!def.Office || m.OfficeId == _officeId))) return def.Office ? $"that commission is before the Senate already: vote on it" : "already before the Senate";   // a commission to another office for the same house is another motion (persona round 3, politics 16)
            if (def.Interest == "triumph" && (_senate.Caesar == null ? "no such motion" : _senate.Caesar.TriumphRefusal(w, t)) is { } noTriumph) return noTriumph;
            if (def.Interest == "reconquest" && (_senate.Polities == null ? "no such motion" : _senate.Polities.ReconquestRefusal(w, t)) is { } noReconquest) return noReconquest;
            if (def.Interest == "recall" && (_senate.Caesar == null ? "no such motion" : _senate.Caesar.RecallRefusal(w, t)) is { } noRecall) return noRecall;
            if (_kind == SenateSystem.RecallConsulKind && ReachPeace.RecallRefusal(w, _senate.Offices, t) is { } noRecallConsul) return noRecallConsul;   // only a consul who made war on a senator (C-15)
            if (def.Interest == TriumphSystem.LeaveKind && TriumphSystem.LeaveRefusal(w, t, house.Id) is { } noLeave) return noLeave;
            if (def.Interest == ChargeSystem.HomeKind && ChargeSystem.HomeRefusal(w, t) is { } noHome) return noHome;
            if (def.Interest == "emergency" && EmergencySystem.GrantRefusal(w, t, _senate.Offices) is { } noPowers) return noPowers;
            if (def.Interest == "for_life" && EmergencySystem.ForLifeRefusal(w, t) is { } noLife) return noLife;
        }
        else if (def.Target == "region") { if (w.Galaxy?.Regions.Any(r => r.Id == _targetId) != true) return "no such region"; }
        else if (def.Target == "edict") { if (EdictSystem.AnnulRefusal(w, _targetId, house.Id) is { } noAnnul) return noAnnul; }   // the annulment of an edict (docs/EDICTS.md)
        else if (def.Target == "nation")
        {
            var d = _senate.Nations.Def(_targetId); var n = w.Nation(_targetId); if (d == null || n == null) return "no such nation";
            if (def.Interest == "foreign_peace")
            {
                if (NationSystem.PeaceRefusal(w, _senate.Nations, _targetId) is { } noPeace) return noPeace;
                if (w.Motions.Any(m => m.Open && m.Kind == _kind)) return "a peace is already before the Senate";
            }
            else
            {
                if (n.AtWar && n.WarOf.Length == 0) return $"the Reach is already at war with {Counted.Mid(d.Name)}";   // a house's own war may be made the Reach's
                if (n.Fallen) return $"{d.Name} is no more";
                if (n.Subdued(w.Turn)) return $"{d.Name} already pays tribute";
                if (NationSystem.AtWar(w) is { } other && other.Id != n.Id) return $"the Reach fights one war abroad at a time ({_senate.Nations.Def(other.Id)?.Name ?? other.Id})";
                if (w.Motions.Any(m => m.Open && m.Kind == _kind)) return "a war is already before the Senate";
            }
        }
        int cost = Cost(w, house.Id, def);
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = cost }) ? null : $"needs {cost} influence";
    }
    /// <summary>The kind's influence, less the Speaker's discount, never under one.</summary>
    public int Cost(World w, string houseId, MotionDef def) => Math.Max(1, def.ProposeInfluence - OfficeSystem.HeldBy(w, houseId).Sum(o => _senate.Offices.Def(o.OfficeId)?.MotionDiscount ?? 0)
        + (OfficeSystem.Holds(w, houseId, "speaker") ? 0 : PolicySystem.ReachModifier(w, _senate.Policies, "motion_cost")));   // the Speaker's standing orders bind everyone else
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var def = _senate.Motions.Def(_kind)!;
        int cost = Cost(w, actor.HouseId, def); ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = cost });
        bool fromChair = ConsulSystem.FromChair(w, _senate.Offices, actor.HouseId);   // the consul's own motion, once a year (D-01)
        var m = _senate.Add(w, actor.HouseId, _kind, def.Target == "none" ? "" : _targetId, def.Office ? _officeId : "", def.Law ? _lawId : "", def.Law ? _optionId : "");
        m.Paid = cost;   // given back if it is withdrawn, its subject gone (C-13)
        SenateSystem.Declare(w, m, actor.HouseId, 1);
        if (fromChair) ConsulSystem.MovedFromChair(w, m);
        LadderSystem.UseSeat(w, ActorId);   // a motion moved is the seat used (docs/LADDER.md, "The seat used")
    }
}

/// <summary>Declare the house's vote on an open motion: +1 for, −1 against, 0 abstain. Free — a vote is a right, not a favour.</summary>
public sealed class VoteCommand : ICommand
{
    private readonly string _motionId; private readonly int _stance;
    public VoteCommand(string actorId, string motionId, int stance) { ActorId = actorId; _motionId = motionId; _stance = Math.Sign(stance); }
    public string ActorId { get; }
    public string MotionId => _motionId;
    public int Stance => _stance;
    public string Describe() => $"vote {(_stance > 0 ? "for" : _stance < 0 ? "against" : "abstain on")} {_motionId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true || w.House(actor.HouseId) == null) return "no house";
        var m = w.Motions.FirstOrDefault(x => x.Id == _motionId); if (m == null || !m.Open) return "no such motion before the Senate";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var m = w.Motions.First(x => x.Id == _motionId); SenateSystem.Declare(w, m, actor.HouseId, _stance); LadderSystem.UseSeat(w, ActorId);   // the head's own: it stands until the head changes it (C-01)
        // a vote the house has given its word on, or sold: the reminder before the count, at the moment it is changed (docs/events/votes.md, "Promises")
        if (actor.HouseId == w.Protagonist?.HouseId && DealingsSystem.PledgeOn(w, actor.HouseId, m.Id) is { } p && p.Side != _stance && w.House(p.ToHouseId) is { } to)
            w.Tell("warn", $"Your vote on this motion is {(p.Paid ? "bought by" : "pledged to")} {to.Name}, {(p.Side > 0 ? "for" : "against")} it. Leave it so at the count, or its head thinks {-DealingsSystem.PledgeBrokenRegard:+0;−0;0} of you, it is written down, and {to.Name} takes no word of yours on a vote for {Counted.Years(DealingsSystem.PledgeMemoryYears)}.", "houses", to.Id);
        // the word given to the bench's leader that the house will vote at the next vote: the reminder, as the player sits it out
        if (actor.HouseId == w.Protagonist?.HouseId && _stance == 0 && VoteMarks.StandsOn(w, m) is { } leader) w.Tell("warn", VoteMarks.StandSays(w, leader), "senate:chamber", leader.HouseId);
    }
}

/// <summary>Whip a house on an open motion (GDD §9 influence "Senate maneuvers"): one influence to lean a house that does not dislike you,
/// or five credits to lean one that does — a bribe weighs more and asks nothing of friendship. Once per house per motion.</summary>
public sealed class LobbyCommand : ICommand
{
    private readonly string _motionId, _houseId; private readonly int _side; private readonly bool _bribe;
    public LobbyCommand(string actorId, string motionId, string houseId, int side, bool bribe = false) { ActorId = actorId; _motionId = motionId; _houseId = houseId; _side = Math.Sign(side); _bribe = bribe; }
    public string ActorId { get; }
    public string Describe() => $"{(_bribe ? "bribe" : "lobby")} {_houseId} to vote {(_side > 0 ? "for" : "against")} {_motionId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        var m = w.Motions.FirstOrDefault(x => x.Id == _motionId); if (m == null || !m.Open) return "no such motion before the Senate";
        var target = w.House(_houseId); if (target == null || _houseId == house.Id || World.Outsider(_houseId)) return "no such house";
        if (_side == 0) return "for or against";
        if (m.Declared.ContainsKey(_houseId)) return "its head has declared its vote, and it stands";   // the player's declared vote is the head's own (C-01)
        if (m.Lobbied.Contains(house.Id + "→" + _houseId)) return "you have already had their ear";
        // a declared vote is struck when the house is lobbied: one declared your way (a favour called in, a vote asked or a debt paid) would be lost by it
        if (m.Votes.TryGetValue(_houseId, out int cast) && cast == _side) return $"it has declared {(cast > 0 ? "for" : "against")} it already";
        // a house that owes yours a favour votes for your motion already (SenateSystem.Owes): a purse that came out would strike the vote the favour gives
        if (_side > 0 && WealthSystem.VotesFor(w, m, _houseId)) return "it votes for your motion already: it owes your house a favour";
        var head = Economy.HeadOf(w, target); if (head == null) return "no one to speak to";
        if (_bribe) { int price = SenateSystem.BribeCost(w, target, actor); return SenateSystem.BribeRefused(w, target, actor) ?? (house.Treasury.Credits >= price ? null : $"needs {Money.Credits(price)} (the house has {Money.Held(house.Treasury)})"); }
        if ((w.GetRelationship(head.Id, actor.Id)?.Disposition ?? 0) < -20) return $"{head.Name} will not hear you; try coin";
        return ctx.PoolsOf(ActorId).Short(new Dictionary<string, int> { [Pool.Influence] = 1 });
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var house = w.House(actor.HouseId)!; var m = w.Motions.First(x => x.Id == _motionId);
        if (_bribe)
        {
            int price = SenateSystem.BribeCost(w, w.House(_houseId)!, actor); house.Treasury.Credits -= price;
            if (Economy.HeadOf(w, w.House(_houseId)!) is { } taker) taker.Purse += price;   // it is the head who is paid, not the house's treasury
            m.Bought[_houseId] = m.Bought.GetValueOrDefault(_houseId) + _side * SenateSystem.BribeWeight; m.BoughtBy[_houseId] = house.Id;
        }
        else { ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = 1 }); m.Lobby[_houseId] = m.Lobby.GetValueOrDefault(_houseId) + _side * SenateSystem.WhipWeight(w, house.Id, _houseId); }   // half, on a house in a blood feud with yours (C-03)
        m.Lobbied.Add(house.Id + "→" + _houseId); LadderSystem.UseSeat(w, ActorId);
        if (!m.Declared.ContainsKey(_houseId)) m.Votes.Remove(_houseId);   // a lobbied house reconsiders; never a vote its head declared (C-01)
        var head = Economy.HeadOf(w, w.House(_houseId)!); if (head != null && !_bribe) RegardBook.Move(w, head.Id, actor.Id, 2, RegardBook.Whip);
        w.WorldCounters["lobbied"] = w.Counter("lobbied") + 1;
        // the one who asked is told that it was heard, on which motion, and where the house's lean now stands (docs/PLAYTHROUGH.md: "a whip or
        // a bribe says whether it worked"; round 4, politician C9 and I30: the motion never named, and a purse said to lean it 3 that moved it 0)
        if (house.Id == w.Protagonist?.HouseId)
        {
            var senate = VoteMarks.SenateOf(w); string on = senate != null ? " on " + senate.MotionName(w, m) : ""; int now = senate?.Lean(w, m, _houseId) ?? 0;
            string where = senate != null ? $" It leans {Counted.Signed(now)} now: {(now > 0 ? "for it" : now < 0 ? "against it" : "standing aside")}." : "";
            w.Tell("info", _bribe ? $"{w.House(_houseId)?.Name} has taken the purse{on}: its own vote leans {(_side > 0 ? "for" : "against")} it by {SenateSystem.BribeWeight} more.{where} Whether that is enough shows in the count"
                : $"{w.House(_houseId)?.Name} has heard you{on}: it leans {(_side > 0 ? "for" : "against")} it by {SenateSystem.WhipWeight(w, house.Id, _houseId)} more{(FeudSystem.Between(w, house.Id, _houseId) ? ", and no more: there is blood between your houses" : "")}{(FactionSystem.Leads(w, _houseId) ? ", and its bench by half as much" : "")}.{where} Whether that is enough shows in the count", "senate:chamber", _houseId);
        }
    }
}

/// <summary>Speak to a motion before the Senate, for it or against it (<see cref="Speeches"/>; persona playtest, round 1, C-21): once a
/// year on a motion, for one influence.</summary>
public sealed class SpeakCommand : ICommand
{
    private readonly string _motionId; private readonly int _side; private readonly SenateSystem _senate;
    public SpeakCommand(string actorId, string motionId, int side, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _side = Math.Sign(side); _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"speak {(_side > 0 ? "for" : "against")} {_motionId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (ChargeSystem.HeadAbroadSays(w, house, ActorId) is { } abroad) return abroad;
        var m = w.Motions.FirstOrDefault(x => x.Id == _motionId); if (m == null || !m.Open || m.Vetoed) return "no such motion before the Senate";
        if (_side == 0) return "for or against";
        if (_senate.Weight(w, house.Id) <= 0) return "your house has no seat in the Senate to speak from";
        if (w.Counter(Speeches.SpokeKey(m.Id, house.Id)) == w.Turn + 1) return "you have spoken to it this year";
        return ctx.PoolsOf(ActorId).Short(new Dictionary<string, int> { [Pool.Influence] = Speeches.Influence });
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var m = w.Motions.First(x => x.Id == _motionId);
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = Speeches.Influence });
        string name = _senate.Motions.Def(m.Kind)?.Name is { } n ? Counted.Lower(Counted.The(n)) : "the motion";   // "the peace of the Reach", never "the the" 
        Speeches.Give(w, _senate, m, actor, _side, name);
    }
}

/// <summary>Ask the bench the house sits on to choose between it and its leader (<see cref="FactionSystem.Challenge"/>).</summary>
public sealed class ChallengeLeaderCommand : ICommand
{
    private readonly SenateSystem _senate;
    public ChallengeLeaderCommand(string actorId, SenateSystem senate) { ActorId = actorId; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => "ask the bench to choose its leader";
    private House? Mine(World w) => w.Char(ActorId) is { Alive: true } a && w.House(a.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == a.Id ? h : null;
    public string? Refusal(CommandContext ctx) { var w = ctx.World; return Mine(w) is { } mine ? FactionSystem.ChallengeRefusal(w, id => _senate.Weight(w, id), mine, ctx.PoolsOf(ActorId)) : "only the head of the house asks it"; }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public string Says(World w) => Mine(w) is { } mine ? FactionSystem.ChallengeSays(w, id => _senate.Weight(w, id), mine) : "";
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var mine = Mine(w)!; var bench = FactionSystem.Of(w, mine.Id)!; string leader = w.House(bench.LeaderHouseId)?.Name ?? "its leader";
        bool won = FactionSystem.Challenge(w, id => _senate.Weight(w, id), mine, ctx.PoolsOf(ActorId));
        if (mine.Id == w.Protagonist?.HouseId) w.Tell(won ? "good" : "warn", won ? $"{bench.Name} has chosen you to lead it, over {leader}." : $"{bench.Name} keeps {leader} as its leader. You may ask again in {FactionSystem.ChallengeEvery} years.", "senate");
    }
}

/// <summary>Take a seat with a Senate faction (two influence): the leader's head must not dislike you, and you must sit with no other bench.</summary>
public sealed class JoinFactionCommand : ICommand
{
    private readonly string _factionId;
    public JoinFactionCommand(string actorId, string factionId) { ActorId = actorId; _factionId = factionId; }
    public string ActorId { get; }
    public string Describe() => $"join {_factionId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        var f = w.Factions.FirstOrDefault(x => x.Id == _factionId); if (f == null) return "no such bench";
        // crossing the floor is one step: the old bench is left and the new one joined, at the price of both
        var old = FactionSystem.Of(w, house.Id);
        if (old != null && old.Id == f.Id) return "you sit with them already";
        var leaderHead = w.House(f.LeaderHouseId) is { } lh ? Economy.HeadOf(w, lh) : null;
        if (leaderHead != null && (w.GetRelationship(leaderHead.Id, actor.Id)?.Disposition ?? 0) < -10) return $"{leaderHead.Name} will not have you on the bench";
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = FactionSystem.JoinInfluence }) ? null : $"needs {FactionSystem.JoinInfluence} influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var f = w.Factions.First(x => x.Id == _factionId);
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = FactionSystem.JoinInfluence });
        if (FactionSystem.Of(w, actor.HouseId) is { } old) { if (old.LeaderHouseId != actor.HouseId) FactionSystem.Walked(w, actor.HouseId, old); old.Members.Remove(actor.HouseId); w.Log($"{w.House(actor.HouseId)?.Name} crossed the floor from {old.Name}."); }
        f.Members.Add(actor.HouseId);
        if (FactionSystem.Affinity(w, actor.HouseId, f.LeaderHouseId) < FactionSystem.FormThreshold) w.WorldCounters[FactionSystem.AffinityKey(actor.HouseId, f.LeaderHouseId)] = FactionSystem.FormThreshold;
        w.WorldFlags.Add("faction_joined");
        w.Log($"{w.House(actor.HouseId)?.Name} took its seat with {f.Name}.");
    }
}

/// <summary>Leave your bench. Free, but the leader takes it ill.</summary>
public sealed class LeaveFactionCommand : ICommand
{
    public LeaveFactionCommand(string actorId) { ActorId = actorId; }
    public string ActorId { get; }
    public string Describe() => "leave the bench";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); if (actor?.Alive != true || w.House(actor.HouseId) == null) return "no house";
        return FactionSystem.Of(w, actor.HouseId) == null ? "you sit with no bench" : null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var f = FactionSystem.Of(w, actor.HouseId)!;
        if (f.LeaderHouseId != actor.HouseId) FactionSystem.Walked(w, actor.HouseId, f);
        f.Members.Remove(actor.HouseId);
        w.Log($"{w.House(actor.HouseId)?.Name} left {f.Name}.");
    }
}

/// <summary>Found a bench of your own (two influence): two houses or more with the affinity for you and no bench of their own sit with you, and you lead.</summary>
public sealed class FoundFactionCommand : ICommand
{
    public FoundFactionCommand(string actorId) { ActorId = actorId; }
    public string ActorId { get; }
    public string Describe() => "found a bench";
    public static List<string> Followers(World w, string houseId) =>
        w.Houses.Values.Where(h => h.Id != houseId && !World.Outsider(h.Id) && FactionSystem.Of(w, h.Id) == null && FactionSystem.Affinity(w, h.Id, houseId) >= FactionSystem.FormThreshold)
            .OrderByDescending(h => FactionSystem.Affinity(w, h.Id, houseId)).ThenBy(h => h.Id, StringComparer.Ordinal).Take(4).Select(h => h.Id).ToList();
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (FactionSystem.Of(w, house.Id) != null) return "you sit with a bench already";
        int n = Followers(w, house.Id).Count; if (n < 2) return n == 0 ? "no house has voted with you often enough" : "one house would follow; a bench needs two";
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = FactionSystem.FoundInfluence }) ? null : $"needs {FactionSystem.FoundInfluence} influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = FactionSystem.FoundInfluence });
        FactionSystem.Form(w, actor.HouseId, Followers(w, actor.HouseId), actor.HouseId);
    }
}


/// <summary>Pledge the house's seats to a nominee for the consulship, or (an empty house) take the pledge back
/// (<see cref="ElectionSystem.Pledge"/>).</summary>
public sealed class PledgeVotesCommand : ICommand
{
    private readonly string _toId; private readonly OfficeCatalog _offices; private readonly SenateSystem _senate;
    public PledgeVotesCommand(string actorId, string toHouseId, OfficeCatalog offices, SenateSystem senate) { ActorId = actorId; _toId = toHouseId; _offices = offices; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => _toId.Length == 0 ? "take back the pledge of votes" : $"pledge votes to {_toId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (Economy.HeadOf(w, house)?.Id != actor.Id) return "the house's seats are its head's to pledge";
        return ElectionSystem.PledgeRefusal(w, _offices, id => _senate.Weight(w, id), house, _toId);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public string Says(World w) => w.Char(ActorId) is { } a && w.House(a.HouseId) is { } h ? ElectionSystem.PledgeSays(w, _offices, id => _senate.Weight(w, id), h, _toId) : "";
    public void Execute(CommandContext ctx) { var w = ctx.World; ElectionSystem.Pledge(w, _offices, id => _senate.Weight(w, id), w.House(w.Char(ActorId)!.HouseId)!, _toId); }
}

/// <summary>Stand for the consulship at the next election (docs/REPUBLIC.md): your party nominates you in place of its weightiest, or you run alone.
/// Two influence; a qualified member of the house; not the consul of the last term.</summary>
public sealed class StandForConsulCommand : ICommand
{
    private readonly OfficeCatalog _offices;
    public StandForConsulCommand(string actorId, OfficeCatalog offices) { ActorId = actorId; _offices = offices; }
    public string ActorId { get; }
    public string Describe() => "stand for consul";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (!ElectionSystem.ConsulOffices(_offices).Any()) return "there is no consulship in this age";
        if (w.Era == "imperium") return Systems.ImperialCourt.Monarch(w) is { } monarch ? $"the {Pronoun.Monarch(monarch)} holds every office" : "the throne holds every office";
        // a name down that will not be counted says why (the playtest of 2026-12, veteran B1: "You already stand", and the house missing from
        // the nominees, the reason only in the brief: "you command away from the capital")
        if (w.HasFlag(ElectionSystem.StandFlag(house.Id)))
            return !ElectionSystem.Eligible(w, _offices, house.Id) && TriumphSystem.ConsulAway(w, _offices, house.Id) is { } gone ? $"your name is down, but the house is not among the nominees while {gone}" : "you already stand";
        if (ElectionSystem.PledgedTo(w, house.Id) is { } pledged) return $"your seats are pledged to {w.House(pledged)?.Name ?? "another"}: take that back first";   // a pledge says they are counted for that nominee (ElectionSystem.PledgeSays)
        if (ElectionSystem.IsConsul(w, _offices, house.Id)) return "you hold the consulship";
        if (CaesarSystem.Enemy(w, house.Id)) return $"the house is an enemy of the Reach until year {w.Counter(CaesarSystem.EnemyKey(house.Id))}, and may not stand for consul";
        if (SenateSystem.Censured(w, house.Id)) return $"the house is under the Senate's censure until year {SenateSystem.CensuredUntil(w, house.Id)}, and may not stand for consul";   // C-18
        if (!ElectionSystem.Eligible(w, _offices, house.Id) && TriumphSystem.ConsulAway(w, _offices, house.Id) is { } away) return away;   // the one who would stand commands away from the capital, and nothing else bars the house
        if (!ElectionSystem.Eligible(w, _offices, house.Id)) return OfficeSystem.Candidate(w, ElectionSystem.ConsulOffices(_offices).First(), house.Id, evenAway: true) == null ? $"no one of the house may stand: a consul must be {OfficeSystem.Wants(_offices, ElectionSystem.ConsulOffices(_offices).First(), w)}, and not barred from office" : "a consul may not stand again at the next election";
        if (LadderSystem.RungClash(w, _offices, OfficeSystem.Candidate(w, ElectionSystem.ConsulOffices(_offices).First(), house.Id)) is { } clash) return clash;   // one stands at one count a year
        return ctx.PoolsOf(ActorId).CanAfford(new Dictionary<string, int> { [Pool.Influence] = ElectionSystem.StandInfluence }) ? null : $"needs {ElectionSystem.StandInfluence} influence";
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!;
        ctx.PoolsOf(ActorId).Spend(new Dictionary<string, int> { [Pool.Influence] = ElectionSystem.StandInfluence });
        w.WorldFlags.Add(ElectionSystem.StandFlag(actor.HouseId));
        var who = OfficeSystem.Candidate(w, ElectionSystem.ConsulOffices(_offices).First(), actor.HouseId); ElectionWatches.Named(w, actor.HouseId, who?.Id);
        w.Log($"{w.House(actor.HouseId)?.Name} declared for the consulship{(who != null && who.Id != actor.Id ? $", in the person of {who.Name}" : "")}; the election was in {Counted.Years(ElectionSystem.NextIn(w))}.");
    }
}

/// <summary>A consul's veto: strike an open motion from the docket before it is voted. Once a term; never your own motion.</summary>
public sealed class VetoCommand : ICommand
{
    private readonly string _motionId; private readonly OfficeCatalog _offices; private readonly SenateSystem _senate;
    public VetoCommand(string actorId, string motionId, OfficeCatalog offices, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _offices = offices; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"veto {_motionId}";
    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var house = actor != null ? w.House(actor.HouseId) : null;
        if (actor?.Alive != true || house == null) return "no house";
        if (w.IsImperium) return "under a throne nobody strikes a motion from the docket: the throne confirms or strikes what the Senate carries";   // no consul sits (round 3)
        if (!ElectionSystem.IsConsul(w, _offices, house.Id)) return "only a consul may veto";
        var m = w.Motions.FirstOrDefault(x => x.Id == _motionId); if (m == null || !m.Open) return "no such motion before the Senate";
        if (m.ProposerHouseId == house.Id) return "not your own motion";
        // a promise of the player's on this vote, which striking the motion would break as surely as voting against it (docs/events/votes.md, "Promises", round 2)
        if (house.Id == w.Protagonist?.HouseId && w.House(m.ProposerHouseId) is { } mover)
        {
            if (DealingsSystem.PledgeOn(w, house.Id, m.Id) is { Side: > 0 } p) return $"your vote on it is {(p.Paid ? "bought by" : "pledged to")} {w.House(p.ToHouseId)?.Name ?? "another house"}, for it: strike it and you break that word";
            if (WealthSystem.FavourOwed(w, house.Id, mover.Id) && WealthSystem.CalledOn(w, house.Id, mover.Id) == m) return $"you owe {mover.Name} a favour, and it is called in at this motion's count: strike it and you break that";
        }
        if (!ElectionSystem.MayVeto(w, _offices, house.Id)) return w.Emergency == null ? "the veto is spent this term" : EmergencySystem.Holds(w, house.Id) ? "you have struck one motion this year" : "the emergency powers have set your veto aside";
        return null;
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId)!; var m = w.Motions.First(x => x.Id == _motionId);
        ConsulSystem.Vetoed(w, m, actor);   // the mover's head thinks the less of the consul who struck it (D-01)
        ElectionSystem.Veto(w, _offices, actor.HouseId, m, _senate);
        w.Log($"{w.House(actor.HouseId)?.Name}, as consul, vetoed: {_senate.Describe(w, m)}");
    }
}

/// <summary>The chair's own acts on a motion before the Senate (docs/LADDER.md, "The chair"): the Speaker holds it over a year; the
/// presiding consul speaks for it or against it from the chair. Free; once a year each.</summary>
public sealed class ChairCommand : ICommand
{
    private readonly string _motionId, _what; private readonly SenateSystem _senate;
    public ChairCommand(string actorId, string motionId, string what, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _what = what; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"chair {_what} {_motionId}";
    public string? Refusal(CommandContext ctx) => LadderSystem.ChairRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Motions.FirstOrDefault(x => x.Id == _motionId), _what);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; var m = w.Motions.First(x => x.Id == _motionId);
        LadderSystem.Chair(w, w.Char(ActorId)!, m, _what, _senate.Describe(w, m));
    }
}

/// <summary>A bench's leader sets the bench's line on a motion (persona playtest, round 2, C-24): each member within two of nought votes
/// it; the rest are named as likely to break it.</summary>
public sealed class SetLineCommand : ICommand
{
    private readonly string _motionId; private readonly int _side; private readonly SenateSystem _senate;
    public SetLineCommand(string actorId, string motionId, int side, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _side = side; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"set line {_side} {_motionId}";
    public string? Refusal(CommandContext ctx) => _senate.LineRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Motions.FirstOrDefault(x => x.Id == _motionId), _side);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => _senate.SetLine(ctx.World, ctx.World.Char(ActorId)!, ctx.World.Motions.First(x => x.Id == _motionId), _side);
}

/// <summary>A bench's leader expels a house that has voted against the line twice in five years (C-24).</summary>
public sealed class ExpelFromBenchCommand : ICommand
{
    private readonly string _houseId;
    public ExpelFromBenchCommand(string actorId, string houseId) { ActorId = actorId; _houseId = houseId; }
    public string ActorId { get; }
    public string Describe() => $"expel {_houseId}";
    public string? Refusal(CommandContext ctx) => SenateSystem.ExpelRefusal(ctx.World, ctx.World.Char(ActorId), _houseId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => SenateSystem.Expel(ctx.World, ctx.World.Char(ActorId)!, ctx.World.House(_houseId)!);
}

/// <summary>A bench's leader names the bench's nominee for consul among its houses (C-24).</summary>
public sealed class NameNomineeCommand : ICommand
{
    private readonly string _houseId; private readonly SenateSystem _senate;
    public NameNomineeCommand(string actorId, string houseId, SenateSystem senate) { ActorId = actorId; _houseId = houseId; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"name nominee {_houseId}";
    public string? Refusal(CommandContext ctx) => _senate.NomineeRefusal(ctx.World, ctx.World.Char(ActorId), _houseId);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => _senate.NameNominee(ctx.World, ctx.World.Char(ActorId)!, ctx.World.House(_houseId)!);
}

/// <summary>A house under embargo pays the house that moved it to move its lifting (C-27).</summary>
public sealed class BuyOffEmbargoCommand : ICommand
{
    private readonly SenateSystem _senate;
    public BuyOffEmbargoCommand(string actorId, SenateSystem senate) { ActorId = actorId; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => "buy off the embargo";
    public string? Refusal(CommandContext ctx) => _senate.BuyOffRefusal(ctx.World, ctx.World.Char(ActorId));
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => _senate.BuyOff(ctx.World, ctx.World.Char(ActorId)!);
}

/// <summary>A committee's chair holds a motion in its field over, or brings it on first (C-26).</summary>
public sealed class CommitteeChairCommand : ICommand
{
    private readonly string _motionId, _what; private readonly SenateSystem _senate;
    public CommitteeChairCommand(string actorId, string motionId, string what, SenateSystem senate) { ActorId = actorId; _motionId = motionId; _what = what; _senate = senate; }
    public string ActorId { get; }
    public string Describe() => $"committee {_what} {_motionId}";
    public string? Refusal(CommandContext ctx) => _senate.CommitteeRefusal(ctx.World, ctx.World.Char(ActorId), ctx.World.Motions.FirstOrDefault(x => x.Id == _motionId), _what);
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;
    public void Execute(CommandContext ctx) => _senate.CommitteeAct(ctx.World, ctx.World.Char(ActorId)!, ctx.World.Motions.First(x => x.Id == _motionId), _what);
}
