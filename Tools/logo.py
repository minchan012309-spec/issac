"""타이틀 로고와 아이콘. 폰트를 쓰지 않고 획을 직접 정의해 소스로 짠 글씨처럼 그린다. 사용: python logo.py <루트>"""
import os, re, sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd

OUT = sys.argv[1] + "/Assets/Noreut/Resources/Textures/"
rng = np.random.default_rng(7)

# 음절마다 100x100 칸 안의 획. (경로, 굵기 배율). 끝으로 갈수록 가늘어진다.
G = {
    "꿈": [("M10 13 L42 9 C43 20 40 30 33 38", .92), ("M56 10 L90 6 C91 18 88 28 81 36", .92), ("M3 51 C30 46 66 45 97 47", 1), ("M50 48 L50 60", .9)],
    "꾸": [("M10 15 L42 10 C43 26 38 40 26 50", .95), ("M56 11 L91 7 C92 24 87 38 76 47", .95), ("M2 65 C30 60 68 58 98 61", 1), ("M50 62 C51 76 50 88 47 98", 1)],
    "던": [("M54 12 C40 11 26 12 13 15 C12 27 12 37 14 47 C28 49 42 47 57 43", .95), ("M58 28 L80 26", .85), ("M82 3 C83 24 83 44 81 62", 1), ("M27 64 C26 76 27 84 30 91 C48 94 68 93 90 88", 1)],
    "순": [("M50 3 C47 21 33 35 9 42", 1.02), ("M52 15 C60 28 74 36 93 39", .95), ("M2 58 C30 53 68 52 98 54", 1.03), ("M52 55 C52 63 52 67 51 71", .9), ("M22 72 C21 82 22 89 26 95 C46 98 66 97 88 92", 1.03)],
    "채": [("M27 7 L43 11", .9), ("M5 29 C22 25 40 24 57 25", .95), ("M33 30 C32 52 22 69 3 82", 1), ("M34 46 C40 58 48 66 59 72", .92), ("M70 9 C71 36 71 62 69 87", .92), ("M71 46 L88 45", .8), ("M91 1 C93 34 93 68 90 99", 1.05)],
    "가": [("M7 22 C24 18 40 16 55 17 C56 46 40 72 9 90", 1.05), ("M76 0 C78 34 78 68 75 100", 1.08), ("M78 46 C86 44 93 44 101 46", .95)],
    "되": [("M58 13 C44 11 28 12 14 16 C13 26 13 34 15 42 C30 45 44 43 60 39", .95), ("M37 45 L37 63", .85), ("M3 72 C24 66 44 64 66 64", 1), ("M84 2 C86 34 86 66 83 98", 1.05)],
    "었": [("M29 9 C15 9 8 18 8 28 C8 40 17 47 29 47 C41 47 49 39 49 28 C49 17 41 9 30 9", .85), ("M54 27 L74 26", .85), ("M77 2 C79 20 79 38 77 54", 1), ("M31 58 C28 73 19 84 5 93", .92), ("M32 70 C36 79 41 84 48 88", .85), ("M70 60 C68 74 62 83 52 91", .92), ("M71 71 C76 81 84 88 95 92", .85)],
    "나": [("M13 11 C11 34 12 54 16 74 C32 75 46 72 60 66", 1), ("M78 0 C80 34 80 68 77 100", 1.05), ("M80 44 C88 42 95 42 102 44", .95)],
    "요": [("M34 57 L36 77", .9), ("M66 56 L65 76", .9), ("M1 86 C30 80 70 79 99 82", 1.02)],
}

def points(path):
    v = [float(x) if re.match(r"[-\d.]", x) else x for x in re.findall(r"[MLC]|-?[\d.]+", path)]; i = 0; P = []; cur = None
    while i < len(v):
        k = v[i]; i += 1
        if k == "M": cur = np.array(v[i:i + 2]); i += 2; continue
        while i < len(v) and not isinstance(v[i], str):
            n = 1 if k == "L" else 3; q = [cur] + [np.array(v[i + 2 * j:i + 2 * j + 2]) for j in range(n)]; i += 2 * n; t = np.linspace(0, 1, 26)[:, None]
            P.append(q[0] * (1 - t) + q[1] * t if n == 1 else q[0] * (1 - t) ** 3 + 3 * q[1] * t * (1 - t) ** 2 + 3 * q[2] * t * t * (1 - t) + q[3] * t ** 3); cur = q[-1]
    return np.concatenate(P)

class Art:
    def __init__(s, w, h): s.w, s.h = w, h; s.rgb = np.zeros((h, w, 3)); s.a = np.zeros((h, w)); s.Y, s.X = np.mgrid[0:h, 0:w].astype(np.float32)
    def over(s, col, m):
        m = np.clip(m, 0, 1); a = m + s.a * (1 - m); s.rgb = np.where(a[..., None] > 1e-4, (np.asarray(col) * m[..., None] + s.rgb * (s.a * (1 - m))[..., None]) / np.maximum(a, 1e-4)[..., None], s.rgb); s.a = a
    def strokes(s, items):  # [(점들 px, 반지름 배열)] → 부호 거리
        f = np.full((s.h, s.w), 1e3, np.float32)
        for p, r in items:
            m = r.max() + 60; x0, x1 = int(max(0, p[:, 0].min() - m)), int(min(s.w, p[:, 0].max() + m)); y0, y1 = int(max(0, p[:, 1].min() - m)), int(min(s.h, p[:, 1].max() + m)); X, Y = s.X[y0:y1, x0:x1], s.Y[y0:y1, x0:x1]; g = f[y0:y1, x0:x1]
            for a, b, q0, q1 in zip(p[:-1], p[1:], r[:-1], r[1:]):  # 굵기가 변하는 캡슐을 이어 매끈한 획을 만든다
                d = b - a; k = np.clip(((X - a[0]) * d[0] + (Y - a[1]) * d[1]) / max(d @ d, 1e-6), 0, 1); np.minimum(g, np.hypot(X - a[0] - k * d[0], Y - a[1] - k * d[1]) - (q0 + k * (q1 - q0)), out=g)
        return f

def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255.
def grow(f, k): return np.clip(.5 + k - nd.distance_transform_edt(f > 0), 0, 1) if k > 0 else np.clip(.5 - f, 0, 1)
def soft(n, s, h, w): a = nd.gaussian_filter(rng.random((h // n + 2, w // n + 2)), s); a = (a - a.min()) / (a.max() - a.min()); return nd.zoom(a, n, order=1)[:h, :w]
def puffy(A, f, base, dark, light, R, spec=.9, gloss=40):
    """튀어나온 소스처럼 빛을 받게 칠한다."""
    d = nd.distance_transform_edt(f < 0); t = np.clip(d / R, 0, 1); z = nd.gaussian_filter(np.sqrt(1 - (1 - t) ** 2) * R, 2.2); gy, gx = np.gradient(z); n = np.dstack([-gx, -gy, np.full_like(z, 1.0)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    L = np.array([-.42, -.66, .62]); L /= np.linalg.norm(L); df = np.clip(n @ L, 0, 1); H = L + [0, 0, 1]; H /= np.linalg.norm(H); sp = np.clip(n @ H, 0, 1) ** gloss
    c = np.where(df[..., None] < .62, dark + (base - dark) * (df / .62)[..., None], base + (light - base) * ((df - .62) / .38)[..., None])
    A.over(np.clip(c + spec * sp[..., None], 0, 1), np.clip(.5 - f, 0, 1))
def place(ch, x, y, w, h, rot, r):
    a = np.radians(rot); R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]); out = []
    for path, k in G[ch]:
        p = points(path) / 100 - .5; t = np.linspace(0, 1, len(p)); q = r * k * (1.10 - .20 * t + .05 * np.sin(t * 9 + len(path))); out.append(((p * [w, h]) @ R.T + [x, y], q))
    return out
def at(x, y, w, h, rot, u, v): a = np.radians(rot); d = np.array([(u / 100 - .5) * w, (v / 100 - .5) * h]); return np.array([x + d[0] * np.cos(a) - d[1] * np.sin(a), y + d[0] * np.sin(a) + d[1] * np.cos(a)])

def rbox(A, x, y, w, h, r, rot=0):
    a = np.radians(-rot); X = (A.X - x) * np.cos(a) - (A.Y - y) * np.sin(a); Y = (A.X - x) * np.sin(a) + (A.Y - y) * np.cos(a); qx, qy = np.abs(X) - w / 2 + r, np.abs(Y) - h / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
def shadow(A, f, k, dy, amt, blur): A.over(hexc("2a0f06"), nd.shift(nd.gaussian_filter(grow(f, k), blur), (dy, 0), order=0) * amt)

def bread(A, x, y, w, h, rot=0, crust=.05, line=0):
    body = rbox(A, x, y + h * .07, w * .90, h * .86, h * .10, rot); a = np.radians(rot); top = np.full_like(body, 1e3)
    for sx in (-1, 1): cx, cy = -h * .30 * -np.sin(a) + sx * w * .235 * np.cos(a) + x, y - h * .30 * np.cos(a) + sx * w * .235 * np.sin(a); top = np.minimum(top, (np.hypot((A.X - cx) / (w * .275), (A.Y - cy) / (h * .215)) - 1) * h * .2)
    f = nd.gaussian_filter(np.where(np.minimum(body, top) < 0, -1., 1.), h * .022) * h * .03; f = np.where(f < 0, -nd.distance_transform_edt(f < 0), nd.distance_transform_edt(f >= 0)).astype(np.float32) + .5
    if line: shadow(A, f, line, int(line * .8), .45, line * .7); A.over(hexc("4a1c0c"), grow(f, line))
    c = w * crust; puffy(A, f, hexc("c9732a"), hexc("8a4215"), hexc("eda04e"), c * 1.1, .12, 20); g = f + c; n = soft(4, 1.5, A.h, A.w); m = soft(40, 1.6, A.h, A.w); e = np.clip(-g / (w * .085), 0, 1)
    col = hexc("f2b65c") + (hexc("ffe9b8") - hexc("f2b65c")) * (e ** .7 * (.86 + .14 * m))[..., None]; pores = nd.gaussian_filter(np.clip((n - .62) * 7, 0, 1), .8)[..., None]; col = col * (1 - .32 * pores) + hexc('d9963f') * .32 * pores
    A.over(np.clip(col, 0, 1), np.clip(.5 - g, 0, 1)); return f
def egg(A, x, y, r):
    th = np.arctan2(A.Y - y, A.X - x); f = np.hypot(A.X - x, (A.Y - y) * 1.06) - r * (1.03 + .06 * np.sin(3 * th + .6) + .045 * np.sin(5 * th + 2)); puffy(A, f, hexc("fffaf0"), hexc("e3cfae"), hexc("ffffff"), r * .34, .2); y0 = np.hypot(A.X - x + r * .03, A.Y - y + r * .03) - r * .46; shadow(A, y0, 1, 5, .25, 5); puffy(A, y0, hexc("ffb01f"), hexc("e27a08"), hexc("ffd45e"), r * .42, .85, 60); return f
def egg_mask(A, x, y, r): th = np.arctan2(A.Y - y, A.X - x); return np.hypot(A.X - x, (A.Y - y) * 1.06) - r * (1.03 + .06 * np.sin(3 * th + .6) + .045 * np.sin(5 * th + 2))
def butter(A, x, y, w, rot=-10):
    f = rbox(A, x, y, w, w * .62, w * .13, rot); melt = [(np.array([[x - w * .36 + i * w * .06, y + w * .30 + 3 * np.sin(i)] for i in range(13)]), np.full(13, w * .12)), (np.array([[x + w * .22, y + w * .3 + i * w * .04] for i in range(12)]), np.linspace(.10, .125, 12) * w), (np.array([[x - w * .24, y + w * .3 + i * w * .02] for i in range(10)]), np.linspace(.09, .11, 10) * w), (np.array([[x + w * .46, y + w * .24 + i * w * .012] for i in range(8)]), np.full(8, w * .1))]
    m = A.strokes(melt); a = np.minimum(f, m); A.over(hexc("4a1c0c"), grow(a, 7)); puffy(A, m, hexc("ffd23c"), hexc("e09a10"), hexc("fff0a0"), w * .1, .7); shadow(A, f, 0, 5, .3, 5); puffy(A, f, hexc("ffdf62"), hexc("eeb01e"), hexc("fff5b8"), w * .10, .3); return a

def words(A, letters, r, base, dark, light, rim, line, extra=None):
    f = A.strokes([s for l in letters for s in place(*l, r)]); 
    if extra is not None: f = np.minimum(f, extra)
    shadow(A, f, rim + line, 14, .5, 10); A.over(hexc("4a1c0c"), grow(f, rim + line)); A.over(hexc("fff3d6"), grow(f, rim)); 
    if extra is not None: f = A.strokes([s for l in letters for s in place(*l, r)])
    puffy(A, f, base, dark, light, r * .95); return f
RED, CHO = [hexc(c) for c in ("e2301c", "8c0f0c", "ff6a45")], [hexc(c) for c in ("6b2a14", "36110a", "a4512a")]

def logo():
    A = Art(1800, 1540); bread(A, 900, 770, 1480, 1360, -2, .042, 14)
    T = [("꿈", 520, 282, 236, 256, -7), ("꾸", 808, 246, 240, 246, 0), ("던", 1094, 270, 240, 248, 5)]; q = at(*T[0][1:], 50, 80)
    ms = rbox(A, q[0], q[1], 142, 100, 26, -7); words(A, T, 20, *CHO, 13, 9, ms); bread(A, q[0], q[1], 142, 104, -7, .11)
    B = [("되", 420, 1238, 230, 250, -5), ("었", 722, 1262, 250, 250, -1), ("나", 1030, 1258, 226, 244, 2), ("요", 1340, 1232, 250, 240, 6)]; e = at(*B[3][1:], 50, 26); words(A, B, 20, *CHO, 13, 9, egg_mask(A, *e, 62)); egg(A, *e, 62)
    M = [("순", 415, 742, 478, 476, -5), ("채", 912, 734, 474, 490, 1), ("가", 1395, 740, 440, 488, 5)]
    f = A.strokes([(np.array([[x, y + i * 5] for i in range(n)]), np.linspace(15, 21, n)) for x, y, n in ((560, 962, 11), (1112, 968, 8))]); words(A, M, 41, *RED, 19, 13, f)
    f2 = A.strokes([s for l in M for s in place(*l, 41)]); puffy(A, np.minimum(f, f2), *RED, 38); butter(A, 1392, 312, 190, -12); return A
def icon():
    A = Art(1024, 1024); A.over(hexc("ffc845") * (1 - .10 * ((A.X - 512) ** 2 + (A.Y - 460) ** 2) / 512 ** 2)[..., None], np.ones((1024, 1024))); bread(A, 512, 530, 930, 880, -2, .05, 14)
    words(A, [("순", 298, 600, 372, 440, -4), ("채", 726, 596, 372, 460, 3)], 37, *RED, 17, 12); butter(A, 512, 262, 170, -10); return A

def save(A, name, alpha):
    im = Image.fromarray((np.dstack([np.clip(A.rgb, 0, 1), A.a]) * 255).astype(np.uint8), "RGBA")
    if alpha: im = im.crop(im.getbbox()); im.thumbnail((1400, 1400), Image.LANCZOS)
    else: im = im.convert("RGB")
    im.save(OUT + name + ".png", optimize=True); print(name, im.size)
for n in sys.argv[2:] or ("logo", "icon"): save(logo() if n == "logo" else icon(), n, n == "logo")
