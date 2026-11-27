"""Generates the WingArt Screen icons (Windows .ico + Android mipmaps). Needs Pillow."""
from PIL import Image, ImageDraw
import os

def draw(size):
    S = 1024
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    fg = (233, 229, 218, 255)
    d.rounded_rectangle((0, 0, S - 1, S - 1), radius=190, fill=(10, 10, 10, 255))
    d.rounded_rectangle((70, 70, S - 71, S - 71), radius=150, outline=(90, 88, 82, 255), width=10)
    # film strip sprocket holes
    for i in range(6):
        y = 150 + i * 134
        d.rounded_rectangle((105, y, 165, y + 60), radius=14, fill=fg)
        d.rounded_rectangle((S - 166, y, S - 106, y + 60), radius=14, fill=fg)
    # screen frame
    d.rectangle((235, 270, S - 236, S - 271), outline=fg, width=26)
    # play triangle
    d.polygon([(430, 380), (430, 644), (660, 512)], fill=fg)
    return im.resize((size, size), Image.LANCZOS)

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
draw(256).save(os.path.join(root, "host/Assets/wingart.ico"),
               sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
for name, px in {"mdpi": 48, "hdpi": 72, "xhdpi": 96, "xxhdpi": 144, "xxxhdpi": 192}.items():
    draw(px).save(os.path.join(root, f"android/app/src/main/res/mipmap-{name}/ic_launcher.png"))
print("icons ok")
