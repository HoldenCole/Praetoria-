# Personal wealth, house wealth and the dynasty's assets

Built 2026-11-14. From the roadmap's person-and-family group. It follows the rule in docs/PROCESS.md ("One person, not a
house"): what a relative does with their money is theirs to decide. The panel is on the House screen.

Before this a house had one treasury, a person owned nothing, and an heir received everything.

## Purses

Every grown member of your house has a **purse** of their own, apart from the house's treasury. So do you.

| What fills it, each year | How much |
|---|---|
| The allowance (not for the head) | 0, 100 or 300 credits, from the treasury |
| The pay of their service | Half their rank, rounded up, in hundreds of credits |
| An estate they hold | 200 |

**Your own purse.** As head you can move credits between it and the treasury. What is in your purse is yours: it goes by
your will and not with the house, and when the house's creditors come they cannot touch it. A head who takes from the
treasury while keeping the family on a mean allowance is seen doing it, and thought the worse of.

## The allowance

One setting for the whole house.

| Allowance | Each grown member a year | How they take it |
|---|---|---|
| Mean | 0 | They think worse of you every year, the wilful twice as fast |
| Customary | 100 | Nobody remarks on it |
| Generous | 300 | They think better of you every year |

If the treasury cannot pay it, it goes unpaid and they mind.

## What they do with it

Their own business. Each year, by temperament:

- **They put it into the house.** When the treasury is in the red, someone who thinks well of you and has something put
  by gives up to half of it, unasked. The steady (honourable, loyal) always do.
- **They spend it on being seen**, if proud, arrogant or set on outshining rivals.
- **They lose it at the tables**, now and then, if they have little discipline and no steadiness.
- **They put it by**, if greedy or set on a fortune.
- **They live within their means** otherwise, and keep no more than 2,000.

**Debt.** A purse can go below nothing, and a debt grows by a tenth a year. At 800 owed you are told. You can pay it from
the treasury (they are grateful) or from your own purse (more so), or leave them to it. Past 2,000 owed the creditors come
to the house itself: they are paid from the treasury as far as it goes, the house loses 2 legitimacy, and it is talked
of.

## Heirlooms

A thing worth leaving to someone: a signet, a sword, a library, an estate. **It belongs to a person, not to the house.**

- A house of an old name, or of the third rank and above, begins with one, held by its head. A new name has none.
- **Give it** to anyone, in the house or out of it. They do not forget it.
- **Sell it** for what it is worth; the money is yours. Selling what the family has always had costs the house 3
  legitimacy, and your blood kin resent it.
- **Leave it** to someone in your will.
- An estate pays its holder 200 a year.

## The will, and the estate

When a head dies three things happen, and they need not agree:

| What | Goes by | Who gets it |
|---|---|---|
| The house: its name, worlds, fleets | The succession law | The heir |
| The dead head's purse and heirlooms | Their **will** | Whoever it names; otherwise the heir |
| The treasury | The **custom of the estate** | Kept whole for the heir, or shared out |

- **The will** can leave a quarter, a half or all of your purse to one named person, and each heirloom to anyone. If
  half or more goes past the heir, the heir resents whoever got it, and there is an event.
- **The estate kept whole:** the heir takes the whole treasury. The other grown children already resent being passed
  over; one the will remembered minds it less.
- **The estate in portions:** each other grown child of the head takes a tenth of the treasury into their own purse, and
  thinks better of the new head. The house is poorer for it.
- **Debts are inherited.** What a dead head owed is paid from the treasury.

When anyone else of the house dies, what they had comes to the head.

## Events

Five, in `content/events/wealth.json`: a debt in the family; out of their own pocket; a mean house; the will is read;
sold out of the family.

## For content

- Flags each year: `kin_in_debt`, `allowance_resented`. Deeds: `kin_gave_to_the_house`, `will_read`, `will_contested`,
  `heirloom_sold`, `heirloom_given`, `debt_scandal`.
- Character flags: `in_debt`, `gave_to_the_house`, `remembered_in_the_will`.
- `adjustResource` with `credits` still moves the house's treasury, not a purse.

## How it is built

- `Character.Purse`, `LastSpend`, `Will`; `House.Allowance`, `Inheritance`; `World.Heirlooms`. `WealthSystem` is static and
  uses no dice.
- `WealthSystem.Inherit` runs when a head dies, after the house has passed.

## Checked

Eight tests; one caught a fault in the first draft (a debt scandal could not happen in a saga's first five years). The
soak passes on all eleven starts. In the browser on *The Old Lion*: money moved to the head's purse, a generous
allowance set, half the purse willed to a younger relative and the estate set to portions; the old head died within
four years, the house passed to the heir, and the relative named in the will held 1,500 credits afterwards (the legacy,
any portion and their allowance together; the run did not separate them).

## A sum to a relative, and whose money a dowry is

- **Give.** From your own purse to a grown relative's, once a year each. It is theirs. They think the better of you
  for it (2, and one more for every 200 credits, to 10).
- **Lend.** From your own purse; one loan to a person at a time. They pay it back by thirds as they have the money
  (the honourable and the loyal always, others about three years in five). **Left six years unpaid it sits between
  you**: each thinks one the less of the other every year, and there is an event. You can **forgive** it at any time
  (+8). What the dead owed is written off, and one who comes to have the house owes its head nothing.
- **Dowries.** A custom of the house, with the allowance and the estate: from the treasury, as is usual, or **from my
  own purse first**. Then you pay what your purse holds and the treasury the rest, and a bride whose portion came
  mostly from your own hand thinks 6 the better of you. A purse counts toward whether the house can afford the terms.

## The entail, what an heirloom does, and loans the other way

Closed straight off the register on 2026-11-15 (docs/GAPS.md W3, W5, W6).

**The entail.** The head of the house a thing has always belonged to can entail it. It then goes with the house, to
whoever has the house, whatever a will says; and it cannot be sold, given or left away. The old families approve
(+2). Breaking an entail is done in a court: the house loses 3 standing, the old families think the worse of it, each
of the blood thinks 6 worse of the head, and the family is told why (an event). An old name's own heirloom is
entailed from the start. If an entailed thing is ever found in the wrong hands it goes back to the head.

**What each kind does.**

| Kind | For whoever holds it |
|---|---|
| Signet | On the hand of the head of its own house, the house's standing mends a point a year while it is under 50. Off that hand, nothing. |
| Sword | Carried by someone in the fleet, 2 learning a year toward discipline. On a wall, nothing. |
| Library | Everyone of its holder's house who has set themselves a study learns it 1 faster a year. |
| Estate | 200 credits a year to its holder (as before). |

The panel says what each does where it is.

**Loans the other way, and between relatives.**

- The head can **borrow** of a relative, out of that person's purse. They must keep 200 back, and they lend only if they
  are loyal or think 20 or better of the head. One who counts such things (greedy, or set on a fortune) wants a fifth
  on top. The head pays back as far as their purse goes. Left six years, the lender thinks 2 worse of the head each
  year and an event asks what is to be done. If the head dies owing it, it is paid out of their purse, then out of the
  treasury, before anything is shared.
- The head can **lend at interest**: the same loan with a fifth on top. It is taken as business (−1, where a plain
  loan is +3).
- **One of the house in debt** is helped by another who has 1,000 or more to spare and thinks 30 or better of them: half
  the lender's purse at most. The debtor thinks 6 better of them, pays it back by thirds, and the head is told.
- **A bride** puts half her own purse toward her portion, up to half of what is due, before the head's purse or the
  treasury is touched. Her purse is read on the wedding day, so the offer says her share "as her purse stands now"; a bride
  whose purse is empty or in debt by then puts nothing in, and the treasury's line in the book says so ("all from the
  treasury: her own purse is in debt"; the political player, round 3, bug 32, 2026-12-11).

Found while building it, and mapped: an heirloom is one of four kinds and no house ever comes by a new one (W8).

### Purses that hold something (W7, the same day)

Seen in play: the Borrow button was nearly always dark. Raising what a careful person keeps (2,000 credits to 3,000),
offering five hundred as well as a thousand, and letting a relative with six hundred to spare help another, did not change that: driven
again in the browser for twelve years, nobody had seven hundred credits. The cause was income. A person's service paid them
half their rank a year in hundreds of credits, and an allowance a hundred more; the proud spent it and the rest saved a hundred credits or two a year.

**A person's service now pays them their rank and one more a year, in hundreds of credits.** Driven again on the Old Lion start: in year
twelve a relative lent the head five hundred, and is owed it. Purses are still small (two to four hundred credits beside that loan),
which is as it should be for people living on an allowance; they are no longer empty.

### New things (W8, 2026-11-15)

A house had what it was born with and nothing more. Now a thing can be come by in three ways, and each is a kind of
its own.

| Kind | How it is come by | What it does |
|---|---|---|
| **Statue** | Made to order, out of a person's own purse: 2,400 credits. One to a house. It stands in the forum of the house's seat, in the house's name. | The commons think a point better of its holder's house each year, while they think less than 40 of it. |
| **Library** | Made to order the same way: 3,600 credits. One to a house. | What a library always did: everyone of the house who has set a study learns it a little faster. |
| **Standard** | Taken in a battle. About one victory in four over another house brings one home, and it belongs to whoever commanded, not to the house. A house keeps two at most. Raiders fly nothing worth taking. | Flown from the flagship of whoever holds it, that fleet is a point more loyal each year, up to 90. In a hall it does nothing. |
| **Plate** | Sent by the other house at a wedding between two houses, about one wedding in twelve: to the bride if a dowry came with her, to the groom if none did. It is that person's own. | Its holder and the head of the house that sent it think a point better of each other each year, up to 40. |

- **The statue was a shrine** until 2026-12-05 (the owner: "the game has no religion"). It does what the shrine did and costs
  what it cost; a game saved with a shrine has a statue in its place, its holder's, of the same worth, called "the Vega
  statue" for "the Vega shrine" (src/Core/Systems/RetiredContent.cs). Its mark on a screen is a bust.
- A thing made to order is worth two thirds of what it cost, so having one made and selling it loses money.
- **Selling plate** is an answer to whoever sent it: the head of that house thinks 12 worse of the seller.
- **Other houses** have things made too: a house with 8,000 credits or more does so about once in eighty years, out of its
  treasury, since its head has no purse the game keeps.
- **Nothing is sent in your name.** When one of yours marries into another house, no plate goes unless you give
  something yourself. The panel now offers the heads of the three houses of best standing as people to give a thing to.
- Two events: one of yours brings a standard home (let them keep it, have it carried through the forum, or say
  little); plate arrives for a wedding (write, send something back, or take it as due).

Measured over sixty runs of sixty years: 209 things were made to order, 99 standards were taken and 401 gifts of
plate were sent; at the end 575 of 1,936 houses (30%) held something they were not born with. Two earlier settings
were tried and dropped: at the first, three houses in four ended with something new, which made none of it worth
noticing.

Found while building it, and mapped (W9): a standard lost is never fought for or asked back; a relative never has
anything made with their own money; and a gift between houses comes only at a wedding. All three were closed the
same day: see the next section.

### A standard asked back, a relative's commission, a gift to mend a quarrel (W9, 2026-11-15)

**A standard is remembered by the house that lost it.**

- The head of that house thinks a point worse of whoever flies it each year, down to −40.
- **Retaken.** If that house beats the house that flies it in a battle, the standard comes home at once, to whoever
  commanded. This is certain, not a chance: it is what the day was for.
- **Bought home.** At peace, a house can buy its standard back for three times its worth (3,600 credits). You do it
  from your own purse, from the heirlooms list, unless the other head thinks −20 or worse of you. Other houses do it
  among themselves in about one year in eight, when they can pay.
- **Asked for.** A house whose standard one of yours flies asks for it, in about one year in four and not more than
  once in five years. An event: send it home and ask nothing (they think 25 better of the holder), name a price (they
  pay it into the holder's purse), or keep it (they think 10 worse of you). You can also send one home unasked, with
  the button on the standard itself.
- A standard that has come home is that house's own again and nobody resents it.

**A relative has a thing made.** One of your house with a statue's price and 600 credits beside has one made in their
own name, in about one year in four: a library instead if they are learned and can pay for it. One of a kind to a
house still holds. An event for the head: it does the house credit, add the house's money to it, or it should have
been the house's to give.

**A gift to mend a quarrel.** A head who thinks −45 to −15 of another, is not at war with them and has 6,000 credits
sends plate, in about one year in thirty: to whichever such head they think worst of. Each thinks 8 better of the
other, and the plate does what plate does. Sent to you, an event: take it as it is meant, answer in kind, or send it
back (they think 14 worse of you, and it is gone).

Measured over sixty runs of sixty years: 86 standards were taken; 23 were retaken in battle and 26 bought home; 35
were still flown at the end by the house that took them. Relatives of the player's house had 71 things made. 269
gifts were sent to mend a quarrel, between four and five a run. Houses holding something they were not born with:
36% at the end (30% before this). The first setting for gifts, one year in twelve, put that at 41% and was cut.

Found while building it, and mapped (W11): a gift is always plate and is never sent to ask a favour; nothing but a
standard is ever taken in a war. Both were closed the same day: see the next section.

### Plunder, and a gift that asks (W11, 2026-11-15)

**Things are carried off when a world is stormed.**

- Whoever governed the world for the beaten house can lose a signet, a sword, a library or a standard: the most
  valuable of them, in about one storming in two. If that was the house's last world, its head's things are at risk
  too. Land and a statue stay where they are; plate and an orrery are not touched.
- The commander who took the world has it. An entail does not bring it back. The house that lost it loses a point of
  standing.
- **Everything said of a taken standard is now true of any taken thing**: the house it was taken from resents whoever
  holds it, has it back at once by winning a battle against them or storming a world of theirs, buys it home at
  peace for three times its worth, and asks the player for it. A thing that is not a standard goes back to the head
  of its house, under its own name. A signet in the wrong hands does nothing: it is a trophy.
- **A house that is broken** and folded into another gives up its signet to that house's head.
- An event when something of yours is carried off.

**A gift can ask a favour, and it is not plate.**

- **An orrery** is a new kind of thing. Its holder learns whatever they have set themselves to study a point faster
  each year.
- **Sent to ask.** A head with a motion before the Senate and 6,000 credits sends one, in about one such year in ten,
  to the head of the weightiest house that is neither friend nor enemy (−10 to 19). Kept, it is **a favour owed**. Sent to
  your house, it is owed only when you keep it to remember what it is for: left unanswered, or kept with a word that it
  buys nothing, it binds you to nothing (the playtest of 2026-12, newcomer W28: an orrery nobody asked about made the
  house a debtor on a motion of war). Your own house is passed over for six years after
  one comes to it (`AskedYouYears`; round 4, the newcomer: orreries from two houses in two years).
- **A favour owed is a vote leaned.** A house that owes the proposer a favour leans two further for the motion, and
  the favour is spent when it is voted. (Since 2026-11-27 this is so between two other houses; a favour owed to your
  house is a vote, see "A favour owed is a vote" below.)
- **You can ask one.** Any thing you give to the head of another house puts that house in your debt for one favour,
  spent on the next motion you bring. The panel lists who owes you and whom you owe.
- **You are judged by your vote.** If you keep an orrery and vote for the motion, the sender thinks 5 better of you;
  vote any other way and they think 15 worse. The event offers three answers: keep it and remember, keep it and say
  it buys nothing (they think 5 worse, and nothing is owed), or send it back.

Measured over sixty runs of sixty years: 47 things were carried off when a world fell, and 68 taken things
(standards among them) were still held at the end by the house that took them. 40 gifts asked a favour, and all 40
favours were spent on a vote. Houses holding something they were not born with: 36%, as before.

Not seen in play: no broken house surrendered a signet in the probe or the soak, so that rests on a test. In the
browser the shrine (now the statue) was given to another head and the panel read "Owe you a favour: House Aurelian".

Found while building it, and mapped (W13): a favour is one thing, a lean on one vote; and other houses never refuse
or return a gift. Both were closed the next day: see the next section.

### A favour called in or forgotten, and a gift refused (W13, 2026-11-16)

**A favour owed to you can be asked for something other than a vote.** From the purses panel, beside the house
that owes it:

- **Money:** 1,500 credits, paid into your treasury, if they have it.
- **A match:** the family's consent to a suit between your house and theirs rises by 20.
- Left alone, it is spent on the next motion you bring, as before. (Since 2026-11-27: on the first it would not have
  voted for of its own accord, see "A favour owed is a vote" below.)

**A favour is forgotten after eight years** if nobody calls it in: what is owed to you, and what you owe.

**A gift can be refused.**

- A head sent plate to mend a quarrel sends it back if they think −35 or worse of the sender. Nothing changes hands,
  and the sender thinks 6 worse of them.
- A head sent an orrery to ask a favour refuses it at −15 or worse: they will not be put under an obligation to that
  house.
- **The head of another house will take nothing from you** if they think −40 or worse of you, or are at war with
  you. The buttons say so. A thing that was taken from their house is always taken back.

Measured over sixty runs of sixty years: 44 gifts were refused and 256 taken, about one in seven; 27 favours were
owed and all 27 were spent on a vote. Houses holding something they were not born with: 34%.

Not seen in play: no favour was called in for money or a match, in the probe (which gives no orders) or the soak,
and only one lapsed, since a favour asked by a house with a motion open is spent within the year. Both rest on
tests. In the browser, after a gift to House Aurelian, the panel offered both ways to call the favour in and
refused the money one because that house had none.

Found while building it, and mapped (W14): only the player calls a favour in for anything but a vote; a favour is
never passed on or bargained with.

### A purse that holds more than credits (W1, 2026-11-15)

A purse held credits and nothing else. Now a person can hold **shares in their own name**.

- **Bought out of the purse** on the Exchange, at the same price a house pays, and sold back into it. One person may
  hold a tenth of a company and no more.
- **What they pay goes into the purse**, each year, not into the treasury. The house's ledger never shows them.
- **They are not the house's.** They give the house no say in the company; when a company is wound up a person is
  paid as a house is; and what takes the house's holdings does not take them.
- **They go by the will**, as the purse does: the share the will leaves to someone, of each holding, and the rest to
  the heir. When one of the house other than its head dies, theirs go to the head, in the head's own name. Shares in
  the name of someone with nobody to come after them go back to the float.
- **Relatives do it for themselves.** One who is greedy, wants a fortune, or knows economics (3 or better), and has 1,200
  credits or more, buys up to five shares a year of the company that pays best for its price, keeping 600 back. One in
  debt sells what covers it. The purses list says what each did and what they hold. An event tells the head the first
  a relative buys: it is their money, or tell them what the house knows, or the house comes first.
- **A founder's stake.** Whoever of the house founded a venture draws its level in hundreds of credits a year out of the
  treasury, into their purse. This was true only of those who wanted a fortune; it is now true of every founder.

Measured over sixty runs of sixty years: relatives bought 3,042 shares in their own names (about fifty a run) and
sold 73; the shares paid 716,200 credits into purses (about two hundred a year to a house's people); 1,741 shares passed on
at a death; at the end 124 people held some, worth 525,300 credits together. Founders drew 44,100 credits in stakes.

Found while building it, and mapped (W10): a venture is still the house's, and the head can sell it over its
founder's head; no world is a person's; shares in a person's name carry no vote, even alongside their house's; and
only the people of your house hold any, since nobody else has a purse (X1).

### A venture of one's own, and a voice for one's shares (W10, 2026-11-15)

**A venture can be a person's own**, not the house's.

- **Settled.** The head can settle any venture the house owns outright on a grown member of the house, or on
  themselves. It cannot be taken back. The person thinks 12 better of the head.
- **Founded with their own money.** A relative who founds a venture out of their own purse owns it from the day it
  stands. One founded with a stake the head granted is the house's, with a founder's stake as before.
- **What it earns is theirs.** Each year its earnings are paid over from the treasury to their purse, as far as the
  treasury goes. This replaces the founder's stake for that venture.
- **It is not sold over their head.** Selling it, listing it as a company, or letting the steward sell it needs the
  holder to think 20 or better of the head. If it is sold, the price is theirs.
- **It goes as they leave it.** The head's own goes to whoever the will gives half or more of the purse, otherwise
  to the heir. When anyone else dies, or leaves the house, theirs is the house's again. Wound up, what is left is
  theirs.
- **It is not the house's worth.** While it is someone's own, the house's worth, its rank among the richest and the
  Ledger's worth leave it out (`Wealth.PartsRest`); it is counted again once it is the house's.

**A founder has a part of the price.** When the head sells a venture one of the house founded and does not own, a
fifth of the price goes to the founder's purse, and they think 10 worse of the head for it: 4 if it was already
losing money.

**Shares in a person's name vote with their house.** A house votes its own shares in a company and those its people
hold in their own names, so long as the house holds at least one share itself. The head's own always count. Anyone
else's count while they think no ill of the head (0 or better). One who does think ill keeps the shares and the
dividend and withholds the vote; the purses list says so.

Measured over sixty runs of sixty years, with no player giving orders: 29 ventures were a relative's own at the end,
all founded with their own money, and 92,800 credits were paid over to their holders. No founder's stake was paid: in
those runs every venture a relative founded was their own.

Not seen in play: the soak's player never settled a venture and never sold one a relative had founded, so both rest
on tests. Settling was done by hand in the browser (`tools/browser/settle.js`): the card then reads "Livia Crane's
own" and the purses list "Has 1 venture of their own".

Found while building it, and mapped (W12): no world is a person's, which is the owner's to decide; and a person who
owns a venture never sells it or enlarges it themselves.

## Dealings between houses

What the owner asked (docs/PLAYTHROUGH.md, "Hard"): "Dealings between houses: gifts, favours asked and called in, a
pledged vote, a threat, a loan at interest, with regard and debts that last. Today a house's page offers a client, a
patron, a marriage, an accident and a war (P16, P106, F13, N44, P81)."

A house's page (Houses, then a house) now has a block, **Dealings**, under its ties. Everything in it is done by the
head, in the house's name, with a house of the Reach. What comes of it is kept where such things were already kept:
regard is what that house's head thinks of you, a favour is the same favour a gift of an heirloom leaves, and a house
that is afraid is the same "cowed" the breakaway used. Nothing new was invented beside them except a record of loans,
pledges and what has passed.

**Regard is a person's, so the house hears by half.** Each time something here moves what a head thinks of you, every
other grown member of that house moves by half as much. The head of another house is whoever of it ranks highest in
their service, and that changes with a promotion as well as a death; without this, what was earned with one head
would be gone when a cousin outranked them.

### What you can do

- **Send a gift of credits**: 200, 500, 1,500 or 4,000, from the treasury, once a year to each house. Their head
  thinks better of you by a point, and one more for every five parts in the hundred the gift is of what their house
  takes in a year. So 500 credits to a house that takes in 500 a year is worth the most a gift can be, and the same
  500 to a house that takes in 3,000 is worth four points. A gift of a tenth of their year's income or more, and not
  less than 1,500 credits, leaves them owing you a favour. A head who thinks -40 or worse of you, or is at war with
  you, takes nothing: the button is grey and says so, and nothing leaves the treasury.
- **Ask a favour**, of any house whose head thinks +20 or better of you (+10 for your patron or the leader of your
  bench, as before): for **coin** (a sixth of its treasury, 1,500 credits at the most, if it keeps 1,000 by), or for
  **its vote** on a motion now before the Senate that you moved or have declared on. It declares as you vote. You
  then owe it a favour, and may not ask it again for two years.
- **Call in a favour** it owes you: for 1,500 credits or for consent to a match (these were in the purses panel and
  are now here as well), or for **its vote** on a motion you moved or have declared on.
- **Pledge your vote** on a motion now before the Senate to a house that wants it carried or thrown out: the house
  that moved it, or one that leans four or more either way (a house the motion names, the holder of an office it
  would give away). It takes your word only while the vote is worth having: its side must not stand more than three
  times your seats ahead without you. Your vote is declared its way. If that is still how you vote when the motion
  is counted, it owes you a favour and its head thinks 3 better of you. If you changed it, its head thinks 15 worse
  of you, the broken word is written down, and that house takes no pledge of yours for eight years.
- **Threaten** any house you are not at war with, when you have three hulls to its one. Its head thinks 20 worse of
  you. For ten years, while you keep twice its hulls, the house is afraid of you (see below). If it is another
  house's client, the patron's head thinks 15 worse of you and you are told.
- **Lend at interest**: 500, 1,000, 2,000 or 4,000 credits at 10, 20 or 30 in the hundred. A house takes it if it is
  short of coin, its head does not think -40 or worse of you, the rate is one it bears, it owes no other house, and
  what it would owe is no more than two years of what it takes in. The whole sum, interest and all, is owed from the
  day, in five yearly instalments.

### A favour owed is a vote (2026-11-27)

The owner: "Make sure the vote promises actually work." A favour was promised as a vote ("a favour buys a vote"; "it is spent
on the next motion you bring"), and on your motion it was only two points of lean, which a house that leaned three against
outweighed, with the favour spent all the same and nothing said. Now (`WealthSystem.VotesFor`, read by the Senate's whip
count, forecast, tally and count alike; docs/events/votes.md, "Promises"):

- **A house that owes your house a favour votes for your motions**, whatever it leans, for as long as it owes it. The
  favour is spent at the count of the first motion it would not have voted for of its own accord; on one it was for
  anyway it is still owed, and you are told. You are told when it is paid ("kept its word"), and the house page counts
  the favours a house paid with its vote.
- **Not on a motion that strikes at it** (a censure, an embargo, a break-up, a recall or a reconquest of that house): it
  waits for your next motion, and you are told.
- **A favour lapses** after eight years, as before, and also at once if the two houses are at war, or either is gone,
  with a notice that says why, for what is owed to you and what you owe.
- **Blood is as war for a favour** (2026-11-28, the other group; `WealthSystem.Apart`). A house with blood between it and
  yours "owes you nothing in the Senate" (*A Death Counted Against Us*): from the day of the killing its favour is no vote
  for your motion, no lean between other houses, and cannot be called in on the house window ("there is blood between your
  houses: they owe you nothing in the Senate"), and at the year's end it lapses, both ways, with a notice. No new bargain is
  struck with a house you have blood with (`VoteMarks.Standing`).
- **A bench does not follow its leader's owed vote**, as it does not follow a bought one: the forecast and the count agree.
- **A favour you owe** is not called in on a motion that strikes at your house, nor between houses at war; on a motion
  moved at your asking (asking your patron to move it) it waits for that house's own next motion; and you are reminded
  when you come to owe a house whose motion is already before the Senate, and told when one is struck before its count.
- **A word given on a vote in a report** (*A Vote for a Vote*) is a pledge, judged as one at the count (+3 kept, -15
  broken, eight years remembered); struck before the count, it is void.
- **A gift said to buy nothing, or sent back**, is read before the Senate counts the giver's motion, so the vote is not
  judged; and an orrery is not sent to a house the giver's motion strikes at.
- **The reports that give or ask a favour** (*A Favour Repaid*, *The Whip*, *A Friend at Another Table*, *The Debt
  Called*) make a real favour owed, one way or the other, and are closed while a favour stands between the two houses.
  So do *The Growing Bloc* (the bench group, 2026-11-28: a senator of a house with no favour standing with yours, who thinks
  best of you, comes over, and their house owes yours a vote) and *A Client Asks* (the client whose suit you pay for: the first
  of your clients by name with no favour standing); the engine chooses the house, by regard and then by name, with no draw of
  the shared RNG.
- **A vote bought is a pledge paid for** (2026-11-28; `VotePledge.Paid`, `VoteMarks.Sell`). A vote sold in a report (*A Vote
  for a Vote*'s price, the whip's purse, *A Bought Vote Called In*) is declared for the buyer's motion, you are told what
  breaking it costs, and the count judges it with the pledge's numbers (+3 given, -15 not, eight years remembered); kept,
  it leaves no favour owed, since the coin was the price. A buyer cheated does not call in another vote. Struck before
  the count, or gone with a house that is no more, it is void, with a notice.
- **A favour called in is a declared vote** (2026-11-28, the pledge group; docs/events/votes.md, "Promises"). On the house
  window (`DealingsSystem.CallVote`), or on the night before a motion against your house (*A Motion Against the House*,
  `DealingsSystem.CallInAgainst`), the house that owes it declares as you vote and owes nothing more, and the count takes
  the vote as declared whatever the house leans. The night calls in every house that owes yours a favour and can be asked:
  not the house that moved the motion, not one at war with yours, not one declared against it already; the report offers
  the choice only while there is one. A whip or a bribe on a house declared your way is refused, since a lobby strikes a
  declared vote. Each counts on the house page among the favours paid with a vote.
- **A debt called in** (*The Favor Called*) is paid with the vote of the debtor's house where a motion before the Senate
  needs it (`DealingsSystem.DebtPaid`): against one that strikes at your house, else for your own, else as you declared;
  never their own motion or one that strikes at them, nor at war or across blood. With none, it is kept as a vote their
  house owes yours (a favour, for your next motion), and you are told (the closing round, 2026-11-28).
- **Your word on the house window** tells you at once what it binds you to, and again if you change that vote on the
  Senate window. A broken word on a vote younger than eight years is never dropped from the record of dealings (the 300
  newest are kept) to make room, since the eight years are read from it.
- **A vote is given once** (the closing round, 2026-11-28; docs/events/votes.md, "Promises"). While your vote on a motion
  is pledged, sold, or held by gold from beyond the Reach (`VoteMarks.Given`), no report asks it of you again, the house
  window takes no word that would break it (nor one against a motion whose mover calls in a favour you owe at that count),
  and the gold is neither sent for it nor taken against it. **No bargain across a war or blood**: a vote an enemy promised
  would be void as it was given. **A vote for a vote is both ways**: break your word and the vote their house owed you for
  it goes; keep it and nothing more is owed. **A favour owed is a vote, and a consul keeps it**: the consul of a house that
  owes yours a favour does not veto your motion, and a whip or a bribe on such a house is refused, since it votes for it
  already. **Seats never counted owe nothing**: the favour owed for a patron's backing goes if your house is not standing
  at the count, or when a throne stands.
- **Round 2** (2026-11-28; docs/events/votes.md, "Promises", round 2). *A gift sent back is that giver's*: the report marks the
  giver, and only that house's gift of that kind goes back (the newest), with only the favour its orrery asked; a plate asks
  none; a vote said not to be for sale declines only that giver's favour (`WealthSystem.Answered`). *An orrery asks nothing of a
  vote already given* (pledged, sold, held by gold). *The vote owed for a word waits for the word*: while your word on their
  motion, given in a vote for a vote, is still to be counted, the vote their house owes for it votes for your own motions but is
  not called in on another house's motion, nor named for money or a match, nor called against a motion that strikes at you
  (`DealingsSystem.BargainPending`); if a war or blood comes first, the vote and the word are both void, with a notice. *Gold is
  not taken against a favour you owe its war's mover* that is called in at that count, and a word against a war is not refused
  for gold that only asked you to stay away (only a vote for the war breaks the gold). *A favour repaid with their voice*, and
  *a vote asked of the envoy's friend*, need peace with that house.

### A favour you owe

A house you owe a favour calls it in, and you are told when it does:

- **On its next motion.** When it moves one you are told that this is where the favour is called in. Vote for the
  motion and the account is even (its head thinks 5 better of you); vote otherwise and its head thinks 15 worse.
  Either way you are told at the count, and it is written down.
- **For coin**, if it holds under 500 credits, has no motion before the Senate, and the favour is at least a year
  old. It asks 1,500 credits. On its page you may pay (the same +5) or refuse (the same -15). Left unanswered until
  the year ends, it is taken as refused.

### What a house that is afraid does

A house threatened inside the last ten years by one that still has twice its hulls:

- does not vote against a motion that house moves, and does not vote for a censure, embargo, break-up, recall or
  reconquest aimed at it. It stays away instead. The roll call gives the reason: "it is afraid of" that house.
- goes with that house if its region leaves the Reach, and does not leave its state afterwards (as before). The
  player's house is never taken out of the Reach this way.

The player's house votes as it pleases, afraid or not. If it votes against a motion moved by a house that had
threatened it, that head thinks 10 worse of it, for the ten years of the threat, whatever the fleets are by then
(2026-11-28: the threat said "it will be remembered" and the house page "its head thinks -10 of you", and the -10 had
needed the threatener still to have twice your hulls; the house page now says until which year).

A threatened house's fear is the last thing reckoned in its lean (`SenateSystem.LeanNow`), so nothing after it, such as gold
from beyond the Reach taken to vote against a war you moved, has it vote against what you move: it stays away.

### A loan, year by year

- The instalment is paid out of the borrower's treasury into the lender's when the year's books are done. It is a
  line in both ledgers ("instalment from House Wren"), and the line is there only if the borrower has the money as
  things stand.
- While it owes you, the house leans your way in the chamber ("in its debt", worth 2): for what you move, against what
  is moved at your house, and on every other division the way you vote, once you have voted (`SenateSystem.YourWay`,
  2026-11-28; it had leaned nothing on a motion you neither moved nor were named in).
- What is still owed counts in the lender's wealth and against the borrower's.
- **If it cannot pay**, you are told, with what is still owed. On its page you may then (and not before):
  - **forgive the rest**: its head thinks 10 better of you and the house owes you a favour; or
  - **press for it**: its head thinks 8 worse of you, and from then on it pays whatever it has each year. Three years
    running short of the instalment and it is a **default**: the rest is written off, the chronicle says so, the
    house's standing falls by 4, and for five years every lender charges it more (it is "known for bad business").
  - Do neither, and it pays again when it can.
- Nothing is paid between houses at war. A loan is done with when it is paid (its head thinks 2 better of you).

### What lasts, on the page

One list under the buttons: a favour owed either way and the year it lapses; a favour called in and waiting; what
you lent, when, at what rate, what is left and how many years short; what either house owes the other's bank; whether
it is afraid of you, since when and until when, or has threatened you; a vote of yours pledged to it; the gifts you
sent in the last ten years; plate or an orrery it sent you; your word to it kept and broken; favours it called in,
honoured and refused; a loan forgiven, defaulted on or paid back. Records are kept twenty years.

### The numbers

| Thing | Number |
|---|---|
| Sizes of a gift | 200, 500, 1,500, 4,000 credits |
| Regard for a gift | 1, and 1 more for every 5 parts in the hundred of their year's income; 20 at the most |
| A gift leaves a favour | at a tenth of their year's income, and not under 1,500 credits |
| A gift is refused | regard -40 or worse, or at war (the rule a gift of an heirloom already had) |
| Gifts to one house | one a year |
| A favour is heard | regard +20; +10 from a patron or bench leader |
| Coin for a favour | a sixth of their treasury, 1,500 at most, 200 at least, and they keep 1,000 by |
| Asking again | not for 2 years (the rule asking a patron already had) |
| A house wants your pledge | it moved the motion, or leans 4 or more |
| It needs your pledge | while its side is no more than 3 times your seats ahead without you |
| Pledge kept, broken | regard +3 and a favour; regard -15 |
| No pledge taken after a broken one | 8 years |
| Favour honoured, refused | regard +5, -15 (as before); 1,500 credits when called for coin |
| A creditor asks coin instead of a vote | when it holds under 500 credits |
| A threat needs | 3 hulls to their 1 |
| A threat costs | regard -20; the patron's regard -15 |
| Fear lasts | 10 years, while you keep 2 hulls to their 1 |
| Voting against a house that threatened you | regard -10 |
| Sizes of a loan | 500, 1,000, 2,000, 4,000 credits |
| Rates | 10, 20, 30 in the hundred |
| A house borrows | when it holds under 1,000 credits |
| The rate it bears | 10 under 1,000 credits in hand; 20 under 500; 30 in the red |
| The most it will owe | two years of what it takes in |
| Instalments | 5, yearly |
| Regard for the terms | +4 at 10 in the hundred, +1 at 20, -1 at 30 |
| Forgiving the rest | regard +10 and a favour |
| Pressing | regard -8 |
| Default | 3 years running short once pressed; standing -4; charged more by every lender for 5 years; the lender thinks 10 worse of it |
| A loan paid off | regard +2 |
| What has passed is kept | 20 years; gifts are listed for 10 |
| What the rest of a house thinks | moves by half of what its head's does |

### The other houses

- **They lend to each other.** A house holding under 300 credits that owes no other house is lent 500 credits or
  more at 10 in the hundred by the richest house holding 3,000 or more that is its patron, or whose head thinks +10
  or better of its own, or that sits on its bench and thinks no ill of it, if two years of what the borrower takes
  in would repay it. It is paid through the ledger like any other. If it goes unpaid, a patron or a head who thinks +30 or better forgives it and is owed a favour; anyone else
  presses, and three years later it is a default. One that was let off or that defaulted is not lent to again for
  five years.
- **They threaten.** A head who is ruthless, cruel, arrogant or vengeful, with three hulls to one over a house it
  thinks -20 or worse of, says so one year in four. If it is your house you are told.
- **They call in what you owe them**, by a vote or for coin, as above.
- **They ask favours with gifts** as they already did (plate to mend a quarrel, an orrery with a motion open).

Measured over twelve games of thirty years with nobody giving orders (the old lion and the new man, six seeds each):
210 loans between other houses, of which 165 were paid off, 6 forgiven, 7 defaulted on and 32 still running at the
end; and 60 threats, some of them made to the player's house.

Seen in the browser, in one game as the old lion driven by a script: the block on House Wren, House Ashgrove and
House Marrow; a gift of 500 credits taken (the alert said so); a threat made, and the line that Ashgrove is afraid
until year 11; coin asked of a friendly head and given; a vote pledged on a commission before the Senate, and the
line that says so. No error on the page.

Not seen in play: a loan made and paid, a missed payment, a default, a favour called in for coin, a pledge counted.
The measured games give no orders and the script did not reach them, so those rest on the tests.

### What I chose

Every number in the table above is mine except those marked "as before" or "already had". The choices behind them:

- **A gift leaves a favour only at 1,500 credits or more.** The owner said a tenth of their income. Houses take in
  100 to 3,000 credits a year, so a tenth is at most 300; and a favour can be called in for 1,500. Without the floor
  a favour would be bought for 200 credits and sold back for 1,500.
- **Gift sizes and loan sizes** are set against what houses hold (400 to 4,500 credits at the start).
- **One gift a year to a house**, so that regard is not bought in an afternoon.
- **The rest of the house hears by half.** Found in the browser: over five years the head of House Wren was Rhea,
  then Aldous, then Rhea again, as their ranks moved, and the regard a loan had earned went with whoever held it.
- **A vote asked for is a declared vote**, not a lean: the house's vote is cast as yours is, and its bench follows
  it as it follows any vote of its leader's.
- **A pledge pays at the count, not at the pledge**, so that a word given and broken earns nothing.
- **A pledge is taken only on a close vote and by a house with a stake.** A favour can be called in for 1,500
  credits; if every house on the winning side of every motion took a pledge, favours would be had for nothing.
- **A loan is forgiven only after a missed payment**, as the owner wrote it. Forgiving on the day it was lent would
  be a second way to send a gift, past the limit of one a year, and with a favour for 500 credits.
- **Any patron is displeased by a threat to its client**, whether or not it is the stronger: a patron weaker than
  you can still think the worse of you.
- **A house that is afraid stays away; it does not vote your way.** Fear buys silence, a favour buys a vote.
- **The player's house is never made to vote**, by a threat or by anything else. It pays in regard instead.
- **A loan has one lender**: a house that owes one house is not lent to by another.
- **The lender chooses the rate and the borrower's need decides whether it is borne**, so a rate of 30 is for a
  house in the red and is resented.
- **Unpressed, a loan that is not being paid simply waits.** Default is the lender's choice to force.
- **The instalment is in the ledger only when it will be paid**, so the forecast and the year agree.

### How it is built

- `src/Core/Systems/DealingsSystem.cs`: the rules, and the year (`Tick`, after the wealth of the house).
- `src/Core/Commands/DealingsCommands.cs`: `DealingsCommand`, one class for the eleven acts.
- `src/Core/State/Dealings.cs`: `HouseLoan`, `VotePledge`, `DealingRecord`; three lists on `World`.
- Reused: `WealthSystem.FavourKey` and `OweFor` (favours), `WealthSystem.WontTake` (the refusal rule, split out of
  `TakesRefusal`), `PolitySystem.CowedKey` and `Cowed` (fear), `AskAbove.AskedKey` (asking again), `Lending.Owed`.
- Hooks: `SenateSystem` (the lean of a house that is afraid; pledges at the count; the notice when a creditor
  moves), `WealthSystem.FavoursCalled` (told and written down), `Economy` (the instalment lines and the year's
  payment), `OrderSystem.Sway` ("in its debt"), `Wealth.Of` (what is owed).
- `src/Web/Components/HousesScreen.razor`: the block. `tests/DealingsTests.cs`: 23 tests.

### What is not built

- **Other houses do not send gifts of credits, pledge votes to each other, or ask each other for favours** beyond the
  gifts they already sent. They do not pledge a vote to the player or ask the player for one.
- **Other houses do not lend to the player's house.** It borrows of the counting-houses and of their banks, as
  before (House, the ledger). The page shows what is owed to a bank either way.
- **No suing over a bad loan.** The docket of suits is another piece of work.
- **A threat asks for nothing in particular.** There is no "do this or else"; it only makes a house afraid.
- **A favour cannot be passed on or traded**, and a loan cannot be sold.
- **No scene.** Everything is a button and a notice; no event was written for a favour called in or a default.
- A nation beyond the Reach, and the raiders, are not dealt with this way.
- The numbers are first guesses.

## Trade between houses

What the owner asked: "Yes you should be able to have trade deals and buy stuff directly from other houses."

A house's page (Houses, then a house) now has a part, **Trade**, under its dealings. The head buys a lot of a good
out of that house's store, sells it a lot out of his own, or strikes a standing deal for so many units a year. The
other houses do the same among themselves. It is also the way to a corner that the merchants cannot supply
(docs/ECONOMY_MARKET.md, section 17): the houses keep far more in their own stores than the merchants ever hold, and
those stores can now be bought.

### What you can do

- **Buy a lot out of its store.** Pick a lot (1, 5, 10 or 25) and a good. The goods and the credits change hands at
  once. The house sells only what it holds above what it keeps by (below). The button shows what the lot costs, and
  its title says what makes the price; a grey button's title says why not, with the figures.
- **Sell it a lot out of yours.** The house buys if it has a use for the good, which means it holds less than it
  keeps by, and if paying would leave it 1,000 credits.
- **Strike a standing deal**, for 5 or 10 years: the lot is sent every year at a price a unit fixed the day the deal
  is struck, whatever the market does afterwards. Either house can be the one that sends. The first delivery is at
  the next year's turn.
- **End a deal early.** It costs what a broken word costs (below).

**The goods** are the ones the exchanges will take from a house: materials, exotics, helium-3, rare earths and
isotopes. Manpower is not sold between houses: the exchanges hire crews out and no house sells its levies. Isotopes
are sold between houses even while the law of the Arms Market keeps them off the exchanges, at half as much again:
it is a private sale, and there is nowhere else to get them.

**What a house keeps by.** A floor of each good (8 materials, 4 helium-3, 2 of anything else), two years of what its
ledger burns of it, and this year's deliveries under its standing deals. It sells what it holds above that and buys
up to it. The line for each good says what it holds, and what it would spare or take.

**The price** is the market's price of the good. There is no spread and no tariff: no caravaneer stands between two
houses, and that is the point of going to the house. Then:

- what its head thinks of you moves it: a point in the hundred dearer for every point he dislikes you, forty at the
  most; a point cheaper for every ten he likes you, five at the most;
- a house buying pays 10 in the hundred under the market, moved by regard the same way, so a friend's best price to
  buy at and his best price to sell at are the same and nothing is made by passing goods round;
- a lot that is a large part of what the house would spare costs more a unit: each unit is dearer than the last, and
  the whole of what it would spare costs three-tenths more a unit than the first of it. Lots already bought of it
  that year count, so splitting a purchase does not help;
- the sum is in whole hundreds of credits, rounded against whoever asked, as on the exchanges.

**A house will not trade** with one it is at war with, or has blood with, or whose head it thinks -40 or worse of
(the rule a gift already had), and not while the Senate's embargo is on either of the two. The embargo reads "closes
the exchanges" in the market's rules; I took it to bind the houses as well, since a private sale would otherwise be
the plain way round it.

**A fair bargain is remembered.** The other head thinks 1 better of you, once a year however many lots pass. Every
purchase, sale and deal is entered in the record of dealings and shown in the list under Dealings.

### A standing deal, year by year

- When the year's books are done the seller sends what it promised and the buyer pays for it. It is a line in both
  ledgers ("materials bought of House Valmont") and in the forecast, with the goods one way and the credits the
  other. The line shows what will really pass as things stand.
- **The seller has not the goods**: it sends what it holds and is paid for that. The shortfall is noted, and you are
  told.
- **The buyer has not the credits**: nothing is sent.
- **Two such years running end the deal.** The head of the other house thinks 10 worse of the house at fault (what a
  loan defaulted on costs), and that house strikes no standing deal with it for eight years. A full year in between
  clears the count.
- **Ended early**, by either side: the other's head thinks 15 worse of the one that ended it (what a broken pledge
  costs), and the same eight years. Lots can still be bought and sold.
- **Run to its term**: each head thinks 3 better of the other (what a pledge kept earns).
- **War or blood** between the two ends a deal and is held against neither. **The Senate's embargo** on either holds
  it up for as long as it lasts: nothing passes, nothing is held against either, and the term runs on.
- A house promises no more a year than it brings up beyond what it burns and has already promised. It takes no more
  a year than it burns beyond what it brings up and is already sent, and will not promise more than half of what it
  takes in. One deal in a good stands between two houses at a time.
- Where one store will not cover two deals, the one struck first is served first.

### The numbers

| Thing | Number |
|---|---|
| Goods | materials, exotics, helium-3, rare earths, isotopes |
| A lot | 1, 5, 10 or 25 on the page (the command takes 1 to 999) |
| The floor a house keeps | 8 materials, 4 helium-3, 2 of anything else |
| Besides the floor | 2 years of what it burns, and this year's deliveries it has promised |
| No trade | at war; blood between; the embargo on either; regard -40 or worse |
| The price | the market's, with no spread and no tariff |
| Regard on the price | 1 in the hundred dearer a point of dislike, 40 at most; 1 cheaper for every 10 of liking, 5 at most |
| What a house pays | 10 in the hundred under the market, then regard the same way |
| Isotopes while kept off the exchanges | 50 in the hundred dearer, bought or sold |
| The lot's weight | the whole of what it would spare costs 30 in the hundred more a unit |
| A house buying keeps | 1,000 credits by |
| A fair bargain | regard +1, once a year between two houses |
| A standing deal | 1 to 25 a year, for 5 or 10 years |
| It buys no more than | half of what it takes in a year |
| Failed years that end it | 2 running; regard -10 (as a loan defaulted) |
| Ended early | regard -15 (as a pledge broken) |
| No new deal after either | 8 years (as a pledge broken) |
| Run to its term | regard +3 each way (as a pledge kept) |
| Another house looks to its stores | one house in 6 each year |
| It buys a lot | with under a year's burn in store: up to 4 units, of the friendliest house that will spare them |
| It strikes a deal | burning more than it brings up: 1 to 3 a year for 5 years |
| Word to the player | from one house in 3, regard 0 or better, for 2 units or more; once in 3 years at the most |
| What has passed is kept | 20 years (as the other dealings); the last 6 are listed |

### The other houses

- **They buy of each other.** Each year one house in six looks to what it burns. With less than a year of a good in
  store, it buys up to 4 units of the friendliest house that will spare them, at that house's price, keeping 1,000
  credits by. If it has a year in store but burns more than it brings up, it strikes a standing deal for its yearly
  shortfall (3 a year at the most, for 5 years) with the friendliest house that brings up more than it burns.
- **They end a deal they cannot keep.** A house that could not send what it promised this year without cutting into
  what it burns ends the last deal it struck, and bears what that costs.
- **They never help themselves to your store.** When a house is short of a good you have to spare, or has to spare
  a good you are short of, its head sends word: a notice that opens that house's page, with what it would buy or
  sell and at what price. You act on it there, or not. One such word in three years at the most, and only from a
  head who thinks no ill of you; and the same good the same way (bought from you, or sold to you) not again for eight
  years, from any house. Offered again, a good you are still short of is said to be "still" short (round 4, the
  newcomer: the same materials offer about once a year for twenty years).

Measured over six games of thirty years with nobody giving orders (the old lion, the new man and the fallen house,
seeds 5 and 1): 8 to 12 lots bought between other houses in a game, 8 to 13 standing deals struck, of which 4 to 9
had run their term by the end, none or one ended early and none or one failed; and none to 7 notices to the player.
The lots were of 1 to 4 units and the deals of 1 a year, mostly materials and helium-3.

**What it did to the economy.** `dotnet run --project src/Tools -- econ --seeds 2`, before and after. The figures
are for the middle house of sixty (thirty houses, two seeds) at year 30, in credits:

| Money, salaries | Takes in, before | after | Treasury, before | after | In the red, before | after |
|---|---|---|---|---|---|---|
| lean, none | 1,500 | 1,300 | 2,100 | 2,300 | 0 | 0 |
| standard, none | 2,800 | 2,000 | 2,100 | 2,000 | 0 | 1 |
| generous, none | 3,700 | 4,700 | 7,500 | 14,000 | 0 | 1 |
| lavish, none | 5,200 | 5,400 | 17,300 | 19,100 | 0 | 0 |
| standard, light | 2,600 | 2,600 | 4,051 | 1,796 | 0 | 1 |
| standard, standard | 1,800 | 1,900 | 1,814 | 1,941 | 1 | 1 |
| standard, heavy | 1,300 | 2,100 | 1,489 | 1,530 | 1 | 1 |
| standard, crews | 1,700 | 2,400 | 1,928 | 1,901 | 1 | 1 |

Two seeds are few, and any change in what a house does sends a game down another road, so the same was run on six
seeds, with the other houses' own trading switched off and on (treasury of the middle house at year 30): lean 2,000
and 2,300; standard 2,300 and 2,100; generous 7,400 and 13,600; lavish 14,400 and 16,600; light pay 2,930 and
2,256; standard pay 1,901 and 1,957; heavy 1,540 and 1,594; crews 1,881 and 1,901. Houses in the red: none to 3 of
about 117 either way. So six rows of eight are within what a seed moves, lavish is up by a seventh, and **generous
is up by four-fifths on both runs**. At that setting the houses have coin and are short of materials, and a house
that can buy materials of a neighbour founds more ventures (206 against 182 levels at year 30). I had first set the
houses to look to their stores one year in four, with lots of 6 and deals of 5 a year: on six seeds that lifted
what the middle house takes in by a tenth to three-quarters in every row. The numbers in the table above are the
ones I cut it back to.

Seen in the browser, in one game as the old lion after six years: the Trade part on House Valmont's page; each good
with what it holds, what it would spare or take, what it asks and pays; the grey buttons' reasons ("House Valmont
has no helium-3 to spare: it holds 2 and keeps 8 by: 4 whatever comes, 2 years of the 2 it burns a year"); a unit
of materials bought for 200 credits; a standing deal struck for a unit a year and listed with its button; the two
lines in the list under Dealings; after the year's turn the line "materials bought of House Valmont, -100" in the
ledger and the deal still listed; the deal ended; and on the Exchange the fold with the new word. No error on the
page. The panel is 760 wide there and nothing ran past its edge. The first run showed two buttons with a piece of
code in their labels, which is mended.

Not seen in play: a lot sold to a house, a deal in which the player sends, a short year, a default, a deal run to
its term, a notice from another house. Those rest on the tests.

### What I chose

Every number in the table is mine except those marked "as". The choices behind them:

- **Manpower is left out.** The exchanges hire crews out and do not buy them, a house can keep no more under arms
  than its worlds muster, and a house selling its levies is another thing than trade.
- **Isotopes are sold between houses**, at half as much again while the law keeps them off the exchanges, as the
  brief suggested.
- **The embargo binds the houses too**, both ways, and holds a standing deal up without blame.
- **The refusal to trade is at -40**, the regard at which a gift is already refused, so there is one number for "will
  have nothing to do with you".
- **Floors of 8, 4 and 2.** Most houses hold under 20 materials and a handful of anything else. A floor of 20
  materials, which I tried first, left almost no house with any to spare.
- **Two years of burn**, so that a house does not sell the fuel its fleet needs next year.
- **A friend's discount is small (5) and a house buys at 10 under.** With a larger discount goods bought of one
  friend could be sold to another, or on the exchanges at the narrow spread, at a profit.
- **The lot's weight is the market's own rule** (an order moves the price against itself by its share of the stock),
  with what the house would spare in place of the merchants' stock, and at six-tenths of its strength.
- **A standing deal is for what a house makes, a lot is for what it holds.** A house with a hoard and no production
  sells lots and promises nothing.
- **The price of a deal is fixed** and has no weight for size: that is what a deal is for, and the seller is only
  promising what it brings up anyway.
- **Ending early is a broken pledge (-15, eight years) and two failed years are a loan defaulted on (-10)**, the two
  penalties `DealingsSystem` already had. No standing is lost and no lender hears of it.
- **A short delivery counts as a failed year**, as a short instalment does.
- **The seller sends from all it holds.** Another house protects what it burns by ending the deal instead, which
  costs it the same as it would cost you.
- **The player's own head is not told what to think.** Where a rule moves each head's regard for the other, only
  the other house's moves when one of the two is yours.
- **Other houses do not sell out of, or into, the player's store by themselves.** They send word.
- **A deal's goods are not production.** The market's supply and demand, and the mark for a house that makes a
  quarter of a good, leave the ledger's trade lines out.

### How it is built

- `src/Core/Systems/HouseTradeSystem.cs`: the rules, the year's deliveries (`Due`, `LedgerLines`, `Settled`) and
  the other houses (`Tick`, after the dealings).
- `src/Core/Commands/DealingsCommands.cs`: `HouseTradeCommand`, one class for the five acts
  (`buy`, `sell`, `deal_buy`, `deal_sell`, `end`).
- `src/Core/State/Dealings.cs`: `TradeDeal`; `DealingRecord` gains `Good` and `Units`. `World.TradeDeals`.
- Hooks: `Economy` (the deal's lines in `Compute`; what is due is settled before any treasury moves and reckoned
  after, beside the loans), `MarketSystem.Ledgers` and `OrderSystem` (trade lines are not production),
  `DealingsSystem.Lasting` (the record), `CornerSystem.Take` (the word), `TurnController` (`HouseTrade`).
- Reused from `DealingsSystem`: who may deal with whom (`Parties`), how regard moves and how the rest of a house
  hears (`Regard`), the record (`World.Dealings`), and its numbers for a pledge kept and broken and a default.
- `src/Web/Components/HousesScreen.razor`: the part (`data-trade`, `data-trade-buy`, `data-trade-sell`,
  `data-trade-deal` for a deal that sends to you and `data-trade-deal-sell` for one you send, `data-trade-end`,
  and `data-trade-lot`, `data-trade-term` for the two pickers). `src/Web/Components/ExchangeScreen.razor`: the fold.
- `tests/TradeBetweenHousesTests.cs`: 20 tests. Two existing tests were changed: `tests/CornerTests.cs` asserts the new
  word on a corner, and `tests/CustomCharacterTests.cs` (the upstart who is not held to a senator's year) moved from
  seed 4 to seed 5. That test needs a game in which no report hands the house a rank in five years; about half the
  seeds give one, and with the other houses trading among themselves seed 4 stopped being one of them.

### What is not built

- **No haggling.** The house names its price and the answer is yes or no. There is no counter-offer.
- **A deal cannot be changed, renewed in one step, or passed to another house.** It is ended and struck again.
- **Other houses do not end a deal because the market has moved against them**, only when they cannot keep it. They
  do not offer the player a standing deal, only a lot.
- **No running the embargo.** A house under it trades with nobody.
- **Nothing is traded with the nations beyond the Reach or the raiders** this way, and manpower, clout and credits
  are not goods here.
- **A standing deal is not counted in a house's wealth.**
- **The deals in force are listed on the other house's page and as lines in your ledger.** There is no one list of
  all your deals.
- **The Exchange's fold names the largest holders but not what each would spare**: that is worked out on the house's
  own page, from its ledger.
- **No scene.** Everything is a button and a notice.
- **Random play (`src/Tools/Qa.cs`) does not give these commands yet**: that file was left for the owner's session.
- The numbers are first guesses, and what the houses' own trading does at the generous money setting (above) wants
  looking at.

## Things worth a rich house's money

Built 2026-11-23, from the owner's "Hard" list (docs/PLAYTHROUGH.md): *"Things worth a rich house's money: endow a
child, build a seat, fund a relative's campaign, lend to houses. One treasury reached 303,400 at 20,000 a year with
nothing to spend it on (F99)."* Of places to live the owner said *"We can have places to live eventually"*, and that the
real world is the yardstick: a home costs four to six years of the income of the person who lives in it
(docs/ECONOMY_REVIEW.md, sections 7 and 10).

Three of the four are here. **Lending to other houses is not**: it is built as its own piece.

All of it is on the House window, under Purses and the will, in one block, "What the house's money can do": each act
with its price now and what it would give, and what has been done. The canvass has its buttons beside "Speak for them"
on the Senate window as well, and the seat is marked on the card of the world it stands on, under The estate.

### Land settled on one of the house

The head buys an estate out of the treasury and settles it on one person of the house, child or grown.

- **It pays its holder 200 credits a year for life**, into their own purse. A child has no purse to spend from: what
  their land brings is kept for them, and is there the year they come of age.
- **It is theirs.** It is the same kind of thing as an estate handed down ("Heirlooms", above), so all that is said
  there is true of it: it can be given, left, entailed by a head who holds it, and it goes with its holder if they
  marry out of the house. When its holder dies it comes to the head, as everything of theirs does; a head's own goes
  by the will.
- **They think 12 the better of the head** for it, and whoever they are married to 6.
- **It counts in a match.** Each estate a son or daughter holds adds 4 to what the other family thinks of a match with
  them, to 8 (docs/MARRIAGE.md: the same reckoning the dowry is weighed in).
- **Each further one on the same person is dearer**, and three is the most.
- Bought and sold again it loses money: it is worth two thirds of what it cost, as a thing made to order is.

It is land, and returns what land is meant to: 200 a year on 3,000 is 6.7%, against the 7% a market or a port is
priced to. Because it returns credits, its price follows the game's setting for how easy money is (docs/MONEY.md): 4,300
at Lean, 2,000 at Generous, 1,200 at Lavish.

### The seat of the house

A residence on a world of the house's own, in three grades, each built once out of the treasury. The first is built on
a world the head names; the others where the first stands. **It returns nothing in credits: it is for standing.**

| Grade | To build | Keep a year | What it adds |
|---|---|---|---|
| A manor | 6,000 | 100 | Room for one more in the household who is not of the blood |
| A great house | 15,000 | 300 | Room for a second, and the house's standing mends a point a year while it is under 50 |
| A palace | 40,000 | 600 | Room for a third, the standing mends while it is under 60, and each year the head of the greatest house that is not yet a friend is received: each thinks 3 the better of the other, up to 40 |

- **Each time it is built** the old blood think 3 the better of the house, and every grown person of the house 4 the
  better of its head.
- **The keep** is in the year's outgoings with the household's. If the treasury cannot pay it the house is shut up for
  the year: it stays the house's and gives nothing until the keep is paid.
- **It is lost with the world it stands on**, and the house loses 2 standing for each grade.
- It is built at once: there are no years of building.

### A house at the capital

For the head or one grown person of the house, bought once: out of the treasury, or out of the head's own purse.

- **It costs five years of what that person takes in a year** (the pay of their service, the allowance, what their land
  brings, the stipend of a post of the council), and never less than 1,000 credits. Someone of the second rank in a
  service on a customary allowance takes in 400 a year, and their house costs 2,000. Land settled on them makes it
  dearer: the rich live dearer.
- **It is theirs**, and is given, left and sold as any thing of theirs is. It is worth two thirds of what it cost.
- **While they hold it they are at the capital**, for the two things the game has that happen there: their canvass is
  worth 3 more votes at any count they stand in, and when they stand you are told how that count stands before it is
  held (who else has a name down, and what each would have today).
- **They think 10 the better of the head** for it, 14 if the money was the head's own.
- **They buy their own.** One of the house who is standing for an office or holds one, and has the price and 300 beside
  in their purse, buys a house there without being asked.

### Coin behind a canvass

When the head or one of the house stands for an office of the ladder (docs/LADDER.md), the head may pay for their
canvass out of the treasury. It is in addition to speaking for them.

| Canvass | In all | Votes at the count | Votes for each 1,000 credits |
|---|---|---|---|
| Modest | 500 | 3 | 6 |
| Handsome | 1,500 | 6 | 4 |
| Lavish | 4,000 | 10 | 2.5 |

- **A larger one can be paid for later**, for the difference. The lavish is the most coin can buy.
- **A lavish canvass is written on the record as votes bought**, against the candidate. Any house may bring it before
  a praetor at once, without waiting for a term to end; other houses do so as they bring any charge, when they think
  ill enough of the house (−30). Convicted, the candidate loses the office if they won it and may not stand for five
  years, the house pays the fine and loses standing, and its candidates carry the scandal at the count for ten years
  (docs/LADDER.md, "The courts"). It stays on the record eight years.
- **Whoever it was for remembers it**: 4 the better of the head for each size paid for, and 4 more if they are chosen.
  One who stood with the house's coin behind them and lost does not blame the head for saying nothing.
- **What was paid for is kept** on the block for twenty years: the year, the sum, for whom, for what, and how it went.

### Other houses do the same

- **Rich and idle.** A house at war with no other house and owing nothing spends on one of the three in about one such
  year in three: the next grade of its seat (on its most peopled world), an estate for the child of its head who has
  least, or a house at the capital for its head. Only what it could pay for three times over. It comes out of the
  treasury, since nobody but the player's house has purses.
- **A canvass.** The year before a count, a house of the Reach that owes nothing pays for a canvass for the highest
  office it has somebody to stand for: the largest it could pay for five times over. An upright head (honourable or
  just) stops at a handsome one. It is told in the chronicle, and told to you outright when one of yours is standing
  for the same office, so that it can be answered in the election year. Their lavish ones go on the record too, and
  you may charge them (Senate, The courts).

Measured over ten runs of forty years (two starts, five seeds each, 307 houses, nobody steering the player's house):
155 estates settled; 75 seats built, and at the end 50 houses with a manor, 12 with a great house and none with a
palace; 169 houses at the capital; 435 canvasses paid for (141 modest, 169 handsome, 125 lavish), about five an
election; 11 lavish canvasses charged before a praetor and 10 of them proved, about one a run.

### The numbers

| What | Number |
|---|---|
| An estate pays | 200 a year |
| The first estate on a person | 3,000 (fifteen years' purchase) |
| Each further one on the same person | 600 more |
| Most on one person | 3 |
| Regard for an estate: the holder, their spouse | +12, +6 |
| An estate in a match | +4 each, to +8 |
| Worth of land or a house bought | two thirds of its price |
| Seat: manor, great house, palace | 6,000, 15,000, 40,000 |
| Seat: keep a year | 100, 300, 600 |
| Seat: built | old blood +3, each grown person of the house +4 of the head |
| Seat: standing mends under | 50 (great house), 60 (palace) |
| Palace: a guest a year | +3 each way, up to 40 |
| Seat lost | 2 standing for each grade |
| A house at the capital | 5 years of its holder's income, at least 1,000 |
| At the capital | 3 votes at a count |
| Regard for a house at the capital | +10, or +14 from the head's own purse |
| One of the house buys their own | with the price and 300 beside |
| Canvass: modest, handsome, lavish | 500, 1,500, 4,000 for 3, 6, 10 votes |
| Regard for a canvass | +4 a size, +4 more if chosen |
| What was paid for is kept on the block | 20 years |
| Another house spends | one idle year in three, on what it could pay for 3 times over |
| Another house pays for a canvass | the largest it could pay for 5 times over |

### How it is built

- Commands (`src/Core/Commands/RichHouseCommands.cs`): `EndowCommand(actorId, personId)`,
  `BuildSeatCommand(actorId, holdingId)`, `TownHouseCommand(actorId, personId, fromPurse)`,
  `FundCampaignCommand(actorId, personId, size, offices)` with a size of `modest`, `handsome` or `lavish`. None costs
  influence: the coin is the cost.
- Rules: `src/Core/Systems/WealthSystem.Rich.cs` (land, the seat, a house at the capital, what other houses spend) and
  `src/Core/Systems/LadderSystem.Campaign.cs` (the canvass, other houses' canvasses, how a count stands). No dice.
- Kept: an estate and a house at the capital are `Heirloom`s of kind `estate` and `town_house` (a settled estate's id
  begins `settled_estate_`); `House.SeatGrade`, `SeatHoldingId`, `SeatSince`; `World.Campaigns`. A lavish canvass is an
  `OfficeDeed` whose `What` is `election`.
- Counters: `estates_settled`, `seats_built`, `town_houses_bought`, `campaigns_paid_for`.
- The screen: `src/Web/Components/RichHousePanel.razor`, shown at the head of `WealthPanel.razor`; the canvass buttons
  and the line on how a count stands are in `LadderPanel.razor`; the seat's mark is in `HouseScreen.razor`.
- Tests: `tests/RichHouseTests.cs`.

### Where it sits

On a tab of its own, "Seat and estates", after "Purses and the will" on the House window. It was first put at the head of
"Purses and the will", where it was as tall as everything else on that page put together. The owner was shown both
(`tools/browser/shots/rich-placement-compare.png`) and chose the tab of its own (2026-11-24: "B").

### What I chose

Every number above is mine. The ones that decide most:

- **Fifteen years' purchase for land** (6.7%), so that an estate is an ordinary investment in land and no better than a
  market. The second and third on one person return 5.6% and 4.8%: past the first it is being done for the person.
- **An estate is the old kind of heirloom**, not a new thing, so nothing about holding, giving, leaving or losing one
  had to be written twice. What a child's land brings is simply kept in the purse they will have.
- **The seat is a record on the house, not a building in a slot.** A work on a world can be captured and pulled down,
  takes a slot, and is priced by what it returns; a seat does none of those. It is the house's, and it goes if its
  world goes.
- **One thing a grade**: room in the household, a floor under the house's standing, a guest of rank. Each uses a rule
  the game already had.
- **Seat prices** are set against what houses hold at year forty in the measured runs: the middle house 8,000 to
  25,000 credits and the richest 60,000 to 190,000. A manor is within reach of most, a palace of very few.
- **The seat and a house at the capital are not scaled by how easy money is.** Only what returns credits is; a hull is
  not either.
- **Five years' income for a house at the capital**, the middle of the owner's four to six.
- **"At the capital" is two things**: votes at a count, and hearing how the count stands. The game has nothing else
  that happens there for a person.
- **Canvass sizes** are set against the counts measured: a winner is usually 5 to 30 votes clear, and a quaestor's
  race is often decided by 1 to 5. Three votes turn a close race, ten most of them.
- **The candidate answers for a lavish canvass, not the head who paid**, as a candidate did for bribery at Rome; and it
  can be charged at once, as a bought praetor can.
- **Other houses announce their coin a year ahead**, so that the election year is when it is answered.

### Checked

Fourteen tests. Driven in a headless browser on the published build, with the boost "A full treasury" ticked. On
*The Old Lion*: an estate settled on a relative (the button then offered the next at 3,600), a manor and then a great
house built on The Lion's March, the mark "the house's seat: a great house" on that world's card, and a house at the
capital bought; the treasury went from 52,800 to 25,800 as the prices say. On *The Risen Officer*: the head stood for
quaestor, a modest canvass was paid for and raised to a lavish one for the 3,500 between them, the courts' list then
read "bought votes to be made quaestor in year 1 · can be charged", and after a house at the capital was bought the
ladder read "As the count stands, for 4 seats". No page error. No picture was taken: a screenshot of the page timed
out in the builder's browser. A canvass for a relative, a charge brought by another house and a seat lost with its
world were not seen in a browser: they rest on the tests.

### What is not built

- **Lending to other houses** (the fourth thing in the owner's line): another piece.
- **No events.** Nothing here raises a scene; a conviction for a bought election is told in the news of the year, since
  the two scenes for a magistrate removed are written about what was done in office.
- **A seat is not taken by whoever takes its world**: it is lost. It is not besieged or sacked apart from the world.
- **A seat takes no years to build** and costs credits only: no materials, no gang.
- **Nobody of another house has a purse**, so an estate settled in another house pays nobody; it is held, counted in a
  match and left like any other. A house at the capital bought by another house is always its head's.
- **A relative does not buy land for themselves**, or ask the head for a house or a canvass.
- **One of the house standing for consul** is not paid for this way: the consulship is contested by houses, and the
  treasury already canvasses for a house there.
- **The court of seven places is not made larger by a seat**; only the household's room is.
- The numbers are first settings.

Found while building it: a colony has no provinces until the turn of the year after it is planted (the provinces are
laid out before the year's building is finished), and `tests/ProvinceTests.cs` failed whenever a colony landed in the
last year it plays; the test now lays them out before it looks. And at a count, houses with no candidate, patron or
party in the race give their whole weight to one name: where their heads like several equally and those are level on
merit, it goes by the order of the candidates' ids.

## Over time, other houses on your scale, who would borrow, and what clout buys (2026-12-06)

From the round 1 persona reports (brief F): the merchant's wealth was "ten times the next house" by year IV, every house asked for a
loan was "not short of coin", and clout piled up with nothing to spend it on.

### Over time

The House window's Ledger has three views: "Each year", "Over time" and "To spend on". "Over time" draws the books
(docs/ECONOMY_MARKET.md, "Over time"): treasury and purse, income stacked by source, goods output, wealth by its parts, the wealth
ranking against the three richest other houses, seats and legitimacy, and the war score. The last point of each is the figure the page
shows.

### Houses on the player's scale

The other houses now earn and save on the player's scale. A house may own up to eight ventures, three plus one for each 150 books of
worth (`NpcAi.VentureCap`); a house with 300 books or more in hand looks to buy one every third year, a poorer one every tenth. They sell
into dear markets, resist a corner, and borrow from each other (below). A test plays eighteen years of the merchant's start and holds
that no more than a quarter of the houses are in the red, the middle house holds at least 20 books and clears at least 5 a year, the
richest other house is worth between half and five times the player's, and the three richest can each buy two lots of isotopes and keep
what they keep by. In a probe of that game at year 18 the middle house held about 3,200 credits and cleared about 1,500 a year, one house in
thirty-one was in the red, the richest held 11,100, and the richest was worth about a third of what a skilled merchant player had made
by then (and twice what the first-choice test player had).

### Who would borrow

A house wants a loan when what it has begun outruns its coin (`Borrowing.Want`, `src/Core/Systems/Borrowing.cs`): a build whose unpaid
credits are more than its treasury ("to finish its shipyard"); a war with fleets to keep and less than two years of their keep in hand
("to keep its fleets at sea in its war with House Pike"); the rest of a dowry its contract promised within three years. It wants the
least of the loan sizes (5, 10, 20, 40, 80 or 150 books) that covers the gap. Such a house takes a loan whatever its treasury: the
"not short of coin" refusal no longer stands in the way. The Houses window lists "Who would borrow" (`WouldBorrow.razor`), each with a
plate to lend it the sum at the rate it bears, and the Exchange's Shares tab lists the same as "House bonds": the same paper, said as a
bond. Another house's steward with coin to spare (50 books past the sum) lends to a borrower on its own, the richest first.

### What clout buys

Clout (the treasury's influence) buys goodwill, each kind once a year (`SpendCloutCommand`, `src/Core/Commands/CloutCommands.cs`):

| Spend | Clout | What it does |
|---|---|---|
| the goodwill of a house's head | 6 | its head thinks 20 better of you, fading by 4 a year; bought again, topped up to 20, never past it |
| a house's vote for your next motion | 12 | it owes your house a favour, called in as its vote for the next motion your house moves (You, Promises) |
| the estates' backing for your laws | 10 | every estate's regard +15, wearing off a little a year |
| a governor's loyalty | 4 | the governor of one of your worlds thinks 25 better of you, and neither skims nor sells it; it fades by 5 a year |
| a world's unrest calmed | 5 | one of your worlds' unrest −15: largesse, a feast day and a governor seen in the streets |
| the ear of the praetors | 8 | every praetor not of your house thinks 20 better of you; it fades by 4 a year |

**Regard bought does not stack** (`BoughtRegard`, `src/Core/Systems/BoughtRegard.cs`; the persona loop, round 3: "6 clout for +20
regard, once a year, stacking, and the breakdown files it as 'Earlier, not recorded +40'. Twelve clout bought three rungs of the court
ladder"). What clout buys of a person's regard, of one kind, stands at most at the figure bought. It stands whole through the year
after it is bought, then fades by a fifth of the figure a year, and is gone in the fifth year after. Bought again, it is topped back up
to the figure and no further, and it cannot be bought while it stands whole ("Livia Aurelian has your goodwill still, whole"); where it
would only top up, the row says what it buys now ("Now: Livia Aurelian thinks 4 better of you: 16 of the last stands still"). The
regard breakdown names it ("Goodwill bought with clout", "A governor's loyalty, bought with clout", "The ear of the praetors, bought with
clout"), with the year it was bought, how it fades, and each purchase under it ("Year 5: Marcus Thorne spent 6 clout on it."). The
favour bought is goodwill, not a favour owed: the dealings between the houses ("No favour ... stands open") are another thing.
Counters: `clout_bought:<kind>:<from>><to>` (what still stands) and `clout_bought_year:<kind>:<from>><to>`.

The vote and the calm were added in round 2 (L-08: "Clout piled up to 62 with nothing I needed to spend it on"). With more than 20
in store (`CloutUses.BestAt`) the "To spend on" tab and the clout tooltip say the store's best use now (`CloutUses.Best`): a world
whose unrest is 40 or more calmed; a governor who thinks ill of you won; a vote for a motion your house has before the Senate; the
estates' backing where one stands against your laws; else a vote owed by the richest house that owes you nothing; else what the store
past the 12 a house keeps for suits would fetch at the brokers. The broker's price is the one the house's worth counts clout at
(`CloutUses.Fetches`, "Wealth at what it would fetch" below).

They are under the Ledger's "To spend on" (`Spends.razor`), with the expedition beyond the Reach (docs/MILITARY.md) and a pointer to the
great works (docs/BUILDINGS.md). The top bar's clout tooltip lists what clout buys and its prices. Counters: `clout_<kind>:<house>`
(the year it was last spent).

## Not in this piece

- **Only your house has purses.** Everyone else in the Reach still has only their house's treasury.
- ~~A purse holds credits only.~~ Closed in part (W1): a person holds shares in their own name, and a founder draws a stake from
  what they founded. A venture can now be a person's own (W10, above). No world is: that is W12.
- ~~Dowries still come from the treasury.~~ Closed: from the head's purse if they say so, and from the bride's own first.
- An heirloom can be entailed. A world or a venture cannot: any of them can still be sold by the head.
- ~~An heirloom is one of four kinds, and none is ever made, won or given by another house.~~ Closed (W8): see "New things". What is left is W9.
- Two of the five events (the will is read, sold out of the family) were not seen to fire in the soak.
- The numbers are first guesses.

## A favour bought with coin (2026-12-06)

Built for the persona playtest, round 1 (C-27: "lent 600, called in for 1,500: it felt like being cheated by the rules"). A house
you owe a favour calls it in on the next motion it moves of its own; short of coin with no motion before the Senate, it may ask coin
instead. A favour bought with coin (asked of a patron, a bench's leader or any house) is called in for no more than the coin and a
quarter again, rounded up (`WealthSystem.CoinCallOf`, the coin kept as `favour_lent:<ower>><to>`); a favour asked as a vote, a
pledge or a motion for 1,500 credits (`FavourCredits`). The asking says so before it is asked, the house's page and the call say
the same figure, and the same cap holds when the player calls in a favour owed to them. Tested in `tests/R1PoliticsCTests.cs`.

**A favour a gift made** (2026-12-11, persona round 3, politics 35: "a gift of 1,500 earns a favour; 'Call it in · For coin 1,500' gives
the money back. Net: free +16 regard"). A gift of a tenth of a house's year or more, and not under 1,500, still leaves a favour owed; the
gift is kept with it (`favour_gift:<ower>><to>`), and called in for coin the favour fetches a quarter of the gift, rounded down
(`WealthSystem.GiftCallOf`): 375 of a gift of 1,500 is 300. The gift bought the regard and the favour, and is never had back whole. The
gift's tooltip says so before it is sent, and the "Call it in" menu, the purse panel's plate and a call made on the player say the
same figure and why. A favour asked as a vote or for a motion is called in at 1,500 as before; a pledge of seats kept to one elected
is left as it was (a matter for the Senate's rules: whether the seats turned the count).

## Other houses' money, and the late game (2026-12-06)

Built for the persona playtest, round 2, area L ("The other houses are still paupers ... the house market is dead for the second
round running"; "By the end I held 21,456 credits and had nothing I wanted to buy"). Tested in `tests/R2HousesLTests.cs`.

### Houses that keep a reserve

The other houses took in what the player's house would from the same worlds and ventures; what kept them poor was a steward that spent
every hundred the turn it had it. Now a steward keeps a reserve and spends on what the house could do without only out of what is above
it (`NpcPurse`, `src/Core/Systems/NpcPurse.cs`). The reserve is the most of two years of what the house pays out, a fifth of what it is
worth, and 2,000 credits. Fuel, a debt's instalment, a judgment and the year's dues are paid from the whole treasury. What pays the
house back (a building that pays, a colony, a venture, a share, a bond, a loan to another house) is paid from the treasury above half
the reserve, for half the reserve may be held in what earns and can be sold or called; a building that pays nothing, a work, a hull or
a client only from what is spare. Of what it builds, what pays comes first, the best return first. Clout past 12 is sold to the brokers. A house's page says what it keeps by and why.

The purses probe (`dotnet run --project src/Tools -c Release --no-build -- purses --scenario all --seeds 3`) plays the three starts
for twenty years with a passive player. The middle other house, before and after:

| Year | Treasury | Takes in | Clears | Coin of its worth | Could pay 1,000 | The player's treasury |
|---|---|---|---|---|---|---|
| 5 | 1,192 → 2,050 | 700 → 700 | 500 → 400 | 5% → 10% | 158 of 279 → 206 of 266 | 3,800 → 4,100 |
| 10 | 2,330 → 5,833 | 1,200 → 1,500 | 940 → 1,314 | 5% → 15% | 240 of 280 → 263 of 264 | 19,450 → 15,150 |
| 15 | 2,813 → 8,390 | 2,000 → 2,800 | 1,440 → 2,666 | 5% → 19% | 263 of 279 → 263 of 263 | 25,850 → 32,450 |
| 20 | 4,038 → 12,140 | 3,400 → 4,500 | 2,490 → 4,157 | 5% → 20% | 259 of 279 → 261 of 264 | 41,600 → 47,200 |

A test plays ten years of the Fallen House and holds that three houses in four or more could pay a judgment of 1,000 credits and that
coin is a tenth or more of the middle house's worth.

A house that keeps a reserve builds less of what it could do without. Over forty years of the Old Lion on nine seeds (11 to 19, a
medium map), the other houses raised about 110 works a game where they had raised about 155, and laid about 50 levels of
infrastructure where they had laid about 65. A colony is paid from above half the reserve, as what pays is: with it they settled 31
empty systems in the nine games where they had settled 17 (from above the whole reserve they settled 9, and
`SystemWorksTests.TheOtherHouses_BuildAndSettleToo_AndASaveKeepsIt` found nobody settling in seed 17). On Hard with invasions often, a
nation's host comes only for a world of a house that holds more than one, so how many invasions come in eighteen years moved with who
settled where: 14 in seeds 1 to 8 where there had been 16, seed 4 down from two to one. `R1FleetsJTests` J-17 plays seeds 2 and 8.

### Wealth at what it would fetch

Every house's goods, men and clout in store are counted at what they would fetch it (`Wealth.FetchOf`): a good at the merchants'
price less its spread, under an edict's ceiling; half that under the Senate's embargo, which is what the factors give; men at what they
are hired out for (the market's price less the brokers' cut, and less again for the men already on their hands, as "Hire out" pays); clout at what the brokers give for it. The Houses table, the house's
worth, its rank and the Ledger's worth read this one figure, and the worth's tooltip says the rule (`Wealth.FetchRule`).

### One price a unit, between houses

A trade between houses is priced to the single credit, one price a unit (`HouseTradeSystem.UnitAsks`, `UnitPays`): the trade table's
"It asks" and "It pays", the plate, the sale and a standing deal read the same figure. A lot that is a large part of what the seller
can spare adds its weight on top, and the plate says by how much. The table's head says this house's rule ("It asks 105 and pays 85
in the hundred of the market's price"), and its tooltip the rule for every house (asks 95 to 140, pays 50 to 95, by what its head
thinks of you).

### One loan reckoning

A loan between houses is reckoned in one place (`DealingsSystem.Terms`): what is owed to the single credit, the instalment, and the odd
credits that ride on the last payment. "Who would borrow", the plate, the loan made and its record under Owed to you say the same: 500 at
10 in the hundred is 550. The rate offered is the most the borrower bears, cut to what the Usury Law allows the lender
(`DealingsSystem.OfferRate`), and the sum is reckoned at that rate. No house is offered a loan by a house it is at war with, and no house
lends its enemy the coin for its war (`Borrowing.Borrowers(w, lenderId)`).

### Gifts by means

A gift's regard grows with what it is to the house that takes it: the most (20) times its share of the house's year's income, against
that share and half a year's income (a tenth buys 3, a quarter 7, half 10, a year 13, two years 16), a point at the least. The share is
said as it is, "20 times that", not capped at a hundred.

### Who would borrow of a House Bank

A standing House Bank's card in the system's panel says what it earns now, what it earned when the books were last done (kept as
`gw_earned:<work>` and `gw_earned_turn:<work>`), and who would borrow now: the two largest wants, each with the rate it would be lent at,
and how many more (`GreatWorks.BankSays`). The bank's demand counts the houses short of coin and those that want a loan for a build, a war
or a dowry.

### A world asked for is patronage

"Ask for a world" still costs three influence and the regard the petition needs. What is given costs more (`Patronage`,
`src/Core/Systems/Patronage.cs`): the granting head thinks the less of you by the gift's worth (a point for every part in the hundred of
what the granting house is worth, 5 at the least and 30 at the most); your house owes the granting house a favour, which it calls in as your
vote on the next motion it moves that does not strike at your house, or, short of coin with no motion of its own, as 1,500 credits (You,
Promises, which say the same; `WealthSystem.CalledInSays`); and you hold the world under the granting house for ten years, on a province's terms: its customary
dues each year, a line in both houses' books ("dues to House Corwin for Corwin's Lesser"). A war between the two ends that. The confirm
says all of it before you ask. Kept on the world as `HeldUnderId` and `HeldUnderUntil`.

### To spend on, late

The House window's "To spend on" tab (`Spends.razor`) now holds what a rich house's coin buys late, each with its price, what it gives
and a confirm (`LateSinks`, `src/Core/Systems/LateSinks.cs`; the commands in `src/Core/Commands/SinkCommands.cs`):

| What | Price | What it gives |
|---|---|---|
| a world or a station of another house | about ten years of what it brings in, never less than its worth | the world, with what is built on it; the seller's head +5 |
| games for the people of the capital | 3,000 | legitimacy +2; every estate's regard +5 |
| a library for the Reach | 8,000 | legitimacy +4; weight in the Senate +1 for five years; every estate +10 |
| a public work at the capital | 20,000 | legitimacy +8; weight in the Senate +2 for five years; every estate +15 |
| a loan to the Senate, in a crisis | 5,000 | 5 in the hundred a year from the Reach's treasury, repaid in six years |
| a world renewed | 5,000, then 8,000, then 11,000 | its prosperity +10 at once, and never below that again |

A house sells when it holds two worlds or more, is at peace with you and not in a feud, and is short of coin (under its reserve) or its
head thinks +20 of you or better: its least peopled world that is neither the capital nor its seat, and its stations. The payback is
shown. Under an Imperium the endowment is a gift to the throne, and the emperor's regard takes the estates' place. A house gives once a
year. The Senate borrows in a crisis at home: a crash, the chair at war with a house, or the Reach's purse under 2,000; a house may lend
it four times over; the loan is listed under Owed to you and repaid as the sixth year opens, whatever the war abroad. The war bonds stay
on the Exchange. A world may be renewed three times.

The tab also lists the other houses' companies with shares on the float, each with its price and what it earned; they are bought on
the Exchange's Shares tab. A steward whose company is a year old and has none of it on the float sells a part (15 in the hundred), keeping seven in ten
(`NpcAi.FloatedPct`, `KeptPct`), so there is something to buy into: in the probe, a game has about ten such companies by year 15.

Priced so that a rich house at year XV can afford two or three a decade: in the probe the player's house holds about 32,000 at year
15 and clears about 3,500 a year.

### To spend on, late: what lasts (2026-12-11)

The persona loop's third round still found the late game with little to buy that lasted. Three more, on the same tab, each with its
price, what it does and a confirm that says both (`LateSinks.Works.cs`; `FoundInstitutionCommand`, `RaiseBeaconsCommand`,
`BuildHallCommand`):

| What | Price | What it gives |
|---|---|---|
| a foundation for an estate | 12,000 each | that estate's mark +15 for good; legitimacy +2 |
| beacons on a region's lanes | 10,000, the second 15,000 | its lawlessness −5 at once and −2 more every year for good; the houses whose worlds are there +4; legitimacy +1 |
| a hall of the house at the capital | 25,000, once | legitimacy +3, and it never opens a year below 25 |
| insurance on the ventures | 2 in the hundred of their worth a year at peace, 8 at war, three years at once | a venture sacked as its world falls is paid for at once (docs/MILITARY.md) |

- **A foundation** is an institution kept in the house's name that one estate owes it to: a hospital at the capital (the commons), a
  school of navigation (the merchants), a home for old crews (the officers), a hall of the founding families (the old blood), a chair
  of law at the capital (the magistrates), a fund for the settlers of the rim (the frontier). The estate's approval moves toward a mark
  made of what the house's laws say and what events have done (docs/POLITICS.md); a foundation adds 15 to that mark and the 15 never
  fades. The approval moves toward the mark 3 a year, as it always does, so the whole of it is there in five years. Past 30 an estate
  is loyal, and its loyalty gives what the Chancery shows: the merchants' 15 in the hundred on the ventures, the old blood's weight in
  the Senate, the officers' readiness. One of each, and one a year: six in all, 72,000.
- **Beacons** keep a region's lanes as a hull parked there does (`RegionSystem.Tick`: 2 a year for each chain), whoever holds the
  worlds and whoever raised them. Two chains to a region, one a year for a house.
- **The hall** is the house's insurance against ruin: whatever scandal, defeat or lost world takes its legitimacy down, as each year
  opens it is raised to 25 if it is below (`LateSinks.Year`), entered in the legitimacy book under Works.

The endowments' "Once a year" now says what it means: one gift a year, of whichever size; the three share the year (round 3, paradox
32). The tab draws again after every act, so a refusal or a price is never left from before the gift.
