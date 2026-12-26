using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Schemes against a person (docs/LIFE.md, "Schemes"; the persona playtest, round 1, I-18: "I could not plot against a person"). The head
/// of a house sets agents on someone of another house: to discredit them (their renown and their house's legitimacy), to befriend them
/// (a hold over them, called in once), or to unearth a secret (a misdeed on the record, for a court). A scheme grows year by year as a
/// courtship does, by the schemer's intrigue against the watch the target's house keeps; at 100 it comes to its end, works or does not,
/// and may be traced; each year until then it may be found out. The houses of the Reach scheme against the player the same way, and an
/// alert says so when one is found out. The knife stays what it was (Commands.AssassinateCommand). Every draw is a hash of the scheme and
/// the year, so no die of the world's own is thrown.
/// </summary>
public static class SchemeSystem
{
    public const string Discredit = "discredit", Befriend = "befriend", Secret = "secret", Spy = "spy", Steal = "steal";
    /// <summary>What agents may be set to on a person of another house (the persona playtest, round 2, E-01: "Agents do one thing"): the three
    /// that work on the person, then spying on their house and stealing from it.</summary>
    public static readonly string[] Kinds = { Discredit, Befriend, Secret, Spy, Steal };
    /// <summary>The misdeed a secret unearthed puts on the record (LadderSystem.DeedSays says it).</summary>
    public const string SecretDeed = "secret";

    public const int AgentCost = 1, MaxSchemes = 3;
    // how fast: points a year toward 100
    public const int PaceBase = 20, PacePerIntrigue = 4, PaceSchemer = 6, PacePerWatch = 3, PaceLeast = 8, PaceMost = 45;
    // the end: the chance it works, and of its being traced, in hundredths
    public const int WorkPerIntrigue = 4, WorkPerWatch = 4, WorkLeast = 10, WorkMost = 90;
    public const int TraceBase = 30, TracePerIntrigue = 3, TracePerWatch = 4, TraceFailed = 20, TraceLeast = 5, TraceMost = 80;
    // found out in a year, in hundredths
    public const int FoundBase = 4, FoundPerWatch = 2, FoundLeast = 1, FoundMost = 20;
    // what comes of it
    public const int DiscreditLegitimacy = 4, HoldRegard = 15, TracedRegard = 25, TracedLegitimacy = 2, CallInRegard = 15, CallInConsent = 20;
    // the houses of the Reach against you: a head who thinks this little of you, one year in this many, with no more than this many at once
    public const int AiHateAt = -30, AiOneIn = 6, AiMostAtOnce = 2;
    // spying (E-01): what is learned is known this many years; stealing: a tenth of its credits, to this many hundreds, or this many of a good
    public const int SpyYears = 5, StealShare = 10, StealMost = 20, StealGoods = 3, StealRegard = 40, StealLegitimacy = 5;
    // the house's own guard (E-01): agents kept home this year, at most this many; each takes this much off the chance a scheme against the
    // house works and adds this much to the chance it is found, and to the chance it is traced
    public const int GuardMost = 3, GuardWorks = 6, GuardFound = 4, GuardTraced = 4;
    // answering a scheme found against you (E-04): exposed in the Senate, bought off, or let known
    public const int ExposeInfluence = 1, ExposeLegitimacy = 3, ExposeLean = 1, ExposeYears = 1, BuyCredits = 5, BoughtYears = 8, KnownRegard = -5, KnownFound = 10, KnownYears = 10;

    /// <summary>A chance, as every screen says one: "35 in 100" (the persona playtest, round 2, E-01: never "35 %").</summary>
    public static string In100(int percent) => $"{Math.Clamp(percent, 0, 100)} in 100";
    /// <summary>What agents are for and where they are sent, for the Agents pool's tooltip (E-01).</summary>
    public const string AgentsDo = "Agents are sent on quiet business. On a house's page, under The people, each person's Agents menu: discredit them, win them over, dig up a secret, spy on their house, steal from it, or arrange an accident, each with its cost, the years it takes, and its odds of working and of being traced. Who they are matters: their own wits and wariness, and what they are like. The same menu keeps agents home to guard your house. A person's card says when your agents are at work on them, and its Schemes tab has the scheme as it stands.";

    /// <summary>The agents the house keeps home this year to guard it (E-01): 0 when none were kept, or they were kept in another year.</summary>
    public static int GuardOf(World w, string houseId) => w.Counter(GuardYearKey(houseId)) == w.Turn ? Math.Clamp(w.Counter(GuardKey(houseId)), 0, GuardMost) : 0;
    private static string GuardKey(string houseId) => "agents_guard:" + houseId;
    private static string GuardYearKey(string houseId) => "agents_guard_year:" + houseId;
    /// <summary>Keep one more agent home this year.</summary>
    public static void KeepGuard(World w, string houseId) { int n = GuardOf(w, houseId) + 1; w.WorldCounters[GuardKey(houseId)] = n; w.WorldCounters[GuardYearKey(houseId)] = w.Turn; }
    /// <summary>What the guard does, in words.</summary>
    public static string GuardSays(World w, string houseId)
    {
        int n = GuardOf(w, houseId);
        return (n > 0 ? $"{Counted.Agents(n)} {(n == 1 ? "is" : "are")} kept home this year. " : "") + $"Each agent kept home this year takes {GuardWorks} in 100 off the chance any scheme against your house works, and adds {GuardFound} in 100 to the chance it is found out and {GuardTraced} to the chance it is traced. At most {GuardMost}; they go back to other work when the year ends.";
    }
    /// <summary>The house is spied on by this house's agents until the end of this year, or 0.</summary>
    public static int SpiedUntil(World w, string byHouseId, string onHouseId) => w.Counter($"spied:{byHouseId}:{onHouseId}") is var y && y >= w.Turn ? y : 0;
    /// <summary>What the agents of <paramref name="by"/> have learned of the house they spy on (E-01, "Spy on the house"): what its head thinks of
    /// you and whether it means to move against you this year, the motions it has before the Senate, the provinces it has demanded, the wars it
    /// is in and the fleet it has, its pact, and the schemes its people run against your house. Empty when it is not spied on.</summary>
    public static List<string> Learned(World w, House by, House on, Func<string, string> motionName)
    {
        var lines = new List<string>();
        if (SpiedUntil(w, by.Id, on.Id) == 0 || Economy.HeadOf(w, on) is not { } head || Economy.HeadOf(w, by) is not { } me) return lines;
        int regard = Opinion.Of(w, head, me); string provoked = Opposition.Provoked(w, head, me);
        bool means = regard <= Opposition.HateAt || provoked.Length > 0;
        lines.Add($"{head.Name} thinks {Counted.Figure(regard)} of you. " + (means
            ? $"{Pronoun.HeCap(head)} means to move against your house: {In100(Opposition.Chance(w, on, head, regard, provoked))} this year, by a censure, a charge or a suit."
            : $"{Pronoun.HeCap(head)} has no plan against your house this year."));
        foreach (var m in w.Motions.Where(m => m.Open && m.ProposerHouseId == on.Id).OrderBy(m => m.Id, StringComparer.Ordinal))
            lines.Add($"Before the Senate: its motion, {motionName(m.Kind)}{(w.House(m.TargetId) is { } th ? " against " + (th.Id == by.Id ? "your house" : th.Name) : "")}.");
        foreach (var d in w.SeatDemands.Where(d => d.ById == on.Id).OrderBy(d => d.Id, StringComparer.Ordinal))
            lines.Add($"It has demanded a province of {(d.AgainstId == by.Id ? "your house" : w.House(d.AgainstId)?.Name ?? "another house")}, in year {d.Turn}.");
        var foes = w.EnemiesOf(on.Id).Select(id => w.House(id)?.Name ?? "").Where(n => n.Length > 0).OrderBy(n => n, StringComparer.Ordinal).ToList();
        lines.Add((foes.Count > 0 ? $"It is at war with {string.Join(" and ", foes)}. " : "It is at war with nobody. ")
            + $"It has {Counted.Hulls(FleetSystem.StrengthOf(w, on.Id))}, and your house {Counted.Hulls(FleetSystem.StrengthOf(w, by.Id))}.");
        if (HousePacts.Of(w, on.Id) is { } p && w.House(p.Other(on.Id)) is { } ally)
            lines.Add($"It has a pact with {(ally.Id == by.Id ? "your house" : ally.Name)} to year {p.Until}: if either is attacked, the other joins the war.");
        foreach (var s in w.Schemes.Where(s => !s.Held && w.Char(s.OwnerId)?.HouseId == on.Id && w.Char(s.TargetId)?.HouseId == by.Id).OrderBy(s => s.Id, StringComparer.Ordinal))
            if (w.Char(s.OwnerId) is { } owner && w.Char(s.TargetId) is { } t)
                lines.Add($"{owner.Name} has agents set to {Verb(s.Kind)} {NameOf(w, t)}, since year {s.Since}: {s.Progress} of 100.");
        return lines;
    }
    /// <summary>A scheme of this kind on this person in a few words, for a menu: its cost, the years to its end, and its odds (E-01). The years
    /// are said as the years to its end, so a spy's are not read as the years its news is known (the playtest of 2026-12, D5).</summary>
    public static string NoteOf(World w, string kind, Character owner, Character t)
    {
        int years = YearsTo(w, kind, owner, t);
        return $"{Counted.Agents(AgentCost)} · {Counted.Years(years)} to its end · {In100(Works(w, kind, owner, t))} works · {In100(TracedAll(w, kind, owner, t))} traced";
    }
    /// <summary>The years a scheme of this kind would take from its start.</summary>
    public static int YearsTo(World w, string kind, Character owner, Character t) => (int)Math.Ceiling(100.0 / Pace(w, owner, t, kind));
    /// <summary>A house the player's has let know it knows of a scheme of its: the next is likelier found, until this year (E-04).</summary>
    private static string KnownKey(string ownerHouseId, string targetHouseId) => $"scheme_known:{ownerHouseId}:{targetHouseId}";
    /// <summary>A schemer whose witness the player bought: they scheme no more against the house until this year (E-04).</summary>
    public static string BoughtKey(string ownerId) => "scheme_bought:" + ownerId;

    public static string Name(string kind) => kind switch { Discredit => "Discredit", Befriend => "Befriend", Secret => "Unearth a secret", Spy => "Spy on the house", Steal => "Steal from the house", _ => kind };
    /// <summary>What a scheme of this kind does when it works, said of its target.</summary>
    public static string Does(string kind, Character t) => kind switch
    {
        Discredit => $"A story put about the Reach: {Pronoun.His(t)} renown falls, and {Pronoun.His(t)} house loses {DiscreditLegitimacy} legitimacy.",
        Befriend => $"A friendship made on purpose: {Pronoun.He(t)} {Pronoun.Verb(t, "think", "thinks")} {HoldRegard} better of you, and you hold {Pronoun.Him(t)}. Called in once, {Pronoun.His(t)} house speaks for you: its head thinks {CallInRegard} better of you, and the family's yes in each of your courtships with it is {CallInConsent} higher.",
        Secret => $"Something {Pronoun.He(t)} or {Pronoun.His(t)} house did and never answered for, found and put to a name: it goes on the record, where a court may hear it.",
        Spy => $"Your agents in {Pronoun.His(t)} house: for {Counted.Years(SpyYears)} you know what its head means to do, the motions it will move, the wars it weighs and the schemes it runs against you. It is shown on its page.",
        Steal => $"A store of {Pronoun.His(t)} house's treasury taken: a tenth of its credits, to {Money.Credits(StealMost)}, or {StealGoods} of a good it holds. Traced, it is a feud: every one of the house thinks {StealRegard} worse of you, and your house loses {StealLegitimacy} legitimacy.",
        _ => ""
    };

    /// <summary>The watch the target's house keeps: the best intrigue of its head and its spymaster, and its guard at court.</summary>
    public static int Watch(World w, Character t)
    {
        var house = w.House(t.HouseId); if (house == null) return 0;
        int head = Economy.HeadOf(w, house)?.Skill("intrigue") ?? 0;
        int spy = house.Duty(HouseholdSystem.Spymaster) is { } d && w.Char(d.HolderId) is { Alive: true } sm ? sm.Skill("intrigue") : 0;
        return Math.Max(head, spy) + CourtSystem.Skill(w, house.Id, CourtSystem.Guard);
    }
    /// <summary>The schemer's own hand: their intrigue.</summary>
    public static int Hand(Character owner) => owner.Skill("intrigue");
    /// <summary>The target's own wariness (the playtest of 2026-12, D5: the odds were the same to the point for a head with law and oratory 5
    /// and a schemer with intrigue 3): half their intrigue, a point more for a schemer, who knows the trade, and two for the suspicious.</summary>
    public static int Wary(Character t) => t.Skill("intrigue") / 2 + (t.AptitudeTraits.Contains("Schemer") ? 1 : 0) + (t.AptitudeTraits.Contains("Paranoid") ? 2 : 0);
    /// <summary>All the watch kept on one person: their house's and their own.</summary>
    public static int WatchOn(World w, Character t) => Watch(w, t) + Wary(t);
    /// <summary>How much quicker or slower a kind of scheme goes than the rest: agents placed in a house's service and a story put about go
    /// quicker; a friendship made on purpose goes slower.</summary>
    public static int KindPace(string kind) => kind switch { Spy => 6, Discredit => 3, Befriend => -3, _ => 0 };
    /// <summary>What the target is like, for the kind of scheme: a story sticks less to one who speaks well; one who is ruthless or cruel has
    /// more to be found, the honourable and the just less; a friendship goes by what they think of you.</summary>
    public static int KindWorks(World w, string kind, Character owner, Character t) => kind switch
    {
        Discredit => -2 * t.Skill("oratory"),
        Befriend => Math.Clamp(Opinion.Of(w, t.Id, owner.Id), -40, 40) / 2,
        Secret => (t.NatureTraits.Contains("Ruthless") || t.NatureTraits.Contains("Cruel") ? 10 : 0) - (t.NatureTraits.Contains("Honorable") || t.NatureTraits.Contains("Just") ? 10 : 0),
        _ => 0
    };

    public static int Pace(World w, Character owner, Character t, string kind = "") =>
        Math.Clamp(PaceBase + KindPace(kind) + PacePerIntrigue * Hand(owner) + (owner.AptitudeTraits.Contains("Schemer") ? PaceSchemer : 0) - PacePerWatch * WatchOn(w, t), PaceLeast, PaceMost);
    /// <summary>The chance, in hundredths, that it works at its end.</summary>
    public static int Works(World w, string kind, Character owner, Character t)
    {
        int b = kind switch { Discredit => 55, Befriend => 45, Spy => 55, Steal => 40, _ => 45 } + KindWorks(w, kind, owner, t);
        return Math.Clamp(b + WorkPerIntrigue * Hand(owner) - WorkPerWatch * WatchOn(w, t) - GuardWorks * GuardOf(w, t.HouseId), WorkLeast, WorkMost);
    }
    /// <summary>The chance, in hundredths, that it is traced to the schemer at its end (more when it fails).</summary>
    public static int Traced(World w, Character owner, Character t, bool failed = false) =>
        Math.Clamp(TraceBase - TracePerIntrigue * Hand(owner) + TracePerWatch * WatchOn(w, t) + GuardTraced * GuardOf(w, t.HouseId) + (failed ? TraceFailed : 0), TraceLeast, TraceMost);
    /// <summary>The chance, in hundredths, that it is found out in a year before its end.</summary>
    public static int Found(World w, Character owner, Character t) =>
        Math.Clamp(FoundBase + FoundPerWatch * WatchOn(w, t) - Hand(owner) + GuardFound * GuardOf(w, t.HouseId) + (w.Counter(KnownKey(owner.HouseId, t.HouseId)) >= w.Turn ? KnownFound : 0), FoundLeast, FoundMost + KnownFound);
    /// <summary>The chance, in hundredths, that it is traced to the schemer at its end, all told: traced when it works, and the more when it fails.</summary>
    public static int TracedAll(World w, string kind, Character owner, Character t)
    {
        int works = Works(w, kind, owner, t);
        return (works * Traced(w, owner, t) + (100 - works) * Traced(w, owner, t, failed: true) + 50) / 100;
    }
    /// <summary>How many years it would take from where it stands.</summary>
    public static int YearsLeft(World w, Scheme s, Character owner, Character t) => (int)Math.Ceiling((100 - s.Progress) / (double)Pace(w, owner, t, s.Kind));

    public static List<Scheme> By(World w, string ownerId) => w.Schemes.Where(s => s.OwnerId == ownerId && !s.Held).OrderBy(s => s.Since).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
    public static Scheme? Against(World w, string ownerId, string targetId) => w.Schemes.FirstOrDefault(s => s.OwnerId == ownerId && s.TargetId == targetId && !s.Held);
    public static Scheme? HoldOver(World w, string ownerId, string targetId) => w.Schemes.FirstOrDefault(s => s.OwnerId == ownerId && s.TargetId == targetId && s.Held);

    public static string? StartRefusal(World w, Character? owner, Character? t, string kind)
    {
        if (owner?.Alive != true || t?.Alive != true) return "no such person";
        if (!Kinds.Contains(kind)) return "no such scheme";
        if (owner.Id == t.Id || owner.HouseId == t.HouseId) return "not against one of your own house";
        if (t.Age < DynastySystem.AgeOfMajority) return "not against a child";
        if (t.Flags.Contains(DynastySystem.HiddenFlag) || World.Outsider(t.HouseId)) return $"{Pronoun.He(t)} cannot be reached";
        if (Against(w, owner.Id, t.Id) is { } running) return $"your agents are at work on {Pronoun.Him(t)} already ({Name(running.Kind).ToLowerInvariant()})";
        if (kind == Befriend && HoldOver(w, owner.Id, t.Id) != null) return $"you hold {Pronoun.Him(t)} already";
        if (By(w, owner.Id).Count >= MaxSchemes) return $"your agents have {MaxSchemes} schemes in hand already";
        return null;
    }

    public static Scheme Start(World w, Character owner, Character t, string kind)
    {
        int n = w.Counter("schemes") + 1; w.WorldCounters["schemes"] = n;
        var s = new Scheme { Id = "scheme_" + n, Kind = kind, OwnerId = owner.Id, TargetId = t.Id, Since = w.Turn };
        w.Schemes.Add(s);
        return s;
    }

    /// <summary>Call in a hold: their house speaks for you, once.</summary>
    public static void CallIn(World w, Scheme s)
    {
        var owner = w.Char(s.OwnerId); var t = w.Char(s.TargetId); w.Schemes.Remove(s); if (owner == null || t == null || w.House(t.HouseId) is not { } th) return;
        var head = Economy.HeadOf(w, th);
        if (head != null && head.Id != owner.Id) RegardBook.Move(w, head.Id, owner.Id, CallInRegard, RegardBook.Hold, owner.Id, Cap($"{t.Name} spoke for {DealName(w, owner)} at home."));
        foreach (var c in w.Courtships.Where(c => !c.Incoming && w.Char(c.SuitorId)?.HouseId == owner.HouseId && w.Char(c.TargetId)?.HouseId == th.Id)) c.Consent = Math.Min(100, c.Consent + CallInConsent);
        if (owner.Id == w.ProtagonistId) w.Log($"{owner.Name} called in {Pronoun.His(owner)} hold over {t.Name}: {th.Name} spoke for {Pronoun.Him(owner)}.");
    }

    public static void Tick(World w)
    {
        // a scheme found against the player's house waits a year on the answer; then it lapses (E-04)
        foreach (var f in w.SchemesFound.Where(f => f.Answer.Length == 0 && f.Turn < w.Turn)) f.Answer = "lapsed";   // found at the end of one year, asked through the next
        w.SchemesFound.RemoveAll(f => f.Turn < w.Turn - 3);

        // the houses of the Reach scheme against you as you do against them
        AiSchemes(w);
        foreach (var s in w.Schemes.OrderBy(s => s.Id, StringComparer.Ordinal).ToList())
        {
            var owner = w.Char(s.OwnerId); var t = w.Char(s.TargetId);
            if (owner?.Alive != true || t?.Alive != true || owner.HouseId == t.HouseId) { w.Schemes.Remove(s); continue; }   // a hold ends with either of them; one taken into the house is no target
            if (s.Held) continue;
            if (s.Since < w.Turn && Draw(s, w.Turn, "found") < Found(w, owner, t) + s.Risk) { FoundOut(w, s, owner, t, atTheEnd: false); w.Schemes.Remove(s); continue; }
            s.Progress = Math.Min(100, s.Progress + Pace(w, owner, t, s.Kind));
            if (s.Progress < 100) continue;
            bool works = Draw(s, w.Turn, "works") < Math.Min(95, Works(w, s.Kind, owner, t) + s.Edge);
            bool traced = Draw(s, w.Turn, "traced") < Math.Max(TraceLeast, Traced(w, owner, t, failed: !works) + s.Risk);
            if (works) Work(w, s, owner, t, traced);
            if (traced) FoundOut(w, s, owner, t, atTheEnd: true, worked: works);
            else if (!works && owner.Id == w.ProtagonistId) SchemeEnds.Raise(w, SchemeEnds.Lost, t);
            if (!traced && !works && owner.Id == w.ProtagonistId) w.Tell("info", $"Your scheme to {Verb(s.Kind)} {t.Name} came to nothing, and nobody knows it was yours", "person:" + t.Id, t.Id);
            if (!s.Held) w.Schemes.Remove(s);
        }
    }

    private static void Work(World w, Scheme s, Character owner, Character t, bool traced = false)
    {
        var th = w.House(t.HouseId); bool mine = owner.Id == w.ProtagonistId; bool atMe = t.HouseId == w.Protagonist?.HouseId;
        if (mine && s.Kind is (Discredit or Befriend or Spy)) SchemeEnds.Raise(w, s.Kind, t);   // the scene of it, as the next year opens (SchemeEnds)
        switch (s.Kind)
        {
            case Discredit:
                LifeSystem.Note(w, t, LifeSystem.Disgrace, $"Had a story told against {Pronoun.Him(t)} all round the Reach in year {w.Turn}, and it stuck.");   // a deed begins with its verb: the chronicle puts the name before it (round 4, the veteran, B9: "Corvin Castellan a story against him went round")
                if (th != null) LegitimacyBook.Move(w, th, -DiscreditLegitimacy, LegitimacyBook.Scandal, $"A story against {t.Name} went round the Reach");
                if (mine) w.Tell("good", $"Your story against {t.Name} went round the Reach: {th?.Name ?? "the house"} loses {DiscreditLegitimacy} legitimacy", "person:" + t.Id, t.Id);
                else if (atMe) w.Tell("warn", $"A story against {(t.Id == w.ProtagonistId ? "you" : t.Name)} is going round the Reach, and the house loses {DiscreditLegitimacy} legitimacy{(traced ? "" : ". Nobody knows who began it")}", "person:" + t.Id, t.Id);   // traced, the next line names who (round 3)
                break;
            case Befriend:
                s.Held = true; s.HeldSince = w.Turn; s.Progress = 100;
                RegardBook.Move(w, t.Id, owner.Id, HoldRegard, RegardBook.Hold, owner.Id, Cap($"{DealName(w, owner)} became a friend, in year {w.Turn}."));
                if (mine) w.Tell("good", $"{t.Name} counts you a friend now, and you hold {Pronoun.Him(t)}. It can be called in once, from {Pronoun.His(t)} card", "person:" + t.Id, t.Id);
                break;
            case Secret:
            {
                // the misdeed is put on a named one of the house, with its year, and a real deed of the house is preferred (round 2, E-09:
                // "I was charged for acts I never took ... if the house's people did these things, the charge should say who")
                var (doer, says, done) = SecretOf(w, s, t);
                var found = new OfficeDeed { Id = "deed_" + s.Id, CharacterId = doer.Id, HouseId = doer.HouseId, RungId = "", Turn = w.Turn, What = SecretDeed, AgainstId = "", Answered = false, Done = done, Says = says };
                w.OfficeRecord.Add(found); if (mine) SchemeEnds.Raise(w, Secret, t, doer, deed: Misdeed(found));
                string when = done > 0 && done != w.Turn ? $" in year {done}" : "";
                // the misdeed itself is said, so no two of these read alike (the soak read one sentence back eighteen times)
                // a deed of the house found is a fact; a story with nothing behind it is a rumour, and said as one (round 4, politician W9)
                if (Rumour(found))
                {
                    if (mine) w.Tell("good", $"Your agents bring back a story: it is said that {NameOf(w, doer)} {Misdeed(found)}{when}. Nothing bears it out. It goes on the record as a rumour, and a court weighs it as one", "senate:ladder", doer.Id);
                    else if (atMe) w.Tell("warn", $"Another house's agents are putting it about that {NameOf(w, doer)} {Misdeed(found)}{when}. Nothing bears it out, but it goes on the record as a rumour, and a court may hear a charge on it, weighed as a rumour", "senate:ladder", doer.Id);
                }
                else if (mine) w.Tell("good", $"Your agents found that {NameOf(w, doer)} {Misdeed(found)}{when}, and never answered for it. It is on the record, where a court may hear it", "senate:ladder", doer.Id);
                else if (atMe) w.Tell("warn", $"Another house's agents found that {NameOf(w, doer)} {Misdeed(found)}{when}. It is on the record now, where a court may hear it, and the house answers for it", "senate:ladder", doer.Id);
                break;
            }
            case Spy:
                if (th != null) w.WorldCounters[$"spied:{owner.HouseId}:{th.Id}"] = w.Turn + SpyYears;
                if (mine && th != null) w.Tell("good", $"Your agents are in {th.Name}: until the end of year {w.Turn + SpyYears} its head's plans are on its page, under What your agents learned", "houses", th.Id);
                break;
            case Steal:
                if (th != null && w.House(owner.HouseId) is { } oh) StealFrom(w, th, oh, t, mine);
                break;
        }
    }

    /// <summary>A store of the house's treasury taken: a tenth of its credits to <see cref="StealMost"/>, or a few of the good it holds most of.</summary>
    private static void StealFrom(World w, House th, House oh, Character t, bool mine)
    {
        int credits = Math.Min(StealMost, Math.Max(0, th.Treasury.Credits) / StealShare); string what;
        if (credits > 0)
        {
            th.Treasury.Credits -= credits; oh.Treasury.Credits += credits; what = Money.Credits(credits);
            Presentation.TurnStages.Note(w, oh, $"Taken by your agents from {th.Name}", credits); Presentation.TurnStages.Note(w, th, "Taken from the treasury by another house's agents", -credits);
        }
        else
        {
            var good = Resource.All.Where(r => r != Resource.Credits && r != Resource.Influence && r != Resource.Manpower && th.Treasury.Get(r) > 0).OrderByDescending(r => th.Treasury.Get(r)).ThenBy(r => r, StringComparer.Ordinal).FirstOrDefault();
            if (good == null) { if (mine) w.Tell("info", $"Your agents reached {th.Name}'s stores and found them empty", "houses", th.Id); return; }
            int n = Math.Min(StealGoods, th.Treasury.Get(good)); th.Treasury.Set(good, th.Treasury.Get(good) - n); oh.Treasury.Set(good, oh.Treasury.Get(good) + n);
            what = $"{n} {Resource.Label(good)}";
        }
        w.WorldCounters["schemes_stolen"] = w.Counter("schemes_stolen") + 1;
        w.Log($"{th.Name}'s treasury was the lighter by {what}, and nobody could say how.");
        if (mine) SchemeEnds.Raise(w, Steal, t, loot: what);
        if (mine) w.Tell("good", $"Your agents took {what} from {th.Name}'s treasury", "houses", th.Id);
        else if (th.Id == w.Protagonist?.HouseId) w.Tell("warn", $"{what} is gone from your treasury, and nobody can say how", "houses", t.Id);
    }

    /// <summary>Who of the house a secret is about, what it was and its year (E-09): a killing by one of the house that was never proven, where
    /// there is one not dug up yet; otherwise a misdeed drawn by a hash, put on the steward, a governor or one of the kin, and on the head only when nobody
    /// else fits, in one of the last few years.</summary>
    public static (Character who, string says, int done) SecretOf(World w, Scheme s, Character t)
    {
        string houseId = t.HouseId; var head = w.House(houseId) is { } h ? Economy.HeadOf(w, h) : null;
        bool Dug(string whoId, string says) => w.OfficeRecord.Any(d => d.What == SecretDeed && d.CharacterId == whoId && d.Says == says);
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == houseId && c.Life != null).OrderBy(c => c.Id, StringComparer.Ordinal))
            foreach (var d in c.Life!.Deeds.Where(d => d.Kind == LifeSystem.BloodKind && d.Text.EndsWith("Nothing was proven.", StringComparison.Ordinal) && d.Text.Length > 22))
            {
                string says = d.Text[..d.Text.IndexOf(". Nothing", StringComparison.Ordinal)]; says = char.ToLowerInvariant(says[0]) + says[1..];
                if (!Dug(c.Id, says)) return (c, says, d.Turn);
            }
        var house = w.House(houseId); var list = new List<Character>();
        if (house?.Duty(HouseholdSystem.Steward) is { } st && w.Char(st.HolderId) is { Alive: true } steward && steward.HouseId == houseId && steward.Id != head?.Id) list.Add(steward);
        foreach (var g in w.Holdings.Values.Where(x => x.OwnerId == houseId).OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => w.Char(x.GovernorId)))
            if (g is { Alive: true } && g.HouseId == houseId && g.Id != head?.Id && !list.Contains(g)) list.Add(g);
        if (list.Count == 0) list.AddRange(w.LivingCharacters().Where(c => c.HouseId == houseId && c.Id != head?.Id && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag)).OrderBy(c => c.Id, StringComparer.Ordinal));
        var who = list.Count > 0 ? list[(int)(Hash(s.Id + ":who") % (uint)list.Count)] : head ?? t;
        return (who, "", Math.Max(1, w.Turn - 1 - (int)(Hash(s.Id + ":year") % 5)));
    }

    /// <summary>One of a house named for a secret or a charge (E-09): to the player, by their part in the house, "your steward Hadrian Orme",
    /// "your cousin Livia Orme", "Hadrian Orme of your house", "you"; of another house, "Hadrian Orme, steward of House Thalen".</summary>
    public static string NameOf(World w, Character who)
    {
        var me = w.Protagonist; var house = w.House(who.HouseId);
        if (me != null && who.Id == me.Id) return "you";
        string role = house?.Duty(HouseholdSystem.Steward)?.HolderId == who.Id ? "steward"
            : w.Holdings.Values.Where(x => x.OwnerId == who.HouseId && x.GovernorId == who.Id).OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => "governor of " + x.Name).FirstOrDefault() ?? "";
        if (me != null && who.HouseId == me.HouseId)
        {
            if (role.Length > 0) return $"your {role} {who.Name}";
            string tie = Presentation.Kinship.Of(w, me, who);
            return tie.StartsWith("your ", StringComparison.Ordinal) ? $"{tie} {who.Name}" : $"{who.Name} of your house";
        }
        return role.Length > 0 ? $"{who.Name}, {role} of {house?.Name}" : $"{who.Name} of {house?.Name ?? "no house"}";
    }

    /// <summary>Found out, before its end or at it: the target and the head of their house hold it against the schemer, the schemer's house
    /// is the worse for it, and whoever of you it touches is told.</summary>
    private static void FoundOut(World w, Scheme s, Character owner, Character t, bool atTheEnd, bool worked = false)
    {
        string deed = Cap($"{DealName(w, owner)} set agents to {Doing(s.Kind, DealName(w, t), t.Id == w.ProtagonistId)}, and it was found out in year {w.Turn}.");
        // a friendship sought by craft and found out is resented by the one it was sought of, and no scandal in the Reach: nothing was
        // taken and nobody harmed (the playtest of 2026-12, newcomer W20: "treated like a crime", −25 and Scandal −2)
        bool courted = s.Kind == Befriend;
        RegardBook.Move(w, t.Id, owner.Id, -(courted ? TracedRegard / 2 : TracedRegard), RegardBook.Scheme, owner.Id, deed);
        if (!courted && w.House(t.HouseId) is { } th && Economy.HeadOf(w, th) is { } head && head.Id != t.Id) RegardBook.Move(w, head.Id, owner.Id, -TracedRegard, RegardBook.Scheme, owner.Id, deed);
        bool theft = s.Kind == Steal && atTheEnd;
        if (!courted && w.House(owner.HouseId) is { } oh) LegitimacyBook.Move(w, oh, -(theft ? StealLegitimacy : TracedLegitimacy), LegitimacyBook.Scandal, theft ? $"A theft from {w.House(t.HouseId)?.Name}, traced to the house" : $"A scheme against {t.Name}, traced to the house");
        if (theft)   // a theft traced is a feud, as a knife that missed is (E-01): every one of the house holds it against the thief
            foreach (var c in w.LivingCharacters().Where(c => c.HouseId == t.HouseId).ToList()) { RegardBook.Move(w, c.Id, owner.Id, -StealRegard, RegardBook.Feud); c.Flags.Add("feud"); }
        // a scheme against the player's house found out waits a year on the player's answer (E-04)
        if (t.HouseId == w.Protagonist?.HouseId && owner.HouseId != t.HouseId && owner.Id != w.ProtagonistId && !w.SchemesFound.Any(f => f.Id == "found_" + s.Id))
            w.SchemesFound.Add(new SchemeFound { Id = "found_" + s.Id, OwnerId = owner.Id, OwnerHouseId = owner.HouseId, TargetId = t.Id, Kind = s.Kind, Turn = w.Turn, Worked = atTheEnd && worked, DeedId = s.Kind == Secret && atTheEnd && worked ? "deed_" + s.Id : "" });
        if (owner.Id == w.ProtagonistId) SchemeEnds.Raise(w, courted ? SchemeEnds.FoundFriend : SchemeEnds.Traced, t);
        if (owner.Id == w.ProtagonistId)
            w.Tell("warn", atTheEnd ? $"Your scheme to {Verb(s.Kind)} {t.Name} {(worked ? "worked, but" : "failed, and")} was traced to you. {t.Name} holds it against you" : $"Your scheme to {Verb(s.Kind)} {t.Name} was found out before it was done. {t.Name} holds it against you", "person:" + t.Id, t.Id);
        else if (t.HouseId == w.Protagonist?.HouseId)
            w.Tell("warn", $"{owner.Name} of {w.House(owner.HouseId)?.Name} was found {(atTheEnd ? "behind a scheme" : "scheming")} to {Doing(s.Kind, t.Id == w.ProtagonistId ? "you" : t.Name, t.Id == w.ProtagonistId)}{(atTheEnd && worked ? ", and it worked" : "")}. The year's reports ask what you will do about it", "person:" + owner.Id, owner.Id);
    }

    private static void AiSchemes(World w)
    {
        if (w.Protagonist is not { Alive: true } p) return;
        if (w.Schemes.Count(s => !s.Held && w.Char(s.TargetId)?.HouseId == p.HouseId && w.Char(s.OwnerId)?.HouseId != p.HouseId) >= AiMostAtOnce) return;
        foreach (var house in w.Houses.Values.Where(h => h.Id != p.HouseId && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (Economy.HeadOf(w, house) is not { Alive: true } head) continue;
            bool enemy = p.Life?.Enemies.ContainsKey(head.Id) == true;
            if (!enemy && Opinion.Of(w, head.Id, p.Id) > AiHateAt) continue;
            if (w.Schemes.Any(s => s.OwnerId == head.Id && !s.Held)) continue;
            if (w.Counter(BoughtKey(head.Id)) >= w.Turn) continue;   // its agent is yours: the witness bought (E-04)
            if (Hash($"ai_scheme:{head.Id}:{w.Turn}") % AiOneIn != 0) continue;
            string kind = (Hash($"ai_scheme_kind:{head.Id}:{w.Turn}") % 5) switch { 0 or 1 => Discredit, 2 or 3 => Secret, _ => Steal };   // a theft now and then (E-01)
            if (StartRefusal(w, head, p, kind) != null) continue;
            Start(w, head, p, kind);
            break;   // one a year at most
        }
    }

    // answering a scheme found against the house (E-04): the four answers, as the year's report offers them
    public const string Expose = "expose", Buy = "buy", InKind = "kind", Known = "known";
    public static readonly string[] Answers = { Expose, Buy, InKind, Known };
    /// <summary>The scheme found against the player's house that waits on an answer, by its id; null when none, or it is answered.</summary>
    public static SchemeFound? Waiting(World w, string id) => w.SchemesFound.FirstOrDefault(f => f.Id == id && f.Answer.Length == 0);
    /// <summary>The schemes found against the player's house that wait on an answer this year, the latest first.</summary>
    public static List<SchemeFound> Waiting(World w) => w.SchemesFound.Where(f => f.Answer.Length == 0 && w.Char(f.OwnerId) is { Alive: true }).OrderByDescending(f => f.Turn).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
    /// <summary>The scheme an answer in kind sets on the schemer: the same, where it is one a house may set on a person, else a story.</summary>
    public static string KindOf(SchemeFound f) => f.Kind is Discredit or Secret or Steal ? f.Kind : Discredit;
    /// <summary>What they were after, and how near they came, in a sentence for the report (E-04).</summary>
    public static string AfterSays(World w, SchemeFound f)
    {
        var t = w.Char(f.TargetId); string who = t == null ? "your house" : t.Id == w.ProtagonistId ? "you" : NameOf(w, t);
        string after = f.Kind switch
        {
            Discredit => $"They meant to put a story about {who} round the Reach",
            Befriend => $"They meant to win over {who}, and hold {(t == null ? "them" : Pronoun.Him(t))} for their own ends",
            Secret => t == null ? "They were digging for a secret of your house" : $"They were digging for a secret of your house, and it was {who} they dug into",
            Spy => "They meant to put agents in your house, to know what you mean to do",
            Steal => "They meant to take a store of your treasury",
            _ => "They were at work against your house"
        };
        return after + ". " + NearSays(w, f);
    }
    /// <summary>How near they came: "They were found before it was done.", or what was done. The report that has already said what they
    /// were set to do says only this after it (the Circling Heir run: what they were after, said twice).</summary>
    public static string NearSays(World w, SchemeFound f)
    {
        return !f.Worked ? $"They were found {NotYetSays(f.Kind)}." : f.Kind switch
        {
            Secret when w.OfficeRecord.FirstOrDefault(d => d.Id == f.DeedId) is { } d && w.Char(d.CharacterId) is { } doer => Rumour(d)
                ? $"It was done: they put it about that {NameOf(w, doer)} {Misdeed(d)}{(d.Done > 0 && d.Done != d.Turn ? $" in year {d.Done}" : "")}. Nothing bears it out, and it is on the record as a rumour, which a court weighs as one."
                : $"It was done: they found that {NameOf(w, doer)} {Misdeed(d)}{(d.Done > 0 && d.Done != d.Turn ? $" in year {d.Done}" : "")}, and it is on the record where a court may hear it.",
            Discredit => "It was done: the story is out, and your house lost legitimacy by it.",
            Steal => "It was done: the store is gone.",
            _ => "It was done before it was found."
        };
    }

    /// <summary>How far agents found in time had got, as the work they were set to: "before they had dug anything up" (the Academy
    /// playthrough of 2026-12-17: "found at the end of year 10, before it was done", with no "it" to be done).</summary>
    public static string NotYetSays(string kind) => kind switch
    {
        Secret => "before they had dug anything up",
        Discredit => "before the story was out",
        Steal => "before anything was taken",
        Spy => "before they were in place",
        Befriend => "before anyone was won over",
        _ => "before they had done anything",
    };

    /// <summary>Why an answer cannot be given, or null (E-04).</summary>
    public static string? AnswerRefusal(World w, Character me, SchemeFound? f, string how, ActionPools pools)
    {
        if (f == null || f.Answer.Length > 0) return "it has been answered, or it is past";
        if (w.Char(f.OwnerId) is not { Alive: true } owner) return "the one who set them is dead";
        if (w.Protagonist?.HouseId != me.HouseId) return "not of your house";
        return how switch
        {
            Expose => pools.Influence < ExposeInfluence ? $"{ExposeInfluence} influence this year ({pools.Influence} left)" : null,
            Buy => (w.House(me.HouseId)?.Treasury.Credits ?? 0) < BuyCredits ? $"{Money.Credits(BuyCredits)} in the treasury" : null,
            InKind => StartRefusal(w, me, owner, KindOf(f)) ?? (pools.Agents < AgentCost ? $"{AgentCost} agent this year ({pools.Agents} left)" : null),
            Known => null,
            _ => "no such answer"
        };
    }

    /// <summary>The answer given (E-04): <see cref="Expose"/> it in the Senate (its house loses legitimacy, and the chamber leans away from
    /// its motions for a year), <see cref="Buy"/> the witness (the scheme ends with nothing said, a secret dug up is struck from the record,
    /// and the schemer sets no agents on the house for years), answer <see cref="InKind"/> (a scheme of yours on the schemer), or let it be
    /// <see cref="Known"/> you know (the schemer thinks the worse of you, and the next scheme of the house is likelier found).</summary>
    public static void AnswerFound(World w, Character me, SchemeFound f, string how, ActionPools pools)
    {
        var owner = w.Char(f.OwnerId)!; var oh = w.House(f.OwnerHouseId); f.Answer = how;
        switch (how)
        {
            case Expose:
                pools.Influence -= ExposeInfluence;
                if (oh != null) LegitimacyBook.Move(w, oh, -ExposeLegitimacy, LegitimacyBook.Scandal, $"Its agents exposed in the Senate by {w.House(me.HouseId)?.Name}");
                w.WorldCounters[ExposedKey(f.OwnerHouseId)] = w.Turn + ExposeYears;
                RegardBook.Move(w, owner.Id, me.Id, -TracedRegard / 2, RegardBook.Scheme, owner.Id, Cap($"You exposed {Pronoun.His(owner)} agents in the Senate, in year {w.Turn}."));
                w.Log(Presentation.FaceCast.Hash(f.Id + ":expose") % 2 == 0
                    ? $"{me.Name} named {owner.Name}'s agents before the Senate, with the witness standing below the rostrum. {oh?.Name ?? "Their house"} lost face, and its motions found the benches cold."
                    : $"{me.Name} laid {owner.Name}'s agents before the Senate, confession and all, and let {oh?.Name ?? "their house"} answer for them. Nobody on the benches took its part.");
                w.Tell("good", $"You named {owner.Name}'s agents before the Senate. {oh?.Name ?? "The house"} loses {ExposeLegitimacy} legitimacy, and the chamber leans away from its motions until the end of year {w.Turn + ExposeYears}", "person:" + owner.Id, owner.Id);
                break;
            case Buy:
                if (w.House(me.HouseId) is { } mine) { mine.Treasury.Credits -= BuyCredits; Presentation.TurnStages.Note(w, mine, $"Paid to a witness of {oh?.Name ?? "another house"}", -BuyCredits); }
                w.WorldCounters[BoughtKey(owner.Id)] = w.Turn + BoughtYears;
                bool struck = f.DeedId.Length > 0 && !LadderSystem.UnderCharge(w, f.DeedId) && w.OfficeRecord.RemoveAll(d => d.Id == f.DeedId) > 0;
                w.Schemes.RemoveAll(s => s.OwnerId == owner.Id && w.Char(s.TargetId)?.HouseId == me.HouseId && !s.Held);
                // the quiet answer is written too, as quiet (the owner's playtest of 2026-12-17: paid, and the chronicle said nothing)
                w.Log($"{me.Name} paid the one of {owner.Name}'s agents who had talked, and nothing more was said of it on either side{(struck ? ". What they had dug up went with them" : "")}.");
                w.Tell("good", $"The witness is paid, {Money.Credits(BuyCredits)}, and nothing is said{(struck ? ": what they dug up is off the record" : "")}. {owner.Name} sets no agents on your house until the end of year {w.Turn + BoughtYears}", "person:" + owner.Id, owner.Id);
                break;
            case InKind:
                pools.Agents -= AgentCost;
                Start(w, me, owner, KindOf(f));
                w.Log($"{me.Name} answered {owner.Name}'s agents with agents of {Pronoun.His(me)} own.");
                w.Tell("info", $"Your agents are set on {owner.Name}: {Name(KindOf(f)).ToLowerInvariant()}, {In100(Works(w, KindOf(f), me, owner))} that it works and {In100(TracedAll(w, KindOf(f), me, owner))} that it is traced to you", "person:" + owner.Id, owner.Id);
                break;
            case Known:
                RegardBook.Move(w, owner.Id, me.Id, KnownRegard, RegardBook.Scheme, owner.Id, Cap($"You let {Pronoun.Him(owner)} know you knew of {Pronoun.His(owner)} agents, in year {w.Turn}."));
                w.WorldCounters[KnownKey(f.OwnerHouseId, me.HouseId)] = w.Turn + KnownYears;
                w.Log($"{me.Name} let {owner.Name} know that {Pronoun.His(owner)} agents had been found, and said nothing more. It was meant to be heard, and it was.");
                w.Tell("info", $"{owner.Name} knows you know. {Pronoun.HeCap(owner)} {Pronoun.Verb(owner, "think", "thinks")} {-KnownRegard} worse of you for it, and until the end of year {w.Turn + KnownYears} the next scheme of {oh?.Name ?? "the house"} against yours is {KnownFound} in 100 likelier found each year", "person:" + owner.Id, owner.Id);
                break;
        }
    }

    /// <summary>A house whose agents were exposed in the Senate: the chamber leans away from its motions until this year (E-04).</summary>
    private static string ExposedKey(string houseId) => "scheme_exposed:" + houseId;
    /// <summary>How a house leans on a motion of a house whose agents were exposed in the Senate this year or last: one away, or 0.</summary>
    public static int ExposedLean(World w, string houseId, string proposerHouseId) =>
        houseId != proposerHouseId && w.Counter(ExposedKey(proposerHouseId)) >= w.Turn ? -ExposeLean : 0;

    /// <summary>The verb of a scheme: "discredit", "win over", "dig up a secret about".</summary>
    /// <summary>The scheme's verb and its object: "spy on your house" where the object is the player, never "the house of you" (the
    /// persona playtest, round 3).</summary>
    public static string Doing(string kind, string whom, bool you) => you && kind is Spy or Steal ? (kind == Spy ? "spy on your house" : "steal from your house") : $"{Verb(kind)} {whom}";
    public static string Verb(string kind) => kind switch { Discredit => "discredit", Befriend => "win over", Spy => "spy on the house of", Steal => "steal from the house of", _ => "dig up a secret about" };
    private static string DealName(World w, Character c) => c.Id == w.ProtagonistId ? "you" : c.Name;
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>The draw for one thing a scheme does in a year, 0 to 99: a hash of the scheme, the year and the thing.</summary>
    public static int Draw(Scheme s, int turn, string what) => (int)(Hash($"scheme:{s.Id}:{s.OwnerId}:{s.TargetId}:{turn}:{what}") % 100);
    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }

    /// <summary>A secret unearthed, as the record says it: a rumour as a rumour, "or so it is said" (round 4, politician W9: "you forged a
    /// seal on a grant of land in year 3", a deed the game invented, tried as fact).</summary>
    public static string SecretSays(World w, OfficeDeed d) => Misdeed(d) + (d.Done > 0 && d.Done != d.Turn ? $" in year {d.Done}" : "")
        + (Rumour(d) ? $", or so it is said: a rumour dug up in year {d.Turn}" : $", dug up in year {d.Turn}");
    /// <summary>A secret dug up that no deed of the house bears out: the misdeed was drawn, not done (<see cref="SecretOf"/> found no
    /// unproven deed of the house to put a name to). It is a rumour: said as one, and weighed as one before a praetor
    /// (<see cref="LadderSystem.RumourBase"/>; round 4, politician W9: "a crime I never did, tried as fact, 100 in 100 proved").</summary>
    public static bool Rumour(OfficeDeed d) => d.What == SecretDeed && d.Says.Length == 0;
    private static readonly string[] Misdeeds =
    {
        "kept a second set of books for the house's ventures", "paid a witness to forget what was seen at a customs post", "sold a lane chart to a free company",
        "took a fee to look away from smugglers of helium-3", "had a rival's cargo held at a station on a false charge", "forged a seal on a grant of land",
    };
    /// <summary>What a secret dug up was, in the past tense: drawn by a hash of the deed, so it reads the same after a reload.</summary>
    public static string Misdeed(OfficeDeed d) => d.Says.Length > 0 ? d.Says : Misdeeds[Hash(d.Id) % (uint)Misdeeds.Length];
}
