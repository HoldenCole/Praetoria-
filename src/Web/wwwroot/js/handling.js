// Praetoria: the page handles like a game, not a web page (docs/WEB_CLIENT.md, "It handles like a game"; docs/STEAM_REVIEW.md 11).
// css/handling.css takes away what a stylesheet can: selecting words by a drag, a double-click or Ctrl+A, a picture or a link that
// drags, the I-beam over words, the tap highlight, the ring left after a click. This script takes away the rest: the browser's menu on
// the right button, Ctrl+A, a drag of anything, the page zoomed by Ctrl with the wheel (a pinch on a touch pad arrives as that too) or
// by Ctrl with + or -, the browser's find, print, save-page, open-file, help and caret-browsing keys, the middle button's scrolling,
// the spell checker's red lines and the offer to translate the page (which would also break the page's drawing).
//
// A field to type in (a text input, a number, a text area) keeps everything a field has: selecting, Ctrl+A within it, copy, cut,
// paste, its own right-click menu. The game's own uses of these keep working, as nothing here stops an event, it only says no to
// the browser's own action: a right-click on an alert still puts its kind away for the year (Blazor's @oncontextmenu, AlertsRow),
// the map still zooms on its wheel and drags with any button (js/space.js), the keys the game reads are read as before
// (index.html's praetoria.keys, js/shell.js). Ctrl+0 is left alone, so a page zoomed before this still goes back to its size.
//
// Last, the saves (docs/WEB_CLIENT.md, "Saves"): once the game has saved, it asks the browser to keep its storage.
(() => {
  const root = document.documentElement;
  root.setAttribute('translate', 'no');
  root.spellcheck = false;   // every field inherits it: a name is not a misspelling
  /** Where the player types: it keeps all of a browser's ways with text. */
  const field = t => !!(t && t.closest && t.closest('textarea, [contenteditable]:not([contenteditable="false"]), input:not([type]), input[type="text"], input[type="search"], input[type="number"], input[type="email"], input[type="url"], input[type="tel"], input[type="password"]'));
  const on = (type, fn, opts) => window.addEventListener(type, fn, Object.assign({ capture: true }, opts));

  on('contextmenu', e => { if (!field(e.target)) e.preventDefault(); });
  on('dragstart', e => { if (!field(e.target)) e.preventDefault(); });
  on('selectstart', e => { if (!field(e.target)) e.preventDefault(); });
  on('mousedown', e => { if (e.button === 1 && !field(e.target)) e.preventDefault(); });   // the middle button scrolls a page, not a game
  on('wheel', e => { if (e.ctrlKey) e.preventDefault(); }, { passive: false });
  for (const g of ['gesturestart', 'gesturechange']) on(g, e => e.preventDefault(), { passive: false });   // Safari's pinch

  const zoom = new Set(['+', '=', '-', '_']), browserKeys = new Set(['f', 'g', 'o', 'p', 's']), fKeys = new Set(['F1', 'F3', 'F7']);
  on('keydown', e => {
    if (fKeys.has(e.key)) { e.preventDefault(); return; }   // the browser's help, find next, caret browsing
    if (!(e.ctrlKey || e.metaKey) || e.altKey) return;      // AltGr arrives as Ctrl and Alt together: it types, it is not a command
    const k = e.key.length === 1 ? e.key.toLowerCase() : e.key;
    if (zoom.has(k) || e.code === 'NumpadAdd' || e.code === 'NumpadSubtract') e.preventDefault();
    else if (browserKeys.has(k)) e.preventDefault();         // find, find next, open a file, print, save the page
    else if (k === 'a' && !field(e.target)) e.preventDefault();
  });

  // Saves live in the browser's storage, which a browser short of room may clear by itself. Once the game has saved something, ask it
  // to keep that storage. It may say no (Chromium decides by itself, Firefox asks the player once); either way the game is the same,
  // and clearing the browser's data still deletes the saves, which the Saves window says.
  let asked = false;
  const keep = () => {
    if (asked) return; asked = true;
    try { const s = navigator.storage; if (s && typeof s.persist === 'function') (s.persisted ? s.persisted() : Promise.resolve(false)).then(kept => kept || s.persist()).catch(() => { }); }
    catch (e) { /* a browser without it keeps the saves as before */ }
  };
  const p = window.praetoria;   // index.html's own, defined before this script
  if (p && typeof p.save === 'function') { const save = p.save; p.save = (k, v) => { const ok = save(k, v); if (ok) keep(); return ok; }; }
})();
