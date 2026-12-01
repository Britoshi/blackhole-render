import numpy as np
from PIL import Image

a_img = Image.open("BlackHoleRenderer.png").convert("RGB")
b_img = Image.open("BlackHoleBakedRenderer.png").convert("RGB")
assert a_img.size == b_img.size, "Size mismatch"

a = np.asarray(a_img).astype(float) / 255
b = np.asarray(b_img).astype(float) / 255
d = np.abs(a - b).mean(axis=2)

lum = a.mean(axis=2)
active = lum > 0.15          # bright pixels: disk and bright stars (excludes dark sky)

print(f"whole image : mean {d.mean():.5f}  p99 {np.percentile(d, 99):.4f}")
print(f"disk/bright : mean {d[active].mean():.5f}  p99 {np.percentile(d[active], 99):.4f}  ({active.mean()*100:.1f}% of pixels)")
for t in (0.05, 0.1, 0.25):
    print(f"pixels differing by > {t}: {(d > t).mean()*100:.3f}%")

Image.fromarray((np.clip(d * 4, 0, 1) * 255).astype(np.uint8)).save("diff.png")