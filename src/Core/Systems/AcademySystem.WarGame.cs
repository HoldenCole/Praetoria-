using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>The Republic's war game (docs/ACADEMY.md, "The war game"; docs/ALIVE_PLAN.md, item 6: the science fiction reader and the
/// political player found the war game, "billed as a turning point, is one click"). Two sides of the year on the great table, over three
/// terms: drawn as the second term opens, the cadet commanding the Blue side and the year's front-runner the Red; a second named and the
/// side prepared in the second term; three engagements, two in the third term and the last in the fourth if it is needed. Each engagement
/// is math, skill and the dice: the skill of the order on each side (the commander's twice, the second's, the side's on average), whether
/// one order catches the other, and the drill, against a roll the year's dice fix. Nobody is hurt: it is the Republic's school. The year
/// remembers who won it, who stood second, and who read the other side's plan.</summary>
public sealed partial class AcademySystem
{
    /// <summary>The three orders: press the van (tactics), hold the reserve (leadership), draw them on (intrigue). The reserve takes a van
    /// that presses in the flank, a feint draws out a reserve that waits, and a van that presses breaks a feint before it is sprung.</summary>
    public const string Press = "press", Hold = "hold", DrawOn = "draw";
    public static readonly string[] Orders = { Press, Hold, DrawOn };
    /// <summary>How the side is prepared in the second term: drilled in the evenings, or the Red side's plan read.</summary>
    public const string Drill = "drill", ReadPlan = "plan";
    public const int GameDrawnTerm = 2, GameFoughtTerm = 3, Engagements = 3, ToWin = 2;
    public const int GameEven = 50, GamePerPoint = 3, GameCatch = 20, DrillEdge = 8, GameLow = 10, GameHigh = 90, DrillMarks = 2, HabitIn = 3;
    public const int PlanCaughtMost = 40, PlanCaughtLeast = 10, PlanCaughtPerIntrigue = 8;
    public const int EngagementStanding = 1, GameWonStanding = 3, GameLostStanding = 1, CaughtStanding = -3;
    public const int SecondWon = 6, SecondLost = 3, SideWon = 4, RedBeaten = -4, RedRespect = 2, RedCaught = -10;
    public const string WonWarGameFlag = "won_the_war_game", PlanCaughtFlag = "read_the_red_plan";

    /// <summary>The skill an order is fought with.</summary>
    public static string SkillOf(string order) => order switch { Press => "tactics", Hold => "leadership", _ => "intrigue" };
    /// <summary>The order that <paramref name="order"/> catches: the reserve catches a van, a feint a reserve, a van a feint.</summary>
    public static string Catches(string order) => order switch { Hold => Press, DrawOn => Hold, _ => DrawOn };
    /// <summary>An order in words: "press the van", "hold the reserve", "draw them on".</summary>
    public static string SayOrder(string order) => order switch { Press => "press the van", Hold => "hold the reserve", DrawOn => "draw them on", _ => order };
    /// <summary>The same in the past: "pressed the van".</summary>
    public static string SaidOrder(string order) => order switch { Press => "pressed the van", Hold => "held the reserve", DrawOn => "drew them on", _ => order };
    /// <summary>"first", "second", "third".</summary>
    public static string Nth(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", _ => Ordinal(n) };

    /// <summary>What a commander orders by habit: the order of the skill they are best at, the van where they are even.</summary>
    public static string Habit(Character? c)
    {
        if (c == null) return Press;
        return Orders.OrderByDescending(o => c.Skill(SkillOf(o))).ThenBy(o => Array.IndexOf(Orders, o)).First();
    }

    /// <summary>The war game is drawn as the second term opens (the Republic only): the Red side is led by the year's front-runner, and the
    /// rest of the year is dealt between the sides by score, turn and turn about from the top, so neither side has the year's best twice.
    /// The Red commander's three orders are fixed now, by habit two times in three.</summary>
    public void DrawWarGame(World w)
    {
        var a = w.Academy!; var p = w.Protagonist!;
        if (a.IsImperium || a.Game != null) return;
        var year = a.Cohort.Select(id => w.Char(id)).Where(c => c is { Alive: true }).Select(c => c!)
            .OrderByDescending(c => a.Scores.GetValueOrDefault(c.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        if (year.Count < 3) return;
        var g = new WarGame { RedLeader = year[0].Id };
        for (int i = 1; i < year.Count; i++) ((i - 1) % 4 is 0 or 3 ? g.Blue : g.Red).Add(year[i].Id);
        g.RedSecond = g.Red.Select(id => w.Char(id)!).OrderByDescending(c => c.Skill("tactics") + c.Skill("leadership") + c.Skill("intrigue")).ThenByDescending(c => a.Scores.GetValueOrDefault(c.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";
        g.RedOrders = RedPlan(a, w.Char(g.RedLeader), "plan");
        a.Game = g;
        var red = w.Char(g.RedLeader)!;
        w.Log($"The war game was drawn for the third term: {p.Name} commanded the Blue side, {red.Name} of {w.House(red.HouseId)?.Name} the Red, {g.Blue.Count} cadets a side under them.");
    }

    /// <summary>What the Red commander means to do in each engagement, fixed by the year's dice: in the first, their habit two times in three,
    /// else another order; after it, two times in three to answer the cadet's last order with the one that catches it (<see cref="Answer"/>),
    /// else their habit. A cadet who gives the same order twice is read.</summary>
    private static List<string> RedPlan(AcademyState a, Character? red, string salt)
    {
        string habit = Habit(red); var orders = new List<string>();
        for (int n = 1; n <= Engagements; n++)
        {
            uint h = Hash($"red:{salt}:{a.Salt}:{n}");
            orders.Add(n == 1 ? (h % (uint)HabitIn != 0 ? habit : Orders.Where(o => o != habit).ElementAt((int)(h / 7 % 2))) : h % (uint)HabitIn != 0 ? Answer : habit);
        }
        return orders;
    }

    /// <summary>In the Red plan: answer the cadet's last order with the one that catches it.</summary>
    public const string Answer = "answer";
    /// <summary>The order that catches <paramref name="order"/>.</summary>
    public static string CatcherOf(string order) => Orders.First(o => Catches(o) == order);

    /// <summary>What the Red commander orders in engagement <paramref name="n"/>: the plan's order, or the one that catches the cadet's last.</summary>
    public static string RedOrderAt(World w, WarGame g, int n)
    {
        string plan = n >= 1 && n <= g.RedOrders.Count ? g.RedOrders[n - 1] : Habit(w.Char(g.RedLeader));
        return plan == Answer ? (g.Rounds.Count >= n - 1 && n >= 2 ? CatcherOf(g.Rounds[n - 2].Order) : Habit(w.Char(g.RedLeader))) : plan;
    }

    /// <summary>The Blue side's second: the one named, else the side's best at the table.</summary>
    public static string SecondOf(World w, WarGame g) => g.Second.Length > 0 ? g.Second
        : g.Blue.Select(id => w.Char(id)).Where(c => c is { Alive: true }).Select(c => c!).OrderByDescending(c => c.Skill("tactics") + c.Skill("leadership") + c.Skill("intrigue"))
            .ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault()?.Id ?? "";

    /// <summary>A side's weight in an order: its commander's skill twice, its second's, and the side's on average.</summary>
    public static int SideIn(World w, Character? leader, string second, IEnumerable<string> side, string order)
    {
        string skill = SkillOf(order);
        var all = side.Select(id => w.Char(id)).Where(c => c is { Alive: true }).Select(c => c!.Skill(skill)).ToList();
        return 2 * (leader?.Skill(skill) ?? 0) + (w.Char(second)?.Skill(skill) ?? 0) + (all.Count == 0 ? 0 : (int)Math.Round(all.Average()));
    }

    /// <summary>The Red side's order in an engagement, as the cadet knows it: its plan where it was read and not found out, else unknown ("").</summary>
    public static string RedKnown(World w, WarGame g, int n) => g.Prep == ReadPlan && !g.Caught && n >= 1 && n <= g.RedOrders.Count && n <= g.Rounds.Count + 1 ? RedOrderAt(w, g, n) : "";

    /// <summary>What the Red commander will most likely order in engagement <paramref name="n"/>, as the cadet can read it: the habit in the
    /// first, the order that catches the cadet's last after it.</summary>
    public static string RedLikely(World w, WarGame g, int n) => n >= 2 && g.Rounds.Count >= n - 1 ? CatcherOf(g.Rounds[n - 2].Order) : Habit(w.Char(g.RedLeader));

    /// <summary>The odds, in the hundred, that the cadet's order wins an engagement against the Red order: even, three a point of the sides'
    /// weight between them, twenty either way where one order catches the other, eight for a side drilled, held between ten and ninety. With
    /// <paramref name="red"/> "" the catch is left out and the Red side is weighed in <paramref name="likely"/>: the odds as the cadet can
    /// reckon them without the Red plan.</summary>
    public static int GameOdds(World w, string order, string red, string likely = "")
    {
        var a = w.Academy!; var g = a.Game!; var p = w.Protagonist!;
        int blue = SideIn(w, p, SecondOf(w, g), g.Blue, order);
        int them = SideIn(w, w.Char(g.RedLeader), g.RedSecond, g.Red, red.Length > 0 ? red : likely.Length > 0 ? likely : Habit(w.Char(g.RedLeader)));
        int odds = GameEven + GamePerPoint * (blue - them) + (g.Prep == Drill ? DrillEdge : 0);
        if (red.Length > 0) odds += Catches(order) == red ? GameCatch : Catches(red) == order ? -GameCatch : 0;
        return Math.Clamp(odds, GameLow, GameHigh);
    }

    /// <summary>Which engagement may be fought now: the first and second in the third term, the third in the fourth where neither side has
    /// two; 0 when none (not yet, over, or this term's are fought).</summary>
    public static int NextEngagement(AcademyState a)
    {
        var g = a.Game; if (g == null || g.Over || a.IsImperium) return 0;
        int n = g.Rounds.Count + 1;
        return a.Term == GameFoughtTerm && n <= 2 ? n : a.Term == GameFoughtTerm + 1 && n == 3 ? 3 : 0;
    }

    /// <summary>Fight the next engagement with <paramref name="order"/>: the odds as they stand against the Red order, a roll of the year's
    /// dice, a point of standing for an engagement won, and the war game decided when a side has two.</summary>
    public static void Engage(World w, string order, bool byUmpires = false)
    {
        var a = w.Academy!; var g = a.Game; var p = w.Protagonist!; int n = NextEngagement(a);
        if (g == null || n == 0 || !Orders.Contains(order)) return;
        string red = RedOrderAt(w, g, n);
        int odds = GameOdds(w, order, red), roll = (int)(Hash($"engage:{a.Salt}:{n}") / 7 % 100);
        var r = new WarGameRound { N = n, Order = order, RedOrder = red, Odds = odds, Roll = roll, Won = roll < odds, ByUmpires = byUmpires };
        g.Rounds.Add(r);
        if (r.Won) w.WorldCounters[StandingKey] = w.Counter(StandingKey) + EngagementStanding;
        var rc = w.Char(g.RedLeader);
        w.Log($"The war game, the {Nth(n)} engagement: {(byUmpires ? $"with no order from {p.Name}, the umpires held the Blue reserve" : $"{p.Name} {SaidOrder(order)}")}, {rc?.Name ?? "the Red side"} {SaidOrder(red)}"
              + $"{(Catches(order) == red ? ", and the Blue order caught the Red" : Catches(red) == order ? ", and the Red order caught the Blue" : "")}. At {odds} in the hundred, the Blue side {(r.Won ? "won it" : "lost it")}.");
        if (g.BlueWins >= ToWin || g.RedWins >= ToWin) Decide(w);
    }

    /// <summary>A side has two engagements: the war game is decided. The winning commander is remembered for it (a laurel), the cadet's
    /// standing moves by the result, and the year's regard by what was done with them: the second and the side who won with you, the Red
    /// commander beaten or the winner who thinks better of a fair fight.</summary>
    private static void Decide(World w)
    {
        var a = w.Academy!; var g = a.Game!; var p = w.Protagonist!; var red = w.Char(g.RedLeader); var second = w.Char(SecondOf(w, g));
        bool won = g.BlueWins >= ToWin; g.Result = won ? "won" : "lost";
        if (g.Second.Length == 0 && second != null) g.Second = second.Id;
        string score = $"{Math.Max(g.BlueWins, g.RedWins)} engagements to {Math.Min(g.BlueWins, g.RedWins)}";
        w.WorldCounters[StandingKey] = w.Counter(StandingKey) + (won ? GameWonStanding : GameLostStanding);
        if (won)
        {
            p.Flags.Add(WonWarGameFlag);
            LifeSystem.Note(w, p, "laurel", $"Won the war game of the Academy, commanding the Blue side against {red?.Name ?? "the Red"}, {score}.");
            if (second != null) RegardBook.Move(w, second, p, SecondWon, RegardBook.Academy, deed: $"You won the war game with {Pronoun.Him(second)} as your second");
            foreach (var c in g.Blue.Where(id => id != second?.Id).Select(id => w.Char(id)).Where(c => c is { Alive: true })) RegardBook.Move(w, c, p, SideWon, RegardBook.Academy, deed: "You led the Blue side, theirs, to win the war game");
            if (red != null && !g.Caught) RegardBook.Move(w, red, p, RedBeaten, RegardBook.Academy, deed: "You beat them at the war game");
            w.Log($"The war game was the Blue side's, {score}. The year would remember that {p.Name} commanded it.");
        }
        else
        {
            if (red != null) red.Flags.Add(WonWarGameFlag);
            LifeSystem.Note(w, p, "passed", $"Commanded the Blue side at the Academy's war game and lost it to {red?.Name ?? "the Red"}, {score}.");
            if (second != null) RegardBook.Move(w, second, p, SecondLost, RegardBook.Academy, deed: $"You lost the war game with {Pronoun.Him(second)} as your second, and stood by {Pronoun.Him(second)}");
            if (red != null && !g.Caught) RegardBook.Move(w, red, p, RedRespect, RegardBook.Academy, deed: "You fought them fairly at the war game and lost");
            w.Log($"The war game was the Red side's, {score}. {red?.Name ?? "Its commander"} would be remembered for it.");
        }
    }

    /// <summary>The second term closes: the preparation is paid for and the second named. A side drilled cost its commander the evenings
    /// (<see cref="DrillMarks"/> fewer marks, taken in <see cref="EndTerm"/>); a plan read is found out by the umpires 40 times in the hundred,
    /// less for a cadet versed in intrigue, and then costs standing and the Red commander's regard, and the Red side draws a new plan.</summary>
    private static void PrepareWarGame(World w)
    {
        var a = w.Academy!; var g = a.Game; var p = w.Protagonist!;
        if (g == null || a.Term != GameDrawnTerm || g.Readied) return;
        g.Readied = true;
        var red = w.Char(g.RedLeader);
        if (g.Prep == ReadPlan)
        {
            int chance = PlanCaughtChance(p);
            if (Hash($"caught:{a.Salt}") / 7 % 100 < (uint)chance)
            {
                g.Caught = true; p.Flags.Add(PlanCaughtFlag);
                w.WorldCounters[StandingKey] = w.Counter(StandingKey) + CaughtStanding;
                if (red != null) RegardBook.Move(w, red, p, RedCaught, RegardBook.Academy, deed: "You had their side's plan read before the war game, and the umpires heard of it");
                g.RedOrders = RedPlan(a, red, "replan");
                w.Log($"The umpires hear that {p.Name} had the Red side's plan read. {red?.Name ?? "The Red commander"} was told, and the Red side draws a new one.");
            }
            else w.Log($"{p.Name} had the Red side's plan: what {red?.Name ?? "its commander"} would order in each engagement.");
        }
        else if (g.Prep == Drill) w.Log($"{p.Name} drilled the Blue side on the table in the evenings, at the cost of {DrillMarks} marks of the term's reading.");
        if (g.Second.Length == 0 && SecondOf(w, g) is { Length: > 0 } s) { g.Second = s; w.Log($"The umpires name {w.Char(s)?.Name} the Blue side's second, as its best at the table."); }
    }

    /// <summary>The chance in the hundred that the umpires hear of a plan read: forty, eight less a point of intrigue, never under ten.</summary>
    public static int PlanCaughtChance(Character p) => Math.Clamp(PlanCaughtMost - PlanCaughtPerIntrigue * p.Skill("intrigue"), PlanCaughtLeast, PlanCaughtMost);

    /// <summary>A term of the war game closes: the second term's preparation, and an engagement the cadet left unordered is fought with the
    /// reserve held, as the umpires order it.</summary>
    private static void WarGameTermEnds(World w)
    {
        var a = w.Academy!; if (a.IsImperium || a.Game == null) return;
        if (a.Term == GameDrawnTerm) PrepareWarGame(w);
        while (NextEngagement(a) > 0) Engage(w, Hold, byUmpires: true);
    }
}
