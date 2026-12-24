# The aim on screen, and warnings before ruin

Built 2026-11-28 from the review against Steam (docs/STEAM_REVIEW.md, item 6). The review played ten years of The New Man as
thirty report cards: three lawsuits lost to the same house, the treasury down from 4,700 to 980, still a Citizen, and nothing
on screen to say the run was failing or what to aim for. The ambition and its next step sat inside the You window. This puts
an aim on the main screen for every start, says when the money will run out and why, and gives a house that loses its last
world a report of its own.

## The aim (`Goals.For`, `GoalPlate.razor`)

A plate at the top left of the map, under the top bar (docs/VISUAL_SYSTEM.md 3.11). It shows the start's own goal over its
first ten years, in three or four steps read from the world as it stands; each step says where it stands in figures and has a
window where it is done ("Go there"). Once the goal is reached, or over, the player's own ambition takes its place, with the
progress and the next step the You window already gives it (`OwnAim`). It reads the world and changes nothing; nothing in the
rules waits on it.

| Start | The aim | Steps |
|---|---|---|
| The New Man | Win a voice in the Senate | the house notable in commerce (a standing of 20); 6,000 credits put by for the census; enrolled, and the voice won (any of the four doors counts) |
| The Old Lion | See the seat pass safely | an heir named; the heir married; the heir given a place (a rank of 3 in a service, or an office); the seat handed on with every world kept. Once the seat has passed the goal is over, and says whether every world was kept |
| The Circling Heir | Hold the house, and rise in the Senate | no grown relative at −25 or colder toward you; an heir named; an office of the Reach |
| The Fallen House | Restore the house | the treasury at 2,000 credits with nothing owed; the house worth 15,000 credits, or as much as the middle house of the Reach if that is more; a second world |
| The Risen Officer | Earn a command and a name | a fleet commanded (or a command by service); a battle won; a rank of 4; a world of the house's own |
| The Imperial Court | Rise at the Emperor's court | the Emperor at 25 or warmer toward you; the house raised a rank above where it began; an office |
| The Academy, The Institute | Make your name in the service | after passing out: a fleet commanded; a battle won; a rank of 2 |
| A character of one's own | the ambition, from the first year | |

The world keeps which start it began from (`World.Start`) and the rank and worlds the player's house began with (the counters
`start_rank` and `start_worlds`), so a saved game knows its aim. A world saved before these were kept shows the ambition.

The Old Lion's own ambition was to see the house rich again, while it is the richest house of the Reach; it is now to rise in
the service and be heard. The New Man's was to amass a fortune, while his aim puts 6,000 credits by for the census; it is now to
master the Senate, which the seat serves (docs/QOL_PLAYTEST.md, item 19).

"Name your heir", in the Old Lion's and the Circling Heir's goals and in the line's aim below, could not be done when the heir
was the one the law gives: the list of whom to name left that one out (docs/QOL_PLAYTEST.md, B3). Now, with nobody named, the
lawful heir stands first in Dynasty, Ambitions, as "Confirm" and the name; it costs nothing, and the line holds whatever the law
or a birth to come would say. The step's Go there opens Dynasty on its Ambitions tab (`Goals.NameHeirStep`).

## An aim for each head (`HouseAims`)

Added 2026-12-05 (docs/QOL_PLAYTEST.md, item 19). Two long games found the plate empty of an aim once the start's ten years were
over, and a new head with nothing but a private ambition. Now, in the spirit of Imperator's missions, once the start's own goal
is over (met, or its head dead) each head is given an aim fitting the house as it stands, chosen as a year ends and shown from
the next ("Your aim · new this year", then "year 2 of it"); when one is met the plate says so for a year ("Mend the house's
money: done.") and the next is given. The year the start's goal or an aim is met is a moment of that year, a card after End Year
as the head's own ambition won is ("The house's aim", "Win a seat in the Senate: it is done."; `YearMoments.Real.cs`, `AimMet`;
round 4, politician W5: the start's goal left the plate on enrolment with no word), not in a year the seat passed. A start without a goal of its own (a character of one's own) gives its heads aims from
the second generation, the first following the ambition as before. Which aim is read in this order, the first that fits and that
this head has not met:

| Aim | Fits when | Steps |
|---|---|---|
| Win land for the house | the house holds no world | a world of its own; a governor named to it; a second world |
| Mend the house's money | the house is in debt, or the treasury holds under 2,000 credits | the debts cleared; the treasury at twice what it was (4,000 at least); the house's worth up a quarter |
| Secure the line | no heir, an heir grown and unmarried, or fewer than two in the line | an heir named; the heir married; a second in the line; the heir given a place |
| Win a voice in the Senate | the house has no voice (its seats vote, but it may not move a motion) | notable in an order; a voice by any of the four doors; an office of the Reach |
| Make a name in arms | an officer of the military track with no command | a fleet commanded; a battle won; a rank above the one held |
| Raise the house a rank | below archduke | legitimacy up 10; an office; the house a rank higher |
| Leave the house greater than you found it | otherwise | the house's worth up half; a world more than it was left; legitimacy up 10 |

What the house stood at when the aim was chosen is kept with it (`World.Aim`, a `HouseAim`), so its steps measure this head's own
years and a saved game keeps them. Choosing is the one write, once a year at the year's end (`HouseAims.Tick`, after the deaths);
the rest reads. Nothing in the rules reads the aim.

### When an aim is met (`AimPayoff`, `content/events/aims.json`)

Added 2026-12-24, from the buyers (docs/PRICE.md: "a pay-off when an aim is met: a full moment with family and enemy reacting, a
lasting bonus, then a choice of two or three harder aims that carry to the end of the reign"). When a start's own goal or a
head's aim is met:

- **The house is known for it.** `World.Honours` keeps one line for each aim a head has met, and each is a line of the house's
  ledger every year from then on, whoever heads it: 300 credits for money mended or a house left greater; 100 credits and 1 clout
  for a line secured, a voice won or a rank gained; 100 credits and 2 men for land or a name in arms. The card at the year's end
  says what it brings.
- **The next year opens on a scene of it**, beside the year's other reports and not in place of one: the head's spouse, or the one
  of the house nearest to them, and the head of the house that likes them least. It is told in words of its own for each aim and
  each start's goal (nineteen tellings).
- **Its answer takes up a harder aim**, any of the five not yet reached, those nearest to what was met first, which stands until it is met or the head is
  gone; or the head rests, and the next aim is the one that fits the house, as before. An aim not offered is not on the card.

| Great aim | Steps | Every year, once met |
|---|---|---|
| Build a realm of the house's own | two worlds more (three at least); a governor on every one; unrest under 40 on every one | 400 credits, 3 men |
| Make the house's fortune | the house's worth doubled; the treasury doubled (10,000 at least) with nothing owed; three ventures | 700 credits |
| Make the house feared | half as many hulls again (ten at least); three battles won by the house; a war won | 200 credits, 6 men |
| Write the law of the Reach | a voice in the Senate; an Act of the house's standing ten years; the consulship (an office or a place at court under a throne) | 200 credits, 3 clout |
| Leave a line nobody can break | four in the line; the heir's own child; the heir at rank 4 or in office; no grown relative at −25 or colder | 200 credits, 3 clout |

A great aim met brings 10 legitimacy as well, and a scene of its own with the ones still left.

### One small thing a year (`SmallAsks`, `content/asks.json`)
Built 2026-12-24 (the casual buyer: "one small win within reach every year"). From the second year, as each year opens, somebody at the head's
table asks for one thing that can be done in it, in their own words, with their face: an hour of the head's company, peace with one of the
family who thinks little of the head, a friend made in another house, a sum put by (a little over what the year would bring), an empty post
filled, or a building begun. It stands on the aim's plate under the head's own ambition, with Go there. Nothing is lost if it is not done and
nobody mentions it. Done, it is weighed as the year ends: the one who asked thinks 6 better of the head, the house gains 1 legitimacy, and the
plate has their thanks for a year. Which thing, by whom and in which words go by a hash of the year; none of the last three comes again. It is
part of the guidance, so a sandbox does not show it (it still counts if it is done).

### One list

The first years, the aim and the ambition used to pull three ways: The New Man's first years told him to buy goods or found a
venture while his aim put the treasury by for the census fee, and his ambition was a private fortune. Now:

- The head's own ambition is the last line of the aim's list ("For yourself: master the Senate"), under the house's steps, with
  where it stands; it is not counted in the aim (`Goal.Own`).
- When the ambition would pull against the aim (a fortune of one's own filled from a treasury the aim wants kept: amassing a
  fortune under The New Man's, The Fallen House's or the mend-the-money aim) it says "Then, for yourself" and that it waits on the
  house's aim (`HouseAims.PullsAgainst`).
- The New Man's first years follow his aim: see what the census would take (Senate, Orders), and look over the Exchange
  ("Spend nothing yet that the census fee will want"). No step tells him to spend.

## Guided or sandbox (`ClientSettings.Guided`, `Goals.Unguided`)

Added 2026-11-28 at the owner's word: the aim helps a new player who wants to be guided and does not want, or cannot yet handle,
the sandbox, so a player who does want the sandbox can turn it off. The choice is the browser's (the `guided` key of
`praetoria.settings`) and holds for every saga played in it. It can be made in three places:

- **Options**, the "Guidance" row: Guided or Sandbox.
- **The new-saga screen**, the "Guidance" section above the rules of the world. Unlike those rules it can be changed later. A saga
  begun as a sandbox begins without the first steps of a first game, unless it opens at the Academy, whose terms carry them; the
  primer can still pin them.
- **The plate's close**, at its top right: it turns the guidance to Sandbox, and a note says that Guidance in Options brings the
  aim back.

Guided is the default. In a sandbox the plate stands only while there is a warning before ruin, and then shows the warning alone:
"A warning" over "The house's money", a medal with the ember threat in it instead of the laurels, and no close. The first steps of
a first game are not tied to the guidance once a saga is under way: they keep their own close.

## Before ruin (`Goals.Ruin`)

When, at what the year will add or take (the ledger's forecast less what is being built and paid out, the figure the top bar
shows beside the credits), the treasury will be empty within three years, the plate carries a red band: how fast ("At this
rate the treasury runs out within 2 years", or "The treasury will not last the year"), how much more goes out than comes in,
the two largest drains by name, and two ways out that fit them, each a button to its window:

| Drain | Way out |
|---|---|
| the household's keep, wages, stipends | let a retainer go (House, Court) |
| allowances to the family | cut the allowances (House, Purses and the will) |
| tutors | end a tutor's lessons (Dynasty, Upbringing) |
| building, hastening, gangs | pause what is being built (Worlds) |
| fleets, hulls, fuel, crews | lay hulls up (Military) |
| interest, loans, bonds | pay down what is owed (House, Purses and the will) |

Where fewer than two fit, the head's own purse is offered first (if it holds anything), then selling stores on the Exchange,
then borrowing. End Year still asks before a year that would end below nought (docs/PLAYTHROUGH.md 6).

The forecast cannot see what the year's events cost: suits lost, answers that cost, raids. So the treasury at each year's end
is kept three years back (`TreasuryTrend`, world counters `treasury_end:1` to `:3`), and when the forecast gives no warning but
the treasury has fallen at each of the last two years' ends, and would run out within three years at that pace, the band says
so instead ("The treasury has fallen two years running, from 4,700 credits to 3,400 credits to 2,100 credits. At that pace it
runs out within 2 years."), with the same ways out. The New Man's ten years in the review, 4,700 down to 980 mostly by suits
lost, is the case it is for.

## A fallen house (`FallenHouse`, content/events/fallen.json)

The player's house holding no world where it held one when last looked raises the flag `the_last_world_lost`, marked as news.
It is looked at as the year opens, after the fleets have taken what they take (`FallenHouse.Check`), and again at the year's end
for a world given up in the year (`FallenHouse.Tick`). The report The Last World Lost (a set piece, `"moment": true`) is then
drawn first among that year's reports, and once, instead of waiting on the year's one draw: the persona playtest lost its last
world in Year IX and the report never came, that year or the next (docs/PERSONA_PLAYTEST.md, D2). Its card stands in front after
End Year too (`YearMoments.CardAt` is the weight of the last world lost), and the loss is written into the head's life. It says plainly what happened and the roads back the game already has: a command by service
(Military), a marriage into a house with land (Dynasty), a grant of a world petitioned for (Worlds), or the money to buy one
(House, Purses and the will). The answers are how the head takes it: swear the house will hold land again (Strain +4,
legitimacy +2), say nothing and work, or tell the household a house is its people (Strain −4, legitimacy −3). The flag comes
down at the end of the year after.

## Tests

`tests/GoalTests.cs`: every written start has a goal with steps in its first year; The New Man's goal gives way to his
ambition once the house is seated; the Old Lion's goal is over once the seat passes and says whether every world was kept; a
world saved before the start was kept shows the ambition; no aim at the Academy; the warning's figures, words and ways out;
no warning while the treasury lasts three years or grows; a treasury falling two years running warns at its own pace, and the
yearly record keeps three years; the fallen-house flag is raised for the year after and only then,
and the report is eligible while it stands; a sandbox is shown no aim, and the warning alone while there is one.
`tools/browser/aim.js` checks the plate, its close, Options and the new-saga screen in a browser.

`tests/PostsAndAimsTests.cs`: a new head is given the first aim that fits once the start's goal is over, its year counted from the
year after; an aim met is said for a year and the next given, not the same again; the aim read from the house (no world: land; in
debt: money; failing all, a house left greater); the ambition waits where it would pull against the aim; the lawful heir can be
named, first in the list and at no cost, and the step ticks and goes to Dynasty, Ambitions; a save made before aims were kept
loads. `tests/FirstStepsTests.cs`: The New Man's first years tell him to spend nothing his aim saves.

## Not done

- No reward when a goal is reached beyond the plate turning to the next aim and saying it was done.
- The aims are not written content: their titles and steps are in `HouseAims`, and an event chain for each (Imperator's missions
  have their rewards and branches) is not done.
- No dynasty score charted against the other houses, and no optional end year with a final ranking.
- The warning does not name what drained the treasury in the years behind (the Chronicle has each year's), and it does not see
  a war's cost coming or a loan falling due.

**Rich again is reckoned against the Reach (2026-12-16).** Every house grows richer as the years go on: in a twelve-year Fallen House
run the middle house of the Reach went from 9,400 to 33,500 credits of worth. A fixed figure of 15,000 was reached by waiting, and the
house was "rich again" in year 5 while 23rd of 31. The bar became 15,000 or the worth of the middle house of the Reach as the year
opened, whichever was more. **It no longer moves (2026-12-24):** two buyers of the price trend gave the aim up because the figure rose
every year. It is set once, the first time the house's worth is reckoned: half as much again as 15,000 or the middle house then, whichever
is more, and never less than half as much again as the player's own house began with (`AmbitionSystem.SetRestoredBar`). Checked in
`tests/FallenHouseFindingsTests.cs`.
