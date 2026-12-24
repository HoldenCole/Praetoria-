# The tutorial: Learn to play

Built 2026-12-11 for the owner's "What we really need and what we're gonna need is a real tutorial." A guided first saga on the real
screens, in the way of the grand-strategy games: a coach on the map says one thing at a time, what to do and why, rings the very control,
and waits while the player does it. It never stops the game. The Academy (docs/ACADEMY.md) stays the year apart for a cadet, the primer
stays the handbook, and the first years' list stays the light guidance of a first ordinary saga; this is the course a newcomer is pointed
at first.

Rewritten 2026-12-23 ("Let's flush out the tutorial now"): five years with one affair running through them, answers the steward speaks
to and the later years remember, and the systems the first version left out (the roads and gates, the council, the vote against you, a law
of your own, gifts).

## The way in

**Learn to play** on the title (`CreationScreen.razor`, `[data-title-tutorial]`). In a browser that holds no saga (no autosave, no kept
save) it stands first in the menu and lit, with "New here? Start with this: a guided first saga" under it; otherwise it stands after New
saga, unlit, and asks first when a running saga would be replaced, as Begin the saga does. It begins the tutorial's own saga
(`GameClient.StartTutorial`): the start and seed in `content/tutorial/tutorial.json` (The Old Lion, seed 1717), the start's own character,
difficulty, autonomy and crises at their middle, money at Standard, the small map in the shape the content names (a ring, so that the
house's seat always lies on the Great Road beside a gate), and Continue (a sworn house takes up the banner should
the line end). The battles of the tutorial's saga are fought by hand whatever Options says, so its battle can be taught.

## The coach

`Coach.razor`, `css/win/coach.css`, fed by `GameClient.Coach()` (Core's `TutorialProjection.Build`). It stands in the aim's place
(docs/GOALS.md; docs/VISUAL_SYSTEM.md 3.11): the plate at the top left of the free map, on the map and beside a docked window alike, while
the aim waits for the tutorial to end.

- **The mentor.** Oswin Hesketh, steward of the household, 74: his painted portrait (drawn from the house's own ancestry), his name and
  post, and the kicker "Part 2 of 5 · step 6 of 11". He speaks each step, in the game's voice (docs/WRITING.md), briefly and in character.
- **The parts.** Five, a year each: taking stock, names and votes, the lanes, the battle, the reckoning. A row of diamonds, one for each
  step of the part, those behind filled, the one now lit, the part's name beside them.
- **The step.** Its title in Grenze, what the steward says in Alegreya, and the one thing to do on a band with a brass diamond. When the
  step is done the band turns green with a tick and "Done". Where the steward has a word for how it was done (`after`), it takes the place
  of what he said, and the coach waits for Next; where he has none, the coach goes on by itself a moment later. A step found done already
  ("Done already") waits for Next.
- **The controls.** Back (to the step before), Show me (the window opens where the step is done and guide.js's pulsing ring lights the
  control, as the first years' Show me does), Skip (on without it, counted as skipped), Next (gold once the step is read or done; Finish
  on the last). The chevron folds the plate to a strip of the face, the step and its title, and the strip opens it again; the close quits
  the tutorial, asked first. Nothing of this stops the game: the map, the windows, End Year and every key work as ever.
- **The held ring.** While a step waits, `praetoriaGuide.coach(selectors)` (js/guide.js) holds a steady ring, slower and quieter than
  Show me's pulse, on the control it waits on. The step's ring is a path in order (the rail socket, the tab, the control); of those on the
  screen the last is ringed, so the player is led from the rail to the tab to the button without a word. A part of the path behind a
  panel of the shell (a fleet's token on the map behind a docked window) is not on the screen for this. A control low in a window is
  scrolled into view once. A world on the map is ringed at its star, a small circle round the point its pin stands on (the pin has no
  size, and the world's name may have given way to another's). One off the screen, under a panel (the coach's own plate, the fleet's
  order bar, a docked panel, the console) or at a panel's very edge is brought into the open without being picked, once the panels have
  stood still: to the open place nearest it with room round it for the ring and its name, measured on the screen as it then stands
  (`praetoriaSpace.nudge`, js/space.js, which says where the world came to, so where the Reach's edge holds the pan back the next place
  is tried; the coach's pan may open a little more empty space past the edge than a drag). Where nothing of a path is on the screen, the world the path names is brought in (the fleet's, with the map looking elsewhere).
  A row of the outliner scrolled out of its list is scrolled to.
  It is brought again each time the panels
  move and stand still again (the coach opening out as a panel closes, the fleet's bar going to its place). The ring waits under a box,
  unless what it rings is in that box (the event window's answers, the year in brief's close, the battle's cards). It is not put out by
  a press, Escape or time; it changes with the step and goes when it is done.
- **Inside a box.** While the step is done in the event window, the year in brief or the battle window, the steward's word stands in that
  box (`CoachHint.razor`, `[data-coach-hint]`), a line under his small portrait, since the plate on the map is under the box. The battle's
  own question (the row in the list that opens it) carries the battle step's word too, and the ring stands on its Fight it yourself. On a
  short screen the word in the event window closes up to one line, his name and the word, so the report keeps room for its own.
- **The closing card.** The last step done, a box that tells the five years back as they were played (`summary.story`: what was done for the
  haulers' families, the battle, the box, the hand, the vote), then: "You know enough to play", what he says, the steps done and skipped, five aims for the
  saga (the heir settled, the balance above nought, the pools spent, the fleet ready and the lanes clear, Legitimacy raised), his
  signature, and Play on, which ends the tutorial for good: the aim takes the plate's place.

### Where it stands on a small screen

On the map the plate is 24rem wide. Beside a docked window (or the map's system panel) the free map between the window and the outliner is
narrower: at 1920 by 1080 it holds the plate as it is; where it is narrower than the plate (1280 by 720), the coach takes the outliner's
column as well and the outliner steps aside until the coach is folded or the window closed (`coach-tight` on `<html>`, set by
`js/shell.js`'s layout, which measures the window and the outliner). A step whose control is in the outliner (the report, the fleet, the
battle) begins its ring's path with the window's close and the map panel's close, so while the outliner is aside the ring stands on the
close, and once the window is shut it goes on to the row in the outliner. Beside the map's own panel of a system with a fleet picked
(the odds and the send), the map is the work: the coach closes up to a strip of its face, the step, its title and the thing to do
(`coach-squeeze`; once the step is done and he has a word for it, he opens out again), and where that free map is only a column (1280 by 720) the fleet's bar takes the outliner's column as well, the
outliner stepping aside, and keeps above the console and End Year (`--ob-max`): its words scroll inside it and its orders stay in view,
so the Send plate is never under End Year or off the screen. Closing the panel opens the coach in full again and brings the outliner
back. The odds step's ring path begins with that panel's close: where the world to click will not come clear beside the panel, the ring
stands on the close, and once the panel is shut the world is brought into the open map. The plate's foot is kept above the console there, and above the
screen's foot everywhere (`--coach-max`). On the map the picked fleet's order bar stands beside the coach, not under it, so the steward's
words and the odds are read together. `tools/browser/tutorial.js` checks at 1280 by 720 and 1920 by 1080 that the plate is whole on the
screen, does not scroll, and lies over nothing of the shell.

## The steps

40, in content (`steps` in `content/tutorial/tutorial.json`). Each has an id, its part, a title, what the steward says (`say`,
75 words at most), the one thing to do (`do`), what finishes it (`done`), where Show me goes (`show`), the ring's path (`ring`), and, for a
step done in a box, which box (`in`: event, brief, battle) and the steward's word there (`hint`). A step may also have `after` (his word once it is
done), `sayIf`, `doIf` (other words where a condition holds; the first that holds is used, and `after` takes the same list) and `needs` (a condition without which the step is
passed over: no motion against the house, no box found). The conditions beside the acts: `motion:carried`, `motion:failed`, `motion:safe` (three to one or more, either way), `struck`
(a motion carried against the house; `struck:recall` says which), `sent` (a fleet of the house is bound for the raiders or lies by them), `heir:law`
(the heir is the one the law gives), `heir:kin` (it is the brother), `raiders`, `battle`, `won`, `kin`, `rival:there`.

| Part | Step | Finished by |
|---|---|---|
| The first year: taking stock | A word before you begin · The map of the Reach · The road and the gates · The house's money · Rank and Legitimacy · Answer a report · What you can do this year · The ledger · Income against costs · Build on a world · End the year | `next` · `seen:map` · `seen:key` · `next` · `next` · `did:answered:tutorial_shipwrights_bill or report` · `next` · `seen:house:ledger` · `next` · `did:build` · `year:2` |
| The second year: family and Senate | The year in brief · You · The family · Confirm your heir · Give the work away · The Senate · Reading the count · Declare your vote · Whip a house · A motion against you · End the second year | `seen:brief` · `seen:character` · `seen:dynasty` · `did:heir` · `did:post` · `seen:senate` · `next` · `did:vote` · `did:whip` · `did:defended` · `year:3` |
| The third year: the raiders | What the Senate did · And the other motion (only where one carried against the house) · Two haulers overdue · Your fleet · Read the odds · Send the fleet · A law of your own · The Exchange · End the third year | `next` · `next` · `did:answered:tutorial_two_haulers` · `seen:fleet` · `seen:odds` · `did:fleet` · `did:law` · `did:buy` · `year:4` |
| The fourth year: the battle | Fight the battle · The captain's box · The chronicle · The other houses · End the fourth year (in one of two tellings: the box found, or the raiders still out) | `did:battle` · `did:answered:tutorial_captains_box` · `seen:chronicle:house` · `did:dealing` · `past:tutorial_captains_box` or `year:5` |
| The fifth year: the reckoning | Whose hand it was · What wants doing · Save the game | `did:answered:tutorial_the_hand` · `next` · `did:save` |

**What finishes a step** (`done`; alternatives joined by `|`): `next` (only read: the coach's Next), `report` (a report answered),
`did:<act>` (vote, fleet, buy, venture, build, law, battle, whip, heir, save, post, dealing, defended: the first years' acts, a battle fought to its end, a house
whipped, an heir named, the game saved, a post of the council filled, a gift or bargain with a house, a vote against the motion on the house), `seen:key`
(a gate looked at on the map), `seen:<window>` or `seen:<window>:<tab>` (a window or tab opened), `seen:map` (a world
picked), `seen:fleet` (a fleet of the house picked), `seen:odds` (a fleet's odds read in its order bar), `seen:brief` (the year in brief
closed), `year:<n>` (the saga has reached year n). Acts are the player's own commands, written down by the command bus
(`TutorialSystem.Acted`, beside the first years'); what only the client sees is told by it (`GameClient.Saw`, `GameClient.CoachDid`).
A battle counts when it is over, not at its first round, so the coach stays with the player through its rounds (three at most; the tutorial's band of one hull is broken in the first).

**A step behind the year.** A player who ends a year early is not left with steps that cannot be done: once a year is turned, the steps
that belonged to it are passed over (`TutorialSystem.Settle`) and the coach stands at the new year's first.

**Words.** The steward's words carry the names of this saga: `{house}`, `{rank}` (the head's, as the era styles it: Proconsul in the
Republic, never a noble title), `{first}`, `{seat}` and `{seatAt}` (the seat as the map opens on it, Castellan Keep at Anvil's Rest),
`{fleet}`, `{fleetAt}`, `{raiders}`, `{raidersAt}`, `{heir}`, `{heirFirst}`, `{heir.he}`, `{heir.him}`, `{heir.his}` (by the heir's sex),
`{motionBy}`, `{motion}`, `{mentor}`, `{year}`, `{gate}`, `{gateBy}`, `{rival}`, `{rivalFirst}`, `{rivalHouse}`, `{kin}`, `{kinFirst}`, `{threat}`, `{threatBy}`, `{lawHeir}`, `{lawHeirFirst}`, `{lawHeir.him}` (whoever the law gives, whatever name the head wrote down), `{struck}`, `{years}`, `{Years}`, and the ids `{seatAtId}`, `{fleetId}`, `{fleetAtId}`, `{raidersAtId}`, `{motionId}` for the rings.

## The affair

Two haulers do not come home, and raiders sit at Greywater. Somebody pays them. The player finds out who a year at a time, and each answer
is spoken of later.

| Year | Report | Answers |
|---|---|---|
| 3 | *Two Haulers Overdue* (`tutorial_two_haulers`) | pay the families · plate the other haulers · sail on time |
| 4, once the battle is won | the captain's box (`tutorial_captains_box`): payments from House Oriel | before the Senate · sold back to Oriel · kept in the strongroom |
| 5 | the hand on the list (`tutorial_the_hand`), in three versions by what was done with the box: your brother Bastien's | read out at table · a chair on the council · burned |

Maren Oriel heads the house that lost the Lion's March to yours in the Senate thirty years ago and holds the gate beside your seat. The
map lesson shows that gate, the second year's motion against the house is Oriel's, and the battle is with Oriel's hirelings. Lose or avoid
the battle and there is no box: the steps about it are passed over, and the closing card tells it so. The reports are named in the content
(`setup.reports`: `event`, `on`, `flag`, `versions`) and drawn by the engine when due (`TutorialSystem.Due`). The rival and the brother
are spared a death of age, as the head is, while the tutorial runs.

## The proof

An agent played it through three times straight and four times carelessly (heir changed, votes against or never cast, the fleet never sent,
answers undone, the battle withdrawn from or left to others), looking for anything untrue. What came of it, and `tests/TutorialTests.cs` keeps: the
steward knows who was named heir and how the player voted; he does not say orders are given that are not; he speaks of a motion that carried
against the house; a fourth year without a battle won is still ended before the closing card, which counts the years there were; the
raiders fight under their own name; the head who leads the fleet is not spoken of as somebody else's admiral; an answer undone leaves its
report to be answered; and he has a face of his own (`mentor.ancestry`, `mentor.face`).

## What the tutorial makes happen

The situations it teaches are set up, not left to luck (`TutorialSystem.Setup`, as the first year opens, once each, and kept in the save):

- **A report to answer.** The steward's own, *The Shipwrights' Bill* (`content/events/tutorial.json`, `content/text/tutorial.json`): the
  yard's bill for refitting the house fleet, paid in credits, in materials, or left to wait, each with its cost and gain under it. It is
  a moment drawn on the engine-set flag `tutorial_opening` in the first year, and is that year's one report.
- **A motion to vote on.** House Marrow moves Relief for the Greywater Reach in the first year; it is before the Senate in the second,
  where the steps read its count, vote on it and whip a house on it, and is counted as the second year ends.
- **A battle the house can win.** A band of raiders, The Greywater Raiders, a single hull at readiness 70, is set at Greywater, a lane
  from the house's fleet and on a world of the house's own. The chronicle's line of their coming names the band and the house ("The
  Greywater Raiders came into the lanes at Greywater, by the worlds of House Castellan: ..."), so it stands under the Chronicle's Your
  house, where the chronicle step sends the player to find it. While the tutorial runs the band is held: it neither roams nor melts away,
  no other house hunts it, and it fights the house's fleet when it comes though no war stands (only a battle with the player's own
  house; raiders are otherwise fought only in a war, as before). The staff give the four hulls of the Lion's Fleet 60 in 100 or better,
  and the house wins on every seed the tests try. The band is in the chronicle from the year it came.
- **A head who lives.** The Old Lion is sixty-eight. While the tutorial runs he is spared a death of age; the dice are still thrown, so
  the years after go as they would.
  Outside the tutorial, every start's own head is spared a death of age in its first three years (`DynastySystem.OpeningSpared`), so a
  start is not over before its story begins; a deed, a battle or an assassin can still kill them.

Once the tutorial is quit or closed none of this holds: the band roams and is fought as any other, and the head's years are his own.

## With the primer, the first years and the aim

Never two guides at once.

- **The first years' list** is not begun in the tutorial's saga, and Help in the game menu does not offer to pin it while the tutorial
  runs (`GameClient.CanPinFirstSteps`). Quit the tutorial, and the list may be pinned from Help while the first three years last.
- **The primer** does not open by itself over the tutorial (`Index.razor`, `CheckPrimer`); it is still the handbook under the ? key.
- **The aim** waits: the coach stands in its plate's place until the tutorial ends, and Play on brings it back.
- **After it.** Play on counts the browser's first game had: `praetoria.primer.seen` and `praetoria.firstyears` (`done`) are set, so a
  new saga begins without the primer and the list (both still to be had from the menu). Quitting early counts nothing: the newcomer's
  first ordinary saga still gets the primer and the list.
- **The year in brief** opens by itself after End Year when the coach's next step is to read it, whatever Options says (docs/WEB_CLIENT.md,
  "Quiet by default"); otherwise it keeps the player's setting.
- **The map's send hint** ("Pick a fleet of yours...") does not show while the coach teaches the same thing.

## Saving, loading, undo

The tutorial's place is `World.Tutorial` (`Core/State/Tutorial.cs`): the step, the acts done and the places seen, the steps finished and
skipped, folded, quit, closed, and the ids of the raiders and the motion. It is saved with the world, between years and in the middle of
one, so a saga loaded again opens the coach on the same step. Undo takes back the act, not the place in the tutorial
(`TutorialSystem.Carry`, as the first years do). Save is pressed after the step is written, so the save holds the last step done.

## The content check

`ContentValidator.TutorialIssues` (and `validate_praetoria.py`, `validate_tutorial`): the start exists; the mentor has a name, a post and
a sex; each step has a known part, a title, a say of 75 words at most, a do, a `done` the engine reads, an `in` among event, brief and
battle with a hint, and only tokens it knows; no en or em dash; thirty to forty-five steps; conditions it can read; reports that exist, with as many
versions as the text has; a summary with its aims; the opening report is a
moment on the flag `tutorial_opening`; the motion's kind is known; the raiders' system exists, a lane from a fleet of a house.

## Files

| Where | What |
|---|---|
| `content/tutorial/tutorial.json` | the start and seed, the mentor, the setup, the parts, the steps, the closing card |
| `content/events/tutorial.json`, `content/text/tutorial.json` | the steward's report |
| `src/Core/State/Tutorial.cs` | the tutorial's place in a saga |
| `src/Core/Data/TutorialCatalog.cs` | the content, loaded (`ContentDatabase.Tutorial`) |
| `src/Core/Systems/TutorialSystem.cs` | begin, acts and places, done, Next, Skip, Back, fold, quit, close, carry; the setup; the held raiders; the head spared |
| `src/Core/Presentation/TutorialProjection.cs` | the coach as the screen shows it, with the saga's names in the words |
| `src/Web/Components/Coach.razor`, `CoachHint.razor`, `wwwroot/css/win/coach.css` | the plate, the closing card, the word inside a box |
| `src/Web/wwwroot/js/guide.js` | `coach(selectors, id)`: the held ring |
| `src/Web/wwwroot/js/shell.js` | `coach-tight` and `--coach-max` |
| `tests/TutorialTests.cs` | the content and its check, the progression, the done-conditions, the setup, save and load, undo |
| `tools/browser/tutorial.js` | plays the whole tutorial through the real controls, following the rings, with pictures at 1280 by 720 and 1920 by 1080 (`PRAETORIA_SIZE=1920` plays it at 1920 by 1080, `PRAETORIA_PATH=1`, `2` or `3` takes each of the affair's ways, `PRAETORIA_FROM=<step>` begins later); it chooses as a careful newcomer would, the cheapest building and a lot of one |

Hooks for scripts: `[data-coach]` (with `data-coach-at`, `data-coach-of`, `data-coach-done`, `data-coach-folded`), `[data-coach-next]`,
`[data-coach-back]`, `[data-coach-show]`, `[data-coach-skip]`, `[data-coach-fold]`, `[data-coach-open]`, `[data-coach-quit]`,
`[data-coach-hint]`, `[data-coach-end]`, `[data-coach-play-on]`; on the map `.sys-pin[data-sys]` and `.fl-tok[data-fleet]`;
`praetoriaGuide.lit()` lists the coach's ring with `coach: true`.

## Not yet

- One start only. Another start would need its own steps (the Senate steps assume a seat and a bench; the fleet steps a fleet).
- The coach speaks English only, as the rest of the game.
- Raiders are still not fought where no war stands outside the tutorial (an existing rule; docs/MILITARY.md). The tutorial makes its own
  band the one exception, for the house's own fleet only.
