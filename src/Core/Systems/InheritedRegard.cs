using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Friends and enemies handed down (docs/LIFE.md). When the head of any house gives way to an heir, by death, by laying the house down
/// in life or by standing aside, the old head's ties go with the house. Those who thought well of the old head think the better of a
/// grown heir, by a warmth that fades over ten years; a child was never seen at the parent's side, and takes on no friendship. Those
/// who thought ill of the old head think the worse of the heir, child or grown, by a coldness that fades the same way; but one who is
/// vengeful by nature is the heir's enemy at once, and one who is just or loyal lets it go. The head of any house but the player's also
/// takes up the old head's view of others by the same rule, its own nature deciding an enmity: this is what another house's new head
/// thinks of you. What the player thinks is the player's own, and nothing of it is handed down. People of the house itself are left
/// to the house's own rules. RNG-free.
/// </summary>
public static class InheritedRegard
{
    /// <summary>A regard this good of the old head is a friendship that passes on, and this bad an enmity that does. An old friend or
    /// an old enemy of the old head by the years (docs/LIFE.md, "Old friends and old enemies") counts whatever the figure.</summary>
    public const int WellAt = 30, IllAt = -30;
    /// <summary>What a friendship that passes on adds to the regard, and what an enmity takes from it.</summary>
    public const int Warmth = 20, Coldness = 20;
    /// <summary>The years over which a warmth or a coldness handed down fades to nothing, a tenth of it each year.</summary>
    public const int FadeYears = 10;
    public const string Friend = "friend", Enemy = "enemy", Vengeful = "vengeful", LetGo = "let_go", Unseen = "unseen", Patron = "patron", Kin = "kin";
    /// <summary>The share of the old head's regard that passes with a patronage, in hundredths (persona playtest, round 1, C-28).</summary>
    public const int PatronShare = 50;
    public const string PatronagesKey = "regard_handed_patronages";
    public const string SuccessionsKey = "regard_handed_successions", FriendsKey = "regard_handed_friends", EnemiesKey = "regard_handed_enemies",
        VengefulKey = "regard_handed_vengeful", LetGoKey = "regard_handed_let_go", UnseenKey = "regard_handed_unseen";
    /// <summary>The part of the old head's regard for the player that another house's new head started with before this rule, kept
    /// only for <see cref="Disabled"/>.</summary>
    public const int HalfBefore = 50;

    /// <summary>For a probe's game played without the rule, to count what it changes (src/Tools, "heirs"). Nothing in the game sets
    /// it. While it is set nothing is handed down, and another house's new head starts with half of what the old one thought of the
    /// player when they had no view of their own, as the game did before.</summary>
    public static bool Disabled { get; set; }

    private static int Move(World w, Character from, Character to, int by, string oldHeadId) => RegardBook.Move(w, from.Id, to.Id, by, RegardBook.Inherited, oldHeadId);
    /// <summary>The nature that decides what an enemy of the old head does: vengeful first, then just, then loyal.</summary>
    public static string NatureOf(Character c) => c.NatureTraits.Contains("Vengeful") ? "Vengeful" : c.NatureTraits.Contains("Just") ? "Just" : c.NatureTraits.Contains("Loyal") ? "Loyal" : "";

    /// <summary>The old head's ties go to the heir. Called once at every succession: the player's (DynastySystem.HandOver) and every
    /// other house's (HeadSystem). Returns every tie handed down, kept or not.</summary>
    public static List<InheritedTie> Pass(World w, Character? old, Character heir)
    {
        var made = new List<InheritedTie>();
        if (old == null || old.Id == heir.Id) return made;
        string you = w.ProtagonistId; bool yours = heir.Id == you;
        if (Disabled) { HalfAsBefore(w, old, heir, yours); return made; }
        bool grown = heir.Age >= DynastySystem.AgeOfMajority;
        bool Outside(Character c) => c.Alive && !World.Outsider(c.HouseId) && c.Id != heir.Id && c.Id != old.Id && c.HouseId != heir.HouseId && c.HouseId != old.HouseId;
        bool ByYears(Dictionary<string, int>? ties, string id) => ties != null && ties.TryGetValue(id, out int since) && w.Turn - since >= LifeSystem.OldTieYears;
        // what others thought of the old head, now of the heir; and, for any heir but the player, what the old head thought of others
        var ofOld = w.Relationships.Where(r => r.ToId == old.Id).OrderBy(r => r.FromId, StringComparer.Ordinal).ToList();
        var oldsView = yours ? new List<Relationship>() : w.Relationships.Where(r => r.FromId == old.Id).OrderBy(r => r.ToId, StringComparer.Ordinal).ToList();
        foreach (var r in ofOld)
        {
            if (r.FromId == you || w.Char(r.FromId) is not { } x || !Outside(x)) continue;
            int sign = r.Disposition >= WellAt || ByYears(old.Life?.Friends, x.Id) ? 1 : r.Disposition <= IllAt || ByYears(old.Life?.Enemies, x.Id) ? -1 : 0;
            if (sign != 0) made.Add(Hand(w, x, heir, old, heir, sign, r.Disposition, grown));
        }
        foreach (var r in oldsView)
        {
            if (w.Char(r.ToId) is not { } y || !Outside(y)) continue;
            // only the player keeps a record by the years: the old head an old friend or old enemy of theirs counts whatever the figure
            var rec = y.Id == you ? y.Life : null;
            int sign = r.Disposition >= WellAt || ByYears(rec?.Friends, old.Id) ? 1 : r.Disposition <= IllAt || ByYears(rec?.Enemies, old.Id) ? -1 : 0;
            if (sign != 0) made.Add(Hand(w, heir, y, old, heir, sign, r.Disposition, grown));
        }
        made.AddRange(Patronage(w, old, heir));
        w.WorldCounters[SuccessionsKey] = w.Counter(SuccessionsKey) + 1;
        foreach (var (kind, key) in new[] { (Friend, FriendsKey), (Enemy, EnemiesKey), (Vengeful, VengefulKey), (LetGo, LetGoKey), (Unseen, UnseenKey), (Patron, PatronagesKey) })
        {
            int n = made.Count(t => t.Kind == kind); if (n > 0) w.WorldCounters[key] = w.Counter(key) + n;
        }
        // a warmth that moved nothing (a regard already at the top) is not kept; nor a patronage that moved nothing
        w.InheritedTies.AddRange(made.Where(t => t.Kind is not (Friend or Enemy or Patron) || t.Left != 0 || (t.Kind == Patron && t.Amount != 0)));
        if (yours) Tell(w, old, heir, made);
        return made;
    }

    /// <summary>Patronage goes with the house (persona playtest, round 1, C-28: "my patron died; her heir thinks +4 of me, so ten years of
    /// patronage reset to nothing"). Between a patron house and each of its clients, and between a client house and its patron, the
    /// heir takes up <see cref="PatronShare"/> in a hundred of the old head's good opinion of the other house's head, and that head of
    /// the old head's of the heir, where it is more than stands already (the player's own view is the player's own, as ever). The share
    /// does not fade: it is the tie between the houses, and lasts while the patronage does.</summary>
    private static List<InheritedTie> Patronage(World w, Character old, Character heir)
    {
        var made = new List<InheritedTie>(); var house = w.House(heir.HouseId); if (house == null || World.Outsider(house.Id)) return made;
        string you = w.ProtagonistId;
        var partners = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && (h.PatronId == house.Id || house.PatronId == h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var p in partners)
        {
            if (Economy.HeadOf(w, p) is not { Alive: true } ph || ph.Id == heir.Id || ph.Id == old.Id) continue;
            if (heir.Id != you) Share(heir, ph, w.GetRelationship(old.Id, ph.Id)?.Disposition ?? 0);
            if (ph.Id != you) Share(ph, heir, w.GetRelationship(ph.Id, old.Id)?.Disposition ?? 0);
        }
        return made;
        void Share(Character holder, Character of, int was)
        {
            if (was <= 0) return;
            int want = was * PatronShare / 100, stands = w.GetRelationship(holder.Id, of.Id)?.Disposition ?? 0; if (want <= stands) return;
            int moved = Move(w, holder, of, want - stands, old.Id);
            made.Add(new InheritedTie { FromId = holder.Id, ToId = of.Id, HeirId = heir.Id, OldHeadId = old.Id, HouseId = heir.HouseId, Turn = w.Turn, Kind = Patron, Amount = moved, Left = 0, Was = was });
        }
    }
    /// <summary>The patronage in a sentence, for the player: "Lucius Lucent takes up his mother's patronage of your house: he thinks
    /// +12 of you, half of the +24 she did." Empty where no patronage between the player's house and the heir's passed.</summary>
    public static string PatronageSays(World w, IEnumerable<InheritedTie> made, Character old, Character now)
    {
        var t = made.FirstOrDefault(x => x.Kind == Patron && x.FromId == now.Id && x.ToId == w.ProtagonistId); if (t == null) return "";
        var mine = w.Protagonist is { } me ? w.House(me.HouseId) : null; var theirs = w.House(now.HouseId); if (mine == null || theirs == null) return "";
        string whose = WasTo(w, now, old, Poss(now)); whose = whose == old.Name ? old.Name + "'s" : whose + "'s";
        string tie = mine.PatronId == theirs.Id ? "patronage of your house" : "place as your house's client";
        int stands = w.GetRelationship(now.Id, w.ProtagonistId)?.Disposition ?? 0, was = t.Was;
        return $" {now.Name} takes up {whose} {tie}: {Pronoun(now)} {(Pronoun(now) == "they" ? "think" : "thinks")} {Signed(stands)} of you, where {Pronoun(old)} thought {Signed(was)}, as half of it passes with the patronage.";
    }

    private static InheritedTie Hand(World w, Character holder, Character of, Character old, Character heir, int sign, int was, bool grown)
    {
        var t = new InheritedTie { FromId = holder.Id, ToId = of.Id, HeirId = heir.Id, OldHeadId = old.Id, HouseId = heir.HouseId, Turn = w.Turn };
        if (sign > 0)
        {
            if (!grown) { t.Kind = Unseen; return t; }   // a child was never seen at the parent's side
            t.Kind = Friend; t.Amount = t.Left = Move(w, holder, of, Warmth, old.Id); return t;
        }
        // a wife does not take up a quarrel against her own husband, nor a child against a parent (the persona playtest, round 1, I-02:
        // "My wife inherited her kinsman's feud with me")
        if (Close(w, holder, of) is { Length: > 0 } close) { t.Kind = Kin; t.Nature = close; return t; }
        t.Nature = NatureOf(holder);
        if (t.Nature == "Vengeful")
        {
            // an enemy at once: as bitter as they were of the old head, and no less than an enemy, and it does not fade
            int before = w.Relationship(holder.Id, of.Id).Disposition;
            t.Amount = RegardBook.Set(w, holder.Id, of.Id, Math.Min(before, Math.Min(was, LifeSystem.EnemyAt)), RegardBook.Inherited, old.Id); t.Kind = Vengeful;
            if (of.Id == w.ProtagonistId) EnemyOfYours(w, holder, of);
            return t;
        }
        if (t.Nature.Length > 0) { t.Kind = LetGo; return t; }
        // in the middle of a war between the two houses the quarrel is taken up whole: the old head's figure, not a share of it (veteran W11:
        // Maren's hatred fell from −82 to −20 while the heir fought her war)
        int by = -Coldness;
        if (w.AtWar(holder.HouseId, of.HouseId)) by = Math.Min(-Coldness, was - w.Relationship(holder.Id, of.Id).Disposition);
        t.Kind = Enemy; t.Amount = t.Left = Move(w, holder, of, by, old.Id); return t;
    }

    /// <summary>What <paramref name="holder"/> is to <paramref name="of"/> that no quarrel handed down can come between: "wife", "husband",
    /// "daughter", "son", "mother", "father", or "" for anyone else.</summary>
    public static string Close(World w, Character holder, Character of)
    {
        if (DynastySystem.Spouse(w, of)?.Id == holder.Id) return Praetoria.Core.Pronoun.Spouse(of);
        if (holder.MotherId == of.Id || holder.FatherId == of.Id) return holder.Sex == "female" ? "daughter" : holder.Sex == "male" ? "son" : "child";
        if (of.MotherId == holder.Id || of.FatherId == holder.Id) return holder.Sex == "female" ? "mother" : holder.Sex == "male" ? "father" : "parent";
        return "";
    }

    /// <summary>One who takes up the old quarrel at once is an old enemy of the player at once: their enmity is the old head's, and it
    /// is as old (docs/LIFE.md: it counts in the Senate, at the count, in a court and in a match).</summary>
    private static void EnemyOfYours(World w, Character holder, Character you)
    {
        you.Life ??= new Life(); int since = w.Turn - LifeSystem.OldTieYears;
        if (!you.Life.Enemies.TryGetValue(holder.Id, out int had) || had > since) you.Life.Enemies[holder.Id] = since;
        you.Life.Friends.Remove(holder.Id); holder.Flags.Remove(LifeSystem.OldFriendChar); holder.Flags.Add(LifeSystem.OldEnemyChar);
    }

    /// <summary>The rule before this one, for <see cref="Disabled"/> only: another house's new head starts with half of what the old
    /// one thought of the player, when they had no view of their own; the player's own heir inherits nothing.</summary>
    private static void HalfAsBefore(World w, Character old, Character heir, bool yours)
    {
        if (yours || w.Protagonist is not { } p) return;
        int was = w.GetRelationship(old.Id, p.Id)?.Disposition ?? 0;
        if (was != 0 && w.GetRelationship(heir.Id, p.Id) == null) RegardBook.Set(w, heir.Id, p.Id, was * HalfBefore / 100, RegardBook.Inherited, old.Id);
    }

    /// <summary>The year's turn: a warmth or a coldness handed down fades by a tenth of what it was, and is gone in ten years. A tie
    /// that does not fade is kept to be shown while it touches the player, for ten years; one between others is not kept past the
    /// year it was made. A vengeful enemy of the player is let go once the player's record no longer counts them an enemy (amends
    /// can bring them round, as anyone: LifeSystem, which runs first in the year's turn). Ties with someone who has died are let go.</summary>
    public static void Tick(World w)
    {
        if (w.InheritedTies.Count == 0) return;
        string you = w.ProtagonistId;
        foreach (var t in w.InheritedTies.ToList())
        {
            int years = w.Turn - t.Turn;
            if (w.Char(t.FromId) is not { Alive: true } || w.Char(t.ToId) is not { Alive: true }) { w.InheritedTies.Remove(t); continue; }
            if (t.Kind == Vengeful && t.ToId == you && w.Char(you)?.Life?.Enemies.ContainsKey(t.FromId) != true) { w.InheritedTies.Remove(t); continue; }
            if (t.Kind is Friend or Enemy && t.Left != 0)
            {
                int now = t.Amount * Math.Max(0, FadeYears - years) / FadeYears, gone = t.Left - now;
                if (gone != 0) { RegardBook.Move(w, t.FromId, t.ToId, -gone, RegardBook.Inherited, t.OldHeadId); t.Left = now; }
            }
            bool fading = t.Kind is Friend or Enemy && t.Left != 0, shown = t.ToId == you && years < FadeYears;
            if (t.Kind == Patron && (w.House(t.HouseId) is not { } ph || !w.Houses.Values.Any(h => h.PatronId == ph.Id || ph.PatronId == h.Id))) shown = false;   // gone with the patronage
            if (!fading && !shown && years > 0) w.InheritedTies.Remove(t);
        }
    }

    // ---------------- in words ----------------

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Poss(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "his" : "their";
    private static string Pronoun(Character c) => c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : "they";
    private static string Obj(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : "them";
    private static string Signed(int v) => v > 0 ? "+" + v : Counted.Figure(v);
    private static string Named(World w, Character c) => w.House(c.HouseId) is { } h ? $"{c.Name} of {h.Name}" : c.Name;
    /// <summary>A few names, heads of houses first, and how many more.</summary>
    private static string Names(World w, IEnumerable<InheritedTie> ties, Func<InheritedTie, string> whose)
    {
        var people = ties.Select(t => w.Char(whose(t))).Where(c => c != null).Select(c => c!)
            .OrderByDescending(c => w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == c.Id).ThenBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        var shown = people.Take(4).Select(c => Named(w, c)).ToList(); int more = people.Count - shown.Count;
        if (more > 0) return string.Join(", ", shown) + $" and {more} more";
        return shown.Count <= 1 ? string.Join("", shown) : string.Join(", ", shown.Take(shown.Count - 1)) + " and " + shown[^1];
    }
    /// <summary>Who the old head was to the heir, from the heir's side: "your father", "your aunt", or the old head's name.</summary>
    private static string WasTo(World w, Character heir, Character old, string whose)
    {
        string kin = Kinship.Of(w, heir, old);
        return kin.StartsWith("your ", StringComparison.Ordinal) ? whose + kin[4..] : old.Name;
    }

    /// <summary>What came down to the heir at a succession, for the player: the title and the words for the old head's friends, and for
    /// their enemies. Empty words when there were none.</summary>
    public static (string FriendsTitle, string Friends, string EnemiesTitle, string Enemies) Summary(World w, Character old, Character heir, IEnumerable<InheritedTie> ties)
    {
        var of = ties.Where(t => t.ToId == heir.Id && t.HeirId == heir.Id).ToList(); string poss = Poss(old), was = WasTo(w, heir, old, "your");
        var friends = of.Where(t => t.Kind == Friend && t.Amount != 0).ToList(); var unseen = of.Where(t => t.Kind == Unseen).ToList();
        var vengeful = of.Where(t => t.Kind == Vengeful).ToList(); var letGo = of.Where(t => t.Kind == LetGo).ToList(); var cold = of.Where(t => t.Kind == Enemy && t.Amount != 0).ToList();
        var kin = of.Where(t => t.Kind == Kin).ToList();
        string Who(InheritedTie t) => t.FromId;
        // the figure each was moved by: a regard near the top or the bottom moves less than the whole of it
        static string By(List<InheritedTie> ts, int sign) { int most = ts.Max(t => sign * t.Amount); return ts.Any(t => sign * t.Amount != most) ? $"up to {most}" : most.ToString(); }
        string f = friends.Count > 0
            ? (friends.Count == 1 ? $"{Names(w, friends, Who)} thinks {By(friends, 1)} the better of you for {poss} sake" : $"{Names(w, friends, Who)}. Each thinks {By(friends, 1)} the better of you for {poss} sake") + $", and it fades over {Counted.Years(FadeYears)}."
            : unseen.Count > 0 ? $"{Names(w, unseen, Who)} thought well of {Obj(old)}, but you were a child and never seen at {poss} side, and none of it passes to you." : "";
        var parts = new List<string>();
        if (vengeful.Count > 0) parts.Add(vengeful.Count == 1 ? $"{Names(w, vengeful, Who)} is vengeful by nature, and your enemy from this day" : $"{Names(w, vengeful, Who)} are vengeful by nature, and your enemies from this day");
        foreach (var k in kin) parts.Add($"{Names(w, new[] { k }, Who)} is your {k.Nature}, and takes up none of it");
        if (letGo.Count > 0) parts.Add(letGo.Count == 1 ? $"{Names(w, letGo, Who)} is {letGo[0].Nature.ToLowerInvariant()} by nature, and lets it go" : $"{Names(w, letGo, Who)} are just or loyal by nature, and let it go");
        if (cold.Count > 0) parts.Add((cold.Count == 1 ? $"{Names(w, cold, Who)} thinks" : $"{Names(w, cold, Who)} think") + $" {By(cold, -1)} the worse of you for {poss} sake, and it fades over {Counted.Years(FadeYears)}");
        string e = parts.Count > 0 ? Cap(string.Join("; ", parts)) + "." : "";
        string ft = was == old.Name ? $"{old.Name}'s friends" : $"{Cap(was)}'s friends";
        return (ft, f, $"{Cap(poss)} enemies", e);
    }

    /// <summary>The player is told at the succession what came down to them.</summary>
    private static void Tell(World w, Character old, Character heir, List<InheritedTie> made)
    {
        var (ft, f, et, e) = Summary(w, old, heir, made);
        string? Subject(string kind) => made.Where(t => t.ToId == heir.Id && t.Kind == kind).Select(t => w.Char(t.FromId)?.HouseId).FirstOrDefault(h => h is { Length: > 0 });
        if (f.Length > 0) w.Tell(made.Any(t => t.Kind == Friend) ? "good" : "info", $"{ft}: {f}", "houses", Subject(Friend) ?? Subject(Unseen) ?? "");
        if (e.Length > 0) w.Tell("warn", $"{et}: {e}", "houses", Subject(Vengeful) ?? Subject(Enemy) ?? Subject(LetGo) ?? Subject(Kin) ?? "");
        var kept = made.Where(t => t.Kind == Patron && t.ToId == heir.Id).ToList();
        if (kept.Count > 0)
            w.Tell("info", $"The patronage goes with the house: {Names(w, kept, t => t.FromId)} {(kept.Count == 1 ? "keeps" : "keep")} to it, and half of what {(kept.Count == 1 ? "was" : "each was")} thought of {WasTo(w, heir, old, "your")} passes to you.", "senate:orders", Subject(Patron) ?? "");
    }

    /// <summary>What another house's new head took up of the old head's regard for the player, in a sentence to add to the news that
    /// they lead it now, or "".</summary>
    public static string OfYou(World w, IEnumerable<InheritedTie> made, Character old, Character now)
    {
        string patronage = PatronageSays(w, made, old, now);   // C-28
        var t = made.FirstOrDefault(x => x.FromId == now.Id && x.ToId == w.ProtagonistId && x.Kind != Patron); if (t == null) return patronage;
        if (t.Kind is Friend or Enemy && t.Amount == 0) return patronage;   // nothing taken up is no line (docs/PERSONA_PLAYTEST.md, round 1, A-08: "0 the worse")
        // where the heir stood before and stands now, and a cold regard warmed a little is not called a good opinion (the persona playtest,
        // round 2, M-20: "takes up Cassian Lyle's good opinion ... 20 the better ... You stand at −60")
        int stands = w.GetRelationship(now.Id, w.ProtagonistId)?.Disposition ?? 0, before = stands - t.Amount;
        string moved = $"from {Signed(before)} to {Signed(stands)}, fading over {Counted.Years(FadeYears)}";
        // who the heir is to the throne or the chamber, said where it matters (round 2, B-08: "Lucius Lucent is the Emperor's husband. Nobody
        // remarks on it.")
        string station = Presentation.Reasons.Station(w, now) is { Length: > 0 } st ? $"{now.Name}, {st}," : now.Name;
        // an heir of the same name as the dead: the dead is "the last head", not the one name twice in a line
        old = old.Name == now.Name ? new Character { Id = old.Id, Name = "the last head" } : old;
        return (t.Kind switch
        {
            Friend => stands >= Regard.Disposed
                ? $" {now.Name} takes up {old.Name}'s good opinion of you: {t.Amount} the better, {moved}."
                : $" {now.Name} thinks {t.Amount} the better of you for {old.Name}'s sake, who thought well of you: {moved}.",
            Enemy => $" {station} takes up {old.Name}'s quarrel with you: {-t.Amount} the worse, {moved}.",
            Vengeful => $" {station} is vengeful by nature, and takes up {old.Name}'s quarrel with you at once: your enemy now.",
            LetGo => $" {now.Name} is {t.Nature.ToLowerInvariant()} by nature, and lets {old.Name}'s quarrel with you go.",
            Unseen => $" {now.Name} is a child, and takes on nothing of {old.Name}'s good opinion of you.",
            Kin => $" {now.Name} is your {t.Nature}, and does not take up {old.Name}'s quarrel with you.",
            _ => ""
        }) + patronage;
    }

    /// <summary>Why <paramref name="holderId"/> thinks as they do of <paramref name="ofId"/>, as far as it was handed down: one line
    /// for each tie, with its kind, for a person's page.</summary>
    public static List<(string Kind, string Text)> Why(World w, string holderId, string ofId)
    {
        var lines = new List<(string, string)>();
        foreach (var t in w.InheritedTies.Where(t => t.FromId == holderId && t.ToId == ofId).OrderBy(t => t.Turn))
        {
            var old = w.Char(t.OldHeadId); var holder = w.Char(holderId); var of = w.Char(ofId); if (old == null || holder == null || of == null) continue;
            string gone = $"gone by year {t.Turn + FadeYears}";
            if (t.ToId == t.HeirId)
            {
                // the heir is the one thought of: what this person thought of the head before them
                string was = WasTo(w, of, old, "your"), poss = Poss(old);
                lines.Add((t.Kind, t.Kind switch
                {
                    Friend => $"Thought well of {was}, and so of you: {Signed(t.Left)} of it still, {gone}.",
                    Enemy => $"Thought ill of {was}, and so of you: {Signed(t.Left)} of it still, {gone}.",
                    Vengeful => $"Was the enemy of {was}, and is vengeful by nature: your enemy since year {t.Turn}, and it does not fade with the years.",
                    LetGo => $"Was the enemy of {was}, and is {t.Nature.ToLowerInvariant()} by nature: lets it go with {Obj(old)}.",
                    Unseen => $"Thought well of {was}, but you were a child and never seen at {poss} side.",
                    Patron => $"Thought well of {was}, and the patronage between your houses keeps half of it: {Signed(t.Amount)} since year {t.Turn}.",
                    Kin => $"Was the enemy of {was}, but is your {t.Nature}, and took up none of it.",
                    _ => ""
                }));
            }
            else
            {
                // the heir is the one who thinks: they took up the view of the head before them
                string was = Cap(WasTo(w, holder, old, Poss(holder))), pr = Pronoun(holder), be = pr == "they" ? "are" : "is";
                lines.Add((t.Kind, t.Kind switch
                {
                    Friend => $"{was} thought well of you: {Signed(t.Left)} of it still, {gone}.",
                    Enemy => $"{was} thought ill of you: {Signed(t.Left)} of it still, {gone}.",
                    Vengeful => $"{was} was your enemy, and {pr} {be} vengeful by nature: your enemy since year {t.Turn}, and it does not fade with the years.",
                    LetGo => $"{was} was your enemy, but {pr} {be} {t.Nature.ToLowerInvariant()} by nature, and {(pr == "they" ? "let" : "lets")} it go.",
                    Unseen => $"{was} thought well of you, but {pr} took the house as a child and took on none of it.",
                    Patron => $"{was} thought well of you, and {pr} took up half of it with the patronage between your houses: {Signed(t.Amount)} since year {t.Turn}.",
                    Kin => $"{was} was your enemy, but {pr} {be} your {t.Nature}, and took up none of it.",
                    _ => ""
                }));
            }
        }
        return lines;
    }
}
