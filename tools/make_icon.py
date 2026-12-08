"""Generate the eye button texture for WorldApartClearScreen.

Design goals:
  * readable at 44-56 px on a 1080p screen
  * works on bright and dark game scenes (dark disc + white glyph)
  * clear-mode is handled by alpha tinting at runtime, so the PNG itself is opaque
"""

from PIL import Image, ImageDraw, ImageFilter

S = 1024          # supersampled canvas
FINAL = 256       # exported size
C = S // 2

img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# ---- soft drop shadow -------------------------------------------------
shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
sd = ImageDraw.Draw(shadow)
sd.ellipse([C - 420, C - 410, C + 420, C + 430], fill=(0, 0, 0, 150))
shadow = shadow.filter(ImageFilter.GaussianBlur(34))
img.alpha_composite(shadow)

# ---- disc -------------------------------------------------------------
disc = Image.new("RGBA", (S, S), (0, 0, 0, 0))
dd = ImageDraw.Draw(disc)
# subtle vertical gradient: lighter at the top
top = (38, 46, 62, 232)
bottom = (14, 18, 26, 238)
grad = Image.new("RGBA", (S, S), (0, 0, 0, 0))
gd = ImageDraw.Draw(grad)
for y in range(S):
    t = y / (S - 1)
    col = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(4))
    gd.line([(0, y), (S, y)], fill=col)
mask = Image.new("L", (S, S), 0)
ImageDraw.Draw(mask).ellipse([C - 412, C - 412, C + 412, C + 412], fill=255)
disc.paste(grad, (0, 0), mask)
img.alpha_composite(disc)

# rim
rim = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(rim).ellipse(
    [C - 411, C - 411, C + 411, C + 411], outline=(255, 255, 255, 46), width=5
)
img.alpha_composite(rim)

# ---- almond-shaped eye ------------------------------------------------
left, right = C - 218, C + 218
top_ctrl, bot_ctrl = C - 196, C + 196
steps = 400


def quad(p0, p1, p2, t):
    u = 1 - t
    return (
        u * u * p0[0] + 2 * u * t * p1[0] + t * t * p2[0],
        u * u * p0[1] + 2 * u * t * p1[1] + t * t * p2[1],
    )


upper = [quad((left, C), (C, top_ctrl), (right, C), i / steps) for i in range(steps + 1)]
lower = [quad((right, C), (C, bot_ctrl), (left, C), i / steps) for i in range(steps + 1)]
almond = upper + lower

almond_mask = Image.new("L", (S, S), 0)
ImageDraw.Draw(almond_mask).polygon(almond, fill=255)

# white sclera fill (slightly warm white)
sclera = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(sclera).polygon(almond, fill=(248, 250, 252, 242))
img.alpha_composite(sclera)

# iris clipped to the almond
iris_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
idr = ImageDraw.Draw(iris_layer)
ir = 132
idr.ellipse([C - ir, C - ir, C + ir, C + ir], fill=(24, 30, 42, 255))
# iris ring highlight
idr.ellipse([C - ir, C - ir, C + ir, C + ir], outline=(255, 255, 255, 90), width=7)
# pupil
pr = 58
idr.ellipse([C - pr, C - pr, C + pr, C + pr], fill=(8, 10, 14, 255))
# catch-light
hr = 24
idr.ellipse([C - 52 - hr, C - 54 - hr, C - 52 + hr, C - 54 + hr], fill=(255, 255, 255, 235))
iris_layer.putalpha(Image.composite(iris_layer.getchannel("A"), Image.new("L", (S, S), 0), almond_mask))
img.alpha_composite(iris_layer)

# eyelid outline (drawn last so it stays crisp over iris)
outline = Image.new("RGBA", (S, S), (0, 0, 0, 0))
od = ImageDraw.Draw(outline)
od.line(upper, fill=(252, 253, 255, 250), width=30, joint="curve")
od.line(lower, fill=(252, 253, 255, 250), width=30, joint="curve")
# round the two corners
r = 15
for p in ((left, C), (right, C)):
    od.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=(252, 253, 255, 250))
img.alpha_composite(outline)

# ---- export -----------------------------------------------------------
out = img.resize((FINAL, FINAL), Image.LANCZOS)
out.save(r"D:\Documents\deepseek-harness\default-workspace\WorldApartClearScreen\src\Assets\eye_button.png")
print("saved", out.size)
