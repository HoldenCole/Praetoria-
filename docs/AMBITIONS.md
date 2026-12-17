# Ambitions: the people of the house go after what they want

Built 2026-11-14. The last open item against the rule in docs/PROCESS.md ("One person, not a house"): every relative had
an ambition as data, and nothing came of it but defiance. The panel is on the Dynasty screen.

## What they do by themselves

Every grown member of the house, born to it or taken in, pursues their ambition each year without being told.

| They want | What they do about it | They have it when |
|---|---|---|
| A command of their own | Take a command that stands empty; rise in their service | They have commanded a fleet of the house for three years |
| A fortune of their own | Save; found a venture with their own money once they can afford the cheapest; take a share of what it earns | Their purse reaches 5,000 |
| To see the house rich again | While the house is poor (under 6,000) they keep 300 credits and give the rest; while it is only thin (under 15,000), a third of what they can spare. They found a venture for the house, and its cost counts; so does what it brings in, 200 a level every year it stands | They have given the house 3,400 credits of their own, in money and in what they built |
| To rise in their service and be heard | Work at their service and their speaking | They hold an office of state, or have risen far |
| To be the ablest of the house | Measure themselves against whoever of the house stands highest in learning and rank (not the head's seat); the two grow cooler toward each other | They are well ahead of that person |
| The seat of the house | Build a standing to rival the heir's | They stand to inherit |
| A great love | Court whom they like (docs/MARRIAGE.md) | They are married for love |

"How near" is shown for each, from 0 to 100, with a line saying what they did this year.

A venture a relative founds is the house's, and carries their name as founder. One who wanted a fortune takes a hundred credits a
year from it for each of its levels.

Having had what they wanted, after four years they set their mind on something else.

## What they ask of you

Not in their first year, and no more than once in four years, one of them asks the head for something that would help:

| They ask | Granting it costs | Granting it does |
|---|---|---|
| The command of a fleet whose admiral they think they could better | The regard of the admiral put out | They have the command |
| A stake to found a venture | The venture's cost, from the treasury | They found it for the house |
| A word spoken for their promotion | 2 influence | They rise a rank in their service |
| To be named your heir | 2 legitimacy and the regard of whoever the law would have given | They are named (see below) |

- **Grant it** and they think better of you (+12), and better again when they finally have what they wanted.
- **Say no** and they think worse of you (−8; −15 for the seat).
- **Say nothing** for two years and they take it for a no (−5).
- **Not the same ask twice** (the persona playtest, B-21: "the same request with a new name"): within ten years of one of the
  house asking for a command or a stake, nobody else of the house asks the same (`AmbitionSystem.KinAskGap`). The one who asked
  may ask again in their own time. A word for one's own promotion is one's own, and is not held back.
- **A word names the step** (dynast R4: the year-8 card said word for word what the year-4 one had): "asks you to speak for his
  promotion to Captain", and the card says where they stand: "He has been a Commander in the Navy for four years, and would be a Captain." One who wins that step
  before the answer, by service or otherwise, no longer asks for it, and nothing is said.

That is the whole of the head's part. They get there, or do not, either way.

**Thwarted.** Ten years of wanting it, little to show, no step further in the last four, and a head who has said no
more often than yes: they think a little worse of you every year, and an event comes of it. One elected quaestor last
year is a step nearer, however far the consulship still is.

## A named heir

The head may name anyone grown of the house to succeed them, ahead of whoever the succession law would give, with or
without being asked. A named heir stands first under any law. Passing over the law's heir costs the house 2 legitimacy
and that person's regard for you and for the one named. The head can leave it to the law again at any time, and a named
heir who dies or leaves the house is named no longer.

## Events

Four, in `content/events/ambitions.json`: what they wanted; no nearer it; a venture of their own; the heir is named.

## For content

- Flags: `kin_asks_for_help` (each year); `kin_fulfilled`, `kin_thwarted`, `kin_founded_a_venture`, `heir_named`,
  `kin_refused` (deeds). Character flags `has_what_they_wanted`, `thwarted`, `founded_a_venture`, `asking_the_head`.

## How it is built

- `Character.Pursuit`, `Business.FounderId`, `House.NamedHeirId`, `World.Founders` (who began a venture, until it stands).
- `AmbitionSystem` runs for the player's house at the start of the year's reckoning and uses no dice. Founding goes
  through the same command the player uses.
- With the family autonomy setting at zero nobody pursues anything.

## Checked

Eight tests. The soak passes on all eleven starts with a random player who grants, refuses and names heirs; all four
events fired in it. In the browser on *The Old Lion*, touching nothing but the first request: three relatives had
pursuits by the second year; one asked to be named heir in the third and was; another put a hundred credits or two of her own
into the house in each of four years.

## Quarrels and failures

**Two who want one thing.** When two of the house are after the same prize (standing for the same office, asking for
the same fleet, or one wanting the house that the other stands to inherit), they quarrel. Each thinks 3 the less of
the other every year it lasts, down to −60, and the ambitions panel says who quarrels with whom over what. The first
year, there is an event: stand behind one (they think +10 of you, the other −10), tell them both it stops (both −3
toward you, +8 toward each other), or keep out of it. The quarrel ends when the prize is settled or one of them wants
it no longer.

**A failure is marked.** A relative who stands for an office and is not chosen, or loses a battle in command, has it
written into their life as a failure. It costs their renown (−3), their nerves (stress +5), and counts against what
they want. There is an event the first time the head hears of it. **Three failures and they give the hope up** and
turn to something else; if the head never once helped, they think 4 the less of the head for it. The head's own
failures are written down the same way.

## Where an ambition comes from

A child who comes of age without one is given one. **Two in three want what they were brought up toward**: a command
for one raised to arms, the Senate for one raised to the forum, a fortune for one raised to the counting-house (or to
see the house rich again, if it is poor when they come of age). **One who was set against their own bent wants
something that is nobody's plan**: to outshine everyone, if they are proud or ambitious, or a love of their own. The
third in three is left to the dice, as all of them used to be. So the course you set a child (docs/EDUCATION.md) is
also a say in what they will want, and forcing one against their nature has a cost you meet ten years later.

**The loser of a quarrel** over an office or a command, when the other one gets it, thinks 8 the less of them and
stops coming to table. The winner has nothing to forgive.

## Outgrown (2026-11-28)

A review found a Fleet Admiral who still wanted to "earn a command". As each year opens (`AmbitionSystem.Outgrow`, before the
year's reports are drawn) an ambition someone has outgrown is changed:

- **Anyone** on the navy's ladder at Admiral or above (rank 5 of 6) who wants to earn a command has earned it by rank, and now
  wants a fleet of their own to command (*Command a Fleet*), unless they are of another house and command one already (next). The
  head is told so in the year in brief; one of the house begins the new pursuit with the note "Has earned a command by rank, and
  wants a fleet of their own."
- **One of another house** who wants to earn a command and commands a fleet has the command they wanted, and now wants to outshine
  every rival.
- One of the player's house who commands a fleet, at any rank, is left to the pursuit above: having what they wanted is a story of
  its own, and they want something else when it is over, never the same command again (veteran W9: Corvin "had what he had
  wanted: a command of his own", and the next year wanted "to command a fleet").

The events audit (docs/TOOLS.md, "The events audit") reports anyone it finds still wanting to earn a command at Admiral or above,
or commanding a fleet of another house: none, after this.

**Rich again (2026-12-11).** The QA review of the House window found Ysolde Castellan wanting "to see the house rich again" beside
"1st, richest of 30". As each year opens, after the above (`AmbitionSystem.RichAgain`), one of the player's house who wants to see
the house rich again, when its treasury stands at 15,000 or more (where they stop giving to it), has seen it, and now wants a fortune
of their own, as one raised to the counting-house in a house that is not poor does. The pursuit begins with the note "Has seen the
house rich again, and wants now a fortune of her own." The head's own aim is reckoned apart, by the house's worth (docs/GOALS.md).

## The house divides behind a quarrel

Closed straight off the register on 2026-11-15 (the second half of docs/GAPS.md A5). While two of the house quarrel
over a prize, each of the others, the head apart, who thinks better of one than of the other by 10 or more stands with
that one, and thinks 2 worse of the other each year it lasts (never below −40 on that account). Each of the two is
shown with how many of the house are with them and how many against.

## Not in this piece

- **Only your house.** Nobody in any other house pursues an ambition this way.
- ~~Standing for office is not theirs to do.~~ Closed by the ladder of offices (docs/LADDER.md): one who wants to rise
  and be heard, or to be first, now puts their own name down for quaestor, aedile or praetor.
- ~~A venture cannot fail, so that failure is never marked.~~ Closed: a venture that goes three years without a
  profit is wound up, and its founder has failed at it (docs/ECONOMY_MARKET.md, section 11).
- The numbers are first guesses.

## The head settles a quarrel; not yet; what would help (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, Family).

**Finding for one of two** (`AmbitionSystem.Settle`, `AmbitionCommand.Settle`). The prize decides what it does: an office,
and the other's candidacy is taken down; a command, and it is granted to one and refused the other; the house, and one
is named heir. `SettleMoves` gives the three figures the head is shown and the same three are applied. The one told to
leave it has the prize written on their pursuit (`StoodAside`) and does not quarrel over it again. A wilful relative
(`CourtshipSystem.Wilful`) does not take their name down at the head's word, and the refusal says so beforehand.

**Not yet** (`AmbitionSystem.Defer`, `AmbitionCommand.Later`): once for each request; the wait begins again; 2 regard.
**Wait** for one who asks your leave to marry (`CourtshipSystem.TellToWait`, `SettleSuitCommand.Wait`): once; 3 regard.

**What would help** (`AmbitionSystem.HelpSays`): a line for each ambition saying what the head can do toward it and where. One who
wants a command and holds one is not told to find a fleet: each year in it brings them 34 nearer (`HeldYearly`), so the line says to
leave them in it and how many more years it takes ("after 2 more years in it"). How the head has answered is said in counted words
(`AnsweredSays`): "you have never helped, and have said no twice", never "helped 0 times".

## A stake's yield in the request (2026-12-06)

The persona playtest's second round (M-02) found requests to found a venture that showed the cost (2,000 and 10 materials) and
never what the venture would earn. A request for a stake now names the venture it would found, where, what it would earn a year at
the price the house would get (and at the market's, where they differ) and when it pays back, as the venture table reckons them
(`VentureProspect`): "a Shipyard Company at Sorrow, which would earn +847 a year at the price your house would get (+800 at the
market's) and pay back in 5 years". "Not for ten years" holds: a test answers the request from the report, as the player does,
and runs the whole year's turn nine times with no ask from her (`AmbitionSystem.HushYears`). Checked in
`tests/R2PeopleMTests.cs`.

## Wants that are asked (2026-12-16)

The persona playtest (round 5) named the failure: a brother who wanted a great love for twenty-four years and never once said so. A
probe of four 24-year games found the silent ones were all of three wants, and each now asks:

- **A great love.** One unwed, unpromised and courting nobody asks the head for leave to court the person of another house they have
  most spark with (`CourtshipSystem.Spark` of 10 or more, free to be courted, within the years). Granted, the suit begins as their own,
  with 15 favour for the head's leave, and the match, if it comes, is a match for love. Asked in their own words on the card.
- **A great love, wed to the head and not for love.** The spouse asks the head to keep a season at home, away from the Senate: 1
  influence, and the marriage 12 warmer. A marriage that reaches 85 warmth comes to count as a match for love, and the want is had.
- **A fleet, or the seat.** One who wants a command when no fleet of the house has one they could take, or the seat while not yet fit
  to ask for it, asks a word for a step in their own service instead.

The probe: of the kin and spouses of six years or more in the house, eight never asked before; two after the love ask and the word,
one of them a spouse wed to the head for whom the season was then added.
Checked in `tests/WantsAskedTests.cs`.

