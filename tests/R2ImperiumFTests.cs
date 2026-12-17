using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Progression;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 2, area F: the Imperium, in both ways it becomes one. The Imperial Court start (an Imperium from
/// year 1, played twenty years) and a Republic the player ended by marching on the capital (the war gamer's road, then five years). Each
/// item's test names its id.</summary>
public class R2ImperiumFTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    /// <summary>The court start, as a player opens it.</summary>
    internal static (TurnController tc, World w, Character me, House mine) Court(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_imperial_court"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }

    /// <summary>A Republic game in which the player has crossed the line: the general's fleet of fourteen hulls, devoted, a grievance, the
    /// march begun. Nothing of the year after has been played.</summary>
    internal static (TurnController tc, World w, Character me, House mine, Fleet legion) Crossed(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; me.Age = Math.Min(me.Age, 40);
        var at = w.HoldingsOf(mine.Id).FirstOrDefault(x => x.IsPlanet)?.SystemId ?? w.Galaxy!.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        foreach (var other in w.Fleets.Values.Where(x => x.AdmiralId == me.Id)) other.AdmiralId = "";
        var f = new Fleet { Id = "legion_" + me.Id, Name = "The Greywater Remnant", OwnerId = mine.Id, SystemId = at, HomeSystemId = at, Strength = 14, AdmiralId = me.Id, DevotedTo = me.Id, Devotion = 80 };
        w.Fleets[f.Id] = f;
        w.WorldCounters[FleetSystem.ValourKey(me.Id)] = 5; me.Flags.Add(FleetSystem.AchillesFlag); me.CareerTrack = "military"; me.CareerRank = Math.Max(me.CareerRank, 3);
        tc.Caesar.TriumphVoted(w, mine, null, passed: false);                                       // the cause
        Assert.True(tc.Executor.TryExecute(new CaesarCommand(me.Id, CaesarCommand.Cross, "", tc.Caesar), new CommandContext(w, TestContent.Rng())));
        return (tc, w, me, mine, f);
    }

    /// <summary>The march carried through: the capital's orbit held until the Republic ends with the player's house on the throne.</summary>
    internal static (TurnController tc, World w, Character me, House mine, Fleet legion) Seized(int seed = 7)
    {
        var (tc, w, me, mine, f) = Crossed(seed);
        string cap = w.Galaxy!.Capital;
        for (int y = 0; y < 4 && !w.IsImperium; y++)
        {
            foreach (var x in w.Fleets.Values.Where(x => x.OwnerId != mine.Id && (x.SystemId == cap || x.DestinationId == cap)).ToList()) w.Fleets.Remove(x.Id);   // the Senate's side does not come in time
            f.SystemId = cap; f.DestinationId = ""; f.Strength = 14;
            Year(tc);
        }
        Assert.True(w.IsImperium); Assert.Equal(Title.Emperor, mine.Title);
        return (tc, w, me, mine, f);
    }

    /// <summary>A year played: every report answered with its first open choice, then the year ended and the next begun.</summary>
    internal static void Year(TurnController tc)
    {
        foreach (var item in tc.Briefing.Where(b => !b.Resolved).ToList())
            foreach (var c in item.Fired.Def.Choices) if (tc.Resolve(item, c.Id)) break;
        tc.EndTurn(); tc.BeginTurn();
    }

    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());
    private static void Pools(World w, Character c) { var p = w.PoolsFor(c.Id); p.Influence = 10; p.Agents = 5; p.Treasury = 5; }
    private static Character Monarch(World w) => ImperialCourt.Monarch(w)!;
    private static FiredEvent Fire(World w, string id, params (string role, Character c)[] roles)
    {
        var b = new Binding(w.ProtagonistId); foreach (var (r, c) in roles) b = b.With(r, c.Id);
        return new FiredEvent(Content.Event(id)!, b);
    }
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s); Assert.DoesNotMatch(@"\(-\d", s);
    }

    // ---------------- the court start, twenty years ----------------

    [Fact]
    public void Court_TwentyYears_TheCourtIsALife_AndTheRepublicsMachineryStaysAway()
    {
        // seed 8: under seed 7 the throne now passes in year 5 to a child of two (the Emperor dead at 65, the Empress in battle at 31),
        // and a child on the throne keeps no court for a dozen years: a true history, but not the one this test reads
        var (tc, w, me, mine) = Court(8);
        me.Ambition = "master_the_senate";
        var court = new HashSet<string>(StringComparer.Ordinal) { ImperialCourt.AudienceId, ImperialCourt.CommissionId, ImperialCourt.RivalId, ImperialCourt.ConsortId, ImperialCourt.PetitionId, ImperialCourt.ListId };
        var tales = new HashSet<string>(StringComparer.Ordinal) { ImperialCourt.RivalId, ImperialCourt.ConsortId, ImperialCourt.PetitionId };
        var heard = new List<string>();
        // the throne thinks well of the player's head: an audience, then a place, as the regard climbs (F-01)
        RegardBook.Set(w, Monarch(w).Id, me.Id, 20, RegardBook.Court);
        for (int y = 0; y < 20 && me.Alive && w.Protagonist?.Id == me.Id; y++)
        {
            heard.AddRange(tc.Briefing.Select(b => b.Fired.Def.Id).Where(court.Contains));
            // from the fifth year the player keeps the throne's favour, whoever reigns (a monarch may die in twenty years, F-06)
            if (y >= 4 && ImperialCourt.Monarch(w) is { } m && ImperialCourt.Regard(w, me) < 30) RegardBook.Set(w, m.Id, me.Id, 35, RegardBook.Court);
            Year(tc);
            // F-09: the throne holds the offices and elects nobody: no consul sits, and no card says one was elected
            Assert.DoesNotContain(w.Offices, o => Content.Offices.Def(o.OfficeId)?.Elected == true);
            Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Kind == YearMoments.Consul);
            // F-02: no Act on a law of elections is moved where none is held
            var dormant = w.Motions.Where(x => x.Open && SenateActs.ElectionLaws.Contains(x.LawId)).ToList();
            Assert.True(dormant.Count == 0, string.Join("; ", dormant.Select(x => $"year {y}: {x.Kind} on {x.LawId} ({x.LawOption}) by {x.ProposerHouseId}, moved in year {x.ProposedTurn}")));
            // F-10: the Senate grants no powers and commissions nobody under a throne
            Assert.DoesNotContain(w.Motions, x => x.Open && x.Kind is "emergency" or "for_life" or "commission");
            foreach (var line in YearInBrief.For(w, Content)) Plain(line.Text);
        }
        Assert.Contains(ImperialCourt.AudienceId, heard);
        Assert.Contains(ImperialCourt.CommissionId, heard);
        Assert.True(heard.Count(tales.Contains) <= ImperialCourt.TalesALife, string.Join(", ", heard));
        Assert.True(ImperialCourt.PlaceOf(w, me) >= 1, string.Join(", ", heard));
        // F-02: the aim is the court's ladder, and it moves
        var aim = OwnAim.For(w, me)!;
        Assert.Contains("court", aim.Stands); Assert.DoesNotContain("quaestor", aim.Stands + aim.Next); Assert.True(aim.Progress >= ImperialCourt.Ladder[0].At, aim.Stands);
    }

    // ---------------- F-01: the court's reports ----------------

    [Fact]
    public void F01_ACourtReport_IsDrawnByTheCourtAlone_NeverByTheDeck()
    {
        var (tc, w, me, _) = Court();
        RegardBook.Set(w, Monarch(w).Id, me.Id, 15, RegardBook.Court);
        w.WorldFlags.Add(ImperialCourt.AudienceFlag);
        // the deck binds none of a court report's roles, so a game with no court draws no dice for them
        Assert.DoesNotContain(tc.Engine.GatherEligible(w), e => ImperialCourt.Reports.Contains(e.def.Id));
        var heard = tc.Engine.DrawMoment(w, new HashSet<string>(StringComparer.Ordinal) { ImperialCourt.AudienceFlag }, Array.Empty<string>());
        Assert.Equal(ImperialCourt.AudienceId, heard?.Def.Id);
    }

    [Fact]
    public void F01_AnAudience_ThenACommission_AsTheThronesRegardClimbs()
    {
        var (tc, w, me, _) = Court();
        var monarch = Monarch(w);
        RegardBook.Set(w, monarch.Id, me.Id, 5, RegardBook.Court);
        Assert.Null(ImperialCourt.Check(w) is ImperialCourt.AudienceFlag ? "audience" : null);
        RegardBook.Set(w, monarch.Id, me.Id, 15, RegardBook.Court);
        Assert.Equal(ImperialCourt.AudienceFlag, ImperialCourt.Check(w));
        ImperialCourt.Drawn(w, ImperialCourt.AudienceFlag, true);
        // heard by the turn of the year as a report
        RegardBook.Set(w, monarch.Id, me.Id, 15, RegardBook.Court);
        tc.EndTurn(); tc.BeginTurn();
        Assert.Contains(tc.Briefing, b => b.Fired.Def.Id == ImperialCourt.AudienceId);
        var audience = tc.Briefing.First(b => b.Fired.Def.Id == ImperialCourt.AudienceId);
        Assert.True(tc.Resolve(audience, "ask_nothing"));
        // once heard, the next report at 25 is the commission, and taking it gives the first place at court
        RegardBook.Set(w, monarch.Id, me.Id, 30, RegardBook.Court);
        Assert.Equal(ImperialCourt.CommissionFlag, ImperialCourt.Check(w));
        var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
        var f = Fire(w, ImperialCourt.CommissionId, ("sovereign", monarch));
        Assert.True(engine.IsChoiceAvailable(f, w, "take_the_place"));
        engine.Resolve(f, w, "take_the_place");
        Assert.Equal(1, ImperialCourt.PlaceOf(w, me));
        Assert.Contains("council", ImperialCourt.PlaceName(w, me, 1));
        Assert.Contains(w.News, n => n.Text.Contains("Emperor, gives you a seat on the Emperor's council"));   // "gives" the first seat, "names" a later one; and the comma after the style (round 3)
    }

    [Fact]
    public void F01_TheThroneThanksOrIsAngered_ByTheVoteOnItsOwnMotion()
    {
        var (_, w, me, mine) = Court();
        var monarch = Monarch(w); int before = Opinion.Of(w, monarch, me);
        var m = new Motion { Id = "m_throne", Kind = "censure", ProposerHouseId = monarch.HouseId, TargetId = "valmont", Said = "Censure House Valmont" };
        m.Votes[mine.Id] = 1;
        ImperialCourt.Voted(w, m, mine.Id, cast: true, close: false);
        Assert.Equal(before + ImperialCourt.ThanksRegard, Opinion.Of(w, monarch, me));
        Assert.Contains(w.News, n => n.Text.Contains("thanks you for your vote"));
        m.Votes[mine.Id] = -1;
        ImperialCourt.Voted(w, m, mine.Id, cast: true, close: true);
        Assert.Equal(before + ImperialCourt.ThanksRegard + ImperialCourt.AngerRegard * 3 / 2, Opinion.Of(w, monarch, me));
        Assert.Contains(w.News, n => n.Text.Contains("is angered"));
    }

    [Fact]
    public void F01_ARankUnderTheThrone_IsTheMonarchsGift_AndTheCardNamesTheGiver()
    {
        var (_, w, me, mine) = Court();
        var monarch = Monarch(w);
        ImperialCourt.Granted(w, mine);
        Assert.Equal(monarch.Id, ImperialCourt.Giver(w, mine.Id, w.Turn)?.Id);
        Assert.Null(ImperialCourt.Giver(w, "valmont", w.Turn));
    }

    // ---------------- F-02: the court's ladder in place of the Republic's ----------------

    [Fact]
    public void F02_MasterTheSenate_UnderAThrone_IsRiseAtCourt_WithTheRegardEachPlaceNeeds()
    {
        var (tc, w, me, _) = Court();
        me.Ambition = "master_the_senate";
        Assert.Equal("Rise at Court", AmbitionSystem.NameIn(w, "master_the_senate", "Master the Senate"));
        var aim = OwnAim.For(w, me)!;
        Assert.Contains("a seat on the Emperor's council", aim.Stands);
        Assert.Contains("+25", aim.Stands);
        Assert.DoesNotContain("quaestor", aim.Stands + aim.Next);
        Assert.Equal(ImperialCourt.Rise(w, me), AmbitionSystem.SenateRise(w, me));
        Assert.Contains("Rise at the Emperor's court", Goals.For(tc, Content)!.Title);
        Assert.Contains(Goals.For(tc, Content)!.Steps, s => s.Text == "Win a place at court");
        // a law on elections is dormant under the throne
        Pools(w, me);
        var canvass = new ProposeMotionCommand(me.Id, "act", "", tc.Senate, lawId: "canvassing", optionId: "strict");
        Assert.Contains("dormant under the throne", canvass.Refusal(Ctx(w)) ?? "");
    }

    // ---------------- F-03: the Emperor, the Empress ----------------

    [Fact]
    public void F03_TheThroneIsShownFirst_AsEmperorOrEmpress_AndTheTreasurersAreNoOffice()
    {
        var (tc, w, me, _) = Court();
        var monarch = Monarch(w);
        Assert.StartsWith("Emperor, ", ImperialCourt.Station(w, monarch, "Judge"));
        Assert.Equal($"{monarch.Name}, Emperor", ImperialCourt.Styled(w, monarch));
        var livia = w.Characters.Values.First(c => c.Name == "Livia Aurelian");
        Assert.Equal("Empress", Pronoun.Monarch(livia));
        Assert.Equal("Grand Intendant", Content.Careers.RankName("stewardship", 4, World.EraImperium));
        var page = CourtProjection.Build(tc, Content).Connections.First(c => c.Id == monarch.Id);
        Assert.StartsWith("Emperor", page.Detail);
        // the token for a role's style
        var ctx = new EvalContext(w, new Binding(me.Id).With("sovereign", monarch.Id), TestContent.Rng(), Content);
        Assert.Equal("The Emperor", TextRenderer.Substitute("The {sovereign.monarch}", ctx));
    }

    // ---------------- F-04: how the Republic became an Imperium ----------------

    [Fact]
    public void F04_TheGlossaryAndTheLecture_TellHowTheThroneCame()
    {
        var (_, w, _, _) = Court();
        var imperium = Content.Academy.Glossary.Single(t => t.Id == "the_imperium");
        Assert.Contains("Gaius Aurelian", imperium.Means); Assert.Contains("proscribed", imperium.Means);
        Assert.Contains(Content.Academy.Glossary, t => t.Id == "the_emperor");
        Assert.Contains("The throne you plead before is twenty years old", w.Came);
        Assert.Null(ImperialCourt.History(w));   // the court's throne is older than the game: the glossary tells it as written
        Assert.Equal(imperium.Means, ImperialCourt.Means(w, imperium.Id, imperium.Means));
        foreach (var t in Content.Academy.Glossary.Where(t => t.Id is "the_imperium" or "the_emperor")) { Plain(t.Means); Assert.DoesNotContain("god", t.Means, StringComparison.OrdinalIgnoreCase); }
    }

    [Fact]
    public void F04_InAGameWhereThePlayerTookTheThrone_TheGlossaryReadsTheThronesRecord()
    {
        var (_, w, me, mine, _) = Seized();
        string history = ImperialCourt.History(w)!;
        Assert.Contains($"In year {w.Counter(ThroneSystem.SinceKey)}", history);
        Assert.Contains(me.Name, history); Assert.Contains(mine.Name, history);
        Assert.Contains("marched on the capital", history);
        var lesson = Content.Academy.Lessons.Single(l => l.Id == "the_senate");
        var (_, paras) = AcademyCatalog.Read(lesson, true);
        Assert.Equal(history, ImperialCourt.Lecture(w, lesson.Id, paras)[0]);
        Assert.Equal(history, ImperialCourt.Means(w, "the_imperium", "as written"));
        Plain(history);
    }

    // ---------------- F-05: proscriptions in play ----------------

    [Fact]
    public void F05_AProscription_IsOnTheHousesPage_NamesItsPeople_AndBringsANameToYourGate()
    {
        var (_, w, me, mine) = Court();
        var throne = ThroneSystem.Emperor(w)!; var valmont = w.House("valmont")!;
        var friend = w.LivingCharacters().First(c => c.HouseId == valmont.Id && c.Age >= DynastySystem.AgeOfMajority && Economy.HeadOf(w, valmont)?.Id != c.Id || c.HouseId == valmont.Id && c.Age >= DynastySystem.AgeOfMajority);
        RegardBook.Set(w, me.Id, friend.Id, 40, RegardBook.Court);
        ImperialCourt.Proscribed(w, valmont, throne, Monarch(w));
        Assert.Equal($"Proscribed by the throne in year {w.Turn}", ImperialCourt.ProscribedSays(w, valmont.Id));
        var told = w.News.Last(n => n.Text.Contains("The lists against House Valmont"));
        Assert.Contains("The list names", told.Text); Assert.Contains(friend.Name, told.Text);
        Assert.Equal("senate", told.Target);
        // the report: a friend's name on the list, at the gate
        Assert.Equal(ImperialCourt.ListFlag, ImperialCourt.Check(w));
        var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
        var f = Fire(w, ImperialCourt.ListId, ("sovereign", Monarch(w)), ("fugitive", friend));
        foreach (var choice in new[] { "shelter_them", "hand_them_over" }) Assert.True(engine.IsChoiceAvailable(f, w, choice), choice);
        engine.Resolve(f, w, "shelter_them");
        Assert.True(w.WorldCounters.ContainsKey("court_hidden_ally:" + friend.Id));
    }

    // ---------------- F-06: the new reign ----------------

    [Fact]
    public void F06_TheMonarchDies_AndTheNewReignIsACard_NamingTheHeir()
    {
        var (tc, w, me, _) = Court();
        var old = Monarch(w);
        RegardBook.Set(w, old.Id, me.Id, 30, RegardBook.Court);
        tc.EndTurn(); tc.BeginTurn();
        DynastySystem.Die(w, old.Id, "of age");
        tc.EndTurn(); tc.BeginTurn();
        var now = Monarch(w);
        Assert.NotEqual(old.Id, now.Id);
        var card = YearMoments.For(w, Content).SingleOrDefault(x => x.Kind == YearMoments.Reign);
        Assert.NotNull(card);
        Assert.Contains(now.Name, card!.Title); Assert.Contains(Pronoun.Monarch(now), card.Title);
        Assert.Contains("thinks", card.Text); Plain(card.Text);
        // one death, one card: the reign's card tells it, and its line knows whom the old monarch knew (the Institute playthrough, 2026-12-16)
        Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Kind == YearMoments.Fallen && x.Key == "fallen:" + old.Id);
        Assert.DoesNotContain("has ever heard your name", card.Why);
    }

    [Fact]
    public void F06_TheHeirYouMarried_TakesTheThrone_AndTheCardIsTheConsorts_WithNoAudienceToAsk()
    {
        // the Institute playthrough of 2026-12-17: the player married the Emperor's heir; the reign's card had her "not yet made up her mind"
        // about her own husband, and the next year opened the throne room on "Cassian Thorne, her consort, stands at her shoulder", to him
        var (tc, w, me, _) = Court();
        var old = Monarch(w); var heir = DynastySystem.FindHeir(w, old)!;
        foreach (var m0 in w.Marriages.Where(m => m.Has(me.Id) || m.Has(heir.Id)).ToList()) foreach (var id in new[] { m0.A, m0.B }) if (id != me.Id && id != heir.Id && w.Char(id) is { } sp) sp.Alive = false;
        w.Marriages.RemoveAll(m => m.Has(me.Id) || m.Has(heir.Id));
        CourtshipSystem.Wed(w, me, heir, CourtshipSystem.Arranged, log: false);
        tc.EndTurn(); tc.BeginTurn();
        DynastySystem.Die(w, old.Id, "of age");
        tc.EndTurn(); tc.BeginTurn();
        Assert.Equal(heir.Id, Monarch(w).Id);
        var card = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Reign);
        Assert.Contains("with you as her consort", card.Text); Assert.DoesNotContain($"with {me.Name}", card.Text);
        Assert.Equal("Stand at her shoulder", card.Button);
        Assert.Single(card.Around, f => f.Id == me.Id); Assert.Contains("consort", card.Around.Single(f => f.Id == me.Id).Says);
        Assert.Contains("is your wife, and the throne is hers now", card.Why); Assert.DoesNotContain("made up", card.Why);
        Plain(card.Text); Plain(card.Why);
        // and no audience with one's own wife, however well she thinks of you: the commission comes from her own hand
        RegardBook.Set(w, heir.Id, me.Id, 40, RegardBook.Court);
        Assert.Equal(ImperialCourt.CommissionFlag, ImperialCourt.Check(w));
        Assert.Contains("lays beside your plate at breakfast herself", w.Facts[Said.CourtBearer]); Assert.DoesNotContain("page", w.Facts[Said.CourtWait]);
    }

    // ---------------- F-07: a judge may argue the levy ----------------

    [Fact]
    public void F07_AJudge_MayArgueTheLevyDown()
    {
        var (_, w, me, _) = Court();
        var collector = w.LivingCharacters().First(c => c.HouseId == "aurelian" && c.Age >= 18);
        var f = Fire(w, "the_imperial_levy", ("collector", collector));
        me.CareerTrack = "law"; me.CareerRank = 1; me.Skills["law"] = 3; me.AptitudeTraits.Remove("Administrator"); me.AptitudeTraits.Remove("Diplomat");
        Assert.True(new EventEngine(Content, WorldBuilder.RngFor(w)).IsChoiceAvailable(f, w, "haggle_it_down"));
    }

    // ---------------- the seized throne ----------------

    [Fact]
    public void F08_TheMarch_IsOneWar_AndNoLineSaysYouDeclaredIt()
    {
        var (tc, w, _, _, _) = Crossed();
        tc.EndTurn(); tc.BeginTurn();
        var lines = YearInBrief.For(w, Content).Select(l => l.Text).ToList();
        Assert.DoesNotContain(lines, l => l.Contains("You declared war"));
        Assert.True(lines.Count(l => l.Contains("The march on the capital is one war")) == 1, string.Join("\n", lines));
        Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Kind == YearMoments.War && x.Title.Contains("declare", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void F08_AHouseThatRisesAgainstTheThrone_IsARebel_NotAWarYouDeclared()
    {
        var (tc, w, _, mine, _) = Seized();
        var other = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id) && !w.AtWar(h.Id, mine.Id));
        tc.Fleets.DeclareWar(w, other.Id, mine.Id, rebel: true);
        var war = w.Wars.Last(x => x.Between(other.Id, mine.Id));
        Assert.True(war.Rebel);
        Assert.Equal(FleetSystem.RebelWhy, war.Why);
        Assert.Contains(w.News, n => n.Text.Contains("will not bend the knee"));
    }

    [Fact]
    public void F09_F11_F12_UnderTheSeizedThrone_NoConsul_NoRecall_AndTheLegionKeepsItsAdmiral()
    {
        var (tc, w, me, mine, legion) = Seized();
        for (int y = 0; y < 5; y++)
        {
            // the legion's wages paid: what is tested is the throne's offices, not whether one world can pay fourteen hulls (left unpaid,
            // the crews desert, a rival takes the throne, and the run says nothing of the offices)
            mine.Treasury.Credits = Math.Max(mine.Treasury.Credits, 200);
            Year(tc);
            Assert.DoesNotContain(w.Offices, o => Content.Offices.Def(o.OfficeId)?.Elected == true);
            Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Kind == YearMoments.Consul);
            Assert.DoesNotContain(Questions.Of(tc, Content), q => q.Kind == Questions.Recall);
            Assert.True(w.Fleets.ContainsKey(legion.Id));
            Assert.Equal(me.Id, w.Fleets[legion.Id].AdmiralId);
            Assert.DoesNotContain(YearInBrief.For(w, Content), l => l.Text.Contains("You declared war"));
        }
        // the Imperium stands through the five years. Whether this house still holds the throne at the end is the AI's wars and the dice
        // (one world, the legion at the capital, every house's levies on the seat), not the rule under test; if it fell, it fell to a
        // house that seized it, as the rules allow, never to a consul or a Republic restored
        Assert.True(w.IsImperium);
        Assert.True(mine.Title == Title.Emperor || w.History.Any(h => h.Text.Contains("SEIZED THE THRONE") && h.Text.Contains(mine.Name + " was cast down")));
    }

    [Fact]
    public void F10_TheSenateAdvises_TheThroneConfirmsOrStrikes()
    {
        var (tc, w, me, mine) = Court();
        Pools(w, me);
        // no powers, no commissions, no triumphs moved under a throne
        foreach (var kind in new[] { "emergency", "commission", "triumph" })
        {
            Assert.Contains("throne", SenateSystem.ThroneBars(w, kind) ?? "", StringComparison.Ordinal);
            Assert.NotNull(new ProposeMotionCommand(me.Id, kind, mine.Id, tc.Senate).Refusal(Ctx(w)));   // a knight's house is not heard at all; a house the Senate hears is told the throne's rule
        }
        Assert.Null(SenateSystem.ThroneBars(w, "censure"));   // censures, Acts and petitions are still moved, as advice
        // the monarch strikes the advice of a house it thinks ill of, and confirms the rest
        var monarch = Monarch(w); var valmont = w.House("valmont")!; var valmontHead = Economy.HeadOf(w, valmont)!;
        var def = tc.Senate.Motions.Def("censure")!;
        RegardBook.Set(w, monarch.Id, valmontHead.Id, -50, RegardBook.Court);
        Assert.Equal(SenateSystem.StruckDown, tc.Senate.ThroneWord(w, new Motion { Id = "a", Kind = "censure", ProposerHouseId = valmont.Id, TargetId = mine.Id }, def));
        RegardBook.Set(w, monarch.Id, valmontHead.Id, 10, RegardBook.Court);
        Assert.Equal(SenateSystem.Confirmed, tc.Senate.ThroneWord(w, new Motion { Id = "b", Kind = "censure", ProposerHouseId = valmont.Id, TargetId = mine.Id }, def));
        Assert.Equal(SenateSystem.StruckDown, tc.Senate.ThroneWord(w, new Motion { Id = "c", Kind = "censure", ProposerHouseId = valmont.Id, TargetId = monarch.HouseId }, def));
    }

    [Fact]
    public void F10_OnThePlayersThrone_TheAdviceWaitsOnTheirWord()
    {
        var (tc, w, me, mine, _) = Seized();
        var other = w.Houses.Values.First(h => h.Id != mine.Id && w.OfTheReach(h.Id));
        var def = tc.Senate.Motions.Def("censure")!;
        Assert.Equal(SenateSystem.Awaits, tc.Senate.ThroneWord(w, new Motion { Kind = "censure", ProposerHouseId = other.Id, TargetId = mine.Id }, def));
        var m = new Motion { Id = "m_advice", Kind = "censure", ProposerHouseId = other.Id, TargetId = w.Houses.Values.First(h => h.Id != mine.Id && h.Id != other.Id && w.OfTheReach(h.Id)).Id,
            Resolved = true, Passed = true, ResolvedTurn = w.Turn, ForWeight = 30, AgainstWeight = 10, Throne = SenateSystem.Awaits };
        w.Motions.Add(m);
        var q = Questions.Of(tc, Content).Single(x => x.Kind == Questions.Advice);
        Assert.Equal(new[] { "confirm", "strike" }, q.Answers.Select(a => a.Id));
        Assert.All(q.Answers, a => Assert.Null(a.Refusal));
        Plain(q.Body);
        Assert.True(tc.Executor.TryExecute(new ThroneAdviceCommand(me.Id, m.Id, false, tc.Senate), Ctx(w)));
        Assert.Equal(SenateSystem.StruckDown, m.Throne); Assert.False(m.Passed);
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.Advice);
        // left unanswered, silence confirms it at the next count
        var n = new Motion { Id = "m_silence", Kind = "censure", ProposerHouseId = other.Id, TargetId = m.TargetId, Resolved = true, Passed = true, ResolvedTurn = w.Turn, Throne = SenateSystem.Awaits };
        w.Motions.Add(n);
        Year(tc);
        Assert.Equal(SenateSystem.Confirmed, n.Throne);
        Assert.Contains(w.History, h => h.Text.Contains("silence confirmed it"));
    }

    [Fact]
    public void F13_TheThroneIsNoVoiceInTheSenate()
    {
        Assert.Equal("With it comes the Reach: its fleets, its offices and its law.", YearMoments.RankGifts(Title.RankOf(Title.Emperor), imperium: true));
        Assert.Contains("voice", YearMoments.RankGifts(3));
    }

    [Fact]
    public void F13_TheThronesCard_NamesTheRankHeldInTheRepublic_AndGivesTheReach()
    {
        var (_, w, _, _, _) = Seized();
        Assert.Equal(World.EraRepublic, YearInBrief.EraOpened(w));
        var card = YearMoments.For(w, Content).FirstOrDefault(x => x.Kind == YearMoments.RankWon);
        Assert.NotNull(card);
        Assert.Contains("With it comes the Reach", card!.Text);
        Assert.DoesNotContain("voice", card.Text);
        Plain(card.Text);
    }

    // ---------------- F-14: the throne's war powers ----------------

    [Fact]
    public void F14_TheThroneDeclaresWarAndMakesPeace_ForTheReach()
    {
        var (_, w, me, mine, _) = Seized();
        Pools(w, me);
        Assert.NotNull(ThroneWar.Throne(w, me));
        var d = Content.Nations.Defs.First(x => ThroneWar.DeclareRefusal(w, Content.Nations, me, x.Id) == null);
        Plain(ThroneWar.DeclareSays(w, Content.Nations, d.Id));
        Assert.True(new CommandExecutor().TryExecute(new ThroneWarCommand(me.Id, d.Id, Content.Nations), Ctx(w)));
        var n = w.Nation(d.Id)!;
        Assert.True(n.AtWar); Assert.Equal("", n.WarOf); Assert.Equal(mine.Id, n.MovedBy);
        Assert.Contains(w.History, h => h.Text.Contains("by the word of " + me.Name));
        Assert.NotNull(new ThroneWarCommand(me.Id, d.Id, Content.Nations).Refusal(Ctx(w)));
        Plain(ThroneWar.PeaceSays(w, Content.Nations, d.Id));
        Assert.True(new CommandExecutor().TryExecute(new ThronePeaceCommand(me.Id, d.Id, Content.Nations), Ctx(w)));
        Assert.False(n.AtWar);
        Assert.Contains(w.History, h => h.Text.Contains("made the peace from the throne"));
        // another sits on no throne: the powers are refused
        var other = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id)).Select(h => Economy.HeadOf(w, h)).First(h => h != null)!;
        Assert.NotNull(ThroneWar.DeclareRefusal(w, Content.Nations, other, d.Id));
    }

    [Fact]
    public void F14_TheLeviesComeUnderTheThronesFlag_UntilThePeace()
    {
        var (_, w, me, mine, _) = Seized();
        Pools(w, me);
        w.Wars.RemoveAll(x => x.Involves(mine.Id)); FleetSystem.RefreshWarFlags(w);   // the march's wars settled: the throne at peace
        Assert.Contains("at war with nobody", ThroneWar.LevyRefusal(w, me) ?? "");
        var sender = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && !w.AtWar(h.Id, mine.Id) && !w.Wars.Any(x => x.Involves(h.Id)) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        string home = w.HoldingsOf(sender.Id).FirstOrDefault(x => x.IsPlanet)?.SystemId ?? w.Galaxy!.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        w.Fleets["f_main_" + sender.Id] = new Fleet { Id = "f_main_" + sender.Id, Name = "Main", OwnerId = sender.Id, SystemId = home, HomeSystemId = home, Strength = 20 };
        w.Fleets["f_sq_" + sender.Id] = new Fleet { Id = "f_sq_" + sender.Id, Name = "Squadron", OwnerId = sender.Id, SystemId = home, HomeSystemId = home, Strength = 3 };
        var d = Content.Nations.Defs.First(x => ThroneWar.DeclareRefusal(w, Content.Nations, me, x.Id) == null);
        Assert.True(new CommandExecutor().TryExecute(new ThroneWarCommand(me.Id, d.Id, Content.Nations), Ctx(w)));
        var head = Economy.HeadOf(w, sender)!; int before = Opinion.Of(w, head, me);
        Assert.Contains(ThroneWar.Levy(w, mine), x => x.from.Id == sender.Id && x.fleet.Id == "f_sq_" + sender.Id);
        Plain(ThroneWar.LevySays(w, me));
        Assert.True(new CommandExecutor().TryExecute(new CallLeviesCommand(me.Id), Ctx(w)));
        var sq = w.Fleets["f_sq_" + sender.Id];
        Assert.Equal(mine.Id, sq.OwnerId); Assert.Equal(sender.Id, sq.LevyOf);
        Assert.Equal(sender.Id, w.Fleets["f_main_" + sender.Id].OwnerId);   // its strongest fleet stays home
        Assert.Equal(before + ThroneWar.LevyRegard, Opinion.Of(w, head, me));
        Assert.Contains("under your flag already", ThroneWar.LevyRefusal(w, me) ?? "");
        // the war goes on: the levy stays; the peace made, it goes home whole
        ThroneWar.Tick(w);
        Assert.Equal(mine.Id, sq.OwnerId);
        Assert.True(new CommandExecutor().TryExecute(new ThronePeaceCommand(me.Id, d.Id, Content.Nations), Ctx(w)));
        ThroneWar.Tick(w);
        Assert.Equal(sender.Id, sq.OwnerId); Assert.Equal("", sq.LevyOf);
        Assert.Empty(ThroneWar.Called(w));
    }

    [Fact]
    public void F14_TheThroneNamesTheAdmiralOfAnOfficeSquadron()
    {
        var (tc, w, me, mine, _) = Seized();
        Pools(w, me);
        var office = w.Fleets.Values.FirstOrDefault(f => f.Office);
        if (office == null)
        {
            string at = w.Galaxy!.Capital;
            office = new Fleet { Id = "f_reach", Name = "The Reach's Squadron", OwnerId = mine.Id, SystemId = at, HomeSystemId = at, Strength = 5, Office = true };
            w.Fleets[office.Id] = office;
        }
        var officer = ServiceSystem.Candidates(w, office, 8).First(c => c.HouseId != mine.Id);
        RegardBook.Set(w, officer.Id, me.Id, 20, RegardBook.Court);
        var name = new ThroneAdmiralCommand(me.Id, office.Id, officer.Id, Content.Offices);
        Assert.Null(name.Refusal(Ctx(w)));
        Assert.True(new CommandExecutor().TryExecute(name, Ctx(w)));
        Assert.Equal(officer.Id, office.AdmiralId);
        var s = ServiceSystem.Of(w, office)!;
        Assert.Equal(ServiceSystem.ByThrone, s.Authority);
        Assert.Null(ServiceSystem.Lapsed(w, Content.Offices, s));   // it lasts while the player holds the throne
        Assert.Contains(w.History, h => h.Text.Contains("sovereign of the Reach"));
        // not a fleet of the house's own: only the Reach's squadrons
        var own = w.Fleets.Values.First(f => f.OwnerId == mine.Id && !f.Office);
        Assert.Contains("office squadrons", new ThroneAdmiralCommand(me.Id, own.Id, officer.Id, Content.Offices).Refusal(Ctx(w)) ?? "");
    }
}
