using System.Globalization;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// A question the game is waiting on (docs/EVENTS.md, "Answers the game waits on"; the review against Steam, item 7): something the world
/// holds until the head answers it, or until its time runs out: a house that asks you to step down, a suitor's offer, kin who ask your leave
/// to marry, a suit or a charge awaiting a plea, someone at the door, a request of kin, the Senate's triumph, a peace that waits on you, a
/// venture offered. It stands in the year's reports like a report, with its deadline said plainly; its answers are the commands the windows
/// use (<see cref="QuestionAnswer.Command"/>), so an answer given in the report or in the window is the same act. Built from the world as it
/// stands (<see cref="Questions.Of"/>), so a save and an undo carry it with the world; read only.
/// </summary>
public sealed class Question
{
    /// <summary>The kind and the thing it is about ("seat:demand_3"): one question a thing, in a year.</summary>
    public string Key { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    /// <summary>What the game adds under the prose: the figures the answer turns on.</summary>
    public string Facts { get; init; } = "";
    /// <summary>The painting it opens on (img/scenes).</summary>
    public string Scene { get; init; } = "audience";
    /// <summary>The last year it can be answered in.</summary>
    public int Due { get; init; }
    /// <summary>What comes of leaving it unanswered.</summary>
    public string Lapse { get; init; } = "";
    /// <summary>Who it is about, by the part they play, the other party first: the event window stands them in the painting.</summary>
    public IReadOnlyDictionary<string, string> Cast { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<QuestionAnswer> Answers { get; set; } = Array.Empty<QuestionAnswer>();
    /// <summary>Where it is answered in full ("dynasty:marriages"), and how a link there is worded.</summary>
    public string Go { get; init; } = "";
    public string GoSays { get; init; } = "";
    /// <summary>The kind of yearly chore it is, when it may be kept "every year as last year" (a hearing, the accounts, the works, the
    /// praetor's case): the event window offers the switch (persona playtest round 1, H-03). Empty for anything else.</summary>
    public string Standing { get; init; } = "";

    /// <summary>The deadline, said plainly: "Answer by the end of the year", "Answer by the end of year 34".</summary>
    public static string DueSays(int due, int turn) => due <= turn ? "Answer by the end of the year" : "Answer by the end of year " + due.ToString(CultureInfo.InvariantCulture);
}

/// <summary>One answer to a question: the command it carries out (null for an answer that only lets the thing lie, as letting an offer pass),
/// why it is not open now (null when it is), what it does as chip items, its tooltip in words, and a warning to read before it is given.</summary>
public sealed record QuestionAnswer(string Id, string Label, ICommand? Command, string? Refusal, IReadOnlyList<StakeItem> Items, string Says = "", string? Warn = null);

/// <summary>The questions the game is waiting on for the player's house, gathered from the world as it stands.</summary>
public static class Questions
{
    public const string Seat = "seat", Suitor = "suitor", Leave = "leave", Suit = "suit", Charge = "charge", Door = "door", Request = "request", Triumph = "triumph", Peace = "peace", Venture = "venture",
        Bench = "bench", Office = "office", Recall = "recall", Powerful = "powerful", CivilWar = "civil_war", PeaceSay = "peace_say", Battle = "battle", Landing = "landing",
        Pact = "pact", Scheme = "scheme", Slight = "slight", Advice = "throne_advice", Evening = "evening", Favour = "favour", Naming = "naming", CalledOut = "called_out", Agent = "agent";
    /// <summary>What an answer's id begins with when it is a child's name the player wrote.</summary>
    public const string OwnName = "own:";
    /// <summary>The kinds, in the order the year's list shows them: what is war first.</summary>
    public static readonly string[] Kinds = { Battle, Landing, CivilWar, Recall, Pact, Powerful, Seat, Suit, Charge, Scheme, CalledOut, Slight, Agent, Favour, Bench, Office, Naming, Suitor, Evening, Leave, Request, Door, Triumph, Advice, PeaceSay, Peace, Venture };
    /// <summary>The answer that lets a thing lie with no command (an offer let pass).</summary>
    public const string LetItLie = "let_it_lie";
    private static readonly IRng NoRng = new SplitMix64Rng(0);

    /// <summary>Every question waiting on the player's house now, in the order of <see cref="Kinds"/>. None at the Academy or once the line
    /// has ended.</summary>
    public static List<Question> Of(TurnController tc, ContentDatabase content)
    {
        var list = new List<Question>(); var w = tc.World;
        if (w.InAcademy || w.IsDynastyDead || w.Protagonist is not { Alive: true } me || w.House(me.HouseId) is not { } house) return list;
        var ctx = new CommandContext(w, NoRng);
        Battles(w, tc, ctx, me, house, list);
        Landings(w, tc, ctx, me, house, list);   // a storm of a besieged world, by the house or against it (docs/GROUND.md)
        TakeASide(w, tc, ctx, me, house, list);
        Recalls(w, tc, ctx, me, house, list);
        PactCalls(w, ctx, me, house, list);   // the house in pact with yours attacked (round 2, E-11)
        PowerfulCharges(w, tc, content.Offices, ctx, me, house, list);
        Seats(w, tc, content, ctx, me, house, list);
        Docket(w, content, ctx, me, house, list);
        SchemesFound(w, ctx, me, house, list);   // another house's agents found out against yours (round 2, E-04)
        AnAgent(w, ctx, me, house, list);   // the agents of a scheme want to know what to do (SchemeSteps)
        ACall(w, ctx, me, house, list);   // somebody has called you out (DuelCalls; docs/MILITARY.md, "Blade to blade")
        Slights(w, ctx, me, house, list);   // a slight from another house, to be answered (docs/ALIVE_PLAN.md, item 1)
        FavoursCalled(w, tc, ctx, me, house, list);   // a favour you owe, called in for coin
        Benches(w, content, ctx, me, list);
        Suitors(w, ctx, me, house, list);
        ANaming(w, content, ctx, me, house, list);   // a child of yours, and no name yet that you chose (NamingSystem)
        AnEvening(w, ctx, me, list);   // time spent with the one you court or married, as a scene (Evenings; docs/MARRIAGE.md)
        Leaves(w, ctx, me, house, list);
        Requests(w, tc, content, ctx, me, house, list);
        AtTheDoor(w, ctx, me, house, list);
        Triumphs(w, tc, ctx, me, list);
        Advices(w, tc, ctx, me, list);
        PeaceSays(w, tc, content, ctx, me, house, list);
        PeaceAbroad(w, tc, ctx, me, house, list);
        Ventures(w, tc, content, ctx, me, house, list);
        return list.GroupBy(q => q.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();   // one question a thing
    }

    // ---------------- a battle joined: fight it by hand, or leave it to the admiral (docs/MILITARY.md, "A battle in three rounds") ----------------
    private static void Battles(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var b in w.Joined.Where(b => b.HandOf == house.Id).OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            var mine = b.Side(house.Id); var theirs = b.Other(house.Id); string foe = Systems.FleetSystem.NameOf(w, theirs), who = LeaveTo(w, mine); bool led = Led(w, mine);
            int chance = mine == b.Attacker ? b.Chance : 100 - b.Chance;
            var leave = new LeaveToAdmiralCommand(me.Id, b.Id, tc.Fleets);
            string fought = b.Rounds.Count == 0 ? "" : $" {Cap(Counted.Word(b.Rounds.Count))} of the {Counted.Word(b.Length)} rounds {(b.Rounds.Count == 1 ? "is" : "are")} fought.";
            list.Add(new Question
            {
                Key = Battle + ":" + b.Id, Kind = Battle, Title = "Battle at " + b.Place, Scene = "battle", Due = w.Turn,
                Body = BattleSignal(w, me, b, mine, theirs, foe) + fought,
                Facts = $"Your {Counted.Hulls(mine.Left)} against {Counted.Mid(Counted.Whose(foe))} {theirs.Left}. Before a shot was fired the staff gave you {chance} in 100.",
                Lapse = b.Carried ? $"It has waited a year already: left unfought again, {who} {(led ? "fights" : "fight")} it as this year ends."
                    : $"Left unfought, it waits through the turn of the year, the fleets holding where they lie; left a second year, {who} {(led ? "fights" : "fight")} it.",
                Cast = Roles(("their_admiral", theirs.CommanderId.Length > 0 ? theirs.CommanderId : null), ("our_admiral", mine.CommanderId.Length > 0 ? mine.CommanderId : null)),
                Go = "battle:" + b.Id, GoSays = "Fight it yourself, in the battle window",
                Answers = new[]
                {
                    new QuestionAnswer("leave", w.Char(mine.CommanderId) is { } ours && ours.Id != me.Id ? $"“Fight it as you see fit, {First(ours)}.” Leave it to the admiral." : $"“Fight it as you see fit.” Leave it to {who}.", leave, leave.Refusal(ctx), Array.Empty<StakeItem>(), Cap(who) + (led ? " fights" : " fight") + " the rounds that are left, at once."),
                },
            });
        }
    }

    // ---------------- a landing drawn up: lead it, or leave it to whoever is named to (docs/GROUND.md, "A landing in the war") ----------------
    private static void Landings(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var l in w.Landings.Where(l => l.HandOf == house.Id).OrderBy(l => l.Id, StringComparer.Ordinal))
        {
            var leave = new LeaveLandingCommand(me.Id, l.Id, tc.Fleets); string who = LandingProse.LeaveTo(w, l); int chance = LandingProse.Mine(w, l), ours = l.Of(l.Mine).Count, theirs = l.Of(1 - l.Mine).Count; var lead = w.Char(l.Leads[l.Mine]); bool other = lead != null && lead.Id != me.Id;
            var answers = new List<QuestionAnswer> { new("leave", other ? $"“You know the ground, {First(lead!)}. It is yours.” Leave it to them." : $"“Get on with it.” Leave it to {who}.", leave, leave.Refusal(ctx), Array.Empty<StakeItem>(), Cap(who) + " fights it out at once.") };
            if (l.Mine == 0) { var off = new CallOffLandingCommand(me.Id, l.Id, tc.Fleets); answers.Add(new("off", "“Not today. Bring them back up.” Call the landing off.", off, off.Refusal(ctx), Array.Empty<StakeItem>(), $"The companies go back aboard, and the {l.Manpower} manpower with them. The siege goes on.")); }
            list.Add(new Question
            {
                Key = Landing + ":" + l.Id, Kind = Landing, Title = "The landing at " + l.Place, Scene = "battle-2", Due = w.Turn, Body = LandingProse.Body(w, l),
                Facts = $"Your {Counted.Word(ours)} companies against {Counted.Word(theirs)}. The staff gives you {chance} in 100.", Lapse = $"Left alone, {who} fights it as this year ends.",
                Cast = Roles(("their_captain", l.Leads[1 - l.Mine].Length > 0 ? l.Leads[1 - l.Mine] : null), ("our_captain", other ? lead!.Id : null)), Go = "landing:" + l.Id, GoSays = "Go down to the landing", Answers = answers.ToArray(),
            });
        }
    }

    /// <summary>Whether somebody other than the head commands the side.</summary>
    public static bool Led(World w, BattleSide mine) => mine.CaptainName.Length > 0 || w.Char(mine.CommanderId) is { Alive: true } c && c.Id != w.ProtagonistId;
    /// <summary>Who fights a battle the player will not: the admiral, or, where the head commands the fleet, its captains ("your admiral"
    /// was the player: the tutorial's proof, finding 4).</summary>
    public static string LeaveTo(World w, BattleSide mine) => Led(w, mine) ? "the admiral" : "the captains";

    /// <summary>A battle joined, as the signal that brings it (the owner's playtest of 2026-12-17: "Fight it yourself ... or leave it to the
    /// admiral", a line that told you what to do): your admiral's words from the flag, who has the enemy's, and how the lines stand.</summary>
    private static string BattleSignal(World w, Character me, JoinedBattle b, BattleSide mine, BattleSide theirs, string foe)
    {
        var ours = w.Char(mine.CommanderId) is { Alive: true } o && o.Id != me.Id ? o : null; var their = w.Char(theirs.CommanderId) is { Alive: true } t ? t : null;
        string them = their != null ? $"{their.Name} commands them." : theirs.HouseId == PirateSystem.HouseId ? "They fly no flag at all." : "Nobody has told us who commands them.";
        bool more = theirs.Left > mine.Left, even = theirs.Left == mine.Left;
        string count = even ? "line for line with ours" : more ? $"{Counted.Word(theirs.Left - mine.Left)} more than we have" : $"{Counted.Word(mine.Left - theirs.Left)} fewer than we have";
        if (ours == null)
            return $"Your captains are drawn up at {b.Place}, and {Counted.Mid(Counted.Whose(foe))} ships are in sight: {Counted.Hulls(theirs.Left)}, {(even ? "line for line with yours" : more ? $"{Counted.Word(theirs.Left - mine.Left)} more than yours" : $"{Counted.Word(mine.Left - theirs.Left)} fewer than yours")}. {them} Every bridge in the line is waiting on your word.";
        string said = Told(w, "signal", b.Id,
            $"“Enemy in sight. {Cap(Counted.Hulls(theirs.Left))}, {count}. I can engage at your word, or on my own judgement.”",
            $"“They have come out to fight. {Cap(Counted.Hulls(theirs.Left))}, {count}. Say how you want it done, and it will be.”",
            $"“We have them in sight, and they have us. {Cap(Counted.Hulls(theirs.Left))}, {count}. Your orders.”",
            $"“{Cap(Counted.Hulls(theirs.Left))}, {count}. I counted them twice. The crews have been fed, and I have told them the truth.”",
            $"“They are forming line. {Cap(Counted.Hulls(theirs.Left))}, {count}. I would not leave it long.”",
            $"“{Cap(Counted.Hulls(theirs.Left))}, {count}. It is very quiet here. Somebody on the lower deck is singing, and I have not stopped them.”",
            $"“They have seen us, and have not turned away. {Cap(Counted.Hulls(theirs.Left))}, {count}. I take that to be an answer.”",
            $"“{Cap(Counted.Hulls(theirs.Left))}, {count}. I know their second ship. I served on her. I should like you to tell me what to do.”");
        return $"A runner brings {Counted.Whose(ours.Name)} signal from {b.Place}, where your fleet and {Counted.Mid(Counted.Whose(foe))} are joined. {said} {them}";
    }

    // ---------------- another house has crossed the line: declare, or stand aside ----------------
    private static void TakeASide(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        var cw = w.CivilWar; if (cw == null || cw.HouseId == house.Id || cw.Declared.ContainsKey(house.Id)) return;
        if (w.Turn > cw.Since + 1) return;   // asked as the war opens and the year after; standing aside after that is the panel's to change
        var g = w.Char(cw.GeneralId); var gHouse = w.House(cw.HouseId); if (gHouse == null) return;
        string gName = g?.Name ?? "the general", gh = gHouse.Name;
        var forGeneral = new CaesarCommand(me.Id, CaesarCommand.Join, CaesarSystem.General, tc.Caesar); var forSenate = new CaesarCommand(me.Id, CaesarCommand.Join, CaesarSystem.Senate, tc.Caesar);
        if (forGeneral.Refusal(ctx) != null && forSenate.Refusal(ctx) != null) return;
        int mine = FleetSystem.StrengthOf(w, house.Id);
        int withG = cw.With.Prepend(cw.HouseId).Distinct().Sum(id => FleetSystem.StrengthOf(w, id)), againstG = cw.Against.Distinct().Sum(id => FleetSystem.StrengthOf(w, id));
        var gHead = Economy.HeadOf(w, gHouse); var sword = cw.SwordHouseId.Length > 0 ? w.House(cw.SwordHouseId) : null;
        var forGItems = new List<StakeItem>(); if (gHead != null) forGItems.Add(Regard(w, gHead, me, 20)); if (mine > 0 && sword != null) forGItems.Add(War(sword));
        var forSItems = new List<StakeItem>(); if (gHead != null) forSItems.Add(Regard(w, gHead, me, -20)); if (mine > 0) forSItems.Add(War(gHouse)); if (sword == null) forSItems.Add(Legitimacy(house, 2));
        list.Add(new Question
        {
            Key = CivilWar + ":" + cw.Since.ToString(CultureInfo.InvariantCulture), Kind = CivilWar, Title = gName + " Marches on the Capital", Scene = "unrest", Due = w.Turn,
            Body = $"{gName} of {gh} has marched on the capital, and the Republic is at war with itself. The news came by night, from a courier who had ridden straight from the city: {gName}'s ships are in the capital's sky, and the Senate sits behind barred doors. Every house declares for {(g != null ? Pronoun.Him(g) : "the general")}, declares for the Senate, or stands aside, and is remembered for it when it ends.\n"
                 + (mine > 0 ? $"Declare, and your {Counted.Hulls(mine)} fight on that side." : "Your house has no fleet to send: a declaration is a name on one side, and the other side remembers it.")
                 + (sword != null ? $" The Senate has given its war to {sword.Name}." : " Nobody has taken up the Senate's war yet: the first house to declare for it is given the Reach's own fleet."),
            Facts = $"With {gName}: {Counted.Hulls(withG)}. For the Senate: {Counted.Hulls(againstG)}. Yours: {Counted.Hulls(mine)}.",
            Lapse = "Left unanswered, your house stands aside, and is remembered for that when the war ends. You may still declare, on the general's panel in Military.",
            Cast = Roles(("crosses_the_line", g?.Id), ("the_senates_sword", sword != null ? Economy.HeadOf(w, sword)?.Id : null)),
            Go = "military:general", GoSays = "See the civil war, in Military",
            Answers = new[]
            {
                new QuestionAnswer("for_the_general", Voiced(g != null ? $"“{First(g)} has the right of it. We stand with {Him(g)}.”" : "“The general has the right of it.”", "Declare for " + gName + "."), forGeneral, forGeneral.Refusal(ctx), forGItems, $"Your house stands with {gName}: if {(g != null ? Pronoun.He(g) : "the general")} takes the capital, it is remembered; if {(g != null ? Pronoun.He(g) : "the general")} falls, so is that."),
                new QuestionAnswer("for_the_senate", "“The Republic stands, or nothing does.” Declare for the Senate.", forSenate, forSenate.Refusal(ctx), forSItems, sword == null ? "Your house stands for the Republic, and is given its war and the Reach's own fleet." : $"Your house stands for the Republic, beside {sword.Name}."),
                new QuestionAnswer(LetItLie, "“Let them settle it between them.” Stand aside.", null, null, Array.Empty<StakeItem>(), "Your house waits to see who wins. Neither side will thank you for it."),
            },
        });
    }

    // ---------------- the Senate recalls the house's general ----------------
    private static void Recalls(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (w.IsImperium || CaesarSystem.Marching(w, house.Id)) return;   // no order recalls a general who has crossed the line (round 2, F-11)
        foreach (var r in w.Recalls.Where(x => x.HouseId == house.Id).OrderBy(x => x.CharacterId, StringComparer.Ordinal))
        {
            var g = w.Char(r.CharacterId); if (g is not { Alive: true }) continue;
            bool self = g.Id == me.Id; string who = self ? "you" : g.Name;
            var obey = new CaesarCommand(me.Id, CaesarCommand.Obey, string.Empty, tc.Caesar); var cross = new CaesarCommand(me.Id, CaesarCommand.Cross, string.Empty, tc.Caesar);
            // the hulls the general commands, as the general's card counts them, and those whose crews would follow a march: the march's own
            // count, said beside its threshold (round 3, the war gamer's 23: "Your 2 hulls would be left without an admiral", commanding more)
            int hulls = w.Fleets.Values.Where(f => f.AdmiralId == g.Id || (f.AdmiralId.Length == 0 && FleetSystem.Commander(w, f)?.Id == g.Id)).Sum(f => f.Strength), devoted = CaesarSystem.DevotedHulls(w, g);
            var obeyItems = new List<StakeItem> { Legitimacy(house, 4), new("barred", "padlock", -CaesarSystem.BarredYears, Counted.Years(CaesarSystem.BarredYears), (self ? "You hold" : g.Name + " holds") + " no command for " + Counted.Years(CaesarSystem.BarredYears), false) };
            if (!self && CourtshipSystem.Wilful(g)) obeyItems.Add(Regard(w, g, me, -15));
            list.Add(new Question
            {
                Key = Recall + ":" + g.Id, Kind = Recall, Title = self ? "The Senate Orders You Home" : "The Senate Recalls " + g.Name, Scene = "senate", Due = r.Deadline,
                Body = $"The Senate has ordered {who} to lay down the command and come home. An officer of the Senate brought the order in person, and stood while it was read.{(hulls > 0 ? $" The {Counted.Hulls(hulls)} {(self ? "you command" : Pronoun.He(g) + " " + (Pronoun.Is(g) == "is" ? "commands" : "command"))} would be left without an admiral; the crews of {(devoted == 0 ? "none" : devoted == hulls ? "all of them" : Counted.Hulls(devoted))} would follow {(self ? "you" : Pronoun.Him(g))} against the Senate, and a march takes {CaesarSystem.MarchHulls}." : "")}\n"
                     + (self ? "Come home, and the house is seen to keep the law, though you may hold no command for " + Counted.Years(CaesarSystem.BarredYears) + "."
                             : CourtshipSystem.Wilful(g) ? g.Name + " has not come home, and is waiting to hear what you will do. Order " + Pronoun.Him(g) + " home, and the house is seen to keep the law." : g.Name + " keeps the law, and will come home unless the house takes up arms against the Senate first.")
                     + " Or the house takes up arms against the Senate and marches on the capital.",
                Facts = CaesarSystem.Sway(w, g) is var sway && sway > 0 ? $"{(self ? "Your" : Pronoun.HisCap(g))} sway with the crews and the city is {sway}." : "",
                Lapse = $"Left unanswered by the end of {YearSays(r.Deadline, w.Turn)}, the Senate's officers take the command, and the house loses 6 legitimacy for it.",
                Cast = Roles(("recalled", self ? null : g.Id)), Go = "military:general", GoSays = "See the general, in Military",
                Answers = new[]
                {
                    new QuestionAnswer("obey", self ? "“I will come home. The law is the law.” Come home." : Voiced($"“Tell {First(g)} to come home. The law is the law.”", "Order " + Pronoun.Him(g) + " home."), obey, obey.Refusal(ctx), obeyItems, "The command is laid down and the general comes home, as the Senate ordered."),
                    new QuestionAnswer("cross", "“If the Senate wants the command, let it come and take it.” March on the capital.", cross, cross.Refusal(ctx), new[] { new StakeItem("war", "eagle-emblem", 0, "Civil war", "A civil war for the Republic", false) },
                        "A civil war. The houses declare for you, for the Senate, or stand aside. Hold the capital's orbit for two years or break the Senate's fleets and the Republic ends with your house on the throne. Lose, and the general dies and the house is ruined for a generation.",
                        Warn: "This cannot be taken back: it is war with the Senate"),
                },
            });
        }
    }

    // ---------------- the house in pact with yours is attacked (docs/MILITARY.md, "Pacts between houses"; round 2, E-11) ----------------
    private static void PactCalls(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (HousePacts.Call(w) is not { } p) return;
        var defender = w.House(p.CallDefender); var aggressor = w.House(p.CallAggressor); if (defender == null || aggressor == null) return;
        var defHead = Economy.HeadOf(w, defender); var join = new PactCommand(me.Id, PactCommand.Join, p.Id); var refuse = new PactCommand(me.Id, PactCommand.Refuse, p.Id);
        int ours = FleetSystem.StrengthOf(w, house.Id), theirs = FleetSystem.StrengthOf(w, aggressor.Id), friend = FleetSystem.StrengthOf(w, defender.Id);
        list.Add(new Question
        {
            Key = Pact + ":" + p.Id, Kind = Pact, Title = defender.Name + " Calls on the Pact", Scene = "audience", Due = p.CallTurn + 1,
            // the call as it comes, from whom and in what words (the owner's playtest of 2026-12-17: a card that said what each answer did, and
            // nobody of the house that called said a word)
            Body = $"{aggressor.Name} is at war with {defender.Name}, and {defender.Name} calls on the pact your houses made in year {p.Since}: when either is attacked, the other joins the war.\n"
                 + PactCalled(p, defHead, defender, theirs, friend),
            Facts = $"{aggressor.Name} has about {Counted.Hulls(theirs)}; {defender.Name} has {Counted.Hulls(friend)}, and your house {Counted.Hulls(ours)}. The pact runs to year {p.Until}.",
            Lapse = $"Left unanswered by the end of {YearSays(p.CallTurn + 1, w.Turn)}, it is a refusal: the pact is broken, and the head of {defender.Name} thinks {-HousePacts.RefusedRegard} worse of you.",
            Cast = Roles(("ally", defHead?.Id), ("enemy", Economy.HeadOf(w, aggressor)?.Id)), Go = "military", GoSays = "See the wars, in Military",
            Answers = new[]
            {
                new QuestionAnswer("join", "“We signed it. We keep it.” Keep the pact.", join, join.Refusal(ctx), new[] { War(aggressor) }, $"Your house is at war with {aggressor.Name}, for {defender.Name}.", Warn: "This is war"),
                new QuestionAnswer("refuse", defHead != null ? $"“Tell {First(defHead)} we cannot, and that I am sorry.” Refuse the call." : "“Tell them we cannot, and that I am sorry.” Refuse the call.", refuse, refuse.Refusal(ctx), defHead != null ? new[] { Regard(w, defHead, me, HousePacts.RefusedRegard) } : Array.Empty<StakeItem>(), $"The pact is broken, and {defender.Name} remembers it."),
            },
        });
    }

    /// <summary>How an ally calls on the pact: by a letter come fast, a captain sent straight from the yards, or the head in person; and what
    /// is said turns on whether they are outnumbered.</summary>
    private static string PactCalled(HousePact p, Character? head, House defender, int theirs, int friend)
    {
        string line = friend < theirs ? $"“We are outnumbered, and you knew we might be when you signed. I am asking you to remember that you signed.”"
            : friend >= theirs * 2 ? "“We can hold them. We would rather it were over quickly, and with you it would be.”"
            : "“We can hold them, with you. Without you, we can hold them for a while.”";
        if (head == null) return $"The call comes under {Counted.Whose(defender.Name)} seal. {line}";
        return (FaceCast.Hash(p.Id + ":" + p.CallTurn + ":call") % 3) switch
        {
            0 => $"{Counted.Whose(head.Name)} letter comes by a fast courier, the seal still soft. {line}",
            1 => $"{head.Name} sends the letter by a captain of the house, who has come straight from the yards and has not stopped to change. {line}",
            _ => $"{head.Name} comes in person, which says more than any letter would. {line}",
        };
    }

    /// <summary>When agents were found: a year that has ended found them as it ended, when the year's business is done (the New Man
    /// playthrough: "They were found in year 7", read in year 8, as if they had waited a year to be told).</summary>
    public static string FoundSays(World w, int turn) => turn < w.Turn ? $"at the end of year {turn}" : $"in year {turn}";

    // ---------------- a scheme of another house found out against yours (docs/LIFE.md, "Schemes"; round 2, E-04) ----------------
    // ---------------- a favour you owe, called in for coin (docs/WEALTH.md) ----------------
    /// <summary>A house you owe asks for it back in coin. It stood only as a line on the house's page, and the year's end took the silence for a
    /// refusal ("asked 1,500 credits for the favour you owed it, and had no answer. I never saw a question": the price trend, 2026-12-24).</summary>
    private static void FavoursCalled(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var theirs in WealthSystem.IOwe(w, house.Id).Where(h => DealingsSystem.Called(w, house.Id, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).Take(2))
        {
            if (Economy.HeadOf(w, theirs) is not { Alive: true } head) continue;
            int sum = WealthSystem.CoinCall(w, house.Id, theirs.Id), op = Opinion.Of(w, head.Id, me.Id); string f = First(head), he = He(head), coin = Money.Credits(sum);
            uint h = FaceCast.Hash(theirs.Id + ":calls:" + w.Turn);
            string Pick(params string[] lines) => lines[h % (uint)lines.Length];
            var pay = new DealingsCommand(me.Id, DealingsCommand.Honour, theirs.Id, tc.Dealings); var no = new DealingsCommand(me.Id, DealingsCommand.Break, theirs.Id, tc.Dealings);
            string scene = op >= 25 ? Pick($"{head.Name} comes in person, which is how you know it is bad. {Cap(he)} talks about the harvest for a quarter of an hour, and turns {His(head)} glove over and over on {His(head)} knee.",
                    $"{head.Name} asks for ten minutes and takes an hour over the first nine. The tea goes cold. {Cap(he)} has never been good at this, and you have never seen {Him(head)} have to be.")
                : op >= -10 ? Pick($"{head.Name} sends a man of business with a flat grey case, and then, when the man has bowed and opened it, walks in behind him after all.",
                    $"The note is one line long and asks for a meeting. {head.Name} arrives on the hour with the old agreement folded in {His(head)} sleeve, the crease worn almost through.")
                : Pick($"{head.Name} does not sit down. {Cap(he)} puts a copy of the old agreement on your table, turns it round so that you can read it, and squares the edges with one finger.",
                    $"{head.Name} has chosen the hour when your hall is full, and {His(head)} voice carries. The petitioners along the wall find something to look at in their hats.");
            string speech = op >= 25 ? Pick($"“I said I would never ask,” {he} says. “I have been saying it to the mirror all week.”", "“You would do me a kindness to say yes quickly,” " + he + " says. “I have practised for no.”")
                : op >= -10 ? Pick($"“We helped when you needed it,” {he} says. “I need it now. I would rather not dress it up.”", $"“My yards want paying by the end of the season,” {he} says, “and you are the only one who owes me anything I can spend.”")
                : Pick($"“You took it quickly enough,” {he} says. “Let us see how quickly it comes back.”", $"“I have told my people you will find a reason,” {he} says. “Do surprise them.”");
            list.Add(new Question
            {
                Key = Favour + ":" + theirs.Id, Kind = Favour, Title = "A Favour Called In", Scene = "market", Due = w.Turn,
                Body = $"{scene} {theirs.Name} is short of money, and your house owes it a favour from year {w.Counter(WealthSystem.FavourKey(house.Id, theirs.Id))}. {Cap(he)} asks {coin}{WealthSystem.CoinCallWhy(w, house.Id, theirs.Id, owerIsYou: true)}. {speech}",
                Facts = $"{head.Name} thinks {Counted.Figure(op)} of you. Your treasury holds {Money.Held(house.Treasury)}.",
                Lapse = $"Left unanswered by the end of the year, it is taken as refused, and {f} thinks {WealthSystem.FavourBroken} the worse of you.",
                Cast = Roles(("creditor", head.Id)), Go = "person:" + head.Id, GoSays = "See " + head.Name,
                Answers = new[]
                {
                    new QuestionAnswer("pay", Voiced("“You were there when it mattered.”", $"Pay {coin}, and the account is even."), pay, pay.Refusal(ctx), new[] { Credits(house, -sum), Regard(w, head, me, WealthSystem.FavourKept) }, $"The account between the houses is even. {f} remembers that you did not make {Him(head)} ask twice."),
                    new QuestionAnswer("refuse", Voiced("“I cannot spare it.”", $"Tell {f} no, and let the favour be broken."), no, no.Refusal(ctx), new[] { Regard(w, head, me, -WealthSystem.FavourBroken) }, $"The favour is broken, and it is on the record between the houses. You keep the money, and {f} tells people why."),
                },
            });
        }
    }

    private static void SchemesFound(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var f in SchemeSystem.Waiting(w).Take(2))
        {
            var owner = w.Char(f.OwnerId); var oh = w.House(f.OwnerHouseId); if (owner == null || oh == null) continue;
            var pools = ctx.PoolsOf(me.Id); string kind = SchemeSystem.KindOf(f);
            SchemeCommand Do(string how) => new(me.Id, SchemeCommand.Answer, f.Id, how);
            var expose = Do(SchemeSystem.Expose); var buy = Do(SchemeSystem.Buy); var inKind = Do(SchemeSystem.InKind); var known = Do(SchemeSystem.Known);
            int works = SchemeSystem.Works(w, kind, me, owner), traced = SchemeSystem.TracedAll(w, kind, me, owner);
            list.Add(new Question
            {
                Key = Scheme + ":" + f.Id, Kind = Scheme, Title = "Agents of " + oh.Name, Scene = "audience", Due = f.Turn + 1,
                Body = AgentsSay(w, me, house, owner, f) + $" {owner.Name} of {oh.Name} set agents to {SchemeSystem.Doing(f.Kind, f.TargetId == me.Id ? "you" : w.Char(f.TargetId) is { } t ? SchemeSystem.NameOf(w, t) : "your house", f.TargetId == me.Id)}. " + (f.Worked ? $"They were found {FoundSays(w, f.Turn)}. {SchemeSystem.NearSays(w, f)}" : $"They were found {FoundSays(w, f.Turn)}, {SchemeSystem.NotYetSays(f.Kind)}."),
                Facts = $"{owner.Name}{(Ties.Closest(w, me, owner) is { Length: > 0 } ot ? ", " + ot + "," : "")} thinks {Counted.Figure(Opinion.Of(w, owner, me))} of you.",
                Lapse = $"Left unanswered by the end of {YearSays(f.Turn + 1, w.Turn)}, it is let lie, and nothing more is said of it.",
                Cast = Roles(("schemer", owner.Id)), Go = "person:" + owner.Id, GoSays = "See " + owner.Name,
                Answers = new[]
                {
                    new QuestionAnswer("expose", Voiced("“Let the chamber see what they sent.”", $"Lay it before the Senate, witness and all, and let {oh.Name} answer.", "Lay it before the Senate, witness and all."), expose, expose.Refusal(ctx), new[] { PoolCost(w, me, Pool.Influence, SchemeSystem.ExposeInfluence), TheirLegitimacy(oh, -SchemeSystem.ExposeLegitimacy), Regard(w, owner, me, -SchemeSystem.TracedRegard / 2) },
                        $"{oh.Name} loses {SchemeSystem.ExposeLegitimacy} legitimacy, and the chamber leans a little away from its motions until the end of year {w.Turn + SchemeSystem.ExposeYears}. {owner.Name} thinks the worse of you for it."),
                    new QuestionAnswer("buy", Voiced("“Whatever they were paid, pay more.”", "Pay the witness, say nothing, and let it end quietly."), buy, buy.Refusal(ctx), new[] { Credits(house, -SchemeSystem.BuyCredits),
                        new StakeItem("bought", "padlock", SchemeSystem.BoughtYears, "left alone " + Counted.Years(SchemeSystem.BoughtYears), $"No agents of {oh.Name} on your house for {Counted.Years(SchemeSystem.BoughtYears)}", true) },   // what the money buys, on a chip (round 4, the veteran, D8: "−500 with nothing gained")
                        $"Nothing is said, and it ends{(f.DeedId.Length > 0 ? ": what they dug up is struck from the record" : "")}. {owner.Name} sets no agents on your house until the end of year {w.Turn + SchemeSystem.BoughtYears}."),
                    new QuestionAnswer("kind", Voiced($"“Find out what {First(owner)} keeps in the dark.”", $"Send your own agents after {owner.Name}, and answer in kind.", $"Send your own agents after {owner.Name}."), inKind, inKind.Refusal(ctx), new[] { PoolCost(w, me, Pool.Agents, SchemeSystem.AgentCost),
                        new StakeItem("works", "knife", works, "works " + SchemeSystem.In100(works), $"That it works on {owner.Name}", true), new StakeItem("traced", "alert", traced, "traced " + SchemeSystem.In100(traced), "That it is traced to you", false) },   // each chip says what its odds are of, not "43 in 100 55 in 100" side by side (the Circling Heir playthrough)   // what the agent is sent for, on chips (round 4, the politician, C10: "only −1 agent")
                        $"Your agents on {owner.Name}: {SchemeSystem.Name(kind).ToLowerInvariant()}. {SchemeSystem.In100(works)} that it works; {SchemeSystem.In100(traced)} that it is traced to you."),
                    new QuestionAnswer("known", Voiced($"“Tell {First(owner)} we found them. Nothing more.”", $"Let {owner.Name} know you know, and leave it there."), known, known.Refusal(ctx), new[] { Regard(w, owner, me, SchemeSystem.KnownRegard) },
                        $"Free. {owner.Name} thinks the worse of you, and until the end of year {w.Turn + SchemeSystem.KnownYears} the next scheme of {oh.Name} against yours is {SchemeSystem.KnownFound} in 100 likelier found each year."),
                },
            });
        }
    }

    // ---------------- called out (docs/MILITARY.md, "Blade to blade") ----------------
    private static void AnAgent(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (SchemeSteps.Waiting(w) is not { } s || w.Char(s.TargetId) is not { } t) return; var letter = SchemeSteps.Of(s, t); int works = Math.Min(95, SchemeSystem.Works(w, s.Kind, me, t) + s.Edge), left = SchemeSystem.YearsLeft(w, s, me, t); string scene = s.Kind switch { SchemeSystem.Discredit => "city-roof", SchemeSystem.Befriend => "rain-window", SchemeSystem.Secret => "coin-piles", SchemeSystem.Spy => "moth-room", _ => "intrigue" };
        QuestionAnswer Answer(SchemeSteps.Way y)
        {
            var c = new AnswerAgentCommand(me.Id, s.Id, y.Id); var items = new List<StakeItem>(); int faster = left - (int)Math.Ceiling((100 - Math.Clamp(s.Progress + y.Speed, 1, 99)) / (double)SchemeSystem.Pace(w, me, t, s.Kind));
            if (faster != 0) items.Add(new("years", "hourglass", faster, (faster > 0 ? "−" : "+") + Counted.Years(Math.Abs(faster)), faster > 0 ? "It comes to its end sooner" : "It takes longer", faster > 0));
            if (y.Edge != 0) items.Add(new("works", "knife", y.Edge, $"{SchemeSystem.In100(works)} to {SchemeSystem.In100(Math.Min(95, works + y.Edge))}", "The chance that it works", y.Edge > 0));
            if (y.Risk != 0) items.Add(new("traced", "alert", -y.Risk, (y.Risk > 0 ? "+" : "−") + Math.Abs(y.Risk) + " in 100 seen", "The chance of its being found out, and of its being traced to you", y.Risk < 0));
            if (y.Credits > 0) items.Add(Credits(house, -y.Credits)); if (y.Influence > 0) items.Add(new("influence", "podium", -y.Influence, "−" + y.Influence, "Influence", false)); if (y.Strain != 0) items.Add(new("stress", "brain", -y.Strain, (y.Strain > 0 ? "+" : "−") + Math.Abs(y.Strain), "Strain", y.Strain < 0));
            return new(y.Id, y.Says, c, c.Refusal(ctx), items.ToArray(), "");
        }
        list.Add(new Question { Key = Agent + ":" + s.Id, Kind = Agent, Scene = scene, Due = w.Turn, Title = letter.Title, Body = letter.Body, Facts = $"{SchemeSystem.Name(s.Kind)}: {t.Name}, since year {s.Since}. It is {s.Progress} in 100 of the way, with {Counted.Years(left)} to go, and would work {works} times in 100.", Lapse = "Left unanswered, your agent goes on as before.",
            Cast = Roles(("target", t.Id)), Go = "person:" + t.Id, GoSays = "See " + t.Name, Answers = letter.Ways.Select(Answer).ToArray() });
    }

    private static void ACall(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (DuelCalls.Caller(w) is not { } by || w.House(by.HouseId) is not { } bh) return; string first = First(by), him = Pronoun.Him(by), he = Pronoun.He(by), his = Pronoun.His(by), He = Cap(he); uint h = FaceCast.Hash(by.Id + ":" + w.Turn + ":call");
        string why = TableSystem.Why(w, by.Id, me.Id, against: true), root = why.Length == 0 || why is "slights" ? $"Asked why, {he} said that you would know, and that if you did not, that was why." : $"Asked why, {he} said it was {why}, and that {he} was tired of being polite about it.";
        string scene = (h % 4) switch
        {
            0 => $"It is done at the foot of the Senate steps, at the hour when everybody is leaving. {by.Name} takes off one glove, finger by finger, and lays it on the wall beside your hand. “I should like that back,” {he} says. “Come and bring it to me.” People who had been going home find that they are in no hurry.",
            1 => $"The letter is one line long, and it is not sealed, so your steward has read it, and so has whoever carried it. {by.Name} will be in the yard behind the old arsenal at first light on any day you like. “{He} said to say any day this year,” says the boy who brought it. “{He} said you were busy.”",
            2 => $"At dinner {by.Name} waits until the plates have gone. Then {he} stands, and says it across the table, in a voice you could hear from the kitchens: {he} will meet you, with a blade, whenever you can find the time. Somebody laughs, and stops. Your host studies the salt.",
            _ => $"Two friends of {by.Name} are in your hall, in their best coats, being very correct. They have been sent to ask whether you will meet {him}, and where. One of them has brought a list of places. The other looks at the pictures, and will not sit down."
        };
        if (DuelCalls.CallIsWar(w)) { AWarCall(w, ctx, me, house, by, bh, root, list); return; }
        var meet = new AnswerCallCommand(me.Id, AnswerCallCommand.Meet); var send = new AnswerCallCommand(me.Id, AnswerCallCommand.Champion); var mend = new AnswerCallCommand(me.Id, AnswerCallCommand.Amends); var no = new AnswerCallCommand(me.Id, AnswerCallCommand.No);
        var ch = DuelCalls.Champion(w); int odds = FeudSystem.DuelOdds(me, by); bool hard = DuelCalls.As(w, by).Nature == "hot";
        var answers = new List<QuestionAnswer> { new("meet", Voiced("“First light. I'll be the one who isn't yawning.”", $"Meet {him} yourself, one against one.", $"Meet {him} yourself."), meet, meet.Refusal(ctx), new[] { new StakeItem("duel", "crossed-sabres", odds, "win " + SchemeSystem.In100(odds), $"About how often a hand like yours beats one like {his}", true), Legitimacy(house, DuelCalls.WonStanding) },
            $"You fight it yourself, blow by blow. {(hard ? $"{first} will not stop at a wound. You may yield, and most who yield are let live." : "It ends at the first deep wound.")} Win, and the house gains {DuelCalls.WonStanding} legitimacy; lose, and it is {DuelCalls.LostStanding}.") };
        if (ch != null) answers.Add(new("champion", Voiced($"“{First(ch)} will stand for the house.”", $"Send {ch.Name} to the field in your place.", $"Send {First(ch)} instead."), send, send.Refusal(ctx), new[] { new StakeItem("duel", "crossed-sabres", FeudSystem.DuelOdds(ch, by), "win " + SchemeSystem.In100(FeudSystem.DuelOdds(ch, by)), $"That {ch.Name} wins", true) }, $"Whoever loses is wounded, and lives. The house gains 1 legitimacy or loses 1, and {First(ch)} will remember being sent."));
        answers.Add(new("amends", Voiced("“What did I do, and what would mend it?”", $"Go to {him} without a blade, and ask.", "Go and ask."), mend, mend.Refusal(ctx), new[] { Legitimacy(house, -DuelCalls.AmendsStanding), Regard(w, by, me, DuelCalls.AmendsRegard) }, $"Some will say you were afraid. {first} will think {DuelCalls.AmendsRegard} the better of you."));
        answers.Add(new("no", Voiced("“I have a province to run. Good morning.”", "Say no, and let them talk."), no, no.Refusal(ctx), new[] { Legitimacy(house, -DuelCalls.RefusedStanding) }, $"The house loses {DuelCalls.RefusedStanding} legitimacy, and {first} gets to tell the story."));
        list.Add(new Question { Key = CalledOut + ":" + by.Id, Kind = CalledOut, Scene = h % 4 == 2 ? "hall-ring" : h % 4 == 0 ? "treaty-room" : "intrigue", Due = w.Turn, Title = by.Name + " Calls You Out", Body = scene + " " + root,
            Facts = $"{by.Name} of {bh.Name} thinks {Counted.Figure(Opinion.Of(w, by, me))} of you. {He} is {by.Age}, and {(FeudSystem.Prowess(by) - FeudSystem.Prowess(me) >= 3 ? "better with a blade than you are" : FeudSystem.Prowess(me) - FeudSystem.Prowess(by) >= 3 ? "not so good with a blade as you are" : "about as good with a blade as you are")}.", Lapse = $"Left unanswered, it is a refusal: the house loses {DuelCalls.RefusedStanding} legitimacy.",
            Cast = Roles(("rival", by.Id)), Go = "person:" + by.Id, GoSays = "See " + by.Name, Answers = answers.ToArray() });
    }

    /// <summary>The same with a fleet behind it: the head of another house will have it out between the two of them, or have a war (DuelCalls.CallIsWar).</summary>
    private static void AWarCall(World w, CommandContext ctx, Character me, House house, Character by, House bh, string root, List<Question> list)
    {
        string first = First(by), him = Pronoun.Him(by), he = Pronoun.He(by), his = Pronoun.His(by); uint h = FaceCast.Hash(by.Id + ":" + w.Turn + ":war"); int hulls = FleetSystem.StrengthOf(w, bh.Id), ours = FleetSystem.StrengthOf(w, house.Id), price = DuelCalls.Price(w, bh.Id, house.Id), odds = FeudSystem.DuelOdds(me, by); string ships = $"{Counted.Word(hulls)} {(hulls == 1 ? "ship" : "ships")}";
        string scene = (h % 3) switch
        {
            0 => $"The herald is about nineteen, and has learned it by heart. “{by.Name} has {ships} fuelled and waiting. {Cap(he)} would rather not use them. {Cap(he)} will meet you on open ground, one against one, and whoever loses will give way, and nobody else need die of it.” The herald swallows. “If you do not come, {he} will use them.”",
            1 => $"{by.Name} asks for the floor of the Senate, and does not use it to make a speech. “I have {ships},” {he} says, looking at you. “I also have a sword. I should like the honourable member to tell me by the end of the year which of them to bring.” Nobody coughs. An old senator in the third row begins, very quietly, to put away {(h % 2 == 0 ? "his" : "her")} papers.",
            _ => $"A glove comes in a box, by courier, with a list folded inside it. The glove belongs to {by.Name}. The list is of {ships}, by name, with their captains, and the day each was fuelled. At the bottom {he} has written, by hand: “Or you could come yourself.”"
        };
        AnswerCallCommand Do(string how) => new(me.Id, how); var meet = Do(AnswerCallCommand.Meet); var send = Do(AnswerCallCommand.Champion); var pay = Do(AnswerCallCommand.Amends); var no = Do(AnswerCallCommand.No); var ch = DuelCalls.Champion(w);
        StakeItem Win(int n, string who) => new("duel", "crossed-sabres", n, "win " + SchemeSystem.In100(n), who, true);
        var answers = new List<QuestionAnswer> { new("meet", Voiced("“Tell them I will bring the sword as well.”", $"Meet {him} yourself, between the ships.", $"Meet {him} yourself."), meet, meet.Refusal(ctx), new[] { Win(odds, $"About how often a hand like yours beats one like {his}") },
            $"You fight it yourself, blow by blow. Win, and let {him} live, and {bh.Name} swears to {DuelCalls.OathYears} years of peace. Kill {him}, and it is war. {DuelCalls.WarLose(w, by)}") };
        if (ch != null) answers.Add(new("champion", Voiced($"“{First(ch)} will stand for the house.”", $"Send {ch.Name} to the field in your place.", $"Send {First(ch)} instead."), send, send.Refusal(ctx), new[] { Win(FeudSystem.DuelOdds(ch, by), $"That {ch.Name} wins") }, $"If {First(ch)} wins, {bh.Name} swears to {DuelCalls.OathYears} years of peace. If not, you pay {Money.Credits(price)}. Whoever loses is wounded, and lives."));
        answers.Add(new("amends", Voiced("“What would it cost to keep them on the ground?”", $"Pay {bh.Name} what it asks, and let it end there.", "Pay what they ask."), pay, pay.Refusal(ctx), new[] { Credits(house, -price), Legitimacy(house, -DuelCalls.RefusedStanding), Regard(w, by, me, DuelCalls.AmendsRegard) }, "There is no war and no meeting, and everybody knows why."));
        answers.Add(new("no", Voiced("“Then let them come.”", "Say no, and call up the fleet.", "Say no, and have the war."), no, no.Refusal(ctx), new[] { Legitimacy(house, -DuelCalls.RefusedStanding), new StakeItem("war", "crossed-sabres", 0, "war", $"{bh.Name} goes to war with you", false) }, $"{bh.Name} goes to war with you, with {ships} to your {Counted.Word(ours)}."));
        list.Add(new Question { Key = CalledOut + ":" + by.Id, Kind = CalledOut, Scene = h % 3 == 1 ? "senate" : "broken-peace", Due = w.Turn, Title = "A Glove, or a Fleet", Body = scene + " " + root,
            Facts = $"{by.Name} is the head of {bh.Name}, and thinks {Counted.Figure(Opinion.Of(w, by, me))} of you. It has {ships} to your {Counted.Hulls(ours)}. {Cap(he)} is {by.Age}, and {(FeudSystem.Prowess(by) - FeudSystem.Prowess(me) >= 3 ? "better with a blade than you are" : FeudSystem.Prowess(me) - FeudSystem.Prowess(by) >= 3 ? "not so good with a blade as you are" : "about as good with a blade as you are")}.", Lapse = $"Left unanswered, it is a refusal, and {bh.Name} goes to war.",
            Cast = Roles(("rival", by.Id)), Go = "person:" + by.Id, GoSays = "See " + by.Name, Answers = answers.ToArray() });
    }

    // ---------------- a slight from another house, answered (docs/ALIVE_PLAN.md, item 1, "Answering a rival") ----------------
    private static void Slights(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (SlightSystem.AnsweredThisYear(w) || SlightSystem.Waiting(w).FirstOrDefault() is not { } sl || w.Char(sl.ById) is not { } by || w.Char(sl.ToId) is not { } to || w.House(by.HouseId) is not { } bh) return;
        bool family = to.Id != me.Id; string him = Pronoun.Him(by), first = by.Name.Split(' ')[0];
        AnswerSlightCommand Do(string how) => new(me.Id, by.Id, to.Id, how);
        var kind = Do(SlightSystem.InKind); var senate = Do(SlightSystem.Senate); var gift = Do(SlightSystem.Gift); var let = Do(SlightSystem.Let);
        int cost = RegardDeeds.NeedleCost(w, me.Id, by.Id);
        var (friends, foes) = SlightSystem.Watchers(w, by);
        StakeItem[] Stood(params StakeItem[] items) => family ? items.Append(Regard(w, to, me, SlightSystem.StoodRegard)).ToArray() : items;
        int nth = w.Counter(SlightSystem.AnsweredKey); string Way(params string[] lines) => lines[nth % lines.Length];
        var field = Do(SlightSystem.Field); var ask = Do(SlightSystem.Ask); var joke = Do(SlightSystem.Joke);
        var question = new Question
        {
            Key = Slight + ":" + by.Id + ":" + to.Id, Kind = Slight, Scene = sl.Deed.Contains("theatre") ? "theatre-box" : Way("intrigue", "gallery-moon", "treaty-room", "hall-ring"), Due = sl.Turn + 1,
            Title = family ? $"A Slight to {to.Name}" : $"A Slight from {by.Name}",
            Body = SlightSystem.Yours(w, sl.Deed) + "\n" + SlightTold(w, me, by, to, sl) + "\n" + SlightUnder(w, me, house, by, bh, sl),
            Facts = $"{by.Name} of {bh.Name}{(Ties.Closest(w, me, by) is { Length: > 0 } t ? ", " + t + "," : "")} thinks {Counted.Figure(Opinion.Of(w, by, me))} of you. "
                + (friends.Count + foes.Count == 0 ? $"No other head of a house is much for {him} or against {him}, and few will care how you answer." : friends.Count == 0 ? $"No head of a house thinks well of {him}, and {Counted.Word(foes.Count)} {(foes.Count == 1 ? "thinks" : "think")} ill of {him}."
                    : $"{Up(Counted.Word(friends.Count))} {(friends.Count == 1 ? "head of a house thinks" : "heads of houses think")} well of {him}, and {(foes.Count == 0 ? "none" : Counted.Word(foes.Count))} ill."),
            Lapse = $"Left unanswered by the end of {YearSays(sl.Turn + 1, w.Turn)}, it is let go, and {first} has the last word.",
            Cast = Roles(("rival", by.Id), ("slighted", family ? to.Id : null)), Go = "person:" + by.Id, GoSays = "See " + by.Name,
            Answers = new[]
            {
                new QuestionAnswer("field", Voiced(Way("“Let {0} say it with a blade in {1} hand.”".Replace("{0}", Pronoun.Him(by)).Replace("{1}", Pronoun.His(by)), "“I am in the yard at first light. Tell them.”", "“Enough talk. Bring me my sword.”"), $"Call {him} out, one against one.", $"Call {him} out."), field, field.Refusal(ctx), Stood(new StakeItem("duel", "crossed-sabres", FeudSystem.DuelOdds(me, by), "win " + SchemeSystem.In100(FeudSystem.DuelOdds(me, by)), $"About how often a hand like yours beats one like {Pronoun.His(by)}", true)),
                    $"To the first deep wound, and you fight it yourself, blow by blow. Win, and your house gains {DuelCalls.WonStanding} legitimacy; lose, and it is {DuelCalls.LostStanding} and a scar. If {first} will not come, {Counted.Mid(bh.Name)} loses {SlightSystem.FieldRefused}. {SlightSystem.ReadSays(w, by, SlightSystem.Field)}".TrimEnd()),
                new QuestionAnswer("kind", Voiced(Way("“Two can play at that.”", $"“I know a story about {first}, too.”", "“They began it. We shall finish it.”"), $"Answer {him} in kind, before the same people."), kind, kind.Refusal(ctx), Stood(PoolCost(w, me, Pool.Influence, 1), Regard(w, by, me, -NeedleRivalCommand.TheyThink)),
                    $"A slight of your own, and the capital will know whose. {by.Name} thinks {NeedleRivalCommand.TheyThink} the worse of you{(cost > 0 ? $", and you {cost} the worse of {him}" : "")}. {SlightSystem.ReadSays(w, by, SlightSystem.InKind)}".TrimEnd()),
                new QuestionAnswer("senate", Voiced(Way("“Let the Senate hear it, word for word.”", "“Read it into the record. All of it.”"), $"Lay it before the Senate, and let {bh.Name} answer for it.", "Lay it before the Senate."), senate, senate.Refusal(ctx), Stood(PoolCost(w, me, Pool.Influence, SlightSystem.SenateInfluence), TheirLegitimacy(bh, -SlightSystem.SenateTheirs), Legitimacy(house, SlightSystem.SenateOurs), Regard(w, by, me, SlightSystem.SenateRegard)),
                    $"{bh.Name} loses {SlightSystem.SenateTheirs} legitimacy and your house gains {SlightSystem.SenateOurs}, and {by.Name} will not forgive it soon. {SlightSystem.ReadSays(w, by, SlightSystem.Senate)}".TrimEnd()),
                new QuestionAnswer("gift", Voiced(Way("“Send something lovely, and let the city compare.”", "“Send flowers. Far too many flowers.”"), $"Send {him} a handsome gift, before witnesses, as if nothing had happened.", $"Send {him} a handsome gift, before witnesses."), gift, gift.Refusal(ctx), Stood(Credits(house, -SlightSystem.GiftCredits), Regard(w, by, me, SlightSystem.GiftRegard), TheirLegitimacy(bh, -SlightSystem.GiftTheirs)),
                    $"{by.Name} cannot send it back, and the capital sees who behaved the better. {bh.Name} loses {SlightSystem.GiftTheirs} legitimacy by the comparison. {SlightSystem.ReadSays(w, by, SlightSystem.Gift)}".TrimEnd()),
                new QuestionAnswer("ask", Voiced("“I'd sooner hear it from the front.”", $"Go to {Pronoun.His(by)} door alone, and ask what you did.", "Go and ask what you did."), ask, ask.Refusal(ctx), Stood(PoolCost(w, me, Pool.Influence, 1), Regard(w, by, me, SlightSystem.AskRegard)),
                    $"No clerk, no witnesses. {by.Name} did not expect it, and thinks {SlightSystem.AskRegard} the better of you. {SlightSystem.ReadSays(w, by, SlightSystem.Ask)}".TrimEnd()),
                new QuestionAnswer("joke", Voiced("“It's a good story. I tell it better.”", "Tell it yourself, at every table, before they can.", "Tell it yourself."), joke, joke.Refusal(ctx), Stood(Clout(house, SlightSystem.JokeClout), Regard(w, by, me, SlightSystem.JokeRegard)),
                    $"The capital laughs with you, and not at you. {by.Name} thinks {-SlightSystem.JokeRegard} the worse of you for it. {SlightSystem.ReadSays(w, by, SlightSystem.Joke)}".TrimEnd()),
                new QuestionAnswer("let", Voiced(family ? $"“{First(to)} has borne worse. It is beneath answering.”" : Way("“It is beneath answering.”", "“I have had worse from the cook.”", "“Ask me again in a month, if anyone remembers.”"), "Let it go, and say nothing."), let, let.Refusal(ctx), family ? new[] { Regard(w, to, me, SlightSystem.LeftRegard) } : Array.Empty<StakeItem>(),
                    (family ? $"{to.Name} will notice that you said nothing. " : "") + $"{first} has the last word. {SlightSystem.ReadSays(w, by, SlightSystem.Let)}".TrimEnd()),
            },
        };
        var offered = SlightSystem.Offered(w); question.Answers = question.Answers.Where(a => offered.Contains(a.Id)).ToArray(); list.Add(question);
    }

    /// <summary>An evening with the one the head courts, or is married to (Evenings): what they say, and three things to say back. What each is
    /// worth to them is not told beforehand; what they are like is.</summary>
    // ---------------- a child to be named (docs/LIFE.md, "A name for them") ----------------
    private static void ANaming(World w, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (NamingSystem.Waiting(w) is not { } child) return;
        var other = NamingSystem.Other(w, child); bool there = other is { Alive: true }, girl = child.Sex == "female"; string f = there ? First(other!) : "", he = there ? He(other!) : "", given = NamingSystem.Given(child), them = girl ? "her" : "him", she = girl ? "she" : "he";
        uint h = FaceCast.Hash(child.Id + ":asks"); int warm = other != null && w.MarriageOf(me.Id) is { } m && m.Has(other.Id) ? m.Warmth : 40, before = w.Characters.Values.Count(c => c.Id != child.Id && (c.MotherId == me.Id || c.FatherId == me.Id));
        string scene = !there ? $"The nurse brings the child to your study because there is nobody else to bring {them} to. {Cap(she)} weighs less than the dispatches. {(girl ? "Her" : "His")} hand closes on your finger and does not appear to have any plan to let go."
            : warm < 25 ? $"{f} has the cradle on {His(other!)} side of the room. {Cap(he)} has been civil since the birth, and careful, the way one is with a guest who may be staying. But {he} moves the chair so that you can sit, and that is new."
            : before > 0 ? (h % 2 == 0 ? $"It is three in the morning, and {f} is walking the floor with the child on {His(other!)} shoulder, in your coat. “This one shouts,” {he} says. “I like it. The house has been too polite.”" : $"The nursery is warm and smells of milk and ironing. {f} has not slept, and does not seem to have noticed. “I had forgotten how small they come,” {he} says.")
            : h % 2 == 0 ? $"{f} is sitting up with every lamp in the room lit, because {he} wants to see. The child is asleep. “Look at the ears,” {he} says. “Whose are those? Nobody in my family would own to them.”" : $"The room has been full of people for two days, and now there is nobody in it but the three of you. {f} holds the child out to you as if handing over something that might go off. “Go on,” {he} says. “You will not break {them}.”";
        var offers = NamingSystem.Offers(w, content.Names, child); var answers = new List<QuestionAnswer>(); var says = new List<string>();
        foreach (var o in offers)
        {
            var cmd = new NameChildCommand(me.Id, child.Id, o.Given, o.Id); if (o.Says.Length > 0) says.Add(string.Format(CultureInfo.InvariantCulture, o.Says, f));
            answers.Add(o.Id switch
            {
                "theirs" => new QuestionAnswer("theirs", $"“{o.Given}. {f} is right, it suits {them}.” Give {them} the name {f} wants.", cmd, cmd.Refusal(ctx), new[] { Regard(w, other!, me, NamingSystem.Pleased) }, $"{o.Given} {Surname(child)}, and {f} will remember that you did not argue."),
                "ours" => new QuestionAnswer("ours", $"“{o.Given}. The house has a place kept for one.” Take the name from the house.", cmd, cmd.Refusal(ctx), new[] { Legitimacy(house, NamingSystem.BookLegitimacy) }, $"{o.Given} {Surname(child)}. The old families notice an old name."),
                _ => new QuestionAnswer("keep", $"“{o.Given}. {Cap(she)} answers to it already.” Let the nurse's name stand.", cmd, cmd.Refusal(ctx), Array.Empty<StakeItem>(), $"{o.Given} {Surname(child)}, as the nurse has it."),
            });
        }
        list.Add(new Question
        {
            Key = Naming + ":" + child.Id, Kind = Naming, Title = girl ? "A Name for Her" : "A Name for Him", Scene = "birth-3", Due = w.Turn,
            Body = $"{scene} The nurse has been calling {them} {given}, because one has to call {them} something. {string.Join(" ", says)} The registrar's form is on the table, with the one line empty.",
            Facts = $"{(girl ? "A daughter" : "A son")} of yours{(other != null ? $" and {Counted.Whose(other.Name)}" : "")}. You can write a name of your own on the line as well.",
            Lapse = $"Left unanswered, {she} stays {given}.", Cast = there ? Roles(("spouse", other!.Id), ("child", child.Id)) : Roles(("child", child.Id)), Go = "dynasty", GoSays = "See the family, in Dynasty", Answers = answers,
        });
    }
    private static string Surname(Character c) => c.Name.Contains(' ') ? c.Name[(c.Name.IndexOf(' ') + 1)..] : "";

    private static void AnEvening(World w, CommandContext ctx, Character me, List<Question> list)
    {
        if (Evenings.Waiting(w) is not { } e) return;
        string first = First(e.With); int temper = Evenings.TemperOf(e.With);
        bool own = e.Suit == null && e.Match == null;
        string Whose() => e.Scene.When switch { Evenings.Friend => "a friend of yours", Evenings.Across => $"a friend of yours, and {(e.With.Sex == "female" ? "her" : "his")} house is at war with yours", Evenings.Rival => "no friend of yours", Evenings.Child => e.With.Sex == "female" ? "your daughter" : "your son", Evenings.Parent => e.With.Sex == "female" ? "your mother" : "your father", _ => e.With.Sex == "female" ? "your sister" : "your brother" };
        string like = (temper == Evenings.Warm ? new[] { "warm-hearted, and would rather be joined than admired", "easily pleased, and likes company better than praise", "kind, and happiest when somebody comes along" }
            : temper == Evenings.Sharp ? new[] { "proud and quick, and would rather be matched than soothed", "sharp, and thinks better of an answer than of an apology", "quick to take offence, and quicker to forgive a good reply" }
            : new[] { "quiet, and would rather be noticed than questioned", "slow to speak, and does not like to be asked twice", "private, and pleased when small things are seen" })[w.Turn % 3];   // the same words every evening (the price rounds)
        QuestionAnswer Reply(int n) { var cmd = new EveningCommand(me.Id, n); return new QuestionAnswer("reply_" + n, Evenings.Says(e.Scene.Replies[n], e.With), cmd, cmd.Refusal(ctx), Array.Empty<StakeItem>(), $"{first} is {like}."); }
        list.Add(new Question
        {
            Key = $"{Evening}:{e.With.Id}:{w.Turn}", Kind = Evening, Scene = e.Scene.Art, Due = w.Turn, Title = Evenings.Title(e.Scene, e.With), Body = Evenings.Body(w, e.Scene, e.With),
            Facts = e.Suit != null ? $"{first}'s favour stands at {e.Suit.Favour} of 100. {first} is {like}." : e.Match != null ? $"The marriage's warmth stands at {e.Match.Warmth} of 100. {first} is {like}."
                : $"{e.With.Name} is {Whose()}. {first} is {like}.",
            Lapse = "Left unanswered, the evening passes, and nothing more is said of it.",
            Cast = Roles((e.Match != null ? "spouse" : e.Suit != null ? "beloved" : e.Scene.When is Evenings.Friend or Evenings.Across ? "friend" : e.Scene.When == Evenings.Rival ? "rival" : "kin", e.With.Id)),
            Go = own ? "person:" + e.With.Id : "dynasty:marriages", GoSays = own ? $"See {first}'s page" : "See your marriages",
            Answers = new[] { Reply(0), Reply(1), Reply(2) },
        });
    }

    private static string Up(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>A line in the head's voice and then the act, or the act alone where the two run past the words a choice may have.</summary>
    private static string Voiced(string said, string act) => (said + " " + act).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= RequestVoice.LabelWords ? said + " " + act : act.TrimEnd('.');
    /// <summary>The same, with a shorter act to fall back on before the plain one, where the whole act would run the label past its words.</summary>
    private static string Voiced(string said, string act, string shorter) => Fits(said + " " + act) ? said + " " + act : Fits(said + " " + shorter) ? said + " " + shorter : act.TrimEnd('.');
    private static bool Fits(string label) => label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= RequestVoice.LabelWords;

    /// <summary>One of the ways of saying a thing that comes back (docs/EVENTS.md, "Lines for what comes back"): the pool is walked by the year,
    /// so what is asked this year is not asked in the same words again until the whole of it has gone by; two who ask in one year stand a
    /// place or two apart, and each saga begins at a different place.</summary>
    internal static string Told(World w, string pool, string who, params string[] lines)
    {
        int n = lines.Length, step = n % 3 != 0 ? 3 : n % 2 != 0 ? 2 : 5;
        long at = (FaceCast.Hash(pool) & 0xffff) + (MomentWords.Salt(w) & 0x7fffffff) + (long)w.Turn * step + FaceCast.Hash(who) % 3;
        return lines[(int)(at % n)];
    }

    /// <summary>How the head comes to hear of the slight, and what came before it, in a sentence or two: the one slighted, where it is one of
    /// the family, or the capital; and how many times the slighter has done it, or whether the houses are at war.</summary>
    private static string SlightTold(World w, Character me, Character by, Character to, SlightDealt sl)
    {
        string first = to.Name.Split(' ')[0];
        string told = to.Id == me.Id
            ? Told(w, "slight", by.Id + sl.Turn,
                    $"It was all over the Concourse by the next morning.",
                    $"Your secretary had it from three people before noon, each telling it a little worse.",
                    $"Half the Senate had heard of it before you had.",
                    $"You laughed at the time. It was on the way home that you stopped.",
                    $"Somebody has already made a song of it. It scans rather well.",
                    $"Nobody has mentioned it to you, and everybody has been a little too polite.",
                    $"Your steward brought it up last, after the drains, and looked at the ceiling while saying it.",
                    $"An old friend wrote to say how sorry they were, which was the first that you knew of it.",
                    $"It was said quietly, and in a room with very good echoes.",
                    $"By evening it was being told as a joke, and by the next day it was being told as a fact.")
            : Told(w, "slight-kin", by.Id + sl.Turn,
                    $"{first} tells you of it at supper, and does not ask what you mean to do about it.",
                    $"{first} says nothing of it. You have it from a steward, who thought you should know.",
                    $"{first} laughs it off at supper, and does not quite manage it.",
                    $"{first} came home early that night, and went straight up, and the lamp was still lit at two.",
                    $"{first} has told it four times now, and each time {first} comes out of it a little better. You notice that.",
                    $"“It is nothing,” says {first}, before you have asked what it is.",
                    $"{first} wants you to do nothing about it, and has said so twice, and is watching you.",
                    $"{first} did not mean you to hear. The little ones were playing at it on the stairs.");
        var note = RegardBook.Notes(w, by.Id, to.Id).FirstOrDefault(n => n.Cause == RegardBook.Slight && n.Detail == by.Id);   // kept on the slighter's side, of one of the house
        string more = "";
        if (w.Wars.Any(x => x.Ended == 0 && x.Involves(me.HouseId) && x.Other(me.HouseId) == by.HouseId))
            more = " And this with your houses at war.";
        else if (note is { Times: > 1 })
            more = $" It is {(note.Times switch { 2 => Pronoun.His(by) + " second slight", 3 => Pronoun.His(by) + " third slight", 4 => Pronoun.His(by) + " fourth slight", 5 => Pronoun.His(by) + " fifth slight", _ => "one slight of many from " + Pronoun.Him(by) })}{(to.Id == me.Id ? "" : " to " + first)}.";   // a pronoun, not a first name another may share
        return told + more;
    }

    /// <summary>What lies under the slight, as the head would weigh it before answering (the card audit of 2026-12-17: the slights were the
    /// shortest cards of five play-throughs, the deed and who heard of it): what the slighter holds against you, by the regard book; how you
    /// answered the last one, where one is kept; and how the two houses stand, which says who has more to lose.</summary>
    private static string SlightUnder(World w, Character me, House house, Character by, House bh, SlightDealt sl)
    {
        string first = by.Name.Split(' ')[0], him = Pronoun.Him(by), he = Pronoun.He(by);
        var parts = new List<string>();
        if (Opinion.Of(w, by.Id, me.Id) < 0) parts.Add(SlightRoot(w, me, house, by, sl));
        else parts.Add($"{first} has no quarrel with you that you know of, which makes it the stranger.");
        var last = w.SlightsDealt.Where(o => o != sl && o.ById == by.Id && o.ToId == sl.ToId && o.Turn < sl.Turn && o.Answer.Length > 0 && o.Answer != SlightSystem.Quiet)
            .OrderByDescending(o => o.Turn).FirstOrDefault();
        if (last != null)
            parts.Add(last.Answer switch
            {
                SlightSystem.InKind => $"The last time, you answered {him} in kind.",
                SlightSystem.Senate => $"The last time, you laid it before the Senate, and {he} {Pronoun.Verb(by, "have", "has")} not forgotten it.",
                SlightSystem.Gift => $"The last time, you sent {him} a gift, as if nothing had happened.",
                SlightSystem.Field => $"The last time, you called {him} out over it.",
                SlightSystem.Ask => $"The last time, you went to {Pronoun.His(by)} door and asked what you had done.",
                SlightSystem.Joke => "The last time, you told it better than it had been told against you, at every table in the capital.",
                _ => "The last time, you let it pass.",
            });
        // how the houses stand, in one of two tellings each (the Imperial Court playthrough, 2026-12-18: "can afford the sport" four slights running)
        int gap = bh.Legitimacy - house.Legitimacy; bool other = FaceCast.Hash(by.Id + ":" + sl.Turn + ":stands") % 2 == 1; string them = Cap(Counted.Mid(bh.Name));
        parts.Add(gap < -5 ? (other ? $"{them} stands below your house, and a slight is the cheapest way up that it knows." : $"{them} stands below your house, and has more to gain by this than you have to lose.")
            : gap > 5 ? (other ? $"{them} stands above your house, and means it to stay there." : $"{them} stands above your house, and can afford the sport.")
            : other ? $"{them} and your house stand about level, and the Senate will watch to see which gives way." : $"{them} and your house stand about level, which is when these things count for most.");
        return string.Join(" ", parts);
    }

    /// <summary>What the slighter holds against you, in a sentence: the grievance the regard book keeps (<see cref="TableSystem.Why"/>); a
    /// quarrel handed down, with whose it was; and slights that only breed slights, said by what has passed between you (the Imperial Court
    /// playthrough, 2026-12-18: "it comes down to old slights, given and returned" from four heads of house in one game, and "what the head
    /// before you did" with no head named).</summary>
    private static string SlightRoot(World w, Character me, House house, Character by, SlightDealt sl)
    {
        string first = by.Name.Split(' ')[0], him = Pronoun.Him(by), he = Pronoun.He(by), why = TableSystem.Why(w, by.Id, me.Id, against: true);
        if (why == "what the head before you did")
        {
            var old = RegardBook.Notes(w, by.Id, me.Id).Where(n => n.Cause == RegardBook.Inherited && n.Amount < 0).OrderBy(n => n.Amount).Select(n => w.Char(n.Detail)).FirstOrDefault(c => c != null);
            if (old != null)
                return old.HouseId == house.Id ? $"{first}'s quarrel was with {old.Name}, and it passed to you with the house."
                    : $"{first} took up {old.Name}'s quarrel with your house, and has kept it.";
        }
        if (why != "slights") return $"With {first}, it comes down to {why}.";
        int theirs = w.SlightsDealt.Count(o => o != sl && o.ById == by.Id && o.Turn <= sl.Turn && w.Char(o.ToId)?.HouseId == house.Id);
        int back = w.SlightsDealt.Count(o => o.ById == by.Id && o.Answer == SlightSystem.InKind && w.Char(o.ToId)?.HouseId == house.Id)
            + w.SlightsDealt.Count(o => o.ById == me.Id && o.ToId == by.Id);
        return back > 0 ? $"With {first}, it is slight for slight now: your house has paid {him} back {Counted.Often(back)}, and {he} {Pronoun.Verb(by, "have", "has")} let none of it go."
            : theirs > 0 ? $"With {first}, there is no quarrel older than the slights themselves, and each one makes the next come easier."
            : $"{first} has never said what {he} {Pronoun.Verb(by, "hold", "holds")} against you, and this is as near as {he} has come to saying it.";
    }

    /// <summary>Who brings the news of the agents, and what they say (round 3: "'Agents of House Corwin' is still a form"): the house's
    /// spymaster, or a clerk where it has none, in one of three tellings by a hash of the scheme.</summary>
    public static string AgentsSay(World w, Character me, House house, Character owner, SchemeFound f)
    {
        var spy = house.Duties.FirstOrDefault(d => d.Role == HouseholdSystem.Spymaster) is { } duty ? w.Char(duty.HolderId) : null;
        if (spy != null && (!spy.Alive || spy.Id == me.Id)) spy = null;
        string first = owner.Name.Split(' ')[0];
        string[] says =
        {
            $"“We took one of them on the back stair. {first}'s people, and not much ashamed of it.”",
            $"“They paid in their own house's coin, which was careless of them. It was {first}.”",
            $"“The one we caught talked before anyone asked a thing. They always do, the cheap ones.”",
        };
        string said = says[(int)(FaceCast.Hash(f.Id + ":agents") % (uint)says.Length)];
        return spy != null
            ? $"{spy.Name}, your spymaster, shuts the door before {Pronoun.He(spy)} speaks. {said}"
            : $"A clerk of the household brings you a name and a written confession. {said}";
    }

    // ---------------- one of the house is charged, as one of the powerful ----------------
    private static void PowerfulCharges(World w, TurnController tc, OfficeCatalog offices, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var c in ChargeSystem.Touching(w, house.Id).Where(x => x.HouseId == house.Id))
        {
            var who = w.Char(c.AccusedId); if (who is not { Alive: true }) continue;
            bool self = who.Id == me.Id, sentenced = c.Sentence == ChargeSystem.LayDown; string name = self ? "you" : who.Name;
            // one report for one charge, with every answer in it: whether to stand trial and who answers it, admitting it, exile, crossing
            // (persona playtest round 1, H-18: "Charged as One of the Powerful" and then "A Charge Against You" for the same charge)
            if (!sentenced && c.PleaderId.Length > 0) continue;   // someone is to answer it: nothing more is asked (the courts' panel still offers exile)
            var accuser = w.House(c.AccuserId); string by = accuser?.Name ?? "A house";
            var answers = new List<QuestionAnswer>();
            QuestionAnswer A(string answer, string label, IReadOnlyList<StakeItem> items, string says, string? warn = null)
            {
                var cmd = new AnswerChargeCommand(me.Id, c.Id, answer, tc.Charges);
                return new QuestionAnswer(answer, label, cmd, cmd.Refusal(ctx), items, says, warn);
            }
            var crossItems = new[] { new StakeItem("war", "eagle-emblem", 0, "Civil war", "A civil war for the Republic", false) };
            const string CrossSays = "The house marches on the capital with its general, and the Republic's courts do not hear the charge.";
            if (sentenced)
            {
                answers.Add(A(ChargeSystem.LayDown, "Lay the command down", new[] { new StakeItem("barred", "padlock", -CaesarSystem.BarredYears, Counted.Years(CaesarSystem.BarredYears), "No command for " + Counted.Years(CaesarSystem.BarredYears), false) },
                    "The fleets are left without an admiral, and no command may be held for " + Counted.Years(CaesarSystem.BarredYears) + "."));
                answers.Add(A(ChargeSystem.Cross, "March on the capital", crossItems, CrossSays, "This cannot be taken back: it is war with the Senate"));
            }
            else
            {
                foreach (var a in w.LivingCharacters().Where(x => x.HouseId == house.Id && x.Age >= DynastySystem.AgeOfMajority).OrderByDescending(LadderSystem.Craft).ThenBy(x => x.Id, StringComparer.Ordinal).Take(2).ToList())
                {
                    var plead = new ChargeCommand(me.Id, ChargeCommand.Plead, c.Id, offices, a.Id); string? no = plead.Refusal(ctx);
                    string label = a.Id == me.Id ? (self ? "Stand trial, and answer it yourself" : "Answer it yourself") : (self ? "Stand trial, with " + a.Name + " to answer it" : "Send " + a.Name + " to answer it");
                    answers.Add(new QuestionAnswer("plead:" + a.Id, label, plead, no, new[] { PoolCost(w, me, Pool.Influence, LadderSystem.PleadInfluence) },
                        no == null ? "It is heard at the end of the year by the praetor named. " + Cap(LadderSystem.ChargePleadSays(w, c, a)) + "." : ""));
                }
                if (c.Answer != ChargeSystem.Trial && answers.All(x => x.Refusal != null))
                    answers.Add(A(ChargeSystem.Trial, self ? "Stand trial" : "Have " + Pronoun.Him(who) + " stand trial", Array.Empty<StakeItem>(), "It is heard at the end of the year by the praetor named, as any charge is, with nobody to answer it."));
                var admit = new ChargeCommand(me.Id, ChargeCommand.Admit, c.Id, offices);
                var admitItems = new List<StakeItem> { Credits(house, -LadderSystem.FineCredits), Legitimacy(house, -LadderSystem.AdmitLegitimacy) };
                if (w.House(c.AccuserId) is { } acc && Economy.HeadOf(w, acc) is { } ah) admitItems.Add(Regard(w, ah, me, -LadderSystem.AdmitRegard));
                answers.Add(new QuestionAnswer("admit", self ? "“It is true, and the house will pay for it.” Admit it." : "“It is true. The house will pay what is owed.” Admit it.", admit, admit.Refusal(ctx), admitItems, Cap(Said(LadderSystem.AdmitSays(w, who), who, self))));
                answers.Add(A(ChargeSystem.ExileAnswer, self ? "Go into exile" : "Send " + Pronoun.Him(who) + " abroad", new[] { Legitimacy(house, -(ChargeSystem.ExileLegitimacy * (who.Id == Economy.HeadOf(w, house)?.Id ? 2 : 1))) },
                    "The charge is not heard. " + (self ? "Your" : Pronoun.HisCap(who)) + " offices and commands lapse at once, and " + (self ? "you live" : Pronoun.He(who) + " " + Pronoun.Verb(who, "live", "lives")) + " at a nation's court beyond the Reach until the Senate votes " + (self ? "you" : Pronoun.Him(who)) + " home."));
                answers.Add(A(ChargeSystem.Cross, "March on the capital", crossItems, CrossSays, "This cannot be taken back: it is war with the Senate"));
            }
            if (answers.All(x => x.Refusal != null)) continue;   // nothing the head can say to it (one who answers it as they think fit): it stays on the courts' panel
            list.Add(new Question
            {
                Key = Powerful + ":" + c.Id, Kind = Powerful, Scene = "court", Due = sentenced ? c.AnswerBy : w.Turn,
                Title = sentenced ? (self ? "Convicted in Command" : who.Name + " Is Convicted in Command") : self ? "Charged as One of the Powerful" : by + " Charges " + who.Name,
                Body = sentenced
                    ? $"The court has found against {name}, and ordered the command laid down by the end of year {c.AnswerBy}. Lay it down, or the house takes up arms against the Senate."
                    : $"{by} charges {name}{(LadderSystem.DeedOf(w, c) is { } deed ? ", who " + LadderSystem.DeedSays(w, offices, deed) : "")}. {(self ? "You are" : who.Name + " is")} {ChargeSystem.PowerfulWhy(w, who)}, and a charge against one of the powerful waits a year.\n"
                      + "Stand trial and send someone to answer it, admit it and pay, go into exile beyond the Reach, or take up arms against the Senate: it is a cause for it, as a recall is.",
                Lapse = sentenced ? $"Left alone by the end of year {c.AnswerBy}, the court's officers take the command and the house loses {ChargeSystem.TakenLegitimacy} legitimacy."
                                  : "Left unanswered, the charge is heard at the end of the year by the praetor named.",
                Cast = Roles(("accused", self ? null : who.Id), ("accuser", accuser != null ? Economy.HeadOf(w, accuser)?.Id : null)),
                Go = "senate:ladder", GoSays = "See the courts, in the Senate", Answers = answers,
            });
        }
    }

    // ---------------- a house asks you to step down ----------------
    private static void Seats(World w, TurnController tc, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        var cat = content.Holdings;
        foreach (var d in w.SeatDemands.Where(x => x.AgainstId == house.Id).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var planet = w.Holding(d.HoldingId); var asker = w.House(d.ById); if (planet == null || asker == null || d.Province >= planet.Provinces.Count) continue;
            bool world = d.Province == 0; string what = ProvinceSystem.What(planet, d.Province); var head = Economy.HeadOf(w, asker);
            string forWhom = d.ForId == d.ById ? "itself" : d.ForId == house.Id ? "you" : w.House(d.ForId)?.Name ?? "another house";
            int due = d.Turn + cat.Provinces.AnswerYears, mine = FleetSystem.StrengthOf(w, house.Id), theirs = FleetSystem.StrengthOf(w, asker.Id);
            var answers = new List<QuestionAnswer>();
            var step = new AnswerSeatDemandCommand(me.Id, d.Id, true, cat);
            var stepItems = new List<StakeItem> { world ? new StakeItem("world", "ringed-planet", -1, "−1", planet.Name + " is no longer yours", false) : new StakeItem("province", "planet", -1, "−1", what + " is no longer yours", false) };
            if (world) { stepItems.Add(Legitimacy(house, cat.Provinces.StepDownLegitimacy)); stepItems.Add(new StakeItem("rank", "crown", -1, "Fallen", "The house is a rung the lower", false)); }
            answers.Add(new QuestionAnswer("step_down", world ? "“Let them have it. It is not worth the house.” Step down." : "“Let them have it. It is not worth a war.” Step down.", step, step.Refusal(ctx), stepItems,
                world ? $"You give up {planet.Name} to {forWhom}, and hold a province of it under the house that rises. Your house is a rung the lower, and your name the less for it." : $"You give up {Counted.Mid(what)} to {forWhom}. It is gone."));
            var stand = new AnswerSeatDemandCommand(me.Id, d.Id, false, cat);
            answers.Add(new QuestionAnswer("stand", theirs > mine ? "“Let them come and take it, if they can.” Stand, and fight." : "“It is ours. Tell them so.” Stand, and fight.", stand, stand.Refusal(ctx), new[] { War(asker) },
                $"You keep {Counted.Mid(what)}, and it is war with {asker.Name}: {Counted.Hulls(theirs)} to your {mine}.", Warn: theirs > mine ? $"{asker.Name} has {Counted.Hulls(theirs)} to your {mine}" : null));
            foreach (var (how, label) in new[] { (ProvinceSystem.Coin, "“Everything has a price. Find theirs.” Buy them off."), (ProvinceSystem.Court, "“Let the praetors say whose it is.” Take it to the praetor's court."), (ProvinceSystem.Bench, "“The bench owes us this. Call it in.” Have your bench stand behind you.") })
            {
                if (how == ProvinceSystem.Court && w.IsImperium) continue;   // there is no praetor's court under a throne
                var other = new AnswerDemandOtherwiseCommand(me.Id, d.Id, how, cat, tc.Senate); string? no = other.Refusal(ctx);
                var items = how == ProvinceSystem.Coin ? new List<StakeItem> { Credits(house, -ProvinceSystem.BuyOffPrice(planet, d)) }
                    : how == ProvinceSystem.Court ? new List<StakeItem> { PoolCost(w, me, Pool.Influence, ProvinceSystem.CourtInfluence), Credits(house, -ProvinceSystem.CourtFee) }
                    : head != null ? new List<StakeItem> { Regard(w, head, me, -ProvinceSystem.BenchRegard) } : new List<StakeItem>();
                // what the bench asks back, shown as a chip and not only said (round 4, the newcomer, D15: "shows no odds and no risk, only −5 regard")
                if (how == ProvinceSystem.Bench && FactionSystem.Of(w, house.Id) is { } benchOf && benchOf.LeaderHouseId != house.Id && w.House(benchOf.LeaderHouseId) is { } leads)
                    items.Add(new StakeItem("favour", "shaking-hands", -1, "Favour", $"Your house owes {leads.Name} a favour: a vote on its next motion, or its head thinks the worse of you", false));
                answers.Add(new QuestionAnswer(how, label, other, no, items, no == null ? other.Says(w) : ""));
            }
            list.Add(new Question
            {
                Key = Seat + ":" + d.Id, Kind = Seat, Title = "A Demand to Step Down", Scene = "audience", Due = due,
                // the reason straight after the asking, where "it" can only be the house that asks; then what is held, by name (the Risen Officer run:
                // "It is yours for life. You have given it no cause: it has no other war to fight", the first "it" a province and the rest a house)
                // the demand as it is made, by whom and in their words (the owner's playtest of 2026-12-17: the card listed what you could do and
                // nobody of the house that asked said a word); what each answer does is on the answer
                Body = $"{asker.Name} asks you to give up {Counted.Mid(what)}{(world ? "" : ", a province of " + planet.Name)}, for {forWhom}.{(d.Why.Length > 0 ? " " + Cap(d.Why) + "." : "")} {(world ? "The world" : "The province")} is yours for life.\n"
                     + DemandMade(d.Id, head, asker, theirs, mine)
                     + (world ? " Give up the world, and the house holds a province of it under the house that rises, a rung the lower." : ""),
                Facts = $"{asker.Name} has {Counted.Hulls(theirs)} to your {mine}.",
                Lapse = $"Left unanswered by the end of {YearSays(due, w.Turn)}, it is taken for defiance, and that too is war with {asker.Name}.",
                Cast = Roles(("asks_for_it", head?.Id)), Answers = answers, Go = "galaxy:" + planet.SystemId, GoSays = "See " + planet.Name + " on the map",
            });
        }
    }

    /// <summary>How a demand to step down is put, and in what words: by an envoy, a letter carried by a captain, or the head across a table;
    /// and what is said turns on who has the ships.</summary>
    private static string DemandMade(string id, Character? head, House asker, int theirs, int mine)
    {
        uint h = FaceCast.Hash(id + ":demand");
        string line = theirs > mine ? "“I have the ships, and you know I have them. Let us not make each other prove it.”"
            : theirs * 2 >= mine ? "“I would rather have it by your word than by war. I will have it either way.”"
            : "“You could fight me for it. Think first what else it would cost you.”";
        if (head == null) return $"The demand comes sealed with {Counted.Whose(asker.Name)} seal, and says it plainly. {line}";
        return (h % 3) switch
        {
            0 => $"{head.Name} sends it by an envoy in {Counted.Whose(asker.Name)} colours, who reads it standing and does not sit when offered a chair. {line}",
            1 => $"{head.Name} writes it in {Pronoun.His(head)} own hand, and has the letter carried in by a captain, not a clerk, which says something of its own. {line}",
            _ => $"{head.Name} puts it to you {Pronoun.Himself(head)}, across a table in neutral rooms, without raising {Pronoun.His(head)} voice. {line}",
        };
    }

    // ---------------- a suit or a charge awaiting a plea ----------------
    /// <summary>Why this one is sent to plead: the house's Advocate because it is their work, one who knows the law for that, a good speaker for
    /// that, and anyone else for want of better (a buyer, 2026-12-24: "knows the law" said of someone with no law at all).</summary>
    private static string PleaderIs(House house, Character a) =>
        house.Duties.Any(d => d.HolderId == a.Id && d.Role == HouseholdSystem.Advocate) ? $"“This is what {First(a)} is Advocate for. Send {Him(a)}.”"
        : a.CareerTrack == "law" && a.CareerRank > 0 ? $"“{First(a)} has made a living in those courts. Let {Him(a)} speak for the house.”"
        : a.Skill("law") >= 3 ? $"“{First(a)} knows the law. Let {Him(a)} speak for the house.”"
        : a.Skill("oratory") >= 3 ? $"“{First(a)} is no lawyer, but can hold a room. Send {Him(a)}.”"
        : $"“{First(a)} is no advocate, but nobody shouts {Him(a)} down. Send {Him(a)}.”";

    private static void Docket(World w, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        var offices = content.Offices; if (!LadderSystem.Active(w, offices)) return;
        var pleaders = w.LivingCharacters().Where(x => x.HouseId == house.Id && x.Age >= DynastySystem.AgeOfMajority).OrderByDescending(x => house.Duties.Any(d => d.HolderId == x.Id && d.Role == HouseholdSystem.Advocate)).ThenByDescending(LadderSystem.Craft).ThenBy(x => x.Id, StringComparer.Ordinal).Take(2).ToList();
        foreach (var e in Presentation.Docket.Of(w, offices, house.Id))
        {
            if (e.Kind == Presentation.Docket.Against && e.Pleader.Length == 0 && w.OfficeWork.FirstOrDefault(x => x.Id == e.Id) is { } b)
            {
                var other = w.House(e.OtherId); string otherName = other?.Name ?? "another house"; bool forUs = e.Good; int stake = e.Sum, half = stake / 2;
                var answers = new List<QuestionAnswer>();
                foreach (var a in pleaders)
                {
                    var plead = new SuitCommand(me.Id, SuitCommand.Plead, b.Id, a.Id); string? no = plead.Refusal(ctx);
                    answers.Add(new QuestionAnswer("plead:" + a.Id, a.Id == me.Id ? "“I will answer it myself, before the praetor.” Plead it yourself." : Voiced(PleaderIs(house, a), "Send " + a.Name + " to plead."), plead, no, new[] { PoolCost(w, me, Pool.Influence, LadderSystem.PleadInfluence) },
                        (a.Id == me.Id ? "Your " : a.Name + "'s ") + LadderSystem.PleadSays(w, b, a) + "."));
                }
                var settle = new SuitCommand(me.Id, SuitCommand.Settle, b.Id); string? noTerms = settle.Refusal(ctx);
                // terms the other side will not pay show no sum beside the reason: "+700 credits" on an answer that cannot be taken read as a
                // promise (the playtest of 2026-12, B4 and I3: "would rather be heard than pay" beside "+700 credits")
                answers.Add(new QuestionAnswer("settle", forUs ? "“Take what they offer, and let it end.” Take terms." : "“Offer them half, and let it end there.” Come to terms.", settle, noTerms, noTerms != null ? Array.Empty<StakeItem>() : new[] { Credits(house, forUs ? LadderSystem.TermsOf(w, b) : -half) },   // what is offered is what is paid (persona playtest E1)
                    noTerms != null ? "" : LadderSystem.TermsSays(w, b, house.Id)));
                if (!b.Countered)
                {
                    var counter = new SuitCommand(me.Id, SuitCommand.Counter, b.Id); string? no = counter.Refusal(ctx);
                    answers.Add(new QuestionAnswer("counter", "“If they want a court, they can have one.” Counter-sue.", counter, no, new[] { Credits(house, -LadderSystem.FeeOf(stake)), Clout(house, -LadderSystem.CounterClout) },
                        $"Your own claim on the same matter. What turns on it doubles to {Money.Credits(stake * 2)}: if you win, {otherName} pays you that, and if you lose you pay it."));
                }
                // the old way: two people in a circle of chalk, in place of the hearing (DuelCalls)
                var blade = new SuitCommand(me.Id, SuitCommand.Blade, b.Id); string? noBlade = blade.Refusal(ctx); var across = DuelCalls.SuitFoe(w, b); int bladeOdds = across != null ? FeudSystem.DuelOdds(me, across) : 0;
                answers.Add(new QuestionAnswer("blade", Voiced("“There is an older way to settle it. Ask them if they remember it.”", "Offer them the circle, blade to blade."), blade, noBlade, noBlade != null || across == null ? Array.Empty<StakeItem>() : new[] { new StakeItem("duel", "crossed-sabres", bladeOdds, "win " + SchemeSystem.In100(bladeOdds), $"About how often a hand like yours beats one like {across.Name}'s", true) },
                    across == null ? "" : $"No praetor, and no appeal. You fight {across.Name} yourself, in a circle chalked on the floor of the court. Whoever is driven over the line or cut deeply has lost, and pays the whole {Money.Credits(stake)}, whatever the law says."));
                var plaintiff = other != null ? Economy.HeadOf(w, other) : null;
                list.Add(new Question
                {
                    Key = Suit + ":" + b.Id, Kind = Suit, Title = "A Suit Against the House", Scene = "court", Due = b.Turn + 1,
                    Body = SuitOpens(w, b.Id, otherName, e.Over, Money.Credits(stake)) + SuitSigned(w, me, plaintiff) + SuitBefore(w, e.OtherId, house.Id) + $" {e.Judge}, praetor, hears it {e.Heard}{(e.JudgeIs.Length > 0 ? ", and is " + e.JudgeIs : "")}{LadderSystem.LeansSays(w, b, house.Id)}.{JudgeTie(w, me, LadderSystem.JudgeOf(w, b))}\n{e.Law} "
                         + LadderSystem.RuledSays(w, b, house.Id),
                    // what it concerns is the matter and its stake; who pleads goes on a line of its own (the persona playtest, B-19)
                    Facts = $"The matter: {e.Over}, with {Money.Credits(stake)} on it, brought by {otherName}.\nWho pleads: nobody of your house yet. Pleading costs {LadderSystem.PleadInfluence} influence, and goes by law and oratory.",
                    Lapse = "Left unanswered, it is heard as it stands, with nobody to plead for you.",
                    Cast = Roles(("brings_the_suit", plaintiff?.Id), ("praetor", LadderSystem.JudgeOf(w, b)?.Id)), Answers = answers, Go = "senate:ladder", GoSays = "See it on the Senate's courts",
                });
            }
            else if (e.Kind == Presentation.Docket.Charge && e.Pleader.Length == 0 && w.Indictments.FirstOrDefault(x => x.Id == e.Id) is { } c && w.Char(c.AccusedId) is { } who
                     && !c.Powerful)   // a charge against the powerful is asked in one report, with whether to stand trial at all (PowerfulCharges)
            {
                bool you = who.Id == me.Id; var accuser = w.House(c.AccuserId); var d = LadderSystem.DeedOf(w, c);
                string over = you && d != null ? "that you " + LadderSystem.DeedSays(w, offices, d) : e.Over;
                var answers = new List<QuestionAnswer>();
                foreach (var a in pleaders)
                {
                    var plead = new ChargeCommand(me.Id, ChargeCommand.Plead, c.Id, offices, a.Id); string? no = plead.Refusal(ctx);
                    answers.Add(new QuestionAnswer("plead:" + a.Id, a.Id == me.Id ? "“I will answer it myself.” Answer it yourself." : Voiced($"“Let {First(a)} answer it for the house.”", "Send " + a.Name + " to answer it."), plead, no, new[] { PoolCost(w, me, Pool.Influence, LadderSystem.PleadInfluence) },
                        no == null ? Cap(LadderSystem.ChargePleadSays(w, c, a)) : ""));
                }
                var admit = new ChargeCommand(me.Id, ChargeCommand.Admit, c.Id, offices);
                var admitItems = new List<StakeItem> { Credits(house, -LadderSystem.FineCredits), Legitimacy(house, -LadderSystem.AdmitLegitimacy) };
                if (accuser != null && Economy.HeadOf(w, accuser) is { } ah) admitItems.Add(Regard(w, ah, me, -LadderSystem.AdmitRegard));
                answers.Add(new QuestionAnswer("admit", you ? "“It is true, and the house will pay for it.” Admit it." : "“It is true. The house will pay what is owed.” Admit it.", admit, admit.Refusal(ctx), admitItems, Cap(Said(LadderSystem.AdmitSays(w, who), who, you))));
                list.Add(new Question
                {
                    Key = Charge + ":" + c.Id, Kind = Charge, Title = you ? "A Charge Against You" : "A Charge Against " + First(who), Scene = "court", Due = c.Turn + 1,
                    Body = $"{accuser?.Name ?? "A house"} has brought a charge against {(you ? "you" : Kinship.Said(w, who))}: {over}. {e.Judge}, praetor, hears it {e.Heard}{(e.JudgeIs.Length > 0 ? ", and is " + e.JudgeIs : "")}.\n{Said(e.Law, who, you)}",
                    Facts = $"The matter: {over}, brought by {accuser?.Name ?? "a house"}.\nWho answers: nobody yet. Answering it costs {LadderSystem.PleadInfluence} influence, and goes by law and oratory.",
                    Lapse = "Left unanswered, it is heard as it stands, with nobody to answer for " + (you ? "you" : Him(who)) + ".",
                    Cast = Roles(("brings_the_charge", accuser != null ? Economy.HeadOf(w, accuser)?.Id : null), ("accused", you ? null : who.Id)), Answers = answers, Go = "senate:ladder", GoSays = "See it on the Senate's courts",
                });
            }
        }
    }

    // ---------------- a hearing or an appeal before your bench; the case, the works or the accounts of your office ----------------
    private static void Benches(World w, ContentDatabase content, CommandContext ctx, Character me, List<Question> list)
    {
        var offices = content.Offices; var policy = content.Policies;
        // a chore kept every year as last year, and routine this year, does not open: it is done at the year's end (persona playtest round 1, H-03)
        bool Kept(OfficeBusiness b) => LadderSystem.KeptFor(w, offices, me, b) is { choice: not null, refusal: null };
        if (LadderSystem.DutyOf(w, me.Id, LadderSystem.Hearing, LadderSystem.Appeal) is { } bench && !Kept(bench))
        {
            bool appeal = bench.Kind == LadderSystem.Appeal;
            list.Add(new Question
            {
                Key = Bench + ":" + bench.Id, Kind = Bench, Title = appeal ? "An Appeal Before Your Bench" : LadderSystem.HearingTitle(w, bench), Scene = "court", Due = w.Turn,
                Body = LadderSystem.DutySays(w, policy, bench),
                // what the houses in it think of you, and what is lost by leaving it (the owner's playtest of 2026-12-16: "no context")
                Facts = appeal ? LadderSystem.AppealFacts(w, bench, me) : "",
                Lapse = appeal ? $"Left unheard by the end of the year, the ruling stands as {w.Char(bench.SubjectId)?.Name ?? "the praetor"} gave it, and the commons think the less of your house for a bench that sat on it."
                    : "Left unheard by the end of the year, the case is struck off unheard, and the commons think the less of your house for it.",
                // who is before the bench, on the card beside you (the Circling Heir playthrough: the appeal showed only the judge)
                Cast = appeal ? Roles(("appeals", w.House(bench.HouseA) is { } ah ? Economy.HeadOf(w, ah)?.Id : null), ("praetor", bench.SubjectId))
                    : Roles(("before_the_court", w.House(bench.HouseA) is { } hh ? Economy.HeadOf(w, hh)?.Id : null)),
                Go = "senate:duties", GoSays = "See your duties, in the Senate",
                Answers = LadderSystem.ChoicesOf(offices, bench).Select(ch => { var cmd = new DutyCommand(me.Id, bench.Kind, ch, offices, policy); return new QuestionAnswer(ch, appeal ? LadderSystem.AppealLabel(w, bench, ch) : LadderSystem.HearingLabel(w, bench, ch), cmd, cmd.Refusal(ctx), LadderSystem.StakesOf(w, content, bench, ch), LadderSystem.DutyChoiceSays(w, policy, bench, ch)); }).ToList(),
                Standing = bench.Kind == LadderSystem.Hearing ? LadderSystem.Hearing : "",
            });
        }
        if (LadderSystem.BusinessOf(w, me.Id) is { } work && !Kept(work))
        {
            list.Add(new Question
            {
                Key = Office + ":" + work.Id, Kind = Office, Title = work.Kind == LadderSystem.Case ? LadderSystem.CaseTitle(work) : work.Kind == LadderSystem.Works ? "The Works of Your Office" : "The Accounts of Your Office",
                Scene = work.Kind == LadderSystem.Case ? "court" : work.Kind == LadderSystem.Works ? "world" : "dispatch", Due = w.Turn,
                Body = LadderSystem.Says(w, offices, work), Facts = LadderSystem.CaseFacts(w, work, me),
                Lapse = "Left undone by the end of the year, the clerks close it, and it is noticed.",
                Go = "senate:ladder", GoSays = "See the ladder of offices, in the Senate",
                Answers = LadderSystem.ChoicesFor(work.Kind).Select(ch => { var cmd = new LadderCommand(me.Id, LadderCommand.Decide, me.Id, ch, offices); return new QuestionAnswer(ch, LadderSystem.CaseLabel(w, work, ch), cmd, cmd.Refusal(ctx), LadderSystem.StakesOf(w, content, work, ch), LadderSystem.ChoiceSays(w, work, ch)); }).ToList(),
                Standing = work.Kind,
            });
        }
    }
    /// <summary>The office's choices in the words the ladder of offices gives them (LadderPanel).</summary>
    private static string BusinessLabel(string choice) => LadderSystem.BusinessLabel(choice);

    // ---------------- a suitor asks for a hand ----------------
    private static void Suitors(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var s in w.Courtships.Where(x => x.Incoming).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var suitor = w.Char(s.SuitorId); var kin = w.Char(s.TargetId); if (suitor is not { Alive: true } || kin is not { Alive: true }) continue;
            var sh = w.House(suitor.HouseId); bool you = kin.Id == me.Id; int due = s.Since + CourtshipSystem.SuitLapseYears;
            var (ok, _, why) = CourtshipSystem.Answer(w, s, CourtshipSystem.Customary, "");
            bool wePay = kin.Sex == "female"; var pay = CourtshipSystem.DowryPays(w, s, CourtshipSystem.Customary); int dowry = pay.Due;
            var accept = new SettleSuitCommand(me.Id, s.Id, SettleSuitCommand.Propose, CourtshipSystem.Customary, "");
            var acceptItems = new List<StakeItem> { new("marriage", "marriage", 1, you ? "weds you" : "weds " + kin.Name, (you ? "You wed " : kin.Name + " weds ") + suitor.Name, true, PersonId: suitor.Id) };
            // the dowry's chip only where the suit can be accepted: a house that cannot pay such a dowry is not shown paying part of it
            // (round 4, the general, I12: "the house cannot pay such a dowry" beside "−1,800 credits"), as leave given shows it (Gives)
            if (ok && dowry > 0 && DowryChip(house, pay, wePay) is { } chip) acceptItems.Add(chip);
            string? acceptNo = (accept.Refusal(ctx) ?? (ok ? null : why)) is { } acceptWhy ? Cap(acceptWhy) : null;
            string? unwilling = !you && s.Favour < 25 ? $"{First(kin)} does not want this match, and will hold it against you" : null;
            var refuse = new SettleSuitCommand(me.Id, s.Id, SettleSuitCommand.Refuse);
            var refuseItems = new List<StakeItem>(); if (sh != null && Economy.HeadOf(w, sh) is { } theirHead) refuseItems.Add(Regard(w, theirHead, me, -8));
            if (!you && s.Favour >= CourtshipSystem.LoveAt) refuseItems.Add(Regard(w, kin, me, -15));
            // a suitor who was refused before says so, and is not asked about as if for the first time (docs/PERSONA_PLAYTEST.md, D13)
            // and refused again, will not ask for that hand again (wish 7: the same suitor three times)
            int before = CourtshipSystem.RefusedIn(w, suitor.Id, kin.Id);
            string again = before > 0 ? $" {Cap(He(suitor))} asked once before, {Counted.Years(w.Turn - before)} ago, and was refused; {He(suitor)} asks again{(CourtshipSystem.TimesRefused(w, suitor.Id, kin.Id) + 1 >= CourtshipSystem.RefusedTimes ? ", and refused now will not ask again" : "")}." : "";
            string wish = you ? "" : s.Favour >= CourtshipSystem.LoveAt ? $" {First(kin)} wants the match." : s.Favour < 25 ? $" {First(kin)} does not want it, and would hold it against you if it were made." : $" {First(kin)} is willing.";
            // one who has asked your leave to marry somebody else says so (the Fallen House run: "Mira is willing" of one suitor in the year
            // Mira asked leave to marry another)
            // one asked for who was married before says so (the Fallen House run: a suitor for Mira three years after the brief said she had
            // married, and the letter as if she never had; her husband had died, and the year's brief said so in a line)
            if (!you && LateSpouse(w, kin) is { } late)
                wish = $" {First(kin)} has been {(kin.Sex == "female" ? "a widow" : "a widower")} since {late.Name} died{(w.DiedIn.TryGetValue(late.Id, out int died) ? $" in year {died}" : "")}." + wish;
            if (!you && s.Favour < CourtshipSystem.LoveAt && OwnMatch(w, kin, suitor.Id) is { } rather)
                wish = $" {First(kin)} has asked your leave to marry {rather.Name} of {CourtshipSystem.HouseSaid(w.House(rather.HouseId))}, and would rather have that match.";
            list.Add(new Question
            {
                Key = Suitor + ":" + s.Id, Kind = Suitor, Title = you ? "A Suitor for Your Hand" : "A Suitor for " + First(kin), Scene = "feast", Due = due,
                Body = SuitorSays(w, s, me, suitor, kin, you) + $"{again}{wish}\n"
                     + $"On custom's terms: the customary dowry{(dowry > 0 ? " of " + CourtshipSystem.DowryOffer(w, s, CourtshipSystem.Customary) : "")}, and the children to carry the name of {CourtshipSystem.HouseSaid(w.House(CourtshipSystem.DefaultNameHouse(w, kin, suitor)))}, as custom gives it. Other terms can be set in Dynasty, under Marriages.",   // whose name, said (the Old Lion playthrough: a daughter and heir matched "on custom's terms" with the name unsaid)
                // the house's figures stand under the prose, not in it (the persona loop, round 3: "of a Proconsul house with a legitimacy of 76")
                Facts = (sh != null ? $"{sh.Name}: {Progression.Title.StyleOf(sh.Title, w.Era)}, legitimacy {sh.Legitimacy}. {First(suitor)} is {suitor.Age}.\n" : "") + (ok ? "On custom's terms, they will agree." : "On custom's terms: " + why + "."),
                Lapse = $"Left unanswered by the end of {YearSays(due, w.Turn)}, the suit is withdrawn, and {sh?.Name ?? "their house"} thinks the worse of you for it.",
                Cast = Roles(("suitor", suitor.Id), ("kin", you ? null : kin.Id)), Go = "dynasty:marriages", GoSays = "Set other terms in Dynasty, under Marriages",
                Answers = new[]
                {
                    // said first in the head's voice, then the act (the owner's playtest of 2026-12-17)
                    new QuestionAnswer("accept", (you ? $"“Tell {First(suitor)} yes.”" : s.Favour < 25 ? $"“{First(kin)} will come round to it. Tell them yes.”" : s.Favour >= CourtshipSystem.LoveAt ? $"“{First(kin)} will be glad of it. Tell them yes.”" : "“It is a good match. Tell them so.”") + " Accept the suit, on custom's terms.", accept, acceptNo, acceptItems, (you ? "You marry " : kin.Name + " marries ") + suitor.Name + " of " + (sh?.Name ?? "another house") + ".", unwilling),
                    new QuestionAnswer("refuse", (you ? $"“Thank {First(suitor)}, and tell {Him(suitor)} no.”" : s.Favour < 25 ? $"“{First(kin)} does not want it, and neither do I.”" : s.Favour >= CourtshipSystem.LoveAt ? $"“I know what {First(kin)} wants. The answer is still no.”" : "“Thank them, and tell them no.”") + " Refuse the suit.", refuse, refuse.Refusal(ctx), refuseItems, $"Their head thinks a little worse of you.{(!you && s.Favour >= CourtshipSystem.LoveAt ? $" {First(kin)} wanted it, and will hold it against you." : "")}"),
                },
            });
        }
    }

    /// <summary>A suit for a hand as a scene (the persona loop, round 3: "The proposal is a contract card", "a Proconsul house with a legitimacy
    /// of 76"): in one of three tellings, the suitor's head at the door, the suitor's own letter, or the house's envoy with a portrait; a line
    /// of speech; what the house is in words; and the suitor's tie to you where the record has one ("Sabina Aurelian, of your year at the
    /// Academy"). The figures are the card's Facts.</summary>
    public static string SuitorSays(World w, Courtship s, Character me, Character suitor, Character kin, bool you)
    {
        var sh = w.House(suitor.HouseId); string house = sh?.Name ?? "another house", first = First(suitor), whose = you ? "your hand" : "the hand of " + Kinship.Said(w, kin);   // not "your sworn man and heir's hand" (the Risen Officer run)
        string tie = Ties.Closest(w, me, suitor), named = tie.Length > 0 ? $"{suitor.Name}, {tie}," : suitor.Name;
        // the house on the throne is said as that, not by its title's word ("an Emperor house", the Institute playthrough, 2026-12-16)
        string standing = sh == null ? "" : ThroneSystem.Emperor(w)?.Id == sh.Id ? $"{house} holds the throne{(Economy.HeadOf(w, sh)?.Id == suitor.Id ? ", and the hand is the sovereign's own" : "")}." : sh.Legitimacy >= 70 ? $"{house} is {Counted.A(Progression.Title.StyleOf(sh.Title, w.Era))} house whose name nobody questions."
            : sh.Legitimacy >= 40 ? $"{house} is {Counted.A(Progression.Title.StyleOf(sh.Title, w.Era))} house of fair standing." : $"{house} is {Counted.A(Progression.Title.StyleOf(sh.Title, w.Era))} house whose name has seen better years.";
        var head = sh != null ? Economy.HeadOf(w, sh) : null; string kinFirst = First(kin);
        bool headAsks = head != null && head.Id != suitor.Id;
        int telling = w.WorldCounters.TryGetValue(SuitToldKey + s.Id, out int kept) && kept >= 0 && kept < SuitTellings && (headAsks || !HeadTold(kept)) ? kept : SuitTellingByHash(s.Id, headAsks);
        // the head who speaks is named in full where the first name is the suitor's or the one asked for (the playthrough: "“Orrin talks of
        // Livia more than is quite proper,” Livia says", House Harker's head and your sister both Livia)
        string speaker = head == null ? "" : head.Name.Split(' ')[0] is var hf && (hf == first || hf == kinFirst) ? head.Name : hf;
        return telling switch
        {
            0 => $"{head!.Name} of {house} comes to your door in person, which a head of house does not do for small things, and asks for {whose} for {(tie.Length > 0 ? named : suitor.Name + ",")} who is {suitor.Age}. "
                 + (you ? $"“{first} has asked for nobody else,” {speaker} says, “and I would like an answer I can take home.” " : $"“{first} talks of {kinFirst} more than is quite proper,” {speaker} says. “We would like to make it proper.” ")
                 + standing,
            1 => $"A letter comes under {Counted.Whose(house)} seal, in {Pronoun.His(suitor)} own hand: {named} asks for {whose}. "
                 + (you ? "“I am told I should not write this myself,” it says. “I am writing it anyway.” " : $"“I know it is you I must ask, and not {kinFirst},” it says. “So I am asking.” ")
                 + $"{standing} The letter is folded small, as if it had been carried about for some days first.",
            2 => $"{Counted.Whose(house)} envoy has brought a portrait of {named} in a travelling case, and sets it on the table facing you. "
                 + $"“The house asks for {whose},” the envoy says, “and would count it an honour.” It sounds like a sentence that has been said at other doors. {standing}",
            // three more, and each suit told in the telling least lately read (the Circling Heir playthrough, 2026-12-16: five suits in seven
            // years, three of them the head at the door, word for word)
            3 => $"{Counted.Whose(house)} steward calls with a list of the house's holdings, very neatly copied, and comes to the point only at the end of it: {head!.Name} asks for {whose} for {(tie.Length > 0 ? named : suitor.Name + ",")} who is {suitor.Age}. "
                 + $"“{first} has been told {Pronoun.He(suitor)} may hope,” the steward says. “I trust I was not premature.” {standing}",
            4 => $"{named} finds you in the crowd after a sitting, walks out beside you, and asks for {whose} before you reach the street. "
                 + (you ? $"“I thought it better said to your face,” {Pronoun.He(suitor)} says. “I am told it is not done. I am told a great many things.” " : $"“I would rather you heard it from me than from somebody at dinner,” {Pronoun.He(suitor)} says. ")
                 + standing,
            _ => $"A note from {house}, three lines long, in a clerk's hand: the house asks for {whose} for {suitor.Name}, and names a day it will call for the answer. "
                 + $"Nothing in it says what {first} thinks of {(you ? "you" : kinFirst)}. {standing} “Short,” your steward says, filing it. “They are very sure, or not at all.”",
        };
    }

    /// <summary>The tellings of a suit for a hand; 0 and 3 are told by the suitor's head, and need one who is not the suitor.</summary>
    public const int SuitTellings = 6;
    private const string SuitToldKey = "suit_telling:", SuitLastToldKey = "suit_told:", SuitToldCount = "suits_told";
    private static bool HeadTold(int telling) => telling is 0 or 3;
    private static int SuitTellingByHash(string id, bool headAsks)
    {
        uint h = 2166136261; foreach (char ch in id) h = (h ^ ch) * 16777619;
        int[] open = headAsks ? new[] { 0, 1, 2, 3, 4, 5 } : new[] { 1, 2, 4, 5 };
        return open[(int)(h % (uint)open.Length)];
    }
    /// <summary>Choose a suit's telling as it is asked, and keep it: the one least lately told to the house, by a hash among those.</summary>
    public static void TellSuit(World w, Courtship s)
    {
        if (w.Char(s.SuitorId) is not { } suitor) return;
        bool headAsks = w.House(suitor.HouseId) is { } sh && Economy.HeadOf(w, sh) is { } head && head.Id != suitor.Id;
        var open = Enumerable.Range(0, SuitTellings).Where(t => headAsks || !HeadTold(t)).ToList();
        int Last(int t) => w.WorldCounters.TryGetValue(SuitLastToldKey + t, out int n) ? n : 0;
        int least = open.Min(Last); var fresh = open.Where(t => Last(t) == least).ToList();
        uint h = 2166136261; foreach (char ch in s.Id) h = (h ^ ch) * 16777619;
        int telling = fresh[(int)(h % (uint)fresh.Count)];
        int seq = w.Counter(SuitToldCount) + 1; w.WorldCounters[SuitToldCount] = seq;
        w.WorldCounters[SuitLastToldKey + telling] = seq; w.WorldCounters[SuitToldKey + s.Id] = telling;
    }

    /// <summary>Leave to marry given on each of the three dowries, as the courtship offers them (the persona playtest, round 1, I-09: "the
    /// dowry here is fixed at 6,000 with no 'None'"): each says what it does to the other family's yes and whether they will agree.</summary>
    private static IEnumerable<QuestionAnswer> Gives(World w, CommandContext ctx, Character me, House house, Courtship s, Character kin, Character t, bool wePay)
    {
        int plain = CourtshipSystem.Terms(w, s, CourtshipSystem.Customary, "");
        foreach (var level in new[] { CourtshipSystem.Customary, CourtshipSystem.None, CourtshipSystem.Rich })
        {
            var (ok, score, why) = CourtshipSystem.Answer(w, s, level, ""); var pay = CourtshipSystem.DowryPays(w, s, level); int lean = CourtshipSystem.Terms(w, s, level, "") - plain;
            var give = new SettleSuitCommand(me.Id, s.Id, SettleSuitCommand.Propose, level, "");
            var items = new List<StakeItem>();
            if (ok) { items.Add(new StakeItem("marriage", "marriage", 1, "weds " + kin.Name, kin.Name + " weds " + t.Name, true, PersonId: t.Id)); if (pay.Due > 0 && DowryChip(house, pay, wePay) is { } chip) items.Add(chip); }
            // their no, on the choice itself and not only under the pointer (the Fallen House playthrough, 2026-12-18: three leaves given
            // with nothing on them, year after year, each refused)
            else if (CourtshipSystem.DowryRefusal(w, s, level) == null)
                items.Add(new StakeItem("marriage", "marriage", 0, "They refuse", why.StartsWith("they will refuse", StringComparison.Ordinal)
                    ? $"{CourtshipSystem.HouseSaid(w.House(t.HouseId))} will refuse: the match stands at {Counted.Figure(score)} with them, and needs {CourtshipSystem.AcceptAt}" : Cap(why), false, PersonId: t.Id));
            string label = level == CourtshipSystem.Customary ? "Give your leave, with the customary dowry" : level == CourtshipSystem.None ? (wePay ? "Give your leave, with no dowry" : "Give your leave, asking no dowry") : (wePay ? "Give your leave, with a rich dowry" : "Give your leave, asking a rich dowry");
            // said to the one who asks first, in the head's voice (the owner's playtest of 2026-12-17)
            string tf = First(t), voiced = (level == CourtshipSystem.Customary ? $"“Marry {tf}, then.”" : level == CourtshipSystem.None ? (wePay ? $"“Marry {tf}. The house can spare nothing more.”" : $"“Marry {tf}. We ask nothing with {Him(t)}.”")
                : wePay ? $"“Marry {tf}, and go richly.”" : $"“Marry {tf}, if they will pay for the honour.”") + " " + label + ".";
            if (voiced.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= RequestVoice.LabelWords) label = voiced;
            string terms = lean == 0 ? "" : $" Their yes {(lean > 0 ? "+" : "−")}{Math.Abs(lean)} against the customary sum.";
            // a dowry the house cannot raise is refused, with what it could raise, and not also warned of as their no
            bool unpaid = CourtshipSystem.DowryRefusal(w, s, level) != null;
            yield return new QuestionAnswer(level == CourtshipSystem.Customary ? "give" : "give_" + level, label, give, give.Refusal(ctx), items,
                unpaid ? "" : (ok ? "They will agree, and the two are married." : "They will refuse, and think a little less of the match for being asked too soon.") + terms, ok || unpaid ? null : "Asked now, " + why);
        }
    }

    /// <summary>How a family that will not agree can be brought round, said beside their no: the head speaks for the match once a year
    /// (a Fallen House playthrough: a sister's leave asked four years running, refused each time, and nothing said of what moves them).</summary>
    private static string Persuade(World w, Courtship s, House? th, bool ok)
    {
        if (ok || th == null || CourtshipSystem.DowryRefusal(w, s, CourtshipSystem.Customary) != null || CourtshipSystem.ActRefusal(w, s, CourtshipSystem.ActFamily) != null) return "";
        return $" You can speak for the match to {th.Name} yourself, once a year, in Dynasty, under Marriages: {WooCommand.Cost(CourtshipSystem.ActFamily)[Pool.Influence]} influence, and their yes +{CourtshipSystem.FamilyGain(w, s)}.";
    }

    // ---------------- kin ask your leave to marry ----------------
    private static void Leaves(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var s in w.Courtships.Where(x => !x.Incoming && x.Own && x.SuitorId != me.Id && x.AskingSince >= 0 && !x.Forbidden && !x.Betrothed).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var kin = w.Char(s.SuitorId); var t = w.Char(s.TargetId); if (kin is not { Alive: true } || t is not { Alive: true }) continue;
            var th = w.House(t.HouseId); int due = s.AskingSince + CourtshipSystem.LeaveWaitYears;
            var (ok, _, why) = CourtshipSystem.Answer(w, s, CourtshipSystem.Customary, "");
            bool wePay = kin.Sex == "female"; int dowry = CourtshipSystem.DowryAmount(w, s, CourtshipSystem.Customary);
            var wait = new SettleSuitCommand(me.Id, s.Id, SettleSuitCommand.Wait);
            var forbid = new SettleSuitCommand(me.Id, s.Id, SettleSuitCommand.BreakOff);
            // a suit for the same hand at the door the same year, said here too (the Fallen House run: two matches for Mira, each question blind to the other)
            string atDoor = w.Courtships.FirstOrDefault(x => x.Incoming && x.TargetId == kin.Id && x.SuitorId != t.Id) is { } door && w.Char(door.SuitorId) is { Alive: true } other
                ? $" {CourtshipSystem.HouseSaid(w.House(other.HouseId))} has asked for {Pronoun.His(kin)} hand for {other.Name} this year as well." : "";
            bool loyal = kin.NatureTraits.Contains("Loyal"); bool mayElope = CourtshipSystem.Wilful(kin) && s.Favour >= CourtshipSystem.ElopeAt && w.FamilyAutonomy >= 1;
            // the same asking, still standing, says what has come of it so far (the Fallen House run: the same words three years running,
            // after a wait and after House Thalen's no)
            string sofar = (s.AskedTurn >= 0 && s.AskedTurn < w.Turn ? $" The match was put to {th?.Name ?? "the other family"} in year {s.AskedTurn}, and refused. They will hear it again this year, if you give your leave again." : "");
            list.Add(new Question
            {
                Key = Leave + ":" + s.Id, Kind = Leave, Title = First(kin) + " Asks Your Leave to Marry", Scene = "family", Due = due,
                Body = $"{Cap(Kinship.Said(w, kin))} wants to marry {t.Name} of {th?.Name ?? "another house"}, and has asked for your leave. {LeaveSaid(w, s, kin, t)}{sofar} {First(t)} {(th != null && Economy.HeadOf(w, th)?.Id == t.Id ? $"heads {th.Name} and answers for it {Pronoun.Himself(t)}: {Pronoun.He(t)} " + (s.Favour >= CourtshipSystem.LoveAt ? Pronoun.Verb(t, "want", "wants") + " the match" : Pronoun.Is(t) + " not yet won") : s.Favour >= CourtshipSystem.LoveAt ? "is arguing for the match at home" : "is not yet won")}.{atDoor}\n"
                     + $"With your leave the match is put to {th?.Name ?? "the other family"} on the terms you give: the customary dowry, none, or a rich one, and whose name the children carry, which custom gives to {CourtshipSystem.HouseSaid(w.House(CourtshipSystem.DefaultNameHouse(w, kin, t)))}. "
                     // the dowry's own sentence, so what the bride's house can raise of it is not read as the other terms (the Risen Officer run)
                     + (dowry > 0 && CourtshipSystem.DowryOffer(w, s, CourtshipSystem.Customary) is { Length: > 0 } customary ? $"The customary dowry is {customary}." : "Custom asks no dowry of this match."),
                Facts = (ok ? "Asked now, on custom's terms, they will agree." : "Asked now, on custom's terms, " + why + ".") + Persuade(w, s, th, ok) + HousePacts.MarriageSays(w, t),   // what the marriage binds (round 2, E-11)
                Lapse = $"Left unanswered by the end of {YearSays(due, w.Turn)}, {First(kin)} gives it up, and holds it against you.",
                Cast = Roles(("kin", kin.Id), ("intended", t.Id)), Go = "dynasty:marriages", GoSays = "Set the children's name in Dynasty, under Marriages",
                Answers = Gives(w, ctx, me, house, s, kin, t, wePay).Concat(new[]
                {
                    new QuestionAnswer("wait", $"“Give it a year, {First(kin)}. If it is still {First(t)}, ask me again.” Ask them to wait.", wait, wait.Refusal(ctx), new[] { Regard(w, kin, me, -CourtshipSystem.WaitRegard) }, $"Neither yes nor no: {First(kin)} waits {Counted.Years(CourtshipSystem.LeaveWaitYears)} more for your answer. It can be said once."),
                    new QuestionAnswer("forbid", loyal ? $"“Not {First(t)}, {First(kin)}. You know why, or you will.” Forbid it." : $"“No. Not {First(t)}, and that is the end of it.” Forbid it.", forbid, forbid.Refusal(ctx), new[] { Regard(w, kin, me, loyal ? -8 : -20) }, $"{First(kin)} will hold it against you{(loyal ? ", a little" : "")}.", mayElope ? $"{First(kin)} is wilful and it has gone far: {He(kin)} may marry anyway" : null),
                }).ToArray(),
            });
        }
    }

    /// <summary>The leave to marry asked in the asker's own words (the owner's playtest of 2026-12-17: the card said what was wanted and
    /// what custom asked, and the one asking never spoke): one of a few, by the suit, and warmer the further it has gone.</summary>
    private static string LeaveSaid(World w, Courtship s, Character kin, Character t)
    {
        string f = First(kin), tf = First(t);
        // refused before by the other family, and asked again: said as asked again, in words that move on each year
        if (s.AskedTurn >= 0 && s.AskedTurn < w.Turn)
            return Told(w, "leave-again", kin.Id,
                $"“They said no last time,” {f} says. “Ask them again. People change their minds; I have watched you change yours.”",
                $"“I know what they said,” {f} says. “I am asking you to ask again.”",
                $"“One more year,” {f} says. “If they say no again, I will stop asking you.”",
                $"“{tf} wrote to me,” {f} says. “I am not going to tell you what it said. Ask them again.”",
                $"“You taught me that a no is where you start,” {f} says. “I did not think that I would have to remind you.”");
        // told to wait, and back: a different telling each year, so the second year is not the first again word for word
        if (s.ToldToWait)
            return Told(w, "leave-waited", kin.Id,
                $"“I have waited, as you asked,” {f} says. “It is still {tf}.”",
                $"“A year,” {f} says. “You said a year. It has been a year, and nothing has changed but the date.”",
                $"“You told me to wait and see whether it would pass,” {f} says. “It has not passed.”",
                $"“I thought I might forget,” {f} says. “I expect that you thought so too. Well, I did try.”",
                $"“I have been very good about it,” {f} says. “I have been so good that people have asked me whether I am ill.”");
        return s.Favour >= CourtshipSystem.LoveAt
            ? Told(w, "leave-love", kin.Id,
                $"“I am not asking you to like the match,” {f} says. “Only to let me make it.”",
                $"“{tf} would have me,” {f} says, “and I would have {Him(t)}. That is the whole of it.”",
                $"“I have thought about it longer than you would believe,” {f} says. “I have not thought of anything else.”",
                $"“I know all that is wrong with {Him(t)},” {f} says. “I could give you a list. I have it by heart.”",
                $"“You are going to ask me what the house gets by it,” {f} says. “It gets me, in a good temper, for the rest of my life.”",
                $"“I am happy,” {f} says, as though owning up to something. “I thought that you ought to be told.”",
                $"“I would marry {Him(t)} in a shed,” {f} says. “I would only rather that you came.”",
                $"“I tried to be sensible,” {f} says. “It lasted from a Tuesday to the Wednesday.”",
                $"“{tf} remembered what I said about the stairs,” {f} says. “In the spring. I had forgotten it myself.”",
                $"“You will say that there are others,” {f} says. “I have met the others. You had them all to dinner.”",
                $"“I have been carrying this letter about for a week,” {f} says, and holds it out. “Read it. Then you will see why I cannot sit still.”",
                $"“I do not need it to be a good match,” {f} says. “I need it to be this one.”",
                $"“When something happens, {tf} is who I want to tell,” {f} says. “That is all. It turns out to be rather a lot.”",
                $"“I practised this in the glass,” {f} says, “and it was much better. I love {Him(t)}. There. The rest was only decoration.”")
            : Told(w, "leave-like", kin.Id,
                $"“It is a good house, and I like {Him(t)},” {f} says. “I think that will do to begin with.”",
                $"“I would rather choose than be chosen for,” {f} says. “I have chosen.”",
                $"“Ask {Counted.Whose(w.House(t.HouseId)?.Name ?? "their house")} terms, at least,” {f} says. “Then say no, if you must.”",
                $"“We talked for an hour, and neither of us looked at the door,” {f} says. “I have been to a great many dinners. I know what that is worth.”",
                $"“{tf} is kind to people who bring the plates,” {f} says. “I have been watching for that.”",
                $"“I do not say that it is a great love,” {f} says. “I say that I would not mind who heard us quarrel.”",
                $"“You will want to know if I am sure,” {f} says. “I am as sure as I have ever been of anything that was not arithmetic.”",
                $"“{tf} lost to me at cards, and asked to be shown how,” {f} says. “Most of them ask for another pack.”",
                $"“I looked for what was wrong with {Him(t)},” {f} says. “I found a laugh like a gate. I can live with a gate.”",
                $"“If it is going to be somebody,” {f} says, “and you have told me that it is, then I should like it to be somebody I can talk to.”",
                $"“{tf} asked what I do all day,” {f} says, “and then listened to the answer, which is a long one.”",
                $"“It would do the house no harm,” {f} says. “I have worked it out on paper. I left the part about liking {Him(t)} until the end.”",
                $"“We do not agree about anything,” {f} says. “It was the best evening that I have had this year.”",
                $"“I would sooner that you asked now,” {f} says, “while it is only a good idea, and I can still be calm about it.”");
    }

    // ---------------- what kin ask of you ----------------
    private static void Requests(World w, TurnController tc, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        var sys = tc.Ambitions;
        foreach (var c in AmbitionSystem.Members(w, house).Where(x => !FleetSystem.Captive(x) && x.Pursuit is { Request.Length: > 0 } p && !AmbitionSystem.WonSince(x, p)).OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            var u = c.Pursuit!; int due = u.RequestSince + AmbitionSystem.RequestYears; bool heir = u.Request.Contains("heir");
            var grant = new AmbitionCommand(me.Id, AmbitionCommand.Grant, c.Id, sys); var later = new AmbitionCommand(me.Id, AmbitionCommand.Later, c.Id, sys); var no = new AmbitionCommand(me.Id, AmbitionCommand.Refuse, c.Id, sys);
            // one who asks to be named heir is set before someone: say who loses by it, and what the one who asks is like (docs/QOL_PLAYTEST.md, item 15)
            var loser = heir ? AmbitionSystem.PassedOverBy(w, me, c) : null;
            var stakes = new List<StakeItem> { Regard(w, c, me, AmbitionSystem.GrantRegard) }; if (loser != null) stakes.Add(Regard(w, loser, me, -AmbitionSystem.PassedOverRegard));
            // a stake shows all it takes: the credits, and what the venture it founds costs besides (docs/PERSONA_PLAYTEST.md B10)
            if (u.Request == AmbitionSystem.Stake && int.TryParse(u.RequestArg, out int staked) && staked > 0)
            {
                stakes.Add(Credits(house, -staked, sys.StakeFounds(w, c, ctx) is { BuildTurns: > 1 } built ? "the stake, " + AmbitionSystem.StakeShares(built) : "the stake"));
                var more = sys.StakeAlsoTakes(w, c, ctx); foreach (var r in Resource.All) if (more.Get(r) > 0) stakes.Add(Goods(house, r, -more.Get(r)));
            }
            if (u.Request == AmbitionSystem.Word) stakes.Add(PoolCost(w, me, Pool.Influence, AmbitionSystem.WordInfluence));   // the word spoken costs this year's influence, shown as it is booked (H-23)
            string costs = sys.GrantCosts(w, c, ctx);
            // and what the venture would earn and when it would pay back, as the venture table reckons it (the persona playtest, round 2, M-02)
            var prospect = sys.StakeOpening(w, c, ctx) is { } open ? VentureProspect.Of(tc, content, house, open.def, open.systemId) : null;
            // a venture whose earnings move with war and peace says so, or a year of war reads as its every year (the Imperial Court playthrough:
            // an Insurance House that "would earn nothing a year and never pay back", in a year of war, when peace pays it 400 a year more)
            string swing = sys.StakeOpening(w, c, ctx) is { } swung ? CourtProjection.SwingSaid(swung.def) : "";
            // the word asked for, said for what it is: the rank it would make them, in their own service, and in their own words, by the
            // year (round 4, the family player, R10: "asks you to speak for his promotion" a dozen times, never saying to what)
            string rises = "", asks = "";
            if (u.Request == AmbitionSystem.Word && content.Careers.RankName(c.CareerTrack, c.CareerRank + 1, w.Era) is { Length: > 0 } nextRank)
            {
                string service = content.Careers.ById(c.CareerTrack)?.NameIn(w.Era) ?? "service", now = content.Careers.RankName(c.CareerTrack, c.CareerRank, w.Era) ?? "";
                rises = $" {First(c)} rises to {nextRank}.";
                // and how long they have stood where they are (dynast R4: "He has been Commander for four years")
                int years = DynastySystem.YearsInRank(w, c);
                string stood = now.Length == 0 ? $"{Pronoun.Verb(c, "are", "is")} of no rank in {service}" : $"{Pronoun.Verb(c, "have", "has")} been {Counted.A(now)} in {service} " + (years <= 0 ? "since this year" : $"for {Counted.Years(years)}");
                // the rank named once: the request already says it ("asks you to speak for his promotion to Lieutenant"), so not again here
                bool named = AmbitionSystem.RequestSays(w, c).EndsWith(" to " + nextRank, StringComparison.Ordinal);
                asks = $" {Cap(He(c))} {stood}{(named ? "" : $", and would be {Counted.A(nextRank)}")}. " + (u.Deferred
                    // asked again after a not yet, said as asked again (the Old Lion playthrough, 2026-12-18: an ask word for word a year apart)
                    ? Told(w, "promote-again", c.Id,
                        $"“I have had the year you asked me to have,” {First(c)} says. “Here is what I did with it.”",
                        $"“You said not yet,” {First(c)} says. “I wrote down the date.”",
                        $"“It is about the same thing,” {First(c)} says. “I expect you had guessed that.”",
                        $"“I did what you told me, and waited,” {First(c)} says. “I found that I am not very good at it.”",
                        $"“You wanted to see another year of it,” {First(c)} says. “Well, there it is. I am rather proud of it.”")
                    : Told(w, "promote", c.Id,
                        $"“I have done the work,” {First(c)} says. “I would like it to be seen.”",
                        $"“Others with less to show have risen on a word,” {First(c)} says. “I only ask for the same.”",
                        $"“It need only be a line in a letter,” {First(c)} says, “so long as it is from you.”",
                        $"“I would not ask if the work spoke for itself,” {First(c)} says. “Here it does not.”",
                        $"“I trained the last two they put over me,” {First(c)} says. “I should like not to train a third.”",
                        $"“They read the name before they read the record,” {First(c)} says. “It is your name too. That is why I have come.”",
                        $"“I have not asked you for much,” {First(c)} says. “I went back and counted. It was a horse, and I was nine.”",
                        $"“If you say no, I shall go on as I am,” {First(c)} says. “I only want to have asked.”",
                        $"“There is one place, and there are five of us,” {First(c)} says. “I know what the other four are doing tonight. They are at dinner with somebody.”",
                        $"“I wrote this out,” {First(c)} says, and looks at the paper, and puts it away. “I am good at it. That is all it said.”",
                        $"“You always told us that nothing was owed to us,” {First(c)} says. “I have taken care that this one is.”",
                        $"“My chief has said that I am ready,” {First(c)} says. “My chief has also said that being ready has nothing to do with it.”",
                        $"“Do not do it if you think I am not fit for it,” {First(c)} says. “I mean that. But I think I am.”",
                        $"“I am tired of being told that I am promising,” {First(c)} says.",
                        $"“They will tell you I am too young,” {First(c)} says. “They told the last one the same, and now they salute.”",
                        $"“I could wait,” {First(c)} says. “Everybody who ever waited is still there. I can show you their desks.”"));
            }
            // a command asked for, with what it is and who has it, and in their own words (the Old Lion playthrough: "Your daughter and heir
            // asks for the command of The Lion's Fleet.", and nothing else, the flat line the appeal card was rewritten for)
            if (u.Request == AmbitionSystem.Command && w.Fleets.TryGetValue(u.RequestArg, out var wanted))
            {
                var adm = w.Char(wanted.AdmiralId) is { Alive: true } a && a.Id != c.Id ? a : null;
                int theirs = c.Skill("tactics"), held = adm?.Skill("tactics") ?? 0;
                string ships = $"{Cap(Counted.Mid(wanted.Name))} is {Counted.Hulls(wanted.Strength)}";
                string who = adm == null ? $"{ships}, and nobody commands it." : adm.Id == me.Id ? $"{ships}, and you command it yourself." : $"{ships}, and {adm.Name} commands it.";
                string measure = adm == null || adm.Id == me.Id ? $" {First(c)} has {theirs} in tactics." : $" {First(c)} has {theirs} in tactics to {First(adm)}'s {held}.";
                asks = $" {who}{measure} " + (u.Deferred
                    // asked again after a not yet (the Old Lion playthrough, 2026-12-18: the same words in years 10 and 11)
                    ? Told(w, "command-again", c.Id,
                        $"“You told me to wait,” {First(c)} says. “I have waited, and the ships have not got any better without me.”",
                        $"“I went and stood on the dock,” {First(c)} says. “I do that most weeks now. I thought you should know.”",
                        $"“You said that I should ask you again,” {First(c)} says. “So this is me, asking you again.”",
                        $"“I have spent the year on every ship that would have me,” {First(c)} says. “I have scrubbed a good deal of deck. Now may I have it?”")
                    : Told(w, "command", c.Id,
                        $"“I have read every report it sent home,” {First(c)} says. “I could have written better ones from the bridge.”",
                        $"“A house's ships are not its ornaments,” {First(c)} says. “Let one of the house sail them.”",
                        $"“Give me the ships and a year,” {First(c)} says, “and judge me by the year.”",
                        adm == null ? $"“Ships with nobody to answer for them drift,” {First(c)} says. “I will answer for these.”"
                            : adm.Id == me.Id ? $"“You have the Senate,” {First(c)} says. “Let me have the ships.”"
                            : $"“{First(adm)} is a sound officer,” {First(c)} says. “I am a better one, and {He(adm)} knows it.”",
                        $"“I know the crews,” {First(c)} says. “I know which of them write home. Ask whoever has it now whether they do.”",
                        $"“I have been careful all my life,” {First(c)} says. “I should be careful with your ships. I should not be careful with the enemy.”",
                        $"“If it goes badly, I would be on board,” {First(c)} says. “You could not say that of everyone who has asked you.”",
                        $"“I used to line them up on your floor,” {First(c)} says. “You trod on the flagship. You never said that you were sorry.”",
                        $"“I do not want it because it is grand,” {First(c)} says. “It leaks, and the food is dreadful. I want it because I would be good at it.”",
                        $"“People follow the name for a week,” {First(c)} says. “After that they have to follow somebody. I think that they would follow me.”"));
                rises = $" {First(c)} commands {Counted.Mid(wanted.Name)}{(adm != null && adm.Id != me.Id ? $", over {adm.Name}" : "")}.";
            }
            // a stake and the seat asked for, in their own words too, as every other ask is (the Old Lion playthrough: the asks that were only a line)
            if (u.Request == AmbitionSystem.Stake)
            {
                // asked again, it is said as asked again, and never in the words of the time before (the Imperial Court playthrough,
                // 2026-12-17: "I have done the sums three times" in years 15, 16 and 19): each asking moves the words on by one or two
                int asked = u.Refused * 2 + (u.Deferred ? 1 : 0);
                asks = " " + (u.Deferred ? $"“You said not yet,” {First(c)} says. “It is a year later. Is it yet?”"
                    : asked == 0 ? Told(w, "stake", c.Id,
                        $"“I have done the sums three times,” {First(c)} says. “They come out the same every time.”",
                        $"“Every house worth the name was built on something somebody thought foolish,” {First(c)} says.",
                        $"“Put it in my hands,” {First(c)} says, “and let the books say whether you were right to.”",
                        $"“It might not work,” {First(c)} says. “I would sooner you heard that from me, and now.”",
                        $"“I have found the place, the people, and the haulers,” {First(c)} says. “There is only one thing that I have not got.”",
                        $"“I could save up for it,” {First(c)} says. “I worked it out. I should be a hundred and nine.”",
                        $"“I do not want an allowance,” {First(c)} says. “I want to be able to stop having one.”",
                        $"“Somebody is going to do this,” {First(c)} says, “and in ten years you will be buying it from them.”")
                    : Told(w, "stake-again", c.Id,
                        $"“I have asked before,” {First(c)} says. “I am asking again because the sums have not changed.”",
                        $"“You said no the last time,” {First(c)} says. “Hear the figures once more, and say it again if you must.”",
                        $"“I have not stopped thinking about it,” {First(c)} says, “and I do not think you have either.”",
                        $"“I took out the part you did not like,” {First(c)} says. “It is better without it. I was cross for a month.”",
                        $"“You asked me what would happen if it failed,” {First(c)} says. “I went away and found out. I can tell you now.”"));
            }
            if (heir)
            {
                asks = " " + Told(w, "heir", c.Id,
                    $"“I am not asking you to love me best,” {First(c)} says. “I am asking you to choose well.”",
                    $"“The law counts years,” {First(c)} says. “I should like the house to count something else.”",
                    $"“Write it down,” {First(c)} says. “Then let them say what they like.”",
                    $"“I would look after them all,” {First(c)} says. “Even the ones who will hate you for it. I would look after those first.”",
                    $"“I do not want you to die,” {First(c)} says. “I know how it sounds. I want to stop wondering what happens the day after.”",
                    $"“You have been teaching me to do this since I was seven,” {First(c)} says. “I do not think that you noticed.”",
                    $"“If it is not to be me, then tell me so,” {First(c)} says, “and tell me yourself, and tell me this year.”");
            }
            // leave to court the one they love, asked in their own words (docs/ALIVE_PLAN.md, item 1, "Wants that are asked, not filed")
            if (u.Request == AmbitionSystem.Love && w.Char(u.RequestArg) is { } beloved)
            {
                stakes.Add(new StakeItem("suit", "marriage", 1, "Courts", $"{First(c)} courts {beloved.Name}, with your leave", true, PersonId: beloved.Id));
                var bh = w.House(beloved.HouseId);
                asks = $" {First(beloved)} is {beloved.Age}{(bh != null ? $", and the head of {bh.Name} thinks {(Opinion.HouseOfYou(w, bh) is var hy && hy == 0 ? "neither well nor ill" : Counted.Figure(hy))} of you" : "")}. " + Told(w, "love", c.Id,
                    $"“I know what a match is for,” {First(c)} says. “I am asking for this one anyway.”",
                    $"“You need not find me anyone,” {First(c)} says. “I have found {Him(beloved)}.”",
                    $"“It would cost the house nothing,” {First(c)} says, “and it would be everything to me.”",
                    $"“I will not ask you for anything else,” {First(c)} says, and plainly means it.",
                    $"“I had a list of reasons,” {First(c)} says. “They are quite good reasons. They are not why.”",
                    $"“{First(beloved)} laughs at me,” {First(c)} says. “Nobody in this house ever has. You all look concerned.”",
                    $"“I have tried being sensible about it,” {First(c)} says. “I tried for the whole of the spring.”",
                    $"“{First(beloved)} does not know that I am asking you,” {First(c)} says. “So if it is to be no, I should like it to be no in here.”");
                rises = $" {First(c)} begins to pay court to {beloved.Name}, and the match, if it comes, is a match for love.";
            }
            if (u.Request == AmbitionSystem.Season && w.MarriageOf(c.Id) is { } sm)
            {
                stakes.Add(PoolCost(w, me, Pool.Influence, AmbitionSystem.SeasonInfluence));
                stakes.Add(new StakeItem("warmth", "marriage", AmbitionSystem.SeasonWarmth, "+" + Math.Min(AmbitionSystem.SeasonWarmth, 100 - sm.Warmth), "The warmth of your marriage", true, sm.Warmth.ToString(CultureInfo.InvariantCulture), Math.Min(100, sm.Warmth + AmbitionSystem.SeasonWarmth).ToString(CultureInfo.InvariantCulture)));
                asks = " " + Told(w, "season", c.Id,
                    // the Senate is blamed only if it had the head (the Fallen House playthrough, 2026-12-17: said in year 3, and in year
                    // 5 the clerk found the house's line blank for three years)
                    w.WorldCounters.TryGetValue(LadderSystem.SeatUsedKey(me.HouseId), out int sat) && sat >= w.Turn - 1 || LadderSystem.Seat(w, me.Id) != null || w.Offices.Any(o => o.CharacterId == me.Id)
                        ? $"“The Senate had you all last year,” {First(c)} says. “I would like a season of my own.”"
                        : $"“The house has had you every day of the year,” {First(c)} says. “I would like a season of my own.”",
                    $"“We were matched by our houses,” {First(c)} says. “I would like us to be married by something else.”",
                    $"“Stay home a while,” {First(c)} says. “The Reach will keep.”",
                    $"“I have begun to tell the steward my jokes,” {First(c)} says. “The steward is very kind about it. Come away with me.”",
                    $"“There is a house by some water,” {First(c)} says. “I have written to them already. I said that there would be two of us.”",
                    $"“I had to look at your picture to remember which side you part your hair,” {First(c)} says. “It was not a good moment.”",
                    $"“You need not say anything interesting,” {First(c)} says. “I only want to have breakfast with somebody who stays until the end of it.”",
                    $"“We used to be friends,” {First(c)} says. “Do you remember? I would like to see whether we still are.”");
                rises = sm.Warmth + AmbitionSystem.SeasonWarmth >= AmbitionSystem.LoveWarmth ? $" Warm enough, and {First(c)} comes to count it a match for love." : "";
            }
            // each answer said to the one who asks, in the head's voice, then the act (the owner's playtest of 2026-12-17: five bare verbs)
            string Says(string id) => RequestVoice.Label(w, me, c, id, loser);
            string leaves = RequestVoice.NoLeaves(w, content, c, loser);
            var answers = new List<QuestionAnswer> { new("grant", Says("grant"), grant, grant.Refusal(ctx), stakes, "It costs " + costs + "." + rises) };
            if (later.Refusal(ctx) == null) answers.Add(new QuestionAnswer("later", Says("later"), later, null, new[] { Regard(w, c, me, -AmbitionSystem.DeferRegard) }, $"The request stands, and {First(c)} waits {Counted.Years(AmbitionSystem.RequestYears)} more for an answer. It can be said once."));
            answers.Add(new QuestionAnswer("refuse", Says("refuse"), no, no.Refusal(ctx), new[] { Regard(w, c, me, heir ? -15 : -8) }, leaves));
            // a standing no (docs/QOL_PLAYTEST.md, item 16): the game keeps it, and they ask for nothing until it lapses or you lift it in Dynasty
            var ten = new AmbitionCommand(me.Id, AmbitionCommand.RefuseTen, c.Id, sys); var never = new AmbitionCommand(me.Id, AmbitionCommand.RefuseNever, c.Id, sys);
            answers.Add(new QuestionAnswer("refuse_ten", Says("refuse_ten"), ten, ten.Refusal(ctx), new[] { Regard(w, c, me, heir ? -15 : -8) }, $"{leaves} {First(c)} asks you for nothing for {AmbitionSystem.HushYears} years. You can let {Him(c)} ask again in Dynasty."));
            answers.Add(new QuestionAnswer("refuse_never", Says("refuse_never"), never, never.Refusal(ctx), new[] { Regard(w, c, me, (heir ? -15 : -8) - AmbitionSystem.NeverRegard) }, $"{leaves} {First(c)} asks you for nothing again. You can let {Him(c)} ask again in Dynasty."));
            list.Add(new Question
            {
                Key = Request + ":" + c.Id, Kind = Request, Title = First(c) + " Asks Something of You", Scene = "family", Due = due,
                Body = $"{RequestScene(w, me, c, u)} {Cap(Kinship.Said(w, c))} {AmbitionSystem.RequestSays(w, c)}.{asks}" + (prospect != null ? $" It would be {Counted.A(prospect.Name)} at {prospect.SystemName}." : "") + (loser != null ? $" Granted, {First(c)} stands before {loser.Name}, {Kinship.Said(w, loser)}, who {(house.NamedHeirId == loser.Id ? "is your named heir now" : "stands first by the law of the house now")}." : heir ? $" Nobody stands before {First(c)} now: granted, it is written down." : "") + " " + RequestPast(w, c, u),
                Facts = $"{First(c)} {Presentation.Regard.Thinks(Opinion.Of(w, c.Id, me.Id))} ({Presentation.Regard.Signed(Opinion.Of(w, c.Id, me.Id))}){Traits(w, content, c)}. Granting it costs " + costs + "." + (prospect != null ? $"\nThe venture: {prospect.Says}.{(swing.Length > 0 ? $" What it earns moves with the times: {swing}." : "")}" : ""),
                Lapse = $"Left unanswered by the end of {YearSays(due, w.Turn)}, {First(c)} takes your silence for a no.",
                Cast = Roles(("kin", c.Id)), Answers = answers, Go = "dynasty:ambitions", GoSays = "See what each of the house is after, in Dynasty",
            });
        }
    }

    /// <summary>Where and how one of the house comes to ask, by what they think of you (the card audit of 2026-12-17: the requests were the
    /// barest cards of five play-throughs, a line and a quote): one who thinks well of you chooses a moment; one who does not makes it formal.
    /// No speech here: the asking's own words are the quote that follows.</summary>
    private static string RequestScene(World w, Character me, Character c, Pursuit u)
    {
        int op = Opinion.Of(w, c.Id, me.Id);
        string f = First(c), he = He(c);
        // asked again after a not yet, the scene is the coming back (the Old Lion playthrough, 2026-12-18: the same scene, word for word,
        // in years 10 and 11, and "the last time she asked" told at the end as an afterthought)
        if (u.Deferred)
            return op >= 40 ? $"{f} comes back to it a year after you told {Him(c)} not yet, as you said {he} might, and does not wait for supper this time."
                : op >= 0 ? $"A year after you told {Him(c)} not yet, {f} asks your secretary for an hour again, and brings the same notes with a new page on top."
                : $"{f} is back a year after you told {Him(c)} not yet, as you told {Him(c)} to be, and makes sure you know it.";
        string[] lines = op >= 40 ? new[]
        {
            $"{f} finds you in the garden after supper, and walks a turn with you before {he} comes to it.",
            $"{f} brings two cups up to your study late in the evening, and sits down as one who means to stay.",
            $"{f} waits until the house has gone up to bed, and catches you on the stair.",
            $"{f} takes the chair by your desk that nobody else is allowed, and moves your papers to do it.",
            $"{f} rides back from the landing field with you, and has the driver go round by the long road.",
            $"{f} is at the kitchen table when you come down for bread at midnight, and has cut enough for two.",
            $"{f} has been mending the clock in your study for a week. It has been going since Monday. Tonight {he} puts the tools away.",
            $"{f} sits through the whole of the steward's report with you, which nobody does for pleasure, and stays when he has gone.",
            $"{f} meets you at the gate in the rain with the big umbrella, and then does not hurry.",
            $"{f} wins the first game and loses the second, which is not like {Him(c)}, and does not set out the pieces for a third.",
            $"{f} takes the dogs out when you do, and lets them get a long way ahead.",
        } : op >= 0 ? new[]
        {
            $"{f} asks your secretary for an hour, and comes to it with notes.",
            $"{f} raises it at breakfast, lightly, as if it had only now come to mind. It has not.",
            $"{f} has rehearsed this: you can tell by the way {he} begins in the middle.",
            $"{f} waits for the steward to finish with you, and is through the door before it has closed.",
            $"{f} falls in beside you on the way to the gate, and has forty paces to say it in.",
            $"{f} sends a note up first, so that you will have had time to think. The note says only that {he} would like to talk.",
            $"{f} has the seat next to yours at the play, and says it in the interval, looking at the curtain.",
            $"{f} brings you the post, which is the porter's work, and waits while you look through it.",
            $"{f} asks after your health, and then after the harvest, and then runs out of things to ask after.",
            $"{f} finds you alone at the long table with the accounts, and takes the chair opposite, as a banker would.",
            $"{f} begins on the stairs, loses {His(c)} place when a maid goes by, and has to begin again at the top.",
        } : new[]
        {
            $"{f} asks to see you formally, through your secretary, and does not sit down.",
            $"{f} puts it to you in the hall, before the stewards, where it cannot easily be put off.",
            $"{f} comes to your study, shuts the door, and stands with {His(c)} back to it.",
            $"{f} has put it in writing, and stands there while you read it.",
            $"{f} comes when you have company, and says that it will only take a moment. The company looks at its cups.",
            $"{f} speaks to you for the first time in some weeks, and it is to ask for something.",
            $"{f} has brought a cousin along to hear what you say. The cousin would clearly rather be anywhere else.",
            $"{f} sends word by the steward that {he} will be in the library until four, if you should care to come.",
            $"{f} waits until you have said good night, and then says that there is one more thing.",
            $"{f} puts it to you across the whole length of the table, and the forks stop.",
            $"{f} asks it with {His(c)} coat on, so that you will both know how long {he} expects this to take.",
        };
        // each year its own opening, so that two of the house who ask a year apart do not both come by the stair (the price trend, 2026-12-24)
        int asked = u.RequestSince >= 0 ? u.RequestSince : w.Turn;
        int same = w.LivingCharacters().Where(x => x.HouseId == c.HouseId && x.Pursuit is { Request.Length: > 0 } p && p.RequestSince == u.RequestSince && string.CompareOrdinal(x.Id, c.Id) < 0).Count();
        return lines[(int)((FaceCast.Hash(c.HouseId + ":asks") + (uint)(asked + same * 2)) % (uint)lines.Length)];
    }

    /// <summary>What the asking is for, and what came before it: the step toward what they want most, and how long they have wanted it; the
    /// times they have tried for it and failed; and how you have answered them before.</summary>
    private static string RequestPast(World w, Character c, Pursuit u)
    {
        var parts = new List<string>(); string wants = AmbitionSystem.Wants(u.Goal, c); bool toward = false;
        if (u.Request != AmbitionSystem.Season && u.Goal.Length > 0 && wants != AmbitionSystem.Wants(""))
        {
            int years = w.Turn - u.Since; toward = true;
            parts.Add(u.Since <= 1 && years >= 1 ? $"It is a step toward what {He(c)} has wanted for as long as anyone here can remember: {wants}."   // a wish older than the story is not dated from its first year (the price trend, 2026-12-24: "these two years", of sixty)
                : years >= 2 ? $"It is a step toward what {He(c)} has wanted these {Counted.Word(years)} years: {wants}." : $"It is a step toward what {He(c)} wants most: {wants}.");
            if (u.Setbacks > 0) parts.Add($"{Cap(He(c))} has tried for it {Counted.Often(u.Setbacks)} already, and failed.");
        }
        string answered = AmbitionSystem.AnsweredSays(u);
        if (answered.Length > 0) parts.Add($"Of what {He(c)} has asked {(toward ? "toward it" : "of you")}, {answered}.");
        else if (!u.Deferred) parts.Add($"{Cap(He(c))} has not asked you for anything{(toward ? " toward it" : "")} before.");
        // a "not yet" is told in the scene (RequestScene), so not again here
        return string.Join(" ", parts);
    }

    // ---------------- someone at the door asks for a place in the household ----------------
    private static void AtTheDoor(World w, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var pe in house.Petitions.OrderBy(x => x.PersonId, StringComparer.Ordinal))
        {
            if (w.Char(pe.PersonId) is not { Alive: true } who) continue;   // the dead ask for nothing (docs/PERSONA_PLAYTEST.md, D1)
            var wh = w.House(who.HouseId); int due = pe.Since + HouseholdSystem.PetitionYears; bool ward = pe.As == HouseholdSystem.Ward;
            var take = new HouseholdCommand(me.Id, HouseholdCommand.TakeIn, who.Id, pe.As); var decline = new HouseholdCommand(me.Id, HouseholdCommand.Decline, who.Id);
            var shut10 = new HouseholdCommand(me.Id, HouseholdCommand.DeclineTen, who.Id); var shutAll = new HouseholdCommand(me.Id, HouseholdCommand.DeclineNever, who.Id);
            list.Add(new Question
            {
                Key = Door + ":" + who.Id, Kind = Door, Title = ward ? "A Ward for the House" : "A Place in the Household", Scene = "audience", Due = due,
                Body = DoorSays(w, me, who, wh, ward, HouseholdSystem.KindName(pe.As)),
                Lapse = $"Left unanswered by the end of {YearSays(due, w.Turn)}, {He(who)} goes to look elsewhere.",
                Cast = Roles(("asks_for_a_place", who.Id)), Go = "house:household", GoSays = "See the household, in House",
                Answers = new[]
                {
                    new QuestionAnswer("take_in", ward ? Voiced($"“There is a room for {First(who)} here.”", $"Take {Him(who)} in as a ward.") : Voiced($"“We can use {Him(who)}. Find {Him(who)} a place.”", $"Take {Him(who)} in, and find {Him(who)} a place in the house.", $"Take {Him(who)} in."), take, take.Refusal(ctx), TakeInStakes(w, me, who, wh, pe.As), TakeInSays(w, me, who, wh, pe.As)),
                    new QuestionAnswer("decline", Voiced($"“Say it kindly. There is no place for {Him(who)} here.”", "Turn " + Him(who) + " away."), decline, decline.Refusal(ctx), Array.Empty<StakeItem>(), ward ? $"{First(who)} goes home with your letter, and {(wh != null ? wh.Name : "the house that sent " + Him(who))} knows your answer." : $"{First(who)} goes to try another door."),
                    // a standing no at the door (docs/QOL_PLAYTEST.md, item 16)
                    new QuestionAnswer("decline_ten", Voiced("“No more of these for ten years.”", "No place, and let nobody else ask for ten years.", "No place, for ten years."), shut10, shut10.Refusal(ctx), Array.Empty<StakeItem>(), $"Turn {Him(who)} away, and nobody else asks for a place for {HouseholdSystem.DoorShutYears} years. You can open the door again in House, under the household."),
                    new QuestionAnswer("decline_never", Voiced("“The door is shut. Tell them all.”", "No place, and let nobody ask for a place again.", "No place, and nobody asks again."), shutAll, shutAll.Refusal(ctx), Array.Empty<StakeItem>(), $"Turn {Him(who)} away, and nobody asks for a place again. You can open the door again in House, under the household."),
                },
            });
        }
    }

    /// <summary>What taking someone in costs and earns, as the house will find it: the influence, the one who joins, the keep a year
    /// (<see cref="HouseholdSystem.KeepOf"/>), and what the head of the house that sends them thinks of it (<see cref="HouseholdSystem.TakeIn"/>:
    /// a ward's family is glad of a good roof; a grown one's is not glad to lose them, unless it is your client). The audit of 2026-12-17:
    /// "A Ward for the House" never said what a ward cost or brought.</summary>
    private static StakeItem[] TakeInStakes(World w, Character me, Character who, House? wh, string kind)
    {
        var list = new List<StakeItem> { PoolCost(w, me, Pool.Influence, HouseholdSystem.TakeInInfluence), new StakeItem("joined", "family-tree", 1, "Joins", who.Name + " joins the household", true, PersonId: who.Id) };
        int keep = kind == HouseholdSystem.Ward ? HouseholdSystem.KeepEach : HouseholdSystem.KeepOf(who);
        list.Add(new StakeItem("keep", "credits", -keep, Money.Signed(-keep), $"{Money.Signed(-keep)} credits a year, {His(who)} keep", false));
        var head = wh != null ? Economy.HeadOf(w, wh) : null; var ours = w.House(me.HouseId);
        if (head != null && head.Id != who.Id && head.Id != me.Id)
            list.Add(Regard(w, head, me, kind == HouseholdSystem.Ward ? 10 : wh!.PatronId == ours?.Id ? 5 : -5));
        return list.ToArray();
    }
    /// <summary>What the yes means over the years: a ward is raised until of age, and then chooses; a grown one lives with the house.</summary>
    private static string TakeInSays(World w, Character me, Character who, House? wh, string kind)
    {
        if (kind != HouseholdSystem.Ward) return $"{who.Name} lives with your house, as {Counted.A(HouseholdSystem.KindName(kind))}" + (kind == HouseholdSystem.Companion ? "." : $", and you stand as {His(who)} mentor.");
        int years = Math.Max(1, HouseholdSystem.Adult - who.Age);
        return $"{who.Name} lives with your house as your ward for {Counted.Years(years)}, until {He(who)} comes of age at {HouseholdSystem.Adult}. Then {He(who)} chooses: to stay with you, if {He(who)} thinks well enough of you, or to go home, and {(wh != null ? wh.Name : "the family")} remembers who raised {Him(who)}.";
    }

    /// <summary>One at the door as a scene (the persona loop, round 3: wards and places were forms): a ward is asked for in a letter from the
    /// head of the house that sends them; one who wants a place asks it in person. A line of speech, the person's age and what they are best
    /// at, and their tie to you, or their house's, where the record has one.</summary>
    public static string DoorSays(World w, Character me, Character who, House? wh, bool ward, string kind)
    {
        string first = First(who), best = Best(who) is { Length: > 0 } b ? $", and best at {b}" : "", tie = Ties.Closest(w, me, who);
        string named = tie.Length > 0 ? $"{who.Name}, {tie}," : who.Name, fam = wh != null ? Ties.FamilyOf(w, me, wh.Id) : "";
        string of = fam.Length > 0 && wh != null ? $" {wh.Name} is {fam}." : "";
        uint h = 2166136261; foreach (char ch in who.Id + ":" + w.Turn) h = (h ^ ch) * 16777619;
        if (ward)
        {
            var head = wh != null ? Economy.HeadOf(w, wh) : null;
            string writer = head != null && head.Id != who.Id ? head.Name : wh?.Name ?? "A house", wFirst = head != null && head.Id != who.Id ? First(head) : "the letter";
            // a few letters and a few ways of waiting, drawn apart, so the wards of one life do not arrive in the same words (round 4, the
            // family player, R12: Orrin Harker's letter was Una Brannock's of ten years before, word for word)
            string writes = wFirst == "the letter" ? "it says" : wFirst + " writes";
            string line = (h % 5) switch
            {
                0 => $"“{first} needs a house that is not ours for a few years,” {writes}. “Yours was the first I thought of. I hope you will take that as it is meant.”",
                1 => $"“I would not ask if I had a better choice,” {writes}. “I have looked.”",
                2 => $"“{first} has learned all this house can teach {Him(who)},” {writes}, “and some things I would rather {He(who)} had not.”",
                3 => $"“You will find {first} quick, and quicker to argue,” {writes}. “Both will be of use to you, in time.”",
                _ => $"“A few years under another roof is what {first} needs,” {writes}, “and yours is a roof I trust.”",
            };
            string waits = ((h >> 8) % 4) switch
            {
                0 => $"{first} is waiting in the hall with one trunk, and has been told nothing yet.",
                1 => $"{first} came up with the letter, and is sitting very straight on the bench outside.",
                2 => $"{first} is in the courtyard, looking at the house as if to learn it by heart.",
                _ => $"{first} has been given tea in the chamberlain's room, and has not touched it.",
            };
            return $"{writer} {(head != null && head.Id != who.Id ? "writes to ask" : "asks")} whether your house will take {named} as a ward. {line} {Cap(He(who))} is {who.Age}{best}.{of} {waits}";
        }
        string says = h % 2 == 0 ? $"“I can make myself useful,” {first} says, “and I would rather do it here than anywhere else.”"
            : $"“I was told to ask at the greatest door first,” {first} says. “Yours was the second. I thought you would want me to be honest.”";
        return $"{who.Name} of {wh?.Name ?? "no house"}{(tie.Length > 0 ? $", {tie}," : "")} has come to the door to ask for a place in your household, as {Counted.A(kind)}. {says} {Cap(He(who))} is {who.Age}{best}.{of}";
    }

    // ---------------- the Senate's triumph ----------------
    private static void Triumphs(World w, TurnController tc, CommandContext ctx, Character me, List<Question> list)
    {
        if (TriumphSystem.Waiting(w, me.Id) is not { } asked) return;
        var home = new TriumphCommand(me.Id, TriumphSystem.Home, tc.Caesar); var keep = new TriumphCommand(me.Id, TriumphSystem.Keep, tc.Caesar);
        list.Add(new Question
        {
            Key = Triumph + ":" + asked.Turn.ToString(CultureInfo.InvariantCulture), Kind = Triumph, Title = "A Triumph Voted", Scene = "triumph", Due = w.Turn,
            // the news as it reaches the fleet (the owner's playtest of 2026-12-17), then what coming home for it costs
            Body = "The Senate has voted you a triumph. " + (asked.Turn % 2 == 0
                    ? "The decree comes out to the fleet by a fast cutter, sealed in purple wax, and the crews have heard of it before you break the seal: the cheering carries up from the lower decks."
                    : "Your flag captain brings the Senate's letter to the bridge, and is very nearly smiling. “They want to see you at the gate,” the captain says. “The crews want to march behind you. I would not keep either waiting long.”")
                + " It is had at the gate: to have it you come home and lay the command down.\n" + TriumphSystem.HomeSays(w, me),
            Lapse = "Left unanswered by the end of the year, it is taken as declined.",
            Go = "military", GoSays = "See the general, in Military",
            Answers = new[]
            {
                new QuestionAnswer("home", "“Tell the Senate I am coming home.” Come home for the triumph.", home, home.Refusal(ctx), new[] { Legitimacy(w.House(me.HouseId)!, 6) }, "The honours now; the command laid down until the end of next year, then taken up again if it is still yours."),
                new QuestionAnswer("keep", "“Thank the Senate. The war is not done with me.” Decline it and keep the fleet.", keep, keep.Refusal(ctx), Array.Empty<StakeItem>(), TriumphSystem.KeepSays),
            },
        });
    }

    // ---------------- the Senate's advice, waiting on the player's throne (the persona playtest, round 2, F-10) ----------------
    private static void Advices(World w, TurnController tc, CommandContext ctx, Character me, List<Question> list)
    {
        foreach (var m in w.Motions.Where(m => m.Throne == SenateSystem.Awaits).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            string name = tc.Senate.Motions.Def(m.Kind)?.Name ?? m.Kind, text = m.Said.Length > 0 ? m.Said : tc.Senate.Describe(w, m);
            var mover = w.House(m.ProposerHouseId); var moverHead = mover != null ? Economy.HeadOf(w, mover) : null;
            var yes = new ThroneAdviceCommand(me.Id, m.Id, true, tc.Senate); var no = new ThroneAdviceCommand(me.Id, m.Id, false, tc.Senate);
            var strikeItems = moverHead != null && moverHead.Id != me.Id ? new[] { Regard(w, moverHead, me, -5) } : Array.Empty<StakeItem>();
            list.Add(new Question
            {
                Key = Advice + ":" + m.Id, Kind = Advice, Title = "The Senate Advises", Scene = "senate", Due = w.Turn,
                Body = $"The Senate has carried {Counted.Lower(Counted.The(name))}, {m.ForWeight} to {m.AgainstWeight}, on the motion of {(mover?.Id == me.HouseId ? "your own house" : mover?.Name ?? "a house")}: {text}\n"
                     // brought to the throne as advice is, and the mover's own words with it (the owner's playtest of 2026-12-17)
                     + (FaceCast.Hash(m.Id + ":advice") % 2 == 0
                        ? $"The Senate's clerk brings it up the long stair on a cushion, as advice to the throne is brought, and waits below the dais.{(moverHead != null && moverHead.Id != me.Id ? $" {moverHead.Name} has sent a note with it, folded small: “The chamber has spoken. I hope the throne will hear it.”" : "")}"
                        : $"It comes to the throne under the Senate's seal, with the count written on the back.{(moverHead != null && moverHead.Id != me.Id ? $" {moverHead.Name}, who moved it, is in the anteroom, and has asked to be told your answer in person." : "")}")
                     + " The Senate advises; the throne decides.",
                Lapse = "Left unanswered, the throne's silence confirms it at the next count.",
                Go = "senate:chamber", GoSays = "See it on the Senate's docket",
                Answers = new[]
                {
                    new QuestionAnswer("confirm", "“Let it be done as the Senate advises.” Confirm it.", yes, yes.Refusal(ctx), Array.Empty<StakeItem>(), "It is done as the Senate advised."),
                    new QuestionAnswer("strike", "“The throne thanks the Senate, and will not.” Strike it.", no, no.Refusal(ctx), strikeItems, moverHead != null && moverHead.Id != me.Id ? $"It is struck from the throne, and {moverHead.Name}, who moved it, thinks the worse of you." : "It is struck from the throne."),
                },
            });
        }
    }

    // ---------------- a peace moved in the Senate, for a war the house moved: its say before the vote ----------------
    private static void PeaceSays(World w, TurnController tc, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        foreach (var m in SenateSystem.Docket(w).Where(m => m.Kind == "foreign_peace" && m.Say.Length == 0 && SenatePeace.Mover(w, m)?.Id == house.Id))
        {
            var n = w.Nation(m.TargetId); var d = content.Nations.Def(m.TargetId); if (n == null || d == null) continue;
            var mover = w.House(m.ProposerHouseId); var taken = SenatePeace.Taken(w, d, house.Id); string best = NationSystem.Best(n, d);
            string held = taken.Count == 0 ? $"Your house holds none of {Counted.Whose(d.Name)} worlds." : $"Your house holds {string.Join(" and ", taken.Select(h => h.Name))}, taken in the war{(SenatePeace.GivesUp(n, d) ? ": a peace on these terms gives it up" : ", and a peace on these terms leaves it to you")}.";
            var (f, a) = tc.Senate.Tally(w, m);
            var answers = new List<QuestionAnswer>();
            foreach (var (say, label) in new[] { (SenatePeace.Support, "“The war has cost enough. Make the peace.” Speak for it."), (SenatePeace.Keep, "“We paid for those worlds. They stay ours.” Ask to keep what you took."), (SenatePeace.Tribute, "“Let them pay for the war, year by year.” Ask the tribute."), (SenatePeace.Against, "“A peace now gives away what we fought for.” Speak against it.") })
            {
                var cmd = new PeaceSayCommand(me.Id, m.Id, say, content.Nations); string? no = cmd.Refusal(ctx);
                var items = say switch
                {
                    SenatePeace.Keep => taken.Select(h => new StakeItem("world", "ringed-planet", 0, "Kept", $"{h.Name} stays yours if the Senate carries the peace", true)).ToArray(),
                    SenatePeace.Tribute => new[] { StakeItem.Sum("resource:" + Resource.Credits, "credits", d.Tribute, $"{Money.Signed(d.Tribute)} credits a year for {NationSystem.TermsYears} years, to your house, if the Senate carries it") },
                    SenatePeace.Against => new[] { Legitimacy(house, -SenatePeace.AgainstLostLegitimacy) with { Words = $"Legitimacy −{SenatePeace.AgainstLostLegitimacy} if the Senate carries it all the same" } },
                    _ => Array.Empty<StakeItem>(),
                };
                answers.Add(new QuestionAnswer(say, label, cmd, no, items, SenatePeace.SaysOf(w, content.Nations, m, say)));
            }
            list.Add(new Question
            {
                Key = PeaceSay + ":" + m.Id, Kind = PeaceSay, Title = "The Senate's Peace: Your Say", Scene = "senate", Due = m.ProposedTurn + 1,
                Body = $"{mover?.Name ?? "A house"} has moved a peace with {Counted.Mid(d.Name)}. Your house moved that war in the Senate, and the chamber will hear you before it votes, at the end of the year. {PeaceHeard(w, me, mover, m.Id)}\n"
                     + $"As the war stands, the peace would be made on these terms: {NationSystem.TermsName(best)}. {held}",
                Facts = $"The tally is {n.ScoreReach} to {n.ScoreNation}, {NationSystem.Ahead(n.ScoreReach - n.ScoreNation)}; {NationSystem.SuesAt(n, d)} ahead wins it. The count as it stands: {f} for, {a} against.",
                Lapse = "Left unanswered, the Senate votes the peace without hearing your house, and counts it as it leans.",
                Go = "senate:chamber", GoSays = "See it on the Senate's docket", Answers = answers,
            });
        }
    }

    /// <summary>How the motion of peace came before the chamber, and why every bench waits on the head's: one of a few tellings, by the
    /// motion, with the mover's own words where another house moved it.</summary>
    private static string PeaceHeard(World w, Character me, House? mover, string id)
    {
        uint h = FaceCast.Hash(id + ":peace_heard");
        var head = mover != null && mover.Id != me.HouseId ? Economy.HeadOf(w, mover) : null;
        if (head != null && h % 3 == 1)
            return $"{head.Name} moved it from the floor, and looked across at your bench as {Pronoun.He(head)} sat down. “The house that began it,” {Pronoun.He(head)} said, “should be heard on how it ends.”";
        return h % 2 == 0
            ? "The clerk read it to a full chamber, and every head turned to your bench: it was your war, and nobody would speak to the peace before you had."
            : "It came in on the last day of the session, and the chamber filled to hear it. The galleries were full of the families of the fleets.";
    }

    // ---------------- a peace beyond the Reach that waits on you ----------------
    /// <summary>The report the deck has for the same peace: when it is among the year's reports, the peace is asked there, and not a second
    /// time as a question of the same title (the playtest of 2026-12, C5: "The Senate Votes Peace came three times").</summary>
    public const string PeaceReport = "the_senate_votes_peace";
    private static void PeaceAbroad(World w, TurnController tc, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (!w.HasFlag("peace_awaits_us") || w.HasFlag(NationSystem.PeaceObeyFlag) || w.HasFlag(NationSystem.PeaceDefyFlag)) return;
        if (tc.Briefing.Any(b => b.Fired.Def.Id == PeaceReport)) return;
        var obey = new AnswerPeaceCommand(me.Id, true); var defy = new AnswerPeaceCommand(me.Id, false);
        if (obey.Refusal(ctx) != null && defy.Refusal(ctx) != null) return;
        list.Add(new Question
        {
            Key = Peace + ":" + w.Turn.ToString(CultureInfo.InvariantCulture), Kind = Peace, Title = "The Senate Votes Peace", Scene = "senate", Due = w.Turn,
            // the decree as it reaches the fleet, and the captains watching (the owner's playtest of 2026-12-17: the card told you your two choices)
            Body = "The Senate has voted peace beyond the Reach. The decree comes out to your fleets under the Senate's seal, with a line underneath in a clerk's careful hand: “The Reach has had enough of this war. Bring them home.” "
                + "Your captains are watching you read it. Every one of them knows what it means to keep the peace, and what it means to fight on without the Senate.",
            Lapse = "Left unanswered by the end of the year, the peace is made and your fleets come home.",
            Go = "military:abroad", GoSays = "See the war beyond the Reach, in Military",
            Answers = new[]
            {
                new QuestionAnswer("obey", "“Bring them home. The Senate has spoken.” Come home, and keep the peace.", obey, obey.Refusal(ctx), new[] { new StakeItem("peace", "peace", 0, "Peace", "Your fleets come home, and the peace the Senate voted is kept", true) }, "Your fleets come home, and the peace the Senate voted is kept."),
                new QuestionAnswer("defy", "“The Senate is not out here. We fight on.” Fight on.", defy, defy.Refusal(ctx), new[] { new StakeItem("war", "war", 0, "War", "The war becomes your house's own", false) }, "The war becomes your house's own: it costs your name at once and every year, and the Senate may recall your general."),
            },
        });
    }

    /// <summary>A venture offered, named for "offers you ... for 700 credits": "the Wren Convoy Guard of Lesser Marrow" when its name says
    /// what it is and where, else "Wren Yards, a shipyard at Lesser Marrow," with the comma that closes the aside.</summary>
    public static string OfferedSaid(string name, string kind, string? place)
    {
        bool says = name.Contains(kind, StringComparison.OrdinalIgnoreCase) && (place == null || name.Contains(place, StringComparison.Ordinal));
        return says ? (name.StartsWith("The ", StringComparison.Ordinal) ? name : "the " + name) : $"{name}, {Article(kind)}{(place != null ? " at " + place : "")},";
    }

    // ---------------- a venture offered ----------------
    private static void Ventures(World w, TurnController tc, ContentDatabase content, CommandContext ctx, Character me, House house, List<Question> list)
    {
        if (tc.Ventures is not { } vs) return;
        foreach (var o in w.Offers.Where(o => o.ToHouseId == house.Id).OrderBy(o => o.Id, StringComparer.Ordinal))
        {
            var b = w.Business(o.BusinessId); var from = w.House(o.FromHouseId); if (b == null) continue;
            var ghost = new Business { Id = b.Id, OwnerId = house.Id, Kind = b.Kind, SystemId = b.SystemId, Level = b.Level };
            int perYear = (int)Math.Round(Economy.WorthOf(w, vs.Economy.VentureLine(w, ghost)));
            var take = new AcceptVentureOfferCommand(me.Id, o.Id, vs);
            string kind = content.Businesses.Def(b.Kind)?.Name ?? b.Kind.Replace('_', ' ');
            list.Add(new Question
            {
                Key = Venture + ":" + o.Id, Kind = Venture, Title = "A Venture Offered", Scene = "market", Due = w.Turn,
                // a venture whose name says what it is and where is not said again (the Imperial Court playthrough, 2026-12-17: "Wren Convoy
                // Guard of Lesser Marrow, a convoy guard at Lesser Marrow")
                Body = $"{from?.Name ?? "A house"} offers you {OfferedSaid(b.Name, kind, w.Galaxy?.System(b.SystemId)?.Name)} for {Money.Credits(o.Price)}. {Cap(o.Reason)}." + OfferBrought(w, me, from, o, b.Name),
                Facts = perYear >= 0 ? $"A year of what it yields is worth about {Money.Credits(perYear)} at today's prices, after its keep and the charter. What it yields is goods, not coin."
                    : $"A year of it costs about {Money.Credits(-perYear)} more than what it yields is worth at today's prices, after its keep and the charter. What it yields is goods, not coin.",
                Lapse = "Left unanswered by the end of the year, the offer lapses.",
                Cast = Roles(("offers_the_venture", from != null ? Economy.HeadOf(w, from)?.Id : null)), Go = "exchange:ventures", GoSays = "See the ventures, on the Exchange",
                Answers = new[]
                {
                    new QuestionAnswer("take", OfferAnswer(o, true), take, take.Refusal(ctx), new[] { Credits(house, -o.Price), StakeItem.Sum("venture", "receive-money", perYear, perYear >= 0 ? $"About {Money.Credits(perYear)} a year from {b.Name}" : $"About {Money.Credits(-perYear)} a year lost on {b.Name}", " a year") }, $"{b.Name} is yours for {Money.Credits(o.Price)}."),
                    new QuestionAnswer(LetItLie, OfferAnswer(o, false), null, null, Array.Empty<StakeItem>(), "The offer lapses at the year's end; nothing is paid and nothing is lost."),
                },
            });
        }
    }

    /// <summary>A dowry as a chip, as it would be paid (CourtshipSystem.DowryPays): what leaves your treasury when the bride is yours, what
    /// comes when she is theirs, and the sum agreed beside it where they differ (the persona playtest, round 2, M-01).</summary>
    /// <summary>Who brings a venture offered, and what they say (the owner's playtest of 2026-12-17: an offer was a price and a reason, and
    /// nobody said it): a rival's bid is brought by the seller's steward with the bid clipped to the papers; a sale to a friend, or to the
    /// holder of the world it works, by the seller's head, by letter or in person.</summary>
    private static string OfferBrought(World w, Character me, House? from, VentureOffer o, string name)
    {
        var head = from != null ? Economy.HeadOf(w, from) : null; if (head?.Id == me.Id) head = null;
        int bid = o.Reason.IndexOf(" has offered for it", StringComparison.Ordinal);
        bool two = FaceCast.Hash(o.Id + ":brought") % 2 == 0;
        if (bid > 0)
        {
            string buyer = o.Reason[..bid];
            return $" A steward of {from?.Name ?? "the house"} brings the papers, with {Counted.Whose(buyer)} bid pinned to the front. “The law says you hear of it first,” the steward says. “Match it, and it is yours. Let the year go by, and it is theirs.”";
        }
        if (head == null) return "";
        bool holder = o.Reason.StartsWith("it works your world", StringComparison.Ordinal);
        return holder
            ? (two ? $" {head.Name} comes to see you in person, which a head of a house does not do for a small thing. “The house needs coin before the year is out,” {He(head)} says. “It works your world. I would rather it went to you than to a stranger.”"
                : $" {head.Name} writes it in {Pronoun.His(head)} own hand. “I am selling, and I will not pretend otherwise,” the letter says. “It works your world, so you have it first, and at a fair price. Ask anyone.”")
            : (two ? $" {head.Name} writes rather than send a steward. “I must part with it,” the letter says, “and I would rather it went to a friend than to the market. I have not tried to make the price anything but fair.”"
                : $" {head.Name} raises it over supper, lightly, as if it hardly mattered. “I am letting it go,” {He(head)} says. “I thought of you first. I hope you will take that as it is meant.”");
    }
    /// <summary>A venture offered, answered in the head's voice, then the act.</summary>
    private static string OfferAnswer(VentureOffer o, bool take)
    {
        bool rival = o.Reason.Contains(" has offered for it", StringComparison.Ordinal), two = FaceCast.Hash(o.Id + ":answer") % 2 == 0;
        return take ? (rival ? "“Match the bid. I will not see it go to them.” Take it." : two ? "“Done. Send the papers, and the money goes today.” Take it." : "“A fair price. I will take it.” Take it.")
            : rival ? "“Let them have it. I will not bid against them.” Let it pass." : "“Thank them, and tell them no.” Let it pass.";
    }

    private static StakeItem? DowryChip(House house, CourtshipSystem.DowryPay pay, bool wePay)
    {
        string words = wePay ? $"the dowry of {Money.Show(pay.Due)}, yours to pay as the bride's house" + (pay.Treasury < pay.Due ? ", from the treasury " + Money.Show(pay.Treasury) : "")
                             : $"the dowry, theirs to pay" + (pay.Short ? $": {Money.Show(pay.Due)} agreed, {Money.Show(pay.Paid)} is all their house can raise now" : "");
        int moves = wePay ? -pay.Treasury : pay.Paid; return moves == 0 ? null : Credits(house, moves, words);
    }

    // ---------------- the chips an answer shows: the same kinds a report's choice shows (ChoiceStakes.Items) ----------------
    private static StakeItem Credits(House house, int units, string? words = null)
    {
        long held = house.Treasury.Total, after = held + (long)units * Money.PerUnit; string fig = (units > 0 ? "+" : "−") + Money.Show(Math.Abs(units));
        return new StakeItem("resource:" + Resource.Credits, "credits", units, fig, fig + " credits" + (words != null ? ", " + words : ""), units > 0, Money.Exact(held), after < 0 ? "−" + Money.Exact(-after) : Money.Exact(after));
    }
    /// <summary>A good the house gives or gets, as a chip: "−6 manpower", with the store before and after.</summary>
    private static StakeItem Goods(House house, string resource, int n) => new("resource:" + resource, ChoiceStakes.ResourceIcon(resource), n, Counted.Figure(n), Counted.Figure(n) + " " + Resource.Label(resource, n), n > 0,
        house.Treasury.Get(resource).ToString(CultureInfo.InvariantCulture), (house.Treasury.Get(resource) + n).ToString(CultureInfo.InvariantCulture));
    private static StakeItem Clout(House house, int n) => new("resource:" + Resource.Influence, ChoiceStakes.ResourceIcon(Resource.Influence), n, Counted.Figure(n), Counted.Figure(n) + " clout", n > 0,
        house.Treasury.Influence.ToString(CultureInfo.InvariantCulture), Math.Max(0, house.Treasury.Influence + n).ToString(CultureInfo.InvariantCulture));
    /// <summary>Another house's legitimacy, which the answer moves: named as theirs, and good for you when it falls (the persona playtest,
    /// round 3: "−3 legitimacy" read as the player's own loss).</summary>
    private static StakeItem TheirLegitimacy(House them, int d) => new("legitimacy:" + them.Id, "legitimacy", d, (d > 0 ? "+" : "−") + Math.Abs(d), $"{them.Name}'s legitimacy {(d > 0 ? "+" : "−")}{Math.Abs(d)}", d < 0,
        them.Legitimacy.ToString(CultureInfo.InvariantCulture), Math.Clamp(them.Legitimacy + d, 0, 100).ToString(CultureInfo.InvariantCulture));
    private static StakeItem Legitimacy(House house, int d) => new("legitimacy", "legitimacy", d, (d > 0 ? "+" : "−") + Math.Abs(d), "Legitimacy " + (d > 0 ? "+" : "−") + Math.Abs(d), d > 0,
        house.Legitimacy.ToString(CultureInfo.InvariantCulture), Math.Clamp(house.Legitimacy + d, 0, 100).ToString(CultureInfo.InvariantCulture));
    private static StakeItem PoolCost(World w, Character me, string pool, int n)
    {
        int now = w.Pools.TryGetValue(me.Id, out var p) ? p.Get(pool) : 0;
        return new StakeItem("pool:" + pool, ChoiceStakes.PoolIcon(pool), -n, Counted.Figure(-n), (pool == Pool.Treasury ? Counted.TreasuryActions(n) : pool == Pool.Agents ? Counted.Agents(n) : n + " " + pool) + " this year", false, Counted.Figure(now), Counted.Figure(now - n));
    }
    /// <summary>", and is ambitious and brave": what someone is like, by their nature, for a sentence about them.</summary>
    private static string Traits(World w, ContentDatabase content, Character c)
    {
        var names = HouseholdSystem.NatureSaid(w, c).OrderBy(t => t, StringComparer.Ordinal).Select(t => ProfileProjection.TraitName(content, t).ToLowerInvariant()).Where(t => t.Length > 0).ToList();
        // a theft found out is said with them, and gives the lie to "just" for some years (the persona playtest, round 2, M-03)
        string caught = HouseholdSystem.CaughtSays(w, c) is { } mark ? $"; {Pronoun.He(c)} was {mark}" : "";
        return (names.Count == 0 ? "" : $", and is {(names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1])}") + caught;
    }
    /// <summary>A regard an answer moves, as it will be booked: no further than +100 or −100, and said so when it is there already
    /// (persona playtest round 1, H-23: "Grant it +12 regard"; the result "+1 regard").</summary>
    private static StakeItem Regard(World w, Character from, Character me, int d)
    {
        int now = Opinion.Of(w, from.Id, me.Id), after = Math.Clamp(now + d, -100, 100), moved = after - now;
        if (moved == 0) return Changes.CappedRegard(from, now);
        return new StakeItem("regard", "shaking-hands", moved, (moved > 0 ? "+" : "−") + Math.Abs(moved), from.Name + " thinks " + (moved > 0 ? "better" : "worse") + " of you", moved > 0, Counted.Figure(now), Counted.Figure(after), from.Id);
    }
    private static StakeItem War(House against) => new("war", "war", 0, "War", "War with " + against.Name, false);

    private static IReadOnlyDictionary<string, string> Roles(params (string role, string? id)[] cast)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (role, id) in cast) if (!string.IsNullOrEmpty(id) && !d.ContainsValue(id)) d[role] = id;
        return d;
    }
    /// <summary>"the end of the year" or "the end of year 34" without its first words, for a sentence.</summary>
    private static string YearSays(int due, int turn) => due <= turn ? "the year" : "year " + due.ToString(CultureInfo.InvariantCulture);
    /// <summary>The courts' words about the one charged, said to you when it is you, and of a named person as he or she.</summary>
    private static string Said(string text, Character who, bool you) => you
        ? text.Replace("proved, " + who.Name + " is put", "proved, you are put").Replace(who.Name + " keeps what they hold", "you keep what you hold")
        : text.Replace(who.Name + " keeps what they hold", who.Name + " keeps what " + He(who) + " holds");
    private static string First(Character c) => c.Name.Split(' ')[0];
    private static string He(Character c) => c.Sex == "female" ? "she" : c.Sex == "male" ? "he" : c.Name.Split(' ')[0];
    private static string Him(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "him" : c.Name.Split(' ')[0];
    private static string His(Character c) => c.Sex == "female" ? "her" : c.Sex == "male" ? "his" : c.Name.Split(' ')[0] + "'s";
    /// <summary>How a suit against the house opens, in one of three ways chosen by the suit, so the same house's suits do not read alike
    /// (the persona playtest, B-21: "Calderon's three suits read identically").</summary>
    public static string SuitOpens(World w, string suitId, string other, string over, string stake)
    {
        uint h = 2166136261; foreach (char ch in suitId) { h ^= ch; h *= 16777619; }
        return ((h >> 16) % 3) switch
        {
            0 => $"{other} has brought a suit against your house over {over}: {stake} turn on it.",
            1 => $"{other} sues your house over {over}, for {stake}.",
            _ => $"A clerk of {other} has served the house with a suit over {over}. {stake} turn on it.",
        };
    }

    /// <summary>Who signed the suit, in their own words, and what they are to you where the record says (the persona loop, round 3: "My
    /// nemesis sues me and never speaks"): " Lucan Corwin, your old enemy, has signed it himself. “It is nothing personal,” ..."</summary>
    public static string SuitSigned(World w, Character me, Character? plaintiff)
    {
        if (plaintiff is not { Alive: true }) return "";
        string tie = Ties.Closest(w, me, plaintiff);
        return tie.Length > 0 ? $" {plaintiff.Name}, {tie}, has signed it {Pronoun.Himself(plaintiff)}. {RivalWords.Say(w, plaintiff, RivalWords.Suit, named: false)}"
            : " " + RivalWords.Say(w, plaintiff, RivalWords.Suit);
    }

    /// <summary>What the praetor who hears it is to you, where the record says: " Gaius is your wife's uncle."; "" for none.</summary>
    public static string JudgeTie(World w, Character me, Character? judge) =>
        judge != null && judge.Id != me.Id && Ties.Closest(w, me, judge) is { Length: > 0 } t ? $" {judge.Name.Split(' ')[0]} is {t}." : "";

    /// <summary>The suits between the two houses before this one, said once: how many, and how the last went (B-21).</summary>
    public static string SuitBefore(World w, string otherId, string mineId)
    {
        var past = w.Judgments.Where(j => j.Kind == "suit" && ((j.WinnerId == otherId && j.LoserId == mineId) || (j.WinnerId == mineId && j.LoserId == otherId))).OrderBy(j => j.Turn).ToList();
        if (past.Count == 0) return "";
        var last = past[^1]; string went = LadderSystem.WentSays(w, last, mineId);
        // "The first was in year 3, and your house lost it", not "the first, in year 3, your house lost it" (the Circling Heir run), nor
        // "your houses; the first was in year 3: your house lost it" (the Risen Officer run)
        return $" It is the {Counted.Nth(past.Count + 1)} suit between your houses. The {(past.Count == 1 ? "first" : "last")} was in year {last.Turn}, and {went}.";
    }

    /// <summary>The husband or wife somebody outlived, while they have not married again; null for none.</summary>
    private static Character? LateSpouse(World w, Character c) =>
        w.MarriageOf(c.Id) == null && c.Flags.Contains(CourtshipSystem.WidowedChar)
            ? w.ConnectionsOf(c.Id).Where(r => r.Bond == BondType.Marriage).Select(r => w.Char(r.ToId)).FirstOrDefault(x => x is { Alive: false }) : null;

    /// <summary>The one somebody of the house has asked leave to marry, other than this suitor; null for none.</summary>
    private static Character? OwnMatch(World w, Character kin, string notId) =>
        w.Courtships.FirstOrDefault(x => !x.Incoming && x.Own && x.SuitorId == kin.Id && x.TargetId != notId && x.AskingSince >= 0 && !x.Forbidden && !x.Betrothed) is { } own
        && w.Char(own.TargetId) is { Alive: true } t ? t : null;

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Article(string noun) => Counted.A(noun.ToLowerInvariant());
    private static string Best(Character c) => c.Skills.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key.Replace('_', ' ')).FirstOrDefault() ?? "";
}
