# A council that works together, or does not

Built 2026-12-29 (idea 8 of `IDEAS_FROM_OTHER_GAMES.md`). Code: `CabinetSystem`. Seen: House, Council, "Who works with whom".

Every two people who hold posts are weighed against each other, and the reasons are listed:

| Reason | Counts |
|---|---|
| Friends (regard 40 or more), or they get on (15 or more) | +2, +1 |
| They cannot stand each other (−40 or less), or bad blood (−15 or less) | −2, −1 |
| Tempers that oppose each other | −1 each |
| A temper they share | +1 |
| Steward and marshal: one treasury | −1 |
| Spymaster and envoy: one reads the other's letters | −1 |
| Chancellor and advocate; spymaster and marshal; envoy and chancellor | +1 |

At +2 or better they **help** each other, at −1 or worse they **hinder**. Each such pair moves both of them one step at their post, up
to two either way (`CabinetSystem.Craft`), and the steward, marshal, spymaster and envoy do their year's work at that. Two who help
like each other 3 more a year, and two who hinder 3 less, so a council left alone gets better or worse by itself.

Every four years at the most, the worst pair is brought to the head. Sit them down together (1 influence, 25 between them), keep them
apart (no help and no harm for 5 years), or side with one (15 and −20, and the other gives way). A word holds 5 years. The first time that
three pairs help each other the clerk comes to say that nobody needs a clerk.
