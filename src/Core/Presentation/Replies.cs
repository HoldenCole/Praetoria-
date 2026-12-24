using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>What somebody says to an answer, and how their face is set as they say it (one of <see cref="Looks.Moods"/>).</summary>
public sealed record Reply(string Id, string Mood, string Says);

/// <summary>
/// The person in a report answers back (docs/EVENTS.md, "They answer"; the price trend, 2026-12-23: "let them answer back: after a choice, show
/// two to four lines of the person's reply and what you see on their face"). A report written with replies has its own (a text's "replies",
/// by choice). For any other, whoever's opinion of the head the answer moved says so in a line, by how far it moved and by their nature, and
/// no line is said twice in a saga while any of its kind is left. Where the answer moved nobody, nobody speaks. RNG-free: the line is picked by
/// the world's salt and what has been said before.
/// </summary>
public static class Replies
{
    /// <summary>From this much either way an answer is felt; from <see cref="Deep"/> it is felt deeply.</summary>
    public const int Felt = 3, Deep = 12;
    /// <summary>The key a said line is kept under: the reports' own bookkeeping, so it is no change the answer made (Changes.MarksOf).</summary>
    /// <summary>A written reply's "by" for one the report does not know by name, in a report that has others who are.</summary>
    public const string Nobody = "none";
    private const string SaidKey = "evt:reply:";

    /// <summary>The reply to an answer just given, or null. Marks a line of the common pool as said.</summary>
    public static Reply? To(World w, ContentDatabase content, FiredEvent fired, string choiceId)
    {
        if (w.Protagonist is not { } me || fired.Def.Choice(choiceId) is not { } choice) return null;
        var moved = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in choice.Effects.OfType<AdjustRelationshipEffect>())
            if (fired.Binding.TryGet(e.To, out var to) && to == me.Id && fired.Binding.TryGet(e.From, out var from)) moved[from] = moved.GetValueOrDefault(from) + e.Delta;
        if (content.Text(fired.Def.Id)?.ReplyOf(choiceId, fired.Version) is { } own)
        {
            string role = own.By == Nobody ? "" : own.By.Length > 0 ? own.By : fired.Def.Roles.Select(r => r.Name).FirstOrDefault() ?? "";
            // nobody in the report by name: a foreman, a clerk, a child on a ladder. The words are told, with no face beside them
            if (role.Length == 0) return new Reply("", "calm", TextRenderer.Substitute(own.Says, new EvalContext(w, fired.Binding, null!, content)));
            if (!fired.Binding.TryGet(role, out var by) || w.Char(by) is not { Alive: true } who) return null;
            return new Reply(by, own.Mood.Length > 0 ? own.Mood : MoodOf(moved.GetValueOrDefault(by)), TextRenderer.Substitute(own.Says, new EvalContext(w, fired.Binding, null!, content)));
        }
        var (id, by2) = moved.OrderByDescending(m => Math.Abs(m.Value)).ThenBy(m => m.Key, StringComparer.Ordinal).Select(m => (m.Key, m.Value)).FirstOrDefault();
        if (id == null || Math.Abs(by2) < Felt || w.Char(id) is not { Alive: true } c || c.Id == me.Id || c.Age < Systems.DynastySystem.AgeOfMajority) return null;
        return Line(w, c, by2) is { } line ? new Reply(id, MoodOf(by2), line) : null;
    }

    private static string MoodOf(int by) => by >= Felt ? "warm" : by <= -Deep ? "stern" : by <= -Felt ? "proud" : "calm";

    /// <summary>A line of the common pool for this nature and this much: the first of them, from a place the person and the saga choose, that has not
    /// been said; those of any nature when theirs are spent; and nobody speaks when all have been said.</summary>
    private static string? Line(World w, Character c, int by)
    {
        string depth = by >= Deep ? "gave" : by > 0 ? "pleased" : by <= -Deep ? "wronged" : "cooled";
        foreach (string temper in new[] { TemperOf(c), "plain" }.Distinct())
        {
            if (!Lines.TryGetValue(temper + ":" + depth, out var pool)) continue;
            int from = (int)(Hash($"{c.Id}:{w.Turn}:{MomentWords.Salt(w)}") % (uint)pool.Length);
            for (int i = 0; i < pool.Length; i++)
            {
                int k = (from + i) % pool.Length; string key = $"{SaidKey}{temper}:{depth}:{k}";
                if (w.Counter(key) > 0) continue;
                w.WorldCounters[key] = Math.Max(1, w.Turn); return pool[k];
            }
        }
        return null;
    }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }

    /// <summary>How somebody speaks, from the first of their natures, by name, that has a voice of its own.</summary>
    public static string TemperOf(Character c)
    {
        foreach (string t in c.NatureTraits.OrderBy(t => t, StringComparer.Ordinal))   // a set's own order is not kept by a save
            switch (t)
            {
                case "Proud" or "Arrogant": return "proud";
                case "Just" or "Honorable" or "Loyal": return "true";
                case "Ambitious": return "keen";
                case "Cruel" or "Ruthless" or "Vengeful": return "hard";
            }
        return "plain";
    }

    /// <summary>The common pool: by temper, and by how far the answer moved them.</summary>
    internal static readonly Dictionary<string, string[]> Lines = new(StringComparer.Ordinal)
    {
        ["plain:gave"] = new[] { "“I had got ready for something quite different. I don't know what to do with my hands.”", "“Thank you. No, let me say it properly. Thank you.”", "“I'll remember who it was that did this. I mean you.”", "“You didn't have to. I know that you didn't.”", "“I am going to sit down for a moment, if nobody minds.”", "“Well. I had you wrong, and I'm glad of it.”" },
        ["plain:pleased"] = new[] { "“That's fair. That's more than fair.”", "“Good. I was hoping you'd say that.”", "“I'll sleep tonight, then.”", "“You could have made that a great deal harder than you did.”", "“Right. Then I know where I am.”", "“That will do me very well.”", "“I told them you'd see it.”" },
        ["plain:cooled"] = new[] { "“I see. Well, I asked.”", "“No, no. It's quite all right.” It is not.", "“I expect you have your reasons. You might have told me one.”", "“I thought it was worth a try.”", "“As you like. It's your house.”", "“I shan't bring it up again.”", "“That isn't what I'd have done. But then, nobody asked me.”" },
        ["plain:wronged"] = new[] { "“Is that all? Is that really all you are going to say?”", "“I used to tell people that you were kind.”", "“I'd like to go now, please.”", "“You will want something from me one day. I hope you remember this as well as I shall.”", "“I don't think that you know what you have just done.”", "“There. Now we both know.”" },
        ["proud:gave"] = new[] { "“I am not used to owing anybody. You will have to give me time to learn it.”", "“I do not say this often, so listen. That was well done.”", "“You have behaved better than I should have in your place. I find that very annoying.”", "“My house will hear of this from me, and in the right words.”", "“I had not thought that you had it in you.”" },
        ["proud:pleased"] = new[] { "“Quite right.”", "“I should have been surprised by any other answer.”", "“You have some sense. It is rarer than you think.”", "“That is how these things ought to be done.”", "“I accept. You may tell people that I accepted.”", "“Good. I dislike asking for things twice.”" },
        ["proud:cooled"] = new[] { "“I am not accustomed to being answered like that.”", "“Then I withdraw the question. I never asked it.”", "“How interesting. I had understood that you were cleverer.”", "“You will find that I do not argue.”", "“I shall put it down to your having had a long day.”", "“Very well. Somebody will show me out, I suppose.”" },
        ["proud:wronged"] = new[] { "“People have been cut off by my family for less than that. For a good deal less.”", "“Say it again. Slowly. I should like to have it word for word.”", "“You have made a mistake, and you have made it in front of people.”", "“I shall not raise my voice. You may take that as a warning.”", "“We are finished, you and I. I'd be obliged if you did not write.”" },
        ["true:gave"] = new[] { "“I shall not forget that. I wanted to say so while you could still see that I meant it.”", "“I would stand in a doorway for you. I thought you ought to know.”", "“You might have made that easier for yourself. I noticed.”", "“If you are ever in the wrong place at the wrong hour, send for me.”", "“I have been waiting a long time to see somebody do that.”" },
        ["true:pleased"] = new[] { "“That is a just answer. I can live with that.”", "“Thank you for telling me straight.”", "“I'd have thought the same, if I were sitting there.”", "“Then we understand one another.”", "“You did not make me ask twice. I noticed that.”", "“You heard me out. Most people don't.”" },
        ["true:cooled"] = new[] { "“I think that you're wrong. I'd be a poor friend if I didn't say so.”", "“I'll do it. I will not pretend to like it.”", "“I'd like it remembered that I was in the room, and that I didn't nod.”", "“You know that it isn't right. I can see that you know.”", "“I had hoped for better. I expect I'll hope for better again.”", "“I shall not say anything outside this room. But I have said it in here.”" },
        ["true:wronged"] = new[] { "“I would have stood up for you in any room there is. I'd like you to know that I would have.”", "“There are things that a person doesn't do. That was one of them.”", "“I would have forgiven you almost anything but that.”", "“I'm not angry. I wish that I were. It'd be over sooner.”", "“You will have to find somebody else to believe you.”" },
        ["keen:gave"] = new[] { "“Do you know what I could do with this? No. Wait and see.”", "“You won't regret it. I'll make very sure that you don't.”", "“That's a door. You have just opened a door.”", "“I shan't be small for ever, and I'll remember who was good to me when I was.”", "“I had three other people to ask after you. I shan't need them now.”" },
        ["keen:pleased"] = new[] { "“Good. When do we start?”", "“That's a beginning. I like beginnings.”", "“I can use that.”", "“You and I are going to get on.”", "“Yes. And after that there is another thing I wanted to talk to you about.”", "“I knew that you would see where it leads.”" },
        ["keen:cooled"] = new[] { "“Not yet, then. I can hear a ‘not yet’ when I'm told one.”", "“Somebody will say yes. I'd have liked it to be you.”", "“You are being careful. It'll cost you more than I would have.”", "“All right. I'll find another way round.”", "“I'll ask again next year, and I shall be harder to refuse.”", "“That is a pity. For both of us, I think.”" },
        ["keen:wronged"] = new[] { "“You've just stood in my road. I want you to know that I noticed.”", "“One day I shall be sitting where you are.”", "“I won't forget it, and I'm going to be here for a very long time.”", "“That was the only thing I wanted. You might have asked me what it was.”", "“Thank you. I work much better when I'm angry.”" },
        ["hard:gave"] = new[] { "“I don't thank people. You may have a favour instead, and don't waste it.”", "“If anyone troubles you, tell me who. That's all. Just tell me who.”", "“Hm. You're not soft, then. You are only polite.”", "“I pay what I owe, all of it. Ask anyone. Ask the ones that you can find.”" },
        ["hard:pleased"] = new[] { "“Good. No fuss. I like that.”", "“You have more iron in you than they say.”", "“That'll do.”", "“Then nobody needs to be hurt. This time.”", "“I came here ready for an argument. I'm almost sorry.”" },
        ["hard:cooled"] = new[] { "“Careful.”", "“I'll put that with the others.”", "“You're allowed one of those. That was it.”", "“I've had worse answers. The people who gave them are sorry.”", "“Say no if you like. Just don't smile when you do it.”" },
        ["hard:wronged"] = new[] { "“I'm going to be very patient about this.”", "“Enjoy tonight. I mean it. Have a good dinner.”", "“You'll know when it comes that it came from me. I shall see to that.”", "“There's a list. It is not a long one. You've gone to the top.”" },
    };
}
