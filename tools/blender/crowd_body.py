# Step 5: reduce the exported MetaHuman pieces (Assets/Editor/MetaHumanCrowdBody.cs) to a light body for the far crowd.
# blender -b --factory-startup -P crowd_body.py -- <work folder>
import bpy, json, sys, os
work = sys.argv[sys.argv.index("--") + 1]
TARGET = {"Skin": 200, "Shirt": 640, "Pants": 460, "Shoes": 260}   # triangles (Skin here = the hands; the head is wrapped, below)
from math import sin, cos, pi
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def head(data):
    """A MetaHuman face folds in on itself (mouth, eye sockets), so reducing it tears it. Instead a small clean surface is wrapped
    around the outside of the head and neck: rays from outside to the middle of the head. Each patch is skin or hair, as it hits."""
    V, T, hair = [], [], []
    for n in ("Skin", "Hair"):
        b = data[n]; at = len(V); V += [Vector(v) for v in b["v"]]
        for i in range(0, len(b["t"]), 3):
            t = b["t"][i:i + 3]
            if all(b["v"][k][1] > 1.42 for k in t): T.append([at + k for k in t]); hair.append(n == "Hair")
    tree = BVHTree.FromPolygons(V, T); top = max(v.y for v in V); mid = Vector((0, top - 0.13, 0.015)); N = 16
    rows = [("flat", y) for y in (top - 0.30, top - 0.255, top - 0.215, top - 0.175)] + [("round", a) for a in (0.0, 0.3, 0.6, 0.9, 1.2)]
    P, H = [], []
    for kind, a in rows:
        for i in range(N):
            f = 2 * pi * i / N; d = Vector((sin(f), 0, cos(f)))
            c = Vector((0, a, 0.0)) if kind == "flat" else mid
            if kind == "round": d = d * cos(a) + Vector((0, sin(a), 0))
            hit, _, k, _ = tree.ray_cast(c + d * 0.6, -d, 0.6)
            P.append(hit if hit else c + d * 0.055); H.append(bool(k is not None and hair[k]))
    hit, _, _, _ = tree.ray_cast(Vector((0, top + 0.3, 0.0)), Vector((0, -1, 0))); P.append(hit or Vector((0, top, 0))); H.append(True)
    faces = []
    for r in range(len(rows) - 1):
        for i in range(N):
            a, b, c, d = r * N + i, r * N + (i + 1) % N, (r + 1) * N + i, (r + 1) * N + (i + 1) % N
            faces += [(a, b, d), (a, d, c)]
    r = len(rows) - 1; faces += [(r * N + i, r * N + (i + 1) % N, len(P) - 1) for i in range(N)]
    nor = [Vector() for _ in P]
    for f in faces:
        g = (P[f[1]] - P[f[0]]).cross(P[f[2]] - P[f[0]])
        for k in f: nor[k] += g
    # facing outwards (Unity winds the other way round than the cross product here)
    if sum(nor[k].dot(P[k] - mid) for k in range(len(P))) < 0: faces = [(a, c, b) for a, b, c in faces]; nor = [-n for n in nor]
    out = []
    for name, want in (("Skin", False), ("Hair", True)):
        fs = [f for f in faces if (sum(H[k] for k in f) >= 2) == want]; use = sorted({k for f in fs for k in f}); at = {k: i for i, k in enumerate(use)}
        W = [0.5 if k < N else 1.0 for k in use]
        out.append({"name": name, "v": [round(x, 4) for k in use for x in P[k]], "n": [round(x, 3) for k in use for x in nor[k].normalized()],
                    "w": W, "j": [x for _ in use for x in (2, 1)], "t": [at[k] for f in fs for k in f]})
        print("CROWDBODY head", name, len(fs), "triangles")
    return out


for who in ("Joel", "Nzola"):
    data = json.load(open(os.path.join(work, who + ".json")))
    data["Shoes"] = json.load(open(os.path.join(work, "Nzola.json")))["Shoes"]   # (Joel's sneakers are open layers that tear when reduced)
    out = head(data)
    for name, p in data.items():
        if name == "Hair": continue
        if name == "Skin":   # (the hands only)
            keep = [p["t"][i:i + 3] for i in range(0, len(p["t"]), 3) if all(p["v"][k][1] < 1.2 for k in p["t"][i:i + 3])]; p["t"] = [k for t in keep for k in t]
        for o in list(bpy.data.objects): bpy.data.objects.remove(o)
        me = bpy.data.meshes.new(name); t = p["t"]
        me.from_pydata(p["v"], [], [t[i:i + 3] for i in range(0, len(t), 3)]); me.validate()
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        if name == "Shoes":   # (many loose layers: laces, soles) one closed skin around them; each point keeps the joints of the nearest old point
            from mathutils.kdtree import KDTree
            kd = KDTree(len(p["v"]))
            for i, v in enumerate(p["v"]): kd.insert(v, i)
            kd.balance()
            m = ob.modifiers.new("skin", "REMESH"); m.mode = "VOXEL"; m.voxel_size = 0.011
            bpy.ops.object.modifier_apply(modifier="skin"); me = ob.data
            p["w"] = [p["w"][kd.find(v.co)[1]] for v in me.vertices]
        else:
            used = set(t); import bmesh
            b = bmesh.new(); b.from_mesh(me); b.verts.ensure_lookup_table(); keep = [i for i in range(len(b.verts)) if i in used]
            bmesh.ops.delete(b, geom=[v for v in b.verts if v.index not in used], context="VERTS"); b.to_mesh(me); b.free()
            p["w"] = [p["w"][i] for i in keep]
        gs = [ob.vertex_groups.new(name=str(j)) for j in range(11)]
        for i, w in enumerate(p["w"]):
            for j, x in enumerate(w):
                if x > 0.01: gs[j].add([i], x, "REPLACE")
        m = ob.modifiers.new("weld", "WELD"); m.merge_threshold = 0.0008
        bpy.ops.object.modifier_apply(modifier="weld")
        for _ in range(4):   # (small loose pieces stop the first pass short of the target)
            n = len(ob.data.polygons)
            if n <= TARGET[name] * 1.08: break
            m = ob.modifiers.new("dec", "DECIMATE"); m.ratio = TARGET[name] / n; m.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier="dec")
        me = ob.data
        for f in me.polygons: f.use_smooth = True
        me.update(); V, N, W, J = [], [], [], []
        for v in me.vertices:
            V += [round(c, 4) for c in v.co]; N += [round(c, 3) for c in v.normal]
            g = sorted(((x.weight, x.group) for x in v.groups), reverse=True)[:2] or [(1.0, 0)]
            if len(g) == 1: g.append((0.0, g[0][1]))
            s = g[0][0] + g[1][0] or 1.0
            W.append(round(g[0][0] / s, 3)); J += [g[0][1], g[1][1]]
        me.calc_loop_triangles(); T = [i for l in me.loop_triangles for i in l.vertices]
        out.append({"name": name, "v": V, "n": N, "w": W, "j": J, "t": T})
        print("CROWDBODY", who, name, len(T) // 3, "triangles", len(me.vertices), "vertices")
    json.dump({"pieces": out}, open(os.path.join(work, who + "_small.json"), "w"))
