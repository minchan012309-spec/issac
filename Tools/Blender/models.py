"""모든 3D 모델을 만들어 FBX로 내보낸다. 사용: python models.py <루트> [이름 ...]
좌표는 전부 Unity 기준(x 오른쪽, y 위, z 앞)으로 쓰고 V()에서 Blender 좌표로 바꾼다."""
import json, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector
from scipy.ndimage import gaussian_filter

ROOT = sys.argv[1]; ONLY = set(sys.argv[2:])
OUT = os.path.join(ROOT, "Assets/Noreut/Resources/Models")
parts = []
HQ = False  # True면 텍스처로 구울 원본을 만든다. 게임에는 가벼운 모양만 내보낸다.
V = lambda p: Vector((-p[0], -p[2], p[1]))

def getmat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)
def mesh(name, verts, faces, mats, uvs=None, fm=None, smooth=True):
    """faces: Unity에서 봤을 때 바깥 방향이 일관되기만 하면 되고 법선은 다시 계산한다."""
    me = bpy.data.meshes.new(name); me.from_pydata([V(v) for v in verts], [], faces); ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for m in ([mats] if isinstance(mats, str) else mats): me.materials.append(getmat(m))
    if fm is not None: me.polygons.foreach_set("material_index", fm)
    uv = me.uv_layers.new(name="UVMap")
    if uvs is not None:
        for l in me.loops: uv.data[l.index].uv = uvs[l.vertex_index]
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons)); me.update(); parts.append(ob); return ob
def recalc(ob):
    b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(ob.data); b.free(); return ob
def boxuv(ob, s=1.):
    me = ob.data; uv = me.uv_layers.active.data
    for p in me.polygons:
        a = max(range(3), key=lambda i: abs(p.normal[i]))
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = ((c.y, c.z), (-c.x, c.z), (-c.x, -c.y))[a]; uv[li].uv = uv[li].uv * s
    return ob
def box(size, pos, mat, bev=.004, seg=3, uv=1., name="box", rot=(0, 0, 0), taper=1.):
    x, y, z = (s / 2 for s in size)
    vs = [(sx * x * (taper if sy < 0 else 1), sy * y, sz * z * (taper if sy < 0 else 1)) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    ob = mesh(name, [spin(v, rot, pos) for v in vs], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], mat, smooth=True); recalc(ob)
    if not HQ: seg = 1; bev = bev if bev > .006 else 0
    if bev:
        b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.bevel(b, geom=b.edges[:], offset=min(bev, min(size) * .45), segments=seg, profile=.5, affect='EDGES'); b.to_mesh(ob.data); b.free()
        for p in ob.data.polygons: p.use_smooth = True
        hard(ob)
    return boxuv(ob, uv)
def hard(ob, deg=35):
    ob.data.set_sharp_from_angle(angle=math.radians(deg)) if hasattr(ob.data, "set_sharp_from_angle") else None
def spin(v, r, o=(0, 0, 0)):
    x, y, z = v; a, b, c = (math.radians(k) for k in r)
    y, z = y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a)
    x, z = x * math.cos(b) + z * math.sin(b), -x * math.sin(b) + z * math.cos(b)
    x, y = x * math.cos(c) - y * math.sin(c), x * math.sin(c) + y * math.cos(c)
    return (x + o[0], y + o[1], z + o[2])
def lathe(prof, pos, mat, n=0, name="lathe", rot=(0, 0, 0), uvs=(4, 1), sharp=40):
    vs, uv, fs = [], [], []; n = (n or 48) if HQ else min(n or 18, 18)
    L = len(prof)
    for j in range(n + 1):
        a = 2 * math.pi * j / n
        for i, (r, y) in enumerate(prof): vs.append(spin((r * math.sin(a), y, -r * math.cos(a)), rot, pos)); uv.append((uvs[0] * j / n, uvs[1] * i / (L - 1)))
    for j in range(n):
        for i in range(L - 1): fs.append((j * L + i, (j + 1) * L + i, (j + 1) * L + i + 1, j * L + i + 1))
    ob = mesh(name, vs, fs, mat, uv); b = bmesh.new(); b.from_mesh(ob.data)
    bmesh.ops.dissolve_degenerate(b, dist=1e-6, edges=b.edges); bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-6); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(ob.data); b.free(); hard(ob, sharp); return ob
def cyl(r, h, pos, mat, bev=.003, r2=None, **k):
    r2 = r if r2 is None else r2; b = min(bev, h * .4, r * .4)
    return lathe([(0, 0), (r - b, 0), (r - b * .3, b * .3), (r, b), (r2, h - b), (r2 - b * .3, h - b * .3), (r2 - b, h), (0, h)], pos, mat, **k)
def quad(w, h, pos, mat, face="front", rot=(0, 0, 0), name="quad"):
    p = [(-w/2, -h/2), (w/2, -h/2), (w/2, h/2), (-w/2, h/2)]
    vs = [spin((a, b, 0) if face == "front" else (a, 0, b), rot, pos) for a, b in p]
    ob = mesh(name, vs, [(0, 1, 2, 3)], mat, [(0, 0), (1, 0), (1, 1), (0, 1)], smooth=False)
    want = V(spin((0, 0, -1) if face == "front" else (0, 1, 0), rot)); ob.data.update()
    if ob.data.polygons[0].normal.dot(want) < 0: ob.data.flip_normals()
    return ob
def curved_label(r, h, y, ang, mat, pos=(0, 0, 0)):
    n = 16 if HQ else 8; vs, uv, fs = [], [], []
    for j in range(n + 1):
        a = math.radians(-ang / 2 + ang * j / n)
        for k in (0, 1): vs.append((pos[0] + r * math.sin(a), pos[1] + y + h * k, pos[2] - r * math.cos(a))); uv.append((j / n, k))
    for j in range(n): fs.append((2*j, 2*j+2, 2*j+3, 2*j+1))
    ob = mesh("label", vs, fs, mat, uv); ob.data.update(); m = ob.data.polygons[n // 2]
    if m.normal.dot(V((0, 0, -1))) < 0: ob.data.flip_normals()
    return ob
def field(seed, sig, n=128):
    r = np.random.default_rng(seed); a = gaussian_filter(r.standard_normal((n, n)), sig, mode="wrap"); a /= abs(a).max()
    return lambda u, v: float(a[int(v * (n - 1)) % n, int(u * (n - 1)) % n])
def slab(w, d, h, mats, p=5, amp=.0008, sig=5, seed=1, droop=0., wave=None, pos=(0, 0, 0), nr=0, na=0, wob=0., name="slab", rot=0):
    """윗면/아랫면/옆면 재질이 따로인 얇은 음식 판."""
    nr, na, ns, nb = (nr or 18, na or 72, 5, 6) if HQ else (min(nr or 3, 3), min(na or 28, 28), 2, 1)
    f = field(seed, sig); g = field(seed + 9, 3); vs, uv, fs, fm = [], [], [], []; rows = []
    rad = min(h * .5, .009)
    prof = [("t", i / nr) for i in range(nr + 1)] + [("s", k / (ns + 1)) for k in range(1, ns + 1)] + [("b", 1 - i / nb) for i in range(nb + 1)]
    for kind, t in prof:
        for j in range(na):
            a = 2 * math.pi * j / na; c, s_ = math.cos(a), math.sin(a); R = (abs(c) ** p + abs(s_) ** p) ** (-1 / p)
            R *= 1 + wob * g(j / na, .5)
            inset = rad / (min(w, d) / 2)
            if kind == "s": rr = 1 - inset + inset * math.sin(math.pi * t); y = h / 2 + h / 2 * math.cos(math.pi * t)
            else: rr = t * (1 - inset); y = h if kind == "t" else 0
            x, z = R * c * rr * w / 2, R * s_ * rr * d / 2; U, W = x / w + .5, z / d + .5
            n = f(U, W) * amp * 6
            y += n if kind == "t" else n * .3 if kind == "b" else n * (1 - t * .7)
            y -= droop * max(0, (x * x + z * z) / (w * w / 4) - .75)
            if wave: y += wave(x, z)
            vs.append(spin((x, y, z), (0, rot, 0), pos)); uv.append((U, W))
    n = len(prof)
    for i in range(n - 1):
        for j in range(na): k = (j + 1) % na; fs.append((i*na+j, i*na+k, (i+1)*na+k, (i+1)*na+j)); fm.append(0 if i < nr else 1 if i >= nr + ns else 2)
    ob = mesh(name, vs, fs, mats, uv, fm); b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-6); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(ob.data); b.free(); return ob
def tube(pts, r, mat, n=8, flat=1., name="tube", closed_caps=True, uv=(1, 6)):
    pts = [np.array(p, float) for p in pts]; vs, uvs, fs = [], [], []
    rs = r if isinstance(r, (list, tuple)) else [r] * len(pts); up = np.array([0, 1, 0.])
    for i, p in enumerate(pts):
        t = pts[min(i+1, len(pts)-1)] - pts[max(i-1, 0)]; t /= np.linalg.norm(t) + 1e-9
        s_ = np.cross(up if abs(t[1]) < .95 else np.array([1, 0, 0.]), t); s_ /= np.linalg.norm(s_) + 1e-9; q = np.cross(t, s_)
        for j in range(n): a = 2 * math.pi * j / n; vs.append(tuple(p + s_ * math.cos(a) * rs[i] + q * math.sin(a) * rs[i] * flat)); uvs.append((uv[0] * j / n, uv[1] * i / len(pts)))
    for i in range(len(pts) - 1):
        for j in range(n): k = (j+1) % n; fs.append((i*n+j, i*n+k, (i+1)*n+k, (i+1)*n+j))
    if closed_caps: fs += [tuple(range(n)), tuple(range((len(pts)-1)*n, len(pts)*n))]
    return recalc(mesh(name, vs, fs, mat, uvs))
def shreds(count, R, mats, y0, dy, L=(.03, .06), w=.0028, seed=0, dome=0., flat=.35, n=5, name="shred", sq=False, pos=(0, 0, 0), rz=None):
    r = random.Random(seed)
    for i in range(count):
        a = r.uniform(0, 6.28); q = math.sqrt(r.random()) * R; x, z = (r.uniform(-R, R), r.uniform(-(rz or R), rz or R)) if sq else (q * math.cos(a), q * math.sin(a))
        th = r.uniform(0, 6.28); l = r.uniform(*L); c = r.uniform(-1.8, 1.8); y = y0 + dy * r.random(); tilt = r.uniform(-.25, .25); pts = []
        for k in range(8):
            t = k / 7 - .5; ang = th + c * t; rr = min(1, math.hypot(x, z) / R)
            pts.append((pos[0] + x + math.cos(ang) * l * t, pos[1] + y + dome * (1 - rr * rr) + tilt * l * t + .004 * math.sin(t * 5 + i), pos[2] + z + math.sin(ang) * l * t))
        tube(pts, [w * (.55 if k in (0, 7) else 1) for k in range(8)], mats[r.randrange(len(mats))], n=n, flat=flat, name=name, uv=(.05, .25))
def ball(c, r, mat, name="ball", n=24):
    r = (r,) * 3 if not isinstance(r, tuple) else r; k = 14 if HQ else 5
    ob = lathe([(math.sin(math.pi * i / k), -math.cos(math.pi * i / k)) for i in range(k + 1)], (0, 0, 0), mat, n=n if HQ else 7, name=name, sharp=180)
    for v in ob.data.vertices: v.co = Vector((v.co.x * r[0], v.co.y * r[2], v.co.z * r[1])) + V(c)
    return ob
def join(name, obs):
    obs = [o for o in obs]; bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True); parts.remove(o)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1: bpy.ops.object.join()
    obs[0].name = name; obs[0].data.name = name; parts.append(obs[0]); return obs[0]

# ================= 음식 =================
def bread(): slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], p=5, amp=.00025, sig=7, wob=.02)
def egg(): slab(.146, .142, .013, ["EggA", "EggB", "EggA"], p=4, amp=.0009, sig=6, seed=4, wob=.07)
def ham(): slab(.136, .136, .0055, ["HamA", "HamB", "HamRim"], p=2, amp=.0003, sig=12, seed=5)
def ribbon(w, d, mats, amp, pos, ph, rot=0, n=12):
    """물결치는 얇은 띠. 윗면과 아랫면만 있다."""
    vs, uv, fs, fm = [], [], [], []
    for side in (0, 1):
        for i in range(n + 1):
            for j in (0, 1): x = (i / n - .5) * w; vs.append(spin((x, amp * (1 + math.sin(x * 95 + ph)) + (.0035 if side == 0 else 0), (j - .5) * d * (1 + .04 * math.sin(i * 1.9 + j))), (0, rot, 0), pos)); uv.append((i / n, j))
        o = side * (n + 1) * 2; fs += [(o + 2*i, o + 2*i+1, o + 2*i+3, o + 2*i+2) for i in range(n)]; fm += [side] * n
    o = (n + 1) * 2
    for j in (0, 1): fs += [(2*i + j, 2*i + 2 + j, o + 2*i + 2 + j, o + 2*i + j) for i in range(n)]; fm += [0] * n
    return recalc(mesh("ribbon", vs, fs, mats, uv, fm))
def bacon():
    for i in range(3): ribbon(.152, .05, ["BaconA", "BaconB"], .0045, (0, 0, (i - 1) * .045), i * 2, (i - 1) * 1.5)
def bulgogi():
    slab(.13, .13, .009, ["BulgogiA", "BulgogiB", "BulgogiA"], p=3, amp=.0012, sig=4, seed=9, wob=.12)
    r = random.Random(3)
    for i in range(7): a = i * .9 + .3; q = .034 if i else 0; slab(.05, .026, .008, ["BulgogiA"] * 3, p=2.4, amp=.001, seed=i, pos=(math.cos(a) * q, .006, math.sin(a) * q), nr=1, na=10, rot=r.uniform(0, 360), wob=.15)
def hashbrown(): slab(.13, .105, .014, ["HashbrownA", "HashbrownB", "HashbrownA"], p=3.2, amp=.0012, sig=4, seed=31, wob=.06)
def chicken(): slab(.135, .13, .017, ["ChickenA", "ChickenB", "ChickenA"], p=2.6, amp=.0018, sig=4, seed=33, wob=.09)
def tomato():
    for i, (x, z) in enumerate([(-.034, -.032), (.034, -.03), (-.002, .036)]): slab(.072, .072, .006, ["Tomato"] * 3, p=2, amp=.0002, sig=9, seed=i, pos=(x, .001 + .003 * (i % 2), z), nr=1, na=16, rot=i * 50)
def cheese(): slab(.142, .142, .0035, ["Cheese"] * 3, p=16, amp=.0001, droop=.012, pos=(0, .002, 0), rot=9)
DOME_R, DOME_H = .066, .05
def dome(q): return DOME_H * max(0., 1 - min(q, 1) ** 2.5) ** .6  # 양배추 공의 높이. q는 가운데서 가장자리까지 0~1
def cabbage():
    """채 썬 양배추를 공처럼 도톰하게 뭉쳐 올린다. 속은 낮은 폴리곤 돔 하나에 채 그림을 입히고, 겉에 진짜 채를 몇 가닥 덮는다."""
    R, H, nr, na, top = DOME_R, DOME_H, 7, 20, dome; r = random.Random(4)
    vs, uv, fs = [(0, H, 0)], [(.5, .5)], []; arc = 0; q0 = 0
    for j in range(1, nr + 1):
        q = math.sin(j / nr * math.pi / 2); arc += math.hypot((q - q0) * R, top(q) - top(q0)); q0 = q
        for i in range(na):
            a = i / na * 6.2832; k = 1 + (r.uniform(-.05, .05) if j < nr else r.uniform(-.09, .06))
            vs.append((math.cos(a) * q * R * k, max(.0005, top(q) + r.uniform(-.0022, .0022)) if j < nr else .0005, math.sin(a) * q * R * k)); uv.append((.5 + math.cos(a) * arc / .2, .5 + math.sin(a) * arc / .22))
    for i in range(na): fs.append((0, 1 + (i + 1) % na, 1 + i))
    for j in range(nr - 1):
        for i in range(na): p, n = 1 + j * na + i, 1 + j * na + (i + 1) % na; fs.append((p, n, n + na, p + na))
    ob = mesh("ball", vs, fs, "Fill_cabbageball", uv); ob.data.update()
    if sum(p.normal.z for p in ob.data.polygons) < 0: ob.data.flip_normals()
    for i in range(22):  # 겉에 걸친 채. 몇 가닥은 끝이 삐져나온다
        a = i * 2.4; q = .92 * math.sqrt((i + .4) / 22); th = a + r.uniform(.7, 2.4); L = r.uniform(.045, .07); c = r.uniform(-.9, .9); pts = []
        for k in range(4):
            t = k / 3 - .5; x = math.cos(a) * q * R + math.cos(th + c * t) * L * t; z = math.sin(a) * q * R + math.sin(th + c * t) * L * t; d = math.hypot(x, z) / R
            pts.append((x, max(.003, top(min(d, 1))) + .0022 + (.006 * abs(t) if i % 4 == 0 else 0), z))
        tube(pts, [.003, .0046, .0046, .0028], "Cabbage", n=3, flat=.45, uv=(.05, .25))
def pickle():
    for i, (x, z) in enumerate([(-.034, -.03), (.034, -.033), (0, .035), (-.045, .03), (.046, .026)]): slab(.05, .05, .004, ["Pickle"] * 3, p=2, amp=.0002, sig=9, seed=i, pos=(x, .001 + .003 * (i % 2), z), nr=1, na=14, rot=i * 40)
def corn():  # 빵에 뿌리면 알갱이 여섯 개
    for i, (x, z) in enumerate([(-.03, -.028), (.026, -.036), (0, 0), (-.04, .022), (.04, .016), (.006, .042)]): ball((x, .0085, z), (.0135, .0085, .0115), "PlasticYolk")
def sauce_dome():  # 양배추 공을 타고 흐르는 소스
    n = 64; pts = []
    for i in range(n + 1):
        t = i / n * 2 - 1; x = .05 * math.sin(i / n * 2 * math.pi * 4) * math.sqrt(1 - .75 * t * t); z = .052 * t; pts.append((x, dome(math.hypot(x, z) / DOME_R) + .005, z))
    tube(pts, .0042, "SauceSweet", n=5, flat=.75)
def sugar_dome():
    r = random.Random(2)
    for i in range(36): a, q = r.uniform(0, 6.28), math.sqrt(r.random()) * .85; k = r.uniform(.002, .0034); box((k, k, k), (q * DOME_R * math.cos(a), dome(q) + .005, q * DOME_R * math.sin(a)), "SugarGrain", bev=0, rot=(r.random() * 90, r.random() * 90, 0))
def sauce():
    n = 48; pts = [(.054 * math.sin(i / n * 2 * math.pi * 4.5) * (1 - .15 * abs(i / n * 2 - 1)), .0032, -.054 + .108 * i / n) for i in range(n + 1)]
    tube(pts, .0045, "SauceSweet", n=5, flat=.75)
def sugar():
    r = random.Random(2)
    for i in range(36): a, q = r.uniform(0, 6.28), math.sqrt(r.random()) * .056; k = r.uniform(.002, .0034); box((k, k, k), (q * math.cos(a), .001, q * math.sin(a)), "SugarGrain", bev=0, rot=(r.random() * 90, r.random() * 90, 0))
def wrapped():
    for y in (.006, .058): slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], amp=.00025, sig=7, pos=(0, y, .018))
    slab(.146, .146, .02, ["EggA"] * 3, p=4, amp=.0012, seed=4, wob=.06, pos=(0, .026, .017)); slab(.166, .158, .088, ["Paper"] * 3, p=9, amp=.0016, sig=5, seed=12, pos=(0, -.001, -.022))
    for s in (-1, 1): box((.05, .0016, .1), (s * .055, .0895, -.035), "Paper", bev=0, rot=(0, s * 22, 0), uv=5)
    cyl(.02, .0018, (0, .0905, -.045), "PlasticRed", bev=.0006)
def eggshell(): lathe([(.0215 * math.sin(math.pi * i / 7) * (1 + .13 * math.cos(math.pi * i / 7)), .027 - .027 * math.cos(math.pi * i / 7)) for i in range(8)], (0, 0, 0), "Egg Shell", n=24)
def melt(): slab(.17, .165, .0016, ["ButterMelt"] * 3, p=2.4, amp=.0002, seed=22, wob=.22, nr=8)

# ================= 도구·주방 =================
def griddle():
    box((1.0, .2, .66), (0, -.115, .0), "Steel", .012, uv=1.4); box((.94, .02, .54), (0, -.006, .03), "Griddle", .003, uv=1.05)
    for s in (-1, 1): box((.012, .075, .56), (s * .478, .026, .03), "Steel", .004)
    box((.968, .1, .012), (0, .038, .306), "Steel", .004); box((.94, .01, .05), (0, -.012, -.275), "SteelDark", .003); box((.968, .028, .01), (0, .0, -.306), "Steel", .004)
    for i in range(4):
        x = -.33 + i * .22; cyl(.03, .012, (x, -.12, -.33), "Steel", rot=(-90, 0, 0)); cyl(.023, .032, (x, -.12, -.34), "PlasticBlack", rot=(-90, 0, 0), bev=.005); box((.005, .02, .004), (x, -.108, -.373), "PlasticRed", .001)
def counter():
    box((3.2, .05, .92), (0, 0, 0), "Steel", .012, uv=1.1); box((3.16, .86, .84), (0, -.455, .02), "WallNavy", .01)
def board(): box((.52, .026, .3), (0, .013, 0), "Wood", .01, uv=2.2)
def pan():
    w, d, h, t = .15, .2, .07, .003
    for s in (-1, 1): box((t, h, d), (s * w / 2, -h / 2, 0), "Steel", .001); box((w, h, t), (0, -h / 2, s * d / 2), "Steel", .001); box((.012, .003, d + .022), (s * (w / 2 + .005), .001, 0), "Steel", .001); box((w + .02, .003, .012), (0, .001, s * (d / 2 + .005)), "Steel", .001)
    box((w, t, d), (0, -h, 0), "Steel", .001)
def rail(): box((1.76, .13, .26), (0, -.07, 0), "Steel", .01, uv=1.3); box((1.7, .004, .22), (0, -.0035, 0), "SteelDark", .001)
def full_cabbage(): slab(.144, .194, .02, ["Cabbage"] * 3, p=9, amp=.003, sig=6, pos=(0, -.025, 0)); shreds(210, .064, ["Cabbage"], -.008, .02, seed=2, dome=.016, sq=True, rz=.085)
def full_cabbageball(): shreds(520, .11, ["Cabbage"], -.02, .03, L=(.08, .13), w=.0021, seed=7, sq=True, rz=.13)
def full_corn():
    slab(.144, .194, .02, ["Corn"] * 3, p=9, amp=.0025, pos=(0, -.024, 0)); r = random.Random(1)
    for i in range(300): x, z = r.uniform(-.066, .066), r.uniform(-.09, .09); ball((x, -.002 + r.random() * .008 + .01 * math.cos(x * 20) * math.cos(z * 14), z), (.0058, .0046, .005), "PlasticYolk" if i % 7 else "SauceMayo", n=8)
def full_pickle():
    r = random.Random(5)
    for i in range(46): slab(.05, .05, .0045, ["Pickle"] * 3, p=2, amp=.0002, seed=i, pos=(r.uniform(-.047, .047), -.03 + i * .0007, r.uniform(-.07, .07)), nr=4, na=28, rot=r.uniform(0, 360), wave=lambda x, z, k=r.uniform(-.35, .35): x * k)
def fill_cheese():
    for i in range(4): slab(.128, .128, .0085, ["Cheese"] * 3, p=16, amp=.0001, pos=(0, -.024 + i * .0095, -.012 + i * .005), nr=1, na=20, rot=(i * 37 % 9) - 4)
def fill_ham():
    for i in range(5): slab(.128, .128, .009, ["HamA", "HamB", "HamRim"], p=2, amp=.0005, seed=i, pos=(0, -.03 + i * .010, -.024 + i * .011), nr=1, na=20, rot=i * 50)
def full_bacon():
    for i in range(12): slab(.13, .036, .004, ["BaconA", "BaconB", "BaconA"], p=9, amp=.0004, seed=i, pos=(0, -.014 + (i // 4) * .009, -.066 + (i % 4) * .044), wave=lambda x, z, i=i: .004 * math.sin(x * 95 + i), rot=(i * 31 % 7) - 3, nr=8, na=48)
def full_bulgogi(): slab(.144, .194, .02, ["BulgogiA"] * 3, p=9, amp=.004, sig=6, pos=(0, -.025, 0)); shreds(130, .06, ["BulgogiA"], -.008, .018, L=(.03, .055), w=.0065, seed=6, dome=.012, sq=True, rz=.08, n=6)
def fill_hashbrown():
    for i in range(6): slab(.12, .098, .015, ["HashbrownA", "HashbrownB", "HashbrownA"], p=3.2, amp=.001, seed=i, pos=(0, -.034 + i * .007, -.045 + i * .018), nr=1, na=16, rot=(i * 37 % 11) - 5)
def fill_chicken():
    for i, (x, z) in enumerate([(-.012, -.045), (.012, .045), (0, 0)]): slab(.125, .115, .02, ["ChickenA", "ChickenB", "ChickenA"], p=2.6, amp=.0018, seed=i, pos=(x, -.032 + (i == 2) * .018, z), nr=1, na=18, rot=i * 50, wob=.08)
def fill_tomato():
    for i in range(12): slab(.068, .068, .007, ["Tomato"] * 3, p=2, amp=.0002, seed=i, pos=(-.034 + (i % 2) * .068, -.026 + (i // 2) * .005, -.06 + (i // 2) * .024), nr=1, na=14, rot=i * 40)
# ---------- 음료와 출퇴근 ----------
def drinktable(): box((.42, .05, 1.16), (0, 0, 0), "Steel", .012, uv=1.1); box((.4, .86, 1.12), (.01, -.455, 0), "WallNavy", .01)
def cupglass(): lathe([(0, 0), (.027, 0), (.03, .003), (.039, .105), (.041, .107), (.039, .109), (.0365, .105), (.028, .006), (0, .006)], (0, 0, 0), "CupClear", n=16)
def cupfill(): lathe([(0, .006), (.0265, .006), (.034, .092), (0, .092)], (0, 0, 0), "DrinkCoffee", n=14)
def cuplid(): lathe([(.0425, .104), (.0425, .112), (.036, .117), (0, .117)], (0, 0, 0), "PlasticWhite", n=16); tube([(.006, .02, 0), (.012, .16, .004)], .004, "PlasticRed", n=6)
def cupstack():
    for x, z, k in ((0, -.05, 7), (0, .05, 6)):
        lathe([(0, 0), (.029, 0), (.032, .003), (.04, .105), (.0415, .107)], (x, 0, z), "CupClear", n=14)
        for i in range(k): lathe([(.0385, .098 + i * .012), (.0415, .108 + i * .012), (.0405, .11 + i * .012), (.034, .1 + i * .012)], (x, 0, z), "CupClear", n=14)
def can(): lathe([(0, 0), (.024, 0), (.031, .008), (.031, .1), (.0265, .112), (.0265, .115), (.024, .113), (0, .113)], (0, 0, 0), "Can", n=18, uvs=(1, 1))
def cooler():
    box((.34, .30, .02), (0, .15, .14), "PlasticRed", .006); box((.34, .03, .28), (0, .015, 0), "PlasticRed", .006); box((.34, .02, .28), (0, .30, 0), "PlasticRed", .006)
    for s in (-1, 1): box((.02, .3, .28), (s * .165, .15, 0), "PlasticRed", .006)
    box((.3, .006, .25), (0, .155, 0), "Steel", 0); quad(.3, .05, (0, .335, -.12), "LabelDrink", rot=(-12, 0, 0)); box((.31, .06, .01), (0, .335, -.113), "PlasticRed", .003, rot=(-12, 0, 0))
    for y in (.031, .159):
        for i in range(4):
            for z in (-.075, .0): lathe([(0, 0), (.024, 0), (.031, .008), (.031, .1), (.0265, .112), (0, .113)], (-.105 + i * .07, y, z), "Can", n=9, uvs=(1, 1))
def coffeemaker():
    box((.24, .04, .27), (0, .02, 0), "PlasticBlack", .008); box((.24, .3, .12), (0, .17, .075), "PlasticBlack", .012); box((.248, .11, .256), (0, .325, .011), "Steel", .012); box((.12, .006, .12), (0, .042, -.065), "SteelDark", .002)
    cyl(.016, .035, (0, .236, -.065), "SteelDark", bev=.003); quad(.15, .045, (0, .33, -.119), "LabelCoffee"); cyl(.035, .06, (-.05, .38, .02), "Glass", n=14); cyl(.032, .045, (-.05, .381, .02), "WoodDark", n=14); cyl(.011, .012, (.085, .33, -.114), "PlasticRed", rot=(-90, 0, 0), bev=.002)
def dispenser():
    box((.4, .05, .27), (0, .025, 0), "Steel", .008); box((.4, .12, .16), (0, .11, .05), "Steel", .008); box((.36, .006, .1), (0, .052, -.075), "SteelDark", .002)
    for s, m, lab in ((-1, "DrinkOrange", "LabelOrange"), (1, "DrinkGrain", "LabelGrain")):
        x = s * .1; box((.17, .2, .2), (x, .275, .03), "CupClear", .008); box((.155, .15, .185), (x, .255, .03), m, .006); box((.18, .025, .21), (x, .385, .03), "PlasticBlack", .006)
        box((.03, .035, .05), (x, .21, -.05), "PlasticWhite", .005); cyl(.008, .03, (x, .176, -.07), "PlasticWhite", bev=.002, n=10); quad(.13, .05, (x, .28, -.0735), lab)
def timeclock(): box((.24, .34, .09), (0, 0, 0), "PlasticWhite", .014); quad(.2, .2, (0, .045, -.047), "TimeClock"); box((.13, .014, .012), (0, -.09, -.045), "PlasticBlack", .002); box((.1, .13, .003), (.0, -.13, -.054), "PaperPlain", 0)
def timerack():
    box((.2, .34, .03), (0, 0, 0), "SteelDark", .004)
    for i in range(4): box((.16, .055, .02), (0, -.13 + i * .08, -.02), "Steel", .002); box((.13, .06, .004), (0, -.095 + i * .08, -.018), "Paper" if i == 1 else "PaperPlain", 0)
def opensign():
    box((.26, .15, .012), (0, .1, 0), "WoodDark", .004)
    for y in (0, 180): quad(.24, .13, (0, .1, -.0078 if y == 0 else .0078), "SignShut", rot=(0, y, 0))
    box((.2, .02, .07), (0, .01, 0), "WoodDark", .004)
def firebox(): box((.085, .055, .085), (0, .0275, 0), "SteelDark", .008); quad(.07, .02, (0, .0558, .028), "LabelFire", face="top")
def fireknob(): cyl(.026, .018, (0, 0, 0), "PlasticBlack", bev=.004, n=18); box((.009, .012, .046), (0, .022, 0), "PlasticRed", .002)
def mound(name):
    """bake.py가 재 둔 높이로 만든 덩어리 하나. 알갱이는 구워 둔 그림이 보여 준다."""
    def f():
        H = json.load(open(os.path.join(ROOT, "Tools/assets/mounds.json")))[name]; nz, nx = len(H), len(H[0]); vs, uv = [], []
        for j in range(nz):
            for i in range(nx): vs.append(((i / (nx - 1) - .5) * .146, H[j][i], (j / (nz - 1) - .5) * .196)); uv.append((i / (nx - 1), j / (nz - 1)))
        ob = mesh("mound", vs, [(j*nx+i, (j+1)*nx+i, (j+1)*nx+i+1, j*nx+i+1) for j in range(nz - 1) for i in range(nx - 1)], "Fill_" + name, uv); ob.data.update()
        if sum(p.normal.z for p in ob.data.polygons) < 0: ob.data.flip_normals()
    return f
def breadbin():
    box((.21, .016, .36), (0, .008, 0), "Wood", .004, uv=2)
    for s in (-1, 1): box((.012, .06, .36), (s * .1, .04, 0), "Wood", .004, uv=2)
    for i in range(12): slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], amp=.00025, sig=7, seed=1 + i, pos=(((i * 7) % 5 - 2) * .002, .017 + (i % 6) * .0215, -.09 + .175 * (i // 6)), rot=(i * 13 % 9) - 4, nr=1, na=20)
def buttertub():
    lathe([(0, .004), (.052, .004), (.058, .01), (.066, .075), (.07, .078), (.07, .082), (.063, .082), (.06, .06), (0, .06)], (0, 0, 0), "PlasticWhite"); slab(.121, .121, .012, ["Butter"] * 3, p=2, amp=.0022, sig=7, seed=3, pos=(0, .058, 0)); curved_label(.0655, .046, .018, 100, "LabelButter")
def brush():
    tube([(0, 0, -.19), (0, .004, -.12), (0, .004, -.03)], [.011, .009, .01], "Wood", n=14, flat=.6); box((.046, .013, .034), (0, .003, -.014), "Steel", .003); box((.043, .012, .04), (0, .002, .02), "SauceMayo", .005); box((.041, .011, .014), (0, .001, .04), "Butter", .004)
def spatula():
    box((.095, .0022, .1), (0, 0, .03), "Steel", .001, uv=5); tube([(0, .001, -.015), (0, .022, -.07), (0, .04, -.13)], [.007, .005, .006], "Steel", n=10, flat=.5); tube([(0, .038, -.125), (0, .062, -.24)], [.012, .014], "PlasticBlack", n=14, flat=.75)
def eggcrate():
    box((.27, .02, .27), (0, .01, 0), "Cardboard", .006)
    for i in range(5):
        for j in range(5):
            x, z = (i - 2) * .05, (j - 2) * .05; lathe([(.026, .018), (.0245, .034), (.0215, .034), (.02, .02)], (x, 0, z), "Cardboard", n=7)
            if (i, j) not in ((0, 0), (1, 0), (0, 1)): lathe([(.0215 * math.sin(math.pi * k / 5) * (1 + .13 * math.cos(math.pi * k / 5)), .027 - .027 * math.cos(math.pi * k / 5)) for k in range(6)], (x, .02, z), "Egg Shell", n=9)
def bottle(label, sauce):
    def f():
        lathe([(0, 0), (.028, 0), (.032, .004), (.032, .118), (.029, .13), (.02, .138), (.02, .142), (0, .142)], (0, 0, 0), sauce); lathe([(.0225, .136), (.0225, .15), (.02, .153), (.009, .158), (.0035, .192), (.0025, .193), (0, .193)], (0, 0, 0), "PlasticWhite"); curved_label(.0325, .064, .034, 120, label)
    return f
def shaker():
    lathe([(0, 0), (.027, 0), (.03, .004), (.028, .1), (.028, .102)], (0, 0, 0), "Glass"); cyl(.026, .07, (0, .003, 0), "SugarGrain"); lathe([(.03, .1), (.03, .114), (.024, .126), (.01, .131), (0, .132)], (0, 0, 0), "Steel"); curved_label(.0302, .046, .03, 110, "LabelSugar")
    for i in range(7): a = i * 6.28 / 6; q = 0 if i == 6 else .012; cyl(.0018, .002, (q * math.cos(a), .1295 if i < 6 else .1315, q * math.sin(a)), "PlasticBlack", bev=.0002, n=10)
def paperstack():
    r = random.Random(3)
    for i in range(5): quadbox = box((.24, .0036, .24), (r.uniform(-.003, .003), .002 + i * .0036, r.uniform(-.003, .003)), "Paper", bev=0, rot=(0, r.uniform(-2.5, 2.5), 0), uv=3.4)
def glovebox(): box((.23, .085, .125), (0, .0425, 0), "PlasticWhite", .004); quad(.21, .072, (0, .043, -.0632), "LabelGloves"); lathe([(.03, .0), (.024, .002), (0, .002)], (0, .086, 0), "PlasticBlack"); shreds(9, .018, ["Glove"], .088, .012, L=(.03, .05), w=.008, seed=2)
def trash():
    """벽에 매립한 투입구. 앞면이 -z."""
    w, h = .36, .26
    for sx in (-1, 1): box((.03, h, .03), (sx * (w - .03) / 2, 0, -.01), "Steel", .004)
    for sy in (-1, 1): box((w, .03, .03), (0, sy * (h - .03) / 2, -.01), "Steel", .004)
    quad(w - .06, h - .06, (0, 0, .0), "PlasticBlack"); box((w - .07, .1, .008), (0, .045, -.012), "SteelDark", .002, rot=(14, 0, 0)); quad(.2, .05, (0, .046, -.0215), "LabelTrash", rot=(14, 0, 0))
def tablet(): box((.2, .25, .012), (0, .15, 0), "PlasticBlack", .006, rot=(-14, 0, 0)); quad(.184, .232, (0, .15 - .0015, -.0068), "Tablet", rot=(-14, 0, 0)); box((.12, .012, .11), (0, .006, .03), "Steel", .004); box((.03, .12, .012), (0, .07, .035), "Steel", .003, rot=(18, 0, 0))
def tray():
    # 구운 재료를 잠시 두는 스테인리스 트레이
    box((.366, .006, .526), (0, .004, 0), "SteelDark", .002)
    for s in (-1, 1): box((.01, .022, .53), (s * .183, .011, 0), "Steel", .003); box((.37, .022, .01), (0, .011, s * .263), "Steel", .003); 
    box((.006, .012, .52), (0, .009, 0), "Steel", .001); [box((.36, .012, .006), (0, .009, z), "Steel", .001) for z in (-.0875, .0775)]
def printer(): box((.13, .1, .15), (0, .05, 0), "PlasticBlack", .012); box((.09, .004, .03), (0, .1005, -.03), "SteelDark", .001); quad(.076, .09, (0, .142, -.03), "PaperPlain", rot=(12, 0, 0)); box((.02, .006, .008), (.045, .08, -.076), "PlasticYolk", .002)
def shelf(): box((3.44, .035, .36), (0, 0, .03), "Wood", .008, uv=1.); box((3.44, .02, .3), (0, -.026, .03), "SteelDark", .004)
def bag(): box((.17, .22, .1), (0, .11, 0), "Cardboard", .003, taper=.97); quad(.13, .13, (0, .11, -.0508), "Paper"); [tube([(-.035, .215, z), (-.033, .255, z), (0, .268, z), (.033, .255, z), (.035, .215, z)], .0035, "Cardboard") for z in (-.03, .03)]
def cup(): lathe([(0, 0), (.028, 0), (.03, .003), (.04, .105), (.042, .108), (.038, .108), (.029, .01), (0, .01)], (0, 0, 0), "PlasticWhite"); lathe([(.0425, .106), (.043, .114), (.038, .118), (0, .118)], (0, 0, 0), "PlasticRed"); curved_label(.036, .05, .03, 90, "Paper")
def lamp(): cyl(.004, .9, (0, .15, 0), "PlasticBlack", bev=.001, n=10); lathe([(.02, .16), (.03, .15), (.045, .12), (.13, .03), (.135, 0), (.128, 0), (.04, .115), (0, .12)], (0, 0, 0), "PlasticYolk"); ball((0, .035, 0), .038, "Lamp")
def sign(): box((2.2, .5, .07), (0, 0, 0), "WoodDark", .012, uv=.9); quad(2.06, .43, (0, 0, -.037), "Sign")
def menuboard(): box((1.52, .87, .035), (0, 0, 0), "PlasticBlack", .008); quad(1.48, .838, (0, 0, -.0185), "Menu")
def hood():
    vs = [(-.75, 0, -.3), (.75, 0, -.3), (.75, 0, .3), (-.75, 0, .3), (-.4, .35, -.05), (.4, .35, -.05), (.4, .35, .3), (-.4, .35, .3)]
    boxuv(recalc(mesh("hood", vs, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (0, 1, 2, 3)], "Steel", smooth=False))); box((1.52, .05, .62), (0, 0, 0), "Steel", .008); box((.8, .7, .35), (0, .65, .125), "Steel", .01)
def room():
    """실내 매장. z<1은 주방, 그 앞은 손님 홀, 끝은 통유리 출입구다."""
    W, Z = 2.7, 4.9
    box((2 * W + .2, .1, Z + 2.3), (0, -.05, (Z - 2.1) / 2), "Floor", 0, uv=.3); box((2 * W + .2, .1, Z + 2.3), (0, 2.95, (Z - 2.1) / 2), "Ceiling", 0)
    for s in (-1, 1):
        box((.12, 3., 2.96), (s * 1.75, 1.5, -.57), "Tile", 0, uv=.8); box((W - 1.69, 3., .1), (s * (W + 1.69) / 2, 1.5, .96), "Plaster", 0)  # 주방 옆벽과 홀로 꺾이는 벽
        box((.1, 3., Z - .9), (s * (W + .05), 1.5, (Z + .95) / 2), "Plaster", 0); box((.03, 1.0, Z - 1.0), (s * (W - .015), .5, (Z + 1.0) / 2), "Wood", .004, uv=.7); box((.045, .05, Z - 1.0), (s * (W - .02), 1.02, (Z + 1.0) / 2), "WoodDark", .006, uv=.7)
        box((W - 1.694, 1.0, .03), (s * (W + 1.694) / 2, .5, 1.025), "Wood", .004, uv=.7); box((W - 1.694, .05, .045), (s * (W + 1.694) / 2, 1.02, 1.03), "WoodDark", .006, uv=.7)
    box((2 * W, 3, .1), (0, 1.5, -2.05), "Tile", 0, uv=.8)
    # 주문 카운터 앞판
    box((3.42, 1.13, .05), (0, .57, 1.0), "Wood", .006, uv=.7); box((3.42, .1, .06), (0, .05, 1.009), "SteelDark", .004); [box((.02, 1.0, .012), (-1.62 + i * .108, .62, 1.03), "WoodDark", .003, uv=1.) for i in range(31)]
    # 통유리와 출입문. 문은 바깥으로 열려 있다.
    F = "PlasticBlack"; box((2 * W, .42, .12), (0, 2.71, Z), "Plaster", 0); box((2 * W, .07, .1), (0, 2.47, Z), F, .006); X = (-W + .03, -1.42, -.18, .96, 2.06, W - .03)
    for x in X: box((.06, 2.46, .1), (x, 1.23, Z), F, .006)
    for a, b in ((0, 1), (1, 2), (2, 3), (4, 5)): c, w = (X[a] + X[b]) / 2, X[b] - X[a] - .06; box((w, .34, .09), (c, .17, Z), "WoodDark", .006, uv=.7); box((w, .05, .1), (c, .36, Z), F, .004); quad(w, 2.06, (c, 1.41, Z), "Glass")
    for q in (.05, 2.35): box((.05, .09, 1.0), (2.06, q, Z + .55), F, .006)
    for q in (.08, 1.02): box((.05, 2.38, .07), (2.06, 1.2, Z + q), F, .006)
    quad(.9, 2.2, (2.06, 1.2, Z + .55), "Glass", rot=(0, 90, 0)); tube([(2.0, .85, Z + .92), (2.0, 1.45, Z + .92)], [.014, .014], "Steel", n=12)
    box((2 * W + 6, .1, 3.2), (0, -.06, Z + 1.7), "Plaster", 0)
    # 천장 조명
    for x, z in ((-1.3, 2.0), (1.3, 2.0), (-1.3, 3.6), (1.3, 3.6), (0, -.9)): box((.95, .03, .28), (x, 2.893, z), "PlasticWhite", .004); box((.89, .012, .22), (x, 2.876, z), "Panel", .002)
    # 왼쪽 벽 자리: 긴 의자, 탁자, 의자
    box((.46, .06, 2.7), (-W + .27, .45, 3.35), "Bench", .02); box((.42, .42, 2.66), (-W + .25, .21, 3.35), "WoodDark", .006, uv=.7); box((.09, .5, 2.7), (-W + .08, .72, 3.35), "Bench", .03)
    # 오른쪽 벽 포스터, 왼쪽 벽 액자
    for s, z in ((1, 1.75), (1, 2.75), (-1, 2.0), (-1, 3.7)): box((.03, .78, .62), (s * (W - .02), 1.75, z), F, .005); quad(.56, .72, (s * (W - .037), 1.75, z), "PosterA" if z in (1.75, 3.7) else "PosterB", rot=(0, s * 90, 0))
def backroom():  # 뒷벽: 냉장고, 재료 선반, 뒷문 (앞면은 +z)
    box((.82, 1.95, .6), (-1.22, 1.0, .02), "Steel", .012); [box((.395, 1.55, .03), (-1.22 + s * .203, 1.13, .335), "Steel", .006) for s in (-1, 1)]; [tube([(-1.22 + s * .035, .75, .385), (-1.22 + s * .035, 1.45, .385)], [.011, .011], "SteelDark", n=12) for s in (-1, 1)]; box((.78, .2, .02), (-1.22, .16, .33), "SteelDark", .004); box((.16, .05, .01), (-1.22, 1.935, .325), "Tablet", .002)
    for y in (.45, .92, 1.39, 1.86): box((1.14, .028, .36), (-.12, y, -.08), "Wood", .004, uv=1.)
    [box((.03, 1.95, .03), (-.12 + a * .56, .975, -.08 + b * .16), "SteelDark", .003) for a in (-1, 1) for b in (-1, 1)]
    box((.92, 2.12, .05), (1.08, 1.06, -.12), "WoodDark", .008, uv=.9); box((.8, 2.02, .05), (1.08, 1.01, -.09), "Wood", .008, uv=.8); quad(.36, .39, (1.08, 1.5, -.062), "Staff", rot=(0, 180, 0)); lathe([(0, 0), (.025, .0), (.03, .02), (.02, .04), (0, .042)], (.76, 1.0, -.06), "Steel", rot=(90, 0, 0))
def street():
    r = random.Random(8); box((26, .1, 12), (0, -.05, 6), "Floor", 0, uv=.25); x = -11
    while x < 11:
        w, h = r.uniform(2.4, 3.8), r.uniform(5, 9); box((w - .06, h, 3), (x + w / 2, h / 2, 10.5 + r.uniform(-.3, .3)), r.choice(["Brick", "Night", "WallNavy", "Wall"]), .03, uv=.4)
        for i in range(int(w / .8)):
            for j in range(1, int(h / 1.3)): box((.46, .72, .1), (x + .55 + i * .8, j * 1.3 + .7, 8.92), "Window" if r.random() < .55 else "Glass", .01); box((.56, .06, .16), (x + .55 + i * .8, j * 1.3 + .3, 8.88), "PlasticWhite", .01)
        box((w * .8, 1.7, .12), (x + w / 2, .95, 8.9), "Window", .02); box((w * .86, .32, .4), (x + w / 2, 2.0, 8.8), r.choice(["PlasticRed", "PlasticYolk", "PlasticWhite"]), .03); x += w
    for k in (-4.2, 4.2): cyl(.05, 3.6, (k, 0, 6.2), "PlasticBlack"); ball((k, 3.7, 6.2), .17, "Lamp")
def plant():
    lathe([(0, 0), (.04, 0), (.055, .08), (.058, .085), (.05, .085), (.045, .07), (0, .07)], (0, 0, 0), "Terracotta"); r = random.Random(2)
    for i in range(26): a = r.uniform(0, 6.28); l = r.uniform(.05, .1); tube([(0, .07, 0), (math.cos(a) * l * .4, .07 + l * .9, math.sin(a) * l * .4), (math.cos(a) * l, .07 + l * 1.1, math.sin(a) * l)], [.002, .012, .001], "Leaf", n=6, flat=.2)
def napkin(): box((.11, .1, .09), (0, .05, 0), "Steel", .006); box((.085, .085, .02), (0, .055, -.045), "PaperPlain", .003)

GROUPED = set()
M = dict(hashbrown=hashbrown, chicken=chicken, tomato=tomato, fill_hashbrown=fill_hashbrown, fill_chicken=fill_chicken, fill_tomato=fill_tomato, drinktable=drinktable, cupglass=cupglass, cupfill=cupfill, cuplid=cuplid, cupstack=cupstack, can=can, cooler=cooler, coffeemaker=coffeemaker, dispenser=dispenser, timeclock=timeclock, timerack=timerack, opensign=opensign, firebox=firebox, fireknob=fireknob,
    bread=bread, egg=egg, ham=ham, bacon=bacon, bulgogi=bulgogi, cheese=cheese, cabbage=cabbage, pickle=pickle, corn=corn, sauce=sauce, sugar=sugar, sauce_dome=sauce_dome, sugar_dome=sugar_dome, wrapped=wrapped, eggshell=eggshell, melt=melt,
    griddle=griddle, counter=counter, board=board, pan=pan, rail=rail, fill_cabbage=mound("cabbage"), fill_corn=mound("corn"), fill_pickle=mound("pickle"), fill_cheese=fill_cheese, fill_ham=fill_ham, fill_bacon=mound("bacon"), fill_bulgogi=mound("bulgogi"),
    breadbin=breadbin, buttertub=buttertub, brush=brush, spatula=spatula, eggcrate=eggcrate, bottle_sweet=bottle("LabelSweet", "SauceSweet"), bottle_ketchup=bottle("LabelKetchup", "SauceKetchup"), bottle_mayo=bottle("LabelMayo", "SauceMayo"), bottle_spicy=bottle("LabelSpicy", "SauceSpicy"), bottle_french=bottle("LabelFrench", "SauceFrench"), bottle_mustard=bottle("LabelMustard", "SauceMustard"), tray=tray,
    shaker=shaker, paperstack=paperstack, glovebox=glovebox, trash=trash, tablet=tablet, printer=printer, shelf=shelf, bag=bag, cup=cup, lamp=lamp, sign=sign, menuboard=menuboard, hood=hood, room=room, backroom=backroom, street=street, plant=plant, napkin=napkin)

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True); tot = 0
    for n, f in M.items():
        if ONLY and n not in ONLY: continue
        bpy.ops.wm.read_factory_settings(use_empty=True); parts.clear(); f()
        if n in GROUPED:
            by = {}
            for o in parts: by.setdefault(o.name.split(".")[0], []).append(o)
            for k, v in by.items(): join(k, v)
        else: join(n, list(parts))
        tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons)
        tot += tris
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, n + ".fbx"), axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
        print(f"{n}:{tris}", end="  ", flush=True)
    print("\ntotal", tot)
