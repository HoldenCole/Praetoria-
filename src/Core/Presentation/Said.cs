using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What a report is about, said by name in its own prose (the persona playtest, B-19, "name every subject in the prose"): the person and
/// house a charge was proved against, the thing a kinsman had made, the motion a whip wants your vote on, the good the house has cornered,
/// the world its gas giant turns at. Authored as <c>{fact:key|words}</c>, or <c>{fact:key@role|words}</c> for a fact of one of the
/// report's people; the words after the bar stand where the fact is not to be had (an old save, a world that has moved on).
/// A fact is either kept by the system that raised the report (<see cref="World.Facts"/>, written with <see cref="Keep"/>) or read live
/// from the world and the report's binding. docs/CONTENT_GUIDE.md, "Facts", lists the keys.
/// </summary>
public static class Said
{
    public const string ChargeProved = "charge_proved", ChargeProvedWho = "charge_proved_who", ChargeProvedHouse = "charge_proved_house", KinMade = "kin_made",
        Wants = "wants", WhipMotion = "whip_motion", Corner = "corner_good", CornerUse = "corner_use", Skimmer = "skimmer_world", Crash = "crash_good",
        SeatedFriend = "seated_friend", WhoFears = "who_fears", HullsLeft = "hulls_left", Skimmed = "skimmed", DamagesPaid = "damages_paid";
    /// <summary>The Imperial court's reports (ImperialCourt, round 2, F-01 and F-05): the consort at the monarch's shoulder, the monarch's
    /// regard of you, the place at court offered and the one after it, the rival's whisper, the proscription's list and your tie to the name on it.</summary>
    public const string CourtConsort = "court_consort", CourtRegard = "court_regard", CourtPlace = "court_place", CourtNext = "court_next",
        CourtRival = "court_rival", CourtList = "court_list", CourtTie = "court_tie";

    /// <summary>Every key a report may name: the kept and the live. The content validator reads it.</summary>
    public static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
        { ChargeProved, ChargeProvedWho, ChargeProvedHouse, KinMade, Wants, WhipMotion, Corner, CornerUse, Skimmer, Crash, SeatedFriend, WhoFears, HullsLeft, Skimmed, DamagesPaid,
          CourtConsort, CourtRegard, CourtPlace, CourtNext, CourtRival, CourtList, CourtTie };

    private static readonly Dictionary<string, Func<EvalContext, Character?, string>> Live = new(StringComparer.Ordinal)
    {
        // what one of the household has kept of the accounts, and over how long: "1,200 credits in four years" (J-12)
        [Skimmed] = (ctx, c) => c != null && ctx.World.House(c.HouseId) is { } h && HouseholdSystem.SkimmedBy(h, c.Id) is > 0 and var sum
            ? $"{Money.Credits(sum)} in {Counted.Years(Math.Max(1, sum / HouseholdSystem.SkimEach))}" : "",
        // what a person of the house wanted from life, now had ("a command of his own")
        [Wants] = (_, c) => c?.Pursuit is { } u ? AmbitionSystem.Wants(u.Goal, c) : "",
        // the motion the whip's house has before the Senate, by its title
        [WhipMotion] = (ctx, c) =>
        {
            if (c == null || ctx.Content == null) return "";
            var m = SenateSystem.Docket(ctx.World).FirstOrDefault(m => m.ProposerHouseId == c.HouseId && !SenateSystem.IsPetition(m));
            return m == null ? "" : YearMoments.MotionTitle(ctx.World, ctx.Content, YearMoments.SenateFor(ctx.Content), m);
        },
        [Corner] = (ctx, _) => CornerOf(ctx.World) is { Length: > 0 } r ? Resource.Label(r) : "",
        [CornerUse] = (ctx, _) => CornerOf(ctx.World) switch
        {
            Resource.Helium3 => "Every fleet that burns it depends on the house a little",
            Resource.Isotopes => "Every fleet that loads its warheads from it depends on the house a little",
            Resource.RareEarths => "Every yard that lays down a heavy hull depends on the house a little, for they go into a hull as it is built",
            _ => "",
        },
        // the house's gas giant, by name, and the world it turns at
        [Skimmer] = (ctx, _) =>
        {
            var w = ctx.World; var mine = w.Protagonist?.HouseId; if (mine == null || w.Galaxy == null) return "";
            var sys = w.HoldingsOf(mine).Where(h => h.IsPlanet || h.IsClaim).Select(h => w.Galaxy.System(h.SystemId)).Where(s => s != null && s.Deposit(Resource.Helium3) > 0)
                .OrderBy(s => s!.Id, StringComparer.Ordinal).FirstOrDefault();
            if (sys == null) return "";
            var giant = sys.Bodies.FirstOrDefault(b => b.Class.Contains("gas", StringComparison.OrdinalIgnoreCase));
            return giant != null && giant.Name != sys.Name ? $"{giant.Name}, the gas giant at {sys.Name}," : $"The gas giant at {sys.Name}";
        },
        // the good whose price has fallen furthest from its recent best
        [Crash] = (ctx, _) =>
        {
            var market = ctx.World.Market; if (market == null || ctx.Content == null) return "";
            var fell = market.Goods.Values.Where(g => g.History.Count > 0 && g.History.Max() > 0)
                .OrderBy(g => g.Price / g.History.Max()).ThenBy(g => g.Id, StringComparer.Ordinal).FirstOrDefault();
            return fell == null ? "" : ctx.Content.Market.Good(fell.Id)?.Name is { Length: > 0 } name ? Counted.Lower(name) : "";
        },
        // the seated house whose head thinks best of yours
        [SeatedFriend] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null) return "";
            var best = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && OrderSystem.Seated(w, h) && Economy.HeadOf(w, h) != null)
                .Select(h => (h, regard: w.GetRelationship(Economy.HeadOf(w, h)!.Id, me.Id)?.Disposition ?? 0))
                .OrderByDescending(x => x.regard).ThenBy(x => x.h.Id, StringComparer.Ordinal).FirstOrDefault();
            return best.h != null && best.regard > 0 ? best.h.Name : "";
        },
        // what a suit the house won or lost paid, by what was paid: all, part or nothing (persona playtest, round 2, D-24: "Damages have
        // been paid over" while "House Harrow paid nothing of the 1,500 credits owed")
        [DamagesPaid] = (ctx, _) => DamagesPaidSays(ctx.World),
        // the head who fears the house most: who thinks worst of you, by name
        [WhoFears] = (ctx, _) =>
        {
            var w = ctx.World; var me = w.Protagonist; if (me == null) return "";
            var worst = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id)).Select(h => Economy.HeadOf(w, h)).Where(c => c is { Alive: true }).Select(c => c!)
                .Select(c => (c, regard: w.GetRelationship(c.Id, me.Id)?.Disposition ?? 0)).Where(x => x.regard < 0)
                .OrderBy(x => x.regard).ThenBy(x => x.c.Id, StringComparer.Ordinal).FirstOrDefault();
            if (worst.c == null) return "";
            var c = worst.c;
            return $"{c.Name} of {w.House(c.HouseId)!.Name} has begun to say your name in rooms you are not in, and to lower {Pronoun.His(c)} voice when {Pronoun.He(c)} does";
        },
    };

    /// <summary>The fact named, of the report's person in <paramref name="role"/> where one is given; "" where it is not to be had.</summary>
    public static string Of(EvalContext ctx, string key, string role = "")
    {
        var who = role.Length > 0 ? ctx.Actor(role) : null;
        if (role.Length > 0 && who == null) return "";
        if (ctx.World.Facts.TryGetValue(who != null ? key + ":" + who.Id : key, out var kept) && kept.Length > 0) return kept;
        return Live.TryGetValue(key, out var live) ? live(ctx, who) : "";
    }

    /// <summary>Keeps a fact for the report the system is raising: of the house, or of one person (<paramref name="personId"/>).</summary>
    public static void Keep(World w, string key, string words, string? personId = null) => w.Facts[personId != null ? key + ":" + personId : key] = words;

    /// <summary>Lets go the facts of one key kept of people the <paramref name="still"/> test no longer holds for.</summary>
    public static void LetGo(World w, string key, Func<string, bool> still)
    {
        string prefix = key + ":";
        foreach (var k in w.Facts.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && !still(k[prefix.Length..])).ToList()) w.Facts.Remove(k);
    }

    /// <summary>The damages of the last suit the player's house won (case_won) or lost (case_lost), as a sentence without its stop; "" when
    /// there is none to say.</summary>
    public static string DamagesPaidSays(World w)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null) return "";
        bool won = w.HasFlag("case_won") || w.HasFlag(LadderSystem.SuitWonFlag), lost = w.HasFlag("case_lost") || w.HasFlag(LadderSystem.SuitLostFlag); if (won == lost) return "";
        var j = w.Judgments.LastOrDefault(x => x.Kind == "suit" && (won ? x.WinnerId == mine : x.LoserId == mine)); if (j == null || j.Owed <= 0) return "";
        string owed = Money.Credits(j.Owed), payer = w.House(j.LoserId)?.Name ?? "the other house";
        if (won)
            return j.Sum >= j.Owed ? $"Damages of {owed} have been paid over"
                : j.Sum > 0 ? $"{payer} has paid {Money.Credits(j.Sum)} of the {owed} owed, for its treasury held no more"
                : $"{payer} has paid nothing of the {owed} owed, for its treasury was empty";
        return j.Sum >= j.Owed ? $"Damages of {owed} have been paid out of the treasury"
            : j.Sum > 0 ? $"{Money.Credits(j.Sum)} of the {owed} owed have been paid out of the treasury, which held no more"
            : $"Nothing of the {owed} owed could be paid, for the treasury was empty";
    }

    /// <summary>The good the player's house has cornered most lately, or "".</summary>
    private static string CornerOf(World w) => w.Protagonist is { } me && w.House(me.HouseId) is { Corners.Count: > 0 } h ? h.Corners[^1] : "";
}
