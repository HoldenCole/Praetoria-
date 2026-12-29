using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The accounts kept for the player (docs/HOUSEHOLD.md, "Kept by your steward").</summary>
public class KeptAccountsTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "scenarios"))) d = d.Parent;
        return Path.Combine(d!.FullName, "content");
    }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());
    private static (World w, TurnController tc) Play(string start, bool kept, int years, ulong seed = 3)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root(), start), seed); w.StewardKeeps = kept;
        var tc = new TurnController(w, Content); tc.BeginTurn();
        for (int y = 0; y < years; y++)
        {
            foreach (var item in tc.Briefing.ToList()) if (!item.Resolved && tc.Offer(item).FirstOrDefault(o => o.Available) is { } open) tc.Resolve(item, open.Choice.Id);
            tc.EndTurn(); tc.BeginTurn();
        }
        return (w, tc);
    }

    [Fact]
    public void A_house_left_alone_with_the_accounts_kept_grows_and_is_told_so()
    {
        // three games, not one: a single game may put a guest or a pirate in the year the first work would have been begun
        var pairs = new ulong[] { 2, 3, 4 }.Select(s => (kept: Play("the_old_lion", true, 8, s).w, mine: Play("the_old_lion", false, 8, s).w)).ToList(); var (kept, mine) = pairs[1];
        int Works(World w) => w.HoldingsOf(w.Protagonist!.HouseId).Sum(h => h.Buildings.Count);
        Assert.All(pairs, p => Assert.True(Works(p.kept) >= Works(p.mine)));
        int with = pairs.Sum(p => Works(p.kept)), without = pairs.Sum(p => Works(p.mine)); Assert.True(with > without + 2, $"{with} works kept, {without} left alone");
        Assert.NotNull(kept.House(kept.Protagonist!.HouseId)!.Kept); Assert.Null(mine.House(mine.Protagonist!.HouseId)!.Kept);
        Assert.False(kept.House(kept.Protagonist.HouseId)!.Treasury.Credits < 0);
    }

    [Fact]
    public void What_the_year_ahead_foretells_is_what_the_steward_does()
    {
        var (w, tc) = Play("the_old_lion", true, 1); var house = w.House(w.Protagonist!.HouseId)!;
        house.Treasury.Credits += 400; house.Treasury.Materials += 100;
        var ahead = tc.Household.StewardAhead(w, house); Assert.Contains(ahead, a => a.what.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal));
        tc.EndTurn(); Assert.StartsWith("Began", house.Kept!.LastReport.Replace("Enlarged", "Began"));
        Assert.Equal(1, house.Duties.Count(d => d.Role == HouseholdSystem.Steward) + 1);
    }

    [Fact]
    public void A_steward_named_by_the_player_does_the_work_instead()
    {
        var (w, tc) = Play("the_old_lion", true, 1); var house = w.House(w.Protagonist!.HouseId)!;
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != w.ProtagonistId && c.Age >= 18);
        house.Duties.RemoveAll(d => d.Role == HouseholdSystem.Steward); house.Duties.Add(new Duty { Role = HouseholdSystem.Steward, HolderId = kin.Id, Since = w.Turn });
        string was = house.Kept!.LastReport; tc.EndTurn();
        Assert.DoesNotContain("Began", house.Kept?.LastReport ?? ""); Assert.NotEqual("", house.Duty(HouseholdSystem.Steward)?.LastReport ?? "");
    }
}
