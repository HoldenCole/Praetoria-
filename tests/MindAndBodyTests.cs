using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The creator's mind and body (docs/CHARACTER.md, "Mind and body" and "The points ceiling"): attributes and what they move,
/// gifts of birth, temperaments that stand against each other, and the ceiling on the points.</summary>
public class MindAndBodyTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Blank(CustomCharacter c, ulong seed = 3) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), CharacterWorkshop.BaseFor(c)), seed);
    private static CustomCharacter Preset(string name) => CharacterWorkshop.Presets(Content).Single(p => p.name == name).spec.Clone();
    private static Character Person(params (string a, int v)[] attrs) { var c = new Character { Id = "probe", Age = 60 }; foreach (var (a, v) in attrs) c.Attributes[a] = v; return c; }

    [Fact]
    public void Attributes_cost_nothing_at_five_dearer_above_and_give_back_below()
    {
        Assert.Equal(0, CharacterWorkshop.AttributeCost(5));
        Assert.Equal(new[] { 2, 5, 9, 14, 20 }, new[] { 6, 7, 8, 9, 10 }.Select(CharacterWorkshop.AttributeCost));
        Assert.Equal(-2, CharacterWorkshop.AttributeCost(4)); Assert.Equal(-6, CharacterWorkshop.AttributeCost(2));
    }

    [Fact]
    public void Content_has_six_attributes_temperaments_with_opposites_and_gifts_of_one_kind()
    {
        var t = Content.Traits;
        Assert.Equal(AttributeSystem.All.OrderBy(x => x), t.Attributes.Select(a => a.Id).OrderBy(x => x));
        Assert.True(t.Temperament.Count >= 12); Assert.True(t.Gifts.Count >= 8);
        Assert.True(t.Opposed("Brave", "Craven")); Assert.True(t.Opposed("Craven", "Brave")); Assert.False(t.Opposed("Brave", "Calm"));
        foreach (var g in t.Gifts) { Assert.NotEqual(string.Empty, g.Group); Assert.All(g.Mods.Keys, k => Assert.Contains(k, AttributeSystem.All)); }
        foreach (var p in t.Temperament) foreach (var o in p.Opposite) Assert.NotNull(t.Personality(o));
        Assert.Contains(t.Gifts, g => g.Cost < 0);   // an ill gift gives points back
    }

    [Fact]
    public void At_five_nothing_changes()
    {
        var c = Person(); var nat = new Character { Id = "probe", Age = 60 };
        Assert.Equal(LifeSystem.Cap(60), LifeSystem.Cap(c)); Assert.Equal(7, AttributeSystem.Strain(c, 7)); Assert.Equal(6, AttributeSystem.Learning(c, "law", 6));
        Assert.Equal(EducationSystem.Ceiling(nat, "law"), EducationSystem.Ceiling(Person((AttributeSystem.Cunning, 5)), "law"));
    }

    [Fact]
    public void An_attribute_moves_the_ceiling_the_pace_health_and_strain()
    {
        var sharp = Person((AttributeSystem.Cunning, 9)); var dull = Person((AttributeSystem.Cunning, 1)); var mid = Person();
        Assert.Equal(EducationSystem.Ceiling(mid, "law") + 2, EducationSystem.Ceiling(sharp, "law"));
        Assert.True(EducationSystem.Ceiling(dull, "law") < EducationSystem.Ceiling(mid, "law"));
        Assert.Equal(EducationSystem.Ceiling(mid, "oratory"), EducationSystem.Ceiling(sharp, "oratory"));   // cunning does not govern oratory
        Assert.True(AttributeSystem.Learning(sharp, "law", 10) > 10); Assert.True(AttributeSystem.Learning(dull, "law", 10) < 10); Assert.True(AttributeSystem.Learning(dull, "law", 1) >= 1);
        Assert.True(LifeSystem.Cap(Person((AttributeSystem.Vigour, 9))) > LifeSystem.Cap(mid)); Assert.True(LifeSystem.Cap(Person((AttributeSystem.Vigour, 1))) < LifeSystem.Cap(mid));
        Assert.True(AttributeSystem.Strain(Person((AttributeSystem.Resolve, 9)), 10) < 10); Assert.True(AttributeSystem.Strain(Person((AttributeSystem.Resolve, 1)), 10) > 10);
        Assert.Equal(-10, AttributeSystem.Strain(Person((AttributeSystem.Resolve, 1)), -10));   // relief is not scaled
    }

    [Fact]
    public void Temperament_and_gifts_add_to_what_is_chosen()
    {
        var chosen = new Dictionary<string, int> { [AttributeSystem.Valour] = 6 };
        Assert.Equal(6 + 1 + 2, AttributeSystem.Final(Content.Traits, chosen, new[] { "Brave" }, new[] { "strong" }, AttributeSystem.Valour));
        Assert.Equal(5 - 3, AttributeSystem.Final(Content.Traits, new Dictionary<string, int>(), Array.Empty<string>(), new[] { "sickly" }, AttributeSystem.Vigour));
    }

    [Fact]
    public void Problems_name_opposites_gift_kinds_range_and_ceiling()
    {
        var c = Preset("The Heir"); var w = Blank(c);
        c.Nature.Clear(); c.Nature.AddRange(new[] { "Brave", "Craven" });
        Assert.Contains(CharacterWorkshop.Problems(c, Content, w), x => x.Contains("stand against each other"));
        c = Preset("The Heir"); c.Gifts.AddRange(new[] { "genius", "quick" });
        Assert.Contains(CharacterWorkshop.Problems(c, Content, w), x => x.Contains("Genius") || x.Contains("genius") || x.Contains("one of"));
        c = Preset("The Heir"); c.Attributes[AttributeSystem.Intellect] = 12;
        Assert.Contains(CharacterWorkshop.Problems(c, Content, w), x => x.Contains("2 to 8"));
        c = Preset("The Heir"); c.Gifts.Add("wings"); c.Attributes["luck"] = 6;
        var bad = CharacterWorkshop.Problems(c, Content, w); Assert.Contains(bad, x => x.Contains("wings")); Assert.Contains(bad, x => x.Contains("luck"));
        c = Preset("The Heir"); c.Budget = 77; Assert.Contains(CharacterWorkshop.Problems(c, Content, w), x => x.Contains("ceiling is one of"));
        c = Preset("The Heir"); c.Mode = CustomCharacter.Free; c.Attributes[AttributeSystem.Intellect] = 15; c.Budget = 77;
        Assert.Empty(CharacterWorkshop.Problems(c, Content, w));
    }

    [Fact]
    public void The_ceiling_can_be_raised_and_lowered()
    {
        var c = Preset("The Heir"); var w = Blank(c); var (total, _) = CharacterWorkshop.Cost(c, Content);
        c.Budget = 150; Assert.Equal(150, WorkshopLimits.For(c).Budget); Assert.Empty(CharacterWorkshop.Problems(c, Content, w));
        c.Budget = 40; if (total > 40) Assert.Contains(CharacterWorkshop.Problems(c, Content, w), x => x.Contains("over the ceiling of 40"));
        c.Attributes[AttributeSystem.Presence] = 8; c.Gifts.Add("genius"); var (more, lines) = CharacterWorkshop.Cost(c, Content);
        Assert.True(more > total); Assert.Contains(lines, l => l.what == "attributes"); Assert.Contains(lines, l => l.what == "gifts of birth");
    }

    [Fact]
    public void Apply_writes_the_final_attributes_and_gifts_on_the_person()
    {
        var c = Preset("The Officer"); var w = Blank(c); CharacterWorkshop.Apply(w, Content, c); var p = w.Protagonist!;
        Assert.Contains("keen_eyed", p.Gifts);
        Assert.Equal(AttributeSystem.Final(Content.Traits, c.Attributes, c.Nature, c.Gifts, AttributeSystem.Valour), AttributeSystem.Of(p, AttributeSystem.Valour));
        Assert.True(AttributeSystem.Of(p, AttributeSystem.Valour) > AttributeSystem.Middle);
        var plain = Preset("The New Man"); plain.Attributes.Clear(); plain.Gifts.Clear(); plain.Nature.Clear(); var w2 = Blank(plain); CharacterWorkshop.Apply(w2, Content, plain);
        Assert.Empty(w2.Protagonist!.Attributes);   // all at 5: nothing stored, the person is as any other
    }

    [Fact]
    public void Presets_fit_the_standard_ceiling_and_the_colossus_needs_no_limit()
    {
        foreach (var (name, _, spec) in CharacterWorkshop.Presets(Content))
        {
            var s = spec.Clone(); var w = Blank(s);
            if (s.Mode == CustomCharacter.Free) { Assert.Empty(CharacterWorkshop.Problems(s, Content, w)); s.Mode = CustomCharacter.Standard; Assert.NotEmpty(CharacterWorkshop.Problems(s, Content, w)); }
            else Assert.True(CharacterWorkshop.Problems(s, Content, w).Count == 0, name + ": " + string.Join("; ", CharacterWorkshop.Problems(s, Content, w)));
        }
    }

    [Theory]
    [InlineData(40)]
    [InlineData(60)]
    [InlineData(150)]
    public void The_dice_keep_within_the_ceiling(int budget)
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var s = CharacterWorkshop.Random(Content, seed, CustomCharacter.Standard, null, budget); var w = Blank(s);
            Assert.Equal(budget, s.Budget);
            var no = CharacterWorkshop.Problems(s, Content, w); Assert.True(no.Count == 0, $"seed {seed}: " + string.Join("; ", no));
            Assert.All(s.Nature, a => Assert.DoesNotContain(s.Nature, b => Content.Traits.Opposed(a, b)));
        }
    }
}
