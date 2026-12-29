using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The count and what it is set against (persona playtest, round 2, area C). A vote the head declared stands until the head changes it
/// (C-01: "the game forgets what you did"). A member follows its bench's leader only where its own reasons are within one of nought
/// (C-02: "one whip moves 117 seats"), and every house not declared is counted at once, as the forecast reads it, so that the order of
/// declaring moves nothing. The forecast made as the year opened is kept with each motion, and a count that lands far from it names who
/// moved and why. A motion whose subject is gone is withdrawn before the count (C-13). RNG-free.
/// </summary>
public sealed partial class SenateSystem
{
    // ------------------------------------------------------------------ houses keep account (persona playtest, round 2, C-17)

    /// <summary>What a mover's head thinks the worse of you for a motion of its own you voted down: a petition for a rank much more.</summary>
    public const int PetitionKilledRegard = 10;
    /// <summary>What the head of a house censured thinks the worse of you for a vote you cast for it.</summary>
    public const int CensureVotedRegard = 6;
    /// <summary>What a client's head thinks of its patron for a vote on the client's own motion: the better for one with it, the worse
    /// for one against it, carried or not (persona playtest, round 2, C-19).</summary>
    public const int ClientBackedRegard = 3, ClientFailedRegard = 6;

    /// <summary>After the count: the house whose motion the player voted down remembers it ("Voted down our petition for First Citizen, year
    /// 15"), and the house a censure names remembers a vote cast for it, whether it carried or not. A vote the player cast, not one left
    /// to drift; not twice where the house judges the vote already as patron, bench leader or the house given a word.</summary>
    /// <summary>The houses whose heads judge the player's vote on a motion by another rule already, read before the count spends any of
    /// them: the patron, the bench's leader, the houses a province is held under, a house given or giving a word on it, a house owed a
    /// favour that is called in on it, and one whose threat the vote answers. <see cref="KeepAccount"/> does not judge it twice.</summary>
    internal HashSet<string> JudgedElsewhere(World w, Motion m, string? mine)
    {
        var set = new HashSet<string>(StringComparer.Ordinal); if (mine == null || w.House(mine) is not { } me) return set;
        if (me.PatronId.Length > 0) set.Add(me.PatronId);
        if (FactionSystem.Of(w, mine)?.LeaderHouseId is { Length: > 0 } leader) set.Add(leader);
        foreach (var o in ProvinceSystem.Overs(w, mine)) set.Add(o.Id);
        foreach (var p in w.VotePledges.Where(p => p.MotionId == m.Id && (p.ByHouseId == mine || p.ToHouseId == mine))) { set.Add(p.ByHouseId); set.Add(p.ToHouseId); }
        if (w.House(m.ProposerHouseId) is { } mover && (WealthSystem.FavourOwed(w, mine, mover.Id) || DealingsSystem.Threatened(w, me, mover))) set.Add(mover.Id);
        set.Remove(mine); return set;
    }

    internal void KeepAccount(World w, Motion m, string? mine, bool playerCast, HashSet<string> judged)
    {
        if (mine == null || !playerCast || IsPetition(m) || !m.Votes.TryGetValue(mine, out var v) || v == 0) return;
        if (w.House(mine) is not { } me || Economy.HeadOf(w, me) is not { } myHead || _motions.Def(m.Kind) is not { } def) return;
        bool JudgedAlready(string houseId) => judged.Contains(houseId);
        string Named() => m.Kind == ProgressionSystem.PetitionKind ? "petition for the rank of " + (_titles.ById(m.TitleId)?.NameIn(w.Era) ?? m.TitleId) : Counted.Lower(def.Name);
        if (m.ProposerHouseId != mine && w.House(m.ProposerHouseId) is { } client && client.PatronId == mine && Economy.HeadOf(w, client) is { } ch && !JudgedAlready(client.Id))
            RegardBook.Move(w, ch.Id, myHead.Id, v > 0 ? ClientBackedRegard : -ClientFailedRegard, RegardBook.Patron, deed: v > 0 ? $"Our patron voted for our {Named()}, year {w.Turn}." : $"Our patron voted against our {Named()}, year {w.Turn}.");
        else if (!m.Passed && v < 0 && m.Kind == ProgressionSystem.PetitionKind && m.ProposerHouseId != mine && w.House(m.ProposerHouseId) is { } mover && Economy.HeadOf(w, mover) is { } mh && !JudgedAlready(mover.Id))
            RegardBook.Move(w, mh.Id, myHead.Id, -PetitionKilledRegard, RegardBook.Vote, deed: $"Voted down our {Named()}, year {w.Turn}.");
        if (m.Kind == "censure" && v > 0 && m.TargetId != mine && w.House(m.TargetId) is { } censured && Economy.HeadOf(w, censured) is { } th && !JudgedAlready(censured.Id))
            RegardBook.Move(w, th.Id, myHead.Id, -CensureVotedRegard, RegardBook.Censure, deed: $"Voted to censure us, year {w.Turn}.");
    }

    // ------------------------------------------------------------------ a censure weighs (persona playtest, round 2, C-18)

    /// <summary>How long a censure carried weighs on the house named, and how much its head's oratory counts the less meanwhile.</summary>
    public const int CensureYears = 3, CensureOratory = 2;
    /// <summary>A censure is the easier for a member of the house removed for taking money within these years.</summary>
    public const int CensureScandalYears = 5;
    public static string CensuredKey(string houseId) => "censured_until:" + houseId;
    /// <summary>A motion put on the docket by a house under censure: never, and the soak and the tests count it to be sure (round 3).</summary>
    public const string CensuredMovedKey = "censured_moved";
    /// <summary>Why a house under censure may move nothing, in the chamber's words, or null: "your house is under the Senate's censure until
    /// year 9, and moves no motion until then" (the player's), "House Harker is under ..." (another's).</summary>
    public static string? CensureBars(World w, string houseId) =>
        !Censured(w, houseId) ? null : houseId == w.Protagonist?.HouseId
            ? $"your house is under the Senate's censure until year {CensuredUntil(w, houseId)}, and moves no motion until then"
            : $"{w.House(houseId)?.Name ?? "that house"} is under the Senate's censure until year {CensuredUntil(w, houseId)}, and moves no motion until then";
    /// <summary>Whether the house is under the Senate's censure: it moves no motion, may not stand for consul, its bench keeps its distance
    /// on what it asks, and its head speaks the weaker.</summary>
    public static bool Censured(World w, string houseId) => w.Counter(CensuredKey(houseId)) > w.Turn;
    public static int CensuredUntil(World w, string houseId) => w.Counter(CensuredKey(houseId));
    /// <summary>A censure's consequences in words, for its "if it carries" line.</summary>
    public static string CensureDoes => CensureDoesIn(null);
    /// <summary>What a second censure of a house under one does, said on the motion, or "" (round 4, politician W22: "Harker moved a second
    /// censure while the first still ran, and the motion never said what a second adds"): nothing it bars that the first does not; it runs
    /// the censure on from its count, and costs the house its legitimacy again.</summary>
    public string AgainSays(World w, Motion m)
    {
        if (!m.Open || m.Kind != "censure" || w.House(m.TargetId) is not { } t) return "";
        int countYear = m.ProposedTurn < w.Turn ? w.Turn : w.Turn + 1, until = CensuredUntil(w, t.Id), after = countYear + CensureYears;
        if (until <= countYear) return "";
        int legit = -(_motions.Def(m.Kind)?.LegitimacyTarget ?? 0);
        return $" {t.Name} is under the Senate's censure already, until year {until}. A second censure bars nothing the first does not: carried, it runs the censure on to year {after}"
            + (after > until ? $", {Counted.Years(after - until)} more" : "") + (legit > 0 ? $", and costs {t.Name} {legit} legitimacy again." : ".");
    }
    /// <summary>What a censure does, as the age has it: under a throne nobody stands for consul, so that is not said (round 3).</summary>
    public static string CensureDoesIn(World? w) => $"for {Counted.Years(CensureYears)} it moves no motion{(w?.IsImperium == true ? "" : " and may not stand for consul")}, its own bench keeps its distance from what it asks, and its head's oratory counts {CensureOratory} the less in the chamber";
    /// <summary>A head's oratory as the chamber hears it: the less under the Senate's censure.</summary>
    public static int Oratory(World w, Character c) => Math.Max(0, c.Skill("oratory") - (Censured(w, c.HouseId) ? CensureOratory : 0));

    /// <summary>The seats of the whole chamber: every house of the Reach that sits, as the Chamber counts them.</summary>
    public int ChamberSeats(World w) => TheHouses.Of(w).Sum(h => Weight(w, h.Id));
    /// <summary>A petition for the next rank as the houses lean today, said for the nudge that offers it (persona playtest, round 2, C-10):
    /// "as the houses lean today it would carry, 92 to 60", or "it would fail, 2 to 177". Null when it would fail by more than a third of
    /// the chamber: the player is not nudged toward a petition the chamber would throw out.</summary>
    public string? PetitionOdds(World w, string houseId, string titleId)
    {
        var (yes, no) = Forecast(w, houseId, ProgressionSystem.PetitionKind, houseId, titleId: titleId);
        if ((no - yes) * 3 > ChamberSeats(w)) return null;
        return yes > no ? $"as the houses lean today it would carry, {yes} to {no}" : $"as the houses lean today it would fail, {yes} to {no}";
    }
    /// <summary>How near nought a member's own lean must be for it to follow its leader: one; two, where the leader has set the bench's
    /// line on the motion (C-24).</summary>
    public const int FollowWithinLean = 1, LineWithin = 2;
    public static int FollowWithin(Motion m, Faction f) => m.Lines.ContainsKey(f.Id) ? LineWithin : FollowWithinLean;
    /// <summary>The same, and one more where the player who leads the bench has fed it at the house's table or whipped it house by house
    /// before this count (FactionSystem.Followed): the table brings a member that leans a little the other way over.</summary>
    public static int FollowWindow(World w, Motion m, Faction f) => FollowWithin(m, f) + FactionSystem.Followed(w, f, m, out _) + PolicySystem.Modifier(w, SenateActs.Of(w), f.LeaderHouseId, "bench_follow");
    /// <summary>A count this far or nearer to the forecast made as the year opened is counted near it (the soak's figure); one further than
    /// <see cref="MovedFar"/> names its movers.</summary>
    public const int NearForecast = 10, MovedFar = 20;
    public const string CountsForecastKey = "counts_forecast_made", CountsNearKey = "counts_within_ten", DeclaredKeptKey = "declared_votes_kept", WithdrawnKey = "motions_withdrawn";

    // ---------------- the vote the head declared (C-01) ----------------

    /// <summary>Declare a house's vote on a motion. The player's house's is kept as the head's own (<see cref="Motion.Declared"/>): nothing but
    /// the head changes it.</summary>
    public static void Declare(World w, Motion m, string houseId, int stance)
    {
        int s = Math.Sign(stance); m.Votes[houseId] = s;
        if (houseId == w.Protagonist?.HouseId) m.Declared[houseId] = s;
    }
    /// <summary>Every vote the head declared on a motion still open, put back where anything but the head moved it. Run after every command
    /// and at the count; a count of how often it had to is kept (<see cref="DeclaredKeptKey"/>).</summary>
    public static void KeepDeclared(World w)
    {
        foreach (var m in w.Motions.Where(m => m.Open && m.Declared.Count > 0))
            foreach (var (id, v) in m.Declared.ToList())
                if (!m.Votes.TryGetValue(id, out int now) || now != v) { m.Votes[id] = v; w.WorldCounters[DeclaredKeptKey] = w.Counter(DeclaredKeptKey) + 1; }
    }
    /// <summary>After any command: the declared votes kept, and any motion whose subject is gone withdrawn at once.</summary>
    public static void AfterCommand(World w)
    {
        KeepDeclared(w);
        if (VoteMarks.SenateOf(w) is { } senate) senate.WithdrawGone(w);
    }
    /// <summary>How the player's house stands on a motion, in the words of the motion card and the roll call: "Your house: against, declared".</summary>
    public static string DeclaredSays(Motion m, string mine) =>
        m.Declared.TryGetValue(mine, out int d) ? $"Your house: {(d > 0 ? "for" : d < 0 ? "against" : "standing aside")}, declared" : "";

    /// <summary>What the leader of a bench asks of its members on a motion, by which a member's vote is judged with or against its bench (the
    /// whip broken, the regard of a vote with it, who minds how you vote): the line it set, else the vote it declared of its own (not one
    /// paid for, in coin or with a favour owed the player's house), else the way its own reasons lean. What the members follow, near
    /// nought, is <see cref="LeaderStance"/>: a vote the leader gave for a word is the leader's, not the bench's (C-02).</summary>
    public int BenchLine(World w, Motion m, Faction f) =>
        m.Lines.TryGetValue(f.Id, out int line) && line != 0 ? line
        : m.Votes.TryGetValue(f.LeaderHouseId, out var v) && !m.Bought.ContainsKey(f.LeaderHouseId) && !Owes(w, m, f.LeaderHouseId) ? v : Math.Sign(LeaderLean(w, m, f.LeaderHouseId));

    // ---------------- the forecast as the year opened (C-02) ----------------

    /// <summary>As the year opens: every motion to be counted at its end has the forecast of that moment kept with it, and each house's stance.</summary>
    public void OpenYear(World w)
    {
        foreach (var m in Docket(w).Where(m => m.ProposedTurn < w.Turn && m.OpenTurn != w.Turn).ToList())
        {
            m.OpenTurn = w.Turn; m.OpenStances.Clear(); int f = 0, a = 0;
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
            {
                int s = Stance(w, m, h.Id), wt = Weight(w, h.Id); m.OpenStances[h.Id] = s;
                if (s > 0) f += wt; else if (s < 0) a += wt;
            }
            m.OpenFor = f; m.OpenAgainst = a;
        }
        MarkSeats(w);   // every house's seats as the year opens, so a change is said with its cause (C-06)
    }

    /// <summary>The houses within one of turning on a motion (C-02): not declared, owing nothing, with a seat, leaning between −1 and +1, the
    /// heaviest first. The player's own house is not among them.</summary>
    public List<(string houseId, int seats, int lean)> Waverers(World w, Motion m)
    {
        var list = new List<(string, int, int)>(); if (!m.Open) return list;
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != w.Protagonist?.HouseId && !m.Votes.ContainsKey(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            int seats = Weight(w, h.Id); if (seats <= 0 || Owes(w, m, h.Id)) continue;
            int lean = Lean(w, m, h.Id); if (Math.Abs(lean) <= 1) list.Add((h.Id, seats, lean));
        }
        return list.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1, StringComparer.Ordinal).ToList();
    }
    /// <summary>The forecast's uncertainty in words, for the motion card: "Within one of turning: House A, House B and House C (41 seats)".</summary>
    public string WaverersSays(World w, Motion m)
    {
        var list = Waverers(w, m); if (list.Count == 0) return "No house is within one of turning: it moves only if something moves the houses.";
        var names = list.Take(4).Select(x => w.House(x.houseId)?.Name ?? x.houseId).ToList(); if (list.Count > 4) names.Add(Counted.Of(list.Count - 4, "other", "house"));
        return $"Within one of turning: {AndList(names)} ({Counted.Seats(list.Sum(x => x.seats))}).";
    }

    /// <summary>Why a member of a bench does or does not follow its leader on a motion, in words, or "" for a house on no bench (C-02).</summary>
    public string FollowsSays(World w, Motion m, string houseId)
    {
        var f = FactionSystem.Of(w, houseId); if (f == null || f.LeaderHouseId == houseId || m.TargetId == houseId || m.ProposerHouseId == houseId || _motions.Def(m.Kind) is not { } def) return "";
        int own = RawLean(w, m, houseId, true) + PlatformLean(f, def), within = FollowWindow(w, m, f); string leader = w.House(f.LeaderHouseId)?.Name ?? "its leader";
        return Math.Abs(own) <= within
            ? $"Its own reasons come to {Counted.Signed(own)}, within {within} of nought, so it follows {leader}, who leads {f.Name}{(m.Lines.ContainsKey(f.Id) ? ", on the line set for the bench" : "")}."
            : $"Its own reasons come to {Counted.Signed(own)}, more than {within} from nought, so it votes them and does not follow {leader}, who leads {f.Name}.";
    }

    // ---------------- what moved the count (C-02) ----------------

    /// <summary>At the count: the soak's figures, and, where the count lands more than <see cref="MovedFar"/> from the forecast made as the year
    /// opened, who moved and why, heaviest first. "" when it landed near it or no forecast was kept.</summary>
    private string Moved(World w, Motion m, string? mine, HashSet<string> fromLean, int f, int a)
    {
        if (m.OpenTurn != w.Turn || m.OpenStances.Count == 0) return "";
        int off = Math.Max(Math.Abs(f - m.OpenFor), Math.Abs(a - m.OpenAgainst));
        w.WorldCounters[CountsForecastKey] = w.Counter(CountsForecastKey) + 1;
        if (off <= NearForecast) w.WorldCounters[CountsNearKey] = w.Counter(CountsNearKey) + 1;
        if (off <= MovedFar) return "";
        var moved = new List<(int seats, string said)>();
        foreach (var (id, was) in m.OpenStances.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            int now = m.Votes.GetValueOrDefault(id), seats = m.Seats.GetValueOrDefault(id); if (now == was || seats <= 0) continue;
            string name = id == mine ? "your house" : w.House(id)?.Name ?? id;
            moved.Add((seats, $"{name} ({Counted.Seats(seats)}) went from {StanceWord(was)} to {StanceWord(now)}: {MovedWhy(w, m, id, mine, fromLean, was)}"));
        }
        if (moved.Count == 0) return "";
        var shown = moved.OrderByDescending(x => x.seats).Take(4).ToList(); int rest = moved.Count - shown.Count;
        return $"as the year opened it stood at {m.OpenFor} to {m.OpenAgainst}. Who moved: " + string.Join("; ", shown.Select(x => x.said))
            + (rest > 0 ? $"; and {Counted.Houses(rest)} more ({Counted.Seats(moved.Skip(4).Sum(x => x.seats))})" : "");
    }
    private static string StanceWord(int s) => s > 0 ? "for" : s < 0 ? "against" : "standing aside";
    /// <summary>What the player's whip did to a house it moved, as far as it went: to stand aside, or turned, as the year in brief's whip line
    /// says it (the persona playtest, round 3: "your whip turned it" beside "your whips on it did not hold"). A member moved by the whip on
    /// its bench's leader is said so (round 4, politician I39: "House Lyle ... your whip turned it", Lyle never whipped).</summary>
    public static string WhipMoved(Motion m, string id) => m.Votes.GetValueOrDefault(id) == 0 ? "your whip moved it to stand aside" : "your whip turned it";
    private static string WhipMoved(World w, Motion m, string id, string? mine) =>
        mine != null && !m.Lobbied.Contains(mine + "→" + id) && FactionSystem.Of(w, id) is { } f && f.LeaderHouseId != id && m.Lobbied.Contains(mine + "→" + f.LeaderHouseId)
            ? (m.Votes.GetValueOrDefault(id) == 0 ? $"it followed {w.House(f.LeaderHouseId)?.Name ?? "its leader"}, which your whip moved, to stand aside" : $"it followed {w.House(f.LeaderHouseId)?.Name ?? "its leader"}, which your whip moved")
            : WhipMoved(m, id);
    /// <summary>The way the player's whip pushed a house at this count: on the house itself, else on its bench's leader; nought for none.</summary>
    private static int WhippedSide(World w, Motion m, string id) =>
        Math.Sign(m.Lobby.GetValueOrDefault(id)) is var own && own != 0 ? own : FactionSystem.Of(w, id) is { } f && f.LeaderHouseId != id ? Math.Sign(m.Lobby.GetValueOrDefault(f.LeaderHouseId)) : 0;
    /// <summary>Why a house's vote at the count is not its stance as the year opened, the plainest cause first. A house the roll marks as
    /// whipped that moved the other way from the whip since the year opened was not moved by the whip, only held back by it: its cause is
    /// named, and the whip with it (round 4, politician I27: "went from against to standing aside: your whip moved it to stand aside", the
    /// whip being against).</summary>
    private string MovedWhy(World w, Motion m, string id, string? mine, HashSet<string> fromLean, int was)
    {
        if (id == mine) return m.Declared.ContainsKey(id) ? "you declared it" : fromLean.Contains(id) ? "its own lean moved" : "your chancellor declared it";
        switch (m.Marks.GetValueOrDefault(id))
        {
            case MarkWhipped:
                int side = WhippedSide(w, m, id);
                if (side == 0 || Math.Sign(m.Votes.GetValueOrDefault(id) - was) == side) return WhipMoved(w, m, id, mine);
                return MovedOtherwise(w, m, id, mine, fromLean) + ", and your whip held it back from going further";
            case MarkBought: return "your purse bought it";
            case MarkStruck: return "your purse came out on the floor, and its vote was struck";
            case MarkOwed: return "it owed your house a favour";
            case MarkKept: case MarkTraded: return "it had given you its word";
            case MarkBroke: return "it broke its word to you";
        }
        return MovedOtherwise(w, m, id, mine, fromLean);
    }
    private string MovedOtherwise(World w, Motion m, string id, string? mine, HashSet<string> fromLean)
    {
        if (!fromLean.Contains(id)) return DealingsSystem.PledgeOn(w, id, m.Id) is { } p ? $"it gave {w.House(p.ToHouseId)?.Name ?? "another house"} its word" : "it declared before the count, for a favour, a debt or a word";
        if (m.Speech.ContainsKey(id)) return m.SpeechSaid.Length > 0 ? m.SpeechSaid : "a speech moved it";
        if (m.Chair != 0 && LadderSystem.ChairLeanOf(w, m, id) != 0) return $"the chair spoke {(m.Chair > 0 ? "for" : "against")} it";
        if (m.Bought.ContainsKey(id)) return "a purse was taken";
        if (FactionSystem.Of(w, id) is { } f && f.LeaderHouseId != id && _motions.Def(m.Kind) is { } def)
        {
            int own = RawLean(w, m, id, true) + PlatformLean(f, def); string leader = w.House(f.LeaderHouseId)?.Name ?? "its leader";
            if (Math.Abs(own) <= FollowWindow(w, m, f) && m.OpenStances.TryGetValue(f.LeaderHouseId, out int leaderWas) && LeaderStance(w, m, f) != leaderWas)
                return m.Lines.ContainsKey(f.Id) ? $"it held the line {leader} set for {f.Name}" : $"it followed {leader}, which turned";
        }
        var why = Why(w, m, id); return why.Count > 0 ? "its own reasons moved in the year; the heaviest now: " + why[0].why : "its own reasons moved in the year";
    }

    // ---------------- the whip (C-03, C-23) ----------------

    /// <summary>The way the player's whips lean a house on a motion (C-23): the player's declared vote; on a motion that strikes at the
    /// player's house, against it; else the way the house is counted if the player says nothing (as it leans, or as the chancellor is
    /// told); for, where that is nought. Never the motion's own side.</summary>
    public int WhipSide(World w, Motion m, string mine)
    {
        if (m.Votes.TryGetValue(mine, out int v) && v != 0) return v;
        if (m.TargetId == mine && _motions.Def(m.Kind) is { } def && (def.LegitimacyTarget < 0 || def.EmbargoTurns > 0 || StrikesKinds.Contains(def.Interest))) return -1;
        int d = DefaultVote(w, m, mine).Stance; return d != 0 ? d : 1;
    }
    /// <summary>What a whip is worth to a house's lean: <see cref="LobbyWeight"/>, or half that on a house in a blood feud with the house
    /// that whips it, which takes the whip and gives it half its worth (C-03).</summary>
    public static int WhipWeight(World w, string byHouseId, string houseId) => FeudSystem.Between(w, byHouseId, houseId) ? LobbyWeight / 2 : LobbyWeight;
    /// <summary>A whip on a house, read the way <see cref="WhipSwing"/> reads it: its lean now, and its lean with the whip laid on (the
    /// lobbying laid on and taken off again, the leans read fresh), so the words beside the figure are of what the figure counts (the
    /// persona loop, round 3, politics 5: "A whip would change nothing in the count. House Cask leans −2 and would lean 0: it goes from
    /// against to abstaining", the words reckoned a whip at its full worth on a house that takes half, or follows its bench).</summary>
    public (int before, int after) WhipLeans(World w, Motion m, string houseId, int side)
    {
        int before = LeanNow(w, m, houseId); bool had = m.Lobby.TryGetValue(houseId, out int was);
        m.Lobby[houseId] = was + side * (w.Protagonist?.HouseId is { } whipper ? WhipWeight(w, whipper, houseId) : LobbyWeight);
        try { return (before, LeanNow(w, m, houseId)); }
        finally { if (had) m.Lobby[houseId] = was; else m.Lobby.Remove(houseId); }
    }

    /// <summary>What one whip on a house does to the count, in the words beside its figure (the swing) and on its Whip: the figure, then the
    /// house's own lean before and after, and for a bench's leader that the figure counts its bench. One story: "changes nothing" only when
    /// the figure is nought, and then why (its vote declared, owed, or its lean still on the same side); "moves the count" only when it is
    /// not, and a leader whose own vote stays is said to move its bench (politics 5: "moves the count 12 ... This one would change nothing").</summary>
    public string WhipSays(World w, Motion m, string houseId, int side)
    {
        var h = w.House(houseId); if (h == null) return "";
        int swing = WhipSwing(w, m, houseId, side); string toward = side > 0 ? "toward carrying it" : "toward throwing it out";
        static string Word(int lean) => lean > 0 ? "for" : lean < 0 ? "against" : "abstaining";
        if (m.Votes.ContainsKey(houseId)) return $"A whip would change nothing in the count: {h.Name} has declared its vote.";
        if (Owes(w, m, houseId)) return $"A whip would change nothing in the count: {h.Name} owes your house a favour, and votes for what you move whatever is said to it.";
        var (lean, after) = WhipLeans(w, m, houseId, side); bool turns = Math.Sign(after) != Math.Sign(lean);
        string own = $"{h.Name} leans {Counted.Signed(lean)} and would lean {Counted.Signed(after)}: " + (turns ? $"it goes from {Word(lean)} to {Word(after)}, and its {Counted.Seats(Weight(w, houseId))} with it." : $"it is still {Word(after)}.")
            + Besides(w, m, houseId, "whip", side * WhipWeightFor(w, houseId), WhipLaid(m, houseId, side * WhipWeightFor(w, houseId)));
        var bench = FactionSystem.Of(w, houseId); bool leads = bench != null && bench.LeaderHouseId == houseId;
        // its own vote turns and the count does not: only a leader's bench, which follows its vote, can take back what it gives
        if (swing <= 0) return "A whip would change nothing in the count. " + own + (turns && leads ? $" It leads {bench!.Name}, whose houses follow its vote, and as many of their seats go the other way." : "");
        return $"A whip moves the count {swing} {toward}. " + own
            + (!leads ? "" : turns ? $" It leads {bench!.Name}, whose houses lean half its lobbying with it and follow its vote: the figure counts them." : $" Its own vote stays, but it leads {bench!.Name}, whose houses lean half its lobbying with it and follow its vote: the figure is theirs.");
    }

    /// <summary>What one whip on a house would and would not do, in words, for its button (C-03): nothing to turn; the count moved, with
    /// the motion carrying or falling either way; the house in a blood feud with you, which gives a whip half its worth; or a lean so near
    /// nought after it that little would turn it back. "" for a motion decided.</summary>
    public string WhipHolds(World w, Motion m, string houseId, int side)
    {
        string? mine = w.Protagonist?.HouseId; var h = w.House(houseId); if (mine == null || h == null || !m.Open) return "";
        var says = new List<string>(); int swing = WhipSwing(w, m, houseId, side);
        if (swing <= 0) says.Add(m.Votes.ContainsKey(houseId) ? $"{h.Name} has declared its vote: a whip would not move it." : Math.Sign(Lean(w, m, houseId)) == side ? $"{h.Name} votes your way already: a whip would not change its vote." : $"A whip would not turn its vote: it leans {Counted.Signed(Lean(w, m, houseId))}, too far the other way.");
        else
        {
            var (f, a) = Tally(w, m); int margin = f - a, after = margin + side * swing; bool now = margin > 0, then = after > 0;
            says.Add(now == then ? $"It moves the count {swing}, but the motion {(now ? "carries" : "fails")} either way." : $"It moves the count {swing}, and turns it: the motion would {(then ? "carry" : "fail")}.");   // the count, not seats (round 4, I31: "its 6 seats with it. It moves 12 seats")
        }
        if (FeudSystem.Between(w, mine, houseId)) says.Add($"{h.Name} holds a blood feud with you: it takes a whip at half its worth, {Counted.Signed(WhipWeight(w, mine, houseId))} and not {Counted.Signed(LobbyWeight)}.");
        else if (swing > 0 && WhipLeans(w, m, houseId, side).after is var leanAfter && Math.Abs(leanAfter) <= 1) says.Add($"After the whip it would lean only {Counted.Signed(leanAfter)}: little would turn it back before the count.");   // the lean the figure reckons (round 4, I40: "would lean +3 ... only +1")
        return string.Join(" ", says);
    }


    private int WhipWeightFor(World w, string houseId) => w.Protagonist?.HouseId is { } whipper ? WhipWeight(w, whipper, houseId) : LobbyWeight;
    private static (Action lay, Action unlay) WhipLaid(Motion m, string houseId, int by)
    {
        bool had = m.Lobby.TryGetValue(houseId, out int was);
        return (() => m.Lobby[houseId] = was + by, () => { if (had) m.Lobby[houseId] = was; else m.Lobby.Remove(houseId); });
    }
    private static (Action lay, Action unlay) PurseLaid(Motion m, string houseId, int by)
    {
        bool had = m.Bought.TryGetValue(houseId, out int was);
        return (() => m.Bought[houseId] = was + by, () => { if (had) m.Bought[houseId] = was; else m.Bought.Remove(houseId); });
    }
    /// <summary>A house's lean with a whip or a purse laid on and taken off again, read fresh, and every other reason that moves with it
    /// (round 4, politician I30 and I36: a purse "worth 3" left House Lucent at nought, its fear of House Aurelian rising by as much; a whip
    /// "worth 2" moved three houses by 1, each then following its leader).</summary>
    public (int before, int after, List<(string why, int by)> besides) LeanWith(World w, Motion m, string houseId, (Action lay, Action unlay) laid)
    {
        var was = Why(w, m, houseId); List<(string why, int by)> now;
        laid.lay(); try { now = Why(w, m, houseId); } finally { laid.unlay(); }
        string lobbied = "it has been lobbied", paid = "its vote has been paid for";
        var besides = now.Select(x => x.why).Union(was.Select(x => x.why)).Where(k => k != lobbied && k != paid)
            .Select(k => (why: k, by: now.Where(x => x.why == k).Sum(x => x.by) - was.Where(x => x.why == k).Sum(x => x.by))).Where(x => x.by != 0).OrderByDescending(x => Math.Abs(x.by)).ToList();
        return (was.Sum(x => x.by), now.Sum(x => x.by), besides);
    }
    /// <summary>Why a whip or a purse moves a house's lean other than by its worth, in words after its figures, or "": " The whip is worth −2,
    /// but its lean moves −1: with it, it follows House Marrow, who leads The Optimates (+1)."</summary>
    private string Besides(World w, Motion m, string houseId, string what, int worth, (Action lay, Action unlay) laid)
    {
        var (before, after, besides) = LeanWith(w, m, houseId, laid); if (after - before == worth || besides.Count == 0) return "";
        bool cowed = besides.Any(x => x.why.StartsWith("it is afraid of ", StringComparison.Ordinal));
        return $" The {what} is worth {Counted.Signed(worth)}, but its lean moves {(after == before ? "not at all" : Counted.Signed(after - before))}: with it, {AndList(besides.Select(x => $"{x.why} ({Counted.Signed(x.by)})").ToList())}."
            + (cowed ? " A house afraid of another does not vote against what that house moves, nor for a motion that strikes at it, whatever it is paid or told." : "");
    }

    /// <summary>What one purse would do to the count, in seats toward <paramref name="side"/>: the house's own vote only (a bench does not follow
    /// a bought vote). Laid on and taken off again, the leans read fresh.</summary>
    public int BribeSwing(World w, Motion m, string houseId, int side)
    {
        if (!m.Open || m.Votes.ContainsKey(houseId) || Owes(w, m, houseId)) return 0;
        var moved = new List<string> { houseId };
        if (FactionSystem.Of(w, houseId) is { } f && f.LeaderHouseId == houseId) moved.AddRange(f.Members.Where(x => x != houseId && w.House(x) != null && !World.Outsider(x)).OrderBy(x => x, StringComparer.Ordinal));
        int Count() => moved.Sum(h => side * FreshStance(w, m, h) * Weight(w, h));
        int before = Count(); var laid = PurseLaid(m, houseId, side * BribeWeight); laid.lay();
        try { return Count() - before; } finally { laid.unlay(); }
    }
    /// <summary>The purse's words for its button and its question (round 4, politician I30: "its own vote leans your way by 3", and the lean
    /// did not move): what it is paid, what its lean does and why, what it moves in the count, and the risk.</summary>
    public string BribeSays(World w, Motion m, string houseId, int side, int price)
    {
        var h = w.House(houseId); if (h == null) return "";
        static string Word(int lean) => lean > 0 ? "for" : lean < 0 ? "against" : "abstaining";
        var (lean, after, _) = LeanWith(w, m, houseId, PurseLaid(m, houseId, side * BribeWeight)); int swing = BribeSwing(w, m, houseId, side);
        string head = $"{Money.Credits(price)} from the treasury to the head of {h.Name}, for its vote {(side > 0 ? "for" : "against")} {MotionName(w, m)}: a purse is worth {Counted.Signed(side * BribeWeight)} to its own lean.";
        string own = $" {h.Name} leans {Counted.Signed(lean)} and would lean {Counted.Signed(after)}: " + (Math.Sign(after) != Math.Sign(lean) ? $"it goes from {Word(lean)} to {Word(after)}." : $"it is still {Word(after)}.")
            + Besides(w, m, houseId, "purse", side * BribeWeight, PurseLaid(m, houseId, side * BribeWeight));
        string count = swing > 0 ? $" It moves the count {swing} {(side > 0 ? "toward carrying it" : "toward throwing it out")}." : " It would change nothing in the count.";
        string bench = FactionSystem.Leads(w, houseId) ? " It leads a bench, but the bench was not paid and does not follow a bought vote." : "";
        return head + own + count + bench + $" One time in {BribeOutOneIn} a purse comes out at the count: the vote is struck and your house loses {BribeOutLegitimacy} legitimacy.";
    }
    /// <summary>The motion as the whip and the purse name it, so that a whip is never laid on the wrong one (round 4, politician C9): "the
    /// censure moved by House Aurelian".</summary>
    /// <summary>The motions counted at the year's end, in the order they are counted: the consul's own first (D-01), then one a bargain
    /// was struck on, then one a committee's chair brought on first (C-26).</summary>
    public List<Motion> CountOrder(World w, string? mine) => Docket(w).Where(m => m.ProposedTurn < w.Turn).OrderBy(m => m.Consular ? 0 : 1)
        .ThenBy(m => mine != null && w.VotePledges.Any(p => p.MotionId == m.Id && p.ByHouseId == mine && p.Bargain) ? 0 : 1).ThenBy(m => m.First ? 0 : 1).ToList();

    /// <summary>What the forecast on <paramref name="m"/> cannot reckon, or "" (round 4, politician I26: "the forecast must be the count if
    /// nothing else changes, or say what it cannot know"): an act counted before it at the year's end changes a law if it carries, and a
    /// lean here that turns on that law moves with it.</summary>
    public string AheadSays(World w, Motion m)
    {
        if (!m.Open || m.ProposedTurn >= w.Turn) return "";
        var order = CountOrder(w, w.Protagonist?.HouseId); int at = order.FindIndex(x => x.Id == m.Id);
        var laws = order.Take(Math.Max(at, 0)).Where(x => x.Id != m.Id && Policies.Law(x.LawId) != null).Select(x => Counted.Lower(Policies.Law(x.LawId)!.Name)).Distinct().ToList();
        if (laws.Count == 0) return "";
        return $"{(laws.Count == 1 ? "An act on " + laws[0] + " is" : "Acts on " + AndList(laws) + " are")} counted before this motion: if {(laws.Count == 1 ? "it carries" : "one carries")}, the law changes, and a lean here that turns on that law moves with it. The count above cannot reckon that.";
    }

    public string MotionName(World w, Motion m) => (_motions.Def(m.Kind) is { } def ? Counted.Lower(Counted.The(def.Name)) : "the motion") + (IsPetition(m) ? " of " : " moved by ") + ProposerName(w, m);

    /// <summary>Why a whip on a house would be spent for nothing, or null (round 4, politician C16: "a whip that would change nothing in the
    /// count still takes 1 influence, with no confirm and no grey-out"): it moves neither the count nor the house's lean your way, or the
    /// house is your way already by more than one, so that there is nothing to hold.</summary>
    public string? WhipIdle(World w, Motion m, string houseId, int side)
    {
        if (!m.Open || w.House(houseId) is not { } h || m.Votes.ContainsKey(houseId) || Owes(w, m, houseId) || WhipSwing(w, m, houseId, side) > 0) return null;
        var (lean, after) = WhipLeans(w, m, houseId, side);
        if ((after - lean) * side <= 0) return $"a whip would change nothing: {h.Name} leans {Counted.Signed(lean)} and would lean {Counted.Signed(after)}." + Besides(w, m, houseId, "whip", side * WhipWeightFor(w, houseId), WhipLaid(m, houseId, side * WhipWeightFor(w, houseId)));
        if (lean * side > 1 && !FactionSystem.Leads(w, houseId)) return $"a whip would change nothing in the count: {h.Name} leans {Counted.Signed(lean)}, your way already and by more than one, and nothing is left to hold.";
        return null;
    }

    /// <summary>Why a purse on a house would buy nothing at all, or null: its lean would not move the purse's way (a house afraid of another,
    /// held at nought), so the count cannot move either (round 4, politician I30: 1,400 paid to House Lucent, and its lean stayed nought).</summary>
    public string? BribeIdle(World w, Motion m, string houseId, int side)
    {
        if (!m.Open || w.House(houseId) is not { } h || m.Votes.ContainsKey(houseId) || Owes(w, m, houseId) || BribeSwing(w, m, houseId, side) > 0) return null;
        var (lean, after, _) = LeanWith(w, m, houseId, PurseLaid(m, houseId, side * BribeWeight));
        return (after - lean) * side > 0 ? null : $"a purse would buy nothing: {h.Name} leans {Counted.Signed(lean)} and would lean {Counted.Signed(after)}." + Besides(w, m, houseId, "purse", side * BribeWeight, PurseLaid(m, houseId, side * BribeWeight));
    }

    // ---------------- a whip that may not hold, said before the count (round 3) ----------------

    /// <summary>The player's whips on an open motion that may not hold at the count (persona playtest, round 3: "a whip that won't hold says
    /// so before the count"; a forecast of 27 to 74 was counted 50 to 51): each house whipped and not declared whose lean, the whip counted,
    /// is no more than one its way, or is the other way already; with the seats that ride on it (its own, and where it leads a bench, the
    /// members that follow it on this motion). The heaviest first.</summary>
    public List<(string houseId, int lean, int side, int seats)> SoftWhips(World w, Motion m, string mine)
    {
        var list = new List<(string, int, int, int)>(); if (!m.Open || _motions.Def(m.Kind) is not { } def) return list;
        string prefix = mine + "→";
        foreach (var t in m.Lobbied.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Select(x => x[prefix.Length..]).Distinct().OrderBy(x => x, StringComparer.Ordinal))
        {
            if (t == mine || m.Votes.ContainsKey(t) || Owes(w, m, t) || m.Lobby.GetValueOrDefault(t) is var pushed && pushed == 0 || w.House(t) == null) continue;
            int side = Math.Sign(pushed), lean = Lean(w, m, t), seats = Weight(w, t);
            bool leads = FactionSystem.Of(w, t) is { } f && f.LeaderHouseId == t;
            int stance = leads ? Math.Min(lean * side, LeaderLean(w, m, t) * side) : lean * side;   // a leader's bench follows what it is for of itself
            if (stance > 1) continue;
            if (leads && FactionSystem.Of(w, t) is { } bench)
                foreach (var x in bench.Members.Where(x => x != t && x != m.TargetId && x != m.ProposerHouseId && !m.Votes.ContainsKey(x) && !Owes(w, m, x) && w.House(x) != null && !World.Outsider(x)))
                    if (Math.Abs(RawLean(w, m, x, true) + PlatformLean(bench, def)) <= FollowWindow(w, m, bench)) seats += Weight(w, x);
            list.Add((t, stance * side, side, seats));
        }
        return list.OrderByDescending(x => x.Item4).ThenBy(x => x.Item1, StringComparer.Ordinal).ToList();
    }
    /// <summary>The same in words for the motion card: "Your whip on House Thalen may not hold: it leans only +1 your way after it, and 46
    /// seats go with it; little would turn it back before the count." "" when every whip holds firm.</summary>
    public string SoftWhipsSays(World w, Motion m, string mine)
    {
        var says = new List<string>();
        foreach (var (id, lean, side, seats) in SoftWhips(w, m, mine))
        {
            string name = w.House(id)?.Name ?? id; int own = Weight(w, id);
            string with = seats > own ? $", and {Counted.Seats(seats)} go with it, its bench's with its own" : $", and its {Counted.Seats(seats)} with it";
            says.Add(lean * side < 0 ? $"Your whip on {name} does not hold as the houses lean now: it leans {Counted.Signed(lean)}, the other way{with}."
                : lean == 0 ? $"Your whip on {name} may not hold: it leans nought after it, and would only stand aside{with}; little would turn it back before the count."
                : $"Your whip on {name} may not hold: it leans only {Counted.Signed(lean)} your way after it{with}; little would turn it back before the count.");
        }
        return string.Join(" ", says);
    }

    // ---------------- the player's own vote, and who follows it (round 4) ----------------

    /// <summary>The vote the player's chancellor will declare for the house before the count, where the head has not and has not asked to be
    /// asked (<see cref="DefaultVote"/>, HouseholdSystem.ChancellorActs), or null.</summary>
    public int? ChancellorWill(World w, Motion m, string mine) =>
        m.Open && m.ProposedTurn < w.Turn && !m.Votes.ContainsKey(mine) && DefaultVote(w, m, mine) is { By: ByChancellor } d ? d.Stance : null;
    /// <summary>The count as it would stand with the player's house declared <paramref name="stance"/>, every other house as it would lean
    /// then: a bench the house leads follows its declared vote, and the houses that depend on it lean its way. The vote is laid on and taken
    /// off again, and the leans read fresh (round 4, veteran W30: "my 15-seat vote moved the count from 60 to 67 to 119 to 8").</summary>
    public (int forWeight, int againstWeight) CountIf(World w, Motion m, string mine, int stance)
    {
        bool had = m.Votes.TryGetValue(mine, out int was); m.Votes[mine] = Math.Sign(stance);
        try { int f = 0, a = 0; foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id))) { int s = FreshStance(w, m, h.Id); if (s > 0) f += Weight(w, h.Id); else if (s < 0) a += Weight(w, h.Id); } return (f, a); }
        finally { if (had) m.Votes[mine] = was; else m.Votes.Remove(mine); }
    }
    private int FreshStance(World w, Motion m, string houseId) => m.Votes.TryGetValue(houseId, out var v) ? v : Owes(w, m, houseId) ? 1 : Math.Sign(LeanNow(w, m, houseId));
    /// <summary>What the player's vote moves beyond its own seats, said before it is cast (round 4, veteran W30: a bench that follows its
    /// leader's vote; dynast I12: the forecast jumped when the player voted, and the panel never said why): who follows it, and the count
    /// each way. "" when the house's vote moves only its own seats.</summary>
    public string IfYouVoteSays(World w, Motion m, string mine)
    {
        if (!m.Open || Weight(w, mine) is var own && own <= 0) return "";
        var counts = new[] { 1, -1, 0 }.ToDictionary(s => s, s => CountIf(w, m, mine, s));
        var stance = new[] { 1, -1 }.ToDictionary(s => s, s => { var d = new Dictionary<string, int>(); bool had = m.Votes.TryGetValue(mine, out int was); m.Votes[mine] = s;
            try { foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id) && h.Id != mine)) d[h.Id] = FreshStance(w, m, h.Id); } finally { if (had) m.Votes[mine] = was; else m.Votes.Remove(mine); } return d; });
        var follow = stance[1].Keys.Where(id => stance[1][id] != stance[-1][id] && Weight(w, id) > 0).OrderByDescending(id => Weight(w, id)).ThenBy(id => id, StringComparer.Ordinal).ToList();
        if (follow.Count == 0) return "";
        var bench = FactionSystem.Of(w, mine); bool leads = bench != null && bench.LeaderHouseId == mine;
        var members = leads ? follow.Where(id => bench!.Members.Contains(id)).ToList() : new List<string>(); var rest = follow.Except(members).ToList();
        string Names(List<string> ids) => AndList(ids.Take(3).Select(id => w.House(id)?.Name ?? id).Concat(ids.Count > 3 ? new[] { Counted.Of(ids.Count - 3, "other", "house") } : Array.Empty<string>()).ToList());
        var who = new List<string>();
        if (members.Count > 0) who.Add($"{Names(members)} of {bench!.Name}, which you lead, follow your vote ({Counted.Seats(members.Sum(id => Weight(w, id)))})");
        if (rest.Count > 0) who.Add($"{Names(rest)} {(rest.Count == 1 ? "leans" : "lean")} the way you vote ({Counted.Seats(rest.Sum(id => Weight(w, id)))})");
        static string Stands((int f, int a) x) => (x.f > x.a ? "carries" : "fails") + $", {x.f} to {x.a}";
        return $"Your vote moves more than your own {Counted.Seats(own)}: {string.Join("; and ", who)}. Vote for it and it {Stands(counts[1])}; against it, it {Stands(counts[-1])}; abstain and it {Stands(counts[0])}.";
    }

    // ---------------- a motion asked of a house above, both ways (round 3) ----------------

    /// <summary>How a motion would stand moved in the player's own name and moved by a house above in its own, both read as the docket's
    /// count reads them, for the "Ask {house} to move it" button and its question (persona playtest, round 3: the button said nothing of how
    /// either would stand). "Moved in your name now, it would fail by 12, 40 to 52; moved by House Harrow in its own, it would carry by 6,
    /// 49 to 43."</summary>
    public string AskForecastsSays(World w, string mine, string byHouseId, string kind, string targetId, string officeId = "", string lawId = "", string lawOption = "")
    {
        static string Stands((int f, int a) x) => (x.f > x.a ? $"carry by {x.f - x.a}" : x.f < x.a ? $"fail by {x.a - x.f}" : "be tied") + $", {x.f} to {x.a}";
        string by = w.House(byHouseId)?.Name ?? "that house";
        return $"Moved in your name now, it would {Stands(Forecast(w, mine, kind, targetId, officeId, lawId, lawOption))}; moved by {by} in its own, it would {Stands(Forecast(w, byHouseId, kind, targetId, officeId, lawId, lawOption))}.";
    }

    // ---------------- a motion that would put the house out of an office (round 3) ----------------

    /// <summary>What a motion would take from the player's house if it carries, in words for the docket, said in red: a commission of
    /// another house to an office the house holds, or the recall of its consul (persona playtest, round 3: Thalen's commission to the
    /// Admiralty "never said it would unseat me"). "" for a motion that takes nothing.</summary>
    public string TakesOfficeSays(World w, Motion m, string? mine)
    {
        if (mine == null || !m.Open || _motions.Def(m.Kind) is not { } def) return "";
        if (def.Office && m.TargetId != mine && OfficeSystem.Holding(w, m.OfficeId) is { } h && h.HouseId == mine && _offices.Def(m.OfficeId) is { } od)
            return $"If it carries, {Holder(w, h)} put out of the office of {od.Name}.";
        if (m.Kind == RecallConsulKind && m.TargetId == mine && ElectionSystem.ConsulOffices(_offices).FirstOrDefault(d => OfficeSystem.Holding(w, d.Id)?.HouseId == mine) is { } cd && OfficeSystem.Holding(w, cd.Id) is { } ch)
            return $"If it carries, {Holder(w, ch)} put out of the {cd.Name}'s chair, and it stands empty until the next election.";
        return "";
    }
    private static string Holder(World w, OfficeHolding h) => h.CharacterId == w.Protagonist?.Id ? "you are" : $"{w.Char(h.CharacterId)?.Name ?? "your holder"} of your house is";

    // ---------------- the roll of a motion struck by a veto (C-22) ----------------

    /// <summary>A motion struck by a consul's veto keeps its roll as it stood when struck: each house's seats and how it would have voted,
    /// declared or as it leaned.</summary>
    public void KeepRoll(World w, Motion m)
    {
        m.Seats.Clear();
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            int seats = Weight(w, h.Id); if (seats <= 0) continue;
            if (!m.Votes.ContainsKey(h.Id)) m.Votes[h.Id] = Stance(w, m, h.Id);
            m.Seats[h.Id] = seats;
        }
    }

    // ---------------- a motion whose subject is gone (C-13) ----------------

    /// <summary>Why a motion before the Senate has nothing left to decide, or null: the war a Peace of the Reach names is over; the nation a
    /// peace or a war names is at peace with the Reach, fallen or paying tribute; the office a commission gives is held by that house; the
    /// edict an annulment names has ended; the law an Act sets is that already.</summary>
    public string? GoneWhy(World w, Motion m)
    {
        var def = _motions.Def(m.Kind); if (def == null || !m.Open) return null;
        if (ThroneBars(w, m.Kind) is { } throne) return throne;   // moved in the Republic, and a throne stands now (round 2, F-10)
        if (def.Peace && def.Target == "house" && w.House(m.TargetId) is { } at && !w.Wars.Any(x => x.Involves(at.Id))) return "the war it named is over";
        if (def.Interest == "foreign_peace" && w.Nation(m.TargetId) is { } np && (!np.AtWar || np.Fallen)) return $"the war with {Counted.Mid(Nations.Def(m.TargetId)?.Name ?? "the nation")} is over";
        if (def.Interest == "foreign_war" && w.Nation(m.TargetId) is { } nw && (nw.Fallen || nw.Subdued(w.Turn) || nw.AtWar && nw.WarOf.Length == 0)) return nw.Fallen ? $"{Nations.Def(m.TargetId)?.Name ?? "the nation"} is no more" : nw.AtWar ? $"the Reach is at war with {Nations.Def(m.TargetId)?.Name ?? "the nation"} already" : $"{Nations.Def(m.TargetId)?.Name ?? "the nation"} pays tribute";
        if (def.Office && m.OfficeId.Length > 0 && OfficeSystem.Holds(w, m.TargetId, m.OfficeId)) return $"{w.House(m.TargetId)?.Name ?? "the house it named"} holds the office already";
        if (def.Interest == EdictSystem.AnnulKind && EdictSystem.InForce(w, m.TargetId) == null) return "the edict it named has ended";
        if (def.Law && Policies.Law(m.LawId) is { } law && (PolicySystem.ReachOption(w, Policies, law) ?? law.DefaultOption).Id == m.LawOption) return "the law is so already";
        return null;
    }
    /// <summary>Every motion whose subject is gone is withdrawn: struck from the docket with its reason, the mover's influence given back, a
    /// word given on it void and a favour owed its mover kept for the next (as a veto leaves them), and the player told if it was theirs
    /// or named them. Nothing is counted, so no favour is spent on it.</summary>
    public void WithdrawGone(World w)
    {
        foreach (var m in Docket(w).ToList())
        {
            if (GoneWhy(w, m) is not { } why) continue;
            string said = Describe(w, m); string? mine = w.Protagonist?.HouseId;
            m.Withdrawn = why; m.Said = said; m.Resolved = true; m.Passed = false; m.ResolvedTurn = w.Turn; m.OpenStances.Clear();
            w.WorldCounters[WithdrawnKey] = w.Counter(WithdrawnKey) + 1;
            DealingsSystem.Struck(w, m);
            if (m.Paid > 0 && w.House(m.ProposerHouseId) is { } mover && Economy.HeadOf(w, mover) is { } head) w.PoolsFor(head.Id).Influence += m.Paid;
            string title = _motions.Def(m.Kind)?.Name ?? "the motion";
            w.Log($"{ProposerName(w, m)} withdrew {Counted.Lower(Counted.The(title))}: {why}.");
            if (mine != null && m.ProposerHouseId == mine) w.Tell("info", $"Your {title} is withdrawn: {why}.{(m.Paid > 0 ? $" The {m.Paid} influence it cost is given back." : "")} Nothing was counted, so no favour or word was spent on it.", "senate:chamber");
            else if (mine != null && (m.TargetId == mine || m.Votes.ContainsKey(mine))) w.Tell("info", $"{ProposerName(w, m)} withdraws its {title}: {why}.", "senate:chamber", m.ProposerHouseId);
        }
    }
}
