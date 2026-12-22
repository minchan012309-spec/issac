"""효과음과 배경음악을 전부 합성한다(샘플·기존 곡 사용 없음). 사용: python audio.py <루트>"""
import os, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile
SR = 44100; OUT = os.path.join(sys.argv[1], "Assets/Noreut/Resources/Audio"); r = np.random.default_rng(5)
t = lambda d: np.arange(int(SR * d)) / SR
def bp(x, lo, hi, o=2): return sosfilt(butter(o, [lo, hi], "band", fs=SR, output="sos"), x)
def nz(d): return r.standard_normal(int(SR * d))
def env(d, a, k): x = t(d); return np.minimum(1, x / a) * np.exp(-x * k)
def tone(f, d, k, h=(1, .3, .1), a=.003): x = t(d); return sum(v * np.sin(2 * np.pi * f * (i + 1) * x) for i, v in enumerate(h)) * env(d, a, k)
def put(y, x, at): i = int(at * SR); n = min(len(x), len(y) - i); y[i:i + n] += x[:n]; return y
def loop(x, f=.5): n = int(f * SR); w = np.linspace(0, 1, n); y = x[:-n].copy(); y[:n] = y[:n] * np.sqrt(w) + x[-n:] * np.sqrt(1 - w); return y
def save(n, x, pk=.8):
    x = np.asarray(x); x = x / (abs(x).max() + 1e-9) * pk; w = f"/tmp/_{n}.wav"; wavfile.write(w, SR, (x * 32767).astype(np.int16)); subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", w, "-c:a", "libvorbis", "-q:a", "5", f"{OUT}/{n}.ogg"], check=True); os.remove(w)
def crackle(d, rate, lo, hi):
    y = np.zeros(int(SR * d))
    for _ in range(int(d * rate)): L = r.uniform(.002, .012); put(y, bp(nz(L), lo, hi, 1) * np.exp(-t(L) * 500) * r.exponential(1), r.uniform(0, d - .02))
    return y
save("sizzle", loop(bp(nz(6.5), 2500, 9500) * .3 * (1 + .25 * np.sin(t(6.5) * 2.1)) + crackle(6.5, 130, 1800, 9000) * 1.3), .6)
save("place", bp(nz(.7), 1800, 9000) * env(.7, .01, 5) + tone(110, .7, 40) * 1.2 + crackle(.7, 90, 2000, 9000) * np.exp(-t(.7) * 3))
save("flip", put(put(np.zeros(int(.6 * SR)), bp(nz(.13), 500, 2600) * env(.13, .05, 12) * .8, 0), bp(nz(.45), 2200, 9000) * env(.45, .004, 8) + tone(150, .45, 45), .15))
save("scrape", bp(nz(.28), 2500, 7000) * env(.28, .03, 9) + tone(3100, .28, 16, (1, .5)) * .1)
save("crack", put(crackle(.45, 260, 900, 6000) * np.exp(-t(.45) * 14) * 3 + tone(420, .45, 60), bp(nz(.2), 200, 900) * env(.2, .02, 18), .12))
save("squirt", bp(nz(.38), 300, 1500) * env(.38, .04, 6) * (1 + .7 * np.sin(2 * np.pi * (38 + 30 * t(.38)) * t(.38))))
save("sprinkle", crackle(.4, 420, 5000, 13000)); save("soft", bp(nz(.16), 200, 1800) * env(.16, .006, 28) + tone(140, .16, 45) * .6)
save("crunch", crackle(.3, 330, 1200, 7000) * np.exp(-t(.3) * 7)); save("wrap", (bp(nz(.75), 1800, 11000) * abs(bp(nz(.75), 2, 18, 1)) * 6 + crackle(.75, 160, 1500, 9000)) * np.minimum(1, (.75 - t(.75)) * 8))
save("glove", put(bp(nz(.4), 600, 4000) * env(.4, .1, 7) * .5, bp(nz(.1), 700, 5000) * env(.1, .001, 50) * 1.6, .28)); save("bell", tone(1760, 1.3, 3.4, (1, .5, .28, .12)) + tone(2217, 1.3, 4) * .5)
save("ding", put(tone(1318, .7, 6), tone(1760, .55, 6), .09)); save("perfect", put(put(put(np.zeros(int(1.1 * SR)), tone(1046, .6, 6), 0), tone(1318, .6, 6), .08), tone(2093, .8, 4.5), .16))
save("cash", put(put(crackle(.8, 60, 3000, 9000) * .3, tone(2400, .5, 8, (1, .6, .4)), .1), tone(3200, .6, 6, (1, .6, .3)), .17)); save("error", put(tone(196, .4, 8, (1, .6, .5, .4)), tone(156, .28, 9, (1, .6, .5, .4)), .12))
save("printer", bp(nz(.7), 1500, 6000) * (np.sin(2 * np.pi * 27 * t(.7)) > 0) * .5 + tone(740, .7, 0, (1, .5)) * .1 * (np.sin(2 * np.pi * 13 * t(.7)) > 0)); save("delivery", sum((put(np.zeros(int(1.2 * SR)), tone(f, .4, 8), a) for f, a in ((880, 0), (1174, .12), (1480, .24), (1174, .5), (1760, .62))), np.zeros(int(1.2 * SR))))
save("click", tone(900, .07, 70)); save("trash", bp(nz(.4), 120, 1100) * env(.4, .004, 14) + tone(85, .4, 18)); save("angry", sum(tone(f, .55, 5, (1, .8, .5, .3)) * (1 + .3 * np.sin(t(.55) * 60)) for f in (146, 155))); save("combo", put(put(tone(784, .5, 9), tone(988, .4, 9), .06), tone(1174, .38, 9), .12))
save("ambience", loop(bp(nz(12.5), 80, 500) * .5 + bp(nz(12.5), 500, 1600) * .12 * (1 + .6 * np.sin(t(12.5) * .9))), .35)
# 배경음악: 96bpm, 8마디 두 번. 직접 짠 진행 F6 - Dm9 - Gm7 - C9
bt = 60 / 96; N = 64; y = np.zeros(int((N * bt + 2) * SR)); hz = lambda m: 440 * 2 ** ((m - 69) / 12)
ch = [(53, 57, 60, 62), (50, 57, 60, 64), (55, 58, 62, 65), (48, 58, 62, 64)]; mel = [72, None, 74, 77, None, 74, 72, 69, 70, None, 74, None, 72, 70, 67, None, 69, 72, None, 74, 76, None, 74, 69, 70, 74, 77, None, 76, 74, 72, None]
for b in range(N):
    c = ch[b // 4 % 4]; s0 = b * bt
    if b % 4 in (0, 2): [put(y, tone(hz(n), 1.5, 2.2, (1, .22, .06), .008) * .14, s0 + (.02 * i if b % 4 == 0 else bt * .5)) for i, n in enumerate(c)]
    put(y, tone(hz(c[0] - 12 + (7 if b % 4 == 3 else 0)), .55, 5, (1, .35)) * .34, s0)
    if b % 2 == 0: k = t(.28); put(y, np.sin(2 * np.pi * (48 * k + 9 * (1 - np.exp(-k * 28)))) * np.exp(-k * 13) * .55, s0)
    else: put(y, bp(nz(.16), 900, 6500) * env(.16, .001, 26) * .2, s0)
    for h in (0, .56): put(y, bp(nz(.05), 7000, 14000) * env(.05, .001, 85) * .09, s0 + h * bt)
    if b >= 16:
        for h in range(2):
            m = mel[((b - 16) * 2 + h) % 32]
            if m and not (b >= 48 and h and b % 3 == 0): put(y, tone(hz(m), .7, 5.5, (1, .05, .16), .004) * .17, s0 + h * bt * 1.08 / 2)
n = int(N * bt * SR); y[:len(y) - n] += y[n:]; save("music", y[:n], .7)
