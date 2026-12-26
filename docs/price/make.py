# Writes the price page (docs/price/index.html) and the two tables in docs/PRICE.md from prices.json (what each buyer would pay for each
# version) and raises.json (what they say would raise it, merged and ranked, with where each stands). After a round: `python3 docs/price/make.py`.
import json, os, re, html
D = os.path.dirname(os.path.abspath(__file__))
R, W = json.load(open(D + '/prices.json')), json.load(open(D + '/raises.json'))
B = [('strategy', 'Grand strategy'), ('story', 'Story'), ('war', 'War gamer'), ('casual', 'Casual')]
B = [b for b in B if all(b[0] in r for r in R)]   # a buyer still playing is left out of the page and the average until they have priced every version
Q = ['buy_at_10', 'buy_at_15', 'buy_at_20', 'buy_at_30', 'refund']
mean = lambda r, q: sum(r[b][q] for b, _ in B) / len(B)
usd = lambda x: f'${x:.2f}'
def gain(x): return sum(x['adds'].values()) / len(B)   # what it adds to the average: a buyer who did not ask for it counts nothing
W.sort(key=lambda x: (-gain(x), x['what']))
names = dict(B)
rows = ['| ' + ' | '.join([r['build'], *[usd(r[b]['pay']) for b, _ in B], f"**{usd(mean(r, 'pay'))}**", *[f'{mean(r, q):.0f}%' for q in Q]]) + ' |' for r in R]
head = '| Version | ' + ' | '.join(n for _, n in B) + ' | **Average** | Buy at $9.99 | at $14.99 | at $19.99 | at $29.99 | Refund |\n|' + '---|' * (7 + len(B)) + '\n'
wants = [f"| {i + 1} | {x['what']} | {', '.join(f'{names[b]} ${v:g}' for b, v in x['adds'].items())} | {usd(gain(x))} | {x['state']} |" for i, x in enumerate(W)]
whead = '| # | Fix or feature | Who asked, and what it adds to their price | On the average | Where it stands |\n|---|---|---|---|---|\n'
md = D + '/../PRICE.md'; t = open(md).read()
put = lambda t, k, s: re.sub(rf'<!-- {k} -->.*?<!-- end {k} -->', lambda m: f'<!-- {k} -->\n{s}\n<!-- end {k} -->', t, flags=re.S)
t = put(put(t, 'prices', head + '\n'.join(rows)), 'raises', whead + '\n'.join(wants)); open(md, 'w').write(t)
page = open(D + '/page.html').read(); a, z = R[0], R[-1]; d = mean(z, 'pay') - mean(R[-2], 'pay')
slim = [{'n': r['build'], 'note': r['note'], 'p': [r[b]['pay'] for b, _ in B], 'b': [round(mean(r, q)) for q in Q]} for r in R]
wish = [{'t': x['what'], 'g': round(gain(x), 2), 'w': [[names[b], v] for b, v in x['adds'].items()], 's': x['state'], 'k': x['kind']} for x in W]
js = lambda x: json.dumps(x, ensure_ascii=False).replace('<', '\\u003c')
SAY = ['', 'one', 'two', 'three', 'four'][len(B)]; WAIT = '' if len(B) == 4 else ' The fourth, a casual player, is still playing and will be added.'
for k, v in {'/*WHO*/': js([n for _, n in B]), '{{SAY}}': SAY, '{{WAIT}}': WAIT, '/*DATA*/': js(slim), '/*WISH*/': js(wish), '{{FIRST}}': usd(mean(a, 'pay')), '{{LAST}}': usd(mean(z, 'pay')), '{{GIVEN}}': usd(sum(z.get('given', {}).get(b, z[b]['pay']) for b, _ in B) / len(B)), '{{FIRSTNAME}}': html.escape(a['build']),
             '{{CHANGE}}': ('up ' if d > 0 else 'down ') + usd(abs(d)) if abs(d) >= .005 else 'no change', '{{B20}}': f"{mean(z, 'buy_at_20'):.0f}%", '{{A20}}': f"{mean(a, 'buy_at_20'):.0f}%",
             '{{RF}}': f"{mean(z, 'refund'):.0f}%", '{{RA}}': f"{mean(a, 'refund'):.0f}%"}.items(): page = page.replace(k, v)
open(D + '/index.html', 'w').write(page); print('\n'.join(rows)); print('\n'.join(wants))
