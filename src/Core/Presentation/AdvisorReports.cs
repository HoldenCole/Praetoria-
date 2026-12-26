using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

public sealed record AdvisorReport(string Seat, string? AdvisorName, string Line, bool Warning)
{
    /// <summary>The post of the house's council this seat is (HouseholdSystem.Roles), and whether the head has given it to anybody.</summary>
    public string Role { get; init; } = "";
    public bool Vacant { get; init; }
    public string? AdvisorId { get; init; }
    /// <summary>Something that wants doing now, and can be: the only thing a seat says beside the map (the owner, 2026-11-22: the
    /// council is not to be on the screen all the time). A standing worry, such as a neighbour with a larger fleet, is a
    /// <see cref="Warning"/> on the council's own page and no more.</summary>
    public bool Urgent { get; init; }
}

/// <summary>
/// The advisor briefing (GDD §3 "information is filtered", §6 one advisor per pillar). Six seats: Steward, Admiral and
/// Chancellor, each filled by whoever the head has given the post, or failing that by the ablest relative of the matching
/// service; and Spymaster, Envoy and Advocate, which speak only for what they see and stand empty until somebody is named
/// (docs/HOUSEHOLD.md, "The council"). Each speaks one line a turn about its pillar. The council is not on the screen all
/// the time: a seat is shown beside the map only when it warns. The Admiral's line is built from the house's <em>intel</em>, not the truth, so it is biased
/// exactly as the GDD wants: confident when the picture is fresh, hedged when it is stale, wrong when it is wrong.
/// </summary>
public static class AdvisorReports
{
    /// <param name="ahead">The year ahead of the player's house, the top bar's figures, where the caller has it; without it the
    /// marshal reckons the same helium-3 from the ledger and the fleets' fuel.</param>
    /// <param name="economy">The year's economy, where the caller has it: the steward's rank in wealth is then the House header's,
    /// the house's worth as it stands now against the others' as the year opened (round 4, the newcomer: "27th in wealth" beside "8th Richest").</param>
    public static IReadOnlyList<AdvisorReport> Build(World w, ContentDatabase content, YearAhead? ahead = null, Economy? economy = null)
    {
        var list = new List<AdvisorReport>();
        var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null;
        if (p == null || house == null) return list;

        /* a seat at the council is whoever the head has given that work to (House, the Household: the Steward and the Marshal). Where
           nobody has been named, it is the ablest grown relative of that service who will serve: one who defies the head does not
           speak for the house (docs/PLAYTHROUGH.md, Easy, N40 and F73) */
        Character? Seat(string track)
        {
            string duty = track == "stewardship" ? HouseholdSystem.Steward : track == "military" ? HouseholdSystem.Marshal : HouseholdSystem.Chancellor;
            if (duty.Length > 0 && house.Duty(duty) is { } d && w.Char(d.HolderId) is { Alive: true } named) return named;
            return w.LivingCharacters().Where(c => c.HouseId == house.Id && c.CareerTrack == track && c.Id != p.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(FamilySystem.DefiantFlag))
                .OrderByDescending(c => c.CareerRank).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()
                ?? (p.CareerTrack == track ? p : null);
        }

        // Steward — the domain
        var steward = Seat("stewardship");
        var t = house.Treasury;
        int upkeepHint = w.HoldingsOf(house.Id).Count();
        string stewardLine = upkeepHint == 0 ? $"We hold no land. Until a {(w.IsImperium ? "fief" : "world")} is won, granted or married into, the house lives on what it has banked: {Money.Held(t)} credits."
            : t.Credits < 0 ? $"We are insolvent: {Money.Held(t)} credits. Until the ledger turns, unrest climbs on every populated world."
            : t.Credits < 5 ? $"The coffers are thin: {Money.Held(t)} credits. One bad season and we are at the bankers' door."
            : w.Sieges.Values.Any(s => w.Holding(s.HoldingId)?.OwnerId == house.Id) ? "A world of ours is under blockade, and only half its yield gets through to us."
            : house.Debt > 0 ? $"We owe {Money.Credits(house.Debt)}{(house.LenderId.Length > 0 ? $" to the bank of {w.House(house.LenderId)?.Name}" : "")}, and {(EdictSystem.Stay(w) is { } stay ? $"nothing falls due while {EdictSystem.Lower(stay.Name)} stands, until year {stay.Until}" : "the instalments fall due each year")}. We have {Money.Held(t)} credits banked."
            : w.HoldingsOf(house.Id).Any(h => h.IsPlanet && h.Prosperity < 35) ? $"{w.HoldingsOf(house.Id).Where(h => h.IsPlanet && h.Prosperity < 35).OrderBy(h => h.Prosperity).First().Name} is in a poor way, and money spent there would lift it. We have {Money.Held(t)} credits banked."
            : $"The domain yields. We have {Money.Held(t)} credits banked, {t.Materials} materials and {t.Manpower} manpower, and stand {OverTime.Ordinal(OverTime.WorthNow(w, content, economy).Rank)} in wealth among {TheHouses.Count(w)} houses. {(house.TaxPolicy switch { "harsh" => "We take harsh dues.", "lenient" => "We take lenient dues.", _ => "We take the customary dues." })}";
        list.Add(new AdvisorReport("Steward", steward?.Name, stewardLine, t.Credits < 5) { Role = HouseholdSystem.Steward, Vacant = house.Duty(HouseholdSystem.Steward) == null, AdvisorId = steward?.Id, Urgent = t.Credits < 0 || (upkeepHint > 0 && t.Credits < 5) });

        // Admiral — from intel, not truth (GDD §19 mixed visibility)
        var admiral = Seat("military");
        int ours = FleetSystem.StrengthOf(w, house.Id);
        var seen = GalaxyProjection.Fleets(w).Where(f => !f.IsPlayer).ToList();
        var biggest = seen.GroupBy(f => f.OwnerHouseName).Select(g => (name: g.Key, hulls: g.Sum(f => f.Strength), conf: (int)g.Average(f => f.Confidence))).OrderByDescending(x => x.hulls).FirstOrDefault();
        int laidUpHulls = w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.LaidUp).Sum(f => f.Strength);
        string admiralLine = ours == 0 && laidUpHulls > 0 ? $"Not one hull in commission: {Counted.Hulls(laidUpHulls)} {(laidUpHulls == 1 ? "lies" : "lie")} laid up, with no crews aboard. Until they are put back in commission, any house with a squadron can dictate to us."
            : ours == 0 ? "We keep no ships. Any house with a squadron can dictate to us."
            : biggest.name == null ? $"We field {Counted.Hulls(ours)}. Of the rivals' fleets, no reliable picture."
            : $"We field {Counted.Hulls(ours)}. {biggest.name} is reported at {(biggest.conf >= 90 ? "" : "perhaps ")}{biggest.hulls}{(biggest.conf < 60 ? ", but the report is old: trust it lightly" : "")}.";
        var enemies = w.EnemiesOf(house.Id).Select(e => w.House(e)?.Name ?? e).ToList();
        if (enemies.Count > 0) admiralLine += $" We are at war with {string.Join(", ", enemies)}.";
        bool dryTanks = FleetSystem.DryTanks(w, house.Id);   /* only a fleet the house fuels is held by dry tanks (round 2, I-01) */
        if (dryTanks) admiralLine += " The tanks are dry. No fleet of ours sails until we find helium-3, from a skimmer, the exchange or the open market.";
        else if (ours >= 2 && Helium3Outlook(w, content, house, ahead) is { Years: >= 0 and <= 2 } fuel)
            admiralLine += $" The tanks hold {fuel.InTanks} helium-3 and run {-fuel.Net} short a year: {(fuel.Years == 0 ? "dry within the year" : fuel.Years == 1 ? "dry in a year" : "two years at most")}. Buy or skim.";
        list.Add(new AdvisorReport("Admiral", admiral?.Name, admiralLine, enemies.Count > 0 || (biggest.name != null && biggest.hulls > ours * 2)) { Role = HouseholdSystem.Marshal, Vacant = house.Duty(HouseholdSystem.Marshal) == null, AdvisorId = admiral?.Id, Urgent = dryTanks || (ours == 0 && enemies.Count > 0) });

        // Chancellor — standing and the realm
        var chancellor = Seat("law");
        int inst = w.Counter("title_instability"), pressure = w.Counter("coalition_pressure");
        string chanLine = w.HasFlag("motion_against_me") ? "There is a motion against our house on the Senate's docket, and it is voted at the session's end. Whip the benches, or answer it from the floor."
            : w.HasFlag("embargoed") ? "The Senate's embargo closes the exchanges to us. Our factors sell at half price, and the open market will not deal with us at all."
            : inst > 0 ? Outstrips(w, content.Titles.NameOf(house.Title, w.Era), inst)   // not "our clients grumble" of a house with none (round 3)
            : pressure >= 3 ? "The other houses are drawing together against us. We have risen faster than they like."
            : w.Crises.Count > 0 ? $"The Reach is in crisis: {string.Join(", ", w.Crises.Keys.Select(k => content.Crises.FirstOrDefault(d => d.Id == k)?.Name ?? k))}. There may be something we can do to damp it."
            : p.Flags.Contains(DynastySystem.ParvenuFlag) ? "The old families look down on us still. Coin will not change that; standing will."
            : house.Legitimacy < 20 ? $"We have hardly any standing to speak of: legitimacy {house.Legitimacy}. Nobody is moving against us, which is all I can say for it."
            : house.Legitimacy < 45 ? $"Our standing is thin, at legitimacy {house.Legitimacy}. It would not bear much weight."
            : $"Our standing is sound, at legitimacy {house.Legitimacy}.";   // no claim that the chamber is quiet: it may not be (round 3)
        if (w.Motions.Any(m => m.Open && m.ProposerHouseId == house.Id)) chanLine += " Our own motion is on the docket.";
        else if (w.Motions.Any(x => x.Open && x.ProposedTurn < w.Turn && !x.Votes.ContainsKey(house.Id))) chanLine += " A motion is voted this session, and we have not yet declared our vote.";
        else if (w.HasFlag("petition_open")) chanLine += " An estate is petitioning the Senate. Turned away, it will remember every house in the chamber.";
        else if (w.HasFlag("motion_open") && !w.HasFlag("motion_against_me")) chanLine += " A motion is before the Senate, and our vote carries weight.";
        list.Add(new AdvisorReport("Chancellor", chancellor?.Name, chanLine, inst > 0 || pressure >= 3 || w.Crises.Count > 0 || w.HasFlag("motion_against_me") || w.HasFlag("embargoed")) { Role = HouseholdSystem.Chancellor, Vacant = house.Duty(HouseholdSystem.Chancellor) == null, AdvisorId = chancellor?.Id, Urgent = w.HasFlag("motion_against_me") || w.HasFlag("embargoed") });

        // The three that follow speak only if somebody holds the post: nobody keeps watch, calls or pleads for a house by default.
        Character? Post(string role) => house.Duty(role) is { } pd && w.Char(pd.HolderId) is { Alive: true } named ? named : null;

        // Spymaster — what the house knows of the others, and how old it is
        var spy = Post(HouseholdSystem.Spymaster);
        int stale = seen.Count(f => f.Confidence < 50), atWarStale = seen.Count(f => f.Confidence < 50 && w.AtWar(house.Id, f.OwnerHouseId));
        string spyLine = spy == null ? (seen.Count == 0 ? "Nobody keeps watch for the house, and we have no report of any fleet but our own." : $"Nobody keeps watch for the house. Of the {Counted.Fleets(seen.Count)} we have reports of, {Counted.NoneOr(stale)} {Counted.Are(stale)} old.")
            : atWarStale > 0 ? $"Our reports on {Counted.Fleets(atWarStale)} of a house we are at war with are old. Set me to watch that house, and you will have them exact."
            : house.Duty(HouseholdSystem.Spymaster)!.LastReport.Length > 0 ? house.Duty(HouseholdSystem.Spymaster)!.LastReport
            : "The watch is set. The first reports come when the year turns.";
        list.Add(new AdvisorReport("Spymaster", spy?.Name, spyLine, atWarStale > 0) { Role = HouseholdSystem.Spymaster, Vacant = spy == null, AdvisorId = spy?.Id, Urgent = atWarStale > 0 && spy != null });

        // Envoy — who thinks ill of the head
        var envoy = Post(HouseholdSystem.Envoy);
        var coldest = HouseholdSystem.EnvoyChoice(w, house, p); var coldHead = coldest != null ? Economy.HeadOf(w, coldest) : null; int cold = coldHead != null ? Opinion.Of(w, coldHead.Id, p.Id) : 0;
        int illWishers = TheHouses.Of(w).Count(h => h.Id != house.Id && Economy.HeadOf(w, h) is { } oh && Opinion.Of(w, oh.Id, p.Id) <= -30);
        string envoyLine = coldest == null ? "There is no house to call on."
            : (cold <= -30 ? $"{coldHead!.Name} of {coldest.Name} thinks worst of you ({Regard.Signed(cold)}){(illWishers > 1 ? $", and {Counted.Houses(illWishers - 1)} more {(illWishers == 2 ? "thinks" : "think")} ill of you" : "")}." : $"No head of a house thinks very ill of you. The coolest is {coldHead!.Name} of {coldest.Name}, who {Regard.Thinks(cold)} ({Regard.Signed(cold)}).")
              + (envoy == null ? (cold <= -30 ? $" We have no envoy to call on {Pronoun.Him(coldHead!)}." : " We have no envoy, so nobody calls on the other houses for us.")   // round 4: "Nobody calls on anybody for the house"
                 : house.Duty(HouseholdSystem.Envoy)!.LastReport.Length > 0 ? " " + house.Duty(HouseholdSystem.Envoy)!.LastReport : "");
        list.Add(new AdvisorReport("Envoy", envoy?.Name, envoyLine, cold <= -50 && envoy == null) { Role = HouseholdSystem.Envoy, Vacant = envoy == null, AdvisorId = envoy?.Id });

        // Advocate — the suits that name the house
        var advocate = Post(HouseholdSystem.Advocate);
        var suits = LadderSystem.SuitsNaming(w, house.Id); int unpleaded = suits.Count(b => w.Char(b.AdvocateId) is not { Alive: true }), stake = suits.Sum(b => LadderSystem.StakeOf(b));
        var charged = LadderSystem.ChargesOn(w, house.Id); int unanswered = charged.Count(c => LadderSystem.PleaderOf(w, c) == null);
        string chargeLine = charged.Count == 0 ? "" : $" {Counted.Of(charged.Count, "charge")} against the house's people {(charged.Count == 1 ? "waits" : "wait")} to be heard" + (unanswered == 0 ? "." : advocate == null ? $", and {unanswered} {(unanswered == 1 ? "has" : "have")} nobody to answer {(unanswered == 1 ? "it" : "them")}." : $", and {unanswered} will be taken up when the year turns.");
        string advLine = suits.Count == 0 ? (advocate == null ? "No suit names the house. Nobody is retained to plead for it." : "No suit names the house.") + chargeLine
            : $"{Counted.Of(suits.Count, "suit")} {(suits.Count == 1 ? "names" : "name")} the house, and {Money.Credits(stake)} turn on {(suits.Count == 1 ? "it" : "them")}. "
              + (unpleaded == 0 ? "Each has somebody to plead it." : advocate == null ? $"{unpleaded} {(unpleaded == 1 ? "has" : "have")} nobody to plead {(unpleaded == 1 ? "it" : "them")}: send someone, or come to terms." : $"{unpleaded} will be taken up when the year turns.") + chargeLine;
        list.Add(new AdvisorReport("Advocate", advocate?.Name, advLine, unpleaded > 0 && advocate == null) { Role = HouseholdSystem.Advocate, Vacant = advocate == null, AdvisorId = advocate?.Id, Urgent = unpleaded > 0 && advocate == null });
        return list;
    }

    /// <summary>The chancellor on a rank held above the house's standing, by how long it has been so and which way it moved (round 4: "Our
    /// rank of Proconsul outstrips our standing by 2" fifteen years of forty, word for word): the first year as it is, then "still", the
    /// year running, and whether the gap grew or closed; the first year of a second run says "again".</summary>
    public static string Outstrips(World w, string rank, int inst)
    {
        int since = w.WorldCounters.TryGetValue(ProgressionSystem.InstabilitySinceKey, out int y) ? y : w.Turn, years = Math.Max(0, w.Turn - since);
        int was = w.Counter(ProgressionSystem.InstabilityWasKey), runs = w.Counter(ProgressionSystem.InstabilityTimesKey);
        string running = $"the {Counted.Nth(years + 1)} year running";
        if (years == 0) return runs <= 1 ? $"Our rank of {rank} outstrips our standing by {inst}. The other houses talk of it, and our rivals are keeping count."
            : runs == 2 ? $"Our standing has fallen short of our rank of {rank} again, by {inst}. The houses remember the last time."
            : runs % 2 == 1 ? $"For the {Counted.Nth(runs)} time our standing has slipped below our rank of {rank}, by {inst}. The houses have begun to expect it."
            : $"Our standing is short of our rank of {rank} once more, by {inst}. It comes and goes, and the houses have noticed that too.";
        if (was > 0 && inst > was) return $"Our standing has slipped further behind our rank of {rank}: {inst} short now, {running}. The talk is louder this year.";
        if (was > 0 && inst < was) return $"Our standing is closing on our rank of {rank}: {inst} short now, {running}. Another good year would end the talk.";
        return years % 2 == 1 ? $"Our standing is still {inst} short of our rank of {rank}, {running}. The houses have stopped talking of it and started counting."
            : $"Our rank of {rank} still outstrips our standing by {inst}, {running}. Nobody in the chamber has forgotten it.";
    }

    /// <summary>What the coming year adds to the house's helium-3 or takes from it, what the skimmers bring up less what the fleets
    /// burn: the top bar's figure (<see cref="YearAhead.Net"/>). The marshal warns of dry tanks only when it is short, so he does not
    /// say "two years at most" of tanks the top bar shows filling (docs/PERSONA_PLAYTEST.md B9).</summary>
    /// <summary>The year ahead's helium-3 split as the fuel outlook says it: what comes up, what standing orders buy or sell, and the rest,
    /// the fleets' fuel left out (<see cref="YearAhead.Helium3Flow"/>).</summary>
    public static FleetSystem.FuelFlow Helium3Flow(World w, ContentDatabase content, House house, YearAhead? ahead = null) =>
        (ahead ?? YearAhead.For(w, content.Holdings, new Economy(content.Holdings), null, house, content.Trade))?.Helium3Flow() ?? default;
    /// <summary>The one fuel outlook of a house (the Paradox player's and the economic player's E-12): the tanks, what comes up, what the
    /// standing orders sell first, and what the fleets burn. The fuel panel, the alert, the marshal and the top bar's helium-3 say this.</summary>
    public static FleetSystem.FuelOutlook Helium3Outlook(World w, ContentDatabase content, House house, YearAhead? ahead = null) =>
        FleetSystem.Outlook(house.Treasury.Helium3, FleetSystem.FuelBillFor(w, house.Id, content.Fleets.FuelHullsPerUnit), Helium3Flow(w, content, house, ahead));
    public static int Helium3AYear(World w, ContentDatabase content, House house, YearAhead? ahead = null)
    {
        if (ahead != null) return ahead.Net.Helium3;
        var ya = YearAhead.For(w, content.Holdings, new Economy(content.Holdings), null, house, content.Trade);
        return (ya?.Net.Helium3 ?? 0) - FleetSystem.FuelBillFor(w, house.Id, content.Fleets.FuelHullsPerUnit);
    }
}
