# The shape of the galaxy

The owner (2026-12-23): "This map makes no sense. Should be randomly generated and not just in the middle always. Look at Stellaris and Star
Dynasties for examples. There should be important routes to control. I know there's a mod for Stellaris about one lane going through the galaxy."

Every saga's map is now laid out from its seed (`src/Core/Galaxy/GalaxyLayout.cs`). The galaxy file says **what** there is: the systems, their
worlds, who holds them, the regions and the nations. The layout says **where**. Nothing about a house, a world or a nation changes, so every
scenario plays on every map.

## The five shapes

| Shape | What it is | What it does to a war |
|---|---|---|
| Spiral | two arms or three | a neighbour on your arm is near; one on the next is a long way round |
| Ring | realms round an empty middle | two ways to everywhere, and no centre to hold |
| Road | every realm hangs off one lane that winds the length of the galaxy | hold a key and you have cut the galaxy in two |
| Islands | clusters, with a lane or two between | the bridges are everything |
| Rifts | a broad field broken by dark | most like an open map, with gaps to go round |

A new saga draws one by its seed ("Random") or takes the one picked under **The world, Galaxy**. The tutorial is played on a ring laid out
from one fixed seed. A saga begun earlier keeps the map it has: the map is in the save.

## How a map is laid

1. **Stars.** 243 points on a small map, more on a larger, settle evenly inside the shape (Lloyd's rounds), then are shaken a little.
2. **What could be a lane.** Two stars may be joined when no third lies in the circle between them; no two such lanes cross. None runs over the
   dark unless nothing else joins the two sides.
3. **Lands.** The Reach is grown first, from a place seldom near the middle, then the Unlit as far from it as the map goes, then ten nations and four more wilds, each in one piece. The
   realms are of their written size and the wilds take what is over: at least half the map (docs/UNLIT.md). The Reach is then divided the same way into its regions: the court in the midst, the middle ring about it, the rim outward.
4. **Who is where.** A nation's capital sits deep in its own land, and its gate where the way from the Reach comes in.
5. **Lanes.** Each region hangs together, then each realm, then the whole. Past that a region keeps about half its spare lanes, and realms few: 1 to
   12 doors lead out of the Reach.
6. **The best of several.** Up to 26 drafts are scored (the warlike within reach, few doors but not one, no land a mere string) and the best is kept.

It takes under a second and a half, once, and draws nothing from the world's dice.

## Routes worth holding

- **The Great Road** (`Hyperlane.Road`) runs from one end of the galaxy to the other, through the court.  It never stops at the capital, and at least 8 of its stations
  are the Reach's (`GalaxyLayout.RoadInReach`). A fleet makes its best pace along it in any
  space not held or lawless against it, and a course bends to join it (`Galaxy.Path`). It is drawn broad and pale. What it
  earns, what shuts it and who rules it: docs/GREAT_ROAD.md.
- **Keys of the lanes** (`Galaxy.Chokepoints`). On a laid-out map there are at most one in eight systems, no two side by side: those most ways run
  through, more so where losing one parts the galaxy or where it is the door between two regions. They show as diamonds at every distance.
- **What a key is worth.** Tolls every year, double on the Road (`Economy.TollAt`); and no enemy fleet passes while one of its holder's lies there.
- **Marches** follow the map (`Galaxy.Marches`): a nation's raids come in by the systems of the Reach nearest it, wherever those are.

## Measured

Five games each of forty years, unattended, before (the written chart) and after (random shapes): house wars ended 16 and 11 (The Old Lion), 22 and
25 (The Risen Officer), 22 and 21 (The Fallen House).

`praetoria maps --seeds 4 --save maps.svg` draws every shape for four seeds; `--shape` picks one, for it and for the other tools.
What is held to is in `tests/GalaxyShapeTests.cs`.
