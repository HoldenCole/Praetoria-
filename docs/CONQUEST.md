# Conquest: a war by itself (one war at a time is built; war after war is a plan)

The owner, 2026-12-24: "Look at the first citizen conquest mode and see what we could plan for that."
Read from First Citizen's `docs/CONQUEST.md`, `src/engine/conquest` and `src/data/conquest`, and from its built game: the menu, one
war's map, its levy page, the maker of wars, war after war, and one great battle's opening. No war was played to its end.

The owner, the same day, on this plan: "I like how battle from two the old one did it with the map and wars. Ground and space. We can do that kind of.
That was the original inspiration." Read as Star Wars Battlefront II (2005) and its Galactic Conquest: a turn-based map of planets, one fleet moved
a turn, a battle in space when fleets meet and a battle on the ground for the planet, credits spent between battles on bonuses for the next one.
(Web pages on it gave only the outline; how it plays beyond that is from memory.) So the shape of the war comes from there, and the turn, the enemy
and war after war from First Citizen.

## What is built (2026-12-25)

**Conquest** on the title page: two wars, each from either side, about an hour each. The content is `content/conquest/*.json`, one file a war, and a war needs no code of its
own unless its rule is new. `State/ConquestWar.cs` is the war, `Systems/ConquestSystem.cs` the rules, `ConquestMind.cs` the enemy, `SkyStage.cs` the small world a battle in
the sky is fought in, `Presentation/ConquestProse.cs` the telling; the screen is `ConquestWindow.razor`, `js/conquest.js` and `css/win/conquest.css`.

- **A season**: one move of one fleet by one lane, any buying, then the other side. Worlds a picked fleet can reach show the odds.
- **A world** with a fleet over it is fought for in the sky, then on the ground. Either is fought by hand in the windows the game has, or left to the admiral or the captain.
  An enemy fleet does not wait for a fight it has 15 in 100 of winning or less, unless it is cornered; a garrison goes out of a world at 7 in 100 or less. The player's own fleet, and
  a garrison of two companies or more, never leave unless they are told to: the sheet has a button for it.
- **A move can be taken back** until the season is ended or a shot is fired, with anything bought since. The dice are part of the war, so nothing is learned by trying twice.
- **A seat** ends the war. Where a war has no prize to be taken first, nobody can land on a seat before two of the worlds beside it are theirs.
- **Six painted fields, more worlds.** A second world of a kind has its field the other way about, and the places on it have the names its own people use (`mirror`, `places`).
- **Supply** comes from worlds joined to the seat. It buys ships (eight to a fleet), companies (six), and one of each advantage for the next battle: torpedoes, boarders, a strike
  from orbit, surgeons.
- **People carry over.** Admirals and captains are hurt, killed or taken and others step up; companies keep their losses, their victories and the places on their flags; ships
  keep their battles, and the ones that boarders take join the winner. Commanders who have met before are said to have. The last page also has the three who did most against you. The last page says what became of each.
- **Anvil's Rest**: Harrow must hold the yard when the twelfth season ends, or take Greywater; Voss the reverse. The yard launches a frigate every third season for its holder.
- **The Crown Comes Back**: the Crown must take Aurelia Prime or hold nine of twelve worlds at once in fourteen seasons. Its engines strike a ship from its largest fleet every third season.

Measured (`tests/ConquestTests.cs`, wars fought by the enemy's own mind on both sides): the first side wins 44 in 100 of Anvil's Rest and 46 of the Crown; 63 and 57 in 100 of the
battles are between 30 and 70; there are about 8 and 6 battles in a war. Sitting still loses. Rushing the prize does no better than thinking. The staff's odds on the ground are what happens.
`validate_praetoria.py` checks a war's file: lanes that join, seats held, fleets at home, captains with lines, no name used twice.

The staff's table of odds in the sky is written down in `FleetSystem.ChanceTable`; working it out held a browser for 3.5 seconds at the first battle. A test says when it must be written down again.

## What First Citizen has

Conquest stands on the title page beside the life. It has its own rules and its own save, and a life never reads it.

- **Ten wars** on maps of about a dozen to sixteen places, each played from either side in about 24 turns. One line says how to win: "Hold
  11 of the 16 places, with Carthage, on turn 7 or later."
- **One rule of its own for each war.** Hannibal's: "Each of his victories there turns a town."
- **A small turn.** March one place, meet what is there, buy from one page, end the turn. One coin (silver), five kinds of men, at most
  four armies of eight bands.
- **An enemy with a plan.** He draws one of seven ways to win, drops it when it fails, and plays by the player's rules. His next move is
  not shown.
- **Sixteen great battles** alone, from either side, with what really happened and the staff's odds.
- **War after war.** One commander goes from war to war, takes a trait and a spoil after each, and the first defeat ends the road.
- **A war of your own**, dealt by dice or set by hand, with a code of eleven letters to send to a friend.
- **A teaching war** (six places, a quarter of an hour), **Practice**, and two players on one screen or by letter.

Its best ideas: a whole war in one sitting; an aim that fits on one line; the odds written on the map; and an account after each battle of which
turn won or lost it.

## Why Praetoria wants one

The war gamer pays $28 and refunds 15 in 100, and the casual buyer pays $26 (docs/PRICE.md, 24 December). A saga reaches its first good battle
after years of reports. A war by itself reaches it in minutes and ends the same evening. What it is worth in dollars is not known until a price
round is run on it.

## What ours would be

**Conquest** on the title page: a war for a stretch of the Reach, 45 to 60 minutes, with no reports and no Senate business. **Every world is won twice:
first the sky, then the ground.**

### The map
Ten to twelve systems joined by lanes, fewer than First Citizen's, because a world may take two battles. **Gates** are what First Citizen's map has no match for: a gate is the only way between two halves of a
map, and whoever holds it chooses where the war is fought. Three kinds of place: an open world, which falls to whoever arrives; a fortress, which
must be stormed or starved; a seat, whose fall can end the war.

### The turn
A season a turn, sixteen to twenty-four turns.
1. **Move one fleet**, one lane. One move a turn makes it a choice, and keeps a turn short. A lane into a fight shows the odds.
2. **The sky.** An enemy fleet there is fought in the battle window the game has, or left to the admiral.
3. **The ground.** With the sky won, land the companies the fleet carries. An open world with nobody on it falls at once.
4. **Spend** one coin, **supply**, on one page: hulls, companies, a captain, works at a world, and one **advantage** for the next battle.
5. **End the turn**, and watch the other side move by the same rules.

A fleet carries both hulls and companies, up to a cap for the two together. More companies means fewer guns in the sky: that is the main choice of the
levy page. Each world held pays supply, and some give more: a yard, a barracks, a fuel depot.

A fleet cut off from its seat by an enemy at a gate gets no supply and wears away. That one rule makes the gates matter.

### The ground
New to the game: a siege in a saga today is one roll. It is commanded from above, by orders, like the battle in space. It is not a shooter.

(Built, and no longer a board of posts: the owner did not like "set paths and zones". docs/GROUND.md says how it is.)

- **Open ground**, painted, with houses, woods and ridges that stop a man, hide him or shelter him. Companies go wherever they are sent.
- **Running time**, which can be stopped to give orders. Three kinds of company: **line** holds and shoots far, **assault companies** are quick and deadly close to,
  **guns** shell whoever they can see. A company shot at from the side or behind breaks far sooner.
- **Will.** Each side has a number that falls with men, companies and captains lost. At nothing, it gives way. The attacker also wins at the citadel's gate, and the defender at dark.
- **The sky matters below.** Who holds it may strike once from orbit, and chooses where to land. If a relief fleet wins the sky back, the
  companies on the ground are cut off.
- **The world matters.** A forge world is halls and tanks, a farm world is open, an ice world wears down both sides.
- **People.** A captain leads each side, may be wounded or taken, and a company that has won twice earns a name.

### The wars
From our own past (docs/LORE.md), each playable from both sides:

| War | Sides | The rule of its own |
|---|---|---|
| **Anvil's Rest** (the teaching war, six systems) | Voss and Harrow: the war the courts fought instead | The yard at Anvil's Rest builds a hull a turn for whoever holds it |
| **The Crown Comes Back** (about 400 years ago) | The Senate's houses and the Crown | The Crown's fleet is the greater, but its engines strike a ship from the lists every third turn |
| **The Quarrel of the Ships** (about 1,000 years ago) | The Keel's people and the Tally's | The other ships' people join whoever holds a gate beside them |
| **The General Comes Home** | A general of House Aurelian and the Senate | Each world he takes without a shot brings a senator over |
| **The Gate at the Anvils** | The Reach and the Concord | One gate; whoever attacks through it fights without a reserve |
| **A State of Their Own** | A province that has left the Republic, and the Republic | The Senate votes the Republic's supply each year, and tires |

The past gives these wars their sides and their causes. The battles, commanders and most places would be new writing.

### War after war
One commander with a face, a ship with a name and a history, and the crew they bring. After each war: one trait, one of three spoils, and a choice
of two wars. The first defeat ends it, and the road's Chronicle is written. We already have what makes this good: faces, ship lives, captains, the
people of the line, and the Chronicle.

### Later
Single battles from either side; a war of your own with a code; two players on one screen.

## What we have and what we lack

| Piece | State |
|---|---|
| The battle: rounds, cards, reserve, target, ground, the read, the staff's odds, the film | Built. The window asks the saga for few things, so a war can hand it a small world of two houses and their fleets |
| Allies in the line; wrecks sold; captains; ship lives | Built |
| Sieges | Built for a saga, in years, as a roll. No use here |
| The ground battle: open ground, companies, orders, will, its picture | Built (docs/GROUND.md). The rendered buildings and figures of the event scenes give it parts to start from |
| The laid-out map: shapes, gates, territory colours | Built for a galaxy. A war needs a small map of its own, drawn with the same parts |
| An enemy who plays to win a small war | The saga's houses think a year at a time and have other business. Built (`ConquestMind.cs`) |
| The war's own state, turn, save, title page entry and end page | Built |

## What could go wrong

- **Battles decided before they begin.** Buyers said battles were nearly always 99 or 1. At even hulls the weaker side has 50 in 100, at three to two
  19, at two to one 7. In a saga that is a fact of life; in a war mode it is the whole game. Fleet sizes must be capped (First Citizen's cap is eight
  bands) and the odds the player meets must be measured: at least half of a war's battles between 30 and 70.
- **One trick that always wins.** First Citizen plays fixed habits against its enemy in its tests, and fails them when a habit beats the shown odds by
  about fifteen points. Ours needs the same test from the first day.
- **The ground battle is a second battle game.** It has to be good by itself, and a war with two fights for each world can drag. Either can be left to
  its commander, and small ones should take two minutes.
- **Its likeness.** The idea of a map with battles in the sky and on the ground is free to use. Names, ships, looks and words of Star Wars are not, and
  nothing in ours should look like them.
- **Its size.** Conquest there is a game of its own, with dozens of rule files. Ours must be good with one war before it has six.
- **It takes time from the saga**, which is what the grand strategy buyer ($41) and the story buyer ($31) pay for.

## The order of work

The owner set the order on 2026-12-24: "Let's flesh out the command in the sky then start to work on ground battles".

1. **The space battle grows.** Built: three wings with orders, signs, a flagship to place, and "which round won it" (docs/MILITARY.md, "The wings").
2. **The ground battle alone.** Built, for the owner to play (docs/GROUND.md; **Ground battle** on the title page). One world, open ground, an enemy, running time. It is the new idea and the largest risk, playable from the title page
   as a single battle. *Stop here if it is not fun.*
3. **One war.** Built, with *The Crown Comes Back* after it (see "What is built"). The map, the turn, supply and gates, the enemy on the map, sky then ground, and the teaching war. Then *The Crown Comes Back* from both
   sides. Measured: how often each side wins, the spread of odds, fixed habits, how long a war takes.
4. **The saga gets the ground battle:** "storm" at a siege can be fought by hand.
5. **War after war**, then the other four wars with three levels, then a war of your own with a code.

A price round with the same four buyers follows stage 3 and stage 5. If the war gamer and the casual buyer do not move after stage 3, the rest waits.

## What is not taken over

First Citizen's words, pictures, names, places and look stay there. Its bands of men, elephants and silver become hulls, captains and supply, and its
map becomes lanes and gates. Money and business in the saga do not touch a war, and a war's result does not enter a saga.
