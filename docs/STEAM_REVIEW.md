# What keeps it from feeling like a game off Steam (2026-11-28)

The owner asked what keeps Praetoria from being a high-quality game you would see on Steam rather than something
"cool" that does not feel professional. Four critics played the finished build (main at 7dc7d4c) from four angles,
about a hundred years between them: the first hour as a new player, the look and feel, a 55-year campaign, and the craft
(screen sizes, options, offline). A ranker and a skeptic sorted and checked their 58 findings, and the main claims were
checked again against the code and the screenshots. What follows is the verdict, the ranked list and the order of work.

## The verdict

In still pictures the game already passes for a Steam strategy game: the title screen, the event window, the Senate and
the succession screen would sit well on a store page. What gives it away is everything between the pictures. It is
silent. The text often shows the machine that assembled it. Stories do not know who you are and come back word for word.
The biggest moments of a life arrive as a line in a list. It teaches by making you read, and nothing on the main screen
says what you are aiming for. Very little of this is a missing system: the game has more depth than most players will
reach. The gap is in what a player touches every minute (the turn of the year, the report, the answer, the news), which
is where shipped games spend their polish.

## What already feels professional

- The title, the creator, the event window (a painting, two faces, numbered answers, effect chips with exact figures,
  locked answers that say why) and the succession screen.
- One visual language across every window; tooltips that nest; confirmations that state the stakes before you act.
- Speed and stability: about a hundred years of play with no errors in the page, End Year in about 2 seconds even on
  slow software drawing, and Save, Continue, Export and Undo all working.
- When the writing is not a template it has a dry voice of its own ("Pass the salt.").

## The ranked list, in the order a new player meets it

The skeptic's rule decides the order: a player meets these in this order, Steam refunds a game played for under two
hours, and most reviews are written early.

| # | What | What you see | What it would take |
|---|---|---|---|
| 1 | It is silent | No music, no sound for a click, an event, a death or the end of a year. Options says so. A death and a wedding land the same way. | 4 to 6 music tracks and about 30 interface sounds (window, event, coin, gavel, seal, a bell for the year, a toll for a death), with volume sliders. Free-licensed music and sounds exist for all of it, so the rule against paid assets holds. |
| 2 | The words show the machine | No he or she in the text engine, so everyone is "they" and names repeat ("Iria Solenne said nothing ... By noon, Iria Solenne knew who would break"). Your own son and heir petitions you as "kin, of your own blood", like a stranger. "Stress" where every screen says Strain, "a county" in a Republic, "died at 78, of age". 246 lines use the hero's name twice or more. | Pronouns and family words (your son, your cousin) in the text engine; the full name once, then the first name; a content check that fails repeated names and a second word for one idea; then an editing pass over the worst lines. |
| 3 | Events misfire and repeat | A 68-year-old Proconsul is offered The Empty Command in year 1 and again, word for word, in year 2. Last year's fellow cadet is called the sovereign. In a 54-year game 133 reports were answered and 79 were different; "Not Seen in the Senate" came 11 times. | Conditions from the real state of the game (age, rank, hulls, worlds); a waiting time before a card can return; once-only life events; two or three versions of cards that return; a scripted 20-year run for each start that flags misfires and counts repeats. |
| 4 | The biggest moments arrive as a line in a list | A former head's death was the third line of the year's summary, under a stale "is ill, a physician can be sent for". The funeral card says "One of the house is dead" and never says who. Births and marriages are one line each. | One moment card built like the succession screen (a large portrait, the family, a fitting painting, one line of prose, its own sound) for deaths in the main line, births, marriages, coming of age, war declared on you and a world lost. Name the dead. |
| 5 | It teaches by reading | The Academy is four terms of lectures on a screen of its own; the real map is not seen until passing out. The primer is pages of text that point at nothing, and its three first steps vanish when it closes; for The New Man the third cannot be done. | Lessons on the real screen: a few small tasks a term that light up the control and tick off, lectures behind "read more", and the first steps pinned as a checklist for the first years, written for each start. |
| 6 | No goal on screen | Ten years as The New Man were 30 report cards: three lawsuits lost to the same house, the treasury down from 4,700 to 980, still a Citizen, and nothing on screen said the run was failing or what to aim for. The ambition sits inside the You window. (The game does have endings: "The line ends" and "A saga's turning".) | A goal for each start under the top bar, with steps and a bar (for The New Man, a seat in the Senate); a warning before ruin with the cause and two ways out. |
| 7 | The answer box is plainer than the question (built: see below) | After a choice the painted window gives way to a small dark box and "So be it", which often confirms fewer effects than the answer showed. A year with three reports is about eleven clicks before anything of your own. | The result inside the same window with the same chips, then the next report opening by itself. A small job for something seen after every answer. |
| 8 | Numbers disagree | Credits move −100 in the top bar and −200 in the summary at the same moment; one wedding answer gives two treasury figures; the House window counts 30 houses and the Senate 35. | Say which year a change belongs to; tooltips that add up to the bar; one way of counting houses. |
| 9 | Nothing moves | End Year, pressed hundreds of times, has no beat; buttons barely react when pressed (145 style rules for hovering, 3 for pressing). | A second of ceremony at the turn of the year, buttons that press, figures that count to their new value, fleets that glide, a loading screen before the map. |
| 10 | Too few pictures, faces that repeat | 18 scene paintings serve 540 events, half of them marble halls. With 6 faces for each ancestry and sex, a first advisor can wear the player's own face, and some grown women are painted as girls. The art is made by an image model, which Steam asks a store page to disclose. | Never show the player's face on anyone else (small); more faces and about 60 scenes with space in them; a decision on the disclosure before any store page. |
| 11 | It handles like a web page | Ctrl+A turns the game blue, text and pictures drag, right-click opens the browser's menu. Offline the map is black and the fonts plain (the 3D library and the fonts load from the internet). Saves live in the browser, so clearing its data deletes every saga not exported. | About a day to block selection, dragging and the browser's menu; the library and fonts copied into the game; later a desktop wrapper with saves as files, Steam Cloud and achievements. |
| 12 | Common screen sizes break | At 1280 by 720 (close to a Steam Deck) the start cards are cut in half; the text size option grows the interface by only a fifth, too little for 2560 by 1440; End Year sits over the minimap. | An interface scale from 80 to 150 percent, and the browser scripts run at five sizes every time. Built 2026-11-28: see "Built after the review: item 12". |
| 13 | War happens off screen and can drag on | Years of "no battle was fought"; one war stood at 0 to 10 in its 16th year with both peace terms locked. A late-game rules problem more than a look problem. | A battle report card when the score moves, sieges drawn on the map, and war weariness that ends a decided war. |

Two points were dropped as not borne out: the map's use of the processor while still (the cost came from the test
machine's software drawing) and the size of the first download (it does not matter once the game is installed).

## Fixed on the day (9a9a44b)

- Enter ended the year while a box was open (the question asked before something that cannot be undone, or what came
  of an answer), throwing away the year's unanswered reports; the skeptic lost a year three times this way. A box now
  holds the keys, and Enter opens each unanswered report in turn before it ends the year (docs/WEB_CLIENT.md, "Settings").
- A click on End Year and then Enter to close the summary ended a second year: the button kept the focus. A button
  pressed with the mouse now lets it go.
- Every new game started from seed 1, so a restart replayed the same world, deaths and all. Each new saga now rolls its
  own seed (docs/WEB_CLIENT.md, "The seed of a new saga"). `tools/browser/keys.js` checks all three.

## Built after the review: items 2 to 6 (2026-11-28)

The owner asked for items 2 to 6 first, sound left for later. Each is built, tested and documented where it lives:

| # | What was built | Where |
|---|---|---|
| 2 | The text engine says he and she by a person's sex, a first name after the first mention, and how a person stands to you ("Your son and heir, Corvin"). 909 strings rewritten; report bodies speak to the player as "you". The content check refuses a name said twice in one string (409 such strings, now none), "stress" for Strain, a county in the Republic, "of age" as a cause of death and American spellings. | docs/CONTENT_GUIDE.md ("Tokens", "Writing a person"); tests/ProseTests.cs |
| 3 | A waiting time before a card returns (10 years by default, per head, longer each return), once-only roles, conditions that read the real state (offices bind their holders, ventures, the top rung, old or new names), the wedding drawn in its own year, never fewer than two answers open (a locked answer flashes what it needs, by click or by key), three versions of the words for the cards that recur, and an audit over 20 years of every start: distinct reports answered 78.6% to 94.1% on the finished game (97.0% before the funeral and a war declared on you were let come every time, as each is news), cards back within their wait 230 to 0, misfires 277 to 2. | docs/EVENTS.md ("Measured"), docs/TOOLS.md (`events`); tests/EventCardsTests.cs, EventMomentsTests.cs |
| 4 | After End Year, a card for each of the year's big moments of your line (a death in the main line, a birth, a wedding, coming of age, war declared on you, a siege, a world or the seat lost, a rank lost, a suit or a charge), up to three, before the year in brief; the worst news first in a red band; the funeral names whom it buries and shows them in grey. | docs/WEB_CLIENT.md ("After End Year"), docs/VISUAL_SYSTEM.md; tests/YearMomentsTests.cs; tools/browser/moments.js |
| 5 | A checklist of first steps on the real screen for each start, ticked by what the player really does, with Show me ringing the control; the primer dims the screen and rings what each page describes; rail labels on for a first game; the Academy's lectures folded to a few sentences with Read more, and a report card each term. | docs/ACADEMY.md ("The first years"), docs/WEB_CLIENT.md; tests/FirstStepsTests.cs; tools/browser/firststeps.js |
| 6 | An aim on the map for each start's first ten years, in steps with Go there, then the player's ambition; a red band when the treasury will run out within three years, by the forecast or by two years of falling; a report when the house loses its last world; the Old Lion no longer wants to restore the richest house of the Reach. | docs/GOALS.md; tests/GoalTests.cs |

Checked together on the finished game: CI with 1,777 tests and both validators clean; the soak over every start (22 games,
no failures); in a browser, the keys, the year's moments, the first years (at 1600 by 1000 and 1366 by 768), a locked answer
and the aim, with no errors in the page. The events audit still finds two misfires in 480 years of play: a card drawn when it
fitted and answered later in the same year after another answer had changed things (The Empty Command, after a promotion to
Admiral that year), and three cards that lost an answer to money spent earlier that year.

Found while building them and not yet done: an answer the game is waiting for (an ultimatum, a suitor's offer, kin asking
leave, a suit awaiting a plea) is still only an alert, not a report with its deadline and its buttons (built since: item 7,
below); newborns are painted with a child's face (since drawn swaddled: item 10, below); at 1366 by 768 the first-steps list and
three reports overflow the outliner a little.

## Built after the review: item 7 (2026-11-28)

| # | What was built | Where |
|---|---|---|
| 7 | The answer stays in its window: under the same painting, cast and title, the answer given, what came of it as the same chips the choice showed with the real figures that applied (every store and pool, legitimacy, strain, skills, the house's people and worlds, wars, regard: measured before and after, not foretold), and what the chronicle wrote; then one gold plate, and Enter, to the next unanswered report in the same window, on the last back to the map. A year of three reports after End Year took 10 clicks (and 10 keys) and takes 8. An act from another window keeps its box, with the same chips. And what the game waits on is a report of the year with its deadline and the window's commands for answers: a demand to step down, a suit or a charge awaiting a plea, a suitor's offer, kin asking leave, a request of kin, someone at the door, a hearing before your bench or the business of your office, the Senate's triumph, a peace that waits on you, a venture offered; its alert opens it, and it survives a save, a load and Undo. | docs/WEB_CLIENT.md ("What came of an answer", "The answers the game waits on"), docs/EVENTS.md ("Answers the game waits on"); tests/AnswersTests.cs; tools/browser/answers.js |

Not yet questions: the Senate's recall, a charge against the powerful, an office's yearly charge and a junior's post, a command asked
by service, the civil war's call and an undeclared vote; their alerts go to their windows as before.

## Built after the review: item 10, the faces (2026-11-28)

The small fixes of item 10, with no picture painted:

| What was built | Where |
|---|---|
| Nobody alive but the player wears the player's face: the protagonist's, the new head's after the seat passes, and the face chosen in the creator (kept off the family the creator shows beside it too). The people the player sees most (the family and those wed to it, the council and the court, those against the head, the heads of the other houses) each have a face of their own as far as the pool allows; it is written down with the saga, so it holds from year to year and only the picture changes with age. In The Old Lion the dice had given Corvin, the son and heir, his father's face, which is the player's; the seven of Aurel's house now wear seven faces. | docs/ART_DIRECTION.md ("Who wears which face"); `src/Core/Presentation/Faces.cs`; tests/FaceTests.cs; tools/browser/faces.js |
| The ages: a woman is shown grown from 18 and a man from 20 (the young women were painted as girls of 13 to 16), so a grown woman is no longer painted as a girl, and a grown person is never shown a child's picture; an infant under three is drawn swaddled in the house's colour, in the style of the other stand-ins, instead of with a child of nine's face. | docs/ART_DIRECTION.md ("Ageing", "An infant"); `src/Web/wwwroot/js/portrait.js` |
| The audit: every picture looked at by ancestry, sex and age. Three that show someone other than their label says are out: a grown woman painted as a girl of fifteen (that face is out whole), a boy painted as a girl, a pale woman's child painted dark. A few faces in middle age look young for it and a few have a frame's edge painted in; they are kept and listed for the next repaint. | docs/ART_DIRECTION.md ("The audit of the faces"); `tools/art/portraits.py` (`OUT`) |

Still open from item 10: more faces (with six for each ancestry and sex, the family and the heads of the houses share them
in a long game), about 60 scenes with space in them, and the decision on saying on a store page that the art is made by an
image model.

## Built after the review: item 11, the web-page feel and offline (2026-11-28)

| # | What was built | Where |
|---|---|---|
| 11 | Nothing selects, drags or opens the browser's menu: Ctrl+A, a double-click and a drag across words select nothing, pictures and links do not drag, the right button opens no menu (an alert's right-click still puts it away), the pointer over words is the arrow, no tap highlight, no rubber band or swipe back, no ring after a click (the keyboard's stay), and Ctrl with the wheel, + or - no longer zooms the page (the game has its text size); the browser's find, print, save-page, open-file, help and caret keys, its Back and Forward (by the keys and a mouse's side buttons), a file let fall on the page (it would open in the game's place), the middle button's scrolling, the spell checker and the offer to translate are gone too. A field to type in keeps all of its own. three.js and the three faces are kept in the game (the very files the CDN and Google Fonts served; 0.8 MB, and a first visit fetches less than before), so offline the map draws and the words are in the game's faces. The Saves window says plainly that clearing the browser's data deletes every saga not exported, with Export beside it, and the game asks the browser to keep its storage once it has saved. | docs/WEB_CLIENT.md ("Saves", "Offline", "It handles like a game"); tests/OfflineTests.cs; tools/browser/offline.js; CREDITS.md |

Still to do for this item: the desktop wrapper with saves as files, Steam Cloud and achievements. Until then a pinch on a
touch screen still zooms the page, and a reload or a closed tab loses what was done since the last save: the game saves when
a year opens, on Save and on Quit, not when the page is left (saving on `pagehide` would close that, but a save takes about
half a second and would change what a reload does, so it is for the owner to decide).

## Built after the review: item 12 (2026-11-28)

**An interface size** took the place of the text size in Options: Fit the screen, or 80, 90, 100, 110, 125 or 150 percent. The
root font size is still the lever, but the shell's own widths were in pixels and did not follow it (the rail, the console, End
Year, the outliner, the docked window), so the old Larger text grew the words and left the frame behind; they are in rem now, with
everything else. Fitting the screen gives 100 percent at 1280 by 720, 1280 by 800 and 1366 by 768, 110 at 1920 by 1080 and 145 at
2560 by 1440: the share of the screen the interface was drawn to take at 1600 by 1000, never under 100 (the smallest words would go
under their 12-pixel floor) and never more than the screen holds, which is 1280 by 720 counted in the interface's own pixels. A
choice is kept within that too, and the sizes a screen cannot hold are dark plates that say why. The breakpoints of the layout read
the screen in those pixels, so 150 percent on 1920 by 1080 is laid out as 1280 by 720 is. docs/WEB_CLIENT.md ("The interface's
size") has the measurements and the reasons; Core's `InterfaceScale` and the page hold the same rule (tests/InterfaceScaleTests.cs).

**Checked every time:** `tools/browser/sizes.js` opens each of the five screens in a browser that has never played, at the size
that fits it, and looks at the title, the creator, the primer, the map, every window from the rail, a report, the year in brief,
what comes after End Year and the title with a saga saved. It fails on any control or line of text off the screen, cut by a box that
does not scroll, or under something else at its middle; on a page or a card that has to scroll; and on End Year over the minimap,
the outliner over the console and the other parts that must not meet. What it found, and what was mended:

- At 1280 by 720 the title's starts fell below the screen's foot. On a short screen the logotype, its line and the menu close up,
  and the starts stand whole, a saved saga's Continue and Saved sagas included.
- End Year stood over a third of the minimap. It stands beside the console's lower-left corner now, its ring on the console's frame.
- In a first game, with the rail's names on, the Office socket ran below a 720 screen's foot, and pressing it (or reaching it by
  Tab) scrolled the whole game screen up and left it there. The named rail closes up on a short screen, and the game's screen cannot
  be scrolled at all.
- A portrait whose face is drawn close, larger than its frame, took the clicks meant for what lies beside it: the top half of the
  rail's first socket under the ruler's portrait (it opened the profile instead), a kin's name in the You window. A portrait's
  picture takes no pointer now; its plate does.
- In the Office at 1280 by 720 the panel covered the desk's middle, and with it a letter. Letters take the desk's left half first.
- At 720 the outliner holds less than the first years and three reports; its foot now fades while more lies below.

Checked on the finished build: at each of the five sizes the title, the creator, the primer, the map, the eleven windows (their
first tabs), a report, the year in brief before and after End Year, the seat passing, a birth's card and the title with a saga saved,
21 screens a size, with nothing off the screen, cut, covered or overlapping and no error in the page; 150 percent chosen on a 1920
by 1080 screen is laid out as 1280 by 720 is and holds too (it found the last fault, a pixel of the ruler's portrait over the first
socket); windows.js went through every tab of every window at 1600 by 1000, and keys.js and firststeps.js passed; CI clean, 1,821
tests. Not done: at 145 percent the event window is about
1,300 pixels wide and its paintings, drawn 768 wide, are stretched past the 1.2 of the visual system (a set at 1536 wide is wanted,
docs/VISUAL_SYSTEM.md 14); sizes.js looks at each window's first tab unless asked for every tab; Firefox has not been run.

## Built after the review: guidance, the last forms and item 13 (2026-11-28 and 29)

| What | What was built | Where |
|---|---|---|
| Guided or sandbox (the owner: "the goal on screen should be able to be disabled") | The aim helps a new player who wants guidance; a player who wants the sandbox can turn it off in three places: Guidance in Options, a Guidance section on the new-saga screen, and a close on the aim itself, after which a note says how to have it back. The choice is the browser's and holds for every saga. A sandbox still shows the warning before ruin, alone; a newcomer's saga begun as a sandbox has no first steps pinned. | docs/GOALS.md ("Guided or sandbox"); tests/GoalTests.cs; tools/browser/aim.js (17 checks) |
| The screens that looked like forms (docs/VISUAL_SYSTEM.md 15) | The creator's character section, every tab of the workshop, the upbringing of grown kin and the Senate's pledge are tiles, cards and plates (two new parts, PickTile and PickCard, 4.19); the motion form on the Senate's Motions tab, the last, chooses its law from the Select part with the laws under their categories and what the law would be set to from cards. No native select is left in the game. | docs/VISUAL_SYSTEM.md 4.12, 4.19, 15; tests/CreationPreviewTests.cs |
| 13: a decided war ends | A war past six years is weary: the side ahead takes tribute or a world for a peace instead of refusing every one; a house ahead of the player's sends its terms ("The Victor's Terms": pay, give up a world, or fight on), and one behind or level sues. The battles the house fought in a year are a card after End Year, with the hulls, the losses and the score. Sieges were already drawn on the map (the siege clock on a system's name). In 20 years of every start the new report came 5 times with no misfire, and the soak of 22 games had no failure. | docs/MILITARY.md ("A decided war ends"); tests/WarWearinessTests.cs, YearMomentsTests.cs |

| The leftovers of wave 1 (the lead) | A named person is he or she in the lines the engine writes itself as well as in the stories: the chronicle, refusals, the words of a confirmation (about 120 lines: the disowning and the will suits, study and teaching, money between relatives, the ladder and the word to speak for kin, the consuls' vetoes, charges, debts paid in votes), through one helper, `Pronoun`. Three more answers the game waits on came out of their panels into the year's reports: the Senate's recall (come home, or cross the line), a charge against one of the house who is among the powerful (stand trial, exile, cross; or, convicted, lay the command down), and another house crossing the line (declare for the general or the Senate, or stand aside). Crossing the line on the general's panel is asked in the game's question box with the stakes and the forecast of who would declare. | docs/CONTENT_GUIDE.md ("How a person is said"); docs/EVENTS.md ("Answers the game waits on"); tests/ChargeAgainstThePowerfulTests.cs |

Where the thirteen stand (2026-11-29): 2 to 8 and 11 to 13 are built; 9 (motion) is built in part, buttons that press and a
Motion setting, with the turn of the year, the counting figures, the glide and the loading screen kept in docs/wip as a patch until
they are checked on a quiet machine; 10 is built in its small part (no new picture is painted); 1 (sound) waits on the owner's
choice of licences. Small things done on the way: Ctrl+S saves the saga. Since then (2026-12-11) 1 is built, made from code with no
licence to choose: see the next section.

## Built after the review: item 1, sound and music (2026-12-11)

| # | What was built | Where |
|---|---|---|
| 1 | The game sounds. No file is played and none was downloaded: every sound and all the music are made in the page as they are heard, with the browser's Web Audio API, from oscillators, noise, envelopes and filters in one room (a convolver with an impulse made from noise), with tuned chords. 20 interface sounds: a button and a tab (heard for every button from the page itself), a press that cannot be done, a window or box opening and closing, a report, an answer, the coin spent and earned, the gavel for a vote carried and lost, the seal for a law, a motion, an edict or a peace, a low bell at End Year, a toll for a death, a chime for a birth or a wedding, the horn for war declared, the drums for a battle, victory and defeat, a chime for a toast. The music is a slow generative score in four moods with crossfades (the title's, peace, war lower with a heartbeat of timpani, grief after a death in the line), never the same twice and scheduled ahead so a long year does not starve it. Options has the switch and three levels (Volume, Music, Effects, 80, 50 and 70 by default), kept in the browser; N turns the sound off and on. Nothing is made before the first click or key, as browsers require, and a page with no audio plays on in silence with no error. Each cue was measured rendered offline (its level and its length, no fault in its samples) and looked at as a spectrogram. | docs/WEB_CLIENT.md ("Sound and music", "Settings"); src/Web/wwwroot/js/sound.js; Core's Presentation/Soundscape.cs; tests/SoundTests.cs; tools/browser/sound.js |

Still open for item 1: the sounds of the map itself (a fleet sent, a fleet arriving), a sound for each tactic in the battle window,
and an ear other than the builder's on the balance over a long session.

## Built after the review: item 8, the counts and facts (L)

Item 8 also names money figures; those were another piece of work. This is the rest: one fact given two ways.

| What was seen | Why | Now |
|---|---|---|
| The House window counted 31 houses and the Senate 36 | The House window left out the five nations beyond the Reach (houses only in name, on the map since 2026-11-18); the Senate and the Houses window counted every house but the raiders | `TheHouses` (Core) is the one count, on every screen that gives one; the Senate says "29 of the 30 houses sit" when some have broken away; the nations are listed apart |
| "Thinks nothing of you" beside "+11 toward you", its head at −78 | The Houses window showed the average of all a house's people and called anything from −20 to +20 "nothing", while every rule (its lean on a motion, war, trade, loans) reads what its head thinks | `Regard` (Core), one scale of words that follow the figure; the head's figure first, labelled as the one the house acts on, the rest of the house's beside it |
| "Legitimacy 26/10" | The plinth's "of" figure was used for the next rank's need | The need in words ("Legitimacy, 10 needed"); "Fear of you", the strongest's hulls, a house's worlds and stations and the siege alert likewise |
| The Imperium's lecture said there were no consuls; its Senate said "Consuls elected in 8 years" | Under the Imperium the engine holds no election and the throne takes every office, but the Senate's election card was built all the same | No election card under the Imperium; Core's `Consulship` writes the line; both lectures say the throne holds the consulships and no consul is elected |
| The Academy's card said 17 and its text sixteen | The card read the file's 17, the text was written "sixteen", and the game enters every cadet at 16 | The files say 16; the card reads `Scenario.AgeAtStart` and makes its words from it |

Found on the way and mended: the Houses window marked a house's highest in rank as its head (wrong in 6 of 30 houses of the
Imperial Court), and its "houses that hold worlds" counted the nations in and your own house out; the House window ranked legitimacy
among 35 (the nations in); the Chronicle counted houses with a living head; the Worlds window's "of the Reach's worlds" counted the
nations' 18 worlds among them; the Senate said "elected in 1 years", and "elected this year" while emergency powers stop the election; the
lecture on the nations said they were not on the map, that an expedition leaves it, that the Concord's fleet is half the Reach's
(on seed 1 it opens every start with 27 hulls, against 20 to 25 for all the houses together) and that a war abroad ends one of
three ways (a peace can also be made by its score). Ages written by hand beside the engine's figures ("age sixteen", "You leave at
seventeen", "is sixteen and of age") now read them.

Not done: about 45 lines in the rules' own messages (votes, dealings, trade, loans, offices) still write a negative figure with a
hyphen ("its head thinks -15 of you") where the owner's rule asks for "−"; changing them is one character each, but at least 18 tests
read those messages word for word and would have to change with them, so it is left as one piece of work of its own.

Held by `tests/FactsTests.cs` (18 tests: the count, the words, the two figures and which one a vote follows, the consuls in both ages,
the cadet's age, and the lectures' and first steps' number words against the engine), a rule in `validate_praetoria.py` (a start's
age in words against its data), and `tools/browser/facts.js` on the screen. Documented in docs/WEB_CLIENT.md ("Words") and
docs/VISUAL_SYSTEM.md 4.3.

## Built after the review: item 8, the money (K)

| # | What was built | Where |
|---|---|---|
| 8 | Money figures that agree, each cause found first (docs/MONEY.md, "Which year a figure belongs to"). The top bar's small figures are the year ahead and say so in words; each store's tooltip lists every line and ends on the small figure (its old list stopped at twelve lines and left out what goes out this year only). The year in brief gives the treasury over the year just ended, by its year, in three parts that add up: your own acts, the turn as the top bar foretold it, the turn besides. The House window's three yearly figures have three names (clears a year, before the instalment, the year ahead) and each adds up from its lines. What a treasury holds is said one way, to the single credit (a requirement had said the hundreds). On the Exchange each price says whose it is, a lot is its unit's price times its count paid to the credit, and the price to buy is never below the price to sell (a law of trade had let a good bought and sold at once make money). The purse moves any typed sum in two clicks, and clears the house's debt in one; the House window says when it could. | docs/MONEY.md, docs/WEB_CLIENT.md ("Money on the screens"), docs/ECONOMY_MARKET.md; tests/NumbersAgreeTests.cs; tools/browser/numbers.js |

## Built after the review: item 9, motion (M) (2026-11-29), in part

"End Year, pressed hundreds of times, has no beat; buttons barely react when pressed (145 style rules for hovering, 3 for pressing)."
Built and kept: **buttons that press**. In one sheet, `css/motion.css`, linked last, every button part of the shared parts (the plates and
the gold plate, the roundels, the top bar's menu, the rail's sockets, the tabs, PickTile and PickCard, the Select part and its list, the
joined plates, the console's tools, the boxes' plates, the event window's answers and its way on, the alerts' badges, End Year) rises a
pixel under the pointer and goes down a pixel into a deeper bevel while held, in 60ms down and 150ms up; a disabled, locked or full part
neither lifts nor presses, and a part's edge keeps its clicks as it moves. Style rules for hovering (every rule of the client's sheets
whose selector holds `:hover`): 168 before (on 60e85cb; the review counted 145 on an older build), 185 after; for pressing (`:active`): 7
before (the review: 3), 41 after. And **Motion in Options**: Full or Reduced, as the system asks (`prefers-reduced-motion`) until chosen,
kept in `praetoria.settings`; Reduced takes away the lifts and the transitions. (docs/VISUAL_SYSTEM.md 2.8 and 4.11; docs/WEB_CLIENT.md,
"Settings"; tests/MotionTests.cs.)

Not kept yet: the turn of the year (a second of ceremony while the engine works), figures that count, fleets that glide and the loading
screen were built and partly checked in a browser, but the work was stopped before every browser script had been run against them on a
machine too busy to give reliable results, so they are left out of this branch (kept on the local branch `m-motion-full-wip`).

## The order of work

1. A week of the small fixes anyone could screenshot: the web-page feel, the map offline, the player's face on others,
   the layout at 1280 by 720, the wording slips (stress, a county, of age), money written one way, rail labels on in a
   first game.
2. Sound.
3. The answer shown inside the event window, and the next report opening by itself.
4. Moment cards for deaths, births, marriages and war.
5. Pronouns and family words in the text engine, the content check, and the editing pass.
6. Event conditions, waiting times, once-only life events and the 20-year check.
7. A goal on screen for each start, and warnings before ruin.
8. Motion.
9. The tutorial on the real screen.
10. Art: faces and scenes.
11. The desktop wrapper, saves as files, Steam Cloud and achievements.
12. War: the battle card, sieges on the map, war weariness.

## For the owner to decide

- Music and sound: settled for now, as both are made from code and need no licence. Recorded music or sounds could still be added
  under credited free licences (a line in CREDITS.md) if the owner wants them.
- The image-model art: disclose it on the store page, or replace the art players see most first.
- The desktop version: wrap the web build, which has all the interface work, or finish the Godot layer, which is far
  behind it.
