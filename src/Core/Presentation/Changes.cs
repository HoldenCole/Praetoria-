using System.Globalization;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What an answer, or any act of the head's, really did to what the player can see (docs/WEB_CLIENT.md, "What came of an answer"; the
/// review against Steam, item 7: the box after an answer read only the treasury, legitimacy and strain, and so often confirmed fewer
/// effects than the answer's chips had shown). <see cref="Take"/> is a picture of the player's house and person before the act;
/// <see cref="Since"/> is the difference after it, as the same items a choice's chips are drawn from (<see cref="ChoiceStakes.Items"/>),
/// with the real figures that applied: the year's pools, every store and the treasury to the single credit, the purse, legitimacy,
/// strain, health, skills, the step in the service, the house's rank and its claims, wars begun and ended, worlds and provinces gained and
/// lost, the house's people (a death, one taken in or gone, a wedding), what each estate thinks of the house, the Reach's trust in its
/// magistrates, the realm's goodwill, unrest and corruption, the score of each war, and what each person thinks of you. Read only.
/// </summary>
public static class Changes
{
    /// <summary>The player's house and person as they stood: only what a chip can show.</summary>
    public sealed class Picture
    {
        internal string Head = "", HouseId = "";
        internal long Credits, Purse;
        internal readonly Dictionary<string, int> Goods = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, int> Pools = new(StringComparer.Ordinal);
        internal int Legitimacy, Stress, Health, Rank, Trust;
        internal string Track = "", Title = "";
        internal readonly Dictionary<string, int> Skills = new(StringComparer.Ordinal);
        internal readonly HashSet<string> Claims = new(StringComparer.Ordinal), Enemies = new(StringComparer.Ordinal), Worlds = new(StringComparer.Ordinal),
            Provinces = new(StringComparer.Ordinal), People = new(StringComparer.Ordinal), Weddings = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, int> Estates = new(StringComparer.Ordinal), Regard = new(StringComparer.Ordinal);
        /// <summary>Each other house's legitimacy: what an answer that shames a house moves (the Circling Heir playthrough, 2026-12-16:
        /// "−2 House Thalen's legitimacy" on the choice, and not in what came of it).</summary>
        internal readonly Dictionary<string, int> Theirs = new(StringComparer.Ordinal);
        /// <summary>What one of the house thinks of another of it, neither the head ("from|to"), and the warmth
        /// of each marriage of the house ("a|b"): what a scene says moves when it says "Kael is glad" (the persona playtest, round 2, M-19).</summary>
        internal readonly Dictionary<string, int> Between = new(StringComparer.Ordinal), Warmth = new(StringComparer.Ordinal);
        /// <summary>The loyalty of each fleet of the house, and the lawlessness of each region kept: what a duty's drill or patrol moves
        /// (persona playtest E7: "Nothing that can be counted changed by it" under a tooltip that promised both).</summary>
        internal readonly Dictionary<string, int> Loyalty = new(StringComparer.Ordinal), Lawless = new(StringComparer.Ordinal);
        /// <summary>The allegiance of each region kept, and the learning banked toward each skill's next step: what a desk's assessing
        /// or a brief's pleading moves (persona playtest round 1, H-04: the promise and the result agree).</summary>
        internal readonly Dictionary<string, int> Allegiance = new(StringComparer.Ordinal), Learning = new(StringComparer.Ordinal);
        /// <summary>The realm's goodwill, unrest and corruption, and the house's score in each of its wars ("houseA|houseB"): what a report's
        /// answer moves and its chip shows (the playthrough of 2026-12-18: "+2 goodwill −1 unrest" on the choice, only "+100 credits" after).</summary>
        internal readonly Dictionary<string, int> Nations = new(StringComparer.Ordinal), Realm = new(StringComparer.Ordinal), Scores = new(StringComparer.Ordinal), Sieges = new(StringComparer.Ordinal);
        /// <summary>Where the chronicle stood, so what it wrote since can be read (<see cref="Written"/>).</summary>
        public int History { get; internal set; }
        /// <summary>The marks the rules read at the year's turn (the world's flags and counters, the flags on people), as a signature:
        /// an answer that leaves one and moves nothing a chip shows has its effect to come (<see cref="Pending"/>).</summary>
        internal long Marks;
    }

    private static readonly string[] PoolKeys = { Pool.Influence, Pool.Treasury, Pool.Agents };

    /// <summary>A picture of the player's house and person now.</summary>
    public static Picture Take(World w, ContentDatabase? content)
    {
        var p = new Picture { History = w.History.Count, Marks = MarksOf(w) };
        if (w.Protagonist is not { } me || w.House(me.HouseId) is not { } house) return p;
        p.Head = me.Id; p.HouseId = house.Id;
        p.Credits = house.Treasury.Total; p.Purse = me.Purse;
        foreach (var k in Resource.All) if (k != Resource.Credits) p.Goods[k] = house.Treasury.Get(k);
        var pools = w.Pools.TryGetValue(me.Id, out var pl) ? pl : null;
        foreach (var k in PoolKeys) p.Pools[k] = pools?.Get(k) ?? 0;
        p.Legitimacy = house.Legitimacy; p.Stress = me.Stress; p.Health = me.Health; p.Track = me.CareerTrack; p.Rank = me.CareerRank; p.Title = house.Title;
        foreach (var (k, v) in me.Skills) p.Skills[k] = v;
        foreach (var (k, v) in me.Learning) p.Learning[k] = v;
        p.Claims.UnionWith(house.Claims);
        p.Enemies.UnionWith(w.EnemiesOf(house.Id));
        p.Worlds.UnionWith(w.HoldingsOf(house.Id).Select(h => h.Id));
        p.Provinces.UnionWith(w.ProvincesOf(house.Id).Where(x => x.h.OwnerId != house.Id).Select(x => x.h.Id + "#" + x.i));
        p.People.UnionWith(w.Characters.Values.Where(c => c.Alive && c.HouseId == house.Id).Select(c => c.Id));
        p.Weddings.UnionWith(w.Marriages.Where(m => w.Char(m.A)?.HouseId == house.Id || w.Char(m.B)?.HouseId == house.Id).Select(m => m.A + "|" + m.B));
        if (content != null) foreach (var e in content.Policies.Estates) p.Estates[e.Id] = PolicySystem.Approval(w, house.Id, e.Id);
        p.Trust = LadderSystem.Trust(w);
        foreach (var r in w.Relationships) if (r.ToId == me.Id && r.FromId != me.Id) p.Regard[r.FromId] = r.Disposition;
        foreach (var (id, h) in w.Houses) if (id != house.Id) p.Theirs[id] = h.Legitimacy;
        foreach (var r in w.Relationships) if (Between(w, house.Id, me.Id, r)) p.Between[r.FromId + "|" + r.ToId] = r.Disposition;
        foreach (var m in w.Marriages) if (w.Char(m.A)?.HouseId == house.Id || w.Char(m.B)?.HouseId == house.Id) p.Warmth[m.A + "|" + m.B] = m.Warmth;
        foreach (var f in w.Fleets.Values) if (f.OwnerId == house.Id) p.Loyalty[f.Id] = f.Loyalty;
        foreach (var (id, rs) in w.Regions) { p.Lawless[id] = rs.Lawlessness; p.Allegiance[id] = rs.Allegiance; }
        foreach (var k in ChoiceStakes.RealmKeys) p.Realm[k] = w.Counter(k);
        foreach (var n in w.Nations) p.Nations[n.Id] = n.Disposition;
        foreach (var s in w.Sieges.Values) if (s.BesiegerId == house.Id) p.Sieges[s.HoldingId] = s.Turns;
        foreach (var war in w.Wars) if (war.Involves(house.Id)) p.Scores[ScoreKey(war)] = war.Score(house.Id);
        return p;
    }

    /// <summary>Whether something was set since the picture that the rules act on later, at the year's turn: a mark on the world or on
    /// someone, a promise or a debt written down (docs/QOL_PLAYTEST.md, item 15: the box said "nothing changed" of an answer whose change
    /// comes at the year's end).</summary>
    public static bool Pending(World w, Picture before) => MarksOf(w) != before.Marks;
    private static long MarksOf(World w)
    {
        unchecked
        {
            // the reports' own bookkeeping (when each was last drawn, which were seen) is not a mark any rule acts on
            long sig = 0;
            foreach (var f in w.WorldFlags) if (!f.StartsWith("evt:", StringComparison.Ordinal)) sig ^= Fnv(f);
            foreach (var (k, v) in w.WorldCounters) if (!k.StartsWith("evt:", StringComparison.Ordinal) && !Kept.Contains(k)) sig ^= Fnv(k) * 7 + v;
            foreach (var c in w.Characters.Values) { if (!c.Alive) continue; foreach (var f in c.Flags) sig ^= Fnv(c.Id) * 3 + Fnv(f); }
            return sig;
        }
    }
    /// <summary>Counters that only count the reports themselves, which nothing acts on at the year's turn (the Circling Heir playthrough,
    /// 2026-12-16: an envoy sent on with nothing done was told "what it does comes at the year's end", for the count of the Reach's past met).</summary>
    private static readonly HashSet<string> Kept = new(StringComparer.Ordinal) { Lore.SeenKey };
    private static long Fnv(string s) { unchecked { ulong h = 14695981039346656037UL; foreach (char ch in s) { h ^= ch; h *= 1099511628211UL; } return (long)h; } }

    /// <summary>What the chronicle has written since the picture was taken, each line once, at most <paramref name="max"/>.</summary>
    public static List<string> Written(World w, Picture before, int max = 4) =>
        w.History.Skip(before.History).Select(h => h.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().Take(max).ToList();

    /// <summary>What changed since the picture was taken, as chip items with their real figures, before and after. Empty when nothing
    /// a chip can show has moved (what it changed between people who are not you shows in time).</summary>
    public static List<StakeItem> Since(World w, ContentDatabase? content, Picture b)
    {
        var items = new List<StakeItem>();
        if (b.Head.Length == 0 || w.Char(b.Head) is not { } me || w.House(b.HouseId) is not { } house) return items;
        string era = w.Era;

        // the year's pools, as the choice's own cost was shown first
        var pools = w.Pools.TryGetValue(me.Id, out var pl) ? pl : null;
        foreach (var k in PoolKeys)
        {
            int was = b.Pools.GetValueOrDefault(k), now = pools?.Get(k) ?? 0, d = now - was; if (d == 0) continue;
            string what = k == Pool.Treasury ? Counted.TreasuryActions(Math.Abs(d)) : k == Pool.Agents ? Counted.Agents(Math.Abs(d)) : Math.Abs(d) + " " + k;
            items.Add(new StakeItem("pool:" + k, ChoiceStakes.PoolIcon(k), d, Sign(d), (d > 0 ? "Gained: " : "Spent: ") + what + " this year", d > 0, Num(was), Num(now)));
        }
        // the treasury to the single credit, then every other store
        long dc = house.Treasury.Total - b.Credits;
        if (dc != 0) { string fig = (dc > 0 ? "+" : "−") + Money.Exact(Math.Abs(dc)); items.Add(new StakeItem("resource:" + Resource.Credits, "credits", (int)Math.Clamp(dc, int.MinValue, int.MaxValue), fig, fig + " credits", dc > 0, Held(b.Credits), Held(house.Treasury.Total))); }
        foreach (var k in Resource.All)
        {
            if (k == Resource.Credits) continue;
            int was = b.Goods.GetValueOrDefault(k), now = house.Treasury.Get(k), d = now - was; if (d == 0) continue;
            items.Add(new StakeItem("resource:" + k, ChoiceStakes.ResourceIcon(k), d, Sign(d), Sign(d) + " " + Resource.Label(k, d), d > 0, N(was), N(now)));
        }
        long dp = me.Purse - b.Purse;
        if (dp != 0) { string fig = (dp > 0 ? "+" : "−") + Money.Show(Math.Abs(dp)); items.Add(new StakeItem("purse", "coins-pile", (int)Math.Clamp(dp, int.MinValue, int.MaxValue), fig, fig + " credits in your own purse", dp > 0, Money.Show(b.Purse), Money.Show(me.Purse))); }
        if (house.Legitimacy != b.Legitimacy) { int d = house.Legitimacy - b.Legitimacy; items.Add(new StakeItem("legitimacy", "legitimacy", d, Sign(d), "Legitimacy " + Sign(d), d > 0, b.Legitimacy.ToString(CultureInfo.InvariantCulture), house.Legitimacy.ToString(CultureInfo.InvariantCulture))); }
        foreach (var (id, was) in b.Theirs.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (w.House(id) is not { } them || them.Legitimacy == was) continue;
            int d = them.Legitimacy - was;   // named as theirs, and good for you when it falls, as the choice's own chip has it
            items.Add(new StakeItem("legitimacy:" + id, "legitimacy", d, Sign(d), $"{them.Name}'s legitimacy {Sign(d)}", d < 0, was.ToString(CultureInfo.InvariantCulture), them.Legitimacy.ToString(CultureInfo.InvariantCulture)));
        }
        if (me.Stress != b.Stress) { int d = me.Stress - b.Stress; items.Add(new StakeItem("stress", "brain", d, Sign(d), "Strain " + Sign(d), d < 0, b.Stress.ToString(CultureInfo.InvariantCulture), me.Stress.ToString(CultureInfo.InvariantCulture))); }
        if (me.Health != b.Health) { int d = me.Health - b.Health; items.Add(new StakeItem("health", "heart-organ", d, Sign(d), "Health " + Sign(d), d > 0, b.Health.ToString(CultureInfo.InvariantCulture), me.Health.ToString(CultureInfo.InvariantCulture))); }
        foreach (var k in me.Skills.Keys.Union(b.Skills.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            int was = b.Skills.GetValueOrDefault(k), now = me.Skill(k), d = now - was; if (d == 0) continue;
            items.Add(new StakeItem("skill:" + k, ChoiceStakes.SkillIcon(k), d, Sign(d), Cap(k.Replace('_', ' ')) + " " + Sign(d), d > 0, was.ToString(CultureInfo.InvariantCulture), now.ToString(CultureInfo.InvariantCulture)));
        }
        // learning banked toward a step not yet taken
        foreach (var k in me.Learning.Keys.Union(b.Learning.Keys).OrderBy(k => k, StringComparer.Ordinal))
            if (me.Skill(k) == b.Skills.GetValueOrDefault(k) && LearningItem(k, me.Skill(k), b.Learning.GetValueOrDefault(k), me.Learning.GetValueOrDefault(k)) is { } learnt) items.Add(learnt);
        if (me.CareerTrack == b.Track && me.CareerRank != b.Rank)
        {
            bool up = me.CareerRank > b.Rank;
            string was = content?.Careers.RankName(b.Track, b.Rank, era) ?? "", now = content?.Careers.RankName(me.CareerTrack, me.CareerRank, era) ?? "";
            items.Add(new StakeItem("career", "upgrade", me.CareerRank - b.Rank, up ? "Step up" : "Step down", up ? "A step up in the service" : "A step down in the service", up, was, now));
        }
        if (house.Title != b.Title)
        {
            bool up = (content?.Titles.RankOf(house.Title) ?? 0) >= (content?.Titles.RankOf(b.Title) ?? 0);
            string was = Progression.Title.StyleOf(b.Title, era), now = Progression.Title.StyleOf(house.Title, era);
            items.Add(new StakeItem("rank", "crown", up ? 1 : -1, up ? "Risen" : "Fallen", "The house is " + Article(now) + " now", up, Cap(was), Cap(now)));
        }
        foreach (var c in house.Claims.Except(b.Claims).OrderBy(c => c, StringComparer.Ordinal)) items.Add(new StakeItem("claim", "claim", 1, "Claim", "A claim to the rank of " + Progression.Title.StyleOf(c, era), true));
        foreach (var c in b.Claims.Except(house.Claims).OrderBy(c => c, StringComparer.Ordinal)) if (house.Title != c) items.Add(new StakeItem("claim", "claim", -1, "Claim gone", "The claim to the rank of " + Progression.Title.StyleOf(c, era) + " is gone", false));
        // wars begun and ended
        var enemies = w.EnemiesOf(house.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var e in enemies.Except(b.Enemies).OrderBy(e => e, StringComparer.Ordinal)) items.Add(new StakeItem("war", "war", 0, "War", "War with " + (w.House(e)?.Name ?? "another house"), false));
        foreach (var e in b.Enemies.Except(enemies).OrderBy(e => e, StringComparer.Ordinal)) items.Add(new StakeItem("peace", "peace", 0, "Peace", "Peace with " + (w.House(e)?.Name ?? "another house"), true));
        // worlds and provinces gained and lost
        var worlds = w.HoldingsOf(house.Id).Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in worlds.Except(b.Worlds).OrderBy(x => x, StringComparer.Ordinal)) items.Add(new StakeItem("world", "ringed-planet", 1, "+1", (w.Holding(id)?.Name ?? "A world") + " is yours", true));
        foreach (var id in b.Worlds.Except(worlds).OrderBy(x => x, StringComparer.Ordinal)) items.Add(new StakeItem("world", "ringed-planet", -1, "−1", (w.Holding(id)?.Name ?? "A world") + " is no longer yours", false));
        var provinces = w.ProvincesOf(house.Id).Where(x => x.h.OwnerId != house.Id).Select(x => x.h.Id + "#" + x.i).ToHashSet(StringComparer.Ordinal);
        foreach (var key in provinces.Except(b.Provinces).OrderBy(x => x, StringComparer.Ordinal)) items.Add(new StakeItem("province", "planet", 1, "+1", ProvinceName(w, key) + " is yours, under another house", true));
        foreach (var key in b.Provinces.Except(provinces).OrderBy(x => x, StringComparer.Ordinal)) items.Add(new StakeItem("province", "planet", -1, "−1", ProvinceName(w, key) + " is no longer yours", false));
        // the house's people: a death, one taken in or gone, a wedding
        var people = w.Characters.Values.Where(c => c.Alive && c.HouseId == house.Id).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in b.People.Except(people).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (w.Char(id) is not { } c) continue;
            items.Add(c.Alive ? new StakeItem("left", "family-tree", -1, "Leaves", c.Name + " leaves the house", false, PersonId: c.Id) : new StakeItem("death", "candle-light", 0, "Dies", c.Name + " is dead", false, PersonId: c.Id));
        }
        foreach (var id in people.Except(b.People).OrderBy(x => x, StringComparer.Ordinal))
            if (w.Char(id) is { } c) items.Add(new StakeItem("joined", "family-tree", 1, "Joins", c.Name + (c.Age == 0 ? " is born to the house" : " joins the house"), true, PersonId: c.Id));
        foreach (var m in w.Marriages.Where(m => !b.Weddings.Contains(m.A + "|" + m.B)))
        {
            var a = w.Char(m.A); var c = w.Char(m.B); if (a == null || c == null) continue;
            var ours = a.HouseId == house.Id ? a : c.HouseId == house.Id ? c : null; if (ours == null) continue; var other = ours == a ? c : a;
            items.Add(new StakeItem("marriage", "marriage", 1, ours.Id == me.Id ? "weds you" : "weds " + ours.Name, (ours.Id == me.Id ? "You wed " : ours.Name + " weds ") + other.Name, true, PersonId: other.Id));   // the chip names both: "Hadrian Orme weds Adria Cask" (the persona playtest, round 2, M-09)
        }
        // what each estate thinks of the house, and the Reach's trust in its magistrates
        if (content != null)
            foreach (var e in content.Policies.Estates)
            {
                int was = b.Estates.GetValueOrDefault(e.Id), now = PolicySystem.Approval(w, house.Id, e.Id), d = now - was; if (d == 0) continue;
                items.Add(new StakeItem("estate:" + e.Id, ChoiceStakes.EstateIcon(e.Id), d, Sign(d), e.Name + " " + Sign(d), d > 0, Counted.Figure(was), Counted.Figure(now)));
            }
        // the realm's goodwill, unrest and corruption, said as the choice's chip said them
        foreach (var k in ChoiceStakes.RealmKeys)
            if (ChoiceStakes.RealmItem(k, b.Realm.GetValueOrDefault(k), w.Counter(k) - b.Realm.GetValueOrDefault(k)) is { } realm) items.Add(realm);
        // and what each nation beyond thinks of the Reach
        foreach (var n in w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal))
            if (b.Nations.TryGetValue(n.Id, out var thought) && thought != n.Disposition) items.Add(ChoiceStakes.NationMoved(content, n.Id, thought, n.Disposition));
        // and the clock of each siege it presses
        foreach (var s in w.Sieges.Values.Where(s => s.BesiegerId == house.Id).OrderBy(s => s.HoldingId, StringComparer.Ordinal))
            if (b.Sieges.TryGetValue(s.HoldingId, out int spent) && spent != s.Turns) items.Add(ChoiceStakes.SiegeItem(w, s, spent, s.Turns));
        // the house's score in each war it was in before and is still in
        foreach (var war in w.Wars.Where(x => x.Involves(house.Id)).OrderBy(ScoreKey, StringComparer.Ordinal))
        {
            if (!b.Scores.TryGetValue(ScoreKey(war), out var was)) continue;
            int now = war.Score(house.Id), d = now - was; if (d == 0) continue;
            items.Add(new StakeItem("war_score", "war", d, Sign(d), $"War score {Sign(d)} in the war with {w.House(war.Other(house.Id))?.Name ?? "the enemy"}", d > 0, Num(was), Num(now)));
        }
        int trust = LadderSystem.Trust(w);
        if (trust != b.Trust) { int d = trust - b.Trust; items.Add(new StakeItem("trust", "tied-scroll", d, Sign(d), "Trust in the magistrates " + Sign(d), d > 0, b.Trust.ToString(CultureInfo.InvariantCulture), trust.ToString(CultureInfo.InvariantCulture))); }
        // the loyalty of the house's fleets, and the lawlessness of the regions: what a drill or a patrol does (persona playtest E7)
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && b.Loyalty.ContainsKey(f.Id)).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            int was = b.Loyalty[f.Id], d = f.Loyalty - was; if (d == 0) continue;
            items.Add(new StakeItem("loyalty:" + f.Id, "rally-the-troops", d, Sign(d), f.Name + ": loyalty " + Sign(d), d > 0, Num(was), Num(f.Loyalty)));
        }
        foreach (var (id, rs) in w.Regions.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            int was = b.Lawless.TryGetValue(id, out var v) ? v : LawlessAtStart(w, id), d = rs.Lawlessness - was; if (d == 0) continue;
            items.Add(new StakeItem("lawlessness:" + id, "threat", d, Sign(d), "Lawlessness in " + (w.Galaxy?.Region(id)?.Name ?? "a region") + " " + Sign(d), d < 0, Num(was), Num(rs.Lawlessness)));
        }
        foreach (var (id, rs) in w.Regions.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            int was = b.Allegiance.TryGetValue(id, out var v) ? v : AllegianceAtStart(w, id); if (rs.Allegiance == was) continue;
            items.Add(AllegianceItem(w, id, was, rs.Allegiance));
        }
        // what each person thinks of you, the largest moves first
        var regard = new List<StakeItem>();
        foreach (var r in w.Relationships)
        {
            if (r.ToId != me.Id || r.FromId == me.Id) continue;
            int was = b.Regard.TryGetValue(r.FromId, out var v) ? v : 0, d = r.Disposition - was; if (d == 0 || w.Char(r.FromId) is not { } who) continue;
            regard.Add(new StakeItem("regard", "shaking-hands", d, Sign(d), who.Name + " thinks " + (d > 0 ? "better" : "worse") + " of you", d > 0, Counted.Figure(was), Counted.Figure(r.Disposition), who.Id));
        }
        items.AddRange(regard.OrderByDescending(x => Math.Abs(x.Amount)).ThenBy(x => x.PersonId, StringComparer.Ordinal));
        // the warmth of a marriage of the house, and what one of the house thinks of another: "Kael Rourke +6 warmth", "Lucia Serval −6 regard
        // of Tarquin Serval" (the persona playtest, round 2, M-19: "Kael glad/not glad in text, no chip for Kael")
        foreach (var m in w.Marriages)
        {
            if (!b.Warmth.TryGetValue(m.A + "|" + m.B, out var was) || m.Warmth == was || w.Char(m.A) is not { } a || w.Char(m.B) is not { } c) continue;
            int d = m.Warmth - was; var ours = a.Id == me.Id || c.Id == me.Id ? me : a.HouseId == house.Id ? a : c; var mate = ours.Id == a.Id ? c : a;
            items.Add(new StakeItem("warmth", "marriage", d, Sign(d), (ours.Id == me.Id ? "Your marriage to " : ours.Name + "'s marriage to ") + mate.Name + " the " + (d > 0 ? "warmer" : "colder") + ": warmth " + Sign(d), d > 0,
                Num(was), Num(m.Warmth), ours.Id == me.Id ? mate.Id : ours.Id));
        }
        var between = new List<StakeItem>();
        foreach (var r in w.Relationships)
        {
            if (!Between(w, house.Id, me.Id, r)) continue;
            // a tie the act made is said only between two who were both of the house before it: one born or taken in has a chip of their own
            if (!b.Between.TryGetValue(r.FromId + "|" + r.ToId, out var was) && !(b.People.Contains(r.FromId) && b.People.Contains(r.ToId))) continue;
            int d = r.Disposition - was; if (d == 0 || w.Char(r.FromId) is not { } who || w.Char(r.ToId) is not { } whom) continue;
            between.Add(new StakeItem(ChoiceStakes.RegardOf + whom.Id, "shaking-hands", d, Sign(d), $"{who.Name} thinks {(d > 0 ? "better" : "worse")} of {whom.Name}", d > 0, Counted.Figure(was), Counted.Figure(r.Disposition), who.Id));
        }
        items.AddRange(between.OrderByDescending(x => Math.Abs(x.Amount)).ThenBy(x => x.PersonId, StringComparer.Ordinal).ThenBy(x => x.Kind, StringComparer.Ordinal));
        return items;
    }
    private static string ScoreKey(War war) => war.HouseA + "|" + war.HouseB;
    /// <summary>Whether a regard is one a result names between two others: both of the house, neither of them the head, both living. Only the
    /// house's own, so that a wedding's new kin do not crowd the box.</summary>
    private static bool Between(World w, string houseId, string headId, Relationship r) =>
        r.FromId != headId && r.ToId != headId && r.FromId != r.ToId && w.Char(r.FromId) is { Alive: true } f && w.Char(r.ToId) is { Alive: true } t && f.HouseId == houseId && t.HouseId == houseId;

    /// <summary>What a region's lawlessness was before anything kept it: where RegionSystem.StateOf starts it, read without keeping it.</summary>
    internal static int LawlessAtStart(World w, string id) =>
        (w.Galaxy?.RulesFor(w.Galaxy.Region(id)?.Ring ?? Praetoria.Core.Galaxy.Ring.Middle) ?? Praetoria.Core.Galaxy.RingRules.Default(Praetoria.Core.Galaxy.Ring.Middle)).LawlessnessStart;
    /// <summary>What a region's allegiance was before anything kept it: where RegionSystem.StateOf starts it.</summary>
    internal static int AllegianceAtStart(World w, string id) =>
        Math.Clamp(50 + (w.Galaxy?.RulesFor(w.Galaxy.Region(id)?.Ring ?? Praetoria.Core.Galaxy.Ring.Middle) ?? Praetoria.Core.Galaxy.RingRules.Default(Praetoria.Core.Galaxy.Ring.Middle)).Allegiance, 0, 100);
    /// <summary>A region's allegiance moved: "Allegiance in the Verge +2".</summary>
    internal static StakeItem AllegianceItem(World w, string id, int was, int now)
    {
        int d = now - was; return new StakeItem("allegiance:" + id, "flying-flag", d, Sign(d), "Allegiance in " + (w.Galaxy?.Region(id)?.Name ?? "a region") + " " + Sign(d), d > 0, Num(was), Num(now));
    }
    /// <summary>Learning banked toward a skill's next step, the step not yet taken: "+2 learning in law", 3 of 7 to 5 of 7. Null when none moved.</summary>
    internal static StakeItem? LearningItem(string skill, int level, int was, int now)
    {
        int d = now - was; if (d == 0) return null; int need = EducationSystem.Need(level);
        return new StakeItem("learning:" + skill, ChoiceStakes.SkillIcon(skill), d, Sign(d), Cap(skill.Replace('_', ' ')) + ": learning " + Sign(d) + " toward the next step", d > 0,
            was.ToString(CultureInfo.InvariantCulture) + " of " + need.ToString(CultureInfo.InvariantCulture), now.ToString(CultureInfo.InvariantCulture) + " of " + need.ToString(CultureInfo.InvariantCulture));
    }
    /// <summary>A regard asked to move that cannot, being at the end of the scale already (persona playtest round 1, H-23: "+8 regard" promised
    /// to one at +100, and the result said nothing changed): said as it is, so the promise is the result.</summary>
    public static StakeItem CappedRegard(Character who, int at) =>
        new("regard", "shaking-hands", 0, "0", at >= 100 ? $"{who.Name} already thinks as well of you as anyone can (+100), so nothing more" : $"{who.Name} already thinks as ill of you as anyone can (−100), so nothing worse", at >= 100, Counted.Figure(at), Counted.Figure(at), who.Id);
    private static string Sign(long n) => (n > 0 ? "+" : "−") + Math.Abs(n).ToString(CultureInfo.InvariantCulture);
    private static string Num(int n) => Counted.Figure(n);
    private static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
    private static string Held(long credits) => credits < 0 ? "−" + Money.Exact(-credits) : Money.Exact(credits);
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Article(string style) => style.Length == 0 ? "of no rank" : ("aeiouAEIOU".Contains(style[0]) ? "an " : "a ") + style + " house";
    private static string ProvinceName(World w, string key)
    {
        int at = key.LastIndexOf('#'); var h = w.Holding(key[..at]); int i = int.Parse(key[(at + 1)..], CultureInfo.InvariantCulture);
        return h != null && i < h.Provinces.Count ? h.Provinces[i].Name + " on " + h.Name : "A province";
    }
}
