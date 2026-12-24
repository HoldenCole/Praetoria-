using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a slight or a visit was, in a sentence (docs/LIFE.md, "Why they think it"; the persona playtest, round 1, I-04: "'Slights 5
/// times': I do not know what any of the five slights were"). Every slight, the player's or anyone's, is one deed drawn from a pool of
/// the small cruelties of the capital, and every visit is said as what it was; the sentence is kept under the note it moved (with its
/// year) on both sides, and a slight that touches the player's house is written into the chronicle, quietly. The person is "you" where
/// it is the player. Drawn by a hash of the two people, the year and how many deeds have been told, never by chance: a reloaded game says
/// the same; what the player's house has read is remembered, so it reads a deed again only after many years, and in other words.
/// Visits made again soon are worth less (<see cref="VisitWorth"/>).
/// </summary>
public static class RegardDeeds
{
    /// <summary>One small cruelty of the capital: the deed, a sentence in the past tense ending in a full stop, and two sayings that went
    /// with it, the first for its first telling to a house and the second for the next (round 4, dynast R3: "13 slights in 7 years, at
    /// least 4 of them reused word for word between different people"). {By}/{by} the one who did it, {to} the one it was done to, {by's}/
    /// {to's} their possessives, and {he}/{him}/{his} the one who did it.</summary>
    /// <summary>One small cruelty of the capital. <paramref name="When"/>, where it is set, is what must have happened for it to be said
    /// (<see cref="Happened"/>): a wound, a war lost or a battle won, a wedding, a birth, a death in the family, or a war between the two houses.</summary>
    public sealed record SlightLine(string Deed, string Said, string Again, string When = "");

    /// <summary>The small cruelties a slight is made of (the persona loop, round 3: "Lucan Corwin hated me for nineteen years ... and in all
    /// that time he did not say one line"; round 4: the pool was twenty-four, and a house read two or three a year). The deed itself is the
    /// first sentence, up to the speech (<see cref="Deed"/>), which is what a reason quotes.</summary>
    public static readonly SlightLine[] Pool =
    {
        new("{By} had {to's} name left off the list for the Landing Day dinner.", "“The table seats forty,” {he} told the steward, “and I counted.”", "“An oversight,” {he} said, when asked, “and I would make it again.”"),
        new("{By} laughed aloud at {to's} speech in the chamber.", "“Forgive me,” {he} said afterwards. “I thought it was meant to be funny.”", "“I am told it was not a comedy,” {he} said to the benches. “Nobody warned me in time.”"),
        new("{By} kept {to} waiting an hour in an anteroom, and then did not come.", "“Was that today?” {he} asked a secretary the next morning.", "“I sent word,” {he} said later. “Did nobody bring it?” Nobody had been sent."),
        new("{By} let it be known that {to's} house had bought its seats.", "“Every one of them,” {he} said at dinner. “I have seen the receipts.”", "“At a fair price, too,” {he} said. “One has to admire the thrift.”"),
        new("{By} seated {to} below the salt at a feast, before half the Senate.", "“There was nowhere else,” {he} said, beside an empty chair.", "“You are among friends down there,” {he} said, and turned to the head of the table."),
        new("{By} sent {to's} letter back unopened.", "“I know what it says,” {he} had written on the outside.", "“Returned with thanks,” {he} had written across the seal, “unread.”"),
        new("{By} called {to} a clerk's child in the hearing of the Senate's ushers.", "“One can always tell,” {he} said. “It is the cuffs.”", "“There is no shame in it,” {he} said, loud enough. “Only in hiding it.”"),
        new("{By} turned away from {to} on the Senate's steps, before witnesses.", "“I thought I saw somebody,” {he} said to {his} secretary. “I was wrong.”", "“The sun was in my eyes,” {he} said afterwards, though the steps face north."),
        new("{By} toasted everyone at the table but {to}.", "“To the houses that matter,” {he} said, and sat down.", "“And to absent friends,” {he} added, without looking down the table."),
        new("{By} spread a tale of {to's} debts all over the capital, true or not.", "“Lend them nothing,” {he} told a banker of the Concourse, “and tell your friends.”", "“I only repeat what the bankers say,” {he} said, “and the bankers say a great deal.”"),
        new("{By} repeated a cruel joke about {to's} family at the baths.", "“It is not mine,” {he} said. “I only tell it better.”", "“Everyone was laughing already,” {he} said. “I only joined in.”"),
        new("{By} cut {to} dead at the games.", "“I don't believe we have met,” {he} said to the box at large.", "“Have we been introduced?” {he} asked, and moved along the row."),
        new("{By} asked after {to's} health in the Senate's hall, loudly, as one asks after an invalid.", "“You look tired,” {he} said. “Is the house too much for you?”", "“Sit, sit,” {he} said. “You should not be on your feet.”"),
        new("{By} corrected {to's} figures in front of a committee.", "“Only a slip,” {he} said, “but you do make so many.”", "“Carry the one,” {he} said gently. “There. Was that so hard?”"),
        new("{By} came to {to's} birthday dinner in mourning grey.", "“I was told it was a funeral,” {he} said to the steward. “It felt like one.”", "“Black seemed too much,” {he} said, “and white too little.”"),
        new("{By} gave {to's} seat in the box at the regatta to a junior clerk.", "“The clerk asked first,” {he} said.", "“The clerk wanted it more,” {he} said, “and came on time.”"),
        new("{By} told the Senate's ushers to show {to} up to the visitors' gallery.", "“An honest mistake,” {he} said, and smiled at it.", "“The view is better from up there,” {he} said, “for a visitor.”"),
        new("{By} had a hired chair sent to carry {to} home from a dinner.", "“You looked as if you might fall,” {he} said at the door, for the street to hear.", "“One cannot be too careful,” {he} told the other guests, “after the third glass.”"),
        new("{By} talked over {to} in the chamber, as one talks over a child.", "“Do sit down,” {he} said. “We will call you when we need you.”", "“Yes, yes,” {he} said, without turning round. “We heard you the first time.”"),
        new("{By} sent {to} a book of manners, bound in good leather.", "“Chapter four,” {he} had written inside. “You will know why.”", "“For the house,” {he} had written on the card. “It seems to have none.”"),
        new("{By} left a dinner the moment {to} arrived at it.", "“I find I have another engagement,” {he} said, still holding a full glass.", "“The air has changed,” {he} said to the host, and called for {his} coat."),
        new("{By} told the Senate's clerks that {to} could not read a ledger.", "“Somebody does the sums for that house,” {he} said. “I wonder who.”", "“Ask to see the sums,” {he} told them, “and then ask who wrote them.”"),
        new("{By} named a racing yacht after {to}, and saw to it that it lost.", "“It runs true to its name,” {he} said at the finish.", "“Slow in the turns and heavy astern,” {he} said. “A good likeness.”"),
        new("{By} had {to's} portrait in the Senate's gallery moved to a corridor by the kitchens.", "“The light is better there,” {he} said.", "“It wanted somewhere warmer,” {he} said. “It has such a cold face.”"),
        new("{By} sent {to} an invitation to a dinner that had been held the night before.", "“The courier was slow,” {he} said. “You were missed, I am sure.”", "“I did wonder where you were,” {he} said. “The soup was excellent.”"),
        new("{By} read a letter of {to's} aloud at dinner, the spelling and all.", "“Every word as it was written,” {he} said. “I would not change a thing.”", "“I have kept the original,” {he} told the table, “for the archives.”"),
        new("{By} paid {to's} bill at a club on the Concourse, as one pays for a poor relation.", "“Put it on my account,” {he} told the steward, “and say nothing. We all have lean years.”", "“No, no, I insist,” {he} said, to the whole room."),
        new("{By} sent {to} a gift of old silver with another house's crest still on it.", "“It is the thought that counts,” {he} had written on the card.", "“Somebody else's crest,” {he} had written. “It will make a change from yours.”"),
        new("{By} left {his} empty launch all afternoon in the berth {to} had booked at the landing field.", "“First come, first served,” {he} said. “I came first.”", "“Was that yours?” {he} asked. “I took it for a hired one.”"),
        new("{By} hired away {to's} cook in the week of a great dinner.", "“I only asked,” {he} said. “It is not my fault the answer was yes.”", "“Your guests will hardly notice,” {he} said. “They came for the company, surely.”"),
        new("{By} sent the wine back at {to's} own table.", "“Corked,” {he} told the steward, though it was not. “Or is it meant to taste like that?”", "“Is it all like this here?” {he} asked the steward, and drank water."),
        new("{By} fell asleep, or seemed to, while {to} gave the toast at a wedding.", "“Was I asleep?” {he} said, when the room laughed. “I must have been.”", "“A fine toast,” {he} said on waking. “Was it a long one?”"),
        new("{By} wore black to the launching of {to's} new flagship.", "“Ships are lost,” {he} said. “It is as well to be ready.”", "“I give it a year,” {he} said, before the bottle had broken on the bow."),
        new("{By} told a table of officers that {to} had never seen a shot fired, true or not.", "“From a desk, perhaps,” {he} said. “A very brave desk.”", "“I am sure there was a war on somewhere,” {he} said. “There usually is.”"),
        new("{By} said {to's} family name wrong all evening, and let the table copy {him}.", "“Is it not said that way?” {he} asked. “It is so hard to keep up with the new names.”", "“I shall get it right one day,” {he} said, “when it has been about long enough.”", Upstart),
        new("{By} handed {to} an empty glass at a reception, as one hands it to a steward.", "“I do beg your pardon,” {he} said. “Easily done, in this light.”", "“Well, since you are standing there,” {he} said, and did not take it back."),
        new("{By} sat with {his} back to {to} through a whole concert on the Concourse.", "“The music was in front of me,” {he} said. “Where else would I look?”", "“Were you there?” {he} asked the next day. “I had no idea.”"),
        new("{By} sent word of being out when {to} called, though {his} launch stood at the door.", "“I was resting,” {he} said afterwards. “From callers.”", "“The steward has orders,” {he} said, “and I am told they were followed.”"),
        new("{By} lent {to} a cloak in the rain at the games, and sent a bill for it the next morning.", "“A loan is a loan,” {he} said. “I thought your house of all houses would know.”", "“Two credits,” the bill read, “and the courier's fee.”"),
        new("{By} praised {to's} house to its guests, room by room, in the voice one keeps for a nursery.", "“So bright,” {he} said. “So new.”", "“And all bought at once,” {he} said. “How restful, not to have to inherit anything.”", Upstart),
        new("{By} put it about the Concourse that {to's} house was looking for a buyer for its worlds.", "“I would sell, if they were mine,” {he} said, “before the price goes.”", "“No smoke without fire,” {he} told a banker, “and I can smell smoke.”"),
        new("{By} took {to} for somebody's secretary at the Senate's door, and asked to be announced.", "“And be quick about it,” {he} said, “there's a good clerk.”", "“An easy mistake,” {he} said. “You have the look of one.”"),
        new("{By} told the brokers of the Exchange to ask {to's} house for the money before the goods.", "“It saves embarrassment,” {he} said. “Theirs, I mean.”", "“Cash first, with some houses,” {he} said. “Everyone knows which.”"),
        new("{By} admired {to's} coat at a reception, and asked where a copy could be had.", "“For my steward,” {he} explained. “It would suit a steward.”", "“Last year's, surely?” {he} asked. “It wears well, I will say that.”"),
        new("{By} gave the box beside {to's} own at the theatre to {his} household servants, and let them talk through the second act.", "“They so rarely get out,” {he} said. “I thought they would enjoy the company.”", "“They wanted to see how the other half lives,” {he} said."),
        new("{By} raised a glass at dinner to the memory of {to's} house, as if it had already fallen.", "“To the fallen,” {he} said. “Ah, not yet? My mistake.”", "“One likes to be ahead of the news,” {he} said, and drank."),
        new("{By} hung a map in {his} hall with {to's} worlds painted in {his} own house's colours.", "“Wishful thinking,” {he} told the guests. “Or planning. One forgets which.”", "“The map-maker has a sense of humour,” {he} said. “I pay for it.”"),
        new("{By} laid a wager on the Concourse that {to's} house would be gone in ten years, and had the book posted on a door.", "“I like a long wager,” {he} said. “It gives me something to look forward to.”", "“The odds were too good to pass,” {he} said. “Ask anyone.”"),
        new("{By} sat down in the chair kept for {to} at a dinner of the Senate's, and stayed in it.", "“It was empty,” {he} said, “and so, I assumed, was the claim.”", "“Is it yours?” {he} asked, not rising. “It does not have your name on it.”"),
        new("{By} paid for a pamphlet about {to's} house, and had it sold on the Concourse for a copper.", "“It is all on the public record,” {he} said. “I only made it cheaper.”", "“The second printing sold better,” {he} said. “People like a sequel.”"),
        new("{By} stayed in {his} seat when {to} came into the Senate's library, while the rest of the room stood.", "“My knees,” {he} said afterwards. “They have opinions.”", "“I stand for the Senate,” {he} said, “not for every caller.”"),
        new("{By} paid the musicians at a ball to stop playing when {to} took the floor.", "“They were tired,” {he} said. “So, by the look of it, was the floor.”", "“I was only sparing the room,” {he} said. “You may thank me later.”"),
        new("{By} asked across a dinner which of the seven ships {to's} family had come in on, knowing the answer.", "“None of them? Ah,” {he} said. “Later, then. Much later.”", "“I only ask,” {he} said, “because everyone else knows theirs.”", Upstart),
        new("{By} outbid {to} for a berth at the yards, and left it empty all season.", "“I may need it,” {he} said. “One never knows.”", "“An empty berth is a fine thing,” {he} said, “especially somebody else's.”"),
        new("{By} stopped talking when {to} joined the circle in the Senate's hall, and began again about the weather.", "“Where were we?” {he} said. “Ah, yes. The rain.”", "“Nothing that would interest you,” {he} said, and turned back to the others."),
        new("{By} gave a ball on the night of {to's} own, and took every guest worth having.", "“Was there a clash?” {he} asked. “Nobody mentioned yours.”", "“I did send you a card,” {he} said. “You must have been busy.”"),
        new("{By} had {his} portrait painted with {to} in the background, holding {his} coat.", "“The painter took liberties,” {he} said. “I paid for them.”", "“It is a very good likeness,” {he} said, “of both of us.”"),
        new("{By} praised the paintwork of {to's} fleet at a review, and nothing else.", "“Beautifully kept,” {he} said. “One can tell it has never been used.”", "“Such clean hulls,” {he} said. “Not a scratch on them. Not one.”"),
        new("{By} sat through {to's} toast at the Landing Day dinner with {his} glass turned down.", "“Empty,” {he} said afterwards, “like the toast.”", "“I drink to things,” {he} said, “not to everything.”"),
        new("{By} had {to's} letter answered by the most junior clerk in {his} house, in the clerk's own hand.", "“I keep my own hand for my equals,” {he} said.", "“The clerk writes a fair hand,” {he} said, “fairer than the letter deserved.”"),
        new("{By} gave out on the Concourse that {to} had wept in the Senate's cloakroom, true or not.", "“Only a little,” {he} said. “It was quite touching.”", "“Everyone has a bad day,” {he} said. “Some have a bad year.”"),
        new("{By} clapped, once and slowly, when the Senate named {to} to a committee.", "“Well done,” {he} said. “Who would have thought it?”", "“Somebody had to be,” {he} said. “It was your turn, I suppose.”"),
        new("{By} would not be seated beside {to} at the high table, and asked aloud for another place.", "“I am sure you understand,” {he} told the steward. “Everyone else does.”", "“Anywhere,” {he} said. “Anywhere at all, but there.”"),
        new("{By} asked how {to's} little worlds were getting on, as one asks after a kitchen garden.", "“And the harvest?” {he} asked. “Enough for the table, I hope.”", "“Charming,” {he} said. “I had a place like that once. I sold it.”"),
        // the slights that know what has happened (docs/ALIVE_PLAN.md, item 1: "Slights know what has happened (a war fought, a wound, a victory)")
        new("{By} sent {to} a walking stick, silver-topped, with {his} compliments.", "“It will see you up the Senate's steps,” {he} had written on the card, “in time.”", "“Lean on it,” {he} said, when asked. “Everyone has to lean on something.”", Wounded),
        new("{By} asked {to} across a dinner whether the wound still hurt in wet weather, and whether it had been taken running.", "“Only asking,” {he} said. “One hears such things.”", "“The front of a wound tells one story,” {he} said, “and the back another.”", Wounded),
        new("{By} had a cushioned chair set apart for {to} at a reception, as one sets it for an invalid.", "“Rest,” {he} said, loudly. “You have done enough, I am sure.”", "“Do not get up,” {he} said, as the room rose. “Not on our account.”", Wounded),
        new("{By} toasted {to's} fleet at a dinner as the fastest in the Reach, at going home.", "“I have never seen ships turn so smartly,” {he} said. “And all of them the same way.”", "“Speed is a virtue,” {he} said. “In the right direction.”", Lost),
        new("{By} had the battles {to's} house lost that year painted on a fan, and carried it at the games.", "“It is so warm,” {he} said. “One needs a breeze.”", "“There was room on the back,” {he} said, “for the next ones.”", Lost),
        new("{By} offered in the Senate to lend {to's} house a captain or two, since its own seemed to be running short.", "“Mine have been to war before,” {he} said. “They could show yours the way.”", "“Only on loan,” {he} said. “I should want them back in one piece, which is more than yours manage.”", Lost),
        new("{By} told the Senate that {to's} victory was the enemy's mistake, and nobody else's doing.", "“Even a stopped clock,” {he} said, and let the chamber finish it.", "“The enemy lost it,” {he} said. “Somebody had to be standing there when they did.”", Won),
        new("{By} sent {to} congratulations on the victory, addressed to the captain who won it.", "“Credit where it is due,” {he} said.", "“I write to whoever won it,” {he} said. “I was told it was not you.”", Won),
        new("{By} asked in the Senate's hall what the victory had cost {to's} house, and said the figure aloud, a little higher.", "“A bargain,” {he} said, “at twice the price.”", "“Win another like it,” {he} said, “and you will need a loan.”", Won),
        new("{By} came to {to's} wedding in white, and stood near the front.", "“I was told to dress for the occasion,” {he} said.", "“It suits me better,” {he} said. “Anyone can see that.”", Feasted),
        new("{By} sent {to} a wedding gift of a single cup, with a card wishing the match a long season.", "“One cup is plenty,” {he} said. “You will not be sharing it long.”", "“A season is a long time,” {he} said, at the door of the feast, “for some.”", Wed),
        new("{By} toasted {to's} marriage at the feast as the best bargain the house had ever struck.", "“And they paid so little for it,” {he} said, and sat down.", "“A good match,” {he} said. “For one side of it.”", Feasted),
        new("{By} sent {to's} newborn a rattle, plainly used.", "“It was my steward's,” {he} had written. “It will feel at home.”", "“Hand-me-downs,” {he} said. “I am told the house is used to them.”", Born),
        new("{By} asked aloud in the Senate's hall whom {to's} new child took after, and looked round the room for the answer.", "“One can never tell, so young,” {he} said. “Let us hope for the best.”", "“A fine child,” {he} said. “It will grow out of the family face.”", Born),
        new("{By} sent a wreath to {to's} door the day after the funeral, with the wrong name on the card.", "“The florists,” {he} said. “One cannot trust them with anything.”", "“The thought was right,” {he} said. “Only the name was wrong.”", Mourning),
        new("{By} gave a ball in the week of {to's} mourning, and sent the house an invitation.", "“Life goes on,” {he} said. “For most of us.”", "“I thought you might want cheering up,” {he} said. “Or not. One never knows.”", Mourning),
        new("{By} said at the funeral feast, loudly, that the dead had always been the best of {to's} house.", "“The very best,” {he} said again, and looked down the table.", "“The house will feel it,” {he} said, “for years. Look at it.”", Mourning),
        new("{By} had {to's} house colours flown upside down over {his} launch at the landing field.", "“A signal of distress,” {he} said. “I thought it fitting.”", "“A new hand on the halyard,” {he} said. “I shall not be correcting it.”", AtWar),
        new("{By} held a dinner for the captains fighting {to's} house, and sent the menu over afterwards.", "“So you know what you are missing,” {he} had written on it.", "“We drank to a short war,” {he} wrote. “Yours, especially.”", AtWar),
        new("{By} asked in the Senate whether {to's} house would like terms now, or would rather wait until it had fewer ships to bargain with.", "“I only ask out of kindness,” {he} said.", "“The offer gets worse each month,” {he} said. “Like the war.”", AtWar),
        new("{By} asked after {to's} new spouse in the Senate's hall by the wrong name, twice, with the benches listening.", "“So many new faces,” {he} said. “One cannot keep up with them all.”", "“I shall have it right by the anniversary,” {he} said. “If there is one.”", Wed),
    };

    /// <summary>Each slight as it is first told, the deed and its first saying ("{By} cut {to} dead at the games. “I don't believe we have
    /// met,” ..."): what <see cref="Fits"/> reads, and what the tests count.</summary>
    public static readonly string[] Slights = Pool.Select(s => s.Deed + " " + s.Said).ToArray();

    /// <summary>A slight is not told again to the player's house, between anybody, within this many years while the pool has another that
    /// fits (round 4, dynast R3 and politician R4: "sent your letter back unopened" for one head in year 4 and another in year 7). It used to
    /// be ten years between the same two and three against one person, and the house read the same lines with new names.</summary>
    public const int SlightRestYears = 20;
    private const string SaidKey = "slight_said:", AtKey = "slight_at:", ReadKey = "slight_read:", ReadTimesKey = "slight_reads:";

    /// <summary>The deed of a slight without the words that went with it: its first sentence, up to the speech, without its full stop
    /// ("Lucan Corwin cut you dead at the games"). A reason that quotes the deed quotes this.</summary>
    public static string Deed(string text)
    {
        int at = text.IndexOf(" \u201c", StringComparison.Ordinal); string d = at > 0 ? text[..at] : text;
        return d.TrimEnd().TrimEnd('.', ':', ';', ',');
    }

    /// <summary>What marks a deed of the pool as done to somebody's face, with others there to see it.</summary>
    private static readonly string[] InCompany = { "laughed aloud at", "below the salt", "a clerk's child", "turned away from", "toasted everyone", "dead at the games", "loudly, as one asks after", "in front of a committee", "talked over", "aloud at dinner", "own table", "fell asleep", "left a dinner the moment" };

    /// <summary>The worth of a visit, by how many were paid to the same person in the years before: the first is worth
    /// <see cref="VisitWorths"/>[0], the next less, and so on; after <see cref="VisitSpan"/> years with no visit it is worth the whole again.</summary>
    public static readonly int[] VisitWorths = { 10, 6, 3, 1 };
    public const int VisitSpan = 5;
    /// <summary>One who thinks this ill of you or worse is not won by a visit: it is worth half (deep hatred wants a deed).</summary>
    public const int DeepHatredAt = -50;
    private const string VisitsKey = "visits_n:", VisitedKey = "visits_y:", ToldKey = "slights_told";

    private static string CountKey(string byId, string toId) => VisitsKey + byId + ">" + toId;
    private static string YearKey(string byId, string toId) => VisitedKey + byId + ">" + toId;

    /// <summary>How many visits <paramref name="byId"/> has paid <paramref name="toId"/> lately: nought after <see cref="VisitSpan"/>
    /// years with none.</summary>
    public static int RecentVisits(World w, string byId, string toId) =>
        w.WorldCounters.TryGetValue(YearKey(byId, toId), out int last) && w.Turn - last < VisitSpan ? w.Counter(CountKey(byId, toId)) : 0;

    /// <summary>What a visit from <paramref name="byId"/> to <paramref name="toId"/> is worth now, both ways: less for each paid lately,
    /// and half to one who thinks <see cref="DeepHatredAt"/> or worse of the visitor.</summary>
    public static int VisitWorth(World w, string byId, string toId)
    {
        int worth = VisitWorths[Math.Min(VisitWorths.Length - 1, RecentVisits(w, byId, toId))];
        if (Opinion.Of(w, toId, byId) <= DeepHatredAt) worth = Math.Max(1, worth / 2);
        return worth;
    }

    /// <summary>Why a visit is worth what it is, in a few words, for the button that pays it: "the second in five years", "and they hate you
    /// too much for a visit to do much", or "".</summary>
    public static string VisitWhy(World w, string byId, string toId)
    {
        int n = RecentVisits(w, byId, toId); var parts = new List<string>();
        if (n > 0) parts.Add($"the {Ordinal(n + 1)} visit within {Counted.Years(VisitSpan)}, and each is worth less ({string.Join(", ", VisitWorths.Select(v => "+" + v))})");
        if (Opinion.Of(w, toId, byId) <= DeepHatredAt) parts.Add($"and at {Counted.Figure(Opinion.Of(w, toId, byId))} a visit does half as much: a hatred this deep wants a deed, not a call");
        return string.Join("; ", parts);
    }

    /// <summary>What one who slights the same person again soon thinks the worse of them for it: the first slight
    /// <see cref="NeedleCosts"/>[0], the next less, and nothing past the third, until <see cref="VisitSpan"/> years go by with none, as a visit
    /// is worth less each time (the rise probe, 2026-12-15: an aggressive head slights whoever it likes least, and liking them the less for
    /// each, slighted the same new man every year from −20 to −100 with nothing else between them; the censures that hatred moved kept the
    /// house from every consuls' count for thirty years). The one slighted thinks the worse of the slighter by the whole each time.</summary>
    public static readonly int[] NeedleCosts = { 5, 3, 1, 0 };
    private const string NeedlesKey = "needles_n:", NeedledKey = "needles_y:";

    /// <summary>How many times <paramref name="byId"/> has slighted <paramref name="toId"/> lately: nought after <see cref="VisitSpan"/>
    /// years with none.</summary>
    public static int RecentNeedles(World w, string byId, string toId) =>
        w.WorldCounters.TryGetValue(NeedledKey + byId + ">" + toId, out int last) && w.Turn - last < VisitSpan ? w.Counter(NeedlesKey + byId + ">" + toId) : 0;

    /// <summary>The years since <paramref name="byId"/> last slighted <paramref name="toId"/>: <see cref="int.MaxValue"/> if not within
    /// <see cref="VisitSpan"/> years.</summary>
    public static int YearsSinceNeedled(World w, string byId, string toId) =>
        w.WorldCounters.TryGetValue(NeedledKey + byId + ">" + toId, out int last) && w.Turn - last < VisitSpan ? w.Turn - last : int.MaxValue;

    /// <summary>The fewest years between one person's slights of the same rival when no one bids them (the Imperial Court playthrough,
    /// 2026-12-17: Livia Harker slighted the head three times in five years, each a card of its own).</summary>
    public const int NeedleGap = 3;

    /// <summary>What <paramref name="byId"/> would think the worse of <paramref name="toId"/> for slighting them now.</summary>
    public static int NeedleCost(World w, string byId, string toId) => NeedleCosts[Math.Min(NeedleCosts.Length - 1, RecentNeedles(w, byId, toId))];

    /// <summary>A slight dealt: counted, for the next one's cost.</summary>
    public static void Needled(World w, string byId, string toId)
    {
        int n = RecentNeedles(w, byId, toId); w.WorldCounters[NeedlesKey + byId + ">" + toId] = n + 1; w.WorldCounters[NeedledKey + byId + ">" + toId] = w.Turn;
    }

    /// <summary>A visit paid: counted, for the next one's worth.</summary>
    public static void Visited(World w, string byId, string toId)
    {
        int n = RecentVisits(w, byId, toId); w.WorldCounters[CountKey(byId, toId)] = n + 1; w.WorldCounters[YearKey(byId, toId)] = w.Turn;
    }

    /// <summary>The year's turn: the count of visits long past is let go.</summary>
    public static void Sweep(World w)
    {
        // and the marks of the old rule (between two people, and against one), which a save from before round 4 may hold, are let go;
        // what the house has read is kept, a mark for each of the pool at most
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(SaidKey, StringComparison.Ordinal) || k.StartsWith(AtKey, StringComparison.Ordinal)).ToList())
            w.WorldCounters.Remove(key);
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(VisitedKey, StringComparison.Ordinal)).ToList())
        {
            if (w.Turn - w.WorldCounters[key] < VisitSpan) continue;
            w.WorldCounters.Remove(key); w.WorldCounters.Remove(VisitsKey + key[VisitedKey.Length..]);
        }
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith(NeedledKey, StringComparison.Ordinal)).ToList())
        {
            if (w.Turn - w.WorldCounters[key] < VisitSpan) continue;
            w.WorldCounters.Remove(key); w.WorldCounters.Remove(NeedlesKey + key[NeedledKey.Length..]);
        }
    }

    /// <summary>The slight <paramref name="by"/> deals <paramref name="to"/> this year, in a sentence: one of <see cref="Pool"/> that
    /// could be true of the two, drawn by a hash, and for the player's house one it has not read lately.</summary>
    public static string Slight(World w, Character by, Character to) => SlightTold(w, by, to).Deed;

    /// <summary>The slight, as it is kept (with "you" for the player) and as the chronicle writes it (in the third person). Only one that
    /// could be true of the two (<see cref="Fits"/>; the persona loop, round 3: "laughed aloud at your speech" every year with no speech made,
    /// "word of your debts" with a full treasury). A slight that touches the player's house is one the house has not read in
    /// <see cref="SlightRestYears"/> years, by anybody against anybody, while the pool has one, and else the one it read longest ago; the
    /// second time a house reads a deed it comes with its other saying (round 4: "13 slights in 7 years, at least 4 reused word for word").</summary>
    public static (string Deed, string Record) SlightTold(World w, Character by, Character to, bool inCompany = false)
    {
        int told = w.Counter(ToldKey); w.WorldCounters[ToldKey] = told + 1;
        uint h = 2166136261; foreach (char ch in by.Id + ">" + to.Id + ":" + w.Turn + ":" + told) h = (h ^ ch) * 16777619;
        bool ours = Ours(w, by, to);
        var fits = Enumerable.Range(0, Pool.Length).Where(i => Fits(w, i, by, to)).ToList();
        if (fits.Count == 0) fits = Enumerable.Range(0, Pool.Length).ToList();
        if (inCompany) fits = fits.Where(i => InCompany.Any(Pool[i].Deed.Contains)).ToList() is { Count: > 0 } seen ? seen : Enumerable.Range(0, Pool.Length).Where(i => InCompany.Any(Pool[i].Deed.Contains)).ToList();
        int Rest(int i) => w.WorldCounters.TryGetValue(ReadKey + i, out int y) ? w.Turn - y : int.MaxValue;
        // one that knows what has happened comes first, while the house has not read it lately (docs/ALIVE_PLAN.md, item 1)
        var knows = fits.Where(i => Pool[i].When.Length > 0 && (!ours || Rest(i) >= SlightRestYears)).ToList();
        if (knows.Count > 0) fits = knows;
        if (ours)
        {
            // never read; else rested; else those read longest ago
            var rested = fits.Where(i => Rest(i) == int.MaxValue).ToList();
            if (rested.Count == 0) rested = fits.Where(i => Rest(i) >= SlightRestYears).ToList();
            fits = rested.Count > 0 ? rested : fits.Where(i => Rest(i) == fits.Max(Rest)).ToList();
        }
        int pick = fits[(int)(h % (uint)fits.Count)];
        string line = Line(pick, ours ? w.Counter(ReadTimesKey + pick) : 0);
        if (ours) { w.WorldCounters[ReadKey + pick] = w.Turn; w.WorldCounters[ReadTimesKey + pick] = w.Counter(ReadTimesKey + pick) + 1; }
        return (Fill(w, line, by, to), Fill(w, line, by, to, third: true));
    }

    /// <summary>A slight of the pool as it is told the <paramref name="times"/>-th time to a house (0 the first): the deed, and its first
    /// saying or its other, by turns.</summary>
    public static string Line(int slight, int times) => Pool[slight].Deed + " " + (times % 2 == 0 ? Pool[slight].Said : Pool[slight].Again);

    /// <summary>When the player's house last read a slight of the pool, or −1 for never.</summary>
    public static int LastRead(World w, int slight) => w.WorldCounters.TryGetValue(ReadKey + slight, out int y) ? y : -1;

    /// <summary>The year a person last spoke in the Senate, plus one; 0 for never (Speeches.Give).</summary>
    public static string SpokeKey(string characterId) => "spoke_last:" + characterId;
    /// <summary>Whether a slight could be true of the two (round 3): one about a speech, or about being talked over in the chamber, only of one
    /// who has spoken there in the last two years; about debts only of a house that owes; about bought seats only of a house on the record
    /// for buying votes; about a fleet or a flagship only of a house with a fleet, and about its worlds only of a house that holds one
    /// (round 4). The rest could be of anybody.</summary>
    public static bool Fits(World w, int slight, Character by, Character to)
    {
        string t = Pool[slight].Deed; var house = w.House(to.HouseId);
        if (Pool[slight].When.Length > 0 && !Happened(w, Pool[slight].When, by, to)) return false;
        if (Kin(w, by, to) && StrangersOnly.Any(x => t.Contains(x, StringComparison.Ordinal))) return false;
        if (t.Contains("speech", StringComparison.Ordinal) || t.Contains("in the chamber", StringComparison.Ordinal))
            return w.Counter(SpokeKey(to.Id)) > 0 && w.Turn + 1 - w.Counter(SpokeKey(to.Id)) <= 2;
        if (t.Contains("debts", StringComparison.Ordinal)) return house != null && (house.Debt > 0 || house.Treasury.Credits < 0 || w.HouseLoans.Any(l => l.BorrowerId == house.Id && l.Owed > 0));
        if (t.Contains("bought its seats", StringComparison.Ordinal)) return w.OfficeRecord.Any(d => d.HouseId == to.HouseId && d.What == LadderSystem.BoughtElection);
        if (t.Contains("fleet", StringComparison.Ordinal) || t.Contains("flagship", StringComparison.Ordinal)) return house != null && w.Fleets.Values.Any(f => f.OwnerId == house.Id);
        if (t.Contains("worlds", StringComparison.Ordinal)) return house != null && w.HoldingsOf(house.Id).Any(x => x.IsPlanet);
        return true;
    }

    /// <summary>What must have happened for a slight that knows it to be said: <paramref name="to"/> carries a wound; their house lost the
    /// year's battles, or a world, in the last year or two, or won them; they were wed, or had a child, in that time; one of their close family
    /// died in it; or the two houses are at war.</summary>
    public const string Wounded = "wounded", Lost = "lost", Won = "won", Wed = "wed", Born = "born", Mourning = "mourning", AtWar = "at_war";
    /// <summary>Wed, and with guests: a slight made at the wedding or its feast is not said of a house that married at one table, or
    /// signed before witnesses and went back to work (the Risen Officer playthrough: "came to your wedding in white" of a wedding that
    /// had no guests). <see cref="PlainWedding"/> is set by those two choices of the wedding day, and cleared by the feast.</summary>
    public const string Feasted = "feasted", PlainWedding = "plain_wedding";
    /// <summary>A house that is new, as the Senate counts it: a sneer at a new name is not made of an old family, however far it has fallen
    /// (the Fallen House run: "So bright. So new." of a barony that had sat in the Senate for generations).</summary>
    public const string Upstart = "upstart";
    public static bool Happened(World w, string when, Character by, Character to)
    {
        int since = w.Turn - 1;
        switch (when)
        {
            case Wounded: return to.Flags.Contains(LifeSystem.WoundedChar);
            case Wed: return w.MarriageOf(to.Id) is { } m && m.Since >= Math.Max(1, since);
            case Upstart: return w.House(to.HouseId) is { } th && (th.Origin == "new" || th.Origin.Length == 0 && Praetoria.Core.Progression.Title.RankOf(th.Title) < 2);
            case Feasted: return w.MarriageOf(to.Id) is { } f && f.Since >= Math.Max(1, since) && !to.Flags.Contains(PlainWedding);
            case Born: return w.Characters.Values.Any(c => c.Alive && c.Age <= 1 && (c.FatherId == to.Id || c.MotherId == to.Id));
            case Mourning: return w.DiedIn.Any(d => d.Value >= since && w.Char(d.Key) is { } dead && dead.Id != to.Id && CloseKin(w, to, dead));
            case AtWar: return by.HouseId.Length > 0 && to.HouseId.Length > 0 && w.AtWar(by.HouseId, to.HouseId);
            case Lost: case Won:
                foreach (var war in w.Wars.Concat(w.PastWars).Where(x => x.Involves(to.HouseId) && !x.Civil))
                {
                    bool a = war.HouseA == to.HouseId;
                    foreach (var y in war.Years.Where(y => y.Turn >= since))
                    {
                        int won = a ? y.WonA : y.WonB, lost = a ? y.WonB : y.WonA, worlds = y.Changed.Count(c => c.World && c.FromId == to.HouseId);   // battles won and lost, and worlds lost
                        if (when == Lost && (worlds > 0 || lost > won)) return true;
                        if (when == Won && won > lost && worlds == 0) return true;
                    }
                }
                return false;
            default: return true;
        }
    }

    /// <summary>Two of one blood or one house: kin by Kinship, or born of one house, or of one house now. Kin slight kin, but not by
    /// pretending not to know them or by sneering at the family they share (round 4, the family player, W14, W16 and W43: "called Vera
    /// Serval a clerk's child", of his wife's aunt; "a cruel joke about Castor Serval's family", and "I don't believe we have met", of
    /// her own cousin). One married to the other's house or blood is of it too, and so is one of a house the other was born to (dynast
    /// W16: Edric of his wife's aunt).</summary>
    public static bool Kin(World w, Character a, Character b)
    {
        static string Born(Character c) => c.BornHouseId.Length > 0 ? c.BornHouseId : c.HouseId;
        bool Of(Character x, Character y) => (x.HouseId.Length > 0 && (x.HouseId == y.HouseId || x.HouseId == Born(y))) || (Born(x).Length > 0 && Born(x) == Born(y))
            || DynastySystem.AreKin(w, x, y) || Presentation.Kinship.Of(w, x, y).Length > 0;
        return Of(a, b) || Of(b, a) || DynastySystem.Spouse(w, a) is { } sa && Of(sa, b) || DynastySystem.Spouse(w, b) is { } sb && Of(sb, a);
    }
    /// <summary>A parent, child, brother, sister or spouse: those who do not slight one another before the Reach at all.</summary>
    public static bool CloseKin(World w, Character a, Character b) => Presentation.Kinship.Of(w, a, b) is "your mother" or "your father" or "your son"
        or "your daughter" or "your brother" or "your sister" or "your wife" or "your husband";
    /// <summary>The words of the deeds that only a stranger can do: not knowing someone, or sneering at their family or their newness.</summary>
    private static readonly string[] StrangersOnly =
    {
        "a clerk's child", "{to's} family", "cut {to} dead", "for somebody's secretary", "family name wrong", "seven ships", "another house's crest",
        "in the voice one keeps for a nursery", "bought its seats",
    };

    /// <summary>A visit in a sentence: "Vera Serval paid you a visit.", or amends made where the one visited thought ill of the visitor.</summary>
    public static string Visit(World w, Character by, Character to, bool amends) =>
        Fill(w, amends ? "{By} went to {to} to make amends." : "{By} paid {to} a visit.", by, to);

    /// <summary>A sentence of the pool with the two people in it: "you" for the player, or every name in the third person for the chronicle.</summary>
    public static string Fill(World w, string template, Character by, Character to, bool third = false)
    {
        bool byYou = !third && by.Id == w.ProtagonistId, toYou = !third && to.Id == w.ProtagonistId;
        return template.Replace("{By}", byYou ? "You" : by.Name).Replace("{by's}", byYou ? "your" : by.Name + "'s").Replace("{by}", byYou ? "you" : by.Name)
            .Replace("{to's}", toYou ? "your" : to.Name + "'s").Replace("{to}", toYou ? "you" : to.Name)
            .Replace("{he}", byYou ? "you" : Pronoun.He(by)).Replace("{him}", byYou ? "you" : Pronoun.Him(by)).Replace("{his}", byYou ? "your" : Pronoun.His(by));
    }

    /// <summary>A deed as the chronicle writes it, in the third person: "you" and "your" are the player, by name ("Lucan Corwin cut Marcus
    /// Vega dead at the games"; persona playtest, round 3: the record said "cut you dead"). A deed is a sentence in the past tense with the
    /// player in it at most once as "you", so the name stands in its place with no verb to mend.</summary>
    public static string Named(World w, string deed)
    {
        if (w.Protagonist is not { } p) return deed;
        return System.Text.RegularExpressions.Regex.Replace(deed, @"\b(You|you|Your|your|Yourself|yourself)\b", m => m.Value switch
        {
            "You" or "you" => p.Name,
            "Yourself" or "yourself" => Pronoun.Himself(p),
            _ => p.Name + "'s",
        });
    }

    /// <summary>Whether a deed between the two touches the player's house, and so goes into the chronicle.</summary>
    public static bool Ours(World w, Character a, Character b) => w.Protagonist?.HouseId is { } mine && (a.HouseId == mine || b.HouseId == mine);

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", _ => $"{n}th" };
}
