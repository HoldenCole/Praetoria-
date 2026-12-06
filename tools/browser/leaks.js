// The release guard on the screen (the persona loop, round 2, N-01; tests/R2InterfaceNTests.cs and tests/R2LeaksTests.cs guard the
// sources): developer text a player must never read. Opens a start and, each year for the years given, reads the map with its outliner,
// the year in brief, and every window on the rail with every tab in it: the page's text and every title, tooltip and label in view.
// Fails on Razor's syntax (@if, @foreach, @(), a comment (//), a note of the playtest (E-05), an undo id (ret ec72ef4e), a bare hex id, an
// id with an underscore (the_old_lion), a [Tag] heading a line, a template's brace, NaN, undefined. Prints the screen, the tab and twenty
// characters each side of each hit.
//
// Two checks besides: the belt table's "yours" chip (Exchange, Ventures) stands only on belts the house has staked; and the tooltips leave
// (N-02): none opens under a pointer that never moved while the shell was drawn under it, one opened by a hover goes on a click
// elsewhere, and none is left standing at the end.
//
//   node leaks.js ["Start title"] [years]
//
// Exits 1 on any hit. Needs the build served locally (README.md here).
const { chromium } = require('playwright');
const title = process.argv[2] || 'The Old Lion'; const years = parseInt(process.argv[3] || '3', 10);
const W = parseInt(process.env.PRAETORIA_W || '1440', 10), H = parseInt(process.env.PRAETORIA_H || '900', 10);
const base = require('./address')();

// the same rules as tests/R2LeaksTests.cs, as sources for the page
const RULES = [
  ['Razor syntax', '@if\\b|@foreach\\b|@\\('],
  ['a comment', '(^|[^:])//'],
  ['a note of the playtest', '\\bE-0\\d'],
  ['an undo id', '\\bret[_ ][0-9a-f]{8}\\b'],
  ['a hex id', '\\b(?=[0-9a-f]*[a-f])(?=[0-9a-f]*[0-9])[0-9a-f]{8,}\\b'],
  ['an id with an underscore', '\\b[a-z][a-z0-9]*_[a-z0-9_]*[a-z0-9]\\b'],
  ['a [Tag] heading a line', '(^|\\n)\\[[A-Z][^\\]\\n]*\\]'],
  ['a template\'s brace', '[{}]'],
  ['a sum gone wrong', '\\bNaN\\b|\\bundefined\\b|\\bInfinity\\b'],
];

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: W, height: H } }); page.setDefaultTimeout(60000);
  const errors = []; page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  const hits = []; const fail = (where, what) => { hits.push(where + ': ' + what); console.log('HIT  ' + where + ': ' + what); };

  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  await page.click('.scenario:has-text("' + title + '")');
  // N-02: the pointer is left where the minimap will be drawn and the game is begun without moving it (a script's click), as a player
  // who pressed Begin there and let go of the mouse would: no tooltip may open for a pointer that never moved
  await page.mouse.move(W - 140, H - 80);
  await page.evaluate(() => document.querySelector('button.begin').click());
  await page.waitForSelector('.gs-shell', { timeout: 90000 }); await page.waitForTimeout(2500);
  const tipDepth = () => page.evaluate(() => window.praetoriaTips ? window.praetoriaTips.depth() : -1);
  if (await tipDepth() > 0) fail('shell', 'a tooltip opened under a pointer that never moved: ' + await page.evaluate(() => (document.querySelector('.gtip') || {}).innerText || ''));

  const rail = name => page.evaluate(n => { const el = [...document.querySelectorAll('.rail-btn')].find(e => e.innerText.trim().toLowerCase() === n.toLowerCase()); if (el) el.click(); return !!el; }, name);
  const closeWindows = async () => { for (let i = 0; i < 8; i++) { const had = await page.evaluate(() => { const c = document.querySelector('[data-brief-close]') || document.querySelector('.overlay .btn.primary') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await page.waitForTimeout(200); } };
  const turnNo = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? parseInt(d.dataset.turn, 10) : -1; });
  const endTurn = async () => { await closeWindows(); const before = await turnNo(); await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b) b.click(); }); for (let i = 0; i < 1200; i++) { if (await turnNo().catch(() => -1) > before) break; await page.waitForTimeout(100); } await page.waitForTimeout(600); };

  // the page's text and the words of everything in view that has a tooltip or a label
  const scan = async where => {
    const found = await page.evaluate(rules => {
      const out = []; const res = rules.map(([n, s]) => [n, new RegExp(s, 'g')]);
      const look = (src, text) => { for (const [n, re] of res) { re.lastIndex = 0; let m; while ((m = re.exec(text))) { const a = Math.max(0, m.index - 20), b = Math.min(text.length, m.index + m[0].length + 20); out.push(n + ' in ' + src + ': "' + text.slice(a, b).replace(/\s+/g, ' ') + '"'); if (m[0].length === 0) re.lastIndex++; } } };
      look('the text', document.body.innerText || '');
      const vis = el => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0 && r.bottom > 0 && r.top < innerHeight; };
      for (const el of document.querySelectorAll('[title], [data-tip], [aria-label], [data-gloss]')) {
        if (!vis(el)) continue;
        // a tooltip's own markup is drawn, not printed (js/tips.js): "[icon] " heading a line is its glyph, "key: [Enter]" its keys
        const bare = v => v.replace(/(^|\n)\[[\w-]+\] /g, '$1').replace(/(^|\n)key: .*/g, '$1');
        for (const at of ['title', 'data-tip', 'aria-label']) { const raw = el.getAttribute(at); const v = raw && at !== 'aria-label' ? bare(raw) : raw; if (v) look(at + ' of <' + el.tagName.toLowerCase() + (el.className && typeof el.className === 'string' ? '.' + el.className.split(' ')[0] : '') + '>', v); }
      }
      return [...new Set(out)];
    }, RULES);
    for (const f of found) fail(where, f);
    return found.length;
  };

  const TABS = '.screen.window .ui-tabs .ui-tab, .ex-tabs button, .ex-tabs .rung';
  for (let y = 0; y <= years; y++) {
    const yr = await turnNo();
    await closeWindows();
    await scan(`year ${yr} · the map and the outliner`);
    // the year in brief, by the date plate
    if (y > 0) {
      await page.evaluate(() => { const d = document.querySelector('.dateplate'); if (d) d.click(); }); await page.waitForTimeout(700);
      await scan(`year ${yr} · the year in brief`);
      await closeWindows();
    }
    const names = await page.evaluate(() => [...document.querySelectorAll('.rail-btn')].map(e => e.innerText.trim()).filter(Boolean));
    for (const n of names) {
      await rail(n); await page.waitForTimeout(800);
      const tabs = await page.evaluate(q => [...document.querySelectorAll(q)].map(e => e.innerText.replace(/\s+/g, ' ').trim()), TABS);
      await scan(`year ${yr} · ${n}` + (tabs.length ? ' · ' + tabs[0] : ''));
      for (let t = 1; t < tabs.length; t++) {
        await page.evaluate(([i, q]) => { const b = [...document.querySelectorAll(q)][i]; if (b) b.click(); }, [t, TABS]); await page.waitForTimeout(600);
        await scan(`year ${yr} · ${n} · ${tabs[t]}`);
      }
    }
    await closeWindows();
    // the belt table's "yours" chip: only where the house has staked a claim (the persona loop, round 2: "a 'yours' chip on belts nobody holds")
    if (await rail('Exchange')) {
      await page.waitForTimeout(700);
      await page.evaluate(q => { const b = [...document.querySelectorAll(q)].find(e => /ventures/i.test(e.innerText)); if (b) b.click(); }, TABS); await page.waitForTimeout(800);
      const belts = await page.evaluate(() => [...document.querySelectorAll('[data-claims] tbody tr')].map(r => ({ name: (r.cells[0] || r).innerText.replace(/\s+/g, ' ').trim(), mine: !!r.querySelector('[data-claim-mine="1"]'), chip: /\byours\b/i.test((r.cells[0] || r).innerText) })));
      const wrong = belts.filter(b => b.chip !== b.mine);
      for (const b of wrong) fail(`year ${yr} · Exchange · Ventures`, `the belt "${b.name}" ${b.chip ? 'says "yours" but the house has no claim there' : 'is the house\'s but says nothing'}`);
      console.log(`year ${yr} · belts: ${belts.length} rows, ${belts.filter(b => b.mine).length} the house's, ${wrong.length} wrong`);
      await closeWindows();
    }
    // the minimap's tooltip comes on a hover and goes on a click elsewhere with no move of the pointer (N-02)
    if (await page.$('.mm canvas')) {
      await page.mouse.move(2, H - 2); await page.hover('.mm canvas'); await page.waitForTimeout(700);   // from elsewhere: a tooltip comes only to a pointer that moved onto it
      const shown = await tipDepth();
      await page.evaluate(() => { const b = document.querySelector('.rail-btn'); if (b) b.click(); }); await page.waitForTimeout(300);
      const after = await tipDepth();
      if (shown < 1) fail(`year ${yr} · the minimap`, 'no tooltip on a hover');
      if (after > 0) fail(`year ${yr} · the minimap`, 'its tooltip stayed after a click elsewhere');
      await page.mouse.move(W / 2, H / 2); await closeWindows();
    }
    if (y < years) await endTurn();
  }
  // a tooltip whose owner something has been drawn over goes at the tips' next look (0.7 seconds), with no move of the pointer to say so
  if (await page.$('.mm canvas')) {
    await page.hover('.mm canvas'); await page.waitForTimeout(700);
    await page.evaluate(() => { const r = document.querySelector('.mm canvas').getBoundingClientRect(); const d = document.createElement('div'); d.id = 'leaks-cover'; Object.assign(d.style, { position: 'fixed', left: r.left - 20 + 'px', top: r.top - 20 + 'px', width: r.width + 40 + 'px', height: r.height + 40 + 'px', zIndex: 150, background: '#000' }); document.body.appendChild(d); });
    await page.waitForTimeout(1600);
    if (await tipDepth() > 0) fail('the end', 'the minimap\'s tooltip stayed with something drawn over the minimap');
    await page.evaluate(() => document.getElementById('leaks-cover').remove());
  }
  for (const e of errors) fail('the console', e);
  console.log(hits.length ? `${hits.length} hits` : `no developer text in ${years} years of ${title}`);
  await browser.close(); process.exit(hits.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(2); });
