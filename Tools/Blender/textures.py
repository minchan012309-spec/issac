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
save("crumb", mix(hexc("f3cf8c"), hexc("cf8a3a"), step(.35, .95, blot * .6 + fine * .4)) * (1 - .10 * np.clip(pores, 0, 1))[..., None])  # 로고 글자 단면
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
w = yy * 1.7 + .2 * np.sin(xx * 4.3) + (noise(N, 26) - .5) * 1.5 + (noise(N, 5) - .5) * .25  # 비계는 길이 방향으로 흐른다
fat = step(.25, .62, .5 + .5 * np.sin(w * 3.1)); bacon = mix(mix(hexc("a8433a"), hexc("8e2424"), noise(N, 6)), hexc("f6d9c4"), fat * .8)
bul, bulH = strands(N, 420, (20, 46), 8, ["9a4a26", "7c3519", "b8602f", "8c3f1d", "a9552b"], Image.new("RGB", (N, N), (70, 30, 16)))
bul = np.asarray(bul.convert("RGB")) / 255.
rawb = mix(bul, hexc("c4554a"), .45)
for i, d in enumerate(STAGES):
    save(f"ham_{i}", grilled(ham, d, hm)); save(f"bacon_{i}", grilled(bacon, d, noise(N, 9), "3d160f"))
    save(f"bulgogi_{i}", grilled(mix(rawb, bul, min(d, 1)), d * .8, hm))
normal("glove", noise(N, 9) * .7 + noise(N, 2) * .3, 5); normal("skin", noise(N, 2) * .6 + noise(N, 7) * .4, 4); normal("bulgogi", bulH, 4); normal("bacon", fat * .6 + noise(N, 5) * .4, 5)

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
tx, ty = (X * 8) % 1, (Y * 8) % 1; dm = np.minimum(np.minimum(tx, 1 - tx), np.minimum(ty, 1 - ty)); tl = step(.02, .06, dm); jit = rng.uniform(-1, 1, (8, 8))[(Y * 8).astype(int) % 8, (X * 8).astype(int) % 8]
save("tile", mix(hexc("a9a294"), np.array([.95, .93, .87]), tl) * (1 + jit * .025)[..., None]); normal("tile", tl * .6 + noise(M, 40) * .3 * tl, 4)
fl = fbm(M, [6, 2]); ft = step(.006, .02, np.minimum(np.minimum((X * 3) % 1, 1 - (X * 3) % 1), np.minimum((Y * 3) % 1, 1 - (Y * 3) % 1)))

# ---------- 인쇄물 ----------
def font(f, s): return ImageFont.truetype(os.path.join(FONT, f), s)
def center(D, xy, t, f, fill): D.text(xy, t, font=f, fill=fill, anchor="mm")
HEAVY, HALF, BOLD = "WantedSans-ExtraBlack.ttf", "WantedSans-ExtraBold.ttf", "WantedSans-SemiBold.ttf"; CREAM, COCOA, YOLK = (255, 246, 226), (58, 31, 20), (255, 200, 69)
PHOTO = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../assets/toast.png")).convert("RGBA"); PHOTO = PHOTO.crop(PHOTO.getbbox())
def photo(im, xy, w): p = PHOTO.resize((w, int(w * PHOTO.height / PHOTO.width)), Image.LANCZOS); im.paste(p, (int(xy[0] - w / 2), int(xy[1] - p.height / 2)), p)
INK, RED = (34, 30, 28), (190, 32, 24)
def worn(im, amt=.05):  # 인쇄물에 바랜 얼룩을 얹어 새것 티를 뺀다
    a = np.asarray(im.convert("RGB")) / 255.; h, w = a.shape[:2]; n = Image.fromarray((fbm(256, [40, 14, 3]) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return a * (1 - amt * 2 * (np.asarray(n) / 255.)[..., None])
im = Image.new("RGB", (1024, 1024), CREAM); D = ImageDraw.Draw(im)  # 포장지
for j in range(8):
    for i in range(-1, 5): x_ = i * 256 + (128 if j % 2 else 0) + 128; center(D, (x_, j * 128 + 64), "꿈꾸던 토스트", font(HALF, 31), RED if (i + j) % 2 else COCOA)
save("paper", worn(im, .02))
im = Image.new("RGB", (2048, 428), COCOA); D = ImageDraw.Draw(im); center(D, (1024, 190), "꿈꾸던 토스트", font(HEAVY, 230), CREAM); center(D, (1024, 352), "주문하면 바로 굽습니다", font(BOLD, 58), YOLK); save("sign", worn(im, .01))
menu = [("기본 토스트", "계란, 양배추, 키위소스", "3,200"), ("햄치즈 토스트", "계란, 햄, 치즈, 키위소스", "3,900"), ("옛날 시장통", "계란, 양배추, 케첩, 설탕", "3,500"), ("해시 에그", "계란, 해시브라운, 프렌치소스", "4,200"), ("베이컨 브런치", "계란, 베이컨, 치즈", "4,600"), ("햄 듬뿍 스페셜", "햄, 치즈, 피클, 양배추 듬뿍", "4,500"), ("토마토 모닝", "계란, 토마토, 치즈", "4,300"), ("콘치즈 폭탄", "계란, 옥수수, 치즈", "4,400"), ("불고기 한판", "불고기, 계란, 피클, 양배추", "5,200"), ("치킨 마요", "치킨, 양배추", "4,900"), ("매콤 불베", "불고기, 베이컨, 치즈", "5,900"), ("핫 치킨", "치킨, 치즈, 머스타드", "5,500"), ("다 때려넣어", "있는 거 전부", "7,900")]
im = Image.new("RGB", (2048, 1160), CREAM); D = ImageDraw.Draw(im); D.rectangle([0, 0, 560, 1160], fill=YOLK); D.text((52, 64), "오늘도\n바로 구워요", font=font(HEAVY, 92), fill=COCOA, spacing=14); photo(im, (280, 520), 500)
D.text((52, 800), "음료", font=font(HEAVY, 58), fill=COCOA)
for i, (n_, p_) in enumerate((("콜라", "1,500"), ("아이스커피", "2,000"), ("오렌지주스", "2,500"), ("미숫가루", "2,500"))): D.text((52, 882 + i * 60), n_, font=font(BOLD, 42), fill=COCOA); D.text((508, 882 + i * 60), p_, font=font(HALF, 42), fill=RED, anchor="ra")
for i, (n_, d_, p_) in enumerate(menu):
    x_, y_ = 610 + (i // 7) * 715, 40 + (i % 7) * 158; D.text((x_, y_), n_, font=font(HALF, 56), fill=COCOA); D.text((x_ + 2, y_ + 70), d_, font=font(BOLD, 34), fill=(146, 116, 94)); D.text((x_ + 670, y_ + 6), p_, font=font(HALF, 54), fill=RED, anchor="ra")
    if i % 7 < 6 and i < 12: D.line([x_, y_ + 134, x_ + 670, y_ + 134], fill=(232, 218, 190), width=3)
save("menu", im)
im = Image.new("RGB", (480, 520), CREAM); D = ImageDraw.Draw(im); D.rectangle([0, 0, 480, 150], fill=(190, 48, 30)); center(D, (240, 75), "직원 전용", font(HEAVY, 88), CREAM); [center(D, (240, 225 + i * 78), t_, font(BOLD, 40), COCOA) for i, t_ in enumerate(("손 씻고 들어오기", "위생모 확인", "냉장고 문 꼭 닫기", "마감 후 불 끄기"))]; save("staff", im)
for k, bg, fg, big, small in (("a", YOLK, COCOA, "겉은 바삭\n속은 든든", "주문하면 바로 굽습니다"), ("b", (190, 48, 30), CREAM, "아침엔\n토스트", "오전 7시부터 열어요")):
    im = Image.new("RGB", (800, 1028), bg); D = ImageDraw.Draw(im); D.text((60, 70), big, font=font(HEAVY, 128), fill=fg, spacing=14); photo(im, (400, 648), 520); D.text((60, 930), small, font=font(BOLD, 46), fill=fg); save("poster_" + k, im)
for k, t, bg in [("sweet", "키위", "6d9f3a"), ("french", "프렌치", "e58a52"), ("mustard", "머스타드", "e0a800"), ("ketchup", "케첩", "c21f12"), ("mayo", "마요", "f6e8c6"), ("spicy", "매콤", "8f1712"), ("sugar", "설탕", "e9ecee"), ("butter", "버터", "f3f1ea")]:
    im = Image.new("RGB", (512, 512), tuple(int(v * 255) for v in hexc(bg))); D = ImageDraw.Draw(im); D.rounded_rectangle([70, 120, 442, 404], 40, fill=(255, 251, 240)); center(D, (256, 262), t, font(HEAVY, {2: 150, 3: 118, 4: 88}[len(t)]), COCOA); save("label_" + k, im)
im = Image.new("RGB", (512, 256), (238, 243, 246)); D = ImageDraw.Draw(im); D.rectangle([0, 0, 512, 64], fill=(28, 92, 150)); center(D, (256, 32), "식품용 니트릴 장갑", font(HEAVY, 38), (255, 255, 255)); center(D, (256, 140), "BLACK  L", font(HEAVY, 84), INK); center(D, (256, 222), "100매입", font(BOLD, 34), INK); save("label_gloves", im)
im = Image.new("RGB", (512, 640), (244, 245, 247)); D = ImageDraw.Draw(im); D.rectangle([0, 0, 512, 84], fill=(30, 34, 40)); D.text((24, 42), "주문 접수", font=font(HEAVY, 38), fill=(255, 255, 255), anchor="lm"); D.text((488, 42), "영업중", font=font(BOLD, 30), fill=(120, 220, 140), anchor="rm")
for i, (n_, st) in enumerate([("주문  214", "조리중"), ("주문  215", "대기"), ("주문  216", "대기")]): D.rectangle([18, 104 + i * 132, 494, 222 + i * 132], fill=(255, 255, 255), outline=(208, 212, 218), width=2); D.text((38, 163 + i * 132), n_, font=font(HEAVY, 40), fill=INK, anchor="lm"); D.text((474, 163 + i * 132), st, font=font(BOLD, 34), fill=RED if i == 0 else (110, 116, 124), anchor="rm")
D.rectangle([18, 536, 494, 616], fill=(36, 110, 200)); center(D, (256, 576), "조리 완료", font(HEAVY, 40), (255, 255, 255)); save("tablet", im)
# 파티클
q = np.linspace(-1, 1, 256); A, B = np.meshgrid(q, q); rad = np.hypot(A, B); sf = np.clip(1 - rad, 0, 1) ** 1.6 * (.55 + .45 * fbm(256, [22, 9])); W = np.ones((256, 256, 4)); W[..., 3] = sf; save("smoke", W)
W = np.ones((256, 256, 4)); W[..., 3] = np.clip(1 - rad, 0, 1) ** 1.2; save("glow", W)

# ---------- 새 재료, 음료, 출퇴근 ----------
hs, hsH = strands(N, 620, (14, 26), 21, ["f1d489", "e6bd62", "f7e3aa", "dba94a"], Image.new("RGB", (N, N), (190, 140, 60))); hs = np.asarray(hs.convert("RGB")) / 255.; normal("hashbrown", hsH, 5)
cr = fbm(N, [9, 4, 1.6]); chk = mix(hexc("e9bd74"), hexc("c98a3c"), step(.3, .7, cr)); chk = mix(chk, hexc("f7dfa8"), step(.72, .9, noise(N, 3)) * .6); normal("chicken", cr, 9); hm2 = fbm(N, [26, 9, 3])
for i, d in enumerate(STAGES): save(f"hashbrown_{i}", grilled(mix(hexc("f6e7bb"), hs, min(.45 + d * .55, 1)), d * .85, hm2)); save(f"chicken_{i}", grilled(chk, d * .8, hm2))
tm = mix(hexc("e2452c"), hexc("c92f1e"), noise(N, 12)); cell = step(.1, .5, np.cos(ang * 6)) * step(.25, .33, r) * (1 - step(.72, .8, r)); tm = mix(tm, hexc("f0803e"), cell * .7); tm = mix(tm, hexc("f7dd9a"), cell * step(.7, .8, noise(N, 5)) * .9); save("tomato", mix(tm, hexc("b3200f"), step(.88, .97, r)))
im = Image.new("RGB", (512, 256), (196, 24, 28)); D = ImageDraw.Draw(im); D.rectangle([0, 0, 512, 26], fill=(205, 208, 212)); D.rectangle([0, 236, 512, 256], fill=(205, 208, 212)); [(center(D, (x_, 118), "톡콜라", font(HEAVY, 64), (255, 255, 255)), center(D, (x_, 180), "아주 차갑게", font(BOLD, 24), (255, 214, 200))) for x_ in (128, 384)]; save("can", im)
def plate(name, t, bg, fg, size, fs): im = Image.new("RGB", size, bg); center(ImageDraw.Draw(im), (size[0] / 2, size[1] / 2 - 2), t, font(HEAVY, fs), fg); save(name, im)
plate("label_drink", "시원한 음료", (255, 246, 226), RED, (512, 86), 58); plate("label_coffee", "아이스커피", (40, 26, 20), CREAM, (400, 120), 66); plate("label_orange", "오렌지", (255, 246, 226), (226, 104, 12), (400, 154), 92); plate("label_grain", "미숫가루", (255, 246, 226), (122, 84, 48), (400, 154), 84); plate("label_fire", "철판 불", (255, 246, 226), RED, (400, 114), 78)
plate("label_trash", "버리는 곳", (52, 56, 60), CREAM, (480, 120), 76); plate("sign_shut", "준비중", (246, 238, 220), COCOA, (480, 260), 132); plate("sign_open", "영업중", (196, 38, 26), CREAM, (480, 260), 132)
im = Image.new("RGB", (400, 400), (226, 229, 232)); D = ImageDraw.Draw(im); D.rounded_rectangle([24, 24, 376, 210], 18, fill=(24, 38, 30)); center(D, (200, 118), "06:40", font(HEAVY, 122), (126, 240, 150)); center(D, (200, 270), "출퇴근 기록기", font(HEAVY, 52), INK); center(D, (200, 336), "카드를 넣어 주세요", font(BOLD, 34), (110, 116, 124)); save("timeclock", im)

# ---------- 재질 ----------
mats = []
def mat(name, color="ffffff", tex="", nrm="", metal=0., smooth=.3, bump=1., tile=1., emit=0., alpha=1., cut=0.):
    c = hexc(color); mats.append(dict(name=name, r=round(c[0], 4), g=round(c[1], 4), b=round(c[2], 4), a=alpha, tex=tex, normal=nrm, metallic=metal, smoothness=smooth, bump=bump, tiling=tile, emission=emit, cutoff=cut))
mat("BreadA", tex="bread_0", nrm="bread", smooth=.12); mat("BreadB", tex="bread_0", nrm="bread", smooth=.12); mat("Crust", tex="crust", nrm="bread", smooth=.25)
mat("EggA", tex="egg_0", nrm="egg", smooth=.55); mat("EggB", tex="egg_0", nrm="egg", smooth=.55)
for k, s_ in (("Ham", .5), ("Bacon", .6), ("Bulgogi", .55)):
    for ab in "AB": mat(k + ab, tex=k.lower() + "_0", nrm={"Ham": "egg", "Bacon": "bacon", "Bulgogi": "bulgogi"}[k], smooth=s_, bump=.4 if k == "Ham" else 1)
for k in ("Hashbrown", "Chicken"):
    for ab in "AB": mat(k + ab, tex=k.lower() + "_0", nrm=k.lower(), smooth=.35)
mat("Tomato", tex="tomato", nrm="egg", bump=.3, smooth=.7); mat("CupClear", "eef6f8", smooth=.9, alpha=.28); mat("DrinkCoffee", "3a2013", smooth=.8); mat("DrinkOrange", "ff9a1f", smooth=.7); mat("DrinkGrain", "cbb08a", smooth=.5); mat("Can", tex="can", metal=.35, smooth=.65)
for k, l in (("LabelDrink", "label_drink"), ("LabelCoffee", "label_coffee"), ("LabelOrange", "label_orange"), ("LabelGrain", "label_grain"), ("LabelFire", "label_fire"), ("LabelTrash", "label_trash"), ("SignShut", "sign_shut"), ("SignOpen", "sign_open")): mat(k, tex=l, smooth=.4)
mat("TimeClock", tex="timeclock", smooth=.5, emit=.35)
mat("HamRim", "c8706a", smooth=.45)
mat("Cabbage", tex="cabbage", nrm="cabbage", smooth=.35); mat("Cheese", tex="cheese", smooth=.55); mat("Pickle", tex="pickle", nrm="egg", bump=.5, smooth=.65); mat("Corn", tex="corn", nrm="corn", smooth=.6)
mat("SauceSweet", "8fae3c", smooth=.85); mat("SauceKetchup", "c21f12", smooth=.85); mat("SauceMayo", "fff1cf", smooth=.75); mat("SauceSpicy", "96170c", smooth=.85); mat("SauceFrench", "e89a63", smooth=.8); mat("SauceMustard", "e3ab0c", smooth=.8); mat("SugarGrain", "ffffff", smooth=.6)
mat("Butter", "ffdc6b", smooth=.65); mat("ButterMelt", "ffd65a", smooth=.95, alpha=.55)
mat("Steel", tex="steel", nrm="steel", metal=1, smooth=.5, bump=.6); mat("SteelDark", "565b5e", tex="steel", metal=1, smooth=.45); mat("Griddle", tex="griddle", nrm="steel", metal=.65, smooth=.48, bump=.5)
mat("Wood", tex="ph_oak", nrm="ph_oak", smooth=.42); mat("WoodDark", "a87450", tex="ph_walnut", nrm="ph_walnut", smooth=.42); mat("Tile", tex="tile", nrm="tile", smooth=.82, tile=2); mat("Floor", tex="ph_floor", nrm="ph_floor", smooth=.6, tile=2); mat("Wall", "f2e4c6", smooth=.1); mat("WallNavy", "1c4354", smooth=.2)
mat("PlasticWhite", "f3f1ea", smooth=.55); mat("PlasticBlack", "1c1e20", smooth=.5); mat("PlasticRed", "b3271c", smooth=.55); mat("PlasticYolk", "ffb92e", smooth=.55); mat("Rubber", "26282a", smooth=.25)
mat("Paper", tex="paper", smooth=.22); mat("PaperPlain", "fbf5e6", smooth=.12); mat("Cardboard", "b98d5c", smooth=.08); mat("Glass", "e2f0f2", smooth=.95, alpha=.1)
mat("Plaster", "f4ead6", smooth=.12); mat("Ceiling", "f7f3ea", smooth=.05); mat("Panel", "fff6e6", smooth=.3, emit=3.); mat("Bench", "b5452c", smooth=.3); mat("PosterA", tex="poster_a", smooth=.35, emit=.12); mat("PosterB", tex="poster_b", smooth=.35, emit=.12)
for m_ in [q for v in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../assets/polyhaven.json"))).values() for q in v["materials"]]: mat(m_["name"], tex=m_["tex"], nrm=m_["nrm"], metal=m_["metal"], smooth=m_["smooth"], alpha=m_["alpha"], cut=m_["cut"])
for k in ("cabbage", "cabbageball", "corn", "pickle", "bacon", "bulgogi"): mat("Fill_" + k, tex="fill_" + k, smooth=.4)
mat("Sign", tex="sign", smooth=.4, emit=.35); mat("Menu", tex="menu", smooth=.3, emit=.12); mat("Staff", tex="staff", smooth=.3); mat("Tablet", tex="tablet", smooth=.85, emit=.9); mat("Lamp", "ffd9a0", smooth=.5, emit=4.)
for k, l in (("Sweet", "sweet"), ("Ketchup", "ketchup"), ("Mayo", "mayo"), ("Spicy", "spicy"), ("French", "french"), ("Mustard", "mustard"), ("Sugar", "sugar"), ("Butter", "butter"), ("Gloves", "gloves")): mat("Label" + k, tex="label_" + l, smooth=.5)
mat("Egg Shell", "e9b98c", smooth=.35); mat("Glove", "23282d", nrm="glove", smooth=.52, bump=.5); mat("Skin", "d8a684", nrm="skin", smooth=.34, bump=.35); mat("Sleeve", "ffb92e", smooth=.1)
for p_ in ("k1", "k2", "k3", "k4", "k5", "k6", "k7", "k8", "k9"):  # Rocketbox 손님
    mat(f"p_{p_}_body", tex=f"p_{p_}_body", nrm=f"p_{p_}_body", smooth=.18); mat(f"p_{p_}_head", tex=f"p_{p_}_head", nrm=f"p_{p_}_head", smooth=.34); mat(f"p_{p_}_opacity", tex=f"p_{p_}_opacity", smooth=.3, cut=.35)
mat("Leaf", "4c8f3b", smooth=.4); mat("Brick", tex="ph_brick", nrm="ph_brick", smooth=.15); mat("Terracotta", "b8643f", smooth=.2); mat("Night", "18263a", smooth=.3); mat("Window", "ffcf7a", smooth=.4, emit=1.6)
json.dump({"items": mats}, open(os.path.join(RES, "Data/materials.json"), "w"), indent=1)
print(len(os.listdir(TEX)), "textures", len(mats), "materials")
