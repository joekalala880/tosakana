"""The Kinshasa yellow taxi: a small five-door hatchback (an original design, proportions of the city's typical
Japanese compact). Run: Blender -b -P taxi.py -- <out.blend>"""
import sys, os, math, bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carkit as K
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.expanduser("~/Tosakana_Data/vehicles/taxi.blend")
K.clear_scene()

# stations: (y, bottom z, belt z, top z, body half-width, top half-width), front (+y) to back
KEYS = [
    (1.96, 0.30, 0.58, 0.60, 0.62, 0.54),
    (1.85, 0.22, 0.66, 0.70, 0.80, 0.70),
    (1.72, 0.20, 0.72, 0.76, 0.83, 0.74),
    (1.25, 0.20, 0.84, 0.88, 0.845, 0.80),
    (1.15, 0.20, 0.87, 0.91, 0.845, 0.80),
    (0.55, 0.20, 0.92, 1.47, 0.845, 0.66),
    (-0.10, 0.20, 0.95, 1.51, 0.85, 0.665),
    (-1.02, 0.20, 0.98, 1.48, 0.85, 0.65),
    (-1.30, 0.21, 0.99, 1.44, 0.845, 0.63),
    (-1.80, 0.24, 0.98, 1.05, 0.82, 0.70),
    (-1.88, 0.26, 0.90, 0.94, 0.80, 0.72),
    (-1.96, 0.32, 0.82, 0.84, 0.70, 0.64),
]
YS = [1.96, 1.92, 1.85, 1.72, 1.55, 1.25, 1.15, 0.86, 0.55, 0.2, -0.1, -0.5, -1.02, -1.22, -1.30, -1.55, -1.80, -1.88, -1.93, -1.96]
AXLE_F, AXLE_R, AXLE_Z, WHEEL_R, TRACK_X = 1.25, -1.22, 0.29, 0.29, 0.745
C = K
side_cols = (C.LOWDOOR, C.UPDOOR, C.GLASS_LO, C.GLASS_HI)
glass_cols = (C.GLASS_LO, C.GLASS_HI)
top_cols = (C.ROOF_EDGE, C.ROOF_C)

REG = {
    "door_f": lambda c, s, y: (c in (C.LOWDOOR, C.UPDOOR) and -0.1 < y < 0.86) or (c in glass_cols and -0.1 < y < 1.15),
    "door_r": lambda c, s, y: c in side_cols and -1.02 < y < -0.1,
    "hatch": lambda c, s, y: c in top_cols and y < -1.30,
    "win_f": lambda c, s, y: c in glass_cols and -0.1 < y < 1.15,
    "win_r": lambda c, s, y: c in glass_cols and -1.02 < y < -0.1,
    "win_q": lambda c, s, y: c in glass_cols and -1.30 < y < -1.02,
    "windscreen": lambda c, s, y: c in top_cols and 0.55 < y < 1.15,
    "rear_glass": lambda c, s, y: c in top_cols and -1.80 < y < -1.30,
    "bumper_f": lambda c, s, y: c in (C.UNDER, C.ROCKER, C.LOWDOOR) and y > 1.72,
    "bumper_r": lambda c, s, y: c in (C.UNDER, C.ROCKER, C.LOWDOOR) and y < -1.80,
    "headlight": lambda c, s, y: c in (C.UPDOOR, C.GLASS_LO) and y > 1.72,
    "taillight": lambda c, s, y: c in (C.UPDOOR, C.GLASS_LO) and y < -1.80,
}


def part(c, s, y):
    if REG["door_f"](c, s, y): return 1 if s > 0 else 2
    if REG["door_r"](c, s, y): return 3 if s > 0 else 4
    if REG["hatch"](c, s, y): return 5
    return 0


paint = K.worn_paint("Taxi yellow", (0.93, 0.66, 0.02), wear=0.45, rust=0.35)
silver = K.principled("Bumper silver (replacement)", (0.62, 0.63, 0.65), rough=0.35, metal=0.2, coat=0.4)
M = K.Mats(paint, bumper_rear=silver)
MATS = ["paint", "glass", "trim", "gap", "headlight", "taillight", "bumper_f", "bumper_r"]
mat_objs = [M.paint, M.glass, M.trim, M.gap, M.headlight, M.taillight, M.bumper_f, M.bumper_r]
# (region, thickness, depth, ring material, inner material); doors and tailgate first (the thin gaps), then glass, then lights
INSETS = [("door_f", 0.004, -0.006, "gap", None), ("door_r", 0.004, -0.006, "gap", None), ("hatch", 0.004, -0.006, "gap", None),
          ("bumper_f", 0.004, -0.004, "gap", "bumper_f"), ("bumper_r", 0.004, -0.004, "gap", "bumper_r"),
          ("win_f", 0.022, -0.012, "trim", "glass"), ("win_r", 0.022, -0.012, "trim", "glass"), ("win_q", 0.03, -0.012, "trim", "glass"),
          ("windscreen", 0.03, -0.01, "trim", "glass"), ("rear_glass", 0.03, -0.01, "trim", "glass"),
          ("headlight", 0.012, -0.012, "trim", "headlight"), ("taillight", 0.01, -0.008, "trim", "taillight")]

root = K.link(bpy.data.objects.new("Taxi", None))
bm = K.build_body(KEYS, YS, REG, MATS, part, INSETS)
body = K.mesh_obj("Body", bm, mat_objs, root)
sub = body.modifiers.new("smooth", "SUBSURF"); sub.levels = 2; sub.render_levels = 2; K.apply_modifiers(body)
for ay in (AXLE_F, AXLE_R):
    K.arch_cut(body, ay, AXLE_Z, 0.335, 0.57, 1.05)
K.smooth(body, 38)
K.make_glass_interior_shell(body, M)
doors = K.split_parts(body, {1: "Door FR", 2: "Door FL", 3: "Door RR", 4: "Door RL", 5: "Tailgate"},
                      {1: (0.85, 0.88, 0.6), 2: (-0.85, 0.88, 0.6), 3: (0.85, -0.1, 0.6), 4: (-0.85, -0.1, 0.6), 5: (0.0, -1.31, 1.43)})

# wheels, arch liners, springs
for ay, front in ((AXLE_F, True), (AXLE_R, False)):
    for s in (1, -1):
        K.wheel(("Wheel F" if front else "Wheel R") + ("R" if s > 0 else "L"), (s * TRACK_X, ay, AXLE_Z), s, M, root, front=front)
        K.arch_liner("Arch liner", ay, AXLE_Z, 0.345, 0.57, 0.83, s, M.liner, root)

# exterior details
for s in (1, -1):
    sx = "R" if s > 0 else "L"
    mir = K.mesh_obj("Mirror " + sx, K.merge([K.box((0.07, 0.13, 0.095), (s * 0.06, 0, 0), bevel=0.025), K.box((0.05, 0.05, 0.03), (0, 0.02, -0.03))]), [M.trim], root)
    mir.location = (s * 0.86, 1.07, 0.97); mir.rotation_euler = (0, 0, math.radians(-8 * s))
    glass = K.mesh_obj("Mirror glass " + sx, K.box((0.005, 0.11, 0.075), (s * 0.06, -0.068, 0)), [M.mirror], mir)
    glass.rotation_euler = (0, 0, math.radians(90))
    glass.location = (0, 0, 0)
    fd = doors[1 if s > 0 else 2]; rd = doors[3 if s > 0 else 4]
    for d, y, z in ((fd, 0.3, 0.80), (rd, -0.72, 0.82)):
        h = K.mesh_obj("Handle", K.box((0.02, 0.12, 0.028), bevel=0.008), [M.paint], d)
        h.location = Vector((s * 0.862, y, z)) - d.location
    # the taxi sticker on the front doors (our own design: not the city's)
    stk = K.mesh_obj("Taxi sticker " + sx, K.merge([K.box((0.003, 0.26, 0.12), (0, 0, 0)), ]), [M.plate], fd)
    stk.location = Vector((s * 0.861, 0.42, 0.72)) - fd.location
    band = K.mesh_obj("Sticker band", K.box((0.004, 0.26, 0.03), (0, 0, 0.045)), [M.sticker_blue], stk)
    K.text_mesh("TAXI  1458 KN", 0.035, (s * 0.003, 0, -0.012), (math.radians(90), 0, math.radians(90 * s)), M.ink, stk, "Sticker text")
for y, z, d in ((1.975, 0.42, "front"), (-1.975, 0.56, "rear")):
    p = K.mesh_obj("Plate " + d, K.box((0.33, 0.006, 0.11), bevel=0.004), [M.plate], root if d == "front" else doors[5])
    p.location = Vector((0, y, z)) - (doors[5].location if d == "rear" else Vector((0, 0, 0)))
    K.text_mesh("4271 BX 01", 0.06, (0, 0.004 if d == "front" else -0.004, 0), (math.radians(90), 0, math.pi if d == "front" else 0), M.ink, p, "Plate text")
gr = [K.box((0.62, 0.02, 0.075), (0, 0, 0), bevel=0.01)] + [K.box((0.58, 0.012, 0.008), (0, 0.008, z)) for z in (-0.022, 0.0, 0.022)]
K.mesh_obj("Grille", K.merge(gr), [M.trim], root).location = (0, 1.955, 0.47)
for x, a in ((-0.3, 8), (0.25, 4)):
    w = K.mesh_obj("Wiper", K.box((0.45, 0.012, 0.01)), [M.trim], root); w.location = (x, 1.12, 0.925); w.rotation_euler = (math.radians(-40), 0, math.radians(a))
rw = K.mesh_obj("Rear wiper", K.box((0.34, 0.01, 0.01)), [M.trim], doors[5]); rw.location = Vector((0.05, -1.66, 1.05)) - doors[5].location; rw.rotation_euler = (math.radians(55), 0, math.radians(-12))
K.mesh_obj("Exhaust", K.cylinder_x(0.025, 0.25, (0, 0, 0), 12), [M.metal], root).location = (-0.45, -1.93, 0.22)
bpy.data.objects["Exhaust"].rotation_euler = (0, 0, math.radians(90))

# interior
floor = K.mesh_obj("Cabin floor", K.box((1.5, 2.5, 0.02), (0, -0.1, 0.28)), [M.interior], root)
dash = K.mesh_obj("Dashboard", K.merge([K.box((1.52, 0.42, 0.2), (0, 0.98, 0.80), bevel=0.06), K.box((0.32, 0.14, 0.09), (-0.37, 0.82, 0.92), bevel=0.03),
                                       K.box((0.22, 0.3, 0.32), (0, 0.72, 0.56), bevel=0.04)]), [M.dash], root)
K.steering_wheel((-0.37, 0.66, 0.86), M, root)
K.seat((-0.37, 0.05, 0.40), 0.5, M, root, name="Seat driver")
K.seat((0.37, 0.05, 0.40), 0.5, M, root, name="Seat passenger")
K.seat((0.0, -0.88, 0.40), 1.32, M, root, bench=True, name="Rear bench")
K.mesh_obj("Gear lever", K.merge([K.box((0.02, 0.02, 0.16), (0, 0, 0.08)), K.box((0.045, 0.045, 0.045), (0, 0, 0.17), bevel=0.02)]), [M.dash], root).location = (0, 0.55, 0.62)
K.mesh_obj("Parcel shelf", K.box((1.4, 0.45, 0.02), (0, -1.45, 0.92)), [M.interior], root)

os.makedirs(os.path.dirname(out), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=out)
tris = sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
print("TAXI built:", len([o for o in bpy.data.objects if o.type == "MESH"]), "meshes,", tris, "faces ->", out)
