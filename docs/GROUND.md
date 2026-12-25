# The battle on the ground

The owner, 2026-12-24: "I like how battle from two the old one did it with the map and wars. Ground and space", then "Let's flesh out the command in
the sky then start to work on ground battles". This is stage 2 of docs/CONQUEST.md: one battle for one world, played by itself from the title page
(**Ground battle**), before there is a war round it. It is commanded from above, by orders. It reads nothing of a saga and writes nothing to one.

## The field
Every world has its own ground (`src/Core/Systems/GroundMaps.cs`): a city seven posts and eleven roads, a forge six and seven, a farm seven and nine, the ice five and six. Post 0 is the **landing field** and the last two stand
**before the citadel**. `tools/art/sets/fields.py` draws the same places and prints their numbers: change both together (its landing field prints at 87.5; the game puts it at 84.5, clear of the footer). The attacker begins on the landing field. The defender has a
company at each post beside it and the rest before the citadel, dug in. A post has room for three companies of a side to be sent to (the landing field is where all of the attacker's begin).

## A round
Each side orders **three** companies (four for a captain with six or more in tactics, two once the captain has been struck down or taken), unseen by the other, and may move its captain
to any post it holds. A company with no order holds. Then, in this order (`GroundSystem.Play`):

1. **The sky.** The side that holds it may once strike a post: about 16 men of every company there, and their works are gone.
2. **On the road.** Companies who set out along one road from its two ends meet on it. The weaker body goes home, and the other walks on.
3. **They walk.**
4. **The guns** fire on whoever now stands at the post they are laid on (24 men, more for a crowd), unless an enemy has come to their own. They go on striking it until told otherwise, or until nobody is there; guns that could not fire say why.
5. **The fights**, at each post with both sides in it. Each side's worth is its men × its kind × what helps it × a die from 0.7 to 1.3. Each loses 0.34 of
   the other's worth in men. The side with the less leaves: back the way it came, or to a post of its own beside this one. With no such road it lays down its arms. The landing field always has room for those who fall back on it. If one side has nobody left standing, the other has the post, whatever the dice said.
6. **Who holds what.** A post belongs to the last side that stood in it alone. A captain left alone at a post that falls is taken one time in two, and otherwise gets away to a post of their own beside it; with no such post, they are taken.
7. **Will.**

| Company | coming on | standing | |
|---|---|---|---|
| line | 1.0 | 1.7 | holds |
| assault | 1.45 | 1.0 | takes |
| guns | 0.35 | 0.45 | strike the post beside theirs |

What helps: **dug in** (stood still the round before) ×1.2; coming **by two roads** at once ×1.2; the **captain** there ×1.15, who may be struck down (0.3
if the fight is lost, 0.06 if it is won); 4.5 in 100 for each point of tactics over the other captain.

**Will** begins at 100. A side loses 9 for a hundred men, 5 for a company gone, 8 for its captain, and each round **for every post the other holds beyond half of them** (12 shared by that half: 4 a post in a city or on a farm or a forge, 6 on the ice). At nothing it
gives way. **An attacker who holds both posts before the citadel has it**, whatever the will. After the seventh round it is dark, and the side with the more will has the field (the defender, if they are even). If both give way in the same round, the one that went the less far below nothing holds out with a will of 1.

**The world:** on a forge world works stand better (×1.12) and guns do less (×0.8); on a farm there is little cover (×0.9) and guns do more (×1.25); on ice both sides lose 4 will a
round; in a city works stand a little better (×1.05).

## The other captain
`TheirPlan` thinks of 5 plans and two more for each point of tactics, plays each out against seven that the player might give, and takes the one that stands best.
It sees no more than the player does, and the player's orders are not shown to it. The same battle asked twice gives the same plan. The **signs** over their posts ("Looks ready to leave, 8 in 10") come
from that plan, and are true 85 times in 100. What is shown is not that but what the sign is worth: the chance that somebody leaves the post, given how often that side leaves a post at all. It is shown over every
post the player attacks, sign or no sign, and `GroundTests` holds it to what happens. (Until 2026-12-25 it said "8 in 10" where the truth was 58 in 100 against a defender, and said nothing over posts that emptied one time in four.)

## What is shown
`GroundWindow.razor`, `css/win/ground.css`. Press a company, then a post; a move is an arrow in the side's colour and a strike a dashed arc. Over a post that is attacked stands the **chance** of taking it if
they stay as they are (`OddsAt`, by the same sum as the fight), with how likely they are to move. Over a post of one's own that may be attacked stands the chance of **holding** it against the most that could come (`HoldAt`), when that is under 90. The round is then shown thing by thing, with a line for each (`GroundProse`), and can be skipped: first the thing itself (the shells, the
firing between the rows, those who meet standing on the road), then what came of it. When a captain falls the battle stops for their last words, and the report puts those lost at its top. A captain may say one line after a round (`voice` in the content; none is said twice). The end says
which round turned it, who did best, and what became of both captains. Leaving in the middle asks first. The pictures are ours: `tools/art/sets/fields.py` (four worlds, each with its own places) and
`companies.py` (three kinds, three strengths, two ways of facing, with a mask for the colour).

## The battles
In `content/ground/ground.json`, from our own past (docs/LORE.md) with new places and people: The Yard at Anvil's Rest, The Granaries at Low Terrace, The Cold Dock, The Road to the Senate.
`chance` is the attacker's as measured between two good captains, and `GroundTests` fails if it is more than ten off.

## What was measured (`GroundTests`, between captains who plan)
- The four battles: the attacker wins 55, 53, 49 and 55 in 100, in six to seven rounds. How they end differs with the world: the road to the Senate by the citadel one time in four, the yard by the dark
  one time in two, the dock nearly always by will.
- Six against seven, alike in skill: 39 with nobody holding the sky, 53 with it. The sky is worth about a company.
- Tactics 8 on 2: 55. Tactics 2 on 8: 4 (both without the sky, against 38 between equals).
- Fixed habits lose: everyone at the left, 25; through the middle, 1; a defender who only holds is beaten every time, and one who rushes the field 85 times in 100.
- The rules' first numbers gave the attacker 96 with the sky and 58 without; its strike was more than halved.

## What four players said of the first version (2026-12-25)
Agents playing as a newcomer, a grand-strategy player, a war gamer and a Battlefront player fought 13 battles through the browser with a mouse, and won 6. Fun out of ten, first battle to last: 6 to 5, 6 to 7, 7 to 8,
7 to 7.5. All would play one more; none wanted a war of twenty.
- **Keep:** press a company, then a post; the arrow and the chance changing at once; both sides moving together; the names; the line that names the round which decided it.
- **Changed since:** the dead lay over the living and took the mouse (all four met it); the result was written before the fight was seen; the end was a line of text; every world had the same roads; the citadel did
  nothing; the captains had no words and no fate; the reasons for will were not given; chances were too steep; the cross left the battle without asking; Escape did nothing.
- **Not yet:** the ground has no sounds of its own; companies do not carry their names to another battle (that is the war's).

## What two of them said of the second version (the same day)
New agents, a newcomer and a grand-strategy player, fought seven battles and won two. Fun, first battle to last: 8 to 8 (it was 6 to 5) and 6 to 8 (it was 6 to 7). Both would start another at once; both would play a whole war **if captains
and companies carried over from battle to battle**, and not otherwise. What they would come back for is what the end says of the captains. The four worlds played differently, mostly by their roads; the city was the best.
- **Changed since (the third version):** the signs were not honest (see above); a dead garrison "threw back" the living; a captain got away by a road that was not there; at nought to nought the attacker had lost however little it fell short; the arrow
  lay over the chance; the report cut off its own worst news; a captain's fall was one flat line; a defender had no odds to go by, and was not told how a battle is won; guns could not be told to cover a post.
- **Not yet:** the opening is always the same (two assault companies and the guns at one near post); the other captain still feeds worn companies into a full post now and then.

## The ground itself (the fourth version)
The owner, 2026-12-25: "Not sure I like how the five grid looks. Should be more fluid than that." Five ovals in the same places on every world read as a board. So:
- each world has its own number and placing of posts, on open ground of no fixed shape, with roads that bend;
- the rings are gone. A **front line** (`GroundFront.cs`) runs between the two sides, with each side's light on its own ground; it is worked out from who holds what, and moves over about a second when a post changes hands;
- arrows and the roads lit for a company follow the bends, and those who meet fight where the road is halfway;
- the citadel's banners are dyed in the colour of whoever holds it (the paintings hang them in one place on every world);
- companies stand in a line that leans to face the enemy, not in a square row.
The staff's own captains fighting each other (240 battles each) win for the attacker: Anvil's Rest 58, Cold Dock 61, the Senate road 51, Low Terrace 53 in 100. Anvil's Rest gained a sixth company for the attacker, who won 25 in 100 there without it, and four in five of its battles still go on until dark.

## Next
Played by the owner first: *stop here if it is not fun* (docs/CONQUEST.md). Then the war round it: what a fleet carries down, what a won sky is worth, a company that wins twice keeping its
name from world to world. In a saga, "storm" at a siege.
