"""상점 이미지를 만든다. 사용: python steam.py <루트> <매장 렌더> <철판 렌더> <3840x1240 렌더>"""
import os, sys
from PIL import Image, ImageDraw, ImageFilter
ROOT, SHOP, GRILL, HERO = sys.argv[1:5]; OUT = ROOT + "/Docs/steam/"; os.makedirs(OUT, exist_ok=True)
logo = Image.open(ROOT + "/Assets/Noreut/Resources/Textures/logo.png").convert("RGBA"); logo = logo.crop(logo.getbbox())
def fill(im, w, h, cx, cy):
    k = max(w / im.width, h / im.height); im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS); x = min(max(int(im.width * cx - w / 2), 0), im.width - w); y = min(max(int(im.height * cy - h / 2), 0), im.height - h); return im.crop((x, y, x + w, y + h))
def card(name, w, h, src, c, lh, at, shade):
    im = fill(Image.open(src).convert("RGB"), w, h, *c).convert("RGBA"); m = Image.new("L", (64, 64)); d = ImageDraw.Draw(m)
    for i in range(64): d.line([(i, 0), (i, 63)] if shade == "left" else [(0, i), (63, i)], fill=int(215 * max(0, 1 - i / (44 if shade == "left" else 40))))
    im.paste(Image.new("RGBA", (w, h), (34, 18, 12, 255)), (0, 0), m.resize((w, h), Image.BICUBIC)); q = int(h * lh); l = logo.resize((int(q * logo.width / logo.height), q), Image.LANCZOS)
    if l.width > w * .92: l = l.resize((int(w * .92), int(w * .92 * logo.height / logo.width)), Image.LANCZOS)
    im.alpha_composite(l, (int(w * at[0] - l.width / 2), int(h * at[1] - l.height / 2))); im.convert("RGB").save(OUT + name + ".png", optimize=True)
card("header_920x430", 920, 430, SHOP, (.5, .3), .94, (.24, .5), "left"); card("small_462x174", 462, 174, GRILL, (.5, .55), .97, (.24, .5), "left"); card("main_1232x706", 1232, 706, SHOP, (.5, .4), .84, (.27, .5), "left")
card("vertical_748x896", 748, 896, SHOP, (.5, .5), .52, (.5, .28), "top"); card("library_600x900", 600, 900, SHOP, (.5, .5), .5, (.5, .27), "top")
fill(Image.open(HERO).convert("RGB"), 3840, 1240, .5, .5).save(OUT + "hero_3840x1240.jpg", quality=92); l = logo.resize((1280, int(1280 * logo.height / logo.width)), Image.LANCZOS); l = l.resize((int(l.width * 720 / l.height), 720), Image.LANCZOS) if l.height > 720 else l; l.save(OUT + "logo.png", optimize=True)
