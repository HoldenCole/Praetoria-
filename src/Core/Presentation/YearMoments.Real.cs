using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The real moments that stand in front as cards (the persona playtest, B-04; docs/EVENTS.md, "The real moments"): beside a death in the
/// close family and a war declared, the consulship won by the head or the heir, the house's rank risen, the head's own motion carried,
/// the head's own wedding, the death of the head's chief enemy, and the head's life ambition won. Nothing else was promoted: quiet by
/// default, the rest stay lines of the year in brief. Here too the year's moments are dressed: one story's cards stand in the order it
/// happened (B-07), each kind shows its paintings in turn (B-08) and closes on a line of its own pool (B-09). Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Consul = "consul", Act = "act", Enemy = "enemy", Ambition = "ambition", Promoted = "promoted";

    /// <summary>What the real moments weigh: from <see cref="CardAt"/> up, so each is a card; above a birth, so the banner goes to them
    /// before a birth in the same year (B-05). A rank risen and the consulship tie with a war ended; a motion carried, the head's wedding,
    /// an enemy dead and an ambition won stand at the card's own weight.</summary>
    public const int ConsulElected = 83, ActCarried = 82, EnemyDies = 82, AmbitionWon = 82;

    /// <summary>The counters the year's moments keep, as each year opens: how many of a kind the game had shown before the year just ended
    /// (it picks the painting and the closing line, <see cref="Moment.Nth"/>), and how many it has shown in all.</summary>
    public static string BeforeKey(string kind) => "moments_before:" + kind;
    public static string SeenKey(string kind) => "moments_seen:" + kind;
    /// <summary>The key under which the head's chief enemy's death is kept, with the turn it came (LifeSystem.Died).</summary>
    public const string ChiefFoeDiedPrefix = "chief_foe_died:";

    /// <summary>From this step of a service (a captain, and what the other services call one) a promotion of the head's is a card; below it, a line.</summary>
    public const int PromotedCard = 4;

    private static void Real(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        Consulship(w, content, head, house, year, list);
        MotionsCarried(w, content, head, house, year, list);
        CarriedAgainst(w, content, head, house, year, list);
        GreatVotes(w, content, head, house, year, list);
        EnemyDead(w, head, year, list);
        AmbitionDone(w, head, house, year, list);
        Promotion(w, content, head, house, year, list);
        AimMet(w, content, head, house, year, list);
    }

    // ---------------- a step up in the service ----------------

    /// <summary>The head promoted in their own service ("I rose to Fleet Admiral and Grand Admiral and nobody told me": the price trend,
    /// 2026-12-24): the rank, how long they had served and who is passed on the way up.</summary>
    private static void Promotion(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        if (head.CareerTrack.Length == 0 || head.Life?.Deeds.LastOrDefault(d => d.Kind == "rank" && d.Turn == year && d.Text.StartsWith("Rose to ", StringComparison.Ordinal)) is not { } deed) return;
        string rank = content.Careers.RankName(head.CareerTrack, head.CareerRank, w.Era) ?? ""; if (rank.Length == 0 || deed.Text != $"Rose to {rank}.") return;
        bool top = content.Careers.RankName(head.CareerTrack, head.CareerRank + 1, w.Era) is var up && (string.IsNullOrEmpty(up) || up == rank); uint h = FaceCast.Hash(head.Id + ":" + rank + ":" + w.Turn);
        string was = head.CareerRank > 0 ? content.Careers.RankName(head.CareerTrack, head.CareerRank - 1, w.Era) ?? "" : "";
        // one who served in the same service and stood no higher, and thinks something of it: the face beside yours
        var beside = w.LivingCharacters().Where(c => c.Id != head.Id && c.CareerTrack == head.CareerTrack && c.HouseId != head.HouseId && !World.Outsider(c.HouseId) && c.CareerRank is var r && r < head.CareerRank && r >= head.CareerRank - 2)
            .OrderByDescending(c => c.CareerRank).ThenByDescending(c => Math.Abs(Opinion.Of(w, c.Id, head.Id))).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        string service = head.CareerTrack switch { "stewardship" => "administration", "law" => "courts", _ => "navy" };
        string scene = service switch
        {
            "navy" => (h % 3) switch
            {
                0 => "The commission comes in a flat grey box, with the new shoulder boards lying in it like two small doors. Your steward has already sent the coat out to be altered.",
                1 => "The flag lieutenant reads the order aloud on the quarterdeck, gets your name right and the date wrong, and four hundred people pretend not to have heard.",
                _ => "They pipe you aboard as something you were not when you went ashore. The bosun has practised it. You can tell, because the bosun does not look at you.",
            },
            "administration" => (h % 2) == 0 ? "The letter is two lines long. The desk that goes with it has eleven drawers, and your predecessor has left a key in only ten."
                : "The clerks stand up when you come in. Yesterday the same clerks did not. Nobody says anything about it, and somebody has filled the inkwell.",
            _ => (h % 2) == 0 ? "They read the appointment in open court, between a boundary suit and a stolen goat, and the usher gives you the better chair without being told."
                : "Your new robe has another person's name sewn in the collar. The usher says that they will unpick it. You say to leave it a day or two.",
        };
        string envy = beside == null ? "" : Opinion.Of(w, beside.Id, head.Id) >= 20 ? $" {beside.Name} of {w.House(beside.HouseId)?.Name} is the first to write, and means it." : Opinion.Of(w, beside.Id, head.Id) <= -20 ? $" {beside.Name} of {w.House(beside.HouseId)?.Name} wanted it too, and has sent no word." : $" {beside.Name} of {w.House(beside.HouseId)?.Name}, who served beside you, will be calling you by it from tomorrow.";
        list.Add(new Moment(Promoted, "promoted:" + head.CareerTrack + ":" + head.CareerRank, head.CareerRank >= PromotedCard ? AmbitionWon : ChildWeds, "A step up", $"You are {rank}",
            $"{scene}{envy}{(top ? " There is no higher step in the service." : "")}", "Put it on", "laurels",
            new[] { new MomentFace(head.Id, "you · " + rank) }, beside != null ? new[] { new MomentFace(beside.Id, Join(w.House(beside.HouseId)?.Name ?? "", content.Careers.RankName(beside.CareerTrack, beside.CareerRank, w.Era) ?? "")) } : Array.Empty<MomentFace>(), "",
            head.Id, YearInBrief.Family, "good", $"You rose to {rank}.", "person:" + head.Id)
        { Why = was.Length > 0 && was != rank ? $"You began the year {Counted.A(was)}. The rank is yours for as long as you serve." : "The rank is yours for as long as you serve." });
    }

    // ---------------- the consulship ----------------

    /// <summary>The head or the heir elected consul (B-04, 1): the two consuls on the card, the count under it.</summary>
    private static void Consulship(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        var chairs = ElectionSystem.ConsulOffices(content.Offices).ToList(); if (chairs.Count == 0) return;
        if (w.IsImperium || w.ConsulCounts.All(c => c.Turn != year)) return;   // only a count elects a consul: not the throne, which elects nobody (round 2, F-09)
        var heir = DynastySystem.FindHeir(w, head);
        foreach (var held in w.Offices.Where(o => o.HouseId == house.Id && o.SinceTurn == year && chairs.Any(d => d.Id == o.OfficeId)).OrderBy(o => o.OfficeId, StringComparer.Ordinal))
        {
            if (w.Char(held.CharacterId) is not { } who || (who.Id != head.Id && who.Id != heir?.Id)) continue;
            bool you = who.Id == head.Id; var chair = chairs.First(d => d.Id == held.OfficeId);
            var other = w.Offices.Where(o => o != held && o.CharacterId != held.CharacterId && o.SinceTurn == year && chairs.Any(d => d.Id == o.OfficeId)).Select(o => (o, c: w.Char(o.CharacterId))).FirstOrDefault(x => x.c != null);
            var mine = w.ConsulCounts.FirstOrDefault(c => c.Turn == year && c.HouseId == house.Id);
            var theirs = other.c != null ? w.ConsulCounts.FirstOrDefault(c => c.Turn == year && c.HouseId == other.o.HouseId) : null;
            string votes = mine != null ? $" with {Counted.Of(mine.Votes, "vote")}" : "";
            string colleague = other.c != null ? $" {other.c.Name} of {w.House(other.c.HouseId)?.Name ?? "another house"} sits beside {(you ? "you" : Pronoun.Him(who))} as {chairs.First(d => d.Id == other.o.OfficeId).Name}{(theirs != null ? $", with {Counted.Figure(theirs.Votes)}" : "")}." : "";
            var beaten = w.ConsulCounts.Where(c => c.Turn == year && !c.Won).OrderByDescending(c => c.Votes).ThenBy(c => c.HouseId, StringComparer.Ordinal).FirstOrDefault();
            string field = beaten != null ? $" The first left out was {beaten.Name} of {w.House(beaten.HouseId)?.Name ?? beaten.HouseId}, with {Counted.Figure(beaten.Votes)}." : "";
            var around = new List<MomentFace>();
            if (other.c != null) around.Add(new MomentFace(other.c.Id, Join(w.House(other.c.HouseId)?.Name ?? "", chairs.First(d => d.Id == other.o.OfficeId).Name.ToLowerInvariant())));
            if (!you) around.Add(new MomentFace(head.Id, "you"));
            string named = you ? "You are" : $"{who.Name}, your heir, is";
            // a suffect is said as one, for the rest of the term; and what the chair brings, as the Consul tab offers it (the persona loop,
            // round 3: a proper card for the consulship won)
            bool suffect = mine?.Suffect == true; int next = year - year % ElectionSystem.Every + ElectionSystem.Every;
            string term = suffect ? $", to sit out the term to the count of year {next}" : $", to sit until the count of year {next}";
            string chairGives = $" From the chair {(you ? "you" : Pronoun.He(who))} {(you ? "move" : Pronoun.Verb(who, "move", "moves"))} a motion of {(you ? "your" : Pronoun.His(who))} own each year, heard first and taking no place on the docket{(chair.Veto ? $", and {(you ? "hold" : Pronoun.Verb(who, "hold", "holds"))} a veto for the term" : "")}.";
            list.Add(new Moment(Consul, "consul:" + who.Id + ":" + year, ConsulElected, "The consulship", you ? (suffect ? "You are suffect consul" : "You are consul") : (suffect ? "Your heir is suffect consul" : "Your heir is consul"),
                $"{named} elected {(suffect ? "suffect " : "")}{chair.Name}{votes}{term}.{colleague}{field}{chairGives}", "Take the chair", "laurels",
                new[] { new MomentFace(who.Id, Join(you ? "you" : Tie(w, head, who), chair.Name.ToLowerInvariant())) }, around, "",
                who.Id, YearInBrief.Senate, "good", $"{who.Name} was elected {chair.Name}{votes}.", "senate:offices")
            {
                Why = you ? $"{SatSays(w, head)}the Reach has put the ivory chair under {(F(head) ? "a woman" : head.Sex == "male" ? "a man" : "one")} of {house.Name}."
                    : $"{who.Name} takes the ivory chair your house has worked for. The lictors wait at {Pronoun.His(who)} door now, but the year is {house.Name}'s.",
            });
        }
    }

    /// <summary>The years the head has sat in the Senate, as the consul's card says them (round 2, B-18: "Ten years in the Senate come to
    /// this" after twenty, "You have sat 16 of 16 years"): "Sixteen years in the Senate come to this: ", or nothing before the first.</summary>
    public static string SatSays(World w, Character head)
    {
        int sat = LadderSystem.Attendance(w, head).sat;
        return sat <= 0 ? "" : sat == 1 ? "One year in the Senate comes to this: " : $"{Cap(Counted.Word(sat))} years in the Senate come to this: ";
    }

    // ---------------- your own motion carried ----------------

    /// <summary>A motion the head's house moved, or one moved in its name, carried in the year (B-04, 3): the count on the card. A petition
    /// for the house's rank that was carried is the rank's card, which says the count.</summary>
    private static void MotionsCarried(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        var senate = SenateFor(content);
        foreach (var m in w.Motions.Where(m => m.Resolved && m.Passed && !m.Vetoed && m.ResolvedTurn == year && (m.ProposerHouseId == house.Id || m.MovedFor == house.Id)).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            var def = content.Motions.Def(m.Kind); if (def == null || (def.Rank && m.TargetId == house.Id)) continue;
            bool ours = m.ProposerHouseId == house.Id; string mover = senate.ProposerName(w, m);
            string title = MotionTitle(w, content, senate, m);
            var against = m.Votes.Where(v => v.Value < 0).Select(v => w.House(v.Key)).Where(h => h != null).OrderByDescending(h => senate.Weight(w, h!.Id)).ThenBy(h => h!.Id, StringComparer.Ordinal).FirstOrDefault();
            var lead = ours ? Lead(head, "you · moved it") : (w.House(m.ProposerHouseId) is { } ph && Economy.HeadOf(w, ph) is { } phh ? Lead(phh, $"head of {ph.Name} · moved it for you") : Lead(head, "you"));
            var around = new List<MomentFace>(); if (!ours) around.Add(new MomentFace(head.Id, "you"));
            if (against != null && Economy.HeadOf(w, against) is { } ah) around.Add(new MomentFace(ah.Id, Callbacks.Face(w, head, ah, $"head of {against.Name} · voted against")));
            list.Add(new Moment(Act, "act:" + m.Id, ActCarried, "The Senate", ours ? "Your motion carries" : "Your motion carries, in another's name",
                $"{title}: carried {m.ForWeight} to {m.AgainstWeight}{(ours ? "" : $", moved by {mover} in your name")}.{(m.Swing.Length > 0 ? $" {Cap(m.Swing)}." : "")}", "So be it", "columns",
                lead, around, against?.Id ?? "",
                house.Id, YearInBrief.Senate, "good", $"{title}, moved by {(ours ? "your house" : mover + " in your name")}: carried {m.ForWeight} to {m.AgainstWeight}.", "senate:chamber")
            {
                Why = senate.Describe(w, m) + (against != null ? $" {Callbacks.Against(w, head, against)} spoke against it, and was outvoted." : " Nobody of weight stood against it.")
                    + (w.House(m.TargetId) is { } aimed && aimed.Id != against?.Id && Callbacks.Vote(w, head, aimed, 0) is { Length: > 0 } aimedTie ? " " + aimedTie : ""),
                CloseFrom = MomentWords.ActPool(m.Kind),   // a censure is not a law (round 2, B-07)
                Figures = Figs(("for", m.ForWeight.ToString()), ("against", m.AgainstWeight.ToString())),
            });
        }
    }

    // ---------------- a motion against your house carried ----------------

    /// <summary>A censure or an embargo of the head's house carried in the year: the card, with who moved it, who stood with you and what it
    /// costs for how long (the Imperial Court playthrough of 2026-12-16: the house was censured twice in fifteen years and heard of it in
    /// a line of the Senate's news, under the rank petitions). Its report, if the year has room for it, still comes.</summary>
    private static void CarriedAgainst(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        var senate = SenateFor(content);
        foreach (var m in w.Motions.Where(m => m.Resolved && m.Passed && !m.Vetoed && m.ResolvedTurn == year && m.TargetId == house.Id && m.ProposerHouseId != house.Id).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            var def = content.Motions.Def(m.Kind); if (def == null || !(def.LegitimacyTarget < 0 || def.EmbargoTurns > 0)) continue;
            bool censure = m.Kind == "censure"; var mover = w.House(m.ProposerHouseId); var moverHead = mover != null ? Economy.HeadOf(w, mover) : null;
            var withYou = m.Votes.Where(v => v.Value < 0 && v.Key != house.Id).Select(v => w.House(v.Key)).Where(h => h != null).Select(h => h!)
                .OrderByDescending(h => senate.Weight(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();
            var lead = moverHead != null ? Lead(moverHead, Callbacks.Face(w, head, moverHead, $"head of {mover!.Name} · moved it")) : Lead(head, "you");
            var around = new List<MomentFace>(); if (moverHead != null) around.Add(new MomentFace(head.Id, "you"));
            if (withYou.FirstOrDefault() is { } friend && Economy.HeadOf(w, friend) is { } fh) around.Add(new MomentFace(fh.Id, Callbacks.Face(w, head, fh, $"head of {friend.Name} · voted with you")));
            string title = MotionTitle(w, content, senate, m), by = senate.ProposerName(w, m);
            string costs = censure && SenateSystem.CensuredUntil(w, house.Id) > year
                ? $" Until year {SenateSystem.CensuredUntil(w, house.Id)} the house moves no motion{(w.IsImperium ? "" : " and may not stand for consul")}, your own bench keeps its distance from what you ask, and your oratory counts {SenateSystem.CensureOratory} the less in the chamber."
                : "";
            string stood = withYou.Count == 0 ? "Nobody of weight voted with you." : withYou.Count == 1 ? $"{withYou[0].Name} voted with you, and nobody else of weight."
                : $"{withYou[0].Name} and {withYou[1].Name} voted with you{(withYou.Count > 2 ? $", and {Counted.Of(withYou.Count - 2, "house")} more" : "")}.";
            list.Add(new Moment(Act, "against:" + m.Id, ActCarried, "The Senate", censure ? "The Senate censures your house" : $"The Senate carries {Counted.Lower(def.Name)} against your house",
                $"{title}: carried {m.ForWeight} to {m.AgainstWeight}, moved by {by}.", "Bear it", "columns",
                lead, around, mover?.Id ?? "",
                house.Id, YearInBrief.Senate, "warn", $"{title}, moved by {by} against your house: carried {m.ForWeight} to {m.AgainstWeight}.", "senate:chamber")
            {
                // why it was moved, in the mover's own grudge: "for conduct unbecoming a house of the Reach" alone said nothing (the Imperial
                // Court playthrough of 2026-12-17)
                Why = senate.Describe(w, m) + (moverHead != null && MomentWords.Grudge(w, moverHead, head) is { Length: > 0 } grudge ? " " + grudge : "") + " " + stood + costs,   // what it costs is in the card's words, not under its "i" (the New Man playthrough of 2026-12-17)
                CloseFrom = MomentWords.ActPool(m.Kind),
                Figures = Figs(("for", m.ForWeight.ToString()), ("against", m.AgainstWeight.ToString())),
            });
        }
    }

    // ---------------- the first of the Republic, voted on ----------------

    /// <summary>What a vote on raising another house to the first rung weighs (round 3: "the stopping of a would-be First Citizen is a
    /// paragraph of tallies"): a card, beside the consulship.</summary>
    public const int GreatVote = 83;

    /// <summary>A petition to raise another house to the first rung (First Citizen under the Republic), carried or thrown out in the year,
    /// on which the head's house voted or spoke: a card with the count, the head's part in it, and the speech in the head's own words.</summary>
    private static void GreatVotes(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        var senate = SenateFor(content);
        foreach (var m in w.Motions.Where(m => m.Resolved && !m.Vetoed && m.ResolvedTurn == year && m.Kind == "elevation" && m.TargetId != house.Id
                     && Progression.Title.RankOf(m.TitleId) >= AmbitionSystem.FirstCitizenRank).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            bool spoke = w.WorldCounters.ContainsKey(Speeches.SpokeKey(m.Id, house.Id));
            int vote = Math.Sign(m.Votes.GetValueOrDefault(house.Id)), side = Math.Sign(w.Counter(Speeches.SideKey(m.Id, house.Id)));
            if (vote == 0 && !spoke) continue;
            var target = w.House(m.TargetId); var theirHead = target != null ? Economy.HeadOf(w, target) : null;
            string rank = content.Titles.NameOf(m.TitleId, w.Era), targetName = target?.Name ?? "the house";
            string title = m.Passed ? $"{targetName} is {rank}" : !w.IsImperium && Progression.Title.RankOf(m.TitleId) == AmbitionSystem.FirstCitizenRank ? "The Republic holds" : $"{targetName} is not raised";
            string count = $"{MotionTitle(w, content, senate, m)}: {(m.Passed ? "carried" : "thrown out")} {m.ForWeight} to {m.AgainstWeight}.";
            var lead = Lead(theirHead, Callbacks.Face(w, head, theirHead, target != null ? $"head of {target.Name} · {(m.Passed ? rank + " now" : "refused")}" : ""));
            list.Add(new Moment(Act, "act:" + m.Id, GreatVote, "The Senate", title, count, m.Passed ? "So be it" : "Let it stand", "columns",
                lead, new[] { new MomentFace(head.Id, vote > 0 ? "you · voted for it" : vote < 0 ? "you · voted against it" : "you") }, m.TargetId,
                house.Id, YearInBrief.Senate, vote == 0 ? "info" : m.Passed == vote > 0 ? "good" : "warn",
                count[..^1] + (vote > 0 ? "; your house voted for it." : vote < 0 ? "; your house voted against it." : "."), "senate:chamber")
            {
                Why = GreatVoteWhy(w, m, house, vote, spoke, side, rank) + (target != null && Callbacks.Vote(w, head, target, vote) is { Length: > 0 } tie ? " " + tie : ""),
                CloseFrom = m.Passed ? MomentWords.GreatVoteCarried : MomentWords.GreatVoteHeld,
                Figures = Figs(("for", m.ForWeight.ToString()), ("against", m.AgainstWeight.ToString())),
            });
        }
    }

    /// <summary>The head's part in a vote on the first rung, in words: how the house voted and against whom, the margin, the speech in the
    /// head's own words and what it turned ("You voted against your own bench's leader, rose to speak against it, and the Republic held by
    /// 7 seats. “No house in this chamber is first,” you told the chamber. Your speech turned House Ishida.").</summary>
    public static string GreatVoteWhy(World w, Motion m, House house, int vote, bool spoke, int side, string? rank = null)
    {
        // what was asked comes first: the card shows these words and not the count (the Fallen House playthrough, 2026-12-17: "You voted for
        // your own bench's leader, and the Republic held by 9 seats", and nothing to say what for)
        string asked = rank == null ? "" : !w.IsImperium && Progression.Title.RankOf(m.TitleId) == AmbitionSystem.FirstCitizenRank
            ? $"The Senate was asked to make {w.House(m.TargetId)?.Name ?? "a house"} {rank}. " : $"The Senate was asked to raise {w.House(m.TargetId)?.Name ?? "a house"} to {rank}. ";
        var bench = FactionSystem.Of(w, house.Id);
        string whose = bench != null && bench.LeaderHouseId == m.TargetId ? "your own bench's leader" : bench != null && bench.Members.Contains(m.TargetId) ? "a house of your own bench" : "";
        int margin = Math.Abs(m.ForWeight - m.AgainstWeight);
        var parts = new List<string>();
        if (vote != 0) parts.Add($"voted {(vote > 0 ? "for" : "against")} {(whose.Length > 0 ? whose : "it")}");
        if (spoke) parts.Add($"rose to speak {(side > 0 ? "for" : "against")} it");
        bool republic = !w.IsImperium && Progression.Title.RankOf(m.TitleId) == AmbitionSystem.FirstCitizenRank;
        string outcome = m.Passed ? (vote < 0 ? $"it carried all the same, by {Counted.Seats(margin)}" : $"it carried by {Counted.Seats(margin)}")
            : republic ? $"the Republic held by {Counted.Seats(margin)}" : $"it was thrown out by {Counted.Seats(margin)}";
        string you = parts.Count == 0 ? "" : $"You {string.Join(", ", parts)}, and {outcome}.";
        if (you.Length == 0) you = Cap(outcome) + ".";
        you = asked + you;
        if (spoke && side != 0) you += " " + Speeches.Quoted(Speeches.Words(w, m, house.Id, side), "you");
        if (Speeches.AtTheCount(w, m, house.Id) is { Length: > 0 } did) you += " " + did;
        return you;
    }

    /// <summary>A motion's title, as the year in brief and its card say it: an Act by its law and what it is to be ("The Levy of the Reach:
    /// no common levy"), a motion about a house, a nation or a region by its kind and what it names, and any other by its kind.</summary>
    public static string MotionTitle(World w, ContentDatabase content, SenateSystem senate, Motion m)
    {
        var def = content.Motions.Def(m.Kind); if (def == null) return m.Kind;
        if (m.LawId.Length > 0 && content.Policies.Law(m.LawId) is { } law)
            return $"{law.Name}: {(law.Option(m.LawOption) is { } op ? Counted.Lower(op.Name) : m.LawOption)}";
        string target = def.Target switch
        {
            "house" => w.House(m.TargetId)?.Name ?? "",
            "nation" => content.Nations.Def(m.TargetId)?.Name ?? "",
            "region" => w.Galaxy?.Regions.FirstOrDefault(r => r.Id == m.TargetId)?.Name ?? "",
            "edict" => EdictSystem.Title(w, m.TargetId),
            _ => "",
        };
        if (def.Rank && content.Titles.ById(m.TitleId) is { } rank) return $"{def.Name}: {target}, to {rank.NameIn(w.Era)}";
        // a commission says to what office (the Academy playthrough of 2026-12-17: the whip bought a vote for “Commission: House Ferro”)
        if (def.Office && content.Offices.Def(m.OfficeId) is { } office) return $"{def.Name}: {target}, to the office of {office.Name}";
        return target.Length > 0 ? $"{def.Name}: {target}" : def.Name;
    }

    /// <summary>The Senate as the content has it, for the words of its motions (read only: it votes nothing).</summary>
    public static SenateSystem SenateFor(ContentDatabase content) =>
        new(content.Motions, content.Titles, null, content.Offices) { Policies = content.Policies, Nations = content.Nations, Parties = content.Parties };

    // ---------------- your chief enemy dead ----------------

    /// <summary>The head's chief enemy died in the year (B-04, 6): the one living who thought worst of the head, or the head of a house at
    /// war with the head's (LifeSystem.Died keeps it). A grey portrait, and quieter words than a kinsman's death.</summary>
    private static void EnemyDead(World w, Character head, int year, List<Moment> list)
    {
        // keyed on the death, dated with the year it is written under: one card, in its year (round 2, B-02: "ENEMY GONE · YEAR XIX", then
        // "ENEMY GONE · YEAR XX", for one death as the year turned)
        foreach (var (key, turn) in w.WorldCounters.Where(kv => kv.Key.StartsWith(ChiefFoeDiedPrefix, StringComparison.Ordinal) && kv.Value == year).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
        {
            if (w.Char(key[ChiefFoeDiedPrefix.Length..]) is not { Alive: false } foe) continue;
            if (w.WorldCounters.ContainsKey(FallenPrefix + foe.Id)) continue;   // a death that changes your world is its own card, which says the quarrel
            var theirs = w.House(foe.HouseId); string of = theirs != null ? " of " + theirs.Name : "";
            int regard = w.GetRelationship(foe.Id, head.Id)?.Disposition ?? 0;
            var next = theirs != null ? Economy.HeadOf(w, theirs) : null;
            bool headed = theirs != null && (theirs.HeadId == foe.Id || w.WorldCounters.ContainsKey(ChiefFoeHeadedPrefix + foe.Id));
            string after = next != null && theirs != null && next.Id != foe.Id && (headed || w.Wars.Any(x => x.Between(theirs.Id, head.HouseId)))
                ? $" {next.Name} leads {theirs.Name} now." : "";
            string grudge = DiedGrudge(w, foe, head), reason = DiedWhy(w, foe, head);   // as kept when they died: the regard book lets the notes of the dead go
            list.Add(new Moment(Enemy, "enemy:" + foe.Id, EnemyDies, "Enemy gone", $"{foe.Name} is dead",
                $"{foe.Name}{of} died at {foe.Age}.{(regard < 0 ? $" {Cap(He(foe))} thought of you at {Counted.Figure(regard)} to the end." : "")}{after}", "Let it pass", "candle-light",
                new[] { new MomentFace(foe.Id, Join(theirs?.Name ?? "", "your enemy", $"died at {foe.Age}")) }, new[] { new MomentFace(head.Id, "you") }, foe.HouseId,
                foe.Id, YearInBrief.People, "info", $"{foe.Name}{of}, your enemy, died at {foe.Age}.", "person:" + foe.Id)
            {
                // the reason in words, the biggest the record keeps (round 2, B-08: "the one thing missing is the reason: neither card says I
                // convicted him twelve years ago")
                // the deed with the one it was done to: "You prosecuted him in year 6.", never "You prosecuted in year 6.", and not said twice
                Why = grudge.Length > 0 ? grudge   // said of the dead (DiedGrudge): "never forgot", "was the whip", "wanted"
                    + (DeedTo(reason, foe) is { Length: > 0 } deed && !SaysDeed(grudge, reason) ? $" {Cap(deed)}." : "")
                    : reason.Length > 0 ? $"{foe.Name}, {reason}, was the worst enemy you had in the Reach." : $"{foe.Name} was the worst enemy you had in the Reach.",
                Seq = DiedSeq(w, foe),
            });
        }
    }

    /// <summary>A "whom you" reason as a deed done to them: "whom you convicted in year 8" is "you convicted him in year 8"; "" for any
    /// other reason.</summary>
    public static string DeedTo(string reason, Character to)
    {
        if (!reason.StartsWith("whom you ", StringComparison.Ordinal)) return "";
        string rest = reason["whom you ".Length..]; int sp = rest.IndexOf(' ');
        return sp < 0 ? $"you {rest} {Pronoun.Him(to)}" : $"you {rest[..sp]} {Pronoun.Him(to)}{rest[sp..]}";
    }

    /// <summary>Whether a line already tells the deed of a "whom you" reason, by its verb and its year, whatever name or pronoun it uses
    /// (the Fallen House playthrough, 2026-12-17: "You slighted Octavia Lucent in year 10. You slighted her in year 10.").</summary>
    public static bool SaysDeed(string line, string reason)
    {
        if (!reason.StartsWith("whom you ", StringComparison.Ordinal)) return false;
        string rest = reason["whom you ".Length..]; int sp = rest.IndexOf(' ');
        string verb = sp < 0 ? rest : rest[..sp], tail = sp < 0 ? "" : rest[sp..];
        return line.Contains(verb, StringComparison.OrdinalIgnoreCase) && (tail.Length == 0 || line.Contains(tail, StringComparison.Ordinal));
    }

    /// <summary>Called as anyone dies (LifeSystem.Died): if they were the head's chief enemy, the one living who thought worst of the head
    /// (and thought ill: below <see cref="ChiefFoeAt"/>), or the head of a house at war with the head's, it is kept for the year's moments.</summary>
    public static void NoteFoe(World w, Character dead)
    {
        var p = w.Protagonist; if (p == null || dead.Id == p.Id || dead.HouseId == p.HouseId) return;
        bool atWar = w.House(dead.HouseId) is { } h && h.HeadId == dead.Id && w.Wars.Any(x => x.Between(h.Id, p.HouseId));
        int theirs = w.GetRelationship(dead.Id, p.Id)?.Disposition ?? 0;
        bool old = p.Life != null && p.Life.Enemies.TryGetValue(dead.Id, out int hated) && w.Turn - hated >= LifeSystem.OldTieYears;
        bool worst = theirs <= ChiefFoeAt && !w.Relationships.Any(r => r.ToId == p.Id && r.FromId != dead.Id && r.Disposition < theirs && w.Char(r.FromId) is { Alive: true } x && x.HouseId != p.HouseId);
        // the head of a house who hated the head is an enemy whose death is a card, though somebody else hated the head more (the Circling
        // Heir playthrough, 2026-12-16: Rowena Thalen, head of House Thalen and "your chief enemy" for years, at −47, died in a line of The
        // people, because a cousin who had gone over to her house stood at −86)
        bool heads = w.House(dead.HouseId) is { } dh && (dh.HeadId == dead.Id || dh.HeadId.Length == 0 && !w.LivingCharacters().Any(c => c.Id != dead.Id && c.HouseId == dh.Id && c.Age > dead.Age));
        bool houseFoe = heads && theirs <= HouseFoeAt;
        if (atWar || worst || old || houseFoe)
        {
            w.WorldCounters[ChiefFoeDiedPrefix + dead.Id] = w.YearOfRecord;   // the year it is told in, a death as the year turns the year that ended's (B-02)
            if (heads) w.WorldCounters[ChiefFoeHeadedPrefix + dead.Id] = w.YearOfRecord;   // so the card can say who leads the house now, once it is somebody else
        }
    }
    /// <summary>A chief enemy thinks this ill of the head, or worse.</summary>
    public const int ChiefFoeAt = -20;
    /// <summary>The head of a house who thinks this ill of the head is an enemy whose death is a card, whoever thinks worse.</summary>
    public const int HouseFoeAt = -40;
    /// <summary>The key under which an enemy who headed their house is kept, with the year of the death.</summary>
    public const string ChiefFoeHeadedPrefix = "chief_foe_headed:";

    // ---------------- your ambition won ----------------

    /// <summary>The head's life ambition won in the year (B-04, 7): first had in the year that ended, for the same head, and told that year
    /// only (round 2, B-19: "Your ambition is won: to see the house rich again", six years after it was won). It is the head's own, and
    /// says so; the house's aim is another thing, and the aim's plate names it.</summary>
    private static void AmbitionDone(World w, Character head, House house, int year, List<Moment> list)
    {
        if (year < 1 || OwnAim.WonIn(w, head, head.Ambition) != year) return;
        if (w.Successions.Any(s => s.Turn == year)) return;   // a new head: the ambition is another person's
        if (OwnAim.For(w, head) is not { Had: true } aim) return;
        list.Add(new Moment(Ambition, "ambition:" + head.Id + ":" + head.Ambition, AmbitionWon, "Ambition won", "What you wanted",
            $"{Cap(aim.Wants)}: it is done. {aim.Stands}", "Mark the day", "laurels",
            new[] { new MomentFace(head.Id, "you · " + house.Name) }, Array.Empty<MomentFace>(), "",
            head.Id, YearInBrief.Family, "good", $"Your own ambition is won: {aim.Wants}.", "character")
        { Why = $"You set out {aim.Wants}, and you have. What you want next is yours to choose, in the You window." });
    }

    /// <summary>The house's aim met in the year, as the head's own ambition won is (round 4, politician W5: "Win a seat in the Senate"
    /// vanished from the aim's plate on enrolment, with no card): the start's own goal, the year the house is given its next aim
    /// (<see cref="HouseAims.Tick"/>), or an aim a head took up after it, the year it is met. Not in a year the seat passed.</summary>
    private static void AimMet(World w, ContentDatabase content, Character head, House house, int year, List<Moment> list)
    {
        if (year < 1 || w.Aim is not { } aim || aim.HeadId != head.Id || w.Successions.Any(s => s.Turn == year)) return;
        string title = aim.MetTurn == year && aim.MetTitle.Length > 0 ? aim.MetTitle
            : aim.Since == year && aim.Done.Count == 0 && !AimPayoff.IsGreat(aim.Id) && Goals.Start(w, content, head, house) is { Reached: true } start ? start.Title : "";
        if (title.Length == 0) return;
        string what = char.ToLowerInvariant(title[0]) + title[1..]; var known = w.Honours.LastOrDefault(h => h.HouseId == house.Id && h.Turn == year);
        list.Add(new Moment(Ambition, "aim:" + house.Id + ":" + year, AmbitionWon, "The house's aim", "What the house set out to do",
            known == null ? $"{title}: it is done." : $"{title}: it is done. It brings the house {AimPayoff.GainSays(known.Aim)} every year from now on.", "Mark the day", "laurels",
            new[] { new MomentFace(head.Id, "you · " + house.Name) }, MomentWords.AimBeside(w, head).Select(c => new MomentFace(c.Id, Kinship.Of(w, head, c))).ToList(), "",
            head.Id, YearInBrief.Family, "good", $"The house's aim is met: {what}.", "house")
        { CloseFrom = YearMoments.HouseAim, Why = MomentWords.StartAimWhy(w, content, head, house, title) is { Length: > 0 } told ? told + (known == null ? "" : $" From now on the house is {AimPayoff.KnownFor(known.Aim)}.") : known == null ? $"The house set out to {what}, and it has. The aim's plate names what it sets out to do next."
            : $"The house set out to {what}, and it has. From now on it is {AimPayoff.KnownFor(known.Aim)}, whoever heads it. What it sets out to do next is yours to say as the year opens." });
    }

    // ---------------- dressing the year's moments ----------------

    /// <summary>One story's cards in the order it happened (B-07): of a war with one house, the war won before the war that followed it,
    /// each where the heavier of them would stand. The rest keep the order of their weights.</summary>
    private static List<Moment> InStoryOrder(List<Moment> ordered)
    {
        var story = new[] { War, PeaceBroken, WarWon, WarLost, WarOver };
        foreach (var group in ordered.Where(m => story.Contains(m.Kind) && m.House.Length > 0 && m.When > 0).GroupBy(m => m.House).Where(g => g.Count() > 1).ToList())
        {
            var at = group.Select(m => ordered.IndexOf(m)).OrderBy(i => i).ToList();
            var told = group.OrderBy(m => m.When).ThenBy(m => m.Key, StringComparer.Ordinal).ToList();
            for (int i = 0; i < at.Count; i++) ordered[at[i]] = told[i];
        }
        return ordered;
    }

    /// <summary>Each moment's place among those of its kind in the game, its painting (the kind's variants in turn, never the same as the
    /// card before it) and its closing line (B-08, B-09).</summary>
    private static List<Moment> Dress(World w, List<Moment> ordered)
    {
        var dressed = new List<Moment>(ordered.Count); var seen = new Dictionary<string, int>(StringComparer.Ordinal); int salt = MomentWords.Salt(w); string last = "";
        foreach (var m in ordered)
        {
            int nth = w.Counter(BeforeKey(m.Kind)) + seen.GetValueOrDefault(m.Kind); seen[m.Kind] = seen.GetValueOrDefault(m.Kind) + 1;
            var variants = SceneArt.Variants(m.Kind); string scene = variants[nth % variants.Count];
            if (scene == last && variants.Count > 1) scene = variants[(nth + 1) % variants.Count];
            if (m.Kind == Marriage && m.Lead.All(f => w.Char(f.Id)?.Flags.Contains("plain_wedding") == true)) scene = "wedding-2";   // two families and nobody else: not the hall of a hundred
            last = scene;
            dressed.Add(m with { Nth = nth, Scene = scene, Close = MomentWords.Close(m.CloseFrom.Length > 0 ? m.CloseFrom : m.Kind, nth, salt) });
        }
        return dressed;
    }

    /// <summary>Called as a year opens, after the year in brief has marked where things stand (YearInBrief.Mark): how many of each kind of
    /// moment the game had shown before the year just ended, and how many with it. Read again in the same year, the moments are dressed
    /// the same.</summary>
    public static void Tally(World w, ContentDatabase content)
    {
        var kinds = For(w, content).GroupBy(m => m.Kind).ToList();
        foreach (var g in kinds)
        {
            int before = w.Counter(SeenKey(g.Key));
            w.WorldCounters[BeforeKey(g.Key)] = before; w.WorldCounters[SeenKey(g.Key)] = before + g.Count();
        }
        // an enemy's death is kept only for the year it is told in
        foreach (var key in w.WorldCounters.Where(kv => (kv.Key.StartsWith(ChiefFoeDiedPrefix, StringComparison.Ordinal) || kv.Key.StartsWith(ChiefFoeHeadedPrefix, StringComparison.Ordinal)) && kv.Value < w.Turn - 2).Select(kv => kv.Key).ToList())
            w.WorldCounters.Remove(key);
        LetGoDeaths(w);
    }
}
