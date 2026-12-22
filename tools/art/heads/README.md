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
- `people.py OUT PART PARTS [name_age ...]`: one person from each name in `src/Web/wwwroot/img/portraits/manifest.json`, at each of
  that face's ages, drawn twice: alive (`.flesh.png`) and carved (`.stone.png`). Run four at once; it skips what is made. About two
  hours for all 385 on four cores.
- `finish.py OUT ../../../src/Web/wwwroot/img/faces` (needs numpy, pillow, opencv-python-headless): the three finishes the game shows,
  engraved, carved and modelled, in under two minutes.
