// A duel fought blow by blow (docs/MILITARY.md, "Blade to blade"): the save's head has agreed to meet somebody of another house, and each blow is answered by what the figures say, to the end; then a bout in the
// yard with one of the house. A picture is taken in the middle of some of the beats, so that the blows can be looked at.
//   node duel.js save.json [win|kill|yield|out]      PRAETORIA_URL, PRAETORIA_SHOTS, PRAETORIA_W, PRAETORIA_H
const { chromium } = require('playwright'), fs = require('fs'), os = require('os'), path = require('path'); const [save, how = 'win'] = process.argv.slice(2);
const url = process.env.PRAETORIA_URL || 'http://localhost:8080/', shots = process.env.PRAETORIA_SHOTS, W = +(process.env.PRAETORIA_W || 1440), H = +(process.env.PRAETORIA_H || 810);
(async () => {
  const d = JSON.parse(fs.readFileSync(save, 'utf8')), w = d.World, me = w.Characters[w.ProtagonistId], foe = Object.values(w.Characters).filter(c => c.Alive !== false && c.Age > 24 && c.Age < 46 && c.HouseId && c.HouseId !== me.HouseId && w.Houses[c.HouseId] && c.Health > 60 && !/^(marauder|pirate|free|nation)/.test(c.HouseId)).sort((a, b) => a.Id < b.Id ? -1 : 1)[0];
  // the flag is written into the text of the save, and not into what was read of it: the game's random seeds are larger than this language's numbers can hold
  const text0 = fs.readFileSync(save, 'utf8'), flag = (how === 'win' ? 'duel:slight:' : 'duel:calling:') + foe.Id, file = path.join(os.tmpdir(), `duel-save-${how}.json`); fs.writeFileSync(file, text0.replace(/"WorldFlags"\s*:\s*\[/, m => m + JSON.stringify(flag) + ','));
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: W, height: H } }); let bad = 0; const errors = [];
  p.on('pageerror', e => errors.push(String(e))); p.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const ok = (c, what) => { console.log((c ? 'ok   ' : 'FAIL ') + what); if (!c) bad++; }, shot = n => shots ? p.screenshot({ path: `${shots}/duel-${how}-${n}.png` }) : 0, text = async s => (await p.locator(s).innerText()).replace(/\s+/g, ' ');
  await p.goto(url); await p.evaluate(() => { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); }); await p.waitForSelector('input[type=file]', { state: 'attached', timeout: 90000 }); await p.locator('input[type=file]').first().setInputFiles(file);
  async function fight(tag, wish) {
    await p.waitForSelector('[data-duel="brief"]', { timeout: 60000 }); await p.waitForFunction(() => window.praetoriaDuel && praetoriaDuel.see && praetoriaDuel.see(), null, { timeout: 60000 }); await p.waitForTimeout(1500); await shot(tag + '-brief'); console.log('     ' + await text('.du-say')); await p.click('[data-duel-begin]'); let n = 0; const said = [];
    while (n < 40 && await p.locator('.du-moves').count()) {
      if (wish === 'yield' && n === 2) { await p.click('[data-duel-yield]'); await p.waitForSelector('[data-duel="over"]'); break; } if (wish === 'out' && n === 1) { await p.click('[data-duel-leave]'); await p.waitForSelector('[data-duel="over"],[data-duel="mercy"]', { timeout: 90000 }); break; }
      const m = await p.$$eval('.du-move:not([disabled])', L => L.map(x => ({ m: x.dataset.blow, a: +x.dataset.touch, b: +x.dataset.touched, o: /balance/.test(x.innerText) })).sort((x, y) => (y.a - y.b + (y.o ? 18 : 0)) - (x.a - x.b + (x.o ? 18 : 0)))[0]); if (!m) { await p.waitForTimeout(100); continue; }
      said.push(await text('[data-duel-tell]')); if (n === 0) await shot(tag + '-tell'); await p.click(`.du-move[data-blow="${m.m}"]`); if (n < 6 && shots) { await p.waitForTimeout(420); await shot(`${tag}-b${n}`); } await p.waitForSelector('[data-busy="False"],[data-busy="false"],.du:not([data-busy])', { timeout: 20000 }); n++;
      if (await p.locator('.du-say .du-dim').count()) said.push(m.m + ': ' + await text('.du-say .du-dim'));
    }
    console.log('     ' + said.slice(0, 16).join('\n     ')); if (await p.locator('[data-duel-mercy]').count()) { await shot(tag + '-mercy'); console.log('     ' + await text('[data-duel-mercy]')); await p.click(wish === 'kill' ? '[data-duel-kill]' : '[data-duel-spare]'); }
    await p.waitForSelector('[data-duel="over"]', { timeout: 20000 }); await p.waitForTimeout(900); await shot(tag + '-end'); console.log('     ' + await text('[data-duel-end]')); ok(true, `${tag}: fought to its end in ${n} beats`); await p.click('[data-duel-done]'); await p.waitForSelector('.du', { state: 'detached' });
  }
  await fight('meet', how); await p.waitForTimeout(600); await shot('after'); ok(errors.length === 0, 'no errors on the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ').slice(0, 900) : '')); await b.close(); console.log(bad ? 'FAILED' : 'PASSED'); process.exit(bad ? 1 : 0);
})().catch(e => { console.log('FAIL ' + e.message.slice(0, 900)); console.log('FAILED'); process.exit(1); });
