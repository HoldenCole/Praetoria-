using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Xunit;

namespace Praetoria.Tests;

/// <summary>
/// The creator shows what its choices would make of a start's protagonist while they are made (docs/VISUAL_SYSTEM.md 10: the header's
/// portrait, line and trait tiles, the lit tiles and cards). It reads <see cref="CreationPreview"/>; these hold that preview to what
/// <see cref="CharacterCreation.Apply"/> really makes of the protagonist when the saga begins, in every start, and hold the creator to
/// sending nothing for traits left as the start wrote them.
/// </summary>
public class CreationPreviewTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static readonly string[] Starts = { "the_academy", "the_institute", "the_old_lion", "the_circling_heir", "the_imperial_court", "the_fallen_house", "the_new_man", "the_risen_officer" };

    private static Character Protagonist(Scenario sc) => sc.Characters.First(c => c.Id == sc.ProtagonistId);

    /// <summary>The option sets a player can make in the creator: nothing, a name and a sex, each background alone (whose leanings stand in
    /// for a service and an ambition not chosen), a service and an ambition chosen over a background's leaning, and traits chosen with a
    /// background adding its own.</summary>
    private static IEnumerable<CreationOptions> Choices()
    {
        yield return new CreationOptions();
        yield return new CreationOptions { Name = "  Vale Orsini ", Sex = "female" };
        foreach (var b in Content.Backgrounds.Defs) yield return new CreationOptions { BackgroundId = b.Id };
        yield return new CreationOptions { BackgroundId = "old_blood", CareerTrack = "stewardship", Ambition = "win_a_great_love" };
        yield return new CreationOptions { BackgroundId = "soldiers_child", Nature = new() { "Cruel", "Just" }, Aptitude = new() { "Diplomat" } };
        yield return new CreationOptions { BackgroundId = "upjumped", Nature = new() { "Loyal" }, Aptitude = new() { "Orator", "Schemer" }, CareerTrack = "law" };
    }

    [Fact]
    public void ThePreview_IsWhatTheSagaBeginsWith_InEveryStart()
    {
        foreach (var id in Starts)
        {
            foreach (var o in Choices())
            {
                var shown = CreationPreview.Of(Protagonist(ScenarioLoader.LoadFromContent(Root, id)), o, Content);
                var world = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, id), 1);
                CharacterCreation.Apply(world, Content, o);
                var p = world.Protagonist!; string what = $"{id} with {o.BackgroundId ?? "no background"}, {o.Name ?? "no name"}, {string.Join("/", o.Nature)}";
                Assert.True(p.Name == shown.Name, $"{what}: name {shown.Name} shown, {p.Name} begun");
                Assert.True(p.Sex == shown.Sex, $"{what}: sex {shown.Sex} shown, {p.Sex} begun");
                Assert.True(p.CareerTrack == shown.Track, $"{what}: service {shown.Track} shown, {p.CareerTrack} begun");
                Assert.True(p.Ambition == shown.Ambition, $"{what}: ambition {shown.Ambition} shown, {p.Ambition} begun");
                Assert.True(p.NatureTraits.SetEquals(shown.Nature), $"{what}: natures {string.Join(",", shown.Nature)} shown, {string.Join(",", p.NatureTraits)} begun");
                Assert.True(p.AptitudeTraits.SetEquals(shown.Aptitude), $"{what}: aptitudes {string.Join(",", shown.Aptitude)} shown, {string.Join(",", p.AptitudeTraits)} begun");
                Assert.Equal(o.BackgroundId, shown.Background?.Id);
            }
        }
    }

    [Fact]
    public void TraitsLeftOrPutBackAsWritten_GoNowhere_AndAnyOtherChoiceGoesWhole()
    {
        var written = new[] { "Honorable", "Proud" };
        Assert.Empty(CreationPreview.Chosen(new List<string>(), written));                      // nothing touched
        Assert.Empty(CreationPreview.Chosen(new List<string> { "Proud", "Honorable" }, written));   // put back as they were, in another order
        Assert.Equal(new[] { "Proud" }, CreationPreview.Chosen(new List<string> { "Proud" }, written));
        Assert.Equal(new[] { "Honorable", "Cruel" }, CreationPreview.Chosen(new List<string> { "Honorable", "Cruel" }, written));
        Assert.Equal(new[] { "Cruel" }, CreationPreview.Chosen(new List<string> { "Cruel" }, Array.Empty<string>()));
    }

    [Fact]
    public void AStartLeftAlone_IsBegunWithNoChoiceAtAll()
    {
        // what the creator sends when nothing is touched, or the start's own traits are put back: CharacterCreation is not called at all
        foreach (var id in Starts)
        {
            var p = Protagonist(ScenarioLoader.LoadFromContent(Root, id));
            var o = new CreationOptions { Nature = CreationPreview.Chosen(p.NatureTraits.ToList(), p.NatureTraits), Aptitude = CreationPreview.Chosen(p.AptitudeTraits.Reverse().ToList(), p.AptitudeTraits) };
            Assert.True(o.IsEmpty, id);
        }
    }
}
