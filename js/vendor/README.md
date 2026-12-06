# Vendored scripts

| File | What | Version | Licence |
|---|---|---|---|
| `floating-ui.core.umd.min.js`, `floating-ui.dom.umd.min.js` | Floating UI: places the game's tooltips so they stay on the screen (js/tips.js) | 1.8.0, from the npm packages `@floating-ui/core` and `@floating-ui/dom` | MIT (`floating-ui.LICENSE.txt`) |
| `three/build/three.module.min.js` | three.js: draws the map (js/space.js) and the lit rooms (js/sets.js, js/office.js) | r160, from the npm package `three@0.160.0`, `build/three.module.min.js` (the project's own minified build of the module the game used to load from jsDelivr, with the same 416 exports) | MIT (`three/LICENSE`) |
| `three/examples/jsm/...` | the ten addon files the game's scripts import, and those import: `postprocessing/` EffectComposer, RenderPass, ShaderPass, UnrealBloomPass, MaskPass, Pass; `shaders/` CopyShader, LuminosityHighPassShader; `environments/RoomEnvironment.js`; `renderers/CSS2DRenderer.js` | the same package, `examples/jsm/`, unchanged and at the same paths, so their imports of one another still resolve | MIT (`three/LICENSE`) |

Kept in the repository, not loaded from a CDN: every window's detail lives in its tooltips, and the map and the rooms are three.js,
so all of it must work offline (docs/WEB_CLIENT.md, "Offline"). The page's import map (`index.html`) points `three` at
`three/build/three.module.min.js` and `three/addons/` at `three/examples/jsm/`, so the scripts import them by the same names as
before. The package tarball matched the registry's published integrity (`sha512-DLU8lc0z...`); `three.module.min.js` has the
SHA-256 `3e690ac7d180b0aadf0891bea39eec643e29e2d3e75c99b18689518665f69ba6`. To move to a newer three.js, copy the same files from
that version's package and check the map, the rooms and `tools/browser/offline.js`.
