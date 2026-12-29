# What stirs of itself

Built 2026-12-29: the six ideas the owner took from `IDEAS_FROM_OTHER_GAMES.md`. Six things that begin on their own, go on
year by year whether or not anybody answers, and end differently according to what was done.

They share three rules.

- **One deed, one price.** What the head may do about any of them is a *deed* (`Deeds.cs`, `DeedCommand`). A report and a
  window offer the same deed with the same words, cost, refusal and result. In content: `{"type":"deed","of":"murmur","act":"buy"}`.
- **Told once.** Each raises a flag that begins `stirs_`. A yearly report is drawn from those that wait; one of them in a year at most
  by itself, and one that comes of an answer is told at once. A flag not told in two years is let drop.
- **No dice.** Everything is worked out from the world and a salt kept in the save, so the same save goes the same way.

| What | Where it is seen | Code |
|---|---|---|
| A guest at the house | House, Household | `GuestSystem` |
| Habits that rub off | House, Household | `CompanyHabits` |
| Houses banded for an Act | Laws, The Reach | `BandSystem` |
| Trouble gathering round one name | Senate, Orders | `MurmurSystem` |
| A captain sent after you | You, A life | `HunterSystem` |
| Towns of the far country | the map; a system's window | `TownSystem` |

## A guest at the house
From the fourth year, somebody asks for a year under your roof: a retired admiral, a judge without a bench, a cousin with debts, a
banker whose bank is gone, a singer, a maker of charts, a surgeon, a duelling master. Choose the room (each has one they sleep well
in and one they do not), who sits beside them, and whether to make an evening of it. At the year's end they leave warm, politely or
cold. Warm, they leave something behind, or can be asked to stay for good. Whoever sat beside them learns something of their craft
and takes on a little of their habit.

## Habits that rub off
Teachers, spouses, mentors, friends, those taken in and guests each lend a habit, a few points a year. At 30 points the head is asked
whether to keep it (seven habits, each with an opposite it drives out); at 18 a child of the house simply has it. Two in a lifetime
at most.

## Houses banded for an Act
Every six years or so, houses that would vote for the same change of law sign one sheet, name a leader, and give whoever leads the
Reach until the year's end. Asked to sign, the head may sign, sign for a price, or not. Asked as the one who leads, the head may let it
go to the vote, pay each to forget it, buy one name off, or refuse. Refused, they walk out for three years: their seats are empty, and
the one who refused loses 3 legitimacy a year. The head may gather names too, where two houses would sign.

## Trouble gathering round one name
A general with a grievance no longer crosses overnight, and a region no longer leaves in a night. Trouble gathers first round one
person: **the grumbling**, **the letters**, **the oath**. Heat rises or falls each year by causes the window lists. It goes on at 55 and
72, and breaks at 88; at nought it is forgotten. At any stage it may be cooled with money, an honour, a friend talked round or a word to
the one who leads; or ended by an arrest, at odds shown beforehand, which breaks it at once if it fails; or joined. When it breaks,
everyone who swore goes too, by the rules of `CAESAR.md` or `BREAKAWAY.md`.

## A captain sent after you
A house that thinks ill enough of you (−25) hires a captain, with a ship, a face and a past. They take a convoy every other year, four
times at most. Write to the house that pays, outbid it, guard the convoys, pay the captain off, set a trap with five hulls, or fight them
blade to blade. Beaten, they are yours to judge: let go, take on, hand to the courts, or shoot. Let go, they come back three years later
with a scar, on your doorstep, with the next offer in their hand.

## Towns of the far country
Three camps stand in the empty half when the game begins, and another comes every five years, ten at most. In eight years a camp is a
town; in eight more it declares itself free. Trade and help bring that sooner. A town may be traded with, helped, taken as a client,
brought in as a world of yours, or raided. Two free towns within six lanes make a league, and somebody must say what it is: citizens,
clients, free neighbours, or a danger. If you do not, whoever leads the Reach does. A town is drawn on the map once its star is on your
charts, and no colony may be sent on top of one.

## Measured
`praetoria stirrings` plays three starts with three seeds each for 40 years. `STIR_YEARS`, `STIR_STARTS`, `STIR_PICK=last`,
`STIR_VERBOSE=1` and `STIR_SAVE=path` (one save with all six under way) change what it does. On the full map, in 35 years: 7 or 8
guests, 2 to 4 sheets, up to 2 murmurs, up to one civil war, one or two captains, 9 towns with 5 or 6 free, and a league in most games.
Tests: `tests/StirringsTests.cs`.

## How it is checked

`praetoria stirsoak` plays every start with random answers and random orders: posts handed about, fleets sent anywhere, and every deed that is on offer done sooner or later. After each year it looks
for what must never be so (one person in two places, a head of the house at a far station, a house sworn against itself, a sentence with a hole in it, a save that plays on differently from the
game it was made from) and says the start and the year. `SOAK_YEARS`, `SOAK_STARTS`, `SOAK_SEEDS` and `SOAK_FROM` choose the games; it fails if it finds anything. What it found once is kept fixed by
`tests/StirringsMeetTests.cs`.

**Where the new meets the old.** Whether somebody may be given a post asks `Deeds.Away` (they are at a far station or with a company of honour), and whether somebody may be sent asks `Deeds.Free` (they
hold nothing at home). When the seat passes, `Deeds.NewHead` ends what was the old head's own. Anything new that sends people away or belongs to the head goes through these three.
