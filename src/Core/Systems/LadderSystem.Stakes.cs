using System.Globalization;
using Praetoria.Core.Careers;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What each choice of a duty or of an office's year's business will do, as the chips a report's choice carries and with the figures
/// that will be booked (docs/LADDER.md, "What a choice promises"; persona playtest round 1, H-04: the hearing, the works, the accounts and
/// the Senate's duties showed no figures, and their results did). It walks the same rules <see cref="DecideDutyIt"/> and
/// <see cref="DecideIt"/> apply, on a copy of the few figures they move, so the promise is the result. What turns on chance is shown as
/// its odds ("1 in 4"), never as the outcome. Read only.
/// </summary>
public static partial class LadderSystem
{
    /// <summary>What the chip of a risk of being found out says on the button.</summary>
    public const string OutOfOffice = "out of office";
    /// <summary>The chips of one choice of the player's duty or office business: empty for a duty that is not the player's.</summary>
    public static List<StakeItem> StakesOf(World w, ContentDatabase? content, OfficeBusiness b, string choice) => StakesOf(w, content?.Policies, content?.Careers, b, choice);
    /// <summary>The same with the catalogs the rules have to hand: the estates' names, and the ranks of a service.</summary>
    public static List<StakeItem> StakesOf(World w, PolicyCatalog? policy, CareerCatalog? careers, OfficeBusiness b, string choice)
    {
        var me = w.Protagonist; if (me is not { Alive: true } || b.HolderId != me.Id) return new List<StakeItem>();
        var l = new StakeLedger(w, policy, careers, me);
        if (b.Kind is Accounts or Works or Case) Business(l, w, b, choice); else Duty(l, w, b, choice);
        return l.Items();
    }

    /// <summary>The chips in a few words for a line of the brief: "+1 trust, −3 officers, +5 regard (Livia Ferro)".</summary>
    public static string StakesSay(IEnumerable<StakeItem> items, int max = 4)
    {
        var parts = new List<string>();
        foreach (var it in items)
        {
            if (it.Kind == "chance") continue;
            string word = FigureWords.Of(it);
            string who = it.PersonId.Length > 0 ? " (" + it.Words.Split(" thinks ")[0] + ")" : "";
            parts.Add(word.Length > 0 ? $"{it.Figure} {word}{who}" : it.Words);
        }
        return parts.Count == 0 ? "" : string.Join(", ", parts.Take(max)) + (parts.Count > max ? ", and " + Counted.Word(parts.Count - max) + " more" : "");
    }

    /// <summary>The label of a choice of this business: "Rule for a friend" is "Rule on the law, as a favour" where the friend has the law (D-15).</summary>
    public static string BusinessLabel(World w, OfficeBusiness b, string choice) => choice == Friend && FriendIsRight(w, b) ? "Rule on the law, as a favour" : BusinessLabel(choice);
    /// <summary>The office's choices in the words the ladder of offices gives them (LadderPanel, the report).</summary>
    public static string BusinessLabel(string choice) => choice switch
    {
        Straight => "Close them as they stand", Relief => "Find money for the lawless region", Favour => "Favour your own house",
        Lanes => "Repair the lanes", Grain => "Grain for the squares", Nothing => "Do nothing",
        Law => "Rule on the law", Friend => "Rule for a friend", Gift => "Take the gift",
        Settle => "Bring them to terms", Both => "Lanes and grain both", _ => choice.Length == 0 ? choice : char.ToUpperInvariant(choice[0]) + choice[1..].Replace('_', ' '),
    };

    private static void Duty(StakeLedger l, World w, OfficeBusiness b, string choice)
    {
        var who = l.Me; var house = l.House;
        switch (b.Kind)
        {
            case Hearing:
            {
                var other = w.House(b.HouseA); bool lawForHouse = b.RightId != Estate; bool forHouse = choice == ForHouse || (choice == Law && lawForHouse);
                l.Shift(other, house, choice == Law ? (forHouse ? 5 : -5) : forHouse ? 8 : -8);
                l.Sway(b.EstateId, choice == Law ? (forHouse ? -3 : 4) : forHouse ? -6 : 6);
                if (choice == Law) l.Trust(1); else if (forHouse != lawForHouse && forHouse) l.Trust(-1);
                break;
            }
            case Appeal:
            {
                var wronged = w.House(b.HouseA); var winner = w.House(b.HouseB); var praetor = w.Char(b.SubjectId); var bench = praetor != null ? w.House(praetor.HouseId) : null;
                if (choice == Overturn)
                {
                    if (wronged != null && winner != null) { int back = Math.Min(PaidBack(b), Math.Max(0, winner.Treasury.Credits)); l.HouseCredits(winner, -back); l.HouseCredits(wronged, back); }
                    l.Shift(wronged, house, 10); l.Shift(winner, house, -8); l.Shift(bench, house, -8); l.Trust(3); l.DutyLegit(1);
                }
                else if (choice == Uphold) { l.Shift(bench, house, 8); l.Shift(winner, house, 4); l.Shift(wronged, house, -10); l.Trust(-2); }
                else { l.Shift(wronged, house, 3); l.Trust(1); }
                break;
            }
            case Desk:
                if (choice == Assess) { l.Sway("merchants", 2); l.Trust(1); l.Allegiance(b.RegionId, 1); }
                else if (choice == Press) { l.Credits += PressCredits; l.Sway("commons", -4); l.Allegiance(b.RegionId, -1); }
                else if (choice == Inspect) { l.Credits -= InspectCredits; l.Trust(InspectBy); l.Sway("commons", 1); l.Allegiance(InspectRegion(w, b), InspectBy); }
                else { l.Purse += SkimCredits; l.Trust(-2); l.Chance(4, $"it comes out: you are broken a grade, and the house loses 3 legitimacy"); }
                break;
            case Brief:
            {
                if (choice == Plead)
                {
                    l.Gain("law", 2); l.Gain("oratory", 1);
                    var judge = w.Char(b.SubjectId); int standing = judge is { Alive: true } ? Math.Clamp((w.GetRelationship(judge.Id, who.Id)?.Disposition ?? 0) / 5, -StandingOdds, StandingOdds) : 0;
                    int plain = Math.Clamp((who.Skill("oratory") + who.Skill("law")) * 8 + 30 + standing, 0, 100);
                    l.Odds(plain, $"the case is won: {w.House(b.HouseA)?.Name ?? "the client"}'s head thinks the better of you; lost, it is well argued and costs you a little strain");
                }
                else if (choice == RichClient) { l.Purse += ClientCredits; l.Gain("oratory", 1); l.Noticed(b, -2); }
                else { l.Sway("commons", 2); l.Gain("oratory", 2); l.Noticed(b, 1); }
                break;
            }
            case Ledgers:
                if (choice == Diligent) { l.Gain("administration", 2); l.Credits += 1; l.Noticed(b, 2); }
                else if (choice == Useful) { l.Noticed(b, 4); l.Gain("economics", 1); l.Influence += 1; }
                else { l.Purse += PadCredits; l.Chance(5, "the padded account is found: it is written against you, and your senior thinks the less of you"); }
                break;
            case Watch:
                l.Noticed(b, choice == Watches ? 2 : choice == Volunteer ? 3 : 1);
                if (choice == Watches) l.Gain("tactics", 2);
                else if (choice == Volunteer) { l.Gain("gunnery", 2); l.Lawless(b.RegionId, -1); l.Chance(10, "you are wounded on patrol"); }
                else
                {
                    l.Sway("officers", 1); l.Gain("leadership", 1);
                    if ((w.Fleets.GetValueOrDefault(b.RightId) ?? w.Fleets.Values.Where(f => f.OwnerId == who.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault()) is { } crew) l.Loyalty(crew, 2);
                }
                break;
            case Posting:
                if (choice == Drill) foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == who.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal)) l.Loyalty(f, DrillBy);
                else if (choice == Patrol) l.Lawless(b.RegionId, -ReliefBy);
                else { l.Sway("officers", 2); l.Trust(1); l.Influence += 1; }
                break;
            case Charge:
            {
                var chair = RegionSystem.CapitalHolder(w); var bench = FactionSystem.Of(w, who.HouseId);
                void Leaders(int own, int rest) { foreach (var f in w.Factions.Where(f => f.LeaderHouseId != who.HouseId)) l.Shift(w.House(f.LeaderHouseId), house, f.Id == bench?.Id ? own : rest); }
                switch (choice)
                {
                    case Account:
                        l.Trust(2); l.DutyLegit(1);
                        if (w.OfficeWork.Any(x => x.Turn == b.Turn && Took(x) && !x.Seen && Seat(w, x.HolderId) != null && w.Char(x.HolderId) is { } t && t.HouseId != who.HouseId))
                            l.Chance(2, "a magistrate who took money cannot answer: more trust, and his house thinks the worse of you");
                        foreach (var m in w.Magistrates.Where(m => m.HouseId != who.HouseId).Select(m => m.HouseId).Distinct().ToList()) l.Shift(w.House(m), house, -2);
                        break;
                    case Sweep:
                        l.Lawless(b.RegionId, -SweepBy); l.Chair(chair, -SweepCredits);
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) l.Shift(h, house, 4);
                        break;
                    case Party:
                        if (bench != null) foreach (var id in bench.Members.Where(id => id != who.HouseId)) l.Shift(w.House(id), house, 4);
                        l.Influence += 2; l.Trust(-1); break;
                    case Balance: l.Chair(chair, BalanceSum(b)); l.Trust(1); l.DutyLegit(1); break;
                    case Remit:
                        l.Allegiance(b.RegionId, RemitBy); l.Chair(chair, -RemitSum(b));
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) l.Shift(h, house, 4);
                        break;
                    case Contracts: l.Credits += ContractSum(b); l.Trust(-3); l.Chance(4, "it comes out: you are put out of office, barred for five years, and the house loses 5 legitimacy", OutOfOffice); break;
                    case Fair: l.Trust(1); l.DutyLegit(1); Leaders(2, 2); break;
                    case Own: l.Influence += 2; Leaders(4, -3); break;
                    case Silence:
                    {
                        var foe = w.House(b.HouseA); l.Shift(foe, house, -10); l.Trust(-1);
                        foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && h.Id != b.HouseA && Regard(w, h, foe) <= -20).OrderBy(h => h.Id, StringComparer.Ordinal)) l.Shift(h, house, 5);
                        break;
                    }
                }
                break;
            }
            default:   // the seat
                if (choice == CommitteeWork && house != null)
                {
                    string committee = CommitteeOf(w, house); int standing = Math.Min(StandingMax, CommitteeStanding(w, house) + 1);
                    if (committee == Purse) { l.Gain("economics", 2); l.Sway("merchants", 1); l.Chair(RegionSystem.CapitalHolder(w), 2, clampAtNought: false); }
                    else if (committee == FleetCommittee) { l.Gain("logistics", 2); l.Sway("officers", 1); }
                    else { l.Gain("law", 2); l.Sway("magistrates", 1); l.Trust(1); }
                    var chairAfter = CommitteeMembers(w, committee).Select(h => (h, s: h.Id == house.Id ? standing : CommitteeStanding(w, h))).Where(x => x.s >= ChairAt).OrderByDescending(x => x.s).ThenBy(x => x.h.Id, StringComparer.Ordinal).Select(x => x.h).FirstOrDefault();
                    if (chairAfter?.Id == house.Id) l.Influence += 1;
                }
                else if (choice == Audit)
                {
                    if (w.OfficeWork.Any(x => x.Turn == b.Turn && Took(x) && !x.Seen && Seat(w, x.HolderId) != null && w.Char(x.HolderId) is { } t && t.HouseId != who.HouseId))
                        l.Chance(2, "you follow the money to a magistrate: more trust, 1 influence and legitimacy, and his house thinks the worse of you");
                    else l.Trust(1);
                }
                else if (choice == SpeakRegion)
                {
                    l.Allegiance(b.RegionId, 2); l.DutyLegit(1);
                    foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) l.Shift(h, house, 3);
                }
                else if (FactionSystem.Of(w, who.HouseId) is { } f)
                {
                    if (f.LeaderHouseId == who.HouseId) foreach (var id in f.Members.Where(id => id != who.HouseId)) l.Shift(w.House(id), house, 3);
                    else { l.Shift(w.House(f.LeaderHouseId), house, 6); l.Influence += 1; }
                }
                break;
        }
        // the work of a junior's year, done honestly, counts toward the step the years give (Served), and one spoken for goes up (Speak)
        if (Junior(b.Kind)) l.JuniorYear(b, choice != Pad);
    }

    private static void Business(StakeLedger l, World w, OfficeBusiness b, string choice)
    {
        var who = l.Me; var house = l.House; var chair = RegionSystem.CapitalHolder(w);
        switch (choice)
        {
            case Straight: l.Trust(1); if (l.Legitimacy < 80) l.Legit(1); break;
            case Relief:
                if (b.RegionId.Length == 0) { l.Trust(1); break; }
                l.Lawless(b.RegionId, -ReliefFor(b)); l.Trust(1); if (chair != null) l.HouseCredits(chair, -Math.Min(ReliefSum(b), Math.Max(0, chair.Treasury.Credits)));
                foreach (var h in w.Houses.Values.Where(h => h.Id != who.HouseId && HomeRegion(w, h.Id) == b.RegionId).OrderBy(h => h.Id, StringComparer.Ordinal)) l.Shift(h, house, 6);
                break;
            case Favour:
                l.Credits += FavourSum(b); if (b.Stake > 0 && chair != null && chair.Id != who.HouseId) l.HouseCredits(chair, -Math.Min(b.Stake, Math.Max(0, chair.Treasury.Credits)));
                l.Trust(-3); l.Chance(FavourSum(b) >= BigSum ? 3 : 4, $"it comes out: you are put out of office, barred for {BarYears} years, and the house loses 5 legitimacy", OutOfOffice);
                break;
            case Both: l.Purse -= WorksCredits * 2; l.Lawless(b.RegionId, -ReliefBy); l.Legit(3); l.Trust(1); break;
            case Lanes: l.Purse -= WorksCredits; l.Lawless(b.RegionId, -ReliefBy); l.Trust(1); break;
            case Grain: l.Purse -= WorksCredits; l.Legit(2); l.Trust(1); break;
            case Nothing: if (Funds(w, who) >= WorksCredits) l.Trust(-1); break;
            case Settle:
            {
                if (b.HouseA.Length == 0) break;
                var right = w.House(b.RightId); var other = w.House(b.RightId == b.HouseA ? b.HouseB : b.HouseA);
                int half = Payable(other, TermsAsked(b));
                if (right != null && other != null) { l.HouseCredits(other, -half); l.HouseCredits(right, half); }
                l.Shift(other, house, 4); l.Shift(right, house, WeightOf(b) == Doubtful ? 4 : -3);
                if (WeightOf(b) == Doubtful) { l.Trust(1); if (l.Legitimacy < 80) l.Legit(1); }
                break;
            }
            case Law: case Friend: case Gift:
            {
                if (b.HouseA.Length == 0) break;
                string? buyer = BoughtWinner(w, b, who);
                string winner = choice == Law ? b.RightId : choice == Friend ? TieWinner(w, b, who) ?? FriendOf(w, b, house) : buyer ?? RicherOf(w, b), loser = winner == b.HouseA ? b.HouseB : b.HouseA;
                var win = w.House(winner); var lose = w.House(loser); bool just = winner == b.RightId;
                int paid = Payable(lose, StakeOf(b));
                if (win != null && lose != null) { l.HouseCredits(lose, -paid); l.HouseCredits(win, paid); }
                l.Shift(win, house, choice == Law ? 6 : choice == Friend ? 12 : 4); l.Shift(lose, house, choice == Law ? -6 : -12);
                if (choice == Law) { l.Trust(1); if (l.Legitimacy < 80) l.Legit(1); }
                else if (choice == Friend) { if (!just) { l.Trust(-BentCost(b)); if (WeightOf(b) != Doubtful) l.Legit(-1); } else l.Trust(-1); }
                else
                {
                    if (buyer == null) { l.Purse += GiftCredits; if (win != null) l.HouseCredits(win, -Math.Min(GiftCredits, Math.Max(0, win.Treasury.Credits + (lose != null ? paid : 0)))); }
                    l.Trust(-4); l.Chance(3, $"it comes out: you are put out of office, barred for {BarYears} years, and the house loses 5 legitimacy", OutOfOffice);
                }
                break;
            }
        }
    }

    /// <summary>The few figures a duty or an office's business moves, copied and moved as the rules would move them.</summary>
    private sealed class StakeLedger
    {
        private readonly World w; private readonly PolicyCatalog? policy; private readonly CareerCatalog? careers;
        public readonly Character Me; public readonly House? House;
        public long Credits, Purse; public int Influence, Stress, Rank;
        public int Legitimacy; private readonly int legit0;
        private int trust; private readonly int trust0; private bool mended;
        private readonly Dictionary<string, int> regard = new(StringComparer.Ordinal), estates = new(StringComparer.Ordinal), lawless = new(StringComparer.Ordinal),
            allegiance = new(StringComparer.Ordinal), loyalty = new(StringComparer.Ordinal), levels = new(StringComparer.Ordinal), learning = new(StringComparer.Ordinal);
        private readonly List<StakeItem> chances = new();

        public StakeLedger(World w, PolicyCatalog? policy, CareerCatalog? careers, Character me)
        {
            this.w = w; this.policy = policy; this.careers = careers; Me = me; House = w.House(me.HouseId);
            Legitimacy = legit0 = House?.Legitimacy ?? 0; trust = trust0 = LadderSystem.Trust(w); mended = w.Counter(MendedKey) == w.Turn + 1; Rank = me.CareerRank;
        }

        public void HouseCredits(House? h, int by) { if (h != null && h.Id == House?.Id) Credits += by; }
        /// <summary>The capital's purse: the player's own treasury when the house holds the capital.</summary>
        public void Chair(House? chair, int by, bool clampAtNought = true)
        {
            if (chair == null || chair.Id != House?.Id) return;
            long now = chair.Treasury.Credits + Credits; Credits += clampAtNought ? Math.Max(0, now + by) - now : by;
        }
        public void Legit(int by) => Legitimacy = Math.Clamp(Legitimacy + by, 0, 100);
        public void DutyLegit(int by) { if (by < 0 || Legitimacy < 80) Legit(by); }
        public void Trust(int by)
        {
            if (by <= 0) { trust = Math.Max(0, trust + by); return; }
            if (by == 1) { if (trust >= TrustStart || mended) return; mended = true; trust++; return; }
            trust = Math.Max(trust, Math.Min(TrustCeiling, trust + by));
        }
        public void Sway(string estate, int by)
        {
            if (by == 0 || estate.Length == 0 || House == null) return;
            int now = estates.TryGetValue(estate, out var v) ? v : PolicySystem.Approval(w, House.Id, estate); estates[estate] = Math.Clamp(now + by, -100, 100);
        }
        public void Shift(House? of, House? toward, int by)
        {
            var a = of != null ? Economy.HeadOf(w, of) : null; var b = toward != null ? Economy.HeadOf(w, toward) : null;
            if (a == null || b == null || a.Id == b.Id || b.Id != Me.Id) return; Regard(a, by);
        }
        public void Regard(Character from, int by)
        {
            int now = regard.TryGetValue(from.Id, out var v) ? v : w.GetRelationship(from.Id, Me.Id)?.Disposition ?? 0; regard[from.Id] = Math.Clamp(now + by, -100, 100);
        }
        private bool noticedUp;
        public void Noticed(OfficeBusiness b, int by) { if (w.Char(b.SubjectId) is { Alive: true } above && above.Id != Me.Id) { Regard(above, by); if (by > 0) noticedUp = true; } }
        private bool Kept(string region) => region.Length > 0 && (w.Regions.ContainsKey(region) || w.Galaxy?.Region(region)?.Ring != Praetoria.Core.Galaxy.Ring.Beyond);
        private RegionState? State(string region) => w.Regions.TryGetValue(region, out var s) ? s : null;
        public void Lawless(string region, int by)
        {
            if (!Kept(region)) return;
            int now = lawless.TryGetValue(region, out var v) ? v : State(region)?.Lawlessness ?? Changes.LawlessAtStart(w, region); lawless[region] = Math.Clamp(now + by, 0, 100);
        }
        public void Allegiance(string region, int by)
        {
            if (!Kept(region)) return;
            int now = allegiance.TryGetValue(region, out var v) ? v : State(region)?.Allegiance ?? Changes.AllegianceAtStart(w, region); allegiance[region] = Math.Clamp(now + by, 0, 100);
        }
        public void Loyalty(Fleet f, int by) { int now = loyalty.TryGetValue(f.Id, out var v) ? v : f.Loyalty; loyalty[f.Id] = Math.Min(100, now + by); }
        /// <summary>Learning added to a skill, a step taken when it is earned (<see cref="EducationSystem.Gain"/>).</summary>
        public void Gain(string skill, int points)
        {
            int level = levels.TryGetValue(skill, out var lv) ? lv : Me.Skill(skill), ceiling = EducationSystem.Ceiling(Me, skill);
            if (points <= 0 || level >= ceiling) return;
            int have = (learning.TryGetValue(skill, out var h) ? h : Me.Learning.GetValueOrDefault(skill)) + points;
            while (level < ceiling && have >= EducationSystem.Need(level)) { have -= EducationSystem.Need(level); level++; }
            levels[skill] = level; learning[skill] = level >= ceiling ? 0 : have;
        }
        /// <summary>A risk, as its odds; <paramref name="tag"/> is the few words the chip itself says ("1 in 3: out of office").</summary>
        public void Chance(int oneIn, string says, string tag = "") => chances.Add(new StakeItem("chance", "rolling-dices", 0, tag.Length > 0 ? $"1 in {oneIn}: {tag}" : $"1 in {oneIn}", $"1 in {oneIn}: {says}", false));
        public void Odds(int percent, string says) => chances.Add(new StakeItem("chance", "rolling-dices", 0, $"{percent}%", $"{percent} in 100 to win: {says}", percent >= 50));
        /// <summary>A junior's year done: <see cref="Served"/> and <see cref="Speak"/>, read as they would run.</summary>
        public void JuniorYear(OfficeBusiness b, bool honest)
        {
            int cap = (Me.Age - DynastySystem.AgeOfMajority) / DynastySystem.YearsPerRank;
            if (w.Char(b.SubjectId) is { Alive: true } above && above.Id != Me.Id)
            {
                int r = regard.TryGetValue(above.Id, out var v) ? v : w.GetRelationship(above.Id, Me.Id)?.Disposition ?? 0;
                int under = w.Counter(UnderKey(Me.Id, above.Id)) + (noticedUp ? 1 : 0);
                if (r >= StandingAt && under >= SpokenAfter && Me.CareerRank < cap && Me.Life?.Marks.Contains("spoken_for:" + Me.CareerRank) != true) { Rank = Me.CareerRank + 1; return; }
            }
            if (honest && w.Counter(ServedKey(Me.Id, Me.CareerRank)) + 1 >= ServedYears && Me.CareerRank < cap) Rank = Me.CareerRank + 1;
        }

        private static string Sign(long n) => (n > 0 ? "+" : "−") + Math.Abs(n).ToString(CultureInfo.InvariantCulture);
        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

        /// <summary>The chips, in the order <see cref="Changes.Since"/> gives what came of it, then the odds.</summary>
        public List<StakeItem> Items()
        {
            var items = new List<StakeItem>();
            var pools = w.Pools.TryGetValue(Me.Id, out var pl) ? pl : null;
            if (Influence != 0) { int was = pools?.Get(Pool.Influence) ?? 0; items.Add(new StakeItem("pool:" + Pool.Influence, ChoiceStakes.PoolIcon(Pool.Influence), Influence, Sign(Influence), (Influence > 0 ? "Gained: " : "Spent: ") + Math.Abs(Influence) + " " + Pool.Influence + " this year", Influence > 0, Counted.Figure(was), Counted.Figure(was + Influence))); }
            if (Credits != 0 && House != null)
            {
                long dc = Credits * Money.PerUnit, was = House.Treasury.Total; string fig = (dc > 0 ? "+" : "−") + Money.Exact(Math.Abs(dc));
                items.Add(new StakeItem("resource:" + Resource.Credits, "credits", (int)Math.Clamp(dc, int.MinValue, int.MaxValue), fig, fig + " credits", dc > 0, Money.Exact(was), Money.Exact(was + dc)));
            }
            if (Purse != 0) { string fig = (Purse > 0 ? "+" : "−") + Money.Show(Math.Abs(Purse)); items.Add(new StakeItem("purse", "coins-pile", (int)Purse, fig, fig + " credits in your own purse", Purse > 0, Money.Show(Me.Purse), Money.Show(Me.Purse + Purse))); }
            if (Legitimacy != legit0) { int d = Legitimacy - legit0; items.Add(new StakeItem("legitimacy", "legitimacy", d, Sign(d), "Legitimacy " + Sign(d), d > 0, legit0.ToString(CultureInfo.InvariantCulture), Legitimacy.ToString(CultureInfo.InvariantCulture))); }
            if (Stress != 0) items.Add(new StakeItem("stress", "brain", Stress, Sign(Stress), "Strain " + Sign(Stress), Stress < 0, Me.Stress.ToString(CultureInfo.InvariantCulture), (Me.Stress + Stress).ToString(CultureInfo.InvariantCulture)));
            foreach (var k in levels.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                int was = Me.Skill(k), now = levels[k], d = now - was;
                if (d != 0) items.Add(new StakeItem("skill:" + k, ChoiceStakes.SkillIcon(k), d, Sign(d), Cap(k.Replace('_', ' ')) + " " + Sign(d), d > 0, was.ToString(CultureInfo.InvariantCulture), now.ToString(CultureInfo.InvariantCulture)));
                else if (Changes.LearningItem(k, was, Me.Learning.GetValueOrDefault(k), learning[k]) is { } it) items.Add(it);
            }
            if (Rank != Me.CareerRank)
            {
                string was = careers?.RankName(Me.CareerTrack, Me.CareerRank, w.Era) ?? "", now = careers?.RankName(Me.CareerTrack, Rank, w.Era) ?? "";
                items.Add(new StakeItem("career", "upgrade", Rank - Me.CareerRank, "Step up", "A step up in the service", true, was, now));
            }
            if (policy != null && House != null)
                foreach (var e in policy.Estates)
                {
                    if (!estates.TryGetValue(e.Id, out var now)) continue; int was = PolicySystem.Approval(w, House.Id, e.Id), d = now - was; if (d == 0) continue;
                    items.Add(new StakeItem("estate:" + e.Id, ChoiceStakes.EstateIcon(e.Id), d, Sign(d), e.Name + " " + Sign(d), d > 0, Counted.Figure(was), Counted.Figure(now)));
                }
            if (trust != trust0) { int d = trust - trust0; items.Add(new StakeItem("trust", "tied-scroll", d, Sign(d), "Trust in the magistrates " + Sign(d), d > 0, trust0.ToString(CultureInfo.InvariantCulture), trust.ToString(CultureInfo.InvariantCulture))); }
            foreach (var f in w.Fleets.Values.Where(f => loyalty.ContainsKey(f.Id) && f.OwnerId == House?.Id).OrderBy(f => f.Id, StringComparer.Ordinal))
            {
                int d = loyalty[f.Id] - f.Loyalty; if (d == 0) continue;
                items.Add(new StakeItem("loyalty:" + f.Id, "rally-the-troops", d, Sign(d), f.Name + ": loyalty " + Sign(d), d > 0, Counted.Figure(f.Loyalty), Counted.Figure(loyalty[f.Id])));
            }
            foreach (var (id, now) in lawless.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                int was = State(id)?.Lawlessness ?? Changes.LawlessAtStart(w, id), d = now - was; if (d == 0) continue;
                items.Add(new StakeItem("lawlessness:" + id, "threat", d, Sign(d), "Lawlessness in " + (w.Galaxy?.Region(id)?.Name ?? "a region") + " " + Sign(d), d < 0, Counted.Figure(was), Counted.Figure(now)));
            }
            foreach (var (id, now) in allegiance.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                int was = State(id)?.Allegiance ?? Changes.AllegianceAtStart(w, id), d = now - was; if (d == 0) continue;
                items.Add(Changes.AllegianceItem(w, id, was, now));
            }
            var faces = new List<StakeItem>();
            foreach (var (id, now) in regard)
            {
                int was = w.GetRelationship(id, Me.Id)?.Disposition ?? 0, d = now - was;
                if (w.Char(id) is not { } who) continue;
                if (d == 0) { faces.Add(Changes.CappedRegard(who, was)); continue; }   // already at the end of what regard can be: said, so the promise is the result (H-23)
                faces.Add(new StakeItem("regard", "shaking-hands", d, Sign(d), who.Name + " thinks " + (d > 0 ? "better" : "worse") + " of you", d > 0, Counted.Figure(was), Counted.Figure(now), who.Id));
            }
            items.AddRange(faces.OrderByDescending(x => Math.Abs(x.Amount)).ThenBy(x => x.PersonId, StringComparer.Ordinal));
            items.InsertRange(0, chances);   // the risk first, on the button itself, never folded into "+N" (persona playtest, round 2, D-16)
            return items;
        }
    }
}
