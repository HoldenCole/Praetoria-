# Law and office

What a person may order, at each level and in each job, and what becomes of a law once it is made. The owner, 2026-12:
"Now let's look at specific laws, decisions, and more that can be done at different levels and at different jobs. Flesh out
how the laws system works (use CK2 & CK3 mods for inspiration)."

Three things are kept apart:

- **A law** stands until it is changed. It is moved a step at a time, settles for some years, and the estates have a view of it.
- **A decree** (an edict) lasts a few years, or is **a decision**, done once. Its cost is paid when it is issued.
- **A duty** is work done every year by whoever holds the post or office (docs/HOUSEHOLD.md, docs/LADDER.md).

## 1. What was missing

There were 36 laws and 18 decrees. Decrees belonged to the head of a house, the consul and the holders of extraordinary powers;
only two rungs of the ladder had one. A quaestor, a governor, a captain, a bench leader, the Admiral, the Treasurer, the Speaker
and the six posts of the council had none. And a law, once paid for, simply worked: an estate that hated it sulked, and kept it.

## 2. Who may order what

Laws marked * are new, and every decree from "the council" down is new unless it is marked "before".

| Level | Position | Laws it sets | Decrees and decisions |
|---|---|---|---|
| The house | Head of a house | The Dues, the Levies, the Hall, the Household Guard, the Household's Wages, the Head's Word*, the Children of the House* | An amnesty, a muster, a forced loan, a remission of the dues, a sumptuary edict, a day of games (all before) |
| | Holder of worlds | Tariffs, Labour, Justice, the Franchise, Arms in the House* | (as head) |
| The council | Steward | The House's Granaries* | The council's books called in; the granaries filled |
| | Marshal | The Marshal's Drill* | War games; a watch on the walls |
| | Chancellor | Petitions to the House* | A letter to every house; a feast for the household |
| | Spymaster | Informers | Every door listened at |
| | Envoy | The Envoy's Table | A house kept open at the capital |
| | Advocate | The House's Counsel | The house's record defended |
| The region | First house of a region | March Law, Settlement | A progress; a cordon across the lanes; a great fair; the region's levy |
| A rank in a service | Judge | | A circuit of the region; the gaols heard and cleared |
| | Governor | | A census of the region; public works |
| | Officer of the navy | | The patrols doubled; a recruiting round |
| The ladder | Quaestor | | The accounts nailed to the door; the collectors sent out early |
| | Aedile | | The markets (before); weights and measures tested |
| | Praetor | | The strict letter, or equity (before); the breakers of the Acts summoned |
| A commission | Admiral | Fleet Doctrine, Orders for the Merchant Lanes* | A grand review; merchantmen in convoy; the press gangs |
| | Treasurer | The Exchanges | A fresh coinage; the Reach's stores opened |
| | Speaker | Standing Orders | A sitting through the night; the galleries cleared |
| The bench | Leader of a bench | The Platform, the Bench's Discipline* | The bench's purse; an oath of the bench; an open house |
| The Reach | The chair | The Tolls, Letters of Marque | A corn dole, a requisition, a moratorium, maximum prices, the lanes closed, a public holiday (before) |
| | The Senate | Fifteen Acts | |
| | Extraordinary powers | | Proscriptions, rule by decree, a levy in mass (before) |
| | The Emperor | The Imperial Edict | A donative; the throne goes among the worlds; and every decree of the state and the powers |

That is 44 laws and 53 decrees. One person may have two decrees in force from each position they hold (a head under "one word,
and no other", three). A decree may **ask** for something first, such as a war or a lawless region, and the window says so.
A region's decree falls on every house's worlds in that region. Other houses and magistrates use all of it, each for a reason
written beside the decree.

## 3. What becomes of a law

**Grip.** How firmly a house's laws are kept: 20, and 1 for every 5 legitimacy, and what the Head's Word gives (−6 to +16). The law
on the Head's Word does not count toward keeping itself.

**Defied.** When a law of the house, its worlds or its region is made, each estate that minds it by 10 or more is weighed: how much
it minds the law, less half of what it thinks of the house, and 10 more if the law moved two steps at once. If the strongest of
them is above the grip, the law is on the books and **does nothing**, and unrest rises by 1 a year on every world of the house.
There is no dice roll in it, and the window says which estate would do it before the law is made. A law already kept is defied
only if the estate gets 6 above the grip.

| Answer | Costs | And then |
|---|---|---|
| Force it | 4 manpower, and 2 for each world | The law is kept for 6 years at least; +6 unrest on every world; the estate thinks 8 the worse of the house |
| Bargain | 400 credits, 200 for each world, and more the stronger they are | The law is kept for 6 years at least; the estate thinks 6 the better |
| Strike it | 2 legitimacy | Back to the custom; the estate thinks 4 the better |
| Wait | Unrest | After 3 years at the least, it gives way if the grip is the stronger |

**Settled.** A law kept for 10 years is the custom of the place. Whoever minded it minds it half as much, the house gains by
that, and moving it costs 1 influence more.

**Breaking an Act.** Eight Acts of the Senate can be quietly broken by one house on its own worlds and in its own dealings: the
Levy of the Reach, the Usury Law, the law against Forestalling, Hired Companies, the Corn Law, the Land Law, the Law of Service
and the Navigation Act. The chance of being found is 8 in the hundred a year, more where the bench of magistrates is trusted or
the praetor is upright, less with a spymaster. Found, the house pays a fine to the holder of the capital, loses 3 legitimacy, and
is watched for 8 years. A praetor may summon the breakers. Other houses break Acts too.

**Told in scenes** (`content/events/laws_kept.json`): *The Notice With No Reader* and *The Clerk Who Would Not Write* (a law
defied, answered in the scene at the same prices), *They Queue Before It Is Light* (it gave way), *The Child Who Asked When* (it
settled), *Two Sets of Books* (an Act broken, and found out).

## 4. Where it is seen

- **Laws, Positions**: every position in the Reach, who holds it, what it sets and what it decrees, and which are yours.
- **Laws, Your laws**: a skull on a choice an estate would not keep, the sum behind it in the tooltip, and the three answers beside a law
  that is defied.
- **Laws, The Reach**: "Break it quietly" beside an Act that one house can break.
- **Laws, Edicts**: decrees grouped by the position you issue them from, with a region to choose where one is needed.
- **House, Council**: what each post lets you decree.

## 5. Where the ideas came from

Ideas only: no names, words or pictures were taken, and these were read as search summaries, not page by page.

- Crown authority as a thing that is won and lost, and vassals who will not have a law: [CK2Plus](https://admin-forum.paradoxplaza.com/forum/threads/how-factions-work-in-ck2plus.845634)
  and [Submission to Authority](https://steamcommunity.com/sharedfiles/filedetails/changelog/2451533084). Here: grip, and defiance.
- Many small laws with a reason to choose each side: [Immersive Realm Laws](https://catalogue.smods.ru/?p=295177). Here: the eight new laws.
- Powers that belong to a Roman magistracy: [Roman Government](https://catalogue.smods.ru/?p=101657) and
  [The Fallen Eagle](https://steamcommunity.com/sharedfiles/filedetails/changelog/2243307127?p=3). Here: decrees for each rung.
- A form of government that changes what may be ordered: [Governments +](https://catalogue.smods.ru/archives/89626). Here: the throne's decrees.
- Court positions with decisions of their own: [Council Advisors](https://steamcommunity.com/sharedfiles/filedetails/changelog/2754449789). Here: the six posts.

## 6. Not built

- A faction of houses that forms to demand a law, beyond a bench's platform and an estate's petition.
- Decrees that fall on one named world.
- The head of a breakaway state decrees on their own worlds only (docs/EDICTS.md).

## 7. Files

`src/Core/Systems/LawLife.cs`, `src/Core/Systems/EdictSystem.Jobs.cs`, `src/Core/Presentation/Positions.cs`,
`content/politics/laws.json`, `content/politics/edicts.json`, `content/politics/edicts_by_job.json`, `content/events/laws_kept.json`,
`src/Web/Components/LawsScreen.razor`, `PositionsPanel.razor`, `EdictsPanel.razor`, `tests/LawLifeTests.cs`, `tests/EdictTests.cs`.
