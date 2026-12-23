"""The air, the glow and the brush over a rendered scene.   python finish.py RAW OUT [name ...] [--works]
--works: the buildings, saved at 600 by 400, with the list of them the game reads."""
import sys, os, json, glob
import numpy as np, cv2
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'heads'))
from PIL import Image
def smooth(x, r=2):
    """a light painter's smoothing: each point takes the calmest of the four squares beside it"""
    P = r + 2; x = cv2.copyMakeBorder(x, P, P, P, P, cv2.BORDER_REPLICATE); h, w = x.shape[:2]; k = r + 1; m = cv2.blur(x, (k, k)); v = cv2.blur(x * x, (k, k)) - m * m; v = v.sum(2); o = r // 2 + r % 2; best = np.full((h, w), 9e9, np.float32); out = x.copy()
    for dy in (-o, o):
        for dx in (-o, o): a = np.roll(m, (dy, dx), (0, 1)); b = np.roll(v, (dy, dx), (0, 1)); q = b < best; best[q] = b[q]; out[q] = a[q]
    return out[P:-P, P:-P]
def noise(h, w, s, seed): return cv2.GaussianBlur(np.random.default_rng(seed).random((h, w)).astype(np.float32), (0, 0), s)
def one(f, out, q=84, size=None):
    n = os.path.basename(f)[:-4]; a = json.load(open(f[:-4] + '.json')); x = cv2.cvtColor(cv2.imread(f), cv2.COLOR_BGR2RGB).astype(np.float32) / 255; h, w = x.shape[:2]; k = w / 1920
    if a.get('haze'):
        T = cv2.imread(f[:-4] + '.far.png', cv2.IMREAD_UNCHANGED).astype(np.float32) / 65535; T = T if T.ndim == 2 else T[..., 0]; c = np.clip(np.array(a['haze'][1], np.float32), 0, 4) ** (1 / 2.2); c = c / max(1, c.max()) * .92; bank = noise(h, w, 60 * k, 5); bank = (bank - bank.min()) / (np.ptp(bank) + 1e-6); m = (1 - T) * (.80 + .4 * bank); m = np.clip(m, 0, .93)[..., None]; x = x * (1 - m) + c * m
    L = x.max(2); hot = np.clip((L - .72) / .28, 0, 1)[..., None] * x; g = sum(cv2.GaussianBlur(hot, (0, 0), s * k) * p for s, p in ((5, .30), (18, .24), (60, .22))) * a.get('bloom', .9); x = 1 - (1 - np.clip(x, 0, 1)) * (1 - np.clip(g, 0, 1))
    p = smooth(x, 2); x = p * .5 + x * .5; gr = noise(h, w, .8, 2); gr = (gr - gr.mean()) / gr.std(); x = x + gr[..., None] * .010 * (1 - np.abs(x.mean(2, keepdims=True) * 2 - 1) * .5)
    lum = x.mean(2, keepdims=True); x = x + (x - lum) * .16; x = x + (np.array([.010, .002, -.012]) * np.clip(lum - .4, 0, 1) + np.array([-.006, 0, .012]) * np.clip(.4 - lum, 0, 1)); y_, x_ = np.mgrid[-1:1:h * 1j, -1:1:w * 1j]; x = x * (1 - .24 * np.clip(np.hypot(x_ * .8, y_ * .72) - .35, 0, 1) ** 1.6)[..., None]
    im = Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)); im = im.resize(size, Image.LANCZOS) if size else im; im.save(os.path.join(out, n + '.webp'), 'WEBP', quality=q, method=6); return n
if __name__ == '__main__':
    A = [a for a in sys.argv[1:] if a != '--works']; works = len(A) < len(sys.argv) - 1; raw, out, names = A[0], A[1], A[2:]; os.makedirs(out, exist_ok=True)
    for f in sorted(glob.glob(raw + '/*.png')):
        n = os.path.basename(f)[:-4]
        if not n.endswith('.far') and os.path.exists(f[:-4] + '.json') and (not names or n in names): one(f, out, 84, (600, 400) if works else None)
    if works: json.dump({'works': sorted(os.path.basename(f)[:-5] for f in glob.glob(out + '/*.webp'))}, open(os.path.join(out, 'manifest.json'), 'w'))
