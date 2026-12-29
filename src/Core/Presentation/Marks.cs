using System.Text.RegularExpressions;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>What a mark on a person means, for a tooltip. A mark is a flag something done or suffered has left; most are read by one
/// later report. Each mark a page can show has a sentence of its own (docs/QOL_PLAYTEST.md, item 25: "opaque marks on house pages");
/// the few that are only the game's bookkeeping (a report already heard, an office or a command shown elsewhere) are not shown at all.
/// A sentence is written once for anyone: {he}, {him}, {his}, {hers} and {himself} (capitalised to open a sentence) stand for the person,
/// and {plain|withS} for a verb that agrees with them. Said of a named person it is he or she (docs/PERSONA_PLAYTEST.md, A1); said of
/// nobody in particular it is "they".</summary>
public static class Marks
{
    private static readonly Dictionary<string, string> Known = new(StringComparer.Ordinal)
    {
        // the house and the line
        ["parvenu"] = $"The old houses look down on yours: the head of any house whose legitimacy is {Systems.DynastySystem.ParvenuGap} or more above yours cools toward you a point a year. It goes when your legitimacy catches up.",
        ["regent"] = "Rules the house in the name of a head who is still a child.",
        ["hidden"] = "Fostered away in secret. No report can reach {him}, and {he} {are|is} still an heir.",
        ["fostered"] = "Brought up by another family, by an agreement between the houses.",
        ["grandchild_of_the_head"] = "A grandchild of the head of the house, born lately.",
        ["passed_over"] = "A grown child of the old head, passed over when the house went to another. {He} {resent|resents} the new head for it.",
        ["passed_over_at_the_will"] = "A grown child of the dead head who was not the heir, passed over at the reading of the will.",
        ["remembered_in_the_will"] = "Left a part of the dead head's purse in the will.",
        [Systems.DisownSystem.StruckChar] = "Struck out of the line of succession by the head of the house. {He} {stand|stands} after everyone else, and {have|has} the house only if nobody else is left.",
        [Systems.DisownSystem.CastOutChar] = "Cast out of the house {he} {were|was} born to. {He} {live|lives} in another now, and {remember|remembers} it.",
        ["defected"] = "Once left {his} house for a rival one.",
        ["defiant"] = "Defies the head of the house, and will not be told.",
        ["lesser_branch"] = "Of a lesser branch of {his} house, not of the head's own line.",
        ["kept_the_house"] = "Kept the house while its head lay ill.",
        ["eloped_kin"] = "Married without the head's leave.",
        ["chose_own_road"] = "Came of age bound for a service neither parent was in: {he} chose {his} own road.",
        ["doubted_by_the_head"] = "The head of the house thinks the road {he} chose the wrong one, and said so.",
        // the Fallen House: how it fell, and what came of it (content/events/fallen.json)
        [Systems.FallenHouse.FellFlag] = "Head of a house that lost its fleet, its treasury and Anvil's Rest to the fines, after a hull from its yard broke up with two hundred aboard.",
        ["took_anvils_rest"] = "Brought the charge that broke House Voss, and took Anvil's Rest for its debts.",
        ["sworn_against_harrow"] = "Swore before the household that House Harrow would answer for Anvil's Rest.",
        ["oath_waits_on_the_fleet"] = "Keeps the oath sworn over Anvil's Rest for the year the house has the hulls to keep it.",
        ["oath_pressed"] = "Had the Senate asked about Anvil's Rest at every sitting for a season.",
        ["name_cleared"] = "Had the record of Anvil's Rest put right: a clerk of House Harrow had the yard's book open the day the order was given.",
        // the far neighbours: what was answered, which what follows remembers (content/events/neighbours.json)
        ["veyran_book_sent"] = "Sent the archive on Ashmere an old harbour book, with the line in it that the Regents of Veyra were looking for.",
        ["veyran_copy_sent"] = "Sent the archive on Ashmere a copy of an old harbour book, one line shorter than the book.",
        ["karsk_name_given"] = "Gave the Karsk Directorate the name of an unhappy officer of the house.",
        ["karsk_file_returned"] = "Read the Karsk Directorate's file on {himself}, and handed it back.",
        ["tallow_lot_bought"] = "Bought a lot in the Tallow Combine: on paper, one of its citizens.",
        ["tallow_asked_price"] = "Asked the Tallow Combine, as a joke, what the house would cost.",
        ["orrin_eldest"] = "Recognised the eldest of the three heirs of Orrin, and sent the grain that was owed.",
        ["orrin_same_letter"] = "Sent the three rival heirs of Orrin the same letter, word for word.",
        ["selkath_chart"] = "Bought a chart from a Selkath captain, with a lane on it that no other chart has.",
        ["selkath_mended"] = "Had a Selkath ship's keel mended at the house's cost, and asked for nothing.",
        // the household
        ["adopted"] = "Adopted into the house by its head, and of its line now.",
        ["taken_in"] = "Taken into the household from outside it.",
        ["ward"] = "A ward of the household, brought up under the head's care.",
        ["protege"] = "A protégé of the household, taught by one of it.",
        ["companion"] = "A companion of the household.",
        ["ward_of_age"] = "A ward of the household who has come of age, and must choose whether to stay.",
        ["your_protege"] = "Taken on as your protégé.",
        ["left_unpaid"] = "Went unpaid by the household for years, and left it.",
        ["skimming"] = "Has been taking from the accounts {he} {keep|keeps}.",
        ["skimmed"] = "Kept a quiet margin of the treasury's books for {himself}.",
        ["took_the_margin"] = "Took the sum in the margin of a province's books as governor, and has not answered for it yet.",
        // marriage
        ["wed"] = "Married.",
        ["widowed"] = "Widowed, and not married again.",
        ["courted"] = "Courted by one of your house.",
        ["rival_suitor"] = "Courts the same person as one of your house.",
        ["long_reply"] = "{He} {owe|owes} your house a reply for a charge it brought, and will make it once within ten years of the verdict.",
        ["in_law"] = "Head of a house your house is married into.",
        ["torn_between"] = "Married into another house and torn between the two families while they quarrel.",
        // ambition, schooling and the ladder
        ["asking_the_head"] = "Has asked the head of the house for help toward what {he} {want|wants}, and waits on an answer.",
        ["has_what_they_wanted"] = "Has what {he} wanted from life.",
        ["thwarted"] = "Thwarted in what {he} wanted.",
        ["has_failed"] = "Tried for what {he} wanted and failed.",
        ["quarrel_first"] = "In a quarrel with a kinsman or kinswoman over what each wants.",
        ["quarrel_second"] = "In a quarrel with a kinsman or kinswoman over what each wants.",
        ["reconciled_by_the_elder"] = "An old quarrel in the house made up by its eldest.",
        ["made_the_peace"] = "As the eldest of the house, made up an old quarrel in it.",
        ["left_your_house"] = "Left your house for another.",
        ["founded_a_venture"] = "Founded a venture of {his} own.",
        ["founded_what_failed"] = "Founded a venture that has since failed.",
        ["invested_of_their_own"] = "Bought shares of a company out of {his} own purse.",
        ["gave_to_the_house"] = "Gave of {his} own purse to the house's treasury.",
        ["had_a_thing_made"] = "Had something made of {his} own purse, for the house to keep.",
        ["in_debt"] = "In debt.",
        ["lent_to_kin"] = "Lent money to one of the house, or borrowed it from one.",
        ["is_owed_by_the_head"] = "Lent to the head of the house, and has waited years to be paid.",
        ["owes_too_long"] = "Has owed the head of the house money for years, and neither mentions it.",
        ["loan_forgiven"] = "A loan between you was said to be forgotten.",
        ["prodigy"] = "A prodigy: as a child {he} {learn|learns} as the grown do.",
        ["resists_lessons"] = "Resists the lessons set for {him}.",
        ["would_not_study"] = "Would not study what the head of the house set for {him}.",
        ["taught_one_of_the_house"] = "Taught one of the house this year.",
        ["found_a_mentor"] = "Found a mentor outside the house.",
        ["mentor_proud"] = "{His} mentor is proud of {him}.",
        ["duel_masters_pupil"] = "Taught by the house's duel master.",
        ["has_a_patron"] = "Has a patron above {him} in {his} service.",
        ["fell_out_above"] = "Fell out with the patron above {him} in {his} service.",
        ["taken_along"] = "Taken along by {his} patron to a better posting.",
        ["spoken_for"] = "Spoken for by someone above {him} in {his} service.",
        ["standing_for_office"] = "Stands for an office at the next count.",
        ["newly_elected"] = "Elected to an office at the last count.",
        ["lost_at_the_count"] = "Stood for an office at the last count and lost.",
        ["beat_yours_at_the_count"] = "Beat one of your house at the last count for an office.",
        ["lost_to_yours_at_the_count"] = "Lost to one of your house at the last count for an office.",
        ["lost_with_grace"] = "Lost at the count and congratulated the winner; it is remembered at the next count.",
        ["blames_the_head"] = "Stood for an office alone, lost, and blames the head of the house, who spoke no word for {him}.",
        ["removed_from_office"] = "Removed from an office for what was found in it.",
        ["admitted_a_charge"] = "Admitted a charge brought before the courts.",
        ["promised_the_seat"] = "Was promised the head's seat on a day named.",
        ["retired"] = "Has laid down {his} work and lives in retirement.",
        // health
        ["ill"] = "Ill. Physicians can cure it.",
        ["frail"] = "Frail with age or illness.",
        ["wounded"] = "Carries a wound.",
        ["leads_a_rush"] = "Opened the newest diggings in the Reach, and sells shares in them on the Exchange.",
        ["ruined_by_a_rush"] = "Led a rush on the Exchange that broke this year, and owes more than the house can find.",
        ["went_for_fuel"] = "Went to war with a neighbour this year, for the helium-3 in its gas giants.",
        ["physician_cured"] = "Cured of an illness by the house's physician.",
        // regard and quarrels
        ["feud"] = "There is a quarrel between you that has not been made up.",
        ["humiliated"] = "Shamed in public, and {he} {remember|remembers} who did it.",
        ["humbled"] = "Was made to bend to the houses that stood against {him}.",
        ["owes_you"] = "{He} {owe|owes} you a turn, and {know|knows} it.",
        ["owes_you_a_favour"] = "Owes you a favour, and knows it.",
        ["indebted"] = "Bound to you by a debt or a kindness {he} {have|has} not repaid.",
        ["creditor"] = "Lent your house money in a lean season.",
        ["reconciled"] = "An old quarrel with you has been made up.",
        ["marked_for_death"] = "Somebody has paid, or sworn, to see {him} dead.",
        ["old_friend"] = "An old friend of the head of your house: friends for eight years or more.",
        ["old_enemy"] = "An old enemy of the head of your house: enemies for eight years or more.",
        ["grudge_against_you"] = "Holds a grudge against you.",
        ["quarrel_with_you"] = "Had words with you at a feast that were not taken back.",
        ["slighted"] = "Feels slighted by you, and has not forgotten it.",
        ["table_promised"] = "Was promised at your table that the war would cost {his} family nothing.",   // the household at the head's table (TableSystem)
        ["table_match_promised"] = "Was promised a match, and is waiting on it.",
        ["wary"] = "Watches your house warily since it grew in strength.",
        ["stood_together"] = "Was told to stand together with {his} kin, and did.",
        ["covered_for"] = "Was covered for when {he} failed at {his} post.",
        ["framed"] = "Framed by your house, in answer to a wrong {he} did it.",
        ["sabotaged"] = "Had {his} work sabotaged by a rival.",
        ["pamphlet_war"] = "In a war of pamphlets with your house after an election.",
        ["you_hold_their_secret"] = "You hold a secret of {hers} that {he} would not have told.",
        ["debt_to_crown"] = "You took the Crown's favour and owe for it. The Crown will call the debt in, in a year of its choosing.",
        ["spied_on"] = "{His} house is the one your spymaster watches.",
        ["envoy_called_on"] = "{His} house is the one your envoy called on last.",
        ["guard_held_for"] = "Your household guard was set to watch over {him}.",
        // gifts
        ["sent_a_gift"] = "Sent your house a gift to mend a quarrel.",
        ["asks_a_favour"] = "Sent your house a gift, and has a motion before the Senate.",
        ["asks_for_their_standard"] = "Asks for a standard your house won from {his} house to be given back.",
        ["won_a_standard"] = "Took an enemy's standard in battle.",
        ["gave_wedding_plate"] = "Gave plate as a wedding gift to your house.",
        ["orrery_sent_back"] = "The gift {he} sent your house was sent back.",
        ["plate_sent_back"] = "The plate {he} sent to mend a quarrel was sent back.",
        ["favour_it_asked_declined"] = "{His} gift was kept, and the favour it asked declined.",
        ["favour_it_asked_kept"] = "{His} gift was kept, and your house owes the favour it asked.",
        ["staked_by_you"] = "You put money into {his} venture.",
        ["war_partner"] = "You put money into {his} raids beyond the rim.",
        // the Senate
        ["moves_a_motion"] = "Has a motion of {his} house before the Senate.",
        ["moves_against_you"] = "Has a motion before the Senate against your house.",
        ["against_yours"] = "{His} house leans against your motion before the Senate.",
        ["undecided_on_yours"] = "{His} house has not made up its mind on your motion before the Senate.",
        ["wants_your_vote"] = "{His} house has a motion before the Senate on which your vote is to be had.",
        ["may_bargain_with_you"] = "{His} house is one with which a bargain may be struck this session.",
        ["no_bargain_with_you"] = "{His} house will strike no new bargain with yours: a favour already stands between you, or you broke your word to it lately.",
        ["weakest_on_the_bench"] = "The least weighty of {his} bench that would vote against you, and the one most likely to be split off.",
        ["coalition_leader"] = "Leads the coalition of houses against yours.",
        ["coalition_broken"] = "{His} coalition against your house was broken.",
        ["voted_with_you"] = "{His} house voted with yours at the last count.",
        ["voted_against_you"] = "{His} house voted against yours at the last count.",
        ["voted_for_your_house"] = "{His} house voted for the motion for your house at the last count.",
        ["voted_against_your_house"] = "{His} house voted against the motion for your house at the last count.",
        ["voted_your_recognition"] = "{His} house voted to recognise yours at the last count, and it carried.",
        ["voted_your_censure"] = "{His} house voted to censure yours at the last count, and it carried.",
        ["noticed_your_abstention"] = "Noticed that your house abstained on {his} motion.",
        ["took_your_purse"] = "Took your house's money for a vote.",
        ["act_went_against_them"] = "An Act of the Senate went against {his} house this session.",
        [Commands.AssassinateCommand.KnifeChar] = "Sent a knife against your house that missed, and was traced.",
        ["bought_your_vote"] = "Bought your house's vote.",
        ["sold_your_vote"] = "Your house sold {him} its vote.",
        ["calls_in_your_vote"] = "Calls in, unpaid, the vote {he} once bought from you.",
        ["debt_called_in"] = "Owed you a debt that you have called in.",
        ["owes_you_a_vote"] = "Owes your house a vote.",
        ["their_house_owes_you_a_vote"] = "{His} house owes yours a vote.",
        ["promised_your_vote"] = "Was promised your house's vote.",
        ["promised_repeal"] = "Was promised that you would move to repeal an Act that fell on {him}.",
        ["promised_to_stand"] = "Was promised that your house will vote at the next count of the bench.",
        ["promised_to_be_spoken_for"] = "Was promised that the head of the house will speak for {him} at the count.",
        ["dined_with_you"] = "A consul who dined with you at the start of the term: once in it, {he} will let a motion of yours stand.",
        ["divided_the_year"] = "Your colleague in the consulship, who divided its business with you: {he} will neither veto your motions nor speak against them.",
        ["met_as_colleague"] = "Your colleague in the consulship.",
        ["a_friend_in_the_chair"] = "A consul courted after a veto: once in the term {he} will veto a motion against your house.",
        ["the_other_consul"] = "The consul who did not strike your motion, with a veto unspent this term.",
        ["holds_emergency_powers"] = "Holds the emergency powers the Senate grants in a crisis.",
        ["laid_down_the_powers"] = "Laid down the emergency powers when the crisis passed.",
        ["sued_by_the_house"] = "Sued by your house in the courts.",
        ["in_exile"] = "In exile, convicted by the courts. The house may move for {his} return.",
        ["pretender"] = "Has raised a standard against the throne.",
        ["broken_pretender"] = "Raised a standard against the throne, and was broken.",
        // war
        ["at_the_front"] = "Serving at the front in the house's war.",
        ["kept_from_war"] = "Kept from the war by the head of the house.",
        ["blooded"] = "Blooded in battle.",
        ["wounded_at_the_front"] = "Wounded aboard the house's fleet.",
        ["officer_owed"] = "An officer of the fleet the house owes a good turn.",
        ["officer_wronged"] = "An officer of the fleet who was wronged, and knows it.",
        ["in_the_battle"] = "Stood in the line of a battle the house fought this year.",
        ["in_a_won_battle"] = "Stood in a battle the house won this year.",
        ["in_a_lost_battle"] = "Stood in a battle the house lost this year.",
        ["the_lions_brother"] = "The old Lion's brother, who has thought for most of his life that the seat should have been his.",
        ["the_marchs_heir"] = "{His} father lost the March to the old Lion, and {he} {were|was} brought up on the story.",
        ["taken_prisoner"] = "Taken prisoner in battle. {He} {go|goes} home when the two houses are at peace.",
        ["held_to_the_peace"] = "A prisoner your house keeps until the peace.",
        ["ruse_lead"] = "Sees to a ruse of war for your house. Nobody else is told.",
        ["ruse_mark"] = "Head of a house you are laying a ruse against.",
        ["ruse_blamed"] = "Head of the house that was to be blamed for a ruse of yours.",
        ["on_parole"] = "A prisoner released on {his} word.",
        ["bears_down_on_us"] = "{His} fleet bears down on yours this year.",
        ["ships_known"] = "{His} ships were counted at a parley; {his} order of battle is known.",
        ["offering_terms"] = "Ahead in a weary war with your house, {he} {have|has} sent {his} terms and {wait|waits} on the answer.",
        ["suing_for_peace"] = "Sues for peace.",
        ["sacked_beyond"] = "{His} fleet sacked a world beyond the rim this year.",
        ["won_a_duel"] = "Won a duel.",
        ["refused_the_field"] = "Refused a challenge to a duel.",
        ["blood_on_their_hands"] = "Blamed for a death in a feud between houses.",
        [Systems.FleetSystem.AchillesFlag] = "Has led from the front through so many victories that the Reach speaks the name as it speaks of the Outrider's captain.",
        ["loved_by_the_fleet"] = "So loved by the fleet that its hulls would follow {him} anywhere.",
        ["great_name"] = "A general of the first rank whose name is great in the Reach.",
        ["triumphator"] = "Has been granted a triumph.",
        ["new_triumphator"] = "Granted a triumph this year.",
        ["home_for_a_triumph"] = "Came home to the capital for a triumph.",
        ["recalled_general"] = "A general the Senate has voted to recall.",
        ["caesar"] = "A general who would not be recalled, and marched on the capital.",
    };

    /// <summary>Marks that are the game's bookkeeping: a report already heard, a count already made, or what a page shows elsewhere
    /// (an office, a command, a nation's ruler).</summary>
    private static readonly HashSet<string> Bookkeeping = new(StringComparer.Ordinal)
    {
        Systems.FleetSystem.AdmiralFlag, "foreign", "nation_ruler", "nation_commander", "came_of_age", "heard_at_the_will", "heard_left_behind", "standing_heard",
        "spouse_ambition_heard", "ships_counted", "mourned", "canvassed_every_door", "canvassed_with_coin", "had_a_grandchild", "named_a_child", "against_you_at_the_capital", "holds_out_against_you", Systems.SchemeEnds.TargetChar, Systems.SchemeEnds.DoerChar, Systems.NamingSystem.ToName,
        Systems.RegardDeeds.PlainWedding,   // what kind of wedding it was, for the slights of the capital
        Systems.DynastySystem.MarriedInChar, Systems.DynastySystem.SwornInChar,   // where one stands in the line, said by the line and the tree
    };
    private static readonly string[] BookkeepingPrefixes = { "stir_", Systems.GuestSystem.StayedChar, "background:", "office:", "command:", "feud_asks_", "valour:", "long_reply_of:", "court:", "table_", "tutorial_", "aim_", Systems.NarrowsSystem.HolderChar, Systems.UnlitSystem.CaptainChar, Systems.DuelCalls.PractisedChar, Systems.FleetSystem.HeldByChar, Systems.FamilyThread.CastPrefix, Systems.Upheaval.CastPrefix, Systems.CampaignSystem.CastPrefix, Systems.RoadSystem.BarsChar, Systems.RoadSystem.KeeperChar, Systems.RoadSystem.FoeChar, Systems.RoadSystem.HostChar };   // the Road's people, marked afresh each year   // cast_: who somebody is in a written story ("Of note: Cast bess", the price trend of 2026-12-24)   // court: the Imperial court's marks on the people of its reports (ImperialCourt)   // whose long reply an heir took up (round 2, E-10) is said in the reply itself

    /// <summary>How a start names the people its letters are about ("the_admirals_niece"): for the binder, and nothing to a reader.</summary>
    private static readonly string[] CastBy = { "the_", "who_", "whose_", "sat_beside_", "my_father_", "signed_for_", "took_two_", "heir_of_", "house_fell", "leave_to_stand", "carried_out_" };
    /// <summary>Whether a mark is shown on a page at all.</summary>
    public static bool Shown(string flag) => !Bookkeeping.Contains(flag) && (HasSentence(flag) || !CastBy.Any(p => flag.StartsWith(p, StringComparison.Ordinal))) && !BookkeepingPrefixes.Any(p => flag.StartsWith(p, StringComparison.Ordinal));
    /// <summary>The marks a page shows, in order.</summary>
    public static List<string> Of(IEnumerable<string> flags) => flags.Where(Shown).OrderBy(f => f, StringComparer.Ordinal).ToList();
    /// <summary>Whether a mark has a sentence of its own.</summary>
    public static bool HasSentence(string flag) => Known.ContainsKey(flag) || flag.StartsWith("honor:", StringComparison.Ordinal) || flag.StartsWith(Systems.AmbitionSystem.HeldPrefix, StringComparison.Ordinal) || flag.StartsWith(CommandLives.Prefix, StringComparison.Ordinal);

    public static string Label(string flag) => Label(flag, null);
    /// <summary>The mark in a few words, said of this person ("blood on his hands"), or of the player (<paramref name="you"/>: "blood on
    /// your hands"); "they" when there is nobody in particular. Given the world, a mark that reads like a form is said as a line (the
    /// persona loop, round 2, A-12 and A-17): "wed to Elara Thorne", not "wed"; "has held the Speaker's chair", not "held speaker".</summary>
    public static string Label(string flag, Character? c, bool you = false, World? w = null)
    {
        string words = flag.StartsWith("honor:", StringComparison.Ordinal) ? "honour: " + Words(flag["honor:".Length..])
            : flag.StartsWith(Systems.AmbitionSystem.HeldPrefix, StringComparison.Ordinal) ? "has held " + HeldOffice(flag[Systems.AmbitionSystem.HeldPrefix.Length..])
            : flag.StartsWith(CommandLives.Prefix, StringComparison.Ordinal) ? "“" + flag[CommandLives.Prefix.Length..] + "”"
            : flag == "wed" && c != null && w != null && Systems.DynastySystem.Spouse(w, c) is { } spouse ? "wed to " + spouse.Name
            : Phrases.TryGetValue(flag, out var phrase) ? phrase : Words(flag);
        return c == null && !you ? words : Regex.Replace(words, @"\b(themselves|theirs|their|they|them)\b", m => Say(m.Value, c, you));
    }
    /// <summary>Marks whose words read badly as their id does.</summary>
    private static readonly Dictionary<string, string> Phrases = new(StringComparer.Ordinal)
    {
        ["the_lions_brother"] = "the Lion's brother", ["the_marchs_heir"] = "their father lost the March",
        ["took_anvils_rest"] = "took Anvil's Rest from House Voss", ["sworn_against_harrow"] = "sworn against House Harrow",
        ["veyran_book_sent"] = "sent Ashmere the book", ["veyran_copy_sent"] = "sent Ashmere a short copy",
        ["karsk_name_given"] = "gave Karsk a name", ["karsk_file_returned"] = "handed Karsk its file back",
        ["tallow_lot_bought"] = "a citizen of Tallow, on paper", ["tallow_asked_price"] = "asked Tallow for a price",
        ["orrin_eldest"] = "a friend to Orrin's eldest", ["orrin_same_letter"] = "wrote Orrin one letter, three times",
        ["selkath_chart"] = "holds a Selkath chart", ["selkath_mended"] = "mended a Selkath keel",
        ["table_promised"] = "promised their family's safety", ["table_match_promised"] = "promised a match",
        ["duel_masters_pupil"] = "the duel master's pupil", ["quarrel_first"] = "in a quarrel", ["quarrel_second"] = "in a quarrel", ["in_law"] = "an in-law",
    };
    /// <summary>An office of the Reach as a mark says it was held: "the Speaker's chair", "the senior consulship".</summary>
    private static string HeldOffice(string id) => id switch
    {
        "speaker" => "the Speaker's chair", "consul_senior" => "the senior consulship", "consul_junior" => "the junior consulship",
        "admiral" => "the Admiralty of the Reach", "treasurer" => "the Treasury of the Reach", _ => "the office of " + Words(id),
    };
    private static string Words(string s) => s.Replace('_', ' ').Replace(':', ' ');

    public static string Tip(string flag) => Tip(flag, null);
    /// <summary>What the mark means, said of this person ("Has what he wanted from life."), or of the player (<paramref name="you"/>);
    /// "they" when there is nobody in particular.</summary>
    public static string Tip(string flag, Character? c, bool you = false) => Fill(Known.TryGetValue(flag, out var s) ? s
        : flag.StartsWith(CommandLives.Prefix, StringComparison.Ordinal) ? "What the crews call {him}, for how {he} {have|has} led them in battle."
        : flag.StartsWith("honor:", StringComparison.Ordinal) ? $"Invested with an honour for what {{he}} {{have|has}} done: the {Words(flag["honor:".Length..])}."
        : flag.StartsWith(Systems.AmbitionSystem.HeldPrefix, StringComparison.Ordinal) ? $"Has held {HeldOffice(flag[Systems.AmbitionSystem.HeldPrefix.Length..])}. It counts toward an ambition that asks for it, though the office is gone."
        : "A mark that something done or suffered has left. Later reports read it: it can open a choice, close one, or bring what was owed.", c, you);

    private static string Fill(string s, Character? c, bool you)
    {
        if (!s.Contains('{')) return s;
        s = Regex.Replace(s, @"\{([a-z]+)\|([a-z]+)\}", m => c != null && !you ? Pronoun.Verb(c, m.Groups[1].Value, m.Groups[2].Value) : m.Groups[1].Value);
        return Regex.Replace(s, @"\{(he|him|his|hers|himself|He|His)\}", m => m.Groups[1].Value switch
        {
            "he" => Say("they", c, you), "him" => Say("them", c, you), "his" => Say("their", c, you), "hers" => Say("theirs", c, you), "himself" => Say("themselves", c, you),
            "He" => Cap(Say("they", c, you)), _ => Cap(Say("their", c, you))
        });
    }
    /// <summary>A word for the person in the place of they, them, their, theirs or themselves.</summary>
    private static string Say(string they, Character? c, bool you) => you
        ? they switch { "their" => "your", "theirs" => "yours", "themselves" => "yourself", _ => "you" }
        : c == null ? they
        : they switch { "themselves" => Pronoun.Himself(c), "theirs" => Pronoun.Hers(c), "their" => Pronoun.His(c), "they" => Pronoun.He(c), _ => Pronoun.Him(c) };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
