# Praetoria — Art Direction for the browser client

Written after looking at the reference games directly (Steam screenshots of Star Dynasties, Stellaris and Endless
Space 2, 2026-11-07) and at what the owner asked for: a space-opera grand-strategy look, not a visual novel, not a
college project. Everything in `src/Web` is held to this document.

**Since 2026-11-27 the visual system is [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md)** ("Imperial brass", chosen by three judges from three
competing designs; the mockups are in [docs/ui/](ui/)). It replaces this document's chrome, palette, register, shell, portrait and
event-window rules, each marked below where it begins; the rest of this document (what the references do, the map, the rule for
pictures of things, the art pipeline) still stands. In short: one metal, brass, everywhere, in every era and register; brushed
steel at the screen's edges and a leather body inside one chamfered brass frame for every window; a painting at the head of
every window; people as painted faces on portrait plates; Grenze for titles, Alegreya for reading, Alegreya Sans for figures and
controls (Cormorant is gone); gold means yours and red means danger, so no rival house wears either; every size in rem.

## What the references actually do

**Star Dynasties** (the closest cousin). Portraits are painted, semi-realistic busts in uniform collars, set on a plate
with a diagonal house-colour stripe; they are the UI's main currency and appear everywhere (council rows, assignment
lists, map pins, event cards). The galaxy map is a web of thin lanes over a soft nebula; territory is drawn as bold
polygons with diagonal hatching in house colours; systems carry small icon stacks. Chrome is dark teal glass with
angled corners and an ornamental header strip. Events are illustrated with painted scenes. Its "throne room" is a
painted backdrop, not a 3D room. Reviews praise the tooltips and dislike the small fonts and the clash of UI colour
with the fiction — so: legible type, and chrome that belongs to the fiction.

**Stellaris**. The galaxy is the game: a dark field, a hyperlane web in hairlines, territory as soft translucent
fields with glowing borders, nebulae as soft coloured clouds, suns as glowing points, fleets as small glyphs.
Panels are dark green-black glass with thin bright edges and hexagonal cut-outs; the planet view pairs a painted
vista of the world with a lit 3D sphere. Everything sits on the map; windows float over it.

**Endless Space 2**. Cinematic: volumetric nebulae, strong rim light, lens flares, ships with engine trails. Beyond
our means in fidelity, right in mood: space is luminous, not black.

## Praetoria's direction

> **Replaced (2026-11-27).** Rule 4 ("chrome is dark glass with light edges", Cormorant for prose) is replaced by the brass, steel and leather of VISUAL_SYSTEM.md 2 and the three faces of 2.3; rules 2 and 3 (the 3D office, code-drawn busts) by its section 9 and 4.15. The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

An **imperial console**: the player is a noble at a desk in a station or palace, and every screen is a lit
instrument or a lit room. Deep space is always present behind the glass. House colour is a material (banners,
plates, borders), not a label.

1. **The galaxy is rendered, not drawn.** WebGL (Three.js): a layered nebula field in shader noise, thousands of
   stars with bloom, suns as glowing cores with flares coloured by class, hyperlanes as hairlines that brighten
   near your worlds and burn red along fronts, territory as a soft translucent influence field with glowing
   borders (Stellaris) in house colour, planets as lit spheres when close, fleets as glyphs with engine glow, siege
   rings and bloc rings as light. Camera tilts slightly; pan and zoom; labels float in a CSS layer.
2. **The office is a lit 3D set.** A room with real materials and lights: dark metal floor with reflections, a tall
   viewport onto the seat's world (a shaded planet, stars, a passing hull), a holographic star table projecting the
   Reach, banners with the house sigil, emissive strips, haze and bloom. Visitors stand as framed portrait plates
   in the room; the player sits at the desk. Furnishing changes materials and props, never flat colours alone.
3. **Portraits are busts, not avatars.** Rendered 3D busts (parametric head, hair, uniform collar in house colour,
   studio lighting, slight stylisation to avoid the uncanny), on a plate with the house's diagonal stripe, greying
   and lined with age, stable per character. No cartoons, no photographs.
4. **Chrome is dark glass with light edges.** Near-black blue glass, hairline edges in brass (our identity) rather
   than teal, chamfered corners, a thin ornamental header rule, corner brackets; type: Cinzel for titles, Cormorant
   for prose, Plex Sans for readouts; large enough to read at 1080p (14–15px body).
5. **Windows float over the world.** Event windows, planet cards and house sheets are panels over the rendered
   scene, never a page of cards. Information density like Stellaris; one summary line before every detail.
6. **Nothing stock, nothing Earth.** No photographs of Earth landscapes. Vistas, when used, are rendered or painted
   in-fiction (shader skies, silhouetted cities) and belong to the planet class.

## What this rules out
Flat CSS boxes standing in for furniture; cartoon avatars; photographs; Earth skylines; a feed of cards as the main
screen; decorative elements that carry no information.

## Verification
Every pass is screenshotted through the headless browser (WebGL via SwiftShader) and judged against this document
before it is committed.


## The map, second look (2026-11-08)

Reference pass against Star Dynasties and Stellaris galaxy screens (Steam store captures):

- **Lanes are hairlines.** In both games a lane is a thin, faint, non-glowing line; the eye reads the web as texture,
  not as drawing. Fronts and the player's reach may carry colour, but thinly.
- **You see a corner, not the galaxy.** The default view holds a dozen to twenty systems around your own seat and the
  map runs off every edge; you pan to see the rest, and a minimap in a corner shows the whole with the viewport drawn
  on it. Fitting the whole galaxy on screen is a mode you choose, not the default.
- **Systems are small.** A bright dot or a small star, the name beneath, one or two small glyphs. Halos and rings mark
  selection, the capital, trouble — not every system.
- **Territory is quiet, and it is everywhere.** Star Dynasties partitions the whole map: every point belongs to the nearest
  system's territory, borders are crisp polygons in the holder's colour, fills are dark tints, a contested or special
  area gets a diagonal hatch. No bubbles around systems. The border carries the information; the fill is a hint.
- **Few things glow.** Suns, a selected system, a fleet in motion. Everything else sits back.

## The role register

> **Replaced (2026-11-27).** A register now changes accents only: the rail's active glow and strip, the kicker's colour and the rail's order (VISUAL_SYSTEM.md 3.3), never the metal, the faces, the corners or the frames; the era no longer changes the metal either. `app.css` holds one block per register, setting `--reg` and `--reg-strip`. The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

The GDD's second reactive register (after the era): the same screens, chrome and emphasis by the protagonist's career
track, changing at succession. `RoleTheme` (Core/Presentation) maps the track to a register id — `military`,
`stewardship`, `law`, or `none` — and the shell carries it as `data-role` beside `data-era`. Everything else reads
that: the stylesheet's three register blocks (variables, header faces, frame treatment, rail stripe, kicker colour),
the rail order (`RoleTheme.Priority`), the desk's advisor order, the briefing kicker (DISPATCH · LEDGER · THE COURT),
the Office set's dressing (`opts.role` in office.js: signal lamp, hull and chart tube; ledgers, balance and abacus;
gavel, codex and robe stand) and the landing screen after the seat passes. The era's gold overrides the register's
variables under the Imperium, so a proclamation still transforms the whole look.

## Sets and dashboards (2026-11-09)

The owner's direction: the Office and the Galaxy map keep their lit sets; every other screen is an information
surface — a dashboard with its own graphic, dense, unique, and useful. The register still applies (era and role), the
palette and type do not change, but the three-dimensional stage is gone from those screens.

| screen | the graphic | what it answers |
|---|---|---|
| Senate | a hemicycle of every seat, coloured by house, grouped by bench, rimmed by its lean on the watched resolution | who sits where, how the vote falls, whom to whip |
| House | a signed bar chart of the ledger, resource tiles with the forecast, world cards with gauges | where the coin comes from, what each world is doing |
| Chancery | an estates board with regard bars, bands and the target tick; a law grid with the option in force | who is angry, what would warm them, what each law costs |
| Command Deck | the war plot — systems, lanes, fronts, supply, the campaign's object, fleets as reported — and navy bars | where the war is, whether the fleet can fight there |
| Houses | a sortable standings table with bars for worlds, hulls and seats | who outranks whom and by how much |
| Line | the family tree by generation with the wed beside | who follows, who is lost |
| You | a skills radar, the career ladder, bonds as centred disposition bars | what the character can do and who feels what |
| Worlds | a world board by region with loyalty and prosperity bars, riches and deposits | where the land is and what it bears |
| Chronicle | a timeline strip of every turn, brass for the notable, red for war, a star for a seat passing | the shape of the run |
| Academy | the cohort by skill, your standing against the centre line | where the cadet stands |

Shared classes: `.dash`, `.dash-head` (title and stat strip), `.dash-grid` (per-screen columns), `.dash-side`,
`.standings`, `.gauge`, `.mbar`, `.seat-card`. SVG graphics are drawn in the component from the projection; no JS set
is created for these screens, and portraits paint themselves.

## The palette (2026-11-09)

> **Replaced (2026-11-27).** The house list is VISUAL_SYSTEM.md 2.2: the player's house is gold (`Palette.Player`, #D4A23E) unless they choose another in the creator; the twenty-four rival colours hold no gold, amber, yellow, orange, alarm red or ivory, and `Palette.RivalAllowed` with tests/PaletteTests.cs keeps any colour added later to that rule. The Ardent Concord is #9E3350 and the Vashti Khanates #7E9C6A. Regions and parties are unchanged. The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

The owner's direction: the colours of parties, regions and planets must be bright enough to read and different enough
not to be confused — red, blue, yellow, green and silver first. `Presentation.Palette` holds the one palette:

- **Houses**: twenty-four bright colours ordered so consecutive picks differ in hue (red, blue, yellow, green, silver,
  orange, violet, cyan, magenta, lime, gold, teal, coral, cobalt, ivory, lilac, chartreuse, amber, aqua, hot pink,
  firebrick, dodger, canary, jade). Assigned at world creation, the protagonist's house first and the rest by id, so a
  scenario's hand-picked accents are replaced; a house born in play takes the first colour no living house wears.
  Raiders keep their dark red.
- **Regions**: twelve soft-bright tints by position in the galaxy file, mixed with the ring tint on the map; no longer
  the dominant house's colour, so a region reads as a place rather than as whoever holds most of it.
- **Parties**: the benches take the first ten house colours in the order they form (`Faction.Accent`).
- **Planet classes**: terran green over blue sea, ocean blue, arid gold, forge red, frozen white, gas tan-striped,
  belt slate, barren silver — the same colours in the SVG dots, the sprites and the Office's window planet.

## The shell, the windows and the art (2026-11-19)

The owner, on seeing portraits drawn in code and the dashboards as they stood: *"It's bad. … Needs to look 10x better.
Also, going to need to de-AI the UI because the amount of cards and side paneling is too much. Look at popular grand
strategy games to redesign the UI."* And before it: *"I want everything to look like a game you got right off Steam."*
That is the bar. This section replaces "Sets and dashboards" above where the two disagree.

### What the genre does (researched 2026-11-19)

Every game looked at — Crusader Kings III, Stellaris, Victoria 3, Hearts of Iron IV, Europa Universalis IV, Imperator,
Old World — is **map-first**: the map fills the screen, the chrome sits at its edges, and one window opens over it,
docked to a side. Inside a window nothing is a card. CK3's realm, court and council windows are tabbed lists of rows,
each with a portrait or a shield and a few figures. Stellaris shows a resource as an icon, a stock and a monthly
change; the breakdown is in the tooltip. Victoria 3's diaries put ornament "around the borders and corners" only,
warn against "too many detailed patterns", add illustration to "menus that are very text heavy", and name nested
tooltips as what lets a window stay sparse. CK3's character window is a large portrait with spouse and heir beside
it, a row of trait icons, a row of skills as icon and number, then tabs of portraits; its designer's stated problem
was "Wait, who is this guy?". Event windows are a painting, the people involved, prose, and stacked full-width
choices. Civilization VII is the warning: reviewers called its menus "drab grey slabs" once the thematic art was
gone. Star Dynasties is a second: reviewers found its simple portraits made people hard to remember.

### What made ours look machine-made, and what replaces it

| the tell | the replacement |
|---|---|
| a page of bordered, rounded cards; cards inside cards | one window; sections split by a ruled small-caps header; entries divided by a hairline |
| a grid of stat tiles under every heading | one strip of figures: a label and a number, hairlines between, the explanation in the tooltip |
| pills and chips for every word | plain words; italics for a trait; a bevelled plate only for something you can press |
| a muted subtitle under each heading | the heading alone |
| a side rail, a content column and a side panel | the map, one docked window, and an outliner that floats on the map |
| rounded corners, soft glows, glass | square corners, one metal, one drop shadow, a tiled grain |
| a centred box for an event | a painting across the top, the title over its foot, large portraits, serif prose, stacked choices |
| faces drawn by code | painted portraits (below) |

### The shell

> **Replaced (2026-11-27).** The shell is VISUAL_SYSTEM.md 3: a brushed-steel bar on a brass trim, a rail of grouped sockets with the house's standard at its foot, alert badges, toasts, an outliner of head strips and a framed console with the End Year medallion. The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

- **The map is the screen.** It is always mounted and fills the window. Escape, or closing a window, returns to it.
- **Top bar**: your portrait in a brass frame with the house's shield on its corner (it opens your profile), the
  house and its rank, then stocks as icon, number and yearly change, the three strategic goods, the turn's pools,
  and the era and year.
- **Left**: one column of icons. Each opens **one window docked beside it**, over the map: 700px, or 1080px for a
  chamber, a table or a market. The window has a metal title bar and a close button; its body scrolls as one page.
- **Right**: the outliner, on the map, with no column behind it: reports as rows, alerts, the council, fleets,
  holdings. It hides on a narrow screen.
- **Territory is drawn by zoom, as Crusader Kings III does it** (the owner, 2026-11-20: "The map and highlighting looks
  bulky. Lets do the ck3 method that shows specific highlighting on certain levels depending on zoom"). Three
  drawings of the same cells, cross-faded by the camera's distance. **From far off, the realms**: the Reach as one
  wash of marble, each nation beyond it as one in its own colour, a state that has left as one, with the realms'
  names and nothing else. **In the middle distance, the houses**: each holder's worlds run together in its colour,
  a thin line where two holders meet, a hairline at a region's edge, and the regions' names. **Close to, the
  systems**: a faint tint and a fine line round each cell, so the stars and worlds are what is looked at. Lines
  are thin and fills are light; a system nobody holds is a pale ring.
- **Nothing on the map is written over anything else** (the owner, 2026-11-20: "overlapping words and things on the
  map"). A name that would sit on another name, or under the bar, a window, the outliner, the legend or the minimap,
  is not shown; a region's name looks for room near its centre, clear of the stars if it can, and is left out if
  there is none. From far off the regions' names are placed first; close to, the systems', yours before others'.
  The legend is one line until the pointer is on it.
- **Picking a world or a fleet** on the map opens the map's own window in the same dock; the regions list is a
  button among the map tools.
- **Bottom right**: the minimap and the end of the turn.
- A portrait anywhere opens that person's **profile**.

### Portraits

> **Replaced (2026-11-27).** A portrait is now one plate at every size (VISUAL_SYSTEM.md 4.15, `Portrait.razor`): a backdrop tinted by the house colour, the painting, a vignette, a house band at the foot and a brass frame by size; no circles and no thin coloured rings. The code-drawn busts go with the Office (section 9). The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

> **The painted faces are gone (2026-12-22).** The owner did not like the AI-made faces, compared four looks and chose the modelled one ("Def
> modeled"). The pictures are now made by `tools/art/heads/`, as "The modelled heads" below says. Since 2026-12-24
> they are put together from parts ("People in parts" below); what is said here of the library's size, the workshop's choices and a painting's faults is history.

- A person is one **identity** — a face, a colouring, a way of dressing — painted at **five ages** from the same
  seed: child, youth, adult, older, elder. The game gives each character an identity by a hash of their id, among
  those of their sex (and of the Reach, or of a nation beyond it), unless the rules of "Who wears which face" below give
  them another, and shows the picture for their age, so a face grows old with its owner. Old World ships four
  portraits a character switched by age; this is that.
- **A house has an ancestry, and its people are painted from it** (the owner, 2026-11-20: "certain houses will
  have certain genetics ... the portraits match with what you would imagine the house to look like. Wouldn't make
  sense to have a mix of different kinds of ethnicities in a house. Unless they were brought into the house").
  `content/ancestries/ancestries.json` lists them (Mediterranean, Northern, Levantine, African, East Asian, South
  Asian, and the Steppe beyond the Reach: words kept for the ids and the painter's tags only; the game shows each by
  the ship its people came into the Reach on, Constant, Lodestar, Tally, Keel, Assay, Wayfarer and Outrider, as
  docs/LORE.md, "The Landing", has it), names which house and which nation is which, and gives the share of the
  unnamed houses that falls to each. Every painted face is tagged with one. `Lineage` decides who is what: someone
  with a parent on record takes after the father or the mother, by the dice of their own id; someone with none
  takes the ancestry of the house they were born to, so **whoever marries in keeps their own face** and the
  children of a mixed marriage take after one side or the other. Nothing is stored but a house's own choice.
- **The library** is 79 faces and 385 pictures: six men and six women of each ancestry of the Reach (five
  Northern women), four and four of the Steppe, each at every age it was painted at (the Steppe has no children
  painted, and two faces lost their child's picture to the audit below). A face whose first throw came out wrong (a
  gilt picture frame painted into the picture was the usual fault) was thrown again from another seed.
- **Ageing.** A face is painted five times from one seed: as a child of about nine, at seventeen, grown (35), in
  middle age (55) and in old age (78). The game shows the one for the person's age (`FaceCast.Band`): none under 3;
  the child from 3 to 12; youth to 17 for a woman and to 19 for a man; grown to 45; middle age to 61; old age after.
  The young women were painted younger than the young men (they look 13 to 16, the young men 15 to 19), so a woman
  is shown grown from 18: a wife of 19 is no longer painted as a girl. The person stays recognisable; they are not
  swapped for someone else. Where a face was not painted at an age (a child of mr05 or of fr08), that age is shown by
  another face of the same pool, never the player's; where no face of the pool was (a child of the Steppe), and for an
  infant, the plate draws a stand-in.
- **A woman's middle age, painted again (2026-12-06).** A player of the persona loop's round 2 saw Marcella Severin "a young woman
  on the war card and an old one on the peace card ... forty years in three", at 58 and three years on. The choice was right (one function,
  `FaceCast.Band`, the same on every card); the paintings were not: asked for "a 55 year old middle-aged woman", the model painted
  women of about thirty, so a woman went from thirty to white-haired at 62. A woman's middle age is now painted from her own old age,
  image to image at half strength ("a 56 year old woman, middle-aged, grey-streaked hair, a few lines at the eyes";
  the painter's `age` command): the face, the dress and the brooch hold, the hair is grey-streaked, and she looks fifty-five. The first
  pictures are kept beside them in the work directory (`<name>_older.first.png`). All thirty-nine women's faces were painted so; the
  men's middle age was right and is kept.
- **An infant** (under three) has no painted face: the youngest painted is a child of about nine, and no picture is
  better than a wrong one. The plate draws a babe in swaddling instead, in the same dark, featureless style as every
  stand-in (`js/portrait.js`): a hooded bundle, the face an opening onto the house's colour, the wrapping crossed over
  it, a rim of light along the hood; grey with the ribbon when the babe is dead. It is on the parts sheet (`?parts`),
  on the family tree and large on the card for a birth.
- **Your own look.** In the workshop's Face tab you choose the ancestry of your house, then a face among those
  painted for it and your sex, and you are shown that face at every age it was painted at before you begin. A face is
  a choice among painted ones, not a set of sliders: each further thing to choose (hair, a beard, a scar) would
  multiply the library, or wants a model that paints on request. The face you choose is written down with the saga
  and kept off everyone else (below), the brothers, sisters and children the workshop shows beside it included.
- Small portraits (72px and under) are the same picture drawn in to the face.
- The house's colour is the frame. Rank, office and mood are not in the picture. The profile says what someone is.
- Where no painted face fits (an infant, a child of a pool with no child painted, or the library failed to load), the
  canvas painter (`js/portrait.js`) draws the stand-in: the swaddled babe, or the head and shoulders as one dark shape
  on the house's colour, smaller for a child.
- The pictures were **AI-generated** (none are now: the last, those of buildings, were replaced on 2026-12-23). Steam's content survey asks a store page to say so, and purely AI-made images
  are not copyrightable in the United States; the code, the writing and the selection are.

What would be better, and what it costs (researched the same day): a hosted image model with reference-image
editing (OpenAI's image models, Google's, or FLUX) holds one face across five ages far better than a shared seed
does, can dress the same person for each career, and paints at a higher finish. A library of about 100 identities at
five ages with career outfits is roughly 2,000 to 2,800 calls, **$40 to $140**; with event paintings and
experiment, **$100 to $300** in all. It needs an API key from the owner. Commissioned portraits run $35 to $180 each
before commercial rights, so the same library by hand is $17,000 and up. For UI art: game-icons.net (CC BY 3.0,
about 4,000 SVG icons, needs a credits screen), Kenney's CC0 frame kits, ambientCG and Poly Haven textures (CC0).

#### The modelled heads (2026-12-22)

The owner: "I don't like the AI generated characters", and pointed at First Citizen, whose people are modelled heads in layers. The same way
of working is now here (`tools/art/heads/`): MakeHuman's CC0 head, a set of face genes for each identity, seven ancestries, hair, beards and
dress grown and cut in code, lit and drawn by Blender. No image model is used. Four looks were put side by side (painted, engraved, carved in
stone, modelled); the owner chose **modelled**, then asked for them larger and prettier.

- **One set of genes is aged from nine to seventy-six**, so a face keeps its nose for life.
- **The head is cut out** (the picture has no wall): the plate puts a wall in the house's colour behind it, lit from the same side as the face.
- **760 pixels square**, so the largest plate (220 by 274) stays sharp on a dense screen.
- **The light** is a warm key from the left, a cool fill and a rim; a dark face is given a more open exposure, as a painter would.
- **Dress** is the Reach's coat: a standing collar bound at its edge, a piped seam closing off the middle, with a cloak or a drape for those who
  wear one. Girls and young women have five ways of wearing their hair; grown women may wear pearls or silver.
- **No face lacks an age.** Ten children the painted library lacked (the Steppe's eight, mr05 and fr08) are made, so no child over three is a
  silhouette: 79 faces, 395 pictures. fr04 stays out, so that a face chosen by its number is still that face.
- Nothing is laid over a face for the years between two ages: each picture is right for its band.

#### The modelled scenes and rooms (2026-12-22)

The owner: "Yes go, replace the event scenes and rooms next". The forty scenes and the Office's four rooms are now built in code and lit by
Blender (`tools/art/sets/`), in one look with the faces. No image model is used. The pictures keep their names, so nothing in the game that
chooses one has changed.

- **People stand in them**: petitioners before the house's head, three judges over one accused, the clerks at a count, a family at table. They
  are MakeHuman's body, posed, in the Reach's coat, gown or cloak.
- **Fifty-one now (2026-12-24).** Five were built for the openings (`first-chair`, `petition`, `coin-piles`, `cold-hall`, `night-door`), so no
  opening borrows a picture the game shows again later; and six for the evenings two people spend together (`garden-fountain`, `moth-room`,
  `rain-window`, `two-chairs`, `city-roof`, `theatre-box`), because a buyer met one dark colonnade three times in two years under words about a
  fountain. Those six have nobody in them: two chairs, a coat on a bench, two glasses on a wall.
- **One Reach**: the same square piers with a seam of steel, the same banners, ships and spired capital from picture to picture.
- **A subject at about two fifths of the height**, since a window's header shows only a strip there.
- **Larger**: 1600 by 734 (the title 2240 by 1028), so a full-screen card is sharp.
- **The air is laid on after** (`finish.py`): haze by distance, glow round lights, a light brush and grain.
- **The rooms know where their things are**: `scenes.py --plan` works out the floor, desk, window and lamps from the model and writes them beside
  the picture; the Office reads them, so nothing is measured by eye.

#### The modelled buildings (2026-12-23)

The owner: "Replace the buildings". The 120 pictures of what can be built (`img/works`) were the last ones made by an image model. They are now
modelled too (`tools/art/sets/works.py`), and the old script is gone.

- **One bold subject each.** The game shows them small, so the thing fills the frame: a headframe, a row of furnaces, a ring round a world.
- **No two share a picture.** Seven had been copies of another (the House Bank of the Mint, the Trade Hub of the Caravanserai and so on).
- **The light says where it is**: dusk for industry, day for farms and schools, storm for forts, stars for whatever is in orbit.
- **Shown larger** in the build list, at 3 to 2, which is their own shape.
- The Retreat, the Singing Hall and the Comet Watch have pictures of their own in place of the stand-ins of 2026-12-05.

#### People in parts (2026-12-24)

The owner set our people beside Star Dynasties', whose creator puts a person together from pieces, and asked for the same way of working in the game's own
look: "Build the full creator". A person is no longer a picture. They are **a face, hair, brows, a beard, clothes and jewels, drawn apart and put together in the
browser** (`js/people.js`) from what the rules say of them (`Looks` in Core).

- **42 faces**, three of each sex for each of the seven ancestries (one fine-boned, one sharp, one full), each at five ages and in four bearings: calm, stern, warm
  and proud (a child is calm or warm).
- **One skull for each sex, and one for children.** A face differs only inside the oval of eyes, nose and mouth, so hair, a beard or a collar drawn once sits
  right on every face at every age. That is what makes parts possible, and it is why the faces share an outline.
- **Colour is laid on last.** Hair, brows, beards and cloth are drawn in code colours under white light, and dyed as they are put together: nine hair colours
  and the grey that comes with age, eight skins, eight eyes, and **cloth in the colour of the house**.
- **Clothes say what someone is** (`Looks.Clothes`): the Navy's uniform with a bar at the collar for each step of rank and armour from the rank of Admiral, the Courts'
  robe, the Administration's coat and then its mantle, the cloak and chain of a head of house, the Steppe's furs. This ends the rule that rank and office are
  not in the picture.
- **Relatives share features.** A child has the eyes and the hair colour of a parent and a skin between the two. In the player's circle, two people with the same face never
  wear the same hair.
- **Greying** begins between forty and fifty-three, by the person, and is half done twenty years on. Some old men's hair thins.
- **What is chosen stays chosen** at every age it can: the look is one line of text written down with the saga, and a line from before the parts still reads.
- **Drawn closer and brighter** than the whole pictures were.
- **An infant** (under three) is a babe in undyed wool, one picture for each sex of each ancestry, and is given a face of their own at three.

What the parts gave up: a face's own hairline and jaw. What came of it: 42 faces and some forty ways to wear hair where there were 79 pictures of people, and a creator that
changes one thing at a time (`FacePage.razor`), where every choice is a picture of your own person with that one thing changed.

#### Who wears which face (2026-11-28)

*Since "People in parts" a pool is three faces, not six, so a family of seven does share: the rules below decide who shares, and `Looks.Settle` gives those who do
different hair, and a head of another shape (2026-12-24: even, narrow, broad, long, round or square; `Looks.Shapes`). The shape is drawn in the browser, a line at a
time, over the whole picture (`SHAPES` in js/people.js), so hair, beard and collar go with the face and no part is painted twice; the creator offers it.*

Review item 10 (docs/STEAM_REVIEW.md): with six faces for each ancestry and sex, the dice gave a first advisor or a
rival the player's own face (in The Old Lion they gave it to Corvin, the son and heir), and a family of seven could show
one face twice. `FaceCast` (in `src/Core/Presentation/Faces.cs`, with the library as `FaceBook`) now decides who wears
which face under three rules, and `tests/FaceTests.cs` holds them against the library the client ships:

1. **Nobody alive but the player wears the player's face**: the protagonist's, the new head's once the seat passes,
   and the face chosen in the creator. Whoever the dice would have given it is shown the next face of their pool.
2. **The people the player sees most each have a face of their own, as far as the pool allows**: the spouse, the
   house's own (children, parents, brothers and sisters, grandchildren, the rest) and those wed to them; the council
   and the court; the cohort while at the Academy; those who think ill or well of the head, the heads of houses at war
   or in feud with it, a rival for a suit, and the head of every other house of the Reach. A face is given where
   fewest of the same group wear it, then (outside the family) where the heir's is not, since the heir's face becomes
   the player's, then where fewest of them all do.
3. **A face once seen holds.** The face given is written down with the saga (`face:<id>` in the world's cosmetics), so
   it does not change from year to year; the picture changes only as its wearer ages into the next band. A face is
   given afresh only where nobody has seen one yet: at a saga's first settling (an old save's first load included), to
   an infant, to one of the commons sworn to the court (seen before only as a name in a list), and to whoever wore the
   face that has just become the player's, who must change when the seat passes. Anyone else who joins the circle keeps
   the face they were seen with, and the dead keep theirs. A face written down stays its wearer's even if their blood is
   read differently later (one who leaves to found a house of their own is read by the new house's ancestry).

The client settles the faces after every change to the world (`GameClient.Settled`). `tools/browser/faces.js` checks
the creator, and the council, the court and the family tree in two starts, and photographs them.

#### The audit of the faces (2026-11-28)

Every picture of the library was looked at on contact sheets, one for each ancestry and sex with a face to a row and
its ages across, and every doubtful one again at full size. What was found and done:

| picture | what it shows | done |
|---|---|---|
| fr04_adult (Northern woman, grown) | a girl of about fifteen, round-cheeked, much as at seventeen | taken out, and fr04 with it: grown is most of a life |
| mr05_child (African man, a child) | a girl, with a bob, a pinafore and a lace collar | taken out: a boy of mr05 is shown another boy of his pool until he is 13 |
| fr08_child (Northern woman, a child) | a dark-skinned girl, where the woman she grows into is pale and fair | taken out, as above |
| the youths of the women | girls of 13 to 16, where the young men look 15 to 19 | kept, and a woman is shown grown from 18 |
| fea01, fea05 and fr06 in middle age | women of 30 to 40 | kept: grown women, if young for 46 to 61; for the next repaint |
| hooded or long-haired boys (mr00, mr06, mr08, mea03, mle01, maf03) | read as girls at a glance on the sheet | kept: at full size each is a boy |
| mr05 in youth, grown and middle age; mr04 as a child | the edge of a gilt frame along the top | kept: the label is right; for the next repaint |
| mr07 as a child and in youth | a framed painting on the wall behind | kept |

No other picture is labelled with the wrong age or sex. The pictures taken out are not in the manifest. Nothing new was painted.

A saga saved before these rules is settled on its first load like a new one: the faces of the circle are given anew, so
some change once, and then hold. With fr04 out the Northern women's dice fall among five faces, and a Northern woman
who chose the fourth, fifth or sixth face in the creator wears another.

### The event window

> **Replaced (2026-11-27).** The event window is VISUAL_SYSTEM.md 6: a flat dim, the painting with the cast standing in it, the title on its foot between laurel sprays, Alegreya prose with a drop capital, and choice plates with their stakes as chips. The text below is kept as the history of the look; where it and
> [VISUAL_SYSTEM.md](VISUAL_SYSTEM.md) disagree, VISUAL_SYSTEM.md holds.

A picture across the top (sixteen occasions at first; `tools/art/sets/scenes.py` now builds fifty-one: an audience, the Senate, a ship's bridge,
a battle, the Exchange, a family hall, a funeral, a court, unrest, a hall beyond the rim, a dispatch, a feast, an
intrigue, a world, a shipyard, a triumph), chosen by what the event is about (`SceneArt.For`). The title sits over
the foot of the painting in capitals. The people involved are shown at bust size in brass frames. The prose is
serif. The choices are full-width plates; setting it aside is a plain line beneath.

### Key art (2026-11-27)

> **Replaced (2026-12-22)** by the modelled title and plate ("The modelled scenes and rooms"). Kept as history, as is the section after it.

The title's painting and the plate of "A character of your own" (`img/scenes/title.webp` and `own.webp`) are
**AI-generated** with the same open model as the portraits and the event paintings. The first key art read as a present-day Earth city
at dusk (a dome, a spire like an obelisk, a river road); the one now shipped is a city of spires on a ridge under a ringed gate of light,
and its prompt names the Earth landmarks it must not paint. The own-character plate is a hooded figure seen from behind in a dark
hall before a window of stars: anyone at all, in the same frame and grade as the eight painted faces beside it.

### Rooms that look out on space (2026-12-06)

A player of science fiction, in the persona loop's round 2: "Colonnades everywhere: the report window, the Senate, the Laws, the
chronicle, the peace card and the motion card all use columns; for a space setting, more of the paintings should look out of a window
at a world or a ship." Eighteen of the thirty-three paintings were halls of columns. Five rooms were painted
in the same model, palette and brush: `hall-ring` (a dark audience room whose far wall is one window on a glowing planet and the
stars, a desk in silhouette before it), `senate-dome` (the tiered benches under a glass dome of stars and a violet nebula),
`dock-office` (a station's room of desks under the hull of a moored starship, its long window on the stars and a planet's glow),
`treaty-room` (a long table in a round room on a station, a planet in the window at its end and a planet's limb in the windows either
side) and `gallery-moon` (a long dark gallery that ends in a round window on the moon). Their prompts name what they must not be
(`NOT`): columns, a colonnade, arches in a row, a temple, a church, an altar, a statue, a crowd. The first `hall-ring` and
`dock-office` were halls of columns and an office with blank windows; both were thrown again with the view named first, and the office
is cut a little before packing (`CROP`) to lose a scrawl like a maker's mark in its corner. The gallery was thrown twice more and the
first kept: the others were an empty room.

- A report nothing chooses a painting for opens on `hall-ring` (`SceneArt.Fallback`); the audience hall stays for clients, gifts and
  visitors. A report about a peace, a treaty or a truce opens on `treaty-room`.
- Half the reports of the Senate, of the dispatches and of the intrigues open on the twin that looks out on space (`SceneArt.Twins`:
  `senate-dome`, `dock-office`, `gallery-moon`), chosen by the report's id so a report keeps its painting.
- The Senate window and its notices open on `senate-dome`, the Houses window on `hall-ring`, the year in brief on `dock-office` and
  the chronicle on `gallery-moon`. The peace's card and the Senate's cards open on them first, and they take a turn on
  the cards of a rank, a consul, an ambition and an enemy dead (docs/EVENTS.md, "Paintings for the moments").
- Across every report, the halls of columns are fewer than half; on the Senate's, the peace's and the ambition's cards too
  (`tests/R2InterfaceNTests.cs`).

### Buildings (2026-11-20)

> Replaced on 2026-12-23 (above, "The modelled buildings"). What follows is how the first set was made.

The owner, of the building list: "let us get some artwork that matches the buildings to make sense." Every building, great
work, track of infrastructure and building of a system's own world has a small wide painting (`tools/art/works.py`, 92 of
them, about 2 MB), made the way the event paintings are and keyed by the thing's id in content. The system panel shows it
beside the thing: at a glance a smelter row is furnaces and a tidal mill is a sea wall.

- A thing in space is told not to be a sea. The model paints a shore, a sunset and a sailing ship for anything called
  a harbour, a dock or a fleet, so the prompt says spacecraft and starfield and the negative prompt names water. A third
  of the first pass was thrown again for this.
- A picture is one per kind of thing, not per place: the same Outpost on a moon and on a comet (docs/GAPS.md, U5).
- A test fails if anything that can be built has no picture, so a new building needs its line in the art script.

### A mod worth learning from: BattleTech, Heirs of the Star League (looked at 2026-11-20)

The owner pointed at this Crusader Kings III conversion (Steam Workshop 3822860401; one author, a month old, about
2,300 subscribers) for ideas. Only its Workshop page, its 104 comments and its twelve pictures could be read; nothing
of its in-game windows is published, so what it teaches is the map and the presentation.

- **Territory as stained glass.** Each star system is a cell with a bright star at its centre, filled in its owner's
  colour, with thin dark gaps between cells, so a great house reads as one block at any zoom. Frontier systems are
  lone haloed discs that thin out into bare starfield. Ours draws a region's border as a bright line and leaves
  the inside empty; a filled cell under each owned system would read better.
- **The map staged as an object**: a tilted table with a pale glowing frame, a title cartouche, a compass rose, and
  painted nebula at its edge.
- **One frame language, not a re-skin of every widget**: a dark panel with chamfered corners, corner brackets, a
  single accent colour, one wear motif; the base game's serif type kept inside it.
- **A house's hall as the home screen**: a painted hall with the house's banner, the head, spouse and heir standing
  in it, and the house's crest on Continue.
- **Scenario cards**: a year in large numerals and two or three named crises, each a sentence with a person in it.
- **Its failures are lessons too.** Its star systems are islands with no routes drawn, and its players' loudest
  complaint is war declared "half way across the galaxy": distance has to govern politics, and ours has lanes to do
  it with. Its characters still wear medieval clothes, which players say breaks the setting: costume carries a
  setting, and ours shows no rank or office in a portrait yet (V5). And a system of its own (the Clans' yearly
  children) went unexplained and was reported as a bug: every bespoke system wants an event that introduces it.
- **Mechanics it suggests**: a named capital ship as an heirloom of the house that can be lent, lost or captured;
  captured hulls sold through the Exchange; capital ships that need a shipyard world, so the yard matters more
  than the fleet; wards offered to the head by an academy or a client house; a house in exile fighting on as a
  hired fleet.

These are rows V12 to V17 and N27 to N30 in docs/GAPS.md.

### The windows, one by one (begun 2026-11-20)

The owner: "redesign the windows one by one next." The rule for each: its subject on top, the first screen whole
without scrolling, everything else behind tabs, rows and not cards. Every window's tabs are the same tabs.

| window | state | what it is now |
|---|---|---|
| You | done | Laid out as CK3 lays out a character: a large portrait; beside it the name, the house and ancestry, the station, and the people closest (wife or husband, heir, children) as small portraits; a row of traits as tiles, each with its meaning in the tooltip, and the ambition in gold; the skills, health, renown and strain as figures on a plinth; then tabs: A life, Family, Relations, Learning. |
| Dynasty | done | The line's headline and figures, then tabs: The tree (with whoever is picked on it and the succession), Marriages, Ambitions, Upbringing, The dead. |
| House | done | Six tabs: Estate (the worlds, the land held under other houses, what the land yields), Ledger (the last year as a signed waterfall, the stores, the lenders), Household, Council, Court, and Purse (purses, the will and heirlooms, seat and land). |
| Houses | done | The standings as one full-width table; a row opens that house's own page, with a way back. The side-by-side detail that overlapped the table is gone. |
| Military | done | A normal-width window, so the map it is about stays in view. Tabs: Fleets (with the wars and the campaign), Near, General (the general and the Senate), Beyond (the nations beyond the Reach, each a row that opens). |
| Laws | done | Tabs: Estates, Your laws (each law a ladder of its options, the one in force in gold), The Reach, Edicts. |
| Worlds | done | Tabs: Worlds (a region chosen from a list, not a wall of buttons), Regions (each with its arms), Cities. |
| Senate | done | A normal-width window. The chamber itself leads (the seats by party, then what is before it); then Motions, Offices (and the parties), Duties, Ladder (the offices and the courts) and Orders. |
| Exchange | done | The goods table is one row a good: what moves a price is in the row's tooltip, and written under the row only when the good is dear, cheap, short or moving. Favours for coin is one line at the foot, not a panel. |
| Chronicle | done | Tabs for whose record to read: This year, All, Your house, The Reach. A year is one list, your house's lines first and marked; the span of years is chosen from a list or by clicking the timeline. |
| Office | done | A painted room, the owner's choice of 2026-11-27 ("I like having some actual rooms"): one painting for each register (the head's study, a naval ready room, a counting house, a jurist's study; `tools/art/sets/scenes.py`, `img/rooms/`, modelled), shown whole at its own shape; the year's visitors stand on its floor as framed plates with brass name plates, its letters lie sealed on the desk, the lamps breathe; the room's panel is one framed part on its right. The old 3D room (`js/office.js`) is kept, unused, until the owner has seen this one. |

An empty section folds to one line and loses its heading (Military at peace says so in a sentence, not under "Wars"
and "The campaign"). `tools/browser/windows.js` walks every window and every tab and prints which first screens fit,
which scroll and by how much, and any section that is a heading over nothing.

### Not done yet

Every window and tab above is rebuilt on one visual system (docs/VISUAL_SYSTEM.md), and the traits, skills and offices
have their icons. What still differs from that spec is listed in docs/VISUAL_SYSTEM.md, section 15: the character creator,
the Workshop and the Upbringing of grown kin are still forms in places; the Academy has not had the last pass; the event's
outcome has no painting; Regions mode tints nothing on the map. Tooltips are the game's own and may hold one another
(docs/WEB_CLIENT.md, "Tooltips").

### The rule for pictures of things (the owner, 2026-11-20)

"It is better to have artwork that matches and getting that right instead of crappy artwork or something that doesn't make
sense. It's even better to have no artwork instead of artwork that doesn't match because that is less immersion breaking.
But we can't have artwork for some buildings and not others."

So, for every set of pictures (buildings, great works, infrastructure):

1. **A picture shows its subject.** Somebody who has not read the name should be able to say what the thing is: a
   hospital has beds, a breakers' yard has a ship being cut up, a sensor array has dishes.
2. **No picture is better than a wrong one.** A picture that shows something else is taken out, not left in.
3. **All or none.** A set ships with a picture for every member or with none. A test holds the first half
   (`EverythingThatCanBeBuilt_HasItsPicture`); the second is a decision made when the set is audited.
4. **The audit is by eye, on a contact sheet of the whole set**, every time pictures are added. A subject the model will
   not paint is given a different composition (a ward, not a hospital seen from the street; a hangar, not a wreck in
   orbit) before it is given up on.

