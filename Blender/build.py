"""blender --background --python Blender/build.py -- <furniture|fittings|tower> [names...] [--preview file.png] [--cols n] [--save file.blend]

all as the first word builds furniture and fittings together. --save keeps the models as a Blender file to look at
and edit by hand; the game takes them from the exported .fbx files."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, kit
argv = sys.argv[sys.argv.index("--") + 1:]
prev = save = None; cols = 4; elev = 22; turn = 28
def opt(k, d):
    if k in argv: i = argv.index(k); v = argv[i + 1]; del argv[i:i + 2]; return v
    return d
prev, cols, elev, turn = opt("--preview", None), int(opt("--cols", 4)), float(opt("--elev", 22)), float(opt("--turn", 28)); save = opt("--save", None); noexp = "--noexport" in argv
if noexp: argv.remove("--noexport")
groups = ["furniture", "fittings"] if argv[0] == "all" else [argv[0]]
mods = [importlib.import_module({"furniture": "props_furniture", "fittings": "props_fittings", "tower": "tower"}[g]) for g in groups]
kit.reset(); made = []
for mod, n in [(m, n) for m in mods for n in (argv[1:] or m.ALL) if n in m.ALL]:
    a = mod.ALL[n](); a.finish(**getattr(mod, "FINISH", {}).get(n, {}))
    if not noexp: a.export(getattr(mod, "FOLDER", ""))
    made.append(a)
if prev: kit.preview(made, prev, cols, elev=elev, turn=turn)
if save:
    import bpy
    for a in made:
        for o in a.objs: o.name = a.name if len(a.objs) == 1 else a.name + " " + o.name.split(".")[0]
    if groups != ["tower"]:   # side by side, in rows; the parts of the tower stay where they belong
        x = y = deep = 0
        for a in made:
            obs = a.objs; pts = [o.location + kit.Vector(c) for o in obs for c in o.bound_box]
            lo = [min(p[i] for p in pts) for i in range(2)]; hi = [max(p[i] for p in pts) for i in range(2)]
            if x + hi[0] - lo[0] > 14: x = 0; y += deep + .5; deep = 0
            for o in obs:
                o.location.x += x - lo[0]; o.location.y += y - lo[1]
            x += hi[0] - lo[0] + .4; deep = max(deep, hi[1] - lo[1])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(save), compress=True, relative_remap=True)
if not noexp:   # the same table drives the Unity materials (TowerModels.cs)
    import json
    with open(os.path.join(kit.ROOT, "materials.json"), "w") as f: json.dump({"items": [{"name": k, "texture": v[0] or "", "r": v[2][0], "g": v[2][1], "b": v[2][2]} for k, v in kit.MATS.items()]}, f, indent=1)
