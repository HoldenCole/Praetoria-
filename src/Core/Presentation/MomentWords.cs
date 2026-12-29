using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The written words of the year's moments (the persona playtest, B-09: "the biggest moments have the voice of an accountant"): a "why"
/// sentence drawn from the cause the game knows (the regard book's biggest reason, the war's cause, the vote), and a closing line from a
/// pool for each kind of moment, six or more, never the same twice in a game while the pool lasts (<see cref="Moment.Nth"/>). The figures
/// stay the card's second line (<see cref="Moment.Text"/>). Dry on purpose: one image a line, short sentences, the last clause doing the
/// work. Read only; no dice.
/// </summary>
public static class MomentWords
{
    /// <summary>The closing lines of each kind of moment (B-09). A kind with none here takes the pool of the kind it is told like.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Pools = new Dictionary<string, string[]>
    {
        [YearMoments.War] = new[]
        {
            "The Senate will be told of it before nightfall, and will do nothing.",
            "Somewhere a clerk is already writing down what it will cost.",
            "The yards keep the night shift on, and nobody has to ask why.",
            "The crews will hear of it in the morning, and the creditors by noon.",
            "There is no court to appeal to now, only the fleets.",
            "The chamberlain starts a fresh page in the ledger, headed with the enemy's name.",
            "The charts come up from the archive, and the lamps stay lit over them.",
        },
        [YearMoments.PeaceBroken] = new[]
        {
            "Their seal is on the treaty and on the declaration, in the same red wax.",
            "The crews paid off at the peace are sent for again.",
            "The same quarrel, the same house, and a new year to bleed in.",
            "Nobody in the chamber is surprised. Nobody says so.",
            "They kept the peace exactly as long as it suited them.",
            "The treaty is still in the archive, for what it was worth.",
            "The envoys who made the peace pass in the Senate's lobby and do not look up.",
        },
        [YearMoments.WarWon] = new[]
        {
            "The house hangs out its colours, and the bill comes after.",
            "Tonight the house is toasted across the Reach. Tomorrow it is asked for loans.",
            "The Senate sends its congratulations, and counts the house's hulls.",
            "Victory has many authors, and by morning most of them have written to say so.",
            "Enjoy the evening. The Reach remembers victories for about a year.",
            "The admiral's report is long. Its last page is the names of the dead.",
        },
        // the closing line of a war won, by what it cost against what the house had (round 2, H-16; WarLedger.Toll)
        [WarWonCostly] = new[]
        {
            "It will be called a great victory. It was a costly one.",
            "The fleet comes home lighter than it left.",
            "The names of the lost are read out before the toasts.",
            "The house won the war and paid for every year of it.",
            "The yards will be busy for years making good what it cost.",
            "The house hangs out its colours, and the bill comes after.",
        },
        // won with the purse, not the hulls: nothing in it of ships lost
        [WarWonDear] = new[]
        {
            "Every hull came home. The house's credit did not.",
            "It was won with the purse as much as the guns, and the purse is lighter for it.",
            "The fleet comes home. The accounts will take longer to mend.",
            "The ledger, not the fleet, carries the scars of this one.",
            "The house won the war and paid for every year of it.",
            "The house hangs out its colours, and the bill comes after.",
        },
        [WarWonCheap] = new[]
        {
            "It was cheaply bought, as wars go.",
            "The fleet comes home with nearly every hull it took out.",
            "Few wars are won so lightly. The other houses have noticed.",
            "The bill for it is a small one, and the Senate knows it.",
            "Victory has many authors, and by morning most of them have written to say so.",
            "Enjoy the evening. The Reach remembers victories for about a year.",
        },
        // the march on the capital, by how it ended (round 2, H-16: "the civil war its own words")
        [CivilCrowned] = new[]
        {
            "Four centuries of the Republic end in a single dispatch.",
            "The Senate house is quiet tonight. Tomorrow it will be told what it is for.",
            "The fasces are carried to a new door.",
            "The houses count who stood where, and so does the throne.",
            "The lanes are open again. They answer to one hand now.",
            "Nobody in the capital calls it a war. They call it the change.",
        },
        [CivilSaved] = new[]
        {
            "The Republic stands. Its enemies are counted, and named.",
            "The Senate votes thanks to its fleets, and fines to the rest.",
            "The capital's orbit is the Senate's again.",
            "The consuls sleep tonight. The general's friends do not.",
            "The general's standards are carried into the Senate house, furled, and counted.",
            "The houses that wavered are remembered as carefully as those that marched.",
        },
        [YearMoments.WarLost] = new[]
        {
            "The house will be spoken of carefully for a while.",
            "Defeats are paid for twice: once in hulls, once in standing.",
            "Nobody blames the dead. The living are another matter.",
            "The Senate offers its regrets, and then its terms.",
            "It could have been worse, people say, which is not a comfort.",
            "The lists of the fallen are posted, and read, and taken down.",
            "Old friends of the house find they are busy this season.",
        },
        // a war lost with no hull of the house lost: nothing of the dead or the fallen (the persona playtest, round 3: "Nobody blames the
        // dead" under a war in which nobody died)
        [WarLostBloodless] = new[]
        {
            "The house will be spoken of carefully for a while.",
            "Not a hull was lost, and the war was lost all the same.",
            "The Senate offers its regrets, and then its terms.",
            "It could have been worse, people say, which is not a comfort.",
            "Old friends of the house find they are busy this season.",
            "A war can be lost at a table as surely as in the lanes.",
        },
        [YearMoments.WarOver] = new[]
        {
            "Nobody won it, which is how most wars end.",
            "The fleets stand down. The grudge does not.",
            "Each admiral writes home that the other one blinked first.",
            "Both houses will tell it as a win. Neither will believe the other.",
            "The cost is in the ledger. The reason is already forgotten.",
            "It ended the way it began: over less than anyone admits.",
        },
        [YearMoments.Death] = new[]
        {
            "The house is quieter tonight.",
            "An empty chair stays at the table for a while.",
            "The name goes into the family roll, in a careful hand.",
            "Someone has to answer the letters. Someone always does.",
            "The chamberlain puts off the dinner, and then the one after it.",
            "The household speaks of the dead in the present tense, and corrects itself.",
        },
        // a death in the spouse's family, of one the head was close to (round 3; YearMoments.Kin.cs)
        [YearMoments.Mourned] = new[]
        {
            "Two houses wear grey this month, and one of them is yours.",
            "The funeral is in another house's hall, and you stand near the back of it.",
            "Your children ask what they are to call the empty chair at their grandparents' table.",
            "A letter in a hand you know comes after the funeral. It was written before.",
            "The other house buries its own. Yours keeps the quiet.",
            "There is a portrait to be hung, and nobody wants to say where.",
        },
        [YearMoments.Succession] = new[]
        {
            "The house is yours. So is everything it owes.",
            "The seal passes to a new hand, and the clerks bow to it.",
            "The old head's last orders are on the desk, half done.",
            "The letters of condolence come in by the sackful. Most of them want something.",
            "The name is the same. The house is not.",
            "You sit in the chair, and it does not yet fit.",
        },
        [YearMoments.Marriage] = new[]
        {
            "Two houses drink to it. Their ledgers will have to be introduced.",
            "The musicians play until the lamps are low.",
            "By midnight the two families share one table. It took a month of letters.",
            "Someone's cousin made a speech. It was too long, and nobody minded.",
            "The couple are toasted until the toasts run out of words.",
            "The house has one more at its table, and one more name to remember.",
        },
        [YearMoments.Birth] = new[]
        {
            "The household finds reasons to walk past the nursery.",
            "Everybody says whose nose it has, and everybody disagrees.",
            "The house is one larger, and noisier in the night.",
            "A name is chosen, and the roll is written up again.",
            "It will be years before anyone asks what this child wants.",
            "The physicians are pleased. The nurse is in charge.",
        },
        [YearMoments.Consul] = new[]
        {
            "The ivory chair is cold, and it is yours for the year.",
            "The lictors wait at the door. They will be waiting every morning now.",
            "The Reach does not trust its consuls. It votes for them anyway.",
            "Your colleague smiles at you across the dais. Watch the smile.",
            "By noon the anteroom is full of people who were always your friends.",
            "Every house that voted for you will want a word by the end of the week.",
        },
        [YearMoments.RankWon] = new[]
        {
            "The heralds will need new banners, and the house a larger door.",
            "Higher seats are draughtier. Nobody climbs down for that.",
            "The houses that were your equals are learning to say so less.",
            "The seal-cutter is sent for. The old seal goes into a drawer.",
            "A new line is cut into the house's arms, and gilded.",
            "Invitations arrive from people who did not know your name last year.",
        },
        [YearMoments.Act] = new[]
        {
            "The clerks of the chamber write it into the law of the Reach.",
            "A law is a vote that keeps on working after everyone goes home.",
            "Those who voted against it will remember who moved it.",
            "The benches empty, and your motion is the law.",
            "It was carried by votes, and votes were carried by favours.",
            "Tomorrow it is merely the law, and someone will want it changed.",
        },
        // the verdicts on charges, by which way they went for the house (the persona loop, round 3: "Each side's counsel bills by the day"
        // under a conviction won with no counsel hired)
        [ConvictionWon] = new[]
        {
            "The clerk enters the verdict in the rolls. The ink is dry before the other house has finished counting what it cost.",
            "Five years is a long time to stand outside the chamber and watch others go in.",
            "Your house is thanked in public by people who are glad it was not them.",
            "The record of the court will say it so for ever, and the other house will remember who read it out.",
            "There is no shouting in the court. There will be plenty of it elsewhere tonight.",
            "Somewhere a seat in the chamber is empty, and your house knows why.",
        },
        [ConvictionLost] = new[]
        {
            "The accused leaves by the front steps, slowly, so that everyone can see.",
            "A charge that fails is remembered longer than one that is proved.",
            "Your house paid to be seen to fail, and the Reach saw it.",
            "The other house will not bring it up again. It will not need to.",
            "The praetor was not persuaded. The Reach was watching to see whether it would be.",
            "The fee is paid, the day is lost, and the quarrel goes on.",
        },
        [KinConvicted] = new[]
        {
            "The name is struck from the roll of those who may stand. It will be written back, in time.",
            "The house pays, and the house remembers whom it paid.",
            "Five years out of office is a long time, and those who did this will be watching every one of them.",
            "The verdict is read out once. It is repeated for years.",
            "The fine is the smaller part of it.",
            "Letters of sympathy arrive from houses that were in the court to watch.",
        },
        [KinLetGo] = new[]
        {
            "The charge is struck from the rolls. The other house will look for another.",
            "Acquitted is not the same as forgotten, but tonight it will do.",
            "The praetor rises, and your people leave the court together, which is the point.",
            "The other house paid for a charge that came to nothing, and the Reach noticed.",
            "Nobody from the other house stays to watch your people leave.",
            "The charge is answered. The grudge behind it is not.",
        },
        // the closing line of a motion carried, by its kind (the persona loop, round 2, B-07: "a censure is not a law"; "Tomorrow it is
        // merely the law" for an appointment)
        [ActCensure] = new[]
        {
            "The censure is read into the record, and the house it names reads it twice.",
            "A censure takes nothing but a name's good standing. That is not nothing.",
            "Those who voted for it will find the censured house has a long memory.",
            "The chamber has said what it thinks. It rarely says it so plainly.",
            "The clerks file it under the house's name, where it will stay.",
            "A house can be fined and forget it. A censure is harder to forget.",
        },
        [ActCommission] = new[]
        {
            "The commission is sealed, and the one it names has work to do.",
            "The chamber gives the command. The one who holds it will be judged by it.",
            "A post given by the Senate can be taken back by the Senate.",
            "The orders are copied out, and a courier waits at the door.",
            "Everyone who voted for it will expect to hear how it goes.",
            "The house that holds it now holds the blame as well.",
        },
        // a triumph voted has its own words, not the commission's (the persona round, the science fiction reader: "The card's caption was the
        // one for a commission")
        [ActTriumph] = new[]
        {
            "The day is set, and the route is swept the night before.",
            "The Senate has voted the laurels. The city will want to see who wears them.",
            "Somewhere a clerk is already counting what the day will cost.",
            "A triumph is given once. The houses that voted against it will remember the date.",
            "The crews will march first, and the cheering will be loudest for them.",
            "The laurels are cut, and the one they are cut for has a speech to write.",
        },
        [ActRecognition] = new[]
        {
            "The chamber acknowledges it, and the heralds take note.",
            "What was claimed is recognised. What was owed is another matter.",
            "The name is written into the rolls of the Reach in a fair hand.",
            "Recognition costs the chamber nothing, and is worth a great deal.",
            "The other houses will treat the matter as settled. Most of them.",
            "The other houses' clerks copy it down, whether their heads like it or not.",
        },
        // a vote on raising a house to the first rung (round 3): carried, or the Republic held
        [GreatVoteCarried] = new[]
        {
            "The roll of the Reach has a name at its head now, and every house reads it.",
            "The house that is first will be asked for everything, and will expect to be.",
            "The heralds have a new style to learn. The other houses have a new habit.",
            "It is only a rank. Ranks have a way of not staying only that.",
            "The chamber empties slowly. Nobody wants to be seen hurrying to offer congratulations.",
            "Every vote cast against it was noted, by the house it was cast against.",
        },
        [GreatVoteHeld] = new[]
        {
            "The roll of the Reach has no name at its head, and the chamber means to keep it so.",
            "The house that asked goes home a house like any other. It will not forget who sent it.",
            "Nobody cheers in the Senate. A good many people dine well tonight.",
            "The clerks file the count. The generals read it.",
            "A republic is kept by votes like this one, and lost by the ones nobody bothered to count.",
            "It was close. The next one may not be.",
        },
        [ActPetition] = new[]
        {
            "The estate that asked for it has its answer, and will ask again.",
            "A petition granted is a debt the estate will remember, for a while.",
            "The clerks send the answer down to the estates by the evening post.",
            "The chamber listened, which is more than it often does.",
            "Those who brought the petition are toasting the house that moved it.",
            "What the estates ask for this year they will expect next year.",
        },
        [ActPeace] = new[]
        {
            "The fleets will be told to stand down by the morning.",
            "The chamber has ended the war. The houses have not yet forgiven it.",
            "A peace made by the Senate is kept because the Senate is watching.",
            "The yards stop working nights, and the crews come home.",
            "Nobody won it in the chamber either, but at least it is over.",
            "The terms are posted at the doors, and read by the families of the dead.",
        },
        [ActWar] = new[]
        {
            "The Senate has voted for a war. Others will fight it.",
            "The fleets will want ships, and the treasury will want reasons.",
            "The chamber is brave tonight. The crews will have to be braver.",
            "War beyond the Reach is cheaper to vote for than to pay for.",
            "The houses that voted for it will be asked to send hulls.",
            "The vote was loud. The war will be long.",
        },
        // the wedding's closing line by the dowry (B-07: "The guests will talk about the dowry" for a match made with no dowry)
        [WeddingNoDowry] = new[]
        {
            "No dowry changed hands. The guests noticed, and said so in whispers.",
            "A match made without a dowry is a match somebody wanted.",
            "The ledgers of the two houses are untouched. The couple are not.",
            "There was no dowry to speak of, so everyone spoke of the couple instead.",
            "Nobody paid for this marriage, which is why some will say it was dear.",
            "The house gives its name and nothing else. It is enough, this time.",
        },
        [WeddingPartDowry] = new[]
        {
            "Part of the dowry was on the table. The rest was a promise, and everyone was careful to call it one.",
            "The dowry came short, with a letter about when the rest would come. The letter was very well written.",
            "Some of what was agreed was paid. Nobody said so until the second bottle.",
            "They counted what there was of the dowry twice, as if it might have grown.",
            "What was still owing was mentioned once, by an uncle, who was then asked to dance.",
            "The treasurer had a word to say about the sum. The treasurer was given cake.",
        },
        [WeddingSmallDowry] = new[]
        {
            "The customary dowry was counted out and signed for, and nobody could say either house was cheated.",
            "Custom's dowry, on custom's terms: the clerks had the contract by heart before it was signed.",
            "The settlement is fair, and the lawyers went home early.",
            "Two houses drink to it. Their ledgers will have to be introduced.",
            "The money is the least of what the two houses have promised.",
            "The house has one more at its table, and one more name to remember.",
        },
        [WeddingLavishDowry] = new[]
        {
            "The guests will talk about the dowry. The couple will talk about everything else.",
            "The dowry was counted out in the hall, where everyone could see it.",
            "A dowry like that buys a great deal of goodwill, and some envy.",
            "The bankers of both houses attend, and are toasted, and smile.",
            "The Reach will remember the size of the settlement longer than the vows.",
            "A lavish match: the house's credit rises with it, for a season.",
        },
        // a death that changes your world, and the lead of a bench won (B-01, B-17)
        [YearMoments.Fallen] = new[]
        {
            "The Reach goes into black for the day, and goes back to business by evening.",
            "By evening the clients of the dead are writing to the heir.",
            "Everything you built with the dead must be built again with the living.",
            "A great chair is empty, and someone is already measuring it.",
            "The funeral will be grand. What follows will be grander, or worse.",
            "You will be at the funeral. So will everyone who wants something.",
        },
        [YearMoments.BenchLed] = new[]
        {
            "The bench will follow your lead until it does not.",
            "Leading a bench is mostly listening to it.",
            "The houses that chose you will want to be remembered for it.",
            "The leader you displaced still sits on the same bench.",
            "Your name is first on the bench's roll now. So is your blame.",
            "The chamber counts your bench as yours, and so do its enemies.",
        },
        [YearMoments.Promoted] = new[]
        {
            "The ones who served with you will tell the story of it better than it was.",
            "It weighs what the last one weighed. Everyone else thinks it weighs more.",
            "Somewhere a captain you once overtook is reading the same list.",
            "There will be a dinner. You will be asked to say a few words, and nobody will remember them.",
            "The first order you give in it will be looked at very closely.",
            "Your old rank goes in a drawer, with the others.",
        },
        [YearMoments.Enemy] = new[]
        {
            "You will not be at the funeral. Nobody expects you to be.",
            "The quarrel ends at the graveside, or it passes to the heirs.",
            "Nobody in the Reach will say you are glad. Some will think it.",
            // said of an enemy of one year as of twenty (the Imperial Court playthrough: "An enemy of years" of a quarrel two years old)
            "An enemy, and now a name in someone else's family roll.",
            "For a while yet you will look for the name in the dispatches.",
            "You find you have nothing to say about it, and say nothing.",
        },
        [YearMoments.Reign] = new[]   // the new reign (round 2, F-06)
        {
            "The court bows to a new face, and learns it.",
            "A throne does not mourn. It is only sat on again.",
            "Every favour at court is owed to a person, and the person has changed.",
            "The chamberlain has a new list of names, and yours is somewhere on it.",
            "The old reign is a portrait in the gallery now.",
            "Nobody at court says what the last one would have done. Not aloud.",
        },
        [YearMoments.Ambition] = new[]
        {
            "It is quieter than you thought it would be.",
            "The thing is done. The wanting takes longer to go.",
            "Nobody else marks the day. You do.",
            "The next morning there is an hour you do not know what to do with.",
            "You wanted it, you worked for it, and now you have it. Few can say as much.",
            "The house will remember the head who did this.",
        },
        [YearMoments.HouseAim] = new[]
        {
            "The lamps burn late in the hall. For once nobody counts what they cost.",
            "The steward asks whether to write it in the house's book. You say that you will write it.",
            "Somebody opens the good bottle. Somebody else admits that it was opened last year.",
            "The servants know before you tell them. They have been counting too.",
            "Tomorrow there will be petitions. Tonight there is cake.",
            "You go round the house once before bed, and touch the doors.",
        },
        [YearMoments.Knife] = new[]
        {
            "The guards are doubled, and everyone eats a little more slowly.",
            "In the Reach a knife is also a message.",
            "Nobody saw it done. Everybody says that they knew.",
            "The household locks doors it used to leave open.",
            "A taster is hired for the kitchens. Nobody mentions it at dinner.",
            "Somewhere a purse is paid out in a back room, in coin that cannot be traced.",
        },
        [YearMoments.WorldWon] = new[]
        {
            "The old flags come down before breakfast. Somebody has kept one.",
            "The keys come up on a tray. There are a great many of them, and none is labelled.",
            "Its people watch from the windows, to see what sort of people you are.",
            "The clerks start a new page, and rule the lines with care.",
            "By evening there are nine petitions. The first is about a drain.",
            "Taking it was the short part.",
        },
        [YearMoments.WorldLost] = new[]
        {
            "The maps in the house will have to be painted again.",
            "Its people will learn new names for their rulers, and new taxes.",
            "A world is lost in a season, and won back, if at all, in years.",
            "Its revenues will feed someone else's fleets now.",
            "The house is smaller, and the Reach has noticed.",
            "Somewhere a governor's portrait is taken down.",
        },
        [YearMoments.Election] = new[]
        {
            "The count is posted on the doors of the chamber, and read twice.",
            "Votes are bought, promised and given. A few are even meant.",
            "Office in the Reach is a year of work and a lifetime of favours owed.",
            "The losers are gracious in public.",
            "The chamber has spoken, at length.",
            "The canvassers are paid off at the door, and go on to the next house.",
        },
        [YearMoments.OfAge] = new[]
        {
            "The tailor is sent for, and the old coats go to a younger cousin.",
            "There is a place at the long table now, and it is no longer at the far end.",
            "The chamberlain begins to address the letters to a new name.",
            "The tutors are paid off. The lessons from here on are set by the Reach.",
            "Somewhere in the Reach, another house is already thinking about a match.",
            "Nobody is asked whether they are ready. Nobody ever was.",
        },
        [YearMoments.Friend] = new[]
        {
            "A letter of condolence goes to another house. It takes three drafts.",
            "There was one door in the Reach that opened without a reason. It is shut now.",
            "The last letter between you is still on the desk, unanswered.",
            "The other house will mourn in its own way. Yours waits to be told how.",
            "Friendships across two houses are rare in the Reach. This one is over.",
            "Your own household hardly knew the face. You notice that, tonight.",
        },
        [YearMoments.RankLost] = new[]
        {
            "The clerks of the Senate move the house's name down the roll.",
            "The old rank is struck through in the register, neatly, as clerks do.",
            "Invitations that came by courier now come with the ordinary post.",
            "Nobody mentions it at dinner. Everybody mentions it everywhere else.",
            "The rank went in a year. Getting it back will take longer.",
            "The house's neighbours are very kind about it, which is worse.",
        },
        [YearMoments.Suit] = new[]
        {
            "The advocates are sent for, and arrive already knowing what it will cost.",
            "A summons is one sheet of paper. It weighs more than it looks.",
            "The other side has already taken the better rooms near the court.",
            "Until the judgment, every letter the house writes may be read out in court.",
            "The house's clerks begin to look for papers nobody thought would matter.",
            "Nobody in the Reach goes to law for the money alone.",
        },
        [YearMoments.Verdict] = new[]
        {
            "The praetor rises, and the court empties into the street.",
            "The law has spoken. It does not always speak clearly.",
            "The clerks file the judgment, and the houses file their grudges.",
            "Each side's counsel bills by the day, and the days are long.",
            "The advocates are paid either way.",
            "The record of the court will say it so for ever.",
        },
    };

    /// <summary>Pools of closing lines that are not a kind's own (<see cref="Moment.CloseFrom"/>).</summary>
    public const string WarLostBloodless = "war_lost_bloodless";
    public const string ConvictionWon = "conviction_won", ConvictionLost = "conviction_lost", KinConvicted = "kin_convicted", KinLetGo = "kin_let_go";
    public const string WarWonCostly = "war_won_costly", WarWonDear = "war_won_dear", WarWonCheap = "war_won_cheap", CivilCrowned = "civil_crowned", CivilSaved = "civil_saved",
        GreatVoteCarried = "great_vote_carried", GreatVoteHeld = "great_vote_held",
        ActCensure = "act_censure", ActCommission = "act_commission", ActTriumph = "act_triumph", ActRecognition = "act_recognition", ActPetition = "act_petition", ActPeace = "act_peace", ActWar = "act_war",
        WeddingNoDowry = "wedding_no_dowry", WeddingSmallDowry = "wedding_small_dowry", WeddingPartDowry = "wedding_part_dowry", WeddingLavishDowry = "wedding_lavish_dowry";

    /// <summary>The pool of a motion carried, by its kind (B-07): an Act of law takes the Act's own.</summary>
    public static string ActPool(string motionKind) => motionKind switch
    {
        "censure" or "embargo" or "breakup" or "recall" or "recall_consul" => ActCensure,
        "triumph" => ActTriumph,
        "commission" or "absence" or "home" => ActCommission,
        "recognition" or "elevation" or "lift_embargo" => ActRecognition,
        "petition" => ActPetition,
        "peace" or "foreign_peace" => ActPeace,
        "foreign_war" or "reconquest" => ActWar,
        _ => "",
    };

    /// <summary>The pool of a wedding by its dowry (B-07): none, small (the customary terms), lavish (the rich ones).</summary>
    public static string WeddingPool(Marriage m) =>
        m.DowryAgreed > 0 && m.Dowry > 0 && m.Dowry < m.DowryAgreed ? WeddingPartDowry : m.DowryLevel == "rich" ? WeddingLavishDowry : m.DowryLevel == "none" || m.Dowry <= 0 && m.DowryAgreed <= 0 ? WeddingNoDowry : WeddingSmallDowry;

    /// <summary>The kinds told like another, for their closing line.</summary>
    private static string PoolOf(string kind) => kind switch
    {
        YearMoments.SeatLost => YearMoments.WorldLost,
        YearMoments.Battle or YearMoments.Siege => YearMoments.War,
        _ => kind,
    };

    /// <summary>The closing line of the <paramref name="nth"/> moment of a kind in a game: the pool in a turn that starts at a place of
    /// the game's own (<paramref name="salt"/>), so two games do not open their pools on the same line, and one game does not say a line
    /// twice until all the pool has been said.</summary>
    public static string Close(string kind, int nth, int salt)
    {
        if (!Pools.TryGetValue(PoolOf(kind), out var pool) || pool.Length == 0) return "";
        return pool[(int)(((long)Math.Max(0, nth) + (salt & 0x7fffffff)) % pool.Length)];
    }

    /// <summary>A number of the game's own, the same for the whole of a game and saved with it: where the pools start.</summary>
    public static int Salt(World w)
    {
        uint h = 2166136261;
        void Mix(string s) { foreach (char ch in s) h = (h ^ ch) * 16777619; }
        Mix(w.Start);
        if (w.Galaxy != null) foreach (var sys in w.Galaxy.Systems.OrderBy(kv => kv.Key, StringComparer.Ordinal).Take(6)) Mix(sys.Key + sys.Value.Name);
        return (int)(h & 0x7fffffff);
    }

    // ---------------- why ----------------

    /// <summary>Why a house declares war on yours, as a written sentence: blood between the houses, else the biggest reason in its head's
    /// regard book of you, else the war's cause as the house was told it.</summary>
    public static string WarWhy(World w, House foe, Character? foeHead, Character head)
    {
        // and the rival's own letter, in the rival's own words (the persona loop, round 3: "the rival never speaks")
        string letter = foeHead != null ? " " + RivalWords.Say(w, foeHead, RivalWords.War, named: false) : "";
        if (FeudSystem.Between(w, foe.Id, head.HouseId)) return $"There is blood between your house and {foe.Name}, and blood is not settled in the Senate. {foe.Name} declares war.";
        if (foeHead != null && Grudge(w, foeHead, head) is { Length: > 0 } grudge) return $"{grudge} {foe.Name} declares war.{(grudge.StartsWith(foeHead.Name, StringComparison.Ordinal) ? letter : " " + RivalWords.Say(w, foeHead, RivalWords.War))}";
        int theirs = FleetSystem.StrengthOf(w, foe.Id), ours = FleetSystem.StrengthOf(w, head.HouseId);
        string who = foeHead != null ? $"{foeHead.Name} of {foe.Name}" : foe.Name;
        return theirs > ours * 2 ? $"{who} has counted your hulls and {(foeHead != null ? "the house's" : "its")} own, and likes the sum. {foe.Name} declares war.{letter}" : $"{who} wants what your house holds, and has stopped pretending otherwise.{letter}";
    }

    /// <summary>Why a house broke a peace with yours: the peace named, and the cause the war gave for it where it gave one (round 4,
    /// politician W15: "one war with two reasons", the grudge on the moment and another cause on the report), else the grudge under it.</summary>
    public static string PeaceBrokenWhy(World w, House foe, Character? foeHead, Character head, War broken, War? war = null)
    {
        if (war != null && (war.BrokeTruceWhy.Length > 0 ? war.BrokeTruceWhy : war.Why) is { Length: > 0 } cause)
            return cause.StartsWith("for ", StringComparison.Ordinal) ? $"The peace of year {broken.EndedYear} is torn up, {cause}." : $"The peace of year {broken.EndedYear} is torn up. {Cap(cause)}.";
        string grudge = foeHead != null ? Grudge(w, foeHead, head) : "";
        return $"The peace of year {broken.EndedYear} is torn up. " + (grudge.Length > 0 ? grudge : $"{foe.Name} never meant it to last.");
    }

    /// <summary>Why a house declares war on yours, as the war states it: the cause its declaration gave, which the report of it said
    /// (round 4, politician W15: "one war, two reasons"), with the rival's own letter; a war that gave none, as <see cref="WarWhy(World, House, Character?, Character)"/>.</summary>
    public static string WarWhy(World w, House foe, Character? foeHead, Character head, War war)
    {
        if (war.Why.Length == 0) return WarWhy(w, foe, foeHead, head);
        // declared by a head who leads the house no longer: the grudge was his, and the card says who keeps the war, not a letter in
        // the new head's name under the old head's grudge (The New Man playthrough)
        if (w.Char(war.DeclaredBy) is { } by && foeHead != null && by.Id != foeHead.Id)
            return $"{Cap(war.Why)}. {foe.Name} declares war.{YearMoments.DeclaredThenSays(by, foeHead, foe)}";
        string letter = foeHead != null ? " " + RivalWords.Say(w, foeHead, RivalWords.War, named: !war.Why.StartsWith(foeHead.Name, StringComparison.Ordinal)) : "";
        return $"{Cap(war.Why)}. {foe.Name} declares war.{letter}";
    }

    /// <summary>Who stands beside the head on the day the house's aim is met: a husband or wife, and one more of the blood who was there from the start.</summary>
    public static IReadOnlyList<Character> AimBeside(World w, Character head)
    {
        var spouse = DynastySystem.Spouse(w, head); var kin = AmbitionSystem.Members(w, w.House(head.HouseId)!).Where(c => c.Id != head.Id && c.Id != spouse?.Id && c.Age >= 12 && Kinship.Of(w, head, c).Length > 0)
            .OrderByDescending(c => Opinion.Of(w, c.Id, head.Id)).ThenBy(c => c.Id, StringComparer.Ordinal).Take(spouse == null ? 2 : 1);
        return (spouse is { Alive: true } ? new[] { spouse } : Array.Empty<Character>()).Concat(kin).ToList();
    }
    /// <summary>The start's own aim met, in the words of the start: the place, the people and the wound it opened on (the price trend,
    /// 2026-12-24: "generic: no Anvil's Rest, no father, no two hundred names"). Only for the head who set out on it; empty for any other aim.</summary>
    public static string StartAimWhy(World w, Data.ContentDatabase content, Character head, House house, string title)
    {
        if (w.Counter("generation") > 0 || Goals.Start(w, content, head, house)?.Title != title) return "";
        string Alive(string id, string said) => w.Char(id) is { Alive: true } c && c.HouseId == house.Id ? " " + said : "";
        return w.Start switch
        {
            "the_fallen_house" => (w.Holding("harrow_forge")?.OwnerId == house.Id ? "The forges at Anvil's Rest are lit, and they are yours. " : "Anvil's Rest is still in other hands, and the house stands without it. ")
                + "In the bottom drawer of your father's desk there is a list in his small hand, two hundred names. You read it through from the top, as he must have done the winter that he died. Then you tell the empty chair what the ledger says."
                + Alive("voss_mira", "Mira has already checked the figure twice. She lets you say it anyway."),
            "the_new_man" => "They read the roll of the Senate, and near the end, after houses that were old before your trade had a name, the clerk says Crane. It takes the clerk two tries. You signed for a bank once, at a high desk, on a stool with a short leg."
                + Alive("crane_livia", "“You stood up too early,” says Livia, who was watching from the gallery. “It was perfect.”"),
            "the_middle_watch" => "It is four in the morning, and there is no need for you to be up. You have officers for that. You stand on the bridge of your own ship and listen to it, as you used to, and somewhere behind you the junior has seen a needle move by a hair, and is wondering whether to wake you. “Go on,” you say, without turning round. “What have you got?”",
            "the_risen_officer" => "There is a flag over a world of your own tonight, and nobody gave it to you. You signed on at fifteen with one bag. The bag is still in the bottom of the locker, because you never quite believed that you would not need it."
                + " The lower decks have sent up a present: a hatch bolt from Drydock Nine, polished, on a bit of good wood.",
            "the_circling_heir" => "Your father's chair in the hall at Highmarch was too deep for you at fourteen, and somebody found you a cushion for your back. It is still there. You have your kin at your table, an heir named and an office of your own, and tonight you have the cushion taken away."
                + Alive("serval_aunt_vera", "Vera watches it go. “I had that made,” she says."),
            "the_imperial_court" => "The usher calls the next name, and it is yours, and the room turns round. For six years you stood at the back with your papers against your chest and learned the order of these mornings. Your father came here once in his life, in a borrowed coat."
                + Alive("elara_thorne", "Elara has kept the coat."),
            "the_academy" or "academy_crucible" => "A first command, and a rank to go with it. The old steward at Tessaly has had your father's sea chest brought up from the cellar, and has oiled the lock. Aulus Vega's name is on the lid in white paint. There is room under it for another.",
            "the_institute" => "The clerk who wrote your name on the rolls, when you still had a mourning band on your sleeve, comes across the court to shake your hand. “I put you down as one who would go home,” the clerk says, and blots nothing this time.",
            _ => "",
        };
    }

    /// <summary>How the seat was found when it fell: another line for each seat, so two wars do not end in the same kitchen.</summary>
    private static string LeftBy(World w, Holding seat, Character? head)
    {
        int n = (Math.Max(0, w.Counter("seizures")) + (head?.Id ?? "").Sum(ch => ch) + seat.Id.Sum(ch => ch)) % (head == null ? 4 : 11);   // and another to begin with in another place
        if (head == null) return n switch { 0 => "The lamps were still lit.", 1 => "Dinner was on the table, for forty.", 2 => "Every clock in it had been stopped.", _ => "Somebody had swept it first." };
        return n switch
        {
            0 => $"{head.Name} left by the kitchens, and left the lamps lit.", 1 => $"{head.Name} took the portraits, and left the nails in the wall.",
            2 => $"{head.Name} had the floors swept before the shuttle came, and nobody has said why.",
            4 => $"{head.Name} was gone by morning. The gardener had been told to go on watering, and had.", 5 => $"{head.Name} went on foot, with one bag, and shook hands with everybody at the gate.",
            6 => $"There was a fire laid in every grate, and nobody to light them. {head.Name} had thought that your people might be cold.", 7 => $"{head.Name} had taken the doors off, for some reason, and stacked them in the yard, and numbered them.",
            8 => $"The clocks were all right, to the minute. {head.Name} had stayed to wind them.", 9 => $"{head.Name} had left a note about the boiler, which is difficult, and which nobody else understands.", 10 => $"The bells were gone from the tower. {head.Name} had them put down the well, and says so, and does not say which well.", _ => $"{head.Name} left the keys on the hall table, each with its label, in a very neat hand.",
        };
    }
    /// <summary>A world won, in written words: what it had been to the house where the house had lost it, whose it was, and how it fell.</summary>
    public static string WorldWonWhy(World w, Character head, House house, Holding world, WarChange c, House? foe, Character? foeHead)
    {
        string foeName = foe?.Name ?? "its old masters", foeFirst = foeHead != null ? Events.TextRenderer.First(foeHead.Name) : "";
        // the wound the start opens on: the forge world Drusus Harrow took for a debt (content/scenarios/the_fallen_house.json)
        if (w.Start == "the_fallen_house" && world.Id == "harrow_forge" && house.Id == "voss")
            return "Anvil's Rest is ours again. The forge doors still open to the left, as they always did, and there is a mark on the wall at the height of a child, with your name against it in your father's writing. " +
                (c.FromId == "harrow" ? "House Harrow had it painted over. The paint was cheap, and it has not lasted." : "Nobody had thought to paint it out.");
        string whose = world.FormerOwnerId.Length > 0 && WonBefore(w, house, world) ? $"{c.Name} was yours, and it was taken, and now it is yours again."
            : c.Seat ? $"{c.Name} was the seat of {foeName}. {LeftBy(w, world, foeHead)}"
            : c.How == "ceded" ? $"It is done with a pen, in the end. {(foeHead != null ? foeHead.Name : foeName)} signs for {c.Name}, and blots it, and signs again."
            : $"{c.Name} has opened its gates.";
        string last = c.Last ? $" It was the last world {foeName} held." : "";
        string says = foeHead is { Alive: true } && !c.Seat ? $" “I should like it kept as it was,” {foeFirst} writes. “I know that you will not.”" : "";
        return whose + last + says;
    }
    /// <summary>Whether the house held the world before, and lost it in a war of this saga.</summary>
    private static bool WonBefore(World w, House house, Holding world) =>
        w.Wars.Concat(w.PastWars).SelectMany(x => x.Years).Any(y => y.Turn < w.Turn && y.Changed.Any(c => c.HoldingId == world.Id && c.FromId == house.Id));

    /// <summary>A wedding of the house in written words (B-09): a love match as one, a match of houses as what it binds; and one thread
    /// the game made between them, said aloud (B-18).</summary>
    public static string WeddingWhy(World w, Marriage m, Character ours, Character theirs, bool you, House house)
    {
        var th = w.House(theirs.HouseId); bool love = m.Kind == CourtshipSystem.Love;
        string who = you ? "you" : ours.Name, whom = theirs.Name;
        string said = love ? (you ? $"Nobody arranged it: you chose {whom}, and {Pronoun.He(theirs)} chose you." : $"Nobody arranged it: {ours.Name} chose {whom}, and was chosen back.")
            : th != null && th.Id != house.Id ? $"The match binds {house.Name} to {th.Name}{(m.Dowry > 0 ? ", and the dowry says how much each house wanted it" : "")}."
            : $"{Cap(who)} and {whom} are married within the house.";
        if (CourtedWhy(w, m, ours, theirs, you) is { Length: > 0 } courted) said += " " + courted;
        if (OnTheDay(w, m, ours, theirs, you) is { Length: > 0 } day) said += " " + day;   // and the one married, remembering the suit (round 3)
        string thread = Thread(w, ours, theirs, theirs.Id); if (thread.Length == 0) thread = Thread(w, theirs, ours, ours.Id);
        return thread.Length > 0 ? said + " " + thread : said;
    }

    /// <summary>The courtship the wedding ended, remembered on its card (round 3): who asked and when, or that the two were promised as
    /// children. "" where the wedding ended no suit the game kept.</summary>
    public static string CourtedWhy(World w, Marriage m, Character ours, Character theirs, bool you)
    {
        if (!w.Facts.TryGetValue(CourtshipSystem.CourtedFact + m.A + ":" + m.B, out var kept) || kept.Split('|') is not [var sinceText, var suitorId, var promised, .. var rest] || !int.TryParse(sinceText, out int since)) return "";
        if (promised == "1") return you ? $"You and {theirs.Name} were promised to each other as children." : $"{ours.Name} and {theirs.Name} were promised to each other as children.";
        int years = Math.Max(0, m.Since - since);
        // a match the head arranged: the head sought it, and the one who weds did not ask (dynast I10)
        if (rest is [_, _, "1"] && ours.Id != w.ProtagonistId)
            return years == 0 ? $"You sought the match for {ours.Name} this same year."
                : years == 1 ? $"You first sought the match for {ours.Name} the year before."
                : $"You first sought the match for {ours.Name} in year {since}, {Counted.Word(years)} years before.";
        bool weAsked = suitorId == ours.Id; var asker = weAsked ? ours : theirs; var asked = weAsked ? theirs : ours;
        string who = asker.Id == w.ProtagonistId ? "You" : asker.Name, whom = asked.Id == w.ProtagonistId ? "you" : asked.Name;
        return years == 0 ? $"{who} first asked for {whom} the same year, and did not have to ask twice."
            : years == 1 ? $"{who} first asked for {whom} the year before."
            : $"{who} first asked for {whom} in year {since}, {Counted.Word(years)} years before, and kept asking.";
    }
    /// <summary>The wedding day remembering what the suit did (<see cref="SuitScenes.OnTheDay"/>), from the suit the wedding's fact kept.</summary>
    public static string OnTheDay(World w, Marriage m, Character ours, Character theirs, bool you)
    {
        if (!w.Facts.TryGetValue(CourtshipSystem.CourtedFact + m.A + ":" + m.B, out var kept) || kept.Split('|') is not [var sinceText, _, "0", var acts, var rival, ..] || !int.TryParse(sinceText, out int since)) return "";
        return SuitScenes.OnTheDay(w, SuitScenes.Unkeep(acts), Math.Max(0, m.Since - since), ours, theirs, you, rival);
    }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Why a war ended as it did, in a sentence: who made the peace and on whose terms (the persona playtest, B-09).</summary>
    public static string PeaceWhy(World w, War war, House house, House foe, Character? foeHead, string kind)
    {
        int ours = war.Score(house.Id), theirs = war.Score(foe.Id), years = Math.Max(1, war.EndedYear - war.SinceYear);
        string span = years == 1 ? "a year" : Counted.Years(years);
        // the march on the capital in its own words, by how it ended and where the house stood (round 2, H-16)
        if (war.Civil)
        {
            bool crowned = war.Ending.Contains("took the capital", StringComparison.Ordinal);
            bool throne = ThroneSystem.Emperor(w)?.Id == house.Id;
            return crowned
                ? (throne ? "The capital's orbit is yours. The Republic is ended." : kind == YearMoments.WarWon ? "The general took the capital, and your house stood with the general. The Republic is ended." : "The general took the capital. Your house stood for the Senate, and the Senate sits under a throne now.")
                : kind == YearMoments.WarWon ? "The march on the capital was broken, and your house stood with the Senate. The Republic stands." : "The march on the capital was broken. The Republic stands.";
        }
        // the terms were set only where a peace was made on terms (round 2, H-16: "the terms were yours to set, though no terms box was shown")
        bool ours_ = war.Terms.Length > 0 && war.TermsBy == house.Id, theirs_ = war.Terms.Length > 0 && war.TermsBy == foe.Id;
        return kind switch
        {
            YearMoments.WarWon => ours_ ? $"{foe.Name} asked for terms after {span} of it, the score {ours} to {theirs}, and the terms were yours to set." : $"The war ended after {span}, the score {ours} to {theirs}{(war.Ending.Length > 0 && war.Ending != "peace was made" ? ": " + war.Ending : ", with no terms asked")}.",
            YearMoments.WarLost => theirs_ ? $"After {span}, {ours} to {theirs}, the terms were {foe.Name}'s to set, and your house took them." : $"After {span}, {ours} to {theirs}, the war ended{(war.Ending.Length > 0 && war.Ending != "peace was made" ? ": " + war.Ending : " with no terms asked")}.",
            _ => ours == 0 && theirs == 0 ? $"{span[..1].ToUpperInvariant()}{span[1..]} of war, and neither house would send its fleet to settle it." : $"After {span}, {ours} to {theirs}, neither house could make the other ask for terms.",
        };
    }

    /// <summary>The biggest reason someone thinks ill of the head, as a sentence about the two of them ("Marcella Severin has not forgotten
    /// the whip you showed the door in year 7."); "" when nothing much is held against the head.</summary>
    /// <summary>A start's words for an opening regard (B-17), said of someone by name: "He commanded..." becomes "Tiberius Calderon
    /// commanded...", "His house..." becomes "Drusus Harrow's house..."; words that begin otherwise follow "{name} has not forgotten:".</summary>
    public static string Named(string why, string name)
    {
        foreach (var (word, by) in new[] { ("He ", name + " "), ("She ", name + " "), ("His ", name + "'s "), ("Her ", name + "'s ") })
            if (why.StartsWith(word, StringComparison.Ordinal)) return by + why[word.Length..];
        return $"{name} has not forgotten: {Lower(why)}";
    }

    /// <summary>What was said of someone living, said of them dead: "wants" is "wanted", "has not forgotten" is "never forgot" (round 4, the
    /// family player, W34: "Rowena Thalen wants Highmarch for her house", on the card of her own death).</summary>
    public static string Past(string said)
    {
        foreach (var (now, was) in PastWords) said = System.Text.RegularExpressions.Regex.Replace(said, $@"\b{now}\b", was);
        return said;
    }
    private static readonly (string now, string was)[] PastWords =
    {
        ("has not forgotten", "never forgot"), ("has never once said", "never once said"), ("has slighted", "slighted"), ("has kept", "kept"),
        ("has for years", "had for years"), ("is at war", "was at war"), ("is owed", "was owed"),
        ("thinks", "thought"), ("wants", "wanted"), ("resents", "resented"), ("counts", "counted"), ("owes", "owed"), ("sits", "sat"), ("holds", "held"),
        ("knows", "knew"), ("likes", "liked"), ("means", "meant"), ("looks", "looked"), ("respects", "respected"), ("blames", "blamed"), ("hates", "hated"),
        ("fears", "feared"), ("trusts", "trusted"), ("has", "had"), ("is", "was"),
    };

    public static string Grudge(World w, Character from, Character head)
    {
        // what they hold against the head, never the slights they dealt the head themselves (the persona loop, round 3: "the game then
        // calls them *my* slights against *him* and gives his own insult as his reason for war")
        var notes = RegardBook.Notes(w, from.Id, head.Id).Where(n => n.Amount < 0 && !(n.Cause == RegardBook.Slight && n.Detail == from.Id)).OrderBy(n => n.Amount).ThenBy(n => n.Turn).ToList();
        var worst = notes.FirstOrDefault();
        if ((worst == null || worst.Amount > -5) && Reasons.OwnSlights(w, from, head) is { Amount: <= -5, Times: > 0 } own)
            // said as the Slight arm below says it (R3TruthWordsTests); the reason clause of Reasons.IllOfYou keeps "has never once said why"
            return own.Times == 1 ? $"{from.Name} slighted you in year {own.Turn}, and thinks the less of you for it."
                : $"{from.Name} has slighted you {(own.Times == 2 ? "twice" : Counted.Word(own.Times) + " times")}, the last in year {own.Turn}, and thinks the less of you for each.";
        if (worst == null || worst.Amount > -5) return "";
        if (RefusedSays(w, worst, from, head) is { Length: > 0 } refused) return refused;   // the whip shown the door, said as such (B-09, B-18)
        string he = Pronoun.He(from), his = Pronoun.His(from), him = Pronoun.Him(from), when = worst.Turn > 0 ? $" in year {worst.Turn}" : "";
        string times = worst.Times > 1 ? $"{Counted.Word(worst.Times)} times, the last{when}" : when.Trim();
        string n = from.Name;
        return worst.Cause switch
        {
            RegardBook.Whip => $"{n} has not forgotten being whipped against {his} own vote{when}.",
            RegardBook.Vote => $"{n} has not forgotten how you voted in the chamber, {times}.",
            // whose slights they were: a note of slights is kept under the one who dealt them (NeedleRivalCommand), and the one who slights
            // thinks the less of the one slighted, so the worst note of slights may be his own (persona playtest, round 3: "counts your
            // slights against him: nine times", when every one was his against you, one a year)
            RegardBook.Slight when worst.Detail == from.Id => worst.Times > 1 ? $"{n} has slighted you {times}, and thinks the less of you for each." : $"{n} slighted you{when}, and thinks the less of you for it.",
            RegardBook.Slight => worst.Times > 1 ? $"{n} counts your slights against {him}: {times}." : $"{n} has not forgotten your slight{when}.",
            RegardBook.Suit => $"{n} has not forgotten the suit between your houses{when}.",
            RegardBook.Charge => $"{n} has not forgotten the charge brought against {his} house{when}.",
            RegardBook.Censure => $"{n} has not forgotten the motion you moved against {his} house{when}.",
            RegardBook.Purse => $"{n} has not forgotten the purse that went back{when}.",
            RegardBook.Gift => $"{n} has not forgotten the gift that went back{when}.",
            RegardBook.Threat => worst.Detail == DealingsSystem.DefiedDetail ? $"{n} warned you off voting against {his} motion, and has not forgotten that you did{when}."
                : worst.Detail == DealingsSystem.ClientDetail ? $"{n} has not forgotten how you threatened {his} client{when}." : $"{n} has not forgotten your threats{when}.",
            RegardBook.Courtship => $"{n} has not forgotten the courtship{when}.",
            RegardBook.Marriage => $"{n} has not forgotten the marriage{when}, and what it cost {him}.",
            RegardBook.Election => $"{n} has not forgotten the election{when}.",
            RegardBook.Pledge or RegardBook.Word or RegardBook.Favour => $"{n} has not forgotten a word of yours that was not kept{when}.",
            // a war still fought is not "the last war" (the persona playtest, round 3)
            RegardBook.War => w.AtWar(from.HouseId, head.HouseId) ? $"{n} is at war with your house, and holds you to account for it." : $"{n} has not forgotten the last war between your houses.",
            RegardBook.Feud => "There is blood between your houses.",
            RegardBook.Risen => $"{n} resents your house's rise above {his} own, and has for years.",
            // handed down with your house, the quarrel was with the head before you; with theirs, it was their old head's with you (the Old
            // Lion playthrough of 2026-12-17: "Bastien Castellan took up Aurel Castellan's quarrel with you", of his own quarrel with Aurel)
            RegardBook.Inherited => w.Char(worst.Detail) is { } old ? (old.HouseId == head.HouseId ? $"{n}'s quarrel with {old.Name} passed to you with the house, and {he} has kept it."
                    : $"{n} took up {old.Name}'s quarrel with you, and has kept it.") : $"{n} took up an old quarrel with you, and has kept it.",
            // a trial is said as one (the Imperial Court playthrough, 2026-12-17: "never forgot how you answered a matter between you in year 6")
            RegardBook.Report => worst.Detail == "the_great_trial" ? $"{n} has not forgotten that you prosecuted {him}{when}."
                : $"{n} has not forgotten how you answered a matter between you{when}.",
            RegardBook.Start => worst.Detail.Length > 0 ? Named(Reasons.Brief(worst.Detail) + ".", n) : $"{n} has thought ill of you since before your story began.",   // in brief: the whole is the breakdown's (round 4, veteran R2)
            _ => Cap(Reasons.IllOfYou(w, from, head)) + ".",   // the reason in words, not a figure (round 2, B-08); a sentence, so a capital (round 4, the politician, R11: "you crossed Livia Harker on the bench")
        };
    }

    /// <summary>A sitting praetor among the parties to a matter in court, said aloud (B-18: "nobody remarks that Tiberius Calderon is himself
    /// a sitting praetor"); "" for none.</summary>
    public static string Praetor(World w, Character? party) =>
        party != null && LadderSystem.Seat(w, party.Id)?.OfficeId == LadderSystem.Praetor ? $"{party.Name} is {Pronoun.Himself(party)} a sitting praetor." : "";

    /// <summary>The reports in which someone offers the head something it can refuse: a whip asking for a vote, a gift sent to mend a quarrel
    /// or to ask a favour. A regard such a report leaves below nothing is the offer refused.</summary>
    private static readonly Dictionary<string, string> RefusedReports = new(StringComparer.Ordinal)
    {
        ["the_whip"] = "whip", ["an_invitation_to_the_benches"] = "whip", ["a_gift_to_mend_a_quarrel"] = "gift", ["a_gift_that_asks_a_favour"] = "gift",
    };

    /// <summary>An offer <paramref name="b"/> refused <paramref name="a"/>, said: "Marcella Severin is the whip you refused in year 9."
    /// "" when the note is not one.</summary>
    private static string RefusedSays(World w, RegardNote n, Character a, Character b)
    {
        string what = n.Cause == RegardBook.Report ? RefusedReports.GetValueOrDefault(n.Detail, "")
            : n.Detail == RegardBook.Refused ? n.Cause switch { RegardBook.Courtship => "suit", RegardBook.Purse => "gift", _ => "" } : "";
        if (n.Amount >= 0 || what.Length == 0) return "";
        string when = n.Turn > 0 ? $" in year {n.Turn}" : "", you = b.Id == w.ProtagonistId ? "you" : b.Name;
        return what switch
        {
            "whip" => $"{a.Name} is the whip {you} refused{when}.",
            "suit" => $"{a.Name} has not forgotten the match {you} turned down{when}.",
            _ => $"{a.Name} has not forgotten the gift {you} sent back{when}.",
        };
    }

    /// <summary>One shared fact between two people, as a clause for a line about them (the persona playtest, B-18: "the game made that, and
    /// no report ever says it aloud"): a rival suit for the same hand, an election won together, a verdict between their houses, an offer
    /// refused, a marriage between their houses. "" when the game knows nothing between them.</summary>
    /// <param name="courtBefore">Only verdicts given before this year are named: a moment about a matter in court does not tell its own verdict back.</param>
    public static string Thread(World w, Character a, Character b, string about = "", int courtBefore = int.MaxValue)
    {
        // a third who sued for the same hand: the bride or groom of a wedding, and the rival who lost
        if (about.Length > 0 && w.Char(about) is { } wed)
        {
            string kept = CourtshipSystem.RivalSuitPrefix + wed.Id + ":";
            var rival = w.WorldFlags.Where(f => f.StartsWith(kept, StringComparison.Ordinal)).Select(f => w.Char(f[kept.Length..])).FirstOrDefault(c => c is { Alive: true })
                ?? w.Courtships.Where(c => c.TargetId == wed.Id && c.SuitorId != a.Id && c.SuitorId != b.Id).Select(c => w.Char(c.SuitorId)).FirstOrDefault(c => c is { Alive: true });
            if (rival != null) return $"{rival.Name}{(w.House(rival.HouseId) is { } rh ? " of " + rh.Name : "")}, who sued for {Pronoun.Him(wed)} too, sends no gift.";
        }
        // elected in the same count
        var both = w.Counts.Where(c => c.Won && (c.CharacterId == a.Id || c.CharacterId == b.Id)).Select(c => c.CharacterId).Distinct().Count();
        if (both == 2) return $"{a.Name} and {b.Name} were elected in the same count.";
        // a verdict between their houses
        var j = w.Judgments.LastOrDefault(j => j.Turn < courtBefore && ((j.WinnerId == a.HouseId && j.LoserId == b.HouseId) || (j.WinnerId == b.HouseId && j.LoserId == a.HouseId)));
        // both houses named, never "their houses" with nobody before it (the persona loop, round 2, A-01)
        // each house named once, the winner first; under a verdict of this year the case before it is said as before it (round 3: "last met
        // in court in year 2, and House Vega won" was read as this year's verdict, and named House Vega twice)
        if (j != null && a.HouseId != b.HouseId && w.House(a.HouseId) is { } ha && w.House(b.HouseId) is { } hb)
        {
            var (won, lost) = j.WinnerId == hb.Id ? (hb, ha) : (ha, hb);
            // terms are said as terms, with the house that paid them, and a ruling overturned as overturned: one story of a suit wherever it
            // is told (the persona loop, round 3: terms House Harrow paid were said as "House Harrow won")
            if (LadderSystem.OnTerms(j) && (about.Length == 0 || courtBefore != int.MaxValue))
                return courtBefore != int.MaxValue ? $"Before this, in year {j.Turn}, {lost.Name} came to terms in court and paid {won.Name}." : $"When they last met in court, in year {j.Turn}, {lost.Name} came to terms and paid {won.Name}.";   // each named once
            // at a wedding it is what the two families do not say to each other over the fruit (the price trend, 2026-12-24: the wedding card
            // ended "when they last met in court, in year 2, House Marrow came to terms and paid")
            if (about.Length > 0 && courtBefore == int.MaxValue) return $"The two houses were last in a room together in year {j.Turn}, before a praetor, and {won.Name} had the better of it. Nobody at the table mentions that.";
            string over = j.Overturned > 0 ? $", until the ruling was overturned on appeal in year {j.Overturned}" : "";
            return courtBefore != int.MaxValue ? $"Before this, {won.Name} had the better of {lost.Name} in court, in year {j.Turn}{over}." : $"{won.Name} had the better of {lost.Name} when they last met in court, in year {j.Turn}{over}.";
        }
        // an offer refused: a whip shown the door, a gift sent back, a suit turned down (the persona playtest, B-18)
        var refused = RegardBook.Notes(w, a.Id, b.Id).Where(n => n.Amount < 0 && (n.Cause == RegardBook.Report && RefusedReports.ContainsKey(n.Detail)
                || n.Detail == RegardBook.Refused && n.Cause is RegardBook.Purse or RegardBook.Courtship)).OrderBy(n => n.Turn).LastOrDefault();
        if (refused != null) return RefusedSays(w, refused, a, b);
        // their houses bound by a marriage
        static string From(Character c) => c.BornHouseId.Length > 0 ? c.BornHouseId : c.HouseId;
        if (a.HouseId != b.HouseId && w.Marriages.FirstOrDefault(m => !m.Has(a.Id) && !m.Has(b.Id) && w.Char(m.A) is { Alive: true } x && w.Char(m.B) is { Alive: true } y
                && ((From(x) == a.HouseId && From(y) == b.HouseId) || (From(x) == b.HouseId && From(y) == a.HouseId))) is { } tie)
            return $"{w.House(a.HouseId)?.Name ?? "One house"} and {w.House(b.HouseId)?.Name ?? "the other"} are bound by the marriage of {w.Char(tie.A)!.Name} and {w.Char(tie.B)!.Name}.";
        return "";
    }

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
