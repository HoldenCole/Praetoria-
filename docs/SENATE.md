# The Senate as a place of action

GDD §6.1 names the Senate as the political pillar's chamber; until this pass it showed standings and offered nothing to
do (GAP §10 item 2). Now houses move **motions**, every house **votes by weight**, and the player **whips**.

## Motions

`content/senate/motions.json` holds the kinds. A house of standing — a baron or better, or a head who is a Judge or
better on the law track — moves one for its influence cost (`ProposeMotionCommand`). One open motion a house, two on the
docket. A motion moved in turn T is voted at the end of turn T+1, so there is always one session to whip.

| motion | target | carries |
|---|---|---|
| Censure | a house | target legitimacy −6 |
| Recognition | a house (yourself allowed) | target legitimacy +6 |
| The Levy | — | every landed house pays 300 credits to the chair; the chair gains 2 legitimacy |
| Relief | a region | lawlessness −15, allegiance +10, prosperity +5 on its worlds; the proposer pays 800 credits (half effect if it cannot) |
| The Peace of the Reach | a house at war | white peace in all its wars |
| Commission | a house and an office | the house's best-qualified member takes the office; the previous holder is relieved; target legitimacy +2, and the office's own +2 when it is granted |
| Embargo | a house | the exchanges close to it for eight turns: no open market, venture credits halved |
| War Beyond the Reach | a nation | the Reach is at war with a nation off the map (docs/FOREIGN_NATIONS.md); houses may send expeditions; one war abroad at a time |
| Act of the Senate | a law of the Senate and an option | the law is so set for the whole Reach (see *Acts* below) |
| Petition of an Estate | brought by an estate, never a house | an Act the estate wants; heard, its regard rises everywhere; refused, it falls and its worlds stir (see *Petitions*) |
| Leave to stand in absence | a house (yourself allowed) | those of the house who command away from the capital may stand at the next election (docs/LADDER.md, "Standing in absence"); a triumph and this may be moved by anyone who has held a magistracy |

The Motions tab says in a line what each kind does if it carries (`CourtProjection.MotionDoes`): first what the vote itself does, as
`SenateSystem.Apply` does it (the consul recalled and the chair left empty, the office given, the law set, the general ordered home),
then its figures (legitimacy, credits, a region's lawlessness). An Act is named by its law and its option, the option set off as a
name: "moves an Act of the Senate on the corn law: corn at a fixed price, throughout the Reach", never "that the corn law be corn at a
fixed price" (`SenateSystem.ActOn`; QA pass), and an option that names the Reach is not said "throughout the Reach" twice.

## Acts: the law of the Reach by motion

Three laws in `content/politics/laws.json` carry scope `senate` and `reach: true` — the Common Law (local courts, the
custom, the Reach's assizes), the Trade Charter (protected markets, the custom, open lanes) and the Levy of the Reach (no
common levy, the custom, the Reach's levy). No house holds that scope; the only way to set one is an **Act** — motion kind
`act` (`law: true`), three influence, naming the law and the option. When it carries, `PolicySystem.Enact` writes it under
the pseudo-house `senate`, every house's `ReachModifier` and estates read it, and the Senate's cooldown (ten turns) keeps
the chamber from hearing that law again at once. Refusals: not a Senate law, the option already in force, the Senate
settled it lately, the law already on the docket.

Rivals lean on an Act by their **estates** (`SenateSystem.ActLean`): the option's opinions against the option in force,
doubled where it pleases an estate hostile to the house or galls one loyal to it, a tenth of the sum clamped to ±3; then
by situation — a house at war wants the common levy, a house with lawless worlds wants the assizes, a house with a navy
wants cheaper fuel, a house of three worlds likes a market it can tax, a house with a restless world fears anything that
adds unrest. Rival proposers move the Act that most pleases an estate hostile to them (`WantedAct`), after relief and
before censure. Flags: `act_open`, `act_passed`, `act_passed:<law>`, `act_failed`; counter `acts_passed`. The Chancery's
"law of the Reach" drawer shows every reach-wide law, who set it and how long before the chamber will hear it again. In
sixty-turn simulations two or three Acts carry a run.

## Petitions: the estates at the Senate's door

An estate hostile (regard −30 or worse) in three houses of the Reach or an eighth of them, whichever is more, brings its own Act
(`SenateSystem.Petition`, run each turn before the rivals propose): the Senate law and option that would most please it
against what is in force (`WantedBy`), as motion kind `petition` with proposer `estate:<id>`, at no cost, one petition on
the docket at a time, and not again from that estate for twelve turns. It is voted like any Act; every house at whose
gate the estate stands leans a point further for it. **Heard**, the law moves and the estate's regard rises ten in every
house of the Reach (the player's through `estate_offset:<id>`). **Refused**, its regard falls six everywhere and every world of every
house it already distrusts gains three unrest. A house that has broken away neither counts toward a petition nor feels the
answer (docs/BREAKAWAY.md). No standing accrues to an estate. Flags `petition_open`,
`petition_open:<estate>`, `petition_carried`, `petition_refused` and the per-estate forms; counters `petitions_heard`,
`petitions_refused`. Three events: *The Petitioners*, *The Petition Heard*, *The Petition Refused*. One to three petitions
a sixty-turn run, mostly the Commons' and the old blood's.

## Weight and the benches

A house's vote weighs its Senate-sphere influence (the chair's two are in it), plus its title rank, plus one if its head
is a Justice or better. Ties fail. Rival houses lean by interest (`SenateSystem.Lean`): a target votes against its own
censure and its friends with it, a house at war with the target votes for; the poor vote down a levy and the chair
votes for it; a region's lords vote for its relief, and the rim is sympathetic; a losing belligerent begs for peace and
the bystanders like it; disposition toward the proposer tilts everything a point; a house leans a point against what a
house of its party's rival moves ("A Senate less unanimous", below); a deterministic jitter breaks the ties. The Senate
screen shows every bench's lean before the vote, and the whip count each reason with what it is worth.

**Whipping** (`LobbyCommand`): one influence leans a house that does not dislike you by two toward your stance; five hundred
credits bribe any house by three. Once per house per motion. **Voting** (`VoteCommand`) is free.

**Votes declared for you.** A house nobody declares for is counted as it leans; one with a chancellor, as the chancellor is
told (as it leans, as its patron votes, or standing aside, which stands the house aside). The chamber shows how each motion
counts the house if it is left alone, and who casts that vote (`SenateSystem.DefaultVote`). The alerts row asks for the head's
own vote only on a motion aimed at the house, one the chancellor brought up, or a close one nobody will declare for it: within
twice the house's weight, or within a tenth of the votes cast (`SenateSystem.CloseRun`; docs/QOL_PLAYTEST.md, item 1).

## Rivals bring their own business

About one turn in three the most influential house with a reason moves: a losing war (peace), an office it has the
rank for that is vacant or held by a house it hates or fights (commission), a title above its legitimacy (recognition), an empty chair's coffers (the levy), a lawless home region (relief), a hated rival (censure, or
embargo if at war with it). The chamber tires of repetition: the same house may not move the same motion against the same
target for ten turns.

## Standing

A carried motion lifts the proposer's standing in the Senate sphere by one (counter `senate_standing:<house>`, read by
`SphereSystem`); a failed one costs one. Standing feeds threat and coalition pressure like any sphere influence.

## For content

Flags: `motion_open`, `motion_against_me` (a censure or embargo of yours is on the docket), `censured`, `recognised`,
`levied`, `embargoed`, `motion_passed_mine`, `motion_failed_mine` (the last five for one turn). Counters:
`motions_proposed`, `motions_passed`, `motions_passed:<house>`, `embargo:<house>` (the turn it lifts), `lobbied`. Six
events ship in `content/events/senate.json`: *The Whip*, *A Motion Against the House*, *The Censure Carries*,
*Recognised*, *The Levy Falls Due*, *The Motion Carried*.

A censure or an embargo carried against your house is also one of the year's cards, whether or not *The Censure Carries*
is drawn: the count, the house that moved it (its head leads the card), who voted with you, and for a censure what it
costs until it lifts (no motion of your own, no standing for consul under the Republic, your own bench keeps its distance,
oratory 2 the less). It closes from the act's own pool, never a law's.

## The offices of the Reach

GDD §8 puts the drama in the gap between office-power and house-power. `content/senate/offices.json` names three offices,
each granted by a **Commission** motion to a house whose member holds the rank on the office's career track:

| office | track · rank | confers |
|---|---|---|
| Admiral of the Reach | military · Lieutenant | command of the **office fleets** (`Fleet.Office`): they sail under the holder's colours and fight its wars, the chair pays their upkeep and the state's bunkers fuel them; +3 Navy influence |
| Treasurer of the Reach | stewardship · Governor | three hundred credits a turn from the chair's coffers; +3 Treasury influence |
| Speaker of the Senate | law · Judge | three more votes of weight, motions cost one influence less; +2 Senate influence |

An office is the state's, not the house's. It is lost when the Senate commissions another (the holder's friends vote
against, a house with its own candidate is jealous, the chair likes a safe pair of hands), when the holder dies without
a kinsman of the rank, when the house falls — and the Admiralty is lost for **treason** the turn the holder's house is at
war with the chair (legitimacy −6, the fleets return to the chair). The Emperor holds every office by the throne. Rivals
move commissions for themselves when an office is vacant or held by a house they hate or fight. The Reach Squadron (three
frigates and a cruiser at the capital) is the office fleet of the fractured stars; the Imperial Home Fleet of the Imperium.
An Admiralty with no office hull left is a command of nothing, so the state builds it again: two years after the last office hull
is lost, the state's yards launch the squadron again at the capital, at readiness 50, under the Admiral's colours, and the holder is
told (`OfficeSystem.Rebuild`, counter `office_fleet_gone`; round 3, the war gamer: "the Admiral of the Reach commands nothing"). The
Service tab lists the squadrons the office commands. Nobody outranks the Admiral of the Reach: the officer's loyalty test ("your
superior asks ...") is not put to the holder.

Flags: `holds_office:<id>`, `office_granted`, `office_lost`, `treason`, `office_vacant:<id>`; counter `offices_granted`.
Five events in `content/events/offices.json`, among them *The Admiral's Temptation* — the design's classic arc: the fleet
is the state's, the guns are in your hand.

## The benches: the parties of the Republic

Since the Republic pass (docs/REPUBLIC.md) the benches are four **parties** seeded from `content/senate/parties.json`
rather than blocs that form from voting records: every house is seated by its laws at the world's creation, rivals
cross the floor every tenth turn when their laws drift, and the player founds the fifth. The affinity, discipline and
whip mechanics below still apply within a party.

## The benches: persistent factions (the mechanics beneath the parties)

Every decided motion leaves an **affinity** between each pair of houses that declared: +1 for voting together, −1 for
voting apart (counter `affinity:<a>|<b>`, clamped −6..12). When a house outside any bench has affinity three or more with
two others also outside one, a **faction** forms around the weightiest of them; a house whose affinity with a leader
reaches three joins (one a bench a turn); a member whose affinity with its leader falls under one breaks with it; a bench
of one dissolves; a dead or fallen leader is replaced by the weightiest member. The chamber names a bench by what it is:
*The Rim Benches*, *The Old Blood*, *The Court Party*, *The Purse-Strings*, *The Peace Benches*, or *The <Leader> Bloc*.

**Discipline.** A member leans two toward its leader's stance on every motion that does not target it or come from it, and
a whip on the leader is half a whip on the bench — so whipping the right house moves five votes. A leader's carried
motions build the bench's **record**; its platform remembers the kinds it stood for and against.

**The player** takes a seat (two influence; the leader's head must not dislike them), leaves (the leader takes it ill:
affinity −2, disposition −5), or founds a bench of their own (two influence, two houses with the affinity). Voting against
your own bench breaks the whip — the same cost — and the bench may drift you out. Flags: `in_faction`, `faction_leader`,
`faction_formed`, `faction_joined`, `faction_dissolved`, `broke_the_whip`, `faction_against_me` (a bench's leader has a
motion on the docket that strikes at your house and that the count as it stands would carry: each house of the bench leans
two its leader's way; written by `SenateSystem.WriteFlags` once the session's motions are moved); counter `factions`. A vote
against your bench is remembered at the next count, when every house of it leans one against your motions; a bench you lead,
fed or whipped at *The Leader's Table*, follows your vote by one more at the next count (docs/REPUBLIC.md, "Promises in the
Senate"). Five events in
`content/events/factions.json`, among them *Across the Aisle*.

## The consulship

Two elected offices (docs/REPUBLIC.md): every tenth turn the parties' weight elects a Senior and a Junior Consul from
their nominees; the player stands with `StandForConsulCommand`. Consuls weigh more, are paid by the chair, move motions
cheaper, and may veto one open motion a term (`VetoCommand`; rivals veto what strikes at them). Flags `election_near`,
`election_held`, `consul_elected`, `consul_lost`, `vetoed_mine`; counters `elections`, `vetoes`, `consul_term:<house>`.

## The Senate's law, enlarged

**The owner asked (2026-11-24):** "Then take a look at laws that are currently in the game and if they do anything and then
more laws that can be done. Executive edits, laws to vote on, local laws, etc." This section is the laws to vote on: ten
more Acts of the Senate, and a chamber that makes law by itself at a rate a player notices. The review of the laws that
were there before is docs/LAWS_REVIEW.md.

### What was built

**Ten more Acts** (`content/politics/laws.json`, the last ten laws, scope `senate`, `reach: true`). Each is a standing law
of the whole Reach with a custom that does nothing and one or two other options. Each option gives something and costs
something, and its estates' opinions are balanced: what one option pleases, it galls about as much elsewhere, so that a
chamber that carries many Acts does not, by that alone, make every estate in the Reach loyal. Every effect is read by a
rule that already existed, for every house, through the Reach's law (`PolicySystem.ReachModifier`, or
`SenateActs.Reach` for the rules that are handed no catalogue of laws), and is listed in `ReachRead.Also`
(`SenateActs.ReadForTheReach`, registered when the assembly loads).

| Act | Option | What it does | Estates who mind | Houses who mind | The bench that wants it | Modelled on |
|---|---|---|---|---|---|---|
| **The Common Law** | Local courts | lawlessness +1 a year in every region | frontier +10, old blood +10, magistrates -10 | | | the manorial and hundred courts |
| | The customary law (default) | as things are | | | | |
| | The Reach's assizes | lawlessness -1 a year, unrest -1 a year | magistrates +15, commons +5, frontier -10, old blood -10 | a house with worlds in a lawless region (40 or more), or a restless world, is for | Optimates | the Assize of Clarendon (1166) and the king's justices in eyre |
| **The Trade Charter** | Protected markets | what every house pays on the exchanges +10%; tolls +100 credits to a lane world | merchants -15, magistrates +5, old blood +5 | a house of three worlds or more is for | Optimates | the Statute of the Staple (1353) |
| | The customary charter (default) | as things are | | | | |
| | Open lanes | the exchanges -10%; ventures pay +10% | merchants +20, frontier +5, magistrates -5 | a house with a navy to fuel is for | Factors | the Carta Mercatoria (1303) |
| **The Arms Market** | Closed (default) | as things are | | | | the Roman ban on selling arms beyond the frontier (Codex 4.41) |
| | A licensed market | isotopes may be bought on the exchanges | officers +10, merchants +10, magistrates -10, commons -5 | | Sword | the licensing of saltpetre and powder under the Tudors |
| **The Exchange Levy** | No levy (default) | as things are | | | Factors | |
| | A light levy | 5% on shares traded | merchants -10, commons +5 | | Populares | the stamp duty on the transfer of shares (1694 onward) |
| | A heavy levy | 15% on shares traded | merchants -25, commons +10, magistrates +5 | | | the same |
| **The Levy of the Reach** | No common levy | manpower -1 a world | commons +10, officers -10 | | Populares | |
| | The customary levy (default) | as things are | | | | |
| | The Reach's levy | manpower +1 a world; unrest +1 a year | officers +15, commons -15 | a house at war is for; one with a restless world against | Sword | the Roman dilectus, the consuls' levy of citizens |
| **The Usury Law** | Freedom of contract (default) | as things are | | | Factors | |
| | No more than twenty in the hundred | no loan above 20 in the hundred: the counting-houses and every bank cut their rate to it and lend less in the same proportion (the counting-houses' 3,000 credits at 30 to a house of one world become 2,000 at 20); no loan's interest passes the cap, so it is rounded down where rounding up would pass it; a house may not lend another above it, and a refused loan names the law | commons +5, frontier +5, merchants -10 | a lender (a bank, or a house another owes) is against, 2; a house in debt or short of coin for, 1 | | the Twelve Tables' cap on interest |
| | No more than ten in the hundred | the same at 10 (those 3,000 credits become 1,000; the stewards' standing loan of 2,000 becomes 1,000, owing 1,200, under the cap of 20, and 500, owing 500, under this) | commons +10, frontier +5, merchants -15 | a lender against, 3; a borrower for, 2 | Populares | the English Act against Usury (1571), ten in the hundred |
| **The Law on Canvassing** | Coin forbidden at elections | no lavish canvass (4,000 credits) may be paid for; a handsome one (1,500) is written on the record as votes bought, and may be charged | old blood +10, magistrates +10, merchants -10, commons -10 | a house with 7,500 credits or more is against, 2; a house with under 2,500, or with an upright head, for | Optimates | the Roman laws on ambitus (the lex Calpurnia, 67 BC); the Corrupt and Illegal Practices Act (1883) |
| | The customary canvass (default) | a lavish canvass is written down, as before | | | | |
| | Money is free | nothing is written down, however lavish | merchants +10, commons +5, old blood -10, magistrates -5 | the rich are for | Factors | |
| **The Law against Forestalling** | A free market (default) | as things are | | | Factors | |
| | The corner's premium capped | a corner adds no more than 20% to a price | commons +5, merchants +5, old blood -10 | whoever holds a third of a good is against, 2; while a corner stands, a house with a navy (which must buy) is for | | the Assize of Bread and Ale, a price set by law |
| | Engrossing forbidden | a house holding half of a good is made to sell down to under a third at the year's reckoning, to the merchants, at what the good is ordinarily worth | commons +10, magistrates +10, merchants -10, old blood -10 | the holder against, 3 | Populares | the statute against forestallers, regrators and engrossers (1552) |
| **The Law of Hired Companies** | Free companies (default) | as things are | | | Sword | the condotta of the Italian cities |
| | Licensed companies | a fleet hired out costs its house 300 credits, paid to the chair where another house holds the capital, and 1 legitimacy where it costs 3 | magistrates +5, merchants +5, officers -10 | a house with a fleet out on hire is against, 2; the chair, which is paid, for | Factors | the Foreign Enlistment Act (1819), service abroad by licence |
| | Hired companies forbidden | no fleet may be hired out; companies on hire come home at the year's reckoning; lawlessness -1 a year | magistrates +10, merchants +5, commons +5, officers -15, frontier -10 | a house with a fleet on hire against, 3; a house that has hired one against, 2; a house at war with one that has, for, 2 | Optimates | the Statute of Liveries (1468) against private retinues |
| **The Corn Law** | No dole (default) | as things are | | | Optimates, Factors | |
| | Corn at a fixed price | every house pays 100 credits a world a year; unrest -1 a year on every world | commons +10, merchants -5, old blood -5 | a house pays it on every world (half a point a world against, at most 3); a house with a world at unrest 40 or more is for, 2 | Populares | the lex frumentaria of Gaius Gracchus (123 BC) |
| | The free dole | 200 credits a world a year; unrest -2 | commons +15, merchants -10, old blood -10, magistrates -5 | the same, twice | | the free corn of Clodius (58 BC) |
| **The Land Law** | The great estates confirmed | prosperity on every world settles 4 higher; its people grow 1 less a year | old blood +15, merchants +5, commons -15, officers -5 | a house with two worlds at prosperity 60 or more is for | Optimates | the great estates (latifundia) the Gracchi meant to break |
| | The customary holdings (default) | as things are | | | | |
| | Land for settlers and veterans | the people grow 1 more a year; prosperity settles 4 lower | commons +10, officers +5, frontier +5, old blood -15, merchants -5 | a house with a world on the rim is for | Populares | the lex Sempronia agraria of Tiberius Gracchus (133 BC) |
| **The Law of Service** | Short service | the fleets' keep -25% for every house; crews recover readiness 2 a year slower (the fleets of the Reach, not the raiders' or the nations') | commons +10, merchants +5, officers -15 | a house of four hulls or more at peace is for | Populares, Factors | the citizen levy before Marius |
| | The customary term (default) | as things are | | | | |
| | Long service | the keep +25%; readiness 3 a year faster | officers +15, commons -10, merchants -5 | a house at war is for, 2; a large fleet at peace, or a house short of coin, against | Sword | the fixed terms of Augustus (13 BC) |
| **The Navigation Act** | Free dealing between houses (default) | as things are | | | Populares | |
| | A levy on private sales | the chair takes 10 in the hundred of every lot one house sells another, to the single credit, out of the seller's pay | magistrates +5, merchants +5, old blood -10, frontier -5 | a house that has traded with another these three years against, 1; the chair for, 2 | Optimates | the customs on alien merchants' goods |
| | The staple | no house sells another a lot out of its store, and no new standing deal is struck; tolls +100 credits a lane world | merchants +15, magistrates +5, old blood -15, frontier -10 | a trading house against, 2; a house with lane worlds for | Factors | the Navigation Act (1651) and the Ordinance of the Staple (1353) |
| **The Law of the Years** | The years relaxed | every office of the ladder, and the consulship, may be stood for five years younger (never under 18) | officers +10, commons +5, old blood -10, magistrates -10 | a house with someone it would let stand, for an office of the ladder or for consul, is for, a point each, at most 2 | Sword | the waivers the Senate gave Scipio and Pompey |
| | The customary years (default) | as things are | | | | |
| | The years enforced | five years older | old blood +10, magistrates +5, officers -10, commons -5 | a house with someone it would make wait is against | Optimates | the lex Villia annalis (180 BC) |
| **The Citizenship of the Reach** | Citizens of the old worlds only | every region's allegiance settles 8 lower | old blood +10, commons +5, frontier -15 | the chair against, 2; a house that has left the capital's order for | Optimates | the Senate's refusal of the Italians before the Social War |
| | The customary citizenship (default) | as things are | | | | |
| | Citizenship for the whole Reach | every region settles 8 higher | frontier +15, old blood -15, commons -5 | the chair for, 2; a house whose worlds lie where allegiance is under 45 for, 1 | Populares | the lex Julia (90 BC) and the Constitutio Antoniniana (AD 212) |

Where the effect is read, for every house of the Reach: `Lending.Lenders`, the stewards' standing loan in `TakeLoanCommand` and
`DealingsSystem.LendRefusal` (usury); `LadderSystem.CampaignRefusal` and what `LadderSystem.Campaign` and the other houses'
canvasses write on the record (canvassing); `CornerSystem.Reckon` and `CornerSystem.Held` (forestalling);
`MercenarySystem.Refusal`, `Hire` and `Tick` (hired companies); the per-world line of `Economy.Compute` and its unrest causes
(the Corn Law); `Economy.ProsperityWhy` and the yearly growth in `Economy.Accrue` (the Land Law); `FleetSystem.Upkeep` and
`FleetSystem.Tick` (service, for the fleets of the Reach and not the raiders' or the nations'); `HouseTradeSystem.WontTrade`, `Trades` and the sale itself (the Navigation Act), and the tolls in
`Economy.Compute`; `LadderSystem.Bar` and `OfficeSystem.Candidate` (the years); `RegionSystem.AllegianceTarget` (citizenship).

**A house that has broken away is bound by none of them** (2026-11-26, the owner: "If something breaks away then they're
bound by only their laws"). What an Act does to a house falls on the houses of the Reach only, and a rule between two houses
binds the one that is of the Reach: the lender under the Usury Law, the seller under the Navigation Act's levy, either party
under its staple, the holder of a corner, the house that hires its fleet out. A house of the Reach leans on an Act only for
what it would do, so a corner held by a house that has broken away, or a company hired from one, is no cause in it. The
estates' petitions count the houses of the Reach, and the answer falls on them alone. The offices, the Senate's procedure, the
exchanges' licence, the Exchange's levy and the regions stay as they are (docs/BREAKAWAY.md, "A house that has broken away
is bound only by its own laws").

**The chamber legislates** (`SenateActs.Legislate`, called once a year at the end of `SenateSystem.Tick`). Before, an Act
was moved only as one of the reasons the busiest house in the Senate might have in one year in three, after a war, an
office, a title, the chair's purse and a lawless region; and only when it pleased an estate already hostile to that house.
Over two games of thirty years seven were moved. Now, every year in which nothing at all is before the Senate (so that a
place is always left for the player's own motion), and no Act is on the docket:

1. a house that a law of the Reach in force hurts, by what it does to that house (a lender under a cap, a house with a
   fleet on hire under a licence, a house paying the dole on many worlds), moves its **repeal**, back to the custom, if it
   counts at least 60 for every 100 against;
2. else the **benches** are asked in turn, a different one first each year: each moves the Act of its platform that it
   wants most of those it counts it can carry, at least 80 for every 100 against (the better placed of two it wants as much;
   "A Senate less unanimous", below). It counts as the Senate screen's own forecast does. A bench the player leads moves
   nothing of itself.

The vote is a year later, and the leans move in the meantime. Each Act has a place on the platform of the bench that wants
it (`content/senate/parties.json`, the table above); where two benches want different options, an Act carried by one can be
carried back by the other once the six years of its settling are out and the benches' weight has changed. The player is
told when an Act is moved that would touch the house, with what it would do in figures.

**How a house leans on an Act** follows from what the Act does to that house (`SenateActs.Interest`, added to
`SenateSystem.ActLean`), besides what its estates and its bench make of it: the "houses who mind" column above. The roll
call names the cause: "it lends, and a cap on usury cuts what it earns".

**What the player sees.** The Senate's Act picker lists the fifteen Acts grouped by their category, and against each option
says, after what it does, what it would do to the player's own house in figures (`SenateActs.ToHouse`): "To your house:
your house would pay 500 credits a year, 100 credits for each of its 5 worlds; unrest on each of your 5 worlds would move 1
a year lower." An Act on the docket says the same on its card: the counting-houses' terms as the House screen gives them, and
everyone of the house the Law of the Years would let stand sooner, or make wait, for the ladder and for consul. The House screen's
standing loan, the Ladder panel and the consular election show the loan and the ages as the law in force leaves them. The Laws window's table of the law of the Reach is grouped
by category. Every new effect has plain words wherever an effect is shown (`SenateActs.Words`).

### The numbers

Measured with `LAWS_USE=1 dotnet run --project src/Tools -- laws --seeds 2`: two games of thirty years of the Old Lion,
a player who does nothing. Before is the working branch as it stood before this work, measured with the same probe.

| | Before | After |
|---|---|---|
| Acts of the Senate in the game | 5 | 15 |
| Acts and petitions moved | 7 | 48 |
| of which a bench moved for its platform (`SenateActs.Legislate`) | none: there was no such thing | 21 |
| of which a house the law in force hurt moved as a repeal | none | 6 |
| of which petitions of an estate | 0 | 11 |
| of which moved as the busiest house's business of the year (`WantedAct`, as before) | 7 | 10 |
| of all these, moved back to the custom | 0 | 9 |
| Carried | 6 | 34 |
| Lost | 0 | 12 |
| Years in which an Act was moved | 7 of 60 | 44 of 60 |
| Motions of every kind decided | 38 | 70 |
| Moved by bench | Populares 6, Optimates 1 | Optimates 16, Populares 11, Factors 9, Sword 1; the estates 11 |

`dotnet run --project src/Tools -- econ --seeds 2`, the middle house's treasury at year 30, money standard, no salaries:
2,110 credits before, 2,370 after; over four games (`--seeds 4`) 2,187 before and 2,515 after. With salaries paid the rise
is larger: standard salaries 1,654 to 2,684 over four games, light 2,094 to 3,440; Generous 7,771 to 11,775. The cause is the
estates, not the Acts' own effects (with every new Act's effects set to nothing the treasury still rose): an Act's estates'
opinions weigh on every house's estates alike, and in these games the Optimates carried most of their platform, so that by
year 20 the Reach's law gave the magistrates +35 to +50 and they were loyal in 17 to 30 houses, which pays each of them 100
credits a world and two of prosperity a year; the officers, galled by the same laws, were hostile in up to 23. Which estate
the law of the Reach makes loyal now follows which bench carries the chamber. This is for the owner (below).

### What I chose

- The ten Acts, their options, effects and estates' opinions as in the table; every option's opinions sum to nothing or
  less. A first version had options that pleased more than they galled, and the chamber carrying a dozen of them made the
  magistrates and the merchants loyal in every house: the money table's middle treasury rose from 2,110 to 3,550 credits.
- The new Acts are settled for six years once carried (the five older ones keep ten), and cost three influence to move.
- Usury: caps of 20 and 10 in the hundred; a lender's limit is cut in the proportion of the cap to its rate, in steps of 500
  credits and never below 500. Loans already made keep their rate. Under a cap the interest of a loan is rounded down to the
  hundred where rounding up would pass the cap, so that no loan costs more than it: 500 lent at 10 owe 500. Where contract is
  free it is rounded up, as before.
- Canvassing: the strict law forbids a lavish canvass and writes a handsome one down; money free writes nothing down.
- Forestalling: the premium capped at 20%; under the ban the holder may keep a third of all there is less one, and is paid
  the lower of the price and what the good is ordinarily worth.
- Hired companies: a licence of 300 credits to the chair, asked only where another house holds the capital, and 1 legitimacy for hiring out instead of 3; the ban also takes
  1 a year from every region's lawlessness.
- The Corn Law: 100 credits a world and unrest -1, or 200 and -2. The Land Law: prosperity 2 (it settles 4 higher or
  lower in the reckoning, which doubles a law's prosperity) against 1 a year of people's growth. Service: 25% of the keep
  against 2 or 3 of readiness a year, for the fleets of the Reach only. The Navigation Act: a levy of 10 in the hundred of a
  lot, taken to the single credit (20 credits of a sale of 200), none on the chair's own sales and none while no house holds the capital; the staple adds 100 credits a toll. The years: 5, never under 18. Citizenship: 8 on where every
  region's allegiance settles. Citizenship moves where allegiance settles rather than the existing `allegiance_drift`:
  a drift of a point a year is pulled back by the drift toward where a region settles, so it moves the settled allegiance
  by that point only.
- How a house leans for what an Act does to it: the weights in the "houses who mind" column; a world restless at unrest
  40, rich at prosperity 60; a large fleet four hulls; allegiance thin under 45; a rich house 7,500 credits (five handsome
  canvasses), a poor one under 2,500.
- The chamber: only when nothing is before the Senate; a bench moves at 80 for each 100 against, a hurt house at 60; a
  house is hurt at 2 of interest; the benches are asked in turn.

### What is not built

- Other houses do not hire their fleets out (only the player does), so the Law of Hired Companies touches other houses as
  employers and enemies of the player's companies, by the licences paid to the chair, and by the lawlessness of the ban.
- The Navigation Act's levy falls on lots sold out of a store, not on the deliveries of standing deals; the staple lets a
  deal already struck run out its term.
- No events were written for the new Acts. They are moved, voted and carried as the five older ones are, with the same
  flags (`act_open`, `act_passed:<law>`) for content to read.
- A bench does not whip or lobby for its own Act, and nobody pays to have one moved: a bench that counts short waits.

### For the owner

1. **The estates follow the chamber.** With fifteen Acts, the opinions of what the Senate has carried can push an estate
   past +30 or under -30 in every house at once, and the estates' loyal and hostile effects are not of the same worth: a
   loyal magistracy pays 100 credits a world, a loyal commons calms and fills the worlds. Should the Reach's law count for
   less in what an estate thinks of a house than the house's own laws do (half, say), so that a house is judged first by
   what it does itself?

## A Senate less unanimous

Built 2026-12-05 for the reader of science fiction's S5: "107–0, 133–0, 139–0 is not a Senate; the political novel lives in the 70–70." A third of the
motions the chamber decided were carried or thrown out with nobody on the other side, and more than half of the Acts. Two things
made it so: every bench had learned to stand for Acts (its platform remembers the kinds it voted for, and Acts mostly carry, so
every bench leaned a point for every Act, and its members followed); and a bench moved the Act of its platform best placed to
carry, which is the one nobody minds. The houses now vote by interest:

- **Each party has a rival** (`content/senate/parties.json`, `"rival"`): the Optimates and the Populares, the Sword and the
  Factors. A house leans a point against what a house of its party's rival moves (`SenateSystem.RivalBench`), and its bench
  follows its leader, so a rival leader turned against a motion turns the bench. Not on a motion aimed at the house (it has its
  own reasons then), not on a petition for a rank (a judgment of one house, as the platform already treats it), and not on the
  generals' triumph, recall and leave to stand in absence, or a reconquest, whose own leans hold each party's line already
  (`SenateSystem.PartyLineKinds`).
- **An Act is judged by its law.** A bench's record on Acts at large no longer leans it for every Act
  (`SenateSystem.PlatformLean`), nor is it written; the party's line on the law itself (two points for, two against undoing it),
  the house's estates and what the Act does to it decide.
- **An estate's petition** has the bench that courts the estate: a house whose party courts it leans two points to hear it, every
  other house one, for a refusal costs every house the estate's regard (`SenateSystem.PetitionBench`).
- **A bench moves the Act it wants most** of those it counts it can carry (`SenateActs.Legislate`): what the Act does for the
  mover's own estates and purse first, how well placed it is second.

Each is a line of the whip count, in the chamber's words ("it sits with The Populares, and House Aurelian sits with The
Optimates, their rivals"), and the forecast and the count read the same leans, so the promises of docs/events/votes.md hold: the
promise tests pass unchanged.

### The numbers

The senate probe (`dotnet run --project src/Tools -c Release -- senate --scenario all --seeds 3 --years 30`) plays every start
a player may choose with a passive player and counts every motion decided by its minority. Before and after, 8 starts, 3 seeds,
30 years each:

| | before | after |
|---|---|---|
| motions decided | 727 | 722 |
| carried | 585 (80 in 100) | 529 (73 in 100) |
| unanimous (nobody against) | 33 in 100 | 9 in 100 |
| near-unanimous (the minority under a tenth of the votes cast, unanimous included) | 48 in 100 | 22 in 100 |
| a real opposition (a quarter or more of the votes cast) | 35 in 100 | 58 in 100 |
| houses on the losing side, on average | 5.1 | 8.2 |
| Acts: carried, unanimous, near-unanimous | 93, 56, 66 in 100 | 77, 12, 22 in 100 |
| commissions: carried, near-unanimous | 100, 89 in 100 | 93, 50 in 100 |
| leave to stand in absence: carried | 59 in 100 | 63 in 100 |
| petitions for a rank: carried | 64 in 100 | 72 in 100 |

So a minority of votes are near-unanimous and most have a real opposition, as asked. Fewer Acts carry (77 in 100, from 93), and the
estates' petitions are often refused now (2 of 8), where every bench's habit of voting for Acts carried them before.

### What I chose

- The pairs of rivals, and that the rivalry is a point (two would turn most benches against most business).
- That a petition for a rank and the generals' motions are left out of it.
- That a bench's record on Acts at large is dropped rather than weighed less: it said nothing about the Act in hand.
- That every house leans a point to hear a petition, and the courting bench two.
- That a bench moves what it wants most, not what is safest.

### What is not built

- Commissions are still half near-unanimous: an office for a house of the right order is seldom contested, and the rivalry is
  often outweighed by the order's point and the chair's.
- A bench does not whip against its rival's motion, and the rivalry does not change with the years (the parties keep their rivals
  whatever their weight).
- The player's own bench founded in the game has no rival, and no other bench takes it for one.

## The chamber as the persona playtest asked for it (round 1)

Built 2026-12-06 for the persona playtest, round 1, area C (the Senate and the ranks). Each is a rule with its test in
`tests/R1PoliticsCTests.cs`, and its figure is said with its sum wherever the player decides.

- **The party line reads a law as a line** (`SenateSystem.PartyLine`): an Act that makes the law what the bench lists is three for
  (`PartyLawLean`, above any one interest of a house's own), one that undoes it or moves it further away three against, and a step
  toward it that does not reach it two for. A member whose head thinks −10 or worse of the leader's follows the leader's stance by
  one, not by the whole of it (`FactionSystem.DisciplineOf`), so a bench can divide. Over 8 starts, 2 games of 20 years: 231 benches
  on a law their party lists, 1 against its own line by most of its seats.
- **A peace laid on a house's own war** is judged by that war (`SenateSystem.PeaceOnOwnWar`): a house that smells victory leans
  three against, one losing it three for, one whose war goes neither way one for.
- **The lean in parts** (`Presentation.LeanParts`): every reason a house leans as it does, the bench, the leader's stance, the purse,
  a speech, each with its figure; the parts add up to the lean.
- **The roll call** (`Motion.Seats`, `Motion.Marks`, `CourtProjection.RollOf`): every count keeps each house's seats and vote, and for
  your house what lay behind it (a word kept or broken, your whip, a bought vote, a favour, a vote for a vote). A veto keeps the count
  as it stood and the motion's words (`ElectionSystem.Veto`).
- **The bench's nomination, house by house** (`ElectionSystem.BenchBackers`): each member, its seats and why it backs you or your
  rival; what changed since the year opened is said ("House X came over to you with 4 seats").
- **The Peace of the Reach** (`Systems/ReachPeace.cs`): a peace the Senate carries between two houses stands five years. A war
  declared inside them is written on the courts' record against the head of the house that declared it (`broke_peace`), and any
  house may charge it before a praetor; a consul is charged once out of the chair. **Recall the Consul** (`recall_consul`) may be
  moved against a consul who made war on a house of the Senate since taking the chair; carried, the chair falls empty until the
  next election. A bench that values peace leans to censure such a house.
- **A speech** (`Systems/Speeches.cs`, `SpeakCommand`): once a year on a motion, for 1 influence, your oratory against the best
  speaker on the other side; a lead turns the houses that waver (against by one, or abstaining) one your way, a lead of four two,
  and a great speech gives 1 legitimacy. The forecast before and after is shown before you speak. The speech is said in the speaker's
  own words (round 3: "'Rise to speak' produced no speech, not one line"), from a pool by what the motion is and the side
  (`Speeches.WordsFor`): a rank for a house, the first rung apart, a blow at a house, a war, a peace, a grant of power, a law. The
  alert and the chronicle quote it ("“No house in this chamber is first,” you told the chamber."), and the year's card quotes the same.
- **A vote on the first rung** (round 3): a petition to raise another house to the first rung (First Citizen under the Republic),
  carried or thrown out, on which your house voted or spoke, is a card of the year (`YearMoments.GreatVote`, 83): "The Republic
  holds", the count, and your part in it in a sentence: how you voted and against whom, the margin, your speech in your own words,
  and what it turned.
- **A vote for a vote** (`DealingsSystem.TradeVotes`): your vote for a house's motion for its vote for yours, two words judged at
  each count; the house takes it if its head thinks no ill of you and it leans no more than three against your motion. Break yours
  and its word goes with it.
- **Loyalty to the bench** (`FactionSystem.Loyalty`): 50 of 100 at first, five more for each vote with the leader at a count, ten
  less for each against; each ten from 50 counts one with the members when the bench chooses between you and its leader. A bench's
  **two wings** are its members by the courted estate that thinks the better of each (`FactionSystem.Wings`).
- **A ruined leader** (no world, no province, no hull) gives the lead of a bench that has a member of substance to the weightiest.
- **The great war's meter** is on the chamber's header: how near, out of 100, what pushes it this year, and where it will stand at
  the year's end (`GreatCrisisSystem.NearnessSays`, `NearnessNext`). A great war may test the Republic (or the throne); it never ends it.
  Each of this year's pressures says what it adds at the year's end ("worlds have been taken by force (+2)"), the year's sum shared out
  by points so the parts add up to it (`GreatCrisisSystem.ThisYear`, `Apportion`). The clock keeps a book by source, as the ledger
  keeps credits (the persona loop, round 3): what each kind of trouble has added since the clock last stood at nothing, and what the
  quiet years took off, "Of its 44: what is wrong with the Reach +28; wars between houses +22; quiet years, easing it back −6"
  (`ClockBook`, `ClockBookSays`; counters `great_clock_by:<source>`, cleared with the clock). The lines add up to the clock; what none
  accounts for (a save from before the book) is "Earlier, not recorded". The Breakaway panel's meter says the same.
- **Fear of you** is itemised the same way (`SphereSystem.ThreatParts`, `ThreatBook`, `ThreatBookSays`): each estate where the house's
  weight is past an even share (the estates reckoned to a fraction and rounded together, then shared out whole so the lines add up),
  the worlds beyond the first (5 each), the worlds taken by force in the Reach (10 each), the capital (5), and a rising broken by force
  (3, until the next count). The book is kept with the figure at the year's count (`threat_by:<source>`), so the tooltip's lines always
  add up to the figure the header shows.
- **The commerce standing** shown is the one the year's count set, which the census and the aims read; what the house would count
  now is said beside it (`OrderSystem.StandingSays`).

Records on the world for the year in brief: `consul_recalled:<house>`, `reach_peace_broken:<house>` (and the flag
`reach_peace_broken_on_me`), `bench_lead_lost:<bench>`, `speeches`, `vote_trades`, and the deeds `broke_peace` on the courts'
record.

## The chamber as the persona playtest asked for it (round 2)

Built 2026-12-06 for the persona playtest, round 2, area C (the Senate and its votes). Each rule has its test in
`tests/R2SenateCTests.cs`, named by its item (C-01 to C-29).

- **The count is the forecast** (`SenateSystem.Count.cs`): a vote the head declared stands whatever moves in the year (a client
  taken, a report answered, another house's whip or purse); every house not declared is counted at once, as the forecast reads it,
  so the order the houses are taken in moves nothing. A member follows its leader only where its own reasons, its bench's platform
  counted, are within one of nought; a leader who leans the way you vote moves its own seats, not its bench. A count further than
  twenty from the year's forecast names who moved and why. Over the soak (8 starts): 568 of 680 counts within ten of the forecast
  under the round-1 model, 596 of 675 under this one.
- **Houses keep account** (`KeepAccount`): the house whose petition for a rank you vote down, a client whose motion you fail, the
  house a censure you vote for names, each thinks the worse of you, with the deed in its book; a house that judges the vote by
  another rule already (patron, leader, overlord, a word, a favour, a threat) does not judge it twice.
- **A censure weighs** (`CensureDoes`): carried, the house moves no motion and may not stand for consul for three years, its head
  speaks two worse in the chamber, and its own bench keeps its distance from what it asks. A house whose head does not think −20 or
  worse of the house named leans one against censuring it when its head is of great merit (45 or more: docs/LADDER.md, "Merit, and the
  abler candidate").
- **The leader's tools** (`SenateSystem.Bench.cs`, on the Chamber for the leader of a bench): **set the bench's line** on a motion
  (1 influence): a member within two of nought votes it (a line holds one harder than a lean, `LineHold`); the rest are named with
  their reason before it is set. A member that votes against the line is marked; one marked twice in five years may be **expelled**
  (2 influence): its head thinks 20 the worse of you, the others of the bench 2 the better or, where they broke it too, the worse.
  **Name the bench's nominee** for consul among its houses: each weightier house passed over thinks 4 the worse of you; the
  election puts the one named forward while it may stand, for one election.
- **A committee's chair** (`CommitteeAct`), once a year, on a motion in the committee's field, for 1 influence: **hold it over**
  (as the Speaker's hold: voted next year, once per motion, its mover minds) or **bring it on first** (counted before the others, so
  what it carries and the regard it moves are in force when the next is counted).
- **The embargo** (`EmbargoStops`, one list the chamber and the Exchange both read): what it stops and what it leaves, said before
  it is voted. **Lifting of an Embargo** (`lift_embargo`) may be moved by any house, the one under it included; **buy it off**: the
  house that moved the embargo takes a price (from the years left, its head's regard and its purse) and moves the lifting itself.
- **Seats that change** (`SenateSystem.Seats.cs`): every house's seats and their parts are kept as each year opens; the year in brief
  says, under The Senate, each change in your seats and in the chamber's size with its cause ("Your house sits 9 now, from 13:
  lowered to Prefect (−1)"), and the seats figure keeps the last change.

Records on the world: `counts_forecast_made`, `counts_within_ten`, `declared_votes_kept`, `motions_withdrawn`, `censured_until:<house>`,
`line_broke_last:<house>`, `line_broke_prev:<house>`, the flags `bench_nominee:<bench>:<house>` and `embargo_by:<house>:<mover>`,
`committee_chair_acts`, `embargoes_lifted`, `embargoes_bought_off`, and the facts `senate_seats_open`, `senate_seats_last`,
`senate_seats_change`.

## The chamber as the persona playtest asked for it (round 3)

Built 2026-12-11 for the persona playtest, round 3 (the Senate, votes, the courts and the opposition). Each rule has its test in
`tests/R3SenateCourtsTests.cs`.

- **A censure is a full stop** (`SenateSystem.MayPropose`, `CensureBars`): a house under the Senate's censure moves no motion until it
  runs out, whoever would move it for it and whatever it is (a censure, a leave, a triumph, a charge, a petition, a repeal). The
  player's own refusal says so in so many words ("your house is under the Senate's censure until year 9, and moves no motion until
  then"). The world keeps `censured_moved`, bumped if a censured house ever gets a motion onto the docket; the soak expects nought.
- **The middle-game docket** (`SenateSystem.TakesAPlace`, `FullSays`): a house's petition for its own rank takes no place on the docket
  and waits for none: the chamber hears it apart from its business, as it hears a consul's own motion. A full docket says when its
  first place opens ("the first place opens at the end of year 12"). The leader of a bench is given no precedence: its motion waits
  for a place as any house's does, and the wait is said.
- **A whip that may not hold is said before the count** (`SoftWhips`, `SoftWhipsSays`): on the motion card, each house you whipped,
  not declared, whose lean after the whip is one or less your way, or the other way already, with the seats that ride on it (a
  leader's bench too). The Whip button's figure and its words are one reckoning (`WhipSays`): the swing, the lean before and after,
  whether the vote turns or the bench moves without it.
- **Whether a whip held is read from the roll** (`YearInBrief.WhipHeld`): the house voted the whip's way (turned, or of its own
  accord); or it was marked turned and stood aside rather than vote against (held as far as it would go); or the whip on a leader did
  not turn the leader but turned its bench. Only a house that voted the other way, or stood aside where it would have anyway, "did not
  hold".
- **A motion that would put your house out of an office says so in red** on the docket (`TakesOfficeSays`): a commission of another
  house to an office yours holds, a recall of your consul; and it is an alert. When it carries, or when a court bars the holder, the
  office lost is a line in the year's brief (`OfficeSystem.LostSays`).
- **One line for one house depended on**: a house that moves a motion naming itself is one house to depend on, said once with both
  parts summed ("it depends on House Voss (+4)"), not twice.
- **Ask the leader to move it** shows both forecasts, before you ask: moved in your name, and moved by the house above in its own
  (`AskForecastsSays`), on the button, its question and beside it.
- **Smaller truths**: a suffect election to one empty chair says one is chosen (`Consulship.Chances`); a censure's ground
  names the ill will and says nothing of a count it may not have ("and means the chamber to hear it", not "has the votes to say so"); a house
  fallen since a roll was called is named as a house there ("House Kessler", not "kessler"); a house that votes against a motion aimed
  at itself defies nobody, its province lord included (`ProvinceSystem.NoteVotes`); a scheme found names whose legitimacy the exposing
  costs and the regard it costs you, and says "spy on your house", "it was you they dug into".
- **The commission composer** offers no house an office it holds already, and a house nobody of which could take the office is said
  so ("no one could take it", "holds it already") and put last, with no forecast. A commission of a house to one office does not bar
  a commission of the same house to another: it is another motion. The count for asking the bench to choose its leader is in the
  button's words whether or not the house has the influence to ask. A vote for a vote kept on your side is not "done both ways"
  while the other house's word on your motion waits for its count: the brief says when that half is kept or broken.
- **Slights from real events** (`RegardDeeds.Fits`): a slight, in the rival's own words, is chosen only from what could have happened
  (laughing at a speech, or talking over one in the chamber, only if a speech was made there in the last two years; word of debts
  only if the house owes; bought seats only if it bought them), and the same slight is not dealt to the same person twice in three
  years, by anybody, while another fits. "Counts your slights against him" is said only of slights you dealt him; the slights he dealt you, kept in his own book under
  the same cause, are said as his ("has slighted you ten times, and thinks the less of you for each"). A client does not needle its
  patron. Nobody in exile needles anybody, nor is needled (`NeedleRivalCommand`, `ChargeSystem.Abroad`; round 4, the politician, W28:
  slights from one who had fled the Reach). Kin slight kin only as kin may, and close kin not at all (docs/LIFE.md).

## The chamber after the playtest of 2026-12

- **A count that moved at the session says why.** The forecast is opened with the year; a presiding consul who speaks
  from the chair at the session, after the screen's last forecast, can still turn cold members to abstain. Where the
  count differs from where the session opened, the brief says it ("it had stood at 70 to 85: the presiding consul spoke
  against it from the chair"), whether or not the year's forecast was opened that year (`SenateSystem.SessionMoved`).
  The chair's speech is logged when the player's house has declared on the motion, as when it moved it.
- **Whether the player's vote decides it** is read with every other house counted as the session would count it: the
  houses that follow a declared vote (its dependents) and the bench that follows its leader are counted with it
  (`SenateSystem.Decides`). "Your vote may decide it" was said of a motion the house's dependents alone would carry.
- **A count not held under emergency powers is said in its year**: "No magistrates are elected this year: no election
  is held while X holds emergency powers, and the count is held at the first session after they are laid down."
- **A consul strikes only what would carry** (docs/REPUBLIC.md): a motion already failing as the benches lean is let fail.
- **A crisis that broke out in the year** is in the year's brief, with who set it going, and where to read it.

## The chamber as the persona playtest asked for it (round 4)

Built 2026-12-15 for the persona playtest, round 4, area F (the chamber). Each rule has its test in `tests/R4ChamberFTests.cs`.

- **The chair's word to come is in the forecast** (`LadderSystem.PlanChair`, `ChairSide`, `ChairSays`): the presiding consul of
  another house speaks at the count by the rule the chair has always kept (`docs/LADDER.md`, "The chair"), and that speech was the
  largest thing the forecast left out. The plan is now made before the count, every lean on the motion reckons it ("the chair will
  speak against it at the count"), and the motion says it: who will speak, which way, and what it is worth. A Speaker who will hold a
  motion over is said on it too. A count that moved at the session names the chair only where its word was not foreseen
  (`SessionMoved`, above). A consul strikes only what would carry (above), and the chair's word is in that count: a presiding
  consul whose own speech will sink a motion aimed at their house keeps the veto, and the motion fails at the count as forecast. Over 15 years of whipping (New Man, seed 15) 0 of 26 counts are more than ten from the last
  forecast. What the forecast cannot know is said on the motion (`AheadSays`): an act counted before it at the year's end
  (`CountOrder`) changes a law if it carries, and a lean that turns on that law moves with it.
- **Your vote before you cast it** (`IfYouVoteSays`, `CountIf`): while your vote is undeclared and your chancellor would declare it,
  the forecast counts it as the chancellor will, and the motion says who follows your vote (your bench, which you lead; your clients
  and patron) with their seats, and the count each way: for, against, standing aside. Casting your vote no longer moves the figure
  without a word.
- **A purse or a whip says what it buys** (`BribeSays`, `WhipSays`, `Besides`): a purse is worth 3 to a house's own lean and a whip its
  weight, and where the lean moves less (a house afraid of another, `DealingsSystem.CowedLean`; a member that follows its leader
  instead) the button says so, with the reason. A purse or whip that would change nothing is refused, greyed, with that reason
  (`BribeIdle`, `WhipIdle`); one that moves the lean but not the count is asked to be confirmed. The paid list counts a house paid to
  vote one way only while it does. The notice names the motion ("the levy moved by House Voss").
- **The whip roll** names its motion, keeps its order while you work in a year, and opens only on the motion in hand.
- **The whip's story** (`YearInBrief`): a bench that followed the whip only as far as standing aside is said so, not "came your way";
  a house that moved against the whip is said to have been held back by it; a house that followed a whipped leader says so.
- **A second censure** (`AgainSays`): a censure of a house under one already says on the motion what it does: nothing the first does
  not bar; carried, it runs the censure on from its count, and costs the house its legitimacy again. Another house moves no censure of
  a house of its own bench, nor of one under censure already (`MayCensure`; round 4, politician W22).
- **The consulship's bars, each by its cause** (`ElectionWatches`): under the Senate's censure until a year; elected at the count of a
  year, and barred until the count after the next. "Held the consulship at the last count" was said of a house never consul (I32).
- **Which count standing is for** (`StandAsk.WhichCount`): while a chair waits for a suffect, standing for consul stands the house at
  the suffect count at this year's end and, not seated there, at the consuls' count; the button and its confirm say both (C17).
- **The dead sit nowhere** (`LadderSystem.Deaths`, `Holders`): a magistrate who dies gives up the seat the day of it (B1). An office
  empty by a death says whose and when (`OfficeSystem.FellSays`: "vacant since year 3, when Ulric Ferro of House Ferro, who held it,
  died"; I7).
- **One war, one cause** (`MomentWords.WarWhy`, `PeaceBrokenWhy`): the moment of a war declared on your house gives the cause the
  declaration gave, as the report did, and a peace broken the cause the breach was made for (W15). A regard note of a threat says whose
  threat it was: one the player defied (`DealingsSystem.DefiedDetail`) or one at a client (`ClientDetail`), not "you threatened" (W8).
- **A motion of yours held over is told** (the war-gamer's playtest, W9): the Speaker's hold says who held it, that it aims at the
  Speaker's house or bench leader, and the year it is voted (`LadderSystem.HeldUntil`); a Speaker of another house who gives yours no
  day in the Senate says so, with what waits and until when.
- **A committee says whose motions it leans on** (W22): its houses lean the player's way on its business when the player's house moves
  it (`CommitteeLean`); on a motion another house moves, a recall or censure of the player's among them, they vote as they would, and
  the Duties panel says so. The figure kept as the year opens (`OpenYear`) counts the chair's word to come, like the forecast.
- **The upright carry no purse** (W24): *The Whip* is never offered by a member who is Honorable or Just, the heads `BribeRefused`
  says "would not take it".

## The coalition votes (2026-12-16)

The persona playtest, round 5 (the Paradox veteran and the political player): a coalition "formed" against the leading house and did
nothing in the chamber; emergency powers carried 236 to 4 while it stood; "Master the Senate" was won in the third year. Now
(`Coalition`, src/Core/Systems/Coalition.cs):

- **When it votes.** SphereSystem keeps the coalition pressure: one a year while the player's house is over-mighty (threat at
  `CoalitionThreshold`), less one a year while it is not, and the flag `coalition_forming`. The coalition votes once the pressure
  reaches `VotesAt` (3): a house over-mighty from its first year has two years before it does.
- **Who is of it.** Every house of the Reach other than the player's whose head is alive and thinks less than `FriendAt` (20) of the
  player, and which does not depend on the player's house (no client, debtor, shareholder or other sway: `OrderSystem.Sway` 0).
- **How it leans.** −`Against` (2) on what the player's house moves, or asks for itself; −`AgainstPowers` (3) on emergency powers or
  powers for life for the player's house; +`Against` on a censure, embargo or other strike at the player's house moved by another.
  The term sits in `RawLean`, next to the holder's lean, so the forecast counts it as the count does, a bench led by a coalition house
  follows its leader's lean, and each house says it among its reasons: "it stands with the coalition against your house".
- **Not led.** A house of the coalition on a bench the player leads does not follow the player's vote, on any motion (the persona,
  round 5: "my word swung 250 of 280 seats"); it votes its own reasons.
- **Seen.** After a count about the player's house in which two or more of its houses voted its way, the player is told: "The
  coalition against your house voted as one: House A, House B and House C, 61 seats against."
- **Master the Senate takes years.** Its top rung is leading one's bench *once one has been consul or Speaker*
  (`AmbitionSystem.Mastered`); the old lion leads his bench, but has not been consul, and the card says "Stand for consul".

Tests: tests/CoalitionTests.cs.

