// A landing in the war played in the page (docs/GROUND.md, "A landing in the war"), from a save that the tools write: dotnet run --project src/Tools -- warsave --shape storm|held --save war.json
//   node landing.js war.json [--leave]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright'); const file = process.argv[2], leave = process.argv.includes('--leave'), name = require('path').basename(file, '.json') + (leave ? '-left' : '');
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1600), H = +(process.env.PRAETORIA_H || 1000);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [];
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/${name}-${n}.png` }) : 0, is = s => p.locator(s).count();
  await p.goto(url); await p.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} });
  await p.waitForSelector('input[type=file]', { state: 'attached', timeout: 90000 }); await p.locator('input[type=file]').first().setInputFiles(file); await p.waitForSelector('.gs-shell', { timeout: 60000 }); await p.waitForTimeout(2500); await shot('desk');
  // the report of it, its alert, or its line in the war's page: any of them leads there
  const alert = p.locator('[data-alert-go^="landing:"], [data-go^="landing:"]').first(); if (await alert.count()) { await alert.click(); } else { console.log('     no alert found: by the letter'); const L = p.locator('text=The landing at').first(); await L.click(); await p.waitForTimeout(800); await shot('letter'); await p.click('[data-question-go^="landing:"]'); }
  await p.waitForSelector('[data-landing]'); await p.waitForTimeout(900); await shot('window'); const odds = +await p.getAttribute('[data-landing-chance]', 'data-landing-chance'); ok(odds > 0 && odds < 100, `the staff gives ${odds} in 100`);
  const low = await p.evaluate(() => { const f = document.querySelector('[data-landing-fight]').getBoundingClientRect(); return f.bottom <= innerHeight; }); ok(low, 'its buttons are on the screen');
  const faces = await is('[data-landing-lead]'); if (faces > 1) { const other = p.locator('[data-landing-lead][aria-pressed="false"]').first(); await other.click(); await p.waitForTimeout(300); ok(await is('[data-landing-lead][aria-pressed="true"]') === 1, `one of ${faces} is named to lead it`); }
  if (await is('[data-landing-surgeons]:not([disabled])')) { await p.click('[data-landing-surgeons]'); await p.waitForTimeout(300); ok(!await is('[data-landing-surgeons]'), 'surgeons are sent'); }
  if (leave) await p.click('[data-landing-leave]');
  else {
    await p.click('[data-landing-fight]'); await p.waitForSelector('[data-ground-begin]'); await p.waitForTimeout(3500); await shot('brief'); await p.click('[data-ground-begin]'); await p.waitForTimeout(6000); await shot('field');
    await p.click('.gd-field > .ui-close'); await p.waitForSelector('[data-ground-leave]'); await p.click('[data-ground-leave]'); await p.waitForSelector('[data-ground-end]', { timeout: 20000 }); await p.waitForTimeout(400); await shot('end'); await p.click('[data-ground-done]');
  }
  await p.waitForSelector('[data-landing-over="1"]', { timeout: 20000 }); await p.waitForTimeout(500); await shot('told'); console.log('     ' + (await p.locator('.land-told').innerText()).replace(/\n+/g, '\n     '));
  await p.click('[data-landing-close]'); await p.waitForTimeout(600); ok(!await is('[data-landing]'), 'and the war goes on'); await shot('after');
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 700) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
