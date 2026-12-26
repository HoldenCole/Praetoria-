# A life of one's own

Built 2026-11-14. The last piece of the roadmap's person-and-family group. Before it a person was their skills, their
stress and their house's standing; they were well until they died, nothing they did was remembered, and a death was a
line in the chronicle.

## Health

Everyone has a health from 0 to 100.

- **Age sets the most it can be:** 100 to the age of forty, then a point and a half lower each year, to 30 at the least.
  At 60 that is 70; at 80 it is 40.
- **It falls** by 20 for a wound, 12 for an illness, and 3 a year under great strain (stress of 70 and over).
- **It mends** by 3 a year when a person is neither ill nor much strained.
- **Illness** comes more often with age and to those already low. It passes in a year or two, sooner under physicians.

| Health | Called | Bears on death |
|---|---|---|
| 80 and over | hale | Three-quarters as likely as their years alone would make it |
| 55 to 79 | sound | As their years make it |
| 35 to 54 | ailing | Half as likely again |
| Under 35 | frail | Nearly two and a half times as likely. They lay down their commands |

Someone under fifty, who used never to die of anything, can now die if their health is below 25.

**What you can do for yourself:** a season away (2 influence, once a year: health +8, stress −10), and the physicians
(600 credits from your own purse: health +6, and an illness cured). Your relatives send for the physicians themselves,
out of their own purses.

**A wound** in battle now costs health, is written into the record, and leaves a scar on the portrait.

## The record of a life

What a person of your house does is written down as they do it: becoming head, a battle won, a wound, a marriage, a
child, a rank, an office, a skill mastered, a venture founded, someone taken in or adopted, an ambition had, a friend
lost. Up to forty things are kept for each person; the least is forgotten first.

- **Renown** is what a person is apart from their house: their rank and what they did, from 0 to 100. A family weighs it
  when one of them comes courting, and it counts with someone asked to join your household, and a sixth of it is part of a
  candidate's merit at every count. Of a life nobody wrote down (anyone outside your house) it is what the Reach knows: each rung
  and office of state held, each step of rank, each mastery of a skill; a written life counts whichever is the more, its good deeds
  or that, and its failures and disgraces always (`LifeSystem.Known`, 2026-12-15).
- **A name.** Some lives earn one: the Victorious (three battles won), the Scarred (twice wounded), the Just, the
  Builder, the Open-Handed, the Great, the Hard, the Old.

## Old friends and old enemies

Someone outside your house who has thought well of you (regard 45) for eight years is an old friend; someone who has
thought ill of you (−40) that long is an old enemy. A friendship that cools stops counting.

- An old friend's regard deepens a little every year, and there is an event when they are in the city.
- When an old friend dies it is felt (stress +8), written down, and there is an event. When an old enemy dies there is
  one too.
- **In the Senate** an old friend leans one step toward whatever your house moves, and two steps against a censure,
  embargo, breakup, recall or reconquest aimed at it (one step for a motion in its favour). An old enemy does the
  opposite. Regard already moves a vote; this is what the years add.
- **In a civil war** an old friend is two points likelier to take the side your house is on, whether you are the one
  marching or have declared in another's war. An old enemy is two points likelier to take the other.

### A physician for a relative

Someone of your house who is ill or ailing is listed on the life panel with a button: **send your own physicians**
(600 credits from your purse). Their health rises 6, an illness is cured, and they think 8 the better of you.

## Retirement

**You can lay the house down in life**, from the age of fifty, or at any age if your health has failed, to an heir who is
of age. You play on as the heir. The old head stays in the house as its elder and teaches the new one, as a mentor does.
The house gains 2 legitimacy for an orderly passing.

**Your relatives retire themselves.** At seventy, or when their health fails, they lay down their commands, governorships
and duties without being told.

## Funerals

When one of the house dies they are buried, and what is said over them is made from their record: who they were and
what they were called, the two or three things of most weight they did, who stood at the grave, and a last line from
their nature or their renown. The last twelve are kept and shown on the Dynasty screen, with the health of the living.

## Deaths in your spouse's family

When your spouse's parent, brother, sister or grandparent dies (round 3, the family: "kin deaths as moments for the spouse"), it is
the spouse's loss, told in the spouse's terms and never as a change in a regard figure:

- **The news, at once** (`LifeSystem.Died`, `Ties.Grief`): "Lavinia Lucent, your wife's mother, is dead at 71. Valeria has lost her
  mother. She keeps the last letter from her mother on the desk, unanswered, and nobody moves it." It is about the one who died, and
  opens your spouse on the family tree; the year in brief has it under the Family heading. A head of a house who dies is told the
  same way, and the line about the new head names who both of them are to you.
- **A report, the next year** (`a_death_in_their_family`, `content/events/in_laws.json`): your spouse asks, in one of three
  versions, whether you will come to the funeral. Go with them (1 clout; the marriage warms, they think better of you), write to
  the family in your own hand, or keep to the house's business (the marriage cools). It reads the deed flag `in_law_died` and binds
  the dead by `in_law_died:{id}` (an `outlived` condition with `"mark": "in_law_died"`); the fact `mourned_kin` says "Valeria's
  mother".
- **A card, only where you were close** (`YearMoments.Kin.cs`, `Ties.CloseTo`): a friend of record, a mentor or protégé, one sworn
  to you, or one you thought the world of. Quiet otherwise. "In mourning: Valeria has lost her mother", the dead in grey and your
  spouse beside you, with why: "She had been your friend for nine years, and not only as your wife's mother: you will miss her more
  than you have said." A death that has its own card (a consul, the head of the bench) says the spouse's grief on that card instead.

## Where it is

- **Character sheet:** a Life panel. Your health against what your age allows, your renown and name, old friends and
  enemies, what you have done, and the three things you can do.
- **Dynasty screen:** the health of the house, and what was said of the dead.

## Events

Seven, in `content/events/life.json`: the wound; the physicians' verdict; an old friend; a friend is buried; the enemy is
dead; a death in the house; the elder at the table. One in `content/events/in_laws.json`: a death in the spouse's family.

## For content

- Flags each year: `head_ailing`, `head_frail`, `head_ill`, `has_old_friend`, `has_old_enemy`, `elder_in_the_house`.
  Deeds: `wounded_now`, `old_friend_died`, `old_enemy_died`, `funeral_held`, `head_retired`.
- The old enemy who died binds by an `outlived` condition on a role (`the_enemy_is_dead` names `{dead.name}` and says
  `{dead.him}`), so the report never calls a named person "them" (the persona loop, round 2, A-01). The old friend who died
  binds the same way, by `old_friend_died:{id}` (an `outlived` condition with `"mark": "old_friend_died"`), so
  `a_friend_is_buried` names whom you bury.
- Character flags: `ill`, `frail`, `retired`, `old_friend`, `old_enemy`, `wounded`.

## How it is built

- `Character.Health` for everyone; `Character.Life` (deeds, wounds, ties) for the player's house; `World.Funerals`.
- `LifeSystem` is static and uses no dice. Death is still rolled by the dynasty system, with health as a multiplier.
- Other systems write into the record through `LifeSystem.Note`.

## Checked

Eight tests. The soak passes on all eleven starts. The survival probe with health bearing on death: lines ended in 1 of
80 runs (3 of 80 before). In the browser on *The Old Lion*: the old head laid the house down in the first year and
died the next; the new head's record showed becoming head and a child; and the funerals read "…is dead at 69. At 68:
laid down the headship of House Castellan in life… Nobody present can remember a promise of theirs broken."

## The elder's year, and old ties at the count, in a court and in a match

Closed straight off the register on 2026-11-15 (docs/GAPS.md F5, F6).

**The elder.** One who laid the house down in life and is still of it is not idle. Each year, unless they are ill or
frail, they do one thing nobody asked for, the first of these that applies:

1. Two grown people of the house besides the head are at odds (either thinks −20 or worse of the other): the elder sits
   them down, and each thinks 6 better of the other. The head is asked what they make of it, on a card that names both
   and the elder. A quarrel of the head's own is the head's to mend.
2. The head is carrying too much (stress 50 or more): the elder takes 6 of it.
3. Somebody who heads another house still thinks 30 or better of the old head: the elder speaks for the new one, and
   that person thinks 3 better of them.

Those who were the elder's friends for eight years are the house's friends while the elder lives. The life panel says
what the elder did last year.

**Old ties.** They already counted in the Senate and in a civil war. Now also:

- **At the count.** Old friends canvass for anyone of the house who stands, on the ladder or for the consulship: 2
  votes for one who heads a house, 1 for anyone else, six at most. Old enemies cost the same.
- **In a court.** A magistrate who is an old friend finds for the house when it is before them, whatever the law says;
  an old enemy finds for the other side. The upright rule on the law, whoever is before them.
- **In a match.** A family whose head is an old friend is readier to marry into the house (+10); an old enemy's is
  not (−15).

### Asking the elder (F7, the same day)

The head can ask the elder for one of the three things this year. What was asked is done first, and done with a will
(2 more than unasked; and the elder takes work off the head's desk however little the head is carrying). If it cannot
be done (nobody is at odds, nobody still thinks well of the old head) the elder does whatever most wants doing and
says so. An elder who thinks ill of the head keeps their own counsel and is not to be asked; nor is one who is ill.

## Friends and enemies handed down

Built 2026-11-26, from docs/IDEAS_FROM_MODS.md, entry 2. What the owner's list asked: "When you play on as the heir, the
dead head's old friends think better of you (+20, fading over ten years) and the dead head's enemies think worse. A
Vengeful enemy is your enemy at once; a Just or Loyal one lets it go. Only a grown heir takes on friendships, since a child
was never seen at the parent's side." And: "Use the same rule for other houses' new heads in place of the half-regard
rule, not on top of it."

Before this a new reign was a clean slate: your heir inherited nobody's regard, and another house's new head started with
half of what the old one thought of you.

**At every succession** (yours, by death, by laying the house down in life, or when a sworn house takes up the banner; and
every other house's, by death or when a head stands aside) the old head's ties go with the house:

- **Those who thought well of the old head think better of the heir**, if the heir is grown: 20 more, which fades by 2 a
  year and is gone in ten years. A child was never seen at the parent's side, and takes on no friendship.
- **Those who thought ill of the old head think worse of the heir**, child or grown: 20 less, fading the same way. While
  their house and the heir's are at war, they take up the quarrel whole: as ill of the heir as they thought of the old head,
  and never less than 20 the worse (veteran W11: a hatred of −82 fell to −20 in the middle of the war).
- **By their nature**, one who is vengeful is the heir's enemy at once: they think of the heir as ill as they thought of
  the old head, and never better than an enemy (−40), and it does not fade with the years. If it is you they hate, they are
  an old enemy of yours from that day, as if of eight years, so it counts in the Senate, at the count, in a court and in a
  match ("Old friends and old enemies", above). Amends can still bring them round as they would anyone: once they think
  better of you than −25 and you no longer count them an enemy, the tie is let go and their page no longer calls them your
  enemy. The same holds for a child who leads another house: your record lets them go by the same rule, though nobody
  under age is entered on it by what they think. One who is just or loyal lets it go. Vengeful decides first, then just,
  then loyal.
  The natures are the game's own (content/traits/traits.json); none was added.
- **Another house's new head takes up the old head's view of others** by the same rule, their own nature deciding an
  enmity. Where that view is of you, your own record counts as it does at your succession: an old head who was your old
  friend or old enemy of eight years hands it down whatever the figure. This is what the new head of another house thinks of you, and it replaces the half of the old head's regard that
  used to pass (docs/HOUSEHOLD.md, "Who leads another house"). It also carries the old head's friends and quarrels among
  the other houses, which move votes, matches and knives.
- **Not handed down:** what the player thinks of anyone, which is the player's own; anything between people of the house
  itself, which has its own rules (brothers and sisters passed over, the elder); the dead; and the powers beyond the Reach.

**You see it.** At your succession the turn report and the interstitial say who the old head's friends and enemies were:
"Your father's friends: Dace Marrow of House Marrow thinks 20 the better of you for his sake, and it fades over 10 years."
"His enemies: Cassia Wren of House Wren is vengeful by nature, and your enemy from this day." When another house's head
changes, the news says what the new one took up ("... takes up Maren Oriel's quarrel with you: 20 the worse, fading over 10
years"). A person's page says, line by line, why they think as they do of you, as far as it came down
(`data-inherited-regard` on each line): "Thought well of your father, and so of you: +14 of it still, gone by year 12."
Where a regard was near the top or the bottom and moved by less than 20, the report gives the true figure: one friend's own
figure ("thinks 5 the better of you"), or for several "up to 20". The report and the interstitial name at most four people
in each list, heads of houses first, and then say how many more.

| What | The number |
|---|---|
| Thought well of the old head | a regard of 30 or more, or an old friend of eight years whatever the figure |
| Thought ill of the old head | a regard of −30 or less, or an old enemy of eight years |
| A friend, to a grown heir | +20, less a tenth of it each year, gone in 10 years |
| An enemy, to any heir | −20, fading the same way |
| A vengeful enemy | at once as ill as of the old head, and no better than −40; does not fade with the years; an old enemy of yours at once, until amends bring them above −25 |
| A just or loyal enemy | nothing |
| Grown | 16, the age of majority |
| A tie between other people that does not fade | not kept past its year; one that touches you is shown for 10 years |

### Measured

`dotnet run --project src/Tools -- heirs --seeds 2`: two games of thirty years of *The Old Lion* with a passive player,
each played twice from the same seed, with the rule and without it (the control is the game as it was: nothing to your
heir, half of the old head's regard of you to another house's new head). Measured again on the merged build, after the
review that followed the merge (the three ideas of docs/IDEAS_FROM_MODS.md together).

| Two games of thirty years | With the rule | Without |
|---|---|---|
| Your house's successions | 3 | 4 |
| Other houses' new heads | 69 | 67 |
| Ties handed down | 188: 88 enemy, 57 friend, 38 let go, 4 vengeful, 1 to a child who took on no friendship | none |
| Ties handed down at each succession that handed any down (38) | median 2, most 37 | |
| At your successions | 2 and 4 at the two that handed any down: a friend or two, an enemy or two | nothing |
| Other houses' new heads who took up a view of you | 6: 2 enemy, 2 friend, 1 let go, 1 a child who took on nothing | half of every view, to all who had none |
| Feuds begun | 2 (none between houses with an enmity handed down) | 2 |
| Knives between houses | 5 | 6 |
| Marriages | 99 (2 between houses with a friendship handed down) | 86 |
| Motions decided, passed | 65, 39 | 68, 47 |
| Votes cast by a head holding a tie of the mover's head | 23, 15 of them the way the tie leans | |
| Old ties at the count, summed over the years | −20 | −8 |
| Years in which you had an old enemy | 11 | 6 |
| Heads of houses with any view of you at the end | 15 of 57 | 5 of 56 |

Six games (`--seeds 6`) say the same: 525 ties (267 enemy, 158 friend, 91 let go, 6 vengeful, 3 to a child), feuds 6 to
8, marriages 297 to 268, old ties at the count −23 to +2, years with an old enemy 23 to 6. What it changes that can be
counted is the enmities: a vengeful enemy of the old head is an old enemy of yours at once, and costs votes at the count.
Feuds, votes and marriages move by no more than two games that part early would anyway: none of the feuds begun was
between houses with an enmity handed down, and a vote cast by a head holding a tie went its way about three times in five
(31 of 50 in six games), since what a head thinks of the mover is one step of a motion's lean among many. A few more heads
end with a view of you than without the rule (54 of 171 against 48 of 170 in six games): a view that passes is one that
was strong, and it fades over ten years. A friendship handed down also counts toward the 20 an office-holder asks of
another house before naming a legate from it, so more legates are named (docs/MILITARY.md, "A command by service").

### What I chose

- The thresholds of 30 and −30 (the profile's words "a friend" and "hostile"), and that an old friend or old enemy of the
  old head by the years counts whatever the figure.
- +20 and −20, fading by a tenth a year over ten years; that the enemy's coldness is the same as the friend's warmth.
- That a vengeful enemy is as bitter as they were of the old head and no better than −40, that it does not fade, and that
  if it is you they are an old enemy at once.
- That vengeful decides before just, and just before loyal, when a person has two of them.
- That enmity falls on a child heir as on a grown one, and a child takes on no friendship either way.
- That it applies at every passing of a house: by death, by laying it down in life, by standing aside, and to a sworn
  house in continue mode.
- That another house's new head also takes up the old head's view of others, the player among them, by their own nature;
  and that the player's own view is never handed down.
- That people of the heir's own house, or of the old head's, are left out.
- That a tie between two other people that does not fade is not kept past its year (only its effect on the regard is), to
  keep saves small.
- That a vengeful enemy of yours is let go when your record no longer counts them an enemy (above −25, the record's own
  rule), so amends end it; nothing else does. That this holds for a child too: the record lets go of one under age already
  on it by the same rule, though only the grown are entered on it.
- That the news and the interstitial name at most 4 people, heads of houses first, and then say how many more; and that
  where several were moved by different figures they say "up to" the largest.

### What is not built

- Nothing to do about it: you cannot write to your father's friends to keep their warmth, or seek out a vengeful enemy to
  end it, except by the visit and the amends that are already on a person's page.
- A friend's nature does nothing: a loyal friend of the old head is no warmer to the heir than another.
- No events: the succession is told in the report, the interstitial and the news, and nothing comes of it as a scene.
- The other houses' heads have no record of old friends and enemies by the years (docs/GAPS.md X1), so for them only the
  figure counts; only where the tie is with you does your own record count, both ways.

## Patronage handed down (2026-12-06)

Built for the persona playtest, round 1 (C-28: "my patron died; her heir thinks +4 of me, so ten years of patronage reset to
nothing"). The patronage between two houses goes with the house: at a succession in a patron house, or in a client house, the heir
takes up half (`InheritedRegard.PatronShare`) of the old head's good opinion of the other house's head, and that head half of
theirs of the old head, where it is more than stands already. The player's own view is the player's own, as ever. The share does
not fade: it is the tie between the houses, a `patron` tie on `World.InheritedTies`, and the person's page says why. You are told:
"Lucius Lucent takes up his mother's patronage of your house: he thinks +12 of you, where she thought +24, as half of it passes
with the patronage." Tested in `tests/R1PoliticsCTests.cs`.

## Opinion, and why (2026-12-05)

The persona playtest's wish 5 (docs/PERSONA_PLAYTEST.md, P2): a house at war with you "leans your way +2"; its head stood at
−40 on one screen and −60 on another, and no screen said why. Part of this was item 12 of docs/QOL_PLAYTEST.md (the reasons,
on the profile card, the Houses window and You, Relations); this piece makes it one figure everywhere, with its reasons
wherever it is shown.

**One reckoning** (`src/Core/Systems/Opinion.cs`). What a person thinks of another is the regard they hold, from −100 to +100,
moved only through `RegardBook.Move`, which notes the cause. What a house thinks of another house, or of you, is **its head's**
figure: the one the house acts on, in how it leans on a motion of yours, whether it makes war on you, and the price it trades and
lends at. `Opinion.Of`, `OfHouse`, `HouseOfYou` and `Voice` (the head) are the only places the figure is read. Before, nine rules
and screens worked it out for themselves (the dealings, the envoy, the ladder, the provinces, asking above, the fief, the
system's window, the Military window's navies, the Senate's focus): some from the head, some from the house's people on average,
and with no reasons. Every one of them now calls `Opinion`, and gives the same total.

**Its parts, wherever it stands.** Every figure of what someone thinks of you carries a tooltip (`RegardWhy.Card` for a person,
`RegardWhy.HouseCard` for a house; the `RegardFig` component draws the figure, its tone and the tooltip at once):

- a heading, "What House Oriel thinks of you", and the figure in words: the head by name, then "its head, thinks ill of you
  (−40): the figure the house acts on…";
- "At war with your house.", said outright when it is, whatever the figure;
- each part on a line, the largest first, with what it makes, when it came and how long it lasts: "−25 · Slights, year 12 ·
  lasting", "+20 · Handed down from" the old head by name ", year 9 · fades by about 2 a year, gone in year 19", "−10 · A suit
  in the courts, year 14 · lasting"; more than seven folded into "Four smaller things"; and what was before any note ("Where
  things stood when your story began", "Earlier, not recorded");
- "Stands at −40", the sum of the parts, which is always the figure;
- for a house, what the rest of its people think of you on average, which moves nothing by itself.

How each part lasts is the rule that moves it: a regard handed down fades by a tenth a year (above, "Friends and enemies handed
down"), resentment of the risen grows a point a year while their house stands far above yours, an old friendship deepens a point
a year to 80, and every other cause lasts until something else moves it. No new fading was added: the figure fades where the game
already made it fade, and the tooltip says so.

**Where it is shown**: the Houses window (the list, the page's title, each member), the Military window (the houses near your
fleets, and the navies), the Senate window (the focus house, the breakaway's houses), the system's window (the province's
house, and the house it would be given to), the Dynasty window (kin, the heir), the household, the House window (members, the
governor, a petition for a fief), the courtship panel, the Academy (the houses and the cohort), the education panel, the orders
panel, the profile card both ways, and the Character window.

**Checked** by `tests/WishOpinionETests.cs`: in three starts played eight to twelve years, every house's figure is the same from
`Opinion`, the relationship itself, the dealings, the Senate's lean, asking above, the ladder, the fief petition and the Houses
window's row; its parts add up to it and every part is in its tooltip; the court's lists, the profile card and its tooltip read
the same figure for every person; the Academy reads the same; and no window works a regard out for itself (a scan of `src/Web`
for a disposition read in a window's own code), and every window that shows one gives its parts.

## Not in this piece

- **Only your house has a record.** Nobody else's deeds are kept, so nobody else has a name, and only your own dead are spoken
  over. Their renown is what can be read from them (above), not from a record.
- **Reputation is only renown.** There is no ill fame: nothing a person does is held against them as a person.
- **No duels**, and no wound but in battle.
- The elders of other houses do nothing (docs/GAPS.md X1).
- Two of the seven events (the wound, the elder at the table) were not seen to fire in the soak.
- The numbers are first guesses. Health makes the hale live a little longer and the very old die a little sooner; what
  that does to the length of a reign has only been checked for not breaking a line.

## People and marriage, round 1 (2026-12-06)

The persona playtest's first round (area I) found regard that only ever fell: a marriage into a house bought nothing from its head,
votes with the bench earned nothing, a wife took up her family's quarrel with her own husband, and "Slights 5 times" never said what
a slight was. What follows is what changed.

### Kin by marriage, and loyalty to the bench

`LastingRegard` keeps two ties that last while their cause stands, each a line of its own in the breakdown.

- **Kin by marriage.** A marriage between someone of your house (by blood or by birth) and someone of another house makes you and the
  head of that house kin: each thinks 20 the better of the other, 5 more for a customary dowry paid and 10 more for a rich one, half
  of it while the couple live apart, and 5 more for each further marriage between the houses, to 30. The line reads "Kin by marriage:
  {the one married in}" and lasts "held while the marriage stands". It is reckoned again at a wedding, a divorce, a death and every
  year, so a new head of either house is kin at once and a marriage that ends takes it away exactly (a divorce sours the head
  besides, as it did). It is reckoned again the day another house's head changes, before the news says where you stand with
  the new one. A head who is one of the couple (your daughter's husband come to head his house) is kin too; only a marriage
  between that head and you yourself is left to the marriage's own regard (veteran B3: "You stand at 0 with the new head",
  of a son-in-law).
- **Loyal to the bench.** Each vote you cast with the line of your bench's leader makes the leader's head think a point the better of
  you, to 15; each vote against takes 3 of it away. The whip's own cost stands besides. The vote's buttons say where it stands.
- **A word kept** on a vote is worth +5 now, not +3, and is remembered for the eight years a broken one is.
- **No quarrel taken up.** One who comes to head a house and is your spouse, your child or your parent does not take up the old head's
  quarrel with you (`InheritedRegard.Close`): the tie handed down is of kin, and the report says so ("does not take up"). An old
  enemy of yours who dies in your spouse's family is told as that, by its own report (`the_enemy_is_dead_in_the_family`), not as a
  death to drink to.
- **The risen** are resented only by the grown of a higher house, never its children, and never past 15 in all from one person.

### Why they think it

Every slight is one deed drawn from a pool of sixty-four small cruelties of the capital (`RegardDeeds.Pool`), each with two sayings
that went with it, in the voice of the one who did it ("had your name left off the list for the Landing Day dinner. “The table seats
forty,” he told the steward, “and I counted.”"), by a hash of the two people, the year and how many have been told: a reloaded game says
the same. A slight that touches your house is one your house has never read, whoever dealt it and whoever it was dealt to, while the
pool has one that could be true of the two; else one it has not read in twenty years (`RegardDeeds.SlightRestYears`); else the one it
read longest ago. The second time a house reads a deed it comes with its other saying ("sent your letter back unopened. “Returned
with thanks,” he had written across the seal, “unread.”"). Round 4's family player read thirteen slights in seven years from a pool of twenty-four, four of them word for
word with new names; a house reads two or three a year, so the pool lasts it some twenty years before a deed comes round again. The
sentence is kept under the note it moved, with its year, on both sides (the last 6), and shows on hover under the breakdown's row:
"Year 5: Lucius Aurelian sent your letter back unopened." A reason that quotes the deed quotes it without the speech
(`RegardDeeds.Deed`). A slight that touches your house is written into the chronicle, quietly, in the third person; the alert says it
with "you". A slight you send is written the same way. A slight about a speech or being talked over in the chamber is only of one who
has spoken there lately, about debts only of a house that owes, about bought seats only of a house on the record for it, about a fleet
only of a house with one, and about its worlds only of a house that holds one (`RegardDeeds.Fits`). Kin do not slight kin as
strangers: between two of one house or one blood, or one married to the other's house or blood (`RegardDeeds.Kin`; dynast W16), no
slight that would only be said of a stranger is dealt (a "clerk's child", a family name got wrong, another house's crest, seats bought). A parent, child, sibling or spouse does not slight you at all
(`RegardDeeds.CloseKin`; round 4, the family player and the veteran: a son told his mother he did not know her family).

The one slighted thinks 10 the worse of the slighter each time. The slighter thinks the worse of them too, but by less for each slight
of the same person lately: 5, then 3, then 1, then nothing, until five years pass with none (`RegardDeeds.NeedleCost`, as a visit is
worth less each time). Before, an aggressive head, who slights whoever it likes least, liked that person 5 the less each time and
slighted the same one every year: the rise probe found the old houses at −100 to a new man with nothing else between them, and the
censures that followed kept his house from every consuls' count (docs/LADDER.md, "Merit, and the abler candidate").

A slight is a grievance of the one who suffered it, never of the one who dealt it (round 3: the war's stated reason "was the rival's
own insult at the baths"). The reason given for a rival's war, censure or other deed (`Reasons.IllOfYou`, `MomentWords.Grudge`) leaves
out the rival's own slights of you; where they are all there is, it says so: "Lucan Corwin has slighted you nine times, and has never
once said why." The rival speaks for himself when he acts: a war's letter, a censure's speech and a suit's note in the margin
(`Presentation/RivalWords.cs`). Each is drawn from a pool (eight letters of war, seven speeches, nine notes) that goes round a line a
year, so the same rival does not say the same thing twice within as many years as there are lines (round 4, the politician, R7). What
is said of the dead is said in the past (`MomentWords.Past`): "wanted Highmarch", not "wants".

A visit or amends is kept the same way, and named for who paid it: on the card of one who visited you it is "Her own visits to you",
never "Your visits and amends", which is only on the card of one you visited. Visits paid to the same person again soon are worth
less, +10, +6, +3, then +1, and the whole again after five years with none; to one who thinks −50 of the visitor or worse a visit is
worth half (deep hatred wants a deed). The button shows the figure and why.

### Schemes

A person of another house, grown, has a second tab on their card: **Schemes** (`SchemeSystem`, `SchemeCommand`, `SchemesPanel`). Your
agents can be set on them, one agent to begin, three schemes in hand at most and one on each person:

| Scheme | When it works |
| --- | --- |
| Discredit | A story against them goes round the Reach: a disgrace in their life, and their house loses 4 legitimacy. |
| Befriend | They count you a friend and you hold them (+15 of you). Called in once, from the card, their house speaks for you: its head thinks 15 better of you and its family's yes in your courtships with it is 20 higher. |
| Unearth a secret | A misdeed of theirs, never answered for, goes on the record, where a court of yours may hear it. |

**Letters.** Each year one of the schemes under way writes home (`SchemeSteps`, `Questions.Agent`), twice at most for each. Something has come up, and there are three ways on: one is quick and may be seen, one is careful, one costs. What is chosen
moves how far they have got, the chance that it works, and the chance of being seen, and the letter shows each figure. Not answered, they go on as they were. Two agents come back to the player's house a year (it was one).

A scheme grows each year toward 100, as a courtship does: 20 a year, 4 more for each point of your intrigue (6 more for a schemer),
3 less for each point of the watch their house keeps (the best intrigue of its head and its spymaster, and its guard at court), between
8 and 45. At 100 it comes to its end: it works by a chance set by your intrigue against that watch (10 to 90 in a hundred), and is
traced to you by another (more when it fails). In any year before its end it may be found out (1 to 20 in a hundred). Traced or
found out, the target and the head of their house think 25 worse of you ("Schemes against them, found out") and your house loses 2
legitimacy; a friendship sought by craft only costs you the target's regard, 12, and is no scandal (the playtest of 2026-12, newcomer W20). Every draw is a hash of the scheme, the year and the thing drawn, never chance. The card shows each chance, the years it
would take and the cost before it is begun, and a running scheme as a meter with a plate to call it off. The knife (`AssassinateCommand`)
stands beside them, as it was.

**Who the target is matters** (the playtest of 2026-12, D5: every scheme read "10 years", and the odds were the same to the point for a
head with law and oratory 5 and a schemer with intrigue 3). The watch kept on a person is their house's and their own
(`SchemeSystem.WatchOn`): half their intrigue, a point more for a schemer and two for the paranoid (`Wary`), counted with the house's
watch wherever it is. Each kind goes at its own pace (`KindPace`): spying 6 a year quicker, a story 3 quicker, a friendship 3 slower.
And each works by what the target is like (`KindWorks`): a story sticks 2 in 100 less for each point of their oratory; a secret is 10
likelier on the ruthless or the cruel and 10 less on the honourable or the just; a friendship goes by what they think of you, as it did.
The menu says the years as the years to its end, so a spy's are not read as the 5 years its news is known. The person's card says when
your agents are at work on them, above what they think of you, as well as on its Schemes tab.

The houses of the Reach do the same to you: the head of a house who thinks −30 of you or worse, or is your old enemy, sets agents to
discredit you or unearth a secret, one house in six a year and two schemes against you at most. You are told when one is found out,
and when one works, though not by whom.

#### Agents as a menu (round 2 of the persona loop, E-01, E-02, E-04, E-09)

On a house's page, under **The people**, each person of another house has an **Agents** menu beside the knife: every scheme with its
note in the same words as the card ("1 agent · 4 years to its end · 55 in 100 works · 30 in 100 traced", `SchemeSystem.NoteOf`; never "35 %"),
then **Guard your house**. The Agents pool's tooltip says what agents do and where (`SchemeSystem.AgentsDo`). Two schemes are new:

| Scheme | When it works |
| --- | --- |
| Spy on the house | For 5 years its page has **What your agents learned** (`SchemeSystem.Learned`): what its head thinks of you and whether he means to move against you this year (the opposition's own chance), its motions before the Senate, the provinces it has demanded, its wars and hulls against yours, its pact, and the schemes its people run against your house. |
| Steal from the house | A tenth of its credits, to 2,000, or 3 of the good it holds most of; a line in each house's book. Traced, it is a feud: every one of the house thinks 40 worse of you and your house loses 5 legitimacy. |

**Guard your house** keeps an agent home for the year, three at most: each takes 6 in 100 off the chance any scheme against the house
works, and adds 4 to the chance it is found and 4 to the chance it is traced. The houses of the Reach steal now and then too.

The knife says both odds, on the plate and in the confirm: "35 in 100 that it is done; 60 in 100 that it is traced to you" (a miss
is always traced; a kill one time in three, or always by a house with cause, `FeudSystem.HasCause`), and what came of it is told at
once ("Eamon Thalen is dead. It was traced to you: House Thalen holds a blood feud").

A secret dug up is put on a named one of the house with its year (`SchemeSystem.SecretOf`): a killing of the house never proven first,
then the steward, a governor or one of the kin, and the head only when nobody else fits. The charge that follows names them ("charges
your steward Hadrian Orme, who sold a lane chart to a free company in year 12: the house answers for it").

A secret that no deed of the house bears out (the misdeed drawn, not done: `SchemeSystem.Rumour`) is a rumour, and is said as one
(round 4, politician W9: "you forged a seal on a grant of land in year 3", tried "100 in 100 proved"): "it is said that", "or so it is
said: a rumour dug up in year 7", "Nothing bears it out". Before a praetor it weighs as a rumour (`LadderSystem.RumourBase`): from 30
in 100 before the upright, not 80; 30 less before one who goes by the pleading; never more than 60 in 100 either way. The charge says
so. A praetor bought, a friend or one for sale finds as before.

A scheme of another house found against yours is a report of the year, **Agents of House Thalen** (`Questions`, kind `scheme`), saying
what they were after and, for a secret, which deed they found. It offers **Expose it in the Senate** (1 influence: its house loses 3
legitimacy and every other house leans one away from its motions until the end of next year), **Buy the witness** (500 credits: it
ends, a deed it dug up is struck from the record if no charge stands on it, and the schemer sets no agents on you for 8 years),
**Answer in kind** (a scheme of yours on the schemer, its odds shown), and **Let it be known you know** (free: the schemer thinks 5
worse of you, and for 10 years the next scheme of the house is 10 in 100 likelier found). Unanswered, it lapses at the end of the
year it is asked in.

A report's plate says "your rival" only of a rival the game has made (`FeudSystem.IsRival`, E-12): one of the house chosen as the rival
at the start (the world flag `chosen_rival:<house>`), an enemy (either thinks −50 of the other or worse), one of a house with blood
between it and yours, or the rival in a suit of your house's. Anyone else cast as a rival is only "House Kessler" on the plate.

### Finding a person

"Find a person" (from Dynasty, or the go key `finder`) searches everyone known in the Reach (`Finder`, `FinderBox`): filters for age,
sex, house, unmarried, a skill above a figure, a trait, what they think of you and the office they hold, and ready searches for a
spouse, a governor, an admiral and a friend. The table sorts by any column and shows the portrait, the best skill, the skill asked,
what they think of you and their office. A row opens the card, begins a courtship (with which of yours) or names one of your own to a
post.

Checked in `tests/R1PeopleITests.cs`.

## People, round 2 (2026-12-06)

From the persona playtest's second round (brief M):

- **Old age** (M-06) is a cause of death only from seventy (`DynastySystem.OldAgeFrom`). One who dies younger of no wound or
  war dies of an illness named for them (`DynastySystem.NaturalCause`), never "of old age at 54".
- **The start's grievance** (M-12), a named reason someone thinks ill of you from the first day, stands among the reasons by its
  size, never under a smaller one that came later.
- **Regard handed down** (M-11) is dated the year the house passed and says from whom: "Handed down from her mother, Lucia Serval".
- **An heir's good opinion** (M-20) says where it stood and where it stands: "takes up Cassian Lyle's good opinion of you: 20 the
  better, from 0 to 20, fading over ten years". One who still thinks ill of you after it is not said to hold a good opinion: "thinks
  20 the better of you for Cassian Lyle's sake, who thought well of you: from −80 to −60, fading over ten years".
- **A death empties only the house's own posts** (M-09): a governor of another house's world or an admiral of another's fleet is
  not counted as a post of yours.

Checked in `tests/R2PeopleMTests.cs`.

## Answering a slight (2026-12-16)

A slight was a line in the brief and then nothing (docs/ALIVE_PLAN.md, item 1). Now a slight dealt the head, or the head's spouse,
child, parent, brother or sister in the house, by one of another house waits through the next year as a question, "A Slight from
Maren Oriel" or "A Slight to Iris Vega". The card tells the deed as the head reads it, how the head came to hear of it (the capital,
or the one slighted at supper), and whether it is the second, third or fourth from the same person, or comes with the houses at war.

| Answer | Costs | Does |
|---|---|---|
| In kind | 1 influence | A slight of the head's own, from the same pool, kept and told as any slight is: the slighter thinks 10 the worse of the head |
| Before the Senate | 2 influence | The slighter's house loses 2 legitimacy and the head's gains 1; the slighter thinks 12 the worse of the head |
| A gift that shames | 400 credits | The slighter thinks 4 the better of the head, and their house loses 1 legitimacy by the comparison |
| Let it go | nothing | The slighter has the last word |

Each answer is read by the rest of the Reach: the heads of other houses who think 25 or more of the slighter think 3 the worse of
the head for an answer in kind and 4 for the Senate; those who think −25 or less, 3 and 4 the better; all of them think 2 the better
of a gift; and those set against the slighter think 2 the worse of a head who lets it go. Where the one slighted was not the head,
they think 6 the better of a head who answered for them and 4 the worse of one who let it go.

One slight is asked a year, the head's own first, then those of the heads of houses, then the latest. One let go, or left unanswered,
keeps the next from the same person to the same person from being asked for three years; one answered asks again, so a feud goes on as
long as both keep it up. The rest go by as they always did, in the brief and the chronicle.

Built in `SlightSystem`, `AnswerSlightCommand` and the year's questions (`Questions.Slight`); checked in `tests/SlightAnswerTests.cs`.

### Slights that know what has happened

Twenty lines of the pool are said only when something has happened that they can be about: the one slighted carries a wound; their
house lost the year's battles, or a world, in the last year or two, or won them; they were wed, or had a child, in that time; one of
their close family died in it; or the two houses are at war. One of these comes ahead of the rest while the house has not read it in
twenty years, so a wounded head is sent a silver-topped walking stick, and a house at war has its colours flown upside down over a rival's
launch. The pool is now eighty-four lines. `RegardDeeds.Happened` decides each; checked in `SlightsThatKnowTests`.

From 2026-12-24 there are six answers, four offered at a time (`SlightSystem.Offered`): in kind and let go always, and two of the Senate, the
gift, **their own door** (1 influence: the slighter thinks 8 the better of the head; shut to one who thinks 50 or more ill of them) and **a story
told better than they told it** (1 clout, and 5 the worse with the slighter). Which two goes by how many slights the head has answered, as do the
words of each and the picture, so the second card is not the first again.

## A name for them (2026-12-24)

A child of the head's own is named by the head (`NamingSystem`; `Questions.ANaming`). The dice still give a name, and the nurse uses it. In the
year after the birth a report asks for one: the scene at the cradle by how the marriage stands and whether there are children already, then

- the nurse's name, which costs nothing and pleases nobody;
- the one the other parent wants, with what it means to them (+8 regard);
- one of the house's own: its dead, where the record has a father, a grandmother or a brother of the right sort, else a line in the house's
  book (+1 legitimacy);
- or a name the player writes on the line (letters, sixteen at most).

The record of the birth is written again with the name, so nothing in it speaks of a child called something else. Left unanswered, the nurse's
name stands. A child of parents of two peoples has a skin between theirs (`Looks.Between`).
