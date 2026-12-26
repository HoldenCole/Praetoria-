// The counts and facts that must agree (docs/STEAM_REVIEW.md, item 8, "Numbers disagree"): opens The Old Lion, The Imperial Court
// and The Academy and checks on the screen that
//   - the House, Houses and Senate windows give the same count of houses, and the nations beyond the Reach are not among them;
//   - no house's word for what it thinks of you contradicts the figure beside it (a word of nothing beside +11, a warm word beside −40);
//   - no legitimacy is written as a fraction ("26/10"), on the House window's plinth or the Senate's meter;
//   - under the Imperium the Senate and the Academy's lecture say the same about the consuls;
//   - The Academy's start card, its text and the Academy screen give the cadet one age.
//
//   node facts.js [shots] [prefix]     the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//   PRAETORIA_STARTS=academy,oldlion,court   only those starts
//
// With `shots` it photographs each check at deviceScaleFactor 2 into PRAETORIA_SHOTS (default ./shots), named <prefix>-*.png
// (prefix "facts"). The checks read the words on the screen, so they can be run against an older build to show what was wrong.
// Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright');
const wantShots = process.argv[2] === 'shots'; const prefix = process.argv[3] || 'facts';
// PRAETORIA_STARTS=oldlion,court runs only those of the three (academy, oldlion, court)
const starts = (process.env.PRAETORIA_STARTS || '').split(',').map(x => x.trim()).filter(Boolean); const run = s => starts.length === 0 || starts.includes(s);
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
const num = s => { const m = String(s).replace(/−/g, '-').match(/-?\d+/); return m ? parseInt(m[0], 10) : NaN; };

// The words for what a person thinks of you (Core's Regard), by which way they lean: a warm word wants a figure above nothing, a cold
// one a figure below it, a word of nothing the figure nought. The older words are here too, so an old build is judged by the same rule.
const WORDS = [
  ['warm', /thinks you a friend|is devoted to you|devoted|is well disposed to you|well disposed|leans your way|leaning your way|thinks well of you|a friend/i],
  ['cold', /thinks you an enemy|an enemy|is hostile to you|hostile|is cool toward you|cool|leans against you|leaning against you|thinks ill of you/i],
  ['none', /thinks nothing of you|is indifferent to you|indifferent|thinks neither well nor ill of you/i],
];
const lean = phrase => { for (const [k, re] of WORDS) if (re.test(phrase)) return k; return null; };
const fits = (k, n) => k === 'warm' ? n > 0 : k === 'cold' ? n < 0 : n === 0;
// every word-and-figure pair in a line: a regard word, then the first figure in brackets after it ("thinks you an enemy (−78)")
const pairs = text => {
  const out = []; const re = /(thinks you a friend|is devoted to you|is well disposed to you|leans your way|thinks well of you|thinks you an enemy|is hostile to you|is cool toward you|leans against you|thinks ill of you|thinks nothing of you|is indifferent to you|thinks neither well nor ill of you)[^()]{0,40}?\(([+−-]?\d+)\)/gi;
  let m; while ((m = re.exec(text))) out.push({ word: m[1], figure: num(m[2]) });
  return out;
};

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const errors = [];
  const open = async () => {
    const ctx = await browser.newContext({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: wantShots ? 2 : 1 });
    const page = await ctx.newPage(); page.setDefaultTimeout(180000);
    page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
    await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
    await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.brief.every', '0'); } catch (e) {} });
    return { ctx, page };
  };
  const begin = async (page, title) => {
    await page.click('.scenario:has-text("' + title + '")'); await page.click('button.begin');
    await page.waitForSelector('.gs-shell, .academy', { timeout: 180000 }); await page.waitForTimeout(2500);
    await page.mouse.move(1598, 990);
  };
  // a picture of the docked window (or of what is named), the 3D map hidden for the moment it is taken: under software drawing a frame
  // of the map at deviceScaleFactor 2 can take minutes, and the picture is of the window's words, not of the map behind it
  const shot = async (page, name, sel = '.screen.window') => {
    if (!wantShots) return; await page.mouse.move(1598, 990); await page.waitForTimeout(600);
    // and the smoked glass's blur off: with the map hidden it blurs black into black, and drawn in software at this size it is most of the cost
    await page.evaluate(() => { document.querySelectorAll('canvas').forEach(c => { c.dataset.factsVis = c.style.visibility; c.style.visibility = 'hidden'; });
      const s = document.createElement('style'); s.id = 'facts-shot'; s.textContent = '*, *::before, *::after { backdrop-filter: none !important; -webkit-backdrop-filter: none !important; }'; document.head.appendChild(s); });
    await page.waitForTimeout(300);
    // the window's box, clipped from the page: an element's own picture waits for it to stand still, and a window with a pulse in it never does
    const clip = sel ? await page.evaluate(s => { const e = document.querySelector(s); if (!e) return null; const r = e.getBoundingClientRect(); return { x: Math.max(0, r.left), y: Math.max(0, r.top), width: Math.min(r.width, innerWidth - Math.max(0, r.left)), height: Math.min(r.height, innerHeight - Math.max(0, r.top)) }; }, sel) : null;
    await page.screenshot({ path: `${shots}/${prefix}-${name}.png`, timeout: 600000, animations: 'disabled', ...(clip ? { clip } : {}) });
    await page.evaluate(() => { document.querySelectorAll('canvas').forEach(c => { c.style.visibility = c.dataset.factsVis || ''; }); document.getElementById('facts-shot')?.remove(); });
    console.log(`  saved ${prefix}-${name}.png`);
  };
  const rail = async (page, id) => { await page.evaluate(i => document.querySelector(`[data-rail="${i}"]`)?.click(), id); await page.waitForTimeout(1500); };
  const tab = async (page, id) => { await page.evaluate(i => document.querySelector(`.screen.window [data-tab="${i}"]`)?.click(), id); await page.waitForTimeout(900); };
  const figures = page => page.evaluate(() => [...document.querySelectorAll('.screen.window .ui-plinth .ui-fig')].map(f => ({
    value: (f.querySelector('.ui-fig-v') || {}).innerText || '', label: (f.querySelector('.ui-fig-l') || {}).innerText || '', sub: (f.querySelector('.ui-fig-s') || {}).innerText || '', tip: f.getAttribute('title') || '',
    slash: !!f.querySelector('.ui-fig-v small') && /\//.test((f.querySelector('.ui-fig-v small') || {}).innerText || '') })));
  const sectionCount = (page, title) => page.evaluate(t => { const s = [...document.querySelectorAll('.screen.window .ui-sec')].find(b => (b.querySelector('h3') || {}).innerText?.trim().toLowerCase() === t.toLowerCase()); return s ? ((s.querySelector('.ui-n') || {}).innerText || '') : null; }, title);

  // ---- the count of houses, on the three windows that say it, and the words and figures of what each house thinks of you
  const counts = async (page, start) => {
    const said = [];
    await rail(page, 'house');
    let figs = await figures(page);
    const richest = figs.find(f => /^Richest/i.test(f.label)); if (richest) said.push(['House, the plinth ("' + richest.label + ' ' + richest.sub + '")', num(richest.sub)]);
    const wealthTip = figs.find(f => /Rank: .* of \d+ houses/.test(f.tip)); if (wealthTip) said.push(['House, the wealth tooltip', num(wealthTip.tip.match(/of (\d+) houses/)[1])]);
    const legit = figs.find(f => /^Legitimacy/i.test(f.label));
    if (legit) {
      check(!legit.slash && !/\d\s*\/\s*\d/.test(legit.value), `${start}: the House window's legitimacy is no fraction ("${legit.value.replace(/\s+/g, '')}" over "${legit.label}")`);
      const among = legit.tip.match(/Among the houses: \S+ of (\d+)/); if (among) said.push(['House, the legitimacy tooltip', +among[1]]);
    }
    await shot(page, start + '-house');
    await tab(page, 'ledger');
    const wealthOf = await sectionCount(page, 'The wealth of the houses'); if (wealthOf) said.push(['House, the Ledger\'s wealth of the houses', num(wealthOf)]);
    const rows = await page.evaluate(() => document.querySelectorAll('.screen.window .hs-wealth-row, .screen.window [data-wealth-row]').length);
    if (rows > 0) said.push(['House, the rows of the wealth of the houses', rows]);

    await rail(page, 'houses');
    const standings = await sectionCount(page, 'The standings'); if (standings) said.push(['Houses, the standings', num(standings)]);
    figs = await figures(page);
    const rank = figs.find(f => /^of \d+ houses/i.test(f.sub)); if (rank) said.push(['Houses, the plinth ("' + rank.label + ' ' + rank.sub + '")', num(rank.sub)]);
    const lede = await page.evaluate(() => (document.querySelector('.screen.window .hu-lede') || {}).innerText || '');
    const ledeOf = lede.match(/of (\d+)(?: houses)? by/); if (ledeOf) said.push(['Houses, the lede', +ledeOf[1]]);
    const nationRows = await page.evaluate(() => [...document.querySelectorAll('.screen.window table.standings:not(.nations) tbody tr')].filter(r => /^(The Outer Compact|The Ardent Concord|The Hollow Crown|The Free Cities of Thessar|The Vashti Khanates)/.test((r.querySelector('.hn') || {}).innerText?.trim() || '')).length);
    check(nationRows === 0, `${start}: the standings of the houses list no nation beyond the Reach (${nationRows} listed)`);
    // the standings: each row's figure, and the word its tooltip gives
    const table = await page.evaluate(() => [...document.querySelectorAll('.screen.window table.standings:not(.nations) tbody tr:not(.mine)')].map(r => ({
      name: (r.querySelector('.hn') || {}).innerText?.trim() || '', figure: ((r.querySelector('.hu-c-to') || {}).innerText || '').trim(), tip: (r.querySelector('.hu-c-to [title]') || r).getAttribute('title') || '' })));
    for (const r of table) for (const p of pairs(r.tip)) check(fits(lean(p.word), p.figure), `${start}: the standings, ${r.name}: "${p.word}" beside ${p.figure}`);
    await shot(page, start + '-houses');
    // the page of each of the houses whose figure is not nothing (six at most), and of the first house: the word beside the figure
    const pick = table.filter(r => num(r.figure) !== 0 && !isNaN(num(r.figure))).slice(0, 6).map(r => r.name);
    if (pick.length === 0 && table.length) pick.push(table[0].name);
    let shotCard = false;
    for (const name of pick) {
      await page.evaluate(n => { const r = [...document.querySelectorAll('.screen.window table.standings:not(.nations) tbody tr')].find(x => (x.querySelector('.hn') || {}).innerText?.trim() === n); r?.click(); }, name);
      await page.waitForTimeout(1200);
      const card = await page.evaluate(() => ({ lede: (document.querySelector('.screen.window .hu-page .hu-lede') || {}).innerText || '',
        big: (document.querySelector('.screen.window .hu-disp.big') || {}).innerText || '', bigTip: (document.querySelector('.screen.window .hu-disp.big') || {}).getAttribute?.('title') || '',
        dealings: (document.querySelector('.screen.window [data-dealings]') || {}).innerText || '' }));
      const ps = pairs(card.lede);
      // a word in the lede with no figure of its own stands for the large figure beside it
      const bare = card.lede.match(/(thinks nothing of you|thinks well of you|thinks ill of you|is indifferent to you)(?![^()]{0,40}\()/i);
      if (bare && card.big) ps.push({ word: bare[1], figure: num(card.big) });
      for (const p of pairs(card.bigTip)) ps.push(p);
      check(ps.length > 0, `${start}: ${name}'s page says in words what it thinks of you (${card.lede.slice(0, 120).replace(/\s+/g, ' ')})`);
      for (const p of ps) check(fits(lean(p.word), p.figure), `${start}: ${name}: "${p.word}" beside ${p.figure > 0 ? '+' : ''}${p.figure}`);
      const head = card.dealings.match(/^(.*?) thinks ([+−-]?\d+) of you/);
      if (head && /head/i.test(card.bigTip + card.big)) check(num(card.big) === num(head[2]), `${start}: ${name}: the large figure, its head's, is the figure the Dealings give for ${head[1]} (${card.big.replace(/\s+/g, ' ')} and ${head[2]})`);
      console.log(`  ${name}: ${card.lede.replace(/\s+/g, ' ').slice(0, 220)} | ${card.big.replace(/\s+/g, ' ')} | ${card.dealings.replace(/\s+/g, ' ').slice(0, 60)}`);
      if (!shotCard) { shotCard = true; await shot(page, start + '-house-card'); }
      await page.evaluate(() => document.querySelector('.screen.window .hu-page .back')?.click()); await page.waitForTimeout(800);
    }

    await rail(page, 'senate');
    const facts = await page.evaluate(() => { const f = document.querySelector('.screen.window .ui-facts'); return f ? [...f.querySelectorAll('span')].map(s => (s.innerText || '') + ' | ' + (s.getAttribute('title') || '')).join(' ## ') : ''; });
    const sits = facts.match(/(\d+) of the (\d+) houses/); const plain = facts.match(/(\d+) houses?\b/);
    if (sits) said.push(['Senate, the facts ("' + sits[0] + '")', +sits[2]]); else if (plain) said.push(['Senate, the facts ("' + plain[0] + '")', +plain[1]]);
    figs = await figures(page);
    const seats = figs.find(f => /^Your seats/i.test(f.label)); const seatOf = seats && seats.tip.match(/of (?:the )?(\d+) houses/); if (seatOf) said.push(['Senate, the seats tooltip', +seatOf[1]]);
    await shot(page, start + '-senate');
    await tab(page, 'offices');
    const meter = await page.evaluate(() => { const m = [...document.querySelectorAll('.screen.window .sn-legit .ui-meter')].find(x => /Legitimacy/i.test((x.querySelector('.ui-meter-l') || {}).innerText || '')); return m ? (m.querySelector('.ui-val') || {}).innerText || '' : null; });
    if (meter != null) check(!/\d\s*\/\s*\d/.test(meter), `${start}: the Senate's legitimacy is no fraction ("${meter.trim()}")`);

    const n = said.map(x => x[1]); const one = n.length > 0 && n.every(x => x === n[0]);
    check(one, `${start}: the House, Houses and Senate windows give one count of houses: ${said.map(([w, v]) => `${w} ${v}`).join('; ')}`);
    return n[0];
  };

  // ---- The Academy: the start card, its words and the Academy's own screen give one age
  if (run('academy')) {
    const { ctx, page } = await open();
    const plate = await page.evaluate(() => { const b = document.querySelector('.scenario[data-scenario="the_academy"]'); return b ? { age: ((b.querySelector('.fr-age') || {}).innerText || '').replace(/[^\d]/g, ''), tip: b.getAttribute('title') || '' } : null; });
    check(!!plate, 'The Academy has a start card on the title');
    await page.click('.scenario[data-scenario="the_academy"]'); await page.waitForTimeout(1500);
    const card = await page.evaluate(() => { const h = document.querySelector('[data-creator="the_academy"]'); if (!h) return null; const fig = [...h.querySelectorAll('.ui-plinth .ui-fig')].find(f => /^Age$/i.test((f.querySelector('.ui-fig-l') || {}).innerText?.trim() || ''));
      return { age: fig ? (fig.querySelector('.ui-fig-v') || {}).innerText || '' : '', lede: (h.querySelector('.ui-lede-head') || {}).innerText || '', body: (h.querySelector('.fr-lede') || {}).innerText || '' }; });
    const WORD = { fifteen: 15, sixteen: 16, seventeen: 17, eighteen: 18, nineteen: 19, twenty: 20 };
    const wordsIn = t => [...t.toLowerCase().matchAll(/\b(fifteen|sixteen|seventeen|eighteen|nineteen|twenty)\b/g)].map(m => WORD[m[1]]).concat([...t.matchAll(/, (\d{2}),/g)].map(m => +m[1]));
    const ages = [['the card', +plate?.age]];
    if (card) { ages.push(['the creator\'s figure', num(card.age)]); for (const a of wordsIn(card.lede + ' ' + card.body)) ages.push(['the creator\'s words', a]); }
    for (const a of wordsIn(plate?.tip || '')) ages.push(['the card\'s tooltip', a]);
    console.log('  The Academy: ' + (card ? card.lede : '') + ' | ' + (plate?.tip || '').split('\n')[1]);
    await shot(page, 'academy-card', null);
    await page.click('button.begin'); await page.waitForSelector('.academy', { timeout: 180000 }); await page.waitForTimeout(2500);
    const inGame = await page.evaluate(() => { const f = [...document.querySelectorAll('.academy .ui-facts span')].find(s => /^Cadet /.test(s.innerText.trim())); return f ? f.innerText : ''; });
    const m = inGame.match(/, (\d+)\s*$/); if (m) ages.push(['the Academy screen', +m[1]]);
    console.log('  in the Academy: ' + inGame.trim());
    check(ages.length >= 3 && ages.every(a => a[1] === ages[0][1]), 'The Academy: the start card, its words and the Academy screen give one age: ' + ages.map(([w, a]) => `${w} ${a}`).join('; '));
    await shot(page, 'academy-in', '.academy');
    await ctx.close();
  }

  // ---- The Old Lion: the count of houses, the words beside the figures, no fraction
  if (run('oldlion')) {
    const { ctx, page } = await open(); await begin(page, 'The Old Lion');
    await counts(page, 'oldlion');
    await ctx.close();
  }

  // ---- The Imperial Court: the same, and the Senate and the lecture on the consuls
  if (run('court')) {
    const { ctx, page } = await open(); await begin(page, 'The Imperial Court');
    await counts(page, 'court');
    await rail(page, 'senate');
    const consulFact = await page.evaluate(() => { const f = document.querySelector('.screen.window .ui-facts'); if (!f) return ''; return [...f.querySelectorAll('span')].map(s => (s.innerText || '') + ' ' + (s.getAttribute('title') || '')).join(' ## '); });
    await tab(page, 'offices');
    const offices = await page.evaluate(() => (document.querySelector('.screen.window .ui-wbody') || {}).innerText || '');
    await shot(page, 'court-senate-offices');
    const senateText = consulFact + ' ' + offices;
    const elects = /consuls? (?:are )?elected (?:in \d+|this year|next year|at the (?:year's )?end)|are elected every|The consuls are elected/i.test(senateText);
    // under a throne the Senate speaks of no consul at all, not even to say there is none (the persona loop, round 3): its header names the place at court
    const none = !/consul/i.test(senateText) && /place at court|the throne gives every office|the offices are yours/i.test(senateText);
    // the lecture, from the handbook (the ? key)
    await page.keyboard.press('?'); await page.waitForTimeout(900);
    await page.evaluate(() => document.querySelector('[data-hb-tab="lectures"]')?.click()); await page.waitForTimeout(700);
    await page.evaluate(() => { const d = document.querySelector('[data-lecture="the_senate"]'); if (d) d.open = true; d?.scrollIntoView(); }); await page.waitForTimeout(600);
    const lecture = await page.evaluate(() => (document.querySelector('[data-lecture="the_senate"]') || {}).innerText || '');
    await shot(page, 'court-lecture', '[data-handbook]');
    const lectureNone = /no consuls?|no election/i.test(lecture) && !/(?:every|each) ten(?:th)? years?.{0,40}consul|elect two consuls/i.test(lecture);
    console.log('  the Senate: ' + senateText.replace(/\s+/g, ' ').match(/[^.#]*consul[^.#]*/gi)?.slice(0, 3).join(' / '));
    console.log('  the lecture: ' + (lecture.match(/[^.]*consul[^.]*\./i) || [''])[0].trim());
    check(!elects, 'The Imperial Court: the Senate does not say that consuls are elected under the Imperium');
    check(none, 'The Imperial Court: the Senate speaks of no consul under the Imperium, and names the place at court');
    check(lectureNone, 'The Imperial Court: the lecture says that no consul is elected under the Imperium');
    check(!elects && none && lectureNone, 'The Imperial Court: the Senate and the lecture agree on the consuls');
    await page.keyboard.press('Escape'); await page.waitForTimeout(400);
    await ctx.close();
  }

  console.log('errors in the page: ' + errors.length + (errors.length ? ' ' + errors.slice(0, 3).join(' | ') : ''));
  if (errors.length) fails.push('errors in the page');
  console.log(fails.length ? `FAILED: ${fails.length} check${fails.length === 1 ? '' : 's'}` : 'facts agree');
  await browser.close();
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
