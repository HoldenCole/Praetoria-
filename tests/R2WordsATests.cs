using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2, brief A (the words): a named person is he or she wherever a refusal or a tooltip speaks of them;
/// a signed figure carries the true minus and never "+−"; every line of the chronicle, the news and the year in brief ends with a full
/// stop; no "its the", "The The" or "The Host of The"; a gain in a label is "(+N credits)"; the dead enemy is named; the founding is
/// dated the year it was made; the service is named; a house of no past has its own line, not an old one.</summary>
public class R2WordsATests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc) Start(string scenario, ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        return (w, new TurnController(w, Content));
    }
    private static void AnswerAll(TurnController tc, IEnumerable<BriefingItem> items) { foreach (var i in items) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id); }
    private static Character Person(World w, string id, string sex, string houseId, int age = 40)
    {
        var c = new Character { Id = id, Name = (sex == "female" ? "Test Livia " : "Test Marcus ") + id, Sex = sex, Age = age, HouseId = houseId };
        w.Characters[c.Id] = c; w.House(houseId)?.Members.Add(c.Id); return c;
    }

    // ---------------------------------------------------------------- the soak: signs, stops, articles

    /// <summary>Three starts, fifteen years each: no line of the chronicle, the news, the year in brief or a motion's ground says "+−" or a
    /// hyphen for a minus; every chronicle, news and brief line ends with a full stop (or a question, a cry, a colon or a closing quote after
    /// one); no " ," and no full stop run into a word; no "its the", "your the", "'s The", "The The", and no fleet "of The".</summary>
    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_risen_officer")]
    public void TheYearsLines_AreSignedStoppedAndArticledRightly(string scenario)
    {
        var (w, tc) = Start(scenario); var reports = tc.BeginTurn(); var lines = new List<(string where, string text)>();
        for (int y = 0; y < 15 && !w.IsDynastyDead; y++)
        {
            AnswerAll(tc, reports); tc.EndTurn(); if (w.IsDynastyDead) break; reports = tc.BeginTurn();
            foreach (var l in YearInBrief.For(w, Content)) lines.Add(("brief", l.Text));
            foreach (var m in w.Motions) if (tc.Senate.Ground(w, m) is { Length: > 0 } g) lines.Add(("ground", g));
        }
        foreach (var h in w.History) lines.Add(("chronicle", h.Text));
        foreach (var n in w.News) lines.Add(("news", n.Text));
        Assert.NotEmpty(lines);
        var minusAsHyphen = new Regex(@"(^|[\s(])-\d");
        var runOn = new Regex(@"\.[a-z]");
        foreach (var (where, text) in lines)
        {
            Assert.False(text.Contains("+−") || text.Contains("+-"), $"{scenario} {where}: {text}");
            Assert.False(minusAsHyphen.IsMatch(text), $"{scenario} {where}, a hyphen for a minus: {text}");
            Assert.False(text.Contains(" ,"), $"{scenario} {where}, a space before a comma: {text}");
            Assert.False(runOn.IsMatch(text), $"{scenario} {where}, a stop run into a word: {text}");
            foreach (var bad in new[] { "its the ", "its The ", "your the ", "your The ", "'s The ", "The The ", "the The " })
                Assert.False(text.Contains(bad, StringComparison.Ordinal), $"{scenario} {where}, \"{bad.Trim()}\": {text}");
            if (where != "ground") Assert.True(Counted.Stop(text) == text, $"{scenario} {where}, no full stop: {text}");
        }
        foreach (var f in w.Fleets.Values) Assert.False(f.Name.Contains(" of The ", StringComparison.Ordinal), $"{scenario}: the fleet \"{f.Name}\"");
    }

    // ---------------------------------------------------------------- A-01, A-02: he or she

    [Fact]
    public void A01_TheStewardsOrders_AndTheChildsTip_SayHeOrShe()
    {
        var w = TestContent.ThreeCadetWorld(); string house = w.Protagonist!.HouseId;
        var her = Person(w, "steward_her", "female", house); var him = Person(w, "steward_him", "male", house);
        Assert.Equal("As she judges", HouseholdSystem.FavourName("", her));
        Assert.Equal("As he judges", HouseholdSystem.FavourName("", him));
        Assert.Equal("As they judge", HouseholdSystem.FavourName(""));
        var girl = Person(w, "girl", "female", house, 8);
        string tip = HouseholdWords.Tip("foster", girl);
        Assert.Contains("While she is away no knife can find her", tip); Assert.DoesNotContain("they", tip.Split('.')[0]);
        Assert.Contains("Brought home before his time", HouseholdWords.Tip("recall", Person(w, "boy", "male", house, 9)));
        // and the sex-string overloads the screens use for a retainer
        Assert.Equal("she", Pronoun.He("female")); Assert.Equal("He", Pronoun.HeCap("male")); Assert.Equal("her", Pronoun.His("female")); Assert.Equal("is", Pronoun.Is("female"));
        Assert.Equal("stays", Pronoun.Verb("female", "stay", "stays"));
        // Says: the player is "you", anyone else he or she with the verb agreeing
        Assert.Equal("you are", Pronoun.Says(w, w.Protagonist!, "are", "is")); Assert.Equal("she is", Pronoun.Says(w, her, "are", "is"));
    }

    [Fact]
    public void A02_ARivalsSuit_IsHers_NeverHerIs()
    {
        var (w, _) = Start("the_old_lion"); string house = w.Protagonist!.HouseId; string other = w.Houses.Keys.Where(h => h != house && !World.Outsider(h)).OrderBy(h => h, StringComparer.Ordinal).First();
        var target = Person(w, "target_m", "male", other, 24); var rival = Person(w, "rival_f", "female", other, 25);
        var c = new Courtship { Id = "c_test", SuitorId = w.ProtagonistId, TargetId = target.Id, RivalId = rival.Id, RivalStanding = 99 };
        string says = CourtshipSystem.RivalSays(w, c);
        Assert.Contains("Her suit stands at 99", says); Assert.Contains("hers is ahead", says); Assert.Contains("hers is accepted", says);
        Assert.DoesNotContain("her is", says);
    }

    // ---------------------------------------------------------------- A-03, A-04: the true minus, and gains marked as gains

    [Fact]
    public void A04_ASumChip_IsSignedWithTheTrueMinus_AndGreenOnlyForAGain()
    {
        var loss = StakeItem.Sum("venture", "credits", -3, "A year", " a year"); var gain = StakeItem.Sum("venture", "credits", 8, "A year", " a year");
        Assert.Equal("−300 a year", loss.Figure); Assert.False(loss.Good);
        Assert.Equal("+800 a year", gain.Figure); Assert.True(gain.Good);
        Assert.Equal("−45", Regard.Signed(-45)); Assert.Equal("−7", Counted.Figure(-7)); Assert.Equal("+7", Counted.Signed(7));
    }

    /// <summary>A choice's label that names a sum of credits says a cost as "(N credits)" and a gain as "(+N credits)", and the sum is the
    /// one the choice moves (the persona loop, round 2, A-04: "Sign every one again (200 credits)" was a gain of 200).</summary>
    [Fact]
    public void A04_ACreditLabel_SaysACostBare_AndAGainWithItsPlus()
    {
        var sum = new Regex(@"\((\+?)([0-9][0-9,]*) credits\)"); int seen = 0;
        foreach (var e in Content.Events)
        {
            if (Content.Text(e.Id) is not { } text) continue;
            foreach (var ch in e.Choices)
            {
                if (!text.Choices.TryGetValue(ch.Id, out var label) || sum.Match(label) is not { Success: true } m) continue;
                seen++;
                int n = int.Parse(m.Groups[2].Value.Replace(",", "")), hundreds = n / Money.PerUnit;
                var moves = ch.Effects.OfType<AdjustResourceEffect>().Where(x => x.ResourceKey == "credits" && x.Role == "self").Select(x => x.Delta).ToList();   // the label is the player's; what another house pays it is not (the Fallen House's road, 2026-12-16)
                Assert.True(moves.Count > 0, $"{e.Id}/{ch.Id}: \"{label}\" names a sum the choice does not move");
                int want = m.Groups[1].Value == "+" ? hundreds : -hundreds;
                Assert.True(moves.All(d => d == want), $"{e.Id}/{ch.Id}: \"{label}\" against a move of {string.Join(", ", moves)}");
            }
        }
        Assert.True(seen > 20);
    }

    // ---------------------------------------------------------------- A-01: the dead enemy, named

    [Fact]
    public void A01_TheEnemyIsDead_NamesTheEnemy_AndIsNotDrawnWithoutOne()
    {
        var (w, _) = Start("the_old_lion"); var me = w.Protagonist!;
        var foe = w.LivingCharacters().Where(c => c.HouseId != me.HouseId && c.Age >= 30).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        var def = Content.Events.First(e => e.Id == "the_enemy_is_dead");
        foe.Alive = false; w.WorldFlags.Add(LifeSystem.EnemyDiedFlag);
        Assert.Null(Binder.TryBind(def, w, TestContent.Rng()));   // no death marked: nobody to name
        w.WorldFlags.Add(LifeSystem.EnemyDiedFlag + ":" + foe.Id);
        var binding = Binder.TryBind(def, w, TestContent.Rng()); Assert.NotNull(binding);
        Assert.True(binding!.TryGet("dead", out var dead)); Assert.Equal(foe.Id, dead);
        string body = TextRenderer.Substitute(Content.Text(def.Id)!.Body, new EvalContext(w, binding, TestContent.Rng(), Content));
        Assert.Contains($"{foe.Name} is dead", body); Assert.Contains($"arranged against {Pronoun.Him(foe)}.", body); Assert.DoesNotContain("them", body);
    }

    // ---------------------------------------------------------------- A-06 to A-09, A-11: the article and the stop

    [Fact]
    public void A06_A11_TheArticleAndTheStop_AreSaidOnce()
    {
        Assert.Equal("Patronage Office", Counted.Bare("The Patronage Office")); Assert.Equal("granary", Counted.Bare("the granary")); Assert.Equal("Anvil", Counted.Bare("Anvil"));
        Assert.Equal("the Cinder Gate", Counted.Mid("The Cinder Gate")); Assert.Equal("Brandt", Counted.Mid("Brandt"));
        Assert.Equal("The Anvil", Counted.The("The Anvil")); Assert.Equal("the Anvil", Counted.The("Anvil"));
        Assert.Equal("It is done.", Counted.Stop("It is done")); Assert.Equal("It is done.", Counted.Stop("It is done."));
        Assert.Equal("Is it done?", Counted.Stop("Is it done?")); Assert.Equal("He said \"go.\"", Counted.Stop("He said \"go.\""));
        Assert.Equal("Laws (2):", Counted.Stop("Laws (2):"));
        var w = TestContent.ThreeCadetWorld(); w.Log("The house takes stock"); w.Tell("info", "Nothing stirs", "");
        Assert.Equal("The house takes stock.", w.History[^1].Text); Assert.Equal("Nothing stirs.", w.News[^1].Text);
    }

    [Fact]
    public void A10_ARushThatCostsNothing_SaysSo_AndAWorkDoneNextYearIsNotSped()
    {
        Assert.Contains("at no more for the haste", ProjectSystem.RushSays(0)); Assert.DoesNotContain("0 credits", ProjectSystem.RushSays(0));
        Assert.Contains("300 credits more for the haste", ProjectSystem.RushSays(3));
        Assert.DoesNotContain("next year done next year", ProjectSystem.DoneNextYear);
    }

    // ---------------------------------------------------------------- A-12, A-17: the marks said as lines

    [Fact]
    public void A17_AMark_IsALine_WedToHerName_AndTheChairHeld()
    {
        var (w, _) = Start("the_old_lion"); var me = w.Protagonist!;
        Assert.Equal("has held the Speaker's chair", Marks.Label(AmbitionSystem.HeldPrefix + "speaker", me, w: w));
        Assert.Equal("has held the senior consulship", Marks.Label(AmbitionSystem.HeldPrefix + "consul_senior", me, w: w));
        Assert.StartsWith("Has held the Speaker's chair.", Marks.Tip(AmbitionSystem.HeldPrefix + "speaker", me));
        if (DynastySystem.Spouse(w, me) is { } spouse) Assert.Equal("wed to " + spouse.Name, Marks.Label("wed", me, w: w));
        Assert.Equal("wed", Marks.Label("wed", me));   // with no world to read the marriage from, the bare word
    }

    // ---------------------------------------------------------------- A-14: the service named

    [Fact]
    public void A14_TheServiceToken_NamesTheService_ByTheEra()
    {
        var w = TestContent.ThreeCadetWorld(); var self = w.Char("self")!; self.CareerTrack = "military";
        var ctx = new EvalContext(w, new Binding("self"), TestContent.Rng(), Content);
        Assert.Equal("the Navy", TextRenderer.Substitute("{self.service}", ctx));
        self.CareerTrack = ""; Assert.Equal("a service", TextRenderer.Substitute("{self.service}", ctx));
        Assert.Contains("service", TextRenderer.Fields);
        Assert.Contains("on the rolls of {kid.service}, a service that neither", Content.Text("a_life_of_their_own")!.Body);
    }

    // ---------------------------------------------------------------- A-15: the year a founding is dated, the rows' capitals

    /// <summary>A venture built over years is written in the chronicle the year it is founded, with when it opens, and its opening writes
    /// no second line dated the later year.</summary>
    [Fact]
    public void A15_AFounding_IsDatedTheYearItWasMade_NotTheYearItOpens()
    {
        var (w, tc) = Start("the_old_lion"); tc.BeginTurn(); var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        house.Treasury.Credits += 2000; house.Treasury.Materials += 500; house.Treasury.Manpower += 500; house.Treasury.Influence += 50;
        var ctx = new CommandContext(w, TestContent.Rng());
        var order = Content.Businesses.Defs.Where(d => d.BuildTurns >= 2)
            .SelectMany(d => w.Galaxy!.Systems.Values.OrderBy(s => s.Id, StringComparer.Ordinal).Select(s => new FoundBusinessCommand(me.Id, d.Id, s.Id, Content.Businesses, Content.Holdings, Content.Titles)))
            .FirstOrDefault(c => c.Refusal(ctx) == null);
        Assert.NotNull(order);
        int year = w.YearOfRecord, before = w.History.Count;
        Assert.True(new CommandExecutor().TryExecute(order!, ctx));
        var line = Assert.Single(w.History.Skip(before), h => h.Text.Contains(" founded "));
        Assert.Equal(year, line.Turn); Assert.Contains(", to open in ", line.Text); Assert.EndsWith("years.", line.Text);
        int written = w.History.Count(h => h.Text.Contains(" founded "));
        for (int i = 0; i < 4 && w.Projects.Count(p => p.OwnerId == house.Id && p.Kind == Project.Venture) > 0; i++) ProjectSystem.Tick(w, Content.Holdings, Content.Businesses);
        Assert.Empty(w.Projects.Where(p => p.OwnerId == house.Id && p.Kind == Project.Venture));
        Assert.Equal(written, w.History.Count(h => h.Text.Contains(" founded ")));   // the opening writes no second founding
    }

    [Fact]
    public void A15_AWorkRising_IsARowWithACapital_AndTheWaitWasTold()
    {
        var w = TestContent.ThreeCadetWorld(); string house = w.Protagonist!.HouseId;
        w.Projects.Add(new Project { Id = "p_cap", OwnerId = house, Kind = Project.Building, Name = "a commodity warehouse at Anvil's Reach", TargetId = "nowhere", TurnsLeft = 2 });
        Assert.Equal("A commodity warehouse at Anvil's Reach", Outline.Rising(w, house).Single(r => r.Id == "p_cap").Name);
        Assert.Equal("join the Greywater Remnant", "join " + Counted.Mid("The Greywater Remnant"));
    }

    // ---------------------------------------------------------------- A-05, A-16, A-19: the content's words

    [Fact]
    public void A05_A16_A19_TheContentsWords_AreTheReachsOwn()
    {
        Assert.Equal("The corn dole", Content.Policies.Local.Law("dole")!.Name);   // not the proverb word for word (A-19)
        var naming = Content.Events.First(e => e.Id == "the_naming_of_a_child").Choice("a_name_of_your_line")!;
        string log = naming.Effects.OfType<LogEffect>().Single().Text;
        Assert.DoesNotContain("old line", log); Assert.Contains("{self.house}'s own line", log);   // a house made this game has no old line (A-16)
        string growth = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "galaxy", "growth.json"));
        Assert.DoesNotContain("Parson", growth); Assert.Contains("Pedlar's Light", growth);   // no churchman's name on the map (A-05)
    }

    /// <summary>A save made before the map's rename keeps its world, under the new name (RetiredContent).</summary>
    [Fact]
    public void A05_AnOldSavesParsonsLight_IsPedlarsLight()
    {
        var (w, _) = Start("the_old_lion"); var sys = w.Galaxy!.Systems.Values.OrderBy(s => s.Id, StringComparer.Ordinal).First(); sys.Name = "Parson's Light";
        RetiredContent.Apply(w, Content);
        Assert.Equal("Pedlar's Light", sys.Name);
    }
}
