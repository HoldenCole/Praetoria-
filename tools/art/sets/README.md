# The modelled scenes and rooms

Builds the event scenes, the title, the plate of "A character of your own" and the Office's four rooms in code and lights them with Blender. No
image model and no photographs of places. It needs the same kit as the faces (`../heads/README.md`), with MakeHuman's hair and the
`game_engine` rig (`kit/data`, `kit/addon/data/rigs/standard`), and `PORTRAIT_KIT` set to where the kit is.

```
export PORTRAIT_KIT=/path/to/kit
$PORTRAIT_KIT/bv/bin/python scenes.py RAW [name ...] [--quick] [--part 0 2]     # --quick: small and rough, about 15 seconds each
$PORTRAIT_KIT/bv/bin/python scenes.py ../../../src/Web/wwwroot/img/rooms --plan # where each room's floor, desk, window and lamps are
python3 finish.py RAW ../../../src/Web/wwwroot/img/scenes [name ...]            # needs numpy, pillow, opencv-python-headless
```

- `folk.py`: people. MakeHuman's body, posed by aiming its limbs, in a coat, gown, cloak or suit hung over it in code.
- `kit.py`: stone, steel, wood, cloth; shapes; skies and space; lights and the camera.
- `props.py`: furniture, fires, banners, planets, ships, cities, crowds.
- `scenes.py`: one function for each picture. Distances are in metres, up the stage is +y. Call `look` first: fires and glows turn to face the camera.
- `finish.py`: haze by distance, glow, a light brush, grain.

Two at once (`--part 0 2` and `--part 1 2`) on four cores take about a minute and a half a pair. A finished picture is skipped, so a stopped run can
be started again. The names are the ones `SceneArt.cs` chooses from: keep them. The subject should sit at about two fifths of the height, since
a window's header shows only a strip there. No columns in rows, nothing religious, no landmark of Earth.
