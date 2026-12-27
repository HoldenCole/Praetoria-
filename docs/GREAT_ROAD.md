# The Great Road

One lane runs from one end of the galaxy to the other (docs/GALAXY_SHAPES.md lays it). This page says what it is worth, what shuts it,
who rules it and what it does in a war. The engine is `Systems/RoadSystem.cs`; the reports are `content/events/road.json`; the window is
`RoadWindow.razor`. A map with no Road (the written chart) has none of this. Nothing here draws from the world's dice.

## Trade
- A peopled world on the Road, or up to 2 lanes off it, trades by it: up to 300 credits a year, by the share of the Road its ships can come to.
  It is 100 less for each lane off it, and 100 less for each heavy gate of another house on the way.
- A world on it prospers (+5) while half the Road or more is open to it, and suffers (−5) where it is cut on both sides.
- Whoever holds the capital has 100 credits a year for every 10 stations open from it.

## What shuts it
Raiders, a siege, an enemy's fleet over a world with none of its own, wreckers, and lamps that are out shut a station to everybody.
A house at war with you shuts every station it holds to you, and a house that has barred its gates to you shuts its keys.
- **Wreckers** settle on a lawless station of the Reach (lawlessness 38 or more) with no fleet at it, one place at a time, 3 years or more
  apart and never over the player's own world. A fleet at the station clears them: legitimacy +1, and +3 regard from every house that trades
  on the Road. Left alone they go after 4 years.

## The gates
A key on the Road takes double tolls. Its holder's head sets the toll at all the house's keys: light, customary or heavy (200 credits a year either way
for each key), and not again for 2 years. A heavy toll costs regard every year with the houses that trade through it, and a light one earns it.
The head may bar the gates to a house for 1 influence (its regard falls by 12), and open them again. The other houses do the same: one that thinks
−40 or worse of a house bars it, no more than 3 at once, and opens again at −20.

## The Keeper
The house with the most stations inside the Reach, at least 2 and more than any other, keeps the Road: 1 influence a year, and legitimacy when it is named.

## The realm
A region with the Road open to the capital is 5 the more loyal. One that lies on the Road and is cut off from the capital is 10 the less.

## War
- A fleet on the Road is fed by a world of its own up to 4 stations off, with nothing shut between.
- A key on the Road taken scores 1 more than another world (4, not 3), and an enemy goes for a key before a world no weaker.

## The reports
Sixteen, and a story of the lamps told over some years (`the_lamp_at_the_end`, `they_are_counting`, `the_people_with_the_keys`, then `every_lamp_lit`
or `nobody_knew_how`). `RoadSystem.WriteFlags` writes the flags they read each year: `road_runs` (the map has a Road), `on_road`, `road_open`, `road_cut`, `road_barred`, `road_key_ours`, `road_keeper_ours`,
`road_kept_by_other`, `road_war`, `road_capital_cut`, `road_wrecked`, `road_dark` and others; and marks who is who on the heads of houses
(`bars_our_road`, `keeps_the_road`, `road_foe`, `road_host`, `road_host_foe`). The effect `road` (docs/CONTENT_GUIDE.md) acts on it. The words
`{fact:road_cut|…}`, `road_key`, `road_world`, `road_end`, `road_barrer` and `road_keeper` name what is so.

## The map
The console's button and the alert "The Great Road is closed to you" open the window: your worlds on it, your gates, and every station from end to end.
While it is open the Road is lit and the rest of the map draws back. A stretch shut to you is drawn red and broken, with no ships on it.
