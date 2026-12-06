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
public static class OwnAim
{
    public static Aim? For(World w, Character p)
    {
        var house = w.House(p.HouseId); if (house == null || p.Ambition.Length == 0) return null;
        string wants = AmbitionSystem.Wants(p.Ambition);
        switch (p.Ambition)
        {
            case "command_a_fleet":
            case "earn_a_command":
            {
                var mine = w.Fleets.Values.Where(f => f.AdmiralId == p.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
                if (mine != null) return new Aim(wants, 100, true, $"You command {mine.Name}.", "", "military");
                int near = Math.Min(60, p.CareerRank * 12 + p.Skill("tactics") * 4); bool any = w.Fleets.Values.Any(f => f.OwnerId == house.Id && f.LevyOf.Length == 0 && f.HiredFrom.Length == 0);
                // what keeps the head from a command, said where the step is, and Go there opening the list of who may be given a fleet,
                // the head on it (the playtest of 2026-12, C18: "Go there" led to the Military window, and no reason was given)
                string? barred = ChargeSystem.NoCommandSays(w, p, true) ?? TriumphSystem.HomeRefusal(w, p) ?? (CaesarSystem.Barred(w, p) ? "the Senate had you lay a command down" : null);
                return new Aim(wants, near, false, $"You command no fleet. Rank and skill at tactics bring it to {near} of 100 without one; a command is the rest.",
                    barred != null ? $"No command can be yours for now: {barred}." : any ? "Name yourself admiral of one of the house's fleets: under Military, Fleets, a fleet's Admiral, where your own name is on the list." : "The house has no fleet: raise hulls at a world with a shipyard, and take the command.",
                    barred == null && any ? "military:admiral" : "military");
            }
            case "amass_a_fortune":
            {
                int near = Math.Clamp(p.Purse * 100 / AmbitionSystem.FortuneAt, 0, 100);
                return new Aim(wants, near, near >= 100, $"Your own purse holds {Money.Credits(p.Purse)}; {Money.Show(AmbitionSystem.FortuneAt)} is a fortune. The house's treasury is not counted: it is the house's.",
                    near >= 100 ? "" : "Pay yourself an allowance from the treasury, or have a venture of the house settled on you.", "house:purse");
            }
            case "restore_house_fortunes":
            {
                // rich again is read from the house as it stands now: worth enough, and a world held, nothing owed and the treasury not below
                // nought; a house that has lost its last world, or is insolvent, is not restored however its worth is reckoned (docs/PERSONA_PLAYTEST.md, D3)
                int near = Math.Clamp(house.Wealth * 100 / AmbitionSystem.RestoredAt, 0, 100), worlds = Goals.WorldsHeld(w, house.Id);
                bool landless = worlds == 0, owes = house.Debt > 0, insolvent = house.Treasury.Credits < 0;
                bool had = near >= 100 && !landless && !owes && !insolvent;
                if (!had) near = Math.Min(near, 90);
                string but = landless ? " But the house holds no world." : owes ? $" But the house owes {Money.Credits(house.Debt)}." : insolvent ? " But the treasury is below nought." : "";
                return new Aim(wants, near, had, $"The house was worth {Money.Show(house.Wealth)} as the year opened; at {Money.Show(AmbitionSystem.RestoredAt)} it is rich again, if it holds a world and owes nothing. Its worth is its treasury, its stores, its worlds and its ventures, less what it owes.{but}",
                    had ? "" : landless ? "Win back a world: by a grant petitioned for, by a marriage into a house with land, or by force." : owes ? "Clear the house's debt: what is owed is taken straight off its worth."
                    : insolvent ? "Bring the treasury back above nought." : "Found or enlarge a venture, or build on a world: what yields is counted in the house's worth.", landless ? "galaxy" : "house:ledger");
            }
            case "master_the_senate" when w.IsImperium:
            {
                // under a throne the aim is the court's ladder, the throne's regard shown against each place (round 2, F-02)
                var (near, reached, next) = ImperialCourt.Rise(w, p); string ladder = ImperialCourt.LadderSays(w, p);
                var monarch = ImperialCourt.Monarch(w); int regard = ImperialCourt.Regard(w, p);
                string who = monarch != null ? ImperialCourt.Styled(w, monarch) : "The throne";
                if (next.Length == 0) return new Aim(wants, 100, true, reached == "the throne" ? $"You sit on the throne: there is no place at court above it. {ladder}" : $"You are {reached}: the top of the court's ladder. {ladder}", "", "houses");
                int at = ImperialCourt.Next(w, p)?.Regard ?? 0;
                string stands = (reached.Length == 0 ? $"You hold no place at court yet, {near} of 100." : $"You are {reached}: {near} of 100.")
                    + $" The next place is {next}, offered at the throne's regard of {Counted.Signed(at)}; {who} thinks {Counted.Signed(regard)} of you. {ladder}";
                string how = regard >= at ? $"{who} thinks well enough of you for {next}: it is offered at court, in a report of the year."
                    : $"Win the throne's favour to {Counted.Signed(at)}: vote for the throne's motions in the Senate, ask for an audience when it is offered, and serve it in its wars.";
                return new Aim(wants, near, false, stands, how, "houses");
            }
            case "master_the_senate":
            {
                // scored along the ladder, not had at the first office (persona playtest, round 1, C-16): the rung reached and the next
                var (near, reached, next) = AmbitionSystem.SenateRise(w, p);
                string ladder = "The ladder counts " + string.Join(", ", AmbitionSystem.SenateLadder.Select(x => $"{x.rung} {x.at}")) + ", which is the ambition had.";
                if (next.Length == 0) return new Aim(wants, 100, true, $"You lead your bench: the top of the ladder. {ladder}", "", "senate");
                string stands = reached.Length == 0 ? $"You have not yet reached the first rung, {next}: rank in your service and skill at oratory bring it to {near} of 100. {ladder}"
                    : $"You have reached {reached}: {near} of 100. The next rung is {next}. {ladder}";
                string how = next switch
                {
                    "quaestor" or "aedile" or "praetor" => $"Stand for {next} at the next count: the ladder is under Senate, Offices.",
                    "consul" => "Stand for consul at the next election: the consulship is under Senate, Offices.",
                    "leader of your bench" => "Lead your bench: ask it to choose its leader, under Senate, Offices and parties, when it thinks better of you than of the one who leads it.",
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
            default: return null;
        }
    }
}
