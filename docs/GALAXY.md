# The galaxy — rings, regions and how they behave (GDD §19)

The Reach is ten regions of three or four systems in three rings. The rings are geography and behaviour: the engine
(`RegionSystem.cs`, with hooks in `Economy.cs`) reads a region's ring every turn and makes the core and the rim feel
different to live in. Data in `content/galaxy/the_reach.json` (`ring` on each region, `capital`, `rings` rules).

| Ring | Regions | Character |
|---|---|---|
| **Core** | The Imperial Core, The Golden Concourse | commerce and the court: a hundred credits more per peopled world, charters pay double, prosperity +10, unrest eases a point a turn, lawlessness falls, allegiance settles high |
| **Middle** | The Drake Lanes, The Greywater Reach, The Southern Spire, The Lantern Shoals | no thumb on the scale: it leans the way the capital's standing, its worlds' loyalty and the lanes' lawlessness push it |
| **Rim** | The Western Marches, The Valmont Anvils, The Ashen Verge, The Pale Reaches | lawless and restless: prosperity −10, unrest climbs a point a turn, lawlessness grows a point a turn, allegiance settles low; two worlds (the Gallows, Sorrow) are held by no one |

## The capital

`capital` names the system the galaxy turns on (Aurelia Prime). Whoever holds its planet keeps **the court**: two hundred
credits and an influence a turn on the ledger, and every region's allegiance reads that house's legitimacy. Content
reads `holds_capital`.

## Each region's mood

Every region carries two numbers in the save (`World.Regions`):

- **Lawlessness** (0..100): raiders on the lanes. Each turn it moves by the ring's drift, less two per hull parked in the
  region (up to four hulls), less a tenth of how far the region's prosperity sits above par, plus two per world no one
  holds, plus three per world in revolt. It taxes every ledger in the region: credits and materials from holdings and
  ventures lose up to half at 100.
- **Allegiance** (0..100): how far the region holds to the capital's order. It drifts three a turn toward
  `50 + ring offset + (capital's legitimacy − 40)/4 + (mean loyalty − 50)/4 − lawlessness/4`, twenty lower when the
  region's dominant house is at war with the capital, fifteen lower when it has already declared a free march.

## Risings and free holds

A peopled world with unrest ≥ 70, in a region with allegiance under 35, with no blockade and no garrison, **rises**.
While it is in revolt it yields nothing but its upkeep, its prosperity target drops twenty, and the region's
lawlessness climbs. The rising ends when unrest falls under 50, or when a fleet of two hulls or more of the owner's
sits in orbit (a garrison: unrest −15). Left four turns, the world **breaks away** as a free hold: a new house
(`The Free <World>`, bloc `freeholds`) under its governor if the governor was of another house, else under a leader
raised from its own people and named from the culture's lists. The old house loses five legitimacy and gains an enemy.
NPC stewards send their nearest idle fleet to a rising. The player's events offer a decree: concede (unrest −30,
prosperity −10, legitimacy −3) or purge (unrest −20, population −3, legitimacy −6, threat +3).

## Free marches

A region's dominant house, in a middle or rim region whose allegiance has fallen under 20, that is not the capital's
holder and belongs to no bloc, **declares a free march**: it joins the `freeholds` bloc, gains five legitimacy at home,
costs the capital five, and the two heads fall out. The player's house never walks out on its own: the event
*Whispers of Secession* sets `declare_free_march`, and the engine does the rest next turn.

## Flags and counters for content

`holds_capital`, `rebellion`, `region_lawless`, `secession_tempting`, `free_march`, `ring:<core|middle|rim>`,
`lost_a_world_to_rebellion`, `secession:<system>`, `free_march:<region>`; decrees `declare_free_march`,
`concede_to_rebels`, `purge_rebels`, `fief_granted`, `house_fell:<name>`; counters `rebellions`, `secessions`,
`free_marches`, `fiefs_granted`, `houses_fallen`, `landless_since:<house>`. The ring, capital, free-hold, raider,
governor, fief and peace-term events ship in `content/events/rings.json`.

## The throne stands in the capital

A throne is taken where it stands (`ThroneSystem.CapitalGate`). To **seize** it, a fleet of yours of two hulls or more
must hold the capital's orbit, on top of the fleet-dominance and won-war rules. To be **proclaimed**, the capital must
be yours, or its holder must have knelt: at peace with you and its head disposed twenty or better toward yours. The
War of the Reach crowns its victor only when the field was won decisively (hulls at five to four) *and* the victor's
bloc holds the capital or the victor's fleet its orbit; otherwise the war ends in exhaustion (`great_crisis:stalemate`),
the victor is raised to Duke at least with ten legitimacy, and the Fractured Stars go on. A fortress world earns
**escort fees** from the lanes around it (`docs/ECONOMY.md`).

## Free holds as actors

A world that breaks away is a house from its first day: a leader, a treasury, a **militia** hull in orbit with the leader
in command, and a steward who trades, stakes claims and founds ventures like any other (`NpcAi`). It remembers its
old lord (`Holding.FormerOwnerId`). The way back is coin or war: **buy it back** (`ReclaimFreeholdCommand`) for
fifteen plus half its people plus half the leader's grudge, in hundreds of credits, provided you are at peace with it, it is not in
revolt and its unrest is under seventy — the world swears again, the leader takes the governor's chair under the old
banner, and a free house left with nothing is folded away, militia and ventures with it; or **declare war** and
besiege it. Rival lords do the same: they buy back when they have the coin and fight when they have the fleet. The
player hears of it through *The Free Hold Sends Word* (`freehold_of_ours`).

## The capital as a prize

Holding the capital's world gives the **court** (two hundred credits and an influence a turn), **the Senate's chair** (two
Senate influence by right), a point of **legitimacy** every third turn, five more prosperity on the world, and the
**throne gate** above. It also paints a target: five threat, and every ten turns a strong, legitimate, solvent rival
(hulls at three to two) may **declare for the capital** and sail on it. When the capital changes hands the chronicle
marks it (`capital_changes`), and the player's events *The Keys of the Capital* (`capital_taken`) and *The Capital
Falls* (`capital_lost`) fire. The Houses screen shows who holds it; the galaxy card double-rings it.

## Raiders: lawlessness with a face

When a region's lawlessness passes 60 and no raiders prowl it, a raider fleet gathers at its most lawless corner (an unheld
world first) under **The Lawless**, a pseudo-house at war with everyone that holds nothing (`PirateSystem`). Raiders roam a
lane a turn, never into the core, avoiding stronger fleets; where they sit over a held world with no fleet of its owner's,
they **raid** it (prosperity −3, the region's lawlessness +2, `raided` for the player). Any house fleet that meets them
fights them by the ordinary battle rules; a hunter that breaks them gains a point of legitimacy and quiets the region by
ten (`pirate_hunter`). Rival houses with two hulls or more sail on raiders within a lane of their worlds. Raiders dissolve
when the region's lawlessness falls under 30. Raiders are talked about on every lane: the map always shows them, as a red
skull. Content reads `pirates_near` (*Raiders at the Gate*, *The Pirate King's Offer*).

## Governors who scheme

A governor's loyalty is on the ledger: one who dislikes the head skims a hundred credits; one who hates them (−40) lets the world
slide (prosperity target −10); an able one (administration 3) finds a hundred credits the ledger did not know it had; being named
to the chair is an honour (+10 toward the one who named them). An **ambitious** governor who hates the head, on a restless
(unrest ≥ 50) or rich (prosperity ≥ 70) world, **declares it for themselves** one such turn in eight: a new house under
the governor's name, a free hold for every purpose, a militia hull, and a grievance for the old lord (`governor_revolt`).
A governor of a languishing world petitions the head (`governor_petition`). The House screen shows each governor's
loyalty and ability.

## Wars that end, and have prizes

Two rival houses whose fleets have not met in twelve turns go home in a white peace: exhaustion. Any peace with terms
makes the side behind by ten or more **cede** its least peopled world (never the capital, never its last) to the winner
(`won_a_world`, `ceded_a_world`). Rival fleets at war no longer sit at home: a strong, rested fleet sails to hold the
unguarded chokepoint between home and the enemy, or strikes the enemy's weakest unguarded world.

## The fief

A landless house of some standing (legitimacy 20) **petitions for a fief** (three influence). The grantor is the court if
it holds a world beyond the capital, else the greatest landed house at peace with the petitioner — a **patron**, never
a free hold. If the grantor's head thinks well of the petitioner (disposition 10) it grants its least peopled world;
the grantor gains five legitimacy, the petitioner a barony and a governor's chair (`fief_granted`). Rival landless
houses court the grantor first, then petition too.

## Houses that fall

A rival house that has lost everything ends (`HouseSystem`, see ECONOMY.md): struck from the rolls when no one is
left, folded into whoever took its last world if it was a free hold, or — landless, penniless and hull-less for twelve
years — entering another house's service. The counter `houses_fallen` counts them; `house_fell:<name>` is set for one
turn so the outliner and events can mark the passing. The player's house never ends this way.

## Deposits

Nineteen systems hold a strategic deposit (`deposits` in the galaxy JSON; see ECONOMY.md "The strategic three"): helium-3
where a gas giant rides, rare earths in a belt, isotopes in a dead world's crust — richness 1..3, multiplying what a
skimmer, refinery, works or claim brings up. The map marks them under the system's name (³He · RE · Iso); the planet card
lists them, and the console's Deposits mode shows them all at once. Holding the only rich giant in a sector is a thing worth a war.

## Systems, bodies and the lane web

A system is a system, not a planet: every one carries two to five **bodies** (`bodies` in the galaxy file) — the
primary world a holding sits on, its sisters, moons, giants and belts — and the map draws them all on their orbits.

The lanes are **sparse** (forty lanes for thirty-one systems, fewer than three a system) and run through gateways:
Cinder Gate and Drydock Nine from the Greywater side, the Spire and Pallas Reach from the south, Castrum from the
Anvils, Lanternfall down to the Verge, the Veil and Saltmere out to the Marches. **Chokepoints** are computed from the
web (`Galaxy.Chokepoints()`): every articulation point plus the quarter of systems the most shortest paths run through.
Holding a chokepoint's world pays **tolls** (two hundred credits a turn on the ledger), and while a fleet of the holder's sits
there, a house at war with the holder cannot route *through* it — its fleets must go round, or cannot go at all. The
map marks chokepoints with a brass diamond; the planet card names them.

## The whole map

**Where everything lies is laid out afresh for every saga** (docs/GALAXY_SHAPES.md). This says what there is and how it is drawn; positions
spoken of here are those of the chart as written, which the tutorial uses.

The owner (2026-12-23): "The whole map needs to be expanded. The main republic/empire can't take up 80% of the map."

- **What there is.** 134 systems, of which 31 are the Reach's (23 in the hundred; it was 31 of 50). Ten nations ring it on
  every side: the five there were, two to three times as wide, and five new ones (docs/BEYOND.md, "Ten nations"). Between
  them lie 15 systems nobody rules, in four regions: the Outwilds, the Slag Lanes, the Sunder and the Driftmark.
- **The wilds** (`NationSystem.Wild`) are of the ring "beyond" with no nation in them. Lanes cross them and fleets sail
  through; no charter of the Senate runs there, so nothing is founded on them.
- **How it is drawn from far off.** The sky has no edge; a dark ground lies under all held land; each realm has one fill,
  hatched, with a light along its shore. A nation's name stands on its own land over how it stands toward the Reach
  (`MapNations`); the wilds are named small and slanted. A name with no room on its own land is left out, and lesser stars
  under a name are drawn faint. Capitals, nations' seats and the four most peopled worlds of the Reach are named.
- **Rest on a nation's land** for its ruler, regard, fleets, worlds and march; click for its page under Military, Beyond.
- **A game begun on the smaller map keeps it.** Its five nations keep the worlds that map has, and it is given none with
  nowhere to stand (`NationSystem.Written`, `HasPlace`).
- **What is tested** (`tests/WholeMapTests.cs`): the Reach's share, land beyond it on every side, no crossed lanes, every
  system reachable, the wilds unheld, and an older game brought forward.

## The living map

The owner, 27 December 2026, choosing between six looks (four judges put the same one first, unseen): "I like the squiggly
lines and some areas being cloudy ... making the map look more fluid and alive is good. Especially being able to see where
certain worlds, fleets, great works, and important locations are." (`js/space.js`, `css/win/map.css`,
`Presentation/MapLandmarks.cs`.)

- **The sky** is cold cloud with rose threads and black dust over it, drifting slowly. The noise is drawn once into a
  texture that tiles (`bakeNoise`), so the sky and the land cost a few samples a pixel and can move all the time.
- **A land is its holder's colour in the cloud over it**: more of it from far off and close to, less at the middle distance
  where names are read. Its border wanders like a coast (the lookup is moved aside by the same noise), with two fine lines
  engraved inside it. Yours is the heaviest, then a nation's, then a house's; a nation's ground is hatched. Light runs slowly
  along your own border.
- **Ships on the lanes** are points of light keeping to their own side, by how many people live at the two ends and most of
  all on the Great Road. A fleet under way lights its whole course one way, in its owner's colour. As many show to a hand's
  breadth of the screen at every zoom.
- **Landmarks.** A great work or a great city is a small framed picture of itself with its name, grey while it is being
  raised; a nation's seat, a fortress, a yard, a market and a house of research are signs. They stand beside their star, clear
  of its name, of fleets and of other stars; from far off only the pictures and the seats are kept. The note on a star names
  them. `MapLandmarks.For` reads them from the world; nothing is stored.
- **Fleets** are ships seen from above, turned the way they are going, and are on the corner map too.
- **Stillness.** The map is drawn some twenty times a second while the machine keeps up, and two to four times a second when it
  does not. With Reduced motion on, nothing drifts, no ship is drawn on a lane, and it is drawn as seldom as before.
- **Room.** It opens further out (2050), a new saga is on the large map unless another is chosen, the console is shorter, and
  the aim's plate folds to a strip after the first year or while a window of the map's is open, until the player opens it.

## The chart at three distances

What a system shows depends on how far off it is seen from (`js/space.js`; pictures in `tools/browser/shots`:
`map-far.png`, `map-near.png`, `map-system.png`).

- **From far off** a system is its star and no more. The star is drawn larger as the chart draws back (up to 2.3 times),
  and its orbits, worlds, moons and the lights of what is built are put away. Before, every star at the far zoom carried
  a set of rings too small to read, and the Reach looked like a field of targets. Of the fleets only yours are drawn from
  far off, and those of a house at war with yours (docs/ALIVE_PLAN.md, item 5: the enemy drawn zoomed out); raiders and
  the other houses' fleets wait for the middle distance.
- **From the middle distance in** the orbits and worlds are shown as before.
- **Lanes** stop short of the star at each end, so no line is drawn through a sun, and a lane between two systems of the
  same holder takes some of that holder's colour: a holding reads as a web, and its edge as where the web changes colour.
- **Lines are smooth.** The bloom is drawn off-screen, and the renderer's antialiasing did not reach it, so every lane,
  orbit and border had stepped edges. The off-screen target is now multisampled.
- **The corners fall away** into the dark (a vignette laid over the picture, under the names).
- **The note on a star goes when the pointer does.** It used to stay up for good once shown: the label layer re-shows
  whatever is visible on every frame, so hiding it by its style lasted one frame. It is put away by its own flag, and
  also when the pointer leaves the chart for a window or the list.
- **In the close map a fleet is a formation**: its flagship and a hull behind it for each of the rest, six at most, in
  echelon, with its name beside it on a dark plate.
- **A fleet held by office is marked apart** (docs/GDD.md: office and house fleets visibly different; the map audit): the
  Admiralty's squadron carries an ivory star over its ship's bow, and its note says it is the state's fleet, under the
  Admiralty, whichever house commands it.

Two of the libraries found for this (docs/TOOLS.md: pmndrs/postprocessing, troika-three-text) turned out not to be
needed. Multisampling the existing target fixed the lines, and a layer of CSS is a vignette with no change to the
colour of anything.

## On the map

The galaxy screen is laid out twice as wide as before, draws every region as a soft highlighted area around its systems (the ring's tint, the dominant house's hairline), every system with its bodies on their orbits, the three rings as faint ellipses, the capital with a double ring, a world in revolt with a red
pulse, and lists the regions by ring with allegiance (⚜) and lawlessness (☠). The orrery's plaques carry the ring.

## Map modes and orders on the map

Built 2026-12-05 (docs/QOL_PLAYTEST.md, items 4, 5 and 21). The console's second row holds eight overlays; a button puts
its overlay on and the same button takes it off, and one overlay is on at a time. Each tints every world in the
territory's own shading (row three of the sites texture, `uOver` in `js/space.js`), brings the map in to its opening
distance if it is drawn back further, and sets a key of its colours over the console. Core says what each world is (`Presentation/MapModes.cs`).

- **Diplomacy**: who is hostile to you. Each world in the colour of its holder's stance toward you: yours in gold, a
  friend green, warm a paler green, neutral grey, cool amber, hostile orange, at war red. The stance is the holder's
  regard for you (`DealingsSystem.RegardOf`) cut at the regard thresholds, and war over all (`MapModes.Stance`). A tie stands
  above the regard (docs/ALIVE_PLAN.md, item 5): a house that is your client pale gold, your patron violet, a house a peace binds
  to a truce with yours pale blue. The key lists a tie only where some house holds a world with it (`MapModes.KeyStances`), and a
  world's note under the mode says its holder's stance, a truce with the year it runs to (`MapModes.Says`).
- **Deposits**: where the strategic three lie, in the colour of the richest deposit in each system and the brighter the
  richer (`MapModes.Richness`); a system with none stays dark.
- **Unrest**: how restless each held world is, quiet green to restless amber to red near revolt or in rebellion
  (`MapModes.Restless`).
- **Parties** (docs/LANDSCAPE.md, step 3): whose worlds follow which party, in the party's colour; a holder in none is dark.
- **Trade** (docs/REGIONS_TRADE.md): one good at a time, chosen in the key: a region where it is dear warm, where it is cheap green, the
  further from the Reach's price the stronger. Convoys are drawn on the lanes, the house's own in gold.
- **Prosperity** (docs/ALIVE_PLAN.md, item 5): how grown each world is, thriving green from 75 (where it draws people), middling sand, lean brick under 35,
  the further from the middle the stronger (`MapModes.Grown`). Its note says where the prosperity is and where it settles, and on a
  world of your house's what stands there: the buildings on the world and the works your house has raised in its system
  (`MapModes.ProsperitySays`).
- **Lawlessness** (docs/ALIVE_PLAN.md, item 5: "a lawlessness layer"): how lawless each region's lanes are, every system in its
  region's colour: kept green under 30, where raiders break up; unsettled amber from 30; raided red from 60, where raiders gather
  (`MapModes.Lawless`, on `PirateSystem`'s two marks). Kept fades as it nears 30 and raided deepens toward 100. Its note, "Its lanes",
  says the lawlessness and what the raiders take of it, half of it in the hundred of what the region's worlds, claims and ventures earn
  in credits and materials (the economy's own toll, `MapModes.RaidersTake`); what keeps it down there now, the hulls lying in the
  region (2 a year each, up to four hulls) and the beacons on its lanes; and, where the lanes are unsettled or raided and take another
  chain, what a chain of beacons would do and cost, on the House window's To spend on (`MapModes.LawSays`). So the late money's
  beacons are found where they are wanted.
- **Military** (round 1 of the persona loop, J-04): sieges by their clock, hostile fleets by their hulls as your captains report
  them, the fronts (a world of yours and an enemy's a lane apart), where your fleets are in supply, and how far the helium-3 in your
  tanks and depots carries the navy at war, two lanes a year (`MapModes.Military`); the first of these that holds colours a
  system, and its note says it under "At war".

A holding whose name differs from its system's has its own name in smaller letters under the system's
(`Places.Under`), and is called by both elsewhere, "The Lion's March · Greywater" (`Places.Holding`).

**The right button sends.** With a fleet of yours picked, a right-click on a world sends it there, and the order bar
stays to say where it is bound, the year it arrives, the odds and the supply forecast; a click still only looks. The
bar's Orders hold the fleet card's main orders: stance, drill, lay up, detach a guard, fold in a fleet, campaign.

**The war's goal is named in its declaration.** Declaring war on a house asks for its goal in the same box: one of its
worlds, nearest your seat first (`DeclareWarCommand.Goals`), or "No goal yet". A goal makes that world the object of a
campaign at once, as Declare a campaign on Military's Wars tab would: for eight years the fleets within two lanes of it
fight a tenth harder and are fed there. The campaign keeps its own price, so the war with a goal costs 2 influence and
the campaign 2 more, 4 in all; a goal cannot be named without a fleet to campaign with, or while a campaign is already
under way (`DeclareWarCommand.GoalRefusal`). A war with no goal costs 2 as before, and a campaign can be named later. The
box says what the goal gives and its price, and the log says what was chosen. The war's alert opens the Wars tab, where
the war, its score and the terms of peace stand first, with the campaign under them.

## The year played back

Built 2026-12-16, from the depth audit of the map (the map showed only how each year ended: fleets jumped between years, other
houses' fleets were never seen under way, and nothing marked where a battle was fought or a world taken; GAPS V21).

As each year turns, the map plays the year that ended back, about six seconds, and then stands as it ended.

- **The fleets sail.** Each fleet keeps its way through the year (`Fleet.Track`): the system it lay in as the year began and each
  one it came to, with the half-month it came there, written by the year's sailing (`FleetSystem.Advance`) as it moves fleets half a
  month at a time. On the map each fleet glides from system to system along the lanes, eased away from one and into the next,
  turned the way it is going, in the season it sailed.
- **What happened flares where it happened.** The systems that do things write a mark (`World.MapMarks`, `Systems/MapMarks`): a
  battle (at the month the fleets met), a world taken or freed, a siege laid, a rising, a world that breaks away, a raid, a colony
  planted, a great work raised. Each flares in its season and leaves a small round sign beside its star, in a row where there are
  several, ringed in gold where it was the player's own house's doing or loss. Its note says what it was ("Battle of Midway: a
  victory for House Vega over House Corwin. Hulls lost: ..."). The signs stand until the next year turns; from far off only
  battles, worlds taken and the house's own stay.
- **A ribbon says when.** At the top: the year, the season, a bar for how far through it is, how many things have happened, and
  Skip. Skip, or Esc, shows the year as it ended at once.
- **What the house could see.** The player's own fleets are shown in full, and raiders, who are talked about on every lane. Another
  house's fleet is shown only on a lane whose two ends the player could see: the systems it holds and those next to them, and those
  its own fleets lay in or passed through, with theirs next to them (`YearPlayback`, as `FleetSystem.Watched` and the intel picture
  see fleets). A fleet that only skirted that watch is not shown at all. What happened where is public: a battle or a world taken
  is told across the Reach.
- **Played once.** A year plays once, as it turns; a game just loaded is not played back. The console's sundial plays the year
  that ended again. Options, "The year on the map", turns the playback off (only the signs are left); with reduced motion the
  signs come at once and nothing glides.

The year's marks are cleared as the next year turns (`MapMarks.Open`, in `TurnController.BeginTurn`), a year keeps at most eighty,
and one of a kind stands at a place a year. Nothing in the engine reads them back. Tests: `tests/YearPlaybackTests.cs`.

## A rival's world: what stands between the houses

The system window's part on another house ("With House Corwin") says, above its acts, what stands between that house and yours: what
its head thinks of you, with the reasons as the figure's tooltip (`RegardFig`, the one reckoning of `Opinion`), what the house is to
you by blood, marriage or the years (`Ties.HouseWords`: "House Corwin is your wife's family"), a truce the peace bound you to, and a
client or a patron (`Ties.Standing`). Quiet where there is nothing (docs/GDD.md: eyeing a rival shows your tie). Test:
`MapAndKeysTests`.

## A rival seen under way

A rival's fleet the house can see under way (in a system it watches, or bound for one) is reported with where it is bound and how
far off it is (`FleetIntel.BoundFor`, `Eta`, set in `FleetSystem.UpdateIntel`). While the report is the year's own the map draws it
under way: its course dashed from where it lies to where it is bound, red for a house at war with yours, pale for any other. The
system window lists it under its system, "seen making for Tessaly, there in spring", and under the system it is bound for, "on its
way here". A report from an earlier year shows only where it stood. Test: `FleetTests`, "A rival seen sailing into your worlds".

Not yet: the camera does not go to what happened; a battle fought by hand in the battle window is marked when it is joined, and
its result replaces the words, but the year does not play again; trade does not move on the lanes (GAPS N12); a plague or a
crisis front does not spread across the map (GDD "crisis creeping from an edge").
