// Numbers that agree (docs/STEAM_REVIEW.md 8; docs/MONEY.md, "Which year a figure belongs to"): plays a few years of The Old Lion and
// The New Man and checks on the screen that one thing is shown as one number.
//   - the top bar: each store's small figure is the year ahead, said in words on the bar, and equals the last line of its tooltip, which
//     its other lines add up to;
//   - the year in brief: the treasury over the year just ended in three parts that add up to its change, the plinth's change the same,
//     "your own acts" exactly what was bought on the Exchange that year less any loan taken, and the top bar's figure named as the year
//     ahead;
//   - the House window: what the house clears a year adds up from the ledger's lines, the year ahead is that less this year only, and
//     the plinth, the lede, the Estate's land section and the top bar give the same figures; in debt (The New Man borrows in his first
//     year) the lede's figures before the loan's instalment and after it;
//   - the Exchange, for helium-3: the market's price, what you pay a unit and what you get for one, each with whose it is, the same in the
//     row, its tooltip and the order bar; you pay no less than you get; a lot is the unit's price times the count, to the credit;
//   - the purse: 20,000 moved from the treasury into the head's purse and back, each in three clicks or fewer (The New Man is begun with
//     the full treasury, so there is 20,000 to move).
//
//   node numbers.js [years] [shots]     the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// With `shots`, pictures numbers-*.png go to PRAETORIA_SHOTS at PRAETORIA_SCALE (default 1). Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright'); const path = require('path');
const years = +(process.argv[2] || 3), pictures = process.argv.includes('shots');
const shots = process.env.PRAETORIA_SHOTS || path.join(__dirname, 'shots'); const scale = +(process.env.PRAETORIA_SCALE || 1);
require('fs').mkdirSync(shots, { recursive: true });
// a figure as the screen writes it: "2,794", "−200", "+1,000" (the true minus)
const num = s => { const m = String(s ?? '').replace(/−/g, '-').replace(/,/g, '').match(/[-+]?\d+/); return m ? +m[0] : NaN; };
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); return ok; };
  for (const [scenario, boost] of [['The Old Lion', ''], ['The New Man', 'full_treasury']]) {
    const page = await browser.newPage({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale }); page.setDefaultTimeout(240000);
    const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
    const wait = ms => page.waitForTimeout(ms); const has = async sel => (await page.locator(sel).count()) > 0;
    const tag = scenario.replace(/^The /, '').toLowerCase().replace(/\s+/g, '-');
    const shot = async (name, clip) => { if (pictures) { await page.screenshot({ path: path.join(shots, `numbers-${tag}-${name}.png`), clip, timeout: 400000 }); console.log(`  saved numbers-${tag}-${name}.png`); } };
    console.log(`\n== ${scenario}${boost ? ' (begun with ' + boost.replace('_', ' ') + ')' : ''}`);
    await page.goto(require('./address')(), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 180000 });
    await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); localStorage.removeItem('praetoria.brief.every'); } catch (e) {} });
    await page.click(`.scenario:has-text("${scenario}")`);
    if (boost) { await page.click(`[data-boost=${boost}]`); await wait(300); }
    await page.click('button.begin'); await page.waitForSelector('.topbar', { timeout: 180000 }); await wait(2500);
    const turn = () => page.evaluate(() => +(document.querySelector('[data-turn]')?.dataset.turn || -1));
    const closeWindows = async () => { for (let i = 0; i < 6; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await wait(200); } };
    const tipOf = sel => page.evaluate(s => { const e = document.querySelector(s); return e ? (e.getAttribute('title') || e.dataset.tip || '') : null; }, sel);
    const open = async (rail, tab) => { await closeWindows(); await page.click(`[data-rail=${rail}]`); await wait(1200); if (tab) { await page.click(`[data-tab=${tab}]`); await wait(900); } };

    // ---- the top bar: the small figure of each store is the year ahead, and its tooltip adds up to it
    const bar = async y => {
      const stores = await page.evaluate(() => [...document.querySelectorAll('.topbar .res[data-res]')].map(e => ({ res: e.dataset.res, d: (e.querySelector('small.d') || {}).innerText || '0', tip: e.getAttribute('title') || e.dataset.tip || '' })));
      const words = await page.evaluate(() => (document.querySelector('.topbar [data-year-ahead]') || {}).innerText || '');
      check(/year\s*ahead/i.test(words), `year ${y}: the bar says in words that its small figures are the year ahead ("${words.replace(/\s+/g, ' ')}")`);
      let credits = null;
      for (const s of stores) {
        const lines = s.tip.split('\n'); const total = lines.find(l => /^The year ahead: /.test(l)); const fx = lines.filter(l => /^\[[\w-]+\] .+ = [−+\-]?[\d,]+$/.test(l)).map(l => num(l.split(' = ').pop()));
        const said = total ? num(total) : (/nothing adds to it or takes from it/.test(s.tip) ? 0 : NaN);
        check(said === num(s.d), `year ${y}: ${s.res}: the small figure ${s.d} is the tooltip's year ahead (${total || 'nothing moves it'})`);
        if (fx.length) check(fx.reduce((a, b) => a + b, 0) === said, `year ${y}: ${s.res}: its ${fx.length === 1 ? "one line adds" : fx.length + " lines add"} up to ${said}`);
        if (s.res === 'credits') credits = num(s.d);
      }
      return credits;
    };
    // ---- the year in brief: the treasury over the year just ended, in three parts that add up
    const brief = async (y, spent, aheadWas) => {
      if (!await has('[data-year-brief]')) { console.log(`year ${y}: no year in brief to read`); return; }
      const b = await page.evaluate(() => {
        const parts = [...document.querySelectorAll('[data-brief-part]')].map(e => ({ by: +e.dataset.by, shown: e.innerText, what: (e.previousElementSibling || {}).innerText || '' }));
        const ch = document.querySelector('[data-brief-change]'); const fig = document.querySelector('.ui-fig[data-brief-stock=credits] .d');
        const ah = document.querySelector('[data-brief-ahead]'); const sec = document.querySelector('[data-brief-treasury]');
        return { parts, change: ch ? +ch.dataset.briefChange : null, changeShown: ch ? ch.innerText : '', plinth: fig ? fig.innerText : '', ahead: ah ? ah.innerText : '', aheadBy: ah ? +ah.dataset.briefAhead : null, title: sec ? sec.innerText.split('\n')[0] : '' };
      });
      if (!check(b.parts.length === 3, `year ${y}: the brief gives the treasury in three parts (${b.parts.map(p => p.what.trim() + ' ' + p.shown).join(' · ')})`)) return;
      check(b.parts.reduce((a, p) => a + p.by, 0) === b.change && b.parts.reduce((a, p) => a + num(p.shown), 0) === num(b.changeShown), `year ${y}: the three parts add up to the change, ${b.changeShown}`);
      check(num(b.plinth) === num(b.changeShown), `year ${y}: the plinth's change (${b.plinth}) is the same`);
      check(new RegExp(`year ${['', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X'][y] || ''}\\b`, 'i').test(b.title), `year ${y}: the section says the year it is of ("${b.title}")`);
      if (spent != null) check(b.parts[0].by === -spent, `year ${y}: your own acts (${b.parts[0].shown}) are what the year's acts took from the treasury: bought on the Exchange, less any loan taken (${spent})`);
      if (aheadWas != null) check(b.parts[1].by === aheadWas * 100, `year ${y}: the turn as the top bar foretold it (${b.parts[1].shown}) is what the bar showed as the year was ended (${aheadWas * 100})`);
      check(/year ahead/.test(b.ahead) && /top bar/.test(b.ahead), `year ${y}: the brief names the top bar's figure as the year ahead ("${b.ahead}")`);
      return b;
    };
    // ---- the House window: its three yearly figures, each adding up from the lines under it
    const house = async (y, barCredits) => {
      await open('house');
      const est = await page.evaluate(() => {
        const ah = document.querySelector('[data-house-ahead]'); const lede = (document.querySelector('.hs-lede') || {}).innerText || '';
        const g = s => { const e = document.querySelector(s); return e ? e.getAttribute(s.replace(/[\[\]]/g, '')) : null; };
        return { ahead: ah ? +ah.dataset.houseAhead : null, clears: ah ? +ah.dataset.houseClears : null, delta: ah ? (ah.querySelector('.d') || {}).innerText : '', tip: ah ? (ah.getAttribute('title') || ah.dataset.tip || '') : '', lede,
          land: g('[data-land]'), estateClears: g('[data-estate-clears]'), estateAhead: g('[data-estate-ahead]') };
      });
      check(est.ahead === barCredits && num(est.delta) === barCredits, `year ${y}: the House plinth's year ahead (${est.delta}) is the top bar's (${barCredits}), to the single credit`);
      const tipLines = est.tip.split('\n'); const row = k => { const l = tipLines.find(x => x.startsWith(k)); return l ? num(l.slice(k.length)) : NaN; };
      const once = tipLines.filter(l => /, this year only = |, each year = /.test(l)).map(l => num(l.split(' = ').pop()));
      check(row('Takes in a year: ') + row('Spends a year: ') === row('Clears a year: ') && row('Clears a year: ') + once.reduce((a, b) => a + b, 0) === row('The year ahead: ') && row('The year ahead: ') === num(est.delta),
        `year ${y}: the plinth's tooltip adds up: takes in ${row('Takes in a year: ')}, spends ${row('Spends a year: ')}, clears ${row('Clears a year: ')}, this year only ${once.join(' ') || 'nothing'}, the year ahead ${row('The year ahead: ')}`);
      // in debt the lede gives two named figures, before the loan's instalment and after it; otherwise one
      const twoSaid = /clears ([+−-][\d,]+) a year before the instalment, and ([+−-][\d,]+) after it/.exec(est.lede);
      if (twoSaid) check(num(twoSaid[2]) === est.clears && num(twoSaid[1]) - num(twoSaid[2]) === -row('Of that, the loan\'s instalment: '), `year ${y}: the lede's "${twoSaid[1]} a year before the instalment, and ${twoSaid[2]} after it" are what the ledger clears with and without the instalment (${row('Of that, the loan\'s instalment: ')})`);
      const clearsSaid = twoSaid ? null : /clears ([+−-][\d,]+) a year/.exec(est.lede); if (clearsSaid) check(num(clearsSaid[1]) === est.clears, `year ${y}: the lede's "clears ${clearsSaid[1]} a year" is what the ledger clears`);
      const aheadSaid = /the year ahead comes to [^=.]*= ([+−-]?[\d,]+)/.exec(est.lede) || /the year ahead comes to ([+−-]?[\d,]+)/.exec(est.lede); if (aheadSaid) check(num(aheadSaid[1]) === est.ahead, `year ${y}: the lede's year ahead (${aheadSaid[1].replace(/,$/, "")}) is the plinth's`);
      if (est.estateClears != null) check(+est.estateClears === est.clears && (est.estateAhead == null || +est.estateAhead === est.ahead), `year ${y}: the Estate's land section ends on the same figures (clears ${est.estateClears}${est.estateAhead != null ? ', the year ahead ' + est.estateAhead : ''})`);
      if (y === 1 || y === years) await shot(`house-estate-y${y}`);
      await page.click('[data-tab=ledger]'); await wait(900);
      const led = await page.evaluate(() => {
        const grid = document.querySelector('.hs-led'); if (!grid) return null; const kids = [...grid.children]; let at = 0; const out = { lines: [], once: [], clears: null, ahead: null, end: null };
        let phase = 'lines';
        for (const k of kids) {
          if (k.matches('[data-led-clears]')) { phase = 'clears'; continue; } if (k.matches('[data-led-ahead]')) { phase = 'ahead'; continue; } if (k.matches('.hs-led-cap')) { phase = 'once'; continue; } if (k.matches('.hs-led-src.end')) { phase = 'end'; out.endAt = +k.dataset.yearend; continue; }
          if (!k.matches('.hs-led-amt')) continue; const t = k.innerText;
          if (phase === 'lines') out.lines.push(t); else if (phase === 'clears') { out.clears = t; phase = 'after'; } else if (phase === 'once') out.once.push(t); else if (phase === 'ahead') { out.ahead = t; phase = 'after'; } else if (phase === 'end') out.end = t;
        }
        out.held = (document.querySelector('.hs-led-end-n') || {}).innerText || ''; return out;
      });
      if (check(!!led, `year ${y}: the Ledger has its lines`)) {
        const sum = led.lines.reduce((a, t) => a + num(t), 0);
        check(sum === num(led.clears) && num(led.clears) === est.clears, `year ${y}: the Ledger's ${led.lines.length} lines add up to what the house clears a year (${led.clears})`);
        const plain = led.once.every(t => /^[−-][\d,]+$/.test(t.trim()));
        const ahead = led.ahead != null ? num(led.ahead) : num(led.clears);
        if (plain) check(num(led.clears) + led.once.reduce((a, t) => a + num(t), 0) === ahead, `year ${y}: clears a year (${led.clears}) and this year only (${led.once.join(', ') || 'nothing'}) make the year ahead (${led.ahead ?? led.clears})`);
        check(ahead === est.ahead, `year ${y}: the Ledger's year ahead is the plinth's and the top bar's (${est.ahead})`);
        check(num(led.end) === led.endAt && num(led.end) === num(led.held.split(' now')[0].replace('it holds ', '')) + ahead, `year ${y}: at the year's end ${led.end}: ${led.held}`);
      }
      if (y === 1 || y === years) await shot(`house-ledger-y${y}`);
      const last = await page.evaluate(() => { const e = document.querySelector('[data-last-year]'); if (!e) return null; const v = [...e.querySelectorAll('.hs-fall-v')].map(x => x.innerText); return { change: +e.dataset.lastYear, v }; });
      if (last) check(last.v.length === 5 && num(last.v[0]) + num(last.v[1]) + num(last.v[2]) + num(last.v[3]) === num(last.v[4]) && num(last.v[4]) - num(last.v[0]) === last.change,
        `year ${y}: last year on the Ledger opens at ${last.v[0]}, moves by ${last.v.slice(1, 4).join(', ')} and closes at ${last.v[4]}`);
    };
    // ---- the Exchange: helium-3's figures, each saying whose price it is, agreeing; a lot bought, its price the unit's times the count
    const exchange = async y => {
      await open('exchange'); if (!await has('[data-good=helium3]')) { check(false, `year ${y}: helium-3 is on the Exchange`); return 0; }
      await page.click('[data-good=helium3] td:first-child'); await wait(600);
      const ex = await page.evaluate(() => {
        const row = document.querySelector('[data-good=helium3]'); const q = document.querySelector('.ex-quote'); const buy = document.querySelector('[data-lot-buy]'); const sell = document.querySelector('[data-lot-sell]');
        return { price: row.querySelector('.ex-price').innerText, tip: row.getAttribute('title') || row.dataset.tip || '', head: (document.querySelector('.ex-table th:nth-child(2)') || {}).innerText || '',
          quote: q ? q.innerText : '', pay: q ? q.dataset.quotePay : '', get: q ? q.dataset.quoteGet : '',
          buy: buy ? { exact: +buy.dataset.lotBuy, unit: +buy.dataset.lotUnit, n: +buy.dataset.lotCount, shown: buy.innerText, tip: buy.getAttribute('title') || buy.dataset.tip || '', off: buy.disabled, need: ((buy.closest('.ui-plate-wrap') || buy).querySelector('.ui-need') || {}).innerText || '' } : null,
          sell: sell ? { exact: +sell.dataset.lotSell, unit: +sell.dataset.lotUnit, n: +sell.dataset.lotCount, shown: sell.innerText, tip: sell.getAttribute('title') || sell.dataset.tip || '' } : null };
      });
      const tl = ex.tip.split('\n'); const line = k => (tl.find(l => l.startsWith(k)) || '').slice(k.length);
      check(/market/i.test(ex.head), `year ${y}: the price column says whose price it is ("${ex.head}")`);
      check(num(line("The market's price: ")) === num(ex.price), `year ${y}: helium-3's row and its tooltip give the market's price as ${ex.price}`);
      check(/you pay [\d,]+ a unit/.test(ex.quote) && /you get [\d,]+ a unit/.test(ex.quote), `year ${y}: the order bar says whose each price is ("${ex.quote}")`);
      check(num(line('You pay: ')) === num(ex.pay) && num(line('You get: ')) === num(ex.get), `year ${y}: the tooltip's "you pay ${line('You pay: ')}" and "you get ${line('You get: ')}" are the order bar's`);
      check(num(ex.pay) >= num(ex.get), `year ${y}: you pay (${ex.pay}) no less than you get (${ex.get})`);
      let spent = 0;
      // a lot the merchants cannot fill has no price: the plate says why beside it (docs/PERSONA_PLAYTEST.md B7), and the tooltip too,
      // as a sentence ("The merchants hold only 3."), so the two are compared without case
      if (ex.buy && ex.buy.exact === 0) {
        check(ex.buy.off && ex.buy.need.length > 0 && ex.buy.tip.toLowerCase().includes(ex.buy.need.toLowerCase()), `year ${y}: Buy ${ex.buy.n} cannot be had, and the plate and its tooltip say why ("${ex.buy.need}")`);
        if (ex.sell) check(ex.sell.exact === ex.sell.unit * ex.sell.n, `year ${y}: Sell ${ex.sell.n} is ${ex.sell.exact}: ${ex.sell.n} at ${ex.sell.unit} a unit`);
      } else if (ex.buy) {
        check(ex.buy.exact === ex.buy.unit * ex.buy.n && num(ex.buy.shown.replace(/^Buy \d+/, '')) === ex.buy.exact, `year ${y}: Buy ${ex.buy.n} is ${ex.buy.shown.replace(/\s+/g, ' ').replace(/^Buy \d+\s*/, '')}: ${ex.buy.n} at ${ex.buy.unit} a unit`);
        check(new RegExp(`${ex.buy.n} at ${ex.buy.unit.toLocaleString('en-GB')}: ${ex.buy.exact.toLocaleString('en-GB')}`).test(ex.buy.tip), `year ${y}: its tooltip says the same (${(ex.buy.tip.split('\n')[2] || '')})`);
        if (ex.sell) check(ex.sell.exact === ex.sell.unit * ex.sell.n, `year ${y}: Sell ${ex.sell.n} is ${ex.sell.exact}: ${ex.sell.n} at ${ex.sell.unit} a unit`);
        if (y === 1 || y === years) { await page.hover('[data-good=helium3] .ex-price'); await wait(800); await shot(`exchange-helium-row-y${y}`); await page.hover('[data-lot-buy]'); await wait(800); await shot(`exchange-helium-buy-y${y}`); await page.mouse.move(5, 500); }
        if (!ex.buy.off) {
          const before = await page.evaluate(() => (document.querySelector('.topbar .res[data-res=credits] .v') || {}).innerText);
          await page.click('[data-lot-buy]'); await wait(900);
          const after = await page.evaluate(() => (document.querySelector('.topbar .res[data-res=credits] .v') || {}).innerText);
          check(num(before) - num(after) === ex.buy.exact, `year ${y}: bought ${ex.buy.n} helium-3: the treasury went from ${before} to ${after}, ${ex.buy.exact} to the credit`);
          spent = num(before) - num(after);
        }
      }
      return spent;
    };
    // ---- the purse: 20,000 into the head's purse and back, each in three clicks or fewer
    const purse = async () => {
      await open('house', 'purse'); await wait(400);
      const read = () => page.evaluate(() => ({ purse: +(document.querySelector('.topbar [data-purse]') || {}).dataset?.purse, held: (document.querySelector('.topbar .res[data-res=credits] .v') || {}).innerText }));
      const was = await read(); let clicks = 0;
      const move = async (which, sum) => {
        await page.click('[data-purse-sum]'); clicks++; await page.keyboard.type(String(sum)); await wait(400);
        await page.click(`[data-purse-${which}]`); clicks++; await wait(900);
      };
      clicks = 0; await move('take', 20000); const mid = await read(); const takeClicks = clicks;
      check(mid.purse - was.purse === 200 && num(was.held) - num(mid.held) === 20000 && takeClicks <= 3, `20,000 taken into the purse in ${takeClicks} clicks: the purse ${was.purse * 100} to ${mid.purse * 100}, the treasury ${was.held} to ${mid.held}`);
      await shot('purse-moved');
      clicks = 0; await move('put', 20000); const back = await read(); const putClicks = clicks;
      check(back.purse === was.purse && num(back.held) === num(was.held) && putClicks <= 3, `20,000 put back into the treasury in ${putClicks} clicks: the purse ${back.purse * 100}, the treasury ${back.held}`);
      const picks = await page.evaluate(() => [...document.querySelectorAll('[data-purse-pick]')].map(e => e.dataset.pursePick + ' ' + e.dataset.pursePickSum));
      check(picks.length >= 2, `the sums in one click are there: ${picks.join(', ')}`);
      // then a loan, so the next year's House window is read in debt: the lede gives the figures before the instalment and after it
      await page.click('[data-tab=ledger]'); await wait(800);
      const before = await read(); const took = await page.evaluate(() => { const b = document.querySelector('[data-take-loan]'); if (!b || b.disabled) return false; b.click(); return true; }); await wait(900);
      const after = await read(); console.log(`  ${took ? 'borrowed ' + (num(after.held) - num(before.held)) : 'could not borrow'}`);
      return num(after.held) - num(before.held);   // an act of the year too: the brief's own acts count it
    };

    let spent = null, aheadWas = null;
    for (let y = 1; y <= years; y++) {
      const t = await turn(); await closeWindows(); await page.mouse.move(5, 500);
      if (y > 1) { await brief(t - 1, spent, aheadWas); if (y === 2 || y === years) await shot(`brief-y${t - 1}`, await page.evaluate(() => { const b = document.querySelector('.yb'); if (!b) return undefined; const r = b.getBoundingClientRect(); return { x: r.left, y: Math.max(0, r.top), width: r.width, height: Math.min(innerHeight - Math.max(0, r.top), r.height) }; })); if (await has('[data-brief-close]')) { await page.click('[data-brief-close]'); await wait(500); } }
      else if (await has('[data-brief-close]')) { await page.click('[data-brief-close]'); await wait(500); }
      const barCredits = await bar(t);
      if (y === 1 || y === years) { await page.hover('.topbar .res[data-res=credits]'); await wait(800); await shot(`bar-y${t}`, { x: 0, y: 0, width: 1600, height: 760 }); await page.mouse.move(5, 500); }
      await house(t, barCredits);   // to the single credit since 2026-12-05 (docs/MONEY.md, "One ledger")
      spent = await exchange(t);
      if (boost && y === 1) spent -= await purse();
      await closeWindows();
      aheadWas = await page.evaluate(() => +(document.querySelector('.topbar .res[data-res=credits] small.d') || { innerText: '0' }).innerText.replace(/−/g, '-').replace(/[,+]/g, '') / 100);   // what the bar shows as the year is ended
      // end the year: say yes if it asks about a short year; the moments and the succession close on Enter, then the year in brief
      await page.evaluate(() => document.querySelector('button.endturn')?.click());
      for (let i = 0; i < 120 && (await turn()) === t; i++) { await wait(500); await page.evaluate(() => document.querySelector('[data-confirm=yes]')?.click()); }
      await wait(1500);
      for (let i = 0; i < 8; i++) { if (await has('.epilogue.succession') || await has('.mo-veil[data-moment]')) { await page.keyboard.press('Enter'); await wait(900); continue; } break; }
      if ((await turn()) === t) { check(false, `year ${t} ended`); break; }
    }
    check(errors.length === 0, `${scenario}: no errors in the page${errors.length ? ': ' + errors.slice(0, 3).join(' | ') : ''}`);
    await page.close();
  }
  await browser.close();
  console.log(fails.length ? `\nFAILED: ${fails.length} checks\n  ` + fails.join('\n  ') : '\nPASSED'); process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
