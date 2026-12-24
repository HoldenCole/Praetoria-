using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>How the player's own ambition stands (docs/PLAYTHROUGH.md, Medium, A first game: "Aims: the ambition's conditions
/// and progress ... a next step"). <see cref="Progress"/> is 0 to 100; <see cref="Stands"/> is where it stands in figures;
/// <see cref="Next"/> is one thing that would bring it nearer, and <see cref="Target"/> the window where that is done.</summary>
public sealed record Aim(string Wants, int Progress, bool Had, string Stands, string Next, string Target);

/// <summary>
/// The player's ambition was a word on the character sheet. This reckons it the way the ambitions of the house's other people are
/// reckoned (<see cref="AmbitionSystem"/>), with the differences a head of a house brings: the house's wealth where a relative
/// would count what they gave it, the Reach's offices and the house's rank where a relative would count their own climb. It reads
/// the world and changes nothing; nothing in the rules waits on it. RNG-free.
/// </summary>
public static partial class OwnAim
{
    /// <summary>The head's own ambition as it stands, or null when there is none.</summary>
    public static Aim? For(World w, Character p) => For(w, p, p.Ambition);

    /// <summary>An ambition as it would stand for the head: their own, or one offered them once theirs is won (<see cref="Offered"/>).
    /// One the head has won stays won, whatever has happened since (round 2, B-19: "Your ambition is won: to see the house rich again",
    /// six years after it was won and the moment shown).</summary>
    public static Aim? For(World w, Character p, string ambition)
    {
        var house = w.House(p.HouseId); if (house == null || ambition.Length == 0) return null;
        var aim = Reckon(w, p, house, ambition, Wants(w, ambition));
        if (aim is { Had: false } && WonIn(w, p, ambition) is int year && year > 0)
            return aim with { Progress = 100, Had = true, Stands = $"You had it in year {year}. As things stand now: {aim.Stands}", Next = "" };
        return aim;
    }

    /// <summary>What the head can do to make a fortune of their own, as the next step of the two ambitions of the purse.</summary>
    internal const string MakeIt = "Make it yourself: by your pay in the service, an estate, shares bought in your own name, or a venture of the house settled on you.";
    /// <summary>", of which 1,100 credits was taken from the treasury", or "" when nothing taken is in the purse.</summary>
    internal static string FromTheTreasury(World w, Character p)
    {
        int taken = p.Purse - WealthSystem.Made(w, p);
        return taken <= 0 ? "" : taken >= p.Purse ? ", all of it taken from the treasury" : $", of which {Money.Credits(taken)} was taken from the treasury";
    }

    /// <summary>The player's ambition said to the player, as what one sets out to do (round 2, B-18: "You set out to rise in THEIR service
    /// and be heard", "You set out to a command of their own"): "to rise in the Republic's service and be heard".</summary>
    public static string Wants(World w, string ambition) => ambition switch
    {
        "command_a_fleet" or "earn_a_command" => "to win a command of your own",
        "amass_a_fortune" => "to make a fortune of your own",
        "restore_house_fortunes" => "to see the house rich again",
        "master_the_senate" => $"to rise in the {(w.IsImperium ? "Imperium" : "Republic")}'s service and be heard",
        "outshine_all_rivals" => "to be the ablest of the house",
        "seize_the_throne" => "to take the highest seat there is",
        "win_a_great_love" => "to win a great love",
        HoldConsulship => "to hold the consulship",
        MakeHouseFirst => $"to make the house {Progression.Title.StyleOf(Progression.Title.Archduke, w.Era)}",
        ActStands => $"to see an Act of your own stand {ActYears} years",
        WinInCommand => "to win a battle in command",
        CommandTheReach => "to command the Reach's fleet, as its admiral",
        HoldWorlds => $"to hold {Counted.Word(WorldsAt)} worlds",
        DoubleFortune => "to make your fortune twice over",
        RaiseHeir => "to see an heir of your blood grown",
        HoldManyWorlds => $"to hold {Counted.Word(ManyWorldsAt)} worlds",
        WinWar => "to win a war",
        _ => "to follow a road of your own"
    };

    /// <summary>The ladder "rise in your service and be heard" is scored along, said once and in plain words (B-18).</summary>
    public static string Ladder()
    {
        var l = AmbitionSystem.SenateLadder;
        return $"Quaestor counts {l[0].at}, aedile {l[1].at}, praetor {l[2].at}, consul {l[3].at}, Speaker or First Citizen {l[4].at}; leading your bench once you have been consul or Speaker, {l[5].at}, wins it.";
    }

    /// <summary>A squadron, for "Command a Fleet": this many hulls under the head's own flag (B-20: "won the moment I named myself admiral
    /// of my one frigate").</summary>
    public const int SquadronAt = 4;

    /// <summary>How the head holds a real command, or null (B-20): a squadron of <see cref="SquadronAt"/> hulls or more under their own flag,
    /// a command in the Reach's service (the admiralty, an office's fleet, or a fleet commanded by service), or a battle won in command.</summary>
    public static string? Command(World w, Character p)
    {
        // a flag hoisted this spring is not yet a command: two years at the head of a squadron make it one (the price trend, 2026-12-24:
        // "What you wanted for years is yours. I'd wanted it for ten minutes")
        if (LadderSystem.OwnSquadron(w, p) is { } squadron && w.Counter(LadderSystem.SquadronYearsKey(p.Id)) >= CommandYears)
            return $"You command {squadron.Name}, a squadron of {Counted.Hulls(squadron.Strength)}, and have done for {Counted.Years(w.Counter(LadderSystem.SquadronYearsKey(p.Id)))}.";
        if (w.Offices.Any(o => o.CharacterId == p.Id && o.OfficeId == AdmiralOffice)) return "You hold a command in the Reach's service: you are Admiral of the Reach.";
        if (w.Fleets.Values.Where(f => f.Office && f.AdmiralId == p.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault() is { } office)
            return $"You hold a command in the Reach's service: {office.Name}.";
        if (ServiceSystem.Held(w, p) is { } served) return $"You hold a command by service: {served.FleetName}, for {w.House(served.OwnerId)?.Name ?? "another house"}.";
        int won = WonInCommandCount(p);
        if (won > 0) return won == 1 ? "You have won a battle in command." : $"You have won {Counted.Word(won)} battles in command.";
        return null;
    }
    /// <summary>The years a squadron must be under the head's own flag before it is a command they have earned.</summary>
    public const int CommandYears = 2;
    /// <summary>The office of the Reach that commands its fleets (content/senate/offices.json).</summary>
    public const string AdmiralOffice = "admiral";
    /// <summary>The battles a person has won in command, from the record of the life: a fleet's victory, as admiral or captain, and raiders
    /// turned back; not a duel.</summary>
    public static int WonInCommandCount(Character c) =>
        c.Life?.Deeds.Count(d => d.Kind == "victory" && (d.Text.StartsWith("Won a battle", StringComparison.Ordinal) || d.Text.StartsWith("Turned back raiders", StringComparison.Ordinal))) ?? 0;

    private static Aim? Reckon(World w, Character p, House house, string ambition, string wants)
    {
        switch (ambition)
        {
            case "command_a_fleet":
            case "earn_a_command":
            {
                const string rule = "A command is any one of three: two years with a squadron of at least four hulls under your own flag, a command in the Reach's service, or a battle won in command.";
                if (Command(w, p) is { } held) return new Aim(wants, 100, true, held, "", "military");
                var small = w.Fleets.Values.Where(f => f.AdmiralId == p.Id).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
                int near = Math.Min(60, p.CareerRank * 12 + p.Skill("tactics") * 4); if (small != null) near = Math.Max(near, Math.Min(90, 50 + small.Strength * 10));
                bool any = w.Fleets.Values.Any(f => f.OwnerId == house.Id && f.LevyOf.Length == 0 && f.HiredFrom.Length == 0);
                // what keeps the head from a command, said where the step is, and Go there opening the list of who may be given a fleet,
                // the head on it (the playtest of 2026-12, C18: "Go there" led to the Military window, and no reason was given)
                string? barred = ChargeSystem.NoCommandSays(w, p, true) ?? TriumphSystem.HomeRefusal(w, p) ?? (CaesarSystem.Barred(w, p) ? "the Senate had you lay a command down" : null);
                if (small != null && small.Strength >= SquadronAt)
                {
                    int served = w.Counter(LadderSystem.SquadronYearsKey(p.Id));
                    return new Aim(wants, Math.Max(near, 60 + served * 20), false, $"You command {small.Name}, a squadron of {Counted.Hulls(small.Strength)}, {(served == 0 ? "since this year" : "for " + Counted.Years(served))}. {rule}",
                        $"Keep your flag on {small.Name} for {Counted.MoreYears(CommandYears - served)}, or win a battle in command of it.", "military");
                }
                if (small != null)
                    return new Aim(wants, near, false, $"You command {small.Name}, of {Counted.Hulls(small.Strength)}: not yet a squadron. {rule}",
                        $"Raise {Counted.Hulls(SquadronAt - small.Strength)} more for {small.Name} at a world with a shipyard, or win a battle in command of it.", "military");
                // a flag captain is said as one: the years count toward the next step in the Navy, but the fleet is its admiral's (the QA pass of
                // year 12: "You command no fleet" beside a next step of "4 years in command")
                var ship = w.Fleets.Values.Where(f => f.CaptainId == p.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
                string captain = ship == null ? "" : $": you are captain of {ship.Name}, under {(FleetSystem.AdmiralOf(w, ship) is { } adm ? "its admiral, " + adm.Name : "no admiral")}";
                return new Aim(wants, near, false, $"You command no fleet{captain}. Rank and skill at tactics bring it to {near} of 100 without one. {rule}",
                    barred != null ? $"No command can be yours for now: {barred}." : any ? "Name yourself admiral of one of the house's fleets: under Military, Fleets, a fleet's Admiral, where your own name is on the list." : "The house has no fleet: raise hulls at a world with a shipyard, and take the command.",
                    barred == null && any ? "military:admiral" : "military");
            }
            case "amass_a_fortune":
            {
                // a fortune made, not moved: what was taken from the treasury into the purse is the house's still (the newcomer's playtest, D3)
                int near = Math.Clamp(WealthSystem.Made(w, p) * 100 / AmbitionSystem.FortuneAt, 0, 100);
                return new Aim(wants, near, near >= 100, $"Your own purse holds {Money.Credits(p.Purse)}{FromTheTreasury(w, p)}; {Money.Show(AmbitionSystem.FortuneAt)} made is a fortune. The house's treasury is not counted, nor what you take from it: it is the house's.",
                    near >= 100 ? "" : MakeIt, "house:purse");
            }
            case "restore_house_fortunes":
            {
                // rich again is read from the house as it stands now: worth enough, and a world held, nothing owed and the treasury not below
                // nought; a house that has lost its last world, or is insolvent, is not restored however its worth is reckoned (docs/PERSONA_PLAYTEST.md, D3)
                int bar = AmbitionSystem.RestoredBar(w), near = Math.Clamp(house.Wealth * 100 / bar, 0, 100), worlds = Goals.WorldsHeld(w, house.Id);
                bool landless = worlds == 0, owes = house.Debt > 0, insolvent = house.Treasury.Credits < 0;
                bool had = near >= 100 && !landless && !owes && !insolvent;
                if (!had) near = Math.Min(near, 90);
                string but = landless ? " But the house holds no world." : owes ? $" But the house owes {Money.Credits(house.Debt)}." : insolvent ? " But the treasury is below nought." : "";
                return new Aim(wants, near, had, $"The house was worth {Money.Show(house.Wealth)} as the year opened; at {Money.Show(bar)} it is rich again, if it holds a world and owes nothing. {(bar > AmbitionSystem.RestoredAt ? $"That is the worth of the middle house of the Reach, which grows as every house does; never less than {Money.Show(AmbitionSystem.RestoredAt)}. " : "")}Its worth is its treasury, its stores, its worlds and its ventures, less what it owes.{but}",
                    had ? "" : landless ? "Win back a world: by a grant petitioned for, by a marriage into a house with land, or by force." : owes ? "Clear the house's debt: what is owed is taken straight off its worth."
                    : insolvent ? "Bring the treasury back above nought." : "Found or enlarge a venture, or build on a world: what yields is counted in the house's worth.", landless ? "galaxy" : "house:ledger");
            }
            case "master_the_senate" when w.IsImperium:
            {
                // under a throne the aim is the court's ladder, the throne's regard shown against each place (round 2, F-02)
                var (near, reached, next) = ImperialCourt.Rise(w, p); string ladder = ImperialCourt.LadderSays(w, p);
                var monarch = ImperialCourt.Monarch(w); int regard = ImperialCourt.Regard(w, p);
                string who = monarch != null ? ImperialCourt.StyledThen(w, monarch) : "The throne";   // a verb follows it
                if (next.Length == 0) return new Aim(wants, 100, true, reached == "the throne" ? $"You sit on the throne: there is no place at court above it. {ladder}" : $"You are {reached}: the top of the court's ladder. {ladder}", "", "houses");
                int at = ImperialCourt.Next(w, p)?.Regard ?? 0;
                // the figure says what it is (round 3, paradox: "You hold no place at court yet, 3 of 100" said nothing of what the 3 was)
                string stands = (reached.Length == 0 ? $"You hold no place at court yet, so the aim counts a third of the throne's regard of you: {near} of 100." : $"You are {reached}: {near} of 100, where that place stands on the court's ladder.")
                    + $" The next place is {next}, offered when the throne thinks {Counted.Signed(at)} of you; {who} thinks {Counted.Signed(regard)} of you now. {ladder}";
                string how = regard >= at ? $"{who} thinks well enough of you for {next}: it is offered at court, in a report of the year."
                    : $"Win the throne's favour to {Counted.Signed(at)}: vote for the throne's motions in the Senate, ask for an audience when it is offered, and serve it in its wars.";
                return new Aim(wants, near, false, stands, how, "houses");
            }
            case "master_the_senate":
            {
                // scored along the ladder, not had at the first office (persona playtest, round 1, C-16): the rung reached and the next; the
                // ladder said once, in plain words, and not again once it is climbed (round 2, B-18)
                var (near, reached, next) = AmbitionSystem.SenateRise(w, p);
                if (next.Length == 0) return new Aim(wants, 100, true, "You lead your bench: the top of the ladder.", "", "senate");
                string stands = reached.Length == 0 ? $"You have not yet reached the first rung, {next}: rank in your service and skill at oratory bring it to {near} of 100. {Ladder()}"
                    : $"You have reached {reached}: {near} of 100. The next rung is {next}. {Ladder()}";
                string how = next switch
                {
                    "quaestor" or "aedile" or "praetor" => $"Stand for {next} at the next count: the ladder is under Senate, Offices.",
                    "consul" => "Stand for consul at the next election: the consulship is under Senate, Offices.",
                    AmbitionSystem.Mastered when FactionSystem.Of(w, p.HouseId)?.LeaderHouseId == p.HouseId => "You lead your bench already: be consul, at the next election under Senate, Offices, and the Senate is yours.",
                    AmbitionSystem.Mastered => "Lead your bench: ask it to choose its leader, under Senate, Offices and parties, when it thinks better of you than of the one who leads it.",
                    _ => "Be commissioned Speaker of the Senate by a motion, or petition for the rank of First Citizen: both are under Senate."
                };
                return new Aim(wants, near, false, stands, how, "senate");
            }
            case "outshine_all_rivals":
            {
                var rival = AmbitionSystem.Members(w, house).OrderByDescending(AmbitionSystem.Standing).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                if (rival == null) return new Aim(wants, 100, true, "There is nobody grown of the house to outshine.", "", "dynasty");
                int lead = AmbitionSystem.Standing(p) - AmbitionSystem.Standing(rival), near = Math.Clamp(50 + lead * 5, 0, 100);
                return new Aim(wants, near, near >= 100, $"What you know and how far you have risen come to {AmbitionSystem.Standing(p)}; {rival.Name}, the best of the house after you, comes to {AmbitionSystem.Standing(rival)}. Ten clear is beyond question.",
                    near >= 100 ? "" : "Study, a tutor, or a rise in your service: each point of skill counts one, each rank three.", "dynasty:upbringing");
            }
            case "seize_the_throne":
            {
                int rank = Progression.Title.RankOf(house.Title), top = Math.Max(1, Progression.Title.RankOf(Progression.Title.Emperor));
                if (rank >= top) return new Aim(wants, 100, true, "The house holds the highest seat there is.", "", "senate");
                int near = Math.Clamp(rank * 100 / top, 0, 99);
                return new Aim(wants, near, false, $"The house stands on rung {rank} of {top}. {(w.IsImperium ? "The throne is the last of them." : "The Republic stands, and has no throne: the last rung is taken only by ending it.")}",
                    "Rise a rung: by petition, by a claim or by force, under Senate. The outliner says when the next is within reach.", "senate");
            }
            case "win_a_great_love":
            {
                var m = w.MarriageOf(p.Id);
                if (m is { Kind: CourtshipSystem.Love }) return new Aim(wants, 100, true, "You married for love.", "", "dynasty:marriages");
                if (m != null) return new Aim(wants, Math.Clamp(m.Warmth * 60 / 100, 0, 60), false, $"You are married, and it was not for love. The marriage's warmth is {m.Warmth} of 100.", "Time together warms a marriage: Dynasty, Marriages.", "dynasty:marriages");
                var suit = w.Courtships.FirstOrDefault(c => c.SuitorId == p.Id && !c.Incoming); var t = suit != null ? w.Char(suit.TargetId) : null;
                if (suit != null && t != null) return new Aim(wants, Math.Min(90, suit.Favour), false, $"You are paying court to {t.Name}, whose favour is {suit.Favour} of 100. At {CourtshipSystem.LoveAt} it is love.", "Spend time with them each year, and ask when the family would agree.", "dynasty:marriages");
                return new Aim(wants, 0, false, "You are unmarried and are courting nobody.", "Begin to pay court to someone: Dynasty, Marriages.", "dynasty:marriages");
            }
            default: return Later(w, p, house, ambition, wants);
        }
    }
}
