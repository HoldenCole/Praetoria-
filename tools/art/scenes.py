#!/usr/bin/env python3
"""Praetoria — the paintings an event opens on (docs/ART_DIRECTION.md, "The event window").

A dozen or so wide scenes, one per kind of occasion, painted with an openly licensed diffusion model
and written where the web client reads them:

    ./venv/bin/python tools/art/scenes.py <workdir> src/Web/wwwroot/img/scenes [name ...]

Names after the two folders paint and pack only those scenes (the variants of the year's moments were added so, docs/EVENTS.md,
"Paintings for the moments"). Low in contrast and dark toward the bottom on purpose: a title and a face sit over them. Resumable. AI-generated, which a store
page must say.

The set-up, shared by scenes.py, works.py and rooms.py:

    python3 -m venv venv && ./venv/bin/pip install torch --index-url https://download.pytorch.org/whl/cpu
    ./venv/bin/pip install diffusers transformers accelerate safetensors pillow

The model is Lykon/dreamshaper-8-lcm (Stable Diffusion 1.5 family, CreativeML OpenRAIL-M: output may be used commercially). It runs on a
CPU at about a minute a picture. The faces are not made this way: they are modelled (tools/art/heads/).
"""
import os, sys, time
STYLE = "wide establishing shot, painterly digital oil painting, cinematic, moody low-key lighting, muted colours, Roman imperial science fiction, no people in foreground"
NEG = "photo, 3d render, anime, cartoon, text, watermark, signature, frame, border, blurry, lowres, bright, garish, close-up face, ocean, sea, sailing ship, aeroplane, car"
SCENES = {
    "audience": "a grand marble study with tall windows onto a starry sky and a ringed planet, a heavy desk, banners, lamplight",
    "senate":   "a vast semicircular senate chamber of marble benches and columns, robed figures small in the distance, shafts of light",
    "bridge":   "the dark command deck of a starship interior, officers seated at glowing consoles in silhouette, a huge curved window onto a planet and stars",
    "battle":   "a fleet of spacecraft and huge capital starships exchanging laser fire in deep space above a planet, explosions, burning starship hulls, stars, debris",
    "market":   "a crowded trading exchange hall under a glass dome, merchants and brokers, hanging lamps, cargo and ledgers",
    "family":   "a noble family's great hall at night, long table, hearth fire, ancestral busts along the wall, a starry window",
    "funeral":  "a funeral procession by torchlight in a marble necropolis, mourners in dark cloaks, a bier, falling ash",
    "court":    "a solemn court of law, a high bench with magistrates, a lone accused before it, columns and braziers",
    "unrest":   "an angry crowd with torches filling a marble forum at dusk, soldiers with shields holding a line, banners, smoke, columns",
    "steppe":   "a warlord's great tent hall on a windswept alien steppe, fur and gold, fire pits, warriors, moons in the sky",
    "dispatch": "a cloaked courier handing a sealed scroll to an officer in a torch-lit marble corridor at night, rain beyond the arches",
    "feast":    "a wedding feast in a columned hall hung with garlands and banners, long tables, guests, warm lamplight",
    "intrigue": "a shadowed colonnade at night, two cloaked figures whispering, a single lamp, long shadows, a city below",
    "world":    "a colony city on an alien world seen from a hill at dawn, towers and domes, fields, a huge moon and ships in the sky",
    "shipyard": "a space station drydock in orbit, the skeleton of a huge starship under construction inside scaffolding, sparks, a planet below, stars",
    "triumph":  "a victorious fleet of great starships in orbit over a lit capital world, lights strung through the dark between the hulls, a cheering crowd small on a glass-domed concourse below, red banners, golden light, no arch",   # round 1, A-18: the Roman arch contradicted its subject; not yet repainted
    # the variants of the year's moments: no kind of moment shows the same painting twice running (SceneArt.Variants)
    "battle-2": "two war fleets drawn up facing each other across a red nebula, capital starships with running lights, the moment before battle",
    "battle-3": "warships streaming out of an orbital fortress under a blood-red sun, launch bays open, an armada gathering over a planet",
    "broken-peace": "a torn treaty with a broken wax seal on a marble table, an overturned inkwell, a window onto warships gathering in orbit",
    "victory-2": "a victorious fleet in parade formation above a marble capital city at golden dawn, banners on the towers, crowds on terraces far below",
    "victory-3": "a starport hung with laurels and red banners at dusk, warships landing in triumph, festive lights",
    "birth-2": "a quiet nursery in a noble villa at night, an ornate cradle by a tall window onto a ringed planet, soft lamplight, flowers",
    "birth-3": "a marble atrium at dawn hung with garlands for a newborn, a small fountain, a starry skylight, warm light",
    "funeral-2": "a bier lying in state in a dark marble hall, rows of candles, wreaths, an honour guard far off in shadow",
    "funeral-3": "a family tomb of ancestral busts and urns by torchlight, falling petals, a sealed door of bronze",
    "wedding-2": "a garden wedding under a pergola on a villa terrace at dusk, paper lanterns, garlands, a ringed planet low in the sky",
    "wedding-3": "a wedding procession along a colonnaded street at night, torches, garlands, scattered petals, a crowd small in the distance",
    "election-2": "a marble hall where clerks count tally boards by lamplight, ballot urns in rows, a great chalked board of numbers",
    "election-3": "the rostrum of a forum at night lit by braziers, a listening crowd small in the distance, banners and columns",
    "consuls": "two ivory curule chairs on a raised dais in a marble senate, fasces at either side, red drapes, a shaft of light from above",
    "honours": "a great banner of a noble house unfurled down a marble wall, gilded arms, a hall of columns, morning light",
    "honours-2": "new arms of a noble house carved and gilded over a palace gate, scaffolding still up, banners, dawn over a capital",
    "ambition": "a lamplit study at night, an open ledger and a laurel wreath on a desk, a model starship, a window onto a glittering capital",
    "title":    "a vast marble capital city of domes and colonnades at dusk under a huge ringed planet, a fleet of great starships crossing the sky, red banners, epic key art",
    # rooms that look out on space (the persona loop, round 2, N-15: "colonnades everywhere ... more of the paintings should look out of a
    # window at a world or a ship"): the report window's own when nothing else fits, the Senate's window, and among the moments' paintings
    "hall-ring":    "a giant ringed planet and stars filling a vast window that is the whole far wall of a dark audience room, seen from inside, a heavy desk in silhouette before it, a red banner, lamplight on a polished floor",
    "senate-dome":  "a vast round senate chamber of curved tiered benches under a great glass dome open to the stars and a violet nebula, robed figures tiny in the distance, cool starlight",
    "dock-office":  "seen from inside a dark office on an orbital station, a vast panoramic window filled by a starship dock, huge starships moored at lit gantries in space, stars, a desk with a brass lamp in silhouette",
    "treaty-room":  "a treaty room aboard a space station, a long table with two chairs and sealed documents, a great curved window onto the glowing limb of a blue planet at sunrise",
    "gallery-moon": "a long gallery with a wall of tall windows onto a huge cratered moon and a passing starship, a polished floor reflecting it, lamplight, deep blue night",
}
RETHROWN = {"bridge": 1, "battle": 2, "unrest": 1, "dispatch": 1, "shipyard": 1, "triumph": 1, "hall-ring": 1, "dock-office": 1}   # painted again with a better description
# what a painting must not have besides NEG: the rooms on space are rooms with windows, not another colonnade, and none is a temple
NOT = {k: "columns, colonnade, pillars, arches in a row, temple, church, altar, statue, crowd" for k in ("hall-ring", "senate-dome", "dock-office", "treaty-room", "gallery-moon")}
# cut to the same proportion before packing: a scrawl like a maker's mark the model put in the bottom right corner
CROP = {"dock-office": (0, 0, 726, 333)}
if __name__ == "__main__":
    work, out = sys.argv[1], sys.argv[2]; os.makedirs(work, exist_ok=True); os.makedirs(out, exist_ok=True)
    only = sys.argv[3:] or list(SCENES)
    todo = [k for k in only if not os.path.exists(os.path.join(work, k + ".png"))]
    if todo:
        import torch
        from diffusers import AutoPipelineForText2Image, LCMScheduler
        torch.set_num_threads(int(os.environ.get("THREADS", os.cpu_count() or 4)))
        pipe = AutoPipelineForText2Image.from_pretrained("Lykon/dreamshaper-8-lcm", torch_dtype=torch.float32, safety_checker=None)
        pipe.scheduler = LCMScheduler.from_config(pipe.scheduler.config); pipe.set_progress_bar_config(disable=True)
        for i, k in enumerate(todo):
            t = time.time(); g = torch.Generator().manual_seed(4200 + list(SCENES).index(k) + 1000 * RETHROWN.get(k, 0))
            pipe(prompt=SCENES[k] + ", " + STYLE, negative_prompt=NEG + (", " + NOT[k] if k in NOT else ""), num_inference_steps=6, guidance_scale=1.5, width=768, height=352, generator=g).images[0].save(os.path.join(work, k + ".png"))
            print(k, f"{time.time() - t:.0f}s", flush=True)
    from PIL import Image
    for k in only:
        p = os.path.join(work, k + ".png")
        if not os.path.exists(p): continue
        im = Image.open(p).convert("RGB")
        if k in CROP: im = im.crop(CROP[k]).resize(im.size, Image.LANCZOS)
        im.save(os.path.join(out, k + ".webp"), "WEBP", quality=80, method=6)
    print("packed", len(os.listdir(out)))
