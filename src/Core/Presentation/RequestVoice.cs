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
                AmbitionSystem.Stake => "“Do the sums once more, and bring them back to me.”",
                AmbitionSystem.Word => "“Another year at the work, and my word will carry further.”",
                AmbitionSystem.Heir => "“The line is not settled in a morning. Give me time.”",
                AmbitionSystem.Love => bf.Length > 0 ? $"“Wait a year. If it is still {bf}, ask me again.”" : "“Wait a year, and ask me again.”",
                AmbitionSystem.Season => "“When this year's business is done. I promise you that.”",
                _ => "",
            },
            "refuse" => u.Request switch
            {
                AmbitionSystem.Command => !two && adm != null ? $"“{First(adm)} has the ships, and keeps them.”" : "“No. The ships stay as they are.”",
                AmbitionSystem.Stake => two ? "“The treasury has other calls on it. No.”" : "“I have read the sums. The answer is no.”",
                AmbitionSystem.Word => $"“Rise on your own work, {f}, or not at all.”",
                AmbitionSystem.Heir => loser != null ? $"“The law of the house stands, and so does {First(loser)}.”" : "“I will not set my hand to it. Not now.”",
                AmbitionSystem.Love => $"“A match is the house's business, {f}. Not this one.”",
                AmbitionSystem.Season => "“I cannot be spared this year, and you know why.”",
                _ => "",
            },
            "refuse_ten" => $"“Ask me for nothing for {Counted.Word(AmbitionSystem.HushYears)} years, {f}. The answer will keep.”",
            _ => "“Do not ask me again, for this or for anything.”",
        };
        if (said.Length == 0) return act.TrimEnd('.');
        string label = said + " " + act;
        return label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= LabelWords ? label : act.TrimEnd('.');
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
