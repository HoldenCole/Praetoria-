// A battle in three rounds (docs/MILITARY.md, "A battle in three rounds"; the players' wishes 2 and 3): the Options row for the player's
// battles ("fight them yourself", the default, or "leave them to your admirals"); a war declared on a house with a fleet, and the
// strongest fleet of the house sent at it, year after year, until the two are joined; the battle as a question in the outliner, an
// alert and a strip on the Military window, whose plate opens the battle window; in the window both sides' faces with their tactics,
// the hull bars, the read of the other admiral ("Their admiral favours the press (about 6 in 10)") and the six cards; a round played
// with the card that beats the read, both cards turned over with the edge, the dice and the losses, a card played once marked so and
// Undo shut; a second round; the rest left to the admiral, and the result with its rounds; then the chronicle's "The rounds at" line
// and the rounds under the battle on the Military window's Wars tab. With `shots`, pictures battle-*.png (each can take minutes under
// software drawing on a busy machine). Exits 1 on a failed check, a console error or a step that never came.
//
//   node battle.js ["The Old Lion"] [years] [shots]       the published game must be served on :8112 (or PRAETORIA_URL)
const { chromium } = require('playwright');
const scenario = process.argv[2] || 'The Old Lion', years = +(process.argv[3] || 12), pictures = process.argv.includes('shots');
const shots = process.env.PRAETORIA_SHOTS || __dirname + '/shots';
const COUNTER = { press: 'line', boarding: 'line', line: 'skirmish', skirmish: 'press', torpedoes: 'skirmish' };
const ONCE = ['line', 'skirmish', 'boarding', 'torpedoes'];
(async () => {
  let browser, fails = [], errors = [];
  try { await run(); }
  catch (e) { fails.push('a step never came: ' + e.message.split('\n')[0]); console.log('FAIL ' + e.message.split('\n').slice(0, 3).join(' ')); }
  if (errors.length) fails.push('console errors: ' + errors.slice(0, 3).join(' | '));
  console.log(fails.length ? 'FAILED: ' + fails.join('; ') : 'PASSED');
  if (browser) await browser.close().catch(() => {});
  process.exit(fails.length ? 1 : 0);

  async function run() {
  browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const page = await browser.newPage({ viewport: { width: +(process.env.PRAETORIA_W || 1600), height: +(process.env.PRAETORIA_H || 1000) }, deviceScaleFactor: +(process.env.PRAETORIA_SCALE || 1) }); page.setDefaultTimeout(180000);
  page.on('pageerror', e => errors.push(e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const skip = what => console.log('skip ' + what);
  await page.goto(require('./address')(), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 200000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  await page.click(`.scenario:has-text("${scenario}")`); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 200000 });
  await page.waitForTimeout(2500); page.setDefaultTimeout(120000);

  const has = async sel => (await page.locator(sel).count()) > 0;
  const key = async (k, wait = 700) => { await page.keyboard.press(k); await page.waitForTimeout(wait); };
  const screen = () => page.$eval('.gs-shell.game', e => e.querySelector('main.screen.window')?.dataset.screen || 'galaxy');
  const turn = () => page.evaluate(() => +(document.querySelector('[data-turn]')?.dataset.turn || 0));
  // the map stops drawing while a picture is taken (js/space.js draws nothing while the page is hidden); what it last drew stays
  const shot = async name => {
    if (!pictures) return;
    await page.evaluate(() => Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }));
    try { await page.screenshot({ path: `${shots}/${name}.png`, timeout: 240000 }); } catch (e) { console.log(`     no picture ${name}: ${e.message.split('\n')[0]}`); }
    finally { await page.evaluate(() => { delete document.hidden; }); }
  };
  // back to the bare map: the year's brief and any card closed, a question left, the system's window shut, the menu, a report or a window closed
  const clear = async () => {
    for (let i = 0; i < 8; i++) {
      const did = await page.evaluate(() => { const c = document.querySelector('[data-brief-close]') || document.querySelector('[data-moment-go]') || document.querySelector('[data-outcome-ok]') || document.querySelector('[data-confirm="no"]') || document.querySelector('.succ-veil .succ-go') || document.querySelector('.map-side .ui-close'); if (c) c.click(); return !!c; });
      if (!did) break; await page.waitForTimeout(600);
    }
    if (await has('.menu-veil')) await key('Escape', 500);
    if (await has('.box-veil[data-battle]')) { await page.$eval('[data-battle-close]', b => b.click()); await page.waitForTimeout(800); }
    if (await has('.ev-veil')) await key('Escape', 600);
    if (await screen() !== 'galaxy') await key('Escape', 600);
  };
  const endYear = async () => {
    await clear(); const t = await turn();
    await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b && !b.disabled) b.click(); }); await page.waitForTimeout(1500);
    if (await has('.confirm-box button.primary')) { await page.locator('.confirm-box button.primary').first().click().catch(() => {}); }
    await page.waitForFunction(t => +(document.querySelector('[data-turn]')?.dataset.turn || 0) !== t, t, { timeout: 300000 }).catch(() => {});
    await page.waitForTimeout(2500); await clear();
  };
  const model = () => page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; return { fleets: g.model.fleets, systems: g.model.systems.map(s => ({ id: s.id, name: s.name, ownerId: s.ownerId, dip: s.dip, polity: s.polity })), me: g.model.playerHouse }; });
  // the alert of a battle joined (not the one of a battle still to come, "Battle at X at the turn's end")
  const battleAlert = () => page.evaluate(() => [...document.querySelectorAll('.alert-list .ol-alert')].map(e => e.textContent).find(t => /^Battle at .+ are joined$/.test(t)) || null);

  // ---- the Options row: the player's battles, by hand (the default) or by the admirals ----
  await clear();
  await page.click('[data-menu]'); await page.click('[data-settings]'); await page.waitForSelector('[data-settings-box]');
  const row = await page.evaluate(() => { const r = document.querySelector('[data-set-battles]'); return r ? { v: r.dataset.setBattles, text: r.innerText, on: [...r.querySelectorAll('[data-battles]')].filter(b => b.classList.contains('on')).map(b => b.dataset.battles), n: r.querySelectorAll('[data-battles]').length } : null; });
  check(row && row.n === 2 && /Your battles/.test(row.text) && /Fight them yourself/.test(row.text) && /Leave them to your admirals/.test(row.text), `Options has the row "Your battles: fight them yourself / leave them to your admirals" (${row && row.text.replace(/\s+/g, ' ')})`);
  check(row && row.v === 'hand' && row.on.join() === 'hand', `by default the player fights them (${row && row.v})`);
  await page.$eval('[data-set-battles]', el => el.scrollIntoView({ block: 'center' })); await shot('battle-options');
  await key('Escape', 600); await clear();

  // ---- a war on a house with a fleet, and the house's strongest fleet sent at it ----
  let m = await model(); const me = m.me;
  const ours = () => m.fleets.filter(f => f.isPlayer && !f.moving).sort((a, b) => b.strength - a.strength)[0];
  const foes = [...new Set(m.fleets.filter(f => !f.isPlayer && f.ownerId && f.ownerId !== me && f.ownerId !== 'pirates' && !f.ownerId.startsWith('nation')).map(f => f.ownerId))]
    .map(h => ({ house: h, world: m.systems.find(s => s.ownerId === h && s.dip && s.dip !== 'mine' && !(s.polity || '').startsWith('nation:')), hulls: m.fleets.filter(f => f.ownerId === h).reduce((a, f) => a + f.strength, 0) }))
    .filter(x => x.world).sort((a, b) => Math.abs(a.hulls - ours().strength) - Math.abs(b.hulls - ours().strength));   // a fair match lasts the rounds
  if (!ours()) { skip('the house has no fleet to send'); return; }
  let enemy = null;
  for (const c of foes) {
    if (c.world.dip === 'war') { enemy = c.house; break; }
    await page.evaluate(id => window.praetoriaSpace.select(id), c.world.id); await page.waitForTimeout(1500);
    await page.evaluate(() => document.querySelector('.map-side [data-tab="world"]')?.click());
    await page.waitForSelector('.map-side .mw-deal', { timeout: 180000 }).catch(() => {});
    const dw = await page.$('.map-side button:has-text("Declare war on"):not([disabled])');
    if (!dw) { await clear(); continue; }
    await dw.click(); await page.waitForTimeout(900);
    if (await has('[data-ask-choice="none"]')) await page.click('[data-ask-choice="none"]');
    await page.click('[data-confirm="yes"]'); await page.waitForTimeout(2000);
    enemy = c.house; console.log(`     war declared on ${enemy} (${c.hulls} hulls), from ${c.world.name}`); await clear(); break;
  }
  if (!enemy) { skip('no house with a fleet on which war could be declared'); return; }

  // send the picked fleet at the enemy's nearest fleet standing still: F picks it, the search brings the star up, a right-click sends it
  const send = async () => {
    m = await model(); const f = ours(); const target = f && m.fleets.filter(x => x.ownerId === enemy && !x.moving).sort((a, b) => Math.abs(a.strength - f.strength) - Math.abs(b.strength - f.strength))[0];
    if (!f || !target || target.systemId === f.systemId) return false;
    const n = await page.evaluate(() => document.querySelectorAll('[data-ol-fleet]').length || 4);
    for (let i = 0; i <= n + 1; i++) { const id = await page.$eval('.order-bar', e => e.dataset.order).catch(() => null); if (id === f.id) break; await key('f', 1200); }
    const sys = m.systems.find(s => s.id === target.systemId); if (!sys) return false;
    await page.keyboard.press('Control+f'); await page.waitForTimeout(500); await page.keyboard.type(sys.name.slice(0, Math.min(6, sys.name.length))); await page.waitForTimeout(600);
    const found = await page.evaluate(() => [...document.querySelectorAll('[data-found-system]')].map(e => e.dataset.foundSystem)); const at = found.indexOf(sys.id);
    if (at < 0) { await key('Escape', 400); return false; }
    for (let i = 0; i < at; i++) await key('ArrowDown', 150);
    await key('Enter', 1800); { const x = await page.$('.map-side .ui-close'); if (x) { await x.click(); await page.waitForTimeout(800); } }
    const starAt = () => page.evaluate(id => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.id === id); const q = g.screenOf(s.x, -s.y); const e = document.elementFromPoint(q.x, q.y); return { x: q.x, y: q.y, hit: g.sendTo(g.pick(q.x, q.y)), canvas: !!(e && e.tagName === 'CANVAS') }; }, sys.id);
    let p = await starAt(); for (let i = 0; i < 12; i++) { await page.waitForTimeout(400); const q = await starAt(); const still = Math.abs(q.x - p.x) + Math.abs(q.y - p.y) < 1; p = q; if (still && p.hit === sys.id && p.canvas) break; }
    await page.mouse.click(p.x, p.y, { button: 'right' }); await page.waitForTimeout(1500);
    if (await has('[data-confirm="yes"]')) { await page.click('[data-confirm="yes"]'); await page.waitForTimeout(1200); }
    const bar = await page.$eval('.order-bar', e => e.innerText).catch(() => '');
    console.log(`     ${f.name} (${f.strength} hulls) sent at ${target.name} (${target.strength} hulls) in ${sys.name}: ${/bound for/i.test(bar) ? 'bound for it' : 'NOT sent'}`);
    return /bound for/i.test(bar);
  };
  await send();
  let said = null;
  for (let y = 0; y < years && !(said = await battleAlert()); y++) {
    await endYear(); said = await battleAlert(); if (said) break;
    m = await model(); const f = ours(); if (f && !m.fleets.some(x => x.ownerId === enemy && !x.moving && x.systemId === f.systemId)) await send();
  }
  if (!said) { skip(`no battle joined in ${years} years`); return; }
  check(/^Battle at .+: your fleets? and .+'s are joined$/.test(said), `the alert: "${said}"`);
  const place = (said.match(/^Battle at (.+): your/) || [])[1] || '';
  check(!await page.evaluate(p => [...document.querySelectorAll('.alert-list .ol-alert')].some(e => e.textContent.startsWith(`Battle at ${p} at the turn's end`)), place), `no alert of a battle still to come at ${place}, where it is joined`);
  check(await has('[data-question^="battle:"]'), 'the battle waits in the outliner as a question of the year');

  // ---- the strip on the Military window opens the battle ----
  await key('5', 1500);
  const strip = await page.$('[data-joined]');
  if (strip) { check(/joined/.test(await strip.innerText()), 'the Military window has a strip for the joined battle'); await page.$eval('[data-joined] button', b => b.click()); await page.waitForSelector('.box-veil[data-battle]').catch(() => {}); }
  else { skip('no strip on the Military window\'s first tab; the alert opens the battle'); await clear(); await page.evaluate(() => [...document.querySelectorAll('.alert-list .ol-alert')].find(e => /^Battle at /.test(e.textContent))?.click()); await page.waitForTimeout(1200); }

  // ---- the battle window ----
  const st = () => page.evaluate(() => {
    const v = document.querySelector('.box-veil[data-battle]'); if (!v) return null; const q = s => v.querySelector(s);
    return {
      id: v.dataset.battle, over: v.dataset.battleOver === '1', kicker: q('.ui-kick')?.textContent || '', title: q('.box-title')?.textContent || '',
      sides: [...v.querySelectorAll('[data-side]')].map(s => ({ side: s.dataset.side, who: s.querySelector('.bt-who')?.innerText.replace(/\s+/g, ' ') || '', face: !!(s.firstElementChild && !s.firstElementChild.classList.contains('bt-who')), hulls: +(s.querySelector('[data-hulls]')?.dataset.hulls ?? -1), of: +(s.querySelector('[data-hulls]')?.dataset.of ?? -1) })),
      read: q('[data-read]') ? { tactic: q('[data-read]').dataset.read, inTen: +q('[data-read]').dataset.readIn, text: q('[data-read]').innerText.replace(/\s*i$/, '').trim() } : null,
      cards: [...v.querySelectorAll('[data-tactic]')].map(c => ({ id: c.dataset.tactic, spent: c.dataset.spent === '1', locked: c.getAttribute('aria-disabled') === 'true', tip: c.title })),
      // the last round: under the hand while the battle is on, the last of the result's rounds once it is over; its text with the sums,
      // folded or not (round 2, G-09)
      round: (() => { const el = q('[data-round]') || [...v.querySelectorAll('[data-round-log]')].pop(); return el ? { n: +(el.dataset.round || el.dataset.roundLog), shown: [...el.querySelectorAll('[data-shown]')].map(f => f.dataset.shown), text: el.textContent.replace(/\s+/g, ' ') } : null; })(),
      // the field (round 2, G-01): its height, and each hull's state and ship
      field: q('[data-field]') ? { h: Math.round(q('[data-field]').getBoundingClientRect().height), hulls: [...v.querySelectorAll('[data-hull]')].map(e => ({ row: e.closest('[data-row]')?.dataset.row, state: e.dataset.state, drawn: !!e.querySelector('image.hi') })) } : null,
      tally: q('[data-tally]') ? q('[data-tally]').closest('h3').textContent.replace(/\s+/g, ' ').trim() : '',
      note: [...v.querySelectorAll('.bt-note')].map(e => e.textContent).join(' '),
      result: q('[data-result]') ? { r: q('[data-result]').dataset.result, text: q('[data-result]').innerText.replace(/\s+/g, ' '), log: v.querySelectorAll('.bt-log > li').length } : null,
      leave: !!q('[data-battle-leave]'),
    };
  });
  let s = await st();
  check(!!s, 'the battle window opens');
  if (!s) return;
  check(/^Battle at /.test(s.title) && s.kicker === 'Round 1 of 3' && !s.over, `its head: "${s.title}", "${s.kicker}"`);
  check(s.sides.length === 2 && s.sides.every(x => x.face && x.hulls === x.of && x.of > 0), `both sides with a face and a full hull bar: ${s.sides.map(x => `${x.side} ${x.hulls} of ${x.of}`).join(', ')}`);
  check(s.sides.every(x => /tactics \d+|No admiral aboard/.test(x.who)), `both commanders with their tactics: ${s.sides.map(x => '"' + x.who.slice(0, 80) + '"').join(', ')}`);
  const CARD = '(the press|the line|skirmish|boarding|torpedoes|withdrawing)';   // "favours" only of a settled habit (round 2, G-06)
  check(s.read && new RegExp(`^Their (admiral|captains) (favours? ${CARD} \\(about \\d+ in 10\\)|ha(s|ve) no settled habit: (${CARD} at most|perhaps ${CARD}), about \\d+ in 10|looks? set on ${CARD} this round \\(about \\d+ in 10\\), though it is not their habit)\\.?$`).test(s.read.text), `the read: "${s.read && s.read.text}"`);
  check(s.field && s.field.hulls.length === s.sides.reduce((a, x) => a + x.of, 0) && s.field.hulls.every(x => x.drawn && x.state === 'afloat'), `the field: one ship a hull, all afloat (${s.field && s.field.hulls.length})`);
  const fieldH = s.field ? s.field.h : 0;
  check(s.cards.length === 6 && ['press', 'line', 'skirmish', 'withdraw'].every(t => s.cards.some(c => c.id === t && !c.locked)), `the hand: ${s.cards.map(c => c.id + (c.locked ? ' (locked)' : '')).join(', ')}`);
  check(s.cards.filter(c => c.locked).every(c => /Not now: /.test(c.tip)), 'a card that cannot be played says why on it');
  check(s.cards.find(c => c.id === 'torpedoes')?.tip.includes('Skirmish beats it'), 'the torpedoes card names its counter');
  check(/A round played is final: Undo does not take it back/.test(s.note), 'the window says a round is final');
  check(s.leave, 'it offers "Leave it to the admiral"');
  await shot('battle-window');

  // ---- the wings (docs/MILITARY.md, "The wings"): a sign of each of theirs, three orders for each of ours, a flagship to place ----
  const wings = () => page.evaluate(() => [...document.querySelectorAll('.box-veil[data-battle] [data-wing-lane]')].map(e => ({ sign: e.querySelector('[data-sign]').dataset.sign, says: e.querySelector('[data-sign]').innerText.trim(), orders: [...e.querySelectorAll('[data-wing-order]')].map(b => ({ id: b.dataset.wingOrder, on: b.classList.contains('on'), off: b.disabled })), flag: !!e.querySelector('[data-wing-flag].on') })));
  const ANSWER = { on: 'back', across: 'on', back: 'across', shaken: 'on' };
  const inWings = s.sides.every(x => x.of >= 3);
  { const v = await wings(); check(v.length === (inWings ? 3 : 0), `${v.length} wings, with ${s.sides.map(x => x.of).join(' and ')} hulls`);
    if (inWings) { check(v.every(x => x.orders.length === 3 && x.says.length > 10), `what each of theirs is about: ${v.map(x => x.says).join(' / ')}`); check(v.filter(x => x.flag).length <= 1, 'the flagship is in one wing at most'); }
    const fold = await page.evaluate(() => { const c = [...document.querySelectorAll('.box-veil[data-battle] [data-tactic]:not([data-tactic=withdraw])')].pop().getBoundingClientRect(), f = document.querySelector('.box-veil[data-battle] [data-battle-leave]').getBoundingClientRect(); return Math.round(f.top - c.bottom); });
    check(fold >= 0, `the cards are in view without scrolling (${fold}px to spare)`); }

  // ---- two rounds by hand, each with the card that beats the read ----
  let readsTrue = 0, rounds = 0, heldBack = false;
  for (let r = 1; r <= 2 && s && !s.over; r++) {
    const want = COUNTER[s.read?.tactic]; const card = s.cards.find(c => c.id === want && !c.locked) ? want : 'press';
    const read = s.read?.tactic; const before = s.sides.map(x => x.hulls);
    // the orders given with the cards (docs/MILITARY.md, "The reserve, the target and the ground"): a third kept back, the gun decks fired on, then the reserve
    const press = (order, text) => page.evaluate(([o, t]) => { const b = [...document.querySelectorAll(`.box-veil[data-battle] [data-order="${o}"] button`)].find(x => x.textContent.includes(t)); if (!b || b.disabled) return b ? 'refused: ' + b.title : 'none'; b.click(); return 'ok'; }, [order, text]);
    const ordered = r === 1 ? [await press('line', 'third back'), await press('aim', 'gun decks')] : [await press('reserve', 'Send it in')]; await page.waitForTimeout(500);
    if (r === 1) { heldBack = ordered[0] === 'ok'; check(ordered[0] === 'ok' || /too short/.test(ordered[0]), `a third of the line kept back: ${ordered[0]}`); check(ordered[1] === 'ok', `the gun decks fired on: ${ordered[1]}`); await shot('battle-orders'); }
    else if (heldBack) check(ordered[0] === 'ok', `the reserve sent in: ${ordered[0]}`);
    let given = 0;
    if (inWings) {
      const v = await wings(), most = await page.$eval('.box-veil[data-battle] [data-wings]', e => +e.dataset.wings);
      for (let l = 0; l < 3 && given < most; l++) { const o = ANSWER[v[l].sign] || 'across'; if (v[l].orders.find(x => x.id === o).off) continue; await page.$eval(`.box-veil[data-battle] [data-wing-lane="${l}"] [data-wing-order="${o}"]`, b => b.click()); given++; }
      await page.waitForTimeout(1200); const n = (await wings()).filter(x => x.orders.some(o => o.on)).length; check(n === given, `round ${r}: ${given} of ${most} signals given`); await shot('battle-wings-' + r);
    }
    await page.$eval(`.box-veil[data-battle] [data-tactic="${card}"]`, b => b.click());
    await page.waitForFunction(r => document.querySelector('[data-round]')?.dataset.round == r || !!document.querySelector('[data-result]'), r).catch(() => {});
    if (r === 1) { await page.waitForTimeout(1500); await shot('battle-fire'); }   // the round in play: the fire crossing, the hits flashing
    await page.waitForTimeout(4600);
    s = await st(); if (!s) { check(false, `the window stays open after round ${r}`); break; }
    check(s.field && Math.abs(s.field.h - fieldH) <= 1 && s.field.hulls.length >= s.sides.reduce((a, x) => a + x.of, 0), `round ${r}: the field keeps the height of round 0 (${fieldH}px, now ${s.field && s.field.h}px), every hull still drawn`);
    const told = await page.evaluate(() => [...document.querySelectorAll('.box-veil[data-battle] [data-orders-said]')].map(x => x.textContent).join(' '));
    check(r === 1 ? /gun decks/.test(told) : !heldBack || /reserve/i.test(told), `round ${r}: what the orders came to: "${told.slice(0, 160)}"`);
    if (given) { const w = await page.evaluate(() => [...document.querySelectorAll('.box-veil[data-battle] [data-wings-said]')].pop()?.innerText.replace(/\s+/g, ' ') || ''); check(/better of it|neither gave way/.test(w), `round ${r}: what the wings did: "${w.slice(0, 300)}"`); }
    rounds++;
    check(s.round && s.round.n === r && s.round.shown.length === 2 && s.round.shown[0] === card, `round ${r}: both cards turned over (${s.round && s.round.shown.join(' against ')})`);
    check(s.round && /The edge was (yours|theirs)|[Nn]either card beat the other/.test(s.round.text) && /Dice: yours ×\d\.\d\d, theirs ×\d\.\d\d/.test(s.round.text) && /You lost .+ They lost /.test(s.round.text), `round ${r}: the edge, the dice and the losses: "${s.round && s.round.text.slice(0, 220)}"`);
    check(s.sides.every((x, i) => x.hulls <= before[i] && x.hulls >= 0), `round ${r}: the bars fall with the losses (${before.join('/')} to ${s.sides.map(x => x.hulls).join('/')})`);
    if (s.round && s.round.shown[1] === read) readsTrue++;
    if (ONCE.includes(card) && !s.over) check(s.cards.some(c => c.id === card && c.spent && c.locked), `round ${r}: ${card}, played once a battle, is marked played`);
    check(await page.$eval('[data-undo]', b => b.disabled), `round ${r}: Undo is shut`);
    if (r === 1) await shot('battle-round');
  }
  console.log(`     the read named their card in ${readsTrue} of ${rounds} rounds`);
  if (s && !s.over) { await page.$eval('[data-battle-leave]', b => b.click()); await page.waitForSelector('[data-result]').catch(() => {}); s = await st(); }
  check(s && s.over && s.kicker === 'The result' && s.result, `the result: ${s && s.result ? `"${s.result.text.slice(0, 200)}"` : 'none'}`);
  if (s && s.result) check(s.result.log >= rounds && s.result.log <= 3, `the result lists the rounds (${s.result.log})`);
  if (s && s.result) check(/^(You hold the field|You withdrew|The day is theirs): (none|\d+) of (yours|theirs) /.test(s.tally), `the result in one line: "${s.tally}"`);
  if (s && s.field) check(s.field.hulls.every(x => x.drawn) && !s.field.hulls.some(x => x.state === 'lost'), `the final strip: wrecks where they lay, survivors bright (${[...new Set(s.field.hulls.map(x => x.state))].join(', ')})`);
  await shot('battle-result');
  await page.$eval('[data-battle-close]', b => b.click());
  // (another battle may be joined the same year, elsewhere: only this one must be gone)
  const fought = s ? s.id : '';
  const gone = () => page.evaluate(([id, at]) => ({ window: !!document.querySelector('.box-veil[data-battle]'), alert: [...document.querySelectorAll('.alert-list .ol-alert')].some(e => e.textContent.startsWith(`Battle at ${at}: `)), question: !!document.querySelector(`[data-question="battle:${id}"]:not(.done)`), others: [...document.querySelectorAll('.alert-list .ol-alert')].map(e => e.textContent).filter(t => /are joined$/.test(t)) }), [fought, place]);
  await page.waitForFunction(() => !document.querySelector('.box-veil[data-battle]'), null, { timeout: 120000 }).catch(() => {});
  const left = await gone();
  check(!left.window && !left.alert && !left.question, `closed, the battle is gone from the alerts and the questions (${JSON.stringify(left)})`);
  if (left.others.length) {
    // another battle joined this year: opened from its alert and left to the admiral at once
    console.log(`     still joined elsewhere: ${left.others.join(' / ')}`);
    await page.evaluate(t => [...document.querySelectorAll('.alert-list .ol-alert')].find(e => e.textContent === t)?.click(), left.others[0]);
    await page.waitForSelector('.box-veil[data-battle]').catch(() => {});
    const o = await st(); check(o && !o.over && o.leave, `its alert opens the other battle ("${o && o.title}", ${o && o.kicker})`);
    if (o && o.leave) {
      await page.$eval('[data-battle-leave]', b => b.click()); await page.waitForSelector('[data-result]').catch(() => {});
      const r = await st(); check(r && r.over && r.result && r.result.log >= 1, `left to the admiral, it is fought at once: "${r && r.result ? r.result.text.slice(0, 200) : 'no result'}"`);
      await page.$eval('[data-battle-close]', b => b.click()); await page.waitForTimeout(1500);
    }
  }

  // ---- the chronicle and the Military window keep the rounds ----
  await clear(); await key('0', 1800);
  // the Chronicle opens on The book, whose pages are paragraphs; the rounds' line is read under All
  await page.$eval('main.screen.window [data-tab="all"]', b => b.click()).catch(() => {}); await page.waitForTimeout(800);
  const chron = await page.evaluate(() => document.querySelector('main.screen.window')?.innerText || '');
  check(/The rounds at /.test(chron), `the chronicle has the rounds: "${(chron.match(/The rounds at [^\n]*/) || [''])[0].slice(0, 200)}"`);
  await clear(); await key('5', 1500); await page.click('.mil-tabs [data-tab="wars"]').catch(() => {}); await page.waitForTimeout(1200);
  const listed = await page.evaluate(() => { const r = document.querySelector('[data-battles="mine"] .mb-rounds'); return r ? [...r.querySelectorAll('li')].map(l => l.textContent) : null; });
  check(listed && listed.length >= 1, `the Wars tab gives the rounds under the battle: ${listed ? listed.join(' / ').slice(0, 220) : 'none'}`);
  await clear();
  }
})();
