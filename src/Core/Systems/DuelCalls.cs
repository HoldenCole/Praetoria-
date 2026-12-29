using Praetoria.Core.Commands;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>Where the head's own duels come from, and what they leave behind (docs/MILITARY.md, "Blade to blade"): a debt of blood met in person, a slight answered on the field, somebody who has called the
/// head out, and a bout with blunted blades in the drill hall. The kinds, and the two that are not about honour, are in DuelCalls.Kinds.cs. The fight itself is <see cref="DuelSystem"/>'s, played in a window; a meeting agreed to and never fought is settled by the odds at the year's end, as
/// every duel the head is not in has always been.</summary>
public static partial class DuelCalls
{
    /// <summary>Kept on the world: a meeting agreed to ("duel:slight:ID", "duel:calling:ID"), and somebody who waits on an answer ("calling:ID").</summary>
    public const string Agreed = "duel:", Calling = "calling:";
    public const string LastCallKey = "called_out_in", WonKey = "duels_won", BoutKey = "bout_in";
    /// <summary>How often the head may be called out, in years; how ill the caller must think of them; and what a refusal costs the house.</summary>
    public const int CallEvery = 5, FirstCall = 3, IllAt = -12, RefusedStanding = 2, WonStanding = 2, LostStanding = 1, AmendsStanding = 1, AmendsRegard = 10, LivedRegard = 12, CameRegard = 5;
    /// <summary>What a bout is worth: with whoever it was, and to the strain; and how many of them make a better hand, up to how much.</summary>
    public const int BoutRegard = 3, BoutStrain = 3, BoutsAStep = 2, BoutSteps = 3;
    public const string PractisedChar = "practised_";

    private static ulong Hash(string s) => DuelSystem.SeedOf(s);
    public static bool Fit(Character c) => c.Alive && c.Age >= DynastySystem.AgeOfMajority && c.Health >= LifeSystem.Frail;
    /// <summary>Somebody as they stand on the field: their hand, their nature, and the colour of their house.</summary>
    public static Duellist As(World w, Character c) => new()
    {
        Id = c.Id, Name = c.Name, Sex = c.Sex == "female" ? "female" : "male", Age = c.Age, Skill = FeudSystem.Prowess(c), Colour = w.House(c.HouseId)?.AccentColor is { Length: > 0 } a ? a : "#9aa4ad",
        Nature = c.NatureTraits.Any(t => t is "Cruel" or "Vengeful" or "Wrathful" or "Ruthless" or "Impulsive" or "Arrogant") ? "hot" : c.NatureTraits.Any(t => t is "Calm" or "Patient" or "Honorable" or "Just" or "Humble") ? "cold" : "",
        Breath = c.Health >= 60 ? 100 : 82, Blood = c.Health >= LifeSystem.Sound ? 100 : 85
    };

    // ---------------- somebody calls the head out ----------------
    /// <summary>Whoever waits on the head's answer, or null.</summary>
    public static Character? Caller(World w) => w.WorldFlags.Where(f => f.StartsWith(Calling, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).Select(f => w.Char(f[Calling.Length..])).FirstOrDefault(c => c is { Alive: true });
    /// <summary>Once a year: a meeting agreed to and not fought is settled by the odds; a call nobody answered is a refusal; and somebody who thinks ill enough of the head may make one.</summary>
    public static void Tick(World w)
    {
        if (w.Protagonist is not { Alive: true } me || w.InAcademy) return;
        foreach (string f in w.WorldFlags.Where(f => f.StartsWith(Agreed, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToList())
        {
            w.WorldFlags.Remove(f); if (Build(w, f[Agreed.Length..]) is not { } d) continue; while (d.Winner < 0) DuelSystem.Play(d, DuelSystem.Own(d)); if (d.Mercy) DuelSystem.Decide(d, false); Settle(w, f[Agreed.Length..], d);
        }
        if (Caller(w) is { } late) Refuse(w, late, false); w.WorldFlags.RemoveWhere(f => f.StartsWith(Calling, StringComparison.Ordinal) || f == CallIsWarFlag); Others(w);
        if (w.Protagonist is not { Alive: true } now || !Fit(now) || now.Age > 58 || w.Turn < FirstCall - 1 || w.Counter(LastCallKey) > 0 && w.Turn - w.Counter(LastCallKey) < CallEvery || w.House(now.HouseId) == null) return;
        var by = w.LivingCharacters().Where(c => c.HouseId.Length > 0 && c.HouseId != now.HouseId && !World.Outsider(c.HouseId) && !Nation.IsHouse(c.HouseId) && Fit(c) && c.Age <= 52 && FeudSystem.TakesTheField(c) && !ChargeSystem.Abroad(w, c) && !RegardDeeds.CloseKin(w, c, now)
            && !w.Feuds.Any(f => f.Open && (f.WrongedId == now.HouseId || f.OwingId == now.HouseId) && (f.WrongedId == c.HouseId || f.OwingId == c.HouseId)) && Opinion.Of(w, c.Id, now.Id) <= IllAt)
            .OrderBy(c => Opinion.Of(w, c.Id, now.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).ToList(); var ill = by; by = by.Take(4).ToList();
        if (by.Count == 0 || Hash($"{now.Id}:{w.Turn}:calls") / 7 % 100 >= 55) return;
        var caller = ill.FirstOrDefault(c => MakesItWar(w, c)); if (caller != null) { w.WorldFlags.Add(CallIsWarFlag); w.WorldCounters[WarCallKey] = w.Turn; } caller ??= by[(int)(Hash($"{now.Id}:{w.Turn}:who") / 7 % (ulong)by.Count)];
        w.WorldFlags.Add(Calling + caller.Id); w.WorldCounters[LastCallKey] = w.Turn;
    }
    private static void Refuse(World w, Character by, bool said)
    {
        if (w.Protagonist is not { } me) return; bool war = w.WorldFlags.Contains(CallIsWarFlag); w.WorldFlags.Remove(CallIsWarFlag); LegitimacyBook.Move(w, w.House(me.HouseId), -RefusedStanding, LegitimacyBook.Family, $"Called out by {by.Name}, and did not come"); RegardBook.Move(w, by.Id, me.Id, -4, RegardBook.Answered, me.Id, $"You would not meet {Pronoun.Him(by)}, in year {w.Turn}.");
        w.Log(said ? $"{by.Name} called {me.Name} out, and was told no. {Pronoun.HeCap(by)} waited in the yard until noon all the same, so as to have been seen waiting." : $"{by.Name} called {me.Name} out, and had no answer at all.");
        if (war && w.House(by.HouseId) is { } h && March(w, h, $"{by.Name} called {me.Name} out, and {(said ? "was told no" : "had no answer")}")) w.Log($"{h.Name} had said what it would do if nobody came, and did it.");
    }
    /// <summary>The best of the head's house to go in their place, or null.</summary>
    public static Character? Champion(World w) => w.Protagonist is not { } me ? null : w.LivingCharacters().Where(c => c.HouseId == me.HouseId && c.Id != me.Id && Fit(c) && FeudSystem.TakesTheField(c)).OrderByDescending(FeudSystem.Prowess).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    public static string? AnswerRefusal(World w, string how)
    {
        if (Caller(w) is null) return "nobody has called you out"; if (how == AnswerCallCommand.Champion && Champion(w) == null) return "nobody of the house would take the field for you";
        return how == AnswerCallCommand.Meet && w.Protagonist is { } me && !Fit(me) ? "you are in no state to take the field" : null;
    }
    public static void Answer(World w, string how)
    {
        var me = w.Protagonist!; var by = Caller(w)!; bool war = CallIsWar(w); w.WorldFlags.Remove(Calling + by.Id); if (how != AnswerCallCommand.No) w.WorldFlags.Remove(CallIsWarFlag);
        switch (how)
        {
            case AnswerCallCommand.Meet: w.WorldFlags.Add(Agreed + (war ? WarKey : "calling") + ":" + by.Id); return;
            case AnswerCallCommand.Amends:
                if (war) { int sum = Price(w, by.HouseId, me.HouseId); Pay(w, me.HouseId, by.HouseId, sum); w.Log($"{by.Name} had called {me.Name} out, with a fleet to back it. {w.House(me.HouseId)?.Name} paid {Money.Credits(sum)}, and the fleet stood down."); LegitimacyBook.Move(w, w.House(me.HouseId), -RefusedStanding, LegitimacyBook.Family, $"Paid {by.Name} and did not fight"); RegardBook.Move(w, by.Id, me.Id, AmendsRegard, RegardBook.Answered, me.Id, $"You paid what {Pronoun.He(by)} asked, in year {w.Turn}."); return; }
                LegitimacyBook.Move(w, w.House(me.HouseId), -AmendsStanding, LegitimacyBook.Family, $"Made amends to {by.Name}, and did not fight"); RegardBook.Move(w, by.Id, me.Id, AmendsRegard, RegardBook.Answered, me.Id, $"You asked {Pronoun.Him(by)} what would mend it, in year {w.Turn}.");
                w.Log($"{by.Name} called {me.Name} out. {me.Name.Split(' ')[0]} went to see {Pronoun.Him(by)} without a blade, and asked what would mend it. It took an afternoon, and nobody bled."); return;
            case AnswerCallCommand.Champion:
                var ch = Champion(w)!; bool won = (int)(Hash($"{by.Id}:{w.Turn}:champion") / 7 % 100) < FeudSystem.DuelOdds(ch, by); var loser = won ? by : ch; LifeSystem.Wound(w, loser, $"in a duel with {(won ? ch : by).Name}");
                LegitimacyBook.Move(w, w.House(me.HouseId), won ? 1 : -1, LegitimacyBook.Family, won ? $"{ch.Name} met {by.Name} for the house, and won" : $"{ch.Name} met {by.Name} for the house, and lost"); RegardBook.Move(w, ch.Id, me.Id, won ? 4 : -6, RegardBook.Family, me.Id, $"You sent {Pronoun.Him(ch)} to fight in your place, in year {w.Turn}.");
                w.Log($"{by.Name} called {me.Name} out, and {ch.Name} went in {(me.Sex == "female" ? "her" : "his")} place. {loser.Name} was carried off the field, and lived.");
                if (war && won) { w.WorldCounters[OathPrefix + by.HouseId] = w.Turn + OathYears; w.Log($"{w.House(by.HouseId)?.Name} kept to its word. There would be no war with {w.House(me.HouseId)?.Name} before year {w.Turn + OathYears}."); }
                else if (war) { int sum = Price(w, by.HouseId, me.HouseId); Pay(w, me.HouseId, by.HouseId, sum); w.Log($"{w.House(me.HouseId)?.Name} paid {w.House(by.HouseId)?.Name} {Money.Credits(sum)}, and there was no war."); }
                return;
            default: Refuse(w, by, true); return;
        }
    }

    // ---------------- the meetings themselves ----------------
    /// <summary>The meeting agreed to and not yet fought, by its key, or null: over a slight, over a call, or over a death when the head has said they will take the field.</summary>
    public static string? Owed(World w)
    {
        if (w.Protagonist is not { Alive: true }) return null;
        if (w.WorldFlags.Contains(FeudSystem.FightFlag) && FeudSystem.Open(w).FirstOrDefault(f => f.Asked == "duel" && w.Char(f.AskerId) is { Alive: true }) is { } feud) return "feud:" + feud.Id;
        return w.WorldFlags.Where(f => f.StartsWith(Agreed, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).Select(f => f[Agreed.Length..]).FirstOrDefault(k => Foe(w, k) != null);
    }
    private static string Id(string key) => key[(key.IndexOf(':') + 1)..];
    /// <summary>Whoever stands across from the head in a meeting.</summary>
    public static Character? Foe(World w, string key)
    {
        Character? c = null; if (key.StartsWith("feud:", StringComparison.Ordinal)) { if (w.Feuds.FirstOrDefault(f => f.Id == Id(key) && f.Open) is { } f) c = f.Asked == "duel" ? w.Char(f.AskerId) : FeudSystem.Blamed(w, f); } else if (key.StartsWith(SuitKey + ":", StringComparison.Ordinal)) c = SuitOf(w, key) is { } b ? SuitFoe(w, b) : null; else c = w.Char(Id(key));
        return c is { Alive: true } && c.Id != w.ProtagonistId ? c : null;
    }
    /// <summary>The fight as it would begin, or null when there is nobody to fight. The same meeting in the same year is always the same fight.</summary>
    public static DuelFight? Build(World w, string key)
    {
        if (w.Protagonist is not { Alive: true } me || Foe(w, key) is not { } foe) return null; string kind = key.Split(':')[0];
        return DuelSystem.Draw($"{key}:{w.Turn}:{me.Id}", kind switch { "bout" => "drill", SuitKey => "circle", WarKey => "stake", HunterSystem.DuelKey => "deck", _ => "yard" }, "", kind is "feud" or WarKey ? "yield" : kind == SuitKey ? "line" : kind == "bout" ? "touch" : kind == "slight" ? "blood" : As(w, foe).Nature == "hot" ? "yield" : "blood", key, As(w, me), As(w, foe), KindOf(key));
    }
    /// <summary>What hangs on it, for the window before it begins.</summary>
    public static string Brief(World w, string key)
    {
        if (Foe(w, key) is not { } foe || w.Protagonist is not { } me) return ""; string first = foe.Name.Split(' ')[0], he = Pronoun.He(foe); int mine = FeudSystem.Prowess(me), theirs = FeudSystem.Prowess(foe);
        string hand = theirs - mine >= 5 ? $"{first} is a good deal the better hand." : theirs - mine >= 2 ? $"{first} is a little the better hand." : mine - theirs >= 5 ? "You are a good deal the better hand." : mine - theirs >= 2 ? "You are a little the better hand." : "There is not much between you.";
        return key.Split(':')[0] switch
        {
            "feud" => $"{FeudOf(w, key)?.VictimName} is dead, and this is where it ends. The seconds have paced out the yard. {foe.Name} is waiting, with {Pronoun.His(foe)} helmet already on. {hand} Whoever falls, no one may avenge it.",
            "bout" => $"The blades are blunted, the floor has been swept, and nobody is keeping count but the two of you. {foe.Name} salutes, and grins inside {Pronoun.His(foe)} visor. “I will show you what I am going to do,” {he} says. “Mostly.” {hand}",
            SuitKey => $"It is an old right, and the clerk has had to look it up. There is a circle of chalk on the floor of the court, {Counted.Word(DuelSystem.LineSteps)} steps behind each of you. Whoever is driven over it has lost, and so has whoever is cut deeply. {Money.Credits(SuitOf(w, key) is { } b ? LadderSystem.StakeOf(b) : 0)} hang on it. {hand}",
            WarKey => $"Two ships are down on open ground, with their ramps out and their engines running. {foe.Name} walks out from the other one alone. {hand} {WarLose(w, foe)}",
            HunterSystem.DuelKey => $"The {HunterSystem.Bare(w.Hunter?.Ship ?? "ship")} has a hole in its side that your gunners made this morning, and its crew have swept round it so that nobody will trip. {foe.Name} takes off {Pronoun.His(foe)} coat and folds it. {hand} Whoever wins, the other ship lets them go home.",
            "slight" => $"It was said before people, and it will be answered before people. {foe.Name} has come, and brought {Pronoun.His(foe)} friends to watch. It stops at the first deep wound. {hand}",
            _ => $"{foe.Name} is early. {Pronoun.HeCap(foe)} has walked the yard twice already, and found the place where the stones are uneven. {hand}"
        };
    }
    private static BloodFeud? FeudOf(World w, string key) => w.Feuds.FirstOrDefault(f => f.Id == Id(key));
    public static string Title(World w, string key) => Foe(w, key) is not { } foe ? "" : key.StartsWith("bout:", StringComparison.Ordinal) ? "A bout with " + foe.Name : "You and " + foe.Name;
    /// <summary>What letting the loser live, or not, will mean.</summary>
    public static string Spare(World w, string key) => Foe(w, key) is not { } f ? "" : KindOf(key) == DuelKind.War ? WarSpare(w, f) : KindOf(key) == DuelKind.Dispute ? $"The suit is yours, and {f.Name} walks out of the circle." : key.StartsWith(HunterSystem.DuelKey + ":", StringComparison.Ordinal) ? $"{f.Name} is wounded and in your hands, and you say what is to be done." : $"{f.Name} is wounded, and lives, and thinks {LivedRegard} the better of you.";
    public static string Kill(World w, string key) => Foe(w, key) is not { } f ? "" : KindOf(key) == DuelKind.War ? WarKill(w, f) : KindOf(key) == DuelKind.Dispute ? $"{f.Name} dies, over money, in front of three judges. The suit is yours, and {Pronoun.His(f)} kin will think {-FeudSystem.DuelKinRegard} the worse of you." : key.StartsWith(HunterSystem.DuelKey + ":", StringComparison.Ordinal) ? $"{f.Name} dies on {Pronoun.His(f)} own deck, and nobody is sent after you again for a while." : !key.StartsWith("feud:", StringComparison.Ordinal) && WarOver(w, f) ? $"{f.Name} dies. {Pronoun.HeCap(f)} is the head of {w.House(f.HouseId)?.Name}, which will go to war with you for it, with {Counted.Hulls(FleetSystem.StrengthOf(w, f.HouseId))}." : $"{f.Name} dies. It was done in the open and nobody may avenge it, but {Pronoun.His(f)} kin will think {-FeudSystem.DuelKinRegard} the worse of you.";

    /// <summary>What the fight leaves behind it.</summary>
    public static void Settle(World w, string key, DuelFight d)
    {
        if (w.Protagonist is not { } me || Foe(w, key) is not { } foe || !d.Over) return; string kind = key.Split(':')[0], my = Pronoun.His(me); bool won = d.Winner == 0, killed = d.End == "killed"; var winner = won ? me : foe; var loser = won ? foe : me;
        if (kind == "bout") { w.WorldFlags.Remove(Agreed + key); Bout(w, me, foe, won); return; }
        w.WorldFlags.Remove(Agreed + key); var house = w.House(me.HouseId); if (won) w.WorldCounters[WonKey] = w.Counter(WonKey) + 1;
        bool hurtMe = !killed && d.Me.Blood < 70 || killed && won && d.Me.Blood < 70, hurtFoe = d.Foe.Blood < 70;
        if (kind == "feud" && FeudOf(w, key) is { } feud) { w.WorldFlags.Remove(FeudSystem.FightFlag); bool theyCalled = feud.Asked == "duel"; FeudSystem.Unask(w, feud); FeudSystem.Settled(w, feud, theyCalled ? foe : me, theyCalled ? me : foe, winner, killed, true, won ? hurtMe : hurtFoe); if (won && !killed) RegardBook.Move(w, foe.Id, me.Id, LivedRegard, RegardBook.Answered, me.Id, $"You had {Pronoun.Him(foe)} at your feet, in year {w.Turn}, and let {Pronoun.Him(foe)} up."); return; }
        string tally = Tally(d, me, foe); if (kind == WarKey) { SettleWar(w, d, me, foe, tally); return; } if (kind == SuitKey && SuitOf(w, key) is { } suit) { if (killed) Killed(w, winner, loser); SettleSuit(w, d, me, foe, suit, tally); if (killed) DynastySystem.Die(w, loser.Id, "in a duel"); return; }
        LifeSystem.Note(w, winner, "victory", $"Met {loser.Name} blade to blade, and won."); winner.Flags.Add(FeudSystem.WonDuelChar);
        if (kind == HunterSystem.DuelKey) { HunterSystem.Fought(w, me, foe, won, killed, tally); return; }
        string over = kind == "slight" ? "over a slight" : "over an old grievance"; bool march = killed && won && WarOver(w, foe);
        LegitimacyBook.Move(w, house, won ? WonStanding : -LostStanding, LegitimacyBook.Family, won ? $"Met {foe.Name} on the field, and won" : $"Met {foe.Name} on the field, and lost");
        if (killed)
        {
            w.Log($"{me.Name} and {foe.Name} met {over}. {tally} {loser.Name} was killed. {(march ? "It was done in the open, and that made no difference." : "It was done in the open, and nobody may avenge it.")}"); Killed(w, winner, loser);
            if (won && hurtMe) LifeSystem.Wound(w, me, $"in a duel with {foe.Name}"); DynastySystem.Die(w, loser.Id, "in a duel");
            if (march && w.House(foe.HouseId) is { } h && March(w, h, $"{me.Name} killed {foe.Name} in a duel")) w.Log($"{foe.Name} had been the head of {h.Name}. It went to war for {Pronoun.Him(foe)} before the funeral.");
            return;
        }
        w.Log($"{me.Name} and {foe.Name} met {over}. {tally} " + (d.End == "blood" ? $"{loser.Name} was cut deeply enough for the seconds to stop it." : d.End == "parted" ? "The seconds called it when neither of them could lift an arm." : $"{loser.Name} was beaten to the ground, and let up again."));
        RegardBook.Move(w, foe.Id, me.Id, won ? d.End == "blood" ? CameRegard : LivedRegard : CameRegard, RegardBook.Answered, me.Id, won && d.End != "blood" ? $"You had {Pronoun.Him(foe)} at your feet, in year {w.Turn}, and let {Pronoun.Him(foe)} up." : $"You met {Pronoun.Him(foe)} on the field, in year {w.Turn}, and did not flinch.");
        if (d.Me.Blood < 45) LifeSystem.Wound(w, me, $"in a duel with {foe.Name}"); else if (d.Me.Blood < 85) me.Health = Math.Max(5, me.Health - 6); if (d.Foe.Blood < 45) LifeSystem.Wound(w, foe, $"in a duel with {me.Name}"); else if (d.Foe.Blood < 85) foe.Health = Math.Max(5, foe.Health - 6);
    }
    private static void Killed(World w, Character winner, Character loser) { foreach (var kin in w.LivingCharacters().Where(c => c.HouseId == loser.HouseId && c.Id != loser.Id).ToList()) RegardBook.Move(w, kin.Id, winner.Id, FeudSystem.DuelKinRegard, RegardBook.Answered, loser.Id, $"{loser.Name} died on the field, in year {w.Turn}."); }
    /// <summary>How it went, in a line for the chronicle: how long it took, and who was marked.</summary>
    private static string Tally(DuelFight d, Character me, Character foe)
    {
        string f = me.Name.Split(' ')[0], g = foe.Name.Split(' ')[0]; int n = d.Beats.Count;
        return d.Me.Hits + d.Foe.Hits == 0 ? $"It was over in {Counted.Word(Math.Max(1, n))} {(n == 1 ? "pass" : "passes")}." : d.Foe.Hits == 0 ? $"It took {Counted.Word(n)} {(n == 1 ? "pass" : "passes")}, and {g} never touched {Pronoun.Him(me)}." : d.Me.Hits == 0 ? $"It took {Counted.Word(n)} {(n == 1 ? "pass" : "passes")}, and {f} never got near {Pronoun.Him(foe)}."
            : $"It took {Counted.Word(n)} passes, and both of them bled for it.";
    }

    // ---------------- a bout in the drill hall ----------------
    public static string? BoutRefusal(World w, Character? me, Character? who)
    {
        if (me?.Alive != true || who?.Alive != true || who.Id == me.Id) return "there is nobody to cross blades with"; if (w.Counter(BoutKey) >= w.Turn && w.Turn > 0) return "one bout a year";
        if (!Fit(me)) return "you are in no state to hold a blade"; return !Fit(who) || who.Age > 60 ? $"{who.Name} is in no state to hold a blade" : null;
    }
    private static void Bout(World w, Character me, Character who, bool won)
    {
        w.WorldCounters[BoutKey] = w.Turn; int n = w.Counter("bouts:" + me.Id) + 1; w.WorldCounters["bouts:" + me.Id] = n; me.Stress = Math.Max(0, me.Stress - BoutStrain); RegardBook.Move(w, who.Id, me.Id, BoutRegard, RegardBook.Visit, me.Id, $"You crossed blunted blades with {Pronoun.Him(who)} in the drill hall, in year {w.Turn}.");
        int step = Math.Min(BoutSteps, n / BoutsAStep); for (int i = 1; i <= step; i++) me.Flags.Add(PractisedChar + i);
        string f = me.Name.Split(' ')[0], g = who.Name.Split(' ')[0]; w.Log((Hash($"{who.Id}:{w.Turn}:bout") / 7 % 3) switch
        {
            0 => $"{me.Name} and {who.Name} crossed blunted blades in the drill hall before breakfast. {(won ? f : g)} had the better of it, and {(won ? g : f)} had an explanation.",
            1 => $"{me.Name} fought a bout with {who.Name}, three touches, and {(won ? "won it" : "lost it")}. The kitchens watched from the steps.",
            _ => $"{who.Name} and {me.Name} went at it in the drill hall until both of them were laughing too hard to stand. {(won ? f : g)} was ahead at the time."
        });
    }
}
