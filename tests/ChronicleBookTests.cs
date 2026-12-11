using System.Text.RegularExpressions;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A game of some years, played once for the tests below: the old lion's house, each report answered with its first open choice,
/// the head dead of old age in year IV so that the book has two chapters and a finished life.</summary>
public sealed class ChronicleBookGame
{
    public ContentDatabase Content { get; }
    public World W { get; }
    public string OldHead { get; }
    public ChronicleBookGame()
    {
        var root = ContentLocator.FindContentDir();
        Content = ContentLoader.LoadFromDirectory(root);
        W = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "the_old_lion"), 7);
        var tc = new TurnController(W, Content);
        OldHead = W.ProtagonistId;
        for (int t = 0; t < 10; t++)
        {
            foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
            if (t == 3 && W.ProtagonistId == OldHead) DynastySystem.Die(W, OldHead, "of old age");
            tc.EndTurn();
        }
    }
}

/// <summary>The chronicle as a book (docs/WRITING.md, "The chronicle as a book"): a year as a paragraph, the chapters, the lives, the
/// saga's close.</summary>
public class ChronicleBookTests : IClassFixture<ChronicleBookGame>
{
    private readonly ChronicleBookGame _g;
    public ChronicleBookTests(ChronicleBookGame g) => _g = g;

    private static readonly Regex You = new(@"\b[Yy]ou(r|rs|rself)?\b", RegexOptions.CultureInvariant);

    /// <summary>House rules for everything the book writes: third person, no dashes, no "(s)", no token left over, no doubled space.</summary>
    private static void Clean(string text, string where)
    {
        Assert.False(You.IsMatch(text), $"{where} says you: {text}");
        Assert.DoesNotContain("—", text); Assert.DoesNotContain("–", text);
        Assert.DoesNotContain("(s)", text);
        Assert.DoesNotContain("{", text); Assert.DoesNotContain("}", text);
        Assert.DoesNotContain("  ", text);
        Assert.DoesNotContain(" ,", text); Assert.DoesNotContain("..", text);
    }

    [Fact]
    public void Every_year_is_a_paragraph_in_the_third_person_with_no_name_twice_in_a_sentence()
    {
        var book = ChronicleBook.Read(_g.W, _g.Content);
        Assert.True(book.Years.Count >= 8);
        var names = _g.W.Characters.Values.Select(c => c.Name).Where(n => n.Contains(' ')).Distinct().ToList();
        foreach (var y in book.Years)
        {
            Clean(y.Text, "year " + y.Numeral);
            Assert.EndsWith(".", y.Text);
            Assert.True(char.IsUpper(y.Text[0]), y.Text);
            foreach (var s in ChronicleBook.Sentences(y.Text))
                foreach (var n in names)
                    Assert.True(Regex.Matches(s, Regex.Escape(n)).Count <= 1, $"year {y.Numeral} names {n} twice in one sentence: {s}");
        }
    }

    [Fact]
    public void Each_year_leads_with_its_biggest_event_and_names_who_it_was_about()
    {
        var book = ChronicleBook.Read(_g.W, _g.Content);
        foreach (var y in book.Years.Where(y => y.Lead is { Own: true, Who.Count: > 0 }))
        {
            var first = ChronicleBook.Sentences(y.Text)[0];
            var who = _g.W.Char(y.Lead!.Who[0]);
            if (who == null) continue;
            Assert.Contains(TextRenderer.First(who.Name), first);
        }
    }

    [Fact]
    public void The_death_of_the_head_opens_its_year_and_the_heir_succeeds_in_the_same_sentence()
    {
        var old = _g.W.Char(_g.OldHead)!;
        var rec = _g.W.Successions.First(s => s.DeceasedId == _g.OldHead);
        Assert.Equal("of old age", rec.How);
        var y = ChronicleBook.Year(_g.W, _g.Content, rec.Turn);
        var first = ChronicleBook.Sentences(y.Text)[0];
        Assert.StartsWith(old.Name + ", head of the house, died at " + rec.DeceasedAge, first);
        Assert.Contains("succeeded", first);
        Assert.Contains(TextRenderer.First(rec.HeirName), first);
    }

    [Fact]
    public void Routine_lines_are_left_out_and_a_year_with_nothing_of_note_says_so()
    {
        var root = ContentLocator.FindContentDir();
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "the_old_lion"), 3);
        w.History.Add(new HistoryEntry { Turn = 40, Text = "Bulwark Squadron will fight in skirmish order." });
        Assert.Equal(ChronicleBook.Quiet, ChronicleBook.Year(w, _g.Content, 40).Text);
    }

    [Fact]
    public void Each_head_is_a_chapter_with_a_title_and_an_arc_of_two_sentences()
    {
        var chapters = ChronicleBook.Chapters(_g.W, _g.Content);
        var rec = _g.W.Successions.First(s => s.DeceasedId == _g.OldHead);
        Assert.Equal(2, chapters.Count);
        Assert.Equal($"The years of {rec.DeceasedName}, I to {ChronicleBook.Roman(rec.Turn)}", chapters[0].Title);
        Assert.StartsWith($"The years of {rec.HeirName}, {ChronicleBook.Roman(rec.Turn + 1)} to ", chapters[1].Title);
        Assert.True(chapters[1].Current);
        foreach (var ch in chapters)
        {
            Clean(ch.Arc, ch.Title);
            Assert.Equal(2, ChronicleBook.Sentences(ch.Arc).Count);
        }
        Assert.Contains("died", chapters[0].Arc.Replace("death", "died"));
        Assert.Contains("still being written", chapters[1].Arc);
    }

    [Fact]
    public void A_heads_life_has_its_offices_wars_marriages_children_enemies_end_and_a_closing_line()
    {
        var page = LifePage.For(_g.W, _g.Content, _g.OldHead)!;
        Assert.False(page.Alive);
        foreach (var key in new[] { LifePage.Offices, LifePage.Wars, LifePage.Married, LifePage.Children, LifePage.Enemies, LifePage.End })
            Assert.NotNull(page.Of(key));
        Assert.Contains("of old age", page.Of(LifePage.End)!.Text);
        Assert.True(page.Closing.Length > 0);
        Assert.NotEqual("The page is not finished.", page.Closing);
        Clean(page.Opening, "opening"); Clean(page.Closing, "closing");
        foreach (var r in page.Rows) Clean(r.Text, r.Head);
        // the living head's page is the first of the lives, and not finished
        var lives = LifePage.Lives(_g.W, _g.Content);
        Assert.Equal(_g.W.ProtagonistId, lives[0].PersonId);
        Assert.Equal("The page is not finished.", lives[0].Closing);
        Assert.Null(lives[0].Of(LifePage.End));
    }

    [Fact]
    public void The_sagas_close_is_the_books_chapters_with_their_closing_lines()
    {
        var saga = Epilogue.Close(_g.W, _g.Content);
        string text = Epilogue.Generate(_g.W, _g.Content);
        Assert.StartsWith("THE CHRONICLE OF ", text);
        foreach (var ch in ChronicleBook.Chapters(_g.W, _g.Content)) Assert.Contains(ch.Title + ". " + ch.Arc, text);
        Assert.Equal(LifePage.For(_g.W, _g.Content, _g.OldHead)!.Closing, saga.Chapters[0].Closing);
        Assert.Equal("", saga.Chapters[^1].Closing);   // the living head's page is not finished, so the close does not end it
        Assert.Contains("The story is not over", saga.Ending);
        Clean(string.Join(" ", saga.Chapters.Select(c => c.Text)), "the close");
    }

    [Theory]
    [InlineData(1, "I")] [InlineData(4, "IV")] [InlineData(9, "IX")] [InlineData(14, "XIV")] [InlineData(30, "XXX")] [InlineData(49, "XLIX")] [InlineData(94, "XCIV")]
    public void Years_are_numbered_in_roman(int n, string roman) => Assert.Equal(roman, ChronicleBook.Roman(n));
}
