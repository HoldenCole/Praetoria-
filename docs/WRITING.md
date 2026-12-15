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

## The generated cards (round 3)

The cards the engine writes from the state of the world, not from a report's text, are held to the same voice (the persona loop,
round 3: "the writing pass has not reached the generated cards"). Each is a scene with a speaker and a thing on the table, told in
one of two or three versions by a hash of what it is about, so a reloaded game says the same; the figures stay in the card's Facts and
chips, exactly as they were.

- **The hearing before the bench** (`Systems/LadderSystem.Hearing.cs`; docs/LADDER.md): a case with its facts, one of thirty-six,
  told by the clerk, either advocate, the claimants' own speaker, the usher or the judge's own reading; choices are the spoken verdict
  and the finding, 4 to 16 words. A house's bench does not hear a case twice in thirty years (round 4).
- **The suit, the suitor, the ward and the place at the door, the agents** (`Presentation/Questions.cs`: `SuitSigned`, `SuitorSays`,
  `DoorSays`, `AgentsSay`): the plaintiff's note in the margin, the suitor's head at the door, a letter or an envoy with a portrait,
  the ward's letter, the spymaster at a shut door. "A Proconsul house with a legitimacy of 76" is now "a Proconsul house whose name
  nobody questions"; the figure is in the Facts.
- **The rival speaks** (`Presentation/RivalWords.cs`, `RegardDeeds.Pool`): sixty-four slights, each with two sayings; a house reads
  none twice in twenty years. See docs/LIFE.md, "Why they think it".
- **The speech in the chamber and the vote on the first rung** (`Speeches.Words`, `YearMoments.GreatVote`): docs/SENATE.md.
- **The courtship and the wedding** (`CourtshipSystem.Act`, `CourtedSays`; `MomentWords.CourtedWhy`): each act told as a small scene;
  the wedding's line remembers the suit ("three years after Marcus Vega first asked, over Tavish Thalen's suit"), and still says who
  pays the dowry to whom.
- **The death of a spouse's parent, sibling or grandparent** (`Ties.Grief`): told as the spouse takes it, before the house's new head
  and the figures: "Octavia Lucent, your wife's mother, is dead at 71. Valeria has lost her mother. She keeps the last letter from
  her mother on the desk, unanswered, and nobody moves it."

**The closest true tie** (`Presentation/Ties.cs`): given two people, the nearest thing between them in words, "your wife", "your
wife's mother", "sworn to you", "your old enemy", "of your year at the Academy", "your friend since year 4", "of your wife's family".
Blood and marriage first, then an oath, an enemy, the Academy year, a friend, a mentor. It is said where the record matters and no
card said it: the gallery at a hearing, the praetor who hears your suit, the suitor, the one at the door, the agents' master, the
first left out of a count ("the first left out was Valeria Vega, your wife, with 9"), the names of a count in the year in brief. In
a list of names (`Ties.Worth`) only a tie of record is said, never a bare "no friend of yours".

**The callbacks** (`Presentation/Callbacks.cs`; the persona loop, round 3, the family): the game remembering who people are. Where a
generated card names a person or a house the head has a true tie to, it says the tie, and says nothing for a stranger.

- **A house** (`Ties.HouseWords`, `HouseNamed`): "House Lucent, your wife's family,", "your old enemy's house", "your friend Pell's
  house", "a house of your year at the Academy". Said on the bench (the hearing's chronicle line, in the third person through
  `Ties.Third`: "his wife's family"; the appeal), the vote on a house and the motion carried against yours.
- **A person** (`Callbacks.Face`): under every face on the war, the count, the vote and the death cards, the tie first: "your wife's
  brother · head of House Lucent".
- **The count** (`Callbacks.InTheCount`): one of yours who stood in the same count: "Your wife stood in the same count and came
  third, with 14: one vote short of the last seat." A spouse who lost by a little says so on the steps.
- **The war** (`Callbacks.War`): a war declared by the spouse's family is the spouse's scene ("Valeria reads the declaration twice,
  and goes up to her rooms without a word"); a year-mate, a friend, an oath or a mentor who declares is named as one.
- **A death in the spouse's family** is the spouse's moment (`YearMoments.Kin.cs`; docs/LIFE.md, "Deaths in your spouse's family").

**The suit as a scene** (`Presentation/SuitScenes.cs`): a courtship keeps the acts it was given (`Courtship.Acts`), so the one who
answers remembers them. The confirm before a match opens on the other house's head, or the one courted, hearing the terms and saying
what the suit did: "“Three years,” Marcus says. “The star charts in the cedar case, which hang in our hall, and the evenings in the long
gallery. I am only the last to be asked.”" The answer is spoken in the chronicle, and said in the outcome box: "“Not on these terms,”
Marcus Lucent said, and had the door held." The wedding card has the one married remembering the suit on the day: "“Our hall still
has your star charts in it,” Valeria says at the wedding breakfast."

**The chronicle's headline** (`ChronicleNotable.Weight`, `Headline`): the lede of the Chronicle says the year's weightiest line, not
its last: a death, then a war or a peace, then a conviction, a birth or a wedding, an office or a succession, then a line a report
wrote, an ordinary line, and a routine verdict or a receipt last ("finds for", "pays").

## The chronicle as a book

The Chronicle opens on **The book** (`ChronicleBook`, `BookPages.razor`); the full log is a click away under All.

- **A year as a paragraph.** Each year is a short paragraph in the past tense and the third person, made from the year's history lines,
  the house's deeds and the war ledger (`ChronicleBook.Facts.cs`). It leads with the year's weightiest event of the house: a death in
  the house (merged with the succession: "Aurel Castellan, head of the house, died at 72, and Corvin Castellan, his son, succeeded
  him"), then births, weddings, offices won, wars declared and ended, convictions, rank gained. Up to two more major things follow,
  then the year's best report line kept whole, then the minor things joined in one sentence ("Besides, ..."), then at most two pieces
  of news from the Reach ("Beyond the house, ..."). Routine lines (orders, stances, the year's returns, a judge's day) are left out. A
  year with nothing of the house in it says so. A person is named in full the first time, by the given name after, and by he or she
  when already named in the sentence; no name twice in one sentence.
- **Chapters.** Each head's years are a chapter, "The years of Aurel Castellan, I to IV", with its arc in two sentences: how long the
  head held the seat and where the house stood among the houses at either end; then what the years held and how they ended.
- **Lives** (`LifePage`, `LifePages.razor`): when a head dies or yields, a page of who they were, the offices, the wars, whom they
  married, the children, the enemies, how it ended, and a closing line chosen by the name the Reach gave them, else their nature, else
  their renown. The living head's page is the life so far. Its wars are the house's own and the Reach's wars beyond it in those years
  ("the Reach's war with the Vashti Khanates, still being fought (from XVIII)": `LifePage.BeyondSays`, the playtest of 2026-12). The succession screen gives the old head's closing line and a link to it.
- **The saga's close** (`Epilogue.Close`): the title, the opening, each chapter's title and arc with its head's closing line, the
  house's record, and the last word.
- The year's numeral is a Roman one, in the margin, in Cinzel brass; the paragraph has a drop capital when it runs to three lines.

## Checking

After a batch: `dotnet run --project src/Tools -c Release --no-build -- validate` and `python3 validate_praetoria.py`, both with
no errors, and no "—" or "–" in what was written. The tests (`tests/ProseTests.cs`, `tests/R2WordsATests.cs`) read the same rules
across the screens and the choice labels. `tests/R3TruthWordsTests.cs` plays four starts for sixteen years and reads every line of the
year in brief, the year's moments and the chronicle for the seams the persona players found: "you" in the chronicle outside a
quotation, a space before a comma, a doubled stop, a brace, "(s)", a dash, "turn" for a year, and a house or person named twice in a
few words ("House Ferro moves that the Senate commission House Ferro"). A sentence the engine builds says what happened: a war lost
without a hull lost does not close on the dead, a whip that moved a house only to stand aside does not "turn" it, and a house that
moves about itself is named once.
