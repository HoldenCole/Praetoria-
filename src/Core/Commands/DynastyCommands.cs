using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Commands;

// Dynasty intents (GDD §14 "scatter the seed", §18 marriage, §13 Intrigue). Through the shared bus like everything.

/// <summary>Foster a child of the house away, out of reach (GDD §14 hidden kin): the child cannot be bound by events
/// — no gala, no duel, no knife — but still inherits. Returns home at sixteen. Costs 1 Agent.</summary>
public sealed class FosterCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = 1 };
    private readonly string _childId;
    public FosterCommand(string actorId, string childId) { ActorId = actorId; _childId = childId; }
    public string ActorId { get; }
    public string Describe() => $"foster {_childId} away";
    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var c = w.Char(_childId);
        return actor?.Alive == true && c?.Alive == true && c.Id != ActorId && c.HouseId == actor.HouseId
            && c.Age < DynastySystem.AgeOfMajority && !c.Flags.Contains(DynastySystem.HiddenFlag) && ctx.PoolsOf(ActorId).CanAfford(CostMap);
    }
    public void Execute(CommandContext ctx)
    {
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var c = ctx.World.Char(_childId)!;
        c.Flags.Add(DynastySystem.HiddenFlag);
        ctx.World.Log($"{c.Name} was sent to be fostered far from the capital, under another name.");
    }
}

/// <summary>Bring a fostered child home early (exposed again, but present).</summary>
public sealed class RecallCommand : ICommand
{
    private readonly string _childId;
    public RecallCommand(string actorId, string childId) { ActorId = actorId; _childId = childId; }
    public string ActorId { get; }
    public string Describe() => $"recall {_childId}";
    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var c = w.Char(_childId);
        return actor?.Alive == true && c?.Alive == true && c.HouseId == actor.HouseId && c.Flags.Contains(DynastySystem.HiddenFlag);
    }
    public void Execute(CommandContext ctx)
    {
        var c = ctx.World.Char(_childId)!;
        c.Flags.Remove(DynastySystem.HiddenFlag);
        ctx.World.Log($"{c.Name} was recalled home.");
    }
}

/// <summary>Propose a marriage (GDD §18/§13): both living, unmarried adults of opposite sex. Accepted when the target
/// is not ill-disposed and their house is not far above yours (a greater house wants more). Costs 2 Influence. A
/// match with a higher-titled house grants a claim to its rung; the lower house gains standing.
/// For the player's house a match by treaty is put to the other family as a courtship is, on its first day and on the
/// terms given (<see cref="CourtshipSystem.TreatyAnswer"/>): they agree only where they would agree to a courtship that
/// had done nothing yet, and one of the house who is married against their wish holds it against the head as in any
/// arranged match (docs/PLAYTHROUGH.md, Medium, Family, F10, F11 and P18).</summary>
public sealed class ProposeMarriageCommand : ICommand
{
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 2 };
    private readonly string _suitorId, _targetId;
    private readonly Progression.TitleCatalog? _titles; private readonly string _dowry, _childrenTo;
    /// <summary>The one of the other house asked for (round 2, E-11: the confirm says what the marriage binds).</summary>
    public string TargetId => _targetId;
    public string SuitorId => _suitorId;
    public ProposeMarriageCommand(string actorId, string suitorId, string targetId, Progression.TitleCatalog? titles = null, string dowry = CourtshipSystem.Customary, string childrenTo = "")
    { ActorId = actorId; _suitorId = suitorId; _targetId = targetId; _titles = titles; _dowry = dowry; _childrenTo = childrenTo; }
    /// <summary>Is this the player's own house proposing for one of its own to someone of another house?</summary>
    private static bool PlayersTreaty(World w, Character s, Character t) => s.HouseId == w.Protagonist?.HouseId && t.Id != w.ProtagonistId;
    public string ActorId { get; }
    public string Describe() => $"propose {_suitorId} ⚭ {_targetId}";

    public static bool IsMarried(World w, string id) => DynastySystem.Spouse(w, w.Char(id)!) != null;

    /// <summary>Char flag on someone who has asked for the protagonist's hand; *The Suit* answers it.</summary>
    public const string SuitorFlag = "suitor";

    public string? Refusal(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var s = w.Char(_suitorId); var t = w.Char(_targetId);
        if (actor?.Alive != true || s?.Alive != true || t?.Alive != true) return "no such person";
        if (s.HouseId != actor.HouseId) return "not of your house";
        if (DynastySystem.AreKin(w, s, t)) return "too close in blood";
        if (s.HouseId.Length == 0 || t.HouseId.Length == 0) return "of no house, and not to be asked for through one";   // a guest, a hired captain, the master of a hall (Deeds.Make)
        if (s.Id == t.Id || s.HouseId == t.HouseId) return "too close";
        if (s.Age < DynastySystem.AgeOfMajority || t.Age < DynastySystem.AgeOfMajority) return "too young";
        if (s.Sex == "" || t.Sex == "" || s.Sex == t.Sex) return "no heirs could come of it";
        if (IsMarried(w, s.Id) || IsMarried(w, t.Id)) return "already wed";
        if (s.HouseId == w.Protagonist?.HouseId && (CourtshipSystem.Promised(w, s.Id) || CourtshipSystem.Promised(w, t.Id))) return "already promised";
        if (w.AtWar(s.HouseId, t.HouseId)) return "not while your houses are at war";
        if (t.Flags.Contains(DynastySystem.HiddenFlag)) return $"{Pronoun.He(t)} cannot be found";
        if (t.Id == w.ProtagonistId) return s.Flags.Contains(SuitorFlag) || w.Courtships.Any(c => c.Incoming && c.SuitorId == s.Id && c.TargetId == t.Id) ? "your suit is already before them" : null;   // the player decides
        if ((w.GetRelationship(t.Id, s.Id)?.Disposition ?? 0) < -10) return $"{Pronoun.He(t)} will not have it";
        int theirs = w.House(t.HouseId)?.Legitimacy ?? 0, ours = w.House(s.HouseId)?.Legitimacy ?? 0;
        if (theirs > ours + 40) return "their house looks too far down on yours";
        if (PlayersTreaty(w, s, t) && CourtshipSystem.TreatyAnswer(w, s, t, _dowry, _childrenTo) is { ok: false } no) return no.why + ": a courtship could bring them round";
        return ctx.PoolsOf(ActorId).Short(CostMap);
    }
    public bool CanExecute(CommandContext ctx) => Refusal(ctx) == null;

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var s = w.Char(_suitorId)!; var t = w.Char(_targetId)!;
        if (t.Id == w.ProtagonistId)
        {
            // a suit for the head's own hand is a suit to answer, as one for any of the house is: a question of the year, an alert, and it lapses
            // only after two years unanswered (the persona playtest, round 1, I-13: "in the chronicle only. No report, no window")
            CourtshipSystem.Intercept(w, s, t);
            return;
        }
        // a proposal that touches the player's house or one of its suits is not settled in a season (docs/MARRIAGE.md)
        if (CourtshipSystem.Intercept(w, s, t)) return;
        if (PlayersTreaty(w, s, t))
        {
            // the same road as a courtship that is settled on its first day: the terms, the kind of marriage, and what the one married thinks of it
            var c = w.Courtships.FirstOrDefault(x => !x.Incoming && x.SuitorId == s.Id && x.TargetId == t.Id) ?? CourtshipSystem.Begin(w, s, t);
            if (!CourtshipSystem.Propose(w, c, _dowry, _childrenTo)) c.AskedTurn = w.Turn;
            return;
        }
        CourtshipSystem.Wed(w, s, t, CourtshipSystem.Arranged);
    }
}

/// <summary>Arrange a death (GDD §13 Intrigue — "engineer deaths"; §14 heir-hunting has costs). Costs 2 Agents.
/// Success odds from the assassin's intrigue against the target's house's Paranoid heads; a failure is traced:
/// the target's house learns who paid, the actor's standing bleeds, and the galaxy recoils (`seizures`). The
/// protagonist pays nature-trait friction either way. Hidden kin cannot be reached.</summary>
public sealed class AssassinateCommand : ICommand
{
    /// <summary>The one whose knife missed one of the player's house and was traced: the report that traces it names them and their
    /// house (content/events/rings.json, the_knife_traced_home; docs/PERSONA_PLAYTEST.md, A4). Only the latest such knife is marked.</summary>
    public const string KnifeChar = "sent_the_knife";
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Agents] = 2 };
    private readonly string _targetId;
    private readonly FrictionTable _friction;
    public AssassinateCommand(string actorId, string targetId, FrictionTable? friction = null) { ActorId = actorId; _targetId = targetId; _friction = friction ?? FrictionTable.Empty; }
    public string ActorId { get; }
    public string Describe() => $"arrange an accident for {_targetId}";

    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var t = w.Char(_targetId);
        return actor?.Alive == true && t?.Alive == true && t.Id != ActorId && t.HouseId != actor.HouseId
            && t.Age >= DynastySystem.AgeOfMajority   // no house, however ruthless, puts a knife to a child (GDD §14)
            && !t.Flags.Contains(DynastySystem.HiddenFlag) && ctx.PoolsOf(ActorId).CanAfford(CostMap);
    }

    public static double Odds(World w, Character actor, Character target)
    {
        double odds = 0.35 + actor.Skill("intrigue") * 0.07;
        if (actor.AptitudeTraits.Contains("Schemer")) odds += 0.10;
        foreach (var guard in w.LivingCharacters().Where(c => c.HouseId == target.HouseId && c.AptitudeTraits.Contains("Paranoid"))) odds -= 0.15;
        if (target.Id == w.ProtagonistId) odds -= 0.10;
        odds -= CourtSystem.GuardPerSkill * CourtSystem.Skill(w, target.HouseId, CourtSystem.Guard);   // the house's own guard (docs/COURT.md)
        odds -= SchemeSystem.GuardWorks / 100.0 * SchemeSystem.GuardOf(w, target.HouseId);   // its agents kept home this year (E-01)
        return Math.Clamp(odds, 0.05, 0.9);
    }
    public string TargetId => _targetId;
    /// <summary>The chance in a hundred that it is done (the persona playtest, round 2, E-02).</summary>
    public static int DoneIn100(World w, Character actor, Character target) => (int)Math.Round(Odds(w, actor, target) * 100);
    /// <summary>The chance in a hundred that it is traced to the one who gave the order, all told: a knife that misses always is; one that
    /// finds its mark is one time in <see cref="FeudSystem.TracedOneIn"/>, or always by a house with cause (<see cref="FeudSystem.Traced"/>).</summary>
    public static int TracedIn100(World w, Character actor, Character target)
    {
        double done = Odds(w, actor, target), ifDone = FeudSystem.HasCause(w, target, actor) ? 1.0 : 1.0 / FeudSystem.TracedOneIn;
        return (int)Math.Round(((1 - done) + done * ifDone) * 100);
    }
    /// <summary>"35 in 100 that it is done; 77 in 100 that it is traced to you": on the plate and in the confirm alike. A house with cause
    /// traces it to you whatever comes of it, and that is said as itself, with the cause, not as "100 in 100" (the playtest of 2026-12, D1).</summary>
    public static string OddsSays(World w, Character actor, Character target)
    {
        string done = $"{SchemeSystem.In100(DoneIn100(w, actor, target))} that it is done";
        if (TracedIn100(w, actor, target) < 100) return $"{done}; {SchemeSystem.In100(TracedIn100(w, actor, target))} that it is traced to you";
        string house = w.House(target.HouseId)?.Name ?? "their house";
        string cause = FeudSystem.Between(w, target.HouseId, actor.HouseId) ? "there is blood between the houses" : w.AtWar(target.HouseId, actor.HouseId) ? "the houses are at war" : "its head thinks ill enough of you to look to you first";
        return $"{done}, and it is traced to you whether it is done or not: {house} has cause ({cause})";
    }

    public void Execute(CommandContext ctx)
    {
        var w = ctx.World;
        ctx.PoolsOf(ActorId).Spend(CostMap);
        var actor = w.Char(ActorId)!; var t = w.Char(_targetId)!;
        bool player = actor.Id == w.ProtagonistId;
        double roll = ctx.Rng.NextDouble();
        if (roll < Odds(w, actor, t))
        {
            // a death is not always unexplained: one time in three the trail is found, and a house that already has cause needs no proof (docs/FEUD.md)
            bool traced = FeudSystem.Traced(w, t, actor);
            w.Log($"{t.Name} of {w.House(t.HouseId)?.Name} died suddenly. {(traced ? $"Nobody in {w.House(t.HouseId)?.Name} doubted whose hand it was." : "Nothing was proven.")}");
            if (traced) FeudSystem.Blood(w, t, actor.HouseId, actor.Id, "knife");
            if (actor.HouseId == w.Protagonist?.HouseId) w.WorldCounters[Presentation.Epilogue.KnivesFoundKey] = w.Counter(Presentation.Epilogue.KnivesFoundKey) + 1;
            // the head's own deed, written into the life as one, and not an enemy merely outlived (docs/PERSONA_PLAYTEST.md, D10)
            if (actor.Life != null) { actor.Life.Enemies.Remove(t.Id); actor.Life.Friends.Remove(t.Id); }
            string theirs = w.House(t.HouseId)?.Name is { } tn ? " of " + tn : "";
            LifeSystem.Note(w, actor, LifeSystem.BloodKind, traced ? $"Had {t.Name}{theirs} killed, and it was known whose hand it was." : $"Had {t.Name}{theirs} killed. Nothing was proven.");
            Knives.Note(w, actor, t, killed: true, traced);   // a moment of the year, with faces (docs/EVENTS.md, "The big moments")
            DynastySystem.Die(w, t.Id, "by a knife in the dark");
            if (player) w.WorldCounters["corruption"] = w.Counter("corruption") + 1;
            // said at once, not only at the year's end (the persona playtest, round 2, E-02: "Nothing told me in the moment")
            if (player) w.Tell(traced ? "warn" : "good", traced ? $"{t.Name} is dead. It was traced to you: {w.House(t.HouseId)?.Name ?? "the house"} holds a blood feud" : $"{t.Name} is dead. Nothing is proven", "houses", t.HouseId);
        }
        else
        {
            w.Log($"An attempt on {t.Name} failed, and the trail led to {actor.Name} of {w.House(actor.HouseId)?.Name}.");
            Knives.Note(w, actor, t, killed: false, traced: true);
            if (t.HouseId == w.Protagonist?.HouseId && actor.HouseId != t.HouseId)
            {
                w.Tell("warn", $"An attempt was made on the life of {t.Name}. It failed, and the trail leads to {actor.Name} of {w.House(actor.HouseId)?.Name}", "houses", actor.HouseId);
                foreach (var o in w.Characters.Values) o.Flags.Remove(KnifeChar);
                actor.Flags.Add(KnifeChar);
            }
            foreach (var c in w.LivingCharacters().Where(c => c.HouseId == t.HouseId))
            {
                RegardBook.Move(w, c.Id, actor.Id, -40, RegardBook.Feud);
                c.Flags.Add("feud");
            }
            w.WorldFlags.Add($"assassin:{actor.HouseId}"); if (!player) w.WorldFlags.Add("assassin_any");   // a knife from somewhere, for content to trace
            if (w.House(actor.HouseId) is { } h) LegitimacyBook.Move(w, h, -5, LegitimacyBook.Scandal, "An attempt on a life, traced to the house");
            if (player) { w.WorldCounters["seizures"] = w.Counter("seizures") + 1; w.WorldFlags.Add("plot_exposed"); w.Tell("warn", $"The attempt on {t.Name} failed, and the trail leads to you. Every one of {w.House(t.HouseId)?.Name ?? "the house"} thinks 40 worse of you, and your house loses 5 legitimacy", "houses", t.HouseId); }
            if (t.Id == w.ProtagonistId || t.HouseId == w.Protagonist?.HouseId) { w.WorldFlags.Add("knife_turned"); CourtSystem.Held(w, t); }
        }
        w.WorldCounters["assassinations_attempted"] = w.Counter("assassinations_attempted") + 1;
        if (actor.HouseId == w.Protagonist?.HouseId) w.WorldCounters[Presentation.Epilogue.KnivesKey] = w.Counter(Presentation.Epilogue.KnivesKey) + 1;   // the house's own, for the Saga's Turning (round 2, B-22)
        _friction.Apply(w, actor, "assassination");
    }
}

/// <summary>Change the house's succession law (GDD §14). Costs 2 Influence and a little legitimacy — the realm
/// dislikes a house rewriting the order of inheritance.</summary>
public sealed class SetSuccessionLawCommand : ICommand
{
    public static readonly string[] Laws = { "primogeniture", "ultimogeniture", "seniority", "merit" };
    private static readonly Dictionary<string, int> CostMap = new() { [Pool.Influence] = 2 };
    private readonly string _law;
    public SetSuccessionLawCommand(string actorId, string law) { ActorId = actorId; _law = law; }
    public string ActorId { get; }
    public string Describe() => $"succession law → {_law}";
    public bool CanExecute(CommandContext ctx)
    {
        var w = ctx.World; var actor = w.Char(ActorId); var h = actor != null ? w.House(actor.HouseId) : null;
        return actor?.Alive == true && h != null && Laws.Contains(_law) && h.SuccessionLaw != _law && ctx.PoolsOf(ActorId).CanAfford(CostMap);
    }
    public void Execute(CommandContext ctx)
    {
        var w = ctx.World; ctx.PoolsOf(ActorId).Spend(CostMap);
        var h = w.House(w.Char(ActorId)!.HouseId)!;
        h.SuccessionLaw = _law; LegitimacyBook.Move(w, h, -2, LegitimacyBook.Family, "The law of succession changed");
        w.Log($"{h.Name} adopted {_law} as its law of succession.");
    }
}
