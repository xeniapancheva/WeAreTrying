"""Generates PS1-style low-res textures for the Village location.
Usage: python -I gen_textures.py <project_assets_dir> <out_dir>
"""
import sys, os, math
import numpy as np
from PIL import Image

ASSETS = sys.argv[1]
OUT = sys.argv[2]
os.makedirs(OUT, exist_ok=True)
RNG = np.random.default_rng(1337)

# ------------------------------------------------------------------ helpers

def tile_noise(size, cells, seed, smooth=True):
    """Tileable value noise in [0,1]."""
    r = np.random.default_rng(seed)
    g = r.random((cells, cells))
    xs = np.arange(size) / size * cells
    x0 = np.floor(xs).astype(int)
    t = xs - x0
    if smooth:
        t = t * t * (3 - 2 * t)
    x1 = (x0 + 1) % cells
    x0 %= cells
    # rows then cols
    a = g[x0][:, x0]
    b = g[x0][:, x1]
    c = g[x1][:, x0]
    d = g[x1][:, x1]
    ty = t[:, None]
    tx = t[None, :]
    return (a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty


def fbm(size, base_cells, octaves, seed, gain=0.5):
    out = np.zeros((size, size))
    amp, tot = 1.0, 0.0
    cells = base_cells
    for o in range(octaves):
        out += tile_noise(size, min(cells, size), seed + o * 101) * amp
        tot += amp
        amp *= gain
        cells *= 2
    return out / tot


def to_img(rgb):
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), 'RGB')


def to_rgba(rgba):
    return Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), 'RGBA')


def quant(img, colors=24):
    if img.mode == 'RGBA':
        a = img.split()[3]
        q = img.convert('RGB').quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')
        q.putalpha(a.point(lambda v: 255 if v > 127 else 0))
        return q
    return img.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')


def save(img, name, colors=24):
    img = quant(img, colors) if colors else img
    img.save(os.path.join(OUT, name + '.png'))
    return img


def colorize(v, c0, c1):
    v = v[..., None]
    return np.array(c0) * (1 - v) + np.array(c1) * v


def photo(name, size, tint=(1, 1, 1), bright=1.0, contrast=1.0, sat=1.0):
    im = Image.open(os.path.join(ASSETS, 'Materials/GroundTextures/Textures', name + 'BaseMap.jpg')).convert('RGB')
    im = im.resize((size, size), Image.Resampling.LANCZOS)
    a = np.asarray(im).astype(float)
    lum = a.mean(axis=2, keepdims=True)
    a = lum + (a - lum) * sat
    a = (a - 128) * contrast + 128
    a = a * bright * np.array(tint)
    return a

# 5x7 pixel font -----------------------------------------------------------
FONT = {
 'A': ["01110","10001","10001","11111","10001","10001","10001"],
 'B': ["11110","10001","10001","11110","10001","10001","11110"],
 'C': ["01110","10001","10000","10000","10000","10001","01110"],
 'D': ["11110","10001","10001","10001","10001","10001","11110"],
 'E': ["11111","10000","10000","11110","10000","10000","11111"],
 'F': ["11111","10000","10000","11110","10000","10000","10000"],
 'G': ["01110","10001","10000","10111","10001","10001","01111"],
 'H': ["10001","10001","10001","11111","10001","10001","10001"],
 'I': ["01110","00100","00100","00100","00100","00100","01110"],
 'K': ["10001","10010","10100","11000","10100","10010","10001"],
 'L': ["10000","10000","10000","10000","10000","10000","11111"],
 'M': ["10001","11011","10101","10101","10001","10001","10001"],
 'N': ["10001","11001","10101","10011","10001","10001","10001"],
 'O': ["01110","10001","10001","10001","10001","10001","01110"],
 'P': ["11110","10001","10001","11110","10000","10000","10000"],
 'R': ["11110","10001","10001","11110","10100","10010","10001"],
 'S': ["01111","10000","10000","01110","00001","00001","11110"],
 'T': ["11111","00100","00100","00100","00100","00100","00100"],
 'U': ["10001","10001","10001","10001","10001","10001","01110"],
 'V': ["10001","10001","10001","10001","10001","01010","00100"],
 'W': ["10001","10001","10001","10101","10101","10101","01010"],
 'Y': ["10001","10001","01010","00100","00100","00100","00100"],
 '0': ["01110","10001","10011","10101","11001","10001","01110"],
 '1': ["00100","01100","00100","00100","00100","00100","01110"],
 '3': ["11110","00001","00001","01110","00001","00001","11110"],
 '4': ["00010","00110","01010","10010","11111","00010","00010"],
 '.': ["00000","00000","00000","00000","00000","01100","01100"],
 '!': ["00100","00100","00100","00100","00100","00000","00100"],
 ' ': ["00000"]*7,
}

def draw_text(a, text, x, y, color, scale=1):
    for ch in text:
        g = FONT.get(ch, FONT[' '])
        for j, row in enumerate(g):
            for i, bit in enumerate(row):
                if bit == '1':
                    a[y + j * scale:y + (j + 1) * scale, x + i * scale:x + (i + 1) * scale] = color
        x += 6 * scale
    return a

def text_width(text, scale=1):
    return len(text) * 6 * scale - scale

# ------------------------------------------------------------------ ground (from photos)
g = photo('Grass', 64, tint=(0.80, 0.95, 0.78), bright=0.85, contrast=1.25, sat=0.75)
save(to_img(g), 'T_Grass', 20)

m = photo('Mud', 64, tint=(1.0, 0.92, 0.85), bright=1.15, contrast=1.1, sat=0.8)
save(to_img(m), 'T_Mud', 16)

d = photo('DirtyGround', 64, tint=(0.95, 0.88, 0.78), bright=0.9, contrast=1.3, sat=1.2)
# blend dirt + mud for the village path
dm = 0.55 * d + 0.45 * photo('Mud', 64, bright=1.3, contrast=1.0, sat=0.6)
save(to_img(dm), 'T_DirtPath', 16)

gr = photo('Gravel', 64, tint=(0.9, 0.86, 0.80), bright=0.72, contrast=1.9, sat=0.6)
gr *= (0.7 + 0.5 * fbm(64, 8, 3, 77))[..., None]
for _ in range(60):
    yx = RNG.integers(0, 63, 2); gr[yx[0]:yx[0]+2, yx[1]:yx[1]+2] *= 0.55
save(to_img(gr), 'T_Gravel', 12)

lv = photo('Leaves', 64, tint=(0.95, 0.85, 0.7), bright=0.9, contrast=1.2, sat=0.85)
save(to_img(lv), 'T_Leaves', 20)

# ------------------------------------------------------------------ cobblestone (voronoi, tileable)
def cobble(size=64, n=22, seed=3, base=(118, 112, 104), var=26, mortar=(46, 44, 40)):
    r = np.random.default_rng(seed)
    pts = r.random((n, 2)) * size
    cols = np.array(base) + r.integers(-var, var, (n, 1))
    yy, xx = np.mgrid[0:size, 0:size].astype(float)
    best = np.full((size, size), 1e9)
    second = np.full((size, size), 1e9)
    idx = np.zeros((size, size), int)
    for k, (px, py) in enumerate(pts):
        dx = np.abs(xx - px); dx = np.minimum(dx, size - dx)
        dy = np.abs(yy - py); dy = np.minimum(dy, size - dy)
        dd = np.sqrt(dx * dx + dy * dy)
        upd = dd < best
        second = np.where(upd, best, np.minimum(second, dd))
        idx = np.where(upd, k, idx)
        best = np.where(upd, dd, best)
    edge = second - best
    rgb = cols[idx].astype(float)
    shade = np.clip(edge / 4.0, 0, 1)[..., None]
    rgb = rgb * (0.65 + 0.35 * shade)
    rgb = rgb * (0.85 + 0.3 * fbm(size, 8, 3, seed + 5)[..., None])
    rgb = np.where((edge < 1.3)[..., None], np.array(mortar), rgb)
    return rgb

save(to_img(cobble()), 'T_Cobble', 16)

# ------------------------------------------------------------------ wooden planks
def planks(size=64, boards=8, vertical=False, seed=7, base=(112, 92, 72), var=0.18, gap=(34, 26, 20)):
    r = np.random.default_rng(seed)
    h = size // boards
    grain = fbm(size, 4, 4, seed)  # base
    streak = tile_noise(size, 32, seed + 3)
    rgb = np.zeros((size, size, 3))
    for b in range(boards):
        tint = 1.0 + r.uniform(-var, var)
        hue = np.array(base) * tint * np.array([1, r.uniform(0.95, 1.05), r.uniform(0.9, 1.08)])
        y0, y1 = b * h, (b + 1) * h
        # horizontal grain: stretch noise along x
        gx = tile_noise(size, 4, seed + 50 + b)[0:h, :] * 0.25 + tile_noise(size, 64, seed + 70 + b)[0:h, :] * 0.25
        gy = np.linspace(0, 1, h)[:, None]
        shade = 0.82 + gx + 0.08 * np.sin(gy * math.pi)
        rgb[y0:y1] = hue * shade[..., None]
        rgb[y1 - 1] = gap
        rgb[y0] = rgb[y0] * 1.12
        # knot
        if r.random() < 0.5:
            kx, ky = r.integers(4, size - 4), r.integers(y0 + 2, y1 - 2)
            rgb[ky - 1:ky + 1, kx - 2:kx + 2] *= 0.6
        # nails
        for nx in (2, size // 2 + 1):
            rgb[y0 + h // 2, nx] = (40, 36, 34)
    rgb *= (0.85 + 0.3 * fbm(size, 4, 3, seed + 99))[..., None]
    if vertical:
        rgb = np.transpose(rgb, (1, 0, 2))
    return rgb

save(to_img(planks()), 'T_PlanksWall', 20)
save(to_img(planks(vertical=True, seed=11, base=(96, 84, 70), boards=6)), 'T_PlanksVertical', 20)
save(to_img(planks(seed=21, base=(70, 54, 42), boards=4, var=0.1, gap=(22, 16, 12))), 'T_WoodDark', 16)
save(to_img(planks(seed=31, base=(122, 108, 90), boards=8, var=0.22)), 'T_Floor', 16)

# ------------------------------------------------------------------ plaster
def plaster(size=64, seed=5):
    n = fbm(size, 4, 5, seed)
    rgb = colorize(n, (150, 140, 120), (196, 188, 168))
    stains = fbm(size, 3, 3, seed + 9)
    rgb *= (1 - np.clip((stains - 0.55) * 2.2, 0, 0.45))[..., None] * np.array([1, 0.97, 0.9])
    r = np.random.default_rng(seed)
    for _ in range(5):  # cracks
        x, y = r.integers(0, size, 2)
        for _ in range(r.integers(8, 22)):
            rgb[y % size, x % size] = (88, 82, 72)
            x += r.integers(-1, 2); y += r.integers(0, 2)
    for _ in range(4):  # exposed patches
        x, y = r.integers(0, size, 2)
        w, h = r.integers(3, 8), r.integers(2, 5)
        ys = np.arange(y, y + h) % size; xs = np.arange(x, x + w) % size
        rgb[np.ix_(ys, xs)] = (124, 96, 78)
    return rgb

save(to_img(plaster()), 'T_Plaster', 20)

# ------------------------------------------------------------------ stone blocks (foundation / well)
def stones(size=64, rows=5, seed=13, base=(108, 104, 98), mortar=(40, 38, 36), var=22):
    r = np.random.default_rng(seed)
    rgb = np.zeros((size, size, 3)); rgb[:] = mortar
    h = size / rows
    for j in range(rows):
        y0 = int(round(j * h)); y1 = int(round((j + 1) * h))
        x = r.integers(0, 10)
        while x < size + 10:
            w = r.integers(9, 18)
            col = np.array(base) + r.integers(-var, var)
            for yy in range(y0 + 1, y1 - 1):
                for xx in range(x + 1, x + w - 1):
                    rgb[yy % size, xx % size] = col
            x += w
    rgb *= (0.75 + 0.45 * fbm(size, 8, 3, seed + 1))[..., None]
    return rgb

save(to_img(stones()), 'T_StoneWall', 16)
save(to_img(stones(rows=4, seed=17, base=(96, 98, 92), var=18)), 'T_WellStone', 16)

# ------------------------------------------------------------------ roofs
def shingles(size=64, rows=8, seed=23, base=(84, 70, 66), var=0.22):
    r = np.random.default_rng(seed)
    rgb = np.zeros((size, size, 3))
    h = size // rows
    for j in range(rows):
        y0, y1 = j * h, (j + 1) * h
        off = (j % 2) * 4
        x = -off
        while x < size:
            w = r.integers(6, 11)
            col = np.array(base) * (1 + r.uniform(-var, var))
            for yy in range(y0, y1):
                t = (yy - y0) / h
                for xx in range(x, x + w):
                    rgb[yy, xx % size] = col * (0.7 + 0.45 * t)
            rgb[y0:y1, x % size] = col * 0.45
            x += w
        rgb[y1 - 1] *= 0.5
    rgb *= (0.8 + 0.35 * fbm(size, 4, 3, seed + 3))[..., None]
    moss = fbm(size, 4, 3, seed + 8)
    mask = (moss > 0.62)[..., None]
    rgb = np.where(mask, rgb * np.array([0.75, 0.95, 0.65]), rgb)
    return rgb

save(to_img(shingles()), 'T_RoofShingles', 20)

def corrugated(size=64, seed=29):
    x = np.arange(size)
    ridge = 0.75 + 0.25 * np.sin(x / size * math.pi * 2 * 8)
    rgb = np.ones((size, size, 3)) * np.array([112, 112, 116]) * ridge[None, :, None]
    rust = fbm(size, 4, 4, seed)
    streak = tile_noise(size, 8, seed + 2)
    rr = np.clip((rust * 0.7 + streak * 0.3 - 0.45) * 3, 0, 1)[..., None]
    rgb = rgb * (1 - rr) + np.array([120, 64, 36]) * ridge[None, :, None] * rr
    return rgb

save(to_img(corrugated()), 'T_RoofMetal', 16)

# ------------------------------------------------------------------ door (64x128)
def door(seed=41):
    w, h = 64, 128
    r = np.random.default_rng(seed)
    pl = planks(size=128, boards=5, vertical=True, seed=seed, base=(92, 70, 52), var=0.12)
    rgb = pl[:, 32:96].copy()
    frame = (50, 38, 30)
    rgb[:, :3] = frame; rgb[:, -3:] = frame; rgb[:3] = frame
    for ry in (18, 64, 108):  # rails
        rgb[ry - 4:ry + 4, 3:-3] = np.array([78, 60, 46]) * (0.9 + 0.2 * r.random())
        rgb[ry + 4, 3:-3] = (36, 28, 22)
    for i in range(3, 61):  # diagonal brace
        y = int(104 - (i - 3) * (82 / 58))
        rgb[y - 3:y + 3, i] = (82, 63, 48)
    rgb[66:72, 50:54] = (30, 30, 32)  # handle
    rgb[68, 49:55] = (70, 70, 72)
    rgb *= (0.85 + 0.25 * fbm(128, 4, 3, seed + 1)[:, 32:96])[..., None]
    return rgb

save(to_img(door()), 'T_Door', 20)

# ------------------------------------------------------------------ windows (64x64)
def window(kind, seed=51):
    s = 64
    rgb = np.zeros((s, s, 3))
    frame = np.array([86, 72, 58])
    if kind == 'dark':
        yy = np.linspace(0, 1, s)[:, None]
        glass = np.array([22, 28, 40]) * (1 - yy[..., None] * 0.3)
        rgb[:] = glass
        # faint reflection streaks
        for k in range(3):
            for i in range(14):
                x = 8 + k * 18 + i; y = 50 - i * 2
                if 0 <= x < s and 0 <= y < s:
                    rgb[y:y + 2, x] = (52, 62, 80)
    elif kind == 'lit':
        yy = np.linspace(0, 1, s)[:, None, None]
        rgb[:] = np.array([255, 196, 110]) * (1 - yy * 0.25)
        # curtains silhouette at the sides
        for y in range(s):
            cw = 10 + int(3 * math.sin(y / 5.0))
            rgb[y, :cw] = (150, 70, 40)
            rgb[y, s - cw:] = (150, 70, 40)
    elif kind == 'boarded':
        rgb[:] = (14, 14, 18)
        pl = planks(size=64, boards=4, seed=seed + 7, base=(104, 86, 66), var=0.2)
        for j, (y0, ang) in enumerate([(8, 0.18), (28, -0.12), (46, 0.08)]):
            for x in range(s):
                y = int(y0 + (x - 32) * ang)
                rgb[max(0, y):min(s, y + 11), x] = pl[(j * 16 + np.arange(max(0, y), min(s, y + 11)) - y) % 64, x]
                if 0 <= y + 11 < s:
                    rgb[y + 11, x] = (20, 16, 14)
    # frame + mullions
    rgb[:4] = frame; rgb[-4:] = frame * 0.8; rgb[:, :4] = frame; rgb[:, -4:] = frame * 0.9
    if kind != 'boarded':
        rgb[30:34, :] = frame
        rgb[:, 30:34] = frame
    rgb *= (0.9 + 0.2 * fbm(s, 4, 2, seed))[..., None]
    return rgb

save(to_img(window('dark')), 'T_WindowDark', 16)
save(to_img(window('lit')), 'T_WindowLit', 16)
save(to_img(window('boarded')), 'T_WindowBoarded', 16)

# ------------------------------------------------------------------ trees
def bark(size=64, seed=61):
    r = np.random.default_rng(seed)
    v = np.zeros((size, size))
    x = 0
    while x < size:
        w = r.integers(3, 7)
        base = r.uniform(0.45, 0.85)
        col = base * (0.75 + 0.5 * np.repeat(tile_noise(size, 8, seed + x)[:, :1], 1, 1))
        v[:, x:x + w] = col
        v[:, x] *= 0.35
        x += w
    # horizontal cracks
    for _ in range(18):
        cx, cy = r.integers(0, size, 2)
        v[cy, cx:cx + r.integers(2, 5)] *= 0.4
    v *= 0.8 + 0.3 * tile_noise(size, 16, seed + 9)
    return colorize(np.clip(v, 0, 1), (22, 18, 16), (110, 94, 78))

save(to_img(bark()), 'T_Bark', 16)

def pine(size=64, seed=71):
    r = np.random.default_rng(seed)
    rgb = np.zeros((size, size, 3)); rgb[:] = (18, 30, 22)
    for _ in range(420):
        x, y = r.integers(0, size, 2)
        L = r.integers(3, 8)
        dx = r.choice([-1, 1])
        col = np.array([34, 62, 40]) * r.uniform(0.7, 1.5)
        for i in range(L):
            rgb[(y + i) % size, (x + dx * (i // 2)) % size] = col
    rgb *= (0.8 + 0.35 * fbm(size, 4, 2, seed + 1))[..., None]
    return rgb

save(to_img(pine()), 'T_Pine', 16)

def grass_tuft(size=64, seed=81):
    r = np.random.default_rng(seed)
    a = np.zeros((size, size, 4))
    for _ in range(26):
        x0 = r.integers(4, size - 4)
        h = r.integers(size // 3, size - 4)
        lean = r.uniform(-0.35, 0.35)
        col = np.array([70, 92, 56]) * r.uniform(0.6, 1.25)
        for i in range(h):
            x = int(x0 + lean * i * i / h)
            y = size - 1 - i
            if 0 <= x < size:
                c = col * (0.55 + 0.6 * i / h)
                a[y, x, :3] = c; a[y, x, 3] = 255
                if i < h * 0.4 and x + 1 < size:
                    a[y, x + 1, :3] = c * 0.8; a[y, x + 1, 3] = 255
    return a

save(to_rgba(grass_tuft()), 'T_GrassTuft', 12)

def dead_branches(size=64, seed=85):
    r = np.random.default_rng(seed)
    a = np.zeros((size, size, 4))
    def branch(x, y, ang, length, depth):
        for i in range(int(length)):
            xi, yi = int(x), int(y)
            if 0 <= xi < size and 0 <= yi < size:
                a[yi, xi, :3] = (40, 34, 30); a[yi, xi, 3] = 255
            x += math.cos(ang); y -= math.sin(ang)
        if depth > 0:
            for s_ in (-1, 1):
                branch(x, y, ang + s_ * r.uniform(0.3, 0.8), length * r.uniform(0.5, 0.75), depth - 1)
    branch(size / 2, size - 1, math.pi / 2, 22, 4)
    return a

save(to_rgba(dead_branches()), 'T_DeadBranches', 8)

# ------------------------------------------------------------------ misc
def rust_paint(size=64, seed=91, paint=(92, 30, 26)):
    rust = fbm(size, 4, 5, seed)
    rr = np.clip((rust - 0.5) * 3, 0, 1)[..., None]
    rgb = np.array(paint) * (1 - rr) + np.array([110, 66, 40]) * rr
    rgb *= (0.8 + 0.3 * fbm(size, 8, 2, seed + 1))[..., None]
    return rgb

save(to_img(rust_paint()), 'T_CarPaint', 16)
save(to_img(rust_paint(seed=95, paint=(70, 72, 76))), 'T_MetalRust', 16)

def paper(w=128, h=128, seed=101):
    n = fbm(128, 4, 5, seed)[:h, :w]
    rgb = colorize(n, (196, 182, 150), (226, 214, 184))
    yy, xx = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    rgb *= np.clip(0.7 + edge / 20.0, 0.7, 1.0)[..., None]
    stain = fbm(128, 3, 3, seed + 3)[:h, :w]
    rgb *= (1 - np.clip((stain - 0.6) * 2, 0, 0.3))[..., None] * np.array([1, 0.95, 0.85])
    return rgb

pp = paper()
save(to_img(pp), 'T_Paper', 24)

# notice: paper with header + scribble lines (text is shown on the UI when read)
nt = paper(seed=103)
draw_text(nt, 'NOTICE', (128 - text_width('NOTICE', 2)) // 2, 10, (40, 28, 24), 2)
r = np.random.default_rng(7)
for ly in range(34, 116, 7):
    x = 12
    while x < 116:
        wl = r.integers(4, 14)
        nt[ly:ly + 2, x:min(x + wl, 116)] = (70, 60, 54)
        x += wl + 3
nt[30:32, 12:116] = (90, 40, 34)
save(to_img(nt), 'T_Notice', 16)

# missing poster with a girl's face
mp = paper(seed=107)
draw_text(mp, 'MISSING', (128 - text_width('MISSING', 2)) // 2, 8, (120, 26, 22), 2)
# photo box
mp[28:92, 32:96] = (60, 58, 56)
cy, cx = 56, 64
yy, xx = np.mgrid[28:92, 32:96]
face = ((xx - cx) / 13.0) ** 2 + ((yy - cy) / 16.0) ** 2 < 1
hair = (((xx - cx) / 19.0) ** 2 + ((yy - cy + 4) / 22.0) ** 2 < 1) & ~face
mp[28:92, 32:96][hair] = (34, 26, 22)
mp[28:92, 32:96][face] = (170, 150, 132)
mp[52:55, 58:61] = (20, 18, 18); mp[52:55, 67:70] = (20, 18, 18)
mp[64, 60:68] = (90, 60, 56)
body = (yy > 76) & (np.abs(xx - cx) < 20)
mp[28:92, 32:96][body] = (120, 40, 40)
draw_text(mp, 'MIRA', (128 - text_width('MIRA', 2)) // 2, 98, (40, 28, 24), 2)
for ly in (116, 121):
    mp[ly:ly + 2, 24:104] = (80, 70, 62)
save(to_img(mp), 'T_PosterMissing', 24)

# post office sign 128x32
sg = planks(size=128, boards=2, seed=111, base=(70, 64, 56), var=0.05)[:32].copy()
draw_text(sg, 'POST', (128 - text_width('POST', 3)) // 2 , 6, (214, 200, 166), 3)
sg[:2] = (30, 24, 20); sg[-2:] = (30, 24, 20); sg[:, :2] = (30, 24, 20); sg[:, -2:] = (30, 24, 20)
save(to_img(sg), 'T_SignPost', 12)

# village sign 128x32
vs = planks(size=128, boards=2, seed=113, base=(84, 70, 56), var=0.05)[:32].copy()
draw_text(vs, 'ASHGROVE', (128 - text_width('ASHGROVE', 2)) // 2, 9, (200, 190, 170), 2)
vs[:2] = (30, 24, 20); vs[-2:] = (30, 24, 20)
save(to_img(vs), 'T_SignVillage', 12)

# doll
df = np.zeros((32, 32, 3)); df[:] = (214, 196, 178)
yy, xx = np.mgrid[0:32, 0:32]
df[(np.abs(xx - 10) <= 2) & (np.abs(yy - 14) <= 2)] = (12, 10, 10)
df[(np.abs(xx - 21) <= 2) & (np.abs(yy - 14) <= 2)] = (12, 10, 10)
df[22, 11:21] = (110, 40, 40)
for x in range(11, 21, 2): df[21:24, x] = (110, 40, 40)
df[18:20, 6:9] = (200, 120, 120); df[18:20, 23:26] = (200, 120, 120)
df[0:6] = (70, 46, 30)  # hair band
save(to_img(df), 'T_DollFace', 12)

dd = np.zeros((32, 32, 3))
check = ((xx // 4 + yy // 4) % 2)[..., None]
dd[:] = np.array([132, 40, 44]) * (1 - check) + np.array([172, 150, 130]) * check
dd *= (0.75 + 0.35 * fbm(32, 4, 2, 5)[..., None])
save(to_img(dd), 'T_DollDress', 12)

# figure (the thing in the village)
ff = np.zeros((32, 32, 3)); ff[:] = (178, 172, 160)
ff *= (0.8 + 0.3 * fbm(32, 4, 2, 9)[..., None])
eye = lambda cx: (((xx - cx) / 3.2) ** 2 + ((yy - 13) / 4.6) ** 2) < 1
ff[eye(10)] = (4, 4, 4); ff[eye(22)] = (4, 4, 4)
mouth = (((xx - 16) / 4.0) ** 2 + ((yy - 24) / 3.0) ** 2) < 1
ff[mouth] = (10, 4, 4)
for x in range(7, 26, 3): ff[20:22, x] = (60, 40, 36)
save(to_img(ff), 'T_FigureFace', 10)

fc = fbm(32, 4, 4, 13)
fcr = colorize(fc, (8, 8, 10), (40, 38, 40))
for x in range(0, 32, 5): fcr[:, x] *= 0.6
save(to_img(fcr), 'T_FigureCloth', 8)

# well rope/wood bucket => reuse planks; lamp glass
lg = np.zeros((16, 16, 3)); lg[:] = (255, 200, 120)
save(to_img(lg), 'T_LampGlass', 4)

print('done', sorted(os.listdir(OUT)))
