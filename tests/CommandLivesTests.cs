using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The lives of commanders (docs/MILITARY.md).</summary>
public class CommandLivesTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static BattleWords Words => Content.ShipClasses.Words;
    private static World Lion() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5);
    private static BattleRecord At(World w, Character foe, string place, int turn, bool won, int ours = 5, int theirs = 5, int lost = 1) { var me = w.Protagonist!; return new() { Turn = turn, Place = place, AttackerId = me.HouseId, DefenderId = foe.HouseId, AttackerCommanderId = me.Id, DefenderCommanderId = foe.Id, WinnerId = won ? me.HouseId : foe.HouseId, AttackerHulls = ours, DefenderHulls = theirs, AttackerLost = lost, DefenderLost = 2 }; }
    private static Character Foe(World w) => w.Characters.Values.First(c => c.Alive && c.HouseId == "oriel" && c.Age >= 25);
    private static JoinedBattle Joined(World w, Character? foe, int ours, int theirs) => new() { Id = "battle:9:x", Turn = 9, SystemId = "sorrow", Place = "Sorrow", Attacker = new() { HouseId = w.Protagonist!.HouseId, CommanderId = w.ProtagonistId, Hulls = ours }, Defender = new() { HouseId = foe?.HouseId ?? PirateSystem.HouseId, CommanderId = foe?.Id ?? "", Hulls = theirs } };

    [Fact]
    public void ARecord_IsReadBack_AndTwoWhoHaveMet_KnowIt()
    {
        var w = Lion(); var me = w.Protagonist!; var foe = Foe(w); Assert.Equal("", CommandLives.Record(w, me)); Assert.Equal("", CommandLives.Met(w, me.Id, foe.Id));
        w.Battles.Add(At(w, foe, "Cinder Gate", 3, false)); Assert.Equal("You have led a line once, at Cinder Gate in year 2, and lost the field.", CommandLives.Record(w, me, true));
        Assert.Equal($"The two have met before: at Cinder Gate in year 2, where {Praetoria.Core.Events.TextRenderer.First(foe.Name)} held the field.", CommandLives.Met(w, me.Id, foe.Id));
        w.Battles.Add(At(w, foe, "Sorrow", 6, true)); Assert.Equal("You have led a line twice and held the field once: at Sorrow in year 5.", CommandLives.Record(w, me, true));
        Assert.Equal("The two have met twice before: last at Sorrow in year 5, where you held the field. They are even.", CommandLives.Met(w, me.Id, foe.Id));
    }

    [Fact]
    public void TheWordAcross_FitsWhoTheyAre()
    {
        var w = Lion(); w.Feuds.Clear(); w.Relationships.RemoveAll(r => r.Bond == BondType.Marriage); var foe = Foe(w); foe.NatureTraits.Clear(); foe.AptitudeTraits.Clear(); string me = w.Protagonist!.HouseId;
        string Word(int ours, int theirs, Character? c) => CommandLives.Word(w, Words, Joined(w, c, ours, theirs), me);
        Assert.Contains(Word(5, 5, foe), Words.Commanders["word.first"]); Assert.Contains(Word(6, 3, foe), Words.Commanders["word.fewer"]); Assert.Contains(Word(3, 6, foe), Words.Commanders["word.more"]); Assert.Contains(Word(5, 5, null), Words.Commanders["word.raiders"]);
        foe.NatureTraits.Add("Proud"); Assert.Contains(Word(5, 5, foe), Words.Commanders["word.bold"]);
        w.Battles.Add(At(w, foe, "Cinder Gate", 3, true)); string again = Word(5, 5, foe); Assert.Contains(again.Replace("Cinder Gate", "{place}"), Words.Commanders["word.lost_to_you"]);
        w.Battles.Add(At(w, foe, "Greywater", 5, false)); again = Word(5, 5, foe); Assert.Contains(again.Replace("Greywater", "{place}"), Words.Commanders["word.beat_you"]);
    }

    [Fact]
    public void WhatBecameOfTheOtherCommander_IsSaidWithTheResult()
    {
        var w = Lion(); var foe = Foe(w); string me = w.Protagonist!.HouseId;
        string Said(string l) => l.Replace("{c}", foe.Name).Replace("{he}", Pronoun.He(foe)).Replace("{He}", Pronoun.HeCap(foe)).Replace("{him}", Pronoun.Him(foe)).Replace("{his}", Pronoun.His(foe)).Replace("{His}", char.ToUpperInvariant(Pronoun.His(foe)[0]) + Pronoun.His(foe)[1..]);
        void Is(string pool, BattleRecord r) { string x = CommandLives.After(w, Words, r, me); Assert.DoesNotContain("{", x); Assert.Contains(x, Words.Commanders["after." + pool].Select(Said)); }
        Is("away", At(w, foe, "Sorrow", 4, true)); Is("won", At(w, foe, "Sorrow", 4, false)); Is("adrift", At(w, foe, "Sorrow", 4, true, 5, 2));
        foreach (var (how, pool) in new[] { ("wounded", "hurt"), ("killed", "killed") })
        { var hit = At(w, foe, "Sorrow", 4, true); hit.Rounds.Add(new BattleRound { N = 1, Fell = $"{foe.Name} is {how}, and the captains fight on without a commander." }); Is(pool, hit); }
    }

    [Fact]
    public void AByName_IsGivenOnce_ForTheFirstDeed()
    {
        var w = Lion(); var me = w.Protagonist!; var foe = Foe(w);
        var first = At(w, foe, "Sorrow", 4, true, 3, 5); w.Battles.Add(first); CommandLives.Earn(w, Words, first); string name = CommandLives.ByName(me);
        Assert.Contains(name, Words.Commanders["by_name.against_odds"]); Assert.True(Marks.HasSentence(CommandLives.Prefix + name)); Assert.Equal("“" + name + "”", Marks.Label(CommandLives.Prefix + name, me)); Assert.Contains("“" + name + "”", CommandLives.Says(w, me));
        var again = At(w, foe, "Sorrow", 6, true); w.Battles.Add(again); CommandLives.Earn(w, Words, again); Assert.Equal(name, CommandLives.ByName(me)); Assert.Single(me.Flags, f => f.StartsWith(CommandLives.Prefix));
        CommandLives.Led L(string place, bool won, int lost = 1) => new(place, 1, won, "", 5, 5, lost);
        Assert.Equal("", CommandLives.Deed(new[] { L("A", true), L("B", true) }).Deed); Assert.Equal("same_ground", CommandLives.Deed(new[] { L("A", true), L("A", true) }).Deed); Assert.Equal("came_back", CommandLives.Deed(new[] { L("A", false), L("B", false), L("C", true) }).Deed);
        Assert.Equal("beaten", CommandLives.Deed(new[] { L("A", false), L("B", false), L("C", false) }).Deed); Assert.Equal("dear", CommandLives.Deed(new[] { L("A", true, 3), L("B", true, 4) }).Deed);
        Assert.Equal("all_home", CommandLives.Deed(new[] { L("A", true, 0), L("B", true, 0), L("C", true, 0) }).Deed); Assert.Equal("unbeaten", CommandLives.Deed(new[] { L("A", true), L("B", true), L("C", true) }).Deed);
    }

    [Fact]
    public void TheWords_AreInTheHouseStyle_AndEveryCaseHasSome()
    {
        var d = Words.Commanders; foreach (var k in new[] { "against_odds", "came_back", "all_home", "dear", "beaten", "unbeaten" }) Assert.True(d["by_name." + k].Count >= 4, k);
        foreach (var k in new[] { "killed", "hurt", "away", "adrift", "won" }) Assert.True(d["after." + k].Count >= 6, k); Assert.True(d["side.with"].Count >= 6 && d["side.against"].Count >= 6);
        foreach (var k in new[] { "first", "bold", "careful", "fewer", "more", "lost_to_you", "beat_you", "feud", "kin", "hired", "raiders" }) Assert.True(d["word." + k].Count >= 4, k);
        foreach (var (k, l) in d) foreach (var x in l) { Assert.DoesNotContain("—", x); Assert.DoesNotContain("–", x); if (k.StartsWith("word.")) { Assert.Matches("[.?]$", x); Assert.Equal(k is "word.lost_to_you" or "word.beat_you", x.Contains("{place}")); } }
        Assert.Equal(d.Values.Sum(x => x.Count), d.Values.SelectMany(x => x).Distinct().Count());
    }
}
