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
