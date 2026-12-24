// The list of the pictures the first page's people are made of (js/people.js fetches them while the game itself is still loading, so the
// starts are never a row of shadows). Run it after the starts, the cast or the parts change:
//
//   node firstfaces.js           the published game must be served (PRAETORIA_URL); writes src/Web/wwwroot/img/people/first.json
const { chromium } = require('playwright'); const fs = require('fs'), path = require('path');
(async () => {
  const b = await chromium.launch(), p = await b.newPage({ viewport: { width: 1600, height: 1000 } });
  await p.route('**/first.json', r => r.fulfill({ body: '[]', contentType: 'application/json' }));
  await p.goto(process.env.PRAETORIA_URL || 'http://localhost:8112/'); await p.waitForSelector('.title-screen', { timeout: 120000 });
  await p.waitForFunction(() => window.praetoriaPeople?.waiting() === 0 && window.praetoriaPeople.parts().length > 0, null, { timeout: 60000 }); await p.waitForTimeout(1500);
  const l = (await p.evaluate(() => window.praetoriaPeople.parts())).sort(), at = path.join(__dirname, '../../src/Web/wwwroot/img/people');
  fs.writeFileSync(path.join(at, 'first.json'), JSON.stringify(l)); console.log(l.length, 'pictures,', Math.round(l.reduce((n, f) => n + fs.statSync(path.join(at, f + '.webp')).size, 0) / 1024), 'KB'); await b.close();
})();
