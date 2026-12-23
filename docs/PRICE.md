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
| Version | Grand strategy | Story | War gamer | **Average** | Buy at $9.99 | at $14.99 | at $19.99 | at $29.99 | Refund |
|---|---|---|---|---|---|---|---|---|---|
| 5 Dec | $23.00 | $7.00 | $9.00 | **$13.00** | 50% | 32% | 20% | 7% | 44% |
| 16 Dec | $33.00 | $10.00 | $14.50 | **$19.17** | 65% | 48% | 33% | 17% | 30% |
| 18 Dec | $37.00 | $22.00 | $16.50 | **$25.17** | 82% | 69% | 52% | 24% | 18% |
| 22 Dec | $35.00 | $14.00 | $14.50 | **$21.17** | 71% | 55% | 38% | 18% | 26% |
| 23 Dec, early | $37.00 | $18.00 | $16.00 | **$23.67** | 78% | 64% | 46% | 22% | 20% |
| 23 Dec | $33.00 | $21.00 | $19.00 | **$24.33** | 82% | 69% | 52% | 22% | 18% |
<!-- end prices -->

## What would raise it most

<!-- raises -->
| # | Fix or feature | Who asked, and what it adds to their price | On the average | Where it stands |
|---|---|---|---|---|
| 1 | A battle that nearly fills the screen, with ships that show their damage | War gamer $5, Grand strategy $3 | $2.67 | Built, not out yet |
| 2 | Rivals that fight back: they gather fleets, relieve sieges, call allies and rebuild | Grand strategy $5, War gamer $3 | $2.67 | To do |
| 3 | A written plot for every start, 8 to 12 linked scenes with endings set by your choices | Story $5 | $1.67 | Next: campaigns |
| 4 | Courtship and marriage as written scenes | Story $3.5 | $1.17 | To do |
| 5 | Different opening events in every saga | Grand strategy $3.5 | $1.17 | To do |
| 6 | Positions, reserves, targets and ground that matter in battle | War gamer $3.5 | $1.17 | To do |
| 7 | A map kept clear while you give orders | Grand strategy $1.5, War gamer $1.5 | $1.00 | Built, not out yet |
| 8 | A pay-off when an aim is met, then a choice of harder aims | Grand strategy $2.5 | $0.83 | To do |
| 9 | Bigger wars early: a start already at war, with allies and several fronts | War gamer $2.5 | $0.83 | Next: campaigns |
| 10 | People answer back after a choice, and quote it later | Story $2.5 | $0.83 | To do |
| 11 | Family turning points always come as scenes, never as a line in the log | Story $2 | $0.67 | To do |
| 12 | Four times the words for events that repeat | Story $2 | $0.67 | To do |
| 13 | More a poor house can afford in its first year | Grand strategy $2 | $0.67 | To do |
| 14 | Sieges as decisions: blockade, bombard or storm | War gamer $2 | $0.67 | To do |
| 15 | Each saga opens by playing how you came here | Story $1.5 | $0.50 | Next: campaigns |
| 16 | Forecasts that count everything that will happen | Grand strategy $1.5 | $0.50 | To do |
| 17 | Portraits that match the person: age, likeness, children, feeling | Story $1.5 | $0.50 | To do |
| 18 | Ships and captains with histories and honours | War gamer $1.5 | $0.50 | To do |
| 19 | Taking the capital or breaking a house shakes the Republic | War gamer $1.5 | $0.50 | To do |
| 20 | A story mode, where the steward runs the accounts | Story $1 | $0.33 | To do |
| 21 | Ask before a peace is accepted, and show how every plot ends | Grand strategy $1 | $0.33 | To do |
<!-- end raises -->

## Prices to measure against

US list prices, looked up on 23 December 2026: Suzerain about $19.99 (worked out from a sale: [Steambase](https://steambase.io/games/suzerain/price)),
Star Dynasties $30.99 ([SteamDB](https://steamdb.info/app/1194590), a snapshot of August 2025; a dynasty strategy game in space, so the nearest),
Old World $39.99 ([SteamDB](https://steamdb.info/app/597180)), Stellaris $49.99 ([SteamDB](https://steamdb.com/en/tools/steam-price-history/281990-stellaris)),
Crusader Kings III $49.99 ([SteamDB](https://steamdb.info/sub/452685)).

