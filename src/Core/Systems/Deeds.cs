using System.Runtime.CompilerServices;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>One thing that may be done about something that has stirred of itself (docs/STIRRINGS.md): what it does in words, what it costs, why it cannot be done, and the doing of it.</summary>
public sealed class Doing
{
    /// <summary>What it is called on a plate.</summary>
    public string Label = "";
    /// <summary>What it does, in the middle of a sentence; its chip; its icon; whether it is to the good.</summary>
    public string Words = "", Chip = "", Icon = "scroll-quill"; public bool Good = true;
    /// <summary>In words, for the Undo: "ask the admiral to stay".</summary>
    public string Said = "";
    public int Influence, Credits, Manpower;
    /// <summary>Why it cannot be done, or null; the cost is asked apart.</summary>
    public string? No;
    public Action Act = () => { };
}

/// <summary>
/// What stirs of itself (docs/STIRRINGS.md): a guest under the roof, the habits of those near the head, houses banded for an Act, trouble gathering round one name, a captain hired against the house, and the
/// towns of the far country. Each is a system of its own; what the head may do about any of them is a <see cref="Doing"/>, asked for here by what it is of and its name, so that a window and a report
/// offer the same thing at the same price. RNG-free.
/// </summary>
public static class Deeds
{
    public sealed record Engines(ContentDatabase Content, SenateSystem Senate, CaesarSystem Caesar, PolitySystem Polities, FleetSystem Fleets);
    private static readonly ConditionalWeakTable<World, Engines> ByWorld = new();
    public static void Use(World w, Engines e) => ByWorld.AddOrUpdate(w, e);
    public static Engines? Of(World w) => ByWorld.TryGetValue(w, out var e) ? e : null;

    public const string Guest = "guest", Company = "company", Band = "band", Murmur = "murmur", Hunter = "hunter", Town = "town", Council = "council", Estate = "estate", Picket = "picket", Berth = "berth", World = "world", Pass = "pass", Honour = "hall", Voice = "speaker", Vast = "vast";
    private static readonly Dictionary<string, (string[] Acts, Func<World, string, string, Doing?> Get)> All = new(StringComparer.Ordinal)
    {
        [Guest] = (GuestSystem.Acts, GuestSystem.Deed), [Company] = (CompanyHabits.Acts, CompanyHabits.Deed), [Band] = (BandSystem.Acts, BandSystem.Deed),
        [Murmur] = (MurmurSystem.Acts, MurmurSystem.Deed), [Hunter] = (HunterSystem.Acts, HunterSystem.Deed), [Town] = (TownSystem.Acts, TownSystem.Deed),
        [Council] = (CabinetSystem.Acts, CabinetSystem.Deed), [Estate] = (EstatePurses.Acts, EstatePurses.Deed), [Picket] = (PicketSystem.Acts, PicketSystem.Deed), [Berth] = (BerthSystem.Acts, BerthSystem.Deed),
        [World] = (WorldKinds.Acts, WorldKinds.Deed), [Pass] = (PassageSystem.Acts, PassageSystem.Deed), [Honour] = (HallSystem.Acts, HallSystem.Deed), [Voice] = (SpeakerSystem.Acts, SpeakerSystem.Deed), [Vast] = (VastSystem.Acts, VastSystem.Deed),
    };
    public static IEnumerable<(string Of, string[] Acts)> Every => All.Select(x => (x.Key, x.Value.Acts));
    public static bool Known(string of, string act) => All.TryGetValue(of, out var x) && x.Acts.Contains(act);
    /// <summary>The deed as it stands, or null where there is nothing for it to be done about.</summary>
    public static Doing? Get(World w, string of, string act, string target = "") => w.Protagonist is { Alive: true } && !w.InAcademy && All.TryGetValue(of, out var x) && x.Acts.Contains(act) ? x.Get(w, act, target) : null;
    public static string? Refusal(World w, string of, string act, string target = "")
    {
        if (Get(w, of, act, target) is not { } d) return "there is nothing to be done about it now";
        if (d.No != null) return d.No;
        var t = w.House(w.Protagonist!.HouseId)?.Treasury; if (t == null) return "no house";
        if (d.Influence > 0 && w.PoolsFor(w.ProtagonistId).Short(new Dictionary<string, int> { [Pool.Influence] = d.Influence }) is { } s) return s;
        if (d.Credits > 0 && d.Credits > t.Credits) return $"needs {Money.Credits(d.Credits)}, and the treasury holds {Money.Held(t)}";
        return d.Manpower > 0 && d.Manpower > t.Manpower ? $"needs {d.Manpower} manpower, and there is {t.Manpower}" : null;
    }
    public static bool Do(World w, string of, string act, string target = "")
    {
        if (Refusal(w, of, act, target) != null || Get(w, of, act, target) is not { } d) return false; var house = w.House(w.Protagonist!.HouseId)!;
        if (d.Influence > 0) w.PoolsFor(w.ProtagonistId).Spend(new Dictionary<string, int> { [Pool.Influence] = d.Influence });
        house.Treasury.Credits -= d.Credits; house.Treasury.Manpower -= d.Manpower; d.Act(); return true;
    }

    // ---- the year ----
    public static void Begin(World w)
    {
        if (w.InAcademy || w.Protagonist is not { Alive: true }) return;
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(MomentPrefix, StringComparison.Ordinal)).ToList()) if (w.Counter(ToldKey + f) > 0 || w.Turn - w.Counter("mark:" + f) >= Keeps) Lower(w, f);
        MurmurSystem.Tidy(w); GuestSystem.Tick(w); HunterSystem.Tick(w); TownSystem.Tick(w); PicketSystem.Tick(w); BerthSystem.BeginYear(w); WorldKinds.Tick(w); HallSystem.Tick(w); SpeakerSystem.Tick(w); VastSystem.Tick(w);
    }
    public static void End(World w)
    {
        if (w.InAcademy || w.Protagonist is not { Alive: true }) return;
        CompanyHabits.Tick(w); BandSystem.Tick(w); MurmurSystem.Tick(w); CabinetSystem.Tick(w); EstatePurses.Tick(w); BerthSystem.EndYear(w); PassageSystem.Tick(w);
    }

    // ---- the reports it brings ----
    /// <summary>The flags a report of it is drawn on all begin so; one is kept until it is told, or for <see cref="Keeps"/> years.</summary>
    public const string MomentPrefix = "stirs_"; private const string ToldKey = "told:"; public const int Keeps = 2;
    /// <summary>What cannot wait, in the order it presses: what may end in a war, and what is lost if nobody answers this year.</summary>
    private static readonly string[] Presses = { "stirs_berth", "stirs_murmur", "stirs_picket_warns", "stirs_band", "stirs_estate_against", "stirs_hunter", "stirs_pass_offer", "stirs_hall_war", "stirs_speaker_shut", "stirs_vast_halted", "stirs_world" };
    private static string KindOf(string flag) { int i = flag.IndexOfAny(new[] { '_', ':' }, MomentPrefix.Length); return i < 0 ? flag : flag[..i]; }
    /// <summary>The reports there are to tell, the first of them first: what cannot wait, and after that whichever kind of thing has been longest unheard of, so that no kind is crowded out by another.</summary>
    public static IEnumerable<string> Due(World w) => w.WorldFlags.Where(f => f.StartsWith(MomentPrefix, StringComparison.Ordinal) && w.Counter(ToldKey + f) == 0)
        .OrderBy(f => { int i = Array.FindIndex(Presses, o => f.StartsWith(o, StringComparison.Ordinal)); return i < 0 ? 99 : i; }).ThenBy(f => w.Counter("heard:" + KindOf(f))).ThenBy(f => w.Counter("mark:" + f)).ThenBy(f => f, StringComparer.Ordinal).ToList();
    public static void Told(World w, string flag) { w.WorldCounters[ToldKey + flag] = w.Turn; w.WorldCounters["heard:" + KindOf(flag)] = w.Turn; }
    public static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; w.WorldCounters.Remove(ToldKey + flag); }
    public static void Lower(World w, string flag) { w.WorldFlags.Remove(flag); w.WorldCounters.Remove("mark:" + flag); w.WorldCounters.Remove(ToldKey + flag); }
    public static void LowerAll(World w, string prefix) { foreach (var f in w.WorldFlags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList()) Lower(w, f); }

    // ---- what they share ----
    public static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } h ^= h >> 15; h *= 2246822519; h ^= h >> 13; return h; }
    /// <summary>What tells one saga from another of the same start.</summary>
    public static string Salt(World w) { if (!w.WorldCounters.TryGetValue("stir_salt", out int s)) w.WorldCounters["stir_salt"] = s = (int)((w.RngState ^ (w.RngState >> 31)) & 0x3fffffff); return s + ":"; }
    public static uint Roll(World w, string what) => Hash(Salt(w) + w.Turn + ":" + what);
    public static string First(Character? c) => c?.Name.Split(' ')[0] ?? "";
    /// <summary>Somebody new to the saga, of no house of it.</summary>
    /// <summary>On everybody made here: while they are of no house, only a report that asks for them by a flag of theirs may have them (Binder), so that the master of a hall is nobody's visiting cousin.</summary>
    public const string MadeChar = "stir_made";
    public static Character Make(World w, string id, string flag, int age, string track, int rank, Dictionary<string, int> skills, string[] nature, string surname = "")
    {
        uint h = Hash(Salt(w) + id); string sex = h % 2 == 0 ? "female" : "male", given = "Ansa", family = surname; var names = Of(w)?.Content.Names;
        if (names is { IsEmpty: false })
        {
            var dice = new Rng.SplitMix64Rng(h); var heard = w.LivingCharacters().Where(x => x.HouseId == w.Protagonist?.HouseId).Concat(w.Houses.Values.Select(y => Economy.HeadOf(w, y)).OfType<Character>()).Select(First).ToHashSet(StringComparer.Ordinal);
            int tries = 0; do given = names.PickFree("reach", sex, dice, w); while (heard.Contains(given) && ++tries < 40);
        }
        if (family.Length == 0) family = Surnames[h / 11 % (uint)Surnames.Length];
        var c = new Character { Id = id, Name = $"{given} {family}", Age = age + (int)(h / 7 % 7), Sex = sex, CareerTrack = track, CareerRank = rank, Skills = skills }; foreach (var n in nature) c.NatureTraits.Add(n);
        w.Characters[id] = c; w.Pools[id] = ActionPools.ForNpc(); c.Flags.Add(MadeChar); if (flag.Length > 0) c.Flags.Add(flag); return c;
    }
    private static readonly string[] Surnames = { "Hask", "Orrendale", "Vey", "Tamber", "Colquin", "Drace", "Marl", "Sevrin", "Ostry", "Pellow", "Garrane", "Ibbet", "Corvane", "Lusk", "Thane", "Wex", "Ardry", "Moss", "Keld", "Farrow", "Jessamy", "Rook" };
    /// <summary>Where one of the house is, when they are nowhere near it: keeping the far station, or with a company of honour. Whoever is away holds no post here, stands for nothing and sits at nobody's table; the
    /// refusals of the older posts all ask this. Null for anybody at home.</summary>
    public static string? Away(World w, Character? c, bool you = false)
    {
        if (c == null) return null; if (PicketSystem.Serves(w, c)) return $"{c.Name} is away, keeping {Counted.Mid(w.Picket!.Name)}";
        return w.Halls.FirstOrDefault(h => h.PupilId == c.Id) is { } hall ? $"{c.Name} is away with {Counted.Mid(HallSystem.OrderOf(hall.Id)!.Name)} until year {hall.PupilSince + HallSystem.Term}" : null;
    }
    /// <summary>Whether nothing holds somebody where they are: no fleet, no world, no seat of the council or the court, no office, no command by service or laid down for a triumph, and at home and at liberty. Who may be sent away is asked of these.</summary>
    public static bool Free(World w, Character c) => Away(w, c) == null && !ChargeSystem.Abroad(w, c) && !FleetSystem.Captive(c) && !c.Flags.Contains(DynastySystem.HiddenFlag) && TriumphSystem.HomeRefusal(w, c) == null && !TriumphSystem.StandingHome(w, c) && !w.Fleets.Values.Any(f => f.AdmiralId == c.Id || f.CaptainId == c.Id)
        && !w.Holdings.Values.Any(h => h.GovernorId == c.Id) && !w.Magistrates.Any(m => m.CharacterId == c.Id) && !w.Offices.Any(m => m.CharacterId == c.Id) && !w.Service.Any(s => s.CommanderId == c.Id)
        && (w.House(c.HouseId) is not { } h || !h.Duties.Any(d => d.HolderId == c.Id) && !h.Court.Any(r => r.KinId == c.Id));
    /// <summary>The seat has passed (<see cref="DynastySystem.HandOver"/>): what was the old head's own goes with them, and a new head who was far away comes home to be it.</summary>
    public static void NewHead(World w, Character heir)
    {
        CompanyHabits.Clear(w); HunterSystem.NoDuel(w); PicketSystem.Recall(w, heir); HallSystem.Recall(w, heir); if (w.Guest is { } g) g.BesideId = heir.Id;
    }
    public static House? Mine(World w) => w.Protagonist is { } p ? w.House(p.HouseId) : null;
    public static IEnumerable<House> Reach(World w) => w.Houses.Values.Where(h => w.OfTheReach(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is { Alive: true } && w.HoldingsOf(h.Id).Any()).OrderBy(h => h.Id, StringComparer.Ordinal);
    /// <summary>The house at the head of the Reach: the throne's, the senior consul's, or the capital's holder.</summary>
    public static House? Chair(World w)
    {
        if (w.IsImperium && ThroneSystem.Emperor(w) is { } t) return t; var offices = Of(w)?.Content.Offices;
        if (offices != null) foreach (var d in ElectionSystem.ConsulOffices(offices)) if (OfficeSystem.HolderHouse(w, d.Id) is { } id && w.House(id) is { } h && PolitySystem.InReach(w, h.Id)) return h;
        return RegionSystem.CapitalHolder(w);
    }
    public static bool InTheChair(World w) => Mine(w) is { } m && Chair(w)?.Id == m.Id;
    public static string List(IEnumerable<string> names) { var l = names.ToList(); return l.Count == 0 ? "nobody" : l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1]; }
    /// <summary>A fact of a report's, by its key (<see cref="Said"/>).</summary>
    public static readonly string[] Facts = GuestSystem.Facts.Concat(CompanyHabits.Facts).Concat(BandSystem.Facts).Concat(MurmurSystem.Facts).Concat(HunterSystem.Facts).Concat(TownSystem.Facts).Concat(CabinetSystem.Facts).Concat(EstatePurses.Facts).Concat(PicketSystem.Facts).Concat(BerthSystem.Facts).Concat(WorldKinds.Facts).Concat(PassageSystem.Facts).Concat(HallSystem.Facts).Concat(SpeakerSystem.Facts).Concat(VastSystem.Facts).ToArray();
    public static string Fact(World w, string key) => (key.Split('_')[0] switch { Guest => GuestSystem.Fact(w, key), "habit" => CompanyHabits.Fact(w, key), Band => BandSystem.Fact(w, key), Murmur => MurmurSystem.Fact(w, key), Hunter => HunterSystem.Fact(w, key), Town => TownSystem.Fact(w, key), Council => CabinetSystem.Fact(w, key), Estate => EstatePurses.Fact(w, key), Picket => PicketSystem.Fact(w, key), Berth => BerthSystem.Fact(w, key), World => WorldKinds.Fact(w, key), Pass => PassageSystem.Fact(w, key), Honour => HallSystem.Fact(w, key), Voice => SpeakerSystem.Fact(w, key), Vast => VastSystem.Fact(w, key), _ => "" }) ?? "";
}
