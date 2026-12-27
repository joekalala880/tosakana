"""V20: game-ready Fab Vehicle Variety Pack vehicles (Switchboard Studios, Fab Standard License: commercial use in any engine,
modification allowed; the files only ship inside the built game).
The pack comes with its own artist LODs (SM_x_LOD0..LOD4). For Unity this writes one FBX per vehicle:
  Body_LOD0..Body_LOD3  the body without wheels (pack LOD0, LOD1, LOD2, last LOD), named so Unity makes the LODGroup itself
  Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR (+ Wheel_RL2.. for twin rear tyres)  each wheel at its place on the car (origin = the car's; the game spins it about its own hub)
  textures: 2K paint / 1K interior & underside / 512 glass PNG; "taxi": the blue paint turned Kinshasa taxi yellow.
Run: Blender -b <vvp_x.blend> -P make_lods.py -- <out dir> <name>"""
import sys, os, bpy, bmesh
import numpy as np
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
OUT, NAME = a[0], a[1]
os.makedirs(os.path.join(OUT, "textures"), exist_ok=True)
SIZE = {"body": 2048, "main": 2048, "exterior": 2048, "box": 2048, "interior": 1024, "details": 1024, "under": 1024, "chassis": 1024, "glass": 512}


def tex_size(mat_name):
    n = mat_name.lower()
    for k, v in SIZE.items():
        if k in n:
            return v
    return 1024


def taxi_yellow(px):
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    mx = np.maximum(np.maximum(r, g), b); mn = np.minimum(np.minimum(r, g), b)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    blue = (b >= mx - 1e-4) & (sat > 0.35) & (b > 0.18)
    w = np.clip((sat - 0.35) / 0.25, 0, 1) * blue
    lum = 0.30 * r + 0.59 * g + 0.11 * b
    k = np.clip(lum / 0.42, 0, 1.6)
    yel = np.stack([0.93 * k, 0.70 * k, 0.07 * k], -1)
    px[..., :3] = px[..., :3] * (1 - w[..., None]) + np.clip(yel, 0, 1) * w[..., None]
    return px


# --- textures ---
done = {}
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    for nd in mat.node_tree.nodes:
        if nd.type != "TEX_IMAGE" or nd.image is None:
            continue
        im = nd.image
        if im.name in done:
            nd.image = done[im.name]; continue
        s = tex_size(mat.name)
        if im.size[0] > s:
            im.scale(s, s)
        base = os.path.splitext(im.name)[0]
        im.filepath_raw = os.path.join(OUT, "textures", base + ".png"); im.file_format = "PNG"; im.save()
        done[im.name] = im
        if NAME == "taxi" and "Diffuse" in base and "body" in mat.name.lower():
            px = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], 4)
            y = bpy.data.images.new(base + "_taxi", im.size[0], im.size[1], alpha=True)
            y.pixels[:] = taxi_yellow(px).ravel()
            y.filepath_raw = os.path.join(OUT, "textures", base + "_taxi.png"); y.file_format = "PNG"; y.save()
            nd.image = y; done[im.name] = y
        nd.image.filepath = nd.image.filepath_raw


# --- a manifest for Unity (V20VehicleSetup): each material's maps in URP form. ORM (R occlusion, G roughness, B metal)
# becomes URP's metallic map (R metal, A smoothness) + occlusion (G).
import json
man = {}
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    e = {"glass": "glass" in mat.name.lower()}
    for nd in mat.node_tree.nodes:
        if nd.type != "TEX_IMAGE" or nd.image is None:
            continue
        f = os.path.basename(nd.image.filepath_raw); u = f.upper()
        kind = "diffuse" if ("DIFFUSE" in u or "BASECOLOR" in u) else "normal" if "NORMAL" in u else "orm" if "ORM" in u else "emm" if ("EMM" in u or "EMISSIVE" in u) else "opc" if "OPC" in u else None
        if kind is None or kind in e:
            continue
        if kind == "orm":
            im = nd.image; px = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], 4)
            ms = np.stack([px[..., 2], px[..., 0], np.zeros_like(px[..., 0]), 1.0 - px[..., 1]], -1)
            mi = bpy.data.images.new(os.path.splitext(f)[0] + "_MS", im.size[0], im.size[1], alpha=True)
            mi.pixels[:] = ms.ravel(); mi.alpha_mode = "STRAIGHT"
            mi.filepath_raw = os.path.join(OUT, "textures", os.path.splitext(f)[0] + "_MS.png"); mi.file_format = "PNG"; mi.save()
            e["ms"] = os.path.basename(mi.filepath_raw)
        else:
            e[kind] = f
    man[mat.name] = e
json.dump(man, open(os.path.join(OUT, NAME + "_materials.json"), "w"), indent=1)

# --- meshes ---
def islands(bm):
    bm.verts.ensure_lookup_table()
    seen, out = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        st = [v]; seen.add(v.index); vs = []
        while st:
            x = st.pop(); vs.append(x.index)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index); st.append(y)
        co = [bm.verts[i].co for i in vs]
        mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
        mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
        out.append((vs, (mn + mx) / 2, mx - mn))
    return out


def lod(n):
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.endswith("_LOD" + str(n)):
            return o
    return None


lods = [o for o in (lod(i) for i in range(6)) if o is not None]
if not lods:
    lods = [o for o in bpy.data.objects if o.type == "MESH"][:1]
for o in list(bpy.data.objects):
    if o.type == "MESH" and o not in lods:
        bpy.data.objects.remove(o)
for o in lods:
    o.data.transform(o.matrix_world); o.matrix_world.identity()
keep = [lods[i] for i in sorted(set([0, min(1, len(lods) - 1), min(2, len(lods) - 1), len(lods) - 1]))]
for o in lods:
    if o not in keep:
        bpy.data.objects.remove(o)


def tyres(isl):
    """wheel spots: islands round in side view (as tall as long), thin across, touching the ground; one per spot (biggest)"""
    t = []
    for vs, c, s in isl:
        if 0.35 < s.z < 1.4 and abs(s.y - s.z) < 0.12 * s.z and s.x < 0.75 * s.z and c.z - s.z / 2 < 0.1:
            t.append((c, s.z / 2))
    t.sort(key=lambda p: -p[1]); out = []
    for c, r in t:
        if all((c - c2).length > 0.25 for c2, r2 in out):
            out.append((c, r))
    return out


def wheel_verts(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    isl = islands(bm); ts = tyres(isl)
    of = {}
    for vs, c, s in isl:
        for i, (tc, r) in enumerate(ts):
            if abs(c.y - tc.y) < r * 0.9 and abs(c.z - tc.z) < r * 0.9 and abs(c.x - tc.x) < 0.3 and max(s.y, s.z) <= 2 * r + 0.05:
                for v in vs:
                    of[v] = i
                break
    bm.free()
    return ts, of


def only(obj, keepfn, shift=None):
    bm = bmesh.new(); bm.from_mesh(obj.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keepfn(v.index)], context="VERTS")
    if shift is not None:
        bmesh.ops.translate(bm, vec=-shift, verts=bm.verts)
    bm.to_mesh(obj.data); bm.free()


# the wheels, from LOD1 (round enough, fewer triangles), each with its pivot at its hub
src = keep[1] if len(keep) > 1 else keep[0]
ts, of = wheel_verts(src)
ymid = sum(tc.y for tc, r in ts) / max(1, len(ts))
wheels, used = [], set()
for i, (tc, r) in enumerate(ts):
    n = ("Wheel_F" if tc.y > ymid else "Wheel_R") + ("R" if tc.x > 0 else "L")
    k, j = n, 2
    while k in used:
        k = n + str(j); j += 1
    used.add(k)
    w = src.copy(); w.data = src.data.copy(); w.name = k; bpy.context.collection.objects.link(w)
    # (V20p: a hub pivot came into Unity at 1/100 of its place, so all four wheels sat in the middle of the car.
    #  Now each wheel keeps the car's origin like the body; Unity finds the hub from the tyre's own shape)
    only(w, lambda v, i=i: of.get(v) == i, Vector((0, 0, 0)))
    w.location = src.location
    wheels.append((k, tuple(round(v, 3) for v in tc), round(r, 3)))
for i, o in enumerate(keep):
    t2, of2 = wheel_verts(o)
    only(o, lambda v: v not in of2)
    o.name = "Body_LOD" + str(i)
tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in keep]
wt = sum(sum(len(p.vertices) - 2 for p in bpy.data.objects[n].data.polygons) for n, c, r in wheels)
for o in bpy.data.objects:
    o.select_set(o.type == "MESH")
fbx = os.path.join(OUT, NAME + ".fbx")
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, apply_unit_scale=True, axis_forward="Y", axis_up="Z",
                         bake_space_transform=True, mesh_smooth_type="FACE", path_mode="RELATIVE", embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, NAME + "_game.blend"))
tsize = sum(os.path.getsize(os.path.join(OUT, "textures", f)) for f in os.listdir(os.path.join(OUT, "textures")))
print("LODS {}: body triangles {} ; wheels {} ({} tris) ; fbx {:.1f} MB ; textures {:.0f} MB".format(NAME, tris, wheels, wt, os.path.getsize(fbx) / 1e6, tsize / 1e6))
