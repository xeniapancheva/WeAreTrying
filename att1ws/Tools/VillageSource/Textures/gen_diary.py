"""Handwritten diary page. The Note quad maps u -> short side, v -> long side with text running along -v,
so the landscape page is rotated 90 degrees clockwise into the texture."""
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

out = sys.argv[1]
W, H = 1000, 600
rng = np.random.default_rng(3)
base = np.ones((H, W, 3)) * np.array([206, 190, 156], float)
n = Image.fromarray((rng.random((12, 20)) * 255).astype(np.uint8)).resize((W, H), Image.Resampling.BICUBIC)
base *= (0.88 + 0.2 * np.asarray(n)[..., None] / 255)
yy, xx = np.mgrid[0:H, 0:W]
edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
base *= np.clip(0.72 + edge / 140.0, 0.72, 1.0)[..., None]
img = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
for y in range(112, H - 40, 58):  # faint ruled lines
    d.line([(40, y), (W - 40, y)], fill=(160, 150, 140), width=2)
try:
    f = ImageFont.truetype("C:/Windows/Fonts/segoepr.ttf", 40)
    fb = ImageFont.truetype("C:/Windows/Fonts/segoeprb.ttf", 46)
except Exception:
    f = fb = ImageFont.load_default()
ink = (42, 30, 34)
d.text((60, 30), "April 14", fill=ink, font=fb)
lines = ["We could not get Mira out of the well.",
         "She calls every night, always on the",
         "post office telephone.",
         "I locked her doll in the shed.",
         "NEVER give it back to her."]
y = 112
for i, l in enumerate(lines):
    d.text((60 + (i % 2) * 6, y), l, fill=ink if i < 4 else (90, 20, 20), font=fb if i == 4 else f)
    y += 58
d.text((W - 170, H - 95), "- W.", fill=ink, font=f)
# water stain + smudges
st = Image.new('L', (W, H), 0); sd = ImageDraw.Draw(st)
sd.ellipse([W - 360, H - 250, W - 60, H + 40], fill=120)
st = st.filter(ImageFilter.GaussianBlur(40))
arr = np.asarray(img).astype(float)
arr *= (1 - np.asarray(st)[..., None] / 255 * 0.35)
img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
img = img.resize((500, 300), Image.Resampling.LANCZOS).rotate(-90, expand=True)
img.save(os.path.join(out, "T_DiaryPage.png"))
print("diary page", img.size)
