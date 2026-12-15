# The economy — depth pass (GDD §17)

What a house is worth, where its coin comes from, and what it can do about it. Everything here is RNG-free and
id-ordered: a turn's ledger is exactly reproducible from a seed. The engine lives in `Economy.cs`, `Wealth.cs`,
`EconomyCommands.cs`; the data in `content/holdings` and `content/businesses`.

## The ledger

Every turn each house's **ledger** is computed line by line (`Economy.Compute`) and the net applied to its treasury
(`Economy.Accrue`). The resource strip's forecast and the House screen's ledger read the same lines, so what is shown
is what will happen.

| Line kind | Source |
|---|---|
| `world` / `station` / `claim` | a holding: specialization yield, buildings, population → manpower, the tithe, contiguity, the belt; scaled by prosperity; halved under blockade; manpower throttled by unrest; less a hundred credits if the governor hates the head |
| `venture` | a business: yield × level + flat yield − upkeep × level; scaled by the world's prosperity; halved when the world's holder is at war with you or besieged; less the charter owed |
| `charter` | credits paid by another house's venture on a world you hold; none while the two houses are at war |
| `tolls` | two hundred credits for each chokepoint whose world you hold (`docs/GALAXY.md`) |
| `escort` | a fortress world (specialization defense ≥ 0.4) earns a hundred credits per neighbouring system another house holds and is at peace with, up to three hundred: ships pass under its guns and pay |
| `court` | two hundred credits and an influence for holding the capital |

A governor's hand is in the `world` line too: a hostile governor (disposition ≤ −20 toward the head) skims a hundred credits, an
able one (administration ≥ 3) adds a hundred, and a governor who hates the head (≤ −40) drags the prosperity target down ten.
| `loan` | this turn's instalment |
| `interest` | a hundred credits per house paying down a loan your bank holds |
| `fleet` | fleet upkeep (forecast only; the fleet system charges it) |

## The rings

A holding's ring (`docs/GALAXY.md`) changes its ledger: the core adds a hundred credits per peopled world and doubles the charters
its holder collects; prosperity targets carry the ring's offset (core +10, rim −10); unrest drifts with the ring; a
region's lawlessness taxes credits and materials from holdings and ventures alike (half at 100); a world in revolt
yields nothing but its upkeep; the capital's holder keeps the court (two hundred credits, an influence).

## Holdings: prosperity

Every holding has **prosperity** (0..100, par 50). It scales credit and material output: a world at 100 yields half
again, a world at 0 yields half. Each turn it moves up to five points toward a target:

```
50 + 4 × governor's administration + 3 × buildings − unrest/2 − 4 × tithe credits bonus
   − 30 if blockaded + 2 × levels of ventures working the world
```

So the lenient tithe (−100 credits) lifts prosperity by 4, the harsh tithe (+200) drags it down by 8; a skilled governor is
worth more than a building; a thriving world (≥ 75) also grows a point of population faster. **Investing** (600 credits)
lifts a holding by 15 at once — the steward's lever when a world languishes.

## Asteroid belts and claims

Systems may carry a **belt** (`"belt": n` in the galaxy file, 0..3). The richness is also the number of **claims** the
belt supports. A claim is the smallest holding there is (`kind: claim`, specialization `belt_claim`): 600 credits and 4
materials to stake, 2 materials a turn plus the belt's richness, an exotic a turn from a rich belt, a hundred credits of upkeep.
A house may stake where it holds something or next door to it — or anywhere at all if it holds nothing, which is the
landless house's first rung back. Eight systems of the Reach have belts.

## Ventures (businesses)

A **venture** is property that is not land. It is founded in a system for a cost, pays its owner by its kind and
level, can be expanded, can be sold for six-tenths of its book value, and pays a **charter** per level each turn to
whoever holds the planet there when that is another house — so holding a busy world pays, and a landless house's
company always has a landlord. No charter is paid while the two houses are at war, as a province's dues are not (the
playtest of 2026-12, W11: one side paid the charter through a war while the other paid nothing; `Economy.CharterPaid`). Where a kind may be founded is data (`requires`): a peopled world, a belt, a hub of
three lanes, a world of your own, a title rank, a planet class, a specialization.

| Kind | Needs | Pays |
|---|---|---|
| Trading Company | a peopled world | credits |
| Mining Concern | a belt | materials, a little coin |
| Shipping Line | a hub of three lanes | credits, influence |
| Merchant Bank | your own world, a count's rank | credits, influence; holds other houses' loans |
| Salvage Guild | a barren, frozen or belt world | materials, an exotic |
| Spice Syndicate | a research world | credits, an exotic |
| Convoy Guard | a peopled world | credits; costs people |
| Academy Patronage | your own peopled world | influence |

The two landless houses of the Reach each start with one. NPC stewards found one where the catalog lets them when they
have coin to spare, expand the one they have, stake claims near home, and invest in a slack world.

## The action pools

The per-turn action pools (GDD §9) are a constraint now: the player's cap is six, regenerating two influence, two
treasury actions and one agent a turn (was nine and 3/3/2). A proclamation (three influence, two agents) or a war
(two influence) is saved for, not spent on a whim.

## Loans

The standing loan: borrow 2,000, owe 2,600, pay 400 a turn whether the ledger can bear it or not. The lender is the house with
the strongest bank, if any (it takes a hundred credits of interest a turn); otherwise the caravaneers' counting-houses. A house
in debt cannot borrow again; it can clear the debt in one payment. NPC stewards borrow at −500 credits and repay when
flush. Content reads `in_debt`.

## House wealth

One number for what a house is worth, reckoned and ranked every turn (`Wealth.Of`, `House.Wealth`):

```
credits + every good in store at this year's price (influence at 4)
+ 30 + prosperity/5 per world (+ what is built on it) + 12 per station + 8 per claim
+ each venture at six years of its earnings + half of what is sunk in works half built + shares and bonds
+ what is lent to other houses − what is owed them − debt
```

Tiers are relative (GDD §17 "gated behind wealth"): destitute below zero, else by rank among the houses — the top sixth
opulent, the next quarter rich, the middle comfortable, the bottom quarter poor — so a rich age does not make every
house opulent, and *The Arms Broker* still finds only the rich. The player's rank is the counter
`wealth_rank`, the richest house the flag `richest:<house>`; the Steward reports your standing, the House screen shows
the table.

## Engine flags and counters for content

`business:<kind>`, `business:any`, `claim_holder`, `in_debt`, `richest:<house>`; counters `wealth`, `wealth_rank`,
`claims`, `ventures_founded`, `loans`, `investments`. Five venture events ship in `content/events/ventures.json`.

## Houses that fall

A house that has lost everything is not left as a debt frozen in the ledger (`HouseSystem`, every end of turn, NPC
houses only — the player's ending is the saga's):

- **Struck from the rolls** — no living member, no world, no venture, no hull: the name ends, its wars with it.
- **The free hold folds** — a free-hold house whose last world was taken has no reason to exist; its people and its
  guard pass to whoever holds the world now, as the buy-back already did.
- **Enters the service** — a landed name made landless, penniless and hull-less waits twelve turns
  (`landless_since:<house>`), then enters the service of the richest landed house of its culture (or the court): its
  characters become that house's retainers, its debts are written off, its name is struck.

The counter `houses_fallen` counts them. Before this rule a third of the Reach's "insolvent" houses at turn sixty were
such names, frozen at the credit floor; after it, four to seven of some thirty-three houses are in the red, and they are
houses with a world in revolt or a loan to work off — a game still to play.

## The fief, and who grants it

A landless house with legitimacy twenty or more petitions for a fief (three influence). The grantor is the court if it
holds a world beyond the capital, else the greatest landed house at peace with the petitioner (two worlds at least,
never a free hold); the grantor's head must think well of the petitioner (disposition ten), so a landless rival courts
them first. The grantor's least peopled world changes hands, the petitioner rises a baron, the grantor gains five
legitimacy for the generosity. Fortress worlds, meanwhile, earn a hundred credits for the garrison and a levy of manpower on top of
their escort fees, so a march lord is marginal rather than broke.

## The strategic three

Not every world has everything (GDD §17). Three resources come only from **deposits** the galaxy placed — `deposits` on a
system in the galaxy JSON, resource → richness 1..3 — and the Reach has nineteen: helium-3 in nine gas giants' clouds,
rare earths in six belts, isotopes in four dead or forge worlds, most of them on the rim.

| resource | from | for | on the open market |
|---|---|---|---|
| **helium-3** | Helium Skimmers (building) or a Skimmer Fleet (venture) on a giant | fuel: a navy of two hulls or more burns one a turn per three hulls | yes, 600 credits + scarcity |
| **rare earths** | a belt claim in a rare-earth belt (one, two at richness 3), or a Rare-Earth Refinery | cruisers, carriers, battleships, the orbital foundry, the exotics lab, the sensor array | yes, 900 credits + scarcity |
| **isotopes** | Isotope Works (building) or an Enrichment Concern (venture, count or better) | battleships, bastion guns, the planetary arsenal | **never** — a deposit, a venture or an event |

A deposit building or venture yields its listed amount × the deposit's richness; a belt claim brings up the belt's rare
earths as well as its ore. **Fuel**: `FleetRules.FuelHullsPerUnit` (3); short, readiness slides fifteen a turn, no fleet
of the house may sail, and the player hears of it through `fuel_short` (*Dry Tanks*). Tanks start part full (ten plus two
a hull). **The open market** (`ProcureCommand`): credits alone (no pool point) buy helium-3 or rare earths at the base price plus
two hundred credits for every producer short of four — so a Reach where one house skims pays double, and a rich house without a
deposit can still buy its way in. The exchange trades them too (and sells isotopes, 600 credits each, but never buys).

Rival stewards buy fuel before they spend a pool point on anything else (three turns' worth when the coin is comfortable,
one when it is not), work a deposit before anything else they could build, value a strategic yield at its exchange worth
when choosing a venture, sell a hoard, and buy the rare earths a heavy hull wants. The yards lay down no hull the tanks
could not carry three turns, and no navy out of proportion to its worlds (ten hulls, plus six a world and one a station
or claim). Wealth counts stocks at this year's price, as the ledger does (docs/MONEY.md, "One ledger").

Flags for content: `deposit:<res>` (a world or claim of yours sits on one), `unskimmed:helium3` (a world or claim of yours over helium-3 that no venture, work or plant skims yet: *The Skimmer Barons* waits on it), `strategic:<res>` (you hold a unit),
`fuel_short`; counters `deposits_held`, `procured`, `fuel_short:<house>`. Conditions: `wealth` (tier compare) and
`deposit`. Six events ship in `content/events/resources.json` — *Dry Tanks*, *The Skimmer Barons*, *A Vein of Rare
Earths*, *The Arms Broker* (rich, no isotopes: buy from a man with a false name), *The Fuel Contract*, *The Embargo*.

## The scale of things (2026-12-05)

The players' wish 14 (the reader of science fiction, S10): "science and scale that do not hold". Three things: what a hull costs
against what a building costs, the people of the Reach over thirty years, and a word on fuel and travel. `dotnet run --project
src/Tools -c Release -- scale --scenario all --seeds 2` prints the first two (`ScaleProbe`, docs/TOOLS.md); `tests/WishScaleDTests.cs`
holds them.

### A hull against a building

All in at the usual prices (a good at its base price on the Exchange, influence at four), in credits. A hull is raised at once
from the house's stores; a building or a work is paid by the year as it rises.

| | Before | Now | Against a barracks quarter (4,100) | Against the slipways (3,700) | For each point of attack and defence |
|---|---|---|---|---|---|
| Corvette | 750 | 750 | 0.18 | 0.20 | 375 |
| Frigate | 1,700 | 1,700 | 0.41 | 0.46 | 425 |
| Cruiser | 3,800 | **4,550** | **1.11** (was 0.93) | 1.23 (was 1.03) | 650 (was 543) |
| Carrier | 6,100 | **7,150** | 1.74 (was 1.49) | 1.93 | 715 (was 610) |
| Battleship | 10,600 | **12,100** | 2.95 (was 2.59) | 3.27 | 864 (was 757) |

Beside them: the cheapest building 1,300 (a supply depot, a granary), the dearest 10,000 (a patronage office); the least great work
13,400 (the Moon-Port), the middle one 25,300 (the Orbital Ring), the dearest 52,550 (the Lighthouse of the Lanes).

The ratios chosen, and why:

- **A cruiser costs more than a barracks quarter, and more than the slipways that lay its keel, but not half as much again.** A
  cruiser is a ship of the line: armour, a reactor, drives, sensors and its crews, laid down at once. A barracks quarter is a
  garrison's lodgings, drill fields and armouries inside a city's walls. Before, the cruiser was the cheaper (0.93), and at the
  shipyard it read as 400 credits against the barracks quarter's 1,600, because a hull's credits are the least of its price. The
  heavy hulls now take half as much material again (a cruiser 15, a carrier 21, a battleship 30; their credits, crews and strategic
  goods are as they were): it is their hulls and armour that are heavier, and materials are what a house's worlds make, so a house
  pays for them in its own goods rather than in coin it has not got. Over ten years in commission a cruiser costs more again: 200 a
  year to keep against the barracks quarter's 100, and a third of a helium-3 a year.
- **Each heavier class costs more for each point of attack and defence it brings** (375, 425, 650, 715, 864). A heavy hull is bought
  for what it puts in one place under one commander, whose cap counts hulls and not points; it is not the cheap way to buy
  strength, and a screen of corvettes is.
- **A battleship costs about three barracks quarters, and less than the least great work.** A great work is a city, a ring or a
  lattice raised over four to twelve years; a battleship is the greatest thing a yard makes in a year. The middle great work is two
  battleships, the dearest four.
- **A corvette costs less than any building**: a patrol boat, against a granary for a world.

**Where a reader sees it.** A hull's plate at the shipyard gives its price all in beside its bundle ("400 credits, 15 materials, 5
manpower, 1 rare earths: about 4,550 in all at this year's prices"), the House window's build table gives a building's under its
bundle ("about 6,300"), and the system panel gives a work's ("about 4,100 in all"), each from this year's market
(`Economy.WorthOf`), so that a hull and a building can be laid side by side.

### The people of the Reach over thirty years

A world's people are points; its citizens are two million times the square of the points, times its habitability and its ring
(`Census`). B13 (docs/PERSONA_PLAYTEST.md) made a point of growth a share of the people (one in the hundred) rather than a whole
point, and a siege stop growth. Measured with a passive player, two seeds of each of the eight starts, as it now stands:

| | Year 0 | Year 10 | Year 20 | Year 30 |
|---|---|---|---|---|
| Worlds settled | 24 to 26 | 23 to 26 | 24 to 26 | 24 to 26 |
| A world's points: least, middle, most | 4 to 8, 18 to 22, 50 | 4 to 12, 22 to 26, 50 | 4 to 16, 28 to 33, 50 to 64 | 4 to 15, 33 to 40, 60 to 64 |
| The middle world | 417 to 468 million | 552 to 731 million | 818 million to 1.16 billion | 1.06 to 1.71 billion |
| The largest world | 6.96 to 7.33 billion | the same | 7.33 to 8.25 billion | 7.33 to 11.4 billion |
| The Reach | 25.7 to 30.4 billion | 28.9 to 39 billion | 40.5 to 56 billion | 53.7 to 70.3 billion |
| Worlds at their most | 2 to 4 in 50 | the same | 8 to 22 in 50 | about half to two-thirds |

The range holds: no world past about twelve billion (Earth holds eight), the middle world a billion or so at thirty years, the Reach
a little more than doubled (2.1 to 2.3 times, two and a half to three in the hundred a year: a frontier filling, faster than any
nation of Earth has grown for long, but not past belief for settled space). Before the change below, the Reach at thirty years was
55.9 to 72.1 billion and the largest world 12.1 billion.

What did not hold was one world at a time. A house that stacked every law and edict that speeds the people (homesteads, land for
settlers, settlers' grants on the world, the commons' favour, a thriving world) had a growth of five or six, and a world of 2.62
billion became one of 5.7 billion in seven years: B13's case over again. **A settled world (past the settlers' floor of 25 points)
now grows by three in the hundred of its points a year at the most** (`Economy.MostGrowthPctOfPeople`), about six in the hundred of
its citizens, a doubling in twelve years. With the cap the same world went from 2.91 to 4.54 billion in seven years, and in the
three starts measured no world of a billion or more grew by more than 0.58 of itself in seven years (before, 1.17). A colony under
the floor fills by settlers as before (a world of 19 million can hold 75 million seven years on), a siege still stops growth, a law
that slows the people slows them as before, and a world of 40 at the usual growth of two still gains 0.8 of a point a year.

**The cap reaches down to ten points (2026-12-11).** The cap above was kept for worlds past the settlers' floor of 25 points, so a
world of 15 or 20 points, four to eight hundred million people, was still a "colony" to it: with the laws of a free port and a
growth of four it gained a whole point a year, 14 in the hundred of its citizens, and the persona's Lesser Marrow went from 456
million to 1.07 billion in fifteen years (round 3, paradox 26). Every world past ten points (`Economy.SettledAt`, two hundred
million people on a terran world of the middle ring) is now held to three in the hundred of its points a year: about six in the
hundred of its citizens at the most, whatever is stacked on it. At the usual growth of two nothing changes for a world of 17 points
or more, and a world of 11 to 16 gains a little less (a world of 15, 0.45 of a point where it was 0.5). A world of ten points or
fewer still fills by settlers. A point of growth is a share of the scale, not of the citizens: the citizens go by the square of the
scale, so a world that gains one in the hundred of its points gains about two in the hundred of its people.

**What it did to the economy** (`econ --seeds 2`, the Old Lion's Reach, every house; the middle house at year 30, hulls and
treasury). The hull prices and the cap moved it by less than the seeds move it: standard money with no wages, 87 hulls and 4,737
credits with the one ledger alone (docs/MONEY.md), 87 and 4,725 with the dearer hulls, 86 and 4,742 with the cap too (92 and 5,129
before any of this work). No row has more than one house in sixty in the red, as before. The AI raises the heaviest class it holds
twice the goods for, and with the dearer heavy hulls it raises as many hulls as before.

### Fuel and travel

In the glossary (content/academy/academy.json, under War): *Lane* (one of the few ways between two stars; a ship climbs far out of a
star's pull before it can take one and falls as far in at the other end, so a fleet goes a lane in a season or more, two or three a year and one into hostile space, and what the house knows
of a far system is as old as the last ship from there) and *Helium-3* (the fuel of the fusion drives and of the reactors that keep a
crew alive, burned every year in port or under way because a ship's reactor is never let go cold, none for a hull laid up; it comes
only from the clouds of the few gas giants that hold it, or from the Exchange). The engine bears both out, and the test reads it: a
fleet's voyage is the lanes it crosses, each in the months its lane takes (`FleetSystem.Plan`, docs/MILITARY.md, "Several jumps a year"), and the fuel bill counts every hull in commission and none
laid up (`FleetSystem.FuelBillFor`).

## What comes next
Prices, ventures as assets, projects, companies, shares, war bonds and the Senate's and throne's hand on the Exchange are built: see docs/ECONOMY_MARKET.md, section 10, for what shipped and the formulas.
