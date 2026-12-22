"""모든 3D 모델을 만들어 FBX로 내보낸다. 사용: python models.py <루트> [이름 ...]
좌표는 전부 Unity 기준(x 오른쪽, y 위, z 앞)으로 쓰고 V()에서 Blender 좌표로 바꾼다."""
import json, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector
from skimage.measure import marching_cubes
from scipy.ndimage import gaussian_filter

ROOT = sys.argv[1]; ONLY = set(sys.argv[2:])
OUT = os.path.join(ROOT, "Assets/Noreut/Resources/Models")
parts = []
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
def lathe(prof, pos, mat, n=48, name="lathe", rot=(0, 0, 0), uvs=(4, 1), sharp=40):
    vs, uv, fs = [], [], []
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
    n = 16; vs, uv, fs = [], [], []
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
def slab(w, d, h, mats, p=5, amp=.0008, sig=5, seed=1, droop=0., wave=None, pos=(0, 0, 0), nr=18, na=72, wob=0., name="slab", rot=0):
    """윗면/아랫면/옆면 재질이 따로인 얇은 음식 판."""
    f = field(seed, sig); g = field(seed + 9, 3); vs, uv, fs, fm = [], [], [], []; rows = []
    rad = min(h * .5, .009)
    prof = [("t", i / nr) for i in range(nr + 1)] + [("s", k / 6) for k in range(1, 6)] + [("b", 1 - i / 6) for i in range(7)]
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
        for j in range(na): k = (j + 1) % na; fs.append((i*na+j, i*na+k, (i+1)*na+k, (i+1)*na+j)); fm.append(0 if i < nr else 1 if i >= nr + 5 else 2)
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
def sdf(prims, lo, hi, res, k, mat, name, cut=None, smooth=1.):
    ax = [np.arange(lo[i], hi[i] + res, res) for i in range(3)]; X, Y, Z = np.meshgrid(*ax, indexing="ij"); d = np.full(X.shape, 9.)
    for pr in prims:
        if pr[0] == "c":  # 양 끝 반지름이 다른 캡슐
            _, a, b, r1, r2 = pr; a, b = np.array(a, float), np.array(b, float); ab = b - a
            t = np.clip(((X-a[0])*ab[0] + (Y-a[1])*ab[1] + (Z-a[2])*ab[2]) / (ab @ ab + 1e-12), 0, 1)
            e = np.sqrt((X-a[0]-t*ab[0])**2 + (Y-a[1]-t*ab[1])**2 + (Z-a[2]-t*ab[2])**2) - (r1 + (r2-r1)*t)
        else:
            _, c, r = pr; q = np.sqrt(((X-c[0])/r[0])**2 + ((Y-c[1])/r[1])**2 + ((Z-c[2])/r[2])**2); e = (q - 1) * min(r)
        h = np.clip(.5 + .5 * (d - e) / k, 0, 1); d = d * (1 - h) + e * h - k * h * (1 - h)
    if cut is not None: d = np.maximum(d, cut(X, Y, Z))
    d = gaussian_filter(d, smooth); vs, fs, _, _ = marching_cubes(d, 0); vs = vs * res + np.array(lo)
    ob = recalc(mesh(name, vs.tolist(), [tuple(int(i) for i in f) for f in fs], mat))
    if len(fs) > 9000:  # 밀도만 줄이고 실루엣은 유지
        m = ob.modifiers.new("d", "DECIMATE"); m.ratio = 9000 / len(fs); bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="d")
        ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    return boxuv(ob, 4)
def ball(c, r, mat, name="ball", n=24):
    r = (r,) * 3 if not isinstance(r, tuple) else r
    ob = lathe([(math.sin(math.pi * i / 14), -math.cos(math.pi * i / 14)) for i in range(15)], (0, 0, 0), mat, n=n, name=name, sharp=180)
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
def bacon():
    for i in range(3): slab(.15, .04, .004, ["BaconA", "BaconB", "BaconA"], p=9, amp=.0004, sig=8, seed=6 + i, wave=lambda x, z, i=i: .0045 * math.sin(x * 95 + i * 2) + .0045, pos=(0, 0, (i - 1) * .043), wob=.05, rot=i - 1)
def bulgogi():
    slab(.13, .13, .009, ["BulgogiA", "BulgogiB", "BulgogiA"], p=3, amp=.0012, sig=4, seed=9, wob=.12)
    shreds(46, .054, ["BulgogiA"], .008, .008, L=(.03, .055), w=.0062, seed=3, flat=.4, n=6)
def cheese(): slab(.142, .142, .0035, ["Cheese"] * 3, p=16, amp=.0001, droop=.012, nr=20, pos=(0, .002, 0), rot=9)
def cabbage(): shreds(130, .058, ["Cabbage"], .002, .012, seed=1)
def pickle():
    for i, (x, z) in enumerate([(-.034, -.03), (.034, -.033), (0, .035), (-.045, .03), (.046, .026)]): slab(.05, .05, .004, ["Pickle"] * 3, p=2, amp=.0002, sig=9, seed=i, pos=(x, .001 + .003 * (i % 2), z), nr=6, na=40, rot=i * 40)
def corn():
    r = random.Random(4)
    for i in range(130):
        a, q = r.uniform(0, 6.28), math.sqrt(r.random()) * .058; ball((q * math.cos(a), .005 + r.random() * .008, q * math.sin(a)), (.0052, .0042, .0044), "PlasticYolk" if i % 7 else "SauceMayo", n=9)
def sauce():
    pts = [];
    for i in range(121):
        t = i / 120; pts.append((.054 * math.sin(t * 2 * math.pi * 4.5) * (1 - .15 * abs(t * 2 - 1)), .0032 + .0008 * math.sin(i * 1.7), -.054 + .108 * t))
    tube(pts, [.0042 + .0011 * math.sin(i * .9) for i in range(121)], "SauceSweet", n=10, flat=.75)
def sugar():
    r = random.Random(2)
    for i in range(260): a, q = r.uniform(0, 6.28), math.sqrt(r.random()) * .058; s = r.uniform(.0009, .0018); box((s, s, s), (q * math.cos(a), .001, q * math.sin(a)), "SugarGrain", bev=0, rot=(r.random() * 90, r.random() * 90, 0))
def wrapped():
    slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], amp=.00025, sig=7, pos=(0, .006, .018)); slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], amp=.00025, sig=7, pos=(0, .045, .018)); slab(.146, .146, .02, ["EggA"] * 3, p=4, amp=.0012, seed=4, wob=.06, pos=(0, .026, .017))
    slab(.166, .158, .074, ["Paper"] * 3, p=9, amp=.0016, sig=5, seed=12, pos=(0, -.001, -.022), nr=22, na=96)
    for s in (-1, 1): box((.05, .0016, .1), (s * .055, .0755, -.035), "Paper", bev=.0006, rot=(0, s * 22, 0), uv=5)
    cyl(.02, .0018, (0, .0765, -.045), "PlasticRed", bev=.0006)
def eggshell(): lathe([(.0215 * math.sin(math.pi * i / 16) * (1 + .13 * math.cos(math.pi * i / 16)), .027 - .027 * math.cos(math.pi * i / 16)) for i in range(17)], (0, 0, 0), "Egg Shell", n=24)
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
def rail(): box((1.26, .13, .26), (0, -.07, 0), "Steel", .01, uv=1.3); box((1.2, .004, .22), (0, -.0035, 0), "SteelDark", .001)
def fill_cabbage(): slab(.144, .194, .02, ["Cabbage"] * 3, p=9, amp=.003, sig=6, pos=(0, -.025, 0)); shreds(210, .064, ["Cabbage"], -.008, .02, seed=2, dome=.016, sq=True, rz=.085)
def fill_corn():
    slab(.144, .194, .02, ["Corn"] * 3, p=9, amp=.0025, pos=(0, -.024, 0)); r = random.Random(1)
    for i in range(300): x, z = r.uniform(-.066, .066), r.uniform(-.09, .09); ball((x, -.002 + r.random() * .008 + .01 * math.cos(x * 20) * math.cos(z * 14), z), (.0058, .0046, .005), "PlasticYolk" if i % 7 else "SauceMayo", n=8)
def fill_pickle():
    r = random.Random(5)
    for i in range(46): slab(.05, .05, .0045, ["Pickle"] * 3, p=2, amp=.0002, seed=i, pos=(r.uniform(-.047, .047), -.03 + i * .0007, r.uniform(-.07, .07)), nr=4, na=28, rot=r.uniform(0, 360), wave=lambda x, z, k=r.uniform(-.35, .35): x * k)
def fill_cheese():
    for i in range(9): slab(.128, .128, .0036, ["Cheese"] * 3, p=16, amp=.0001, pos=(0, -.024 + i * .0045, -.012 + i * .003), nr=6, na=60, rot=(i * 37 % 9) - 4)
def fill_ham():
    for i in range(9): slab(.128, .128, .005, ["HamA", "HamB", "HamRim"], p=2, amp=.0005, seed=i, pos=(0, -.03 + i * .0056, -.028 + i * .007), nr=8, na=48, rot=i * 50)
def fill_bacon():
    for i in range(12): slab(.13, .036, .004, ["BaconA", "BaconB", "BaconA"], p=9, amp=.0004, seed=i, pos=(0, -.014 + (i // 4) * .009, -.066 + (i % 4) * .044), wave=lambda x, z, i=i: .004 * math.sin(x * 95 + i), rot=(i * 31 % 7) - 3, nr=8, na=48)
def fill_bulgogi(): slab(.144, .194, .02, ["BulgogiA"] * 3, p=9, amp=.004, sig=6, pos=(0, -.025, 0)); shreds(130, .06, ["BulgogiA"], -.008, .018, L=(.03, .055), w=.0065, seed=6, dome=.012, sq=True, rz=.08, n=6)
def breadbin():
    box((.21, .016, .36), (0, .008, 0), "Wood", .004, uv=2)
    for s in (-1, 1): box((.012, .06, .36), (s * .1, .04, 0), "Wood", .004, uv=2)
    for i in range(12): slab(.15, .15, .021, ["BreadA", "BreadB", "Crust"], amp=.00025, sig=7, seed=1 + i, pos=(((i * 7) % 5 - 2) * .002, .017 + (i % 6) * .0215, -.09 + .175 * (i // 6)), rot=(i * 13 % 9) - 4, nr=10, na=56)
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
            x, z = (i - 2) * .05, (j - 2) * .05; lathe([(.026, .018), (.0245, .034), (.0215, .034), (.02, .02)], (x, 0, z), "Cardboard", n=16)
            if (i, j) not in ((0, 0), (1, 0), (0, 1)): lathe([(.0215 * math.sin(math.pi * k / 12) * (1 + .13 * math.cos(math.pi * k / 12)), .027 - .027 * math.cos(math.pi * k / 12)) for k in range(13)], (x, .02, z), "Egg Shell", n=20)
def bottle(label, sauce):
    def f():
        lathe([(0, 0), (.028, 0), (.032, .004), (.032, .118), (.029, .13), (.02, .138), (.02, .142), (0, .142)], (0, 0, 0), sauce); lathe([(.0225, .136), (.0225, .15), (.02, .153), (.009, .158), (.0035, .192), (.0025, .193), (0, .193)], (0, 0, 0), "PlasticWhite"); curved_label(.0325, .064, .034, 120, label)
    return f
def shaker():
    lathe([(0, 0), (.027, 0), (.03, .004), (.028, .1), (.028, .102)], (0, 0, 0), "Glass"); cyl(.026, .07, (0, .003, 0), "SugarGrain"); lathe([(.03, .1), (.03, .114), (.024, .126), (.01, .131), (0, .132)], (0, 0, 0), "Steel"); curved_label(.0302, .046, .03, 110, "LabelSugar")
    for i in range(7): a = i * 6.28 / 6; q = 0 if i == 6 else .012; cyl(.0018, .002, (q * math.cos(a), .1295 if i < 6 else .1315, q * math.sin(a)), "PlasticBlack", bev=.0002, n=10)
def paperstack():
    r = random.Random(3)
    for i in range(12): quadbox = box((.24, .0014, .24), (r.uniform(-.003, .003), .001 + i * .0015, r.uniform(-.003, .003)), "Paper", bev=.0003, seg=1, rot=(0, r.uniform(-2.5, 2.5), 0), uv=3.4)
def glovebox(): box((.23, .085, .125), (0, .0425, 0), "PlasticWhite", .004); quad(.21, .072, (0, .043, -.0632), "LabelGloves"); quad(.2, .1, (0, .0856, 0), "LabelGloves", "up"); lathe([(.03, .0), (.024, .002), (0, .002)], (0, .086, 0), "PlasticBlack"); shreds(9, .018, ["Glove"], .088, .012, L=(.03, .05), w=.008, seed=2)
def trash(): lathe([(0, 0), (.1, 0), (.105, .01), (.125, .32), (.13, .325), (.13, .335), (.12, .335), (.1, .03), (0, .03)], (0, 0, 0), "PlasticBlack"); lathe([(.126, .3), (.134, .335), (.128, .345), (.118, .33)], (0, 0, 0), "PlasticYolk")
def tablet(): box((.2, .25, .012), (0, .15, 0), "PlasticBlack", .006, rot=(-14, 0, 0)); quad(.184, .232, (0, .15 - .0015, -.0068), "Tablet", rot=(-14, 0, 0)); box((.12, .012, .11), (0, .006, .03), "Steel", .004); box((.03, .12, .012), (0, .07, .035), "Steel", .003, rot=(18, 0, 0))
def printer(): box((.13, .1, .15), (0, .05, 0), "PlasticBlack", .012); box((.09, .004, .03), (0, .1005, -.03), "SteelDark", .001); quad(.076, .09, (0, .142, -.03), "PaperPlain", rot=(12, 0, 0)); box((.02, .006, .008), (.045, .08, -.076), "PlasticYolk", .002)
def shelf(): box((2.3, .035, .3), (0, 0, 0), "Wood", .008, uv=1.); [box((.035, .2, .22), (x, -.115, 0), "Steel", .004) for x in (-1.05, 1.05)]
def bag(): box((.17, .22, .1), (0, .11, 0), "Cardboard", .003, taper=.97); quad(.13, .13, (0, .11, -.0508), "Paper"); [tube([(-.035, .215, z), (-.033, .255, z), (0, .268, z), (.033, .255, z), (.035, .215, z)], .0035, "Cardboard") for z in (-.03, .03)]
def cup(): lathe([(0, 0), (.028, 0), (.03, .003), (.04, .105), (.042, .108), (.038, .108), (.029, .01), (0, .01)], (0, 0, 0), "PlasticWhite"); lathe([(.0425, .106), (.043, .114), (.038, .118), (0, .118)], (0, 0, 0), "PlasticRed"); curved_label(.036, .05, .03, 90, "Paper")
def lamp(): cyl(.004, .9, (0, .15, 0), "PlasticBlack", bev=.001, n=10); lathe([(.02, .16), (.03, .15), (.045, .12), (.13, .03), (.135, 0), (.128, 0), (.04, .115), (0, .12)], (0, 0, 0), "PlasticYolk"); ball((0, .035, 0), .038, "Lamp")
def sign(): box((2.2, .5, .07), (0, 0, 0), "WoodDark", .012, uv=.9); quad(2.06, .43, (0, 0, -.037), "Sign")
def menuboard(): box((.86, .86, .04), (0, 0, 0), "Wood", .01, uv=1.4); quad(.79, .79, (0, 0, -.0215), "Menu")
def hood():
    vs = [(-.75, 0, -.3), (.75, 0, -.3), (.75, 0, .3), (-.75, 0, .3), (-.4, .35, -.05), (.4, .35, -.05), (.4, .35, .3), (-.4, .35, .3)]
    boxuv(recalc(mesh("hood", vs, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (0, 1, 2, 3)], "Steel", smooth=False))); box((1.52, .05, .62), (0, 0, 0), "Steel", .008); box((.8, .7, .35), (0, .65, .125), "Steel", .01)
def room():
    for s in (-1, 1): box((.12, 3., 4.2), (s * 1.75, 1.5, .0), "Tile", 0, uv=.8); box((.3, 3., .14), (s * 1.62, 1.5, 1.02), "Brick", .01, uv=.75)
    box((3.6, .5, .14), (0, 2.65, 1.02), "Brick", .01, uv=.75); box((3.7, .1, 4.2), (0, -.05, 0), "Floor", 0, uv=.3); box((3.7, .1, 3.2), (0, 2.95, -.55), "Wall", 0); box((3.6, 3, .1), (0, 1.5, -2.05), "Tile", 0, uv=.8)
    for i in range(14):  # 차양
        vs = []; x = -1.82 + i * .26
        for t in range(9): a = t / 8; vs += [(x, 2.5 - .32 * a * a, 1.1 + .62 * a), (x + .26, 2.5 - .32 * a * a, 1.1 + .62 * a)]
        fs = [(2*t, 2*t+1, 2*t+3, 2*t+2) for t in range(8)] + [(2*t+2, 2*t+3, 2*t+1, 2*t) for t in range(0)]; o = mesh("awning", vs, fs, "PlasticYolk" if i % 2 else "PlasticWhite"); b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.solidify(b, geom=b.faces[:], thickness=.012); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(o.data); b.free()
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

# ================= 손·손님 =================
def hand(pose):
    def f():
        P = [("c", (-.006, -.01, -.42), (0, 0, -.1), .046, .031), ("c", (0, 0, -.1), (0, 0, -.05), .031, .029)]
        tips = [(-.034, .078, .0085), (-.012, .092, .009), (.011, .086, .0088), (.031, .068, .0076)]
        for x, L, r in tips:
            P.append(("c", (x * .55, 0, -.055), (x, .002, .025), .016, .0125)); a = (x, .002, .025); L -= .0
            bend = {"open": (6, 12, 10), "grip": (42, 78, 52)}[pose]; ang = 0
            for q, (sg, b) in enumerate(zip((.44, .32, .24), bend)):
                ang += math.radians(b); e = (a[0] + x * .06 * (pose == "open"), a[1] - math.sin(ang) * L * sg, a[2] + math.cos(ang) * L * sg); P.append(("c", a, e, r * (1.12 - .1 * q), r * (1.02 - .1 * q))); a = e
        t = [(-.02, -.006, -.06), (-.046, -.012, -.022), (-.058, -.018, .012), (-.055, -.022, .038)] if pose == "open" else [(-.02, -.008, -.06), (-.04, -.024, -.022), (-.034, -.04, .01), (-.016, -.047, .03)]
        for i in range(3): P.append(("c", t[i], t[i+1], (.0165, .0125, .0105)[i], (.013, .011, .009)[i]))
        g = sdf(P, (-.1, -.12, -.24), (.09, .06, .14), .0021, .006, "Glove", "Glove", smooth=.8)
        lathe([(.036, -.235), (.0385, -.232), (.0385, -.224), (.035, -.22)], (-.003, -.005, 0), "Glove", rot=(0, 0, 0)) if 0 else None
        sdf([("c", (-.012, -.022, -.62), (-.003, -.005, -.225), .062, .046)], (-.1, -.12, -.68), (.09, .08, -.16), .005, .01, "Sleeve", "Sleeve", cut=lambda X, Y, Z: Z + .19 + .003 * np.sin(np.arctan2(Y, X) * 7))
    return f
def customer():
    """child 이름으로 머리 모양·표정을 켜고 끈다. 원점은 발, 얼굴은 -z."""
    P = [("c", (0, .82, 0), (0, 1.16, 0), .185, .15), ("c", (-.13, 1.2, 0), (.13, 1.2, 0), .075, .075)]
    for s in (-1, 1): P += [("c", (s * .18, 1.19, 0), (s * .25, .95, -.02), .066, .056), ("c", (s * .25, .95, -.02), (s * .19, .82, -.17), .055, .045)]
    sdf(P, (-.4, .55, -.32), (.4, 1.4, .28), .011, .04, "Coat", "Coat")
    for s in (-1, 1): ball((s * .185, .815, -.2), (.04, .038, .045), "Skin", "Skin"); cyl(.075, .75, (s * .085, 0, 0), "Pants", bev=.02, name="Pants"); ball((s * .085, .04, -.04), (.075, .05, .12), "PlasticBlack", "Shoes")
    tube([(.125 * math.sin(a), 1.285 + .012 * math.sin(a * 3), .115 * math.cos(a)) for a in np.linspace(0, 6.283, 40)], .043, "Shirt", n=14, name="Scarf", closed_caps=False); box((.075, .2, .035), (.07, 1.17, -.165), "Shirt", .015, name="Scarf", rot=(6, 0, 6))
    for y in (.92, 1.02, 1.1): ball((0, y, -.178 + (y - .92) * .12), (.014, .014, .007), "PlasticWhite", "Button", n=12)
    H = 1.475
    sdf([("e", (0, H, 0), (.158, .168, .152)), ("e", (0, H - .06, -.02), (.135, .105, .13)), ("e", (0, H - .018, -.152), (.018, .015, .02)), ("e", (-.155, H - .02, .005), (.022, .035, .022)), ("e", (.155, H - .02, .005), (.022, .035, .022)), ("c", (0, 1.25, 0), (0, 1.35, 0), .055, .06)], (-.21, 1.2, -.21), (.21, 1.68, .2), .0055, .022, "Skin", "Skin")
    for s in (-1, 1):
        ball((s * .057, H + .004, -.1445), (.0175, .024, .0095), "Eye", "Eye"); ball((s * .057 - .006, H + .013, -.1535), (.0055, .0065, .003), "EyeShine", "Eye", n=12); ball((s * .092, H - .044, -.123), (.022, .013, .008), "Cheek", "Cheek")
        for nm, a, b in (("BrowCalm", .052, .052), ("BrowAngry", .036, .062)): tube([(s * .035, H + a, -.149), (s * .058, H + (a + b) / 2 + .004, -.146), (s * .08, H + b, -.137)], [.0035, .0048, .0028], "Hair", name=nm)
    c = lambda pts, nm: tube(pts, .0038, "Mouth", name=nm)
    c([(x, H - .068 + 16 * x * x, -.1505 + x * x * 5) for x in np.linspace(-.028, .028, 11)], "MouthSmile"); c([(x, H - .062, -.151 + x * x * 5) for x in np.linspace(-.018, .018, 7)], "MouthFlat"); c([(x, H - .054 - 18 * x * x, -.151 + x * x * 5) for x in np.linspace(-.025, .025, 11)], "MouthAngry")
    face = lambda X, Y, Z, h=.045, w=.115: -np.maximum(np.maximum(np.abs(X) - w - np.maximum(0, H - Y) * .15, Z + .055), Y - (H + h + .02 * np.sin(X * 45)))
    lo, hi = (-.26, 1.1, -.24), (.26, 1.82, .27); cap = ("e", (0, H + .02, .012), (.182, .186, .176))
    sdf([cap], lo, hi, .0065, .02, "Hair", "Hair0", cut=lambda X, Y, Z: np.maximum(face(X, Y, Z), (H - .07) - Y))
    sdf([cap, ("c", (-.13, H, .04), (-.15, H - .2, .03), .07, .05), ("c", (.13, H, .04), (.15, H - .2, .03), .07, .05), ("c", (0, H, .09), (0, H - .2, .09), .12, .1)], lo, hi, .0065, .03, "Hair", "Hair1", cut=lambda X, Y, Z: face(X, Y, Z, .03, .12))
    sdf([cap, ("e", (0, H + .235, .05), (.075, .07, .075))], lo, hi, .0065, .015, "Hair", "Hair2", cut=lambda X, Y, Z: np.maximum(face(X, Y, Z, .07), (H - .06) - Y))
    r = random.Random(6); sdf([cap] + [("e", (.16 * math.sin(a) * math.cos(b), H + .05 + .15 * math.sin(b), .02 + .15 * math.cos(a) * math.cos(b)), (.058,) * 3) for a, b in [(r.uniform(0, 6.28), r.uniform(-.4, 1.5)) for _ in range(46)]], lo, hi, .0065, .012, "Hair", "Hair3", cut=lambda X, Y, Z: np.maximum(face(X, Y, Z, .05), (H - .09) - Y))
    sdf([("e", (0, H + .035, .01), (.19, .185, .185))], lo, hi, .0065, .02, "PlasticRed", "Beanie", cut=lambda X, Y, Z: (H + .062) - Y); tube([(.186 * math.sin(a), H + .066, .01 + .182 * math.cos(a)) for a in np.linspace(0, 6.283, 48)], .021, "PlasticRed", n=12, name="Beanie", closed_caps=False); ball((0, H + .235, .01), .042, "PlasticWhite", "Beanie")
    for s in (-1, 1): tube([(s * .057 + .034 * math.cos(a), H + .003 + .032 * math.sin(a), -.163) for a in np.linspace(0, 6.283, 28)], .0032, "PlasticBlack", name="Glasses", closed_caps=False); tube([(s * .09, H + .006, -.162), (s * .15, H + .01, -.09), (s * .16, H + .01, .0)], .0028, "PlasticBlack", name="Glasses")
    tube([(-.023, H + .006, -.164), (0, H + .01, -.167), (.023, H + .006, -.164)], .0028, "PlasticBlack", name="Glasses")

GROUPED = {"customer"}
M = dict(bread=bread, egg=egg, ham=ham, bacon=bacon, bulgogi=bulgogi, cheese=cheese, cabbage=cabbage, pickle=pickle, corn=corn, sauce=sauce, sugar=sugar, wrapped=wrapped, eggshell=eggshell, melt=melt,
    griddle=griddle, counter=counter, board=board, pan=pan, rail=rail, fill_cabbage=fill_cabbage, fill_corn=fill_corn, fill_pickle=fill_pickle, fill_cheese=fill_cheese, fill_ham=fill_ham, fill_bacon=fill_bacon, fill_bulgogi=fill_bulgogi,
    breadbin=breadbin, buttertub=buttertub, brush=brush, spatula=spatula, eggcrate=eggcrate, bottle_sweet=bottle("LabelSweet", "SauceSweet"), bottle_ketchup=bottle("LabelKetchup", "SauceKetchup"), bottle_mayo=bottle("LabelMayo", "SauceMayo"), bottle_spicy=bottle("LabelSpicy", "SauceSpicy"),
    shaker=shaker, paperstack=paperstack, glovebox=glovebox, trash=trash, tablet=tablet, printer=printer, shelf=shelf, bag=bag, cup=cup, lamp=lamp, sign=sign, menuboard=menuboard, hood=hood, room=room, street=street, plant=plant, napkin=napkin, hand_open=hand("open"), hand_grip=hand("grip"), customer=customer)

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
        tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons); tot += tris
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, n + ".fbx"), axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
        print(f"{n}:{tris}", end="  ", flush=True)
    print("\ntotal", tot)
