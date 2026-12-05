# Quality of life: four playtests (2026-12-05)

The owner asked for agents to play the game, as the review against Steam did, and find what could be better: not only what is
broken, but quality of life like "quiet by default" (docs/WEB_CLIENT.md). Four players played the build at main be92136, each
from one angle:

- **The first hour.** The Old Lion, years 1 to 9, The New Man and the Academy.
- **The long game.** The Old Lion, 38 years and two successions.
- **The people.** The Imperial Court and The Old Lion, 12 years each.
- **The map, war and economy.** The Old Lion and The Risen Officer, 12 years each, with a war fought in each.

Their 61 findings are merged below, those met most often first. Where two or more players found the same thing it says so.
Their screenshots are in the session's scratchpad (playtest/).

## Bugs found on the way

| # | What | Found by |
|---|---|---|
| B1 | A new saga is not saved until the first End Year: close the tab in year 1 and it is gone. The save tooltip says otherwise. | first hour |
| B2 | A failed autosave (the browser full) is silent, and Continue's label names a newer year than the save holds. | long game |
| B3 | The aim step "Name your heir" can only be ticked by passing over the lawful heir, who is left out of the list. | first hour, long game |
| B4 | A dead wife's marriage can still be tended for a year, and it writes to the chronicle. | first hour |
| B5 | The new head is given "Widowed" about his dead father's wife. | first hour |
| B6 | A dead man held a governor's chair for 5 years, until someone was named "displacing" him. | first hour |
| B7 | A petitioner refuses her own petition: "Take her in" is locked because she "will not come". | people |
| B8 | A protégé taken in is called "married into the house". | people |
| B9 | The heir line says "you have no child, so the eldest of the blood" of the player's wife. | people |
| B10 | "An envoy from the house House Thorne is at war with": the enemy is not named. | people |
| B11 | The Ladder tab shows under the Imperium, empty. | people |
| B12 | A finished building is filed under Fleets, and again under Exchange. | long game |
| B13 | A picked fleet's order bar, with its Send button, is drawn under the aim plate; alert badges cover the outliner. | map |
| B14 | Military shows another house's war beyond the Reach as the player's own ("At war 1"). | map |

## Every year: chores and noise

1. **The Senate's year is the same clicks every year.** The duty is three clicks and a box every year; each vote is two more,
   even a vote carried 103 to 0; missing it costs legitimacy. Wanted: a standing choice for the duty ("every year as last
   year"), the vote declared as the house leans unless the player says otherwise, and an alert only for a close vote or one
   aimed at the house. (first hour, long game)
2. **The alerts repeat, double up and cannot be muted.**
   - One event comes as several notices: a death as a card, a toast, an alert and a report next year.
   - "An office of the Reach stands vacant" shows for 37 years; the muster notice comes every year.
   - The votes alert shows even when the chancellor votes for the house.
   - Right-click hides a kind only until the year ends.

   Wanted: one notice for one event, "never show this kind" in Options, and an alert only when the player can act on it.
   (all four)
3. **An alert opens a place where nothing can be done.**
   - The governor alert opens the map; the appointment is in House, Estate.
   - The health alert opens the family tree; the physicians are on You.
   - Peace terms are on the Fleets tab, not the Wars tab or the war's alert.

   Wanted: each alert opens the control that answers it. (first hour, long game, map)
4. **Moving a fleet takes three clicks and right-click does nothing.** Wanted: right-click a world to send the picked fleet, as
   in Stellaris; the order bar stays for the odds and the supply. (first hour, map)
5. **The map has no keys and no search.** Only Page Up and Page Down zoom. Wanted:
   - arrows or WASD to pan, and Home to the seat
   - a key to cycle your fleets
   - a "find a system or world" box
   - holding names shown with their system names ("The Lion's March · Greywater"), on the map and in every alert. (map)
6. **Warnings come too late or not at all.**
   - Fuel: the first word is "the tanks are dry", although Military counted the years down. Wanted: a warning at two years left.
   - The marshal says "the fleets wanted nothing" while the reserve stopped him buying fuel.
   - Full pools: the yearly refill is lost without a word.

   (first hour, long game, map)
7. **Saving.** Wanted:
   - save as a saga begins and when the page is hidden or closed (B1)
   - a few rolling autosaves
   - smaller saves: a 33-year saga no longer fits three kept slots
   - each save's size shown. (first hour, long game)

## Often: what you need at the moment of choosing

8. **The build list gives the cost but not what a building yields.** Wanted: yield, upkeep and payback on each row, sortable.
   (first hour, long game)
9. **Long lists cannot be sorted or filtered.**
   - Found a venture: 307 rows, or 42 of one kind, one row per world.
   - Worlds cannot show "mine only".
   - Belt claims put the ones too far away first.

   Wanted: sortable columns everywhere (the Houses table already sorts), a filter for "mine" and "possible now", one row per kind
   of venture with a choice of where, and "never pays back" hidden. (long game, map, first hour)
10. **Nothing shows what is being built, and outliner rows say little.** Wanted: an "under construction" section with the years
    left; for fleets the year they arrive, readiness and supply; a siege's "1 of 4 years". (long game, map)
11. **A death empties posts without a word, and the orders die with the person.** A steward's seat stayed empty for 4 years
    with 24,000 unspent; the new steward's order went back to "as they judge". Wanted: the order kept with the post; an alert for
    each post emptied, with the best person offered in one click; the succession screen saying what lapsed, with a link to fix
    each. (long game, first hour)
12. **Opinion figures do not say why.** A rival at −56 shows two reasons that make 6 of it. Wanted: each cause with its value
    and the years it has left, as CK3 shows. (people; large, as the engine keeps no record of the causes yet)
13. **Suitors are hard to compare.** No traits, no regard of the suitor's house, no bench. A dowry the house cannot pay is not
    marked until the suit is begun. Betrothals show only on the Marriages tab. (people)
14. **The Senate hides what decides a vote.**
    - A whip's swing is only in the button's tooltip.
    - An Act's motion does not say what the law does.
    - Who cares about a motion shows only sometimes.
    - Pleaders show no scores, and the last one is not remembered.
    - An election comes without warning, and the remedies offered cannot be used in time.

    (people)
15. **Reports leave out what matters.**
    - A kinsman asking to be named heir does not name who loses by it.
    - "Lead from the front" shows no chip, though Military knows it means +10 percent power and twice the risk of death.
    - The result box says "nothing changed" when the change comes at the year's end.

    (people, first hour)
16. **The same request comes back year after year.** Wanted: a standing answer ("not for ten years", "never a place"). (long
    game)
17. **Acts on a person are scattered.** Visit and slight are on the profile, the gift in Houses, the physician on You, and harsh
    acts on the tree. Wanted: one menu on every portrait. (people)

## Sometimes, or larger

18. **The money traps itself.** The steward keeps a 2,000 reserve while the treasury is short and the head's purse grows. Later,
    40,000 lies idle with no word. Wanted: let the steward draw on the purse, or warn; note idle wealth. Also warn when a
    project's yearly shares would take the year ahead below nothing, and restart a stalled site by itself. (long game, map)
19. **No aim after the first generation, and three guides that pull different ways.** The aim, the first years list and the
    ambition disagree. Wanted: one list, and a new aim for each head. (first hour, long game)
20. **The map's fleet orders.** Merge, stance and lay up are all in Military. Wanted:
    - the main orders on the map
    - a quantity and a queue for hulls
    - "buy the shortfall" on a plate locked for want of goods
    - repeating trades. (map)
21. **War.** Wanted: the war's goal chosen when it is declared, as a casus belli is; the peace terms on the Wars tab; map modes
    for who is hostile, the deposits and unrest. (map)
22. **Promises are not tracked.** A vote promised or a repeal promised survives only as a line under You. Wanted: an
    obligations list. (long game)
23. **The number keys move with the head's career, and Ctrl+Z is not Undo.** Wanted: a fixed order, the same digit closing its
    window, Ctrl+Z, and a key to centre on the seat. (first hour)
24. **Enter ends the year.** A stray Enter just after a box closes ends the year. Wanted: Enter ignored for half a second after
    a box closes. (map)
25. **Smaller:**
    - "START HERE" on the Academy leads away from the map.
    - Opaque marks on house pages; "house of rank" without the rank.
    - The succession law's header is not a link.
    - You, Relations pads with people at 0.
    - The Commission picker buries your own house.

## What was done (2026-12-05)

Five agents took the list in parts, and the parts were merged and checked together: every bug and every item above has been
answered, at least in part. What each part did, and where it is written up:

| Part | Items | What changed | Written up in |
|---|---|---|---|
| Alerts and chores | 1, 2, 3, 6, 16; B12, B14 | "Every year as last year" for the seat and a rank's work; a vote no one declares is counted as the house leans, and only a close vote or one aimed at the house is an alert; one notice for one event; "never show this kind" in Options; each alert opens the control that answers it; fuel warned at two years; the marshal and steward say what the reserve stopped; "Not for ten years" and "Never ask again" | LADDER.md, SENATE.md |
| Map, fleets and keys | 4, 5, 10, 23, 24, part of 20 and 21; B13 | Right-click sends the picked fleet; arrows or WASD pan, Home or H to the seat, F cycles fleets, Ctrl+F finds a system or world; holdings named with their systems; outliner fleet rows and "Under construction"; an Orders button on the map; hulls laid down by the count; the war's goal chosen at the declaration; peace terms on the Wars tab; Diplomacy, Deposits and Unrest map modes; fixed number keys, the same digit closing; Ctrl+Z; Enter held for half a second after a box | WEB_CLIENT.md, GALAXY.md |
| People | 12, 13, 14, 15, 17, 22, most of 25; B4, B5, B7, B8, B9, B10, B11 | Each opinion with its causes; suitors compared in columns; the whip's swing, what an Act does, who minds your vote, pleaders' scores and a warning a year before an election; reports name who loses and what changes at the year's end; one menu of acts on every portrait; promises listed on You; marks explained; the succession law a link | HOUSEHOLD.md, SENATE.md |
| Saving, posts and aims | 7, 11, 19; B1, B2, B3, B6 | Saves packed (a 30-year save from 1.66M characters to 161K), saved as a saga begins and when the page is hidden, the last three years kept, each size shown; a failed save said; a post's orders kept with the post; one alert for each post a death empties, with the best person in one click; the succession screen's "What passes, what lapses"; the lawful heir offered; a new aim for each head, with the ambition on the same plate | GOALS.md, HOUSEHOLD.md, WEB_CLIENT.md |
| Money and lists | 8, 9, 18, part of 20 | The build list's yield, keep and payback, sortable; sortable heads on the long lists, "Possible now" and "Yours only"; ventures one row per kind; the steward may draw on the purse with leave; idle wealth noted; a project's yearly shares warned; stalled sites restart; "Buy the shortfall"; standing orders to buy or sell each year; the ledger's goods given their worth; the year's turn besides broken down | MONEY.md, BUILDINGS.md, ECONOMY_MARKET.md |

Also: the Academy's card says "tutorial", that it comes before the map, and that The Old Lion is the start on the map; an alert
kind hidden in Options counts on no pip of the rail.

### Left for later

- The queue for hulls (item 20): a count can be laid down at once, but there is no queue.
- An admiral's or captain's death raises no empty-post alert (item 11 covered the council, governors and court).
- Opinion causes last rather than fade (item 12): fading would be a design change.
- Standing orders are the player's only: the houses of the AI do not use them.
- Aims are written in code, not content, and carry no rewards of their own (item 19).

### Checked together

With the five parts merged: 1,990 tests pass, the CI steps pass, the soak of every start over two seeds has no failure, and the
events audit (every start, 20 years, three seeds) finds no event that misfires. In a browser, on the published build: keys, mapkeys,
saving, aim, sorting, duties, moments, profiles and numbers pass; answers and firststeps pass once the scripts were taught two things
that are new and meant: the box an empty post's alert opens (answered "no"), and the build list as a table, whose rows are the
buildings and not the shipyard's "Lay down".

Mended on the way: Escape on the map closes a system's or the Reach's window before it opens the menu; and the "Every year as last
year" under a duty already done stands in from the edge of the Duties panel, as the line above it does.
