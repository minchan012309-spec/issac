"""WebXR generic hand(MIT)로 장갑 낀 1인칭 손을 만든다. 사용: python hands.py <루트>"""
import math, sys
ROOT = sys.argv[1]; sys.argv = ["models.py", ROOT]; G = {"__name__": "m"}; exec(open(ROOT + "/Tools/Blender/models.py").read(), G)
import bpy, numpy as np
from mathutils import Matrix, Vector
FINGERS = ["index-finger", "middle-finger", "ring-finger", "pinky-finger"]; PH = ["phalanx-proximal", "phalanx-intermediate", "phalanx-distal"]
POSE = {"open": ((7, 14, 9), (9, 16, 10), (12, 18, 12), (15, 20, 13)), "grip": ((34, 48, 26), (40, 52, 30), (45, 54, 32), (48, 56, 34))}; THUMB = {"open": (0, 4, 10), "grip": (22, 14, 22)}
def load():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=ROOT + "/Tools/assets/hand_right.glb"); bpy.context.view_layer.update()
    o = next(x for x in bpy.data.objects if x.type == "MESH" and x.vertex_groups); a = next(x for x in bpy.data.objects if x.type == "ARMATURE")
    J = {b.name: np.array(a.matrix_world @ b.head_local) for b in a.data.bones}; X = np.array([o.matrix_world @ v.co for v in o.data.vertices]); names = {g.index: g.name for g in o.vertex_groups}
    W = [[(names[g.group], g.weight) for g in v.groups if g.weight > 0] for v in o.data.vertices]; F = [tuple(p.vertices) for p in o.data.polygons]; uv = [tuple(o.data.uv_layers[0].data[l].uv) for l in range(len(o.data.loops))]
    f = J["middle-finger-phalanx-proximal"] - J["wrist"]; f /= np.linalg.norm(f); t = J["index-finger-phalanx-proximal"] - J["pinky-finger-phalanx-proximal"]; t -= f * (t @ f); t /= np.linalg.norm(t); u = np.cross(f, t)
    R = np.array([[1, 0, 0], [0, -1, 0], [0, 0, 1.]]).T @ np.array([t, f, u]); org = J["wrist"]; go = lambda p: (np.asarray(p) - org) @ R.T + np.array([0, .07, 0]); return go(X), {k: go(v) for k, v in J.items()}, W, F, uv
def rot(p, axis, deg): return Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, Vector(axis)) @ Matrix.Translation(-Vector(p))
def build(pose):
    X, J, W, F, uv = load(); M = {}
    for f, bend in zip(FINGERS, POSE[pose]):
        cur = Matrix()
        for p, b in zip(PH, bend): n = f"{f}-{p}"; cur = cur @ rot(Vector(J[n]), (1, 0, 0), b); M[n] = cur
        M[f + "-tip"] = cur
    a = np.cross(J["thumb-tip"] - J["thumb-phalanx-proximal"], (0, 0, 1)); a = -a / np.linalg.norm(a); cur = Matrix(); th = THUMB[pose]
    cur = rot(Vector(J["thumb-metacarpal"]), (0, -1, 0), -th[0]); M["thumb-metacarpal"] = cur
    for n, b in (("thumb-phalanx-proximal", th[1]), ("thumb-phalanx-distal", th[2])): cur = cur @ rot(Vector(J[n]), a, b); M[n] = cur
    M["thumb-tip"] = cur; Y = []
    for x, w in zip(X, W):
        v = Vector(x); s = sum(k for _, k in w) or 1; q = Vector()
        for n, k in w: q += (M.get(n, Matrix()) @ v) * (k / s)
        Y.append(q if w else v)
    bpy.ops.wm.read_factory_settings(use_empty=True); G["parts"].clear(); un = lambda b: (-b[0], b[2], -b[1])  # Blender → Unity
    ob = G["mesh"]("hand", [un(y) for y in Y], F, "Glove"); [setattr(ob.data.uv_layers[0].data[i], "uv", c) for i, c in enumerate(uv)]
    wr = [y for y in Y if y.y > .068]; c = sum(wr, Vector()) / len(wr); cx, cy = -c.x, c.z; hx = max(abs(-y.x - cx) for y in wr); hy = max(abs(y.z - cy) for y in wr); print("wrist", round(cx, 3), round(cy, 3), round(hx, 3), round(hy, 3), "z", min(-y.y for y in Y))
    def sleeve(rows, mat, n=18):
        vs, u_, fs = [], [], []
        for i, (z, a_, b_, dx, dy) in enumerate(rows):
            for j in range(n + 1): t = 2 * math.pi * j / n; vs.append((cx + dx + math.cos(t) * a_, cy + dy + math.sin(t) * b_, z)); u_.append((j / n * 2, z * 8))
        for i in range(len(rows) - 1):
            for j in range(n): k = i * (n + 1) + j; fs.append((k, k + 1, k + n + 2, k + n + 1))
        G["recalc"](G["mesh"]("arm", vs, fs, mat, u_))
    z0 = min(-y.y for y in Y)
    sleeve([(z0 + .012, hx * .97, hy * .97, 0, 0), (z0 - .012, hx * 1.0, hy * 1.02, 0, 0), (z0 - .035, hx * 1.05, hy * 1.08, 0, -.001), (z0 - .05, hx * 1.1, hy * 1.13, 0, -.001), (z0 - .053, hx * 1.14, hy * 1.17, 0, -.001), (z0 - .056, hx * 1.08, hy * 1.1, 0, -.001)], "Glove")
    sleeve([(z0 - .045, hx * 1.0, hy * 1.0, 0, -.001), (z0 - .1, hx * 1.12, hy * 1.2, 0, -.003), (z0 - .17, hx * 1.32, hy * 1.5, 0, -.006), (z0 - .24, hx * 1.42, hy * 1.7, 0, -.01), (z0 - .3, hx * 1.4, hy * 1.75, 0, -.014)], "Skin")
    sleeve([(z0 - .235, hx * 1.62, hy * 1.95, 0, -.01), (z0 - .23, hx * 1.7, hy * 2.05, 0, -.01), (z0 - .245, hx * 1.74, hy * 2.1, 0, -.01), (z0 - .34, hx * 1.85, hy * 2.3, .002, -.018), (z0 - .5, hx * 2.0, hy * 2.6, .004, -.03)], "Sleeve")
    o = G["join"]("hand_" + pose, list(G["parts"])); print("OK", pose, sum(len(p.vertices) - 2 for p in o.data.polygons))
    bpy.ops.export_scene.fbx(filepath=G["OUT"] + f"/hand_{pose}.fbx", axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
for p in ("open", "grip"): build(p)
