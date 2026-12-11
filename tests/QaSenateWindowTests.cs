using System.Reflection;
using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the by-eye review of the Senate window found (QA pass, The Old Lion, twelve years), held shut: an Act names its option
/// as a name, never as a thing the law is to "be"; a standing's parts add up to it; every motion says first what the vote does; and a
/// duty's title stays with its line.</summary>
public class QaSenateWindowTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, House mine) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); return (w, tc, w.House(w.Protagonist!.HouseId)!);
    }
    private static string Web(params string[] path) => File.ReadAllText(Path.Combine(new[] { ContentLocator.FindContentDir(), "..", "src", "Web" }.Concat(path).ToArray()));

    // ---------------- 1: "that the corn law be corn at a fixed price throughout the Reach" ----------------

    [Fact]
    public void Every_Act_and_petition_names_its_law_and_its_option_and_says_throughout_the_Reach_once_at_most()
    {
        var (w, tc, mine) = Start(); var senate = tc.Senate;
        var actSays = typeof(ReportFacts).GetMethod("ActSays", BindingFlags.NonPublic | BindingFlags.Static)!;
        int read = 0;
        foreach (var law in Content.Policies.Laws)
            foreach (var o in law.Options)
            {
                int through = o.Name.Contains("Reach", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                foreach (var kind in new[] { "act", SenateSystem.PetitionKind })
                {
                    var m = new Motion { Id = $"qa_{kind}_{law.Id}_{o.Id}", Kind = kind, ProposerHouseId = kind == "act" ? mine.Id : SenateSystem.EstatePrefix + "merchants", LawId = law.Id, LawOption = o.Id, ProposedTurn = w.Turn };
                    string said = senate.Describe(w, m); read++;
                    Assert.Contains($" on {Counted.Lower(law.Name)}: {Counted.Lower(o.Name)}", said);
                    Assert.DoesNotMatch(@"\bbe\b", said);                                           // no "that the law be <an option>"
                    Assert.DoesNotContain(" is now ", said);
                    Assert.Equal(through, Regex.Matches(said, "throughout the Reach").Count);        // never twice (SenateSystem.Throughout)
                    Assert.DoesNotContain("{", said); Assert.DoesNotContain("  ", said); Assert.DoesNotContain(",.", said); Assert.DoesNotContain(", throughout the Reach,", said);
                    Assert.Matches(through == 1 ? $"{Regex.Escape(Counted.Lower(o.Name))}, throughout the Reach\\." : $"{Regex.Escape(Counted.Lower(o.Name))}\\.", said);
                }
                // the same words wherever the Act is named: the report's fact for one before the chamber, and the estate's petition
                var open = new Motion { Id = "qa_open", Kind = "act", ProposerHouseId = mine.Id, LawId = law.Id, LawOption = o.Id, ProposedTurn = w.Turn };
                string fact = (string)actSays.Invoke(null, new object[] { w, open, Content, mine.Id })!;
                Assert.StartsWith($"Before the Senate since year {w.Turn}, an Act on {SenateActs.InASentence(law.Name)}: {Counted.Lower(o.Name)}{(through == 1 ? ", throughout the Reach." : ".")}", fact);
                Assert.DoesNotMatch(@"\bto be\b", fact);
                Assert.Equal($"{Counted.Lower(law.Name)}: {Counted.Lower(o.Name)}{(through == 1 ? ", throughout the Reach" : "")}", SenateSystem.ActOn(Counted.Lower(law.Name), o.Name));
            }
        Assert.True(read > 100);
        // the corn law, as the chamber showed it
        var corn = new Motion { Id = "qa_corn", Kind = "act", ProposerHouseId = mine.Id, LawId = "corn_law", LawOption = Content.Policies.Law("corn_law")!.Options.Single(o => o.Name == "Corn at a fixed price").Id };
        Assert.Equal($"{mine.Name} moves an Act of the Senate on the corn law: corn at a fixed price, throughout the Reach.", senate.Describe(w, corn));
        // and the option that names the Reach is not said "throughout the Reach" twice
        var whole = new Motion { Id = "qa_whole", Kind = "act", ProposerHouseId = mine.Id, LawId = "citizenship", LawOption = Content.Policies.Law("citizenship")!.Options.Single(o => o.Name == "Citizenship for the whole Reach").Id };
        Assert.Equal($"{mine.Name} moves an Act of the Senate on the citizenship of the Reach: citizenship for the whole Reach.", senate.Describe(w, whole));
    }

    [Fact]
    public void No_motion_template_makes_a_law_be_its_option_and_the_form_for_an_Act_names_no_option()
    {
        foreach (var d in Content.Motions.Defs)
        {
            Assert.DoesNotContain(" be {option}", d.Description); Assert.DoesNotContain("is now {option}", d.Description);
            Assert.DoesNotContain("{option} throughout", d.Description);   // the option is a name, set off by its comma
        }
        var (_, tc, _) = Start(); var model = CourtProjection.Build(tc, Content);
        var act = Assert.Single(model.Senate!.Proposals, p => p.KindId == "act");
        Assert.Equal("You move an Act of the Senate on a law of the Reach, set as you choose for the whole Reach.", act.Description);
    }

    // ---------------- 2: a standing of 54 over "+24, +10, +9" ----------------

    private static int Sum(string line) => Regex.Matches(line, @"\+(\d+)").Sum(x => int.Parse(x.Groups[1].Value));

    [Fact]
    public void A_standing_shows_parts_that_add_up_to_it_naming_the_greatest_and_summing_the_rest()
    {
        var parts = new List<(string what, int points)> { ("the rank of Proconsul", 24), ("legitimacy", 10), ("magistracies its people have held", 9), ("an old name", 6), ("leads a party", 5) };
        Assert.Equal("the rank of Proconsul +24, legitimacy +10, magistracies its people have held +9, and +11 from 2 more", OrderSystem.PartsLine(parts));
        Assert.Equal(54, Sum(OrderSystem.PartsLine(parts)));
        Assert.Equal("the rank of Proconsul +24, legitimacy +10, magistracies its people have held +9, an old name +6", OrderSystem.PartsLine(parts.Take(4).ToList()));   // one left over is named
        Assert.Equal("nothing yet", OrderSystem.PartsLine(new()));
        Assert.EndsWith(", counted at 100 at the most", OrderSystem.PartsLine(new() { ("a", 60), ("b", 50) }));
        Assert.Contains("counted at 100 at the most", OrderSystem.StandingSays(100, 100, new() { ("a", 60), ("b", 50) }));

        // every house's every order: the line under the meter adds up to what the year's count would make it, as the tooltip does
        var (w, tc, _) = Start();
        foreach (var h in TheHouses.Of(w))
            foreach (var o in OrderSystem.All)
            {
                var (live, made) = tc.Orders.Measure(w, h, o);
                if (made.Sum(p => p.points) <= 100) { Assert.Equal(live, Sum(OrderSystem.PartsLine(made))); Assert.Equal(live, Sum(OrderSystem.StandingSays(live, live, made).Split(':', 2)[1])); }
            }
        // the Senate's orders tab shows the line, not the first three parts alone
        string panel = Web("Components", "OrdersPanel.razor");
        Assert.Contains("OrderSystem.PartsLine(parts)", panel); Assert.DoesNotContain("parts.Take(", panel);
    }

    // ---------------- 3: "Recall the Consul: If it carries: the house named loses 4 legitimacy" ----------------

    [Fact]
    public void Every_motion_says_first_what_the_vote_does_then_its_figures()
    {
        foreach (var d in Content.Motions.Defs)
        {
            string says = CourtProjection.MotionDoes(d);
            Assert.StartsWith("If it carries: ", says);
            string first = says["If it carries: ".Length..].Split("; ")[0];
            Assert.False(Regex.IsMatch(first, @"^the house named (gains|loses) \d+ legitimacy"), $"{d.Id} says only its figures first: {says}");
            Assert.DoesNotContain("{", says); Assert.DoesNotContain("  ", says);
        }
        string Does(string id) => CourtProjection.MotionDoes(Content.Motions.Def(id)!);
        Assert.Equal("If it carries: the consul of the house named is recalled, and the chair stands empty until the next election; the house named loses 4 legitimacy.", Does(SenateSystem.RecallConsulKind));
        Assert.StartsWith("If it carries: the house named takes the office named", Does("commission"));
        Assert.Contains($"the house named gains 2 legitimacy, and {OfficeSystem.GrantLegitimacy} more with the office", Does("commission"));   // the office's own, as OfficeSystem.Grant books it
        Assert.StartsWith("If it carries: the law named is set to the option named, for the whole Reach", Does("act"));
        Assert.Contains($"regard rises by {SenateSystem.PetitionSwing}", Does(SenateSystem.PetitionKind));
        Assert.StartsWith("If it carries: the house named takes the rank it asks", Does("elevation"));
        Assert.StartsWith("If it carries: the house named is under the Senate's censure: for 3 years it moves no motion", Does("censure"));
        Assert.Contains("the greatest company the house named directs is broken up", Does("breakup"));
        Assert.Contains($"come home within {Counted.Years(CaesarSystem.RecallYears)}", Does("recall"));
        Assert.Contains("the Reach, every house of it, is at war with the nation named", Does("foreign_war"));
        Assert.Contains("for life, and the Republic ends", Does("for_life"));
        // the relief is paid by the mover, as SenateSystem.Apply takes it, and the levy says what the chair is given for it
        var relief = Content.Motions.Def("relief")!;
        Assert.Contains($"the mover pays {Money.Credits(relief.ReliefCost)} for it, or it does half as much if the mover cannot", Does("relief")); Assert.DoesNotContain("the chair pays", Does("relief"));
        Assert.Contains($"pays {Money.Credits(Content.Motions.Def("levy")!.LevyCredits)} to the chair, and the chair gains {SenateSystem.LevyChairLegitimacy} legitimacy", Does("levy"));
    }

    // ---------------- 4: "Work your bench", its title at the top of the card and its line at the foot ----------------

    [Fact]
    public void A_duty_choice_keeps_its_title_with_its_line_when_the_chips_beside_them_are_taller()
    {
        string css = Web("wwwroot", "css", "win", "senate.css");
        string Rule(string selector) => css.Split('\n').Single(l => l.StartsWith(selector + " {", StringComparison.Ordinal));
        Assert.Contains("grid-row: 1 / span 2", Rule(".panel.duties .sn-duty-ch .fx"));   // the chips still span both rows
        Assert.Contains("align-self: end", Rule(".panel.duties .sn-duty-ch .l"));           // the title at the foot of its row
        Assert.Contains("align-self: start", Rule(".panel.duties .sn-duty-ch .say"));       // its line at the head of its own
    }
}
