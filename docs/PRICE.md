# What would people pay?

A price test, run beside the persona rounds: what different kinds of player would pay for each version of the game, and which fixes and
features would raise that most. The work then goes to the top of that list, and the next round says whether it paid. (The owner's idea,
taken from their other game, First Citizen, 23 December 2026.) The page to look at is `docs/price/index.html`.

**The buyers are AI players acting a part, not customers.** Trust the direction and the gaps between versions; do not set the Steam price
from the dollar figure alone.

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
<!-- end prices -->

## What would raise it most

<!-- raises -->
<!-- end raises -->

## Prices to measure against

US list prices, looked up on 23 December 2026: Suzerain about $19.99 (worked out from a sale: [Steambase](https://steambase.io/games/suzerain/price)),
Star Dynasties $30.99 ([SteamDB](https://steamdb.info/app/1194590), a snapshot of August 2025; a dynasty strategy game in space, so the nearest),
Old World $39.99 ([SteamDB](https://steamdb.info/app/597180)), Stellaris $49.99 ([SteamDB](https://steamdb.com/en/tools/steam-price-history/281990-stellaris)),
Crusader Kings III $49.99 ([SteamDB](https://steamdb.info/sub/452685)).

