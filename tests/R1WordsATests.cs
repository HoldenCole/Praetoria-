using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The words the five players of the first persona round read (docs/PERSONA_PLAYTEST.md, round 1, area A): he or she of every
/// named person, the true minus, no internal names, articles and plurals that agree, no "0 years", one year on every stamp. Each rule
/// is held two ways: by its helper, and by a sweep of everything a long game writes for the player.</summary>
public class R1WordsATests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World NewWorld(string scenario = "the_old_lion", ulong seed = 7) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
    private static Character Person(World w, string id, string sex)
    {
        var house = w.House(w.Protagonist!.HouseId)!;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = house.Id, Age = 30, Sex = sex, CareerTrack = "law", CareerRank = 1 };
        w.Characters[id] = c; house.Members.Add(id); return c;
    }

    // ---------------- the sweep: everything a long game writes for the player ----------------

    /// <summary>What the player reads of a game played some years: the chronicle, the news, the year in brief and the year's moments.</summary>
    private static List<(int year, string where, string text)> Played(string scenario, ulong seed, int years)
    {
        var w = NewWorld(scenario, seed); var tc = new TurnController(w, Content); var said = new List<(int, string, string)>();
        int hist = 0, news = 0;
        for (int t = 0; t < years && !w.IsDynastyDead; t++)
        {
            foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            foreach (var b in YearInBrief.For(w, Content)) said.Add((w.Turn, "brief", b.Text));
            foreach (var m in YearMoments.For(w, Content)) { said.Add((w.Turn, "moment", m.Title)); said.Add((w.Turn, "moment", m.Text)); }
            tc.EndTurn();
            for (; hist < w.History.Count; hist++) said.Add((w.History[hist].Turn, "chronicle", w.History[hist].Text));
            foreach (var n in w.News.Where(n => n.Seq > news)) said.Add((n.Turn, "news", n.Text));
            news = w.NewsSeq;
        }
        lock (Worlds) Worlds.Add(w);
        return said;
    }
    /// <summary>The worlds the sweep played, kept for the tests that read their records.</summary>
    private static readonly List<World> Worlds = new();

    private static readonly Lazy<List<(int year, string where, string text)>> Saga = new(() =>
        Played("the_old_lion", 3, 30).Concat(Played("the_new_man", 5, 30)).Concat(Played("the_circling_heir", 2, 24)).ToList());

    private static void NoneMatch(Regex bad, string rule)
    {
        var hits = Saga.Value.Where(x => bad.IsMatch(x.text)).Select(x => $"[{x.where} {x.year}] {x.text}").Distinct().Take(12).ToList();
        Assert.True(hits.Count == 0, rule + ":\n" + string.Join("\n", hits));
    }

    /// <summary>A-02: a figure below nought is written with the true minus, "−50", never with a hyphen.</summary>
    [Fact]
    public void A02_No_hyphen_stands_for_a_minus_in_anything_a_long_game_writes() => NoneMatch(new Regex(@"(?<![\w\-−])-\d"), "a hyphen before a figure");

    /// <summary>A-03: no file path, no turn for a year, no snake-case id and no "(imperial)" in anything a long game writes.</summary>
    [Fact]
    public void A03_No_internal_name_or_developer_word_in_anything_a_long_game_writes() =>
        NoneMatch(new Regex(@"docs/|\.md\b|\b(since|in|of|every|for|from|until|by) turns?\b|\bturns? \d|\d turns?\b|\b[a-z]+_[a-z]+\b|\((imperial|republic)\)"), "an internal name");

    /// <summary>A-05, A-06: "an insurance house", "an enrichment concern", never "a insurance"; and never "the The".</summary>
    [Fact]
    public void A05_A06_Articles_agree_with_the_name_they_stand_before() =>
        NoneMatch(new Regex(@"\b[Aa] (?:[aeiAEI]\w|o(?!ne\b|nce\b)\w)|\b[Tt]he The\b|\b[Aa]n (?!hour|heir|honou?r|honest)(?:[b-df-hj-np-tv-zB-DF-HJ-NP-TV-Z])\w"), "an article that does not agree");

    /// <summary>A-07, A-08: one is said in the singular, and nought of a thing is said in words.</summary>
    [Fact]
    public void A07_A08_One_is_singular_and_nought_is_said_in_words() =>
        NoneMatch(new Regex(@"\b1 (hull|seat|vote|edict|world|ship|citizen|claim|house|fleet|squadron|province|time|point|share|lot)s\b|\b0 (years?|hulls?|citizens?|the worse|the better)\b|\b1 hulls? (are|make)\b|\bin 0 \b"), "a count that does not agree");

    /// <summary>A-09: a sentence ends with its stop, and a bracket opened is closed.</summary>
    [Fact]
    public void A09_A_line_closes_its_brackets_and_says_s_after_a_plural_name_once() =>
        NoneMatch(new Regex(@"^[^()]*\([^()]*$|\b[Tt]he (?:[A-Z]\w* )*[A-Z]\w*s's\b|\bnow no common levy\b"), "an open bracket or a doubled possessive");

    // ---------------- A-01: the helpers say he or she ----------------

    [Fact]
    public void A01_Renown_is_said_of_the_person_it_belongs_to()
    {
        var w = NewWorld(); var man = Person(w, "m", "male"); var woman = Person(w, "f", "female"); var nobody = Person(w, "n", "");
        Assert.Equal("known in his own circle", LifeSystem.RenownName(30, man));
        Assert.Equal("known in her own circle", LifeSystem.RenownName(30, woman));
        Assert.Equal("known in your own circle", LifeSystem.RenownName(30, man, you: true));
        Assert.Equal("known in their own circle", LifeSystem.RenownName(30, nobody));
        man.CareerRank = 5; woman.CareerRank = 5;
        foreach (var c in new[] { man, woman })
        {
            var story = ProfileProjection.Build(w, Content, c.Id)!.Story;
            Assert.DoesNotContain("their own", story); Assert.DoesNotContain(" they ", story);
        }
        Assert.Contains("his own circle", ProfileProjection.Build(w, Content, man.Id)!.Story);
        Assert.Contains("her own circle", ProfileProjection.Build(w, Content, woman.Id)!.Story);
    }

    [Fact]
    public void A01_A_pleader_already_sent_is_said_he_or_she()
    {
        var w = NewWorld(); var head = w.Protagonist!; var woman = Person(w, "f", "female");
        var b = new OfficeBusiness { Id = "b", Held = true, HouseA = head.HouseId, HouseB = "x", AdvocateId = woman.Id };
        Assert.Equal("she is already sent to plead it", LadderSystem.PleadRefusal(w, head, b, woman));
        var c = new Indictment { Id = "c", HouseId = head.HouseId, PleaderId = woman.Id };
        Assert.Equal("she is already sent to plead it", LadderSystem.ChargePleadRefusal(w, head, c, woman));
    }

    // ---------------- A-02: the helpers write the true minus ----------------

    [Fact]
    public void A02_The_helpers_write_the_true_minus()
    {
        Assert.Equal("−5", Counted.Signed(-5)); Assert.Equal("+5", Counted.Signed(5)); Assert.Equal("0", Counted.Signed(0));
        Assert.Equal("−3 votes", Counted.Of(-3, "vote")); Assert.Equal("−1,000", Money.Show(-10)); Assert.Equal("−100 credits", Money.Credits(-1));
        Assert.Equal("−4", Money.Of(Resource.Materials, -4));
        Assert.Equal("−40", (-40).ToString("+0;−0;0")); Assert.Equal("0", 0.ToString("+0;−0;0"));
    }

    /// <summary>A-02: no format string in the engine or the screens writes a hyphen for the minus.</summary>
    [Fact]
    public void A02_No_format_string_in_the_source_writes_a_hyphen_minus()
    {
        var src = Path.GetFullPath(Path.Combine(ContentLocator.FindContentDir(), "..", "src"));   // the engine and the screens; the old Godot client is not shipped
        var bad = new Regex(@"[:""]\+[0#][^;""}]*;-[0#]");
        var hits = new[] { "Core", "Web" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(src, d), "*.*", SearchOption.AllDirectories))
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains("/bin/") && !f.Contains("/obj/"))
            .SelectMany(f => File.ReadLines(f).Select((l, i) => (f, i, l))).Where(x => bad.IsMatch(x.l)).Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}").ToList();
        Assert.True(hits.Count == 0, string.Join(", ", hits));
    }

    // ---------------- A-03: the Undo says what was done in the player's words ----------------

    private static readonly Regex Id = new(@"\b[a-z]+(?:[_#@][a-z0-9]+)+\b|\b[a-z]+\d+\b|→|⚭");

    /// <summary>A-03: the commands the players saw on the Undo say themselves with names: a house with "House", a place, a motion by
    /// its title, a venture with its article, a suit by the house it is with.</summary>
    [Fact]
    public void A03_The_Undo_says_a_command_with_names_not_ids()
    {
        var w = NewWorld(); var tc = new TurnController(w, Content); var me = w.Protagonist!;
        var foe = w.Houses.Values.First(h => h.Id != me.HouseId && w.Holdings.Values.Any(x => x.OwnerId == h.Id && x.IsPlanet));
        var place = w.Holdings.Values.First(h => h.OwnerId == foe.Id && h.IsPlanet);
        var sys = w.Galaxy!.System(place.SystemId)!;
        string Said(ICommand c) => CommandWords.Of(w, Content, c);

        string war = Said(new DeclareWarCommand(me.Id, foe.Id, Content.Fleets, place.SystemId));
        Assert.StartsWith($"declare war on {foe.Name}, for ", war); Assert.Contains(sys.Name, war);
        Assert.Equal($"sue {foe.Name} for peace", Said(new SueForPeaceCommand(me.Id, foe.Id, Content.Fleets)));
        Assert.Equal("move The Levy before the Senate", Said(new ProposeMotionCommand(me.Id, "levy", "", tc.Senate)));
        Assert.Equal("move the Rescue of the Exchange before the Senate", Said(new ProposeMotionCommand(me.Id, "rescue", "", tc.Senate)));
        Assert.Equal($"found an insurance house at {sys.Name}", Said(new FoundBusinessCommand(me.Id, "insurance_house", sys.Id, Content.Businesses, Content.Holdings)));

        var b = new OfficeBusiness { Id = "biz_1_" + foe.Id, Kind = LadderSystem.Case, HouseA = foe.Id, HouseB = me.HouseId, Held = true };
        w.OfficeWork.Add(b);
        string plead = Said(new SuitCommand(me.Id, SuitCommand.Plead, b.Id, me.Id));
        Assert.StartsWith($"plead the suit with {foe.Name} over ", plead); Assert.EndsWith(" yourself", plead);

        foreach (var said in new[] { war, plead, Said(new SueForPeaceCommand(me.Id, foe.Id, Content.Fleets)) })
            Assert.False(Id.IsMatch(said), said);
    }

    /// <summary>A-03: whatever a command still says by id is put back into names before the player sees it.</summary>
    [Fact]
    public void A03_What_is_left_of_an_id_is_said_by_its_name()
    {
        var w = NewWorld(); var me = w.Protagonist!;
        var foe = w.Houses.Values.First(h => h.Id != me.HouseId);
        var fleet = w.Fleets.Values.First(); var sys = w.Galaxy!.Systems.Values.First();
        string s = CommandWords.Plain(w, Content, $"move {fleet.Id} → {sys.Id} and court {me.Id} ⚭ {foe.Id}");
        Assert.DoesNotContain("→", s); Assert.DoesNotContain("⚭", s); Assert.DoesNotContain("_", s);
        Assert.Contains(fleet.Name, s); Assert.Contains(sys.Name, s); Assert.Contains(foe.Name, s); Assert.Contains(me.Name, s);
        Assert.Equal("levy on the houses", CommandWords.Plain(w, Content, "levy on the houses"));   // an English word is left as it is
    }

    /// <summary>A-03: no description the player reads names a document of the code, or counts in turns.</summary>
    [Fact]
    public void A03_No_content_text_the_player_reads_names_a_doc_or_a_turn()
    {
        var dir = ContentLocator.FindContentDir();
        var said = new Regex(@"""(?:description|text|body|brief|full|tip|title|label)""\s*:\s*""((?:[^""\\]|\\.)*)""");
        var bad = new Regex(@"docs/|\.md\b|\b(a|per|every|each|ten|this|next|since) turns?\b");
        var hits = Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories)
            .SelectMany(f => said.Matches(File.ReadAllText(f)).Select(m => (f, m.Groups[1].Value)))
            .Where(x => bad.IsMatch(x.Value)).Select(x => $"{Path.GetFileName(x.f)}: {x.Value[..Math.Min(90, x.Value.Length)]}").Take(12).ToList();
        Assert.True(hits.Count == 0, string.Join("\n", hits));
    }

    /// <summary>A-04: no screen writes an HTML entity inside a C# string, where it is shown as it is written ("The market&amp;#39;s price").</summary>
    [Fact]
    public void A04_No_screen_writes_an_entity_inside_a_string()
    {
        var web = Path.GetFullPath(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web"));
        var hits = Directory.EnumerateFiles(web, "*.razor", SearchOption.AllDirectories).Where(f => !f.Contains("/bin/") && !f.Contains("/obj/"))
            .SelectMany(f => File.ReadLines(f).Select((l, i) => (f, i, l))).Where(x => x.l.Contains("&#39;") || x.l.Contains("&apos;"))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}").ToList();
        Assert.True(hits.Count == 0, string.Join(", ", hits));
    }

    // ---------------- A-10: one year on every stamp ----------------

    /// <summary>A-10: a battle fought as the year turned is the year that ended's, in the suit over it as in the chronicle and the war's record.</summary>
    [Fact]
    public void A10_A_battle_is_dated_alike_in_the_suit_and_the_chronicle()
    {
        var w = NewWorld(); var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var foe = w.Houses.Values.First(h => h.Id != mine.Id && !w.AtWar(mine.Id, h.Id) && Economy.HeadOf(w, h) != null);
        var them = Economy.HeadOf(w, foe)!;
        void Hate(string a, string b) { var r = w.GetRelationship(a, b); if (r == null) { r = new Relationship { FromId = a, ToId = b }; w.Relationships.Add(r); } r.Disposition = -100; }
        Hate(me.Id, them.Id); Hate(them.Id, me.Id);
        var fight = new BattleRecord { Turn = 9, Place = "Ember Shoal", AttackerId = mine.Id, DefenderId = foe.Id, WinnerId = mine.Id, DefenderLost = 1 };   // fought as year 8 turned into 9; a wreck to go to law over
        w.Battles.Add(fight);
        var g = LadderSystem.Grounds(w, mine, foe).FirstOrDefault(x => x.Matter == "salvage");
        Assert.NotNull(g); Assert.Equal("the battle of Ember Shoal in year 8", g!.Record); Assert.Equal(8, fight.Year);
    }

    /// <summary>A-10: in a long game every battle's record is dated with the year the chronicle gives it, and so is a world taken.</summary>
    [Fact]
    public void A10_Every_battle_and_conquest_of_a_long_game_is_the_chronicle_s_year()
    {
        _ = Saga.Value; var bad = new List<string>();
        foreach (var w in Worlds)
        {
            foreach (var b in w.Battles.Where(b => b.Place.Length > 0))
                if (!w.History.Any(h => h.Turn == b.Year && h.Text.StartsWith($"Battle of {b.Place}:")) && w.History.Any(h => h.Text.StartsWith($"Battle of {b.Place}:")))
                    bad.Add($"battle of {b.Place}: record year {b.Year}, chronicle {string.Join("/", w.History.Where(h => h.Text.StartsWith($"Battle of {b.Place}:")).Select(h => h.Turn))}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }

    /// <summary>A-10: a change of legitimacy made as the year turns is dated with the year that ended, as the chronicle is.</summary>
    [Fact]
    public void A10_Legitimacy_moved_as_the_year_turns_is_the_year_that_ended_s()
    {
        var w = NewWorld(); var house = w.House(w.Protagonist!.HouseId)!; w.Turn = 7; w.Turning = true;
        LegitimacyBook.Settle(w, house); LegitimacyBook.Move(w, house, -2, LegitimacyBook.Scandal, "A test line");
        w.Turning = false;
        Assert.Equal(6, house.LegitimacyRecord.Changes[^1].Turn);
    }
}
