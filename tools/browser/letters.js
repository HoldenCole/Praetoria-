// The letters an agent writes home (docs/LIFE.md, "Schemes"): sets an agent on somebody from a saved game or a fresh one, ends years until a letter comes, reads it and answers it.
//   node letters.js [save.json | "The Old Lion"]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright'); const arg = process.argv[2] || 'The Old Lion', save = arg.endsWith('.json');
const shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1440), H = +(process.env.PRAETORIA_H || 810);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = []; p.on('pageerror', e => errors.push(String(e))); p.setDefaultTimeout(60000);
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/letters-${n}.png` }) : 0, js = (f, a) => p.evaluate(f, a);
  await p.addInitScript(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} }); await p.goto(process.env.PRAETORIA_URL || 'http://localhost:8080/');
  if (save) { await p.waitForSelector('input[type=file]', { state: 'attached' }); await p.locator('input[type=file]').first().setInputFiles(arg); } else { await p.click(`.scenario:has-text("${arg}")`); await p.click('button.begin'); } await p.waitForSelector('.gs-shell'); await p.waitForTimeout(2000);
  const rail = n => js(n => [...document.querySelectorAll('.rail-btn')].find(e => e.innerText.trim() === n)?.click(), n), tidy = async () => { for (let i = 0; i < 12; i++) { if (!await js(() => { const c = document.querySelector('[data-confirm=yes],[data-outcome-ok],.win-close,.overlay .btn.primary'); c?.click(); return !!c; })) break; await p.waitForTimeout(250); } };
  await tidy(); await rail('Houses'); await p.waitForTimeout(700); let begun = '';
  for (let i = 0; i < 12 && !begun; i++) {
    await js(() => [...document.querySelectorAll('.ui-tabs .ui-tab')].find(t => t.innerText.trim().startsWith('The standings'))?.click()); await p.waitForTimeout(400); if (!await js(i => { const r = [...document.querySelectorAll('.standings tbody tr')].filter(r => !r.classList.contains('mine'))[i]; r?.click(); return !!r; }, i)) break; await p.waitForTimeout(700);
    const m = p.locator('.hu-person button:visible', { hasText: /^\s*Agents/ }).first(); if (!await m.count()) continue; await m.click(); await p.waitForTimeout(400); await shot('menu');
    begun = await js(() => { const o = [...document.querySelectorAll('button')].find(x => /^Befriend/.test(x.innerText.trim()) && !x.disabled); const t = o?.innerText.replace(/\s+/g, ' ').trim() || ''; o?.click(); return t; }); await p.waitForTimeout(500); if (!begun) await p.keyboard.press('Escape');
  }
  ok(begun, 'an agent is set on somebody: ' + begun); let came = false;
  for (let y = 0; y < 4 && !came && begun; y++) {
    await tidy(); const was = await p.$eval('[data-turn]', e => +e.dataset.turn); await js(() => document.querySelector('button.endturn')?.click());
    for (let i = 0; i < 90 && await p.$eval('[data-turn]', e => +e.dataset.turn) === was; i++) { await p.waitForTimeout(500); await js(() => document.querySelector('[data-confirm=yes]')?.click()); } await p.waitForTimeout(1500); await tidy();
    came = await js(() => { const r = document.querySelector('[data-question^="agent"]'); r?.click(); return !!r; });
  }
  ok(came, 'a letter comes'); if (came) {
    await p.waitForSelector('.ev-win .choice'); await p.waitForTimeout(900); await shot('card'); console.log('     ' + (await p.locator('.ev-win').innerText()).replace(/\s+/g, ' ').slice(0, 1500)); ok(await p.locator('.ev-win .choice').count() === 3, 'there are three ways on');
    await p.locator('.ev-win .choice').first().click(); await p.waitForTimeout(1200); await shot('answered'); ok(await p.locator('.ev-win.answered').count() === 1, 'and one is chosen');
  }
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 600) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
