"""The tower itself: rooms, stairs, facade, roof, lookout, doors. World coordinates (x east, y north,
z up) match YankiLevelBuilder.Tower.cs, whose hidden boxes stay as collision and shadow casters."""
import math
from kit import *

GF, CE, RT, BF, BC = 2.2, 5.0, 5.3, -.6, 2.0
FOLDER = "Tower"


class Fr:
    """A drawing plane: point(a, b, d) = o + a*A + b*B + d*N, N pointing at the viewer."""
    def __init__(s, o, A, B, N): s.o, s.A, s.B, s.N = V(o), V(A), V(B), V(N)
    def __call__(s, a, b, d=0): return s.o + s.A * a + s.B * b + s.N * d


def face(bm, uv, fr, pts, uvs, mi=0):
    vs = [bm.verts.new(fr(*p)) for p in pts]; f = bm.faces.new(vs); f.material_index = mi
    for l, q in zip(f.loops, uvs): l[uv].uv = q
    f.normal_update()
    return f


def orient(bm, n):
    for f in bm.faces:
        if f.normal.dot(n) < -1e-4: f.normal_flip()


BEAD = lambda w, d=.016: [(0, d - .009), (.006, d), (w - .006, d), (w, d - .009)]
VEE = lambda w, d=.02: [(0, d - .007), (.007, d), (w - .007, d), (w, d - .007)]
LAP = lambda w, d=.012: [(0, 0), (0, d + .02), (w, d)]
FORM = lambda w, d=.004: [(0, 0), (.012, d), (w - .012, d), (w, 0)]


def boards(a, fr, a0, a1, b0, b1, w, prof, mat, run=3.2, phase=None, tone=.1):
    """Boards laid along A, stacked along B; prof(w) gives the (b, d) cross-section of one board."""
    if a1 - a0 < .01 or b1 - b0 < .01: return
    s = MATS[mat][1]; ph = b0 if phase is None else phase; i = math.floor((b0 - ph) / w + 1e-6)
    while ph + i * w < b1 - 1e-4:
        base = ph + i * w; i += 1; P = [(base + q, d) for q, d in prof(w)]; C = []
        for (p, dp), (q, dq) in zip(P, P[1:]):   # clip to the strip
            if q < b0 or p > b1: continue
            if q - p < 1e-9: C.append(((p, dp), (q, dq))); continue
            lo, hi = max(p, b0), min(q, b1)
            if hi - lo < 1e-5: continue
            f = lambda t: dp + (dq - dp) * (t - p) / (q - p); C.append(((lo, f(lo)), (hi, f(hi))))
        x = a0
        while x < a1 - 1e-4:
            L = min(a1, x + run * a.rng.uniform(.6, 1.15)); L = a1 if a1 - L < .35 else L
            bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); o = (a.rng.random(), a.rng.random()); run_ = 0
            for (p, dp), (q, dq) in C:
                k = math.hypot(q - p, dq - dp); face(bm, uv, fr, ((x, p, dp), (L, p, dp), (L, q, dq), (x, q, dq)), [(u / s + o[0], v / s + o[1]) for u, v in ((x, run_), (L, run_), (L, run_ + k), (x, run_ + k))]); run_ += k
            orient(bm, fr.N); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5); bm.normal_update(); a._commit(bm, mat, tone=1 + a.rng.uniform(-tone, tone * .8)); x = L


def cuts(lo, hi, extra=(), step=.7):
    pts = sorted({round(p, 5) for p in (lo, hi, *extra) if lo - 1e-6 <= p <= hi + 1e-6}); out = [pts[0]]
    for p in pts[1:]:
        n = max(1, math.ceil((p - out[-1]) / step)); q = out[-1]; out += [q + (p - q) * i / n for i in range(1, n + 1)]
    return out


def sheet(a, fr, a0, a1, b0, b1, mat, holes=(), step=.7, d=0, swap=False):
    """One welded surface with rectangular holes (a0, a1, b0, b1): plaster, tiles, floors."""
    if a1 - a0 < .005 or b1 - b0 < .005: return
    s = MATS[mat][1]; A = cuts(a0, a1, [q for h in holes for q in h[:2]], step); B = cuts(b0, b1, [q for h in holes for q in h[2:]], step)
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); g = [[bm.verts.new(fr(p, q, d)) for q in B] for p in A]
    for i in range(len(A) - 1):
        for j in range(len(B) - 1):
            ca, cb = (A[i] + A[i + 1]) / 2, (B[j] + B[j + 1]) / 2
            if any(h[0] < ca < h[1] and h[2] < cb < h[3] for h in holes): continue
            f = bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
            for l, (p, q) in zip(f.loops, ((A[i], B[j]), (A[i + 1], B[j]), (A[i + 1], B[j + 1]), (A[i], B[j + 1]))): l[uv].uv = (q / s, p / s) if swap else (p / s, q / s)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.normal_update(); orient(bm, fr.N); bm.normal_update()
    if bm.faces: a._commit(bm, mat, tone=1)
    else: bm.free()


def fbox(a, fr, a0, a1, b0, b1, d0, d1, mat, bevel=.004, **k): a.box(fr(a0, b0, d0), fr(a1, b1, d1), mat, bevel, **k)


def solid(a, fr, a0, a1, b0, b1, holes):
    """The rectangle minus holes, as rectangles (columns between hole edges)."""
    xs = sorted({a0, a1, *[min(max(q, a0), a1) for h in holes for q in h[:2]]})
    for x0, x1 in zip(xs, xs[1:]):
        if x1 - x0 < .004: continue
        hs = sorted((h[2], h[3]) for h in holes if h[0] < (x0 + x1) / 2 < h[1]); z = b0
        for lo, hi in hs:
            if lo > z: yield x0, x1, z, min(lo, b1)
            z = max(z, hi)
        if z < b1: yield x0, x1, z, b1


# ------------------------------------------------------------------ rooms
# opening: (centre, width, bottom, top) above the floor
D = lambda c, w=1.0: (c, w, 0, 2.1)
W = lambda c, w=1.2, b=.9, t=2.1: (c, w, b, t)


def side_frames(x0, x1, y0, y1, z):
    return {"S": (Fr((0, y0, z), (1, 0, 0), (0, 0, 1), (0, 1, 0)), x0, x1), "N": (Fr((0, y1, z), (1, 0, 0), (0, 0, 1), (0, -1, 0)), x0, x1),
            "W": (Fr((x0, 0, z), (0, 1, 0), (0, 0, 1), (1, 0, 0)), y0, y1), "E": (Fr((x1, 0, z), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), y0, y1)}


def wainscot(a, fr, u0, u1, h, style, mat):
    if u1 - u0 < .02: return
    if style == "bead":
        up = Fr(fr.o, fr.B, fr.A, fr.N); boards(a, up, .1, h - .03, u0, u1, .085, BEAD, mat, run=9, tone=.05)
    elif style == "panel":
        n = max(1, round((u1 - u0) / .62)); w = (u1 - u0) / n; st = .038 if n * .62 > .3 else .02
        fbox(a, fr, u0, u1, .1, .2, 0, .02, mat, .003); fbox(a, fr, u0, u1, h - .12, h - .02, 0, .02, mat, .003)
        for i in range(n + 1): c = u0 + i * w; fbox(a, fr, max(u0, c - st), min(u1, c + st), .2, h - .12, 0, .02, mat, .003)
        for i in range(n):
            p, q = u0 + i * w + st, u0 + (i + 1) * w - st
            if i == 0: p = u0 + st
            if i == n - 1: q = u1 - st
            fbox(a, fr, p - .002, q + .002, .198, h - .118, 0, .006, mat, 0, grain=2)
            if q - p > .16: fbox(a, fr, p + .035, q - .035, .235, h - .155, .002, .016, mat, .009, grain=2)
    fbox(a, fr, u0, u1, 0, .11, 0, .024, mat, .006); fbox(a, fr, u0, u1, h - .03, h, 0, .042, mat, .008); fbox(a, fr, u0, u1, h - .055, h - .028, 0, .028, mat, .006)


def room(a, x0, x1, y0, y1, z, zc, ops, st, floor_holes=(), ceil_holes=(), sides="SNWE", floor=True, ceil=True):
    h = st["h"]; H = zc - z; F = side_frames(x0, x1, y0, y1, z); trim = st["trim"]; cw = .085
    for k in sides:
        fr, u0, u1 = F[k]; O = ops.get(k, []); holes = [(c - w / 2, c + w / 2, b, t) for c, w, b, t in O]
        if st["style"] == "tile":
            sheet(a, fr, u0, u1, 0, h, "TileWall", holes, d=.008); [fbox(a, fr, p, q, h - .012, h + .022, 0, .018, "EnamelBlue", .005) for p, q, lo, hi in solid(a, fr, u0, u1, h - .01, h, holes)]
        elif st["style"] == "paint":
            sheet(a, fr, u0, u1, 0, h, st["wmat"], holes, d=.002); [fbox(a, fr, p, q, h - .012, h + .006, 0, .004, "MetalBlack", 0) for p, q, lo, hi in solid(a, fr, u0, u1, h - .01, h, holes)]
            [fbox(a, fr, p, q, 0, .09, 0, .012, "MetalBlack", .003) for p, q, lo, hi in solid(a, fr, u0, u1, 0, .05, holes)]
        else:
            cur = u0
            for c, w, b, t in sorted(o for o in O if o[2] < .05) + [(u1 + cw, 0, 0, 0)]: wainscot(a, fr, cur, min(u1, c - w / 2 - cw), h, st["style"], st["wmat"]); cur = c + w / 2 + cw
        sheet(a, fr, u0, u1, h, H, st["plaster"], holes, step=.6)
        if st.get("crown", True): fbox(a, fr, u0, u1, H - .06, H, 0, .035, trim, .012); fbox(a, fr, u0, u1, H - .1, H - .055, 0, .018, trim, .005)
        for c, w, b, t in O:   # casings
            p, q = c - w / 2, c + w / 2; dr = b < .05; lo = 0 if dr else b
            for s, e in ((p - cw, p + .004), (q - .004, q + cw)):
                fbox(a, fr, s, e, lo, t, 0, .024, trim, .005, grain=2)
                if dr: fbox(a, fr, s - .004, e + .004, 0, .16, 0, .031, trim, .005, grain=2)
            fbox(a, fr, p - cw - .015, q + cw + .015, t - .004, t + .1, 0, .03, trim, .005); fbox(a, fr, p - cw - .03, q + cw + .03, t + .1, t + .122, 0, .045, trim, .006)
            if not dr: fbox(a, fr, p - cw - .03, q + cw + .03, b - .03, b + .004, -.02, .07, trim, .008); fbox(a, fr, p - cw, q + cw, b - .11, b - .028, 0, .03, trim, .005)
    if floor:
        f = Fr((0, 0, z), (1, 0, 0), (0, 1, 0), (0, 0, 1)); sheet(a, f, x0 - .14, x1 + .14, y0 - .14, y1 + .14, st["floor"], floor_holes, step=1.2, swap=st.get("swap", False), d=.0)
    if ceil:
        if st.get("ceil") in ("WoodCeiling", "PaintCream"):
            if y1 - y0 > x1 - x0: f = Fr((0, 0, zc), (0, 1, 0), (1, 0, 0), (0, 0, -1)); R = (y0, y1, x0, x1); hs = [(h_[2], h_[3], h_[0], h_[1]) for h_ in ceil_holes]
            else: f = Fr((0, 0, zc), (1, 0, 0), (0, 1, 0), (0, 0, -1)); R = (x0, x1, y0, y1); hs = ceil_holes
            for r in solid(a, f, *R, hs): boards(a, f, *r, .14, lambda w: VEE(w, .012), st["ceil"], phase=R[2], tone=.08)
        else: sheet(a, Fr((0, 0, zc), (1, 0, 0), (0, 1, 0), (0, 0, -1)), x0, x1, y0, y1, st["ceil"], ceil_holes, step=1.0)


GUEST = dict(h=.9, style="panel", wmat="WoodDark", trim="WoodDark", plaster="PlasterWarm", floor="WoodFloor", ceil="WoodCeiling")
SMALL = dict(h=.9, style="panel", wmat="WoodVarnish", trim="WoodVarnish", plaster="PlasterWarm", floor="WoodFloor", ceil="WoodCeiling")
HALL = dict(h=1.0, style="bead", wmat="PaintGreen", trim="PaintGreen", plaster="PlasterPale", floor="WoodFloor", ceil="PaintCream")
RADIO = dict(h=.85, style="panel", wmat="WoodDark", trim="WoodDark", plaster="PlasterCool", floor="WoodFloor", ceil="PaintCream")
SIT = dict(h=.9, style="bead", wmat="WoodVarnish", trim="WoodVarnish", plaster="Wallpaper", floor="WoodFloor", ceil="PaintCream")
BATH = dict(h=1.3, style="tile", wmat="", trim="PaintCream", plaster="PlasterPale", floor="TileFloor", ceil="PlasterPale")
BASE = dict(h=1.1, style="paint", wmat="ConcretePaint", trim="PaintBrown", plaster="Concrete", floor="ConcreteFloor", ceil="Concrete", crown=False)


def ceiling_beam(a, p, q, w=.14, h=.17, mat="WoodDark"):
    """Hewn beam under the ceiling with an iron bracket at each wall."""
    a.beam((*p, CE - h / 2), (*q, CE - h / 2), w, h, mat, .014)


def shell_guest():
    a = Asset("shell_guest"); room(a, -7.875, 5.14, -5.875, .54, GF, CE, {"S": [W(-5.5), W(-1.5), W(2.5)], "W": [W(-2.6)], "E": [D(-2.6)]}, GUEST)
    for x in (-6.55, -3.4, -1.75, -.1, 3.2): ceiling_beam(a, (x, -5.87), (x, .53))
    return a


def shell_small():
    a = Asset("shell_small"); room(a, -7.875, -2.56, .66, 5.875, GF, CE, {"W": [W(3.3)], "N": [W(-5.2, .9)], "E": [D(1.9)]}, SMALL)
    for y in (1.9, 4.65): ceiling_beam(a, (-7.87, y), (-2.565, y))
    return a


def shell_hall():
    a = Asset("shell_hall"); room(a, -2.44, 5.14, .66, 5.875, GF, CE, {"W": [D(1.9)], "E": [D(1.9)], "N": [D(-1.75, .9)]}, HALL, [(-1.0, 2.44, 3.3, 5.875)], [(3.4, 4.4, 4.95, 5.875)])
    for b, c in (((3.32, 4.87), (4.48, 4.95)), ((3.32, 4.95), (3.4, 5.875)), ((4.4, 4.95), (4.48, 5.875))): a.box((*b, CE - .03), (*c, CE + .002), "PaintGreen", .005)
    for b, c in (((3.4, 4.95), (4.4, 4.965)), ((3.4, 4.965), (3.415, 5.86)), ((4.385, 4.965), (4.4, 5.86)), ((3.4, 5.86), (4.4, 5.875))): a.box((*b, CE - .01), (*c, RT + .01), "WoodPine", .002)   # hatch shaft
    # floor edge round the stair well
    a.box((-1.0, 3.3, 1.98), (2.44, 3.335, GF + .012), "WoodStair", .006); a.box((2.405, 3.335, 1.98), (2.44, 5.875, GF + .012), "WoodStair", .006); a.box((-1.0, 3.335, 1.98), (-.965, 4.6, GF + .012), "WoodStair", .006); return a


def shell_corridor():
    a = Asset("shell_corridor"); room(a, 5.26, 7.875, -5.875, 5.875, GF, CE, {"S": [D(6.55)], "N": [D(6.55)], "W": [D(-2.6), D(1.9)]}, HALL); return a


def shell_radio():
    a = Asset("shell_radio"); room(a, 2.125, 7.875, 6.125, 11.375, GF, CE, {"S": [D(6.55)], "W": [W(8.75, 1.6, .85, 2.2)], "E": [W(8.75, 1.6, .85, 2.2)], "N": [W(3.7, 1.3, .85, 2.2), W(6.3, 1.3, .85, 2.2)]}, RADIO); return a


def shell_annex():
    a = Asset("shell_annex"); room(a, -4.475, -.825, 6.125, 9.6, GF, CE, {"S": [D(-1.75, .9)], "W": [W(7.9)], "N": [D(-3.7, .9)]}, SIT)
    room(a, -4.475, -.825, 9.72, 11.375, GF, CE, {"S": [D(-3.7, .9)], "N": [W(-3.0, .6, 1.3, 1.95)]}, BATH); return a


def shell_basement():
    a = Asset("shell_basement"); X = [(-1.0, 2.44, 3.3, 5.875)]
    room(a, -7.7, -5.1, .1, 5.7, BF, BC, {"E": [D(3.75)]}, BASE); room(a, -4.9, -2.4, .1, 2.8, BF, BC, {"N": [D(-3.7)]}, BASE); room(a, -2.2, 2.5, .1, 2.8, BF, BC, {"N": [D(-1.6)]}, BASE)
    room(a, -4.9, -1.0, 3.0, 4.5, BF, BC, {"W": [D(3.75)], "S": [D(-3.7), D(-1.6)]}, BASE, sides="WSN"); room(a, -1.0, 2.5, 3.0, 5.7, BF, BC, {}, BASE, ceil_holes=[(-1.0, 2.44, 3.3, 5.7)], sides="SNE", floor=False)
    sheet(a, Fr((-1.0, 0, BF), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), 4.5, 4.6, 0, 2.6, "Concrete")
    a.box((-1.0, 5.69, 1.96), (2.45, 5.875, 2.02), "WoodStair", .006)   # ledge of the foundation wall
    for i in range(20):   # floor joists
        x = -7.55 + i * .5
        for y0, y1, lo, hi in ((.1, 5.7, -7.7, -5.1), (.1, 2.8, -4.9, -2.4), (.1, 2.8, -2.2, 2.5), (3.0, 4.5, -4.9, -1.0)):
            if lo + .06 < x < hi - .06: a.box((x - .025, y0, BC - .15), (x + .025, y1, BC), "WoodCeiling", .003)
    P = lambda pts, r, m: a.tube(pts, r, m, 10)   # pipes and conduit along the corridor
    P([(-4.9, 4.42, 1.72), (-1.1, 4.42, 1.72)], .035, "Copper"); P([(-4.9, 4.38, 1.6), (-1.1, 4.38, 1.6)], .022, "Galvanized"); P([(-7.7, .2, 1.72), (-5.1, .2, 1.72)], .03, "Copper"); P([(2.4, .1, 1.7), (2.4, 2.8, 1.7)], .045, "CastIron"); P([(2.4, .5, 1.7), (2.4, .5, BF)], .045, "CastIron")
    for x in (-4.4, -3.2, -2.0): a.box((x - .012, 4.36, 1.56), (x + .012, 4.5, 1.78), "Steel", .002)
    a.lathe([(.07, 0), (.075, .003), (.02, .005), (0, .003)], "CastIron", (-3.0, 3.75, BF), 18)   # floor drain
    return a


# ------------------------------------------------------------------ stairs
def newel(a, x, y, z, h=1.02, mat="WoodStair", s=.045, ball=True):
    a.box((x - s, y - s, z), (x + s, y + s, z + .24), mat, .006, grain=2); a.lathe([(s * .95, .24), (s * .7, .27), (s * .85, .3), (s * .62, .36), (s * .72, .55), (s * .55, h - .3), (s * .9, h - .26), (s * .95, h - .24)], mat, (x, y, z), 14)
    a.box((x - s, y - s, z + h - .24), (x + s, y + s, z + h), mat, .006, grain=2); a.box((x - s - .012, y - s - .012, z + h), (x + s + .012, y + s + .012, z + h + .022), mat, .007)
    if ball: a.lathe([(.02, 0), (.016, .012), (.034, .035), (.036, .052), (.022, .076), (0, .082)], mat, (x, y, z + h + .02), 14)


def handrail(a, p, q, mat, w=.062, h=.05):
    a.beam(p, q, w, h, mat, .015); r = V(0, 0, -.034); a.beam(V(p) + r, V(q) + r, w * .55, .024, mat, .004)


def balusters(a, p, q, base0, base1, n, mat, s=.026):
    """n uprights between two rail points; base0/base1 are the foot heights at the ends."""
    p, q = V(p), V(q)
    for i in range(n):
        t = (i + .5) / n; c = p.lerp(q, t); b = base0 + (base1 - base0) * t; x, y, z = c; m = (b + z) / 2
        a.box((x - s / 2, y - s / 2, b), (x + s / 2, y + s / 2, b + (z - b) * .22), mat, .003, grain=2); a.tube([(x, y, b + (z - b) * .21), (x, y, b + (z - b) * .3), (x, y, m), (x, y, b + (z - b) * .72), (x, y, b + (z - b) * .8)], [s * .5, s * .34, s * .56, s * .34, s * .5], mat, 7, caps=False)
        a.box((x - s / 2, y - s / 2, b + (z - b) * .79), (x + s / 2, y + s / 2, z - .02), mat, .003, grain=2)


def stairs_basement():
    a = Asset("stairs_basement"); M = "WoodStair"; X0, XE = -1.0, 1.24; run, rise = .28, .175
    def tread(x0, x1, y0, y1, z, up):   # up: x direction in which the stairs rise
        nose = -.025 * up; back = .02 * up; lo, hi = (x0 + min(nose, 0) + min(back, 0), x1 + max(nose, 0) + max(back, 0)); a.box((lo, y0, z - .036), (hi, y1, z), M, .009, grain=1, seg=2)
        fx = x0 if up > 0 else x1; a.box((fx - .009 * (1 if up < 0 else -1) - .009, y0, z - rise), (fx + .009 - .009 * (1 if up < 0 else -1), y1, z - .034), "WoodPine", .001, grain=1)
        a.box((x0 + .03, (y0 + y1) / 2 - .28, z), (x1 - .02, (y0 + y1) / 2 + .28, z + .004), "Rubber", .002)
    for k in range(8): tread(X0 + k * run, X0 + (k + 1) * run, 4.665, 5.7, GF - k * rise, -1) if k else None
    a.box((X0 - .02, 4.64, GF - .036), (X0 + run + .025, 5.875, GF + .001), M, .008, grain=1); a.box((X0 + run - .009, 4.665, GF - rise), (X0 + run + .009, 5.7, GF - .034), "WoodPine", .001, grain=1)
    for k in range(8): tread(XE - (k + 1) * run, XE - k * run, 3.02, 4.56, .8 - k * rise, 1)
    for i in range(9): a.box((XE + i * .14, 3.0, .764), (min(2.5, XE + i * .14 + .137), 5.7, .8), M, .004)      # landing planks
    a.box((XE - .02, 4.56, .64), (XE + .02, 5.7, .77), M, .004)
    # closed panel under the upper flight, its string, and the wall string of the lower one
    line = lambda x: GF - (x - X0) / run * rise          # upper flight, tread line
    fr = Fr((0, 4.6, 0), (0, 0, 1), (1, 0, 0), (0, -1, 0)); n = 26
    for i in range(n):
        p, q = X0 + (XE - X0) * i / n, X0 + (XE - X0) * (i + 1) / n; boards(a, fr, BF, line(q) - .2, p, q, q - p, lambda w: BEAD(w, .014), "PaintGreen", run=9, tone=.05)
    a.beam((X0 - .02, 4.605, line(X0) - .19), (XE + .04, 4.605, line(XE + .04) - .19), .05, .3, M, .006); a.box((X0 - .012, 4.56, BF), (X0 + .06, 4.66, GF - .04), M, .005, grain=2)
    low = lambda x: .8 - (XE - x) / run * rise
    a.beam((X0 - .02, 3.012, low(X0) + .02), (XE + .05, 3.012, low(XE + .05) + .02), .024, .28, M, .004); a.box((XE, 3.0, .8), (2.5, 3.022, .94), M, .004); a.box((2.478, 3.0, .8), (2.5, 5.7, .94), M, .004); a.box((XE, 5.678, .8), (2.5, 5.7, .94), M, .004)
    a.beam((X0, 4.575, low(X0) + .06), (XE, 4.575, low(XE) + .06), .03, .3, M, .005)
    # rail between the flights: newel at the landing, hand rail up to the hall newel
    newel(a, XE + .02, 4.6, .8, 1.02, M); top = (X0 + .02, 4.6, GF + .92); bot = (XE, 4.6, .8 + .93); handrail(a, top, bot, M); balusters(a, (X0 + .1, 4.6, GF + .85), (XE - .05, 4.6, .8 + .93), line(X0 + .1) - .06, line(XE - .05) - .06, 15, M)
    # wall rail on brackets down the lower flight
    p, q = (XE, 3.08, .8 + .9), (X0 - .1, 3.08, low(X0 - .1) + .9); a.tube([(XE + .5, 3.08, 1.72), p, q, (X0 - .22, 3.08, low(X0 - .1) + .9)], .022, M, 12)
    for t in (.05, .5, .95): c = V(p).lerp(V(q), t); a.tube([(c.x, 3.0, c.z - .08), (c.x, 3.05, c.z - .08), (c.x, 3.08, c.z - .02)], .007, "CastIron", 7); a.lathe([(.026, 0), (.024, .008), (0, .009)], "CastIron", (c.x, 3.0, c.z - .08), 12, axis="y")
    return a


def railing_hall():
    a = Asset("railing_hall"); M = "WoodStair"; z = GF + .012; r = GF + .95
    N = [(-.98, 4.6), (-.98, 3.32), (.72, 3.32), (2.42, 3.32), (2.42, 4.6)]
    for x, y in N: newel(a, x, y, GF, 1.02, M)
    newel(a, 2.42, 5.82, GF, 1.02, M, ball=False)
    for p, q, n in ((N[0], N[1], 10), (N[1], N[2], 14), (N[2], N[3], 14), (N[3], N[4], 10), (N[4], (2.42, 5.82), 9)): handrail(a, (*p, r), (*q, r), M); a.beam((*p, GF + .1), (*q, GF + .1), .045, .035, M, .005); balusters(a, (*p, r), (*q, r), GF + .115, GF + .115, n, M)
    return a


def outrail(a, p, q, n, mat="WoodOutdoor", foot=.1):
    """Outdoor rail from p to q (deck points): cap, two rails, square pickets."""
    p, q = V(p), V(q); u = V(0, 0, 1); a.beam(p + u * .96, q + u * .96, .11, .036, mat, .008); a.beam(p + u * .89, q + u * .89, .04, .085, mat, .005); a.beam(p + u * foot, q + u * foot, .04, .075, mat, .005)
    for i in range(n): c = p.lerp(q, (i + .5) / n); a.box((c.x - .017, c.y - .017, c.z + foot + .03), (c.x + .017, c.y + .017, c.z + .86), mat, .003, grain=2)


def outpost(a, x, y, z0, z1, mat="WoodOutdoor", s=.055, cap=True):
    a.box((x - s, y - s, z0), (x + s, y + s, z1), mat, .008, grain=2)
    if cap: a.box((x - s - .015, y - s - .015, z1), (x + s + .015, y + s + .015, z1 + .028), mat, .008)


def shingles(a, fr, a0, a1, b0, b1, trim=None, h=.17, w=.16, mat="WoodShingle"):
    """Split shingles in courses rising along B. trim(b) narrows the course (hips)."""
    b = b0; row = 0
    while b < b1 - .01:
        lo, hi = (trim(b) if trim else (a0, a1)); lo2, hi2 = (trim(min(b1, b + h)) if trim else (a0, a1)); x = lo - (row % 2) * w * .5
        while x < hi - .005:
            q = x + w * a.rng.uniform(.8, 1.2); p0, p1 = max(x, lo), min(q, hi)
            if p1 - p0 > .012:
                e = a.rng.uniform(-.012, .006); t = min(b1, b + h + .02); c0, c1 = min(max(p0, lo2), hi2), min(max(p1, lo2), hi2); bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); o = (a.rng.random(), a.rng.random()); g = .003
                U = lambda aa, bb: (bb + o[0], aa + o[1]); d = .03 + a.rng.uniform(-.003, .004)
                face(bm, uv, fr, ((p0 + g, b + e, d), (p1 - g, b + e, d), (c1, t, .006), (c0, t, .006)), [U(p0, b), U(p1, b), U(c1, t), U(c0, t)]); face(bm, uv, fr, ((p0 + g, b + e, 0), (p1 - g, b + e, 0), (p1 - g, b + e, d), (p0 + g, b + e, d)), [U(p0, b), U(p1, b), U(p1, b + .03), U(p0, b + .03)])
                orient(bm, fr.N); bm.normal_update()
                for f in bm.faces:
                    if abs(f.normal.dot(fr.N)) < .3 and f.normal.dot(fr.B) > 0: f.normal_flip()
                a._commit(bm, mat, tone=a.rng.uniform(.72, 1.0))
            x = q
        b += h; row += 1


def entrance():
    a = Asset("entrance"); M = "WoodOutdoor"; X0, X1 = 5.45, 7.65; Y0, Y1 = -7.375, -6.0; sx0, sx1 = 5.85, 7.25; rise, run = GF / 12, .28
    for i in range(10): y = Y0 + i * .1375; a.box((X0, y + .002, GF - .034), (X1, y + .1345, GF), M, .004)
    a.box((X0, Y0 - .02, GF - .21), (X1, Y0 + .025, GF - .036), M, .004); [a.box((x, Y0, GF - .2), (x + .045, Y1, GF - .036), M, .003) for x in (X0, 6.15, 6.9, X1 - .045)]
    for x in (5.53, 7.57):
        a.box((x - .13, -7.4, -.15), (x + .13, -7.14, .09), "Foundation", .012); a.box((x - .06, -7.33, .09), (x + .06, -7.21, GF - .036), M, .008, grain=2)
        a.beam((x, -7.27, 1.0), (x, -6.2, 1.95), .045, .09, M); outpost(a, x, -7.27, GF, 4.36, M, .055, False)
    for s in (-1, 1): a.beam((6.55 + s * 1.02, -7.27, 3.95), (6.55 + s * .62, -7.27, 4.32), .06, .09, M, up=(0, 1, 0))
    a.beam((5.58, -7.3, .5), (7.52, -7.3, 1.75), .035, .09, M); a.beam((7.52, -7.27, .5), (5.58, -7.27, 1.75), .035, .09, M)
    # stairs: sawn strings, two-plank treads on cleats, a riser board behind
    for k in range(11):
        y = -10.735 + k * run; z = (k + 1) * rise
        a.box((sx0 - .03, y - .025, z - .042), (sx1 + .03, y + .128, z), M, .008); a.box((sx0 - .03, y + .134, z - .042), (sx1 + .03, y + run + .004, z), M, .008); a.box((sx0 + .02, y + .012, z - rise), (sx1 - .02, y + .03, z - .042), M, .002)
    for x in (sx0 - .012, 6.55, sx1 + .012):
        pts = [(-10.735, -.05)]
        for k in range(11): pts += [(-10.735 + k * run + .03, (k + 1) * rise - .042 - (rise if k == 0 else 0) * 0 - (0)), ]
        poly = [(-10.72, -.05), (-10.72, rise - .042)]
        for k in range(11): y = -10.735 + (k + 1) * run; poly += [(y + .012, (k + 1) * rise - .042), (y + .012, min((k + 2) * rise - .042, GF - .04))]
        poly += [(-7.36, GF - .04), (-7.36, GF - .36), (-10.3, -.05)]; a.prism(poly, 0, x - .022, x + .022, M, 0, grain=1)
    # railings follow the flight, then turn round the porch
    foot = lambda y: (y + 10.735) / run * rise + rise * .5
    for x in (5.78, 7.32):
        outpost(a, x, -10.66, -.1, 1.12); outpost(a, x, -9.02, .9, foot(-9.02) + 1.0); outpost(a, x, -7.37, 1.9, GF + 1.0)
        for p, q in ((-10.66, -9.02), (-9.02, -7.4)): outrail(a, (x, p, foot(p)), (x, q, foot(q)), 13)
    for s, x in ((-1, 5.53), (1, 7.57)): outrail(a, (x, -7.2, GF), (x, -6.03, GF), 9); a.beam((x, -7.33, GF + .96), (6.55 + s * .77, -7.37, GF + .96), .1, .036, M)
    # shingled shed roof on rafters
    hi, lo = 4.86, 4.44; yb, yf = -6.13, -7.62; L = math.hypot(yb - yf, hi - lo); B = V(0, (yb - yf) / L, (hi - lo) / L); N = V(0, -B.z, B.y)
    fr = Fr((0, yf, lo), (1, 0, 0), B, N); boards(a, Fr((0, yf, lo), (1, 0, 0), B, -N), 5.3, 7.8, 0, L, .14, lambda w: VEE(w, .004), M); shingles(a, fr, 5.28, 7.82, -.03, L)
    for x in (5.4, 6.0, 7.1, 7.7): a.beam((x, yf + .04, lo - .055), (x, yb, hi - .055), .045, .09, M)
    a.box((5.4, -7.33, 4.36), (7.7, -7.21, 4.45), M, .006); a.box((5.27, yf - .02, lo - .1), (7.83, yf + .012, lo + .016), "PaintCream", .004); [a.beam((x, yf, lo - .04), (x, yb, hi - .04), .028, .12, "PaintCream") for x in (5.28, 7.82)]
    a.box((5.25, -6.15, hi - .02), (7.85, -6.11, hi + .07), "Galvanized", .004); a.box((6.05, -6.32, GF), (7.05, -6.12, GF + .02), "Rubber", .006)
    a.box((6.02, -6.17, 1.99), (7.08, -5.86, GF + .018), M, .006); return a


# ------------------------------------------------------------------ outside
EXT = {  # name: (frame, a0, a1, openings with absolute heights)
    "S": (Fr((0, -6.125, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)), -8.125, 8.125, [W(-5.5), W(-1.5), W(2.5), D(6.55)]),
    "W": (Fr((-8.125, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), -6.125, 6.125, [W(-2.6), W(3.3)]),
    "E": (Fr((8.125, 0, 0), (0, 1, 0), (0, 0, 1), (1, 0, 0)), -6.125, 11.625, [W(8.75, 1.6, .85, 2.2)]),
    "N1": (Fr((0, 6.125, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), -8.125, -4.725, [W(-5.2, .9)]), "N2": (Fr((0, 6.125, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), -.575, 1.875, []),
    "RW": (Fr((1.875, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), 6.125, 11.625, [W(8.75, 1.6, .85, 2.2)]), "RN": (Fr((0, 11.625, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), 1.875, 8.125, [W(3.7, 1.3, .85, 2.2), W(6.3, 1.3, .85, 2.2)]),
    "AW": (Fr((-4.725, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), 6.125, 11.625, [W(7.9)]), "AE": (Fr((-.575, 0, 0), (0, 1, 0), (0, 0, 1), (1, 0, 0)), 6.125, 11.625, []), "AN": (Fr((0, 11.625, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), -4.725, -.575, [W(-3.0, .6, 1.3, 1.95)]),
}


def casing_out(a, fr, o, z=GF, mat="PaintCream", w=.1):
    c, wd, b, t = o; p, q = c - wd / 2, c + wd / 2; b0 = z + b; t0 = z + t
    for s, e in ((p - w, p + .004), (q - .004, q + w)): fbox(a, fr, s, e, b0 - (.02 if b > .05 else 0), t0, 0, .045, mat, .005, grain=2)
    fbox(a, fr, p - w - .02, q + w + .02, t0 - .004, t0 + .12, 0, .05, mat, .005); fbox(a, fr, p - w - .04, q + w + .04, t0 + .12, t0 + .145, 0, .085, mat, .006)
    if b > .05: fbox(a, fr, p - w - .03, q + w + .03, b0 - .05, b0 + .004, -.03, .1, mat, .008); fbox(a, fr, p - w, q + w, b0 - .13, b0 - .05, 0, .04, mat, .005)


def facade():
    a = Asset("facade"); S = "PaintSiding"; T = "PaintCream"
    for k, (fr, u0, u1, O) in EXT.items():
        holes = [(c - w / 2, c + w / 2, GF + b, GF + t) for c, w, b, t in O]
        for r in solid(a, fr, u0, u1, GF + .1, CE, holes): boards(a, fr, *r, .125, LAP, S, run=3.6, phase=GF, tone=.13)
        for r in solid(a, fr, u0, u1, -.6, GF - .02, [(5.45, 7.65, 1.96, 2.2)] if k == "S" else []): boards(a, fr, *r, .38, FORM, "Foundation", run=2.6, phase=-.6, tone=.05)
        segs = [(u0, u1)] if k != "S" else [(u0, 5.96), (7.14, u1)]
        for p, q in segs: fbox(a, fr, p, q, GF - .04, GF + .11, 0, .04, T, .005); fbox(a, fr, p, q, GF + .11, GF + .135, 0, .06, T, .006)
        fbox(a, fr, u0, u1, CE - .16, CE - .002, 0, .045, T, .005)
        for o in O: casing_out(a, fr, o)
    for x, y, sx, sy in ((-8.125, -6.125, -1, -1), (8.125, -6.125, 1, -1), (-8.125, 6.125, -1, 1), (8.125, 11.625, 1, 1), (1.875, 11.625, -1, 1), (-4.725, 11.625, -1, 1), (-.575, 11.625, 1, 1)):   # corner boards
        a.box((x - sx * .09, y + sy * .046, GF - .04), (x + sx * .046, y, CE), T, .005, grain=2); a.box((x + sx * .046, y - sy * .09, GF - .04), (x, y, CE), T, .005, grain=2)
    # vent for the generator exhaust, electrical service drop
    a.box((8.13, 4.0, 3.0), (8.24, 4.4, 3.6), "MetalGrey", .008); a.tube([(8.18, 4.2, 3.6), (8.18, 4.2, 4.98)], .02, "Galvanized", 8); a.tube([(8.18, 4.2, 3.0), (8.18, 4.2, .2)], .02, "Galvanized", 8); return a


def roof():
    a = Asset("roof"); T = "PaintCream"; S = "PaintSiding"; ox, oy = 8.3, 6.3; hh = 5.85; f = Fr((0, 0, RT), (1, 0, 0), (0, 1, 0), (0, 0, 1))
    sheet(a, f, -ox, ox, -oy, oy, "RoofFelt", [(3.4, 4.4, 4.95, 5.875)], step=1.6, d=.003); sheet(a, f, 1.7, ox, oy, 11.8, "RoofFelt", step=1.6, d=.003); sheet(a, f, -4.9, -.4, oy, 11.8, "RoofFelt", step=1.6, d=.003)
    dn = Fr((0, 0, CE), (1, 0, 0), (0, 1, 0), (0, 0, -1))      # soffit
    for r in ((-ox, ox, -oy, -6.1), (-ox, -8.1, -6.1, oy), (8.1, ox, -6.1, 11.8), (-8.1, -4.7, 6.1, oy), (-.6, 1.9, 6.1, oy), (1.7, 1.9, oy, 11.8), (1.9, 8.1, 11.6, 11.8), (-4.9, -4.7, oy, 11.8), (-.6, -.4, oy, 11.8), (-4.7, -.6, 11.6, 11.8)): boards(a, dn, *r, .1, lambda w: VEE(w, .01), "WoodOutdoor", run=3)
    def run(p, q, n, low=CE, top=hh, inner=True, step=0):
        p, q, n = V(*p, 0), V(*q, 0), V(*n, 0); L = (q - p).length; A = (q - p) / L; fr = Fr(p, V(0, 0, 1), A, n); boards(a, fr, low, top - .02, 0, L, .16, lambda w: VEE(w, .018), S, run=9, tone=.12); h = Fr(p, A, V(0, 0, 1), n)
        fbox(a, h, -.03, L + .03, low - .03, low + .1, 0, .04, T, .005); fbox(a, h, -.05, L + .05, top - .005, top + .045, -.25, .06, T, .008); fbox(a, h, -.03, L + .03, top - .1, top - .01, 0, .035, T, .005)
        if inner: boards(a, Fr(p - n * .2, A, V(0, 0, 1), -n), .1, L - .1, RT, top, .19, lambda w: VEE(w, .008), "WoodOutdoor", run=3.4); fbox(a, Fr(p - n * .2, A, V(0, 0, 1), -n), .2, L - .2, RT, RT + .09, 0, .05, "RoofFelt", .03)
    run((-ox, -oy), (ox, -oy), (0, -1)); run((-ox, -oy), (-ox, oy), (-1, 0)); run((ox, -oy), (ox, 11.8), (1, 0)); run((-ox, oy), (1.7, oy), (0, 1), RT if False else CE); run((1.7, oy), (1.7, 11.8), (-1, 0)); run((1.7, 11.8), (ox, 11.8), (0, 1))
    run((-4.9, oy + .06), (-4.9, 11.8), (-1, 0), top=5.6); run((-.4, oy + .06), (-.4, 11.8), (1, 0), top=5.6); run((-4.9, 11.8), (-.4, 11.8), (0, 1), top=5.6)
    # hatch kerb, chimney over the stove pipe, vent, stand-off
    G = "Galvanized"; a.box((3.33, 4.84, RT), (4.47, 4.95, RT + .22), "WoodOutdoor", .006); a.box((3.33, 4.95, RT), (3.42, 5.88, RT + .22), "WoodOutdoor", .006); a.box((4.38, 4.95, RT), (4.47, 5.88, RT + .22), "WoodOutdoor", .006); a.box((3.33, 5.88, RT), (4.47, 5.96, RT + .22), "WoodOutdoor", .006)
    cx, cy = -7.19, -.25; a.box((cx - .29, cy - .29, RT), (cx + .29, cy + .29, RT + 1.16), "Brick", .006, grain=0); a.box((cx - .33, cy - .33, RT + 1.0), (cx + .33, cy + .33, RT + 1.08), "Brick", .006, grain=0); a.box((cx - .35, cy - .35, RT + 1.16), (cx + .35, cy + .35, RT + 1.24), "Concrete", .015); a.lathe([(.12, 0), (.105, .22), (.12, .24), (.12, .26), (.09, .26), (.09, .02)], "Brick", (cx, cy, RT + 1.24), 18)
    a.box((cx - .38, cy - .38, RT), (cx + .38, cy + .38, RT + .06), G, .02); a.lathe([(.16, 0), (.09, .06), (.08, .07), (.08, .75), (.1, .76), (.1, .8), (.0, .8)], G, (-6.9, 4.4, RT), 18); a.lathe([(.15, .84), (.0, .94)], G, (-6.9, 4.4, RT), 18); [a.tube([(-6.9 + .09 * math.cos(t), 4.4 + .09 * math.sin(t), RT + .78), (-6.9 + .11 * math.cos(t), 4.4 + .11 * math.sin(t), RT + .87)], .004, "Steel", 5) for t in (0, 2.1, 4.2)]
    a.lathe([(.14, 0), (.06, .05), (.055, .06), (.055, .6), (0, .6)], G, (-2.0, 10.6, RT), 16); return a


def hatch_lid():
    """Origin on the hinge (north edge, top of the kerb); lies towards -y."""
    a = Asset("hatch_lid"); a.box((-.58, -1.05, 0), (.58, .06, .05), "WoodOutdoor", .004); a.box((-.6, -1.07, .045), (.6, .08, .06), "Galvanized", .004); [a.box((s * .6, -1.07, -.03), (s * .585, .08, .05), "Galvanized", .002) for s in (-1, 1)]; a.box((-.6, -1.07, -.03), (.6, -1.055, .05), "Galvanized", .002)
    a.tube([(-.12, -.95, .058), (-.12, -.95, .095), (.12, -.95, .095), (.12, -.95, .058)], .009, "CastIron", 8); [a.box((s * .4 - .03, -.25, .058), (s * .4 + .03, .09, .068), "CastIron", .002) for s in (-1, 1)]; return a


# ------------------------------------------------------------------ lookout
LX0, LX1, LY0, LY1, LF, LT = -8.0, -5.4, -5.4, -2.5, RT + 2.09, RT + 2.09 + 2.2
LOOK = dict(h=.9, style="bead", wmat="WoodPine", trim="WoodPine", plaster="WoodPine", floor="WoodFloor", ceil="WoodCeiling")


def lookout():
    a = Asset("lookout"); M = "WoodOutdoor"; T = "PaintCream"; S = "PaintSiding"; cx, cy = (LX0 + LX1) / 2, (LY0 + LY1) / 2
    OP = {"S": [W(cx, 1.5, .9, 2.0)], "N": [W(cx, 1.5, .9, 2.0)], "W": [W(cy, 1.5, .9, 2.0)], "E": [D(-4.25, .8), W(-3.15, .6, .9, 2.0)]}
    F = side_frames(LX0 + .1, LX1 - .1, LY0 + .1, LY1 - .1, LF)     # inside: pine matchboard floor to ceiling
    for k, (fr, u0, u1) in F.items():
        holes = [(c - w / 2, c + w / 2, b, t) for c, w, b, t in OP[k]]
        for r in solid(a, fr, u0, u1, 0, 2.2, holes): boards(a, fr, *r, .11, lambda w: VEE(w, .01), "WoodPine", run=2.2, phase=0, tone=.12)
        for c, w, b, t in OP[k]:
            p, q = c - w / 2, c + w / 2; lo = b if b > .05 else 0
            for s, e in ((p - .06, p + .004), (q - .004, q + .06)): fbox(a, fr, s, e, lo, t, 0, .024, "WoodPine", .004, grain=2)
            fbox(a, fr, p - .07, q + .07, t - .004, t + .07, 0, .028, "WoodPine", .004)
            if b > .05: fbox(a, fr, p - .08, q + .08, b - .03, b + .004, -.02, .06, "WoodPine", .006)
    sheet(a, Fr((0, 0, LF), (0, 1, 0), (1, 0, 0), (0, 0, 1)), LY0 + .02, LY1 - .02, LX0 + .02, LX1 - .02, "WoodFloor", step=1.2); boards(a, Fr((0, 0, LT), (1, 0, 0), (0, 1, 0), (0, 0, -1)), LX0 + .1, LX1 - .1, LY0 + .1, LY1 - .1, .12, lambda w: VEE(w, .01), "WoodCeiling")
    for y in (-4.7, -3.2): a.box((LX0 + .1, y - .04, LT - .1), (LX1 - .1, y + .04, LT), "WoodCeiling", .006)
    O = {"S": (Fr((0, LY0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)), LX0, LX1), "N": (Fr((0, LY1, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), LX0, LX1), "W": (Fr((LX0, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0)), LY0, LY1), "E": (Fr((LX1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 0, 0)), LY0, LY1)}
    for k, (fr, u0, u1) in O.items():
        holes = [(c - w / 2, c + w / 2, LF + b, LF + t) for c, w, b, t in OP[k]]
        for r in solid(a, fr, u0, u1, LF - .16, LT, holes): boards(a, fr, *r, .1, LAP, S, run=2.4, phase=LF - .16, tone=.13)
        fbox(a, fr, u0 - .03, u1 + .03, LF - .3, LF - .13, 0, .05, M, .006)
        for o in OP[k]: casing_out(a, fr, o, LF, w=.06 if k == "E" else .08)
    for x, y, sx, sy in ((LX0, LY0, -1, -1), (LX1, LY0, 1, -1), (LX0, LY1, -1, 1), (LX1, LY1, 1, 1)): a.box((x - sx * .07, y + sy * .04, LF - .13), (x + sx * .04, y, LT), T, .005, grain=2); a.box((x + sx * .04, y - sy * .07, LF - .13), (x, y, LT), T, .005, grain=2)
    # legs, knee braces, X bracing, sill beams
    P = [(LX0 + .15, LY0 + .15), (LX1 - .15, LY0 + .15), (LX1 - .15, LY1 - .15), (LX0 + .15, LY1 - .15)]
    for x, y in P: a.box((x - .08, y - .08, RT), (x + .08, y + .08, LF - .3), M, .01, grain=2); a.box((x - .13, y - .13, RT), (x + .13, y + .13, RT + .05), "CastIron", .006)
    for i in range(4):
        p, q = V(*P[i], 0), V(*P[(i + 1) % 4], 0); u = V(0, 0, 1); a.beam(p + u * (LF - .38), q + u * (LF - .38), .1, .16, M, .008)
        if i != 1: d = (q - p).normalized().cross(u) * .05; a.beam(p + u * (RT + .15) + d, q + u * (LF - .55) + d, .04, .11, M, .005); a.beam(q + u * (RT + .15) - d, p + u * (LF - .55) - d, .04, .11, M, .005)
        else: t = (q - p).normalized(); a.beam(p + u * (LF - 1.0), p + t * .55 + u * (LF - .45), .05, .1, M); a.beam(q + u * (LF - 1.0), q - t * .55 + u * (LF - .45), .05, .1, M)
    boards(a, Fr((0, 0, LF - .28), (1, 0, 0), (0, 1, 0), (0, 0, -1)), LX0, LX1, LY0, LY1, .15, lambda w: VEE(w, .006), M)
    # hipped shingle roof with a stub ridge, rafter tails and a small lantern vent
    e = .5; ez = LT - .06; pk = LT + 1.02; ex0, ex1, ey0, ey1 = LX0 - e, LX1 + e, LY0 - e, LY1 + e; hw = (ex1 - ex0) / 2; hl = (ey1 - ey0) / 2
    for o, A, n, half, reach, stub in (((cx, ey0), (1, 0, 0), (0, -1), hw, hw, 0), ((cx, ey1), (1, 0, 0), (0, 1), hw, hw, 0), ((ex0, cy), (0, 1, 0), (-1, 0), hl, hw, hl - hw), ((ex1, cy), (0, 1, 0), (1, 0), hl, hw, hl - hw)):
        s = math.hypot(reach, pk - ez); B = V(-n[0] * reach / s, -n[1] * reach / s, (pk - ez) / s); N = V(n[0] * (pk - ez) / s, n[1] * (pk - ez) / s, reach / s); fr = Fr((*o, ez), A, B, N); trim = lambda b, h=half, st=stub, s=s: (-(h + (st - h) * max(0, b) / s), h + (st - h) * max(0, b) / s); shingles(a, fr, 0, 0, -.03, s, trim)
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); f = bm.faces.new([bm.verts.new(fr(*q, -.012)) for q in ((-half, 0), (half, 0), (max(stub, .001), s), (-max(stub, .001), s))])   # underside boarding
        for l, q in zip(f.loops, ((-half, 0), (half, 0), (stub, s), (-stub, s))): l[uv].uv = q
        bm.normal_update(); orient(bm, -N); bm.normal_update(); a._commit(bm, M, tone=.8); m = int(half * 2 / .45)
        for i in range(m): u = -half + .2 + i * (2 * half - .4) / (m - 1); a.beam(fr(u, .02, -.05), fr(u, .62, -.05), .04, .07, M, .003, up=tuple(N))
        fbox(a, Fr((*o, ez), A, (0, 0, 1), V(*n, 0)), -half - .01, half + .01, -.1, .015, -.012, .014, T, .004)
    for s in (-1, 1):
        for t in (-1, 1): a.beam((cx + s * hw, cy + t * hl, ez + .035), (cx, cy + t * (hl - hw), pk + .035), .1, .025, "Galvanized", .004)
    a.beam((cx, cy - (hl - hw) - .05, pk + .04), (cx, cy + (hl - hw) + .05, pk + .04), .14, .03, "Galvanized", .004); a.tube([(cx, cy, pk), (cx, cy, pk + .85)], .014, "Steel", 8); a.lathe([(0, 0), (.03, .02), (.03, .04), (0, .06)], "Copper", (cx, cy, pk + .85), 12)
    # steps from the roof: strings, planks, rails
    for k in range(11):
        x = -2.55 - k * .26; z = RT + (k + 1) * .19; a.box((x + .02, -4.66, z - .038), (x - .125, -3.84, z), M, .007); a.box((x - .131, -4.66, z - .038), (x - .262, -3.84, z), M, .007)
    for y in (-4.67, -3.83): a.beam((-2.6, y, RT + .02), (-5.45, y, LF - .12), .045, .24, M, .006)
    ft = lambda x: RT + (-2.55 - x) / .26 * .19 + .1
    for y in (-4.68, -3.82):
        outpost(a, -2.56, y, RT, RT + 1.12); outpost(a, -4.0, y, RT, ft(-4.0) + 1.0); outrail(a, (-2.56, y, ft(-2.56)), (-4.0, y, ft(-4.0)), 11); outrail(a, (-4.0, y, ft(-4.0)), (-5.34, y, ft(-5.34)), 10)
    for x in (-5.35,): a.box((x - .05, -4.68, LF - .034), (x + .02, -3.82, LF + .014), M, .004)
    return a


# ------------------------------------------------------------------ windows and doors
def lining(a, axis, fixed, t, o, z, mat, k=.018):
    """Jamb boards inside a wall opening. axis x: the wall runs along x at y = fixed."""
    c, w, b, tp = o; fr = Fr((0, fixed, z), (1, 0, 0), (0, 0, 1), (0, 1, 0)) if axis == "x" else Fr((fixed, 0, z), (0, 1, 0), (0, 0, 1), (1, 0, 0)); p, q = c - w / 2, c + w / 2; h = t / 2
    fbox(a, fr, p, p + k, b, tp, -h, h, mat, .002, grain=2); fbox(a, fr, q - k, q, b, tp, -h, h, mat, .002, grain=2); fbox(a, fr, p, q, tp - k, tp, -h, h, mat, .002)
    if b > .05: fbox(a, fr, p, q, b, b + k, -h, h, mat, .002)
    return fr


def sash(a, fr, o, mat, muntin=1):
    c, w, b, t = o; p, q = c - w / 2 + .016, c + w / 2 - .016; b += .016; t -= .016; f = .052; m = (b + t) / 2 + .12
    for y0, y1, d in ((b, m + .02, -.016), (m - .02, t, .016)):    # two sliding sashes
        for r in ((p, p + f, y0, y1), (q - f, q, y0, y1)): fbox(a, fr, *r, d - .017, d + .017, mat, .005, grain=2)
        fbox(a, fr, p + f, q - f, y0, y0 + (f if y0 == b else .04), d - .017, d + .017, mat, .005); fbox(a, fr, p + f, q - f, y1 - .04, y1, d - .017, d + .017, mat, .005); n = max(2, round((q - p) / .55))
        for i in range(1, n): u = p + (q - p) * i / n; fbox(a, fr, u - .011, u + .011, y0 + .03, y1 - .03, d - .012, d + .012, mat, .004, grain=2)
    a.at(); c_ = fr(c, m + .02, .05); a.lathe([(0, 0), (.014, 0), (.014, .01), (0, .012)], "Brass", tuple(c_), 10)


def joinery():
    """Every window sash and all the door frames."""
    a = Asset("joinery"); T = "PaintCream"
    for ax, fx, o in (("x", -6, W(-5.5)), ("x", -6, W(-1.5)), ("x", -6, W(2.5)), ("y", -8, W(-2.6)), ("y", -8, W(3.3)), ("x", 6, W(-5.2, .9)), ("y", 2, W(8.75, 1.6, .85, 2.2)), ("y", 8, W(8.75, 1.6, .85, 2.2)), ("x", 11.5, W(3.7, 1.3, .85, 2.2)), ("x", 11.5, W(6.3, 1.3, .85, 2.2)), ("y", -4.6, W(7.9)), ("x", 11.5, W(-3.0, .6, 1.3, 1.95))):
        sash(a, lining(a, ax, fx, .25, o, GF, T), o, T)
    for ax, fx, o in (("x", LY0 + .05, W(-6.7, 1.5, .9, 2.0)), ("x", LY1 - .05, W(-6.7, 1.5, .9, 2.0)), ("y", LX0 + .05, W(-3.95, 1.5, .9, 2.0)), ("y", LX1 - .05, W(-3.15, .6, .9, 2.0))): sash(a, lining(a, ax, fx, .1, o, LF, T), o, T)
    for ax, fx, t, o, z, m in (("x", -6, .25, D(6.55), GF, T), ("x", 6, .25, D(6.55), GF, "PaintGreen"), ("y", 5.2, .12, D(-2.6), GF, "PaintGreen"), ("y", 5.2, .12, D(1.9), GF, "PaintGreen"), ("y", -2.5, .12, D(1.9), GF, "PaintGreen"), ("x", 6, .25, D(-1.75, .9), GF, "PaintGreen"), ("x", 9.66, .12, D(-3.7, .9), GF, T),
                                ("x", 2.9, .2, D(-3.7), BF, "PaintBrown"), ("x", 2.9, .2, D(-1.6), BF, "PaintBrown"), ("y", -5, .2, D(3.75), BF, "PaintBrown"), ("y", LX1 - .05, .1, D(-4.25, .8), LF, "WoodPine")): lining(a, ax, fx, t, o, z, m)
    a.box((-2.17, 5.86, GF), (-1.33, 6.14, GF + .012), "WoodDark", .004); a.box((-4.07, 9.6, GF), (-3.33, 9.72, GF + .012), "WoodDark", .004); a.box((6.08, 5.86, GF), (7.02, 6.14, GF + .012), "WoodDark", .004); return a


def door_base(name, w, h=2.08):
    return Asset(name), w / 2, h / 2


def handle(a, hw, style="Brass", d=.024):
    x = hw - .08
    for s in (-1, 1):
        a.box((x - .026, s * d, -.17), (x + .026, s * (d + .006), .03), style, .004); a.lathe([(0, 0), (.018, 0), (.012, .008), (.01, .03), (.024, .04), (.03, .056), (.024, .07), (0, .076)], style, (x, s * (d + .004), -.05), 18, axis=(0, s, 0)); a.box((x - .004, s * (d + .005), -.125), (x + .004, s * (d + .0068), -.1), "MetalBlack", 0)


def hinges(a, hw, hh, mat="Brass"):
    for z in (-hh + .22, 0, hh - .22): a.cyl((-hw - .002, .026, z - .045), (-hw - .002, .026, z + .045), .008, mat, seg=8)


def door_panel(name, w, mat="WoodDark"):
    """Six-panel joiner's door, origin at the leaf centre, hinge on -x."""
    a, hw, hh = door_base(name, w); d = .024; st = .105; m = .085; zs = [(-hh + .2, -hh + .84), (-hh + 1.0, -hh + 1.66), (-hh + 1.75, hh - .11)]
    for s in (-1, 1): a.box((s * hw, -d, -hh), (s * (hw - st), d, hh), mat, .004, grain=2)
    for lo, hi in ((-hh, zs[0][0]), (zs[0][1], zs[1][0]), (zs[1][1], zs[2][0]), (zs[2][1], hh)): a.box((-hw + st, -d, lo), (hw - st, d, hi), mat, .003)
    for lo, hi in zs:
        a.box((-m / 2, -d, lo), (m / 2, d, hi), mat, .003, grain=2)
        for p, q in ((-hw + st, -m / 2), (m / 2, hw - st)): a.box((p - .003, -.008, lo - .003), (q + .003, .008, hi + .003), mat, 0, grain=2); a.box((p + .028, -.017, lo + .028), (q - .028, .017, hi - .028), mat, .011, grain=2)
    handle(a, hw); hinges(a, hw, hh); return a


def door_entrance():
    a, hw, hh = door_base("door_entrance", .96); d = .025; M = "PaintGreen"; st = .11; mid = 0.0
    for s in (-1, 1): a.box((s * hw, -d, -hh), (s * (hw - st), d, hh), M, .004, grain=2)
    for lo, hi in ((-hh, -hh + .2), (mid - .15, mid), (hh - .12, hh)): a.box((-hw + st, -d, lo), (hw - st, d, hi), M, .004)
    a.box((-.045, -d, -hh + .2), (.045, d, mid - .15), M, .003, grain=2)
    for p, q in ((-hw + st, -.045), (.045, hw - st)): a.box((p - .003, -.008, -hh + .197), (q + .003, .008, mid - .147), M, 0, grain=2); a.box((p + .028, -.017, -hh + .228), (q - .028, .017, mid - .178), M, .011, grain=2)
    a.box((-.012, -.018, mid), (.012, .018, hh - .12), M, .004, grain=2); a.box((-hw + st, -.018, .43), (hw - st, .018, .454), M, .004)
    a.box((-hw + .02, -d - .003, -hh + .03), (hw - .02, d + .003, -hh + .17), "Brass", .002); a.box((-hw + .05, -d - .045, -hh + .005), (hw - .05, -d, -hh + .035), "Galvanized", .008); handle(a, hw); hinges(a, hw, hh); return a


def door_metal():
    a, hw, hh = door_base("door_metal", .96); M = "MetalGrey"; d = .024; a.box((-hw, -d, -hh), (hw, d, hh), M, .005)
    for s in (-1, 1):
        for lo, hi in ((-hh + .06, -.16), (.1, hh - .06)): [a.box((p, s * d, lo), (q, s * (d + .008), hi), M, .003) for p, q in ((-hw + .06, -hw + .09), (hw - .16, hw - .13))]; [a.box((-hw + .06, s * d, z), (hw - .13, s * (d + .008), z + .03), M, .003) for z in (lo, hi - .03)]
        for z in [-hh + .03 + i * .22 for i in range(10)]: a.lathe([(.009, 0), (.007, .004), (0, .006)], M, (-hw + .025, s * d, z), 8, axis=(0, s, 0))
        for i in range(5): a.box((-.14, s * d, -hh + .25 + i * .05), (.14, s * (d + .01), -hh + .272 + i * .05), "MetalBlack", .003)
        a.box((-.12, s * (d + .001), .42), (.12, s * (d + .003), .58), "MetalYellow", 0); a.prism([(-.035, .45), (.035, .45), (0, .56)], 1, s * (d + .003), s * (d + .004), "MetalBlack", 0)
        a.box((hw - .11, s * d, -.13), (hw - .05, s * (d + .012), .03), "CastIron", .004); a.tube([(hw - .08, s * (d + .01), -.05), (hw - .08, s * (d + .05), -.05), (hw - .2, s * (d + .055), -.05)], .01, "Steel", 8)
    hinges(a, hw, hh, "CastIron"); return a


def door_plank(name, w):
    """Ledged and braced plank door (lookout)."""
    a, hw, hh = door_base(name, w); M = "WoodOutdoor"; n = 6; b = w / n; [a.box((-hw + i * b + .001, -.014, -hh), (-hw + (i + 1) * b - .001, .014, hh), M, .005, grain=2) for i in range(n)]
    for z in (-hh + .2, 0, hh - .25): a.box((-hw + .03, .014, z - .06), (hw - .03, .034, z + .06), M, .005)
    a.at(); a.beam((-hw + .08, .024, -hh + .28), (hw - .08, .024, -.07), .02, .1, M, .004); a.beam((-hw + .08, .024, .07), (hw - .08, .024, hh - .33), .02, .1, M, .004)
    for z in (-hh + .2, hh - .25): a.box((-hw, -.02, z - .02), (hw * .5, -.014, z + .02), "CastIron", .002)
    handle(a, hw, "CastIron", .016); hinges(a, hw, hh, "CastIron"); return a


ALL = {"shell_guest": shell_guest, "shell_small": shell_small, "shell_hall": shell_hall, "shell_corridor": shell_corridor, "shell_radio": shell_radio, "shell_annex": shell_annex, "shell_basement": shell_basement, "stairs_basement": stairs_basement, "railing_hall": railing_hall,
       "entrance": entrance, "facade": facade, "roof": roof, "hatch_lid": hatch_lid, "lookout": lookout, "joinery": joinery, "door_96": lambda: door_panel("door_96", .96), "door_86": lambda: door_panel("door_86", .86), "door_76": lambda: door_panel("door_76", .76, "PaintCream"), "door_basement": lambda: door_panel("door_basement", .96, "PaintBrown"), "door_entrance": door_entrance, "door_metal": door_metal, "door_lookout": lambda: door_plank("door_lookout", .76)}
FINISH = {k: dict(ao=.45, strength=.7, rays=12) for k in ALL if k.startswith("shell") or k in ("facade", "roof", "lookout", "entrance", "joinery")}
