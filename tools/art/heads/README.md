# The modelled heads

Draws the people of the game as modelled heads, with no image model and no photographs. Needs Python 3.13 and a kit that is not in
the repository (about 1.7 GB unpacked):

```
python3.13 -m venv kit/bv && kit/bv/bin/pip install bpy pillow      # Blender as a Python module
```

- the MPFB add-on (extensions.blender.org, `mpfb`), unzipped to `kit/addon`: only its data is used (the head mesh and the face genes)
- `makehuman_system_assets_cc0.zip` (files.makehumancommunity.org), unzipped to `kit/data`: skins, eyes, brows, lashes

MakeHuman releases the mesh, genes, skins and these assets under CC0 and claims nothing over pictures made from them.

- `head.py`, `roman.py`, `gear.py`: the head, its age, hair, beards and cloth (first written for First Citizen, by the same owner)
- `wardrobe.py`: the clothes, cut from the shared body: coat, uniform, robe, mantle, cloak, the head of a house's, furs, armour, the gown; the
  laurel, the circlet, earrings
- `parts.py OUT_DIR [patterns]`: **what the game ships**. Every part in its own picture (faces at five ages in four moods, hair and its shadow, beards,
  brows, clothes, rank bars), all on one shared skull so that any fits any. Run several at once on one OUT_DIR: they share the work by lock files and
  skip what is made. Two to three hours for all of it on four cores
- `partsheet.py OUT_DIR AGX.png ../../../src/Web/wwwroot/img/people` (numpy, pillow): cuts each part to what it holds, packs it as WebP and writes `people.json`,
  the list the game reads. AGX.png is the tone curve as a 33 by 33 by 33 table, which `partstone.py AGX.png` draws
- `babe.py`: the swaddled child of under three, whole (`parts.py` draws the fourteen)
- `cast.py`, `beauty.py`: the flesh, eyes, natures and light the parts share
- `people.py`, `finish.py`, with `cast.json`: the whole pictures the game showed before the parts (December 2026), one per person and age. Kept as the way back
