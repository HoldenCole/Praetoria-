# What would people pay?

A price test, run beside the persona rounds: what different kinds of player would pay for each version of the game, and which fixes and
features would raise that most. The work then goes to the top of that list, and the next round says whether it paid. (The owner's idea,
taken from their other game, First Citizen, 23 December 2026.) The page to look at is `docs/price/index.html`.

**The buyers are AI players acting a part, not customers.** Trust the direction and the gaps between versions; do not set the Steam price
from the dollar figure alone.

## The goal

Set by the owner, 23 December 2026: the game will probably be listed at about $20 next year, so the most the buyers would pay should average
**over $50**, with a high chance of buying and a low chance of a refund. The working marks for those two, until the owner names others, are
**80% buying at $19.99** and **under 8% refunds**.

## How it is done

Four players each act one kind of Steam buyer: a grand strategy player, a story player who reads science fiction, a war gamer, and a
casual strategy player with an hour in the evening. Each plays every build in a live browser, making every choice themselves: the title
screen and the start, three full years at least, and to year six in the two builds they like most. They look at pictures of the screens
as well as the words. Then they put the builds side by side and give, for each, the most they would pay, the chance they buy at $9.99,
$14.99, $19.99 and $29.99, and the chance of a refund within two hours.

The builds carry letters in a random order, each player meets them in a different order, and nobody is told which is newer. From the
second round on, each run has the new version and the one before it as a yardstick: if the yardstick's price has moved, the new price is
moved by as much, and both figures are noted here.

Each player also names eight fixes or features and the dollars each would add to their own price. These are merged below; the gain is
spread over all four buyers, so one nobody else asked for counts a quarter. The gains overlap and do not add up.

To run a round: serve the builds, give the players the brief (`docs/price/BRIEF.md`) and the tools beside it (`d.js`, `open.sh`, `do.sh`),
add the new row to `prices.json` and what they asked for to `raises.json`, then `python3 docs/price/make.py`.

## Results

<!-- prices -->
| Version | Grand strategy | Story | War gamer | Casual | **Average** | Buy at $9.99 | at $14.99 | at $19.99 | at $29.99 | Refund |
|---|---|---|---|---|---|---|---|---|---|---|
| 5 Dec | $23.00 | $7.00 | $9.00 | $12.00 | **$12.75** | 49% | 30% | 17% | 6% | 42% |
| 16 Dec | $33.00 | $10.00 | $14.50 | $14.00 | **$17.88** | 62% | 44% | 28% | 13% | 31% |
| 18 Dec | $37.00 | $22.00 | $16.50 | $17.00 | **$23.12** | 77% | 63% | 45% | 19% | 20% |
| 22 Dec | $35.00 | $14.00 | $14.50 | $13.00 | **$19.12** | 66% | 48% | 31% | 14% | 28% |
| 23 Dec, early | $37.00 | $18.00 | $16.00 | $13.50 | **$21.12** | 71% | 55% | 38% | 17% | 24% |
| 23 Dec | $33.00 | $21.00 | $19.00 | $19.00 | **$23.00** | 78% | 65% | 46% | 18% | 19% |
| 24 Dec | $41.00 | $31.00 | $28.00 | $26.00 | **$31.50** | 87% | 78% | 63% | 27% | 12% |
| 26 Dec | $46.00 | $39.00 | $40.00 | $34.00 | **$39.75** | 90% | 81% | 67% | 33% | 11% |
<!-- end prices -->

24 Dec, both figures: the yardstick (the version of 23 Dec) was priced at $22, $18, $16 and $16 this time, $18.00 on average and $5.00 less than
the last time, so each buyer's price for the new version is moved by as much as theirs for the yardstick fell. As given, the new version was
$30, $28, $25 and $23: **$26.50** on average, and $31.50 as moved. The chances of buying and of a refund are as given, and are not moved.

26 Dec, both figures: the yardstick (the version of 24 Dec) was priced at $29, $17, $15 and $18, **$19.75** on average and $11.75 less than it stood
at. As given, the new version was $34, $25, $27 and $26: **$28.00** on average, up $8.25 with the same buyers in the same sitting, and $39.75 as
moved. The moves add up from round to round, so the moved figure now runs well above what anybody said: judge the $50 goal by the price as given.
At $19.99 the chance of buying went from 39% to 67% and of a refund from 21% to 11%.

## What would raise it most

<!-- raises -->
| # | Fix or feature | Who asked, and what it adds to their price | On the average | Where it stands |
|---|---|---|---|---|
| 1 | Fight the long game's sieges as ground battles, with your family's officers in them, or leave them to the captain | Casual $5, Grand strategy $5, War gamer $4 | $3.50 | To do |
| 2 | More full written stories on the title screen, each with a lead of its own, chapters and several endings | Story $5, War gamer $4, Casual $3 | $3.00 | Four out; more to do |
| 3 | A battle that nearly fills the screen, with ships that show their damage | War gamer $5, Grand strategy $3, Casual $3 | $2.75 | Out |
| 4 | A written plot for every start, 8 to 12 linked scenes with endings set by your choices | Story $5, Casual $4 | $2.25 | Out |
| 5 | Battles you can watch: guns, hits, boarders and wrecks moving in each round | Grand strategy $4, War gamer $3, Casual $2 | $2.25 | Out |
| 6 | Rivals that fight back: they gather fleets, relieve sieges, call allies and rebuild | Grand strategy $5, War gamer $3 | $2.00 | Out |
| 7 | A long family thread for every start, three to five linked scenes that come back every year or two | Casual $4, Grand strategy $3.5 | $1.88 | Out |
| 8 | Deeper battles between fleets: more rounds in big fights, ship types that play differently, wing orders you can see, closer odds | War gamer $3, Grand strategy $2, Casual $2 | $1.75 | To do |
| 9 | Fleets at war that share a star or a lane fight, or the report says why not; an order to hunt | War gamer $5, Grand strategy $2 | $1.75 | Out |
| 10 | The game remembers the written story: nobody guilty, fled, dead, married to you or at war with you acts as if nothing had happened | Story $5, Casual $1.5 | $1.62 | Partly out; more to do |
| 11 | Portraits that match the person: age, likeness, children, feeling | Story $1.5, Casual $4.5 | $1.50 | Out |
| 12 | Rivals with plans you can see, who build and pool navies and ally against a rising house | Grand strategy $3, War gamer $3 | $1.50 | To do |
| 13 | Bigger battles: allied houses in the line, 15 to 40 hulls in wings | War gamer $5 | $1.25 | Out |
| 14 | Full-screen moments for wins, ranks, births and conquered worlds | Casual $3, Grand strategy $2 | $1.25 | Out |
| 15 | No stock card or line twice in one saga; fewer slights, and each one leads somewhere | Story $2, Grand strategy $1.5, War gamer $1.5 | $1.25 | To do |
| 16 | Distinct faces inside a family, with real ages and expressions | Casual $2.5, Story $1.5 | $1.00 | Head shapes and ageing faces are out; more faces to do |
| 17 | Short text on the big buttons, with the sums behind a click; a story view that folds the ledgers away | Casual $2, Story $2 | $1.00 | To do |
| 18 | A won war pays: more kinds of peace terms, a clear way to take the world, and a report when an enemy sues | Grand strategy $2, Casual $1.5 | $0.88 | To do |
| 19 | Courtship and marriage as written scenes | Story $3.5 | $0.88 | Out |
| 20 | Different opening events in every saga | Grand strategy $3.5 | $0.88 | Out |
| 21 | Many more evenings with a spouse, friends and children, by temperament and by what you have lived through | Story $3.5 | $0.88 | To do |
| 22 | Positions, reserves, targets and ground that matter in battle | War gamer $3.5 | $0.88 | Out |
| 23 | Replies that answer what you said; more kinds of slight and request, with real trade-offs | Casual $2, Grand strategy $1.5 | $0.88 | Replies are out; more kinds are built |
| 24 | A map kept clear while you give orders | Grand strategy $1.5, War gamer $1.5 | $0.75 | Out |
| 25 | A personal scene in every year, which follows up an earlier answer | Story $3 | $0.75 | Out |
| 26 | A real economic choice in the first five years of a small house | Grand strategy $3 | $0.75 | To do |
| 27 | An easy setting for Conquest, and a guided first ground battle | Casual $3 | $0.75 | To do |
| 28 | Evenings with anyone close to you, written and remembering, one free each year | Story $3 | $0.75 | Out |
| 29 | More Conquest wars, shorter and longer | Casual $3 | $0.75 | To do |
| 30 | One order for several fleets, with one arrival and the odds together | War gamer $3 | $0.75 | Out |
| 31 | A clear war screen: every battle order above the fold on a laptop, and nothing over the letter or the target | War gamer $2, Grand strategy $0.5 | $0.62 | To do |
| 32 | A pay-off when an aim is met, then a choice of harder aims | Grand strategy $2.5 | $0.62 | Out |
| 33 | Bigger wars early: a start already at war, with allies and several fronts | War gamer $2.5 | $0.62 | Out, as a story |
| 34 | Fewer things at once: a cap on the reports in a year, minor alerts folded away | Casual $2.5 | $0.62 | To do |
| 35 | People answer back after a choice, and quote it later | Story $2.5 | $0.62 | Out |
| 36 | Real scenes when kin plead, a couple elopes, or a spouse's house goes to war with yours | Story $2.5 | $0.62 | To do |
| 37 | Selling stock on the Exchange is not free money | Grand strategy $2.5 | $0.62 | Out |
| 38 | A clear map in wartime, and a page each year of every fleet's moves | War gamer $2 | $0.50 | To do |
| 39 | A simple Senate: one card a motion, with "win this vote" and its price | Casual $2 | $0.50 | To do |
| 40 | A single battle between fleets on the title page, with sides, sizes and ground to choose | War gamer $2 | $0.50 | To do |
| 41 | A story mode, where the steward runs the accounts | Story $2 | $0.50 | Out |
| 42 | A war that pays: plunder, prize ships, money from allies | War gamer $2 | $0.50 | Partly out: wrecks and prizes pay; allied money to do |
| 43 | Every order button in plain sight: the fleet bar, its Send button and the build buttons | Casual $2 | $0.50 | Out |
| 44 | Family turning points always come as scenes, never as a line in the log | Story $2 | $0.50 | Out |
| 45 | Four times the words for events that repeat | Story $2 | $0.50 | Mostly out |
| 46 | More a poor house can afford in its first year | Grand strategy $2 | $0.50 | Out |
| 47 | Sieges as decisions: blockade, bombard or storm | War gamer $2 | $0.50 | Out |
| 48 | The order panel agrees with the map | War gamer $2 | $0.50 | Out |
| 49 | War told through people: named captains and crew, and a scene for the dead | Story $2 | $0.50 | Out |
| 50 | Your answers change what you are, and open choices your deeds have earned | Story $2 | $0.50 | Out |
| 51 | A building list whose buttons cover nothing | Grand strategy $1.5 | $0.38 | Out |
| 52 | A start near a death, so that you can play a succession early | Grand strategy $1.5 | $0.38 | To do |
| 53 | Each saga opens by playing how you came here | Story $1.5 | $0.38 | Out |
| 54 | Fewer figures in the first years, and a year in brief about people | Casual $1.5 | $0.38 | Out |
| 55 | Forecasts that count everything that will happen | Grand strategy $1.5 | $0.38 | Out |
| 56 | Hired captains whose story ends: a parley, a counter-bid, a fate | War gamer $1.5 | $0.38 | To do |
| 57 | Ships and captains with histories and honours | War gamer $1.5 | $0.38 | Out |
| 58 | Taking the capital or breaking a house shakes the Republic | War gamer $1.5 | $0.38 | Out |
| 59 | Three to five picture cards for building, in place of the wide table | Casual $1.5 | $0.38 | Out |
| 60 | A picture that matches the letter for small events | Casual $1 | $0.25 | Partly out; more to do |
| 61 | Ask before a peace is accepted, and show how every plot ends | Grand strategy $1 | $0.25 | Out |
| 62 | Fair odds in the courts: a rich house does not win nearly every suit | Grand strategy $1 | $0.25 | To do |
| 63 | Go back to a story chapter's start, and keep an unanswered chapter waiting | Story $1 | $0.25 | To do |
| 64 | One small win within reach every year | Casual $1 | $0.25 | Out |
| 65 | Reports never cut short above their answers | Casual $1 | $0.25 | Out |
<!-- end raises -->

## Prices to measure against

US list prices, looked up on 23 December 2026: Suzerain about $19.99 (worked out from a sale: [Steambase](https://steambase.io/games/suzerain/price)),
Star Dynasties $30.99 ([SteamDB](https://steamdb.info/app/1194590), a snapshot of August 2025; a dynasty strategy game in space, so the nearest),
Old World $39.99 ([SteamDB](https://steamdb.info/app/597180)), Stellaris $49.99 ([SteamDB](https://steamdb.com/en/tools/steam-price-history/281990-stellaris)),
Crusader Kings III $49.99 ([SteamDB](https://steamdb.info/sub/452685)).

