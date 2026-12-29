using System.Text.RegularExpressions;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Tools;

/// <summary>What stirs of itself, played hard against the rest of the game (docs/STIRRINGS.md, "How it is checked"): every start, a player who does things at random, and after each step a list of things that must
/// never be so. Two posts for one person, a head of the house at a far station, a sentence with a hole in it. Prints each kind of fault once a game with the year; SOAK_YEARS, SOAK_STARTS, SOAK_SEEDS, SOAK_FROM. Fails (1) if there is any.</summary>
internal static class StirSoak
{
    private static readonly Regex Broken = new(@"\{|\}|  | ,| \.(?!\d)|\bof ,|\bto \.|\bnull\b|\bNaN\b|\(s\)|\bof of\b|\bthe the\b|\bThe the\b|\bthe The\b|^ |: \.|\(\)|“”", RegexOptions.Compiled);
    public static int Run(Options o)
    {
        int years = int.TryParse(Environment.GetEnvironmentVariable("SOAK_YEARS"), out int y) ? y : 35, seeds = int.TryParse(Environment.GetEnvironmentVariable("SOAK_SEEDS"), out int s) ? s : 2, from = int.TryParse(Environment.GetEnvironmentVariable("SOAK_FROM"), out int fr) ? fr : 40, faults = 0; var content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
        var did = new SortedDictionary<string, int>(StringComparer.Ordinal); var all = new SortedDictionary<string, (int n, string first)>(StringComparer.Ordinal);
        foreach (var start in (Environment.GetEnvironmentVariable("SOAK_STARTS") ?? "the_old_lion,the_new_man,the_imperial_court,the_middle_watch,the_circling_heir,the_fallen_house,the_risen_officer,the_institute").Split(','))
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), seed + (ulong)from); GalaxyGrowth.Grow(w, content, o.Size, o.Shape); var tc = new TurnController(w, content); var dice = new SplitMix64Rng(seed * 7919 + (ulong)start.Length); int log = 0, played = 0;
                void Fault(string kind, string what) { faults++; var was = all.GetValueOrDefault(kind); all[kind] = (was.n + 1, was.first ?? $"{start} {seed} year {w.Turn}: {what}"); }
                try
                {
                    for (int i = 0; i < years && w.Protagonist is { Alive: true }; i++, played++)
                    {
                        var opened = tc.BeginTurn().ToList(); Check(w, Fault, "opened"); foreach (var b in opened) { var open = tc.Offer(b).Where(x => x.Available).ToList(); if (open.Count > 0) tc.Resolve(b, open[dice.NextInt(0, open.Count)].Choice.Id); }
                        if (w.Protagonist is not { Alive: true }) { Console.WriteLine($"  year {w.Turn}: the head died of an answer. {string.Join(" | ", w.History.TakeLast(14).Select(x => x.Text).Where(x => x.Contains(w.Protagonist?.Name ?? "?")))} heir {(w.LivingCharacters().Any(c => c.HouseId == w.Protagonist?.HouseId) ? "yes" : "none")}"); if (w.LivingCharacters().All(c => c.HouseId != w.Protagonist?.HouseId)) { tc.EndTurn(); played++; break; } }   // the last of the line: the year still has to close
                        if (!w.InAcademy) Play(w, content, tc, dice, did, Fault);
                        Check(w, Fault, "played"); if (i == years / 2) Same(w, content, Fault);
                        tc.EndTurn(); for (; log < w.History.Count; log++) if (Broken.IsMatch(w.History[log].Text)) Fault("a line of the chronicle with a hole in it: " + Broken.Match(w.History[log].Text).Value, w.History[log].Text);
                        foreach (var n in w.News) if (Broken.IsMatch(n.Text)) Fault("news with a hole in it: " + Broken.Match(n.Text).Value, n.Text);
                    }
                }
                catch (Exception e) { Fault("it threw: " + e.GetType().Name, e.Message + " " + string.Join(" | ", (e.StackTrace ?? "").Split('\n').Take(4).Select(x => x.Trim()))); }
                Console.WriteLine($"{start} {seed}: {played} years, {w.Successions.Count} heads followed");
            }
        Console.WriteLine("done: " + string.Join(", ", did.Select(x => x.Key + " " + x.Value))); Console.WriteLine("never done: " + string.Join(", ", Deeds.Every.SelectMany(e => e.Acts.Select(a => e.Of + "." + a)).Where(k => !did.ContainsKey(k))));
        foreach (var (k, v) in all) Console.WriteLine($"FAULT x{v.n}: {k}\n      {v.first}"); Console.WriteLine(faults == 0 ? "NO FAULTS" : $"{faults} FAULTS of {all.Count} kinds"); return faults == 0 ? 0 : 1;
    }
    private static IEnumerable<string> Targets(World w, string of, string act)
    {
        yield return ""; switch (of)
        {
            case Deeds.Guest: if (act == "beside") foreach (var c in GuestSystem.Table(w)) yield return c.Id; break;
            case Deeds.Band: if (act == "found" && Deeds.Mine(w) is { } m) foreach (var x in BandSystem.Open(w, m).Take(3)) yield return x.Law.Id + ":" + x.Option.Id; if (act == "buy" && w.Banding != null) foreach (var id in w.Banding.Members) yield return id; break;
            case Deeds.Town: foreach (var t in w.Towns) yield return t.Id; break;
            case Deeds.Council: if (Deeds.Mine(w) is { } h) foreach (var p in CabinetSystem.Pairs(w, h)) yield return p.Key; break;
            case Deeds.Estate: foreach (var e in w.EstatePurses.Keys) yield return e; break;
            case Deeds.Picket: if (act == "send") foreach (var c in PicketSystem.CouldGo(w)) yield return c.Id; break;
            case Deeds.World: foreach (var t in w.WorldTroubles) yield return t.HoldingId; break;
            case Deeds.Pass: foreach (var n in PassageSystem.Skies(w)) yield return n.Id; break;
            case Deeds.Honour: foreach (var x in w.Halls) { yield return x.Id; if (act == "send") foreach (var c in HallSystem.CouldGo(w)) yield return x.Id + ":" + c.Id; } break;
        }
    }
    private static void Play(World w, ContentDatabase content, TurnController tc, IRng dice, SortedDictionary<string, int> did, Action<string, string> fault)
    {
        var me = w.Protagonist!; if (w.House(me.HouseId) is not { } house) return; int R(int n) => dice.NextInt(0, n);
        if (R(3) > 0) { house.Treasury.Credits = Math.Max(house.Treasury.Credits, 60); house.Treasury.Manpower = Math.Max(house.Treasury.Manpower, 20); w.PoolsFor(me.Id).Influence = Math.Max(w.PoolsFor(me.Id).Influence, 8); }
        var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); var kin = w.LivingCharacters().Where(c => c.HouseId == house.Id).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        // the old game: posts of every sort, handed about
        void Try(ICommand c) => tc.Executor.TryExecute(c, ctx);
        for (int i = 0; i < 3; i++)
        {
            var who = kin[R(kin.Count)]; var fleets = w.Fleets.Values.Where(f => f.OwnerId == house.Id).OrderBy(f => f.Id, StringComparer.Ordinal).ToList(); var worlds = w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
            if (fleets.Count > 0) Try(new AssignAdmiralCommand(me.Id, fleets[R(fleets.Count)].Id, who.Id)); who = kin[R(kin.Count)]; if (worlds.Count > 0) Try(new AppointGovernorCommand(me.Id, worlds[R(worlds.Count)].Id, who.Id));
            who = kin[R(kin.Count)]; string role = HouseholdSystem.Roles[R(HouseholdSystem.Roles.Length)]; if (HouseholdSystem.AssignRefusal(w, me, role, who) == null) HouseholdSystem.Assign(w, me, role, who, 5);
            if (fleets.Count > 0 && w.Galaxy is { } g) { var f = fleets[R(fleets.Count)]; var to = g.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).ElementAt(R(g.Systems.Count)); Try(new MoveFleetCommand(me.Id, f.Id, to, content.Fleets)); }
        }
        // what a careful player would come to and a random one does not: a guest made easy, a captain beaten, the lead of the Reach, a town that likes the house
        if (R(3) == 0 && w.Guest is { Leaves.Length: 0 } easy && GuestSystem.KindOf(w) is { } kind) { easy.Room = kind.Likes; easy.Dined = true; }
        if (R(4) == 0 && w.Hunter is { State: "hunting" or "quiet" }) HunterSystem.Beaten(w, "in a skirmish");
        if (R(4) == 0) foreach (var t in w.Towns) t.Regard = 60;
        if (!w.IsImperium && w.Turn % 6 == 3 && R(2) == 0 && ElectionSystem.ConsulOffices(content.Offices).FirstOrDefault() is { } chair && !OfficeSystem.Holds(w, house.Id, chair.Id) && PolitySystem.InReach(w, house.Id)) OfficeSystem.Grant(w, chair, house.Id, me);
        foreach (var h in w.Halls) if (R(5) == 0) h.Regard = Math.Max(h.Regard, 60); if (w.Vast is { State: "building" } vast && R(12) == 0) vast.Feeling = -45;
        // and the new: every deed there is, its words read and a few of them done
        var open = new List<(string of, string act, string t)>();
        foreach (var (of, acts) in Deeds.Every) foreach (var act in acts) foreach (var t in Targets(w, of, act).Distinct().ToList())
        {
            if (Deeds.Get(w, of, act, t) is not { } d) continue; foreach (var text in new[] { d.Label, d.Words, d.Chip, d.Said, d.No ?? "" }) if (Broken.IsMatch(text) || text.EndsWith(' ')) fault($"a plate with a hole in it: {of}.{act}", text);
            if (d.No is { Length: 0 }) fault($"refused with no reason: {of}.{act}", d.Label); if (d.Label.Length == 0 || d.Said.Length == 0) fault($"a deed with no name: {of}.{act}", d.Words); if (Deeds.Refusal(w, of, act, t) == null) open.Add((of, act, t));
        }
        foreach (var f in Deeds.Facts) if (Deeds.Fact(w, f) is { Length: > 0 } said && Broken.IsMatch(said)) fault("a fact with a hole in it: " + f, said);
        for (int i = 0; i < 5 && open.Count > 0; i++)
        {
            // each kind of thing as likely as another, however many towns there are
            var kinds = open.Select(x => (x.of, x.act)).Distinct().ToList(); var k = kinds[R(kinds.Count)]; var of = open.Where(x => (x.of, x.act) == k).ToList(); var (o, a, t) = of[R(of.Count)]; open.RemoveAll(x => (x.of, x.act) == k);
            if (Deeds.Refusal(w, o, a, t) != null) continue; if (Deeds.Do(w, o, a, t)) did[o + "." + a] = did.GetValueOrDefault(o + "." + a) + 1; else fault("offered, and could not be done: " + o + "." + a, t);
        }
    }
    private static void Check(World w, Action<string, string> fault, string when)
    {
        if (w.InAcademy || w.Protagonist is not { Alive: true } me || w.House(me.HouseId) is not { } house) return;
        // where they are, and what they are doing there
        var away = new List<(string id, string where)>(); if (w.Picket is { State: "standing", KeeperId.Length: > 0 } p) away.Add((p.KeeperId, "the picket")); foreach (var h in w.Halls.Where(h => h.PupilId.Length > 0)) away.Add((h.PupilId, "a hall")); if (w.Berth is { State: not "ashore" } b) away.Add((b.PersonId, "a berth"));
        foreach (var (id, where) in away)
        {
            var c = w.Char(id); if (c is not { Alive: true }) { if (when == "played") fault($"dead, and still at {where}", id); continue; }
            if (when == "opened" && w.Fleets.Values.FirstOrDefault(f => f.AdmiralId == id || f.CaptainId == id) is { } f1) fault($"at {where}, and commanding a fleet", $"{c.Name}, {f1.Name}"); if (when == "played" && where != "a berth" && w.Fleets.Values.Any(f => f.AdmiralId == id || f.CaptainId == id)) fault($"at {where}, and given a fleet", c.Name);
            if (where == "a berth") continue; if (id == me.Id) fault($"the head of the house is at {where}", $"{c.Name} ({when})"); if (c.HouseId == house.Id && house.Duties.Any(d => d.HolderId == id)) fault($"at {where}, and in the council", c.Name); if (w.Holdings.Values.Any(h => h.GovernorId == id)) fault($"at {where}, and governing a world", c.Name);
            if (w.Magistrates.Any(m => m.CharacterId == id) || w.Offices.Any(m => m.CharacterId == id)) fault($"at {where}, and holding an office of the Reach", c.Name); if (w.Service.Any(x => x.CommanderId == id)) fault($"at {where}, and commanding by service", c.Name);
            if (ChargeSystem.Abroad(w, c)) fault($"at {where}, and in exile", c.Name); if (FleetSystem.Captive(c)) fault($"at {where}, and a prisoner", c.Name);
        }
        if (away.GroupBy(x => x.id).Any(g => g.Count() > 1)) fault("in two places at once", string.Join(", ", away));
        if (w.Habit is { } habit) { if (habit.FromId == me.Id) fault("a habit caught from oneself", me.Name); if (me.NatureTraits.Contains(habit.Trait)) fault("a habit offered that is had already", habit.Trait); }
        if (w.Guest is { } gu) { if (w.Char(gu.BesideId) is not { Alive: true } by || by.HouseId != house.Id) fault("nobody of the house beside the guest", gu.BesideId + " " + when); if (w.Char(gu.PersonId)?.HouseId.Length > 0) fault("a guest who has joined a house", gu.PersonId); }
        if (w.Murmur is { } m1) { var chair = Deeds.Chair(w)?.Id; if (when == "opened" && chair != null && m1.Friends.Contains(chair)) fault("the chair is sworn against itself", $"{chair} ({when})"); if (w.Char(m1.PersonId) is { Alive: true } mp && mp.HouseId != m1.HouseId) fault("trouble gathered round somebody of another house", mp.Name); if (chair == m1.HouseId && when == "played") fault("it gathers round the house in the chair", chair); }
        if (w.Banding is { } bd) { if (bd.Members.Count == 0) fault("a sheet with no names", when); if (bd.Stage == "out" && bd.SeatsLeft > 0 && bd.Members.Count == 0) fault("empty seats with nobody gone", when); if (bd.Members.Distinct().Count() != bd.Members.Count) fault("a name on the sheet twice", ""); }
        if (w.Hunter is { } hu && w.Char(hu.PersonId) is { Alive: true } hc && hc.HouseId.Length > 0) fault("a hunter who has joined a house", hc.Name); if (w.WorldFlags.FirstOrDefault(f => f.StartsWith(DuelCalls.Agreed + HunterSystem.DuelKey, StringComparison.Ordinal)) is { } duel && w.Hunter == null) fault("a duel owed to a hunter who is gone", duel);
        if (w.Hunter == null && w.Counter("hunter_guard") > 0) fault("a guard kept against nobody", when);
        foreach (var t in w.Towns) { if (when == "opened" && w.PlanetOf(t.SystemId) != null) fault("a town and a settled world at one star", t.Name); if (t.People < 1 || t.PatronId.Length > 0 && w.House(t.PatronId) == null) fault("a town that is wrong", t.Name); if (t.SystemId == w.Picket?.SystemId) fault("a town on the station", t.Name); }
        if (when == "opened" && w.Speaker is { } sp && SpeakerSystem.Worlds(w, sp).Count == 0) fault("a speaker for no worlds", sp.RegionId); if (w.Speaker is { SeatWith.Length: > 0 } sw && (w.House(sw.SeatWith) == null || !PolitySystem.InReach(w, sw.SeatWith))) fault("a seat that votes with a house that is gone", sw.SeatWith);
        if (when == "opened" && w.Vast is { State: "building" } v) { if (w.PlanetHolder(v.SystemId) is not { } at || !w.OfTheReach(at)) fault("the great work goes on in another's sky", v.SystemId); if (w.House(v.HouseId) == null || !PolitySystem.InReach(w, v.HouseId)) fault("the great work is a gone house's", v.HouseId); }
        foreach (var t in w.WorldTroubles) if (WorldKinds.Trouble(w, t.HoldingId) is { } tr && w.Holding(tr.HoldingId)?.OwnerId != house.Id) fault("trouble on a world that is not ours", t.HoldingId);
        foreach (var c in w.LivingCharacters().Where(c => c.Flags.Contains(Deeds.MadeChar) && c.HouseId.Length == 0)) { if (w.MarriageOf(c.Id) != null) fault("somebody of no house is wed", c.Name); if (w.Magistrates.Any(m => m.CharacterId == c.Id)) fault("somebody of no house holds office", c.Name); if (w.Fleets.Values.Any(f => f.AdmiralId == c.Id)) fault("somebody of no house has a fleet", c.Name); }
        if (house.Treasury.Manpower < 0) fault("manpower below nothing", when); if (w.PoolsFor(me.Id).Influence < 0) fault("influence below nothing", when);
        foreach (var h in w.Holdings.Values) if (h.Unrest is < 0 or > 100 || h.Prosperity is < 0 or > 100) fault("a world past its bounds", h.Name); foreach (var h in w.Houses.Values) if (h.Legitimacy is < 0 or > 100) fault("legitimacy past its bounds", h.Name);
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith(Deeds.MomentPrefix, StringComparison.Ordinal))) if (w.Turn - w.Counter("mark:" + f) > Deeds.Keeps) fault("a report kept too long", f);
        foreach (var e in w.EstatePurses.Values) if (e.Money is < 0 or > EstatePurses.Holds) fault("a purse past its bounds", e.Money.ToString());
    }
    /// <summary>A game that is saved, closed and opened goes on as one that was not.</summary>
    private static void Same(World w, ContentDatabase content, Action<string, string> fault)
    {
        string now = SaveSystem.Serialize(w); World One() { var x = SaveSystem.Deserialize(now); var tc = new TurnController(x, content); tc.EndTurn(); tc.BeginTurn(); return x; }
        string a = SaveSystem.Serialize(One()), b = SaveSystem.Serialize(One()); if (a != b) fault("the same save went two ways", "");
    }
}
