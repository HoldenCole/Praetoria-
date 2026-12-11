// The sound and the music (docs/WEB_CLIENT.md, "Sound and music" and "Settings"; docs/STEAM_REVIEW.md, item 1). Checks that the page has
// its sound API and makes nothing before the first touch; that Options has the switch and the three levels at their moderate defaults; that
// a level moved is kept in the browser and read again after a reload; that the switch and N turn the sound off and on, and N says so in
// the corner; that the cues are asked for where they happen (a report opened, an answer given, End Year: a spy wraps the page's
// praetoriaSound.play); that the music's mood follows the game; that every cue and every mood renders away from the speakers with sound in
// it and no fault in its samples; and that a page with no Web Audio at all plays a year through in silence with no error.
//
//   node sound.js                 the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// Exits 1 on a failed check or an error in the page. A picture of Options goes to PRAETORIA_SHOTS (default ./shots), sound-options.png.
const { chromium } = require('playwright');
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization', '--autoplay-policy=user-gesture-required'] });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const watch = page => { const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300))); return errors; };
  const ctx = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
  const page = await ctx.newPage(); page.setDefaultTimeout(180000); const errors = watch(page);
  const wait = ms => page.waitForTimeout(ms);
  const state = () => page.evaluate(() => JSON.parse(praetoriaSound.state()));
  const stored = () => page.evaluate(() => { try { return JSON.parse(localStorage.getItem('praetoria.sound') || 'null'); } catch (e) { return 'unreadable'; } });

  // ---------------- the title: the API is there, and silent until touched ----------------
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
  await page.evaluate(() => { try { localStorage.removeItem('praetoria.sound'); localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  let st = await state();
  check(st.supported, 'the browser has Web Audio, and the page its sound API');
  check(!st.started && !st.running, `nothing is made before the first click or key (${JSON.stringify({ started: st.started, running: st.running })})`);
  check(st.mood === 'title', `the music waits in the title's mood (${st.mood})`);
  const cues = await page.evaluate(() => praetoriaSound.cues), moods = await page.evaluate(() => praetoriaSound.moods);
  check(cues.length === 20, `20 cues (${cues.join(', ')})`); check(moods.join() === 'title,peace,war,grief', `four moods (${moods.join(', ')})`);

  // ---------------- every cue and mood rendered away from the speakers ----------------
  for (const c of cues) {
    const r = await page.evaluate(c => praetoriaSound.render(c, 12), c);   // the room rings on after the longest, the toll struck twice
    check(r && r.bad === 0 && r.peak > 0.02 && r.peak <= 1 && r.heard > 0.05 && r.heard < 11, `the cue ${c} sounds and ends: peak ${r && r.peak}, heard for ${r && r.heard}s, ${r && r.bad} faults`);
  }
  for (const m of moods) {
    const r = await page.evaluate(m => praetoriaSound.render('music:' + m, 40, false, 22050), m);
    check(r && r.bad === 0 && r.rms > 0.005 && r.peak < 0.9, `the music in the ${m} mood plays 40s: rms ${r && r.rms}, peak ${r && r.peak}, ${r && r.bad} faults`);
  }

  // ---------------- Options: the switch, the three levels, kept ----------------
  await page.mouse.click(5, 5);   // the first touch: the context is made
  await wait(400); st = await state();
  check(st.started && st.running, `the first click starts the sound (${JSON.stringify({ started: st.started, running: st.running, playing: st.playing })})`);
  await wait(1200); st = await state();
  check(st.playing === 'title', `the title's music plays after it (${st.playing})`);
  await page.click('[data-title-settings]'); await page.waitForSelector('[data-settings-box]');
  const rows = () => page.evaluate(() => ({
    sound: document.querySelector('[data-set-sound]')?.dataset.setSound, mute: document.querySelector('[data-set-mute]')?.innerText.trim(),
    levels: Object.fromEntries([...document.querySelectorAll('[data-volume]')].map(e => [e.dataset.volume, +e.value])),
    shown: Object.fromEntries([...document.querySelectorAll('[data-volume-now]')].map(e => [e.dataset.volumeNow, e.innerText.trim()])),
    names: [...document.querySelectorAll('[data-volume-row] > b')].map(e => e.innerText.trim()),
    tips: [...document.querySelectorAll('[data-set-sound] .ui-info, [data-volume-row] .ui-info')].map(e => e.title),
    key: [...document.querySelectorAll('.set-keys kbd')].some(k => k.innerText.trim() === 'N'),
    none: /no music or sound yet|None in the game yet/.test(document.querySelector('[data-settings-box]').innerText),
  }));
  let r = await rows();
  check(r.sound === 'on' && r.mute === 'On', `Options has the sound's switch, on (${r.sound}, ${r.mute})`);
  check(JSON.stringify(r.levels) === JSON.stringify({ master: 80, music: 50, effects: 70 }), `the three levels at their moderate defaults (${JSON.stringify(r.levels)})`);
  check(r.names.join() === 'Volume,Music,Effects' && r.shown.music === '50%', `named Volume, Music and Effects, each with its figure (${r.names.join(', ')}; ${JSON.stringify(r.shown)})`);
  check(r.tips.length === 4 && r.tips.every(t => t.length > 30 && !/[—–_{}]|\(s\)/.test(t)), 'each row has its plain "i"');
  check(r.key, 'the keys list N'); check(!r.none, 'the old "no sound yet" row is gone');
  await page.locator('[data-settings-box]').screenshot({ path: `${shots}/sound-options.png` }).catch(() => {});
  // a level moved: the keyboard on the music's slider, then the effects' set by a drag's end
  await page.focus('[data-volume=music]'); for (let i = 0; i < 4; i++) await page.keyboard.press('ArrowLeft');
  await wait(500); r = await rows(); let kept = await stored();
  check(r.levels.music === 30 && r.shown.music === '30%', `the music's level moves by the keys, 5 at a time (${r.levels.music}, ${r.shown.music})`);
  check(kept && kept.music === 30, `and is kept in the browser at once (${JSON.stringify(kept)})`);
  await page.$eval('[data-volume=effects]', e => { e.value = '45'; e.dispatchEvent(new Event('input', { bubbles: true })); e.dispatchEvent(new Event('change', { bubbles: true })); });
  await wait(500); kept = await stored(); st = await state();
  check(kept && kept.effects === 45 && st.settings.effects === 45, `the effects' level set and kept (${kept && kept.effects}), and the sound follows it (${st.settings.effects})`);
  const chimed = await page.evaluate(() => praetoriaSound.heard.slice(-3).map(h => h.cue));
  check(chimed.includes('chime'), `letting the effects' level go plays the chime at it (${chimed.join(', ')})`);
  // the switch, and N
  await page.click('[data-set-mute]'); await wait(700); r = await rows(); st = await state(); kept = await stored();
  check(r.sound === 'off' && r.mute === 'Off' && st.settings.muted && kept.muted === true, 'the switch turns the sound off, and it is kept');
  check(!st.running, `while off the page's sound rests (${st.running ? 'running' : 'suspended'})`);
  await page.click('[data-set-mute]'); await wait(700); st = await state();
  check(!st.settings.muted && st.running, 'and on again');
  await page.keyboard.press('Escape'); await wait(600);
  // a reload keeps it all
  await page.reload({ waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
  st = await state();
  check(st.settings.music === 30 && st.settings.effects === 45 && st.settings.master === 80 && !st.settings.muted, `after a reload the levels are as left (${JSON.stringify(st.settings)})`);

  // ---------------- a saga: the cues where they happen ----------------
  await page.evaluate(() => {   // the spy: every cue asked for, played or not
    window.__cues = []; const play = praetoriaSound.play;
    praetoriaSound.play = (name, delay, polite) => { window.__cues.push({ cue: name, delay: +delay || 0, polite: !!polite, at: Math.round(performance.now()) }); return play(name, delay, polite); };
  });
  const asked = () => page.evaluate(() => window.__cues.map(c => c.cue));
  const since = async n => (await asked()).slice(n);
  await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 120000 });
  await wait(2500);
  st = await state();
  check(st.mood === 'peace' || st.mood === 'war', `in a saga the music leaves the title's mood (${st.mood})`);
  let n = (await asked()).length;
  await page.locator('[data-report]:not(.done)').first().click(); await page.waitForSelector('.ev-win'); await wait(600);
  let got = await since(n); check(got.includes('report'), `a report opened is heard (${got.join(', ') || 'nothing'})`);
  n = (await asked()).length;
  const open = page.locator('.ev-win .ev-ch.choice:not(.locked)');
  if (await open.count() > 0) { await open.first().click(); await wait(800); got = await since(n); check(got.includes('answer'), `an answer given is heard (${got.join(', ') || 'nothing'})`); }
  else check(false, 'the first report has an answer open');
  // the windows: one opened by its key and closed by Esc
  await page.keyboard.press('Escape'); await wait(500);
  n = (await asked()).length;
  await page.keyboard.press('3'); await wait(900); got = await since(n); check(got.includes('open'), `a window opened by its key is heard (${got.join(', ') || 'nothing'})`);
  n = (await asked()).length;
  await page.keyboard.press('Escape'); await wait(900); got = await since(n); check(got.includes('close'), `and closed by Esc (${got.join(', ') || 'nothing'})`);
  // N: off, said in the corner, and on again
  await page.keyboard.press('n'); await wait(600);
  st = await state(); let note = await page.evaluate(() => [...document.querySelectorAll('.toast.note')].map(t => t.innerText).join(' | '));
  check(st.settings.muted && /sound is off/i.test(note) && /\bN\b/.test(note), `N turns the sound off and the corner says so with the key (${note.replace(/\s+/g, ' ')})`);
  await page.keyboard.press('n'); await wait(600);
  st = await state(); check(!st.settings.muted, 'N again turns it on');
  // End Year: the bell at the press
  n = (await asked()).length; const t0 = await page.$eval('[data-turn]', e => +e.dataset.turn);
  await page.click('button.endturn'); await wait(2500);
  if (await page.$('[data-confirm]')) { await page.click('[data-confirm=yes]'); await wait(2500); }
  await page.waitForFunction(t => +document.querySelector('[data-turn]').dataset.turn > t, t0, { timeout: 120000 });
  await wait(4000);
  got = await since(n); const bell = got.indexOf('year');
  check(bell >= 0 && got.slice(0, bell).every(c => c === 'open' || c === 'press'), `End Year rings its bell, first but for the question asked before it (${got.join(', ') || 'nothing'})`);
  check(got.filter(c => c === 'year').length === 1, 'once');
  check(!got.slice(bell + 1).some(c => c === 'open' || c === 'report'), 'and what the year brings to the front is not heard over it as windows and reports');
  const all = await page.evaluate(() => window.__cues);
  check(all.every(c => cues.includes(c.cue)), 'every cue asked for is one of the script\'s');
  check(await page.evaluate(() => praetoriaSound.heard.length > 0 && praetoriaSound.heard.some(h => h.played)), 'and some were played');
  // a press on a button and a tab, heard from the page itself (first the year's cards and its brief are closed, as a player would)
  for (let i = 0; i < 8 && await page.$('[data-moment], [data-year-brief], .epilogue.succession, [data-stop-box]'); i++) { await page.keyboard.press('Enter'); await wait(900); }
  if (await page.$('.ev-win')) { await page.keyboard.press('Escape'); await wait(600); }
  await page.keyboard.press('3'); await wait(900);
  const tab = page.locator('.ui-tab:not(.on)').first();
  // a press is the page's own (js/sound.js hears the click), so it is read from what the page heard, not from the spy
  const heardNow = () => page.evaluate(() => praetoriaSound.heard.length ? praetoriaSound.heard[praetoriaSound.heard.length - 1].at : 0);
  const heardSince = at => page.evaluate(at => praetoriaSound.heard.filter(h => h.at > at).map(h => h.cue), at);
  check(await tab.count() > 0, 'the House window has a tab to turn');
  if (await tab.count() > 0) { const h0 = await heardNow(); await tab.click(); await wait(400); got = await heardSince(h0); check(got.join() === 'tab', `a tab is heard as a tab, and only so (${got.join(', ') || 'nothing'})`); }
  const dead = page.locator('button[disabled]:visible').first();
  if (await dead.count() > 0) { const h0 = await heardNow(); await dead.click({ force: true }).catch(() => {}); await wait(400); got = await heardSince(h0); check(got.includes('deny'), `a button that cannot be pressed knocks (${got.join(', ') || 'nothing'})`); }
  else console.log('  (no dark button on the screen to press)');
  await page.keyboard.press('Escape'); await wait(600);
  check(errors.length === 0, `no error in the page (${errors.slice(0, 3).join(' | ')})`);

  // ---------------- a page with no Web Audio at all ----------------
  const bareCtx = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
  const bare = await bareCtx.newPage(); bare.setDefaultTimeout(180000); const bareErrors = watch(bare);
  await bare.addInitScript(() => { delete window.AudioContext; delete window.webkitAudioContext; delete window.OfflineAudioContext; delete window.webkitOfflineAudioContext; });
  await bare.goto(base, { waitUntil: 'networkidle' }); await bare.waitForSelector('.title-screen', { timeout: 120000 });
  await bare.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  const bs = await bare.evaluate(() => JSON.parse(praetoriaSound.state()));
  check(!bs.supported && !bs.started, 'with no Web Audio the API is there and makes nothing');
  check(await bare.evaluate(() => praetoriaSound.play('year') === false && praetoriaSound.mood('war') === 'war'), 'a cue asked for is not played, and nothing throws');
  check(await bare.evaluate(async () => (await praetoriaSound.render('year')) === null), 'a render asked for is null');
  await bare.mouse.click(5, 5);
  await bare.click('.scenario:has-text("The Old Lion")'); await bare.click('button.begin'); await bare.waitForSelector('.gs-shell', { timeout: 120000 });
  await bare.waitForTimeout(2000);
  const b0 = await bare.$eval('[data-turn]', e => +e.dataset.turn);
  await bare.click('button.endturn'); await bare.waitForTimeout(2500);
  if (await bare.$('[data-confirm]')) { await bare.click('[data-confirm=yes]'); await bare.waitForTimeout(2500); }
  await bare.waitForFunction(t => +document.querySelector('[data-turn]').dataset.turn > t, b0, { timeout: 120000 });
  await bare.keyboard.press('n'); await bare.waitForTimeout(500);
  check(bareErrors.length === 0, `a year played through in silence, N pressed, and no error (${bareErrors.slice(0, 3).join(' | ')})`);

  await browser.close();
  console.log(fails.length ? `\n${fails.length} FAILED` : '\nall passed');
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
