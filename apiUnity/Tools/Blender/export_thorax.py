"""
Anatomia AR — Respiratory thorax extraction from the Z-Anatomy Blender template.

Source  : https://github.com/Z-Anatomy/Models-of-human-anatomy (Z-Anatomy.zip -> Startup.blend)
License : CC BY-SA 4.0 (Z-Anatomy), derived from BodyParts3D (c) DBCLS, CC BY-SA 2.1 JP.
Output  : a single FBX (metres) with one mesh per anatomical structure, no materials,
          modifiers applied, curves converted, decimated for mobile, triangulated.

Usage (headless):
  Blender -b /path/to/Startup.blend --python export_thorax.py -- /abs/out/Thorax_Respiratory.fbx

Pivot conventions (consumed by Assets/_Anatomia/Scripts/Simulation):
  * Ribs            : origin = rib head (medial-most vertex of posterior half) -> rotation joint.
  * Everything else : origin = bounding-box centre.
"""
import bpy, bmesh, sys, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.abspath("Thorax_Respiratory.fbx")

ORD = ["First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh",
       "Eighth", "Ninth", "Tenth", "Eleventh", "Twelfth"]
ORDL = [o.lower() for o in ORD]

# target name -> (list of source object names, max vertex budget, pivot mode)
SPEC = {
    "Lung_R_Superior": (["Superior lobe of right lung"], 3500, "center"),
    "Lung_R_Middle":   (["Middle lobe of right lung"], 3000, "center"),
    "Lung_R_Inferior": (["Inferior lobe of right lung"], 3500, "center"),
    "Lung_L_Superior": (["Superior lobe of left lung"], 3500, "center"),
    "Lung_L_Inferior": (["Inferior lobe of left lung"], 3500, "center"),
    "Trachea":         (["Trachea"], 2400, "center"),
    "Diaphragm":       (["Diaphragm"], 6000, "center"),
    "Sternum":         (["Manubrium of sternum", "Body of sternum", "Xiphoid process"], 2500, "center"),
    "Spine_Thoracic":  (["Vertebra T%d" % i for i in range(1, 13)], 7000, "center"),
}
for i, o in enumerate(ORD):
    for side in ("l", "r"):
        S = side.upper()
        SPEC["Rib_%s_%02d" % (S, i + 1)] = (["%s rib.%s" % (o, side)], 1400, "ribhead")
        if i < 10:
            SPEC["CostalCartilage_%s_%02d" % (S, i + 1)] = (["Costal cartilage of %s rib.%s" % (ORDL[i], side)], 700, "center")

# Bronchial tree: every CURVE in the 'Bronchi' collection, joined.
bron = bpy.data.collections.get("Bronchi")
bron_names = [o.name for o in bron.all_objects if o.type == "CURVE"] if bron else []
SPEC["Bronchi"] = (bron_names, 9000, "center")

# Free the target names (e.g. the source "Trachea"/"Diaphragm" objects) so exported objects keep clean names.
for target in SPEC:
    clash = bpy.data.objects.get(target)
    if clash is not None:
        clash.name = target + "__src"

dg = bpy.context.evaluated_depsgraph_get()
out_objs = []
report = []

def evaluated_bmesh(names):
    bm = bmesh.new()
    found = []
    for n in names:
        src = bpy.data.objects.get(n + "__src") or bpy.data.objects.get(n)
        if src is None:
            continue
        ev = src.evaluated_get(dg)
        try:
            me = ev.to_mesh()
        except RuntimeError:
            continue
        if me is None or len(me.vertices) == 0:
            ev.to_mesh_clear(); continue
        me = me.copy(); ev.to_mesh_clear()
        me.transform(src.matrix_world)            # bake world transform
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        found.append(n)
    return bm, found

for target, (names, budget, pivot) in SPEC.items():
    bm, found = evaluated_bmesh(names)
    if not found:
        report.append("MISSING %s <- %s" % (target, names)); bm.free(); continue
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    me = bpy.data.meshes.new(target)
    bm.to_mesh(me); bm.free()
    me.materials.clear()
    ob = bpy.data.objects.new(target, me)
    bpy.context.scene.collection.objects.link(ob)
    before = len(me.vertices)
    if before > budget:
        dec = ob.modifiers.new("dec", "DECIMATE")
        dec.ratio = max(0.05, budget / float(before))
        dec.use_collapse_triangulate = True
    tri = ob.modifiers.new("tri", "TRIANGULATE")
    # apply modifiers
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    newme = bpy.data.meshes.new_from_object(ev)
    ob.modifiers.clear(); old = ob.data; ob.data = newme; bpy.data.meshes.remove(old); newme.name = target
    # smooth shading
    for p in newme.polygons: p.use_smooth = True
    # pivot
    vs = [v.co.copy() for v in newme.vertices]
    if pivot == "ribhead":
        cy = sum(v.y for v in vs) / len(vs)
        post = [v for v in vs if v.y >= cy] or vs          # +Y is posterior in Z-Anatomy
        piv = min(post, key=lambda v: abs(v.x))
    else:
        mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        piv = (mn + mx) * 0.5
    newme.transform(__import__("mathutils").Matrix.Translation(-piv))
    ob.location = piv
    out_objs.append(ob)
    report.append("OK %-24s src=%d verts %d -> %d tris %d" % (target, len(found), before, len(newme.vertices), len(newme.polygons)))

# Export only our objects
bpy.ops.object.select_all(action="DESELECT")
for ob in out_objs: ob.select_set(True)
bpy.context.view_layer.objects.active = out_objs[0]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=OUT, use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
    path_mode="STRIP", embed_textures=False)
for r in report: print("EXPORT|" + r)
print("EXPORT|WROTE " + OUT)
