"""V20 look check: renders the Naija Surulere pack houses (Melange Studio, Fab Standard License) in daylight before any goes
into the city. Run: Blender -b --factory-startup -P render_houses.py -- <pack dir> <out dir>"""
import sys, os, bpy, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; SRC, OUT = a[0], a[1]; os.makedirs(OUT, exist_ok=True)
for house in ["Bungalow_3Bed", "FaceMeIFaceYou", "Duplex", "BlockOfFlats_3Storey"]:
    d = os.path.join(SRC, "01_Houses", house, "Compound_LivedIn")
    fb = [f for f in os.listdir(d) if f.lower().endswith(".fbx")]
    if not fb: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, fb[0]))
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in objs:
        if "roof" in o.name.lower(): o.hide_render = False
    mn = Vector((min((o.matrix_world @ Vector(c)).x for o in objs for c in o.bound_box), min((o.matrix_world @ Vector(c)).y for o in objs for c in o.bound_box), 0))
    mx = Vector((max((o.matrix_world @ Vector(c)).x for o in objs for c in o.bound_box), max((o.matrix_world @ Vector(c)).y for o in objs for c in o.bound_box), max((o.matrix_world @ Vector(c)).z for o in objs for c in o.bound_box)))
    ctr = (mn + mx) / 2; size = (mx - mn).length
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 64; sc.cycles.device = "GPU"
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    sky = w.node_tree.nodes.new("ShaderNodeTexSky"); w.node_tree.links.new(sky.outputs[0], w.node_tree.nodes["Background"].inputs[0])
    bpy.ops.mesh.primitive_plane_add(size=size * 4, location=(ctr.x, ctr.y, -0.01))
    g = bpy.data.materials.new("ground"); g.use_nodes = True; g.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.42, 0.3, 0.2, 1); bpy.context.object.data.materials.append(g)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 28
    for i, (ang, el, nm) in enumerate([(-60, 0.32, "front"), (-125, 0.12, "street")]):
        r = size * (0.85 if nm == "front" else 0.6)
        cam.location = ctr + Vector((math.cos(math.radians(ang)) * r, math.sin(math.radians(ang)) * r, size * el + 1.6))
        cam.rotation_euler = (ctr + Vector((0, 0, 2)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, house + "_" + nm + ".png"); bpy.ops.render.render(write_still=True)
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    print("HOUSE", house, len(objs), "objects", tris, "tris", "size", tuple(round(v, 1) for v in (mx - mn)))
