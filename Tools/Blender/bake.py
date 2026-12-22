"""재료 그릇의 원본(알갱이 수백 개)을 위에서 내려다본 그림과 높이로 굽는다. 게임에는 덩어리 하나만 들어간다.
사용: python bake.py <루트> [이름 ...]  그다음 textures.py, models.py를 돌린다."""
import json, os, sys
ROOT, NAMES = sys.argv[1], sys.argv[2:] or "cabbage cabbageball corn pickle bacon bulgogi".split(); here = ROOT + "/Tools/Blender/"
sys.argv = ["preview.py", ROOT, "x"]; src = open(here + "preview.py").read(); P = {"__name__": "p"}; exec(src, P)
sys.argv = ["models.py", ROOT]; G = {"__name__": "m"}; exec(open(here + "models.py").read(), G); G["HQ"] = True
import bpy, numpy as np
from mathutils import Vector
from PIL import Image
from scipy.ndimage import gaussian_filter
path = ROOT + "/Tools/assets/mounds.json"; out = json.load(open(path)) if os.path.exists(path) else {}
for n in NAMES:
    bpy.ops.wm.read_factory_settings(use_empty=True); P["mats"].clear(); G["parts"].clear(); P["sc"] = sc = bpy.context.scene; G["full_" + n](); ob = G["join"]("full", list(G["parts"])); me = ob.data
    for i, m in enumerate(list(me.materials)): me.materials[i] = P["make"](P["MJ"][m.name.split(".")[0]], "bacon_1" if n == "bacon" else "bulgogi_1" if n == "bulgogi" else None)
    for m in me.materials: q = next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED"); q.inputs["Roughness"].default_value = 1; q.inputs["Specular IOR Level"].default_value = 0
    bpy.context.view_layer.update(); nx, nz = 9, 12; H = np.zeros((nz * 4, nx * 4))
    for j in range(nz * 4):
        for i in range(nx * 4): hit, p, *_ = ob.ray_cast(Vector((-((i + .5) / (nx * 4) - .5) * .146, -((j + .5) / (nz * 4) - .5) * .196, .2)), Vector((0, 0, -1))); H[j, i] = p.z if hit else -.03
    H = gaussian_filter(H, 2.2, mode="nearest"); h = np.array([[H[min(j * 4 * nz // (nz - 1), nz * 4 - 1) if j < nz - 1 else -1, min(i * 4 * nx // (nx - 1), nx * 4 - 1) if i < nx - 1 else -1] for i in range(nx)] for j in range(nz)])
    h = np.maximum(h, -.012)  # 재료가 듬성해도 바닥판이 비치지 않게
    h[0] -= .012; h[-1] -= .012; h[:, 0] -= .012; h[:, -1] -= .012; out[n] = np.round(h, 4).tolist()
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, -.034)); f = bpy.context.object; m = bpy.data.materials.new("floor"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs[0].default_value = {"cabbage": (.45, .55, .22, 1), "cabbageball": (.45, .55, .22, 1), "corn": (.75, .45, .05, 1), "pickle": (.2, .32, .06, 1)}.get(n, (.16, .04, .02, 1)); f.data.materials.append(m)
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.15
    c = bpy.data.cameras.new("c"); c.type = "ORTHO"; c.sensor_fit = "VERTICAL"; c.ortho_scale = .196; o = bpy.data.objects.new("c", c); sc.collection.objects.link(o); sc.camera = o; o.location = (0, 0, 1); o.rotation_euler = (0, 0, 3.14159265)
    sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 2; sc.render.resolution_x = 382; sc.render.resolution_y = 512; sc.view_settings.view_transform = "Standard"; tmp = ROOT + f"/Assets/Noreut/Resources/Textures/fill_{n}.png"; sc.render.filepath = tmp; bpy.ops.render.render(write_still=True)
    im = Image.open(tmp).convert("RGB").resize((512, 512), Image.LANCZOS); os.remove(tmp); im.save(tmp[:-3] + "jpg", quality=90); json.dump(out, open(path, "w")); print("OK", n, h.min(), h.max())
