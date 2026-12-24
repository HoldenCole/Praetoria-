using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Who wears which painted face (docs/ART_DIRECTION.md, "Who wears which face", "Ageing" and "The audit of the faces"; review item 10
/// of docs/STEAM_REVIEW.md), read from the library the client ships: nobody alive but the player wears the player's face, at the start, after
/// a face is chosen in the creator and after the seat passes; the people the player sees most each have a face of their own as far as the
/// pool allows, and keep it from year to year; a grown person is never shown a child's picture nor a grown woman a girl's; an infant has the
/// drawn stand-in.</summary>
public class FaceTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static AncestryCatalog Cat => Content.Ancestries;
    private static readonly string Dir = Path.Combine(Root(), "src/Web/wwwroot/img/people");
    private static readonly FaceBook Book = FaceBook.Parse(File.ReadAllText(Path.Combine(Dir, "people.json")));
    private static readonly string[] Starts = { "the_old_lion", "the_fallen_house", "the_circling_heir", "the_risen_officer", "the_imperial_court", "the_new_man", "the_academy", "the_institute" };

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }
    private static (World w, TurnController tc) Start(string scenario, ulong seed = 7, bool settle = true)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        if (settle) FaceCast.Settle(w, Cat, Book);
        return (w, tc);
    }
    private static int Chosen(World w, string id) => FaceCast.Chosen(w.Cosmetics.GetValueOrDefault("look:" + id));
    /// <summary>The face someone of the world wears, by name.</summary>
    private static string Worn(World w, Character c) => FaceCast.FaceOf(w, Cat, Book, c.Id, c.Sex, Lineage.Of(w, Cat, c), Chosen(w, c.Id), c.Alive)?.Name ?? "";
    /// <summary>The picture someone of the world is shown with now, as the plate asks for it; null for the stand-in.</summary>
    private static string? Shown(World w, Character c) => FaceCast.Picture(w, Cat, Book, c.Id, c.Sex, c.Age, Lineage.Of(w, Cat, c), Chosen(w, c.Id), c.Alive);
    private static void NobodyElseWearsThePlayers(World w, string when)
    {
        var me = w.Protagonist!; string mine = FaceCast.PlayerFace(w, Cat, Book)!.Name;
        Assert.Equal(mine, Worn(w, me));
        foreach (var c in w.Characters.Values.Where(c => c.Alive && c.Id != me.Id && c.Sex.Length > 0))
        {
            Assert.True(Worn(w, c) != mine, $"{when}: {c.Name} ({c.Id}) wears the player's face {mine}");
            Assert.True(FaceCast.NameOf(Shown(w, c)) != mine, $"{when}: {c.Name} ({c.Id}) is shown with the player's face {mine}");
        }
    }

    // ---------------- the library ----------------

    [Fact]
    public void TheLibrary_IsWhatItsManifestSays_AndEveryFaceHasEveryAge()
    {
        using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "people.json")));
        var listed = d.RootElement.GetProperty("at").EnumerateObject().Select(p => p.Name + ".webp").ToHashSet();
        var files = Directory.GetFiles(Dir, "*.webp").Select(p => Path.GetFileName(p)!).ToHashSet();
        Assert.Equal(listed.OrderBy(x => x, StringComparer.Ordinal), files.OrderBy(x => x, StringComparer.Ordinal));   // every part listed is there, and nothing else is
        Assert.All(Book.All.SelectMany(f => f.Ages.Select(f.Url)), u => Assert.Contains(Path.GetFileName(u), files));
        // one set of genes at five ages (docs/ART_DIRECTION.md, "The modelled heads"): no face lacks an age, the Steppe's children included
        Assert.All(Book.All, f => Assert.True(FaceBook.Bands.All(f.Has), $"{f.Name} lacks an age"));
        // every face of the Reach is painted grown, and every pool of the Reach has three faces of each sex at least, told apart further by their hair (Looks)
        foreach (var a in Cat.OfTheReach)
            foreach (var sex in new[] { "male", "female" })
            {
                var pool = Book.Painted(sex, a.Id);
                Assert.True(pool.Count >= 3, $"{sex} {a.Id}: {pool.Count} faces");
                Assert.All(pool, f => Assert.True(new[] { "youth", "adult", "older", "elder" }.All(f.Has), $"{f.Name} lacks a grown age"));
                Assert.True(pool.Count(f => f.Has("child")) >= 3, $"{sex} {a.Id}: too few children painted");
            }
    }

    // ---------------- the ages ----------------

    [Fact]
    public void AnAge_IsShownByAPictureOfThatAge_NeverAGrownPersonAsAChild_NorAGrownWomanAsAGirl()
    {
        Assert.Null(FaceCast.Band(0, "male")); Assert.Null(FaceCast.Band(2, "female"));
        Assert.Equal("child", FaceCast.Band(3, "male")); Assert.Equal("child", FaceCast.Band(12, "female"));
        Assert.Equal("youth", FaceCast.Band(13, "female")); Assert.Equal("youth", FaceCast.Band(17, "female")); Assert.Equal("adult", FaceCast.Band(18, "female"));
        Assert.Equal("youth", FaceCast.Band(19, "male")); Assert.Equal("adult", FaceCast.Band(20, "male"));
        Assert.Equal("adult", FaceCast.Band(45, "female")); Assert.Equal("older", FaceCast.Band(46, "male")); Assert.Equal("elder", FaceCast.Band(62, "female"));
        // every pool, many people, every age: the picture is of the band of the age, or the stand-in where none was painted at it
        foreach (var f in Book.All.Select(f => (f.Sex, f.Ancestry)).Distinct())
            for (int i = 0; i < 60; i++)
                for (int age = 0; age <= 95; age += age < 22 ? 1 : 3)
                {
                    string id = $"test_{f.Ancestry}_{i}", band = FaceCast.Band(age, f.Sex) ?? "";
                    var url = FaceCast.Picture(null, null, Book, id, f.Sex, age, f.Ancestry);
                    if (age < FaceCast.Infant) { Assert.Null(url); continue; }
                    if (url == null) { Assert.True(band == "child" && Book.Painted(f.Sex, f.Ancestry).All(x => !x.Has("child")), $"{id} at {age}: no picture"); continue; }
                    Assert.EndsWith("_" + band + ".webp", url);
                    if (age >= DynastySystem.AgeOfMajority) Assert.DoesNotContain("_child", url);
                    if (f.Sex == "female" && age >= FaceCast.WomanGrown) Assert.DoesNotContain("_youth", url);
                    if (age < FaceCast.ChildUntil) Assert.EndsWith("_child.webp", url);
                }
    }

    [Fact]
    public void AnInfant_HasTheStandIn_AChildTheYoungestPainting_AndAChildNoGrownFace()
    {
        foreach (var f in Book.All)
            for (int age = 0; age < FaceCast.Infant; age++) Assert.Null(FaceCast.Picture(null, null, Book, "babe_" + f.Name, f.Sex, age, f.Ancestry));
        Assert.EndsWith("_child.webp", FaceCast.Picture(null, null, Book, "small_one", "female", FaceCast.Infant, "mediterranean"));
        Assert.EndsWith("_child.webp", FaceCast.Picture(null, null, Book, "a_khans_son", "male", 8, "steppe"));
        // a pool with no child in it gives a child the stand-in, not a youth's face
        Assert.Null(FaceCast.Picture(null, null, Without("child", f => f.StartsWith("mst")), "a_khans_son", "male", 8, "steppe"));
        Assert.EndsWith("_youth.webp", FaceCast.Picture(null, null, Book, "a_khans_son", "male", 15, "steppe"));
    }

    /// <summary>The library with an age taken from some of its faces.</summary>
    private static FaceBook Without(string band, Func<string, bool> faces)
    {
        var d = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Dir, "people.json")))!;
        foreach (var f in d["faces"]!.AsObject()) if (faces(f.Key)) { var ages = f.Value!["ages"]!.AsArray(); ages.Remove(ages.First(x => (string?)x == band)); }
        return FaceBook.Parse(d.ToJsonString());
    }

    [Fact]
    public void AFaceNotPaintedAtAnAge_LendsThatAgeAnotherOfItsPool_AndKeepsItsOwnPicturesAfter()
    {
        var book = Without("child", f => f == "maf2"); var pool = book.Painted("male", "african");
        string id = Enumerable.Range(0, 400).Select(i => "boy_" + i).First(x => FaceCast.Prefs(x, pool).First().Name == "maf2");
        var child = FaceCast.Picture(null, null, book, id, "male", 8, "african");
        Assert.NotNull(child); Assert.EndsWith("_child.webp", child); Assert.NotEqual("maf2", FaceCast.NameOf(child));
        Assert.Equal("img/people/maf2_youth.webp", FaceCast.Picture(null, null, book, id, "male", 15, "african"));
        Assert.Equal("img/people/maf2_adult.webp", FaceCast.Picture(null, null, book, id, "male", 30, "african"));
    }

    // ---------------- the player's face ----------------

    [Fact]
    public void NobodyAliveButThePlayer_WearsThePlayersFace_InEveryStart_SettledOrNot()
    {
        foreach (var s in Starts)
        {
            var (w, _) = Start(s, settle: false); NobodyElseWearsThePlayers(w, s + ", before the faces are settled");
            FaceCast.Settle(w, Cat, Book); NobodyElseWearsThePlayers(w, s);
        }
    }

    [Fact]
    public void AFaceChosenInTheCreator_IsTheOnlyOneOfItsKind()
    {
        foreach (var s in new[] { "the_old_lion", "the_circling_heir", "the_fallen_house" })
        {
            var (probe, _) = Start(s, settle: false); var me0 = probe.Protagonist!;
            int faces = Book.Pool(me0.Sex, Lineage.Of(probe, Cat, me0), me0.Id).Count;
            for (int k = 0; k < faces; k++)
            {
                var (w, _) = Start(s, settle: false); var me = w.Protagonist!;
                w.Cosmetics["look:" + me.Id] = new FaceSpec { Portrait = k }.Encode();   // as the creator writes it (CustomCharacter.Apply)
                FaceCast.Settle(w, Cat, Book);
                var pool = Book.Pool(me.Sex, Lineage.Of(w, Cat, me), me.Id);
                Assert.Equal(pool[k].Name, FaceCast.PlayerFace(w, Cat, Book)!.Name);
                Assert.Equal(pool[k].Name, w.Cosmetics[FaceCast.Key + me.Id]);   // written down: it holds if the library grows
                NobodyElseWearsThePlayers(w, $"{s}, face {k} chosen");
            }
        }
    }

    [Fact]
    public void WhenTheSeatPasses_TheNewHeadKeepsTheirFace_AndIsTheOnlyOneWithIt()
    {
        foreach (var s in new[] { "the_old_lion", "the_circling_heir" })
        {
            var (w, tc) = Start(s); var old = w.Protagonist!;
            var heir = DynastySystem.FindHeir(w, old); if (heir == null) continue;
            string theirs = Worn(w, heir), oldFace = Worn(w, old);
            Assert.NotEqual(oldFace, theirs);   // the heir, of the family, never wore the head's face
            var before = w.Characters.Values.Where(c => c.Alive && c.Id != old.Id && c.Sex.Length > 0).ToDictionary(c => c.Id, c => Worn(w, c));
            DynastySystem.Die(w, old.Id); Assert.Equal(heir.Id, w.ProtagonistId);
            FaceCast.Settle(w, Cat, Book);
            Assert.Equal(theirs, FaceCast.PlayerFace(w, Cat, Book)!.Name);
            NobodyElseWearsThePlayers(w, s + ", the seat passed");
            // nobody else's face changed but theirs who wore the new head's; the dead head keeps theirs, in grey
            foreach (var (id, face) in before.Where(x => x.Key != heir.Id))
                if (w.Char(id) is { Alive: true } c) Assert.True(face == theirs || Worn(w, c) == face, $"{s}: {c.Name}'s face changed when the seat passed, {face} to {Worn(w, c)}");
            Assert.Equal(oldFace, Worn(w, w.Char(old.Id)!));
            Assert.Equal(0, FaceCast.Settle(w, Cat, Book));   // settled: a second time writes nothing
        }
    }

    // ---------------- the people the player sees most ----------------

    [Fact]
    public void ThePeopleThePlayerSeesMost_EachHaveAFace_AsFarAsThePoolAllows()
    {
        foreach (var s in Starts)
        {
            var (w, _) = Start(s); var me = w.Protagonist!; string mine = Worn(w, me);
            var circle = FaceCast.Circle(w, Cat);
            Assert.Equal(me.Id, circle[0].Id);
            if (DynastySystem.Spouse(w, me) is { } spouse) Assert.Contains(circle, m => m.Id == spouse.Id && m.Group == FaceCast.Family);
            Assert.All(w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Id != me.Id), c => Assert.Contains(circle, m => m.Id == c.Id));
            Assert.All(w.House(me.HouseId)!.Court, r => Assert.Contains(circle, m => m.Id == (r.KinId.Length > 0 ? r.KinId : r.Id)));
            if (w.InAcademy) Assert.All(w.Academy!.Cohort.Where(id => w.Char(id) is { Alive: true, Sex.Length: > 0 }), id => Assert.Contains(circle, m => m.Id == id));   // the cadet's cohort
            foreach (var group in new[] { FaceCast.Family, FaceCast.Household, FaceCast.Rivals })
                foreach (var pool in circle.Where(m => m.Group == group).GroupBy(m => string.Join(",", Book.Pool(m.Sex, m.Ancestry, m.Id).Select(f => f.Name))))
                {
                    var faces = Book.Pool(pool.First().Sex, pool.First().Ancestry, pool.First().Id);
                    int open = faces.Count(f => f.Name != mine);
                    var worn = pool.Select(m => w.Cosmetics[FaceCast.Key + m.Id]).ToList();
                    Assert.DoesNotContain(mine, worn);
                    // within a group, no face is worn twice while another lies unworn
                    int most = worn.GroupBy(x => x).Max(g => g.Count()), least = worn.Distinct().Count() < open ? 0 : worn.GroupBy(x => x).Min(g => g.Count());
                    Assert.True(most - least <= 1, $"{s}, group {group}: {string.Join(" ", pool.Select(m => m.Id + "=" + w.Cosmetics[FaceCast.Key + m.Id]))}");
                }
            Assert.Equal(0, FaceCast.Settle(w, Cat, Book));
        }
    }

    [Fact]
    public void CommonsSwornToTheCourt_AreGivenFacesOfTheirOwn_ButOneOfTheWorldKeepsTheFaceSeen()
    {
        var (w, _) = Start("the_old_lion"); var house = w.House(w.Protagonist!.HouseId)!;
        // two commons hired in a later year whose dice give them one face: they were seen only as names in a list, so each has a face
        var byFace = Enumerable.Range(0, 3000).Select(i => "ret_probe" + i).GroupBy(id => { var pool = Book.Pool("female", "", id); return pool.Count == 0 ? "" : FaceCast.Prefs(id, pool).First().Name; }).First(g => g.Key.Length > 0 && g.Count() >= 2);
        var two = byFace.Take(2).ToList();
        foreach (var (id, role) in two.Zip(CourtSystem.Positions.Take(2))) house.Court.Add(new Retainer { Id = id, Role = role, Name = "Commoner " + id, Sex = "female", Age = 30, Since = w.Turn });
        FaceCast.Settle(w, Cat, Book);
        Assert.NotEqual(w.Cosmetics[FaceCast.Key + two[0]], w.Cosmetics[FaceCast.Key + two[1]]);
        // one of the world who joins the circle later (a new head of a house, say) keeps the face the player has seen
        var circle = FaceCast.Circle(w, Cat).Select(m => m.Id).ToHashSet();
        var stranger = w.LivingCharacters().First(c => c.HouseId != house.Id && c.Sex.Length > 0 && c.Age >= FaceCast.Infant && !circle.Contains(c.Id) && !w.Cosmetics.ContainsKey(FaceCast.Key + c.Id));
        string seen = Worn(w, stranger);
        w.Protagonist!.Life ??= new Life(); w.Protagonist.Life.Enemies[stranger.Id] = w.Turn;   // now they stand against the head
        FaceCast.Settle(w, Cat, Book);
        Assert.Contains(FaceCast.Circle(w, Cat), m => m.Id == stranger.Id);
        Assert.Equal(seen, w.Cosmetics[FaceCast.Key + stranger.Id]);
    }

    [Fact]
    public void NobodyOfTheFamily_IsAnotherOfThemTwice_InTheOldLion()
    {
        // Aurel and his house: four men and three women of one people, three faces a sex; who shares a face wears their hair another way
        var (w, _) = Start("the_old_lion"); var me = w.Protagonist!;
        var family = w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Age >= FaceCast.ChildUntil).ToList();
        Assert.True(family.Count >= 5);
        var seen = family.Select(c => Looks.Of(w, Cat, Book, c.Id, c.Sex, c.Age, Lineage.Of(w, Cat, c))!).ToList();
        Assert.Equal(seen.Count, seen.Select(l => l.Face + "|" + l.Hair).Distinct().Count());
        var corvin = w.Char("corvin_castellan")!;
        Assert.NotEqual(Worn(w, me), Worn(w, corvin));   // the son and heir never wears his father's face
    }

    [Fact]
    public void Faces_HoldFromYearToYear_AndChangeOnlyWithTheSeat()
    {
        var (w, tc) = Start("the_old_lion");
        var was = new Dictionary<string, string>(); var dead = new Dictionary<string, string>(); int passed = 0;
        void Read() { foreach (var c in w.Characters.Values.Where(c => c.Sex.Length > 0)) (c.Alive ? was : dead)[c.Id] = Worn(w, c); }
        Read();
        for (int year = 0; year < 24 && !w.IsDynastyDead; year++)
        {
            string head = w.ProtagonistId;
            if (year == 8 && passed == 0) DynastySystem.Die(w, head);   // the seat passes at least once in the run
            tc.EndTurn(); if (w.IsDynastyDead) break; tc.BeginTurn(); FaceCast.Settle(w, Cat, Book);
            bool seat = w.ProtagonistId != head; if (seat) passed++;
            string mine = Worn(w, w.Protagonist!);
            foreach (var c in w.Characters.Values.Where(c => c.Sex.Length > 0))
            {
                string now = Worn(w, c);
                if (!c.Alive && dead.TryGetValue(c.Id, out var gone)) Assert.Equal(gone, now);   // the dead keep their faces
                else if (c.Alive && was.TryGetValue(c.Id, out var before) && before != now)
                    Assert.True(seat && before == mine, $"year {w.Turn}: {c.Name}'s face changed, {before} to {now}{(seat ? ", the seat having passed" : "")}");
            }
            NobodyElseWearsThePlayers(w, "year " + w.Turn);
            Read();
        }
        Assert.True(w.Turn >= 10); Assert.True(passed >= 1);
    }

    // ---------------- the creator ----------------

    [Fact]
    public void TheCreatorsFamily_DoesNotWearTheFaceBeingChosen()
    {
        foreach (var (sex, anc) in new[] { ("female", "mediterranean"), ("male", "northern"), ("male", "african") })
        {
            var pool = Book.Painted(sex, anc);
            for (int k = 0; k < pool.Count; k++)
            {
                var self = FaceCast.Picture(null, null, Book, CharacterWorkshop.SelfId, sex, 30, anc, k);
                Assert.Equal(pool[k].Name, FaceCast.NameOf(self));
                foreach (var kin in Enumerable.Range(0, 40).Select(i => CharacterWorkshop.SelfId + (i % 2 == 0 ? "_child" : "_sib") + i))
                    foreach (int age in new[] { 5, 15, 30, 70 })
                        Assert.NotEqual(pool[k].Name, FaceCast.NameOf(FaceCast.Picture(null, null, Book, kin, sex, age, anc, avoid: self)));
            }
        }
    }

    /// <summary>In the written stories, whoever the player has seen keeps their face and their colouring: only the grey, how the hair is worn and the picture
    /// of their age change, and the grey only ever comes in (the price trend, 2026-12-24: a man grey in year 2 and dark in year 4).</summary>
    [Theory]
    [InlineData("the_borrowed_name")] [InlineData("the_long_command")] [InlineData("the_loving_cup")] [InlineData("nine_days_at_the_gallows")]
    public void Nobody_in_a_story_changes_their_face_or_grows_younger(string start)
    {
        var (w, tc) = Start(start); var before = new Dictionary<string, Appearance>(StringComparer.Ordinal); var wrong = new List<string>();
        for (int y = 0; y < 5; y++)
        {
            foreach (var c in w.LivingCharacters().Where(c => c.Age >= FaceCast.ManGrown && c.Flags.Any(f => f.StartsWith(CampaignSystem.CastPrefix, StringComparison.Ordinal))).OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                var now = Looks.Of(w, Cat, Book, c.Id, c.Sex, c.Age, Lineage.Of(w, Cat, c)); if (now == null) continue;
                if (before.TryGetValue(c.Id, out var was) && (was.Face != now.Face || was.Hue != now.Hue || was.Tone != now.Tone || now.Grey < was.Grey))
                    wrong.Add($"{c.Name}, {c.Age}, year {w.Turn}: {was.Face} {was.Hue} {was.Tone} {was.Hair} {was.Grey} -> {now.Face} {now.Hue} {now.Tone} {now.Hair} {now.Grey}");
                before[c.Id] = now;
            }
            // in year 2 the lead marries the daughter of the other house, as the buyer's did
            if (y == 1 && start == "the_borrowed_name") CourtshipSystem.Wed(w, w.Protagonist!, w.Char("marrow_isaura")!, CourtshipSystem.Love);
            foreach (var item in tc.Briefing.ToList()) if (!item.Resolved && tc.Offer(item).FirstOrDefault(o => o.Available) is { } open) tc.Resolve(item, open.Choice.Id);
            tc.EndTurn(); tc.BeginTurn(); FaceCast.Settle(w, Cat, Book);
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
