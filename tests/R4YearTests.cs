using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 4, the turn of the year (newcomer B1, general B1 and C3, dynast B2 and R6, veteran C4, politician
/// C6): "See moment" shows the year's moments and never ends the year; the moment's gold plate acknowledges the moment and promises no
/// act; a wedding is told once in the year in brief; and an answered report is not brought back to the front after the moments.</summary>
public class R4YearTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private sealed class Fixed : IRng { private readonly double _d; public Fixed(double d) => _d = d; public ulong State => 0; public double NextDouble() => _d; public int NextInt(int lo, int hi) => hi <= lo ? lo : lo + (int)(_d * (hi - lo)); }

    /// <summary>The Old Lion in its first year: Aurel, head at 68; Helene his wife; Corvin their son and heir.</summary>
    private static (World w, TurnController tc, House house, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    /// <summary>The year's records stand, and the next year opens: the moments are read for the year just ended.</summary>
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }
    private static House Foe(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }
    private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel));
    /// <summary>The body of a method of a Razor file's code, from its name to its closing brace.</summary>
    private static string Method(string src, string signature)
    {
        int at = src.IndexOf(signature, StringComparison.Ordinal); Assert.True(at >= 0, "no " + signature);
        int open = src.IndexOf('{', at), depth = 0;
        for (int i = open; i < src.Length; i++)
        {
            if (src[i] == '{') depth++;
            else if (src[i] == '}' && --depth == 0) return src[open..(i + 1)];
        }
        throw new InvalidOperationException("unclosed " + signature);
    }

    // ---------------- newcomer B1, general B1, dynast B2: "See moment" ended the year ----------------

    [Fact]
    public void NewcomerB1_SeeMoment_ShowsTheMoments_AndClosingThemNeverEndsTheYear()
    {
        string index = Read("src/Web/Pages/Index.razor");
        // End Year, while a moment waits, reads "See moment" and only brings the moment to the front
        var dock = Regex.Match(index, "<button class=\"endturn waits\"[^>]*>");
        Assert.True(dock.Success); Assert.Contains("@onclick=\"ShowMoment\"", dock.Value); Assert.DoesNotContain("EndTurn", dock.Value);
        Assert.Contains("Once it is, End Year is here again.", dock.Value);
        string endTurn = Method(index, "private async Task EndTurn()");
        Assert.Contains("if (MomentWaits != null) { ShowMoment(); return; }", endTurn);
        // nothing that closes a card goes on to end the year: the last card closes onto the year in brief
        string next = Method(index, "private void NextCard()");
        Assert.DoesNotContain("EndTurn", next);
        Assert.Contains("_brief = (_briefAfter || had)", next);
        Assert.DoesNotContain("_endAfterCards", index);
        Assert.DoesNotContain("EndTurn", Method(index, "private void ShowMoment()"));
        // and the card no longer says it holds the year
        string card = Read("src/Web/Components/MomentCard.razor");
        Assert.DoesNotContain("HoldsYear", card); Assert.DoesNotContain("The year waits on", card); Assert.DoesNotContain("The year ends now", card);
        Assert.DoesNotContain("HoldsYear", index);
    }

    [Fact]
    public void VeteranC4_ShowingAMoment_PutsItInFrontAlone_TheBriefWaitingForTheLastCard()
    {
        string show = Method(Read("src/Web/Pages/Index.razor"), "private void ShowMoment()");
        Assert.Contains("_battle = null", show);   // the battle is fought on later from where it was
        Assert.Contains("_yard = null", show);
        Assert.Contains("if (_brief) { _briefAfter = true; _brief = false; }", show);   // the year in brief comes after the cards, as after End Year
        Assert.Contains("G.Dismiss()", show);
    }

    [Fact]
    public void PoliticianC6_AnAnsweredReport_IsNotBroughtBackToTheFrontAfterTheMoments()
    {
        string next = Method(Read("src/Web/Pages/Index.razor"), "private void NextCard()");
        Assert.Contains("is { Resolved: false } still ? still : null", next);
        Assert.DoesNotContain("_openReport = _visitorAfter;", next);
    }

    [Fact]
    public void Round4_TheDriverNamesTheMomentCardAsTheFront_AndDoesNotClickThroughAVeil()
    {
        string driver = Read("tools/browser/driver.js");
        Assert.Contains(".confirm-veil, .overlay, .ev-veil", driver);   // a moment's card (.overlay.mo-veil), a report's veil and the outcome box (.confirm-veil: newcomer W22, a box never closed, clicked through) are fronts
        Assert.Contains("covered by ' + cov", driver);
        Assert.Contains("window.__drv.covered(b)", driver);   // End Year under a card is not pressed either
    }

    // ---------------- newcomer B5: the dead does not seem to follow himself ----------------

    [Fact]
    public void NewcomerB5_AnHeirOfTheDeadsOwnName_IsNamedByWhatHeWasToTheDead()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house); var dead = Economy.HeadOf(w, foe)!;
        bool she = dead.Sex == "female";
        var son = new Character { Id = "r4_same_son", Name = dead.Name, Sex = "male", HouseId = foe.Id, BornHouseId = foe.Id, Age = 40, FatherId = she ? "" : dead.Id, MotherId = she ? dead.Id : "" };
        w.Characters[son.Id] = son; foe.Members.Add(son.Id);
        var chair = ElectionSystem.ConsulOffices(Content.Offices).First();
        w.Offices.Add(new OfficeHolding { OfficeId = chair.Id, HouseId = foe.Id, CharacterId = dead.Id, SinceTurn = w.Turn - 1 });
        DynastySystem.Die(w, dead.Id, "of a fever"); foe.HeadId = son.Id;
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Fallen);
        string his = she ? "her" : "his";
        // was "Varro Quill / head of House Quill now · Varro Quill / consul · died at 73 ... Nor does Varro Quill."
        Assert.Contains(card.Around, f => f.Id == son.Id && f.Says.EndsWith(" now · " + his + " son", StringComparison.Ordinal));
        Assert.Contains($"{(she ? "Her" : "His")} son, {son.Name}, leads {foe.Name} now.", card.Text);
        Assert.Contains($"; {his} son stands at", card.Text);
        Assert.DoesNotContain($"{son.Name} leads", card.Text); Assert.DoesNotContain("Nor does " + son.Name, card.Why);
        // one of the three ways of saying that neither knew you (round 4, repeats), each naming the heir as the dead's son
        void Neither(string heir)
        {
            string said = YearMoments.FallenWhy(w, dead, son, 0, 0, YearMoments.AsConsul);
            Assert.Contains(new[] { $"Nor does {heir}.", $"and {heir} has no more reason to think of you.", $"and nor has {heir}." }, e => said.EndsWith(e, StringComparison.Ordinal));
        }
        Neither(his + " son");
        Assert.Contains($"{(she ? "Her" : "His")} son does not.", YearMoments.FallenWhy(w, dead, son, 20, -20, YearMoments.AsConsul));
        // the record has no parents for him: one of the same house is the dead's kinsman; one of another name is named, as before
        son.FatherId = ""; son.MotherId = "";
        Assert.Equal(his + " kinsman", YearMoments.Heir(w, dead, son));
        Neither(his + " kinsman");
        son.Name = "Other " + dead.Name;
        Assert.Equal("", YearMoments.Heir(w, dead, son));
        Neither(son.Name);
    }

    // ---------------- newcomer C11, C16, D16: a part never found, pointed at once ----------------

    [Fact]
    public void NewcomerC11C16D16_APartNeverFound_IsPointedAtOnce_InTheBriefOfTheFirstYearItMatters()
    {
        var (w, tc, house, me) = Start();
        house.Duties.Clear(); house.Court.RemoveAll(r => r.Role == CourtSystem.Tutor);
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == house.Id && c.Age < EducationSystem.Adult)) c.Tutor = 1;
        var pupil = new Character { Id = "r4_pupil", Name = "Lucan Castellan", Sex = "male", HouseId = house.Id, BornHouseId = house.Id, Age = 9, FatherId = me.Id };
        w.Characters[pupil.Id] = pupil; house.Members.Add(pupil.Id);
        house.Debt = 0; house.Treasury.Credits = 100_000;   // ten million credits, lying still
        bool Pointed(List<BriefLine> b, string target) => b.Any(l => l.Target == target && l.Kind != YearInBrief.Senate);
        // the first year's brief: only the idle money, which matters at once; the council and the tutor wait a year
        w.Turn = 2; YearInBrief.Mark(w); YearInBrief.Point(w, YearAhead.For(tc, Content));
        var first = YearInBrief.For(w, Content);
        var idle = Assert.Single(first, l => l.Target == "exchange:ventures");
        Assert.Equal(YearInBrief.Money, idle.Kind); Assert.Contains("Money that lies still brings nothing in", idle.Text);
        Assert.DoesNotContain(first, l => l.Text.StartsWith("The council's", StringComparison.Ordinal)); Assert.False(Pointed(first, "dynasty:upbringing"));
        // the second: the council left empty a year, and a child of nine with no tutor, each pointed at where it is done
        w.Turn = 3; YearInBrief.Mark(w); YearInBrief.Point(w, YearAhead.For(tc, Content));
        var second = YearInBrief.For(w, Content);
        var council = Assert.Single(second, l => l.Text.StartsWith("The council's six posts are all empty", StringComparison.Ordinal));
        Assert.Equal("house:council", council.Target);
        var tutor = Assert.Single(second, l => l.Target == "dynasty:upbringing");
        Assert.Equal(YearInBrief.Family, tutor.Kind); Assert.StartsWith($"{pupil.Name} is 9 and has no tutor. A tutor adds a point a year to what he is learning", tutor.Text);
        Assert.DoesNotContain(second, l => l.Target == "exchange:ventures");   // said once
        foreach (var l in new[] { idle, council, tutor }) { Assert.DoesNotContain("\u2014", l.Text); Assert.DoesNotContain("\u2013", l.Text); Assert.DoesNotContain("(s)", l.Text); }
        // and never again, though nothing was done about any of it; the brief opened again says the same
        w.Turn = 4; YearInBrief.Mark(w); YearInBrief.Point(w, YearAhead.For(tc, Content));
        var third = YearInBrief.For(w, Content);
        Assert.DoesNotContain(third, l => l.Target is "house:council" or "dynasty:upbringing" or "exchange:ventures" && l.Kind != YearInBrief.Senate && !l.Text.StartsWith("Left empty", StringComparison.Ordinal));
        // a council with one post held is not pointed at; nor a child with a tutor
        Assert.Null(YearInBrief.CouncilSays(w, me, new House { Id = house.Id, Duties = { new Duty { Role = HouseholdSystem.Steward, HolderId = "x" } } }));
        pupil.Tutor = 1; Assert.Null(YearInBrief.TutorSays(w, house));
    }

    // ---------------- dynast C8, B10, I28, W21, W42, I20, R6: the deaths of the year, told once and the family's first ----------------

    [Fact]
    public void DynastC8_TheFamilysDeathsAreTheFirstCards_TheSeatPassingFirstOfAll()
    {
        Moment M(string kind, string key, int seq) => new(kind, key, 90, "", key, "", "", "", Array.Empty<MomentFace>(), Array.Empty<MomentFace>(), "", "", "", "", "", "") { Seq = seq };
        var cards = new List<Moment> { M(YearMoments.Fallen, "consul", 1), M(YearMoments.War, "war", 0), M(YearMoments.Death, "vera", 4), M(YearMoments.Succession, "seat", 0) };
        Assert.Equal(new[] { "seat", "vera", "consul", "war" }, YearMoments.FamilyFirst(cards).Select(m => m.Key));
    }

    [Fact]
    public void DynastI28_ADeathOfTheHouse_IsToldAsADeathInTheFamily_AndItsOfficeOnlyAsTheOffice()
    {
        var (w, _, house, me) = Start();
        var wife = DynastySystem.Spouse(w, me)!;
        HouseholdSystem.Assign(w, me, HouseholdSystem.Steward, wife, 0); wife.Purse = 18;
        var def = Content.Offices.Defs.First(d => !d.Elected && !d.CommandsFleets);
        OfficeSystem.Grant(w, def, house.Id, wife);
        DynastySystem.Die(w, wife.Id, "of a fever"); OfficeSystem.Deaths(w, Content.Offices);
        NextYear(w);
        var brief = YearInBrief.For(w, Content);
        var died = Assert.Single(brief, l => l.Kind == YearInBrief.Family && l.Text.StartsWith(wife.Name + " died at ", StringComparison.Ordinal));
        Assert.Contains(brief, l => l.Kind == YearInBrief.Family && l.Text.StartsWith("Left empty by " + wife.Name, StringComparison.Ordinal));
        // the office says what became of the office: not the death again, in other words, under The Senate
        var office = Assert.Single(brief, l => l.Target == "senate:offices" && l.Text.Contains(wife.Name));
        Assert.Equal($"With {wife.Name} dead, the office of {def.Name} falls vacant: it does not pass to the house, and the Senate will commission another.", office.Text);
        // the banner tells her death, and her line stays at the head of the family's, since the posts and the purse lean on it
        var top = YearInBrief.Greatest(w, Content)!; Assert.Equal(wife.Id, top.Subject);
        Assert.Null(YearInBrief.LineOf(brief, top));
        // a death no other line leans on is the banner's alone, as before (B-10)
        var lone = brief.Where(l => !ReferenceEquals(l, died) && !(l.PersonId == wife.Id && l.Kind == YearInBrief.Family)).ToList(); lone.Add(died);
        Assert.Same(died, YearInBrief.LineOf(lone, top));
    }

    [Fact]
    public void DynastW42_TheConsulsLine_SaysTheChairNobodyWasChosenFor()
    {
        var (w, _, house, _) = Start(); var foe = Foe(w, house); var who = Economy.HeadOf(w, foe)!;
        w.ConsulCounts.Add(new CountRecord { Turn = w.Turn, RungId = "consul_senior", Rung = "Senior Consul", CharacterId = who.Id, Name = who.Name, HouseId = foe.Id, Votes = 195, Won = true });
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Part == YearInBrief.TheCount && l.Kind == YearInBrief.Senate && l.Text.Contains(who.Name));
        Assert.StartsWith($"The consul: {who.Name}", line.Text);
        Assert.EndsWith("with 195; no other house stood, and the Junior Consul's chair is empty.", line.Text);
    }

    [Fact]
    public void DynastI20_TheBenchsLeadTaken_NamesTheHouseThatLedIt_NotItsNewHeadAsTheLeader()
    {
        var (w, _, house, _) = Start();
        var bench = FactionSystem.Of(w, house.Id)!; var other = w.House(bench.Members.First(id => id != house.Id && w.House(id) != null && Economy.HeadOf(w, w.House(id)!) != null))!;
        bench.LeaderHouseId = house.Id; YearMoments.NoteBenchWon(w, bench, other.Id, 0, 0);
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.BenchLed);
        Assert.Contains(card.Around, f => f.Says == $"head of {other.Name}, which led it until now");
    }

    [Fact]
    public void DynastB10B3_AWaitingMomentIsMadeAgainForANewHead_AndANewQuestionPutsAwayTheLastOutcome()
    {
        string index = Read("src/Web/Pages/Index.razor"), changed = Method(index, "private void OnChanged()");
        Assert.Contains("YearMoments.Cards(G.World, G.Content).Where(c => keys.Contains(c.Key))", changed);   // "you" is the head now
        string client = Read("src/Web/Services/GameClient.cs");
        Assert.Equal(3, Regex.Matches(client, @"Told = null; Asking = new ConfirmAsk\(").Count);   // Ask, the bench's question, war
        Assert.DoesNotMatch(@"(?<!Told = null; )Asking = new ConfirmAsk\(", client);
    }

    // ---------------- veteran C6, C13: what waits is said where the player looks ----------------

    [Fact]
    public void VeteranC13_OneAtTheDoor_IsToldWithHowLongTheyWait()
    {
        var (w, tc, house, _) = Start();
        var asker = w.LivingCharacters().First(c => c.HouseId != house.Id && !World.Outsider(c.HouseId) && c.Age >= 20 && c.Sex == "male");
        house.Petitions.Add(new Petition { PersonId = asker.Id, As = HouseholdSystem.Companion, Since = w.Turn });
        string Says() => Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression).Single(a => a.Kind == Alerts.Household && a.Text.StartsWith(asker.Name + " asks for a place", StringComparison.Ordinal)).Text;
        Assert.Equal($"{asker.Name} asks for a place in your household, and will wait to the end of year {w.Turn + HouseholdSystem.PetitionYears}", Says());
        house.Petitions[0].Since = w.Turn - HouseholdSystem.PetitionYears;
        Assert.Equal($"{asker.Name} asks for a place in your household, and this is the last year he will wait", Says());
        // and the asking itself is news, so the year in brief says it (HouseholdSystem, the door)
        Assert.Contains("will wait for an answer to the end of year {w.Turn + PetitionYears}", Read("src/Core/Systems/HouseholdSystem.cs"));
    }

    [Fact]
    public void VeteranC6_EndYear_SaysTheDutiesStillWaiting_AndDoesNotAsk()
    {
        string index = Read("src/Web/Pages/Index.razor");
        Assert.Contains("var dutiesLeft = alerts.Where(a => a.Kind == Alerts.Duty)", index);
        Assert.Contains("string.Concat(dutiesLeft.Select(d => \"\\n* \" + d))", index);   // a line of the End Year tooltip each
        Assert.DoesNotContain("dutiesLeft.Count > 0) { G.Ask", Method(index, "private async Task EndTurn()"));   // a reminder, never a question
        Assert.Contains("Your year in the Senate is not yet spent", Read("src/Core/Presentation/Alerts.cs"));   // the seat's own line, an alert of that kind
    }

    // ---------------- politician W5: the house's aim met is a moment ----------------

    [Fact]
    public void PoliticianW5_TheHousesAimMet_IsACard_AsTheHeadsOwnAmbitionWonIs()
    {
        var (w, _, house, me) = Start();
        w.Aim = new HouseAim { Id = HouseAims.Grow, HeadId = me.Id, Since = w.Turn - 3, MetTurn = w.Turn, MetTitle = "Raise the house a rank" };
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Key == "aim:" + house.Id + ":" + (w.Turn - 1));
        Assert.Equal("The house's aim", card.Kicker); Assert.Equal("Raise the house a rank: it is done.", card.Text);
        Assert.Equal("Mark the day", card.Button); Assert.Equal("The house's aim is met: raise the house a rank.", card.Line);
        NextYear(w);   // told in its year only
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Key.StartsWith("aim:", StringComparison.Ordinal));
    }

    // ---------------- general C3: the gold plate promises no act ----------------

    /// <summary>The words a moment's plate must not use: each reads as an order the game would carry out, and closing the card does nothing.</summary>
    private static readonly string[] Orders = { "Double the guard", "To arms", "To the fleet", "Make ready", "Stand down", "Go to her", "Go to him" };

    [Fact]
    public void GeneralC3_TheMomentsPlates_AcknowledgeTheMoment_AndOrderNothing()
    {
        var (w, tc, house, me) = Start();
        var foe = Foe(w, house); var foeHead = Economy.HeadOf(w, foe)!;
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        var world = w.HoldingsOf(house.Id).First(h => h.IsPlanet);
        w.Sieges[world.Id] = new Siege { HoldingId = world.Id, BesiegerId = foe.Id, Turns = 1, Required = 4 };
        var judge = w.LivingCharacters().First(c => c.HouseId != house.Id && c.HouseId != foe.Id && c.Age >= 30);
        w.OfficeWork.Add(new OfficeBusiness { Id = "t_suit", Kind = LadderSystem.Case, Held = true, HouseA = foe.Id, HouseB = house.Id, PlaintiffId = foe.Id, RightId = foe.Id, Turn = w.Turn, Stake = 12, HolderId = judge.Id, Matter = "a boundary" });
        w.Indictments.Add(new Indictment { Id = "t_charge", AccuserId = foe.Id, AccusedId = "corvin_castellan", HouseId = house.Id, JudgeId = judge.Id, Turn = w.Turn });
        var sys = w.Galaxy!.Systems.Values.OrderBy(x => x.Id, StringComparer.Ordinal).First();
        w.Battles.Add(new BattleRecord { Turn = w.Turn + 1, SystemId = sys.Id, Place = sys.Name, AttackerId = foe.Id, DefenderId = house.Id, WinnerId = foe.Id, AttackerHulls = 9, DefenderHulls = 5, AttackerLost = 2, DefenderLost = 4 });
        w.PoolsFor(foeHead.Id).Agents = 9;
        Assert.True(new CommandExecutor().TryExecute(new AssassinateCommand(foeHead.Id, "helene_castellan"), new CommandContext(w, new Fixed(0.99))));   // it misses
        NextYear(w);
        var moments = YearMoments.For(w, Content);
        string Button(string kind) => Assert.Single(moments, x => x.Kind == kind).Button;
        Assert.Equal("War, then", Button(YearMoments.War));
        Assert.Equal("Let them try", Button(YearMoments.Siege));
        Assert.Equal("Bear it", Button(YearMoments.Battle));   // a defeat; a victory is "Well fought"
        Assert.Equal("Remember it", Button(YearMoments.Knife));
        Assert.All(moments.Where(x => x.Kind == YearMoments.Suit), s => Assert.Equal("Until the hearing", s.Button));
        Assert.Equal(2, moments.Count(x => x.Kind == YearMoments.Suit));   // the suit and the charge
        foreach (var m in moments) { Assert.DoesNotContain(m.Button, Orders); Assert.True(m.Staged || m.Button.Split(' ').Length <= 3, m.Button); }

        // a battle won: praise for the line, not a way to the fleet
        w.Battles.Add(new BattleRecord { Turn = w.Turn + 1, SystemId = sys.Id, Place = sys.Name, AttackerId = house.Id, DefenderId = foe.Id, WinnerId = house.Id, AttackerHulls = 6, DefenderHulls = 3, AttackerLost = 1, DefenderLost = 3 });
        NextYear(w);
        Assert.Equal("Well fought", Assert.Single(YearMoments.For(w, Content), x => x.Kind == YearMoments.Battle).Button);

        // and none of the moments' code offers an order as a plate, whatever kind it is (the peace broken, a war ended even, a spouse's loss)
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src", "Core", "Presentation"), "YearMoments*.cs"))
            foreach (var o in Orders) Assert.DoesNotContain("\"" + o + "\"", File.ReadAllText(f));
        string kin = Read("src/Core/Presentation/YearMoments.Kin.cs");
        Assert.DoesNotContain("$\"Go to {Him(", kin); Assert.Contains("$\"Mourn with {Him(spouse)}\"", kin);
    }

    // ---------------- dynast R6: one wedding told three times ----------------

    [Fact]
    public void DynastR6_AWeddingIsToldOnceInTheYearInBrief_WithTheDowryAndItsShortfall()
    {
        var (w, _, house, me) = Start();
        var bride = w.LivingCharacters().First(c => c.Sex == "female" && c.Age is >= 18 and <= 35 && c.HouseId != house.Id && !World.Outsider(c.HouseId) && DynastySystem.Spouse(w, c) == null);
        var groom = w.LivingCharacters().First(c => c.Sex == "male" && c.Age >= 18 && c.HouseId == house.Id && c.Id != me.Id && DynastySystem.Spouse(w, c) == null);
        var from = w.House(bride.HouseId)!; from.Treasury.Credits = 3; bride.Purse = 0;
        int due = CourtshipSystem.DowryAmount(w, bride, groom, CourtshipSystem.Customary); Assert.True(due > 3);
        var m = CourtshipSystem.Wed(w, bride, groom, CourtshipSystem.Arranged, CourtshipSystem.Customary);
        Assert.Equal(3, m.Dowry); Assert.Equal(due, m.DowryAgreed);
        // the house is told both as it happens, the wedding and the dowry that fell short, the shortfall about the bride
        Assert.Contains(w.News, n => n.Text.Contains(groom.Name + " of your house has married " + bride.Name));
        Assert.Contains(w.News, n => n.Text.Contains($"agreed a dowry of {Money.Show(due)}") && n.SubjectId == bride.Id);
        NextYear(w);
        var brief = YearInBrief.For(w, Content);
        var line = Assert.Single(brief, l => l.Text.Contains(bride.Name));   // one line for the one wedding
        Assert.Equal(YearInBrief.Family, line.Kind); Assert.Equal(groom.Id, line.PersonId);
        Assert.Equal($"{groom.Name} married {bride.Name} of {from.Name}, with a dowry of 300 credits received: {from.Name} agreed {Money.Show(due)} and could raise no more.", line.Text);
        Assert.DoesNotContain(brief, l => l.Text.Contains(" has married ") || l.Text.Contains(" agreed a dowry of "));
    }

    [Fact]
    public void DynastR6_TheDowrysWords_SayWhatCameAndWhatWasAgreed_OrNothingForNoDowry()
    {
        var (w, _, house, _) = Start(); var other = Foe(w, house);
        Assert.Equal("", YearMoments.DowrySays(w, new Marriage { A = "a", B = "b" }, house.Id));
        Assert.Equal(", with a dowry of 800 credits received", YearMoments.DowrySays(w, new Marriage { Dowry = 8, DowryAgreed = 8, DowryFrom = other.Id }, house.Id));
        Assert.Equal(", with a dowry of 800 credits paid: your house agreed 3,200 and could find no more", YearMoments.DowrySays(w, new Marriage { Dowry = 8, DowryAgreed = 32, DowryFrom = house.Id }, house.Id));
        Assert.Equal($", with a dowry of 800 credits received: {other.Name} agreed 3,200 and could raise no more", YearMoments.DowrySays(w, new Marriage { Dowry = 8, DowryAgreed = 32, DowryFrom = other.Id }, house.Id));
        Assert.Equal(": the dowry of 3,200 credits agreed could not be raised", YearMoments.DowrySays(w, new Marriage { Dowry = 0, DowryAgreed = 32 }, house.Id));
    }
}
