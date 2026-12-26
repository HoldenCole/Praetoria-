# The browser client (`src/Web`)

The playable build. A Blazor WebAssembly app over `Praetoria.Core`: the same `TurnController`, `CourtProjection`,
`GalaxyProjection`, `AdvisorReports` and `Epilogue` the console harness and tests use, rendered as HTML and SVG. No rules
live in `src/Web`; it reads projections and sends commands (BuildSpec §1 Pillar 1).

## Why a web client

Godot 4's .NET build cannot export to the browser, and the owner's bar is one link at the top of the README that runs the
game — plus a build the development sessions can play themselves for QA and graphics work. A WASM build of the headless
core meets both. The Godot layer (`src/Game`) stays as the future desktop shell and keeps compiling in CI.

## How content gets there

`Praetoria.Web.csproj` stages `/content/**/*.json` into `wwwroot/content/` with a `manifest.txt` at build time (the staged
copy is gitignored). At start the client fetches the manifest and every file, writes them into the WASM in-memory file
system under `/content`, and calls `ContentLoader.LoadFromDirectory("/content")` — the unchanged loader.

## Saves

Rebuilt 2026-11-21 from the playthroughs (docs/PLAYTHROUGH.md, "A first game": N49, N62, N25). Before this a save was
the world between years: **Save** in the middle of a year stored nothing new, and a reload put an answered report back
unanswered.

**A save is the game as it stands.** Between years it is the world, as the harness and the Godot layer define it. In the
middle of a year it is the world with one thing more: the year's reports, who each was about, and the answer given if one
was (`World.MidYear`, written by `TurnController.SaveMidYear`, read by `TurnController.Resume`). Loading such a save opens
the same year where it was left; no year passes and nothing is drawn again. The years after are the same as if the game
had never been closed, and a test holds that to the last character of the save. `BeginTurn` clears the mark, so a tool
that loads a save and begins a year behaves as before.

**Where saves live.** In the browser's `localStorage`:

| key | what |
|---|---|
| `praetoria.autosave` | the running saga: written by the game as the saga begins, as each year opens, by **Save** (or Ctrl+S), as the page is hidden or closed, and on leaving (Quit saves first) |
| `praetoria.slot.1` to `.3` | kept saves: written only when the player says so, from the **Saves** window |
| `praetoria.back.1` to `.3` | the last three years: as each year opens (and as a new saga begins) the running saga as it last stood moves to `.1`, the others down one, the oldest going |
| each key + `:label` | what the list shows: house, head, year, whether the year is under way, and when it was saved |

The **Saves** window (top bar, and "Saved sagas" on the title) lists the running saga and the three kept saves, with Save here,
Load and Delete, and under "Earlier years" the last three years, with Load; it asks before saving over a kept save, before
loading over a game in play, and before deleting. Each row says what its save takes of the browser's room (its tooltip says what
it would be as a file), and the foot what all of them take of about 10 MB.

**Saves are packed** (2026-12-05, docs/QOL_PLAYTEST.md, item 7). A save was the JSON as it is, about half a million characters in
year 1 and 1.6 million by year 33, and a browser allows about five million characters for the whole site: by then the running saga
and three kept saves no longer fitted. `js/saves.js` packs a save before it is kept: the text as UTF-8, LZW over the bytes (codes of
9 to 16 bits, the table begun again when full), and the codes fifteen bits to a character above the space, so the packed text has no
half pairs and survives any browser's storage. A 33-year save of 1.66 million characters packs to 161,000 (about a tenth) in some 70
ms, and unpacks in 15. It is plain script that runs at once (no stream, no promise), so it can run as the page closes. A packed save
begins `PZ1:`; anything else is read as the JSON it is, so every save made before still loads. `praetoria.load` unpacks, so the
title's Continue, the Saves window and the scripts read saves as before; the C# side keeps them through `SaveStore`.

**When the game saves** (2026-12-05, B1). As a saga begins (a page closed in its first year used to lose it), as each year opens,
on Save, and as the page is hidden or closed (`visibilitychange` to hidden, and `pagehide`): the script asks the game for its save at
once, by a call into .NET that waits for the answer (a WebAssembly page can), and packs and keeps it before the browser lets the page
go. The game answers with nothing when nothing has changed since the last save (`GameClient.Version`), so the second of the two
events, or a tab switched to and from, costs nothing.

**A save that fails says so** (B2). The label of a save is written only once the save itself has gone in, so the title's Continue
never names a year the save does not hold (it used to: the label was small enough to fit when the save was not). When the browser is
full, the oldest of the earlier years is let go to make room; if even that is not enough, a note stands over the map, "Not saved: the
browser has no room left, and this was not saved: the running saga is still ...", until a save goes in. The Saves window says the
same of a kept save, and points to Delete and to **Export** (a JSON file, loaded again from "Load a save file" on the title).

**What the browser can take away** (2026-11-28, docs/STEAM_REVIEW.md 11). Nothing but the browser keeps these saves, so
clearing its data (history, cookies and site data) deletes every saga not exported. The Saves window says so in a warn strip,
"Saves live in this browser. Clearing the browser's data deletes every saga you have not exported.", with **Export** on the
strip in a game (`[data-saves-warn]`, `[data-saves-export]`; the same file the game menu's Export writes) and, on the title,
the note that Export is in the game menu. And once the game has saved anything, `js/handling.js` asks the browser to keep the
site's storage (`navigator.storage.persist()`), so a browser short of disk does not clear it by itself. Chromium grants or
refuses that by its own measure of the site, Firefox asks the player once, and either way nothing else changes: clearing the
browser's data still deletes the saves. Saves as files, beyond the browser, wait for the desktop wrapper.

**Undo.** The top bar shows **Undo** once something has been done in the year. It takes the last act back, and pressed
again the one before it, as far as the year's opening; nothing can be taken back once the year has ended. Making a save
takes about half a second in a browser, too long to do before every click, so the client does not keep a save per act.
It keeps the year as it opened (the save the autosave makes anyway, or the one loaded) and the list of what has been done
since; to take the last act back it loads the first and does the others again, in order (`GameClient.Undo`). That is
sound because commands name things by id and take their dice from the world's own state: the same acts on the same world
come out the same, and a test holds it. It follows that undo is no way to throw the dice twice: an act taken back and
done again has the same result. It does let a player see what an act did and then not do it.

## Settings

Built 2026-11-21 from the playthroughs (docs/PLAYTHROUGH.md, "A first game": N47, N3). **Options** in the game menu (the cog
at the right of the top bar, or Esc on the map) and on the title opens them. They are kept in the browser (`localStorage`, key `praetoria.settings`) and apply to every saga
played in it; the page reads them before the game starts, so the title is already at the chosen size.

| setting | what it does |
|---|---|
| Interface size | How large the words, buttons and windows are: **Fit the screen** (the default), or 80, 90, 100, 110, 125 or 150 percent. The root size is 15 pixels at 100 percent and every size in the stylesheets is in `rem`, the rail, the windows, the outliner, the console and End Year with the rest, so the whole interface grows and shrinks as one; the map's own drawing does not (its names do). A size the screen cannot hold is a dark plate that says why. Kept as `scale` (a number, or null to fit the screen). See "The interface's size" below. |
| Enter ends the year | Off by default (the buyers of 26 December ended years without meaning to); Enter still opens the next unanswered report. On, Enter first opens each unanswered report that can be answered, one at a time and once each, and with none left it ends the year (a click on End Year still sets the unanswered ones aside). With a report open and not yet answered it does nothing; once it is answered, its window says what came of it and Enter goes on as the window's one button does, to the next unanswered report in the same window, or with none left back to where you were (see "What came of an answer"). While a box is open over the game (the question asked before something that cannot be taken back, or what came of an act from another window) no key reaches the game behind it: the question takes Esc for its "no" and wants a click for its "yes", and what came of an act takes Enter or Esc. So do the cards that stand in front of a year (the seat passing, the year's moments: see "After End Year"): Enter or Esc closes each. Off, a year ends only by the End Year medallion. |
| Number keys open windows | On by default. Each window has its own key, the same in every game whatever the role puts first on the rail: 1 You, 2 Dynasty, 3 House, 4 Worlds, 5 Military, 6 Exchange, 7 Senate, 8 Laws, 9 Houses, 0 Chronicle, - Office (`Presentation/ShellKeys.cs`), shown beside each window on the rail; the same key again closes the window. See "The map's keys and search". |
| Show rail labels | On, each socket of the rail carries its window's name under it (the name shows beside a socket on hover either way). They are on until the player turns them off, and Options says "On until you turn them off" while nothing is chosen; with them off, each socket's hover label names this setting. Kept as `railLabels` once chosen (`ClientSettings.RailLabelsChosen`). |
| Guidance | Guided (the default) or Sandbox. Guided, the map shows the player's aim under the top bar; Sandbox leaves the map to the player and shows only the warning before ruin, while there is one. Also chosen on the new-saga screen and by the aim's own close. Kept as `guided` (`ClientSettings.Guided`, `GameClient.Guided`; docs/GOALS.md, "Guided or sandbox"). |
| The accounts | Keep them yourself (the default) or Leave them to your steward, who builds, buys the fuel and refits, and says once a year what was done (docs/HOUSEHOLD.md, "Kept by your steward"). Asked on the start screen as well |
| What an answer will do | Shown (the default) or After you answer: a report's answers say only what they cost (what leaves the stores, a war, a death), and the outcome says the rest. Also on the start screen. Kept as `hideStakes` (Core's `ChipLines.Costs`). |
| Motion | Full or Reduced (docs/VISUAL_SYSTEM.md 2.8). Full: the buttons lift a little under the pointer and go down when held. Reduced: they neither lift nor move, and change at once (a button held down still shows it). Until the player chooses, the game does as the system asks (`prefers-reduced-motion`), and Options says "As your system asks". Kept as `motion` ("full" or "reduced"; `ClientSettings.Motion`); the page sets `<html data-motion>` from it before the game starts (`praetoriaSettings` in `index.html`, which also gives Options the state with `praetoriaSettings.motion`), and `css/motion.css` reads it. |
| The year in brief | Every year, or only when asked (the same choice the card itself offers). |
| Sound | On or off; N does the same anywhere in the game. Off silences the music and the sounds at once and lets the browser's sound rest (the page's audio is suspended), and the levels stay as they were. See "Sound and music" below. |
| Volume, Music, Effects | Three levels from 0 to 100 percent in steps of 5: the whole, the music, and the sounds. Moderate by default (80, 50 and 70), so the music sits under the sounds. A level moved is heard at once, and the whole and the effects play a chime when they are let go, at the level set. Kept by `js/sound.js` under its own key, `praetoria.sound` (`{ master, music, effects, muted }`), every read and write in a `try`, so a browser that keeps nothing still plays at the defaults. |
| Alerts | Each kind of alert (Core's `Alerts.Kinds`: governors, health, the Senate's votes, fleets and the rest) at one of three levels: **Stop**, a box at the start of the year that must be closed, and the badge under the top bar; **Alert**, the badge under the top bar, as before and the default for every kind; **Quiet**, the chronicle only. Kept as `stopAlerts` and `hideAlerts`, each a list of kinds; `hideAlerts` is the old "never show this kind", read as Quiet, so a browser that hid a kind keeps it hidden. See "Alerts by kind" below. |

The window also lists the keys. They cannot be changed to others; that is not built. Ctrl+S (Cmd+S on a Mac) saves the saga as
Save in the game menu does, from anywhere in a game; the browser's own save of the page never happens (js/handling.js refuses it).

**Sound.** Until 2026-12-11 the game was silent and the window said so, with no switch: a dead slider would have been a lie. The
sound and the music are now made in the page (see "Sound and music"), and the window has their switch and their three levels.

**The interface's size** (2026-11-28, docs/STEAM_REVIEW.md item 12). It replaced a text size that grew the interface by a fifth at
most, too little for a 2560 by 1440 screen, while at 1280 by 720 the title's starts were cut in half. Fitting the screen gives the
interface the share of the screen it was drawn to take (the mock-ups are 1600 by 1000), to the nearest 5 percent, but never under
100 percent, where the smallest words would go under the 12-pixel floor (docs/VISUAL_SYSTEM.md 2.3), and never more than the screen
holds. A screen holds a size while, counted in the interface's own pixels (its pixels over the size), it is still at least 1280 by
720, the smallest the layouts are made and checked for; a size chosen in Options is kept within that too, and Options says so.
Measured on the five screens of item 12 with `tools/browser/sizes.js` (each screen of the game, nothing off the screen, cut,
covered or overlapping):

| screen | fits at | the reason |
|---|---|---|
| 1280 by 720 | 100% | It holds 100. Measured, every screen holds there at 100 once the title closes up on a short screen, End Year stands beside the console and the rest that sizes.js found was mended (docs/STEAM_REVIEW.md, item 12); 90 would only put the smallest words under the floor. |
| 1280 by 800, a Steam Deck | 100% | The same; on a seven-inch screen the 12-pixel floor is already as small as words should go. |
| 1366 by 768 | 100% | It holds 105; the share of the drawn screen would be 77. |
| 1920 by 1080 | 110% | 1080 over the drawn 1000, to the nearest 5. |
| 2560 by 1440 | 145% | 1440 over 1000. The old Larger text gave 120%, which the review found too little here. |

A browser that kept the old text size reads it once as a size: Small 90%, Large 110%, Larger 120%; Normal was its default, so it
fits the screen. The screen counted in the interface's own pixels also decides the layout's breakpoints: `praetoriaScale` in
`index.html` sets classes on `<html>` (`ui-w1500` while it is 1500 wide or less, `ui-h820` while 820 tall or less, and the like),
which the stylesheets read in place of media queries, whose pixels are the screen's. So 150 percent on a 1920 by 1080 screen is laid
out as 100 percent on 1280 by 720 would be: the top bar folds its pools, the window narrows, the rail closes up. Core's
`Presentation/InterfaceScale.cs` holds the same rule for Options, and `tests/InterfaceScaleTests.cs` holds the page to it.

**A top bar too short for its content** (under 1500 of the interface's pixels: a screen under 1500 pixels wide at 100 percent,
or a larger size on a wider one): the strategic three and the year's pools fold into one "Pools" plate that opens them below it,
the yearly changes go to each stock's tooltip, and the date plate loses its second line (docs/VISUAL_SYSTEM.md 2.4). Before this
the stores ran over the house's name.

The title has three more buttons for the same reason (the newcomer looked there first): **Saved sagas**, **Options**, and
**Glossary and lectures** (the handbook without the primer, which speaks to the head of a house and needs a saga).

## Sound and music

Built 2026-12-11 (docs/STEAM_REVIEW.md, item 1: the silence was the first thing that made the game feel unfinished). There is no
sound file in the game and none is fetched: every sound and all the music are made in the page as they are heard, by
`js/sound.js` with the browser's Web Audio API. Core's `Presentation/Soundscape.cs` chooses which sound a moment calls for and the
mood of the music; `Services/Sound.cs` carries the choice to the page, so a place in the client that makes a sound does it in one
line (`Sfx.Play(Soundscape.Answer)`). `tests/SoundTests.cs` holds the script and Core to one list of cues and moods.

**How it is made.** Each sound is a few instruments built of oscillators, noise, envelopes and filters: a bell (inharmonic partials,
struck with a breath of noise), a celesta, brass (a filter that opens as the note swells, a late vibrato, a little breath), low
strings (detuned voices through a soft filter), a flute, timpani, a knock and a coin. They share one room, a convolver whose
impulse is made from noise that falls away over about three seconds, darker as it fades, after a few early reflections, so
nothing sounds dry. Chords are tuned and voiced; the Senate's carried in major, its lost and the toll in minor. A limiter at the
end keeps a crowd of sounds from clipping. Each sound frees what it made once it is over.

**The sounds** (the cue names of `Soundscape`):

| what happens | cue | what is heard |
|---|---|---|
| a button pressed, a tab turned | `press`, `tab` | a short soft wooden tap, so a hundred an hour do not tire the ear; a page turned with a glint. Heard from the page itself for every button (a capture listener in `js/sound.js`), except those whose act has its own sound below |
| a button that cannot be pressed: dark, or a locked answer | `deny` | two muted low notes, the second a half step down |
| a window, a box, a profile or a question opening; closing | `open`, `close` | air drawn in and two soft notes a fifth apart; the air let out and a low note |
| a report opened, or come in from an act | `report` | a letter unrolled, a herald's two notes, a bell |
| an answer given | `answer` | a seal pressed into wax, and the chord it resolves to |
| money spent or earned within a year | `coin-spent`, `coin-earned` | a coin set down; coins falling into a heap. Heard by the change in the treasury or the purse, not by each act |
| a vote of yours carried or lost; a motion, a law, an edict, a local law, a veto, a peace | `carried`, `lost`, `seal` | the gavel twice and a bright chord on the horns; the gavel once, a low minor chord and a dull bell; the heavier seal and a fifth on the horns |
| End Year | `year` | a low bell and the low strings swelling under it, at the press, so it rings on while the year is worked out |
| a death in the line, the seat passing, a friend or an enemy dead | `toll` | a deep bell tolled twice over a dark minor chord |
| a birth, a wedding, a child come of age | `chime` | a celesta rising through a major chord, a warm pad, a shimmer |
| war declared | `horn` | a roll on the timpani under a horn call, a fifth rising |
| a battle or a siege; a round in the battle window | `drum` | the war drums, and a low horn on the last stroke |
| a battle or a war won, a rank, the consulship, an ambition; a saga's happy end; the passing out of the Academy | `victory` | the horns climb over a major chord, the timpani, a bell above |
| a battle or a war lost, a seat or a world lost; the line ended | `defeat` | a low line falling to the tonic under a dark chord, one soft stroke on the timpani |
| a toast in the corner, a note of the client's | `notify` | two soft bell notes a fourth apart (a note of what could not be done or saved has the `deny`) |

Where they are heard: `Index.razor` reads what stands in front after each render (a window, a box, a report, the battle, the seat
passing, the saga's last page) and plays one cue a render, the gravest of what changed, so every way of opening a thing sounds
alike; it rings End Year's bell at the press and, once the year has turned, `Sfx.AfterYear()`: the gavel of the house's own vote
at the year's session a moment after the bell, and the cue of the year's heaviest moment where no card stands for it. Each moment
card plays its own cue as it opens (`MomentCard`). The battle window plays the drums for a round and victory or defeat for the last
(`BattleWindow`); a locked answer knocks (`EventWindow`); a toast chimes as it is seen (`Toasts`). An act's own cue (war declared,
a seal) is heard as it is done (`GameClient.Acted`), and the coin when the treasury or the purse moves. Through the turn of a year
nothing but the seat passing, a saga's end and the passing out is heard over the bell. A toast's chime and a box closing are
polite: they give way to any other sound of the last two and a half seconds, so the corner never talks over the year.

**The music** is a slow score made as it plays, and never the same twice: a pad of strings and soft voices on a chord that changes
every 12 to 30 seconds, chosen by weighted steps between the degrees of a mode and voice-led to the nearest notes, a bass under it,
and now and then a short phrase over it that ends on a note of the chord. It is scheduled seven seconds ahead by a timer that wakes
under once a second, so a year that keeps the page busy for seconds does not starve it, and costs a few dozen nodes at a time.

| mood | when | what |
|---|---|---|
| title | the title, the creator and the Academy | D Dorian, the brightest; the celesta and the flute |
| peace | a house at peace | D Dorian and its neighbours, slower, the phrases further apart |
| war | the house in a war, with a house of the Reach or a nation beyond it | A Phrygian, low, its flattened second over the tonic; a slow heartbeat of timpani; horns and a cello |
| grief | the year after a death in the main line or the seat passing, and once the line has ended | D minor, the slowest and darkest; a cello alone, and now and then a far bell |

A death outweighs a war for its year: the music mourns first and goes to war after (`Soundscape.Mood`). A change of mood fades
the new score in over the old for a few seconds, and the old is let go.

**The browser's rules.** A page may make sound only after a click or a key, so nothing is made before the first one (the title
is silent until it is touched) and the music begins with it. The sound rests while the tab is hidden, and while it is off. With
no Web Audio at all (an old or a headless browser, a blocked context) the page's sound API is still there and does nothing, so
no call can throw: every call from C# is fire-and-forget in a `try`, and every call in the script is guarded.

**N** turns the sound off and on anywhere in the game but a field to type in, as the switch in Options does; a note in the
corner says which, with the key to undo it.

For the scripts: `praetoriaSound.heard` lists the cues asked for (played or not), `praetoriaSound.state()` says what the sound is
doing, and `praetoriaSound.render(cue)` renders a cue, or `music:<mood>`, away from the speakers and returns its level.
`tools/browser/sound.js` checks it: the rows of Options and their defaults, a level moved and kept across a reload, the switch and
N, the cues asked for at a report opened, an answer and End Year (by a spy on the page's API), the mood, every cue and every mood
rendered with sound and no fault, and a page with no Web Audio playing a year through with no error.

## Quiet by default (2026-12-05)

The owner: the game must not become a reading simulator, with endless pop-ups that ask to be read. As in Stellaris and the
other strategy games it is measured against, most of the play is in the windows and panels, and what opens in front of the map
is either grave or the answer to something the player has just done. So:

- **The year brings one report by itself** (`TurnController.ReportsAYear`, was three). The reports that answer the head's own
  acts still come at once, as many as the acts call for (`EventEngine.DrawMoment`, docs/EVENTS.md, "Moments in the year"). In
  20 years of every start, three seeds each, the reports shown fell from 1,521 to 561 (about one a year), and 98 in a hundred
  of them were different.
- **Reports wait in the list.** None steps forward by itself after End Year; the player opens one when they choose, from the
  outliner, the Office or its alert.
- **Only the grave stands in front** after End Year (`YearMoments.CardAt`): a death in the close family, war declared on the
  house, the great seat or the last world lost. A birth, a wedding, coming of age, a battle, a siege, a charge or a suit is a
  notice in the corner (the year's news) and a line in the year in brief.
- The steward's own spending is told by a small notice in the corner, never by a card. Where the year would end with the treasury short, the
  question that says so offers to pay the shortfall from the player's own purse.
- **The year in brief opens only for one who asks for it**: it waits on the date plate, and its own "every year" box (kept in
  the browser as `praetoria.brief.every` = "1") brings it back each year.
- A motion on which the house, left alone, would vote against a friend of its head is an alert of its own (`Alerts.HurtFriend`), until the vote is declared.
- The answers the game waits on (docs/EVENTS.md, "Answers the game waits on") stand in the year's list with their deadline and
  their alert, and open only when the player opens them.
- **What a newcomer never finds is pointed at once** (the persona loop, round 4, newcomer C11, C16, D16; `YearInBrief.Pointers.cs`):
  one line in the year in brief of the first year each matters, and never again in that game. The council, when all six posts are
  still empty after the first year and one of the house could take one ("The council's six posts are all empty ...", to House,
  Council); a tutor, from the second year, for the house's child of an age to learn with none paid and no court tutor (the heir
  first; to Dynasty, Upbringing); idle money, the first year the Ledger's own note on it holds (`MoneyTrap.Idle`; to the Exchange's
  ventures). The year office duties wait on is not pointed at: their alert already stands ("Duties this year").

## Alerts by kind (2026-12-05)

From the persona playtest (docs/PERSONA_PLAYTEST.md, wish 12, P10): "alerts by kind with three levels (pop-up, pause, notify), quiet
by default". Options offered only shown or never shown. Each kind of alert now has one of three levels, set in Options under Alerts
with three joined plates a kind (`Core/Presentation/AlertLevels.cs`), and quiet by default still holds: no kind stops the year until
the player sets it to.

| level | where the kind's alerts go |
|---|---|
| **Stop** | A box at the start of the year (`AlertStopBox.razor`): after End Year, once the year's moments are closed and before the year in brief, it lists the alerts of the Stop kinds that stand as the year opens, the gravest first, each with a way to what it is about. It must be closed: Close, Enter or Escape; a click on the map around it does not. The alerts stand in the alerts row as well. |
| **Alert** | The alerts row under the top bar, counted on the rail's pips. The default for every kind, so a game nobody has set behaves as before. |
| **Quiet** | The chronicle only: not in the alerts row and not counted on the rail. The Chronicle window's "This year" lists them under "Set quiet", each a row that goes to what it is about. |

The levels are kept in the browser's settings as two lists, `stopAlerts` and `hideAlerts` (the old "never show this kind", which was
Quiet in all but name, so nothing a player had hidden comes back). A kind found in both is read as Quiet. A right-click on a badge
still puts its kind away for the year only. Tested in `tests/WishAlertsGTests.cs`: every kind is an Alert by default and the row is
unchanged, a Stop kind's alerts go to the box and stay in the row, a Quiet kind's leave the row and are all listed for the chronicle,
and a kind moves cleanly between the lists.

## After End Year

Built 2026-11-28 (docs/VISUAL_SYSTEM.md, "The year's moments"); made quieter 2026-12-05 (above). A year's turn can kill the head's wife, give the heir a
daughter and bring a war, and all three used to arrive as rows of the year in brief. Now what stands in front of the desk
after End Year comes in this order, each waiting for the one before it to close:

1. **The seat passes**, if the head died or a sworn house took up the banner (`SuccessionInterstitial`). Its gold plate,
   Enter or Esc closes it.
2. **The year's moments** (`MomentCard`; Core's `YearMoments.Cards`): the grave moments of the year just ended for the
   player's line (weight `CardAt` or more: a death in the close family, war declared on the house, the seat or the last world
   lost), one card at a time and three at most a year, the seat passing counted among them. The seat passing comes first, then a
   death in the family or one the head mourns with, then the rest (`YearMoments.FamilyFirst`; round 4, dynast C8: a sister's death
   came second, behind a consul who hardly knew the head's name).
   Lighter moments are not cards (see "Quiet by default"). The kinds: a death of the head, the spouse, the heir, a child, a parent or a sibling; a birth to the head,
   a child of the head or the heir; a wedding of the head or a child; a child or the heir come of age; a war declared on
   the house; a siege laid on one of its worlds; a world or the seat lost; a rank lost; a suit or a charge brought against
   it. Each card has one gold plate; Enter or Esc closes it too, and no key reaches the desk behind it (a profile opened
   from a face on it closes first, on Esc). The rest of the year's moments are lines of the year in brief. The big moments
   (2026-12-05; docs/EVENTS.md, "The big moments") add a knife at the head or the main line, the head's own knife, and a war
   that was fought ending, won or lost, to the cards; a rank won, an election, a verdict and an old friend's death stay lines.
3. **The year in brief** (`YearBrief`), only when the player has set it to open each year (it is off unless asked for; the
   year in the top bar opens it at any time, and since 2026-12-24 a small notice in the corner, the last of the year's news, offers it): first the year's banner, the greatest of its moments (`YearInBrief.Greatest`)
   with its painting, its faces, its title and its line of prose, which opens where the moment can be seen as its line does;
   then the worst news of the year, in a red band; then the sections. Each moment is a line in it too, so nothing the cards
   said is lost when they close; a line the year made untrue (that someone is ill, when they died in the same year) is left
   out. A year with no moment has no banner.
4. No report steps forward by itself: the year's reports wait in the list (see "Quiet by default").

The year in brief and the first visitor are held while the cards stand, and given back when the last one closes
(`Index.razor`, `QueueCards` and `NextCard`). At the Academy, in the year a cadet passes out, and when the line has ended
there are no cards. The cards are drawn from what the year recorded (the deaths, the funerals, the news, the marriages,
the wars' accounts, the sieges, the docket, and the house's rank as each year opened); `tests/YearMomentsTests.cs` holds
them, and `tools/browser/moments.js` plays a start until a death and a birth have come and checks the order, the names and
the faces in a browser.

### The year's story in the window (2026-12-06)

The persona playtest, round 1 (B-01 to B-14, B-17; docs/EVENTS.md, "The year's story", says what Core reads):

- **A card's words.** Under the faces: why it happened (`Moment.Why`, Alegreya), the figures small under it (`Moment.Text`),
  then the kind's closing line (`Moment.Close`). A rank risen sets the house's arms beside the head (`[data-arms]`).
- **The cards close onto the brief.** The last card of the year opens the year in brief under it, whether or not the brief is
  set to open each year, so a gold plate ("Raise a glass", "Mourn her") closes the card and never the year. The banner opens its
  moment's card again over the brief, and closing that card comes back to the brief (`Index.razor`, `_replay`).
- **A moment that waits is seen.** While a card stands unseen, the outliner's Reports open with "A moment waits" and its title
  (`[data-moment-waits]`), which brings it to the front and closes what was opened over it. End Year reads "See moment" and does
  the same, and nothing more: once the moments are seen End Year is End Year again, and the year ends only when it is pressed.
  A card still waiting when the seat passes is made again for the new head, so "you" is the one who plays now (round 4, dynast B10).
- **The brief's parts.** The Senate section holds its votes and "The count" under small headings of their own (`[data-brief-part]`),
  the house's own motions first and bold, each vote opening the chamber's record. A banner's sentence is not said again under its
  section, unless other lines of the section lean on it: a death of the house stays at the head of the family's lines, above the
  posts it left empty and the purse that came to the head (round 4, dynast I28). An office left by a death told in its own line
  says what became of the office alone ("With Edric Thalen dead, the office of Admiral of the Reach falls vacant ..."), not the
  death again in other words (W21: "consul-elect, died at 59" beside "died a Senior Consul"); one the head had a tie with whose
  death is a card is not told again under The people (R6); and the count names a consul's chair nobody was chosen for (W42). In "The treasury over year N" the turn besides, the purse and the stores open with a chevron into their lines, which sum
  to the row (`[data-brief-besides]`, `[data-brief-purse-parts]`, `[data-brief-stock]`, `[data-brief-open]`).
- **The plinth shows the year's close.** The goods strip at the head of the brief shows each good as the year closed and its
  change over that year, not the live top bar.
- **How you came here.** The You window's Life tab, after the career, says how the played character came to where the story
  opens (`[data-came]`), for every written start and a custom one's background; it goes when another character is played.

## What came of an answer

Built 2026-11-28 from the review against Steam (docs/STEAM_REVIEW.md, item 7: "the answer box is plainer than the question"). After a
choice the painted window used to give way to a small dark box, "What came of it", which ended in "So be it" and read only the treasury,
legitimacy and strain, so it often confirmed fewer effects than the answer's chips had shown; and every report took three clicks (open
it, answer it, close the box) before the next could be opened from the list.

- **The answer stays in its window.** The painting, the cast and the head stay where they were; under them stand the answer given ("You
  answered"), **what came of it** as the same chips the choice showed but with the real figures that applied, and **what the chronicle
  wrote** in a quote block. Each chip has its own tooltip: the effect in words and what it stood at before and after. With nothing a chip
  can show changed, one line says so. "Read the report again" brings the prose back over it.
- **The figures are measured, not foretold.** `GameClient.Resolve` takes a picture of the house and the head before the answer and after it
  (Core's `Changes.Take` and `Changes.Since`): the year's pools, every store and the treasury to the single credit, the purse, legitimacy,
  strain, health, skills, the step in the service, the house's rank and its claims, wars begun and ended, worlds and provinces gained and
  lost, the house's people (a death, one taken in or gone, a wedding), each estate's regard, the magistrates' trust, and what each person
  thinks of you. The chips are `StakeItem`s, the kinds a choice's chips are drawn from (`ChoiceStakes.Items`), drawn by
  `Components/EffectChips.razor` for both; `tests/AnswersTests.cs` holds that every chip a choice showed whose figure was to move is said
  again in what came of it.
- **One way on.** Under it, one gold plate: **Next report** with the next unanswered report's title (the next in the list's order that can
  be answered, after this one and then from the top), which opens in the same window; on the last, **Back to the map** (or to the window
  that was open behind it, "Back to the Office"). Enter does the same; Escape closes the window, as it closes any report. A report opened by
  Next counts as shown for Enter's walk of the year.
- **Kept for the year.** What came of each answer is kept with its report (`GameClient.AnsweredOf`), so an answered report opened again from
  the list says it again. It goes when the year ends or a save is loaded; Undo, which loads the year as it opened and does the other acts
  again, has each answer done again say what came of it afresh. A report answered before a save was loaded shows its answer and the way on.
- **An act from another window** (`GameClient.ExecuteTold`: a duty done, a fleet laid up) still says what came of it in the box over the
  game (`ConfirmBox`), now with the same chips and the chronicle's lines. A new question asked (`GameClient.Ask`) puts that box away,
  so it never comes back over another window once the question is answered (round 4, dynast B3, newcomer W22).

Counted in a browser on The Old Lion (seed 1), the year after the first End Year, three reports (`tools/browser/answers.js count`, on the
build before this work and after it): **10 clicks before, 8 after**, and the same by the keys (Enter, a digit, Enter). Before: close the
year in brief, then for each report open it, answer it and close the box. After: close the year in brief, open the first report, then
answer, Next, answer, Next, answer, Back to the map. Hooks: `[data-outcome]` (what came of it, in the window), `[data-outcome-chips]` and
each chip's `[data-chip]` (its kind), `[data-written]`, `[data-outcome-ok]` (the way on, `data-next` "report" or "back"), `[data-read-again]`.

## The answers the game waits on

Built 2026-11-28 with item 7 (docs/EVENTS.md, "Answers the game waits on", says what they are and how Core builds them). Many things the
game waits for were only alerts: a house that asks you to step down, a suitor's offer, kin asking leave to marry, a suit or a charge
awaiting a plea, and the rest the table in docs/EVENTS.md lists. Each is now a report of the year:

- It stands in the outliner's list and the Office with the year's reports (`[data-report][data-question]`, the key of what it is about),
  its state line its deadline ("Answer by the end of year 34") and its tooltip what comes of leaving it. It opens in the event window like any
  report, its kicker "Waiting on your answer", the other party in the painting; its answers are numbered choices with their chips, and a
  locked one says why. Under them: Set it aside, the deadline (`[data-due]`), and a link to the window where it is answered in full
  (`[data-question-go]`: other terms for a match in Dynasty, the courts on the Senate, a world on the map).
- Its answers are the commands its window uses (`TurnController.Answer`, carried out through the command bus as the window's are), so
  answering in the report or in the window is the same act, and what came of it stands in the window as for any answer. Answered in its
  own window instead, it leaves the list.
- The alert for it opens its report (an alert's `Go` is `report:` and the question's key; `Index.Go`), and Enter's walk of the year opens
  it as it opens a report. End Year's tooltip names each one whose time runs out with the year, and what comes of leaving it, and
  each of the year's duties still waiting (the seat in the Senate, the desk, the office's charge: their alerts' lines), as a reminder
  that never asks (round 4, veteran C6: the seat went unspent in a busy year and only the next brief said "Absent").
- Undo takes an answer back as it takes a report's back: the year is loaded as it opened and the acts are done again, an answer to a
  question found again by its key. A save made in the middle of the year keeps the questions in their order, an answered one with what it
  said (`World.MidYear.Questions`).

`tools/browser/answers.js` answers three reports in a row in one window, by a click, a digit and Enter, reopens one, takes the last back
with Undo and walks it by Enter; then plays on until the game waits on an answer, opens it from its alert, reads its deadline, answers it
in its report, and checks it is still answered after a save, a reload and Continue. Pictures: `answers-*.png`.

## The first years

Built 2026-11-28 from the review against Steam (docs/STEAM_REVIEW.md 5): the tutorial on the real screen. What it is and what ticks each
step is in docs/ACADEMY.md, "The first years"; this is how the client does it.

- **A first game.** The page reads `praetoria.firstyears` and `praetoria.primer.seen` as it starts (`Index.razor`, `FirstYearsCheck`): a
  browser with neither is a newcomer's, and so is one whose first game's list is still `on`. `GameClient.FirstGame` then begins the list
  in a new saga (`Start`, `StartCustom`); a saga that opens at the Academy begins one whatever the browser has done, and the cadet's choice
  of course decides it. The key turns `on` when a list first stands and `done` when one ends (every step done, put away, the third year
  over, or a cadet who asked only to be briefed). The browser scripts that set `praetoria.primer.seen` to skip the primer therefore play as
  before, with no list and no labels; `tools/browser/firststeps.js` sets nothing and plays as a newcomer.
- **The list** is `FirstYears.razor`, the first section of the outliner, fed by `GameClient.FirstSteps()` (`FirstStepsProjection`, built
  apart from the court's projection, so a window opened does not rebuild that). Hooks: `[data-first-years]` (with `data-done` and
  `data-of`), a row per `[data-step]` with `data-step-done`, `[data-show-me]`, `[data-first-years-close]`, `[data-first-years-done]`.
- **What was opened.** The docked window's host cascades its id as `Window`, and the shared `Tabs` part calls `GameClient.Saw(window)` and
  `Saw(window + ":" + tab)` as it shows a tab; `GalaxyMap` calls `Saw("map")` when a world is picked. `Saw` is not an act of the game: it
  changes nothing the rules read, and `GameClient.Undo` carries it, and the acts, over the year it loads again.
- **Show me** opens the window through the shell's own way to a place (the outliner's `OnGo`), then asks `praetoriaGuide.ring(selectors)`
  (`js/guide.js`) to light the controls the step names (`FirstYears.Selector`: a rail socket, a tab, the motion's vote, a world's Build,
  the Exchange's order bar, the picked fleet's order bar, the first unanswered report). The ring is drawn in a layer of its own over the
  page (z 45: over the top bar, under the boxes), looks for its control again each frame so one drawn later or drawn again is followed,
  waits under a box or an event window, and goes out on a press of its control, on Escape, after twelve seconds, or when a step ticks.
  `praetoriaGuide.lit()` says what is lit and whether the ring covers its control, for the scripts.
- **The primer points** with `praetoriaGuide.spot(selectors)`: the union of the parts is left lit and ringed, the rest dimmed by the
  spotlight's own shadow; the primer's veil gives up its dim and stands over the top bar (`.box-veil.hb-point`), and the box stands aside
  from the part (`hb-low`, `hb-left`). `[data-primer-page]`, `[data-primer-points]`, `[data-primer-steps]`, `[data-pin-first-steps]`.
- **Rail labels**: `FirstYearsCheck` gives the shell the labels' state as shown, the player's choice or the first game's own.
- **A short screen** (under 820 pixels tall, as 1366 by 768): the list keeps to one line a step and the steps already done step
  aside (its head still counts them), so the reports under it fit above the console (`css/win/firstyears.css`).
- **The Academy**: a lecture folds to its few lines with **Read more** (`[data-lecture-summary]`, `[data-read-more]`,
  `[data-lecture-full]`); a report card each term (`TermCard.razor`, `[data-term-card]`), at the head of This term, under So far, and
  on the passing-out card with the line that the four terms go on as the list (`[data-first-years-told]`).

`tools/browser/firststeps.js` plays The Old Lion and The New Man as a newcomer: the primer points page by page, every step is done through
the real controls after its Show me has lit them, each must tick, the list survives a save and reload and being put away, and the labels
answer to Options; `firststeps.js shots academy` plays The Academy's year and its lectures and cards. Pictures: `firststeps-*.png`.

## The tutorial

Built 2026-12-11: **Learn to play** on the title, a guided saga with the steward's coach in the aim's place (docs/TUTORIAL.md, which has
the whole of it). In the client: `GameClient.StartTutorial` begins it (the start and seed from `content/tutorial/tutorial.json`, battles
by hand); `GameClient.Coach()` is the coach for `Coach.razor`, and `CoachNext`, `CoachSkip`, `CoachBack`, `CoachFold`, `CoachQuit`,
`CoachClose` and `CoachDid` move it; `GameClient.Saw` tells it what the client saw (a window, a tab, the map, a fleet, the odds, the year
in brief closed). `Index.razor` puts the coach where the aim stands, keeps the primer and the first years' list away while it runs, and
opens the year in brief after End Year when the coach's step is to read it. The held ring is `praetoriaGuide.coach` (js/guide.js), the
plate's room `coach-tight` and `--coach-max` (js/shell.js). `tools/browser/tutorial.js` plays it from the title to the closing card.

## The map when the browser takes its graphics away

A browser may take a page's graphics context away: a laptop that sleeps, a driver that restarts, too many tabs. The map
used to stay black after that (docs/PLAYTHROUGH.md, S79). Now nothing is drawn while the context is gone; when the
browser gives it back the map is sized and drawn again; and if it is not given back within two and a half seconds the
whole map is built afresh on a new canvas, looking where it looked, with what was picked still picked
(`praetoriaSpace.rebuild` in `js/space.js`; it tries a few times, then leaves the screens to work without the map).
Both ways were tried in a headless browser by taking the context away with `WEBGL_lose_context`. The other drawn scenes
(the Office, the portraits' frame) have not been given the same care.

Found while in that file and fixed: the map's "Back to your seat" button had done nothing since the seat was first
stored under the same name as the function that goes to it.

## Offline

Built 2026-11-28 from the review against Steam (docs/STEAM_REVIEW.md 11). three.js came from jsDelivr and the three faces
from Google Fonts, so with no internet the map stayed black and every word was in the browser's plain serif. Both are now
kept in the game, and the page asks nothing of any host but the one that serves it:

- **three.js r160** (MIT) in `wwwroot/js/vendor/three/`: the project's own minified module build
  (`build/three.module.min.js`, the same 416 exports as the module the page loaded before) and the ten addon files the
  scripts import and those import in turn, at their package paths (`examples/jsm/postprocessing/`, `shaders/`,
  `environments/`, `renderers/`). The import map in `index.html` points `three` and `three/addons/` at them with
  `./` addresses, which resolve against the page's `<base href>`, so the GitHub Pages build finds them too.
- **The fonts** (SIL Open Font License 1.1) in `wwwroot/fonts/`, declared by `css/fonts.css`: byte for byte the latin
  files Google Fonts served for the old link, from the Fontsource packages on npm. A variable file where several weights are
  asked for (Alegreya roman; Grenze and Alegreya Sans are a file a weight), a
  fixed one where one is (the two italics), each weight declared on its own as Google declared it, so nothing on the screen
  changes. Only the latin subset: no letter in the game's text is outside it. `fonts/README.md` lists each file, its package
  and its hash; each licence is beside the files.

The site grows by about 0.8 MB: three.js 671 KB and its addons 34 KB (174 KB compressed, as a server sends them), and four
font files 117 KB (a woff2 is compressed already). A first visit fetches less than before: the minified three.js is 166 KB
compressed against 256 KB for the module jsDelivr sent, and the fonts are the same files.

"Offline" means the game needs nothing from the internet once it is served from this machine (a local server, a desktop
wrapper): it is not yet a web app a browser installs, so a browser that has never loaded it needs its server once.
`tests/OfflineTests.cs` holds that nothing in the page, its sheets or its scripts is loaded from another host, that every
module the map and the rooms import is in the game, and that every face is declared from a file that is there.
`tools/browser/offline.js` plays it in a browser with every request to another host refused (below).

## It handles like a game

Built 2026-11-28 (docs/STEAM_REVIEW.md 11): Ctrl+A turned the whole screen blue, pictures and words could be dragged, and the
right button opened the browser's menu. `css/handling.css` (linked before `app.css`; its rules carry the weight they need) and
`js/handling.js` (after the import map) take away what gives a web page away. The script only ever says no to the browser's own
action and never stops an event, so every listener of the game still hears it.

- **Selecting words** by a drag, a double-click or Ctrl+A: `user-select: none` on the page, and Ctrl+A and `selectstart` refused
  outside a field. Nothing turns blue; what is selected in a field is brass (`::selection`).
- **Dragging** a picture or a link: `dragstart` refused, `-webkit-user-drag: none`.
- **The browser's menu** on the right button (`contextmenu` refused), and the callout of a long press on a touch screen.
- **The I-beam** over words: the page's pointer is the arrow (`cursor: default`); a field keeps its I-beam.
- **The tap highlight**; the page's rubber band and the swipe back a page on a touch pad (`overscroll-behavior: none`); a touch
  on the map or the minimap is the map's own (`touch-action: none`), so a finger drags it.
- **The ring left after a click**: only `:focus-visible` draws one, so every ring the keyboard brings stays, and so does a field's.
- **Zooming the page** by Ctrl with the wheel, by a pinch on a touch pad (which comes as the same), by Safari's pinch, and by Ctrl
  (or Cmd) with + or -: the game has its own text size in Options. Ctrl+0 is left alone, so a page zoomed before goes back to
  its own size. A pinch on a touch screen still zooms: that is the desktop wrapper's to stop.
- **The browser's own keys**: find (Ctrl+F, Ctrl+G, F3), print (Ctrl+P), save the page (Ctrl+S), open a file (Ctrl+O), help
  (F1) and caret browsing (F7). Reload, full screen (F11), the developer tools and the keys a browser keeps for itself (a new
  tab, closing one) are left alone.
- **Back and Forward**, which would leave the game and what was done since the last save: Alt with Left or Right outside a
  field (on a Mac, Cmd with an arrow or a bracket), and a mouse's side buttons (refused on `mouseup`, which Chromium honours; in
  a field the keys move the caret as ever). A reload or a closed tab still leaves the game (see the review's record).
- **A file let fall on the page** (an exported save, say), which the browser would open in the game's place: refused, except on
  "Load a save file" on the title, which loads it as a click would; words dragged out of a field may still fall in a field.
- **The middle button's scrolling**, the spell checker's red line under a name, and the offer to translate the page (a
  translation rewrites the words under Blazor and breaks the page): `translate="no"` and `spellcheck` off on the page.

What stays: a field to type in (the name, the seed, the handbook's search, a fleet's new name, the workshop's fields) keeps the
I-beam, selecting by mouse and keys, Ctrl+A within it, copy, cut, paste and its own right-click menu. The right button on an
alert still puts its kind away for the year (`AlertsRow`, Blazor's `@oncontextmenu`). On the map the wheel zooms and any button
drags; a right-click sends the picked fleet, or with none picked picks what a left click would (`js/space.js`; see "The map's
keys and search"); Page Up and Page Down zoom; the digits, Enter, Esc, ?, Home, H, F, N, W A S D and the arrows are the game's,
and so are Ctrl+F (the console's search in place of the browser's find) and Ctrl+Z outside a field (`index.html`, `js/shell.js`). The one cost: as the page may refuse a turn of the
wheel, the browser asks it before it scrolls a window, and the answer is one comparison.

`tools/browser/offline.js` checks all of it with every request to another host refused: the title, the creator, the map and
the House window in the game's three faces (each face the page has met is loaded, none failed, and a line set in each measures
as that face and not as the fallback), the map drawn (lit points on the free map, not black) and still zoomed by the wheel and
panned by a drag; Ctrl+A, a double-click and a drag across words selecting nothing, a portrait not dragging, a right-click on
the title, the map and a face opening no menu, the arrow over words, Ctrl with the wheel, + and - held; typing, Ctrl+A,
copy, paste, Shift+End and a double-click in the name field, a number typed over the seed; no ring after a click and one for
the keyboard; a file let fall on the title refused and taken by "Load a save file"; the request to keep the storage, the Saves
window's warning and its Export; a right-click on an alert putting it away for the year (the first year of The Old Lion has
none, so the script ends it first); Alt with Left and a mouse's Back button (sent through the DevTools protocol) leaving the
game where it is; every face loaded from the game's own files, nothing asked of another host, and no error in the page. On the
original build 38 of its 58 checks fail, and its mouse's Back button leaves the game for the blank page behind it.
Pictures: `offline-title.png`, `offline-creator.png`, `offline-name-field.png`, `offline-map.png`, `offline-window.png`,
`offline-saves.png`.

## The map's keys and search

Built 2026-12-05 from the playtest of the map (docs/QOL_PLAYTEST.md, items 4, 5, 10, 20, 21, 23 and 24, and bug 13). The
logic is in Core (`Presentation/ShellKeys.cs`, `Places.cs`, `Outline.cs`, `MapModes.cs`; tests in `tests/MapAndKeysTests.cs`);
the page only shows it.

- **The rail's keys stand in one order.** Each window has its own key whatever the role puts first on the rail (the
  table under "Settings"); before, the keys followed the rail, so a soldier's 1 was a senator's 3. The same key with its
  window open closes it, back to the map (`ShellKeys.Press`). With a report open the digits still pick its answers.
- **Ctrl+Z** takes back the last order, as Undo on the top bar does. In a field it is left to the field.
- **Moving about.** The arrows and W A S D move the map while held, about nine tenths of the view a second at any zoom
  (`js/shell.js` holds the keys, `Galaxy.nudge` moves; a box in front holds them). Home or H goes back to your seat from
  any window. F picks your next fleet, in Military's order, and brings it into view; Shift and F the one before
  (`GalaxyMap.CycleFleet`).
- **The right button sends.** With a fleet of yours picked, a right-click on a world sends it there, as Send on the order
  bar does: on a star, on a fleet lying at a system, and inside a system on its gates or anywhere in it. A voyage of
  three years or more is asked about first, as before. The bar stays to say where it is bound and the year it arrives,
  with the odds known there and the supply forecast. With no fleet picked a right-click picks as a left click does; a
  drag with the right button does not move the map.
- **The fleet's orders on its bar.** Orders, on the picked fleet's bar, opens the main orders of its card in Military
  without leaving the map: its stance, drill, lay up, detach a guard, fold in another fleet lying with it, and a campaign
  on the picked world when you are at war with its holder.
- **Find a system or a world.** The box on the console (Ctrl+F from anywhere; the browser's own find is refused) finds a
  place by any of its names, the system's, its world's or its holding's, yours first (`Places.Find`). Enter goes to the
  lit one and picks it, the arrows move down the list, Esc leaves it.
- **A holding named with its system.** Where a holding's name differs from its system's it is called by both, "The
  Lion's March · Greywater", in the outliner and in the alerts (`Places.Holding`), and on the map its name stands in
  smaller letters under the system's (`Places.Under`).
- **The outliner's rows.** A fleet's row says what it is doing ("To Cinder Gate, there in year 2", "In battle at…",
  "Besieging The Gate Fortress · Cinder Gate, 1 of 4 years", "Laid up at…", "At…"), its readiness and supply under that
  (amber for readiness under 50 or supply falling, red for supply low), and its hulls (`Outline.Fleet`); the section's
  head warns of a battle or of supply. A holding under siege says by whom and how far. **Under construction** lists what
  your house is building, with the years left and whether it is paused, stalled for an unpaid instalment or hastened,
  read from the engine's construction state (`Outline.Rising`); a row goes to its system.
- **Enter after a box.** For half a second after a box in front closes (the menu, a question, a report, a card), Enter
  is not heard (`ShellKeys.EnterHeld`), so a second press meant for the box does not end the year.
- **Hulls by the count.** A shipyard lays down several hulls of a class in one order, up to what the treasury pays for
  now and never more than 20, by a stepper beside the class (`RaiseFleetCommand` with a count).
- **The war's goal in its declaration.** The box that asks before a war is declared lists the war's goal: up to six
  worlds of the house's, nearest your seat first, or "No goal yet" (`ConfirmAsk.Choices`; `DeclareWarCommand.Goals`).
  See docs/GALAXY.md, "Map modes and orders on the map". The war's alert opens Military's Wars tab, where its score and
  the terms of peace now stand first.
- **The plates over the map (bug 13).** The map's layer is a stacking context of its own, so nothing in it can be drawn
  over the aim, and the picked fleet's bar was hidden under it. The bar now stands below the aim and any badge beside it,
  measured each frame (`--ob-top`, `layout` in `js/shell.js`), and while a fleet is picked the aim keeps to one line.
  Where there is no room beside the aim for the alerts (under 18rem: a narrow screen, a window open), the alerts row goes
  under the aim at the free map's full width (`alerts-under`), so no badge runs over the outliner.

`tools/browser/mapkeys.js` checks it in the browser: each key beside its window and in the fixed order, a digit opening
and the same digit closing; the map moved by held keys and Home bringing it back; F picking fleets; the search finding a
world and Enter going to it; a right-click sending the picked fleet, the bar and the outliner's row saying the year it
arrives, and Ctrl+Z taking it back; the bar's orders setting a stance and Ctrl+Z putting it back; the three overlays on
and off with their key; a holding's name under its system's; Enter not heard just after the menu closes and heard half
a second later; a war declared with its goal and its alert opening the Wars tab; and at 1920 by 1080, 1600 by 1000,
1366 by 768 and 1280 by 720, with the system's window open and shut, the bar clear of the aim and no badge over the
outliner, the aim or the bar.

## Tooltips

Every window keeps its detail in tooltips, so they are the game's own and not the browser's (`js/tips.js`). Anything with a
`title` gets one: a heading when the text has one, a row a line for a breakdown.

**A tooltip may hold a tooltip.** A word of the game's own (legitimacy, clout, a bench, a war score: the 74 terms of the
glossary in `content/academy/academy.json`) is underlined where it stands in a tooltip. The tooltip stays while the
pointer is on it, and resting on the word opens what it means beside it, level with the word. That one may hold words
too, four deep at most. Each word is underlined once in a tooltip, five at most, never the word the tooltip is itself
about, and not the everyday ones (year, world, fleet, the Senate) that would mark every line. A label in a window
that is exactly one of the glossary's words explains itself the same way, and so does anything given `data-gloss="id"`.

They are placed by **Floating UI** (MIT, 1.8.0, kept in `js/vendor` and not loaded from a CDN: the detail of every
window must work offline). A tooltip opens beside the pointer, or under the thing itself when it was reached by the
keyboard; it is turned over or slid along when the edge of the screen is in the way and is never taller than the room
there is. They close when the pointer leaves, on a click elsewhere, on scrolling and on any key.

`tools/browser/tooltips.js` checks it in a real browser: a tooltip, one inside it and one inside that, all wholly on the
screen, closed on leaving, turned upward at the foot of the screen.

## The seed of a new saga

Each new saga rolls its own seed as the title screen opens (1 to 99998), so a restart is another world: other houses,
other first reports, other deaths. The seed stands on the new-saga panel, where it can be read, typed or thrown again
(the dice beside it), and the same seed with the same choices makes the same saga. `?seed=N` in the address fixes it;
the browser scripts open the game through `tools/browser/address.js`, which asks for seed 1, so each script plays the
same world on every run (`CreationScreen.SeedAsked`).

## Money settings at the start of a game

The creation screen has **Making money** (`[data-setting=money]`: lean, standard, generous, lavish, with a line under it
saying what the chosen one does) and **Begin with** (`[data-setting=boosts]`, a tick box for each boost, `[data-boost]`).
`GameClient.Start` and `StartCustom` take them; `MoneySettings.Begin` gives the boosts once. A game at any setting but
Standard, or begun with a boost, shows `[data-money-settings]` at the head of the House window. docs/MONEY.md, "Settings".

## Money on the screens

A house's books are in hundreds of credits and every screen shows credits (docs/MONEY.md). Nothing in a page prints a
number of credits itself: `Money.Show(n)` for a figure, `Money.Signed(n)` for a change, `Money.Credits(n)` with the
word, `Money.Of(key, n)` in a loop over every resource, `Money.Held(treasury)` for a treasury to the single credit,
and `Money.Coin(n)` only for what is already single credits (the court's wages). Where an amount is typed (a sum moved
between purse and treasury, an offer for a venture, the creator's starting credits) the box takes credits and the command is
given hundreds (the purse's box takes any sum and moves the nearest hundred, `Money.ToBooks`). A test (`MoneyTests`) reads every
`.cs` and `.razor` file and fails on an amount written beside the word "credits" without `Money`. Picture:
`tools/browser/shots/money-ledger.png`.

**One figure for one thing** (2026-11-29, docs/STEAM_REVIEW.md 8; docs/MONEY.md, "Which year a figure belongs to"):

- **What a treasury holds** is written by `Money.Held` (to the single credit, the true minus below nought), and what it would hold
  after a change by `Money.HeldAfter`. `Money.Signed`, `Money.SignedOf` and `Money.Exact` write a loss with the true minus. A test
  (`NumbersAgreeTests`) fails on a treasury written from its hundreds alone.
- **The top bar's small figures are the year ahead** (`GameClient.YearAhead()`, Core's `YearAhead`), and say so in words at the end of
  the treasury's well, "The year ahead" (`[data-year-ahead]`, gone with the small figures when the bar folds). Each store
  (`.res[data-res]`) has every line of its year ahead in its tooltip, the smallest together with their sum, ending "The year ahead:" and
  the small figure. The well itself has no tooltip of its own any more.
- **The year in brief** draws the treasury over the year just ended as its own section (`[data-brief-treasury]`): the three parts of last
  year's accounts (`[data-brief-part]`, with `data-by` to the single credit), the change (`[data-brief-change]`), and a line that the top
  bar's figures are the next year's, the year ahead (`[data-brief-ahead]`). The plinth's stores give the same three parts in their tooltips.
- **The House window** names its three yearly figures: the plinth is "Treasury" over "+700 year ahead" (`[data-house-ahead]`, `data-house-clears`)
  with a tooltip that adds up (takes in, spends, clears a year, this year only, the year ahead); the Ledger's "Clears a year"
  (`[data-led-clears]`), "The year ahead" (`[data-led-ahead]`) and "At the year's end" to the single credit (`data-yearend`); the
  Estate's land section ends on the land, everything else, what the house clears and the year ahead (`[data-land]`,
  `[data-estate-clears]`, `[data-estate-ahead]`); the stores' column is "The year ahead", as the bar has it. "Last year" gives the same
  three parts as the brief (`[data-last-year]`).
- **The Exchange** heads its price column "Market price"; a good's tooltip gives the market's price, what you pay a unit and what you
  get for one, and how each is made from it; the order bar says "you pay N a unit · you get N a unit" (`data-quote-pay`,
  `data-quote-get`); Buy and Sell carry the lot to the credit (`data-lot-buy`, `data-lot-sell`, `data-lot-unit`, `data-lot-count`).
- **The purse** (House, Purse): a sum typed in credits (`[data-purse-sum]`), "Put N in the treasury" (`[data-purse-put]`) and "Take N
  into your purse" (`[data-purse-take]`), and the sums in one click (`[data-purse-pick]`: clear the debt, all or half of the purse, half
  or all of the treasury). When the house is in debt and the purse could clear it, a line heads every tab of the House window
  (`[data-purse-could-clear]`) with its Clear the debt plate (`[data-clear-debt]`).

`tools/browser/numbers.js` plays The Old Lion and The New Man and checks each of these on the screen.

**The ledger and the money trap** (2026-12-05, docs/QOL_PLAYTEST.md 18 and the map's playtest; docs/MONEY.md, "The ledger's goods,
and the year's turn besides" and "When the money traps itself"):

- A ledger line with goods has a chip with what they are worth at this year's prices (`.hs-led-worth`, `data-led-worth`), and a row
  under the lines gives the year with the goods counted (`[data-led-whole]`). The standing orders have their own caption and lines
  (`[data-led-orders]`). Last year's "turn besides" has its lines under it (`.hs-fall-subs`, `[data-besides-lines]`, `data-besides-sum`);
  they are not `.hs-fall-v`, so the parts that add up to the change are still three.
- Idle wealth is a note in the Ledger (`[data-idle-wealth]`) with a link to Found a venture. When the steward would draw on the purse
  with leave, a line heads every tab of the House window (`[data-purse-would-help]`) with the plate that gives it; the leave itself is a
  row of the Purse tab (`[data-purse-sec=leave]`, `data-purse-leave-on`).
- A Begin or Found plate whose yearly shares would take the year ahead below nothing has the class `warn` (amber), the whole cost on
  it ("6,000 in all") and the warning in its tooltip. It is never locked for it.

## Lists that sort and filter (2026-12-05)

From docs/QOL_PLAYTEST.md 8, 9 and 20. Every `DataTable` whose rows a player compares sorts by its heads: the House window's build
list, the Exchange's goods, companies, ventures for sale, Found a venture and belt claims, the Purse tab's shares, Military's fleets
near and the navies, the Academy's houses, and the parts sheet. The Houses screen kept its own sortable heads.

- **`TableSort`** (`src/Web/Components/Ui/TableSort.cs`) holds a table's key and direction. `Th(this, key, tip, cls, firstDesc)` gives a
  head's attributes (`class="sortable"`, `here` and `asc` or `desc` on the head sorted by, `data-sort`, `data-sorted`, `aria-sort`,
  the click); `Order(rows, (row, key) => value)` sorts, stable, with nulls last. A first click sorts a figure from the most down and a
  name from A; a second turns it round. The arrow is CSS (`.ui-table th.sortable.here::after`).
- **Filters** sit above a table in `.ui-filters`: `Check` and `Select` from Ui. The build list has Possible now (on by default) and the
  kind (`.hs-build-filters`); Found a venture has possible now, the trade, the region and "never pays back" (`[data-found-filters]`);
  Worlds has Yours only (`.wl-mine-only`).
- **The build list** (`[data-build-table]`): a row a thing (`data-build-row`, `data-yield`, `data-payback` with −1 for never,
  `data-cost-worth`), locked rows with what each lacks. By default it sorts by payback, the quickest first.
- **Found a venture** (`[data-found-table]`): a row a kind (`data-found-kind`, `data-found-places`), the place chosen in the order bar.
  Belt claims within reach come first, with their lanes (`data-claim-lanes`).
- **Standing orders** on the Exchange: under the goods table for the good picked (`.ex-standing`, `data-standing-for`, `data-standing-on`
  as `buy:N` or `sell:N`; `[data-standing-give]`, `[data-standing-stop]`), and the house's orders in their own section
  (`[data-standing-orders]`, a row each `[data-standing-order]`).
- **`ShortfallBuy`** (`src/Web/Components/ShortfallBuy.razor`) is the "Buy the shortfall" plate. The caller passes what the thing asks on
  the day (`Shortfall.Now`) and its refusal; it shows only when want of goods is what stops it, with the price on the plate
  (`data-shortfall`, `data-shortfall-cost`). It is on the build list, the system panel, Found a venture and Military.
- **Military with no hull** says what really stops one (`Shortfall.HullBlock`: the materials, the credits, a shipyard, a world) and links
  to where it is answered (`[data-hull-block]` holds the place: the Exchange's good, the ledger, the worlds), with Buy the shortfall when
  goods are the want.

`tools/browser/sorting.js` checks the build list's figures, heads and filter, the goods sorted by price, a standing order given, listed,
in the ledger and stopped, Found a venture by kind, and Worlds Yours only.

## The court's page

House, *The court*: the seven positions of the house's own court as cards (docs/COURT.md). `CourtPanel.razor`;
`[data-court-panel]`, a card per `[data-position]`, offers under `[data-offers]` with `[data-hire]`, relatives with
`[data-appoint]`, `[data-dismiss]`. Unpaid wages are an alert that opens it (`house:court`). Picture:
`tools/browser/shots/court.png`.

## The council's page

House, *The council*: six posts as cards (docs/HOUSEHOLD.md, "The council"). The outliner has one line that opens it,
and shows a seat among the alerts only when it is urgent (`AdvisorReport.Urgent`). Picture: `tools/browser/shots/council.png`.

## Words

A count is said as a person says it. `Counted` (in the core) writes "1 hull" and "4 hulls", "3 more years", and gives
the verb that agrees ("1 seat is counted", "4 seats are"). About 170 lines across the game used to write "hull(s)" and
"year(s)"; none does now, and a test reads the source to keep it so.

**One fact, one figure** (2026-11-29, docs/STEAM_REVIEW.md 8, "Numbers disagree"). What the critics saw, and what holds it now:

- **The houses are counted one way.** `TheHouses` (Core) is every house on the rolls, of the Reach or gone into a state of its
  own, and never the raiders or a nation beyond the Reach. The House window's "of 31 houses" left the five nations out while the
  Senate's "36 houses" and the Houses window counted them in. Now the House window's ranks and its wealth table, the Senate, the
  Houses window, the Chronicle, the map's legend, the orders' ranks, the start card and the adviser all count `TheHouses`. Where a
  screen counts fewer its words say so: the Senate says "29 of the 30 houses sit" when one has broken away, and names it. The nations
  are listed apart, under the Houses window's standings, and are named in the tooltips that count the houses.
- **A word follows its figure.** `Regard` (Core) is the one scale of words for what someone thinks of you: devoted, a friend, well
  disposed, leaning your way, indifferent (at nought only), leaning against you, cool, hostile, an enemy. The profile card, the
  Houses window and the Academy's houses use it. A house has two figures and they are said apart, labelled: what its head thinks of
  you, which is what the house acts on (how it leans on a motion of yours, whether it makes war on you, the price it trades and lends
  at), said first and large; and what the rest of the house think of you on average, smaller beside it. The Houses window used to
  say "thinks nothing of you" beside "+11 toward you" (the average of all its people) while its head stood at −78.
- **"a/b" only for a part of a whole** (docs/VISUAL_SYSTEM.md 4.3): legitimacy against what the next rank needs is "Legitimacy,
  80 needed" on the House window and a plain figure with the need as the meter's tick on the Senate, never "26/10".
- **A number in words is made from the figure.** `Counted.Word` and `Counted.Nth` ("sixteen", "tenth"); the title's start card
  reads `Scenario.AgeAtStart`, the age the game plays (an Academy start enters its cadet at `AcademySystem.EntryAge`), for its figure,
  its words and its portrait.

`tools/browser/facts.js` checks all of it on the screen; `tests/FactsTests.cs` holds it in Core, and the content check refuses a
start whose words give its protagonist another age than its data.

**A word beside every figure** (2026-12-05, the persona playtest, wish 11, P4: "a column of +2 −1 +4 +4 +4 with icons only"; "the
background cards show their numbers with icons only"; "−2 influence, shown as an icon only"). A figure drawn with a glyph says what it
counts in a short word beside it, in the labels' small muted ink (`.fw`), and its tooltip still says the whole of it. The words come
from one table, `FigureWords` (Core), so a store reads the same everywhere: "credits", "clout" (the house's store), "influence" (the
year's pool), "action" or "actions", "agent" or "agents", "helium-3", "rare earths", "legitimacy", "strain", a skill by its name, an
estate by its name, "regard" for a face's figure. Where it shows, screen by screen:

| where | what it says |
|---|---|
| Top bar | each store's name under its glyph and figure ("Credits", "Purse", "Clout", "Helium-3", "Influence", "Actions", "Agents"), in 12px. Folded (under 1500 of the interface's pixels, or when the bar will not fit) the names go to the tooltips with the yearly changes; the opened pools plate keeps them. Measured with `tools/browser/wishg.js` on The Old Lion (it logs what the bar needs each year, with its names and without): the whole bar holds unfolded at 1600 by 1000 with all twelve names through the first three years, with little to spare, so a screen narrower than 1600 at 100 percent may fold it. The bar grows with its figures and their changes, and when they will not fit it folds as it did before the names. |
| New saga, background cards | "+12 legitimacy", "+200 credits", "+1 tactics", "+5 strain" (`Workshop.BackgroundFx`); a venture's yields "+3 materials a year" |
| A report's choices, what came of an answer, what came of an act or a duty | every chip with a number: "+12 legitimacy", "−2 influence", "+4 loyalty", "+2 commons" (`EffectChips`, `FigureWords.Of(StakeItem)`); a chip that is a word already ("Step up", "War", "Weds") needs none |
| Every plate with a cost | the cost's word after its number, from its glyph: "2 influence", "1 action", "1,200 credits in all", "12 manpower a year", "300 from the purse" (`Plate`, `FigureWords.With`); a cost of years or lanes keeps its own words |
| Rows' figures (`Cell` and the cells drawn by hand) | "credits a year", "worth", "loyalty", "prosperity", "citizens", "hulls", "administration", "allegiance", "lawlessness", "votes", "sway", "marks", "dues", "slots" |
| The outliner | a fleet's "12 hulls" |
| The Laws window, edicts, local law | "2 influence", "6 influence to spend", "3 years" |
| The Office, the Senate, the courts, courtship, education | a skill's name beside its figure, "votes", "credits", "clout", "regard" |

The build list on the House window is the one place that keeps to the glyphs (`Mini` without `Words`): seven columns, each named in
its head, and each row's tooltip says its cost, yield and keep in words; a word beside every good would not fit. The shipyard says them
(see docs/MILITARY.md, "The shipyard"). `tests/WishLabelsGTests.cs` holds the table: every number a report's choice shows in five
starts over three years has its word, and the word is the one its tooltip says.

## Running and testing it locally

```bash
dotnet publish src/Web/Praetoria.Web.csproj -c Release -o out
cd out/wwwroot && python3 -m http.server 8112
```

Then open http://localhost:8112/. For QA without a display, a Playwright script that starts a run, answers every report
with a random available choice for N turns, visits every tab, moves a fleet, saves, reloads and continues is the loop the
development sessions use; it screenshots each screen and fails on any console or page error. `tools/browser/sizes.js` runs the
main screens at 1280 by 720, 1280 by 800, 1366 by 768, 1920 by 1080 and 2560 by 1440, each at the interface's size that fits it,
and fails on anything off the screen, cut, under something else or overlapping (see "The interface's size").

## Deployment

`.github/workflows/pages.yml` publishes `out/wwwroot` to the `gh-pages` branch on every push to `main`, rewriting `<base href>`
to the repository path and copying `index.html` to `404.html` for deep links. GitHub Pages serves that branch; if it is not
yet switched on, Settings → Pages → Source *Deploy from a branch* → `gh-pages` / `(root)` does it once.

## Layout — the grand-strategy shell

The shell of docs/VISUAL_SYSTEM.md 3 (2026-11-27): the map fills the screen and everything sits at its edges. The top bar
(the ruler's portrait with the house's seal, the arms, three wells of stocks, Undo, the date plate that opens the year in
brief, the game menu); the rail of sockets in groups with pips (a round brass pip for a decision, a notched ember diamond for
danger) and the house's standard at its foot; one window docked beside the rail; the **alerts row** of badges over the free
map (each alert has a kind and a severity in `Presentation/Alerts.cs`; one badge per kind, the sentences in its tooltip, a
right-click dismisses a kind for the year); **toasts** for the year's news; the **outliner** on the right (reports with a
crop of their painting, fleets, holdings, the council's count; it folds to its heads with a window open); the **console** in
the bottom-right (your seat, fit, the map's modes, the legend, the minimap with its caption) with **End Year** beside its lower-left corner, clear of the minimap.
Reports open as event windows with the cast's portraits; the first visitor steps forward when a turn begins.

- `Components/MomentCard.razor`: a moment of the year, staged as a card before the year in brief (see "After End Year").
- `Pages/Index.razor` — the shell and its state: current screen, open report, succession interstitial, epilogue; the rail,
  the docked-window host, the console and End Year.
- `Components/TopBar.razor`, `Outliner.razor`, `AlertsRow.razor`, `Toasts.razor`, `EventWindow.razor` — the frame;
  `Components/Ui/Box.razor` — the framed box the year in brief, the handbook, the saves, the settings and the shipyard stand in;
  `Components/ShipyardBox.razor` — **the shipyard** (2026-12-05, the persona playtest's wish 11): opened from a fleet's card and
  "Lay down hulls" on the Military window and from a world's shipyard on the House window, by `Go("shipyard:<system>")`; the yards,
  where new hulls go, each class's price, power, keep and needs, the fleets to refit and the year's work at the yards, with the
  engine's own orders (docs/MILITARY.md, "The shipyard"). Esc closes it;
  `wwwroot/js/shell.js` — tells the map what the interface covers (`praetoria:covered`), works the console, zooms on Page
  Up and Page Down, moves the map while an arrow or W A S D is held, and places the picked fleet's bar and the alerts clear
  of the aim (`layout`).
- `Components/OfficeScreen.razor` — **the Office**: an SVG room (walls, floor, window on your seat's world, banners with the
  house sigil, desk and chair, decor) that visitors with reports walk into; *Furnish the office* changes it, stored in
  `World.Cosmetics` so the save carries it. Beside it: the character sheet, "since your last turn", the Great Crisis.
- `Components/GalaxyMap.razor` — **the Galaxy**: every system with its bodies on their orbits, regions highlighted as
  soft areas, a sparse lane web with chokepoints marked (brass diamonds); ten regions in three rings (the rings drawn as faint ellipses, the capital
  double-ringed, a world in revolt pulsing red; the region list grouped by ring with allegiance and lawlessness) as
  coloured fields with labels, planets drawn by class, stations,
  lanes (front lines in red), fleets (own exact, rivals as intel), siege clocks, bloc rings; drag to pan, wheel to zoom,
  click a world for its planet card (class, culture, held by, governor, industry, population, loyalty, orbit, fleets,
  lanes), click a region for its roster; pick your fleet (a click, or F) and right-click a world to send it there, or
  click the world to see the way and the odds first and send it from the order bar.
- `Components/SenateScreen.razor` — **Senate**: the political system on the Senate-chamber set (`sets.js`): the heads of
  the great houses seated by influence, the speaker's podium (or the throne under the Imperium), house banners; panels for
  the spheres of power (every house's share of Navy, Treasury and Senate), threat and coalition pressure, the ladder of
  titles with legitimacy and the three paths, the throne, succession, honors, crises and dampers. Its header counts the houses
  that sit against all the houses (`TheHouses`); its consul line is Core's `Consulship`, so under the Imperium it says that no consul
  is elected, and the Offices tab shows who holds the two consulships by the throne instead of a count to an election.
- `Components/AcademyScreen.razor` — **Academy** (shown while the protagonist is 22 or younger): the parade-ground set at
  dawn with the cohort in ranks, the instructor on the dais, the cohort houses' banners; panels for your record and
  standing, the cohort with dispositions, bonds and marks, and the year so far.
- `Components/FirstYears.razor`: **the first years**, the first section of the outliner in a first game, its steps with
  Show me (docs/ACADEMY.md, "The first years"); `Components/TermCard.razor`: an Academy term's report card.
- `Components/PlanetsScreen.razor` — **Worlds**: the orrery set: under a star-pricked dome, a brass armillary sun at the
  heart and one arm per region, each region's worlds as turning textured globes on brass stalks (stations as rings,
  restless worlds under a red light, your worlds larger with a brighter halo); click a globe for its card (class, region,
  culture, holder, governor, industry, population, loyalty, stations, the system's description, open on the galaxy map);
  panels list every region's worlds with holder and loyalty.
- `Components/HouseScreen.razor` — **House**: the keep's great hall set (`sets.js`): the house banner over the dais, your
  worlds as turning globes (stations as rings) on pedestals down the hall, a red warning light on any restless one, the
  household seated at the long table (click one for their card and foster/recall); panels for treasury and forecast,
  holdings with prosperity and its drift, invest, build / shipyard / governor's chair; the per-turn ledger (every
  world, claim, venture, charter, loan and fleet line, the net, wealth with tier and rank, the loan, the wealth table
  of the houses); ventures with expand / sell, the kinds that can be founded and where, belts to stake; decrees
  (tithe, exchange, succession), threat, honors, claims.
- `Components/MilitaryScreen.razor` — **Military**: the command deck set: a strategic table projecting the Reach as a
  hologram (your systems bright, war fronts in red, your fleets as markers), your admirals at the table (click one for the
  fleet's card: refit, command), the fleet parked outside the viewport above the seat's world, readiness / hulls / fronts
  on the wall displays; panels for the navy and each fleet, wars with score and peace, rival navies as reported bars,
  recent battles.
- `Components/DynastyScreen.razor` — **Dynasty**: the hall of the house set: the family tree as generations down a
  vaulted hall — the eldest by the hearth and great banner, children in rows toward you, brass lines on the floor from
  parent to child, a gold thread between spouses, spouses from other houses in their own colours (click anyone for their
  card: parents, spouse, disposition, heir mark, flags); panels for the house, the line of succession, bonds within the
  house, the remembered dead.
- `Components/HousesScreen.razor` — **Houses**: the hall of banners set: every house's banner on the gallery walls with a
  brass floor plaque and its head on a plate before it, the greatest nearest the crest at the far end, smaller banners for
  the landless, a red pulse under any house at war with you; click a banner or a head for the house's card (title, culture,
  bloc, legitimacy, domain, navy, spheres, its people with marriage and intrigue actions, its worlds and stations, war and
  peace) and a roster of every house with what its head thinks of you, the figure the house acts on, and the rest of the
  house's in its tooltip (`Regard`); the nations beyond the Reach in a table of their own under it, not counted among the houses.
- `Components/ChronicleScreen.razor` — **Chronicle**: the archive set: stacks of lit spines on both walls, the chronicle
  as an illuminated timeline on the far wall (notable turns as gold marks, wars as red, the present in red), a reading
  table with one bound volume per ten turns, the open one showing its notable lines; click a volume to open it, and the
  panels show that volume's turns with an "only the notable" filter.
- `Components/CharacterScreen.razor` — **You**: the quarters set: a viewport onto the seat's world, your great portrait
  over the mantel with the family as small plates along it (click one for their card), the house banner, a trophy case
  of honors, a desk with your record of service (career, ambition, skills) under a lamp, an armchair and a decanter;
  panels for the sheet (traits), career ladder, ambition, stress, honors, marks, skills, blood and bonds, those who
  matter, your story so far.
- `Components/CreationScreen.razor` — the title and creation screen.
- `Components/Portrait.razor`, `Sigil.razor` — painted portrait plates and the house's marks; `Services/Svg.cs` — SVG helpers.
- `Services/GameClient.cs` — the one object the UI talks to. `wwwroot/css/app.css` — the look.

### The persona loop, round 1: layout and the look

What the five playtesters found wrong with the layout, and what stands now.

- **The map's names** (`js/space.js`, `declutter`). Each system's name is placed round its star: under it, then over it (above the crown
  of a capital), then to the right, then to the left. Each place is tried first with the holding's line under the name, then without
  it. A name never covers a star, its own included, nor a fleet token, a station or jump mark, or a panel (the aim plate is one of the
  covers now). The geometry is written inline, so a name stands where it was placed whatever stylesheet has loaded. Fleet tokens keep
  10px clear of a capital's crown. The starfield is deeper (three layers and a band), the lanes glow, and the realms' fills are lighter.
- **The top bar** (`js/shell.js`, `fold`) goes through stages as it fills: whole, then tight (smaller gaps and glyphs), then two rows,
  and folds only when two rows will not hold it. "The year ahead" is a key to the small figures (+ / −). Each pool shows next year's
  refill beside it, and its tooltip says the same thing (`ActionPools.NextYear`, `RefillSays`).
- **Toasts** stand in their own lane at the foot of the free map, above End Year, and never under a window or the outliner.
- **The outliner** ends above the console with a thin scrollbar, and has no fade that makes its last row look cut.
- **Tooltips** placed by `data-tip-at` and `data-tip-anchor` (`js/tips.js`). The minimap's tooltip opens above the console.
- **Confirmations** (`ConfirmBox`) stand over the window they were asked from. `shell.js` notes the span of that window as it is
  pressed (`--ask-l`, `--ask-r`). Pressed from anywhere else, the box stands in the middle.
- **The rail's names** stay on until the player turns them off. With them off, each socket's hover label names the setting.
- **Rows that act** (`Ui/Row.razor`) are buttons to the keyboard: Tab, a focus ring, Enter and Space (`js/handling.js`).
- **Windows.** The duties are numbered bars like a report's choices, with a slot for their figures, and "Every year as last year" is
  the game's switch (`DutiesPanel`). The chamber's lean is drawn in colours no bench has: white for, black ringed light against. "Fear
  of you" says what its three figures are. In the battle window the round is a label that can be read. "Yours" and "theirs" sit
  under each card's name. PLAYED is stamped across the medallion. A card that cannot be played is greyed, and says why on hover. Tables
  explain every column. The table of matches, the fuel table, the Office's skills, the House's ledger, its figures and its tabs all
  fit their windows. Long names wrap to two lines before any is cut, and a table too wide for its window scrolls inside itself. One
  fleet card is open at a time; a folded card shows its readiness and supply. The family tree joins every couple by the wed line. A
  venture's private bids sit under one "Sell to a house" plate. An answered report's kicker says "Answered". Creation's chip shows the
  difficulty chosen, and a second click on a chosen ambition or background does nothing. The seed is shown in full.
- **Ageing.** Each of a face's five ages has its own picture (docs/ART_DIRECTION.md, "The modelled heads"); nothing is laid over it for the
  years between.

### The persona loop, round 2: the interface and the look

- **The release guard** (N-01). No developer text reaches a screen, checked three ways. `tests/R2InterfaceNTests.cs` reads every `.razor`
  file the way Razor does (`tests/RazorText.cs`: markup, code blocks, control statements, expressions). It fails on three things: a letter
  or digit run straight into `@name` (Razor reads `belt@if` as an e-mail address and prints it); a `//` in the markup's text; and a brace
  in the text. It prints the file and the line. An expression in parentheses after a letter (`entr@(n == 1 ? "y" : "ies")`) is read
  rightly, so the guard allows it. The test is proved on the leaks the players found, from git where the history is there.
  `tests/R2LeaksTests.cs` plays ten years of each of the ten starts and reads every string the Core gives the screens: the court's
  projection walked by its properties (ids, icons and tones left out), the alerts, the aim, the year in brief, the moments, the
  chronicle and the news. It also says every kind of command the way the Undo does (`CommandWords.Of`). It fails on Razor syntax, `//`,
  `E-0n`, `ret ec72ef4e`, a bare hex id, `an_id`, a `[Tag]` heading a line, a brace, NaN and undefined. In the browser,
  `tools/browser/leaks.js` reads the page's text and every tooltip and label in view, on every window and tab, each year. `play.js`
  flags the same.
- **Tooltips leave** (N-02, `js/tips.js`). A tooltip opens only for a pointer that moved onto its owner. It does not open for one that
  sat still while the page was drawn under it; the minimap's opened under a pointer left where the creator's Begin button had been, and
  stayed for the whole game. A tooltip also closes on any click, a script's or Enter's included. Every 700 ms it is checked: it goes when
  its owner is drawn away or covered, or when neither the owner nor the tooltip has had the pointer for two checks in a row. One opened
  by the keyboard stays with the focus. `praetoriaTips.owner()` names what the open one belongs to.
- **Headers on one line** (N-03, N-04, N-13, N-18). The aim plate's kicker is in parts that never break inside ("YOUR AIM", "· YEAR 1 OF
  10", "2 of 5"); they wrap between parts. A plinth figure may carry a second line by design (`WindowHeader.Figure.Sub`): the House
  header reads "Treasury / +700 year ahead", "Wealth / no debt", "Worlds / 33M citizens", "Legitimacy / 40 needed". Dynasty's "Find a
  person" is the header's own action plate. The Houses window says "The capital, Aurelia Prime, is held by House Aurelian", its second tab
  is "A house: House Aurelian", and in a narrow window the standings' names drop the word "House" the column's head already says.
- **Tables that fit** (N-05, N-06, N-07, N-12). The House's build table wraps the name and its effects in a first column of 8 to 11
  rems, with the year and the market under the cost, and scrolls inside itself before any heading is cut. The system window's build
  rows hold their facts in two lines ("bundle · takes", "about X in all · pays back"), with the buttons kept to the right. The brief's
  purse and stores lines wrap in their column, and the creator's "Full stores" line wraps.
- **The confirm box** (N-08, N-09, `ConfirmBox.razor`). A long box scrolls in its middle under a thin brass scrollbar and a fade; its
  answers stay in a footer that never scrolls. A list of many is a table (`ConfirmAsk.Table`). Asking the bench to choose its leader
  (`GameClient.AskBench`, Core's `BenchAsk`) keeps the two counts, the outcome and the cost in words, then lists each house in a row: its
  seats, which side it takes, and why. The rows add up to the counts. A confirm that carries its command (`Ask(..., command:)`,
  `AskDo`) asks it whether it can still be done, when shown and when pressed. If it was done another way meanwhile, the kicker reads "No
  longer to be done", the reason stands in an ember line, the yes greys and the no reads "Close". A press then says "Not done: ..." and
  tries nothing.
- **One layer at a time** (N-10, `Index.razor`). What came of an act (the outcome box) is read and closed before a moment of the year
  stands, never stacked over it; a moment raised over the year in brief waits for it too.
- **A moment waits** (N-11). While a moment of the year is unseen, End Year reads "See moment", with laurels for the hourglass and a
  glowing ring. Its tooltip says "A moment waits: see it", and pressing it brings the moment to the front, closing the profile, the
  primer, the menu, the saves, the settings, a box, the shipyard, a battle (fought on later), a report and an outcome over it; the
  year in brief waits for the last card. It shows the moments and never ends the year: once the last card is closed it opens onto
  the year in brief as after End Year, a report it was brought over comes back only while it waits on an answer, and End Year is
  End Year again (round 4, newcomer B1, general B1, dynast B2: closing the moment used to end a year nothing had been done in, and
  round 3's "the year waits on this moment" line on the card is gone with it). The question "A moment of the year waits" is gone.
  The card covers the whole screen and holds the keys, so in play a moment is put away only by its own plate, Enter or Esc; the
  playtest driver (`tools/browser/driver.js`) names it as the front and will not click through it.
- **Captions and chips** (N-16, N-17, N-19, N-20). A moment card's caption breaks only between its parts ("House Brannock · your enemy ·
  died at 62"). A result chip of nought is not drawn, and the overflow chip reads "3 more" in a dashed style of its own
  (`ChipLines.Shown`, `More`). An edict's effect has its word beside its glyph and "a year" after its figure where it recurs ("unrest
  −10", "unrest −1 a year"). The outliner's held world has its name on one line and its siege or claim on the next, full width.
- **Rooms that look out on space** (N-15). A report nothing chooses a painting for opens on the hall with a window on a ringed world;
  the Senate window, its notices, the Houses window, the year in brief and the chronicle open on the new rooms, and half the
  Senate's, the dispatches' and the intrigues' reports on the twin of their painting (docs/ART_DIRECTION.md, "Rooms that look out on
  space").
- **Faces that age** (N-14). The picture of a face follows the age by one function on every card; a woman's middle age is painted
  again from her own old age, so she is grey-streaked at 46 to 61 and no longer thirty (docs/ART_DIRECTION.md, "Ageing").

## Art and how it is made

The art direction is `docs/ART_DIRECTION.md`, written after looking at the reference games. Nothing is stock and
nothing is Earth; everything is rendered or drawn in-fiction at runtime (`src/Web/wwwroot/js/`):

- **The galaxy** (`space.js`, Three.js over WebGL): a shader nebula, thousands of bloomed stars with parallax, suns as
  glowing cores with flares, a hyperlane web (red along fronts, gold within a selected fleet's reach), territory as a
  soft influence field with lit borders in house colour, lit planets beside their stars, stations, siege arcs, bloc rings,
  fleet glyphs with engine glow and course lines, labels in a CSS layer; drag, wheel, click; picking goes back to Blazor.
- **The office** (`office.js`, Three.js): a lit set with a reflective brushed floor and brass seams, pilasters, a tall
  viewport onto the seat's world (a shaded planet, a moon, stars, a nebula, a passing hull), sconces and emissive strips in
  the house colour, banners carrying the sigil, a desk with a lamp, a holographic star table of the Reach, a star chart,
  trophy case or archive on the far wall; the player and the visitors as framed cameo plates with nameplates; haze,
  shadows and bloom; furnishing changes materials and props.
- **The sets** (`sets.js`, Three.js): lit 3D rooms built with the office's helpers, one per screen — the Senate (a domed
  chamber with an oculus light shaft, colonnade, tiers of benches and banners), the Academy (a flagstone parade ground
  under a dawn sky with a gas giant, a skyline of lit towers, colonnades, braziers and a reviewing dais), the Hall (a
  barrel-vaulted hall with ribs, hanging lamps and sconces, a hearth and the great banner, the family tree laid out by
  generation), the Command Deck (a steel deck with light rails, a glass wall onto the seat's world and the fleet outside,
  a holographic strategic table, wall displays) and the Keep (a timbered great hall with tall windows, a dais and seat,
  the worlds on pedestals, a candle-lit long table), the Gallery (a skylit hall of banners with floor plaques and the
  crest at its end), the Orrery (a star-pricked dome, a lamp-lit parapet, a brass armillary sun with one arm per region
  and the worlds as globes on stalks), the Archive (stacks of lit spines, gallery rails and lamps, the chronicle framed on
  the far wall, a reading table of bound volumes) and the Quarters (a viewport, a mantel of family portraits, a banner, a
  trophy case, a desk with a lit record of service, an armchair). Each set takes plain JSON from Blazor, places framed
  cameo plates for its people and calls back `OnPlate(key)` when a plate, globe, banner or volume is clicked.
- **Portraits** (`portrait.js`, canvas): cameos — imperial coin profiles drawn from a parametric bust (forehead, brow,
  nose, lips, chin, jaw, neck), hair and beard shapes, a uniform collar and brass gorget in the house colour, relief
  shading, on a plate with the house's diagonal stripe; stable per character, greying and lined with age.
- **Planet sprites** (`fx.js`, canvas): noise-shaded spheres with lighting, atmosphere, clouds, bands or rock scatter.
- **Chrome**: porphyry windows in green bronze frames (docs/VISUAL_SYSTEM.md 2.10); Grenze, Alegreya, Alegreya Sans (kept in the game:
  see "Offline").

Both WebGL scenes run at a frame budget (about 15–20 fps) and stop while the tab is hidden.
