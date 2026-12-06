#!/usr/bin/env python3
"""Praetoria — the variants of the moments' paintings (docs/EVENTS.md, "Paintings for the moments"; SceneArt.Variants).

No kind of moment shows the same painting twice running: each has three or more. Where the model of tools/art/scenes.py is not to
hand, each variant is made from a painting already in the set, so it keeps its brushwork and its palette: turned about, framed closer
on another part of the canvas, and graded to another hour (dusk, ember, night, dawn, gold). The descriptions for painting them anew
stand in tools/art/scenes.py under the same names; a variant painted there replaces the one made here.

    python3 tools/art/variants.py src/Web/wwwroot/img/scenes

Deterministic: the same set in gives the same set out.
"""
import os, sys
from PIL import Image, ImageEnhance, ImageOps

W, H = 768, 352
# name: (source, mirrored, zoom, centre x and y as a share of the canvas, grade)
VARIANTS = {
    "battle-2":     ("battle",   True,  1.30, (0.42, 0.45), "ember"),
    "battle-3":     ("bridge",   True,  1.18, (0.55, 0.42), "night"),
    "broken-peace": ("dispatch", True,  1.25, (0.50, 0.46), "ember"),
    "victory-2":    ("triumph",  True,  1.22, (0.50, 0.40), "gold"),
    "victory-3":    ("world",    False, 1.20, (0.55, 0.40), "gold"),
    "birth-2":      ("family",   True,  1.30, (0.45, 0.42), "candle"),
    "birth-3":      ("feast",    False, 1.35, (0.30, 0.38), "dawn"),
    "funeral-2":    ("funeral",  True,  1.25, (0.50, 0.45), "night"),
    "funeral-3":    ("intrigue", True,  1.15, (0.50, 0.45), "ash"),
    "wedding-2":    ("feast",    True,  1.22, (0.55, 0.42), "dusk"),
    "wedding-3":    ("feast",    False, 1.45, (0.72, 0.40), "gold"),
    "election-2":   ("senate",   True,  1.28, (0.45, 0.44), "candle"),
    "election-3":   ("senate",   False, 1.50, (0.62, 0.36), "dawn"),
    "consuls":      ("senate",   False, 1.40, (0.50, 0.40), "gold"),
    "honours":      ("audience", True,  1.20, (0.50, 0.40), "gold"),
    "honours-2":    ("title",    False, 1.30, (0.48, 0.42), "dusk"),
    "ambition":     ("audience", False, 1.45, (0.40, 0.55), "candle"),
}
# each grade: a tint laid over the luminance, how much of it, and the colour and contrast left after
GRADES = {
    "ember":  ((236, 84, 36), 0.55, 0.95, 1.10),
    "night":  ((70, 118, 210), 0.55, 0.75, 1.08),
    "gold":   ((250, 196, 92), 0.50, 1.00, 1.08),
    "candle": ((240, 150, 70), 0.50, 0.95, 1.06),
    "dawn":   ((250, 196, 168), 0.45, 0.95, 1.04),
    "dusk":   ((214, 110, 160), 0.50, 0.92, 1.06),
    "ash":    ((150, 150, 156), 0.55, 0.40, 1.12),
}

def make(src, mirrored, zoom, centre, grade):
    im = src.convert("RGB").resize((W, H), Image.LANCZOS)
    if mirrored: im = ImageOps.mirror(im)
    cw, ch = W / zoom, H / zoom
    cx = min(max(centre[0] * W, cw / 2), W - cw / 2); cy = min(max(centre[1] * H, ch / 2), H - ch / 2)
    im = im.crop((round(cx - cw / 2), round(cy - ch / 2), round(cx + cw / 2), round(cy + ch / 2))).resize((W, H), Image.LANCZOS)
    tint, share, colour, contrast = GRADES[grade]
    lum = ImageOps.grayscale(im)
    tinted = ImageOps.colorize(lum, black=(4, 4, 6), white=tint, mid=tuple(c // 2 for c in tint))
    im = Image.blend(im, tinted, share)
    im = ImageEnhance.Color(im).enhance(colour); im = ImageEnhance.Contrast(im).enhance(contrast)
    # darker toward the foot, as every painting of the set is: a title and a face sit over it
    shade = Image.linear_gradient("L").resize((W, H)).point(lambda v: int(v * 0.42))
    return Image.composite(Image.new("RGB", (W, H), (3, 4, 8)), im, shade)

if __name__ == "__main__":
    out = sys.argv[1]
    for name, (source, mirrored, zoom, centre, grade) in VARIANTS.items():
        made = make(Image.open(os.path.join(out, source + ".webp")), mirrored, zoom, centre, grade)
        made.save(os.path.join(out, name + ".webp"), "WEBP", quality=80, method=6)
        print(name, "from", source)
