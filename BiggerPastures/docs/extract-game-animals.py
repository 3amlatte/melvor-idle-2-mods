"""Crop the in-game cow/pig/bee art from the Melvor 2 wiki cards."""

from PIL import Image, ImageDraw, ImageFilter
import pathlib
import numpy as np

ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC = ROOT / "dist" / "wiki-art"
OUT = ROOT / "BiggerPastures" / "docs" / "game-animals"
OUT.mkdir(parents=True, exist_ok=True)

CROPS = {
    "cow": (775, 292, 1130, 580),
    "sheep": (735, 285, 1115, 585),
    "pig": (715, 314, 1135, 580),
    "bee": (765, 268, 1135, 585),
}


def extract(name, box):
    im = Image.open(SRC / f"{name}.jpg").convert("RGB").crop(box)
    arr = np.asarray(im).astype(np.float32)

    lum = arr.mean(axis=2)
    blue = np.clip((arr[:, :, 2] - arr[:, :, 0]) / 70.0, 0, 1)
    dark = np.clip((118 - lum) / 90.0, 0, 1)
    mask = (blue * dark)[..., None] * 0.9

    warm = np.array([24, 18, 12], dtype=np.float32)
    arr = arr * (1 - mask) + warm * mask

    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = arr.mean(axis=2)
    dark_bg = (lum < 82) & (b + 6 >= r)
    cyan = (g > 100) & (b > 100) & (r < 110) & (g > r + 25)
    alpha_arr = np.where(dark_bg | cyan, 0, 255).astype(np.uint8)

    alpha = Image.fromarray(alpha_arr, "L")
    alpha = alpha.filter(ImageFilter.MinFilter(3))
    alpha = alpha.filter(ImageFilter.MaxFilter(3))
    alpha = alpha.filter(ImageFilter.GaussianBlur(2))

    # Remove the card's teal accent line and stray foliage caught at the edges.
    alpha_arr = np.asarray(alpha).copy()
    alpha_arr[:14, :] = 0
    if name == "sheep":
        alpha_arr[:22, :] = 0
    if name == "bee":
        alpha_arr[:40, int(alpha.width * 0.54):] = 0
    alpha = Image.fromarray(alpha_arr, "L")

    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    im.putalpha(alpha)

    im.save(OUT / f"{name}.png")


for key, crop in CROPS.items():
    extract(key, crop)

print("extracted")
