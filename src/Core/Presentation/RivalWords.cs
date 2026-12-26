using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What a rival says when they act against the head (the persona loop, round 3, the reader of science fiction: "Lucan Corwin hated me for
/// nineteen years, censured me, sued me four times and made war on me, and in all that time he did not say one line"). A war declared, a
/// censure moved, a suit served: each has a pool of the rival's own words, barbed and polite, as docs/WRITING.md has a rival speak. The
/// slights have theirs in <see cref="Systems.RegardDeeds.Slights"/>. Drawn from a place of the rival's own and moved on a line a year, so the same rival does not repeat
/// within as many years as there are lines; a reloaded game says the same. Read only; no dice.
/// </summary>
public static class RivalWords
{
    public const string War = "war", Censure = "censure", Suit = "suit";

    /// <summary>The lines of each occasion: {name} the rival (in full, or the first name where the sentence before named them), {he}/{his}
    /// the rival, {house} the head's house.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Lines = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [War] = new[]
        {
            "“I find I can no longer share the Reach with your house,” {name} writes, in a fair hand. “One of us must leave it. I have the hulls to choose which.”",
            "The letter is short. “You will know why,” {name} writes. “If you do not, that is why.”",
            "“I bear you no ill will,” {name}'s letter begins. It ends with the number of {his} hulls.",
            "“Nobody will say I did not warn you,” {name} writes. “I am warning you now.”",
            "“My house has been patient with yours,” {name} writes. “I see now it was taken for weakness.”",
            "“We could have been friends,” {name} writes. “You decided otherwise, a long time ago.”",
            "“I have asked twice,” {name} writes. “I am done asking.”",
            "“Let the Senate say what it likes afterwards,” {name} writes. “Afterwards is a long way off.”",
        },
        [Censure] = new[]
        {
            "“I take no pleasure in it,” {name} tells the chamber, and plainly does.",
            "“The Senate has a long memory,” {name} says, sitting down. “I am only reminding it.”",
            "“I do not say {house} is corrupt,” {name} tells the chamber. “I say the Senate should look, and decide for itself.”",
            "“Somebody has to say it,” {name} says to the benches, “and I find I do not mind.”",
            "“{house} has friends in this chamber,” {name} says. “I would ask them to look closely all the same.”",
            "“I move it with regret,” {name} tells the chamber, “and I would move it again.”",
            "“It is not the first time,” {name} says, and lets the benches count the others for themselves.",
        },
        [Suit] = new[]
        {
            "“It is nothing personal,” {name} has written in the margin. “It is only money.”",
            "“I will see you in court,” {name} has written across the foot of it, as if it were an invitation.",
            "“My advocate tells me it is a strong case,” {name} writes. “My advocate is usually right.”",
            "“I would have settled for an apology,” {name} writes. “I would still. You will not offer one.”",
            "“You will find the figures are correct,” {name} writes. “I had them checked twice, which is once more than you would have.”",
            "“I had hoped we could settle this over a table,” {name} writes. “A court is a table too, of a kind.”",
            "“My grandfather would have sent a fleet,” {name} writes. “I am sending an advocate. You may thank the age.”",
            "“You may call it a grievance,” {name} writes. “The court will call it a debt.”",
        },
    };

    /// <summary>The rival's words on an occasion, with the rival named in full (<paramref name="named"/> false: by the first name, where the
    /// sentence before has named them).</summary>
    public static string Say(World w, Character rival, string occasion, bool named = true)
    {
        if (!Lines.TryGetValue(occasion, out var pool) || pool.Length == 0) return "";
        // a rival's lines go round in turn from a place of the rival's own, a year at a time: the same rival on the same occasion says
        // nothing twice within as many years as the pool has lines (round 4, the family player, R8: Rowena's note on the suit of year 12
        // was the note on her suit of year 10, word for word)
        // no house at war with yours says that it would once have sent a fleet: it has sent one (the price trend, 2026-12-26)
        if (occasion == Suit && w.Protagonist is { } mine && w.AtWar(rival.HouseId, mine.HouseId)) pool = pool.Where(l => !l.Contains("sent a fleet", StringComparison.Ordinal)).ToArray();
        uint h = 2166136261; foreach (char ch in rival.Id + "|" + occasion) h = (h ^ ch) * 16777619;
        string house = w.Protagonist is { } p && w.House(p.HouseId) is { } ph ? ph.Name : "your house";
        return pool[(int)(((h >> 8) + (uint)Math.Max(0, w.Turn)) % (uint)pool.Length)].Replace("{name}", named ? rival.Name : rival.Name.Split(' ')[0])
            .Replace("{he}", Pronoun.He(rival)).Replace("{his}", Pronoun.His(rival)).Replace("{house}", house);
    }
}
