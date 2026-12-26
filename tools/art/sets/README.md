# The modelled scenes, rooms and buildings

Builds the event scenes, the title, the plate of "A character of your own", the Office's four rooms and the 120 pictures of buildings in code and lights them with Blender. No
image model and no photographs of places. It needs the same kit as the faces (`../heads/README.md`), with MakeHuman's hair and the
`game_engine` rig (`kit/data`, `kit/addon/data/rigs/standard`), and `PORTRAIT_KIT` set to where the kit is.

```
export PORTRAIT_KIT=/path/to/kit
$PORTRAIT_KIT/bv/bin/python scenes.py RAW [name ...] [--quick] [--part 0 2]     # --quick: small and rough, about 15 seconds each
$PORTRAIT_KIT/bv/bin/python scenes.py ../../../src/Web/wwwroot/img/rooms --plan # where each room's floor, desk, window and lamps are
python3 finish.py RAW ../../../src/Web/wwwroot/img/scenes [name ...]            # needs numpy, pillow, opencv-python-headless
$PORTRAIT_KIT/bv/bin/python works.py RAW2 [name ...] [--quick] [--part 0 2]     # the buildings, in a folder of their own
python3 finish.py RAW2 ../../../src/Web/wwwroot/img/works [name ...] --works    # 600 by 400, and the list the game reads
```

- `folk.py`: people. MakeHuman's body, posed by aiming its limbs, in a coat, gown, cloak or suit hung over it in code.
- `kit.py`: stone, steel, wood, cloth; shapes; skies and space; lights and the camera.
- `props.py`: furniture, fires, banners, planets, ships, cities, crowds.
- `scenes.py`: one function for each picture. Distances are in metres, up the stage is +y. Call `look` first: fires and glows turn to face the camera.
- `yards.py`: what the buildings share: light, ground, sea and space, and tanks, stacks, cranes, headframes, dishes, guns, domes, trucks, ships in dock.
- `works.py`: one function for each thing that can be built, named by its id in content. A new building needs one here (a test asks for the picture).
- `hulls.py`: the battle window's six warships, side-on and cut out, each with a mask of its painted plates: `python hulls.py RAW`, then `python hulls.py RAW --webp ../../../src/Web/wwwroot/img/hulls`.
- `finish.py`: haze by distance, glow, a light brush, grain.

A building's picture is shown small, so it has one bold subject that fills the frame, and no two of them share one.

Two at once (`--part 0 2` and `--part 1 2`) on four cores take about a minute and a half a pair. A finished picture is skipped, so a stopped run can
be started again. The names are the ones `SceneArt.cs` chooses from: keep them. The subject should sit at about two fifths of the height, since
a window's header shows only a strip there. No columns in rows, nothing religious, no landmark of Earth.

## The ground battle (docs/GROUND.md)
- `fields.py RAW [name ...] [--quick]`, then `finish.py RAW OUT`, then `fields.py RAW --rules`: four battlefields from one camera, open ground with nothing marked on it. The game's pictures are made with `FIELD_SCALE=1.5` and saved as
  `img/ground/field-<world>.webp`. `--rules` writes what was built to `content/ground/grounds.json` (what nobody can walk through, what shelters a man) and `field-<world>-front.png`, in which every point is as bright as what is
  seen there is far up the field, so that the window can draw a man behind a house. A change to a field is a change to the rules: run all three, then `GroundTests`.
- `companies.py RAW [--webp DIR]`: one sheet with everybody on it, a soldier of the line and a storm trooper in eight headings (aiming, two steps, fallen), a carrier and a gun in sixteen, and a mask for the house's colour.

## Ships and fighters that move (docs/MILITARY.md, "The fleet in hand" and "Blade to blade")
- `shipmesh.py`: the hulls of the battle between fleets, as meshes the browser can turn.
- `fighter.py`: the two duellists, a man and a woman in plate, with bones, and three helmets, three shoulders and two skirts to choose from, written to `src/Web/wwwroot/img/duel/{male,female}.bin`. The poses are in `js/duel.js`.
- `arenas.py`: the deck, the yard and the four fields (`field-city`, `field-farm`, `field-forge`, `field-ice`) they fight in, and `guests`, the row of people who watch, cut out with alpha (save that one as webp yourself: `finish.py` drops the alpha), from the one camera `js/duel.js` uses (`REF`). Move that camera and all of them must be made again.
