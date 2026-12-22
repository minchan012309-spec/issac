"""절차적 텍스처 + materials.json 생성. 사용: python textures.py <프로젝트 루트>"""
import json, os, sys
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = sys.argv[1]
RES = os.path.join(ROOT, "Assets/Noreut/Resources")
TEX = os.path.join(RES, "Textures")
FONT = os.path.join(RES, "Fonts")
rng = np.random.default_rng(11)

def noise(n, sig, m=None):
    a = gaussian_filter(rng.standard_normal((m or n, n)), sig, mode="wrap")
    a -= a.min(); return a / a.max()
def fbm(n, sigs, w=None):
    a = sum((w[i] if w else 0.55 ** i) * noise(n, s) for i, s in enumerate(sigs))
    a -= a.min(); return a / a.max()
def mix(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) else t
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t
def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def save(name, img):
    if isinstance(img, np.ndarray): img = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    img.save(os.path.join(TEX, name + ".png"), optimize=True)
def normal(name, h, k):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k
    v = np.dstack([-dx, dy, np.ones_like(h)]); v /= np.linalg.norm(v, axis=2, keepdims=True)
    save(name + "_n", v * .5 + .5)
def hexc(s): return np.array([int(s[i:i+2], 16) / 255 for i in (0, 2, 4)])

N = 512
yy, xx = np.mgrid[0:N, 0:N] / (N - 1) * 2 - 1
edge = np.maximum(abs(xx), abs(yy))
rnd = (abs(xx) ** 5 + abs(yy) ** 5) ** .2   # 둥근 사각형 거리

# ---------- 식빵: 익힘 6단계 ----------
pores = np.clip(noise(N, 1.6) * 1.0 - .62, 0, 1) * 5 + np.clip(noise(N, 4) - .66, 0, 1) * 5
grain = noise(N, .8); blot = fbm(N, [38, 16, 7]); fine = fbm(N, [5, 2.2, 1])
def toast_col(d):
    base = mix(hexc("fbeccb"), hexc("f1d9a6"), blot * .7)
    heat = np.clip(d * (0.55 + .75 * blot) + (fine - .5) * .5 * min(d, 1) - .25 * step(.75, 1, rnd) * d, 0, 1.9)
    c = mix(base, hexc("e2a24c"), step(.12, .62, heat)); c = mix(c, hexc("b9682a"), step(.55, 1.12, heat) * .85)
    c = mix(c, hexc("5a2c14"), step(1.05, 1.5, heat)); c = mix(c, hexc("17100d"), step(1.4, 1.85, heat))
    c = c * (1 - .28 * np.clip(pores, 0, 1))[..., None] * (0.95 + .1 * grain)[..., None]
    return mix(c, hexc("a8682f") * (1 - .35 * min(d / 2, 1)), step(.93, 1.0, rnd))
STAGES = [i * .24 for i in range(10)]  # Food.cs의 cook 0~2.16에 대응 (FoodView.Stage)
for i, d in enumerate(STAGES): save(f"bread_{i}", toast_col(d))
normal("bread", fine * .5 - pores * .5, 3.0)
save("crust", mix(hexc("c07a34"), hexc("8d4c1d"), fbm(N, [20, 7, 2])) * (0.92 + .16 * grain)[..., None])

# ---------- 계란 지단 (양배추 유/무) ----------
def strands(n, count, wid, seed, colors, bg):
    r = np.random.default_rng(seed); im = bg.convert("RGBA") if bg else Image.new("RGBA", (n * 2, n * 2), (0, 0, 0, 0))
    im = im.resize((n * 2, n * 2)); h = Image.new("L", im.size, 0); D = ImageDraw.Draw(im); H = ImageDraw.Draw(h)
    for _ in range(count):
        x, y = r.uniform(-.05, 1.05, 2) * n * 2; a = r.uniform(0, 6.28); L = r.uniform(.12, .32) * n; c = r.uniform(-1.6, 1.6)
        p = []
        for t in np.linspace(0, 1, 14): p.append((x, y)); x += np.cos(a) * L / 7; y += np.sin(a) * L / 7; a += c / 14
        col = tuple(int(255 * v) for v in mix(hexc(colors[r.integers(len(colors))]), [1, 1, 1], r.uniform(0, .18))); w = int(r.uniform(*wid))
        D.line([(q[0] + 3, q[1] + 5) for q in p], fill=tuple(int(v * .62) for v in col) + (150,), width=w + 3, joint="curve")
        D.line(p, fill=col + (255,), width=w, joint="curve"); D.line(p, fill=tuple(min(255, v + 18) for v in col) + (255,), width=max(1, w // 3))
        H.line(p, fill=int(r.uniform(120, 255)), width=w)
    return im.resize((n, n), Image.LANCZOS), np.asarray(h.resize((n, n), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.2))) / 255
cabO, cabH = strands(N, 170, (7, 14), 3, ["dfe9b4", "f3f3dc", "c5da8d", "f0c06a", "eda14e"], None)
cabO = np.asarray(cabO) / 255.
eggb = fbm(N, [30, 12, 5]); eggs = fbm(N, [14, 6, 2])
def egg_col(d, cab):
    c = mix(hexc("ffc93c"), hexc("ffe08a"), eggb)
    c = mix(c, hexc("fff3cf"), step(.7, .9, eggs) * .55)
    if cab: c = mix(c, cabO[..., :3], cabO[..., 3] * .8)
    h = d * (.35 + 1.0 * eggs)
    c = mix(c, hexc("e39a35"), step(.5, 1.05, h) * .75); c = mix(c, hexc("8a4a1c"), step(1.0, 1.6, h)); return mix(c, hexc("1a120e"), step(1.5, 2.1, h))
for i, d in enumerate(STAGES): save(f"egg_{i}", egg_col(d, False)); save(f"eggcab_{i}", egg_col(d, True))
normal("egg", eggb * .8 + eggs * .5, 5)

# ---------- 고기 ----------
hm = fbm(N, [26, 9, 3]); ham = mix(hexc("f0a39c"), hexc("dc7f7d"), hm)
ham = mix(ham, hexc("fbd9d0"), step(.72, .86, noise(N, 5)) * .7); ham = mix(ham, hexc("b0544f"), step(.9, .97, np.hypot(xx, yy)))
def grilled(c, d, m, dark="4a2114"):
    h = d * (.4 + .9 * m); c = mix(c, hexc("a9562f"), step(.55, 1.2, h) * .7); c = mix(c, hexc(dark), step(1.1, 1.7, h)); return mix(c, hexc("130d0b"), step(1.5, 2.1, h))
w = xx * 3.2 + .28 * np.sin(yy * 7) + (noise(N, 22) - .5) * 1.6
fat = step(.25, .62, .5 + .5 * np.sin(w * 3.1)); bacon = mix(mix(hexc("b23a33"), hexc("8e2424"), noise(N, 6)), hexc("f6d9c4"), fat * .92)
bul, bulH = strands(N, 420, (20, 46), 8, ["9a4a26", "7c3519", "b8602f", "8c3f1d", "a9552b"], Image.new("RGB", (N, N), (70, 30, 16)))
bul = np.asarray(bul.convert("RGB")) / 255.
rawb = mix(bul, hexc("c4554a"), .45)
for i, d in enumerate(STAGES):
    save(f"ham_{i}", grilled(ham, d, hm)); save(f"bacon_{i}", grilled(bacon, d, noise(N, 9), "3d160f"))
    save(f"bulgogi_{i}", grilled(mix(rawb, bul, min(d, 1)), d * .8, hm))
normal("bulgogi", bulH, 4); normal("bacon", fat * .6 + noise(N, 5) * .4, 5)

# ---------- 채소·기타 ----------
cb, ch = strands(N, 900, (12, 24), 5, ["dfeab0", "f4f5e4", "c9dd92", "eef0cf", "b4d07c"], Image.new("RGB", (N, N), (170, 190, 110)))
save("cabbage", cb.convert("RGB")); normal("cabbage", ch, 4)
save("cheese", mix(hexc("ffb52e"), hexc("ffc650"), noise(N, 40)))
r = np.hypot(xx, yy); ang = np.arctan2(yy, xx)
pk = mix(hexc("b9c75a"), hexc("8fa63a"), noise(N, 14)); seeds = step(.55, .8, np.cos(ang * 9)) * step(.28, .36, r) * (1 - step(.5, .58, r))
pk = mix(pk, hexc("eef0b8"), seeds * .8); save("pickle", mix(pk, hexc("4d6b22"), step(.86, .96, r)))
cn = Image.new("RGB", (1024, 1024), (235, 220, 160)); D = ImageDraw.Draw(cn); hh = Image.new("L", cn.size); H = ImageDraw.Draw(hh)
for _ in range(1500):
    x, y = rng.uniform(-20, 1024, 2); s = rng.uniform(22, 34); c = hexc(["ffd23f", "ffc21f", "ffe06e", "f7b71c", "f8f0d0"][rng.integers(5)]) * 255
    D.ellipse([x + 2, y + 5, x + s + 4, y + s * .85 + 6], fill=(170, 120, 20)); D.ellipse([x, y, x + s, y + s * .85], fill=tuple(int(v) for v in c)); D.ellipse([x + s * .25, y + s * .15, x + s * .5, y + s * .35], fill=(255, 246, 205)); H.ellipse([x, y, x + s, y + s * .85], fill=int(rng.uniform(140, 255)))
save("corn", cn.resize((N, N), Image.LANCZOS)); normal("corn", np.asarray(hh.resize((N, N)).filter(ImageFilter.GaussianBlur(3))) / 255., 6)

# ---------- 환경 ----------
M = 1024
def brushed(n, amt): return gaussian_filter(rng.standard_normal((n, n)), (.6, 60), mode="wrap") * amt
b = brushed(M, 1.6); sm = fbm(M, [90, 40, 12]); save("steel", np.clip(.80 + b * .35 + (sm - .5) * .06, 0, 1)[..., None] * np.array([1, .995, .98])); normal("steel", b * .5, .5)
g = fbm(M, [120, 50, 14, 4]); sc = brushed(M, 1.); grid = .34 + .14 * g + sc * .12
gc = mix(np.array([.30, .285, .27]), np.array([.17, .14, .115]), step(.35, .85, g)) + (sc * .16)[..., None]; gc = mix(gc, hexc("4a3018"), step(.62, .95, fbm(M, [60, 20, 6])) * .5); save("griddle", gc)
u = np.linspace(0, 1, M, endpoint=False); planks = 6; X, Y = np.meshgrid(u, u); pid = (Y * planks).astype(int); off = np.array([.1, .55, .3, .8, .45, .95])[pid]
warp = noise(M, 60); ring = np.sin((Y * planks * 5 + off * 40 + (warp - .5) * 9) * 2.2); fib = gaussian_filter(rng.standard_normal((M, M)), (.8, 28), mode="wrap") * 3
wd = mix(hexc("b98049"), hexc("d9a46a"), np.clip(.5 + ring * .28 + fib * .35, 0, 1)) * (0.86 + .22 * off)[..., None]; fy = (Y * planks) % 1; seam = 1 - step(0, .02, np.minimum(fy, 1 - fy)); wd = mix(wd, hexc("4c2d14"), seam * .85)
save("wood", wd); normal("wood", ring * .06 + fib * .12 - seam * .7, 3)
tx, ty = (X * 8) % 1, (Y * 8) % 1; dm = np.minimum(np.minimum(tx, 1 - tx), np.minimum(ty, 1 - ty)); tl = step(.02, .06, dm); jit = rng.uniform(-1, 1, (8, 8))[(Y * 8).astype(int) % 8, (X * 8).astype(int) % 8]
save("tile", mix(hexc("a9a294"), np.array([.95, .93, .87]), tl) * (1 + jit * .025)[..., None]); normal("tile", tl * .6 + noise(M, 40) * .3 * tl, 4)
fl = fbm(M, [6, 2]); ft = step(.006, .02, np.minimum(np.minimum((X * 3) % 1, 1 - (X * 3) % 1), np.minimum((Y * 3) % 1, 1 - (Y * 3) % 1)))
save("floor", mix(hexc("5b5148"), mix(hexc("8f8374"), hexc("a89a88"), fl), ft))

# ---------- 인쇄물 (자체 브랜드 '노릇') ----------
def font(f, s): return ImageFont.truetype(os.path.join(FONT, f), s)
def center(D, xy, t, f, fill): D.text(xy, t, font=f, fill=fill, anchor="mm")
CREAM, NAVY, YOLK, RED = (255, 246, 222), (24, 58, 74), (255, 190, 40), (226, 88, 52)
def mascot(im, cx, cy, s):  # 노른자 얼굴 식빵
    D = ImageDraw.Draw(im); D.rounded_rectangle([cx - s, cy - s, cx + s, cy + s], s * .42, fill=(196, 122, 52)); D.rounded_rectangle([cx - s * .84, cy - s * .84, cx + s * .84, cy + s * .84], s * .34, fill=(255, 226, 164))
    D.ellipse([cx - s * .55, cy - s * .5, cx + s * .55, cy + s * .6], fill=YOLK)
    for k in (-1, 1): D.ellipse([cx + k * s * .24 - s * .07, cy - s * .1, cx + k * s * .24 + s * .07, cy + s * .08], fill=NAVY)
    D.arc([cx - s * .18, cy, cx + s * .18, cy + s * .3], 15, 165, fill=NAVY, width=max(2, int(s * .07)))
def paper():
    im = Image.new("RGB", (1024, 1024), CREAM); D = ImageDraw.Draw(im)
    for j in range(5):
        for i in range(5):
            x, y = i * 256 - (128 if j % 2 else 0), j * 205 + 100
            if (i + j) % 2: mascot(im, x, y, 46)
            else: center(D, (x, y), "노릇", font("BlackHanSans.ttf", 84), NAVY if j % 2 else RED)
    return im
save("paper", paper())
s = Image.new("RGB", (2048, 512), NAVY); D = ImageDraw.Draw(s); mascot(s, 330, 256, 170); center(D, (1020, 235), "노릇 토스트", font("BlackHanSans.ttf", 250), CREAM); center(D, (1020, 425), "철판에서 바로, 노릇하게", font("Pretendard-Bold.ttf", 60), YOLK); mascot(s, 1720, 256, 170); save("sign", s)
menu = [("노릇 기본", "3,200"), ("햄치즈 노릇", "3,900"), ("옛날 시장통", "3,500"), ("베이컨 브런치", "4,600"), ("콘치즈 폭탄", "4,400"), ("불고기 한판", "5,200"), ("매콤 불베", "5,900"), ("다 때려넣어", "7,900")]
m = Image.new("RGB", (1024, 1024), (30, 40, 42)); D = ImageDraw.Draw(m); center(D, (512, 100), "오늘의 철판", font("BlackHanSans.ttf", 110), YOLK)
for i, (a, p) in enumerate(menu): D.text((90, 200 + i * 98), a, font=font("BlackHanSans.ttf", 66), fill=CREAM); D.text((934, 200 + i * 98), p, font=font("BlackHanSans.ttf", 66), fill=YOLK, anchor="ra")
save("menu", m)
for k, t, bg, fg in [("sweet", "달콤", "6d9f3a", CREAM), ("ketchup", "케첩", "d5301f", CREAM), ("mayo", "마요", "fff4d6", NAVY), ("spicy", "매콤", "8f1712", YOLK), ("sugar", "설탕", "f4f4f4", RED), ("butter", "버터", "ffd866", NAVY), ("gloves", "위생장갑", "2f7fa8", CREAM)]:
    c = tuple(int(v * 255) for v in hexc(bg)); im = Image.new("RGB", (512, 512), c); D = ImageDraw.Draw(im); D.rounded_rectangle([36, 126, 476, 386], 50, outline=fg, width=10); center(D, (256, 256), t, font("BlackHanSans.ttf", 170 if len(t) < 3 else 104), fg); save("label_" + k, im)
im = Image.new("RGB", (512, 640), (245, 250, 252)); D = ImageDraw.Draw(im); D.rectangle([0, 0, 512, 120], fill=(36, 176, 150)); center(D, (256, 60), "번쩍배달", font("BlackHanSans.ttf", 76), (255, 255, 255)); center(D, (256, 330), "주문\n접수중", font("BlackHanSans.ttf", 100), NAVY); D.rounded_rectangle([70, 500, 442, 590], 30, fill=(36, 176, 150)); center(D, (256, 545), "포장 완료", font("BlackHanSans.ttf", 52), (255, 255, 255)); save("tablet", im)
# 파티클
q = np.linspace(-1, 1, 256); A, B = np.meshgrid(q, q); rad = np.hypot(A, B); sf = np.clip(1 - rad, 0, 1) ** 1.6 * (.55 + .45 * fbm(256, [22, 9])); W = np.ones((256, 256, 4)); W[..., 3] = sf; save("smoke", W)
W = np.ones((256, 256, 4)); W[..., 3] = np.clip(1 - rad, 0, 1) ** 1.2; save("glow", W)
ic = Image.new("RGB", (512, 512), NAVY); mascot(ic, 256, 256, 200); save("icon", ic)

# ---------- 재질 ----------
mats = []
def mat(name, color="ffffff", tex="", nrm="", metal=0., smooth=.3, bump=1., tile=1., emit=0., alpha=1.):
    c = hexc(color); mats.append(dict(name=name, r=round(c[0], 4), g=round(c[1], 4), b=round(c[2], 4), a=alpha, tex=tex, normal=nrm, metallic=metal, smoothness=smooth, bump=bump, tiling=tile, emission=emit))
mat("BreadA", tex="bread_0", nrm="bread", smooth=.12); mat("BreadB", tex="bread_0", nrm="bread", smooth=.12); mat("Crust", tex="crust", nrm="bread", smooth=.25)
mat("EggA", tex="egg_0", nrm="egg", smooth=.55); mat("EggB", tex="egg_0", nrm="egg", smooth=.55)
for k, s_ in (("Ham", .5), ("Bacon", .6), ("Bulgogi", .55)):
    for ab in "AB": mat(k + ab, tex=k.lower() + "_0", nrm={"Ham": "egg", "Bacon": "bacon", "Bulgogi": "bulgogi"}[k], smooth=s_, bump=.4 if k == "Ham" else 1)
mat("HamRim", "c8706a", smooth=.45)
mat("Cabbage", tex="cabbage", nrm="cabbage", smooth=.35); mat("Cheese", tex="cheese", smooth=.55); mat("Pickle", tex="pickle", nrm="egg", bump=.5, smooth=.65); mat("Corn", tex="corn", nrm="corn", smooth=.6)
mat("SauceSweet", "8fae3c", smooth=.85); mat("SauceKetchup", "c21f12", smooth=.85); mat("SauceMayo", "fff1cf", smooth=.75); mat("SauceSpicy", "96170c", smooth=.85); mat("SugarGrain", "ffffff", smooth=.6)
mat("Butter", "ffdc6b", smooth=.65); mat("ButterMelt", "ffd65a", smooth=.95, alpha=.55)
mat("Steel", tex="steel", nrm="steel", metal=1, smooth=.68, bump=.6); mat("SteelDark", "565b5e", tex="steel", metal=1, smooth=.5); mat("Griddle", tex="griddle", nrm="steel", metal=.65, smooth=.62, bump=.5)
mat("Wood", tex="wood", nrm="wood", smooth=.38); mat("WoodDark", "8a6248", tex="wood", nrm="wood", smooth=.42); mat("Tile", tex="tile", nrm="tile", smooth=.82, tile=2); mat("Floor", tex="floor", smooth=.5, tile=3); mat("Wall", "f2e4c6", smooth=.1); mat("WallNavy", "1c4354", smooth=.2)
mat("PlasticWhite", "f3f1ea", smooth=.55); mat("PlasticBlack", "1c1e20", smooth=.5); mat("PlasticRed", "d64a2c", smooth=.55); mat("PlasticYolk", "ffb92e", smooth=.55); mat("Rubber", "26282a", smooth=.25)
mat("Paper", tex="paper", smooth=.22); mat("PaperPlain", "fbf5e6", smooth=.12); mat("Cardboard", "b98d5c", smooth=.08); mat("Glass", "cfe6ea", smooth=.95, alpha=.22)
mat("Sign", tex="sign", smooth=.4, emit=.5); mat("Menu", tex="menu", smooth=.3, emit=.45); mat("Tablet", tex="tablet", smooth=.85, emit=.9); mat("Lamp", "ffd9a0", smooth=.5, emit=4.)
for k, l in (("Sweet", "sweet"), ("Ketchup", "ketchup"), ("Mayo", "mayo"), ("Spicy", "spicy"), ("Sugar", "sugar"), ("Butter", "butter"), ("Gloves", "gloves")): mat("Label" + k, tex="label_" + l, smooth=.5)
mat("Egg Shell", "e9b98c", smooth=.35); mat("Glove", "20262b", smooth=.62); mat("Sleeve", "ffb92e", smooth=.1)
mat("Skin", "f3c6a5", smooth=.35); mat("Hair", "2a1d18", smooth=.5); mat("Coat", "d8674a", smooth=.12); mat("Shirt", "f4efe4", smooth=.12); mat("Pants", "33415a", smooth=.12); mat("Eye", "17120f", smooth=.95); mat("EyeShine", "ffffff", smooth=.9, emit=1.); mat("Cheek", "f0958a", smooth=.3); mat("Mouth", "7c2f2c", smooth=.4)
mat("Leaf", "4c8f3b", smooth=.4); mat("Brick", "a4553c", smooth=.1); mat("Night", "18263a", smooth=.3); mat("Window", "ffcf7a", smooth=.4, emit=1.6)
json.dump({"items": mats}, open(os.path.join(RES, "Data/materials.json"), "w"), indent=1)
print(len(os.listdir(TEX)), "textures", len(mats), "materials")
