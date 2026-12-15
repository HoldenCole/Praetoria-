using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The line of succession goes by birth (docs/HOUSEHOLD.md, "The line"): the heir's own children before the head's brothers,
/// and a wife of the start who married into the house after all of the blood.</summary>
public class SuccessionLineTests
{
    private static readonly string Root = ContentLocator.FindContentDir();

    private static Character Add(World w, House h, string id, string name, int age, string sex = "male", Character? parent = null)
    {
        var c = new Character { Id = id, Name = name, HouseId = h.Id, Age = age, Sex = sex, Alive = true };
        if (parent != null) { if (parent.Sex == "female") c.MotherId = parent.Id; else c.FatherId = parent.Id; }
        w.Characters[id] = c; h.Members.Add(id); w.Pools[id] = ActionPools.ForNpc();
        return c;
    }

    /* veteran W1: "1 Corvin (son), 2 Bastien (brother, 64), 3 Helene (wife), 4 Ysolde (son's wife), 5 Tamsin (granddaughter 9), 6 Pell (6)". */
    [Fact]
    public void The_old_lions_line_runs_son_grandchildren_brother_and_then_the_wives_who_married_in()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        var aurel = w.Protagonist!;
        Assert.Equal(new[] { "corvin_castellan", "tam_castellan", "pell_castellan", "bastien_castellan", "helene_castellan", "ysolde_castellan" },
            DynastySystem.Line(w, aurel).Select(c => c.Id).ToArray());
        Assert.Contains(DynastySystem.MarriedInChar, w.Char("helene_castellan")!.Flags);
        Assert.Contains(DynastySystem.MarriedInChar, w.Char("ysolde_castellan")!.Flags);
        Assert.DoesNotContain(DynastySystem.MarriedInChar, aurel.Flags);
        Assert.DoesNotContain(DynastySystem.MarriedInChar, w.Char("corvin_castellan")!.Flags);
        Assert.False(DisownSystem.OfTheBlood(w.Char("helene_castellan")!));   // one married in cannot be struck out, only the blood
        // Corvin dead: his daughter stands in his place, ahead of her great-uncle, and the window says so
        DynastySystem.Die(w, "corvin_castellan");
        Assert.Equal("tam_castellan", DynastySystem.FindHeir(w, aurel)!.Id);
        Assert.Equal("by primogeniture: your granddaughter, in the place of your late son Corvin Castellan", DynastySystem.HeirBy(w, aurel));
        // the grandchildren gone too, the brother: the nearest of the blood, before either wife
        DynastySystem.Die(w, "tam_castellan"); DynastySystem.Die(w, "pell_castellan");
        Assert.Equal("bastien_castellan", DynastySystem.FindHeir(w, aurel)!.Id);
        Assert.Equal("by primogeniture: you have no living child, so the nearest of the blood", DynastySystem.HeirBy(w, aurel));
    }

    /* dynast W3 and W30: under Dagny "1 Thessaly (8), 2 Rhea (2), 3 Oren (48), 4 Leonie (her sister), 5 Lucan (her brother)"; Oren is
       "a steward's son, sworn to the house". */
    [Fact]
    public void A_man_sworn_to_the_house_is_not_of_its_blood_and_stands_after_the_heads_sisters_and_their_issue()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), 12);
        var lucia = w.Protagonist!; var h = w.House(lucia.HouseId)!; var oren = w.Char("serval_oren")!;
        Assert.Contains(DynastySystem.SwornInChar, oren.Flags);
        Assert.False(DynastySystem.OfTheBlood(oren, lucia)); Assert.False(DisownSystem.OfTheBlood(oren));
        Assert.True(DynastySystem.OfTheBlood(w.Char("serval_aunt_vera")!, lucia));
        Assert.Equal("sworn to the house", Praetoria.Core.Presentation.Kinship.Of(w, lucia, oren));
        Assert.Equal(new[] { "serval_aunt_vera", "serval_castor", "serval_oren" }, DynastySystem.Line(w, lucia).Select(c => c.Id).ToArray());
        // a generation on: Lucia has laid the house down to her eldest, Dagny, who has a daughter; Oren has a daughter of his own
        var dagny = Add(w, h, "dagny", "Dagny Serval", 26, "female", lucia);
        Add(w, h, "leonie", "Leonie Serval", 22, "female", lucia); Add(w, h, "lucan", "Lucan Serval", 20, "male", lucia);
        Add(w, h, "thessaly", "Thessaly Serval", 8, "female", dagny); Add(w, h, "dorrit", "Dorrit", 12, "female", oren);
        lucia.Flags.Add(LifeSystem.RetiredChar);
        Assert.Equal("thessaly,leonie,lucan,serval_aunt_vera,serval_castor,dorrit,lucia_serval,serval_oren", string.Join(",", DynastySystem.Line(w, dagny).Select(c => c.Id)));
    }

    /* dynast C3: "Name instead" offered "Vera / Edric / Oren", never the head's own daughter, who was a child. */
    [Fact]
    public void Naming_another_heir_offers_the_heads_own_children_first_at_any_age()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), 12);
        var lucia = w.Protagonist!; var h = w.House(lucia.HouseId)!;
        h.NamedHeirId = "serval_aunt_vera";
        var dagny = Add(w, h, "dagny", "Dagny Serval", 1, "female", lucia);
        var choices = AmbitionSystem.HeirChoices(w, lucia);
        Assert.Equal(dagny.Id, choices[0].Who.Id); Assert.Null(choices[0].No);
        Assert.Equal("serval_oren", choices[^1].Who.Id);   // the sworn man last, after the blood
        Assert.DoesNotContain(choices, x => x.Who.Id == "serval_aunt_vera");   // named already
    }

    /* dynast D14: under the new head her brothers and sisters soured, −20 and more, "no card and no why line". */
    [Fact]
    public void Brothers_and_sisters_passed_over_for_the_seat_are_told_of_with_the_figure()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), 12);
        var lucia = w.Protagonist!; var h = w.House(lucia.HouseId)!;
        var dagny = Add(w, h, "dagny", "Dagny Serval", 26, "female", lucia);
        Add(w, h, "leonie", "Leonie Serval", 22, "female", lucia); Add(w, h, "lucan", "Lucan Serval", 20, "male", lucia);
        DynastySystem.HandOver(w, dagny);
        Assert.Contains(w.News, n => n.Text == $"Leonie and Lucan were passed over for the seat, and think {Praetoria.Core.Counted.Signed(-DynastySystem.PassedOverRegard)} of you for it.");
    }

    [Fact]
    public void Each_child_is_followed_by_their_own_line_eldest_first_and_ultimogeniture_turns_it_about()
    {
        var w = new World { ProtagonistId = "head", Turn = 10 };
        var h = new House { Id = "h", Name = "House Varro", SuccessionLaw = "primogeniture" }; w.Houses[h.Id] = h;
        var head = Add(w, h, "head", "Marcus Varro", 70);
        var brother = Add(w, h, "brother", "Gaius Varro", 66);
        var elder = Add(w, h, "elder", "Corvin Varro", 44, "male", head);
        var younger = Add(w, h, "younger", "Livia Varro", 40, "female", head);
        var elderSon = Add(w, h, "elder_son", "Aulus Varro", 12, "male", elder);
        var youngerSon = Add(w, h, "younger_son", "Titus Varro", 18, "male", younger);
        var nephew = Add(w, h, "nephew", "Decimus Varro", 30, "male", brother);
        string Line() => string.Join(",", DynastySystem.Line(w, head).Select(c => c.Id));
        Assert.Equal("elder,elder_son,younger,younger_son,brother,nephew", Line());
        h.SuccessionLaw = "ultimogeniture";
        Assert.Equal("younger,younger_son,elder,elder_son,nephew,brother", Line());   // the brother's line is not on record: by youth
        Assert.Equal("by ultimogeniture: your youngest child", DynastySystem.HeirBy(w, head));
        // a child long dead keeps their place by the year they were born, not by the age they died at
        h.SuccessionLaw = "primogeniture";
        DynastySystem.Die(w, "elder"); w.Turn += 30; foreach (var c in w.LivingCharacters()) c.Age += 30;
        Assert.Equal("elder_son", DynastySystem.FindHeir(w, head)!.Id);
        Assert.Equal(DynastySystem.BornIn(w, younger) - 4, DynastySystem.BornIn(w, elder));
    }

    /* veteran B3: "Lucius Lucent now leads House Lucent ... You stand at 0 with the new head, where the old stood at 25": Lucius is the
       head's son-in-law, the very marriage the +25 was for. */
    [Fact]
    public void A_son_in_law_who_comes_to_head_his_house_is_kin_from_the_day()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        var p = w.Protagonist!; var tamsin = w.Char("tam_castellan")!; tamsin.Age = 20;
        var x = w.Houses.Values.Where(h => h.Id != p.HouseId && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && Economy.HeadOf(w, h) is { Alive: true })
            .OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var old = Economy.HeadOf(w, x)!; x.HeadId = old.Id;
        var husband = Add(w, x, "zz_son_in_law", "Lucius Vane", 99);
        CourtshipSystem.Wed(w, tamsin, husband, CourtshipSystem.Arranged, log: false);
        LastingRegard.SyncKin(w);
        int kin = LastingRegard.KinHeld(w, old.Id, p.Id); Assert.True(kin >= LastingRegard.KinBase);
        DynastySystem.Die(w, old.Id); HeadSystem.Succeed(w);
        Assert.Equal(husband.Id, x.HeadId);
        Assert.Equal(kin, LastingRegard.KinHeld(w, husband.Id, p.Id));
        var news = w.News.Last(n => n.SubjectId == husband.Id).Text;
        // he stands toward you where the old head stood, the kin's regard carried over, and it is said so
        Assert.Contains($"The new head stands at {Praetoria.Core.Counted.Figure(w.GetRelationship(husband.Id, p.Id)!.Disposition)} toward you, as the old did.", news);
    }

    /* newcomer W17: "You stand at 0 with the new head", of a sister's husband of eight years, with nothing to say he was. */
    [Fact]
    public void A_new_head_who_is_kin_by_marriage_is_said_to_be_so()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        var p = w.Protagonist!;
        var kin = w.LivingCharacters().Where(c => c.Id != p.Id && Praetoria.Core.Presentation.Kinship.Of(w, p, c) is "your daughter" or "your son" or "your sister" or "your brother")
            .OrderBy(c => c.Id, StringComparer.Ordinal).First();
        kin.Age = Math.Max(kin.Age, 20);
        var x = w.Houses.Values.Where(h => h.Id != p.HouseId && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && Economy.HeadOf(w, h) is { Alive: true })
            .OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var old = Economy.HeadOf(w, x)!; x.HeadId = old.Id;
        var mate = Add(w, x, "zz_in_law", "Lucius Vane", 99, kin.Sex == "female" ? "male" : "female");
        CourtshipSystem.Wed(w, kin, mate, CourtshipSystem.Arranged, log: false);
        DynastySystem.Die(w, old.Id); HeadSystem.Succeed(w);
        Assert.Equal(mate.Id, x.HeadId);
        string tie = Praetoria.Core.Presentation.Ties.Closest(w, p, mate); Assert.NotEqual("", tie);
        Assert.Contains($", {tie},", w.News.Last(n => n.SubjectId == mate.Id).Text);
    }

    /* veteran W11: "On succession, Maren's hatred fell from −82 to −20 in the middle of the war my heir was fighting against her." */
    [Fact]
    public void An_enemy_at_war_with_the_house_hates_the_heir_as_the_old_head()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        var p = w.Protagonist!; var heir = DynastySystem.FindHeir(w, p)!;
        var foes = w.Houses.Values.Where(h => h.Id != p.HouseId && !World.Outsider(h.Id) && !Nation.IsHouse(h.Id) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).Take(2).ToList();
        var atWar = Economy.HeadOf(w, foes[0])!; var atPeace = Economy.HeadOf(w, foes[1])!;
        foreach (var f in new[] { atWar, atPeace }) { f.NatureTraits.Clear(); w.Relationship(f.Id, p.Id).Disposition = -82; w.Relationship(f.Id, heir.Id).Disposition = 0; }
        w.Wars.RemoveAll(x => x.Involves(p.HouseId)); w.Wars.Add(new War { HouseA = p.HouseId, HouseB = foes[0].Id, Since = w.Turn });
        InheritedRegard.Pass(w, p, heir);
        Assert.Equal(-82, w.GetRelationship(atWar.Id, heir.Id)!.Disposition);
        Assert.Equal(-InheritedRegard.Coldness, w.GetRelationship(atPeace.Id, heir.Id)!.Disposition);
    }
}
