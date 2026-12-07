import sys
from PIL import Image, ImageDraw, ImageFilter

N = 1024

def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))

# Fond : carré arrondi sombre avec léger dégradé vertical
bg = Image.new("RGBA", (N, N), (0, 0, 0, 0))
grad = Image.new("RGBA", (N, N))
gd = ImageDraw.Draw(grad)
for y in range(N):
    gd.line([(0, y), (N, y)], fill=lerp((30, 36, 50, 255), (11, 13, 17, 255), y / N))
mask = Image.new("L", (N, N), 0)
ImageDraw.Draw(mask).rounded_rectangle([40, 40, N - 40, N - 40], radius=230, fill=255)
bg.paste(grad, (0, 0), mask)
ImageDraw.Draw(bg).rounded_rectangle([40, 40, N - 40, N - 40], radius=230, outline=(255, 255, 255, 28), width=6)

# Pictogramme : noyau + ondes (son ambiant), en dégradé bleu -> vert
glyph = Image.new("L", (N, N), 0)
d = ImageDraw.Draw(glyph)
cx = cy = N / 2
core = 92
d.ellipse([cx - core, cy - core, cx + core, cy + core], fill=255)
w = 58
for r in (215, 330):
    box = [cx - r, cy - r, cx + r, cy + r]
    d.arc(box, -38, 38, fill=255, width=w)
    d.arc(box, 142, 218, fill=255, width=w)
# bouts arrondis des arcs
import math
for r in (215, 330):
    for a in (-38, 38, 142, 218):
        rr = r - w / 2
        x = cx + rr * math.cos(math.radians(a)) if False else cx + (r - w / 2) * math.cos(math.radians(a))
        y = cy + (r - w / 2) * math.sin(math.radians(a))
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=255)

col = Image.new("RGBA", (N, N))
cd = ImageDraw.Draw(col)
for x in range(N):
    cd.line([(x, 0), (x, N)], fill=lerp((91, 140, 255, 255), (43, 212, 160, 255), x / N))

glow = Image.new("RGBA", (N, N), (0, 0, 0, 0))
glow.paste(col, (0, 0), glyph.filter(ImageFilter.GaussianBlur(28)).point(lambda v: int(v * 0.45)))
out = Image.alpha_composite(bg, glow)
layer = Image.new("RGBA", (N, N), (0, 0, 0, 0))
layer.paste(col, (0, 0), glyph)
out = Image.alpha_composite(out, layer)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
out.resize((256, 256), Image.LANCZOS).save(sys.argv[1], sizes=[(s, s) for s in sizes])
out.resize((512, 512), Image.LANCZOS).save(sys.argv[2])
print("ok")
