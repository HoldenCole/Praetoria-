# The Narrows

One key of the lanes with a life of its own (the owner, 2026-12-28: "I like small things like the road and choke points adding flavor to the game", then "Maybe one
chokepoint"). The engine is `Systems/NarrowsSystem.cs`, the state `World.Narrows`, the reports `content/events/narrows.json`. A written chart has none; a saga
begun earlier finds its own the next year.

- **What it is.** A wall of dust with one channel through it. It is said that forty people once held it for nine days against a fleet.
- **Where.** Chosen once for a map: a key of the Reach, never the capital, near the player's worlds, and sooner a door to the lands outside than not. On 30 large maps it lay one or
  two lanes from the player's worlds in 23, three or four in 3, and was the player's from the start in 4. Mostly a neighbour holds it.
- **What it does.** Whoever holds the world there has 20% more in their line when they defend it, on top of their own ground and past its limit. A battle there is fought among
  the stones. The edge is gone while a house that has bought the chart of the second channel is at war with the holder.
- **Its keeper.** A person by name who keeps the lamps for whoever holds it, and is followed by another after 24 years.
- **Its story.** Shown in the system's window: who took it and from whom, every battle fought there, each keeper, and what the reports did. The last 12 lines are kept.
- **On the map** it is named at its star at every distance the great works are.

## The reports
Eight. For a house that holds it: `the_keeper_of_the_keys`, `a_ship_that_will_not_say`, `the_post_nobody_relieved`, `forty_names_on_a_door`, and `what_lies_in_the_channel` after a
battle. For one that does not: `nine_days_in_the_dark`, and `a_second_way_through`, which sells the chart. For anyone, from year 6: `the_ship_that_came_in_alone`, the first
sign of what docs/UNLIT.md plans. The flags are `narrows_known`, `narrows_ours`, `narrows_others`, `narrows_hostile`, `narrows_fought`; the mark on the holder's head is `holds_the_narrows`;
the words are `{fact:narrows|…}` (the system) and `{fact:narrows_keeper|…}`.
