"""메뉴판과 포스터에 넣을 토스트 사진. 사용: python photo.py <루트>"""
import sys, os
ROOT = sys.argv[1]; src = open(os.path.join(ROOT, "Tools/Blender/preview.py")).read(); sys.argv = ["preview.py", ROOT, ROOT + "/Tools/assets/toast.png"]
exec(src[:src.index("    for i in json.load(open(RES")].rsplit("\n", 2)[0] if src[:src.index("    for i in json.load(open(RES")].rstrip().endswith(":") else src[:src.index("    for i in json.load(open(RES")])
st = lambda k, a, b: {k + "A": f"{k.lower()}_{int(a * 1.45)}", k + "B": f"{k.lower()}_{int(b * 1.45)}"}
put("bread", 0, 0, 0, 4, over=st("Bread", 3, 3)); y = .021
for n, h, w, o in (("egg", .013, 8, {"EggA": "eggcab_4"}), ("ham", .005, 3, st("Ham", 2, 2)), ("ham", .005, 30, st("Ham", 2, 2)), ("cheese", .004, 6, {}), ("bacon", .008, 2, st("Bacon", 3, 2)), ("cheese", .004, -8, {}), ("sauce", .005, 3, {})): put(n, 0, y, 0, w, over=o); y += h
put("bread", .012, y + .004, .012, -5, over=st("Bread", 3, 2), pit=-9)
def area(p, e, s, c):
    l = bpy.data.lights.new("a", "AREA"); l.energy = e; l.size = s; l.color = c; o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = V(*p); o.rotation_euler = (V(0, .03, 0) - V(*p)).to_track_quat("-Z", "Y").to_euler()
area((-.35, .5, -.15), 6, .25, (1, .95, .88)); area((.45, .3, -.3), 2.4, .4, (1, .9, .8)); area((.1, .35, .45), 4, .3, (1, 1, 1))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (1, .97, .93, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .55
c = bpy.data.cameras.new("c"); c.lens = 85; o = bpy.data.objects.new("c", c); sc.collection.objects.link(o); sc.camera = o; o.location = V(-.16, .20, -.46); o.rotation_euler = (V(0, .036, 0) - o.location).to_track_quat("-Z", "Y").to_euler()
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.render.resolution_x = 1200; sc.render.resolution_y = 900; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.view_settings.exposure = .5; sc.render.filepath = OUT; bpy.ops.render.render(write_still=True)
