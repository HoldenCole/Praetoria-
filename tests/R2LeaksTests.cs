using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2: developer text the players saw on screen. The Undo said "hire ceremonies ret ec72ef4e" after
/// hiring a master of ceremonies (the Paradox veteran); the great war's lines on the Office card began "[The War of the Reach]".</summary>
public class R2LeaksTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static readonly Regex Id = new(@"\bret_[0-9a-f]{8}\b|\bret [0-9a-f]{8}\b|\[[A-Z][^\]]*\]");

    [Fact]
    public void A_court_hire_on_the_Undo_says_the_person_and_the_post()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var offer = CourtSystem.Offers(w, Content.Names, house, CourtSystem.Ceremonies)[0];
        string hire = CommandWords.Of(w, Content, new RetainerCommand(me.Id, RetainerCommand.Hire, CourtSystem.Ceremonies, offer.Id, Content.Names));
        Assert.Equal($"hire {offer.Name} as master of ceremonies", hire);
        Assert.False(Id.IsMatch(hire), hire);
        Assert.Equal("let the physician go", CommandWords.Of(w, Content, new RetainerCommand(me.Id, RetainerCommand.Dismiss, CourtSystem.Physician, "", Content.Names)));
    }
}
