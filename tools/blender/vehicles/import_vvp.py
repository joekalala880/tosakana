"""Import one vehicle of the exported Fab Vehicle Variety Pack into Blender with its real materials, for review renders.
Run: Blender -b -P import_vvp.py -- <Hatchback|Pickup|SUV|Truck_Box|SportsCar> <out.blend> [paint r,g,b]
Textures come from ~/Tosakana_Data/vehicles/vvp_export (report.json says which texture each material slot uses).
ORM = R ambient occlusion, G roughness, B metal (Unreal's packing); OPC = opacity (glass); EMM = emissive (lights)."""
import sys, os, json, glob, math, bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
veh, out = a[0], a[1]
paint = tuple(float(x) for x in a[2].split(",")) if len(a) > 2 else None
X = os.path.expanduser("~/Tosakana_Data/vehicles/vvp_export")
rep = json.load(open(os.path.join(X, "report.json")))
tex_path = {t["name"]: t["path"] for t in rep["textures"] if t.get("ok")}
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

mesh_name = next((n for n in rep["meshes"] if n[3:] == veh), None) or "SM_" + veh   # (SM_ static meshes: the skeletal export crashes headless)
fbx = os.path.join(X, "meshes", mesh_name + ".fbx")
bpy.ops.import_scene.fbx(filepath=fbx, use_anim=False, ignore_leaf_bones=True, automatic_bone_orientation=True)
slots = {s["slot"]: s["material"] for s in rep["meshes"].get(mesh_name, {}).get("slots", [])}


def img(name, color):
    p = tex_path.get(name)
    if not p or not os.path.exists(p):
        return None
    im = bpy.data.images.load(p, check_existing=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    return im


def find(texs, *keys):
    for k, v in texs.items():
        kk = (k + " " + (v or "")).lower()
        if v and any(x in kk for x in keys):
            return v
    return None


# The body, interior and underside are plain Unreal materials with their textures wired inside (no parameters in the report):
# which texture set each one uses, per vehicle ("{}" = Diffuse / Normal / ORM / EMM ...)
SETS = {
    "Hatchback": {"body": "TX_Hatchback_{}_0", "interior": "TX_Hatchback_{}_1", "under": "TX_Hatchback_{}"},
    "Pickup": {"body": "TX_Pickup_{}", "interior": "TX_Pickup_Interior_{}", "under": "TX_Pickup_{}_1"},
    "SportsCar": {"body": "TX_SportsCar_Exterior_{}", "interior": "TX_SportsCar_Interior_{}", "under": "TX_SportsCar_Underside_{}", "glass": "TX_SportsCar_Glass_{}"},
    "Truck_Box": {"body": "TX_Truck_Exterior_{}", "interior": "TX_Truck_Interior_{}", "chassis": "TX_Truck_Chassis_{}", "box": "TX_Truck_Box_{}"},
    "SUV": {"body": "TX_SUV_Main_{}", "interior": "TX_SUV_Details_{}", "under": "TX_SUV_Undercar_{}"},
}
KINDS = {"diffuse": ["Diffuse", "BaseColor"], "orm": ["ORM"], "normal": ["Normal"], "emm": ["EMM", "Emissive"], "opc": ["OPC"]}


def textures_for(matname, info):
    if info and info.get("textures"):
        return info["textures"]
    n = matname.lower()
    for key, base in SETS.get(veh, {}).items():
        if key in n:
            out = {}
            for kind, words in KINDS.items():
                for w in words:
                    if base.format(w) in tex_path:
                        out[kind] = base.format(w); break
            return out
    return {}


def build(mat, info):
    mat.use_nodes = True
    nt = mat.node_tree; nt.nodes.clear()
    outn = nt.nodes.new("ShaderNodeOutputMaterial"); b = nt.nodes.new("ShaderNodeBsdfPrincipled"); b.location = (-300, 0)
    nt.links.new(b.outputs[0], outn.inputs[0])
    texs = textures_for(mat.name, info); vecs = (info or {}).get("vectors", {})
    name = (mat.name + " " + str((info or {}).get("name"))).lower()

    def tnode(n, color, loc):
        im = img(n, color)
        if im is None:
            return None
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; t.location = loc
        return t
    d = tnode(find(texs, "diffuse", "albedo", "basecolor", "base color", "color"), True, (-900, 300))
    if d:
        col = d.outputs["Color"]
        tint = next((v for k, v in vecs.items() if any(x in k.lower() for x in ("paint", "tint", "body", "color"))), None)
        if paint and ("body" in name or "paint" in name):
            tint = list(paint) + [1]
        if tint:
            m = nt.nodes.new("ShaderNodeMix"); m.data_type = "RGBA"; m.blend_type = "MULTIPLY"; m.inputs[0].default_value = 1.0
            m.inputs[7].default_value = tuple(tint[:3]) + (1,); nt.links.new(col, m.inputs[6]); col = m.outputs[2]
        nt.links.new(col, b.inputs["Base Color"])
    orm = tnode(find(texs, "orm", "rma", "mask", "occlusion"), False, (-900, 0))
    if orm:
        sp = nt.nodes.new("ShaderNodeSeparateColor"); sp.location = (-600, 0); nt.links.new(orm.outputs["Color"], sp.inputs[0])
        nt.links.new(sp.outputs[1], b.inputs["Roughness"]); nt.links.new(sp.outputs[2], b.inputs["Metallic"])
    nm = tnode(find(texs, "normal", "_n"), False, (-900, -300))
    if nm:
        nn = nt.nodes.new("ShaderNodeNormalMap"); nn.location = (-600, -300)
        nt.links.new(nm.outputs["Color"], nn.inputs["Color"]); nt.links.new(nn.outputs[0], b.inputs["Normal"])
    em = tnode(find(texs, "emm", "emiss", "emit"), True, (-900, -600))
    if em:
        nt.links.new(em.outputs["Color"], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 0.5
    op = tnode(find(texs, "opc", "opacity", "alpha"), False, (-900, -800))
    if "glass" in name or "window" in name or op:
        b.inputs["Transmission Weight"].default_value = 1.0; b.inputs["Roughness"].default_value = 0.03
        b.inputs["Base Color"].default_value = (0.55, 0.6, 0.6, 1)
        if op:
            nt.links.new(op.outputs["Color"], b.inputs["Alpha"])
    if "body" in name or "paint" in name:
        b.inputs["Coat Weight"].default_value = 0.6; b.inputs["Coat Roughness"].default_value = 0.06
    return {"diffuse": bool(d), "orm": bool(orm), "normal": bool(nm), "emissive": bool(em), "opacity": bool(op)}


used = {}
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    for ms in o.material_slots:
        if ms.material and ms.material.name not in used:
            key = ms.material.name.split(".")[0]
            info = slots.get(key) or next((v for k, v in slots.items() if v and (v["name"] == key or key in k or k in key)), None)
            used[ms.material.name] = (info["name"] if info else None, build(ms.material, info))

# stand it on the ground at the origin, length along Y
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.context.view_layer.update()
pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
roots = [o for o in bpy.data.objects if o.parent is None]
if (hi - lo).x > (hi - lo).y:
    for r in roots:
        r.rotation_euler.z += math.radians(90)
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
c = (lo + hi) / 2
for r in roots:
    r.location -= Vector((c.x, c.y, lo.z))
d = hi - lo
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
print("VVP {}: {} meshes, {} triangles, size {:.2f} x {:.2f} x {:.2f} m".format(veh, len(meshes), tris, d.x, d.y, d.z))
for k, v in used.items():
    print("VVP material", k, "->", v)
bpy.ops.wm.save_as_mainfile(filepath=out)
