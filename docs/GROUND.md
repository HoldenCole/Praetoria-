# The battle on the ground

The owner, 2026-12-24: "I like how battle from two the old one did it with the map and wars. Ground and space", then "Let's flesh out the command in
the sky then start to work on ground battles". This is stage 2 of docs/CONQUEST.md: one battle for one world, played by itself from the title page
(**Ground battle**), before there is a war round it. It reads nothing of a saga and writes nothing to one.

**This is the fifth version.** The first four were boards: posts, roads between them, rounds. The owner of the third: "Not sure I like how the five grid looks. Should be more fluid than that"; of the fourth: "Better but
there are still set paths and zones. Look like league of legends or some turn based hack and slash. I don't like that. The environment looks better." So there are no posts, roads, zones, rounds or rings any more, and none should come back.
Nothing on the field is worth points. The front is wherever the men are.

## The field
Four kinds of ground (`content/ground/grounds.json`, written by `tools/art/sets/fields.py` from the models themselves; `GroundField.cs`). A house, a tank or a ridge of ice **stops a man and hides what is behind it**. Woods, hedges, rubble and
low walls let a man through and **shelter** him. A company finds its own way round what stands between (`GroundField.Way`). `places` in `ground.json` are what the people there call parts of it, so that a line can say "near the seed tower"; they have no edge and no use.

## Time
`GroundSystem.Tick` is a tenth of a second for everybody at once. The same seed and the same orders give the same battle. It may be stopped at any moment, and orders given while it is.

| Company | shoots | pace | |
|---|---|---|---|
| line | 46, best standing still | 5.6 | on the move, three shots in ten |
| assault companies | 27, and hardest close to | 8.2 | nearly as good on the move; less helped by cover |
| guns | 125, a shell every five or six seconds | 3.6 | only standing, only at what they can see; helpless close to |

(A house is about twelve across.)

- **Where it comes from matters most.** Shot at from the side a company loses 1.35 as many, from behind 1.8, and its spirit goes nearly twice as fast. A company faces whoever it is shooting at, so one that is pinned in front can be taken in the flank by another.
- **Cover** stops up to six shots in ten, less for those on the move, and men behind something bear more.
- **Spirit** goes with men lost, and when those beside them run. At nothing a company breaks and runs for its own end. Left alone it may rally; under 28 men, or the third time, it will not be back.
- **The captain** rides where they are sent. Companies near them shoot and bear more, and get their breath sooner. They can be hit, or caught alone and taken. Each point of tactics is a little in the shooting and the bearing of the whole side.
- **The sky**, for a side that holds it: one strike on any point of the ground, four seconds after it is asked for, on whoever is there.
- **Will** begins at 100 and goes with every man (8.5 for a hundred), every company that breaks (3) or is lost (5), and the captain (10). On the ice the cold takes 3.5 a minute from both.

The attacker wins by standing **fifteen seconds at the citadel's gate** with nobody near to stop it, or when the other side's will is gone. After eight minutes it is dark, and the defender has held.

## The other captain
`GroundCommand.cs`. They see what the player sees, give only the orders the player can give, and think every three to five seconds, sooner with more tactics. An attacker sets the guns where they can see most, and either gathers on the side where the fewest are and
goes in together, or goes straight in with everybody; the assault companies wait until somebody has the enemy's attention. A defender draws up behind what there is, sends help where it is going worst, shifts across to meet a march round, goes for a flank that is
offered, and thinks of the gate before everything. Both take a company out before it breaks, if they are good enough to see it.

## What is shown
`GroundWindow.razor` has what is round the field, and runs the clock; `js/ground.js` draws the field (WebGL for the painting and the men, a canvas over it for shot, smoke, flags and ways) and takes the orders. Every man is drawn by himself, walks to his own place in the
company and falls where he falls, and the fallen stay. `field-<world>-front.png` says how near everything in the painting is, so men go behind houses.
- **Drag** from a company to draw its way by hand; or pick (press, box, card, E for all) and press the ground, an enemy, or use the right button. Shift adds a leg. H holds, C is the captain, Space stops time, 1 2 3 set its pace, the wheel comes nearer, W A S D look about.
- The word at the pointer says what matters there: "Good cover", "you are on their flank", "close to breaking".
- Each flag has two bars: men and spirit. Lines are told for a company that breaks, rallies, is caught in the flank or is lost, for a captain, the sky and the gate; they fade. A captain says a line now and then (`voice` in the content; nothing twice). The end names
  what turned it, the company that did best, and what became of both captains.
- Its sounds are made in `js/sound.js` (`ground`), left or right as they fall.

## The battles
In `content/ground/ground.json`, from our own past (docs/LORE.md) with new places and people: The Yard at Anvil's Rest, The Granaries at Low Terrace, The Cold Dock, The Road to the Senate.
`chance` is the attacker's as measured between the two written captains, and `GroundTests` fails if it is more than eleven off.

## What was measured (`GroundTests`, between captains who think)
- The four battles: the attacker wins about 54, 50, 54 and 35 in 100, in four to five minutes. A third or so end at the gate, a third with the attacker's will gone, and between one in ten and three in ten at dark.
- Habits lose. Low Terrace and the Senate road together, where the written attacker wins 38: everybody straight for the gate, 8; each at whoever is nearest, 31 (42 against 44 on the open farmland, 20 against 33 in the city). A defender who
  gives no orders loses 78 times in 100, and one who rushes out 71.
- Tactics 9 on 2: 55. Tactics 2 on 9: 18.
- In a battle about four companies break and rally or not, six or seven are lost for good, and one captain in two falls.

# What was said of the versions before

## What four players said of the first version (2026-12-25)
Agents playing as a newcomer, a grand-strategy player, a war gamer and a Battlefront player fought 13 battles through the browser with a mouse, and won 6. Fun out of ten, first battle to last: 6 to 5, 6 to 7, 7 to 8,
7 to 7.5. All would play one more; none wanted a war of twenty.
- **Keep:** press a company, then a post; the arrow and the chance changing at once; both sides moving together; the names; the line that names the round which decided it.
- **Changed since:** the dead lay over the living and took the mouse (all four met it); the result was written before the fight was seen; the end was a line of text; every world had the same roads; the citadel did
  nothing; the captains had no words and no fate; the reasons for will were not given; chances were too steep; the cross left the battle without asking; Escape did nothing.
- **Not yet:** companies do not carry their names to another battle (that is the war's).

## What two of them said of the second version (the same day)
New agents, a newcomer and a grand-strategy player, fought seven battles and won two. Fun, first battle to last: 8 to 8 (it was 6 to 5) and 6 to 8 (it was 6 to 7). Both would start another at once; both would play a whole war **if captains
and companies carried over from battle to battle**, and not otherwise. What they would come back for is what the end says of the captains. The four worlds played differently, mostly by their roads; the city was the best.
- **Changed since (the third version):** the signs were not honest (see above); a dead garrison "threw back" the living; a captain got away by a road that was not there; at nought to nought the attacker had lost however little it fell short; the arrow
  lay over the chance; the report cut off its own worst news; a captain's fall was one flat line; a defender had no odds to go by, and was not told how a battle is won; guns could not be told to cover a post.

## The ground itself (the fourth version)
The owner, 2026-12-25: "Not sure I like how the five grid looks. Should be more fluid than that." Five ovals in the same places on every world read as a board. So:
- each world has its own number and placing of posts, on open ground of no fixed shape, with roads that bend;
- the rings are gone. A **front line** (`GroundFront.cs`) runs between the two sides, with each side's light on its own ground; it is worked out from who holds what, and moves over about a second when a post changes hands;
- arrows and the roads lit for a company follow the bends, and those who meet fight where the road is halfway;
- the citadel's banners are dyed in the colour of whoever holds it (the paintings hang them in one place on every world);
- companies stand in a line that leans to face the enemy, not in a square row.
The staff's own captains fighting each other (240 battles each) win for the attacker: Anvil's Rest 58, Cold Dock 61, the Senate road 51, Low Terrace 53 in 100. Anvil's Rest gained a sixth company for the attacker, who won 25 in 100 there without it, and four in five of its battles still go on until dark.

## A landing in the war (2026-12-26)
In the saga a siege of the player's that is ordered to storm, or an enemy storm of a world of theirs, becomes a landing (`State/Landing.cs`, `FleetSystem.Landing.cs`) that waits for the player until the year ends: lead it on the ground in this window, or leave it to whoever is ashore, who fight it by the staff's odds. Nobody has to fight one: a landing left alone is settled at the year's end, and the setting for battles by hand turns them off. Words: `content/ground/landings.json`. `node tools/browser/landing.js war.json [--leave]`.

## Next
Played by the owner first: *stop here if it is not fun* (docs/CONQUEST.md). Then the war round it: what a fleet carries down, what a won sky is worth, a company that wins twice keeping its
name from world to world. In a saga, "storm" at a siege.
