"""Yanki model textures: tileable PBR sets (BaseColor, Normal GL, ARM) for the Blender-made tower.
Run:  python Blender/textures.py [name ...]     (needs numpy + pillow)
Wood grain and plaster start from the CC0 ambientCG photos already in ThirdParty/SurfaceTextures;
everything else is synthesised. Grain runs along U."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Yanki")
OUT = os.path.join(ROOT, "Models", "Textures")
SURF = os.path.join(ROOT, "ThirdParty", "SurfaceTextures")
os.makedirs(OUT, exist_ok=True)


# ---------------------------------------------------------------- helpers
def noise(n, beta=2.0, seed=0, ax=1.0, ay=1.0, lo=0.0):
    """Tileable 1/f^beta noise, 0..1. ax<1 stretches it along u (grain)."""
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(n)[:, None] * n
    fx = np.fft.rfftfreq(n)[None, :] * n
    f = np.sqrt((fx / ax) ** 2 + (fy / ay) ** 2)
    amp = np.where(f > lo, 1.0 / np.maximum(f, 0.5) ** (beta / 2 + 0.5), 0)
    amp[0, 0] = 0
    ph = rng.uniform(0, 2 * np.pi, amp.shape)
    a = np.fft.irfft2(amp * np.exp(1j * ph), s=(n, n))
    a = (a - a.mean()) / (a.std() + 1e-9)
    return np.clip(a * 0.22 + 0.5, 0, 1)


def blur(a, r):
    n = a.shape[0]
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.rfftfreq(a.shape[1])[None, :]
    g = np.exp(-2 * (np.pi * r) ** 2 * (fx ** 2 + fy ** 2))
    return np.fft.irfft2(np.fft.rfft2(a) * g, s=a.shape)


def step(a, e0, e1):
    t = np.clip((a - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    a, b = np.asarray(a, float), np.asarray(b, float)
    if np.ndim(t) == 2: t = t[..., None]
    return a * (1 - t) + b * t


def grid(n):
    v, u = np.mgrid[0:n, 0:n] / n
    return u, v


def cells(n, count, seed, jitter=1.0):
    """Tileable Worley: distance to nearest and second-nearest point, id of nearest."""
    rng = np.random.default_rng(seed)
    p = rng.uniform(0, 1, (count, 2))
    u, v = grid(n)
    d1 = np.full((n, n), 9.0); d2 = d1.copy(); idx = np.zeros((n, n), int)
    for i, (x, y) in enumerate(p):
        dx = np.abs(u - x); dx = np.minimum(dx, 1 - dx)
        dy = np.abs(v - y); dy = np.minimum(dy, 1 - dy)
        d = np.sqrt(dx * dx + dy * dy)
        near = d < d1
        d2 = np.where(near, d1, np.minimum(d2, d))
        idx = np.where(near, i, idx); d1 = np.where(near, d, d1)
    return d1, d2, idx


def photo(name, n):
    im = Image.open(os.path.join(SURF, name)).convert("RGB").resize((n, n), Image.LANCZOS)
    return np.asarray(im, float) / 255


def save(name, color, height=None, rough=0.8, metal=0.0, ao=None, strength=1.0, metres=1.0, normal=None):
    n = color.shape[0]
    Image.fromarray((np.clip(color, 0, 1) * 255).astype(np.uint8)).save(f"{OUT}/{name}_BaseColor.jpg", quality=90, subsampling=0)
    if height is not None:
        px = metres / n                       # metres per pixel; height in metres
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * px) * strength
        dy = -(np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * px) * strength
        nrm = np.dstack([-dx, -dy, np.ones_like(dx)])
        nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
        if normal is not None:
            nrm = nrm + (normal * 2 - 1) * [1, 1, 0]
            nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
        normal = nrm * 0.5 + 0.5
        if ao is None:
            ao = np.clip(1 - np.maximum(blur(height, n / 90) - height, 0) / (0.004 * metres) * 0.6, 0.25, 1)
    if normal is None: normal = np.dstack([np.full((n, n), .5), np.full((n, n), .5), np.ones((n, n))])
    Image.fromarray((np.clip(normal, 0, 1) * 255).astype(np.uint8)).save(f"{OUT}/{name}_Normal.jpg", quality=92, subsampling=0)
    one = np.ones((n, n))
    arm = np.dstack([one if ao is None else ao, one * rough, one * metal])
    Image.fromarray((np.clip(arm, 0, 1) * 255).astype(np.uint8)).save(f"{OUT}/{name}_ARM.jpg", quality=88, subsampling=0)
    print(name, n)


C = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def grain(n, seed, rings=9.0, knots=0):
    """Height-less wood figure 0..1: growth rings warped by noise, pores, optional knots."""
    u, v = grid(n)
    warp = (noise(n, 3.0, seed, 0.16, 1.0) - .5) * 1.1
    field = v * rings + warp * rings * .55
    rng = np.random.default_rng(seed)
    kn = np.zeros((n, n))
    for _ in range(knots):
        x, y, r = rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(.012, .026)
        dx = np.abs(u - x); dx = np.minimum(dx, 1 - dx); dy = v - y; dy -= np.round(dy)
        d = np.sqrt((dx * .45) ** 2 + dy ** 2)
        field += np.sign(dy) * np.exp(-(d / (r * 3)) ** 2) * 1.6
        kn = np.maximum(kn, 1 - step(np.sqrt((dx * .7) ** 2 + dy ** 2), r * .55, r * 1.05))
    # integer ring count keeps v tileable
    ring = .5 + .5 * np.sin(2 * np.pi * field)
    ring = ring ** 1.8
    fibre = noise(n, .5, seed + 1, .035, 1.0)
    return np.clip(ring * .55 + (fibre - .5) * .9 + .3, 0, 1), kn


# ---------------------------------------------------------------- wood
def wood_varnish():
    n = 1024
    p = photo("Wood066_1K-JPG_Color.jpg", n)
    lum = p.mean(2); lum = (lum - blur(lum, 120)) / .12 + .5
    g, _ = grain(n, 3, 7)
    t = np.clip(lum * .65 + g * .35, 0, 1)
    col = mix(C("3a2012"), C("8a5a34"), t)
    wear = step(noise(n, 1.6, 11, .5), .66, .82)
    col = mix(col, C("9c7249"), wear * .28)
    dirt = step(noise(n, 2.2, 12), .52, .8)
    col = mix(col, C("22140c"), dirt * .3)
    h = (t - .5) * .0005
    save("WoodVarnish", col, h, .42 + .22 * wear + .16 * dirt + (1 - t) * .08, 0, metres=1)


def wood_pine():
    n = 1024
    g, kn = grain(n, 21, 8, 9)
    p = photo("Wood066_1K-JPG_Color.jpg", n).mean(2); p = (p - blur(p, 100)) / .12 + .5
    t = np.clip(g * .7 + p * .3, 0, 1)
    col = mix(C("a67a4c"), C("6d4526"), t)
    col = mix(col, C("2e1a0f"), kn * .85)
    dirt = step(noise(n, 2.0, 22), .5, .85)
    col = mix(col, C("4a3322"), dirt * .4)
    h = -t * .0006 + (noise(n, 1, 23, .1) - .5) * .0005
    save("WoodPine", col, h, .68 + .18 * dirt, 0, metres=1)


def wood_outdoor():
    n = 1024
    g, kn = grain(n, 31, 9, 6)
    crack = step(noise(n, .9, 33, .02), .7, .8)
    col = mix(C("7d7163"), C("453a2f"), g)
    col = mix(col, C("9a948a"), step(noise(n, 1.8, 34, .3), .55, .8) * .45)
    col = mix(col, C("1d1712"), np.maximum(kn * .8, crack * .8))
    moss = step(noise(n, 2.2, 35), .7, .9)
    col = mix(col, C("4b5038"), moss * .35)
    h = -g * .0012 - crack * .0025
    save("WoodOutdoor", col, h, .9, 0, metres=1)


def wood_floor():
    n = 1024; rows = 14                       # 2 m: planks ~14 cm
    rng = np.random.default_rng(5)
    u, v = grid(n)
    p = photo("Wood066_1K-JPG_Color.jpg", n)
    lum = p.mean(2); lum = np.clip((lum - blur(lum, 80)) / .12 + .5, 0, 1)
    g, _ = grain(n, 6, 16)
    base = lum * .6 + g * .4
    row = np.floor(v * rows).astype(int)
    out = np.zeros((n, n)); tone = np.zeros((n, n)); gap = np.zeros((n, n)); tilt = np.zeros((n, n)); nail = np.zeros((n, n))
    fv = v * rows - row
    for r in range(rows):
        m = row == r
        cut = np.sort((rng.uniform(0, 1) + np.array([0, rng.uniform(.4, .6)])) % 1)
        shifted = np.roll(np.roll(base, rng.integers(n), 1), rng.integers(n), 0)
        seg = ((u >= cut[0]) & (u < cut[1])).astype(int)
        out = np.where(m, shifted, out)
        t = rng.uniform(-.5, .5, 2)
        tone = np.where(m, np.where(seg == 1, t[1], t[0]), tone)
        k = rng.uniform(-1, 1, 2)
        tilt = np.where(m, np.where(seg == 1, k[1], k[0]) * (fv - .5), tilt)
        for c in cut:
            d = np.abs(u - c); d = np.minimum(d, 1 - d)
            gap = np.where(m, np.maximum(gap, 1 - step(d * n, .8, 2.4)), gap)
            for off in (-.012, .012):
                for y in (.25, .75):
                    du = np.abs(u - c - off); du = np.minimum(du, 1 - du)
                    dd = np.sqrt((du * 2) ** 2 + ((fv - y) / rows * 2) ** 2)
                    nail = np.where(m, np.maximum(nail, 1 - step(dd, .003, .0048)), nail)
    edge = np.minimum(fv, 1 - fv) * n / rows
    gap = np.maximum(gap, 1 - step(edge, .7, 2.6))
    col = mix(C("4a2c19"), C("8f623c"), np.clip(out * .9 + tone * .35, 0, 1))
    worn = step(noise(n, 2.0, 7), .5, .78)
    scr = step(noise(n, .6, 8, .06, 1), .74, .84)
    col = mix(col, C("a08058"), worn * .3 + scr * .14)
    dirt = step(noise(n, 1.8, 9), .55, .85)
    col = mix(col, C("2c1f16"), dirt * .4)
    near = 1 - step(edge, 0, 9)
    col = mix(col, C("150d08"), np.clip(gap * .92 + near * .22, 0, 1))
    col = mix(col, C("17120f"), nail * .8)
    h = -gap * .003 + tilt * .0014 + (out - .5) * .0006 - nail * .0008
    save("WoodFloor", col, h, np.clip(.5 + dirt * .22 + scr * .12 - worn * .08 + gap * .3, 0, 1), 0, metres=2)


def painted_wood(name, top, under="6b4a2f", wear=.5, seed=40, n=1024, rough=.58):
    g, kn = grain(n, seed, 8, 3)
    a = noise(n, 1.25, seed + 1, .4); b = noise(n, .8, seed + 2, .3)
    chip = step(a * .72 + b * .28, .74 - .13 * wear, .755 - .13 * wear)
    rim = np.clip(blur(chip, 2.2) - chip, 0, 1)
    col = mix(C(top) * .93, C(top) * 1.05, noise(n, 1.8, seed + 3)[..., None][..., 0])
    grime = step(noise(n, 2.1, seed + 4, .8), .5, .9)
    col = mix(col, C(top) * [.55, .48, .38], grime * .5)
    wood = mix(C(under) * 1.15, C(under) * .6, g)
    col = mix(col, wood, chip)
    col = mix(col, C(top) * .5, rim * .6)
    h = (1 - chip) * .0007 - g * .0003 + (noise(n, .7, seed + 5, .12) - .5) * .0004
    save(name, col, h, np.where(chip > .5, .86, rough + grime * .2), 0, metres=1)


# ---------------------------------------------------------------- masonry
def plaster():
    n = 1024
    p = photo("PaintedPlaster017_2K-JPG_Color.jpg", n)
    nm = photo("PaintedPlaster017_2K-JPG_NormalGL.jpg", n)
    r = photo("PaintedPlaster017_2K-JPG_Roughness.jpg", n).mean(2)
    lum = p.mean(2); lum = lum / blur(lum, 200)
    col = np.dstack([lum] * 3) * C("d9d4c8")
    stain = step(noise(n, 2.4, 51), .52, .85); rust = step(noise(n, 2.2, 52, 1, .35), .66, .9)
    col = mix(col, C("a8987c"), stain * .35); col = mix(col, C("8a6b45"), rust * .22)
    d1, d2, _ = cells(n, 14, 53)
    wob = (noise(n, 1.4, 54) - .5) * .006
    crack = (1 - step(d2 - d1 + wob, .0005, .004)) * step(noise(n, 2.4, 55), .5, .62)
    col = mix(col, C("6d6455"), crack * .5)
    save("Plaster", col, -crack * .0012 + (noise(n, 1.5, 56) - .5) * .0016, np.clip(r * .25 + .68, 0, 1), 0, metres=2, normal=nm)


def concrete(name="Concrete", boards=True, seed=60):
    n = 1024
    a = noise(n, 1.9, seed); f = noise(n, .4, seed + 1)
    col = mix(C("6f6d67"), C("8f8c84"), np.clip(a * .8 + f * .3, 0, 1))
    damp = step(noise(n, 2.4, seed + 2, 1, .4), .55, .85)
    col = mix(col, C("4a4a45"), damp * .5)
    eff = step(noise(n, 1.6, seed + 3, 1, .5), .74, .9); col = mix(col, C("b9b6ac"), eff * .35)
    d1, _, i = cells(n, 260, seed + 4)
    rng = np.random.default_rng(seed); rad = rng.uniform(.0004, .0042, 260)[i]
    pit = 1 - step(d1, rad * .7, rad)
    h = (a - .5) * .002 - pit * .003 + (f - .5) * .0004
    if boards:
        u, v = grid(n); rows = 10; fv = v * rows % 1; row = (v * rows).astype(int)
        off = rng.uniform(-1, 1, rows)[row]
        seam = 1 - step(np.minimum(fv, 1 - fv) * n / rows, .5, 3)
        g, _ = grain(n, seed + 7, 10)
        h += off * .0012 + seam * .002 - g * .0005
        col = col * (1 + off[..., None] * .05); col = mix(col, C("55534e"), seam * .4)
    col = mix(col, C("35342f"), pit * .75)
    save(name, col, h, np.clip(.86 - damp * .25, 0, 1), 0, metres=2)


def concrete_paint():
    n = 1024
    a = noise(n, 1.8, 71); chip = step(a * .7 + noise(n, .8, 72) * .3, .66, .675)
    base = mix(C("7a7871"), C("5e5c56"), noise(n, 1.2, 73))
    col = mix(C("3f4a40"), C("4d584c"), noise(n, 2, 74))
    grime = step(noise(n, 2.2, 75, 1, .5), .5, .85); col = mix(col, C("26281f"), grime * .5)
    col = mix(col, base, chip)
    h = (1 - chip) * .0008 + (noise(n, 1.6, 76) - .5) * .0018
    save("ConcretePaint", col, h, np.where(chip > .5, .9, .55 + grime * .2), 0, metres=2)


def brick(name="Brick", c0="5c3126", c1="7d4634", mortar="8a857a", rows=12, cols=4, soot=.35, seed=80, n=1024):
    u, v = grid(n)
    row = np.floor(v * rows).astype(int); uu = u * cols + (row % 2) * .5
    col_i = np.floor(uu).astype(int) % cols; fu = uu % 1; fv = v * rows % 1
    rng = np.random.default_rng(seed); t = rng.uniform(0, 1, (rows, cols))[row, col_i]
    wob = (noise(n, 1.1, seed + 1) - .5) * 9
    e = np.minimum(np.minimum(fu, 1 - fu) * n / cols, np.minimum(fv, 1 - fv) * n / rows) + wob
    m = 1 - step(e, 3.5, 7.5)
    a = noise(n, 1.2, seed + 2)
    c = mix(C(c0), C(c1), np.clip(t * .7 + a * .5 - .1, 0, 1)); c = mix(c, C(mortar) * .8, m)
    s = step(noise(n, 2.2, seed + 3), .45, .8); c = mix(c, C("1c1816"), s * soot)
    save(name, c, (1 - m) * .006 + (a - .5) * .003 + t * .001, .9, 0, metres=1)


def roof():
    n = 1024
    f = noise(n, .15, 91); a = noise(n, 2, 92)
    col = mix(C("1f1e1e"), C("4a4744"), np.clip(f * .9 + (a - .5) * .5, 0, 1))
    u, v = grid(n); fv = v * 2 % 1
    lap = 1 - step(np.abs(fv - .5) * n / 2, 1, 5)
    col = mix(col, C("0e0d0d"), lap * .8)
    save("RoofFelt", col, (f - .5) * .0022 + (fv > .5) * .002, .95, 0, metres=2)


def tile(name, n, count, c0, c1, grout, bevel=.02, checker=False, metres=.6, seed=100, dirt=.4):
    u, v = grid(n)
    iu, iv = (u * count).astype(int), (v * count).astype(int); fu, fv = u * count % 1, v * count % 1
    t = np.random.default_rng(seed).uniform(0, 1, (count, count))[iv, iu]
    e = np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv))
    g = 1 - step(e, .018, .035)
    pick = ((iu + iv) % 2).astype(float) if checker else t * .5
    c = mix(C(c0), C(c1), pick) * (1 - .1 * t[..., None])
    d = step(noise(n, 2.1, seed + 1), .5, .85); near = (1 - step(e, .02, .14)) * step(noise(n, 1.8, seed + 2), .4, .7)
    c = mix(c, C("5c4c34"), np.clip(d * dirt * .5 + near * dirt * .5, 0, 1)); c = mix(c, C(grout), g)
    craze = (1 - step(cells(n, 30, seed + 3)[1] - cells(n, 30, seed + 3)[0], .0005, .003)) * (t > .86)
    c = mix(c, C("4a4238"), craze * .6)
    save(name, c, -g * .0015 + (t - .5) * .0004 + step(e, .02, .06) * .0006, np.where(g > .5, .9, .2 + d * .3), 0, metres=metres)


# ---------------------------------------------------------------- metal
def cast_iron():
    n = 512; f = noise(n, .5, 111); a = noise(n, 2, 112)
    c = mix(C("1b1a1a"), C("35322f"), np.clip(f * .5 + a * .5, 0, 1))
    r = step(noise(n, 1.5, 113), .66, .86); c = mix(c, C("4f2c1a"), r * .55)
    save("CastIron", c, (f - .5) * .0011 + (a - .5) * .0008, np.clip(.62 + r * .28 - a * .1, 0, 1), .75 - r * .6, metres=.5)


def metal_paint():
    n = 1024; a = noise(n, 1.1, 121); b = noise(n, .7, 122)
    chip = step(a * .7 + b * .3, .765, .778); halo = step(blur(chip, 5), .05, .5)
    c = mix(C("c4c4bc"), C("d6d6ce"), noise(n, 1.9, 123))
    d = step(noise(n, 2.2, 124, 1, .6), .5, .9); c = mix(c, C("8d8068"), d * .4)
    c = mix(c, C("7a4a2a"), halo * .6); c = mix(c, C("4a3a30"), chip)
    scr = step(noise(n, .5, 125, .04), .78, .84); c = mix(c, C("9a9a96"), scr * .3)
    save("MetalPaint", c, (1 - chip) * .0004 + (noise(n, .4, 126) - .5) * .00022, np.clip(.42 + d * .2 + halo * .25, 0, 1), chip * .5, metres=1)


def metal_bare(name, c0, c1, rough, seed, rust=.3, brushed=True, n=512):
    s = noise(n, .4, seed, .03) if brushed else noise(n, 1.0, seed); a = noise(n, 2, seed + 1)
    c = mix(C(c0), C(c1), np.clip(s * .5 + a * .5, 0, 1))
    r = step(noise(n, 1.7, seed + 2), .68, .88) * rust; c = mix(c, C("5a3520"), r)
    save(name, c, (s - .5) * .00012, np.clip(rough + (a - .5) * .25 + r * .5, 0, 1), 1 - r, metres=.5)


def enamel():
    n = 512; a = noise(n, 1.0, 141); chip = step(a * .75 + noise(n, .7, 142) * .25, .86, .875); halo = step(blur(chip, 4), .03, .5)
    c = mix(C("dcd8cc"), C("e9e6dc"), noise(n, 2, 143))
    d = step(noise(n, 2.2, 144), .55, .95); c = mix(c, C("b09f7c"), d * .35)
    c = mix(c, C("93602f"), halo * .7); c = mix(c, C("221c1a"), chip)
    save("Enamel", c, (1 - chip) * .0005 + (noise(n, 2.4, 145) - .5) * .0004, np.clip(.2 + d * .2 + chip * .6, 0, 1), 0, metres=.5)


def firebrick():
    brick("FireBrick", "3a302a", "54463a", "2a2522", 6, 3, .75, 150, 512)


# ---------------------------------------------------------------- fabric
def weave(n, thr):
    u, v = grid(n); a = np.sin(2 * np.pi * u * thr); b = np.sin(2 * np.pi * v * thr)
    over = ((np.floor(u * thr * 2) + np.floor(v * thr * 2)) % 2) > 0
    return np.where(over, np.abs(a), np.abs(b)) * (.75 + .5 * noise(n, .3, 160)), over


def fabric(name, c0, c1, thr=96, seed=170, pattern=None, n=512, metres=.4, fade=.35):
    h, over = weave(n, thr); f = noise(n, .5, seed); a = noise(n, 2.2, seed + 1)
    c = mix(C(c0), C(c1), np.clip(over * .4 + f * .6, 0, 1))
    if pattern is not None: c = pattern(n, c, over)
    c = c * (.72 + .36 * h[..., None])
    c = mix(c, c.mean(2, keepdims=True) * [1.1, 1, .85] * 1.05, step(a, .55, .9) * fade)
    save(name, c, h * .0007 + (f - .5) * .0006 + (a - .5) * .002, .95, 0, metres=metres)


def plaid(n, c, over):
    u, v = grid(n); a = ((u * 4 % 1) < .5); b = ((v * 4 % 1) < .5)
    dark = C("14100f"); red = C("7e1a16")
    k = (a.astype(float) + b.astype(float)) / 2
    base = mix(red, dark, k); return base * (.8 + .4 * noise(n, .4, 175)[..., None])


def leather():
    n = 512; d1, d2, _ = cells(n, 900, 181); w = noise(n, 1.4, 182)
    cr = 1 - step(d2 - d1, .001, .008); a = noise(n, 2, 183); wear = step(noise(n, 1.7, 184), .62, .85)
    c = mix(C("3c2116"), C("5b3423"), a); c = mix(c, C("8a6040"), wear * .45); c = mix(c, C("1d100b"), cr * .5)
    save("Leather", c, -cr * .0006 + (w - .5) * .001, np.clip(.45 + wear * .25 + cr * .2, 0, 1), 0, metres=.5)


def bark():
    n = 512; a = noise(n, 1.2, 191, .12); b = noise(n, .8, 192, .3)
    h = step(a * .7 + b * .3, .35, .65); c = mix(C("241a13"), C("6d5a48"), h * .8 + b * .2)
    save("Bark", c, h * .006 + b * .002, .95, 0, metres=.5)


def log_end():
    n = 256; u, v = grid(n); d = np.sqrt((u - .5) ** 2 + (v - .5) ** 2); a = noise(n, 2, 195)
    r = .5 + .5 * np.sin((d + (a - .5) * .06) * 150); c = mix(C("c39a68"), C("8a6238"), r)
    ang = np.arctan2(v - .5, u - .5); cr = 1 - step(np.abs(np.sin(ang * 2.5 + a * 2)) * d, .004, .014)
    c = mix(c, C("4b3018"), cr * .8); c = mix(c, C("3a2618"), step(d, .45, .49))
    save("LogEnd", c, -r * .0004 - cr * .001, .9, 0, metres=.2)


def wallpaper():
    n = 1024; u, v = grid(n); k = 4
    c = np.zeros((n, n, 3)); a = noise(n, 1.8, 201)
    base = mix(C("8d7b52"), C("9a8960"), a)
    row = np.floor(v * k); fu = (u * k + (row % 2) * .5) % 1 - .5; fv = v * k % 1 - .5
    x = np.abs(fu); y = fv
    r = np.sqrt((x * 1.35) ** 2 + (y * 1.0) ** 2); ang = np.arctan2(y, x)
    petal = r - (.27 + .1 * np.cos(ang * 6))
    out = step(-petal, 0, .012); ring = step(-(r - .17 - .04 * np.cos(ang * 6)), 0, .012); core = step(-(r - .075), 0, .01)
    leaf = step(-(np.sqrt(((x - .5) * 2.6) ** 2 + (y * 1.1) ** 2) - .3), 0, .012)
    c = base; c = mix(c, C("6b4a24"), leaf * .8); c = mix(c, C("7a3f1c"), out * .85); c = mix(c, C("b08a45"), ring * .85); c = mix(c, C("4e2c16"), core)
    st = step(noise(n, 2.3, 202, 1, .3), .55, .9); c = mix(c, C("5b4a2c"), st * .45); c = mix(c, c.mean(2, keepdims=True) * [1.05, 1, .85], .25)
    seam = 1 - step(np.abs(u - .5) * n, .6, 2.2); c = mix(c, C("4b3c22"), seam * .6)
    save("Wallpaper", c, (noise(n, .8, 203) - .5) * .0006 - seam * .0006 + (noise(n, 2, 204) - .5) * .002, .88, 0, metres=1)


def blanket():
    """Cream wool trade blanket with four bars, mapped once over the bed (V = head to foot)."""
    n = 1024; h, over = weave(n, 200); u, v = grid(n)
    c = np.ones((n, n, 3)) * C("c9bfa4"); 
    for at, col in ((.62, "2a3528"), (.69, "8a2a20"), (.76, "a8842e"), (.83, "26304a")):
        m = step(.022 - np.abs(v - at + (noise(n, 1.5, 211) - .5) * .004), 0, .002); c = mix(c, C(col), m)
    a = noise(n, 2.2, 212); c = mix(c, C("7d6c4c"), step(a, .55, .9) * .4)
    f = noise(n, .4, 213); c = c * (.78 + .2 * h[..., None] + .16 * f[..., None])
    save("Blanket", c, h * .0005 + (f - .5) * .0014 + (a - .5) * .006, .97, 0, metres=1.6)


def rug():
    n = 1024; u, v = grid(n); x = np.abs(u - .5) * 2; y = np.abs(v - .5) * 2
    q = lambda a, k: np.round(a * k) / k
    X, Y = q(x, 60), q(y, 60); d = np.maximum(X, Y)
    c = np.ones((n, n, 3)) * C("5a1f1a")
    dia = (X + Y); fld = d < .72
    band = (np.round(dia * 9) % 3)
    c = np.where((fld & (band == 0))[..., None], C("201c26"), c); c = np.where((fld & (band == 1))[..., None], C("8a6a3a"), c)
    med = (X * .9 + Y) < .34; c = np.where(med[..., None], C("30222a"), c); c = np.where(((X * .9 + Y) < .2)[..., None], C("a8874e"), c)
    bd = (d >= .74) & (d < .93); zig = ((np.round((X + Y) * 30) % 4) < 2); c = np.where((bd & zig)[..., None], C("a58850"), c); c = np.where((bd & ~zig)[..., None], C("241d28"), c)
    c = np.where((((d >= .72) & (d < .74)) | (d >= .97))[..., None], C("c0a872"), c)
    h, _ = weave(n, 180); a = noise(n, 2, 222); f = noise(n, .4, 223)
    c = mix(c, c.mean(2, keepdims=True) * [1.15, 1, .8], .3 + step(a, .5, .85) * .4); c = c * (.65 + .25 * h[..., None] + .25 * f[..., None])
    save("Rug", c, h * .001 + (f - .5) * .002, .98, 0, metres=2)


# ---------------------------------------------------------------- pictures and faces
def oil(im, k=5):
    im = im.filter(ImageFilter.ModeFilter(k)); return im.filter(ImageFilter.UnsharpMask(3, 120, 0))


def picture_scene(kind, w, h, seed):
    rng = np.random.default_rng(seed); n = 512
    yy, xx = np.mgrid[0:h, 0:w]; u, v = xx / w, yy / h
    rs = lambda a: np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), float) / 255
    N = lambda b, s, ax=1, ay=1: rs(noise(n, b, s, ax, ay))
    def ridge(base, amp, s, rough=1.6):
        r = np.random.default_rng(s); f = np.arange(1, 60); ph = r.uniform(0, 6.28, 59)
        y = sum(np.sin(2 * np.pi * k * u[0] * .5 + p) / k ** rough for k, p in zip(f, ph)); return base - amp * y[None, :]
    def trees(c, base, hgt, s, col):
        r = np.random.default_rng(s)
        for _ in range(int(w / 5)):
            x = r.uniform(0, 1); hh = hgt * r.uniform(.5, 1.15); wd = hh * .2 * h / w
            t = (v - (base - hh)) / hh; saw = .55 + .45 * ((t * 7) % 1)
            m = (np.abs(u - x) < wd * t * saw) & (t > 0) & (t < 1.05)
            c = np.where(m[..., None], C(col) * r.uniform(.7, 1.25), c)
        return c
    if kind == "lake":
        c = mix(C("5e6a74"), C("b08d62"), np.clip(v / .45, 0, 1)); c = mix(c, C("394049"), step(N(2, seed), .5, .8) * .6)
        for b, am, col in ((.36, .1, "55606c"), (.42, .06, "38454c")):
            m = v > ridge(b, am, seed + int(b * 100)); snow = (N(1.2, seed + 5) > .52) & (v < b)
            c = np.where(m[..., None], np.where(snow[..., None], C("b9c0c4"), C(col)), c)
        c = np.where((v > .55)[..., None], mix(C("4a555a"), C("1d2629"), (v - .55) / .45) + (N(1, seed + 9, .1) - .5)[..., None] * .14, c)
        c = trees(c, .57, .16, seed, "18211b"); c = trees(c, 1.0, .5, seed + 1, "10150f") if False else c
    elif kind == "cabin":
        c = mix(C("20283a"), C("5c5568"), np.clip(v / .5, 0, 1)); c = trees(c, .62, .42, seed, "151d20")
        g = v > .6 + .03 * np.sin(u * 7); c = np.where(g[..., None], mix(C("8e9bb0"), C("c4c9d2"), N(1.8, seed + 3)), c)
        body = (np.abs(u - .55) < .13) & (v > .47) & (v < .66); c = np.where(body[..., None], C("2e2019"), c)
        rf = (np.abs(u - .55) < (v - .33) * 1.25) & (v > .33) & (v < .48); c = np.where(rf[..., None], C("a9b2c0"), c)
        win = (np.abs(u - .5) < .022) & (np.abs(v - .55) < .035); c = np.where(win[..., None], C("e6a648"), c)
        glow = np.exp(-(((u - .5) / .1) ** 2 + ((v - .72) / .08) ** 2)); c = mix(c, C("d79a4c"), glow * .4)
        fig = ((np.abs(u - .18) < .007) & (v > .56) & (v < .67)); c = np.where(fig[..., None], C("0b0b0d"), c)
    elif kind == "portrait":
        c = mix(C("2a1d14"), C("110c0a"), np.sqrt((u - .5) ** 2 + (v - .45) ** 2) * 1.7) * (.8 + .4 * N(1.6, seed)[..., None])
        sh = ((u - .5) / .42) ** 2 + ((v - 1.08) / .42) ** 2 < 1; c = np.where(sh[..., None], C("17181a"), c)
        col = (np.abs(u - .5) < .05 * (1 + (v - .66) * 4)) & (v > .66) & (v < .84); c = np.where(col[..., None], C("a79f8c"), c)
        d = ((u - .5) / .155) ** 2 + ((v - .43) / .225) ** 2; f = d < 1
        skin = mix(C("a58666"), C("4a3426"), np.clip((u - .42) * 3.2 + d * .25, 0, 1)); c = np.where(f[..., None], skin, c)
        hair = (d < 1.25) & (v < .33 + .05 * np.cos((u - .5) * 14)); c = np.where(hair[..., None], C("2a211b"), c)
        for ex in (.435, .56): c = mix(c, C("0d0907"), np.exp(-(((u - ex) / .03) ** 2 + ((v - .425) / .025) ** 2)) * .95)
        c = mix(c, C("2a1812"), np.exp(-(((u - .5) / .05) ** 2 + ((v - .545) / .008) ** 2)) * .8)
        smear = step(N(1.4, seed + 4, .2, 1), .55, .75) * np.exp(-((v - .45) / .12) ** 2) * f; c = mix(c, C("54402f"), smear * .75)
    else:  # moose in a marsh
        c = mix(C("8b8a78"), C("c2a873"), np.clip(v / .5, 0, 1)); c = mix(c, C("6d6f68"), N(2, seed)[..., None][..., 0] * .5)
        c = np.where((v > ridge(.4, .06, seed))[..., None], C("5d6b68"), c); c = trees(c, .58, .2, seed, "2a3527")
        c = np.where((v > .57)[..., None], mix(C("6b5c35"), C("352d1b"), N(1.2, seed + 2, .2)), c)
        el = lambda x, y, a, b: ((u - x) / a) ** 2 + ((v - y) / b) ** 2 < 1
        b = el(.52, .6, .13, .1) | el(.42, .54, .07, .09) | el(.34, .52, .055, .045) | el(.3, .555, .035, .03)
        for x in (.44, .48, .58, .62): b |= (np.abs(u - x) < .011) & (v > .62) & (v < .82)
        b |= el(.33, .4, .075, .03) | el(.42, .39, .065, .028); c = np.where(b[..., None], C("1f1610") * (.8 + .5 * N(1, seed + 3)[..., None]), c)
    c = np.clip(c * (.92 + .16 * N(.6, seed + 20, .3)[..., None]), 0, 1)
    im = oil(Image.fromarray((c * 255).astype(np.uint8)), 7)
    a = np.asarray(im, float) / 255; a = mix(a, a * C("b8965c") * 1.2, .35)
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))


def font(size, bold=False):
    for f in (("arialbd.ttf" if bold else "arial.ttf"),):
        try: return ImageFont.truetype("C:/Windows/Fonts/" + f, size)
        except OSError: pass
    return ImageFont.load_default()


PICT = {"lake": (0, 0, 640, 400), "cabin": (0, 400, 480, 720), "portrait": (640, 0, 1024, 512), "moose": (480, 512, 1024, 852),
        "calendar": (0, 720, 300, 1024), "poster": (300, 852, 640, 1024)}


def pictures():
    im = Image.new("RGB", (1024, 1024), (90, 80, 60))
    for i, k in enumerate(("lake", "cabin", "portrait", "moose")):
        x0, y0, x1, y1 = PICT[k]; im.paste(picture_scene(k, x1 - x0, y1 - y0, 300 + i * 17), (x0, y0))
    x0, y0, x1, y1 = PICT["calendar"]; d = ImageDraw.Draw(im); d.rectangle((x0, y0, x1, y1), fill=(214, 204, 178))
    im.paste(picture_scene("lake", 280, 120, 411), (10, 730)); d.text((150, 868), "DECEMBER 1986", font=font(24, True), fill=(120, 30, 24), anchor="mm")
    for i, t in enumerate("SMTWTFS"): d.text((28 + i * 41, 894), t, font=font(15, True), fill=(60, 50, 44), anchor="mm")
    for day in range(1, 32):                                   # 1 December 1986 was a Monday
        k = day; x, y = 28 + (k % 7) * 41, 916 + (k // 7) * 22; d.text((x, y), str(day), font=font(15), fill=(50, 44, 40), anchor="mm")
        if day <= 9: d.line((x - 9, y - 8, x + 9, y + 8), fill=(140, 24, 20), width=2)
    x0, y0, x1, y1 = PICT["poster"]; d.rectangle((x0, y0, x1, y1), fill=(196, 178, 130)); d.rectangle((x0 + 8, y0 + 8, x1 - 8, y1 - 8), outline=(110, 34, 24), width=4)
    d.text(((x0 + x1) // 2, y0 + 44), "PREVENT", font=font(34, True), fill=(110, 34, 24), anchor="mm"); d.text(((x0 + x1) // 2, y0 + 84), "FOREST FIRES", font=font(34, True), fill=(40, 60, 40), anchor="mm")
    d.text(((x0 + x1) // 2, y0 + 130), "NORTHERN DISTRICT", font=font(16, True), fill=(60, 50, 40), anchor="mm")
    a = np.asarray(im, float) / 255; n = 1024
    a = mix(a, a * C("a08050"), step(noise(n, 2, 420), .5, .9) * .4)
    lum = np.asarray(im.convert("L"), float) / 255
    save("Pictures", a, blur(lum, 1) * .0009 + (noise(n, .5, 421, .3) - .5) * .0008, .62, 0, metres=1)


EQUIP = {"xcvr": (0, 0, 1024, 420), "rx": (0, 420, 640, 700), "clock": (768, 420, 1024, 676), "tv": (0, 700, 256, 892), "meter": (640, 420, 768, 548),
         "label_beans": (256, 700, 512, 828), "label_soup": (512, 700, 768, 828), "dial_small": (640, 548, 768, 676), "books": (0, 892, 1024, 1024),
         "gen": (768, 676, 1024, 892), "label_rye": (256, 828, 384, 892), "matches": (384, 828, 512, 892), "exting": (512, 828, 640, 892), "alarm": (640, 676, 768, 700)}


def dial(d, cx, cy, r, ticks=31, a0=-150, a1=150, col=(210, 206, 190), num=True):
    for i in range(ticks):
        a = np.radians(a0 + (a1 - a0) * i / (ticks - 1) - 90); L = .82 if i % 5 == 0 else .9
        d.line((cx + np.cos(a) * r * L, cy + np.sin(a) * r * L, cx + np.cos(a) * r, cy + np.sin(a) * r), fill=col, width=2)
        if num and i % 5 == 0: d.text((cx + np.cos(a) * r * 1.16, cy + np.sin(a) * r * 1.16), str(i // 5 * 2), font=font(13, True), fill=col, anchor="mm")


def meter(d, x0, y0, x1, y1, text):
    d.rounded_rectangle((x0, y0, x1, y1), 8, fill=(18, 18, 18)); d.rounded_rectangle((x0 + 6, y0 + 6, x1 - 6, y1 - 6), 5, fill=(226, 208, 150))
    cx, cy, r = (x0 + x1) / 2, y1 - 14, (x1 - x0) * .42
    for i in range(21):
        a = np.radians(-140 + 100 * i / 20); L = .84 if i % 5 == 0 else .92
        d.line((cx + np.cos(a) * r * L, cy + np.sin(a) * r * L, cx + np.cos(a) * r, cy + np.sin(a) * r), fill=(150, 30, 20) if i > 14 else (30, 28, 24), width=2)
    a = np.radians(-118); d.line((cx, cy, cx + np.cos(a) * r * .95, cy + np.sin(a) * r * .95), fill=(16, 14, 12), width=2)
    d.text((cx, cy - r * .42), text, font=font(12, True), fill=(40, 34, 28), anchor="mm")


def equipment():
    n = 1024; im = Image.new("RGB", (n, n), (52, 56, 54)); d = ImageDraw.Draw(im); w = (206, 204, 190)
    # main transceiver, 420 px high = 0.30 m
    d.rectangle((0, 0, 1024, 420), fill=(66, 72, 68)); d.rectangle((10, 10, 1014, 410), outline=(40, 44, 42), width=3)
    meter(d, 40, 40, 250, 170, "S-METER"); meter(d, 40, 186, 250, 300, "PLATE mA")
    d.rounded_rectangle((290, 40, 730, 140), 8, fill=(14, 13, 12)); d.rectangle((300, 50, 720, 130), fill=(222, 170, 82))
    for i in range(43):
        x = 306 + i * 9.6; d.line((x, 52, x, 74 if i % 7 == 0 else 63), fill=(40, 26, 12), width=2)
        if i % 7 == 0: d.text((x + 3, 86), f"{3.5 + i * .05:.1f}", font=font(14, True), fill=(40, 26, 12), anchor="mm")
        d.line((x, 128, x, 112 if i % 7 == 0 else 120), fill=(40, 26, 12), width=1)
    d.line((470, 50, 470, 130), fill=(150, 20, 14), width=3)
    dial(d, 510, 270, 100, 61, -180, 174, w, False)
    for (x, y, r, t) in ((320, 215, 34, "BAND"), (320, 335, 34, "MODE"), (700, 215, 34, "RF GAIN"), (700, 335, 34, "AF GAIN"), (830, 90, 38, "TUNE"), (950, 90, 38, "LOAD"), (830, 215, 30, "SQUELCH"), (950, 215, 30, "DRIVE")):
        dial(d, x, y, r + 6, 11, -140, 140, w, False); d.text((x, y + r + 18), t, font=font(14, True), fill=w, anchor="mm")
    for i, t in enumerate(("POWER", "XMIT", "VOX", "CAL")): d.text((800 + i * 56, 350), t, font=font(12, True), fill=w, anchor="mm")
    d.text((145, 335), "NORTHCOM", font=font(26, True), fill=w, anchor="mm"); d.text((145, 362), "HF TRANSCEIVER  NT-101", font=font(13), fill=w, anchor="mm"); d.text((510, 396), "MAIN TUNING", font=font(14, True), fill=w, anchor="mm")
    d.text((875, 396), "STN  VE7-RELAY 3", font=font(14, True), fill=(200, 160, 90), anchor="mm")
    # receiver / scanner
    d.rectangle((0, 420, 640, 700), fill=(38, 39, 40)); d.rectangle((8, 428, 632, 692), outline=(88, 88, 84), width=2)
    d.rounded_rectangle((40, 455, 330, 520), 5, fill=(10, 14, 10)); d.text((185, 488), "148.650", font=font(46, True), fill=(110, 220, 130), anchor="mm")
    for r in range(9):
        for c in range(20): d.ellipse((360 + c * 13, 452 + r * 13, 367 + c * 13, 459 + r * 13), fill=(8, 8, 8))
    for i, t in enumerate(("VOL", "SQL", "TONE")): dial(d, 90 + i * 110, 610, 36, 11, -140, 140, w, False); d.text((90 + i * 110, 664), t, font=font(14, True), fill=w, anchor="mm")
    for i in range(8): d.rounded_rectangle((372 + (i % 4) * 62, 596 + i // 4 * 38, 424 + (i % 4) * 62, 624 + i // 4 * 38), 3, fill=(150, 146, 132)); d.text((398 + (i % 4) * 62, 610 + i // 4 * 38), f"CH{i + 1}", font=font(13, True), fill=(20, 20, 20), anchor="mm")
    d.text((470, 582), "SCAN", font=font(12, True), fill=w, anchor="mm")
    meter(d, 640, 420, 768, 548, "VOLTS"); d.rectangle((640, 548, 768, 676), fill=(226, 208, 150)); dial(d, 704, 612, 46, 25, -150, 150, (40, 30, 20)); d.text((704, 640), "MHz", font=font(12, True), fill=(40, 30, 20), anchor="mm")
    # clock face
    d.rectangle((768, 420, 1024, 676), fill=(30, 26, 22)); d.ellipse((774, 426, 1018, 670), fill=(222, 212, 184))
    for i in range(60):
        a = np.radians(i * 6 - 90); L = 104 if i % 5 == 0 else 111; d.line((896 + np.cos(a) * L, 548 + np.sin(a) * L, 896 + np.cos(a) * 116, 548 + np.sin(a) * 116), fill=(24, 20, 18), width=4 if i % 5 == 0 else 1)
    for i in range(1, 13): a = np.radians(i * 30 - 90); d.text((896 + np.cos(a) * 86, 548 + np.sin(a) * 86), str(i), font=font(26, True), fill=(24, 20, 18), anchor="mm")
    # dead TV glass, labels
    d.rectangle((0, 700, 256, 892), fill=(20, 24, 24))
    for (k, bg, t1, t2) in (("label_beans", (142, 52, 28), "BEANS", "IN MOLASSES"), ("label_soup", (40, 74, 60), "PEA SOUP", "HABITANT STYLE")):
        x0, y0, x1, y1 = EQUIP[k]; d.rectangle((x0, y0, x1, y1), fill=bg); d.ellipse((x0 + 30, y0 + 14, x1 - 30, y1 - 14), fill=(222, 206, 160))
        d.text(((x0 + x1) / 2, y0 + 54), t1, font=font(30, True), fill=bg, anchor="mm"); d.text(((x0 + x1) / 2, y0 + 82), t2, font=font(14, True), fill=(40, 30, 24), anchor="mm")
    x0, y0, x1, y1 = EQUIP["label_rye"]; d.rectangle((x0, y0, x1, y1), fill=(214, 198, 158)); d.text((320, 850), "RYE", font=font(26, True), fill=(60, 26, 16), anchor="mm"); d.text((320, 876), "NORTHERN GRAIN", font=font(11, True), fill=(60, 26, 16), anchor="mm")
    x0, y0, x1, y1 = EQUIP["matches"]; d.rectangle((x0, y0, x1, y1), fill=(150, 36, 26)); d.text((448, 860), "MATCHES", font=font(20, True), fill=(230, 210, 150), anchor="mm")
    x0, y0, x1, y1 = EQUIP["exting"]; d.rectangle((x0, y0, x1, y1), fill=(222, 216, 200)); d.text((576, 848), "FIRE", font=font(22, True), fill=(150, 20, 16), anchor="mm"); d.text((576, 872), "PULL PIN  AIM", font=font(12, True), fill=(30, 30, 30), anchor="mm")
    x0, y0, x1, y1 = EQUIP["gen"]; d.rectangle((x0, y0, x1, y1), fill=(48, 52, 50)); meter(d, 780, 690, 890, 780, "AC V"); meter(d, 902, 690, 1012, 780, "AMP"); d.text((896, 806), "AUX PANEL  120V 60Hz", font=font(14, True), fill=w, anchor="mm")
    for i in range(6): d.rectangle((784 + i * 38, 826, 812 + i * 38, 876), fill=(20, 20, 20)); d.rectangle((790 + i * 38, 832 if i != 2 else 852, 806 + i * 38, 850 if i != 2 else 870), fill=(170, 164, 148))
    # book spines (cloth colours, title bars)
    rng = np.random.default_rng(9); x = 0
    while x < 1024:
        bw = int(rng.integers(26, 54)); c = [(82, 32, 26), (36, 52, 72), (46, 62, 38), (108, 88, 56), (30, 28, 26), (128, 112, 90), (70, 44, 58)][rng.integers(7)]
        d.rectangle((x, 892, min(x + bw, 1023), 1023), fill=c); g = (190, 160, 90)
        for yb in (904, 1006): d.line((x + 3, yb, x + bw - 4, yb), fill=g, width=2)
        if rng.random() < .7: d.rectangle((x + bw * .28, 925, x + bw * .62, 925 + rng.integers(30, 66)), fill=g if rng.random() < .5 else (200, 190, 160))
        d.line((x, 892, x, 1023), fill=(8, 8, 8), width=2); x += bw
    a = np.asarray(im, float) / 255; g = step(noise(n, 1.9, 430), .5, .9); a = mix(a, a * C("8a7452"), g * .45)
    scr = step(noise(n, .6, 431, .08), .8, .86); a = mix(a, C("8d8d86"), scr * .2)
    lum = np.asarray(im.convert("L"), float) / 255
    save("Equipment", a, (noise(n, .4, 432) - .5) * .0002 + blur(lum, .7) * .00025, .5 + .2 * g, 0, metres=1)


ALL = {
    "WoodVarnish": wood_varnish, "WoodPine": wood_pine, "WoodOutdoor": wood_outdoor, "WoodFloor": wood_floor,
    "PaintGreen": lambda: painted_wood("PaintGreen", "5d6b57", wear=.55, seed=240),
    "PaintCream": lambda: painted_wood("PaintCream", "c9bfa3", wear=.4, seed=250),
    "PaintSiding": lambda: painted_wood("PaintSiding", "6e3227", under="7a6d5f", wear=1.15, seed=260, rough=.82),
    "Plaster": plaster, "Concrete": concrete, "ConcretePaint": concrete_paint, "Brick": brick, "FireBrick": firebrick, "RoofFelt": roof,
    "TileWall": lambda: tile("TileWall", 1024, 6, "c9cdc3", "b9c2b6", "6a655a", metres=.9),
    "TileFloor": lambda: tile("TileFloor", 1024, 8, "b8b2a0", "39413c", "3a352e", checker=True, metres=1.2, seed=105, dirt=.7),
    "CastIron": cast_iron, "MetalPaint": metal_paint, "Steel": lambda: metal_bare("Steel", "8d8f92", "c3c5c7", .3, 131, .25),
    "Galvanized": lambda: metal_bare("Galvanized", "6f7476", "9ba0a2", .55, 135, .6, False), "Enamel": enamel,
    "FabricTweed": lambda: fabric("FabricTweed", "5a4a2c", "8a7445", 90, 170), "FabricPlaid": lambda: fabric("FabricPlaid", "7e1a16", "14100f", 100, 175, plaid, metres=.5),
    "FabricLinen": lambda: fabric("FabricLinen", "b8ae98", "d2cab6", 128, 178, fade=.5), "Leather": leather, "Bark": bark, "LogEnd": log_end,
    "Wallpaper": wallpaper, "Blanket": blanket, "Rug": rug, "Pictures": pictures, "Equipment": equipment,
}
if __name__ == "__main__":
    for k in (sys.argv[1:] or ALL): ALL[k]()
