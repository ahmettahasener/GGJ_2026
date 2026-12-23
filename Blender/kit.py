"""Small hard-surface modelling kit for the Yanki tower (Blender 5.x, bpy + bmesh).

Axes: x east/right, y north/front (Unity +z), z up. An Asset holds named parts (one mesh object
each); every primitive writes metre-true box/cylinder UVs scaled to its material, a random texture
offset and a small tone change, so repeated boards never line up. finish() welds normals, bakes
ambient occlusion into the vertex colours and export() writes one FBX per asset."""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "Assets", "_Yanki", "Models"))
TEX = os.path.join(ROOT, "Textures")

# name: (texture, metres one tile covers, tint rgb, roughness scale, metallic scale)
MATS = {
    "WoodVarnish": ("WoodVarnish", 1.0, (1, 1, 1)), "WoodDark": ("WoodVarnish", 1.0, (.5, .42, .38)), "WoodHoney": ("WoodVarnish", 1.0, (1.35, 1.2, 1.0)),
    "WoodPine": ("WoodPine", 1.0, (.92, .9, .86)), "WoodCeiling": ("WoodPine", 1.0, (.62, .56, .5)), "WoodStair": ("WoodPine", 1.0, (.6, .5, .42)),
    "WoodOutdoor": ("WoodOutdoor", 1.0, (.9, .88, .85)), "WoodShingle": ("WoodOutdoor", 1.0, (.55, .5, .47)), "WoodFloor": ("WoodFloor", 2.0, (.92, .9, .88)),
    "PaintGreen": ("PaintGreen", 1.0, (.8, .84, .8)), "PaintCream": ("PaintCream", 1.0, (.86, .85, .82)), "PaintSiding": ("PaintSiding", 1.0, (.78, .74, .72)),
    "PaintBlue": ("PaintCream", 1.0, (.42, .5, .54)), "PaintBrown": ("PaintCream", 1.0, (.36, .26, .2)),
    "PlasterWarm": ("Plaster", 2.0, (.86, .74, .56)), "PlasterCool": ("Plaster", 2.0, (.6, .67, .7)), "PlasterPale": ("Plaster", 2.0, (.78, .78, .69)),
    "Concrete": ("Concrete", 2.0, (.9, .9, .88)), "ConcreteFloor": ("Concrete", 2.0, (.62, .61, .58)), "ConcretePaint": ("ConcretePaint", 2.0, (1, 1, 1)), "Foundation": ("Concrete", 2.0, (.75, .74, .72)),
    "Brick": ("Brick", 1.0, (.85, .8, .78)), "FireBrick": ("FireBrick", 1.0, (1, 1, 1)), "RoofFelt": ("RoofFelt", 2.0, (1, 1, 1)),
    "TileWall": ("TileWall", .9, (.95, .97, .93)), "TileFloor": ("TileFloor", 1.2, (.85, .85, .8)),
    "CastIron": ("CastIron", .5, (1, 1, 1)), "IronBlack": ("CastIron", .5, (.6, .6, .62)), "Steel": ("Steel", .5, (.85, .85, .86)), "Brass": ("Steel", .5, (.82, .6, .3)),
    "Copper": ("Steel", .5, (.72, .4, .26)), "Galvanized": ("Galvanized", .5, (.85, .87, .88)), "Rubber": ("CastIron", .5, (.45, .45, .45)),
    "MetalGrey": ("MetalPaint", 1.0, (.42, .45, .43)), "MetalGreen": ("MetalPaint", 1.0, (.24, .32, .26)), "MetalWhite": ("MetalPaint", 1.0, (.92, .92, .88)),
    "MetalBlack": ("MetalPaint", 1.0, (.1, .1, .105)), "MetalRed": ("MetalPaint", 1.0, (.58, .1, .075)), "MetalYellow": ("MetalPaint", 1.0, (.75, .52, .1)),
    "Enamel": ("Enamel", .5, (.95, .95, .92)), "EnamelBlue": ("Enamel", .5, (.2, .3, .42)), "Bakelite": ("Enamel", .5, (.07, .05, .045)), "Avocado": ("Enamel", .8, (.4, .43, .22)),
    "Tweed": ("FabricTweed", .4, (.9, .85, .8)), "TweedGreen": ("FabricTweed", .4, (.45, .58, .5)), "Plaid": ("FabricPlaid", .5, (.9, .9, .9)), "Linen": ("FabricLinen", .4, (1, 1, .97)),
    "Canvas": ("FabricLinen", .4, (.36, .38, .27)), "CoatBrown": ("FabricLinen", .4, (.34, .25, .17)), "Curtain": ("FabricTweed", .5, (.75, .42, .3)), "Mattress": ("FabricLinen", .4, (.78, .76, .7)),
    "Leather": ("Leather", .5, (1, 1, 1)), "LeatherBlack": ("Leather", .5, (.35, .35, .36)), "Bark": ("Bark", .5, (1, 1, 1)), "LogEnd": ("LogEnd", 0, (.95, .92, .88)),
    "Wallpaper": ("Wallpaper", 1.0, (.85, .82, .76)), "Blanket": ("Blanket", 0, (.95, .95, .95)), "Rug": ("Rug", 0, (.9, .88, .86)), "RugRunner": ("Rug", 0, (.75, .7, .72)),
    "Pictures": ("Pictures", 0, (1, 1, 1)), "Equipment": ("Equipment", 0, (1, 1, 1)), "Paper": ("Plaster", .8, (1, .95, .8)), "Bone": ("Plaster", .6, (.95, .84, .62)), "Fur": ("Bark", .3, (.62, .5, .42)),
    "Glass": (None, 1.0, (.7, .8, .8)), "Mica": (None, 1.0, (.4, .2, .08)), "Bulb": (None, 1.0, (1, .85, .6)), "Coals": (None, 1.0, (.9, .25, .05)), "ScreenDark": (None, 1.0, (.05, .07, .07)),
}
EQUIP = {"xcvr": (0, 0, 1024, 420), "rx": (0, 420, 640, 700), "clock": (768, 420, 1024, 676), "tv": (0, 700, 256, 892), "meter": (640, 420, 768, 548), "label_beans": (256, 700, 512, 828),
         "label_soup": (512, 700, 768, 828), "dial_small": (640, 548, 768, 676), "books": (0, 892, 1024, 1024), "gen": (768, 676, 1024, 892), "label_rye": (256, 828, 384, 892), "matches": (384, 828, 512, 892), "exting": (512, 828, 640, 892)}
PICT = {"lake": (0, 0, 640, 400), "cabin": (0, 400, 480, 720), "portrait": (640, 0, 1024, 512), "moose": (480, 512, 1024, 852), "calendar": (0, 720, 300, 1024), "poster": (300, 852, 640, 1024)}


def atlas(name):
    r = EQUIP.get(name) or PICT[name]
    return (r[0] / 1024, 1 - r[3] / 1024, r[2] / 1024, 1 - r[1] / 1024)


def V(*a): return Vector(a[0] if len(a) == 1 else a)


def material(name):
    m = bpy.data.materials.get(name)
    if m: return m
    tex, _, tint = MATS[name][:3]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    if tex is None:
        b.inputs["Base Color"].default_value = (*tint, 1)
        if name in ("Bulb", "Coals"): b.inputs["Emission Color"].default_value = (*tint, 1); b.inputs["Emission Strength"].default_value = 4
        elif name in ("Glass", "Mica"): b.inputs["Alpha"].default_value = .25; b.inputs["Roughness"].default_value = .05
        return m

    def img(kind, data):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(f"{TEX}/{tex}_{kind}.jpg", check_existing=True)
        if data: n.image.colorspace_settings.name = "Non-Color"
        return n
    base, nor, arm = img("BaseColor", False), img("Normal", True), img("ARM", True)
    vc = nt.nodes.new("ShaderNodeVertexColor"); vc.layer_name = "Col"

    def mul(a, b_, col=None):
        x = nt.nodes.new("ShaderNodeMix"); x.data_type = "RGBA"; x.blend_type = "MULTIPLY"; x.inputs["Factor"].default_value = 1
        x.clamp_result = False
        nt.links.new(a, x.inputs[6])
        if col: x.inputs[7].default_value = (*col, 1)
        else: nt.links.new(b_, x.inputs[7])
        return x.outputs[2]
    nt.links.new(mul(mul(base.outputs[0], None, tint), vc.outputs[0]), b.inputs["Base Color"])
    sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(arm.outputs[0], sep.inputs[0])
    nt.links.new(sep.outputs[1], b.inputs["Roughness"]); nt.links.new(sep.outputs[2], b.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nor.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    return m


class Part:
    def __init__(self, name, origin=(0, 0, 0)):
        self.name, self.origin, self.bm, self.mats = name, V(origin), bmesh.new(), []
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.tone = self.bm.verts.layers.float.new("tone")

    def mi(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)


class Asset:
    def __init__(self, name, seed=None):
        self.name, self.parts = name, []
        self.rng = random.Random(seed if seed is not None else name)
        self.part("Main")
        self.xf = Matrix.Identity(4)

    # -- structure
    def part(self, name, origin=(0, 0, 0)):
        """Starts (or returns to) a part; later primitives go into it. Coordinates stay asset-space."""
        for p in self.parts:
            if p.name == name: self.p = p; return p
        self.p = Part(name, origin); self.parts.append(self.p); return self.p

    def at(self, loc=(0, 0, 0), rz=0, rx=0, ry=0):
        """Everything after this is placed by the given move and turn (degrees); at() resets."""
        self.xf = Matrix.Translation(V(loc)) @ Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y") @ Matrix.Rotation(math.radians(rx), 4, "X")
        return self

    def _commit(self, bm, mat, mats=None, tone=None, local=None):
        """Moves a finished little bmesh (with uvs in layer 0) into the current part."""
        p = self.p; t = tone if tone is not None else 1 + self.rng.uniform(-.09, .07)
        m = self.xf @ local if local is not None else self.xf
        src = bm.loops.layers.uv.active; vm = {}
        for v in bm.verts:
            nv = p.bm.verts.new(m @ v.co); nv[p.tone] = t; vm[v] = nv
        for f in bm.faces:
            try: nf = p.bm.faces.new([vm[v] for v in f.verts])
            except ValueError: continue
            nf.material_index = p.mi(mats[f.material_index] if mats else mat); nf.smooth = True
            for a, b in zip(nf.loops, f.loops): a[p.uv].uv = b[src].uv
        bm.free()

    def _boxuv(self, bm, mat, grain, off=None):
        uv = bm.loops.layers.uv.verify(); s = MATS[mat][1] or 1.0
        o = off if off is not None else (self.rng.random(), self.rng.random())
        for f in bm.faces:
            n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
            axes = [i for i in range(3) if i != ax]
            if grain in axes: axes = [grain] + [i for i in axes if i != grain]
            for l in f.loops: l[uv].uv = (l.vert.co[axes[0]] / s + o[0], l.vert.co[axes[1]] / s + o[1])

    # -- primitives
    def box(self, a, b, mat, bevel=.004, grain=None, seg=1, off=None, tone=None, taper=None):
        """Bevelled box between two corners. grain: axis the wood runs along (default: longest)."""
        a, b = V(a), V(b); lo = V([min(a[i], b[i]) for i in range(3)]); hi = V([max(a[i], b[i]) for i in range(3)]); d = hi - lo
        if grain is None: grain = max(range(3), key=lambda i: d[i])
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            v.co = V([lo[i] + (v.co[i] + .5) * d[i] for i in range(3)])
            if taper:  # (axis, scale at the low end) about the box centre line
                ax, k = taper; t = (v.co[ax] - lo[ax]) / d[ax]; f = k + (1 - k) * t
                for i in range(3):
                    if i != ax: c = (lo[i] + hi[i]) / 2; v.co[i] = c + (v.co[i] - c) * f
        w = min(bevel, min(d) * .45)
        if w > .0004: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=w, segments=seg, profile=.6, affect="EDGES")
        bm.normal_update(); self._boxuv(bm, mat, grain, off); self._commit(bm, mat, tone=tone)

    def slab(self, a, b, mat, **k): self.box(a, b, mat, bevel=0, **k)

    def beam(self, p0, p1, w, h, mat, bevel=.004, up=(0, 0, 1), tone=None):
        """Box running from p0 to p1 (w sideways, h along up)."""
        p0, p1 = V(p0), V(p1); d = p1 - p0; L = d.length; z = d / L; u = V(up)
        if abs(z.dot(u)) > .99: u = V(0, 1, 0)
        x = u.cross(z).normalized(); y = z.cross(x)
        m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = p0
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts: v.co = V(v.co.x * w, v.co.y * h, (v.co.z + .5) * L)
        b = min(bevel, min(w, h) * .4)
        if b > .0004: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=1, affect="EDGES")
        bm.normal_update(); self._boxuv(bm, mat, 2); self._commit(bm, mat, tone=tone, local=m)

    def lathe(self, prof, mat, at=(0, 0, 0), seg=20, axis="z", smooth_uv=True, mats=None, tone=None, a0=0, a1=360, scale=(1, 1)):
        """Turns a (radius, height) profile round the axis through at. mats: optional per-segment."""
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); s = MATS[mat][1] or .2; full = abs(a1 - a0) >= 359.9
        n = seg if full else seg + 1; rings = []
        for r, h in prof:
            if r < 1e-5: rings.append([bm.verts.new((0, 0, h))] * n); continue
            rings.append([bm.verts.new((r * scale[0] * math.cos(math.radians(a0 + (a1 - a0) * i / seg)), r * scale[1] * math.sin(math.radians(a0 + (a1 - a0) * i / seg)), h)) for i in range(n)])
        ml = [mat]; o = (self.rng.random(), self.rng.random()); run = 0
        R = max(r for r, _ in prof); around = max(1, round(2 * math.pi * R / s)) if s else 1
        for k in range(len(prof) - 1):
            A, B = rings[k], rings[k + 1]; dl = math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1])
            mk = mats[k] if mats and mats[k] else mat
            if mk not in ml: ml.append(mk)
            flat = abs(prof[k + 1][1] - prof[k][1]) < 1e-6
            for i in range(seg):
                j = (i + 1) % n if full else i + 1
                vs = [A[i], A[j], B[j], B[i]]; vs = [v for q, v in enumerate(vs) if v not in vs[:q]]
                if len(vs) < 3: continue
                try: f = bm.faces.new(vs)
                except ValueError: continue
                f.material_index = ml.index(mk); sk = MATS[mk][1]
                for l in f.loops:
                    c = l.vert.co
                    if sk == 0: l[uv].uv = (.5 + c.x / R * .48, .5 + c.y / R * .48)
                    elif flat: l[uv].uv = (c.x / sk + o[0], c.y / sk + o[1])
                    else:
                        ii = i if l.vert in (A[i], B[i]) else i + 1
                        l[uv].uv = ((run + (dl if l.vert in B and l.vert not in A else 0)) / sk + o[0], ii / seg * around + o[1])
            run += dl
        bm.normal_update()
        m = Matrix.Translation(V(at))
        if axis == "x": m = m @ Matrix.Rotation(math.pi / 2, 4, "Y")
        elif axis == "y": m = m @ Matrix.Rotation(-math.pi / 2, 4, "X")
        elif axis != "z": m = m @ V(0, 0, 1).rotation_difference(V(axis)).to_matrix().to_4x4()
        self._commit(bm, mat, mats=ml, tone=tone, local=m)

    def cyl(self, p0, p1, r, mat, r1=None, seg=16, bevel=.003, cap=None, tone=None):
        """Capped cylinder (cone when r1 given) between two points; cap: material of the ends."""
        p0, p1 = V(p0), V(p1); L = (p1 - p0).length; r1 = r if r1 is None else r1; b = min(bevel, r * .45, L * .45)
        prof = [(0, 0), (max(r - b, 0), 0), (r, b), (r1, L - b), (max(r1 - b, 0), L), (0, L)]; ms = [cap, None, None, None, cap] if cap else None
        if b < .0005: prof = [(0, 0), (r, 0), (r1, L), (0, L)]; ms = [cap, None, cap] if cap else None
        self.lathe(prof, mat, p0, seg, axis=tuple((p1 - p0).normalized()), mats=ms, tone=tone)

    def tube(self, pts, r, mat, seg=8, closed=False, tone=None, caps=True, flat=1.0):
        """Round bar through the points, mitred at the bends. flat squashes the section."""
        pts = [V(p) for p in pts]; n = len(pts); bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); s = MATS[mat][1] or 1
        dirs = []
        for i in range(n):
            a = pts[i] - pts[i - 1] if (i > 0 or closed) else pts[1] - pts[0]; b = pts[(i + 1) % n] - pts[i] if (i < n - 1 or closed) else pts[-1] - pts[-2]
            dirs.append((a.normalized() + b.normalized()).normalized())
        u = V(0, 0, 1) if abs(dirs[0].z) < .9 else V(1, 0, 0); rings = []; L = [0]
        for i in range(n):
            t = dirs[i]; u = (u - t * u.dot(t)).normalized(); w = t.cross(u)
            prev = pts[i] - pts[i - 1] if i > 0 else (pts[1] - pts[0]); c = max(.5, abs(prev.normalized().dot(t)))
            rad = r[i] if isinstance(r, (list, tuple)) else r
            side = prev.normalized() - t * prev.normalized().dot(t); ring = []
            for k in range(seg):
                a = 2 * math.pi * k / seg; d = u * math.cos(a) * rad * flat + w * math.sin(a) * rad
                if side.length > 1e-4: sn = side.normalized(); d += sn * d.dot(sn) * (1 / c - 1)
                ring.append(bm.verts.new(pts[i] + d))
            rings.append(ring); L.append(L[-1] + (pts[(i + 1) % n] - pts[i]).length)
        o = (self.rng.random(), self.rng.random()); R = r[0] if isinstance(r, (list, tuple)) else r; ar = max(1, round(2 * math.pi * R / s))
        for i in range(n if closed else n - 1):
            A, B = rings[i], rings[(i + 1) % n]
            for k in range(seg):
                j = (k + 1) % seg; f = bm.faces.new((A[k], A[j], B[j], B[k]))
                for l, (a, b) in zip(f.loops, ((L[i], k), (L[i], k + 1), (L[i + 1], k + 1), (L[i + 1], k))): l[uv].uv = (a / s + o[0], b / seg * ar + o[1])
        if caps and not closed:
            for ring, rev in ((rings[0], True), (rings[-1], False)):
                f = bm.faces.new(ring[::-1] if rev else ring)
                for l in f.loops: l[uv].uv = (l.vert.co.x / s, l.vert.co.y / s)
        bm.normal_update(); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); self._commit(bm, mat, tone=tone)

    def prism(self, poly, axis, a, b, mat, bevel=.003, grain=None, tone=None):
        """Extrudes a 2D outline along axis (0,1,2) from a to b. Outline axes: the other two in order."""
        bm = bmesh.new(); ax = [i for i in range(3) if i != axis]

        def pt(q, h): c = [0, 0, 0]; c[ax[0]], c[ax[1]], c[axis] = q[0], q[1], h; return c
        A = [bm.verts.new(pt(q, a)) for q in poly]; B = [bm.verts.new(pt(q, b)) for q in poly]; n = len(poly)
        bm.faces.new(A[::-1]); bm.faces.new(B)
        for i in range(n): bm.faces.new((A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        if bevel > .0004: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.calc_face_angle(0) > .5], offset=bevel, segments=1, affect="EDGES")
        bm.normal_update(); self._boxuv(bm, mat, axis if grain is None else grain); self._commit(bm, mat, tone=tone)

    def soft(self, a, b, mat, r=.05, puff=.02, wrinkle=.006, cuts=8, uv01=False, grain=0, sag=0):
        """Upholstery: a rounded, slightly swollen box with creases. uv01 maps the top 0..1."""
        a, b = V(a), V(b); c = (a + b) / 2; h = (b - a) / 2; h = V([abs(x) for x in h]); r = min(r, min(h) * .98)
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2); bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
        sd = self.rng.uniform(0, 50); from mathutils import noise as mn
        for v in bm.verts:
            # push the grid towards the edges so the rounding gets enough rows
            q = V([math.copysign(1 - (1 - abs(x)) ** 1.6, x) for x in v.co]); p = V([q[i] * h[i] for i in range(3)])
            core = V([max(-(h[i] - r), min(h[i] - r, p[i])) for i in range(3)]); d = p - core
            nrm = d.normalized() if d.length > 1e-6 else V(0, 0, 0)
            if d.length > 1e-6: p = core + nrm * r
            k = [1 - q[i] ** 2 for i in range(3)]; big = min(range(3), key=lambda i: h[i])
            p[big] += math.copysign(puff * k[(big + 1) % 3] * k[(big + 2) % 3], p[big]) if abs(p[big]) > 1e-6 else 0
            w = mn.noise(V(p.x * 7 + sd, p.y * 7, p.z * 7)) * wrinkle + mn.noise(V(p.x * 18, p.y * 18 + sd, p.z * 18)) * wrinkle * .4
            p += nrm * w
            if sag and p.z > 0: p.z -= sag * k[0] * k[1]
            v.co = p + c
        bm.normal_update(); self._boxuv(bm, mat, grain)
        if uv01:
            uv = bm.loops.layers.uv.active
            for f in bm.faces:
                for l in f.loops: q = l.vert.co - c; l[uv].uv = (.5 + q.x / h.x * .49, .5 + q.y / h.y * .49)
        self._commit(bm, mat)

    def quad(self, pts, mat, rect=(0, 0, 1, 1), tone=1.0):
        """One flat face, uv rect mapped bottom-left, bottom-right, top-right, top-left."""
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); f = bm.faces.new([bm.verts.new(V(p)) for p in pts])
        for l, q in zip(f.loops, ((rect[0], rect[1]), (rect[2], rect[1]), (rect[2], rect[3]), (rect[0], rect[3]))): l[uv].uv = q
        self._commit(bm, mat, tone=tone)

    def face_y(self, x0, x1, z0, z1, y, mat, rect):
        """Atlas picture facing +y (reads left to right from the front)."""
        self.quad([(x1, y, z0), (x0, y, z0), (x0, y, z1), (x1, y, z1)], mat, rect)

    def label(self, at, r, h, mat, rect, a0=-70, a1=70, seg=8, face=90):
        """Atlas label wrapped round an upright cylinder, centred on the face angle."""
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); x, y, z = at
        for i in range(seg):
            k = [(face - (a0 + (a1 - a0) * j / seg)) for j in (i, i + 1)]; us = [rect[0] + (rect[2] - rect[0]) * (1 - j / seg) for j in (i, i + 1)]
            us = [rect[0] + rect[2] - q for q in us]; us = [rect[0] + (rect[2] - rect[0]) * (1 - j / seg) for j in (i, i + 1)]
            P = [(x + r * math.cos(math.radians(q)), y + r * math.sin(math.radians(q))) for q in k]
            vs = [bm.verts.new((*P[1], z)), bm.verts.new((*P[0], z)), bm.verts.new((*P[0], z + h)), bm.verts.new((*P[1], z + h))]
            f = bm.faces.new(vs)
            for l, q in zip(f.loops, ((us[1], rect[1]), (us[0], rect[1]), (us[0], rect[3]), (us[1], rect[3]))): l[uv].uv = q
            f.normal_update()
            if f.normal.dot(V(P[0][0] - x, P[0][1] - y, 0)) < 0: f.normal_flip()
        self._commit(bm, mat, tone=1)

    # -- finish
    def finish(self, ao=.35, strength=.75, rays=24, split=None):
        """Builds the objects: weighted normals, optional subdivision of big faces, vertex AO."""
        objs = []
        if split:
            for p in self.parts:
                for _ in range(5):
                    long = [e for e in p.bm.edges if e.calc_length() > split]
                    if not long: break
                    bmesh.ops.subdivide_edges(p.bm, edges=long, cuts=1, use_grid_fill=False)
        solid = bmesh.new()
        for p in self.parts:
            glassy = {i for i, m in enumerate(p.mats) if m in ("Glass", "Mica")}; vm = {}
            for f in p.bm.faces:
                if f.material_index in glassy: continue
                for v in f.verts:
                    if v not in vm: vm[v] = solid.verts.new(v.co)
                try: solid.faces.new([vm[v] for v in f.verts])
                except ValueError: pass
        tree = BVHTree.FromBMesh(solid); rnd = random.Random(1); hemi = []
        for i in range(rays):
            z = 1 - (i + .5) / rays; a = i * 2.399963; s = math.sqrt(1 - z * z); hemi.append(V(s * math.cos(a), s * math.sin(a), z))
        for p in self.parts:
            bm = p.bm
            if not bm.faces: continue
            bm.normal_update(); shade = {}
            flat = {i for i, m in enumerate(p.mats) if m in ("Pictures", "Equipment", "Bulb", "Coals", "Paper")}
            for v in bm.verts:
                n = v.normal
                if v.link_faces and all(f.material_index in flat for f in v.link_faces): shade[v] = .95; continue   # a few corner vertices would darken the whole picture
                if n.length < .5: shade[v] = 1; continue
                q = V(0, 0, 1).rotation_difference(n); o = v.co + n * .004; hit = 0
                if ao > 0:
                    for d in hemi:
                        loc, _, _, dist = tree.ray_cast(o, q @ d, ao)
                        if loc is not None: hit += (1 - dist / ao) * d.z * 2
                shade[v] = (1 - strength * min(1, hit / rays)) * v[p.tone]
            for v in bm.verts: v.co -= p.origin
            col = bm.loops.layers.color.new("Col")
            for f in bm.faces:
                for l in f.loops: c = max(0, min(1, shade[l.vert])); l[col] = (c, c, c, 1)
            me = bpy.data.meshes.new(self.name + "_" + p.name); bm.to_mesh(me); bm.free()
            for m in p.mats: me.materials.append(material(m))
            me.set_sharp_from_angle(angle=math.radians(38))
            ob = bpy.data.objects.new(p.name, me); ob.location = p.origin; bpy.context.scene.collection.objects.link(ob)
            w = ob.modifiers.new("wn", "WEIGHTED_NORMAL"); w.keep_sharp = True; w.weight = 60
            objs.append(ob)
        solid.free(); self.objs = objs
        return self

    def tris(self): return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in self.objs)

    def export(self, sub=""):
        folder = os.path.join(ROOT, sub); os.makedirs(folder, exist_ok=True)
        bpy.ops.object.select_all(action="DESELECT")
        for o in self.objs: o.select_set(True)
        bpy.context.view_layer.objects.active = self.objs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, self.name + ".fbx"), use_selection=True, axis_forward="Z", axis_up="Y", bake_space_transform=True,
                                 apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="OFF", colors_type="LINEAR",
                                 add_leaf_bones=False, bake_anim=False, use_tspace=False, path_mode="STRIP")
        print(f"MODEL {self.name}: {self.tris()} tris, {len(self.objs)} parts")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def preview(assets, path, cols=4, cell=None, w=1600, h=900, elev=22, turn=28):
    """Lays the finished assets out on a floor and renders one picture (Eevee)."""
    sc = bpy.context.scene; x = y = 0; k = 0; rowd = 0; allo = []; row_w = 0; mx = 0; per = math.ceil(len(assets) / math.ceil(len(assets) / cols))
    for a in assets:
        cs = [o.matrix_world.to_translation() * 0 + o.location + V(c) for o in a.objs for c in o.bound_box]
        lo = V([min(c[i] for c in cs) for i in range(3)]); hi = V([max(c[i] for c in cs) for i in range(3)]); d = hi - lo; pad = .25 * max(.2, min(1, max(d)))
        for o in a.objs: o.location += V(x - lo.x + pad, y - hi.y, -lo.z)
        x += d.x + 2 * pad; rowd = max(rowd, d.y + pad * 2.5); mx = max(mx, x); k += 1; allo += a.objs
        if k % per == 0: x = 0; y -= rowd + .25; rowd = 0
    y -= rowd
    me = bpy.data.meshes.new("floor"); me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); fl = bpy.data.objects.new("floor", me); sc.collection.objects.link(fl)
    m = bpy.data.materials.new("fl"); m.use_nodes = True; m.node_tree.nodes[0].inputs[0].default_value = (.18, .18, .19, 1); me.materials.append(m)
    c = V(mx / 2, y / 2, .3); cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50
    # the front of a prop is +y, so the camera looks from the north
    d = V(math.sin(math.radians(turn)), math.cos(math.radians(turn)), math.tan(math.radians(elev))).normalized(); cam.rotation_euler = (d).to_track_quat("Z", "Y").to_euler(); bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3(); ext = 0
    for o in allo:
        for q in o.bound_box:
            p = o.location + V(q) - c; ext = max(ext, abs(p.dot(R.col[0])) / .36 + p.dot(d), abs(p.dot(R.col[1])) / (.36 * h / w) + p.dot(d))
    cam.location = c + d * ext * 1.03
    for loc, e, s, col in (((mx * .1, 3, 4), 260, 2.2, (1, .93, .84)), ((mx + 2, 2, 2.6), 110, 2, (.75, .85, 1)), ((mx / 2, y - 3, 3), 90, 3, (1, 1, 1))):
        L = bpy.data.lights.new("l", "AREA"); L.energy = e * max(1, (mx / 4) ** 1.3); L.size = s; L.color = col; lo = bpy.data.objects.new("l", L); sc.collection.objects.link(lo); lo.location = loc; lo.rotation_euler = (V(loc) - c).to_track_quat("Z", "Y").to_euler()
    wd = bpy.data.worlds.new("w"); sc.world = wd; wd.use_nodes = True
    bg = next(n for n in wd.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (.25, .27, .3, 1); bg.inputs[1].default_value = .6
    ids = [e.identifier for e in sc.render.bl_rna.properties["engine"].enum_items]; sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in ids else "BLENDER_EEVEE_NEXT"
    sc.eevee.taa_render_samples = 24; sc.render.resolution_x, sc.render.resolution_y = w, h; sc.view_settings.view_transform = "AgX"; sc.view_settings.exposure = .4
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
