# The political and economic landscape: a look, and a plan

29 December 2026. The owner asked for a look at both. This is what was found by playing thirty whole games of forty years with a player who
only answers reports (`praetoria landscape --turns 40`; two starts, three shapes of map, small size), by reading the rules behind it, and by
looking at the Senate, the Exchange and the Laws in a game at year 21. **Nothing here is built yet.**

## What works

- **The chamber is contested.** Two motions in three meet a real opposition (a quarter of the votes or more), and only 4% are unanimous.
- **Wealth moves.** The five richest houses hold about 30% of all wealth throughout, and half of the ten richest are replaced in forty years.
- **The law moves.** The law of the Reach changes about 11 times in a game.
- **Money no longer runs away.** The middling house holds about 8,000 credits at year 20.

## What is wrong

| | Found | Why |
|---|---|---|
| **The parties are frozen** | The Populares hold 44% of the Senate in year 1 and 43% in year 41. The Sword holds 4% to 10%. | A house chooses its party by its own house laws, which rivals seldom change. Nothing that happens (a lost war, a hungry year, a scandal) moves a house. |
| **Hardly anyone changes side** | 1.3 houses of 30 cross the floor in forty years. A bench changes its leader about once in four games. | One house may cross each tenth year, and only by a wide margin. |
| **Two parties take every consulship** | The Optimates and the Populares fill 90% of the terms. The Sword and the Factors are there to be outvoted. | Consuls are elected every ten years by the parties' weight, which does not move. |
| **Prices climb, then stick** | From year 11 manpower stands near three times its usual price, materials above twice, helium-3 at its cap. Helium-3 is still at 150 in year 41. | When a good is dear, nobody sets out to make more of it. At year 21 the Reach burned 26 helium-3 a year and raised 10. |
| **So there is no boom and no crash** | The share index only climbs: 102, 139, 162, 187. A good is cornered once in eight games. | The market has shocks but no answer to them, so no glut follows a shortage. |
| **Goods have no place** | One price for the whole Reach. A blockade of the only gas giant shows as a number in a table. | The market is one room. The Great Road is the only trade with a map. |
| **You cannot see any of it** | The map has no view of the parties or of trade. No page says who is rising, who is falling and why. The Exchange lists a price without the usual one beside it. | The screens show the year, not the direction. |

One plain fault besides: a good held down by its **ceiling** can be explained as "the floor no price falls below".

## The plan

Steps 2, 3 and 4 are built (docs/BOOMS.md, docs/REGIONS_TRADE.md). Steps 1 and 5 wait for the owner's word.

1. **Parties that rise and fall.** Each party has a standing in the Reach, moved by what happens: dear bread lifts the Populares, raids and a won
   war lift the Sword, a boom lifts the Factors, a scandal sinks whoever is caught. Houses cross the floor for reasons you can read and use: a
   grudge, a marriage, a favour, a side that is winning. Consuls are elected every five years, and each election has an issue of its own.
2. **A market that booms and breaks.** When a good is dear, houses build to make it; some years later there is too much and the price falls. Helium-3
   shortages end, or start wars over the gas giants. Now and then a boom goes too far and breaks, and somebody is ruined.
3. **A landscape you can see.** Two new views of the map: the parties, by whose worlds follow whom, and trade, by where goods are made and where
   they are short. One page, *The State of the Reach*: who is rising, who is falling, the issue of the year and why, with faces.
4. **Goods with places.** Each region has its own prices. Convoys carry the difference along the lanes, so a blockade starves a region and a
   raider has something to take.
5. **Where money meets power.** A law moves a price and a price moves a vote, and you can stand between them: feed a hungry region, hold back
   the grain, buy the bench that writes the tariff.

Steps 1 to 3 answer everything in the table but the prices by region. Step 4 is the largest, and touches the balance of every start.

## How we will know

The same thirty games, after steps 1 to 3:

- The largest party changes at least twice in forty years, and every party gives the Reach a consul in most games.
- Eight houses or more cross the floor in a game, each for a reason that is written down.
- No good stands at its ceiling for more than five years together, and each of them has a boom and a glut.
- The index falls by a quarter at least once in most games.
- Votes stay as contested as they are, and money stays as tight.

## What steps 2 to 4 changed

Nine games of forty years with `praetoria.dll landscape`, six while tuning and three on the finished build:

- Materials, rare earths, isotopes and helium-3 each rise to about twice their usual price or more and fall to well under it, in every game. Exotics
  still sit low (66 to 101), and are not part of any rush.
- Six to nine rushes a game, two to five of them breaking and ruining the house that led them.
- The Reach's law still changes about eleven times a game. Houses begin about fifty wars on each other, against forty-two before.
- Parties barely move: one or two houses cross the floor, and the Populares are still the largest in nearly every year. That is step 1.
