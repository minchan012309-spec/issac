"""Poly Haven(CC0) glTF 모델을 게임용 FBX와 텍스처로 바꾼다. 사용: python polyhaven.py <루트> <glTF 폴더> [이름 ...]
폴더에는 https://api.polyhaven.com/files/<에셋> 의 gltf 1k 파일을 <에셋>/<에셋>.gltf 로 받아 둔다."""
import json, math, os, sys
import bpy, numpy as np
from mathutils import Matrix, Vector
from PIL import Image
ROOT, SRC = sys.argv[1:3]; RES = ROOT + "/Assets/Noreut/Resources/"; META = ROOT + "/Tools/assets/polyhaven.json"
# 게임 이름: (에셋, 크기 맞춤(가로, 깊이, 높이) 또는 None, 최대 면 수)
A = {"ph_lamp": ("modern_ceiling_lamp_01", None, 5000), "ph_plant": ("potted_plant_04", None, 9000), "ph_bigplant": ("potted_plant_01", None, 22000), "ph_table": ("wooden_table_02", (.92, .60, .73), 999), "ph_chair": ("painted_wooden_chair_01", (.40, .48, .88), 999),
     "ph_clock": ("wall_clock", None, 4000), "ph_chalkboard": ("standing_chalkboard_01", (.62, .52, 1.05), 3000), "ph_box": ("cardboard_box_01", (.34, .30, .26), 2500), "ph_crate": ("plastic_crate_02", (.40, .32, .20), 6000), "ph_board": ("wooden_cutting_board", (.52, .30, .026), 3600),
     "ph_food": ("long_life_food", None, 4800), "ph_cleaner": ("multi_cleaner_5_litre", None, 4400), "ph_camera": ("security_camera_01", None, 5000)}
meta = json.load(open(META)) if os.path.exists(META) else {}
for name, (asset, fit, cap) in A.items():
    if sys.argv[3:] and name not in sys.argv[3:]: continue
    d = f"{SRC}/{asset}/"; g = json.load(open(d + asset + ".gltf")); bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=d + asset + ".gltf"); bpy.context.view_layer.update()
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in obs: w = o.matrix_world.copy(); o.data = o.data.copy(); o.parent = None; o.data.transform(w); o.matrix_world = Matrix(); o.modifiers.clear()
    [bpy.data.objects.remove(o) for o in list(bpy.data.objects) if o.type != "MESH"]
    for o in obs: o.select_set(True); o.data.uv_layers[0].name = "UVMap"
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; me = o.data; n = sum(len(p.vertices) - 2 for p in me.polygons)
    if n > cap: m = o.modifiers.new("d", "DECIMATE"); m.ratio = cap / n; bpy.ops.object.modifier_apply(modifier="d")
    me = o.data; co = np.array([v.co for v in me.vertices]); lo, hi = co.min(0), co.max(0); s = np.array(fit) / (hi - lo) if fit else np.ones(3); me.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Diagonal((*s, 1)) @ Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    mats = []; img = lambda t: g["images"][g["textures"][t["index"]]["source"]]["uri"]
    for i, m in enumerate(me.materials):
        q = next(x for x in g["materials"] if x["name"] == m.name.split(".")[0] or x["name"] == m.name); k = f"{name}_{i}"; pbr = q["pbrMetallicRoughness"]; m.name = "PH_" + k; r = dict(name=m.name, tex="", nrm="", metal=pbr.get("metallicFactor", 1), smooth=1 - pbr.get("roughnessFactor", 1), cut=.4 if q.get("alphaMode", "OPAQUE") == "MASK" else 0, alpha=.3 if q.get("alphaMode") == "BLEND" and name != "ph_crate" else 1)  # 상자는 불투명하게
        if "baseColorTexture" in pbr:
            im = Image.open(d + img(pbr["baseColorTexture"])); im.thumbnail((1024, 1024)); r["tex"] = k
            if im.mode == "RGBA" and r["cut"]: im.save(RES + f"Textures/{k}.png", optimize=True)
            else: im.convert("RGB").save(RES + f"Textures/{k}.jpg", quality=88)
        if "normalTexture" in q: im = Image.open(d + img(q["normalTexture"])).convert("RGB"); im.thumbnail((1024, 1024)); im.save(RES + f"Textures/{k}_n.jpg", quality=92); r["nrm"] = k
        if "metallicRoughnessTexture" in pbr: v = np.asarray(Image.open(d + img(pbr["metallicRoughnessTexture"])).convert("RGB")).reshape(-1, 3).mean(0) / 255; r["smooth"] = round(float(1 - v[1]), 3); r["metal"] = round(float(v[2]), 3)
        mats.append(r)
    meta[name] = dict(asset=asset, materials=mats); o.name = name
    bpy.ops.export_scene.fbx(filepath=RES + f"Models/{name}.fbx", axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    print("OK", name, sum(len(p.vertices) - 2 for p in me.polygons), [(m["metal"], m["smooth"], m["cut"], m["alpha"]) for m in mats])
json.dump(meta, open(META, "w"), indent=1)
