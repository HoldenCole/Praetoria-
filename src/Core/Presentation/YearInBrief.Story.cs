using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The parts of the year in brief that tell the year's story beside what the house was told (docs/EVENTS.md, "The year's story"): every
/// vote of the year in the Senate, how the house voted and what its whips and its purse did (the persona playtest, B-01); the count of
/// every office filled (B-02); the wars beyond the Reach begun and ended, and the free companies hired (B-03). Each part is a source in
/// <see cref="Sources"/>: an area that wants its own lines in the brief adds a source there, and its lines are sorted into the sections
/// by their kind. Read only.
/// </summary>
public static partial class YearInBrief
{
    /// <summary>The parts of a section, under a small heading of their own: the votes of the year and the count, in the Senate's.</summary>
    public const string Votes = "The votes", TheCount = "The count", Beyond = "Beyond the Reach", TheSeats = "The seats";

    /// <summary>The sources of the year in brief beyond the house's news: each gives lines for the year just ended (<c>year</c>). Add one
    /// here to give a system its own lines; keep each line's kind one of <see cref="Order"/>.</summary>
    public static readonly List<(string Name, Func<World, ContentDatabase, int, string, IEnumerable<BriefLine>> Lines)> Sources = new()
    {
        ("senate votes", SenateVotes),
        ("the count", Count),
        ("the seats", Seats),
        ("wars beyond", WarsBeyond),
        ("companies hired", CompaniesHired),
        ("the people", PeopleLines),   // deaths of those with a tie to you, and the year's slights (round 2, B-01, B-16; YearInBrief.People.cs)
        ("pointers", Pointers),   // a part of the game a newcomer would not find, pointed at once, the first year it matters (round 4; YearInBrief.Pointers.cs)
    };

    // ---------------- the seats ----------------

    /// <summary>A change over the year in the house's seats, and in the chamber's size, each with its cause (persona playtest, round 2,
    /// C-06): "Your house sits 9 now, from 13: lowered to Prefect (−2)".</summary>
    private static IEnumerable<BriefLine> Seats(World w, ContentDatabase content, int year, string mine)
    {
        var (me, chamber) = YearMoments.SenateFor(content).SeatsSay(w, mine);
        if (me is { } m) yield return new BriefLine(Senate, m.by < 0 ? "warn" : "good", m.text, "senate:chamber", Bold: true, Part: TheSeats);
        if (chamber is { } c) yield return new BriefLine(Senate, "info", c.text, "senate:chamber", Part: TheSeats);
    }

    // ---------------- the votes of the year ----------------

    /// <summary>One line for every vote of the year (B-01): its title, who moved it, the count ("carried 95 to 79"), how the house voted,
    /// and what its whips and its purse did. The house's own motions and those moved in its name first, and in bold; a motion about the
    /// house is never missing. Each opens the chamber's record.</summary>
    private static IEnumerable<BriefLine> SenateVotes(World w, ContentDatabase content, int year, string mine)
    {
        var senate = YearMoments.SenateFor(content); var lines = new List<(int order, BriefLine line)>();
        foreach (var m in w.Motions.Where(m => m.Resolved && m.ResolvedTurn == year).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            bool ours = m.ProposerHouseId == mine, inOurName = m.MovedFor == mine, about = m.TargetId == mine;
            string title = YearMoments.MotionTitle(w, content, senate, m), mover = ours ? "your house" : senate.ProposerName(w, m) + (inOurName ? " in your name" : "");
            // a motion struck by a veto: the count as it stood when struck, and who struck it (persona playtest, round 2, C-22)
            string count = m.Vetoed ? (m.ForWeight + m.AgainstWeight > 0 ? $"{(m.ForWeight > m.AgainstWeight ? "carrying" : "failing")} {m.ForWeight} to {m.AgainstWeight} as the benches leaned, then struck by the veto of {Vetoer(w, content, m)}" : $"struck by the veto of {Vetoer(w, content, m)}")
                : m.Withdrawn.Length > 0 ? $"withdrawn before the count: {m.Withdrawn}"
                : m.Passed ? $"carried {m.ForWeight} to {m.AgainstWeight}" : $"thrown out, {m.ForWeight} to {m.AgainstWeight}";
            var says = new List<string>();
            if (!ours && m.Withdrawn.Length == 0 && m.Votes.TryGetValue(mine, out int vote))
                // the head's own vote said as such (C-01); a motion struck by a veto had no vote, only what was declared or counted before it
                // (the playtest of 2026-12, newcomer I25: "as declared before the veto" of a vote never declared)
                says.Add(m.Vetoed ? (m.Declared.ContainsKey(mine) ? "You had declared your house " : "Your house was counted ") + (vote > 0 ? "for it" : vote < 0 ? "against it" : "standing aside") + " before the veto."
                    : (vote > 0 ? "Your house voted for it" : vote < 0 ? "Your house voted against it" : "Your house stood aside") + (m.Declared.ContainsKey(mine) ? ", as you declared" : "") + ".");
            // a vote nobody declared that settled the matter is said in so many words (the price trend, 2026-12-24: "my inaction decided a law
            // without telling me at year end")
            bool settled = !ours && !m.Vetoed && m.Withdrawn.Length == 0 && !m.Declared.ContainsKey(mine) && m.Votes.TryGetValue(mine, out int silent) && silent != 0 && (silent > 0) == m.Passed
                && w.House(mine) != null && (m.Passed ? m.ForWeight - senate.Weight(w, mine) <= m.AgainstWeight : m.AgainstWeight - senate.Weight(w, mine) < m.ForWeight);
            if (settled) says.Add($"You had said nothing, so it voted as it leaned, and without it the motion would have {(m.Passed ? "failed" : "carried")}.");
            says.AddRange(Whips(w, m, mine));
            if (m.Swing.Length > 0 && !m.Vetoed) says.Add(char.ToUpperInvariant(m.Swing[0]) + m.Swing[1..] + ".");   // a count far from the year's forecast: who moved, and why (C-02)
            if (!m.Vetoed && m.Withdrawn.Length == 0 && Speeches.AtTheCount(w, m, mine) is { Length: > 0 } speech) says.Add(speech);   // what a speech of yours did (C-15)
            string tone = ours || inOurName ? (m.Passed && !m.Vetoed ? "good" : "warn") : about ? (m.Passed && !m.Vetoed ? (AgainstTheHouse(content, m) ? "warn" : "good") : "info") : "info";
            // a house's motion about itself: "Commission: House Ferro, its own motion", not "moved by House Ferro" after its name (round 3)
            string by = !ours && !inOurName && m.TargetId == m.ProposerHouseId && content.Motions.Def(m.Kind) is { Target: "house" } own ? (own.Rank ? "its own petition" : "its own motion") : $"moved by {mover}";
            string text = $"{title}, {by}: {count}.{(says.Count > 0 ? " " + string.Join(" ", says) : "")}";
            lines.Add((ours || inOurName ? 0 : about ? 1 : 2, new BriefLine(Senate, tone, text, "senate:chamber", Bold: ours || inOurName || about, Part: Votes)));
        }
        return lines.OrderBy(x => x.order).Select(x => x.line);
    }

    /// <summary>A motion that, carried, falls on the house it names: a censure, a breaking up, a recall, an embargo.</summary>
    private static bool AgainstTheHouse(ContentDatabase content, Motion m) => m.Kind is "censure" or "breakup" or "recall" or "embargo" or "annul";

    /// <summary>What the house's whips and purse did at a vote: "Your whips turned House Quill and House Sato"; "House Vey voted your way of
    /// its own accord"; "Your whips on House Rourke did not hold: it voted the other way" (persona playtest, round 2, C-03: "worked and
    /// failed in one clause"); "your purse bought House Vey's vote". A house the whip moved only as far as standing aside is said as that,
    /// as the count's own "who moved" says it, never as a whip that did not hold (round 3: "did not hold: it voted the other way" and, in the
    /// same paragraph, "went from against to standing aside: your whip turned it").</summary>
    private static IEnumerable<string> Whips(World w, Motion m, string mine)
    {
        string prefix = mine + "→"; var turned = new List<string>(); var anyway = new List<string>(); var not = new List<string>(); var moved = new List<string>(); var aside = new List<string>();
        var benchOnly = new List<(string leader, List<string> came, int cameSeats, List<string> aside, int asideSeats)>();
        foreach (var t in m.Lobbied.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Select(x => x[prefix.Length..]).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (m.BoughtBy.GetValueOrDefault(t) == mine && !m.Lobby.ContainsKey(t)) continue;   // a purse, said below
            int pushed = Math.Sign(m.Lobby.GetValueOrDefault(t)), voted = Math.Sign(m.Votes.GetValueOrDefault(t)); string name = w.House(t)?.Name ?? t;
            if (pushed == 0) continue;   // whipped both ways, to nothing: there is no whip to say
            var held = WhipHeld(m, t, pushed, voted);
            // a whip on a bench's leader that did not turn the leader may still have turned its bench, which leans half its lobbying
            // with it: said as such, not as a whip that failed (round 3: "Your whips on House Harker did not hold", on a count that
            // matched the forecast with Harker's whip counted)
            var bench = held == Held.Not && FactionSystem.Of(w, t) is { } f && f.LeaderHouseId == t
                ? f.Members.Where(x => x != t && !m.Lobbied.Contains(prefix + x) && m.Marks.GetValueOrDefault(x) == SenateSystem.MarkWhipped).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
            // a member that came only as far as standing aside is said so, not as one that came your way (round 4, politician I27)
            if (bench.Count > 0)
            {
                var came = bench.Where(x => Math.Sign(m.Votes.GetValueOrDefault(x)) == pushed).ToList(); var stood = bench.Except(came).ToList();
                benchOnly.Add((name, came.Select(x => w.House(x)?.Name ?? x).ToList(), came.Sum(x => m.Seats.GetValueOrDefault(x)), stood.Select(x => w.House(x)?.Name ?? x).ToList(), stood.Sum(x => m.Seats.GetValueOrDefault(x)))); continue;
            }
            if (held == Held.Turned) turned.Add(name);
            else if (held == Held.Anyway) anyway.Add(name);
            else if (held == Held.Aside) moved.Add(name);
            else if (voted == 0) aside.Add(name);
            else not.Add(name);
        }
        static string It(List<string> l) => l.Count == 1 ? "it" : "them";
        static string Its(List<string> l) => l.Count == 1 ? "it" : "they";
        static string Whip(List<string> l) => l.Count == 1 ? "whip" : "whips";
        foreach (var (leader, came, cameSeats, stood, stoodSeats) in benchOnly)
            yield return came.Count > 0
                ? $"Your whip on {leader} did not turn it, but its bench followed the whip: {Join(came)} ({Praetoria.Core.Counted.Seats(cameSeats)}) came your way{(stood.Count > 0 ? $", and {Join(stood)} ({Praetoria.Core.Counted.Seats(stoodSeats)}) only as far as standing aside" : "")}."
                : $"Your whip on {leader} did not turn it, but its bench followed the whip as far as standing aside: {Join(stood)} ({Praetoria.Core.Counted.Seats(stoodSeats)}).";
        if (turned.Count > 0) yield return $"Your {Whip(turned)} turned {Join(turned)}.";
        if (moved.Count > 0) yield return $"Your {Whip(moved)} moved {Join(moved)} to stand aside, though not to vote your way.";
        if (anyway.Count > 0) yield return $"{Join(anyway)} voted your way of {(anyway.Count == 1 ? "its" : "their")} own accord: the {(anyway.Count == 1 ? "whip was" : "whips were")} not needed.";
        if (aside.Count > 0) yield return $"Your {Whip(aside)} on {Join(aside)} did not bring {It(aside)} over: {Its(aside)} stood aside.";
        if (not.Count > 0) yield return $"Your {Whip(not)} on {Join(not)} did not hold: {Its(not)} voted the other way.";
        var bought = m.BoughtBy.Where(kv => kv.Value == mine).Select(kv => w.House(kv.Key)?.Name ?? kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
        if (bought.Count > 0) yield return $"Your purse bought the {(bought.Count == 1 ? "vote" : "votes")} of {Join(bought)}.";
    }
    /// <summary>How a whip did at the count.</summary>
    public enum Held { Turned, Anyway, Aside, Not }
    /// <summary>Whether a whip held, by the roll call (persona playtest, round 3: "did not hold" said of a whip that turned a house from
    /// against to standing aside, and of a count that matched the forecast with the whip holding). The vote went the whip's way: it turned
    /// the house (the roll marks it so: without the whip it would have voted otherwise) or the house came of its own accord. The vote fell
    /// short of the whip's way but the roll marks it turned: the whip moved it as far as standing aside, and held. Anything else did not
    /// hold: the house voted the other way, or stood aside where it would have stood aside anyway.</summary>
    public static Held WhipHeld(Motion m, string houseId, int pushed, int voted)
    {
        bool marked = m.Marks.GetValueOrDefault(houseId) == SenateSystem.MarkWhipped;
        if (pushed != 0 && voted == pushed) return marked || m.Marks.Count == 0 && !m.Seats.ContainsKey(houseId) ? Held.Turned : Held.Anyway;
        if (pushed != 0 && marked && voted != -pushed) return Held.Aside;
        return Held.Not;
    }

    /// <summary>Who struck a motion with a veto: the consul by name and office ("Quintus Harker, Junior Consul"), or the house.</summary>
    private static string Vetoer(World w, ContentDatabase content, Motion m)
    {
        if (w.Char(m.VetoedBy) is { } v) return v.Name;
        foreach (var o in OfficeSystem.HeldBy(w, m.VetoedBy).OrderBy(o => o.OfficeId, StringComparer.Ordinal))
            if (content.Offices.Def(o.OfficeId) is { Veto: true } od && w.Char(o.CharacterId) is { } c) return $"{c.Name}, {od.Name}";
        return w.House(m.VetoedBy)?.Name ?? "the consul";
    }
    private static string Join(IReadOnlyList<string> names) => names.Count <= 1 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

    // ---------------- the count ----------------

    /// <summary>Each office filled in the year (B-02): who was chosen, with their votes; where the last seat went and who was first left
    /// out, with their place in the field; the house's own candidates marked. And the consuls' count, as the Senate gave it.</summary>
    private static IEnumerable<BriefLine> Count(World w, ContentDatabase content, int year, string mine)
    {
        var consuls = w.ConsulCounts.Where(c => c.Turn == year).OrderByDescending(c => c.Votes).ThenBy(c => c.HouseId, StringComparer.Ordinal).ToList();
        bool suffect = consuls.Count > 0 && consuls.All(c => c.Suffect);   // a chair left empty by a death in the term, filled for the rest of it (D-02)
        if (consuls.Count > 0)
        {
            var chosen = consuls.Where(c => c.Won).ToList(); var first = consuls.FirstOrDefault(c => !c.Won);
            bool stood = consuls.Any(c => c.HouseId == mine), won = chosen.Any(c => c.HouseId == mine);
            string said = string.Join(" and ", chosen.Select(c => $"{c.Name}{Of(w, c, mine)} as {c.Rung} with {Praetoria.Core.Counted.Figure(c.Votes)}"));
            int gap = first != null && chosen.Count > 0 ? chosen.Min(c => c.Votes) - first.Votes : 0;
            string left = first != null ? $"; the first left out was {first.Name}{Of(w, first, mine)}, with {Praetoria.Core.Counted.Figure(first.Votes)}, {(gap > 0 ? Praetoria.Core.Counted.Of(gap, "vote") + " short" : "level with the last chosen")}" : "";
            string ours = stood && !won && consuls.FirstOrDefault(c => c.HouseId == mine) is { } me && me != first ? $" Your house's candidate, {me.Name}, had {Praetoria.Core.Counted.Figure(me.Votes)}, {Place(consuls.IndexOf(me) + 1)} of {Praetoria.Core.Counted.Word(consuls.Count)}." : "";
            // a chair nobody was chosen for is said, so one name is not read as the whole count (round 4, dynast W42: "The consuls:" named one)
            var empty = suffect ? new List<string>() : ElectionSystem.ConsulOffices(content.Offices).Where(o => chosen.All(c => c.RungId != o.Id)).Select(o => o.Name).ToList();
            if (chosen.Count > 0 && empty.Count > 0) left += $"; no other house stood, and the {Join(empty)}'s chair is empty";
            yield return new BriefLine(Senate, won ? "good" : "info", $"{(suffect ? "The suffect consul, for the rest of the term" : chosen.Count == 1 ? "The consul" : "The consuls")}: {said}{left}.{ours}", "senate:offices", consuls.FirstOrDefault(c => c.HouseId == mine)?.CharacterId ?? "", Bold: stood, Part: TheCount);
        }
        foreach (var rung in w.Counts.Where(c => c.Turn == year).GroupBy(c => c.RungId).OrderByDescending(g => content.Offices.Rungs.ToList().FindIndex(r => r.Id == g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            var field = rung.OrderByDescending(c => c.Votes).ThenBy(c => c.CharacterId, StringComparer.Ordinal).ToList(); var chosen = field.Where(c => c.Won).ToList();
            if (chosen.Count == 0) continue;
            var first = field.FirstOrDefault(c => !c.Won); int last = chosen.Min(c => c.Votes);
            // the rung's true seats, and those left empty when too few stood (persona playtest, round 2, D-04: "Quaestor, 2 seats" for a four-seat rung)
            int all = content.Offices.Rung(rung.Key)?.Seats ?? chosen.Count, open = Math.Max(0, all - chosen.Count);
            string name = field[0].Rung, seats = (all == 1 ? "one seat" : Praetoria.Core.Counted.Of(all, "seat")) + (open > 0 ? $", {Praetoria.Core.Counted.Word(open)} of them left empty for want of candidates" : "");
            string who = string.Join(", ", chosen.Take(4).Select(c => $"{c.Name}{Mark(w, c, mine)} {Praetoria.Core.Counted.Figure(c.Votes)}")) + (chosen.Count > 4 ? $", and {Praetoria.Core.Counted.Of(chosen.Count - 4, "other")}" : "");
            string outOf = first != null ? $" The last seat went at {Praetoria.Core.Counted.Figure(last)}; {first.Name}{Mark(w, first, mine)}, with {Praetoria.Core.Counted.Figure(first.Votes)}, was {Place(field.IndexOf(first) + 1)} of {Praetoria.Core.Counted.Word(field.Count)}." : $" Nobody else stood.";
            var mineOut = field.Where(c => !c.Won && c.HouseId == mine && c != first).Select(c => $"{c.Name}{(Ties.WorthAfter(w, c.CharacterId) is { Length: > 0 } t ? t : " of your house")} had {Praetoria.Core.Counted.Figure(c.Votes)}, {Place(field.IndexOf(c) + 1)}.").ToList();
            var ours = field.FirstOrDefault(c => c.HouseId == mine);
            yield return new BriefLine(Senate, ours == null ? "info" : ours.Won ? "good" : "info", $"{name}, {seats}: {who}.{outOf}{(mineOut.Count > 0 ? " " + string.Join(" ", mineOut) : "")}", "senate:ladder", ours?.CharacterId ?? "", Bold: ours != null, Part: TheCount);
        }
    }
    private static string Of(World w, CountRecord c, string mine) => c.HouseId == mine ? " of your house" : c.CharacterId.Length > 0 && w.House(c.HouseId) is { } h ? " of " + h.Name : "";
    /// <summary>Who one in the count is to the head, in brackets after the name: kin first ("your wife"), then the house, then an enemy of
    /// record, the Academy year or a friend (round 3: "Lucan Corwin and Tavish Thalen, my rival and my rival in love, were both elected
    /// quaestor the same year. Nobody says so.").</summary>
    private static string Mark(World w, CountRecord c, string mine)
    {
        var tie = w.Protagonist is { } me && w.Char(c.CharacterId) is { } who ? Ties.Of(w, me, who) : default;
        string worth = w.Protagonist is { } p && w.Char(c.CharacterId) is { } o ? Ties.Worth(w, p, o) : "";
        return tie.Kin && worth.Length > 0 ? $" ({worth})" : c.HouseId == mine ? " (your house)" : worth.Length > 0 ? $" ({worth})" : "";
    }
    private static string Place(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", 8 => "eighth", 9 => "ninth", 10 => "tenth", 11 => "eleventh", 12 => "twelfth", _ => n + "th" };

    // ---------------- the wars beyond ----------------

    /// <summary>The wars of the Reach beyond its borders, as the chronicle has them (B-03): begun by the Senate's vote, made on the Reach,
    /// made by a house on its own account; won, lost, bought off or let lie; the terms of the peace. The first sentence of each.</summary>
    private static IEnumerable<BriefLine> WarsBeyond(World w, ContentDatabase content, int year, string mine)
    {
        // bare, for a name said mid-sentence is "the Vashti Khanates"
        var names = content.Nations.Defs.Select(d => global::Praetoria.Core.Counted.Bare(d.Name)).Where(n => n.Length > 0).ToList(); if (names.Count == 0) yield break;
        string house = w.House(mine)?.Name ?? "\u0000";
        foreach (var e in w.History.Where(e => e.Turn == year))
        {
            string t = e.Text; if (!names.Any(n => t.Contains(n, StringComparison.Ordinal))) continue;
            bool begun = t.StartsWith("The Reach is at war with ", StringComparison.Ordinal) || t.Contains(" makes war on the Reach", StringComparison.Ordinal) || t.StartsWith("The Senate makes the war with ", StringComparison.Ordinal)
                || (t.Contains(" makes war on ", StringComparison.Ordinal) && t.Contains("on its own account", StringComparison.Ordinal));
            bool won = t.Contains(" is beaten, and is made a client", StringComparison.Ordinal) || t.Contains(" sues for peace", StringComparison.Ordinal) || t.StartsWith("Terms with ", StringComparison.Ordinal) && !t.Contains("is ceded", StringComparison.Ordinal);
            bool lost = t.StartsWith("The war with ", StringComparison.Ordinal) && t.Contains(" is lost", StringComparison.Ordinal) || t.StartsWith("Terms with ", StringComparison.Ordinal) && t.Contains("is ceded", StringComparison.Ordinal);
            bool over = t.Contains(" buys its peace", StringComparison.Ordinal) || t.Contains(" gutters out", StringComparison.Ordinal) || t.Contains("the Senate's peace with ", StringComparison.Ordinal)
                || t.StartsWith("A white peace with ", StringComparison.Ordinal) || t.Contains(" makes its own peace with ", StringComparison.Ordinal) || t.StartsWith("The Senate votes peace with ", StringComparison.Ordinal);
            if (!begun && !won && !lost && !over) continue;
            bool ours = t.Contains(house, StringComparison.Ordinal);
            yield return new BriefLine(War, lost ? "warn" : won ? "good" : begun ? (ours ? "warn" : "info") : "info", FirstSentence(t), "military:beyond", Bold: ours, Part: Beyond);
        }
    }
    /// <summary>A chronicle entry's first sentence, or its first two when the first ends in a colon's terms.</summary>
    internal static string FirstSentence(string t)
    {
        int at = t.IndexOf(". ", StringComparison.Ordinal);
        return at > 0 && at < t.Length - 2 ? t[..(at + 1)] : t;
    }

    // ---------------- the free companies ----------------

    /// <summary>A free company the house hired in the year (B-03; one that left the house's service, or went over to another, is told
    /// to the house and comes in with its news).</summary>
    private static IEnumerable<BriefLine> CompaniesHired(World w, ContentDatabase content, int year, string mine)
    {
        foreach (var c in w.FreeCompanies.Values.Where(c => c.HiredBy == mine && c.Since == year).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var d = content.Companies.Def(c.Id); string name = d?.Name ?? c.Id;
            int hulls = w.Fleets.TryGetValue(c.FleetId, out var f) ? f.Strength : c.Ships.Values.Sum();
            yield return new BriefLine(War, "info", $"{name} {(name.StartsWith("The ", StringComparison.Ordinal) ? "are" : "is")} in your pay: {Praetoria.Core.Counted.Hulls(hulls)}, for {Praetoria.Core.Money.Credits(c.Pay)} a year.", "military");
        }
    }
}
