using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 2, the interface and the look (docs/PERSONA_PLAYTEST.md; the round's items N-01 to N-20): the release
/// guard over the Razor files, the bench's houses as a table in the confirm box, the result chips, the faces' ages and the paintings.</summary>
public class R2InterfaceNTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Praetoria.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("no Praetoria.sln above " + AppContext.BaseDirectory);
    }

    // ---------------- N-01: the release guard over the Razor files ----------------

    /// <summary>What is wrong with a Razor file's text: a letter or digit run straight into a transition ("belt@if", which Razor prints), a
    /// "//" in the text (a comment left in markup, "// every claim carries its tag (the economic player E-05)"), a brace in the text (the
    /// rest of a block Razor did not read as one). Each as "line: what".</summary>
    public static List<string> Faults(string razor)
    {
        var r = RazorText.Read(razor); var faults = new List<string>();
        foreach (var g in r.Glued) faults.Add($"{g.Line}: text runs into Razor: {g.What}");
        foreach (var run in r.Runs)
        {
            string t = run.Text;
            int at = t.IndexOf("//", StringComparison.Ordinal);
            if (at >= 0 && !(at >= 5 && t[..at].EndsWith("http:", StringComparison.Ordinal)) && !(at >= 6 && t[..at].EndsWith("https:", StringComparison.Ordinal)))
                faults.Add($"{run.Line}: a comment in the text: {Squeeze(t)}");
            if (t.IndexOfAny(new[] { '{', '}' }) >= 0) faults.Add($"{run.Line}: a brace in the text: {Squeeze(t)}");
        }
        return faults;
    }
    private static string Squeeze(string t) { t = Regex.Replace(t, @"\s+", " ").Trim(); return t.Length > 90 ? t[..90] + "..." : t; }

    /// <summary>The faults found that are not faults, each with why. Empty: none has needed one.</summary>
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal);

    [Fact]
    public void No_Razor_file_puts_developer_text_on_the_screen()
    {
        string web = Path.Combine(Root(), "src", "Web");
        var files = Directory.GetFiles(web, "*.razor", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Assert.True(files.Count > 80, "the Razor files were not found under " + web);
        var hits = new List<string>();
        foreach (var f in files)
        {
            string rel = Path.GetRelativePath(Root(), f).Replace('\\', '/');
            foreach (var fault in Faults(File.ReadAllText(f)))
                if (!Allowed.Keys.Any(k => (rel + ":" + fault).Contains(k, StringComparison.Ordinal))) hits.Add(rel + ":" + fault);
        }
        Assert.True(hits.Count == 0, "developer text in the markup:\n" + string.Join("\n", hits.Take(40)));
    }

    /// <summary>The guard finds the leaks the players found, as they stood before they were mended: the belt table's "belt@if (k.Mine) {
    /// yours }", the battle record's "98 in 100@if", the outliner's "// every claim carries its tag (the economic player E-05)", and braces
    /// left in the text; and passes what Razor reads rightly ("@kickName</span>@if", "@expr@if", an @if in its own place).</summary>
    [Fact]
    public void The_guard_finds_the_leaks_the_players_found()
    {
        // ExchangeVentures.razor before 2925694, MilitaryScreen.razor before it, Outliner.razor before fe885e6 (their lines, cut short)
        Assert.Contains(Faults("<td><span class=\"nm\">@k.Name belt@if (k.Mine) { <span class=\"chip\">yours</span> }</span></td>"), f => f.StartsWith("1: text runs into Razor", StringComparison.Ordinal) && f.Contains("@if"));
        Assert.Contains(Faults("<div class=\"mb-sub\">Year @b.Year · your chance was @ch in 100@if (b.ChanceWhy.Length > 0) { <span class=\"ui-info\" title=\"@b.ChanceWhy\">i</span> }</div>"), f => f.Contains("text runs into Razor"));
        Assert.Contains(Faults("<button>\n@if (warn) { <span class=\"w\">x</span> }\nelse { string hm = Labels.Sentence(h.SpecName); <span class=\"nm\">@hname</span>@if (Room(hname, hm)) { <span class=\"m\">@hm</span> } }   // every claim carries its tag (the economic player E-05)\n</button>"), f => f.StartsWith("3: a comment in the text", StringComparison.Ordinal));
        Assert.Contains(Faults("<p>The sum is { total }</p>"), f => f.Contains("a brace in the text"));
        Assert.Contains(Faults("<p>the house@Name</p>"), f => f.Contains("text runs into Razor"));
        // what Razor reads rightly is not a fault: an expression in parentheses after a letter (Razor's e-mail rule wants a letter or
        // digit on both sides of the @), an expression or a close tag before an @if
        Assert.Empty(Faults("<span>@n entr@(n == 1 ? \"y\" : \"ies\")</span>"));
        Assert.Empty(Faults("<div class=\"aim-kick\"><span class=\"aim-k\">@kickName</span>@if (kickWhen.Length > 0) { <span>· @kickWhen</span> }@if (n > 1) { <span>@n of @m</span> }</div>"));
        Assert.Empty(Faults("<b>@Name@if (x) { <i>yes</i> }</b>\n@code {\n  // a comment in code\n  private RenderFragment F => __builder => { var a = 1 < 2; <span>@(a ? \"one\" : \"two\")</span> };\n  string S => $\"{(a ? \"x\" : \"y\")} and {{braces}}\";\n}"));
        Assert.Empty(Faults("@foreach (var x in xs)\n{\n    <li title=\"@($\"{x.A}\\n{x.B}\")\" @onclick=\"@(() => Go(\"a\"))\">@x.Name</li>\n}\n@if (a) { <b>a</b> } else if (b) { <b>b</b> } else { <b>c</b> }\n<a href=\"https://example.org\">link</a>"));
    }

    /// <summary>The guard over the files as they stood before the mending of round 2, where git still has them: each finds its leak. Skipped
    /// where the history is not there (a shallow clone).</summary>
    [Fact]
    public void The_guard_finds_the_leaks_in_the_files_as_they_stood()
    {
        foreach (var (rev, file, line) in new[] { ("2925694^", "src/Web/Components/ExchangeVentures.razor", "belt@if"), ("2925694^", "src/Web/Components/MilitaryScreen.razor", "100@if"), ("fe885e6^", "src/Web/Components/Outliner.razor", "every claim carries its tag") })
        {
            string? old = Git("show", rev + ":" + file); if (old == null) continue;
            var faults = Faults(old);
            Assert.True(faults.Any(f => f.Contains(line, StringComparison.Ordinal)), $"{file} at {rev}: the guard missed \"{line}\"; it found:\n" + string.Join("\n", faults));
        }
    }
    // ---------------- N-08: the bench's houses as a table ----------------

    /// <summary>The question before asking the bench to choose keeps what it comes to (the two counts, what is won or lost, the cost) and
    /// says each house of the bench in a row of its own: its seats, its side, why. The rows add up to the counts the words give.</summary>
    [Fact]
    public void Asking_the_bench_says_the_counts_in_words_and_each_house_in_a_row()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Turn = 4;
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null && PolitySystem.InReach(w, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        var leader = others[0]; var members = others.Skip(1).Take(5).ToList();
        FactionSystem.Form(w, leader.Id, members.Select(h => h.Id).Append(mine.Id).ToArray(), mine.Id);
        for (int k = 0; k < members.Count; k++)
        {
            var head = Economy.HeadOf(w, members[k])!;
            w.Relationship(head.Id, me.Id).Disposition = k % 2 == 0 ? 30 : -10;
            w.Relationship(head.Id, Economy.HeadOf(w, leader)!.Id).Disposition = k % 2 == 0 ? 0 : 25;
        }
        Func<string, int> weight = id => tc.Senate.Weight(w, id);
        string says = FactionSystem.ChallengeSays(w, weight, mine);
        Assert.Contains("House by house", says);
        var (text, rows) = BenchAsk.Of(w, weight, mine.Id, says);
        Assert.DoesNotContain("House by house", text); Assert.DoesNotContain("(with ", text); Assert.DoesNotContain("its own seats only", text);
        var count = FactionSystem.LeadCount(w, weight, mine.Id)!.Value;
        Assert.Contains($"{count.mine} of its seats would be behind you", text); Assert.Contains($"{count.leaders} behind {leader.Name}", text);
        Assert.Contains("You would", text); Assert.Contains("influence", text);
        Assert.Equal(members.Count + 2, rows.Count);
        Assert.Equal(mine.Id, rows[0].HouseId); Assert.True(rows[0].ForYou); Assert.Equal(leader.Id, rows[1].HouseId); Assert.False(rows[1].ForYou);
        Assert.Equal(count.mine, rows.Where(r => r.ForYou).Sum(r => r.Seats));
        Assert.Equal(count.leaders, rows.Where(r => !r.ForYou).Sum(r => r.Seats));
        Assert.All(rows.Skip(2), r => Assert.False(string.IsNullOrWhiteSpace(r.Why)));
        Assert.True(rows.Skip(2).Select(r => r.Seats).SequenceEqual(rows.Skip(2).Select(r => r.Seats).OrderByDescending(x => x)), "the members stand by their seats, the most first");
        // the house that leads the bench is not asked: the words as they are, and no rows
        var (alone, none) = BenchAsk.Of(w, weight, leader.Id, "As it stands.");
        Assert.Equal("As it stands.", alone); Assert.Empty(none);
    }

    // ---------------- N-16: the result chips ----------------

    /// <summary>A chip of nought is not drawn ("Rowena Thalen 0 regard"), a chip of a word always is, and the overflow chip says how many more
    /// in words ("3 more"), never "+3", which reads as three of something.</summary>
    [Fact]
    public void A_chip_of_nought_is_not_drawn_and_the_overflow_says_how_many_more()
    {
        StakeItem It(string figure, string words = "regard") => new("regard", "honor", 0, figure, words, true);
        Assert.True(ChipLines.Nothing(It("0"))); Assert.True(ChipLines.Nothing(It("+0"))); Assert.True(ChipLines.Nothing(It("−0"))); Assert.True(ChipLines.Nothing(It("0.0")));
        Assert.False(ChipLines.Nothing(It("+3"))); Assert.False(ChipLines.Nothing(It("−10"))); Assert.False(ChipLines.Nothing(It("Step up"))); Assert.False(ChipLines.Nothing(It("")));
        var shown = ChipLines.Shown(null, new[] { It("+6", "Rook Dreyer regard"), It("0", "Rowena Thalen regard"), It("War", "war") });
        Assert.Equal(new[] { "+6", "War" }, shown.Select(s => s.Figure));
        Assert.Equal("3 more", ChipLines.More(3)); Assert.Equal("1 more", ChipLines.More(1));
        string chips = File.ReadAllText(Path.Combine(Root(), "src", "Web", "Components", "EffectChips.razor"));
        Assert.Contains("ChipLines.Shown(", chips); Assert.Contains("ChipLines.More(", chips); Assert.DoesNotContain("+@rest.Count", chips);
    }

    private static string? Git(params string[] args)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = Root() };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = System.Diagnostics.Process.Start(psi)!; string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(20000);
            return p.ExitCode == 0 && o.Length > 0 ? o : null;
        }
        catch { return null; }
    }
}
