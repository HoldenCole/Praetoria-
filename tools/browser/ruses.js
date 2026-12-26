// Ruses of war played in the page (docs/MILITARY.md, "Ruses of war"), from a save that the tools write: dotnet run --project src/Tools -- warsave --shape storm|sky --save war.json
//   node ruses.js war.json      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright'); const file = process.argv[2], name = 'ruses-' + require('path').basename(file, '.json');
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1440), H = +(process.env.PRAETORIA_H || 810);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [];
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); }); p.setDefaultTimeout(12000);
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/${name}-${n}.png` }) : 0, is = s => p.locator(s).count();
  await p.goto(url); await p.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} });
  await p.waitForSelector('input[type=file]', { state: 'attached', timeout: 90000 }); await p.locator('input[type=file]').first().setInputFiles(file); await p.waitForSelector('.gs-shell', { timeout: 60000 }); await p.waitForTimeout(2000);
  const go = async (re, sel) => { const hit = await p.evaluate(r => { const e = [...document.querySelectorAll('.alert-list .ol-alert')].find(e => new RegExp(r).test(e.textContent)); e?.click(); return !!e; }, re); if (hit) await p.waitForSelector(sel); await p.waitForTimeout(700); return hit; };
  const told = async what => { await p.waitForSelector('[data-ruse-told]'); await p.waitForTimeout(500); await shot('told-' + what); console.log(`     ${what}, ${await p.getAttribute('[data-ruse-told]', 'data-ruse-end')}: ` + (await p.locator('.rz-did').innerText()).replace(/\n+/g, ' ')); await p.click('[data-ruse-close]'); await p.waitForTimeout(400); };
  if (name.includes('sky') && await go('^Battle at .*are joined', '.box-veil[data-battle]')) {
    await shot('battle'); ok(await is('[data-ruse-call]') === 2, 'two ruses may be sprung in the battle');
    await p.click('[data-ruse-call="signals"]'); await told('signals'); ok(await p.getAttribute('[data-read]', 'data-read-in') === '10', 'the book is open'); await p.click('[data-ruse-call="feint"]'); await told('feint'); await shot('battle-after');
    console.log('     ' + (await p.locator('[data-read]').innerText())); ok(await is('[data-ruse-call]') === 0, 'and both are spent');
  } else {
    if (await go('companies are ashore', '[data-landing]')) { const odds = () => p.getAttribute('[data-landing-chance]', 'data-landing-chance'), was = +await odds(); await shot('landing'); await p.click('[data-ruse-call="gate"]'); await told('gate'); const now = +await odds(); ok(now > was, `the gate takes the landing from ${was} to ${now}`); await p.keyboard.press('Escape'); await p.waitForTimeout(400); }
    ok(await go('^A ruse is ready', '[data-ruses]'), 'an alert leads to the ruses'); await shot('page'); const yard = p.locator('[data-spring="yard"]'); if (await yard.isEnabled()) { await yard.click(); await told('yard'); } else { console.log('     ' + await yard.getAttribute('title')); await p.click('[data-drop="yard"]'); await p.waitForTimeout(400); }
    ok(await is('[data-ruse]') === 0, 'both are spent'); await p.locator('.rz-grid').scrollIntoViewIfNeeded(); await shot('cards'); await p.click('[data-ruse-kind="colours"]'); await p.waitForSelector('[data-ruse-plan]'); await shot('plan'); const lay = p.locator('[data-ruse-lay]'); ok(await lay.isEnabled(), 'another may be laid');
    await p.locator('[data-ruse-lead]').nth(1).click(); await p.waitForTimeout(300); await lay.scrollIntoViewIfNeeded(); await shot('plan-foot'); await lay.click(); await p.waitForTimeout(500); ok(await is('[data-ruse="colours"][data-ruse-ready="0"]') === 1, 'and is in hand'); await shot('laid');
  }
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 700) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
