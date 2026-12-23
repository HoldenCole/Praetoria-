# Moves the interface's old metals to the porphyry look (docs/VISUAL_SYSTEM.md): every slate and near-black blue in the sheets and frames
# becomes porphyry, every steel verdigris, every gold flame. Works in OKLCH, so a colour keeps its lightness and reads as it did.
# Run once over a file still in the old colours: python3 tools/art/look/dye.py <files>
import sys, re, math
def lin(c): c /= 255; return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
def gam(c): c = min(1, max(0, c)); return round(255 * (12.92 * c if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055))
def lch(r, g, b):
    r, g, b = map(lin, (r, g, b))
    l, m, s = [x ** (1 / 3) for x in (.4122214708 * r + .5363325363 * g + .0514459929 * b, .2119034982 * r + .6806995451 * g + .1073969566 * b, .0883024619 * r + .2817188376 * g + .6299787005 * b)]
    L, A, B = .2104542553 * l + .7936177850 * m - .0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .8086757660 * s
    return L, math.hypot(A, B), math.degrees(math.atan2(B, A)) % 360
def rgb(L, C, h):
    A, B = C * math.cos(math.radians(h)), C * math.sin(math.radians(h))
    l, m, s = (L + .3963377774 * A + .2158037573 * B) ** 3, (L - .1055613458 * A - .0638541728 * B) ** 3, (L - .0894841775 * A - 1.2914855480 * B) ** 3
    return [gam(x) for x in (4.0767416621 * l - 3.3077115913 * m + .2309699292 * s, -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s, -.0041960863 * l - .7034186147 * m + 1.7076147010 * s)]
def move(c):
    L, C, h = lch(*c)
    if 215 < h < 300 and .004 < C < .1:
        if L < .44: return rgb(L + .012, min(.055, .014 + .125 * L), 352)          # slate: porphyry
        return rgb(L, .075 if L < .8 else .05 if L < .92 else .025, 172)            # steel: verdigris
    if 62 < h < 102 and C > .055 and L > .3: return rgb(L, C * 1.12, 50)            # gold: flame
    return c
def hexed(m):
    s = m.group(1); a = ''
    if len(s) in (3, 4): s = ''.join(x * 2 for x in s)
    if len(s) == 8: s, a = s[:6], s[6:]
    return '#' + ''.join('%02x' % x for x in move([int(s[i:i + 2], 16) for i in (0, 2, 4)])) + a
def func(m): return f"{m.group(1)}({', '.join(map(str, move([int(m.group(i)) for i in (2, 3, 4)])))}"
for p in sys.argv[1:]:
    t = open(p).read(); u = []
    for line in t.split('\n'):
        if not re.search(r'\.sw\b|--own|--reach-edge|--good|--bad:|dye:keep', line):
            line = re.sub(r'(?<![\w&(/])#([0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})(?![\w-])', hexed, line)
            line = re.sub(r'(?<=\()#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})(?![\w-])', hexed, line)
            line = re.sub(r'\b(rgba?)\((\d+), ?(\d+), ?(\d+)', func, line)
        u.append(line)
    open(p, 'w').write('\n'.join(u))
