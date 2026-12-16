using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Who may be matched with whom (docs/MARRIAGE.md): kin of a start with no recorded parents are still too close in blood, and a
/// child's match list keeps to those near in years. And kin do not mock each other's birth (docs/LIFE.md, "Why they think it").</summary>
public class FamilyMatchTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Load(string scenario, ulong seed = 7) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed);

    /* dynast W18: "A match to make" for Vera, 57, offered Castor Serval, 33, of House Thalen: her nephew. */
    [Fact]
    public void An_aunt_of_the_start_is_not_offered_her_nephew_though_neither_has_a_parent_on_record()
    {
        var w = Load("the_circling_heir");
        var vera = w.Char("serval_aunt_vera")!; var castor = w.Char("serval_castor")!; var lucia = w.Char("lucia_serval")!;
        Assert.Equal("", vera.MotherId + vera.FatherId + castor.MotherId + castor.FatherId);
        Assert.True(DynastySystem.AreKin(w, vera, castor)); Assert.True(DynastySystem.AreKin(w, lucia, castor));
        // Castor leaves for House Thalen, as he did in the year the dynast played: the houses differ now, the blood does not
        var thalen = w.House("thalen")!;
        w.House(castor.HouseId)!.Members.Remove(castor.Id); castor.HouseId = thalen.Id; thalen.Members.Add(castor.Id);
        Assert.Equal("too close in blood", CourtshipSystem.Bar(w, vera, castor));
        Assert.DoesNotContain(CourtshipSystem.Prospects(w, vera), x => x.person.Id == castor.Id);
        Assert.Contains(CourtshipSystem.Shut(w, vera), s => s.why == "too close in blood");
        // and people of other houses are not drawn in
        Assert.False(DynastySystem.AreKin(w, castor, w.Char("rowena_thalen")!));
        Assert.DoesNotContain(w.StartBlood.Keys, id => w.Char(id)!.HouseId != vera.HouseId && id != castor.Id);
    }

    [Fact]
    public void Brothers_of_the_start_bound_by_blood_are_one_family_and_a_married_in_wife_is_not_of_it()
    {
        var w = Load("the_old_lion");
        var aurel = w.Char("aurel_castellan")!; var bastien = w.Char("bastien_castellan")!; var corvin = w.Char("corvin_castellan")!;
        var helene = w.Char("helene_castellan")!; var ysolde = w.Char("ysolde_castellan")!;
        Assert.True(DynastySystem.AreKin(w, aurel, bastien));
        Assert.True(DynastySystem.AreKin(w, corvin, bastien));    // a nephew, through the father on record
        Assert.False(DynastySystem.AreKin(w, helene, bastien));   // a brother's wife is not of the blood
        Assert.False(DynastySystem.AreKin(w, ysolde, bastien));
        Assert.True(DynastySystem.AreKin(w, ysolde, w.Char("dace_marrow")!));   // her own brother is
    }

    [Fact]
    public void The_other_houses_never_match_kin_and_the_years_events_bring_no_match_of_your_blood()
    {
        var w = Load("the_circling_heir"); var tc = new TurnController(w, Content); tc.BeginTurn();
        for (int y = 0; y < 12; y++) { tc.EndTurn(); tc.BeginTurn(); }
        foreach (var r in w.Relationships.Where(r => r.Bond == BondType.Marriage && string.CompareOrdinal(r.FromId, r.ToId) < 0))
            if (w.Char(r.FromId) is { } a && w.Char(r.ToId) is { } b) Assert.False(DynastySystem.AreKin(w, a, b), $"{a.Name} wed {b.Name}, who is kin");
    }

    /* dynast W16: "Castor Serval called you a clerk's child" of his own cousin; Edric the same of his wife's aunt. */
    [Fact]
    public void Kin_never_slight_each_other_for_their_birth_or_their_family()
    {
        var w = Load("the_circling_heir");
        var lucia = w.Char("lucia_serval")!; var castor = w.Char("serval_castor")!; var rowena = w.Char("rowena_thalen")!;
        var thalen = w.House("thalen")!;
        w.House(castor.HouseId)!.Members.Remove(castor.Id); castor.BornHouseId = castor.HouseId; castor.HouseId = thalen.Id; thalen.Members.Add(castor.Id);
        int clerk = Array.FindIndex(RegardDeeds.Slights, t => t.Contains("a clerk's child"));
        int joke = Array.FindIndex(RegardDeeds.Slights, t => t.Contains("about {to's} family"));
        Assert.True(RegardDeeds.Kin(w, castor, lucia));
        Assert.False(RegardDeeds.Fits(w, clerk, castor, lucia)); Assert.False(RegardDeeds.Fits(w, joke, castor, lucia));
        Assert.True(RegardDeeds.Fits(w, clerk, rowena, lucia));   // from another house it may still be said
        for (int i = 0; i < 40; i++) Assert.DoesNotContain("clerk's child", RegardDeeds.SlightTold(w, castor, lucia).Deed);
        // one married into the house is of its family too, and so is anyone married to one of its blood
        var vera = w.Char("serval_aunt_vera")!;
        var husband = new Character { Id = "zz_husband", Name = "Edric Serval", HouseId = lucia.HouseId, Age = 30, Sex = "male", Alive = true, BornHouseId = rowena.HouseId };
        w.Characters[husband.Id] = husband;
        Assert.True(RegardDeeds.Kin(w, husband, vera)); Assert.False(RegardDeeds.Fits(w, clerk, husband, vera));
    }

    /* dynast I10: "Oren ... weds Vibia Aurelian ..., two years after Oren first asked": Oren never asked; the head arranged it. */
    [Fact]
    public void A_match_the_head_arranged_is_said_as_sought_and_not_as_asked_for()
    {
        var w = Load("the_circling_heir"); var oren = w.Char("serval_oren")!; var rowena = w.Char("rowena_thalen")!; w.Turn = 9;
        var suit = new Courtship { Id = "court_t", SuitorId = oren.Id, TargetId = rowena.Id, Since = 7, Own = false }; w.Courtships.Add(suit);
        Assert.Equal(", two years after the match was first sought", CourtshipSystem.CourtedSays(w, oren, rowena));
        suit.Since = 9; Assert.Equal(", the same year the match was sought", CourtshipSystem.CourtedSays(w, oren, rowena));
        suit.Own = true; suit.Since = 7; Assert.Equal($", two years after {Pronoun.He(oren)} first asked", CourtshipSystem.CourtedSays(w, oren, rowena));
        // the wedding's card, from the fact the wedding keeps: arranged, it is the head who sought it; a fact kept before it was said stays as it was
        var m = new Marriage { A = oren.Id, B = rowena.Id, Since = 9 };
        w.Facts[CourtshipSystem.CourtedFact + m.A + ":" + m.B] = $"7|{oren.Id}|0|||1";
        Assert.Equal($"You first sought the match for {oren.Name} in year 7, two years before.", MomentWords.CourtedWhy(w, m, oren, rowena, false));
        w.Facts[CourtshipSystem.CourtedFact + m.A + ":" + m.B] = $"7|{oren.Id}|0||";
        Assert.StartsWith($"{oren.Name} first asked for {rowena.Name} in year 7", MomentWords.CourtedWhy(w, m, oren, rowena, false));
    }

    /* dynast I7: Oren's ambition said "Let him court whom he chooses" for seven years in which there was nobody for him to court. */
    [Fact]
    public void A_great_loves_advice_says_when_there_is_nobody_near_their_age_to_court()
    {
        var w = Load("the_circling_heir"); var oren = w.Char("serval_oren")!;
        oren.Pursuit = new Pursuit { Goal = "win_a_great_love" };
        Assert.StartsWith("Let him court whom he chooses", AmbitionSystem.HelpSays(w, oren));
        foreach (var t in CourtshipSystem.Free(w, oren).ToList()) t.Flags.Add(DynastySystem.HiddenFlag);
        Assert.Empty(CourtshipSystem.Free(w, oren));
        string says = AmbitionSystem.HelpSays(w, oren);
        Assert.Contains("nobody to court", says); Assert.Contains("Dynasty, Marriages", says);
    }

    /* veteran W7: Tamsin, 11, was offered Caden Morrow, 35, first. */
    [Fact]
    public void A_child_is_not_promised_across_more_than_fifteen_years_and_the_nearest_in_years_come_first()
    {
        var w = Load("the_old_lion"); var tamsin = w.Char("tam_castellan")!;
        tamsin.Age = 11;
        var other = w.Houses.Values.First(h => h.Id != tamsin.HouseId && !World.Outsider(h.Id));
        Character Man(string id, int age) { var c = new Character { Id = id, Name = id + " " + other.Name, HouseId = other.Id, Age = age, Sex = "male", Alive = true }; w.Characters[id] = c; other.Members.Add(id); w.Pools[id] = ActionPools.ForNpc(); return c; }
        var old = Man("zz_old", 35); var near = Man("zz_near", 13); var grown = Man("zz_grown", 26);
        Assert.Equal("too many years between them", CourtshipSystem.Bar(w, tamsin, old));
        Assert.Null(CourtshipSystem.Bar(w, tamsin, grown));
        Assert.Null(CourtshipSystem.Bar(w, tamsin, near));
        var list = CourtshipSystem.Prospects(w, tamsin).Select(x => x.person).ToList();
        Assert.DoesNotContain(list, c => c.Id == old.Id);
        Assert.All(list, c => Assert.True(Math.Abs(c.Age - tamsin.Age) <= CourtshipSystem.MostYearsApartChild));
        Assert.True(list.FindIndex(c => c.Id == near.Id) < list.FindIndex(c => c.Id == grown.Id));
        // nearest in years first, five years at a time
        var gaps = list.Select(c => Math.Abs(c.Age - tamsin.Age) / 5).ToList();
        Assert.Equal(gaps.OrderBy(g => g).ToList(), gaps);
        // grown, the old rule of thirty years stands
        tamsin.Age = 20; Assert.Null(CourtshipSystem.Bar(w, tamsin, old));
    }

    /* dynast W5: "the match to make list (now for Vera, 51) still offers Edric Thalen 27 though he is being courted by the head". */
    [Fact]
    public void One_the_head_courts_is_not_offered_to_another_of_the_house()
    {
        var w = Load("the_circling_heir");
        var vera = w.Char("serval_aunt_vera")!; var lucia = w.Char("lucia_serval")!; var edric = w.Char("edric_thalen")!;
        Assert.Contains(CourtshipSystem.Prospects(w, vera), x => x.person.Id == edric.Id);
        w.Courtships.Add(new Courtship { Id = "c_lucia_edric", SuitorId = lucia.Id, TargetId = edric.Id, Since = w.Turn });
        Assert.Equal(lucia.Id, CourtshipSystem.CourtedByKin(w, vera, edric)?.Id);
        Assert.DoesNotContain(CourtshipSystem.Prospects(w, vera), x => x.person.Id == edric.Id);
        Assert.Contains(CourtshipSystem.Shut(w, vera), s => s.why == "courted by another of your house");
        Assert.Null(CourtshipSystem.CourtedByKin(w, lucia, edric));   // the head's own suit is hers, not a bar to it
    }

    /* dynast I4: "with family at 57 and the dowry set to None, whose tooltip says Their yes −16, the line says the match stands at 45
       with them and needs 50 (57 − 16 = 41)". The refusal names each part of the reckoning. */
    [Fact]
    public void A_refused_match_says_what_its_figure_is_made_of()
    {
        var w = Load("the_circling_heir");
        var lucia = w.Char("lucia_serval")!; var edric = w.Char("edric_thalen")!;
        var suit = new Courtship { Id = "c_lucia_edric", SuitorId = lucia.Id, TargetId = edric.Id, Since = w.Turn, Consent = 30, Favour = 40 };
        w.Courtships.Add(suit);
        var (ok, score, why) = CourtshipSystem.Answer(w, suit, CourtshipSystem.None, "");
        Assert.False(ok);
        int noDowry = CourtshipSystem.NoDowry(w, lucia, edric), tie = CourtshipSystem.OldTie(w, edric);
        Assert.Equal(30 - noDowry + tie + WealthSystem.EstateMatchOf(w, lucia), score);
        Assert.Contains($"the match stands at {Counted.Figure(score)} with them (the family's yes 30, the dowry {Counted.Signed(-noDowry)}", why);
        Assert.EndsWith($") and needs {CourtshipSystem.AcceptAt}", why);
        Assert.DoesNotContain("favour", why);   // a part that adds nothing is not named
    }

    /* politician C4: "The family 19", with nothing to say what it is made of. D4: "I enrolled and became Warden in the same year and the
       family's yes did not move by a point". */
    [Fact]
    public void The_familys_yes_says_what_it_is_made_of_and_moves_when_the_house_rises()
    {
        var w = Load("the_circling_heir");
        var lucia = w.Char("lucia_serval")!; var edric = w.Char("edric_thalen")!; lucia.CareerRank = 0;
        var parts = CourtshipSystem.ConsentMade(w, lucia, edric);
        Assert.Equal(Math.Clamp(parts.Sum(x => x.by), 0, 80), CourtshipSystem.StartConsent(w, lucia, edric));
        Assert.Equal(("to begin", 30), parts[0]);
        var suit = new Courtship { Id = "c_lucia_edric", SuitorId = lucia.Id, TargetId = edric.Id, Since = w.Turn, Consent = 26 };
        suit.Weighed = CourtshipSystem.StartConsent(w, lucia, edric); w.Courtships.Add(suit);
        string says = CourtshipSystem.ConsentSays(w, suit);
        Assert.StartsWith("Weighed on: 30 to begin, ", says);
        foreach (var (what, _) in parts.Skip(1)) Assert.Contains(what, says);
        Assert.Contains($"moved it {Counted.Signed(26 - suit.Weighed)}, to 26", says);
        // the house rises a rank: the family's yes moves with it, once
        int before = suit.Consent, weighed = suit.Weighed;
        lucia.CareerRank += 2;
        CourtshipSystem.Reweigh(w, suit, lucia, edric);
        int moved = CourtshipSystem.StartConsent(w, lucia, edric) - weighed;
        Assert.True(moved > 0); Assert.Equal(before + moved, suit.Consent);
        CourtshipSystem.Reweigh(w, suit, lucia, edric); Assert.Equal(before + moved, suit.Consent);
        // a save from before it was kept moves nothing the first time
        var old = new Courtship { Id = "c_old", SuitorId = lucia.Id, TargetId = edric.Id, Consent = 40 };
        CourtshipSystem.Reweigh(w, old, lucia, edric); Assert.Equal(40, old.Consent); Assert.Equal(CourtshipSystem.StartConsent(w, lucia, edric), old.Weighed);
    }

    /* politician W10: "weds Petra Varga ..., for love, and in a hurry to be about it, seven years after Marcus Crane first asked". */
    [Fact]
    public void A_suit_of_some_years_is_never_said_to_be_in_a_hurry()
    {
        for (int i = 0; i < 60; i++) Assert.DoesNotContain("hurry", CourtshipSystem.Gladly("a" + i, "b" + i, slow: true));
        Assert.Contains(Enumerable.Range(0, 60), i => CourtshipSystem.Gladly("a" + i, "b" + i).Contains("hurry"));
    }

    /* dynast I5: "Your heir is Vera Serval ... until a child of yours is born", though the heir the head named held when the child came.
       dynast I13: a promise of a child said "will think +25 of you", and on the day "Nothing that can be counted changed by it". */
    [Fact]
    public void The_match_confirm_says_a_named_heir_holds_and_a_promise_brings_the_kin_tie_at_the_wedding()
    {
        var w = Load("the_circling_heir");
        var lucia = w.Char("lucia_serval")!; var edric = w.Char("edric_thalen")!; var vera = w.Char("serval_aunt_vera")!; var serval = w.House(lucia.HouseId)!;
        serval.NamedHeirId = vera.Id;
        var suit = new Courtship { Id = "c_lucia_edric", SuitorId = lucia.Id, TargetId = edric.Id, Since = w.Turn, Consent = 60, Favour = 60 };
        var (_, body, _) = CourtshipSystem.WeddingConfirm(w, suit, CourtshipSystem.Customary, "");
        Assert.Contains($"Your heir is {vera.Name}, ", body); Assert.Contains(", whom you named, and stays so when a child of yours is born.", body);
        Assert.DoesNotContain("until a child of yours is born", body);
        Assert.Contains("of you while the marriage stands", body);
        // a promise between two children: the tie of kin comes with the wedding
        var thalen = w.House("thalen")!;
        var girl = new Character { Id = "zz_girl", Name = "Philippa Serval", HouseId = serval.Id, Age = 10, Sex = "female", Alive = true, MotherId = lucia.Id }; w.Characters[girl.Id] = girl; serval.Members.Add(girl.Id);
        var boy = new Character { Id = "zz_boy", Name = "Aulus Thalen", HouseId = thalen.Id, Age = 11, Sex = "male", Alive = true }; w.Characters[boy.Id] = boy; thalen.Members.Add(boy.Id);
        var promise = new Courtship { Id = "c_girl_boy", SuitorId = girl.Id, TargetId = boy.Id, Since = w.Turn, Consent = 60, Own = false };
        (_, body, _) = CourtshipSystem.WeddingConfirm(w, promise, CourtshipSystem.Customary, "");
        Assert.Contains("of you once they are wed, and while the marriage stands", body);
    }
}
