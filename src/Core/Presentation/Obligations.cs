using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One thing your house has promised, or is owed, as it stands.</summary>
/// <param name="Kind">What kind of promise (<see cref="Obligations"/>).</param>
/// <param name="HouseId">The house it is between yours and.</param>
/// <param name="What">The promise in a sentence: "Your vote for The Grain Dole, promised to House Oriel".</param>
/// <param name="Status">Where it stands, and what keeps or breaks it.</param>
/// <param name="Tone">"warn" for one that will be broken or lost as things stand, "good" for one kept so far, "" otherwise.</param>
/// <param name="Due">The year by which it is kept, broken or forgotten, or 0 for one judged at the next count.</param>
public sealed record Obligation(string Kind, string HouseId, string What, string Status, string Tone, int Due);

/// <summary>
/// What your house has promised and is owed (docs/QOL_PLAYTEST.md, item 22: a vote promised or a repeal promised survived only as a line
/// of news): every word on a vote, given or taken, every repeal promised, every favour owed either way, the word to vote with your bench
/// and a place promised in a state you would found, each with where it stands. Read only, from the records the rules keep.
/// </summary>
public static class Obligations
{
    public const string YourVote = "your_vote", TheirVote = "their_vote", Repeal = "repeal", YouOwe = "you_owe", OwedYou = "owed_you", Stand = "stand", Place = "place";

    /// <summary>Everything promised and owed, yours first: the words you gave, the favours you owe, then what others owe you.</summary>
    public static List<Obligation> Of(World w, ContentDatabase? content = null)
    {
        var list = new List<Obligation>();
        string? mine = w.Protagonist?.HouseId; if (mine == null) return list;
        string Name(string houseId) => w.House(houseId)?.Name ?? "a house that is no more";
        string Side(int side) => side > 0 ? "for" : "against";

        // words on a vote, given and taken, judged at the count
        foreach (var p in w.VotePledges.Where(p => p.ByHouseId == mine || p.ToHouseId == mine).OrderBy(p => p.Turn).ThenBy(p => p.MotionId, StringComparer.Ordinal).ThenBy(p => p.ByHouseId, StringComparer.Ordinal))
        {
            var m = w.Motions.FirstOrDefault(x => x.Id == p.MotionId); if (m == null || !m.Open) continue;
            string motion = MotionName(w, m, content);
            if (p.ByHouseId == mine)
            {
                // a vote for a vote names the other motion (C-20)
                var backFor = p.Bargain ? w.VotePledges.FirstOrDefault(q => q.Bargain && q.ByHouseId == p.ToHouseId && q.ToHouseId == mine) : null;
                string why = p.Paid ? ", and paid for" : backFor != null && w.Motions.FirstOrDefault(x => x.Id == backFor.MotionId) is { } yours ? $", for its vote for {MotionName(w, yours, content)}" : p.Bargain ? ", for its vote on a motion of yours" : "";
                bool cast = m.Votes.TryGetValue(mine, out int now);
                var (status, tone) = cast && now == p.Side ? ($"Your house's vote stands {Side(p.Side)} it: kept at the count, at the year's end.", "good")
                    : cast ? ($"Your house's vote stands {(now == 0 ? "aside" : Side(now))}: the word is broken at the count unless you vote {Side(p.Side)} it.", "warn")
                    : ($"Your house has not voted on it: vote {Side(p.Side)} it before the count, at the year's end.", "warn");
                list.Add(new Obligation(YourVote, p.ToHouseId, $"Your vote {Side(p.Side)} {motion}, promised to {Name(p.ToHouseId)}{why}", status, tone, 0));
            }
            else
            {
                bool held = m.Votes.GetValueOrDefault(p.ByHouseId) == p.Side;
                var forMine = p.Bargain ? w.VotePledges.FirstOrDefault(q => q.Bargain && q.ByHouseId == mine && q.ToHouseId == p.ByHouseId) : null;
                string traded = forMine != null && w.Motions.FirstOrDefault(x => x.Id == forMine.MotionId) is { } theirsM ? $", for your vote for {MotionName(w, theirsM, content)}" : "";
                list.Add(new Obligation(TheirVote, p.ByHouseId, $"{Name(p.ByHouseId)} promised its vote {Side(p.Side)} {motion}{traded}",
                    held ? "Its vote stands as it promised; it is judged at the count, at the year's end." : "Its vote stands otherwise as things are: if it is so at the count, its word is broken.", held ? "good" : "warn", 0));
            }
        }

        // repeals promised
        foreach (var r in VoteMarks.RepealsPromised(w))
        {
            string status = r.From > w.Turn ? $"The chamber will hear it from year {r.From}. Move it by year {r.By}." : r.By > w.Turn ? $"Move it by year {r.By}: {Counted.Years(r.By - w.Turn + 1)} left, this one among them." : $"Move it this year: year {r.By} is the last.";
            list.Add(new Obligation(Repeal, r.HouseId, $"Move the repeal of {r.Law}, promised to {Name(r.HouseId)}", status, r.From <= w.Turn && r.By <= w.Turn + 1 ? "warn" : "", r.By));
        }

        // the word to vote at the next vote of your bench
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(VoteMarks.StandPrefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal))
        {
            string leaderId = key[VoteMarks.StandPrefix.Length..]; string bench = FactionSystem.Of(w, leaderId)?.Name ?? "your bench";
            list.Add(new Obligation(Stand, leaderId, $"Vote at the next vote of {bench} that {Name(leaderId)} votes in, promised in year {w.Counter(key)}",
                "Vote at it, for or against, and the word is kept; stay in your seat, and it is broken.", "", 0));
        }

        // favours your house owes
        foreach (var h in WealthSystem.IOwe(w, mine))
        {
            int given = w.Counter(WealthSystem.FavourKey(mine, h.Id)), forgotten = given + WealthSystem.FavourYears;
            var (status, tone) = WealthSystem.Apart(w, mine, h.Id) ? (Apart(w, mine, h.Id) + ": it lapses at the year's end.", "")
                : WealthSystem.CalledOn(w, mine, h.Id) is { } on ? ($"Called in at the count of its motion, {MotionName(w, on, content)}: vote for it and the account is even; vote otherwise and it is broken.", "warn")
                : DealingsSystem.Called(w, mine, h.Id) ? ($"Called in for coin: {h.Name} asks {Money.Credits(WealthSystem.CoinCall(w, mine, h.Id))}{WealthSystem.CoinCallWhy(w, mine, h.Id, owerIsYou: true)}. Pay it or refuse it on its page; unanswered by the year's end, it is taken as refused.", "warn")
                : ($"Not called in yet. {h.Name} calls it in {WealthSystem.CalledInSays(Money.Credits(WealthSystem.CoinCall(w, mine, h.Id)) + WealthSystem.CoinCallWhy(w, mine, h.Id, owerIsYou: true))}; uncalled, it is no longer spoken of in year {forgotten}.", "");
            list.Add(new Obligation(YouOwe, h.Id, $"Your house owes {h.Name} a favour, since year {given}", status, tone, forgotten));
        }

        // a world held under the house that gave it (docs/WEALTH.md, "A world asked for is patronage")
        foreach (var h in w.HoldingsOf(mine).Where(h => Patronage.Under(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var over = Patronage.Under(w, h)!;
            list.Add(new Obligation(YouOwe, over.Id, $"You hold {h.Name} under {over.Name}, which gave it to you, until year {h.HeldUnderUntil}",
                $"Its dues are paid to {over.Name} each year, as a province's are; they end in year {h.HeldUnderUntil}, or with a war between your houses.", "", h.HeldUnderUntil));
        }

        // a place promised in a state you would found
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine && w.WorldCounters.ContainsKey(PolitySystem.PromisedKey(h.Id, mine))).OrderBy(h => h.Id, StringComparer.Ordinal))
            list.Add(new Obligation(Place, h.Id, $"A place in the state you would found, promised to {h.Name} in year {w.Counter(PolitySystem.PromisedKey(h.Id, mine))}",
                $"It falls due if the state is founded with {h.Name} in it: {Money.Credits(PolitySystem.PromiseCredits)} a year to it for {Counted.Years(PolitySystem.PledgeYears)}. A ruler who cannot pay is thought the less of.", "", 0));

        // favours owed to your house
        foreach (var h in WealthSystem.OweMe(w, mine))
        {
            int given = w.Counter(WealthSystem.FavourKey(h.Id, mine)), forgotten = given + WealthSystem.FavourYears;
            bool open = w.Motions.Any(m => m.Open && m.ProposerHouseId == mine);
            var (status, tone) = WealthSystem.Apart(w, h.Id, mine) ? (Apart(w, mine, h.Id) + ": it lapses at the year's end, unspent.", "warn")
                : !PolitySystem.InReach(w, h.Id) ? ("It has left the Reach and its Senate: the favour waits.", "")
                : open ? ("It votes for your motion now before the Senate, and is spent at the count if it would not have voted for it of its own accord.", "good")
                : ($"It votes for the next motion your house moves; unspent, it is forgotten in year {forgotten}.", "");
            list.Add(new Obligation(OwedYou, h.Id, $"{h.Name} owes your house a favour, since year {given}", status, tone, forgotten));
        }
        return list;
    }

    private static string Apart(World w, string a, string b) => w.AtWar(a, b) ? $"You are at war with {w.House(b)?.Name ?? "it"}" : $"There is blood between your house and {w.House(b)?.Name ?? "it"}";

    /// <summary>A motion in a few words: its kind, and the law or the house it is about.</summary>
    public static string MotionName(World w, Motion m, ContentDatabase? content)
    {
        var def = content?.Motions.Def(m.Kind); string name = def?.Name ?? Counted.Lower(m.Kind.Replace('_', ' '));
        if (m.LawId.Length > 0 && content?.Policies.Law(m.LawId) is { } law) return $"{name} ({Counted.Lower(law.Name)}{(law.Option(m.LawOption) is { } op ? ": " + Counted.Lower(op.Name) : "")})";
        if (def?.Target == "house" && w.House(m.TargetId) is { } target) return $"{name} ({target.Name})";
        return name;
    }
}
