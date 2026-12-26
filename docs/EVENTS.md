# The four sets of new events: war, votes, family and chance

The owner asked: "Let's make some events for war, voting, family events, and random interactions." Four authors wrote one
set each, from one brief, and the four were merged on the branch `ev-build`; two rounds of review followed (below). That is 65 new reports, all of them news of
something that happened in the game: a battle, a peace, a count of votes, a birth, an illness, an evening where you met
someone. Each names the people in it by role and asks you to decide something that changes what you care about.

| Set | What it is about | Reports | Events and text | Tests | Design doc |
|---|---|---|---|---|---|
| War | The people a war is fought by: officers who dared or ran, a young relative who wants to go, may be hurt and comes home, a prisoner, an enemy who asks to talk, deserters, a sack beyond the rim, and what the peace asks of you | 15 | `content/events/war_front.json`, `content/text/war_front.json` | `tests/WarEventsTests.cs` | [docs/events/war.md](events/war.md) |
| Votes | The Senate's votes and the elections, before, during and after. The floor's reports in either era, the ladder's and the consuls' in the Republic | 17 | `content/events/votes.json`, `content/text/votes.json` | `tests/VoteEventsTests.cs` | [docs/events/votes.md](events/votes.md) |
| Family | The life of your own family, each of them a person with a mind of their own: births, children, the spouse, illness, old age, the will | 16 | `content/events/kin.json`, `content/text/kin.json` | `tests/KinEventsTests.cs` | [docs/events/family.md](events/family.md) |
| Chance | "Random interactions": the people of the Reach crossing your path, bound by who they are, at a low weight and repeatable | 17 | `content/events/encounters.json`, `content/text/encounters.json` | `tests/EncounterEventsTests.cs` | [docs/events/chance.md](events/chance.md) |

Each design doc says, for every report, when it fires, what each choice does, every number and why, what was cut, and what
was added to Core. This page is the index.

## The year's story (2026-12-06)

The persona playtest, round 1, area B: all five players called the year in brief the best screen in the game, and its faults were
what was missing, what repeated, and what the moments said. Tests: `tests/R1StoryBTests.cs`. What the window does with it:
docs/WEB_CLIENT.md, "The year's story in the window".

### The brief tells the year

Beside the news the house was told, the brief reads its own sources (`YearInBrief.Sources`, in `YearInBrief.Story.cs`): **senate
votes** (every vote of the year: title, mover, the count, how the house voted, what its whips and purse did; the house's own
motions and those about it first and bold), **the count** (every office filled, the winners with their votes, where the last seat
went and who was first left out, with their place in the field; the consuls' count), **wars beyond** (a war of the Reach begun by
the Senate's vote, won, lost or bought off, and its terms) and **companies hired**. Levies raised or stood down are told with the
Act that did it, and the muster cap goes under Works and worlds, never of a house with no worlds. Another area that wants its own
lines adds a source to that list; each line's kind sorts it into its section.

### The real moments

Seven moments stand in front as cards, above a birth so the banner goes to them first (`YearMoments.Real.cs`): the consulship won by
the head or the heir (83, the two consuls on the card), the house's rank risen (83, with its arms, its gifts and the petition's
count), the head's own motion carried (82), the head's own wedding (82), the death of the head's chief enemy (82, in grey), and the
head's life ambition won (82). Nothing else was promoted: quiet by default. A war declared as the year turned is told once, in its
year. A war from a house within ten years of a peace with it is "The peace did not hold" (`PeaceHeldYears`), not a fresh "War
declared". One story's cards stand in the order it happened: a war won before the war that followed it.

### The moments' words

Every card has a why line, the figures under it, and a closing line (`MomentWords.cs`). The why comes from the cause the game knows:
the regard book's biggest reason (in the start's own words where the start wrote one: docs/CONTENT_GUIDE.md, section 7), the war's
cause, the vote. The closing line is drawn from a pool of six or more per kind, by how many of that kind the game has shown
(`Moment.Nth`), so it does not come again while the pool lasts. A victory names what was won before what it cost.

### The thread the game knows

A line about two people adds one shared fact where the game has one (`MomentWords.Thread`): a rival who sued for the same hand, an
election in the same count, the last verdict between their houses, an offer refused (a whip shown the door, a gift sent back, a
suit turned down) and a marriage that binds their houses. A refused gift or suit is noted in the regard book with the detail
`RegardBook.Refused`, and its line says "A gift sent back" or "A suit turned down"; a whip refused is read from the reports in which
a whip asks for the vote or a house sends a gift. Where an offer refused is the worst of what someone holds against you, the
grudge says it so ("Marcella Severin is the whip you refused in year 9."), and the war card does not say it twice.
`MomentWords.Praetor` says when a party to a matter in court is a sitting praetor. The thread is said under
weddings, war declared, the count, suits and verdicts; a moment about a matter in court never tells its own verdict back. Banners and
cards only: no new report.

### Paintings for the moments

Each kind that comes again has three paintings, chosen in turn so the same one never shows twice running (`SceneArt.Variants`). The
variants were first crops of other paintings; each is now a scene of its own, modelled by `tools/art/sets/scenes.py`.

Most of the paintings were colonnades. Five rooms that look out on space were painted for the persona loop's round 2 (N-15;
docs/ART_DIRECTION.md, "Rooms that look out on space") and stand among them: a peace opens on the treaty room over a planet's limb,
an act, an election and a rank lost on the Senate under its dome of stars, and the hall on a ringed world and the gallery on a moon
take a turn on the cards of a rank, a consul, an ambition and an enemy dead. On the Senate's, the peace's and the ambition's cards the
columns are fewer than half (`tests/R2InterfaceNTests.cs`).

### Reports that name their subject, and fewer repeats

- A report names what it is about with a fact token (`{fact:key|words}`; docs/CONTENT_GUIDE.md, "Facts"): the charge proved and
  against whom, the thing a kinsman had made, the motion the whip wants, the good cornered, the gas giant, the good that fell, the
  seated friend, who fears you. The suit's "What it concerns" says the matter.
- The Crash, A Word in the Dark, Wolves in the Lanes and The Dole are trimmed to one image each.
- The Whip and Another Hull from the Lists come in three versions. Suits from one house open in one of three ways and say the suits
  before ("It is the second suit between your houses; the first, in year 4, your house lost it."). Nobody of the house asks the head
  for a stake or a command within ten years of another of the house asking the same.
- A name given walks on through its list to one nobody living has (`NameCatalog.Free`), drawing no more dice; no stranger takes a
  house's surname, and no captain for hire bears one. The Reach's lists are longer for it.
- The naming of a child, the wedding at one table, the marriage of two minds and an evening at home end in the voice they were
  written in.

## The year's story, round 2: moments and ambitions (2026-12-06)

The persona playtest, round 2, area B. Tests: `tests/R2StoryBTests.cs`.

- **Deaths that change your world.** The Emperor, a sitting consul or the leader of your bench dying is a card that year
  (`YearMoments.People.cs`, Fallen): the dead in grey, who leads their house now, and one line from what each thought of you. An
  heir of the dead's own name is named by what they were to the dead ("His son, Varro Quill, leads House Quill now", "Nor does
  his son"; "his kinsman" where the record has no nearer word), so the dead does not seem to follow himself (round 4, newcomer B5;
  `YearMoments.Heir`). Every
  death beyond the house, and every slight given or taken in the year, is a line under a new section, **The people**
  (`YearInBrief.People.cs`). The reason between you is kept as they die, since the regard book lets the notes of the dead go.
- **Told once, in its year.** Deaths, successions and the deeds of a life are dated with the year they are written under
  (`World.YearOfRecord`), so a death as the year turns is told once. A new head of a house is chosen before the next year opens
  (`HeadSystem.Succeed`). The year's cards keep the order their deeds happened (`YearMoments.InDeedOrder`).
- **Reasons in words.** The reason someone acts against you is a deed in words, never a figure (`Reasons.Sentence`, `IllOfYou`,
  the battle window's line about the enemy commander). Reports name their subject with new facts (`tie`, `charge_small`,
  `charge_grave`, `besieged`, `steward`, `fallen_house`, `act_fell`, `enemy_dead`, `venture_how`, `crash_ours`; the whip's motion
  by `@whip`).
- **No report twice in a life.** A report that comes again takes a version this head has not read; the chronicle never writes the
  same paragraph twice (`EventEngine.Again`); a second host is told as a second host.
- **The Reach's past on its clock.** One report of the past every five to seven years in every start, the Clause of the Answer
  owed after the first (`Lore.Tick`, `Lore.Bias` in `Director.WeightOf`). A standing law says when the courts last read it.
- **Your story so far** keeps the whole life, newest first, and opens on the turning points when it is long (`YourStory`). The
  chronicle's Notable filter matches whole words and leaves out a fleet's stance (`ChronicleNotable`).
- **Ambitions.** Each has a "you" form (`OwnAim.Wants`). The Senate's ladder is said once, in plain words. "Command a Fleet" asks
  for a squadron of four hulls, a command in the Reach's service, or a battle won in command. A start keeps its own ambition unless
  the player chooses another; a background only leans. An ambition is won once (`OwnAim.WonIn`): it is told that year and stays
  won. From then the You window offers three more, suited to what is held (`OwnAim.Offered`, the "later" list in
  `content/traits/traits.json`), with the alert "Choose what you want next". The consul's card counts the years sat. Before the purse
  and a great love, a head who has had the rest is offered Hold Six Worlds (once three are held) and Win a War (a war with a house of
  the Reach, ended from the year the head set out after it, that went the house's way by `WarLedger.Outcome`; the veteran's playtest,
  D10). The two ambitions of the purse count a fortune made, not what was taken from the treasury (docs/MONEY.md). No start
  opens with its head's ambition already won: a start whose head would have one of the first ambitions won as the game begins
  gives one of the later ones instead (the Old Lion, head of the house that leads his bench, wants the consulship; the Python
  validator allows a later ambition for a start's protagonist only).
- **A Saga's Turning** counts the house's own wars and battles from the war ledger, as the Wars tab does (`Epilogue.Wars`). It
  counts only the house's own deeds (knives only if bought), and runs one life from its first rank to the highest seat held.

## Quiet by default: one report a year unasked (2026-12-05)

The year deals one report by itself (`TurnController.ReportsAYear`), not three; the reports that answer the head's own acts
(moments in the year, below) come as the acts are done. Everything else a year holds is told in the windows, the alerts, the
corner notices and the chronicle (docs/WEB_CLIENT.md, "Quiet by default"). Measured with `events --scenario all --years 20
--seeds 3`: 561 reports shown over the 480 game-years (was 1,521), 98.0 in a hundred of them different (was 94.1), none back
within its waiting time, and no misfire. Tests that read the content of reports over many years keep three a year
(`briefingBudget: 3`): they test the reports, not the pace.

## The big moments (2026-12-05)

The players' wish 1: an attempt on a wife, a murder that succeeded or was traced, a friend's death, a rank won, an election, a
verdict and a war won or lost all passed as one line in a chronicle of sixty. Each is now a moment of the year with faces
(`Core/Presentation/YearMoments.Big.cs`, beside the deaths, births and weddings of `YearMoments.cs`), read as the next year
opens from what the year recorded. Quiet by default: only the gravest are cards (weight `CardAt`, 82, or more); the rest are
lines of the year in brief, grave by their weight when the news is ill, and the greatest moment of the year, card or not, stands
at the head of the brief as its banner (`YearInBrief.Greatest`; docs/WEB_CLIENT.md, "After End Year").

| Moment | Read from | Weight | Card |
|---|---|---|---|
| A knife at the head that missed ("An attempt on your life") | `World.Knives`, written by `Knives.Note` where a knife is sent (`AssassinateCommand`, a feud's knife) | 87 | yes |
| A knife at the wife, the heir, a child, a parent or a sibling that missed | the same | 86 | yes |
| The head's own knife that killed: the dead, the widow, the new head, "you · gave the order"; traced ("Blood") or not | the same | 85 | yes |
| The head's own knife that missed, and was traced home | the same | 83 | yes |
| A world taken in the year (2026-12-24): what it was, who took it for you, and whose it had been, several worlds in one card (`MomentWords.WorldWonWhy`) | the year's record of what the house holds | 86 | yes |
| The aim the start set the house, met: in the start's own words, with the place and the people it opened on (`MomentWords.StartAimWhy`), and the family beside the head | `Goals.Start` | as an aim met | yes |
| A war of the house that was fought, ended: won, lost or neither, with its whole account (battles, hulls, worlds, score, cost) | `PastWars`, `WarLedger.Over` | 83 | yes |
| A rank won | the house's rank as each year opened | 79 | no |
| The head elected; not elected; one of the main line elected | `World.Counts` | 77, 69, 65 | no |
| An old friend dead (eight years and more), with how long | the head's life (`Deed.About`) | 76 | no |
| The head or one of the main line convicted; one of the house convicted; let go; a charge lapsed | `Indictments` (`HeardTurn`) | 75, 73, 62, 71 and 67, 57 | no |
| A suit ruled or settled; a charge the house brought proved | `Judgments` | 63, 61 | no |
| A knife at one of the house beyond the main line that missed | `World.Knives` | 59 | no |
| A war never fought, ended | `PastWars` | 52 | no |

A death by a knife in the house stays the death's own card and says whose knife it was ("The trail leads to Drusus Harrow of
House Harrow.") or that nothing is proven. Each moment is said once in the brief: its line joins the line the house was already
told (the alert of an attempt, the count, the verdict, the war's end, which is now told as good news or ill by how it went) and
is added only where there was none. A war is won by the worlds it gained over those it lost, or, those even, by the score
(`WarLedger.Outcome`). Tests: `tests/WishMomentsFTests.cs`.

## Fewer repeats (2026-12-05)

The persona playtest's wish 7 (docs/PERSONA_PLAYTEST.md, S3 and S7): "a lawsuit every single year; the same suitor three times;
reports that repeat", and "name every thing an event is about" (bug A4, which did most of it). The events audit and the soak now
count what a player meets again (`src/Tools/Repeats.cs`, the "Repeats" section of each; docs/TOOLS.md): the suits that name the
player's house, the suitors who ask a hand of it, the reports raised by something that happened that name nothing of it, and the
chronicle's lines and the alerts said again word for word, figures aside, within five years.

What was done:

- **Suits**: after a suit that names the house the bench draws it into no other for five years, and then over a matter it was
  not at law over lately with anybody (docs/LADDER.md, "How often the bench draws the house in"). The courts panel says when.
- **Suitors**: a suitor refused one hand asks for no other of the house for ten years; refused the same hand twice, he never asks
  for it again, and his second asking says so (docs/MARRIAGE.md, "Other ways it ends").
- **Lines said again say so, and how often**: the bench left empty ("again last year, the third year running"), the Senate seat
  left empty ("has still not been seen in the Senate: six years now"), the household unpaid ("again, the second year running"),
  a relative's ask ("again: the second time of asking"), a house given no day in the Senate ("again this year, the second time"),
  a house that petitions again for a rank ("again, the second time of asking"), office business left to the clerks ("again last
  year, the second year running"), a patron who takes the same junior up again ("again, the second time"), an elder who sits the
  same two down again ("again, the third time"). A relative whose want is thwarted is told so once, and then not again for six
  years ("still wants a fortune of his own, 16 years now"), though the report may come between. A relative who buys more of a company they hold
  already is not news: the chronicle says when they buy into one, and their card what they did last. The muster cap is told again
  only when it has moved by a tenth, not every year the worlds grow a little.
- **What a report is about** (what remained of A4 by the audit's count): a new ruler beyond the rim, a host through the march, a
  world of the Reach taken and a white peace name the nation and what of it; the butcher's bill names the battle; a day with no
  hearing names who gave it; a rival's float names the company; the work of years names the skill. The ones left name their
  subject in their own words (the Hollow Crown, the Admiralty, the magistrates, the house's new name), or are rare.

The targets, and what was measured. The events audit is `events --scenario all --years 20 --seeds 3` (486 game-years); the soak is
`qa --scenario all --seeds 1` (584 game-years before, 597 after, as the games ran longer or shorter), whose randomised player gives commands as well as answers.

| | Target | Audit before | Audit after | Soak before | Soak after |
|---|---|---|---|---|---|
| Suits naming the house, a decade | 2 at the most | 3.3 | 1.3 | 3.5 | 1.1 |
| Years with one | 1 in 5 at the most | 33% | 13% | 35% | 11% |
| The same matter again within 5 years | none | 71 | 0 | 126 | 2 |
| The same suitor again (any hand) | none within 10 years, never a third time | 4 | 0 | 7 | 6, none within 10 years, none a third time |
| Reports raised by a happening that name nothing of it | only those that name it in words | 88 | 45 | not counted | 86 of 403 |
| Chronicle lines said again word for word within 5 years | under 5% | 11.6% | 3.8% | 10.3% | 4.8% |
| Alerts said again word for word within 5 years | under 5% | 9.6% | 3.5% | 6.3% | 4.3% |
| The same report to the same head within 5 years | as the waiting times allow | 1 | 3 | 1 | 2 |

What is left, and why it stays: the warning of each election ("The magistrates are elected at the end of year 14. You may stand
for quaestor.") comes once a count, and reads the same when nothing has changed but the year; a relative falling ill and getting
well again; a skill line whose figure differs ("able in economics now (3)", then "(4)"), which the count reads as one because it
sets figures aside; a war declared on the house again within five years, which its waiting time allows. In the soak the
chronicle's repeats stood at 6.0% after the first pass, over the target, and came to 4.8% once the patron, the elder, the clerks
and the thwarted want said again that it was again; its suitors who came back (6) each came more than ten years on, and none a
third time. The soak's two suits over the same matter again stay: where no other matter is open between the two houses, the
bench takes one lately heard rather than leave the quarrel unheard. Suits
between two other houses are not rested (one house of the Reach was named in 9.5 a decade at the most): the player reads them only
from the bench. `tests/WishRepeatsETests.cs` holds each rule.

## The deck as a whole: waiting times, once a person, two answers, versions, moments (2026-11-28)

The review against Steam (docs/STEAM_REVIEW.md, row 3) found reports that fire for the wrong person and come back too often: a
68-year-old Admiral offered *The Empty Command* in year 1 and again, word for word, in year 2; *Not Seen in the Senate* eleven
times in a 54-year game; 133 reports answered and only 79 of them different. This is what changed in the engine and in the deck,
and how it was measured (`events`, docs/TOOLS.md, "A tool of our own: the events audit").

### Waiting times

- **A repeatable card waits before it comes again to the same head of the house**: its `"cooldown"` in years, or 10 when its
  event names none (`EventDef.DefaultCooldown`, measured below: 9 and 10 were tried). After its second coming it waits twice
  that, after its third three times, and so on (`EventEngine.WaitAfter`), so a card that is always eligible does not come back
  every decade of a long life. A card that is not repeatable comes once in a game, as before.
- **Counted per head.** The record is `World.Cards`, keyed by event and head: the year the card last came, how often, and in
  which version of its words. A new head has met none of them and may meet each again. A save keeps the record; a save from
  before it loads with none, as if no card had come yet (`EventCardsTests`).
- **New, or news, before old.** While a card the house has not had (under any head), or news of something that happened this year
  or last, can come, the year's reports are drawn from those; a card the house has had comes again only in a year with nothing
  new to tell, and then alone (`EventEngine.SelectBriefing`, `Director.HadByTheHouse`). Late in a long game a year may bring two
  reports, or one, where it brought three that had all come before. Among the cards that may come, the Director divides a card's
  weight by one more than the times it has come to the house (news), or by the square of that (any other card).
- Cards that name their own wait: *The Wedding* and *The Naming of a Child* (0, and once for each person: below), *A Motion Against
  the House* (2: each censure moved against the house is answered).

### Once for each person

A role may say `"once": true`: it binds each person at most once for that event, ever (`RoleDef.Once`; the record is
`World.CardsMet`, event, part and person, with the year). A life event about one person's milestone is one: *The Naming of a Child*
(the child), *The Wedding* (the spouse), *A Grandchild Is Born* (the grandchild).

### Two answers open

- **A card is drawn only when at least two of its answers are open** to the head: requirements met, and the pools an answer costs
  there to pay as the year's pools stand (`EventEngine.OpenAnswers`, in `GatherEligible`). An event with a single answer is refused
  by both validators. Answers later in the year can still close one (money or influence spent): that is the player's own doing,
  and the locked answer says so.
- **The check**: `EventMomentsTests.EveryStart_DrawsNoCardWithOneAnswerOpen_AndNoneBackWithinItsWait` plays every start ten years
  and fails if any card is drawn with fewer than two answers open, or comes back within its wait; the events audit counts the
  cards held back at the draw and the cards a stand-in found with one answer open.
- **The deck.** A card whose only open answer was the plain one, with the others for a trait, would now never come to a head without
  the trait. Where an answer anyone could give was gated on a trait (to refuse, to defer, to confess, to yield, to own it, to
  govern or rule by the law, to make peace at the table, to face a coalition down at its price, to answer a censure from the
  floor, to dismiss a whisper, to stay unsworn at its price), it is open to anyone now; the dark and the clever answers keep their
  traits. Where the second answer is skill, it can be had by the skill as well as the trait: the diplomat's (diplomacy 2), the
  orator's (oratory or charisma 2), the eclipsing commander's (tactics 3), the consolidating treasurer's (administration 3), the
  schemer among claimants (intrigue 2), the delegating officer (rank 2). An ask the house can only answer with money comes to a
  house that has it: *The In-Laws Ask a Favour* (1,500 credits), *A Secret for Sale* (400).
- **The event window.** A locked answer, clicked, flashes the line under it that says what it needs, and a reader is told the same
  (`EventWindow.razor`; `tools/browser/locked.js`).

### Versions of the words

A text entry may carry `"versions"`: other bodies, each with its own title and choice words if it likes (`EventText.Versions`).
The engine draws one each time the card comes, by the world's dice, never the one it last came in (`FiredEvent.Version`); a save
made in the middle of the year keeps the version each report was drawn in. Written for the four cards the review named:
*Not Seen in the Senate* (`content/text/ladder.json`), *Shares of Their Own* (`wealth.json`; now *Shares of {kin}'s Own*, with
its words to the player as "you" and no "they" for a named relative), *The Leader's Table* (`situations.json`) and *The Empty
Command* (`career_progression.en.json`). Each has three versions now, with their own titles and answers.

A rule may name the version instead of the dice: a world counter `card_version:<event id>` (`EventEngine.VersionKey`), set before
the card is drawn, picks that version while it is in range. The court's commission uses it so that each place on the court's ladder is
its own scene (`content/text/imperial_court.en.json`: the council's letter, *The Seals of Office*, *A Voice in the Chamber*, *The
Chair at the Right Hand*), where it came as one letter four times with the office swapped (the persona loop, round 3).

### Moments in the year: the wedding and the naming

The year in brief told a marriage and a birth as done, and only afterwards came the cards asking how the wedding and the naming
should go. A match agreed in the year had its wedding card as the next year opened, and up to two years late. The fix is in the
engine, because the cards were right and the timing was not:

1. **A marriage made in the year is made then.** A match an answer agrees (`addBond` marriage) is written into the record at once,
   with its mark, instead of at the year's turn (`AddBondEffect` calls `CourtshipSystem.Sync`); a match agreed by a command already
   was (`CourtshipSystem.Wed`).
2. **A report about a moment of the year comes with the moment.** An event that says `"moment": true` is drawn at once into the
   year's reports when the head's own act in the year (a command, or an answer) raises a world flag its conditions read
   (`TurnController.AfterAct`, `EventEngine.DrawMoment`, told by `CommandExecutor.Executed`). *The Wedding* is one: it comes the
   moment the match is agreed, in the year of the marriage, and the next year's brief tells the marriage after it.
3. **A moment at the turn of the year is told with its card.** A birth happens as the year turns, and its naming is drawn as the
   next year opens, with the birth. The year in brief's line for a birth or a marriage whose own card (a role marked once) came
   as the year opened says so: "A child is born to your house: ... “The Naming of a Child” is among this year's reports."
   (`YearInBrief.WithItsCard`). So the brief never tells a moment as done before the card that is the moment.
4. Once for each person, so the wedding and the naming never come twice for one spouse or one child.

### Conditions from the real state of the game

Four conditions were added (docs/CONTENT_GUIDE.md): `office` (the role holds an office: `sovereign` is the head of the house on
the throne, or in the Republic of the house that holds the chair; `head` the head of their house; `consul`, `magistrate`,
`commander`, or an office or rung by id), `ventures`, `topRank` (on the top rung of their own ladder) and `origin` (an old name or
a new one).

| The misfire the review found | The fix |
|---|---|
| A 68-year-old Admiral offered *The Empty Command* in year 1 and again in year 2 | Lieutenant to Captain, 40 or under, in no office of the Reach, and the house at war; a 10-year wait; three versions |
| A 17-year-old Ensign with no ships told "another commission lands on your desk, more hulls" (*The Fleet Grows*) | A house with 3 hulls or more, a head of Commander's rank or more and 21 or older; the rival bound to the head of a house. *The Treasury Tightens* likewise: rank 2 and 21 |
| Last year's fellow cadet shown as the sovereign, "the most powerful person alive" (*The Emperor's Eye*) | The sovereign binds by `office`: the head of the house on the throne. So do *The Crown's Due* and *The Crown's Eye*, which bound anyone of higher rank |
| The New Man asked to honour "paper your grandfather signed" (*The Old Paper*) | Not for a new name (`new_name`); a plain refusal open to anyone |
| A Fleet Admiral whose ambition is "Earn a command" | `AmbitionSystem.Outgrow` (docs/AMBITIONS.md, "Outgrown") |
| The wedding and the naming after the brief told them | Moments in the year, above |
| At least 5 of the 43 reports of a first hour with one answer open, and a locked answer that did nothing | Two answers open, above |

The sweep for the same kinds: *The Act Carries*, *The Act Falls*, *The Comet*, *The Exiles*, *The Commons March*, *The Merchants'
Delegation*, *The Magistrates' Find*, *The Commons' Feast*, *The Merchants' Gift* and *The Old Blood's Invitation* speak of the
house's worlds and now require one; *Dry Tanks* and *The Officers' Toast* speak of its fleet and require hulls; *The Crash* comes
to a house with holdings; every role named for the head of a house binds the head (`rival_house` in four coalition cards,
`coalition_head`, the grandee of *The Old Blood* and of *A Great Merchant's Venture*, who is also of an old name in the first);
twelve cards whose answer is a step up the ladder (*The First Command*, *The Test*, *The Admiral's Shadow*, *The Governor's Seat*,
*The Policy Fight*, *The High Treasury*, *The First Case*, *The Great Trial*, *The Praetor's Robe*, *The Crossroads*, *The Teacher,
Outgrown*, *Mentioned in Dispatches*) no longer come to one at the top, and the "first" cards only to the first rungs.

### Measured

`events --scenario all --years 20 --seeds 3`, and the same at 54 years (the length of the review's game), on the code before this
work (`c7ac572`, with the audit tool added and measured against a ten-year wait it did not have) and after. The stand-in answers
every report; "different of answered" is the different events among those answered in one game, summed over the games.

| Start | 20 years: different of answered, before → after | Back within the wait | Misfires | One answer open | 54 years: different of answered, before → after | Reports a game, before → after |
|---|---|---|---|---|---|---|
| The Academy | 81.5% → 96.3% | 32 → 0 | 33 → 0 | 25 → 0 | 58.6% → 85.1% | 174 → 127 |
| The Circling Heir | 80.6% → 96.2% | 30 → 0 | 26 → 0 | 11 → 0 | 54.7% → 85.7% | 162 → 133 |
| The Fallen House | 78.9% → 95.0% | 29 → 0 | 30 → 0 | 19 → 0 | 57.4% → 79.9% | 162 → 139 |
| The Imperial Court | 76.7% → 97.8% | 31 → 0 | 36 → 1 | 11 → 0 | 54.5% → 81.6% | 162 → 123 |
| The Lyceum | 81.0% → 98.6% | 25 → 0 | 45 → 0 | 9 → 0 | 57.3% → 90.0% | 174 → 127 |
| The New Man | 75.0% → 97.8% | 31 → 0 | 42 → 0 | 18 → 0 | 58.4% → 80.2% | 162 → 129 |
| The Old Lion | 77.2% → 96.1% | 22 → 0 | 28 → 0 | 11 → 0 | 52.7% → 80.9% | 162 → 136 |
| The Risen Officer | 76.7% → 97.8% | 30 → 0 | 37 → 1 | 21 → 0 | 54.6% → 84.9% | 152 → 106 |
| All | 78.6% → 97.0% | 230 → 0 | 277 → 2 | 125 → 0 | 56.1% → 83.4% | 164 → 128 |

- **The known misfires**: 237 over 20 years before (508 over 54), none after on either.
- **What is left**: two misfires over 20 years and three over 54, all one card: *A Great Khan* tells a house with no fleet to "see
  to your own fleets", and its words are to change with the rewrite of the text. *The Line Breaks*, about the battle that took the
  last hull, is right to speak of it and is not counted. Over 54 years the stand-in twice found *A Secret for Sale* with one answer
  open: two were open at the draw, and its own earlier answers that year had spent the money.
- **The price**: late in a long game a year with nothing new to tell brings fewer reports, 128 a game over 54 years where there were
  164. The first 20 years keep three a year (1,520 reports against 1,512).
- **How the wait was chosen**: 9 and 10 years were measured on the fixed deck before the last rule was added: 78.6% and 79.9% of 54
  years' answers were different. 10 was kept, and with "new, or news, before old" it gives 83.4%. Every head may meet a card
  again: a five-year memory across heads was tried and made no difference (79.8%).

## Answers the game waits on (2026-11-28)

The review against Steam (docs/STEAM_REVIEW.md, item 7) found that much of what the game waits on was only an alert: a house that asks
you to step down (to stand, or to leave it unanswered, is war), a suitor's offer, kin asking your leave to marry, a suit or a charge
awaiting a plea. Each is now a **question**, a report of the year that is not drawn from the deck but built from what the world holds,
with its deadline said plainly and the commands its window uses for answers. Core's `Questions.Of` (`src/Core/Presentation/Questions.cs`)
gathers them for the player's house; none at the Academy or once the line has ended.

| Kind (key) | What it is about | Answer by the end of | Left unanswered | Answers: the window's commands | Its window |
|---|---|---|---|---|---|
| ... Crosses the Line (`civil_war:`) | another house has marched on the capital | the year it opens (asked then and the year after) | the house stands aside, and is remembered for it | declare for the general, declare for the Senate (`CaesarCommand`), stand aside (no command) | Military, General |
| The Senate Recalls ... (`recall:`) | the Senate has ordered the house's general to lay down the command and come home | the recall's deadline | the Senate's officers take the command, and the house loses 6 legitimacy | come home or order them home, cross the line (`CaesarCommand`), crossing said before it is given | Military, General |
| ... Charges ..., Convicted in Command (`powerful:`) | a charge against one of the house who is among the powerful, before an answer is given; or a conviction that orders the command laid down | this year; or the year the court set | heard at the end of the year; or the court's officers take the command | stand trial, go into exile, cross the line; or lay the command down, cross the line (`AnswerChargeCommand`). Once trial is chosen, who pleads it is the `charge:` question, as for any charge; one who answers a charge as they think fit has no question | the Senate, the courts |
| ... Calls on the Pact (`pact:`) | the house in a defensive pact with yours is attacked (docs/MILITARY.md, "Pacts between houses") | the year after the attack | a refusal: the pact is broken, and its head thinks 30 worse of you | keep the pact and go to war, refuse the call (`PactCommand`) | Military |
| Agents of ... (`scheme:`) | another house's scheme against yours found out, with what it was after and, for a secret, which deed (docs/LIFE.md, "Agents as a menu") | the year after it was found | let lie | expose it in the Senate, buy the witness, answer in kind, let it be known you know (`SchemeCommand`) | the schemer's card |
| A Demand to Step Down (`seat:`) | a house asks you to give up a world or a province | the year after it was asked | taken for defiance: war | step down, stand and fight (`AnswerSeatDemandCommand`); buy them off, the praetor's court in the Republic, your bench (`AnswerDemandOtherwiseCommand`) | the world on the map |
| A Suit Against the House (`suit:`) | a suit another house has brought, and nobody of yours to plead it | the year it is heard | heard as it stands | send one of your two best pleaders, come to terms, counter-sue (`SuitCommand`) | the Senate's courts |
| A Charge Against ... (`charge:`) | a charge against you or one of your house, and nobody to answer it | the year it is heard | heard as it stands | send one of your two best pleaders, admit it (`ChargeCommand`) | the Senate's courts |
| A Hearing, An Appeal Before Your Bench (`bench:`) | the year's matter before your bench, as a judge | this year | it is noticed | the bench's own rulings (`DutyCommand`) | the Senate, your duties |
| A case titled by its kind ("A Broken Contract", "A Prize in Dispute"), The Works, The Accounts of Your Office (`office:`) | the year's business of your seat as praetor, aedile or quaestor | this year | the clerks close it, and it is noticed | the office's own choices (`LadderCommand`, decide) | the Senate, the ladder |
| A Suitor for ... (`suitor:`) | another house asks for your hand, or a relative's | the year the suit is withdrawn | withdrawn, and their head thinks the worse of you | accept on custom's terms, refuse (`SettleSuitCommand`) | Dynasty, Marriages (other terms) |
| ... Asks Your Leave to Marry (`leave:`) | one of your house asks your leave for a match of their own | the year they give it up | they give it up, and hold it against you | give your leave on custom's terms, ask them to wait (once), forbid it (`SettleSuitCommand`) | Dynasty, Marriages |
| ... Asks Something of You (`request:`) | what one of your house asks for their ambition | the year they take silence for a no | a no | grant it, not yet (once), say no (`AmbitionCommand`) | Dynasty, Ambitions |
| A Place in the Household, A Ward for the House (`door:`) | someone at the door | the year they look elsewhere | they look elsewhere | take them in, there is no place (`HouseholdCommand`) | House, Household |
| A Triumph Voted (`triumph:`) | the Senate has voted you a triumph | this year | taken as declined | come home for it, decline it and keep the fleet (`TriumphCommand`) | Military |
| The Senate Votes Peace (`peace:`) | a peace beyond the Reach waits on your answer; not asked in a year whose reports carry the deck's own report of it (`the_senate_votes_peace`), which asks the same | this year | your fleets keep the peace | come home, fight on (`AnswerPeaceCommand`) | Military, Beyond |
| A Venture Offered (`venture:`) | a house offers you one of its ventures | this year | the offer lapses | take it (`AcceptVentureOfferCommand`); let it pass (no command) | the Exchange, Ventures |

- **The deadline** is the last year the world lets it be answered, by the rule that ends it (`ProvinceSystem.Tick` for a demand, the
  courts' hearing for a suit or a charge, `CourtshipSystem.Tick` for a suitor and for kin asking leave, the ambitions' and the household's
  years for a request and a petition), and is said as "Answer by the end of the year" or "Answer by the end of year 34" (`Question.DueSays`).
- **Each answer is a command** with its own refusal, its chips (`StakeItem`s, the kinds a report's choice shows: what it costs in the year's
  pools and the treasury, legitimacy, a war, a wedding, a face for whoever thinks better or worse of you) and its tooltip in words.
  `TurnController.Answer` takes the answers as the world stands now and carries out the chosen one's command through the command bus, on the
  same context a window's command has, so the answer in the report and in the window are one act.
- **Kept apart from the deck.** `TurnController.Questions` holds them as `BriefingItem`s with their `Question`, apart from `Briefing`, the
  deck's reports, so nothing that draws, answers or counts the deck's cards (the events audit, the soak, the scripted runs, the tests of
  the deck) meets them, and none of the deck's rules (waiting times, two answers open) applies to them. Each stands in for its views as an
  event `question:<kind>` with its painting and its cast, so the outliner, the Office and the event window draw it as a report. They are
  gathered afresh each time they are asked for: one answered in its report stays, saying how; one answered another way, in its own window,
  leaves the list; the year's end clears them, and what still stands is asked again in the new year. `CourtProjection.Build` puts them in
  the year's list after the deck's reports (`BriefingCard.Waiting`, `Due`, `Lapse`, `Go`), and the alert for one opens its report.
- **Saves and undo.** A save made in the middle of the year keeps them in their order (`World.MidYear.Questions`): one still standing by
  its key, gathered again from the world on loading; one answered with its words and the answer given, for the thing it was about may be
  gone. The client's undo loads the year as it opened and does the acts again, an answer to a question found again by its key.
- **Not yet questions:** the year's charge of an office and a junior's
  post (the Senate's duties), a command asked of you by service, and an undeclared vote. Their alerts
  go to their windows as before.

**Measured.** Kept apart from the deck, the questions change nothing the tools read: the events audit (`events --scenario all --years 20
--seeds 3`) prints the same report to the line before and after (the one known misfire, *The Empty Command* (`the_field_promotion`); no card back within its
wait), and the soak (`qa --scenario all --seeds 2`) passes with no failures, its report the same to the line.

`tests/AnswersTests.cs` holds it: a demand to step down as a report with its deadline and the window's commands, answered by standing (war)
and said so for the rest of the year; one answered in its window leaving the list, and building the questions changing nothing in the
world; a suitor refused through the report surviving a save, a load and the undo's replay to the last character of the save; kin asking
leave, a suit and a charge with their answers, and the alert that opens the charge's report; a judge's hearing answered by the duty's own
command; and six starts played ten years, every
question plainly worded, not past its deadline, and every open answer a command that can be carried out.

### A family's turning points (2026-12-24)

One of the house gone over to another, one of them or you put out of office, an attempt on the family, a plot of yours come out: each is always a
scene in the reports of the year after (`FamilySystem.Turnings`; the reports carry `"moment": true`), at most one a year, and is not left to the
draw. A kinsman put out of office speaks of it the next time they come to you (`Recollection.Shame`).

### What a poor house can do (2026-12-24)

Six plays a house with little in the treasury can afford from its second year, and four reports on what comes of them (`content/events/poor.json`;
the strategy buyer asked for "three or four affordable plays"): a third share in a fitter's workshop, a crate that wants a seal, an old toll,
an escort for a wedding barge, what was said at other people's tables, the good silver. They ask for 1,200 credits or less in the treasury, weigh
26 against a common report's 5 to 8, and each happens once.

### They remember (2026-12-24)

An answer that moves somebody's opinion of the head by 10 or more, and that the chronicle writes a line about naming them, is kept with that
person (`Character.Recalls`, four at most; `src/Core/Presentation/Recollection.cs`). The next time they stand first in a report, two years on or
later, they bring it up: a line in their own voice, one of eight for kin or for others, for good or for ill, and under it what the chronicle
wrote, with its year. Each is brought up once. A plot's scenes and a written story's bring nothing up, since they already speak of the ones
before. A new report needs nothing for this but the `log` line it should have anyway, with the person's name in it.

### How you came here (2026-12-24)

Each of the eight open starts begins with three scenes before its first year (`content/prologue.json`, `PrologueCatalog`, `PrologueCommand`,
`PrologueStage.razor`): the day it went wrong or began, one from the years between, and the first day of the game with one question. The answer
is given back in a line or two by whoever is in the scene, does something small, sets the world flag `came:<answer>`, and adds its line to "How you
came here" on the You window. Skip, or Escape, leaves at once and does nothing. The tutorial has none, nor have the written stories (their first
chapter does this work), nor a character of your own. A script at the browser is not shown them unless it sets `praetoria.prologue` to "on".
Written for any name and either sex: the player is only ever "you". 70 to 125 words a scene.

### Lines for what comes back (2026-12-24)

What kin ask, how a slight is heard of, an admiral's signal and a request for leave to marry come back every few years, so each has a pool of
five to sixteen ways of saying it (`Questions.Told`). The pool is walked by the year from a place the saga chooses, so the same words do not come
back until the pool has gone by. A pool under five is too small for something that can happen every year.

### They answer (2026-12-24)

The person in a report answers back, and their face is set by what you said (`src/Core/Presentation/Replies.cs`; asked for in the price trend).
A text entry may carry `"replies"`, by choice: the words alone, or `{ "by": "castor", "mood": "warm", "says": "..." }`. `by` is `"none"` for somebody the report does not know by name, or a role of the
event (its first where none is named) and `mood` one of calm, warm, proud, stern; a version may carry its own. The words go through the same
tokens as the body. Every scene of a start's plot that has somebody in it should have them. For any other report, whoever's opinion of you the
answer moved by 3 or more says a line from the common pool, by their nature (proud, true, keen, hard, plain) and by how far it moved, and no
line is said twice in a saga. Where the answer moved nobody, nobody speaks: a reply to nothing is noise. The checker refuses a reply to a choice
the event does not have, or by a role it does not have.

### Before a war is ended (2026-12-24)

An answer that ends a war is asked about before it is given (`src/Core/Presentation/PeaceAsk.cs`): what the peace is, how the war stands, and
the siege it would lift with the years it had left. The buyers' complaint was a world a year from falling, lost to one key.

### How a plot ends (2026-12-24)
The strategy buyer asked for "a pop-up result for every plot the player orders". A scheme of the head's that ends (`SchemeSystem`) raises
`scheme_end` and `scheme_end:<how>` (`SchemeEnds`), and the next year opens on the scene of it, drawn as a moment of the year beside the year's
own reports: a friend won, a secret in a tin, a crate marked as lamp oil, a letter from a new under-cook, a story that has reached the barber, a
bill for eleven weeks at an inn, or the one it was set on at your door with your agent. Of several in one year the weightiest is told, a plot
traced first. Each of the eleven reports (`content/events/scheme_ends.json`) comes once in a game; after that the line in the year's news stands
alone. A knife has its own card. What the plot did is done by the time the scene comes: its choices are about how you live with it.

## A plot for each start (2026-12-23)

Every start tells a story of its own beside whatever the years bring (src/Core/Systems/StartPlot.cs): the Fallen House
(`fallen_truth.json`, from year 6), the Old Lion (`plot_old_lion.json`, from year 4), the Circling Heir (`plot_circling_heir.json`, from year 2),
the New Man (`plot_new_man.json`, "The Name Under the Paint", from year 2) the Risen Officer (`plot_risen_officer.json`, "The Third Hull", from year 2), and since 2026-12-24 the Academy (`plot_academy.json`,
"The Tessaly Problem", from year 3: the staff school's problem with no answer is the last fight of your father), the Lyceum
(`plot_institute.json`, "The Second Book", from year 3: a line on each cadet, and who bought them) and the Imperial Court
(`plot_imperial_court.json`, "The Washing", from year 2: your wife is the last of a proscribed house).

- Every scene is a `"moment": true` report, once a game, gated on the world flag `plot:<start>` and on the steps before it.
  At most one is dealt in two years, as the year opens, whatever else the year holds.
- A `sameHouse` condition keeps a relative at your table only while they are of your house. Waits are written with `eventFired` and `years`.
- The people a plot cannot begin without are spared illness and old age for nine years from its start. A deed or a battle may still
  take them, so each plot has a scene for the empty place: *The Book He Kept*, *The Empty Place*,
  *The Ink Still Wet*, *The Glass You Fill*, *In the Old Legate's Hand*, *A Line on a Dead Man*, *Left to You*, *How Old Was She*, *Nobody to Read It To*.
- Later scenes remember earlier answers: a version of the words for the flag the choice set (`"if"`, docs/CONTENT_GUIDE.md, "Versions"). In the
  Name Under the Paint the bank's head has heard what you did for the storekeeper, and the street has heard what you said in court.
- It is not a campaign (docs/CAMPAIGNS.md): nothing else in the saga is scripted.

## The people of the line (2026-12-24)

The buyers asked for a war "told through people: named captains and crew, and a scene for the dead", and for "a war that pays". Five reports
(`content/events/war_people.json`) follow a battle of the house's own: Perrin Lusk the cook, who laid a gun; Odile Marsh the purser, who writes
to the families; Renn the stoker, after a defeat; and a girl off the enemy's wreck, who comes back two years on. Each comes once in a saga. And
the winner of a battle between houses sells the wrecks: 100 credits for each hull sunk or scattered, at most twelve
(`FleetSystem.SalvagePerHull`), in the accounts as "Wrecks sold after the battle of …" and in the record as plunder.

## Family threads (2026-12-24)

The buyers asked for "a long family thread for every start" and "a personal scene every year that follows up an earlier answer". A start's own
plot fills every other year and ends about year fifteen; a character of your own had none. Seven threads of four scenes each run where there is
somebody to play them, two of them for a head alone (`src/Core/Systems/FamilyThread.cs`, `content/events/family_threads.json`):

| Thread | Who plays it | What it is about |
|---|---|---|
| Forty credits | a grown one of the blood, 18 to 48 | what they want forty credits for, and the bed at the top of the house |
| The ship in the garden | a child of the head's, 5 to 10 at its start | a ship made of two crates, its crew, and the board with its name |
| The viol | the one the head married, two years on | something they were told at seven, and what it was worth |
| The story of the flood | an old one of the house, 62 or more | a story told at every dinner, as the one who tells it forgets |
| The ship on the tide | the head, alone | a dead cruiser that nobody will sign for, the fuel in her, and the one who knew her |
| Nine keys | a friend of the house, not kin | a debt, a new coat, a key on the wrong nail. How the three are dealt with is counted (`keys_doubt`), and at two the friend sells the house (`the_door_was_open`); under it they were only waiting to see whether you would notice (`what_the_coat_cost`) |
| The light across the court | the head, alone | a stranger in a lit window, who writes on a slate |

- A scene is dealt as the year opens, from the third year (the sixth for the Old Lion), never in a year that has a scene of the start's plot, and
  not on the eve of a burial: one in two years while a plot is being told, one a year after it. At most two threads run at once.
- It comes beside the year's own reports, never in place of one, with dice of its own, so it moves nothing else. A thread the player had in a
  saga before waits until the ninth year, behind those they have not had.
- Each scene after a thread's first has a version of its words for each answer to the one before.
- The person is chosen without dice and marked (`thread_<id>`, not shown); nobody with a part in the start's plot is chosen. A thread belongs to the
  head it began under, and falls silent when either is gone. Written stories (docs/CAMPAIGNS.md) have none while they are being told.

## Great turns (2026-12-26)

The owner asked for "big story events unfolding. Doesn't have to be a set story per say just big events and twists". A great turn (`Systems/Upheaval.cs`,
`content/events/upheavals.json`) is something large that happens to the whole Reach, in three to five scenes a year or so apart, with a twist in the middle
of it. It is no written story: its people are heads of houses and kin already in the saga, and what is true under it is settled by the saga's own seed when
it begins, so the same turn has a different answer another time.

| Turn | What happens | What may be true |
|---|---|---|
| Signed, Nobody | Every crane stops for nine minutes. The notices on the walls are signed by Nobody | Nobody is one of your own; is paid for by the house that wants the rings shut; is a cook |
| Three people knew | Another house repeats a joke that you told to two people | One of the two wrote it down; or neither did |
| The fleet that was lost | Forty-one ships come home eighty years late | Your house sent them to die; the house of your best friend did; they are not the Seventh at all |
| A table long enough | Two enemies ask to make peace at your dinner | One of the two has paid for knives; or somebody whom nobody asked |
| Eleven plates of glass | A person with eleven photographs says that a sun will go | It will; or the one who is buying the land paid for the glass |

- **When.** From year 4 (6 in The Old Lion), one at a time, with three quiet years between two. Never beside a written story, in the Academy, or with a burial waiting. One that the player has not had in an earlier saga comes first.
- **What it takes the place of.** One of the year's ordinary reports. A family thread waits for it, for three years at the most (`FamilyThread.Overdue`).
- **The truth** is a world flag (`Upheaval.Truths`) that nobody is told. The scenes give fair clues to it (`{fact:up_sign}`), and the player can be wrong: to accuse the wrong one of your own is a story too.
- **What it leaves.** A world with nobody on it, its people on yours, a fleet eighty years out of date in your service, a war or a peace between two houses, a new head of a house, unrest or quiet in every dock. All of it is the state's own, by the effect `upheaval` (docs/CONTENT_GUIDE.md).
- **A start that cannot hold one** is not given it: Signed, Nobody needs a world with people on it, and Three people knew needs two grown kin.
- **Tests.** `UpheavalTests`: nine starts of 24 years, each truth played to its end three ways, and what the effects do.

Five paintings were made for it: `quiet-yard`, `lost-fleet`, `dark-table`, `ramp`, `white-noon` (tools/art/sets/scenes.py).

## No two openings alike (2026-12-23)

The strategy buyer of the price trend had "the same illness, the same suit" in three sagas of four. Measured over twelve seeds of five years:
two of the household's scenes (`something_between_you`, `one_who_stands_by_you`) opened eleven sagas in twelve.

- **What was seen is remembered.** The page keeps the reports of the first five years of the last three sagas in the browser
  (`praetoria.openings`) and gives them to the next as `World.SeenBefore`; the Director draws them at a twelfth of their weight in its
  first five years, and at two fifths where they are news.
- **Old feelings wait their while.** What someone has felt since before the saga began is said from a year between the second and the
  eighth, by the saga (`TableSystem.SetBefore`), and three years later where the player had such a scene last time. What you have done
  since is said at once, as it was. People in a start's own plot speak there while it runs.
- Over twelve sagas played one after another, the Old Lion's first years now hold 26 different reports where they held 19, the New
  Man's 26 for 18, and the Risen Officer's 29 for 19.

## No new verbs

None of the four sets added a condition or an effect verb. Everything is said with the verbs already in
`docs/CONTENT_GUIDE.md` and the parsers (`src/Core/Data/ConditionParser.cs`, `EffectParser.cs`). What a choice shows the player
changed in review: its chips now name an estate it moves ("the Commons +4"), the magistrates' trust, and a killing
(`src/Core/Presentation/ChoiceStakes.cs`); `docs/CONTENT_GUIDE.md` says so.

## What was added to Core

Small marks, so that a report can find the person in the news. Each is a flag cleared after a year or at the next moment of its
kind, in the pattern of the existing `Mark()` moments.

- **War** (`FleetSystem`, and one line each in `NationSystem.War.cs`, `NationSystem.Map.cs`, `NationSystem.cs`, `ServiceSystem.cs`,
  `NpcAi.cs`, `ProvinceSystem.cs`, `FamilySystem.cs`): `in_the_battle` on your house's officers in a battle, with `in_a_won_battle` or
  `in_a_lost_battle` by its result; `taken_prisoner`, `held_to_the_peace` and `on_parole` on a captain taken from a beaten line (a
  prisoner may not command, lead a levy or step up to a post); `enemy_bears_down` and `bears_down_on_us` when an enemy fleet will
  reach yours next year, and `ships_counted`/`ships_known` for a fleet whose ships were counted at a parley (it fights at 90%);
  `our_peace` when your house makes peace (news for two briefings); `sacked_beyond` on the head of a house whose fleet sacks a
  nation's world; `nation_war_over` when any war with a nation ends (news for two briefings), and, in round 2, `our_nation_war_over`
  when it was a war your house was in (`NationSystem.WasOurs`), which the reports of your own peace read; a battle lost, on the map or
  beyond it, may wound a relative at the front (`wounded_at_the_front`); a battle beyond the Reach marks your officers as one on the
  map does (`FleetSystem.MarkTheBattleAbroad`); `at_war_any` is refreshed when a war with a nation begins or ends; the war's people
  (`officer_owed`, `officer_wronged`, `at_the_front`, `blooded`, `wounded_at_the_front`) and `crews_reckoned` are struck out once the
  peace is old news.
- **Votes** (new `src/Core/Systems/VoteMarks.cs`, called from `SenateSystem`, `ElectionSystem` and `LadderSystem`): who moves a
  motion, who moves against you, who is undecided on yours, who voted each way on yours, the bench leader who saw your abstention,
  the head who took your purse, the houses an Act went against, who beat yours and who yours beat at the ladder's count.
  `bribe_out` is now cleared after a session, and `election_held` is marked. In review: `VoteMarks.Bargains` turns a vote given
  for a vote (`owes_you_a_vote`) into two favours owed and a promised vote (`promised_your_vote`) into one, which the Senate already
  keeps and judges at the count; `lost_at_the_count` on your relative who lost at the ladder; `dined_with_you` on a consul, who once
  in the term lets a motion of yours stand (`ElectionSystem`). Round 2: `standing_heard` on a relative whose candidacy you answered,
  struck by the ladder when they no longer stand; one pair of victor and loser live at a time at the ladder's count. The vote
  promises (2026-11-27, docs/events/votes.md "Promises"): a bargain is made as the choice is (`EventEngine.Resolve` calls
  `VoteMarks.Bargains`); a favour owed to your house is a vote for your motion (`WealthSystem.VotesFor`); the word given in *A Vote
  for a Vote* is a pledge; `their_house_owes_you_a_vote` (*A Favour Repaid*, *The Whip*, *A Friend at Another Table*) and
  `no_bargain_with_you` (a favour standing, or a broken word) are marked; `whip`, `lender` and `creditor` are outsiders' parts.
  The bought group (2026-11-28): `sold_your_vote` (*A Vote for a Vote*'s price, *A Bought Vote Called In*'s word, *The
  Whip*'s purse) makes a vote bought, declared for the buyer's motion and judged at its count (`VoteMarks.Sell`,
  `VotePledge.Paid`); `wants_your_vote` marks the houses whose motion your vote may be had on, read by those three reports.
  The pledge group (2026-11-28): `calling_in_favours` (*A Motion Against the House*) has every house that owes yours a favour
  declare against the motion against your house (`DealingsSystem.CallInAgainst`), open while `favours_to_call` stands;
  `debt_called_in` (*The Favor Called*) pays the debt with the debtor's house's vote where a motion needs it
  (`DealingsSystem.DebtPaid`). The office group (2026-11-28): `dined_with_you` is read on the consul, not the head of their
  house; `divided_the_year` (*Your Colleague, the Consul*) keeps the colleague off your motions for the term; `the_other_consul`
  and `other_consul_to_court`, written when a consul strikes your motion, open *The Veto Falls*' court, which makes that consul
  `a_friend_in_the_chair` who strikes the next motion against your house; `canvassed_every_door`, `canvassed_with_coin` (*The
  Canvass*) and `lost_with_grace` (*The Count Goes Against You*) are votes at the next count of the ladder; under emergency powers
  the ladder's count waits too (`ladder_election_owed`); the Reach's trust is written down from the first. The bench group
  (2026-11-28): `promised_to_stand` (*The Empty Seat on the Bench*) is your word to vote at the bench's next vote, judged at that
  count; `bench_fed` and `bench_whipped` (*The Leader's Table*) have your bench follow your vote one point more at the next count;
  a vote against your bench is remembered at the next count (`whip_remembered:`); `bringing_a_senator_over` (*The Growing Bloc*,
  open while `bloc_can_grow`) and `helping_a_client` (*A Client Asks*, open while `client_to_help`) make a house owe yours a vote,
  chosen by the engine, not by a new role; `splitting_the_bench` (*Across the Aisle*, open while `bench_can_be_split`) declares the
  bench's weakest member against the motion; `faction_against_me` is written with the docket, for a motion that strikes at you and
  would carry; your clients and patron lean the way you vote on every division. The other group (2026-11-28): `against_yours`
  marks a head whose house leans against your motion, read by *An Old Grudge Against Your Motion*, and it and `undecided_on_yours`
  are written again as the year's reports are chosen (`VoteMarks.Leanings`); `voted_your_recognition` and `voted_your_censure` mark
  who voted a motion that named your house; `feasting_the_ayes` (*Recognised*), `a_round_stood` and `names_of_the_noes` (*The Motion
  Thrown Out*), `names_of_the_censure` (*The Censure Carries*, in place of the unread `grudge_list`), `promised_repeal` (*The
  Senate's Act Falls on a Friend*), `lending_where_it_matters` (*A Name in Commerce*) and `chancellor_asks_first` (*The
  Chancellor's Voice*) are each made what the words say (`VoteMarks.Answers`, `HouseholdSystem.BringUpstairs`); every house that
  depends on yours leans the way you vote; blood is as war for a favour.
- **Family** (`DynastySystem`, `CourtshipSystem`, `HouseholdSystem`): `born_to_the_house`, `schooling_begins` (a child of six),
  `kin_came_of_age` (sixteen), `grandchild_of_the_head`; `in_law` on the head of your spouse's family; `wedding_remembered` every
  tenth year of your marriage; `left_unpaid` on someone who leaves the household unpaid. In review: `chose_own_road` on one who comes
  of age bound for a service neither parent was in; `passed_over_at_the_will` on the grown children a will passed over
  (`WealthSystem.Inherit`); `HouseholdSystem.HardRefusal`, which the `takeIn` effect now obeys (the head of a house does not leave it,
  nor one married into another).
- **Chance**: no mark. Every person is bound by a condition the engine already has (`cohort`, `old_enemy`, wealth, holding,
  rank, age, `blood_on_their_hands`, the price of exotics against last year). Its take-in choices are the reason for `HardRefusal`
  above. Round 2: its strangers' role names are in `Binder.OutsideParts`, so nobody of your house is met as one.

## Every new report

### War (15)

- `out_of_the_line`: an officer of your house broke the line against orders and won the battle; name them, promote them, rebuke them or take the credit.
- `ran_from_the_battle`: an officer of your house pulled out of a line that then broke; the crews say it would have held.
- `a_laurel_at_the_peace`: at the peace, the officer who served you well waits to see whose name the house puts forward.
- `the_other_dispatch`: at the peace, the officer you wronged has written their own account of the battle, and the city reads it.
- `a_place_in_the_fleet`: a young relative asks for a place in the house's fleet while the war lasts.
- `blooded_in_battle`: the relative you sent to the front has come through their first battle.
- `wounded_aboard_the_fleet`: the house lost a battle, and the relative you sent to the front was wounded in it (added in round 2).
- `kin_home_from_the_war`: at the peace, the relative you sent comes home (added in review).
- `taken_in_battle`: a captain of the beaten house is pulled from the wrecks and is yours to ransom, exchange, parole or parade through your capital.
- `the_parole_broken`: the prisoner you paroled has been given a fleet against you in the same war.
- `deserters_from_the_fleet`: crews who deserted one of your fleets are taken at your ports (added in review).
- `a_parley_before_the_guns`: an enemy commander a year out asks to meet under a flag of truce before the fleets meet (was `a_parley_before_battle`).
- `plunder_on_the_exchange`: a house home rich from a sack beyond the rim sells its plunder and offers you a share of the next raid (was `the_spoils_of_a_sack`).
- `a_scandal_in_the_accounts`: the war with a nation is over and the auditors find your name in your raid partner's books.
- `the_fleet_paid_off`: the peace leaves the quays full of crews who want paying: the treasury, a war tax or nobody pays them ("The Crews Want Paying"; in round 2 it took in `who_pays_for_the_war`, which was a second card about the same bill).

### Votes (17)

- `a_vote_for_a_vote`: a head with a motion open offers their vote on your next motion for yours on theirs; both are favours owed, kept or broken at the count.
- `a_bought_vote_called_in`: the house that once paid for your vote moves again and expects it.
- `the_vote_still_undecided`: a head still undecided on your own motion before the count.
- `the_empty_seat_on_the_bench`: the leader of your bench saw your house sit out a vote.
- `a_feast_for_the_ayes`: your motion carried and a head who voted with you asks whose table the thanks will be at.
- `those_who_voted_against_you`: your motion carried and a head who voted against it has lost in front of the chamber.
- `an_old_grudge_against_your_motion`: a head with a grudge against yours speaks against your own motion (added in review).
- `an_old_grudge_on_the_docket`: a house with a grudge against yours moves a censure or embargo of you (set-piece).
- `the_senates_act_falls_on_a_friend`: a carried Act falls hard on a head who voted against it and writes to you.
- `a_purse_on_the_senate_floor`: your bought vote came out on the floor, and the head who took it waits to hear from you.
- `one_of_yours_stands_for_office`: a relative stands at the ladder's count and asks what you will do yourself.
- `a_smear_after_the_election`: the one your relative beat says the count was bought.
- `the_pamphlet_scandal`: a year of pamphlets between your house and the accuser's, and an offer to stop.
- `the_one_who_won_the_office`: the one who beat your relative at the count, and whether to ask for a recount for them.
- `a_riot_on_the_day_of_the_count`: trust in the magistrates is low and the squares riot at the count.
- `the_consul_elects_feast`: the new Senior Consul dines the Senate and everyone sees who comes.
- `your_colleague_the_consul`: you hold one consul's chair and the holder of the other asks to see you.

### Family (16)

- `the_naming_of_a_child`: a child of your marriage, and whose family the name is seen to come from.
- `a_grandchild_is_born`: a grandchild, once for each head, and what you say to the parent first.
- `the_other_family_asks_for_the_child`: your spouse's family asks to raise a child of six until sixteen.
- `the_fostered_child_comes_home`: the fostered child comes home at sixteen with another house's manners.
- `kin_left_behind`: one of your blood has what they wanted, and another who wanted as much has nothing yet.
- `kin_stand_together`: two you told to stand together do, when one of them fails.
- `the_wedding_remembered`: another ten years of your marriage, and whether the day is kept.
- `a_spouses_ambition`: your spouse has been passed over in their own service for years.
- `between_two_families`: your house is at war with the house your spouse was born to.
- `a_life_of_their_own`: a child of sixteen has chosen a service neither parent was in and wants to hear what you think.
- `you_were_wrong_about_them`: the child whose road you called wrong has what they wanted by it.
- `while_you_were_ill`: one of your people kept the house while you were ill and waits to hear if they did well.
- `they_ask_you_to_stand_aside`: the one who kept the house asks you, old and failing, to lay it down to them.
- `the_day_you_named`: you promised to stand aside on a day to come, and they say it has come.
- `the_reading_of_the_will`: the will made you head and a sibling passed over was in the room.
- `a_household_scandal`: someone who left your household unpaid is telling the city how your house treats its people.

### Chance (16)

- `a_classmate_in_the_city`: a cadet of your year at the school you went to comes over to you, older and ranked.
- `an_old_enemy_across_the_room`: an old enemy is at the same evening and the room waits to see who moves first.
- `words_at_the_feast`: a guest at another house's feast says something clever about your house, loud enough to carry.
- `the_quarrel_comes_to_a_head`: the guest from the feast has not let it rest: a gift, first blood, a killing, or let them talk.
- `a_veteran_of_the_old_wars`: an old officer long without a command talks at dinner of the wars and of your house's people in them.
- `a_painters_great_canvas`: a painter putting the whole Reach on a public wall asks where you will stand, and a rival wants the centre.
- `a_merchant_princes_venture`: a head of one of the richest houses asks you into a trading venture ("A Great Merchant's Venture").
- `the_venture_comes_home`: in a year exotics sell a tenth dearer, the venture pays back what you put in and half as much again.
- `the_venture_goes_down`: the venture's house is no longer among the richest or no longer at peace with yours, or exotics fall, and your stake is gone unless you chase it.
- `a_house_without_lands`: someone of a house that has lost its worlds comes to you in a coat worn thin.
- `a_favour_repaid`: someone who owes you a favour comes to pay it.
- `a_secret_for_sale`: a nameless seller offers proof of something another house's head has done.
- `the_secret_you_hold`: the one whose secret you kept has turned on your house (added in round 2).
- `a_word_off_the_record`: someone of a house at odds with yours asks to talk alone about how to end it.
- `a_patron_wanted`: a young person of a lesser house asks you to put your name behind them.
- `the_one_you_stood_for`: the young person you backed has reached their first rank and comes to thank you ("The One You Backed").
- `two_guests_at_odds`: at your feast, one guest is blamed for a death and another cannot abide them, and one place of honour is left.

## The threads

About a third of each set arms a flag that a later report reads, so a short thread of two or three steps can happen. Every
thread stays inside its own set: no flag that one set's choices raise is read by another set's reports, so the four can be
read and tuned apart. The threads that go out of a set go into reports that were already in the game.

**War** (twelve of fifteen in a thread)
1. The officer: `out_of_the_line` or `ran_from_the_battle` marks the officer `officer_owed` or `officer_wronged`; at your next
   peace or the end of a war with a nation that your house was in, `a_laurel_at_the_peace` or `the_other_dispatch`.
2. The young one: `a_place_in_the_fleet` sends a relative to the front (`at_the_front`); the next battle is `blooded_in_battle`
   (`blooded`; left with the fleet, they stay at the front); a battle lost may wound them, and `wounded_aboard_the_fleet` comes;
   at the peace, `kin_home_from_the_war`.
3. The prisoner: `taken_in_battle` may parole the captain (`on_parole`); if their house gives them a fleet in the same war,
   `the_parole_broken`.
4. The spoils: `plunder_on_the_exchange` may put your money into another house's raids (`war_partner`); when a war with a nation
   ends, `a_scandal_in_the_accounts`.

**Votes** (nine of seventeen)
1. The vote for a vote: a vote sold in `a_vote_for_a_vote` (`bought_your_vote`) is called in by `a_bought_vote_called_in` when
   the buyer moves again. A word given there, or a promise made in the second, is a favour owed (`VoteMarks.Bargains`), judged at
   the count.
2. The grudge: `those_who_voted_against_you`, `a_bought_vote_called_in` or `a_purse_on_the_senate_floor` can leave a head with
   `grudge_against_you`; when your house next moves a motion, `an_old_grudge_against_your_motion`, and when that house moves a
   censure or embargo of yours, `an_old_grudge_on_the_docket`.
3. The smear: `a_smear_after_the_election`, answered in kind, starts a year of pamphlets (`pamphlet_war`), which ends in
   `the_pamphlet_scandal`.
4. The consul's table: `the_consul_elects_feast` marks the consul `dined_with_you`, who once spares a motion of yours the veto;
   `your_colleague_the_consul` may divide the business (`divided_the_year`), and `the_veto_falls` may make the other consul a friend
   in the chair (`a_friend_in_the_chair`), who strikes the next motion against your house.

**Family** (nine of sixteen)
1. The fostered child: `the_other_family_asks_for_the_child` at six (`fostered`), then `the_fostered_child_comes_home` at sixteen.
2. The one left behind: `kin_left_behind` tells two of your blood to stand together (`stood_together`), then `kin_stand_together`
   when one of them fails; or the other is `slighted`, which the existing `the_slighted_kinsman` (`succession.json`) answers.
3. The road they chose: `a_life_of_their_own` may call it the wrong road (`doubted_by_the_head`), then `you_were_wrong_about_them`.
4. The one who kept the house: `while_you_were_ill` (`kept_the_house`), then `they_ask_you_to_stand_aside`, then, if you named
   a day (`promised_the_seat`), `the_day_you_named`. A refusal marks them `slighted` (to `the_slighted_kinsman`); so does a broken
   promise (it marked them `defiant`, which the family's own turn struck out before a report could read it).

**Chance** (twelve of seventeen)
1. The quarrel: `words_at_the_feast` (`quarrel_with_you`), then `the_quarrel_comes_to_a_head`. A killing there binds the dead
   person's house to a blood debt, and the existing feud reports (`feud.json`, docs/FEUD.md) follow.
2. A favour owed: `a_classmate_in_the_city` or `a_house_without_lands` (`owes_you_a_favour`), then `a_favour_repaid`.
3. The venture: `a_merchant_princes_venture` (`staked_by_you`), then `the_venture_comes_home` or `the_venture_goes_down`.
4. The patron: `a_patron_wanted` (`your_protege`), then `the_one_you_stood_for` when they reach their first rank.
5. The secret: `a_secret_for_sale` kept (`you_hold_their_secret`), then `the_secret_you_hold` when they turn on you.

**Where the sets meet.** They meet through the engine, not through flags. A head's regard for you is part of how their house
leans on your motions (at 20 or more, for; at -20 or less, against: `SenateSystem.RawLean`) and whom it votes for at an
election, so a chance meeting, a feast for the ayes or a favour forgiven moves votes. A regard that stays low for years
makes an old enemy (`LifeSystem`), whom `an_old_enemy_across_the_room` then binds. A war with the house your spouse was born to is
the moment of `between_two_families`. And a battle, an election or a birth in the same year can bring reports from two sets into one
briefing.

## Checks

`dotnet run --project src/Tools -c Release -- validate` (0 errors), `python3 validate_praetoria.py`, the four test files, and
the soak (`qa --scenario all --seeds 2`), whose "Reports fired by the file they come from" shows what the four files take of
all reports.

### Measured after round 1 of review (2026-11-27)

The soak, 11 starts by 2 seeds by 60 years with the randomised player and the three scripted players, passed with no failures
and no unresolved tokens. Against the baseline taken before the four sets (`aa2673a`):

- Reports fired: 7,843 (baseline 7,891), of 372 kinds out of 539 (baseline 323 of 475).
- The four new files took 990 reports, 12.6% of all: votes 386 (4.9%, 16 of 17 kinds), kin 282 (3.6%, 13 of 16), encounters
  190 (2.4%, 15 of 16), war_front 132 (1.7%, 10 of 15). Before review they took 13.1%; the consul's feast at a third of its weight
  and *A Life of Their Own* narrowed to the child who chose their own road are most of the difference.
- The files that gave up most: ladder 10.0% to 7.7%, senate 8.1% to 6.9% (the votes reports come on the same moments),
  courtship 5.6% to 4.5%, career_progression 5.4% to 4.4%, situations 5.0% to 4.0%, household 3.5% to 2.7%, found_family 4.0% to
  3.2%, echoes 3.9% to 3.6%.
- No new report is above 1.5% of all reports. The most fired are *The Wedding Remembered* (71, 0.9%), *A Vote for a Vote* (64,
  0.8%) and *The Naming of a Child* (64, 0.8%); the old most fired, `the_whip`, is at 2.8%.
- 54 of the 64 fired. The ten that did not are each the end of a thread whose first step the random player seldom takes or
  seldom reaches, and each is built and answered in its test: `ran_from_the_battle`, `blooded_in_battle`, `kin_home_from_the_war`
  and `the_other_dispatch` (a named officer or relative of yours in a battle the house fought, then for the last two a peace; the
  random player fights a battle about one year in 140), `the_parole_broken` (a prisoner taken, paroled, then given a fleet in the
  same war), `an_old_grudge_on_the_docket` (a grudge from this set and then a censure or embargo by that house; its common second
  step, `an_old_grudge_against_your_motion`, fired twice), `kin_stand_together`, `they_ask_you_to_stand_aside` and
  `the_day_you_named` (the second and third steps of family threads, which also did not fire, or fired once, in the family set's
  own soak), and `the_venture_comes_home` (a stake taken, then a year of high prices while the house is still opulent; its other
  ending, `the_venture_goes_down`, fired twice). In the review's first soak `blooded_in_battle`, `kin_home_from_the_war` and
  `the_other_dispatch` fired, and `ran_from_the_battle` and `deserters_from_the_fleet` did not: these are draws of the same rare moments.

### Measured after round 2 of review (2026-11-27)

The soak, 11 starts by 2 seeds by 60 years with the randomised player and the three scripted players, passed with no failures
and no unresolved tokens.

- Reports fired: 7,996 (baseline 7,891), of 378 kinds out of 540.
- The four new files took 993 reports, 12.4% of all: votes 394 (4.9%, 16 of 17 kinds), kin 305 (3.8%, 15 of 16), encounters 207
  (2.6%, 16 of 17), war_front 87 (1.1%, 8 of 15). The war set fell from 1.7%: its peace reports come only at a peace of the house's own
  with no war left, and its two cards about the crews' bill are one, once a peace.
- The ladder's file is at 8.1% (7.7% after round 1, 10.0% in the baseline), with the votes set's count-day reports at weight 20; the
  Senate's at 6.8% (6.9%).
- No new report is above 1.5% of all reports: the most fired are *A Vote for a Vote* (87, 1.1%) and *The Wedding Remembered* (75,
  0.9%); the old most fired, `the_whip`, is at 2.7%.
- 55 of the 65 fired. The ten that did not: seven war reports that need one of the house named in a battle, a relative at the front
  in a lost battle, an officer named and then a clean peace, or a desertion (`ran_from_the_battle`, `taken_in_battle`,
  `the_parole_broken`, `wounded_aboard_the_fleet`, `kin_home_from_the_war`, `a_laurel_at_the_peace`, `deserters_from_the_fleet`);
  `an_old_grudge_on_the_docket`, `the_day_you_named` and `the_venture_comes_home`, as before. The random player sends no fleet beyond the
  Reach, so the war set's new branches for a war there were not reached. Each is built and answered in its test.

### Round 2 of review

Three critics read the merged sets again, and the owner said "Make sure the vote promises actually work". The promises about votes
(a word given for a vote, a vote sold or called in, the bench's whip, a repeal promised, a favour that is "your house's voice") have
their own phase after this one, with its own brief, so there are not two designs; nothing here changes how they are kept. The rest:

- **War.** The young one's thread can reach its end (a relative left with the fleet stays at the front, can be wounded, and comes
  home); the peace reports read a peace of the house's own (`our_nation_war_over`) with no war left; `at_war_any` follows a war with a
  nation; a battle beyond the Reach names the house's officers; the two cards about the crews' bill are one, once a peace, and the
  freed place is *Wounded Aboard the Fleet*; the auditor's share has a price; labels say money kept as money kept.
- **Votes.** The undecided doubter and the old grudge bind only those the choices and the lean can move; no answer of the ayes'
  feast is dominated; the colleague consul comes in the year of the count; a candidacy is one report; the ladder's count pairs the
  victor and the loser of one rung; the count-day reports are at 20.
- **Family.** *A Family Divided* binds the house the spouse was born to (`in_law`); the grandchild's visit and the wedding feast trade
  something real; a plain "not yet" for a head asked to stand aside.
- **Chance.** Nobody of your house (struck from the line or not) and nobody of a nation's house is met as a stranger; a secret kept
  is held over them, with a second step; the venture settles on the price of exotics, its two endings exclusive, and every credit it
  pays comes out of the grandee's house; a classmate gives what only a classmate can.
- Words across all four, as the word critic marked them.

### Round 1 of review

Three critics (the words, the code, the play) read the merged sets. What changed, in short; each design doc has a "Round 1"
section and the detail at each report.

- **Every vote promise listed.** docs/events/votes.md, "Promises", lists every promise about a vote the reports, notices and windows
  make (five groups, a closing round and round 2), what in the engine keeps it, and the test in tests/VotePromisesTests.cs,
  tests/VotePromisesClosingTests.cs or tests/VotePromisesRound2Tests.cs that proves it through the real count; each hook was taken
  out and its test failed.
- **Promises made real.** A vote given for a vote, and a promise to vote for a motion, are favours owed that the count judges
  (`VoteMarks.Bargains`); a consul who dined with you spares a motion of yours the veto; the parley's counted ships fight the worse;
  the young one sent to the front can be wounded and comes home; the recount is for your relative who lost.
- **Threads that could not end now can.** The grudge has a common second step; the broken promise of the seat leads to a flag the
  engine keeps; the peace reports come at the end of a war with a nation, and see two briefings; the war's people are struck out
  once the peace is old news; the venture settles in a year the market makes news.
- **The binding names the right person.** Officers by the battle's result; the will's sibling by this reading; the helper who
  thinks well of the fallen; the old enemy and the one who stands for office by house; a child of sixteen on their own road, so one
  child has one coming-of-age card.
- **No more taking the head of another house into yours** (`HouseholdSystem.HardRefusal`, obeyed by `takeIn`), and no prisoner of
  war leads a levy or steps up to a post.
- **What a choice shows.** Its chips name the estates it moves, the magistrates' trust, and a killing; labels are actions and say
  their estate; money another house pays leaves that house's treasury; influence from nowhere is gone.
- **Three new reports:** `kin_home_from_the_war`, `deserters_from_the_fleet` (on `fleet_deserts`, which nothing read) and
  `an_old_grudge_against_your_motion`. Two renamed so they open on the right painting: `a_parley_before_the_guns` and
  `plunder_on_the_exchange`.
- **The Senate's floor under the Imperium.** Its ten reports are no longer gated to the Republic; the ladder's and the consuls' are.
- Not done, and why: `kin_left_behind` and `you_were_wrong_about_them` still read the same success as `what_they_wanted`, since a
  briefing is drawn at once and no gate can keep them apart, and the three ask different things; `a_household_scandal` keeps its
  id, whose "scandal" opens it on the intrigue painting, which suits a servant telling the city; no report was added on
  `supply_low` (the state before `out_of_supply`, which *The Long Supply Line* answers with the same choices), `campaign_open` (a
  lasting state the campaign reports bracket) or `laurels_earned` (the Caesar road's).

## What they say of you

The price trend's story player, 2026-12-24: "the only answer I want is locked: 'needs one who is Honourable', though in year 1 I signed every order my father had not. The game does not notice who I have been."

`content/conduct.json` names the answers that show a nature: eight ways (Honourable, Just, Loyal, Proud, Ruthless, Vengeful, and the callings of a Schemer and the Greedy), some 450 answers. An answer kept for a nature counts for it without being named there. `Conduct` (src/Core/Presentation/Conduct.cs) keeps each one with the head who gave it.

- **Two of a kind** (`opens`): an answer kept for that nature is open to the head, and until then the refusal says how near they stand ("or who has acted so twice: you have once").
- **Four of a kind** (`known`): the card `called_<way>` comes at once. To wear the name makes it their nature, for good; every nature it is the opposite of ends. The other two answers live most of it down.
- An answer of a way named in `against` takes one back.
- The answer's chip says what it is taken for, and the head's page shows what is being said so far, with a question mark.
- An heir begins with nothing said of them.

To add an answer: put `event:choice` in its way's list. An answer should be there only if somebody who saw it would use the word.
