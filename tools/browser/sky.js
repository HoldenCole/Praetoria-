// A fleet battle by itself, from the title page (docs/MILITARY.md, "A battle by itself"): chosen, fought to its end with cards and wing orders, and left.
//   node sky.js [battle id] [side 0|1]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright'); const [id = 'last_muster', side = '0'] = process.argv.slice(2);
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1440), H = +(process.env.PRAETORIA_H || 810);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [];
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/sky-${id}-${side}-${n}.png` }) : 0;
  await p.goto(url); await p.waitForSelector('[data-title-sky]', { timeout: 90000 }); await p.click('[data-title-sky]'); await p.waitForSelector('[data-sky-battle]'); await p.waitForTimeout(1200); await shot('list');
  await p.click(`[data-sky-battle="${id}"] [data-sky-side="${side}"]`); await p.waitForSelector('[data-fleet-back]'); await p.click('[data-fleet-back]'); await p.waitForSelector('[data-battle]'); await p.waitForTimeout(900); await shot('open');
  const low = () => p.evaluate(() => { const foot = document.querySelector('.battle-box .box-foot').getBoundingClientRect().top; return ['.bt-hand', '.bt-wings', '.bt-orders'].filter(s => { const e = document.querySelector(s); return e && e.getBoundingClientRect().bottom > foot + 1; }); });
  let r = 0, hidden = await low(); while (await p.locator('[data-battle-over="0"]').count() && r++ < 8) {
    const wings = p.locator('[data-wing-order][data-made]:not([disabled])'); for (let i = 0; i < Math.min(2, await wings.count()); i++) await wings.nth(i).click();
    const cards = p.locator('.bt-hand [data-tactic]:not([data-spent="1"]):not([aria-disabled="true"]):not([disabled])'); await cards.nth(r % Math.max(1, await cards.count())).click(); await p.waitForTimeout(1700); await shot(r + 'a'); await p.waitForTimeout(4000); await shot(r); hidden = hidden.concat(await low().catch(() => []));
  }
  ok(!hidden.length, 'every card, order and wing is on the screen' + (hidden.length ? ': hidden ' + [...new Set(hidden)] : '')); ok(await p.locator('[data-battle-over="1"]').count() === 1, `it is fought to its end in ${r} rounds`); console.log('     ' + (await p.locator('.bt-result h3').innerText()));
  await p.click('[data-battle-again]'); await p.waitForTimeout(500); if (await p.locator('[data-fleet-back]').count()) { await p.click('[data-fleet-back]'); await p.waitForTimeout(400); } ok(await p.locator('[data-battle-over="0"]').count() === 1, 'and can be fought again'); await p.click('[data-battle-close]'); await p.waitForTimeout(300); ok(await p.locator('[data-sky="choose"]').count() === 1, 'and left for the list');
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 700) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
