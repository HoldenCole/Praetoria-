using Praetoria.Core.Commands;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Reach deals one person at most three slights a year (NeedleRivalCommand.MostAYear). Round 3: after a seizure, twenty houses
/// each slighted the new Emperor in the same year, and the year's chronicle was a page of insults.</summary>
public class SlightCapTests
{
    [Fact]
    public void After_a_seizure_the_new_emperor_is_slighted_no_more_than_three_times_a_year()
    {
        var (tc, w, me, _, _) = R2ImperiumFTests.Seized();
        for (int y = 0; y < 3; y++) R2ImperiumFTests.Year(tc);
        // a slight dealt to the head is told in the chronicle with the dealer's words; before the cap, eighteen to twenty-two such lines
        // stood in every year of this run, and now no more than the cap (and a little room for another quoted line naming the head)
        for (int year = 1; year < w.Turn; year++)
        {
            int told = w.History.Count(h => h.Turn == year && h.Text.Contains(me.Name, System.StringComparison.Ordinal) && h.Text.Contains('“'));
            Assert.True(told <= NeedleRivalCommand.MostAYear + 2, $"year {year}: {told} quoted lines about the head");
        }
    }

    [Fact]
    public void The_count_of_a_years_slights_starts_again_with_the_year()
    {
        var (_, w, me, _, _) = R2ImperiumFTests.Seized();
        var others = w.LivingCharacters().Where(c => c.Id != me.Id).Take(3).ToList();
        foreach (var o in others) new NeedleRivalCommand(o.Id, me.Id).Execute(new CommandContext(w, TestContent.Rng()));
        Assert.Equal(3, NeedleRivalCommand.SlightedThisYear(w, me.Id));
        w.Turn++;
        Assert.Equal(0, NeedleRivalCommand.SlightedThisYear(w, me.Id));
    }
}
