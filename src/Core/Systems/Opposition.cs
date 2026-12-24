using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The opposition (docs/LADDER.md, "Rivals who use the same tools"; the persona playtest, round 2, E-03: "In twenty years nobody censured me,
/// charged me, sued me or moved against a client of mine except once"). At the year's turn, after the courts sit, each house of the Reach
/// whose head thinks <see cref="HateAt"/> or worse of the player, or whose house the player lately censured, charged or sued, may answer
/// with the same tools the player has: it moves a censure of the player's house (the likelier right after the player censured it), charges
/// one of the player's house who is on the record, sues the house, or moves against a client of the player's. A chance from its means and
/// its head's temper; no more than <see cref="MostAYear"/> such acts a year, and none in the first <see cref="FirstYears"/> years. Each is
/// told with its cause. Then the long reply (E-10): one the player's house had convicted answers it once within ten years, and if they die
/// first, their heir may take it up. Every draw is a hash of the house and the year: no die of the world's own is thrown.
/// </summary>
public static class Opposition
{
    public const int HateAt = -30, MostAYear = 2, FirstYears = 2, ProvokedYears = 3;
    // the chance in a hundred a house acts in a year: from this, the more the more it hates, when provoked, for a hard temper and a full
    // treasury; never more than this
    public const int ChanceBase = 12, ChancePerHate = 3, ChanceProvoked = 20, ChanceTemper = 10, ChanceMeans = 5, MeansAt = 60, ChanceMost = 60;
    // the long reply: one year in this many, and surely in its last year
    public const int ReplyOneIn = 4;
    public const string Censure = "censure", Charge = "charge", Suit = "suit", Client = "client", Scheme = "scheme", Embargo = "embargo", Breakup = "breakup";
    /// <summary>Envy (docs/ALIVE_PLAN.md, item 2: "Wealth brings envy"; the persona playtest, round 5: 30,000 to 129,000 credits piled up in
    /// every game, and nobody minded). A treasury of <see cref="EnvyFloor"/> or more that is <see cref="EnvyRatio"/> times the next house's
    /// draws the houses whose heads think <see cref="EnvyRegard"/> or less of the player: they may move an embargo, the breaking of a company
    /// the house controls, or a suit. One roll a year for the whole Reach, at <see cref="ChanceEnvy"/> in a hundred and more the further ahead
    /// the treasury stands, to <see cref="ChanceEnvyMost"/>; the coldest of those houses acts on it.</summary>
    public const int EnvyFloor = 250, EnvyRegard = 20, ChanceEnvy = 15, ChanceEnvyMost = 40;
    public const double EnvyRatio = 1.5;
    private const string FromKey = "opposition_from", ActsKey = "opposition_acts", ReplyOfFlag = "long_reply_of:";

    /// <summary>The acts against the player's house by the opposition so far (for the soak and the tests).</summary>
    public static int Acts(World w) => w.Counter(ActsKey);

    public static void Tick(World w, SenateSystem senate, OfficeCatalog offices)
    {
        if (w.Protagonist is not { Alive: true } me || w.InAcademy || w.House(me.HouseId) is not { } mine) return;
        if (!w.WorldCounters.ContainsKey(FromKey)) w.WorldCounters[FromKey] = w.Turn + FirstYears;
        Inherit(w);
        if (w.Turn < w.Counter(FromKey)) return;
        int done = 0; double? envy = Envy(w, mine); var envious = new List<(House h, Character head, int regard)>(); var acted = new HashSet<string>();
        foreach (var who in w.LivingCharacters().Where(c => c.Flags.Contains(LadderSystem.LongReplyChar)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            if (done >= MostAYear) break;
            if (LongReply(w, senate, offices, who, me, mine)) done++;
        }
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id)).OrderBy(h => Opinion.HouseOfYou(w, h)).ThenBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            if (done >= MostAYear) break;
            if (Economy.HeadOf(w, h) is not { Alive: true } head || ChargeSystem.Abroad(w, head)) continue;
            int regard = Opinion.Of(w, head, me); string provoked = Provoked(w, head, me);
            if (regard > HateAt && provoked.Length == 0) { if (regard <= EnvyRegard) envious.Add((h, head, regard)); continue; }
            if (Hash($"opposition:{h.Id}:{w.Turn}") % 100 >= (uint)Chance(w, h, head, regard, provoked)) continue;
            if (Act(w, senate, offices, h, head, me, mine, provoked, Grudge(w, h, head, me), "")) { done++; acted.Add(h.Id); }
        }
        // envy: one roll a year for the Reach, and the coldest of the houses that did not act already acts on it
        if (done >= MostAYear || envy is not { } ahead || Hash($"opposition_envy:{mine.Id}:{w.Turn}") % 100 >= (uint)EnvyChance(ahead)) return;
        foreach (var (h, head, _) in envious.Where(e => !acted.Contains(e.h.Id)).OrderBy(e => e.regard).ThenBy(e => e.h.Id, StringComparer.Ordinal))
            if (Envious(w, senate, offices, h, head, me, mine, ahead)) return;
    }

    /// <summary>How many times the next house's treasury the player's holds, where it is enough to be envied (<see cref="EnvyFloor"/> and
    /// <see cref="EnvyRatio"/>); null where it is not.</summary>
    public static double? Envy(World w, House mine)
    {
        long ours = mine.Treasury.Credits; if (ours < EnvyFloor) return null;
        long next = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true }).Select(h => h.Treasury.Credits).DefaultIfEmpty(0).Max();
        double ratio = next <= 0 ? 9 : (double)ours / next;
        return ratio >= EnvyRatio ? ratio : null;
    }
    /// <summary>The chance in a hundred that envy acts this year: <see cref="ChanceEnvy"/>, and five more for each time over the next
    /// house's treasury past the first half, to <see cref="ChanceEnvyMost"/>.</summary>
    public static int EnvyChance(double ahead) => Math.Clamp(ChanceEnvy + (int)((ahead - EnvyRatio) * 5), ChanceEnvy, ChanceEnvyMost);
    /// <summary>What envy says, in a sentence: the treasury, how far ahead, and who has been saying so.</summary>
    public static string EnvySays(House mine, Character head, double ahead) =>
        $"Your treasury holds {Money.HeldCredits(mine.Treasury)}, {(ahead >= 2 ? $"{Counted.Word((int)Math.Floor(ahead))} times" : "half as much again as")} {(ahead >= 2 ? "what the next house holds" : "the next house's")}, and {head.Name} has been saying so in the chamber.";

    /// <summary>One envious act against the player's house: an embargo, the breaking of a company it controls, or a suit, in an order drawn by
    /// a hash of the house and the year. True if it did one.</summary>
    private static bool Envious(World w, SenateSystem senate, OfficeCatalog offices, House h, Character head, Character me, House mine, double ahead)
    {
        string why = EnvySays(mine, head, ahead);
        var order = new List<string> { Embargo, Breakup, Suit };
        int turn = (int)(Hash($"opposition_envy_pick:{h.Id}:{w.Turn}") % (uint)order.Count);
        foreach (var what in order.Skip(turn).Concat(order.Take(turn)))
        {
            bool ok = what switch
            {
                Embargo => CanMove(w, senate, h, Embargo, mine.Id) && !SenateSystem.Embargoed(w, mine.Id),
                Breakup => CanMove(w, senate, h, Breakup, mine.Id) && CompanySystem.ControlledBy(w, mine.Id).Any(c => !c.Chartered),
                _ => LadderSystem.Active(w, offices),
            };
            if (!ok) continue;
            if (what == Suit) { if (SuitAgainst(w, head, h, mine, why) == null) continue; }
            else
            {
                var moved = senate.Add(w, h.Id, what, mine.Id, told: true);   // one line, the motion with its count and why (not two)
                w.Tell("warn", $"{senate.StrikesSays(w, moved, mine.Id)}. {why}", "senate:chamber", h.Id);
            }
            w.WorldCounters[ActsKey] = Acts(w) + 1; w.WorldCounters[$"{ActsKey}:{what}"] = w.Counter($"{ActsKey}:{what}") + 1; w.WorldCounters[EnvyKey] = w.Counter(EnvyKey) + 1;
            return true;
        }
        return false;
    }
    private const string EnvyKey = "opposition_envy";
    /// <summary>The envious acts against the player's house so far (for the soak and the tests).</summary>
    public static int EnvyActs(World w) => w.Counter(EnvyKey);

    /// <summary>The chance in a hundred the house acts this year.</summary>
    public static int Chance(World w, House h, Character head, int regard, string provoked)
    {
        bool hard = head.NatureTraits.Contains("Vengeful") || head.NatureTraits.Contains("Ruthless") || head.NatureTraits.Contains("Proud") || head.NatureTraits.Contains("Cruel");
        return Math.Clamp(ChanceBase + Math.Max(0, HateAt - regard) / 10 * ChancePerHate + (provoked.Length > 0 ? ChanceProvoked : 0) + (hard ? ChanceTemper : 0) + (h.Treasury.Credits >= MeansAt ? ChanceMeans : 0), 0, ChanceMost);
    }

    /// <summary>What the player lately did to the house that its head answers: "censure", "charge", "suit", or "".</summary>
    public static string Provoked(World w, Character head, Character me)
    {
        var note = RegardBook.Notes(w, head.Id, me.Id).Where(n => n.Amount < 0 && n.Turn >= w.Turn - ProvokedYears && n.Cause is RegardBook.Censure or RegardBook.Charge or RegardBook.Suit)
            .OrderByDescending(n => n.Turn).ThenBy(n => n.Cause, StringComparer.Ordinal).FirstOrDefault();
        return note?.Cause ?? "";
    }

    /// <summary>The cause, in a sentence: what its head has not forgotten, or what it thinks of the player.</summary>
    private static string Grudge(World w, House h, Character head, Character me)
    {
        string g = Presentation.MomentWords.Grudge(w, head, me);
        return g.Length > 0 ? g : $"{head.Name} thinks {Counted.Figure(Opinion.Of(w, head, me))} of you.";
    }

    /// <summary>One act against the player's house: the censure first when the player lately censured the house, then by a hash of the year
    /// among what it can do. True if it did one.</summary>
    private static bool Act(World w, SenateSystem senate, OfficeCatalog offices, House h, Character head, Character me, House mine, string provoked, string why, string reply)
    {
        var order = new List<string> { Censure, Charge, Suit, Client };
        int turn = (int)(Hash($"opposition_pick:{h.Id}:{w.Turn}") % (uint)order.Count);
        order = order.Skip(turn).Concat(order.Take(turn)).ToList();
        if (provoked == RegardBook.Censure) { order.Remove(Censure); order.Insert(0, Censure); }
        else if (provoked == RegardBook.Charge) { order.Remove(Charge); order.Insert(0, Charge); }
        foreach (var what in order)
            if (Try(w, senate, offices, h, head, me, mine, what, why, reply)) { w.WorldCounters[ActsKey] = Acts(w) + 1; w.WorldCounters[$"{ActsKey}:{what}"] = w.Counter($"{ActsKey}:{what}") + 1; return true; }
        return false;
    }

    private static bool Try(World w, SenateSystem senate, OfficeCatalog offices, House h, Character head, Character me, House mine, string what, string why, string reply)
    {
        string lead = reply.Length > 0 ? reply + " " : "";
        switch (what)
        {
            case Censure:
                if (!CanCensure(w, senate, h, mine.Id)) return false;
                var censure = senate.Add(w, h.Id, "censure", mine.Id, told: true);
                // the motion with its count, why, and the mover's own words to the chamber (the persona loop, round 3: "the rival never
                // speaks"), in one line: the motion's own news and this one said it twice in the year's brief
                w.Tell("warn", $"{lead}{senate.StrikesSays(w, censure, mine.Id)}. {why} {Presentation.RivalWords.Say(w, head, Presentation.RivalWords.Censure, named: !why.Contains(head.Name, StringComparison.Ordinal))}", "senate:chamber", h.Id);
                return true;
            case Charge:
                if (!LadderSystem.Active(w, offices)) return false;
                var d = LadderSystem.Chargeable(w, h.Id).FirstOrDefault(x => x.HouseId == mine.Id && LadderSystem.Court(w, x, h.Id) != null);
                if (d == null || LadderSystem.ProsecuteRefusal(w, head, d) != null) return false;
                LadderSystem.Indict(w, offices, head, d, reply.Length > 0 ? reply + " " + char.ToLowerInvariant(why[0]) + why[1..] : why);
                return true;
            case Suit:
                if (!LadderSystem.Active(w, offices) || SuitAgainst(w, head, h, mine, why, lead: lead) == null) return false;
                return true;
            case Client:
                var client = w.Houses.Values.Where(c => c.PatronId == mine.Id && c.Id != h.Id && !World.Outsider(c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                if (client == null) return false;
                if (CanCensure(w, senate, h, client.Id))
                {
                    senate.Add(w, h.Id, "censure", client.Id);
                    w.Tell("warn", $"{lead}{h.Name} moves to censure {client.Name}, your client, to strike at you through it. {why} The Senate votes on it next session.", "senate:chamber", client.Id);
                    return true;
                }
                return LadderSystem.Active(w, offices) && SuitAgainst(w, head, h, client, $"{lead}{h.Name} goes to law against {client.Name}, your client, to strike at you through it. {why}", client: true) != null;
        }
        return false;
    }

    /// <summary>Whether the house may move a motion of this kind against the target now: the motion exists, the house may propose, it has
    /// not moved it lately, it has nothing else before the Senate, the docket has room, and no motion of the kind against the target waits.</summary>
    private static bool CanMove(World w, SenateSystem senate, House h, string kind, string targetId) =>
        senate.Motions.Def(kind) != null && senate.MayPropose(w, h.Id) && !SenateSystem.Stale(w, h.Id, kind, targetId)
        && !w.Motions.Any(m => m.Open && m.ProposerHouseId == h.Id) && SenateSystem.Docket(w).Count() <= SenateSystem.DocketSize
        && !w.Motions.Any(m => m.Open && m.Kind == kind && m.TargetId == targetId);

    private static bool CanCensure(World w, SenateSystem senate, House h, string targetId) =>
        senate.Motions.Def("censure") != null && senate.MayPropose(w, h.Id) && !SenateSystem.Stale(w, h.Id, "censure", targetId)
        && !w.Motions.Any(m => m.Open && m.ProposerHouseId == h.Id) && SenateSystem.Docket(w).Count() <= SenateSystem.DocketSize
        // one censure at a time: none while the house is under one or another house's motion to censure it waits on the docket
        && !SenateSystem.Censured(w, targetId) && !w.Motions.Any(m => m.Open && m.Kind == "censure" && m.TargetId == targetId);

    /// <summary>A suit brought against the house on the first open ground between them, and told.</summary>
    private static OfficeBusiness? SuitAgainst(World w, Character head, House h, House target, string why, bool client = false, string lead = "")
    {
        // a rival's suit waits out the player's house's rest from the courts as the bench's does: the courts panel says "no other house's
        // suit before year 13" (the playtest of 2026-12, politician I18, a suit that same year; D8: "suits are a yearly tax")
        if (!LadderSystem.Rested(w, target.Id)) return null;
        if (CampaignSystem.StoryWar(w, h.Id, target.Id)) return null;   // a story's war is not taken to court
        var g = LadderSystem.Grounds(w, h, target).Where(x => LadderSystem.Fresh(w, h.Id, target.Id, x.Matter)).OrderByDescending(x => x.Stake).ThenBy(x => x.Matter, StringComparer.Ordinal).FirstOrDefault(x => LadderSystem.BringRefusal(w, head, target, x.Matter) == null);
        if (g == null) return null;
        var b = LadderSystem.Bring(w, head, target, g.Matter);
        w.Tell("warn", client ? why : $"{lead}{h.Name} brings a suit against your house over {LadderSystem.MatterOf(b)}: {Money.Credits(g.Stake)} turn on it, heard at the end of year {b.Turn + 1}. {why}"   /* the year by number: the brief reads it a year on, when "next year" is this one (round 3) */, "senate:ladder", h.Id);
        return b;
    }

    // ---------------- the long reply (E-10) ----------------

    /// <summary>One the player's house convicted answers it, once, within ten years: a charge against the player's house, a suit, or a scheme
    /// of their own, told with the callback. One year in <see cref="ReplyOneIn"/>, and surely in the last.</summary>
    private static bool LongReply(World w, SenateSystem senate, OfficeCatalog offices, Character who, Character me, House mine)
    {
        int since = w.Counter(LadderSystem.ReplyKey(who.Id));
        if (w.Turn - since > LadderSystem.ReplyYears || who.HouseId == mine.Id) { Spent(w, who); return false; }
        if (w.Turn <= since || ChargeSystem.Abroad(w, who) || w.House(who.HouseId) is not { } h || Economy.HeadOf(w, h) is not { Alive: true } head) return false;
        bool last = w.Turn - since >= LadderSystem.ReplyYears - 1;
        if (!last && Hash($"long_reply:{who.Id}:{w.Turn}") % ReplyOneIn != 0) return false;
        string from = who.Flags.FirstOrDefault(f => f.StartsWith(ReplyOfFlag, StringComparison.Ordinal)) is { } of && w.Char(of[ReplyOfFlag.Length..]) is { } dead ? dead.Name : "";
        string callback = from.Length > 0 ? $"{who.Name} has taken up the long reply {from} never lived to write:" : $"{who.Name} has written {Pronoun.His(who)} long reply:";
        string why = from.Length > 0 ? $"Your house had {from} convicted in year {since}." : $"Your house had {Pronoun.Him(who)} convicted in year {since}.";
        bool done = false;
        foreach (var what in new[] { Charge, Suit })
            if (Try(w, senate, offices, h, head, me, mine, what, why, callback)) { done = true; break; }
        if (!done && SchemeSystem.StartRefusal(w, who, me, SchemeSystem.Discredit) == null)
        {
            SchemeSystem.Start(w, who, me, SchemeSystem.Discredit);
            w.Tell("warn", $"{callback} {Pronoun.HisCap(who)} agents are at work against you. {why}", "person:" + who.Id, who.Id);
            done = true;
        }
        if (!done) return false;
        Spent(w, who); w.WorldCounters[ActsKey] = Acts(w) + 1; w.WorldCounters["long_replies"] = w.Counter("long_replies") + 1;
        LifeSystem.Note(w, who, "office", $"Wrote {Pronoun.His(who)} long reply to {mine.Name}, in year {w.Turn}.");
        return true;
    }
    private static void Spent(World w, Character who)
    {
        who.Flags.Remove(LadderSystem.LongReplyChar); who.Flags.RemoveWhere(f => f.StartsWith(ReplyOfFlag, StringComparison.Ordinal)); w.WorldCounters.Remove(LadderSystem.ReplyKey(who.Id));
    }

    /// <summary>One who died owing the long reply leaves it to an heir: a grown child of the same house, else the head of the house.</summary>
    private static void Inherit(World w)
    {
        foreach (var dead in w.Characters.Values.Where(c => !c.Alive && c.Flags.Contains(LadderSystem.LongReplyChar)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            int since = w.Counter(LadderSystem.ReplyKey(dead.Id)); string of = dead.Flags.FirstOrDefault(f => f.StartsWith(ReplyOfFlag, StringComparison.Ordinal)) ?? ReplyOfFlag + dead.Id;
            Spent(w, dead);
            if (w.Turn - since > LadderSystem.ReplyYears) continue;
            var heir = w.LivingCharacters().Where(c => c.HouseId == dead.HouseId && (c.FatherId == dead.Id || c.MotherId == dead.Id) && c.Age >= DynastySystem.AgeOfMajority).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()
                ?? (w.House(dead.HouseId) is { } h ? Economy.HeadOf(w, h) : null);
            if (heir is not { Alive: true } || heir.HouseId == w.Protagonist?.HouseId || heir.Flags.Contains(LadderSystem.LongReplyChar)) continue;
            heir.Flags.Add(LadderSystem.LongReplyChar); heir.Flags.Add(of); w.WorldCounters[LadderSystem.ReplyKey(heir.Id)] = since;
        }
    }

    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
}
