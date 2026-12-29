using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One step of a goal: what to do, whether it is done, where it stands in figures, and the window where it is done.</summary>
public sealed record GoalStep(string Text, bool Done, string Stands, string Target);

/// <summary>A warning that the treasury is running out (docs/GOALS.md, "Before ruin"): how fast, where the money goes, and two
/// ways out, each with the window where it is done.</summary>
public sealed record RuinWarning(int Net, int Years, string Says, IReadOnlyList<(string text, string target)> WaysOut);

/// <summary>The aim shown under the top bar (docs/GOALS.md). <see cref="Kind"/> is "start" for the start's own goal over its first
/// ten years and "ambition" once that is reached or for a start without one; <see cref="Percent"/> is how far along it is.</summary>
public sealed record Goal(string Kind, string Title, string Why, IReadOnlyList<GoalStep> Steps, int Percent, bool Reached, string Was,
    RuinWarning? Ruin)
{
    /// <summary>The first step not yet done, or none.</summary>
    public GoalStep? Next => Steps.FirstOrDefault(s => !s.Done);
    /// <summary>For a head's aim (<see cref="HouseAims"/>), the year of it, from 1.</summary>
    public int AimYear { get; init; }
    /// <summary>The head's own ambition, said in the same list after the house's steps, so the aim and the ambition are one list and not
    /// two that pull apart (docs/GOALS.md, "One list"). Null when the ambition is the aim, or there is none. It is not counted in the aim.</summary>
    public GoalStep? Own { get; init; }
    public int Done => Steps.Count(s => s.Done);
}

/// <summary>
/// The goal under the top bar (docs/GOALS.md). The review of the game found ten years of a hard start played as report cards and
/// nothing else, with no aim on screen and no warning before ruin (docs/STEAM_REVIEW.md, item 6). Each written start now has a goal
/// for its first ten years, in steps read from the world as it stands; once it is reached the player's own ambition takes its place
/// (<see cref="OwnAim"/>). It reads the world and changes nothing; nothing in the rules waits on it. RNG-free.
/// </summary>
public static class Goals
{
    /// <summary>World counters written when a saga begins: the rank and the worlds the player's house began with.</summary>
    public const string StartRankKey = "start_rank", StartWorldsKey = "start_worlds", StartWorthKey = "start_worth", RestoredBarKey = "restored_bar", FilledKey = "treasury_filled";
    /// <summary>The years a start's goal is framed in, and the years of money left that bring the warning.</summary>
    public const int Years = 10, RuinYears = 3;
    /// <summary>A regard that counts as favour (the Emperor's), and one that counts as being set against you (a relative's).</summary>
    public const int FavourAt = 25, AgainstAt = -25;
    /// <summary>The treasury, in the books' hundreds, the Fallen House's first step asks for: 2,000 credits.</summary>
    public const int FallenTreasury = 20;

    /// <summary>The player's ambition as an aim, said to the player (<see cref="AmbitionSystem.Wants"/> says it of a relative).</summary>
    public static string AimOf(string ambition) => ambition switch
    {
        "command_a_fleet" or "earn_a_command" => "Command a fleet of your own",
        "amass_a_fortune" => "Amass a fortune of your own",
        "restore_house_fortunes" => "See the house rich again",
        "master_the_senate" => "Rise in your service and be heard",
        "outshine_all_rivals" => "Be the ablest of the house",
        "seize_the_throne" => "Take the seat of the house",
        "win_a_great_love" => "Find a great love",
        OwnAim.HoldConsulship => "Hold the consulship",
        OwnAim.MakeHouseFirst => "Raise the house to the first rank below the throne",
        OwnAim.ActStands => $"See an Act of your own stand {OwnAim.ActYears} years",
        OwnAim.WinInCommand => "Win a battle in command",
        OwnAim.CommandTheReach => "Command the Reach's fleet",
        OwnAim.HoldWorlds => $"Hold {Counted.Word(OwnAim.WorldsAt)} worlds",
        OwnAim.DoubleFortune => "Make your fortune twice over",
        OwnAim.RaiseHeir => "See an heir of your blood grown",
        OwnAim.HoldManyWorlds => $"Hold {Counted.Word(OwnAim.ManyWorldsAt)} worlds",
        OwnAim.WinWar => "Win a war",
        _ => "Your own road"
    };
    /// <summary>The player's ambition once it is had, said as what is so now and not as what is still wanted (docs/PERSONA_PLAYTEST.md, D6:
    /// the aim still read "command a fleet of your own" after the ambition was won).</summary>
    public static string HadOf(string ambition) => ambition switch
    {
        "command_a_fleet" or "earn_a_command" => "you command a fleet of your own",
        "amass_a_fortune" => "you have a fortune of your own",
        "restore_house_fortunes" => "the house is rich again",
        "master_the_senate" => "you lead your bench, at the top of the ladder",
        "outshine_all_rivals" => "you are the ablest of the house",
        "seize_the_throne" => "the house holds the highest seat there is",
        "win_a_great_love" => "you married for love",
        OwnAim.HoldConsulship => "you have held the consulship",
        OwnAim.MakeHouseFirst => "the house stands first below the throne",
        OwnAim.ActStands => $"an Act of your own has stood {OwnAim.ActYears} years",
        OwnAim.WinInCommand => "you have won a battle in command",
        OwnAim.CommandTheReach => "you have commanded the Reach's fleet",
        OwnAim.HoldWorlds => $"the house holds {Counted.Word(OwnAim.WorldsAt)} worlds",
        OwnAim.DoubleFortune => "you have a fortune twice over",
        OwnAim.RaiseHeir => "an heir of your blood is grown",
        OwnAim.HoldManyWorlds => $"the house holds {Counted.Word(OwnAim.ManyWorldsAt)} worlds",
        OwnAim.WinWar => "you have won a war",
        _ => "you have what you wanted"
    };

    /// <summary>The step of the start's aim that is the favour of the head of the house on the throne, in quotation marks, or null for a
    /// start without one: when that head gives way, the favour goes with them (HeadSystem says so in the news).</summary>
    /// <paramref name="of"/>: the monarch whose favour it was (the one who has died, for the step undone), else the one who reigns.
    public static string? FavourStep(World w, Character? of = null) => w.Start == "the_imperial_court" ? "\u201c" + FavourStepFor(w, of) + "\u201d" : null;
    public const string FavourStepText = "Win the Emperor's favour";
    /// <summary>The favour step in the words of the reign: the Emperor's, or the Empress's (round 2, F-03).</summary>
    public static string FavourStepFor(World w, Character? of = null) => (of ?? ImperialCourt.Monarch(w)) is { } m ? $"Win the {Pronoun.Monarch(m)}'s favour" : FavourStepText;

    public static int WorldsHeld(World w, string houseId) => w.HoldingsOf(houseId).Count(h => h.Kind == Holding.Planet);

    public static Goal? For(TurnController tc, ContentDatabase content)
    {
        var w = tc.World;
        if (w.InAcademy || w.IsDynastyDead || w.Protagonist is not { Alive: true } p || w.House(p.HouseId) is not { } house) return null;
        var ruin = Ruin(tc, content, house, p);
        var start = Start(w, content, p, house);
        if (start is { Reached: false, Was: "" }) return start with { Ruin = ruin, Own = Own(w, p, w.Start) };
        string was = start == null ? "" : start.Was.Length > 0 ? start.Was : $"{start.Title}: done.";
        // under the head's own ambition the start's aim is named as the house's, so the two are not one (round 2, B-19: "The ambition plate
        // now says 'Restore the house: done'")
        string houseWas = start == null || was.Length == 0 ? "" : start.Reached ? $"The house's aim is met: {start.Title}." : "The house's aim: " + was;
        // a head's aim, once the start's is over (docs/GOALS.md, "An aim for each head"): the year after one is met says so
        if (w.Aim is { } ha && ha.HeadId == p.Id && HouseAims.For(w, content, p, house, ha) is { } mine)
        {
            string said = ha.MetTurn >= w.Turn - 1 && ha.MetTitle.Length > 0 && !mine.Reached ? $"{ha.MetTitle}: done." : ha.Since >= w.Turn - 1 && !mine.Reached ? was : mine.Was;
            return mine with { Was = said, Ruin = ruin, Own = Own(w, p, ha.Id) };
        }
        if (OwnAim.For(w, p) is { } aim)
        {
            var step = new GoalStep(aim.Had ? "Done." : aim.Next.Length > 0 ? aim.Next : "Keep at it.", aim.Had, aim.Stands, aim.Target);
            return new Goal("ambition", AimOf(p.Ambition), aim.Stands, new[] { step }, aim.Progress, aim.Had, houseWas, ruin);
        }
        return start != null ? start with { Ruin = ruin } : ruin == null ? null : RuinOnly(ruin);
    }

    /// <summary>The head's own ambition as the last line of the aim's list: what it wants, whether it is had, where it stands. When it
    /// would pull against the house's aim (a purse of one's own filled from a treasury the aim wants kept) it says it waits.</summary>
    public static GoalStep? Own(World w, Character p, string aim)
    {
        if (OwnAim.For(w, p) is not { } own) return null;
        if (own.Had) return new GoalStep("For yourself: " + (w.IsImperium && p.Ambition == "master_the_senate" ? (ImperialCourt.Rise(w, p).reached is var top && top == "the throne" ? "you hold the throne, above the court" : $"you are {top}, at the top of the court") : HadOf(p.Ambition)), true, own.Stands, own.Target);   // Rise at Court, had (round 3)
        if (HouseAims.PullsAgainst(p.Ambition, aim)) return new GoalStep("Then, for yourself: " + Counted.Lower(AimOf(p.Ambition)), false, "It waits on the house's aim: a purse of your own filled from the treasury would pull against it.", own.Target);
        return new GoalStep("For yourself: " + Counted.Lower(AimOf(p.Ambition)), own.Had, own.Stands, own.Target);
    }

    /// <summary>What a sandbox shows of a goal (docs/GOALS.md, "Guided or sandbox"): no aim and no steps, only the warning before
    /// ruin while there is one.</summary>
    public static Goal? Unguided(Goal? goal) => goal?.Ruin is { } ruin ? RuinOnly(ruin) : null;
    private static Goal RuinOnly(RuinWarning ruin) => new("ruin", "The house's money", "", Array.Empty<GoalStep>(), 0, false, "", ruin);

    /// <summary>The start's own goal, by the start's id (<see cref="World.Start"/>), or none for a character of one's own and a world
    /// saved before the start was kept. <see cref="Goal.Was"/> is set when the goal is over, reached or not.</summary>
    public static Goal? Start(World w, ContentDatabase content, Character p, House house)
    {
        var steps = new List<GoalStep>(); string title, why; string was = "";
        var heir = DynastySystem.FindHeir(w, p);
        bool office = ImperialCourt.HoldsOffice(w, p);   // a place at court counts under a throne (round 3)
        string Rank(int r) => content.Careers.RankName(p.CareerTrack, r, w.Era) ?? $"a rank of {r}";
        switch (w.Start)
        {
            case "the_new_man":
            {
                title = "Win a voice in the Senate";
                why = "A new name is heard in the Senate only by one of its four doors. For a house of commerce the door is the census: be notable in commerce, and pay its fee.";
                bool seated = OrderSystem.Seated(w, house); string? door = OrderSystem.Door(w, house);
                int standing = house.Order(OrderSystem.Commerce);
                steps.Add(new GoalStep("Make the house notable in commerce", seated || OrderSystem.Tier(house, OrderSystem.Commerce) >= 1,
                    $"Its standing in commerce is {standing} of the {OrderSystem.NotableAt} the census asks, as counted at the end of each year. Ventures, companies and paper on the Exchange raise it.", "exchange"));
                steps.Add(new GoalStep($"Put {Money.Credits(OrderSystem.CensusFee)} by for the census", seated || house.Treasury.Credits >= OrderSystem.CensusFee,
                    $"The treasury holds {Money.HeldCredits(house.Treasury)}.", "house:ledger"));
                steps.Add(new GoalStep("Enrol at the census and win the voice", seated,
                    seated ? $"The house has a voice in the Senate by {door}." : "The census is under Senate, Orders.", "senate:orders"));
                break;
            }
            case "the_old_lion":
            {
                title = "See the seat pass safely";
                why = "The head is old. A house that is not ready for its next head loses worlds, friends and rank at the funeral.";
                if (w.Counter("generation") >= 1)
                {
                    // the seat has passed: the goal is over, kept or not, and the steps would now speak of the new head's heir
                    int had = w.Counter(StartWorldsKey), holds = WorldsHeld(w, house.Id);
                    was = holds >= had ? $"The seat passed with every world kept ({Counted.Worlds(holds)})." : $"The seat passed, and {Counted.Worlds(had - holds)} of {had} {(had - holds == 1 ? "was" : "were")} lost.";
                    return new Goal("start", title, why, Array.Empty<GoalStep>(), 100, holds >= had, was, null);
                }
                steps.Add(NameHeirStep(w, house, heir));
                steps.Add(new GoalStep("See your heir married", heir != null && DynastySystem.Spouse(w, heir) != null,
                    heir == null ? "There is no heir." : DynastySystem.Spouse(w, heir) is { } sp ? $"{heir.Name} is married to {sp.Name}." : $"{heir.Name} is not married.", "dynasty:marriages"));
                bool placed = heir != null && (heir.CareerRank >= 3 || w.Offices.Any(o => o.CharacterId == heir.Id) || w.Magistrates.Any(m => m.CharacterId == heir.Id));
                steps.Add(new GoalStep("Give your heir a place: a rank of 3 in a service, or an office", placed,
                    heir == null ? "There is no heir." : $"{heir.Name} holds a rank of {heir.CareerRank}.", "dynasty"));
                steps.Add(new GoalStep("Hand on the seat with every world kept", false,
                    $"The house holds {Counted.Worlds(WorldsHeld(w, house.Id))}. The step is done when the seat passes.", "house"));
                break;
            }
            case "the_circling_heir":
            {
                title = "Hold the house, and rise in the Senate";
                why = "The house has wealth and a name, and relatives who want both. Keep them with you while you climb.";
                var against = AmbitionSystem.Members(w, house).Where(c => c.Id != p.Id && c.Age >= AmbitionSystem.Adult)
                    .Select(c => (c, regard: Opinion.Of(w, c.Id, p.Id))).OrderBy(x => x.regard).ThenBy(x => x.c.Id, StringComparer.Ordinal).ToList();
                var worst = against.FirstOrDefault();
                steps.Add(new GoalStep("Keep your kin with you: no grown relative set against you", against.All(x => x.regard > AgainstAt),
                    worst.c == null ? "There is no grown relative." : $"The coldest is {worst.c.Name}, who thinks {Counted.Signed(worst.regard)} of you.", "dynasty"));
                steps.Add(NameHeirStep(w, house, heir));
                steps.Add(new GoalStep(ImperialCourt.OfficeStep(w, ofTheReach: true), office, ImperialCourt.OfficeSays(w, p, onTheLadder: true), w.IsImperium ? "houses" : "senate:ladder"));
                break;
            }
            case "the_fallen_house":
            {
                title = "Restore the house";
                // The house starts with an empty treasury and owes nothing (the scenario gives it no loan), so the first step is a treasury
                // to fill, not a debt to clear (docs/PERSONA_PLAYTEST.md B11: the promise named debts the house did not have).
                why = "One poor world, an empty treasury, and the contempt of those who rose past you. Fill the treasury, and make the house rich again.";
                bool filled = house.Treasury.Credits >= FallenTreasury && house.Debt <= 0 || w.Counter(FilledKey) > 0;   // once a year has opened on it, done for good: spending it does not undo it
                steps.Add(new GoalStep($"Fill the treasury to {Money.Credits(FallenTreasury)}, owing nothing", filled,
                    $"The treasury holds {Money.HeldCredits(house.Treasury)}" + (house.Debt > 0 ? $", and the house owes {Money.Credits(house.Debt)}." : ", and the house owes nothing.") + (w.Counter(FilledKey) > 0 ? " A year has opened with it full: what you spend now does not undo it." : ""), "house:ledger"));
                int bar = AmbitionSystem.RestoredBar(w);
                steps.Add(new GoalStep($"Raise the house's worth to {Money.Credits(bar)}", house.Wealth >= bar,
                    $"The house was worth {Money.Credits(house.Wealth)} as the year opened, the figure the aim is judged on as each year opens: its treasury, stores, worlds and ventures, less what it owes."
                    + (bar > AmbitionSystem.RestoredAt ? $" {Money.Credits(bar)} would have made it one of the richer houses of the Reach as your story began. The figure does not move." : ""), "house:ledger"));
                int worlds = WorldsHeld(w, house.Id), want = Math.Max(2, w.Counter(StartWorldsKey) + 1);
                steps.Add(new GoalStep("Hold a second world", worlds >= want, $"The house holds {Counted.Worlds(worlds)}.", "galaxy"));
                break;
            }
            case "the_middle_watch":
            {
                title = "Come up from the middle watch";
                why = "You are the junior officer of somebody else's ship. A watch, then the first officer's chair, then a ship: each is given to those who are noticed.";
                int rung = w.WorldFlags.Contains("berth_done") ? 4 : w.Berth is { } berth && berth.PersonId == p.Id ? berth.Rung : 0;
                steps.Add(new GoalStep("Be given a watch of your own", rung >= 2, rung >= 2 ? "You have stood a watch in your own name." : w.Berth is { State: "serving" } b1 ? $"You are noticed {b1.Noticed}, and it takes {Systems.BerthSystem.ToWatch}." : "You are not aboard anybody's ship.", "character:life"));
                steps.Add(new GoalStep("Be made first officer", rung >= 3, rung >= 3 ? "You have been first officer." : $"It takes {Systems.BerthSystem.ToFirst}.", "character:life"));
                steps.Add(new GoalStep("Have a ship of your own", w.WorldFlags.Contains("berth_done") || w.Fleets.Values.Any(f => f.OwnerId == p.HouseId), $"It takes {Systems.BerthSystem.ToShip}, as first officer.", "character:life"));
                break;
            }
            case "the_risen_officer":
            {
                title = "Earn a command and a name";
                why = "No name and no land, only talent. A command, a victory and a rank are how an officer's house is made.";
                AddService(w, content, p, steps, Rank, 4);
                int worlds = WorldsHeld(w, house.Id);
                steps.Add(new GoalStep("Hold a world of the house's own", worlds >= 1, $"The house holds {Counted.Worlds(worlds)}.", "galaxy"));
                break;
            }
            case "the_imperial_court":
            {
                var emperor = ThroneSystem.Emperor(w) is { } eh ? Economy.HeadOf(w, eh) : null; string style = emperor != null ? Pronoun.Monarch(emperor) : "Emperor";
                title = $"Rise at the {style}'s court";
                why = $"A minor house inside a standing empire: there is a ladder to climb and {(style == "Empress" ? "an Empress" : "an Emperor")} watching.";
                int regard = emperor == null ? 0 : Opinion.Of(w, emperor.Id, p.Id);
                steps.Add(new GoalStep(FavourStepFor(w), emperor != null && regard >= FavourAt,
                    emperor == null ? "No one sits on the throne." : $"{emperor.Name} thinks {Counted.Signed(regard)} of you; {FavourAt} is favour.", "houses"));
                int startRank = w.Counter(StartRankKey), now = Title.RankOf(house.Title);
                string next = content.Titles.NameOf(Title.OfRank(Math.Max(1, startRank + 1)), w.Era);
                steps.Add(new GoalStep($"Raise the house to {next}", now > startRank, $"The house is {content.Titles.NameOf(house.Title, w.Era)}.", "house"));
                // under a throne no office is put to the Senate: the step is a place at court, which the throne gives (round 2, F-02)
                int place = ImperialCourt.PlaceOf(w, p);
                if (w.IsImperium) steps.Add(new GoalStep("Win a place at court", place > 0 || emperor?.Id == p.Id,
                    place > 0 ? $"You are {ImperialCourt.PlaceName(w, p, place)}." : $"The throne gives {ImperialCourt.PlaceName(w, p, 1)} at its regard of {Counted.Signed(ImperialCourt.Ladder[0].Regard)}.", "houses"));
                else steps.Add(new GoalStep(ImperialCourt.OfficeStep(w), office, ImperialCourt.OfficeSays(w, p), "senate"));
                break;
            }
            case "the_academy":
            case "the_institute":
            case "academy_crucible":
            {
                title = "Make your name in the service";
                why = "The Academy is behind you. A first posting is where an officer is noticed, or forgotten.";
                AddService(w, content, p, steps, Rank, 2);
                break;
            }
            default: return null;
        }
        bool reached = steps.All(s => s.Done);
        if (reached && was.Length == 0) was = $"{title}: done.";
        return new Goal("start", title, why, steps, steps.Count == 0 ? 0 : steps.Count(s => s.Done) * 100 / steps.Count, reached, reached ? was : "", null);
    }

    /// <summary>"Name your heir": done when someone is named, the heir the law gives included (naming them confirms the line, and costs
    /// nothing). It is done under Dynasty, Ambitions, where the heir is named (docs/QOL_PLAYTEST.md, bug B3).</summary>
    public static GoalStep NameHeirStep(World w, House house, Character? heir)
    {
        bool named = house.NamedHeirId.Length > 0 && w.Char(house.NamedHeirId) is { Alive: true };
        return new GoalStep("Name your heir", named, heir == null ? "There is nobody in the line to name." : named ? $"{heir.Name} is named."
            : $"{heir.Name} stands first in the line by law, but nobody is named. Confirm {Pronoun.Him(heir)} under Dynasty, Ambitions: it costs nothing, and the line holds whatever comes.", "dynasty:ambitions");
    }

    /// <summary>Whether the head's house is at war with anyone: "Win a battle" points at the fleets then, and at the other houses in peace,
    /// where a war is declared (it used to open a window that said "at peace").</summary>
    public static bool AtWarNow(World w, Character p) => w.Houses.Values.Any(h => h.Id != p.HouseId && h.Id != "pirates" && w.AtWar(h.Id, p.HouseId));
    public static string NoBattleYet(World w, Character p) => AtWarNow(w, p) ? "You have not won a battle in command yet." : "You have not won a battle in command yet, and the house is at peace. A war is declared from another house's card, under Houses. Pirates on your lanes will do as well.";
    /// <summary>The steps of an officer's goal: a command, a victory and a rank.</summary>
    private static void AddService(World w, ContentDatabase content, Character p, List<GoalStep> steps, Func<int, string> rank, int rankWanted)
    {
        var fleet = w.Fleets.Values.Where(f => f.AdmiralId == p.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        bool command = fleet != null || w.Service.Any(s => s.CommanderId == p.Id);
        steps.Add(command ? new GoalStep("Command a fleet", true, fleet != null ? $"You command {fleet.Name}." : "You hold a command by service.", "military") : CommandStep(w, content, p));
        int won = p.Life?.Deeds.Count(d => d.Kind == "victory") ?? 0;
        steps.Add(new GoalStep("Win a battle", won > 0, won > 0 ? $"You have won {Counted.Of(won, "battle")}." : NoBattleYet(w, p), AtWarNow(w, p) ? "military" : "houses"));
        steps.Add(new GoalStep($"Rise to {rank(rankWanted)}", p.CareerRank >= rankWanted, $"You are {rank(p.CareerRank)}.", "character"));
    }

    /// <summary>"Command a fleet", not yet done: it points at a door that stands (the persona loop, round 3, war 20: "the aim says take a
    /// command by service, and there is no Service tab at peace"). With a fleet of the house's own, the head is named its admiral on its
    /// card; with none, the house lays one down at the shipyard first. A command by service is offered only while the Military window's
    /// Service tab shows (<see cref="FleetCard.ServiceShown"/>).</summary>
    public static GoalStep CommandStep(World w, ContentDatabase content, Character p)
    {
        var house = w.House(p.HouseId);
        bool own = house != null && FleetCard.Commandable(w, house.Id).Any();
        bool service = house != null && FleetCard.ServiceShown(w, content, house, p);
        string says = own ? "Name yourself admiral of one of the house's fleets, on its card under Military, Fleets" + (service ? ", or take a command by service under Military, Service." : ".")
            : "The house has no fleet of its own yet. Lay hulls down at the shipyard and name yourself their admiral" + (service ? ", or take a command by service under Military, Service." : ".");
        return new GoalStep("Command a fleet", false, says, own ? "military:admiral" : service ? "military:service" : "shipyard");   // the list of who may be given a fleet, the head on it (C18)
    }

    /// <summary>The warning before ruin: given when, at what the year will add or take (the ledger's forecast less what is being
    /// built and paid out), the treasury will be empty within <see cref="RuinYears"/> years. It says how fast, names the two
    /// largest drains, and gives two ways out that fit them.</summary>
    public static RuinWarning? Ruin(TurnController tc, ContentDatabase content, House house, Character p, YearAhead? ahead = null)
    {
        var w = tc.World;
        // the one reckoning of the year (docs/MONEY.md, "One ledger"): the top bar's year ahead, the standing orders among it, so the
        // warning and the bar cannot disagree (docs/PERSONA_PLAYTEST.md B9)
        var ya = ahead ?? YearAhead.For(w, content.Holdings, tc.Economy, tc.Fleets, house, content.Trade); if (ya == null) return null;
        // the drains: every line of the year ahead that takes credits, the largest first
        var drains = ya.Lines(Resource.Credits).Where(l => l.By < 0).Select(l => (l.What, -l.By)).ToList();
        // what the forecast sees first; failing that, a treasury that has fallen year on year for reasons it cannot see
        return Ruin(ya.Net.Credits, house.Treasury.Credits, drains, p.Purse, ya.Exact) ?? Falling(TreasuryTrend.Ends(w), house.Treasury.Credits, drains, p.Purse);
    }

    /// <summary>The warning from the years behind: the treasury fell at each of the last two years' openings, it stands no higher now
    /// than at this year's, and at that pace it runs out within <see cref="RuinYears"/> years. <paramref name="ends"/> are the treasury
    /// as the last years opened, oldest first (<see cref="TreasuryTrend"/>): the figures the top bar showed, so the warning names none
    /// the player did not see (docs/PERSONA_PLAYTEST.md B9).</summary>
    public static RuinWarning? Falling(IReadOnlyList<int> ends, int have, IEnumerable<(string what, int cost)> drains, int purse)
    {
        if (ends.Count < 3) return null;
        int a = ends[^3], b = ends[^2], c = ends[^1];
        if (!(a > b && b > c) || have > c) return null;   // a treasury that has risen since the year opened is not falling
        int pace = (a - c + 1) / 2;   // the fall a year, on average
        var warn = Ruin(-pace, have, drains, purse);
        if (warn == null) return null;
        string says = $"The treasury has fallen two years running, from {Money.Credits(a)} to {Money.Credits(b)} to {Money.Credits(c)}. "
            + (have - pace < 0 ? "At that pace it will not last the year." : $"At that pace it runs out within {Counted.Of(warn.Years + 1, "year")}.")
            + " Suits lost, answers that cost and raids are not in the yearly forecast; the Chronicle has each year's.";
        return warn with { Says = says };
    }

    /// <summary>The warning from the figures: the year's change, the treasury, what drains it, and the head's own purse. <paramref name="exact"/>,
    /// given, is the year's change to the single credit as the top bar shows it (<see cref="YearAhead.Exact"/>), and is the figure said.</summary>
    public static RuinWarning? Ruin(int net, int have, IEnumerable<(string what, int cost)> drains, int purse, long? exact = null)
    {
        if (exact is { } x) net = (int)Math.Floor(x / (double)Money.PerUnit);   // a year that loses 50 credits loses, in the books' hundreds
        if (net >= 0) return null;
        int years = have <= 0 ? 0 : have / -net;   // whole years the treasury lasts at this rate
        if (years >= RuinYears) return null;
        var top = drains.GroupBy(d => d.what).Select(g => (what: g.Key, cost: g.Sum(d => d.cost))).Where(d => d.cost > 0)
            .OrderByDescending(d => d.cost).ThenBy(d => d.what, StringComparer.Ordinal).Take(2).ToList();
        string when = have + net < 0 ? "The treasury will not last the year" : $"At this rate the treasury runs out within {Counted.Of(years + 1, "year")}";
        string says = $"{when}: the house pays out {(exact is { } e ? Money.Coin(-e) : Money.Credits(-net))} a year more than it takes in."
            + (top.Count > 0 ? " Most goes on " + string.Join(" and ", top.Select(d => $"{d.what} ({Money.Credits(d.cost)})")) + "." : "");
        var ways = new List<(string, string)>();
        foreach (var (what, _) in top)
            if (WayOut(what) is { } way && !ways.Contains(way)) ways.Add(way);
        if (purse > 0) ways.Add(($"Put your own purse into the treasury ({Money.Credits(purse)})", "house:purse"));
        ways.Add(("Sell what the house holds in store on the Exchange", "exchange"));
        ways.Add(("Borrow, under House, Purses and the will", "house:purse"));
        return new RuinWarning(net, years, says, ways.Take(2).ToList());
    }

    /// <summary>A way out that fits a drain, by the words the ledger and the outgoings use for it.</summary>
    public static (string text, string target)? WayOut(string drain)
    {
        string d = drain.ToLowerInvariant();
        if (d.Contains("household") || d.Contains("wage") || d.Contains("stipend")) return ("Let a retainer go, under House, Court", "house:court");
        if (d.Contains("allowance")) return ("Cut the family's allowances, under House, Purses and the will", "house:purse");
        if (d.Contains("tutor")) return ("End a tutor's lessons, under Dynasty, Upbringing", "dynasty:upbringing");
        if (d.StartsWith("building") || d.StartsWith("hastening") || d.Contains("gang")) return ("Pause what is being built, under Worlds", "planets");
        if (d.Contains("fleet") || d.Contains("hull") || d.Contains("fuel") || d.Contains("crew")) return ("Lay hulls up, under Military", "military");
        if (d.Contains("interest") || d.Contains("loan") || d.Contains("bond")) return ("Pay down what is owed, under House, Purses and the will", "house:purse");
        return null;
    }
}
