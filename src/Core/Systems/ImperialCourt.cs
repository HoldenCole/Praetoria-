using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The Imperial court (the persona playtest, round 2, area F; docs/THRONE.md, "The court"): under any Imperium, for the player's house
/// when it is not the throne's, the throne is a person who speaks to the player. An audience the first time her regard passes
/// <see cref="AudienceAt"/>; a commission to a place at court when it reaches the place's own (the court's ladder, <see cref="Ladder"/>,
/// which "Master the Senate" climbs under a throne); her thanks or her anger after the player votes on a motion her house moved; the
/// rank she grants named on the card as hers; three further reports a life (a rival at court, the consort's request, a petition heard)
/// on a slow clock; a proscription's list with a name on it the player knows; and the new reign when the throne passes. One court report
/// a year at most, drawn as the year's report (<see cref="Due"/>). Reads the world and its counters; no dice.
/// </summary>
public static class ImperialCourt
{
    public const string AudienceId = "an_audience", CommissionId = "the_emperors_commission", RivalId = "a_rival_at_court", ConsortId = "the_consorts_request",
        PetitionId = "a_petition_heard", ListId = "a_name_on_the_list";
    public const string AudienceFlag = "court_audience", CommissionFlag = "court_commission", RivalFlag = "court_rival", ConsortFlag = "court_consort",
        PetitionFlag = "court_petition", ListFlag = "court_name_on_the_list";
    /// <summary>The court's reports: drawn by the court alone, as the year's report, never by the deck (EventEngine.GatherEligible).</summary>
    public static readonly IReadOnlySet<string> Reports = new HashSet<string>(StringComparer.Ordinal) { AudienceId, CommissionId, RivalId, ConsortId, PetitionId, ListId };
    /// <summary>The flags a court report is drawn on, the weightiest first.</summary>
    public static readonly string[] ReportFlags = { ListFlag, AudienceFlag, CommissionFlag, RivalFlag, ConsortFlag, PetitionFlag };
    /// <summary>The marks on the people a court report is about, for its roles: cleared every year.</summary>
    public const string RivalChar = "court:rival", ConsortChar = "court:consort", PetitionerChar = "court:petitioner", FugitiveChar = "court:fugitive";
    private static readonly string[] Marks = { RivalChar, ConsortChar, PetitionerChar, FugitiveChar };
    /// <summary>The monarch's regard of the head that brings the audience, once a reign.</summary>
    public const int AudienceAt = 10;
    /// <summary>The further court reports a head has in a life, and the years between two of them at the least.</summary>
    public const int TalesALife = 3, TaleEvery = 4;
    /// <summary>A place declined is offered again after so many years.</summary>
    public const int OfferAgainYears = 3;
    /// <summary>The monarch's regard after the player's vote on a motion of the throne's house: for it, and against it (half again when close).</summary>
    public const int ThanksRegard = 6, AngerRegard = -10;
    /// <summary>The throne's thanks or anger in a close count: half again (the vote screen says it before the vote, VoteStakes).</summary>
    public static int Close(int by) => by * 3 / 2;
    /// <summary>What sheltering a name on the list, and handing one over, does to the monarch's regard; and what the list's friends remember.</summary>
    public const int ShelterRegard = -15, HandOverRegard = 10, FriendsRemember = -10, PassageCredits = 5;

    // ---------------- the court's ladder (F-02) ----------------

    /// <summary>A place at court: the regard of the monarch it is given at, and how far it takes "Master the Senate" under a throne.</summary>
    public sealed record Place(string Id, int Regard, int At);
    public static readonly Place[] Ladder = { new("council", 25, 30), new("ministry", 40, 50), new("speaker", 55, 75), new("first", 70, 100) };
    public static string PlaceKey(string characterId) => "court_place:" + characterId;
    /// <summary>The place a person holds at court: 0 for none, else the rung of <see cref="Ladder"/> from 1.</summary>
    public static int PlaceOf(World w, Character c) => Math.Clamp(w.Counter(PlaceKey(c.Id)), 0, Ladder.Length);
    /// <summary>A place in words, for this person (the ministry by their service) under the monarch who reigns.</summary>
    public static string PlaceName(World w, Character c, int place)
    {
        string m = Monarch(w) is { } mon ? Pronoun.Monarch(mon) : "Emperor";
        return place switch
        {
            1 => $"a seat on the {m}'s council",
            2 => c.CareerTrack == "law" ? "Lord Chief Justice" : c.CareerTrack == "military" ? "Master of the Fleets" : "Chancellor of the Treasury",
            3 => $"the {m}'s Voice in the Senate",   // not the Reach's Speaker of the Senate, an office the throne holds (round 3: "two different Speakers")
            4 => "first of the council",
            _ => "no place at court",
        };
    }
    /// <summary>The ladder in words for the aim: each place, its score and the regard it is given at.</summary>
    public static string LadderSays(World w, Character c) =>
        "The places in order, with what each counts of the aim and the throne's regard it is offered at: " + string.Join("; ", Ladder.Select((p, i) => $"{PlaceName(w, c, i + 1)}, {p.At} ({Counted.Signed(p.Regard)})")) + ", which is the ambition had.";
    /// <summary>Where a person stands on the court's ladder: the score, the place reached ("" for none) and the next ("" at the top). Before
    /// the first place, the monarch's regard brings it to <see cref="AmbitionSystem.SenateUnheard"/> at most.</summary>
    public static (int score, string reached, string next) Rise(World w, Character c)
    {
        int place = PlaceOf(w, c);
        if (ThroneSystem.Emperor(w)?.Id == c.HouseId && w.House(c.HouseId) is { } own && Economy.HeadOf(w, own)?.Id == c.Id) return (100, "the throne", "");   // the monarch is above the court's ladder
        if (place == 0) return (Math.Clamp(Regard(w, c) / 3, 0, AmbitionSystem.SenateUnheard), "", PlaceName(w, c, 1));
        return (Ladder[place - 1].At, PlaceName(w, c, place), place < Ladder.Length ? PlaceName(w, c, place + 1) : "");
    }
    /// <summary>Whether a person holds an office, as the house's aims count one: an office of the Reach, a magistracy, a seat on the ladder,
    /// or, under a throne (where the throne holds every office of the Reach), a place at court (the persona loop, round 3: the aim "Hold an
    /// office" never ticked while the player sat first of the Empress's council). One rule for every aim and screen.</summary>
    public static bool HoldsOffice(World w, Character p) =>
        w.Offices.Any(o => o.CharacterId == p.Id) || w.Magistrates.Any(m => m.CharacterId == p.Id) || LadderSystem.Seat(w, p.Id) != null || (w.IsImperium && PlaceOf(w, p) > 0);
    /// <summary>The aim's step for an office, as the age has it: under a throne a place at court is named beside it.</summary>
    public static string OfficeStep(World w, bool ofTheReach = false) => w.IsImperium ? "Hold an office or a place at court" : ofTheReach ? "Hold an office of the Reach" : "Hold an office";
    /// <summary>What the step says of the head: the office or the place held, or where one is had. Under a throne the offices of the Reach
    /// are the throne's, and a place at court is the office a house of the court may hold.</summary>
    public static string OfficeSays(World w, Character p, bool onTheLadder = false)
    {
        if (w.IsImperium)
        {
            int place = PlaceOf(w, p);
            if (place > 0) return $"You are {PlaceName(w, p, place)}: a place at court, which counts as an office.";
            if (HoldsOffice(w, p)) return "You hold one.";
            return Monarch(w) is { } m && m.Id != p.Id
                ? $"Under the throne every office of the Reach is the throne's. A place at court counts: {StyledThen(w, m)} gives {PlaceName(w, p, 1)} at a regard of {Counted.Signed(Ladder[0].Regard)}, and thinks {Counted.Signed(Regard(w, p))} of you."
                : "Under the throne every office of the Reach is the throne's, and a place at court counts.";
        }
        return HoldsOffice(w, p) ? "You hold one." : onTheLadder ? "Stand when an office is open on the ladder." : "Offices are under Senate.";
    }
    /// <summary>The house's place at court in a line for the Senate's offices: "At court you are first of the Empress's council." or null
    /// outside a court.</summary>
    public static string? CourtLine(World w, Character p)
    {
        if (!AtCourt(w, out var me, out _) || me.Id != p.Id) return null;
        int place = PlaceOf(w, p);
        return place > 0 ? $"At court you are {PlaceName(w, p, place)}, a place the throne gives, which the house's aims count as an office."
            : $"You hold no place at court: the throne gives {PlaceName(w, p, 1)} at its regard of {Counted.Signed(Ladder[0].Regard)}, and a place at court counts as an office for the house's aims.";
    }

    /// <summary>The Senate's header under a throne, in the place of the consulship (the persona loop, round 3: "the Imperium still speaks
    /// the Republic"): the player's place at court in a few words, and the line that says what it is. The throne's own house holds every
    /// office; one with no court to stand at is told that the throne gives every office.</summary>
    public static (string fact, string tip) Fact(World w, Character p)
    {
        if (ThroneSystem.Emperor(w) is { } throne && throne.Id == p.HouseId) return ("The offices are yours", "Under the throne every office of the Reach is the throne's to give, and the throne is your house's.");
        if (CourtLine(w, p) is not { } line) return ("The throne gives every office", "Under the throne no office of the Reach is elected: the throne gives every one of them.");
        int place = PlaceOf(w, p);
        return (place > 0 ? PurseBook.Cap(PlaceName(w, p, place)) : "No place at court", line);
    }

    /// <summary>The next place at court, and the regard it is given at; null at the top.</summary>
    public static Place? Next(World w, Character c) => PlaceOf(w, c) is var p && p < Ladder.Length ? Ladder[p] : null;

    // ---------------- the monarch ----------------

    /// <summary>The one on the throne: the head of the house that holds it. Null in the Republic, or when no house holds it.</summary>
    public static Character? Monarch(World w) => w.IsImperium && ThroneSystem.Emperor(w) is { } h ? Economy.HeadOf(w, h) : null;
    /// <summary>Is this person the one on the throne?</summary>
    public static bool IsMonarch(World w, Character? c) => c != null && Monarch(w)?.Id == c.Id;
    /// <summary>A person as the court names them: the monarch "Livia Aurelian, Empress"; anyone else by name.</summary>
    public static string Styled(World w, Character c) => IsMonarch(w, c) ? $"{c.Name}, {Pronoun.Monarch(c)}" : c.Name;
    /// <summary>The same with the title closed by a comma, for a name a verb or a clause follows: "Livia Aurelian, Empress, thanks you",
    /// never "Livia Aurelian, Empress thanks you" (the persona playtest, round 3).</summary>
    public static string StyledThen(World w, Character c) => IsMonarch(w, c) ? $"{c.Name}, {Pronoun.Monarch(c)}," : c.Name;
    /// <summary>A person's station in a few words: the monarch's crown first and the career after it ("Empress, a judge by training"),
    /// anyone else their rank in their service (F-03).</summary>
    public static string Station(World w, Character c, string? rank)
    {
        if (!IsMonarch(w, c)) return rank ?? "";
        return rank is { Length: > 0 } r ? $"{Pronoun.Monarch(c)}, {Counted.A(Counted.Lower(Trained(c, r)))} by training" : Pronoun.Monarch(c);
    }
    private static string Trained(Character c, string rank) => c.CareerTrack switch { "law" => "judge", "military" => "officer of the fleet", "stewardship" => "administrator", _ => rank };
    /// <summary>What the monarch thinks of this person.</summary>
    public static int Regard(World w, Character c) => Monarch(w) is { } m && m.Id != c.Id ? Opinion.Of(w, m, c) : 0;

    /// <summary>The player's head stands at court: an Imperium, a monarch alive, and the player's house of the Reach and not the throne's.</summary>
    public static bool AtCourt(World w, out Character me, out Character monarch)
    {
        me = null!; monarch = null!;
        if (!w.IsImperium || w.InAcademy || w.Protagonist is not { Alive: true } p || w.House(p.HouseId) is not { } house) return false;
        if (ThroneSystem.Emperor(w) is not { } throne || throne.Id == house.Id || Economy.HeadOf(w, throne) is not { Alive: true } m || !PolitySystem.InReach(w, house.Id)) return false;
        me = p; monarch = m; return true;
    }

    // ---------------- the year's court report ----------------

    private static string AudienceKey(string meId, string monarchId) => $"court_audience:{meId}:{monarchId}";
    private static string OfferedKey(string meId) => "court_offered:" + meId;
    private static string TalesKey(string meId) => "court_tales:" + meId;
    private static string TaleKey(string meId) => "court_tale_at:" + meId;
    /// <summary>The year a tale of the slow clock was told to this head: each is told once in a life (the persona loop, round 3: "The
    /// Consort's Request came back word for word", nine years on).</summary>
    public static string ToldKey(string flag, string meId) => $"court_told:{flag}:{meId}";
    private static string ListedKey(string houseId, string meId) => $"court_listed:{houseId}:{meId}";
    public static string ProscribedKey(string houseId) => "proscribed:" + houseId;

    /// <summary>As the year opens, before its reports are drawn: the reign is watched (a new monarch is the New Reign), last year's court
    /// marks come down, and the one court report the year has, if any, is raised: a name on a list, an audience, a commission, or one of the
    /// slow clock's three. The flag it raises is marked this year, and drawn at once (TurnController, as the year's report).</summary>
    public static string? Check(World w)
    {
        Watch(w);
        foreach (var f in ReportFlags) w.WorldFlags.Remove(f);
        foreach (var c in w.Characters.Values) foreach (var m in Marks) c.Flags.Remove(m);
        if (!AtCourt(w, out var me, out var monarch)) return null;
        // the monarch's own consort is not called to an audience with the monarch, whispered against to the monarch, nor shown the court's
        // lists; the commission still comes, from the monarch's own hand (the Institute playthrough of 2026-12-17: "the doors of the throne
        // room open on Livia Aurelian... Cassian Thorne, her consort, stands at her shoulder", to Cassian Thorne)
        bool wed = DynastySystem.Spouse(w, monarch)?.Id == me.Id;
        int regard = Regard(w, me); string? raise = null;
        Said.Keep(w, "court_consort", DynastySystem.Spouse(w, monarch) is { } consort ? $"{consort.Name}, {Pronoun.His(monarch)} consort, stands at {Pronoun.His(monarch)} shoulder" : $"{Pronoun.HeCap(monarch)} sits alone: there is no consort on the dais");
        Said.Keep(w, "court_regard", $"{Pronoun.HeCap(monarch)} {Pronoun.Verb(monarch, "think", "thinks")} {Counted.Signed(regard)} of you");
        if (!wed && OnTheList(w, me) is { } listed)
        {
            listed.who.Flags.Add(FugitiveChar); raise = ListFlag;
            Said.Keep(w, "court_tie", listed.tie);
            Said.Keep(w, "court_list", ListSays(w, listed.who.HouseId));
            w.WorldCounters[ListedKey(listed.who.HouseId, me.Id)] = w.Turn;
        }
        else if (!wed && regard > AudienceAt && !w.WorldCounters.ContainsKey(AudienceKey(me.Id, monarch.Id))) raise = AudienceFlag;
        else if (Next(w, me) is { } next && regard >= next.Regard && (!w.WorldCounters.TryGetValue(OfferedKey(me.Id), out int offered) || w.Turn - offered >= OfferAgainYears))
        {
            raise = CommissionFlag;
            int place = PlaceOf(w, me) + 1;
            w.WorldCounters[Events.EventEngine.VersionKey(CommissionId)] = place - 1;   // each place on the ladder its own scene (round 3: one letter four times)
            Said.Keep(w, "court_place", PlaceName(w, me, place));
            Said.Keep(w, "court_offer", place switch { 2 => "the office of " + PlaceName(w, me, place), 4 => "the first place on the council", _ => PlaceName(w, me, place) });   // what was offered, as a thing one declines (round 3: "offers you Lord Chief Justice")
            Said.Keep(w, "court_rose", place == 1 ? "rose with " + PlaceName(w, me, place) : "rose " + PlaceName(w, me, place));
            Said.Keep(w, "court_next", place < Ladder.Length ? $"The next place, {PlaceName(w, me, place + 1)}, is given at a regard of {Ladder[place].Regard}" : "There is no place above it but the throne");
            string first = monarch.Name.Split(' ')[0];
            Said.Keep(w, Said.CourtBearer, wed ? $"A letter under {monarch.Name}'s own seal, which {first} lays beside your plate at breakfast {Pronoun.Himself(monarch)}"
                : $"A letter under {monarch.Name}'s own seal, brought by a page who has been told to wait for the answer");
            Said.Keep(w, Said.CourtWait, wed ? $"“I could simply give it to you,” {first} says. “I would rather the court saw you take it.”"
                : $"“The {Pronoun.Monarch(monarch)} does not like to be kept waiting,” the page says, “and likes very much to be thanked.”");
        }
        else if (!wed && w.Counter(TalesKey(me.Id)) < TalesALife && (!w.WorldCounters.TryGetValue(TaleKey(me.Id), out int last) || w.Turn - last >= TaleEvery) && Tale(w, me, monarch, regard) is { } tale)
        {
            raise = tale;
            w.WorldCounters[TaleKey(me.Id)] = w.Turn;
        }
        if (raise == null) return null;
        w.WorldFlags.Add(raise); w.WorldCounters["mark:" + raise] = w.Turn;
        return raise;
    }

    /// <summary>The report has been drawn, or could not be: its flag comes down, so the deck does not draw it a second time.</summary>
    public static void Drawn(World w, string flag, bool told)
    {
        w.WorldFlags.Remove(flag); w.WorldCounters.Remove(Events.EventEngine.VersionKey(CommissionId));
        if (told && flag is RivalFlag or ConsortFlag or PetitionFlag && w.Protagonist is { } teller) w.WorldCounters[ToldKey(flag, teller.Id)] = w.Turn;   // each tale once in a life
        if (!told && flag is RivalFlag or ConsortFlag or PetitionFlag && w.Protagonist is { } me) w.WorldCounters.Remove(TaleKey(me.Id));   // a tale not told is not spent
        if (told && flag is RivalFlag or ConsortFlag or PetitionFlag && w.Protagonist is { } p) w.WorldCounters[TalesKey(p.Id)] = w.Counter(TalesKey(p.Id)) + 1;
    }

    /// <summary>One of the slow clock's reports, by the monarch's regard and the house's rank, or null: a rival at court once the throne
    /// thinks well of you; the consort's request while it thinks well enough of you to be asked; a petition heard at the throne by a house
    /// of rank. The first that has its people, in an order the year turns.</summary>
    private static string? Tale(World w, Character me, Character monarch, int regard)
    {
        var house = w.House(me.HouseId)!; int rank = Progression.Title.RankOf(house.Title);
        var order = new List<string>();
        if (regard >= 15) order.Add(RivalFlag);
        if (regard >= 5 && DynastySystem.Spouse(w, monarch) != null) order.Add(ConsortFlag);
        if (rank >= 2 || regard >= 20) order.Add(PetitionFlag);
        order.RemoveAll(f => w.WorldCounters.ContainsKey(ToldKey(f, me.Id)));   // a tale told is not told again to the same head
        if (order.Count == 0) return null;
        int start = w.Turn % order.Count;
        foreach (var flag in order.Skip(start).Concat(order.Take(start)))
        {
            if (flag == RivalFlag && RivalOf(w, me, monarch) is { } rival) { rival.Flags.Add(RivalChar); Said.Keep(w, "court_rival", $"{Pronoun.HisCap(monarch)} regard of {rival.Name} stands at {Counted.Signed(Opinion.Of(w, monarch, rival))}, and of you at {Counted.Signed(regard)}"); return flag; }
            if (flag == ConsortFlag && DynastySystem.Spouse(w, monarch) is { } consort) { consort.Flags.Add(ConsortChar); return flag; }
            if (flag == PetitionFlag) { me.Flags.Add(PetitionerChar); return flag; }
        }
        return null;
    }

    /// <summary>The head of another house of the Reach the monarch thinks best of, who is no friend of yours: a rival at court.</summary>
    private static Character? RivalOf(World w, Character me, Character monarch) =>
        w.Houses.Values.Where(h => h.Id != me.HouseId && h.Id != monarch.HouseId && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id))
            .Select(h => Economy.HeadOf(w, h)).Where(c => c is { Alive: true } && Opinion.Of(w, c, me) < 25)
            .OrderByDescending(c => Opinion.Of(w, monarch, c!)).ThenBy(c => c!.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>A person of a house proscribed this year or last whom the player is tied to: kin, the head of a client house, a friend
    /// the player thinks +25 of, or an enemy. One a house, once.</summary>
    private static (Character who, string tie)? OnTheList(World w, Character me)
    {
        foreach (var h in w.Houses.Values.Where(h => h.Id != me.HouseId && w.WorldCounters.TryGetValue(ProscribedKey(h.Id), out int at) && w.Turn - at <= 1).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (w.WorldCounters.ContainsKey(ListedKey(h.Id, me.Id))) continue;
            var people = w.LivingCharacters().Where(c => c.HouseId == h.Id && c.Age >= DynastySystem.AgeOfMajority).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            foreach (var c in people) if (Kinship.Said(w, c) is var kin && kin != c.Name && kin != "you") return (c, $"{c.Name} is {kin}, and the list does not care whose blood {Pronoun.He(c)} {Pronoun.Verb(c, "share", "shares")}");
            if (h.PatronId == me.HouseId && Economy.HeadOf(w, h) is { Alive: true } client) return (client, $"{client.Name} heads your client house, and came to you because a patron is owed that");
            foreach (var c in people) if (Opinion.Of(w, me, c) >= 25) return (c, $"{c.Name} is a friend of yours: you think {Counted.Signed(Opinion.Of(w, me, c))} of {Pronoun.Him(c)}");
            foreach (var c in people) if (Opinion.Of(w, me, c) <= -25) return (c, $"{c.Name} is your enemy, and has come to you of all the doors in the Reach");
        }
        return null;
    }

    /// <summary>The people of a proscribed house named on the list, in words.</summary>
    public static string ListSays(World w, string houseId)
    {
        var names = w.LivingCharacters().Where(c => c.HouseId == houseId && c.Age >= DynastySystem.AgeOfMajority).OrderByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).Select(c => c.Name).Take(6).ToList();
        return names.Count == 0 ? "The list names nobody living" : $"The list names {And(names)}";
    }

    // ---------------- the answers ----------------

    /// <summary>A court report answered (EventEngine.Resolve, after its effects): what the throne does with the answer that a card's
    /// effects cannot say.</summary>
    public static void Answered(World w, string eventId, string choiceId, Events.Binding binding)
    {
        if (w.Protagonist is not { } me) return;
        var monarch = Monarch(w);
        switch (eventId)
        {
            case AudienceId:
                if (monarch != null) w.WorldCounters[AudienceKey(me.Id, monarch.Id)] = w.Turn;
                if (monarch != null) LifeSystem.Note(w, me, "court", $"Had an audience of {Styled(w, monarch)}.");
                break;
            case CommissionId:
                w.WorldCounters[OfferedKey(me.Id)] = w.Turn;
                if (choiceId == "take_the_place")
                {
                    int place = PlaceOf(w, me) + 1; if (place > Ladder.Length) break;
                    w.WorldCounters[PlaceKey(me.Id)] = place;
                    string name = PlaceName(w, me, place);
                    LifeSystem.Note(w, me, "office", $"Was made {name} by {(monarch != null ? Styled(w, monarch) : "the throne")}.");
                    w.Tell("good", $"{(monarch != null ? StyledThen(w, monarch) : "The throne")} {(place == 1 ? "gives" : "names")} you {name}.{(Next(w, me) is { } n ? $" The next place at court is given at a regard of {n.Regard}." : " There is no place at court above it.")}", "you", monarch?.Id ?? "");
                }
                break;
            case ListId:
                if (!binding.TryGet("fugitive", out var fid) || w.Char(fid) is not { } fugitive) break;
                string of = w.House(fugitive.HouseId)?.Name ?? "a proscribed house";
                if (choiceId == "shelter_them")
                {
                    w.WorldCounters["court_hidden_ally:" + fugitive.Id] = w.Turn;
                    LifeSystem.Note(w, me, "court", $"Hid {fugitive.Name} of {of} from the lists.");
                }
                else if (choiceId == "hand_them_over" && w.House(fugitive.HouseId) is { } theirs && Economy.HeadOf(w, theirs) is { } theirHead)
                {
                    // the house's friends remember who gave its people up
                    foreach (var h in w.Houses.Values.Where(h => h.Id != me.HouseId && h.Id != fugitive.HouseId && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
                        if (Economy.HeadOf(w, h) is { } hh && Opinion.Of(w, hh, theirHead) >= 25) RegardBook.Move(w, hh.Id, me.Id, FriendsRemember, RegardBook.Court, $"gave {fugitive.Name} up to the lists");
                    LifeSystem.Note(w, me, "court", $"Gave {fugitive.Name} of {of} up to the throne's officers.");
                }
                else if (choiceId == "pay_their_way")
                {
                    fugitive.Flags.Add("fled_the_lists");
                    LifeSystem.Note(w, me, "court", $"Paid {fugitive.Name}'s passage out of the Reach, away from the lists.");
                }
                break;
        }
    }

    /// <summary>The player has voted on a motion the throne's own house moved (SenateSystem, at the count): the monarch's regard moves, and
    /// {he} says so. A close vote is felt half again as much.</summary>
    public static void Voted(World w, Motion m, string? mine, bool cast, bool close, string name = "")
    {
        if (!cast || mine == null || !AtCourt(w, out var me, out var monarch) || m.ProposerHouseId != monarch.HouseId || !m.Votes.TryGetValue(mine, out int vote) || vote == 0) return;
        int by = vote > 0 ? ThanksRegard : AngerRegard; if (close) by = Close(by);
        RegardBook.Move(w, monarch.Id, me.Id, by, RegardBook.Vote, deed: $"Your vote {(vote > 0 ? "for" : "against")} the throne's {(name.StartsWith("the ", StringComparison.Ordinal) ? name[4..] : name.Length > 0 ? name : "motion")}, year {w.Turn}.");   // the motion's name, never its whole sentence (round 3: "send it., year 2")
        string what = m.Said.Length > 0 ? m.Said.TrimEnd('.', ' ') : "the throne's motion";
        w.Tell(vote > 0 ? "good" : "warn", vote > 0
            ? $"{StyledThen(w, monarch)} thanks you for your vote{(close ? ", in a count that close," : "")} for {Pronoun.His(monarch)} house's motion ({what}): {Pronoun.His(monarch)} regard of you rises {by}."
            : $"{StyledThen(w, monarch)} has heard how you voted{(close ? ", in a count that close," : "")} on {Pronoun.His(monarch)} house's motion ({what}), and is angered: {Pronoun.His(monarch)} regard of you falls {-by}.", "relations", monarch.Id);
    }

    // ---------------- the rank the throne grants (F-01) ----------------

    /// <summary>The throne has granted a house a rank: the giver is kept, so the card of the rank won names the monarch.</summary>
    public static void Granted(World w, House h)
    {
        if (Monarch(w) is { } m && m.HouseId != h.Id) w.Facts[GiverKey(h.Id)] = $"{w.Turn}|{m.Id}";
    }
    private static string GiverKey(string houseId) => "court:rank_giver:" + houseId;
    /// <summary>The monarch who granted this house its rank in this year or the last, or null.</summary>
    public static Character? Giver(World w, string houseId, int year)
    {
        if (!w.Facts.TryGetValue(GiverKey(houseId), out var kept)) return null;
        var parts = kept.Split('|'); return parts.Length == 2 && int.TryParse(parts[0], out int turn) && turn >= year && turn <= year + 1 ? w.Char(parts[1]) : null;
    }

    // ---------------- the reign (F-06) ----------------

    private const string MonarchKey = "court:monarch", ReignKey = "court:reign";
    /// <summary>The monarch is watched as each year opens: one who is not the last is a new reign, kept with who reigned before and what
    /// each thought of the player's head, for the New Reign card.</summary>
    public static void Watch(World w)
    {
        var now = Monarch(w); if (now == null) return;
        if (w.Facts.TryGetValue(MonarchKey, out var was) && was != now.Id && w.Char(was) is { } old)
        {
            var me = w.Protagonist;
            int before = me != null ? w.Counter("court:regard_last") : 0;
            w.Facts[ReignKey] = $"{w.Turn}|{old.Id}|{now.Id}|{before}";
        }
        w.Facts[MonarchKey] = now.Id;
        if (w.Protagonist is { } p) w.WorldCounters["court:regard_last"] = Regard(w, p);
    }
    /// <summary>The reign that began as this year opened: who reigned before, who reigns now, and what the one before thought of the
    /// player's head. Null in a year with no new reign.</summary>
    public static (Character old, Character now, int before)? NewReign(World w)
    {
        if (!w.Facts.TryGetValue(ReignKey, out var kept)) return null;
        var p = kept.Split('|'); if (p.Length != 4 || !int.TryParse(p[0], out int turn) || turn != w.Turn || w.Char(p[1]) is not { } old || w.Char(p[2]) is not { } now) return null;
        return (old, now, int.TryParse(p[3], out int before) ? before : 0);
    }

    // ---------------- proscriptions (F-05) ----------------

    /// <summary>A house is named in proscriptions (EdictSystem, "confiscate"): the year is kept for its page and the list, its people are
    /// named, and under a throne its offices pass to the throne and its richest world to the house that proscribed it, named.</summary>
    public static void Proscribed(World w, House target, House by, Character actor)
    {
        w.WorldCounters[ProscribedKey(target.Id)] = w.Turn; w.Facts["proscribed_by:" + target.Id] = by.Id;
        string list = ListSays(w, target.Id);
        var gone = new List<string>();
        if (w.IsImperium)
        {
            foreach (var o in w.Offices.Where(o => o.HouseId == target.Id).ToList())
            {
                w.Char(o.CharacterId)?.Flags.Remove("office:" + o.OfficeId); o.HouseId = by.Id;
                if (Economy.HeadOf(w, by) is { } bh) { o.CharacterId = bh.Id; o.SinceTurn = w.Turn; bh.Flags.Add("office:" + o.OfficeId); }
                gone.Add($"its office of {o.OfficeId.Replace('_', ' ')} passes to {by.Name}");
            }
            var seat = WarLedger.SeatOf(w, target.Id);   // the house keeps its seat: the richest of its other worlds goes
            var world = w.HoldingsOf(target.Id).Where(x => x.IsPlanet && !x.InRebellion && x.Id != seat?.Id).OrderByDescending(x => x.Population).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
            if (world != null && w.HoldingsOf(target.Id).Count(x => x.IsPlanet) > 1)
            {
                world.FormerOwnerId = target.Id; world.OwnerId = by.Id; if (Economy.HeadOf(w, by) is { } gov) world.GovernorId = gov.Id;
                gone.Add($"its world of {world.Name} passes to {by.Name}");
            }
        }
        w.Log($"{list}.{(gone.Count > 0 ? " " + PurseBook.Cap(And(gone)) + "." : "")}");
        if (w.Protagonist is { } me && me.HouseId != target.Id)   // under THE SENATE in the year's brief, with the names (F-05)
            w.Tell("info", $"The lists against {target.Name} are posted in every port of the Reach. {list}.{(gone.Count > 0 ? " " + PurseBook.Cap(And(gone)) + "." : "")}", "senate", target.Id);
    }
    /// <summary>The line on a proscribed house's page, or null: "Proscribed by the throne in year 10".</summary>
    public static string? ProscribedSays(World w, string houseId)
    {
        if (!w.WorldCounters.TryGetValue(ProscribedKey(houseId), out int at)) return null;
        string by = w.Facts.TryGetValue("proscribed_by:" + houseId, out var id) && w.House(id) is { } h ? (h.Title == Progression.Title.Emperor ? "the throne" : h.Name) : "the throne";
        return $"Proscribed by {by} in year {at}";
    }

    // ---------------- the throne's history (F-04) ----------------

    /// <summary>How the Republic became an Imperium in this game, read from the throne's record, or null where the throne is older than the
    /// game (the Imperial Court's start, whose history the glossary and the lecture tell as written). The year it was taken, by whom and how,
    /// the houses proscribed since, and what the Senate kept. Plain history.</summary>
    public static string? History(World w)
    {
        if (!w.IsImperium || ThroneSystem.Emperor(w) is not { } throne || !w.WorldCounters.TryGetValue(ThroneSystem.SinceKey, out int since)) return null;
        var first = w.Characters.Values.Where(c => c.Flags.Contains("first_emperor")).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        string firstHouse = first != null ? w.House(first.HouseId)?.Name ?? throne.Name : throne.Name;
        string how = first != null ? $"{first.Name} of {firstHouse} marched on the capital with a fleet that would not lay down its command and held its orbit, and the Senate named {Pronoun.Him(first)} {Pronoun.Monarch(first)}"
            : w.Counter(ThroneSystem.HowKey) == 1 ? $"{throne.Name} took the throne by force" : $"{throne.Name} proclaimed the Imperium, and the Senate did not stand in its way";
        var listed = w.WorldCounters.Where(kv => kv.Key.StartsWith(ProscribedPrefix, StringComparison.Ordinal) && kv.Value >= since).OrderBy(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => w.House(kv.Key[ProscribedPrefix.Length..])?.Name ?? "a house now gone").ToList();
        string proscribed = listed.Count == 0 ? "No house has been proscribed since." : $"{And(listed)} {(listed.Count == 1 ? "has been" : "have been")} proscribed since.";
        string holds = first != null && first.HouseId != throne.Id ? $" {throne.Name} holds the throne now." : "";
        return $"The Reach under a throne. In year {since} {how}, and the Republic ended: the throne took every office of the Reach, and the consulships ended with it.{holds} {proscribed} "
            + "The Senate kept its seats, its vote by weight and its Acts: it advises, and the throne confirms or strikes what it carries.";
    }
    private const string ProscribedPrefix = "proscribed:";
    /// <summary>A glossary entry as this game reads it: "The Imperium" from the throne's record where the throne was taken in play.</summary>
    public static string Means(World? w, string termId, string means) => w != null && termId == "the_imperium" && History(w) is { } h ? h : means;
    /// <summary>A lecture's paragraphs as this game reads them: the Imperium's lecture opens on the throne's record where it was taken in play.</summary>
    public static IReadOnlyList<string> Lecture(World? w, string lessonId, IReadOnlyList<string> paragraphs) =>
        w != null && lessonId == "the_senate" && w.IsImperium && paragraphs.Count > 0 && History(w) is { } h ? new[] { h }.Concat(paragraphs.Skip(1)).ToList() : paragraphs;

    // ---------------- words ----------------

    /// <summary>Names joined as a sentence says them: "A", "A and B", "A, B and C".</summary>
    public static string And(IReadOnlyList<string> names) => names.Count switch { 0 => "", 1 => names[0], _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1] };
}
