// node d.js <socket port> <game url> <shots dir>: a browser held open; each POST's body is async JS run with `page`, `shot(name)`, `wait(ms)`, `text()`, `click(label)`
const { chromium } = require('playwright'); const http = require('http'), fs = require('fs');
const [port, url, dir] = process.argv.slice(2); fs.mkdirSync(dir, { recursive: true });
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--mute-audio'] });
  const page = await b.newPage({ viewport: { width: 1440, height: 810 } }); page.setDefaultTimeout(20000); await page.addInitScript(() => { try { localStorage.setItem('praetoria.prologue', 'on'); } catch { } });   // a buyer sees the opening scenes, which the game keeps from scripts
  await page.goto(url, { waitUntil: 'networkidle', timeout: 120000 });
  const wait = ms => page.waitForTimeout(ms), shot = async n => { const f = `${dir}/${n}.png`; await page.screenshot({ path: f, timeout: 60000 }); return f; };
  const text = () => page.evaluate(() => document.body.innerText.replace(/\n{2,}/g, '\n').slice(0, 9000));
  // click the topmost visible thing whose words hold the label
  const click = async label => { const r = await page.evaluate(l => { const q = l.toLowerCase(), c = [...document.querySelectorAll('button,a,[role=button],[role=tab],[role=option],.choice,label,input,[data-rail]')].filter(e => { const r = e.getBoundingClientRect(); if (!r.width || !r.height) return false; const t = ((e.innerText || '') + ' ' + (e.getAttribute('aria-label') || '') + ' ' + (e.title || '')).toLowerCase(); if (!t.includes(q)) return false; const x = Math.min(innerWidth - 2, Math.max(1, r.left + r.width / 2)), y = r.top + r.height / 2; const top = document.elementFromPoint(x, y); return y < 0 || y > innerHeight || !top || e.contains(top) || top.contains(e); }).sort((a, b) => (a.innerText || '').length - (b.innerText || '').length); if (!c.length) return null; c[0].scrollIntoView({ block: 'nearest' }); c[0].click(); return (c[0].innerText || c[0].getAttribute('aria-label') || '').slice(0, 120); }, label); await wait(900); return r === null ? 'NOTHING MATCHES ' + label : 'clicked: ' + r; };
  const A = Object.getPrototypeOf(async () => { }).constructor;
  http.createServer((q, s) => { let c = ''; q.on('data', d => c += d); q.on('end', async () => { try { if (c.trim() === 'quit') { s.end('bye'); await b.close(); process.exit(0); } const r = await new A('page', 'shot', 'wait', 'text', 'click', c)(page, shot, wait, text, click); s.end((typeof r === 'string' ? r : JSON.stringify(r)) + '\n'); } catch (e) { s.end('ERROR ' + e.message.slice(0, 500) + '\n'); } }); }).listen(+port, '127.0.0.1', () => console.log('ready'));
})();
