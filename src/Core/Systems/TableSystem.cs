using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The household at your table (docs/ALIVE_PLAN.md, item 1; docs/HOUSEHOLD.md, "At your table"). The persona round found the spouse doing
/// nothing and the household a list: a war on the spouse's own family, a ward's father dead far away, the house a companion came from
/// losing its last world, all told, if at all, as a line in the year in brief. Here, as each year opens, the game looks at what the year
/// did to the people closest to the head, and when it touched one of them, that one comes to the head about it: one scene a year at most,
/// drawn ahead of the year's other reports (content/events/table.json), with a choice, and the answer remembered. A promise made at the
/// table is kept or broken by what the house does after, and the one it was made to comes back to say which.
///
/// The scenes, the most pressing first: a child of the head dead, a promise come due (kept or broken), the house making war on the
/// speaker's own family, the house they came from losing its last world (to another house, or to this one), a parent of one taken in dead,
/// the house gone to war on another, and a grown child of the head passed over at a younger sibling's wedding. Each scene comes once for its cause: the speaker is marked with what they have spoken of.
/// RNG-free; the draw of the report itself is the event engine's.
///
/// Besides the scenes, the spouse counts: while the house is at war with the house the spouse was born to, the spouse thinks a little
/// less of the head each year (<see cref="DriftAtWar"/>).
/// </summary>
public static class TableSystem
{
    /// <summary>The world flags the scenes are drawn by, one to each.</summary>
    public const string WarOnTheirs = "table_war_on_their_house", PromiseBroken = "table_promise_broken", PromiseKept = "table_promise_kept",
        TheirsFell = "table_their_house_fell", WeTookTheirLast = "table_we_took_their_last_world", ParentDied = "table_parent_died",
        SiblingWed = "table_sibling_wed", MatchNeverMade = "table_match_never_made", ChildDied = "table_child_died", WarBegun = "table_war_begun", HomeLost = "table_home_lost", PeaceMade = "table_peace_made",
        Cold = "table_cold", Warm = "table_warm", OurBlood = "table_our_blood";
    /// <summary>The regard of the head at or below which one of the household comes to have it out, and the years before they come again; and
    /// the regard at or above which one comes, once in a life, to say they stand by the head (docs/ALIVE_PLAN.md, item 1: "a relationship is
    /// one number"; here the number steps out as the person).</summary>
    public const int ColdAt = -20, ColdYears = 8, WarmAt = 60;
    /// <summary>The years between two scenes of a regard gone cold, or two grown warm, whoever comes: a disliked head is not had it out with
    /// by a different one of the house every year (the probe of 2026-12-16: four in four years under one head).</summary>
    public const int Spacing = 3;
    /// <summary>The character flags a scene binds by while it is drawn: the one who speaks, and the one it is about.</summary>
    public const string SpeakerFlag = "table_speaker", AboutFlag = "table_about";
    /// <summary>The world flag the dead a scene speaks of are marked under while it is drawn (an "outlived" role).</summary>
    public const string DeadMark = "table_dead";
    /// <summary>What a scene's answer leaves on the one it was given to, read by the scenes that follow: a promise that their family
    /// would lose nothing it could not win back, and a promise of a match.</summary>
    public const string PromisedFlag = "table_promised", MatchPromisedFlag = "table_match_promised";
    /// <summary>How long a promised match may wait before the one it was promised to comes back about it.</summary>
    public const int MatchYears = 3;
    /// <summary>The youngest of those taken in who is told of a parent's death at the table: a ward of ten is old enough to be asked.</summary>
    public const int WardAge = 10;
    /// <summary>How much the spouse's regard of the head falls each year the house is at war with their family.</summary>
    public const int DriftAtWar = 2;

    /// <summary>A scene that could be drawn this year: the flag it is drawn by, who speaks, who or what it is about (a person, or none),
    /// the dead it speaks of (or none), and the mark the speaker carries once it has come, so it comes once for its cause.</summary>
    public sealed record Scene(string Flag, string SpeakerId, string AboutId, string DeadId, string Mark);

    /// <summary>The house a person comes from, as their family is said: one taken in, or married in, by the house they were born to; anyone
    /// else by their own house. "" for one of the head's own blood.</summary>
    public static string HomeId(World w, Character head, Character c)
    {
        if (c.HouseId == head.HouseId) return c.BornHouseId.Length > 0 && c.BornHouseId != head.HouseId ? c.BornHouseId : "";
        return c.HouseId;
    }

    /// <summary>The people at the head's table who are not of the blood: the spouse first, then those of the house who were taken in, by id.</summary>
    public static List<Character> FromElsewhere(World w, Character head, int minAge = DynastySystem.AgeOfMajority)
    {
        var list = new List<Character>();
        if (DynastySystem.Spouse(w, head) is { Alive: true } spouse && HomeId(w, head, spouse).Length > 0 && !FleetSystem.Captive(spouse)) list.Add(spouse);
        if (w.House(head.HouseId) is { } house)
            list.AddRange(house.Members.Select(w.Char).OfType<Character>()
                .Where(c => c.Alive && !FleetSystem.Captive(c) && c.Id != head.Id && HouseholdSystem.IsFound(c) && c.Age >= minAge && !list.Contains(c))
                .OrderBy(c => c.Id, StringComparer.Ordinal));
        return list;
    }

    /// <summary>Every scene the year could open on, the most pressing first. None at the Academy, in the first year, or with no head.</summary>
    public static List<Scene> Scenes(World w)
    {
        var list = new List<Scene>();
        if (w.InAcademy || w.Turn <= 1 || w.IsDynastyDead || w.Protagonist is not { Alive: true } head || w.House(head.HouseId) is not { } ours) return list;
        var near = FromElsewhere(w, head);

        // a promise come due: the war it was made in is over
        foreach (var c in near.Where(c => c.Flags.Contains(PromisedFlag)))
        {
            string home = HomeId(w, head, c);
            if (PromisedWar(w, ours.Id, home, c) is not { Ended: > 0 } war) continue;
            string about = AboutOf(w, home, c);
            bool broken = TakenIn(war, home, ours.Id) > 0;
            list.Add(new Scene(broken ? PromiseBroken : PromiseKept, c.Id, about, "", $"table_kept:{home}:{war.Since}"));
        }
        // a match promised, not made in time (a match made is the promise kept, and needs no scene)
        foreach (var c in Children(w, head).Where(c => c.Flags.Contains(MatchPromisedFlag)))
            if (w.MarriageOf(c.Id) == null && w.Turn - c.Flags.Select(f => f.StartsWith("table_match_since:", StringComparison.Ordinal) && int.TryParse(f[18..], out int t) ? t : int.MaxValue).DefaultIfEmpty(int.MaxValue).Min() >= MatchYears)
                list.Add(new Scene(MatchNeverMade, c.Id, "", "", "table_match_due"));

        // a child of the head dead this year or as it turned: the other parent, or else the eldest of the head's grown children, comes
        foreach (var dead in w.Characters.Values.Where(c => !c.Alive && (c.FatherId == head.Id || c.MotherId == head.Id) && w.DiedIn.TryGetValue(c.Id, out int t) && t >= w.Turn - 1).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var spouse = DynastySystem.Spouse(w, head);
            var speaker = spouse is { Alive: true } && (dead.FatherId == spouse.Id || dead.MotherId == spouse.Id) ? spouse
                : Children(w, head).Where(k => k.Age >= DynastySystem.AgeOfMajority && k.HouseId == head.HouseId).OrderByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault() ?? spouse;
            if (speaker == null || speaker.Flags.Contains("table_grief:" + dead.Id)) continue;
            list.Add(new Scene(ChildDied, speaker.Id, "", dead.Id, "table_grief:" + dead.Id));
        }

        // the house at war with the speaker's own family
        foreach (var c in near)
        {
            string home = HomeId(w, head, c);
            if (w.Wars.FirstOrDefault(x => x.Between(ours.Id, home) && x.Ended == 0) is not { } war) continue;
            string mark = WarSpokenOf(home, war.Since);
            if (c.Flags.Contains(mark)) continue;
            string about = AboutOf(w, home, c);
            if (about.Length > 0) list.Add(new Scene(WarOnTheirs, c.Id, about, "", mark));
        }

        // the house they came from lost its last world, this year or as it turned
        foreach (var c in near)
        {
            string home = HomeId(w, head, c);
            if (home.Length == 0 || Presentation.Goals.WorldsHeld(w, home) > 0 || c.Flags.Contains("table_fell:" + home)) continue;
            var last = w.Wars.Concat(w.PastWars).SelectMany(x => x.Years.Where(y => y.Turn >= w.Turn - 1)).SelectMany(y => y.Changed)
                .LastOrDefault(ch => ch.FromId == home && ch.Last && ch.World);
            if (last == null) continue;
            bool ourDoing = last.ToId == ours.Id;
            string taker = ourDoing ? "" : w.House(last.ToId) is { } th && Economy.HeadOf(w, th) is { Alive: true } tk && tk.Id != c.Id ? tk.Id : "";
            if (!ourDoing && taker.Length == 0) continue;   // fallen to a nation or to nobody known: nobody at the table to name
            list.Add(new Scene(ourDoing ? WeTookTheirLast : TheirsFell, c.Id, taker, "", "table_fell:" + home));
        }

        // blood shed by the house in the family the speaker was born to, this year or as it turned: one of theirs killed by one of ours, in
        // battle, by a knife or in a duel (FeudSystem.Blood). The head of that house now is named in it.
        foreach (var feud in w.Feuds.Where(f => f.OwingId == ours.Id && f.Since >= w.Turn - 1).OrderBy(f => f.Since).ThenBy(f => f.Id, StringComparer.Ordinal))
        {
            if (w.Char(feud.VictimId) is not { Alive: false } dead || w.House(feud.WrongedId) is not { } wronged || Economy.HeadOf(w, wronged) is not { Alive: true } theirs) continue;
            var speaker = FromElsewhere(w, head).FirstOrDefault(c => HomeId(w, head, c) == wronged.Id && !c.Flags.Contains("table_blood:" + feud.Id) && c.Id != theirs.Id);
            if (speaker == null) continue;
            list.Add(new Scene(OurBlood, speaker.Id, theirs.Id, dead.Id, "table_blood:" + feud.Id));
            break;
        }

        // a parent of one taken in, dead this year or as it turned
        foreach (var c in FromElsewhere(w, head, WardAge).Where(HouseholdSystem.IsFound))
            foreach (var pid in new[] { c.FatherId, c.MotherId }.Where(x => x.Length > 0))
            {
                if (w.Char(pid) is not { Alive: false } parent || c.Flags.Contains("table_mourned:" + pid)) continue;
                if (!w.DiedIn.TryGetValue(pid, out int died) || died < w.Turn - 1) continue;
                list.Add(new Scene(ParentDied, c.Id, "", parent.Id, "table_mourned:" + pid));
                break;
            }

        // the house gone to war this year, or as it turned, of its own will (not a war the Reach sent it to, and not one standing since the
        // game began): the spouse, or else the eldest grown child, asks about it at the table. A war on the speaker's own family is the scene
        // above, not this one
        foreach (var war in w.Wars.Where(x => x.Involves(ours.Id) && x.Ended == 0 && x.Since > 1 && x.Since >= w.Turn - 1 && !x.Sent && !x.Civil).OrderBy(x => x.Since).ThenBy(x => x.Other(ours.Id), StringComparer.Ordinal))
        {
            string foe = war.Other(ours.Id);
            var spouse = DynastySystem.Spouse(w, head);
            var speaker = spouse is { Alive: true } && HomeId(w, head, spouse) != foe ? spouse
                : Children(w, head).Where(k => k.Age >= DynastySystem.AgeOfMajority && k.HouseId == head.HouseId).OrderByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault()
                ?? Household(w, head).Where(k => k.HouseId == head.HouseId && !FleetSystem.Captive(k)).OrderByDescending(k => Opinion.Of(w, k.Id, head.Id)).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault();   // a head with nobody at home was asked by nobody (the fan's round)
            if (speaker == null || speaker.Flags.Any(f => f.StartsWith($"table_warbegun:{foe}:", StringComparison.Ordinal) || f == $"table_war:{foe}:{war.Since}")) continue;
            string about = w.House(foe) is { } fh && Economy.HeadOf(w, fh) is { Alive: true } fhd && fhd.Id != speaker.Id ? fhd.Id : "";
            if (about.Length == 0) continue;
            list.Add(new Scene(WarBegun, speaker.Id, about, "", $"table_warbegun:{foe}:{war.Since}"));
            break;   // one war is enough to speak of in a year
        }

        // a war of two years or more, over since the last year opened: the two heads sign it, in a room (the fan's round: "Peace: no scene, no table,
        // no word from anybody, after four years of war")
        if (OurPeace(w, ours.Id) is { } over && Economy.HeadOf(w, w.House(over.Other(ours.Id))!) is { Alive: true } signer && !FleetSystem.Captive(signer) && !w.WorldFlags.Contains(PeaceTold(over))
            && Household(w, head).Where(k => k.Id != signer.Id).OrderByDescending(k => DynastySystem.Spouse(w, head)?.Id == k.Id).ThenByDescending(k => Opinion.Of(w, k.Id, head.Id)).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault() is { } second)
            list.Add(new Scene(PeaceMade, second.Id, signer.Id, "", ""));

        // the last world of the house taken in a war: whoever kept its keys
        if (Presentation.Goals.WorldsHeld(w, ours.Id) == 0 && w.Wars.SelectMany(x => x.Years).Where(y => y.Turn >= w.Turn - 1).SelectMany(y => y.Changed).LastOrDefault(c => c.World && c.FromId == ours.Id) is { } gone
            && w.House(gone.ToId) is { } winner && Economy.HeadOf(w, winner) is { Alive: true } now && Household(w, head).Where(k => k.Id != now.Id && !FleetSystem.Captive(k)).OrderByDescending(k => DynastySystem.Spouse(w, head)?.Id == k.Id).ThenByDescending(k => Opinion.Of(w, k.Id, head.Id)).ThenBy(k => k.Id, StringComparer.Ordinal).FirstOrDefault() is { } keeper
            && !keeper.Flags.Contains("table_home:" + gone.HoldingId)) list.Add(new Scene(HomeLost, keeper.Id, now.Id, "", "table_home:" + gone.HoldingId));

        // a grown child of the head, not married, whose younger brother or sister was married this year or as it turned
        var kids = Children(w, head);
        foreach (var c in kids.Where(k => k.HouseId == head.HouseId && k.Age >= 20 && w.MarriageOf(k.Id) == null && !CourtshipSystem.Promised(w, k.Id)))
        {
            var younger = kids.Where(s => s.Id != c.Id && s.Age < c.Age && w.MarriageOf(s.Id) is { } m && m.Since >= w.Turn - 1).OrderBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
            if (younger == null || c.Flags.Contains("table_passed:" + younger.Id)) continue;
            list.Add(new Scene(SiblingWed, c.Id, younger.Id, "", "table_passed:" + younger.Id));
        }
        // one of the household whose regard of the head has gone cold, the coldest first; and one whose regard has grown warm, the warmest
        var all = Household(w, head);
        if (Spaced(w, "table:cold") && all.Where(c => Opinion.Of(w, c.Id, head.Id) <= ColdAt && Ripe(w, c, head) && !c.Flags.Any(f => f.StartsWith("table_cold:", StringComparison.Ordinal) && int.TryParse(f[11..], out int t) && w.Turn - t < ColdYears))
               .OrderBy(c => Opinion.Of(w, c.Id, head.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() is { } cold)
            list.Add(new Scene(Cold, cold.Id, "", "", "table_cold:" + w.Turn));
        if (Spaced(w, "table:warm") && all.Where(c => Opinion.Of(w, c.Id, head.Id) >= WarmAt && Ripe(w, c, head) && !c.Flags.Contains("table_warm"))
               .OrderByDescending(c => Opinion.Of(w, c.Id, head.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault() is { } warm)
            list.Add(new Scene(Warm, warm.Id, "", "", "table_warm"));
        return list.OrderBy(x => Array.IndexOf(Order, x.Flag)).ToList();   // a stable sort: within a kind, the order found
    }

    /// <summary>The order the scenes are offered in, the most pressing first: a child's death before anything, then the promises come due,
    /// the wars, the falls and the deaths far away, and the weddings last.</summary>
    private static readonly string[] Order = { ChildDied, HomeLost, PeaceMade, OurBlood, PromiseBroken, PromiseKept, WarOnTheirs, WeTookTheirLast, TheirsFell, ParentDied, WarBegun, MatchNeverMade, SiblingWed, Cold, Warm };

    /// <summary>Raise the flags a scene is drawn by: the world flag, the speaker and the one it is about, the dead it speaks of.</summary>
    public static void Raise(World w, Scene s)
    {
        w.WorldFlags.Add(s.Flag);
        // nobody asks the head why they chose a war that was declared on them (the fan's round): that one has words of its own
        if (s.Flag == WarBegun && w.Protagonist is { } head && w.Wars.LastOrDefault(x => x.Ended == 0 && x.Between(head.HouseId, w.Char(s.AboutId)?.HouseId ?? "")) is { } war)
            w.WorldCounters[Events.EventEngine.VersionKey(WarCard)] = (TheyDeclared(w, war, head.HouseId) ? WarTheirs : 0) + war.Since % 2;
        if (s.Flag == PeaceMade && w.Protagonist is { } signs && OurPeace(w, signs.HouseId) is { } done)
        {
            w.WorldCounters[Events.EventEngine.VersionKey(PeaceCard)] = Math.Sign(WarLedger.Outcome(done, signs.HouseId)) switch { > 0 => 1, < 0 => 2, _ => 0 };
            w.WorldFlags.Add(PeaceTold(done));
        }
        w.Char(s.SpeakerId)?.Flags.Add(SpeakerFlag);
        if (s.AboutId.Length > 0) w.Char(s.AboutId)?.Flags.Add(AboutFlag);
        if (s.DeadId.Length > 0) w.WorldFlags.Add(DeadMark + ":" + s.DeadId);
    }

    /// <summary>The card of a war begun, and the first of its versions that is told of a war the other house declared.</summary>
    public const string WarCard = "the_war_at_table"; public const int WarTheirs = 2;
    /// <summary>Whether the other house declared the war: by who declared it, or, where that was not kept, by which house it is written under.</summary>
    public static bool TheyDeclared(World w, War war, string ours) => w.Char(war.DeclaredBy)?.HouseId is { Length: > 0 } by && war.Involves(by) ? by != ours : war.HouseA != ours;

    /// <summary>The card of a peace: its own words for one that nobody won, then one won, then one lost.</summary>
    public const string PeaceCard = "the_treaty_room"; public const int PeaceAfter = 2;
    private static string PeaceTold(War war) => $"table_peace_told:{war.HouseA}:{war.HouseB}:{war.Since}";
    /// <summary>The last war of the house with another of the Reach, if it lasted <see cref="PeaceAfter"/> years and ended since the year before opened.</summary>
    private static War? OurPeace(World w, string ours) => w.PastWars.LastOrDefault(x => x.Involves(ours) && x.Ended >= w.Turn - 1 && x.Ended - x.Since >= PeaceAfter && w.House(x.Other(ours)) != null
        && !World.Outsider(x.Other(ours)) && !w.AtWar(ours, x.Other(ours)) && Presentation.Goals.WorldsHeld(w, x.Other(ours)) > 0);

    /// <summary>Lower them again, drawn or not: the report keeps who it bound, and nothing else is drawn by them.</summary>
    public static void Lower(World w, Scene s)
    {
        w.WorldFlags.Remove(s.Flag); if (s.Flag == WarBegun) w.WorldCounters.Remove(Events.EventEngine.VersionKey(WarCard)); if (s.Flag == PeaceMade) w.WorldCounters.Remove(Events.EventEngine.VersionKey(PeaceCard));
        w.Char(s.SpeakerId)?.Flags.Remove(SpeakerFlag);
        if (s.AboutId.Length > 0) w.Char(s.AboutId)?.Flags.Remove(AboutFlag);
        if (s.DeadId.Length > 0) w.WorldFlags.Remove(DeadMark + ":" + s.DeadId);
    }

    /// <summary>The scene has come: the speaker is marked with it, so it does not come again for the same cause, and a promise it settles is
    /// settled. A promise broken by taking the family's last world is the fall too: it is not spoken of twice.</summary>
    public static void Heard(World w, Scene s)
    {
        if (w.Char(s.SpeakerId) is not { } c || w.Protagonist is not { } head) return;
        if (s.Mark.Length > 0) c.Flags.Add(s.Mark);
        if (s.Flag is Cold or Warm) w.WorldCounters[s.Flag == Cold ? "table:cold" : "table:warm"] = w.Turn;
        if (s.Flag is PromiseBroken or PromiseKept)
        {
            c.Flags.Remove(PromisedFlag);
            string home = HomeId(w, head, c);
            if (home.Length > 0 && Presentation.Goals.WorldsHeld(w, home) == 0) c.Flags.Add("table_fell:" + home);
        }
        if (s.Flag == MatchNeverMade) { c.Flags.Remove(MatchPromisedFlag); c.Flags.RemoveWhere(f => f.StartsWith("table_match_since:", StringComparison.Ordinal)); }
    }

    /// <summary>A match promised at the table is dated, so the game knows when it is overdue (the effect sets the flag; this the year).</summary>
    public static void DatePromises(World w)
    {
        if (w.Protagonist is not { } head) return;
        // a promise dies with the head who made it: a new head is not told "you promised me"
        string key = "table_head:" + head.Id;
        if (!w.WorldFlags.Contains(key))
        {
            bool had = w.WorldFlags.RemoveWhere(f => f.StartsWith("table_head:", StringComparison.Ordinal)) > 0; w.WorldFlags.Add(key);
            if (had) foreach (var c in w.Characters.Values) { c.Flags.Remove(PromisedFlag); c.Flags.Remove(MatchPromisedFlag); c.Flags.RemoveWhere(f => f.StartsWith("table_match_since:", StringComparison.Ordinal)); }
        }
        foreach (var c in Children(w, head).Where(c => c.Flags.Contains(MatchPromisedFlag) && !c.Flags.Any(f => f.StartsWith("table_match_since:", StringComparison.Ordinal))))
            c.Flags.Add("table_match_since:" + w.Turn);
        // a promised match made: the promise is kept, and is let go
        foreach (var c in Children(w, head).Where(c => c.Flags.Contains(MatchPromisedFlag) && w.MarriageOf(c.Id) != null))
        {
            c.Flags.Remove(MatchPromisedFlag); c.Flags.RemoveWhere(f => f.StartsWith("table_match_since:", StringComparison.Ordinal));
            RegardBook.Move(w, c, head, 4, RegardBook.Family, "a match promised and made");
        }
    }

    /// <summary>The spouse counts (docs/ALIVE_PLAN.md, item 1): each year the house is at war with the house the spouse was born to, the
    /// spouse thinks a little less of the head. Once a year, as it opens.</summary>
    public static void Drift(World w)
    {
        if (w.InAcademy || w.Protagonist is not { Alive: true } head || w.Counter("table:drift") >= w.Turn) return;
        w.WorldCounters["table:drift"] = w.Turn;
        if (DynastySystem.Spouse(w, head) is not { Alive: true } spouse) return;
        string home = HomeId(w, head, spouse);
        if (home.Length == 0 || !w.Wars.Any(x => x.Between(head.HouseId, home) && x.Ended == 0)) return;
        RegardBook.Move(w, spouse, head, -DriftAtWar, RegardBook.Kin, "the war with " + (w.House(home)?.Name ?? "their family"));
    }

    /// <summary>Whether the last scene of a kind came long enough ago, or never.</summary>
    /// <summary>What someone has felt since before the saga began waits its own while to be said, two years to nine, by the saga
    /// (<see cref="SetBefore"/>); what the head has done since is said as it always was. The people of a start's own plot speak in it, while it runs (StartPlot). The two scenes opened eleven sagas in twelve.</summary>
    private static bool Ripe(World w, Character c, Character head) => !StartPlot.Spared(w, c) && (w.Turn >= w.Counter(BeforeKey)
        || RegardBook.Notes(w, c.Id, head.Id).Where(n => n.Cause is not (RegardBook.Start or RegardBook.Earlier)).Sum(n => Math.Abs(n.Amount)) >= DoneSince);
    public const string BeforeKey = "table:before_from"; private const int DoneSince = 15;
    /// <summary>Set, as the first year opens, the year from which old feelings are spoken of. Off a copy of the world's dice, so none is spent;
    /// later again where the player had such a scene in the first years of the last sagas.</summary>
    public static void SetBefore(World w) => w.WorldCounters[BeforeKey] = (w.SeenBefore.Contains(EventOf(Cold)) || w.SeenBefore.Contains(EventOf(Warm)) ? 5 : 2) + Data.WorldBuilder.RngFor(w).NextInt(0, 7);
    private static string EventOf(string flag) => flag == Cold ? "something_between_you" : "one_who_stands_by_you";

    private static bool Spaced(World w, string key) => !w.WorldCounters.TryGetValue(key, out int last) || w.Turn - last >= Spacing;

    /// <summary>Everyone at the head's table: the spouse, and those of the house of age, blood or taken in, by id.</summary>
    public static List<Character> Household(World w, Character head)
    {
        var list = new List<Character>();
        if (DynastySystem.Spouse(w, head) is { Alive: true } spouse && !FleetSystem.Captive(spouse)) list.Add(spouse);
        if (w.House(head.HouseId) is { } house)
            list.AddRange(house.Members.Select(w.Char).OfType<Character>().Where(c => c.Alive && !FleetSystem.Captive(c) && c.Id != head.Id && c.Age >= DynastySystem.AgeOfMajority && !list.Contains(c))
                .OrderBy(c => c.Id, StringComparer.Ordinal));
        return list;
    }

    /// <summary>The mark of one who has spoken with the head of a war on their own family, or was there when it was made.</summary>
    public static string WarSpokenOf(string home, int since) => $"table_war:{home}:{since}";

    /// <summary>A match held against the head: by name, where the head married the one they had courted ("coy: never names Isaura").</summary>
    private static string MatchSays(World w, string fromId, string toId)
    {
        if (w.Char(fromId) is { } from && w.Char(toId) is { } head && DynastySystem.Spouse(w, head) is { } s && s.Id != fromId
            && w.History.Any(h => h.Text.Contains(from.Name, StringComparison.Ordinal) && h.Text.Contains(s.Name, StringComparison.Ordinal) && h.Text.Contains("court", StringComparison.Ordinal)))
            return $"{s.Name.Split(' ')[0]}, and which of you {Pronoun.He(s)} married";
        return "a match, and how it was made";
    }

    /// <summary>What one of the household holds to the head's credit from before the story began, said for what they are to the head.</summary>
    private static string Before(World w, string fromId, string toId)
    {
        if (w.Char(fromId) is not { } from || w.Char(toId) is not { } head) return "the years before you were head";
        if (DynastySystem.Spouse(w, head)?.Id == from.Id) return "what the two of you have been to each other since the day you married";
        if (from.FatherId == head.Id || from.MotherId == head.Id) return $"how you raised {Pronoun.Him(from)}";
        if (head.FatherId == from.Id || head.MotherId == from.Id) return $"watching you grow into the house";
        bool sibling = from.FatherId.Length > 0 && from.FatherId == head.FatherId || from.MotherId.Length > 0 && from.MotherId == head.MotherId;
        if (sibling) return "growing up in the same house, long before either of you had any say in it";
        // one sworn to the house: the oath, and the service that came before it (the Risen Officer playthrough of 2026-12-17: Dorn, who came
        // up from the decks with Kessa, stood by her for "the years before you were head")
        if (from.Flags.Contains(DynastySystem.SwornInChar)) return $"the oath {Pronoun.He(from)} swore to your name after years of service at your side";
        // the head of the Borrowed Name is of nobody's blood there, and some of them know it (the price trend of 2026-12-24)
        if (head.Flags.Contains(CampaignSystem.LeadFlag) && w.Protagonist?.Id == "corvane_ilan" && from.HouseId == head.HouseId) return "the years since you came in out of the snow, and what you have made of the house in them";
        // kin the record has no parents for, by the start's own words (the Fallen House and Circling Heir playthroughs, 2026-12-18: a younger
        // sister and a kinswoman stood by the head for "the years before you were head", which said nothing)
        string kin = Presentation.Kinship.Of(w, head, from), he = Pronoun.He(from);
        if (kin.Contains("'s") || kin.Contains("adoption") || kin.Contains("step") || kin == "married into the house") return "the family, and what you have made of it since the house came to you";
        if (kin.Contains("sister") || kin.Contains("brother")) return "growing up in the same house, long before either of you had any say in it";
        if (kin.Contains("ward") || kin.Contains("protégé") || kin.Contains("household")) return $"the roof your house gave {Pronoun.Him(from)} when {he} needed one";
        if (kin.Length > 0 || from.HouseId == head.HouseId && (from.BornHouseId.Length == 0 || from.BornHouseId == head.HouseId))
            return "being of your blood and your house, and how you have carried both since they came to you";
        return $"the years {he} has given the house, before you were head and since";
    }

    /// <summary>What one of the household holds most against the head, as it comes out at the table ("the war with House Vane", "how you have
    /// voted in the chamber"): the cause of the regard that has cost the most; or what they hold most to the head's credit.</summary>
    public static string Why(World w, string fromId, string toId, bool against)
    {
        var note = RegardBook.Notes(w, fromId, toId).Where(n => against ? n.Amount < 0 : n.Amount > 0).OrderBy(n => against ? n.Amount : -n.Amount).ThenBy(n => n.Cause, StringComparer.Ordinal).FirstOrDefault();
        if (note == null) return against ? "a great many small things, none of which " + (w.Char(fromId) is { } c ? Pronoun.He(c) : "they") + " will name" : "years of small things, none of them said at the time";
        if (note.Cause == RegardBook.Kin && note.Detail.StartsWith("the war with ", StringComparison.Ordinal)) return note.Detail;
        return note.Cause switch
        {
            // what was so before the story began, said for who they are to the head (the Fallen House and Imperial Court runs: "it comes down to
            // the years before you were head", from a wife, which says nothing)
            // against: the scenario's own words for it, where it gave some (the Circling Heir playthrough of 2026-12-17: Castor, who was
            // sure the seat would be his, had "things that were so before you were head", which told the player nothing)
            RegardBook.Start => against ? (note.Detail.Length > 0 ? "what was settled before you were head: " + LowerFirst(note.Detail.Trim().TrimEnd('.')) : "things that were so before you were head") : Before(w, fromId, toId),
            RegardBook.Inherited => "what the head before you did",
            RegardBook.Vote => "how you have voted in the chamber",
            RegardBook.Slight => "slights",
            RegardBook.Ambition => against ? "what was wanted, and what you did about it" : "what was wanted, and how you helped",
            RegardBook.PassedOver => "the line, and where you put it",
            RegardBook.Household => "the household, and how you run it",
            RegardBook.Family => against ? "old quarrels in the family" : "the family, and how you have kept it together",
            RegardBook.Office => "posts given and taken away",
            RegardBook.Marriage => "the marriage",
            RegardBook.Courtship => against ? MatchSays(w, fromId, toId) : "a match, and how it was made",
            RegardBook.Disowned => "who was struck from the line",
            RegardBook.Report => against ? "things you said and did, this year and before" : "things you said and did, when it mattered",
            RegardBook.Schooling => "schooling, and how it was settled",
            RegardBook.Mentor => "a mentor, and what came of it",
            RegardBook.War => "the war",
            RegardBook.Life => "a life shared",
            RegardBook.OldFriend => "an old friendship",
            RegardBook.Kin => "the family by marriage",
            RegardBook.Duty => against ? "something you did in office, and who paid for it" : "something you did in office, and who it helped",   // "it comes down to the duties of office" said nothing (the price trend, 2026-12-24)
            _ => Counted.Lower(RegardBook.CauseName(note.Cause)),
        };
    }

    /// <summary>A sentence carried on after a colon: its first word made small where it is a common word, never where it is a name.</summary>
    private static string LowerFirst(string s)
    {
        string first = s.Split(' ', 2)[0].TrimEnd(',', ';');
        return Common.Contains(first) ? char.ToLowerInvariant(s[0]) + s[1..] : s;
    }
    private static readonly HashSet<string> Common = new(StringComparer.Ordinal) { "He", "She", "They", "His", "Her", "Their", "Your", "You", "The", "A", "An", "It", "Its", "Since", "When", "Once", "Ever", "Years", "After", "Before", "Long", "There", "This", "That", "Every", "No", "Not" };

    /// <summary>The head's children, living, by id.</summary>
    private static List<Character> Children(World w, Character head) =>
        w.Characters.Values.Where(c => c.Alive && (c.FatherId == head.Id || c.MotherId == head.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    /// <summary>Who a scene about a house names: its head, unless that is the speaker, or nobody.</summary>
    private static string AboutOf(World w, string houseId, Character speaker) =>
        w.House(houseId) is { } h && Economy.HeadOf(w, h) is { Alive: true } hd && hd.Id != speaker.Id ? hd.Id : "";

    /// <summary>The war a promise was made in: the latest, standing or ended, between the two houses that the speaker was spoken to about.</summary>
    private static War? PromisedWar(World w, string ours, string home, Character speaker) =>
        w.Wars.Concat(w.PastWars).Where(x => x.Between(ours, home) && speaker.Flags.Contains($"table_war:{home}:{x.Since}")).OrderByDescending(x => x.Since).FirstOrDefault();

    /// <summary>The worlds and stations one house took from the other in a war.</summary>
    private static int TakenIn(War war, string from, string by) => war.Years.SelectMany(y => y.Changed).Count(ch => ch.FromId == from && ch.ToId == by);
}
