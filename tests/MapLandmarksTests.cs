using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the map marks each place by (docs/GALAXY.md, "The living map").</summary>
public class MapLandmarksTests
{
    private static string Root => ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, HoldingCatalog cat) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1);
        ProvinceSystem.Seed(w, Content.Holdings); return (w, Content.Holdings);
    }

    [Fact]
    public void A_great_work_is_marked_where_it_stands_and_a_common_building_is_not()
    {
        var (w, cat) = Start(); var sys = w.Holdings.Values.First(h => h.SystemId.Length > 0).SystemId;
        var great = cat.Works.First(d => d.IsMegastructure); var plain = cat.Works.First(d => !d.IsMegastructure);
        w.BodyWorks.Add(new BodyWork { Id = "a", SystemId = sys, Body = 0, DefId = great.Id, Turn = 1, BuiltBy = "x" });
        w.BodyWorks.Add(new BodyWork { Id = "b", SystemId = sys, Body = 0, DefId = plain.Id, Turn = 1, BuiltBy = "x" });
        var works = MapLandmarks.For(w, cat)[sys].Where(m => m.Kind == MapLandmarks.Work).ToList();
        Assert.Equal(new[] { new Landmark(MapLandmarks.Work, great.Name, great.Id, false) }, works);
    }

    [Fact]
    public void Every_picture_a_landmark_names_is_in_the_client()
    {
        var (w, cat) = Start(); var pics = Path.Combine(Root, "..", "src", "Web", "wwwroot", "img", "works");
        var all = MapLandmarks.For(w, cat).Values.SelectMany(x => x).ToList();
        Assert.Contains(all, m => m.Kind == MapLandmarks.City);
        foreach (var id in all.Select(m => m.Picture).Concat(cat.Works.Where(d => d.IsMegastructure).Select(d => d.Id)).Where(p => p.Length > 0).Distinct())
            Assert.True(File.Exists(Path.Combine(pics, id + ".webp")), id);
    }
}
