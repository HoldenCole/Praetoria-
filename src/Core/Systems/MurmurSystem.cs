using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A civil war you can see coming (docs/STIRRINGS.md). Trouble gathers round one named person of another house: one with fleets and a grievance, or one with worlds and no love for the chair. First there is the
/// grumbling, then the letters, then the oath, and then the war (<see cref="CaesarSystem.Cross"/>, <see cref="PolitySystem.Declare"/>). At each step the head may buy them, promote them, take a friend from them, arrest
/// them, or join them; and with nobody feeding it, it dies down. RNG-free.
/// </summary>
public static class MurmurSystem
{
    public const string WhoChar = "stir_murmur", GrumbleFlag = "stirs_murmur_1", LettersFlag = "stirs_murmur_2", OathFlag = "stirs_murmur_3", CooledFlag = "stirs_murmur_cooled", ChairSuffix = "_chair", LastKey = "murmur_last", CountKey = "murmurs";
    public static readonly string[] Acts = { "buy", "promote", "split", "warn", "arrest", "join", "leave" };
    public static readonly string[] Facts = { "murmur_why", "murmur_friends", "murmur_house", "murmur_strength", "murmur_chair", "murmur_wants" };
    public static readonly string[] StageNames = { "", "The grumbling", "The letters", "The oath" };
    public const int First = 7, Every = 10, NeedsScore = 30, Opens = 40, ToLetters = 55, ToOath = 72, Breaks = 88, BuyHeat = 20, PromoteHeat = 34, SplitHeat = 14, WarnHeat = 10, JoinHeat = 14, HeldYears = 6;

    private static CaesarSystem? Caesar(World w) => Deeds.Of(w)?.Caesar;
    private static PolitySystem? Polities(World w) => Deeds.Of(w)?.Polities;
    public static Character? Who(World w) => w.Murmur is { } m && w.Char(m.PersonId) is { Alive: true } c ? c : null;
    public static int Hulls(World w, Murmur m) => FleetSystem.StrengthOf(w, m.HouseId) + (m.Stage >= 3 ? m.Friends.Sum(id => FleetSystem.StrengthOf(w, id)) : 0);
    public static string Named(World w, Murmur m) => w.Galaxy?.Region(m.RegionId)?.Name is { } n ? Counted.Mid(n) : "their worlds";

    /// <summary>What stands in the way of it ending in a war at all, whatever anybody feels.</summary>
    private static bool Can(World w, House h, string kind, string regionId)
    {
        if (w.CivilWar != null || CaesarSystem.GreatWar(w) || !PolitySystem.InReach(w, h.Id) || Deeds.Chair(w)?.Id == h.Id || RegionSystem.CapitalHolder(w)?.Id == h.Id) return false;
        if (kind == "land") return Polities(w) is { } p && p.DeclareRefusal(w, h, regionId, PolitySystem.FormOf(w, h), march: true) == null;
        return !w.IsImperium && w.Galaxy is { Capital.Length: > 0 } && RegionSystem.CapitalHolder(w) != null && CaesarSystem.GeneralOf(w, h) != null && FleetSystem.StrengthOf(w, h.Id) >= CaesarSystem.MarchHulls;
    }
    /// <summary>How ready a house is for it: a grievance, what it thinks of the chair, the temper of the one it would gather round, a walk out of the Senate that got it nothing.</summary>
    private static int Score(World w, House h, Character c, House chair)
    {
        int like = Opinion.OfHouse(w, h, chair), s = -like / 2; if (CaesarSystem.Grievance(w, h) != null) s += 30; if (w.Counter(BandSystem.SnubKey + h.Id) is > 0 and var t && w.Turn - t <= 6) s += 25;
        if (c.NatureTraits.Any(x => x is "Ambitious" or "Proud" or "Ruthless" or "Vengeful")) s += 14; if (c.Ambition is "seize_the_throne" or "outshine_all_rivals") s += 12; if (c.NatureTraits.Any(x => x is "Loyal" or "Humble" or "Calm")) s -= 14;
        if (chair.Legitimacy < 40) s += 10; else if (chair.Legitimacy >= 75) s -= 10; return s + (int)(Deeds.Roll(w, "murmur" + h.Id) % 14);
    }
    private static (string kind, string region) KindFor(World w, House h)
    {
        if (Can(w, h, "sword", "")) return ("sword", ""); var r = PolitySystem.RegionsOf(w, h).FirstOrDefault(r => Can(w, h, "land", r.Id)); return r != null ? ("land", r.Id) : ("", "");
    }

    public static void Tick(World w)
    {
        if (w.Murmur is { } m) { Go(w, m); return; }
        foreach (var c in w.Characters.Values) c.Flags.Remove(WhoChar);
        if (w.Turn < First || w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < Every || w.CivilWar != null || CaesarSystem.GreatWar(w) || PolitySystem.Weary(w) || Deeds.Chair(w) is not { } chair) return;
        var best = Deeds.Reach(w).Where(h => h.Id != chair.Id && h.Id != w.Protagonist?.HouseId).Select(h => (h, k: KindFor(w, h))).Where(x => x.k.kind.Length > 0).Select(x => (x.h, x.k, c: x.k.kind == "sword" ? CaesarSystem.GeneralOf(w, x.h)! : Economy.HeadOf(w, x.h)!))
            .Select(x => (x.h, x.k, x.c, s: Score(w, x.h, x.c, chair))).Where(x => x.s >= NeedsScore).OrderByDescending(x => x.s).ThenBy(x => x.h.Id, StringComparer.Ordinal).FirstOrDefault();
        if (best.h != null) Begin(w, best.h, best.c, best.k.kind, best.k.region);
    }
    /// <summary>A general who would have marched this year without a word (<see cref="CaesarSystem.Tick"/>), or a house that would have walked its region out (<see cref="RegionSystem"/>): in a game being played it
    /// gathers first, where it can be seen and something can be done. False where there is nobody to see it.</summary>
    public static bool Gathers(World w, House h, string kind, string regionId = "")
    {
        if (Deeds.Of(w) == null || w.InAcademy || w.Protagonist is not { Alive: true } || h.Id == w.Protagonist.HouseId) return false;
        if (w.Murmur != null) return true;   // one at a time: it waits its turn, or has it already
        var c = kind == "sword" ? CaesarSystem.GeneralOf(w, h) : Economy.HeadOf(w, h); if (c == null || Deeds.Chair(w) == null || !Can(w, h, kind, regionId)) return false; if (w.Counter(LastKey) > 0 && w.Turn - w.Counter(LastKey) < 4) return true;
        Begin(w, h, c, kind, regionId).Heat = 55; return true;
    }
    public static Murmur Begin(World w, House h, Character c, string kind, string regionId)
    {
        var chair = Deeds.Chair(w)!; string why = CaesarSystem.Grievance(w, h) ?? (w.Counter(BandSystem.SnubKey + h.Id) > 0 && w.Turn - w.Counter(BandSystem.SnubKey + h.Id) <= 6 ? "the Senate would not hear what it asked for" : kind == "land" ? $"{Counted.Cap(Named(w, new Murmur { RegionId = regionId }))} does the paying, and {w.Galaxy?.System(w.Galaxy.Capital)?.Name ?? "the capital"} the spending" : $"{chair.Name} has had what {h.Name} was owed");
        var m = w.Murmur = new Murmur { PersonId = c.Id, HouseId = h.Id, Kind = kind, RegionId = regionId, Why = why, Since = w.Turn, StageSince = w.Turn, Heat = Opens }; w.WorldCounters[CountKey] = w.Counter(CountKey) + 1; c.Flags.Add(WhoChar);
        Told(w, m, GrumbleFlag); w.Log($"People had begun to say {c.Name}'s name in a particular way. It was put about that {why}."); w.Tell("warn", $"There is grumbling, and it has a name in it: {c.Name} of {h.Name}", "senate:orders", c.Id); return m;
    }
    private static void Told(World w, Murmur m, string flag) { Deeds.LowerAll(w, "stirs_murmur"); Deeds.Mark(w, Deeds.InTheChair(w) ? flag + ChairSuffix : flag); }

    /// <summary>What the year adds and takes away, cause by cause.</summary>
    public static List<(string Why, int By)> Causes(World w, Murmur m)
    {
        var list = new List<(string, int)> { ("Talk of this kind grows by itself", 8) }; if (w.House(m.HouseId) is not { } h || Deeds.Chair(w) is not { } chair || Who(w) is not { } c) return list;
        if (CaesarSystem.Grievance(w, h) is not null) list.Add(("The house has a grievance", 5)); int like = Opinion.OfHouse(w, h, chair); if (like <= -30) list.Add(($"It hates {chair.Name}", 4)); else if (like >= 20) list.Add(($"It thinks well of {chair.Name}", -10));
        if (chair.Legitimacy >= 70) list.Add(($"{chair.Name} stands high in the Reach", -5)); else if (chair.Legitimacy < 35) list.Add(($"{chair.Name} stands low in the Reach", 4)); if (m.Friends.Count > 0) list.Add(($"{Counted.Cap(Counted.Word(m.Friends.Count))} {(m.Friends.Count == 1 ? "house writes" : "houses write")} back", m.Friends.Count * 2));
        if (c.NatureTraits.Any(x => x is "Loyal" or "Calm" or "Humble")) list.Add(($"{Deeds.First(c)} has little stomach for it", -4)); return list;
    }
    /// <summary>Nobody marches on themselves: a friend who has come to lead the Reach since, or has left it, is a friend of it no longer.</summary>
    public static void Tidy(World w) { if (w.Murmur is not { } m) return; string leads = Deeds.Chair(w)?.Id ?? ""; m.Friends.RemoveAll(id => id == leads || w.House(id) == null || !PolitySystem.InReach(w, id)); }
    private static void Go(World w, Murmur m)
    {
        if (Who(w) is not { } c || w.House(m.HouseId) is not { } h) { End(w, "The one it had gathered round was dead, and nobody else would stand in the place."); return; }
        if (c.HouseId != m.HouseId) { End(w, "The one it had gathered round was of another house now, and had other things to think about."); return; }
        Tidy(w);
        if (!Can(w, h, m.Kind, m.RegionId)) { var k = KindFor(w, h); if (k.kind.Length == 0) { End(w, "Things had moved on, and what it had wanted to break was already broken."); return; } (m.Kind, m.RegionId) = k; }
        if (Deeds.Chair(w) is { } chair && chair.Id != w.Protagonist?.HouseId && m.Stage >= 2 && w.Turn > m.StageSince && Deeds.Roll(w, "chair") % 4 == 0 && chair.Treasury.Credits >= 40)
        { chair.Treasury.Credits -= 8; h.Treasury.Credits += 8; TurnStages.Note(w, chair, "Paid to a house that was restless", -8); m.Heat -= BuyHeat; w.Log($"{chair.Name} sent {c.Name} a long letter and a large draft on the treasury."); }
        if (w.Turn > m.Since) m.Heat += Causes(w, m).Sum(x => x.By); m.Heat = Math.Clamp(m.Heat, 0, 100); if (m.Heat <= 0) { Cooled(w, m); return; }
        int held = w.Turn - m.StageSince;
        if (m.Stage == 1 && m.Heat >= ToLetters && held >= 1) { m.Stage = 2; m.StageSince = w.Turn; Gather(w, m, h, 2); Told(w, m, LettersFlag); w.Log($"{c.Name} of {h.Name} was writing letters, and {(m.Friends.Count == 0 ? "nobody had yet admitted to having one" : Deeds.List(m.Friends.Select(id => w.House(id)?.Name ?? "")) + " wrote back")}."); w.Tell("warn", $"{c.Name} is writing letters: {(m.Friends.Count == 0 ? "nobody has answered yet" : Deeds.List(m.Friends.Select(id => w.House(id)?.Name ?? "")) + " answered")}", "senate:orders", c.Id); }
        else if (m.Stage == 2 && m.Heat >= ToOath && held >= 2) { m.Stage = 3; m.StageSince = w.Turn; Gather(w, m, h, 4); Swear(w, m, h, c); Told(w, m, OathFlag); w.Tell("bad", $"{c.Name} has taken an oath from {Counted.Hulls(FleetSystem.StrengthOf(w, h.Id))} and {Counted.Houses(m.Friends.Count)}: next comes the war", "senate:orders", c.Id); }
        else if (m.Stage == 3 && m.Heat >= Breaks && held >= 1) Break(w, m, h, c);
        else if (m.Stage == 3 && m.Heat < ToLetters - 15) { m.Stage = 2; m.StageSince = w.Turn; w.Log($"Some of those who had sworn to {c.Name} began to say that it had only been a dinner."); }
    }
    private static void Gather(World w, Murmur m, House h, int most)
    {
        var chair = Deeds.Chair(w); foreach (var x in Deeds.Reach(w).Where(x => x.Id != h.Id && x.Id != chair?.Id && x.Id != w.Protagonist?.HouseId && !m.Friends.Contains(x.Id) && !w.AtWar(x.Id, h.Id)).Select(x => (x, s: Opinion.OfHouse(w, x, h) - (chair == null ? 0 : Opinion.OfHouse(w, x, chair)) / 2 + (w.Banding?.Members.Contains(x.Id) == true && w.Banding.Members.Contains(h.Id) ? 15 : 0)))
            .Where(x => x.s >= 15).OrderByDescending(x => x.s).ThenBy(x => x.x.Id, StringComparer.Ordinal).Take(Math.Max(0, most - m.Friends.Count(id => id != w.Protagonist?.HouseId))).ToList()) m.Friends.Add(x.x.Id);
    }
    /// <summary>The oath: the crews of the house's own fleets swear to the person, and not to the Reach.</summary>
    private static void Swear(World w, Murmur m, House h, Character c)
    {
        w.Log($"The captains of {h.Name} stood in a ring, each with one hand on the same flag, and swore to {c.Name} by name."); if (m.Kind != "sword") return;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == h.Id && f.Strength > 0 && !f.Office && f.AdmiralId.Length > 0 && w.Char(f.AdmiralId)?.HouseId == h.Id)) { if (f.AdmiralId != c.Id) continue; f.DevotedTo = c.Id; f.Devotion = Math.Max(f.Devotion, CaesarSystem.DevotedAt + 10); }
    }
    private static void Break(World w, Murmur m, House h, Character c)
    {
        var friends = m.Friends.Select(id => w.House(id)).OfType<House>().Where(x => PolitySystem.InReach(w, x.Id) && x.Id != Deeds.Chair(w)?.Id).ToList(); var mine = w.Protagonist?.HouseId; w.WorldCounters[LastKey] = w.Turn; Deeds.LowerAll(w, "stirs_murmur"); w.Murmur = null; c.Flags.Remove(WhoChar);
        w.Tell("bad", $"What gathered round {c.Name} has broken: {(m.Kind == "sword" ? "the fleets are on the move" : Named(w, m) + " is going its own way")}", "senate:orders", c.Id);
        foreach (var x in friends) if (Economy.HeadOf(w, x) is { } a && Economy.HeadOf(w, h) is { } b) RegardBook.Move(w, a.Id, b.Id, 10, RegardBook.War, "Swore the same oath");
        if (m.Kind == "sword" && Caesar(w) is { } caesar && CaesarSystem.GeneralOf(w, h) != null) { caesar.Cross(w, h); foreach (var x in friends) if (w.CivilWar != null && caesar.JoinRefusal(w, x, CaesarSystem.General) == null) caesar.Join(w, x, CaesarSystem.General); }
        else if (Polities(w) is { } p) { foreach (var x in friends) w.WorldCounters[PolitySystem.PledgeKey(x.Id, h.Id)] = w.Turn; if (p.FreeMarchRefusal(w, h, m.RegionId) == null) p.FreeMarch(w, h, m.RegionId); else p.Declare(w, h, m.RegionId, PolitySystem.FormOf(w, h)); if (mine != null && friends.Any(x => x.Id == mine) && Economy.HeadOf(w, h) is { } lead) RegardBook.Move(w, lead.Id, w.ProtagonistId, 10, RegardBook.War, "Kept the oath"); }
    }
    private static void Cooled(World w, Murmur m)
    {
        var c = Who(w); if (c != null) w.Log($"People stopped saying {c.Name}'s name in that particular way. {Pronoun.HeCap(c)} {Pronoun.Verb(c, "was", "was")} seen at the theatre, in the ordinary seats."); if (c != null) w.Tell("good", $"What was gathering round {c.Name} has died down", "senate:orders", c.Id);
        w.Murmur = null; w.WorldCounters[LastKey] = w.Turn; Deeds.LowerAll(w, "stirs_murmur"); if (c != null && w.Turn - m.Acted <= 3 && m.Acted > 0) Deeds.Mark(w, CooledFlag); else c?.Flags.Remove(WhoChar);
    }
    private static void End(World w, string line) { var m = w.Murmur!; w.Log($"Nothing came of what had gathered round {w.Char(m.PersonId)?.Name ?? "one name"}. {line}"); w.Char(m.PersonId)?.Flags.Remove(WhoChar); w.Murmur = null; w.WorldCounters[LastKey] = w.Turn; Deeds.LowerAll(w, "stirs_murmur"); }

    /// <summary>The chance, in a hundred, that they are taken before they can be warned.</summary>
    public static int ArrestOdds(World w, Murmur m)
    {
        var chair = Deeds.Chair(w); int ours = chair == null ? 0 : FleetSystem.StrengthOf(w, chair.Id) + (chair.Id == w.Protagonist?.HouseId ? 0 : FleetSystem.StrengthOf(w, w.Protagonist?.HouseId ?? "")), theirs = Hulls(w, m);
        return Math.Clamp((m.Stage == 1 ? 80 : m.Stage == 2 ? 62 : 40) + Math.Clamp((ours - theirs) * 2, -25, 20) + (w.Protagonist?.Skill("intrigue") ?? 0) * 2, 10, 95);
    }

    public static Doing? Deed(World w, string act, string target)
    {
        if (w.Murmur is not { } m || Who(w) is not { } c || w.House(m.HouseId) is not { } h || Deeds.Mine(w) is not { } house || w.Protagonist is not { } me) return null;
        bool chairs = Deeds.InTheChair(w), with = m.Friends.Contains(house.Id); var chair = Deeds.Chair(w); string first = Deeds.First(c), him = Pronoun.Him(c); var head = Economy.HeadOf(w, h);
        void Regard(Character? x, int by, string why) { if (x != null && x.Id != me.Id) RegardBook.Move(w, x.Id, me.Id, by, RegardBook.Answered, why); }
        void Cool(int by) { m.Heat = Math.Max(0, m.Heat - by); m.Acted = w.Turn; Deeds.LowerAll(w, "stirs_murmur"); if (m.Heat == 0) Cooled(w, m); }
        string? once = m.Acted == w.Turn ? "you have done something about it this year already" : null;
        switch (act)
        {
            case "buy":
                int sum = 4 + 4 * m.Stage; return new Doing { Label = "Buy " + him, Words = $"it cools by {BuyHeat} (from {m.Heat})", Chip = "−" + BuyHeat + " heat", Icon = "coins-pile", Credits = sum, Said = $"buy {c.Name}", No = with ? "you are in it yourself" : once,
                    Act = () => { h.Treasury.Credits += sum; Regard(c, 5, "Paid what was owed"); w.Log($"{house.Name} paid {h.Name} what it said it was owed, and did not ask to see the reckoning."); Cool(BuyHeat); } };
            case "promote":
                return new Doing { Label = m.Kind == "sword" ? "Vote " + him + " a triumph" : "Make " + him + " warden of the region", Words = m.Kind == "sword" ? $"it cools by {PromoteHeat}, and {first} has one more triumph to {Pronoun.His(c)} name" : $"it cools by {PromoteHeat}, and {h.Name} stands 5 higher", Chip = "−" + PromoteHeat + " heat", Icon = "laurels", Influence = 2, Said = $"raise {c.Name} up",
                    No = with ? "you are in it yourself" : !chairs ? $"only {chair?.Name ?? "the chair"} can do that, and you do not lead the Reach" : once,
                    Act = () => { if (m.Kind == "sword") w.WorldCounters[CaesarSystem.TriumphKey(c.Id)] = CaesarSystem.Triumphs(w, c) + 1; else LegitimacyBook.Move(w, h, 5, LegitimacyBook.Offices, "Made warden of its region"); Regard(c, 15, "Gave what was due"); LifeSystem.Note(w, c, "honour", m.Kind == "sword" ? "Voted a triumph." : $"Made warden of {Named(w, m)}.");
                        w.Log(m.Kind == "sword" ? $"{c.Name} rode through the capital with {Pronoun.His(c)} captains behind {him}, and {house.Name} held the horse." : $"{c.Name} was made warden of {Named(w, m)}, with a chain of office and a very small staff."); Cool(PromoteHeat); } };
            case "split":
                var friend = w.House(target) is { } t && m.Friends.Contains(t.Id) && t.Id != house.Id ? t : m.Friends.Where(id => id != house.Id).Select(id => w.House(id)).OfType<House>().OrderByDescending(x => Opinion.OfHouse(w, x, house)).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                return new Doing { Label = "Take a friend from " + him, Words = friend == null ? $"one house fewer behind {first}" : $"{friend.Name} stops answering {first}'s letters, and it cools by {SplitHeat}", Chip = "One friend fewer", Icon = "three-friends", Influence = 2, Said = friend == null ? "take a friend away" : $"talk {friend.Name} round",
                    No = with ? "you are in it yourself" : friend == null ? "nobody has written back yet" : Opinion.OfHouse(w, friend, house) < -30 ? $"{friend.Name} would not see you" : once,
                    Act = () => { m.Friends.Remove(friend!.Id); w.WorldCounters["talked_round:" + friend.Id] = w.Turn; Regard(c, -6, "Turned my friends"); w.Log($"{me.Name} dined with {friend.Name} three nights running. A letter from {c.Name} came on the third, and was used to light the lamp."); Cool(SplitHeat); } };
            case "warn":
                return new Doing { Label = $"Tell {chair?.Name ?? "the chair"} what you know", Words = $"it cools by {WarnHeat}; {chair?.Name} thinks 10 the better of you, and {first} 15 the worse", Chip = "−" + WarnHeat + " heat", Icon = "alert", Said = "tell the chair of it", No = with ? "you are in it yourself" : chairs ? "you lead the Reach: it is you who would be told" : once,
                    Act = () => { if (chair != null) Regard(Economy.HeadOf(w, chair), 10, "Told me in time"); Regard(c, -15, "Informed on me"); w.Log($"{me.Name} went to see {chair?.Name} by the side door, with a list."); Cool(WarnHeat); } };
            case "arrest":
                int odds = ArrestOdds(w, m); return new Doing { Label = "Arrest " + him, Words = $"{odds} in a hundred that {first} is taken, and it ends there; if not, it breaks at once", Chip = odds + " in 100", Icon = "padlock", Good = odds >= 50, Influence = 1, Said = $"arrest {c.Name}", No = with ? "you are in it yourself" : m.Stage == 1 ? "grumbling is not a crime: there is nothing yet to charge anybody with" : once,
                    Act = () => { if (Deeds.Roll(w, "arrest" + c.Id) % 100 < odds) Taken(w, m, c, h, head, me, house); else { w.Log($"The guard that went for {c.Name} found the bed warm, the window open and the letters gone."); m.Acted = w.Turn; if (m.Stage < 3) { Gather(w, m, h, 4); Swear(w, m, h, c); } Break(w, m, h, c); } } };
            case "join":
                return new Doing { Label = with ? "You are in it" : "Join " + him, Words = $"when it breaks, your house goes with {h.Name}; it grows hotter by {JoinHeat}, and {first} thinks 20 the better of you", Chip = "You are in it", Icon = "flying-flag", Good = false, Said = $"join {c.Name}", No = with ? "you have given your word" : chairs ? "it is you it would march on" : w.AtWar(house.Id, h.Id) ? $"you are at war with {h.Name}" : null,
                    Act = () => { m.Friends.Add(house.Id); m.Heat = Math.Min(100, m.Heat + JoinHeat); m.Acted = w.Turn; Regard(c, 20, "Gave me your word"); Deeds.LowerAll(w, "stirs_murmur"); w.Log($"{me.Name} wrote four words to {c.Name}, and had the paper they were written over burned."); } };
            case "leave":
                return !with ? null : new Doing { Label = "Go back on your word", Words = $"it cools by {JoinHeat}, and {first} thinks 30 the worse of you", Chip = "Out of it", Icon = "anticlockwise-rotation", Good = false, Said = "go back on your word", Act = () => { m.Friends.Remove(house.Id); Regard(c, -30, "Went back on a word given to me"); LegitimacyBook.Move(w, house, -2, LegitimacyBook.Family, "Went back on its word"); Cool(JoinHeat); } };
        }
        return null;
    }
    private static void Taken(World w, Murmur m, Character c, House h, Character? head, Character me, House house)
    {
        w.WorldCounters[CaesarSystem.BarredKey(c.Id)] = w.Turn + HeldYears; foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == c.Id)) { f.AdmiralId = ""; f.DevotedTo = ""; f.Devotion = 0; }
        foreach (var x in w.LivingCharacters().Where(x => x.HouseId == h.Id).ToList()) RegardBook.Move(w, x.Id, me.Id, x.Id == c.Id ? -40 : -20, RegardBook.Answered, $"Had {c.Name} arrested"); foreach (var id in m.Friends) if (w.House(id) is { } f && Economy.HeadOf(w, f) is { } fh) RegardBook.Move(w, fh.Id, me.Id, -8, RegardBook.Answered, $"Had {c.Name} arrested");
        LegitimacyBook.Move(w, h, -5, LegitimacyBook.Courts, $"{c.Name} was arrested"); LifeSystem.Note(w, c, "charge", $"Arrested by {house.Name}, and may hold no command until year {w.Turn + HeldYears}.");
        w.Log($"{c.Name} was arrested at breakfast. {Pronoun.HeCap(c)} asked if {Pronoun.He(c)} might finish it, and was allowed to. {Pronoun.HeCap(c)} would hold no command before year {w.Turn + HeldYears}."); w.Tell("good", $"{c.Name} has been arrested: it ends there", "senate:orders", c.Id);
        w.Murmur = null; c.Flags.Remove(WhoChar); w.WorldCounters[LastKey] = w.Turn; Deeds.LowerAll(w, "stirs_murmur");
    }
    public static string? Fact(World w, string key) => w.Murmur is not { } m ? null : key switch
    {
        "murmur_why" => m.Why, "murmur_house" => w.House(m.HouseId)?.Name, "murmur_friends" => m.Friends.Count == 0 ? null : Deeds.List(m.Friends.Where(id => id != w.Protagonist?.HouseId).Select(id => w.House(id)?.Name ?? "")), "murmur_strength" => Counted.Hulls(Hulls(w, m)), "murmur_chair" => Deeds.Chair(w)?.Name,
        "murmur_wants" => m.Kind == "sword" ? "the capital" : Named(w, m) + " out of the Reach", _ => null
    };
}
