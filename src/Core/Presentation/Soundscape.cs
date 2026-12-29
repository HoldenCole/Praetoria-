using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// What the game sounds like, as choices for the client to play (docs/WEB_CLIENT.md, "Sound and music"). The sounds themselves are made in
/// the browser, from code (<c>js/sound.js</c>); here is only which one a moment of the game calls for, and which mood the music is in, so
/// the choosing is the same everywhere and can be tested. The cue names are the script's, and <c>tests/SoundTests.cs</c> holds the two
/// lists together. Read only; no dice.
/// </summary>
public static class Soundscape
{
    /// <summary>The interface's own: a button, a tab, a window or box opening and closing, a press that cannot be done.</summary>
    public const string Press = "press", Tab = "tab", Open = "open", Close = "close", Deny = "deny";
    /// <summary>A report arriving or opened, and an answer given to it.</summary>
    public const string Report = "report", Answer = "answer";
    /// <summary>Money: the coin of the treasury or the purse going out, and coming in.</summary>
    public const string CoinSpent = "coin-spent", CoinEarned = "coin-earned";
    /// <summary>The Senate and the law: the gavel for a vote carried or lost, the seal for a law made, a motion moved, an edict or a peace.</summary>
    public const string Carried = "carried", Lost = "lost", Seal = "seal";
    /// <summary>The year and a life: the low bell of End Year, the toll for a death, the brighter chime for a birth or a wedding.</summary>
    public const string Year = "year", Toll = "toll", Chime = "chime";
    /// <summary>War: the horn for a war declared, the drums for a battle, a volley and a ship lost in it (js/battle.js), and the stings of victory and defeat.</summary>
    public const string Horn = "horn", Drum = "drum", Volley = "volley", Burst = "burst", Victory = "victory", Defeat = "defeat";
    /// <summary>A notice in the corner (a toast).</summary>
    public const string Notify = "notify";

    /// <summary>Every cue, as js/sound.js names them.</summary>
    public static readonly string[] Cues = { Press, Tab, Open, Close, Deny, Report, Answer, CoinSpent, CoinEarned, Carried, Lost, Seal, Year, Toll, Chime, Horn, Drum, Volley, Burst, Victory, Defeat, Notify };

    /// <summary>The music's moods: the title's (and the Academy's), peace, war (lower, with a pulse) and grief (after a death).</summary>
    public const string Title = "title", Peace = "peace", War = "war", Grief = "grief";
    public static readonly string[] Moods = { Title, Peace, War, Grief };

    /// <summary>The mood the music should be in. Before a saga, and at the Academy, the title's. Grief through the year after a death in
    /// the main line (the head, the spouse, the heir, a child, a parent or a sibling: the deaths the year's moments make a card of), and
    /// once the line has ended. War while the house stands in a war. Peace otherwise. A death outweighs a war for its year: the music
    /// mourns first, and goes to war after.</summary>
    public static string Mood(World? w, ContentDatabase? content)
    {
        if (w == null || content == null) return Title;
        if (w.IsDynastyDead) return Grief;
        if (w.InAcademy) return Title;
        if (w.Protagonist is not { } head) return Peace;
        if (Mourning(w, content)) return Grief;
        return AtWar(w, head.HouseId) ? War : Peace;
    }
    /// <summary>The house stands in a war: against another house of the Reach, or a nation beyond it that is at war with it.</summary>
    public static bool AtWar(World w, string houseId) => w.EnemiesOf(houseId).Any();
    /// <summary>The year just ended took one of the main line: a death or the seat passing among its moments.</summary>
    public static bool Mourning(World w, ContentDatabase content) => YearMoments.For(w, content).Any(m => m.Kind is YearMoments.Death or YearMoments.Succession);

    /// <summary>The cue of a moment of the year, as its card opens or, for one that stands in no card, as the year turns: the toll for a
    /// death, the chime for a birth, a wedding or a coming of age, the horn for war declared, the drums for a battle or a siege, victory
    /// and defeat for what was won and lost, the gavel for a vote, a verdict or a suit, the seal for a war ended or a new reign.</summary>
    public static string ForMoment(string kind, bool bad) => kind switch
    {
        YearMoments.Succession or YearMoments.Death or YearMoments.Fallen or YearMoments.Friend or YearMoments.Knife or YearMoments.Enemy => Toll,
        YearMoments.Birth or YearMoments.Marriage or YearMoments.OfAge => Chime,
        YearMoments.War or YearMoments.PeaceBroken => Horn,
        YearMoments.Battle or YearMoments.Siege => Drum,
        YearMoments.WarWon or YearMoments.WorldWon or YearMoments.RankWon or YearMoments.Consul or YearMoments.Ambition or YearMoments.BenchLed or YearMoments.Promoted => Victory,
        YearMoments.WarLost or YearMoments.SeatLost or YearMoments.WorldLost or YearMoments.RankLost => Defeat,
        YearMoments.WarOver or YearMoments.Reign => Seal,
        YearMoments.Act or YearMoments.Election or YearMoments.Verdict or YearMoments.Suit => bad ? Lost : Carried,
        _ => bad ? Lost : Notify,
    };

    /// <summary>The cue of an act done, beside the press of its button: the horn for a war declared; the seal for a motion moved, a law
    /// enacted, an edict issued or withdrawn, a local law set, a veto, and a peace sued for or offered. Null for every other act (money
    /// moved by it is heard as the coin, by the treasury's change).</summary>
    public static string? ForAct(ICommand command) => command switch
    {
        DeclareWarCommand => Horn,
        ProposeMotionCommand or EnactLawCommand or IssueEdictCommand or WithdrawEdictCommand or SetLocalLawCommand or VetoCommand or AnswerDefianceCommand or BreakActCommand => Seal,
        SueForPeaceCommand or OfferTermsCommand => Seal,
        _ => null,
    };

    /// <summary>The coin for a change in what the house holds in credits and the head's purse together: spent or earned, nothing when it
    /// did not move.</summary>
    public static string? ForMoney(long before, long after) => after < before ? CoinSpent : after > before ? CoinEarned : null;

    /// <summary>The cue at the end of a battle fought in the battle window: victory for the field held, defeat for it lost, the drums for
    /// a withdrawal (the battle goes on elsewhere).</summary>
    public static string ForBattle(string result) => result switch { "won" => Victory, "lost" => Defeat, _ => Drum };

    /// <summary>What is heard after End Year, after its bell, each with the seconds it waits: the gavel for a vote of the house's own
    /// carried or thrown out at the year's session (its own motion, else an Act of the Senate), then the cue of the year's heaviest moment
    /// when no moment of the year stands as a card (a card plays its own as it opens).</summary>
    public static IReadOnlyList<(string Cue, double Delay)> AfterYear(World w, ContentDatabase content)
    {
        var list = new List<(string, double)>();
        if (w.IsDynastyDead || w.InAcademy || w.Protagonist == null) return list;
        string? vote = w.HasFlag("motion_passed_mine") ? Carried : w.HasFlag("motion_failed_mine") ? Lost : w.HasFlag("act_passed") ? Carried : w.HasFlag("act_failed") ? Lost : null;
        if (vote != null) list.Add((vote, 1.4));
        var moments = YearMoments.For(w, content);
        if (moments.Count > 0 && !moments.Any(m => m.Weight >= YearMoments.CardAt)) list.Add((ForMoment(moments[0].Kind, moments[0].Bad), vote != null ? 3.4 : 1.8));
        return list;
    }
}
