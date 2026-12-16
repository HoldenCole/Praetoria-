using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Persistent Senate factions (GDD §6.1 "voting blocs"; GAP §12 item 8). Every decided motion leaves an <b>affinity</b> between each pair
/// of houses that both declared: +1 for voting together, −1 for voting apart (counter <c>affinity:&lt;a&gt;|&lt;b&gt;</c>, clamped). When a
/// house outside any bloc has <see cref="FormThreshold"/> or more affinity with two others also outside one, a faction forms around the
/// weightiest of them; houses whose affinity with a leader reaches the threshold join (one a turn per bench); a member whose affinity
/// with its leader falls under one leaves; a bench of one dissolves; a dead or fallen leader is replaced by the weightiest member.
/// <b>Discipline</b>: a member leans <see cref="Discipline"/> toward its leader's stance on every motion that does not target it, and a
/// whip on the leader is half a whip on the bench. The player joins (two influence, if the leader does not dislike them), leaves (the
/// leader takes it ill), or founds a bench (two influence, two houses with the affinity). Flags: <c>in_faction</c>, <c>faction_leader</c>,
/// <c>faction_formed</c>, <c>faction_joined</c>, <c>faction_dissolved</c>, <c>broke_the_whip</c>, <c>faction_against_me</c>; counters
/// <c>factions</c>, <c>factions_formed</c>. Since the Republic (docs/REPUBLIC.md) the benches are <b>parties</b>: four seeded from content at the world's
/// creation, every house seated with the one its laws fit, rivals crossing the floor every tenth turn when their laws drift; benches no longer form of
/// themselves — the player founds the fifth.
/// </summary>
public static class FactionSystem
{
    /// <summary>The laws, for reading a house's positions against a party's (set by TurnController).</summary>
    /// <summary>The laws, for a world that no controller has claimed (a test that builds its own chamber). A world a controller
    /// runs has its own, set with <see cref="Use"/>: one shared catalogue for every world was a race between tests that ran side
    /// by side with different content, and a test of the parties failed on it once in CI.</summary>
    public static Data.PolicyCatalog Policies { get; set; } = Data.PolicyCatalog.Empty;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, Data.PolicyCatalog> ByWorld = new();
    public static void Use(World w, Data.PolicyCatalog policies) => ByWorld.AddOrUpdate(w, policies);
    private static Data.PolicyCatalog LawsOf(World w) => ByWorld.TryGetValue(w, out var p) ? p : Policies;
    public const int SwitchEvery = 10, SwitchMargin = 2;

    /// <summary>Seat every house with the party its laws best fit (docs/REPUBLIC.md): the four parties of content, each with at least two members.</summary>
    public static void Seed(World w, Data.PartyCatalog parties, Func<string, int> weight)
    {
        if (parties.IsEmpty || w.Factions.Count > 0) return;
        foreach (var d in parties.Defs)
            w.Factions.Add(new Faction { Id = d.Id, Name = d.Name, PartyId = d.Id, Accent = d.Accent, Description = d.Description, Estates = d.Estates.ToList(), Laws = d.Laws.ToDictionary(k => k.Key, k => k.Value), Platform = d.Motions.ToDictionary(k => k.Key, k => k.Value), FormedTurn = w.Turn });
        var houses = w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var h in houses) Best(w, h.Id)!.Members.Add(h.Id);
        // no party sits empty: a thin party takes the best-fitting house from the fullest
        foreach (var f in w.Factions.Where(f => f.Members.Count < 2).ToList())
            while (f.Members.Count < 2)
            {
                var from = w.Factions.Where(x => x != f && x.Members.Count > 2).OrderByDescending(x => x.Members.Count).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault(); if (from == null) break;
                var mover = from.Members.Where(m => m != w.Protagonist?.HouseId).OrderByDescending(m => Fit(w, m, f)).ThenBy(m => m, StringComparer.Ordinal).FirstOrDefault(); if (mover == null) break;
                from.Members.Remove(mover); f.Members.Add(mover);
            }
        foreach (var f in w.Factions) f.LeaderHouseId = f.Members.OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault() ?? "";
        w.WorldCounters["factions"] = w.Factions.Count;
    }

    /// <summary>How well a house fits a party: two for every law where the house holds the party's position (one where it holds the scope but not
    /// the position counts nothing), one for every courted estate the house's regard runs warm with, a deterministic hair to break ties.</summary>
    public static int Fit(World w, string houseId, Faction f)
    {
        int score = 0;
        foreach (var (law, opt) in f.Laws)
        {
            var def = LawsOf(w).Law(law); if (def == null) continue;
            if (def.Scope == "senate") continue;   // the Senate's laws belong to no house
            if (PolicySystem.OptionId(w, LawsOf(w), houseId, law) == opt) score += 2;
        }
        foreach (var e in f.Estates) if (PolicySystem.Approval(w, houseId, e) >= 10) score += 1;
        uint hash = 2166136261; foreach (var ch in houseId + "|" + f.Id) hash = (hash ^ ch) * 16777619;
        return score * 4 + (int)(hash % 4);
    }
    public static Faction? Best(World w, string houseId) => w.Factions.Where(f => f.PartyId.Length > 0).OrderByDescending(f => Fit(w, houseId, f)).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
    public const int FormThreshold = 3, LeaveBelow = 1, AffinityMin = -6, AffinityMax = 12, Discipline = 2, JoinInfluence = 2, FoundInfluence = 2, BreakWhipAffinity = 2, BreakWhipDisposition = 5;
    public static readonly string[] TurnFlags = { "faction_formed", "faction_joined", "faction_dissolved", "broke_the_whip" };

    /// <summary>How closely a member follows its leader's stance (persona playtest, round 1, C-01: "every bench votes as one"): by
    /// <see cref="Discipline"/>, or by <see cref="DisciplineCold"/> when its head thinks <see cref="ColdAt"/> or worse of the leader's
    /// head, so that a bench divides where its members' own reasons run against a leader they do not love. <paramref name="regard"/> is
    /// what the member's head thinks of the leader's.</summary>
    public static int DisciplineOf(World w, string houseId, Faction f, out int regard)
    {
        regard = 0; var head = w.House(houseId) is { } h ? Economy.HeadOf(w, h) : null; var lead = w.House(f.LeaderHouseId) is { } lh ? Economy.HeadOf(w, lh) : null;
        if (head == null || lead == null || head.Id == lead.Id) return Discipline;
        regard = w.GetRelationship(head.Id, lead.Id)?.Disposition ?? 0;
        return regard <= ColdAt ? DisciplineCold : Discipline;
    }
    public const int DisciplineCold = 1, ColdAt = -10;

    public static string AffinityKey(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? $"affinity:{a}|{b}" : $"affinity:{b}|{a}";
    public static int Affinity(World w, string a, string b) => a == b ? AffinityMax : w.Counter(AffinityKey(a, b));
    public static void AddAffinity(World w, string a, string b, int delta) { if (a == b) return; var k = AffinityKey(a, b); w.WorldCounters[k] = Math.Clamp(w.Counter(k) + delta, AffinityMin, AffinityMax); }

    public static Faction? Of(World w, string houseId) => w.Factions.FirstOrDefault(f => f.Members.Contains(houseId));
    public static bool Leads(World w, string houseId) => w.Factions.Any(f => f.LeaderHouseId == houseId);

    /// <summary>After a motion is decided: every pair that declared draws closer or apart; each bench's platform remembers the kind.
    /// A petition for a rank is a judgment of one house, not a line a bench holds (<paramref name="platform"/> false): the benches
    /// follow their leaders on it, but how they voted on one house's rank is not how they will vote on the next house's.</summary>
    public static void RecordVotes(World w, Motion m, string kind, bool platform = true)
    {
        LoyaltyVote(w, m);   // the player's vote with or against the bench's leader (C-22)
        var declared = m.Votes.Where(kv => kv.Value != 0 && !World.Outsider(kv.Key) && w.Houses.ContainsKey(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        for (int i = 0; i < declared.Count; i++)
            for (int j = i + 1; j < declared.Count; j++)
                AddAffinity(w, declared[i].Key, declared[j].Key, declared[i].Value == declared[j].Value ? 1 : -1);
        foreach (var f in w.Factions)
        {
            int net = f.Members.Sum(h => m.Votes.GetValueOrDefault(h));
            if (net != 0 && platform) f.Platform[kind] = f.Platform.GetValueOrDefault(kind) + Math.Sign(net);
            if (f.LeaderHouseId == m.ProposerHouseId) f.Record += m.Passed ? 1 : -1;
        }
    }

    /// <summary>The stance a member's bench expects of it: the leader's declared vote, else the sign of the leader's own lean (computed without discipline).</summary>
    public static int LeaderStance(World w, Motion m, Faction f, Func<string, int> rawLean) =>
        m.Votes.TryGetValue(f.LeaderHouseId, out var v) ? v : Math.Sign(rawLean(f.LeaderHouseId));

    // ---------------- taking the lead of a bench (docs/PLAYTHROUGH.md, Medium, The Senate, P9 and P99) ----------------
    // A bench's leader was whoever weighed most when it was seated, and kept the lead for good. A member may now ask the bench
    // to choose: each other member backs whichever of the two its head thinks the better of (the weightier, where it thinks the
    // same of both), with its seats, and each of the two has its own. More seats than the leader's, and the lead changes hands.

    public const int ChallengeInfluence = 2, ChallengeEvery = 5, WonRegard = 15, LostRegard = 10;
    public const string ChallengesCounter = "bench_challenges", LedByContestCounter = "benches_won";
    public static string ChallengeKey(string houseId) => "bench_challenge:" + houseId;
    /// <summary>How the bench would divide between a member and its leader, or null where the house is on no bench or leads it.</summary>
    public static (int mine, int leaders, List<string> forMine, List<string> forLeader)? LeadCount(World w, Func<string, int> weight, string houseId)
    {
        var backers = LeadBackers(w, weight, houseId); if (backers == null) return null;
        var f = Of(w, houseId)!; int a = weight(houseId), b = weight(f.LeaderHouseId); var forMine = new List<string>(); var forLeader = new List<string>();
        foreach (var x in backers) if (x.forMine) { forMine.Add(x.houseId); a += x.seats; } else { forLeader.Add(x.houseId); b += x.seats; }
        return (a, b, forMine, forLeader);
    }
    /// <summary>Each other member of the bench in a choice between the house and its leader, and why (persona playtest, round 1, C-22):
    /// it backs whichever of the two its head thinks the better of, counting the house's loyalty to the bench (<see cref="LoyaltyRegard"/>)
    /// on the house's side, and the weightier where the two come out the same. Null where the house is on no bench or leads it.</summary>
    public static List<(string houseId, int seats, bool forMine, string why)>? LeadBackers(World w, Func<string, int> weight, string houseId)
    {
        var f = Of(w, houseId); if (f == null || f.LeaderHouseId == houseId || !w.Houses.ContainsKey(f.LeaderHouseId)) return null;
        string leader = f.LeaderHouseId; string ln = w.House(leader)?.Name ?? leader; int loyal = LoyaltyRegard(w, houseId);
        var mineHead = w.House(houseId) is { } mh ? Economy.HeadOf(w, mh) : null; var leadHead = w.House(leader) is { } lh ? Economy.HeadOf(w, lh) : null;
        var list = new List<(string, int, bool, string)>();
        foreach (var m in f.Members.Where(m => m != houseId && m != leader).OrderBy(m => m, StringComparer.Ordinal))
        {
            var head = w.House(m) is { } hm ? Economy.HeadOf(w, hm) : null; if (head == null) continue;
            int toMine = mineHead != null ? w.GetRelationship(head.Id, mineHead.Id)?.Disposition ?? 0 : 0, toLead = leadHead != null ? w.GetRelationship(head.Id, leadHead.Id)?.Disposition ?? 0 : 0;
            int mineCounted = toMine + loyal; bool forMine = mineCounted > toLead || (mineCounted == toLead && weight(houseId) > weight(leader));
            string loyalSaid = loyal != 0 ? $", {(loyal > 0 ? "and" : "less")} {Math.Abs(loyal)} for how you vote with the bench" : "";
            string why = $"its head thinks {Presentation.Regard.Signed(toMine)} of you{loyalSaid}, and {Presentation.Regard.Signed(toLead)} of {ln}";
            list.Add((m, weight(m), forMine, why));
        }
        return list;
    }

    // ---------------- loyalty to the bench, and its wings (persona playtest, round 1, C-22) ----------------
    // The player's house keeps a loyalty to its bench, from 0 to 100 and 50 at first: a vote with the bench's leader at a count raises it
    // by LoyalWith, a vote against lowers it by LoyalAgainst. Each ten above or below 50 counts one with the members when the bench is
    // asked to choose between the house and its leader (LeadBackers). A bench's members fall into two wings, by which of the bench's two
    // courted estates thinks the better of each.

    public const string LoyaltyPrefix = "bench_loyalty:"; public const int LoyaltyStart = 50, LoyalWith = 5, LoyalAgainst = 10;
    public static int Loyalty(World w, string houseId) => w.WorldCounters.TryGetValue(LoyaltyPrefix + houseId, out var v) ? v : LoyaltyStart;
    /// <summary>What the house's loyalty counts with the members in a choice of leader: one for each ten from 50.</summary>
    public static int LoyaltyRegard(World w, string houseId) => (Loyalty(w, houseId) - LoyaltyStart) / 10;
    /// <summary>The player's vote at a count, against or with the bench's leader's.</summary>
    public static void LoyaltyVote(World w, Motion m)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || Of(w, mine) is not { } f || f.LeaderHouseId == mine) return;
        if (!m.Votes.TryGetValue(mine, out int v) || v == 0 || !m.Votes.TryGetValue(f.LeaderHouseId, out int lv) || lv == 0) return;
        w.WorldCounters[LoyaltyPrefix + mine] = Math.Clamp(Loyalty(w, mine) + (v == lv ? LoyalWith : -LoyalAgainst), 0, 100);
    }
    public static string LoyaltySays(World w, string houseId)
    {
        int l = Loyalty(w, houseId), r = LoyaltyRegard(w, houseId);
        return $"Loyalty to the bench {l} of 100: each vote with its leader at a count adds {LoyalWith}, each vote against takes {LoyalAgainst}. "
            + (r == 0 ? "As it stands it counts for nothing when the bench chooses its leader." : $"When the bench chooses its leader, each member counts {Math.Abs(r)} {(r > 0 ? "for" : "against")} you for it.");
    }
    /// <summary>The bench's two wings, by courted estate: each member goes with the estate that thinks the better of it (the first, if
    /// the same). Empty where the bench courts fewer than two estates.</summary>
    public static List<(string estateId, List<string> members)> Wings(World w, Faction f)
    {
        if (f.Estates.Count < 2) return new();
        var wings = f.Estates.Take(2).Select(e => (estateId: e, members: new List<string>())).ToList();
        foreach (var m in f.Members.OrderBy(m => m, StringComparer.Ordinal))
        {
            int a = PolicySystem.Approval(w, m, wings[0].estateId), b = PolicySystem.Approval(w, m, wings[1].estateId);
            (b > a ? wings[1] : wings[0]).members.Add(m);
        }
        return wings;
    }
    public static string? ChallengeRefusal(World w, Func<string, int> weight, House mine, ActionPools? pools)
    {
        var f = Of(w, mine.Id); if (f == null) return "you sit on no bench";
        if (f.LeaderHouseId == mine.Id) return "you lead it already";
        if (LeadCount(w, weight, mine.Id) == null) return "the bench has no leader to challenge: it chooses one when the year turns";
        int last = w.Counter(ChallengeKey(mine.Id));
        if (last > 0 && w.Turn - last < ChallengeEvery) return $"you asked the bench to choose in year {last}: not again before year {last + ChallengeEvery}";
        return (pools?.Influence ?? 0) >= ChallengeInfluence ? null : $"needs {ChallengeInfluence} influence";
    }
    /// <summary>What asking would come to, said before it is asked.</summary>
    public static string ChallengeSays(World w, Func<string, int> weight, House mine)
    {
        var f = Of(w, mine.Id); if (f == null || LeadCount(w, weight, mine.Id) is not { } c) return "";
        string leader = w.House(f.LeaderHouseId)?.Name ?? f.LeaderHouseId; string Names(List<string> ids) => ids.Count == 0 ? "its own seats only" : "with " + string.Join(", ", ids.Select(x => w.House(x)?.Name ?? x));
        string reasons = LeadBackers(w, weight, mine.Id) is { Count: > 0 } bk ? " House by house: " + string.Join("; ", bk.Select(x => $"{w.House(x.houseId)?.Name} ({Counted.Seats(x.seats)}) for {(x.forMine ? "you" : leader)}, as {x.why}")) + "." : "";
        return $"To lead the bench, as it stands: {c.mine} of its seats would be behind you ({Names(c.forMine)}) and {c.leaders} behind {leader} ({Names(c.forLeader)}).{reasons} "
            + (c.mine > c.leaders ? $"You would lead {Counted.Mid(f.Name)}: {(w.IsImperium ? "" : "its nomination for consul is yours when you stand, and ")}the bench follows your lead on motions. {leader}'s head thinks {WonRegard} the worse of you."
                                  : $"You would lose: {leader} keeps the lead, and its head thinks {LostRegard} the worse of you for asking.")
            + $" It costs {ChallengeInfluence} influence, and the bench is not asked again for {ChallengeEvery} years.";
    }
    /// <summary>Ask the bench to choose between the house and its leader. True if the house leads it now.</summary>
    public static bool Challenge(World w, Func<string, int> weight, House mine, ActionPools? pools)
    {
        var f = Of(w, mine.Id)!; var c = LeadCount(w, weight, mine.Id)!.Value; var leader = w.House(f.LeaderHouseId)!; bool won = c.mine > c.leaders;
        pools?.Spend(new Dictionary<string, int> { [Pool.Influence] = ChallengeInfluence });
        w.WorldCounters[ChallengeKey(mine.Id)] = Math.Max(1, w.Turn); w.WorldCounters[ChallengesCounter] = w.Counter(ChallengesCounter) + 1;
        var lh = Economy.HeadOf(w, leader); var mh = Economy.HeadOf(w, mine);
        if (lh != null && mh != null) { RegardBook.Move(w, lh.Id, mh.Id, -((won ? WonRegard : LostRegard)), RegardBook.Bench); }
        if (won)
        {
            f.LeaderHouseId = mine.Id; w.WorldCounters[LedByContestCounter] = w.Counter(LedByContestCounter) + 1; if (mine.Id == w.Protagonist?.HouseId) w.WorldFlags.Add("faction_leader");
            w.Log($"{f.Name} is asked to choose, and chooses {mine.Name} over {leader.Name}: {Counted.Seats(c.mine)} to {c.leaders}.");
            if (mine.Id == w.Protagonist?.HouseId) Presentation.YearMoments.NoteBenchWon(w, f, leader.Id, c.mine, c.leaders);   // a card of the year (round 2, B-17)
        }
        else w.Log($"{mine.Name} asks {Counted.Mid(f.Name)} to choose between it and {leader.Name}, and the bench keeps {leader.Name}: {Counted.Seats(c.leaders)} to {c.mine}.");
        return won;
    }

    public static void Tick(World w, Func<string, int> weight)
    {
        var mine = w.Protagonist?.HouseId;   // turn flags are cleared by SenateSystem.Tick before motions resolve
        // 1. the parties hold: a dead or fallen leader is replaced by the weightiest member; a party the player founded breaks under two members
        foreach (var f in w.Factions.ToList())
        {
            f.Members.RemoveAll(h => !w.Houses.ContainsKey(h));
            if (f.Members.Count > 0 && (!w.Houses.ContainsKey(f.LeaderHouseId) || !f.Members.Contains(f.LeaderHouseId)))
            {
                var next = f.Members.OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault();
                string was = f.LeaderHouseId;
                if (next != null) { f.LeaderHouseId = next; w.Log($"{w.House(next)?.Name} takes the lead of {Counted.Mid(f.Name)}."); if (next == mine) Presentation.YearMoments.NoteBenchWon(w, f, w.Houses.ContainsKey(was) ? was : "", 0, 0); }
            }
            // a ruined house (no world, no province, no hull) does not keep the lead of a bench that has a member of substance: the
            // weightiest such member takes it at the count (persona playtest, round 1, C-25: "Thalen, with no world and no fleet, still
            // leads the Factors"); a bench of the ruined alone keeps whom it has
            else if (f.Members.Count > 1 && FleetSystem.Spent(w, f.LeaderHouseId) && f.Members.Where(h => h != f.LeaderHouseId && !FleetSystem.Spent(w, h)).OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault() is { } heir)
            {
                string fallen = w.House(f.LeaderHouseId)?.Name ?? f.LeaderHouseId; f.LeaderHouseId = heir;
                w.WorldCounters["bench_lead_lost:" + f.Id] = w.Turn;   // a record on the world for the year in brief
                w.Log($"{fallen} has no world and no fleet left, and {Counted.Mid(f.Name)} will not be led by it: {w.House(heir)?.Name} takes the lead.");
                if (mine != null && (heir == mine)) { w.WorldFlags.Add("faction_leader"); Presentation.YearMoments.NoteBenchWon(w, f, w.Houses.Values.FirstOrDefault(x => x.Name == fallen)?.Id ?? "", 0, 0); }
            }
            if (f.PartyId.Length == 0 && f.Members.Count < 2)
            {
                w.Factions.Remove(f); w.Log($"{f.Name} is no more; its last benches sit apart.");
                if (f.Members.Contains(mine ?? "")) w.WorldFlags.Add("faction_dissolved");
            }
        }
        // 2. a house with no party takes its seat with the one its laws fit (the player chooses for themselves), one a turn
        var free = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && Of(w, h.Id) == null).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
        if (free != null && Best(w, free.Id) is { } fit) { fit.Members.Add(free.Id); w.Log($"{free.Name} takes its seat with {fit.Name}."); }
        // 3. every tenth turn one house whose laws have drifted crosses the floor to the party that fits them better
        if (w.Turn > 0 && w.Turn % SwitchEvery == 0)
        {
            var mover = w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && Of(w, h.Id) is { PartyId.Length: > 0 } cur && Best(w, h.Id) is { } best && best != cur && Fit(w, h.Id, best) >= Fit(w, h.Id, cur) + SwitchMargin * 4 && cur.Members.Count > 2)
                .OrderByDescending(h => Fit(w, h.Id, Best(w, h.Id)!) - Fit(w, h.Id, Of(w, h.Id)!)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
            if (mover != null) { var cur = Of(w, mover.Id)!; var best = Best(w, mover.Id)!; cur.Members.Remove(mover.Id); best.Members.Add(mover.Id); w.Log($"{mover.Name} crosses the floor from {cur.Name} to {best.Name}."); if (cur.LeaderHouseId == mover.Id) cur.LeaderHouseId = cur.Members.OrderByDescending(weight).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault() ?? ""; }
        }
        // 4. flags
        foreach (var fl in new[] { "in_faction", "faction_leader" }) w.WorldFlags.Remove(fl);   // faction_against_me is the Senate's, written with the docket once the session's motions are moved (SenateSystem.WriteFlags)
        w.WorldCounters["factions"] = w.Factions.Count;
        if (mine != null)
        {
            var f = Of(w, mine);
            if (f != null) { w.WorldFlags.Add("in_faction"); if (f.LeaderHouseId == mine) w.WorldFlags.Add("faction_leader"); }
        }
    }

    public static Faction Form(World w, string leaderId, IEnumerable<string> members, string? mine)
    {
        int n = w.Counter("factions_formed") + 1; w.WorldCounters["factions_formed"] = n;
        var f = new Faction { Id = $"faction_{n}", LeaderHouseId = leaderId, FormedTurn = w.Turn, Accent = Presentation.Palette.Party(4 + n - 1) };
        f.Members.Add(leaderId); foreach (var m in members) if (!f.Members.Contains(m)) f.Members.Add(m);
        foreach (var law in LawsOf(w).Laws.Where(l => !l.Reach && PolicySystem.HoldsScope(w, leaderId, l.Scope))) { var o = PolicySystem.OptionId(w, LawsOf(w), leaderId, law.Id); if (o != law.DefaultOption.Id) f.Laws[law.Id] = o; }   // the founder's own law is the platform
        foreach (var old in w.Factions.Where(x => x.Members.Contains(leaderId) || members.Any(x.Members.Contains)).ToList()) { old.Members.Remove(leaderId); foreach (var m in members) old.Members.Remove(m); }   // they leave their old benches
        f.Name = NameFor(w, f);
        w.Factions.Add(f);
        if (f.Members.Contains(mine ?? "")) w.WorldFlags.Add("faction_formed");
        w.Log($"{f.Name} takes shape in the Senate around {w.House(leaderId)?.Name}: {string.Join(", ", f.Members.Where(m => m != leaderId).Select(m => w.House(m)?.Name ?? m))} sit with it.");
        return f;
    }

    /// <summary>What the chamber calls a bench: the rim's, the old blood's, the court's, the purse-strings', or the leader's.</summary>
    public static string NameFor(World w, Faction f)
    {
        var g = w.Galaxy; var leader = w.House(f.LeaderHouseId);
        int rim = g == null ? 0 : f.Members.Count(h => w.HoldingsOf(h).Any(x => x.IsPlanet && g.RingOf(x.SystemId) == Galaxy.Ring.Rim));
        double avgRank = f.Members.Count == 0 ? 0 : f.Members.Average(h => Progression.Title.RankOf(w.House(h)?.Title ?? ""));
        string[] candidates =
        {
            RegionSystem.CapitalHolder(w)?.Id == f.LeaderHouseId ? (w.IsImperium ? "The Court Party" : "The Chair's Party") : "",
            rim * 2 >= f.Members.Count ? "The Rim Benches" : "",
            avgRank >= 3 ? "The Old Blood" : "",
            f.Platform.GetValueOrDefault("levy") < 0 ? "The Purse-Strings" : "",
            f.Platform.GetValueOrDefault("peace") > 0 ? "The Peace Benches" : "",
            $"The {(leader?.Name ?? f.LeaderHouseId).Replace("House ", "").Replace("The ", "")} Bloc"
        };
        foreach (var c in candidates.Where(c => c.Length > 0)) if (!w.Factions.Any(x => x.Id != f.Id && x.Name == c)) return c;
        return $"The {(leader?.Name ?? f.LeaderHouseId).Replace("House ", "")} Benches";
    }

    /// <summary>A house walks off its bench: the tie to it and the leader's regard suffer as they do for a broken whip, and the
    /// player is told in words that say what happened (leaving used to be reported as a vote against the bench).</summary>
    public static void Walked(World w, string houseId, Faction f)
    {
        AddAffinity(w, houseId, f.LeaderHouseId, -BreakWhipAffinity);
        var leaderHead = w.House(f.LeaderHouseId) is { } lh ? Economy.HeadOf(w, lh) : null; var head = w.House(houseId) is { } hh ? Economy.HeadOf(w, hh) : null;
        if (leaderHead != null && head != null) RegardBook.Move(w, leaderHead.Id, head.Id, -BreakWhipDisposition, RegardBook.Bench);
        if (houseId == w.Protagonist?.HouseId) w.Tell("warn", $"You have left {Counted.Mid(f.Name)}: {leaderHead?.Name ?? "its leader"} thinks {BreakWhipDisposition} the worse of you, and your tie to that bench is weaker by {BreakWhipAffinity}", "senate:offices", f.LeaderHouseId);
    }
    /// <summary>What walking off a bench costs, in words, for the button that does it.</summary>
    public static string WalkSays(World w, Faction f) => f.LeaderHouseId == w.Protagonist?.HouseId ? $"You lead {Counted.Mid(f.Name)}: nobody on it is over you to take it ill, and it chooses another leader when the year turns" :
        $"{(w.House(f.LeaderHouseId) is { } lh && Economy.HeadOf(w, lh) is { } head ? head.Name : "Its leader")} thinks {BreakWhipDisposition} the worse of you, and your tie to {f.Name} falls by {BreakWhipAffinity}";

    /// <summary>The player's bench expected one thing and got another: affinity and the leader's regard both suffer, and the bench
    /// remembers it at the next count (<see cref="RemembersWhip"/>; the_whips_displeasure says so).</summary>
    public static void BreakWhip(World w, string houseId, Faction f)
    {
        AddAffinity(w, houseId, f.LeaderHouseId, -BreakWhipAffinity);
        var leaderHead = w.House(f.LeaderHouseId) is { } lh ? Economy.HeadOf(w, lh) : null; var head = w.House(houseId) is { } hh ? Economy.HeadOf(w, hh) : null;
        if (leaderHead != null && head != null) RegardBook.Move(w, leaderHead.Id, head.Id, -BreakWhipDisposition, RegardBook.Bench);
        if (houseId == w.Protagonist?.HouseId)
        {
            w.WorldFlags.Add("broke_the_whip"); w.WorldCounters[WhipKey(f.Id)] = WhipPending;
            w.Tell("warn", $"You voted against {Counted.Mid(f.Name)}, your bench: {leaderHead?.Name ?? "its leader"} thinks {BreakWhipDisposition} the worse of you, and your tie to the bench is weaker by {BreakWhipAffinity}. "
                + $"At the count of your next motion every house of {Counted.Mid(f.Name)} leans {WhipRemembered} against it", "senate:chamber", f.LeaderHouseId);
        }
    }

    // ---------------- what the bench remembers, and how closely it follows (docs/events/votes.md, "Promises", the bench group) ----------------
    // A mark set by a report in the year (the bench fed at the leader's table, or reminded who leads it) is for the next count: the
    // first session from now that counts a motion, and on the motions it counts. A session with nothing to count leaves it for the one
    // after. A vote against the bench, which is made at a count, is remembered from the count after it, at the count of the player's
    // next motion: pending until its own session is done, then read by the whip count and the count on any motion of the player's,
    // until a session has counted one (SessionDone). A motion the player moves after the break is counted a year later, so a memory
    // gone with the next session would be shown by the whip count and never felt at the count. RNG-free.

    /// <summary>The leader's table (the_leaders_table): fed, or reminded who leads it, the player's bench follows the player's vote by
    /// <see cref="FollowedBy"/> more than its discipline at the next count (world flags, set by the report's choice).</summary>
    public const string FedFlag = "bench_fed", WhippedFlag = "bench_whipped";
    public const int FollowedBy = 1, WhipRemembered = 1, WhipPending = 1, WhipActive = 2;
    public const string WhipPrefix = "whip_remembered:";
    /// <summary>The world flag the_whips_displeasure/apologise sets: the apology is accepted, and the bench forgets the vote (<see cref="Apologised"/>).</summary>
    public const string ApologyFlag = "apologised_to_the_bench";
    public static string WhipKey(string benchId) => WhipPrefix + benchId;
    /// <summary>Whether this motion is counted at the next count: the first session from now that counts anything. A motion moved last
    /// year or before is counted at this year's session; one moved this year is counted at the next, unless this year's has nothing to
    /// count and leaves the table's following for it.</summary>
    public static bool AtNextCount(World w, Motion m) => m.ProposedTurn < w.Turn || !SenateSystem.Docket(w).Any(x => x.ProposedTurn < w.Turn);
    /// <summary>How much more closely a member of the player's bench follows the player's vote on this motion, and why, or 0: the table
    /// is for the motions of the next count.</summary>
    public static int Followed(World w, Faction f, Motion m, out string because)
    {
        because = ""; string? mine = w.Protagonist?.HouseId; if (mine == null || f.LeaderHouseId != mine || !w.HasFlag(FedFlag) && !w.HasFlag(WhippedFlag) || !AtNextCount(w, m)) return 0;
        string name = w.House(mine)?.Name ?? "its leader";
        if (w.HasFlag(FedFlag)) { because = $"{name} has fed its bench at the house's table"; return FollowedBy; }
        if (w.HasFlag(WhippedFlag)) { because = $"{name} has reminded its bench, one house at a time, who leads it"; return FollowedBy; }
        return 0;
    }
    /// <summary>A house of a bench the player voted against leans this much against the player's motion now, or 0: from the count after
    /// the vote, until the count of the player's next motion.</summary>
    public static int RemembersWhip(World w, Motion m, string houseId, out string because)
    {
        because = ""; string? mine = w.Protagonist?.HouseId; if (mine == null || houseId == mine || m.ProposerHouseId != mine) return 0;
        var f = Of(w, houseId); if (f == null || w.Counter(WhipKey(f.Id)) != WhipActive) return 0;
        because = $"it remembers that you voted against {Counted.Mid(f.Name)}"; return -WhipRemembered;
    }
    /// <summary>The apology made to the bench's leader (the_whips_displeasure/apologise, read as the choice is made): accepted, the
    /// vote against the bench is forgotten, and the player is told.</summary>
    public static void Apologised(World w)
    {
        if (!w.WorldFlags.Remove(ApologyFlag) || w.Protagonist?.HouseId is not { } mine || Of(w, mine) is not { } bench || !w.WorldCounters.Remove(WhipKey(bench.Id))) return;
        w.Tell("good", $"{w.House(bench.LeaderHouseId)?.Name ?? "The leader of your bench"} accepted the apology: {Counted.Mid(bench.Name)} will not lean against your next motion for that vote.", "senate:chamber", bench.LeaderHouseId);
    }
    /// <summary>A session's counts are done: the table's following goes if anything was counted; a vote against the bench remembered at
    /// the count of a motion of the player's goes with it; one made at this session is remembered from now.</summary>
    public static void SessionDone(World w, bool countedAny, bool countedMine)
    {
        if (countedAny) { w.WorldFlags.Remove(FedFlag); w.WorldFlags.Remove(WhippedFlag); }
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WhipPrefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
            if (!w.Factions.Any(f => WhipKey(f.Id) == k) || (w.WorldCounters[k] == WhipActive && countedMine)) w.WorldCounters.Remove(k); else w.WorldCounters[k] = WhipActive;
    }
}
