"""Microsoft Rocketbox(MIT) 캐릭터에 동작을 입혀 게임용 FBX와 텍스처로 변환.
사용: python people.py <프로젝트 루트> <rocketbox 저장소> [캐릭터 ...]"""
import glob, math, os, sys
import bpy
import numpy as np
from PIL import Image
ROOT, RB = sys.argv[1:3]
RES = os.path.join(ROOT, "Assets/Noreut/Resources")
PEOPLE = {"Female_Adult_02": "f02", "Female_Adult_05": "f05", "Female_Adult_07": "f07", "Female_Adult_09": "f09", "Female_Adult_14": "f14", "Male_Adult_02": "m02", "Male_Adult_05": "m05", "Male_Adult_07": "m07", "Male_Adult_10": "m10"}
A = RB + "/Assets/Animations/all_animations_max_motextr_"
CLIPS = {"idle": ("static/{}_idle_neutral_01", 240), "angry": ("static/{}_idle_angry_01", 210), "cheer": ("static/{}_cheer_01", 90), "walk": ("xy/{}_walk_neutral_01", 60)}

def load(p):
    old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=p); return [o for o in bpy.data.objects if o not in old]
def textures(src, pid):
    for f in glob.glob(src + "/Textures/*.tga"):
        b = os.path.basename(f)[:-4].split("_", 1)[1]
        part, kind = b.split("_", 1)
        if kind not in ("color", "normal"): continue
        im = Image.open(f); size = (1024, 1024) if part != "opacity" else (512, 512); im = im.resize(size, Image.LANCZOS); n = f"{RES}/Textures/p_{pid}_{part}" + ("_n" if kind == "normal" else "")
        if part == "opacity": im.convert("RGBA").save(n + ".png", optimize=True)
        else: im.convert("RGB").save(n + ".jpg", quality=90)

def convert(name, pid):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.fps = 30
    src = f"{RB}/Assets/Avatars/Adults/{name}"; textures(src, pid)
    new = load(f"{src}/Export/{name}.fbx"); arm = next(o for o in new if o.type == "ARMATURE"); me = [o for o in new if o.type == "MESH"]
    for o in new:
        if o.type == "EMPTY": bpy.data.objects.remove(o)
    arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for b in arm.pose.bones: b.matrix_basis.identity()
    arm.rotation_euler.z += math.pi  # 얼굴이 가게 쪽(+Y)을 보게
    bpy.context.view_layer.update(); bpy.ops.object.select_all(action="DESELECT")
    for o in [arm] + me: o.select_set(True)
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for m in me:
        for s in m.data.materials: s.name = f"p_{pid}_" + s.name.split(".")[0].split("_")[-1]
    made = []
    for clip, (path, length) in CLIPS.items():
        before = set(bpy.data.actions); an = load(A + path.format(name[0].lower()) + ".max.fbx"); sa = next(o for o in an if o.type == "ARMATURE")
        sa.rotation_mode = "XYZ"; pivot = bpy.data.objects.new("pivot", None); sc.collection.objects.link(pivot); pivot.rotation_euler.z = math.pi; sa.parent = pivot
        end = int(min(length, max(a.frame_range[1] for a in bpy.data.actions if a not in before))); arm.animation_data_clear(); sc.frame_set(1); bpy.context.view_layer.update()
        start = sa.matrix_world @ sa.pose.bones["Bip01 Pelvis"].matrix
        sb = {b.name for b in sa.pose.bones}; deps = bpy.context.evaluated_depsgraph_get(); act = bpy.data.actions.new(clip); prev = {}
        order = [b for b in arm.pose.bones if b.name in sb]; for_b = {b.name: [] for b in order}; loc = []
        rest = {b.name: b.bone.matrix_local.copy() for b in arm.pose.bones}; par = {b.name: b.parent.name if b.parent else None for b in arm.pose.bones}
        for f in range(1, end + 1):
            sc.frame_set(f); mw = sa.matrix_world; world = {}
            for b in arm.pose.bones:   # 부모부터 순서대로: 원본의 월드 회전을 로컬 회전으로 되돌린다
                p = par[b.name]; base = (world[p] @ rest[p].inverted() @ rest[b.name]) if p else rest[b.name].copy(); m = base.copy()
                if b.name in sb:
                    q = (mw @ sa.pose.bones[b.name].matrix).to_quaternion(); m = q.to_matrix().to_4x4(); m.translation = base.translation
                    if not p:
                        t = (mw @ sa.pose.bones[b.name].matrix).translation.copy(); t.x, t.y = t.x - start.translation.x if clip != "walk" else 0, t.y - start.translation.y if clip != "walk" else 0; m.translation = t; loc.append((base.inverted() @ m).translation.copy())
                    r = (base.inverted() @ m).to_quaternion(); old = prev.get(b.name)
                    if old and old.dot(r) < 0: r.negate()
                    prev[b.name] = r; for_b[b.name].append(r)
                world[b.name] = m
        arm.animation_data_create(); arm.animation_data.action = act
        for b in order: b.rotation_mode = "QUATERNION"
        order[0].keyframe_insert("location", frame=1); arm.animation_data.action = act
        bag = act.layers[0].strips[0].channelbags[0]
        for c in list(bag.fcurves): bag.fcurves.remove(c)
        def curve(dp, i, vals):
            c = bag.fcurves.new(dp, index=i); c.keyframe_points.add(len(vals)); co = np.empty(len(vals) * 2); co[0::2] = np.arange(len(vals)); co[1::2] = vals; c.keyframe_points.foreach_set("co", co); c.update()
        for b in order:
            v = np.array([tuple(q) for q in for_b[b.name]])
            if clip != "walk": n = min(15, len(v) // 3); w = np.linspace(0, 1, n)[:, None]; v[-n:] = v[-n:] * (1 - w) + v[0] * np.where((v[-n:] @ v[0])[:, None] < 0, -1, 1) * w  # 반복 이음매
            v /= np.linalg.norm(v, axis=1, keepdims=True)
            for i in range(4): curve(f'pose.bones["{b.name}"].rotation_quaternion', i, v[:, i])
        L = np.array([tuple(x) for x in loc])
        if clip != "walk": n = min(15, len(L) // 3); w = np.linspace(0, 1, n)[:, None]; L[-n:] = L[-n:] * (1 - w) + L[0] * w
        for i in range(3): curve(f'pose.bones["{order[0].name}"].location', i, L[:, i])
        act.use_fake_user = True; made.append(act)
        for o in an + [pivot]: bpy.data.objects.remove(o)
        for a in list(bpy.data.actions):
            if a not in before and a not in made: bpy.data.actions.remove(a)
    arm.animation_data.action = made[0]; arm.name = "Rig"; me[0].name = "Body"; sc.frame_set(0)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=f"{RES}/Models/person_{pid}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=.4, path_mode="STRIP")
    print("OK", pid, [(a.name, a.frame_range[1]) for a in made], len(me), sum(len(m.data.polygons) for m in me), flush=True)

want = sys.argv[3:]
for n, p in PEOPLE.items():
    if not want or p in want: convert(n, p)
