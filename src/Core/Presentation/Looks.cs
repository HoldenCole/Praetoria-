using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What a person is put together from (docs/ART_DIRECTION.md, "People in parts"), in the words of the pictures: the client draws
/// it (js/people.js). Hair is "" for a child too young or a head with none; Grey is 0 for the colour they were born with, 1 for grey and 2
/// for white; Tone is a step of <see cref="Looks.Tones"/>, over the face as it was drawn.</summary>
public sealed record Appearance(string Face, string Sex, string Band, string Mood, int Tone, string Eyes, string Hair, string Hue, double Grey, int Brow, string Beard,
    string Dress, string Trim, int Rank, string Worn, string Ears, bool Scar, string Shape = "even");

/// <summary>What someone wears and does, for whom the world has no record yet (the creator): their service, their rung in it, whether they head a house.</summary>
public sealed record Station(string Career, int Rank, bool Head);

/// <summary>
/// How everybody looks. The face is <see cref="FaceCast"/>'s; this gives the rest: hair, its colour and its greying, eyes, skin, brows, a
/// beard, the set of the face, the clothes and what is worn with them. Everything follows from who the person is, by the dice of their
/// id, so nothing need be stored: a look the player chose (w.Cosmetics["look:" + id], a <see cref="Creation.FaceSpec"/>) goes over the
/// dice, and one thing is written down for those the player sees most, a way of wearing the hair that no other of them with the same
/// face has (<see cref="Settle"/>). Children have their colouring from their parents. Clothes are the house's colour, and their cut
/// and metal tell the service and the rank.
/// </summary>
public static class Looks
{
    /// <summary>One thing the creator offers: its key in the pictures, and its name.</summary>
    public sealed record Choice(string Key, string Name);
    private static Choice[] List(params string[] kv) => Enumerable.Range(0, kv.Length / 2).Select(i => new Choice(kv[2 * i], kv[2 * i + 1])).ToArray();

    // A look keeps the number of each choice, so these lists may grow at the end and never be put in another order.
    public static readonly Choice[] Tones = List("0", "Palest", "1", "Pale", "2", "As born", "3", "Sun-brown", "4", "Brown", "5", "Deep brown", "6", "Dark", "7", "Darkest");
    public static readonly Choice[] Hues = List("black", "Black", "dark", "Dark brown", "brown", "Brown", "chestnut", "Chestnut", "copper", "Copper", "fair", "Fair", "flaxen", "Flaxen", "steel", "Grey", "white", "White");
    public static readonly Choice[] Eyes = List("brown", "Brown", "dark", "Dark", "amber", "Amber", "hazel", "Hazel", "green", "Green", "blue", "Blue", "grey", "Grey", "pale", "Pale blue");
    public static readonly Choice[] Beards = List("", "None", "short", "Short", "stubble", "Stubble", "tash", "Moustache", "full", "Full", "long", "Long");
    public static readonly Choice[] Moods = List("calm", "Calm", "stern", "Stern", "warm", "Warm", "proud", "Proud");
    /// <summary>The shape of the head: the client draws the whole picture to it, hair, beard and collar with the face (js/people.js, SHAPES), so two who share
    /// a painted face are not the same person twice (the price trend, 2026-12-24: "Aurel and Bastien are twins").</summary>
    public static readonly Choice[] Shapes = List("even", "Even", "narrow", "Narrow", "broad", "Broad", "long", "Long", "round", "Round", "square", "Square");
    public static readonly Choice[] Brows = List("1", "Fine", "2", "Strong");
    public static readonly Choice[] Dresses = List("coat", "Quilted coat", "robe", "Open robe", "mantle", "Mantle", "cloak", "Cloak", "stole", "Banded gown");
    public static readonly Choice[] Ears = List("", "None", "studs", "Studs", "drops", "Drops", "hoops", "Hoops");
    private static readonly Choice[] Hers = List("swept", "Long and loose", "updo", "Pinned up", "bun", "Braided bun", "knot", "High knot", "rows", "Braided rows", "waves", "Long waves", "long", "Long, drawn back", "halfup", "Half up", "aside", "Swept aside",
        "curved", "Curved bob", "straight", "Straight", "fringe", "Straight fringe", "ends", "Curled ends", "tied", "Tied back", "loose", "Short and loose", "bob", "Soft bob", "side", "Side sweep", "curls", "Full curls", "crop", "Close curls", "shaved", "Shaved close", "bald", "None");
    private static readonly Choice[] His = List("waves", "Loose waves", "tousled", "Tousled", "up", "Brushed up", "rows", "Braided rows", "sweep", "Side sweep", "half", "Loose at the sides", "long", "Long, drawn back", "tied", "Tied back", "cropped", "Cropped", "short", "Short",
        "back", "Slicked back", "crop", "Close curls", "curls", "Full curls", "thin", "Thinning", "shaved", "Shaved close", "bald", "None");
    private static readonly Choice[] Girls = List("bob", "Soft bob", "long", "Long", "fringe", "Straight fringe", "tied", "Tied back", "rows", "Braided rows", "straight", "Straight", "crop", "Close curls");
    private static readonly Choice[] Boys = List("short", "Short", "cropped", "Cropped", "waves", "Loose waves", "tousled", "Tousled", "crop", "Close curls");
    /// <summary>The ways of wearing the hair, of a woman or a man grown.</summary>
    public static IReadOnlyList<Choice> Hair(string sex) => sex == "female" ? Hers : His;

    // ---- what the dice give ----
    private sealed record Blood(string[] Hues, string[] Eyes, string Hair);   // Hair: "tight", "straight" or "any"
    private static readonly Dictionary<string, Blood> Bloods = new(StringComparer.Ordinal)
    {
        ["mediterranean"] = new(new[] { "black", "dark", "dark", "brown", "chestnut" }, new[] { "brown", "brown", "dark", "hazel", "green" }, "any"),
        ["northern"] = new(new[] { "fair", "fair", "flaxen", "copper", "chestnut", "brown" }, new[] { "blue", "blue", "grey", "green", "pale" }, "any"),
        ["levantine"] = new(new[] { "black", "dark", "dark" }, new[] { "brown", "dark", "amber", "hazel" }, "any"),
        ["african"] = new(new[] { "black" }, new[] { "dark", "brown" }, "tight"),
        ["east_asian"] = new(new[] { "black", "black", "dark" }, new[] { "dark", "brown" }, "straight"),
        ["south_asian"] = new(new[] { "black", "black", "dark" }, new[] { "dark", "brown", "amber" }, "any"),
        ["steppe"] = new(new[] { "black", "dark", "brown" }, new[] { "brown", "hazel", "grey" }, "straight"),
    };
    private static readonly Blood Plain = new(new[] { "dark" }, new[] { "brown" }, "any");
    private static Blood Of(string ancestry) => Bloods.GetValueOrDefault(ancestry, Plain);
    private static uint Roll(string what, string id) => FaceCast.Hash(what + "|" + id);
    private static T Pick<T>(string what, string id, IReadOnlyList<T> from) => from[(int)(Roll(what, id) % (uint)from.Count)];

    private static readonly string[] TightHers = { "curls", "curls", "crop", "rows", "rows", "knot", "knot", "updo", "bun" }, StraightHers = { "swept", "updo", "bun", "long", "halfup", "aside", "curved", "straight", "fringe", "tied", "bob", "side" },
        AnyHers = { "swept", "updo", "bun", "waves", "long", "halfup", "aside", "curved", "straight", "fringe", "ends", "tied", "loose", "bob", "side" }, OldHers = { "updo", "bun", "tied", "bob", "curved", "straight", "aside" }, OldTightHers = { "crop", "updo", "bun", "rows", "curls" };
    private static readonly string[] TightHis = { "crop", "crop", "curls", "rows", "shaved" }, StraightHis = { "short", "cropped", "back", "sweep", "up", "tied", "tousled", "waves", "long" }, AnyHis = { "waves", "waves", "tousled", "up", "sweep", "half", "tied", "cropped", "short", "short", "back" },
        OldHis = { "cropped", "short", "back", "sweep", "thin", "thin", "shaved" }, OldTightHis = { "crop", "crop", "thin", "shaved" };
    private static readonly string[] TightGirls = { "crop", "rows", "rows", "tied" }, AnyGirls = { "bob", "long", "fringe", "tied", "straight" }, TightBoys = { "crop" }, AnyBoys = { "short", "cropped", "waves", "tousled" };
    /// <summary>The ways of wearing the hair the dice choose among, for someone of a sex, a people and an age.</summary>
    public static IReadOnlyList<string> Ways(string sex, string ancestry, int age)
    {
        bool her = sex == "female"; string h = Of(ancestry).Hair;
        if (age < FaceCast.ChildUntil) return h == "tight" ? her ? TightGirls : TightBoys : her ? AnyGirls : AnyBoys;
        if (age >= (her ? 60 : 55)) return h == "tight" ? her ? OldTightHers : OldTightHis : her ? OldHers : OldHis;
        return (h, her) switch { ("tight", true) => TightHers, ("tight", false) => TightHis, ("straight", true) => StraightHers, ("straight", false) => StraightHis, (_, true) => AnyHers, _ => AnyHis };
    }
    /// <summary>The hair of someone who has not chosen it: the way written down for them, else the way they wore it when young while it suits their
    /// years, else one that does.</summary>
    private static string HairBy(World? w, string id, string sex, string ancestry, int age)
    {
        var ways = Ways(sex, ancestry, age);
        if (age >= FaceCast.ChildUntil && w != null && w.Cosmetics.TryGetValue(HairKey + id, out var kept) && ways.Contains(kept)) return kept;
        if (age < FaceCast.ChildUntil) return Pick("girlhood", id, ways);
        string young = Pick("hair", id, Ways(sex, ancestry, 30)); return ways.Contains(young) ? young : Pick("old hair", id, ways);
    }
    /// <summary>How far the hair has gone grey: 0 not at all, 1 grey, 2 white. It starts between forty and fifty-three.</summary>
    public static double GreyAt(string id, int age) { int from = 40 + (int)(Roll("grey", id) % 14); double g = (age - from) / 20.0; return Math.Round(Math.Clamp(g, 0, 2) * 10) / 10; }
    private static string BeardBy(string id, string ancestry, int age)
    {
        if (age < FaceCast.ManGrown) return "";
        uint r = Roll("beard", id) % 20; bool light = Of(ancestry).Hair == "straight";
        // a beard comes in by stages: nobody goes to bed clean-shaven and gets up on their birthday with a full one (the price trend, 2026-12-24)
        bool will = light ? r >= 16 : r >= 8;
        if (age < 27) return age < 21 ? "" : age < 25 ? (will || r < 3 ? "stubble" : "") : !will ? "" : light && r < 18 || !light && r < 11 ? "stubble" : !light && r is 15 or 16 ? "tash" : "short";
        if (light) return r < 13 ? "" : r < 16 ? "tash" : r < 18 ? "stubble" : age >= 50 ? "long" : "short";
        return r < 8 ? "" : r < 11 ? "stubble" : r < 15 ? "short" : r < 17 ? "tash" : age >= 55 && r == 19 ? "long" : "full";
    }

    // ---- a look that was chosen ----
    /// <summary>The numbers of a look, "skin=2,hair=-1,...": what was chosen (0 and over), or -1 for what is left to the dice.</summary>
    private static int Chosen(string? look, string what)
    {
        if (look != null) foreach (var part in look.Split(',')) { int eq = part.IndexOf('='); if (eq > 0 && part.AsSpan(0, eq).SequenceEqual(what) && int.TryParse(part.AsSpan(eq + 1), out int v)) return v; }
        return -1;
    }
    private static string? From(IReadOnlyList<Choice> list, int at) => at >= 0 && at < list.Count ? list[at].Key : null;

    /// <summary>How many steps of skin a people's faces were drawn darker than the lightest: a step on one face is not the same skin as that step on
    /// another.</summary>
    private static int Drawn(string ancestry) => ancestry switch { "african" => 4, "south_asian" => 2, "steppe" => 1, _ => 0 };
    /// <summary>The step of a child of two parents: where their faces were drawn as dark as each other, the parent's they take after; else between
    /// the two, a shade to one side or the other by their own dice ("one fully dark, one paper-pale, no blend": the price trend, 2026-12-24).</summary>
    private static int Between(string id, string own, (int tone, string people) a, (int tone, string people) b)
    {
        int da = Drawn(a.people) + a.tone, db = Drawn(b.people) + b.tone; if (Drawn(a.people) == Drawn(b.people)) return a.tone;
        int mid = da + db, lean = (int)(Roll("between", id) % 3) - 1;   // twice the middle, and a half step to either side
        return Math.Clamp((mid + lean + (mid + lean >= 0 ? 1 : 0)) / 2 - Drawn(own), 0, Tones.Length - 1);
    }

    /// <summary>Skin, eyes and hair colour: what was chosen; else, for the child of someone on record, the parent's they take after, though one
    /// in four has the eyes or the hair of the other; else by their people and their own dice.</summary>
    private static (int tone, string eyes, string hue) Colouring(World? w, AncestryCatalog? cat, string id, string ancestry, string? look, int depth = 0, (string id, string ancestry, string? look)? after = null)
    {
        int tone = Chosen(look, "skin"); string? eyes = From(Eyes, Chosen(look, "eyes")), hue = From(Hues, Chosen(look, "hair"));
        if (tone >= Tones.Length) tone = -1;
        if (tone >= 0 && eyes != null && hue != null) return (tone, eyes, hue);
        var c = depth < 6 && w != null ? w.Char(id) : null;
        if (c != null && cat != null)
        {
            Character? father = c.FatherId.Length > 0 ? w!.Char(c.FatherId) : null, mother = c.MotherId.Length > 0 ? w!.Char(c.MotherId) : null;
            var first = father != null && mother != null ? (Lineage.TakesAfterFather(id) ? father : mother) : father ?? mother; var other = first == father ? mother : father;
            if (first != null)
            {
                (int tone, string eyes, string hue) By(Character p) => Colouring(w, cat, p.Id, Lineage.Of(w!, cat, p), w!.Cosmetics.GetValueOrDefault("look:" + p.Id), depth + 1);
                var a = By(first); var b = other != null ? By(other) : a;
                return (tone >= 0 ? tone : other == null ? a.tone : Between(id, ancestry, (a.tone, Lineage.Of(w!, cat, first)), (b.tone, Lineage.Of(w!, cat, other))), eyes ?? (Roll("whose eyes", id) % 4 == 0 ? b.eyes : a.eyes), hue ?? (Roll("whose hair", id) % 4 == 0 ? b.hue : a.hue));
            }
        }
        if (after is { } parent)
        {
            var a = Colouring(null, null, parent.id, parent.ancestry, parent.look); var own = Of(ancestry);
            return (tone >= 0 ? tone : a.tone, eyes ?? (Roll("whose eyes", id) % 4 == 0 ? Pick("eyes", id, own.Eyes) : a.eyes), hue ?? (Roll("whose hair", id) % 4 == 0 ? Pick("hue", id, own.Hues) : a.hue));
        }
        var blood = Of(ancestry);
        return (tone >= 0 ? tone : Pick("skin", id, new[] { 1, 2, 2, 2, 3 }), eyes ?? Pick("eyes", id, blood.Eyes), hue ?? Pick("hue", id, blood.Hues));
    }

    /// <summary>The set of the face: the one chosen for the player's own, else their nature by the dice; and toward the player, how they think of
    /// them comes first: warm where they are fond, stern where they hate.</summary>
    private static string MoodBy(string id, string? look, int age, int regard)
    {
        string own = From(Moods, Chosen(look, "mood")) ?? Pick("mood", id, new[] { "calm", "calm", "calm", "proud", "proud", "stern", "warm", "warm" });
        if (regard >= 2) own = "warm"; else if (regard <= -2) own = "stern"; else if (regard == 1 && own == "stern") own = "calm"; else if (regard == -1 && (own is "warm" or "calm")) own = "proud";
        return age < FaceCast.ChildUntil && own != "warm" ? "calm" : own;
    }

    // ---- clothes ----
    private static readonly string[] Metals = { "bronze", "silver", "ivory", "iron" }, Idle = { "coat", "stole", "stole", "cloak", "mantle" }, Small = { "coat", "coat", "stole", "mantle" };
    /// <summary>What someone wears: the Navy its uniform, and armour from an Admiral up; the Courts a robe; the Administration a coat, and a mantle
    /// from a Minister up; the head of a house a cloak and the chain of the house; a khan's people furs; anyone else what they like. The studs
    /// at the collar and the metal of the trim are the rank's in a service, and the house's own metal out of one.</summary>
    private static (string dress, string trim, int studs) Clothes(string id, string sex, string ancestry, int age, string house, BustDress d, string? look)
    {
        string own = Pick("metal", house, Metals), rank = d.Rank switch { <= 1 => "iron", 2 => "bronze", 3 or 4 => "silver", _ => "gold" };
        if (age < FaceCast.ChildUntil) return (Pick("clothes", id, Small), own, 0);
        if (d.Foreign) return ancestry == "steppe" ? ("furs", "bronze", 0) : (Pick("clothes", id, new[] { "cloak", "mantle", "robe" }), own, 0);
        if (d.Career == "military") return d.Rank >= 5 ? ("armour", d.Rank >= 6 ? "gold" : "silver", 0) : ("uniform", rank, Math.Clamp(d.Rank, 0, 5));
        string? liked = From(Dresses, Chosen(look, "dress"));
        if (liked != null) return (liked, d.Head ? "silver" : d.Career is "law" or "stewardship" ? rank : own, liked == "coat" && d.Career == "stewardship" ? Math.Clamp(d.Rank, 0, 5) : 0);
        if (d.Head) return ("head", "silver", 0);
        if (d.Career == "law") return ("robe", rank, 0);
        if (d.Career == "stewardship") return d.Rank >= 3 ? ("mantle", rank == "gold" ? "gold" : "silver", 0) : ("coat", rank, Math.Clamp(d.Rank, 0, 5));
        return (Pick("clothes", id, Idle), own, 0);
    }

    /// <summary>A child of under three: swaddled in undyed wool, one picture for each sex of each people. They are given a face of their own at three.</summary>
    private static Appearance Babe(string id, string sex, string ancestry)
    {
        string people = Bloods.ContainsKey(ancestry) ? ancestry : Pick("babe", id, Bloods.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList());
        return new Appearance($"babe_{(sex == "female" ? "female" : "male")}_{people[..2]}", sex == "female" ? "female" : "male", "infant", "calm", 2, "", "", "", 0, 1, "", "", "", 0, "", "", false);
    }

    /// <summary>How someone looks, or null where no face fits them (a sex not recorded): the plate draws the stand-in.</summary>
    /// <param name="look">The look chosen for them; null reads the world's record.</param>
    /// <param name="station">For someone the world does not hold: what they do.</param>
    /// <param name="after">For someone the world does not hold: a parent they have their colouring from.</param>
    public static Appearance? Of(World? w, AncestryCatalog? cat, FaceBook book, string id, string sex, int age, string ancestry, string? look = null, bool alive = true, string? avoid = null, Station? station = null,
        (string id, string ancestry, string? look)? after = null)
    {
        look ??= w?.Cosmetics.GetValueOrDefault("look:" + id);
        if (age < FaceCast.Infant && sex.Length > 0) return Babe(id, sex, ancestry);
        if (FaceCast.Picture(w, cat, book, id, sex, age, ancestry, FaceCast.Chosen(look), alive, avoid) is not { } picture || FaceCast.Band(age, sex) is not { } band) return null;
        var c = w?.Char(id); var d = (w != null ? ProfileProjection.Dress(w, id) : null) ?? new BustDress(station?.Career ?? "none", station?.Rank ?? 0, 0, station?.Head ?? false, false, false, false);
        bool her = sex == "female", child = band == "child", me = w != null && id == w.ProtagonistId; int ownHair = Chosen(look, "style"), beard = Chosen(look, "beard"), brow = Chosen(look, "brow"), ears = Chosen(look, "ears");
        var (tone, eyes, hue) = Colouring(w, cat, id, ancestry, look, 0, after);
        var (dress, trim, studs) = Clothes(id, sex, ancestry, age, c?.HouseId ?? id, d, look);
        string hair = !child && From(Hair(sex), ownHair) is { } chosen ? chosen : HairBy(w, id, sex, ancestry, age);
        return new Appearance(FaceCast.NameOf(picture), her ? "female" : "male", band, MoodBy(id, look, age, me ? 0 : d.Mood), tone, eyes, hair, hue, hue is "steel" or "white" ? 0 : GreyAt(id, age),
            brow is 0 or 1 ? brow + 1 : 1 + (int)(Roll("brow", id) % 2), her || age < FaceCast.ManGrown ? "" : From(Beards, beard) ?? BeardBy(id, ancestry, age),
            dress, trim, studs, d.Laurel ? "laurel" : c != null && ImperialCourt.IsMonarch(w!, c) ? "circlet" : "", !her || child ? "" : From(Ears, ears) ?? (age < FaceCast.WomanGrown ? "" : Pick("ears", id, new[] { "", "", "", "studs", "studs", "drops", "hoops" })),
            !child && (d.Scar || Chosen(look, "scar") == 1), From(Shapes, Chosen(look, "shape")) ?? ShapeBy(w, id));
    }

    /// <summary>Where a head's shape is written down: w.Cosmetics[ShapeKey + id].</summary>
    public const string ShapeKey = "shape:";
    private static string ShapeBy(World? w, string id) => w?.Cosmetics.GetValueOrDefault(ShapeKey + id) is { } kept && Shapes.Any(s => s.Key == kept) ? kept : Pick("shape", id, Shapes.Select(s => s.Key).ToList());

    /// <summary>Where a way of wearing the hair is written down: w.Cosmetics[HairKey + id].</summary>
    public const string HairKey = "hair:";
    /// <summary>So that no two of the people the player sees most are the same person twice: of those who share a face (a house of one people has few),
    /// each after the first is given a head of another shape and a way of wearing the hair the others with that face do not have, as far as the ways go, and it is
    /// written down. A way once written is kept. Returns how many it wrote.</summary>
    public static int Settle(World w, AncestryCatalog cat, FaceBook book)
    {
        int wrote = 0; var worn = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal); var shaped = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var m in FaceCast.Circle(w, cat))
        {
            if (m.Age < FaceCast.ChildUntil) continue;
            string? look = w.Cosmetics.GetValueOrDefault("look:" + m.Id);
            if (FaceCast.FaceOf(w, cat, book, m.Id, m.Sex, m.Ancestry, FaceCast.Chosen(look)) is not { } face) continue;
            string blood = m.Ancestry.Length > 0 ? m.Ancestry : face.Ancestry, now = From(Hair(m.Sex), Chosen(look, "style")) ?? HairBy(w, m.Id, m.Sex, m.Ancestry, m.Age);
            // and a head of another shape, as far as the shapes go
            if (!shaped.TryGetValue(face.Name, out var shapes)) shaped[face.Name] = shapes = new(StringComparer.Ordinal);
            if (!shapes.Add(From(Shapes, Chosen(look, "shape")) ?? ShapeBy(w, m.Id)) && Chosen(look, "shape") < 0 && !w.Cosmetics.ContainsKey(ShapeKey + m.Id)
                && Shapes.Select(s => s.Key).Where(s => !shapes.Contains(s)).ToList() is { Count: > 0 } others)
            { string other = Pick("another shape", m.Id, others); shapes.Add(other); w.Cosmetics[ShapeKey + m.Id] = other; wrote++; }
            if (!worn.TryGetValue(face.Name, out var had)) worn[face.Name] = had = new(StringComparer.Ordinal);
            if (had.Add(now) || Chosen(look, "style") >= 0 || w.Cosmetics.ContainsKey(HairKey + m.Id)) continue;
            var free = Ways(m.Sex, m.Ancestry, m.Age).Distinct().Where(x => !had.Contains(x)).ToList(); if (free.Count == 0) continue;
            string next = Pick("another way", m.Id, free); had.Add(next); w.Cosmetics[HairKey + m.Id] = next; wrote++;
        }
        return wrote;
    }
}
