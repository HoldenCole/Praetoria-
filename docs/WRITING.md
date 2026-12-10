# Writing for Praetoria

The owner asked, 2026-12-10, for a "big emphasis on quality of dialogue, writing, and descriptions". This is how the game's words
are written from here on. It sits on top of the mechanical rules in `docs/CONTENT_GUIDE.md` §2 (tokens, he and she, what the check
refuses), which still hold, and the setting in `docs/LORE.md`.

## What was wrong

Before this pass, none of the 560 reports had a line of speech in it. Nobody in the Reach ever said anything; the game told you
what people felt and what the rules were. The prose was tidy and plain, which is right, but it was abstract ("the matter is
grave", "the houses are watching") where it should have been a thing you can see, and its choices were often two words
("Carry on.", "Say little.").

## The voice

Plain and dry, still: short sentences, ordinary words, no purple. Think of a good historical novelist writing about a senate and
its families: exact, a little wry, never gushing. What changes is that the people in it now talk, and the page has things on it.

1. **Somebody speaks.** Most reports carry one or two lines of direct speech from someone in the scene: a relative, a rival, a
   clerk, an admiral, a courier's letter. Speech is in typographic quotes, “like this”, with an inner quote in ‘single’ ones,
   and a plain tag: says, said, writes, asks. Never "exclaimed", "hissed", "opined".
2. **Speech does work.** A line of speech shows who the speaker is and what they want, or puts the stakes in a mouth. It never
   explains the rules to someone who knows them ("As you know, the Senate meets yearly"). Where a rule must be told, let a
   person who has reason to say it say it, briefly, as the admiral does in "A Standard Against You" below.
3. **People sound like themselves.** An admiral is clipped. A clerk is exact and a little afraid. Kin are familiar and use your
   given name or none. A rival is barbed and polite. An old senator is slow and sure of being listened to. Nobody makes a speech.
4. **A thing on the page.** Every body has at least one concrete particular: an object (the tally on the desk, the seal packed
   last), a place (the anteroom, the gallery, the gate before dawn), a figure the rules hold, a sound, a gesture. Prefer the thing
   to the feeling: not "the house is anxious" but "the steward has counted the plate twice".
5. **End on the turn.** The last sentence of a body leaves the choice open and sharp: what is being waited for, who is watching,
   what the choice will cost. Not a summary of what was said.
6. **Choices are what you do or say.** An action in your voice, specific, 4 to 16 words: "Send the courier back with your answer:
   the house is with Corvin." A choice may be a short line of speech in quotes, with or without an action after it: “Then we will
   give them a better year.” Carry on as before. Never two words where a picture fits; never a paragraph.
7. **Choices agree with what they do.** Read the choice's effects before you write it. One that costs credits spends money in
   its words; one that moves regard down is unkind in its words; one that does nothing is said as doing nothing. Promise nothing
   the effects do not keep and hide no cost they do. A figure in brackets that is already there, "(1 influence)", stays exactly as
   it is, and no new figures go into a label (the screen shows each choice's costs and gains as chips).
8. **Lengths.** Title 2 to 6 words. Body 60 to 110 words: long enough for a scene and a voice, short enough to read in the
   moment. A version (a second or third telling of the same report) is a different scene of the same facts, the same length.

## The house rules (unchanged, and checked)

- British spelling. No em or en dashes as punctuation: commas, colons, semicolons, full stops. A true minus "−" before a figure.
- The player is "you" in a report's title, body and choices. A chronicle line (a `log` effect) is third person and says
  "{self.house}", never "your house".
- Named people are he or she through tokens (`{kin.he}`, `{rival.his}`); people the game has not named (the clerk, the courier,
  the crowd) are "they", or are written so no pronoun is needed ("the admiral says"). Do not give an unnamed person a sex.
- A person's full name once in a string, then `{role.first}` or a pronoun: never `{role.name}` twice in one string, speech tags
  included.
- Only the tokens in `docs/CONTENT_GUIDE.md` §2. `{era:Republic words|Imperium words}` where the two ages differ.
- No religion of any kind: no gods, temples, priests, prayer, blessings, the sacred. No Earth. No machine decides anything. The
  stat is Strain, never "stress". Plain words: say "the house's money", not "fiscal posture".
- The setting is a republic of great houses a thousand years after seven ships came in: a Senate, consuls, houses with worlds
  and fleets, the old kings long gone. Under the Imperium, a throne and a court. Keep to `docs/LORE.md`.
- How people are addressed: by rank or office ("Senator", "Consul", "Admiral"), by given name among kin and friends, "Majesty"
  to one on the throne. Not "sir" or "madam" (the player may be either), not "my lord".
- Ids, choice keys and every logic file stay as they are, apart from the words of a `log` line.

## Before and after

"The Hold Is Shaken" (content/text/throne.json), before:

> Your hold on the throne is not what it was. Nothing has happened yet. But the houses can count as well as you can: standing,
> hulls, the capital, the years. When the count has been low for two years running, someone of rank who has no love for you will
> raise a standard.
> - Pass the fleet in review above the capital. - Open the treasury. - Carry on.

After ("A Low Count"):

> The clerk of the household lays the year's tally on your desk and stays standing. Four columns: standing, hulls, the capital,
> the years you have held the throne. Every total is lower than last year's. “Every house in the Reach can add these up,
> Majesty,” the clerk says. “They have the same numbers we do. If the count is this low again next year, somebody of rank who
> has no love for you will decide it is low enough, and raise a standard.”
> - Pass the fleet in review over the capital. Let them count hulls.
> - Open the treasury: pay the arrears, forgive a debt or two.
> - “Then we will give them a better year.” Carry on as before.

The same rule (two low years and a standard is raised) is there, in the mouth of someone with a reason to say it, beside a
thing on a desk.

"A Standard Against You", after: the rule of how a pretender wins or breaks is told by your admiral, who has just read the
proclamation twice: “Words,” the admiral says. “To sit where you sit, Corvin has to be winning the war, outgun our fleet and bring
ships over the capital. If the war turns, or the fleet is spent, or eight years go by, the rising breaks.”

## Descriptions

A description (a trait, a gift, a building, a world, a law, an office) says first what the thing is like, in a line a person
would remember, then what it does, with its figures exactly as the data holds them. "Brave. Walks towards the noise. Valour +1."
is better than "This character has courage." Keep every figure and every claim about the rules; change the words around them.

## Checking

After a batch: `dotnet run --project src/Tools -c Release --no-build -- validate` and `python3 validate_praetoria.py`, both with
no errors, and no "—" or "–" in what was written. The tests (`tests/ProseTests.cs`, `tests/R2WordsATests.cs`) read the same rules
across the screens and the choice labels.
