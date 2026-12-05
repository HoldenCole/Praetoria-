using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>
/// Wish 5 of the persona playtest (docs/PERSONA_PLAYTEST.md; docs/LIFE.md, "Opinion, and why"): one reckoning of what a person or a house
/// thinks of the player, the same total on every screen, and its parts, which add up to it, wherever the figure is shown. A house at war
/// "leaned your way +2" while its head stood at −40 on one screen and −60 on another; every figure now comes from <see cref="Opinion"/>.
/// </summary>
public class WishOpinionETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static TurnController Played(string start, int seed, int years)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), start), (ulong)seed);
        var tc = new TurnController(w, Content);
        for (int t = 0; t < years && !w.IsDynastyDead; t++)
        {
            foreach (var i in tc.BeginTurn()) { var ch = tc.Offer(i).FirstOrDefault(x => x.Available); if (ch != null) tc.Resolve(i, ch.Choice.Id); }
            tc.EndTurn();
        }
        tc.BeginTurn();
        return tc;
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }

    [Theory]
    [InlineData("the_old_lion", 3, 12)]
    [InlineData("the_fallen_house", 2, 10)]
    [InlineData("the_new_man", 5, 8)]
    public void Every_figure_of_what_a_house_or_a_person_thinks_of_you_is_the_one_reckoning_and_its_parts_add_up_to_it(string start, int seed, int years)
    {
        var tc = Played(start, seed, years); var w = tc.World; var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        Assert.False(w.IsDynastyDead);
        int houses = 0, warm = 0, cold = 0;
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Opinion.Voice(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            houses++;
            var head = Opinion.Voice(w, h)!; int figure = Opinion.HouseOfYou(w, h);
            if (figure > 0) warm++; else if (figure < 0) cold++;
            // what the rules read is what the screens show: every helper that reckons a house's regard is the one reckoning
            Assert.Equal(figure, Opinion.Of(w, head.Id, me.Id));
            Assert.Equal(figure, w.GetRelationship(head.Id, me.Id)?.Disposition ?? 0);
            Assert.Equal(figure, Opinion.OfHouse(w, h, mine));
            Assert.Equal(figure, DealingsSystem.RegardOf(w, h, mine));
            Assert.Equal(figure, PolitySystem.Regard(w, h, mine));
            Assert.Equal(figure, AskAbove.RegardOf(w, h, mine));
            Assert.Equal(figure, LadderSystem.HeadRegard(w, h, mine));
            Assert.Equal(figure, PetitionFiefCommand.RegardOf(w, h, me));
            Assert.Equal(figure, Regard.Of(w, h, mine).Head);
            // its parts add up to it, and the tooltip every window gives it says the figure and each part
            var parts = RegardWhy.Of(w, head.Id, me.Id, Content);
            Assert.Equal(figure, parts.Sum(l => l.Amount));
            string card = RegardWhy.HouseCard(w, h, Content);
            Assert.Contains($"({Regard.Signed(figure)})", card);
            foreach (var l in parts) Assert.Contains(RegardWhy.Row(l), card);
            if (w.AtWar(h.Id, mine.Id)) Assert.Contains("At war with your house.", card);
        }
        Assert.True(houses >= 5, $"only {houses} houses to read");

        // a person's figure: the court's lists, the profile card and its tooltip read the same figure, and its parts add up to it
        var court = CourtProjection.Build(tc, Content);
        foreach (var line in court.Connections)
        {
            int figure = Opinion.Of(w, line.Id, me.Id);
            Assert.Equal(figure, line.Disposition);
            var profile = ProfileProjection.Build(w, Content, line.Id)!;
            Assert.Equal(figure, profile.TheirsOfYou!.Disposition);
            Assert.Equal(figure, profile.TheirsOfYou.Why!.Sum(l => l.Amount));
            Assert.Equal(Opinion.Of(w, me.Id, line.Id), profile.YoursOfThem!.Disposition);
            Assert.Contains($"({Regard.Signed(figure)})", RegardWhy.Card(w, line.Id, me.Id, Content));
        }
        var kin = mine.Members.Select(w.Char).Where(c => c != null && c.Id != me.Id).Select(c => c!).ToList();
        Assert.Equal(kin.Select(c => Opinion.Of(w, c.Id, me.Id)), court.Members.Select(m => m.Disposition));
    }

    [Fact]
    public void The_Academy_reads_the_same_figures()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_academy"), 4);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var a = AcademyProjection.Build(tc, Content); Assert.NotNull(a);
        foreach (var h in a!.Houses) Assert.Equal(h.Yours ? 0 : Opinion.HouseOfYou(w, w.House(h.Id)), h.Disposition);
        foreach (var k in a.Cohort) Assert.Equal(k.You ? 0 : Opinion.Of(w, k.Id, w.ProtagonistId), k.Disposition);
    }

    [Fact]
    public void A_house_card_says_whose_figure_it_is_and_what_the_rest_of_the_house_think()
    {
        var tc = Played("the_old_lion", 7, 0); var w = tc.World; var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var h = w.Houses.Values.Where(x => x.Id != mine.Id && !World.Outsider(x.Id) && Opinion.Voice(w, x) != null).OrderBy(x => x.Id, StringComparer.Ordinal).First();
        var head = Opinion.Voice(w, h)!;
        RegardBook.Move(w, head.Id, me.Id, -25, RegardBook.Slight); RegardBook.Move(w, head.Id, me.Id, 7, RegardBook.Gift);
        string card = RegardWhy.HouseCard(w, h, Content); int figure = Opinion.HouseOfYou(w, h);
        Assert.StartsWith($"[shaking-hands] What {h.Name} thinks of you\n", card);
        Assert.Contains($"{head.Name}, its head, {Regard.Thinks(figure)} ({Regard.Signed(figure)}): the figure the house acts on", card);
        Assert.Contains("· Slights", card); Assert.Contains("· Gifts", card); Assert.Contains($"Stands at {Regard.Signed(figure)}", card);
        Assert.DoesNotContain('—', card);
        // the war is said outright, whatever the figure
        w.Wars.Add(new War { HouseA = h.Id, HouseB = mine.Id, Since = w.Turn });
        Assert.Contains("At war with your house.", RegardWhy.HouseCard(w, h, Content));
        // a person's card: the figure in words and its parts
        string person = RegardWhy.Card(w, head.Id, me.Id, Content);
        Assert.StartsWith($"[shaking-hands] What {head.Name} thinks of you\n{head.Name} {Regard.Thinks(figure)} ({Regard.Signed(figure)}).", person);
    }

    /// <summary>No window works out a regard for itself: a figure of what someone thinks is read from <see cref="Opinion"/> (or a projection
    /// built from it), never from a relationship's disposition in the window's own code, and a window that reads it gives its parts too.</summary>
    [Fact]
    public void No_window_works_out_a_regard_for_itself_and_each_that_shows_one_gives_its_parts()
    {
        var own = new Regex(@"GetRelationship\([^;]*?\)\s*\??\.Disposition|\brel\w*\s*\??\.Disposition|DealingsSystem\.RegardOf|PolitySystem\.Regard\(", RegexOptions.Compiled);
        var bad = new List<string>(); var reads = new List<string>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(Root(), "src/Web"), "*.razor", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++) if (own.IsMatch(lines[i])) bad.Add($"{Path.GetFileName(path)}:{i + 1}");
            string all = string.Join("\n", lines);
            if (all.Contains("Opinion.") && !all.Contains("RegardWhy.") && !all.Contains("<RegardFig")) reads.Add(Path.GetFileName(path));
        }
        Assert.True(bad.Count == 0, "windows that work out a regard themselves, not through Opinion:\n" + string.Join("\n", bad));
        Assert.True(reads.Count == 0, "windows that show a regard without its parts:\n" + string.Join("\n", reads));
    }
}
