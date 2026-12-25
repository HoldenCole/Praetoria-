// The ground battle played in the page (docs/GROUND.md): opened from the title, commanded by clicks, to its end.
//   node ground.js [battle id] [side 0|1] [--quick: stop after two rounds]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright');
const [id = 'anvils_rest', side = '0'] = process.argv.slice(2).filter(a => !a.startsWith('--')), quick = process.argv.includes('--quick');
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1600), H = +(process.env.PRAETORIA_H || 1000);
(async () => {
  const b = await chromium.launch(), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [];
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/ground-${n}.png` }) : 0;
  await p.goto(url); await p.waitForSelector('[data-title-ground]', { timeout: 90000 }); await p.click('[data-title-ground]'); await p.waitForSelector('[data-ground-battle]');
  ok(await p.locator('[data-ground-battle]').count() >= 4, 'the page offers four battles or more'); await p.waitForTimeout(1500); await shot('choose');
  await p.click(`[data-ground-battle="${id}"] [data-ground-side="${side}"]`); await p.waitForSelector('[data-ground="field"]'); await p.waitForTimeout(1500);
  const foe = side === '0' ? 'd' : 'a', me = side === '0' ? 'a' : 'd', WAYS = {"anvils_rest": [[0, 1], [0, 2], [1, 4], [2, 4], [2, 3], [3, 5], [4, 5]], "terraces": [[0, 1], [0, 2], [0, 4], [1, 3], [1, 4], [2, 6], [3, 5], [4, 5], [4, 6]], "cold_dock": [[0, 1], [0, 2], [1, 3], [2, 4], [3, 4], [2, 3]], "generals_road": [[0, 1], [0, 3], [0, 2], [1, 3], [1, 4], [3, 2], [3, 5], [2, 6], [4, 5], [3, 6], [5, 6]]}[id], ROADS = [0, 1, 2, 3, 4, 5, 6].map(q => WAYS.filter(w => w.includes(q)).map(w => w[0] === q ? w[1] : w[0]));   // as GroundMaps.cs has them
  const read = () => p.evaluate(() => ({ posts: [...document.querySelectorAll('[data-post]')].map(e => +e.dataset.holder), co: [...document.querySelectorAll('[data-company]')].map(e => ({ id: e.dataset.company, men: +e.dataset.men, at: +e.dataset.at, guns: e.classList.contains('guns') })), state: document.querySelector('[data-ground]').dataset.ground, will: [...document.querySelectorAll('[data-will]')].map(e => +e.dataset.will) }));
  const press = sel => p.evaluate(s => document.querySelector(s).click(), sel);
  const over = await p.evaluate(() => { const r = [...document.querySelectorAll('[data-post]')].map(e => e.getBoundingClientRect()), f = document.querySelector('.gd-foot').getBoundingClientRect().top, h = document.querySelector('.gd-head').getBoundingClientRect(); return { low: Math.round(f - Math.max(...r.map(x => x.bottom))), wide: document.documentElement.scrollWidth - innerWidth }; });
  ok(over.low > -30, `every post stands above the foot of the screen (${over.low}px)`); ok(over.wide <= 0, 'nothing runs off the side'); await shot('start');
  // a press with the mouse itself, once, so that nothing lies over the companies
  let s = await read(); const first = s.co.find(c => c.id[0] === me && !c.guns && c.men > 0); await p.locator(`[data-company="${first.id}"]`).click({ timeout: 5000 }).catch(e => ok(false, 'a company can be pressed: ' + e.message.split('\n')[0]));
  ok(await p.locator('.gd-post.aim').count() === ROADS[first.at].length, `the posts ${first.id} can reach are lit`); await shot('picked'); await p.keyboard.press('Escape');
  for (let r = 1; r <= 8; r++) {
    s = await read(); if (s.state !== 'field') break; let given = 0;
    if (r === 1) { // a press with the mouse picks a company, and Escape puts it down again
      const at = await p.evaluate(m => { for (const e of document.querySelectorAll('[data-company]')) { if (e.dataset.company[0] !== m) continue; const b = e.querySelector('.gd-hit').getBoundingClientRect(), x = b.left + b.width / 2, y = b.top + b.height * .4; if (document.elementFromPoint(x, y)?.closest('[data-company]') === e) return [x, y]; } }, me);
      await p.mouse.click(...at); await p.waitForTimeout(250); const was = await p.locator('.gd-co.picked').count(); await p.keyboard.press('Escape'); await p.waitForTimeout(250); ok(was === 1 && await p.locator('.gd-co.picked').count() === 0, 'a mouse press picks a company and Escape puts it down'); }
    // every company of ours can be reached with a mouse, and nobody dead is still there to be pressed
    const reach = await p.evaluate(m => [...document.querySelectorAll('[data-company]')].map(e => { const r = e.querySelector('.gd-hit').getBoundingClientRect(); let n = 0; for (const fx of [.2, .35, .5, .65, .8]) for (const fy of [.2, .4, .6, .8]) if (document.elementFromPoint(r.left + r.width * fx, r.top + r.height * fy)?.closest('[data-company]') === e) n++; return { id: e.dataset.company, men: +e.dataset.men, n }; }), me);
    ok(reach.every(c => c.men > 0), `round ${r}: nobody dead is left on the field`); const least = reach.filter(c => c.id[0] === me).sort((x, y) => x.n - y.n)[0]; ok(!least || least.n >= 6, `round ${r}: every company can be pressed (the least by ${least?.n} points of 20)`);
    if (r === 1 && await p.locator('[data-ground-sky]').count()) { await p.click('[data-ground-sky]'); const t = s.posts.map((_, q) => q).sort((x, y) => s.co.filter(c => c.id[0] === foe && c.at === y && c.men > 0).length - s.co.filter(c => c.id[0] === foe && c.at === x && c.men > 0).length)[0]; await press(`[data-post="${t}"]`); }
    for (const c of s.co.filter(c => c.id[0] === me && c.men > 0)) {
      const want = ROADS[c.at].filter(q => c.guns ? s.co.some(e => e.id[0] === foe && e.at === q && e.men > 0) : s.posts[q] !== +side).sort((x, y) => s.co.filter(e => e.id[0] === foe && e.at === x && e.men > 0).length - s.co.filter(e => e.id[0] === foe && e.at === y && e.men > 0).length)[0];
      if (want == null || given >= 4 || side === '1' && r % 2) continue;
      await press(`[data-company="${c.id}"]`); await p.waitForTimeout(40); if (!await p.locator('.gd-co.picked').count()) continue; await press(`[data-post="${want}"]`); await p.waitForTimeout(40); given++; await p.keyboard.press('Escape');
    }
    const label = await p.locator('.gd-orders').innerText(), odds = await p.locator('[data-odds]').evaluateAll(e => e.map(x => x.dataset.odds)); if (r === 1) await shot('orders'); if (r === 2) await shot('orders-2');
    ok(await p.locator('[data-ground-play]').isEnabled(), `round ${r}: ${label.toLowerCase()} given; chances ${odds.join(', ') || 'none'}; will ${s.will.join(' to ')}`); await p.click('[data-ground-play]');
    if (r <= 2) { let n = 0; for (let t = 0; t < 60 && await p.locator('[data-say]').count(); t++) { await p.waitForTimeout(350); if (n < 5 && await p.locator('.gd-burst').count()) { await shot(`fight-${r}-${n++}`); await p.waitForTimeout(700); } } } else await p.waitForTimeout(300);
    if (await p.locator('[data-ground-skip]').count()) await p.click('[data-ground-skip]').catch(() => 0);
    await p.waitForFunction(() => !document.querySelector('[data-say]'), null, { timeout: 60000 }); const log = await p.locator('[data-ground-log] li').allInnerTexts(); if (log.length) console.log('     ' + log.join('\n     ')); if (r === 2) await shot('log'); if (quick && r === 2) break;
  }
  if (!quick) { ok(await p.locator('[data-ground-end]').count() === 1, 'the battle comes to an end'); console.log('     ' + (await p.locator('.gd-end').innerText()).replace(/\n/g, ' ')); await shot('end'); await p.click('[data-ground-again]'); await p.waitForSelector('[data-ground="field"]'); ok(true, 'it can be fought again'); }
  ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 400) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 500)); console.log('FAILED'); process.exit(1); });
