using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The QA pass of the Laws, Houses, House and Exchange windows (a browser script played The Old Lion for twelve years and a
/// reviewer read every picture): each fix has a test here that fails without it. The finding each answers is in its name.</summary>
public class QaWindowsLawsHousesTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static string Src(params string[] path) => File.ReadAllText(Path.Combine(new[] { ContentLocator.FindContentDir(), ".." }.Concat(path).ToArray()));
    private static string Razor(string name) => Src("src", "Web", "Components", name + ".razor");
    private static string Css(string name) => Src("src", "Web", "wwwroot", "css", "win", name + ".css");
    /// <summary>The declarations of the last rule in a stylesheet whose selector list is exactly <paramref name="selector"/>.</summary>
    private static string Rule(string css, string selector)
    {
        int at = -1; for (int i = css.IndexOf(selector + " {", StringComparison.Ordinal); i >= 0; i = css.IndexOf(selector + " {", i + 1, StringComparison.Ordinal))
            if (i == 0 || css[i - 1] is '\n' or ' ' or '}') at = i;
        Assert.True(at >= 0, $"no rule for {selector}");
        int open = css.IndexOf('{', at), close = css.IndexOf('}', open); return css[(open + 1)..close];
    }

    private static (World w, TurnController tc, Character me, House mine) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!;
        return (w, tc, me, w.House(me.HouseId)!);
    }

    // ---------------- 1, 2. the Laws window: a cost reads whole ----------------

    [Fact]
    public void Laws1_APlatesCost_ReadsWhole_ItsSlotTakesItsWords_AndTheNameHasALineOfItsOwn()
    {
        string css = Css("laws");
        // the slot was 34px wide at every width and "2 influence" ran left under the marks: the plates read "fluence"
        string slot = Rule(css, ".laws-win .lw-lad .lw-pc, .laws-win .lw-lad .lw-in");
        Assert.Contains("width: auto", slot); Assert.Contains("min-width: 2.2667rem", slot);
        // a ladder that can be pressed sets its name on a line of its own above the marks and the cost, at every width of the window
        Assert.Contains("flex-wrap: wrap", Rule(css, ".laws-win .lw-lad:not(.ro) .lw-pl"));
        Assert.Contains("flex: 1 0 100%", Rule(css, ".laws-win .lw-lad:not(.ro) .lw-pl:not(.on) .lw-pn"));
        Assert.Contains("height: auto", Rule(css, ".laws-win .lw-lad:not(.ro)"));
        Assert.Contains("grid-template-rows: auto auto", Rule(css, ".laws-win .lw-row:has(> .lw-lad:not(.ro))"));
        // the cost keeps its word (docs/VISUAL_SYSTEM.md rule 10): it is not folded to the glyph to fit
        Assert.Contains("@l.Cost<i class=\"fw\">influence</i></span>", Razor("LawsScreen"));
    }

    [Fact]
    public void Laws2_TheEstatesStepPlate_IsAsWideAsTheLongestStepWithItsCost()
    {
        string css = Css("laws");
        // "Customary peace 2 influence" is 252px (16.8rem) with its glyphs; at 12.5rem the plates read "2 influenc"
        foreach (var cols in new[] { "grid-template-columns: 2.6667rem 17rem;", "grid-template-columns: 2.4rem 17rem;" }) Assert.Contains(cols, css);
        Assert.DoesNotContain("12.5333rem", Rule(css, ".es2-step"));
        // no law that moves them takes the step's width, so the rows' right edges line up: 2.6667 + .5333 + 17, and 2.4 + .5333 + 17
        Assert.Contains(".es2-none { display: block; width: 20.2rem;", css); Assert.Contains("width: 19.9333rem", Rule(css, ".es2-none"));
        // the width holds while the step's name is cut at 15 letters and a law costs one figure
        Assert.Contains("return s.Length <= 15 ? s : PlateName(name);", Razor("LawsScreen"));
        Assert.All(Content.Policies.Laws, l => Assert.InRange(l.Cost, 0, 9));
    }

    // ---------------- 3. the Laws window: a tab's badge counts its list ----------------

    [Fact]
    public void Laws3_TheReachTab_CountsTheLawsOfTheReach_AsTheHeaderAndTheSectionDo()
    {
        string src = Razor("LawsScreen");
        // "The Reach 4" beside "20 Reach laws" and "The law of the Reach 20": the badge counted the Acts carried, which nothing said
        Assert.Contains("new(\"reach\", \"The Reach\", \"columns\", reachLaws > 0 ? reachLaws.ToString() : \"\"", src);
        Assert.DoesNotContain("carried > 0 ? carried.ToString() : \"\"", src);
        Assert.Contains("new(\"columns\", reachLaws.ToString(), \"Reach laws\"", src);   // the header's figure, the same count
        Assert.Contains("<Section Title=\"The law of the Reach\" Count=\"@reach.Count.ToString()\"", src);
    }

    // ---------------- 4. the Houses window: a name on one line beside its arms ----------------

    [Fact]
    public void Houses4_TheHiddenWordHouse_IsAnInlineOfNoSize_NotABoxOfItsOwn()
    {
        string css = Css("houses");
        // the name's two-line box (-webkit-box) set an inline-block of no width on a line of its own, and every name dropped under its row
        Assert.Contains("-webkit-box", Rule(css, ".hu-win .ui-table.standings td.hn b"));
        Assert.DoesNotContain("hu-hw { display: inline-block", css);
        Assert.Contains(".hu-win .ui-table.standings .hu-hw { display: inline; font-size: 0; }", css);
        Assert.Contains(".hu-hw { display: inline; font-size: 0; }", css);
        Assert.Contains("<span class=\"hu-hw\">House </span>", Razor("HousesScreen"));   // still in the text, for the scripts and a reader
    }

    [Fact]
    public void Houses4_TheWealthCell_HoldsItsFigureAndItsMarks_AndTheNameKeepsItsRoom()
    {
        string css = Css("houses");
        // "about 24,000" and its four marks are 126px: at 7.6rem the marks ran under the next column's glyphs
        Assert.Contains("width: 9.8rem", Rule(css, ".hu-win .ui-table.standings .hu-c-wealth"));
        Assert.Contains("white-space: nowrap", Rule(css, ".hu-win .ui-table.standings .hu-c-wealth"));
        // the room comes from the short figures where their bars are gone, not from the name (House Castellan and YOU, 143px, at 1600 wide)
        Assert.Contains("width: 3.4rem", Rule(css, ".hu-win .ui-table.standings .hu-c-n, .hu-win .ui-table.standings .hu-c-seats"));
        Assert.Contains("width: 3.8rem", Rule(css, ".hu-win .ui-table.standings .hu-c-to"));
        Assert.Contains(".hu-win .ui-table.standings .hu-c-rank { width: 6.6rem; }", css);   // "First Citizen" still fits at the wide size
        int narrow = css.IndexOf("@container hw (max-width: 52rem)", StringComparison.Ordinal);
        Assert.True(narrow > 0 && css.IndexOf("hu-c-n, .hu-win .ui-table.standings .hu-c-seats { width: 3.4rem; }", StringComparison.Ordinal) > narrow);
    }

    // ---------------- 5. a named man is he, not "them" or "its" ----------------

    [Fact]
    public void Houses5_AHeadAskedForCoin_IsHeOrShe_AndTheTreasuryIsHisHouses()
    {
        string src = Razor("HousesScreen");
        Assert.Contains("$\"Ask {theirHead.Name} for coin from {Pronoun.His(theirHead)} house's treasury\"", src);
        Assert.DoesNotContain("$\"Ask {headName} for coin from its treasury\"", src);
        Assert.Contains("$\"Promise {Pronoun.Him(kid)} to one of yours\"", src);
        Assert.DoesNotContain("They keep their name and are raised in your house", src);
        // the words as a man and a woman read them
        var (w, _, _, _) = Start(); var lucius = w.LivingCharacters().First(c => c.Sex == "male");
        var woman = w.LivingCharacters().First(c => c.Sex == "female");
        Assert.Equal("his house's treasury", $"{Pronoun.His(lucius)} house's treasury"); Assert.Equal("her", Pronoun.Him(woman));
    }

    [Fact]
    public void House5_TheHouseholdAndThePurses_SayHeOrSheOfOneWhoIsNamed()
    {
        string hh = Razor("HouseholdPanel");
        // "Ask them" on Lucius Aurelian's row; the mentor, those taken in and those who ask for a place, the same
        foreach (var gone in new[] { "Label=\"Ask them\"", "Label=\"Leave them\"", "has you under their wing", "Label=\"Send them home\"", "Label=\"Take them in\"", "Tip=\"Turn them away\"",
                                     "\"the house of their birth is gone\"", "you are bringing them on", "this is the last year they will wait", "They take your name and stand in the line" })
            Assert.DoesNotContain(gone, hh);
        Assert.Contains("Label=\"@($\"Ask {Pronoun.Him(sx)}\")\"", hh);
        Assert.Contains("Label=\"@($\"Leave {Pronoun.Him(mentor)}\")\"", hh);
        Assert.Contains("$\"has you under {Pronoun.His(mentor)} wing\"", hh);
        string wp = Razor("WealthPanel");
        foreach (var gone in new[] { "Label=\"Pay them back\"", "\"you owe them \"", "lend it, borrow of them", "in their purse", "Tip=\"The house pays what they owe\"", "\"They would lend it",
                                     "It is theirs to do as they like with", "They pay it back as they can", "They owe you nothing more", "Out of their own purse into yours", "of their own, worth" })
            Assert.DoesNotContain(gone, wp);
        Assert.Contains("Label=\"@($\"Pay {Pronoun.Him(c)} back\")\"", wp); Assert.Contains("lend it, borrow of {Pronoun.Him(c)}", wp);
        Assert.DoesNotContain("While you keep it, they think", wp); Assert.Contains("While you keep it, {Pronoun.He(theirHead)} {Pronoun.Verb(theirHead, \"think\", \"thinks\")}", wp);
        Assert.Contains("You may give or lend them some of yours, borrow of them", wp);   // the purses of the house, many, are "them"
        Assert.Contains("Pay him back", Src("tools", "browser", "register.js"));   // the script presses the plate by its words
    }

    // ---------------- 6, 7. the Ledger: its count, and the year's end whole ----------------

    [Fact]
    public void House6_CoinInAndOut_CountsTheRowsItShows()
    {
        string src = Razor("HouseScreen");
        // "Coin in and out 11" over 12 rows: "Fuel for the fleet 0" has goods in it and is shown, so it is counted
        Assert.Contains("<Section Title=\"Coin in and out\" Count=\"@ledLines.Count.ToString()\"", src);
        Assert.DoesNotContain("lg.Lines.Count(l => l.Delta.Credits != 0)", src);
        Assert.Contains("@foreach (var (l, lw) in ledLines)", src);   // the rows, one a line of the ledger
        // the rows are the ledger's lines, every one: the projection gives them to the window as they are
        var (w, tc, _, _) = Start(); var lg = CourtProjection.Build(tc, Content).Ledger!;
        Assert.NotEmpty(lg.Lines);
    }

    [Fact]
    public void House7_TheYearsEnd_ReadsWhole_NeverCutToAnEllipsis()
    {
        string end = Rule(Css("house"), ".hs-led-end-n");
        Assert.DoesNotContain("nowrap", end); Assert.DoesNotContain("ellipsis", end); Assert.DoesNotContain("overflow: hidden", end);
        Assert.Contains("align-self: stretch", end);   // the three cells of the row stretch to the tallest, so their rule stays one line
        Assert.Contains("align-self: stretch", Rule(Css("house"), ".hs-led-src.end"));
        Assert.Contains("<span class=\"hs-led-end-n\">it holds @Money.Held(house.Treasury) now, @SgX(yearX) in the year ahead</span>", Razor("HouseScreen"));
    }

    // ---------------- 8, 9, 10. the Purse and the plinth say what is true ----------------

    [Fact]
    public void House8_TheWealthFigure_SaysTheHousesDebt_NotNoDebtBesideASonWhoOwes()
    {
        string src = Razor("HouseScreen");
        Assert.Contains("Sub: lg.Debt > 0 ? $\"the house owes {Money.Show(lg.Debt)}\" : \"the house owes nothing\"", src);
        Assert.DoesNotContain(" : \"no debt\"", src);
        Assert.Contains("\\nThe house's debt: {(lg.Debt > 0 ?", src);
    }

    [Fact]
    public void House9_TheAllowancePlates_SayEach_AndTheLineMultipliesItOut()
    {
        string src = Razor("WealthPanel");
        Assert.Contains("Note=\"@(a => Money.Show(WealthSystem.AllowanceOf(a)) + \" each\")\"", src);
        Assert.Contains("{Money.Show(each)} each\")} to {Counted.Of(grown, \"grown member\")}, {Money.Show(bill)} a year", src);
        // the sum the line says is each one's allowance times the grown members, the head apart: the engine's own bill
        var (w, _, me, mine) = Start();
        int grown = WealthSystem.Members(w, mine).Count(x => x.Id != me.Id);
        foreach (var a in WealthSystem.Allowances) { mine.Allowance = a; Assert.Equal(WealthSystem.AllowanceOf(a) * grown, WealthSystem.AllowanceBill(w, mine)); }
    }

    [Fact]
    public void House10_TheRichest_IsTheRichest_NotThe1stRichest()
    {
        Assert.Equal("the richest", Counted.Richest(1));
        Assert.Equal("the 2nd richest", Counted.Richest(2)); Assert.Equal("the 3rd richest", Counted.Richest(3));
        Assert.Equal("the 11th richest", Counted.Richest(11)); Assert.Equal("the 22nd richest", Counted.Richest(22));
        string src = Razor("HouseScreen");
        Assert.Contains("and is {Counted.Richest(lg.Rank)} of {lg.Houses} houses", src);
        Assert.Contains("{Cap(Counted.Richest(lg.Rank))} of {lg.Houses} houses", src);
        Assert.DoesNotContain("{Ordinal(lg.Rank)} richest", src);
        Assert.Contains("Your house was {Counted.Richest(r)} as year {y} ended.", Src("src", "Core", "Presentation", "OverTime.cs"));
    }

    [Fact]
    public void House10_OneWhoWantedTheHouseRichAgain_WantsAFortuneOfHerOwn_OnceItIs()
    {
        var (w, tc, me, mine) = Start();
        var ysolde = w.Char("ysolde_castellan")!;
        // a poor house at the start: the want is true, and it stands
        Assert.True(mine.Treasury.Credits < AmbitionSystem.RestoredAt);
        Assert.Equal("restore_house_fortunes", ysolde.Ambition);
        AmbitionSystem.RichAgain(w); Assert.Equal("restore_house_fortunes", ysolde.Ambition);
        // the head's own aim of it, set apart: it is reckoned by the house's worth (OwnAim)
        me.Ambition = "restore_house_fortunes";
        // the house rich again, past where she stops giving to it: as the year opens she wants a fortune of her own
        mine.Treasury.Credits = AmbitionSystem.RestoredAt * 4;
        tc.EndTurn(); tc.BeginTurn();
        Assert.True(mine.Treasury.Credits >= AmbitionSystem.RestoredAt);
        Assert.Equal("amass_a_fortune", ysolde.Ambition);
        Assert.Equal("a fortune of her own", AmbitionSystem.Wants(ysolde.Ambition, ysolde));
        Assert.Equal("restore_house_fortunes", me.Ambition);
        // what the House window's Household row says of her is no longer "wants to see the house rich again"
        Assert.DoesNotContain("rich again", "wants " + AmbitionSystem.Wants(ysolde.Ambition, ysolde));
    }

    // ---------------- 11. the spymaster's "none" ----------------

    [Fact]
    public void House11_NoOldReports_IsNone_NotNought()
    {
        Assert.Contains("we have reports of, {Counted.NoneOr(stale)} {Counted.Are(stale)} old.", Src("src", "Core", "Presentation", "AdvisorReports.cs"));
        var (w, _, _, mine) = Start();
        mine.Duties.RemoveAll(d => d.Role == HouseholdSystem.Spymaster);
        var seen = GalaxyProjection.Fleets(w).Where(f => !f.IsPlayer).ToList(); int stale = seen.Count(f => f.Confidence < 50);
        string line = AdvisorReports.Build(w, Content).First(r => r.Role == HouseholdSystem.Spymaster).Line;
        Assert.DoesNotContain(", 0 are old", line);
        if (seen.Count > 0) Assert.Contains($"we have reports of, {(stale == 0 ? "none are" : stale == 1 ? "1 is" : stale + " are")} old.", line);
    }

    // ---------------- 12, 13. the Exchange ----------------

    [Fact]
    public void Exchange12_TheTermsOfTrade_AreALineOfText_NoSpaceBeforeTheirComma()
    {
        string css = Css("exchange");
        // the band's notes are flex rows whose gap stands for a space; the terms' comma took one before it ("you pay −6% , get −15%")
        Assert.Contains("display: inline-flex", Rule(css, ".ex-win .ui-sec-r > span"));
        Assert.Contains("display: block", Rule(css, ".ex-win .ui-sec-r > span.ex-terms"));
        Assert.Contains("<Right><span class=\"ex-terms\"", Razor("ExchangeScreen"));
        Assert.Contains("%</b>, get <b>", Razor("ExchangeScreen"));
    }

    [Fact]
    public void Exchange13_FoundAVenture_HasOneCount_AndItsNeverPaysBackAgrees()
    {
        string src = Razor("ExchangeVentures");
        // "Found a venture 13" beside "14 can be founded now": the section keeps the true count, at its right, and no badge of rows
        Assert.Contains("<Section Title=\"Found a venture\" Info=", src);
        Assert.DoesNotContain("<Section Title=\"Found a venture\" Count=", src);
        Assert.Contains("<Right><span data-found-count=\"@kindsNow\"", src);
        Assert.Contains("$\"{never} that never {(never == 1 ? \"pays\" : \"pay\")} back\"", src);
    }
}
