// Praetoria: the saves in this browser (docs/WEB_CLIENT.md, "Saves"; docs/QOL_PLAYTEST.md, item 7 and bugs B1, B2).
//
// A save is the game as JSON, about half a million characters in year 1 and 1.6 million by year 33, and a browser keeps about five million
// for the whole site: by then the running saga and three kept saves no longer fitted. So a save is packed before it is kept: its text as
// UTF-8 bytes, those bytes by LZW (codes of 9 to 16 bits, the table begun again when it is full), and the codes fifteen bits to a character
// above the space, so the packed text is plain UTF-16 with no half pairs and stays whole in any browser's storage. JSON packs to about a
// sixth or less. It is done here, in plain script and at once (no stream, no promise), so the page can still save as it is being closed.
// A packed save begins "PZ1:"; one that does not is read as the JSON it is, so every save made before this still loads.
//
// Beside the running saga (praetoria.autosave) and the three kept saves (praetoria.slot.1 to .3), the last three years are kept by
// themselves (praetoria.back.1 to .3): as each year opens the running saga as it last stood moves down one, and the oldest goes. Each key
// has its label beside it (key + ":label"), written only once the save itself has gone in, so the title's Continue never names a year
// the save does not hold. When the browser is full, the oldest of the three years is let go to make room, and if even that is not
// enough the save fails, and says so.
//
// The page saves when it is hidden or closed (visibilitychange, pagehide): the game hands over its save at once, by a call into .NET that
// waits for it (a WebAssembly page can), and it is packed and kept before the browser lets the page go.
(() => {
  const MARK = 'PZ1:', AUTO = 'praetoria.autosave', BACK = 'praetoria.back.', BACKS = 3;
  const CLEAR = 256, END = 257, FIRST = 258, MAXW = 16;
  /** The fewest bits that hold every code below n (n the next free code), from 9 to 16. */
  const widthFor = n => { let w = 9; while (w < MAXW && n > (1 << w)) w++; return w; };

  /** Pack a text: UTF-8, LZW, fifteen bits a character. */
  function pack(text) {
    const bytes = new TextEncoder().encode(text);
    const out = []; let acc = 0, bits = 0;
    const put = (code, w) => { acc |= code << bits; bits += w; while (bits >= 15) { out.push(String.fromCharCode((acc & 0x7fff) + 32)); acc >>>= 15; bits -= 15; } };
    let dict = new Map(), next = FIRST;
    if (bytes.length > 0) {
      let cur = bytes[0];
      for (let i = 1; i < bytes.length; i++) {
        const b = bytes[i], key = cur * 256 + b, hit = dict.get(key);
        if (hit !== undefined) { cur = hit; continue; }
        put(cur, widthFor(next));
        dict.set(key, next++);
        if (next === 65536) { put(CLEAR, widthFor(next)); dict = new Map(); next = FIRST; }
        cur = b;
      }
      put(cur, widthFor(next)); next++;
    }
    put(END, widthFor(next));
    if (bits > 0) out.push(String.fromCharCode((acc & 0x7fff) + 32));
    // the characters are joined a block at a time: one join of a million is slow in some browsers
    let s = MARK + bytes.length + ':';
    for (let i = 0; i < out.length; i += 8192) s += out.slice(i, i + 8192).join('');
    return s;
  }

  /** Unpack what pack made; anything else is returned as it is (a save made before saves were packed). */
  function unpack(s) {
    if (typeof s !== 'string' || !s.startsWith(MARK)) return s;
    const colon = s.indexOf(':', MARK.length), size = parseInt(s.slice(MARK.length, colon), 10);
    let pos = colon + 1, acc = 0, bits = 0;
    const take = w => { while (bits < w) { if (pos >= s.length) throw new Error('a packed save is cut short'); acc |= (s.charCodeAt(pos++) - 32) << bits; bits += 15; } const v = acc & ((1 << w) - 1); acc >>>= w; bits -= w; return v; };
    const out = new Uint8Array(size); let at = 0;
    const prefix = new Int32Array(65536), last = new Uint8Array(65536), len = new Int32Array(65536);
    for (let i = 0; i < 256; i++) { prefix[i] = -1; last[i] = i; len[i] = 1; }
    let next = FIRST, prev = -1;
    const firstOf = c => { while (prefix[c] >= 0) c = prefix[c]; return last[c]; };
    const write = c => { const n = len[c]; let e = at + n - 1; while (c >= 0) { out[e--] = last[c]; c = prefix[c]; } at += n; };
    for (;;) {
      const code = take(widthFor(prev < 0 ? next : next + 1));
      if (code === END) break;
      if (code === CLEAR) { next = FIRST; prev = -1; continue; }
      if (prev < 0) { write(code); prev = code; continue; }
      let f;
      if (code < next) { f = firstOf(code); prefix[next] = prev; last[next] = f; len[next] = len[prev] + 1; next++; write(code); }
      else { f = firstOf(prev); prefix[next] = prev; last[next] = f; len[next] = len[prev] + 1; write(next); next++; }   // the code just made: what came before, and its own first byte
      prev = code;
    }
    if (at !== size) throw new Error('a packed save does not come out whole');
    return new TextDecoder().decode(out);
  }

  const get = k => { try { return localStorage.getItem(k); } catch (e) { return null; } };
  const set = (k, v) => { try { localStorage.setItem(k, v); return true; } catch (e) { return false; } };
  const drop = k => { try { localStorage.removeItem(k); localStorage.removeItem(k + ':label'); } catch (e) { } };
  /** Copy one save and its label to another key; false if the browser would not take it. */
  const copy = (from, to) => {
    const body = get(from); if (!body) { drop(to); return true; }
    if (!set(to, body)) return false;
    set(to + ':label', get(from + ':label') || ''); return true;
  };
  /** The oldest of the earlier years still kept, to let go when the browser is full. */
  const oldestBack = () => { for (let n = BACKS; n >= 1; n--) if (get(BACK + n)) return BACK + n; return null; };

  /** Keep a save: packed, then its label. JSON back: ok, the characters kept, the characters it was, how many earlier years were let go
   *  to make room, and why it failed. The label is written only once the save is in, and a save with no label clears the old one. */
  function put(key, json, label) {
    let body;
    try { body = pack(json); } catch (e) { body = json; }
    let freed = 0, ok = set(key, body);
    while (!ok) { const old = oldestBack(); if (!old || old === key) break; drop(old); freed++; ok = set(key, body); }
    if (ok) { if (label != null) set(key + ':label', label); else { try { localStorage.removeItem(key + ':label'); } catch (e) { } } }
    return JSON.stringify({ ok, stored: ok ? body.length : 0, raw: json.length, freed, error: ok ? '' : 'full' });
  }

  /** As each year opens: the running saga as it last stood becomes the first of the earlier years, and the others move down one. */
  function roll() {
    if (!get(AUTO)) return 0;
    for (let n = BACKS; n >= 2; n--) { if (!copy(BACK + (n - 1), BACK + n)) drop(BACK + n); }
    let ok = copy(AUTO, BACK + 1);
    while (!ok) { const old = oldestBack(); if (!old || old === BACK + 1) break; drop(old); ok = copy(AUTO, BACK + 1); }
    return ok ? 1 : 0;
  }

  /** What the Saves window lists of each key: its label, the characters it takes, and what it was before it was packed. */
  function info(keys) {
    const list = (keys || []).map(k => { const b = get(k); return { key: k, label: b ? (get(k + ':label') || '') : '', stored: b ? b.length : 0, packed: !!b && b.startsWith(MARK), raw: b && b.startsWith(MARK) ? parseInt(b.slice(MARK.length), 10) : (b ? b.length : 0) }; });
    let all = 0; try { for (let i = 0; i < localStorage.length; i++) { const k = localStorage.key(i); if (k && k.startsWith('praetoria.')) all += k.length + (localStorage.getItem(k) || '').length; } } catch (e) { }
    return JSON.stringify({ saves: list, all });
  }

  // the page saves when it is hidden or closed: the game is asked for its save at once (a WebAssembly page can wait on .NET), and it is
  // kept before the page goes. The game says "" when nothing has changed since it last saved, so the second of the two events does nothing.
  let ref = null, busy = false;
  function leaving() {
    if (!ref || busy) return; busy = true;
    try {
      const said = ref.invokeMethod('SaveOnLeave'); if (!said) return;
      const cut = said.indexOf('\u0001'); const label = said.slice(0, cut), json = said.slice(cut + 1);
      const r = JSON.parse(put(AUTO, json, label));
      try { ref.invokeMethod('SavedOnLeave', r.ok); } catch (e) { }
    } catch (e) { /* the page is going: nothing more can be done */ }
    finally { busy = false; }
  }
  function watch(dotnet) {
    if (ref) { ref = dotnet; return; }
    ref = dotnet;
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') leaving(); });
    window.addEventListener('pagehide', leaving);
  }

  window.praetoriaSaves = { pack, unpack, put, roll, info, watch, leaving, backs: BACKS };
  // the old way in reads a packed save as the JSON it is, so the title's Continue, the Saves window and the scripts go on as before
  const p = window.praetoria;
  if (p) { const load = p.load; p.load = k => { const v = load(k); try { return unpack(v); } catch (e) { return null; } }; }
})();
