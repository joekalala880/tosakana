"""Export the Fab "Vehicle Variety Pack" (Switchboard Studios, Fab Standard License) out of Unreal for Tosakana:
skeletal + static meshes -> FBX, textures -> TGA, and a JSON of every material slot with its texture parameters.
Run: UnrealEditor-Cmd TosakanaVehicles.uproject -ExecutePythonScript=<this file> -unattended -nosplash -nullrhi
Output: ~/Tosakana_Data/vehicles/vvp_export (outside the public repo: bought / licensed assets never go in git)."""
import os, json, unreal

OUT = os.path.expanduser("~/Tosakana_Data/vehicles/vvp_export")
ROOT = "/Game/VehicleVarietyPack"
os.makedirs(os.path.join(OUT, "meshes"), exist_ok=True)
reg = unreal.AssetRegistryHelpers.get_asset_registry()
assets = reg.get_assets_by_path(ROOT, recursive=True)
report = {"meshes": {}, "textures": []}


def export(obj, path):
    t = unreal.AssetExportTask()
    t.object = obj; t.filename = path; t.automated = True; t.prompt = False; t.replace_identical = True
    if path.endswith(".fbx"):
        o = unreal.FbxExportOption(); o.ascii = False; o.collision = False; o.level_of_detail = True; o.vertex_color = True
        o.export_morph_targets = True; o.export_preview_mesh = False; o.fbx_export_compatibility = unreal.FbxExportCompatibility.FBX_2020
        t.options = o
    ok = unreal.Exporter.run_asset_export_task(t)
    unreal.log("VVP export {} -> {}: {}".format(obj.get_name(), path, ok))
    return ok


def mat_info(mi):
    d = {"name": mi.get_name(), "parent": None, "textures": {}, "scalars": {}, "vectors": {}}
    if isinstance(mi, unreal.MaterialInstance):
        d["parent"] = mi.get_editor_property("parent").get_name() if mi.get_editor_property("parent") else None
        for p in mi.get_editor_property("texture_parameter_values"):
            d["textures"][str(p.parameter_info.name)] = p.parameter_value.get_name() if p.parameter_value else None
        for p in mi.get_editor_property("scalar_parameter_values"):
            d["scalars"][str(p.parameter_info.name)] = p.parameter_value
        for p in mi.get_editor_property("vector_parameter_values"):
            c = p.parameter_value; d["vectors"][str(p.parameter_info.name)] = [c.r, c.g, c.b, c.a]
    return d


for a in assets:
    cls = str(a.asset_class_path.asset_name)
    name = str(a.asset_name)
    obj = None
    if cls == "StaticMesh" or (cls == "SkeletalMesh" and os.environ.get("VVP_SKELETAL")):   # (skeletal export crashes with -nullrhi; the SM_ meshes are the same bodies)
        obj = unreal.load_asset(str(a.package_name))
        export(obj, os.path.join(OUT, "meshes", name + ".fbx"))
        slots = []
        if cls == "SkeletalMesh":
            for m in obj.get_editor_property("materials"):
                slots.append({"slot": str(m.material_slot_name), "material": mat_info(m.material_interface) if m.material_interface else None})
            lods = obj.get_lod_num() if hasattr(obj, "get_lod_num") else None
        else:
            for m in obj.get_editor_property("static_materials"):
                slots.append({"slot": str(m.material_slot_name), "material": mat_info(m.material_interface) if m.material_interface else None})
            lods = obj.get_num_lods()
        b = obj.get_bounds() if hasattr(obj, "get_bounds") else None
        report["meshes"][name] = {"class": cls, "lods": lods, "slots": slots,
                                  "bounds_cm": [b.box_extent.x * 2, b.box_extent.y * 2, b.box_extent.z * 2] if b else None}
    elif cls == "Texture2D":
        obj = unreal.load_asset(str(a.package_name))
        rel = str(a.package_path).replace(ROOT, "").strip("/")
        p = os.path.join(OUT, "textures", rel, name + ".tga")
        os.makedirs(os.path.dirname(p), exist_ok=True)
        ok = os.path.exists(p) or export(obj, p)
        report["textures"].append({"name": name, "path": p, "ok": bool(ok), "size": [obj.blueprint_get_size_x(), obj.blueprint_get_size_y()],
                                   "srgb": obj.get_editor_property("srgb")})

# V20: the rider animations ("Motorcycle Interaction Animset FREE", SpectraMotions, Fab Standard License) -> FBX with their skeleton,
# for Unity's Humanoid retargeting onto Joel (mount, ride, lean, brake, dismount)
with open(os.path.join(OUT, "report.json"), "w") as f:   # (saved before the animations too, in case those crash the headless editor)
    json.dump(report, f, indent=1, default=str)
MOTO = os.path.expanduser("~/Tosakana_Data/anim_src/moto_rider")
os.makedirs(MOTO, exist_ok=True)
report["moto_anims"] = []
for a in reg.get_assets_by_path("/Game/MotoInteractionAnims", recursive=True):
    cls = str(a.asset_class_path.asset_name)
    if cls in ("AnimSequence", "SkeletalMesh", "StaticMesh"):
        obj = unreal.load_asset(str(a.package_name))
        sub = "anims" if cls == "AnimSequence" else "meshes"
        os.makedirs(os.path.join(MOTO, sub), exist_ok=True)
        p = os.path.join(MOTO, sub, str(a.asset_name) + ".fbx")
        ok = os.path.exists(p) or (cls == "AnimSequence" or cls == "StaticMesh") and export(obj, p)
        report["moto_anims"].append({"name": str(a.asset_name), "class": cls, "path": str(a.package_name), "ok": bool(ok),
                                     "length": obj.get_play_length() if cls == "AnimSequence" else None})

with open(os.path.join(OUT, "report.json"), "w") as f:
    json.dump(report, f, indent=1, default=str)
unreal.log("VVP DONE: {} meshes, {} textures -> {}".format(len(report["meshes"]), len(report["textures"]), OUT))
