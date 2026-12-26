"""Painted face / eye / hair textures for the Blender models.
Faces are painted in 'unit head' coordinates: x,z in [-1,1] (front view, +x = viewer's right, +z = up).
Usage: python gen_faces.py <out_dir>
"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
SS = 4  # supersampling
rng = np.random.default_rng(11)


def to_px(x, z, W):
    return ((x * 0.5 + 0.5) * W, (1 - (z * 0.5 + 0.5)) * W)


def noise_field(W, scale, octaves=4, seed=0):
    r = np.random.default_rng(seed)
    out = np.zeros((W, W))
    amp = 1.0; tot = 0
    for o in range(octaves):
        n = max(2, int(scale * 2 ** o))
        g = r.random((n + 1, n + 1))
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((W, W), Image.Resampling.BICUBIC)
        out += np.asarray(img).astype(float) / 255 * amp; tot += amp; amp *= 0.5
    return out / tot


def radial(W, cx, cz, rx, rz, power=2.0):
    ys, xs = np.mgrid[0:W, 0:W]
    px, py = to_px(cx, cz, W)
    d = np.sqrt(((xs - px) / (rx * W / 2)) ** 2 + ((ys - py) / (rz * W / 2)) ** 2)
    return np.clip(1 - d, 0, 1) ** power


def blend(img, color, mask):
    return img * (1 - mask[..., None]) + np.array(color, float) * mask[..., None]


def save(arr, name, size):
    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    im = im.resize((size, size) if isinstance(size, int) else size, Image.Resampling.LANCZOS)
    im.save(os.path.join(OUT, name))


def draw_layer(W, fn):
    """Draw with PIL on a supersampled mask layer, return float mask [0,1] at W."""
    lay = Image.new('L', (W * SS, W * SS), 0)
    d = ImageDraw.Draw(lay)
    fn(d, W * SS)
    lay = lay.resize((W, W), Image.Resampling.LANCZOS)
    return np.asarray(lay).astype(float) / 255


# ============================================================ antique porcelain doll face
def doll_face(W=512):
    n = noise_field(W, 4, 5, 1)
    base = np.array([236, 224, 210], float)
    img = np.ones((W, W, 3)) * base * (0.93 + 0.1 * n[..., None])
    # subtle shading to the sides
    ys, xs = np.mgrid[0:W, 0:W]
    edge = np.clip((np.abs(xs / W - 0.5) * 2) ** 3, 0, 1)
    img = blend(img, (190, 170, 155), edge * 0.5)
    # blush
    for sx in (-1, 1):
        img = blend(img, (226, 120, 118), radial(W, 0.46 * sx, -0.25, 0.26, 0.2, 1.6) * 0.55)
    img = blend(img, (226, 140, 128), radial(W, 0, -0.08, 0.1, 0.1, 2) * 0.25)  # nose tip
    # eye area: soft eyeshadow + painted upper lid line + lashes
    for sx in (-1, 1):
        img = blend(img, (170, 125, 120), radial(W, 0.38 * sx, 0.12, 0.25, 0.17, 1.5) * 0.35)
        def lid(d, S, sx=sx):
            pts = []
            for i in range(21):
                t = i / 20
                x = 0.38 * sx + (t - 0.5) * 0.36
                z = 0.12 + 0.11 * math.sin(math.pi * t) - 0.02
                pts.append(to_px(x, z, S))
            d.line(pts, fill=255, width=int(S * 0.012))
            for i in range(2, 19, 2):  # lashes
                t = i / 20
                x = 0.38 * sx + (t - 0.5) * 0.36
                z = 0.12 + 0.11 * math.sin(math.pi * t) - 0.02
                ang = (t - 0.5) * 1.4 * sx
                x2 = x + math.sin(ang) * 0.05 * sx; z2 = z + 0.07
                d.line([to_px(x, z, S), to_px(x2, z2, S)], fill=255, width=int(S * 0.005))
            # lower lid hint
            pts = [to_px(0.38 * sx + (i / 10 - 0.5) * 0.28, 0.0 - 0.05 * math.sin(math.pi * i / 10), S) for i in range(11)]
            d.line(pts, fill=120, width=int(S * 0.005))
        img = blend(img, (45, 28, 25), draw_layer(W, lid))
        # brows: thin arch
        def brow(d, S, sx=sx):
            pts = [to_px(0.38 * sx + (i / 14 - 0.5) * 0.42, 0.42 + 0.06 * math.sin(math.pi * i / 14) - (i / 14 - 0.5) * 0.05 * sx, S) for i in range(15)]
            d.line(pts, fill=255, width=int(S * 0.012))
        img = blend(img, (110, 70, 50), draw_layer(W, brow) * 0.85)
    # rosebud lips
    def lips(d, S):
        c = to_px(0, -0.43, S)
        w, h = S * 0.06, S * 0.022
        d.ellipse([c[0] - w, c[1] - h * 0.2, c[0] + w, c[1] + h * 1.4], fill=255)  # lower lip
        for sx in (-1, 1):
            d.ellipse([c[0] + (sx * 0.55 - 0.55) * w, c[1] - h * 1.4, c[0] + (sx * 0.55 + 0.55) * w, c[1] + h * 0.4], fill=255)
    img = blend(img, (168, 34, 44), draw_layer(W, lips))
    def lipline(d, S):
        c = to_px(0, -0.43, S)
        d.line([(c[0] - S * 0.05, c[1]), (c[0] + S * 0.05, c[1])], fill=255, width=int(S * 0.004))
    img = blend(img, (90, 15, 20), draw_layer(W, lipline))
    # nostrils
    for sx in (-1, 1):
        img = blend(img, (150, 100, 95), radial(W, 0.06 * sx, -0.2, 0.025, 0.018, 1.0) * 0.7)
    # crack with a chipped hole across the left side of the face
    def crack(d, S):
        pts = [(-0.05, 0.95), (-0.12, 0.72), (-0.08, 0.6), (-0.2, 0.42), (-0.26, 0.3), (-0.22, 0.16), (-0.34, 0.02), (-0.4, -0.15), (-0.52, -0.3), (-0.5, -0.5)]
        d.line([to_px(x, z, S) for x, z in pts], fill=255, width=int(S * 0.007), joint='curve')
        d.line([to_px(x, z, S) for x, z in [(-0.2, 0.42), (-0.05, 0.38), (0.02, 0.3)]], fill=255, width=int(S * 0.005))
        d.line([to_px(x, z, S) for x, z in [(-0.4, -0.15), (-0.6, -0.12), (-0.7, -0.2)]], fill=255, width=int(S * 0.005))
    img = blend(img, (40, 30, 28), draw_layer(W, crack))
    def chip(d, S):
        pts = [(-0.24, 0.34), (-0.15, 0.36), (-0.12, 0.27), (-0.18, 0.2), (-0.27, 0.24)]
        d.polygon([to_px(x, z, S) for x, z in pts], fill=255)
    img = blend(img, (25, 18, 18), draw_layer(W, chip))
    # dark tear streaks from the eyes (water stains)
    def tears(d, S):
        for sx, x0 in ((1, 0.36), (-1, -0.33)):
            x = x0; z = -0.02; pts = []
            while z > -0.95:
                pts.append(to_px(x, z, S)); z -= 0.04; x += (rng.random() - 0.5) * 0.02
            d.line(pts, fill=255, width=int(S * 0.008))
    img = blend(img, (92, 82, 70), draw_layer(W, tears) * 0.55)
    # grime
    g = noise_field(W, 6, 4, 5)
    img = blend(img, (120, 100, 80), np.clip((g - 0.62) * 3, 0, 1) * 0.35)
    save(img, "DollFace.png", 512)


def eye(name, sclera, iris_col, pupil_col, iris_r=0.42, pupil_r=0.17, milky=False, W=256):
    img = np.ones((W, W, 3)) * np.array(sclera, float)
    n = noise_field(W, 8, 3, 3)
    img *= (0.94 + 0.1 * n[..., None])
    ys, xs = np.mgrid[0:W, 0:W]
    cx = cy = W / 2
    r = np.sqrt((xs - cx) ** 2 + (ys - cy) ** 2) / (W / 2)
    ang = np.arctan2(ys - cy, xs - cx)
    # red veins on the sclera
    def veins(d, S):
        for k in range(14):
            a = rng.random() * 2 * math.pi; rr = 0.95; pts = []
            x, y = S / 2 + math.cos(a) * rr * S / 2, S / 2 + math.sin(a) * rr * S / 2
            for i in range(9):
                pts.append((x, y)); a2 = a + math.pi + (rng.random() - 0.5) * 1.2
                x += math.cos(a2) * S * 0.035; y += math.sin(a2) * S * 0.035
            d.line(pts, fill=255, width=max(1, int(S * 0.006)))
    img = blend(img, (170, 60, 60) if not milky else (140, 80, 90), draw_layer(W, veins) * (0.6 if milky else 0.45))
    iris = np.clip((iris_r - r) * 60, 0, 1)
    streak = 0.75 + 0.25 * np.sin(ang * 40 + n * 6)
    icol = np.array(iris_col, float) * (0.7 + 0.4 * (r / iris_r))[..., None] * streak[..., None]
    img = img * (1 - iris[..., None]) + icol * iris[..., None]
    limbal = np.clip(1 - np.abs(r - iris_r) * 30, 0, 1) * (0.25 if milky else 0.8)
    img = blend(img, (25, 25, 30), limbal)
    pupil = np.clip((pupil_r - r) * 80, 0, 1)
    img = blend(img, pupil_col, pupil)
    if milky:
        img = blend(img, (225, 228, 222), np.clip(1 - r / 0.75, 0, 1) * 0.55)
    # specular highlight
    hl = np.clip(1 - np.sqrt((xs - W * 0.4) ** 2 + (ys - W * 0.38) ** 2) / (W * 0.07), 0, 1) ** 1.5
    img = blend(img, (255, 255, 255), hl * 0.9)
    save(img, name, 128)


# ============================================================ the drowned: face
def drowned_face(W=512):
    n = noise_field(W, 4, 5, 21)
    img = np.ones((W, W, 3)) * np.array([168, 176, 180], float) * (0.85 + 0.25 * n[..., None])
    ys, xs = np.mgrid[0:W, 0:W]
    # blotchy livor / rot
    b = noise_field(W, 3, 4, 22)
    img = blend(img, (110, 112, 124), np.clip((b - 0.55) * 2.5, 0, 1) * 0.6)
    # deep bruised sockets
    for sx in (-1, 1):
        img = blend(img, (70, 52, 70), radial(W, 0.36 * sx, 0.08, 0.42, 0.36, 1.2) * 0.75)
        img = blend(img, (12, 8, 12), radial(W, 0.36 * sx, 0.08, 0.26, 0.21, 0.8) * 0.95)
    # veins (dark purple branching lines) on temples, cheeks and forehead
    def veins(d, S):
        for k in range(26):
            x = rng.uniform(-0.95, 0.95); z = rng.uniform(-0.6, 0.9)
            if abs(x) < 0.15 and z < 0.2: continue
            a = rng.uniform(0, 2 * math.pi); pts = []
            for i in range(10):
                pts.append(to_px(x, z, S)); a += rng.uniform(-0.6, 0.6)
                x += math.cos(a) * 0.04; z += math.sin(a) * 0.04
            d.line(pts, fill=255, width=max(1, int(S * 0.004)))
    img = blend(img, (64, 52, 92), draw_layer(W, veins) * 0.6)
    # gaping mouth: cracked lips + black throat + a few teeth
    def mouth(d, S):
        c = to_px(0, -0.55, S)
        d.ellipse([c[0] - S * 0.11, c[1] - S * 0.14, c[0] + S * 0.11, c[1] + S * 0.15], fill=255)
    lipmask = draw_layer(W, mouth)
    img = blend(img, (96, 74, 88), np.clip(lipmask * 1.0, 0, 1))
    def throat(d, S):
        c = to_px(0, -0.56, S)
        d.ellipse([c[0] - S * 0.085, c[1] - S * 0.115, c[0] + S * 0.085, c[1] + S * 0.125], fill=255)
    img = blend(img, (6, 3, 5), draw_layer(W, throat))
    def teeth(d, S):
        c = to_px(0, -0.44, S)
        for i, dx in enumerate((-0.06, -0.025, 0.012, 0.05)):
            x0 = c[0] + dx * S * 0.5; w = S * 0.014; h = S * (0.018 + 0.01 * (i % 2))
            d.rectangle([x0 - w, c[1], x0 + w, c[1] + h], fill=255)
    img = blend(img, (178, 168, 130), draw_layer(W, teeth))
    def cracks(d, S):
        c = to_px(0, -0.55, S)
        for k in range(10):
            a = rng.uniform(0, 2 * math.pi)
            r0 = 0.1 + rng.uniform(0, 0.02)
            p0 = (c[0] + math.cos(a) * S * r0, c[1] + math.sin(a) * S * r0 * 1.3)
            p1 = (c[0] + math.cos(a) * S * (r0 + 0.025), c[1] + math.sin(a) * S * (r0 + 0.025) * 1.3)
            d.line([p0, p1], fill=255, width=max(1, int(S * 0.003)))
    img = blend(img, (40, 25, 35), draw_layer(W, cracks))
    # black water running from the eyes and mouth
    def drips(d, S):
        for x0, z0, ln in ((0.3, -0.05, 0.8), (0.42, -0.08, 0.5), (-0.35, -0.06, 0.9), (-0.27, -0.05, 0.4), (0.05, -0.68, 0.35), (-0.06, -0.7, 0.3)):
            x, z = x0, z0; pts = []
            while z > z0 - ln:
                pts.append(to_px(x, z, S)); z -= 0.03; x += rng.uniform(-0.008, 0.008)
            d.line(pts, fill=255, width=int(S * 0.009))
    img = blend(img, (10, 10, 12), draw_layer(W, drips) * 0.85)
    # nose shadows
    for sx in (-1, 1):
        img = blend(img, (95, 90, 100), radial(W, 0.08 * sx, -0.22, 0.04, 0.03, 1.0) * 0.8)
    img = blend(img, (130, 130, 140), radial(W, 0, 0.0, 0.07, 0.3, 1.5) * -0.0 + 0)
    # wet hair shadow along the top and sides
    edge = np.clip(1 - (1 - np.abs(xs / W - 0.5) * 2) * 3, 0, 1) * 0.6 + np.clip(1 - ys / (W * 0.25), 0, 1) * 0.7
    img = blend(img, (30, 30, 34), np.clip(edge, 0, 1) * 0.6)
    save(img, "DrownedFace.png", 512)


def hair_strands(name, W=256, H=512, base=(14, 14, 16), hi=(70, 70, 78), clumps=9, strands=170, seed=4):
    r = np.random.default_rng(seed)
    lay_c = Image.new('RGB', (W * SS, H * SS), (0, 0, 0)); lay_a = Image.new('L', (W * SS, H * SS), 0)
    dc = ImageDraw.Draw(lay_c); da = ImageDraw.Draw(lay_a)
    centers = r.uniform(0.08, 0.92, clumps)
    for s in range(strands):
        c = centers[r.integers(0, clumps)] + r.normal(0, 0.06)
        x = c * W * SS; y = 0
        length = r.uniform(0.75, 1.0) * H * SS
        wobble = r.uniform(0, 6.28); amp = r.uniform(2, 9) * SS; freq = r.uniform(0.006, 0.015) / SS
        width = r.uniform(1.0, 3.2) * SS
        t = r.random()
        col = tuple(int(base[i] + (hi[i] - base[i]) * t ** 3) for i in range(3))
        pts = []
        while y < length:
            pts.append((x + math.sin(y * freq + wobble) * amp, y)); y += 6 * SS
            x += r.normal(0, 0.15) * SS
        for i in range(len(pts) - 1):
            fade = 1 - i / len(pts)
            wv = max(1, int(width * (0.4 + 0.6 * fade)))
            dc.line([pts[i], pts[i + 1]], fill=col, width=wv)
            da.line([pts[i], pts[i + 1]], fill=int(255 * min(1, fade * 2.2)), width=wv)
    img = lay_c.resize((W, H), Image.Resampling.LANCZOS)
    a = lay_a.resize((W, H), Image.Resampling.LANCZOS)
    img.putalpha(a)
    img.save(os.path.join(OUT, name))


def key_tag(W=256, H=160):
    img = Image.new('RGB', (W, H), (214, 200, 166))
    d = ImageDraw.Draw(img)
    n = noise_field(256, 6, 3, 9)[:H, :W]
    arr = np.asarray(img).astype(float) * (0.88 + 0.16 * n[..., None])
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(img)
    d.ellipse([18, H / 2 - 12, 42, H / 2 + 12], outline=(120, 100, 70), width=4)
    # hand-lettered "POST OFFICE"
    from PIL import ImageFont
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/segoepr.ttf", 34)
    except Exception:
        f = ImageFont.load_default()
    d.text((60, H / 2 - 40), "Post", fill=(50, 35, 30), font=f)
    d.text((60, H / 2 + 2), "Office", fill=(50, 35, 30), font=f)
    img.save(os.path.join(OUT, "KeyTag.png"))


doll_face()
eye("DollEye.png", (232, 228, 218), (96, 128, 150), (10, 10, 12), iris_r=0.52, pupil_r=0.2)
drowned_face()
eye("DrownedEye.png", (200, 204, 198), (150, 155, 150), (210, 212, 205), iris_r=0.3, pupil_r=0.06, milky=True)
hair_strands("DrownedHair.png")
hair_strands("DollHairStrands.png", base=(70, 36, 18), hi=(170, 110, 60), clumps=12, strands=200, seed=8)
key_tag()
print("faces done", sorted(os.listdir(OUT)))
