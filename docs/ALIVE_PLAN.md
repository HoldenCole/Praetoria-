# Making it alive: the plan from the persona round (2026-12-16)

The persona round (docs/PERSONA_PLAYTEST.md, round 5) asked six unbiased players whether the game feels alive or broad. They agreed
with the owner on the map, the domain and the characters, split on war, and found what the owner had not named: a Senate that never
pushes back, and money with nowhere to go. Their one diagnosis, in the science fiction reader's words: "The game already finds the
great moments; it just files them." The depth is in the sums. The life is not on the screen.

The work below is ranked by how many players asked for it, unprompted, and by how near it lies to the owner's vision: a person in a
house, a found family, Red Rising. The audits of what exists today (characters, domain, war, map) are in the session's scratchpad
(alive/audit-*.md).

## 1. People who step out of the brief

Asked for by all six. Today a relationship is one number, other people act one verb a year (a slight or a visit), the spouse does
nothing, and a big story is a line in the year in brief.

- **The great knots staged as scenes.** A war won or lost, a trial of one of the house or the household, a protégé caught, a
  succession: a card with the people in it speaking, not a line. The brief leads with the year's most important event, not its
  latest lawsuit.
- **The household at your table.** The spouse, the grown children, the companions and wards come to the head with what the year did
  to them: the spouse when the house makes war on their birth house or kills its head; a child after a sibling's wedding; a companion
  when their old house falls. Each a scene with a choice, and the answer remembered.
- **Wants that are asked, not filed.** A found brother who never asks for anything in 24 years is the failure named. Each of the
  household holds one want at a time, asks it in their own words, and holds the answer against the head.
- **Answering a rival.** A slight can be answered: in kind, before the Senate, by a gift that shames, or let go, each read by the
  rest. Slights know what has happened (a war fought, a wound, a victory), and the pool grows so no line comes back in a game.
- **The spouse counts.** Their skills count in what they are given to run; their regard moves with what the house does to their
  birth house.

Built first (2026-12-16): the household at your table (docs/HOUSEHOLD.md, "At your table"), twelve scenes drawn ahead of the year's
reports by what the year did to the spouse, those taken in and the head's grown children, with promises that are kept or broken and
a regard that steps out as the person when it goes cold or warm; and the spouse's regard falling with each year of war on their family.

Built second (2026-12-16): answering a rival (docs/LIFE.md, "Answering a slight"). A slight dealt the head, or the head's close family
in the house, by one of another house is a question of the next year, with four answers, each read by the heads who think well or ill
of the slighter. Slights now know what has happened (a wound, a war lost or won, a wedding, a birth, a death, a war between the
two houses), from twenty new lines. The wants that were never asked now are (docs/AMBITIONS.md, "Wants that are asked"): leave to
court someone, a season at home with the spouse, a word for a step in their service. And the spouse counts where the persona found
it did not: blood the house sheds in the spouse's family moves the spouse, and brings them to the table ("Blood between your houses").

## 2. A Senate that pushes back

Asked for by the Paradox veteran and the political player as their first change.

- A coalition against a leading house votes against it, as one, and is seen doing so; emergency powers cannot carry 236 to 4 while
  one stands.
- No house's word swings 250 of 280 seats: the following of benches is spread, and a forecast is less certain the more is at stake.
- "Master the Senate" and its like take years.
- Wealth brings envy: the richest house draws embargoes, a Breaking of a Company, suits.

Built first (2026-12-16): envy (docs/LADDER.md, "Envy"). A treasury of 25,000 credits or more that holds half as much again as the
next house's draws one roll a year for the Reach, at 15 in 100 and more the further ahead it stands, to 40; the coldest house whose
head thinks 20 or less of you moves an embargo, the breaking of a company you control, or a suit, and says why: "Your treasury holds
30,000 credits, six times what the next house holds, and Tullus has been saying so in the chamber."

Built second (2026-12-16): the coalition votes (docs/SENATE.md, "The coalition votes"). From its third year, every house that is not
your friend and does not depend on you leans 2 against your business and 3 against your emergency powers, says so among its reasons,
and is named after the count: "The coalition against your house voted as one: ... seats against." Master the Senate asks the
consulship before the bench, and a house of the coalition on a bench you lead does not follow your vote.

## 3. Wars that end in battles

Asked for by the war gamer, the economic player and the science fiction reader; the family player asked for war to be learnable.

- Fleets that keep together: new hulls join the fleet in port, a province's levies sail as one, Merge on the Military window, and one
  action to send several fleets to one rally point.
- An invasion does not end on its timer with a fleet closing on it; enemy fleets hold their capitals; a battle waiting and a siege laid
  are said in the brief and before End Year.
- One forecast for every fleet bound to the same battle; a battle that is not settled before the first card.
- A house without a fleet fights with money: convoys and insurance, war bonds, hired defenders who save a claim, peace bought through
  friends in the Senate, and warning that a war is coming.

Built first (2026-12-16):
- New hulls join the fleet in port: the greatest fleet in commission at the yard takes them, and a squadron founded while the fleet
  was away folds into it when it comes back (docs/MILITARY.md, "New hulls join the fleet in port").
- Merge sits on the fleet's own row on the Military window, not under Orders, and its drawer gathers every fleet lying there at once.
- An invasion spent on its timer stays in the field a year more while a fleet of the Reach is under way to it: the war ends in the
  battle (docs/BEYOND.md, "An invasion waits for the battle").
- A siege the house lays is an alert, with its clock. A battle waiting already has its card, with what happens if it is left.
- The staff's odds on a move count the house's other fleets bound for the same system: "At Anvil, with the Second Squadron bound there
  too: ...".
- A house at war with two fleets or more keeps the least of those at its seat there (`NpcAi.SeatGuard`): no enemy capital lies open
  with every fleet out.
- One order (one treasury action, since 2026-12-24) sends several fleets to one rally point: the move dialog offers "Send with it", the house's other fleets lying still that
  may sail the same course (`StaffEstimate.SendWith`), each a treasury action, and the staff's odds count the ones chosen.
- Warning that a war is coming: a house that outguns you and whose head thinks within 15 of the regard where houses go to war is an
  alert ("House Corwin is near to war with you"), and "ready for" once it is past it, by the rule the houses keep (`NpcAi.WarNear`).
- A sword bought: under each war on the Military window, the houses at war with the enemy for you, and "Pay a house to make war on
  them": a third house takes its hulls at 2,500 credits each (never under 10,000) and is at war with the enemy for your gold
  (`Subsidy`, docs/MILITARY.md, "A sword bought").
- An enemy weighs the hulls of every house at war with it for you when it weighs a peace (`FleetSystem.SideOf`).
- Peace through a friend: a house whose head thinks well of both sides carries your peace to an enemy that will not hear one from
  you, for its fee (docs/MILITARY.md, "Peace through a friend").
- The War of the Reach is said as one war that no house declared (`War.Great`), not "You declared war on" twenty houses.
- Levies that sail as one: the levies one house sends from one world in a year are one fleet (docs/PROVINCES.md, "One fleet a
  house, a world").
- Insurance on the ventures: the underwriters of the Exchange pay for a venture sacked as its world falls, at 2 in the hundred
  a year at peace and 8 at war, and the warning of a war near says when the ventures are not insured (docs/MILITARY.md,
  "Insurance on the ventures"). Convoys stay out as things of their own, by the owner's instruction.

## 4. A domain that shows, and money that matters

Asked for by all six.

- World buildings worth their cost in what they do, not in coin alone: prosperity, growth, defence, a world visibly richer.
- Payback reckoned from the house's own position.
- Materials as a problem solved once: a standing buy for the shortfall.
- Late money with somewhere to go: great works, games for the city, a fleet, patronage, buying a vote of the people.

Built first (2026-12-16):
- Materials as a problem solved once: a standing order "For the sites" buys what the building sites will want beyond the stores, up
  to its units, and nothing when the stores hold enough (docs/ECONOMY_MARKET.md, "Standing orders"). A site that stalls for want of a
  good says the order would buy it.
- Payback reckoned from the house's own position: the build list's Lifts column, what a building's prosperity brings the world's
  own line and the house's ventures in its system, counted in its payback, on the House window and the system panel alike
  (docs/BUILDINGS.md, "What it lifts"). Honest and small on a bare world: the lift is worth most around the house's ventures.
- Late money pointed at: the Ledger's note on idle wealth names up to three things coin buys besides more coin, each with its price
  and what it gives, and links to To spend on (docs/MONEY.md).
- Sinks with the scale of a late treasury (the persona round 5 found 30,000 to 129,000 idle): the To spend on tab now holds six
  foundations at 12,000 each, two chains of beacons in every region at 10,000 and 15,000, a hall at 25,000, endowments up to
  20,000 a time, a world renewed three times at 5,000, 8,000 and 11,000, a world bought at ten years of its yield, and the great
  works; well over 200,000 of lasting things, each saying what it does before it is paid (docs/WEALTH.md, "To spend on, late").
- Growth from a building, said where it is built: a building that lifts a world to thriving (75) says it draws people, a point
  more of growth a year (docs/BUILDINGS.md, "What it lifts"); the map's Prosperity overlay calls the same worlds thriving.
- Defence felt in a war, said where it is built: a work of defence offered says what a siege of the world would then take
  (docs/BUILDINGS.md, "What it does to a siege"). A bought sword and a friend's peace are priced on the scale of a late treasury,
  2,500 and 1,500 credits a hull.

## 5. The map where decisions live

The political player rated it 3/10, the Paradox veteran 6/10 "to read and almost never to act".

- Enemy fleets and fronts drawn zoomed out; sieges and battles marked where they stand. Built in part: a rival seen under way is
  drawn under way, its course dashed, red at war (docs/GALAXY.md, "A rival seen under way"), and a house at war with yours keeps
  its fleets on the chart from far off (docs/GALAXY.md, "The chart at three distances"). Sieges carry their clock on the star, and
  the year's battles and worlds taken leave a sign beside it until the next year turns, from far off too (docs/GALAXY.md, "The year
  played back").
- The house's domain visible: its worlds grown, its works standing. Built in part: the Prosperity overlay, and a rival's world
  says what stands between the houses (docs/GALAXY.md).
- The ties between the houses on the borders (the map audit, K7). Built: the Diplomacy overlay colours a client, a patron and a
  truce above the regard, and the world's note says the truce's year (docs/GALAXY.md, "Map modes"). A fleet held by office is
  marked apart from the houses' own, an ivory star over its chevron.
- A lawlessness layer (built): the Lawlessness overlay colours each region's lanes kept, unsettled or raided, and its note says what
  the raiders take of the region's earnings, what keeps them down, and what a chain of beacons would do there and cost
  (docs/GALAXY.md, "Map modes").
- The year played back on the map (built: docs/GALAXY.md).

## 6. The Academy as a crucible

The science fiction reader and the political player: the war game, "billed as a turning point, is one click". A war game over
several terms with its own choices and its own costs, whose outcome the classmates remember.

Built (2026-12-16): the Republic's war game is drawn in the second term, the cadet commanding the Blue side against the year's
front-runner; a second named and the side drilled or the Red plan read (at the cost of marks, or the risk of being found out); three
engagements fought on the odds of skill, a catch and the dice, the Red commander ordering by habit and then answering the cadet's last
order; a laurel for the winning commander, and the second, the side and the Red commander remembering it, each with the deed
(docs/ACADEMY.md, "The war game").

## Order of work

1 first, because every player asked for it and it is the owner's vision; within it, the staged knots and the household at your
table first, since they turn what the engine already knows into scenes. Then 2, then 3, then 4 with 5 beside it.
