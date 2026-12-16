using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The closest true tie between two people, in words (the persona loop, round 3, the reader of science fiction: "The game knows my story
/// and does not tell it. My wife stood for quaestor against me and lost by one vote; my mother-in-law's house came before my bench; my
/// nemesis's house came before my bench; my wife's uncle heard my suit as praetor; my Academy year married one another"). Blood and
/// marriage first (<see cref="Kinship"/>, with "your spouse's mother" said as "your wife's mother", and a spouse's uncle or a child's
/// father-in-law besides), then an oath, then the worst enemy and the old ones, the Academy year, a friend of years, a mentor, and last
/// one of a spouse's or a parent's family. Each is a phrase that stands after a name between commas ("Lucan Corwin, your old enemy,") and
/// after "is" ("Lucan is your old enemy"). The generated cards say it where it matters: the hearing, the suit, the suitor, the count, the
/// death of an in-law. Read only; no dice.
/// </summary>
public static class Ties
{
    /// <summary>The kinds of tie, nearest first; a tie of a lower kind wins over one of a higher.</summary>
    public const int Spouse = 0, Close = 1, Sibling = 2, Grand = 3, InLaw = 4, Wider = 5, Sworn = 6, ChiefEnemy = 7, Enemy = 8, YearMate = 9,
        Friend = 10, Mentor = 11, Household = 12, InLawWide = 13, Family = 14, None = 99;

    /// <summary>A tie and how near it is.</summary>
    public readonly record struct Tie(int Kind, string Words)
    {
        public bool Any => Kind != None && Words.Length > 0;
        /// <summary>Blood or marriage, the spouse's family included.</summary>
        public bool Kin => Kind is Spouse or Close or Sibling or Grand or InLaw or Wider or InLawWide or Family;
        public bool Hostile => Kind is ChiefEnemy or Enemy;
    }

    /// <summary>The closest tie <paramref name="other"/> has to <paramref name="me"/>, in words said to <paramref name="me"/>: "your wife",
    /// "your wife's mother", "your old enemy", "of your year at the Academy", "your friend since year 4"; "" for none.</summary>
    public static string Closest(World w, Character me, Character other) => Of(w, me, other).Words;

    /// <summary>The tie and its kind (<see cref="Spouse"/> to <see cref="Family"/>), or one of kind <see cref="None"/>.</summary>
    public static Tie Of(World w, Character me, Character other)
    {
        if (me.Id == other.Id) return new(None, "");
        // blood and marriage, as the family tree says them
        string kin = Kinship.Of(w, me, other);
        if (kin.Length > 0 && kin != "married into the house")
        {
            if (kin == "adopted by you") return new(Close, F(other) ? "your adopted daughter" : "your adopted son");
            if (kin == "sworn to the house") return new(Household, F(other) ? "your sworn woman" : "your sworn man");
            string spouse = DynastySystem.Spouse(w, me) is { } sp ? (F(sp) ? "wife" : sp.Sex == "male" ? "husband" : "spouse") : "spouse";
            kin = kin.Replace("your spouse's", "your " + spouse + "'s");
            int kind = kin is "your wife" or "your husband" ? Spouse
                : kin is "your son" or "your daughter" or "your mother" or "your father" or "your adopted son" or "your adopted daughter" or "your adoptive mother" or "your adoptive father" ? Close
                : kin is "your brother" or "your sister" or "your brother by adoption" or "your sister by adoption" ? Sibling
                : kin.StartsWith("your grand", StringComparison.Ordinal) ? Grand
                : kin.Contains("'s ", StringComparison.Ordinal) || kin.StartsWith("your step", StringComparison.Ordinal) ? InLaw
                : kin.StartsWith("your ", StringComparison.Ordinal) && !kin.Contains("ward") && !kin.Contains("protégé") ? Wider
                : Household;
            return new(kind, kin);
        }
        // the wider family by marriage: a spouse's uncle or aunt, nephew or niece; a child's father-in-law
        if (WiderInLaw(w, me, other) is { Length: > 0 } wider) return new(InLawWide, wider);
        if (w.GetRelationship(other.Id, me.Id)?.Bond == BondType.Sworn || w.GetRelationship(me.Id, other.Id)?.Bond == BondType.Sworn) return new(Sworn, "sworn to you");
        // an enemy: the one who thinks worst of you, one held an enemy for years, or one who hates you
        int theirs = Opinion.Of(w, other.Id, me.Id);
        bool old = me.Life != null && me.Life.Enemies.TryGetValue(other.Id, out int hated) && w.Turn - hated >= LifeSystem.OldTieYears;
        if (theirs <= YearMoments.ChiefFoeAt && Worst(w, me, other, theirs)) return new(ChiefEnemy, old ? "your old enemy" : "your chief enemy");
        if (old) return new(ChiefEnemy, "your old enemy");
        if (me.Life != null && me.Life.Enemies.ContainsKey(other.Id)) return new(Enemy, "your enemy");
        if (theirs <= LifeSystem.EnemyAt) return new(Enemy, "no friend of yours");
        if (YearMates(w, me, other)) return new(YearMate, $"of your year at {(w.Academy!.IsImperium ? "the Institute" : "the Academy")}");
        if (me.Life != null && me.Life.Friends.TryGetValue(other.Id, out int since)) return new(Friend, w.Turn - since >= LifeSystem.OldTieYears ? "your old friend" : $"your friend since year {since}");
        if (me.MentorId.Length > 0 && me.MentorId == other.Id) return new(Mentor, "your mentor");
        if (other.MentorId.Length > 0 && other.MentorId == me.Id) return new(Mentor, F(other) ? "your protégée" : "your protégé");
        if (FamilyOf(w, me, other.HouseId) is { Length: > 0 } fam) return new(Family, "of " + fam);
        return new(None, "");
    }

    /// <summary>The member of a house with the closest tie to <paramref name="me"/>, and the tie: the head first where two are as near.
    /// Null when none of the house has a tie.</summary>
    public static (Character Who, Tie Tie)? OfHouse(World w, Character me, House h, bool withFamily = false)
    {
        string headId = Economy.HeadOf(w, h)?.Id ?? "";
        var best = w.LivingCharacters().Where(c => c.HouseId == h.Id && c.Id != me.Id && c.Age >= DynastySystem.AgeOfMajority)
            .Select(c => (c, t: Of(w, me, c))).Where(x => x.t.Any && (withFamily || x.t.Kind != Family))
            .OrderBy(x => x.t.Kind).ThenByDescending(x => x.c.Id == headId).ThenByDescending(x => x.c.Age).ThenBy(x => x.c.Id, StringComparer.Ordinal).FirstOrDefault();
        return best.c == null ? null : (best.c, best.t);
    }

    /// <summary>What a whole house is to <paramref name="me"/>, as a phrase that stands after its name between commas ("House Lucent, your
    /// wife's family, is before your bench"): by blood or marriage first ("your wife's family", "your mother's family", "your daughter's
    /// house by marriage"), else by the one of it nearest you ("your old enemy's house", "your friend Pell's house", "a house of your year at
    /// the Academy", "the house of your wife's uncle", "your mentor's house"). "" where nothing true ties it to you, or for your own house:
    /// quiet otherwise (round 3, the reader of science fiction: "a ruling against the in-laws' house on the bench does not know they are
    /// in-laws").</summary>
    public static string HouseWords(World w, Character me, House? h)
    {
        if (h == null || h.Id == me.HouseId || World.Outsider(h.Id)) return "";
        if (FamilyOf(w, me, h.Id) is { Length: > 0 } fam) return fam;
        if (OfHouse(w, me, h) is not { } t || t.Tie.Words == "no friend of yours") return "";
        var c = t.Who; var tie = t.Tie;
        return tie.Kind switch
        {
            ChiefEnemy or Enemy => tie.Words + "'s house",
            YearMate => "a house of your year at " + (w.Academy?.IsImperium == true ? "the Institute" : "the Academy"),
            Friend => (tie.Words == "your old friend" ? "your old friend " : "your friend ") + c.Name.Split(' ')[0] + "'s house",
            Mentor => tie.Words + "'s house",
            Sworn => $"the house of {c.Name}, who is sworn to you",
            Household => "",
            _ => "the house of " + tie.Words,
        };
    }

    /// <summary>What else stands between the player's house and another, for the map's window on a world it holds (docs/GDD.md: eyeing a
    /// rival shows your tie; docs/ALIVE_PLAN.md, item 5): a truce the peace bound them to, and a client or a patron. Empty for none.</summary>
    public static List<string> Standing(World w, House mine, House them)
    {
        var lines = new List<string>();
        if (FleetSystem.TruceSays(w, mine.Id, them.Id) is { Length: > 0 } truce) lines.Add(truce + ".");
        if (them.PatronId == mine.Id) lines.Add($"{them.Name} is your house's client.");
        else if (mine.PatronId == them.Id) lines.Add($"Your house is the client of {them.Name}.");
        return lines;
    }

    /// <summary>A house's name with what it is to <paramref name="me"/> after it between commas, or the name alone: "House Lucent, your
    /// wife's family," (<paramref name="more"/> false leaves off the closing comma, before a full stop or a colon).</summary>
    public static string HouseNamed(World w, Character me, House h, bool more = true) =>
        HouseWords(w, me, h) is { Length: > 0 } t ? $"{h.Name}, {t}{(more ? "," : "")}" : h.Name;

    /// <summary>A tie said to the player ("your wife's family", "your old enemy", "of your year at the Academy") said of the player in the
    /// third person, for a chronicle line, which never says "you": "his wife's family", "her old enemy", "of his year at the Academy".</summary>
    public static string Third(string words, Character me)
    {
        if (words.Length == 0) return words;
        string his = Pronoun.His(me), hers = Pronoun.Hers(me), him = Pronoun.Him(me);
        return System.Text.RegularExpressions.Regex.Replace(words, @"\b(Your|your|yours|you)\b", m => m.Value switch
        {
            "Your" => Pronoun.HisCap(me), "your" => his, "yours" => hers, _ => him,
        });
    }

    /// <summary>What a house is to <paramref name="me"/> by blood or marriage: "your wife's family", "your mother's family"; "" for none.</summary>
    public static string FamilyOf(World w, Character me, string houseId)
    {
        if (houseId.Length == 0 || houseId == me.HouseId) return "";
        if (DynastySystem.Spouse(w, me) is { } sp && From(sp) == houseId) return $"your {(F(sp) ? "wife" : sp.Sex == "male" ? "husband" : "spouse")}'s family";
        foreach (var pid in new[] { me.MotherId, me.FatherId })
            if (w.Char(pid) is { } parent && From(parent) == houseId) return $"your {(F(parent) ? "mother" : "father")}'s family";
        foreach (var child in w.LivingCharacters().Where(c => (c.MotherId == me.Id || c.FatherId == me.Id) && c.HouseId == houseId).OrderBy(c => c.Id, StringComparer.Ordinal))
            return $"your {(F(child) ? "daughter" : "son")}'s house by marriage";
        return "";
    }

    /// <summary>The tie worth naming in a list of names (a count, a field of candidates): blood or marriage, an oath, an enemy of record,
    /// the Academy year, a friend; never the bare dislike of "no friend of yours", nor a house's family or a mentor. "" otherwise.</summary>
    public static string Worth(World w, Character me, Character other)
    {
        var t = Of(w, me, other);
        return t.Any && t.Kind is not (Household or Family or Mentor) && t.Words != "no friend of yours" ? t.Words : "";
    }
    /// <summary><see cref="Worth"/> for one named by id, between commas after the name (", your wife,"); "" for none.</summary>
    public static string WorthAfter(World w, string id, bool close = true) =>
        w.Protagonist is { } me && w.Char(id) is { } other && Worth(w, me, other) is { Length: > 0 } t ? ", " + t + (close ? "," : "") : "";

    /// <summary>A tie said after a name between commas, or the name alone: "Lucan Corwin, your old enemy," ("" closes it with no comma).</summary>
    public static string Named(World w, Character me, Character other, bool more = true) =>
        Closest(w, me, other) is { Length: > 0 } t ? $"{other.Name}, {t}{(more ? "," : "")}" : other.Name;

    /// <summary>Two cadets of the same Academy year: the player who passed out of it and one of the year.</summary>
    public static bool YearMates(World w, Character me, Character other) =>
        w.Academy is { Graduated: true } a && a.Cohort.Contains(other.Id) && me.Life?.Deeds.Any(d => d.Kind is "laurel" or "honours" or "passed" or "primus" or "banner") == true
        || w.Academy is { Active: true } b && b.Cohort.Contains(other.Id) && me.Id == w.ProtagonistId;

    private static string WiderInLaw(World w, Character me, Character other)
    {
        if (DynastySystem.Spouse(w, me) is { } sp)
        {
            string s = F(sp) ? "wife" : sp.Sex == "male" ? "husband" : "spouse";
            var spParents = Parents(sp).Select(w.Char).OfType<Character>().ToList();
            if (spParents.Any(p => Siblings(p, other))) return $"your {s}'s {(F(other) ? "aunt" : "uncle")}";
            if (Parents(other).Select(w.Char).OfType<Character>().Any(p => Siblings(p, sp))) return $"your {s}'s {(F(other) ? "niece" : "nephew")}";
            if (spParents.SelectMany(p => Parents(p)).Contains(other.Id)) return $"your {s}'s {(F(other) ? "grandmother" : "grandfather")}";
        }
        // the parent of a child's husband or wife
        foreach (var child in w.Characters.Values.Where(c => c.MotherId == me.Id || c.FatherId == me.Id).OrderBy(c => c.Id, StringComparer.Ordinal))
            if (DynastySystem.Spouse(w, child) is { } cs && Parents(cs).Contains(other.Id))
                return $"your {(F(child) ? "daughter" : "son")}'s {(F(other) ? "mother" : "father")}-in-law";
        return "";
    }

    /// <summary>The death of the spouse's parent, sibling or grandparent, as the spouse takes it (round 3: "Octavia Lucent's death is 'You
    /// stand at 0 with Lucius Lucent', a death as a change in a regard figure. Nothing for Valeria."): "Octavia Lucent, your wife's mother,
    /// is dead at 71. Valeria has lost her mother. She had the news before you did, and has hardly spoken since the courier left." A
    /// sentence of the spouse's, by a hash of the dead; "" where the dead is none of these, or the head has no living spouse.</summary>
    public static string Grief(World w, Character me, Character dead)
    {
        if (Mourned(w, me, dead) is not { } m) return "";
        string tie = Closest(w, me, dead);
        return $"{dead.Name}{(tie.Length > 0 ? ", " + tie + "," : "")} is dead at {dead.Age}. {m.Spouse.Name.Split(' ')[0]} has lost {Pronoun.His(m.Spouse)} {m.Rel}. {m.Says}";
    }

    /// <summary>Who mourns <paramref name="dead"/> in the head's house and as what: the head's living spouse, the dead as the spouse's
    /// "mother", "brother" or "grandfather", and a sentence of how the spouse takes it, by a hash of the dead. Null where the dead is none
    /// of the spouse's parents, siblings or grandparents, or the head has no living spouse.</summary>
    public static (Character Spouse, string Rel, string Says)? Mourned(World w, Character me, Character dead)
    {
        if (DynastySystem.Spouse(w, me) is not { Alive: true } sp || sp.Id == dead.Id || dead.Id == me.Id) return null;
        bool parent = Parents(sp).Contains(dead.Id), sibling = Siblings(sp, dead), grand = Parents(sp).Select(w.Char).OfType<Character>().SelectMany(Parents).Contains(dead.Id);
        if (!parent && !sibling && !grand) return null;
        string rel = parent ? (F(dead) ? "mother" : "father") : sibling ? (F(dead) ? "sister" : "brother") : (F(dead) ? "grandmother" : "grandfather");
        string his = Pronoun.His(sp), he = Pronoun.He(sp), He = Pronoun.HeCap(sp);
        string[] pool =
        {
            $"{He} had the news before you did, and has hardly spoken since the courier left.",
            $"{He} goes home for the funeral, and comes back quieter than {he} went.",
            $"{He} keeps the last letter from {his} {rel} on the desk, unanswered, and nobody moves it.",
            $"{He} says {he} is quite well, and sits up past midnight with the old letters.",
            $"{He} asks for the dark coats to be brought out, and wears one for the rest of the year.",
        };
        return (sp, rel, pool[(int)(FaceCast.Hash(dead.Id + ":grief") % (uint)pool.Length)]);
    }

    /// <summary>Whether the head was close to one who has died, and in what words (round 3: "not a full card unless the head was close to
    /// them"): a friend of record, a mentor either way, an oath, or one the head thought well of (<see cref="LifeSystem.FriendAt"/> or
    /// more). "" where the head was not close: "She was your friend of nine years before she was your wife's mother."</summary>
    public static string CloseTo(World w, Character me, Character dead)
    {
        if (me.Life != null && me.Life.Friends.TryGetValue(dead.Id, out int since))
            return w.Turn - since >= 1 ? $"{Pronoun.HeCap(dead)} had been your friend for {(w.Turn - since == 1 ? "a year" : Counted.Word(w.Turn - since) + " years")}" : $"{Pronoun.HeCap(dead)} had become your friend";
        if (me.MentorId == dead.Id) return $"{Pronoun.HeCap(dead)} had been your mentor";
        if (dead.MentorId == me.Id) return $"{Pronoun.HeCap(dead)} had been your {(F(dead) ? "protégée" : "protégé")}";
        if (w.GetRelationship(dead.Id, me.Id)?.Bond == BondType.Sworn || w.GetRelationship(me.Id, dead.Id)?.Bond == BondType.Sworn) return $"{Pronoun.HeCap(dead)} was sworn to you";
        if (Opinion.Of(w, me.Id, dead.Id) >= LifeSystem.FriendAt) return $"You had come to think the world of {Pronoun.Him(dead)}";
        return "";
    }

    /// <summary>Whether no one living outside the house thinks worse of <paramref name="me"/> than <paramref name="other"/> does.</summary>
    private static bool Worst(World w, Character me, Character other, int theirs) =>
        !w.Relationships.Any(r => r.ToId == me.Id && r.FromId != other.Id && r.Disposition < theirs && w.Char(r.FromId) is { Alive: true } x && x.HouseId != me.HouseId);

    private static string From(Character c) => c.BornHouseId.Length > 0 ? c.BornHouseId : c.HouseId;
    private static IEnumerable<string> Parents(Character c) => new[] { c.MotherId, c.FatherId }.Where(x => x.Length > 0);
    private static bool Siblings(Character a, Character b) => a.Id != b.Id && Parents(a).Intersect(Parents(b)).Any();
    private static bool F(Character c) => c.Sex == "female";
}
