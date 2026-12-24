using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What an aim met is worth (docs/GOALS.md, "When an aim is met").</summary>
public class AimPayoffTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (TurnController tc, World w, Character p, House house) Met(string aim = HouseAims.Mend)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var tc = new TurnController(w, Content); tc.BeginTurn();
        var p = w.Protagonist!; var house = w.House(p.HouseId)!;
        w.Aim = new HouseAim { Id = aim, HeadId = p.Id, Since = w.Turn, Done = { aim }, MetTurn = w.Turn, MetTitle = "Mend the house's money" };
        AimPayoff.Pay(w, house, p, aim, "Mend the house's money");
        return (tc, w, p, house);
    }

    [Fact]
    public void WhatTheHouseIsKnownFor_IsALineOfItsLedger_AndOnlyOfItsOwn()
    {
        var (_, w, _, house) = Met(); var eco = new Economy(Content.Holdings);
        var line = Assert.Single(eco.Compute(w, house.Id).Lines, l => l.Kind == AimPayoff.Kind);
        Assert.Equal(AimPayoff.KnownFor(HouseAims.Mend), line.Source); Assert.Equal(AimPayoff.Gain(HouseAims.Mend).Credits, line.Delta.Credits);
        Assert.DoesNotContain(w.Houses.Keys.Where(h => h != house.Id && !World.Outsider(h)), h => eco.Compute(w, h).Lines.Any(l => l.Kind == AimPayoff.Kind));
        AimPayoff.Pay(w, house, w.Protagonist!, HouseAims.Mend, "again");
        Assert.Single(w.Honours);   // one head is known for one thing once
    }

    [Fact]
    public void TheYearAfter_OpensOnTheScene_WithTheHarderAims_AndTheAnswerTakesOneUp()
    {
        var (tc, w, p, house) = Met();
        w.Aim!.Since = w.Turn; tc.EndTurn(); tc.BeginTurn();
        var item = Assert.Single(tc.Briefing, b => b.Fired.Def.Id == "the_aim_is_met");
        Assert.Contains("ledger", Content.Text("the_aim_is_met")!.Versions[item.Fired.Version - 1].Body);   // told as what it was
        Assert.False(w.HasFlag(AimPayoff.Flag)); Assert.Equal("", w.Aim!.Untold);
        Assert.DoesNotContain(w.Characters.Values, c => c.Flags.Contains(AimPayoff.KinFlag) || c.Flags.Contains(AimPayoff.FoeFlag));
        var offered = tc.Engine.OfferChoices(item.Fired, w);
        Assert.InRange(offered.Count, 3, 6);   // every harder aim not yet reached, and the rest
        Assert.All(offered, o => Assert.True(o.Available));
        Assert.Contains(offered, o => o.Choice.Id == "make_the_fortune");   // nearest what was met
        Assert.True(tc.Resolve(item, "make_the_fortune"));
        Assert.Equal(AimPayoff.Fortune, w.Aim!.Id); Assert.Equal(p.Id, w.Aim.HeadId); Assert.Contains(HouseAims.Mend, w.Aim.Done);
        var g = HouseAims.For(w, Content, p, house, w.Aim)!; Assert.Equal(AimPayoff.TitleOf(AimPayoff.Fortune), g.Title); Assert.Equal(3, g.Steps.Count); Assert.False(g.Reached);
        tc.EndTurn(); tc.BeginTurn();
        Assert.DoesNotContain(tc.Briefing, b => b.Fired.Def.Id == "the_aim_is_met");
        Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(AimPayoff.OfferPrefix));
        Assert.Equal(AimPayoff.Fortune, w.Aim!.Id);   // it stands until it is met
    }

    /// <summary>An enemy in the field sends no clerks and pays no calls (the price trend, 2026-12-24).</summary>
    [Theory]
    [InlineData(HouseAims.Mend, "exchanged, with a message")]
    [InlineData("the_old_lion", "in the middle of a war")]
    public void MetInAWarWithTheOneWhoLikesYouLeast_TheSceneKnowsOfTheWar(string met, string says)
    {
        var (_, w, p, house) = Met(); w.Aim!.Untold = met;
        var (kin, foe) = AimPayoff.Due(w, Content)!.Value;
        string Told() { AimPayoff.Raise(w, Content, kin, foe); return Content.Text("the_aim_is_met")!.Versions.First(v => w.HasFlag(v.If)).Body; }
        Assert.DoesNotContain(says, Told());
        w.Wars.Add(new War { HouseA = house.Id, HouseB = foe.HouseId, Since = w.Turn });
        Assert.Contains(says, Told());
    }

    [Fact]
    public void EveryGreatAim_IsSaidInSteps_AndEveryAimHasItsOwnWords()
    {
        var (_, w, p, house) = Met();
        foreach (string id in AimPayoff.Great)
        {
            AimPayoff.Take(w, id); var g = HouseAims.For(w, Content, p, house, w.Aim!)!;
            Assert.Equal(id, w.Aim!.Id); Assert.InRange(g.Steps.Count, 3, 4);
            Assert.All(g.Steps, s => { Assert.False(string.IsNullOrWhiteSpace(s.Stands), id + ": " + s.Text); Assert.False(string.IsNullOrWhiteSpace(s.Target)); Assert.DoesNotContain("—", s.Text + s.Stands); });
        }
        var told = Content.Text("the_aim_is_met")!.Versions.Select(v => v.If[AimPayoff.MetPrefix.Length..]).ToHashSet();
        foreach (string id in HouseAims.Order.Concat(AimPayoff.Great).Concat(new[] { "the_new_man", "the_old_lion", "the_circling_heir", "the_fallen_house", "the_risen_officer", "the_imperial_court", "the_academy", "the_institute" }))
            Assert.Contains(id, told);
        var choices = Content.Events.Single(e => e.Id == "the_aim_is_met").Choices;
        foreach (string id in AimPayoff.Great) Assert.Contains(choices, c => c.Effects.OfType<TakeAimEffect>().Any(t => t.Aim == id));
    }

    [Fact]
    public void AGreatAimMet_BringsStanding_AndTheSaveKeepsWhatTheHouseIsKnownFor()
    {
        var (_, w, p, house) = Met(); int was = house.Legitimacy;
        AimPayoff.Pay(w, house, p, AimPayoff.Law, "Write the law of the Reach");
        Assert.True(house.Legitimacy > was || was >= 100);
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(2, back.Honours.Count); Assert.Equal(AimPayoff.Law, back.Aim!.Untold);
    }
}
