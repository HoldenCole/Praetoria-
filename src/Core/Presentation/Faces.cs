using System.Text.Json;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>The faces (docs/ART_DIRECTION.md, "Portraits"; src/Web/wwwroot/img/people/people.json, the pictures made by tools/art/heads).
/// A face is one identity painted at up to five ages; each is of one sex and one ancestry, and the faces of a sex and an ancestry are a pool.
/// A face may lack an age (none of those shipped does): that age is lent by another of its pool. Read only: who wears which face is <see cref="FaceCast"/>.</summary>
public sealed class FaceBook
{
    /// <summary>The ages a face is painted at, youngest first.</summary>
    public static readonly string[] Bands = { "child", "youth", "adult", "older", "elder" };

    /// <summary>One painted identity: its name (the stem of its pictures), its sex and ancestry, and the ages it is painted at.</summary>
    public sealed record Face(string Name, string Sex, string Ancestry, IReadOnlySet<string> Ages)
    {
        public bool Has(string band) => Ages.Contains(band);
        public string Url(string band) => $"img/people/{Name}_{band}.webp";
    }

    private readonly Dictionary<string, List<Face>> _pools = new(StringComparer.Ordinal);   // "male|northern" ...
    private readonly Dictionary<string, Face> _named = new(StringComparer.Ordinal);
    /// <summary>How many pictures there are.</summary>
    public int Count { get; private set; }
    public IEnumerable<Face> All => _named.Values;

    public static FaceBook Parse(string manifestJson)
    {
        var book = new FaceBook();
        using var doc = JsonDocument.Parse(manifestJson);
        if (!doc.RootElement.TryGetProperty("faces", out var faces) || faces.ValueKind != JsonValueKind.Object) return book;
        foreach (var f in faces.EnumerateObject().OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (f.Value.ValueKind != JsonValueKind.Object) continue;
            string sex = f.Value.TryGetProperty("sex", out var s) ? s.GetString() ?? "" : "", anc = f.Value.TryGetProperty("ancestry", out var a) ? a.GetString() ?? "" : "";
            var ages = f.Value.TryGetProperty("ages", out var ag) && ag.ValueKind == JsonValueKind.Array ? ag.EnumerateArray().Select(b => b.GetString() ?? "").Where(b => Bands.Contains(b)).ToHashSet() : new HashSet<string>();
            if (sex.Length == 0 || ages.Count == 0) continue;
            var face = new Face(f.Name, sex, anc, ages);
            string key = sex + "|" + anc; if (!book._pools.TryGetValue(key, out var pool)) book._pools[key] = pool = new();
            pool.Add(face); book._named[f.Name] = face; book.Count += ages.Count;
        }
        return book;
    }

    public Face? Named(string name) => _named.TryGetValue(name, out var f) ? f : null;

    /// <summary>The faces painted for a sex and an ancestry, in the order a chosen face is counted in (by name); empty when there are none.</summary>
    public IReadOnlyList<Face> Painted(string sex, string ancestry) =>
        ancestry.Length > 0 && _pools.TryGetValue(SexOf(sex) + "|" + ancestry, out var pool) ? pool : Array.Empty<Face>();

    /// <summary>The faces someone is painted from. An ancestry the book has none of, or none given, falls to the faces of that sex by the
    /// dice of the id, so nobody is left without a face.</summary>
    public IReadOnlyList<Face> Pool(string sex, string ancestry, string id)
    {
        var exact = Painted(sex, ancestry); if (exact.Count > 0) return exact;
        string s = SexOf(sex) + "|";
        var keys = _pools.Keys.Where(k => k.StartsWith(s, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        return keys.Count == 0 ? Array.Empty<Face>() : _pools[keys[(int)(FaceCast.Hash("any|" + id) % (uint)keys.Count)]];
    }

    private static string SexOf(string sex) => sex == "female" ? "female" : "male";
}

/// <summary>
/// Who wears which painted face (docs/ART_DIRECTION.md, "Portraits" and "Who wears which face"). A face is chosen by a person's sex and
/// ancestry (<see cref="Lineage"/>), and shown at the picture painted for their age: no painted face fits an infant, so an infant has the
/// drawn stand-in; a child never wears a grown face, nor a grown person a child's or a girl's. Three rules sit over the dice of the id:
/// <list type="bullet">
/// <item>Nobody alive but the player wears the player's face: not the protagonist's, not the new head's after the seat passes, not the
/// face chosen in the creator.</item>
/// <item>The people the player sees most (the family and those wed to it, the council and the court, those who stand against the head,
/// the heads of the other houses) are each given a face of their own, as far as their pool allows, and it is written down
/// (w.Cosmetics["face:" + id]), so it holds from year to year and only the picture changes as they age.</item>
/// <item>Anyone else who would have worn the player's face is given their next, and that is written down too, so it does not change back
/// when the seat passes.</item>
/// </list>
/// The web client calls <see cref="Settle"/> whenever the world has changed (GameClient.Settled).
/// </summary>
public static class FaceCast
{
    /// <summary>Where the face someone was given is kept: w.Cosmetics[Key + id] = the face's name.</summary>
    public const string Key = "face:";
    /// <summary>The ages that change the picture. Under <see cref="Infant"/> no painted face fits (the youngest is a child of about nine):
    /// the stand-in. A woman is shown grown from <see cref="WomanGrown"/>, a man from <see cref="ManGrown"/>: the young women were painted
    /// younger than the young men, so the pictures of a girl stop at seventeen.</summary>
    public const int Infant = 3, ChildUntil = 13, WomanGrown = 18, ManGrown = 20, OlderFrom = 46, ElderFrom = 62;
    /// <summary>The band of the pictures for an age, or null for an infant, whom no painted face fits.</summary>
    public static string? Band(int age, string sex) =>
        age < Infant ? null : age < ChildUntil ? "child" : age < (sex == "female" ? WomanGrown : ManGrown) ? "youth" : age < OlderFrom ? "adult" : age < ElderFrom ? "older" : "elder";
    /// <summary>An age in the middle of a band, of either sex: for showing a face as it will be.</summary>
    public static int AgeOf(string band) => band switch { "child" => 8, "youth" => 16, "adult" => 32, "older" => 54, _ => 74 };

    /// <summary>The face chosen in a look ("skin=-1,...,face=2"), or -1.</summary>
    public static int Chosen(string? look)
    {
        if (look != null) foreach (var part in look.Split(',')) if (part.StartsWith("face=", StringComparison.Ordinal) && int.TryParse(part[5..], out int f) && f >= 0) return f;
        return -1;
    }
    /// <summary>The face a picture shows, by its name: "img/people/fme1_adult.webp" is fme1. A name is returned as it is.</summary>
    public static string NameOf(string? picture)
    {
        if (string.IsNullOrEmpty(picture)) return "";
        string s = picture[(picture.LastIndexOf('/') + 1)..]; int dot = s.IndexOf('.'); if (dot >= 0) s = s[..dot];
        int cut = s.LastIndexOf('_'); return cut > 0 && FaceBook.Bands.Contains(s[(cut + 1)..]) ? s[..cut] : s;
    }

    /// <summary>A person's faces in the order the dice of their id give them: their own first, then the rest of the pool in turn.</summary>
    public static IEnumerable<FaceBook.Face> Prefs(string id, IReadOnlyList<FaceBook.Face> pool)
    {
        if (pool.Count == 0) yield break;
        int start = (int)(Hash(id) % (uint)pool.Count);
        for (int i = 0; i < pool.Count; i++) yield return pool[(start + i) % pool.Count];
    }

    /// <summary>The face written down for someone, if the book still holds it and it is of their sex. It is kept even if what their blood is
    /// read as has changed since (one who leaves to found a house of their own is read by the new house's ancestry): a face does not
    /// change because its wearer moved.</summary>
    public static FaceBook.Face? Kept(World? w, FaceBook book, string id, string sex) =>
        w != null && w.Cosmetics.TryGetValue(Key + id, out var name) && book.Named(name) is { } f && f.Sex == (sex == "female" ? "female" : "male") ? f : null;

    /// <summary>The face the player wears: their own, written down or chosen in the creator, else the dice of their id. Null without a
    /// protagonist or a face for them.</summary>
    public static FaceBook.Face? PlayerFace(World? w, AncestryCatalog? cat, FaceBook book)
    {
        if (w?.Protagonist is not { } p || p.Sex.Length == 0 || cat == null) return null;
        var pool = book.Pool(p.Sex, Lineage.Of(w, cat, p), p.Id); if (pool.Count == 0) return null;
        return Kept(w, book, p.Id, p.Sex) ?? ByChoice(pool, Chosen(w.Cosmetics.GetValueOrDefault("look:" + p.Id))) ?? Prefs(p.Id, pool).First();
    }
    private static FaceBook.Face? ByChoice(IReadOnlyList<FaceBook.Face> pool, int chosen) => chosen >= 0 && pool.Count > 0 ? pool[chosen % pool.Count] : null;

    /// <summary>The face someone wears: the one written down for them, else the one chosen, else the dice of their id; and, for anyone alive
    /// but the player, never the player's face (nor <paramref name="avoid"/>, a face by name or picture: the player's own while the creator
    /// is open and the world does not hold them yet). Null when the book has no face for their sex.</summary>
    public static FaceBook.Face? FaceOf(World? w, AncestryCatalog? cat, FaceBook book, string id, string sex, string ancestry, int chosen = -1, bool alive = true, string? avoid = null)
    {
        var pool = book.Pool(sex, ancestry, id); if (pool.Count == 0) return null;
        var own = Kept(w, book, id, sex) ?? ByChoice(pool, chosen);
        if (w != null && id.Length > 0 && id == w.ProtagonistId) return own ?? Prefs(id, pool).First();
        var mine = alive ? PlayerFace(w, cat, book) : null; string not = alive ? NameOf(avoid) : "";
        bool Free(FaceBook.Face f) => f != mine && f.Name != not;
        if (own != null && Free(own)) return own;
        foreach (var f in Prefs(id, pool)) if (Free(f)) return f;
        return own ?? Prefs(id, pool).First();   // a pool of one face: there is nothing else to wear
    }

    /// <summary>The picture of someone now, or null where none fits and the plate draws the stand-in: an infant; a child whose pool has no
    /// child painted. Their own face at the band of their age; where their face was not painted at it, another of the pool that was (never
    /// the player's), so a child is never shown grown nor a grown person as a child.</summary>
    public static string? Picture(World? w, AncestryCatalog? cat, FaceBook book, string id, string sex, int age, string ancestry, int chosen = -1, bool alive = true, string? avoid = null)
    {
        if (sex.Length == 0 || Band(age, sex) is not { } band) return null;
        var face = FaceOf(w, cat, book, id, sex, ancestry, chosen, alive, avoid); if (face == null) return null;
        if (face.Has(band)) return face.Url(band);
        bool me = w != null && id.Length > 0 && id == w.ProtagonistId;
        var mine = alive && !me ? PlayerFace(w, cat, book) : null; string not = alive ? NameOf(avoid) : "";
        foreach (var f in Prefs(id, book.Painted(face.Sex, face.Ancestry))) if (f.Has(band) && f != mine && f.Name != not) return f.Url(band);   // of the face's own pool
        return null;
    }

    // ---------------- the people the player sees most ----------------

    /// <summary>One of the circle: who they are, the pool they are painted from, and which of the circle's groups they are first met in
    /// (0 the player, 1 the family, 2 the council and the court, 3 those who stand against the head and the heads of the other houses).</summary>
    public sealed record Member(string Id, string Sex, string Ancestry, int Group, int Age);
    public const int Player = 0, Family = 1, Household = 2, Rivals = 3;

    /// <summary>The people the player sees most, nearest first: the player; the spouse, the house's own (children, parents, brothers and
    /// sisters, grandchildren, the rest) and those wed to them; the council and the court (its commons are not people of the world, so they
    /// come with their own sex and the dice's ancestry); the cohort while at the Academy, those who think ill or well of the head, the heads
    /// of houses at war or in feud with it, a rival for a suit, then the head of every other house of the Reach.</summary>
    public static IReadOnlyList<Member> Circle(World w, AncestryCatalog cat)
    {
        var list = new List<Member>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        if (w.Protagonist is not { } me) return list;
        void Add(Character? c, int group) { if (c is { Alive: true } && c.Sex.Length > 0 && seen.Add(c.Id)) list.Add(new Member(c.Id, c.Sex, Lineage.Of(w, cat, c), group, c.Age)); }
        // the living spouse of each, as DynastySystem.Spouse reads it, from one pass over the bonds rather than one a person
        var wed = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var r in w.Relationships)
            if (r.Bond == BondType.Marriage) foreach (var (a, b) in new[] { (r.FromId, r.ToId), (r.ToId, r.FromId) }) { if (!wed.TryGetValue(a, out var l)) wed[a] = l = new(); l.Add(b); }
        Character? Spouse(Character c) => wed.TryGetValue(c.Id, out var l) ? l.Select(w.Char).FirstOrDefault(x => x is { Alive: true }) : null;
        Add(me, Player);
        var house = w.House(me.HouseId);
        Add(Spouse(me), Family);
        var kin = w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Id != me.Id).OrderBy(c => Near(w, me, c)).ThenByDescending(c => c.Age).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        foreach (var k in kin) Add(k, Family);
        foreach (var id in new[] { me.FatherId, me.MotherId }) Add(w.Char(id), Family);
        foreach (var k in kin) Add(Spouse(k), Family);
        if (house != null)
        {
            foreach (var d in house.Duties.OrderBy(d => d.Role, StringComparer.Ordinal)) Add(w.Char(d.HolderId), Household);
            foreach (var k in kin) Add(w.Char(k.MentorId), Household);
            foreach (var r in house.Court.OrderBy(r => r.Role, StringComparer.Ordinal))
            {
                if (r.KinId.Length > 0) { Add(w.Char(r.KinId), Household); continue; }
                if (r.Sex.Length > 0 && seen.Add(r.Id)) list.Add(new Member(r.Id, r.Sex, "", Household, r.Age));
            }
        }
        var them = new List<string>();
        if (w.InAcademy) them.AddRange(w.Academy!.Cohort);   // at the Academy the cohort is who the cadet sees most
        if (me.Life != null) them.AddRange(me.Life.Enemies.OrderBy(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key).Concat(me.Life.Friends.OrderBy(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key)));
        foreach (var id in them) Add(w.Char(id), Rivals);
        var against = w.EnemiesOf(me.HouseId).Concat(w.Feuds.Where(f => f.WrongedId == me.HouseId).Select(f => f.OwingId)).Concat(w.Feuds.Where(f => f.OwingId == me.HouseId).Select(f => f.WrongedId)).Distinct().OrderBy(h => h, StringComparer.Ordinal);
        foreach (var h in against) if (w.House(h) is { } hh) Add(Economy.HeadOf(w, hh), Rivals);
        foreach (var f in w.Feuds.Where(f => f.OwingId == me.HouseId || f.WrongedId == me.HouseId)) Add(w.Char(f.BlamedId), Rivals);
        foreach (var cs in w.Courtships.Where(x => x.RivalId.Length > 0 && w.Char(x.SuitorId)?.HouseId == me.HouseId).OrderBy(x => x.Id, StringComparer.Ordinal)) Add(w.Char(cs.RivalId), Rivals);
        foreach (var h in w.Houses.Values.Where(h => h.Id != me.HouseId && w.OfTheReach(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal)) Add(Economy.HeadOf(w, h), Rivals);
        return list;
    }

    /// <summary>How near someone of the house stands to the head: the children first, then the parents, the brothers and sisters, the
    /// grandchildren, and the rest.</summary>
    private static int Near(World w, Character me, Character c)
    {
        static bool ChildOf(Character child, string parent) => parent.Length > 0 && (child.FatherId == parent || child.MotherId == parent);
        if (ChildOf(c, me.Id)) return 0;
        if (me.FatherId == c.Id || me.MotherId == c.Id) return 1;
        if ((c.FatherId.Length > 0 && (c.FatherId == me.FatherId || c.FatherId == me.MotherId)) || (c.MotherId.Length > 0 && (c.MotherId == me.MotherId || c.MotherId == me.FatherId))) return 2;
        if (new[] { c.FatherId, c.MotherId }.Any(p => p.Length > 0 && w.Char(p) is { } par && ChildOf(par, me.Id))) return 3;
        return 4;
    }

    /// <summary>Write down the faces of the circle and of anyone who would wear the player's. The player's own first. Then each of the circle
    /// who has none yet: at the saga's first settling, an infant, one of the commons sworn to the court, or one who wore the face that has
    /// become the player's is given the face of their pool that fewest of their own group wear, then the one the heir does not (unless they
    /// are family), then fewest of the circle, then by their own dice; anyone else who joins the circle has been seen already, and keeps the
    /// face they were seen with. Last, anyone else alive who would wear the player's face is given their next. A face once written is kept,
    /// so nothing changes from year to year but the picture of an age, and the seat passing changes only the faces of those who wore the
    /// new head's; the dead keep theirs. Returns how many entries it wrote.</summary>
    public static int Settle(World w, AncestryCatalog cat, FaceBook book)
    {
        if (w.Protagonist is not { } me || book.Count == 0) return 0;
        int wrote = 0;
        void Write(string id, FaceBook.Face f) { if (w.Cosmetics.TryGetValue(Key + id, out var had) && had == f.Name) return; w.Cosmetics[Key + id] = f.Name; wrote++; }
        var mine = PlayerFace(w, cat, book);
        if (mine != null) Write(me.Id, mine);
        var circle = Circle(w, cat);
        // the heir's face is the player's when the seat passes, and whoever else wears it then must change: so the household and the
        // rivals are given it last
        string heir = DynastySystem.FindHeir(w, me)?.Id ?? ""; FaceBook.Face? next = null;
        // who of the circle wears what, by group; those with none yet (or the player's) wait their turn, nearest first
        var worn = new Dictionary<string, int[]>(StringComparer.Ordinal); var waiting = new List<(Member m, IReadOnlyList<FaceBook.Face> pool, bool lost)>();
        void Wear(FaceBook.Face f, Member m) { if (!worn.TryGetValue(f.Name, out var n)) worn[f.Name] = n = new int[4]; n[m.Group]++; if (m.Id == heir) next = f; }
        foreach (var m in circle)
        {
            if (m.Group == Player) continue;
            var pool = book.Pool(m.Sex, m.Ancestry, m.Id); if (pool.Count == 0) continue;
            // a face of their own already: the one written down, or one chosen for them in the creator (a former head's)
            var own = Kept(w, book, m.Id, m.Sex) ?? ByChoice(pool, Chosen(w.Cosmetics.GetValueOrDefault("look:" + m.Id)));
            if (own != null && own != mine) { Write(m.Id, own); Wear(own, m); }
            else waiting.Add((m, pool, own != null));
        }
        // a face is chosen afresh only where nobody has seen one yet: the saga's first settling, an infant, one of the commons sworn to the
        // court (seen before only as a passing name in a list), or one who wore the face that is now the player's; anyone else who joins
        // the circle has been seen with the face the dice gave them, and keeps it
        bool first = !w.Cosmetics.ContainsKey(SettledKey);
        foreach (var (m, pool, lost) in waiting)
        {
            if (!first && !lost && m.Age >= Infant && w.Char(m.Id) != null && FaceOf(w, cat, book, m.Id, m.Sex, m.Ancestry) is { } seen && seen != mine) { Write(m.Id, seen); Wear(seen, m); continue; }
            var options = pool.Where(f => f != mine).ToList(); if (options.Count == 0) continue;
            string band = Band(m.Age, m.Sex) ?? "child";   // an infant is given a face for when they are a child
            if (options.Where(f => f.Has(band)).ToList() is { Count: > 0 } painted) options = painted;
            var order = Prefs(m.Id, pool).Select((f, i) => (f, i)).ToDictionary(x => x.f.Name, x => x.i, StringComparer.Ordinal);
            int Same(FaceBook.Face f) => worn.TryGetValue(f.Name, out var n) ? n[m.Group] : 0;
            int Any(FaceBook.Face f) => worn.TryGetValue(f.Name, out var n) ? n.Sum() : 0;
            var best = options.OrderBy(Same).ThenBy(f => m.Group != Family && f == next ? 1 : 0).ThenBy(Any).ThenBy(f => order[f.Name]).First();
            Write(m.Id, best); Wear(best, m);
        }
        // anyone else alive who would wear the player's face is given their next, and keeps it when the seat passes
        if (mine != null)
        {
            var inCircle = circle.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var c in w.Characters.Values)
            {
                if (!c.Alive || c.Id == me.Id || c.Sex != me.Sex || inCircle.Contains(c.Id)) continue;
                var kept = Kept(w, book, c.Id, c.Sex); if (kept != null && kept != mine) continue;
                string blood = Lineage.Of(w, cat, c); var pool = book.Pool(c.Sex, blood, c.Id);
                int chosen = Chosen(w.Cosmetics.GetValueOrDefault("look:" + c.Id));
                if ((kept ?? ByChoice(pool, chosen) ?? Prefs(c.Id, pool).FirstOrDefault()) != mine) continue;
                if (FaceOf(w, cat, book, c.Id, c.Sex, blood, chosen) is { } theirs && theirs != mine) Write(c.Id, theirs);
            }
        }
        if (first) { w.Cosmetics[SettledKey] = "1"; wrote++; }
        return wrote + Looks.Settle(w, cat, book);   // those who share a face wear their hair another way
    }
    /// <summary>Marks a saga whose faces have been settled once: after it, only infants, the commons sworn to the court and whoever wore the
    /// face that became the player's are given a face afresh.</summary>
    public const string SettledKey = "faces";

    /// <summary>The dice of a name (FNV-1a, mixed): the same everywhere, in every build.</summary>
    public static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } h ^= h >> 15; h *= 2246822519; h ^= h >> 13; return h; }
}
