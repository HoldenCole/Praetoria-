using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The consulship (docs/REPUBLIC.md, stage 2). Every <see cref="Every"/> turns the Senate elects the two consuls — the elected offices of
/// <c>content/senate/offices.json</c>. Each party nominates its weightiest member with a qualified candidate who was not consul last term;
/// the player may <b>stand</b> (StandForConsulCommand) and runs as their party's nominee, or alone. Every house's weight goes to its party's
/// nominee; a house with no party votes for the nominee its head likes best. The two highest tallies take the senior and junior chairs. A
/// consul may <b>veto</b> one open motion a term (VetoCommand; rival consuls veto what strikes at their house or their party). Flags:
/// <c>election_near</c>, <c>election_held</c>, <c>consul_elected</c>, <c>consul_lost</c>, <c>vetoed_mine</c>; counters <c>elections</c>,
/// <c>consul_term:&lt;house&gt;</c> (the turn last elected), <c>veto_used:&lt;house&gt;</c> (the turn of the last veto).
/// </summary>
public static class ElectionSystem
{
    public const int Every = 10, StandInfluence = 2;
    public static readonly string[] TurnFlags = { "election_held", "consul_elected", "consul_lost", "vetoed_mine", CourtFlag };
    public static string StandFlag(string houseId) => "stands_for_consul:" + houseId;
    public const string OwedKey = "election_owed";
    /// <summary>Every tenth year, or the year after emergency powers under which one fell due are laid down. Never while they run.</summary>
    public static bool Due(World w)
    {
        if (w.Turn <= 0 || w.Era == "imperium") return false;
        if (w.Emergency is { } e && e.Terms != ConsulSystem.Narrow) { if (w.Turn % Every == 0) e.SkippedElection = true; return false; }   // on the short terms the Senate keeps its elections (D-01)
        return w.Turn % Every == 0 || w.Counter(OwedKey) > 0;
    }
    /// <summary>For a screen, in the year being played: years until the consuls are elected. Nought in the year it is held at the end of.</summary>
    public static int CountIn(World w) => (Every - w.Turn % Every) % Every;
    public static int NextIn(World w) => w.Turn % Every == 0 ? Every : Every - w.Turn % Every;
    public static IEnumerable<OfficeDef> ConsulOffices(OfficeCatalog offices) => offices.Defs.Where(d => d.Elected).OrderByDescending(d => d.Weight).ThenBy(d => d.Id, StringComparer.Ordinal);
    public static bool IsConsul(World w, OfficeCatalog offices, string houseId) => ConsulOffices(offices).Any(d => OfficeSystem.Holds(w, houseId, d.Id));
    /// <summary>Eligible: a qualified member for the office, and not elected at the last election.</summary>
    public static bool Eligible(World w, OfficeCatalog offices, string houseId) =>
        !CaesarSystem.Enemy(w, houseId) && !SenateSystem.Censured(w, houseId) && PolitySystem.InReach(w, houseId) && (!World.Outsider(houseId) && w.House(houseId) != null && ConsulOffices(offices).FirstOrDefault() is { } d && OfficeSystem.Candidate(w, d, houseId) != null && w.Turn - w.Counter("consul_term:" + houseId) >= Every * 2 - 1 || (w.Counter("consul_term:" + houseId) == 0 && !World.Outsider(houseId) && w.House(houseId) != null && ConsulOffices(offices).FirstOrDefault() is { } d2 && OfficeSystem.Candidate(w, d2, houseId) != null));

    /// <summary>The nominees as they stand: one a party (the weightiest eligible member, or the player if standing), plus the player alone if unaffiliated and standing.</summary>
    public static List<(string houseId, string? partyId)> Nominees(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        var list = new List<(string, string?)>(); var mine = w.Protagonist?.HouseId;
        bool mineStands = mine != null && w.HasFlag(StandFlag(mine)) && Eligible(w, offices, mine);
        foreach (var f in w.Factions.OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            // the player's house, standing, is its bench's nominee only if the bench will have it (see BenchContest); otherwise the
            // weightiest eligible member is, as when the player does not stand. A house that has pledged its seats to the player's,
            // standing, does not stand against it, on its own bench or any other (AskAbove: "they are counted for you")
            bool mineHere = mineStands && f.Members.Contains(mine!);
            // a nominee its leader named, while it may stand (persona playtest, round 2, C-24)
            string? named = SenateSystem.NamedNominee(w, f) is { } nn && f.Members.Contains(nn) && Eligible(w, offices, nn) && !(mineStands && PledgedTo(w, nn) == mine) ? nn : null;
            string? pick = mineHere && BenchContest(w, offices, weight, f) is { won: true } ? mine
                : named ?? f.Members.Where(h => Eligible(w, offices, h) && h != mine && !(mineStands && PledgedTo(w, h) == mine)).OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault();
            if (pick != null) list.Add((pick, f.Id));
        }
        if (mine != null && w.HasFlag(StandFlag(mine)) && Eligible(w, offices, mine) && !list.Any(x => x.Item1 == mine)) list.Add((mine, null));
        return list;
    }

    // ---------------- the nomination inside a bench (docs/PLAYTHROUGH.md, Medium, The Senate, P87) ----------------

    /// <summary>How the bench stands between the player's house, which has declared, and the member it would otherwise put forward.
    /// A bench's leader is its nominee when they stand. Otherwise each other member backs whichever of the two its head thinks
    /// the better of (the weightier, where it thinks the same of both), with its seats; each of the two has its own. The player's
    /// house is the nominee if it has at least as many seats of the bench behind it. Null where there is no contest: the player's
    /// house is not of the bench, or nobody else of it could stand.</summary>
    public static (bool won, string rivalId, int mine, int rival, List<string> forMine, List<string> forRival)? BenchContest(World w, OfficeCatalog offices, Func<string, int> weight, Faction f)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || !f.Members.Contains(mine)) return null;
        // (a member who has pledged its seats to the player's house does not stand against it, and backs it)
        string? rival = f.Members.Where(h => h != mine && Eligible(w, offices, h) && PledgedTo(w, h) != mine).OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault();
        if (rival == null) return (true, "", weight(mine), 0, new(), new());
        var forMine = new List<string>(); var forRival = new List<string>(); int a = weight(mine), b = weight(rival);
        if (f.LeaderHouseId == mine) return (true, rival, a, b, forMine, forRival);
        foreach (var x in BenchBackers(w, f, mine, rival, weight, offices))
            if (x.ForMine) { forMine.Add(x.HouseId); a += x.Seats; } else { forRival.Add(x.HouseId); b += x.Seats; }
        return (a >= b, rival, a, b, forMine, forRival);
    }

    /// <summary>One member of the bench in the nomination (persona playtest, round 1, C-05): its seats, whom it backs, what its head
    /// thinks of each of the two, and why, in words.</summary>
    public sealed record BenchBacker(string HouseId, int Seats, bool ForMine, int ToMine, int ToRival, bool Pledged, string Why, bool Abler = false);

    /// <summary>Every other member of the bench in the nomination between the player's house and <paramref name="rival"/>, and whom
    /// it backs by the rule <see cref="BenchContest"/> counts: a pledge to the player's house, else whichever of the two its head thinks
    /// the better of, else the weightier.</summary>
    public static List<BenchBacker> BenchBackers(World w, Faction f, string mine, string rival, Func<string, int> weight, OfficeCatalog? offices = null)
    {
        var myHead = w.House(mine) is { } mh ? Economy.HeadOf(w, mh) : null; var rivalHead = w.House(rival) is { } rh ? Economy.HeadOf(w, rh) : null;
        string rn = w.House(rival)?.Name ?? rival; bool mineHeavier = weight(mine) >= weight(rival);
        // who each would put up, for their merit: a member backs one much the abler of the two, whatever it thinks of them otherwise (docs/LADDER.md, "Merit, and the abler candidate")
        var consul = offices != null ? ConsulOffices(offices).FirstOrDefault() : null;
        var myMan = consul != null ? OfficeSystem.Candidate(w, consul, mine, evenAway: true) : null; var rivalMan = consul != null ? OfficeSystem.Candidate(w, consul, rival, evenAway: true) : null;
        var list = new List<BenchBacker>();
        foreach (var m in f.Members.Where(m => m != mine && m != rival).OrderBy(m => m, StringComparer.Ordinal))
        {
            var hm = w.House(m); var head = hm != null ? Economy.HeadOf(w, hm) : null; if (head == null) continue;
            int toMine = myHead != null ? w.GetRelationship(head.Id, myHead.Id)?.Disposition ?? 0 : 0, toRival = rivalHead != null ? w.GetRelationship(head.Id, rivalHead.Id)?.Disposition ?? 0 : 0;
            bool pledged = PledgedTo(w, m) == mine;
            var abler = myMan != null && rivalMan != null ? LadderSystem.AblerThan(w, hm!, LadderSystem.Merit(myMan) >= LadderSystem.Merit(rivalMan) ? rivalMan : myMan, new[] { myMan, rivalMan }) : null;
            bool mineIt = pledged || (abler != null ? abler.HouseId == mine : toMine > toRival || (toMine == toRival && mineHeavier));
            string why = pledged ? "it has pledged its seats to you"
                : abler != null ? LadderSystem.AblerSays(w, abler, abler.HouseId == mine ? rivalMan! : myMan!)
                : toMine > toRival ? $"its head thinks better of you ({Presentation.Regard.Signed(toMine)}) than of {rn} ({Presentation.Regard.Signed(toRival)})"
                : toMine < toRival ? $"its head thinks better of {rn} ({Presentation.Regard.Signed(toRival)}) than of you ({Presentation.Regard.Signed(toMine)})"
                : $"its head thinks the same of you both ({Presentation.Regard.Signed(toMine)}), and backs the weightier: {(mineHeavier ? "you" : rn)}";
            list.Add(new BenchBacker(m, weight(m), mineIt, toMine, toRival, pledged, why, !pledged && abler != null));
        }
        return list;
    }

    /// <summary>The bench's backing as the year opened, kept so that a change can be said ("House Meridian came over to you"): for each
    /// member, the side it backed (1 you, 2 the rival) and its head's regard of you less its regard of the rival. Written at the end of
    /// each year's Senate step for the player's bench; cleared when there is no contest.</summary>
    public const string BenchSidePrefix = "bench_side:", BenchMarginPrefix = "bench_margin:", BenchRivalPrefix = "bench_rival:";
    public static void NoteBench(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(BenchSidePrefix, StringComparison.Ordinal) || k.StartsWith(BenchMarginPrefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        w.WorldFlags.RemoveWhere(x => x.StartsWith(BenchRivalPrefix, StringComparison.Ordinal));
        var mine = w.Protagonist?.HouseId; if (mine == null || FactionSystem.Of(w, mine) is not { } f || f.LeaderHouseId == mine) return;
        if (BenchContest(w, offices, weight, f) is not { rivalId.Length: > 0 } bc) return;
        w.WorldFlags.Add(BenchRivalPrefix + bc.rivalId);
        foreach (var x in BenchBackers(w, f, mine, bc.rivalId, weight, offices)) { w.WorldCounters[BenchSidePrefix + x.HouseId] = x.ForMine ? 1 : 2; w.WorldCounters[BenchMarginPrefix + x.HouseId] = x.ToMine - x.ToRival; }
    }

    /// <summary>What has changed in the bench's backing since the year opened, in words, and the seats that moved (positive toward the
    /// player's house): "House Meridian came over to you (its head thinks 3 the better of you against House Varga than it did)".
    /// Nothing when the rival is not the one the year opened with.</summary>
    public static (List<string> lines, int seats) BenchChanges(World w, string rival, IReadOnlyList<BenchBacker> now)
    {
        var lines = new List<string>(); int seats = 0;
        if (!w.WorldFlags.Contains(BenchRivalPrefix + rival)) return (lines, 0);
        string rn = w.House(rival)?.Name ?? rival;
        foreach (var x in now)
        {
            int was = w.Counter(BenchSidePrefix + x.HouseId); if (was == 0 || (was == 1) == x.ForMine) continue;
            int moved = (x.ToMine - x.ToRival) - w.Counter(BenchMarginPrefix + x.HouseId); string name = w.House(x.HouseId)?.Name ?? x.HouseId;
            string because = x.Pledged ? "it pledged its seats to you" : x.Abler ? x.Why : moved != 0 ? $"its head thinks {Math.Abs(moved)} the {(moved > 0 ? "better" : "worse")} of you against {rn} than it did" : "the weightier of you two changed";
            lines.Add($"{name} {(x.ForMine ? "came over to you" : "went over to " + rn)} with {Counted.Seats(x.Seats)} ({because})");
            seats += x.ForMine ? x.Seats : -x.Seats;
        }
        return (lines, seats);
    }

    // ---------------- a pledge of votes (docs/PLAYTHROUGH.md, Medium, The Senate, P59) ----------------
    // A house that is not standing may pledge its seats to a nominee: they are counted for that nominee, whatever its bench or its
    // patron would have had. The nominee's head thinks the better of the house at once, and if the nominee is elected with the
    // pledge kept, owes it a favour. Pledging away from the house's own bench is seen by the bench's nominee. A pledge may be
    // taken back before the count, at a cost with the one it was given to.

    public const string PledgePrefix = "consul_pledge:";
    public const int PledgeRegard = 8, UnpledgeRegard = 10, BenchSlight = 5;
    /// <summary>The nominee a house has pledged its seats to, or null.</summary>
    public static string? PledgedTo(World w, string houseId)
    {
        string lead = PledgePrefix + houseId + ">";
        foreach (var f in w.WorldFlags) if (f.StartsWith(lead, StringComparison.Ordinal)) return f[lead.Length..];
        return null;
    }
    public static string? PledgeRefusal(World w, OfficeCatalog offices, Func<string, int> weight, House? by, string toId)
    {
        if (by == null || World.Outsider(by.Id)) return "no house";
        string? now = PledgedTo(w, by.Id);
        if (toId.Length == 0) return now != null ? null : "you have pledged your seats to nobody";
        if (w.HasFlag(StandFlag(by.Id))) return "you are standing yourself: your seats are your own";
        var to = w.House(toId); if (to == null || toId == by.Id) return "no such nominee";
        if (!Nominees(w, offices, weight).Any(n => n.houseId == toId)) return $"{to.Name} is not standing";
        if (now == toId) return "your seats are pledged to them already";
        if (now != null) return $"your seats are pledged to {w.House(now)?.Name ?? "another"}: take that back first";
        return w.AtWar(by.Id, toId) ? "you are at war with them" : null;
    }
    private static void Think(World w, string ofHouseId, string aboutHouseId, int by)
    {
        var a = w.House(ofHouseId) is { } ha ? Economy.HeadOf(w, ha) : null; var b = w.House(aboutHouseId) is { } hb ? Economy.HeadOf(w, hb) : null;
        if (a == null || b == null || a.Id == b.Id) return; RegardBook.Move(w, a.Id, b.Id, by, RegardBook.Election);
    }
    /// <summary>The nominee of a house's own bench, if it has one and it is another house.</summary>
    public static string? BenchNominee(World w, OfficeCatalog offices, Func<string, int> weight, string houseId) =>
        FactionSystem.Of(w, houseId) is { } bench && Nominees(w, offices, weight).FirstOrDefault(n => n.partyId == bench.Id).houseId is { } pick && pick != houseId ? pick : null;
    /// <summary>What a pledge to them would do, said before it is given.</summary>
    public static string PledgeSays(World w, OfficeCatalog offices, Func<string, int> weight, House by, string toId)
    {
        var to = w.House(toId); string? own = BenchNominee(w, offices, weight, by.Id);
        return $"Your {Counted.Seats(weight(by.Id))} {Counted.Are(weight(by.Id))} counted for {to?.Name}, whatever your bench or your patron would have had. Its head thinks {PledgeRegard} the better of you now, and owes you a favour if it is elected with your pledge kept."
            + (own != null && own != toId ? $" {w.House(own)?.Name}, whom your bench puts forward, thinks {BenchSlight} the worse of you for it." : "")
            + $" Taken back before the count, its head thinks {UnpledgeRegard} the worse of you.";
    }
    /// <summary>Pledge the house's seats to a nominee, or (empty) take the pledge back.</summary>
    public static void Pledge(World w, OfficeCatalog offices, Func<string, int> weight, House by, string toId)
    {
        string? now = PledgedTo(w, by.Id);
        if (toId.Length == 0)
        {
            if (now == null) return; w.WorldFlags.Remove(PledgePrefix + by.Id + ">" + now); Think(w, now, by.Id, -UnpledgeRegard);
            w.Log($"{by.Name} took back the seats it had pledged to {w.House(now)?.Name}."); return;
        }
        string? own = BenchNominee(w, offices, weight, by.Id);
        w.WorldFlags.Add(PledgePrefix + by.Id + ">" + toId); Think(w, toId, by.Id, PledgeRegard);
        if (own != null && own != toId) Think(w, own, by.Id, -BenchSlight);
        w.WorldCounters["consul_pledges"] = w.Counter("consul_pledges") + 1;
        w.Log($"{by.Name} pledged its seats to {w.House(toId)?.Name} for the consulship.");
    }

    /// <summary>Who stands for each nominee house at the count: the one <see cref="OfficeSystem.Candidate"/> would seat.</summary>
    public static Dictionary<string, Character?> StandsFor(World w, OfficeCatalog offices, List<(string houseId, string? partyId)> nominees)
    {
        var consul = ConsulOffices(offices).FirstOrDefault();
        return nominees.DistinctBy(n => n.houseId).ToDictionary(n => n.houseId, n => consul != null ? OfficeSystem.Candidate(w, consul, n.houseId) : null);
    }

    /// <summary>One house's vote at the consuls' count, and why where it went to one much the abler (docs/LADDER.md, "Merit, and the abler
    /// candidate"): its own nominee; else the one it pledged its seats to; else its patron; else its party's nominee; else the nominee its
    /// head likes best (ties by weight). Bound only by its party (not leading it) or by liking, a house goes to a nominee much the abler
    /// (<see cref="LadderSystem.AblerThan"/>).</summary>
    public static (string? vote, string? abler) VoteOf(World w, Func<string, int> weight, List<(string houseId, string? partyId)> nominees, Dictionary<string, Character?> who, House h)
    {
        if (nominees.Any(n => n.houseId == h.Id)) return (h.Id, null);
        if (PledgedTo(w, h.Id) is { } pledged && nominees.Any(n => n.houseId == pledged)) return (pledged, null);   // a pledge of its seats, kept
        if (h.PatronId.Length > 0 && nominees.Any(n => n.houseId == h.PatronId)) return (h.PatronId, null);   // a client votes for the patron, whatever the party says
        var party = FactionSystem.Of(w, h.Id); string? vote = party != null ? nominees.FirstOrDefault(n => n.partyId == party.Id).houseId : null;
        bool leads = party != null && party.LeaderHouseId == h.Id && vote != null;
        if (vote == null && nominees.Count > 0)
        {
            var head = Economy.HeadOf(w, h);
            vote = nominees.OrderByDescending(n => head != null && w.House(n.houseId) is { } nh && Economy.HeadOf(w, nh) is { } nhead ? w.GetRelationship(head.Id, nhead.Id)?.Disposition ?? 0 : 0).ThenByDescending(n => weight(n.houseId)).ThenBy(n => n.houseId, StringComparer.Ordinal).First().houseId;
        }
        if (vote == null || leads || who.GetValueOrDefault(vote) is not { } bound) return (vote, null);
        var abler = LadderSystem.AblerThan(w, h, bound, who.Values.Where(c => c != null).Select(c => c!));
        return abler != null ? (abler.HouseId, LadderSystem.AblerSays(w, abler, bound)) : (vote, null);
    }

    /// <summary>The houses that would leave the one they would have had for this nominee house's candidate, much the abler, and why: for the
    /// Offices tab (and the count's word on it).</summary>
    public static List<(string houseId, int seats, string why)> DrawnBy(World w, OfficeCatalog offices, Func<string, int> weight, string nomineeHouseId)
    {
        var list = new List<(string, int, string)>(); var nominees = Nominees(w, offices, weight); if (!nominees.Any(n => n.houseId == nomineeHouseId)) return list;
        var who = StandsFor(w, offices, nominees);
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderByDescending(h => weight(h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal))
            if (VoteOf(w, weight, nominees, who, h) is { vote: { } v, abler: { } why } && v == nomineeHouseId) list.Add((h.Id, weight(h.Id), why));
        return list;
    }

    /// <summary>Each house's weight to the nominee it votes for (<see cref="VoteOf"/>), and each nominee's candidate's own merit
    /// (<see cref="LadderSystem.Merit"/>), as at the ladder's count; then the canvass, a scandal, old ties and the Senate's years.</summary>
    public static Dictionary<string, int> Tally(World w, OfficeCatalog offices, Func<string, int> weight, List<(string houseId, string? partyId)> nominees)
    {
        var tally = nominees.ToDictionary(n => n.houseId, _ => 0); var who = StandsFor(w, offices, nominees);
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)))
            if (VoteOf(w, weight, nominees, who, h).vote is { } vote) tally[vote] = tally.GetValueOrDefault(vote) + weight(h.Id);
        foreach (var n in nominees) tally[n.houseId] = tally.GetValueOrDefault(n.houseId) + (who.GetValueOrDefault(n.houseId) is { } c ? LadderSystem.Merit(c) : 0)   // the candidate's own merit, as at the ladder's count
            + w.Counter(OrderSystem.CanvassKey(n.houseId)) - LadderSystem.TaintCost(w, n.houseId, "consul") + LifeSystem.TieVotes(w, n.houseId) + (w.Protagonist is { Alive: true } me && me.HouseId == n.houseId ? LadderSystem.AttendanceVotes(w, me) : 0);   // coin spent on the voters in the nominee's name; and what a scandal in office costs the house (docs/LADDER.md)
        foreach (var n in nominees) tally[n.houseId] = Math.Max(0, tally[n.houseId]);   // never fewer than none (the playtest of 2026-12, W31)
        return tally;
    }

    /// <summary>What the head of the house the player's took its bench's nomination from thinks the worse of the player (C-17).</summary>
    public const int NominationTakenRegard = 8;
    /// <summary>The house whose bench's nomination for consul the player's house took, at the count, minds it (persona playtest, round 2,
    /// C-17: "took the Optimates' nomination from House Rourke, my husband's house, which said nothing about it"). Not where the player
    /// leads the bench: its nomination is the leader's when it stands.</summary>
    private static void NominationTaken(World w, OfficeCatalog offices, Func<string, int> weight, List<(string houseId, string? partyId)> nominees)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || FactionSystem.Of(w, mine) is not { } bench || bench.LeaderHouseId == mine) return;
        if (!nominees.Any(n => n.houseId == mine && n.partyId == bench.Id)) return;
        if (BenchContest(w, offices, weight, bench) is not { won: true } c || c.rivalId.Length == 0 || w.House(c.rivalId) is not { } passed) return;
        if (Economy.HeadOf(w, passed) is not { } ph || w.House(mine) is not { } me || Economy.HeadOf(w, me) is not { } myHead) return;
        RegardBook.Move(w, ph.Id, myHead.Id, -NominationTakenRegard, RegardBook.Election, deed: $"Took our bench's nomination for consul, year {w.Turn}.");
        w.Tell("info", $"{passed.Name} had looked to stand for {Counted.Mid(bench.Name)} itself: its head thinks {NominationTakenRegard} the worse of you for taking the nomination.", "houses", passed.Id);
    }

    public static void Hold(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        var consuls = ConsulOffices(offices).ToList(); if (consuls.Count == 0) return;
        var mine = w.Protagonist?.HouseId; w.WorldCounters.Remove(OwedKey);
        TermEnds(w, offices);   // a new term: what the last consuls promised the player lapses with their chairs, and the player is told
        var nominees = Nominees(w, offices, weight); var tally = Tally(w, offices, weight, nominees);
        NominationTaken(w, offices, weight, nominees);
        w.WorldFlags.RemoveWhere(f => f.StartsWith("bench_nominee:", StringComparison.Ordinal));   // a named nominee serves for one election
        var winners = tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(consuls.Count).ToList();
        // the count as it stood, every house that stood, for the year in brief ("The count"): read before the chairs change hands
        w.ConsulCounts.Clear();
        foreach (var (hid, votes) in tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal))
        {
            int seat = winners.FindIndex(x => x.Key == hid); var office = seat >= 0 ? consuls[Math.Min(seat, consuls.Count - 1)] : consuls[0];
            var who = OfficeSystem.Candidate(w, office, hid);
            w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, RungId = seat >= 0 ? office.Id : "", Rung = seat >= 0 ? office.Name : "", CharacterId = who?.Id ?? "", Name = who?.Name ?? w.House(hid)?.Name ?? hid, HouseId = hid, Votes = votes, Won = seat >= 0 });
        }
        foreach (var d in consuls) if (OfficeSystem.Holding(w, d.Id) is { } old) { if (old.HouseId == mine) w.WorldFlags.Add("consul_lost"); OfficeSystem.Strip(w, d, "the term ends", false); }
        for (int i = 0; i < winners.Count; i++)
        {
            var who = OfficeSystem.Candidate(w, consuls[i], winners[i].Key); if (who == null) continue;
            OfficeSystem.Grant(w, consuls[i], winners[i].Key, who);
            w.WorldCounters["consul_term:" + winners[i].Key] = w.Turn;
            if (winners[i].Key == mine) { w.WorldFlags.Add("consul_elected"); w.WorldFlags.Remove("consul_lost"); }
        }
        // a pledge kept to one who was elected is a favour owed
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(PledgePrefix, StringComparison.Ordinal)).ToList())
        {
            var parts = f[PledgePrefix.Length..].Split('>'); w.WorldFlags.Remove(f);
            if (parts.Length == 2 && winners.Any(x => x.Key == parts[1]) && w.House(parts[0]) != null && !nominees.Any(n => n.houseId == parts[0])) { WealthSystem.OweFor(w, parts[1], parts[0]); if (parts[0] == mine) w.Tell("good", $"{w.House(parts[1])?.Name} is elected with the seats you pledged, and owes your house a favour.", "senate"); }
            // the one the player pledged to no longer stood at the count: the seats went as the bench or the patron had them, and the pledge lapsed
            else if (parts.Length == 2 && parts[0] == mine && !nominees.Any(n => n.houseId == parts[1]) && w.House(parts[1]) is { } dropped)
                w.Tell("info", $"{dropped.Name} was not standing when the consuls were elected, so the seats you pledged it went as your bench or your patron had them, and it owes you nothing for them.", "senate", dropped.Id);
            // the seats pledged to the player's house, which was not standing at the count: they were never counted for it, so the favour owed for them goes
            else if (parts.Length == 2 && parts[1] == mine && !nominees.Any(n => n.houseId == mine)) Uncounted(w, parts[0], mine, "your house was not standing when the consuls were elected");
        }
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("stands_for_consul:") || f.StartsWith(OfficeSystem.SuffectPrefix, StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f);   // a chair a suffect was owed is filled by the count
        OrderSystem.SweepCanvass(w);
        w.WorldCounters["elections"] = w.Counter("elections") + 1; w.WorldFlags.Add("election_held"); w.WorldCounters["mark:election_held"] = w.Turn;   // marked, so the year's reports of it come in its year (docs/events/votes.md)
        if (winners.Count == 0) w.Log("The Senate sat to elect its consuls, and nobody was standing whom it could elect.");
        else w.Log($"The Senate elected its consuls: {string.Join(", ", winners.Select((kv, i) => $"{w.House(kv.Key)?.Name ?? kv.Key} ({kv.Value}) as {consuls[Math.Min(i, consuls.Count - 1)].Name}"))}.{(nominees.Count > winners.Count ? " Also standing: " + string.Join(", ", tally.Where(kv => winners.All(x => x.Key != kv.Key)).OrderByDescending(kv => kv.Value).Select(kv => $"{w.House(kv.Key)?.Name ?? kv.Key} ({kv.Value})")) + "." : "")}");
    }

    // ---------------- the suffect consul (persona playtest, round 2, D-02) ----------------

    /// <summary>The consuls' chairs left empty by a death in the term, owed a suffect.</summary>
    public static List<OfficeDef> SuffectChairs(World w, OfficeCatalog offices) =>
        ConsulOffices(offices).Where(d => w.HasFlag(OfficeSystem.SuffectPrefix + d.Id) && OfficeSystem.Holding(w, d.Id) == null).ToList();

    /// <summary>At the end of a year that is not the consuls' count, a chair whose consul died in the term is filled: the nominees are
    /// found as for the consulship (no house that sits in the other chair, nor one elected at the last count), counted the same way,
    /// and the first sits out the rest of the term in the chair left empty. The "since" year is this year. A small count, kept for the
    /// year in brief. Not under a throne, nor while emergency powers run (the chair waits for them to be laid down). Each candidate's
    /// coin spent on the voters is spent if they are seated; a loser's still counts at the regular count. A player standing is counted,
    /// and stands still at the regular count if not seated.</summary>
    public static void HoldSuffect(World w, OfficeCatalog offices, Func<string, int> weight)
    {
        if (w.Era == "imperium" || w.Emergency != null) return;
        var chairs = SuffectChairs(w, offices); if (chairs.Count == 0) return;
        var mine = w.Protagonist?.HouseId;
        var sitting = ConsulOffices(offices).Select(d => OfficeSystem.HolderHouse(w, d.Id)).Where(x => x != null).ToHashSet();
        var nominees = Nominees(w, offices, weight).Where(n => !sitting.Contains(n.houseId)).ToList();
        if (nominees.Count == 0) { w.Log("No house could stand to be suffect consul, and the chair stayed empty for another year."); return; }
        var tally = Tally(w, offices, weight, nominees);
        var winners = tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(chairs.Count).ToList();
        w.ConsulCounts.RemoveAll(c => c.Suffect);
        foreach (var (hid, votes) in tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal))
        {
            int seat = winners.FindIndex(x => x.Key == hid); var office = seat >= 0 ? chairs[seat] : chairs[0];
            var who = OfficeSystem.Candidate(w, office, hid);
            w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, RungId = seat >= 0 ? office.Id : "", Rung = seat >= 0 ? office.Name : "", CharacterId = who?.Id ?? "", Name = who?.Name ?? w.House(hid)?.Name ?? hid, HouseId = hid, Votes = votes, Won = seat >= 0, Suffect = true });
        }
        var said = new List<string>();
        for (int i = 0; i < winners.Count; i++)
        {
            var def = chairs[i]; var who = OfficeSystem.Candidate(w, def, winners[i].Key); if (who == null) continue;
            OfficeSystem.Grant(w, def, winners[i].Key, who);
            w.WorldFlags.Remove(OfficeSystem.SuffectPrefix + def.Id);
            w.WorldCounters["consul_term:" + winners[i].Key] = w.Turn - w.Turn % Every;   // a suffect sits out the term, and may not stand at the next count as a consul elected at the last may not
            w.WorldCounters.Remove(OrderSystem.CanvassKey(winners[i].Key));
            w.WorldFlags.Remove(StandFlag(winners[i].Key));
            said.Add($"{who.Name} of {w.House(winners[i].Key)?.Name} as {def.Name}, with {Counted.Figure(winners[i].Value)}");
            if (winners[i].Key == mine) w.Tell("good", $"The Senate elects {(who.Id == w.ProtagonistId ? "you" : who.Name)} suffect {def.Name}, with {Counted.Of(winners[i].Value, "vote")}, to sit out the term.", "senate:offices", who.Id);
        }
        if (said.Count > 0) w.Log($"The Senate elected a suffect consul: {string.Join("; ", said)}.");
    }

    /// <summary>The seats a house pledged to the player's at the player's asking (AskAbove, backing) were never counted for it: the favour
    /// the player's house came to owe for them goes, and the player is told.</summary>
    private static void Uncounted(World w, string backerId, string mine, string why)
    {
        if (w.House(backerId) is not { } backer || !WealthSystem.FavourOwed(w, mine, backerId) || !w.WorldCounters.ContainsKey(AskAbove.AskedKey(backerId, mine))) return;
        w.WorldCounters.Remove(WealthSystem.FavourKey(mine, backerId)); w.WorldCounters.Remove(DealingsSystem.CalledKey(mine, backerId));
        w.Tell("info", $"{why}, so the seats {backer.Name} pledged you were never counted for you, and you owe it nothing for them.", "senate", backerId);
    }
    /// <summary>The consuls will not be elected again: a throne stands (ThroneSystem). The pledges of seats lapse, and a favour the player's
    /// house owed for seats pledged to it goes, with a notice.</summary>
    public static void NoMoreElections(World w)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(PledgePrefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToList())
        {
            var parts = f[PledgePrefix.Length..].Split('>'); w.WorldFlags.Remove(f);
            if (mine != null && parts.Length == 2 && parts[1] == mine) Uncounted(w, parts[0], mine, "A throne stands, and the consuls will not be elected again");
            else if (mine != null && parts.Length == 2 && parts[0] == mine && w.House(parts[1]) is { } to) w.Tell("info", $"A throne stands, and the consuls will not be elected again: the seats you pledged {to.Name} are your own, and it owes you nothing for them.", "senate", to.Id);
        }
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("stands_for_consul:", StringComparison.Ordinal)).ToList()) w.WorldFlags.Remove(f);
    }

    // ---------------- what a consul promises the player (docs/events/votes.md, "Promises", the office group) ----------------
    // Each is a mark on the consul as a person, kept while they hold the chair in this term: a consul at whose table you were seen
    // spares one motion of yours the veto they would have struck it with; a colleague who divided the consulship's business with you
    // neither vetoes your motions nor speaks against them from the chair; the other consul you courted after a veto strikes, once, a
    // motion against your house. Each lapses, with a notice, when the term ends, when the consul leaves the chair, or when the two
    // houses are at war. RNG-free.

    /// <summary>A consul at whose table the player was seen at the start of the term (the_consul_elects_feast): once in the term they
    /// let a motion of the player's house stand that they would have struck with the veto.</summary>
    public const string DinedChar = "dined_with_you";
    /// <summary>The player's colleague in the consulship, who divided its business with the player (your_colleague_the_consul): for the
    /// term they neither veto a motion of the player's house nor speak against it from the chair, until the player strikes theirs.</summary>
    public const string DividedChar = "divided_the_year";
    /// <summary>The other consul, courted after a veto struck the player's motion (the_veto_falls): once in the term they strike a
    /// motion against the player's house with their own veto.</summary>
    public const string FriendChar = "a_friend_in_the_chair";
    /// <summary>The consul who did not strike the player's motion, of a third house, with a veto unspent this term; and the world flag
    /// that opens the choice to court them. Both until the next session. The choice sets <see cref="CourtedFlag"/>.</summary>
    public const string OtherConsulChar = "the_other_consul", CourtFlag = "other_consul_to_court", CourtedFlag = "courted_the_other_consul";
    /// <summary>What a colleague thinks the worse of the player for striking their business after dividing it: a word broken, as a pledge broken is.</summary>
    public const int DivisionBroken = DealingsSystem.PledgeBrokenRegard;
    private static readonly string[] Promises = { DinedChar, DividedChar, FriendChar };

    /// <summary>Whether this person holds a consul's chair now.</summary>
    private static bool InTheChair(World w, OfficeCatalog offices, Character c) => c.Alive && ConsulOffices(offices).Any(d => OfficeSystem.Holding(w, d.Id) is { } h && h.CharacterId == c.Id);
    private static string Promised(string flag) => flag switch
    {
        DinedChar => "the motion they would have spared you for coming to their table",
        DividedChar => "the division of the consulship's business you made with them",
        _ => "the veto they would have used for you"
    };
    /// <summary>Before the session: a consul's promise lapses if they no longer hold the chair, or if their house and the player's are at war.</summary>
    public static void Lapses(World w, OfficeCatalog offices)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null) return;
        foreach (var c in w.Characters.Values.Where(c => Promises.Any(c.Flags.Contains)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            string? why = !InTheChair(w, offices, c) ? $"{c.Name} no longer holds the chair" : w.AtWar(c.HouseId, mine) ? $"{w.House(c.HouseId)?.Name ?? c.Name} is at war with your house" : null;
            // the friend in the chair whose veto this term is spent (on a motion against their own house, which they would not let stand for anyone): not while emergency powers set it aside, when it waits for them to be laid down
            if (why == null && c.Flags.Contains(FriendChar) && w.Emergency == null && VetoSpent(w, offices, c.HouseId))
            { c.Flags.Remove(FriendChar); w.Tell("info", $"{c.Name} has used {Pronoun.His(c)} veto this term, and {Promised(FriendChar)} is gone with it.", "senate:chamber", c.HouseId); }
            if (why == null) continue;
            foreach (var f in Promises.Where(c.Flags.Remove)) w.Tell("info", $"{why}, and {Promised(f)} goes with it.", "senate:chamber", c.HouseId);
        }
    }
    /// <summary>At the election: what the last term's consuls promised the player lapses with the term, and the player is told.</summary>
    private static void TermEnds(World w, OfficeCatalog offices)
    {
        foreach (var c in w.Characters.Values.Where(c => Promises.Any(c.Flags.Contains)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
            foreach (var f in Promises.Where(c.Flags.Remove)) if (c.Alive) w.Tell("info", $"{c.Name}'s term as consul is over, and {Promised(f)} ends with it.", "senate", c.HouseId);
    }
    /// <summary>The choice to court the other consul was made after the veto (it sets <see cref="CourtedFlag"/>): the one marked as the
    /// other consul is the player's friend in the chair. Then the marks go. Before the session's flags are cleared.</summary>
    public static void Courted(World w)
    {
        bool courted = w.WorldFlags.Remove(CourtedFlag);
        foreach (var c in w.Characters.Values.Where(c => c.Flags.Remove(OtherConsulChar)).ToList())
        {
            if (!courted || !c.Alive) continue;
            c.Flags.Add(FriendChar);
            w.Tell("good", $"{c.Name} of {w.House(c.HouseId)?.Name ?? "their house"} is your friend in the chair: once this term {Pronoun.He(c)} {Pronoun.Verb(c, "strike", "strikes")} with {Pronoun.His(c)} veto the first motion before the Senate that strikes at your house, "
                + $"however the chamber leans, though not one {Pronoun.His(c)} own house moved. {Pronoun.HeCap(c)} {Pronoun.Verb(c, "keep", "keeps")} the veto for it, and {Pronoun.Verb(c, "spend", "spends")} it on nothing of {Pronoun.His(c)} own unless a motion strikes at {Pronoun.His(c)} own house, which would end the promise. "
                + $"It ends with {Pronoun.His(c)} term, if {Pronoun.He(c)} {Pronoun.Verb(c, "leave", "leaves")} the chair, or if your houses go to war." + (w.Emergency != null ? $" While emergency powers run {Pronoun.His(c)} veto is set aside, and the promise waits for the powers to be laid down." : ""), "senate:chamber", c.HouseId);
        }
    }
    /// <summary>The player struck a motion of the colleague who divided the consulship's business with them, with the veto or from the
    /// chair: the division is broken, and the colleague is free to strike the player's.</summary>
    public static void BreakDivision(World w, Motion m, string byHouseId)
    {
        var mine = w.Protagonist; if (mine == null || byHouseId != mine.HouseId || m.ProposerHouseId == mine.HouseId) return;
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == m.ProposerHouseId && c.Flags.Remove(DividedChar)).ToList())
        {
            RegardBook.Move(w, c.Id, mine.Id, -DivisionBroken, RegardBook.Election);
            w.Tell("warn", $"You struck the business of {c.Name}, and the division of the consulship you made with {Pronoun.Him(c)} is broken: {Pronoun.He(c)} {Pronoun.Verb(c, "think", "thinks")} {-DivisionBroken:+0;−0;0} of you, and {Pronoun.Is(c)} free to strike yours.", "senate:chamber", c.HouseId);
            w.Log($"{c.Name} saw {Pronoun.His(c)} business struck by {Pronoun.His(c)} colleague, and held the division of the consulship broken.");
        }
    }
    /// <summary>The colleague who divided the consulship's business with the player, if they have moved this motion.</summary>
    public static Character? Divided(World w, Motion m) => w.Protagonist?.HouseId is { } mine && m.ProposerHouseId != mine ? w.LivingCharacters().FirstOrDefault(c => c.HouseId == m.ProposerHouseId && c.Flags.Contains(DividedChar)) : null;

    /// <summary>A consul's veto: the motion is struck before the vote. Once a term.</summary>
    public static bool MayVeto(World w, OfficeCatalog offices, string houseId) => EmergencySystem.MayVeto(w, houseId) ??
        ConsulOffices(offices).Any(d => d.Veto && OfficeSystem.Holds(w, houseId, d.Id)) && !VetoSpent(w, offices, houseId);
    private static bool VetoSpent(World w, OfficeCatalog offices, string houseId) => w.Counter("veto_used:" + houseId) == TermStart(w, offices, houseId);
    /// <summary>A term's mark: the turn the chair was taken plus one, so a veto is remembered against the term it was spent in.</summary>
    public static int TermStart(World w, OfficeCatalog offices, string houseId) => ConsulOffices(offices).Select(d => OfficeSystem.Holding(w, d.Id)).FirstOrDefault(h => h?.HouseId == houseId)?.SinceTurn + 1 ?? int.MaxValue;
    public static void Veto(World w, OfficeCatalog offices, string houseId, Motion m, SenateSystem? senate = null)
    {
        // the count as it stood when it was struck, and the motion in words, for the chamber's record (persona playtest, round 1, C-07:
        // "VETOED BY HOUSE AURELIAN · year 12 · ... the corn law has no count")
        if (senate != null) { (m.ForWeight, m.AgainstWeight) = senate.Tally(w, m); m.Said = senate.Describe(w, m); senate.KeepRoll(w, m); }   // and its roll as it stood (persona playtest, round 2, C-22)
        m.Resolved = true; m.Passed = false; m.ResolvedTurn = w.Turn; m.Vetoed = true; m.VetoedBy = houseId;
        DealingsSystem.Struck(w, m);   // a word given on it is void, and a favour owed its mover waits (docs/WEALTH.md)
        BreakDivision(w, m, houseId);   // the player struck the business of a colleague who had divided it with them
        if (m.ProposerHouseId == w.Protagonist?.HouseId) OtherConsul(w, offices, houseId);
        if (w.Emergency != null) { EmergencySystem.Vetoed(w, houseId); w.WorldCounters["vetoes"] = w.Counter("vetoes") + 1; if (m.ProposerHouseId == w.Protagonist?.HouseId) w.WorldFlags.Add("vetoed_mine"); return; }
        w.WorldCounters["veto_used:" + houseId] = TermStart(w, offices, houseId); w.WorldCounters["vetoes"] = w.Counter("vetoes") + 1;
        if (m.ProposerHouseId == w.Protagonist?.HouseId) w.WorldFlags.Add("vetoed_mine");
    }
    /// <summary>The player's motion was struck: the consul of a third house with a veto unspent this term is the other consul, who may be
    /// courted (the_veto_falls). Under emergency powers their veto is set aside, and would be used for the player once they are laid down.</summary>
    private static void OtherConsul(World w, OfficeCatalog offices, string byHouseId)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var d in ConsulOffices(offices).Where(d => d.Veto))
            if (OfficeSystem.Holding(w, d.Id) is { } h && h.HouseId != byHouseId && h.HouseId != mine && !VetoSpent(w, offices, h.HouseId) && w.Char(h.CharacterId) is { Alive: true } c && !c.Flags.Contains(FriendChar))
            { c.Flags.Add(OtherConsulChar); w.WorldFlags.Add(CourtFlag); }
    }

    /// <summary>Rival consuls veto what strikes at them: a motion against their house, their party's leader, or an Act that undoes their
    /// party's line. Before that, a consul who is the player's friend in the chair strikes a motion against the player's house; a consul
    /// who dined the player spares the player's motion once; a colleague who divided the business with the player leaves theirs alone.</summary>
    public static void RivalVetoes(World w, OfficeCatalog offices, SenateSystem senate)
    {
        var mine = w.Protagonist?.HouseId; Lapses(w, offices);
        foreach (var d in ConsulOffices(offices).Where(d => d.Veto))
        {
            var h = OfficeSystem.Holding(w, d.Id); if (h == null || h.HouseId == mine || !MayVeto(w, offices, h.HouseId)) continue;
            var consul = w.Char(h.CharacterId); var party = FactionSystem.Of(w, h.HouseId);
            var due = SenateSystem.Docket(w).Where(m => m.ProposedTurn < w.Turn && m.ProposerHouseId != h.HouseId).OrderBy(m => m.Id, StringComparer.Ordinal).ToList();
            // a friend in one chair: the first motion before the Senate that strikes at the player's house is struck for it, and the promise is spent
            if (consul != null && consul.Flags.Contains(FriendChar) && due.FirstOrDefault(m => senate.Motions.Def(m.Kind) is { } fd && LadderSystem.Hostile(fd) && m.TargetId == mine) is { } foe)
            {
                consul.Flags.Remove(FriendChar); Veto(w, offices, h.HouseId, foe, senate);
                w.Log($"{consul.Name}, as {Counted.Mid(d.Name)}, vetoed: {senate.Describe(w, foe)} A friend in one chair was worth a veto in the other.");
                w.Tell("good", $"{consul.Name}, as {Counted.Mid(d.Name)}, strikes the motion against your house with {Pronoun.His(consul)} veto, as a friend in the chair: {senate.Describe(w, foe)}", "senate:chamber", h.HouseId);
                continue;
            }
            bool friend = consul != null && consul.Flags.Contains(FriendChar);
            foreach (var m in due)
            {
                var def = senate.Motions.Def(m.Kind); if (def == null) continue;
                bool own = def.Target == "house" && (def.LegitimacyTarget < 0 || def.EmbargoTurns > 0) && m.TargetId == h.HouseId;
                bool against = own || def.Target == "house" && (def.LegitimacyTarget < 0 || def.EmbargoTurns > 0) && party != null && m.TargetId == party.LeaderHouseId;
                bool undoes = def.Law && party != null && party.Laws.TryGetValue(m.LawId, out var line) && line != m.LawOption && senate.Policies.Law(m.LawId) is { } ld && (PolicySystem.ReachOption(w, senate.Policies, ld) ?? ld.DefaultOption).Id == line;
                if (!against && !undoes) continue;
                if (friend && !own) continue;   // the friend in the chair keeps the veto for the player's house: not for their bench's leader or its line
                // a consul strikes only what would carry: a motion failing as the benches lean is let fail (the playtest of 2026-12, newcomer
                // W24: a repeal "failing 40 to 137 as the benches leaned, then struck by the veto", three years running)
                if (senate.Tally(w, m) is var (yes, no) && yes <= no) continue;
                // a house that owes the player's a favour votes for the player's motion (WealthSystem.VotesFor; the whip count says "it owes your house a favour"): its consul does not strike it
                if (m.ProposerHouseId == mine && senate.Owes(w, m, h.HouseId)) continue;
                if (m.ProposerHouseId == mine && consul != null && consul.Flags.Contains(DividedChar)) continue;   // the player's business, by the division: left alone, and nothing spent
                if (m.ProposerHouseId == mine && consul != null && consul.Flags.Remove(DinedChar))
                {
                    w.Log($"{consul.Name}, as {Counted.Mid(d.Name)}, let {w.House(mine!)?.Name ?? "your house"}'s motion stand unstruck. {Pronoun.HeCap(consul)} {Pronoun.Verb(consul, "remember", "remembered")} who came to {Pronoun.His(consul)} table.");
                    w.Tell("good", $"{consul.Name}, as {Counted.Mid(d.Name)}, lets your motion stand that {Pronoun.He(consul)} would have struck with the veto: {senate.Describe(w, m)} {Pronoun.HeCap(consul)} {Pronoun.Verb(consul, "remember", "remembers")} who came to {Pronoun.His(consul)} table.", "senate:chamber", h.HouseId);
                    continue;
                }
                Veto(w, offices, h.HouseId, m, senate);
                w.Log($"{w.House(h.HouseId)?.Name ?? h.HouseId}, as {Counted.Mid(d.Name)}, vetoed: {senate.Describe(w, m)}");
                // the friend spent the veto on a motion against their own house: the one they kept for the player's is gone, and the player is told
                if (friend && consul!.Flags.Remove(FriendChar))
                    w.Tell("info", $"{consul.Name}, as {Counted.Mid(d.Name)}, has struck a motion against {Pronoun.His(consul)} own house with {Pronoun.His(consul)} veto: {senate.Describe(w, m)} The veto {Pronoun.He(consul)} would have used for you this term is gone with it.", "senate:chamber", h.HouseId);
                break;
            }
        }
    }
}
