using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// An ambition won, once, and what the head wants next (the persona loop, round 2, B-19 and B-21: "The ambition is finished at 31 ... and
/// no new ambition is offered ('Every ambition achieved makes room for another', but nothing fills the room)"). The year an ambition is
/// first had is kept (<see cref="Record"/>, as the year opens), so it is announced once and stays won; from then the You window offers
/// three ambitions suited to what the head holds (<see cref="Offered"/>), the later ones of content/traits/traits.json among them, each
/// reckoned from what is already held. RNG-free; only <see cref="Record"/> writes, and only its own key.
/// </summary>
public static partial class OwnAim
{
    /// <summary>The later ambitions: offered once one is won, never drawn for a relative or chosen at creation (traits.json, "later").</summary>
    public const string HoldConsulship = "hold_the_consulship", MakeHouseFirst = "make_the_house_first", ActStands = "an_act_that_stands",
        WinInCommand = "win_a_battle_in_command", CommandTheReach = "command_the_reach", HoldWorlds = "hold_three_worlds",
        DoubleFortune = "double_the_fortune", RaiseHeir = "raise_an_heir", HoldManyWorlds = "hold_six_worlds", WinWar = "win_a_war";
    public static readonly string[] LaterIds = { HoldConsulship, MakeHouseFirst, ActStands, WinInCommand, CommandTheReach, HoldWorlds, DoubleFortune, RaiseHeir, HoldManyWorlds, WinWar };
    /// <summary>The years an Act must stand, and the worlds the house must hold (three, then six).</summary>
    public const int ActYears = 10, WorldsAt = 3, ManyWorldsAt = 6;
    /// <summary>The year the head set out after a later ambition (NextAmbitionCommand), for one that counts only what comes after it: a war
    /// won before is not the war the head set out to win.</summary>
    public static string FromKey(Character p, string ambition) => "aim_from:" + p.Id + ":" + ambition;
    /// <summary>How many ambitions are offered.</summary>
    public const int OfferCount = 3;

    /// <summary>The key the year an ambition was first had is kept under, for one head.</summary>
    public static string WonKey(Character p, string ambition) => "aim_won:" + p.Id + ":" + ambition;
    /// <summary>The year the head first had this ambition (0 for one had from the start), or null while it has never been had.</summary>
    public static int? WonIn(World w, Character p, string ambition) => w.WorldCounters.TryGetValue(WonKey(p, ambition), out int y) ? y : null;

    /// <summary>As the year opens (YearInBrief.Mark): the head's ambition, had for the first time in the year that ended, is kept as won in
    /// that year. It is not kept again.</summary>
    public static void Record(World w)
    {
        if (w.Protagonist is not { Alive: true } p || p.Ambition.Length == 0 || WonIn(w, p, p.Ambition) != null) return;
        if (For(w, p) is { Had: true }) w.WorldCounters[WonKey(p, p.Ambition)] = Math.Max(0, w.Turn - 1);
    }

    /// <summary>Whether the head's ambition is won and three others wait to be chosen: the alert "Choose what you want next".</summary>
    public static bool Choosing(World w) => w.Protagonist is { Alive: true } p && p.Ambition.Length > 0 && WonIn(w, p, p.Ambition) != null && Offered(w, p).Count > 0;

    /// <summary>Three ambitions for the head once theirs is won, suited to what they hold (after the Senate mastered: the consulship, the
    /// house First Citizen, an Act of their own standing ten years), none they have won and none already had, so the ladder of each starts
    /// from what is held. Empty while the ambition is not won.</summary>
    public static List<string> Offered(World w, Character p)
    {
        var offer = new List<string>();
        if (p.Ambition.Length == 0 || WonIn(w, p, p.Ambition) == null) return offer;
        bool military = p.CareerTrack == "military";
        IEnumerable<string> suited = p.Ambition switch
        {
            "master_the_senate" => new[] { HoldConsulship, MakeHouseFirst, ActStands },
            "command_a_fleet" or "earn_a_command" => new[] { WinInCommand, CommandTheReach, HoldWorlds },
            "amass_a_fortune" => new[] { DoubleFortune, "restore_house_fortunes", MakeHouseFirst },
            "restore_house_fortunes" => new[] { HoldWorlds, MakeHouseFirst, "amass_a_fortune" },
            "outshine_all_rivals" => new[] { military ? WinInCommand : "master_the_senate", MakeHouseFirst, RaiseHeir },
            "seize_the_throne" => new[] { MakeHouseFirst, HoldWorlds, RaiseHeir },
            "win_a_great_love" => new[] { RaiseHeir, "restore_house_fortunes", "outshine_all_rivals" },
            _ => Array.Empty<string>()
        };
        // and two with teeth before the purse and love, for a head who has had the rest (the veteran's playtest, D10: after First Citizen
        // only wealth and a great love were offered): six worlds, once three are held, and a war won from the year it is chosen
        var general = military ? new[] { WinInCommand, CommandTheReach, HoldWorlds, HoldManyWorlds, WinWar, MakeHouseFirst, RaiseHeir, DoubleFortune, "amass_a_fortune", "win_a_great_love" }
            : new[] { HoldConsulship, ActStands, MakeHouseFirst, HoldWorlds, HoldManyWorlds, WinWar, RaiseHeir, DoubleFortune, "amass_a_fortune", "win_a_great_love" };
        foreach (var id in suited.Concat(general))
        {
            if (offer.Count >= OfferCount) break;
            if (id == p.Ambition || offer.Contains(id) || WonIn(w, p, id) != null || (id == HoldConsulship && w.IsImperium)) continue;
            if (id == HoldManyWorlds && For(w, p, HoldWorlds) is not { Had: true }) continue;   // three first
            if (For(w, p, id) is not { Had: false }) continue;
            offer.Add(id);
        }
        return offer;
    }

    /// <summary>The later ambitions, reckoned as the first ones are: a figure from 0 to 100 that starts from what the head already holds.</summary>
    private static Aim? Later(World w, Character p, House house, string ambition, string wants)
    {
        switch (ambition)
        {
            case HoldConsulship:
            {
                bool held = w.Offices.Any(o => o.CharacterId == p.Id && o.OfficeId.StartsWith("consul", StringComparison.Ordinal)) || p.Flags.Any(f => f.StartsWith(AmbitionSystem.HeldPrefix + "consul", StringComparison.Ordinal));
                if (held) return new Aim(wants, 100, true, "You have held the consulship.", "", "senate:offices");
                int near = p.Cursus.Contains(LadderSystem.Praetor) ? 70 : p.Cursus.Contains(LadderSystem.Aedile) ? 45 : p.Cursus.Contains(LadderSystem.Quaestor) ? 25 : Math.Min(AmbitionSystem.SenateUnheard, p.CareerRank * 2 + p.Skill("oratory"));
                bool great = LadderSystem.Great(p) && !p.Cursus.Contains(LadderSystem.Praetor);   // one of great merit stands without the praetorship (docs/LADDER.md)
                if (great) near = Math.Max(near, 70);
                string from = great ? $"You are of great merit ({LadderSystem.Merit(p)}): you may stand for consul without having been praetor." : p.Cursus.Contains(LadderSystem.Praetor) ? "You have been praetor: the consulship is the next step." : p.Cursus.Contains(LadderSystem.Aedile) ? "You have been aedile; praetor comes before consul." : p.Cursus.Contains(LadderSystem.Quaestor) ? "You have been quaestor; aedile and praetor come before consul." : "You have held no office of the ladder yet.";
                // a house elected to the consulship sits out two terms, whoever stood for it: said here, not "stand at the next election" for ten
                // years in front of a greyed button (the persona round, the Paradox player)
                int term = w.Counter("consul_term:" + house.Id), next = w.Turn + ElectionSystem.CountIn(w);
                if (term > 0 && term + 2 * ElectionSystem.Every > next)
                    return new Aim(wants, near, false, $"{from} Your house was elected to the consulship at the count of year {term}, and may not stand again until the count of year {term + 2 * ElectionSystem.Every}.",
                        $"Wait for the count of year {term + 2 * ElectionSystem.Every}, and rise on the ladder meanwhile: under Senate, Offices.", "senate:offices");
                return new Aim(wants, near, false, $"{from} Quaestor counts 25, aedile 45, praetor (or great merit, {LadderSystem.GreatMerit}) 70; consul wins it.", "Stand for consul at the next election, or for the next office of the ladder: under Senate, Offices.", "senate:offices");
            }
            case MakeHouseFirst:
            {
                int rank = Progression.Title.RankOf(house.Title), at = AmbitionSystem.FirstCitizenRank;
                string first = Progression.Title.StyleOf(Progression.Title.Archduke, w.Era);
                if (rank >= at) return new Aim(wants, 100, true, $"The house is {first}, or higher.", "", "senate");
                return new Aim(wants, Math.Clamp(rank * 100 / at, 0, 99), false, $"The house stands at {Progression.Title.StyleOf(house.Title, w.Era)}, rung {rank} of the {at} to {first}.", "Petition for the next rank, under Senate: the outliner says when it is within reach.", "senate");
            }
            case ActStands:
            {
                var acts = w.Motions.Where(m => m.Resolved && m.Passed && !m.Vetoed && m.LawId.Length > 0 && m.ProposerHouseId == house.Id)
                    .Where(m => !w.Motions.Any(x => x.Resolved && x.Passed && !x.Vetoed && x.LawId == m.LawId && x.ResolvedTurn > m.ResolvedTurn)).ToList();
                int years = acts.Count == 0 ? 0 : acts.Max(m => w.Turn - m.ResolvedTurn);
                if (years >= ActYears) return new Aim(wants, 100, true, $"An Act your house moved has stood {Counted.Years(years)}.", "", "laws");
                if (acts.Count == 0) return new Aim(wants, 0, false, $"No Act your house moved stands now. One that stands {Counted.Years(ActYears)} wins it.", "Move an Act in the Senate: under Senate, Motions.", "senate:motions");
                return new Aim(wants, Math.Clamp(years * 100 / ActYears, 0, 99), false, $"An Act your house moved has stood {Counted.Years(years)} of the {ActYears}.", "Keep it: an Act the Senate overturns is no longer yours.", "laws");
            }
            case WinInCommand:
            {
                int won = WonInCommandCount(p);
                if (won > 0) return new Aim(wants, 100, true, won == 1 ? "You have won a battle in command." : $"You have won {Counted.Word(won)} battles in command.", "", "military");
                bool commands = LadderSystem.InCommand(w, p);
                return new Aim(wants, commands ? 50 : Math.Min(40, p.Skill("tactics") * 5), false, commands ? "You hold a command, and have not yet won a battle with it." : "You hold no command: a battle is won only in one.",
                    commands ? "Seek battle: a fleet that meets an enemy's fights it." : "Name yourself admiral of one of the house's fleets: under Military, Fleets.", "military");
            }
            case CommandTheReach:
            {
                bool now = w.Offices.Any(o => o.CharacterId == p.Id && o.OfficeId == AdmiralOffice), once = p.Flags.Contains(AmbitionSystem.HeldPrefix + AdmiralOffice);
                if (now || once) return new Aim(wants, 100, true, now ? "You are Admiral of the Reach." : "You have been Admiral of the Reach.", "", "senate:offices");
                return new Aim(wants, Math.Clamp(p.CareerRank * 15, 0, 90), false, "The Reach's fleet is commanded by its Admiral, an office the Senate fills from the Navy's ranks. Your rank in the Navy brings you nearer.",
                    "Stand for Admiral of the Reach when the office is open: under Senate, Offices.", "senate:offices");
            }
            case HoldWorlds:
            {
                int worlds = Goals.WorldsHeld(w, house.Id);
                if (worlds >= WorldsAt) return new Aim(wants, 100, true, $"The house holds {Counted.Worlds(worlds)}.", "", "galaxy");
                return new Aim(wants, Math.Clamp(worlds * 100 / WorldsAt, 0, 99), false, $"The house holds {Counted.Worlds(worlds)} of the {WorldsAt}.", "Win a world: by a grant petitioned for, by a marriage into a house with land, or by force.", "galaxy");
            }
            case HoldManyWorlds:
            {
                int worlds = Goals.WorldsHeld(w, house.Id);
                if (worlds >= ManyWorldsAt) return new Aim(wants, 100, true, $"The house holds {Counted.Worlds(worlds)}.", "", "galaxy");
                return new Aim(wants, Math.Clamp(worlds * 100 / ManyWorldsAt, 0, 99), false, $"The house holds {Counted.Worlds(worlds)} of the {ManyWorldsAt}.", "Win a world: by a grant petitioned for, by a marriage into a house with land, or by force.", "galaxy");
            }
            case WinWar:
            {
                // a war with another house of the Reach, ended since the head set out after this (or, before then, from this year), that
                // went the house's way: more worlds taken than lost, or ahead on the score with the worlds even (WarLedger.Outcome)
                int from = w.WorldCounters.TryGetValue(FromKey(p, WinWar), out int set) ? set : w.Turn;
                var won = w.PastWars.Where(x => x.Involves(house.Id) && x.EndedYear >= from && WarLedger.Outcome(x, house.Id) > 0).OrderBy(x => x.Ended).FirstOrDefault();
                if (won != null) return new Aim(wants, 100, true, $"The war with {(won.HouseA == house.Id ? won.NameB : won.NameA)} ended in year {won.EndedYear}, and went your house's way.", "", "military");
                // a war beyond the Reach counts when it was the house's: its own, or the Reach's that the house moved or fought in (the persona
                // round, the science fiction reader: "Winning the Reach's war beyond the rim, taking two worlds, does not count")
                var abroad = w.BeyondWars.Where(b => b.Ended > 0 && b.EndedYear >= from && InIt(b, house.Id))
                    .Where(b => b.Outcome > 0).OrderBy(b => b.Ended).FirstOrDefault();
                if (abroad != null) return new Aim(wants, 100, true, $"The war with {Counted.Mid(abroad.Name.Length > 0 ? abroad.Name : abroad.NationId)} beyond the Reach ended in year {abroad.EndedYear}, and was won, your house in it.", "", "military:beyond");
                var now = w.Wars.Where(x => x.Involves(house.Id) && x.Ended == 0).OrderByDescending(x => x.Lead(house.Id)).ThenBy(x => x.Since).FirstOrDefault();
                if (now == null && w.BeyondWars.Where(b => b.Ended == 0 && InIt(b, house.Id)).OrderBy(b => b.Since).FirstOrDefault() is { } there)
                    return new Aim(wants, there.ScoreReach > there.ScoreNation ? 60 : 25, false, $"The Reach is at war with {Counted.Mid(there.Name.Length > 0 ? there.Name : there.NationId)}, your house in it, the tally {there.ScoreReach} to {there.ScoreNation}.",
                        "End it ahead: win its battles and take its worlds, and the peace counts for your house.", "military:beyond");
                if (now == null) return new Aim(wants, 0, false, "The house is at war with no one. A war won counts from the year you set out after it: more worlds taken than lost, or ahead when the worlds are even.", "Make war on a house, under Houses, or answer one made on yours, and end it ahead.", "military");
                string them = w.House(now.Other(house.Id))?.Name ?? "the other house"; int lead = now.Lead(house.Id);
                return new Aim(wants, lead > 0 ? 60 : 25, false, $"The house is at war with {them}, the score {now.Score(house.Id)} to {now.Score(now.Other(house.Id))}{(lead > 0 ? ": ahead" : lead == 0 ? ": level" : ": behind")}.",
                    "End it ahead: take worlds, win battles, then make the peace.", "military");
            }
            case DoubleFortune:
            {
                int at = AmbitionSystem.FortuneAt * 2, near = Math.Clamp(WealthSystem.Made(w, p) * 100 / at, 0, 100);   // made, not moved (the newcomer's playtest, D3)
                return new Aim(wants, near, near >= 100, $"Your own purse holds {Money.Credits(p.Purse)}{FromTheTreasury(w, p)}; {Money.Show(at)} made is a fortune twice over. What you take from the treasury is not counted: it is the house's.", near >= 100 ? "" : MakeIt, "house:purse");
            }
            case RaiseHeir:
            {
                var heir = DynastySystem.FindHeir(w, p);
                bool blood = heir != null && (heir.FatherId == p.Id || heir.MotherId == p.Id);
                if (blood && heir!.Age >= DynastySystem.AgeOfMajority) return new Aim(wants, 100, true, $"{heir.Name}, your heir, is grown.", "", "dynasty");
                if (blood) return new Aim(wants, Math.Clamp(heir!.Age * 100 / DynastySystem.AgeOfMajority, 0, 99), false, $"{heir.Name}, your heir, is {heir.Age}; at {DynastySystem.AgeOfMajority} {Pronoun.He(heir)} {Pronoun.Is(heir)} grown.", "See to the upbringing: Dynasty, Upbringing.", "dynasty:upbringing");
                return new Aim(wants, 0, false, "No child of yours is your heir.", w.MarriageOf(p.Id) != null ? "A child of your marriage is the heir the law names." : "Marry: Dynasty, Marriages.", "dynasty:marriages");
            }
            default: return null;
        }
    }

    /// <summary>A war beyond the Reach the house was in: its own, or the Reach's that it moved in the Senate or sent its fleets to fight
    /// (not merely one whose nation stood on the map while the house kept out of it).</summary>
    private static bool InIt(BeyondWar b, string houseId) => b.WarOf.Length > 0 ? b.WarOf == houseId : b.Fought.ContainsKey(houseId) || b.MovedBy == houseId;
}
