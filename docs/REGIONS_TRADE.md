# Goods with places

Step 4 of docs/LANDSCAPE.md. Before it, a good had one price from one end of the Reach to the other.

## Prices by region (RegionMarket)

Each region of the Reach has a factor for each good, kept in `GoodState.Local`. It rises where a region needs more than it makes and falls
where it makes more than it needs. It stays between 0.45 and 2.2. Together the factors come to about one, so the Reach's own price keeps its meaning. A house buys and
sells at the price of the region its seat is in.

A region's lanes can be shut: by raiders, by a blockade, by an enemy's fleet at its gates. A region shut in grows dear in what it does not
make, and the reason is said on the Exchange's Regions tab and on the State of the Reach.

## Convoys (ConvoySystem)

A convoy carries up to 20 units from the house's region to another to be sold there, or brings goods bought there home. It
takes a year for every five lanes, four years at most, and the player has three on the lanes at most. It is paid the price where it lands, in the
year it lands, less a fee of 6% and the weight of the lot on a small market.

On the way it can be lost: to raiders or an enemy's fleet standing on its lanes, or to a lawless region. The Regions tab says what stands
in the way before one is sent. The other houses send convoys too, and a fleet of the player's standing on an enemy's lane takes theirs.

## Seeing it

- Exchange, Goods: the price here, with the usual price beside it.
- Exchange, Regions: every region against every good; choose a price to send or fetch.
- The map's Trade mode: tinted by one good at a time, dear or cheap, with the convoys on the lanes.
- The map's Parties mode: whose worlds follow which party.
- The Reach (the State of the Reach): the issue of the year, who is rising and falling and why, and the parties.
