using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Wish 11 of the persona playtest (P4): a short word beside every figure, not only in its tooltip ("a column of +2 −1 +4 +4 with
/// icons only"). The words come from one table (<see cref="FigureWords"/>), so a store reads the same on every screen, and an answer's
/// chip says the word its own tooltip says.</summary>
public class WishLabelsGTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    [Fact]
    public void EachChipOfAnAnswer_CarriesItsWord_AndAChipThatIsAWordAlreadyCarriesNone()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!; house.Treasury.Credits = 25; house.Treasury.Materials = 20;
        var other = w.LivingCharacters().First(c => c.HouseId != house.Id);
        var ectx = new EvalContext(w, new Binding(me.Id).With("superior", other.Id), TestContent.Rng(), Content);
        var choice = new Choice { Id = "carry", Effects = new IEffect[] {
            new AdjustResourceEffect("self", Resource.Credits, -6), new AdjustResourceEffect("self", Resource.Materials, 4), new AdjustStressEffect("self", 10),
            new AdjustLegitimacyEffect("self", 2), new AdjustSkillEffect("self", "tactics", 1), new AdvanceCareerEffect("self"),
            new AdjustRelationshipEffect("superior", "self", 30), new AdjustCounterEffect("estate_offset:commons", 2) } };
        var items = ChoiceStakes.Items(choice, ectx, me);
        string Word(string kind) => FigureWords.Of(Assert.Single(items, i => i.Kind == kind));

        Assert.Equal("credits", Word("resource:credits"));
        Assert.Equal("materials", Word("resource:materials"));
        Assert.Equal("strain", Word("stress"));
        Assert.Equal("legitimacy", Word("legitimacy"));
        Assert.Equal("tactics", Word("skill:tactics"));
        Assert.Equal("regard", Word("regard"));
        Assert.Equal("with the commons", Word("estate:commons"));   // whose regard it is (round 1, A-09: "+2 magistrates")
        Assert.Equal("", Word("career"));   // "Step up" says itself
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_new_man")]
    [InlineData("the_circling_heir")]
    public void EveryNumberOnAReportsChoice_HasItsWord_AndTheTooltipSaysTheSameWord(string scenario)
    {
        var root = ContentLocator.FindContentDir();
        var tc = new TurnController(WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, scenario), 3), Content);
        tc.BeginTurn();
        int seen = 0;
        for (int year = 0; year < 3; year++)
        {
            foreach (var card in CourtProjection.Build(tc, Content).Briefing)
                foreach (var ch in card.Choices)
                    foreach (var it in ch.Items.Where(i => FigureWords.Numeric(i.Figure)))
                    {
                        string word = FigureWords.Of(it); seen++;
                        Assert.False(word.Length == 0, $"{card.Title}, \"{ch.Label}\": the chip {it.Kind} {it.Figure} has no word beside it");
                        Assert.DoesNotContain("—", word);
                        // the tooltip line of the chip says the same thing in full (a person's regard is said as "thinks better of you")
                        if (it.Kind is not ("regard" or "venture") && !it.Kind.StartsWith(ChoiceStakes.RegardOf) && !it.Kind.StartsWith("world") && !it.Kind.StartsWith("province") && !it.Kind.StartsWith("front"))
                            // an estate's chip says whose regard it is, "with the officers" (round 1, A-09), where its tooltip names "The Officers"
                            Assert.True(it.Words.Contains((word.StartsWith("with the ") ? word[9..] : word).TrimEnd('s'), StringComparison.OrdinalIgnoreCase) || (word == "strain" && it.Words.Contains("Strain")),
                                $"{it.Kind}: the chip says \"{word}\" and its tooltip \"{it.Words}\"");
                    }
            tc.EndTurn(); tc.BeginTurn();
        }
        Assert.True(seen > 0, "no report offered a number to label: the test proves nothing");
    }

    [Fact]
    public void ThePoolsAndTheStores_ReadTheSameWordEverywhere_CountingOneAsOne()
    {
        // the top bar's stores by their glyphs, and the same stores by their keys, as a chip names them
        Assert.Equal("credits", FigureWords.Of("credits", "2,500"));
        Assert.Equal("clout", FigureWords.Of("laurels", "4")); Assert.Equal("clout", FigureWords.Of(Resource.Influence, "4"));
        Assert.Equal("helium-3", FigureWords.Of("helium3")); Assert.Equal("rare earths", FigureWords.Of("rare_earths"));
        Assert.Equal("influence", FigureWords.Of("public-speaker", "2")); Assert.Equal("influence", FigureWords.Of("pool:influence", "2"));
        Assert.Equal("action", FigureWords.Of("scroll-quill", "1")); Assert.Equal("actions", FigureWords.Of("treasury_pool", "3"));
        Assert.Equal("agent", FigureWords.Of("pool:agents", "−1")); Assert.Equal("agents", FigureWords.Of("cowled", "2"));
        Assert.Equal("hull", FigureWords.Of("fleet", "1")); Assert.Equal("hulls", FigureWords.Of("fleet", "12"));
        Assert.Equal("", FigureWords.Of("padlock", "3"));   // a glyph that counts nothing has no word
        foreach (var r in Resource.All) Assert.False(string.IsNullOrEmpty(FigureWords.Of(r)), r);
    }

    [Fact]
    public void APlatesCost_TakesItsWordAfterItsNumber()
    {
        Assert.Equal("2 influence", FigureWords.With("public-speaker", "2"));   // the persona playtest: taking Brynn in, "−2 influence shown as an icon only"
        Assert.Equal("1 action", FigureWords.With("treasury_pool", "1"));
        Assert.Equal("1,200 credits in all", FigureWords.With("credits", "1,200 in all"));
        Assert.Equal("12 manpower a year", FigureWords.With("manpower", "12 a year"));
        Assert.Equal("3 yr", FigureWords.With("hourglass", "3 yr"));            // not a store: as it was
        Assert.Equal("2 lanes", FigureWords.With("hourglass", "2 lanes"));
        Assert.Equal("4 materials", FigureWords.With("materials", "4 materials"));   // a word already there is not said twice
        Assert.Equal("300 from the purse", FigureWords.With("swap-bag", "300"));    // paid from the head's own purse
        Assert.Equal("", FigureWords.With("credits", ""));
    }

    [Fact]
    public void WhatCameOfAnAnswer_SaysItsWordsToo()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var before = Changes.Take(w, Content);
        house.Treasury.Materials += 5; house.Legitimacy = Math.Min(100, house.Legitimacy + 3); me.Stress += 2;
        var items = Changes.Since(w, Content, before);
        Assert.Equal("materials", FigureWords.Of(Assert.Single(items, i => i.Kind == "resource:materials")));
        Assert.Equal("legitimacy", FigureWords.Of(Assert.Single(items, i => i.Kind == "legitimacy")));
        Assert.Equal("strain", FigureWords.Of(Assert.Single(items, i => i.Kind == "stress")));
    }
}
