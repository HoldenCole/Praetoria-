# The Unlit (steps 1 to 4 built; step 5 shelved)

The owner, 2026-12-28: "we need to roadmap a 'dangerous' area of the map. Some sort of non-sentient space creatures or start with events of ships disappearing. All this requires
a bigger map and parts of the map that are unclaimed."

"The Unlit" is a working name: the part of the galaxy past the last lamp of the Great Road, which nobody owns.

## The idea in one paragraph
Something lives out there. It is not clever, it wants nothing, and it cannot be bargained with. The animals are vast, slow and blind, and they drift between stars and feed on warmth. A running engine
is a meal. Crews hear them through the hull before they see them, and call it singing. The Reach has lived beside them for centuries and never known, because of a thing the old
lamp keepers do with the shutter, which nobody wrote down. The lamps of the Great Road were never only there to steer by.

The game holds both ends of this already. `nobody_knew_how` (docs/GREAT_ROAD.md) has a lamp lit "the wrong colour" and "a thing you do with the shutter"; `the_ship_that_came_in_alone`
(docs/NARROWS.md) has a crew gone and a lookout who asked for the singing to stop.

The owner, on the plan: "At least half needs to be unclaimed. Let's focus on the 1-4."

## The empty country
On every map laid out from its seed, **at least half of all systems are nobody's**: `open.share` in `content/galaxy/growth.json` is the number of wild systems for each hundred in all
the realms together (104). `unlitShare` is how much of it is the Unlit (about a quarter), one piece as far from the Reach as the map goes, off the Great Road.

| Size | systems | nobody's | dark at the start |
|---|---|---|---|
| Small | 243 | 124 | 90 to 110 |
| Medium | about 350 | about 180 | |
| Large | about 400 | about 205 | 170 to 185 |

The written chart is as it was and has no empty country. The tutorial is played on a ring laid out from a fixed seed, and does. A saga already begun keeps the map it has.
A turn on Large costs what it did (about 0.75 s native): nobody lives out there, so there is little to reckon.

**Dark.** Off the Road, a star in the wilds that nobody of the player's house has been to is on no chart: it has no name, no worlds and no lanes but those from a star that is known, and cloud
lies over it on the map. A ship charts where it is and all within two lanes. No course runs through the dark, so an order goes one lane into it; the standing order **Go on into the dark**
sails from star to star until readiness is 50, then comes home. Another house's charts are not kept, so nobody else is held up. (`UnlitSystem`, `GalaxyProjection`, `FleetSystem.Explore`.)

**Pace.** A lane in the empty country is a common lane, not a lawless one: there is nobody there to be lawless. A jump there takes 2 readiness, not 5.

## What was built
**1. Ships that do not come home.** One in about three years is lost by somebody. Six reports with a question and no answer, and a count that is kept.

**2. What there is to find.** Twelve places (`places` in growth.json), each with its own report in `content/events/unlit.json` and its own sign on the map: a dead station with every door propped open,
a lamp that is still lit, a yard of two hundred ships all pointing one way, an orchard. A fleet that comes within a lane of one finds it.

**3. What lives there.** Three to seven herds, by a rule a player can learn. Each feels heat four lanes off and goes toward the most of it, two lanes a year; where there is none it drifts. They never come
onto the Road or beside a settled world. The first year they are near they are only **heard**, and the map shows rings where. Then they come to the fires, and the house answers: guns (it goes for two years, a
ship is lost, and the noise brings the others), fires out, or run. A fleet can **go dark** from its Move panel: half its pace in the empty country, and they go by. A house that writes
down the count of the lamp's shutter loses half as much time by it.

**4. Reasons to go in.** Exotics each year in the Unlit, given over when the fleet is home; the twelve places; ships that can be brought back; a lane that is on no chart and comes out behind somebody. A voyage is
one fleet and one captain, with letters home every few years and a homecoming, or none.

`praetoria unlit --seeds N --turns N --size S --shape S [--dark] [--save FILE]` plays the voyages. In thirty years with one fleet: two voyages, three to seven reports, one to four places, 5 to 20 exotics,
and none to four ships lost.

## Shelved: the turn
The herds come inward. In a saga where the lamp keepers were paid and kept, the Road holds, and the player finds out why. In one where they were
dismissed, the lamps are only lamps. Houses that hate each other have to go dark together. It ends when somebody learns the shutter: from an old keeper, from their granddaughter, or by watching what
the animals do. The owner chose steps 1 to 4 first.

## Rules for all of it
- **Animals, not enemies.** No mind, no speech, no plan, no hive, no queen. Nobody controls them.
- **Heard long before seen.** Step 1 shows nothing. The first sight of one is a scene of its own.
- **Our own.** No creature, name or scene from any book, film or game. Checked before each step ships.
- **Optional.** A player who never leaves the Reach meets it only as rumour.
- **Quiet by default** (docs/WEB_CLIENT.md): no new window. It is on the map, in reports and in the Chronicle.

## To settle with the owner
1. The name.
2. Whether the animals can ever be killed. *As built: no. Suggested, if ever: one, once, at a great price, and it is not a triumph.*
