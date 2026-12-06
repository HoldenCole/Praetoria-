using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The owner, 2026-12-05: "the game has no religion. Remove the holy cities and the temples, and every other trace of
/// religion." What was taken out or recast is in docs/CITIES.md ("Kinds taken out"), docs/BUILDINGS.md ("Taken out") and
/// docs/EDICTS.md; these tests keep it out, and show that a game saved before it loads (agent H).</summary>
public class NoReligionHTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static HoldingCatalog Cat => Content.Holdings;

    /// <summary>The words of religion, whole words, any case. "Faithful" and "decreed" are not among them; "faith" and "creed" are.</summary>
    private static readonly Regex Words = new(
        @"\b(shrines?|holy|holiness|temples?|pilgrim\w*|sacred|priest\w*|gods?|goddess\w*|saints?|saintly|sanctuar(y|ies)|supplicatio\w*|worship\w*|" +
        @"faiths?|creeds?|religio\w*|church\w*|chapels?|cathedrals?|basilicas?|monaster\w*|monks?|nuns?|abbots?|abbeys?|bishops?|clergy|clerics?|" +
        @"deity|deities|divine|divinity|pray\w*|altars?|hermit\w*|bless\w*|repent\w*|bibles?|biblical|leviticus|scriptures?|prophet\w*|heaven\w*|" +
        @"sermons?|hymns?|incense|pious|piety|devout\w*|martyr\w*|sacrament\w*|heresy|heretic\w*|oracles?|parish\w*|psalms?|vicars?|pontiff|pope|" +
        // the persona loop, round 2, A-05: "a ship's chaplain" and the system "Parson's Light"
        @"chaplain\w*|parsons?|parsonage\w*|deacons?|rectors?|vicarage\w*|monaster\w*|convents?|nunner\w*|friar\w*|bishopric\w*)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string Root => Path.GetDirectoryName(ContentLocator.FindContentDir().TrimEnd(Path.DirectorySeparatorChar))!;

    /// <summary>Every line of the files that names a word of religion, as "file:line: word".</summary>
    private static List<string> Hits(IEnumerable<string> files)
    {
        var hits = new List<string>();
        foreach (var f in files.OrderBy(f => f, StringComparer.Ordinal))
        {
            var lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
                foreach (Match m in Words.Matches(lines[i])) hits.Add($"{Path.GetRelativePath(Root, f)}:{i + 1}: {m.Value}");
        }
        return hits;
    }

    /// <summary>"Tithe", a church's tenth in plain English (docs/PERSONA_PLAYTEST.md, round 1, A-13): the player reads "dues". The
    /// ids keep the old word ("tithe", "local_tithe", "take_the_tithe") so that a save loads, so only what is written in words is held:
    /// every string of content and every string the engine and the screens write, but not a string that is an id and nothing else.</summary>
    private static readonly Regex Tithe = new(@"(?<![_.\w])tithes?(?![_\w])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Quoted = new(@"""((?:[^""\\\n]|\\.)*)""", RegexOptions.Compiled);

    [Fact]
    public void NoWordThePlayerReadsSaysTithe()
    {
        var files = Directory.EnumerateFiles(ContentLocator.FindContentDir(), "*.json", SearchOption.AllDirectories)
            .Concat(new[] { "src/Core", "src/Web" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(Root, d), "*", SearchOption.AllDirectories))
                .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains("/bin/") && !f.Contains("/obj/") && !f.Contains("wwwroot")))
            .OrderBy(f => f, StringComparer.Ordinal);
        var hits = new List<string>();
        foreach (var f in files)
        {
            var lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
                foreach (Match q in Quoted.Matches(lines[i]))
                    if (!Regex.IsMatch(q.Groups[1].Value, @"^[a-z_:]*$") && Tithe.IsMatch(q.Groups[1].Value)) hits.Add($"{Path.GetRelativePath(Root, f)}:{i + 1}: {q.Groups[1].Value[..Math.Min(80, q.Groups[1].Value.Length)]}");
        }
        Assert.True(hits.Count == 0, "the player reads \"dues\", not \"tithe\":\n" + string.Join("\n", hits.Take(40)));
    }

    [Fact]
    public void NoContentNamesAWordOfReligion()
    {
        // every file of content, all of it: names, descriptions, report text, choices, model notes, ids and the designers' notes
        var files = Directory.EnumerateFiles(ContentLocator.FindContentDir(), "*", SearchOption.AllDirectories).ToList();
        Assert.True(files.Count > 50, $"{files.Count} content files");
        var hits = Hits(files);
        Assert.True(hits.Count == 0, "the game has no religion (the owner, 2026-12-05); content names it:\n" + string.Join("\n", hits.Take(40)));
    }

    [Fact]
    public void NoScreenOrRuleOfTheGameNamesAWordOfReligion()
    {
        // the engine, the client (its screens, its icons' keys, its scripts and styles) and the tools; not the libraries of others,
        // not the build output, and not RetiredContent.cs, the one place the old ids must be named so that an older save loads
        string[] kinds = { ".cs", ".razor", ".html", ".js", ".css", ".json" };
        string[] skip = { "bin", "obj", "vendor", "content", "fonts" };
        var files = new[] { "src/Core", "src/Web", "src/Tools" }.Select(d => Path.Combine(Root, d)).Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            .Where(f => kinds.Contains(Path.GetExtension(f)) && Path.GetFileName(f) != "RetiredContent.cs")
            .Where(f => !Path.GetRelativePath(Root, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(skip.Contains)).ToList();
        Assert.True(files.Count > 200, $"{files.Count} source files");
        var hits = Hits(files);
        Assert.True(hits.Count == 0, "the game has no religion (the owner, 2026-12-05); the source names it:\n" + string.Join("\n", hits.Take(40)));
    }

    [Fact]
    public void TheCityKindsAndWorks_AreTheSecularOnes()
    {
        // the holy city is gone and every world's cities are of the kinds that remain; the two works are gone, three are recast
        Assert.Null(Cat.Cities.Kind("shrine"));
        Assert.Equal(10, Cat.Cities.Kinds.Count(k => !k.Great && k.Id != CityRules.Capital));
        foreach (var id in RetiredContent.WorksTakenOut.Keys) Assert.Null(Cat.Work(id));
        foreach (var (was, now) in RetiredContent.WorksRecast) { Assert.Null(Cat.Work(was)); Assert.NotNull(Cat.Work(now)); }
        Assert.NotNull(Cat.Work("comet_watch"));
        foreach (var (was, now) in RetiredContent.EdictsRecast) { Assert.Null(Content.Edicts.Def(was)); Assert.NotNull(Content.Edicts.Def(now)); }
        // a recast edict keeps its rules: the public holiday does what the old one did
        var holiday = Content.Edicts.Def("public_holiday")!; Assert.Equal("state", holiday.Issuer); Assert.Equal(1, holiday.Years); Assert.Equal(5, holiday.Again);
        Assert.Contains(WealthSystem.Statue, WealthSystem.Commissions);
    }

    /// <summary>What of the old content a world still holds, in words; empty when none.</summary>
    private static List<string> Traces(World w)
    {
        var t = new List<string>();
        var gone = RetiredContent.WorksTakenOut.Keys.Concat(RetiredContent.WorksRecast.Keys).ToHashSet();
        foreach (var h in w.Holdings.Values)
        {
            t.AddRange(h.Buildings.Where(gone.Contains).Select(b => $"{h.Id}: {b}")); t.AddRange(h.Upgrades.Keys.Where(gone.Contains).Select(b => $"{h.Id} level: {b}"));
            foreach (var p in h.Provinces)
            {
                if (p.CityKind.Length > 0 && Cat.Cities.Kind(p.CityKind) == null) t.Add($"{p.City}: kind {p.CityKind}");
                if (Words.IsMatch(p.City)) t.Add($"city called {p.City}");
                t.AddRange(p.Buildings.Where(gone.Contains).Select(b => $"{p.Name}: {b}")); t.AddRange(p.BuildingLevels.Keys.Where(gone.Contains).Select(b => $"{p.Name} level: {b}"));
            }
        }
        t.AddRange(w.BodyWorks.Where(x => gone.Contains(x.DefId) || Words.IsMatch(x.Id)).Select(x => "body work " + x.Id));
        t.AddRange(w.Projects.Where(p => gone.Contains(p.DefId)).Select(p => "project " + p.DefId));
        t.AddRange(w.Edicts.Where(e => RetiredContent.EdictsRecast.ContainsKey(e.DefId) || Words.IsMatch(e.Name)).Select(e => "edict " + e.DefId));
        t.AddRange(w.WorldCounters.Keys.Where(k => RetiredContent.EdictsRecast.Keys.Any(old => k.EndsWith(":" + old, StringComparison.Ordinal))).Select(k => "counter " + k));
        t.AddRange(w.Heirlooms.Where(i => RetiredContent.HeirloomsRecast.ContainsKey(i.Kind) || Words.IsMatch(i.Name)).Select(i => "heirloom " + i.Name));
        t.AddRange(w.WorldFlags.Where(RetiredContent.FlagsRenamed.ContainsKey).Select(f => "flag " + f));
        return t;
    }

    [Fact]
    public void AGameSavedWithTheHolyCityTheTempleAndTheOldEdict_LoadsAndPlaysOn()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        _ = new TurnController(w, Content);   // the cities laid out, as in any game that has been played
        var me = w.Protagonist!; var house = w.House(me.HouseId)!; var g = w.Galaxy!;
        bool Plain(Province x) => Cat.Cities.Kind(x.CityKind) is { Great: false } k && k.Id != CityRules.Capital;   // not one of the four great cities
        var home = w.HoldingsOf(house.Id).First(h => h.IsPlanet && h.Provinces.Skip(1).Any(Plain)); var sys = g.System(home.SystemId)!;
        Assert.Empty(Traces(w));

        // what a game saved before 2026-12-05 could hold: a holy city with its basilica raised a level, a temple on the home world, a
        // temple being built, the two works under their old ids, the old edict in force and lately issued, a shrine of one's own
        int at = home.Provinces.FindIndex(1, Plain); var p = home.Provinces[at]; p.HolderId = house.Id; string wasCity = p.City, wasKind = p.CityKind;
        p.CityKind = "shrine"; p.City = "Saint Calmere"; p.Buildings.Add("pilgrim_basilica"); p.BuildingLevels["pilgrim_basilica"] = 2;
        home.Buildings.Add("great_temple"); home.Buildings.Add("hermitage"); home.Upgrades["hermitage"] = 2;
        var ice = g.Systems.Values.OrderBy(s => s.Id, StringComparer.Ordinal).SelectMany(s => s.Bodies.Select((b, i) => (s, b, i))).First(x => x.b.Class is "frozen" or "comet");
        w.BodyWorks.Add(new BodyWork { Id = $"work_{ice.s.Id}_{ice.i}_ice_choir", SystemId = ice.s.Id, Body = ice.i, DefId = "ice_choir", Turn = w.Turn, BuiltBy = house.Id });
        int primary = sys.Bodies.FindIndex(b => b.IsPrimary);
        w.Projects.Add(new Project { Id = "proj_old_temple", OwnerId = house.Id, Kind = Project.Work, DefId = "great_temple", TargetId = $"{sys.Id}#{primary}", Name = "Great Temple",
            TurnsTotal = 3, TurnsLeft = 2, Cost = new Resources { Credits = 22, Materials = 16 }, Paid = new Resources { Credits = 7, Materials = 5 }, Started = w.Turn });
        w.Edicts.Add(new Edict { Id = "edict_old", DefId = "thanksgiving", Name = "A day of thanksgiving", IssuerHouseId = house.Id, IssuerId = me.Id, Issuer = "state", Position = "consul",
            Since = w.Turn, Until = w.Turn + 1, Again = 5, Effects = new() { ["unrest_drift"] = -1 } });
        w.WorldCounters["edict_again:reach:thanksgiving"] = w.Turn + 5; w.WorldCounters["edicts_of:thanksgiving"] = 1;
        string bare = house.Name.Replace("House ", "");
        w.Heirlooms.Add(new Heirloom { Id = $"made_shrine_{house.Id}_1", Name = $"the {bare} shrine", Kind = "shrine", HolderId = me.Id, OfHouseId = house.Id, Value = 15 });
        w.WorldFlags.Add("kin_asks_blessing"); w.WorldCounters["mark:kin_asks_blessing"] = w.Turn;
        Assert.NotEmpty(Traces(w));
        int credits = house.Treasury.Credits, materials = house.Treasury.Materials;

        // saved, loaded and opened: nothing of it is left, and nothing is lost that was the house's
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); var tc = new TurnController(back, Content);
        Assert.Empty(Traces(back));
        var bh = back.Holdings[home.Id]; var bp = bh.Provinces[at]; var mine = back.House(house.Id)!;
        // the holy city is a city of another kind, by the rule every city is laid out by: one this world does not have, that suits
        // the province; renamed in that kind's shape
        var kind = Cat.Cities.Kind(bp.CityKind); Assert.NotNull(kind); Assert.False(kind!.Great); Assert.NotEqual(CityRules.Capital, kind.Id);
        Assert.Equal(bh.Provinces.Count, bh.Provinces.Select(x => x.CityKind).Distinct().Count());
        Assert.NotEqual("Saint Calmere", bp.City); Assert.False(string.IsNullOrWhiteSpace(bp.City));
        Assert.Equal(wasKind, bp.CityKind); Assert.Equal(wasCity, bp.City);   // the same city this world had before it was made holy: the rule has no dice
        // the temple and the basilica come down and are paid for (at the standard setting: the temple's price, and the basilica's
        // twice over for its second level); the temple being built is stopped and what was paid on it handed back
        Assert.Equal(100, MoneySettings.ReturnPct(back.MoneyEase));
        Assert.Equal(credits + 22 + 16 * 2 + 7, mine.Treasury.Credits); Assert.Equal(materials + 16 + 12 * 2 + 5, mine.Treasury.Materials);
        // the two works recast keep their place and level under their new names
        Assert.Contains("retreat", bh.Buildings); Assert.Equal(2, bh.LevelOf("retreat"));
        var hall = Assert.Single(back.BodyWorks, x => x.DefId == "singing_hall"); Assert.Equal($"work_{ice.s.Id}_{ice.i}_singing_hall", hall.Id);
        // the edict in force is the public holiday, under its own name, and may not be issued again any sooner
        var e = Assert.Single(back.Edicts, x => x.Id == "edict_old"); Assert.Equal("public_holiday", e.DefId); Assert.Equal("A public holiday", e.Name);
        Assert.Equal(w.Turn + 5, back.Counter(EdictSystem.AgainKey("", "public_holiday"))); Assert.Equal(1, back.Counter(EdictSystem.OfKey("public_holiday")));
        // the shrine is a statue, its holder's, and does what the shrine did
        var statue = Assert.Single(back.Heirlooms, i => i.OfHouseId == house.Id && i.Kind == WealthSystem.Statue);
        Assert.Equal($"the {bare} statue", statue.Name); Assert.Equal(me.Id, statue.HolderId); Assert.Equal(15, statue.Value); Assert.Contains("commons", WealthSystem.Does(back, statue));
        Assert.Contains(CourtshipSystem.KinAsksFlag, back.WorldFlags);

        // and the game goes on: a year is played, and opening it a second time changes nothing
        foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
        tc.EndTurn();
        int after = mine.Treasury.Credits; _ = new TurnController(back, Content); Assert.Equal(after, mine.Treasury.Credits); Assert.Empty(Traces(back));
    }

    [Fact]
    public void AGameSavedInTheMiddleOfTheYear_KeepsTheAnswersGivenUnderTheirNewIds()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var old = SaveSystem.Deserialize(tc.SaveMidYear()); var me = old.Protagonist!; var mid = old.MidYear!;
        // what a save made in the middle of a year before 2026-12-05 could hold: two reports answered, and a son's leave to marry given,
        // under the old ids and in the old words
        PendingReport Report(string ev, string chose) => new() { EventId = ev, Resolved = true, ChosenId = chose,
            Roles = Content.Event(ev)!.Roles.Select(r => r.Name).Append("self").Distinct().ToDictionary(n => n, _ => me.Id) };
        mid.Reports.Add(Report("a_grandchild_is_born", "send_your_blessing")); mid.Reports.Add(Report("a_life_of_their_own", "bless_it_before_the_house"));
        string key = Questions.Leave + ":suit_old";
        mid.Questions.Add(new PendingQuestion { Key = key, Kind = Questions.Leave, Resolved = true, ChosenId = "bless", Title = "Lucan Asks Your Leave to Marry",
            Body = "Your son wants to marry Ilse of House Varro, and has asked for your blessing.\nWith your blessing the match is put to House Varro on custom's terms.", Answer = "Give your blessing" });

        var back = SaveSystem.Deserialize(SaveSystem.Serialize(old)); var tc2 = new TurnController(back, Content); tc2.Resume();
        Assert.Equal("send_your_good_wishes", tc2.Briefing.Single(b => b.Fired.Def.Id == "a_grandchild_is_born").ChosenId);
        Assert.Equal("approve_it_before_the_house", tc2.Briefing.Single(b => b.Fired.Def.Id == "a_life_of_their_own").ChosenId);
        Assert.Equal("give", tc2.Questions.Single(q => q.Question!.Key == key).ChosenId);
        // and the screen shows each answer in the words it now has
        var cards = CourtProjection.Build(tc2, Content).Briefing.Where(c => c.Resolved).ToList();
        Assert.Equal(3, cards.Count);
        Assert.All(cards, c => { Assert.NotEqual("", c.Answer); Assert.DoesNotMatch(Words, c.Answer); Assert.DoesNotMatch(Words, c.Body); });
        var leave = cards.Single(c => c.Item.Question?.Key == key);
        Assert.Equal("Give your leave", leave.Answer); Assert.Contains("has asked for your leave", leave.Body); Assert.Contains("With your leave", leave.Body);
    }
}
