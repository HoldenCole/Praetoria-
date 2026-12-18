# The game's fonts

Kept in the repository, not loaded from Google Fonts: offline the game was drawn in the browser's plain fallback faces
(docs/WEB_CLIENT.md, "Offline"). `css/fonts.css` declares them. Each file is byte for byte the latin file Google Fonts served
for the link it replaces (`Alegreya:ital,wght@0,400;0,500;0,700;1,400`, `Cinzel:wght@500;600;700`,
`IBM Plex Sans:ital,wght@0,400;0,500;0,600;1,400`), taken from the Fontsource packages on npm, version 5.3.0: a variable file
where several weights are asked for, a fixed one where only one is. Only the latin subset: the game's text has no letter
outside it.

| File | Face | From | Bytes | SHA-256 |
|---|---|---|---|---|
| `alegreya-latin-wght-normal.woff2` | Alegreya, roman, 400 500 700 | `@fontsource-variable/alegreya`, `files/alegreya-latin-wght-normal.woff2` | 43,476 | `2431eca3ed8ed66e713cf7093d170d77a083a793a5f19a615506d63770abd973` |
| `alegreya-latin-400-italic.woff2` | Alegreya, italic, 400 | `@fontsource/alegreya`, `files/alegreya-latin-400-italic.woff2` | 23,156 | `9be8976a11463895bb4d590973a684c1c96616b7e40a03333151efa8c7210241` |
| `cinzel-latin-wght-normal.woff2` | Cinzel, 500 600 700 | `@fontsource-variable/cinzel`, `files/cinzel-latin-wght-normal.woff2` | 25,904 | `09941fb1c169c38fd414536b37690057fc01b3117a5c63dd6571186540c8f370` |
| `IBMPlexSans-var.woff2` | IBM Plex Sans, roman, 400 500 600; and the digits of every Cinzel title (`app.css`, "Cinzel Figures") | `@fontsource-variable/ibm-plex-sans`, `files/ibm-plex-sans-latin-wght-normal.woff2` (the same file, kept under its first name) | 45,712 | `e2291e842cf5af167122a22881a740c7f2dda7716f1e8cd76680264f4a859470` |
| `ibm-plex-sans-latin-400-italic.woff2` | IBM Plex Sans, italic, 400 | `@fontsource/ibm-plex-sans`, `files/ibm-plex-sans-latin-400-italic.woff2` | 24,356 | `6de912e531b6c98084f1b2d5e5a91bad77be4e68bc4e396e43c46fc435e5f3d9` |

All three are under the [SIL Open Font License 1.1](https://openfontlicense.org), each with its copyright beside it:
`OFL-Alegreya.txt` (The Alegreya Project Authors, Huerta Tipográfica), `OFL-Cinzel.txt` (The Cinzel Project Authors,
Natanael Gama) and `OFL-IBMPlexSans.txt` (IBM Corp.), as the packages ship them. None names a Reserved Font Name, and the
files are not changed. The credit is in CREDITS.md.
