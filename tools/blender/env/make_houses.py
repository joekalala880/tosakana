"""V20: game-ready Kinshasa compounds from the Naija Surulere Free Pack (Melange Studio, Fab Standard License).
For each house type (HouseOnly by default: the building alone, fitted to real outlines in the game) it writes <out>/<type>/<type>.fbx with
  House_LOD0  everything (shell, roof, trim, doors, windows, gate, fence, yard)        opaque materials
  Cards_LOD0  window bars, railings, security doors (alpha-masked cards, 2 tris each)  cutout materials
  House_LOD1  the opaque part decimated to 35 %
  House_LOD2  the opaque part decimated to 8 % (also the collider)
  House_LOD3  2 % (a few hundred triangles, for the far houses)
plus textures/ (capped at 2048 px) and <type>_materials.json {material: {diffuse, cutout}}.
Dropped: Graffiti (the pack's wall writing is Lagos slang, not Kinshasa) and Ceil (interior ceilings nobody sees from the street).
Run: Blender -b --factory-startup -P make_houses.py -- <pack dir> <out dir> [type ...]"""
import sys, os, json, bpy

a = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = a[0], a[1]
VARIANT = os.environ.get("NAIJA_VARIANT", "HouseOnly")   # HouseOnly: fitted to real OpenStreetMap outlines (the compound walls would spill onto neighbours)
TYPES = a[2:] or ["Bungalow_3Bed", "FaceMeIFaceYou", "Duplex", "BlockOfFlats_3Storey"]
CARD_WORDS = ("bars", "railing", "securitydoor", "card")


def tex_of(mat):
    if not mat or not mat.use_nodes:
        return None, False
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    img, alpha = None, False
    if bsdf:
        for l in mat.node_tree.links:
            if l.to_node == bsdf and l.from_node.type == "TEX_IMAGE":
                if l.to_socket.name == "Base Color":
                    img = l.from_node.image
                if l.to_socket.name == "Alpha":
                    alpha = True
    if img is None:
        img = next((n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image), None)
    return img, alpha


for T in TYPES:
    d = os.path.join(SRC, "01_Houses", T, VARIANT)
    fb = [f for f in os.listdir(d) if f.lower().endswith(".fbx")][0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, fb))
    od = os.path.join(OUT, T); td = os.path.join(od, "textures"); os.makedirs(td, exist_ok=True)
    dropped = 0
    for o in list(bpy.data.objects):
        n = o.name.lower()
        if o.type != "MESH" or "graffiti" in n or n.startswith("ceil") or "_ceil" in n:
            bpy.data.objects.remove(o, do_unlink=True); dropped += 1
    for o in bpy.data.objects:   # (apply the import transforms so joined meshes keep their places)
        o.select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)   # (doors, windows and bars share meshes: copies first)
    bpy.context.view_layer.objects.active = bpy.data.objects[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    # materials: textures (2K cap) and which are masked cards
    man = {}
    for m in bpy.data.materials:
        img, alpha = tex_of(m)
        # (by name only: newer Blender gives every material a non-opaque blend mode, and the wall atlas has an alpha link)
        cut = any(w in (m.name + " " + (img.name if img else "")).lower() for w in CARD_WORDS)
        e = {"cutout": bool(cut)}
        if img is not None:
            name = bpy.path.clean_name(os.path.splitext(img.name)[0]) + ".png"
            if img.size[0] > 2048 or img.size[1] > 2048:
                img.scale(min(2048, img.size[0]), min(2048, img.size[1]))
            img.filepath_raw = os.path.join(td, name); img.file_format = "PNG"
            try:
                img.save(); e["diffuse"] = name
            except Exception as ex:
                print("TEXFAIL", img.name, ex)
        else:
            c = m.diffuse_color; e["color"] = [round(c[0], 3), round(c[1], 3), round(c[2], 3)]
        man[m.name] = e

    def card(o):
        return any(w in o.name.lower() for w in CARD_WORDS) or bool(o.data.materials and all(s is not None and man.get(s.name, {}).get("cutout") for s in o.data.materials))

    solid = [o for o in bpy.data.objects if not card(o)]
    cards = [o for o in bpy.data.objects if card(o)]

    def join(objs, name):
        if not objs:
            return None
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.join()
        j = bpy.context.view_layer.objects.active; j.name = name; j.data.name = name
        return j

    print("NAIJA parts %s: %d solid, %d cards" % (T, len(solid), len(cards)))
    h0 = join(solid, "House_LOD0"); c0 = join(cards, "Cards_LOD0")
    if h0 is None:
        print("NAIJA %s: no solid parts, skipped" % T); continue
    lods = []
    for i, r in ((1, 0.35), (2, 0.08), (3, 0.02)):
        bpy.ops.object.select_all(action="DESELECT"); h0.select_set(True); bpy.context.view_layer.objects.active = h0
        bpy.ops.object.duplicate(); h = bpy.context.view_layer.objects.active; h.name = h.data.name = "House_LOD%d" % i
        dm = h.modifiers.new("dec", "DECIMATE"); dm.ratio = r; dm.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="dec"); lods.append(h)

    def tris(o):
        return sum(len(p.vertices) - 2 for p in o.data.polygons) if o else 0

    # origin: the middle of the footprint at ground level (the game fits each house to a real building outline)
    xs = [(h0.matrix_world @ v.co).x for v in h0.data.vertices]; ys = [(h0.matrix_world @ v.co).y for v in h0.data.vertices]
    zs = [(h0.matrix_world @ v.co).z for v in h0.data.vertices]
    ox, oy, oz = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
    for o in bpy.data.objects:
        o.location.x -= ox; o.location.y -= oy; o.location.z -= oz
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    bpy.ops.export_scene.fbx(filepath=os.path.join(od, T + ".fbx"), use_selection=False, object_types={"MESH"},
                             axis_forward="Y", axis_up="Z", bake_space_transform=True, mesh_smooth_type="FACE",
                             path_mode="STRIP", embed_textures=False, add_leaf_bones=False)
    json.dump(man, open(os.path.join(od, T + "_materials.json"), "w"), indent=1)
    print("NAIJA %s: LOD tris %d/%d/%d/%d + cards %d, %d materials (%d masked), dropped %d objects, size %.1f x %.1f x %.1f m" % (
        T, tris(h0), tris(lods[0]), tris(lods[1]), tris(lods[2]), tris(c0), len(man), sum(1 for e in man.values() if e["cutout"]), dropped,
        max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)))
