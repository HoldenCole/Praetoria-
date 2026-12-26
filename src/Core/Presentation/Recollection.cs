using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// People bring up what you did (docs/EVENTS.md, "They remember"; the price trend, 2026-12-23: "let people quote my earlier choices back at me").
/// An answer that moved somebody's opinion of the head by <see cref="Deep"/> or more, and that the chronicle wrote a line about naming them, is
/// kept with that person. The next time they stand first in a report, two years on or later, the report shows it: a line in their own voice, and
/// what the chronicle wrote, with its year. Each is brought up once. RNG-free.
/// </summary>
public static class Recollection
{
    public const int Deep = 10, After = 2, Kept = 4;

    /// <summary>Keep what an answer just given meant to the people it moved. Called once the answer's effects are done.</summary>
    public static void Keep(World w, ContentDatabase content, FiredEvent fired, string choiceId)
    {
        if (w.Protagonist is not { } me || fired.Def.Choice(choiceId) is not { } choice) return;
        var ec = new EvalContext(w, fired.Binding, null!, content);
        var lines = choice.Effects.OfType<LogEffect>().Select(l => TextRenderer.Substitute(l.Text, ec)).ToList(); if (lines.Count == 0) return;
        foreach (var g in choice.Effects.OfType<AdjustRelationshipEffect>().Where(e => fired.Binding.TryGet(e.To, out var to) && to == me.Id && fired.Binding.TryGet(e.From, out var from) && from != me.Id)
                     .GroupBy(e => { fired.Binding.TryGet(e.From, out var from); return from!; }, StringComparer.Ordinal))
        {
            int by = g.Sum(e => e.Delta); if (Math.Abs(by) < Deep || w.Char(g.Key) is not { Alive: true } c || c.Age < Systems.DynastySystem.AgeOfMajority) continue;
            if (lines.FirstOrDefault(l => l.Contains(First(c.Name), StringComparison.Ordinal)) is not { } line) continue;
            c.Recalls.Add(new Recalled { Turn = w.Turn, Event = fired.Def.Id, By = by, Line = Counted.Stop(line), Says = Voice(w, c, me, by) });
            if (c.Recalls.Count > Kept) c.Recalls.Remove(c.Recalls.OrderByDescending(r => r.Told.Length > 0).ThenBy(r => Math.Abs(r.By)).ThenBy(r => r.Turn).First());
        }
    }

    /// <summary>Something of their own that they will have to speak of the next time they come: put out of office, and the like.</summary>
    public static void Shame(World w, Character c, string line) => c.Recalls.Add(new Recalled { Turn = w.Turn, Event = "", By = -Deep, Line = Counted.Stop(line), Says = Pick(w, c, Lines["ours:shame"]) });

    /// <summary>What the person who stands first in a report brings up, or null: the deepest thing between you not yet brought up. A plot's scenes and a
    /// written story's bring nothing up, since each already speaks of the ones before it.</summary>
    public static (Character Who, Recalled What)? For(World w, ContentDatabase content, FiredEvent fired)
    {
        if (w.Protagonist is not { } me || StartPlot.NameOf(fired.Def) != null || FamilyThread.NameOf(fired.Def) != null || Upheaval.NameOf(fired.Def) != null || content.Campaigns.ChapterOf(fired.Def.Id) != null) return null;
        var c = fired.Binding.All.Where(kv => kv.Key != "self").Select(kv => w.Char(kv.Value)).FirstOrDefault(x => x != null && x.Id != me.Id);
        if (c is not { Alive: true }) return null;
        string key = Key(w, fired);
        var r = c.Recalls.FirstOrDefault(x => x.Told == key)
             ?? c.Recalls.Where(x => x.Told.Length == 0 && x.Turn <= w.Turn - After && x.Event != fired.Def.Id).OrderByDescending(x => Math.Abs(x.By)).ThenBy(x => x.Turn).FirstOrDefault();
        return r == null ? null : (c, r);
    }

    /// <summary>The report is answered: what was brought up in it is not brought up again.</summary>
    public static void Told(World w, ContentDatabase content, FiredEvent fired) { if (For(w, content, fired) is { } f) f.What.Told = Key(w, fired); }
    private static string Key(World w, FiredEvent fired) => $"{fired.Def.Id}:{w.Turn}";

    /// <summary>The line they will bring it up with: of the pool for kin or for others, for good or for ill, the first from a place of their own that is not in use.</summary>
    private static string Voice(World w, Character c, Character me, int by)
    {
        return Pick(w, c, Lines[(c.HouseId == me.HouseId ? "ours" : "theirs") + (by > 0 ? ":well" : ":ill")]);
    }
    private static string Pick(World w, Character c, string[] pool)
    {
        var used = w.Characters.Values.SelectMany(x => x.Recalls).Select(r => r.Says).ToHashSet(StringComparer.Ordinal);
        int from = (int)(Hash($"{c.Id}:{w.Turn}:{MomentWords.Salt(w)}") % (uint)pool.Length);
        for (int i = 0; i < pool.Length; i++) if (!used.Contains(pool[(from + i) % pool.Length])) return pool[(from + i) % pool.Length];
        return pool[from];
    }
    private static string First(string name) { int i = name.IndexOf(' '); return i < 0 ? name : name[..i]; }
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }

    internal static readonly Dictionary<string, string[]> Lines = new(StringComparer.Ordinal)
    {
        ["ours:well"] = new[]
        {
            "“You were good to me once, and you have never mentioned it. So I am mentioning it.”", "“I still think about what you did. Usually when I'm cross with you.”",
            "“Before we start. I haven't forgotten.”", "“I told my old nurse what you did for me. She cried. I thought you'd like to know.”",
            "“You'll say that it was nothing. It wasn't nothing.”", "“I came to you first because of last time.”",
            "“I keep meaning to pay you back for that. I never know what with.”", "“Somebody asked me what you were like, and that was the story I told.”",
        },
        ["ours:ill"] = new[]
        {
            "“I said that I'd forgiven you. I've been trying to.”", "“We never did talk about it, did we?”",
            "“I know what you're like when you've made up your mind. I was there.”", "“I am not going to bring it up. There. I have brought it up.”",
            "“You've forgotten it. I can see that you have. I wish I could.”", "“It was a small thing to you, I expect.”",
            "“I still sit where I sat that day. I don't know why.”", "“This isn't about that. It is a little about that.”",
        },
        ["ours:shame"] = new[]
        {
            "“You'll want to say something about it. Say it, and then I'll tell you what I came for.”", "“I know. I know. Everybody knows. May I sit down?”",
            "“I took it. I'd like to be able to tell you why. I have tried it several ways, and none of them is any good.”", "“They still stop talking when I come in. You didn't. I noticed that.”",
            "“I am told that people forget. I am told it by people who haven't.”", "“I'm not here about that. I thought that I should say so first, because you were looking at my hands.”",
        },
        ["theirs:well"] = new[]
        {
            "“You did me a good turn once. I keep an account of those as well.”", "“I would not have come to anybody else. You know why.”",
            "“People tell me to be careful of you. I tell them what you did.”", "“I remember how you behaved, when it would have been easy to behave worse.”",
            "“We have some history, you and I, and I like most of it.”", "“I have been wondering when I would get the chance to be useful to you.”",
            "“My house drinks your health once a year. You can probably guess the day.”", "“You will not have thought about it since. I have.”",
        },
        ["theirs:ill"] = new[]
        {
            "“Let us not pretend that we are friends. We both know what you did.”", "“I had it written down. I read it again before I came.”",
            "“You look well. I had hoped that you wouldn't.”", "“They told me that I would stop minding. It has been long enough to say that they were wrong.”",
            "“I've been very polite about it, I think. Everybody says how polite I have been.”", "“There is a matter between us still. I don't raise it. I only don't forget it.”",
            "“I have told that story at a good many dinners. You don't come out of it well.”", "“You'll excuse me if I don't sit.”",
        },
    };
}
