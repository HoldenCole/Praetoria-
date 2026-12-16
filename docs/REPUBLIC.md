# The Republic: parties, consuls, generals, and the Caesar

Owner's direction (2026-11-09): the pre-Imperium Reach is a **parliamentary republic with multiple parties**, in the Roman
mould — parties contending in the Senate, **two consuls** at the head of the state, **generals with sway** of their own,
and a ladder of **offices** — so that a **Caesar figure** can arise: a victorious commander whose fleets are loyal to him
rather than the state, who can be voted a triumph or march on the capital.

## What exists today that this builds on
- **Benches** (docs/SENATE.md): persistent voting blocs with platforms, leaders and discipline. They become **parties**:
  named, with a platform of laws (bench_platform already exists), a whip, and candidates for office.
- **Offices of the Reach** (Admiral, Treasurer, Speaker) granted by Commission motions. They become the *cursus honorum*
  below the consulship.
- **Acts and petitions**: the Senate already legislates for the whole Reach.
- **Military depth** (docs/MILITARY.md): command styles, valour, the Achilles figure, fleet **loyalty**, campaigns. A
  general's *sway* is his valour, his fleets' loyalty to him, and the officers' regard — the raw material of a Caesar.

## Design, staged
1. **Parties — done (2026-11-09).** Four parties ship in `content/senate/parties.json` — the Optimates (blue; the
   old blood and the magistrates; the assizes, protected markets, iron law, closed court), the Populares (red; the
   commons and the frontier; no common levy, lenient tithe and justice, the open ballot, homesteads), the Sword
   (yellow; the officers; the common levy, conscription, the aggressive doctrine, martial law), the Factors (green; the
   merchants; open lanes, free trade, guild rights, no tolls). At the world's creation every house is seated with the
   party its laws fit best (`FactionSystem.Seed`; two points per matching law position, one per courted estate it
   runs warm with), each party with at least two members, the weightiest member leading. A house with no party takes
   the best-fitting seat; every tenth turn one rival whose laws have drifted crosses the floor. Benches no longer form
   of themselves: the player founds the fifth (silver), whose platform is the founder's own law. Members lean with the
   party's stance on each kind of motion and ±2 on an Act that matches or undoes the party line; discipline toward the
   leader stands as before. The Senate screen groups the hemicycle by party and shows each party's colour, courted
   estates and law platform.
2. **The consulship — done (2026-11-09).** Two elected offices in `content/senate/offices.json` (`elected: true`):
   the Senior Consul (weight +4, two hundred credits a turn, a motion one influence cheaper, the veto) and the Junior Consul
   (+3, a hundred credits, the discount, the veto). Every tenth turn (`ElectionSystem.Hold`, not under the Imperium) each party
   nominates its weightiest member with a qualified candidate (rank 2 on any track, and since 2026-11-14 forty years
   old and a former praetor: docs/LADDER.md) who was not elected last time;
   the player may **stand** (two influence) and runs as their party's nominee, or alone. Every house's weight goes to
   its party's nominee; a house with no party votes for the nominee its head likes best. Since 2026-12-15 each nominee's
   candidate adds their own merit, as at the ladder's count, a house held only by its party or its liking goes to a nominee
   much the abler, and one of great merit may stand ten years younger and without the praetorship (docs/LADDER.md, "Merit,
   and the abler candidate"). The two highest tallies take
   the chairs; the old consuls' term ends. A consul may **veto** one open motion a term before the vote (never their
   own); rival consuls veto a censure or embargo aimed at their house or their party's leader, and an Act that undoes
   their party's line, when it would carry as the benches lean: one failing already is let fail (the playtest of
   2026-12, W24). The lean counts the chair's word to come, so a presiding consul whose own speech will sink the
   motion keeps the veto (round 4, I26). The Senate screen carries the consulship panel (the chairs, the nominees as they stand with
   their tallies, the Stand button) and veto buttons on the docket for a consul; four events (*The Hustings*, *The
   Consulship*, *The Veto Falls*, *The Term Ends*). The chair's laws stay with the capital's holder for now; the
   consuls' command of the state fleet waits for foreign wars (docs/FOREIGN_NATIONS.md).
3. **The three orders — done (2026-11-13).** See the section below.
3b. **The cursus honorum.** Offices gated by age and prior office (quaestor → aedile → praetor → consul in Roman terms;
   here Treasurer → Speaker/Admiral → Consul). Holding each feeds standing and the estates.
4. **Generals' sway — done (2026-11-14).** and 5. **The Caesar — done (2026-11-14).** See docs/CAESAR.md: crews that
   follow the commander who wins with them, sway, triumph and recall by Senate vote, crossing the line, a civil war in
   which the houses declare, and the Republic ended or the general broken. Left: a general who defects with his
   crews. By the owner's rule (docs/PROCESS.md) the Republic stands unless the player ends it: a rival Caesar must be
   extremely able, loved, and have the times, and should succeed about once in ten games or less.

## The three orders — built 2026-11-13

Owner's direction (2026-11-13): model the Republic more closely on the Roman one. There is the Senate, the military
and the commercial class. A family is generally good at one thing, but can be powerful across several. A Crassus
starts from nothing, gets rich, buys his way into the Senate and all but buys a command; that should be rare, and a
command should not simply be for sale, but a house that controls a resource or something strategic should be able to
exert that to gain more, especially with the right connection. A Caesar is born into a good family and distinguishes
himself by arms. Rags to riches and born-to-it should both be ways to play. The Imperium waits.

**Three orders** (`OrderSystem`): the **Senate**, **Arms** and **Commerce**. Every house has a standing of 0 to 100 in
each, reckoned every year from what it holds and has done. Nothing grants it.

| Order | What it is made of |
|---|---|
| The Senate | rank ×6, legitimacy ÷6, influence in the chamber, offices held, leading a party, a name at the bar, an old name, clients |
| Arms | hulls of its own ×4 (and, under a throne, the throne's fleets ×4 for the Emperor's house; 40 at most together), rank in the Navy ×5, victories still talked about, victories abroad, a command of the Reach, veteran crews |
| Commerce | wealth tier ×5, ventures, companies directed, paper on the Exchange, houses in its debt, a cornered good, rank in the Administration, the Reach's purse |

On a house's page (Houses) each standing's tooltip says what it is made of, the parts adding to it, and the one in arms says why it
differs from the Hulls figure: the Reach's fleets a house holds by office are in the hull count but are not its own, and count only
as a command of the Reach; laid-up hulls are its own but out of commission (round 3). On the Senate's Orders tab the line under
each meter names the three greatest parts and sums the rest ("and +11 from 2 more"; one left over is named), so the figures shown
add up to the standing; its tooltip names them all (`OrderSystem.PartsLine`, QA pass).

Standing is **notable** at 20, **great** at 44, **dominant** at 64. A house's **calling** is its strongest order and is
slow to change (another must lead by 8). A house is an **old name** if it held the rank of Prefect or better when the
world began, otherwise a **new name**. A battle won is a point of **glory**, a triumph four; one fades every eight
years. A house that brings up a quarter of the Reach's production of a strategic good has **cornered** it.

**What standing does**

- **Weight in the chamber.** One seat for each step in Arms and in Commerce, and one for every two clients. A great
  general or banker is heard whatever their rank.
- **Four doors to a seat.** (A house that has come in by none of them has no senator's year and no committee: docs/UPSTART.md.) A house may move motions and stand for office by **land** (Prefect or better), **the
  bench** (a head who is a Judge), **the sword** (great in Arms) or **the purse**: a house notable in Commerce
  pays the census 6,000 credits and is enrolled. Every house still votes.
- **Sway.** A house leans toward whoever it depends on: +3 its patron, +2 its client, +2 its creditor, +1 a fellow
  client, +1 the house whose helium-3 its fleets burn, +1 the house whose isotopes its fleets load their torpedoes from
  (2026-11-28), +1 the director of a company it holds a tenth of; four at most. Sway counts for a commission, a
  recognition or a peace for that house, for anything it moves (two at most), and against a censure, embargo or break-up
  aimed at it; and, for the player's house, on every other division the way the player votes (two at most; see "Promises
  in the Senate", the other group). This is how a command is "bought": not with a purchase, with
  the votes of everyone who owes you.
- **The obvious man.** For a commission the chamber leans +1 toward a house great in the post's order and −1 against a
  house of no account in it. A banker with no ships needs a lot of sway to be voted a fleet.
- **Patrons and clients.** A house at least twice as rich may take a needy house as a client by paying its debts and a
  gift. The client costs a hundred credits a year, votes for the patron at an election whatever its party, and leans the
  patron's way. A house may also seek a patron who thinks well of it. A client that outgrows its patron leaves. A
  house keeps one client plus its steps in Commerce and in the Senate.
- **Canvassing.** A thousand credits spent on the voters in a nominee's name is one more vote's weight at the next election,
  five times an election. It may be spent for another house: that is how a Crassus makes a Caesar consul.
- **The first of the name.** A new name in a consul's chair gains five legitimacy, once.

**Three ways up**, each a start in the game:

| Start | Order | The road |
|---|---|---|
| *The New Man* (new) | Commerce | no land, no seat, one trading company and a patron; get rich, enrol by the census, take clients, turn debtors into votes |
| *The Risen Officer* | Arms | no name, a commission; win, be heard by the sword, be voted a command |
| *The Circling Heir*, *The Old Lion*, *The Fallen House* | The Senate | born to a name; rank, office, the consulship |

Stewards do the same: a house of commerce with no seat buys one, a rich house takes a needy house of its own party as
a client about one year in six, and a rich house of the Factors canvasses for its party's nominee.

**Measured** (eight scenarios, sixty years, no player, about 33 houses): 3 to 9 houses great in the Senate and 1 to 3
dominant; 4 to 6 great in Arms and 0 to 2 dominant; 5 to 10 great in Commerce and 0 to 1 dominant; 4 to 6 houses great
in two orders; 0 to 3 in all three. Callings split roughly 10 senatorial, 8 of arms, 15 of commerce. Up to 17 client
ties and up to 12 seats held by the purse in a run. (Measured with great at 40; it is now 44, which trims each count.)

**Not built yet**

- The cursus honorum (stage 3 of the older list below): offices gated by age and prior office.
- Triumphs and recalls voted by the Senate, the general's own army, and the march on the capital (stages 4 and 5).
- Tax-farming and state contracts: the Senate handing commerce its profits.
- An equestrian career of its own. Commerce is measured from ventures and wealth, not from a service ladder.
- Clients as a named body of people. A client is a house.
- The Imperium's version of all this.

## The wars abroad
Stage 3 of the Republic in practice: the Senate makes war on a nation beyond the Reach by motion (`foreign_war`), the
Sword for it and the Factors against; houses send fleets; the house whose fleets win most takes the triumph. See
docs/FOREIGN_NATIONS.md. The general's sway from those triumphs is the Caesar's road (stage 5).

## Not yet
Elections' content (hustings events), the parties' names per culture, and the map presence of foreign wars that make
consular commands matter (docs/FOREIGN_NATIONS.md).

## A pledge of votes, and the nomination inside a bench (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, The Senate, P59 and P87).

**A pledge.** A house that is not standing may pledge its seats to a nominee (`PledgeVotesCommand`,
`ElectionSystem.Pledge`). `Tally` counts them for that nominee ahead of its patron and its bench. The nominee's head
thinks 8 the better of the house; pledging away from its own bench's nominee costs 5 with that nominee; taking a pledge
back costs 10 with the one it was given to. At the count a pledge kept to one who is elected is a favour owed
(`WealthSystem.OweFor`). Only the player's house pledges; other houses vote as they did. (2026-11-28: a house may not stand
while its seats are pledged; a nominee pledged to that is not standing at the count lapses the pledge, with a notice; and a
house that has pledged its seats to the player's, standing, does not stand itself; see "Promises in the Senate".)

**The nomination.** `ElectionSystem.BenchContest`: the player's house, having declared, is its bench's nominee only if
the bench will have it. A leader who stands is the nominee. Otherwise each other member backs whichever of the two its
head thinks the better of (the weightier on a tie), with its seats, and the player's house needs at least as many of
the bench's seats as the member the bench would otherwise put forward. Passed over, it stands alone, as a house on no
bench does. Among other houses a bench still puts forward its weightiest eligible member.

## Asking those above you (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, The Senate, P6, P17 and P54). `AskAbove`: a house asks its patron or
its bench's leader for coin (`CoinOf`: a sixth of the treasury, 1,500 at most, 3,000 kept by), for its backing for consul (a
pledge of its seats, as in the section above), or to move a motion in its own name (`AskToMoveCommand`: the head of
that house proposes it, at that house's cost). Heard at +10 regard; one favour owed at a time (`WealthSystem.OweFor`);
once in two years for each house. Other houses do not ask the player.

## Promises in the Senate (2026-11-27)

The owner: "Make sure the vote promises actually work" (docs/events/votes.md, "Promises"). What the chamber now does with
a promise:

- **An owed vote is a sure vote.** A house that owes the player's house a favour votes for its motions whatever it leans
  (`SenateSystem.Owes`, `WealthSystem.VotesFor`): `Stance`, `Tally`, `Forecast` and the count read it, the whip count shows
  it as declared with the line "votes for it: it owes your house a favour", and a house that owes your house a vote is
  not marked undecided on your motion. The favour is spent at the count only where it changed the vote. Not on a motion
  that strikes at that house; not while the two are at war.
- **A bench follows its leader's own mind**, not a vote the leader cast for a favour it owes (`LeaderStance`), as it does
  not follow a bought one; otherwise the forecast and the count parted on the bench's members.
- **A favour the player owes** is called in at the count of the creditor's next motion that does not strike at the
  player's house, and the notice when it is moved says so, and that a motion struck before the count leaves it waiting.
  A motion moved at the player's asking (`AskToMoveCommand`) is marked `Motion.MovedFor` and does not settle it.
- **A motion struck before its count** (`ElectionSystem.Veto`, or withdrawn for foreign gold) voids a word given on it
  and tells the player a favour owed its mover waits (`DealingsSystem.Struck`).
- **A word given in a report** (*A Vote for a Vote*) is a pledge (`DealingsSystem.GiveWord`), the player's vote declared,
  judged at the count as any pledge is.
- **A vote sold in a report** (the bought group, 2026-11-28: *A Vote for a Vote*'s price, *The Whip*'s purse, *A Bought
  Vote Called In*) is a pledge paid for (`VotePledge.Paid`): declared for the buyer's motion, reminded, judged at its count
  (+3 / -15, eight years), no favour owed when kept. Only someone of a house with a motion the player's vote may be had on
  buys it (`wants_your_vote`, written with the docket: not one that strikes at the player's house, nor one the vote is
  pledged on already), so the whip whips for its own house's motion. A motion taken off the docket with a house that is no
  more voids a word given on it, with a notice (`HouseSystem` calls `DealingsSystem.Struck`).
- **A favour called in is a declared vote** (the pledge group, 2026-11-28), on the house window or on the night before a
  motion against the player's house (*A Motion Against the House*: every house that owes it a favour and can be asked
  declares against it, `DealingsSystem.CallInAgainst`); a debt called in (*The Favor Called*) is paid with the debtor's
  house's vote where a motion needs it (`DealingsSystem.DebtPaid`). The count keeps a declared vote; a whip or a bribe on
  a house declared the player's way is refused, since a lobby strikes the declared vote.
- **A pledge at the consular election** is counted for its nominee, and lapses with a notice if the nominee is not
  standing at the count. A patron or bench leader who has pledged its seats to the player's house, standing, does not
  stand itself, on its own bench or another (`ElectionSystem.Nominees`), so the seats the asking promised are counted
  for the player; before, a patron on another bench that became its bench's weightiest eligible member stood, and kept
  them. The player may not stand while their own seats are pledged.
- **A bribe and a lobby** are what the window says: a purse adds 3 to the house's own lean (not its bench's), a lobby 2,
  and half the leader's lobbying to each member of its bench; a purse that comes out at the count (one in four) strikes the
  vote before the tally and costs the payer 3 legitimacy. Proved through the count in tests/VotePromisesTests.cs.
- **What a consul promises** (the office group, 2026-11-28) is the consul's own, while they sit this term: the consul at
  whose table the player was seen (*The Consul-Elect's Feast*) spares one motion of the player's the veto, read on the
  consul and not on the head of their house; the colleague who divided the consulship's business with the player (*Your
  Colleague, the Consul*) neither vetoes the player's motions nor speaks against them from the chair, until the player
  strikes theirs (-15, told before and after); the other consul courted after a veto (*The Veto Falls*) strikes the next
  motion against the player's house with their own veto. Each is told when kept, and lapses with a notice at the term's
  end, when the consul leaves the chair, or at war (`ElectionSystem.Lapses`). What a rival consul strikes is unchanged:
  what strikes at their house, their bench's leader or their bench's line, and the colleague's report now says so.
- **No election under emergency powers** means none: the magistrates' count waits as the consuls' does, and is held at
  the first session after the powers are laid down (`LadderSystem.Due`, `ladder_election_owed`). The Senate's deference is two
  points of lean toward what the holder moves, and the reports now say it leans, not that it passes.
- **Clients and patrons lean the way you vote** (the bench group, 2026-11-28; `SenateSystem.YourWay`, `OrderSystem.Patronage`). On
  every motion the player's house does not move (sway already leans them toward what it moves, and for or against what is aimed
  at it), the player's client and the player's patron lean two the way the player voted, a fellow client of the patron one, with
  the line "it leans the way you vote" in the whip count. Only a vote the player cast, or gave their word on, is a way to lean;
  at the count the player's house, if the player has not voted, is counted after every other house, so the forecast and the
  count agree. A lean is a lean: a client against the player by more than two votes its own way. At the elections a client
  gives its seats to its patron's nominee or candidate before its bench's, but a house votes for its own first, and the reports
  now say so.
- **The bench remembers, and can be fed** (`FactionSystem.Followed`, `RemembersWhip`, `SessionDone`). A vote against the
  player's bench costs -5 with its leader and -2 affinity at once, and at the next count every house of that bench (its leader
  too, so its members follow what it is for, in the forecast and at the count alike) leans one against each motion the player's
  house moves. A bench the player leads, fed at the house's table or reminded who leads it (*The Leader's Table*), follows the
  player's vote by one more than its discipline at the next count. Each lasts that count and no more.
- **The player's word to the bench's leader** (*The Empty Seat on the Bench*, "it will not happen again"; `VoteMarks.Stand`) is
  judged at the next vote the leader votes in that the player's house neither moves nor is named in: on its feet, kept and said;
  in its seat, what a vote against the bench costs (-5, -2), and the leader does not come to ask again. Reminded when given,
  when a motion it covers is moved, and when the player sits one out; it lapses with a notice when that house no longer leads
  the player's bench.
- **A motion against the player moved by a bench's leader** (`SenateSystem.BenchAgainst`, `faction_against_me`) is one that
  strikes at the player's house and that the count as it stands would carry; the flag is written once the session's motions
  are moved, so *Across the Aisle* comes while the motion is before the Senate (it never came before). The report says each
  house of the bench leans the way its leader votes, two points, and votes the other way only for a reason of its own; finding
  its weakest member (the least weighty house of it that would vote for the motion) declares that house's vote against it.

- **Everyone who depends on you leans the way you vote** (the other group, 2026-11-28; `SenateSystem.YourWay` now reads
  `OrderSystem.Sway`, not only the patronage in it). A house in the player's debt (a bank debt or a house loan), one holding a
  tenth of a company the player's house controls, one whose fleets burn the player's helium-3 or load their torpedoes from its
  isotopes, and one holding a province under it, lean the way the player voted on every division, as a client does: what
  *A Name in Commerce* ("every house that owes it, or holds a tenth or more of a company it controls, leans its way when the
  chamber divides"), *A Quarter of the Reach's Supply* and the loan's line on the house page ("while it owes you it leans your
  way in the chamber") say. At most two, a lean as before. A rare-earth corner sways nobody: rare earths go into a hull once,
  and the report now says so.
- **The lean marks are right when the report comes** (`VoteMarks.Leanings`, called with the docket and again by
  `TurnController.BeginTurn` before the year's reports are chosen): who leans neither way on the player's motion
  (`undecided_on_yours`) and who leans against it (`against_yours`, new). *The Vote Still Undecided* says they lean neither
  way, and *An Old Grudge Against Your Motion* that the rival does lean against it, and a year's turn could have moved either.
  A head's regard of the player's house is the player's own regard (`Economy.HeadOf` is the protagonist for the player's house),
  so the reports that move what the doubter or the rival thinks of "you" move the lean.
- **A round stood** after a motion thrown out (*The Motion Thrown Out*) has every house that voted it down lean one the
  player's way at the count of the player's next motion, within three years (`VoteMarks.RoundLean`), with its line in the
  whip count; then it is spent, or forgotten with a notice.
- **A threatened house stays away last.** The fear of a house that threatened it is the last term of its lean, after gold
  from beyond the Reach, so it never votes against what that house moves (DealingsSystem.ThreatSays).
- **The chancellor asked to be asked** (*The Chancellor's Voice*) brings the next doubtful vote (one on which the house leans
  within one of nothing) to the player at the session that puts it on the docket, with how the house leans, and does not
  declare it; the rest it declares as before (`HouseholdSystem.BringUpstairs`).
- **The closing round** (2026-11-28; docs/events/votes.md, "Promises"): the friend in the chair is told their promise and
  keeps their veto for the player's house (spent first only on a motion against their own house, which ends the promise,
  with a notice); a colleague strikes once a term, the first motion of the player's that strikes at their house, their
  bench's leader or its line; a vote against the bench is remembered until the count of the player's next motion, and the
  leader's table lasts until a session counts something; a repeal word gets a year more for each year the chamber could not
  hear the player's house; only a vote the player cast breaks the whip; the chancellor keeps the player's word to stand.
- **Round 2** (2026-11-28; docs/events/votes.md, "Promises", round 2): *only a vote the player cast is judged*: a house that
  threatened yours (`DealingsSystem.MotionCounted`) and the house you hold a province under (`ProvinceSystem.NoteVotes`, which now
  tells you what it thinks of the vote) read a vote you declared, not your house counted by its lean, as the bench and the patron
  already did. *A vote for a vote is counted first*: at a session that counts both, the motion you gave your word on is counted
  before your own (`SenateSystem.Tick`), so a word broken strikes the vote their house owed before it is given; across a war or
  blood the bargain is void both ways. *Your veto keeps your word*: a consul's veto is refused on a motion your vote is pledged or
  sold for, and on one at whose count a favour you owe its mover is called in (`VetoCommand`). *A word against your bench says so*:
  a word given or sold against the line of your bench's leader, or against your patron's wish, says at once what keeping it costs
  (`VoteMarks.AgainstYourOwn`). *The gates are live*: the marks the reports' bargains read are written again after every command
  of the player's and as the year's reports are chosen (`VoteMarks.Refresh`), so a war, a blood or a favour spent on a window
  closes the report's choice with its true reason.

## The lead of a bench by a contest (2026-11-21)

From the playthroughs (docs/PLAYTHROUGH.md, Medium, The Senate, P9 and P99). `ChallengeLeaderCommand`,
`FactionSystem.Challenge`: a member asks its bench to choose between it and the leader. `LeadCount` divides the bench
as the nomination does: each other member to whichever of the two its head thinks the better of, by seats. Strictly
more than the leader's and the house leads. 2 influence; 15 regard with the old leader if won, 10 if lost; once in
five years. Other houses do not challenge.

## The consul's office (persona playtest, round 2, 2026-12)

"The consulship, the prize of twenty years, is a duty card with three choices." Now it is an office (`ConsulSystem`,
`ConsulPanel.razor`, `tests/R2OfficesDTests.cs`). While the player's house holds a consulship the Senate window has a **Consul**
tab, gathering on one page:

- **The term**: the years left, the colleague with the regard each holds the other in, and whether the year's business is
  divided between you.
- **A motion of your own**, once a year: moved from the chair, it takes no place on the docket and is heard first
  (`Motion.Consular`, `FromChair`, `SenateSystem.Places`). It is written under Senate, Motions as any other.
- **The veto**, once a term, with each motion it could strike and what striking it costs: the head of the house that moved
  it thinks −6 of you (`VetoRegard`); a colleague who divided the business with you thinks the worse by the broken word
  instead (−15, `ElectionSystem.DivisionBroken`). Presiding, you may speak for or against from the chair, as before.
- **Your edicts**, as on Laws, Edicts.
- **The Reach's fleet in a crisis**: while the Reach is in danger (the great war at a stage that allows the powers, or an
  invasion), the consul may take command of the office hulls for the year (`ConsulFleetCommand`). They go back to the Admiral,
  or the chair, when the year is out or the consul leaves the chair (`ConsulSystem.Lapse`). Not in a civil war, where the
  Senate's sword commands them.
- **The emergency's terms**: before the powers are asked for, the consul names them (`EmergencyTermsCommand`). *Short
  terms*: two years, the Admiral keeps the fleet, the Senate keeps its elections and its purse (no levy without a vote), and
  each house leans +2 to grant them. *The custom*: as the powers always were. *Wide terms*: four years, the holder commands
  the office hulls, the Senate keeps nothing but its voice, and each house leans −2. The motion is moved from the same page.
- **The year's charge**, the duty card, as one item of the tab.

Only for the player's house, and only under the Republic.

## The suffect consul (persona playtest, round 2, 2026-12)

"When a consul dies, Rome elected a replacement. Here the chair sat empty for five years, or passed to an heir." An office
is the person's: a consul who dies leaves the chair empty the day they die, and the Senate elects a suffect consul at the
year's end, for the rest of the term (`ElectionSystem.HoldSuffect`). The nominees are found as for the consulship, less the
house in the other chair; the count is small and kept for the year in brief (`CountRecord.Suffect`), and the "since" year is
the year the suffect took the chair. A suffect may not stand at the next count, as a consul elected at the last may not.
While emergency powers run the chair waits for them to be laid down. Not under a throne, where an office passes within the
house as before.
