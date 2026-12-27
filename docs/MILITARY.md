# The military depth: tactics, command, supply, loyalty

Owner's direction (2026-11-09): deepen the military pillar — roles and promotions, campaigns, decisions in combat,
weapons and tactics, the character as front-line commander or general or Achilles figure, expanded fleet combat,
loyalties that move fleets, supply lines and resources. GDD §6 ("decisions: battles, deployments, loyalty-vs-orders"),
§13 ("each rung = command of larger resources"), §17 (the strategic three). The rules live in `content/fleets/rules.json`
under TACTICS, COMMAND, SUPPLY and LOYALTY; the engine is `FleetSystem` (`DepthFactor`, `FlagFactor`, `Supply`,
`Campaigns`, `Loyalty`, the battle's stance edge, prizes and commander outcomes) and the commands in `FleetCommands.cs`.

## Tactics: the stance and the loadout
Every fleet fights in a **stance**, set free of charge (`SetStanceCommand`):

| stance | power | own losses | note |
|---|---|---|---|
| line (default) | ×1.0 | ×1.0 | |
| press | ×1.15 | ×1.3 | the charge |
| skirmish | ×0.9 | ×0.6 | harass and evade |
| boarding | ×1.15 | ×1.3 | the press with prize crews: on victory, 2 manpower buys one hull per four the enemy lost |

The wheel: **the line beats the press, the press beats the skirmish, the skirmish beats the line** (boarding counts as the
press); the side with the edge fights at ×1.15. The dominant stance of a side is its largest fleet's. In a battle on the map,
fought in three rounds (below, "A battle in three rounds"), the stance is the order of battle its admiral leans to and the edge is a
round's; the figures in this table hold for the battles beyond the Reach. Rival houses pick a
stance by the odds (`NpcAi.Posture`): press when they outgun every enemy by half, skirmish when outgunned, boarding when
a tactician has manpower to spare.

A fleet's **loadout** is guns or **torpedoes** (`SetLoadoutCommand`, loaded at a world of your own with an isotope in
store): with isotopes in the house's store a torpedo fleet fights at ×1.25 and burns one isotope a battle whatever the
outcome (on the map, torpedoes are a card played once a battle, and the isotope is spent when it is played); with the magazines
empty the tubes are so much dead weight. This is the GDD's "special materials needed for
weapons" made tactical.

## Command: the front, the flag, the Achilles
A commander (`Fleet.AdmiralId`) has a **style** (`SetCommandStyleCommand`, flags `command:front` / `command:flag`):
- **The front.** The fleet fights at +10%, the crews' loyalty rises a point a turn for a commander who shares the line,
  and every victory adds a point of **valour** (`valour:<id>`). The commander's chance of dying with the line is
  doubled. At three points of valour the commander becomes an **Achilles** (flag `achilles`): +15% more to any fleet
  they lead, two legitimacy to the house, and a name the Reach speaks — the raw material of a Caesar (docs/REPUBLIC.md).
- **The flag.** A Commander or better on the military track may command from the rear: every fleet of the house fights
  at +3% per point of the commander's tactics (to +15%), and the commander never goes down with the line. The house's best
  commander at the flag counts, wherever they are, and the order, the sums and the staff's working all say it by the one rule
  ("Kessa Vane at the flag, tactics 6 at 3% a point of tactics, at most 15%, +15%"; `FleetSystem.FlagRule`, `StyleSays`; the
  playtest of 2026-12, I29: "+3% per point" on the order and "+15%" in the sums for a commander of tactics 4).
- **None.** The captains fight the ships.

**The command cap**: a commander may lead 2 hulls plus 3 per rank on the military track without strain (a Cadet 2, a
Lieutenant 8, a Captain 14); a fleet above its commander's cap fights at ×0.9. Promotions matter because fleets grow.

## Supply lines and campaigns
Every fleet carries **supply** (0–100). Within one lane of a world of its house it is in supply and recovers 25 a turn;
a **Fleet Supply Depot** (building, 6 materials and 400 credits) reaches two lanes. Beyond that the fleet drains 15 a turn
(8 within two lanes of home). Under 40 it fights at ×0.8 and loses readiness; a fleet that begins a turn at nought
loses a hull to desertion. Raiders live off the lanes.

A **campaign** (`DeclareCampaignCommand`, 2 influence, one at a time) names an enemy's world as the war's object for
eight turns: the house's fleets within two lanes of it fight at ×1.10 and count as supplied. Rival houses at war
declare one on the nearest enemy world. Flags for content: `campaign_declared`, `campaign_open`, `campaign_over`.
A campaign ends when its object is taken (the persona loop, round 3, war 16): from that moment it is no longer named the war's
object (`CampaignTarget`), and at the turn its supply and its +10% end and the player is told that another of the enemy's worlds may
be named. The Merge drawer offers only fleets that could be folded in (`FleetCard.MergeCandidates`): the house's own, no free company,
no levy, on the same side of an office, lying where the fleet lies or bound there (round 3, war 27).

## Loyalty: the crews' and the commander's
Every fleet's **loyalty** (0–100, 70 to start) drifts +2 a turn when paid, fuelled and supplied; −4 when the house is
insolvent, −2 when the tanks are dry, −2 when supply is short, −2 when the house's **officers** estate is hostile (+1
when loyal), +1 under a commander at the front; +8 after a victory, −8 after a defeat. Under 30 the crews **will not
sail** on orders (the move is refused); under 15 a hull **deserts** each turn. Flags: `fleet_restive`, `fleet_mutinous`,
`fleet_deserts`.

## Laid up

Built 2026-11-21 from the playthroughs (docs/PLAYTHROUGH.md, Medium, War and peace: S50, S74). Before this the only way
to cut a fleet's cost was to pay hulls off: they were broken up for a quarter of their materials and were gone.

A fleet lying at a world or station of its house may be **laid up** (`LayUpFleetCommand`, one treasury action): the
hulls are kept and the crews paid off. While it is laid up (`Fleet.LaidUp`):

- it costs 25 in a hundred of its keep (`FleetRules.LaidUpUpkeepPct`), rounded up, so never nothing; where that is the whole
  keep (a corvette's or a frigate's hundred), the Lay up plate says the keep stays as it is and only the fuel is saved (round 4, I7);
- it burns no helium-3, and its hulls are not in the house's fuel bill;
- it has no readiness and gains none;
- it takes no order that needs crews: to sail, to go beyond the Reach, to be hired out, to drill, to refit, to detach
  hulls, or to merge with a fleet in commission; each refusal says it is laid up;
- its hulls are not counted in the house's strength (`FleetSystem.StrengthOf`), wherever strength is weighed: the navies'
  table, a title's test of strength, what rivals and the Senate make of the house;
- if the system is attacked it fights as any fleet with no readiness does, at half weight.

It is **put back in commission** by the same command in any year (one treasury action): it may sail again and is counted
again, costs its whole keep and burns fuel, and starts with no readiness, gaining the usual ten a year at anchor. Nothing
is broken up either way. A fleet held by office, a levy and a hired company cannot be laid up. Only the player lays
fleets up: the other houses do not.

## A forecast of fuel

The Military window's helium-3 figure used to be the tanks divided by the year's burn. A house that brought up as much
as it burned was told it had a few years left. It is now `FleetSystem.Outlook`: what is in the tanks, what the fleets
burn, and what the year's accounts leave of helium-3 once that is burned. When more is burned than comes up, the years
are the tanks over the shortfall; when not, the tile says the tanks hold or fill, and by how much.
What the fleets burn is now reckoned by where they lie, and the Fuel section of the Fleets tab plans it ("Fleet orders, fuel,
readiness and hired fleets", below).

## The shipyard

Built 2026-12-05 from the persona playtest (docs/PERSONA_PLAYTEST.md, wish 11, P5): "a real shipyard reached from the fleet".
Hulls were laid down from the House window's worlds, a list of buttons under each world; the Military window only linked there.

The shipyard is a box over the game (`ShipyardBox.razor`), opened from three places: "Shipyard" on each fleet's card (on the yard
where that fleet lies, if it lies at one), "Lay down hulls" over "Your fleets", and "Open the shipyard" under a world's own
shipyard on the House window. Escape closes it. It is read from one projection in Core, `Shipyard.Of`, and offers only the
engine's own orders: `RaiseFleetCommand` and `RefitFleetCommand`. Nothing in the rules changed.

- **The yards.** Every world or station of the house in a system, with what it is given over to, a siege on it, and how many
  classes can be laid down there now. One is chosen; the rest of the box is about it.
- **Where the hulls go.** Said before the order: "New hulls here join the Vega Squadron, which lies there at readiness 80", or
  "found a new squadron there, at readiness 60". It is the same choice the order makes (`RaiseFleetCommand.Receiving`), so the
  box cannot say one thing and the order do another.
- **Each class.** What it brings (attack and defence), what it costs with a word to each figure, what it costs to keep a year,
  and what it needs (a rank, a shipyard world), marked when the house's rank is short of it. A quantity up to what the treasury
  pays for now (at most 20) and the plate; under a class that cannot be laid down, why, in the order's own words.
- **How long** (round 1, J-05). A frigate or a corvette is built within the year it is laid down; a cruiser takes a year and a
  battleship two (`buildMonths` in content/fleets/ship_classes.json). Each yard has slips: an order is paid by the share, a share
  a year, and launched in a season ("built in the summer of year 9"); an unpaid share waits on the slips, and hulls on the slips
  of a yard that is lost are lost with it (`Fleet.YardOrders`, `FleetSystem.Yards`). Nothing is laid down at a yard under an
  enemy's guns ("The yard at Tessaly is under House Corwin's guns"). The box lists the slips and what the yards did this year.
- **Refit.** Every fleet of the house that is not beyond the Reach, those at a yard first, with its hulls, readiness, where it
  lies, the materials a refit costs and why it cannot be refitted now.

Tested in `tests/WishShipyardGTests.cs`: each berth says what the order says for every class at every yard in five starts, the
hulls go to the squadron the yard named (or a new one at readiness 60), and a fleet at a yard is refitted from it while one under
way is not.

## Commanding a navy

Built 2026-11-23 from the owner's list (docs/PLAYTHROUGH.md, Hard):

> Commanding a navy: captains to appoint from the service, squadrons split and joined, supply lines, hulls laid up, and a
> year-end report of the war. The pieces are in Medium; together they are a system (S50, S65, S72, S74, S27).

The soldier's notes it comes from (docs/playthroughs/soldier.md): 27 (a world fell with no report), 50 (leave a guard),
65 (move the flag, "appoint captains from the service"), 72 (supply), 74 (lay up), 76 (an officer who could not be given
a command). Everything is on the Military window: each fleet's card on "Your fleets", and a new tab, "Wars".

### Captains

Each fleet may have a **flag captain** under its admiral (`Fleet.CaptainId`). A captain is a living member of the fleet's
house, of age, **in the naval service at the rank of Lieutenant or above**, who is the admiral of nothing
(`FleetSystem.CaptainRefusal`: one rule, for every house). `AppointCaptainCommand` names one for an agent;
`RelieveCaptainCommand` takes one off, free. Nobody is admiral and captain at once, nor captain of two fleets: a captain
named to a second fleet leaves the first, and a captain given a flag (`AssignAdmiralCommand`) leaves the captaincy.
A captain who dies, grows frail or leaves the house leaves the post. A levy keeps the officers its own house gave it.

What a captain does:

- **Readiness.** At anchor the fleet recovers a point more a year for each point of the captain's discipline. Under way
  it loses a point less a year for every two points.
- **Gunnery.** While the admiral commands, the fleet fights a hundredth harder for each point of the captain's gunnery.
- **Command.** A fleet with no admiral is commanded by its captain: it fights by the captain's own tactics, gunnery and
  leadership as an admiral's would be reckoned (`FleetSystem.CommandFactor`), not at 0.85, and it is the captain's
  command cap that the hulls are counted against. When the admiral falls in a battle the captain has the command from
  that moment, and the house is told. When the admiral is wounded the captain commands if the fleet does better so; a
  wounded admiral who would still do better keeps the command (`FleetSystem.Commander`).
- **The record.** A captain who commands in a won battle learns as an admiral does (the weaker of tactics and gunnery
  rises a point, within what they can learn) and it is written in the record of their life: "Won a battle as captain, in
  command of ...". One who commands in a lost battle may be wounded or killed, as an admiral may. The appointment is in
  the record too.

The other houses give their fleets captains by the same rule (`NpcAi`, with the admirals): the officer of the house with
the most discipline and gunnery who may be one. For them, as with their admirals, it costs no agent.

### Squadrons

- **The merge was backwards.** The option on a fleet's card reads "Fold <other> into <this>", and its refusal was reckoned
  that way, but the button folded this fleet into the other and so kept the other fleet's admiral. The button now runs
  the fold its label names, and the label says who commands afterwards. The receiving fleet keeps its admiral and its
  captain; if it has none it takes the other's.
- `MergeFleetsCommand.Refusal` gave no reason when one fleet was laid up and the other was not (`CanExecute` refused). It
  now says which is which and what to do.
- **A detachment of a chosen class.** `DetachHullsCommand` takes a class of hull (a list on the card: "the lightest", or
  any class the fleet has). Hulls paid off are still the lightest.
- **Under its captain.** A detachment may be sent under the fleet's captain. The captain commands the new squadron as its
  admiral, and the fleet is without a captain until another is named.

### Where a fleet stands

Supply, laying up, command and the cap were each said in a different place on the card. One line now says them
together (`FleetSystem.Stands`): in commission or laid up, and where; in supply or not, and why (`FleetSystem.SupplyWhy`:
the world of the house, the depot or the campaign's object that feeds it, or that none is within reach, and how fast the
supply falls); who commands and who is captain; and the hulls against the commander's cap. No convoys or supply lines
were added as things of their own.

### The account of a war

Each war between houses keeps an account by year (`War.Years`, kept by `WarLedger`). A year's account is closed when the
year turns, after the fleets are paid for, the battles fought and the sieges resolved. It holds: the battles and who won
them; the hulls each side lost, and the hulls taken as prizes by boarding; the worlds, stations and seats that changed
hands (taken by siege, ceded at the peace, or a province whose holder had no fleet left to keep it), and whether it was
the last the losing house held; the score as the year opened and as it closed; and what each house's fleets in
commission cost it in credits and in helium-3. A house in two wars bears its fleets once: the cost is shared between its
wars. What happens after the close (a peace, and what it cedes) is written into the war's last account, "at its end".

A war that ends, by a peace or because a house or a throne is gone, is kept among `World.PastWars` with its account and
how it ended. The accounts are kept for every war between houses, the player's or not.

It is shown:

- **In the year in brief**, under War, one paragraph for each war of the house: "The war with House Oriel, its third
  year: two battles, one won. You lost 3 hulls and sank 5. Cinder Gate was taken. The score stands 7 to 2; it was 4 to
  2. It cost 1,400 credits and 3 helium-3."
- **On the Military window, the tab "Wars"**: every year of every war of the house, standing and ended, and below them
  the wars between other houses.
- **As news**: a world taken or lost by siege, a world ceded to or by the house at a peace, a seat taken or lost, a
  captain taking the command when the admiral falls, and a war that is over, with the whole of it added up.

Found while building it: the battle lines in the year in brief were a year late. A battle is fought as the year turns and
is dated with the year that opens; the brief looked for battles dated with the year before. It now shows the battles
fought as the year turned.

Years written two ways (the playtest of 2026-12, C17): what happens as the year turns (the fleets' moves, the battles, the
sieges, a war that ends then) is written under the year that ended, as all that is written at a year's end is (deaths, the
Senate's votes). The chronicle dates a line written while the year turns so (`World.Turning`, `World.YearOfRecord`); a
battle keeps the turn it was fought at (`BattleRecord.Turn`, which the year in brief and the alerts read) and is shown under
`BattleRecord.Year`; a war's account under `WarYear.Year`, the year whose acts and turn it holds; a war that ended as the
year turned under `War.EndedYear`.

### The numbers

| what | number |
|---|---|
| lowest rank of a captain | Lieutenant, the third rung of the Navy (`FleetSystem.CaptainRank` 2) |
| lowest age | 16, the age of majority |
| to appoint a captain | 1 agent; to relieve one, nothing |
| readiness at anchor | +1 a year for each point of the captain's discipline, to +5 (on the usual 10) |
| readiness under way | 1 less lost a year for every two points of discipline, to 3 less (of the usual 5) |
| gunnery, under an admiral | +1% for each point of the captain's gunnery, to +6% |
| a captain in command | the admiral's reckoning on the captain's own skills (tactics 5%, gunnery 3%, leadership 2% a point), in place of 0.85 |
| ended wars kept | 40 of the player's house, 12 between other houses |
| what a war's year cost | the credits of the fleets in commission and the helium-3 burned, shared equally between a house's wars, the odd part to the oldest |

### What I chose

- A captain is a Lieutenant or above. An Ensign or a Cadet is refused, and so is anyone outside the naval service.
- One agent to appoint, as for an admiral. Relieving is free.
- The captain's two skills are discipline (readiness) and gunnery (the fight), and the sizes above: +5 readiness at
  most, 3 less lost under way at most, +6% at most.
- A captain in command is reckoned exactly as an admiral, with no penalty for being a captain. The only limit is the
  captain's lower rank, which gives a smaller command cap.
- A wounded admiral hands over only to a captain who would do better.
- A detachment under the captain makes the captain its admiral, and empties the captaincy of the fleet it left.
- A war's first account is the year after it was declared.
- The cost in the account is credits and helium-3 only, of fleets in commission, and it is divided between a house's wars.
- 40 and 12 ended wars are kept.
- A war that ends otherwise than by a peace is kept with a plain reason ("House X was no more").
- The news of a world taken opens the map at the world. The news of a world lost opens the Wars tab.

### What is not built

- Convoys and supply lines as objects (by the owner's instruction).
- Pay for captains: the payroll pays admirals only.
- A captain is at no risk in a battle the admiral commands, and no report (event) is about a captain.
- A captaincy teaches nothing by the year, as an admiral's post does; a captain learns only by a battle won in command.
- In the player's house no relative takes up an empty captaincy unasked, as they do an empty command.
- The other houses do not detach squadrons under their captains.
- Wars with the nations beyond the Reach are not in the account: they keep their own tally (docs/BEYOND.md).
- Manpower for drill, materials for refits and isotopes for torpedoes are not in a war year's cost.
- Hulls paid off are always the lightest: only a detachment takes a chosen class.

## A command by service

Built 2026-11-26 from docs/IDEAS_FROM_MODS.md, entry 1, which closes the first and fifth rows of the worklist (docs/GAPS.md
Q15 and R1):

> The player, or anyone of their house, can be given command of a fleet that is not their house's own: as a legate under a
> consul, the Admiral of the Reach or the holder of emergency powers, or as an officer lent to an ally for that ally's war.
> The victories, the valour and the crews' devotion are theirs. The hulls stay the owner's, and the owner or the Senate can
> relieve them.

> (Q15) A new man cannot rise to a command by service. (R1) Nobody rises by service. A person cannot ... command another
> house's ships, the state gives a command only to an office-holder, and under a throne no command is given at all.

Before this a fleet's commander had to be of the house that owned it (`AssignAdmiralCommand`, `FleetSystem.CaptainRefusal`),
and a house without land never got a fleet: in the scripted general's games (docs/QA.md, Q2) nobody of the house commanded
one in 11 of 24 when it was first measured, and in 9 of 24 when this was begun.

### The ways in

- **A legate.** Whoever holds the consulship, the Admiral of the Reach's office or emergency powers may name a legate from
  any house to a fleet under them (`NameLegateCommand`, one agent, on the Senate window under the offices). What is under
  each: the Admiral, the office fleets under the house's colours and the house's own fleets; a consul, the house's own
  fleets, and the state's fleet when no Admiral holds it; emergency powers, the house's own and every office fleet. Under a
  throne the Emperor holds every office, so the throne names legates too. Never another house's head (a head of house stays
  at home), nobody of the raiders or of a nation, and nobody of a house at war with the house whose fleet it is. The
  commission lasts while the one who named them holds the office; if the office passes to another of the same house, that
  one keeps the legate on.
- **An officer lent.** The head of a house at war may take an officer of another house to command one of its own fleets
  (`BorrowOfficerCommand`, one agent), with the leave of that house's head. The head gives leave to a house it thinks 10 of,
  or 0 if it is in the same war, and not while its own house is at war with somebody else. A head is never lent. The
  officer must not think worse than −20 of the one they would serve. It lasts while the owner is at war.
- **Seeking a command.** The head offers their own service, or a grown relative's, to an office-holder or a house at war
  (`SeekCommandCommand`, one agent, spent only if they are taken on). Taken or refused by plain reasons, each said with
  what is missing: tactics of 3 or a Lieutenant's rank in the Navy; renown of 10; the two houses at peace; the taker's head
  not thinking ill (below 0) of the seeker's head; the seeker not thinking worse than −20 of the one who would take them on;
  and a command free under the taker: a fleet of a house at peace with the seeker's, with no admiral, or one whose admiral
  is 2 or more below the seeker in tactics and is neither the taker, the owner's head, the player nor a general on the march. A
  relative who is defiant of the head will not go at the head's word.

### What it gives, and what stays the owner's

- **The commander's:** the victories (`CaesarSystem.Victories`, the triumph's count, the sway), the valour and the name of
  Achilles, what a victory teaches, the record of their life ("Won a battle in command of The Harker Guard, for House
  Harker, as legate."), the crews' devotion, and the house's general: `CaesarSystem.GeneralOf` now counts one of the house
  who commands a fleet of another's by service. A commander from the flag lends their tactics to the fleets of the house they
  serve, not to their own. The commander's house may pay the crews a donative and give the fleet a captain of its own house;
  that captain leaves with them. The war's account names who commanded each side's fleets by service.
- **The owner's:** the hulls (counted in the owner's strength), their keep and fuel, the admiral's wage, the prizes, the
  plunder of an expedition, and a standard taken or retaken: it goes to a commander of the owner's own, or to its head.

### How it ends

- The owner's head, or the one who named or took them, relieves them (`RelieveServiceCommand`, free): the one relieved thinks
  10 the worse of them. The Senate relieves by its recall, which a general of 40 sway or more can be given as before.
- The commander resigns, or the head of their house calls them home (`ResignServiceCommand`, free): whoever named them
  thinks 5 the worse of it.
- It ends of itself when what it rested on is gone: the office (unless it passed within the house), the war, the fleet, the
  peace between the two houses, the commander's life or health, the commander's house, or a fleet laid up. A commander who
  grows frail or lays their work down ends it at the year's end, and the owner is told why. A commander who dies gives it
  up that day, and one cast out of their house or taken back into one gives it up that day too (docs/HOUSEHOLD.md), so that
  nobody commands for a day the fleet of a house their own is at war with. A commander of another house who comes to lead
  their own house, by the old head's death or by a challenge, lays it down at the year's end: a head of house stays at home
  (the player's own head may serve). One who comes into the owning
  house (by marriage), or whose fleet passes to their own house, keeps the command, by right now and not by service. The
  owner giving the fleet to one of its own relieves the commander by service; the owner may also shift them to another of
  its fleets, or fold their fleet into another: the service goes with them into a fleet that had no admiral, and ends if the
  other has its own. A detachment is not sent off under a captain of the commander's house. One of the house who commands
  another's fleet by service and is given a fleet of the house (by the head, or granted what they asked for) lays the
  other down first, and its owner is told.
- An office fleet no longer keeps the admiral of a house that has lost the office (found while building this: the old
  Admiral's officer stayed aboard the Reach Squadron when the office passed). A legate named to it is kept.

### Other houses

Every year (`ServiceSystem.Tick`, after the Senate's business):

- **Office-holders** of other houses name a legate where a fleet of two hulls or more under them has no admiral, or somebody
  is a clearly better commander (2 tactics) than the one it has: only somebody with tactics of 4, a name, not the head of a
  house, from a house the holder thinks 20 of (or 0, of the holder's bench). One a year each, and two at a time at most. If
  the best is the player's head, the player is asked. A relative of the player's house in office does not give the house's
  own fleets to anybody (the head does), and on an office fleet of the house fills only a command that is empty; nor does
  any office-holder put out unasked a commander the player's head put on a fleet of the house.
- **Houses at war** with a fleet of two hulls or more that nobody of their own commands borrow an officer from a house whose
  head gives leave. One of the player's house is asked for, and the player gives leave or refuses.
- **Younger people** (not the head, 45 or younger, with no command, in the Navy or with tactics of 3) look for a command of
  their own when their house has none to give them, by the same rules the player is held to, with their head's leave if
  they would be lent. One in three of them looks in a given year, and nobody more often than once in five years. One who
  would serve the player is put to the player.

What is put to the player (`AnswerServiceCommand`) is answered on the Military window within the year, and shown in the
outliner. A refusal costs 5 of the asker's regard; leave given gains 10. The asker does not ask again for the same person
for five years, and turns to the next instead; an ask left unanswered for the year is taken as a no, without the cost. An
offer to the player as consul, Admiral or holder of emergency powers is taken on by the office (a legate), and one to the
player's house at war, for the war (an officer lent). Leave to lend a relative who has since become the head, or left the
house, no longer stands. To be named legate is asked of the head by name: when the seat passes (by a death at the year's
end, or a head standing aside), what was asked of the old head is not put to the heir, who can neither take it nor refuse it.

### The Caesar road

A legate whose crews come to love them is a general like any other: the triumph, the recall and the three gates
(docs/CAESAR.md) read the commander, not the owner. The hulls whose crews would follow count toward the four a march asks.
When another house's general would cross, the strength weighed is the house's own and the hulls that are the general's by
service; and when a general crosses, a fleet they command by service whose crews are theirs goes over with them and is the
general's house's from that day (as the legions of the state went with Caesar). The gates themselves are unchanged.

### On the screens

- **Military window, a tab "A command by service"** (`data-service`): the commands the house's people hold by service, each
  with a button to resign or call them home (`data-resign`); the house's own fleets under another's commander, and legates
  the player named, with a button to relieve (`data-relieve="<fleetId>"`); what is asked of the head (`data-answer-ask`); offers
  to seek a command for the head or a relative, to every office-holder and every house at war, each greyed with its refusal
  (`data-seek-command="<holderOrHouseId>"`); and, when the house is at war, officers it could ask for (`data-borrow`). With
  nobody to seek a command of, it says why truly (`ServiceSystem.NoTakersSays`): the seeker holds the office that gives
  commands ("Nobody gives commands to others now but you: you hold the Admiral of the Reach"), the house's own wars, or a war
  with a nation, which is the Reach's and in which each house commands its own fleets (the playtest of 2026-12, I23: "no
  consul, Admiral ... sits, and no house is at war" to the Admiral, in the Concord's war). The Admiralty's line names who
  commands each office fleet under the holder ("The Reach Squadron, 4 hulls at Aurelia Prime, under Dorn").
- **Senate window, Offices and parties:** a consul, the Admiral or the holder of emergency powers sees each fleet under the
  office with a choice of who could be its legate (`data-name-legate="<fleetId>"`).
- The general and the Senate: a fleet commanded by service by one of the house is listed for a donative.

### The numbers

| what | number |
|---|---|
| to name a legate, borrow an officer, or be taken on when seeking | 1 agent; to relieve, resign or answer, nothing |
| skill in command a taker asks | tactics 3, or a Lieutenant's rank in the Navy |
| a name a taker asks | renown 10 (a Lieutenant's rank alone gives it) |
| regard the taker's head must have for the seeker's head | 0 or better |
| a command is free | no admiral, or an admiral 2 or more below the seeker in tactics |
| leave to lend an officer | the lending head thinks 10 of the borrower, or 0 in the same war; not while at war with another |
| the most ill an officer may think of the one they serve | −20 |
| regard moved | named: +10 to the one who named them; the two heads +5 each way; one displaced −10; relieved −10; resigned −5; asked and refused −5; leave given +10 |
| a no, or an ask left unanswered, is remembered | 5 years: the asker does not ask for the same person again, and asks the next |
| other houses' legates | tactics 4 or more, a fleet of 2 hulls or more, from a house thought 20 of (or 0 of the same bench), one a year, two at a time |
| other houses' seekers | 45 or younger, not the head, one in three a year, once in five years |
| ended commands kept | 40 |

**Measured** (`praetoria roads --scenario all --seeds 3 --turns 60`, the scripted general on eight starts and three seeds,
before and after; and `praetoria service`, a passive player):

The scripted general (docs/QA.md, Q2) now seeks a command by service for the head or a grown relative when nobody of the
house commands anything, and takes one that is offered, while it goes on building a fleet of its own:

| The general, 24 games of 60 years | before | after |
|---|---|---|
| one of the house commands a fleet (its own, or by service) | 15 | 22 |
| nobody of the house ever commands one | 9 | 2 |
| a battle won | 17 | 17 |
| the Senate votes a triumph or a recall for the house | 7 | 6 |
| the line is crossed | 5 | 3 |
| the march ends: a throne, or broken | 2 | 3 |
| the march is swallowed by a larger war | 4 | 0 |

It sought a command and was taken on 48 times, and took one offered 4 times. What refused it most: tactics under 3 with no
rank in the Navy (222 years, the head or a relative who is not a sailor), a house at war with the taker (125), and a taker
who thinks ill of the house (71). (Measured again after the review's mends: the table above is unchanged, and before them it was
taken on 68 times.)

With nobody steering the player's house (`praetoria service`, a passive player), measured again on the merged build after
the review that followed the merge (the three ideas of docs/IDEAS_FROM_MODS.md together):

| | two games of thirty years, the Old Lion | sixteen games of thirty years, every start |
|---|---|---|
| commands by service begun | 19 | 65 |
| held by other houses' people | 16 (8 a game), of 7 houses | 61 (3.8 a game), of 11 houses |
| held by the player's own house | 3 | 4 |
| legates named by a consul | 18 | 41 |
| legates named by the Admiral of the Reach | 1 | 9 |
| officers lent to a house at war | 0 | 15 |
| of them sought by the one who held it | 3 | 22 |
| battles won under them, and lost | 0 and 0 | 3 and 0 |
| years held in all | 62 | 309 |
| put to the player to answer | 0 | 11 (28 before an ask left unanswered was taken as a no, when the same was asked year after year) |
| how they ended | the office passed 5, the one who named them died 4, another given it 3, the fleet passed 2, the commander died 2, the commander came to lead their own house 2; 1 standing | the commander came to lead their own house 16, the one who named them died 11, the office passed 10, the commander died 5, the fleet passed 4, another given it 3, the fleet gone 2, the commander cast out 1; 13 standing |

Most are a consul's legate on a fleet of the consul's own house, held a few years and ended by the consul's death or term,
or by the legate coming to lead their own house. The other houses' younger officers find a command a little more than once
a game. On the Old Lion the count is nearly twice what this idea gave measured alone (10 in two games), and it is the
friends handed down at a succession (docs/LIFE.md, "Friends and enemies handed down") that make it so: a holder who
thought well of a house's old head thinks 20 the better of the new one, and 20 is what a holder asks of another house to
name a legate from it. Played the same way with nothing handed down, the two games give 11. That is the rule as meant (a
friendship handed down is a friendship), and it is left so.

The Caesar road, measured as docs/CAESAR.md measures it (`praetoria caesar --scenario all --seeds 10`: six Republic starts,
ten seeds, sixty years, a passive player). The doc's rule is that another house's general marches about one game in ten or
less; it was rarer than that before, and it is the same now:

| another house's general, in 60 runs | before | after |
|---|---|---|
| was of the first rank | 5 | 4 |
| was loved | 51 | 53 |
| was both | 2 | 0 |
| passed all three gates | 1 | 0 |
| would have marched | 1 | 0 |
| civil wars, and the Republic fell | 0 and 0 | 0 and 0 |

So the road is open to a legate (the tests show one counting devoted crews of another's fleet, and the crews going over), and
it is no more often walked: a legate's commission is short, and the gates are unchanged.

### What I chose

- Three authorities name legates, and each over its own fleets as listed above; the consul has the state's fleet only when
  no Admiral holds it, so that the Admiral is not overruled by a consul.
- A commission ends with the office, but is carried over when the office passes within the same house.
- An officer lent goes home when the owner is at war with nobody; a head is never lent; a house at war with another does not
  lend.
- The gates for being taken on are tactics 3 or a Lieutenant, renown 10, a head who thinks 0 or better, and a command free:
  no admiral, or one 2 or more below in tactics. The same gates for every house.
- One agent for each act that gives a command; relieving, resigning and answering are free.
- The regard figures in the table.
- Other houses: tactics 4 for a legate, fleets of 2 hulls, 20 of regard, one a year and two at a time; seekers 45 or younger,
  one in three a year, once in five years. These were set so that a command by service is a thing that happens a few times
  in a game, not every year.
- The Senate relieves only by its recall; there is no new motion.
- The player's head is asked before being named legate or lent; a relative of the player's house named legate by another
  accepts by their own will (the head may call them home), but is not lent without the head's leave.
- A no, or an ask left unanswered, is remembered for five years, and the asker asks the next instead.
- A relative of the player's house in office gives none of the house's own fleets, and fills only an empty command on an
  office fleet of the house; no office-holder displaces unasked a commander of a fleet of the player's house.
- One who comes into the owning house keeps the command; folding a fleet carries the service into one with no admiral and
  ends it in one with its own; a captain of the commander's house is not given a detachment.
- A legate does not order the fleet's movements: the owner sails it, the legate commands it in battle and chooses their own
  style.
- A general's devoted fleets held by service go over to the general's house when the line is crossed.
- An office fleet's admiral of a house that no longer holds the office lays the command down.
- A command by service ends the day the commander dies, is cast out of their house or is taken back into one; one cast out
  into the house whose fleet it is keeps it by right. One of another house who comes to lead their own house lays it down at
  the year's end, as a head is never lent or named.
- To be named legate goes with the head it was asked of: it is not put to the heir.
- A friendship handed down at a succession counts toward the 20 a holder asks of another house, as any regard does.

### What is not built

- No report (event) about a command by service: what happens is told as news, on the Military window and in the outliner.
- A legate cannot order their fleet to sail or set its stance; only the owner's head can.
- A legate is paid only the admiral's wage the owner already pays; there is no share of the spoils for the commander's house.
- The player's own relatives do not seek a command of themselves; the head offers their service. Other houses' do.
- The Senate has no motion to relieve a commander by service short of a recall.
- Another house's head is never named legate or lent (only the player's head may serve).
- Nobody serves in another house's household (the other half of GAPS R1).

## A decided war ends

Built 2026-11-28 from the review against Steam (docs/STEAM_REVIEW.md, item 13). The review's long campaign found a war with the
player standing at nought to ten in its sixteenth year with every peace refused: the house ahead smelled victory and would not
hear of one, the house behind had no world it could give, and no fleet met another. Only wars between other houses ended of
exhaustion. Now a war past the weariness threshold (`warWearinessTurns` in content/fleets/rules.json, six years, the same that
makes both sides' worlds restless) is weary (`FleetSystem.Weary`), and:

- **The side ahead takes its price.** In a weary war the side behind can buy a peace with the tribute the score says
  (`HousePeace.Terms`), or a world, from the Military window, however the side ahead smells victory. A white peace is still
  refused while it does, and a house that only outguns the player is not made to take one. Before the threshold the refusal
  says from which year the price will be taken.
- **A house ahead of the player's sends its terms** (`OfferTermsCommand`, the head flagged `offering_terms`): the report "The
  Victor's Terms" (`the_victors_terms` in content/events/war_front.json) offers paying the tribute, giving up a world, or fighting
  on. Fought on, the envoy comes back after three years at the soonest; meanwhile the terms stand under Wars in the Military
  window, and the war card and the alert say they have been sent.
- **A house behind or level sues** (the existing envoy, `the_envoy_of_peace`), as a house that has lost half its hulls already did.
  Its answers that name a price are open only to the side ahead (the condition `warLead`): its words say the envoy's house pays.
  Its answers that make or refuse the peace ask that the war still stands (`atWar`), and a fifth answer, open always, thanks the
  envoy and sends them home with no terms asked: a peace made before the envoy is heard is not made again, and the chronicle does
  not say a war ended that had ended already (the playtest of 2026-12, B3; a locked answer says "the war with ... is over").

- **A war with nothing left in it ends** (the playtest of 2026-12, C13: eight houses at war with a house that had no world and
  no hull, none of them fighting). A house with no holding, no province on another's world and no hull (`FleetSystem.Spent`)
  can neither be fought nor fight: each year's turn ends every war with it, the player's as much as any, with a line in the
  chronicle and the news, and no rival declares a war on a player's house in that state. A war declared on the player's house
  within a year of a peace between the same two houses says so with the declaration ("It breaks the peace made in year N",
  `FleetSystem.PeaceBroken`), as does a war that a refused demand for a province brings.

A war for a throne is not ended this way (docs/THRONE.md). `tests/WarWearinessTests.cs` holds it: the price taken once weary
and refused with its year before; the terms sent, the report bound and its answers open, the tribute paid and the war over; the
envoy asking no price of a house behind; and a weary war with the player never standing unanswered for four years.

## Storm, starve or bribe

Built 2026-12-05 for the war gamer's W8: "four years of siege, then a single report. I would have liked choices on the way:
storm it, starve it, bribe the khan's governor." A siege is laid as before: a fleet over a world of a house it is at war with,
none of the holder's there; the blockade halves what the world yields, and the clock runs to the years its walls are worth
(`FleetSystem.SiegeRequired` and a nation's `walls`). Now the besieger chooses each year how to press it at the next turn of the
year (`SiegeOrderCommand`; `FleetSystem.SiegeChoices` gives the three with their sums; `FleetSystem.Siege.cs`):

- **Starve** (the order a siege stands under unless another is given): slow and cheap. It falls for certain when the clock runs out,
  and before that it may yield: 15 in 100 for each year the blockade has stood after the first (15 in the second year, 30 in the
  third). It costs nothing but the fleet's keep.
- **Storm**: fast and dear. The fleets over it count their hulls times readiness; its walls count 2 for each year of siege left. The
  chance is the fleets' count against both counts together, never under 5 in 100 or over 95 (6 hulls at full readiness against 3
  years left: 6 against 6, 50 in 100). It takes 2 manpower for each year of walls whether it carries or not, one hull for every two
  years of walls if it carries and one for every year if it is thrown back (never the last hull), and readiness −15. Thrown back, the
  siege stands with its years kept, and the blockade's own chance still holds that year.
- **Buy the governor**: a purse of 500 credits and 300 for each year of walls, paid whether it is taken or not. The chance is 20, and
  half of what the governor's loyalty falls short of 100, and 5 for each year of blockade, and 25 for a grasping governor (Greedy, one
  who would amass a fortune, or one already in foreign pay), never over 90. Loyalty is 50, and half what the governor thinks of the
  holder's head, and 15 for one of the holder's own house. A head who governs in person, and an Honourable or Just governor, never take
  a purse; a world with no governor is the garrison's commander's to sell, at loyalty 50. Taken, the governor goes with the purse and
  the world falls. Refused, it is talked about: legitimacy −3 and the holder's head thinks −10 of the besieger's; and nobody carries a
  second purse in that siege.

The order is spent when the year turns: the next year is a blockade again unless another is given. The rolls are by hash of the
world, the besieger, the year and the way, so a game reloaded agrees. A sack (a house raiding a nation's world) is a season's work
and has no choice.

**Scenes under the walls** (2026-12-24, `SiegeScenes`; `content/events/siege.json`). While the house presses a siege, the reports bring one of six
scenes from under it at least every other year: a truce to bury the dead, bakers who come out for flour, a tunnel, an envoy with a price, the crews' winter, the one who
holds the world asking for a word. They move the siege's clock a year on or back (`siegeClock`), never to its end.

**Other houses** of the Reach choose by a rule from the same turn of the year a player's first order would (`FleetSystem.NpcSiegeWay`;
a siege is counted its first year as it is laid, so the first choice falls at its second): they storm at 60 in 100
or better with three hulls or more and the manpower in hand; else they buy the governor at 50 in 100 or better if the purse leaves
them 1,000 credits; else they starve it. A nation beyond the rim starves it.

**On the screens.** The world's card on the map, the fleet card on Military and the sieges on Wars show the three as plates
(`SiegeWays.razor`) with the chance beside each, the sum and the cost in the tooltip and written out under them for the way ordered,
and why one may not be ordered (no crews over it, the manpower or the purse short, a governor who would never take it, a purse
refused already). The way ordered is lit. The note under a world your fleets could take says the choice comes once the siege stands.

**Measured** with a passive player, 8 starts, 3 seeds, 30 years each (the senate probe, the counters below): other houses stormed
12 times and carried every one (they storm only at 60 in 100 or better), offered 4 purses and had all four refused, and 25 worlds
yielded to a blockade before their clock ran out.

Counters: `storms_carried`, `storms_failed`, `siege_bribes_taken`, `siege_bribes_refused`, `sieges_starved_out`. Tests:
`tests/WishSiegeCTests.cs`. Two older tests moved because a blockade may now starve a world out before its clock runs: the Outer
Compact's walls (`OuterNationsTests`) now asserts the two years its walls add to the clock and a fall within it; the siege taken up
by an ally (`PlaythroughFixTests`) gives the ally no manpower or credits, so that it starves, and accepts the world starved out in
that year.
## Fleet orders, fuel, readiness and hired fleets

Built 2026-12-05 from the players' wishes 8 and 13 (the brief's section B): a fleet's readiness with what moved it, fuel a war
can bear with a planner and a warning, a Move order with stops, and free companies to hire for one's own war. The battle itself
is not touched here. The tests are `tests/WishFleetBTests.cs`.

### Readiness and its causes

`ReadinessBook` (src/Core/Systems/ReadinessBook.cs) writes down every change to the readiness of a fleet of the player's house,
with its cause and its figure: under way, rest and drill at anchor, short supply, dry tanks, unpaid crews, battle, a refit, laid
up, brought into commission, merged, raised, the shipwright's work, an office's duties, a committee, the crisis. Each system
that moves readiness notes it where it moves it (`FleetSystem`'s year, `Supply`, `Refuel`, `Desert`; the refit, lay-up,
commission and merge commands; `CourtSystem`, `GreatCrisisSystem`, the duties and committees of the ladder, `NationSystem`).
The battle code is not touched: after the year's battles the book is settled (`ReadinessBook.Settle(w, Battle)`), and what a
fleet lost that nothing else wrote down is put to the battle. Anything else unexplained is put to "other causes" when the book
is next settled, so the causes always add up to the change. The book keeps eight years and at most sixteen entries a fleet.

The fleet card on Military shows it under the meters ("Readiness 44. It was 100 in year 9. Since then: dry tanks −45 (3
years), under way −15 (3 years), rest and drill at anchor +4 (1 year).") and in the readiness meter's tooltip. The staff's
estimate (`StaffEstimate`, src/Core/Presentation) says it again before an order:

- **Before a move:** on the map's order bar, in the Move drawer and in the question before a voyage of three years or more:
  the readiness now and its two largest causes, what it falls a year under way (five, less what the captain keeps back), the
  readiness when it comes there, and what the voyage burns of helium-3.
- **Before a war:** the question before declaring one lists each fleet's readiness with its causes, and what a year of the
  war burns and how long the tanks last at that rate.

### Fuel

The rule was a unit of helium-3 a year for every three hulls, wherever they lay. Measured with `praetoria fuel` (the player's
house at war for ten years, sending its fleets at the enemy and buying what its tanks lack; three starts, ten seeds), a unit cost
960 (as the screen shows money, docs/MONEY.md), fuel ate 64% of a warring house's income against 14% for its fleets' keep, and other houses with a navy ran dry in
50 of 2,297 house-years. A war could not be borne. Now:

- **A hull is a share of the bill:** half a share in port at a world of its house (two hulls a share, rounded up), one at rest
  within two lanes of a world of its house, two abroad or lying further off; under way, one and one more for each jump it makes in
  the year. The house burns a unit a year for every twelve shares (`fuelHullsPerUnit` in content/fleets/rules.json), rounded
  up, once it has two burning hulls or more. Office fleets are fuelled by the state, laid-up hulls burn nothing, and a free
  company fuels itself, even when the house's tanks are dry (`FleetSystem.FuelBillFor`, `Shares`, `FuelWeight`). A navy under
  two burning hulls is not held by dry tanks either, since it burns nothing: it sails and does not lose readiness for the tanks
  (`FleetSystem.Unfuelled`, `FuelLeastHulls`; playtest I9, a one-hull navy that "cannot sail" beside "under two hulls a navy
  burns nothing").
- **The Senate's ration** (round 1, J-19: "Helium cost more than the hulls. The war was paid for in helium"): a fleet of a house of
  the Reach sent on the Reach's own war beyond (one the Senate voted or the nation began, not a house's own) is fuelled from the
  state's bunkers, on an expedition against that nation or lying in or bound for a system beyond the Reach while the war stands
  (`FleetSystem.OnTheRation`). The planner says so on its line, and the voyage costs the tanks nothing.
- **The helium depot** (`helium_depot` in content/holdings/holdings_ext.json, 6 materials and 6 credits, 1 a year to keep): at
  peace, while helium-3 stands at no more than 120 in the hundred of its base price, each depot buys a unit a year on the Exchange
  at the year's price and keeps it apart from the tanks, up to six; in war, or when the tanks are short, the fleets burn the
  depots' first (`FleetSystem.LayIn`, `DepotStock`; counters `helium_laid_in`, `helium_drawn`). The planner shows what is laid in,
  and the war's line counts it. Other houses build depots too: in The Old Lion the Reach's houses had laid in 23 to 51 units by year 24 (seeds 1, 5 and 7),
  bought in the cheap years. With the lower burn in port, houses that sit at home are short of helium-3 less often, so the houses'
  trade in it among themselves comes later (`tests/TradeBetweenHousesTests.cs` reads eighteen years of seed 7 for it).
- **Helium-3's base price is 400** (it was 600; 4 and 6 in content/market/goods.json, which keeps the books' hundreds). The Exchange's demand for it comes from the houses'
  own bills, so it falls with them.
- **Measured after** (the same probe): a unit costs 610 at war against 960; fuel is 45% of a warring house's income
  against 64%, its fleets' keep 28% against 14%; other houses with a navy ran dry in 0 of 2,348 house-years against 50. The Old
  Lion at war settles at a fifth of its income for fuel (19 to 23% from year five). A house of two or three hulls still pays its
  one unit a year, which is most of a small income: every year the player ran dry in the probe, before and after, was The Fallen
  House's, whose treasury could not buy that one unit at any price.
- **Sixty years** (`praetoria balance`, The Old Lion, seeds 1 to 3): helium-3 at year 60 stood at 2.0 to 2.3 times its base of
  600 (1,200 to 1,370); it stands at 1.4 to 1.6 times its base of 400 (560 to 630). More houses keep a navy (houses great in
  Arms 4 to 8 against 1 to 3), and the houses' mean wealth at year 60 is lower: 87,000, 55,000 and 96,000 against 102,000,
  120,000 and 92,000 (with the free companies; without them 101,000, 77,000 and 88,000).
- **The warning:** the alert "Fuel runs short" comes when the tanks will be dry within two years at what the fleets burn and
  the house brings up (`Alerts.FuelRunsOut`). As the bill counts fleets under way, a house that sends its fleets out is warned
  sooner, before the tanks are dry and not after.
- **The planner** (`FuelPlan`, and the Fuel section on Military's Fleets tab): each fleet with its hulls, where it lies and its
  shares now, at rest and under way; the house's bill as the sum of them; how long the tanks last now and with every fleet
  under way; what a year at rest and a year at war cost if it is all bought. The staff's estimate before a move says what that
  voyage adds ("Under way its 6 hulls are 12 shares, not 6: the house burns 2 a year instead of 1 for 3 years, 3 more in all").

### Several jumps a year

Round 1 of the persona loop, J-01 and J-02 ("One jump a year is far too slow ... a war beyond the Reach is one battle a decade").
A fleet now sails by the month, lane by lane (`FleetSystem.Plan`, `FleetSystem.Pace.cs`; the months in content/fleets/rules.json):

- **The lanes.** A main lane between two systems of the core or the middle ring takes a month; a common lane (on the rim,
  beyond the Reach, or into a world held by an enemy) a month and a half; a hard lane (into a system where an enemy fleet lies, or
  a lawless region) four months. A fleet worn under 50 readiness or short of supply goes half as slow again. The pace is reckoned
  to the half month (round 2, I-07, below; it was four, six and twelve months, and four jumps took a year or two).
- **Seasons.** The year has four: spring, summer, autumn and winter. Each leg is reached in one ("there in the winter of year
  9"), and a fleet arrives in the season the route says. Readiness is worn by the jump, not the year, and a fleet with a supply
  ship is worn half as fast. Fuel is by the jump too (above).
- **The Move drawer and the order bar** show every system on the route with its holder, its danger and its season; the list marks
  the capital and gives each system's jumps and when the fleet would come there (J-08). Calling a fleet back says where it turns and
  when it is home (`RecallFleetCommand.Says`).
- **Hold and intercept** (J-03). A fleet ordered to hold, or lying over a world of its house, stops an enemy fleet that passes
  through its system: the passer must fight there (counter `fleets_intercepted`). "Intercept" sends a fleet to the system on a
  known enemy's route that it reaches first, and holds there.
- **Supply from a claim** (J-06): a claim or station of the house supplies its own system, as the fleet card says.
- **Readiness by its cause** (J-07): a battle is booked with its name ("battle of Midway"), as are the march, supply, the
  anchorage, a refit and dry tanks.
- **A refit away from home** (J-12): a fleet with a supply ship (`FitTenderCommand`, 10 materials, 4 credits and 2 manpower,
  once) is refitted where it lies, to 80 readiness at 3 materials a hull; in port a refit brings it to 100. The fleet card has a
  "Supply ship" plate, and "Refit at sea" where it applies.
- **The threat in the header** (J-18): the Military header names the largest hostile force within three jumps of your worlds, as
  your captains report it: "A Vashti host of 12, two jumps from Greywater, bound for Greywater Post" (`Threat.Largest`; a nation's
  people are named by `adjective` in content/nations/nations.json).
- **The Military map mode** (J-04): beside Diplomacy, Deposits and Unrest, a fourth overlay colours sieges by their clock, hostile
  fleets by their hulls as reported, the fronts, your supply and how far the helium-3 in your tanks and depots carries the navy at
  war (`MapModes.Military`); each system's note says which, and your fleets' routes are drawn as ever.
- **The Old Lion** (J-09) starts in command of his own fleet; when an admiral dies, the fleet's captain takes the command, and
  with no captain to take it the house is told at once, with the way to name an admiral.

Tested in `tests/R1FleetsJTests.cs`.

### Orders and waypoints

- **Move on the fleet card:** a Move plate opens a drawer: a destination from a list (the nearest first, with its jumps and its
  holder), "Stop there and go on" to make it a stop and choose where it sails on to, "Pick on the map", the route as chips (a
  stop can be struck out), the refusal or the staff's estimate, and Send.
- **Stops:** `MoveFleetCommand` takes the stops after its destination (`Fleet.Waypoints`). Coming to a stop, the fleet sails on
  for the next (`FleetSystem.SailOn`) and the chronicle says so; the rest of the route is struck out, with the reason, when it
  finds the enemy at the stop (it holds to fight), when there is no way on, when the tanks are dry, or when its crews will not
  sail. A recall strikes out the route. An order whose later leg has no lane is refused before it is given.
- **On the map:** the order bar of the picked fleet says the way, the odds, the supply and the staff's estimate, with "Send it",
  "Stop there and go on" and "Clear the route". The route is drawn lane by lane through the stops, and a fleet of the player's
  under way draws the stops it sails on to after its voyage, fainter. A right-click on a world sends the picked fleet along the
  planned stops. Inside a system's close map a right-click anywhere sends it to that system.
- **Before a fleet is picked:** the legend says "Pick a fleet of yours (F, or click its chevron), then right-click a world to
  send it there" (inside a system: "right-click anywhere in this system to send it here"), once the player has a fleet.

### Free companies

Four companies wait at their harbours (content/fleets/companies.json, read by `FreeCompanyCatalog` and checked by both
validators). Each has hulls, a named captain with tactics, gunnery and leadership, a yearly price for its full strength, a
temper and a harbour. They are not mercenary service (`MercenarySystem`, a house hiring out its own fleet): a company belongs to
no house.

| Company | Captain | Hulls | A year | Temper | Harbour |
|---|---|---|---|---|---|
| The Iron Lanterns | Hesper Tolland (tactics 5, gunnery 3, leadership 3) | 3 frigates, 1 cruiser | 900 | steady | Last Harbour |
| The Grey Wake | Otto Marrin (4, 4, 2) | 5 frigates | 900 | greedy | Saltmere |
| Callow's Free Lances | Idris Callow (3, 2, 4) | 4 corvettes, 2 frigates | 800 | fickle | Drake Crossing |
| The Salt Widows | Bryn Ashe (6, 2, 3) | 2 cruisers, 1 frigate | 1,000 | steady | Drydock Nine |

- **Named where it is wanted** (2026-12-16, the playthrough: a new man at war with no hulls, and nothing on the card said what
  could be done): the report of a war declared on a house with no hulls of its own names the company it could hire now and pay for,
  the most hulls first, with its hulls and its first year's pay, or says that those that would serve cost more than the treasury
  holds, or that a law forbids them (`FreeCompanySystem.ForWar`, `ReportFacts`).
- **Hired while at war** (`HireFreeCompanyCommand`): the first year is paid at once, then each year at the start of the year. It
  becomes a fleet of the house (`Fleet.Company`) at its harbour, ready 90, and takes the house's orders like any fleet; its
  captain stands as its admiral in battle (`FreeCompanySystem.CaptainFactor`, the admiral's reckoning). It keeps and fuels
  itself, is never the house's to rename, refit, lay up, merge, detach or give an admiral, and does not sail beyond the Reach.
  Its pay is a line of the year's known outgoings, so the forecast agrees with what is paid, and a cost of the war it was hired
  for: the war's page, its victory card and the chronicle count it in the war's credits, and say how much of them was wages
  (`WarLedger.Wages`, round 3).
- **Its losses are its own:** each hull lost adds 100 a year to its price (`ScarCredits`), and its price is for the hulls it has, up
  to its full strength: a prize given to it is its own and costs nothing more (round 3). Its pay is set when it is hired and stays so
  while it serves; the terms say so, with what a hull is worth of it (`FreeCompanySystem.PerHull`).
  Waiting at its harbour it rebuilds a hull a year, and a scar fades every four years.
- **It leaves** at the peace of the war it was hired for, at the turn, with a line, and its pay stops (round 1, J-11: another war
  of the house does not keep it). The war it is hired for is the house's own wars with other houses; only a house in none is hiring
  it for a war beyond the Reach (round 3, `HiredAgainst`: a war with the Vashti that every house was in kept two companies a year
  past the peace they were hired for); when the house is no more, when a law forbids hired companies, or the year its pay is not
  found; unpaid, it never serves that house again. Destroyed, its captain goes home to build again.
- **Hired at peace to guard** (J-13, `HireFreeCompanyToGuardCommand`): for a term of one to five years, at half as much again as
  in a war, to hold a system of the house or one within two lanes of it; it sails there and holds it (an enemy or a raider that
  comes into it must fight), and leaves when the term ends.
- **Its captain** (J-10) is named on its card and fights as its admiral; the list says how far each company lies from your
  nearest world, in lanes and the season it would come there (J-14, `FreeCompanySystem.Reach`).
- **It changes sides if outbid:** a greedy company goes to a house that bids a quarter more than its pay, a fickle one for a
  tenth more; a steady one never does. The house it leaves is told. Hired away from a battle joined before its first round, it
  leaves the enemy's line for its new employer's (see "Reinforcements"); once a round is fought it cannot be hired away until the
  battle is over, and the refusal says why.
- **Other houses hire by a simple rule** (`HireForOthers`): a house of the Reach at war whose navy is under three quarters of
  its strongest enemy's, with no company yet and five years of the price in its treasury, hires the cheapest free company; with
  none free, it outbids its enemy for one that will change sides. One company a house. It lets its company go (and may hire it
  again) before a year's pay would leave it less than two years of it. RNG-free. At first the rule was "weaker than its enemy,
  three years in hand, and pay to the last credit": over sixty years (`praetoria balance`, seeds 1 to 3) the houses' mean
  wealth then fell to 47,000, 61,000 and 94,000, against 101,000, 77,000 and 88,000 with no companies at all.
- **On Military** (the Free companies section of the Fleets tab): each company with its temper, hulls, where it lies and how
  far, its captain, its price and why, its terms, who has it, and "Hire it", "Outbid ..." or "Let it go"; at peace, a system, a
  term and "Hire to guard". Hiring asks first, with the whole price and terms. The trade venture once called "Free Company" is
  now the Convoy Guard (J-16), so the two are not confused.

### What is not built

- A company's captain is not a character of the court: it has no portrait, no life and no house.
- A company does not change sides between the rounds of a battle, and it has no loyalty of its own beyond its pay.
- The staff's estimate before a war does not reckon the enemy's fuel.

## A battle in three rounds

Built 2026-12 for the players' wishes 2 and 3 ("war as a minigame"). The war gamer's complaints were that a battle was one roll of
the whole (six hulls against two could lose four to none) and that the order of battle was set blind, a year ahead, against a
stance nobody could see. Now every battle on the map is fought in rounds of tactics, on the same arithmetic whether the player
plays it by hand or the admirals fight it. The engine is `FleetSystem.Rounds.cs` (`Engage`, `Fight`, `Leanings`, `ReadOf`,
`PlayRound`, `LeaveToAdmiral`, `FightJoined`, `Conclude`); the state is `JoinedBattle` (`World.Joined`); the commands are
`PlayTacticCommand` and `LeaveToAdmiralCommand` (`BattleCommands.cs`); the window is `BattleWindow.razor`. The battles beyond the
Reach (expeditions) keep their own arithmetic and the stance table above.

### The rounds
A battle is three rounds, unless a side withdraws or has no hull left first. Each round both sides play a tactic from a hand of six
cards:

| card | strikes | takes | when |
|---|---|---|---|
| Press | 0.17 | ×1.2 | any round |
| Line | 0.13 | ×1.0 | once a battle |
| Skirmish | 0.10 | ×0.7 | once a battle |
| Boarding | 0.17 | ×1.2 | once, if the house has the manpower (2); prize crews take one hull in four the enemy loses that round, by chance for the fraction |
| Torpedoes | 0.25 | ×1.0 | once, if a fleet there is loaded with torpedoes and the house has an isotope; one isotope is spent |
| Withdraw | 0.05 | ×0.5 | any round: break off after it |

"Strikes" is the share of the side's power in the blow, "takes" how much of the other side's blow lands on it. The triangle decides
the edge: **the line beats the press, the press beats skirmish, skirmish beats the line**; boarding counts as the press, and
**skirmish beats torpedoes** (the skirmishers scatter before the spread, as the card says). Withdraw has no edge either way.

Each side's blow is

    power left × the card's strike × (1 ± 0.3 for the edge) × (1 + 0.03 a point of tactics its commander has over the other's) × dice 0.8 to 1.2

(Since round 2 the edge is 0.5 and the dice run 0.5 to 1.5, and a side's power is called its strength: "The battle, round 2".)

and the hulls it sinks are counted through the other side's hulls in the order their wrecks are counted (`ApplyLosses`), each
weighing what it adds to its side's power (its class, readiness, commander, captain, veterancy, the ground, the flag, a campaign):
whole hulls while the blow covers their weight, and **what is left over is carried as damage on the next hull**, for the next blow
to finish (round 1, D-02: the war gamer's "ten times the blow and an even trade" came of rolling for that fraction). The damage
counts against the side's weight until the hull goes. There are no dice in the sinking: a side that lands several times the blows
sinks several times the hulls, and three rounds of small one-sided blows add up to a hull. Since each side strikes with a share of
what it has left, the losses follow the odds: the stronger side sinks more and loses less, and the gap grows every round. The strikes
were raised a fifth with the change (press 0.14 to 0.17 and so on), so a battle still sinks about what it did.
In a battle on the map the order of battle (the stance) and the torpedoes no longer multiply a fleet's power: they are cards now.

**Withdraw** takes a parting blow in its round (it strikes little and takes half), loses the battle and keeps the hulls left, which
fall back to a port of the house as a beaten fleet always has, or scatter where there is none. **The result** after round 3 is the
side with more power left; the holder keeps the field on a tie. The rest of the aftermath is as it was: veterancy, the crews'
loyalty, who learns, prisoners, the beaten side falling back, the standard, glory, the war's ledger and score, friction.

**A commander may fall** in any round in which their side lost hulls: the chance is 0.6 × the share of the side's hulls lost that
round, twice at the front, never from the flag, at most one in two; of those who fall, 3 in 10 are killed and the rest wounded. The
fleet's captain takes the command (or its admiral, where the captain had it), and the side fights the rest of the battle at what the
new commander is worth against the fallen, never below ×0.75. Measured over 600 battles each: outnumbered three to one, a commander
in the line falls 100 times, at the front 108; at even odds, 1 (with the sinking by the blow, an even fight loses few hulls a round).
`AdmiralDeathChance` now serves only the expeditions beyond the Reach. With no hull left there is no one to fight on: "X is killed as
the last of the line is lost" (round 1, D-08). A side with no admiral, or whose admiral fell and none took over, is read as "Their
captains favour the press".

### The admirals' choice and the read
An admiral left to fight picks by weights over what is left in the hand (`Leanings`): 1 each, +2 for the fleet's order of battle
(its stance), +1 to the press for a bold commander (Ambitious, Arrogant, Cruel, Proud, Ruthless, Vengeful), +1 to the line for a
careful one (Paranoid, Strategist), +2 to torpedoes in the first round, +1 to the press when more than half again as strong, +1 to
skirmish when under 0.8 of the other's power, +1 to the card that beats what the other side played in the last round, and a skilled
admiral (tactics 4 or more, or a Tactician) +2 to the card that beats what the other side most likely plays. A beaten side
withdraws from the second round with weight 3 when its power has fallen under a quarter of the other's (bold), a half (careful) or
0.35.

Before each round the window gives **the read** of the other admiral: "Their admiral favours the press (about 6 in 10)". It names
their true pick with the chance the house's eyes allow, and otherwise a pick drawn from their leanings; the figure in ten is honest
either way (of the reads that say about 6 in 10, 61% came true; 3 in 10, 29%; 9 in 10, 89%: `TheRead_IsHonest`). How often it is
true (`Reliability`): 0.10, plus 0.30 × the house's intelligence on their fleets there (100 in its own space, 65 beyond), plus 0.06 a
point of tactics its commander has over theirs (less where they have more), plus 0.25 where their order of battle was counted at a
parley; between 0.05 and 0.9. The "i" beside the read gives these reasons in words.

What a read is worth, measured at eight hulls against eight with the player attacking (`TheRead_IsWorthHaving`): left to the
admiral the attacker wins 50 in 100 (a tie in what is left goes to the holder, and with damage carried a tie is rare); a player who
plays the card that beats the read wins 72 when the read is true one time in five, 83 at one in two, 97 at nine in ten, and 100 when
it is always true. With the dice gone from the sinking, the cards decide an even fight: the read is worth much more than it was.

**Why the edge is 0.3.** Smaller, and the read is not worth the reading: at an edge of 0.15 a perfect read took an even fight to
about 61 in 100. Larger, and the cards outweigh the hulls: at 0.5 it took it to 83, and a weaker fleet played well beat a stronger
one too often for the losses to follow the odds. At 0.3 the read is worth twenty to forty points in an even fight and nothing that
turns a battle at two to one.

### Measured
Plain hulls of one weight, the orders of battle drawn, a side boarding three times in ten and loaded with torpedoes two in ten,
fought out by the admirals, 4000 battles a row (`TheMeasuredTable`; the holder is the stronger side in half of them). These are round
1's figures; round 2 widened the dice and the edge, and its table is under "Close battles":

| hulls | odds | the weaker side wins | the stronger loses | the weaker loses | the weaker withdrew |
|---|---|---|---|---|---|
| 6 v 6 | 1:1 | 50.2% | 30% | 30% | 0% |
| 6 v 5 | 1.2:1 | 23.2% | 22% | 38% | 0% |
| 6 v 4 | 1.5:1 | 6.4% | 16% | 48% | 3% |
| 8 v 4 | 2:1 | 0.2% | 9% | 62% | 44% |
| 6 v 3 | 2:1 | 0.2% | 5% | 59% | 44% |
| 12 v 6 | 2:1 | 0.1% | 11% | 67% | 44% |
| 6 v 2 | 3:1 | 0.0% | 0% | 67% | 62% |
| 9 v 3 | 3:1 | 0.0% | 1% | 74% | 61% |
| 12 v 4 | 3:1 | 0.0% | 3% | 76% | 61% |

The losses are the share of each side's hulls. **Who holds the field**: the side that did not withdraw; the side with hulls left
where the other has none; else, where both lines stand after the third round, the side that had the better of the exchange: the one
that took the less harm in weight (hulls lost, the damage carried on the next, a fallen commander), the holder on a tie. The line
that bleeds the more gives way, whichever was the larger. With the sinking by the blow (round 1, D-02) and the field given to the
side with more power left, six hulls against five held the field ninety-nine times in a hundred; the owner's war is "math + skills
+ rng", so since round 1 the field goes by the exchange: at six to five the weaker side holds it about one time in four, at six to
four one in sixteen, at two to one next to never, at three to one never, and the stronger still loses about a hull in five at six to
five, one in ten at two to one, next to none at three to one. The battle's record says the exchange in figures where both lines
stood ("The exchange was House Aurelian's, and House Harrow gives way: House Harrow took 3.2 in weight, House Aurelian 2.4"). What the weaker side has left is the
cards: a player who reads the other admiral right can still turn a fight of six to five. **The war gamer's check**: six hulls against
two, 2000 battles in the line, the six win every one and lose no hull (the worst, none), the two lose 1.22 (`TheWarGamersComplaint`). The blind order of battle is gone: the stance is only what an admiral leans to, the player sees a read
before each round and both cards turned over after it.

**The staff's chance** (`ChanceOf`, used by the Military window's brief, the staff's odds of a voyage and the battle's record) is the
rounds' own reckoning, not the ratio of power: battles of eight hulls a side fought out at each ratio from 1 to 4, 600 a ratio, once,
by a fixed seed, kept rising, and read the same from either side (one side's chance is a hundred less the other's). It follows the
table: 50 at even, 68 at 1.1 to 1, 79 at 1.2, 89 at 1.4, 95 at 1.5, 99 from 2 (round 1; since round 2: 58 at 1.1, 69 at 1.2, 75 at 1.4,
80 at 1.5, 92 at 2, 99 at 3). Since round 1 (D-04) each side's weight is taken by
what its admiral's tactics over the other's add to every blow (3% a point), so "15.9 against 12.2, my tactics 1 against their 7" is
15.9 against 14.4, 69 in 100. A battle won against these odds says so in its record ("The weaker side won: at these odds that happens N
times in 100").

### The player's battles: joined, then fought
With "Your battles: fight them yourself" in the Options (the default), a battle of the player's house is not fought as the year
turns: it is **joined** (`World.Joined`) and waits in the year as a question, "Battle at X", with an alert "Battle at X: your
fleet and House Y's are joined", and a strip on the Military window. Its fleets cannot be ordered away, detached, laid up, paid
off, merged, hired out or sent on an expedition while it waits, and no siege moves in that system.

The **battle window** shows both commanders' faces with their tactics, each side's hulls as a bar, the read with its reasons, the
hand as cards (a card played once is marked "played", one that cannot be played says why), and after each round both cards turned
over with the edge, the dice, both blows and the hulls each side lost, any prizes and a commander who fell. At the end it gives the
result and the rounds as a list. **"Leave it to the admiral"** fights the rest at once by the admirals' choice. A battle left
unfought is fought by the admiral at the year's end, before the year's other business (`TurnController.EndTurn`). With "leave them
to your admirals" the player's battles are fought as the year turns, like everyone else's.

**A round is final.** Undo does not take back a round played, nor what was done before it in the year; the window says so. The
chance of a battle is drawn by hash: its seed is drawn as it is joined, and each round's draws (both picks, the read, the dice, the
fractions, the falls, the prizes) come from that seed and the round's number, so a reloaded game plays the same rounds, and a read
that comes true names the very pick the round will use.

**Dating.** A battle fought as the year turns is written under the year that ended, as before. A battle joined as the year turns
is fought in the new year and written under that year; its reports (the flags `battle_won`, `battle_lost`, `fought_at_the_front`,
`hulls_captured`, `became_achilles` and the officers' marks) are held through the next turn of the year
(`battle_marks_held`), so they come as the next year opens, as a battle's always did.

### The reserve, the target and the ground
Built 2026-12-24 (the war buyer: "I won nearly all by numbers. The card guess hardly mattered at 7 against 1"). Three orders on top of the
cards, in `LineOut` (`FleetSystem.LineOut.cs`). A battle where nobody gives one, on open ground, is fought as it always was.

| order | what it does | when |
|---|---|---|
| Keep a third back | the line strikes ×0.62 and takes ×0.84 until the reserve goes in; that round it strikes ×1.35, and after it as a whole line | drawn up before the first shot, from three hulls; sent in with any later card |
| Fire on their flagship | ×0.8; their commander falls with a chance of 0.16 + 2.5 × the usual, hull lost or not | any round, unless nobody commands them, their commander has fallen, or fights from the flag |
| Fire on their gun decks | ×0.75; next round they strike ×0.72 | any round |

**The ground** is where the battle's opening words put it (`BattleProse.FieldKey`): close in to a gas giant the press strikes ×1.25 and
torpedoes ×0.7; in a belt skirmish strikes ×1.35 and the line ×0.8; elsewhere it changes nothing. It is the same for both sides, and an
admiral leans one point to the card it favours, so it moves the guessing and not the odds.

An admiral with four or more in tactics, leading three hulls or more against a line fought by hand, keeps a third back half the time (by hash);
the window says so before the first shot. Left to the admirals a reserve goes in at the second round. Measured in `LineOutTests`: a reserve
left to the admiral moves an even fight by a few points at most; it is worth what its timing is worth.

### The wings
Built 2026-12-24 (the owner: "Let's flesh out the command in the sky"; the war buyer: "bigger battles in wings"). A battle fought by hand in
which both lines joined with three hulls or more is fought in three wings, each facing the one opposite (`FleetSystem.Lanes.cs`; `Lanes`).
Every hull has a wing and a place in its row that it keeps (`BattleSide.LaneOf`, `Places`). With each card, a wing may be given one order:

| order | beats | is beaten by | goes further with |
|---|---|---|---|
| Come on | cut across (caught as it turns) | draw back | the press, boarders |
| Draw back | come on (it runs into the fire of the line) | cut across | the line |
| Cut across | draw back (cut off as it goes) | come on | skirmish, torpedoes |

A wing with no order **keeps its station**: an order against it changes the fire of both sides alike. Winning a wing's fight is +0.28 on that
wing's share of the side's fire (+0.10 more with the card that suits it) and −0.18 on the loser's. The fire falls on a beaten wing first, so
its hulls are the next to be lost.

- **Shaken.** A wing that is beaten takes no order in the next round, and one that comes on or cuts across against it wins for certain. After
  that round it is steady. A wing with no ship left stands open in the same way.
- **The flagship** is in one wing (the centre, until it is sent elsewhere; none for a commander who leads from the flag). What its wing wins or
  loses counts ×1.4, a shaken wing it goes to is steady at once, and if its wing is beaten its commander is ×1.6 likelier to fall.
- **Signals.** An admiral with five or more in tactics can order all three wings in a round, a lesser one two, captains with nobody over them one.
- **The signs.** Over each wing the window says what the ships opposite seem to be about and how likely, in ten, and they stand so in the
  field. A sign is true as often as it says (0.15 + 0.5 × the read's reliability, between 0.2 and 0.7; else drawn from the admiral's leanings).
- **The other admiral** orders by temper, numbers and the card they favour; with four in tactics they answer what a wing did last round, and
  take their flagship to a wing that is shaken. Only against a line fought by hand: left to the admirals, nobody orders a wing.
- **What turned it.** The round's account has a line for each wing that had an order, and the result says which round won or lost the battle and why.

A round in which nobody orders a wing is fought to the last figure as before. The staff's chance does not count the wings. Measured in
`WingsTests` (six against six, alike in skill): no wing ordered by the player 50 in 100; one order given always, 43 to 55; signs right 55 times
in 100 and answered, about 64; right 80 times, about 72. Five against six with good signs is about even.

**They read you as well** (built 2026-12-26: a player who answered every sign and every read won 87 even battles in 100, and 76 at odds of 29).
In a battle fought by hand the other admiral sees the card the player means to play 5 times in 100 for each point of tactics they have, 36 at
most, and answers it if they hold the answer (`SeesYou`); the read of their own card is given as the less sure by as much, so it stays honest.
And an admiral whose card has been caught by the right answer keeps to a fifth of their habits for the rest of the battle (`CaughtKeeps`).
Measured in `ConquestTests.FollowingTheSigns_Helps_AndDecidesNothing`: answering everything wins about 45 in 100 at odds of 29, 70 at 50, and 80 at 71.

### What became of the commander

The result of a battle ends with a line on the other side's commander: got away, wounded, taken or killed, and what is known of them besides
(`CommandLives.After`, content/fleets/command_lives.json).

### Allies in the line
Built 2026-12-24 (the war buyer: "with allied houses' ships in the line"). A house that is in a war for another's sake, by a pact or for its
gold (`War.ForAlly`), stands in the other's line where their ships lie together, as every house of the Reach already did against a power from
outside (`FleetSystem.StandsWith`, `Beside`). Its guns are the side's `Support`, counted in the odds of a voyage, the staff's chance and every
blow; its hulls are kept on the side (`BattleSide.Wings`) and drawn behind the line in their own colour, and they fire with it
(`BattleWindow.Wings`, `FieldLayout`). It is one battle: the player's house leads its own, and the losses are the leader's. Two houses that only
happen to have the same enemy do not stand together.

**An ally comes.** A house of the Reach in a war for a friend's sake sails its best rested fleet to where the friend's ships meet the foe's, else
to the world of the foe's that the friend lies at, else to the friend's seat if the foe is there (`NpcAi.JoinsAt`), unless it judges the day
lost. The player is told when it sails, whichever side it is for.

### A war draws others in
Built 2026-12-24 (`WarSides`). In six games of 25 years, one war in 68 had a third house in it. Now a war between two houses of the Reach that has
stood a year may draw in a house at peace that thinks ill of one side (−5 or worse) and 20 better of the other, with at least a third of the foe's
hulls and no truce, pact or marriage with it. It joins only a side that is not much the stronger (125 hulls to 100 at the most), so that the strong find the
rest of the Reach in their road and the days are fought nearer to even. One house a year to a war, two on a side. Its head writes to the
player to say why, on whichever side it is. It lays down its arms when the house it fought for has peace (`War.Side`). Not while the tutorial runs.

### The lives of ships
Built 2026-12-24 (the war buyer: "nothing had told me who she was"). A ship keeps her name for life and every battle's record has the names of
both lines, so `ShipLives` reads where she has fought back from the records; nothing new is kept. Each ship also has one line that her crew would
tell you of her ("Her bell came off a river ferry, and nobody aboard will say how"), from `content/fleets/ship_lives.json`, by her name and house.
Both are on the hover of a ship on the field, and in the Military window under her fleet. Before the first shot the window names the ship of
yours that has fought the most. When ships are lost it says goodbye to one of them: the one with the most battles behind her.

### The lives of commanders
Built 2026-12-24 (the price trend: "ships and captains with histories and honours"). Every battle's record says who led each line, so `CommandLives`
reads back where somebody has led, whether they held the field and whom they met there. Nothing in it moves the fight.
- **The word across.** Before the first shot the other commander sends a line over, from `word.*` in `content/fleets/command_lives.json`. The case
  is the first that fits: raiders; a hired captain; the two have met before (they lost to you, or beat you, and they name the place); a blood feud;
  a marriage between the houses; they are two to your three or fewer; three to your two or more; bold or careful by nature; anyone else. Under it
  the window says how the two stand if they have met.
- **The by-name.** Once in a life the crews come to call a commander something, for the first of these: a field held with two hulls to every three
  of theirs or fewer; a second win at one place; a win after two defeats; two wins that each cost half the line; three wins and no defeat; three
  defeats and no win. It is kept as a mark (`byname:`), since only the last sixty battles are, is written in the chronicle when the player's house
  was in the battle, and is said under the battle's result.
- **The record.** Both are on the hover of a commander's name in the battle window, and under the admiral in the Military window.

### The capital taken
Built 2026-12-24 (the war buyer: "In D the fall of the capital was a small news box and the General page still said the Republic was sound").
`CapitalFall`: when a house of the Reach takes the Republic's capital by its fleet, every other house takes a side that day. The heads who think
of the taker at 25 or better stand with them (+4); the rest are set against them (−14). The General page counts it among the Republic's troubles
for four years. If the taker is the player, the next year opens with `the_keys_of_the_house`, always: the keys given back (the houses against
are eased by 12), held until the peace, or kept, and then the two strongest of the houses against go to war at the year's end. Taken again within
four years, nobody chooses twice.

### Every other battle
Battles between other houses, and the player's when left to the admirals, are fought at once as the year turns, on the same rounds,
with the admirals' choice on both sides. The chronicle gives the rounds in a line ("The rounds at X: ..."), the battle's record keeps
them (`BattleRecord.Rounds`, with `Withdrew` and `Chance`), and the Military window's "Your battles" lists them under each battle.
A battle costs a few rounds of arithmetic, no more than the one roll did.

### Tests
`tests/WishBattleATests.cs`: the measured table and the 6 against 2 check; the triangle and skirmish against torpedoes; the hand's
rules (once a battle, the manpower, the load and the isotope); withdraw; a commander's fall; the read honest, truer with intelligence
and a better admiral, and worth having; a joined battle as a question and an alert, its fleets held and no siege; a round final
across a reload; a battle unfought fought at the year's end with its reports held; other battles in rounds with their log; and the
staff's odds read the same from either side. Moved to another seed or a wider window, each with a comment saying why:
`MilitaryDepthTests.ABattle_ConsumesIsotopes...` (a seed where torpedoes and boarding are played), `WarEventsTests.ABattleTheHouseLoses...`
(0.31: at 0.3 the beaten admiral is killed in a round), `NavyTests.When_the_admiral_falls...` (12 hulls and seed 17: against 400 the
fleet went down with its admiral), `NavyTests.A_wars_year_is_written_down...` (forty against six now sink all six),
`PersonaWarCTests.C3` (12 against 6, seed 3: forty left none to scatter) and `PersonaWarCTests.C11` (18 hulls: at ten against ten
the chance was at its floor already).

`tools/browser/battle.js` plays one in the browser: the Options row, a war declared and a fleet sent until a battle is joined, the
alert, the question and the Military strip, the window's faces, bars, read and cards, two rounds against the read, a second battle left
to the admiral, the result, and the rounds in the chronicle and on the Wars tab. Its first runs found the alert of a battle still to
come standing beside the joined one (it is left out where a battle is joined) and "You lost 0 hulls" (now "no hull").

## Battles, wars and peace: round 1

Built 2026-12 for round 1 of the persona loop (brief D). The war gamer's summary was "too many military numbers disagree from one
screen to the next"; the reader of science fiction's, that the battle was "a table". The war gamer's first wish was to see it.

### The battle as a scene
Above the cards the battle window draws **the field**: the two lines facing each other, theirs above and yours below, one mark a hull
in the order the wrecks are counted (the first to go at the front), sized by its class (a corvette or frigate small, a cruiser
larger, a ship of the line, carrier or battleship larger still), in each house's colour. When a round is fought, fire crosses
between the lines (a shot for each hull firing, more for a heavier blow), each hull lost bursts and stays struck out, a hull hit and
still in the line flashes, and at the end what scattered draws off. It takes about five seconds; a click on the field
skips it, and with reduced motion asked for it is still. The marks are SVG and CSS (`BattleWindow.razor`, `css/win/military.css`).
Round 2 drew the hulls as ships and kept the rows' height: "The battle to look at"; the fight itself is "A round fought out".

Every hull has **a name** (since round 2 kept for life: "Names kept for life") (`content/fleets/battle_words.json`, `hullNames` by class): the k-th hull of a class in a fleet takes the
k-th name of its class's list, shuffled for the fleet by a hash, and past the list's end the names come round with a number
("Ardent II"). The same every time it is asked (`FleetSystem.HullName`), so a hull lost frees its name for the next laid down. The
record keeps each side's line, names and classes in the order they were lost (`BattleRecord.AttackerNames`, `AttackerClasses` and the
defender's), and the result names them: "Lost from your line: the Ardent and the Vigil." Before the first round the window names the
field ("Off Drydock Nine, under the storm of the gas giant": `fields`, by the kind of system), and each round has a line of prose from
a pool keyed to the two cards, the edge and who lost (`rounds`; `BattleProse`). A new squadron is named without the house, which
every screen says beside it: an epithet and "Squadron" ("Halberd Squadron"), each house starting at its own place in a list of
twenty by a hash of its id, and "Halberd Squadron II" once the list is spent (`FleetNames.Squadron`; it was "House Severin 3rd
Squadron", shown as "House Severin 3rd Squadron of House Severin").

### One count of hulls lost
A side's losses are one figure with its parts (`BattleRecord.LostBy`, `LostSays`): the hulls sunk in the rounds and, for the beaten
side, what was left of its line and scattered for want of a port: "5 hulls (3 sunk, 2 scattered)". The window's result, the record
under Military, Battles, the chronicle ("Hulls lost: House Thalen 5 hulls (3 sunk, 2 scattered)"), the war's account by year
(`WarLedger`), the battle's report, the year's battle moment and the year in brief all say it, and the beaten side's bar in the
window falls to what is left ("0 of 5"). Each round says how the blows became losses ("Your blow 7.2, and their Line card takes all
of it: 7.2 struck home; 2 hulls sunk, 0.4 carried on the next"), with the rule on hover (`BattleProse.Blow`, `BattleProse.Rule`).

### The staff's chance, with its working
Before the first card the window says "The staff gives you N in 100 of holding the field", from the weights the rounds strike with and
the admirals' tactics (`FleetSystem.ChanceWith`). On hover it gives the working (`ChanceWorking`): each fleet with its classes and
their attack or defence by class, and what multiplies it (readiness, the commander with what makes up their weight, "× 1.49 for
Kessa Vane commanding (tactics 8 at 5% a point, gunnery 3 at 3%)" by `FleetSystem.CommandSays`, the captain's gunnery, veterancy, the
fleet's state; the playtest of 2026-12, C12: the commanders' "×1.28" and "×1.66" were never explained); what the house lends every fleet there (its ground and works, a commander at the flag, its campaign, a nation's temper); the
admirals' tactics and what they add to each blow; the two weights and the figure from the staff's table; and what is not counted (the
cards and the read). The record keeps the same working and figure (`BattleRecord.ChanceWhy`, `Chance`), and Military, Battles shows it
on hover.

**The forecast is the battle's own.** The Military window's battle "about to be joined" takes its figure from the same reckoning as
the battle (`ForecastChance`). A fleet standing in a system with a fleet of a house it is at war with holds there to fight at the
year's end (`FleetSystem.HoldsToFight`): another house no longer sails it away in the year (`NpcAi.Sail`), so a battle forecast at the
year's end is fought at it. The lawless are not held.

### A withdrawal, prizes, commanders and the rounds
**A side that drew off with nothing lost** has its own result (`BattleRecord.DrewOff`, `ResultFor` = "withdrew"): "Withdrawn at
Greywater: you drew off in round 1, and nothing was lost." It is not counted a defeat: no `battle_lost` (the flag is
`battle_withdrawn`), no friction, no setback to its commanders, no glory to the other side, one point of the war's score (`WarLedger.DrawnOff`) rather than
what a battle won scores, no moment card (quiet by default), and the year in brief's line is plain news. If what it kept then scatters for want of a port,
it is a defeat after all.

**Prizes and plunder** are kept on the record (`AttackerPrizes`, `DefenderPrizes`, `Plunder`) and said with the result, in the year in
brief and in the battle's report ("Prize crews took 2 hulls of theirs. Plunder from the wreck: 400 credits."), and the battles' books
are the fleets' part of the turn, not "the turn besides" (`TurnStages`).

**The chronicle tells the rounds from the player's side** in a battle of the player's: "1: your skirmish against their line, hulls
lost: yours 0, theirs 1. You withdrew." Other houses' battles name both.

### The war declared, the Houses table and the refusals
A war keeps each house's hulls as it was declared (`War.DeclaredHullsA`, `DeclaredHullsB`); the declaration says "as it declares", and
every later screen says the count it gives and labels the count now (`FleetSystem.DeclaredSays`): "6 hulls to your 0 when it was
declared; 9 to your 3 now, with what has been built, hired or called out since". The report "War Is Declared on You" gives that count,
why, a truce it broke and the terms; read after the war has ended, it says how it ended and the truce that follows.

The Houses table and the Command Deck count a house's hulls the same way (`StrengthOf`), and the table's figure says what the count
holds on hover (`FleetSystem.HullsSays`): "16 hulls in commission: 10 of the house's own, 4 held by office, 2 hired or levied. 3 more
are laid up and not counted." The table's worlds and the peace's "holds no world" read the same count (`HousePeace.WhyNoWorld`).

The Declare war plate gives the command's own reason (`DeclareWarCommand.Refusal`): it is your own house; it is not a house of the
Reach (war with a nation is the Senate's to vote, or your own on Military, Beyond); you are at war with it already; a treaty stands;
the campaign's goal; or "it costs 2 influence, and you have 1 left this year". "Word from beyond" lists only the news of nations.

### Truces, and wars with nothing left in them
Every peace between houses binds both to **a truce** of five years (`War.TruceUntil`, `FleetSystem.Truce`), shown on the house's page
("Truce until year 21, by the peace of year 16"), with what breaking it would cost before a declaration. A house that breaks it pays
10 legitimacy and 20 in the regard of every other house's head; the war carries the truce it broke and why (`BrokeTruce`,
`BrokeTruceWhy`), and says it aloud: "It breaks the peace made in year 16. That peace bound both houses to a truce until year 21."
(the Senate reads it: C-15). A truce binds every other house to its year, however its head thinks of the other (round 4,
politician W12: seven peaces, every one broken within a year by a house that hated the player past bearing, for 3 legitimacy). The
one cause that frees a house is blood shed since the peace, a killing of its own by the other house (`FleetSystem.TruceCause`); it
breaks the truce "for the blood of Iona Corwin, killed in year 14, since the peace", says so, and pays. No other house declares war,
takes back a world by force, asks for a province, or goes to war over words, while a truce binds it (`FleetSystem.TruceBinds`, read
by `DeclareWarCommand`, `NpcAi`, `ProvinceSystem.DemandRefusal`, `PolitySystem.WarOverWordsRefusal` and an event's declaration). The
player may break a truce, and is told the price first. None covets the capital of a house it is under truce with. A peace taken is said in a line: "House
Lucent takes the white peace. A truce binds both houses until year 12."

A house left with **no world and no hull** is beaten (`FleetSystem.Beaten`). After the year's sieges it sues at once
(`EndBeatenWars`): against the player's house its envoy waits on the answer, and between two other houses the war ends with a line.

### Every payment of a peace
The peace box lists every payment the peace will make (`HousePeace.Payments`, `PaymentsSay`), in the order it makes them: the tribute
of the terms, then the bills for blockades lifted and ventures sacked each way (struck out for a side ten behind: the beaten do not
present bills), from what each treasury will hold by then, and the net to your treasury. The treasury moves by exactly that net
(tested), and the chronicle says each bill in the same words (`VentureSystem.ClaimFor`).

### Sieges
**The figure shown is the figure rolled.** An order to storm or to buy the governor keeps the chance it was given at and the hulls it
was reckoned on (`Siege.OrderedChance`, `OrderedHulls`). While the same hulls make the storm it is rolled at that figure, however the
readiness moved; if hulls were lost or came since, it is reckoned again and the report says why ("it was 56 in 100 when the order was
given, with 6 hulls over it; 9 made it"). After a storm thrown back, the storm's sums are of the fleets as they stand, and begin with
the storm that failed ("The last storm, in year 13, was thrown back at 74 in 100: 10 hulls made it, 3 were lost, and the rest came
back 20 the less ready. Now: ..."). **One report** a year of a siege says what the order came to and what the blockade did after it:
"The storm of Chagan Nur is thrown back, at 74 in 100: ... But the blockade held: Chagan Nur has yielded to your blockade, at 30 in
100", or "... The blockade goes on: the siege stands at 2 of 5 years."

**A world taken** (stormed, starved or freed) is governed no more by whoever governed it for the house it was taken from
(`Vacancies.Taken`): the player's house names its own, the post called to notice ("since it was taken in year 14 and Rowena Thalen
governed it no more"), and the taking says so; another house names its ablest at once.

**The intruder has hulls**: "Unfamiliar Sails" needs the house whose colours it names to have a hull (`fleetStrength` on its role).

### Tests
`tests/R1BattlesDTests.cs`: the blow and the damage carried; one battle's losses the same in the record, the chronicle, the war's
account, the report and the year in brief; the staff's chance, its working, the record's figure and the forecast; the rounds from the
player's side; a withdrawal with nothing lost, without a defeat or a card; prizes and plunder said; hull names and the line kept;
the captains' read and no "fight on" with no hull; fleets held to fight; the war declared counted then and now; the hulls labelled and
the worlds counted once; the refusals; the truce made, shown, broken, kept by others; beaten wars; the payments against the treasury;
sieges rolled at the figure shown, the last storm in the sums and one report; the governor of a taken world; squadron names; the
intruder's hulls. Moved, each with a comment: `WishBattleATests.TheRead_IsWorthHaving` (the admiral's own share in an even fight is
about a coin now), `WarEventsTests.WithNoCaptainToTake...` (worn hulls, so the blow sinks them), `NavyTests.A_wars_year...` (the
prize crews' take is the record's), and the chair's purchase in `NationTests`, `KhanateTests` and `WhoseWarTests` (the mover is heard
first, docs/BEYOND.md).

## Wars, sieges and peace: round 2

Built 2026-12 for round 2 of the persona loop (brief H: H-01 to H-10, H-14, H-16, H-18 to H-22). The war gamer's victory cards said
"You lost no hull" when storms had cost him three; prizes were counted among the sunk; the chronicle and the Wars tab counted battles
two ways; the siege clock said three things on three screens; a storm order vanished; a house war took eight years; and a house with
twice the hulls took a white peace at once.

### One ledger for each war
Every war between houses keeps its events in order (`War.Years`, `WarYear.Events`, `WarEvent`; `WarLedger.cs`): each battle (the
hulls lost by name, the sunk apart from those taken as prizes and those scattered), each storm (carried or thrown back, at what
chance, the hulls lost under the walls by name, the manpower), each step of a siege (laid, lifted, a purse refused, an order not
made and why), each world taken or ceded, and each payment, with the score after it. The totals are read from it and nowhere else:
`WarLedger.Of` for one war and one side, `WarLedger.Totals` for all of a house's wars (wars won and lost, battles, storms, hulls lost
with their parts, credits and helium-3). The year in brief's WAR line, the victory card under the arch (`WarLedger.Over`), the Wars
tab's lede and each war's page read them, so "You lost no hull" is said only when no hull was lost in battle or under the walls ("You
lost 3 hulls (3 under the walls)"). A war's page (`WarPage.razor`) opens from its row on the Wars tab: the totals at its head, then
each year with its events in the order they happened and the score after each. The house's battles are counted won, lost and drawn
off (`BattlesDrewOffCounter`), so the tab's figures add up to the battles fought.

A battle's record keeps prizes apart from the sunk (`BattleRecord.SunkBy`, `TakenFrom`, `ScatteredBy`, `SunkNames`, `TakenNames`,
`LostSays`: "5 hulls (3 sunk, 1 taken as a prize, 1 scattered)"); the three add up to the loss, and the Wars tab names the prizes
apart. A seat is said as the seat ("It was House Harrow's seat"), and "the last world it held" only when the house holds none after
it.

### The victory card's words
"The terms were yours to set" is said only where a peace was made on terms the house set (`War.Terms`, `TermsBy`). The closing line
reads the ledger's cost against what the house had (`WarLedger.Toll`): costly when it lost a third of the hulls it had when the war
was declared (two at least) or spent a quarter of its wealth on its fleets, cheap when it lost a hull at most and spent a tenth or
less, and neither between. The march on the capital has its own words (docs/CAESAR.md): "The capital's orbit is yours. The Republic
is ended."

### The siege clock, one sentence
`FleetSystem.FallsAtEndOf`, `FallsWhen`, `ClockShort` and `ClockSays` give one clock to the year in brief, the outliner, the alerts,
the Military tab, the map's military mode and the system's card: "1 of 4 years spent, falls at the end of year 7". The house that
holds the world is told the storm that could cut it short when the besieger could make one ("Sooner if it is stormed: House Vega has
9 hulls against walls of 2, about 55 in 100 that a storm carries, and at that it will storm"; a house of the Reach storms at 60 in 100
or better), and the help on its way set against the fall ("Cinder Squadron comes in the summer of year 13: after it falls"). A siege
broken and laid again within two years says so ("The siege was broken in year 9 and begun again: its clock started over"). The
starve row gives one count: this year's turn, the years after it, and the year it falls for certain.

### The storm order
The storm's figure is fixed when the order is given (`Siege.OrderedChance`, `OrderedHulls`), and that figure is rolled while the same
hulls make the storm; the panel says what it would be reckoned at now and why the order's figure holds, or that the hulls have changed
and it is reckoned again. An order is always answered. When a battle is joined over the besieged world, the siege's year waits on it
and the house is told ("The siege of Anvil's Rest waits on the battle joined over it"); the year is counted, and the storm or purse
tried, when the battle is fought (`SiegeWaitsKey`, `SiegesAfterBattle`). A storm not made says why (no crews over it, or too little
manpower), on the war's page too. A fleet laying a siege is not called off it by a lesser errand of the AI (`NpcAi.Pinned`).

### The pace of a house war
- A siege of a world with no works takes three years at most (`SiegeBareCap`), a year less when the besieger has twice the holder's
  hulls in the Reach (`SiegeOutnumber`), and never under two (`SiegeFloor`): `SiegeRequired(w, h, besieger)`.
- The losing side sues. From a war's second year, a house four or more behind in the score (`LosingLead`: two small battles lost, one
  that cost it three hulls or more, or a world and a battle) with no more hulls than its foe sues for peace on terms at the year's end, with a line ("House Harrow sues
  House Voss for peace in the war's 3rd year, 4 behind in its score: it has had enough"; `FleetSystem.EndLostWars`). An NPC in such a
  war asks for peace sooner too (`NpcAi`, `FleetSystem.Losing`). Never in a civil war or a war for the throne.
- Measured with `praetoria simulate --scenario all --seeds 2` (40 years a run; new columns `len`, the years a house war that ended
  lasted, `lmax` the longest, and `onme`, the wars declared on the player's house): before, 67 house wars ended in the 22 runs on Standard, lasting 12.0 years on average, and 101 on Hard,
  lasting 9.5; after, 79 on Standard lasting 9.2, and 138 on Hard lasting 8.6. The average counts the wars neither side commits to
  (two houses at war with nothing sent), which still run long (the longest 29 years); a world with no works falls in two or three
  years to a house that commits to it (tests H10).

### Peace refused by the stronger
A house with twice the player's hulls or more, or 5 ahead in the score with as many hulls, does not take a white peace: the ratio in `WouldAcceptPeace` is
strict now, so 4 hulls to 2 is refused and 2 to 2 is heard. The refusal says why, on the button and in the envoy's box
(`FleetSystem.DeafWhy`: "4 hulls to your 2, twice yours or more, and ahead by 2").

### On Hard, a rich house with no navy draws a war
On Hard (difficulty 1.5 or more) a house of the Reach that is at peace, under no truce, not friendly to the player (below 25) and in no
war of its own may declare war on the player's house when its treasury is rich and its navy small (`FleetSystem.Coveted`): 8,000
credits or more, and 4,000 for each hull it has; the coveter with three hulls at least and twice the player's; and a world of the
player's to take. One such war in six years in the whole Reach (`CovetYears`, the counter `coveted_at`; the counter
`wars_of_covetousness` counts them). The declaration says why: "your treasury is rich and your navy small (21,000 credits against 1
hull): it wants what you hold". Measured with the same runs, wars declared on the player's house in a game of 40 years: on
Hard 2.6 before and 3.5 after; on Standard 1.6 and 1.9 (the covet war is Hard's alone; Standard moves with the quicker peaces).

### A campaign ends with its war
A campaign ends with its term, at peace, and now also when the world it was for is held by a house or nation its house is no longer at
war with, though it fights another. The player is told: "The war with The Vashti Khanates is over, and with it your campaign on The
Long Grass: its supply ends, and its fleets are recalled to their stations."

### Levies stood down
The strip on the Military window shows only when the levies came home this year or last and no war stands that they were raised for,
and names the war that ended ("your war with House Lyle is over"); once a new war stands it is old news
(`ProvinceSystem.StoodDownNews`).

### The enemy in the header
The Military header reads the threat from the same sight as the war row, brought up to date after every battle; its count is never
more than the navy in commission; and it says "about" only where the sighting is not of this year (`ThreatLine.Fresh`).

### Tests
`tests/R2WarHTests.cs`, one or more per item: the ledger's totals the same in the brief, the card, the Wars tab and the war's page; a
storm thrown back in the war's losses; sunk, taken and scattered adding up; the laurels; the threat's count; the clock in one sentence;
the storm's figure held; a storm order waiting on a battle; a bare world's siege and the losing side's suit; the tally's events; a
strike across the march; the chair's box; a campaign ending with its war; the terms rows; the victory card's words; the Senate's
muster; the seat; the levies strip; a war coveted on Hard; a white peace refused with its reason; and the terms blocks inside their
gutters. Moved, each with a comment: `CombatTests` (2 hulls to 1 refused, 2 to 2 heard), `ShipClassAndAdmiralTests`,
`R1FleetsJTests` J04, `MapAndKeysTests` and `YearMomentsTests` (the clock's one sentence), `R1BattlesDTests` D21 ("accepted the
peace") and D24, `NavyTests` (the seat), `PlaythroughFixTests` (the years for this besieger).

## The battle, round 2

Built 2026-12 for round 2 of the persona loop (brief G). The war gamer (7/10) played a war on Hard with "Fight them yourself" and
found the battle readable but never tense: "A card duel is tense only when the odds sit between 35 and 65, and I never once saw that."
The field "shrinks and my row is cut off" after a round, and the result was "a thin band of red diagonal slashes". The reader of
science fiction met "a spreadsheet line under every paragraph", two hulls of one name, and a fleet over its own seat that "had no port
to run to".

### Close battles
**The ground is a quarter at most.** A fleet's ground in a battle was `defenderBonus` plus every work's `defense` (`Defense`): +85% at
a fortress world, which turned an even four against four into 98 in 100. Now the ground a side has in the line is capped at
`groundCap` (0.25, `content/fleets/rules.json`; `FleetSystem.GroundBonus`); the works beyond it hold the walls in a siege, where they
count in full (`SiegeRequired`), not the line. The battle's ground note says both ("its own ground +25%; its works hold the walls, not
the line": `GroundSays`). Equal fleets, one at home with works: the staff gives the holder 69 in 100, and 4000 battles fought out give
it 66 (`R2BattleGTests.G02_TheGroundIsAQuarterAtMost...`; the brief asked 55 to 70).

**Wider dice and a larger edge.** The dice on a blow run 0.5 to 1.5 (they were 0.8 to 1.2) and the card that beats the other's
strikes half again harder and the card beaten half less (the edge was 0.3: `RoundEdge`). Each round can swing now, and the read of the
other admiral is worth more. The measured table (`WishBattleATests.TheMeasuredTable`, 4000 battles a row, the admirals' choice on both
sides):

| hulls | odds | the weaker side wins (round 1) | now | the stronger loses | the weaker loses | the weaker withdrew |
|---|---|---|---|---|---|---|
| 6 v 6 | 1:1 | 50.2% | 50.0% | 30% | 30% | 0% |
| 6 v 5 | 1.2:1 | 23.2% | 33.2% | 23% | 38% | 1% |
| 6 v 4 | 1.5:1 | 6.4% | 18.6% | 15% | 47% | 9% |
| 8 v 4 | 2:1 | 0.2% | 7.0% | 9% | 61% | 39% |
| 6 v 3 | 2:1 | 0.2% | 6.3% | 6% | 56% | 40% |
| 12 v 6 | 2:1 | 0.1% | 6.8% | 11% | 65% | 39% |
| 6 v 2 | 3:1 | 0.0% | 0.2% | 0% | 63% | 59% |
| 9 v 3 | 3:1 | 0.0% | 0.2% | 2% | 70% | 59% |
| 12 v 4 | 3:1 | 0.0% | 0.3% | 3% | 73% | 58% |

The weaker side has a real chance at six to five (one in three) and six to four (one in five), a long one at two to one (one in
fifteen), and next to none at three to one; the losses still follow the odds. The staff's table (`ChanceOf`) follows: 50 at even, 58
at 1.1 to 1, 69 at 1.2, 75 at 1.4, 80 at 1.5, 92 at 2, 99 at 3.

**The chance as a read.** Before each round the window says "The staff gives you about 55 in 100 of holding the field: 45 if he keeps
the line, 65 if he presses" (`FleetSystem.SpanOf`, `BattleProse.SpanSays`, `SpanBy`). The span is the battle fought out from where it
stands, 160 times for each card the other admiral may play this round (each card he leans to at a tenth of his leanings or more), the
rest by both admirals' leanings, by draws hashed from the battle: the same each time it is asked and after a reload. "About" is the
staff's figure before the first shot, and the battle as it stands after. Where what he plays moves it less than three points, the
figure alone. He, she or "their captains", by the other side's admiral (`Pronoun`).

**Houses that seek a close fight.** An AI house at war with the player's sends its fleets at the player's seat by the staff's odds
(`NpcAi.Muster`, with the turn's `FleetSystem` as its staff): a single fleet whose chance there is between 40 and 75, the best of them;
else the least overwhelming of those surer than 75; else the fleets lying with its largest, together, where they make 40; else, where
all its rested fleets would make 40, they gather where its largest lies ("to gather at X for a blow at your seat"); else none, and it
holds back (`npc_held_back_from_battle`). A house taking back a stolen
world does not sail into a fight it reckons under 35. **Foolish admirals** misjudge (`Misjudges`): a commander of tactics 1 or less,
or an Arrogant or Proud head whose admiral is under 4, sails the lead fleet anyway, so not every fight is even. The invasion hosts that
come on to a waiting fleet are brief H's (H-12).

**A soak's spread** (five scenarios, two seeds each, forty years, `Difficulty` 1.5; every battle's staff chance): before, 151 battles,
6 between 35 and 65, 129 at 10 or less or 90 or more, 9 won by the weaker side; after, 169 battles, 14 between 35 and 65, 119 at the
ends, 16 won by the weaker side. Of the 119 lopsided, 66 are battles between other houses where the attacker came with two to one or
more in hulls (43 of them at the other's own world: a siege brings what it needs, as it should); 20 a weak side that came on to one
twice its size or more; 20 under two to one in hulls but far apart in readiness, admirals or ground; and 13 the player's. Only the
houses at war with the player choose their fight by the staff's odds; their sieges of each other are brief H's.

### A battle left unfought waits a year
With "Fight them yourself", a battle of the player's own left unfought at the year's end is no longer fought by the admiral at once:
it waits through the turn of the year, the fleets holding where they lie (`JoinedBattle.Carried`; the chronicle says so), and the
player may fight it in the new year. Left a second year, the admiral fights it as that year ends (`FightJoined`, `ResolveBattles`
with `leftOver`). The question and "Fight on later" say which ("Left unfought, it waits through the turn of the year...; left a second
year, the admiral fights it"), and the battle's record says "The battle waited through the turn of the year".

### Prose that follows the round
A round's first sentence is drawn by the two cards and the edge only where the round went as the edge would have it; where the side
with the edge had the worse of it, from `edge_lost` (and `edge_beaten` the other way), so the line is never said to hold while it
loses two hulls to none (`BattleProse.CardKey`, `Outcome`). With neither edge the cards' sentence is followed by the round's result. A
side's "line" is said only where it played the line; a hull hit "kept her place", and one hit again is said to be hit again
(`yours_hit_again`, `theirs_hit_again`). Tested over every pair of cards and every result (`G04_EveryCardPair...`).

### Names kept for life
A hull takes a name when it is first counted and keeps it for life (`HullBook`, `World.HullRolls`, a roll a fleet, names a class in the
order the hulls were counted): no two hulls afloat share a name; a name lost in battle is not given again for twenty years
(`World.HullsLost`), and never again by the house that lost it. A house's new hulls take the next free names of the class's list in an
order of its own; hulls that leave a fleet without a battle (merged, split off, laid down) hand their names on or free them. The
lists are 250 names (`battle_words.json`, `hullNames`: birds for corvettes, virtues for frigates, stars for cruisers, and so on), with
no man's name among them, and none that a house, a squadron's epithet, a nation, an office, a system or a holding also uses: "the
Ardent was sunk" read as a squadron, "the Consul" as a man and "the Quill" as a house, so those names (and Vega, Mira, the Anvil,
Cinder, Lodestar, Meridian, Lantern, Bulwark, Rampart, Concord, Praetor, Steadfast, Watchful, Wren, Harbour, Keep, Garrison) gave
way to others of the same kind (`G05_NoHullIsNamedLikeAHouse_ASquadron_ANation_AnOfficeOrAPlace`). Older examples in this file that
say "the Ardent" are from before.

### The read, the words and the sums
**"Favours" only of a settled habit**: the read says "Their admiral favours the press (about 6 in 10)" only where the press is his
likeliest card at 4 in 10 or more; otherwise "Their admiral has no settled habit: boarding at most, about 2 in 10"
(`BattleRead.Settled`). **The words**: a side brings *strength*, and what it takes is *damage*, on every screen; a card's multiplier
is said as what it does ("their Press adds a fifth: ×1.2", "their Skirmish lets 0.7 of it through": `BattleProse.Through`), and the
working says "Your side brings strength 15.9". **The sums are folded**: each round's prose is shown, and its sums (the dice, each
side's fire and the damage it did, the rule on hover) sit under a small "The sums" that opens with a click; "Show the sums" at the
window's foot opens them all, and the browser remembers it (`localStorage`, `praetoria.battle.sums`).

### One against one, and the burning hull
Two single hulls trading light blows for three rounds sank nothing, and the side that took the more damage gave way with nothing
lost. Now the side that gives way after the third round loses the hull it carries damage on where that damage is a twentieth of the
hull's strength or more (`BurningAt`): "The Peregrine, burning, could not get away as your line gave way, and was lost"
(`BattleSide.Abandoned`, `BattleRecord.LeftBehind`, `BattleProse.Burning`). It counts among the side's hulls lost.

### Where the beaten go
A beaten fleet, or one that withdrew, falls back to the nearest port of its own house, its patron's or its clients' (not at war with
it) in another system (`FleetSystem.Retreat`, `FriendlyHouses`), and the map and its card show it moving. The result names the port,
how far and when it comes there: "Withdrew to Anvil's Rest, one jump; there in the spring" (`BattleRecord.FellBackTo`, `FellBackPlace`,
`FellBackJumps`, `FellBackWhen`; `BattleProse.FallBack`). Where no such port is within reach but the house holds a world where it
fought, the fleet shelters under its guns and says why ("no other port of yours or your friends' was near enough": `Sheltered`);
only a fleet with neither scatters. "No port to run to" over its own seat is gone.

### The battle to look at
The window's field is drawn (`BattleWindow.razor`, `HullShapes.cs`, `css/win/military.css`): **one modelled ship a hull**, side-on (`img/hulls`, drawn by `tools/art/sets/hulls.py`; a
corvette small and sleek, a frigate with its turret, a cruiser with its tail, a carrier with its flat deck and lit hangars, a battleship
stepped with three turrets, twice a corvette's length; a plain hull for any other class), in bare steel with its belts and tail in the house's colour and a
drive glowing at the stern. The two lines of battle pass each other: theirs above facing left, yours below facing right, the first
hull to be lost at the front of each. `FieldLayout` sets one scale for both lines, the largest at which each fits in as few lines as
reads well and the field stays under a third of its width tall: one against one is two large ships, centred; twenty-seven wrap to two
or three lines of the same scale. **The rows keep the height of round 0 to the end**: a hull lost stays where it lay as a dark wreck,
smaller and greyed, and room for a prize is kept at the rear of a side that can board.

**A round plays out in about five seconds** ("A round fought out"): the fire from the side whose card won comes first and heavier (more lines, broader), the
other's lighter; the hull hit flashes; a hull sunk bursts and fades to a wreck; a hull taken by prize crews turns to its captor's colour
and crosses to the captor's row, where it stands with a broken line under it; at the end a hull left burning goes and what scattered sails off
the field. A click on the field skips it; with reduced motion asked for, the end stands at once. **Why the war gamer never saw it
play**: the window's body is a column that scrolls, and the field (which hides its overflow) was squeezed to a sliver as the round's
account grew under it (`.battle-box .box-body > * { flex: none }` now); and the field sat above the fold while the cards were clicked
(the hand now stands under the field, the round's account under the hand, and a card played brings the field into view:
`praetoriaShell.show`).

### A round fought out

The price trend, 2026-12-24: "little sprites in a postage-stamp window; no spectacle", "volleys: never saw one". `js/battle.js` draws the
fight on a canvas over the two lines; `BattleWindow.razor` hands it the card each side played, the edge and the colours (`data-show`), and
it reads where the ships stand from the page. It decides nothing.

- **Each card fights its own way.** The line fires broadsides, three of them, all together. The press is quick guns at close quarters.
  Skirmishers send thin darts from far off, never two together. Torpedoes drop clear, turn, and run in on their smoke. Boarding boats
  cross under the guns. A fleet drawing off fires over its stern. The side whose card won fires first and heavier.
- **A ship that goes** takes two hits, then goes in one flash with a ring, burning gas and plates thrown off, and breaks in two along a torn
  line; the halves stay in the line as the wreck. Ships lost in one round go one after another. The picture shakes, briefly.
- **What was hurt smokes** until the window closes, and the lines slide a little past each other the whole time.
- **The words wait**: the round's account, and the result's, come in when the ships have done (`.bt-late`).
- **Two sounds**: `volley`, felt more than heard, and `burst`. The sting of victory or defeat waits for the end.
- A click ends the round's play at once; with reduced motion the canvas is never drawn on. At rest it draws half the frames.

**The result**: the final strip (survivors bright, wrecks dark, prizes in their captor's row), and under it one line: "You hold the
field: 3 of theirs sunk, 1 taken; none of yours lost" (`BattleProse.Summary`, `Head`, `Tally`: sunk, taken and scattered add up to the
hulls lost every other screen gives). Then where the beaten went, the hull left burning, the hulls by name (sunk and taken apart:
`BattleProse.TakenFrom`), and each round's prose with its sums folded; the staff's figure and its working, the exchange and the rule
are folded at the end ("The sums of the battle").

### Tests
`tests/R2BattleGTests.cs`: the ground capped and an even fight at home between 55 and 70; the chance as a read, the same each time;
a house that seeks a close fight, gathers for one and holds back, unless its admiral misjudges; a battle unfought carried a year and
then fought, and fought by hand in the year it was carried into; every pair of cards and every result told of the right side; names
kept for life, none afloat twice, none given again soon or by the house that lost it, 250 and no man's; the read's "favours"; the
words; the burning hull; the beaten falling back to a port named with the season, sheltering, or scattering; the result in one line,
adding up to the record's counts; and a house that lost its last world still paid for the men it hired out, as its year ahead foretold (`Economy.Accrue` passed over a house with nothing else to book: the war of `the_fallen_house`, seed 5, now loses Greywater in year 10, and `WishLedgerDTests` found it). Moved, each with a comment: `WishBattleATests` (the measured table's ranges, the read's two forms,
the question's lapse, the carried battle, the burning hull in the sums, `ChanceOf`), `R1BattlesDTests` (names from the book; "brings
strength"; the captains' read), `CombatTests` (a beaten fleet over its seat shelters; the fortress's ground and its siege) and
`NavyTests` (the war's count is the record's). `tools/browser/battle.js` also checks the field (a silhouette a hull, the height of
round 0 kept), the read's two forms, the result in one line and the final strip, and pictures `battle-fire.png` mid-round.

## Fleets and fuel: round 2

Built 2026-12 for round 2 of the persona loop (brief I: I-01 to I-15). The war gamer was told his tanks were dry while his only
fleets were two free companies that fuel themselves; a company's captain was named in the list and nowhere else; a company hired
with just enough left at the turn of that same year; its arrival drifted from year to year; a fleet under way could not be turned;
four jumps took a year; and helium-3 cost more than twice its base in a long war, with the depot that would have helped never shown.

### Free companies
- **Dry tanks** (I-01). `FleetSystem.DryTanks` is what the alert, the marshal's report and the Military window's helium line read:
  the tanks are empty and a fleet the house fuels is held. A free company, an office fleet, a fleet laid up or one on the Senate's
  ration is fuelled elsewhere. A house with nothing to burn has its old mark cleared at the year's reckoning.
- **Its captain commands it** (I-02). With no admiral or captain of the employer aboard, the company's own captain leads it in
  battle with the company's tactics (`FleetSystem.CompanyCaptain`, `LeadTactics`; the battle window names and pictures him or her),
  the card names the captain with a portrait, and a company keeps and feeds itself: it is never out of supply (`KeepsItself`).
- **Its pay** (I-03, I-04). The hire pays the first year, which carries the company through the turn of the year it is hired in;
  the next year's pay falls due at the turn after (`FreeCompanySystem.PayDue`, read by the charge, the year's known outgoings and
  the check before the year ends). A hire to guard at peace runs its whole term. The check warns by name before a company would
  leave unpaid ("may leave your service as the year turns"). A company that leaves at the peace may be hired again; one left
  unpaid never serves the house again.
- **Its arrival** (I-05). The hire box says how long the voyage is ("two months' sail if hired now"), never a year that drifts.

### Courses under way, and what comes after (I-06)
A fleet under way may be given a new course: it finishes the jump it is making, keeping what it has sailed of it, and the new
route runs from that next stop (`FleetSystem.Redirect`, `PlansFrom`). Any course may also say what the fleet does when it comes
there (`Fleet.Then`, `FleetSystem.ThenSays`): hold that system; sail home to the house's seat (`HomeOf`); patrol between there and
another system, a season at each end, holding each (`Fleet.Patrol`, `PatrolHold`); or sail on to meet a known enemy fleet under
way. A new order, a recall or a beating clears it. A course given on
the map or in the Move drawer says "hold" unless the player picks another (2026-12-24): a buyer of the price trend had seven hulls lie a
year in one system with three of the enemy's passing through, and no battle. A course given keeps its promised season (`Fleet.Promised`); when something
named moves it (worn readiness, short supply, an enemy or lawless space on the way) the card says so (`FleetSystem.DelaySays`,
"Delayed: there in the summer of year 9, not the spring of year 9 as first given"). The houses of the Reach do not turn a fleet
under way.

### The pace (I-07)
A month on a main lane, six weeks on a common one, four months on a hard one (content/fleets/rules.json), sailed half a month at
a time. Four jumps take a season or two, and about ten cross the Reach in a year. Before: four, six and twelve months a jump, so
four jumps took sixteen to twenty-four months. A house war's length is still set by the siege clock and the suing for peace ("The
pace of a house war", above): a besieger now comes to the world inside the year it sails, and the clock of two or three years runs
from there. Measured with `praetoria simulate --scenario all --seeds 2` (which ran `the_fallen_house`, 40 years a run): 106 house wars
ended, lasting 8.8 years on average, the longest 25.

### The card, the admiral and the yard
- **Keep and fuel on the card** (I-10). Each fleet card reads its keep from the ledger's own line for it, to the single credit
  (`FleetCard`, `Economy.FleetLines`), and spells out its fuel ("4 shares of the house's 16, which come to 2 units of helium-3 a
  year"). The header's upkeep is the same sum.
- **An admiral relieved** (I-11). The admiral picker offers every grown member of the house with tactics and age, what each would
  leave (another fleet, a captaincy) and whether the command is away and stops them standing for office; and "No admiral: its
  captain commands" for free (`RelieveAdmiralCommand`).
- **A carrier at an orbital yard** (I-08). The carrier is laid down at a shipyard world or an orbital yard (`ShipClassDef.RequiresAny`).
- **An officer lent against a nation** (I-09). Two houses at war with the same enemy, a house or a nation on the map, are in the
  same war, and an officer is lent at 0 (`ServiceSystem.CommonEnemy`).

### Helium-3 in a long war (I-12)
Helium-3's price is held at twice its base (`capPct` in content/market/goods.json, the market's aim and every purchase); the
price note says "at its cap: the factors will not ask more than twice the base". A helium depot now lays in the house's own
helium-3 beyond a year's burning first, then buys while it is cheap (counter `helium_laid_in_own`). The Military window's fuel
line, the fuel planner and a holding's build list (first, for a house with fleets that burn) all name it, in one plain
sentence (`FleetSystem.DepotFills`, `DepotDoes`): "It takes the helium-3 you have beyond a year's fuel, or buys it while the
price is low, and your fleets burn it first in war."

### The map and the window
- **The Military mode at the Reach's scale** (I-13). Away from close to, each region's name carries one badge a side (yours, your
  enemies', the rest) with its hulls summed, in place of the fleets' tokens; a host bound for a world is drawn as an arrow to it with
  its hulls (yours always, an enemy's when its course is known). M, or the console's spyglass, folds the docked window and the
  reports column aside for a clear map.
- **Strength unknown** (I-14). A fleet whose size is not known says "about 4" or "strength unknown", never a bare "?".
- **Short ledes** (I-15). Each Military tab opens on one line in the window's own type; the rest is behind "More".

### Tests
`tests/R2FleetsITests.cs`. Moved, each with a comment: `R1FleetsJTests` (the pace's months and seasons; a guard's term; the depot
test buys with empty tanks), `WishFleetBTests` (the pay the turn after the hire) and `ShipClassAndAdmiralTests` (the carrier's yard).

## Flags and counters for content
`battle_won`, `battle_lost`, `fought_at_the_front`, `hulls_captured`, `became_achilles`, `fleet_deserts`, `out_of_supply`,
`supply_low`, `fleet_restive`, `fleet_mutinous`, `campaign_declared`, `campaign_open`, `campaign_over`; counters
`valour:<character>`, `campaigns`, `campaign_until:<house>`, `battle_marks_held` (the turn through which a battle fought by hand keeps
the battle's flags for its reports). A command by service, for a year after: `service_given`,
`service_ended`, `service_asked`; counters `service_commands`, `service_commands_others`, `legates_named`, `officers_lent`,
`commands_sought`, `service_commands_ended`, `service_went_over`, `sought:<character>`,
`service_refused:<asker>:<character>` (the year the player's head said no, or let the ask lapse). Round 2 (brief H): counters
`battles_drew_off` (the house's battles drawn off from, beside `battles_won` and `battles_lost`), `wars_of_covetousness` and
`coveted_at` (the year the last was declared), `strikes_across_the_march`, `siege_waits:<holding>` (a siege's year waiting on a
battle), `siege_broken:<holding>` (the year its siege was broken) and `host_held_off:<fleet>` (the year a host last said why it waits).

## Beyond the Reach
Expeditions against the foreign nations (docs/FOREIGN_NATIONS.md) fight with this same math: `FleetSystem.PowerOf` for
the fleet, the house's flag factor, the nation's committed strength on the other side. Victories abroad count for
valour and the Achilles like victories at home; a commander at the front risks the same doubled death.

## The war, round 3

Round 3 of the persona loop (the war gamer's report, and the war items of the strategy player's, the reader's and the politician's).
The rule in each case, what it fixed, and where it lives. Tests: `tests/R3WarTests.cs`, one or more a rule.

### Reinforcements
A battle's line is every fleet of its house that stands in the system, and no other (`FleetSystem.Muster`, called before every
round, after an order that may move a fleet into a battle or out of it, and when a battle waits over the turn of the year).

- **Before the first round** the lines are drawn again with the fleets there now, and the staff's chance with them: a fleet that
  sails in is in the line, and the opening odds are the odds of the battle as it will be fought.
- **After a round** a fleet that comes joins the end of its line (its hulls are lost last) and is counted in every round after, each
  time; the battle's notes and the window say so ("The Third Squadron joined House Aurelian's line after round 1, 4 hulls"). The opening odds stand:
  they are the odds the battle was joined at, and the window and the record say them as that.
- **A fleet that goes** takes the hulls of it not yet lost out of the line. A side with no hull left before a shot is fired has no
  battle: it is struck out.
- **A free company hired away** before the first round leaves the enemy's line for its new employer's ("changed sides before a shot
  was fired"); once a round is fought it cannot be hired away until the battle is over.
- **A battle carried over the year** (left unfought, "A battle left unfought waits a year") takes the fleets that sailed into it,
  and the admirals as they stand when it is fought: a fleet given a new admiral at the turn of the year is fought under them, in the
  sums and in the window ("The lines were drawn again before a shot was fired, with the admirals as they stand now"; the playtest of
  2026-12, B4: Dorn was in the sums after Kessa Vane had the fleet).
- **A battle between sides at peace is not fought.** A battle joined with no round fought whose two sides have made peace (a nation
  that sued at the turn of the year, a peace signed while it waited) is struck out, and the fleets stand down (`FleetSystem.StandDown`,
  at every peace, every muster and after the nations' year; the playtest of 2026-12, B7: a battle with the Vashti "joined" a year after
  they sued). One whose rounds have begun is fought out.
- **Losses fall on the fleets of the line** hull by hull, as the rounds named them, so the fleets' cards, the result and the record
  agree on whose hulls were lost.

The window says the rule in its note: a fleet of yours that comes while the battle stands joins your line and fights in every
round after it; a company hired away before a shot is fired leaves the other line for yours.

### Who leads a battle
A line is led by the commander set to command from the flag, where one is in it (the house's choice); else by the best tactician in
it, admiral, captain or a free company's own captain; on a tie by the one with the more hulls under them (`FleetSystem.Lead`). The
others command their own ships under the one who leads, and the window names them. A commander who falls is followed by the best
left. Before, the commander of the largest fleet led, whoever else stood in the line ("Captain Idris Callow, tactics 3, leads 21 hulls
while Bryn Ashe, 6, and Kessa, 4 and set as the flag, are present"). The window, the sums, the record and the chronicle all read it
from `Lead`, so they agree; with no commander in the line the side is led by "the flag", its captains' own choice.

**Whose victory.** The battle is won by the one the window names as commanding the winning line (or the one who took it when they
fell, `FleetSystem.InCommand`), once, in every count: the victory toward a triumph and the sway (`CaesarSystem.Victory`), the battles
won in command toward the next rank, the line in their life ("Won a battle in command of ..."), a point of valour at the front, the
year's card and the record. The other admirals of the line learn from it, and their crews take to them, but it is not theirs (the
playtest of 2026-12, B6, I33, I13, I40: "Kessa Vane won a battle in command of a fleet. Dorn won a battle in command of a fleet." of one
battle under her flag).

### The war's cost, and the year ahead
- **The war's cost counts the companies' wages.** A company's first year is booked to the war it was hired for when it is hired, and
  each year after as it is paid (`WarLedger.Wages`, `WarYear.WagesA/B`). The war's page, its victory card and the chronicle count them
  in the credits, and say how much was wages ("It cost 7,400 credits and 30 helium-3 (6,000 of it the wages of free companies)").
- **The year ahead counts the slips.** Hulls the yards will launch as the year turns are kept from that turn, so their keep is a line
  of the year ahead: "2 frigates from the slips at Aurelia Prime" (`FleetSystem.Launching`, `Economy.FleetLines`). Laying down hulls
  moves the forecast, and the turn no longer books "The fleets cost more than foretold" for them.
- **The year ahead counts the levies.** In a war, the levies the provinces of the house's worlds will send as the year turns are
  kept from that turn, so each is a line of the year ahead by the name it will bear, and their fuel is in the fuel line
  (`ProvinceSystem.LeviesComing`, `Economy.FleetLines`). The first year of a war no longer books "The fleets cost more than foretold".
- **Prizes are the house's.** Hulls taken by prize crews go to the house's own largest fleet there, never a company's or a levy's;
  with none there they crew a squadron of their own at readiness 40 (`TakePrizes`). A company's pay does not rise on a prize.

### A truce broken, whichever way
A war begun against a truce is a breach whichever way it began: a declaration, or a house that stood to keep a world or province it
was asked for and was taken at its word (`ProvinceSystem.Resolve`). The house that broke it pays (10 legitimacy, and every head thinks
20 the less of its head; 3 and 10 before round 4), the war records who broke it and why (`War.TruceBrokenBy`, `BrokeTruceWhy`: "to take Cinderfall by force"),
and the player's house is told when it is either party (`FleetSystem.BreakTruce`). Before, a truce binding to year 23 could end in a
war in year 20 with no reason and no cost.

### The offices of war
- **The Admiral of the Reach commands something.** An Admiralty with no office squadron left is given one again: two years after the
  last office hull is lost, the state's yards launch the Reach Squadron (the Imperial Home Fleet under a throne) at the capital, three
  frigates and a cruiser at readiness 50, under the Admiral's colours (`OfficeSystem.Rebuild`, docs/SENATE.md, "The offices of the
  Reach"). The Service tab lists the squadrons the office commands.
- **Nobody outranks the Admiral of the Reach:** the officer's loyalty test ("your superior asks ...") is not put to a holder of the
  Admiralty (`the_loyalty_test`, a `charFlag` condition on `office:admiral`).
- **A recall** counts the hulls the general commands as the general's card does, and says how many of their crews would follow a
  march, beside what a march takes (`Questions` recall body).
- **A crisis that takes nothing each year** says what it is: its cost was paid when it broke out, and while it stands it keeps the
  realm from mending (`CrisisFacts`), not "Nothing more of itself".

### Houses that fight battles they can win
The owner's war is "math + skills + rng"; round 3 found the houses throwing fleets away (the war gamer: 99 in 100 against them, again
and again). Measured with `praetoria battles` (`src/Tools/BattlesProbe.cs`: the battles of passive games, banded by the favourite's
chance at the staff's reckoning), the three starts, seeds 1 to 3, 20 years each, difficulty 1.5, invasions often:

| | battles | of them against a power from outside | 50 to 59 | 60 to 80 | 81 to 94 | 95 to 100 | attackers at readiness 20 or less | attackers beaten |
|---|---|---|---|---|---|---|---|---|
| before | 148 | 121 | 12 | 20 | 26 | 90 | 7 | 37 |
| after | 62 | 45 | 4 | 7 | 4 | 47 | 1 | 6 |

Fewer battles are fought, and far fewer thrown away: the attackers beaten fall from 37 to 6, and the hopeless raids at 1 in 100 are
gone. What the houses and nations weigh now (each with the staff's own `OddsAt`, seeing every fleet there, and `ReadinessOnArrival`, the
readiness a fleet will have when it comes, after the jumps of the voyage):

- **A host** of a nation at war goes for a fleet or a world only where its staff gives it 60 in 100 or more (`NationSystem.HostSeek`)
  and its crews would come at readiness 50 or more (`HostArrive`). Worn in the field (under 60) it goes for nothing new and rests where
  it lies. A host that will not come on says why, with the odds: "waits at Khal Orda: 9 hulls of the Reach stand guard over Drydock
  Nine: against them its staff gives it 41 in 100, and it goes at no less than 60" (`HeldOff`, `SayHeldOff`).
- **An invasion host** rests under readiness 60, waits short of a world its staff gives it under 60 at and says so once a year
  (counter `invasion_held_off`), and otherwise sails for the world, or for the farthest stage of the way it can reach fit.
- **A house's expedition** ("to raid") sails only where its crews would come fit, its way is not through a battle it would lose
  (`NpcAi.WayClear`), and its head reckons 40 in 100 or more there. A head who misjudges reckons the odds 25 better than they are
  (`NpcAi.MisjudgeBy`), never more: a misjudgement costs battles at 15 to 40 in 100, not at 1.
- **A garrison that would be thrown away falls back.** Where an enemy is bound for a system or passing through it, and the house's
  fleets there would have under 10 in 100 against it (with the enemy's readiness on arrival), they fall back on the house's strongest
  world not threatened, or a friendly world near (`NpcAi.FallBack`, counter `npc_fell_back_before_a_host`). A fleet holding to fight
  or pinned stays.

What is left at 95 and over is mostly invasion hosts meeting a province's levy of one or two hulls raised that same year in its way,
and the passive player's fleets in the probe; a levy raised in a host's path cannot fall back the year it is raised.

### The staff's odds in the Move drawer
Sailing into an enemy fleet, the Move drawer gives the staff's odds where the course meets it ("At Khal Orda: House Vane have 6
hulls there. With 9 hulls of yours the staff gives you 71 in 100: the day should be yours."), or where a holding enemy on the way would stop the fleet and fight it there ("It would be stopped at
Saltmere on its way, and fight there: ...") (`StaffEstimate.Odds`).

### The rest of the war's bookkeeping
- **The triumph** goes to the house whose fleets won the war by the war's own tally (docs/BEYOND.md, "Whose triumph").
- **A campaign ends when its object is taken**: "Cinderfall is yours, and the campaign on it is done ... Name another object to open a
  new one." A campaign ended by a peace names the house the war was fought with, never the house that holds the object.
- **The beaten present no bill.** A side behind in the war's score has its bill for what was sacked struck out of the peace, by any
  margin (`VentureSystem.Beaten`; before, only by the margin a cession asks: "You pay House Pallas 300 credits for the blockade
  lifted", to the house the war gamer had besieged and beaten). docs/ECONOMY_MARKET.md says the same.
- **A purse at 0 in 100 is not offered**, and a way that cannot be had says so in its tooltip, not "0 in 100 that it falls".
- **A fleet's merge list** leaves out levies, companies and fleets held by office: they are never folded in.
- **Every peace says what it does**: a tribute keeps each side in what it holds, as a white peace does, and every term names the free
  companies the peace sends home ("The Grey Wake (yours) leaves at the peace, its war over.", `HousePeace.CompaniesLeave`).
- **The report of a conquered world** comes only for a world with people on it, and its council comes before the house's officers,
  not up to a flagship that may have sailed. The fuel planner says a navy under two hulls burns nothing, where it once read "1 → 0".
- **The short readiness form adds up**: it starts where the account does, names the two largest causes, and sums the rest in one
  figure ("from 60 in year 6: a refit +79, rest and drill at anchor +34 and 4 other causes −131"), so the figures add to the readiness
  now (`ReadinessBook.Short`; the war gamer's "42: a refit +79, rest and drill at anchor +34" did not).
- **The map's odds are the battle's**: the order bar on the map, the staff's odds of a voyage and the AI's reckoning (`OddsAt`) count
  the two leaders' tactics as the rounds strike with them (`ChanceWith`), and the guns of the Reach behind a side against a power from
  outside for the player's staff as for the AI's, so the map, the forecast and the battle window give one figure for the same fight.
- **A fleet ahead of its time** is "(early)", not "(delayed)"; a yard's row says the classes it can build; tooltips break their lines.
- **The battle's prose follows the sums**: hulls sunk and taken said apart, as the result counts them; damage said as hard as it was
  ("grazed", "hit", "hit hard"; "hit again" only where she carried damage into the round); a hull left burning is lost "when the rounds were done", and one hull of a side has no
  line to give way; a round that struck nothing says no hull was hit. The Butcher's Bill comes only when the house lost hulls (`our_hulls_lost`).

## Expeditions at peace (2026-12-06)

From the round 1 persona reports (brief F): a rich house at peace had nothing military to spend on. Three things now:

- **An expedition beyond the Reach** (`SendVoyageCommand`, `src/Core/Commands/VoyageCommands.cs`): 60 books and 10 helium-3, sent from
  the Ledger's "To spend on". Only while the Reach is at peace abroad and the house at war with no one, and one at a time. The ships
  come home as the next year opens with a find (4 exotics, 6 rare earths and 2 glory) about 40 times in the hundred, a nation's goodwill
  (+15 to its regard for the Reach, and a glory) about 30, and otherwise charts and a glory. Which, and which nation, is a hash of the
  house and the year: no dice. Counter `voyage:<house>` (the year it comes home).
- **A fortress** (docs/BUILDINGS.md, "Works worth a great treasury"): the world's walls count double against a storm
  (`FleetSystem.StormOdds` times one plus `GreatWorks.FortressPct`), and the work's card gives the storm's odds against the walls with it
  and without.
- **A fleet academy**: the house's fleets recover 5 more readiness a year (both places readiness recovers in `FleetSystem`), and each of
  its admirals gains a point of tactics a year, up to 8.

## The war's score (the playtest of 2026-12, I16)

A battle won is worth what it did (`WarLedger.BattlePoints`): **1, and 1 more for each hull the beaten side lost** (sunk, taken by
prize crews, or scattered after), **to 4** (`BattleMost`). A battle the beaten side drew off from with nothing lost is 1
(`DrawnOff`); a world taken is 3 (`WorldTaken`). Before, every battle won was 2: one levy frigate sunk moved a war 0 to 2, and a whole
navy destroyed (3 sunk, 1 taken) moved it 2 to 2. The rule is said in one set of words wherever the score is explained
(`WarLedger.ScoreRule`): the war's page, the Military window, the peace terms, the envoy's report and the glossary.

## Pacts between houses (round 2 of the persona loop, E-11)

**A marriage that binds** (`HousePacts.MarriageBar`): a house whose head, or one of the head's close kin (a parent, a child, a brother
or sister), is married to one of the player's house does not declare war on the player's house while the marriage stands. It is said
on the marriage's terms (the treaty confirm and the leave to marry: "While the marriage stands, House Lyle will not make war on your
house") and on the house's page.

**A defensive pact** (`HousePacts`, `PactCommand`), offered from a house's page under Dealings to a house whose head thinks +25 of the
player or better: 1 influence, for ten years, one pact a house. When either house is attacked, or goes to war rather than give up a
world or a province it was asked for, the other is asked to join. A house of the Reach joins when its head thinks +10 or better of the
defender's and it has a third of the aggressor's hulls, with no truce binding it; the player is asked in the year's reports ("House
Lyle Calls on the Pact": keep it, and the house is at war for its ally; refuse, or leave it to the year's end, and the pact is broken
and the ally's head thinks 30 worse of you). A war joined by a pact says so in its sides ("for House Lyle, by your pact", `War.ForAlly`).
A war on one's own partner ends the pact. Houses of the Reach make pacts among themselves the same way (one year in six, two houses
whose heads think +25 of each other), so a war may draw in a third house. A pact shows on both houses' pages, and spies read it.

## Still to come
Stage 2: the Military screen's stance, loadout, style, supply and loyalty controls; the battle brief in the outliner;
supply shading on the map; a dozen situations. Then the Republic's parties, consuls and generals (docs/REPUBLIC.md) and
the wars beyond the Reach (docs/FOREIGN_NATIONS.md).

## New hulls join the fleet in port (2026-12-16)

The persona playtest, round 5: "new hulls sat as squadrons of one beside my fleet". Hulls launched at a yard join the house's fleet
lying there (`RaiseFleetCommand.Receiving`): one in commission before one laid up, then the greatest, never a levy, a hired company
or the Reach's. Where the house's fleet was away, the yard founds a squadron as before, marked `new_squadron:{id}@{system}`; when a
fleet of the house in commission next lies in that system (after the year's jumps, `FleetSystem.GatherNew`), the squadron is folded
into the greatest of them (`MergeFleetsCommand.Fold`, the merge's own work) and the player is told: "The two new hulls at Tessaly
join the Home Fleet, now 9 hulls." A squadron sent elsewhere or laid up is its own, and the mark goes.

## One forecast for the battle (2026-12-16)

The staff's odds on a move (`StaffEstimate.Odds`) count, where the course comes to, the house's other fleets under way to the same
system (`StaffEstimate.Bound`: not away, not laid up), so every fleet bound to one battle reads the same odds: "At Anvil, with the
Second Squadron bound there too: the staff gives you 64 in 100 ...". A fight on the way is still that fleet's alone. And a siege the
house lays is an alert, on the same clock as every screen: "Your siege of Corwin's World: 1 of 3 years spent, falls at the end of
year 9".

## A guard at the seat (2026-12-16)

The persona playtest, round 5: "every enemy capital lay open, its fleets all out at once". A house of the Reach at war with two
fleets or more (not away, not the Reach's, not a levy) keeps one at its seat, the system of its most populous world: the least of
those lying there (`NpcAi.SeatGuard`). It is left out of the menace on the player's seat and of the strike at an enemy's world; a
house with one fleet sails it as before.

## Several fleets to one rally point (2026-12-16)

The move dialog (FleetMove.razor) offers, once a course is chosen, "Send with it": the house's other fleets lying still, in
commission, not a levy or a hired company, whose own order on the same course would be allowed but for the treasury action
(`StaffEstimate.SendWith`). Those chosen sail in the same order ("Send all three"), for one treasury action, however many
sail (one each until 2026-12-24: three fleets were the whole year's actions); the staff's odds where the course comes to count them with it.
The map's order bar offers the same, "Send all three · 84 in 100", with every fleet that could go. The other houses' fleets sail by the
same rule (`NpcAi.SailAll`).

## A war said before it comes (2026-12-16)

The persona playtest, round 5: "the war came out of nowhere". A house of the Reach declares war on you when its head thinks below
−60 of you (sooner on a harder difficulty, `NpcAi.WarAppetite`), it has more hulls in commission than you, you are not spent, and no
truce binds it. Each house at peace with you that keeps that rule now, or would within 15 of that regard, is an alert of the war
kind, a danger, that opens the house: "House Corwin is near to war with you: Lucan Corwin thinks −52 of you, a house goes to war
below −60, and it has 12 hulls to your 4". Past the line it reads "ready for war". A truce that binds past this year keeps it
quiet; one that ends this year does not.

## A sword bought (2026-12-16)

The economic player, round 5: "my only lever was renting a free company and paying tribute ... let a merchant fight with money".
The head of a house at war pays a third house of the Reach to make war on its enemy (`Subsidy`, `BuySwordCommand`). Under each war
on the Military window, the houses at war with that enemy for you are named ("At war with House Corwin for you: House Lyle (by its
pact) and House Voss (for your gold)"), and "Pay a house to make war on them" lists the houses of the Reach at war with neither side
that have a fleet, most hulls first, each with its price and, where it would refuse, why.

A house takes the gold when its head thinks 0 or better of you and less than +25 of the enemy's head, it has a third of the enemy's
hulls in commission or more (as a house in pact joins), and no truce or pact binds it to the enemy. The price is its hulls at 2,500
credits each, never under 10,000, paid into its treasury, and one treasury action. It is then at war with the enemy for you
(`War.ForAlly`, `War.Paid`), and its fleets strike the enemy before any other foe; its head thinks 10 the better of you, and the
enemy's head 15 the worse. The enemy's own pact, if it has one, is called against the house that took the gold. The war is its own:
it ends by its own peace, not by yours.

An enemy weighs the whole side it fights when it weighs a peace (`FleetSystem.SideOf`): your hulls and those of every house at war
with it for you, by a pact or for your gold. A house that would not hear of peace at 9 hulls to your 3 hears it once a house of 6
hulls takes your gold, and says why it will not where it still will not: "20 hulls to the 9 of your house and its allies, twice yours
or more".

## Peace through a friend (2026-12-16)

The economic player, round 5: "buying peace through Senate allies" (the docket was full, and a house that outgunned them would not
hear of peace). Where the enemy will not hear of peace from you, and is not yet worn enough to take its price, the war's peace terms
add one more: "Peace through House Lyle". A house of the Reach at war with neither side, whose head thinks +25 or better of you and
+10 or better of the enemy's head, carries your peace to it (`HousePeace.Mediator`; the one the enemy thinks best of first). It asks
the enemy's hulls in commission at 1,500 credits each, never under 5,000 (`HousePeace.Fee`), paid into its treasury before anything else.
Behind, you pay the tribute the score asks as well; level or ahead, it is a white peace. The envoy costs 1 influence, as every peace
does, and the payments list says the fee first ("You pay House Lyle 12,000 credits for carrying the peace"). With no such house, the
term stands locked and says what it would take.

## Insurance on the ventures (2026-12-16)

The economic player, round 5: "let a merchant fight with money: convoy and insurance plays". Convoys stay out as things of their
own, by the owner's instruction; insurance is in (`Underwriters`, `InsureVenturesCommand`). On the House window's To spend on tab,
the head insures every venture the house holds outright (a company carries its own), each for what it is worth when the policy is
written, for three years. The underwriters of the Exchange ask 2 in the hundred of the sum a year at peace and 8 at war, all of it
paid when the policy is written, and one treasury action; they write none while a world where the house's ventures work is under
siege. When a venture on the policy is sacked as its world falls, they pay what it was insured for at once, and the bill against
the taker is theirs: the house lays none for it before the peace. A venture founded or bought later is not on the policy. The
warning that a war is coming says so where the house's ventures are not insured, while the premium is still the peace rate.
The other houses do not insure. Tests: `VentureTests`, "Insured ventures sacked".


## Rivals that fight back

The price trend of 2026-12-23: "Harrow had 3 hulls and was finished after one battle; most houses have 0 to 2." Measured over thirty years with
a passive player (`praetoria navies`), most of the twenty-six rival houses kept no more than three hulls, one to three wars were fought in a
saga, and the houses sat on coin they could not turn into ships for want of materials. Now (`NpcAi.Arming`):

- **A navy in keeping with its worlds.** A house wants two hulls, two more a world, its rank in hulls, and three more at war
  (`NpcAi.NavyWanted`). Under that, it lays the heaviest hull it can pay for and buys the materials and metals it lacks at the Reach's
  prices, by the player's own commands and from its own treasury. In peace it lays one every other year, out of what it holds above half
  its reserve, and none while helium-3 stands at half again its usual price.
- **It rebuilds.** At war, and for five years after losing half its hulls, it lays two a year and spends the whole treasury on them.
- **Neighbours fall out.** At most every three years, and never with more than three such wars burning, a house of four hulls or more goes to war with one whose
  seat lies within four lanes: for blood owed, for ill will, or, under a grasping head that outguns it by half, for a world it wants. A pact, a treaty or a truce
  prevents it. The player's house is never the one chosen: its wars have causes of their own. None begins during the tutorial.

| Thirty years, one saga a start | Before | After |
|---|---|---|
| Hulls of the greatest house | 6 to 9 | 12 to 14 |
| Hulls of the twelfth house | 1 to 2 | 6 to 9 |
| Wars begun | 1 to 3 | 10 to 17 |
| Worlds that changed hands | 9 to 12 | 6 to 15 |
| Houses in debt | none | none |
| Buildings standing | 99 to 103 | 84 to 100 |

RNG-free. Tested in `tests/RivalNavyTests.cs`.

## The right call sinks something (2026-12-24)

A round won by the better card sinks at least one hull of the side caught out, where the damage on its next hull comes to three tenths of the
hull's weight (`FleetSystem.RightCallSinks`). Until now two right calls in a fight of two hulls against three could leave the other line whole
("guessed right twice, sank nothing"). In large battles the blow sinks more than one hull anyway and nothing changes. It holds for both sides.

## The hunt (2026-12-24)
The price trend's war gamer sent thirteen hulls after five for three years, and each year the five had moved to the next system: "no battle was
fought ... turn wasted. Worst moment." The rivals judge a coming battle and fall back from one they would lose (`NpcAi.FallBack`), which is right,
and the player had no answer to it.

A fleet sent where the house has word of an enemy's fleet (`StaffEstimate.QuarryAt`) goes after it if it has gone: `Fleet.Hunts` keeps the quarry's
id, and through the year (`FleetSystem.HuntOn`, a half-month at a time) the hunter turns for wherever the quarry lies or is bound, until it comes up
with it. The order costs what any order to sail costs, once. The hunt is done when they have fought; it is given up, and said, when the quarry is
no more, the war is over, the tanks are dry, or nobody within two jumps knows where it went. The order bar's button says which it will do ("Hunts it
if it runs"), on by default but where the enemy holds the world itself: there the fleet was sent for the world, and holds. "Hunt The Grey Wake" is
among the choices of what a fleet does when it comes, in the Move dialog. The other houses do not hunt.

## Long battles, and what each ship is for (2026-12-26)
A battle lasts by the hulls in it: three rounds for a skirmish, up to five for two great lines (`JoinedBattle.LengthFor`). `ShipRoles` says what each class is for and `FleetSystem.Lanes` gives each wing its order (come on, draw back, cut across). **Dress the line** is a card for the long ones: a round spent mending what is broken and bringing back the cards that may be played again. The staff's figure is measured by class and length (`ChanceTable`), and `SkyBattleTests` holds it to within 22 points of what the admirals fight it to.

### A battle by itself
"Battles between fleets" on the title page: five written battles (`content/sky/battles.json`, `SkyCatalog`, `SkyStage`), either side, in the same window as the war's, with nothing kept afterwards. `node tools/browser/sky.js [battle] [side]`.

## Ruses of war (2026-12-26)
Things the player devises against a house of the Reach they are at war with, and springs when they choose. `State/Ruse.cs`, `Systems/Ruses.cs` (laying, waiting, being found), `FleetSystem.Ruses.cs` (springing), `Commands/RuseCommands.cs`; the words are in `content/war/ruses.json`.

- **Laid** on the Ruses page of the Military window: which ruse, against whom, on what, and who of the house goes (or a hired hand). An agent and some money; at most two in hand. The next year it is ready, or it has been found out. It keeps for some years, and goes with the war.
- **Ready** is a letter (`ruse_ready_<kind>` in `content/events/ruses.json`): the one who was sent comes back with a complication, and the answer moves the chance that it works and that it is traced (effect `ruse`).
- **Sprung** in the battle window, the landing window, the siege's card or the Ruses page. It cannot be undone. The result is a scene and a line for each thing it did.

| Ruse | What it does |
|---|---|
| Their signal book | for the rest of a battle you know their card, and they cannot read yours |
| A feigned retreat | they press this round, whatever they had planned |
| A friend inside the gate | +25 to a storm's chance, or a garrison a fifth weaker in the landing that waits |
| A fire at the moorings | one to three hulls and 25 readiness of a fleet at rest |
| Forged orders | a fleet sails to its farthest world, and any siege it kept is lifted |
| Somebody else's flag | a convoy robbed, and another house blamed: regard −45, and sometimes war between them |
| Lanterns in the dark | the fleet over your worlds draws off |
| A purse in the night | a hired company goes home |
| A white lamp | an enemy commander taken at a parley. Once in a life; every house thinks 12 worse of you, and legitimacy falls by 8 |

Flags for content: `ruse_ready`, `ruse_ready:<kind>`, `ruse_ended`, `ruse_ended:<kind>`, `ruse_ended:worked|failed|found`, `ruse_ended:known`; on people `ruse_lead`, `ruse_mark` (the enemy's head) and `ruse_blamed`. The same file has six letters that come unasked in a war of the house's own (the keeper of the light, the piano tuner, the ship with a goat, their white lamp, the hospital ship, the grocer). Tests: `RuseTests`; in the page: `node tools/browser/ruses.js war.json` on a save from `warsave --shape storm|sky`.

## The fleet in hand (2026-12-26)

A battle between fleets can be fought ship by ship, in real time, as a landing is (`State/SkyFight.cs`, `Systems/SkySystem.cs`, `SkyCommand.cs`, `FleetSystem.Fight.cs`, `Presentation/SkyFightProse.cs`,
`FleetWindow.razor`, `js/skyfight.js`). It is offered wherever a battle is joined: in the saga, in Conquest and from the title page. The cards of the older battle, and leaving it to your officers, are both still there.

- Ships are picked with the mouse and given a course drawn by hand, or an enemy to go at. Nothing is marked on the field: no lanes, no posts, no rings.
- Where a ship is and which way she faces is what matters. Big ships fire from their sides and are slow to turn; small ones fire ahead. A ship hit from astern is raked. Fires spread. Torpedoes can be turned away from.
- A slowed ship can be grappled and boarded. She is taken, or the boarders are thrown back.
- The ruses of war can be sprung inside it. The ground (a giant's haze, a belt of rocks) shortens guns or stops fire.
- Each side has a will. It goes with ships lost and a flagship hurt, and a side with none left breaks off. What is left afterwards goes back to the war by the same rules as any other battle (`EndFight`).

Tests: `tests/SkyFightTests.cs`. In the browser: `tools/browser/skyfight.js`.

## Blade to blade (2026-12-26)

A duel is fought blow by blow, by the player, with their own character (`State/DuelFight.cs`, `Systems/DuelSystem.cs`, `Presentation/DuelProse.cs`, `DuelWindow.razor`, `js/duel.js`). Two modelled fighters in a painted room.

**How it looks (rebuilt 2026-12-26: "Keep helmets but fix the duels").** No two fighters are dressed alike: three helmets, three shoulders, two skirts, four finishes of plate and three cuts of cape, chosen from who they are, and the second is never given what the first has. Wounds stay on the body that took them, and on the floor. In the yard there are guests who watch; between the lines there are soldiers of both houses, and the ground is the one that the battle is on (`DuelFight.Ground`: city, farm, forge or ice). One who is beaten kneels, or falls and lies there. Nobody asks for quarter on a beat in which nothing touched them.

- Each beat the other gives something away: a shoulder, a foot, a look. It is what they are about to do, or what they would like you to think. How often it can be trusted is said.
- The answer is one of six: cut, thrust, feint, guard, step back, close in. Each shows its chance of touching them and of your being touched. One who is off balance is easy to hit, so make them miss first.
- Blood and breath are on the screen. Wounds stay: a cut sword arm is a slower one. There is ground behind each of them, and then a wall.
- It is fought to three touches (blunted blades), to the first deep wound, or until one yields. Whoever wins may spare the other or not. The player may yield, or have the rest of it fought out for them.

| Where | Against | What hangs on it |
|---|---|---|
| A quarrel (`Systems/DuelCalls.cs`) | one who slighted you, whom you call out; one who thinks ill of you and calls you out, from year 3; the other house in a blood feud | Standing, regard, wounds, and a life |
| The drill hall | one of your own house, once a year | Nothing but practice: they think better of you, you carry less strain, and every second bout makes a better hand, to three points |
| The decks (`Systems/SkyDuel.cs`) | when a ship of yours grapples an enemy, or your flagship is grappled: her captain, or the other commander if she is their flagship | The ship. A commander beaten there is hurt, taken or killed, as their side's will shows. Blood lost is not got back that day: under 40, the marines go alone |
| Between the lines (`Systems/GroundDuel.cs`) | in a ground battle, once: the other captain, if they will come. One who is losing will | Whoever falls takes 24 of their army's will with them. One who will not come loses 6, because everybody saw it |

`FeudSystem.Prowess` is a person's hand with a blade. In Conquest and the written battles a commander's comes from their tactics.

### Kinds of duel (2026-12-27)

There are five, and which one it is stands over the title (`DuelKind`, `Systems/DuelCalls.Kinds.cs`). Each has its own place, its own terms and its own consequences.

| Kind | Where | Terms | What it decides |
|---|---|---|---|
| Training | The drill hall, with one of the house or a friend (regard 20 or more), once a year | Blunted blades, three touches | Practice and goodwill. A friend is easier to read, and says afterwards what you did wrong (`DuelProse.Lesson`, from the beats) |
| Honour | The yard, before guests: a slight, a call, a blood feud | A deep wound, or until one yields | Standing and regard. To kill the head of a house with ships brings that house to war, and the choice says so |
| Battle | The field, or a ship's deck | Until one yields | The other army's will, or the ship |
| Dispute | A circle of chalk on the floor of the court, offered in place of a hearing from the suit's card or the courts window | Over the line, or a deep wound. Three steps behind each; a hard blow or a rush that goes home drives a step | The whole stake of the suit, whatever the law says. No appeal |
| War | Open ground between two ships, against the head of another house | Until one yields | See below |

A war duel comes three ways: another head calls the player out with a fleet behind it (year 4 on, at most every seven years: meet it, send a champion, pay, or have the war); the player calls out a head who thinks ill of them; or the player offers to end a war already begun. Win and spare them, and there is peace: the war ends, or their house swears to ten years without one (`OathUntil`, kept by `DeclareWarCommand` and the war effect). Win and kill them, and it is war, or the war goes on. Lose, and the player's house pays (`Price`). Story wars and wars for the throne are not ended this way.

Now and then two other heads who hate each other meet without the player (`Others`). A death there starts a war between their houses, told as news.

Tests: `DuelKindsTests`, `DuelFightTests`, `DuelCallsTests`, `LedInPersonTests`. In the browser: `duel.js` (its third word is the kind), and `skyfight.js` and `ground.js` each fight one on the way.
