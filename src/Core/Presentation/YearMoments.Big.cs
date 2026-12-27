using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The big moments that used to pass as one line in a chronicle of sixty (docs/EVENTS.md, "The big moments"; the persona playtest, wish 1):
/// a knife at the head or the main line, the head's own knife finding its mark or traced home, a friend lost, the house risen a rank, the
/// count of an election for the head or the main line, a verdict on one of them, and a war ended, won or lost, with its whole account.
/// Each is a moment with faces like the rest of <see cref="YearMoments"/>; only the gravest stand in front as cards
/// (<see cref="YearMoments.CardAt"/>: the knives at the main line and the head's own, and a war that was fought ending). The rest are lines
/// of the year in brief, and the greatest of the year leads it as its banner (<see cref="YearInBrief.Greatest"/>). Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Knife = "knife", Friend = "friend", RankWon = "rank_won", Election = "election", Verdict = "verdict",
        WarWon = "war_won", WarLost = "war_lost", WarOver = "war_over";

    /// <summary>What each big moment weighs, beside the weights of <see cref="YearMoments"/>: from <see cref="CardAt"/> up a card stands in
    /// front after End Year; below it the moment is a line, and may be the banner of the year in brief.</summary>
    public const int KnifeAtYou = 87, KnifeAtKin = 86, YourKnifeKilled = 85, YourKnifeMissed = 83, WarEnded = 83,
        RankRises = 83, HeadElected = 81, FriendDies = 82, HeadConvicted = 75, KinConvicted = 73, HeadAcquitted = 71, HeadNotElected = 69,
        KinAcquitted = 67, KinElected = 65, Ruled = 63, Prosecuted = 61, KnifeAtHouse = 59, ChargeLapsed = 57, WarUnfought = 52, KinOfHouseConvicted = 62;
    /// <summary>A charge the house brought against the head of a house or a magistrate, heard: a card (round 2, E-05: "a verdict moment").</summary>
    public const int TheGreatTried = CardAt;

    private static void Big(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        KnivesAt(w, head, house, year, list);
        OwnKnives(w, head, year, list);
        FriendsLost(w, head, year, list);
        Counts(w, head, house, year, list);
        Verdicts(w, content, head, house, year, list);
        WarsEnded(w, head, house, year, list);
        WarsBeyondEnded(w, head, house, year, list);
    }

    /// <summary>The main line: the head's wife or husband, children, parents, brothers and sisters, and the heir.</summary>
    private static bool Close(World w, Character head, Character c) =>
        c.Id != head.Id && (Wed(w, head, c) || ChildOf(c, head) || ChildOf(head, c) || Siblings(head, c) || DynastySystem.FindHeir(w, head)?.Id == c.Id
            || w.GetRelationship(head.Id, c.Id)?.Bond == BondType.Blood);

    // ---------------- the knives ----------------

    /// <summary>A knife sent at one of the house that missed (one that killed is the death's card, which says whose it was).</summary>
    private static void KnivesAt(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var k in w.Knives.Where(k => k.Year == year && !k.Killed && !k.ByPlayer && k.TargetHouseId == house.Id && k.ActorHouseId != house.Id))
        {
            if (w.Char(k.TargetId) is not { } t) continue;
            var actor = w.Char(k.ActorId); var foe = w.House(k.ActorHouseId);
            bool you = t.Id == head.Id; string tie = Tie(w, head, t);
            int weight = you ? KnifeAtYou : Close(w, head, t) ? KnifeAtKin : KnifeAtHouse;
            string whose = actor != null ? actor.Name + (foe != null ? " of " + foe.Name : "") : foe?.Name ?? "another house";
            string why = k.For.Length > 0 && foe != null ? $" It was {foe.Name}'s, for {k.For}: there is blood between the houses." : "";
            string title = you ? "An attempt on your life" : tie.StartsWith("your ", StringComparison.Ordinal) ? "An attempt on " + tie : "An attempt on " + t.Name;
            var around = new List<MomentFace>();
            if (actor != null) around.Add(new MomentFace(actor.Id, Join(foe != null && Economy.HeadOf(w, foe)?.Id == actor.Id ? "head of " + foe.Name : foe != null ? "of " + foe.Name : "", "sent the knife")));
            if (!you) around.Add(new MomentFace(head.Id, "you"));
            list.Add(new Moment(Knife, "knife:" + t.Id + ":" + k.ActorId + ":" + k.Year, weight, "A knife", title,
                $"Someone tried to kill {(you ? "you" : t.Name)}, and failed. The trail leads to {whose}.{why}", "Remember it", "knife",
                new[] { new MomentFace(t.Id, you ? "you · unhurt" : Join(tie, "unhurt")) }, around, k.ActorHouseId,
                // said where the house was told of it (an alert about the house that sent it), so the brief says it once
                k.ActorHouseId, YearInBrief.Other, "warn", $"An attempt on {(you ? "your life" : t.Name)} failed, and the trail leads to {whose}.", "houses"));
        }
    }

    /// <summary>The head's own knife: it killed, traced or not, or it missed and was traced home.</summary>
    private static void OwnKnives(World w, Character head, int year, List<Moment> list)
    {
        foreach (var k in w.Knives.Where(k => k.Year == year && k.ByPlayer))
        {
            if (w.Char(k.TargetId) is not { } t) continue;
            var theirs = w.House(k.TargetHouseId); string theirName = theirs?.Name ?? "their house", of = theirs != null ? " of " + theirs.Name : "";
            if (k.Killed)
            {
                var now = theirs != null ? Economy.HeadOf(w, theirs) : null;
                string heads = k.TargetWasHead && now != null && theirs != null
                    ? $" {now.Name} is head of {theirs.Name} now{(now.Age < DynastySystem.AgeOfMajority ? $", at {Counted.Word(now.Age)}, under a regent" : "")}." : "";
                string text = $"{t.Name}{of} died at {t.Age}, by a knife in the dark, as you ordered. "
                    + (k.Traced ? $"{Cap(theirName)} knows whose hand it was, and there is blood between your houses now." : "Nothing is proven.") + heads;
                var around = new List<MomentFace>();
                if (DynastySystem.Spouse(w, t) is { } left) around.Add(new MomentFace(left.Id, $"{His(t)} {(F(left) ? "widow" : left.Sex == "male" ? "widower" : "spouse")}"));
                if (k.TargetWasHead && now != null && theirs != null && around.All(a => a.Id != now.Id)) around.Add(new MomentFace(now.Id, "head of " + theirs.Name + " now"));
                around.Add(new MomentFace(head.Id, "you · gave the order"));
                list.Add(new Moment(Knife, "knife:" + t.Id + ":" + k.Year, YourKnifeKilled, k.Traced ? "Blood" : "A knife", $"{t.Name} is dead", text, "So be it", "knife",
                    new[] { new MomentFace(t.Id, Join(k.TargetWasHead && theirs != null ? "head of " + theirs.Name : of.Trim(), $"died at {t.Age}")) }, around, k.TargetHouseId,
                    t.Id, YearInBrief.War, k.Traced ? "warn" : "good",
                    k.Traced ? $"{t.Name}{of} is dead by your order, and {theirName} knows whose hand it was." : $"{t.Name}{of} is dead by your order. Nothing is proven.", "houses")
                { Seq = DiedSeq(w, t) });   // the deed before what answers it (round 2, B-03)
            }
            else
                list.Add(new Moment(Knife, "knife:" + t.Id + ":" + k.Year, YourKnifeMissed, "A knife", "The knife missed",
                    $"Your attempt on {t.Name}{of} failed, and the trail leads to you. {Cap(theirName)} knows it, and the Reach will hear of it.", "Brace for it", "knife",
                    new[] { new MomentFace(t.Id, Join(of.Trim(), "unhurt")) }, new[] { new MomentFace(head.Id, "you · gave the order") }, k.TargetHouseId,
                    t.Id, YearInBrief.War, "warn", $"Your attempt on {t.Name}{of} failed, and the trail leads to you.", "houses"));
        }
    }

    /// <summary>A death by a knife, as the death's card says it: whose it was, or that nothing is proven.</summary>
    private static string KnifeSays(World w, Character dead, int year)
    {
        if (w.Knives.LastOrDefault(k => k.TargetId == dead.Id && k.Killed && k.Year >= year && !k.ByPlayer) is not { } k) return "";
        if (!k.Traced) return " Nothing is proven.";
        var actor = w.Char(k.ActorId); var foe = w.House(k.ActorHouseId);
        string whose = actor != null ? actor.Name + (foe != null ? " of " + foe.Name : "") : foe?.Name ?? "another house";
        return $" The trail leads to {whose}." + (k.For.Length > 0 && foe != null ? $" It was {foe.Name}'s, for {k.For}." : "");
    }

    // ---------------- a friend lost ----------------

    /// <summary>An old friend of the head's who died in the year: a friend of eight years and more (docs/LIFE.md,
    /// <see cref="LifeSystem.OldTieYears"/>), written into the head's life with whom it was. A card, as an old enemy's death is (the persona
    /// round, the family player: "Oren's death got one line; a consul I never met got a card").</summary>
    private static void FriendsLost(World w, Character head, int year, List<Moment> list)
    {
        if (head.Life == null) return;
        const string Mark = ", a friend of ";
        // a friend lost, not an old enemy outlived: both are written under "friend" with whom it was, and an enemy's death has its own
        // card (the Old Lion playthrough, 2026-12-16: an uncle who took up the old head's quarrel was mourned as "your friend" beside
        // the card that said he was your enemy)
        foreach (var d in head.Life.Deeds.Where(d => d.Kind == "friend" && d.About.Length > 0 && d.Turn == year && d.Text.Contains(Mark, StringComparison.Ordinal)))   // dated with the year it is written under: told once (round 2, B-02)
        {
            if (w.Char(d.About) is not { Alive: false } f) continue;
            var theirs = w.House(f.HouseId); string of = theirs != null ? " of " + theirs.Name : "";
            int at = d.Text.IndexOf(Mark, StringComparison.Ordinal);
            string span = at >= 0 ? d.Text[(at + Mark.Length)..].TrimEnd('.') : "";
            list.Add(new Moment(Friend, "friend:" + f.Id, FriendDies, "A friend", $"{f.Name} is dead",
                $"{f.Name}{of} died at {f.Age}.{(span.Length > 0 ? $" {Cap(He(f))} had been your friend for {span}." : $" {Cap(He(f))} was your friend.")}", "Mourn " + Him(f), "candle-light",
                new[] { new MomentFace(f.Id, Join("your friend", theirs?.Name ?? "", $"died at {f.Age}")) }, new[] { new MomentFace(head.Id, "you") }, f.HouseId,
                f.Id, YearInBrief.People, "warn", $"{f.Name}{of}, your friend{(span.Length > 0 ? " of " + span : "")}, died at {f.Age}.", "person:" + f.Id) { Seq = DiedSeq(w, f), Why = OrphanedHere(w, head, f) });
        }
    }

    /// <summary>A child of the dead who lives in the head's house, a ward or one adopted: it falls to the head to tell them (the persona round,
    /// the family player: "nobody told Oren's daughter, who had lived in my house for four years"). "" for none.</summary>
    public static string OrphanedHere(World w, Character head, Character dead)
    {
        var kids = w.LivingCharacters().Where(k => (k.MotherId == dead.Id || k.FatherId == dead.Id) && k.HouseId == head.HouseId && k.Id != head.Id)
            .OrderByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal).ToList();
        if (kids.Count == 0) return "";
        var k0 = kids[0]; string who = kids.Count == 1 ? $"{Pronoun.His(dead)} {(F(k0) ? "daughter" : "son")} {Praetoria.Core.Events.TextRenderer.First(k0.Name)}" : $"{Pronoun.His(dead)} children";
        return $"{Cap(who)} {(kids.Count == 1 ? "lives" : "live")} in your house, and it falls to you to tell {(kids.Count == 1 ? Him(k0) : "them")}.";
    }

    // ---------------- a rank won ----------------

    private static void RankRose(World w, ContentDatabase content, Character head, House house, int year, int was, int now, List<Moment> list)
    {
        // the rank held as the year opened is named in the age it opened in: a Legate's house that took the throne was not a count's (round 2, F-13)
        // the rung below the ranks has a name too ("Citizen"): a house there is not said to have had "no rank" (round 3)
        string none = content.Titles.NameOf("landless", YearInBrief.EraOpened(w)).ToLowerInvariant();
        string wasName = was > 0 ? content.Titles.NameOf(Progression.Title.OfRank(was), YearInBrief.EraOpened(w)) : "", nowName = content.Titles.NameOf(Progression.Title.OfRank(now), w.Era);
        // the petition that carried it, with its count (B-04, 2): a rank the Senate voted is said with the vote
        var petition = w.Motions.Where(m => m.Resolved && m.Passed && !m.Vetoed && m.TargetId == house.Id && m.ResolvedTurn >= w.Turn - 1 && content.Motions.Def(m.Kind) is { Rank: true })
            .OrderByDescending(m => m.ResolvedTurn).FirstOrDefault();
        // under a throne the rank is the monarch's to give, and the card names who gave it and shows the face (round 2, F-01: "the card does
        // not name the Emperor who granted the petition, the one person my aim was about")
        var giver = ImperialCourt.Giver(w, house.Id, year);
        string voted = petition != null ? (giver != null ? $" The Senate advised it {petition.ForWeight} to {petition.AgainstWeight}, and the throne granted it." : $" The Senate carried the petition {petition.ForWeight} to {petition.AgainstWeight}.") : "";
        string given = giver != null ? $"{giver.Name}, {Pronoun.Monarch(giver)}, names {house.Name} {Article(nowName)} {nowName.ToLowerInvariant()}'s house. " : "";
        var lead = giver != null ? new[] { new MomentFace(giver.Id, Join(Pronoun.Monarch(giver), "gives the rank")) } : new[] { new MomentFace(head.Id, "you · head of " + house.Name) };
        var around = giver != null ? new[] { new MomentFace(head.Id, "you · head of " + house.Name) } : Array.Empty<MomentFace>();
        list.Add(new Moment(RankWon, "rank_won:" + was + ":" + now, RankRises, "Rank won", $"The house rises to {nowName}",
            given + (was > 0 ? $"Your house held the rank of {wasName} as the year opened" : $"Your house was {Counted.A(none)} house as the year opened") + $", and holds the rank of {nowName} at its end.{voted} {RankGifts(now, w.IsImperium)}", "Mark the day", "laurels",
            lead, around, house.Id,
            // the count is the petition's own line under The votes: the rank's line does not say it again (round 2, B-06)
            house.Id, YearInBrief.Senate, "good", (giver != null ? given : "") + (was > 0 ? $"Your house rose from the rank of {wasName} to {nowName}." : $"Your house rose to the rank of {nowName}."), "senate")
        {
            Arms = true,
            Why = was > 0 ? $"{house.Name} was {Article(wasName)} {wasName.ToLowerInvariant()}'s house when the year opened. By its end the rolls had it as {Article(nowName)} {nowName.ToLowerInvariant()}'s, and the Reach will remember who raised it."
                : $"{house.Name} was {Counted.A(none)} house when the year opened. Its name is on the roll of the ranked houses now, in fresh ink, and the Reach will remember who put it there.",
        });
    }

    /// <summary>What a rank gives, in a line (B-04, 2): each rung of rank is a voice more in the Senate (SenateSystem.WeightNow adds the
    /// rank to the house's weight), so the house of this rank speaks with that many from its rank alone.</summary>
    public static string RankGifts(int rank, bool imperium = false) =>
        rank <= 0 ? "" : imperium && Progression.Title.OfRank(rank) == Progression.Title.Emperor ? "With it comes the Reach: its fleets, its offices and its law."   // the throne is not a voice in the Senate (round 2, F-13)
        : $"With it comes a voice more in the Senate: the house's rank alone now gives it {Counted.Of(rank, "voice")} there.";

    private static string Article(string word) => word.Length > 0 && "AEIOUaeiou".Contains(word[0]) ? "an" : "a";

    // ---------------- the count ----------------

    /// <summary>The election of the ladder (docs/LADDER.md): the head chosen or not, and one of the main line chosen.</summary>
    private static void Counts(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var c in w.Counts.Where(c => c.Turn == year && c.HouseId == house.Id).OrderBy(c => c.RungId, StringComparer.Ordinal).ThenBy(c => c.CharacterId, StringComparer.Ordinal))
        {
            if (w.Char(c.CharacterId) is not { } who) continue;
            bool you = who.Id == head.Id; if (!you && !(c.Won && Close(w, head, who))) continue;   // one of the house not chosen is a line
            string office = c.Rung.ToLowerInvariant(), tie = Tie(w, head, who);
            var rivals = w.Counts.Where(x => x.Turn == c.Turn && x.RungId == c.RungId && x.CharacterId != c.CharacterId).ToList();
            if (c.Won)
            {
                var next = rivals.Where(x => !x.Won).OrderByDescending(x => x.Votes).ThenBy(x => x.CharacterId, StringComparer.Ordinal).FirstOrDefault();
                var around = new List<MomentFace>();
                if (next != null && w.Char(next.CharacterId) is { } beaten) around.Add(new MomentFace(beaten.Id, Callbacks.Face(w, head, beaten, Join(w.House(beaten.HouseId)?.Name ?? "", "not chosen"))));
                if (!you) around.Add(new MomentFace(head.Id, "you"));
                list.Add(new Moment(Election, "election:" + c.CharacterId + ":" + c.RungId + ":" + c.Turn, you ? HeadElected : KinElected, "The count",
                    you ? $"You are elected {office}" : $"{(tie.StartsWith("your ", StringComparison.Ordinal) ? Cap(tie) : who.Name)} is elected {office}",
                    $"The count is in: {(you ? "you were" : who.Name + " was")} chosen {office} with {Counted.Of(c.Votes, "vote")}{ElectedPlace(w, c, rivals, next)}.", "Take the oath", "vote",
                    new[] { new MomentFace(who.Id, Join(you ? "you" : tie, "elected " + office)) }, around, "",
                    who.Id, YearInBrief.Senate, "good", $"{who.Name} was elected {office}, with {Counted.Of(c.Votes, "vote")}.", "senate:ladder")
                { Why = string.Join(" ", new[] { next != null && w.Char(next.CharacterId) is { } lost ? MomentWords.Thread(w, who, lost) : "", you ? Callbacks.InTheCount(w, head, c, rivals) : "" }.Where(x => x.Length > 0)),
                  Figures = Figs(("votes", c.Votes.ToString()), ("next best", next != null ? next.Votes.ToString() : ""), ("stood", (rivals.Count + 1).ToString())) });
            }
            else
            {
                var chosen = rivals.Where(x => x.Won).OrderByDescending(x => x.Votes).ThenBy(x => x.CharacterId, StringComparer.Ordinal).ToList();
                string names = string.Join(" and ", chosen.Take(2).Select(x => $"{x.Name}{Ties.WorthAfter(w, x.CharacterId)} with {Counted.Figure(x.Votes)}"));
                list.Add(new Moment(Election, "election:" + c.CharacterId + ":" + c.RungId + ":" + c.Turn, HeadNotElected, "The count", "The count goes against you",
                    $"You stood for {office} and were not chosen, with {Counted.Of(c.Votes, "vote")}.{(chosen.Count > 0 ? $" Chosen: {names}{(chosen.Count > 2 ? $", and {Counted.Of(chosen.Count - 2, "other")}" : "")}." : "")}", "Bear it", "vote",
                    new[] { new MomentFace(head.Id, "you · not chosen") },
                    chosen.Take(2).Select(x => w.Char(x.CharacterId)).Where(x => x != null).Select(x => new MomentFace(x!.Id, Callbacks.Face(w, head, x, Join(w.House(x.HouseId)?.Name ?? "", "elected " + office)))).ToList(), "",
                    who.Id, YearInBrief.Senate, "info", $"{who.Name} stood for {office} and was not chosen, with {Counted.Of(c.Votes, "vote")}.", "senate:ladder")
                { Why = Callbacks.InTheCount(w, head, c, rivals) });   // who of yours stood in it (round 3)
            }
        }
    }

    /// <summary>Where one chosen stood in the count, said truly (B-02: "ahead of" was said of a rival who had more votes, when several seats
    /// were filled): the place among the field, and the first left out with how far the last seat stood above them.</summary>
    private static string ElectedPlace(World w, CountRecord c, List<CountRecord> rivals, CountRecord? next)
    {
        var field = rivals.Append(c).OrderByDescending(x => x.Votes).ThenBy(x => x.CharacterId, StringComparer.Ordinal).ToList();
        int place = field.IndexOf(c) + 1, seats = field.Count(x => x.Won);
        string at = seats > 1 ? $", {Ordinal(place)} of {field.Count} for {Counted.Of(seats, "seat")}" : "";
        if (next == null) return at;
        int last = field.Where(x => x.Won).Min(x => x.Votes);
        // who the first left out is to you, where it is worth saying (round 3: "my wife stood for quaestor against me and lost by one vote")
        string tie = Ties.WorthAfter(w, next.CharacterId, close: false);
        return $"{at}; the first left out was {next.Name}{tie}, with {Counted.Figure(next.Votes)}{(seats > 1 ? $", where the last seat went at {Counted.Figure(last)}" : "")}";
    }
    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", 8 => "eighth", 9 => "ninth", 10 => "tenth", _ => n + "th" };

    // ---------------- the verdicts ----------------

    /// <summary>What the game knows between the other party to a verdict and the head, said under it (B-18): a sitting praetor, then one thread.</summary>
    private static string Threaded(World w, Character? other, Character head, int year) =>
        other == null ? "" : string.Join(" ", new[] { MomentWords.Praetor(w, other), MomentWords.Thread(w, other, head, courtBefore: year) }.Where(x => x.Length > 0));

    /// <summary>A charge against one of the house heard (proved or let go) or lapsed; a suit ruled or settled; a charge the house brought proved.</summary>
    private static void Verdicts(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        foreach (var c in w.Indictments.Where(c => c.HouseId == house.Id
            && ((c.Outcome is LadderSystem.Proved or LadderSystem.LetGo && c.HeardTurn == year) || (c.Outcome == LadderSystem.Lapsed && c.Turn == year - 1))).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (w.Char(c.AccusedId) is not { } who) continue;
            bool you = who.Id == head.Id, close = Close(w, head, who), proved = c.Outcome == LadderSystem.Proved, lapsed = c.Outcome == LadderSystem.Lapsed;
            if (!you && !close && !proved) continue;   // one of the house let go, or whose charge lapsed: the alert's line
            int weight = proved ? (you ? HeadConvicted : close ? KinConvicted : KinOfHouseConvicted) : lapsed ? ChargeLapsed : you ? HeadAcquitted : KinAcquitted;
            var accuser = w.House(c.AccuserId); var accuserHead = accuser != null ? Economy.HeadOf(w, accuser) : null; var judge = w.Char(c.JudgeId);
            string by = accuser?.Name ?? "another house", name = you ? "you" : who.Name, tie = Tie(w, head, who), judged = judge != null ? judge.Name + ", praetor," : "The praetor";
            string named = you ? "you" : tie.StartsWith("your ", StringComparison.Ordinal) ? tie : who.Name;
            string title = proved ? (you ? "You are convicted" : $"{Cap(named)} is convicted") : lapsed ? "The charge lapses" : you ? "The court lets you go" : $"The court lets {who.Name} go";
            // what it was for, what was lost with it and what was paid, and how the trial stood (the persona loop, round 3: proper verdict cards)
            var paidFine = w.Judgments.LastOrDefault(j => j.Turn == year && j.Kind == "charge" && j.WinnerId == c.AccuserId && j.LoserId == house.Id);
            string text = proved ? $"{judged} found the charge {by} brought against {name} proved. {(you ? "You" : who.Name)} may not stand for office for {Counted.Years(LadderSystem.BarYears)}{(c.Lost.Length > 0 ? $", and {(you ? "lose" : "loses")} {c.Lost}" : "")}. {(paidFine != null ? $"The house paid {by} {LadderSystem.PaidOf(paidFine.Sum, paidFine.Owed)}" : "The house was fined")}, and loses {LadderSystem.ConvictLegitimacy} legitimacy.{Commands(w, c, who, you)}"
                : lapsed ? (w.NewsNow().FirstOrDefault(n => n.Text.StartsWith($"The charge against {who.Name} has lapsed", StringComparison.Ordinal)) is { } told
                    ? $"The charge {by} brought against {name} will not be heard: {told.Text[(told.Text.IndexOf(": ", StringComparison.Ordinal) + 2)..]}"
                    : $"The charge {by} brought against {name} has lapsed and will not be heard.")
                : $"{judged} let {name} go: the charge {by} brought was not proved.";
            var around = new List<MomentFace>();
            if (judge is { Alive: true }) around.Add(new MomentFace(judge.Id, "praetor"));
            if (accuserHead != null) around.Add(new MomentFace(accuserHead.Id, "brought the charge"));
            list.Add(new Moment(Verdict, "verdict:" + c.Id, weight, "The verdict", title, text, proved ? "Bear it" : lapsed ? "So be it" : "Raise a glass", "scales",
                new[] { new MomentFace(who.Id, Join(you ? "you" : tie, proved ? "convicted" : lapsed ? "" : "let go")) }, around, c.AccuserId,
                // the house's alert says a verdict about the one charged; a lapse is said without them
                lapsed ? "" : who.Id, YearInBrief.Senate, proved ? "warn" : lapsed ? "info" : "good",
                proved ? $"The charge {by} brought against {who.Name} was proved." : lapsed ? $"The charge {by} brought against {who.Name} lapsed." : $"{who.Name} was let go: the charge {by} brought was not proved.", "senate:ladder")
                { Why = lapsed ? Threaded(w, accuserHead, head, year) : TrialWhy(w, content, c, who, you ? "you" : who.Name, false), CloseFrom = lapsed ? "" : proved ? MomentWords.KinConvicted : MomentWords.KinLetGo });
        }
        foreach (var j in w.Judgments.Where(j => j.Turn == year && (j.WinnerId == house.Id || j.LoserId == house.Id)).Select((j, i) => (j, i)))
        {
            bool won = j.j.WinnerId == house.Id; var other = w.House(won ? j.j.LoserId : j.j.WinnerId); string otherName = other?.Name ?? "another house";
            var otherHead = other != null ? Economy.HeadOf(w, other) : null;
            if (j.j.Kind == "suit")
            {
                string title = LadderSystem.ByBlade(j.j) ? won ? "The suit is yours" : "The suit is lost" : LadderSystem.OnTerms(j.j) ? $"Terms with {otherName}" : won ? "The court finds for you" : "The court finds against you";
                list.Add(new Moment(Verdict, $"ruling:{year}:{j.i}", Ruled, "The verdict", title,
                    LadderSystem.RulingSays(w, j.j, house.Id) + (j.j.Matter.Length > 0 ? $". The suit was over {j.j.Matter}." : "."), won ? "Raise a glass" : "Bear it", "scales",
                    Lead(otherHead, "head of " + otherName), new[] { new MomentFace(head.Id, "you") }, other?.Id ?? "",
                    "", YearInBrief.Courts, won ? "good" : "warn", LadderSystem.RulingSays(w, j.j, house.Id) + ".", "senate:ladder")
                { Why = Threaded(w, otherHead, head, year) });
            }
        }
        Prosecutions(w, content, head, house, year, list);
    }

    /// <summary>What a charge was for and how its trial stood when heard, as the verdict's card says it first (the persona loop, round 3: the
    /// card's words were the two houses' history, and nothing of what was charged): "Drusus Harrow bought votes to be made praetor in year 14,
    /// and your house charged him with it. It was heard at 38 in 100, the prosecution pleading with law and oratory 4 against the defence's 6."</summary>
    public static string TrialWhy(World w, ContentDatabase content, Indictment c, Character who, string named, bool ours)
    {
        var d = LadderSystem.DeedOf(w, c); string by = ours ? "your house" : w.House(c.AccuserId)?.Name ?? "another house";
        string what = d != null ? $"{Cap(named)} {LadderSystem.DeedSays(w, content.Offices, d)}, and {by} charged {(named == "you" ? "you" : Pronoun.Him(who))} with it." : "";   // the past tense is the same said of "you"
        string stood = c.HeardAt > 0 || c.HeardProsecution > 0 || c.HeardDefence > 0
            ? $" It was heard at {SchemeSystem.In100(c.HeardAt)}, the prosecution pleading with law and oratory {c.HeardProsecution} against the defence's {c.HeardDefence}." : "";
        return (what + stood).Trim();
    }
    /// <summary>One convicted while in command must lay it down: said on the verdict's card, with the year.</summary>
    private static string Commands(World w, Indictment c, Character who, bool you) =>
        c.Sentence == ChargeSystem.LayDown && c.AnswerBy > 0 ? $" {(you ? "You command, and must" : $"{who.Name} commands, and must")} lay the command down by the end of year {c.AnswerBy}, or take up arms against the Senate." : "";

    /// <summary>A charge the house brought, heard at the end of the year (or proved in the absence of one who fled): the verdict with the faces
    /// of the accused and of the praetor who heard it. A card when the accused is the head of a house or sits as a magistrate; otherwise a line
    /// of the year in brief (round 2, E-05).</summary>
    private static void Prosecutions(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        foreach (var c in w.Indictments.Where(c => c.AccuserId == house.Id && c.HouseId != house.Id && c.HeardTurn == year
            && c.Outcome is LadderSystem.Proved or LadderSystem.LetGo or ChargeSystem.Exiled).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (w.Char(c.AccusedId) is not { } who) continue;
            var theirs = w.House(c.HouseId); string of = theirs?.Name ?? "another house"; var judge = w.Char(c.JudgeId);
            bool proved = c.Outcome != LadderSystem.LetGo, fled = c.Outcome == ChargeSystem.Exiled;
            bool great = theirs != null && Economy.HeadOf(w, theirs)?.Id == who.Id || LadderSystem.Seat(w, who.Id) != null || w.Offices.Any(o => o.CharacterId == who.Id);
            var paid = w.Judgments.LastOrDefault(j => j.Turn == year && j.Kind == "charge" && j.WinnerId == house.Id && j.LoserId == c.HouseId);
            string judged = judge != null ? judge.Name + ", praetor," : "The praetor";
            string title = fled ? $"{who.Name} flees the Reach" : proved ? $"{who.Name} is convicted" : "Your charge fails";
            string fine = paid != null ? $" {of} paid your house {LadderSystem.PaidOf(paid.Sum, paid.Owed)}." : "";
            string text = fled ? $"{who.Name} of {of} fled the Reach rather than face the court, and {judged.TrimEnd(',')} found the charge your house brought proved in {Pronoun.His(who)} absence.{fine}"
                : proved ? $"{judged} found proved the charge your house brought against {who.Name} of {of}. {Pronoun.HeCap(who)} may not stand for office for {Counted.Years(LadderSystem.BarYears)}{(c.Lost.Length > 0 ? $", and {Pronoun.Verb(who, "lose", "loses")} {c.Lost}" : "")}, and {of} loses {LadderSystem.ConvictLegitimacy} legitimacy.{fine}{Commands(w, c, who, false)}"
                : $"{judged} let {who.Name} of {of} go: the charge your house brought was not proved. Your house loses 1 legitimacy for bringing it, and the head of {of} thinks {LadderSystem.LetGoRegard} the worse of you.";
            var around = new List<MomentFace>();
            if (judge is { Alive: true }) around.Add(new MomentFace(judge.Id, "praetor"));
            around.Add(new MomentFace(head.Id, "you brought the charge"));
            list.Add(new Moment(Verdict, "prosecuted:" + c.Id, great ? TheGreatTried : Prosecuted, "The verdict", title, text, proved ? "Raise a glass" : "Bear it", "scales",
                new[] { new MomentFace(who.Id, Join("of " + of, fled ? "fled" : proved ? "convicted" : "let go")) }, around, c.HouseId, who.Id, YearInBrief.Courts, proved ? "good" : "warn",
                fled ? $"{who.Name} fled the Reach: the charge your house brought is proved in {Pronoun.His(who)} absence." : proved ? $"{judged} found proved the charge your house brought against {who.Name}." : $"{who.Name} was let go: the charge your house brought was not proved.", "senate:ladder")
                { Why = fled ? Threaded(w, who, head, year) : TrialWhy(w, content, c, who, who.Name, true), CloseFrom = fled || proved ? MomentWords.ConvictionWon : MomentWords.ConvictionLost });
        }
    }

    // ---------------- a war ended ----------------

    /// <summary>The outcome of a war that is over, for the house that reads it: won by the worlds it gained over those it lost, or else by
    /// the score; lost the other way; neither when both are even.</summary>
    public static string WarOutcome(War war, string houseId) => WarLedger.Outcome(war, houseId) switch { > 0 => WarWon, < 0 => WarLost, _ => WarOver };

    /// <summary>A war of the house that ended in the year, with its whole account (docs/MILITARY.md, "Commanding a navy"): the war gamer's
    /// summary at the end, of battles, hulls, worlds, the score and the cost. One that was fought is a card; one never fought is a line.</summary>
    private static void WarsEnded(World w, Character head, House house, int year, List<Moment> list)
    {
        bool civilTold = false;
        foreach (var war in w.PastWars.Where(x => x.Involves(house.Id) && x.Ended > 0 && x.EndedYear == year))
        {
            if (war.Civil && civilTold) continue;   // the march on the capital is one card, however many houses stood in it (its wars are on the Wars tab)
            civilTold |= war.Civil;
            string foeId = war.Other(house.Id); var foe = w.House(foeId); string foeName = foe?.Name ?? (war.HouseA == foeId ? war.NameA : war.NameB);
            if (foeName.Length == 0) foeName = "the enemy";
            var whole = WarLedger.Whole(war); bool fought = whole.Battles > 0 || whole.Changed.Count > 0;
            string kind = WarOutcome(war, house.Id), over = WarLedger.Over(w, war, house.Id); int at = over.IndexOf(": ", StringComparison.Ordinal);
            string sum = at > 0 ? Cap(over[(at + 2)..]) : over;
            // what was won stands before what it cost (the persona playtest, B-09: the card said what it cost and never the tribute)
            string won = WonAtPeace(w, war, house, foeName, year); if (won.Length > 0) sum = won + " " + sum;
            var foeHead = foe != null ? Economy.HeadOf(w, foe) : null;
            string title = kind == WarWon ? $"The war with {foeName} is won" : kind == WarLost ? $"The war with {foeName} is lost" : $"Peace with {foeName}";
            string line = $"The war with {foeName} is over: {(kind == WarWon ? "won" : kind == WarLost ? "lost" : "neither side won it")}, {war.Score(house.Id)} to {war.Score(foeId)}.";
            list.Add(new Moment(kind, "war_over:" + foeId + ":" + war.Since, fought ? WarEnded : WarUnfought, kind == WarWon ? "Victory" : kind == WarLost ? "Defeat" : "Peace",
                title, sum, kind == WarWon ? "Raise a glass" : kind == WarLost ? "Bear it" : "Peace, then", kind == WarWon ? "trophy" : kind == WarLost ? "crossed-sabres" : "dove",
                // a war won is the winner's card: the beaten head stands at the side (the price trend, 2026-12-24)
                kind == WarWon ? new[] { new MomentFace(head.Id, "you") } : Lead(foeHead, "head of " + foeName), kind == WarWon ? Lead(foeHead, "head of " + foeName) : new[] { new MomentFace(head.Id, "you") }, foe?.Id ?? "",
                foeId, YearInBrief.War, kind == WarWon ? "good" : kind == WarLost ? "warn" : "info", line, WarLedger.Target)
            {
                Why = (foe != null ? MomentWords.PeaceWhy(w, war, house, foe, foeHead, kind) : "") + (foe != null ? HeadNowSays(w, foe) : ""),
                // the closing line by what happened: the march on the capital in its own words, a war won by what it cost (round 2, H-16)
                CloseFrom = war.Civil ? (war.Ending.Contains("took the capital", StringComparison.Ordinal) ? MomentWords.CivilCrowned : MomentWords.CivilSaved)
                    : kind == WarWon ? WarLedger.Toll(w, war, house.Id) switch { 1 => MomentWords.WarWonCostly, 2 => MomentWords.WarWonDear, < 0 => MomentWords.WarWonCheap, _ => "" }
                    : kind == WarLost && (war.HouseA == house.Id ? whole.AllLostA : whole.AllLostB) == 0 ? MomentWords.WarLostBloodless : "",
                // a war won and a war declared by the same house in one year: the peace first (B-07)
                When = war.Ended * 10 + (war.Since == war.Ended ? 7 : 0),
            });
        }
    }

    /// <summary>A war beyond the Reach that was the house's (its own, or the Reach's when the house moved it, fought in it, or the nation
    /// stood on the map) and ended in the year: a card, as a war between houses is, with what the house took in it (the persona round, the
    /// science fiction reader: "taken from a foreign power in a war I moved in the Senate and fought. That should have been the climax of
    /// my life. There was no card"). One nobody fought is a line.</summary>
    private static void WarsBeyondEnded(World w, Character head, House house, int year, List<Moment> list)
    {
        foreach (var b in w.BeyondWars.Where(b => b.Ended > 0 && b.EndedYear == year && b.Of(house.Id)))
        {
            string foe = Praetoria.Core.Counted.Mid(b.Name.Length > 0 ? b.Name : b.NationId);
            string kind = b.Outcome switch { > 0 => WarWon, < 0 => WarLost, _ => WarOver };
            int fought = b.Fought.TryGetValue(house.Id, out int f) ? f : 0, won = b.Won.TryGetValue(house.Id, out int v) ? v : 0;
            string nationHouse = w.Nations.FirstOrDefault(n => n.Id == b.NationId)?.HouseId ?? "";
            var taken = nationHouse.Length == 0 ? new List<string>() : w.Holdings.Values.Where(x => x.IsPlanet && x.OwnerId == house.Id && x.FormerOwnerId == nationHouse)
                .OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Name).ToList();
            var said = new List<string>();
            if (b.Ending.Length > 0) said.Add(b.Ending.TrimEnd());
            if (b.MovedBy == house.Id) said.Add("Your house moved it in the Senate.");
            if (fought > 0) said.Add($"Your fleets fought {Praetoria.Core.Counted.Of(fought, "battle")} in it and won {(won == fought ? (fought == 1 ? "it" : fought == 2 ? "both" : "every one") : won == 0 ? "none" : won.ToString())}.");
            if (taken.Count > 0) said.Add($"{SenateSystem.AndList(taken)} {(taken.Count == 1 ? "was theirs, and is" : "were theirs, and are")} your house's now.");
            string whose = b.WarOf.Length > 0 ? "your house's own war" : "the Reach's war";
            string title = kind == WarWon ? $"The war with {foe} is won" : kind == WarLost ? $"The war with {foe} is lost" : $"Peace with {foe}";
            string line = b.Ending.Length > 0 ? YearInBrief.FirstSentence(b.Ending) : $"{title}, {b.ScoreReach} to {b.ScoreNation}.";
            list.Add(new Moment(kind, "beyond_over:" + b.NationId + ":" + b.Since, fought > 0 || taken.Count > 0 || b.MovedBy == house.Id || b.WarOf == house.Id ? WarEnded : WarUnfought,
                kind == WarWon ? "Victory beyond the Reach" : kind == WarLost ? "Defeat beyond the Reach" : "Peace beyond the Reach",
                title, string.Join(" ", said), kind == WarWon ? "Raise a glass" : kind == WarLost ? "Bear it" : "Peace, then", kind == WarWon ? "trophy" : kind == WarLost ? "crossed-sabres" : "dove",
                new[] { new MomentFace(head.Id, "you · " + house.Name) }, Array.Empty<MomentFace>(), "",
                b.NationId, YearInBrief.War, kind == WarWon ? "good" : kind == WarLost ? "warn" : "info", line, "military:beyond")
            {
                Why = $"It was {whose}, from year {b.Since}{(b.EndedYear > b.Since ? $" to year {b.EndedYear}" : "")}, and it ended {b.ScoreReach} to {b.ScoreNation} on the tally.",
                When = b.Ended * 10,
            });
        }
    }

    /// <summary>What the house won at a war's peace, in a sentence: the tribute paid to it (the chronicle's "By the terms of the peace")
    /// and the worlds that came to it in the war. Empty when it won nothing.</summary>
    private static string WonAtPeace(World w, War war, House house, string foeName, int year)
    {
        var parts = new List<string>();
        string paysUs = $"By the terms of the peace, {foeName} paid {house.Name} ", paysNow = $"By the terms of the peace, {foeName} pays {house.Name} ";   // an old save's line in the present
        var tribute = w.History.LastOrDefault(h => h.Turn >= year && (h.Text.StartsWith(paysUs, StringComparison.Ordinal) || h.Text.StartsWith(paysNow, StringComparison.Ordinal)) && h.Text.Contains(" in tribute", StringComparison.Ordinal));
        if (tribute != null) { int from = paysUs.Length, to = tribute.Text.IndexOf(" in tribute", from, StringComparison.Ordinal); if (to > from) parts.Add($"{tribute.Text[from..to]} in tribute"); }
        var worlds = WarLedger.Whole(war).Changed.Where(c => c.ToId == house.Id && c.World).Select(c => c.Name).Distinct().ToList();
        if (worlds.Count > 0) parts.Add(worlds.Count == 1 ? worlds[0] : $"{Counted.Of(worlds.Count, "world")}: {string.Join(", ", worlds)}");
        return parts.Count == 0 ? "" : $"Won: {string.Join("; and ", parts)}.";
    }

    private static string His(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "his" : "their";
}
