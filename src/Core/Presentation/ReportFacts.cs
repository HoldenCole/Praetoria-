using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The facts behind a report that is raised by something that happened: which battle, which ruling and for how much, which
/// office, which world (docs/PLAYTHROUGH.md, reports: "a report names its subject"). The prose of a card is written once for every
/// occasion; this is the line under it that says which occasion it was. Read only. Empty when the report is not of that kind.
/// </summary>
public static class ReportFacts
{
    public const string EnvoyReport = "the_envoy_of_peace", VictorReport = "the_victors_terms";

    /// <summary>What a battle brought the house besides the field: hulls its prize crews took, and plunder from a nation's wreck (round 1, D-06).</summary>
    public static string Spoils(BattleRecord b, string house)
    {
        int prizes = b.PrizesBy(house), plunder = b.WinnerId == house ? b.Plunder : 0;
        var said = new List<string>();
        if (prizes > 0) said.Add($"Prize crews took {Counted.Hulls(prizes)} of theirs.");
        if (plunder > 0) said.Add($"Plunder from the wreck: {Money.Credits(plunder)}.");
        return said.Count == 0 ? "" : " " + string.Join(" ", said);
    }
    /// <param name="binding">Who the report is about, when the caller has it: a report that names one of the house's dead (a role
    /// bound by <see cref="BuriedCondition"/>) says what was said over them.</param>
    public static string For(World w, EventDef def, ContentDatabase content, Binding? binding = null)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null) return "";
        if (binding != null && SaidOver(w, def, binding) is { Length: > 0 } eulogy) return eulogy;
        var flags = def.Conditions.OfType<WorldFlagCondition>().Where(c => c.Value).Select(c => c.Flag).ToHashSet();
        string Nm(string id) => w.House(id)?.Name ?? id;
        if (def.Id == EnvoyReport || def.Id == VictorReport)
        {
            /* an envoy's peace: how the war stands and what each answer would bring, by the terms the Military window lists; the victor's
               envoy says what its house will take, the envoy who sues what may be asked of it */
            bool victor = def.Id == VictorReport; string flag = victor ? FleetSystem.OfferingTermsFlag : FleetSystem.SuingForPeaceFlag;
            // two enemies may sue in one year: the terms are those of the envoy who is speaking, not of the first one found (price round, 26 Dec)
            var envoy = binding != null && binding.TryGet("envoy", out var speaking) ? w.Char(speaking) : w.LivingCharacters().FirstOrDefault(c => c.Flags.Contains(flag) && w.AtWar(mine, c.HouseId)); if (envoy == null) return "";
            var war = w.Wars.FirstOrDefault(x => x.Between(mine, envoy.HouseId)); if (war == null) return "";
            var rules = content.Fleets; var terms = HousePeace.Terms(w, new FleetSystem(rules), rules, mine, envoy.HouseId);
            int lead = war.Lead(mine);
            string stands = $"The war with {Nm(envoy.HouseId)}, begun in year {war.Since}: {(lead > 0 ? $"you are {lead} ahead" : lead < 0 ? $"you are {-lead} behind" : "neither side is ahead")} by the score ({WarLedger.ScoreRule}), with {Counted.Hulls(FleetSystem.StrengthOf(w, mine))} to their {FleetSystem.StrengthOf(w, envoy.HouseId)}.";
            var asks = terms.Where(t => t.Kind != HousePeace.White).Select(t => t.Accepted ? $"{t.Label}: {t.What}" : $"{t.Label}: not to be had ({t.Why}).").ToList();
            return stands + (asks.Count > 0 ? (victor ? " What they will take: " : " What may be asked: ") + string.Join(" ", asks) : victor ? " There is nothing of yours they will take." : " Nothing may be asked beyond the peace itself.") + " While the envoy waits, the same terms are under Wars in the Military window.";
        }
        if (flags.Contains(CompanySystem.FloatedFlag) && Prospectus(w) is { Length: > 0 } prospectus) return prospectus;   // round 1, K-16
        if (flags.Contains("case_won") || flags.Contains("case_lost") || flags.Contains(LadderSystem.SuitWonFlag) || flags.Contains(LadderSystem.SuitLostFlag))
        {
            bool won = flags.Contains("case_won") || flags.Contains(LadderSystem.SuitWonFlag);
            var j = w.Judgments.LastOrDefault(x => x.Kind == "suit" && (won ? x.WinnerId == mine : x.LoserId == mine));
            // the plaintiff first, whoever won (D-22)
            string first = j?.PlaintiffId is { Length: > 0 } pl && (pl == j.WinnerId || pl == j.LoserId) ? pl : j?.WinnerId ?? "", second = j == null ? "" : first == j.WinnerId ? j.LoserId : j.WinnerId;
            return j == null ? "" : $"The case: {Nm(first)} against {Nm(second)}{(j.Matter.Length > 0 ? " over " + j.Matter : "")}, year {j.Turn}. {(j.Judge.Length > 0 ? j.Judge + ", praetor, " + LadderSystem.HowSays(j) : char.ToUpperInvariant(j.How[0]) + j.How[1..])}. {Nm(j.LoserId)} paid {LadderSystem.PaidOf(j.Sum, j.Owed)}.";
        }
        if (flags.Contains("battle_won") || flags.Contains("battle_lost") || flags.Contains(BattleFought))
        {
            // a report of a battle fought, won or lost (the butcher's bill), names the last the house fought (wish 7)
            bool either = !flags.Contains("battle_won") && !flags.Contains("battle_lost"), won = flags.Contains("battle_won");
            var b = w.Battles.LastOrDefault(x => x.Involves(mine) && (either || (x.WinnerId == mine) == won));
            if (b == null) return "";
            won = b.WinnerId == mine;
            bool att = b.AttackerId == mine;
            // what was left of the beaten line and had no port to run to is lost too, and counted in the one figure every screen shows
            // (the playtest of 2026-12, C3; round 1, D-03)
            string foeId = att ? b.DefenderId : b.AttackerId;
            // and where it went: the port it fell back to, the world it sheltered at, or that it scattered (round 2, G-10 and G-11)
            string after = BattleProse.FallBack(b, mine) is { Length: > 0 } back ? " " + back : "";
            if (b.DrewOff(mine)) return $"The battle of {b.Place}, year {b.Year}: your {Counted.Hulls((att ? b.AttackerHulls : b.DefenderHulls))} against {(att ? b.DefenderHulls : b.AttackerHulls)} of {Nm(foeId)}. You drew off{(b.Rounds is [{ Live: true }] ? "" : $" in round {b.Rounds.Count}")}, and nothing was lost; they lost {b.LostSays(foeId)}. The full account is under Military, Battles.";
            return $"The battle of {b.Place}, year {b.Year}: your {Counted.Hulls((att ? b.AttackerHulls : b.DefenderHulls))} against {(att ? b.DefenderHulls : b.AttackerHulls)} of {Nm(foeId)}. You lost {b.LostSays(mine)}, they lost {b.LostSays(foeId)}.{after}{Spoils(b, mine)} The full account is under Military, Battles.";
        }
        if (flags.Contains(LadderSystem.ElectedFlag) || flags.Contains(LadderSystem.KinElectedFlag) || flags.Contains(LadderSystem.LostFlag))
        {
            /* the count for every office somebody of the house stood for: the office, the year, each name and its votes */
            var rungs = w.Counts.Where(x => x.HouseId == mine).Select(x => x.RungId).Distinct().ToList(); if (rungs.Count == 0) return "";
            var said = new List<string>();
            foreach (var r in rungs)
            {
                var row = w.Counts.Where(x => x.RungId == r).OrderByDescending(x => x.Votes).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
                said.Add($"For {row[0].Rung.ToLowerInvariant()}: " + string.Join(", ", row.Take(6).Select(x => $"{x.Name}{(x.HouseId == mine ? " (yours)" : " of " + Nm(x.HouseId))} {Counted.Figure(x.Votes)}{(x.Won ? ", elected" : "")}")) + (row.Count > 6 ? $", and {row.Count - 6} more" : ""));
            }
            return $"The count, year {w.Counts[0].Turn}. " + string.Join(". ", said) + ".";
        }
        if (flags.Contains(LadderSystem.ExposedFlag) || flags.Contains(LadderSystem.KinExposedFlag) || flags.Contains(LadderSystem.ChargeAdmittedFlag))
        {
            /* which offence it was: the charge a praetor found proved, or the money an audit followed (docs/PLAYTHROUGH.md, Easy, P101) */
            var j = w.Judgments.LastOrDefault(x => x.Kind == "charge" && x.LoserId == mine && x.Turn >= w.Turn - 1);
            if (j != null) return $"The charge, year {j.Turn}: {(j.Matter.Length > 0 ? j.Matter : j.How)}. {(j.Judge.Length > 0 ? j.Judge + ", praetor, heard it. " : "")}{Nm(j.WinnerId)} brought it{(j.Owed > 0 ? $", and the house paid {LadderSystem.PaidOf(j.Sum, j.Owed)}" : "")}.";
            string me = Nm(mine);
            return w.History.LastOrDefault(h => h.Turn >= w.Turn - 1 && (h.Text.StartsWith("It came out that") || h.Text.StartsWith("It comes out that")) && h.Text.Contains(me))?.Text ?? "";
        }
        if (flags.Contains(FleetSystem.ConquestMadeFlag))
        {
            var taken = w.HoldingsOf(mine).Where(h => w.WorldCounters.ContainsKey(FleetSystem.ConqueredKey(h.Id))).OrderByDescending(h => w.Counter(FleetSystem.ConqueredKey(h.Id))).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
            return taken == null ? "" : $"The world: {taken.Name}, taken in year {w.Counter(FleetSystem.ConqueredKey(taken.Id))}{(taken.FormerOwnerId.Length > 0 ? " from " + Nm(taken.FormerOwnerId) : "")}. Its unrest stands at {taken.Unrest}, and {Census.Say(Census.Citizens(w, taken))} citizens live there.";
        }
        if (flags.Contains(FleetSystem.DeclaredOnMeFlag))
        {
            /* who, with what, why, and what they would take to stop: the terms are the ones the Military window offers */
            var war = w.Wars.LastOrDefault(x => x.HouseB == mine && x.Since >= w.Turn - 2);
            if (war == null)
            {
                // the report promises what follows; a war already ended by the time it is read says so, and how (round 1, D-17: "written
                // below, and nothing below")
                var past = w.PastWars.LastOrDefault(x => x.HouseB == mine && x.Since >= w.Turn - 2);
                return past == null ? "The war has ended already, before this was read: the house that declared it has no war with yours now. Your wars are under Military, Wars."
                    : $"{Nm(past.HouseA)} declared war on your house in year {past.Since}.{(past.Why.Length > 0 ? $" Why: {past.Why}." : "")} It is over already: {(past.Ending.Length > 0 ? past.Ending : "it ended")} in year {past.EndedYear}.{(FleetSystem.TruceSays(w, mine, past.HouseA) is { Length: > 0 } t ? $" {t}." : "")} Its account is under Military, Wars.";
            }
            var fleets = new FleetSystem(content.Fleets); string foe = war.HouseA; int theirs = FleetSystem.StrengthOf(w, foe), ours = FleetSystem.StrengthOf(w, mine);
            var terms = HousePeace.Terms(w, fleets, content.Fleets, mine, foe).Where(t => t.Accepted).Select(t => char.ToLowerInvariant(t.Label[0]) + t.Label[1..]).ToList();   // "peace for Anvil", not "anvil"
            return $"{Nm(foe)} declared war on your house in year {war.Since}: {FleetSystem.DeclaredSays(w, war, mine)}."
                + (war.Why.Length > 0 ? $" Why: {war.Why}." : "") + FleetSystem.PeaceBrokenSays(w, war) + ReachPeace.Says(w, war, sayNone: true)
                + (terms.Count > 0 ? $" If you sued for peace today it would take: {string.Join(", or ", terms)}." : " It would take no peace you could offer today: the war must turn first.")
                + Unarmed(w, content, mine, ours)
                + " The war and its terms are under Military, on the deck.";
        }
        if (flags.Contains(LadderSystem.AbsentFlag))
            return "The seat is used by taking any one of the year's duties under Senate, Your duties, before the year ends. Three years running without one brings this again, and each time costs the house 2 legitimacy.";
        if (flags.Contains("office_granted"))
        {
            var held = content.Offices.Defs.Where(d => OfficeSystem.Holds(w, mine, d.Id)).Select(d => d.Name).ToList();
            return held.Count == 0 ? "" : "The office: " + string.Join(" and ", held) + ". Its work is under Senate, Offices and parties.";
        }
        if (flags.Contains("won_a_world") || flags.Contains("ceded_a_world"))
        {
            string me = Nm(mine);
            return w.History.LastOrDefault(h => h.Text.StartsWith("By the terms of the peace") && h.Text.Contains(me))?.Text ?? "";
        }
        if (flags.Contains("act_passed") || flags.Contains(VoteMarks.ActAgainstFlag))
        {
            /* which Act it was (docs/PERSONA_PLAYTEST.md, A4): the last to carry; where a friend's house is named, the one it voted against */
            string? against = binding != null && def.Roles.Any(r => r.Name == "friend") && binding.TryGet("friend", out var fid) ? w.Char(fid)?.HouseId : null;
            var carried = w.Motions.Where(m => m.Resolved && m.Passed && m.LawId.Length > 0 && (against == null || m.Votes.GetValueOrDefault(against) < 0)).ToList();
            if (carried.Count == 0) return "";
            int last = carried.Max(m => m.ResolvedTurn);
            return string.Join(" ", carried.Where(m => m.ResolvedTurn == last).Select(m => ActSays(w, m, content, mine)).Where(s => s.Length > 0));
        }
        if (flags.Contains("act_open"))
            return string.Join(" ", w.Motions.Where(m => m.Open && !m.Vetoed && m.LawId.Length > 0).Select(m => ActSays(w, m, content, mine)).Where(s => s.Length > 0));
        if (flags.Contains(LifeSystem.EnemyDiedFlag))
        {
            /* who it was that died (A4): LifeSystem.Died writes the dead enemy's id beside the flag */
            string of = LifeSystem.EnemyDiedFlag + ":";
            var dead = w.WorldFlags.Where(f => f.StartsWith(of, StringComparison.Ordinal)).Select(f => w.Char(f[of.Length..])).OfType<Character>().OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            return dead.Count == 0 ? "" : "Who died: " + string.Join("; ", dead.Select(c => $"{c.Name}{(w.House(c.HouseId) is { } h ? " of " + h.Name : "")}, at {c.Age}")) + ".";
        }
        if (NationReports.FirstOrDefault(flags.Contains) is { } nationFlag) return OfNation(w, content, nationFlag);
        // a report of one nation's, raised by its own mark ("nation_host_sails:concord"), is of that nation (round 4, the events audit:
        // "Two Fleets Through the Marches" named neither host nor the world it was bound for)
        foreach (var f in flags.OrderBy(f => f, StringComparer.Ordinal))
            if (f.IndexOf(':') is int at and > 0 && NationReports.Contains(f[..at]) && content.Nations.Def(f[(at + 1)..]) != null) return OfNation(w, content, f[..at], f[(at + 1)..]);
        // what remained of A4 by the events audit's count (docs/PERSONA_PLAYTEST.md, wish 7): who gave the house no day, which company
        // floated, what the head has mastered
        string? Said(Func<string, bool> it) => w.History.LastOrDefault(h => h.Turn >= w.Turn - 1 && it(h.Text))?.Text;
        if (flags.Contains(LadderSystem.SilencedFlag))
            return Said(t => t.Contains($"gave {Nm(mine)} no day in the Senate", StringComparison.Ordinal) || t.Contains($"gives {Nm(mine)} no day in the Senate", StringComparison.Ordinal)) is { } shut ? shut + " What your house had moved waits a year." : "";
        if (flags.Contains(CompanySystem.FloatedFlag))
        {
            var floated = w.Companies.Where(co => co.LastFloat >= w.Turn - 1 && co.ControllerId != mine && co.ControllerId.Length > 0).OrderByDescending(co => co.LastFloat).ThenBy(co => co.Id, StringComparer.Ordinal).ToList();
            return floated.Count == 0 ? "" : "Floated: " + string.Join("; ", floated.Select(co => $"{co.Name}, of {Nm(co.ControllerId)}")) + ". Its shares are under Exchange.";
        }
        if (flags.Contains(EducationSystem.MasteryFlag) && w.Protagonist is { } head)
            return Said(t => (t.StartsWith(head.Name + " had become ", StringComparison.Ordinal) && t.Contains(", at ", StringComparison.Ordinal)) || (t.StartsWith(head.Name + " is ", StringComparison.Ordinal) && t.Contains(" now, at ", StringComparison.Ordinal))) ?? "";
        return "";
    }

    /// <summary>The flag of a battle fought, whoever won it.</summary>
    public const string BattleFought = "battle_fought";

    /// <summary>The reports of the nations beyond the Reach that did not say which nation (docs/PERSONA_PLAYTEST.md, wish 7: what remained
    /// of A4 by the events audit's count): a new ruler, a host through the march, a world of the Reach taken, a white peace.</summary>
    public static readonly string[] NationReports = { NationSystem.SuccessionFlag, "nation_host_sails", "reach_world_occupied", "white_peace" };

    /// <summary>Which nation, from the mark the nation's system writes beside the flag ("flag:nation"), or the one named (<paramref name="nationId"/>,
    /// for a report of that nation's own), and what of it: the chronicle's line of it this year, or the worlds of the Reach it holds.</summary>
    private static string OfNation(World w, ContentDatabase content, string flag, string nationId = "")
    {
        string of = flag + ":";
        var d = nationId.Length > 0 ? content.Nations.Def(nationId)
            : w.WorldFlags.Where(f => f.StartsWith(of, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).Select(f => content.Nations.Def(f[of.Length..])).FirstOrDefault(x => x != null);
        if (d == null) return "";
        var n = w.Nation(d.Id);
        string? Said(Func<string, bool> it) => w.History.LastOrDefault(h => h.Turn >= w.Turn - 1 && it(h.Text))?.Text;
        if (flag == "reach_world_occupied")
        {
            var held = n == null ? new List<string>() : w.HoldingsOf(n.HouseId).Where(h => h.IsPlanet && h.FormerOwnerId.Length > 0 && w.OfTheReach(h.FormerOwnerId))
                .OrderBy(h => h.Name, StringComparer.Ordinal).Select(h => $"{h.Name}, of {w.House(h.FormerOwnerId)?.Name ?? h.FormerOwnerId}").ToList();
            return held.Count == 0 ? $"The nation: {Counted.Mid(d.Name)}." : $"{d.Name} holds {(held.Count == 1 ? "a world" : Counted.Worlds(held.Count))} of the Reach: {string.Join("; ", held)}.";
        }
        if (flag == "nation_host_sails")
        {
            var hosts = n == null ? new List<string>() : w.Fleets.Values.Where(f => f.OwnerId == n.HouseId).Select(f => f.Name).ToList();
            // a second host is told as a second host, with its own figures (round 2, B-09)
            int times = n == null ? 0 : w.Counter(NationSystem.HostTimesKey(n.Id)), prev = n == null ? 0 : w.Counter(NationSystem.HostPrevKey(n.Id)), first = n == null ? 0 : w.Counter(NationSystem.HostFirstKey(n.Id));
            int now = n == null ? 0 : w.Counter(NationSystem.HostLastKey(n.Id));
            string again = times == 2 && prev > 0 ? $"Another host of {Counted.Mid(d.Name)} is through the march, the second in {Counted.Years(Math.Max(1, now - prev))}. "
                : times > 2 && first > 0 ? $"Another host of {Counted.Mid(d.Name)} is through the march, the {WarLedger.Nth(times)} since year {first}. " : "";
            // a host of invasion is told by the invasion's line; a line that names the nation is not led by its name again (the Lyceum
            // playthrough, 2026-12-16: "The host of the Vashti Khanates: The Host of the Vashti Khanates is through the march")
            string? sailed = Said(t => (t.Contains(" was through the march and bound for ", StringComparison.Ordinal) || t.Contains(" is through the march and bound for ", StringComparison.Ordinal)) && hosts.Any(x => t.StartsWith(x, StringComparison.Ordinal)))
                ?? Said(t => t.StartsWith($"{d.Name} invaded the Reach", StringComparison.Ordinal) || t.StartsWith($"{d.Name} invades the Reach", StringComparison.Ordinal));
            // a second host and its course in one sentence, not "Another host ... is through the march, the second in 4 years. The Host of
            // the Vashti Khanates is through the march and bound for the Anvil" (the Imperial Court playthrough of 2026-12-17)
            string bound = sailed != null && sailed.Contains(" was through the march and bound for ", StringComparison.Ordinal) ? " was through the march and bound for " : " is through the march and bound for ";
            if (again.Length > 0 && sailed != null && sailed.IndexOf(bound, StringComparison.Ordinal) is int at and > 0)
                return again.TrimEnd(' ', '.') + ", and bound for " + sailed[(at + bound.Length)..];
            return again + (sailed == null ? $"The host of {Counted.Mid(d.Name)} is bound for a world of the Reach."
                : sailed.Contains(Counted.Bare(d.Name), StringComparison.Ordinal) ? sailed : $"The host of {Counted.Mid(d.Name)}: {sailed}");
        }
        return (flag == "white_peace" ? Said(t => t.StartsWith($"A white peace with {Counted.Mid(d.Name)}", StringComparison.Ordinal)) : Said(t => t.Contains($" of {Counted.Mid(d.Name)} was dead", StringComparison.Ordinal) || t.Contains($" of {Counted.Mid(d.Name)} is dead", StringComparison.Ordinal))) ?? $"The nation: {Counted.Mid(d.Name)}.";
    }

    /// <summary>What a choice that changes nothing but the story tells, for its tooltip: on the report of new paper, reading the prospectus
    /// gives it (K-16). "" for any other.</summary>
    public static string ChoiceSays(World w, EventDef def, Choice choice) =>
        choice.Effects.All(e => e is LogEffect) && def.Conditions.OfType<WorldFlagCondition>().Any(c => c.Value && c.Flag == CompanySystem.FloatedFlag) ? Prospectus(w) : "";

    /// <summary>The prospectus of the company another house floated last (docs/PERSONA_PLAYTEST.md, round 1, K-16: "'Read the prospectus'
    /// tells nothing"): the company, who floated it, its earnings, the price of a share, the shares on offer and what it yields.</summary>
    public static string Prospectus(World w)
    {
        var co = w.Companies.Where(c => !c.Chartered && w.WorldCounters.ContainsKey(CompanySystem.FloatedTurnKey(c.Id)))   // a float in the first year is turn 0
            .OrderByDescending(c => w.Counter(CompanySystem.FloatedTurnKey(c.Id))).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        if (co == null) return "";
        int year = w.Counter(CompanySystem.FloatedTurnKey(co.Id)); string by = w.House(co.ControllerId)?.Name ?? "its board";
        double worth = co.Price * co.Shares; int yieldPct = worth > 0 ? (int)Math.Round(100.0 * co.LastDividend / worth) : 0;
        return $"The prospectus: {co.Name}, floated by {by} in year {year}. It earned {Money.Signed(co.LastEarnings)} last year and paid {Money.Show(co.LastDividend)} of it in dividends, "
            + $"{yieldPct}% on what its shares are worth. A share stands at {Money.Exact((long)Math.Round(co.Price * Money.PerUnit))}; {co.HeldBy(Company.Public)} of its {co.Shares} shares are on the float, for anyone with credits. They are bought on the Exchange's Shares tab.";
    }

    /// <summary>An Act in a sentence: the law and what it makes it, who moved it, and for one decided, the count and how the house voted.</summary>
    private static string ActSays(World w, Motion m, ContentDatabase content, string mine)
    {
        if (content.Policies.Law(m.LawId) is not { } law || law.Option(m.LawOption) is not { } opt) return "";
        string who = SenateSystem.PetitionEstate(m) is { } e ? SenateActs.InASentence(content.Policies.Estate(e)?.Name ?? e) + " petitioned for it" : w.House(m.ProposerHouseId) is { } h ? h.Name + " moved it" : "";
        string said = m.Resolved
            ? $"The Act, carried in year {m.ResolvedTurn} by {m.ForWeight} to {m.AgainstWeight}: {SenateActs.InASentence(law.Name)}, now {Counted.Lower(opt.Name)}{SenateSystem.Throughout(opt.Name)}."
            : $"Before the Senate since year {m.ProposedTurn}, an Act on {SenateSystem.ActOn(SenateActs.InASentence(law.Name), opt.Name)}.";   // the option a name, never "to be" one (QA, the Senate window)
        string yours = !m.Resolved || !m.Votes.TryGetValue(mine, out int v) ? "" : v > 0 ? "your house voted for it" : v < 0 ? "your house voted against it" : "your house abstained";
        if (who.Length > 0) who = char.ToUpperInvariant(who[0]) + who[1..];
        return said + (who.Length > 0 && yours.Length > 0 ? $" {who}, and {yours}." : who.Length > 0 ? $" {who}." : yours.Length > 0 ? $" {char.ToUpperInvariant(yours[0])}{yours[1..]}." : "");
    }

    /// <summary>What was said over the dead a report names (docs/LIFE.md, "A funeral"): the eulogy, made from what they did.</summary>
    private static string SaidOver(World w, EventDef def, Binding binding)
    {
        foreach (var role in def.Roles.Where(r => r.Constraints.Any(k => k is BuriedCondition b && b.Role == r.Name)))
            if (binding.TryGet(role.Name, out var id) && w.Funerals.LastOrDefault(f => f.PersonId == id) is { Lines.Count: > 0 } f)
                return "What was said at the graveside: " + string.Join(" ", f.Lines);
        return "";
    }

    /// <summary>For a house at war with no hulls of its own, what it can do: the free company it could hire now, by name, hulls and the first
    /// year's pay, or why none (the playthrough: a new man at war with none, and nothing on the card said what could be done).</summary>
    private static string Unarmed(World w, ContentDatabase content, string mine, int ours)
    {
        if (ours > 0 || w.House(mine) is not { } house) return "";
        if (Systems.SenateActs.CompaniesForbidden(w, mine)) return $" Your house has no hulls of its own, and {Systems.SenateActs.LawName(w, Systems.SenateActs.CompanyBan)} forbids hiring a free company.";
        var (best, dearer) = Systems.FreeCompanySystem.ForWar(w, content.Companies, house);
        if (best is { } b) return $" Your house has no hulls of its own; a free company can be hired for the war under Military, Fleets: {b.Def.Name}, {Counted.Hulls(Systems.FreeCompanySystem.Hulls(w, b.State))}, {Money.Credits(b.Cost)} for its first year.";
        return dearer > 0 ? $" Your house has no hulls of its own, and the free companies that would serve it cost more than the treasury holds." : " Your house has no hulls of its own, and no free company will serve it now.";
    }
}
