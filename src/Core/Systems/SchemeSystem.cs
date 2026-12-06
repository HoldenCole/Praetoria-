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
    public const string Discredit = "discredit", Befriend = "befriend", Secret = "secret";
    public static readonly string[] Kinds = { Discredit, Befriend, Secret };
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

    public static string Name(string kind) => kind switch { Discredit => "Discredit", Befriend => "Befriend", Secret => "Unearth a secret", _ => kind };
    /// <summary>What a scheme of this kind does when it works, said of its target.</summary>
    public static string Does(string kind, Character t) => kind switch
    {
        Discredit => $"A story put about the Reach: {Pronoun.His(t)} renown falls, and {Pronoun.His(t)} house loses {DiscreditLegitimacy} legitimacy.",
        Befriend => $"A friendship made on purpose: {Pronoun.He(t)} {Pronoun.Verb(t, "think", "thinks")} {HoldRegard} better of you, and you hold {Pronoun.Him(t)}. Called in once, {Pronoun.His(t)} house speaks for you: its head thinks {CallInRegard} better of you, and the family's yes in each of your courtships with it is {CallInConsent} higher.",
        Secret => $"Something {Pronoun.He(t)} did and never answered for, found: it goes on the record, where a court may hear it.",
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

    public static int Pace(World w, Character owner, Character t) =>
        Math.Clamp(PaceBase + PacePerIntrigue * Hand(owner) + (owner.AptitudeTraits.Contains("Schemer") ? PaceSchemer : 0) - PacePerWatch * Watch(w, t), PaceLeast, PaceMost);
    /// <summary>The chance, in hundredths, that it works at its end.</summary>
    public static int Works(World w, string kind, Character owner, Character t)
    {
        int b = kind switch { Discredit => 55, Befriend => 45 + Math.Clamp(Opinion.Of(w, t.Id, owner.Id), -40, 40) / 2, _ => 45 };
        return Math.Clamp(b + WorkPerIntrigue * Hand(owner) - WorkPerWatch * Watch(w, t), WorkLeast, WorkMost);
    }
    /// <summary>The chance, in hundredths, that it is traced to the schemer at its end (more when it fails).</summary>
    public static int Traced(World w, Character owner, Character t, bool failed = false) =>
        Math.Clamp(TraceBase - TracePerIntrigue * Hand(owner) + TracePerWatch * Watch(w, t) + (failed ? TraceFailed : 0), TraceLeast, TraceMost);
    /// <summary>The chance, in hundredths, that it is found out in a year before its end.</summary>
    public static int Found(World w, Character owner, Character t) => Math.Clamp(FoundBase + FoundPerWatch * Watch(w, t) - Hand(owner), FoundLeast, FoundMost);
    /// <summary>How many years it would take from where it stands.</summary>
    public static int YearsLeft(World w, Scheme s, Character owner, Character t) => (int)Math.Ceiling((100 - s.Progress) / (double)Pace(w, owner, t));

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
        if (owner.Id == w.ProtagonistId) w.Log($"You called in your hold over {t.Name}: {th.Name} speaks for you.");
    }

    public static void Tick(World w)
    {
        // the houses of the Reach scheme against you as you do against them
        AiSchemes(w);
        foreach (var s in w.Schemes.OrderBy(s => s.Id, StringComparer.Ordinal).ToList())
        {
            var owner = w.Char(s.OwnerId); var t = w.Char(s.TargetId);
            if (owner?.Alive != true || t?.Alive != true || owner.HouseId == t.HouseId) { w.Schemes.Remove(s); continue; }   // a hold ends with either of them; one taken into the house is no target
            if (s.Held) continue;
            if (s.Since < w.Turn && Draw(s, w.Turn, "found") < Found(w, owner, t)) { FoundOut(w, s, owner, t, atTheEnd: false); w.Schemes.Remove(s); continue; }
            s.Progress = Math.Min(100, s.Progress + Pace(w, owner, t));
            if (s.Progress < 100) continue;
            bool works = Draw(s, w.Turn, "works") < Works(w, s.Kind, owner, t);
            bool traced = Draw(s, w.Turn, "traced") < Traced(w, owner, t, failed: !works);
            if (works) Work(w, s, owner, t);
            if (traced) FoundOut(w, s, owner, t, atTheEnd: true, worked: works);
            else if (!works && owner.Id == w.ProtagonistId) w.Tell("info", $"Your scheme to {Verb(s.Kind)} {t.Name} came to nothing, and nobody knows it was yours", "person:" + t.Id, t.Id);
            if (!s.Held) w.Schemes.Remove(s);
        }
    }

    private static void Work(World w, Scheme s, Character owner, Character t)
    {
        var th = w.House(t.HouseId); bool mine = owner.Id == w.ProtagonistId; bool atMe = t.HouseId == w.Protagonist?.HouseId;
        switch (s.Kind)
        {
            case Discredit:
                LifeSystem.Note(w, t, LifeSystem.Disgrace, $"A story against {Pronoun.Him(t)} went round the Reach in year {w.Turn}, and stuck.");
                if (th != null) LegitimacyBook.Move(w, th, -DiscreditLegitimacy, LegitimacyBook.Scandal, $"A story against {t.Name} went round the Reach");
                if (mine) w.Tell("good", $"Your story against {t.Name} went round the Reach: {th?.Name ?? "the house"} loses {DiscreditLegitimacy} legitimacy", "person:" + t.Id, t.Id);
                else if (atMe) w.Tell("warn", $"A story against {(t.Id == w.ProtagonistId ? "you" : t.Name)} is going round the Reach, and the house loses {DiscreditLegitimacy} legitimacy. Nobody knows who began it", "person:" + t.Id, t.Id);
                break;
            case Befriend:
                s.Held = true; s.HeldSince = w.Turn; s.Progress = 100;
                RegardBook.Move(w, t.Id, owner.Id, HoldRegard, RegardBook.Hold, owner.Id, Cap($"{DealName(w, owner)} became a friend, in year {w.Turn}."));
                if (mine) w.Tell("good", $"{t.Name} counts you a friend now, and you hold {Pronoun.Him(t)}. It can be called in once, from {Pronoun.His(t)} card", "person:" + t.Id, t.Id);
                break;
            case Secret:
                var found = new OfficeDeed { Id = "deed_" + s.Id, CharacterId = t.Id, HouseId = t.HouseId, RungId = "", Turn = w.Turn, What = SecretDeed, AgainstId = "", Answered = false };
                w.OfficeRecord.Add(found);
                // the misdeed itself is said, so no two of these read alike (the soak read one sentence back eighteen times)
                if (mine) w.Tell("good", $"Your agents found that {t.Name} {Misdeed(found)}, and never answered for it. It is on the record, where a court may hear it", "senate:ladder", t.Id);
                else if (atMe) w.Tell("warn", $"Another house's agents found that {(t.Id == w.ProtagonistId ? "you" : t.Name)} {Misdeed(found)}. It is on the record now, where a court may hear it", "senate:ladder", t.Id);
                break;
        }
    }

    /// <summary>Found out, before its end or at it: the target and the head of their house hold it against the schemer, the schemer's house
    /// is the worse for it, and whoever of you it touches is told.</summary>
    private static void FoundOut(World w, Scheme s, Character owner, Character t, bool atTheEnd, bool worked = false)
    {
        string deed = Cap($"{DealName(w, owner)} set agents to {Verb(s.Kind)} {DealName(w, t)}, and it was found out in year {w.Turn}.");
        RegardBook.Move(w, t.Id, owner.Id, -TracedRegard, RegardBook.Scheme, owner.Id, deed);
        if (w.House(t.HouseId) is { } th && Economy.HeadOf(w, th) is { } head && head.Id != t.Id) RegardBook.Move(w, head.Id, owner.Id, -TracedRegard, RegardBook.Scheme, owner.Id, deed);
        if (w.House(owner.HouseId) is { } oh) LegitimacyBook.Move(w, oh, -TracedLegitimacy, LegitimacyBook.Scandal, $"A scheme against {t.Name}, traced to the house");
        if (owner.Id == w.ProtagonistId)
            w.Tell("warn", atTheEnd ? $"Your scheme to {Verb(s.Kind)} {t.Name} {(worked ? "worked, but" : "failed, and")} was traced to you. {t.Name} holds it against you" : $"Your scheme to {Verb(s.Kind)} {t.Name} was found out before it was done. {t.Name} holds it against you", "person:" + t.Id, t.Id);
        else if (t.HouseId == w.Protagonist?.HouseId)
            w.Tell("warn", $"{owner.Name} of {w.House(owner.HouseId)?.Name} was found {(atTheEnd ? "behind a scheme" : "scheming")} to {Verb(s.Kind)} {(t.Id == w.ProtagonistId ? "you" : t.Name)}{(atTheEnd && worked ? ", and it worked" : "")}", "person:" + owner.Id, owner.Id);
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
            if (Hash($"ai_scheme:{head.Id}:{w.Turn}") % AiOneIn != 0) continue;
            string kind = Hash($"ai_scheme_kind:{head.Id}:{w.Turn}") % 2 == 0 ? Discredit : Secret;
            if (StartRefusal(w, head, p, kind) != null) continue;
            Start(w, head, p, kind);
            break;   // one a year at most
        }
    }

    /// <summary>The verb of a scheme: "discredit", "win over", "dig up a secret about".</summary>
    public static string Verb(string kind) => kind switch { Discredit => "discredit", Befriend => "win over", _ => "dig up a secret about" };
    private static string DealName(World w, Character c) => c.Id == w.ProtagonistId ? "you" : c.Name;
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>The draw for one thing a scheme does in a year, 0 to 99: a hash of the scheme, the year and the thing.</summary>
    public static int Draw(Scheme s, int turn, string what) => (int)(Hash($"scheme:{s.Id}:{s.OwnerId}:{s.TargetId}:{turn}:{what}") % 100);
    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }

    /// <summary>A secret unearthed, as the record says it.</summary>
    public static string SecretSays(World w, OfficeDeed d) => Misdeed(d) + $", dug up in year {d.Turn}";
    private static readonly string[] Misdeeds =
    {
        "kept a second set of books for the house's ventures", "paid a witness to forget what was seen at a customs post", "sold a lane chart to a free company",
        "took a fee to look away from smugglers of helium-3", "had a rival's cargo held at a station on a false charge", "forged a seal on a grant of land",
    };
    /// <summary>What a secret dug up was, in the past tense: drawn by a hash of the deed, so it reads the same after a reload.</summary>
    public static string Misdeed(OfficeDeed d) => Misdeeds[Hash(d.Id) % (uint)Misdeeds.Length];
}
