"""Import an external vehicle model (glTF) for review: scale it to a real length, stand it on the ground at the
origin with its length along Y, save it as a .blend that render_views.py can render.
Run: Blender -b -P import_ref.py -- <in.glb> <out.blend> <length m> [turn degrees]"""
import sys, math, bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
src, out, length = a[0], a[1], float(a[2]); turn = float(a[3]) if len(a) > 3 else 0.0
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.import_scene.gltf(filepath=src)
objs = [o for o in bpy.data.objects if o.type == "MESH"]
root = bpy.data.objects.new("Vehicle", None); bpy.context.scene.collection.objects.link(root)
for o in bpy.data.objects:
    if o.parent is None and o is not root:
        o.parent = root


def bounds():
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


lo, hi = bounds(); d = hi - lo
root.rotation_euler.z = math.radians(turn + (90 if d.x > d.y else 0))   # length along Y
lo, hi = bounds(); d = hi - lo
root.scale = [length / d.y] * 3
lo, hi = bounds(); c = (lo + hi) / 2
root.location -= Vector((c.x, c.y, lo.z))
lo, hi = bounds(); d = hi - lo
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
print(f"REF {src.split('/')[-1]}: {len(objs)} meshes, {tris} triangles, size {d.x:.2f} x {d.y:.2f} x {d.z:.2f} m, materials {sorted({m.name for o in objs for m in o.data.materials if m})}")
bpy.ops.wm.save_as_mainfile(filepath=out)
