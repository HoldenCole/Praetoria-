using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Struck from the line, cast out, and the undutiful will (docs/HOUSEHOLD.md; docs/IDEAS_FROM_MODS.md, entry 3): the head may
/// strike a grown relative of the blood out of the line or cast them out of the house, at a price in legitimacy and the kin's regard
/// unless the record holds cause, and undo either at the same price; the one struck strikes back through the family's own rules; a
/// child struck out with no cause may sue at the head's death; other houses do it for plain causes.</summary>
public class DisinheritTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static Character Add(World w, House h, string id, string name, int age, string sex = "male", Character? parent = null, params string[] natures)
    {
        var c = new Character { Id = id, Name = name, HouseId = h.Id, Age = age, Sex = sex, CareerTrack = "law", CareerRank = 1, Ambition = "amass_a_fortune" };
        if (parent != null) { if (parent.Sex == "female") c.MotherId = parent.Id; else c.FatherId = parent.Id; }
        foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Wed(World w, Character a, Character b) { w.Relationship(a.Id, b.Id).Bond = BondType.Marriage; w.Relationship(b.Id, a.Id).Bond = BondType.Marriage; }
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;

    /// <summary>A small world: the player's House Varro (a head, three grown children, a grandchild), two other houses, and an upright
    /// praetor of a third.</summary>
    private static (World w, House h, Character head, Character eldest, Character second, Character third, CommandContext ctx) Small()
    {
        var w = new World { ProtagonistId = "head", Turn = 10 };
        var h = new House { Id = "h", Name = "House Varro", Legitimacy = 50 }; w.Houses[h.Id] = h;
        var o = new House { Id = "o", Name = "House Oriel", Legitimacy = 40 }; w.Houses[o.Id] = o;
        var b = new House { Id = "b", Name = "House Bench", Legitimacy = 40 }; w.Houses[b.Id] = b;
        var head = Add(w, h, "head", "Marcus Varro", 60);
        var eldest = Add(w, h, "eldest", "Corvin Varro", 34, "male", head);
        var second = Add(w, h, "second", "Livia Varro", 30, "female", head);
        var third = Add(w, h, "third", "Tiber Varro", 26, "male", head);
        Add(w, h, "grandchild", "Pia Varro", 6, "female", eldest);
        Add(w, o, "oriel", "Sabina Oriel", 50, "female");
        var judge = Add(w, b, "judge", "Quintus Bench", 50, "male", null, "Just"); judge.Ambition = "";
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = b.Id, CharacterId = judge.Id, SinceTurn = 1 });
        LegitimacyBook.Open(w);
        return (w, h, head, eldest, second, third, new CommandContext(w, TestContent.Rng()));
    }
    private static string? Try(CommandContext ctx, string actor, string what, string who) => new DisownCommand(actor, what, who).Refusal(ctx);
    private static void Do(CommandContext ctx, string actor, string what, string who) { var c = new DisownCommand(actor, what, who); Assert.Null(c.Refusal(ctx)); c.Execute(ctx); }

    [Fact]
    public void Striking_out_is_refused_for_anyone_but_a_grown_relative_of_the_blood_who_is_not_the_named_heir()
    {
        var (w, h, head, eldest, second, third, ctx) = Small();
        Assert.Equal("only the head of a house decides who stands in its line", Try(ctx, eldest.Id, DisownCommand.Strike, second.Id));
        Assert.Equal("you cannot strike yourself from your own line", Try(ctx, head.Id, DisownCommand.Strike, head.Id));
        Assert.Contains("is a child: only someone grown can be struck from the line", Try(ctx, head.Id, DisownCommand.Strike, "grandchild"));
        Assert.Equal("they are not of your house", Try(ctx, head.Id, DisownCommand.Strike, "oriel"));
        var ward = Add(w, h, "ward", "Aulus Oriel", 20); ward.BornHouseId = "o";
        Assert.Contains("is not of the blood of the house", Try(ctx, head.Id, DisownCommand.Strike, ward.Id));
        Assert.Contains("is not of the blood of the house", Try(ctx, head.Id, DisownCommand.CastOut, ward.Id));
        h.NamedHeirId = third.Id;
        Assert.Equal($"{third.Name} is the heir you named: name another, or leave it to the law, first", Try(ctx, head.Id, DisownCommand.Strike, third.Id));
        Assert.Equal($"{third.Name} is the heir you named: name another, or leave it to the law, first", Try(ctx, head.Id, DisownCommand.CastOut, third.Id));
        h.NamedHeirId = "";
        h.Legitimacy = 2;
        Assert.Equal("striking him out would cost 3 legitimacy and the house has 2", Try(ctx, head.Id, DisownCommand.Strike, eldest.Id));
        Assert.Equal("casting him out would cost 5 legitimacy and the house has 2", Try(ctx, head.Id, DisownCommand.CastOut, eldest.Id));
        h.Legitimacy = 50;
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        Assert.Equal($"{eldest.Name} is struck from the line already", Try(ctx, head.Id, DisownCommand.Strike, eldest.Id));
        Assert.Equal($"{second.Name} stands in the line", Try(ctx, head.Id, DisownCommand.Restore, second.Id));
        Assert.Equal($"{second.Name} was not cast out of your house", Try(ctx, head.Id, DisownCommand.TakeBack, second.Id));
        Assert.Equal("no such thing", Try(ctx, head.Id, "disown", second.Id));
        // the last who could follow cannot be struck or cast out
        Do(ctx, head.Id, DisownCommand.Strike, second.Id); w.Characters["grandchild"].Alive = false; ward.Alive = false;
        Assert.Equal($"there is nobody else to stand in the line: struck out, {third.Name} would still be your heir", Try(ctx, head.Id, DisownCommand.Strike, third.Id));
        foreach (var id in new[] { eldest.Id, second.Id }) { w.Characters[id].Alive = false; }
        Assert.Equal($"{third.Name} is the only one who could follow you: cast out, the house would have nobody", Try(ctx, head.Id, DisownCommand.CastOut, third.Id));
    }

    [Fact]
    public void Struck_out_with_no_cause_costs_legitimacy_and_the_kins_regard_and_they_stand_last_in_the_line()
    {
        var (w, h, head, eldest, second, third, ctx) = Small();
        Assert.Equal(eldest.Id, DynastySystem.FindHeir(w, head)!.Id);
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        Assert.Equal(47, h.Legitimacy); Assert.Equal(-3, h.LegitimacyRecord.Totals[LegitimacyBook.Family]);
        Assert.Contains(h.LegitimacyRecord.Changes, x => x.Line.Contains("struck from the line with no cause"));
        Assert.Equal(-DisownSystem.StrikeKin, Regard(w, second, head)); Assert.Equal(-DisownSystem.StrikeKin, Regard(w, third, head));
        Assert.Equal(-DisownSystem.StrikeSelf, Regard(w, eldest, head));
        Assert.True(DisownSystem.IsStruck(eldest)); Assert.Equal(eldest.Id, h.Members.First(id => id == eldest.Id));   // still of the house
        var line = DynastySystem.Line(w, head); Assert.Equal(second.Id, line[0].Id); Assert.Equal(eldest.Id, line[^1].Id);
        Assert.Equal("grandchild", line[^2].Id);   // their own child stands in the line still
        // the record
        var d = Assert.Single(w.Disownings); Assert.Equal(DisownSystem.Struck, d.Kind); Assert.Equal("", d.Cause); Assert.Equal(3, d.Legitimacy); Assert.Equal(5, d.KinRegard); Assert.True(d.Stands);
        // the grievance: they want their place back, which makes them wilful, and nobody can name them heir
        Assert.Equal("seize_the_throne", eldest.Ambition); Assert.Equal("amass_a_fortune", d.WasAmbition); Assert.True(CourtshipSystem.Wilful(eldest));
        Assert.Equal($"{eldest.Name} is struck from the line: restore him to it first", AmbitionSystem.NameHeirRefusal(w, head, eldest));
        Assert.Contains(second.Name, DisownSystem.StrikeSays(w, second));
        Assert.Contains("no cause on the record", DisownSystem.StrikeSays(w, second));
        Assert.True(w.HasFlag(DisownSystem.StruckFlag));
        Assert.Contains(eldest.Life!.Deeds, x => x.Text.Contains("struck from the line") && x.Kind == "failure");
    }

    [Fact]
    public void With_cause_on_the_record_it_costs_nothing_but_their_own_regard()
    {
        // each thing the record holds is a cause
        var (w, h, head, eldest, _, _, _) = Small();
        Assert.Null(DisownSystem.Cause(w, eldest));
        eldest.Flags.Add(FamilySystem.DefiantFlag); Assert.Equal("has grown defiant of the head", DisownSystem.Cause(w, eldest)); eldest.Flags.Remove(FamilySystem.DefiantFlag);
        w.WorldCounters[DisownSystem.DefiedKey(eldest.Id)] = 4; Assert.Equal("defied the head in year 4", DisownSystem.Cause(w, eldest));
        w.Turn = 4 + DisownSystem.CauseYears + 1; Assert.Null(DisownSystem.Cause(w, eldest)); w.Turn = 10;   // it does not count for ever
        w.WorldCounters.Remove(DisownSystem.DefiedKey(eldest.Id));
        eldest.Flags.Add(CourtshipSystem.ElopedChar); Assert.Equal("married without the head's leave", DisownSystem.Cause(w, eldest)); eldest.Flags.Remove(CourtshipSystem.ElopedChar);
        w.WorldCounters[DisownSystem.WedKey(eldest.Id)] = 8; Assert.Equal("married without the head's leave in year 8", DisownSystem.Cause(w, eldest)); w.WorldCounters.Remove(DisownSystem.WedKey(eldest.Id));
        eldest.Flags.Add(FamilySystem.DefectedFlag); Assert.Equal("once left the house for a rival", DisownSystem.Cause(w, eldest)); eldest.Flags.Remove(FamilySystem.DefectedFlag);
        eldest.Flags.Add(FeudSystem.RefusedFieldChar); Assert.Contains("did not come", DisownSystem.Cause(w, eldest)); eldest.Flags.Remove(FeudSystem.RefusedFieldChar);
        w.WorldCounters[LadderSystem.BarredKey(eldest.Id)] = 9 + LadderSystem.BarYears; Assert.Equal("was put out of office for what he did in it, in year 9", DisownSystem.Cause(w, eldest));
        // a failure is not a cause: losing an election is no shame on the house
        w.WorldCounters.Remove(LadderSystem.BarredKey(eldest.Id)); AmbitionSystem.Setback(w, eldest, "Stood for quaestor and was not chosen."); Assert.Null(DisownSystem.Cause(w, eldest));

        var (w2, h2, head2, eldest2, second2, _, ctx2) = Small(); eldest2.Flags.Add(FamilySystem.DefiantFlag);
        Assert.Contains("The record holds cause", DisownSystem.StrikeSays(w2, eldest2));
        Do(ctx2, head2.Id, DisownCommand.Strike, eldest2.Id);
        Assert.Equal(50, h2.Legitimacy); Assert.Equal(0, Regard(w2, second2, head2)); Assert.Equal(-DisownSystem.StrikeSelfWithCause, Regard(w2, eldest2, head2));
        var d = Assert.Single(w2.Disownings); Assert.Equal("has grown defiant of the head", d.Cause); Assert.Equal(0, d.Legitimacy);
        // and undoing it costs the nothing it cost
        Do(ctx2, head2.Id, DisownCommand.Restore, eldest2.Id); Assert.Equal(50, h2.Legitimacy); Assert.Equal(0, Regard(w2, second2, head2));
    }

    [Fact]
    public void Restored_to_the_line_at_the_price_it_cost_and_they_want_what_they_wanted()
    {
        var (w, h, head, eldest, second, _, ctx) = Small();
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        Assert.Contains("3 legitimacy", DisownSystem.RestoreSays(w, eldest));
        h.Legitimacy = 2; Assert.Equal("restoring him, at the price striking him out cost, would cost 3 legitimacy and the house has 2", Try(ctx, head.Id, DisownCommand.Restore, eldest.Id)); h.Legitimacy = 47;
        Assert.Equal("only the head of a house decides who stands in its line", Try(ctx, second.Id, DisownCommand.Restore, eldest.Id));
        Do(ctx, head.Id, DisownCommand.Restore, eldest.Id);
        Assert.Equal(44, h.Legitimacy); Assert.Equal(-2 * DisownSystem.StrikeKin, Regard(w, second, head));
        Assert.Equal(-DisownSystem.StrikeSelf + DisownSystem.RestoreSelf, Regard(w, eldest, head));
        Assert.False(DisownSystem.IsStruck(eldest)); Assert.Equal(eldest.Id, DynastySystem.FindHeir(w, head)!.Id); Assert.Equal("amass_a_fortune", eldest.Ambition);
        var d = Assert.Single(w.Disownings); Assert.False(d.Stands); Assert.Equal("restored", d.Ended);
        Assert.Equal(1, w.Counter(DisownSystem.RestoredKey));
    }

    [Fact]
    public void A_loyal_relative_takes_it_quietly()
    {
        var (w, _, head, eldest, _, _, ctx) = Small(); eldest.NatureTraits.Add("Loyal");
        Assert.Contains("takes it quietly", DisownSystem.StrikeSays(w, eldest));
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        Assert.Equal("amass_a_fortune", eldest.Ambition); Assert.False(CourtshipSystem.Wilful(eldest));
        // nor does anyone of the house move when the family has no wills of its own
        var (w2, _, head2, eldest2, _, _, ctx2) = Small(); w2.FamilyAutonomy = 0;
        Do(ctx2, head2.Id, DisownCommand.Strike, eldest2.Id); Assert.Equal("amass_a_fortune", eldest2.Ambition);
    }

    [Fact]
    public void One_struck_out_strikes_back_through_the_familys_own_rules()
    {
        var (w, h, head, eldest, _, _, ctx) = Small(); var rival = w.Char("oriel")!; w.Relationship(rival.Id, head.Id).Disposition = -40;
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);   // they think -25 of the head now, and want the seat
        new FamilySystem().Tick(w);
        Assert.Contains(FamilySystem.DefiantFlag, eldest.Flags);   // wilful and ill-disposed: they grow defiant
        Assert.True(Regard(w, eldest, rival) > 0);   // and warm to the house that thinks worst of the head
        DisownSystem.Tick(w); Assert.Equal(w.Turn, w.Counter(DisownSystem.DefiedKey(eldest.Id)));   // the defiance goes on the record
        // low enough, the family's own rule takes them to the rival's house
        w.Relationship(eldest.Id, head.Id).Disposition = -70; new FamilySystem().Tick(w);
        Assert.Equal(rival.HouseId, eldest.HouseId); Assert.Contains(FamilySystem.DefectedFlag, eldest.Flags);
        DisownSystem.Tick(w);
        Assert.False(DisownSystem.IsStruck(eldest)); Assert.Equal("left", w.Disownings.First(d => d.HouseId == h.Id).Ended);   // struck from a line they are no longer of
    }

    [Fact]
    public void Cast_out_they_go_to_a_spouses_house_a_patrons_a_parents_or_alone_and_take_their_purse()
    {
        // to a husband or wife's house
        var (w, h, head, eldest, second, _, ctx) = Small(); var oriel = w.Char("oriel")!; Wed(w, eldest, oriel); eldest.Purse = 12;
        var fleet = new Fleet { Id = "f", Name = "The Varro Guard", OwnerId = h.Id, AdmiralId = eldest.Id }; w.Fleets[fleet.Id] = fleet;
        var sword = new Heirloom { Id = "sword", Name = "the Varro sword", Kind = "sword", HolderId = eldest.Id, OfHouseId = h.Id, Value = 10 }; var seal = new Heirloom { Id = "seal", Name = "the Varro seal", Kind = "signet", HolderId = eldest.Id, OfHouseId = h.Id, Value = 10, Entailed = true };
        w.Heirlooms.Add(sword); w.Heirlooms.Add(seal); h.Duties.Add(new Duty { Role = "steward", HolderId = eldest.Id });
        Assert.Contains("He goes to House Oriel, his wife's house", DisownSystem.CastOutSays(w, eldest));
        Do(ctx, head.Id, DisownCommand.CastOut, eldest.Id);
        Assert.Equal("o", eldest.HouseId); Assert.DoesNotContain(eldest.Id, h.Members); Assert.Contains(eldest.Id, w.House("o")!.Members);
        Assert.Equal(h.Id, eldest.BornHouseId); Assert.True(HouseholdSystem.IsFound(eldest));   // living there as one taken in
        Assert.Equal(12, eldest.Purse); Assert.Equal(eldest.Id, sword.HolderId); Assert.Equal(head.Id, seal.HolderId);   // the purse and their own things go with them; the entailed stays
        Assert.Equal("", fleet.AdmiralId); Assert.Empty(h.Duties);
        Assert.Equal(45, h.Legitimacy); Assert.Equal(-DisownSystem.CastKin, Regard(w, second, head)); Assert.Equal(-DisownSystem.CastSelf, Regard(w, eldest, head));
        Assert.Equal("outshine_all_rivals", eldest.Ambition); Assert.Contains(DisownSystem.CastOutChar, eldest.Flags);
        var d = Assert.Single(w.Disownings); Assert.Equal(DisownSystem.BySpouse, d.WentHow); Assert.Equal("o", d.WentTo);
        Assert.DoesNotContain(DynastySystem.Line(w, head), c => c.Id == eldest.Id);
        Assert.True(w.HasFlag(DisownSystem.CastFlag));

        // to a patron's
        var (w2, h2, head2, eldest2, _, _, ctx2) = Small(); eldest2.PatronId = "judge";
        Do(ctx2, head2.Id, DisownCommand.CastOut, eldest2.Id); Assert.Equal("b", eldest2.HouseId); Assert.Equal(DisownSystem.ByPatron, w2.Disownings[0].WentHow);

        // to a parent's people
        var (w3, h3, head3, eldest3, _, _, ctx3) = Small(); var mother = Add(w3, w3.House("o")!, "mother", "Aemilia Oriel", 58, "female"); eldest3.MotherId = mother.Id;
        Do(ctx3, head3.Id, DisownCommand.CastOut, eldest3.Id); Assert.Equal("o", eldest3.HouseId); Assert.Equal(DisownSystem.ByParent, w3.Disownings[0].WentHow);

        // alone: the first of a new name, whose treasury is their purse
        var (w4, h4, head4, eldest4, _, _, ctx4) = Small(); eldest4.Purse = 9;
        Assert.Contains("founds a name of his own", DisownSystem.CastOutSays(w4, eldest4));
        Do(ctx4, head4.Id, DisownCommand.CastOut, eldest4.Id);
        var mine = w4.House(eldest4.HouseId)!; Assert.Equal("House Varro Minor", mine.Name); Assert.Equal("landless", mine.Title); Assert.Equal(9, mine.Treasury.Credits); Assert.Equal(0, eldest4.Purse);
        Assert.Equal(eldest4.Id, mine.HeadId); Assert.Equal("", eldest4.BornHouseId); Assert.Equal(DisownSystem.Alone, w4.Disownings[0].WentHow); Assert.Equal(1, w4.Counter(DisownSystem.NewNamesKey));
        HouseSystem.Tick(w4); Assert.NotNull(w4.House(mine.Id));   // a name with someone in it stays on the rolls
        // one struck out first and then cast out: the striking ends, the casting out stands
        var (w5, _, head5, eldest5, _, _, ctx5) = Small();
        Do(ctx5, head5.Id, DisownCommand.Strike, eldest5.Id); Do(ctx5, head5.Id, DisownCommand.CastOut, eldest5.Id);
        Assert.False(DisownSystem.IsStruck(eldest5)); Assert.Equal("cast_out", w5.Disownings[0].Ended); Assert.True(w5.Disownings[1].Stands);
    }

    [Fact]
    public void Taken_back_at_the_price_it_cost_if_they_will_come()
    {
        var (w, h, head, eldest, second, _, ctx) = Small(); eldest.Purse = 9;
        Do(ctx, head.Id, DisownCommand.CastOut, eldest.Id); var founded = w.House(eldest.HouseId)!;
        w.Relationship(eldest.Id, head.Id).Disposition = -61;
        Assert.Equal($"{eldest.Name} will not come back: he thinks −61 of you, and it would take −60 or better", Try(ctx, head.Id, DisownCommand.TakeBack, eldest.Id));
        w.Relationship(eldest.Id, head.Id).Disposition = -30;
        var son = Add(w, founded, "newson", "Gaius Corvin", 2, "male", eldest);
        Assert.Equal($"{eldest.Name} leads {founded.Name} now, and will not leave its people", Try(ctx, head.Id, DisownCommand.TakeBack, eldest.Id));
        son.Alive = false;
        Assert.Contains("5 legitimacy", DisownSystem.TakeBackSays(w, eldest));
        Do(ctx, head.Id, DisownCommand.TakeBack, eldest.Id);
        Assert.Equal(h.Id, eldest.HouseId); Assert.Contains(eldest.Id, h.Members); Assert.DoesNotContain(eldest.Id, founded.Members); Assert.Equal("", eldest.BornHouseId);
        Assert.Equal(9, eldest.Purse); Assert.Equal(0, founded.Treasury.Credits);   // the name was only them: what it had is theirs again
        Assert.Equal(40, h.Legitimacy); Assert.Equal(-2 * DisownSystem.CastKin, Regard(w, second, head)); Assert.Equal(-30 + DisownSystem.TakeBackSelf, Regard(w, eldest, head));
        Assert.Equal("amass_a_fortune", eldest.Ambition); Assert.DoesNotContain(DisownSystem.CastOutChar, eldest.Flags); Assert.Equal("taken_back", w.Disownings[0].Ended);
        Assert.Contains(eldest.Id, DynastySystem.Line(w, head).Select(c => c.Id));
        HouseSystem.Tick(w); Assert.Null(w.House(founded.Id));   // and the empty name passes out of the rolls
    }

    /// <summary>The head with a purse and an heirloom strikes the eldest out with no cause, and dies.</summary>
    private static (World w, House h, Character heir, Character child, WillSuit suit) Will(string judgeNature = "Just")
    {
        var (w, h, head, eldest, second, _, ctx) = Small(); var judge = w.Char("judge")!; judge.NatureTraits.Clear(); if (judgeNature.Length > 0) judge.NatureTraits.Add(judgeNature);
        head.Purse = 40; second.Purse = 5;
        w.Heirlooms.Add(new Heirloom { Id = "library", Name = "the Varro library", Kind = "library", HolderId = head.Id, OfHouseId = h.Id, Value = 30 });
        w.Heirlooms.Add(new Heirloom { Id = "seal", Name = "the Varro seal", Kind = "signet", HolderId = head.Id, OfHouseId = h.Id, Value = 50, Entailed = true });
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        DynastySystem.Die(w, head.Id, "of age");
        Assert.Equal(second.Id, w.ProtagonistId);
        return (w, h, second, eldest, Assert.Single(w.WillSuits));
    }
    private static void NextYear(World w) { w.Turn++; DisownSystem.Tick(w); }

    [Fact]
    public void At_the_heads_death_a_child_struck_out_with_no_cause_sues_that_the_will_was_undutiful_and_an_upright_praetor_finds_for_them()
    {
        var (w, h, heir, child, s) = Will();
        Assert.Equal(child.Id, s.PlaintiffId); Assert.Equal("judge", s.JudgeId); Assert.Equal(10, s.Share); Assert.Equal(new[] { "library" }, s.Items);   // a quarter of 4,000 credits, and the library; the seal is entailed
        Assert.True(w.HasFlag(DisownSystem.SuitFlag)); Assert.Contains(w.News, n => n.Text.Contains("undutiful") && n.Target == "senate:ladder");
        Assert.Contains("1,000 credits", DisownSystem.AsksSays(w, s)); Assert.Contains("the Varro library", DisownSystem.AsksSays(w, s));
        // it is on the docket with the house's other suits
        var line = Assert.Single(Docket.Of(w, Content.Offices, h.Id)); Assert.Equal(Docket.Will, line.Kind); Assert.Equal(s.Id, line.Id); Assert.Contains("undutiful", line.Title); Assert.Equal(heir.Name, line.Pleader);
        Assert.Equal("at the end of next year", line.Heard);
        Assert.Equal((true, "upright, and will go by the record, which shows no cause"), DisownSystem.Verdict(w, s, w.Char("judge")!));
        DisownSystem.Tick(w); Assert.Equal("", s.Outcome);   // not heard the year it is brought
        int purse = heir.Purse, legitimacy = h.Legitimacy, regard = Regard(w, child, heir);
        NextYear(w);
        Assert.Equal(DisownSystem.Undutiful, s.Outcome); Assert.Equal(purse - 10, heir.Purse); Assert.Equal(10, child.Purse);
        Assert.Equal(child.Id, w.Heirlooms.First(i => i.Id == "library").HolderId); Assert.Equal(heir.Id, w.Heirlooms.First(i => i.Id == "seal").HolderId);
        Assert.False(DisownSystem.IsStruck(child)); Assert.Equal("found_undutiful", w.Disownings[0].Ended); Assert.Equal("amass_a_fortune", child.Ambition);   // set aside
        Assert.Equal(legitimacy - DisownSystem.UndutifulLegitimacy, h.Legitimacy); Assert.Equal(regard + DisownSystem.WonRegard, Regard(w, child, heir));
        Assert.True(w.HasFlag(DisownSystem.UndutifulFlag)); Assert.Equal(1, w.Counter(DisownSystem.SuitsWonKey));
        Assert.Empty(Docket.Of(w, Content.Offices, h.Id)); Assert.Equal(s.Id, Assert.Single(DisownSystem.DecidedOn(w, h.Id)).Id);
        w.Turn += DisownSystem.KeptYears + 1; DisownSystem.Tick(w); Assert.Empty(w.WillSuits);   // kept a while for the screen, then gone
    }

    [Fact]
    public void An_exile_brings_no_suit_of_the_undutiful_will_and_is_sent_to_answer_none()
    {
        // struck out with no cause, and abroad when the head dies: an exile brings no suit
        var (w, h, head, eldest, _, _, ctx) = Small(); head.Purse = 40;
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); eldest.Flags.Add(ChargeSystem.ExiledChar);
        DynastySystem.Die(w, head.Id, "of age");
        Assert.Empty(w.WillSuits); Assert.Contains(w.History, e => e.Text.Contains(eldest.Name) && e.Text.Contains("in exile"));
        // brought at home, and the one who brought it goes abroad before it is heard: it lapses, and pays nobody
        var (w2, h2, heir2, child2, s2) = Will(); child2.Flags.Add(ChargeSystem.ExiledChar);
        int purse = heir2.Purse; NextYear(w2);
        Assert.Equal(DisownSystem.Lapsed, s2.Outcome); Assert.Contains("exile", s2.How); Assert.Equal(purse, heir2.Purse); Assert.Equal(0, child2.Purse); Assert.True(DisownSystem.IsStruck(child2));
        // nobody abroad answers for the house: not one sent, nor the advocate, nor the head
        var (w3, h3, heir3, child3, s3) = Will(""); var ctx3 = new CommandContext(w3, TestContent.Rng()); w3.PoolsFor(heir3.Id).Influence = 5;
        var third = w3.Char("third")!; third.Flags.Add(ChargeSystem.ExiledChar);
        Assert.StartsWith(third.Name + " is in exile", DisownSystem.PleadRefusal(w3, heir3, s3, third));
        Assert.StartsWith(third.Name + " is in exile", new WillSuitCommand(heir3.Id, WillSuitCommand.Plead, s3.Id, third.Id).Refusal(ctx3));
        third.Flags.Remove(ChargeSystem.ExiledChar); var plead = new WillSuitCommand(heir3.Id, WillSuitCommand.Plead, s3.Id, third.Id); Assert.Null(plead.Refusal(ctx3)); plead.Execute(ctx3);
        third.Flags.Add(ChargeSystem.ExiledChar); Assert.Equal(heir3.Id, DisownSystem.AnswersFor(w3, s3)?.Id);                         // one sent who then goes abroad is not heard
        var cousin = Add(w3, h3, "cousin", "Gaius Varro", 40); heir3.Flags.Add(ChargeSystem.ExiledChar);
        Assert.Equal(cousin.Id, DisownSystem.AnswersFor(w3, s3)?.Id);                                                                 // a head abroad is not heard either: one of the house at home is
    }

    [Fact]
    public void A_praetor_bought_by_the_house_or_its_friend_lets_the_will_stand_and_the_rest_go_by_who_pleads()
    {
        var (w, h, heir, child, s) = Will("Ruthless"); var judge = w.Char("judge")!;
        Assert.False(DisownSystem.Verdict(w, s, judge).undutiful);   // for sale, and the house has more than the child
        child.Purse = 500; Assert.True(DisownSystem.Verdict(w, s, judge).undutiful); child.Purse = 0;
        judge.NatureTraits.Clear();
        w.WorldFlags.Add($"bought:{judge.Id}:{h.Id}"); Assert.Equal((false, "bought by the house, and will find for it"), DisownSystem.Verdict(w, s, judge)); w.WorldFlags.Remove($"bought:{judge.Id}:{h.Id}");
        w.Relationship(judge.Id, heir.Id).Disposition = 40; Assert.Equal((false, "a friend of the house, and will find for it"), DisownSystem.Verdict(w, s, judge)); w.Relationship(judge.Id, heir.Id).Disposition = 0;
        Assert.StartsWith("neither upright", DisownSystem.Verdict(w, s, judge).why);
        child.Skills["law"] = 0; child.Skills["oratory"] = 0;
        Assert.Equal(DisownSystem.PleadBase - 4 * DisownSystem.PleadAgainst, DisownSystem.Chance(w, s, 4)); Assert.Equal(95, DisownSystem.Chance(w, s, -20)); Assert.Equal(5, DisownSystem.Chance(w, s, 40));
        // a will that stands
        w.Relationship(judge.Id, heir.Id).Disposition = 40; int regard = Regard(w, child, heir), purse = heir.Purse;
        NextYear(w);
        Assert.Equal(DisownSystem.Upheld, s.Outcome); Assert.Equal(purse, heir.Purse); Assert.True(DisownSystem.IsStruck(child)); Assert.Equal(regard - DisownSystem.LostRegard, Regard(w, child, heir));
        Assert.True(w.HasFlag(DisownSystem.UpheldFlag)); Assert.Contains("let the will stand", s.How);
    }

    [Fact]
    public void The_suit_can_be_settled_out_of_court_or_answered_by_someone_sent()
    {
        var (w, h, heir, child, s) = Will(""); var ctx = new CommandContext(w, TestContent.Rng()); w.PoolsFor(heir.Id).Influence = 5;
        var third = w.Char("third")!; third.Skills["law"] = 4; third.Skills["oratory"] = 3;
        // answering it
        Assert.Equal($"{child.Name} is the one who brings it", new WillSuitCommand(heir.Id, WillSuitCommand.Plead, s.Id, child.Id).Refusal(ctx));
        Assert.Equal("there is no one of age in the house to send", new WillSuitCommand(heir.Id, WillSuitCommand.Plead, s.Id, "grandchild").Refusal(ctx));
        Assert.Equal("only the head of a house sends its pleader", new WillSuitCommand(third.Id, WillSuitCommand.Plead, s.Id, third.Id).Refusal(ctx));
        Assert.Equal("no such suit is waiting", new WillSuitCommand(heir.Id, WillSuitCommand.Plead, "none", third.Id).Refusal(ctx));
        Assert.Contains("in a hundred that the will is found undutiful", DisownSystem.PleadSays(w, s, third));
        var plead = new WillSuitCommand(heir.Id, WillSuitCommand.Plead, s.Id, third.Id); Assert.Null(plead.Refusal(ctx)); plead.Execute(ctx);
        Assert.Equal("send third to answer eldest's suit over the will", plead.Describe());   // what the undo button says, by names it can read (GameClient.Plain)
        Assert.Equal(third.Id, s.PleaderId); Assert.Equal(4, w.PoolsFor(heir.Id).Influence); Assert.Equal(third.Id, DisownSystem.AnswersFor(w, s)!.Id); Assert.Equal(7, DisownSystem.DefenceOf(w, s));
        Assert.Equal($"{third.Name} is already to answer it", new WillSuitCommand(heir.Id, WillSuitCommand.Plead, s.Id, third.Id).Refusal(ctx));
        Assert.Equal(third.Name, Assert.Single(Docket.Of(w, Content.Offices, h.Id)).Pleader);
        w.PoolsFor(heir.Id).Influence = 0; Assert.NotNull(new WillSuitCommand(heir.Id, WillSuitCommand.Plead, s.Id, heir.Id).Refusal(ctx));
        // coming to terms
        heir.Purse = 3; h.Treasury.Credits = 4;
        Assert.Equal("terms are the 1,000 credits the suit asks, and your purse and the treasury hold 700 credits", new WillSuitCommand(heir.Id, WillSuitCommand.Settle, s.Id).Refusal(ctx));
        h.Treasury.Credits = 20; int regard = Regard(w, child, heir);
        var settle = new WillSuitCommand(heir.Id, WillSuitCommand.Settle, s.Id); Assert.Null(settle.Refusal(ctx)); settle.Execute(ctx);
        Assert.Equal("come to terms with eldest over the will", settle.Describe());
        Assert.Equal(DisownSystem.Settled, s.Outcome); Assert.Equal(0, heir.Purse); Assert.Equal(13, h.Treasury.Credits); Assert.Equal(10, child.Purse);
        Assert.Equal(child.Id, w.Heirlooms.First(i => i.Id == "library").HolderId); Assert.True(DisownSystem.IsStruck(child));   // the striking stands
        Assert.Equal(regard + DisownSystem.SettledRegard, Regard(w, child, heir));
        Assert.Equal("no such suit is waiting", new WillSuitCommand(heir.Id, WillSuitCommand.Settle, s.Id).Refusal(ctx));
        NextYear(w); Assert.Equal(DisownSystem.Settled, s.Outcome);   // it is not heard as well
    }

    [Fact]
    public void A_child_struck_out_with_cause_or_a_loyal_and_fond_one_does_not_sue_and_one_with_no_praetor_to_hear_it_cannot()
    {
        var (w, _, head, eldest, second, _, ctx) = Small(); eldest.Flags.Add(FeudSystem.RefusedFieldChar);
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); DynastySystem.Die(w, head.Id); Assert.Empty(w.WillSuits);
        var (w2, _, head2, eldest2, second2, _, ctx2) = Small(); eldest2.NatureTraits.Add("Loyal"); w2.Relationship(eldest2.Id, second2.Id).Disposition = 60;   // 40 once passed over for them
        Do(ctx2, head2.Id, DisownCommand.Strike, eldest2.Id); DynastySystem.Die(w2, head2.Id); Assert.Empty(w2.WillSuits);
        var (w3, _, head3, eldest3, _, _, ctx3) = Small(); w3.Magistrates.Clear();
        Do(ctx3, head3.Id, DisownCommand.Strike, eldest3.Id); DynastySystem.Die(w3, head3.Id); Assert.Empty(w3.WillSuits);
        Assert.Contains(w3.History, x => x.Text.Contains("no praetor of another house sits to hear it"));
        // a head who lays the house down in life leaves no will to sue over
        var (w4, _, head4, eldest4, second4, _, ctx4) = Small();
        Do(ctx4, head4.Id, DisownCommand.Strike, eldest4.Id); DynastySystem.HandOver(w4, second4); Assert.Empty(w4.WillSuits);
        // a suit whose child dies before it is heard lapses
        var (w5, h5, _, child5, s5) = Will(); child5.Alive = false; NextYear(w5); Assert.Equal(DisownSystem.Lapsed, s5.Outcome);
        // and one whose praetor has gone, with no other of neither house, lapses too
        var (w6, _, _, _, s6) = Will(); w6.Magistrates.Clear(); NextYear(w6); Assert.Equal(DisownSystem.Lapsed, s6.Outcome); Assert.Contains("no praetor", s6.How);
    }

    [Fact]
    public void Other_houses_strike_out_or_cast_out_a_relative_for_plain_causes_once_and_by_the_same_rule_every_time()
    {
        World Build()
        {
            var (w, _, _, _, _, _, _) = Small();
            for (int i = 0; i < 8; i++)
            {
                var house = new House { Id = "n" + i, Name = "House N" + i, Legitimacy = 30 }; w.Houses[house.Id] = house;
                var hd = Add(w, house, "nhead" + i, "Head N" + i, 60, "male", null, i % 2 == 0 ? "Proud" : "Diligent"); house.HeadId = hd.Id;
                var kin = Add(w, house, "nkin" + i, "Kin N" + i, 30, "male", hd); Add(w, house, "nother" + i, "Other N" + i, 28, "female", hd);
                w.WorldCounters[LadderSystem.BarredKey(kin.Id)] = w.Turn + LadderSystem.BarYears;   // put out of office this year
            }
            return w;
        }
        var w = Build(); DisownSystem.Tick(w);
        var acts = w.Disownings.ToList(); Assert.NotEmpty(acts); Assert.True(acts.Count < 8);   // sparingly: some let it lie
        foreach (var d in acts)
        {
            var head = w.Char(d.HeadId)!; var kin = w.Char(d.PersonId)!; Assert.StartsWith("nkin", kin.Id);
            Assert.Equal(head.NatureTraits.Contains("Proud") ? DisownSystem.CastOut : DisownSystem.Struck, d.Kind);
            Assert.Equal("was put out of office for what he did in it, in year 10", d.Cause); Assert.Equal(0, d.Legitimacy);
            if (d.Kind == DisownSystem.Struck) { Assert.True(DisownSystem.IsStruck(kin)); Assert.Equal("seize_the_throne", kin.Ambition); }
            else Assert.NotEqual(d.HouseId, kin.HouseId);
        }
        Assert.Contains(acts, d => d.Kind == DisownSystem.CastOut); Assert.Contains(acts, d => d.Kind == DisownSystem.Struck);
        Assert.Equal(acts.Count, w.Counter(DisownSystem.StruckByOthersKey) + w.Counter(DisownSystem.CastByOthersKey));
        // once: the next years do nothing more for the same cause, and those let lie stay let lie
        for (int y = 0; y < 4; y++) NextYear(w); Assert.Equal(acts.Count, w.Disownings.Count);
        // the same world gives the same acts
        var again = Build(); DisownSystem.Tick(again);
        Assert.Equal(acts.Select(d => d.Id + d.Kind), again.Disownings.Select(d => d.Id + d.Kind));
        // one struck from the line leads only when nobody else is left (docs/HOUSEHOLD.md, "Who leads another house")
        var struck = acts.First(d => d.Kind == DisownSystem.Struck); var their = w.House(struck.HouseId)!;
        w.Char(struck.HeadId)!.Alive = false; Assert.NotEqual(struck.PersonId, HeadSystem.Eldest(w, their)!.Id);
        foreach (var c in w.Characters.Values.Where(c => c.HouseId == their.Id && c.Id != struck.PersonId)) c.Alive = false;
        Assert.Equal(struck.PersonId, HeadSystem.Eldest(w, their)!.Id);
        // a head of another house does not cast one of theirs into the player's house unless it is to a husband or wife there
        var (w2, h2, _, _, _, _, _) = Small(); var nh = new House { Id = "n", Name = "House N", Legitimacy = 30 }; w2.Houses[nh.Id] = nh;
        var hd2 = Add(w2, nh, "nhead", "Head N", 60, "male", null, "Proud"); var kin2 = Add(w2, nh, "nkin", "Kin N", 30, "male"); kin2.MotherId = "second";
        Assert.Equal((null, DisownSystem.Alone), DisownSystem.WhereTo(w2, nh, kin2));
        Wed(w2, kin2, w2.Char("third")!); Assert.Equal(h2.Id, DisownSystem.WhereTo(w2, nh, kin2).to?.Id);
    }

    [Fact]
    public void A_cause_that_passes_with_the_year_is_written_down_where_it_lasts()
    {
        var (w, _, _, eldest, second, third, _) = Small();
        eldest.Flags.Add(CourtshipSystem.ElopedChar); second.Flags.Add(FeudSystem.RefusedFieldChar); third.Flags.Add(FamilySystem.DefectedFlag);
        DisownSystem.Tick(w);
        Assert.Equal(10, w.Counter(DisownSystem.WedKey(eldest.Id))); Assert.Equal(10, w.Counter(DisownSystem.ShamedKey(second.Id))); Assert.Equal(10, w.Counter(DisownSystem.DefectedKey(third.Id)));
        eldest.Flags.Remove(CourtshipSystem.ElopedChar); w.Turn = 14; DisownSystem.Tick(w);
        Assert.Equal("married without the head's leave in year 10", DisownSystem.Cause(w, eldest)); Assert.Equal(10, w.Counter(DisownSystem.WedKey(eldest.Id)));
        Assert.Null(DisownSystem.PlainCause(w, second));   // stale for another house's head to act on
    }

    [Fact]
    public void What_is_struck_out_cast_out_and_sued_over_survives_a_save()
    {
        var (w, h, heir, child, s) = Will(); var ctx = new CommandContext(w, TestContent.Rng());
        Do(ctx, heir.Id, DisownCommand.CastOut, "third");
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(w.Disownings.Count, back.Disownings.Count); Assert.Equal(w.Disownings.Select(d => (d.Id, d.Kind, d.Cause, d.Legitimacy, d.KinRegard, d.WentTo, d.WentHow, d.UndoneTurn, d.WasAmbition)), back.Disownings.Select(d => (d.Id, d.Kind, d.Cause, d.Legitimacy, d.KinRegard, d.WentTo, d.WentHow, d.UndoneTurn, d.WasAmbition)));
        var bs = Assert.Single(back.WillSuits); Assert.Equal((s.Id, s.PlaintiffId, s.Share, s.JudgeId, s.DeceasedName), (bs.Id, bs.PlaintiffId, bs.Share, bs.JudgeId, bs.DeceasedName)); Assert.Equal(s.Items, bs.Items);
        Assert.True(DisownSystem.IsStruck(back.Char(child.Id)!)); Assert.Contains(DisownSystem.CastOutChar, back.Char("third")!.Flags);
    }

    /* The review of 2026-11-26. */

    [Fact]
    public void One_struck_out_who_asks_to_be_named_heir_cannot_be_granted_it()
    {
        var (w, h, head, eldest, _, _, ctx) = Small(); var amb = new AmbitionSystem(Content.Businesses, Content.Holdings, Content.Titles, Content.Careers);
        eldest.Skills["law"] = 10;   // fitter than the one who stands before them now
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); Assert.Equal("seize_the_throne", eldest.Ambition);
        for (int y = 0; y < 2; y++) { w.Turn++; amb.Tick(w, new CommandExecutor(), ctx); }
        Assert.Equal(AmbitionSystem.Heir, eldest.Pursuit!.Request);   // they ask, as the doc says
        Assert.Equal($"{eldest.Name} is struck from the line: restore him to it first", new AmbitionCommand(head.Id, AmbitionCommand.Grant, eldest.Id, amb).Refusal(ctx));
        Assert.Null(new AmbitionCommand(head.Id, AmbitionCommand.Refuse, eldest.Id, amb).Refusal(ctx));   // the head may still say no
        Assert.Equal("", h.NamedHeirId);
    }

    [Fact]
    public void A_child_the_will_or_the_houses_custom_remembers_does_not_sue_that_it_was_undutiful()
    {
        (World w, Character head, Character eldest, CommandContext ctx) Start(bool castOut = false)
        {
            var (w, _, head, eldest, _, _, ctx) = Small(); head.Purse = 40; head.Will = new Will();
            w.Heirlooms.Add(new Heirloom { Id = "library", Name = "the Varro library", Kind = "library", HolderId = head.Id, OfHouseId = "h", Value = 30 });
            Do(ctx, head.Id, castOut ? DisownCommand.CastOut : DisownCommand.Strike, eldest.Id); return (w, head, eldest, ctx);
        }
        // the larger share
        var (w, head, eldest, _) = Start(); head.Will!.LegateeId = eldest.Id; head.Will.SharePct = 100;
        DynastySystem.Die(w, head.Id, "of age"); Assert.Equal(40, eldest.Purse); Assert.Empty(w.WillSuits);
        // a smaller legacy, to one cast out
        (w, head, eldest, _) = Start(castOut: true); head.Will!.Also[eldest.Id] = 10;
        DynastySystem.Die(w, head.Id, "of age"); Assert.Equal(4, eldest.Purse); Assert.Empty(w.WillSuits);
        // an heirloom left to them
        (w, head, eldest, _) = Start(); head.Will!.Items["library"] = eldest.Id;
        DynastySystem.Die(w, head.Id, "of age"); Assert.Equal(eldest.Id, w.Heirlooms[0].HolderId); Assert.Empty(w.WillSuits);
        // a portion of the treasury by the custom of the house, while they are still of it
        (w, head, eldest, _) = Start(); var h = w.House("h")!; h.Inheritance = WealthSystem.Portions; h.Treasury.Credits = 40;
        DynastySystem.Die(w, head.Id, "of age"); Assert.True(eldest.Purse > 0); Assert.Empty(w.WillSuits);
        // but a legacy out of a purse that holds nothing, or a thing the head no longer has, leaves them nothing, and they sue
        (w, head, eldest, _) = Start(); head.Purse = 0; head.Will!.Also[eldest.Id] = 25; head.Will.Items["sword"] = eldest.Id;
        DynastySystem.Die(w, head.Id, "of age"); Assert.Equal(eldest.Id, Assert.Single(w.WillSuits).PlaintiffId);
        // the screen says so before it is done
        var (w2, _, _, _, second2, _, _) = Small();
        Assert.Contains("may sue that your will was undutiful, unless it leaves her something", DisownSystem.StrikeSays(w2, second2));
        w2.House("h")!.Inheritance = WealthSystem.Portions;
        Assert.Contains("By the custom of the house she still takes a portion of the treasury at your death", DisownSystem.StrikeSays(w2, second2));
        Assert.Contains("may sue that your will was undutiful", DisownSystem.CastOutSays(w2, second2));   // one cast out takes no portion
    }

    [Fact]
    public void One_cast_out_who_wins_the_suit_is_still_out_and_may_still_be_taken_back()
    {
        var (w, h, head, eldest, second, _, ctx) = Small(); head.Purse = 40;
        Do(ctx, head.Id, DisownCommand.CastOut, eldest.Id); var founded = eldest.HouseId;   // alone: House Corvin
        DynastySystem.Die(w, head.Id, "of age"); var s = Assert.Single(w.WillSuits);
        Assert.Equal($"If the praetor finds the will undutiful, {eldest.Name} takes what the suit asks. The casting out stands: he may still be taken back, at the price it cost.", DisownSystem.WinSays(w, s));
        Assert.EndsWith("The casting out stands.", DisownSystem.TermsSays(w, s));
        NextYear(w);
        Assert.Equal(DisownSystem.Undutiful, s.Outcome); Assert.Equal(10, eldest.Purse); Assert.Equal(founded, eldest.HouseId);
        var d = Assert.Single(w.Disownings); Assert.True(d.Stands); Assert.Contains(DisownSystem.CastOutChar, eldest.Flags); Assert.Equal("outshine_all_rivals", eldest.Ambition);
        Assert.Equal(eldest.Id, Assert.Single(DisownSystem.Of(w, h.Id, DisownSystem.CastOut)).PersonId);   // on the Dynasty window still
        Assert.Contains(w.News, n => n.Text.Contains("may still be taken back"));
        var ctx2 = new CommandContext(w, TestContent.Rng());
        Do(ctx2, second.Id, DisownCommand.TakeBack, eldest.Id);
        Assert.Equal(h.Id, eldest.HouseId); Assert.Contains(eldest.Id, DynastySystem.Line(w, second).Select(c => c.Id));
        // and for one struck out, the docket says they stand in the line again
        var (w4, _, _, child, s4) = Will();
        Assert.Equal($"If the praetor finds the will undutiful, {child.Name} takes what the suit asks and stands in the line again.", DisownSystem.WinSays(w4, s4));
        Assert.EndsWith("The striking stands.", DisownSystem.TermsSays(w4, s4));
    }

    [Fact]
    public void One_cast_out_by_another_house_to_a_husband_or_wife_in_the_players_cannot_be_sent_back_to_it()
    {
        var (w, h, head, _, _, third, ctx) = Small(); var nh = new House { Id = "n", Name = "House N", Legitimacy = 30 }; w.Houses[nh.Id] = nh;
        var nhead = Add(w, nh, "nhead", "Head N", 60, "male", null, "Proud"); nh.HeadId = nhead.Id; Add(w, nh, "nother", "Other N", 28, "female", nhead);
        var kin = Add(w, nh, "nkin", "Kin N", 30, "female", nhead); Wed(w, kin, third);
        w.WorldCounters[LadderSystem.BarredKey(kin.Id)] = w.Turn + LadderSystem.BarYears;
        Assert.Null(DisownSystem.CastOutRefusal(w, nhead, kin)); DisownSystem.CastOutOf(w, nhead, kin);
        Assert.Equal(h.Id, kin.HouseId); Assert.Equal(nh.Id, kin.BornHouseId); Assert.True(HouseholdSystem.IsFound(kin));
        Assert.Null(HouseholdSystem.HomeOf(w, kin));
        Assert.Equal("the house they were born to cast them out: they have nowhere else", new HouseholdCommand(head.Id, HouseholdCommand.Release, kin.Id).Refusal(ctx));
        HouseholdSystem.Release(w, head, kin); Assert.Equal(h.Id, kin.HouseId);   // nor does the rule itself send them
        // nor do they go back of themselves when their keep goes unpaid
        h.Treasury.Credits = 0;
        var household = new HouseholdSystem(Content.Holdings, Content.Businesses, Content.Titles, Content.Trade);
        for (int y = 0; y < HouseholdSystem.LeavesAfter + 1; y++) { w.Turn++; household.Tick(w, new CommandExecutor(), ctx); DisownSystem.Tick(w); }
        Assert.Equal(h.Id, kin.HouseId); Assert.True(Assert.Single(w.Disownings).Stands); Assert.Contains(DisownSystem.CastOutChar, kin.Flags);
        // one taken in whose house did not cast them out still goes home
        var ward = Add(w, h, "ward", "Aulus Oriel", 20); ward.BornHouseId = "o"; Assert.Equal("o", HouseholdSystem.HomeOf(w, ward)?.Id);
        Assert.Null(new HouseholdCommand(head.Id, HouseholdCommand.Release, ward.Id).Refusal(ctx));
    }

    [Fact]
    public void A_decided_suit_is_told_in_plain_past_tense_and_the_screen_says_who_may_sue()
    {
        var (w, _, _, child, s) = Will(""); child.Skills["law"] = 0; child.Skills["oratory"] = 0;
        NextYear(w);
        Assert.StartsWith("Quintus Bench, praetor, went by who pleaded better and ", s.How);
        Assert.DoesNotContain(":", s.How[..s.How.IndexOf(" and ", StringComparison.Ordinal)]); Assert.DoesNotContain(" it ", s.How); Assert.DoesNotContain("will go", s.How);
        (w, _, _, child, s) = Will();
        NextYear(w); Assert.Equal($"Quintus Bench, praetor, went by the record, which showed no cause, and found the will undutiful: 1,000 credits and the Varro library to {child.Name}", s.How);
        (w, var h, _, _, s) = Will(""); w.WorldFlags.Add($"bought:judge:{h.Id}");
        NextYear(w); Assert.StartsWith("Quintus Bench, praetor, who had been bought by the house, let the will stand", s.How);
        (w, _, var heir, _, s) = Will(""); w.Relationship("judge", heir.Id).Disposition = 40;
        NextYear(w); Assert.StartsWith("Quintus Bench, praetor, a friend of the house, let the will stand", s.How);
        (w, _, _, _, s) = Will("Ruthless");
        NextYear(w); Assert.StartsWith("Quintus Bench, praetor, known to be for sale, went with the side that had more to give and let the will stand", s.How);
        (w, _, _, _, s) = Will();
        Assert.Equal("law and oratory 0: the praetor is upright and will go by the record, and no pleading will change the verdict", DisownSystem.PleadSays(w, s, w.Char("third")!));
        // the tooltip promises a suit only to a child of the head
        var (w2, h2, _, eldest2, second2, _, _) = Small(); var nephew = Add(w2, h2, "nephew", "Gaius Varro", 20, "male", eldest2);
        Assert.Contains("He is not your child, so he cannot sue over your will.", DisownSystem.StrikeSays(w2, nephew));
        Assert.Contains("He is not your child, so he cannot sue over your will.", DisownSystem.CastOutSays(w2, nephew));
        Assert.DoesNotContain("may sue", DisownSystem.StrikeSays(w2, nephew));
        Assert.Contains("may sue that your will was undutiful", DisownSystem.StrikeSays(w2, second2));
    }

    // ---------------- where the three ideas meet (the review after the merge) ----------------

    /// <summary>A fleet of House Oriel, at war with House Third, commanded by an officer of another house lent to it.</summary>
    private static Fleet LentToOriel(World w, Character who, string fleetId)
    {
        if (w.House("t") is not { } t) { t = new House { Id = "t", Name = "House Third", Legitimacy = 40 }; w.Houses[t.Id] = t; Add(w, t, "third_head", "Gnaeus Third", 55); }
        if (!w.AtWar("o", "t")) w.Wars.Add(new War { HouseA = "o", HouseB = "t", Since = w.Turn, ClosedThrough = w.Turn });
        var f = new Fleet { Id = fleetId, Name = "The " + fleetId, OwnerId = "o", SystemId = "x", Strength = 3 }; w.Fleets[f.Id] = f;
        ServiceSystem.Begin(w, f, who, w.Char("oriel")!, ServiceSystem.Lent, ServiceSystem.ByWar, "t", "head");
        return f;
    }

    [Fact]
    public void One_cast_out_lays_a_command_by_service_down_at_once_and_one_taken_back_leaves_the_commands_of_the_house_they_leave()
    {
        var (w, h, head, eldest, _, third, ctx) = Small();
        // cast out to a wife of the house the fleet is at war with: the command ends that day, before any battle
        var of1 = LentToOriel(w, eldest, "of1"); var wife = Add(w, w.Houses["t"], "wife", "Aemilia Third", 32, "female"); Wed(w, eldest, wife);
        Assert.Contains("His command of The of1 of House Oriel by service ends.", DisownSystem.CastOutSays(w, eldest));
        Do(ctx, head.Id, DisownCommand.CastOut, eldest.Id);
        Assert.Equal("t", eldest.HouseId); Assert.True(w.AtWar(eldest.HouseId, of1.OwnerId));
        Assert.Null(ServiceSystem.Held(w, eldest)); Assert.Equal("", of1.AdmiralId); Assert.Equal("t", ServiceSystem.Serves(w, eldest));
        Assert.Equal("Corvin Varro was cast out of House Varro", w.PastService.Single(p => p.CommanderId == eldest.Id).How);
        Assert.Contains(w.News, n => n.Text == "Corvin Varro no longer commands The of1 of House Oriel by service: Corvin Varro was cast out of House Varro.");
        // cast out to a wife of the house whose fleet it is: they keep it, by right and not by service; taken back, they leave it
        var of2 = LentToOriel(w, third, "of2"); Wed(w, third, w.Char("oriel")!);
        Assert.Contains("He keeps the command of The of2, of House Oriel, by right and not by service.", DisownSystem.CastOutSays(w, third));
        Do(ctx, head.Id, DisownCommand.CastOut, third.Id);
        Assert.Equal("o", third.HouseId); Assert.Null(ServiceSystem.Held(w, third)); Assert.Equal(third.Id, of2.AdmiralId);
        Assert.Equal("Tiber Varro was cast out of House Varro", w.PastService.Single(p => p.CommanderId == third.Id).How);
        w.Turn++; ServiceSystem.Tick(w, Content.Offices); Assert.Equal(third.Id, of2.AdmiralId);
        Assert.Null(Try(ctx, head.Id, DisownCommand.TakeBack, third.Id)); Do(ctx, head.Id, DisownCommand.TakeBack, third.Id);
        Assert.Equal(h.Id, third.HouseId); Assert.Equal("", of2.AdmiralId); Assert.Null(ServiceSystem.Held(w, third)); Assert.Equal(h.Id, ServiceSystem.Serves(w, third));
        // and one taken back who still holds a command by service of a third house lays it down
        var (w2, h2, head2, eldest2, _, _, ctx2) = Small(); Do(ctx2, head2.Id, DisownCommand.CastOut, eldest2.Id); var founded = eldest2.HouseId;
        var of3 = LentToOriel(w2, eldest2, "of3"); Assert.Equal(founded, ServiceSystem.Held(w2, eldest2)!.CommanderHouseId);
        Do(ctx2, head2.Id, DisownCommand.TakeBack, eldest2.Id);
        Assert.Null(ServiceSystem.Held(w2, eldest2)); Assert.Equal("", of3.AdmiralId);
        Assert.Equal("Corvin Varro was taken back into House Varro", w2.PastService.Single().How);
    }

    [Fact]
    public void The_abdication_hands_the_seat_to_nobody_struck_from_the_line_or_cast_out()
    {
        var def = Content.Event("the_abdication")!; var abdicate = def.Choice("abdicate_to_heir")!;
        (World w, Character head, Character eldest, Character third, CommandContext ctx) Ready()
        {
            var (w, _, head, eldest, second, third, ctx) = Small(); w.WorldCounters["title_rank"] = 3; head.CareerRank = 3; head.NatureTraits.Add("Just");
            foreach (var c in new[] { eldest, second, third }) w.Relationship(head.Id, c.Id).Bond = BondType.Blood;
            eldest.CareerRank = 0; second.CareerRank = 4; third.CareerRank = 0;   // the second stands above the head, and cannot be the one
            return (w, head, eldest, third, ctx);
        }
        string? Bound(World w, ulong seed) => Binder.TryBind(def, w, TestContent.Rng(seed)) is { } b && b.TryGet("heir", out var id) ? id : null;
        void Abdicate(World w, string heirId) { var ctx = new EvalContext(w, new Binding(w.ProtagonistId).With("heir", heirId), TestContent.Rng(), Content); foreach (var e in abdicate.Effects) e.Apply(ctx); }
        // a son struck from the line, or cast out, is never the one the report names: only one who stands in the line
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (w, head, eldest, third, ctx) = Ready(); Do(ctx, head.Id, DisownCommand.Strike, third.Id); Assert.Equal(eldest.Id, Bound(w, seed));
            var (w2, head2, eldest2, third2, ctx2) = Ready(); Do(ctx2, head2.Id, DisownCommand.CastOut, third2.Id); Assert.Equal(eldest2.Id, Bound(w2, seed));
            var (w3, head3, eldest3, third3, ctx3) = Ready(); Do(ctx3, head3.Id, DisownCommand.Strike, eldest3.Id); Assert.Equal(third3.Id, Bound(w3, seed));
        }
        // with both struck out, and the rest above the head or children, nobody is: the report does not come
        var (w4, head4, eldest4, third4, ctx4) = Ready(); Do(ctx4, head4.Id, DisownCommand.Strike, eldest4.Id); Do(ctx4, head4.Id, DisownCommand.Strike, third4.Id);
        Assert.Null(Binder.TryBind(def, w4, TestContent.Rng()));
        // the effect itself hands the seat to nobody struck out while another stands in the line, and to nobody of another house
        var (w5, head5, _, third5, ctx5) = Ready(); Do(ctx5, head5.Id, DisownCommand.Strike, third5.Id); Abdicate(w5, third5.Id); Assert.Equal(head5.Id, w5.ProtagonistId);
        var (w6, head6, _, third6, ctx6) = Ready(); Do(ctx6, head6.Id, DisownCommand.CastOut, third6.Id); Abdicate(w6, third6.Id);
        Assert.Equal(head6.Id, w6.ProtagonistId); Assert.Equal("h", w6.Protagonist!.HouseId); Assert.Empty(w6.Successions);
        var (w7, _, eldest7, _, _) = Ready(); Abdicate(w7, eldest7.Id); Assert.Equal(eldest7.Id, w7.ProtagonistId); Assert.Equal("abdication", w7.Successions.Single().Cause);
    }

    [Fact]
    public void One_struck_out_who_comes_to_lead_the_house_or_leaves_it_wants_what_they_wanted_again()
    {
        var (w, _, head, eldest, second, third, ctx) = Small();
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); Assert.Equal("seize_the_throne", eldest.Ambition);
        foreach (var c in new[] { second, third, w.Char("grandchild")! }) c.Alive = false;
        DynastySystem.Die(w, head.Id); Assert.Equal(eldest.Id, w.ProtagonistId);
        w.Turn++; DisownSystem.Tick(w);
        Assert.False(DisownSystem.IsStruck(eldest)); Assert.Equal("succeeded", w.Disownings[0].Ended); Assert.Equal("amass_a_fortune", eldest.Ambition);
        var (w2, _, head2, eldest2, _, _, ctx2) = Small(); Do(ctx2, head2.Id, DisownCommand.Strike, eldest2.Id);
        eldest2.HouseId = "o"; w2.Turn++; DisownSystem.Tick(w2);
        Assert.Equal("left", w2.Disownings[0].Ended); Assert.Equal("amass_a_fortune", eldest2.Ambition);
    }

    [Fact]
    public void The_causes_kept_for_someone_who_has_died_are_let_go()
    {
        var (w, _, _, eldest, second, _, _) = Small();
        foreach (var c in new[] { eldest, second })
            foreach (var key in new[] { DisownSystem.DefiedKey(c.Id), DisownSystem.WedKey(c.Id), DisownSystem.ShamedKey(c.Id), DisownSystem.DefectedKey(c.Id) }) w.WorldCounters[key] = 5;
        eldest.Alive = false; w.Turn++; DisownSystem.Tick(w);
        Assert.DoesNotContain(w.WorldCounters.Keys, k => k.EndsWith(":" + eldest.Id));
        Assert.Equal(4, w.WorldCounters.Keys.Count(k => k.EndsWith(":" + second.Id)));
    }

    [Fact]
    public void The_heir_is_said_to_stand_first_as_the_one_not_struck_out_when_one_before_them_is()
    {
        var (w, h, head, eldest, second, third, ctx) = Small();
        Assert.Equal("by primogeniture: your eldest child", DynastySystem.HeirBy(w, head));
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); Assert.Equal(second.Id, DynastySystem.FindHeir(w, head)!.Id);
        Assert.Equal("by primogeniture: your eldest child not struck from the line", DynastySystem.HeirBy(w, head));
        h.SuccessionLaw = "seniority"; Assert.Equal("by seniority: the eldest of the house not struck from the line", DynastySystem.HeirBy(w, head));
        h.SuccessionLaw = "primogeniture";
        // one struck out who stands behind the heir changes nothing that is said
        Do(ctx, head.Id, DisownCommand.Restore, eldest.Id); Do(ctx, head.Id, DisownCommand.Strike, third.Id);
        Assert.Equal("by primogeniture: your eldest child", DynastySystem.HeirBy(w, head));
        // every child struck out: the eldest of the blood, and not "you have no child"
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id); Do(ctx, head.Id, DisownCommand.Strike, second.Id);
        Assert.Equal("grandchild", DynastySystem.FindHeir(w, head)!.Id);
        Assert.Equal("by primogeniture: your children are struck from the line, so the eldest of the blood", DynastySystem.HeirBy(w, head));
        // and one struck out who has the house only because nobody else is left is said to
        w.Char("grandchild")!.Alive = false; Assert.Equal(eldest.Id, DynastySystem.FindHeir(w, head)!.Id);
        Assert.Equal("by primogeniture: your eldest child, though struck from the line, since nobody else is left", DynastySystem.HeirBy(w, head));
    }

    [Fact]
    public void A_suit_brought_at_the_years_end_is_told_as_heard_in_the_year_the_news_is_read()
    {
        var (w, h, _, _, s) = Will();   // the head died in year 10, at the year's end
        Assert.Contains(w.News, n => n.Text.Contains("undutiful") && n.Text.Contains($"hears it at the end of year {s.Turn + 1}."));
        Assert.DoesNotContain(w.News, n => n.Text.Contains("hears it at the end of next year"));
        w.Turn++;   // the next year begins, and the player reads the news
        Assert.Equal("at the end of this year", Assert.Single(Docket.Of(w, Content.Offices, h.Id)).Heard);
        DisownSystem.Tick(w); Assert.Equal(s.Turn + 1, s.DecidedTurn);
    }

    [Fact]
    public void The_docket_and_the_news_say_how_the_praetor_will_find()
    {
        var (w, h, heir, _, s) = Will(""); var judge = w.Char("judge")!;
        Assert.Equal("neither upright nor a friend of the house, and will go by who pleads better", Assert.Single(Docket.Of(w, Content.Offices, h.Id)).JudgeIs);
        w.Relationship(judge.Id, heir.Id).Disposition = 40;
        Assert.Equal("a friend of the house, and will find for it", Assert.Single(Docket.Of(w, Content.Offices, h.Id)).JudgeIs);
        w.WorldFlags.Add($"bought:{judge.Id}:{h.Id}");
        Assert.Equal("bought by the house, and will find for it", Assert.Single(Docket.Of(w, Content.Offices, h.Id)).JudgeIs);
        var (w2, h2, _, _, _) = Will();
        Assert.Contains(w2.News, n => n.Text.Contains("Quintus Bench, praetor, who is upright, and will go by the record, which shows no cause, hears it"));
        Assert.Equal("upright, and will go by the record, which shows no cause", Assert.Single(Docket.Of(w2, Content.Offices, h2.Id)).JudgeIs);
    }

    [Fact]
    public void One_struck_out_is_shown_as_one_who_cannot_be_named_heir_and_why()
    {
        var (w, _, head, eldest, second, third, ctx) = Small();
        Do(ctx, head.Id, DisownCommand.Strike, eldest.Id);
        var choices = AmbitionSystem.HeirChoices(w, head);
        Assert.Null(choices.Single(x => x.Who.Id == second.Id).No);   // the law's heir can be named too, which settles the line (docs/QOL_PLAYTEST.md, B3)
        Assert.Equal("Corvin Varro is struck from the line: restore him to it first", choices.Single(x => x.Who.Id == eldest.Id).No);
        Assert.Null(choices.Single(x => x.Who.Id == third.Id).No);
        Assert.Equal(choices.Single(x => x.Who.Id == eldest.Id).No, new AmbitionCommand(head.Id, AmbitionCommand.NameHeir, eldest.Id, new AmbitionSystem(Content.Businesses, Content.Holdings, Content.Titles, Content.Careers)).Refusal(ctx));
    }

    [Fact]
    public void A_head_who_strikes_out_and_casts_out_whenever_they_may_plays_on_and_the_line_holds()
    {
        foreach (ulong seed in new ulong[] { 3, 4 })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed); var tc = new TurnController(w, Content);
            var ctx = new CommandContext(w, TestContent.Rng(seed)); int done = 0;
            for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
            {
                foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
                var p = w.Protagonist!; var house = w.House(p.HouseId)!; house.Legitimacy = Math.Max(house.Legitimacy, 20);
                var people = w.Characters.Values.Where(c => c.Alive && c.Id != p.Id && (c.HouseId == house.Id || DisownSystem.Standing(w, c, DisownSystem.CastOut)?.HouseId == house.Id)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
                string[] verbs = { DisownCommand.Strike, DisownCommand.CastOut, DisownCommand.Restore, DisownCommand.TakeBack };
                foreach (var who in people.Skip(y % 3).Take(2))
                    foreach (var v in verbs.Skip(y % 4).Concat(verbs.Take(y % 4)))
                    {
                        var cmd = new DisownCommand(p.Id, v, who.Id); if (cmd.Refusal(ctx) != null) continue;
                        cmd.Execute(ctx); done++; break;
                    }
                foreach (var s in DisownSystem.SuitsOn(w, house.Id).ToList()) { var settle = new WillSuitCommand(p.Id, WillSuitCommand.Settle, s.Id); if (y % 2 == 0 && settle.Refusal(ctx) == null) settle.Execute(ctx); }
                tc.EndTurn();
                // the line is the house's own, with those struck out last, and nobody struck out is of another house
                var line = DynastySystem.Line(w, w.Protagonist!);
                Assert.All(line, c => Assert.Equal(w.Protagonist!.HouseId, c.HouseId));
                Assert.True(line.SkipWhile(c => !DisownSystem.IsStruck(c)).All(DisownSystem.IsStruck), "one struck out stands before someone who is not");
                string mine = w.Protagonist!.HouseId;
                foreach (var d in w.Disownings.Where(d => d.Stands && d.Kind == DisownSystem.Struck && d.HouseId == mine)) Assert.Equal(d.HouseId, w.Char(d.PersonId)!.HouseId);
                foreach (var d in w.Disownings.Where(d => d.Stands && d.Kind == DisownSystem.CastOut && d.HouseId == mine && w.Char(d.PersonId)!.Alive))
                { var c = w.Char(d.PersonId)!; Assert.NotEqual(mine, c.HouseId); Assert.DoesNotContain(c.Id, w.House(mine)!.Members); }
            }
            Assert.True(done > 0, "the head never struck anyone out");
            var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.Equal(w.Disownings.Count, back.Disownings.Count);
        }
    }
}
