"""PS1-style post for the menu key art: grading, 15-bit ordered dither, scanlines, vignette, 4x nearest upscale."""
import sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
a = np.asarray(Image.open(src).convert('RGB')).astype(float) / 255.0
a = np.clip((a - 0.5) * 1.08 + 0.5 + 0.02, 0, 1)
l = a @ np.array([0.299, 0.587, 0.114])
a += np.array([0.02, 0.05, 0.1]) * (1 - np.clip(l * 2, 0, 1))[..., None]
h, w, _ = a.shape
yy, xx = np.mgrid[0:h, 0:w]
vig = 1 - 0.55 * (((xx / w - 0.5) * 1.6) ** 2 + ((yy / h - 0.45) * 1.9) ** 2)
a *= np.clip(vig, 0.25, 1)[..., None]
a *= (1 - 0.35 * np.clip((yy / h - 0.55) / 0.45, 0, 1))[..., None]  # darker lower half for the buttons
M = np.array([[-4, 0, -3, 1], [2, -2, 3, -1], [-3, 1, -4, 0], [3, -1, 2, -2]], float)
dm = np.tile(M, (h // 4 + 1, w // 4 + 1))[:h, :w]
c8 = np.clip(a, 0, 1) * 255 + dm[..., None]
c8 = np.clip(np.floor(c8 / 8 + 0.5) * 8, 0, 255)
big = np.repeat(np.repeat(c8, 4, axis=0), 4, axis=1)
rows = (np.arange(big.shape[0]) % 4)
big *= np.where(rows == 3, 0.86, 1.0)[:, None, None]
Image.fromarray(big.astype(np.uint8)).save(dst)
print("key art", big.shape)
