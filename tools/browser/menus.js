// The drop-down menus under a real hand (docs/VISUAL_SYSTEM.md 4.12): a menu opened with the mouse stays open, an option answers a slow
// press, Tab goes into the menu without shutting it, and a click elsewhere shuts it. Uses the Office's room menu, takes each of the
// four rooms in turn and photographs it. The other menus share the same rule (index.html, praetoria's keys).
//
//   node menus.js          the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// Exits 1 on a failed check or an error in the page. Pictures go to PRAETORIA_SHOTS (default ./shots), named office-*.png.
const { chromium } = require('playwright');
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch(); const page = await browser.newPage({ viewport: { width: 1440, height: 900 } }); page.setDefaultTimeout(60000);
  const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const wait = ms => page.waitForTimeout(ms);
  await page.addInitScript(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'off'); } catch (e) {} });
  await page.goto(base, { waitUntil: 'networkidle' }); await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell'); await wait(3000);
  for (let i = 0; i < 6 && (await page.$('.ev-veil, .overlay')); i++) { await page.keyboard.press('Escape'); await wait(500); }
  await page.$$eval('button', bs => bs.filter(b => b.textContent.includes('Office'))[0].click()); await page.waitForSelector('.or-paint'); await wait(1200);
  const pick = '[data-room-pick]', options = '.or-room-menu [role=option]', open = () => page.$(options).then(e => !!e);
  await page.click(pick); await wait(900); check(await open(), 'a menu opened with the mouse stays open');
  await page.keyboard.press('Tab'); await wait(500); check(await open(), 'Tab goes into the menu without shutting it');
  await page.mouse.click(300, 600); for (let i = 0; i < 15 && await open(); i++) await wait(200); check(!(await open()), 'a click elsewhere shuts it');
  const count = await page.click(pick).then(() => wait(400)).then(() => page.$$eval(options, e => e.length)); await page.click(pick); await wait(400); check(!(await open()), 'a second click on its button shuts it');
  const seen = new Set();
  for (let i = 0; i < count; i++) {
    await page.click(pick); await wait(400); await (await page.$$(options))[i].click({ delay: 450 }); await wait(1300);   // a slow press
    const room = await page.$eval('.office-room', e => e.dataset.room); seen.add(room); await page.screenshot({ path: `${shots}/office-${room}.png` });
  }
  check(seen.size === 4, `each of the four rooms can be taken (${[...seen].join(', ')})`);
  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.join(' | ') : ''));
  await browser.close(); console.log(fails.length ? `${fails.length} failed` : 'all passed'); process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error('FAILED ' + e.message); process.exit(1); });
