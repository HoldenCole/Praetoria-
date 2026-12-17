using System.Text.Json;
using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The card audit of 2026-12-17 (five play-throughs, every card read for how much it tells you): choices whose effects did
/// nothing, or did something the card never showed.</summary>
public class CardAuditTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, TurnController tc, Character me, EvalContext ectx) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed);
        var tc = new TurnController(w, Content); var me = w.Protagonist!;
        return (w, tc, me, new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content));
    }
    private static Choice One(params IEffect[] fx) => new() { Id = "one", Effects = fx };

    private static IEnumerable<(string file, string evt, string choice, JsonElement effects)> Choices()
    {
        var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        foreach (var f in Directory.GetFiles(Path.Combine(Root, "events"), "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f), opts);
            if (!doc.RootElement.TryGetProperty("events", out var evs)) continue;
            foreach (var e in evs.EnumerateArray())
                if (e.TryGetProperty("choices", out var chs))
                    foreach (var c in chs.EnumerateArray())
                        if (c.TryGetProperty("effects", out var fx)) yield return (Path.GetFileName(f), e.GetProperty("id").GetString()!, c.GetProperty("id").GetString()!, fx.Clone());
        }
    }

    [Fact]
    public void Every_choice_that_moves_the_crisis_legitimacy_moves_the_house_s_too()
    {
        // 64 choices moved only the "legitimacy" counter, which the crisis pool reads and no card shows: the house's legitimacy never
        // moved. Each now moves both, so the chip is true and the civil-war gate is still fed.
        var bad = new List<string>();
        foreach (var (file, evt, choice, fx) in Choices())
        {
            var list = fx.EnumerateArray().ToList();
            bool counter = list.Any(x => x.GetProperty("type").GetString() == "adjustCounter" && x.GetProperty("key").GetString() == "legitimacy");
            bool real = list.Any(x => x.GetProperty("type").GetString() == "adjustLegitimacy");
            if (counter && !real) bad.Add($"{file} {evt}/{choice}");
        }
        Assert.Empty(bad);
    }

    [Fact]
    public void No_choice_writes_strain_to_a_counter_nobody_reads()
    {
        var bad = Choices().Where(c => c.effects.EnumerateArray().Any(x => x.GetProperty("type").GetString() == "adjustCounter" && x.GetProperty("key").GetString() == "stress"))
            .Select(c => $"{c.file} {c.evt}/{c.choice}").ToList();
        Assert.Empty(bad);
    }

    [Fact]
    public void Buying_in_the_fall_costs_more_coin_than_sitting_it_out()
    {
        // "The Morning Board": buying cost 200 credits and gave 5 materials; sitting out cost 300 and gave nothing
        var crash = Content.Events.Single(e => e.Id == "the_market_crash");
        int Credits(string id) => crash.Choices.Single(c => c.Id == id).Effects.OfType<AdjustResourceEffect>().Where(r => r.ResourceKey == "credits").Sum(r => r.Delta);
        Assert.True(Credits("buy_the_dip") < Credits("weather_it"), "buying should cost more coin, for the materials it brings");
    }

    [Fact]
    public void War_score_from_a_choice_counts_in_the_war_and_is_shown()
    {
        var (w, _, me, ectx) = Start(); var foe = w.Houses.Values.First(h => h.Id != me.HouseId && !World.Outsider(h.Id));
        w.Wars.Clear(); var bonus = new AdjustCounterEffect(AdjustCounterEffect.WarScoreKey, 2);
        Assert.Equal("it would count in a war, and the house is at war with nobody", ChoiceStakes.Of(One(bonus), ectx, me));
        var war = new War { HouseA = me.HouseId, HouseB = foe.Id, Since = w.Turn }; w.Wars.Add(war);
        var chip = Assert.Single(ChoiceStakes.Items(One(bonus), ectx, me), i => i.Kind == "war_score");
        Assert.Equal("War score +2 in the war with " + foe.Name, chip.Words); Assert.True(chip.Good);
        bonus.Apply(ectx);
        Assert.Equal(2, war.Score(me.HouseId));
    }

    [Fact]
    public void The_realm_s_slow_counters_show_on_the_choice_with_the_line_they_are_near()
    {
        var (w, _, me, ectx) = Start(); w.WorldCounters["unrest"] = 3; w.WorldCounters["goodwill"] = 1;
        var unrest = Assert.Single(ChoiceStakes.Items(One(new AdjustCounterEffect("unrest", 2)), ectx, me));
        Assert.Equal($"Unrest in the Reach +2: enough for the worlds to rise", unrest.Words); Assert.False(unrest.Good); Assert.Equal("3", unrest.Before); Assert.Equal("5", unrest.After);
        Assert.Contains($"at {ChoiceStakes.RisingAt} the worlds can rise", Assert.Single(ChoiceStakes.Items(One(new AdjustCounterEffect("unrest", 1)), ectx, me)).Words);
        var goodwill = Assert.Single(ChoiceStakes.Items(One(new AdjustCounterEffect("goodwill", 2)), ectx, me));
        Assert.True(goodwill.Good); Assert.StartsWith("Goodwill of the commons +2", goodwill.Words);
        var corruption = Assert.Single(ChoiceStakes.Items(One(new AdjustCounterEffect("corruption", 1)), ectx, me));
        Assert.False(corruption.Good); Assert.Contains("auditor", corruption.Words);
        Assert.Contains("goodwill of the commons +2", ChoiceStakes.Of(One(new AdjustCounterEffect("goodwill", 2)), ectx, me));
        // a counter nobody reads still shows nothing
        Assert.Empty(ChoiceStakes.Items(One(new AdjustCounterEffect("lore_seen", 1)), ectx, me));
    }

    [Fact]
    public void Easing_strain_one_does_not_carry_says_so_in_words()
    {
        var (_, _, me, ectx) = Start(); me.Stress = 0;
        var chip = Assert.Single(ChoiceStakes.Items(One(new AdjustStressEffect("self", -3)), ectx, me), i => i.Kind == "stress");
        Assert.Equal("Eases strain, but you carry none now", chip.Words);
        Assert.DoesNotContain("Strain 0", chip.Words);
    }

    [Fact]
    public void A_ward_s_yes_says_what_the_ward_costs_who_is_glad_of_it_and_how_long_it_lasts()
    {
        // one of another house who is not its head, made a child of ten for the letter
        var (w, tc, me, _) = Start("the_old_lion", 1); var house = w.House(me.HouseId)!;
        var ward = w.LivingCharacters().Where(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h) is { } hd && hd.Id != c.Id)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First();
        ward.Age = 10;
        house.Petitions.Add(new Petition { PersonId = ward!.Id, As = HouseholdSystem.Ward, Since = w.Turn });
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Key == Questions.Door + ":" + ward.Id);
        var yes = q.Answers.Single(a => a.Id == "take_in");
        Assert.StartsWith("“There is a room for", yes.Label);
        Assert.True(yes.Label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= RequestVoice.LabelWords);
        Assert.Contains(yes.Items, i => i.Kind == "keep" && i.Words.Contains("credits a year"));
        var sender = Economy.HeadOf(w, w.House(ward.HouseId)!)!;
        Assert.Contains(yes.Items, i => i.Kind == "regard" && i.PersonId == sender.Id && i.Good);
        Assert.Contains($"comes of age at {HouseholdSystem.Adult}", yes.Says);
        var never = q.Answers.Single(a => a.Id == "decline_never");
        Assert.StartsWith("“The door is shut.", never.Label);
    }

    [Fact]
    public void A_grievance_from_before_you_were_head_says_what_it_was()
    {
        // "Something Between You" (the Circling Heir): "It is about things that were so before you were head", when the scenario said
        var (w, _, me, _) = Start("the_circling_heir", 1);
        var note = w.RegardNotes.Where(n => n.ToId == me.Id && n.Cause == RegardBook.Start && n.Amount < 0 && n.Detail.Length > 0)
            .OrderBy(n => n.FromId, StringComparer.Ordinal).FirstOrDefault();
        Assert.NotNull(note);
        string why = TableSystem.Why(w, note!.FromId, me.Id, against: true);
        Assert.StartsWith("what was settled before you were head: ", why);
        string tail = note.Detail.Trim().TrimEnd('.'); tail = tail[(tail.IndexOf(' ') + 1)..];
        Assert.EndsWith(tail, why);
        Assert.DoesNotContain("things that were so", why);
    }
}
