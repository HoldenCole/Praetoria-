# Money

What the owner said (2026-11-22): *"We need to scale credits better. If you're paying a commoner for a position 1-3 for a
position, but your house total is like 24 that math doesn't make sense. Not saying pay them less, but the costs and
economy for credits needs to be rescaled."*

## What changed

**A house keeps its books in hundreds of credits.** A treasury that read 28 reads **2,800**. A hull that cost 12 costs
1,200. A purse of 6 is 600. A house that took in 8 a year takes in 800. A servant of the house's court is paid
**100 to 300 credits a year**, as a post of the council is paid 200, so a court of seven costs about 1,200 a year
(round 2 of the persona loop, M-15: at 1 to 3 credits a post the court was "a free buff", not a choice).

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
the coin runs out and made when it fills, so the treasury on screen is exact to the credit (2,725 after the court is
paid). Single credits are used where a figure must move by less than a hundred:

| Paid in single credits | Amount |
|---|---|
| A year's wage of one of the commons in the house's court | 100 to 300, in steps of 25 (docs/COURT.md) |
| The law of the household's wages, on each wage | 25 more or less |

The court's scenes pay in the books' hundreds since M-15 (a purse of 200 for the physician, 1,000 for a pension). A scene
may still pay single credits with `adjustResource` on the resource `coin`.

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

### The ledger's goods, and the year's turn besides (2026-12-05)

From the map's playtest (docs/QOL_PLAYTEST.md): the ledger gave goods without their worth, a holding or a venture read "0" in the
ledger while the Exchange said it paid, and last year's accounts said "the year's turn besides +1,675" and nothing of what it was.

- **What goods are worth.** Each line of the ledger that brings or costs goods has a chip beside its credits with what the goods come to
  at this year's prices (`Economy.LineWorth`: the credits, the goods' worth and the two together). Under the lines, one row says what
  the year clears with the goods at this year's prices.
- **A line that reads "0".** A venture's line is in goods as well as credits (a skimmer fleet brings helium-3), so it read "0" in
  credits while the Exchange gave it what it earns. With the chip the two agree: a venture's line in the ledger is worth its
  `VentureEarnings`, and a test holds it.
- **The year's turn besides, in lines** (`TurnStages`). As the year turns, the player's treasury is read before and after each part of
  the turn (the household and the court, the other houses, the Senate, the offices, the fleets, the building sites, the market and the
  rest), and what the top bar foretold is laid against the part that pays it. Each line is a part's change less what was foretold of
  it, and what fell outside every part is the last line ("Everything else at the turn"), so the lines add up to the turn besides to the
  single credit. The parts are the turn's own named blocks (`Perf.Time`), told to a watch while one is set: no line of the turn is
  changed to do it. The lines show under "the year's turn besides" in the House window's ledger; a test holds the sum.
- **Standing orders** (docs/ECONOMY_MARKET.md, "Standing orders") are part of the year ahead: what they buy is an outgoing and what they
  sell an income, each a line of the top bar's tooltip and the ledger ("each year").

## One ledger (2026-12-05)

The players' wish 4 (the Paradox player's P1): "one reckoning of the house's year that every forecast, prospectus, valuation and the
top bar read from; goods at the market's price beside their units; the purse with it; and a test that a year's forecast equals what the
year books". Most of it was there (`YearAhead` above, B2 and B9 of docs/PERSONA_PLAYTEST.md); what was not:

| What was wrong | The cause | What it is now |
|---|---|---|
| The bar said +200 and the year booked +230; it said −400 of the fleets and the year took −450 | The year ahead was kept in the books' hundreds and the books in single credits: a tariff's tenth on a venture, a law's share of a fleet's keep and a standing order's lot were rounded away (a purchase rounded up to the next hundred); the fleets' line in the ledger dropped the keep's single credits altogether | The year ahead keeps single credits beside its hundreds (`YearAhead.Exact`, `YearAhead.Line.Exact`, `Ledger.Exact`); the fleets' line carries its single credits; a standing order is foretold at its price to the credit. The top bar, the House window's plinth, Ledger and Estate, the Exchange's plinth, the year in brief, the question End Year asks, the warning before ruin and the note on a project's shares say it to the single credit (`Money.SignedExact`) |
| A house holding only a province on another's world was foretold its line and never booked it | The year's booking skipped a house with no world, venture or loan of its own | It is booked (`Economy.Accrue`) |
| A venture on another house's world booked +20 one year and −90 the next, against the bar's −90 and +20 | Each house's worlds drifted in prosperity as soon as the house was booked, so a venture on another's world was read at this year's prosperity or the next year's by which house came first in the roll | Every house's yield is read before any world's prosperity drifts |
| What the year booked could not be laid beside what was foretold, thing by thing | The household's keep, the tutors, the allowances, the seat and a relative's own earnings were paid inside steps that do other things | Each is booked in a named block of its own (`book:keep`, `book:tutors`, `book:allowances`, `book:seat`, `book:holders`), and the year keeps, for each thing the bar foretold, what was foretold of it and what was booked (`TurnStages.Items`). What the treasury could not pay of it (an allowance, a tutor's fee, a stalled share) is kept as unpaid (`TurnStages.Unpaid`), so a shortfall is not taken for a forecast that was wrong. The House window's "Last year" shows them under "What the top bar foretold, and what the year booked" |
| A hoard of isotopes was worth 8 a unit in the house's wealth and 12 on the Exchange and in the ledger | The house's wealth counted goods at two-thirds of the market | Goods in store count at this year's price everywhere (`Economy.WorthOf`): the ledger's goods, a venture's earnings and its prospectus, the top bar's tooltips (a unit, the stock and the year ahead of it), a new column of the stores ("At this year's price") and the house's wealth, which is now given part by part (`Wealth.Parts`, "Your house's worth now"). A bundle's worth counts its single credits too |
| The head's purse had no accounts | It was a figure, with "takes in X a year from your service and estates" beside it | `PurseBook`: what the purse takes in as the year turns, line by line (the pay of a career, estates, an office's stipend, a stake in a venture one founded, a venture of one's own, dividends on shares in one's own name), and the purse's year just ended in the treasury's three parts (your own acts, as foretold, besides) with what passed between the purse and the treasury over the year, by the head's hand or the steward's draw. On the top bar's purse, the Purse tab and the year in brief |

**The rounding.** None. What the year books of each thing the bar foretold is what was foretold, to the single credit, unless the
treasury could not pay it (said as unpaid) or the world changed it in between: a law voted, a levy raised by a rising, one of the
household come of age or dead, a site abandoned. Those are the year's turn besides, said line by line. `tests/WishLedgerDTests.cs` holds
it: in a year given one of each thing the bar foretells, every item books what was foretold, in three starts; over twenty years in four
runs, the standing ledger books what the reckoning foretold as the year closed, every year (150 years read while it was built, none
off), the fleets' keep the same unless a hull was raised or lost as the year turned, the standing orders always, and the household and
the works whenever neither changed in the year; and a shortfall is unpaid, not a forecast that was wrong.

**Why the turn is not changed to fit the forecast.** The people of a world still move before its yield is read (a revolt is felt the year
it happens). The year ahead does not guess at that: over the 150 years read, no world's people moved its yield by a whole hundred between
the closing reckoning and the booking, and where one does, it is the turn besides with a line of its own.

## When the money traps itself (2026-12-05)

From docs/QOL_PLAYTEST.md 18: the steward kept a reserve of 2,000 while the treasury was short and the head's purse grew; later the
treasury and the purse held many years of what the house spent and nothing said so; a project's yearly shares took the year ahead below
nothing and the site stalled, and stayed stalled when money came. Each answer is a note where the choice is made, not an alert
(docs/WEB_CLIENT.md, "Quiet by default"). `MoneyTrap` (`src/Core/Presentation/MoneyTrap.cs`) holds the notes.

| What a player met | What it is now |
|---|---|
| The steward begins nothing for want of the reserve while the purse is full | The head may give the steward leave to draw on the purse (below). Without leave, a line on every tab of the House window says what the steward would begin with it and what he would draw, with the one plate that gives the leave |
| Wealth that lies still, with no word of it | When the treasury and the purse together hold five years of what the house spends (at least 10,000) and the house owes nothing, the Ledger says so and what it could do: a venture, a building that pays back, a link to Found a venture; and (2026-12-16, the persona round 5: "the treasury piled up with nothing worth buying") up to three things coin buys besides more coin that the head may buy now and the treasury can pay, the dearest first, each with its price and what it gives (`MoneyTrap.Buys`): a hall of the house, a foundation, an endowment, a world a house would sell, a world renewed, a loan to the Reach in a crisis, with a link to the Ledger's To spend on |
| A project whose yearly shares take the year ahead below nothing | The Begin plate on the build list and the Found plate on the Exchange give the whole cost ("6,000 in all") and turn amber; the tooltip says "In all 6,000: 1,200 now and as much each year for 4 more" and what the share does: takes the year ahead from +400 to −800, or, when the treasury could not pay it either, that the site would stall. It is a warning, never a refusal |
| A stalled site never starts again | It starts again by itself at the turn of the year once the treasury holds the share it missed and the next one (`ProjectSystem.Restart`, in the turn's "end:sites", after the standing orders and before the household), and says so in the year's report |

### The steward and your purse

The purse is the head's own: no creditor of the house can reach it (docs/WEALTH.md). So the steward never draws on it unasked. The head
gives leave on the House window's Purse tab ("The steward and your purse": Never, or When short); it is kept as the id of the head who
gave it (`House.PurseLeaveOf`), so it lapses with that head and an heir decides afresh. With leave, a steward who would begin something
the treasury cannot pay for and still keep the reserve takes what it lacks from the purse (`HouseholdSystem.DrawFor`: the reserve plus
the cost less the treasury, never more than the purse), and says so in the year's report: "drew 1,200 from your purse toward it, with
your leave". If the thing then cannot be begun, the draw goes back, and only a draw that stays is counted as passed between the purse
and the treasury (round 4, the dynast: "32,900 put into the treasury, 32,900 taken from it" of draws tried and put back). Without
leave, `HouseholdSystem.PurseWouldHelp` gives the line that offers it, and the leave it gives is for that one work
(`House.PurseLeaveFor`): the steward draws toward nothing else under it, and it is spent once drawn. The Purse tab's "When short" is a
standing leave, and says it stands every year until taken back there; the report says which leave a draw was made under. What the
steward means to draw is foretold with the purse (`YearAhead.PurseDraws`, `PurseBook.Ahead`: "drawn by your steward toward ..."), in
the steward's part of the turn, so it is never the purse's turn besides (round 4, the dynast, I9 and C13: a leave given for one
building in year 17 emptied 4,800 of the purse into another in year 27, unforetold). Why leave and not a draw by right: a draw by right would make the purse the house's in all but name, and the rule that keeps
it from creditors would mean nothing; a warning alone would leave the player to move money by hand each year, which is the chore the
playtest named.

## Every credit named, and every sum closing (2026-12-06)

From round 1 of the persona loop (brief E, accounts and the ledger): a court's award of 1,000 was paid and no line of the year's book
had it; a purse left by one who died came a year late and in no line; the ledger's "of 0" meant nothing; a venture of the head's own
was counted in the house's coin in; a claim was sold as "+5 materials a year" when it booked three goods and its keep; the house's
worth was 18,100 in the header and 17,100 in its breakdown; the fuel panel said "none comes up" of tanks that filled; the steward spent
what the year ahead never foretold; and the start gave 4,800 credits where the creator said 4,000. What each is now:

- **Every credit named** (`TurnStages.Note`, `BookEntry`). What the year's turn moves outside the standing ledger is written into the
  year's book by the system that moves it, with who and what: "By order of the court, from House Thalen +1,000" (its own line, not
  folded into "offices"), "Left to you by Vera Serval +9" in the purse, tribute, plunder, a dowry, a fine, what came back of a venture
  wound up. A purse of one who dies is the head's that day (`WealthSystem.Lapse`, from `DynastySystem.Die`). The year's turn besides
  opens into these lines in the House window's ledger, in the year in brief and on the Purse tab, and they add up to it.
- **The self-check** (`YearInBrief.Closes`, `YearInBrief.PurseCloses`). At the foot of last year's accounts in the ledger, in the year in
  brief and on the Purse tab, one line: "Year XVI's book closes to the credit: 10,305 + 0 + 1,980 − 200 + 1,000 = 13,085, what the
  treasury held as year XVII opened." If it ever does not, the line says by how much, in red. `tests/R1AccountsETests.cs` keeps it
  green: twenty years of six starts, every year closing for the treasury and the purse, and a year each with a court's award, a death
  in the family, a claim staked, a venture of the head's own, a venture wound up and the steward at work.
- **Items that say what was in them.** Each thing the top bar foretold opens into what was foretold of it by name and what was done in
  it; one booked with nothing foretold says "not foretold" where it said "of 0".
- **The head's own venture** (`VentureSystem.OwnOfHead`) is paid into the purse and is in the purse's year ahead, not the house's ledger.
- **A fortune made, not moved** (the newcomer's playtest, D3). What the head takes from the treasury into the purse, less what goes back
  from the purse into the treasury (by the head's hand or the steward's draw), is kept as taken (`WealthSystem.Taken`). The two
  ambitions of the purse, a fortune and a fortune twice over, count the purse less what was taken (`WealthSystem.Made`): moving the
  house's money into one's own pocket wins neither, and the aim says how much of the purse was taken.
- **The steward foretold** (`HouseholdSystem.StewardAhead`). What the steward means to begin is a "this year only" line of the year
  ahead ("your steward means to begin the Power Plant on Sorrow"), worked out by the same list the turn works down, and booked in its
  own part of the turn ("Your steward's works") with each thing named; the two agree while nothing changes in the year. A work the
  steward begins as the year ends pays its second share as the new year opens, with every other site, so that share is foretold too,
  among the building sites ("building the Helium Skimmers on The Spire, its second share as the year turns"). The steward's report
  says both shares and the goods taken ("began the Patronage Office on Castrum Garrison (5,000 credits now and 5,000 more as the
  year turns, of 10,000 in all)", "(600 credits and 4 materials now)"), and the year's brief says beside the year ahead what the
  steward means to spend of it (`YearInBrief.StewardMeans`).
- **One fuel outlook** (`AdvisorReports.Helium3Outlook`). The tanks, what comes up, what a standing order sells and what the fleets burn,
  read from the year ahead (`YearAhead.Helium3Flow`): the fuel panel, the marshal, the alert and the top bar say the one sentence. A sale
  that empties the tanks is said as a sale, not as the fleets running dry.
- **Claims that say what they book** (`Economy.ClaimYield`). The card, the Exchange and the ledger read the economy's own reckoning of a
  claim: every good and its keep. A claim takes no tithe or neighbour's bonus in credits, so its keep is charged as it says.
  `Economy.ClaimSays` gives why a claim's yield drifts (prosperity, a blockade, the raiders on its lanes).
- **The house's worth, one figure** (`Wealth.Exact`, `Wealth.PartsExact`). The player's own house is shown to the credit, as it stands
  now, on the plinth, the wealth table, the breakdown and the Houses window, and its parts (each to the credit, goods good by good at the
  market's price) add up to it; its rank is taken at that figure (`Wealth.RankNow`). Other houses are shown as the year opened: to the
  hundred with a spymaster at work, else about it (`Wealth.Known`).
- **One rounding rule in the ledger** (`Economy.LineWorthExact`). Every figure of the ledger is to the single credit, goods and all, and
  each bar measures its line's whole worth: the credits solid, the goods hatched beside them, so a claim that earns in goods is no
  longer an empty bar at 0. The build list's yield is the figure its payback is reckoned from (`BuildYield.PerYearExact`), and a
  building paid over years says its shares as they fall (`CourtProjection.SharesSaid`).
- **Every good in the brief** (`YearInBrief.Stores`): rare earths, exotics, isotopes and clout beside the plinth's four.
- **Growth as applied** (`Economy.GrowthPoints`, `Economy.GrowthSays`). The accrual and the world's panel read one reckoning: "Its people
  grow by about 4 in the hundred a year: 0.8 of a point of its scale of 40, from 2 points of growth; the citizens go by the square of
  the scale." The rule is unchanged: a point of growth is one in the hundred of the scale, which is about two of the citizens.
- **What spends clout** (`CloutUses`): the top bar's tooltip lists each act that takes clout and its price, read from the act itself, and
  what a unit fetches sold in private. Decrees, edicts and motions spend this year's influence, not clout.

### The start explained

The creator's venture picker said a Trading Company brings 300 credits a year; in play it booked 200, as the region's lawlessness of 40
takes its part. `CharacterWorkshop.StartWorld` builds the start as the first day will find it, on a base world of its own: the worlds
taken, the ventures opened, the culture's laws and the provinces dealt, by the same code `Apply` and the turn controller use. The picker
then says what each kind earns there in its first year (`VentureInPlay`, the economy's own `VentureLine`) and why it differs from the
first level's yield (`VentureInPlaySays`), and "What it holds" lists the provinces on other houses' worlds the start is given
(`ProvincesBrought`): every world's two provinces besides its seat are dealt among the houses of its part of the Reach, the fewest
first, and a new house is one of them. The treasury section says what the house begins with, the background's part in it.

In the game, the House window's ledger shows "The start" in year I where it later shows last year's accounts (`TheStart`): what the
house was made with, what the start gave it (the background, a full treasury chosen as the game was begun), and the turn that opened
year I, the ledger's lines for it by name and the rest of that turn. They add up to the treasury as year I opened, to the credit: the
800 the economic player could not place was the first year's income from Sorrow, the Trading Company and the rest, booked as every
year's turn books it.

## Every besides line by its cause (2026-12-06)

From round 2 of the persona loop (brief J, the ledger and the accounts): the besides were labelled but not explained ("Nearly a thousand
credits with no cause named is the one thing an economic player cannot forgive"), and a dozen small sums did not agree. What each is now:

- **Every line of the standing ledger against its forecast** (`BookCauses`). As the head ends the year, each line of the standing ledger is
  kept by name with what it was foretold at and what it stood on: its world's prosperity, a blockade, the lawlessness of its lanes, a
  rebellion, a governor, a venture's level, a war over its world, a fleet's hulls and whether it is laid up, a province's dues, and the laws,
  the embargo, the wars and the price spikes that bear on all of a kind. As the year books it (the income as the economy accrues, the fleets
  as they are billed), each line that came out otherwise is an item of its part with how much and why: "Crane Trading Company of Aurelia
  Prime brought 220 less than foretold: a war over its world halves it; the wars in the Reach went from 1 to 2". A line new since the head
  ended the year says "not foretold", one gone "booked nothing". The besides row of a foretold part says which way it went ("The fleets cost
  less than foretold +50", never "The fleets' keep +200") and opens into these items; the Ledger's table of what the top bar foretold shows
  the same items (`TurnStages.Item.Changes`).
- **Every move outside the parts named** (`TurnStages.Note`, `TurnStages.Otherwise`). An office's pay, a command's prize, a court's fee, a
  committee's purse, the Caesar's gifts, the household's keep or a stipend the treasury could not pay, a share a building site could not
  pay, a speed not paid: each is written by the system that moves it. The purse too: a step in the service or an estate as the year turns
  ("The pay of your service, 700 not 600: you rose a step in the service as the year turned"), and a kinsman's repayment.
  `tests/R2LedgerJTests.cs` sweeps six starts for twenty years each: no besides line is a catch-all of more than 50 credits without its
  parts (`TurnStages.Loose`, `TurnStages.Unnamed`), and each part's items add up to its row.
- **One figure for a post's pay** (`HouseholdSystem.PostPay`). The council card, the year ahead's "the stipends of the council, 2 posts at 200",
  the household's keep and the court's wages (`CourtSystem.WagesDue`) are three lines of the year ahead, each read by the system that pays it.
- **A charter paid is its own line** (`Economy.CharterPaid`, kind `charter_paid`). A venture on another house's world shows what it earns,
  and beside it "the charter of the Varga warehouse, to House Varga −200", in the ledger, the year ahead and the brief. The two together are
  what the venture nets, as before.
- **Owed to you** (`OwedToYou`). Under Debt and lenders, the other half: each loan the house made another house (the in-laws' loan "on
  proper terms" is one: the `lend` effect records it as every loan between houses is), what the houses that borrowed of its bank owe, the
  Reach's war bonds it holds, and what kin owe the head's purse; each with the sum, the terms, what has been paid, what falls due next year
  and whether it is late.
- **Half of the purse.** The purse keeps whole hundreds, so half of an odd purse is "About half of your purse", and says why. The sum to move
  is what the purse holds until another is typed, then the last one typed.
- **The year-end check** (`YearEndCheck`). Besides the treasury below nought, it names each building site whose share the stores will not
  meet when the year comes to it ("The Rare-Earth Refinery stalls: 3 materials short"), taking the stores as the turn takes them: what is
  held, the standing orders, the year's income, the household's keep, then the sites in the order the year pays them. A site that stalls
  is told in the year it happens, and the sites' row of the besides says why its share came back (`ProjectSystem.StalledShort`).
- **The Estate's sum.** The House window's sentence and table of the year ahead include the standing orders, and the sum is written out.
- **The year ahead as the year opened** (`YearInBrief.KeepAhead`, `YearInBrief.AheadAtOpening`). Kept as the turn opens the year, so the
  brief opened again later in the year says what it said then; the live figure beside it is labelled "now".
- **Over time.** What it costs to keep has the fleets and their fuel, now and in the years booked (`Economy.FleetLines`); the house's worth
  on the worth chart and against the richest houses is the Ledger's, to the credit, with the rank its table gives (`OverTime.WorthNow`).
- **Early repayment** (`Lending.EarlyRepaySays`). What is owed is the sum and its interest together, fixed when the loan is taken; the repay
  button and the paying down say so: "Repaying now saves nothing ... It ends the instalments sooner."
- **The steward's theft** (`HouseholdSystem.SkimEach`). A greedy steward takes 300 credits a year from the treasury, booked as it is taken
  as "Not accounted for −300", so a careful head sees it before anyone reports it. The report names the sum over the years (the fact
  `skimmed`), and returning the coin (`returnTheft`) gives it back as a line of the book.
- **The purse on the top bar** carries its year-ahead figure as the other stores do.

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
