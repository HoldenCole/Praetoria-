# Credits — third-party art and tools in the browser client

Praetoria's code and writing are the project's own. The browser client uses these open-licensed materials:

- **Icons** (`src/Web/Services/Icons.cs`): from [game-icons.net](https://game-icons.net), licensed
  [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) — by Lorc, Delapouite, Skoll, sbed, Carl Olsen, Willdabeast,
  Caro Asercion, DarkZaitzev, Faithtoken, Lucas, Felbrigg, John Colburn, Zeromancer, Viscious Speed, Guard13007 and others.
  The interface glyphs of docs/VISUAL_SYSTEM.md (the rail, stocks, skills, traits, alerts, map tools) are drawn from the same
  set's raw SVGs (github.com/game-icons/icons): by **Lorc** and **Delapouite**, CC BY 3.0. The marks for helium-3, rare earths
  and isotopes are drawn for the game.
- **Fonts**: Grenze (Omnibus-Type, The Grenze Project Authors), Alegreya roman and italic and Alegreya Sans (Huerta Tipográfica),
  [SIL Open Font License 1.1](https://openfontlicense.org). Kept in the game, in `src/Web/wwwroot/fonts/` and declared by
  `css/fonts.css`, so it draws in them offline: the latin files, unchanged, of the [Fontsource](https://fontsource.org) packages
  `@fontsource/grenze`, `@fontsource/alegreya`, `@fontsource-variable/alegreya` and `@fontsource/alegreya-sans`. Each family's
  licence and copyright is beside its files, and `fonts/README.md` lists each file.
- **Scripts** (`src/Web/wwwroot/js/vendor/`): [three.js](https://threejs.org) r160 by the three.js authors, which draws the map
  and the rooms, from the npm package `three@0.160.0` (the module build and ten of its addons), MIT licence
  (`js/vendor/three/LICENSE`); [Floating UI](https://floating-ui.com) 1.8.0, which places the tooltips, MIT licence
  (`js/vendor/floating-ui.LICENSE.txt`). Both are kept in the game, not loaded from a CDN (`js/vendor/README.md`).
- **Textures** (`src/Web/wwwroot/img/tex/`): the porphyry and the green bronze are made for the game in code, by
  `tools/art/look/stone.py`.
- **Frames** (`src/Web/wwwroot/img/ui/`): the window, medium and small bronze frames are drawn for the game (SVG); the wax seal,
  the arms, the standard, the laurel sprays (halves of Lorc's laurels, CC BY 3.0), globes and pips are drawn in SVG and CSS.
- **The people** (`src/Web/wwwroot/img/people/`): their faces, hair, beards and clothes are made by `tools/art/heads/` with Blender from
  [MakeHuman](http://www.makehumancommunity.org/)'s head mesh, face targets, skins, eyes and brows (CC0), and put together by the game. No image model.
  **Hair**, dyed and fitted to the head, from the community's [asset packs](https://static.makehumancommunity.org/assets/assetpacks.html):
  by **Elvaerwyn** (50s updo, hazel, reverse french braid bun, braid bun, braided rows, Ashley May, island princess, Keylth, that 80s babe, short side do,
  Maxwell, grump), Creative Commons Attribution; by culturalibre (hair 05 and 06), MRT (four bobs) and one unnamed author (faydaen hair 1), CC0; short01, short02,
  short04, braid01, ponytail01 and long01 are MakeHuman's own, CC0. Every licence was read in the style's own file. Left out: styles whose own file
  says AGPL though their pack says CC0 (culturalibre hair 01 and 02 among them). The clothes, beards, cropped hair and jewels are made here.
  The player reads the names under Credits on the title (`CreditsBox.razor`).
- **The event scenes, the title, the Office's rooms and the pictures of buildings** (`src/Web/wwwroot/img/scenes/`, `rooms/`, `works/`): built and lit in
  code by `tools/art/sets/` with Blender; the people in them are MakeHuman's body, skins, eyes and hair (CC0). No image model.
- Planet sprites, nebulae and the galaxy are drawn procedurally at runtime (`src/Web/wwwroot/js/`), as is the featureless figure
  shown where no portrait exists (the drawn cameo faces are gone); no third-party art. The old 3D office
  (`js/office.js`) is kept in the repository, unused, until the owner has seen the modelled rooms.
