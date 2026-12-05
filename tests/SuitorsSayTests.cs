using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Suitors and betrothals said where they are wanted (docs/QOL_PLAYTEST.md, item 13): a betrothal says to whom and the year of
/// the wedding, and that year is the year it comes; a dowry the house cannot pay is known before a suit is begun.</summary>
public class SuitorsSayTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    [Fact]
    public void A_betrothal_says_the_year_of_the_wedding_and_the_wedding_comes_then()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!; me.Age = Math.Min(me.Age, 50);
        var child = new Character { Id = "betrothed_kin", Name = "Pia Castellan", HouseId = me.HouseId, Age = 14, Sex = "female", FatherId = me.Id };
        w.Characters[child.Id] = child; w.House(me.HouseId)!.Members.Add(child.Id);
        var theirs = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && !w.Foreign(h.Id) && !w.AtWar(h.Id, me.HouseId)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var boy = new Character { Id = "betrothed_other", Name = "Tiber Oriel", HouseId = theirs.Id, Age = 17, Sex = "male" };
        w.Characters[boy.Id] = boy; theirs.Members.Add(boy.Id);
        w.Courtships.Add(new Courtship { SuitorId = child.Id, TargetId = boy.Id, Betrothed = true, Since = w.Turn });
        int weds = CourtshipSystem.WedsIn(w, CourtshipSystem.BetrothalOf(w, child.Id)!);
        Assert.Equal(w.Turn + CourtshipSystem.Adult - 14, weds);
        Assert.Equal($"Promised to {boy.Name}, weds in year {weds}", CourtshipSystem.PromisedSays(w, child.Id));
        Assert.Equal($"Promised to {child.Name}, weds in year {weds}", CourtshipSystem.PromisedSays(w, boy.Id));
        for (int guard = 0; guard < 10 && w.MarriageOf(child.Id) == null; guard++)
        {
            int year = w.Turn; tc.EndTurn();
            if (w.MarriageOf(child.Id) != null) { Assert.Equal(weds, year); break; }
            Assert.True(CourtshipSystem.Promised(w, child.Id), $"the betrothal held until year {year}");
            tc.BeginTurn();
        }
        Assert.NotNull(w.MarriageOf(child.Id)); Assert.Equal("", CourtshipSystem.PromisedSays(w, child.Id));
    }

    [Fact]
    public void What_the_house_can_put_to_a_dowry_is_its_treasury_and_the_purse_if_it_pays_from_the_purse()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        house.Treasury.Credits = 5; me.Purse = 30; house.DowryFromPurse = false;
        Assert.Equal(5, CourtshipSystem.DowryMeans(w, me));
        house.DowryFromPurse = true;
        Assert.Equal(35, CourtshipSystem.DowryMeans(w, me));
    }
}
