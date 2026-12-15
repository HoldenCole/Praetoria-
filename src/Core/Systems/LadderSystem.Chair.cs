using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The chair (docs/LADDER.md, "The chair"). The great offices of the Reach act on the Senate's real business, not only on a
/// choice of three. The SPEAKER orders the docket: once a year one motion may be HELD OVER, and is not reached until the next
/// year; a motion can be held over once. The presiding CONSUL (the senior, or the junior when there is no senior) may SPEAK FROM
/// THE CHAIR on one motion a year, and the houses lean with the chair; and when the Senate is tied, the presiding consul's own
/// vote decides it. The TREASURER's charge is a budget with figures drawn from the state of the Reach: what the levy brought in,
/// what the lawless lanes lost of it, and what the fleet, the lanes and the regions call for. Other houses' officers use all of
/// it by their interest. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    public const string HoldMotion = "hold", SpeakFor = "for", SpeakAgainst = "against";
    public const int ChairLean = 1, ChairLeanUnbenched = 2, HeldRegard = -6, SparedRegard = 4, SpokenForRegard = 3, SpokenAgainstRegard = -4;
    public const string HeldMineFlag = "my_motion_held_over", CastingFlag = "casting_vote_cast";
    public const string HeldCounter = "motions_held_over", SpokeCounter = "chair_spoke", CastingCounter = "casting_votes";
    private const string HeldKey = "speaker_held_in", SpokeKey = "chair_spoke_in";

    /// <summary>Who presides over the Senate: the senior consul, or the junior when the senior's chair is empty.</summary>
    public static Character? Presiding(World w) =>
        w.IsImperium ? null : (OfficeSystem.Holding(w, "consul_senior") ?? OfficeSystem.Holding(w, "consul_junior")) is { } h && w.Char(h.CharacterId) is { Alive: true } c ? c : null;
    public static Character? SpeakerOf(World w) => OfficeSystem.Holding(w, "speaker") is { } h && w.Char(h.CharacterId) is { Alive: true } c ? c : null;
    /// <summary>A motion aimed at a house to its hurt.</summary>
    internal static bool Hostile(MotionDef def) => def.Target == "house" && def.Interest is "censure" or "embargo" or "breakup" or "recall";
    private static void Bump(World w, string key) => w.WorldCounters[key] = w.Counter(key) + 1;

    public static string? ChairRefusal(World w, Character? actor, Motion? m, string what)
    {
        if (actor?.Alive != true) return "nobody to take the chair";
        if (m == null || !m.Open) return "no such motion before the Senate";
        if (what == HoldMotion)
        {
            if (SpeakerOf(w)?.Id != actor.Id) return "only the Speaker orders the Senate's business";
            if (m.HeldOver) return "it has been held over once already, and must be reached";
            if (m.ProposedTurn >= w.Turn) return "it is not to be reached this year in any case";
            return w.WorldCounters.TryGetValue(HeldKey, out int y) && y == w.Turn ? "the Speaker has held one motion over this year" : null;
        }
        if (what != SpeakFor && what != SpeakAgainst) return "not a thing the chair does";
        if (Presiding(w)?.Id != actor.Id) return "only the presiding consul speaks from the chair";
        if (m.Chair != 0) return "the chair has spoken on it";
        return w.WorldCounters.TryGetValue(SpokeKey, out int s) && s == w.Turn ? "the chair has spoken once this year" : null;
    }

    /// <summary>Put a motion off by a year. Whoever moved it thinks the worse of the one who did it; whoever it was aimed at, the better.</summary>
    /// <summary>What a motion held over waits for, said to the house that moved it: "It is voted at the end of year 9, and may not be held over again."</summary>
    internal static string HeldUntil(Motion m, bool they = false) => $"{(they ? "They are" : "It is")} voted at the end of year {m.ProposedTurn + 1}, and may not be held over again.";
    internal static void HoldOver(World w, Motion m, House? by)
    {
        m.HeldOver = true; m.ProposedTurn++; Bump(w, HeldCounter);
        Shift(w, w.House(m.ProposerHouseId), by, HeldRegard, RegardBook.Chair);
        if (w.House(m.TargetId) is { } spared && spared.Id != by?.Id && spared.Id != m.ProposerHouseId) Shift(w, spared, by, SparedRegard, RegardBook.Chair);
        if (by != null && m.TargetId == by.Id) MoveTrust(w, -1);   // a Speaker who keeps what is aimed at their own house off the floor
        if (m.ProposerHouseId == w.Protagonist?.HouseId && by?.Id != m.ProposerHouseId) Mark(w, HeldMineFlag);
    }

    public static void Chair(World w, Character actor, Motion m, string what, string says)
    {
        var house = w.House(actor.HouseId); bool ours = actor.HouseId == w.Protagonist?.HouseId || m.ProposerHouseId == w.Protagonist?.HouseId || m.TargetId == w.Protagonist?.HouseId
            || (w.Protagonist?.HouseId is { } mine && m.Declared.ContainsKey(mine));   // a motion the player declared on: the chronicle says why the count moved from the forecast (I27)
        if (what == HoldMotion)
        {
            HoldOver(w, m, house); w.WorldCounters[HeldKey] = w.Turn;
            w.Log($"{actor.Name}, Speaker, does not reach it this year: {says}");
            // the player's own motion held over is told, with the reason and the year it is voted (the war-gamer's playtest, round 4, W9:
            // "held over by the Speaker" without notice)
            if (m.ProposerHouseId == w.Protagonist?.HouseId && actor.HouseId != m.ProposerHouseId)
                w.Tell("bad", $"{actor.Name}, Speaker, holds your motion over a year, since it aims at {(actor.HouseId == m.TargetId ? $"{Pronoun.His(actor)} own house" : $"the leader of {Pronoun.His(actor)} bench")}. {Counted.Stop(says)} {HeldUntil(m)}", "senate:chamber", actor.HouseId);
            if (LifeSystem.FirstTime(w, actor, "chair:held")) LifeSystem.Note(w, actor, "office", "Held a motion over, as Speaker.");
            return;
        }
        m.Chair = what == SpeakFor ? 1 : -1; w.WorldCounters[SpokeKey] = w.Turn; Bump(w, SpokeCounter);
        if (what == SpeakAgainst) ElectionSystem.BreakDivision(w, m, actor.HouseId);   // the player spoke against the business of a colleague who had divided it with them
        if (m.ProposerHouseId != actor.HouseId) Shift(w, w.House(m.ProposerHouseId), house, what == SpeakFor ? SpokenForRegard : SpokenAgainstRegard, RegardBook.Chair);
        if (ours) w.Log($"{actor.Name}, presiding, speaks from the chair {(what == SpeakFor ? "for" : "against")} it: {says}");
        if (LifeSystem.FirstTime(w, actor, "chair:spoke")) LifeSystem.Note(w, actor, "office", "Spoke from the chair of the Senate.");
    }

    /// <summary>What the chair's word is worth to a house that neither moved a motion nor is its target: one who sits on no bench
    /// leans with it further than one who has a leader to follow.</summary>
    public static int ChairLeanOf(World w, Motion m, string houseId) => ChairLeanOf(w, m, houseId, m.Chair);

    /// <summary>A tie: the presiding consul's own vote decides it. True when it carries on the casting vote.</summary>
    public static bool CastingVote(World w, Motion m, out Character? consul)
    {
        consul = Presiding(w); if (consul == null || m.Votes.GetValueOrDefault(consul.HouseId) <= 0) return false;
        Bump(w, CastingCounter); if (consul.HouseId == w.Protagonist?.HouseId) Mark(w, CastingFlag);
        if (LifeSystem.FirstTime(w, consul, "chair:casting")) LifeSystem.Note(w, consul, "office", "Carried a tied Senate on the casting vote.");
        return true;
    }

    /// <summary>What the chair will do at the count, as things stand now: the motion another house's Speaker holds over, and the one another
    /// house's presiding consul speaks to, and which way (+1 for it, −1 against). <see cref="ChairActs"/> does exactly this at the count, and
    /// the forecast counts it before then (round 4, politician I26: the chair's word turned 30 to 50 seats at four counts, and the Chamber
    /// never showed it was coming).</summary>
    public sealed record ChairPlan(Character? Speaker, Motion? Held, Character? Consul, Motion? Spoken, int Side);
    public static ChairPlan PlanChair(World w, SenateSystem senate) => Diagnostics.ReadCache.Get("chair-plan", () => PlanChairNow(w, senate));
    private static ChairPlan PlanChairNow(World w, SenateSystem senate)
    {
        var me = w.Protagonist?.Id; var due = SenateSystem.Docket(w).Where(m => m.ProposedTurn < w.Turn).OrderBy(m => m.Id, StringComparer.Ordinal).ToList();
        bool Against(Motion m, string houseId, Faction? bench) => senate.Motions.Def(m.Kind) is { } def && Hostile(def) && m.ProposerHouseId != houseId && (m.TargetId == houseId || (bench != null && m.TargetId == bench.LeaderHouseId));
        Character? speaker = null; Motion? held = null;
        if (SpeakerOf(w) is { } sp && sp.Id != me)
        {
            var bench = FactionSystem.Of(w, sp.HouseId);
            held = due.FirstOrDefault(m => Against(m, sp.HouseId, bench) && ChairRefusal(w, sp, m, HoldMotion) == null);
            if (held != null) { speaker = sp; due.Remove(held); }
        }
        if (Presiding(w) is { } pc && pc.Id != me)
        {
            var bench = FactionSystem.Of(w, pc.HouseId);
            // a colleague who divided the consulship's business with the player does not speak against the player's motions (ElectionSystem.DividedChar)
            var bad = due.FirstOrDefault(m => Against(m, pc.HouseId, bench) && ChairRefusal(w, pc, m, SpeakAgainst) == null && !(m.ProposerHouseId == w.Protagonist?.HouseId && pc.Flags.Contains(ElectionSystem.DividedChar)));
            var good = bad != null ? null : due.FirstOrDefault(m => m.ProposerHouseId != pc.HouseId && bench != null && bench.Members.Contains(m.ProposerHouseId) && m.TargetId != pc.HouseId && ChairRefusal(w, pc, m, SpeakFor) == null);
            if (bad != null) return new ChairPlan(speaker, held, pc, bad, -1);
            if (good != null) return new ChairPlan(speaker, held, pc, good, 1);
        }
        return new ChairPlan(speaker, held, null, null, 0);
    }
    /// <summary>Which way the chair speaks on a motion at this year's count: as it has spoken, else as another house's presiding consul will
    /// (<see cref="PlanChair"/>), else nought.</summary>
    public static int ChairSide(World w, SenateSystem senate, Motion m) => m.Chair != 0 ? m.Chair : m.Open && PlanChair(w, senate) is { Spoken: { } s } plan && s.Id == m.Id ? plan.Side : 0;
    /// <summary>The chair's word on a motion in words for its card, or "": spoken already, to be spoken at the count, or the motion to be held
    /// over by the Speaker. "Livia Harker, presiding, will speak for it from the chair at the count: every house that neither moved it nor is
    /// named leans 1 with the chair, 2 if it sits on no bench. The count above reckons it."</summary>
    public static string ChairSays(World w, SenateSystem senate, Motion m)
    {
        if (!m.Open) return "";
        var plan = PlanChair(w, senate); string by = Presiding(w)?.Name ?? "the presiding consul", lean = $"every house that neither moved it nor is named leans {ChairLean} with the chair, {ChairLeanUnbenched} if it sits on no bench";
        if (m.Chair != 0) return $"{by}, presiding, has spoken {(m.Chair > 0 ? "for" : "against")} it from the chair: {lean}. The count above reckons it.";
        if (plan.Held?.Id == m.Id && plan.Speaker != null) return $"{plan.Speaker.Name}, Speaker, will hold it over at the year's end: it aims at {(plan.Speaker.HouseId == m.TargetId ? "the Speaker's own house" : "the leader of the Speaker's bench")}, and it is voted next year instead.";
        if (plan.Spoken?.Id == m.Id && plan.Consul != null) return $"{plan.Consul.Name}, presiding, will speak {(plan.Side > 0 ? "for" : "against")} it from the chair at the count: {lean}. The count above reckons it.";
        return "";
    }

    /// <summary>What the officers of other houses do with the chair, before the vote: a Speaker holds over what is aimed at their
    /// own house or their bench's leader; a presiding consul speaks against the same, or else for what their own bench has moved
    /// (<see cref="PlanChair"/>, which the forecast reads).</summary>
    public static void ChairActs(World w, SenateSystem senate)
    {
        var plan = PlanChairNow(w, senate);
        if (plan is { Speaker: { } sp, Held: { } held }) Chair(w, sp, held, HoldMotion, senate.Describe(w, held));
        if (plan is { Consul: { } pc, Spoken: { } spoken }) Chair(w, pc, spoken, plan.Side > 0 ? SpeakFor : SpeakAgainst, senate.Describe(w, spoken));
    }

    /// <summary>What the chair's word is worth to a house on a motion the chair speaks to, one way or the other (<paramref name="side"/>).</summary>
    public static int ChairLeanOf(World w, Motion m, string houseId, int side) =>
        side == 0 || houseId == m.ProposerHouseId || houseId == m.TargetId || Presiding(w)?.HouseId == houseId ? 0 : side * (FactionSystem.Of(w, houseId) == null ? ChairLeanUnbenched : ChairLean);

    // ---------------- the budget ----------------

    public const int LevyEach = 2, LaneCall = 2, ReliefCall = 2, FleetShort = 5, LostAt = 40;
    /// <summary>The Reach's budget for a year, as it lies before the Treasurer: what was assessed on the landed houses, what the
    /// lawless lanes lost of it, what the Reach's own hulls, its lanes and its loose regions call for, and what the region that
    /// might be forgiven its levy pays.</summary>
    public sealed record BudgetFigures(int Assessed, int Lost, int Fleet, int Lanes, int Relief, int Region)
    {
        public int Collected => Math.Max(0, Assessed - Lost);
        public int Wanted => Fleet + Lanes + Relief;
        public int Surplus => Collected - Wanted;
    }
    private const string BudgetPrefix = "budget:";
    public static BudgetFigures? BudgetOf(OfficeBusiness b)
    {
        if (!b.Matter.StartsWith(BudgetPrefix)) return null;
        var p = b.Matter[BudgetPrefix.Length..].Split('|'); if (p.Length != 6) return null;
        var n = new int[6]; for (int i = 0; i < 6; i++) if (!int.TryParse(p[i], out n[i])) return null;
        return new BudgetFigures(n[0], n[1], n[2], n[3], n[4], n[5]);
    }
    /// <summary>Draw up the year's figures from the state of the Reach, and keep them with the charge so that what is read is what is decided.</summary>
    private static void DrawBudget(World w, OfficeBusiness b)
    {
        var landed = Landed(w);
        int assessed = LevyOn(w, landed);
        int lost = LevyOn(w, landed.Where(h => HomeRegion(w, h.Id) is { Length: > 0 } r && RegionSystem.StateOf(w, r).Lawlessness >= LostAt));
        int fleet = w.Fleets.Values.Where(f => f.Office).Sum(f => f.Strength);
        int lanes = LanesCall(w), relief = ReliefCalled(w);
        int region = b.RegionId.Length > 0 ? LevyOn(w, landed.Where(h => HomeRegion(w, h.Id) == b.RegionId)) : 0;
        b.Matter = BudgetPrefix + string.Join("|", assessed, lost, fleet, lanes, relief, region);
    }
    // The figures follow the Reach as it is (round 4, the newcomer, R4: "5,600 ... 1,800 in all. That leaves 3,800 over" five years
    // running, when every head was a count times a constant): a landed house pays by how its worlds prosper, a region's lanes call for
    // more the more lawless they are, and a loose region for more the looser it holds. Each is summed before it is rounded, so a few
    // points anywhere in the Reach move the figure.
    /// <summary>The houses of the Reach that hold a world, and so pay the levy.</summary>
    public static List<House> Landed(World w) => w.Houses.Values.Where(h => !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    /// <summary>What the levy asks of these houses: <see cref="LevyEach"/> of a house whose worlds stand at a prosperity of 50, and as
    /// much more or less as its worlds are richer or poorer.</summary>
    public static int LevyOn(World w, IEnumerable<House> houses) =>
        (int)Math.Round(houses.Sum(h => w.HoldingsOf(h.Id).Where(x => x.IsPlanet).Select(x => (double)x.Prosperity).DefaultIfEmpty(50).Average() * LevyEach / 50.0), MidpointRounding.AwayFromZero);
    /// <summary>What the Reach's lanes call for: <see cref="LaneCall"/> of a region at lawlessness 20, and a half more for every twenty
    /// points beyond (twice it at 60).</summary>
    public static int LanesCall(World w) =>
        (int)Math.Round(w.Regions.Values.Where(r => r.Lawlessness >= 20).Sum(r => LaneCall * (r.Lawlessness + 20) / 40.0), MidpointRounding.AwayFromZero);
    /// <summary>What the Reach's loose regions call for: about <see cref="ReliefCall"/> of a region just under 60 allegiance, and more
    /// the looser it holds (a half more at 30).</summary>
    public static int ReliefCalled(World w) =>
        (int)Math.Round(w.Regions.Values.Where(r => r.Allegiance < 60).Sum(r => ReliefCall * (120 - r.Allegiance) / 60.0), MidpointRounding.AwayFromZero);
    /// <summary>What balancing the books banks for the capital's purse: half the surplus, or nothing in a year of shortfall.</summary>
    public static int BalanceSum(OfficeBusiness b) => BudgetOf(b) is { } f ? (f.Surplus > 0 ? Math.Clamp((f.Surplus + 1) / 2, 1, 12) : 0) : BalanceCredits;
    /// <summary>What forgiving the region its levy costs the capital's purse: what its landed houses would have paid.</summary>
    public static int RemitSum(OfficeBusiness b) => BudgetOf(b) is { } f ? Math.Clamp(f.Region, 2, 12) : RemitCredits;
    /// <summary>What the Reach's contracts are worth to the house they are let to: a third of what the year calls for.</summary>
    public static int ContractSum(OfficeBusiness b) => BudgetOf(b) is { } f ? Math.Clamp(f.Wanted / 3, 6, 18) : ContractCredits;
    public static string BudgetSays(OfficeBusiness b)
    {
        if (BudgetOf(b) is not { } f) return "";
        string came = f.Lost > 0 ? $"{Money.Credits(f.Assessed)} were assessed on the landed houses and {Money.Show(f.Collected)} came in: the lawless lanes lost {Money.Show(f.Lost)}." : $"{Money.Credits(f.Collected)} came in from the levy on the landed houses.";
        string calls = $"The Reach's own hulls call for {Money.Show(f.Fleet)}, its lanes for {Money.Show(f.Lanes)} and its loose regions for {Money.Show(f.Relief)}: {Money.Show(f.Wanted)} in all.";
        return $" {came} {calls} " + (f.Surplus > 0 ? $"That leaves {Money.Show(f.Surplus)} over on the books, which is a reckoning, not coin in the capital's purse." : f.Surplus < 0 ? $"That is {Money.Show(-f.Surplus)} short." : "It comes out even.");
    }
}
