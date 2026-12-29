using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What is said while two people fight (docs/MILITARY.md, "Blade to blade"): what the other's body gives away, what a beat came to, and how it ended. Nothing is said twice in one duel while there is
/// something left unsaid.</summary>
public static class DuelProse
{
    private static readonly Dictionary<string, string[]> Tells = new()
    {
        [Blow.Cut] = new[] { "{His} blade goes up and back over the shoulder. A cut is coming.", "{His} elbow lifts, and {his} weight comes on to the front foot. That is a cut.", "The point drops out of line and the shoulder winds up behind it. {He} means to cut.", "{He} has shown you {his} ribs to get the arm back. A cut, and a big one.", "{His} grip turns over. {He} is going to swing.", "{He} looks at your arm, and then takes care not to. A cut." },
        [Blow.Thrust] = new[] { "{His} hand has gone back to the hip, and the point is looking at you. A thrust.", "{His} back knee bends. {He} is going to come off it in a straight line.", "The blade goes level and very still. A thrust.", "{He} breathes in and holds it. The point is on your breastbone.", "{His} shoulder closes, and there is less of {him} to see. {He} will lunge.", "{He} has stopped circling. {He} has found a line {he} likes, and {he} will go down it." },
        [Blow.Feint] = new[] { "{His} arm is out, but {his} feet have not moved. It is a false one.", "The point flickers high. There is no weight behind it.", "{He} is showing you a blow {he} does not mean to finish.", "{His} eyes are on your guard, and not on you. {He} wants it to move.", "It is a very pretty opening move, and {his} back foot is flat on the ground. A feint." },
        [Blow.Guard] = new[] { "{He} has {his} blade across and {his} weight back. {He} is waiting for you.", "{He} gives you nothing. {He} would like you to try something.", "{He} settles behind {his} guard and gets {his} breath.", "The blade is up and quiet. {He} has all day, or wants you to think so.", "{He} is letting you come to {him}." },
        [Blow.Back] = new[] { "{His} weight has gone to the back foot. {He} is about to give ground.", "{He} glances behind {him}. {He} wants room.", "{His} front heel lifts. {He} is going back.", "{He} has had enough of being this near you." },
        [Blow.Close] = new[] { "{He} drops {his} head and gets low. {He} is coming straight in.", "{His} free hand has come up open. {He} means to get hold of you.", "{He} has stopped looking at your blade. {He} is going to walk through it.", "{His} chin goes down behind {his} shoulder. {He} will charge.", "{He} is bunched like somebody about to break a door." },
    };
    private static readonly Dictionary<string, string> Short = new() { [Blow.Cut] = "a cut", [Blow.Thrust] = "a thrust", [Blow.Feint] = "a feint", [Blow.Guard] = "nothing, and {he} is waiting", [Blow.Back] = "a step back", [Blow.Close] = "a rush" };
    public static string Name(string move) => move switch { Blow.Cut => "Cut", Blow.Thrust => "Thrust", Blow.Feint => "Feint", Blow.Guard => "Guard", Blow.Back => "Step back", _ => "Close in" };
    /// <summary>What each blow is good for, for whoever rests on it.</summary>
    public static string Good(string move) => move switch
    {
        Blow.Cut => "A swing from the shoulder. Good against a feint, and against somebody coming in. A guard turns it, and leaves you open.",
        Blow.Thrust => "A straight lunge, and the deepest wound there is. It stops a rush dead. A guard may turn it, and leave you open.",
        Blow.Feint => "A blow you do not finish. It draws a guard out of place and leaves them wide open. Against a real blow it is no use at all.",
        Blow.Guard => "Turn a cut or a thrust, and whoever struck it is open. With nothing to turn, you get your breath back. A feint or a rush goes through it.",
        Blow.Back => "Let it fall short and rest a little. It costs you a step of ground, and there are not many behind you. A rush that finds nobody stumbles.",
        _ => "Shoulder first, inside the blade. It breaks a guard and throws them off balance. Never into a thrust."
    };

    public static string Fill(string s, Duellist d) => d.Sex == "female" ? s.Replace("{He}", "She").Replace("{he}", "she").Replace("{His}", "Her").Replace("{his}", "her").Replace("{him}", "her") : s.Replace("{He}", "He").Replace("{he}", "he").Replace("{His}", "His").Replace("{his}", "his").Replace("{him}", "him");
    private static string Pick(DuelFight d, string key, string[] from, HashSet<string> said)
    {
        // which of them, and not the words, since the words change with who and where; when all have been said the pool begins again, but never with the one said last
        var L = Enumerable.Range(0, from.Length).Where(i => !said.Contains(key + i)).ToList(); if (L.Count == 0) { for (int i = 0; i < from.Length; i++) said.Remove(key + i); L = Enumerable.Range(0, from.Length).Where(i => from.Length == 1 || !said.Contains(key + ":last" + i)).ToList(); }
        int n = L[(int)(DuelSystem.SeedOf($"{d.Id}:{d.Beats.Count}:{key}") % (ulong)L.Count)]; said.RemoveWhere(x => x.StartsWith(key + ":last", StringComparison.Ordinal)); said.Add(key + n); said.Add(key + ":last" + n); return from[n];
    }
    /// <summary>What the other is about to do, as well as it can be read.</summary>
    public static string Tell(DuelFight d, HashSet<string> said)
    {
        if (d.Doubt.Length == 0) return Fill(Pick(d, "tell_" + d.Tell, Tells[d.Tell], said), d.Foe);
        int n = (int)Math.Round(d.Sure * 10); string a = Short[d.Tell], b = Short[d.Doubt];
        return Fill(Pick(d, "doubt", new[] { $"{{He}} may be shaping for {a}. It may be {b}. About {n} in 10 it is the first.", $"Hard to read. {n} times in 10 a shoulder like that is {a}. The rest, it is {b}.", $"It looks like {a}, and it could turn into {b}. You would put {n} in 10 on what it looks like.", $"{{His}} feet say {a}. {{His}} eyes say {b}. You would believe the feet, {n} times in 10.", $"{{He}} is good at this. It is {a}, or {{he}} wants you to think so, and it is {b}. Call it {n} in 10 for the first.", $"There is a hitch in it. {Cap(a)}, {n} times in 10. If not, {b}." }, said), d.Foe);
    }

    private static string Where(string at) => at switch { "arm" => "the sword arm", "leg" => "the leg", "face" => "the face", _ => "the body" };
    /// <summary>What a beat came to, in a sentence or two.</summary>
    public static string Beat(DuelFight d, DuelBeat b, HashSet<string> said)
    {
        string S(string key, params string[] from) => Fill(Pick(d, key, from, said), d.Foe); var L = new List<string>();
        if (d.Terms == "touch" && (b.HurtA > 0 || b.HurtB > 0))
        {
            string score = $"That is {Counted.Word(d.Me.Hits)} to you and {(d.Foe.Hits == 0 ? "none" : Counted.Word(d.Foe.Hits))} to {{him}}.";
            return Fill((b.HurtA > 0 && b.HurtB > 0 ? S("tb", "A touch each, in the same breath, and you both claim it.", "You ring on {him} and {he} rings on you.") : b.HurtB > 0 ? S("ta", $"A touch, on {Where(b.WhereB)}. {{He}} says a word you did not know {{he}} knew.", $"Clean, on {Where(b.WhereB)}. {{He}} nods.", $"You rap {{him}} on {Where(b.WhereB)}, and {{he}} lifts a hand to own it.") : S("tf", $"{{He}} has you on {Where(b.WhereA)}. It will be blue by supper.", $"A touch to {{him}}, on {Where(b.WhereA)}. {{He}} is kind enough not to smile.", $"You feel that one, on {Where(b.WhereA)}.")) + " " + score, d.Foe);
        }
        if (b.HurtB > 0 && b.HurtA > 0) L.Add(S("both", $"You both go through at once. You have {{him}} in {Where(b.WhereB)}, and {{he}} has you in {Where(b.WhereA)}.", $"Neither of you gives way, and both blades come back red. The {(b.HurtB >= b.HurtA ? "worse" : "lesser")} wound is {(d.Foe.Sex == "female" ? "hers" : "his")}."));
        else if (b.HurtB > 0) L.Add(b.A switch
        {
            Blow.Thrust => S("thr", $"You go in over the hand and take {{him}} in {Where(b.WhereB)}.", $"{(b.B == Blow.Close ? "{He} runs on to your point" : "Your point gets there first")}. It goes into {Where(b.WhereB)}.", $"All your weight is behind it, and it finds {Where(b.WhereB)}.", $"In and out before {{he}} knows. {{He}} puts a hand to {Where(b.WhereB)}."),
            Blow.Close => S("clo", "You are inside {his} blade, and you hit {him} with the hilt, twice.", $"Shoulder, hilt, elbow. {{He}} goes back holding {Where(b.WhereB)}.", "You put {him} back on {his} heels, and the pommel after {him}.", $"There is no room for a blade. You use your forehead, and then your knee, and {{he}} folds over {Where(b.WhereB)}."),
            Blow.Feint => S("fei", $"{{He}} goes for the blow that was not there, and you nick {Where(b.WhereB)} on the way past.", $"It was only meant to frighten {{him}}. {{He}} walks {Where(b.WhereB)} straight on to it.", $"Your wrist turns over at the last moment, and the lie becomes a cut, along {Where(b.WhereB)}."),
            _ => S("cut", $"Your edge opens {Where(b.WhereB)}.", $"You bring it down across {Where(b.WhereB)}, and feel it land all the way to the elbow.", $"The guard is a hand's breadth out, and that is enough. You have {{him}} in {Where(b.WhereB)}.", $"You hit {{him}} in {Where(b.WhereB)}. The plate rings, and gives.")
        });
        else if (b.HurtA > 0) L.Add(b.B switch
        {
            Blow.Thrust => S("ethr", $"{{His}} point is through your guard and into {Where(b.WhereA)}.", $"You see it coming, and it comes anyway. It takes you in {Where(b.WhereA)}.", $"{{He}} is longer in the arm than {{he}} looks. {Cap(Where(b.WhereA))} is suddenly very cold."),
            Blow.Close => S("eclo", $"{{He}} is on top of you, and the hilt catches you in {Where(b.WhereA)}.", "{He} hits you like a door. For a moment you cannot find the floor.", $"All of {{him}} arrives at once. Something hard goes into {Where(b.WhereA)}, and then again."),
            Blow.Feint => S("efei", $"You go for a blow that is not there, and pay for it in {Where(b.WhereA)}.", $"The false one was not altogether false. It leaves a line of red on {Where(b.WhereA)}."),
            _ => S("ecut", $"{{His}} edge gets through, across {Where(b.WhereA)}.", $"You are late by the width of a hand. {{He}} cuts you in {Where(b.WhereA)}.", $"It comes round under your guard and bites into {Where(b.WhereA)}.")
        });
        else L.Add((b.A, b.B) switch
        {
            (Blow.Guard, Blow.Cut or Blow.Thrust) => S("turn", "You turn it. {His} arm goes past you, and the whole of {his} side with it.", "Steel on steel, and it slides away past your shoulder. {He} is off balance.", "You take it on the strong of the blade and throw it wide.", "Your wrist knows what to do before you do. {He} is left with {his} arm out."),
            (Blow.Guard, Blow.Close) => S("shoved", "{He} comes through your guard with a shoulder. You keep your feet, just.", "Your guard is a fine thing, and {he} runs straight through it. You are shoved three steps.", "Your blade is up, and it does not matter. {He} has got both hands on you, and heaves."),
            (Blow.Guard, Blow.Feint) => S("fooled", "You go to meet it, and it is not there. You are wide open.", "{He} never meant it. Your blade is a long way from where you need it."),
            (Blow.Guard, _) => S("rest", "Nobody moves. You hear {him} breathing, and {he} hears you.", "You circle. The breath comes back a little.", "A moment, with nothing in it but looking."),
            (Blow.Feint, Blow.Guard) => S("drew", "{He} goes to meet it, and there is nothing there. {His} whole side is open.", "It works. {His} blade has gone to the wrong place, and {he} knows it."),
            (Blow.Back, Blow.Close) => S("stumble", "{He} charges the place where you were, and stumbles.", "{He} goes by with {his} head down, like a bull past a gate, and has to put a hand to the ground.", "You are not there. {He} takes four steps to stop."),
            (Blow.Back, Blow.Cut or Blow.Thrust) => S("short", "You let it fall short. The wind of it is on your face.", "One step, and {his} point stops a finger's width from you.", "{He} is a foot short of you, and all {his} weight is on that foot."),
            (Blow.Back, _) => S("room", "You make some room, and get a breath or two for it.", "You let some ground go, and {he} does not follow.", "A step, and another. The people behind you have to shuffle back.", "You give {him} the ground, and use the time to get your grip dry."),
            (_, Blow.Guard) => S("stopped", "{He} turns it, and for a moment you are all elbow and no guard.", "It rings off {his} blade. You have left yourself open.", "{He} had that covered before you started. Get your arm back."),
            (_, Blow.Back) => S("air", "{He} is not there any more. You have cut a good deal of air.", "{He} gives a step and lets you miss.", "{He} sways back from the hips, and it goes by under {his} chin."),
            (Blow.Feint, _) => S("nofe", "{He} pays the feint no attention. You get clear, with luck.", "It was a good lie, and {he} was not listening.", "{He} does not so much as blink at it. That was a breath thrown away."),
            (Blow.Close, _) => S("push", "You are breast to breast, and shoving. Neither of you can use a blade. You break apart.", "The two of you meet like carts in a lane. There is a good deal of grunting, and then there is space again.", "Visor to visor. You can hear what {he} thinks of you. Then you shove, and you are apart."),
            _ => S("clash", "The blades meet in the middle, and both of you feel it in the teeth.", "Both of you miss, and both of you know how near it was.", "Steel, sparks, and nothing to show for it.")
        });
        if (d.Terms == "line" && d.Winner < 0) { if (d.Me.Ground <= 0) L.Add(S("myline", "Your heel is on the chalk.", "There is no floor left behind you, only the line.", "One step more, and you are out.")); else if (d.Foe.Ground <= 0) L.Add(S("theirline", "{His} heel is on the chalk. Push.", "{He} is on the line, and knows it.", "One more step back, and {he} is out.")); }
        return string.Join(" ", L);
    }
    /// <summary>What a friend tells the player after a bout: the thing they did most that went wrong, or right. It is true, and it is how the game is learned.</summary>
    public static string Lesson(DuelFight d)
    {
        if (d.Kind != DuelKind.Training || d.Beats.Count == 0) return ""; var B = d.Beats; int N(Func<DuelBeat, bool> f) => B.Count(f);
        var L = new List<(int N, string Says)>
        {
            (N(b => b.A is Blow.Cut or Blow.Thrust && b.B == Blow.Guard && b.HurtB == 0) * 3, "“You keep hitting my guard,” {he} says. “When I am waiting for you, feint, or walk through me. A guard is only good against a real blow.”"),
            (N(b => b.A == Blow.Guard && b.B is Blow.Feint or Blow.Close && b.A == Blow.Guard) * 3, "“You sit behind that guard as if it were a wall,” {he} says. “I only have to feint, or lean on it. Step back from a rush, and cut into a feint.”"),
            (N(b => b.A == Blow.Close && b.B == Blow.Thrust) * 5, "“Never run at a point,” {he} says, and prods the place. “If my hand goes back to my hip, stay where you are.”"),
            (N(b => b.A == Blow.Feint && b.B is Blow.Cut or Blow.Thrust && b.A == Blow.Feint) * 3, "“A feint is a question,” {he} says. “Do not ask it when I am already answering. If a blow is coming, turn it.”"),
            (N(b => b.A == Blow.Back) >= 3 ? 7 : 0, "“You give ground very politely,” {he} says. “There are only so many steps behind you. Turn a blow now and then instead, and then I am the one who is off balance.”"),
            (N(b => b.A == Blow.Guard && b.B is Blow.Cut or Blow.Thrust && b.A == Blow.Guard && b.HurtA == 0) * 2, "“That is the way,” {he} says. “Turn it first, and hit me after, when I am all elbows. You did that well.”"),
        };
        var best = L.Where(x => x.N >= 3).OrderByDescending(x => x.N).FirstOrDefault(); return Fill(best.Says ?? "“You watch the blade,” {he} says. “Watch the feet. The feet do not know how to lie.”", d.Foe);
    }
    /// <summary>How near each of them is to the line, in a dispute: "two steps from the line", "on the line".</summary>
    public static string OnLine(Duellist d) => (State(d) is var s && s == "No ground left" ? "" : s.Replace(", no ground left", "") + ", ") + Steps(d) is var t ? char.ToUpperInvariant(t[0]) + t[1..] : "";
    private static string Steps(Duellist d) => d.Ground <= 0 ? "on the line" : $"{Counted.Word(d.Ground)} {(d.Ground == 1 ? "step" : "steps")} from the line";
    /// <summary>How the fight is won, for under its title.</summary>
    public static string Terms(DuelFight d) => d.Terms switch { "touch" => "Blunted blades, first to three touches", "blood" => "To the first deep wound", "line" => "Over the line, or the first deep wound", "death" => "To the death", _ => "Until one of you yields" };
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>How somebody is, in a few words, for beside their name.</summary>
    public static string State(Duellist d)
    {
        var L = new List<string>(); if (d.Down) return "Down"; if (d.Open > 0) L.Add(d.Open > 1 ? "wide open" : "off balance"); if (d.Breath < 25) L.Add("spent"); else if (d.Breath < 50) L.Add("winded"); if (d.Arm > 0) L.Add(d.Arm > 1 ? "sword arm nearly useless" : "sword arm cut"); if (d.Leg > 0) L.Add(d.Leg > 1 ? "lame" : "leg cut"); if (d.Body > 0) L.Add(d.Body > 1 ? "badly run through" : "wounded in the body"); if (d.Face > 0) L.Add("blood in the eyes"); if (d.Ground == 0) L.Add("no ground left"); return L.Count == 0 ? "Unhurt" : Cap(string.Join(", ", L));
    }
    /// <summary>How somebody gives up: with {his} blade on the ground, as the picture has it, and each in their own way.</summary>
    private static readonly string[] Quarter =
    {
        "{He} opens {his} hand, and the blade falls out of it. “Enough,” {he} says. “I should like to be alive tomorrow.”", "{His} blade rings on the ground. {He} is on one knee, with a hand pressed to {his} side. “Yours,” {he} says.", "“Stop,” {he} says. “Stop. I have a house to go home to.”",
        "{He} looks at the blood on {his} glove as if it were somebody else's. Then {he} lets the blade go. “That will do,” {he} says.", "{He} goes down on one knee, and laughs, and it hurts {him} to. “They told me you were slow.”", "The blade drops. {He} says nothing at all. {He} only turns {his} head aside, and shows you {his} neck, and waits.",
        "“I am done,” {he} says. “Tell them I stood as long as I could.” It is true, and you may tell them so.", "{He} throws the blade down between you, hard, like somebody paying a bill."
    };
    /// <summary>What it came to, when it is over.</summary>
    public static string Ending(DuelFight d)
    {
        var f = d.Foe; if (d.Winner < 0) return ""; bool won = d.Winner == 0; string S(params string[] x) => Fill(x[(int)(DuelSystem.SeedOf(d.Id + ":end") % (ulong)x.Length)], f);
        if (d.Mercy) return d.End == "yield" ? S(Quarter) : S("{He} is down, and trying to reach a blade that is no longer there.", "{He} falls to {his} knees, and cannot get up from them. {He} is looking at you, and breathing.", "{His} leg goes, and then the rest of {him}. The blade skids away across the ground, and you both watch it go.", "{He} tries to stand, twice. Then {he} stays where {he} is, and waits to see what you are.", "It is a while before either of you understands that {he} is not going to get up.");
        if (d.End == "out") return won ? S("{His} heel comes down on the far side of the chalk. {He} looks at it. So does everybody else. “Over,” says the clerk, and writes it down.", "{He} goes back one step too many, and there is a white mark across {his} boot. “Over the line,” says the clerk. The gallery lets its breath go.", "You give {him} your shoulder, and {he} is out, and sitting on the marble. The oldest of the three judges is seen to smile.")
            : S("You feel the chalk under your heel before you see it. “Over,” says the clerk, and writes it down.", "You give one step more than you have. There is chalk on your boot, and the whole court can see it.", "{He} gives you {his} shoulder, and the line goes by under you. “Over,” says the clerk, not looking up.");
        if (d.End == "touches") return won ? S("“Again tomorrow,” {he} says, out of breath. “I had the sun in my eyes.” There is no sun.", "{He} bows, and holds the bow a little too long, because {he} has no breath to get up again.") : S("“You drop your shoulder,” {he} says, not unkindly. “Everybody can see it from the street.”", "{He} salutes. “Better,” {he} says. “Last time you never got near me.”");
        if (d.Scene == "deck" && d.Kind == DuelKind.Battle) return (won, d.End) switch
        {
            (true, "killed") => S("{He} goes down across the threshold, and does not move. Behind {him} the deck goes quiet, one blade at a time.", "It is over between one breath and the next. Somebody at the back of their line lays a rifle down, very carefully."),
            (true, "parted") => "You are both leaning on the walls by the end of it. But it is your people who are still coming through the hole.",
            (true, _) => S("{He} holds the blade out to you by the wrong end, and says a word over {his} shoulder. All down the passage, people stop.", "“Enough. Enough!” {he} shouts, and it is not you {he} is shouting at. The fighting stops, deck by deck."),
            (false, "killed") => "The deck is cold against your back, and the ship is very loud, and then it is not.",
            _ => S("Somebody has you by the collar, and is dragging you back through the hole. It is your own sergeant. “Next time, sir, let us go first.”".Replace(", sir", ""), "You are pulled out of it by the straps, with your boots trailing. The lock shuts on the noise.")
        };
        if (d.Scene == "circle") return (won, d.End) switch
        {
            (_, "blood") => won ? S("That one went deep. The clerk puts up a hand, and it is over. {He} stands looking at the red on the marble as if somebody ought to clean it.", "The clerk has seen enough, and says so. One of the judges is already writing.") : S("That one went deep, and it is yours. The clerk puts up a hand. Somebody in the gallery says a sum of money, quietly.", "The clerk has seen enough of your blood on that floor. The suit is lost."),
            (_, "parted") => won ? "You can neither of you lift an arm. The three judges put their heads together, and find for you." : "You can neither of you lift an arm. The three judges put their heads together, and do not find for you.",
            (true, "killed") => "Nobody had thought it would come to that, over money. The gallery empties very quietly.", (false, "killed") => "You are looking up at the ceiling of the court. It has stars painted on it. You had never noticed.",
            (true, _) => S("{He} drops {his} blade inside the circle. “Have it,” {he} says. “Have all of it.”", "You step back, and {he} walks out over the chalk without looking at anybody."), _ => S("You let the blade go. It is a great deal of money. It is not so much as all that.", "{He} waits until you have said it loudly enough for the clerk.")
        };
        if (d.Scene == "stake") return (won, d.End) switch
        {
            (true, "killed") => S("{He} goes down on the painted line, halfway between the ships. On the far ramp somebody screams a name. Then the engines change their note.", "It is very quick. You look up, and all along the other ramp they are putting their helmets back on."),
            (true, "parted") => "Neither of you can lift an arm. It is {his} own people who call it, and they call it for you.".Replace("{his}", Pronoun.His(f.Sex)),
            (true, _) => S("You put out a hand. {He} looks at it, and at the ships, and at it again. Then {he} takes it, and on both ramps people sit down where they are.", "You step back. {He} gets up by stages. “Well,” {he} says, “that is a good many people who will be home for dinner.”"),
            (false, "killed") => "The sky is going pink. Somebody is running. You hope that they will all have the sense to go home.",
            _ => S("{His} point is at your throat, and behind it you can see your own ship, with every face in it. Then the point goes away. “Go and tell them,” {he} says.", "{He} lets you up. It is a long walk back to your own ramp, and nobody on it says a word until you are inside.")
        };
        if (d.Scene == "gate") return (won, d.End) switch
        {
            (true, "killed") => S("{He} goes down between the two lines, and does not get up. Nobody on either side makes a sound.", "{He} is dead before {he} reaches the ground, and two armies have seen it."),
            (true, "parted") => "Neither of you can lift an arm. But it is {he} who turns and walks back first, and everybody sees it.".Replace("{he}", Pronoun.He(f.Sex)),
            (true, _) => S("{He} kneels on the open ground, in front of {his} own people, and gives you the blade.", "You step back and let {him} up. {He} walks to your lines without {his} sword, and {his} own people have to watch {him} do it."),
            (false, "killed") => "You are looking at the sky. It is full of sparks, going up.",
            _ => S("You are carried back to your own line on a door. Behind you, they are singing.", "{He} lets you go. You walk back across all that open ground, and it is a long way.")
        };
        return d.End switch
        {
            "blood" => won ? S("That one went deep. {He} looks at it, and the seconds step between you.", "The seconds have seen enough. They step in with their arms out, and {he} lets them.") : S("That one went deep, and it is yours. The seconds step between you.", "The seconds have seen enough of your blood. They step in, and {he} puts up {his} blade at once."),
            "parted" => won ? "You can neither of you lift an arm. The seconds call it, and they call it for you." : "You can neither of you lift an arm. The seconds call it, and they do not call it for you.",
            "killed" => won ? S("{He} does not say anything. It is very quiet afterwards.", "It is quick. You find you have been holding your breath.") : S("You are on your back, and the light has gone strange. You hear {him} say your name, quite kindly."),
            _ => won ? S("You give {him} a hand up. {He} looks at it for some time before {he} takes it.", "You step back, and let {him} find {his} feet.") : S("You are on the ground with {his} point at your throat. It stays there for a long moment, and then it goes away.", "“That will do,” {he} says, and puts up {his} blade. You will live.")
        };
    }
}
