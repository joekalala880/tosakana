"""Render the review views of a vehicle .blend: front, rear, sides, three-quarters, wheel close-up, a door open,
and the interior. Run: Blender -b <vehicle.blend> -P render_views.py -- <out dir> [samples]"""
import sys, os, math, bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]; samples = int(args[1]) if len(args) > 1 else 96
os.makedirs(out, exist_ok=True)
S = bpy.context.scene
TEX = os.path.expanduser("~/Tosakana/Assets/Textures/PolyHaven/")

# renderer: Cycles on the GPU (Metal), denoised
S.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences
try:
    prefs.compute_device_type = "METAL"; prefs.get_devices()
    for d in prefs.devices: d.use = True
    S.cycles.device = "GPU"
except Exception as e:
    print("GPU not available:", e)
S.cycles.samples = samples; S.cycles.use_denoising = True
S.render.resolution_x, S.render.resolution_y = 1600, 900
S.view_settings.view_transform = "AgX"; S.view_settings.look = "AgX - Medium High Contrast"

# sky (the project's Poly Haven HDRI) and the sun
w = bpy.data.worlds.new("Sky"); S.world = w; w.use_nodes = True
nt = w.node_tree; bg = nt.nodes["Background"]
env = nt.nodes.new("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(TEX + "sky_hdri.hdr")
nt.links.new(env.outputs["Color"], bg.inputs["Color"]); bg.inputs["Strength"].default_value = 1.0
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); S.collection.objects.link(sun)
sun.data.energy = 3.5; sun.data.angle = math.radians(1.0); sun.data.color = (1.0, 0.95, 0.86)
sun.rotation_euler = (math.radians(50), 0, math.radians(35))

# the ground: Kinshasa asphalt
me = bpy.data.meshes.new("Ground"); me.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
me.uv_layers.new(); [setattr(l, "uv", (v.co.x / 3, v.co.y / 3)) for l, v in zip(me.uv_layers[0].data, [me.vertices[i] for i in [lp.vertex_index for lp in me.loops]])]
g = bpy.data.objects.new("Ground", me); S.collection.objects.link(g)
gm = bpy.data.materials.new("Asphalt"); gm.use_nodes = True; gb = gm.node_tree.nodes["Principled BSDF"]
ti = gm.node_tree.nodes.new("ShaderNodeTexImage"); ti.image = bpy.data.images.load(TEX + "asphalt_02_albedo.jpg")
gm.node_tree.links.new(ti.outputs["Color"], gb.inputs["Base Color"]); gb.inputs["Roughness"].default_value = 0.85
me.materials.append(gm)

target = bpy.data.objects.new("Target", None); S.collection.objects.link(target)
cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera")); S.collection.objects.link(cam); S.camera = cam
tr = cam.constraints.new("TRACK_TO"); tr.target = target; tr.track_axis = "TRACK_NEGATIVE_Z"; tr.up_axis = "UP_Y"


def shot(name, at, look, lens=50):
    S.view_settings.exposure = 1.6 if "interior" in name else 0.0
    cam.location = at; target.location = look; cam.data.lens = lens
    S.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("VIEW", name)


# frame every vehicle by its own size (the views were set for a 3.9 m, 1.5 m car: scale them)
pts = [o.matrix_world @ Vector(c) for o in bpy.data.objects if o.type == "MESH" and o.name != "Ground" for c in o.bound_box]
L = max(p.y for p in pts) - min(p.y for p in pts); Hh = max(p.z for p in pts)
kL, kH = max(L / 3.9, 0.6), max(Hh / 1.5, 0.6)
FLIP = float(os.environ.get("VEH_FRONT", "1"))   # -1 when a model's front points to -Y
def sc(v, look=False):
    x, y, z = v
    return (x * kL, y * kL * FLIP, z * (kH if look else max(kH, 1.0)))
views = [
    ("01_front_three_quarter", (3.7, 5.0, 1.35), (0, 0.1, 0.62), 50),
    ("02_rear_three_quarter", (-3.7, -5.0, 1.45), (0, -0.1, 0.65), 50),
    ("03_side", (7.0, 0.0, 0.95), (0, 0, 0.68), 50),
    ("04_front", (0.0, 7.0, 0.95), (0, 0, 0.62), 50),
    ("05_rear", (0.0, -7.0, 1.0), (0, 0, 0.65), 50),
    ("06_wheel_close", (2.1, 2.5, 0.5), (0.75, 1.25, 0.32), 65),
    ("07_interior_from_back_seat", (0.15, -0.85, 1.12), (-0.25, 1.3, 0.85), 20),
]
for n, at, look, lens in views:
    if "interior" in n or "wheel" in n:
        at = (at[0] * max(kL, 1) ** 0.5, at[1] * kL * FLIP, at[2] * kH); look = (look[0] * kL ** 0.5, look[1] * kL * FLIP, look[2] * kH)
        shot(n, at, look, lens)
    else:
        shot(n, sc(at), sc(look, True), lens)

# a front door open, seen from the driver's side
door = bpy.data.objects.get("Door FL")
if door:
    door.rotation_euler = (0, 0, math.radians(-62))
    shot("08_door_open", (-3.6, 2.4, 1.4), (-0.5, 0.2, 0.75), 40)
    shot("09_interior_through_door", (-1.9, 0.55, 1.15), (0.1, 0.45, 0.75), 30)
