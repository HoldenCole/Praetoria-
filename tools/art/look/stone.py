# The interface's two surfaces, made here: a seamless porphyry (img/tex/porphyry.webp) and an aged bronze (img/tex/bronze.webp).
import numpy as np
from PIL import Image
rng = np.random.default_rng(68); N = 512
def noise(cut, seed):
    r = np.random.default_rng(seed).standard_normal((N, N)); f = np.fft.fftfreq(N); k = np.hypot(*np.meshgrid(f, f))
    a = np.real(np.fft.ifft2(np.fft.fft2(r) * np.exp(-(k / cut) ** 2))); return (a - a.mean()) / a.std()
def save(rgb, name): Image.fromarray(np.clip(rgb, 0, 255).astype('uint8')).save(f'src/Web/wwwroot/img/tex/{name}.webp', quality=86)
base = np.array([38, 21, 29.]); stone = base + noise(.02, 1)[..., None] * [2.2, 1.2, 1.6] + noise(.2, 2)[..., None] * [1.5, 1, 1.2]
y, x = np.mgrid[:N, :N]
for i in range(1500):   # the stone's crystals: small broken slabs, pale rose, a few dark
    cx, cy, b, t = rng.uniform(0, N), rng.uniform(0, N), rng.gamma(2, .55) + .5, rng.uniform(0, np.pi); a = b * rng.uniform(1, 2.1)
    dx, dy = (x - cx + N / 2) % N - N / 2, (y - cy + N / 2) % N - N / 2; near = (abs(dx) < 14) & (abs(dy) < 14)
    u, v = dx[near] * np.cos(t) + dy[near] * np.sin(t), -dx[near] * np.sin(t) + dy[near] * np.cos(t)
    m = np.clip(1.4 - np.maximum(abs(u) / a, abs(v) / b + .2 * abs(u) / a), 0, 1)[:, None] * rng.uniform(.15, .75)
    c = np.array([96, 60, 66.]) if rng.random() < .72 else np.array([16, 8, 12.]); stone[near] = stone[near] * (1 - m) + c * m
save(stone, 'porphyry')
b = np.array([33, 76, 66.]) + noise(.03, 5)[..., None] * [5, 8, 7] + noise(.25, 6)[..., None] * [2, 2.6, 2.4]
rust = np.clip(noise(.045, 7) - 1.25, 0, 1)[..., None]; pale = np.clip(noise(.06, 8) - 1.1, 0, 1)[..., None]
save(b * (1 - rust * .5) + np.array([88, 62, 44.]) * rust * .5 + pale * [26, 34, 30], 'bronze')
