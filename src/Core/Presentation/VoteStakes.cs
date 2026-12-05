using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One house that minds how the player's house votes on a motion: what it wants (+1 carried, −1 thrown out, 0 nothing of its
/// own), and what its head would think of the player for a vote for it, against it, or none. <see cref="Kind"/> is "pledge", "favour",
/// "patron", "overlord", "bench", "follows" (it leans the way the player votes, by <see cref="Follows"/>), "mover" or "target".</summary>
public sealed record VoteStake(string Kind, string HouseId, string HouseName, string Accent, string Why, int Wants, int IfFor, int IfAgainst, int IfAbstain, int Follows = 0)
{
    /// <summary>Whether anything rides on the vote for this house's head: a regard that moves, or a vote that follows.</summary>
    public bool Counts => IfFor != 0 || IfAgainst != 0 || IfAbstain != 0 || Follows != 0;
    /// <summary>The line in words: "House Lucent, your patron, wants it carried: vote for it and its head thinks +5 of you; against, −15."</summary>
    public string Says
    {
        get
        {
            if (Kind == "follows") return $"{HouseName}: {Why}, and so it leans {Follows} the way you vote, for or against.";   // Why is said of the house as "it" (SenateSystem.YouSay)
            string wants = Wants > 0 ? "wants it carried" : Wants < 0 ? "wants it thrown out" : "minds it";
            if (!Counts) return $"{HouseName}, {Why}, {wants}. Its head keeps no account of how you vote on it.";
            var parts = new List<string>();
            if (IfFor != 0) parts.Add($"vote for it and its head thinks {Regard.Signed(IfFor)} of you");
            if (IfAgainst != 0) parts.Add($"{(parts.Count > 0 ? "against it" : "vote against it")}, {Regard.Signed(IfAgainst)}");
            if (IfAbstain != 0) parts.Add($"{(parts.Count > 0 ? "abstain" : "abstain and its head thinks")} {Regard.Signed(IfAbstain)}{(parts.Count > 0 ? "" : " of you")}");
            string unsaid = IfFor == 0 && Wants > 0 || IfAgainst == 0 && Wants < 0 ? " Your vote its way costs nothing." : "";
            return $"{HouseName}, {Why}, {wants}: {string.Join("; ", parts)}.{unsaid}";
        }
    }
}

/// <summary>Who minds how the player's house votes on a motion, on every motion, not only when a patron or an overlord has a wish
/// (docs/QOL_PLAYTEST.md, item 14: "who cares about a motion shows only sometimes"). Each figure is the rule that judges the vote at
/// the count: a word given (DealingsSystem.MotionCounted), a favour called in (WealthSystem.FavoursCalled), the patron
/// (SenateSystem.Resolve), the houses a province is held under (ProvinceSystem.NoteVotes), the bench's leader (FactionSystem.BreakWhip),
/// and the houses that lean the way the player votes (SenateSystem.YourWay). The house that moved it and the one it names are said too,
/// so that a motion with nothing riding on it says so.</summary>
public static class VoteStakes
{
    public static List<VoteStake> Of(World w, SenateSystem senate, Motion m, HoldingCatalog? holdings = null)
    {
        var list = new List<VoteStake>(); var me = w.Protagonist; var mine = me != null ? w.House(me.HouseId) : null; var def = senate.Motions.Def(m.Kind);
        if (mine == null || def == null || !m.Open) return list;
        bool Listed(string id) => list.Any(x => x.HouseId == id);
        void Add(string kind, House h, string why, int wants, int ifFor, int ifAgainst, int ifAbstain, int follows = 0)
        { if (h.Id != mine.Id && !World.Outsider(h.Id)) list.Add(new VoteStake(kind, h.Id, h.Name, h.AccentColor, why, wants, ifFor, ifAgainst, ifAbstain, follows)); }

        // a word given on this vote, kept or broken at the count
        foreach (var p in w.VotePledges.Where(p => p.MotionId == m.Id && p.ByHouseId == mine.Id).OrderBy(p => p.ToHouseId, StringComparer.Ordinal))
            if (w.House(p.ToHouseId) is { } to && !(p.Bargain && WealthSystem.Apart(w, to.Id, mine.Id)))
                Add("pledge", to, p.Paid ? "which bought your vote" : "to which you gave your word on this vote", p.Side,
                    p.Side > 0 ? DealingsSystem.PledgeKeptRegard : -DealingsSystem.PledgeBrokenRegard, p.Side < 0 ? DealingsSystem.PledgeKeptRegard : -DealingsSystem.PledgeBrokenRegard, -DealingsSystem.PledgeBrokenRegard);
        // a favour the player's house owes the mover, called in at this count
        if (w.House(m.ProposerHouseId) is { } mover && !SenateSystem.IsPetition(m) && WealthSystem.FavourOwed(w, mine.Id, mover.Id) && m.MovedFor != mine.Id && !WealthSystem.StrikesAt(m, mine.Id, def) && !WealthSystem.Apart(w, mine.Id, mover.Id))
            Add("favour", mover, "to which you owe a favour, called in at this count", 1, WealthSystem.FavourKept, -WealthSystem.FavourBroken, -WealthSystem.FavourBroken);
        // the patron
        if (w.House(mine.PatronId) is { } patron && senate.PatronWish(w, m, mine.Id) is var wish && wish != 0 && !Listed(patron.Id))
            Add("patron", patron, "your patron", wish, wish > 0 ? SenateSystem.ObligeRegard : SenateSystem.DefyRegard, wish < 0 ? SenateSystem.ObligeRegard : SenateSystem.DefyRegard, 0);
        // the houses a province is held under (its patron has noted the vote already: ProvinceSystem.NoteVotes)
        if (holdings != null)
            foreach (var (over, want, _, _, province) in ProvinceSystem.Wishes(w, holdings, m, def.Interest, def.Target == "house", mine.Id))
                if (!Listed(over.Id) && mine.PatronId != over.Id)
                    Add("overlord", over, $"which you hold {province} under", want, want > 0 ? SenateSystem.ObligeRegard : SenateSystem.DefyRegard, want < 0 ? SenateSystem.ObligeRegard : SenateSystem.DefyRegard, 0);
        // the bench's leader, against whose line a vote cast is a broken whip
        if (FactionSystem.Of(w, mine.Id) is { } bench && bench.LeaderHouseId != mine.Id && m.TargetId != mine.Id && w.House(bench.LeaderHouseId) is { } leader && !Listed(leader.Id)
            && senate.LeaderStance(w, m, bench) is var line && line != 0)
            Add("bench", leader, $"which leads {bench.Name}, your bench", line, line > 0 ? 0 : -FactionSystem.BreakWhipDisposition, line < 0 ? 0 : -FactionSystem.BreakWhipDisposition, 0);
        // the houses that lean the way the player votes (the rule of SenateSystem.YourWay, before any vote is cast)
        bool aimedAtMe = def.Target == "house" && m.TargetId == mine.Id && def.Interest is "commission" or "recognition" or "peace" or "censure" or "embargo" or "breakup";
        if (m.ProposerHouseId != mine.Id && !aimedAtMe)
            foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && h.Id != m.TargetId && !Listed(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
            {
                var (sway, ties) = OrderSystem.Sway(w, h, mine); int by = Math.Min(2, sway); if (by <= 0) continue;
                Add("follows", h, string.Join(", and ", ties.Select(SenateSystem.YouSay)), 0, 0, 0, 0, by);
            }
        // the house that moved it, and the one it names
        if (w.House(m.ProposerHouseId) is { } moved && !SenateSystem.IsPetition(m) && !Listed(moved.Id)) Add("mover", moved, "which moved it", 1, 0, 0, 0);
        if (def.Target == "house" && w.House(m.TargetId) is { } named && !Listed(named.Id))
            Add("target", named, "which it names", def.Interest is "censure" or "embargo" or "breakup" or "recall" or "reconquest" ? -1 : 1, 0, 0, 0);
        return list;
    }
}
