from pathlib import Path

from PIL import Image, ImageFilter
import numpy as np
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
src = ROOT / 'docs' / 'save-icon-source.jpg'
im = Image.open(src).convert('RGB')
a = np.asarray(im).astype(np.float32)
mx = a.max(axis=2)
bg = mx < 18
labels, count = ndimage.label(bg)
border_labels = set(labels[0, :]) | set(labels[-1, :]) | set(labels[:, 0]) | set(labels[:, -1])
border_labels.discard(0)
outer_bg = np.isin(labels, list(border_labels))
# Also remove isolated near-black pixels connected to outer background only.
ys, xs = np.where(~outer_bg)
pad = 8
x0, x1 = max(0, xs.min() - pad), min(a.shape[1], xs.max() + 1 + pad)
y0, y1 = max(0, ys.min() - pad), min(a.shape[0], ys.max() + 1 + pad)
size = max(x1 - x0, y1 - y0)
cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
sx0, sy0 = int(round(cx - size / 2)), int(round(cy - size / 2))
rgba = np.zeros((a.shape[0], a.shape[1], 4), dtype=np.uint8)
rgba[:, :, :3] = a.astype(np.uint8)
rgba[:, :, 3] = ((~outer_bg) * 255).astype(np.uint8)
img = Image.fromarray(rgba, 'RGBA')
crop = img.crop((sx0, sy0, sx0 + size, sy0 + size))
r, g, b, al = crop.split()
al = al.filter(ImageFilter.GaussianBlur(0.8))
crop = Image.merge('RGBA', (r, g, b, al))
out = crop.resize((256, 256), Image.LANCZOS)
out.save(ROOT / 'art' / 'save-icon.png')
print('wrote', ROOT / 'art' / 'save-icon.png', 'bounds', x0, y0, x1, y1, 'size', size)
