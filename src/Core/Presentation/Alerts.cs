using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// One thing the player should not have to find by looking (docs/VISUAL_SYSTEM.md 3.5): what kind of thing it is, how much it
/// presses, the sentence, and where a click on it goes ("senate:duties" opens the Senate on its duties tab). Alerts of one kind
/// stack into one badge in the alerts row under the top bar; the severity sets the badge's rim (ember for danger, brass for a
/// decision, steel for information) and its order. The sentence is the badge's tooltip.
/// </summary>
public sealed record Alert(string Kind, string Severity, string Text, string Go);

/// <summary>
/// The alerts of the player's house this year: read only, gathered from what the world already holds (the advisors, the treasury,
/// the battles, the flags the systems set, the news, the courts, the Senate, the family). Moved here from the outliner so each alert
/// carries a kind and a severity the client draws from, and so what is alerted is tested headless.
/// </summary>
public static class Alerts
{
    /// <summary>Something is wrong or about to go wrong: a loss, a threat, an empty chair.</summary>
    public const string Danger = "danger";
    /// <summary>Something waits on the player's decision: a vote undeclared, a suit to answer, a duty to do.</summary>
    public const string Decision = "decision";
    /// <summary>Neutral news.</summary>
    public const string Info = "info";
    /// <summary>Good news.</summary>
    public const string Good = "good";
    /// <summary>The severities, the most pressing first: the order of the alerts row.</summary>
    public static readonly string[] Severities = { Danger, Decision, Info, Good };

    /// <summary>The kinds. Each is one badge; the client gives each its glyph (docs/VISUAL_SYSTEM.md 8.6).</summary>
    public const string Governor = "governor", Health = "health", Vote = "vote", Fleet = "fleet", Office = "office", Duty = "duty",
        War = "war", Beyond = "beyond", Court = "court", Money = "money", Exchange = "exchange", Family = "family", Household = "household",
        Holdings = "holdings", Estates = "estates", Council = "council", Military = "military", Houses = "houses", Crisis = "crisis", News = "news";
    public static readonly string[] Kinds = { Governor, Health, Vote, Fleet, Office, Duty, War, Beyond, Court, Money, Exchange, Family, Household, Holdings, Estates, Council, Military, Houses, Crisis, News };

    /// <summary>How the kind is named in the badge's tooltip head.</summary>
    public static string Title(string kind) => kind switch
    {
        Governor => "Governors", Health => "Health", Vote => "The Senate's votes", Fleet => "Fleets", Office => "Offices and rank", Duty => "Duties this year",
        War => "War", Beyond => "Beyond the Reach", Court => "The courts", Money => "Money", Exchange => "The Exchange", Family => "The family",
        Household => "The household", Holdings => "Worlds and provinces", Estates => "The estates", Council => "The council", Military => "The general",
        Houses => "The houses", Crisis => "Crises", _ => "News",
    };

    /// <summary>The rank of a severity: 0 is the most pressing.</summary>
    public static int Rank(string severity) => Array.IndexOf(Severities, severity) is var i and >= 0 ? i : Severities.Length;

    /// <summary>The most pressing severity among some alerts (a stacked badge takes its rim from it).</summary>
    public static string Worst(IEnumerable<Alert> alerts) => alerts.Select(a => a.Severity).OrderBy(Rank).FirstOrDefault() ?? Info;

    /// <summary>A news line of the year (World.NewsNow) in the form of an alert: its kind by the window it opens, its severity by its tone. A
    /// warning about someone of the house who is ill is a matter of health, and opens on that person, where the physicians are sent. A place on the map
    /// is a world's, not a fleet's (docs/QOL_PLAYTEST.md, B12: a finished building was filed under Fleets). The toasts read it; the
    /// alerts row holds what stands, not the news (<see cref="Notices"/>).</summary>
    public static Alert FromNews(World w, NewsItem n)
    {
        string t = n.Target ?? "", go = n.SubjectId.Length > 0 && t == "dynasty" ? "dynasty:tree:" + n.SubjectId : n.SubjectId.Length > 0 && t == "houses" ? "houses:" + n.SubjectId : t;
        if (t.StartsWith(LadderSystem.CountGo, StringComparison.Ordinal)) return new Alert(Office, n.Tone == "warn" ? Danger : n.Tone == "good" ? Good : Info, Plain(n.Text), "senate:ladder");   // a count is the offices' news, not the courts' (D-26)
        string kind = t.StartsWith("dynasty") || t.StartsWith("you") || t.StartsWith("character") ? Family
            : t.StartsWith("house:household") || t.StartsWith("house:court") ? Household
            : t.StartsWith("military") || t.StartsWith("fleet") ? Fleet
            : t.StartsWith("galaxy") || t.StartsWith("worlds") || t.StartsWith("planets") ? Holdings
            : t.StartsWith("senate:ladder") ? Court
            : t.StartsWith("senate") ? Vote
            : t.StartsWith("laws") ? Estates
            : t.StartsWith("exchange") ? Exchange
            : t.StartsWith("houses") ? Houses
            : t.StartsWith("house") ? Money : News;
        if (n.Tone == "warn" && n.SubjectId.Length > 0 && w.Char(n.SubjectId) is { Alive: true } c && c.Flags.Contains(LifeSystem.IllChar) && c.HouseId == w.Protagonist?.HouseId) { kind = Health; go = c.Id == w.ProtagonistId ? Physicians : Person(c.Id); }
        return new Alert(kind, n.Tone == "warn" ? Danger : n.Tone == "good" ? Good : Info, Plain(n.Text), go);
    }

    /// <summary>Every alert of the player's house now, the most pressing first (a stable order within a severity: as gathered).</summary>
    /// <summary>A world under siege that is the last the house holds says that the house's rank goes with it: a house that holds no world
    /// holds no rank (FleetSystem, a world taken), and the estates it holds on other houses' worlds do not keep one (the playtest of 2026-12,
    /// politician I17: "rank lost with no warning").</summary>
    public static string LastWorldSays(World w, ContentDatabase content, Holding? h)
    {
        var house = w.Protagonist is { } me ? w.House(me.HouseId) : null;
        if (h == null || house == null || h.OwnerId != house.Id || w.HoldingsOf(house.Id).Any(x => x.Id != h.Id) || Progression.Title.RankOf(house.Title) == 0) return "";
        return $". It is the last world your house holds: if it falls, the rank of {content.Titles.NameOf(house.Title, w.Era)} goes with it";
    }

    public static List<Alert> For(World w, ContentDatabase content, CourtModel m, ProgressionSystem? progression)
    {
        var list = new List<Alert>();
        if (w.Protagonist is not { } me || w.House(me.HouseId) is not { } house) return list;
        void Add(string kind, string severity, string text, string? go) => list.Add(new Alert(kind, severity, Plain(text), go ?? "office"));
        // an alert for a question the game is waiting on opens its report, where it is answered (docs/EVENTS.md, "Answers the game waits on")
        string Asks(string key, string otherwise) => m.Briefing.Any(b => !b.Resolved && b.Item.Question?.Key == key) ? Report + key : otherwise;

        /* the council is not on the screen all the time (the owner, 2026-11-22): a seat speaks here only when it warns; all six, with
           who holds each and what they did, are under House, the Household */
        foreach (var seat in m.Advisors.Where(a => a.Urgent)) Add(Council, Danger, seat.Seat + ": " + seat.Line.Split(". ")[0].TrimEnd('.'), "house:council");
        // the house below nought: said while it lasts, as it always was, and whether the head's own purse could clear it in one act (docs/STEAM_REVIEW.md 8)
        if (m.Treasury.Insolvent) Add(Money, Danger, $"Insolvent: the treasury holds {Praetoria.Core.Money.HeldCredits(house.Treasury)}"
            + (WealthSystem.PurseCouldClear(w, me) != null ? $". Your own purse holds {Praetoria.Core.Money.Show(me.Purse)}, enough to clear it: Clear the debt, under House, Purse" : me.Purse > 0 ? $". Your own purse holds {Praetoria.Core.Money.Show(me.Purse)}: it can be put into the treasury" : ""), me.Purse > 0 ? "house:purse" : "house:ledger");
        // the battles fought as this year opened, your hulls first, as the year's report of it says them (the playtest of 2026-12, C3)
        foreach (var bt in w.Battles.Where(b => b.Turn == w.Turn && b.Involves(me.HouseId)).Take(3))
        {
            bool att = bt.AttackerId == me.HouseId;
            Add(War, bt.WinnerId == me.HouseId ? Good : Danger, $"{(bt.WinnerId == me.HouseId ? "Won" : bt.DrewOff(me.HouseId) ? "Drew off" : "Lost")}: the battle of {bt.Place} (your {Counted.Hulls(att ? bt.AttackerHulls : bt.DefenderHulls)} against {(att ? bt.DefenderHulls : bt.AttackerHulls)})", "military:battles");
        }
        // a battle joined this year waits on the head: the alert opens the battle window (docs/MILITARY.md, "A battle in three rounds")
        foreach (var jb in w.Joined.Where(b => b.HandOf == me.HouseId).OrderBy(b => b.Id, StringComparer.Ordinal))
            Add(War, Decision, $"Battle at {jb.Place}: your {(w.Fleets.Values.Count(f => f.OwnerId == me.HouseId && !f.Moving && f.SystemId == jb.SystemId) > 1 ? "fleets" : "fleet")} and {Counted.Mid(Counted.Whose(FleetSystem.NameOf(w, jb.Other(me.HouseId))))} are joined", "battle:" + jb.Id);
        foreach (var r in Ruses.Standing(w).Where(r => r.Ready > 0)) Add(War, Info, $"A ruse is ready against {w.House(r.FoeId)?.Name}: {content.Ruses.Def(r.Kind)?.Name ?? "it"}, at {Ruses.WorksAt(w, r)} in 100", "military:ruses");   // docs/MILITARY.md, "Ruses of war"
        foreach (var l in w.Landings.Where(l => l.HandOf == me.HouseId).OrderBy(l => l.Id, StringComparer.Ordinal))   // a storm drawn up on the ground, to be led or left (docs/GROUND.md)
            Add(War, l.Mine == 0 ? Decision : Danger, l.Mine == 0 ? $"Your companies are ashore on {l.Place}: lead them, or leave them to {LandingProse.LeaveTo(w, l)}" : $"{l.Place} is being stormed: hold it yourself, or leave it to {LandingProse.LeaveTo(w, l)}", "landing:" + l.Id);
        foreach (var ask in ServiceSystem.Standing(w).Take(2)) Add(Military, Decision, ServiceSystem.AskSays(w, ask).TrimEnd('.'), "military:service");   /* a command by service, asked of the head (docs/MILITARY.md) */
        // what a player should not have to find by looking (docs/PLAYTHROUGH.md, "New alerts where there are none")
        if (house.Treasury.Manpower <= 0 && m.Fleets.Count + m.Holdings.Count > 0) Add(Money, Danger, "Manpower is at nought: no new hull can be crewed and no levy raised until it recovers", "house:ledger");
        foreach (var ng in w.HoldingsOf(house.Id).Where(x => x.IsPlanet && w.Char(x.GovernorId) is not { Alive: true }).Take(2)) Add(Governor, Danger, Places.Holding(w, ng) + " has no governor: name one, or it goes ungoverned", GovernorChair + ng.Id);   // the holding with its system, so the name is found on the map (docs/QOL_PLAYTEST.md, item 5)
        if (m.Standing is { NextTitle: not null } st && st.Paths.FirstOrDefault(pp => pp.Available) is { } open1 && RiseSays(w, house, progression, st.NextTitle, open1) is { } rise) Add(Office, Decision, rise, "senate:offices");
        foreach (var (wh, wi) in w.Holdings.Values.Where(x => x.OwnerId == house.Id).SelectMany(x => x.Provinces.Select((pv, i) => (x, i))).Where(t => t.x.Provinces[t.i].Withheld && t.x.Provinces[t.i].HolderId != house.Id).Take(2))
            Add(Holdings, Danger, (w.House(wh.Provinces[wi].HolderId)?.Name ?? "A house") + " is withholding the dues of " + wh.Provinces[wi].Name, "galaxy:" + wh.SystemId);
        /* the year's news is told once, by a card or a toast (Notices): what stands is alerted here. Kin who are ill stand until they are
           well, and the alert opens on the physicians */
        foreach (var ill in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Id != me.Id && c.Flags.Contains(LifeSystem.IllChar)).OrderBy(c => c.Id, StringComparer.Ordinal).Take(2))
            Add(Health, Danger, $"{ill.Name} is ill: your physicians can be sent", Person(ill.Id));   // the one who is ill, where the physicians are sent to them (docs/PERSONA_PLAYTEST.md, D9)
        foreach (var su in LadderSystem.SuitsNaming(w, house.Id))
            Add(Court, su.RightId == house.Id ? Info : Danger, (LadderSystem.PlaintiffOf(w, su) == house.Id ? $"Your suit against {w.House(LadderSystem.OtherIn(su, house.Id))?.Name}" : $"{w.House(LadderSystem.OtherIn(su, house.Id))?.Name} sues your house") + $" over {LadderSystem.MatterOf(su)}: {Praetoria.Core.Money.Credits(LadderSystem.StakeOf(su))}, heard {LadderSystem.HeardSays(w, su.Turn)}", Asks(Questions.Suit + ":" + su.Id, "senate:ladder"));
        foreach (var ch in LadderSystem.ChargesOn(w, house.Id)) Add(Court, Danger, $"{w.House(ch.AccuserId)?.Name} charges {w.Char(ch.AccusedId)?.Name}: heard {LadderSystem.HeardSays(w, ch.Turn)}" + (LadderSystem.PleaderOf(w, ch) == null ? ", and nobody is to answer it" : ""), Asks(Questions.Powerful + ":" + ch.Id, Asks(Questions.Charge + ":" + ch.Id, "senate:ladder")));
        foreach (var jr in w.Judgments.Where(j => j.Turn == w.Turn - 1 && !(j.Kind == "charge" && j.Judge.Length == 0)))
            Add(Court, jr.WinnerId == house.Id ? Good : LadderSystem.OnTerms(jr) ? Info : Danger, LadderSystem.RulingSays(w, jr, house.Id), "senate:ladder");   // terms are not a finding (persona playtest E1)
        // a war's alert opens the Wars tab, where its terms of peace are (docs/QOL_PLAYTEST.md, item 21)
        foreach (var war in m.Wars) Add(War, Danger, $"At war with {Counted.Mid(war.EnemyName)}{(war.TheyAreSuing ? ": they sue for peace" : war.TheyOfferTerms ? ": they have sent their terms" : "")}", Wars);
        // the siege's clock as every screen says it: the years spent and the year it falls for certain (round 2, H-06)
        foreach (var sg in m.Sieges.Where(s => s.Ours)) { var sh = w.Holding(sg.HoldingId) ?? w.Holdings.Values.FirstOrDefault(x => x.Name == sg.HoldingName); var ss = sh != null && w.Sieges.TryGetValue(sh.Id, out var s0) ? s0 : null; Add(War, Danger, $"{(sh != null ? Places.Holding(w, sh) : sg.HoldingName)} besieged by {sg.BesiegerName}: {(ss != null ? FleetSystem.ClockShort(w, ss) : $"{Counted.Years(sg.Turns)} of the {sg.Required} it takes")}{LastWorldSays(w, content, sh)}", "galaxy:" + (sh?.SystemId ?? "")); }
        // a war coming, said before it comes, by the rule the houses keep (NpcAi.WarNear)
        foreach (var near in w.Houses.Values.OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => (h, n: NpcAi.WarNear(w, h))).Where(x => x.n != null))
            Add(War, Danger, NpcAi.WarNearSays(w, near.h, near.n!.Value) + Underwriters.Before(w, w.Protagonist?.HouseId ?? ""), "houses:" + near.h.Id);
        // and the sieges the house lays, on the same clock (docs/ALIVE_PLAN.md, item 3: "a siege laid is said before End Year")
        foreach (var laid in w.Sieges.Values.Where(s => s.BesiegerId == house.Id).OrderBy(s => s.HoldingId, StringComparer.Ordinal))
            if (w.Holding(laid.HoldingId) is { } lh) Add(War, Info, $"Your siege of {Places.Holding(w, lh)}: {FleetSystem.ClockShort(w, laid)}", "galaxy:" + lh.SystemId);
        foreach (var h in m.Household.Where(h => h.Actions.Any(a => a.Id == "defiant"))) Add(Household, Danger, $"{h.Name} is defiant", "house:household");
        // what stirs of itself and waits on the head (docs/STIRRINGS.md)
        if (w.Banding is { Stage: "asking" } sheet && BandSystem.Asked(w)?.Id == house.Id) Add(Vote, Decision, $"{Counted.Cap(Counted.Word(sheet.Members.Count))} houses want an answer by the year's end: {BandSystem.ActOf(w, sheet)}", "laws:reach");
        if (w.Murmur is { } mur && MurmurSystem.Who(w) is { } gathers) Add(Houses, mur.Stage >= 3 ? Danger : Info, $"{MurmurSystem.StageNames[mur.Stage]}: trouble gathers round {gathers.Name}", "senate:orders");
        if (HunterSystem.Who(w) is { } hunts && w.Hunter!.State is "hunting" or "beaten") Add(Fleet, w.Hunter.State == "beaten" ? Decision : Danger, w.Hunter.State == "beaten" ? $"{hunts.Name} is at your mercy" : $"{hunts.Name} of the {HunterSystem.Bare(w.Hunter.Ship)} is hunting your convoys", "character:life");
        if (w.Guest is { } stays && GuestSystem.Of(w) is { } roomless && (stays.Room.Length == 0 || stays.Leaves.Length > 0)) Add(Household, stays.Leaves.Length > 0 ? Decision : Info, stays.Leaves.Length > 0 ? $"{roomless.Name} is leaving today" : $"{roomless.Name} has no room yet", "house:household");
        if (w.Berth is { } berth && BerthSystem.Serving(w)) { if (berth.State == "offered") Add(Fleet, Decision, "There is a ship for you, if you will take it", "character:life"); else if (berth.Did.Length == 0 && berth.Order == "chair") Add(Fleet, Danger, "Your captain is hit, and the chair is empty", "character:life"); else if (berth.Did.Length == 0 && BerthSystem.Now(w) is { } told) Add(Fleet, Info, $"Your captain's order: {told.Says}", "character:life"); }
        if (w.Picket is { Warned: true, State: "standing" } post) Add(Fleet, PicketSystem.Strength(w) >= PicketSystem.Need(post) ? Info : Danger, $"Something is coming in from the dark at {post.Name}", "galaxy:" + post.SystemId);
        foreach (var t in w.WorldTroubles) if (w.Holding(t.HoldingId) is { } sore) Add(Vote, Info, $"{sore.Name}: {char.ToLowerInvariant(WorldKinds.All.First(k => k.Id == t.Kind).Wrong[0]) + WorldKinds.All.First(k => k.Id == t.Kind).Wrong[1..]}", "galaxy:" + sore.SystemId);   // docs/WORLD_KINDS.md
        if (w.Speaker is { Promised: > 0 } asked && asked.Promised - w.Turn <= 1) Add(Vote, asked.Promised <= w.Turn ? Danger : Info, $"What you promised {SpeakerSystem.RegionName(w, asked)} is due by the end of year {asked.Promised}", "senate:chamber");   // docs/SPEAKER.md
        if (w.EstateMeans is { Way: "against" } purse) Add(Vote, Info, $"{Counted.Cap(EstatePurses.Name(w, purse.Estate))} mean to spend their money against you", "laws:estates");
        if (w.CouncilQuarrel is { Length: > 0 }) Add(Household, Info, "Two of your council have fallen out", "house:council");
        if (m.Character.Regency) Add(Family, Info, "A regent rules in your name", "dynasty");
        if (OwnAim.Choosing(w)) Add(Family, Decision, "Choose what you want next: your ambition is won", "you:life");   // no pop-up; the You window offers three (round 2, B-21)
        if (w.HasFlag("pirates_near")) Add(Fleet, Danger, "Raiders within a lane of your worlds", "military:near");
        if (w.HasFlag("road_cut") && RoadSystem.FirstStop(w, house.Id) is { } shut) Add(Fleet, Danger, $"The Great Road is closed to you at {RoadSystem.NameOf(w, shut.at)}: {shut.why}", "galaxy:road");
        if (w.HasFlag("raided")) Add(Fleet, Danger, "Your shipping was plundered", "military:near");
        if (FleetSystem.DryTanks(w, house.Id)) Add(Fleet, Danger, "The tanks are dry: the fleet cannot sail until helium-3 is bought or skimmed" + (me.Purse > 0 && house.Treasury.Credits < 6 ? $" (your own purse holds {Praetoria.Core.Money.Show(me.Purse)})" : ""), Fuel);
        else if (FuelRunsOut(w, content, house, m) is { } fuelLow) Add(Fleet, Danger, fuelLow, Fuel);
        string NationName(string prefix) => w.WorldFlags.Where(f => f.StartsWith(prefix)).Select(f => content.Nations.Def(f[prefix.Length..]) is { } nd ? Counted.Mid(nd.Name) : f[prefix.Length..]).FirstOrDefault() ?? "a nation beyond the Reach";
        if (w.HasFlag("foreign_war_declared")) Add(Beyond, Danger, $"The Senate has made war on {NationName("foreign_war:")}: fleets may be sent", "military:abroad");
        else if (w.HasFlag("foreign_war") && NationSystem.AtWar(w) is { WarOf.Length: > 0 } own)
            Add(Beyond, own.Defied ? Danger : Info, own.WarOf == me.HouseId ? $"Your house is at war with {NationName("foreign_war:")} on its own account{(own.Defied ? ", against a peace the Senate voted" : ": the Senate voted nothing")}" : $"{w.House(own.WarOf)?.Name ?? own.WarOf} is at war with {NationName("foreign_war:")} on its own account{(own.Defied ? ", against a peace the Senate voted" : "")}: no other house is", "military:abroad");
        else if (w.HasFlag("foreign_war")) Add(Beyond, Info, $"The Reach is at war with {NationName("foreign_war:")}{(w.HasFlag("expedition_away") ? ": your fleet is in their space" : ": send a fleet, or let others win the triumph")}", "military:abroad");
        foreach (var cn in w.Nations.Where(x => x.AtWar && NationSystem.HasPart(w, x, me.HouseId) && NationSystem.ChairAsked(w, x.Id) > 0 && !NationSystem.YearMoreAsked(w, x.Id)))   // the chair's purchase waits on a house in the war (round 2, H-13)
            Add(Beyond, Decision, $"The chair would buy peace with {Counted.Mid(content.Nations.Def(cn.Id)?.Name ?? "the nation")} at this year's end, in a war your house {(cn.MovedBy == me.HouseId ? "moved" : "fought in")}: accept it, or speak against it", "military:abroad");
        if (w.HasFlag("peace_awaits_us")) Add(Beyond, Decision, "The Senate has voted peace beyond the Reach, and waits on your answer: come home, or fight on", Asks(Questions.Peace + ":" + w.Turn, "military:abroad"));
        foreach (var pm in SenateSystem.Docket(w).Where(x => x.Kind == "foreign_peace" && x.Say.Length == 0 && SenatePeace.Mover(w, x)?.Id == me.HouseId))   // the house moved the war: its say on the peace before the vote
            Add(Beyond, Decision, $"A peace with {Counted.Mid(content.Nations.Def(pm.TargetId)?.Name ?? "the nation")} is moved in the Senate, and your house moved that war: say your say before the vote", Asks(Questions.PeaceSay + ":" + pm.Id, "senate:chamber"));
        if (w.HasFlag("expedition_victory")) Add(Beyond, Good, "Your fleet beat them in their own space", "military:abroad");
        if (w.HasFlag("expedition_defeat")) Add(Beyond, Danger, "Your fleet was beaten beyond the Reach", "military:abroad");
        if (w.HasFlag("expedition_lost")) Add(Beyond, Danger, "Your expedition is broken and limping home", "military:abroad");
        if (w.HasFlag("expedition_returned")) Add(Beyond, Good, "Your fleet is home from beyond the Reach", "military:abroad");
        // the war beyond's laurel is the house's, not the Senate's triumph for a general, which asks three victories (the playtest of 2026-12,
        // W16: "The triumph is yours" beside "no triumph" on the General tab)
        if (w.HasFlag("triumph")) Add(Beyond, Good, $"The laurel of the war is your house's: {NationName("nation_subdued:")} pays tribute", "military:abroad");
        else if (w.HasFlag("nation_subdued")) Add(Beyond, Good, $"{NationName("nation_subdued:")} sues for peace and pays tribute", "military:abroad");
        if (w.HasFlag("war_lost_abroad")) Add(Beyond, Danger, "The war abroad is lost: the chair buys peace", "military:abroad");
        if (w.HasFlag("raided_by_nation")) Add(Beyond, Danger, $"Raiders of {NationName("raided_by:")} fell on your world", "military:abroad");
        if (w.HasFlag("nation_freed")) Add(Beyond, Info, "A tributary's treaty is done; its tribute stops", "military:abroad");
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("price_spike:")).Take(2)) { var gd = content.Market.Good(f["price_spike:".Length..]); var gs = w.Market?.Good(gd?.Id ?? ""); if (gd != null && gs != null) Add(Exchange, Info, PriceSpikeSays(w, content.Market, gd, gs), "exchange:goods:" + gd.Id); }   // dear against its usual price, which a fall on the year does not gainsay (round 3: "dear ... down 21% on the year")
        // the rushes (docs/BOOMS.md), and the house's convoys (docs/REGIONS_TRADE.md)
        if (w.HasFlag(RushSystem.BrokeMineFlag)) Add(Exchange, Danger, "A rush your house has money in has broken", "exchange:shares");
        else if (w.HasFlag(RushSystem.BrokeFlag)) Add(Exchange, Info, w.Market?.Rushes.LastOrDefault(r => r.Broke) is { } br ? $"{char.ToUpperInvariant(RushSystem.NameOf(w, br)[0])}{RushSystem.NameOf(w, br)[1..]} has broken" : "A rush has broken", "exchange:shares");
        if (w.HasFlag(RushSystem.NewFlag) && RushSystem.Newest(w) is { } nr) Add(Exchange, Info, $"{char.ToUpperInvariant(RushSystem.NameOf(w, nr)[0])}{RushSystem.NameOf(w, nr)[1..]} has begun: shares are being sold", "exchange:shares");
        if (w.HasFlag(ConvoySystem.LostFlag)) Add(Exchange, Danger, "A convoy of yours was taken on the lanes", "exchange:regions");
        if (w.HasFlag("market_crash")) Add(Exchange, Danger, "The Exchange has fallen a tenth in a year", "exchange:shares");
        if (w.HasFlag(VentureSystem.FailingFlag)) Add(Exchange, Danger, "A venture of yours has gone two years without a profit: one more and it is wound up", "exchange:ventures");
        if (w.HasFlag(VentureSystem.FailedFlag))
        {
            var gone = VentureSystem.WoundUpThisYear(w);
            if (gone.Count == 0) Add(Exchange, Danger, "A venture of yours has failed and been wound up", "exchange:ventures");
            foreach (var (name, came) in gone) Add(Exchange, Danger, $"Your {name} has failed and been wound up: {(came.Length > 0 ? char.ToLowerInvariant(came[0]) + came[1..] : "nothing came back")}", "exchange:ventures");
        }
        if (w.HasFlag("takeover_of_mine")) Add(Exchange, Danger, "Another house has taken control of a company you directed", "exchange:shares");
        if (w.HasFlag("stake_in_mine")) Add(Exchange, Info, "A rival holds a tenth or more of a company you direct", "exchange:shares");
        if (w.HasFlag("dividend_cut")) Add(Exchange, Info, "A company you hold has passed its dividend", "exchange:shares");
        if (w.HasFlag("bonds_offered")) Add(Exchange, Info, "The Reach is selling war bonds", "exchange:shares");
        if (w.HasFlag("shares_seized_mine")) Add(Exchange, Danger, "The throne has declared your shares forfeit", "exchange:shares");
        if (w.HasFlag("venture_offered") && (m.Assets?.Offers.Count ?? 1) > 0) Add(Exchange, Decision, "A venture is offered to you: the offer stands for the year", Asks(Questions.Venture + ":" + (m.Assets?.Offers.FirstOrDefault()?.Id ?? ""), "exchange:ventures"));
        if (w.HasFlag("project_stalled")) Add(Exchange, Danger, "A building site has stalled: the year's instalment was not met", "exchange:projects");
        if (w.HasFlag("first_refusal_taken")) Add(Exchange, Info, "The world's holder matched your price and took the venture first", "exchange:ventures");
        // a vote is declared for you as the house leans, or as your chancellor is told (SenateSystem.DefaultVote): an alert stands only for
        // a motion aimed at your house, one the chancellor brought to you, or a close one nobody will declare for you; one line a motion
        // (docs/QOL_PLAYTEST.md, items 1 and 2). It goes when you declare.
        foreach (var line in VotesToDeclare(w, house, m).Take(3)) Add(Vote, line.severity, line.text, "senate:chamber");
        // said by the year being played (persona playtest, round 2, D-07: "at the turn's end" in year XIX for a count at the end of year XX)
        if (w.HasFlag("election_near")) Add(Vote, Decision, $"The consuls are elected {(ElectionSystem.CountIn(w) <= 0 ? "at the end of this year" : ElectionSystem.CountIn(w) == 1 ? $"at the end of next year, year {w.Turn + 1}" : $"at the end of year {w.Turn + ElectionSystem.CountIn(w)}")}: stand, or see who the parties put up. Standing, or putting one of the house forward, takes {ElectionSystem.StandInfluence} influence, so keep it back; they are elected only every {ElectionSystem.Every} years", "senate:consuls");   // the playtest of 2026-12, C16: the influence spent before the count shut the head out for ten years
        if (w.HasFlag("consul_elected")) Add(Vote, Good, "You are elected consul", "senate:consuls");
        if (w.HasFlag("consul_lost")) Add(Vote, Info, "Your consulship has ended", "senate:consuls");
        if (w.HasFlag("vetoed_mine")) Add(Vote, Danger, "A consul has vetoed your motion", "senate:chamber");
        if (w.HasFlag("petition_refused")) Add(Estates, Danger, "The Senate turned a petition away: the estate's worlds stir", "laws:estates");
        if (w.HasFlag("petition_carried")) Add(Estates, Good, "The Senate heard a petition: the estate's regard rises", "laws:estates");
        if (w.HasFlag("embargoed")) Add(Exchange, Danger, "The Senate's embargo closes the exchanges to you", "senate:chamber");
        if (w.HasFlag("office_granted")) Add(Office, Good, "The Senate has commissioned you to an office", "senate:offices");
        if (w.HasFlag("office_lost")) Add(Office, Danger, w.HasFlag("treason") ? "Stripped of office for treason" : "Relieved of office by the Senate", "senate:offices");
        foreach (var sd in w.SeatDemands.Where(x => x.AgainstId == me.HouseId))
            Add(Holdings, Decision, (w.House(sd.ById)?.Name ?? "A house") + " asks you to give up " + (w.Holding(sd.HoldingId) is { } sh ? Counted.Mid(ProvinceSystem.What(sh, sd.Province)) : "a seat") + ": step down, or stand. To stand, or to leave it unanswered, is war with them", Asks(Questions.Seat + ":" + sd.Id, "galaxy:" + (w.Holding(sd.HoldingId)?.SystemId ?? "")));
        foreach (var (ph, pi) in w.ProvincesOf(me.HouseId).Where(x => x.i < x.h.Provinces.Count && x.h.Provinces[x.i].Dues >= ProvinceSystem.Heavy && !x.h.Provinces[x.i].Withheld).Take(1))
            Add(Holdings, Info, (w.House(ph.OwnerId)?.Name ?? "A house") + " asks heavy dues of " + ph.Provinces[pi].Name, "galaxy:" + ph.SystemId);
        if (OfficeToFill(w, content, house, m) is { } vacant) Add(Office, Info, vacant, "senate:move");
        if (w.HasFlag("faction_against_me")) Add(Vote, Danger, "A bench's leader has moved against you: its houses lean the way their leader votes", "senate:chamber");
        if (w.HasFlag("faction_formed")) Add(Vote, Info, "A bench has formed with you on it", "senate:chamber");
        if (w.HasFlag("faction_dissolved")) Add(Vote, Info, "Your bench has broken", "senate:chamber");
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("estate_hostile:")).Take(2)) Add(Estates, Danger, $"{content.Policies.Estate(f["estate_hostile:".Length..])?.Name ?? f} are hostile to the house", "laws:estates");
        if (w.HasFlag("governor_revolt")) Add(Governor, Danger, "A governor has declared a world for themselves", "worlds");
        if (w.HasFlag("freehold_of_ours")) Add(Holdings, Info, "A world of yours is a free hold: buy it back or take it", "galaxy:" + (m.Reclaims?.FirstOrDefault() is { } fr ? w.Holding(fr.HoldingId)?.SystemId ?? "" : ""));
        if (w.HasFlag("capital_taken")) Add(War, Good, "You hold the capital", "military:general");
        // the military depth (docs/MILITARY.md): battles about to be joined, crews and supply, the campaign, the Achilles name
        // (not where the battle is already joined: that one has its own alert, below)
        foreach (var sys in w.Fleets.Values.Where(f => f.OwnerId == house.Id && !f.Moving).Select(f => f.SystemId).Distinct().Where(sid => FleetSystem.BattleAt(w, sid) == null && w.Fleets.Values.Any(e => !e.Moving && e.SystemId == sid && e.OwnerId != house.Id && w.AtWar(house.Id, e.OwnerId))).Take(2))
        {
            var enemy = w.Fleets.Values.First(e => !e.Moving && e.SystemId == sys && e.OwnerId != house.Id && w.AtWar(house.Id, e.OwnerId));
            Add(War, Danger, $"Battle at {w.Galaxy?.System(sys)?.Name ?? sys} at the turn's end: {w.House(enemy.OwnerId)?.Name ?? "the enemy"} in the sky; set your stance", "galaxy:" + sys);
        }
        if (w.HasFlag("fleet_mutinous")) Add(Fleet, Danger, "A fleet has mutinied: hulls are deserting", "military:deck");
        else if (w.HasFlag("fleet_restive")) Add(Fleet, Danger, "A fleet's crews are restive and will not sail", "military:deck");
        if (w.HasFlag("out_of_supply")) Add(Fleet, Danger, "A fleet is out of supply: hulls will desert", "military:deck");
        else if (w.HasFlag("supply_low")) Add(Fleet, Info, "A fleet is running short of supply", "military:deck");
        if (w.HasFlag("campaign_over")) Add(Fleet, Info, "The campaign is over: the fleet is recalled", "military:deck");
        if (w.HasFlag("became_achilles")) Add(Military, Good, "The Reach speaks your name as it speaks of the Outrider's captain", "military:general");
        if (w.HasFlag("hulls_captured")) Add(Fleet, Good, "Prize crews have taken enemy hulls", "military:deck");
        if (w.HasFlag("capital_lost")) Add(War, Danger, "The capital is lost", "military:general");
        if (w.HasFlag("rebellion")) Add(Holdings, Danger, w.HoldingsOf(house.Id).FirstOrDefault(x => x.InRebellion) is { } rh ? Places.Holding(w, rh) + ", a world of yours, is in revolt" : "A world of yours is in revolt", "galaxy:" + (w.HoldingsOf(house.Id).FirstOrDefault(x => x.InRebellion)?.SystemId ?? ""));
        // the next rank is within reach: said the year it becomes so, and while it stays so (docs/PLAYTHROUGH.md, Medium, The Senate)
        if (progression is { } prog && prog.NextTitle(w, house.Id) is { } nextRank && prog.OpenRoads(w, w.ProtagonistId) is { Count: > 0 } roads0
            && roads0.Where(r => r != "petition" || !prog.Voted(nextRank) || prog.Senate?.PetitionOdds(w, house.Id, nextRank.Id) != null).ToList() is { Count: > 0 } roads)   // not a petition the chamber would throw out (C-10)
            Add(Office, Decision, RankWithinReach(nextRank.NameIn(w.Era), roads, prog.Voted(nextRank)), "senate:offices");
        if (w.HasFlag("fief_granted")) Add(Holdings, Good, w.IsImperium ? "You have been granted a fief" : "You have been entrusted with a world", "worlds");
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("house_fell:"))) Add(Houses, Info, $"{f["house_fell:".Length..]} has passed out of the rolls", "houses");
        if (m.GreatCrisis is { Stage: not null, Resolved: false } gc) Add(Crisis, Info, $"{gc.Name}: {gc.Stage}", CrisesTab);
        if (!w.Characters.Values.Any(c => c.Alive && c.HouseId == house.Id && c.Id != w.ProtagonistId)) Add(Family, Danger, "No heir: the line hangs by a thread", "dynasty:marriages");
        foreach (var su in w.Courtships.Where(x => x.Incoming)) Add(Family, Decision, $"{w.Char(su.SuitorId)?.Name} asks for {w.Char(su.TargetId)?.Name}'s hand: answer it", Asks(Questions.Suitor + ":" + su.Id, "dynasty:marriages"));
        foreach (var su in w.Courtships.Where(x => !x.Incoming && !x.Betrothed && x.SuitorId == w.ProtagonistId && x.RivalId.Length > 0 && x.RivalStanding > CourtshipSystem.Standing(w, x))) Add(Family, Danger, $"A rival is ahead in the suit for {w.Char(su.TargetId)?.Name}", "dynasty:marriages");
        if (w.Courtships.Any(x => !x.Incoming && !x.Betrothed && x.SuitorId == w.ProtagonistId && x.ActedTurn < w.Turn)) Add(Family, Decision, "Your suit waits on this year's attention", "dynasty:marriages");
        foreach (var su in w.Courtships.Where(x => !x.Incoming && x.Own && x.SuitorId != w.ProtagonistId && x.AskingSince >= 0 && !x.Forbidden)) Add(Family, Decision, $"{w.Char(su.SuitorId)?.Name} asks your leave to marry {w.Char(su.TargetId)?.Name}", Asks(Questions.Leave + ":" + su.Id, "dynasty:marriages"));
        if (w.HasFlag(EducationSystem.ResistsFlag)) Add(Family, Info, "A child of the house is set against their bent", "dynasty:upbringing");
        foreach (var ask in AmbitionSystem.Members(w, house).Where(x => x.Pursuit is { Request.Length: > 0 })) Add(Family, Decision, $"{ask.Name} {AmbitionSystem.RequestSays(w, ask)}", Asks(Questions.Request + ":" + ask.Id, "dynasty:ambitions"));
        if (LadderSystem.DutyOf(w, me.Id, LadderSystem.Hearing, LadderSystem.Appeal) is { } benchWork)
            Add(Duty, Decision, benchWork.Kind == LadderSystem.Appeal ? "An appeal waits before your bench" : "A hearing waits before your bench", Asks(Questions.Bench + ":" + benchWork.Id, "senate:duties"));
        // every office's charge, named (the persona round, the economic player: a second office's charge unseen, and legitimacy lost for it)
        var chargesWaiting = w.OfficeWork.Where(b => b.HolderId == me.Id && b.Kind == LadderSystem.Charge && b.Choice.Length == 0).Select(b => content.Offices.Def(b.RungId)?.Name ?? "an office of the Reach").ToList();
        if (chargesWaiting.Count == 1) Add(Duty, Decision, "The year's charge of your office waits on you: " + chargesWaiting[0], "senate:duties");
        else if (chargesWaiting.Count > 1) Add(Duty, Decision, $"The year's charges of your offices wait on you: {SenateSystem.AndList(chargesWaiting)}", "senate:duties");
        if (LadderSystem.DutyOf(w, me.Id, LadderSystem.Desk, LadderSystem.Posting, LadderSystem.Brief, LadderSystem.Ledgers, LadderSystem.Watch) is { } rankWork && DutyWaits(w, content, me, rankWork) is { } rankSays)
        {
            // left undone last year, this year's is a decision, not a note (persona playtest round 1, H-06: years of ledgers missed unseen)
            bool missed = rankSays.text == null && LadderSystem.RankLeftLastYear(w, me);
            string says = rankSays.text ?? rankWork.Kind switch { LadderSystem.Desk => "The year's returns are on your desk", LadderSystem.Posting => "You have a year ashore to spend", LadderSystem.Brief => "A brief has come to you", LadderSystem.Ledgers => "Your ledgers are on your desk", _ => "Your year as a junior officer is yours to spend" };
            Add(Duty, missed ? Decision : rankSays.severity, missed ? says + ", and last year's went undone" : says, "senate:duties");
        }
        if (LadderSystem.DutyOf(w, me.Id, LadderSystem.SeatKind) is { } seatWork && DutyWaits(w, content, me, seatWork) is { } seatSays) Add(Duty, seatSays.severity, seatSays.text ?? "Your year in the Senate is not yet spent", "senate:duties");
        if (LadderSystem.BusinessOf(w, me.Id) is { } officeWork)
            Add(Duty, Decision, officeWork.Kind == LadderSystem.Case ? "A case waits for your ruling as praetor" : officeWork.Kind == LadderSystem.Works ? "The works wait on you as aedile" : "The year's accounts wait on you as quaestor", Asks(Questions.Office + ":" + officeWork.Id, "senate:ladder"));
        if (LadderSystem.Active(w, content.Offices) && w.Emergency == null && LadderSystem.CountIn(w, content.Offices) <= 2 && !w.Candidacies.Any(x => x.CharacterId == me.Id) && LadderSystem.Next(w, content.Offices, me) is { } nextRung)
            Add(Office, Info, $"You could stand for {nextRung.Name.ToLowerInvariant()}: the election is {(LadderSystem.CountIn(w, content.Offices) is var cin && cin == 0 ? "at the end of this year" : "in " + Counted.Years(cin))}", "senate:ladder");
        if (w.HasFlag(PolitySystem.WarFlag)) Add(War, Danger, "Your state is at war for its independence: hold the region", "senate:orders");
        else if (w.HasFlag(PolitySystem.RefuseFlag)) Add(War, Decision, "You fought the one who now holds the throne, and you hold a region: you need not kneel", "senate:orders");
        if (TriumphSystem.Waiting(w, me.Id) is { } triumph) Add(Military, Decision, "The Senate has voted you a triumph: come home for it, or decline it and keep the fleet", Asks(Questions.Triumph + ":" + triumph.Turn, "military:general"));
        if (w.Recalls.FirstOrDefault(r => r.HouseId == me.HouseId) is { } recall)
            Add(Military, Decision, $"The Senate has ordered {(recall.CharacterId == w.ProtagonistId ? "you" : w.Char(recall.CharacterId)?.Name)} home by year {recall.Deadline}: answer it", Asks(Questions.Recall + ":" + recall.CharacterId, "military:general"));
        if (w.CivilWar is { } civil)
        {
            if (civil.HouseId == me.HouseId) Add(War, Danger, "Your house has taken up arms against the Senate: hold the capital's orbit or break the Senate's fleets", "military:general");
            else if (!civil.Declared.ContainsKey(me.HouseId)) Add(War, Decision, $"{w.Char(civil.GeneralId)?.Name} marches on the capital: declare for a side, or stand aside", Asks(Questions.CivilWar + ":" + civil.Since.ToString(System.Globalization.CultureInfo.InvariantCulture), "military:general"));
        }
        else if (w.HasFlag(CaesarSystem.GreatNameFlag) && w.Characters.Values.FirstOrDefault(c => c.Alive && c.Flags.Contains(CaesarSystem.GreatNameChar)) is { } rising)
            Add(Military, Danger, $"{rising.Name} of {w.House(rising.HouseId)?.Name} is a commander of the first rank, and loved: the Reach has few of these", "military:general");
        // the general as the General tab shows them now, not as the year opened (the playtest of 2026-12, I40: "the house's general has the
        // victories for a triumph" beside "1 of 3 victories toward a triumph" on the General tab)
        else if (CaesarSystem.Laureate(w, house) is { } laurelled && CaesarSystem.Laurels(w, laurelled) >= CaesarSystem.TriumphLaurels && !w.IsImperium)
            Add(Military, Info, TriumphSays(w, house, m, laurelled), TriumphMovable(m) ? "senate:move" : "senate:chamber");
        // one who is only old has nothing a physician can treat, and the red alert that sent them to a locked button said there was (the price
        // trend, 2026-12-24: "a permanent red alert with no cure")
        if (me.Health < LifeSystem.Sound && !(me.Health >= LifeSystem.Cap(me) && !me.Flags.Contains(LifeSystem.IllChar))) Add(Health, Danger, me.Health < LifeSystem.Frail ? "Your health is failing" : "You are ailing", Physicians);
        if (me.Flags.Contains(LifeSystem.IllChar)) Add(Health, Danger, "You are ill", Physicians);
        if (w.HasFlag(WealthSystem.DebtFlag)) Add(Money, Danger, "One of the house is in debt", "house:purse");
        // with how long they wait: one who goes unanswered goes, and says so only then (round 4, veteran C13: "waited 2 years for an answer
        // and has gone", of a request never seen)
        foreach (var pe in house.Petitions) if (w.Char(pe.PersonId) is { Alive: true } asker)
            Add(Household, Decision, $"{asker.Name} asks for a place in your household, {(pe.Since + HouseholdSystem.PetitionYears <= w.Turn ? $"and this is the last year {Pronoun.He(asker)} will wait" : $"and will wait to the end of year {pe.Since + HouseholdSystem.PetitionYears}")}", Asks(Questions.Door + ":" + pe.PersonId, "house:household"));
        if (house.Duties.Any(du => w.Char(du.HolderId)?.Flags.Contains(HouseholdSystem.SkimmingChar) == true)) Add(Household, Danger, "The steward's accounts do not add up", "house:council");
        if (house.Court.Any(r => r.UnpaidYears > 0)) Add(Household, Danger, "The household's wages are unpaid", "house:court");
        if (w.MarriageOf(w.ProtagonistId) is { Estranged: true }) Add(Family, Danger, "You and your spouse live apart", "dynasty:marriages");
        // with whether anything in reach answers it, and straight to the crisis itself (the persona round, the political player: "'Crises: 1' just
        // opens the Senate offices page with no explanation of what the crisis is")
        if (m.Crises != null) foreach (var c in m.Crises.Active)
            Add(Crisis, Danger, $"Crisis: {c.Name}, severity {c.Severity}: {(c.Dampers.Any(d => d.Available) ? "you can answer it this year" : c.Dampers.Count > 0 ? "nothing you hold answers it this year" : "it must wind down by itself")}", CrisesTab);
        EmptyPosts.Alerts(w, content, list);   // a post a death or a succession emptied, each with the best to take it (docs/HOUSEHOLD.md, "Posts a death empties")
        // and whatever else the game waits on: a slight, a pact, a scheme, a battle and the throne's advice had no alert of their own, so the only
        // sign of a deadline was a line in the list of reports (tools/browser/answers.js, 2026-12-23)
        foreach (var q in m.Briefing.Where(b => !b.Resolved).Select(b => b.Item.Question).OfType<Question>())
            if (!list.Any(x => x.Go == Report + q.Key || q.Go.Length > 0 && x.Go == q.Go))
                Add(q.Kind is Questions.Battle or Questions.Landing ? Military : q.Kind is Questions.Evening or Questions.Naming ? Family : q.Kind is Questions.Slight or Questions.CalledOut or Questions.Favour or Questions.Pact or Questions.Scheme ? Houses : Duty, Decision, $"{q.Title}: it waits on your answer", Report + q.Key);
        if (DuelCalls.Owed(w) is { } owed && DuelCalls.Foe(w, owed) is { } across) Add(Duty, Decision, $"You have agreed to meet {across.Name} on the field: go, before the year is out", Duel + owed);
        // with the accounts kept for the player, the market's news and next year's fuel are the steward's to read (docs/HOUSEHOLD.md, "Kept by your
        // steward"): what still shows is what is lost, and what only the head can answer
        if (HouseholdSystem.KeptFor(w, house)) list.RemoveAll(a => (a.Kind == Exchange && a.Severity is Info or Good) || (a.Go == Fuel && !FleetSystem.DryTanks(w, house.Id)));
        return list.Select((a, i) => (a, i)).OrderBy(x => Rank(x.a.Severity)).ThenBy(x => x.i).Select(x => x.a).ToList();
    }

    /// <summary>Where an alert for a question the game is waiting on goes: "report:" and the question's key opens its report.</summary>
    public const string Report = "report:";
    /// <summary>Where an alert about a meeting agreed to goes: "duel:" and its key (DuelCalls) opens the field.</summary>
    public const string Duel = "duel:";
    /// <summary>Where the alerts that answer a thing go (docs/QOL_PLAYTEST.md, item 3: each alert opens the control that answers it): the
    /// physicians (You, A life); the governor's chair of a world, open, on House, Estate ("house:estate:" and the world's id); the wars and
    /// their terms (Military, Wars); helium-3 on the Exchange.</summary>
    /// <summary>Where an alert about a crisis goes: the Senate's offices, scrolled to its Crises.</summary>
    public const string CrisesTab = "senate:crises";
    public const string Physicians = "you:life", GovernorChair = "house:estate:", Wars = "military:wars", Fuel = "exchange:goods:" + Resource.Helium3;
    /// <summary>Where an alert about one person goes: "person:" and their id opens that person's card, with what may be done for them there
    /// (the physicians for one of the house who is ill). Your own health opens on <see cref="Physicians"/>.</summary>
    public const string PersonGo = "person:";
    public static string Person(string id) => PersonGo + id;
    /// <summary>The fuel alert comes this many years before the tanks run dry (docs/QOL_PLAYTEST.md, item 6).</summary>
    public const int FuelWarnYears = 2;

    /// <summary>The tanks will be dry within <see cref="FuelWarnYears"/> years at what the fleets burn and the house brings up, said in a line;
    /// null while they last longer, fill, or burn nothing (the same forecast as Military's "years of fuel").</summary>
    public static string? FuelRunsOut(World w, ContentDatabase content, House house, CourtModel m)
    {
        var o = AdvisorReports.Helium3Outlook(w, content, house, m.Ahead); if (o.Burned <= 0) return null;   // the year ahead's helium-3, as the top bar and the fuel panel read it
        if (o.Years < 0 || o.Years > FuelWarnYears) return null;
        return $"Fuel runs short: {(o.Years == 0 ? "the tanks are dry within the year" : $"the tanks are dry in {Counted.Years(o.Years)}")}, with {o.InTanks} helium-3 in them, {(o.BroughtUp > 0 ? $"{o.BroughtUp} coming up" : "none coming up")}{(o.ByOrders < 0 ? $", {-o.ByOrders} sold by your standing order" : "")} and {o.Burned} burned a year. Buy it on the Exchange, or build a skimmer";
    }

    /// <summary>The friend a vote nobody asked you about would hurt: a head who thinks well of you, and you of them, at whose house the motion
    /// strikes or whose house stands against an Act, where your house, left alone, votes for it. Null when there is none
    /// (the price trend, 2026-12-24: "my house voted for a law that hurt my friend, and nobody asked me").</summary>
    private static Character? HurtFriend(World w, House house, Motion x, MotionCard? card)
    {
        if (card is not { Default: > 0 } || x.Votes.ContainsKey(house.Id) || w.Protagonist is not { } me || x.ProposerHouseId == house.Id) return null;
        Character? Friend(string houseId) => houseId != house.Id && w.House(houseId) is { } h && Economy.HeadOf(w, h) is { Alive: true } head
            && w.MarriageOf(me.Id)?.Has(head.Id) != true
            && (w.GetRelationship(head.Id, me.Id)?.Disposition ?? 0) >= FriendAt && (w.GetRelationship(me.Id, head.Id)?.Disposition ?? 0) >= FriendAt ? head : null;
        if (SenateSystem.StrikesKinds.Contains(x.Kind)) return Friend(x.TargetId);
        return x.LawId.Length == 0 ? null : card.Stances.Where(s => s.Stance < 0).Select(s => Friend(s.HouseId)).Where(h => h != null)
            .OrderByDescending(h => w.GetRelationship(h!.Id, me.Id)!.Disposition).ThenBy(h => h!.Id, StringComparer.Ordinal).FirstOrDefault();
    }
    /// <summary>How well two heads must think of each other for a vote to be against a friend: what "The Senate's Act Falls on a Friend" asks.</summary>
    public const int FriendAt = 20;

    /// <summary>The motions that want your own vote, one line each: one aimed at your house, one your chancellor brought to you, or a close one
    /// nobody will declare for you. The rest are declared for you as the house leans or as the chancellor is told (SenateSystem.DefaultVote),
    /// and the chamber shows how.</summary>
    public static IEnumerable<(string severity, string text)> VotesToDeclare(World w, House house, CourtModel m)
    {
        var docket = m.Senate?.Docket ?? (IReadOnlyList<MotionCard>)Array.Empty<MotionCard>();
        foreach (var x in w.Motions.Where(x => x.Open).OrderBy(x => x.ProposedTurn).ThenBy(x => x.Id, StringComparer.Ordinal))
        {
            var card = docket.FirstOrDefault(c => c.Id == x.Id);
            bool aimed = x.TargetId == house.Id && x.ProposerHouseId != house.Id, upstairs = w.WorldCounters.ContainsKey(HouseholdSystem.UpstairsKey(x.Id));
            // a motion that strikes at the house stands in the alerts until it is counted, declared or not, with how it stands (the playtest
            // of 2026-12, C16: a recall of the house's general carried 113 to 24, the chancellor having declared the house against it, and no
            // alert or brief ever named it)
            bool strikes = aimed && (card?.AgainstMe == true || SenateSystem.StrikesKinds.Contains(x.Kind));
            if (x.Votes.ContainsKey(house.Id) && !strikes) continue;
            bool close = card is { Close: true } && card.DefaultBy != SenateSystem.ByChancellor;
            bool takes = card is { TakesOffice.Length: > 0 };   // a motion that would put the house out of an office (round 3)
            var hurt = HurtFriend(w, house, x, card);
            if (!aimed && !upstairs && !close && !takes && hurt == null) continue;
            string name = card?.KindName ?? x.Kind, when = x.ProposedTurn < w.Turn ? "counted at this year's end" : "counted next year";
            string left = card == null ? "" : x.Votes.TryGetValue(house.Id, out int cast) ? $"; {(x.Declared.ContainsKey(house.Id) ? "you have" : "your chancellor has")} declared your house {(cast > 0 ? "for it" : cast < 0 ? "against it" : "standing aside")}"
                : $"; left alone, your house {(card.Default > 0 ? "votes for it" : card.Default < 0 ? "votes against it" : "stands aside")}{(card.DefaultBy == SenateSystem.ByChancellor ? ", as your chancellor is told" : ", as it leans")}";
            // "against" only for a motion that strikes at the house; a recognition or a commission of it is a motion on it (persona playtest,
            // round 1, C-09: "A motion against your house ... Recognition", moved by an ally)
            bool hostile = card?.AgainstMe == true || SenateSystem.StrikesKinds.Contains(x.Kind);
            string what = card == null ? name : FirstSentence(card.Text);
            string text = takes && !(aimed && hostile) ? $"A motion would put your house out of an office: {name}, moved by {card!.ProposerName}, {when}. {card.TakesOffice.TrimEnd('.')}{left}"
                : aimed ? (hostile ? $"A motion against your house is before the Senate: {name}{RecallOf(w, x, house)}, moved by {card?.ProposerName ?? x.ProposerHouseId}, {when}{(card != null ? $", {card.ForWeight} to {card.AgainstWeight} as the houses lean now" : "")}{left}" : $"A motion on your house is before the Senate: {what}, {when}{left}")
                : hurt != null ? $"Your house is about to vote against a friend: {name}, {when}. {hurt.Name}, who thinks well of you, {(x.TargetId == hurt.HouseId ? "is the one it is aimed at" : "stands against it")}{left}"
                : upstairs ? $"Your chancellor brings you the vote on {name}, {when}{left}"
                : $"{(card!.Narrow ? "A close vote in the Senate" : "A vote your house could turn in the Senate")}: {name}, {card.ForWeight} to {card.AgainstWeight}, {when}{left}";   // a wide count is not called close (persona playtest E8)
            yield return (aimed && hostile || takes ? Danger : Decision, text);
        }
    }
    /// <summary>Whom a recall of the house's general would bring home, after the motion's name: " of you", " of Dorn, your house's general";
    /// "" for any other motion.</summary>
    public static string RecallOf(World w, Motion x, House house) =>
        x.Kind != "recall" || CaesarSystem.GeneralOf(w, house) is not { } g ? "" : g.Id == w.ProtagonistId ? " of you" : $" of {g.Name}, your house's general";
    /// <summary>A motion's words to their first full stop, without it: "House Aurelian moves that the Senate recognise the title and standing of House Serval".</summary>
    private static string FirstSentence(string text) { int at = text.IndexOf(". ", StringComparison.Ordinal); return (at > 0 ? text[..at] : text).TrimEnd('.'); }

    /// <summary>An office of the Reach that stands vacant, said only when your house could act on it: one of the house has what the office asks,
    /// and the house may move motions, so its commission can be moved (Senate, Motions). Null otherwise (docs/QOL_PLAYTEST.md, item 2: it
    /// stood for 37 years when nothing could be done about it).</summary>
    public static string? OfficeToFill(World w, ContentDatabase content, House house, CourtModel m)
    {
        if (m.Senate is not { MayPropose: true, Embargoed: false, MoveBarred: null }) return null;   // a house that may move nothing now is not told to move it
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("office_vacant:", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
            if (content.Offices.Def(f["office_vacant:".Length..]) is { Elected: false } def && OfficeSystem.Candidate(w, def, house.Id) is { } who
                && !w.Motions.Any(x => x.Open && x.OfficeId == def.Id))   // a commission for it already before the chamber is not a vacancy to move (persona playtest E13)
                return $"The office of {def.Name} stands vacant, and {(who.Id == w.ProtagonistId ? "you have" : who.Name + " has")} what it asks: move the commission in the Senate";
        return null;
    }

    /// <summary>The nudge to rise a rung, with the forecast where the Senate votes it (persona playtest, round 2, C-10: "You could rise to
    /// Legate now" at 2 for and 177 against): "You could rise to Legate now: petition the Senate; as the houses lean today it would fail,
    /// 60 to 92". Quiet when the petition would fail by more than a third of the chamber and it is the only road.</summary>
    public static string? RiseSays(World w, House house, ProgressionSystem? prog, string title, PathOption road)
    {
        string says = "You could rise to " + title + " now: " + road.Label.ToLowerInvariant();
        if (road.Id != "petition" || prog is null || prog.NextTitle(w, house.Id) is not { } next || !prog.Voted(next) || prog.Senate is not { } senate) return says;
        return senate.PetitionOdds(w, house.Id, next.Id) is { } odds ? says + "; " + odds : null;
    }

    /// <summary>Whether the triumph can be moved now by the player's house: the Motions tab offers it unbarred (persona playtest, round 2, C-09).</summary>
    public static bool TriumphMovable(CourtModel m) => m.Senate is { MayPropose: true, Embargoed: false, MoveBarred: null } sen && sen.Proposals.FirstOrDefault(p => p.KindId == "triumph") is { Refusal: null, Targets.Count: > 0 };
    /// <summary>The general's laurels: move the triumph, or why it cannot be moved now and when it can.</summary>
    private static string TriumphSays(World w, House house, CourtModel m, Character general)
    {
        int l = CaesarSystem.Laurels(w, general);
        string who = (general.Id == w.ProtagonistId ? "You have " : $"{general.Name}, the house's general, has ") + $"{l} {(l == 1 ? "victory" : "victories")} since {(CaesarSystem.Triumphs(w, general) > 0 ? "the last triumph" : "the house's story began")}, and a triumph asks {CaesarSystem.TriumphLaurels}";
        if (TriumphMovable(m)) return $"{who}: move it in the Senate";
        string why = m.Senate?.MoveBarred ?? m.Senate?.Proposals.FirstOrDefault(p => p.KindId == "triumph")?.Refusal ?? "your house may not move a motion now";
        return $"{who}. "
            + (why.StartsWith("the docket is full", StringComparison.Ordinal) ? "A triumph is yours to ask for when a place opens on the docket, at the year's end" : "It cannot be moved now: " + why.TrimEnd('.'));
    }

    /// <summary>Whether a duty of the year asks for an alert: (null text) for the usual line while it waits on you; nothing when it is kept
    /// every year as last year and can be done; a warning when it is kept but cannot be done this year.</summary>
    private static (string severity, string? text)? DutyWaits(World w, ContentDatabase content, Character me, OfficeBusiness duty)
    {
        var (kept, refusal) = LadderSystem.KeptFor(w, content.Offices, me, duty);
        if (kept == null) return (Info, null);
        if (refusal == null) return null;
        return (Decision, $"You keep to \"{LadderSystem.DutyLabel(kept)}\" every year, and this year it cannot be done: {refusal}");
    }

    /// <summary>"The rank of Legate is within reach: by petition, the house's standing being enough, or by force, the house having the ships"</summary>
    /// <summary>A good dear on the Exchange, at the price the Exchange shows (under an edict's ceiling where one stands), and for men, what
    /// hiring one out fetches (round 4, the newcomer, I19/I17: "Manpower dear ... at 282% of its usual price" beside the Exchange's 250, the
    /// edict's ceiling, and 67 a man for hiring out).</summary>
    public static string PriceSpikeSays(World w, MarketCatalog market, GoodDef gd, GoodState gs)
    {
        double shown = MarketSystem.PriceOf(w, market, gd.Id); bool held = shown < gs.Price - 0.005;
        string says = $"{gd.Name} dear on the Exchange, at {Math.Round(shown / Math.Max(0.01, gd.Base) * 100):0}% of its usual price{(held ? ", held there by a ceiling on its price" : "")}: {gs.Cause}";
        if (gd.Id == Resource.Manpower) says += $". Hired out, a man fetches {Praetoria.Core.Money.Exact((long)Math.Floor(HireOut.UnitPrice(w, market) * Praetoria.Core.Money.PerUnit + 1e-6))}, after the brokers' cut";
        return says;
    }
    public static string RankWithinReach(string rank, List<string> roads, bool voted = false)
    {
        var says = roads.Select(r => r == "petition" ? (voted ? "by petition to the Senate, which votes on it: the house has the standing, and the land or the seats" : "by petition, the house's standing being enough") : r == "claim" ? "by the claim the house holds" : "by force, the house having the ships");
        return "The rank of " + rank + " is within reach: " + string.Join(", or ", says);
    }

    /// <summary>The owner's style for anything a player reads (docs/VISUAL_SYSTEM.md 1.9): no em dashes.</summary>
    public static string Plain(string s) => s.Replace(" \u2014 ", ": ").Replace("\u2014", ", ");
}
