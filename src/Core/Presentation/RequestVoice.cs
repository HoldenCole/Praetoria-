using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The family's asks, answered in the head's own voice (the owner's playtest of 2026-12-17: "Grant it / Not yet / Say no", five bare verbs
/// under a scene, the flat line the appeal card was rewritten for). Each answer is a line said to the one who asks, then the plain act, as
/// the appeal's verdicts are; and each no says what it leaves where it was. A line too long for a choice falls back to the plain act.
/// </summary>
public static class RequestVoice
{
    /// <summary>The most words a choice's label may run to.</summary>
    public const int LabelWords = 16;

    /// <summary>The plain act, under each answer's id.</summary>
    public static string Plain(string answer) => answer switch
    {
        "grant" => "Grant it.",
        "later" => "Not yet.",
        "refuse" => "Say no.",
        "refuse_ten" => "Not for ten years.",
        _ => "Never ask again.",
    };

    /// <summary>The answer's label: what the head says to <paramref name="c"/>, and the act. <paramref name="loser"/> is the one a grant of
    /// the succession would pass over, or null.</summary>
    public static string Label(World w, Character me, Character c, string answer, Character? loser)
    {
        var u = c.Pursuit; if (u == null) return Plain(answer).TrimEnd('.');
        string f = First(c), act = Plain(answer);
        bool two = Hash(c.Id + ":" + answer + ":" + w.Turn) % 2 == 0;
        var fleet = u.Request == AmbitionSystem.Command && w.Fleets.TryGetValue(u.RequestArg, out var fl) ? fl : null;
        var adm = fleet != null && w.Char(fleet.AdmiralId) is { Alive: true } a && a.Id != c.Id && a.Id != me.Id ? a : null;
        string bf = u.Request == AmbitionSystem.Love && w.Char(u.RequestArg) is { } t ? First(t) : "";
        string said = answer switch
        {
            "grant" => u.Request switch
            {
                AmbitionSystem.Command => two ? $"“The ships are yours, {f}. Bring them home.”" : "“You asked for a year to be judged by. Take it.”",
                AmbitionSystem.Stake => two ? "“Here is the stake. Make the books say I was right.”" : "“Found it, then. If it fails, let it fail where I can see.”",
                AmbitionSystem.Word => two ? "“I will write the letter tonight, and sign it myself.”" : "“You have done the work. I will see that it is seen.”",
                AmbitionSystem.Heir => loser != null ? $"“Send for the advocate. {First(loser)} will hear it from me.”" : "“Send for the advocate. It will be written down today.”",
                AmbitionSystem.Love => bf.Length == 0 ? "“Go on, then, with the house's leave.”" : two ? $"“Court {bf}, then, and do it well.”" : $"“If it is {bf}, then it is {bf}. Go on.”",
                AmbitionSystem.Season => two ? "“The Reach will keep a season without me.”" : "“A season, then. The rest of them can wait.”",
                _ => "",
            },
            "later" => u.Request switch
            {
                AmbitionSystem.Command => adm != null ? $"“Not this year. Serve another under {First(adm)}, then ask me again.”" : "“Not this year. Ask me again when it has turned.”",
                AmbitionSystem.Stake => two ? "“Do the sums once more, and bring them back to me.”" : "“The sums are good. The year is not. Ask me next spring.”",
                AmbitionSystem.Word => two ? "“Another year at the work, and my word will carry further.”" : "“They would say I did it for the name. Give them a year.”",
                AmbitionSystem.Heir => two ? "“The line is not settled in a morning. Give me time.”" : "“I am not dead yet. Let me think about it as if I were.”",
                AmbitionSystem.Love => bf.Length > 0 ? $"“Wait a year. If it is still {bf}, ask me again.”" : "“Wait a year, and ask me again.”",
                AmbitionSystem.Season => two ? "“When this year's business is done. I promise you that.”" : "“Next year. Write it in the book, and hold me to it.”",
                _ => "",
            },
            "refuse" => u.Request switch
            {
                AmbitionSystem.Command => !two && adm != null ? $"“{First(adm)} has the ships, and keeps them.”" : "“No. The ships stay as they are.”",
                AmbitionSystem.Stake => two ? "“The treasury has other calls on it. No.”" : "“I have read the sums. The answer is no.”",
                AmbitionSystem.Word => two ? $"“Rise on your own work, {f}, or not at all.”" : "“If I wrote it, they would only read my name.”",
                AmbitionSystem.Heir => loser != null ? $"“The law of the house stands, and so does {First(loser)}.”" : "“I will not set my hand to it. Not now.”",
                AmbitionSystem.Love => two ? $"“A match is the house's business, {f}. Not this one.”" : "“I am sorry for it. The house cannot afford them.”",
                AmbitionSystem.Season => two ? "“I cannot be spared this year, and you know why.”" : "“I would be poor company. I would be reading dispatches under the table.”",
                _ => "",
            },
            "refuse_ten" => Hush(u.Request, f, Hash(c.Id + ":ten:" + w.Turn)),
            _ => Never(u.Request, f, Hash(c.Id + ":never:" + w.Turn)),
        };
        if (said.Length == 0) return act.TrimEnd('.');
        string label = said + " " + act;
        return label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= LabelWords ? label : act.TrimEnd('.');
    }

    /// <summary>A no that is meant to last, by what was asked: the same two sentences closed every request ("family requests all share the same
    /// last two answers": the price trend, 2026-12-24).</summary>
    private static string Hush(string request, string f, uint h)
    {
        string[] lines = request switch
        {
            AmbitionSystem.Command => new[] { "“Learn to wait. It is most of what a fleet does.”", "“Ask me again when there is grey in your hair.”", $"“Ten years, {f}. Somebody has to be told no properly.”" },
            AmbitionSystem.Stake => new[] { "“I am not a bank. Come back when I am one.”", "“Earn the first of it yourself. Then we will talk.”", "“Put your sums away for ten years, and see how they age.”" },
            AmbitionSystem.Word => new[] { "“My name is not a ladder. Climb without it for a while.”", $"“Make them say your name first, {f}. It takes about ten years.”", "“I have one good word, and I am keeping it.”" },
            AmbitionSystem.Heir => new[] { "“I will not discuss my own funeral every spring.”", "“The matter is shut, and I have put the key away.”", "“Let me be alive for a while without being reminded.”" },
            AmbitionSystem.Love => new[] { "“Bring me no more names. I am tired of being the villain.”", "“Ten years, and if you still want to, you will know.”", $"“Not another match, {f}. Let the house get its breath.”" },
            AmbitionSystem.Season => new[] { "“There will be no seasons for some time. I am sorry.”", "“This house has my evenings already. Do not ask for more.”", "“I am better at work than at gardens. We both know it.”" },
            _ => Array.Empty<string>(),
        };
        return lines.Length == 0 ? $"“Ask me for nothing for {Counted.Word(AmbitionSystem.HushYears)} years, {f}.”" : lines[h % (uint)lines.Length];
    }
    /// <summary>A no for good.</summary>
    private static string Never(string request, string f, uint h)
    {
        string[] lines = request switch
        {
            AmbitionSystem.Command => new[] { "“You will not have a fleet from me. Not this one, not any.”", "“No. Stop measuring yourself for the coat.”" },
            AmbitionSystem.Stake => new[] { "“The treasury does not know your name, and will not learn it.”", "“No more ledgers after supper. I mean it.”" },
            AmbitionSystem.Word => new[] { "“I will never sign that letter. Please stop leaving me the pen.”", "“You have had every word you will get from me.”" },
            AmbitionSystem.Heir => new[] { "“It will never be you. I should have said so years ago.”", "“You may want it. You may not ask for it again.”" },
            AmbitionSystem.Love => new[] { "“Not that one, not the next one. Do not ask me again.”", $"“I will give you away to nobody, {f}. That ends it.”" },
            AmbitionSystem.Season => new[] { "“You married the chair as well as me. It does not take holidays.”", "“Do not ask me that again. It is not a kind question.”" },
            _ => new[] { "“Do not ask me again, for this or for anything.”" },
        };
        return lines[h % (uint)lines.Length];
    }

    /// <summary>What a no leaves where it was, and that the one who asked thinks the worse of you for it: the line under each refusal.</summary>
    public static string NoLeaves(World w, ContentDatabase content, Character c, Character? loser)
    {
        var u = c.Pursuit; string f = First(c);
        if (u == null) return f + " thinks the worse of you for it.";
        switch (u.Request)
        {
            case AmbitionSystem.Command:
                return w.Fleets.TryGetValue(u.RequestArg, out var fleet) ? $"{Cap(Counted.Mid(fleet.Name))} stays as it is, and {f} thinks the worse of you for it." : $"{f} thinks the worse of you for it.";
            case AmbitionSystem.Stake:
                return $"The stake stays in the treasury, and {f} thinks the worse of you for it.";
            case AmbitionSystem.Word:
                return content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) is { Length: > 0 } now
                    ? $"{f} stays {Counted.A(now)}, and thinks the worse of you for it." : $"{f} stays where {Pronoun.He(c)} {Pronoun.Is(c)}, and thinks the worse of you for it.";
            case AmbitionSystem.Heir:
                return loser != null ? $"{loser.Name} stands first still, and {f} thinks a good deal the worse of you." : $"Nothing is written down, and {f} thinks a good deal the worse of you.";
            case AmbitionSystem.Love:
                return w.Char(u.RequestArg) is { } t ? $"{f} does not court {t.Name}, and thinks the worse of you for it." : $"{f} thinks the worse of you for it.";
            case AmbitionSystem.Season:
                return $"You keep to your work, and {f} thinks the worse of you for it.";
            default:
                return $"{f} thinks the worse of you for it.";
        }
    }

    private static string First(Character c) => c.Name.Split(' ')[0];
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
}
