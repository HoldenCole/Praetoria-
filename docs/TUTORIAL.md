# The tutorial: Learn to play

Built 2026-12-11 for the owner's "What we really need and what we're gonna need is a real tutorial." A guided first saga on the real
screens, in the way of the grand-strategy games: a coach on the map says one thing at a time, what to do and why, rings the very control,
and waits while the player does it. It never stops the game. The Academy (docs/ACADEMY.md) stays the year apart for a cadet, the primer
stays the handbook, and the first years' list stays the light guidance of a first ordinary saga; this is the course a newcomer is pointed
at first.

## The way in

**Learn to play** on the title (`CreationScreen.razor`, `[data-title-tutorial]`). In a browser that holds no saga (no autosave, no kept
save) it stands first in the menu and lit, with "New here? Start with this: a guided first saga" under it; otherwise it stands after New
saga, unlit, and asks first when a running saga would be replaced, as Begin the saga does. It begins the tutorial's own saga
(`GameClient.StartTutorial`): the start and seed in `content/tutorial/tutorial.json` (The Old Lion, seed 1717), the start's own character,
difficulty, autonomy and crises at their middle, money at Standard, the small map, and Continue (a sworn house takes up the banner should
the line end). The battles of the tutorial's saga are fought by hand whatever Options says, so its battle can be taught.

## The coach

`Coach.razor`, `css/win/coach.css`, fed by `GameClient.Coach()` (Core's `TutorialProjection.Build`). It stands in the aim's place
(docs/GOALS.md; docs/VISUAL_SYSTEM.md 3.11): the plate at the top left of the free map, on the map and beside a docked window alike, while
the aim waits for the tutorial to end.

- **The mentor.** Oswin Hesketh, steward of the household, 74: his painted portrait (drawn from the house's own ancestry), his name and
  post, and the kicker "Tutorial · step 6 of 28". He speaks each step, in the game's voice (docs/WRITING.md), briefly and in character.
- **The parts.** A row of fourteen diamonds, a part each (the map and the top bar, reports, the turn of the year, you, the family, the
  house and its ledger, building, the Senate, laws and estates, the fleet, the Exchange, the other houses, the chronicle, saving), those
  behind filled, the one now lit, its name beside them.
- **The step.** Its title in Cinzel, what the steward says in Alegreya, and the one thing to do on a band with a brass diamond. When the
  step is done the band turns green with a tick and "Done", and a moment later the coach goes on by itself. A step found done already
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
  is tried; the coach's pan may open a little more empty space past the edge than a drag). It is brought again each time the panels
  move and stand still again (the coach opening out as a panel closes, the fleet's bar going to its place). The ring waits under a box,
  unless what it rings is in that box (the event window's answers, the year in brief's close, the battle's cards). It is not put out by
  a press, Escape or time; it changes with the step and goes when it is done.
- **Inside a box.** While the step is done in the event window, the year in brief or the battle window, the steward's word stands in that
  box (`CoachHint.razor`, `[data-coach-hint]`), a line under his small portrait, since the plate on the map is under the box. The battle's
  own question (the row in the list that opens it) carries the battle step's word too, and the ring stands on its Fight it yourself. On a
  short screen the word in the event window closes up to one line, his name and the word, so the report keeps room for its own.
- **The closing card.** The last step done, a box: "You know enough to play", what he says, the steps done and skipped, five aims for the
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
(`coach-squeeze`), and where that free map is only a column (1280 by 720) the fleet's bar takes the outliner's column as well, the
outliner stepping aside, and keeps above the console and End Year (`--ob-max`): its words scroll inside it and its orders stay in view,
so the Send plate is never under End Year or off the screen. Closing the panel opens the coach in full again and brings the outliner
back. The odds step's ring path begins with that panel's close: where the world to click will not come clear beside the panel, the ring
stands on the close, and once the panel is shut the world is brought into the open map. The plate's foot is kept above the console there, and above the
screen's foot everywhere (`--coach-max`). On the map the picked fleet's order bar stands beside the coach, not under it, so the steward's
words and the odds are read together. `tools/browser/tutorial.js` checks at 1280 by 720 and 1920 by 1080 that the plate is whole on the
screen, does not scroll, and lies over nothing of the shell.

## The steps

Twenty-eight, in content (`steps` in `content/tutorial/tutorial.json`). Each has an id, its part, a title, what the steward says (`say`,
75 words at most), the one thing to do (`do`), what finishes it (`done`), where Show me goes (`show`), the ring's path (`ring`), and, for a
step done in a box, which box (`in`: event, brief, battle) and the steward's word there (`hint`).

| Part | Step | Finished by |
|---|---|---|
| The map and the top bar | A word before you begin · The map of the Reach · The house's money · What you can do this year · Rank and Legitimacy | Next · a world clicked · Next · Next · Next |
| Reports | Answer a report (the steward's own, below) | a report answered |
| The turn of the year | End the year · The year in brief | the saga reaches year 2 · the brief read and closed |
| You and your ambition | You | the You window opened |
| The family | The family · Confirm your heir | Dynasty opened · the lawful heir confirmed under Ambitions |
| The house and its ledger | The ledger · Income against costs | House, Ledger opened · Next |
| Building | Build on a world | a building begun |
| The Senate | The Senate · Reading the count · Declare your vote · Whip a house | the Senate opened · Next · a vote declared · a house whipped |
| Laws and estates | Laws and the estates | the Laws opened |
| The fleet | Your fleet · Read the odds · Send the fleet | the house's fleet picked · its odds read on the map · the fleet sent |
| The Exchange | The Exchange | a good bought |
| The other houses | The other houses | Houses opened |
| The chronicle | The chronicle | the Chronicle's Your house opened (it opens on the book) |
| The turn of the year | Another year | the saga reaches year 3 |
| The fleet | Fight the battle (the report row, then Fight it yourself in its window, then the cards) | the battle fought to its end |
| Saving | Save the game | Save pressed in the game menu |

**What finishes a step** (`done`; alternatives joined by `|`): `next` (only read: the coach's Next), `report` (a report answered),
`did:<act>` (vote, fleet, buy, venture, build, law, battle, whip, heir, save: the first years' acts, a battle fought to its end, a house
whipped, an heir named, the game saved), `seen:<window>` or `seen:<window>:<tab>` (a window or tab opened), `seen:map` (a world
picked), `seen:fleet` (a fleet of the house picked), `seen:odds` (a fleet's odds read in its order bar), `seen:brief` (the year in brief
closed), `year:<n>` (the saga has reached year n). Acts are the player's own commands, written down by the command bus
(`TutorialSystem.Acted`, beside the first years'); what only the client sees is told by it (`GameClient.Saw`, `GameClient.CoachDid`).
A battle counts when it is over, not at its first round, so the coach stays with the player through its rounds (three at most; the tutorial's band of one hull is broken in the first).

**Words.** The steward's words carry the names of this saga: `{house}`, `{rank}` (the head's, as the era styles it: Proconsul in the
Republic, never a noble title), `{first}`, `{seat}` and `{seatAt}` (the seat as the map opens on it, Castellan Keep at Anvil's Rest),
`{fleet}`, `{fleetAt}`, `{raiders}`, `{raidersAt}`, `{heir}`, `{heirFirst}`, `{heir.he}`, `{heir.him}`, `{heir.his}` (by the heir's sex),
`{motionBy}`, `{motion}`, `{mentor}`, `{year}`, and the ids `{seatAtId}`, `{fleetId}`, `{raidersAtId}`, `{motionId}` for the rings.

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
battle with a hint, and only tokens it knows; no en or em dash; twenty to thirty steps; a summary with its aims; the opening report is a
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
| `tools/browser/tutorial.js` | plays the whole tutorial through the real controls, following the rings, with pictures at 1280 by 720 and 1920 by 1080 (`PRAETORIA_SIZE=1920` plays it at 1920 by 1080); it chooses as a careful newcomer would, the cheapest building and a lot of one |

Hooks for scripts: `[data-coach]` (with `data-coach-at`, `data-coach-of`, `data-coach-done`, `data-coach-folded`), `[data-coach-next]`,
`[data-coach-back]`, `[data-coach-show]`, `[data-coach-skip]`, `[data-coach-fold]`, `[data-coach-open]`, `[data-coach-quit]`,
`[data-coach-hint]`, `[data-coach-end]`, `[data-coach-play-on]`; on the map `.sys-pin[data-sys]` and `.fl-tok[data-fleet]`;
`praetoriaGuide.lit()` lists the coach's ring with `coach: true`.

## Not yet

- One start only. Another start would need its own steps (the Senate steps assume a seat and a bench; the fleet steps a fleet).
- The coach speaks English only, as the rest of the game.
- Raiders are still not fought where no war stands outside the tutorial (an existing rule; docs/MILITARY.md). The tutorial makes its own
  band the one exception, for the house's own fleet only.
