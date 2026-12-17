using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Who leads a house other than the player's (docs/HOUSEHOLD.md, "Who leads another house"). The owner's rule, kept simple:
/// the eldest grown person of the house leads it, and stays its head until death. A head can be challenged for good reason:
/// someone of the house stands well above them in rank, or the head is old and failing. No dice: a hash of the house and
/// the year decides whether a challenge that has a reason is made this year.
/// </summary>
public static class HeadSystem
{
    /// <summary>A head this old can be asked to stand aside; this old and in poor health, or simply very old, has "good reason" against them.</summary>
    public const int OldAt = 65, VeryOldAt = 78;
    /// <summary>How many ranks above the head a challenger must stand to challenge on merit.</summary>
    public const int RankLead = 2;
    /// <summary>A challenge that has a reason is made in one year of this many.</summary>
    public const int ChallengeOneIn = 4;
    public const string ChallengesKey = "heads_challenged";

    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    private static bool Of(Character c, House h) => c.Alive && c.HouseId == h.Id;

    /// <summary>The eldest grown person of the house; a child only when it has no grown person left. Ties go to the lower id. One its
    /// head struck from the line (docs/HOUSEHOLD.md) leads only when nobody else is left.</summary>
    public static Character? Eldest(World w, House h)
    {
        Character? best = null;
        foreach (var c in w.Characters.Values)
        {
            if (!Of(c, h)) continue;
            if (best == null) { best = c; continue; }
            bool struck = DisownSystem.IsStruck(c), bestStruck = DisownSystem.IsStruck(best);
            if (struck != bestStruck) { if (!struck) best = c; continue; }
            bool grown = c.Age >= DynastySystem.AgeOfMajority, bestGrown = best.Age >= DynastySystem.AgeOfMajority;
            if (grown != bestGrown) { if (grown) best = c; continue; }
            if (c.Age > best.Age || (c.Age == best.Age && string.CompareOrdinal(c.Id, best.Id) < 0)) best = c;
        }
        return best;
    }

    /// <summary>The head the house has: the one it is recorded as having while they live and are of it, else its eldest.</summary>
    public static Character? HeadOf(World w, House h) =>
        h.HeadId.Length > 0 && w.Characters.TryGetValue(h.HeadId, out var c) && Of(c, h) ? c : Eldest(w, h);

    /// <summary>Why this head could be challenged by this person, in words, or null when there is no good reason.</summary>
    public static string? Cause(Character head, Character challenger)
    {
        if (challenger.Id == head.Id || challenger.Age < DynastySystem.AgeOfMajority) return null;
        if (challenger.CareerRank >= head.CareerRank + RankLead) return $"stands well above {Pronoun.Him(head)} in rank";
        bool failing = head.Age >= VeryOldAt || (head.Age >= OldAt && head.Health < LifeSystem.Frail);
        if (failing && challenger.Age < OldAt) return head.Age >= VeryOldAt ? "the head is very old" : "the head is old and failing";
        return null;
    }

    /// <summary>A line of the chronicle, as the news tells it the day it happens: "is dead, and … now leads", not "was dead, and … led … now".</summary>
    static string Now(string line) => line.Replace(" was dead, and ", " is dead, and ").Replace(" stood aside as head of ", " stands aside as head of ").Replace(" stood well above ", " stands well above ")
        .Replace(" was very old", " is very old").Replace(" was old and failing", " is old and failing").Replace(" led it now.", " leads it now.")
        .Replace(" led ", " now leads ").Replace(" now, as the eldest of it.", ", as the eldest of it.");
    /// <summary>A cause, as the chronicle tells it afterwards.</summary>
    static string Was(string cause) => cause.Replace("stands well above", "stood well above").Replace(" is very old", " was very old").Replace(" is old and failing", " was old and failing");

    /// <summary>Whoever of the house has the best reason to challenge its head: the highest in rank, then the elder.</summary>
    public static (Character who, string why)? Challenger(World w, House h, Character head)
    {
        Character? best = null; string? why = null;
        foreach (var c in w.Characters.Values)
        {
            if (!Of(c, h) || DisownSystem.IsStruck(c)) continue;
            var cause = Cause(head, c); if (cause == null) continue;
            if (best == null || c.CareerRank > best.CareerRank || (c.CareerRank == best.CareerRank && (c.Age > best.Age || (c.Age == best.Age && string.CompareOrdinal(c.Id, best.Id) < 0)))) { best = c; why = cause; }
        }
        return best != null ? (best, why!) : null;
    }

    /// <summary>Called straight after the year's deaths (the persona loop, round 2, B-01): a house whose head has died takes its eldest
    /// at once, so the news of who leads it now is told in the year of the death, under The people, not a year later under Besides. No
    /// challenge is made here; that waits for <see cref="Tick"/>.</summary>
    public static void Succeed(World w)
    {
        string playerHouse = w.Protagonist?.HouseId ?? "";
        foreach (var h in w.Houses.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToList())
        {
            if (h.Id == playerHouse || Nation.IsHouse(h.Id) || h.HeadId.Length == 0) continue;
            if (!w.Characters.TryGetValue(h.HeadId, out var old) || old.Alive) continue;   // only a head who has died
            var head = HeadOf(w, h); if (head == null) { h.HeadId = ""; continue; }
            h.HeadId = head.Id;
            string led = $"{old.Name} was dead, and {(head.Name == old.Name ? "a namesake" : head.Name)} led {h.Name} now, as the eldest of it.";   // never one name twice in a line
            w.Log(led); Passed(w, h, old, head, Now(led));
        }
    }

    /// <summary>The year's turn: a house whose head has died takes its eldest; a head with a reason against them may be made to stand aside.</summary>
    public static void Tick(World w)
    {
        string playerHouse = w.Protagonist?.HouseId ?? "";
        InheritedRegard.Tick(w);   // what was handed down at a succession fades (docs/LIFE.md, "Friends and enemies handed down")
        foreach (var h in w.Houses.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToList())
        {
            if (h.Id == playerHouse || Nation.IsHouse(h.Id)) continue;
            bool had = h.HeadId.Length > 0; var old = had && w.Characters.TryGetValue(h.HeadId, out var o) ? o : null;
            var head = HeadOf(w, h); if (head == null) { h.HeadId = ""; continue; }
            if (head.Id != h.HeadId)
            {
                h.HeadId = head.Id;
                // who died, when it was a death (docs/QOL_PLAYTEST.md, item 25)
                string led = old is { Alive: false } ? $"{old.Name} was dead, and {(head.Name == old.Name ? "a namesake" : head.Name)} led {h.Name} now, as the eldest of it." : $"{head.Name} led {h.Name} now, as the eldest of it.";
                if (had) { w.Log(led); Passed(w, h, old, head, Now(led)); }
                continue;
            }
            if (Challenger(w, h, head) is not { } ch || Hash($"{h.Id}:{w.Turn}:head") / 11 % ChallengeOneIn != 0) continue;
            h.HeadId = ch.who.Id; w.WorldCounters[ChallengesKey] = w.Counter(ChallengesKey) + 1;
            string line = ch.why.StartsWith("stands well above", StringComparison.Ordinal)
                ? $"{head.Name} stood aside as head of {h.Name}: {ch.who.Name} {Was(ch.why)}, and the house would have it so."
                : $"{head.Name} stood aside as head of {h.Name}: {Was(ch.why)}, and {ch.who.Name} led it now.";
            w.Log(line); Passed(w, h, head, ch.who, Now(line));
        }
    }

    /// <summary>The old head's friends and enemies go with the house, and the new head takes up the old one's view of others, the
    /// player among them (docs/LIFE.md, "Friends and enemies handed down"). The player is told when it is a house they have had to do
    /// with: what the new head now thinks of them beside what the old one did, and, when the favour of the throne's head was a step of
    /// the start's aim and is lost with the old head, that the step is undone (docs/QOL_PLAYTEST.md, item 25).</summary>
    private static void Passed(World w, House h, Character? old, Character now, string line)
    {
        if (old == null) return;
        bool throne = Systems.ThroneSystem.Emperor(w)?.Id == h.Id;
        var made = InheritedRegard.Pass(w, old, now);
        if (w.Protagonist is not { } p) return;
        LastingRegard.SyncKin(w);   // a tie of kin is the new head's from the day: the news says where you stand with it (veteran B3)
        int was = w.GetRelationship(old.Id, p.Id)?.Disposition ?? 0, stands = w.GetRelationship(now.Id, p.Id)?.Disposition ?? 0;
        // the old head was the spouse's parent, sibling or grandparent: the spouse's loss is the family's news (LifeSystem.Died, round 3);
        // here the house, with who each of them is to you
        string grief = old.Alive ? "" : Presentation.Ties.Grief(w, p, old);
        if (grief.Length > 0) line = $"{Presentation.Ties.Named(w, p, old)} is dead, and {Presentation.Ties.Named(w, p, now)} now leads {h.Name}.";
        if (was == 0 && grief.Length == 0 && !w.Dealings.Any(d => d.FromHouseId == h.Id || d.ToHouseId == h.Id)) return;
        // both named once already in the line before: "the new head" and "the old", never the two names again (round 3)
        // and nothing said of two noughts (round 4, the veteran, R14: "You stand at 0 with the new head, where the old stood at 0 toward you");
        // and who the new head is to you, where they are kin by blood or marriage (newcomer W17: "You stand at 0 with the new head" of a
        // sister's husband of eight years, with nothing to say he was)
        string tie = grief.Length == 0 ? Presentation.Ties.Closest(w, p, now) : "", told = tie.Length > 0 ? ", " + tie : "";
        string where = stands == 0 && was == 0 ? $" Neither the old head nor the new{(told.Length > 0 ? told + "," : "")} has thought much of you either way."
            : stands == was ? $" The new head{(told.Length > 0 ? told + "," : "")} stands at {Counted.Figure(stands)} toward you, as the old did."
            : $" You stand at {Counted.Figure(stands)} with the new head{told}, where the old stood at {Counted.Figure(was)} toward you.";
        bool stepLost = throne && Presentation.Goals.FavourStep(w) != null && was >= Presentation.Goals.FavourAt && stands < Presentation.Goals.FavourAt;
        string lost = stepLost ? $" The step of your aim, {Presentation.Goals.FavourStep(w, old)}, is undone: {now.Name} is to be won over afresh." : "";
        // told under The people in the year in brief, opening the new head's card (round 2, B-01: it was "filed under BESIDES")
        w.Tell(stepLost || stands < was - 10 ? "warn" : "info", line + InheritedRegard.OfYou(w, made, old, now) + where + lost, "person:" + now.Id, now.Id);
    }
}
