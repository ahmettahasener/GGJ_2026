"""Radio gear, kitchen, bathroom, lamps, pictures and small things. Pivot: floor/base centre, front +y."""
import math
from kit import *
from props_furniture import knob, mug_at, jug_at, can_at, jar_at, panel_front, table, logpiece


def dialknob(a, x, y, z, r, mat="Bakelite", h=.02, skirt=True):
    p = [(0, 0), (r * 1.25, 0), (r * 1.25, .003), (r, .005), (r * .92, h), (r * .8, h + .002), (0, h + .002)] if skirt else [(0, 0), (r, 0), (r * .95, h), (0, h + .001)]
    a.lathe(p, mat, (x, y, z), 18, axis="y"); a.box((x - .0012, y + h * .3, z + r * .3), (x + .0012, y + h + .0035, z + r * .95), "Enamel", 0)


# ------------------------------------------------------------------ radio
def transceiver():
    a = Asset("transceiver"); W, H, D = .52, .26, .36; w, h = .50, .205; z1 = .24
    a.box((-W / 2, -D / 2, .018), (W / 2, D / 2 - .012, H), "MetalGreen", .008, seg=2); a.box((-W / 2 + .004, D / 2 - .014, .022), (W / 2 - .004, D / 2 - .002, H - .004), "MetalGrey", .004)
    a.face_y(-w / 2, w / 2, z1 - h, z1, D / 2 - .0012, "Equipment", atlas("xcvr"))
    P = lambda px, py: (w / 2 - px / 1024 * w, z1 - py / 420 * h)
    for s in (-1, 1):  # rack handles, feet
        a.tube([(s * .254, D / 2 - .004, .05), (s * .254, D / 2 + .036, .05), (s * .254, D / 2 + .036, .22), (s * .254, D / 2 - .004, .22)], .005, "Steel", 8)
        for y in (-.13, .13): a.cyl((s * .22, y, 0), (s * .22, y, .02), .014, "Rubber", seg=12)
    x, z = P(510, 270); a.lathe([(0, 0), (.042, 0), (.043, .004), (.04, .02), (.036, .026), (.012, .024), (0, .024)], "Bakelite", (x, D / 2 - .002, z), 32, axis="y"); a.lathe([(0, 0), (.009, 0), (.009, .012), (0, .014)], "Steel", (x + .022, D / 2 + .02, z + .012), 12, axis="y")
    for px, py, r in ((320, 215, .013), (320, 335, .013), (700, 215, .013), (700, 335, .013), (830, 90, .015), (950, 90, .015), (830, 215, .012), (950, 215, .012)): x, z = P(px, py); dialknob(a, x, D / 2 - .002, z, r)
    for i in range(4): x, z = P(800 + i * 56, 326); a.cyl((x, D / 2 - .002, z), (x, D / 2 + .004, z), .005, "Steel", seg=10); a.beam((x, D / 2 + .003, z), (x, D / 2 + .014, z + (.007 if i else -.007)), .003, .003, "Steel")
    for (x0, y0, x1, y1) in ((40, 40, 250, 170), (40, 186, 250, 300), (290, 40, 730, 140)):   # raised bezels
        (l, t), (r, b) = P(x0 - 4, y0 - 4), P(x1 + 4, y1 + 4); y = D / 2 - .002
        for p, q in (((l, t), (r, t)), ((r, t), (r, b)), ((r, b), (l, b)), ((l, b), (l, t))): a.beam((p[0], y, p[1]), (q[0], y, q[1]), .005, .005, "Bakelite", .001, up=(0, 1, 0))
    for i in range(12): a.box((-.17 + i * .03, -.1, H - .001), (-.155 + i * .03, .05, H + .003), "MetalBlack", .001)
    return a


def receiver():
    a = Asset("receiver"); W, H, D = .37, .175, .29
    a.box((-W / 2, -D / 2, .012), (W / 2, D / 2 - .008, H), "MetalBlack", .006, seg=2); a.box((-W / 2 + .003, D / 2 - .01, .015), (W / 2 - .003, D / 2 - .001, H - .003), "MetalBlack", .003); w, h = .355, .1553; z1 = .168
    a.face_y(-w / 2, w / 2, z1 - h, z1, D / 2, "Equipment", atlas("rx"))
    for i in range(3): dialknob(a, w / 2 - (90 + i * 110) / 640 * w, D / 2, z1 - 190 / 280 * h, .014)
    for s in (-1, 1):
        for y in (-.1, .1): a.cyl((s * .15, y, 0), (s * .15, y, .014), .011, "Rubber", seg=10)
    a.tube([(-.15, -.12, H), (-.15, -.12, H + .04), (-.155, -.12, H + .32)], .002, "Steel", 6); return a


def amplifier():
    """Rack unit with speaker grille and meters: stands beside the sets."""
    a = Asset("amplifier"); W, H, D = .34, .42, .34; y = D / 2
    a.box((-W / 2, -D / 2, .02), (W / 2, y, H), "MetalGrey", .008, seg=2)
    for s in (-1, 1):
        for q in (-.12, .12): a.cyl((s * .13, q, 0), (s * .13, q, .022), .014, "Rubber", seg=10)
    a.lathe([(.1, 0), (.1, .008), (.09, .01), (.086, .004), (0, .003)], "MetalBlack", (0, y - .001, .28), 28, axis="y")
    for i in range(9): x = -.076 + i * .019; q = math.sqrt(max(0, .084 ** 2 - x * x)); a.beam((x, y + .006, .28 - q), (x, y + .006, .28 + q), .004, .004, "Steel", .001, up=(0, 1, 0))
    for s in (-1, 1): a.box((s * .025, y, .06), (s * .125, y + .006, .16), "Bakelite", .002); a.face_y(min(s * .03, s * .12), max(s * .03, s * .12), .065, .155, y + .0065, "Equipment", atlas("meter"))
    a.cyl((0, y, .075), (0, y + .008, .075), .006, "MetalRed", seg=10); a.cyl((0, y, .135), (0, y + .012, .135), .009, "Steel", seg=12); return a


def microphone():
    a = Asset("microphone"); a.lathe([(0, 0), (.062, 0), (.065, .006), (.06, .018), (.03, .03), (.014, .036), (.012, .05), (0, .05)], "MetalBlack", (0, 0, 0), 24); a.box((-.018, .028, .018), (.018, .056, .03), "MetalRed", .004)
    a.tube([(0, 0, .045), (0, 0, .13), (0, .008, .18), (0, .026, .215), (0, .05, .235)], .006, "Steel", 10); a.at((0, .05, .235), 0, 70)
    a.lathe([(0, -.03), (.012, -.03), (.016, -.012), (.02, 0), (.024, .012), (.026, .03), (.022, .046), (.012, .056), (0, .058)], "Steel", (0, 0, 0), 18); a.lathe([(.0265, .008), (.028, .012), (.0265, .016)], "MetalBlack", (0, 0, 0), 18); a.at()
    a.tube([(0, -.05, .01), (.02, -.09, .005), (.07, -.13, .004), (.06, -.2, .004)], .003, "Rubber", 6); return a


def headphones():
    a = Asset("headphones"); n = 10
    a.tube([(.075 * math.cos(math.pi * i / n), -.02 - .1 * math.sin(math.pi * i / n), .03) for i in range(n + 1)], .006, "LeatherBlack", 8, flat=1.6)
    for s in (-1, 1): a.lathe([(0, 0), (.03, 0), (.038, .008), (.036, .02), (.028, .026), (.026, .018), (0, .016)], "Bakelite", (s * .088, 0, .038), 18, axis=(-s, 0, 0))
    a.tube([(.09, .03, .02), (.13, .09, .004), (.08, .15, .003), (-.02, .13, .003)], .0028, "Rubber", 6); return a


def morse_key():
    a = Asset("morse_key"); a.box((-.045, -.07, 0), (.045, .07, .014), "WoodDark", .003); a.box((-.007, -.05, .03), (.007, .045, .037), "Brass", .002); a.cyl((-.02, -.01, .033), (.02, -.01, .033), .005, "Brass", seg=10); a.box((-.018, -.02, .014), (-.012, 0, .038), "Brass", .001); a.box((.012, -.02, .014), (.018, 0, .038), "Brass", .001)
    a.lathe([(0, 0), (.006, 0), (.006, .008), (.018, .012), (.018, .016), (0, .018)], "Bakelite", (0, .042, .036), 18); a.cyl((0, .03, .014), (0, .03, .03), .004, "Brass", seg=8); a.cyl((0, -.04, .014), (0, -.04, .044), .004, "Steel", seg=8); return a


def desk_lamp():
    a = Asset("desk_lamp"); G = "MetalGreen"; a.lathe([(0, 0), (.08, 0), (.083, .006), (.075, .018), (.02, .03), (.012, .045), (0, .045)], G, (0, 0, 0), 24)
    a.tube([(0, 0, .04), (0, -.02, .16), (0, -.015, .28), (0, .03, .37), (0, .1, .4), (0, .14, .385)], .007, "Brass", 10); a.at((0, .15, .37), 0, 22)
    a.lathe([(.016, .05), (.022, .035), (.03, .02), (.075, -.05), (.082, -.055), (.08, -.058), (.072, -.052), (.026, .015), (0, .03)], G, (0, 0, 0), 24); a.lathe([(0, -.045), (.018, -.038), (.026, -.02), (.02, 0), (.012, .016)], "Bulb", (0, 0, 0), 14); a.at(); return a


def filing_cabinets():
    a = Asset("filing_cabinets"); H, D = 1.35, .245
    for k in range(3):
        x0 = -.7 + k * .467; x1 = x0 + .463; m = ("MetalGreen", "MetalGrey", "MetalGreen")[k]; a.box((x0, -D, .02), (x1, D - .02, H), m, .005)
        for i in range(4):
            z0 = .06 + i * .32; a.box((x0 + .012, D - .022, z0), (x1 - .012, D, z0 + .31), m, .004); c = (x0 + x1) / 2
            a.box((c - .045, D - .001, z0 + .23), (c + .045, D + .003, z0 + .275), "Steel", .001); a.box((c - .038, D + .002, z0 + .236), (c + .038, D + .004, z0 + .269), "Paper", 0); a.box((c - .05, D - .001, z0 + .155), (c + .05, D + .022, z0 + .17), "Steel", .003); a.box((c - .05, D + .016, z0 + .155), (c + .05, D + .022, z0 + .19), "Steel", .002)
        a.cyl((x1 - .05, D - .02, H - .02), (x1 - .05, D + .004, H - .02), .008, "Steel", seg=10)
    return a


def card_index():
    a = Asset("card_index"); W, D, H = .325, .245, .6; a.box((-W, -D, 0), (W, D - .016, H), "WoodDark", .005)
    for r in range(4):
        for c in range(4): x0 = -W + .014 + c * .156; z0 = .02 + r * .143; a.box((x0, D - .018, z0), (x0 + .148, D, z0 + .135), "WoodHoney", .003); a.box((x0 + .045, D - .001, z0 + .075), (x0 + .103, D + .002, z0 + .105), "Brass", .001); a.box((x0 + .05, D + .001, z0 + .079), (x0 + .098, D + .003, z0 + .101), "Paper", 0); knob(a, x0 + .074, D, z0 + .04, .007)
    return a


def table_radio():
    a = Asset("table_radio"); a.box((-.2, -.1, .008), (.2, .095, .22), "WoodHoney", .016, seg=2); a.box((-.185, .09, .022), (.185, .1, .206), "Bakelite", .004)
    a.soft((-.17, .094, .034), (.03, .104, .194), "Linen", .004, .002, .001, 4)
    for i in range(6): a.box((-.17, .1, .05 + i * .026), (.03, .107, .054 + i * .026), "WoodDark", .001)
    a.lathe([(.056, 0), (.056, .006), (.05, .008)], "Brass", (.108, .099, .138), 24, axis="y"); a.face_y(.06, .156, .09, .186, .102, "Equipment", atlas("dial_small"))
    for x in (.075, .14): a.lathe([(0, 0), (.016, 0), (.014, .016), (0, .018)], "Brass", (x, .099, .052), 16, axis="y")
    for s in (-1, 1): a.box((s * .13, -.08, 0), (s * .17, .07, .01), "WoodDark", .002)
    return a


# ------------------------------------------------------------------ kitchen
def fridge():
    """Round-shouldered 1950s fridge, 0.67 x 0.70 x 1.55. FridgeDoor hinged on +x."""
    a = Asset("fridge"); E = "Enamel"; X, D, H = .335, .35, 1.55; n = 6
    def shell(x, y0, y1, z0, z1, r, m): a.prism([(-x, z0), (x, z0)] + [(x - r + r * math.cos(math.pi / 2 * i / n), z1 - r + r * math.sin(math.pi / 2 * i / n)) for i in range(n + 1)] + [(-x + r - r * math.sin(math.pi / 2 * i / n), z1 - r + r * math.cos(math.pi / 2 * i / n)) for i in range(n + 1)], 1, y0, y1, m, .008)
    y = D - .045
    for s in (-1, 1): a.box((s * X, -D, .06), (s * (X - .045), y, H - .09), E, .002, grain=2)
    a.prism([(-X, H - .1)] + [(-X + .1 - .1 * math.cos(math.pi / 2 * i / n), H - .1 + .1 * math.sin(math.pi / 2 * i / n)) for i in range(1, n + 1)] + [(X - .1 + .1 * math.sin(math.pi / 2 * i / n), H - .1 + .1 * math.cos(math.pi / 2 * i / n)) for i in range(n + 1)] + [(X - .045, H - .1), (X - .045, H - .07), (-X + .045, H - .07), (-X + .045, H - .1)], 1, -D, y, E, .003)
    a.box((-X, -D, .06), (X, -D + .04, H - .06), E, .002, grain=2); a.box((-X, -D, .06), (X, y, .12), E, .004); a.box((-X + .03, -D + .05, 0), (X - .03, y - .05, .07), "MetalBlack", .003)
    for z in (.45, .78, 1.11):  # wire shelves
        a.tube([(-X + .05, -D + .05, z), (X - .05, -D + .05, z), (X - .05, y - .03, z), (-X + .05, y - .03, z)], .004, "Steel", 6, closed=True)
        for i in range(13): x = -X + .08 + i * (2 * X - .16) / 12; a.tube([(x, -D + .05, z), (x, y - .03, z)], .002, "Steel", 5)
    a.box((-X + .06, -D + .06, H - .3), (X - .06, y - .1, H - .29), E, .003); a.box((-X + .06, y - .1, H - .3), (X - .06, y - .092, H - .12), E, .003); a.box((-X + .05, -D + .05, .125), (X - .05, y - .04, .3), "Glass", 0)
    p = a.part("FridgeDoor", (X, y, .02)); shell(X, y + .008, D + .02, .075, H, .1, E); a.box((-X + .03, y - .004, .11), (X - .03, y + .01, H - .08), "MetalWhite", .004)
    for z in (.32, .7, 1.05): a.box((-X + .06, y - .07, z), (X - .06, y - .004, z + .012), E, .003); a.box((-X + .06, y - .072, z), (X - .06, y - .066, z + .07), E, .002)
    a.tube([(-X + .06, D + .018, 1.08), (-X + .06, D + .06, 1.06), (-X + .06, D + .062, .9), (-X + .06, D + .05, .8), (-X + .06, D + .018, .78)], [.013, .011, .011, .011, .013], "Steel", 10); a.box((-X + .035, D + .016, .76), (-X + .085, D + .024, 1.1), "Steel", .006)
    a.box((-.08, D + .018, 1.32), (.08, D + .024, 1.36), "Steel", .003); a.box((-X + .02, D + .015, .2), (X - .02, D + .023, .212), "Steel", .002)
    for z in (.12, H - .16): a.cyl((X + .004, D - .02, z - .04), (X + .004, D - .02, z + .04), .012, "Steel", seg=10)
    return a


def kitchen():
    """Counter 1.1 x 0.6 x 0.9 with a sunk sink, tap, two-ring hob and wall cupboard. x mirrored: +x is east."""
    a = Asset("kitchen"); M = "PaintGreen"; X, Y0, Y1, T = .55, -.3, .3, .9
    sx0, sx1, sy0, sy1 = -.45, -.05, -.2, .24                       # sink hole
    a.box((-X, Y0, .08), (X, Y0 + .02, T - .04), M); a.box((-X, Y0, .08), (-X + .02, Y1 - .02, T - .04), M); a.box((X - .02, Y0, .08), (X, Y1 - .02, T - .04), M); a.box((-X, Y0, .08), (X, Y1 - .02, .1), M); a.box((-X + .03, Y0 + .02, 0), (X - .03, Y1 - .08, .08), "MetalBlack", .002)
    a.box((-X, Y1 - .03, T - .14), (X, Y1, T - .04), M, .003)
    for x0, x1 in ((-X + .01, -.005), (.005, X - .01)): panel_front(a, x0, x1, .1, T - .15, Y1 - .022, M); knob(a, (-.05 if x0 < 0 else .05), Y1, .62, .012, "Steel")
    for b, c in (((-X - .02, Y0, T - .04), (sx0, Y1 + .03, T)), ((sx1, Y0, T - .04), (X + .02, Y1 + .03, T)), ((sx0, Y0, T - .04), (sx1, sy0, T)), ((sx0, sy1, T - .04), (sx1, Y1 + .03, T))): a.box(b, c, "WoodPine", .003, grain=0)
    a.tube([(-X - .02, Y1 + .03, T - .02), (X + .02, Y1 + .03, T - .02)], .012, "Steel", 8)
    E = "Enamel"; d = .17   # basin: rolled rim, sloped walls, drain
    for p, q in (((sx0, sy0), (sx1, sy0)), ((sx1, sy0), (sx1, sy1)), ((sx1, sy1), (sx0, sy1)), ((sx0, sy1), (sx0, sy0))): a.tube([(*p, T + .003), (*q, T + .003)], .013, E, 8)
    i = .035; lo = [(sx0 + i, sy0 + i), (sx1 - i, sy0 + i), (sx1 - i, sy1 - i), (sx0 + i, sy1 - i)]; hi = [(sx0, sy0), (sx1, sy0), (sx1, sy1), (sx0, sy1)]
    for k in range(4): p, q, r, s = hi[k], hi[(k + 1) % 4], lo[(k + 1) % 4], lo[k]; a.quad([(*q, T), (*p, T), (*s, T - d), (*r, T - d)], E, (0, 0, .8, .35))
    a.quad([(*lo[0], T - d), (*lo[1], T - d), (*lo[2], T - d), (*lo[3], T - d)], E, (0, 0, .7, .7)); a.lathe([(.028, .001), (.028, .004), (.018, .002), (0, .001)], "Steel", ((sx0 + sx1) / 2, .02, T - d), 16)
    c = (sx0 + sx1) / 2; a.box((c - .1, Y0 + .035, T), (c + .1, Y0 + .085, T + .018), "Steel", .007); a.tube([(c, Y0 + .06, T + .015), (c, Y0 + .06, T + .2), (c, Y0 + .075, T + .235), (c, Y0 + .12, T + .245), (c, Y0 + .175, T + .23), (c, Y0 + .2, T + .2)], .011, "Steel", 10)
    a.cyl((c - .07, Y0 + .06, T + .018), (c - .07, Y0 + .06, T + .05), .012, "Steel"); [a.beam((c - .07 - .025 * u, Y0 + .06 - .025 * v, T + .056), (c - .07 + .025 * u, Y0 + .06 + .025 * v, T + .056), .009, .009, "Steel") for u, v in ((1, 0), (0, 1))]
    # enamel hob
    a.box((.04, Y0 + .12, T), (.51, Y1 - .05, T + .035), E, .01, seg=2)
    for x in (.16, .39):
        a.lathe([(.098, 0), (.098, .006), (.09, .008), (.086, .002), (0, .001)], "Steel", (x, 0, T + .035), 24)
        a.tube([((.018 + .01 * t) * math.cos(t * math.pi / 3) + x, (.018 + .01 * t) * math.sin(t * math.pi / 3), T + .044) for t in [q * .5 for q in range(13)]] , .006, "IronBlack", 6)
    # tiled splash, wall cupboard with things on top
    a.box((-X, Y0, T), (X, Y0 + .015, T + .45), "TileWall", .001, grain=0)
    B0, B1 = 1.45, 2.05; a.box((-X, Y0, B0), (X, Y0 + .3, B1), M, .003); a.box((-X - .02, Y0, B1), (X + .02, Y0 + .335, B1 + .025), M, .005)
    for x0, x1 in ((-X + .008, -.003), (.003, X - .008)): panel_front(a, x0, x1, B0 + .01, B1 - .01, Y0 + .3, M); knob(a, (-.04 if x0 < 0 else .04), Y0 + .322, B0 + .1, .012, "Steel")
    return a


def tapknob():
    a = Asset("tapknob"); a.cyl((0, 0, -.03), (0, 0, .002), .012, "Steel"); [a.beam((-.025 * u, -.025 * v, .008), (.025 * u, .025 * v, .008), .009, .009, "Steel") for u, v in ((1, 0), (0, 1))]; a.cyl((0, 0, .004), (0, 0, .015), .009, "MetalRed", seg=12); return a


def hobknob():
    a = Asset("hobknob"); dialknob(a, 0, 0, 0, .018); return a


def microwave():
    a = Asset("microwave"); X, D, H = .245, .27, .3; a.box((-X, -D, .015), (X, D - .02, H), "MetalGrey", .006); a.box((-X, D - .022, .015), (X, D, H), "Bakelite", .005); a.box((-X + .15, D - .002, .05), (X - .02, D + .004, H - .035), "Steel", .003); a.quad([(X - .035, D + .005, .065), (-X + .165, D + .005, .065), (-X + .165, D + .005, H - .05), (X - .035, D + .005, H - .05)], "ScreenDark")
    a.box((-X + .125, D, .06), (-X + .14, D + .025, H - .045), "Steel", .004); [dialknob(a, -X + .065, D, z, .02) for z in (.21, .13)]; a.box((-X + .035, D - .001, .04), (-X + .095, D + .006, .07), "Steel", .002); [a.cyl((sx * .2, sy * .2, 0), (sx * .2, sy * .2, .02), .012, "Rubber", seg=8) for sx in (-1, 1) for sy in (-1, 1)]; return a


def pot():
    a = Asset("pot"); a.lathe([(0, 0), (.088, 0), (.095, .008), (.095, .115), (.1, .12), (.098, .124), (.09, .118), (.088, .01), (0, .008)], "EnamelBlue", (0, 0, 0), 26); a.tube([(0, -.092, .1), (0, -.14, .108), (0, -.24, .112)], [.008, .008, .011], "Bakelite", 8); a.tube([(-.06, .05, .13), (.03, -.02, .06), (.04, -.03, .04)], .004, "WoodPine", 6); return a


def kettle():
    a = Asset("kettle"); a.lathe([(0, 0), (.09, 0), (.1, .01), (.098, .06), (.07, .11), (.045, .125), (.045, .13), (0, .135)], "EnamelBlue", (0, 0, 0), 24); a.lathe([(0, 0), (.006, 0), (.014, .012), (0, .022)], "Bakelite", (0, 0, .134), 12); a.tube([(.08, 0, .05), (.12, 0, .08), (.14, 0, .12)], [.02, .014, .01], "EnamelBlue", 10)
    n = 8; a.tube([(-.07 * math.cos(math.pi * i / n), 0, .1 + .11 * math.sin(math.pi * i / n)) for i in range(n + 1)], .006, "Steel", 8); return a


def glass():
    a = Asset("glass"); a.lathe([(0, 0), (.028, 0), (.03, .004), (.034, .1), (.0325, .1), (.029, .01), (0, .009)], "Glass", (0, 0, 0), 18); return a


def jug(): a = Asset("jug"); jug_at(a, (0, 0, 0)); return a


def glass_jug():
    """Glass water jug (surahi), half full."""
    a = Asset("glass_jug"); a.lathe([(0, 0), (.052, 0), (.066, .012), (.07, .05), (.058, .1), (.034, .15), (.032, .185), (.044, .215), (.042, .215), (.03, .185), (.032, .15), (.055, .1), (.066, .05), (.05, .014), (0, .012)], "Glass", (0, 0, 0), 22); a.lathe([(0, .013), (.05, .015), (.064, .05), (.058, .085), (0, .085)], "Glass", (0, 0, 0), 20)
    a.tube([(.036, 0, .19), (.08, 0, .185), (.095, 0, .14), (.08, 0, .09), (.062, 0, .08)], .006, "Glass", 8); return a


def mug(): a = Asset("mug"); mug_at(a, (0, 0, 0), "Enamel"); return a


def mug_red(): a = Asset("mug_red"); mug_at(a, (0, 0, 0), "MetalRed"); return a


def plate():
    a = Asset("plate"); a.lathe([(0, 0), (.055, 0), (.095, .013), (.1, .017), (.096, .0185), (.056, .006), (0, .005)], "Enamel", (0, 0, 0), 24); a.lathe([(.0985, .016), (.101, .0172), (.0985, .0188)], "EnamelBlue", (0, 0, 0), 24); return a


def bottle():
    a = Asset("bottle"); a.lathe([(0, 0), (.032, 0), (.036, .005), (.036, .14), (.03, .17), (.014, .2), (.013, .245), (.016, .247), (.016, .256), (0, .256)], "Avocado", (0, 0, 0), 18); a.label((0, 0, .04), .0365, .08, "Equipment", atlas("label_rye"), -75, 75); a.lathe([(.0165, .25), (.0165, .272), (0, .273)], "MetalBlack", (0, 0, 0), 12); return a


def cans():
    a = Asset("cans"); can_at(a, (-.05, 0, 0), "label_beans"); can_at(a, (.035, .025, 0), "label_soup"); can_at(a, (-.005, -.07, 0), "label_beans"); can_at(a, (-.012, -.03, .11), "label_soup"); return a


def alarm_clock():
    a = Asset("alarm_clock"); a.at((0, 0, .068), 0, -6); a.lathe([(0, -.026), (.045, -.026), (.055, -.018), (.056, .018), (.052, .024), (.049, .02), (0, .019)], "MetalRed", (0, 0, 0), 28, axis="y"); n = 24
    a.quad([(.048, .0195, -.048), (-.048, .0195, -.048), (-.048, .0195, .048), (.048, .0195, .048)], "Equipment", atlas("clock"))
    for ang, l, w in ((200, .026, .004), (95, .038, .003)): t = math.radians(ang); a.beam((0, .021, 0), (-l * math.sin(t), .021, l * math.cos(t)), w, .001, "MetalBlack", 0, up=(0, 1, 0))
    for s in (-1, 1): a.at((s * .03, 0, .125), 0, 0, s * 22); a.lathe([(.024, 0), (.022, .01), (.012, .018), (0, .02)], "Brass", (0, 0, 0), 16); a.at(); a.tube([(s * .028, 0, .11), (s * .03, 0, .126)], .003, "Steel", 6); a.tube([(s * .032, .004, .025), (s * .045, .008, 0)], [.004, .006], "Brass", 8)
    n = 8; a.tube([(.034 * math.cos(math.pi * i / n), 0, .138 + .024 * math.sin(math.pi * i / n)) for i in range(n + 1)], .0025, "Brass", 6); a.cyl((0, 0, .12), (0, 0, .146), .003, "Steel", seg=6); return a


# ------------------------------------------------------------------ bathroom
def toilet():
    a = Asset("toilet"); E = "Enamel"; a.lathe([(0, 0), (.13, 0), (.125, .03), (.1, .1), (.105, .2), (.15, .3), (.185, .36), (.19, .385), (.17, .388), (.13, .33), (.07, .22), (0, .2)], E, (0, .1, 0), 28, scale=(1, 1.25)); a.box((-.09, -.22, 0), (.09, .02, .34), E, .03, seg=2)
    n = 28; o = lambda r, s: [(r * math.cos(2 * math.pi * i / n), .1 + r * s * math.sin(2 * math.pi * i / n), .398) for i in range(n)]; a.tube(o(.16, 1.28), .02, "WoodDark", 8, closed=True, flat=.7)
    a.box((-.21, -.3, .4), (.21, -.12, .76), E, .02, seg=2); a.box((-.22, -.31, .76), (.22, -.11, .785), E, .008, seg=2); a.tube([(.15, -.12, .69), (.15, -.09, .69), (.09, -.085, .685)], .007, "Steel", 8)
    a.at((0, -.135, .405), 0, 82); a.lathe([(0, 0), (.185, 0), (.19, .008), (.185, .016), (0, .018)], "WoodDark", (0, .225, 0), 28, scale=(1, 1.2)); a.at(); a.tube([(-.17, -.25, .4), (-.2, -.27, .2), (-.2, -.31, .15)], .007, "Copper", 8); return a


def basin():
    a = Asset("basin"); E = "Enamel"; T = .82
    a.lathe([(0, 0), (.13, 0), (.125, .03), (.08, .09), (.07, .4), (.085, .6), (.12, .68)], E, (0, -.04, 0), 22, scale=(1, .85)); a.lathe([(.1, T - .2), (.2, T - .13), (.27, T - .02), (.28, T), (.262, T + .006), (.22, T - .01), (.14, T - .11), (.02, T - .13), (0, T - .13)], E, (0, 0, 0), 30, scale=(1, .8)); a.box((-.28, -.24, T - .06), (.28, -.13, T + .008), E, .02, seg=2); a.box((-.28, -.24, T), (.28, -.215, T + .07), E, .01, seg=2)
    for s in (-1, 1): a.cyl((s * .11, -.18, T), (s * .11, -.18, T + .045), .011, "Steel"); [a.beam((s * .11 - .022 * u, -.18 - .022 * v, T + .05), (s * .11 + .022 * u, -.18 + .022 * v, T + .05), .008, .008, "Steel") for u, v in ((1, 0), (0, 1))]; a.tube([(s * .11, -.18, T + .02), (s * .11, -.13, T + .035), (s * .11, -.1, T + .022)], .007, "Steel", 8)
    a.box((.14, -.2, T + .008), (.2, -.155, T + .028), "Bone", .009, seg=2); a.lathe([(.016, .001), (.016, .004), (0, .002)], "Steel", (0, 0, T - .13), 12); return a


def mirror_cabinet():
    a = Asset("mirror_cabinet"); a.box((-.25, 0, 0), (.25, .11, .6), "MetalWhite", .005); a.box((-.25, .11, 0), (.25, .125, .6), "Steel", .005); a.quad([(.235, .1255, .015), (-.235, .1255, .015), (-.235, .1255, .585), (.235, .1255, .585)], "ScreenDark"); a.box((-.24, .125, .27), (-.228, .14, .33), "Steel", .003); return a


def bathtub():
    a = Asset("bathtub"); E = "Enamel"; L, W = .8, .35; n = 32
    def ring(l, w, z, p=.62): return [(l * math.copysign(abs(math.cos(t)) ** p, math.cos(t)), w * math.copysign(abs(math.sin(t)) ** p, math.sin(t)), z) for t in [2 * math.pi * (i + .5) / n for i in range(n)]]
    prof = [(.62, .2, .14), (.7, .28, .17), (.745, .315, .3), (.76, .325, .55), (.8, .35, .575), (.795, .347, .6), (.765, .325, .6), (.735, .3, .55), (.71, .28, .3), (.65, .23, .2), (.5, .12, .185)]
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); R = [[bm.verts.new(q) for q in ring(*p)] for p in prof]; run = 0
    for k in range(len(R) - 1):
        d = (R[k][0].co - R[k + 1][0].co).length
        for i in range(n):
            j = (i + 1) % n; f = bm.faces.new((R[k][i], R[k][j], R[k + 1][j], R[k + 1][i]))
            for l, q in zip(f.loops, ((i, 0), (i + 1, 0), (i + 1, 1), (i, 1))): l[uv].uv = (q[0] / n * 8, (run + d * q[1]) / .5)
        run += d
    f = bm.faces.new(R[-1]); 
    for l in f.loops: l[uv].uv = (l.vert.co.x * 2, l.vert.co.y * 2)
    f = bm.faces.new(R[0][::-1])
    for l in f.loops: l[uv].uv = (l.vert.co.x * 2, l.vert.co.y * 2)
    bm.normal_update(); a._commit(bm, E)
    for sx in (-1, 1):
        for sy in (-1, 1): a.tube([(sx * .55, sy * .2, .17), (sx * .6, sy * .27, .12), (sx * .59, sy * .27, .06), (sx * .62, sy * .3, .015)], [.03, .026, .016, .024], "CastIron", 8)
    a.tube([(-.86, .08, 0), (-.86, .08, .66), (-.78, .08, .68), (-.72, .08, .66)], .011, "Copper", 8); a.tube([(-.86, -.08, 0), (-.86, -.08, .66), (-.78, -.08, .68), (-.72, -.08, .66)], .011, "Copper", 8)
    for s in (-1, 1): [a.beam((-.86 - .025 * u, s * .08 - .025 * v, .7), (-.86 + .025 * u, s * .08 + .025 * v, .7), .009, .009, "Steel") for u, v in ((1, 0), (0, 1))]
    a.lathe([(.022, .001), (.022, .004), (0, .002)], "Steel", (-.45, 0, .185), 14); a.tube([(-.45, 0, .189), (-.6, .05, .2), (-.74, .02, .58)], .002, "Steel", 5); return a


def towel_rail():
    a = Asset("towel_rail"); [a.tube([(s * .3, 0, 0), (s * .3, .07, 0)], .009, "Steel", 8) for s in (-1, 1)]; a.tube([(-.32, .07, 0), (.32, .07, 0)], .008, "Steel", 8)
    a.soft((-.2, .055, -.5), (.12, .09, .015), "Linen", .016, .006, .012, 9); a.box((-.2005, .054, -.44), (.1205, .0915, -.41), "TweedGreen", .004); return a


def toilet_paper():
    a = Asset("toilet_paper"); a.box((-.07, 0, -.01), (.07, .008, .03), "Steel", .003); [a.tube([(s * .068, .004, .01), (s * .068, .06, .01)], .004, "Steel", 6) for s in (-1, 1)]; a.lathe([(.018, -.055), (.05, -.055), (.05, .055), (.018, .055), (.018, -.055)], "Paper", (0, .06, .01), 20, axis="x"); a.box((-.055, .108, -.1), (.055, .11, .01), "Paper", 0); return a


# ------------------------------------------------------------------ sitting room
def television():
    """CRT set in a walnut case on splayed legs' low cabinet."""
    a = Asset("television"); a.box((-.45, -.2, .1), (.45, .2, .45), "WoodVarnish", .006); [a.lathe([(0, 0), (.013, 0), (.02, .1), (0, .1)], "WoodDark", (sx * .4, sy * .15, 0), 10) for sx in (-1, 1) for sy in (-1, 1)]
    for x0, x1 in ((-.44, -.005), (.005, .44)): panel_front(a, x0, x1, .11, .44, .198, "WoodVarnish", .016, .035)
    z = .45; a.box((-.33, -.2, z + .01), (.33, .16, z + .5), "WoodDark", .014, seg=2); a.box((-.27, -.27, z + .06), (.27, -.19, z + .42), "Bakelite", .03, seg=2); a.box((-.325, .155, z + .015), (.325, .175, z + .495), "Bakelite", .008)
    n = 8; x0, x1, z0, z1 = -.14, .31, z + .05, z + .46   # bulged tube
    P = lambda i, j: (x1 + (x0 - x1) * i / n, .177 + .028 * (1 - (2 * i / n - 1) ** 2) * .5 + .028 * (1 - (2 * j / n - 1) ** 2) * .5, z0 + (z1 - z0) * j / n)
    for i in range(n):
        for j in range(n): a.quad([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)], "ScreenDark", (i / n, j / n, (i + 1) / n, (j + 1) / n))
    for p, q in (((x0, z0), (x1, z0)), ((x1, z0), (x1, z1)), ((x1, z1), (x0, z1)), ((x0, z1), (x0, z0))): a.tube([(p[0], .18, p[1]), (q[0], .18, q[1])], .009, "Steel", 8)
    [dialknob(a, -.235, .174, z + h, .032, h=.022) for h in (.4, .3)]; [dialknob(a, -.265 + i * .03, .174, z + .22, .008) for i in range(3)]
    for i in range(7): a.box((-.29, .173, z + .06 + i * .018), (-.18, .178, z + .068 + i * .018), "Steel", .001)
    for s in (-1, 1): a.tube([(0, -.05, z + .51), (s * .22, -.08, z + .95)], .003, "Steel", 6)
    a.lathe([(0, 0), (.04, 0), (.035, .02), (0, .03)], "Bakelite", (0, -.05, z + .5), 16); return a


def floor_lamp():
    a = Asset("floor_lamp"); a.lathe([(0, 0), (.14, 0), (.145, .01), (.12, .025), (.03, .04), (.015, .06), (0, .06)], "Brass", (0, 0, 0), 26); a.lathe([(.012, .05), (.012, .5), (.022, .52), (.026, .55), (.022, .58), (.012, .6), (.012, 1.42)], "WoodDark", (0, 0, 0), 12); a.lathe([(.21, 1.2), (.14, 1.52)], "Linen", (0, 0, 0), 28); a.lathe([(.138, 1.52), (.208, 1.2)], "Linen", (0, 0, 0), 28)
    a.lathe([(.21, 1.196), (.214, 1.2), (.21, 1.21)], "Curtain", (0, 0, 0), 28); a.lathe([(.14, 1.512), (.143, 1.52), (.138, 1.524)], "Curtain", (0, 0, 0), 28); a.lathe([(0, 1.4), (.03, 1.38), (.034, 1.35), (.015, 1.31), (0, 1.305)][::-1], "Bulb", (0, 0, 0), 14); [a.tube([(0, 0, 1.49), (.142 * math.cos(q), .142 * math.sin(q), 1.51)], .002, "Brass", 5) for q in (0, 2.1, 4.2)]; a.cyl((0, 0, 1.4), (0, 0, 1.5), .006, "Brass"); return a


def record_player():
    a = Asset("record_player"); a.box((-.22, -.18, .01), (.22, .18, .13), "WoodVarnish", .006); a.box((-.215, -.175, .128), (.215, .175, .136), "MetalGrey", .002); a.lathe([(0, 0), (.15, 0), (.15, .01), (0, .012)], "Rubber", (.04, 0, .136), 32)
    a.lathe([(.145, .012), (.145, .015), (.05, .0155), (.05, .012)], "Bakelite", (.04, 0, .136), 32); a.lathe([(.05, .0152), (0, .0157)], "MetalRed", (.04, 0, .136), 20); a.cyl((.04, 0, .15), (.04, 0, .162), .003, "Steel", seg=6)
    a.tube([(-.165, -.12, .15), (-.165, -.1, .165), (-.15, .04, .163), (-.09, .085, .158)], .005, "Steel", 8); a.lathe([(0, 0), (.022, 0), (.02, .02), (0, .022)], "Steel", (-.165, -.12, .136), 14); [dialknob(a, -.19 + i * .045, .18, .07, .011) for i in range(3)]
    a.at((0, -.18, .136), 0, 78); a.box((-.22, 0, 0), (.22, .35, .05), "WoodVarnish", .006); a.at(); return a


def antlers():
    """Mounted moose rack: palmate antlers on a shield. Wall plane y=0."""
    a = Asset("antlers"); n = 14; a.prism([(.15 * math.sin(2 * math.pi * i / n), .2 * math.cos(2 * math.pi * i / n) * (1.1 if math.cos(2 * math.pi * i / n) < 0 else .9)) for i in range(n)], 1, 0, .028, "WoodDark", .008); a.soft((-.07, .02, -.06), (.07, .1, .08), "Fur", .035, .01, .01, 5)
    for s in (-1, 1):
        a.tube([(s * .04, .07, .04), (s * .14, .11, .05), (s * .24, .15, .1)], [.026, .024, .03], "Bone", 9); rim = [(.22, .06), (.34, .0), (.5, .02), (.62, .12), (.68, .27), (.64, .42), (.52, .5), (.4, .46), (.3, .34), (.23, .2)]
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); f = lambda x, z: .15 + .3 * (x - .22) ** 1.3 + .12 * abs(z - .22)
        for off, flip in ((.008, False), (-.008, True)):
            c = bm.verts.new((s * .44, f(.44, .22) - .03 + off * 1.6, .22)); vs = [bm.verts.new((s * x, f(x, z) + off * .5, z)) for x, z in rim]
            for i in range(len(vs)):
                t = (c, vs[i], vs[(i + 1) % len(vs)]); q = bm.faces.new(t if (s > 0) == flip else t[::-1])
                for l in q.loops: l[uv].uv = (l.vert.co.x, l.vert.co.z)
        a._commit(bm, "Bone")
        for (x, z), (dx, dz), l in (((.34, .0), (-.1, -1), .13), ((.5, .02), (.35, -1), .14), ((.62, .12), (1, -.3), .15), ((.68, .27), (1, .25), .16), ((.64, .42), (.8, .75), .17), ((.52, .5), (.25, 1), .16), ((.4, .46), (-.3, 1), .13)):
            y = f(x, z); k = math.hypot(dx, dz); a.tube([(s * (x - dx / k * .05), y, z - dz / k * .05), (s * (x + dx / k * l * .5), y + .025, z + dz / k * l * .5), (s * (x + dx / k * l), y + .07, z + dz / k * l)], [.02, .014, .003], "Bone", 7)
    return a


def snowshoes():
    a = Asset("snowshoes")
    for s in (-1, 1):
        a.at((0, .02 + .025 * (s > 0), 0), 0, 0, s * 24); n = 22; o = [(.13 * math.sin(t) * (1 if math.cos(t) > 0 else (1 + math.cos(t)) ** .55 + .06), 0, .22 + (.26 if math.cos(t) > 0 else .62) * math.cos(t)) for t in [2 * math.pi * i / n for i in range(n)]]; a.tube(o, .011, "WoodHoney", 7, closed=True)
        for z, w in ((.34, .11), (.05, .122)): a.box((-w, -.008, z), (w, .008, z + .022), "WoodHoney", .003)
        for i in range(13):
            z = -.2 + i * .05; w = .02 + .105 * min(1, max(0, (z + .3) / .35)); a.tube([(-w, 0, z), (w, 0, z + .05)], .0022, "Leather", 4); a.tube([(w, 0, z), (-w, 0, z + .05)], .0022, "Leather", 4)
        a.box((-.05, -.012, .12), (.05, .012, .16), "Leather", .004)
    a.at(); return a


def picture(name, w, h, frame="WoodDark", fw=.05, gilt=True):
    a = Asset("picture_" + name); X, Z = w / 2, h / 2; a.box((-X - .005, 0, -Z - .005), (X + .005, .012, Z + .005), "WoodPine", .001); a.face_y(-X, X, -Z, Z, .0125, "Pictures", atlas(name))
    prof = [(0, .012), (0, .03), (.012, .036), (fw * .6, .026), (fw - .008, .034), (fw, .03), (fw, 0)]
    for (p, q, u) in (((-X, -Z), (X, -Z), (0, -1)), ((X, -Z), (X, Z), (1, 0)), ((X, Z), (-X, Z), (0, 1)), ((-X, Z), (-X, -Z), (-1, 0))):   # mitred moulding
        t = ((q[0] - p[0]) / math.hypot(q[0] - p[0], q[1] - p[1]), (q[1] - p[1]) / math.hypot(q[0] - p[0], q[1] - p[1])); L = math.hypot(q[0] - p[0], q[1] - p[1]); bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); A = []; B = []
        for d, y in prof: A.append(bm.verts.new((p[0] + u[0] * d - t[0] * d, y, p[1] + u[1] * d - t[1] * d))); B.append(bm.verts.new((q[0] + u[0] * d + t[0] * d, y, q[1] + u[1] * d + t[1] * d)))
        o = a.rng.random(); fs = []
        for i in range(len(prof) - 1):
            f = bm.faces.new((A[i], B[i], B[i + 1], A[i + 1])); f.material_index = 1 if gilt and i in (0, 1) else 0
            for l, k in zip(f.loops, ((0, i), (L, i), (L, i + 1), (0, i + 1))): l[uv].uv = (k[0] + o, k[1] * .02 + o)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
        if sum(f.normal.y for f in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        a._commit(bm, frame, mats=[frame, "Brass"])
    return a


def wall_paper_item(name, w, h):
    a = Asset(name); a.quad([(w / 2, .003, -h / 2), (-w / 2, .003, -h / 2), (-w / 2, .003, h / 2), (w / 2, .003, h / 2)], "Pictures", atlas(name)); a.box((-w / 2, 0, h / 2 - .012), (w / 2, .006, h / 2 + .004), "Steel", .001) if name == "calendar" else [a.cyl((x, 0, z), (x, .006, z), .005, "Brass", seg=8) for x in (-w / 2 + .012, w / 2 - .012) for z in (h / 2 - .012, -h / 2 + .012)]; return a


# ------------------------------------------------------------------ lamps, cloth, hall
def pendant():
    """Enamel factory shade on a cord; origin at the ceiling, bulb 0.52 below."""
    a = Asset("pendant"); a.lathe([(0, 0), (.05, 0), (.05, -.012), (.02, -.035), (0, -.035)][::-1], "Bakelite", (0, 0, 0), 20); a.tube([(0, 0, -.03), (0, 0, -.36)], .004, "Rubber", 6); a.lathe([(.012, -.35), (.022, -.36), (.024, -.41), (.034, -.42)][::-1], "Brass", (0, 0, 0), 16)
    a.lathe([(.03, -.415), (.045, -.42), (.07, -.455), (.17, -.49), (.2, -.51), (.202, -.518)][::-1], "MetalGreen", (0, 0, 0), 32); a.lathe([(.202, -.518), (.198, -.518), (.168, -.495), (.066, -.46), (.02, -.43)][::-1], "Enamel", (0, 0, 0), 32); a.part("Bulb"); a.lathe([(0, -.535), (.018, -.53), (.03, -.51), (.028, -.49), (.014, -.455), (.013, -.43)], "Bulb", (0, 0, 0), 16); return a


def bulkhead():
    """Caged basement bulkhead light; origin on the ceiling."""
    a = Asset("bulkhead"); a.lathe([(0, 0), (.1, 0), (.1, -.03), (.085, -.045), (.07, -.045)][::-1], "CastIron", (0, 0, 0), 24); a.part("Bulb"); a.lathe([(0, -.135), (.045, -.125), (.066, -.09), (.068, -.04)], "Bulb", (0, 0, 0), 20); a.part("Main"); n = 6
    for k in range(4): t = k * math.pi / 4; a.tube([(.08 * math.cos(math.pi * i / n) * math.cos(t), .08 * math.cos(math.pi * i / n) * math.sin(t), -.05 - .1 * math.sin(math.pi * i / n)) for i in range(n + 1)], .003, "Steel", 6)
    a.tube([(.079 * math.cos(2 * math.pi * i / 20), .079 * math.sin(2 * math.pi * i / 20), -.08) for i in range(20)], .003, "Steel", 6, closed=True); return a


def porch_lamp():
    a = Asset("porch_lamp"); a.box((-.05, 0, -.07), (.05, .02, .07), "CastIron", .006); a.tube([(0, .01, .03), (0, .12, .09), (0, .2, .06), (0, .2, .02)], .009, "CastIron", 8); a.lathe([(.02, .03), (.05, .02), (.15, -.04), (.152, -.05)][::-1], "MetalGreen", (0, .2, 0), 26); a.lathe([(.15, -.05), (.05, .014), (.02, .02)][::-1], "Enamel", (0, .2, 0), 26); a.lathe([(0, -.08), (.025, -.07), (.032, -.045), (.016, .0)], "Bulb", (0, .2, 0), 14); return a


def curtain(name="curtains", w=1.2, h=1.35, mat="Curtain"):
    """Pair of heavy curtains drawn back beside a window w wide; origin: window head centre on the wall."""
    a = Asset(name); a.tube([(-w / 2 - .22, .07, .1), (w / 2 + .22, .07, .1)], .011, "Brass", 8)
    for s in (-1, 1):
        a.lathe([(0, 0), (.012, 0), (.022, .018), (.012, .038), (0, .04)], "Brass", (s * (w / 2 + .22), .07, .1), 12, axis=(s, 0, 0)); a.tube([(s * (w / 2 + .17), 0, .1), (s * (w / 2 + .17), .07, .1)], .006, "Brass", 6)
        bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); nx, nz = 40, 8; g = []; ph = a.rng.uniform(0, 6)
        for j in range(nz + 1):
            t = j / nz; z = .085 - t * h; row = []; pinch = 1 - .3 * math.exp(-((t - .62) / .16) ** 2)
            for i in range(nx + 1): u = i / nx; x = w / 2 + .19 - u * .27 * pinch; row.append(bm.verts.new((s * x, .07 + .028 * (.6 + .4 * t) * math.sin(u * 7 * 2 * math.pi + ph + .5 * math.sin(t * 3)) + .008 * math.sin(u * 23 + t * 5), z)))
            g.append(row)
        for j in range(nz):
            for i in range(nx):
                f = bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
                for l, k in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))): l[uv].uv = (k[0] / nx * 1.6, -k[1] / nz * h / .5)
        dup = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:]); bmesh.ops.reverse_faces(bm, faces=[q for q in dup["geom"] if isinstance(q, bmesh.types.BMFace)]); a._commit(bm, mat)
    return a


def rug(name, L, W, mat="Rug", rep=1):
    a = Asset(name); n = max(1, rep)
    for i in range(n): x0 = -L / 2 + L * i / n; a.quad([(x0, -W / 2, .008), (x0 + L / n, -W / 2, .008), (x0 + L / n, W / 2, .008), (x0, W / 2, .008)], mat, (0, 0, 1, 1))
    for s in (-1, 1): a.quad([(-L / 2, s * W / 2, .008), (L / 2, s * W / 2, .008), (L / 2, s * (W / 2 + .01), 0), (-L / 2, s * (W / 2 + .01), 0)][:: -s], mat, (0, .01, n, .02))
    k = int(W / .022)
    for s in (-1, 1):
        for i in range(k): y = -W / 2 + (i + .5) * W / k; e = a.rng.uniform(-.012, .012); q = [(s * L / 2, y - .006, .008), (s * L / 2, y + .006, .008), (s * (L / 2 + .06), y + .004 + e, .002), (s * (L / 2 + .06), y - .004 + e, .002)]; a.quad(q[:: s], "Linen", (0, 0, .03, .15))
    return a


def coat_rack():
    """Hook board with coats, hats and a pack. Wall plane y=0, origin at the board's height."""
    a = Asset("coat_rack"); a.box((-.6, 0, -.06), (.6, .022, .06), "WoodDark", .006); a.box((-.6, 0, .06), (.6, .2, .08), "WoodDark", .005)
    for i in range(6): x = -.5 + i * .2; a.tube([(x, .02, .01), (x, .06, .0), (x, .075, .03)], .006, "Brass", 7); a.tube([(x, .02, -.02), (x, .045, -.045), (x, .055, -.03)], .005, "Brass", 6)
    def coat(x, m, l, w):
        # two fronts that overlap, a back, a yoke for the shoulders, sleeves hanging by the sides
        a.soft((x - w * .5, .035, -l), (x + w * .5, .12, -.03), m, .04, .02, .022, 7)
        for s in (-1, 1):
            a.at((x + s * w * .235, .13, -.05), s * -9, 0, s * 2); a.soft((-w * .27, -.03, -l + .055), (w * .27, .035, .02), m, .028, .014, .03, 8)      # front
            a.at((x + s * w * .5, .105, -.075), 0, 0, s * -5); a.soft((-.05, -.055, -.56), (.05, .055, .03), m, .048, .012, .03, 6); a.soft((-.054, -.059, -.565), (.054, .059, -.49), m, .045, .004, .02, 3)      # sleeve, cuff
            a.at((x + s * w * .25, .175, -l * .62), s * -9, 0, 0); a.soft((-.062, -.012, -.022), (.062, .012, .03), m, .01, .003, .01, 2)      # pocket flap
            a.at((x + s * .052, .165, -.075), s * -14, 0, s * 24); a.soft((-.036, -.014, -.085), (.036, .014, .07), m, .013, .005, .01, 3)     # lapel
        a.at(); a.soft((x - .095, .05, -.055), (x + .095, .15, .03), m, .045, .01, .012, 5)      # collar on the hook
        for k in range(4): a.lathe([(0, 0), (.012, 0), (.013, .003), (.009, .005), (0, .004)], "Leather", (x + .008, .184, -.2 - k * l * .15), 10, axis="y")
    coat(-.38, "Plaid", .8, .4); coat(.12, "CoatBrown", .98, .42); a.soft((.36, .03, -.5), (.6, .22, -.06), "Canvas", .06, .02, .014, 8); a.soft((.38, .2, -.4), (.58, .27, -.2), "Canvas", .03, .012, .01, 6); a.box((.4, .215, -.24), (.42, .285, -.05), "Leather", .003); a.box((.54, .215, -.24), (.56, .285, -.05), "Leather", .003)
    a.lathe([(0, .1), (.08, .1), (.09, .085), (.085, .03), (.13, .012), (.135, 0), (0, 0)][::-1], "CoatBrown", (-.35, .1, .08), 20); a.lathe([(0, .155), (.03, .152), (.062, .135), (.082, .1), (.09, .055), (.092, .052), (.1, .048), (.102, .02), (.098, 0), (0, 0)][::-1], "Tweed", (.16, .11, .08), 22); return a   # knitted cap


def boots():
    a = Asset("boots")
    for x, r in ((-.09, 6), (.09, -10)):
        a.at((x, 0, 0), r); a.box((-.045, -.13, 0), (.045, .15, .022), "Rubber", .008, seg=2); a.soft((-.045, -.12, .015), (.045, .145, .1), "Rubber", .04, .01, .004, 7); a.soft((-.05, -.13, .06), (.05, -.01, .29), "Leather", .035, .008, .008, 7); a.lathe([(.05, 0), (.056, .02), (.05, .035)], "Fur", (0, -.07, .275), 12); [a.tube([(-.035, -.012, .12 + i * .03), (.035, -.012, .126 + i * .03)], .003, "Linen", 5) for i in range(5)]
    a.at(); return a


def shovel():
    a = Asset("shovel"); a.tube([(0, 0, .3), (0, .015, 1.15)], .016, "WoodPine", 10); a.box((-.055, .005, 1.14), (.055, .03, 1.17), "WoodPine", .008); a.prism([(-.18, .02), (.18, .02), (.175, .36), (.05, .4), (-.05, .4), (-.175, .36)], 1, -.012, -.004, "MetalRed", .002); a.box((-.02, -.012, .3), (.02, .012, .46), "MetalRed", .004); [a.box((s * .18, -.012, .02), (s * .172, .03, .36), "MetalRed", .002) for s in (-1, 1)]; return a


def extinguisher():
    a = Asset("extinguisher"); a.lathe([(0, 0), (.06, 0), (.068, .008), (.068, .36), (.05, .41), (.022, .43), (.022, .45), (0, .45)], "MetalRed", (0, .08, 0), 22); a.label((0, .08, .12), .0686, .13, "Equipment", atlas("exting"), -60, 60); a.box((-.012, .03, .45), (.012, .14, .465), "Steel", .003); a.box((-.01, .03, .485), (.01, .15, .495), "Steel", .003); a.tube([(0, .05, .455), (.05, .03, .44), (.08, .05, .3), (.075, .07, .18)], .008, "Rubber", 8); a.box((-.05, 0, .1), (.05, .02, .35), "Steel", .003); return a


# ------------------------------------------------------------------ basement
def storage_shelf():
    """2.5 x 0.45 x 1.9 timber racking, stocked for a long winter."""
    a = Asset("storage_shelf"); X, D, H = 1.25, .225, 1.9
    for x in (-X, -.02, X - .045):
        for y in (-D, D - .045): a.box((x, y, 0), (x + .045, y + .045, H), "WoodPine", .003)
        [a.box((x + .008, -D, z - .06), (x + .034, D, z), "WoodPine", .002) for z in (.14, .62, 1.1, 1.58)]
    r = a.rng
    for z in (.14, .62, 1.1, 1.58): [a.box((-X - .01, -D + i * .152, z), (X + .01, -D + i * .152 + .146, z + .022), "WoodPine", .002) for i in range(3)]
    for z in (.162, .642, 1.122, 1.602):
        x = -X + .08
        while x < X - .2:
            k = r.random(); big = z < .3
            if k < .3 or big and k < .6:
                w = r.uniform(.24, .36); h = r.uniform(.2, .3); m = r.choice(("WoodPine", "Paper", "MetalGrey", "MetalGreen")); a.at((x + w / 2, r.uniform(-.02, .02), z), r.uniform(-5, 5)); a.box((-w / 2, -.16, 0), (w / 2, .16, h), m, .005)
                if m == "WoodPine": [a.box((-w / 2 - .004, -.164, q), (w / 2 + .004, .164, q + .035), "WoodPine", .002) for q in (.01, h - .045)]
                if m == "Paper": a.box((-.03, -.161, h - .001), (.03, .161, h + .002), "Linen", 0)
                a.at(); x += w + .05
            elif k < .62: [can_at(a, (x + .04 + (i % 3) * .085, .12 - (i // 3) * .1, z), r.choice(("label_beans", "label_soup"))) for i in range(r.choice((3, 5, 6)))]; x += .3
            elif k < .86: [jar_at(a, (x + .05 + (i % 3) * .1, .11 - (i // 3) * .11, z), r.choice(("MetalRed", "Avocado", "WoodHoney", "CoatBrown"))) for i in range(r.choice((3, 4, 6)))]; x += .34
            else: a.lathe([(0, 0), (.1, 0), (.105, .01), (.105, .24), (.1, .25), (0, .25)], "Galvanized", (x + .12, 0, z), 20); a.tube([(x + .02, 0, z + .23), (x + .12, .02, z + .33), (x + .22, 0, z + .23)], .004, "Steel", 6); x += .3
    return a


def workbench():
    """1.5 x 0.55 x 0.85 bench with vice, pegboard and tools; back (-y) to the wall."""
    a = Asset("workbench"); X, D, H = .75, .275, .85
    for i in range(3): a.box((-X, -D + i * .184, H - .05), (X, -D + i * .184 + .18, H), "WoodPine", .004)
    for sx in (-1, 1):
        for sy in (-1, 1): a.box((sx * (X - .05), sy * (D - .03), 0), (sx * (X - .14), sy * (D - .12), H - .05), "WoodPine", .004)
        a.box((sx * (X - .06), -D + .05, .18), (sx * (X - .1), D - .05, .26), "WoodPine", .003, grain=1)
    a.box((-X + .06, -D + .06, .26), (X - .06, D - .08, .28), "WoodPine", .003); a.box((-X + .05, D - .05, H - .14), (X - .05, D - .025, H - .05), "WoodPine", .003)
    a.box((-.6, -.1, .28), (-.2, .15, .5), "MetalGreen", .01); a.soft((.0, -.12, .27), (.35, .14, .52), "Canvas", .08, .03, .02, 7)
    x = .5; a.box((x - .06, D - .12, H), (x + .06, D + .0, H + .06), "CastIron", .008); a.box((x - .07, D - .03, H + .04), (x + .07, D + .0, H + .13), "CastIron", .008); a.box((x - .07, D + .035, H + .04), (x + .07, D + .065, H + .13), "CastIron", .008); a.cyl((x, D - .06, H + .055), (x, D + .13, H + .055), .013, "Steel"); a.cyl((x - .08, D + .12, H + .055), (x + .08, D + .12, H + .055), .006, "Steel")
    a.box((-X, -D, 1.05), (X, -D + .015, 1.75), "WoodPine", .002, grain=0); y = -D + .015
    for i, x in enumerate((-.62, -.5, -.38)): a.tube([(x, y + .012, 1.2), (x, y + .012, 1.45)], [.012, .012], ("MetalRed", "WoodHoney", "MetalYellow")[i], 8); a.tube([(x, y + .012, 1.45), (x, y + .012, 1.62)], .004, "Steel", 6)
    a.tube([(-.2, y + .015, 1.2), (-.2, y + .015, 1.52)], .013, "WoodHoney", 8); a.box((-.27, y + .002, 1.5), (-.13, y + .03, 1.54), "Steel", .005)
    a.prism([(.0, 1.52), (.5, 1.6), (.5, 1.66), (.0, 1.68)], 1, y + .004, y + .007, "Steel", 0); a.box((-.09, y + .001, 1.52), (.03, y + .02, 1.68), "WoodHoney", .01)
    for i in range(4): x = .1 + i * .11; a.tube([(x, y + .008, 1.18), (x, y + .008, 1.18 + .24 - i * .03)], .006, "Steel", 6); a.lathe([(.008, -.006), (.018, -.006), (.018, .006), (.008, .006), (.008, -.006)], "Steel", (x, y + .008, 1.18), 12, axis="y"); a.lathe([(.008, -.006), (.018, -.006), (.018, .006), (.008, .006), (.008, -.006)], "Steel", (x, y + .008, 1.42 - i * .03), 12, axis="y")
    a.lathe([(.1, 0), (.12, .012), (.12, .03), (.1, .042), (.1, 0)], "Rubber", (.62, y + .003, 1.3), 24, axis="y"); [can_at(a, (q, -.17, H), "label_soup") for q in (-.1, .0)]; a.lathe([(0, 0), (.05, 0), (.05, .13), (.02, .16), (.008, .24), (0, .24)], "MetalYellow", (-.3, -.16, H), 16); return a


def barrel(name, m):
    a = Asset(name); a.lathe([(0, .012), (.27, .012), (.272, 0), (.285, 0), (.288, .012), (.282, .03), (.282, .28), (.291, .29), (.291, .3), (.282, .31), (.282, .57), (.291, .58), (.291, .59), (.282, .6), (.282, .85), (.288, .868), (.285, .88), (.272, .88), (.27, .866), (0, .866)], m, (0, 0, 0), 28); a.lathe([(.034, 0), (.034, .012), (.026, .016), (0, .016)], "Steel", (.18, 0, .866), 16); a.lathe([(.02, 0), (.02, .01), (0, .012)], "Steel", (-.18, .05, .866), 12); return a


def ladder():
    """Steel ladder up to the hatch; origin at the floor, wall behind (-y)."""
    a = Asset("ladder"); T = 3.7
    for s in (-1, 1): a.box((s * .4 - .006, -.03, 0), (s * .4 + .006, .03, T), "MetalYellow", .002); [a.beam((s * .4, -.02, z), (s * .4, -.075, z), .03, .008, "MetalYellow") for z in (.5, 1.6, 2.6)]
    for i in range(12): z = .3 + i * .3; a.cyl((-.4, 0, z), (.4, 0, z), .015, "MetalYellow", seg=10); a.cyl((-.3, 0, z), (.3, 0, z), .0165, "Rubber", seg=10)
    return a


ALL = {"transceiver": transceiver, "receiver": receiver, "amplifier": amplifier, "microphone": microphone, "headphones": headphones, "morse_key": morse_key, "desk_lamp": desk_lamp, "filing_cabinets": filing_cabinets, "card_index": card_index, "table_radio": table_radio,
       "fridge": fridge, "kitchen": kitchen, "tapknob": tapknob, "hobknob": hobknob, "microwave": microwave, "pot": pot, "kettle": kettle, "glass": glass, "jug": jug, "glass_jug": glass_jug, "mug": mug, "mug_red": mug_red, "plate": plate, "bottle": bottle, "cans": cans, "alarm_clock": alarm_clock,
       "toilet": toilet, "basin": basin, "mirror_cabinet": mirror_cabinet, "bathtub": bathtub, "towel_rail": towel_rail, "toilet_paper": toilet_paper, "television": television, "floor_lamp": floor_lamp, "record_player": record_player, "antlers": antlers, "snowshoes": snowshoes,
       "picture_lake": lambda: picture("lake", 1.44, .9, fw=.07), "picture_cabin": lambda: picture("cabin", .75, .5), "picture_portrait": lambda: picture("portrait", .45, .6, "WoodVarnish", .06), "picture_moose": lambda: picture("moose", .96, .6, "WoodVarnish"),
       "calendar": lambda: wall_paper_item("calendar", .3, .304), "poster": lambda: wall_paper_item("poster", .6, .303), "pendant": pendant, "bulkhead": bulkhead, "porch_lamp": porch_lamp, "curtains": curtain, "curtains_wide": lambda: curtain("curtains_wide", 1.6, 1.5, "TweedGreen"), "curtains_mid": lambda: curtain("curtains_mid", 1.3, 1.5, "TweedGreen"),
       "rug_big": lambda: rug("rug_big", 2.4, 2.2), "rug_runner": lambda: rug("rug_runner", 9.0, 1.2, "RugRunner", 5), "rug_small": lambda: rug("rug_small", 1.7, 1.2), "coat_rack": coat_rack, "boots": boots, "shovel": shovel, "extinguisher": extinguisher,
       "storage_shelf": storage_shelf, "workbench": workbench, "barrel_green": lambda: barrel("barrel_green", "MetalGreen"), "barrel_red": lambda: barrel("barrel_red", "MetalRed"), "ladder": ladder}
