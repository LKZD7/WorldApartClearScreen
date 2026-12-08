"""Small fallback pointer used only when the game's own cursor is not visible."""

from PIL import Image, ImageDraw, ImageFilter

S = 256
C = S // 2
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(shadow).ellipse([C - 78, C - 74, C + 78, C + 82], fill=(0, 0, 0, 120))
shadow = shadow.filter(ImageFilter.GaussianBlur(10))
img.alpha_composite(shadow)

d = ImageDraw.Draw(img)
d.ellipse([C - 72, C - 72, C + 72, C + 72], fill=(10, 14, 20, 225))
d.ellipse([C - 58, C - 58, C + 58, C + 58], fill=(250, 252, 255, 255))

img.resize((64, 64), Image.LANCZOS).save(
    r"D:\Documents\deepseek-harness\default-workspace\WorldApartClearScreen\src\Assets\cursor.png"
)
print("saved cursor")
