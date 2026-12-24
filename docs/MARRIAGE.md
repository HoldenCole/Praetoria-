# Love, courting and marriage

Built 2026-11-13. From the roadmap's person-and-family group. Before this a marriage was one command (a proposal the
other house accepted or refused on the spot) and a few events; once made, it only allowed children.

## Two ways to marry

| | A proposal by treaty | A courtship |
|---|---|---|
| Where | Houses screen | Dynasty screen |
| Takes | One season, 2 influence | Years: one act a year |
| Refused when | Their house is well above yours, or they dislike you | The family's consent is short, or the person will not have you |
| The contract | Custom: no dowry, children by the usual rule | Bargained: the dowry and whose name the children carry |
| The marriage begins | Cool (an arranged match) | Warm if the person wanted it (a match for love) |

A courtship can win a match a proposal cannot. A person who wants the match argues for it at home, which is worth 15
to the family's consent. That is how a new name marries into an old one.

## Whose courtship it is

You play one person (docs/PROCESS.md, "One person, not a house"). Only your own courtship is yours to press.

| Whose | Who does the courting | What the head does |
|---|---|---|
| Your own | You, one act a year | Everything below |
| One of the house, by their own choice | They do. It advances by itself and never lapses for want of your attention | Optional help with the family (a gift, speaking for them, a word against a rival). When it is serious they ask your **leave**: give it (and the match goes to the other family with the terms you set) or **forbid** it |
| One of the house, arranged by you | They do their part if they are willing | You choose the match and deal with the family. They have a **wish** about it, shown before you choose |
| A child | Nobody | The families agree a promise |

- **Kin choose for themselves.** Each year an unmarried adult of the house may take a liking to someone, more often if a
  great love is their ambition. How often scales with the family autonomy setting; at zero they wait to be matched. They
  fall only for someone grown, unwed and within fifteen years of their age (`CourtshipSystem.Free`); with nobody such in
  the Reach, a great love's advice says so and names the way: a match found afield, or one arranged (dynast I7).
- **An arranged match is said as arranged.** The chronicle has the wedding come "two years after the match was first
  sought", not after the one who weds "first asked", and the wedding's card says "You first sought the match for Oren in
  year 7" (dynast I10). The wedding's fact keeps it: `courted:A:B` is "since|suitor|promised|acts|rival|arranged".
- **Asking your leave.** At favour 60 they ask. They wait three years. Giving it pleases them. No answer in three
  years, and most give it up and think less of you.
- **Forbidding it.** The loyal obey and mind a little. Others mind a lot. One who is wilful (ambitious, proud, or set on
  a great love) and far gone (favour 75) marries anyway, without anyone's leave, at a small cost to the house's standing.
- **Arranging against their wish.** Marry someone to a match they did not want (wish under 25) and they hold it
  against you. A wilful one with a wish under 15 refuses outright.
- **Their marriages are theirs.** You tend and end only your own.

## A courtship

Two numbers, both 0 to 100.

- **Favour**: what the courted person feels. It starts from what there is between the two of them (fixed for the pair),
  their regard for the suitor, the suitor's charisma, a shared culture, the years between them and the suitor's nature.
- **The family**: what their house thinks. It starts from their head's regard for yours, the gap in legitimacy and rank,
  the two houses' wealth, a tie of patronage, a shared party, the suitor's career, and old blood's view of a new name.

One act a year for each suit:

| Act | Cost | Does |
|---|---|---|
| Time together | Nothing but the year's one act | Favour up, more for a suitor with charisma |
| A gift | 1,200 credits | Favour up a little, the family up a little |
| Put the case to the family | 2 influence | The family up, more for a head with oratory or diplomacy |
| Put word about against a rival | 1 agent | Sets the rival back, more with intrigue. It may be traced to you, which costs you with the family |

A suit nobody attends to loses a little each year and lapses after four. A house can have three suits in hand.

**Thresholds.** The family agrees at 50, counting the terms. Favour of 60 adds 15 (they argue for it at home); below 25
takes 10 off; below 15 the person will not have it at all. At favour 75 they would marry without leave. A refusal names each
part of its figure, those that add nothing left out: "the match stands at 26 with them (the family's yes 57, the dowry −16,
an old enemy at their head −15) and needs 50" (dynast I4).

## Rivals

Another suitor may press for the same hand. A steward's proposal to someone you are courting becomes a rival suit
instead of a wedding, and one can appear by chance. The rival starts between 10 and 35 and gains 5 to 9 a year, so
there are usually three or four years to answer them. At 60, and ahead of yours (the
average of favour and the family), the family accepts it: they marry, your suit ends, and it is felt.

## The contract

Set when the match is proposed, and shown with the family's answer before you ask.

| Term | Choices | Effect on the family's answer |
|---|---|---|
| Dowry (passes from the bride's house to the groom's) | none, customary, rich (double) | Receiving: none +8, rich −14. Paying: none −8, rich +12 |
| The children's name | by custom, yours, theirs | Taking it against custom −15; conceding it against custom +15 |

Custom gives the children to the head of a house, otherwise to the greater house, otherwise to the father's. The
customary dowry is 800 to 6,000 credits by the bride's house's rank and wealth. A house pays what it has. A dowry offered is
weighed against what the house can raise as the wedding would pay it (the bride's own part, the head's purse where dowries are
paid from it, then the treasury: `CourtshipSystem.DowryPays`), and a refusal says both sums: "the house cannot pay such a dowry:
4,200 credits, and it can raise 3,700 of it now". A dowry paid short names every part and the treasury with what it held at the
wedding, and a bride's empty purse is named as hers (round 4, the dynast, I17 and I24). A suit for a hand of yours that the
house cannot pay the dowry of shows no dowry chip beside its refusal, as leave to marry never did (round 4, the general, I12).

A refusal costs 5 of the family's consent, and they answer once a year.

**What the family's yes is weighed on.** A suit begins at the family's first weighing of it: 30, then a third of what their head
thinks of yours, the two houses' legitimacy and rank against each other, their wealth, a patron or a bloc between them, whether
the suitor heads the house, and the suitor's own rank in service and name. The Marriages page lists the parts on the family's
meter, and what the suit's own years (acts, gifts, a year let go, a match put too soon) have done to it since. Each year's turn
weighs it again: when the house rises a rank, the suitor is promoted or the heads warm to each other, the family's yes moves by
the difference (the politician's D4: "rank and a seat never moved the family's yes").

## Other ways it ends

- **Marrying without leave.** At favour 75: no dowry, the children yours, a love match, their head's lasting anger
  (−40) and 4 legitimacy.
- **A promise between children.** From the age of six a child can be promised. Only the families matter; nobody courts.
  They wed when both are sixteen. No more than fifteen years may lie between a child and the one promised (thirty between two
  grown), and a child's match list puts those nearest in years first, five years at a time, before the families' yes. Breaking a promise costs 3 legitimacy and their head's regard. A steward who comes for
  a promised person is turned away.
- **A suit brought to you.** Another house asking for one of your kin no longer simply takes them: the suit waits two
  years for the head's answer, with terms. Your kin has a view. Refuse someone they wanted and they hold it against you.
  A suitor refused (or left unanswered) does not ask for that hand again for ten years, nor for **any other hand of the
  house** in that time; when he asks again he says he asked before, and refused a **second** time he never asks for that
  hand again, which the question says when he comes (2026-12-05, docs/PERSONA_PLAYTEST.md, wish 7: the same suitor three
  times, and then for each of the house in turn). Measured with the events audit (486 game-years): the same suitor came
  again 4 times, now none; in the soak (about 590 game-years), 7 times, now 6, each more than ten years on and none a third
  time (docs/EVENTS.md, "Fewer repeats").
- **Letting it drop**, at any time.

## The marriage afterwards

Every marriage, however made, has a **warmth** from 0 to 100.

| Warmth | Called | Effect |
|---|---|---|
| 80 and over | devoted | As warm |
| 65 and over | warm | More children (up to 1.3 times as likely); eases the head's stress by 2 a year; the two houses' heads grow closer |
| 31 to 64 | settled | Nothing either way |
| 16 to 30 | cold | Fewer children (down to 0.8); at 20 and under it adds 2 stress a year |
| 15 and under | living apart | No children; the two houses' heads grow apart. They are reconciled at 30 |

Warmth drifts 2 a year toward a level set by what there is between the two, how the match was made, their natures and
their children, and falls when either is under great strain. The head can give their own marriage the quiet months
(free, once a year) for +6 and more.

**Divorce** ends it. The house loses 4 legitimacy (8 under a throne, 2 less if they already lived apart), their head
takes it as an insult, a dowry received goes back, and the children stay where they are.

**Widowhood.** The survivor is free to marry again.

## Events

Thirteen, in `content/events/courtship.json`: an introduction that can start a courtship; a rival for the hand; the
family asking your prospects; a letter unanswered; the wedding day; chosen against; a cold house; the affair is known;
a marriage of two minds; the family's letter after an elopement; the in-laws ask a favour; widowed; one of the house
married without your leave.

## For content

- Effects: `courtship` (`role`, `favour`, `consent`, `rival`), `marriage` (`role`, `warmth`), `beginCourtship`
  (`suitor`, `target`, `favour`).
- World flags set each year: `courting`, `courtship_rival`, `suit_received`, `child_betrothed`, `married`,
  `marriage_warm`, `marriage_cold`, `estranged`.
- World flags raised by a deed and kept for the next events phase: `just_wed`, `love_match`, `jilted`, `eloped`,
  `divorced`, `betrothal_broken`, `undermining_exposed`, `widowed_now`, `suit_refused`, `kin_asks_leave`, `kin_eloped`,
  `match_forbidden`.
- Character flags: `courted` (someone the protagonist is courting), `rival_suitor`, `widowed`, `eloped_kin`.
- Counters: `marriage_warmth`, `courtship_standing`, `love_matches`.

## How it is built

- `Courtship` and `Marriage` are plain data on the world. The bond itself is still the pair of Marriage edges.
- `CourtshipSystem` is static and uses no dice: chance is a hash of ids and the year.
- `CourtshipSystem.Wed` is the one place a marriage is made. A marriage made by an event's `addBond` gets its record at
  the year's reckoning, dated that year.
- A marriage the world opens with (a scenario's, a custom start's) is dated before the world: the year before the couple's eldest
  child together was born, else the year the younger of the two came of age (`CourtshipSystem.WedBefore`). Its `Since` is then
  nought or less, so its years on the Marriages card, its round years and the years told at a death all run from then: the QA pass
  found "an arranged match, 13 years" with a daughter of 21. `CourtshipSystem.WedSays` says it for a line: "since year 4", or "for
  23 years" for one made before the first year.
- A death ends the record of a marriage, not the pair of Marriage edges: the family tree (`Presentation/FamilyTree`) still joins
  a dead couple with the double line and stands them side by side, so the line to their children falls from between them.
- Stewards still marry each other by proposal. `Intercept` catches the proposals that touch the player's house.

## Checked

Fourteen tests. The 60-turn soak passes on all eleven starts with a random player who courts, settles suits, answers
them, tends marriages and divorces; it found one save/load fault, now fixed and tested. `tools/browser/courtship.js`
plays a suit to its end in the browser: in one run a three-year courtship ended in a love match, in another the suitor
neglected the family and lost to a rival.

## Other houses divorce

Closed straight off the register on 2026-11-15 (half of docs/GAPS.md M1). A marriage between people of other houses
that has gone on apart can be ended (how is below). The one whose house had the dowry gives it back, that
house loses a little standing, and the two heads think the worse of each other, as when the player does it. The
player's own marriage, and those of the player's house, are never ended for them.

And old ties now count in a match (docs/LIFE.md): a family whose head has been the player's friend for years is
readier to agree, and an old enemy's is not.

### Somebody chooses it (M6, the same day)

As first built that day a divorce in another house was a throw of the dice. It is now a decision: after three years
apart, if there is no child of the two or the two houses have fallen out (−20 or worse between the heads), the head of
the house that took the dowry ends the marriage and gives the dowry back. An upright head (honourable, or loyal) does
not.

### What it took for that to happen at all (the same day)

Measured, it did not happen. Over sixty probe runs of sixty years no marriage of another house ended, because none
ever went cold: nothing in another house's marriage moved its warmth below where it settled. The rule above had
nothing to act on, and the two rows it closed in the register were closed on a test and not on the game.

What strains a marriage made between two houses is the two houses falling out. While they are **at war** it loses
8 warmth a year; while their heads think −30 or worse of each other, 5. A love match bears half of either. At 15 the
couple live apart, and three years after that the rule above applies; a war between the two houses counts as their
having fallen out. This is for other houses only: the player's own marriages are theirs to tend.

Measured again on four runs each: on the Risen Officer start, where there is a great deal of war, 5 of some 220
marriages of other houses ended and 11 more were living apart at the end; on the Old Lion start, which is quieter,
none ended and 4 were living apart. And on the full probe of sixty runs: of 2,763 marriages of other houses standing at the
end, 69 were cold, 53 living apart, and 38 had been ended over the years.

## Not in this piece

- Stewards do not court; houses other than the player's marry by proposal only (docs/GAPS.md X1). Your own kin court,
  but do not yet divorce or stray on their own.
- No children outside marriage. An affair is an event with consequences for the marriage, not for the succession.
- A spouse does not yet do anything: no counsel, no running the house in your absence. Their skills do not count.
- A spouse stays a member of their own house; nothing moves between households.
- The dowry is credits only. Land, shares and heirlooms wait on personal wealth.
- No love outside courtship: affection between people who are not being courted does not exist.
- Two of the twelve events (the affair, the elopement's letter) need a choice the soak's player rarely makes, and were
  not seen to fire in it.

## A match by treaty is a courtship's question on its first day (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, Family, F10, F11 and P18). For the player's house
`ProposeMarriageCommand` asks `CourtshipSystem.TreatyAnswer`: `Answer` on `FirstDay(s, t)`, the courtship as it would
stand before anything was done for it, on the terms given (custom's by default). Refused, the command is refused with
the reckoning and no influence is spent. Agreed, a courtship is begun and settled at once through `Propose`, so the
terms, the kind of marriage and what the one married thinks of it are a courtship's. Other houses' treaties among
themselves still go by regard and standing alone.

## A wider field (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, Family, F37). When fewer than `AfieldBelow` (3) grown people could
be matched with one of the house, the head may look further afield (`SeekMatchCommand`, `CourtshipSystem.FindAfield`)
for `AfieldInfluence` (2): the house at peace whose head thinks best of the head brings forward a new person of a
lesser branch of its name (flag `lesser_branch`), of the other sex and of an age to marry. Once every `AfieldEvery` (3)
years for the same person. Other houses do not do this for their own.

## The contract set by the match, and suits that are seen (2026-12-06)

The persona playtest's first round (area I) found a customary dowry that was the same for every suitor and followed wealth held in
goods, a leave to marry fixed at the customary sum, a match list that shrank with no word why, a patron who married you over a dinner
to the person you had courted for three years, and a suit for the head's own hand that lapsed in the chronicle unseen.

- **The dowry is set by the match** (`CourtshipSystem.DowryParts`): custom's least (6), the rank of the two houses (3 a step each),
  the coin in the bride's house's treasury (1 for each 20, to 15), the worlds that pay it (2 each, to 8) and the groom's own standing
  (his career rank and renown, to 10, and 4 more for the head of a house). The parts add up to it, held between 6 and 60; goods in
  store never count. Two suitors ask two sums, and the terms say how the sum is made. The dowry is reckoned at the wedding, from the
  treasury as it is then.
- **No dowry offered** for a bride of yours costs 16 of her family's yes with an equal house, 4 more for each step their house stands
  above yours and 4 less for each below, between 6 and 28.
- **Leave to marry** is given with the customary dowry, with none or with a rich one, as a courtship's own terms are (the answers
  `give`, `give_none`, `give_rich`, then `wait` and `forbid`).
- **Too close in blood.** Nobody weds a parent or child, a brother or sister, a grandparent or grandchild, an aunt or uncle, a niece or
  nephew or a first cousin: anyone who shares an ancestor within two generations (`DynastySystem.AreKin`). Kin of a start whose parents
  are not on record count as children of one family when the start binds them by blood (`World.StartBlood`), so the Circling Heir's
  aunt is not offered her nephew. The rule holds on the match list, for a proposal, for the other houses' matches and for the match a
  year's event brings you.
- **Who is not on the match list** is said under it, the most first: "wed already", "promised to another", "too young to be promised
  (from 6)", "of a house at war with yours", "of a house in blood with yours", "too close in blood", "too far apart in years",
  "fostered away" and "courted already", each with how many it shuts out.
- **A rival's suit** says whose suit it stands against and how that figure is made, from figures the page shows: "His suit stands at
  33 against Dorn's 32, which is half of Fenna's favour (38) and the family's yes (26) together."
- **The patron speaks**: where you are courting someone, the patron's match stands aside (the `courted` mark on a role), and a report
  of its own offers to have the patron speak for your suit, or to win it yourself.
- **Suitors**: a suit for the head's own hand is a question in the reports and under Dynasty, Marriages, and an alert besides, which
  says when it is withdrawn if left unanswered. The head of the suitor's house asks for it; a second asking while the first stands is
  refused ("your suit is already before them").

Checked in `tests/R1PeopleITests.cs`.

## People and marriage, round 2 (2026-12-06)

The persona playtest's second round (brief M) found a dowry that was three figures between the offer and the chronicle, a match
made with no confirm, a rival for a hand already won, a wedding "remembered" in its eleventh year, and answers that said what they
did not do.

- **One dowry figure** (M-01). A suit's customary dowry is set the day the match is first offered and kept on it
  (`Courtship.DowrySum`, `CourtshipSystem.SetDowry`, `SuitDowry`); the suit box, the terms, the payment and the chronicle all read
  it. `CourtshipSystem.DowryPays` is the one reckoning of what would pass: the bride's own share of her purse, her family's purse,
  then the treasury, never more than is due. An offer the other house cannot meet says so before it is taken ("House Severin can
  raise 1,400 of it now").
- **A confirm before a match is made** (M-17), as taking a client has: the dowry, what the other house will think of you while the
  marriage stands, the children's house and the heir.
- **No rival for a hand already won** (M-10): a wedding lets go every suit's rival mark on the two who wed, and "A Rival for the
  Hand" asks that the one courted is unwed. A rival of your own blood is named by the tie, "your sister Rhea" (`{role.who}`).
- **The wedding remembered** (M-14) in the tenth year of the marriage and every fifth after (`CourtshipSystem.RoundYear`), saying how
  many (`{years:wedding_years}`). The answer only a cold marriage may give says so when it is locked.
- **Each answer buys something of its own** (M-13): "Go away together" warms the marriage and wins 10 of the spouse's regard. A chip
  never promises more than can move: "−7 strain, all you have" (`ChoiceStakes.Capped`). A good is held the same way: "exotics 0, none
  to take" of a choice that would take two the house does not hold (`ChoiceStakes.GoodSays`; round 4, the newcomer, I11).
- **A wedding's chip names both** (M-09): "Hadrian Orme weds Adria Cask", not "Weds".
- **Glad or hurt has a chip** (M-19). A marriage's warmth has a chip with the spouse's face in a choice and in its result ("Kael
  Rourke +6 warmth"), and what one of the house thinks of another has one too ("−6 regard of Tarquin Serval", kind `regard_of:`).
  A test reads every courtship and kin answer that says someone is glad, hurt or the worse for it, and finds that person's chip.
- **The You window** (M-18): a wife who is also the heir is one plate, "Wife and heir" ("your wife, and your heir until a child is
  born"); "Marked as: wed" reads "married to Elara".

Checked in `tests/R2PeopleMTests.cs`.

## The suit as a scene (round 3, the family)

The persona loop's third round asked for the proposal and its answer to read "as a scene with a speaking person, drawing on what the
courtship did", and for the wedding to remember the courtship.

- **The suit keeps its acts** (`Courtship.Acts`): each year's act, the year it was done, and which of its tellings the chronicle
  used ("gift:12:2", the star charts in a cedar case). An undercut of a rival keeps whether it was traced. A save from before has none,
  and reads as it did.
- **The asking** (`SuitScenes.Asking`): the confirm before a match opens on the one who answers (the other house's head, or the one
  courted where they head their own house), where they hear it, and what they say: the years of the suit, the two things it did they
  remember best ("the evenings in the long gallery", "the plate, and the letter in your own hand", "the afternoon you spent in my
  study"), and how they come to it ("Valeria made up her mind some time ago. I am only the last to be asked."; a traced undercut is
  not forgotten). A suit another house brought has its envoy: "Marcus Lucent has come in person for the answer." The terms follow.
- **The answer** (`SuitScenes.Answered`): said in the chronicle, in the third person, before the wedding line or after the refusal
  ("“Not on these terms,” Marcus Lucent said, and had the door held."), and shown in the outcome box when the match is put.
- **A head's own yes** (round 4, the family player: "It is a good match for both houses. I have known worse reasons" from two heads
  in two years, and "“Then we are agreed,” ... and sent for ..." both times): where the head agrees a match for one of the house, the
  close of the asking and the yes in the chronicle are coloured by the head. One who thinks −20 of you or worse says so and agrees
  ("I will not pretend to like your house. I like the match, which is a different thing."); houses already joined by a living
  marriage say so; else the first of the head's nature that speaks: greedy, ambitious, proud or arrogant, honourable or just or honest,
  kind or generous or forgiving, paranoid or a schemer or deceitful, cruel or ruthless or vengeful, calm or patient ("“Done,” Maren
  Oriel said, and did not call for wine."). A head with none of them says one of two plain lines, by a hash of the suit.
- **The day** (`SuitScenes.OnTheDay`, `MomentWords.OnTheDay`): the wedding card has the one married speaking of the thing the suit
  did that they kept, or of the Academy year the two shared: "“I have kept every one of your letters,” Valeria says on the day. “You
  are not to read them again.”" The wedding's fact keeps the acts and the rival (`courted:A:B` is "since|suitor|promised|acts|rival").

Checked in `tests/R3FamilyTests.cs`.

## Evenings (2026-12-23)

The price trend's story buyer asked for "courtship and marriage as written scenes" and for people who "answer back, and quote it later".
Time together (a courtship of your own) and tending your marriage each open a scene at once: a question of the kind `evening`
(src/Core/Presentation/Evenings.cs, the words in Evenings.Text.cs), which waits until the year ends.

- **Thirty-six scenes**: four courting and eight married for each of three tempers, warm, sharp and quiet, read from the person's nature
  traits (`TemperOf`). Nobody has the same evening twice; when a person's four are had, the act goes back to being the act alone.
- **Three things to say.** They answer it, and the chronicle keeps the answer. Each is worth −1 to 2 to them: 3 of favour or warmth, and 2 of
  regard, for each point. The report says what they are like, and not which reply is worth what.
- **They bring it up again.** The next evening with them opens on what you last said, in their words.
- Every third year of a marriage made in play, your husband or wife comes to you unasked.
- **Evenings with your own** (2026-12-24; src/Core/Presentation/Evenings.Own.cs): thirty more scenes, with a brother or sister (7), a grown child
  (7), a parent (5), a friend (6: regard 30 or a sworn bond) and a rival of another house (5: regard −20 or worse, and no war between you).
  "Spend an evening together" on their page asks for one, one a year, free. When there has been none for two years, one of your own
  comes to you unasked. Each point of a reply's worth is 3 of regard. Nobody hears a scene twice, whoever it was with.
- Only between grown people (18 and over). Kept in world flags (`evening:person:scene:reply:year`), so a save and an undo carry it. No dice.
