# Written stories

The open game is the game: any start, any aim, no plot but the one the player makes. A written story is an extra way in, chosen before
the first year and never offered inside a saga already begun.

**On the title.** "Begin a saga" shows the open starts and is what the title opens on. "Play a story" beside it shows the stories.

**What a story is.** A start of its own (people, houses, wars already burning) and a list of chapters. Each chapter is a report raised in
the year it names, with a choice of three; what was answered decides the words of later chapters and which ending is reached. Everything
else in the game runs as it always does, and the saga goes on after the last chapter as an open one.

| Story | Lead | Chapters | Endings |
|---|---|---|---|
| The Borrowed Name | Ilan Corvane, a plater's child sitting in a dead heir's chair | 11 over 13 years | the true name told, the name kept, the rising led |
| The Long Command | Sabine Orrel, the lieutenant who brought nine ships of forty-one home | 11 over 12 years, at war from the first day | the chair, home, the charter |
| The Loving Cup | Ansel Lathom, married to the daughter of the man who died with his father | 11 over 12 years, at war from the fourth | the truth told at the table, the cup drunk, the debt paid |
| Nine Days at the Gallows | Ottoline Wray, engineer, left to hold a fortress for nine days and never told to stop | 11 over 12 years, at war from the first day | the keys handed over, the door shut on both houses, the order handed back |

All are original: no person, place, name or turn of plot is taken from another work.

**Files.** `content/campaigns/<id>.json` names the start, the scene and the chapters; the start is in `content/scenarios` with
`"campaign": true` (which keeps it off the open starts) and may open with `"wars": [{"by","on"}]`; the chapters are `moment` events with
their words in `content/text`. A chapter:

    { "event": "...", "year": 4, "if": "flag|other+!third", "war": {...}, "tellings": [ { "if": "..." } ] }

A story may also have `"asides": [ { "event", "holding", "if" } ]`: scenes that wait on a deed and not on a year. The first year the head's
house holds that world or station, the aside is told in place of a chapter, once; the chapter follows the year after.

`if` can also ask `war:<house>`: the head's house is at war with that one.

`if` reads world flags: `+` is and, `|` is or, `!` is not. A chapter whose `if` fails is passed over. `tellings` choose between the
report's versions.

**The rules it keeps** (`CampaignSystem`):
- One chapter a year at most, in order.
- The cast do not die of age while the story is being told. A battle wounds them and does not kill them. They can still die by a blade; a chapter that needs someone gone is passed over.
- A world that a story names in `"keep"` is not lost while it is being told: no house of the Reach sails against it, and a siege that would have ended it begins again. The player may sail out.
- The war over such a world is the story's: no envoy or terms come from the other side, and no suit at law. The other houses make no
  matches for the people of a story while it is being told.
- The story ends if its lead is no longer the player.
- An answer's chips say what it costs, and who will remember it, but not how: the figure is shown once the answer is given (`ChipLines.Untold`).
- An open start is never given a chapter.

Tested in `tests/CampaignTests.cs`, which plays each story to each of its three endings.
