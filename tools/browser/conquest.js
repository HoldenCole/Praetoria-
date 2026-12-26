// A war by itself played in the page (docs/CONQUEST.md): chosen from the title, played season by season to its end, saved and gone on with.
//   node conquest.js [side 0|1] [--sky: the first battle in the sky by hand] [--ground: the first on the ground by hand] [--short: three seasons] [--war=id]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright');
const [side = '0'] = process.argv.slice(2).filter(a => !a.startsWith('--')), has = f => process.argv.includes('--' + f);
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1600), H = +(process.env.PRAETORIA_H || 1000);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [], took = Date.now();
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/war${side}-${name}${n}.png` }) : 0, is = s => p.locator(s).count(), seen = {}, war = (process.argv.find(a => a.startsWith('--war=')) || '--war=anvils_rest').slice(6), name = war === 'anvils_rest' ? '' : war + '-';
  const once = async (n, wait = 500) => { if (seen[n]) return; seen[n] = 1; await p.waitForTimeout(wait); await shot(n); };
  await p.goto(url); await p.waitForSelector('[data-title-conquest]', { timeout: 90000 }); await p.click('[data-title-conquest]'); await p.waitForSelector('[data-war-side]'); await p.click(`[data-war-show="${war}"]`); await p.waitForSelector(`[data-war="${war}"]`); await once('choose', 1500);
  await p.click(`[data-war-side="${side}"]`); await p.waitForSelector('[data-war-brief]'); await once('brief', 1200); await p.click('[data-war-begin]'); const state = () => p.evaluate(() => { const e = document.querySelector('.cq'); return { at: e.dataset.conquest, season: +e.dataset.season, turn: +e.dataset.turn, busy: e.dataset.busy != null && e.dataset.busy !== 'False' }; });
  let bySky = has('sky'), byGround = has('ground'), last = 0, fights = 0; const said = new Set(), odds = []; let s = await state();
  while (s.at === 'map' && Date.now() - took < 280000 && !(has('short') && s.season > 3)) {
    s = await state(); if (s.at !== 'map') break; for (const l of await p.locator('[data-war-log] p').allInnerTexts()) said.add(l);
    if (await is('[data-war-report]')) { await once('report'); await p.click('[data-war-report-close]'); await p.waitForTimeout(150); continue; }
    if (s.busy) { await p.waitForTimeout(300); continue; }
    if (await is('[data-fight]')) {
      const f = p.locator('[data-fight]').first(), kind = await f.getAttribute('data-fight'), k = +await f.getAttribute('data-odds'); odds.push(`${kind} ${k}`); await once('fight-' + kind); fights++;
      if (kind === 'sky' && bySky) {
        bySky = false; await p.click('[data-fight-take]'); await p.waitForSelector('[data-fleet-back]'); await p.click('[data-fleet-back]'); await p.waitForSelector('[data-battle]'); await p.waitForTimeout(900); await shot('sky-0'); let r = 0;
        // no tooltip lies over another thing that can be pressed
        let worst = 0, where = ''; for (const q of ['[data-wing-order]', '[data-wing-flag]', '[data-tactic]']) for (const h of await p.locator(q).elementHandles()) { const bx = await h.boundingBox(); if (!bx) continue; await p.mouse.move(bx.x + bx.width / 2, bx.y + bx.height / 2, { steps: 3 }); await p.waitForTimeout(650); const c = await h.evaluate(e => { const t = document.querySelector('.gtip'); if (!t) return -1; const a = t.getBoundingClientRect(); let n = 0; for (const x of document.querySelectorAll('[data-battle] button')) { if (x.contains(e) || e.contains(x)) continue; const r = x.getBoundingClientRect(), w = Math.min(a.right, r.right) - Math.max(a.left, r.left), v = Math.min(a.bottom, r.bottom) - Math.max(a.top, r.top); if (w > 2 && v > 2) n += w * v / (r.width * r.height); } return n; }); if (c > worst) { worst = c; where = await h.evaluate(e => e.innerText || e.getAttribute('aria-label')); await shot('tip'); } }
        ok(worst < .35, `a tooltip in the battle hides at most ${worst.toFixed(2)} of a button${where ? ' (' + where.trim() + ')' : ''}`); await p.mouse.move(5, 5);
        while (await p.locator('[data-battle][data-battle-over="0"]').count() && r++ < 8) { await p.locator('[data-tactic]:not([disabled])').first().click(); await p.waitForTimeout(5600); if (r === 1) await shot('sky-1'); }
        ok(await is('[data-battle][data-battle-over="1"]') === 1, 'a battle in the sky is fought to its end by hand'); await shot('sky-end'); await p.click('[data-battle-close]'); await p.waitForTimeout(300); ok(!await is('[data-battle]'), 'and gives way to the map'); continue;
      }
      if (kind !== 'sky' && byGround && k > 25) {
        byGround = false; await p.click('[data-fight-take]'); await p.waitForSelector('[data-ground="field"]'); await p.waitForFunction(() => window.praetoriaGround.see(), null, { timeout: 20000 }); await p.waitForTimeout(900); await shot('ground-0'); await p.click('[data-ground-begin]'); await p.waitForTimeout(6000); await shot('ground-1'); await p.waitForTimeout(16000); await shot('ground-2');
        await p.click('.gd-field > .ui-close'); await p.waitForSelector('[data-ground-leave]'); await shot('ground-ask'); await p.click('[data-ground-leave]'); await p.waitForSelector('[data-ground-end]', { timeout: 20000 }); ok(true, 'a landing is begun by hand and left to its captain'); await shot('ground-end'); await p.click('[data-ground-done]'); await p.waitForTimeout(300); continue;
      }
      await p.click(kind === 'land' && k < 35 ? '[data-fight-off]' : '[data-fight-leave]'); await p.waitForTimeout(200); continue;
    }
    // spend first: a fleet at home gets the best ship and company there is supply for; then the best move that shows
    if (s.season !== last) {
      last = s.season; for (const f of await p.locator('[data-fleet-card]:not([disabled])').elementHandles()) {
        await f.click(); await p.waitForTimeout(120); await once('fleet'); for (const t of ['cruiser', 'frigate', 'line']) if (await is(`[data-panel="fleet"] [data-buy="${t}"]:not([disabled])`)) { await p.click(`[data-panel="fleet"] [data-buy="${t}"]`); await p.waitForTimeout(80); }
        const ways = await p.locator('[data-can]').evaluateAll(L => L.map(e => ({ id: e.dataset.world, t: e.dataset.can, o: e.dataset.owner, prize: e.classList.contains('prize'), seat: e.classList.contains('seat') }))); if (!ways.length) { await p.keyboard.press('Escape'); continue; }
        const worth = w => { const m = w.t.match(/(\d+)/); return (w.t.startsWith('Take') || w.t.startsWith('They') ? 70 : m ? +m[1] : w.t.startsWith('Lie') ? 30 : 5) + (w.prize ? 18 : 0) + (w.seat && w.o !== side ? 15 : 0); }; const best = ways.sort((a, b) => worth(b) - worth(a))[0];
        if (worth(best) > 45) { await p.waitForTimeout(300); await p.click(`[data-world="${best.id}"] .cq-way`); await p.waitForTimeout(250);
          if (!seen.undone && await is('[data-move-back]')) { seen.undone = 1; await shot('back'); await p.click('[data-move-back]'); await p.waitForTimeout(250); ok(await is(`[data-world="${best.id}"][data-can]`) === 1 && !await is('[data-fight]') && !await is('[data-move-back]'), 'a move is taken back, and the fleet can go again'); await p.click(`[data-world="${best.id}"] .cq-way`); await p.waitForTimeout(250); } await once('moved', 1200); break; } await p.keyboard.press('Escape');
      }
      if (s.season === 2 && !await is('[data-fight]')) { await p.keyboard.press('Escape'); await p.click(`[data-world="${war === 'crown' ? 'tern' : 'anvils_rest'}"] .cq-globe`); await once('world'); await p.keyboard.press('Escape'); }
      continue;
    }
    await p.click('[data-end-season]'); await p.waitForTimeout(700); await once('enemy', 200);
    if (s.season === 2 && !seen.kept) { seen.kept = 1; await p.waitForFunction(() => document.querySelector('.cq').dataset.busy == null || document.querySelector('.cq').dataset.busy === 'False', null, { timeout: 15000 }); const was = await p.locator('[data-supply]').getAttribute('data-supply'); await p.click('.cq-field > .ui-close'); await p.waitForSelector('[data-war-continue]'); await once('kept'); await p.click('[data-war-continue]'); await p.waitForSelector('[data-conquest="map"]'); ok(await p.locator('[data-supply]').getAttribute('data-supply') === was, 'the war is kept, and gone on with'); }
  }
  if (await is('[data-war-report]')) await p.click('[data-war-report-close]');
  s = await state(); console.log('     ' + [...said].join('\n     ')); console.log('     odds met: ' + odds.join(', ')); ok(said.size > 6, `${said.size} things were told, ${fights} battles, ${Math.round((Date.now() - took) / 1000)} s`);
  if (!has('short')) { ok(s.at === 'over' && await is('[data-war-end]') === 1, `the war comes to an end in season ${s.season}`); await once('end', 1500); console.log('     ' + (await p.locator('[data-war-end]').innerText()).replace(/\n+/g, ' / ')); }
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 700) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
