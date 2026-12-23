"""Stove, beds, tables, seats and cupboards. Pivot: floor centre; front faces +y (Unity +z)."""
import math
from kit import *


def legs(a, x, y, h, prof, mat, seg=12):
    for sx in (-1, 1):
        for sy in (-1, 1): a.lathe([(r, z * h) for r, z in prof], mat, (sx * x, sy * y, 0), seg)


TURNED = [(0, 0), (.022, 0), (.026, .02), (.02, .07), (.027, .12), (.021, .17), (.026, .5), (.031, .68), (.022, .74), (.033, .78), (.033, .8), (.024, .82), (0, .82)]


def knob(a, x, y, z, r=.016, mat="Brass"):
    a.lathe([(0, 0), (r * .5, 0), (r * .45, r * .9), (r, r * 1.3), (r * .95, r * 1.9), (r * .5, r * 2.2), (0, r * 2.25)], mat, (x, y, z), 12, axis="y")


def panel_front(a, x0, x1, z0, z1, y, mat, t=.022, stile=.06, inset=.008):
    """A frame-and-panel cupboard front standing on y."""
    a.box((x0, y, z0), (x0 + stile, y + t, z1), mat); a.box((x1 - stile, y, z0), (x1, y + t, z1), mat)
    a.box((x0 + stile, y, z0), (x1 - stile, y + t, z0 + stile), mat); a.box((x0 + stile, y, z1 - stile), (x1 - stile, y + t, z1), mat)
    a.box((x0 + stile - .004, y + .002, z0 + stile - .004), (x1 - stile + .004, y + t - inset, z1 - stile + .004), mat, .001, grain=2)
    m = .03
    if x1 - x0 > .3: a.box((x0 + stile + m, y + .004, z0 + stile + m), (x1 - stile - m, y + t - .002, z1 - stile - m), mat, .006, grain=2)


# ------------------------------------------------------------------ stove
def stove():
    a = Asset("stove"); I = "CastIron"; W, D, z0, z1 = .36, .25, .2, .8; ox, oz0, oz1 = .245, .31, .64
    for sx in (-1, 1):
        for sy in (-1, 1):  # cabriole legs
            a.tube([(sx * .27, sy * .17, .22), (sx * .33, sy * .215, .17), (sx * .335, sy * .22, .1), (sx * .32, sy * .21, .04), (sx * .345, sy * .23, .012)], [.034, .034, .024, .018, .026], I, 8)
    a.box((-W - .02, -D - .02, z0 - .02), (W + .02, D + .03, z0 + .025), I, .012, seg=2)
    a.box((-W, -D, z0), (-W + .025, D, z1), I); a.box((W - .025, -D, z0), (W, D, z1), I); a.box((-W, -D, z0), (W, -D + .025, z1), I)
    a.box((-W, D - .025, z0), (-ox, D, z1), I); a.box((ox, D - .025, z0), (W, D, z1), I)
    a.box((-ox, D - .025, z0), (ox, D, oz0), I); a.box((-ox, D - .025, oz1), (ox, D, z1), I)
    # raised rim round the mouth, side panels with ribs
    for b, c in (((-ox - .025, D, oz0 - .025), (ox + .025, D + .012, oz0)), ((-ox - .025, D, oz1), (ox + .025, D + .012, oz1 + .025)), ((-ox - .025, D, oz0), (-ox, D + .012, oz1)), ((ox, D, oz0), (ox + .025, D + .012, oz1))): a.box(b, c, I, .004)
    for s in (-1, 1):
        a.box((s * W, -.19, .27), (s * (W + .01), .19, .73), I, .006)
        a.box((s * (W + .008), -.15, .31), (s * (W + .018), .15, .69), I, .006)
        for i in range(5): a.box((s * (W + .015), -.115 + i * .052, .34), (s * (W + .026), -.093 + i * .052, .66), I, .005)
    # firebrick lining, grate, soot-dark throat
    F = "FireBrick"; ym = -D + .028
    a.box((-W + .025, ym, z0 + .02), (W - .025, ym + .035, z1 - .04), F, .002); a.box((-W + .025, ym, z0 + .02), (-W + .062, D - .03, z1 - .04), F, .002); a.box((W - .062, ym, z0 + .02), (W - .025, D - .03, z1 - .04), F, .002)
    a.box((-W + .025, ym, z0 + .025), (W - .025, D - .026, oz0 - .03), F, .002); a.box((-W + .02, -D + .02, z1 - .05), (W - .02, D - .02, z1 - .03), "IronBlack", .001)
    for i in range(9): a.box((-.24 + i * .058, -.18, oz0 - .03), (-.222 + i * .058, .19, oz0 - .008), "IronBlack", .003)
    a.box((-.27, .19, oz0 - .03), (.27, .205, oz0 + .035), "IronBlack", .004)       # log fender
    # top plate, moulded edge, two lids, flue collar
    a.prism([(-W - .045, z1), (-W - .045, z1 + .012), (-W - .03, z1 + .026), (W + .03, z1 + .026), (W + .045, z1 + .012), (W + .045, z1), (W + .015, z1 - .02), (-W - .015, z1 - .02)], 1, -D - .035, D + .045, I, .003)
    for x in (-.17, .17):
        a.lathe([(.1, 0), (.1, .004), (.093, .007), (.09, .003), (.086, .007), (0, .008)], I, (x, .06, z1 + .026), 24); a.box((x - .02, .055, z1 + .03), (x + .02, .065, z1 + .038), "IronBlack", .002)
    a.lathe([(.125, 0), (.125, .012), (.1, .018), (.096, .07), (.084, .07), (.084, 0)], I, (0, -.14, z1 + .026), 24)
    # ash drawer and air wheel
    a.box((-.2, D, .222), (.2, D + .016, .282), I, .005); knob(a, 0, D + .016, .252, .013, "Steel")
    a.lathe([(0, .012), (.03, .012), (.034, .006), (.034, 0)], "Steel", (.29, D, .5), 16, axis="y", scale=(1, 1))
    # nickel rail for towels
    a.tube([(-.3, D + .045, .765), (-.3, D + .085, .765), (.3, D + .085, .765), (.3, D + .045, .765)], .008, "Steel", 8)
    # door: arched-bar cast frame round mica panes; hinge on the left as you face it (+x)
    hx = ox + .022; a.part("StoveDoor", (hx, D + .014, oz0 - .01)); y0, y1 = D + .014, D + .036; L, B, T = -ox - .012, oz0 - .014, oz1 + .014
    a.box((L, y0, B), (L + .05, y1, T), I, .006); a.box((hx - .062, y0, B), (hx - .008, y1, T), I, .006)
    a.box((L + .05, y0, B), (hx - .062, y1, B + .05), I, .006); a.box((L + .05, y0, T - .05), (hx - .062, y1, T), I, .006)
    xa, xb = L + .05, hx - .062; n = 3
    for i in range(1, n): x = xa + (xb - xa) * i / n; a.box((x - .007, y0 + .004, B + .05), (x + .007, y1 - .003, T - .05), I, .003)
    a.box((xa, y0 + .004, (B + T) / 2 + .03), (xb, y1 - .003, (B + T) / 2 + .044), I, .003)
    a.quad([(xb, y0 + .009, B + .05), (xa, y0 + .009, B + .05), (xa, y0 + .009, T - .05), (xb, y0 + .009, T - .05)], "Mica")
    for z in (B + .04, T - .04): a.cyl((hx, y0 + .008, z - .025), (hx, y0 + .008, z + .025), .011, I, seg=10)
    a.tube([(L + .024, y1 - .002, .47), (L + .024, y1 + .03, .47), (L + .024, y1 + .036, .5), (L + .024, y1 + .036, .56)], .007, "Steel", 8); a.tube([(L + .024, y1 + .036, .5), (L + .024, y1 + .036, .515), (L + .024, y1 + .036, .56), (L + .024, y1 + .036, .575)], [.008, .013, .013, .008], "WoodDark", 10)
    # the fire: ash bed and three split logs you can see through the mouth
    a.part("Coals"); 
    for i in range(26):
        x, y = a.rng.uniform(-.2, .2), a.rng.uniform(-.15, .16); s = a.rng.uniform(.016, .034); a.at((x, y, oz0 - .008), a.rng.uniform(0, 90), a.rng.uniform(-20, 20)); a.box((-s, -s * .8, 0), (s, s * .8, s * 1.1), "Coals" if i % 3 else "Bark", .005)
    a.at(); a.part("FireLogs")
    for (x, y, z, rz, ry, r, l) in ((0, -.07, .365, 6, 0, .048, .42), (.01, .07, .36, -5, 0, .045, .4), (-.01, 0, .435, 14, 5, .042, .38)): a.at((x, y, z), rz, 0, ry); logpiece(a, l, r)
    a.at(); return a


def logpiece(a, l, r, split=True):
    """A split log along x: bark on the round side, pale wood on the two riven faces."""
    n = 9; arc = [(math.cos(math.radians(200 + 220 * i / n)) * r, math.sin(math.radians(200 + 220 * i / n)) * r) for i in range(n + 1)]
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); ring = arc + [(0, r * .55)] if split else [(math.cos(2 * math.pi * i / 10) * r, math.sin(2 * math.pi * i / 10) * r) for i in range(10)]
    A = [bm.verts.new((-l / 2, p[0] * a.rng.uniform(.94, 1.06), p[1])) for p in ring]; B = [bm.verts.new((l / 2, p[0] * a.rng.uniform(.94, 1.06), p[1] * .97)) for p in ring]; N = len(ring); o = a.rng.random()
    for i in range(N):
        f = bm.faces.new((A[i], B[i], B[(i + 1) % N], A[(i + 1) % N])); f.material_index = 2 if split and i >= N - 2 else 0
        s = .5 if f.material_index == 0 else 1
        for l_, q in zip(f.loops, ((0, i), (l, i), (l, i + 1), (0, i + 1))): l_[uv].uv = (q[0] / s + o, q[1] * (.05 if f.material_index == 0 else .09) + o)
    for vs in (A[::-1], B):
        f = bm.faces.new(vs); f.material_index = 1
        for l_ in f.loops: l_[uv].uv = (.5 + l_.vert.co.y / r * .46, .5 + l_.vert.co.z / r * .46)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); a._commit(bm, "Bark", mats=["Bark", "LogEnd", "WoodPine"])


def stovepipe():
    a = Asset("stovepipe"); G = "IronBlack"; y = -.14; top = 2.77   # from the stove's own floor
    z = .85; k = 0
    while z < top - .01:
        e = min(z + .62, top); a.lathe([(.086, z), (.086, z + .02), (.08, z + .03), (.08, e)], G, (0, y, 0), 20); a.box((-.006, y - .084, z + .03), (.006, y - .078, e), G, .001)
        if k: a.lathe([(.08, z - .012), (.0875, z - .008), (.0875, z + .008), (.08, z + .012)], G, (0, y, 0), 20)
        z = e; k += 1
    a.tube([(.08, y, 1.32), (.12, y, 1.32)], .005, "Steel", 6); a.tube([(.12, y, 1.3), (.12, y, 1.38)], .007, "Steel", 6)     # damper key
    a.lathe([(.08, top - .05), (.15, top - .035), (.19, top - .004), (.19, top)], "Galvanized", (0, y, 0), 24)
    a.beam((0, y - .08, 2.0), (0, -.42, 2.0), .02, .006, "Steel"); a.lathe([(.082, 1.985), (.086, 1.985), (.086, 2.015), (.082, 2.015)], "Steel", (0, y, 0), 20)
    return a


def hearth():
    """Brick pad and curved-top brick shield; origin at the stove's floor point, wall behind at y -0.8."""
    a = Asset("hearth"); a.box((-.75, -.82, -.03), (.75, .72, 0), "Brick", .004, grain=0); a.box((-.79, .72, -.03), (.79, .76, .012), "WoodDark"); 
    for s in (-1, 1): a.box((s * .75, -.82, -.03), (s * .79, .76, .012), "WoodDark")
    n = 14; pts = [(-.72, 0), (.72, 0), (.72, 1.45)] + [(.72 * math.cos(math.pi * i / n), 1.45 + .22 * math.sin(math.pi * i / n)) for i in range(1, n)] + [(-.72, 1.45)]
    a.prism(pts, 1, -.82, -.745, "Brick", .004, grain=0)
    for i in range(n): p, q = [(.74 * math.cos(math.pi * t / n), 1.455 + .235 * math.sin(math.pi * t / n)) for t in (i, i + 1)]; a.beam((p[0], -.775, p[1]), (q[0], -.775, q[1]), .1, .04, "Brick")
    return a


def woodbox():
    a = Asset("woodbox")
    for y in (-.33, .31): a.box((-.35, y, .03), (.35, y + .02, .17), "WoodPine"); a.box((-.35, y, .175), (.35, y + .02, .31), "WoodPine")
    for x in (-.35, .33): a.box((x, -.31, .03), (x + .02, .31, .17), "WoodPine"); a.box((x, -.31, .175), (x + .02, .31, .31), "WoodPine")
    for x in (-.35, .31):
        for y in (-.31, .27): a.box((x + .02 * (x < 0), y, 0), (x + .02 + .02 * (x < 0), y + .04, .33), "WoodPine")
    a.slab((-.33, -.31, .03), (.33, .31, .05), "WoodPine"); z = .1
    for row, n in ((0, 5), (1, 5), (2, 4), (3, 3)):
        for i in range(n): a.at((a.rng.uniform(-.02, .02), -.24 + (i + (row % 2) * .5) * .115, .1 + row * .088), a.rng.uniform(-4, 4), a.rng.uniform(0, 360)); logpiece(a, .56, a.rng.uniform(.045, .058), i % 3 != 0)
    a.at(); return a


# ------------------------------------------------------------------ tables and seats
def table(name, L, W, H, mat="WoodVarnish", planks=5, drawer=False, thick=.035):
    a = Asset(name); a.box((-L / 2, -W / 2, H - thick), (-L / 2 + .09, W / 2, H), mat, .006); a.box((L / 2 - .09, -W / 2, H - thick), (L / 2, W / 2, H), mat, .006)
    w = W / planks
    for i in range(planks): a.box((-L / 2 + .0915, -W / 2 + i * w + .001, H - thick), (L / 2 - .0915, -W / 2 + (i + 1) * w - .001, H - a.rng.uniform(0, .0015)), mat, .003)
    ix, iy = L / 2 - .075, W / 2 - .075; z0 = H - thick - .1
    for s in (-1, 1): a.box((-ix, s * iy - .011, z0), (ix, s * iy + .011, H - thick), mat); a.box((s * ix - .011, -iy, z0), (s * ix + .011, iy, H - thick), mat)
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.box((sx * ix - .036, sy * iy - .036, z0 - .03), (sx * ix + .036, sy * iy + .036, H - thick), mat, .004)
            a.lathe([(0, 0), (.02, 0), (.027, .03), (.021, .07), (.03, .1), (.024, .14), (.032, z0 * .62), (.036, z0 * .8), (.026, z0 * .86), (.036, z0 * .9), (.036, z0 - .03), (0, z0 - .03)], mat, (sx * ix, sy * iy, 0), 14)
    if drawer: a.box((-.24, iy + .009, z0 + .012), (.24, iy + .022, H - thick - .01), mat, .004); knob(a, 0, iy + .02, z0 + .05)
    return a


def chair():
    a = Asset("chair"); M = "WoodVarnish"; F, B = .175, -.175
    n = 18; seat = [(.215 * math.copysign(abs(math.cos(t)) ** .55, math.cos(t)) * (1.03 if math.sin(t) > 0 else .93), .205 * math.copysign(abs(math.sin(t)) ** .55, math.sin(t))) for t in [2 * math.pi * i / n for i in range(n)]]
    a.prism(seat, 2, .43, .462, M, .009, grain=0)
    for s in (-1, 1):
        a.tube([(s * .16, .145, .435), (s * .175, .168, .3), (s * .185, .18, .28), (s * .197, .2, .1), (s * .203, .208, 0)], [.015, .02, .014, .017, .012], M, 10)
        a.tube([(s * .15, -.145, .435), (s * .165, -.165, .28), (s * .185, -.195, .1), (s * .192, -.205, 0)], [.015, .019, .017, .012], M, 10)
        a.tube([(s * .18, .172, .2), (s * .176, 0, .19), (s * .176, -.176, .2)], [.008, .013, .008], M, 8)
        a.tube([(s * .175, -.165, .45), (s * .185, -.19, .62), (s * .187, -.222, .8), (s * .182, -.25, .93)], [.017, .015, .015, .012], M, 10); a.lathe([(.012, 0), (.018, .012), (.014, .026), (0, .032)], M, (s * .182, -.25, .925), 10)
    a.tube([(-.176, .02, .19), (0, .02, .188), (.176, .02, .19)], [.008, .013, .008], M, 8)
    def slat(z, h, y, bow, w=.18):
        k = 8; bm_pts = [(-w + 2 * w * i / k) for i in range(k + 1)]
        for i in range(k):
            x0, x1 = bm_pts[i], bm_pts[i + 1]; yy = lambda x: y - bow * (1 - (x / w) ** 2)
            top = lambda x: z + h * (.82 + .18 * math.cos(x / w * math.pi * .5) ** .7)
            a.quad([(x1, yy(x1) + .007, z), (x0, yy(x0) + .007, z), (x0, yy(x0) + .007, top(x0)), (x1, yy(x1) + .007, top(x1))], M, (x1, z, x0, z + h)); a.quad([(x0, yy(x0) - .007, z), (x1, yy(x1) - .007, z), (x1, yy(x1) - .007, top(x1)), (x0, yy(x0) - .007, top(x0))], M, (x0, z, x1, z + h))
            a.quad([(x1, yy(x1) + .007, top(x1)), (x0, yy(x0) + .007, top(x0)), (x0, yy(x0) - .007, top(x0)), (x1, yy(x1) - .007, top(x1))], M, (x0, .1, x1, .12)); a.quad([(x0, yy(x0) + .007, z), (x1, yy(x1) + .007, z), (x1, yy(x1) - .007, z), (x0, yy(x0) - .007, z)], M, (x0, .3, x1, .32))
    slat(.83, .1, -.232, .02); slat(.7, .055, -.206, .015); slat(.57, .055, -.182, .01)
    return a


def couch(name, W, seats, fabric="Tweed", wood="WoodVarnish", D=.84):
    """Low 1970s settee: square oak frame with slatted arms, loose tweed cushions."""
    a = Asset(name); hw, hd = W / 2, D / 2; M = wood
    for s in (-1, 1):
        a.box((s * hw, hd - .1, 0), (s * (hw - .06), hd - .03, .56), M, .006); a.box((s * hw, -hd + .06, 0), (s * (hw - .06), -hd + .13, .56), M, .006)
        a.box((s * (hw + .012), -hd + .03, .555), (s * (hw - .085), hd, .59), M, .01, grain=1); a.box((s * (hw - .012), -hd + .1, .17), (s * (hw - .048), hd - .08, .24), M, .004, grain=1)
        for i in range(5): y = -hd + .2 + i * (D - .4) / 4; a.box((s * (hw - .02), y - .022, .24), (s * (hw - .04), y + .022, .556), M, .003)
    a.box((-hw + .06, hd - .085, .2), (hw - .06, hd - .055, .3), M, .005); a.box((-hw + .06, -hd + .07, .2), (hw - .06, -hd + .1, .3), M, .005); a.slab((-hw + .06, -hd + .1, .235), (hw - .06, hd - .08, .25), "Canvas")
    for z in (.4, .55, .7): a.at((0, -hd + .1 - (z - .3) * .2, z), 0, 12); a.box((-hw + .055, -.012, -.035), (hw - .055, .012, .035), M, .004)
    a.at()
    for s in (-1, 1): a.beam((s * (hw - .075), -hd + .1, .2), (s * (hw - .075), -hd - .02, .8), .035, .05, M, up=(0, 1, 0))
    w = (W - .15) / seats
    for i in range(seats):
        x = -W / 2 + .075 + i * w; a.soft((x + .004, -hd + .14, .25), (x + w - .004, hd - .03, .425), fabric, .05, .018, .006, 8, sag=.018)
        a.at((x + w / 2, -hd + .16, .39), 0, 12); a.soft((-w / 2 + .006, -.06, 0), (w / 2 - .006, .09, .47), fabric, .05, .022, .007, 8); a.at()
    return a


def coffee_table():
    a = table("coffee_table", 1.0, .5, .42, "WoodVarnish", 3); a.box((-.42, -.17, .12), (.42, .17, .135), "WoodVarnish", .003); return a


def desk_radio():
    a = Asset("desk_radio"); G = "MetalGreen"; W, D, H = 1.0, .39, .79
    a.box((-W, -D, H - .035), (W, D, H - .004), G, .008, seg=2); a.box((-W + .02, -D + .02, H - .01), (W - .02, D - .02, H), "LeatherBlack", .002); a.tube([(-W, D, H - .02), (W, D, H - .02)], .011, "Steel", 8)
    for s in (-1, 1):
        x0, x1 = (s * .97, s * .52) if s > 0 else (-.97, -.52); lo, hi = min(x0, x1), max(x0, x1)
        a.box((lo, -D + .03, .1), (hi, D - .03, H - .035), G, .006)
        a.box((lo + .03, -D + .06, 0), (hi - .03, D - .08, .1), "MetalBlack", .003)
        for z0, z1 in ((.12, .4), (.41, .58), (.59, .74)):
            a.box((lo + .015, D - .032, z0), (hi - .015, D - .012, z1), G, .005); c = (lo + hi) / 2; a.tube([(c - .06, D - .014, z1 - .05), (c - .06, D + .012, z1 - .05), (c + .06, D + .012, z1 - .05), (c + .06, D - .014, z1 - .05)], .006, "Steel", 8)
            a.box((c - .035, D - .013, z1 - .035), (c + .035, D - .009, z1 - .012), "Brass", .001)
    a.box((-.52, -D + .03, .3), (.52, -D + .05, H - .035), G, .003); a.box((-.51, D - .035, H - .12), (.51, D - .015, H - .04), G, .005); return a


# ------------------------------------------------------------------ bed
def bed():
    a = Asset("bed"); I = "MetalWhite"; hw = .44; r = .016
    for y, h, arch in ((.97, 1.05, .16), (-.97, .78, .1)):
        for s in (-1, 1): a.tube([(s * hw, y, 0), (s * hw, y, h - .12)], .019, I, 10); a.lathe([(.019, 0), (.027, .012), (.02, .03), (.026, .05), (.014, .075), (0, .08)], "Brass", (s * hw, y, h - .12), 12); a.cyl((s * hw, y, 0), (s * hw, y, .03), .024, "Rubber")
        n = 10; a.tube([(hw * math.cos(math.pi * i / n), y, h - .16 + arch * math.sin(math.pi * i / n)) for i in range(n + 1)], .013, I, 8); a.tube([(-hw, y, .36), (hw, y, .36)], .013, I, 8); a.tube([(-hw, y, h - .22), (hw, y, h - .22)], .01, I, 8)
        for i in range(1, 6): x = -hw + 2 * hw * i / 6; t = math.acos(max(-1, min(1, x / hw))); a.tube([(x, y, .36), (x, y, h - .16 + arch * math.sin(t))], .007, I, 6); a.lathe([(.007, -.014), (.015, 0), (.007, .014)], "Brass", (x, y, h - .22), 8)
    for s in (-1, 1): a.beam((s * .425, -.96, .36), (s * .425, .96, .36), .012, .06, I)
    for i in range(12): y = -.88 + i * .16; a.tube([(-.42, y, .378), (0, y, .366), (.42, y, .378)], .004, "Steel", 5)
    for i in range(5): x = -.32 + i * .16; a.tube([(x, -.95, .384), (x, 0, .37), (x, .95, .384)], .004, "Steel", 5)
    a.part("Bedding"); a.soft((-.415, -.93, .39), (.415, .93, .615), "Mattress", .05, .012, .004, 12)
    a.soft((-.31, .5, .59), (.31, .87, .72), "Linen", .06, .02, .012, 10, sag=.03)
    # blanket: tucked over the sides, turned down at the head; the stripes run across the foot
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); from mathutils import noise as mn
    prof = [(-.442, .4), (-.445, .5), (-.44, .59), (-.42, .628), (-.38, .638), (-.2, .642), (0, .645), (.2, .642), (.38, .638), (.42, .628), (.44, .59), (.445, .5), (.442, .4)]
    ys = [-.955 + 1.36 * i / 18 for i in range(19)]; g = []
    for j, y in enumerate(ys):
        row = []
        for i, (x, z) in enumerate(prof):
            w = mn.noise(V(x * 5, y * 4, 3)) * .012 + mn.noise(V(x * 13, y * 9, 7)) * .005; drop = 0 if 2 < i < 10 else a.rng.uniform(-.01, .01)
            if j == 0: z = min(z, .5) if 2 < i < 10 else z - .05
            row.append(bm.verts.new((x + (w * .5 if i < 3 or i > 9 else 0), y - (.012 if j == 0 else 0), z + w + drop)))
        g.append(row)
    for j in range(18):
        for i in range(12):
            f = bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
            for l, (q, k) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))): l[uv].uv = (q / 12, k / 18)
    a._commit(bm, "Blanket", tone=1); a.soft((-.44, .36, .625), (.44, .47, .668), "Linen", .02, .003, .006, 7)
    return a


# ------------------------------------------------------------------ cupboards
def bookshelf():
    a = Asset("bookshelf"); M = "WoodVarnish"; X, D = .62, .26; tops = (.108, .392, .672, .96, 1.277, 1.663); H = 2.02
    for s in (-1, 1): a.box((s * X, -D, 0), (s * (X - .028), D, H - .03), M); a.box((s * (X + .002), D - .004, .1), (s * (X - .045), D + .012, H - .03), M, .003)
    for t in tops: a.box((-X + .028, -D + .012, t - .024), (X - .028, D - .006, t), M, .002)
    a.box((-X + .02, -D, .05), (X - .02, -D + .012, H - .03), M, .001, grain=2); a.box((-X - .03, -D, H - .035), (X + .03, D + .04, H), M, .008); a.box((-X - .015, -D, H - .06), (X + .015, D + .025, H - .035), M, .008)
    a.box((-X + .02, D - .03, 0), (X - .02, D + .008, .088), M, .004); n = 12
    a.prism([(-X + .045, H - .06)] + [(-X + .045 + (2 * X - .09) * i / n, H - .1 - .03 * abs(math.cos(math.pi * i / n * 2))) for i in range(n + 1)] + [(X - .045, H - .06)], 1, D - .004, D + .012, M, .002, grain=0)
    return a


def wardrobe():
    """1.3 x 0.62 x 2.05 two-door wardrobe. Hinges: DoorL on -x, DoorR on +x."""
    a = Asset("wardrobe"); M, T = "WoodDark", "WoodDark"; X, D, H = .65, .31, 2.05; y1 = D
    for sx in (-1, 1):
        for sy in (-1, 1): a.lathe([(0, 0), (.026, 0), (.045, .03), (.04, .065), (.028, .085), (.045, .1), (0, .1)], T, (sx * (X - .06), sy * (D - .06), 0), 14)
    a.box((-X, -D, .1), (X, D - .024, .125), M); a.box((-X, -D, .1), (X, -D + .015, H), M, .001, grain=2); a.box((-X, -D, H - .025), (X, D - .024, H), M)
    for s in (-1, 1):
        a.box((s * X, -D, .1), (s * (X - .025), D - .024, H), M); a.box((s * (X + .008), -D + .07, .2), (s * (X - .002), D - .1, H - .14), M, .006)
    a.box((-X - .012, -D, .1), (X + .012, D + .005, .17), T, .008); a.box((-X - .02, -D, H - .03), (X + .02, D + .012, H + .01), T, .006); a.box((-X - .045, -D, H + .01), (X + .045, D + .04, H + .045), T, .014, seg=2); a.box((-X - .03, -D, H + .045), (X + .03, D + .02, H + .07), T, .006)
    a.tube([(-X + .025, 0, H - .3), (X - .025, 0, H - .3)], .013, "Steel", 8); a.box((-X + .025, -D + .015, H - .2), (X - .025, D - .06, H - .182), M)
    # hung clothes, a hat box, shoes
    for x, w, h, m in ((.42, .1, 1.05, "Plaid"), (.24, .09, 1.2, "CoatBrown"), (.06, .08, .95, "Canvas")):
        a.tube([(x, -.18, H - .36), (x, 0, H - .31), (x, .18, H - .36)], .006, "WoodPine", 6); a.tube([(x, 0, H - .31), (x, 0, H - .28)], .003, "Steel", 6); a.soft((x - w / 2, -.21, H - .34 - h), (x + w / 2, .2, H - .33), m, .04, .02, .016, 8)
    a.lathe([(0, 0), (.15, 0), (.15, .14), (.156, .14), (.156, .175), (0, .178)], "Leather", (-.38, -.05, H - .182 - .0), 20) if False else None
    a.box((-.55, -.2, .125), (-.2, .1, .33), "Leather", .012, seg=2)
    def leaf(name, x0, x1, hx, kx):
        a.part(name, (hx, D - .012, .105)); y = D - .022; g = .002; panel_front(a, x0 + g, x1 - g, .172, 1.05, y, M, .024, .075); panel_front(a, x0 + g, x1 - g, 1.05, H - .033, y, M, .024, .075)
        a.box((kx - .014, y + .022, 1.0), (kx + .014, y + .027, 1.12), "Brass", .002); a.tube([(kx, y + .024, 1.085), (kx, y + .045, 1.08), (kx, y + .048, 1.05), (kx, y + .045, 1.02), (kx, y + .024, 1.015)], .005, "Brass", 8)
    leaf("DoorL", -X + .003, 0, -X, -.045); leaf("DoorR", 0, X - .003, X, .045); return a


def sideboard():
    """Wide low dresser with plate rack: the lounge's big cupboard."""
    a = Asset("sideboard"); M = "WoodVarnish"; X, D = .8, .23; H = .88
    a.box((-X, -D, .08), (X, D - .022, H - .03), M, .002, grain=0); a.box((-X - .025, -D, H - .03), (X + .025, D + .03, H), M, .008, seg=2); a.box((-X, -D + .02, 0), (X, D - .05, .09), "WoodDark"); 
    for i in range(3): x0 = -X + .02 + i * (2 * X - .04) / 3; x1 = x0 + (2 * X - .04) / 3 - .012; panel_front(a, x0, x1, .1, .62, D - .022, M); a.box((x0, D - .022, .635), (x1, D, .83), M, .005); [knob(a, x, D, .735) for x in ((x0 + x1) / 2 - .11, (x0 + x1) / 2 + .11)]; knob(a, x1 - .03 if i < 2 else x0 + .03, D, .42)
    B = 1.95
    for s in (-1, 1): a.box((s * X, -D, H), (s * (X - .024), -D + .24, B), M)
    a.box((-X, -D, H), (X, -D + .014, B), M, .001, grain=2)
    for z in (1.24, 1.58): a.box((-X + .024, -D + .014, z), (X - .024, -D + .23, z + .02), M, .003); a.tube([(-X + .02, -D + .2, z + .07), (X - .02, -D + .2, z + .07)], .006, M, 6)
    a.box((-X - .03, -D, B), (X + .03, -D + .28, B + .03), M, .009)
    for i in range(6): a.at((-.62 + i * .23, -D + .05, 1.268 if i < 6 else 1.6), 0, 80); a.lathe([(0, 0), (.055, 0), (.095, .014), (.098, .017), (.056, .006), (0, .005)], "Enamel" if i % 2 else "EnamelBlue", (0, .1, 0), 20)
    a.at()
    for i in range(7): x = -.66 + i * .2; mug_at(a, (x, -D + .12, 1.6), ("Enamel", "EnamelBlue", "MetalRed")[i % 3])
    jug_at(a, (-.55, .02, H)); a.lathe([(0, 0), (.09, 0), (.14, .05), (.15, .075), (.145, .075), (.085, .01), (0, .008)], "WoodPine", (.45, 0, H), 22); return a


def mug_at(a, at, mat, r=.04, h=.085):
    a.lathe([(0, 0), (r * .88, 0), (r * .96, .004), (r, h), (r - .003, h + .002), (r - .006, h), (r * .82, .006), (0, .006)], mat, at, 16); x, y, z = at
    a.tube([(x + r * .95, y, z + h * .82), (x + r + .02, y, z + h * .8), (x + r + .026, y, z + h * .5), (x + r + .016, y, z + h * .24), (x + r * .93, y, z + h * .2)], .0045, mat, 6)


def jug_at(a, at, mat="EnamelBlue"):
    x, y, z = at; a.lathe([(0, 0), (.062, 0), (.07, .008), (.078, .06), (.07, .12), (.048, .175), (.05, .2), (.062, .232), (.059, .234), (.045, .2), (.042, .176), (.064, .12), (.07, .06), (.06, .012), (0, .01)], mat, at, 22)
    a.prism([(y - .02, z + .2), (y + .02, z + .2), (y + .006, z + .237), (y - .006, z + .237)], 0, x - .078, x - .045, mat, .003); a.tube([(x + .048, y, z + .205), (x + .1, y, z + .21), (x + .118, y, z + .16), (x + .1, y, z + .1), (x + .072, y, z + .085)], .007, mat, 8)


def cupboard_tall():
    """Utility cupboard, 0.6 wide, 0.45 deep, 1.7 high; Door hinged on -x."""
    a = Asset("cupboard_tall"); M = "PaintBrown"; X, D, H = .3, .225, 1.7; y = D - .022
    a.box((-X, -D, 0), (X, -D + .012, H), M, .001, grain=2)
    for s in (-1, 1): a.box((s * X, -D, 0), (s * (X - .02), y, H), M)
    a.box((-X - .015, -D, H - .02), (X + .015, D + .012, H + .01), M, .005); a.box((-X + .02, -D, 0), (X - .02, y - .01, .1), M)
    for z in (.62, 1.18): a.box((-X + .02, -D + .012, z), (X - .02, y - .03, z + .018), M)
    a.soft((-.16, -.16, 1.22), (.18, .1, 1.5), "Canvas", .05, .02, .015, 6); can_at(a, (-.14, 0, .64), "label_beans"); can_at(a, (-.02, .03, .64), "label_soup"); can_at(a, (-.08, -.1, .64), "label_beans"); a.box((-.05, -.12, .1), (.2, .12, .25), "MetalRed", .006); jar_at(a, (.14, 0, .638))
    a.part("Door", (-X, D - .02, .01)); panel_front(a, -X + .003, X - .003, .015, .84, y, M, .022, .07); panel_front(a, -X + .003, X - .003, .84, H - .024, y, M, .022, .07); knob(a, X - .05, D, .9, .015, "Steel"); return a


def can_at(a, at, label, r=.037, h=.11):
    a.lathe([(0, .003), (r - .004, .003), (r - .002, 0), (r, .004), (r - .001, .008), (r - .001, h - .008), (r, h - .004), (r - .002, h), (r - .005, h - .004), (0, h - .004)], "Steel", at, 18); a.label((at[0], at[1], at[2] + .01), r + .0004, h - .02, "Equipment", atlas(label), -90, 90, 10, a.rng.uniform(60, 120))


def jar_at(a, at, fill="Mattress", r=.042, h=.13):
    a.lathe([(0, 0), (r, 0), (r, h * .8), (r * .8, h * .92), (r * .8, h)], "Glass", at, 14); a.lathe([(0, .004), (r * .93, .004), (r * .93, h * .55), (0, h * .57)], fill, at, 14); a.lathe([(r * .86, h - .006), (r * .86, h + .012), (0, h + .013)], "Brass", at, 14)


def nightstand():
    """0.44 x 0.45 x 0.55, one sliding Drawer over an open shelf."""
    a = Asset("nightstand"); M = "WoodVarnish"; X, D, H = .22, .225, .55
    a.box((-X - .012, -D, H - .025), (X + .012, D + .012, H), M, .007, seg=2)
    for sx in (-1, 1):
        for sy in (-1, 1): a.box((sx * X, sy * D, 0), (sx * (X - .035), sy * (D - .035), H - .025), M, .004, taper=(2, .7))
        a.box((sx * (X - .005), -D + .03, H - .2), (sx * (X - .022), D - .03, H - .025), M, .002, grain=1)
    a.box((-X + .03, -D + .004, H - .2), (X - .03, -D + .02, H - .025), M, .002); a.box((-X + .02, -D + .02, H - .205), (X - .02, D - .01, H - .192), M, .002); a.box((-X + .01, -D + .01, .14), (X - .01, D - .01, .158), M, .003)
    for x, w, h, m in ((-.13, .03, .2, "Leather"), (-.095, .04, .18, "Plaid"), (-.05, .028, .21, "Canvas")): a.box((x, -.1, .158), (x + w, .08, .158 + h), m, .003)
    a.part("Drawer", (0, D, H - .115)); g = X - .038; a.box((-g, D - .018, H - .19), (g, D + .002, H - .03), M, .005); a.box((-g + .02, D + .001, H - .172), (g - .02, D + .006, H - .048), M, .003); knob(a, 0, D + .005, H - .11)
    a.box((-g + .005, -D + .05, H - .186), (g - .005, D - .018, H - .18), "WoodPine", .001)
    for s in (-1, 1): a.box((s * (g - .005), -D + .05, H - .18), (s * (g - .014), D - .018, H - .07), "WoodPine", .001, grain=1)
    a.box((-g + .005, -D + .05, H - .18), (g - .005, -D + .06, H - .07), "WoodPine", .001); return a


ALL = {"stove": stove, "stovepipe": stovepipe, "hearth": hearth, "woodbox": woodbox, "chair": chair, "coffee_table": coffee_table, "desk_radio": desk_radio, "bed": bed, "bookshelf": bookshelf, "wardrobe": wardrobe,
       "sideboard": sideboard, "cupboard_tall": cupboard_tall, "nightstand": nightstand, "table_dining": lambda: table("table_dining", 2.0, 1.3, .76, planks=7), "table_work": lambda: table("table_work", 1.6, .76, .76, planks=4, drawer=True),
       "table_small": lambda: table("table_small", 1.1, .55, .75, "WoodPine", 3), "sofa": lambda: couch("sofa", 1.9, 3), "loveseat": lambda: couch("loveseat", 1.4, 2, "TweedGreen"), "armchair": lambda: couch("armchair", .82, 1, "TweedGreen", D=.8)}
