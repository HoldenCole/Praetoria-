using Praetoria.Core.Careers;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The people of the house act on what they want (docs/AMBITIONS.md; docs/PROCESS.md, "One person, not a house"). Every grown
/// member has an ambition, and pursues it without being told: one who wants a command takes one that stands empty, one who wants
/// a fortune founds a venture with their own money, one who wants to restore the house puts their purse into it, one who wants
/// the seat builds a standing to rival the heir's. Now and then they ASK the head for something that would help: a command, a
/// stake, a word spoken for their promotion, to be named heir. The head grants it or refuses; that is the whole of the head's
/// part. They succeed or are thwarted either way, and remember which the head made easier.
/// Only the player's house is run by it. RNG-free.
/// </summary>
public sealed class AmbitionSystem
{
    public const string Command = "command", Stake = "stake", Word = "word", Heir = "heir", Love = "love", Season = "season";
    public const int Adult = DynastySystem.AgeOfMajority, AskEvery = 4, RequestYears = 2, RestYears = 4, FortuneAt = 50, GivenAt = 34, WordInfluence = 2, ThwartedAfter = 10;
    // each year
    public const string AskingFlag = "kin_asks_for_help";
    // deeds
    public const string FulfilledFlag = "kin_fulfilled", ThwartedFlag = "kin_thwarted", FoundedFlag = "kin_founded_a_venture", HeirNamedFlag = "heir_named", RefusedFlag = "kin_refused";
    public const string FulfilledChar = "has_what_they_wanted", ThwartedChar = "thwarted", FounderChar = "founded_a_venture", AskingChar = "asking_the_head";
    public const string FailedFlag = "kin_failed", FailedChar = "has_failed", QuarrelFlag = "kin_quarrel", QuarrelFirst = "quarrel_first", QuarrelSecond = "quarrel_second", GaveUpFlag = "kin_gave_up";
    public const int GiveUpAfter = 3, QuarrelRegard = 3, GrudgeRegard = 8, RestoreKeeps = 3, PoorAt = 60, RestoredAt = 150, VentureCounts = 2;
    /// <summary>The worth at which a house is rich again: <see cref="RestoredAt"/>, or the worth of the middle house of the Reach as the year
    /// opened, whichever is the more. Every house grows richer as the years go on, so a figure alone was reached by waiting (the Fallen House
    /// run: "rich again" in year 5, the house 23rd of 31 in worth and below the middle of the Reach).</summary>
    /// <remarks>The figure is set once, the first time the house's worth is reckoned (<see cref="SetRestoredBar"/>): half as much again as that,
    /// in round thousands. It moved every year before, and two of the price trend's buyers gave the aim up for it
    /// (2026-12-24: "goalposts move while I climb. I do not care about this number").</remarks>
    public static int RestoredBar(World w)
    {
        int kept = w.Counter(Presentation.Goals.RestoredBarKey); if (kept > 0) return kept;
        var worths = w.Houses.Values.Where(h => !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id)).Select(h => h.Wealth).OrderBy(x => x).ToList();
        int bar = worths.Count == 0 ? RestoredAt : Math.Max(RestoredAt, worths[worths.Count / 2]);
        // a house already worth that as the saga began has more to win back: half as much again as it began with (the price trend, 2026-12-24:
        // "your ambition is won" on the first day, beside a warning of ruin in three years)
        int began = w.Counter(Presentation.Goals.StartWorthKey); return began >= RestoredAt ? Math.Max(bar, began + began / 2) : bar;
    }
    public static void SetRestoredBar(World w)
    {
        if (w.WorldCounters.ContainsKey(Presentation.Goals.RestoredBarKey) || w.Turn > 1) return;
        int began = w.Counter(Presentation.Goals.StartWorthKey); w.WorldCounters.Remove(Presentation.Goals.StartWorthKey); int bar = Math.Max(RestoredBar(w), began);
        if (began > 0) w.WorldCounters[Presentation.Goals.StartWorthKey] = began; bar += bar / 2;
        w.WorldCounters[Presentation.Goals.RestoredBarKey] = (bar + 9) / 10 * 10;
    }
    public const int SideBy = 10, SideRegard = 2;
    /// <summary>Who of the house stands behind which of two who quarrel: each of the others, the head apart, who thinks better of
    /// one than of the other by a clear margin.</summary>
    public static (List<Character> withA, List<Character> withB) Sides(World w, IEnumerable<Character> members, Character a, Character b)
    {
        int Reg(Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;
        var others = members.Where(m => m.Id != a.Id && m.Id != b.Id && m.Id != w.ProtagonistId && m.Age >= DynastySystem.AgeOfMajority).OrderBy(m => m.Id, StringComparer.Ordinal).ToList();
        return (others.Where(m => Reg(m, a) - Reg(m, b) >= SideBy).ToList(), others.Where(m => Reg(m, b) - Reg(m, a) >= SideBy).ToList());
    }
    private static readonly string[] DeedFlags = { FulfilledFlag, ThwartedFlag, FoundedFlag, HeirNamedFlag, RefusedFlag, FailedFlag, QuarrelFlag, GaveUpFlag };

    /// <summary>One who asked for the command of a fleet has been given it another way (on the fleet's card, stepping up to it while it
    /// stood empty, taking it up again after a triumph): the request is answered, and struck, so it is not granted a second time "over"
    /// the one who holds it, who is the same person (the playtest of 2026-12, C16: "gives Corvin ... over Corvin Castellan").</summary>
    public static void Given(Character c, Fleet f)
    {
        if (c.Pursuit is { Request: Command } u && u.RequestArg == f.Id) { u.Request = ""; u.RequestArg = ""; c.Flags.Remove(AskingChar); }
    }

    /// <summary>A failure of their own (an election lost, a battle lost in command) is written into their life, costs them, and counts
    /// against what they want. Three, and they give the thing up. Only the lives that are kept: the player's house.</summary>
    public static void Setback(World w, Character c, string what)
    {
        var p = w.Protagonist; if (p == null || !c.Alive || c.HouseId != p.HouseId) return;
        LifeSystem.Note(w, c, "failure", what); c.Stress = Math.Min(100, c.Stress + 5);
        if (c.Pursuit is { Fulfilled: false } u) u.Setbacks++;
        if (c.Id != p.Id) { c.Flags.Add(FailedChar); Mark(w, FailedFlag); }
    }

    /// <summary>Has this person the thing that was quarrelled over: the office, the command?</summary>
    private static bool Has(World w, Character c, string prize) =>
        prize.StartsWith("the office of ") ? LadderSystem.Seat(w, c.Id)?.OfficeId == prize["the office of ".Length..]
        : prize.StartsWith("the command of ") && w.Fleets.Values.Any(f => f.AdmiralId == c.Id && "the command of " + f.Name == prize);

    /// <summary>What a relative is trying for that somebody else could be trying for too: a rung, a fleet, the house itself.</summary>
    public static string Prize(World w, Character c, Character? heir)
    {
        if (w.Candidacies.FirstOrDefault(cd => cd.CharacterId == c.Id) is { } cd) return "the office of " + cd.RungId;
        if (c.Pursuit is { Fulfilled: false, Request: Command } u && w.Fleets.TryGetValue(u.RequestArg, out var f)) return "the command of " + f.Name;
        if (c.Pursuit is { Fulfilled: false, Goal: "seize_the_throne" } || (heir?.Id == c.Id && c.Pursuit is { Goal: "seize_the_throne" })) return "the house";
        return "";
    }

    private readonly BusinessCatalog _ventures; private readonly HoldingCatalog _holdings; private readonly TitleCatalog? _titles; private readonly CareerCatalog _careers;
    public AmbitionSystem(BusinessCatalog ventures, HoldingCatalog holdings, TitleCatalog? titles, CareerCatalog careers) { _ventures = ventures; _holdings = holdings; _titles = titles; _careers = careers; }
    /// <summary>The ventures' books, for what a venture would earn where it is founded: a kinsman asks to found one that earns something
    /// before one that loses money (the Imperial Court playthrough of 2026-12-16: Elara asked three times for an insurance house that would
    /// earn −100 a year). Null in tests that build the system bare: then any that can be founded will do.</summary>
    public VentureSystem? Ventures { get; init; }

    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }

    /// <summary>The rank in the navy at which a command has been earned: Admiral.</summary>
    public const int CommandEarnedRank = 5;
    /// <summary>What someone wants, where they have outgrown it (docs/AMBITIONS.md, "Outgrown"): one who has risen to Admiral or above has
    /// earned their command, and wants now a fleet of their own to command; one of another house who commands a fleet has the command they
    /// wanted, and wants now to outshine every rival. The people of the player's house who command a fleet, at any rank, are left to
    /// <see cref="Tick"/>, where having what they wanted is a story of its own. Called as each year opens, so no profile or report shows a
    /// Fleet Admiral who still wants to earn a command. RNG-free.</summary>
    public static void Outgrow(World w, CareerCatalog careers)
    {
        string mine = w.Protagonist?.HouseId ?? "";
        foreach (var c in w.LivingCharacters().OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (c.Ambition != "earn_a_command") continue;
            bool commands = w.Fleets.Values.Any(f => f.AdmiralId == c.Id);
            bool earned = c.CareerTrack == "military" && c.CareerRank >= Math.Min(CommandEarnedRank, careers.MaxRank("military") ?? CommandEarnedRank);
            // one of the player's house who commands already has what was wanted, whatever the rank: Tick tells it, and the next want
            // is never the same command again (veteran W9: "Had what he had wanted: a command of his own", then "Wants: To command a fleet")
            if (commands && c.HouseId == mine && c.Id != w.ProtagonistId) continue;
            if (commands && c.HouseId != mine) c.Ambition = "outshine_all_rivals";
            else if (earned) c.Ambition = "command_a_fleet";
            else continue;
            if (c.Id == w.ProtagonistId)
                w.Tell("good", commands ? "You have earned your command by your rank, and you hold one. What you want now is to keep a fleet of your own." : "You have earned your command by your rank. What you want now is a fleet of your own to command.", "you");
            else if (c.HouseId == mine) c.Pursuit = new Pursuit { Goal = c.Ambition, Since = w.Turn, Note = $"Has earned a command by rank, and wants a fleet of {Pronoun.His(c)} own." };
        }
    }

    private static void Regard(World w, Character? from, Character? to, int delta, int floor = -100)
    {
        if (from == null || to == null || from.Id == to.Id) return;
        var r = w.Relationship(from.Id, to.Id); if (delta < 0 && r.Disposition <= floor) return;
        RegardBook.Move(w, from.Id, to.Id, delta, RegardBook.Ambition);
    }

    /// <summary>What a goal is, said of someone whose sex is not known ("a command of their own").</summary>
    public static string Wants(string goal) => Wants(goal, "their");
    /// <summary>What a goal is, said of this person ("a command of his own").</summary>
    public static string Wants(string goal, Character c) => Wants(goal, Pronoun.His(c));
    private static string Wants(string goal, string his) => goal switch
    {
        "command_a_fleet" or "earn_a_command" => $"a command of {his} own",
        "amass_a_fortune" => $"a fortune of {his} own",
        "restore_house_fortunes" => "to see the house rich again",
        "master_the_senate" => $"to rise in {his} service and be heard",
        "outshine_all_rivals" => "to be the ablest of the house",
        "seize_the_throne" => "the seat of the house",
        "win_a_great_love" => "a great love",
        // the later ambitions, a head's once the first is won (round 2, B-21; Presentation.OwnAim.Offered)
        "hold_the_consulship" => "the consulship",
        "make_the_house_first" => "the house raised to the first rank below the throne",
        "an_act_that_stands" => $"an Act of {his} own that stands ten years",
        "win_a_battle_in_command" => "a battle won in command",
        "command_the_reach" => "the command of the Reach's fleet",
        "hold_three_worlds" => "three worlds for the house",
        "double_the_fortune" => $"a fortune of {his} own twice over",
        "raise_an_heir" => $"an heir of {his} blood grown",
        "hold_six_worlds" => "six worlds for the house",
        "win_a_war" => "a war won",
        _ => "nothing in particular"
    };
    /// <summary>One of the player's house who wanted to see the house rich again, when it is (its treasury at <see cref="RestoredAt"/> or
    /// more, where they stop giving to it), wants now a fortune of their own, as one raised to the counting-house in a house that is not
    /// poor does (<see cref="DynastySystem.RaisedToWant"/>): no Household line says "wants to see the house rich again" beside "1st, richest
    /// of 30" (the QA review of the House window; docs/AMBITIONS.md, "Outgrown"). Called as each year opens, after <see cref="Outgrow"/>.
    /// The head's own aim is reckoned apart (Presentation.OwnAim). RNG-free.</summary>
    public static void RichAgain(World w)
    {
        var p = w.Protagonist; if (p == null || w.House(p.HouseId) is not { } house || house.Treasury.Credits < RestoredAt && w.Houses.Values.Any(h => h.Id != house.Id && h.Wealth > house.Wealth)) return;   // or it is the richest of them all, whatever lies in the treasury
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != p.Id && c.Ambition == "restore_house_fortunes" && c.Pursuit is not { Fulfilled: true }).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            c.Ambition = "amass_a_fortune";
            c.Pursuit = new Pursuit { Goal = c.Ambition, Since = w.Turn, Note = $"Has seen the house rich again, and wants now a fortune of {Pronoun.His(c)} own." };
        }
    }
    /// <summary>What a person amounts to, for comparing two of the house: what they know and how far they have risen.</summary>
    public static int Standing(Character c) => c.Skills.Values.Sum() + c.CareerRank * 3;

    /// <summary>The ladder "rise in your service and be heard" is scored along (persona playtest, round 1, C-16: "my life's goal ended at
    /// the first rung"): quaestor, aedile, praetor, consul, Speaker of the Senate or First Citizen, and the leadership of one's bench once
    /// one has been consul or Speaker, which is the ambition had (persona round 5: "Master the Senate" was won in the third year, by
    /// leading a bench and nothing else; docs/ALIVE_PLAN.md, item 2). Before the first rung, rank in one's service and oratory bring it to
    /// <see cref="SenateUnheard"/> at most.</summary>
    public static readonly (int at, string rung)[] SenateLadder =
        { (15, "quaestor"), (30, "aedile"), (50, "praetor"), (75, "consul"), (90, "Speaker of the Senate, or First Citizen"), (100, Mastered) };
    /// <summary>The top rung of <see cref="SenateLadder"/>.</summary>
    public const string Mastered = "leader of your bench, once consul or Speaker";
    public const int SenateUnheard = 10;
    /// <summary>The highest rung of <see cref="SenateLadder"/> a person has reached, its score, and the next rung ("" at the top): a
    /// rung held once counts for good; the Speaker's chair and the consulship held now or before; First Citizen as the head of a house
    /// of that rank; the leadership as the head of the house that leads a bench, once consul or Speaker.</summary>
    public static (int score, string reached, string next) SenateRise(World w, Character c)
    {
        if (w.IsImperium) return ImperialCourt.Rise(w, c);   // under a throne the aim is the court's ladder (the persona playtest, round 2, F-02)
        var house = w.House(c.HouseId); bool head = house != null && Economy.HeadOf(w, house)?.Id == c.Id;
        bool Held(string officeId) => c.Flags.Contains("office:" + officeId) || c.Flags.Contains(HeldPrefix + officeId) || w.Offices.Any(o => o.CharacterId == c.Id && o.OfficeId == officeId);
        bool consul = w.Offices.Any(o => o.CharacterId == c.Id && o.OfficeId.StartsWith("consul", StringComparison.Ordinal)) || c.Flags.Any(f => f.StartsWith(HeldPrefix + "consul", StringComparison.Ordinal));
        int rung = head && FactionSystem.Of(w, c.HouseId) is { } f && f.LeaderHouseId == c.HouseId && (consul || Held("speaker")) ? 5
            : Held("speaker") || head && house != null && Progression.Title.RankOf(house.Title) >= FirstCitizenRank ? 4
            : consul ? 3 : c.Cursus.Contains(LadderSystem.Praetor) ? 2 : c.Cursus.Contains(LadderSystem.Aedile) ? 1 : c.Cursus.Contains(LadderSystem.Quaestor) ? 0 : -1;
        if (rung < 0) return (Math.Min(SenateUnheard, c.CareerRank * 2 + c.Skill("oratory")), "", SenateLadder[0].rung);
        return (SenateLadder[rung].at, SenateLadder[rung].rung, rung + 1 < SenateLadder.Length ? SenateLadder[rung + 1].rung : "");
    }
    /// <summary>An ambition's name as the age has it: "Master the Senate" is "Rise at Court" under a throne, where the Senate advises and the
    /// court rises (the persona playtest, round 2, F-02).</summary>
    public static string NameIn(World w, string id, string name) => w.IsImperium && id == "master_the_senate" ? "Rise at Court" : name;
    /// <summary>An ambition's name by its id, as the age has it, for every window that names one, so the You window and the Office never
    /// name two ambitions for one (persona round 3, paradox 30: "Rise at court" on the one, "Master the Senate" on the other).</summary>
    public static string NameOf(World w, ContentDatabase content, string id) =>
        content.Traits.AmbitionOf(id) is { } a ? NameIn(w, a.Id, a.Name) : id.Replace('_', ' ');
    /// <summary>A lasting mark that a person once held an office of the Reach (OfficeSystem.Grant), kept when the office is gone.</summary>
    public const string HeldPrefix = "held:";
    public const int FirstCitizenRank = 5;
    public static List<Character> Members(World w, House house) =>
        w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != w.ProtagonistId && c.Age >= Adult && !c.Flags.Contains(DynastySystem.HiddenFlag)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
    /// <summary>The grown of the house who want something and have not yet set out after it. An ambition is taken up at the year's end
    /// (<see cref="Tick"/>), so in a house's first year the Household gives each one's want while no pursuit stands yet; the Ambitions
    /// list them too (round 4, the veteran: "nobody grown of the house has set their mind on anything" beside the Household's wants).</summary>
    public static List<Character> Waiting(World w, House house) => Members(w, house).Where(c => c.Pursuit == null && c.Ambition.Length > 0).ToList();
    /// <summary>When one who wants something sets out after it.</summary>
    public static string WaitingSays(World w, Character c) => w.FamilyAutonomy <= 0 ? $"{Pronoun.HeCap(c)} {Pronoun.Verb(c, "wait", "waits")} to be told: yours is a deferential family."
        : $"{Pronoun.HeCap(c)} {Pronoun.Verb(c, "set", "sets")} out after it at the year's end.";
    /// <summary>What one of the house wants, as the Household says it now: one who wants a command and holds one is said to hold it, and
    /// how long until it counts as their own (round 4, the veteran: Corvin, given the house's fleet, still "wants a command of his own").</summary>
    public static string WantsNow(World w, Character c, string goal)
    {
        if (goal is "command_a_fleet" or "earn_a_command" && w.House(c.HouseId) is { } house && Held(w, c, house) is { } held)
        {
            int progress = c.Pursuit is { } u && u.Goal == goal ? u.Progress : 0;
            if (w.FamilyAutonomy <= 0) return $"{Pronoun.Verb(c, "command", "commands")} {held.Name}";   // a deferential family goes after nothing of its own
            return $"{Pronoun.Verb(c, "command", "commands")} {held.Name}, and {Pronoun.Verb(c, "count", "counts")} it {Pronoun.His(c)} own after {Counted.MoreYears(Math.Max(1, (100 - progress + HeldYearly - 1) / HeldYearly))} in it";
        }
        return "wants " + Wants(goal, c);
    }
    /// <summary>What one of the house asks of its head, as a clause after their name: "asks you to speak for her promotion"; for the
    /// chronicle (<paramref name="chronicle"/>), with the head by name, as the record is written in the third person (round 3).</summary>
    public static string RequestSays(World w, Character c, bool chronicle = false)
    {
        var u = c.Pursuit; if (u == null || u.Request.Length == 0) return "";
        string head = chronicle && w.Protagonist is { } p ? p.Name : "you", heads = chronicle && w.Protagonist is { } q ? q.Name + "'s" : "your";
        string says = u.Request switch
        {
            Command => $"asks for the command of {(w.Fleets.TryGetValue(u.RequestArg, out var f) ? Counted.Mid(f.Name) : "a fleet")}",
            Stake => $"asks the house to stake {Pronoun.Him(c)} {(int.TryParse(u.RequestArg, out int staked) ? Money.Credits(staked) : u.RequestArg + " credits")} to found a venture",
            Word => $"asks {head} to speak for {Pronoun.His(c)} promotion" + (WordTo(u.RequestArg) is { } to ? " to " + to.name : ""),
            Heir => $"asks to be named {heads} heir",
            Season => $"asks {head} to keep a season at home with {Pronoun.Him(c)}, away from the Senate",
            Love => w.Char(u.RequestArg) is { } t ? $"asks {head} for leave to court {t.Name} of {w.House(t.HouseId)?.Name ?? "another house"}" : "asks for leave to court someone of another house",
            _ => ""
        };
        return chronicle && says.StartsWith("asks ", StringComparison.Ordinal) ? "asked " + says[5..] : says;   // the record is told in the past
    }
    /// <summary>The step a request for the head's word asks for, kept with it ("3:Captain"): its rank and its name; null for one asked before it
    /// was kept (dynast R4: the same words in year 8 as in year 4, though the step of year 4 had been won).</summary>
    public static (int rank, string name)? WordTo(string arg)
    {
        int at = arg.IndexOf(':'); return at > 0 && int.TryParse(arg[..at], out int rank) && arg.Length > at + 1 ? (rank, arg[(at + 1)..]) : null;
    }
    /// <summary>The step a word was asked for has been won since: there is nothing left to ask (the fan's round: "asks you to speak for his
    /// promotion to Lieutenant. He has been a Lieutenant for two years").</summary>
    public static bool WonSince(Character c, Pursuit u) => u.Request == Word && WordTo(u.RequestArg) is { } step && c.CareerRank >= step.rank;
    public static string GrantCosts(World w, Character c) => c.Pursuit?.Request switch
    {
        // the one who commands it now thinks the worse of the head for it; with nobody in command, it costs nothing (docs/PERSONA_PLAYTEST.md, A2)
        Command => w.Fleets.TryGetValue(c.Pursuit.RequestArg, out var asked) && w.Char(asked.AdmiralId) is { } now && now.Id != c.Id
            ? now.Id == w.ProtagonistId ? "your own command of it" : $"the regard of {now.Name}, who has the command now"
            : "nothing",
        Stake => $"{(int.TryParse(c.Pursuit.RequestArg, out int staked) ? Money.Credits(staked) : c.Pursuit.RequestArg + " credits")} from the treasury",
        Word => $"{WordInfluence} influence",
        Heir => PassedOverBy(w, w.Protagonist, c) is { } loser ? $"the house's standing, a little, and the regard of {loser.Name}, who would have had it" : "the house's standing, a little, if someone stood before " + Pronoun.Him(c),
        Love => "nothing now; the match, if it comes, is " + Pronoun.His(c) + " own choice and not the house's",
        Season => $"{SeasonInfluence} influence: a season away from the Senate",
        _ => ""
    };

    /// <summary>The venture a stake asked for would found if it were granted now, or null: the same choice <see cref="Found"/> makes.</summary>
    public BusinessDef? StakeFounds(World w, Character c, CommandContext ctx) => StakeOpening(w, c, ctx)?.def;
    /// <summary>The venture a stake would found and the system it would stand in, as <see cref="StakeFounds"/> chooses it: what the request
    /// shows the yield and payback of (the persona playtest, round 2, M-02: "the requests show the cost and never the venture's yield").</summary>
    public (BusinessDef def, string systemId)? StakeOpening(World w, Character c, CommandContext ctx) =>
        c.Pursuit is { Request: Stake } u && w.House(c.HouseId) is { } house && int.TryParse(u.RequestArg, out int budget) && Opening(w, house, c, ctx, budget) is { } o ? (o.def, o.systemId) : null;
    /// <summary>What founding the staked venture takes from the house besides the credits staked: its manpower, materials and the rest
    /// (a Convoy Guard's 6 manpower). Empty where it takes nothing more, or nothing would be founded.</summary>
    public Resources StakeAlsoTakes(World w, Character c, CommandContext ctx)
    {
        var more = new Resources(); if (StakeFounds(w, c, ctx) is not { } def) return more;
        foreach (var r in Resource.All) if (r != Resource.Credits && def.Cost.Get(r) > 0) more.Set(r, def.Cost.Get(r));
        return more;
    }
    /// <summary><see cref="GrantCosts(World, Character)"/> with all that granting a stake takes: the credits, and what the venture it founds
    /// costs besides (docs/PERSONA_PLAYTEST.md B10: a stake of 1,000 also took 6 manpower the answer did not show).</summary>
    public string GrantCosts(World w, Character c, CommandContext ctx)
    {
        string said = GrantCosts(w, c);
        if (c.Pursuit?.Request != Stake || StakeFounds(w, c, ctx) is not { } def) return said;
        // a venture built over years is paid a share a year, the first at once: said, so the year's books agree with the stake
        // (persona round 3, politics 28: "your stake of 2,000 credits" when the treasury paid 1,000 that year)
        if (def.BuildTurns > 1) said += $", {StakeShares(def)}";
        var more = StakeAlsoTakes(w, c, ctx); if (more.IsEmpty()) return said;
        string goods = string.Join(" and ", Resource.All.Where(r => more.Get(r) > 0).Select(r => $"{more.Get(r)} {Resource.Label(r)}"));
        return $"{said}, and {goods} for the {def.Name} it founds";
    }
    /// <summary>How a stake for a venture built over years is paid: "paid a share a year over the 2 years it takes to build (1,000 credits
    /// now)", the first share in brackets, so the list of what granting takes does not read it as a cost of its own (the Circling Heir run).</summary>
    public static string StakeShares(BusinessDef def) =>
        $"paid a share a year over the {Counted.Years(def.BuildTurns)} it takes to build ({Money.Credits(ProjectSystem.Schedule(def.Cost, def.BuildTurns)[0].Credits)} now)";

    // ---------------- what the head can do ----------------

    public string? AnswerRefusal(World w, Character? head, Character? who, bool grant, ActionPools? pools)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId || who.Pursuit is not { Request.Length: > 0 } u) return who != null ? $"{Pronoun.He(who)} {Pronoun.Verb(who, "have", "has")} asked for nothing" : "they have asked for nothing";
        if (!grant) return null;
        var house = w.House(head.HouseId)!;
        string Short(int asks) => $"it takes {asks} influence, and you have {pools?.Influence ?? 0} left this year";
        return u.Request switch
        {
            Command => ChargeSystem.NoCommandSays(w, who) ?? (CaesarSystem.Barred(w, who) ? $"the Senate had {who.Name} lay a command down" : null)   // an exile, or one a court or the Senate barred (docs/LADDER.md)
                ?? (w.Fleets.TryGetValue(u.RequestArg, out var f) && f.OwnerId == house.Id ? null : "the fleet is gone"),
            Stake => house.Treasury.Credits >= int.Parse(u.RequestArg) ? null : "the treasury does not hold it",
            Word => (pools?.Influence ?? 0) >= WordInfluence ? (who.CareerRank < (_careers.ById(who.CareerTrack)?.MaxRank ?? 0) ? null : $"{Pronoun.He(who)} {Pronoun.Is(who)} at the top of {Pronoun.His(who)} service") : Short(WordInfluence),
            Heir => NameHeirRefusal(w, head, who),   // one struck from the line asks, and cannot be granted it (docs/HOUSEHOLD.md)
            Love => CourtshipSystem.BeginRefusal(w, head, who, w.Char(u.RequestArg)),
            Season => w.MarriageOf(who.Id) is not { } sm || !sm.Has(head.Id) ? "you are not wed to " + Pronoun.Him(who) : (pools?.Influence ?? 0) >= SeasonInfluence ? null : Short(SeasonInfluence),
            _ => null
        };
    }

    /// <summary>Grant or refuse what one of the house has asked for.</summary>
    public void Answer(World w, Character head, Character who, bool grant, CommandExecutor executor, CommandContext ctx, bool said = false)
    {
        var u = who.Pursuit!; var house = w.House(head.HouseId)!; string asked = u.Request, arg = u.RequestArg; who.Flags.Remove(AskingChar);
        if (!grant)
        {
            if (!said) w.Log(NoSaid(w, head, who, asked, arg, house));   // said before the request is cleared: it names what was asked
            u.Request = ""; u.RequestArg = ""; u.Refused++; Regard(w, who, head, asked == Heir ? -15 : -8); Mark(w, RefusedFlag);
            return;
        }
        switch (asked)
        {
            case Command:
                var fleet = w.Fleets[u.RequestArg]; var old = w.Char(fleet.AdmiralId);
                if (old?.Id == who.Id) { Given(who, fleet); return; }   // given it another way since it was asked: nothing to grant (C16)
                // a command by service is laid down first, on either side, so its owner is told and the record kept (docs/MILITARY.md, "A command by service")
                if (ServiceSystem.Of(w, fleet) is { } displaced && displaced.CommanderId != who.Id) ServiceSystem.End(w, displaced, $"relieved by {head.Name}, who gave the command to {who.Name}");
                ServiceSystem.Leave(w, who, $"{who.Name} was given the command of {fleet.Name}, of {house.Name}");
                foreach (var other in w.Fleets.Values.Where(x => x.AdmiralId == who.Id)) other.AdmiralId = "";
                fleet.AdmiralId = who.Id; if (old != null && old.Id != head.Id) Regard(w, old, head, -10);
                // the one relieved is said as relieved, and the head who gives up a command of their own is not "over" themselves
                w.Log(old == null ? $"{head.Name} gave {who.Name} the command of {Counted.Mid(fleet.Name)}, which had wanted a commander."
                    : old.Id == head.Id ? $"{head.Name} gave up the command of {Counted.Mid(fleet.Name)} to {who.Name}."
                    : $"{head.Name} gave {who.Name} the command of {Counted.Mid(fleet.Name)}, over {old.Name}. {First(old)} came ashore, and took it badly."); break;
            case Stake:
                int sum = int.Parse(u.RequestArg);
                if (!Found(w, house, who, executor, ctx, fromPurse: false)) { w.Log($"{who.Name} could find nothing worth founding with the stake; it stayed in the treasury."); u.Request = ""; u.RequestArg = ""; return; }
                _ = sum; break;
            case Word:
                ctx.PoolsOf(head.Id).Spend(new Dictionary<string, int> { [Pool.Influence] = WordInfluence });
                who.CareerRank = Math.Min(who.CareerRank + 1, _careers.ById(who.CareerTrack)?.MaxRank ?? who.CareerRank + 1);
                w.Log(_careers.RankName(who.CareerTrack, who.CareerRank, w.Era) is { Length: > 0 } made ? $"{who.Name} was made {made} on {head.Name}'s word."
                    : $"{head.Name} spoke for {who.Name}, and {First(who)} was promoted."); break;
            case Heir:
                NameHeir(w, head, who); break;
            case Season:
                ctx.PoolsOf(head.Id).Spend(new Dictionary<string, int> { [Pool.Influence] = SeasonInfluence });
                if (w.MarriageOf(who.Id) is { } season) season.Warmth = Math.Min(100, season.Warmth + SeasonWarmth);
                Presentation.Evenings.Season(w);   // and one evening of it, as a scene
                w.Log($"{head.Name} kept a season at home with {who.Name}, away from the Senate. It did the marriage good."); break;
            case Love:
                // the suit is their own, begun with the head's leave: the one they love is warmer to it for that (docs/ALIVE_PLAN.md, item 1)
                // said as leave given, not as a suit begun "of their own accord" (the head has just given it)
                if (w.Char(u.RequestArg) is { } beloved) CourtshipSystem.Begin(w, who, beloved, favourBonus: LoveLeave, own: true,
                    said: $"{head.Name} gave {who.Name} leave to court {beloved.Name}{(w.House(beloved.HouseId) is { } bh ? " of " + bh.Name : "")}. {First(who)} lost no time.");
                break;
        }
        u.Request = ""; u.RequestArg = ""; u.Helped++; Regard(w, who, head, GrantRegard);
    }

    /// <summary>Whom the head could name heir, for the screen: with nobody named, the one the law gives first (naming them confirms the
    /// line, costs nothing, and holds whatever the law or the births to come would say; docs/QOL_PLAYTEST.md, bug B3); then the grown of
    /// the house, eldest first, other than the one named, each with why naming them would be refused, or null. One struck from the line is
    /// listed with the reason, so that the screen says why and does not offer what cannot be done.</summary>
    public static List<(Character Who, string? No)> HeirChoices(World w, Character head, int take = 6)
    {
        var house = w.House(head.HouseId); if (house == null) return new();
        var named = house.NamedHeirId.Length > 0 ? w.Char(house.NamedHeirId) : null; var heir = named == null ? DynastySystem.FindHeir(w, head) : null;
        var lawful = heir != null ? new[] { (heir, NameHeirRefusal(w, head, heir)) } : Array.Empty<(Character, string?)>();
        // in the order of the line, the head's own children first at any age, then the grown of the rest (dynast C3: "Name instead" offered
        // the aunt, the husband taken in and the sworn man, and never the head's own daughter, who was a child)
        var line = DynastySystem.Line(w, head);
        return lawful.Concat(line.Where(c => c.Id != named?.Id && c.Id != heir?.Id && (c.Age >= DynastySystem.AgeOfMajority || DynastySystem.IsChildOf(c, head)))
            .OrderByDescending(c => DynastySystem.IsChildOf(c, head)).ThenBy(c => line.IndexOf(c)).Take(take).Select(c => (c, NameHeirRefusal(w, head, c)))).ToList();
    }
    /// <summary>Whether naming this one would confirm the heir the law gives already (and so cost nothing), with nobody named.</summary>
    public static bool IsLawfulHeir(World w, Character head, Character who) =>
        w.House(head.HouseId) is { NamedHeirId.Length: 0 } && DynastySystem.FindHeir(w, head)?.Id == who.Id;

    public static string? NameHeirRefusal(World w, Character? head, Character? who)
    {
        if (head?.Alive != true || w.House(head.HouseId) is not { } house) return "no house";
        if (who == null) return house.NamedHeirId.Length > 0 ? null : "nobody is named";
        if (!who.Alive || who.HouseId != house.Id || who.Id == head.Id) return "not someone of your house";
        if (DisownSystem.IsStruck(who)) return $"{who.Name} is struck from the line: restore {Pronoun.Him(who)} to it first";
        return house.NamedHeirId == who.Id ? "already named" : null;
    }

    /// <summary>Name someone of the house to succeed you, ahead of whoever the law would give; or (null) name nobody and let the
    /// law decide. Passing over the law's heir costs the house a little standing and that person's regard.</summary>
    /// <summary>What one granted a request thinks the better of the head; what the lawful heir passed over thinks the worse.</summary>
    public const int GrantRegard = 12, PassedOverRegard = 20;
    /// <summary>Who would lose by naming <paramref name="who"/> heir: the one who stands first now, named or by the law, or null.</summary>
    public static Character? PassedOverBy(World w, Character? head, Character who)
    {
        if (head == null || w.House(head.HouseId) is null) return null;
        var first = DynastySystem.FindHeir(w, head); return first != null && first.Id != who.Id ? first : null;
    }
    /// <summary>As the year's reports are drawn: a named heir who has died since is named no longer, and the news of naming them goes with
    /// them, so The Heir Is Named is not read out for an heir already buried (the Old Lion playthrough of 2026-12-17: Bastien was named in
    /// year III, died of a fever that winter, and the advocate's wax was "still warm" in year IV). RNG-free.</summary>
    public static void HeirGone(World w)
    {
        if (w.Protagonist is not { } p || w.House(p.HouseId) is not { } house) return;
        if (house.NamedHeirId.Length > 0 && (w.Char(house.NamedHeirId) is not { Alive: true } nh || nh.HouseId != house.Id || nh.Id == p.Id)) house.NamedHeirId = "";
        if (house.NamedHeirId.Length == 0 && w.WorldFlags.Remove(HeirNamedFlag)) w.WorldCounters.Remove("mark:" + HeirNamedFlag);
    }
    /// <summary>As the year's reports are drawn: leave to court someone asked for, where the match is barred since (the one they love has wed
    /// another, or a war or blood stands between the houses), is asked no longer, and the chronicle says why (the Old Lion playthrough of
    /// 2026-12-17: Helene asked leave to court Marcus Graves, he married in the meantime, and the card's "Grant it" stood locked as "already
    /// wed"). RNG-free.</summary>
    public static void LoveGone(World w)
    {
        if (w.Protagonist is not { } p) return;
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == p.HouseId && c.Pursuit is { Request: Love }).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            var u = c.Pursuit!; var t = w.Char(u.RequestArg);
            if (t != null && CourtshipSystem.Bar(w, c, t) == null) continue;
            u.Request = ""; u.RequestArg = ""; c.Flags.Remove(AskingChar);
            if (t is not { Alive: true }) w.Log($"{c.Name} no longer asked leave to court {t?.Name ?? "anyone"}: {(t != null ? $"{Pronoun.He(t)} was dead" : "there was nobody to court")}.");
            else if (DynastySystem.Spouse(w, t) is { } wed && wed.Id != c.Id) w.Log($"{c.Name} no longer asked leave to court {t.Name}, who had married {wed.Name}.");
            else w.Log($"{c.Name} no longer asked leave to court {t.Name}: {CourtshipSystem.Bar(w, c, t)}.");
        }
    }
    public static void NameHeir(World w, Character head, Character? who)
    {
        var house = w.House(head.HouseId)!;
        if (who == null) { house.NamedHeirId = ""; w.Log($"{head.Name} named no heir: the succession of {house.Name} was by its law."); return; }
        house.NamedHeirId = ""; var lawful = DynastySystem.FindHeir(w, head);
        house.NamedHeirId = who.Id;
        // the report The Heir Is Named is of an heir named over the law's: confirming the law's own heir is no such news (docs/PERSONA_PLAYTEST.md, D5)
        if (lawful == null || lawful.Id != who.Id) Mark(w, HeirNamedFlag);
        if (lawful != null && lawful.Id != who.Id) { LegitimacyBook.Move(w, house, -2, LegitimacyBook.Family, "An heir named over the lawful one"); Regard(w, lawful, head, -PassedOverRegard); Regard(w, lawful, who, -PassedOverRegard); }
        w.Log($"{head.Name} named {who.Name} heir to {house.Name}{(lawful != null && lawful.Id != who.Id ? $", over {lawful.Name}" : lawful?.Id == who.Id ? ", as the law would have it, and settled the line" : "")}.");
    }

    // ---------------- more than yes or no (docs/PLAYTHROUGH.md, Medium, Family, F36 and F88) ----------------

    /// <summary>What "not yet" costs with the one who asked.</summary>
    // ---------------- a standing answer (docs/QOL_PLAYTEST.md, item 16) ----------------
    // "The same request comes back year after year": a no can be said for ten years, or for good, and the game keeps it. Until then
    // the one told asks for nothing. A no for good costs a little more of their regard than a plain no.
    public const int HushYears = 10, NeverRegard = 4;
    public static string HushKey(string personId) => "kin_hushed:" + personId;
    /// <summary>The year until which one of the house asks for nothing (int.MaxValue: never again), or 0 when they may ask.</summary>
    public static int HushedUntil(World w, Character c) => w.WorldCounters.TryGetValue(HushKey(c.Id), out int until) && w.Turn < until ? until : 0;
    /// <summary>The standing answer in a line, for the panel: "told not to ask before year 31", "told never to ask again"; null when none.</summary>
    public static string? HushSays(World w, Character c) => HushedUntil(w, c) switch { 0 => null, int.MaxValue => "told never to ask again", int y => $"told not to ask before year {y}" };
    /// <summary>Say no, and that the answer stands: for <paramref name="years"/> years, or for good when it is 0.</summary>
    public void RefuseFor(World w, Character head, Character who, int years, CommandExecutor executor, CommandContext ctx)
    {
        string on = who.Pursuit is { Request.Length: > 0 } u ? " on " + AskedFor(w, who, u.Request, u.RequestArg) : "";
        Answer(w, head, who, false, executor, ctx, said: true);   // the no is said once, with how long it stands (not "told Dorn no" and then again)
        w.WorldCounters[HushKey(who.Id)] = years > 0 ? w.Turn + years : int.MaxValue;
        if (years <= 0) Regard(w, who, head, -NeverRegard);
        w.Log(years > 0 ? $"{head.Name} told {who.Name} no{on}, and to ask for nothing more for {Counted.Years(years)}. {First(who)} said that {Pronoun.He(who)} understood."
            : $"{head.Name} told {who.Name} no{on}, and never to ask for anything again. {First(who)} took it without a word.");
    }

    // ---------------- the no and the not-yet, said for what they were (the owner's playtest of 2026-12-17: "Kessa Vane told Dorn no.") ----------------

    /// <summary>What one of the house asked for, for the chronicle: "the command of The Lion's Fleet", "a stake of 1,200 credits",
    /// "the succession".</summary>
    public static string AskedFor(World w, Character who, string request, string arg) => request switch
    {
        Command => "the command of " + (w.Fleets.TryGetValue(arg, out var f) ? Counted.Mid(f.Name) : "a fleet"),
        Stake => "a stake of " + (int.TryParse(arg, out int s) ? Money.Credits(s) : arg + " credits"),
        Word => $"a word for {Pronoun.His(who)} promotion" + (WordTo(arg) is { } to ? " to " + to.name : ""),
        Heir => "the succession",
        Season => "a season at home",
        Love => w.Char(arg) is { } t ? "leave to court " + t.Name : "leave to court",
        _ => "what " + Pronoun.He(who) + " had asked",
    };
    private static string First(Character c) => c.Name.Split(' ')[0];
    private static uint Telling(string s) { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; }

    /// <summary>A plain no, for the chronicle: what was refused, and how it was taken, in one of two tellings for some.</summary>
    private string NoSaid(World w, Character head, Character who, string asked, string arg, House house)
    {
        bool two = Telling(who.Id + ":no:" + w.Turn) % 2 == 0; string first = First(who), his = Pronoun.His(who);
        switch (asked)
        {
            case Command:
                string n = w.Fleets.TryGetValue(arg, out var f) ? Counted.Mid(f.Name) : "the fleet";
                return two ? $"{head.Name} would not give {who.Name} the command of {n}. {first} went back to {his} duties, and did not raise it again that year."
                    : $"{head.Name} kept the command of {n} where it was, and told {who.Name} so plainly. {first} took it without a word, which was worse.";
            case Stake:
                string sum = int.TryParse(arg, out int s) ? Money.Credits(s) : "the stake";
                return two ? $"{head.Name} would not stake {who.Name} to found a venture, and the {sum} stayed in the treasury. {first} put the figures away, and kept them."
                    : $"{head.Name} read {who.Name}'s sums, and would not put {sum} of the house's money to them. {first} took the papers back without a word.";
            case Word:
                string now = _careers.RankName(who.CareerTrack, who.CareerRank, w.Era) ?? "";
                return two && now.Length > 0 ? $"{head.Name} would not speak for {who.Name}'s promotion. {first} stayed {Counted.A(now)}, and knew whose silence it was."
                    : $"{head.Name} would not put {Pronoun.His(head)} name to a letter for {who.Name}. {first} heard it out, and went back to the work.";
            case Heir:
                var lawful = DynastySystem.FindHeir(w, head);
                return lawful?.Id == who.Id ? $"{head.Name} would not set {Pronoun.His(head)} hand to {who.Name}'s place in the line. {first} stood first by the law all the same, and knew it was not by choice."
                    : lawful != null ? $"{head.Name} would not name {who.Name} heir to {house.Name} over {lawful.Name}. {first} left the room without a word."
                    : $"{head.Name} would not name {who.Name} heir to {house.Name}. {first} left the room without a word.";
            case Love:
                string tn = w.Char(arg) is { } t ? t.Name + (w.House(t.HouseId) is { } th ? " of " + th.Name : "") : "the one " + Pronoun.He(who) + " loved";
                return $"{head.Name} refused {who.Name} leave to court {tn}. {first} did not argue, and did not forget it.";
            case Season:
                return $"{head.Name} would not keep a season at home with {who.Name}. The work came first that year, and {first} said no more about it.";
            default:
                return $"{head.Name} told {who.Name} no.";
        }
    }
    /// <summary>Lift a standing no: they may ask again when they next would.</summary>
    public static string? HearRefusal(World w, Character? head, Character? who) =>
        head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId ? "not one of the house" : HushedUntil(w, who) == 0 ? $"{Pronoun.He(who)} {Pronoun.Is(who)} free to ask already" : null;
    public static void Hear(World w, Character head, Character who) { w.WorldCounters.Remove(HushKey(who.Id)); w.Log($"{head.Name} let {who.Name} ask again."); }

    public const int DeferRegard = 2;
    public static string? DeferRefusal(World w, Character? head, Character? who)
    {
        if (head?.Alive != true || who?.Alive != true || who.HouseId != head.HouseId || who.Pursuit is not { Request.Length: > 0 } u) return who != null ? $"{Pronoun.He(who)} {Pronoun.Verb(who, "have", "has")} asked for nothing" : "they have asked for nothing";
        return u.Deferred ? "you have said not yet once: it is yes or no now" : null;
    }
    /// <summary>Not yet: the request stands and the wait for an answer begins again. It can be said once.</summary>
    public static void Defer(World w, Character head, Character who)
    {
        var u = who.Pursuit!; u.Deferred = true; u.RequestSince = w.Turn; Regard(w, who, head, -DeferRegard);
        w.Log($"{head.Name} told {who.Name} not yet, on {AskedFor(w, who, u.Request, u.RequestArg)}, and the request stood. {First(who)} would want a yes or a no the next time.");
    }
    /// <summary>How much nearer each year in command brings one who wants a command: three years of holding it, and it is theirs.</summary>
    public const int HeldYearly = 34;
    /// <summary>The command one of the house holds, of a fleet of the house or, by service, of another's (docs/MILITARY.md, "A command by service").</summary>
    private static Fleet? Held(World w, Character c, House house) =>
        w.Fleets.Values.Where(f => f.AdmiralId == c.Id && (f.OwnerId == house.Id || ServiceSystem.CommandedBy(w, f, house.Id))).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>What the head can do toward what one of the house wants, and where it is done: said for each ambition, whether
    /// or not they have asked for anything. One who already commands what they asked for is not told to find a fleet (the QA pass of the
    /// Dynasty window): what is left is to leave them in it, and how many years more it takes.</summary>
    public static string HelpSays(World w, Character c)
    {
        var u = c.Pursuit; if (u == null || u.Fulfilled) return "";
        var house = w.House(c.HouseId); string he = Pronoun.He(c), him = Pronoun.Him(c), his = Pronoun.His(c);
        return u.Goal switch
        {
            "command_a_fleet" or "earn_a_command" when house != null && Held(w, c, house) is { } held =>
                $"Only time: leave {him} in command of {held.Name}. {Pronoun.HeCap(c)} {Pronoun.Verb(c, "count", "counts")} it {his} own after {Counted.MoreYears(Math.Max(1, (100 - u.Progress + HeldYearly - 1) / HeldYearly))} in it.",
            "command_a_fleet" or "earn_a_command" => $"A fleet to command: under Military, open a fleet, press Admiral and choose {him}. A rank in the navy and skill at tactics bring {him} nearer without one.",
            "amass_a_fortune" => $"It is {his} own purse that counts: {Money.Show(c.Purse)} of the {Money.Show(FortuneAt)} {he} {Pronoun.Verb(c, "call", "calls")} a fortune. An allowance or a gift, under Purses and the will, or a venture settled on {him}.",
            "restore_house_fortunes" => $"It is reckoned by what {he} {Pronoun.Verb(c, "have", "has")} put into the house {Pronoun.Himself(c)}: {Money.Show(u.Given)} of {Money.Show(GivenAt)}. A fuller purse of {his} own lets {him} give more.",
            "master_the_senate" => $"An office, or a rise in {his} service: back {him} when {he} {Pronoun.Verb(c, "stand", "stands")} (Senate, the ladder), or speak for {his} promotion when {he} {Pronoun.Verb(c, "ask", "asks")}.",
            "outshine_all_rivals" => $"{Pronoun.HeCap(c)} {Pronoun.Verb(c, "measure", "measures")} {Pronoun.Himself(c)} against the best of the house: a tutor or a course of study (Dynasty, learning) and a higher rank close the gap.",
            "seize_the_throne" => house != null && house.NamedHeirId == c.Id ? $"{Pronoun.HeCap(c)} {Pronoun.Is(c)} your named heir." : $"Only standing to inherit satisfies it: name {him} heir, in this panel, or do not.",
            // with nobody free near their age, they have nobody to fall for, and the advice says so (dynast I7: seven years of "let him court"
            // with nobody to court)
            // one already wed is not told to go courting (the price trend, 2026-12-23: "Let her court whom she chooses", of the head's own wife)
            "win_a_great_love" when DynastySystem.Spouse(w, c) is { } wed => wed.Id == w.ProtagonistId
                ? $"It is you {he} {Pronoun.Verb(c, "want", "wants")} it from. A season kept at home with {him} warms the marriage: grant it when {he} {Pronoun.Verb(c, "ask", "asks")} for your time. At {LoveWarmth} in warmth it counts as a love match."
                : $"{Pronoun.HeCap(c)} {Pronoun.Verb(c, "are", "is")} married to {wed.Name}, and not for love. Nothing the house can order will change that; while the marriage stands {he} {Pronoun.Verb(c, "live", "lives")} with the want of it.",
            "win_a_great_love" when DynastySystem.Spouse(w, c) == null && !CourtshipSystem.Free(w, c).Any() && !w.Courtships.Any(s => s.SuitorId == c.Id || s.TargetId == c.Id) =>
                $"Nobody unwed in the Reach is near {his} age just now, so {he} {Pronoun.Verb(c, "have", "has")} nobody to court. "
                + (CourtshipSystem.GrownProspects(w, c) < CourtshipSystem.AfieldBelow ? $"A match found afield (Dynasty, Marriages) gives {him} someone to meet" : $"A match arranged for {him} (Dynasty, Marriages) is the way, though not of {his} own choosing")
                + "; or wait for those coming of age.",
            "win_a_great_love" => $"Let {him} court whom {he} {Pronoun.Verb(c, "choose", "chooses")}, and give your leave when {he} {Pronoun.Verb(c, "ask", "asks")}: Dynasty, courtship.",
            _ => ""
        };
    }

    /// <summary>How the head has answered what one of the house asked, in counted words: "you have helped once and said no twice", "you have
    /// never helped, and have said no twice". "" when nothing was ever asked. Never "helped 0 times" (the QA pass of the Dynasty window).</summary>
    public static string AnsweredSays(Pursuit u) =>
        u.Helped + u.Refused == 0 ? ""
        : u.Helped == 0 ? $"you have never helped, and have said no {Counted.Often(u.Refused)}"
        : u.Refused == 0 ? $"you have helped {Counted.Often(u.Helped)}, and never said no"
        : $"you have helped {Counted.Often(u.Helped)} and said no {Counted.Often(u.Refused)}";

    // ---------------- the head settles a quarrel (docs/PLAYTHROUGH.md, Medium, Family, F74 and F95) ----------------

    /// <summary>What the one found for thinks the better of the head, what the other thinks the worse, and what the other thinks
    /// the worse of the one found for.</summary>
    public const int SettleFor = 8, SettleAgainst = 10, SettleBetween = 6;
    public const string SettledCounter = "quarrels_settled";
    /// <summary>The quarrels of a house as they stand: two of it who want the same prize.</summary>
    public static List<(Character a, Character b, string prize)> Quarrels(World w, House house)
    {
        var list = new List<(Character, Character, string)>();
        foreach (var a in Members(w, house).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            if (a.Pursuit is not { RivalId.Length: > 0 } u || w.Char(u.RivalId) is not { Alive: true } b || b.HouseId != house.Id || b.Pursuit?.RivalId != a.Id) continue;
            if (string.CompareOrdinal(a.Id, b.Id) < 0) list.Add((a, b, u.RivalPrize));
        }
        return list;
    }
    private static (Character other, string prize)? Quarrel(World w, Character? who) =>
        who?.Pursuit is { RivalId.Length: > 0 } u && w.Char(u.RivalId) is { Alive: true } other && other.HouseId == who.HouseId ? (other, u.RivalPrize) : null;
    /// <summary>Why the head may not find for one of two who quarrel, or null. A relative's name on a ballot is their own: one who is
    /// wilful does not take it down at the head's word, and the quarrel is not settled that way.</summary>
    public string? SettleRefusal(World w, Character? head, Character? forWhom, ActionPools? pools)
    {
        var house = head != null ? w.House(head.HouseId) : null;
        if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of the house can";
        if (forWhom?.Alive != true || forWhom.HouseId != house.Id || forWhom.Id == head.Id) return "not one of your house";
        if (Quarrel(w, forWhom) is not { } q) return $"{Pronoun.He(forWhom)} {Pronoun.Verb(forWhom, "quarrel", "quarrels")} with nobody";
        if (q.prize.StartsWith("the office", StringComparison.Ordinal))
            return CourtshipSystem.Wilful(q.other) && w.FamilyAutonomy > 0 ? $"{q.other.Name} will not take {Pronoun.His(q.other)} name down at your word: it is {Pronoun.His(q.other)} name, and {Pronoun.He(q.other)} {Pronoun.Is(q.other)} not one to be told" : null;
        if (q.prize.StartsWith("the command", StringComparison.Ordinal))
            return forWhom.Pursuit is { Request: Command } ? AnswerRefusal(w, head, forWhom, true, pools) : $"{Pronoun.He(forWhom)} {Pronoun.Verb(forWhom, "have", "has")} not asked for the command";
        return NameHeirRefusal(w, head, forWhom);
    }
    /// <summary>What finding for one moves: what they think the better of the head, what the other thinks the worse of the head, and
    /// what the other thinks the worse of them. A command given is thanked as any granted request is; an heir named over the one
    /// the law would give costs what passing them over always costs.</summary>
    public (int forGain, int otherLoss, int between) SettleMoves(World w, Character head, Character forWhom)
    {
        if (Quarrel(w, forWhom) is not { } q) return (0, 0, 0);
        if (q.prize.StartsWith("the office", StringComparison.Ordinal)) return (SettleFor, SettleAgainst, SettleBetween);
        if (q.prize.StartsWith("the command", StringComparison.Ordinal)) return (12, 8, SettleBetween);
        var house = w.House(head.HouseId)!; string named = house.NamedHeirId; house.NamedHeirId = ""; var lawful = DynastySystem.FindHeir(w, head); house.NamedHeirId = named;
        return lawful?.Id == q.other.Id ? (SettleFor, 20, 20) : (SettleFor, SettleAgainst, SettleBetween);
    }
    /// <summary>What finding for them would do, said before it is done.</summary>
    public string SettleSays(World w, Character head, Character forWhom)
    {
        if (Quarrel(w, forWhom) is not { } q) return "";
        string does = q.prize.StartsWith("the office", StringComparison.Ordinal) ? $"{q.other.Name} takes {Pronoun.His(q.other)} name down and {forWhom.Name} stands alone for the house."
            : q.prize.StartsWith("the command", StringComparison.Ordinal) ? $"{forWhom.Name} is given {q.prize}, and {q.other.Name} is told no."
            : $"{forWhom.Name} is named heir to the house.";
        var m = SettleMoves(w, head, forWhom);
        return $"{does} {forWhom.Name} thinks {m.forGain} the better of you; {q.other.Name} thinks {m.otherLoss} the worse of you and {m.between} the worse of {forWhom.Name}, and quarrels over {q.prize} no longer.";
    }
    /// <summary>The head finds for one of the two: the prize is settled as far as the head can settle it, and the other is told to leave it.</summary>
    public void Settle(World w, Character head, Character forWhom, CommandExecutor executor, CommandContext ctx)
    {
        if (Quarrel(w, forWhom) is not { } q) return; var other = q.other; string prize = q.prize; var moves = SettleMoves(w, head, forWhom);
        int before = w.GetRelationship(other.Id, head.Id)?.Disposition ?? 0, mine = w.GetRelationship(forWhom.Id, head.Id)?.Disposition ?? 0, between = w.GetRelationship(other.Id, forWhom.Id)?.Disposition ?? 0;
        if (prize.StartsWith("the office", StringComparison.Ordinal)) { w.Candidacies.RemoveAll(c => c.CharacterId == other.Id); other.Flags.Remove(LadderSystem.StandingChar); }
        else if (prize.StartsWith("the command", StringComparison.Ordinal)) { Answer(w, head, forWhom, true, executor, ctx); if (other.Pursuit is { Request: Command }) Answer(w, head, other, false, executor, ctx); }
        else NameHeir(w, head, forWhom);
        // whatever the settling itself moved, the finding moves these and no more: the figures the head was shown
        RegardBook.Set(w, forWhom.Id, head.Id, Math.Clamp(mine + moves.forGain, -100, 100), RegardBook.Ambition);
        RegardBook.Set(w, other.Id, head.Id, Math.Clamp(before - moves.otherLoss, -100, 100), RegardBook.Ambition);
        RegardBook.Set(w, other.Id, forWhom.Id, Math.Clamp(between - moves.between, -100, 100), RegardBook.Ambition);
        if (other.Pursuit != null) { other.Pursuit.StoodAside = prize; other.Pursuit.RivalId = ""; other.Pursuit.RivalPrize = ""; other.Pursuit.Note = $"Told by the head to leave {prize} to {forWhom.Name}."; }
        if (forWhom.Pursuit != null) { forWhom.Pursuit.RivalId = ""; forWhom.Pursuit.RivalPrize = ""; forWhom.Pursuit.Note = $"The head found for {Pronoun.Him(forWhom)} over {prize}."; }
        forWhom.Flags.Remove(QuarrelFirst); forWhom.Flags.Remove(QuarrelSecond); other.Flags.Remove(QuarrelFirst); other.Flags.Remove(QuarrelSecond);
        w.WorldCounters[SettledCounter] = w.Counter(SettledCounter) + 1;
        w.Log($"{head.Name} settled it: {prize} was {forWhom.Name}'s to try for, and {other.Name} was told to leave it.");
    }

    // ---------------- what they do themselves ----------------

    /// <summary>The cheapest venture the house could found now, and where.</summary>
    /// <summary>The venture one of the house would found with <paramref name="budget"/>, and where: one of those that can be founded within
    /// it, a kind the house has not yet before one it has, one that earns at this year's prices before one that does not (<see cref="Ventures"/>),
    /// and among them the one this person favours (round 1, J-16: "Caden asks for 1,000
    /// credits and 6 manpower for a Free Company, exactly as Hanne did"; it was always the cheapest). RNG-free: by the person's id.</summary>
    private (BusinessDef def, string systemId, int cost)? Opening(World w, House house, Character actor, CommandContext ctx, int budget)
    {
        var systems = w.HoldingsOf(house.Id).Where(h => h.SystemId.Length > 0).Select(h => h.SystemId).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
        if (systems.Count == 0 && w.Galaxy != null) systems = w.Galaxy.Systems.Values.Where(s => s.Belt > 0).Select(s => s.Id).OrderBy(s => s, StringComparer.Ordinal).Take(6).ToList();
        var open = new List<(BusinessDef def, string sys)>();
        foreach (var def in _ventures.Defs.Where(d => !d.Lender && d.Cost.Credits > 0 && d.Cost.Credits <= budget).OrderBy(d => d.Cost.Credits).ThenBy(d => d.Id, StringComparer.Ordinal))
            foreach (var sys in systems)
            {
                int had = house.Treasury.Credits; house.Treasury.Credits = Math.Max(had, def.Cost.Credits + 1000);   // ask whether it could be founded, the money aside
                string? no = new FoundBusinessCommand(actor.Id, def.Id, sys, _ventures, _holdings, _titles).Refusal(ctx);
                house.Treasury.Credits = had;
                if (no == null) { open.Add((def, sys)); break; }
            }
        if (open.Count == 0) return null;
        var kinds = w.Businesses.Values.Where(b => b.OwnerId == house.Id).Select(b => b.Kind).ToHashSet(StringComparer.Ordinal);
        var fresh = open.Where(o => !kinds.Contains(o.def.Id)).ToList(); if (fresh.Count > 0) open = fresh;
        if (Ventures is { } vs) { var earning = open.Where(o => vs.Prospectus(w, house.Id, o.def, o.sys).perYear > 0).ToList(); if (earning.Count > 0) open = earning; var sound = open.Where(o => Sound(w, house.Id, o.def, o.sys)).ToList(); if (sound.Count > 0) open = sound; }
        ulong h = 14695981039346656037UL; foreach (var ch in actor.Id) h = (h ^ ch) * 1099511628211UL;
        var (pick, at) = open[(int)(h % (ulong)open.Count)];
        return (pick, at, pick.Cost.Credits);
    }
    /// <summary>A venture nobody is laughed at for asking for: it pays its cost back within <see cref="SoundYears"/> years at this year's prices
    /// (the price trend, 2026-12-24: "pay back its whole cost of 3,850 in 52 years", asked for twice).</summary>
    public const int SoundYears = 15;
    private bool Sound(World w, string houseId, BusinessDef def, string systemId) => Ventures is not { } vs || vs.Prospectus(w, houseId, def, systemId).paybackYears <= SoundYears;
    public int CheapestVenture() => _ventures.Defs.Where(d => !d.Lender && d.Cost.Credits > 0).Select(d => d.Cost.Credits).DefaultIfEmpty(0).Min();

    /// <summary>A venture begun as a work, whose founding is told once it stands; and the year its stake was asked for.</summary>
    public const string StandsPrefix = "venture_stands:", StakeAskedPrefix = "venture_stake_asked:";
    /// <summary>How the venture came to be, as its report says it: the stake asked for, and when, said from the year it stands.</summary>
    private static void KeepHow(World w, Character who, BusinessDef def, int asked)
    {
        int ago = w.Turn - asked; string when = ago <= 0 ? "this year" : ago == 1 ? "last year" : $"in year {asked}";
        Presentation.Said.Keep(w, Presentation.Said.VentureHow, $"has the venture running that {Pronoun.He(who)} asked you for {when}: your stake of {Money.Credits(def.Cost.Credits)}{(def.BuildTurns > 1 ? ", paid a share a year as it was built," : "")} is {Counted.A(def.Name.ToLowerInvariant())} now, and {Pronoun.He(who)} found the site and struck the bargain {Pronoun.Himself(who)}", who.Id);
    }

    /// <summary>Ventures one of the house began as works that stand now: their founding is told, with how they came to be. Run as the year
    /// opens, after the year's works are done, so the report of it can come that year; the year's tick tells any it missed.</summary>
    public void Stood(World w)
    {
        foreach (var (id, fid) in w.Founders.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
            if (w.Businesses.TryGetValue(id, out var b)) Told(w, b, fid);
    }
    private void Told(World w, Business b, string fid)
    {
        if (!w.WorldCounters.Remove(StandsPrefix + b.Id)) return;
        bool staked = w.WorldCounters.Remove(StakeAskedPrefix + b.Id, out int asked);
        if (w.Char(fid) is not { Alive: true } founder || founder.HouseId != b.OwnerId) return;
        if (staked && _ventures.Defs.FirstOrDefault(d => d.Id == b.Kind) is { } def) KeepHow(w, founder, def, asked);
        founder.Flags.Add(FounderChar); Mark(w, FoundedFlag);
    }

    /// <summary>They found a venture in the house's name: with their own money, or with a stake the head granted.</summary>
    private bool Found(World w, House house, Character who, CommandExecutor executor, CommandContext ctx, bool fromPurse)
    {
        int budget = fromPurse ? who.Purse : int.TryParse(who.Pursuit?.RequestArg, out int s) ? s : 0;
        var open = Opening(w, house, who, ctx, budget); if (open == null) return false;
        var (def, sys, cost) = open.Value;
        if (fromPurse) { who.Purse -= cost; house.Treasury.Credits += cost; }
        if (!executor.TryExecute(new FoundBusinessCommand(who.Id, def.Id, sys, _ventures, _holdings, _titles) { Unlogged = true }, ctx))
        { if (fromPurse) { who.Purse += cost; house.Treasury.Credits -= cost; } return false; }
        if (fromPurse) w.WorldCounters[VentureSystem.OwnMoneyPrefix + FoundBusinessCommand.IdFor(house.Id, def.Id, sys)] = 1;
        // a venture founded with the stake the head granted is not one founded "without a word to anyone" (round 2, B-11): the report says so
        string bizId = FoundBusinessCommand.IdFor(house.Id, def.Id, sys); bool stands = w.Businesses.ContainsKey(bizId);
        int asked = who.Pursuit?.RequestSince is int since && since >= 0 ? since : w.Turn;
        if (fromPurse) w.Facts.Remove(Presentation.Said.VentureHow + ":" + who.Id);
        else if (stands) KeepHow(w, who, def, asked);
        else w.WorldCounters[StakeAskedPrefix + bizId] = asked;
        w.Founders[bizId] = who.Id; who.Pursuit!.Note = $"Founded {Counted.A(def.Name.ToLowerInvariant())}."; LifeSystem.Note(w, who, "venture", $"Founded {Counted.A(def.Name.ToLowerInvariant())} for the house.");
        // the story of it, and its first book of accounts, wait until it stands (the Fallen House playthrough: "has the venture running",
        // in the year the shipyard was still building): one begun as a work is marked when the work is done
        if (stands) { who.Flags.Add(FounderChar); Mark(w, FoundedFlag); } else w.WorldCounters[StandsPrefix + bizId] = 1;
        if (who.Pursuit.Goal == "restore_house_fortunes") who.Pursuit.Given += cost;   // what they built for the house is what they gave it
        w.Log($"{who.Name} founded {Counted.A(def.Name.ToLowerInvariant())} for {house.Name}{(fromPurse ? $" with {Pronoun.His(who)} own money" : " with the house's stake")}.");
        return true;
    }

    /// <summary>What the head's leave adds to the favour of a suit asked for love.</summary>
    public const int LoveLeave = 15;
    /// <summary>A season kept at home with the spouse: what it costs the head in influence, what it adds to the marriage's warmth, and the
    /// warmth at which a marriage not made for love comes to count as one.</summary>
    public const int SeasonInfluence = 1, SeasonWarmth = 12, LoveWarmth = 85;
    /// <summary>The one a member who wants a great love has fallen for: of another house, free to be courted, within the years, and the one
    /// with the most spark between them (CourtshipSystem.Spark), so long as there is some; null when there is nobody.</summary>
    public static Character? Beloved(World w, Character c) => w.LivingCharacters()
        .Where(t => t.HouseId != c.HouseId && t.HouseId.Length > 0 && !World.Outsider(t.HouseId) && t.Age >= Adult && !w.Characters.Values.Any(o => o.Id != c.Id && o.Alive && o.HouseId == c.HouseId && o.Pursuit is { Request: Love } p && p.RequestArg == t.Id) && CourtshipSystem.Bar(w, c, t) == null && CourtshipSystem.Spark(c.Id, t.Id) >= 10)
        .OrderByDescending(t => CourtshipSystem.Spark(c.Id, t.Id)).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>How long a thwarted want goes untold after it was last told: the event may come again, the chronicle line waits (docs/EVENTS.md, fewer repeats).</summary>
    public const int ThwartedToldEvery = 6;
    /// <summary>The years with no step further before a want is thwarted: a step taken within them, however short, is a step.</summary>
    public const int StillFor = 4;
    public static string ThwartedToldKey(string charId) => "thwarted_told:" + charId;

    private static void Thwarted(World w, Character c, Pursuit u)
    {
        string key = ThwartedToldKey(c.Id); bool told = w.WorldCounters.TryGetValue(key, out int last);
        if (told && w.Turn - last < ThwartedToldEvery) return;
        w.WorldCounters[key] = w.Turn;
        w.Log(told ? $"{c.Name} still wanted {Wants(u.Goal, c)}, {Counted.Years(w.Turn - u.Since)} now, and was no nearer it."
            : $"{c.Name} had wanted {Wants(u.Goal, c)} for {Counted.Years(w.Turn - u.Since)} and was no nearer it.");
    }

    /// <summary>The years in which one of the house does not ask what another of it asked (the persona playtest, B-21: "Caden asks for 1,000
    /// credits and 6 manpower for a Free Company, exactly as Hanne did"): a stake or a command, the asks that take from the house.</summary>
    public const int KinAskGap = 10;
    public static string AskedKey(string houseId, string request) => $"kin_asked:{houseId}:{request}";
    /// <summary>When this one of the house last asked it: the one who asked last is known by it.</summary>
    public static string AskedByKey(string houseId, string request, string characterId) => $"kin_asked:{houseId}:{request}:{characterId}";
    /// <summary>Whether another of the house asked the same of the head within <see cref="KinAskGap"/> years: the one who asked last may ask
    /// again in their own time; nobody else asks it until the years are out.</summary>
    public static bool AskedLately(World w, Character c, string request)
    {
        if (request is not (Stake or Command)) return false;
        int last = w.Counter(AskedKey(c.HouseId, request));
        return last > 0 && w.Turn - last < KinAskGap && w.Counter(AskedByKey(c.HouseId, request, c.Id)) != last;
    }

    private void Ask(World w, Character c, string request, string arg)
    {
        if (AskedLately(w, c, request)) return;
        if (request is Stake or Command) { w.WorldCounters[AskedKey(c.HouseId, request)] = w.Turn; w.WorldCounters[AskedByKey(c.HouseId, request, c.Id)] = w.Turn; }
        var u = c.Pursuit!; int before = u.Helped + u.Refused;
        if (request == Word && arg.Length == 0 && _careers.RankName(c.CareerTrack, c.CareerRank + 1, w.Era) is { Length: > 0 } next) arg = $"{c.CareerRank + 1}:{next}";   // the step asked for, by name
        u.Request = request; u.RequestArg = arg; u.RequestSince = w.Turn; u.LastAsked = w.Turn; u.Deferred = false; c.Flags.Add(AskingChar);
        // asked before, it is said as asked again, and how many times (docs/PERSONA_PLAYTEST.md, wish 7: the same ask every few years)
        w.Log(before == 0 ? $"{c.Name} {RequestSays(w, c, chronicle: true)}." : $"{c.Name} {RequestSays(w, c, chronicle: true)} again: the {Counted.Nth(before + 1)} time of asking.");
    }

    public void Tick(World w, CommandExecutor executor, CommandContext ctx)
    {
        w.WorldFlags.Remove(AskingFlag);
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null; if (p is not { Alive: true } || house == null) return;
        foreach (var c in w.Characters.Values)
        {
            if (!w.HasFlag(FulfilledFlag)) c.Flags.Remove(FulfilledChar); if (!w.HasFlag(ThwartedFlag)) c.Flags.Remove(ThwartedChar); if (!w.HasFlag(FoundedFlag)) c.Flags.Remove(FounderChar);
            if (!w.HasFlag(FailedFlag)) c.Flags.Remove(FailedChar); if (!w.HasFlag(QuarrelFlag)) { c.Flags.Remove(QuarrelFirst); c.Flags.Remove(QuarrelSecond); }
        }
        // a named heir who is gone is named no longer
        if (house.NamedHeirId.Length > 0 && (w.Char(house.NamedHeirId) is not { Alive: true } nh || nh.HouseId != house.Id || nh.Id == p.Id)) house.NamedHeirId = "";
        // ventures begun by one of the house, once they stand, carry the founder's name
        foreach (var b in w.BusinessesOf(house.Id).Where(b => b.FounderId.Length == 0).ToList())
            if (w.Founders.TryGetValue(b.Id, out var fid))
            {
                b.FounderId = fid; w.Founders.Remove(b.Id);
                // founded with their own money, it is their own (docs/WEALTH.md "A venture of one's own")
                if (w.WorldCounters.Remove(VentureSystem.OwnMoneyPrefix + b.Id) && w.Char(fid) is { Alive: true } own && own.HouseId == house.Id) b.HeldById = fid;
                Told(w, b, fid);   // begun as a work and standing now: its founding is told, if the year's opening did not (Stood)
            }
        if (w.FamilyAutonomy <= 0) return;

        var members = Members(w, house); var heir = DynastySystem.FindHeir(w, p);
        foreach (var c in members)
        {
            if (c.Ambition.Length == 0) { c.Pursuit = null; continue; }
            var u = c.Pursuit;
            if (u == null || u.Goal != c.Ambition) c.Pursuit = u = new Pursuit { Goal = c.Ambition, Since = w.Turn };
            if (!u.Fulfilled && u.Setbacks >= GiveUpAfter)
            {
                // three times they tried and failed: they give it up and turn to something else
                string[] other = { "amass_a_fortune", "restore_house_fortunes", "outshine_all_rivals", "master_the_senate", "win_a_great_love" };
                string was = u.Goal; c.Ambition = other.First(n => n != was); c.Pursuit = new Pursuit { Goal = c.Ambition, Since = w.Turn, Note = "Gave the old hope up, and has taken another." };
                LifeSystem.Note(w, c, "failure", $"Gave up on what {Pronoun.He(c)} had wanted: {Wants(was, c)}."); if (u.Helped == 0) Regard(w, c, p, -4, floor: -50); Mark(w, GaveUpFlag);
                w.Log($"{c.Name} had failed {GiveUpAfter} times at what {Pronoun.He(c)} wanted ({Wants(was, c)}) and gave it up.");
                continue;
            }
            if (u.Fulfilled)
            {
                // having had it, in time they want something else
                if (w.Turn - u.FulfilledTurn >= RestYears)
                {
                    string[] next = { "outshine_all_rivals", "master_the_senate", "amass_a_fortune", "restore_house_fortunes", "command_a_fleet" };
                    c.Ambition = next.First(n => n != u.Goal && !(n == "command_a_fleet" && u.Goal == "earn_a_command"));
                    c.Pursuit = new Pursuit { Goal = c.Ambition, Since = w.Turn, Note = $"Has set {Pronoun.His(c)} mind on something new." };
                }
                continue;
            }
            // an unanswered request lapses, and is taken as a no
            // a word asked for a step won since, by service or by another's word, is no longer asked: nothing is said of it
            if (WonSince(c, u)) { u.Request = ""; u.RequestArg = ""; c.Flags.Remove(AskingChar); }
            if (u.Request.Length > 0 && w.Turn - u.RequestSince >= RequestYears) { u.Request = ""; u.RequestArg = ""; u.Refused++; c.Flags.Remove(AskingChar); Regard(w, c, p, -5); }
            bool mayAsk = u.Request.Length == 0 && w.Turn - u.LastAsked >= AskEvery && w.Turn > u.Since && HushedUntil(w, c) == 0; u.Note = "";   // a standing no keeps them from asking
            var career = _careers.ById(c.CareerTrack); bool canRise = career != null && c.CareerRank < career.MaxRank;
            if (u.BestTurn < 0) { u.Best = u.Progress; u.BestTurn = u.Since; }

            switch (u.Goal)
            {
                case "command_a_fleet": case "earn_a_command":
                {
                    // a command by service of another house's fleet is a command too (docs/MILITARY.md, "A command by service")
                    var mine = Held(w, c, house);
                    if (mine != null) { if (u.Request == Command && w.Fleets.TryGetValue(u.RequestArg, out var asked) && asked.AdmiralId == c.Id) Given(c, asked); u.Progress = Math.Min(100, u.Progress + HeldYearly); u.Note = mine.OwnerId == house.Id ? $"Commands {mine.Name}." : $"Commands {mine.Name}, of {w.House(mine.OwnerId)?.Name ?? mine.OwnerId}, by service."; break; }
                    var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.LevyOf.Length == 0).OrderBy(f => f.Id, StringComparer.Ordinal).ToList();   // a levy keeps the officers its own house gave it (C9)
                    u.Progress = Math.Min(60, c.CareerRank * 12 + c.Skill("tactics") * 4);
                    if (fleets.Count == 0) { u.Note = $"The house keeps no ships. {Pronoun.HeCap(c)} {Pronoun.Verb(c, "look", "looks")} to {Pronoun.His(c)} own service."; if (mayAsk && canRise) Ask(w, c, Word, ""); break; }
                    // the fleet whose admiral they think they could better
                    var want = fleets.Select(f => (f, adm: w.Char(f.AdmiralId))).Where(x => x.adm == null || (x.adm.Id != p.Id && x.adm.Skill("tactics") < c.Skill("tactics")))
                        .OrderBy(x => x.adm?.Skill("tactics") ?? -1).ThenBy(x => x.f.Id, StringComparer.Ordinal).Select(x => x.f).FirstOrDefault();
                    u.Note = want != null ? $"Has an eye on {want.Name}." : "Waits for a command to fall vacant.";
                    if (CaesarSystem.Barred(w, c)) { u.Note = ChargeSystem.Abroad(w, c) ? "Is in exile, and may hold no command until called home." : "May hold no command for now."; break; }   // nor asks for one
                    if (mayAsk && want != null) Ask(w, c, Command, want.Id);
                    else if (mayAsk && canRise) Ask(w, c, Word, "");   // no command to ask for: a step in their own service, toward one (round 5: eleven years and never a word)
                    break;
                }
                case "amass_a_fortune": case "restore_house_fortunes":
                {
                    bool restore = u.Goal == "restore_house_fortunes"; int cheapest = CheapestVenture();
                    if (restore && c.Purse > RestoreKeeps && house.Treasury.Credits < RestoredAt)
                    {
                        // one who means to see the house rich again keeps little back while it is poor, and a third while it is only thin
                        int spare = c.Purse - RestoreKeeps; int gift = house.Treasury.Credits < PoorAt ? spare : Math.Max(1, spare / 3);
                        c.Purse -= gift; house.Treasury.Credits += gift; u.Given += gift; u.Note = $"Put {Money.Credits(gift)} of {Pronoun.His(c)} own into the house.";
                        Presentation.TurnStages.Note(w, house, $"{c.Name} put {Pronoun.His(c)} own money into the house, to see it rich again", gift);
                    }
                    // what they founded goes on bringing in money, and they count that as theirs to have given
                    if (restore) u.Given += w.BusinessesOf(house.Id).Where(b => b.FounderId == c.Id).Sum(b => Math.Max(1, b.Level) * VentureCounts);
                    u.Progress = restore ? Math.Min(100, u.Given * 100 / GivenAt) : Math.Clamp(c.Purse * 100 / FortuneAt, 0, 100);
                    bool hasVenture = w.Founders.Values.Contains(c.Id) || w.Businesses.Values.Any(b => b.FounderId == c.Id);
                    if (!hasVenture && cheapest > 0 && c.Purse >= cheapest + 3 && Found(w, house, c, executor, ctx, fromPurse: true)) break;
                    if (!hasVenture && mayAsk && cheapest > 0 && c.Purse < cheapest + 3 && house.Treasury.Credits >= cheapest + 20 && Opening(w, house, c, ctx, cheapest * 2) is { } open && Sound(w, house.Id, open.def, open.systemId)) Ask(w, c, Stake, open.cost.ToString());
                    else if (u.Note.Length == 0) u.Note = hasVenture ? $"Minds what {Pronoun.He(c)} founded." : $"Saves what {Pronoun.He(c)} can.";
                    break;
                }
                case "master_the_senate":
                {
                    bool office = w.Offices.Any(o => o.CharacterId == c.Id);
                    // scored along the ladder, the leadership of the bench the top of it (persona playtest, round 1, C-16)
                    u.Progress = SenateRise(w, c).score;
                    var sits = LadderSystem.Seat(w, c.Id); var stands = w.Candidacies.FirstOrDefault(cd => cd.CharacterId == c.Id);
                    u.Note = office ? "Holds an office of state." : sits != null ? $"Sits as {sits.OfficeId}." : stands != null ? $"Is standing for {stands.RungId}." : $"Works at {Pronoun.His(c)} service and {Pronoun.His(c)} speaking.";
                    if (!office && mayAsk && canRise) Ask(w, c, Word, "");
                    break;
                }
                case "outshine_all_rivals":
                {
                    var rival = members.Where(m => m.Id != c.Id).OrderByDescending(Standing).ThenBy(m => m.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (rival == null) { u.Progress = 100; u.Note = "There is nobody of the house to outshine."; break; }
                    int lead = Standing(c) - Standing(rival); u.Progress = Math.Clamp(50 + lead * 5, 0, 100);
                    u.Note = lead > 0 ? $"Ahead of {rival.Name}, and means to stay there." : $"Measures {Pronoun.Himself(c)} against {rival.Name}.";
                    Regard(w, c, rival, -1, floor: -30); Regard(w, rival, c, -1, floor: -30);
                    if (mayAsk && canRise && lead <= 0) Ask(w, c, Word, "");
                    break;
                }
                case "seize_the_throne":
                {
                    if (heir?.Id == c.Id) { u.Progress = 100; u.Note = "Stands to inherit, and knows it."; break; }
                    int lead = heir != null ? Standing(c) - Standing(heir) : 10; u.Progress = Math.Clamp(45 + lead * 4, 0, 95);
                    u.Note = heir != null ? $"Thinks {Pronoun.Himself(c)} fitter than {heir.Name}." : "Sees the seat with nobody before it.";
                    if (mayAsk && u.Progress >= 55) Ask(w, c, Heir, "");
                    else if (mayAsk && canRise) Ask(w, c, Word, "");   // not yet fit to ask for the seat: a step that would make them fitter
                    break;
                }
                case "win_a_great_love":
                {
                    var m = w.MarriageOf(c.Id); var suit = w.Courtships.FirstOrDefault(s => s.SuitorId == c.Id && !s.Incoming);
                    // wed to the head, and not for love: a marriage warm enough comes to count as one (an arranged match can grow into love)
                    bool toHead = m != null && m.Has(p.Id) && m.Kind != CourtshipSystem.Love;
                    u.Progress = m is { Kind: CourtshipSystem.Love } ? 100 : toHead ? (m!.Warmth >= LoveWarmth ? 100 : Math.Clamp(m.Warmth, 0, 95)) : suit != null ? Math.Min(90, suit.Favour) : 0;
                    u.Note = m is { Kind: CourtshipSystem.Love } ? "Married for love." : toHead && m!.Warmth >= LoveWarmth ? "Married, and has come to love it." : m != null ? "Married, and not for love." : suit != null ? $"Is courting {w.Char(suit.TargetId)?.Name}." : "Has not found one yet.";
                    // one unwed, unpromised and courting nobody asks leave to court the one they have fallen for (the persona playtest, round 5:
                    // a brother who wanted a great love for 24 years and never once said so)
                    if (mayAsk && m == null && suit == null && !CourtshipSystem.Promised(w, c.Id) && Beloved(w, c) is { } love) Ask(w, c, Love, love.Id);
                    else if (mayAsk && toHead && m!.Warmth < LoveWarmth) Ask(w, c, Season, "");   // and the spouse asks for the head's time
                    break;
                }
                default: u.Note = ""; break;
            }

            if (u.Progress > u.Best) { u.Best = u.Progress; u.BestTurn = w.Turn; }
            if (u.Progress >= 100 && !u.Fulfilled)
            {
                u.Fulfilled = true; u.FulfilledTurn = w.Turn; u.Request = ""; u.RequestArg = ""; c.Flags.Remove(AskingChar); c.Flags.Add(FulfilledChar); Mark(w, FulfilledFlag);
                Regard(w, c, p, 4 + 6 * Math.Min(2, u.Helped)); LifeSystem.Note(w, c, "fulfilled", $"Had what {Pronoun.He(c)} had wanted: {Wants(u.Goal, c)}.");
                w.Log($"{c.Name} had what {Pronoun.He(c)} wanted: {Wants(u.Goal, c)}.{(u.Helped > 0 ? $" {Pronoun.HeCap(c)} {Pronoun.Verb(c, "know", "knew")} what {p.Name} did toward it." : "")}");
            }
            else if (!u.Fulfilled && w.Turn - u.Since >= ThwartedAfter && u.Progress < 30 && u.Refused > u.Helped && w.Turn - u.BestTurn >= StillFor)
            {
                // years of wanting it, little to show, and the head has said no more often than yes. One who has just gone a step further
                // is not "no nearer it" (The New Man playthrough: a sister elected quaestor, and told so the next year).
                Regard(w, c, p, -1, floor: -50);
                if (c.Flags.Add(ThwartedChar)) { Mark(w, ThwartedFlag); Thwarted(w, c, u); }
            }
            if (u.Request.Length > 0) w.WorldFlags.Add(AskingFlag);
        }
        // Two of the house who want the same prize quarrel over it (docs/AMBITIONS.md). The head may take a side, or not.
        var pairs = members.Where(m => m.Pursuit != null).Select(m => (m, prize: Prize(w, m, heir))).Where(x => x.prize.Length > 0 && x.m.Pursuit!.StoodAside != x.prize).GroupBy(x => x.prize).Where(g => g.Count() >= 2).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (prize: g.Key, two: g.Select(x => x.m).OrderByDescending(Standing).ThenBy(m => m.Id, StringComparer.Ordinal).Take(2).ToList())).ToList();
        var quarrelling = pairs.SelectMany(x => x.two.Select(m => m.Id)).ToHashSet();
        foreach (var m in members.Where(m => m.Pursuit is { RivalId.Length: > 0 } && !quarrelling.Contains(m.Id)).ToList())
        {
            // the prize is settled, or one of them wants it no longer. If the other one has it, it is not forgiven quickly.
            var other = w.Char(m.Pursuit!.RivalId); string prize = m.Pursuit.RivalPrize;
            if (other is { Alive: true } && Has(w, other, prize) && !Has(w, m, prize))
            {
                Regard(w, m, other, -GrudgeRegard, floor: -70);
                w.Log($"{other.Name} had {prize}, and {m.Name} wanted it. {m.Name} said nothing, and had stopped coming to table when {other.Name} was there.");
            }
            m.Pursuit.RivalId = ""; m.Pursuit.RivalPrize = "";
        }
        foreach (var (prize, two) in pairs)
        {
            var a = two[0]; var b = two[1]; bool fresh = a.Pursuit!.RivalId != b.Id || b.Pursuit!.RivalId != a.Id;
            a.Pursuit.RivalId = b.Id; b.Pursuit!.RivalId = a.Id; a.Pursuit.RivalPrize = prize; b.Pursuit.RivalPrize = prize; Regard(w, a, b, -QuarrelRegard, floor: -60); Regard(w, b, a, -QuarrelRegard, floor: -60);
            a.Pursuit.Note = (a.Pursuit.Note + $" Quarrels with {b.Name} over {prize}.").Trim(); b.Pursuit.Note = (b.Pursuit.Note + $" Quarrels with {a.Name} over {prize}.").Trim();
            // the house divides behind them: each of the others who thinks clearly better of one thinks a little worse of the other
            var (withA, withB) = Sides(w, members, a, b);
            foreach (var m in withA) Regard(w, m, b, -SideRegard, floor: -40);
            foreach (var m in withB) Regard(w, m, a, -SideRegard, floor: -40);
            if (withA.Count + withB.Count > 0)
            {
                a.Pursuit.Note = (a.Pursuit.Note + $" {withA.Count} of the house with {Pronoun.Him(a)}, {withB.Count} against.").Trim(); b.Pursuit.Note = (b.Pursuit.Note + $" {withB.Count} of the house with {Pronoun.Him(b)}, {withA.Count} against.").Trim();
            }
            if (fresh && !w.HasFlag(QuarrelFlag))
            {
                a.Flags.Add(QuarrelFirst); b.Flags.Add(QuarrelSecond); Mark(w, QuarrelFlag);
                w.Log($"{a.Name} and {b.Name} both wanted {prize}, and the house had begun to take sides.");
            }
        }
        foreach (var m in members.Where(m => m.Pursuit is { Fulfilled: false, Setbacks: > 0 })) m.Pursuit!.Note = (m.Pursuit.Note + $" Has failed at it {(m.Pursuit.Setbacks == 1 ? "once" : m.Pursuit.Setbacks + " times")}.").Trim();
        // whoever founded a venture has a stake in it: a share of what it earns is theirs, whatever they wanted it for (docs/WEALTH.md)
        using (Praetoria.Core.Diagnostics.Perf.Time("book:stakes"))   // booked apart, as the top bar foretells it (docs/MONEY.md, "One ledger")
            foreach (var (b, f) in Founders(w, house))
            {
                int share = FounderStake(b);
                if (house.Treasury.Credits >= share) { house.Treasury.Credits -= share; f.Purse += share; w.WorldCounters[FounderStakesKey] = w.Counter(FounderStakesKey) + share; }
                else Presentation.TurnStages.Unpaid(w, "stakes", (long)share * Money.PerUnit);
            }
    }

    public const int SecondStartYears = 6, SecondStartRegard = 10; public const string SecondStartsKey = "second_starts";
    /// <summary>What a second start would found and cost, or why there can be none.</summary>
    public (string? refusal, string what, int cost) SecondStartOffer(World w, Character? head, Character? who, CommandContext ctx)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return ("only the head of the house can", "", 0);
        if (who?.Alive != true || who.HouseId != house.Id || who.Id == head.Id) return ("not one of your house", "", 0);
        int failed = w.Counter(VentureSystem.FailedFounderKey(who.Id)); if (failed <= 0) return ($"nothing {Pronoun.He(who)} founded has failed", "", 0);
        if (w.Turn - failed > SecondStartYears) return ($"it is too long ago: {Pronoun.He(who)} {Pronoun.Verb(who, "have", "has")} given it up", "", 0);
        if (w.Businesses.Values.Any(b => b.FounderId == who.Id && b.OwnerId == house.Id) || w.Founders.Values.Contains(who.Id)) return ($"{Pronoun.He(who)} {Pronoun.Verb(who, "have", "has")} a venture of {Pronoun.His(who)} own again", "", 0);
        var open = Opening(w, house, who, ctx, house.Treasury.Credits);
        return open == null ? ($"the treasury can found nothing for {Pronoun.Him(who)} now", "", 0) : (null, open.Value.def.Name, open.Value.cost);
    }
    /// <summary>The head stakes a founder whose venture failed to another. It is the house's money and the founder's venture;
    /// the failure is not forgotten, but it is no longer the last word.</summary>
    public bool SecondStart(World w, Character head, Character who, CommandExecutor executor, CommandContext ctx)
    {
        var house = w.House(head.HouseId)!; var open = Opening(w, house, who, ctx, house.Treasury.Credits); if (open == null) return false; var (def, sys, _) = open.Value;
        if (!executor.TryExecute(new FoundBusinessCommand(who.Id, def.Id, sys, _ventures, _holdings, _titles) { Unlogged = true }, ctx)) return false;
        w.Founders[FoundBusinessCommand.IdFor(house.Id, def.Id, sys)] = who.Id; w.WorldCounters.Remove(VentureSystem.FailedFounderKey(who.Id));
        RegardBook.Move(w, who.Id, head.Id, SecondStartRegard, RegardBook.Ambition);
        if (who.Pursuit is { Setbacks: > 0 } u) { u.Setbacks--; u.Note = $"Given a second start: founded {def.Name}."; }
        LifeSystem.Note(w, who, "venture", $"Was given a second start by {head.Name}, and founded {def.Name}.");
        w.WorldCounters[SecondStartsKey] = w.Counter(SecondStartsKey) + 1;
        w.Log($"{head.Name} staked {who.Name} to a second start: {def.Name}, for {house.Name}.");
        return true;
    }

    public const string FounderStakesKey = "founder_stakes";
    /// <summary>What a venture pays the one who founded it each year, out of what it brings the house.</summary>
    public static int FounderStake(Business b) => Math.Max(1, b.Level);
    /// <summary>The ventures of a house whose founder, living and of the house, is paid a stake each year: not one that is someone's own,
    /// which pays its holder everything instead.</summary>
    public static List<(Business Venture, Character Founder)> Founders(World w, House house) =>
        w.BusinessesOf(house.Id).Where(b => b.FounderId.Length > 0 && b.HeldById.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal)
            .Select(b => (b, f: w.Char(b.FounderId))).Where(x => x.f is { Alive: true } && x.f.HouseId == house.Id).Select(x => (x.b, x.f!)).ToList();
    /// <summary>The ventures someone founded that their house still has, and what each pays them.</summary>
    public static List<(Business Venture, int Stake)> StakesOf(World w, Character c) =>
        w.BusinessesOf(c.HouseId).Where(b => b.FounderId == c.Id && b.HeldById.Length == 0).OrderBy(b => b.Id, StringComparer.Ordinal).Select(b => (b, FounderStake(b))).ToList();
}
