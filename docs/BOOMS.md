# Booms, breaks and wars for fuel

Step 2 of docs/LANDSCAPE.md. Before it, a dear good stayed dear: helium-3 stood at twice its usual price for a whole game.

## Works (RushSystem.Answer, RushSystem.Works)

A good at `dearPct` (125) of its usual price or more for `dearYears` (2) years has works ordered for it, `worksPct` (30) of what the
Reach needs in a year, more when it is dearer. They open `worksYears` (3) years later, or one more. Each year of dearness orders more, up
to a little over the whole need, and nobody counts what is on its way already. That is what makes a glut. Below `cheapPct` (90) works
close by `closePct` (22) a year, faster the cheaper the good is. While more is dug than anyone wants the price falls by up to `glutPct` (45).
The numbers are in content/market/goods.json, under `rules`; `worksPct: 0` turns all of it off.

## Rushes (Rush, RushSystem.Tick)

When a good that is dug for (materials, helium-3, rare earths, isotopes) begins to be dear, a house may open diggings and sell shares in
them. At most two run at once. Shares rise while the good is dear, and the chance of a break rises with them (`BreakPct`).

- A rush whose shares stood below 175 for 100 ends quietly.
- At 175 or more it breaks. Every share on the Exchange falls, confidence is shaken for two years, and the house that led it is ruined:
  two thirds of its purse gone, a debt it cannot pay, and its name the worse for it.

The player buys and sells on the Exchange's Shares tab (`BuyRushCommand`, `SellRushCommand`), from 200 to 4,000 credits in
one rush, less 5% to the brokers on a sale.

## Wars for fuel (FuelWar)

When helium-3 has been at 160% of its usual price or more for four years, a house with hulls and empty tanks may go to war with a
neighbour for its gas giants. One in seven years at most, none in the first eight.

## What it does to a game

`praetoria.dll landscape --turns 40`, six games: seven to nine rushes a game, two to five of which break; the Exchange's index loses 30 to
48% in its worst two years; none to three wars for fuel. Exotics are not dug for and stay out of it.

## Reports

content/events/booms.json, fourteen of them, each told once a game. The ones marked `moment` are drawn in their own year by
`TurnController` (`MarketMoments`), the nearest to the house first, one a year, and never ahead of a burial.
