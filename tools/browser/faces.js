// Faces (docs/ART_DIRECTION.md, "Portraits", "Who wears which face" and "Ageing"; review item 10 of docs/STEAM_REVIEW.md).
//   1. The creator: in the workshop's Face tab, choose the house's ancestry, choose a face among those painted for it, and see that face
//      across a life; then on its Family tab add brothers, sisters and children, and check that none of them wears the face being chosen.
//   2. Two starts: in each, the council (the advisors), the court and the family tree, photographed, and checked that nobody on them
//      but the player wears the player's face (each plate names whom it shows in data-who; on a build without it, the player's own plates
//      are known by where they stand). Prints how often a face is worn twice among the living on each.
//   3. The parts sheet (?parts): an infant's plate is the drawn stand-in, not a painting.
//   4. With a number of years after the starts, plays the first start until an infant is on its family tree (or a birth card comes), and
//      photographs the swaddled stand-in there.
//
// Two cases for the eye, from the persona loop's round 2 (N-14; tests/R2InterfaceNTests.cs holds the rule, docs/ART_DIRECTION.md "Ageing"):
//   5. A woman seen on two cards a few years apart in middle age (Marcella Severin of The Imperial Court, 58 on the war's card and 61 on
//      the peace's): the same picture on both, grey-streaked, a woman of about fifty-five, and white-haired only from 62. Before the
//      repaint the middle-age picture was a woman of thirty, so she aged forty years in three.
//   6. A wife grown from 24 to 44 (Elara, the same start's, on the family tree in year I and year XXI): the grown picture on both, by design; the middle-age picture from 46.
//
//   node tools/browser/faces.js ["Keel"] ["The Old Lion"] ["The Fallen House"] [years]      (the client served, see README.md)
//
// Pictures at deviceScaleFactor 2 (PRAETORIA_SCALE) in PRAETORIA_SHOTS: faces-workshop, faces-family-tab, faces-<start>-council, -court,
// -tree, faces-parts, faces-infant-tree, faces-infant-birth. Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright');
const want = process.argv[2] || 'Keel', starts = [process.argv[3] || 'The Old Lion', process.argv[4] || 'The Fallen House'], years = parseInt(process.argv[5] || '0', 10);
const out = process.env.PRAETORIA_SHOTS || '/tmp/praetoria-shots', scale = parseFloat(process.env.PRAETORIA_SCALE || '2');
const slug = s => s.toLowerCase().replace(/^the /, '').replace(/[^a-z]+/g, '-');
const face = src => (src || '').includes('img/people/') ? src.replace(/^.*\//, '').replace(/_[a-z]+\.webp.*$/, '') : '';
(async () => {
  require('fs').mkdirSync(out, { recursive: true });
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale }); page.setDefaultTimeout(180000);
  // a person is a canvas put together from parts (js/people.js): what it says of itself, as a picture's name, or data:image for the stand-in
  await page.addInitScript(() => { window.srcOf = c => { let s = {}; try { s = JSON.parse(c?.dataset?.person || '{}'); } catch { } return !c ? '' : s.face ? `img/people/${s.face}_${s.band}.webp` : 'data:image'; }; });
  const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 200)));
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const wait = ms => page.waitForTimeout(ms);
  const click = (sel, text) => page.evaluate(([s, t]) => { const el = [...document.querySelectorAll(s)].find(e => !t || e.innerText.trim().startsWith(t)); if (el) el.click(); return !!el; }, [sel, text]);
  // a picture over the map at scale 2 waits on the map's next frame, which software drawing can take minutes to make on a busy machine:
  // the map is held still while the picture is taken (its frame stays on the screen), then let go
  const still = on => page.evaluate(on => { for (const g of (window.praetoriaSpace?.galaxies?.values() || [])) { if (on) g.disposed = true; else if (g.disposed) { g.disposed = false; requestAnimationFrame(g.loop); } } }, on).catch(() => {});
  const shot = async name => {
    await page.waitForFunction(() => !window.praetoriaPeople || praetoriaPeople.waiting() === 0, null, { timeout: 60000 }).catch(() => {});
    await page.evaluate(() => window.praetoriaPeople && praetoriaPeople.scan()); await wait(500); await still(true); await wait(400);
    try {
      for (let attempt = 1; attempt <= 3; attempt++) {
        try { await page.screenshot({ path: `${out}/${name}.png`, timeout: 120000 }); console.log('     saved ' + name + '.png' + (attempt > 1 ? ` (taken ${attempt} times)` : '')); return; }
        catch (e) { console.log(`     ${name}: ${e.message.split('\n')[0]}`); await wait(2000); }
      }
      console.log('     NOT SAVED ' + name);
    } finally { await still(false); }
  };
  // a start begun on a page that already holds a running saga asks first (Begin a new saga?): say yes
  const begin = async s => {
    await page.click('.scenario:has-text("' + s + '")'); await page.click('button.begin');
    for (let i = 0; i < 20 && !(await page.$('.gs-shell')); i++) { if (await page.$('[data-confirm=yes]')) { await page.click('[data-confirm=yes]'); break; } await wait(250); }
    await page.waitForSelector('.gs-shell', { timeout: 360000 }); await wait(2500); await closeAll();
  };
  const title = async (query = '') => {
    await page.goto(require('./address')(query), { waitUntil: 'networkidle', timeout: 360000 });
    if (!query) { await page.waitForSelector('.title-screen', { timeout: 360000 }); await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} }); }
  };

  // ---- 1. the creator
  await title();
  await click('.scenario.custom'); await page.waitForSelector('.workshop'); await click('.workshop .ui-tab', 'The face'); await wait(400);
  const names = await page.evaluate(() => [...document.querySelectorAll('.workshop .chips .chip')].map(e => e.innerText.trim()));
  check(names.includes(want), 'an ancestry called ' + want + ' is offered (' + names.slice(0, 8).join(', ') + ')');
  // before an ancestry is chosen the picker offers every face of the sex, each ancestry's under its name (choosing a face chooses its ancestry)
  const before = await page.evaluate(() => document.querySelectorAll('.fp-grid .face[data-ancestry]').length);
  check(before >= 15, 'before an ancestry is chosen, the picker offers every face (' + before + ')');
  await click('.workshop .chips .chip', want); await wait(500);
  const faces = await page.evaluate(() => document.querySelectorAll('.fp-grid .face[data-ancestry]').length); check(faces >= 2, 'two faces or more to choose from for ' + want + ' (' + faces + ')');
  await page.evaluate(() => { const f = [...document.querySelectorAll('.fp-grid .face[data-ancestry]')].filter(e => e.innerText.trim() === document.querySelector('.fr-picks .chip.on')?.innerText.trim()); if (f.length) f[Math.min(1, f.length - 1)].click(); }); await wait(600);
  const life = await page.evaluate(() => [...document.querySelectorAll('.fp-age canvas')].map(srcOf));
  check(life.length >= 4, 'the chosen face is shown across a life (' + life.length + ' ages)');
  check(new Set(life.map(face)).size === 1, 'the ages across a life are of one face');
  const chosen = face(life.find(s => /_adult\./.test(s)) || life[0]);
  check(await page.evaluate(c => { return srcOf(document.querySelector('.workshop .portrait canvas')).includes('/' + c + '_'); }, chosen), 'the preview wears the chosen face (' + chosen + ')');
  await shot('faces-workshop');
  // the family beside the face being chosen: brothers, sisters and children, none of them wearing it
  await click('.ws-modes .chip', 'No limit'); await click('.workshop .ui-tab', 'The family'); await wait(500);
  for (let i = 0; i < 6; i++) { await click('.workshop .fr-add button', 'Add a brother or sister'); await wait(150); }
  for (let i = 0; i < 4; i++) { await click('.workshop .fr-add button', 'Add a child'); await wait(150); }
  await wait(500); await page.evaluate(() => window.praetoriaPeople && praetoriaPeople.scan());
  const kin = await page.evaluate(() => [...document.querySelectorAll('.ws-kin-card:not(.dead) .portrait canvas')].map(srcOf));
  const wearing = kin.map(face).filter(f => f === chosen).length;
  check(kin.length >= 8 && wearing === 0, `none of the ${kin.length} relatives in the creator wears the face being chosen, ${chosen} (${wearing} do)`);
  await page.evaluate(() => document.querySelector('[data-kin-detail="sibling"]')?.scrollIntoView({ block: 'start' })); await wait(400);   // the brothers and sisters, grown, in view
  await shot('faces-family-tab');

  // ---- 2. two starts: the advisors, the court and the family tree
  // who the player is: the plate in the top bar; a plate of anyone else showing that face is a failure, unless they are dead
  const audit = async (where, label) => {
    const r = await page.evaluate(() => {
      const me = document.querySelector('.tb-ruler .portrait'); const pid = me && me.dataset.who; const mine = me ? srcOf(me.querySelector('canvas')) : '';
      const own = el => pid ? el.dataset.who === pid : !!el.closest('.tb-ruler, .tn.me, [data-you-portrait], .profile');
      const plates = [...document.querySelectorAll('.screen.window .portrait, .docked-win .portrait')].filter(e => !e.classList.contains('pf-empty'));
      return { pid, mine, plates: plates.map(e => ({ who: e.dataset.who || '', own: own(e), dead: e.classList.contains('dead'), src: srcOf(e.querySelector('canvas')), name: e.getAttribute('title') || e.querySelector('canvas')?.getAttribute('aria-label') || '' })) };
    });
    const mine = face(r.mine), living = r.plates.filter(p => !p.dead && !p.own && face(p.src));
    const others = living.filter(p => face(p.src) === mine);
    check(!!mine && others.length === 0, `${label}, ${where}: of ${living.length} plates of the living, none but the player's wears the player's face ${mine}` + (others.length ? ` (${others.map(p => p.name.replace(/ · open their profile/, '')).join(', ')} do)` : ''));
    const by = {}; for (const p of living) { const k = (p.who || p.name) + ''; by[face(p.src)] = by[face(p.src)] || new Set(); by[face(p.src)].add(k); }
    const twice = Object.entries(by).filter(([, s]) => s.size > 1).map(([f, s]) => `${f} ×${s.size}`);
    console.log(`     ${where}: ${Object.keys(by).length} faces among ${new Set(living.map(p => p.who || p.name)).size} people; worn twice or more: ${twice.join(', ') || 'none'}`);
    return { mine, living };
  };
  const closeAll = async () => { for (let i = 0; i < 10; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('.overlay .btn.primary') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await wait(300); } };
  const open = async (rail, tab) => { await page.evaluate(r => document.querySelector(`[data-rail="${r}"]`)?.click(), rail); await wait(1200); if (tab) { await page.evaluate(t => document.querySelector(`.ui-tab[data-tab="${t}"]`)?.click(), tab); await wait(900); } };
  // a start holds no post: each empty one is given, through its Appoint list, to the first who may take it (the council to the family,
  // the court to the commons who offer or the family), as a player would, so the advisors and the court have faces to look at
  const fill = async (rows, held) => {
    const roles = await page.evaluate(([r, h]) => [...document.querySelectorAll(r)].filter(e => !e.matches(h) && e.querySelector('.hs-appoint .ui-select-btn')).map(e => e.dataset.post || e.dataset.position), [rows, held]);
    let n = 0;
    for (const role of roles) {
      const opened = await page.evaluate(([r, role]) => { const e = [...document.querySelectorAll(r)].find(x => (x.dataset.post || x.dataset.position) === role); const b = e && e.querySelector('.hs-appoint .ui-select-btn'); if (b) b.click(); return !!b; }, [rows, role]);
      if (!opened) continue; await wait(400);
      const who = await page.evaluate(() => { const b = [...document.querySelectorAll('.ui-select.open .ui-menu button')].find(x => !/^cannot/.test(((x.querySelector('small') || {}).innerText || '').trim()) && !/Take it back/.test(x.innerText)); if (b) b.click(); return b ? b.innerText.split('·')[0].trim() : ''; });
      await wait(1000); if (who) n++;
    }
    return n;
  };
  for (const s of starts) {
    await title(); await begin(s);
    console.log(`${s}:`);
    await open('house', 'council'); console.log(`     the council: ${await fill('[data-post]', ':not(.empty)')} posts given`); await audit('the council', s); await shot(`faces-${slug(s)}-council`);
    await open('house', 'court'); console.log(`     the court: ${await fill('[data-position]', '[data-held="1"]')} places filled`); await audit('the court', s); await shot(`faces-${slug(s)}-court`);
    await open('house', 'household'); await audit('the household', s);
    await page.evaluate(() => document.querySelector('[data-close-window]')?.click()); await wait(500);
    await open('dynasty', 'tree'); const tree = await audit('the family tree', s); await shot(`faces-${slug(s)}-tree`);
    check(tree.living.length >= 2, `${s}: the family tree has faces`);
    await closeAll();
  }

  // ---- 3. the parts sheet: an infant has the drawn stand-in
  await title('?parts'); await page.waitForSelector('.pfs', { timeout: 120000 }); await wait(1200); await page.evaluate(() => window.praetoriaPeople && praetoriaPeople.scan()); await wait(500);
  const babe = await page.evaluate(() => { const p = [...document.querySelectorAll('.pfs .portrait')].find(e => /Livia/.test(e.getAttribute('title') || '')); return p ? srcOf(p.querySelector('canvas')) : null; });
  if (babe === null) console.log('     the parts sheet has no infant (an older build)'); else check(babe.startsWith('data:image') && !babe.includes('img/people/'), 'an infant on the parts sheet has the drawn stand-in, not a painted face');
  const sheet = await page.$('.pfs'); if (sheet) { await sheet.screenshot({ path: `${out}/faces-parts.png` }); console.log('     saved faces-parts.png'); }

  // ---- 4. an infant on the real screen
  if (years > 0) {
    const s = starts[0]; await title(); await begin(s);
    const turn = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
    let found = false, birth = false;
    for (let y = 0; y < years && !found; y++) {
      await closeAll(); const was = await turn();
      await page.evaluate(() => document.querySelector('button.endturn')?.click());
      for (let i = 0; i < 40 && (await turn()) === was; i++) { await wait(500); await page.evaluate(() => document.querySelector('[data-confirm=yes]')?.click()); }
      await wait(1500);
      for (let i = 0; i < 10; i++) {
        const f = await page.evaluate(() => ({ succ: !!document.querySelector('.epilogue.succession'), card: (document.querySelector('.mo-veil[data-moment]') || {}).dataset?.moment || '', brief: !!document.querySelector('[data-year-brief]') }));
        if (f.card === 'birth' && !birth) {
          birth = true; await page.waitForFunction(() => [...document.querySelectorAll('.mo-stage')].every(e => e.getAnimations().every(a => a.playState !== 'running')), null, { timeout: 15000 }).catch(() => {});
          const lead = await page.evaluate(() => { return srcOf(document.querySelector('.mo-who.lead .portrait canvas')); });
          check(lead.startsWith('data:image'), `year ${await turn()}: the newborn on the birth card has the drawn stand-in, not a child's face`);
          await shot('faces-infant-birth');
        }
        if (f.succ || f.card) { await page.keyboard.press('Enter'); await wait(800); continue; }
        if (f.brief) { await page.evaluate(() => document.querySelector('[data-brief-close]')?.click()); await wait(600); continue; }
        break;
      }
      await closeAll(); await open('dynasty', 'tree');
      const babes = await page.evaluate(() => [...document.querySelectorAll('.tn:not(.dead)')].filter(t => { const sub = (t.querySelector('.sub') || {}).innerText || ''; return /^[0-2]\b/.test(sub.trim()); }).map(t => srcOf(t.querySelector('.portrait canvas'))));
      if (babes.length) {
        found = true; check(babes.every(s => s.startsWith('data:image')), `year ${await turn()}: ${babes.length} infant${babes.length > 1 ? 's' : ''} on the family tree, each drawn swaddled, not painted as an older child`);
        await shot('faces-infant-tree');
      }
    }
    if (!found) console.log(`     no infant on the family tree of ${s} in ${years} years`);
  }

  console.log('console errors: ' + errors.length + ' ' + errors.slice(0, 2).join(' | ')); console.log(fails.length ? 'FAILED: ' + fails.join('; ') : 'faces: all checks passed');
  await browser.close(); process.exit(fails.length || errors.length ? 1 : 0);
})().catch(e => { console.error('FAILED ' + e.message.split('\n')[0]); process.exit(1); });
