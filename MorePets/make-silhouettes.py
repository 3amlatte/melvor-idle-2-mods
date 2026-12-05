from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parent
for p in sorted(root.glob("*pet.png")):
    if p.stem.endswith("-silhouette"):
        continue
    im = Image.open(p).convert("RGBA")
    sil = Image.new("RGBA", im.size, (26, 18, 11, 0))
    sil.putalpha(im.getchannel("A"))
    out = p.with_name(p.stem + "-silhouette.png")
    sil.save(out)
    print(f"wrote {out.name}")
