"""TOSAKANA V20 vehicle kit for Blender (5.3): original Kinshasa vehicles, modelled from code.

How a body is made (the usual game-car method, done by script):
 1. A low-poly cage of cross-sections (stations) along the car, each a closed ring around the body.
 2. Regions of the cage become parts: windows (inset frame, recessed glass), doors (thin inset = the panel gap),
    lights (inset lens), bumpers. The insets double as support loops, so edges stay crisp.
 3. Subdivision (Catmull-Clark) makes the panels smooth and curved.
 4. Wheel arches are cut with booleans; liners, tyres, rims, brakes and springs are added.
 5. An inner lining (dark) is made from the body so you never see through the car from inside.
 6. Doors and the tailgate are split into their own objects with the hinge as the origin, so they can open.
Materials: car paint with clear coat, dirt (low on the body and in creases), rust patches, scratches; glass;
rubber; steel; chrome; lights. Shapes come from photos of Kinshasa vehicles (research only); no brands or logos.
Units: metres. Blender axes: +Y = front, +Z = up, +X = the car's right.
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

# ---------------------------------------------------------------- scene helpers

def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.images, bpy.data.cameras, bpy.data.lights):
        for x in list(coll):
            if x.users == 0:
                coll.remove(x)


def link(obj, parent=None):
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def mesh_obj(name, bm, mats, parent=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for m in mats:
        me.materials.append(m)
    return link(bpy.data.objects.new(name, me), parent)


def apply_modifiers(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    old = obj.data
    obj.modifiers.clear()
    obj.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)


def smooth(obj, angle=35.0):
    for p in obj.data.polygons:
        p.use_smooth = True
    # sharp edges above the angle (the same as "smooth by angle")
    me = obj.data
    bm = bmesh.new(); bm.from_mesh(me)
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > lim:
            e.smooth = False
    bm.to_mesh(me); bm.free()


# ---------------------------------------------------------------- materials

def principled(name, color, rough=0.5, metal=0.0, coat=0.0, transmission=0.0, emission=None, alpha=1.0, ior=1.45):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.05
    b.inputs["Transmission Weight"].default_value = transmission
    b.inputs["IOR"].default_value = ior
    b.inputs["Alpha"].default_value = alpha
    if emission is not None:
        b.inputs["Emission Color"].default_value = (*emission, 1.0)
        b.inputs["Emission Strength"].default_value = 1.0
    m.diffuse_color = (*color, alpha)
    return m


def node(nt, kind, loc=(0, 0), **props):
    n = nt.nodes.new(kind); n.location = loc
    for k, v in props.items():
        setattr(n, k, v)
    return n


def map_range(nt, src, a, b, c=0.0, d=1.0, smooth=True, loc=(0, 0)):
    n = node(nt, "ShaderNodeMapRange", loc)
    if smooth:
        n.interpolation_type = "SMOOTHSTEP"
    n.inputs["From Min"].default_value = a; n.inputs["From Max"].default_value = b
    n.inputs["To Min"].default_value = c; n.inputs["To Max"].default_value = d
    nt.links.new(src, n.inputs["Value"])
    return n.outputs["Result"]


def mul(nt, a, b, loc=(0, 0)):
    n = node(nt, "ShaderNodeMath", loc, operation="MULTIPLY")
    nt.links.new(a, n.inputs[0])
    if isinstance(b, float):
        n.inputs[1].default_value = b
    else:
        nt.links.new(b, n.inputs[1])
    return n.outputs[0]


def mix_color(nt, fac, a, b, loc=(0, 0)):
    n = node(nt, "ShaderNodeMix", loc, data_type="RGBA")
    nt.links.new(fac, n.inputs[0])
    if isinstance(a, tuple):
        n.inputs[6].default_value = (*a, 1.0)
    else:
        nt.links.new(a, n.inputs[6])
    if isinstance(b, tuple):
        n.inputs[7].default_value = (*b, 1.0)
    else:
        nt.links.new(b, n.inputs[7])
    return n.outputs[2]


def worn_paint(name, color, wear=0.6, rust=0.5, seed=0.0):
    """Car paint with clear coat; road grime low on the body, dirt in creases (AO), rust patches near the bottom
    and the arches, light scratches. wear / rust: 0 clean .. 1 very worn (Kinshasa taxis: 0.5-0.8)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    tc = node(nt, "ShaderNodeTexCoord", (-1400, 0))
    sep = node(nt, "ShaderNodeSeparateXYZ", (-1200, 200)); nt.links.new(tc.outputs["Object"], sep.inputs[0])
    z = sep.outputs["Z"]
    grime = map_range(nt, z, 0.16, 0.48, 1.0, 0.0, loc=(-1000, 300))
    n1 = node(nt, "ShaderNodeTexNoise", (-1200, -100)); n1.inputs["Scale"].default_value = 3.5; n1.inputs["Detail"].default_value = 10.0
    nt.links.new(tc.outputs["Object"], n1.inputs["Vector"])
    patchy = map_range(nt, n1.outputs["Fac"], 0.38, 0.62, loc=(-1000, -100))
    ao = node(nt, "ShaderNodeAmbientOcclusion", (-1200, -350)); ao.inputs["Distance"].default_value = 0.25
    crease = map_range(nt, ao.outputs["AO"], 0.9, 0.5, loc=(-1000, -350))
    dirt = node(nt, "ShaderNodeMath", (-800, 100), operation="ADD", use_clamp=True)
    nt.links.new(mul(nt, grime, patchy, (-900, 200)), dirt.inputs[0]); nt.links.new(mul(nt, crease, 0.5, (-900, -300)), dirt.inputs[1])
    dirt_amt = mul(nt, dirt.outputs[0], float(wear), (-650, 100))
    n2 = node(nt, "ShaderNodeTexNoise", (-1200, -600)); n2.inputs["Scale"].default_value = 14.0; n2.inputs["Detail"].default_value = 12.0; n2.inputs["Roughness"].default_value = 0.7
    nt.links.new(tc.outputs["Object"], n2.inputs["Vector"])
    rust_spots = map_range(nt, n2.outputs["Fac"], 0.63 - 0.06 * rust, 0.69 - 0.06 * rust, loc=(-1000, -600))
    low = map_range(nt, z, 0.22, 0.55, 1.0, 0.15, loc=(-1000, -800))
    rust_amt = mul(nt, mul(nt, rust_spots, low, (-850, -650)), float(min(1.0, rust * 1.6)), (-650, -650))
    wv = node(nt, "ShaderNodeTexWave", (-1200, -950)); wv.inputs["Scale"].default_value = 18.0; wv.inputs["Distortion"].default_value = 14.0; wv.inputs["Detail"].default_value = 6.0
    nt.links.new(tc.outputs["Object"], wv.inputs["Vector"])
    scratch = mul(nt, map_range(nt, wv.outputs["Fac"], 0.975, 0.99, loc=(-1000, -950)), float(wear * 0.8), (-650, -950))
    c = mix_color(nt, scratch, color, (0.62, 0.6, 0.56), (-450, 300))           # scratches show the primer
    c = mix_color(nt, dirt_amt, c, (0.33, 0.26, 0.18), (-250, 300))             # red-brown Kinshasa dust
    c = mix_color(nt, rust_amt, c, (0.30, 0.12, 0.04), (-50, 300))              # rust
    nt.links.new(c, b.inputs["Base Color"])
    r = node(nt, "ShaderNodeMath", (-250, -100), operation="ADD", use_clamp=True)
    r.inputs[0].default_value = 0.28
    r2 = node(nt, "ShaderNodeMath", (-400, -100), operation="ADD", use_clamp=True)
    nt.links.new(mul(nt, dirt_amt, 0.6, (-550, -50)), r2.inputs[0]); nt.links.new(rust_amt, r2.inputs[1])
    nt.links.new(r2.outputs[0], r.inputs[1]); nt.links.new(r.outputs[0], b.inputs["Roughness"])
    coat = node(nt, "ShaderNodeMath", (-250, -300), operation="SUBTRACT", use_clamp=True)
    coat.inputs[0].default_value = 0.75; nt.links.new(r2.outputs[0], coat.inputs[1]); nt.links.new(coat.outputs[0], b.inputs["Coat Weight"])
    b.inputs["Coat Roughness"].default_value = 0.08
    m.diffuse_color = (*color, 1.0)
    return m


class Mats:
    """The shared material set; paint is per vehicle."""
    def __init__(self, paint, bumper_front=None, bumper_rear=None):
        self.paint = paint
        self.glass = principled("Glass", (0.55, 0.62, 0.6), rough=0.02, transmission=1.0, ior=1.5)
        self.trim = principled("Black trim", (0.025, 0.025, 0.028), rough=0.55)
        self.gap = principled("Panel gap", (0.01, 0.01, 0.01), rough=0.8)
        self.headlight = principled("Headlight", (0.85, 0.86, 0.88), rough=0.04, metal=1.0)
        self.taillight = principled("Taillight", (0.55, 0.02, 0.02), rough=0.08, transmission=0.35, emission=(0.2, 0.0, 0.0))
        self.indicator = principled("Indicator", (0.95, 0.45, 0.05), rough=0.08, transmission=0.3)
        self.bumper_f = bumper_front or principled("Bumper black", (0.035, 0.035, 0.037), rough=0.6)
        self.bumper_r = bumper_rear or self.bumper_f
        self.rubber = principled("Tyre", (0.028, 0.028, 0.03), rough=0.88)
        self.steel = principled("Steel wheel", (0.03, 0.03, 0.032), rough=0.42, metal=0.6)
        self.chrome = principled("Chrome", (0.9, 0.9, 0.92), rough=0.06, metal=1.0)
        self.metal = principled("Raw metal", (0.35, 0.34, 0.33), rough=0.45, metal=1.0)
        self.interior = principled("Interior lining", (0.06, 0.06, 0.065), rough=0.85)
        self.seat = principled("Seat fabric", (0.09, 0.085, 0.08), rough=0.92)
        self.dash = principled("Dashboard", (0.05, 0.05, 0.055), rough=0.6)
        self.liner = principled("Arch liner", (0.02, 0.02, 0.02), rough=0.95)
        self.plate = principled("Plate", (0.92, 0.92, 0.88), rough=0.4)
        self.ink = principled("Ink", (0.03, 0.03, 0.05), rough=0.5)
        self.sticker_blue = principled("Sticker blue", (0.05, 0.25, 0.65), rough=0.4)
        self.mirror = principled("Mirror", (0.8, 0.82, 0.85), rough=0.0, metal=1.0)


# ---------------------------------------------------------------- the body cage

# columns of the ring (right side; the left is mirrored): 0 underbody, 1 rocker, 2 lower door, 3 upper door,
# 4 lower glass, 5 upper glass, 6 roof edge, 7 roof centre
COLS = 8
UNDER, ROCKER, LOWDOOR, UPDOOR, GLASS_LO, GLASS_HI, ROOF_EDGE, ROOF_C = range(8)


def lerp(a, b, t):
    return a + (b - a) * t


def station_params(keys, y):
    """keys: list of (y, zb, zbelt, ztop, wb, wr) from front (+y) to back; smooth (cubic) interpolation in y."""
    ys = [k[0] for k in keys]
    if y >= ys[0]:
        return keys[0][1:]
    if y <= ys[-1]:
        return keys[-1][1:]
    for i in range(len(keys) - 1):
        if ys[i] >= y >= ys[i + 1]:
            t = (ys[i] - y) / (ys[i] - ys[i + 1])
            # Catmull-Rom between i and i+1
            p0 = keys[max(i - 1, 0)][1:]; p1 = keys[i][1:]; p2 = keys[i + 1][1:]; p3 = keys[min(i + 2, len(keys) - 1)][1:]
            out = []
            for a, b, c, d in zip(p0, p1, p2, p3):
                v = 0.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3)
                lo, hi = min(b, c), max(b, c)
                out.append(min(max(v, lo - 0.03), hi + 0.03))   # no overshoot
            return tuple(out)


def ring(y, p, tumble=0.0):
    """The closed ring at station y from params p = (zb, zbelt, ztop, wb, wr). 16 points, starting at the bottom centre,
    going up the right side, over the roof and down the left side."""
    zb, zbelt, ztop, wb, wr = p
    gl = max(ztop - zbelt, 0.0)
    half = [
        (wb * 0.86, zb),                                      # 1 bottom edge
        (wb * 0.985, zb + 0.09),                              # 2 rocker
        (wb * 1.01, zb + (zbelt - zb) * 0.52),                # 3 door middle (a little bulge)
        (wb * 0.995, zbelt),                                  # 4 belt line
        (lerp(wb, wr, 0.42) - tumble * 0.5, zbelt + gl * 0.42),  # 5 glass, lower
        (wr, ztop - min(0.075, gl * 0.3 + 0.01)),             # 6 roof edge
        (wr * 0.55, ztop),                                    # 7 roof
    ]
    pts = [(0.0, zb - 0.005)] + half + [(0.0, ztop + 0.006)] + [(-x, z) for x, z in reversed(half)]
    return [Vector((x, y, z)) for x, z in pts]


def col_of(j):
    """ring segment j (0..15) -> (column 0..7, side +1 right / -1 left)"""
    if j < 8:
        return j, 1
    return 15 - j, -1


def build_body(keys, ys, regions, mats_list, part_rules, inset_order):
    """keys: station keys; ys: station positions (front to back, include every region boundary);
    regions: dict name -> function(col, side, ymid) -> bool; mats_list: list of materials, index by name via regions' mat;
    part_rules: function(col, side, ymid) -> part id (0 body); inset_order: list of (region, thickness, depth, ring_mat, inner_mat)."""
    bm = bmesh.new()
    part = bm.faces.layers.int.new("part")
    rings = [[bm.verts.new(v) for v in ring(y, station_params(keys, y))] for y in ys]
    n = len(rings[0])
    info = {}
    for i in range(len(ys) - 1):
        ymid = (ys[i] + ys[i + 1]) * 0.5
        for j in range(n):
            a, b = rings[i][j], rings[i][(j + 1) % n]
            c, d = rings[i + 1][(j + 1) % n], rings[i + 1][j]
            f = bm.faces.new((a, b, c, d))
            col, side = col_of(j)
            info[f] = (col, side, ymid)
            f[part] = part_rules(col, side, ymid)
    # end caps (the bumper faces)
    capf = bm.faces.new(rings[0]); capr = bm.faces.new(list(reversed(rings[-1])))
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mat_index = {name: i for i, name in enumerate(mats_list)}
    for f in bm.faces:
        f.material_index = mat_index["paint"]
    capf[part] = 0; capr[part] = 0
    for cap in (capf, capr):
        for t in (0.05, 0.07):
            r = bmesh.ops.inset_region(bm, faces=[cap], thickness=t, depth=0.0, use_even_offset=True)
            for rf in r["faces"]:
                rf[part] = 0; rf.material_index = mat_index["paint"]
    # creases: the belt line and the roof edge stay crisp after smoothing (ring points 4/12 and 6/10)
    crease = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
    for k in range(len(rings) - 1):
        for j, c in ((4, 0.75), (12, 0.75), (6, 0.45), (10, 0.45)):
            e = bm.edges.get((rings[k][j], rings[k + 1][j]))
            if e: e[crease] = c
    # regions, in order: each region's faces are inset (a ring around them), the ring gets ring_mat, the inside inner_mat
    for name, thick, depth, ring_mat, inner_mat in inset_order:
        test = regions[name]
        for side in (1, -1):
            faces = [f for f in bm.faces if f in info and info[f][1] == side and test(info[f][0], side, info[f][2])]
            if not faces:
                continue
            res = bmesh.ops.inset_region(bm, faces=faces, thickness=thick, depth=depth, use_even_offset=True, use_boundary=True)
            for rf in res["faces"]:
                if ring_mat:
                    rf.material_index = mat_index[ring_mat]
                rf[part] = 0 if ring_mat == "gap" else faces[0][part]
            if inner_mat:
                for f in faces:
                    f.material_index = mat_index[inner_mat]
    # every border between two materials (panel gaps, glass frames, lights) stays tight when smoothed
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.link_faces[0].material_index != e.link_faces[1].material_index:
            e[crease] = max(e[crease], 0.85)
    return bm


# ---------------------------------------------------------------- parts

def lathe(profile, segments=48, axis="X", close=True):
    """profile: list of (axial, radius); returns a bmesh solid of revolution around X."""
    bm = bmesh.new()
    rings = []
    for s in range(segments):
        a = 2 * math.pi * s / segments
        rings.append([bm.verts.new((ax, r * math.cos(a), r * math.sin(a))) for ax, r in profile])
    for s in range(segments):
        r0, r1 = rings[s], rings[(s + 1) % segments]
        for k in range(len(profile) - 1):
            bm.faces.new((r0[k], r0[k + 1], r1[k + 1], r1[k]))
    if close:
        bm.faces.new([r[0] for r in rings]); bm.faces.new([r[-1] for r in reversed(rings)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def tyre(width=0.175, rim_r=0.178, outer_r=0.29, segments=64):
    w = width * 0.5
    prof = [(-w + 0.012, rim_r), (-w - 0.002, rim_r + 0.02), (-w - 0.01, (rim_r + outer_r) * 0.5), (-w - 0.004, outer_r - 0.03),
            (-w + 0.012, outer_r - 0.006), (-w * 0.55, outer_r), (-w * 0.5, outer_r - 0.008), (-w * 0.42, outer_r - 0.008), (-w * 0.37, outer_r),
            (-w * 0.05, outer_r), (0.0, outer_r - 0.008), (w * 0.05, outer_r), (w * 0.37, outer_r), (w * 0.42, outer_r - 0.008), (w * 0.5, outer_r - 0.008),
            (w * 0.55, outer_r), (w - 0.012, outer_r - 0.006), (w + 0.004, outer_r - 0.03), (w + 0.01, (rim_r + outer_r) * 0.5), (w + 0.002, rim_r + 0.02), (w - 0.012, rim_r)]
    bm = lathe(prof, segments, close=False)
    # tread blocks: notches across the shoulders every other segment
    for v in bm.verts:
        r = math.hypot(v.co.y, v.co.z)
        if r > outer_r - 0.002 and abs(v.co.x) > w * 0.55:
            a = math.atan2(v.co.z, v.co.y)
            if int((a + math.pi) / (2 * math.pi) * segments) % 2 == 0:
                k = (r - 0.006) / r; v.co.y *= k; v.co.z *= k
    return bm


def steel_rim(width=0.175, rim_r=0.178, holes=6):
    w = width * 0.5
    prof = [(-w, rim_r + 0.012), (-w + 0.01, rim_r), (-w + 0.02, rim_r - 0.012), (w - 0.03, rim_r - 0.012), (w - 0.012, rim_r), (w, rim_r + 0.012),
            (w - 0.006, rim_r + 0.014), (w - 0.016, rim_r + 0.002), (w * 0.2, rim_r - 0.004), (w * 0.15, rim_r * 0.7), (w * 0.35, rim_r * 0.45),
            (w * 0.4, 0.06), (w * 0.3, 0.035), (w * 0.3, 0.0001)]
    return lathe(prof, 48, close=False)


def cylinder_x(r, length, at, segments=24):
    bm = lathe([(-length / 2, 0.0001), (-length / 2, r), (length / 2, r), (length / 2, 0.0001)], segments, close=False)
    bmesh.ops.translate(bm, verts=bm.verts, vec=at)
    return bm


def box(size, at=(0, 0, 0), rot=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect="EDGES", profile=0.5)
    if rot is not None:
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=rot)
    bmesh.ops.translate(bm, verts=bm.verts, vec=at)
    return bm


def merge(bms):
    out = bmesh.new()
    for b in bms:
        me = bpy.data.meshes.new("tmp"); b.to_mesh(me); out.from_mesh(me); bpy.data.meshes.remove(me); b.free()
    return out


def helix(r, height, turns, wire, at, segments=12):
    bm = bmesh.new()
    pts = [Vector((at[0] + r * math.cos(t), at[1] + r * math.sin(t), at[2] + height * t / (turns * 2 * math.pi)))
           for t in [i * turns * 2 * math.pi / (turns * segments) for i in range(turns * segments + 1)]]
    prev = None
    for k in range(len(pts) - 1):
        d = (pts[k + 1] - pts[k]).normalized()
        side = d.cross(Vector((0, 0, 1))).normalized(); up = side.cross(d)
        ringv = [bm.verts.new(pts[k] + (side * math.cos(a) + up * math.sin(a)) * wire) for a in [i * 2 * math.pi / 6 for i in range(6)]]
        if prev:
            for i in range(6):
                bm.faces.new((prev[i], prev[(i + 1) % 6], ringv[(i + 1) % 6], ringv[i]))
        prev = ringv
    return bm


def text_mesh(text, size, at, rot_euler, mat, parent, name="Text", extrude=0.0005):
    cu = bpy.data.curves.new(name, "FONT"); cu.body = text; cu.size = size; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.extrude = extrude
    tmp = bpy.data.objects.new(name, cu); bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.curves.remove(cu)
    me.materials.append(mat)
    o = link(bpy.data.objects.new(name, me), parent)
    o.location = at; o.rotation_euler = rot_euler
    return o


def wheel(name, at, side, m, parent, width=0.175, rim_r=0.178, outer_r=0.29, front=False):
    """A full wheel: tyre, steel rim with vent holes, hub, nuts, brake disc (and a strut spring at the front)."""
    root = link(bpy.data.objects.new(name, None), parent); root.location = at
    t = mesh_obj(name + " Tyre", tyre(width, rim_r, outer_r), [m.rubber], root); smooth(t, 50)
    r = mesh_obj(name + " Rim", steel_rim(width, rim_r), [m.steel], root); smooth(r, 40)
    if side < 0:
        r.scale.x = -1; r.data.flip_normals() if hasattr(r.data, "flip_normals") else None
    # vent holes as dark recesses, hub cap and wheel nuts
    hb = []
    for k in range(6):
        a = k * math.pi / 3 + 0.3
        hb.append(cylinder_x(0.022, 0.01, (side * width * 0.5 * 0.2, 0.105 * math.cos(a), 0.105 * math.sin(a)), 12))
    holes = mesh_obj(name + " Holes", merge(hb), [m.gap], root)
    nuts = [cylinder_x(0.011, 0.018, (side * width * 0.5 * 0.36, 0.05 * math.cos(a), 0.05 * math.sin(a)), 6) for a in [k * math.pi / 2 + 0.785 for k in range(4)]]
    nuts.append(cylinder_x(0.03, 0.02, (side * width * 0.5 * 0.3, 0, 0), 16))
    mesh_obj(name + " Hub", merge(nuts), [m.chrome], root)
    disc = mesh_obj(name + " Brake", merge([cylinder_x(0.125, 0.018, (-side * 0.03, 0, 0), 32), box((0.04, 0.07, 0.05), (-side * 0.035, -0.09, 0.07))]), [m.metal], root)
    if front:
        mesh_obj(name + " Spring", helix(0.055, 0.3, 6, 0.008, (-side * 0.12, 0.0, 0.12)), [m.metal], parent).location = at
    return root


def make_glass_interior_shell(body, m, thickness=0.022):
    """Inner lining: a copy of the body without the glass and without the outer details, shrunk inwards, normals flipped."""
    me = body.data.copy(); me.name = body.name + " lining"
    bm = bmesh.new(); bm.from_mesh(me)
    glass_idx = [i for i, mt in enumerate(me.materials) if mt == m.glass]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in glass_idx], context="FACES")
    for f in bm.faces:
        f.material_index = 0
    bm.normal_update()
    for v in bm.verts:
        v.co -= v.normal * thickness
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    me.materials.clear(); me.materials.append(m.interior)
    return link(bpy.data.objects.new(body.name + " Lining", me), body.parent)


def split_parts(body, names, hinges):
    """Moves faces whose 'part' attribute is k into their own object named names[k], origin at hinges[k]."""
    out = {}
    for k, nm in names.items():
        me = body.data.copy(); bm = bmesh.new(); bm.from_mesh(me)
        lay = bm.faces.layers.int.get("part")
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] != k], context="FACES")
        bmesh.ops.translate(bm, verts=bm.verts, vec=-Vector(hinges[k]))
        bm.to_mesh(me); bm.free(); me.name = nm
        o = link(bpy.data.objects.new(nm, me), body.parent); o.location = hinges[k]
        out[k] = o
    bm = bmesh.new(); bm.from_mesh(body.data); lay = bm.faces.layers.int.get("part")
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] != 0], context="FACES")
    bm.to_mesh(body.data); bm.free()
    return out


def arch_cut(body, axle_y, axle_z, radius, x_in, x_out):
    """Boolean the wheel openings out of the body (each side separately so the floor stays)."""
    for side in (1, -1):
        cx = side * (x_in + x_out) * 0.5
        cut = mesh_obj("cut", cylinder_x(radius, (x_out - x_in), (cx, axle_y, axle_z), 40), [])
        mod = body.modifiers.new("arch", "BOOLEAN"); mod.operation = "DIFFERENCE"; mod.object = cut; mod.solver = "EXACT"
        apply_modifiers(body)
        bpy.data.objects.remove(cut, do_unlink=True)


def arch_liner(name, axle_y, axle_z, radius, x_in, x_out, side, mat, parent):
    bm = bmesh.new(); seg = 20; rows = []
    for k in range(seg + 1):
        a = math.radians(-15 + 210 * k / seg)
        rows.append([bm.verts.new((side * x, axle_y + radius * math.cos(a), axle_z + radius * math.sin(a))) for x in (x_in, x_out)])
    for k in range(seg):
        f = bm.faces.new((rows[k][0], rows[k][1], rows[k + 1][1], rows[k + 1][0]))
        f.normal_update()
        c = f.calc_center_median()
        if f.normal.dot(Vector((0, axle_y, axle_z)) - Vector((0, c.y, c.z))) < 0:   # face the wheel
            f.normal_flip()
    return mesh_obj(name, bm, [mat], parent)


def seat(at, w, m, parent, bench=False, name="Seat"):
    parts = [box((w, 0.48, 0.12), (0, 0, 0.0), bevel=0.035),
             box((w, 0.12, 0.58), (0, -0.25, 0.3), rot=Matrix.Rotation(math.radians(-12), 3, "X"), bevel=0.04)]
    if bench:
        for k in (-1, 0, 1):
            parts.append(box((0.22, 0.08, 0.15), (k * w * 0.33, -0.31, 0.66), bevel=0.03))
    else:
        parts.append(box((0.24, 0.09, 0.17), (0, -0.31, 0.67), bevel=0.035))
        parts.append(box((0.03, 0.03, 0.1), (0, -0.3, 0.57)))
    o = mesh_obj(name, merge(parts), [m.seat], parent); o.location = at
    sub = o.modifiers.new("smooth", "SUBSURF"); sub.levels = 1; sub.render_levels = 1; apply_modifiers(o); smooth(o, 60)
    return o


def steering_wheel(at, m, parent, tilt=-22):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=False, radius=0.18, segments=32)
    ring_verts = list(bm.verts)
    res = bmesh.ops.extrude_edge_only(bm, edges=list(bm.edges))
    # a thick rim: make a torus by sweeping a small circle instead
    bm.free()
    bm = bmesh.new()
    seg, sides, R, r = 32, 8, 0.18, 0.017
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; c = Vector((R * math.cos(a), 0, R * math.sin(a))); out = c.normalized()
        rings.append([bm.verts.new(c + out * r * math.cos(b) + Vector((0, 1, 0)) * r * math.sin(b)) for b in [2 * math.pi * k / sides for k in range(sides)]])
    for i in range(seg):
        for k in range(sides):
            bm.faces.new((rings[i][k], rings[(i + 1) % seg][k], rings[(i + 1) % seg][(k + 1) % sides], rings[i][(k + 1) % sides]))
    sw = merge([bm, box((0.06, 0.06, 0.06), (0, 0.0, 0)), box((0.34, 0.02, 0.03), (0, 0.01, -0.02)), box((0.03, 0.02, 0.17), (0, 0.01, -0.09)),
                cylinder_x(0.022, 0.32, (0, 0.17, 0), 12)])
    o = mesh_obj("Steering wheel", sw, [m.dash], parent); o.location = at; o.rotation_euler = (math.radians(tilt), 0, math.radians(90))
    o.rotation_euler = (math.radians(90 + tilt), 0, 0)
    smooth(o, 50)
    return o
