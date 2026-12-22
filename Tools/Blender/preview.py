"""layout.json + materials.json 그대로 조립해 1인칭 화면을 렌더. 사용: python preview.py <루트> <out.png> [pitch yaw samples w h]"""
import json, math, os, sys, random
import bpy
from mathutils import Vector, Matrix
R, OUT = sys.argv[1:3]; A = [float(x) for x in sys.argv[3:]] + [None] * 5
pitch, yaw, spp, W, H = [a if a is not None else d for a, d in zip(A, (47, 0, 40, 1120, 630))]
RES = R + "/Assets/Noreut/Resources/"; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
V = lambda x, y, z: Vector((-x, -z, y)); mats = {}
def img(n, col=True):
    p = RES + f"Textures/{n}."; i = bpy.data.images.load(p + ("png" if os.path.exists(p + "png") else "jpg"), check_existing=True)
    if not col: i.colorspace_settings.name = "Non-Color"
    return i
def make(m, over=None):
    k = m["name"] + (over or ""); 
    if k in mats: return mats[k]
    b = bpy.data.materials.new("P_" + k); b.use_nodes = True; T = b.node_tree; N = T.nodes; p = next(n for n in N if n.type == "BSDF_PRINCIPLED"); c = (*[v ** 2.2 for v in (m["r"], m["g"], m["b"])], 1)
    p.inputs["Metallic"].default_value = m["metallic"]; p.inputs["Roughness"].default_value = (1 - m["smoothness"]) ; p.inputs["Alpha"].default_value = m["a"]
    uv = N.new("ShaderNodeUVMap"); mp = N.new("ShaderNodeMapping"); T.links.new(uv.outputs[0], mp.inputs[0]); mp.inputs["Scale"].default_value = (m["tiling"],) * 3; src = None
    tex = over or m["tex"]
    if tex:
        t = N.new("ShaderNodeTexImage"); t.image = img(tex); t0 = t; T.links.new(mp.outputs[0], t.inputs[0]); x = N.new("ShaderNodeMix"); x.data_type = "RGBA"; x.blend_type = "MULTIPLY"; x.inputs[0].default_value = 1; T.links.new(t.outputs[0], x.inputs[6]); x.inputs[7].default_value = c; src = x.outputs[2]; T.links.new(src, p.inputs["Base Color"])
    else: p.inputs["Base Color"].default_value = c
    if m["normal"]:
        t = N.new("ShaderNodeTexImage"); t.image = img(m["normal"] + "_n", False); T.links.new(mp.outputs[0], t.inputs[0]); n = N.new("ShaderNodeNormalMap"); n.inputs[0].default_value = m["bump"]; T.links.new(t.outputs[0], n.inputs[1]); T.links.new(n.outputs[0], p.inputs["Normal"])
    if m.get("cutoff"): T.links.new(t0.outputs[1], p.inputs["Alpha"])
    if m["emission"]:
        p.inputs["Emission Strength"].default_value = m["emission"]; p.inputs["Emission Color"].default_value = c
        if src: T.links.new(src, p.inputs["Emission Color"])
    mats[k] = b; return b
MJ = {m["name"]: m for m in json.load(open(RES + "Data/materials.json"))["items"]}; cache = {}
def put(model, x, y, z, yw=0, s=1, over={}, hide=(), pit=0, sx=1, swap={}):
    if model not in cache:
        before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=RES + f"Models/{model}.fbx"); new = [o for o in bpy.data.objects if o not in before]; cache[model] = [(o.data, o.matrix_world.copy(), o.name) for o in new if o.type == "MESH"]
        for o in new: bpy.data.objects.remove(o)
    M = Matrix.Translation(V(x, y, z)) @ Matrix.Rotation(-math.radians(yw), 4, "Z") @ Matrix.Rotation(math.radians(pit), 4, "X") @ Matrix.Diagonal((s * sx, s, s, 1))
    for d, mw, nm in cache[model]:
        if nm.split(".")[0] in hide: continue
        o = bpy.data.objects.new(nm, d); sc.collection.objects.link(o); o.matrix_world = M @ mw
        for sl in o.material_slots: pass
        for i, sl in enumerate(o.material_slots): 
            nme = d.materials[i].name.split(".")[0] if not d.materials[i].name.startswith("P_") else d.materials[i]["src"]
            nme = swap.get(nme, nme); q = make(MJ[nme], over.get(nme)); q["src"] = nme; sl.link = "OBJECT"; sl.material = q
if __name__ == "__main__":
    for i in json.load(open(RES + "Data/layout.json"))["items"]: put(i["model"], i["x"], i["y"], i["z"], i["yaw"], i["scale"])
    G = .938; X = [-.33, -.11, .11, .33]
    st = lambda k, a, b: {k + "A": f"{k.lower()}_{int(a * 1.45)}", k + "B": f"{k.lower()}_{int(b * 1.45)}"}
    put("melt", X[0], G - .0015, .0); put("bread", X[0], G, .0, 3, over=st("Bread", 0, 3)); put("bread", X[1], G, .0, -4, over=st("Bread", 3, 2)); put("egg", X[2], G, .0, 6, over={"EggA": "eggcab_4"}); put("ham", X[3], G, .0, over=st("Ham", 3, 3))
    put("bacon", X[0], G, .23, over=st("Bacon", 3, 2)); put("bulgogi", X[1], G, .23, over=st("Bulgogi", 3, 3)); put("bread", X[2], G, .23, over=st("Bread", 5, 3)); put("egg", X[3], G, .23, 20, over={"EggA": "egg_0"})
    b = .926; put("bread", .70, b, 0, over=st("Bread", 3, 3)); put("egg", .70, b + .021, 0, 4, over={"EggA": "eggcab_4"}); put("cheese", .70, b + .034, 0, 5); put("sauce", .70, b + .038, 0); put("wrapped", .95, b, 0, -5, over=st("Bread", 3, 3))
    def person(i, clip, x, z, yw, fr):
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=RES + f"Models/person_{i}.fbx"); new = [o for o in bpy.data.objects if o not in old]; a = next(o for o in new if o.type == "ARMATURE"); act = [q for q in bpy.data.actions if "|" + clip in q.name][-1]
        a.animation_data.action = act; a.animation_data.action_slot = act.slots[0]; e = bpy.data.objects.new("e", None); sc.collection.objects.link(e); e.location = V(x, 0, z); e.rotation_euler.z = -math.radians(yw); a.parent = e
        for tr in act.layers[0].strips[0].channelbags[0].fcurves:
            for kp in tr.keyframe_points: kp.co.x -= fr
        for o in new:
            if o.type == "MESH":
                for sl in o.material_slots: sl.material = make(MJ[sl.material.name.split(".")[0]])
    for q in (("k6", "idle", -.62, 1.5, 9, 40), ("k3", "angry", -.1, 1.55, 0, 60), ("k7", "idle", .36, 1.62, -4, 90), ("k1", "idle", .8, 1.45, -12, 30)): person(*q)
    sc.frame_set(0)
    put("hand_grip", .27, 1.06, -.12, -24, pit=-18); put("hand_open", -.30, 1.03, -.13, 26, pit=-18, sx=-1); put("spatula", .22, 1.0, -.05, -24)
    def area(p, t, e, s, c):
        l = bpy.data.lights.new("a", "AREA"); l.energy = e; l.size = s; l.color = c; o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = V(*p); o.rotation_euler = (V(*t) - V(*p)).to_track_quat("-Z", "Y").to_euler()
    area((-.7, 2.7, -.4), (0, .9, .2), 30, .9, (1, .95, .87)); area((1.0, 2.6, .5), (.2, .9, .1), 20, .5, (1, .97, .92)); area((0, 2.4, 1.3), (0, 1.3, 1.6), 12, .8, (1, .97, .92)); area((0, 6, 3.5), (0, 1, 6), 60, 5, (1, .97, .9))
    for hx in (-1.3, 1.3):
        for hz in (2.0, 3.6): area((hx, 2.8, hz), (hx, 0, hz), 26, .8, (1, .96, .9))
    area((0, 2.8, -1.0), (0, 0, -1.0), 14, .8, (1, .96, .9))
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; q = w.node_tree; en = q.nodes.new("ShaderNodeTexEnvironment"); en.image = bpy.data.images.load(RES + "Textures/sky.hdr"); mp = q.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value[2] = math.radians(88); tc = q.nodes.new("ShaderNodeTexCoord"); q.links.new(tc.outputs["Generated"], mp.inputs[0]); q.links.new(mp.outputs[0], en.inputs[0]); q.links.new(en.outputs[0], q.nodes["Background"].inputs[0]); q.nodes["Background"].inputs[1].default_value = 1.35
    c = bpy.data.cameras.new("c"); c.sensor_fit = "VERTICAL"; c.angle = math.radians(60); c.clip_start = .02; o = bpy.data.objects.new("c", c); sc.collection.objects.link(o); sc.camera = o; e = (0, 1.56, -.47); a, y = math.radians(pitch), math.radians(yaw)
    o.location = V(*e); o.rotation_euler = V(math.sin(y) * math.cos(a), -math.sin(a), math.cos(y) * math.cos(a)).to_track_quat("-Z", "Y").to_euler()
    sc.render.engine = "CYCLES"; sc.cycles.samples = int(spp); sc.cycles.use_denoising = True; sc.cycles.max_bounces = 5; sc.render.resolution_x = int(W); sc.render.resolution_y = int(H); sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.view_settings.exposure = .5; sc.render.filepath = OUT; bpy.ops.render.render(write_still=True)
