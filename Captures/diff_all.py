import glob, os
import numpy as np
from PIL import Image

print(f"{'case':14} {'whole':>9} {'disk':>9} {'p99':>8} {'>0.05':>8} {'>0.25':>8}")
for ref_path in sorted(glob.glob("BlackHoleRenderer_*.png")):
    tag = ref_path[len("BlackHoleRenderer"):-4]              # e.g. _d6_p15
    test_path = f"BlackHoleBakedRenderer{tag}.png"
    if not os.path.exists(test_path):
        print(f"{tag:14} missing {test_path}")
        continue

    a_img = Image.open(ref_path).convert("RGB")
    b_img = Image.open(test_path).convert("RGB")
    if a_img.size != b_img.size:
        print(f"{tag:14} size mismatch {a_img.size} vs {b_img.size}")
        continue

    a = np.asarray(a_img).astype(float) / 255
    b = np.asarray(b_img).astype(float) / 255
    d = np.abs(a - b).mean(axis=2)
    active = a.mean(axis=2) > 0.15
    disk = d[active].mean() if active.any() else float("nan")

    print(f"{tag:14} {d.mean():9.5f} {disk:9.5f} {np.percentile(d, 99):8.4f} "
          f"{(d > 0.05).mean()*100:7.3f}% {(d > 0.25).mean()*100:7.4f}%")
    Image.fromarray((np.clip(d * 4, 0, 1) * 255).astype(np.uint8)).save(f"diff{tag}.png")