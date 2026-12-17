using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The tools of a bench's leader, a committee's chair and a house under embargo (persona playtest, round 2, C-24, C-26, C-27; docs/SENATE.md,
/// "The leader's tools, the chair's, and the embargo's way out"). RNG-free.
/// </summary>
public sealed partial class SenateSystem
{
    // ------------------------------------------------------------------ the bench's line (C-24)

    /// <summary>What setting the bench's line on a motion costs, and expelling a house from the bench.</summary>
    public const int LineInfluence = 1, ExpelInfluence = 2;
    /// <summary>What the head of a house expelled thinks the worse of the leader; and what each other member thinks of it, the better where
    /// it kept the line and the worse where it broke it too.</summary>
    public const int ExpelledRegard = 20, ExpelSeenRegard = 2;
    /// <summary>A house may be expelled once it has voted against the line twice within these years.</summary>
    public const int ExpelWithinYears = 5;
    public static string LineBrokeLastKey(string houseId) => "line_broke_last:" + houseId;
    public static string LineBrokePrevKey(string houseId) => "line_broke_prev:" + houseId;

    /// <summary>The members of a bench that will not follow a line set on a motion, each with its reason: its own lean (its reasons and the
    /// bench's platform, without its leader) is beyond <see cref="LineWithin"/> of nought the other way. Its strongest reason against is said.</summary>
    /// <summary>What a line set adds to a member's discipline (FactionSystem.Discipline): a warm member within <see cref="LineWithin"/> of
    /// nought the other way votes the line; a cold one may stand aside.</summary>
    public const int LineHold = 1;
    public List<(House house, string why, int stance)> LineBreakers(World w, Motion m, Faction bench, int side)
    {
        var list = new List<(House, string, int)>(); var def = _motions.Def(m.Kind); if (def == null) return list;
        // each member's lean with the line set, as the count would take it; the motion is left as it was
        bool had = m.Lines.TryGetValue(bench.Id, out int was); m.Lines[bench.Id] = side;
        try
        {
            string leader = w.House(bench.LeaderHouseId)?.Name ?? "its leader";
            foreach (var id in bench.Members.Where(id => id != bench.LeaderHouseId).OrderBy(id => id, StringComparer.Ordinal))
            {
                if (w.House(id) is not { } h || m.Votes.ContainsKey(id) || Weight(w, id) == 0) continue;
                int lean = LeanNow(w, m, id); if (Math.Sign(lean) == side) continue;
                var parts = new List<(string why, int by)>();
                int own = RawLean(w, m, id, true, parts, yourWay: false) + PlatformLean(bench, def);
                string why = Math.Abs(own) > LineWithin || id == m.TargetId || id == m.ProposerHouseId
                    ? parts.Where(p => Math.Sign(p.by) == -side).OrderByDescending(p => Math.Abs(p.by)).Select(p => p.why).FirstOrDefault() ?? "its own reasons"
                    : FactionSystem.DisciplineOf(w, id, bench, out _) < FactionSystem.Discipline ? $"its head thinks ill of {leader}, and holds the line the less" : "its own reasons";
                list.Add((h, why, Math.Sign(lean)));
            }
        }
        finally { if (had) m.Lines[bench.Id] = was; else m.Lines.Remove(bench.Id); }
        return list;
    }
    private static string BreakSays((House house, string why, int stance) b) => $"{b.house.Name} will {(b.stance == 0 ? "stand aside" : "not follow")}: {b.why}.";
    /// <summary>What setting the line would do, said before it is set: who follows and who will not, with why.</summary>
    public string LineSays(World w, Motion m, Faction bench, int side)
    {
        var breakers = LineBreakers(w, m, bench, side);
        string follow = $"Every house of {Counted.Mid(bench.Name)} whose own lean is within {Counted.Word(LineWithin)} of nought votes {(side > 0 ? "for" : "against")} it, as the line says.";
        string wont = breakers.Count == 0 ? " Every member will follow." : " " + string.Join(" ", breakers.Select(BreakSays));
        return follow + wont + $" A member that votes against the line is marked for it; twice in {Counted.Years(ExpelWithinYears)} and you may expel it. It costs {LineInfluence} influence.";
    }
    public string? LineRefusal(World w, Character? actor, Motion? m, int side)
    {
        if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (FactionSystem.Of(w, house.Id) is not { } bench || bench.LeaderHouseId != house.Id) return "only a bench's leader sets its line";
        if (m == null || !m.Open || m.Vetoed) return "no such motion before the Senate";
        if (side is not (1 or -1)) return "a line is for or against";
        if (m.Lines.TryGetValue(bench.Id, out int now) && now == side) return $"the line is set {(side > 0 ? "for" : "against")} it already";
        return w.PoolsFor(actor.Id).Influence >= LineInfluence ? null : $"needs {LineInfluence} influence";
    }
    public void SetLine(World w, Character actor, Motion m, int side)
    {
        var bench = FactionSystem.Of(w, actor.HouseId)!; w.PoolsFor(actor.Id).Influence -= LineInfluence; m.Lines[bench.Id] = side;
        var breakers = LineBreakers(w, m, bench, side);
        w.Log($"{w.House(actor.HouseId)?.Name}, leading {Counted.Mid(bench.Name)}, set the bench's line {(side > 0 ? "for" : "against")} {Counted.Lower(Counted.The(_motions.Def(m.Kind)?.Name ?? "the motion"))}.");
        if (actor.Id == w.ProtagonistId)
            w.Tell("info", $"You set {Counted.Mid(Counted.Whose(bench.Name))} line {(side > 0 ? "for" : "against")} it." + (breakers.Count == 0 ? " Every member follows." : " " + string.Join(" ", breakers.Select(BreakSays))), "senate:chamber");
    }
    /// <summary>At the count: each member that voted against the line its leader set is marked (the last time and the one before).</summary>
    internal static void MarkLineBreaks(World w, Motion m)
    {
        foreach (var (benchId, line) in m.Lines.Where(kv => kv.Value != 0))
            if (w.Factions.FirstOrDefault(f => f.Id == benchId) is { } bench)
                foreach (var id in bench.Members.Where(id => id != bench.LeaderHouseId && m.Votes.GetValueOrDefault(id) == -line))
                { w.WorldCounters[LineBrokePrevKey(id)] = w.Counter(LineBrokeLastKey(id)); w.WorldCounters[LineBrokeLastKey(id)] = w.Turn; }
    }
    /// <summary>Whether a house has voted against its bench's line twice within <see cref="ExpelWithinYears"/>.</summary>
    public static bool BrokeTwice(World w, string houseId) => w.Counter(LineBrokePrevKey(houseId)) > 0 && w.Turn - w.Counter(LineBrokePrevKey(houseId)) <= ExpelWithinYears;

    public static string? ExpelRefusal(World w, Character? actor, string houseId)
    {
        if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (FactionSystem.Of(w, house.Id) is not { } bench || bench.LeaderHouseId != house.Id) return "only a bench's leader expels a house from it";
        if (houseId == house.Id || !bench.Members.Contains(houseId)) return "it does not sit on your bench";
        if (!BrokeTwice(w, houseId)) return $"only a house that has voted against the bench's line twice in {Counted.Years(ExpelWithinYears)} may be expelled";
        return w.PoolsFor(actor.Id).Influence >= ExpelInfluence ? null : $"needs {ExpelInfluence} influence";
    }
    public string ExpelSays(World w, Faction bench, House them) =>
        $"{them.Name} leaves {Counted.Mid(bench.Name)}, and its {Counted.Seats(Weight(w, them.Id))} with it. Its head thinks {ExpelledRegard} the worse of you. "
        + $"The other houses of the bench see it done: those that kept the line think {ExpelSeenRegard} the better of you, those that have broken it too, {ExpelSeenRegard} the worse. It costs {ExpelInfluence} influence.";
    public static void Expel(World w, Character actor, House them)
    {
        var bench = FactionSystem.Of(w, actor.HouseId)!; w.PoolsFor(actor.Id).Influence -= ExpelInfluence; bench.Members.Remove(them.Id);
        RegardBook.Move(w, Economy.HeadOf(w, them), actor, -ExpelledRegard, RegardBook.Bench, deed: $"Expelled us from {bench.Name}, year {w.Turn}.");
        foreach (var id in bench.Members.Where(id => id != actor.HouseId).OrderBy(id => id, StringComparer.Ordinal))
            if (w.House(id) is { } mate) RegardBook.Move(w, Economy.HeadOf(w, mate), actor, w.Counter(LineBrokeLastKey(id)) > 0 ? -ExpelSeenRegard : ExpelSeenRegard, RegardBook.Bench);
        w.WorldCounters.Remove(LineBrokeLastKey(them.Id)); w.WorldCounters.Remove(LineBrokePrevKey(them.Id));
        w.Log($"{w.House(actor.HouseId)?.Name} expelled {them.Name} from {bench.Name}, for voting against its line.");
        if (actor.Id == w.ProtagonistId) w.Tell("info", $"{them.Name} is expelled from {bench.Name}. Its head thinks {ExpelledRegard} the worse of you.", "houses", them.Id);
    }

    /// <summary>The bench's nominee for consul, named by its leader among its houses (C-24): read by ElectionSystem.Nominees while it is eligible.</summary>
    public static string NomineeFlag(string benchId) => "bench_nominee:" + benchId + ":";
    public static string? NamedNominee(World w, Faction bench) => w.WorldFlags.FirstOrDefault(f => f.StartsWith(NomineeFlag(bench.Id), StringComparison.Ordinal)) is { } f ? f[NomineeFlag(bench.Id).Length..] : null;
    /// <summary>What a passed-over house's head thinks the worse of the leader who named another.</summary>
    public const int PassedOverRegard = 4;
    public string? NomineeRefusal(World w, Character? actor, string houseId)
    {
        if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (FactionSystem.Of(w, house.Id) is not { } bench || bench.LeaderHouseId != house.Id) return "only a bench's leader names its nominee";
        if (houseId == house.Id) return "your own house stands by your own word, on the Offices tab";
        if (!bench.Members.Contains(houseId)) return "it does not sit on your bench";
        if (!ElectionSystem.Eligible(w, _offices, houseId)) return "no one of that house may stand for consul now";
        return NamedNominee(w, bench) == houseId ? "it is the bench's nominee already" : null;
    }
    /// <summary>The members the bench would have put forward before the one named: the eligible houses weightier than it, each of whose
    /// heads thinks <see cref="PassedOverRegard"/> the worse of the leader.</summary>
    public List<House> PassedOver(World w, Faction bench, string named) =>
        bench.Members.Where(id => id != named && id != bench.LeaderHouseId && ElectionSystem.Eligible(w, _offices, id) && Weight(w, id) > Weight(w, named))
            .OrderByDescending(id => Weight(w, id)).ThenBy(id => id, StringComparer.Ordinal).Select(id => w.House(id)).OfType<House>().ToList();
    public string NomineeSays(World w, Faction bench, House named)
    {
        var passed = PassedOver(w, bench, named.Id);
        return $"{named.Name} is {bench.Name}'s nominee for consul at the next election, while it may stand. "
            + (passed.Count == 0 ? "No weightier house of the bench is passed over." : $"Passed over, {SenateSystem.AndList(passed.Select(p => p.Name).ToList())}: each head thinks {PassedOverRegard} the worse of you.");
    }
    public void NameNominee(World w, Character actor, House named)
    {
        var bench = FactionSystem.Of(w, actor.HouseId)!;
        foreach (var p in PassedOver(w, bench, named.Id)) RegardBook.Move(w, Economy.HeadOf(w, p), actor, -PassedOverRegard, RegardBook.Election, deed: $"Passed us over for the bench's nomination, year {w.Turn}.");
        w.WorldFlags.RemoveWhere(f => f.StartsWith(NomineeFlag(bench.Id), StringComparison.Ordinal)); w.WorldFlags.Add(NomineeFlag(bench.Id) + named.Id);
        w.Log($"{w.House(actor.HouseId)?.Name}, leading {bench.Name}, named {named.Name} the bench's nominee for consul.");
        if (actor.Id == w.ProtagonistId) w.Tell("info", NomineeSays(w, bench, named), "senate:offices", named.Id);
    }

    // ------------------------------------------------------------------ the embargo (C-27)

    /// <summary>What an embargo stops, from its rules: the one list the Senate's "if it carries" line and the Exchange say (K-08 reads it too).</summary>
    public static readonly string[] EmbargoStops =
    {
        "it may not buy or sell goods on the exchanges",
        "its standing orders on the exchanges wait until it lifts",   // the Exchange's card says it too (K-08)
        "it may not buy or sell shares on the Exchange",
        "no house of the Reach trades with it, and its standing trade deals are held",
        "its buildings earn half their coin, its factors unable to sell",
    };
    /// <summary>What an embargo leaves alone, said beside what it stops.</summary>
    public const string EmbargoLeaves = "the dividends on the shares it holds, its fleets and the pay of its hired ships go on as before";
    public static string EmbargoSays(int years) => $"for {Counted.Years(years)} the house named: {string.Join("; ", EmbargoStops)}. Still, {EmbargoLeaves}";
    public const string LiftKind = "lift_embargo";
    public static string EmbargoByFlag(string houseId) => "embargo_by:" + houseId + ":";
    /// <summary>The house that moved the embargo on a house, while it stands.</summary>
    public static string? EmbargoBy(World w, string houseId) => !Embargoed(w, houseId) ? null : w.WorldFlags.FirstOrDefault(f => f.StartsWith(EmbargoByFlag(houseId), StringComparison.Ordinal)) is { } f ? f[EmbargoByFlag(houseId).Length..] : null;
    public static int EmbargoLeft(World w, string houseId) => Math.Max(0, w.Counter("embargo:" + houseId) - w.Turn);
    /// <summary>What the house that moved an embargo asks to move its lifting itself: more for the years left, for a mover that thinks ill of
    /// the embargoed house, and for a rich one; less for one that thinks well of it.</summary>
    public static int BuyOffPrice(World w, House embargoed, House mover)
    {
        int regard = Economy.HeadOf(w, mover) is { } mh && Economy.HeadOf(w, embargoed) is { } eh ? w.GetRelationship(mh.Id, eh.Id)?.Disposition ?? 0 : 0;
        int price = 20 + 6 * EmbargoLeft(w, embargoed.Id) - regard / 3 + Math.Min(30, Math.Max(0, mover.Treasury.Credits) / 20);   // in hundreds, as a treasury keeps them: a few bought votes' worth
        return Math.Clamp(price / 5 * 5, 10, 150);
    }
    public string? BuyOffRefusal(World w, Character? actor)
    {
        if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (!Embargoed(w, house.Id)) return "no embargo lies on your house";
        if (EmbargoBy(w, house.Id) is not { } byId || w.House(byId) is not { } by || Economy.HeadOf(w, by) is null) return "the house that moved it is no more: move its lifting yourself";
        if (w.Motions.Any(x => x.Open && x.Kind == LiftKind && x.TargetId == house.Id)) return "its lifting is before the Senate already";
        if (!MayPropose(w, by.Id) || Commands.ProposeMotionCommand.Barred(w, by, this) is not null) return $"{by.Name} may not move a motion now";
        int price = BuyOffPrice(w, house, by);
        return house.Treasury.Credits >= price ? null : $"needs {Money.Show(price)}: the treasury holds {Money.Held(house.Treasury)}";
    }
    public Motion BuyOff(World w, Character actor)
    {
        var house = w.House(actor.HouseId)!; var by = w.House(EmbargoBy(w, house.Id)!)!; int price = BuyOffPrice(w, house, by);
        house.Treasury.Credits -= price; by.Treasury.Credits += price; w.WorldCounters["embargoes_bought_off"] = w.Counter("embargoes_bought_off") + 1;
        var m = Add(w, by.Id, LiftKind, house.Id); m.MovedFor = house.Id;
        w.Log($"{by.Name}, paid {Money.Show(price)} by {house.Name}, moved that the Senate lift the embargo it moved on it.");
        if (actor.Id == w.ProtagonistId) w.Tell("info", $"{by.Name} takes {Money.Show(price)} and moves the lifting of its embargo on your house itself. It is voted at the end of next year.", "senate:chamber", by.Id);
        return m;
    }

    // ------------------------------------------------------------------ a committee's chair (C-26)

    public const string CommitteeHold = "committee_hold", CommitteeFirst = "committee_first";
    public const int CommitteeInfluence = 1;
    /// <summary>What holding a motion over, or bringing it on first, does, said before it is done.</summary>
    public static string CommitteeSays(string committee, string what) => what == CommitteeHold
        ? $"As chair of {LadderSystem.CommitteeName(committee)}: it is not voted this year, but at the end of next. Once a year, for {CommitteeInfluence} influence. Whoever moved it thinks {-LadderSystem.HeldRegard} the worse of you; a house it names, {LadderSystem.SparedRegard} the better."
        : $"As chair of {LadderSystem.CommitteeName(committee)}: it is counted first at the year's end, before the other motions; what it carries, and the regard its count moves, are in force when the next is counted. Once a year, for {CommitteeInfluence} influence.";
    private static string CommitteeActedKey(string houseId) => "committee_acted_in:" + houseId;
    /// <summary>The committee whose chair the house holds, whose field the motion is in, or null.</summary>
    public string? ChairsFor(World w, string houseId, Motion m) =>
        _motions.Def(m.Kind) is { } def ? LadderSystem.Committees.FirstOrDefault(c => LadderSystem.ChairOf(w, c)?.Id == houseId && LadderSystem.IsBusinessOf(c, def.Interest)) : null;
    public string? CommitteeRefusal(World w, Character? actor, Motion? m, string what)
    {
        if (actor?.Alive != true || w.House(actor.HouseId) is not { } house) return "no house";
        if (m == null || !m.Open || m.Vetoed) return "no such motion before the Senate";
        if (ChairsFor(w, house.Id, m) is null) return "only the chair of the committee whose field it is in";
        if (w.Counter(CommitteeActedKey(house.Id)) == w.Turn) return "the chair has ordered its committee's business once this year";
        if (what == CommitteeHold)
        {
            if (m.HeldOver) return "it has been held over once already, and must be reached";
            if (m.ProposedTurn >= w.Turn) return "it is not to be reached this year in any case";
        }
        else if (what == CommitteeFirst)
        {
            if (m.First) return "it is brought on first already";
            if (!Docket(w).Any(x => x.Id != m.Id && x.ProposedTurn < w.Turn) || m.ProposedTurn >= w.Turn) return "nothing else is counted with it this year";
        }
        else return "not a thing the chair does";
        return w.PoolsFor(actor.Id).Influence >= CommitteeInfluence ? null : $"needs {CommitteeInfluence} influence";
    }
    public void CommitteeAct(World w, Character actor, Motion m, string what)
    {
        string committee = ChairsFor(w, actor.HouseId, m)!; w.PoolsFor(actor.Id).Influence -= CommitteeInfluence; w.WorldCounters[CommitteeActedKey(actor.HouseId)] = w.Turn;
        string name = Counted.Lower(Counted.The(_motions.Def(m.Kind)?.Name ?? "the motion"));
        if (what == CommitteeHold) LadderSystem.HoldOver(w, m, w.House(actor.HouseId));   // as the Speaker's hold: the mover thinks the worse of the chair, a house it names the better
        else m.First = true;
        string said = what == CommitteeHold ? $"holds {name} over in {LadderSystem.CommitteeName(committee)}: it is not voted this year" : $"brings {name} on first: it is counted before the other on the docket";
        w.Log($"{w.House(actor.HouseId)?.Name}, in the chair, {said}.");
        if (actor.Id == w.ProtagonistId) w.Tell("info", $"As chair, you {said}.", "senate:chamber");
        w.WorldCounters["committee_chair_acts"] = w.Counter("committee_chair_acts") + 1;
    }
}
