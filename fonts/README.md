# The game's fonts

Kept in the repository, not loaded from Google Fonts: offline the game was drawn in the browser's plain fallback faces
(docs/WEB_CLIENT.md, "Offline"). `css/fonts.css` declares them. Each file is the latin file of its Fontsource package
on npm, unchanged. Grenze draws the titles, Alegreya the prose, Alegreya Sans the figures and controls; `size-adjust` in the sheet
brings the first and the last up to the size the windows were laid out for. Only the latin subset: the game's text has no letter
outside it.

| File | Face | From | Bytes | SHA-256 |
|---|---|---|---|---|
| `alegreya-latin-wght-normal.woff2` | Alegreya, roman, 400 500 700 | `@fontsource-variable/alegreya`, `files/alegreya-latin-wght-normal.woff2` | 43,476 | `2431eca3ed8ed66e713cf7093d170d77a083a793a5f19a615506d63770abd973` |
| `alegreya-latin-400-italic.woff2` | Alegreya, italic, 400 | `@fontsource/alegreya`, `files/alegreya-latin-400-italic.woff2` | 23,156 | `9be8976a11463895bb4d590973a684c1c96616b7e40a03333151efa8c7210241` |
| `grenze-latin-500-normal.woff2` | Grenze, 500 | `@fontsource/grenze` | 15,368 | `575593087bbe52611a924df54f7f297744ac6d2b2fa20ebf8cde90f531dadf45` |
| `grenze-latin-600-normal.woff2` | Grenze, 600 | `@fontsource/grenze` | 15,356 | `41597f15dbc04b9fb9ce8afdc20ddfdb2e443eb943afcb2a453530b15ea92be3` |
| `grenze-latin-800-normal.woff2` | Grenze, 800 | `@fontsource/grenze` | 15,544 | `595c7ad0d48a7dca806960f119b2eb0ce77189a38649e4eeb3d65dd181788183` |
| `alegreya-sans-latin-400-normal.woff2` | Alegreya Sans, 400 normal | `@fontsource/alegreya-sans` | 23,708 | `b2a5a35a2563a2f9bf9fb91939fc6ea6c115e9811cda5c4a37d02f623c7c4dbe` |
| `alegreya-sans-latin-500-normal.woff2` | Alegreya Sans, 500 normal | `@fontsource/alegreya-sans` | 23,928 | `55b61d22cc7afd0bca94d17a84f0e92963b8f5216dbfbde56b2f6cf530c9b2dd` |
| `alegreya-sans-latin-700-normal.woff2` | Alegreya Sans, 700 normal | `@fontsource/alegreya-sans` | 23,976 | `5acd19a588614d23e52b741a21dd8555178ab4932c3195c6d8fb4b296f84acae` |
| `alegreya-sans-latin-400-italic.woff2` | Alegreya Sans, 400 italic | `@fontsource/alegreya-sans` | 24,380 | `5dd7c3e61cb1b6539d2c51ae3bea8898b60dd45cad07dcfbcd82dad4602747f1` |

All three are under the [SIL Open Font License 1.1](https://openfontlicense.org), each with its copyright beside it:
`OFL-Alegreya.txt` and `OFL-AlegreyaSans.txt` (Huerta Tipográfica) and `OFL-Grenze.txt` (Omnibus-Type), as the packages ship them. None names a Reserved Font Name, and the
files are not changed. The credit is in CREDITS.md.
