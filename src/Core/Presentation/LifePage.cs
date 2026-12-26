using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The page of a life (the persona loop, round 3: "a page for a life at its end"): when a head of the house dies or steps down, who they
/// were, the offices they held, the wars they fought, whom they married, their children, their enemies, how it ended, and a closing line.
/// The living head has a page too, of the life so far. Third person throughout; the Chronicle shows the pages under Lives, and the seat's
/// passing shows the old head's in brief. Read only.
/// </summary>
public static class LifePage
{
    /// <summary>One row of the page: its head ("Offices"), what it says, and the faces it is about: one for each it names.</summary>
    public sealed record Row(string Key, string Head, string Text, IReadOnlyList<string> Faces);
    /// <summary>The most faces a row shows; past them the page shows how many more ("+2"), so a row never names five and shows four (the QA
    /// pass of the Chronicle: "Five: Tamsin, Pell, Tiberius, Ottilie and Rafe" beside four faces).</summary>
    public const int FacesShown = 6;

    /// <summary>A life's page: whose, the name it is known by, whether the life goes on, the years of the seat, the kicker ("Head of House
    /// Castellan, I to IV"), who they were in a paragraph, the rows, and the closing line.</summary>
    public sealed record Page(string PersonId, string Name, string Epithet, bool Alive, int From, int To, string Kicker, string Opening, IReadOnlyList<Row> Rows, string Closing)
    {
        /// <summary>A row by its key, or null.</summary>
        public Row? Of(string key) => Rows.FirstOrDefault(r => r.Key == key);
    }

    public const string Offices = "offices", Wars = "wars", Married = "married", Children = "children", Enemies = "enemies", End = "end";

    /// <summary>The lives of the house's heads, the latest first: the living head's page of the life so far, then each past head's.</summary>
    public static List<Page> Lives(World w, ContentDatabase c)
    {
        var list = new List<Page>();
        foreach (var hd in ChronicleBook.Heads(w).AsEnumerable().Reverse())
            if (w.Char(hd.Id) is { } p && list.All(x => x.PersonId != p.Id)) list.Add(Make(w, c, p, hd.From, hd.To, hd.End));
        return list;
    }

    /// <summary>The page of one head of the house, or null for one who never held the seat.</summary>
    public static Page? For(World w, ContentDatabase c, string personId)
    {
        var hd = ChronicleBook.Heads(w).LastOrDefault(h => h.Id == personId);
        return hd.Id == null || w.Char(personId) is not { } p ? null : Make(w, c, p, hd.From, hd.To, hd.End);
    }

    private static Page Make(World w, ContentDatabase c, Character p, int from, int to, SuccessionRecord? end)
    {
        var house = w.House(p.HouseId); string houseName = house?.Name ?? "the house";
        bool living = p.Alive && end == null;   // the head now, whose page is not finished
        string epithet = LifeSystem.Epithet(p, w);
        string span = from == to ? ChronicleBook.Roman(from) : ChronicleBook.Roman(from) + " to " + ChronicleBook.Roman(to);
        string kicker = living ? DynastySystem.SeatedBefore(p) != null ? $"Head of {houseName}" : $"Head of {houseName} since {ChronicleBook.Roman(from)}" : $"Head of {houseName}, {span}";
        var pen = new ChronicleBook.Pen(w, new[] { p.Id });

        // who they were: the years in the seat and the rank they rose to; their nature and their gifts; how far their name went
        int years = DynastySystem.SeatedBefore(p) is { } took ? Math.Max(1, to - took - (living ? 1 : 0)) : Math.Max(1, to - from + 1);   // those before the story count: a man buried after fifty years had "four" in his life (the price trend, 2026-12-24)
        string rank = c.Careers.RankName(p.CareerTrack, p.CareerRank, w.Era) ?? "";
        string service = c.Careers.ById(p.CareerTrack)?.NameIn(w.Era) ?? "";
        string rose = rank.Length > 0 && p.CareerRank > 0 ? $"{Counted.A(rank)}{(service.Length > 0 ? " of " + service : "")}" : "";
        pen.Sentence(living ? $"{{0}}{(epithet.Length > 0 ? ", called " + epithet + "," : "")} has been head of the house for {Counted.Word(years)} {(years == 1 ? "year" : "years")}{(rose.Length > 0 ? ", and is " + rose : "")}"
            : $"{{0}}{(epithet.Length > 0 ? ", called " + epithet + "," : "")} was head of the house for {Counted.Word(years)} {(years == 1 ? "year" : "years")}{(rose.Length > 0 ? ", and " + rose + " at the end of them" : "")}", new[] { p.Id });
        var natures = p.NatureTraits.OrderBy(t => t, StringComparer.Ordinal).Select(t => ProfileProjection.TraitName(c, t)).ToList();
        var gifts = p.AptitudeTraits.OrderBy(t => t, StringComparer.Ordinal).Select(t => ProfileProjection.TraitName(c, t)).ToList();
        if (natures.Count + gifts.Count > 0)
            pen.Sentence((natures.Count > 0 ? $"By nature {{0.he}} {(living ? "is" : "was")} {And(natures)}" : "") + (natures.Count > 0 && gifts.Count > 0 ? "; by gift, " : gifts.Count > 0 ? $"By gift {{0.he}} {(living ? "is" : "was")} " : "") + (gifts.Count > 0 ? And(gifts.Select(Counted.A).ToList()) : ""), new[] { p.Id });
        int renown = LifeSystem.Renown(p);
        pen.Sentence($"{{0.he}} {(living ? "is" : "was")} {LifeSystem.RenownName(renown, Pronoun.His(p))}", new[] { p.Id });

        var rows = new List<Row>();
        // the offices of the ladder held, the chairs and posts of the record, and the rank
        var offices = p.Cursus.Select(r => c.Offices.Rung(r)?.Name ?? r).Distinct().ToList();
        if (p.Life != null)
            foreach (var d in p.Life.Deeds.Where(d => d.Kind == "office" && d.Text.StartsWith("Elected ", StringComparison.Ordinal)))
            { string o = Cap(d.Text[8..].TrimEnd('.')); if (!offices.Any(x => string.Equals(x, o, StringComparison.OrdinalIgnoreCase))) offices.Add(o); }
        foreach (var h in w.History)
        {
            // the chronicle in the past ("was commissioned"), or an old save's in the present
            string? at = new[] { " was commissioned ", " is commissioned " }.FirstOrDefault(x => h.Text.StartsWith(p.Name + x, StringComparison.Ordinal));
            if (at == null) continue;
            string o = h.Text[(p.Name.Length + at.Length)..].TrimEnd('.'); if (!offices.Contains(o)) offices.Add(o);
        }
        var heldList = offices.Select((o, i) => i == 0 ? Cap(Counted.Lower(o)) : Counted.Lower(o)).ToList();
        string officesText = (heldList.Count > 0 ? And(heldList) : "No office of the Reach") + (rose.Length > 0 ? "; " + rose : "");
        rows.Add(new Row(Offices, "Offices", Stop(officesText), Array.Empty<string>()));

        // the wars of the house in their time, and how each went
        // and the wars beyond the Reach the house was in, its own or the Reach's (the playtest of 2026-12, I25: "None in her time" while the
        // Reach fought the Vashti for eleven years under her husband as Admiral)
        var wars = w.Wars.Concat(w.PastWars).Distinct().Where(v => house != null && v.Involves(house.Id) && v.SinceYear <= to && (v.Ended == 0 || v.EndedYear >= from)).Select(v => (since: v.Since, said: WarSays(w, v, house!.Id)))
            .Concat(w.BeyondWars.Where(b => house != null && b.Of(house.Id) && b.Since <= to && (b.Ended == 0 || b.EndedYear >= from)).Select(b => (since: b.Since, said: BeyondSays(w, b))))
            .OrderBy(x => x.since).Select(x => x.said).ToList();
        int victories = p.Life?.Deeds.Count(d => d.Kind == "victory") ?? 0;
        string warsText = wars.Count == 0 ? (living ? "None in " + Pronoun.His(p) + " time, so far." : "None in " + Pronoun.His(p) + " time.")
            : Cap(And(wars.Take(4).ToList())) + (wars.Count > 4 ? $", and {Counted.Word(wars.Count - 4)} more" : "") + ".";
        if (victories > 0) warsText += $" {Pronoun.HeCap(p)} won {(victories == 1 ? "a battle" : Counted.Word(victories) + " battles")} in command.";
        rows.Add(new Row(Wars, "Wars", warsText, Array.Empty<string>()));

        // whom they married: every marriage of record, the living and the dead
        var spouses = w.Relationships.Where(r => r.Bond == BondType.Marriage && (r.FromId == p.Id || r.ToId == p.Id)).Select(r => r.FromId == p.Id ? r.ToId : r.FromId)
            .Distinct().Select(w.Char).Where(s => s != null).Select(s => s!).ToList();
        var love = p.Life?.Deeds.Where(d => d.Kind == "love").Select(d => d.Text).ToList() ?? new List<string>();
        string marriedText = spouses.Count == 0 ? (living ? "Unmarried." : "Never married.")
            : Stop(Cap(And(spouses.Select(s => s.Name + (s.HouseId != p.HouseId && w.House(s.HouseId) is { } sh ? " of " + sh.Name : "") + (love.Any(t => t.Contains(s.Name, StringComparison.Ordinal)) ? ", for love" : "") + (!s.Alive ? " (dead)" : "")).ToList())));
        rows.Add(new Row(Married, "Married", marriedText, spouses.Select(s => s.Id).ToList()));

        // their children, the eldest first; the adopted with them
        var kids = w.Characters.Values.Where(k => k.MotherId == p.Id || k.FatherId == p.Id || k.AdoptedById == p.Id).OrderByDescending(k => k.Age).ThenBy(k => k.Id, StringComparer.Ordinal).ToList();
        string kidsText = kids.Count == 0 ? "None." : (kids.Count == 1 ? "One: " : Cap(Counted.Word(kids.Count)) + ": ")
            + And(kids.Select(k => TextRenderer.First(k.Name) + (k.AdoptedById == p.Id && k.MotherId != p.Id && k.FatherId != p.Id ? " (adopted)" : "") + (!k.Alive ? " (dead)" : "")).ToList()) + ".";
        rows.Add(new Row(Children, "Children", kidsText, kids.Select(k => k.Id).ToList()));

        // their enemies, the oldest enmity first: those they outlived (the enmity is struck from the living list at the death, and the deed
        // keeps it), then the living (the family player: "Enemies: none of record" for a woman with a fifteen-year enemy, dead the year before)
        var outlived = (p.Life?.Deeds ?? new List<Deed>()).Where(d => d.Kind == "friend" && d.About.Length > 0 && d.Text.StartsWith("Outlived ", StringComparison.Ordinal))
            .OrderBy(d => d.Turn).Select(d => w.Char(d.About)).Where(f => f != null).Select(f => f!);
        var foes = outlived.Concat((p.Life?.Enemies ?? new Dictionary<string, int>()).OrderBy(kv => kv.Value).Select(kv => w.Char(kv.Key)).Where(f => f != null).Select(f => f!))
            .DistinctBy(f => f.Id).ToList();
        string foesText = foes.Count == 0 ? "None of record." : Stop(And(foes.Take(4).Select(f => f.Name + (f.HouseId != p.HouseId && w.House(f.HouseId) is { } fh ? " of " + fh.Name : "") + (!f.Alive ? " (dead)" : "")).ToList()) + (foes.Count > 4 ? $", and {Counted.Word(foes.Count - 4)} more" : ""));
        rows.Add(new Row(Enemies, "Enemies", foesText, foes.Take(4).Select(f => f.Id).ToList()));   // the four it names

        // how it ended
        if (!living)
        {
            var heir = end != null ? w.Char(end.HeirId) : null;
            string endText = end?.Cause == "abdication" ? $"Yielded the seat in life to {(heir != null ? Rel(w, p, heir) + heir.Name : end.HeirName)}, in year {ChronicleBook.Roman(end.Turn)}{(p.Alive ? "" : $"; died at {p.Age}{How(w, p)}")}."
                : end?.Cause == "adoption" ? $"Died at {end.DeceasedAge}{How(w, p)}, in year {ChronicleBook.Roman(end.Turn)}, the last of the blood; a sworn house took up the banner."
                : end != null ? $"Died at {end.DeceasedAge}{How(w, p)}, in year {ChronicleBook.Roman(end.Turn)}. The seat passed to {(heir != null ? Rel(w, p, heir) + heir.Name : end.HeirName)}."
                : $"Died at {p.Age}{How(w, p)}, in year {ChronicleBook.Roman(to)}, the last of the line.";
            rows.Add(new Row(End, end?.Cause == "abdication" ? "The seat yielded" : "Death", endText, heir != null ? new[] { heir.Id } : Array.Empty<string>()));
        }

        return new Page(p.Id, p.Name, epithet, p.Alive, from, to, kicker, pen.Text, rows, Closing(w, p, living));
    }

    /// <summary>A war in a few words, for a life: "with House Calderon, lost (V to VIII)".</summary>
    /// <summary>A war beyond the Reach in a life: "the Reach's war with the Vashti Khanates, still being fought (from XVIII)".</summary>
    public static string BeyondSays(World w, BeyondWar b)
    {
        string foe = Counted.Mid(b.Name.Length > 0 ? b.Name : b.NationId);
        string how = b.Ended == 0 ? "still being fought" : b.ScoreReach > b.ScoreNation ? "won" : b.ScoreReach < b.ScoreNation ? "lost" : "neither side won it";
        string when = b.Ended == 0 ? "from " + ChronicleBook.Roman(b.Since) : b.EndedYear <= b.Since ? ChronicleBook.Roman(b.Since) : ChronicleBook.Roman(b.Since) + " to " + ChronicleBook.Roman(b.EndedYear);
        return $"{(b.WarOf.Length == 0 ? "the Reach's war" : "a war of the house's own")} with {foe}, {how} ({when})";
    }
    private static string WarSays(World w, War v, string mine)
    {
        string foe = ChronicleBook.WarFoe(w, v, v.Other(mine));
        string how = v.Ended == 0 ? "still being fought" : WarLedger.Outcome(v, mine) switch { > 0 => "won", < 0 => "lost", _ => "neither side won it" };
        string when = v.Ended == 0 ? "from " + ChronicleBook.Roman(v.SinceYear) : v.EndedYear <= v.SinceYear ? ChronicleBook.Roman(v.SinceYear) : ChronicleBook.Roman(v.SinceYear) + " to " + ChronicleBook.Roman(v.EndedYear);
        return $"with {foe}, {how} ({when})";
    }

    /// <summary>The closing line of a life: by the name it earned, else by its nature, else by how far its name went. The living head's page
    /// says it is not finished.</summary>
    public static string Closing(World w, Character p, bool living)
    {
        if (living) return "The page is not finished.";
        string he = Pronoun.He(p), He = Pronoun.HeCap(p), his = Pronoun.His(p), him = Pronoun.Him(p);
        string ep = LifeSystem.Epithet(p, w);
        // one who gave up the seat and lives yet: no grave to stand at
        if (p.Alive) return ep.Length > 0 ? $"{He} gave up the seat and lived on to watch what came after, and the Reach calls {him} {ep}."
            : $"{He} gave up the seat and lived on to watch what came after.";
        if (ep.Length > 0) return ep switch
        {
            "the Victorious" => $"The Reach remembered {him} as the Victorious, and the houses {he} beat remembered {him} longer.",
            "the Scarred" => $"{He} carried the house's wars on {his} own body, and the Reach called {him} the Scarred.",
            "the Just" => $"People {he} had ruled against came to stand in the rain, and the Reach called {him} the Just.",
            "the Builder" => $"What {he} built still stands, and the Reach called {him} the Builder.",
            "the Open-Handed" => $"{He} took in those nobody else would, and the Reach called {him} the Open-Handed.",
            "the Great" => $"The street outside was full on the day {he} was buried, and the Reach called {him} the Great.",
            "the Hard" => $"Few wept, and those few carefully; the Reach called {him} the Hard.",
            "the Old" => $"{He} outlived nearly everyone {he} had quarrelled with, and the Reach called {him} the Old.",
            _ => $"The Reach called {him} {ep}."
        };
        var n = p.NatureTraits;
        if (n.Contains("Honorable")) return $"Nobody could remember a promise of {Pronoun.Hers(p)} broken.";
        if (n.Contains("Cruel")) return "Few wept, and those few carefully.";
        if (n.Contains("Loyal")) return $"{He} never once left the house's side, and the house knew it.";
        if (n.Contains("Just")) return $"People {he} had ruled against came to stand in the rain.";
        if (n.Contains("Ambitious")) return $"{He} wanted more than the years allowed, and said so to the end.";
        if (n.Contains("Proud")) return $"{He} never once asked the Reach's pardon, and the Reach noticed.";
        if (n.Contains("Vengeful")) return $"{He} forgot nothing, and some of those {he} remembered were glad of the funeral.";
        if (n.Contains("Ruthless")) return $"{He} did what the house needed, and did not ask who paid for it.";
        if (n.Contains("Arrogant")) return $"{He} was sure of {Pronoun.Himself(p)} to the last, and was right more often than the Reach liked.";
        int renown = LifeSystem.Renown(p);
        return renown >= 45 ? $"The street outside was full on the day {he} was buried."
            : renown >= 15 ? $"The family stood at the grave, and some who had served with {him}."
            : $"{He} was buried among the house's dead, and the house went on.";
    }

    private static string How(World w, Character p) { string how = ChronicleBook.HowDied(w, p); return how.Length > 0 ? ", " + how : ""; }
    private static string Rel(World w, Character p, Character heir) { string r = ChronicleBook.Rel(w, p, heir); return r.Length > 0 ? r + " " : ""; }
    private static string And(IReadOnlyList<string> xs) => xs.Count == 0 ? "" : xs.Count == 1 ? xs[0] : string.Join(", ", xs.Take(xs.Count - 1)) + " and " + xs[^1];
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Stop(string s) => s.Length == 0 || s.EndsWith('.') ? s : s + ".";
}
