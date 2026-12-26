using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The great turns of a saga (docs/EVENTS.md, "Great turns"; the owner, 2026-12-26: "I like big story events unfolding. Doesn't have to be
/// a set story per say just big events and twists"). Each is a large happening of three to five years, told in linked scenes, that moves the
/// real world between them (unrest, wars, fleets, who leads a house, how many live on a world). What is behind it is settled as it begins,
/// from who is in this saga, and is not said: each scene carries a sign of it (<see cref="Sign"/>), and the last scenes tell which it was, so the same turn in
/// another saga has another truth. One runs at a time, the next some years after. No dice of the saga's are thrown.
/// </summary>
public static class Upheaval
{
    public const string Prefix = "up:", OverPrefix = "up_over:", CastPrefix = "upheaval_", DealtKey = "up_dealt", EndedKey = "up_ended", BegunKey = "up_begun";
    /// <summary>The first year one may begin, the years of quiet after one ends, and the years without a scene after which one is let go.</summary>
    public const int FromTurn = 4, Quiet = 3, LetGo = 3;

    public sealed record Turn(string Id, string Name, string First, string[] Truths);
    public static readonly IReadOnlyList<Turn> All = new Turn[]
    {
        new("nobody", "Signed, Nobody", "signed_nobody", new[] { "nobody_is_kin", "nobody_is_paid", "nobody_is_real" }),
        new("letters", "Three people knew", "word_for_word", new[] { "letters_one", "letters_forged" }),
        new("seventh", "The fleet that was lost", "running_lights", new[] { "seventh_ours", "seventh_theirs", "seventh_false" }),
        new("table", "A table long enough", "a_table_long_enough", new[] { "table_left", "table_right", "table_third" }),
        new("sun", "Eleven plates of glass", "eleven_plates_of_glass", new[] { "sun_true", "sun_false" }),
    };
    /// <summary>Every flag that says what is behind a turn: set as it begins, read by conditions and by versions of the words.</summary>
    public static readonly HashSet<string> Truths = All.SelectMany(t => t.Truths).ToHashSet(StringComparer.Ordinal);

    /// <summary>The name of the great turn a report is a scene of, or null.</summary>
    public static string? NameOf(EventDef def) => IdOf(def) is { } id ? All.First(t => t.Id == id).Name : null;
    private static string? IdOf(EventDef def) => def.Conditions.OfType<WorldFlagCondition>().Where(c => c.Value && c.Flag.StartsWith(Prefix, StringComparison.Ordinal)).Select(c => c.Flag[Prefix.Length..]).FirstOrDefault();
    /// <summary>The one under way, or null.</summary>
    public static Turn? Running(World w) => All.FirstOrDefault(t => w.HasFlag(Prefix + t.Id) && !w.HasFlag(OverPrefix + t.Id));

    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) { h ^= ch; h *= 16777619; } h ^= h >> 15; h *= 2246822519; h ^= h >> 13; return h; }
    /// <summary>What tells one saga from another of the same start: kept as the first turn begins, so that a replay from there says the same.</summary>
    private const string SaltKey = "up_salt";
    private static string Salt(World w)
    {
        if (!w.WorldCounters.TryGetValue(SaltKey, out int s)) w.WorldCounters[SaltKey] = s = (int)((w.RngState ^ (w.RngState >> 29)) & 0x3fffffff);
        return s + ":" + w.Start;
    }

    /// <summary>The scene the year opens on, if a great turn has one: the next of the one under way, or the first of a new one. None beside a
    /// written story, at the Academy or on the eve of a burial.</summary>
    public static FiredEvent? Open(World w, EventEngine engine, ContentDatabase content, bool story, IReadOnlyCollection<string> already)
    {
        if (story || w.InAcademy || w.Turn < FromTurn || w.Start == "the_old_lion" && w.Turn < 6 || w.Protagonist is not { } me || EventEngine.BurialWaiting(w)) return null;
        if (Running(w) is { } on)
        {
            if (Deal(w, engine, on.Id, already) is { } next) return next;
            if (w.Turn - w.Counter(DealtKey) >= LetGo) End(w, on.Id);
            return null;
        }
        if (w.Counter(EndedKey) is var last && last > 0 && w.Turn - last < Quiet) return null;
        string salt = Salt(w);
        foreach (var t in All.Where(t => !w.HasFlag(Prefix + t.Id)).OrderBy(t => w.SeenBefore.Contains(t.First)).ThenBy(t => Hash(salt + t.Id)))
        {
            if (!Cast(w, t.Id, me, content, salt)) { Uncast(w, t); continue; }
            w.WorldFlags.Add(Prefix + t.Id);
            if (Deal(w, engine, t.Id, already) is { } first) { w.WorldCounters[BegunKey] = w.Turn; return first; }
            Uncast(w, t); w.WorldFlags.Remove(Prefix + t.Id);
        }
        return null;
    }

    private static FiredEvent? Deal(World w, EventEngine engine, string id, IReadOnlyCollection<string> already)
    {
        if (engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { Prefix + id }, already, new Rng.SplitMix64Rng((ulong)w.Turn)) is not { } step) return null;
        w.WorldCounters[DealtKey] = w.Turn;
        if (step.Def.Id == "the_long_noon") Flare(w);
        return step;
    }

    /// <summary>What the effect may do (docs/CONTENT_GUIDE.md); any other word is refused as the content is read.</summary>
    public static readonly IReadOnlySet<string> Acts = new HashSet<string>(StringComparer.Ordinal) { "end", "then", "calm", "reach", "shame", "heads", "feud", "mend", "seat", "exodus", "muster", "restore" };

    public static void End(World w, string id)
    {
        w.WorldFlags.Add(OverPrefix + id); w.WorldCounters[EndedKey] = w.Turn;
        foreach (var c in w.Characters.Values) c.Flags.RemoveWhere(f => f.StartsWith(CastPrefix, StringComparison.Ordinal));
    }

    // ---- who is in it, and what is behind it ----

    private static void Uncast(World w, Turn t)
    {
        foreach (var c in w.Characters.Values) c.Flags.RemoveWhere(f => f.StartsWith(CastPrefix, StringComparison.Ordinal));
        w.WorldFlags.ExceptWith(t.Truths);
        foreach (var made in w.Characters.Values.Where(c => c.Id.StartsWith(CastPrefix + t.Id, StringComparison.Ordinal)).Select(c => c.Id).ToList()) { w.Characters.Remove(made); w.Pools.Remove(made); }
    }
    public static Character? The(World w, string part) => w.Characters.Values.Where(c => c.Alive && c.Flags.Contains(CastPrefix + part)).OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
    private static void Is(Character c, string part) => c.Flags.Add(CastPrefix + part);
    private static int Regard(World w, Character of, Character to) => w.GetRelationship(of.Id, to.Id)?.Disposition ?? 0;

    /// <summary>The heads of the Reach's other houses, the ones who think worst of the player first.</summary>
    private static List<Character> Heads(World w, Character me) => w.Houses.Values
        .Where(h => h.Id != me.HouseId && !Nation.IsHouse(h.Id) && !World.Outsider(h.Id) && h.Bloc != RegionSystem.FreeholdsBloc && w.HoldingsOf(h.Id).Any())
        .Select(h => Economy.HeadOf(w, h)).OfType<Character>().Where(c => c.Alive && c.Age >= 18 && c.Id != me.Id && !StartPlot.InPlot(w, c))
        .OrderBy(c => Regard(w, c, me)).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    /// <summary>The grown ones of the player's house who might play a part: nobody with one in the start's plot or a thread of the household's.</summary>
    private static List<Character> Ours(World w, Character me) => w.LivingCharacters()
        .Where(c => c.HouseId == me.HouseId && c.Id != me.Id && c.Age is >= 17 and <= 70 && !StartPlot.InPlot(w, c) && !c.Flags.Any(f => f.StartsWith(FamilyThread.CastPrefix, StringComparison.Ordinal)))
        .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    /// <summary>Somebody new to the saga, who belongs to no house of it unless one is given.</summary>
    private static Character Make(World w, ContentDatabase content, string id, string part, string house, int age, string salt, string surname, string track, Dictionary<string, int> skills)
    {
        uint h = Hash(salt + id); string sex = h % 2 == 0 ? "female" : "male"; string culture = w.House(house)?.Culture ?? "reach";
        // no first name that a head of a house, or one of the player's own, goes by: the scenes call people by it
        var heard = w.LivingCharacters().Where(x => x.HouseId == w.Protagonist?.HouseId).Concat(w.Houses.Values.Select(y => Economy.HeadOf(w, y)).OfType<Character>()).Select(x => TextRenderer.First(x.Name)).ToHashSet(StringComparer.Ordinal);
        var dice = new Rng.SplitMix64Rng(h); string given = "Ansa";
        if (!content.Names.IsEmpty) { int tries = 0; do given = content.Names.PickFree(culture, sex, dice, w); while (heard.Contains(given) && ++tries < 40); }
        var c = new Character { Id = CastPrefix + id, Name = $"{given} {surname}", HouseId = house, Age = age + (int)(h / 7 % 7), Sex = sex, CareerTrack = track, CareerRank = 3, Skills = skills };
        w.Characters[c.Id] = c; w.Pools[c.Id] = ActionPools.ForNpc(); if (house.Length > 0) w.House(house)!.Members.Add(c.Id);
        Is(c, part); return c;
    }
    private static string SurnameOf(World w, string house) => (w.House(house)?.Name ?? "House Corrow").Replace("House ", "");

    private static bool Cast(World w, string id, Character me, ContentDatabase content, string salt)
    {
        var heads = Heads(w, me); uint roll = Hash(salt + ":truth:" + id) / 13;
        if (heads.Count < 2) return false;
        switch (id)
        {
            case "nobody":
            {
                if (w.HoldingsOf(me.HouseId).All(h => h.Population <= 0)) return false;
                Is(heads[0], "breaker");
                var mine = Ours(w, me).Where(c => w.MarriageOf(me.Id)?.Has(c.Id) != true && c.Age <= 45).OrderBy(c => Hash(salt + c.Id)).FirstOrDefault();
                int truth = (int)(roll % 3); if (truth == 0 && mine == null) truth = 2;
                w.WorldFlags.Add(All[0].Truths[truth]);
                if (truth == 0) Is(mine!, "nobody");
                else if (truth == 2) Make(w, content, "nobody_voice", "nobody", "", 44, salt, "Quill", "stewardship", new() { ["leadership"] = 5, ["administration"] = 3 });
                return true;
            }
            case "letters":
            {
                var two = Ours(w, me).Where(c => c.Age >= 18).OrderBy(c => Hash(salt + "who" + c.Id)).Take(2).ToList(); if (two.Count < 2) return false;
                Is(two[0], "first"); Is(two[1], "second"); Is(heads[0], "reader");
                if (roll % 3 == 2) { w.WorldFlags.Add("letters_forged"); return true; }
                w.WorldFlags.Add("letters_one"); Is(two[(int)(roll % 3)], "traitor"); return true;
            }
            case "seventh":
            {
                var signer = heads[^1]; var from = heads.Where(h => h.Id != signer.Id).OrderBy(h => Hash(salt + h.Id)).First();   // the one who thinks best of you: it is a friend's name that is on the order
                Is(signer, "signer"); w.WorldFlags.Add(All[2].Truths[roll % 3 == 0 && w.House(me.HouseId)?.Origin == "new" ? 1 : roll % 3]);   // a house new to the rolls had no head eighty years ago
                Make(w, content, "seventh_admiral", "admiral", from.HouseId, 47, salt, SurnameOf(w, from.HouseId), "military", new() { ["tactics"] = 7, ["leadership"] = 6, ["gunnery"] = 5 });
                return true;
            }
            case "table":
            {
                if (heads.Count < 3) return false;
                // the two who can least abide one another, and somebody neither of them has asked
                var pairs = from a in heads from b in heads where string.CompareOrdinal(a.Id, b.Id) < 0 orderby (w.AtWar(a.HouseId, b.HouseId) ? -200 : 0) + Regard(w, a, b) + Regard(w, b, a), a.Id, b.Id select (a, b);
                var (left, right) = pairs.First(); var third = heads.First(h => h.Id != left.Id && h.Id != right.Id);
                Is(left, "left"); Is(right, "right"); Is(third, "third"); int truth = (int)(roll % 3); w.WorldFlags.Add(All[3].Truths[truth]);
                Is(truth switch { 0 => left, 1 => right, _ => third }, "hand"); Is(truth == 0 ? right : left, "target"); return true;
            }
            case "sun":
            {
                var lords = heads.Where(h => WorldFor(w, h.HouseId) != null && w.HoldingsOf(h.HouseId).Count(x => x.IsPlanet) >= 2).ToList(); if (lords.Count == 0) return false;
                var lord = lords[(int)(Hash(salt + "lord") % (uint)lords.Count)]; Is(lord, "lord"); Is(heads.First(h => h.Id != lord.Id), "buyer");
                w.Facts["up_world"] = WorldFor(w, lord.HouseId)!.Name; w.WorldFlags.Add(All[4].Truths[roll % 3 == 0 ? 1 : 0]);
                Make(w, content, "sun_watcher", "watcher", "", 52, salt, "Marrable", "stewardship", new() { ["administration"] = 2, ["research"] = 6 }); return true;
            }
        }
        return false;
    }
    /// <summary>The world a sun may fail over: the smallest of a house's that has people on it, never its last.</summary>
    private static Holding? WorldFor(World w, string house) => w.HoldingsOf(house).Where(h => h.IsPlanet && h.Population >= 4 && !h.InRebellion && w.House(house)?.SeatHoldingId != h.Id).OrderBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
    private static Holding? Sunward(World w) => w.Facts.TryGetValue("up_world", out var name) ? w.Holdings.Values.Where(h => h.IsPlanet && h.Name == name).OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault() : null;

    // ---- the signs: a sentence of a scene that is there to be read, a different one for each truth ----

    public const string SignFact = "up_sign", WorldFact = "up_world", WhyFact = "up_why", SavedFact = "up_saved";
    /// <summary>How many got away from the world whose sun failed, in words.</summary>
    public static string Saved(World w) => w.Counter("sun_saved") switch { 0 => "", < 20 => "about one in seven", < 30 => "about a quarter", < 45 => "about four in ten", < 55 => "half", < 75 => "about two in three", _ => "nearly all" };
    public static string Sign(World w, string scene)
    {
        bool T(string f) => w.HasFlag(f); string N(string part) => The(w, part) is { } c ? c.Name.Split(' ')[0] : "someone";
        var traitor = The(w, "traitor"); string T1() => traitor!.Name.Split(' ')[0]; string Other() => N(traitor!.Flags.Contains(CastPrefix + "first") ? "second" : "first");
        return scene switch
        {
            "signed_nobody" => T("nobody_is_kin") ? "The paper is ruled in green, like the pages of your own steward's book." : T("nobody_is_paid") ? "It is very good paper. You would not have thought they sold it in the dock rings." : "It is written on the back of a wage slip, and the wage is a small one.",
            "nine_hours" => T("nobody_is_kin") ? "Your own house has been short of an ink bottle twice this month." : T("nobody_is_paid") ? $"For somebody who hates the notices, {N("breaker")} knows a great many of them by heart." : "One of the maids who brings the wine has dock paint under her nails.",
            "a_joke_comes_back" when traitor != null => T("letters_test") ? $"You had told {T1()} that it would be the ninth of the month, and told {Other()} the tenth. Half the Reach has turned out for the ninth."
                : T("letters_asked") ? $"When you asked them, {Other()} did not speak to you for a week. {T1()} was very helpful." : $"Since you changed the locks, {T1()} has twice been met outside the paper room, looking for a book.",
            "a_joke_comes_back" => T("letters_test") ? $"You had told {N("first")} that it would be the ninth of the month, and told {N("second")} the tenth. The note asks whether you have settled yet between the ninth and the tenth."
                : T("letters_asked") ? "When you asked them, neither would speak to you for a week. They would not speak to each other for two." : "Since you changed the locks nobody has been near the paper room. But the seal on one of your letters is a hair to the left of where you put it.",
            "the_names_on_the_wall" => T("seventh_false") ? "One of the widows has gone home early, and will not say why." : T("seventh_ours") ? "The order that sent them out is not in the archive. The last to sign for it was a clerk of your own house." : $"The order that sent them out is not in the archive. The last to sign for it was a clerk of {w.House(The(w, "signer")?.HouseId ?? "")?.Name ?? "another house"}.",
            "salt_and_candles" => T("table_left") ? $"It is a warm night, and not one of {N("left")}'s people has taken off a coat." : T("table_right") ? $"{N("right")} has brought a cook along, who has a scar through one eyebrow and has not once looked at the stove." : "There are nine musicians in the gallery. You engaged eight.",
            "land_at_half_price" => T("sun_true") ? "In the last report from the ferries, the pilots have taken to wearing dark glasses at breakfast." : "You have had the plates under a lamp yourself. Two of them, taken a year apart, have the same scratch.",
            _ => ""
        };
    }
    /// <summary>Why somebody of your own house wrote the letters, by who they are and what they think of you.</summary>
    public static string Why(World w)
    {
        if (The(w, "traitor") is not { } t || w.Protagonist is not { } me) return "";
        return Regard(w, t, me) < 10 ? "“You have sat across from me for years,” {he} says, “and you have never once asked me what I thought.”".Replace("{he}", t.Sex == "female" ? "she" : "he")
            : t.Purse < 3 ? "“I owed eleven hundred,” {he} says. “It seemed a lot, that spring. They were so nice about it.”".Replace("{he}", t.Sex == "female" ? "she" : "he")
            : "“They wrote to me first,” {he} says. “They only wanted to know if you were well. I was so pleased that somebody asked.”".Replace("{he}", t.Sex == "female" ? "she" : "he");
    }

    // ---- what it does to the world ----

    /// <summary>The year's turn while one is under way: the thing goes on whether or not the head has looked at it, and the news says so. Called once as the year ends.</summary>
    public static void Tick(World w)
    {
        if (Running(w) is not { } on || w.Protagonist is not { } me || w.Turn == 0) return;
        int year = w.Turn - w.Counter(BegunKey);
        switch (on.Id)
        {
            case "nobody":
                foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet && h.Population > 0 && !World.Outsider(h.OwnerId)))
                    h.Unrest = Math.Clamp(h.Unrest + (h.OwnerId == me.HouseId && w.HasFlag("nobody_freed") ? 1 : 3 + Math.Min(year, 3)), 0, h.OwnerId == me.HouseId ? 64 : 85);
                w.Tell("warn", year switch { 0 => "The notices signed Nobody have been seen on nineteen worlds. Unrest is rising everywhere the air is charged for.", 1 => "The cranes stopped again this year, and for longer. Unrest is rising across the Reach.", _ => "The dock rings are quiet, and nobody likes the sound of it. Unrest is rising across the Reach." }, "domain");
                break;
            case "sun" when Sunward(w) is { } s:
                s.Prosperity = Math.Max(10, s.Prosperity - 8); s.Unrest = Math.Min(80, s.Unrest + 6);
                w.Tell("warn", $"Land on {s.Name} is selling for less each month, and the people who can leave it have begun to.", "map", s.Id);
                break;
            // each of the two believes it was the other: the one who paid for it has the war they were paying for
            case "table" when w.HasFlag("table_third") && w.HasFlag(EventFlags.Fired("the_third_course")) && !w.HasFlag("table_blamed") && The(w, "left") is { } a && The(w, "right") is { } b:
                w.WorldFlags.Add("table_blamed"); new FleetSystem(FleetRules.Default).DeclareWar(w, a.HouseId, b.HouseId, a.Id); break;
            case "seventh" when year == 0:
                w.Tell("info", "The Seventh Fleet is the only thing anybody in the Reach has talked about this year.", "military");
                break;
        }
    }

    /// <summary>The day itself: how many are lost on the world whose sun fails, by what was done before it.</summary>
    private static void Flare(World w)
    {
        if (Sunward(w) is not { } h) return;
        int saved = 15 + (w.HasFlag("sun_ships") ? 45 : 0) + (w.HasFlag("sun_children") || w.HasFlag("sun_stayed") ? 25 : 0) + (w.HasFlag("sun_believed") ? 10 : 0);
        w.WorldCounters["sun_saved"] = saved; int gone = Math.Max(1, h.Population * 9 / 10);
        w.WorldCounters["sun_moved"] = gone * saved / 100; h.Population = Math.Max(1, h.Population - gone); h.Prosperity = 5; h.Unrest = 0; h.Rebellion = 0;
        MapMarks.Add(w, MapMarks.BrokeAway, h.SystemId, 30, h.OwnerId, h.OwnerId, $"The sun fails over {h.Name}");
        w.Log($"The sun over {h.Name} failed in an afternoon. Of those who had lived there, {saved} in a hundred were somewhere else.");
    }

    public static string Name(World w, string part) => The(w, part)?.Name ?? "";

    /// <summary>One act of a great turn on the world (JSON: { "type": "upheaval", "act": "calm", "n": -10 }).</summary>
    public static void Act(World w, FleetRules rules, string act, int n, Character? who, Character? with, string flag)
    {
        if (w.Protagonist is not { } me || w.House(me.HouseId) is not { } house) return;
        IEnumerable<Holding> Peopled(bool ours) => w.Holdings.Values.Where(h => h.Population > 0 && h.IsPlanet && !World.Outsider(h.OwnerId) && (h.OwnerId == me.HouseId) == ours).OrderBy(h => h.Id, StringComparer.Ordinal);
        switch (act)
        {
            case "end": End(w, flag); break;
            case "then": w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; break;   // the next scene comes at once, in this same year
            case "calm": foreach (var h in Peopled(true)) h.Unrest = Math.Clamp(h.Unrest + n, 0, 100); break;
            case "reach": foreach (var h in Peopled(false)) h.Unrest = Math.Clamp(h.Unrest + n, 0, 100); break;
            case "shame": if (who != null && w.House(who.HouseId) is { } hs) LegitimacyBook.Move(w, hs, -Math.Abs(n), LegitimacyBook.Land, "What was found out about it"); break;
            case "heads": foreach (var c in Heads(w, me)) RegardBook.Move(w, c.Id, me.Id, n, RegardBook.Report, "a great turn"); break;
            case "feud": if (who != null && with != null && who.HouseId != with.HouseId) new FleetSystem(rules).DeclareWar(w, who.HouseId, with.HouseId, who.Id); break;
            case "mend": if (who != null && with != null && w.AtWar(who.HouseId, with.HouseId)) new FleetSystem(rules).MakePeace(w, who.HouseId, with.HouseId); break;
            case "restore": if (Sunward(w) is { } back) { back.Prosperity = Math.Min(100, back.Prosperity + 30); back.Unrest = Math.Max(0, back.Unrest - 25); } break;
            case "seat":
                if (who != null && w.House(who.HouseId) is { } hh && hh.Id != me.HouseId) { var was = Economy.HeadOf(w, hh); hh.HeadId = who.Id; if (was != null && was.Id != who.Id) { InheritedRegard.Pass(w, was, who); w.Log($"{was.Name} stood aside, and {who.Name}, who had been born to it before any of them, led {hh.Name}."); } }
                break;
            case "exodus":
            {
                if (HomeFor(w, me.HouseId) is not { } to) break;
                int come = Math.Max(1, w.Counter("sun_moved") * n / 100); to.Population += come; to.Unrest = Math.Min(100, to.Unrest + 6); break;
            }
            case "muster":
            {
                if (HomeFor(w, me.HouseId) is not { } at || n <= 0) break;
                string id = "seventh_fleet"; if (w.Fleets.ContainsKey(id)) break;
                var f = new Fleet { Id = id, Name = "The Seventh Fleet", OwnerId = me.HouseId, SystemId = at.SystemId, Readiness = 70, Veterancy = 3, Ships = new Dictionary<string, int> { ["frigate"] = Math.Max(1, n - 1), ["cruiser"] = 1 } };
                f.Recount(); w.Fleets[id] = f; break;
            }
        }
    }
    /// <summary>The player's world that takes them in: the one with the most people.</summary>
    public static Holding? HomeFor(World w, string house) => w.HoldingsOf(house).Where(h => h.IsPlanet && h.SystemId.Length > 0).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>What an act will do, for the choice's chips: "" for one the player is not told of.</summary>
    public static string ChipWord(string act) => act switch { "exodus" => "settlers", "feud" => "war", "mend" => "peace", "seat" => "a new head", "shame" => "disgrace", _ => "" };
    public static (string Icon, int Delta, string Words, bool Good)? Says(World w, string act, int n, Character? who, Character? with)
    {
        string S(int v) => (v > 0 ? "+" : "−") + Math.Abs(v); string mine = w.Protagonist?.HouseId ?? "";
        return act switch
        {
            "calm" when n != 0 && w.HoldingsOf(mine).Any(h => h.IsPlanet && h.Population > 0) => ("crisis", n, $"Unrest on your worlds {S(n)}", n < 0),
            "reach" when n != 0 => ("crisis", n, $"Unrest across the Reach {S(n)}", n < 0),
            "shame" when who != null => ("legitimacy", 0, $"{w.House(who.HouseId)?.Name ?? who.Name} loses {Math.Abs(n)} legitimacy", true),
            "heads" when n != 0 => ("three-friends", n, $"Every head of a house {S(n)}", n > 0),
            "feud" when who != null && with != null && who.HouseId != with.HouseId && !w.AtWar(who.HouseId, with.HouseId) => ("war", 0, $"War between {w.House(who.HouseId)?.Name} and {w.House(with.HouseId)?.Name}", false),
            "mend" when who != null && with != null && w.AtWar(who.HouseId, with.HouseId) => ("shaking-hands", 0, $"Peace between {w.House(who.HouseId)?.Name} and {w.House(with.HouseId)?.Name}", true),
            "seat" when who != null => ("claim", 0, $"{who.Name} leads {w.House(who.HouseId)?.Name}", true),
            "exodus" when HomeFor(w, mine) is { } to => ("population", 0, $"The people of the ships settle on {to.Name}", true),
            "muster" when HomeFor(w, mine) != null => ("fleet", n, $"The Seventh Fleet, {Counted.Hulls(n)}, joins your house", true),
            _ => null
        };
    }
}
