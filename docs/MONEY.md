# Money

What the owner said (2026-11-22): *"We need to scale credits better. If you're paying a commoner for a position 1-3 for a
position, but your house total is like 24 that math doesn't make sense. Not saying pay them less, but the costs and
economy for credits needs to be rescaled."*

## What changed

**A house keeps its books in hundreds of credits.** A treasury that read 28 reads **2,800**. A hull that cost 12 costs
1,200. A purse of 6 is 600. A house that took in 8 a year takes in 800. A servant of the house's court is still paid
**1 to 3 credits a year**, so a court of seven costs about 14 credits a year against a great house's thousands, and
weighs on a house that clears fifty.

Every amount on every screen, in every report and in every line of the chronicle is 100 times what it was, except
what is truly small.

## How it is done, and why this way

There were two ways to do it.

1. **Multiply every number in the rules by 100**: about 1,100 lines of rules, 900 numbers in the content and 700 lines
   of tests. The economy is reckoned in small whole numbers that round down (a yield of 3 at 85% is 2). At a hundred
   times the size the same sum gives 255, not 200: every house would have been richer by a different amount, and the
   balance tuned over the last months would have moved everywhere at once.
2. **Leave every rule as it is and change what a unit means.** This is what was done.

So in the rules, the content files and the tests, `credits` is a count of **hundreds**. No rule, cost, yield, price or
threshold changed. What a player reads is written by one helper, `Money` (`src/Core/Presentation/Money.cs`), which
shows the books' 28 as "2,800". A test reads the source and fails if a line writes an amount of credits without it.

Below a hundred there are **single credits**: `Resources.Coin`, from 0 to 99 in a treasury. A hundred is broken when
the coin runs out and made when it fills, so the treasury on screen is exact to the credit (2,794 after the court is
paid). Single credits are used only for what is truly small:

| Paid in single credits | Amount |
|---|---|
| A year's wage of one of the commons in the house's court | 1 to 3 (docs/COURT.md) |
| What the scenes of the court cost: a purse for the physician, a year's wage over again for the guard, a pension set aside | 2 to 40 |

A scene pays single credits with `adjustResource` on the resource `coin`.

Since 2026-11-29 an order on the Exchange is paid to the single credit too: every unit of a lot at one price, rounded up for a
purchase and down for a sale, so a lot is its unit's price times its count (see "Which year a figure belongs to" below).

## What this means when reading the files

| Where | A number of credits is |
|---|---|
| The screens, the reports, the chronicle, tool output | credits, as written |
| `content/**/*.json` (`"credits": 3`, a `delta` on credits) | hundreds: 3 is 300 credits |
| The rules (`Treasury.Credits`, `Purse`, `Debt`, `Wealth`, a cost, a price) | hundreds |
| `Treasury.Coin`, `Retainer.Wage`, an effect on `coin` | single credits |
| The docs written before this page | were in the old figures; the amounts in them have been multiplied through, and a figure given "in the books" is in hundreds |

## Which year a figure belongs to, and figures that add up

Built 2026-11-29 from the review against Steam (docs/STEAM_REVIEW.md 8: "In a game about money and standing, two numbers for one
thing make players distrust all of them"). What was wrong, and the cause of each:

| What a critic saw | The cause | What it is now |
|---|---|---|
| Credits −100 in the top bar and −200 in the year in brief at the same moment | Two years. The bar's small figure is the year ahead (the ledger less what goes out this year only), before anything the player does; the brief's is the year just ended, the player's own acts in it. Neither said so. The bar's tooltip listed the ledger with `.Take(12)` and left out the fleets' fuel and what goes out this year only, so it could not add up | The bar says "The year ahead" in words beside its figures; each store's tooltip lists every line of the year ahead (the smallest together, with their sum) and ends with the small figure itself. The brief gives the treasury over the year just ended, named by its year, in three parts that add up to the change: your own acts, the year's turn as the top bar foretold it as you ended the year, and the year's turn besides; and it says the top bar's figure is the next year's |
| A wedding's answer said the treasury holds 1,900, and two lines down 1,925 | A requirement said "it holds" from the treasury's hundreds; the effect chip from the hundreds and the single credits | `Money.Held` is the one way to say what a treasury holds, to the single credit with the true minus; `Money.HeldAfter` what it would hold after a change. A test reads the source for a treasury written from its hundreds alone |
| The House window gave the yearly income as +1,000, +1,200 and +900 | Three figures, one name. The story said "After that it clears" the ledger's net (after the loan's instalment); the plinth's figure was the year ahead; the Estate's land section put the house's net beside the land's | Each has its own name and adds up from the lines under it: what the house **clears a year** (every line of the ledger, the instalment among them), the same **before the instalment**, and **the year ahead** (clears a year less what goes out this year only), which is the top bar's |
| Helium-3 at 1,378, "buy 1,186, sell 1,309", 7,500 for five, 1,489 a unit | Four prices with no owner: the market's price, what the house pays and gets for one unit, a lot rounded up to the whole hundred, and the average unit with the order's weight. The law of trade (free trade, an edict) took 18 in the hundred off a purchase, more than half the spread, so the price to buy fell below the price to sell: bought and sold at once, a good made money | Each figure says whose it is ("the market's price", "you pay 1,309 a unit", "you get 1,309 a unit"); a lot is paid to the single credit, every unit at one price, so it is the unit's price times its count; the plate's tooltip says "5 at 1,489: 7,445". The price to buy is never below the price to sell: the law's saving stops at the merchants' own price |
| The house in debt 15 years in 54 while the head's purse held up to 43,400; moving 20,000 took 39 clicks | A stepper of 500 a click from 500 | A sum typed in credits (the nearest hundred is moved) and Put or Take: two clicks. In one click: clear the debt (put in what clears it and repay the loan), all or half of the purse, half or all of the treasury. When the house is in debt and the purse could clear it, a line on every tab of the House window says so with the one plate that does it; the alert for a treasury below nought says it too. No new alert |

**The year ahead** is `YearAhead` (`src/Core/Presentation/YearAhead.cs`): the standing ledger with the fleets and their fuel, less what
goes out this year only (`HouseAccounts.Outgoings`), manpower kept to what the worlds can muster. The top bar, the House window's plinth
and Ledger, the Exchange's plinth, the question End Year asks and the warning before ruin read it, built once for each state of the
world (`GameClient.YearAhead`). As the head ends a year the turn keeps what it foretold (`YearInBrief.MarkActed`), and last year's
accounts (`YearInBrief.Accounts`, to the single credit) read it as their second part. `tests/NumbersAgreeTests.cs` holds all of it, and
`tools/browser/numbers.js` checks it on the screen.

## Settings: how easy money is, and boosts

What the owner said (2026-11-23): *"I think having settings for how easy it is to make money and even some cheats to
select in the beginning is useful. So you can choose the 'difficulty' of making money and how returns are scaled. Let's
just put our numbers as the default."* And of the four things first built under that name: *"Those aren't cheats. Just
boosts."* They are called boosts. Nothing in the game is called a cheat.

**Our numbers are the default.** The content files are priced so that each thing returns what its kind is meant to
(docs/ECONOMY_REVIEW.md, "Ranged returns"): a market, a port or a power plant 7% a year, farming 8%, finance 9%, a
mine, a trading house or a seat of clout 10%, shipping 12%, the dear goods (helium-3, rare earths, isotopes, exotics)
15%, a salvage guild 20%. A test fails if anything returns more than its kind is meant to.

**Making money** is chosen when a game is begun, on the same screen as the map's size. It scales what everything that
is built costs (buildings, works, great works, infrastructure, ventures and their enlargement), and so what it
returns. It is every house's, not only yours. Hulls are not scaled.

| Setting | A thing returns | An ordinary building pays back in |
|---|---|---|
| Lean | seven tenths of what its kind is meant to | fourteen years and more |
| **Standard** (the default) | what its kind is meant to | ten to fourteen years |
| Generous | half as much again | about seven years |
| Lavish | two and a half times | about four years |

Measured over 30 years, every house, two seeds, nobody steering the player's house (`dotnet run --project src/Tools --
econ --seeds 2`); the middle house, in credits:

| Setting | Takes in a year at year 30 | Treasury at year 30 | Buildings standing at year 10 / 30 | Venture levels at year 10 / 30 |
|---|---|---|---|---|
| Lean | 1,500 | 2,200 | 43 / 99 | 9 / 84 |
| Standard | 2,700 | 1,800 | 62 / 102 | 12 / 117 |
| Generous | 5,100 | 14,800 | 67 / 125 | 26 / 207 |
| Lavish | 5,800 | 23,900 | 82 / 142 | 44 / 259 |

Lavish is about what the game was before the prices were changed: money piles up and stops mattering.

These were measured again on 2026-11-23, after houses began to trade with one another and the eldest began to lead a house.
Lean, Standard and Lavish moved by no more than one game differs from another. **Generous more than doubled** (6,800 to
14,800 in the treasury): with coin to spare and a way to buy materials from another house, houses found more ventures
(207 levels against 177). At Generous money now piles up as it does at Lavish. It is in the register as M10.

And again on 2026-11-26, over eight games (`econ --seeds 8`), after local law, edicts and ten more Acts of the Senate came in
(docs/LAWS_REVIEW.md, section 6). Two games had swung by a fifth from one run to the next, so the figures above are rough:

| Setting | Takes in a year at year 30 | Treasury at year 30, before the new laws | Treasury at year 30, after | Buildings at year 10 / 30 | Venture levels at year 10 / 30 |
|---|---|---|---|---|---|
| Lean | 1,700 | 1,900 | 2,275 | 42 / 101 | 10 / 89 |
| Standard | 2,700 | 2,310 | 2,810 | 64 / 111 | 16 / 123 |
| Generous | 4,700 | 10,829 | 13,038 | 67 / 126 | 25 / 188 |
| Lavish | 5,900 | 21,621 | 28,929 | 81 / 144 | 41 / 234 |

The new laws bring a house about a fifth more coin by year 30, at every setting. It is put to the owner there.

**Boosts** are ticked on the same screen, are your house's alone, and are given once when the game begins. None is on
unless it is ticked.

| Boost | What it gives |
|---|---|
| A full treasury | 50,000 credits more |
| Full stores | 200 materials, 100 manpower, and 5 each of helium-3, rare earths, isotopes and exotics (few enough that the game does not open with a good cornered) |
| A second income | every year, again all the credits the house took in |
| A deep purse | 10,000 credits in your own purse |

A game begun with a boost, or at a setting other than Standard, says so: a line in the chronicle, and a line at the
head of the House window for as long as the game is played. Neither can be changed in a game.

The figures (the four settings, what each boost gives) are mine.

## What I chose

- **The scale is 100.** Ten would have left a tutor at a hundredth of a great house's whole treasury a year. A thousand
  made every figure five digits.
- **Only the house's court is paid in single credits.** A relative who holds a post of the council is still paid in
  the books' units (200 credits a year), a physician sent for from a purse still costs what it did (now shown ×100),
  and so do tutors paid for one child, bribes, gifts and dowries. Those are what people of rank pay each other.
- **House-level amounts still move in whole hundreds.** A yield is 300 or 400, never 350, because the rules were not
  rewritten. See M1 in docs/GAPS.md. The one exception is an order on the Exchange (2026-11-29): its lot is paid to the single
  credit, so that a lot is its unit's price times its count. So the year ahead is in whole hundreds, and the year just ended, which
  holds what was bought and sold, is to the single credit; what the forecast cannot see, the court's wages among it, is in "the
  year's turn besides".
