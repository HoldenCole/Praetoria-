using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The QA pass that played The Old Lion for twelve years and photographed every window: what it found said twice, said wrong, or
/// laid out so it could not be read, each as the rule that keeps it right.</summary>
public class QaYear12Tests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static string Web(params string[] parts) => File.ReadAllText(Path.Combine(new[] { ContentLocator.FindContentDir(), "..", "src", "Web" }.Concat(parts).ToArray()));
    private static (TurnController tc, World w, Character me, House mine) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }
    /// <summary>The Lion's Fleet with another of the house as its admiral and the player as its captain, as the head held it in year 12.</summary>
    private static (Fleet lion, Character admiral) FlagCaptain(World w, Character me, House mine)
    {
        var lion = w.Fleets["fleet_castellan"];
        var admiral = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Id != me.Id && c.Age >= DynastySystem.AgeOfMajority).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        foreach (var f in w.Fleets.Values) { if (f.AdmiralId == me.Id) f.AdmiralId = ""; if (f.CaptainId == me.Id) f.CaptainId = ""; }
        lion.AdmiralId = admiral.Id; lion.CaptainId = me.Id;
        return (lion, admiral);
    }

    // ---------------- the Worlds list: figures and their words that can be read ----------------

    [Fact]
    public void A_worlds_row_puts_each_figures_word_under_it_in_a_column_wide_enough_for_prosperity()
    {
        // the cells say "100 loyalty", "75 prosperity", "375M citizens"; side by side in 52px columns they ran under the next icon
        string css = Web("wwwroot", "css", "win", "worlds.css");
        Assert.Contains(".ww-cells .ui-cell .fw { flex: 0 0 100%;", css);
        Assert.Contains(".ww-cells .ui-cell { flex-wrap: wrap;", css);
        foreach (Match m in Regex.Matches(css, @"\.ww-cells \{ (?:display: grid; )?grid-template-columns: ([^;]+);"))
        {
            var cols = m.Groups[1].Value.Split(' ').Select(x => double.Parse(x.Replace("rem", ""), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.True(cols[0] >= 3.4667, m.Value);          // "loyalty" and "100" with its glyph
            Assert.True(cols[1] >= 4.2667, m.Value);          // "prosperity", the widest word
            if (cols.Count > 2) Assert.True(cols[2] >= 4.2667, m.Value);   // "375M" with its glyph, and "citizens"
        }
    }

    public static IEnumerable<object[]> Sheets() => StylesheetTests.Sheets();

    [Theory]
    [MemberData(nameof(Sheets))]
    public void No_sheet_writes_a_dash_into_the_page(string sheet)
    {
        // an empty world's cell read "–", against the house rule; a mark the sheet draws is text the player reads too
        string text = Web(new[] { "wwwroot", "css" }.Concat(sheet.Split('/')).ToArray());
        foreach (Match m in Regex.Matches(text, @"content:\s*(""[^""]*""|'[^']*')"))
        {
            string said = m.Groups[1].Value;
            Assert.False(said.Contains('–') || said.Contains('—') || said.Contains("\\2013") || said.Contains("\\2014"), $"{sheet}: {m.Value}");
        }
    }

    // ---------------- You: the skills counted as listed; the turning-points box beside its words ----------------

    [Fact]
    public void The_skills_heading_counts_every_skill_the_list_shows()
    {
        string src = Web("Components", "LearningPanel.razor");
        Assert.Contains("<Section Title=\"Skills\" Count=\"@rows.Count.ToString()\"", src);
        Assert.DoesNotContain("rows.Count(r => r.level > 0)", src);
    }

    [Fact]
    public void The_turning_points_box_stands_beside_its_words_in_their_own_case()
    {
        // the global label stacks its children and sets them in capitals (app.css); the toggle undoes both
        string css = Web("wwwroot", "css", "win", "you.css");
        var rule = Regex.Match(css, @"\.you-turning \{[^}]*\}").Value;
        Assert.Contains("flex-direction: row", rule); Assert.Contains("text-transform: none", rule); Assert.Contains("align-items: center", rule);
        // every other label that wraps a checkbox is the shared Check, whose class does the same
        Assert.Matches(@"\.ui-check \{[^}]*flex-direction: row[^}]*\}", Web("wwwroot", "css", "app.css"));
        Assert.Matches(@"\.ui-check \{[^}]*text-transform: none[^}]*\}", Web("wwwroot", "css", "app.css"));
    }

    // ---------------- the career and the ambition agree on what a command is ----------------

    [Fact]
    public void A_flag_captains_years_are_called_a_captaincy_on_the_ladder_and_the_ambition_says_whose_fleet_it_is()
    {
        var (_, w, me, mine) = Start(); var (lion, admiral) = FlagCaptain(w, me, mine);
        me.CareerTrack = "military"; me.CareerRank = 3; me.Age = LadderSystem.AgeFor(5); me.Flags.Remove(LifeSystem.RetiredChar); me.Ambition = "command_a_fleet";
        if (me.Life != null) me.Life.Deeds.RemoveAll(d => d.Kind == "victory");
        w.WorldCounters[LadderSystem.ServedKey(me.Id, 3)] = 2;
        Assert.True(LadderSystem.InCommand(w, me));                                // the years count toward the next step, as a command's do
        Assert.Equal("as a fleet's captain", LadderSystem.YearsAs(w, me));
        var needs = LadderSystem.NextStep(w, Content.Careers, me);
        var years = Assert.Single(needs, n => n.Need.StartsWith(Counted.Years(LadderSystem.ServedYears)));
        Assert.Equal($"{Counted.Years(LadderSystem.ServedYears)} as a fleet's captain at this rank", years.Need);
        Assert.Equal($"2 of {LadderSystem.ServedYears}; the age of {LadderSystem.AgeFor(4)} reached", years.Have);
        // the ambition does not count a captaincy as a command, and says so, naming the fleet and its admiral
        var aim = OwnAim.For(w, me)!;
        Assert.StartsWith($"You command no fleet: you are captain of {lion.Name}, under its admiral, {admiral.Name}.", aim.Stands);
        Assert.False(aim.Had);
        // the step the years give is written down as what it was
        w.WorldCounters[LadderSystem.ServedKey(me.Id, 3)] = LadderSystem.ServedYears - 1;
        LadderSystem.CommandYear(w, Content.Careers);
        Assert.Equal(4, me.CareerRank);
        Assert.Contains(me.Life!.Deeds, d => d.Text == $"Went up a step after {Counted.Years(LadderSystem.ServedYears)} as a fleet's captain.");
        Assert.Contains(w.History, h => h.Text.Contains($"has had {Counted.Years(LadderSystem.ServedYears)} as a fleet's captain"));
        // an admiral's years are still a command
        lion.CaptainId = ""; lion.AdmiralId = me.Id;
        Assert.Equal("in command", LadderSystem.YearsAs(w, me));
        Assert.Contains(LadderSystem.NextStep(w, Content.Careers, me), n => n.Need == $"{Counted.Years(LadderSystem.ServedYears)} in command at this rank");
    }

    [Fact]
    public void What_the_next_step_has_so_far_holds_no_bracket_of_its_own()
    {
        // the You window puts each road's progress in brackets: "(2 of 4, and the age of 46 (you are 48))" nested one in the other
        var (_, w, me, mine) = Start(); FlagCaptain(w, me, mine); me.CareerTrack = "military"; me.Flags.Remove(LifeSystem.RetiredChar);
        foreach (var (rank, age) in new[] { (3, LadderSystem.AgeFor(5)), (3, LadderSystem.AgeFor(3) + 1), (2, LadderSystem.AgeFor(1)) })
        {
            me.CareerRank = rank; me.Age = age; LadderSystem.WonInCommand(w, me);
            foreach (var n in LadderSystem.NextStep(w, Content.Careers, me)) { Assert.DoesNotContain("(", n.Have); Assert.DoesNotContain(")", n.Have); }
            Assert.DoesNotContain("((", LadderSystem.NextStepSays(w, Content.Careers, me)); Assert.DoesNotContain("))", LadderSystem.NextStepSays(w, Content.Careers, me));
        }
        Assert.Equal("the age of 34, and you are 30", LadderSystem.AgeSays(34, 30));
        Assert.Equal("the age of 46 reached", LadderSystem.AgeSays(46, 48));
    }

    // ---------------- the General tab: the forecast, the crews, the gate ----------------

    [Fact]
    public void The_forecast_says_who_would_stand_aside_only_when_some_are_left_over()
    {
        var (tc, w, me, mine) = Start(); R1FleetsJTests.TheSonCommands(w);
        var g = CaesarSystem.GeneralOf(w, mine)!; Assert.NotNull(g);
        int pool = w.Houses.Values.Count(h => !World.Outsider(h.Id) && h.Id != mine.Id && PolitySystem.InReach(w, h.Id));
        string Line() => tc.Caesar.ForecastSays(w, mine, g.Name);
        int Aside() { var (a, b) = tc.Caesar.Forecast(w, mine); return pool - a.Count - b.Count; }
        // every head thinks the worst of the general's house: every house takes a side, the few the general's faction carries and the rest
        // for the Senate, and nobody is left to stand aside (as in the QA's game: 14 and 15 of the 29)
        var head = Economy.HeadOf(w, mine)!;
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && Economy.HeadOf(w, h) is not null)) w.Relationship(Economy.HeadOf(w, h)!.Id, head.Id).Disposition = -100;
        Assert.Equal(0, Aside());
        var (forG, forS) = tc.Caesar.Forecast(w, mine);
        Assert.StartsWith($"If the house took up arms against the Senate today, {Counted.Houses(forG.Count)} would declare for {g.Name} and {forS.Count} for the Senate", Line());
        Assert.EndsWith(forG.Count > 0 ? ")." : "for the Senate.", Line());
        Assert.DoesNotContain("aside", Line()); Assert.DoesNotContain("The rest", Line());
        // one house whose head is torn stands aside, and is counted
        var torn = w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != RegionSystem.CapitalHolder(w)?.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) is not null)
            .OrderBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault(h =>
            {
                for (int d = -100; d <= 100; d += 5)
                {
                    w.Relationship(Economy.HeadOf(w, h)!.Id, head.Id).Disposition = d;
                    if (!tc.Caesar.Sides(w, mine, g, forecast: true).ContainsKey(h.Id)) return true;
                }
                w.Relationship(Economy.HeadOf(w, h)!.Id, head.Id).Disposition = -100; return false;
            });
        Assert.NotNull(torn);
        Assert.True(Aside() > 0);
        Assert.EndsWith($". {Counted.Houses(Aside())} would stand aside.", Line());
        // the panel says the line the engine makes, and the crews' word only when some follow
        string src = Web("Components", "CaesarPanel.razor");
        Assert.Contains("cz.ForecastSays(w, house, who)", src); Assert.DoesNotContain("The rest would stand aside", src);
        Assert.Contains("(hulls > 0 ? \"It is \" + general.Name + \"'s name the crews know. \" : \"\")", src);
    }

    [Fact]
    public void The_loved_gate_says_no_triumph_to_one_who_has_none_and_a_second_to_one_who_has_one()
    {
        var (_, w, me, mine) = Start(); R1FleetsJTests.TheSonCommands(w);
        var g = CaesarSystem.GeneralOf(w, mine)!; g.Skills["charisma"] = 0; g.Skills["oratory"] = 0; g.Flags.Remove(FleetSystem.AchillesFlag);
        string Loved() => CaesarSystem.Gates(w, mine).Single(x => x.name == "Loved").says;
        w.WorldCounters.Remove(CaesarSystem.TriumphKey(g.Id));
        Assert.Contains("no name the Reach has given, no triumph, and", Loved()); Assert.DoesNotContain("second triumph", Loved());
        w.WorldCounters[CaesarSystem.TriumphKey(g.Id)] = 1;
        Assert.Contains("no name the Reach has given, not a second triumph, and", Loved());
    }

    // ---------------- Military: the nations' state whole, the service said once, one scale of regard ----------------

    [Fact]
    public void A_nations_state_wraps_rather_than_being_cut_short()
    {
        string css = Web("wwwroot", "css", "win", "military.css");
        var sub = Regex.Match(css, @"\.mn-sub \{[^}]*\}").Value;
        Assert.DoesNotContain("text-overflow", sub); Assert.DoesNotContain("nowrap", sub);
        Assert.Contains("white-space: nowrap", Regex.Match(css, @"\.mn-status \{[^}]*\}").Value);   // "Raiding" is never split
    }

    [Fact]
    public void The_service_tab_says_once_that_nobody_commands_by_service()
    {
        string src = Web("Components", "ServicePanel.razor");
        Assert.Contains("Nobody of your house commands a fleet it does not own", src);   // the lede
        Assert.DoesNotContain("Nobody of your house commands a fleet by service.", src);
    }

    [Fact]
    public void What_a_fleets_house_thinks_of_you_is_worded_on_the_one_scale_the_relations_tab_sorts_by()
    {
        // −16 was "neutral" on the Near tab and among "those who think ill of you" on the You window: both now read the Regard scale, where
        // any figure below nought is a cold word
        string mil = Web("Components", "MilitaryScreen.razor");
        Assert.Contains("$\"{Regard.Word(regard)}, {Signed(regard)}\"", mil);
        Assert.DoesNotContain("neutral, ", mil); Assert.DoesNotContain("regard <= -30", mil); Assert.DoesNotContain("regard >= 30", mil);
        Assert.Equal("cool", Regard.Word(-16)); Assert.Equal("down", Regard.Tone(-16));
        for (int d = -100; d <= 100; d++) Assert.Equal(d < 0, Regard.Word(d) is "leaning against you" or "cool" or "hostile" or "an enemy");
        string you = Web("Components", "CharacterScreen.razor");
        Assert.Contains("x.Disposition < 0", you); Assert.Contains("Regard.Tone(t.Disposition)", you);
    }

    // ---------------- the family list: the post beside the rank ----------------

    [Fact]
    public void A_child_in_the_family_list_shows_the_post_beside_the_rank()
    {
        var (_, w, me, mine) = Start();
        var lion = w.Fleets["fleet_castellan"];
        var child = w.LivingCharacters().Where(k => (k.MotherId == me.Id || k.FatherId == me.Id) && k.Age >= DynastySystem.AgeOfMajority).OrderBy(k => k.Id, StringComparer.Ordinal).First();
        foreach (var f in w.Fleets.Values.Where(f => f.CaptainId == child.Id)) f.CaptainId = "";
        child.CareerTrack = "military"; child.CareerRank = 0; lion.AdmiralId = child.Id;
        foreach (var o in w.Offices.Where(o => o.CharacterId == child.Id).ToList()) w.Offices.Remove(o);
        foreach (var m in w.Magistrates.Where(m => m.CharacterId == child.Id).ToList()) w.Magistrates.Remove(m);
        foreach (var h in w.Holdings.Values.Where(h => h.GovernorId == child.Id)) h.GovernorId = "";
        mine.Duties.RemoveAll(d => d.HolderId == child.Id);
        string cadet = Content.Careers.RankName("military", 0, w.Era)!;
        Assert.Equal($"{cadet}, admiral of {lion.Name}", Finder.RankAndPost(w, Content, child));
        lion.AdmiralId = ""; lion.CaptainId = child.Id;
        Assert.Equal($"{cadet}, captain of {lion.Name}", Finder.RankAndPost(w, Content, child));
        lion.CaptainId = "";
        Assert.Equal(cadet, Finder.RankAndPost(w, Content, child));
        Assert.Contains("Finder.RankAndPost(w, c, k)", Web("Components", "CharacterScreen.razor"));
    }
}
