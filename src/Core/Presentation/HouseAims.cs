using Praetoria.Core.Data;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// An aim for each head (docs/GOALS.md, "An aim for each head"; docs/QOL_PLAYTEST.md, item 19). The start's own goal speaks for its first
/// head's first ten years; after it, two long games found no aim at all. Now, in the spirit of Imperator's missions, each head is given an
/// aim fitting the house as it stands when the start's goal ends (it is met, or its head dies), and a new one each time an aim is met: a
/// line to secure, money to mend, land to win, a seat to take, a rank to rise to, a name to make in arms, or, failing those, a house to leave
/// greater than it was found. Which fits is read in that order from the world, the aims this head has met left out. What the house stood at
/// when the aim was chosen is kept (<see cref="HouseAim.Base"/>), so its steps measure this head's own years.
/// <see cref="Tick"/>, at the year's end, is the one place that writes; the rest reads. Nothing in the rules reads it. RNG-free.
/// </summary>
public static class HouseAims
{
    public const string Line = "line", Mend = "money", Land = "land", Seat = "seat", Rise = "rank", Arms = "arms", Grow = "grow";
    /// <summary>The order in which aims are weighed: the first that fits the house, and has not been met by this head, is chosen.</summary>
    public static readonly string[] Order = { Land, Mend, Line, Seat, Arms, Rise, Grow };
    /// <summary>The treasury under which money is the house's first want, in the hundreds the books are kept in (2,000 credits).</summary>
    public const int ShortAt = 20;

    /// <summary>At the year's end, after the deaths: a head whose start's goal is over (or who began without one, after the first
    /// generation) is given an aim if they have none, and the next once theirs is met.</summary>
    public static void Tick(World w, ContentDatabase content)
    {
        if (w.InAcademy || w.IsDynastyDead || w.Start.Length == 0 || w.Protagonist is not { Alive: true } p || w.House(p.HouseId) is not { } house) return;
        var start = Goals.Start(w, content, p, house);
        if (start is { Reached: false, Was: "" }) return;   // the start's own goal stands while it is under way
        if (start == null && w.Counter("generation") < 1) return;   // a start without a goal: the first head follows the ambition, as before
        var aim = w.Aim;
        if (aim != null && aim.HeadId == p.Id)
        {
            if (For(w, content, p, house, aim) is not { Reached: true } g) return;   // under way
            string met = aim.Id; aim.Done.Add(met); aim.MetTurn = w.Turn; aim.MetTitle = g.Title;
            w.Log($"{p.Name} had done what {Pronoun.He(p)} set out to do for {house.Name}: {char.ToLowerInvariant(g.Title[0])}{g.Title[1..]}.");
            var next = Choose(w, p, house, aim.Done);
            next.Done = aim.Done; next.MetTurn = aim.MetTurn; next.MetTitle = aim.MetTitle; w.Aim = next;
            AimPayoff.Pay(w, house, p, met, g.Title);   // what the house is known for from now on, and the scene the next year opens on
            return;
        }
        bool first = w.Aim == null; w.Aim = Choose(w, p, house, Array.Empty<string>());
        if (first && start is { Reached: true }) AimPayoff.Pay(w, house, p, w.Start, start.Title);   // the start's own goal, met
    }

    /// <summary>The aim that fits the house as it stands, the ones named left out, with what the house stands at now.</summary>
    public static HouseAim Choose(World w, Character p, House house, IEnumerable<string> notThese)
    {
        var skip = notThese.ToHashSet();
        return Fresh(w, p, house, Order.FirstOrDefault(a => !skip.Contains(a) && Fits(w, p, house, a)) ?? Grow);
    }

    /// <summary>An aim begun now, with what the house stands at.</summary>
    public static HouseAim Fresh(World w, Character p, House house, string id)
    {
        return new HouseAim
        {
            Id = id, HeadId = p.Id, Since = w.Turn,
            Base = new Dictionary<string, int>
            {
                ["worlds"] = Goals.WorldsHeld(w, house.Id), ["rank"] = Title.RankOf(house.Title), ["wealth"] = house.Wealth, ["legitimacy"] = house.Legitimacy,
                ["treasury"] = house.Treasury.Credits, ["career"] = p.CareerRank,
                ["hulls"] = AimPayoff.HullsOf(w, house), ["victories"] = AimPayoff.VictoriesOf(w, house), ["ventures"] = w.BusinessesOf(house.Id).Count()
            }
        };
    }

    /// <summary>Whether an aim fits the house as it stands.</summary>
    public static bool Fits(World w, Character p, House house, string id)
    {
        var heir = DynastySystem.FindHeir(w, p);
        return id switch
        {
            Land => Goals.WorldsHeld(w, house.Id) == 0,
            Mend => house.Debt > 0 || house.Treasury.Credits < ShortAt,
            Line => heir == null || (heir.Age >= DynastySystem.AgeOfMajority && DynastySystem.Spouse(w, heir) == null) || DynastySystem.Line(w, p).Count < 2,
            Seat => !OrderSystem.Seated(w, house),
            Arms => p.CareerTrack == "military" && !w.Fleets.Values.Any(f => f.AdmiralId == p.Id),
            Rise => Title.RankOf(house.Title) < Title.RankOf(Title.Archduke),
            _ => true
        };
    }

    /// <summary>The aim as the plate shows it: its steps read from the world against what the house stood at when it was chosen.</summary>
    public static Goal? For(World w, ContentDatabase content, Character p, House house, HouseAim aim)
    {
        int Base(string k, int otherwise = 0) => aim.Base.TryGetValue(k, out int v) ? v : otherwise;
        var steps = new List<GoalStep>(); string title, why;
        var heir = DynastySystem.FindHeir(w, p);
        bool office = ImperialCourt.HoldsOffice(w, p);   // a place at court counts under a throne (round 3)
        int worlds = Goals.WorldsHeld(w, house.Id);
        switch (aim.Id)
        {
            case AimPayoff.Realm or AimPayoff.Fortune or AimPayoff.Feared or AimPayoff.Law or AimPayoff.Blood:
                (title, why, steps) = AimPayoff.Steps(w, content, p, house, aim); break;
            case Line:
            {
                title = "Secure the line";
                why = heir == null ? "Nobody stands to take the house after you." : DynastySystem.Spouse(w, heir) == null && heir.Age >= DynastySystem.AgeOfMajority ? $"{heir.Name}, your heir, is not married, and the line behind {Pronoun.Him(heir)} is thin."
                    : "The line behind your heir is thin. A house whose next head is not sure is a prize for its neighbours, and for its own kin.";
                steps.Add(Goals.NameHeirStep(w, house, heir));
                steps.Add(new GoalStep("See your heir married", heir != null && DynastySystem.Spouse(w, heir) != null,
                    heir == null ? "There is no heir." : DynastySystem.Spouse(w, heir) is { } sp ? $"{heir.Name} is married to {sp.Name}." : $"{heir.Name} is not married.", "dynasty:marriages"));
                int line = DynastySystem.Line(w, p).Count;
                steps.Add(new GoalStep("Have a second in the line after your heir", line >= 2, line >= 2 ? $"{line} of the house stand in the line." : "Only your heir stands in the line, or nobody.", "dynasty"));
                bool placed = heir != null && (heir.CareerRank >= 3 || w.Offices.Any(o => o.CharacterId == heir.Id) || w.Magistrates.Any(m => m.CharacterId == heir.Id));
                steps.Add(new GoalStep("Give your heir a place: a rank of 3 in a service, or an office", placed, heir == null ? "There is no heir." : $"{heir.Name} holds a rank of {heir.CareerRank}.", "dynasty"));
                break;
            }
            case Mend:
            {
                title = "Mend the house's money";
                why = house.Debt > 0 ? "The house is in debt, and a house in debt answers to its lenders before its own needs." : "The treasury is thin. A thin treasury cannot meet a bad year, a war or a suit.";
                int want = Math.Max(ShortAt * 2, Base("treasury") * 2), worth = Math.Max(Base("wealth") * 5 / 4, Base("wealth") + 20);
                steps.Add(new GoalStep("Clear the house's debts", house.Debt <= 0, house.Debt > 0 ? $"The house owes {Money.Credits(house.Debt)}." : "The house owes nothing.", "house:purse"));
                steps.Add(new GoalStep($"Raise the treasury to {Money.Credits(want)}", house.Treasury.Credits >= want, $"The treasury holds {Money.HeldCredits(house.Treasury)}.", "house:ledger"));
                steps.Add(new GoalStep($"Raise the house's worth to {Money.Credits(worth)}", house.Wealth >= worth, $"The house was worth {Money.Credits(house.Wealth)} as the year opened, the figure the aim is judged on.", "house:ledger"));
                break;
            }
            case Land:
            {
                title = "Win land for the house";
                why = "The house holds no world of its own. Land is what a house is measured by: its yields, its levies and its rank.";
                steps.Add(new GoalStep("Hold a world of the house's own", worlds >= 1, $"The house holds {Counted.Worlds(worlds)}. A grant can be petitioned for, a world bought, or one taken.", "planets"));
                bool governed = w.HoldingsOf(house.Id).Any(h => h.IsPlanet && w.Char(h.GovernorId) is { Alive: true });
                steps.Add(new GoalStep("Name a governor to it", governed, governed ? "A world of the house has its governor." : "A world with no governor goes ungoverned.", "house:estate"));
                steps.Add(new GoalStep("Hold a second world", worlds >= 2, $"The house holds {Counted.Worlds(worlds)}.", "planets"));
                break;
            }
            case Seat:
            {
                title = "Win a voice in the Senate";
                why = "The house votes with its seats, but has no voice: it may not move a motion, and is heard in the chamber only through a patron.";
                bool notable = OrderSystem.All.Any(o => OrderSystem.Tier(house, o) >= 1); bool seated = OrderSystem.Seated(w, house);
                steps.Add(new GoalStep("Make the house notable in an order", notable || seated, $"Its best standing is {OrderSystem.All.Max(o => house.Order(o))} of the {OrderSystem.NotableAt} that makes a house notable.", "senate:orders"));
                steps.Add(new GoalStep("Win the house a voice in the Senate", seated, seated ? "The house has a voice in the Senate." : $"A voice comes by {SenateSystem.VoiceNeeds(w, content.Titles, content.Careers)}. Senate, Orders.", "senate:orders"));
                steps.Add(new GoalStep(ImperialCourt.OfficeStep(w, ofTheReach: true), office, ImperialCourt.OfficeSays(w, p, onTheLadder: true), w.IsImperium ? "houses" : "senate:ladder"));
                break;
            }
            case Arms:
            {
                title = "Make a name in arms";
                why = "You are an officer with no command. A house of arms is made by its victories.";
                int want = Math.Max(Base("career") + 1, 3);
                string Rank(int r) => content.Careers.RankName(p.CareerTrack, r, w.Era) ?? $"a rank of {r}";
                var fleet = w.Fleets.Values.Where(f => f.AdmiralId == p.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
                bool command = fleet != null || w.Service.Any(s => s.CommanderId == p.Id);
                steps.Add(command ? new GoalStep("Command a fleet", true, fleet != null ? $"You command {fleet.Name}." : "You hold a command by service.", "military") : Goals.CommandStep(w, content, p));
                int won = p.Life?.Deeds.Count(d => d.Kind == "victory") ?? 0;
                steps.Add(new GoalStep("Win a battle", won > 0, won > 0 ? $"You have won {Counted.Of(won, "battle")}." : Goals.NoBattleYet(w, p), Goals.AtWarNow(w, p) ? "military" : "houses"));
                steps.Add(new GoalStep($"Rise to {Rank(want)}", p.CareerRank >= want, $"You are {Rank(p.CareerRank)}.", "character"));
                break;
            }
            case Rise:
            {
                title = "Raise the house a rank";
                why = "The house is settled. The next rung is how a house is remembered.";
                int rank = Title.RankOf(house.Title), from = Base("rank"), legit = Math.Min(100, Base("legitimacy") + 10);
                string next = content.Titles.NameOf(Title.OfRank(Math.Max(1, from + 1)), w.Era);
                steps.Add(new GoalStep($"Raise the house's legitimacy to {legit}", house.Legitimacy >= legit || rank > from, $"It stands at {house.Legitimacy}.", "house"));
                steps.Add(new GoalStep(ImperialCourt.OfficeStep(w), office || rank > from, ImperialCourt.OfficeSays(w, p), w.IsImperium ? "houses" : "senate"));
                steps.Add(new GoalStep($"Raise the house to {next}", rank > from, $"The house is {content.Titles.NameOf(house.Title, w.Era)}.", "senate"));
                break;
            }
            default:
            {
                title = "Leave the house greater than you found it";
                why = "The house has what it needs. What a head is remembered for is what the next one is given.";
                int worth = Math.Max(Base("wealth") * 3 / 2, Base("wealth") + 30), legit = Math.Min(100, Base("legitimacy") + 10);
                steps.Add(new GoalStep($"Raise the house's worth to {Money.Credits(worth)}", house.Wealth >= worth, $"The house was worth {Money.Credits(house.Wealth)} as the year opened, the figure the aim is judged on.", "house:ledger"));
                steps.Add(new GoalStep("Hold one world more than you were left", worlds > Base("worlds"), $"The house holds {Counted.Worlds(worlds)}; it was left {Counted.Worlds(Base("worlds"))}.", "planets"));
                steps.Add(new GoalStep($"Raise the house's legitimacy to {legit}", house.Legitimacy >= legit, $"It stands at {house.Legitimacy}.", "house"));
                break;
            }
        }
        bool reached = steps.All(s => s.Done);
        return new Goal("aim", title, $"{why} Met, it brings the house {AimPayoff.GainSays(aim.Id)} every year.", steps, steps.Count == 0 ? 0 : steps.Count(s => s.Done) * 100 / steps.Count, reached, reached ? $"{title}: done." : "", null)
            { AimYear = Math.Max(1, w.Turn - aim.Since) };   // chosen as a year ends: the year after is its first
    }

    /// <summary>Whether the head's own ambition pulls against what the house is after: a purse of one's own filled from a treasury the
    /// house's aim wants kept.</summary>
    public static bool PullsAgainst(string ambition, string aim) => ambition == "amass_a_fortune" && aim is Mend or "the_new_man" or "the_fallen_house";
}
