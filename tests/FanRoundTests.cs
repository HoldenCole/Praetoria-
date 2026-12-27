using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the space-saga reader found the second time through (docs/ROADMAP.md, "Mended from their list"): scenes that did not know
/// what had happened, and a home lost or won back that nobody spoke of.</summary>
public class FanRoundTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static TurnController Start(string id = "the_old_lion", ulong seed = 2) { var tc = new TurnController(WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, id), seed), Content); tc.BeginTurn(); return tc; }
    private static House Other(World w) => w.Houses.Values.Where(h => h.Id != w.Protagonist!.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true } && Goals.WorldsHeld(w, h.Id) > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First();

    [Fact]
    public void WhenTheyDeclaredIt_TheTableDoesNotAskWhyYouDid()
    {
        foreach (bool ours in new[] { true, false })
        {
            var tc = Start(); var w = tc.World; var me = w.Protagonist!; var foe = Other(w); tc.EndTurn();
            w.Wars.RemoveAll(x => x.Involves(me.HouseId));
            w.Wars.Add(new War { HouseA = ours ? me.HouseId : foe.Id, HouseB = ours ? foe.Id : me.HouseId, Since = w.Turn + 1, BegunAtTurn = true });
            var scene = tc.BeginTurn().FirstOrDefault(b => b.Fired.Def.Id == "the_war_at_table");
            Assert.NotNull(scene);
            Assert.Equal(!ours, scene!.Fired.Version >= TableSystem.WarTheirs);
        }
    }

    [Fact]
    public void TheLastWorldLost_IsSpokenOf_ByTheOneWhoKeptTheKeys()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var foe = Other(w); tc.EndTurn();
        foreach (var h in w.HoldingsOf(me.HouseId).ToList()) h.OwnerId = foe.Id;
        w.HoldingsChanged(); w.Turn++;
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.HomeLost);   // given up, and no war of theirs took it
        var war = new War { HouseA = foe.Id, HouseB = me.HouseId, Since = w.Turn }; w.Wars.Add(war);
        war.Years.Add(new WarYear { Turn = w.Turn, Changed = { new WarChange { World = true, HoldingId = "x", FromId = me.HouseId, ToId = foe.Id } } }); w.HoldingsChanged();
        var s = Assert.Single(TableSystem.Scenes(w), x => x.Flag == TableSystem.HomeLost);
        Assert.Equal(Economy.HeadOf(w, foe)!.Id, s.AboutId); Assert.NotEqual(s.AboutId, s.SpeakerId);
        w.Turn--; Assert.Contains(tc.BeginTurn(), b => b.Fired.Def.Id == "twenty_three_keys");
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void DrydockNineTaken_IsAHomecoming_Once(bool rising)
    {
        var tc = Start("the_borrowed_name"); var w = tc.World; var yard = w.Holding("marrow_yards")!;
        Assert.NotEqual(w.Protagonist!.HouseId, yard.OwnerId);
        tc.EndTurn(); yard.OwnerId = w.Protagonist!.HouseId; if (rising) w.WorldFlags.Add("end_rising");
        Assert.Equal(!rising, tc.BeginTurn().Any(b => b.Fired.Def.Id == "the_curtain_on_deck_six"));
        tc.EndTurn(); Assert.DoesNotContain(tc.BeginTurn(), b => b.Fired.Def.Id == "the_curtain_on_deck_six");
    }

    [Fact]
    public void AStory_KnowsWhoTheHouseIsAtWarWith()
    {
        var w = Start("the_borrowed_name").World; w.Wars.RemoveAll(x => x.Involves(w.Protagonist!.HouseId));
        Assert.False(CampaignSystem.Holds(w, "war:marrow")); Assert.True(CampaignSystem.Holds(w, "!war:marrow"));
        w.Wars.Add(new War { HouseA = w.Protagonist!.HouseId, HouseB = "marrow", Since = w.Turn });
        Assert.True(CampaignSystem.Holds(w, "war:marrow"));
        // every telling that knows it has a card that does not offer the war again
        foreach (var v in Content.Text("deck_six_again")!.Versions.Where((_, i) => i is 0 or 2)) Assert.DoesNotContain("(war", v.Choices!["stand_ships_over_the_yard"]);
    }

    [Fact]
    public void AFriendAcrossTheLine_StillComesToSeeYou_AndANewcomerDoesNotYet()
    {
        var w = Start().World; var me = w.Protagonist!; var foe = Other(w); w.Turn = 4;
        var them = w.LivingCharacters().First(c => c.HouseId == foe.Id && c.Age >= 25 && w.MarriageOf(me.Id)?.Has(c.Id) != true);
        w.Wars.RemoveAll(x => x.Between(me.HouseId, foe.Id));
        w.Relationships.RemoveAll(r => r.FromId == them.Id && r.ToId == me.Id || r.FromId == me.Id && r.ToId == them.Id);
        w.Relationships.Add(new Relationship { FromId = them.Id, ToId = me.Id, Disposition = 95 });
        int before = Evenings.KindOf(w, me, them);
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id, Since = 4 });
        Assert.NotEqual(before, Evenings.KindOf(w, me, them));
        Assert.Equal(Evenings.Across, Evenings.KindOf(w, me, them));
        w.Wars.Clear(); them.HouseId = me.HouseId; them.JoinedTurn = w.Turn; Assert.Equal(Evenings.Any, Evenings.KindOf(w, me, them));
        w.Turn++; Assert.NotEqual(Evenings.Any, Evenings.KindOf(w, me, them));
    }

    [Fact]
    public void ADeathOfAge_IsNoChip_AndNamesRunOutSlowly()
    {
        var def = Content.Event("honoras_last_letter")!; Assert.All(def.Choices, c => Assert.Contains(c.Effects.OfType<KillEffect>(), k => k.By == "age"));
        var words = Content.ShipClasses.Words; var taken = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 300; i++) Assert.True(taken.Add(HullBook.Fresh("house_x", "frigate", words, taken)));
        Assert.DoesNotContain(taken, n => n.EndsWith(" II", StringComparison.Ordinal) || n.EndsWith(" IV", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0, 0)] [InlineData(9, 1)] [InlineData(-9, 2)]
    public void ALongWarOver_IsSignedInARoom_Once(int lead, int version)
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var foe = Other(w); tc.EndTurn();
        w.Wars.RemoveAll(x => x.Involves(me.HouseId)); w.Turn = 6;
        w.PastWars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id, Since = 2, Ended = 6, ScoreA = Math.Max(0, lead), ScoreB = Math.Max(0, -lead) });
        var card = Assert.Single(tc.BeginTurn(), b => b.Fired.Def.Id == TableSystem.PeaceCard);
        Assert.Equal(version, card.Fired.Version); Assert.Equal(Economy.HeadOf(w, foe)!.Id, card.Fired.Binding.All["foe_head"]);
        tc.EndTurn(); Assert.DoesNotContain(tc.BeginTurn(), b => b.Fired.Def.Id == TableSystem.PeaceCard);
    }

    [Fact]
    public void AShortWar_HasNoTreatyRoom_AndTheTakenAskForNothing()
    {
        var tc = Start(); var w = tc.World; var me = w.Protagonist!; var foe = Other(w); w.Turn = 6;
        w.PastWars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id, Since = 5, Ended = 6 });
        Assert.DoesNotContain(TableSystem.Scenes(w), s => s.Flag == TableSystem.PeaceMade);
        var kin = w.LivingCharacters().First(c => c.HouseId == me.HouseId && c.Id != me.Id && c.Age >= 18);
        Assert.False(FleetSystem.TakenSince(w, kin)); FleetSystem.Hold(w, kin, foe.Id); Assert.True(FleetSystem.TakenSince(w, kin));
        w.Turn++; Assert.False(FleetSystem.TakenSince(w, kin));
        // nobody whose house is at war with yours asks for a card
        var them = w.LivingCharacters().First(c => c.HouseId == foe.Id); w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id, Since = w.Turn });
        SchemeEnds.Raise(w, SchemeEnds.FoundFriend, them); Assert.False(w.HasFlag(SchemeEnds.Flag));
    }
}
