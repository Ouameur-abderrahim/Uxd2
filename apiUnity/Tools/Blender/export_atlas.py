"""
Anatomia — full-body atlas extraction from the Z-Anatomy Blender template.

Source  : https://github.com/Z-Anatomy/Models-of-human-anatomy (Z-Anatomy.zip -> Startup.blend)
License : CC BY-SA 4.0 (Z-Anatomy), derived from BodyParts3D (c) DBCLS, CC BY-SA 2.1 JP.
Output  : one FBX per anatomical system (metres, shared world frame) + atlas_manifest.json
          listing every exported mesh, its organ id, part, source objects and triangle count.

Usage (headless):
  Blender -b /path/to/Startup.blend --python export_atlas.py -- /abs/out/dir [system ...]

Mesh naming  : "<organId>__<part>"   part = L | R | C | explicit name (e.g. RA, superior, L03)
Grouping     : RULES are evaluated in order, first match wins. Objects of a source collection
               that match no rule fall back to a region group (head / neck / trunk / upper limb /
               lower limb) so every visible structure of the atlas is kept, never invented.
Pivots       : ribs -> rib head (rotation joint used by the breathing simulation);
               everything else -> bounding-box centre.
"""
import bpy, bmesh, sys, os, re, json
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = argv[0] if argv else os.path.abspath("atlas_out")
ONLY = set(argv[1:])

# ----------------------------------------------------------------------------- budgets
# Target triangle budget per system (after decimation). Systems are separate FBX files so a
# device only renders the systems the user shows.
BUDGET = {
    "skeletal": 150000, "muscular": 170000, "respiratory": 45000, "cardiovascular": 70000,
    "nervous": 90000, "digestive": 50000, "urinary": 14000, "reproductive": 12000,
    "endocrine": 12000, "lymphatic": 30000, "integumentary": 70000, "sensory": 30000,
}
MIN_TRIS = 300          # never decimate a mesh below this

# ----------------------------------------------------------------------------- filters
SKIP_COLLECTIONS = ("2:",)                     # muscular insertion overlays
SKIP_NAME = re.compile(r"(\.(j|g|i|t)$)|(\.(j|g)\.\d+$)", re.I)
SKIP_ANY = re.compile(
    r"(?i)fascia|bursa|tendon sheath|retinacul|white matter of telencephalon|(?<!Caudate )(?<!Lentiform )nucleus|nuclei|tract$|"
    r"fasciculus|horn of spinal|intermediate substance|reticular process|falx|tentorium|choroid plexus|"
    r"(Lateral|Third|Fourth) ventricle$|aqueduct|central canal|septum pellucidum|commissure|stria |habenula|"
    r"pleura|peritone|omentum|mesocolon|meso-appendix|taenia|mucosa of stomach|segment of liver|"
    r"equator of|meridians of|axis of eyeball|^lat_fis|sulcus interm|regions of human body|"
    r"eyelashes|pubic hairs")
# Child-safe export (the app targets 10–15 year olds): external genitalia and the structures that
# would outline them (genital skin, penile urethra/vessels/nerves, perineal muscles) are not exported.
CHILD_SAFE = True
CHILD_SAFE_SKIP = re.compile(
    r"(?i)penis|glans|corpus cavernosum|corpus spongiosum|testis|testes|testicular|epididym|scrot|urethra|"
    r"urogenital region|anal region|pubic hair|bulbospongiosus|ischiocavernosus|cremaster|dartos|"
    r"external genitalia|perine")
# Note: the heart ventricles are protected below (they end with "ventricle").
KEEP_ANYWAY = re.compile(r"(?i)^$")

# ----------------------------------------------------------------------------- rules
# (system, organ, part or None, collection prefix or None, regex)
ORD = ["First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth",
       "Tenth", "Eleventh", "Twelfth"]
R = []
def rule(system, organ, rx, coll=None, part=None):
    R.append((system, organ, part, coll, re.compile(rx, re.I)))

# --- respiratory (claims laryngeal cartilages from the skeleton, diaphragm from the muscles)
rule("respiratory", "lung_right", r"^Superior lobe of right lung$", "8", "superior")
rule("respiratory", "lung_right", r"^Middle lobe of right lung$", "8", "middle")
rule("respiratory", "lung_right", r"^Inferior lobe of right lung$", "8", "inferior")
rule("respiratory", "lung_left", r"^Superior lobe of left lung$", "8", "superior")
rule("respiratory", "lung_left", r"^Inferior lobe of left lung$", "8", "inferior")
rule("respiratory", "trachea", r"^Trachea$", "8", "C")
rule("respiratory", "bronchi", r"bronch", "8", "C")
rule("respiratory", "larynx", r"^(Thyroid cartilage|Cricoid cartilage|Arytenoid cartilage|Corniculate cartilage|Epiglottis)", None)
rule("respiratory", "nasal_cavity", r"(Mucosa of nasal cavity|nasal cartilage|alar cartilage|Septal cartilage|Nasopharynx)", None)
rule("respiratory", "diaphragm", r"^Diaphragm$", "4", "C")

# --- skeletal (named organs; ribs individually for the breathing rig)
rule("digestive", "teeth", r"(incisor|canine|premolar|molar|tooth)", "1")
for i, o in enumerate(ORD):
    for s in ("l", "r"):
        rule("skeletal", "ribs", r"^%s rib\.%s$" % (o, s), "1", "%s%02d" % (s.upper(), i + 1))
        if i < 10:
            rule("skeletal", "costal_cartilage", r"^Costal cartilage of %s rib\.%s$" % (o.lower(), s), "1", "%s%02d" % (s.upper(), i + 1))
rule("skeletal", "sternum", r"^(Manubrium of sternum|Body of sternum|Xiphoid process)$", "1", "C")
rule("skeletal", "spine", r"^(Vertebra C|Atlas|Axis|C[3-7]\b)", "1", "cervical")
rule("skeletal", "spine", r"^(Vertebra T\d|T\d+\b)", "1", "thoracic")
rule("skeletal", "spine", r"^(Vertebra L\d|L[1-5]\b)", "1", "lumbar")
rule("skeletal", "pelvis", r"^(Sacrum|Coccyx|Hip bone)", "1")
rule("skeletal", "skull", r"(frontal bone|parietal bone|occipital bone|temporal bone|sphenoid|ethmoid|vomer|nasal bone|lacrimal bone|zygomatic|maxilla|palatine bone|nasal concha|cranium)", "1")
rule("skeletal", "mandible", r"^Mandible", "1", "C")
rule("skeletal", "hyoid", r"^Hyoid", "1", "C")
rule("skeletal", "clavicle", r"^Clavicle", "1")
rule("skeletal", "scapula", r"^Scapula", "1")
rule("skeletal", "humerus", r"^Humerus", "1")
rule("skeletal", "radius", r"^Radius", "1")
rule("skeletal", "ulna", r"^Ulna", "1")
rule("skeletal", "hand_bones", r"(Scaphoid|Lunate|Triquetrum|Pisiform|Trapezium|Trapezoid|Capitate|Hamate|metacarpal|of hand|of finger|of thumb|phalanx.*hand|Sesamoid bones? of hand)", "1")
rule("skeletal", "femur", r"^Femur", "1")
rule("skeletal", "patella", r"^Patella", "1")
rule("skeletal", "tibia", r"^Tibia", "1")
rule("skeletal", "fibula", r"^Fibula", "1")
rule("skeletal", "foot_bones", r"(Talus|Calcaneus|Navicular|Cuboid|cuneiform|metatarsal|of foot|phalanx.*foot|Sesamoid bones? of foot)", "1")
rule("skeletal", "joints", r".", "3")

# --- digestive (teeth live in the skeleton collection of the source)
rule("digestive", "mouth", r"^(Tongue|Gingiva|Uvula|Soft palate|Palate)", "8")
rule("digestive", "salivary_glands", r"(Parotid|Sublingual|Submandibular) (gland|duct)|Accessory parotid", "8")
rule("digestive", "pharynx", r"^(Oropharynx|Laryngopharynx)$", "8", "C")
rule("digestive", "oesophagus", r"^Oesophagus", "8", "C")
rule("digestive", "stomach", r"^Stomach$", "8", "C")
rule("digestive", "small_intestine", r"^(Duodenum|Jejunum|Ileum)", "8", "C")
rule("digestive", "large_intestine", r"(colon|appendix|caecum|rectum)", "8", "C")
rule("digestive", "liver", r"^Liver$", "8", "C")
rule("digestive", "gallbladder", r"^(Gallbladder|Bile duct)", "8", "C")
rule("digestive", "pancreas", r"^(Pancreas|Pancreatic duct|Accessory pancreatic duct)$", "8", "C")

# --- urinary / reproductive / endocrine
rule("urinary", "kidneys", r"^(Kidney|Renal pelvis)", "8")
rule("urinary", "ureters", r"^Ureter", "8")
rule("urinary", "bladder", r"^Urinary bladder", "8", "C")
rule("urinary", "urethra", r"^Urethra", "8", "C")
rule("reproductive", "testes", r"^(Testis|Epididymis)", "8")
rule("reproductive", "genital_ducts", r"^(Ductus deferens|Seminal gland|Ejaculatory duct)", "8")
rule("reproductive", "prostate", r"^Prostate", "8", "C")
rule("reproductive", "penis", r"^(Glans penis|Corpus cavernosum|Corpus spongiosum)", "8", "C")
rule("endocrine", "pituitary", r"^(Adenohypophysis|Neurohypophysis)", "8", "C")
rule("endocrine", "thyroid", r"^Thyroid gland", "8", "C")
rule("endocrine", "parathyroids", r"parathyroid gland", "8")
rule("endocrine", "adrenal_glands", r"^Suprarenal gland", "8")
rule("endocrine", "pineal", r"^Pineal gland", "8", "C")

# --- lymphatic
rule("lymphatic", "spleen", r"^Spleen", "6", "C")
rule("lymphatic", "thymus", r"lobe of thymus", "6", "C")
rule("lymphatic", "tonsils", r"tonsil", "6")
rule("lymphatic", "lymph_nodes", r"node", "6")

# --- cardiovascular
rule("cardiovascular", "heart", r"^Right atrium$", "5", "RA")
rule("cardiovascular", "heart", r"^(Right ventricle|.*papillary muscle of right ventricle)$", "5", "RV")
rule("cardiovascular", "heart", r"^Left atrium$", "5", "LA")
rule("cardiovascular", "heart", r"^(Left ventricle|.*papillary muscle of left ventricle)$", "5", "LV")
rule("cardiovascular", "heart_valves", r"(leaflet|valve)", "5", "C")
rule("cardiovascular", "aorta", r"(aorta|Aortic arch)", "5", "C")
rule("cardiovascular", "venae_cavae", r"vena cava", "5", "C")
rule("cardiovascular", "pulmonary_vessels", r"(pulmonary (trunk|artery|vein)|of (left|right) lung|Bifurcation of pulmonary trunk)", "5", "C")
rule("cardiovascular", "coronary_vessels", r"(coronary|cardiac vein|interventricular artery|Circumflex artery of heart|Marginal artery|ventricle \()", "5", "C")
rule("cardiovascular", "carotid_arteries", r"carotid", "5")
rule("cardiovascular", "jugular_veins", r"jugular vein", "5")
rule("cardiovascular", "femoral_vessels", r"^(Femoral (artery|vein)|Popliteal|Great saphenous)", "5")
rule("cardiovascular", "arteries", r"(arter|trunk|arch|anastomosis|branch)", "5")
rule("cardiovascular", "veins", r".", "5")

# --- sensory organs (from the nervous collection + external ear from the regions collection)
rule("sensory", "eyes", r"(Sclera|Cornea|Iris|Lens|Retina|Vitreous|Ciliary|chamber of eyeball|segment of eyeball|Suspensory ligament of eyeball|Optic nerve)", "7")
rule("sensory", "lacrimal_apparatus", r"(Lacrimal|Nasolacrimal)", "7")
rule("sensory", "inner_ear", r"(Cochlea$|Vestibule|semicircular|Tympanic membrane|Auditory tube)", "7")
rule("sensory", "ossicles", r"^(Malleus|Incus|Stapes)", "1")
rule("sensory", "external_ear", r"(auricle|Helix|Antihelix|Tragus|Antitragus|Concha|Scapha|Triangular fossa|Fossa antihelica|Eminentia|Intertragic|Auricular|Crura of antihelix|Cymba)", "9")

# --- nervous
rule("nervous", "cerebellum", r"(cerebell|vermis|Culmen|Declive|Flocculus|Central lobule|quadrangular|semilunar|Biventral|Gracile lobule|Wing of central)", "7")
rule("nervous", "cerebrum", r"(gyrus|gyri|sulcus|sulci|lobule$|pole$|Precuneus|Cuneus|Insula|Temporal plane|Straight gyrus)", "7")
rule("nervous", "deep_brain", r"(Thalamus|Hypothalamus|Hippocampus|Amygdal|Caudate|Putamen|Globus pallidus|Lentiform|Corpus callosum|Fornix|geniculate|Mamillary)", "7")
rule("nervous", "brainstem", r"(Midbrain|Pons|Medulla oblongata|peduncle|colliculus|Olive|Pyramid of medulla)", "7")
rule("nervous", "spinal_cord", r"(Spinal dura|Cauda equina|Spinal ganglion|root of spinal nerve)", "7")
rule("nervous", "cranial_nerves", r"(\((I|II|III|IV|V|VI|VII|VIII|IX|X|XI|XII)\)|Optic chiasm|Optic tract|trigeminal|Chorda tympani|Cochlear nerve|Olfactory)", "7")
rule("nervous", "brachial_plexus", r"brachial plexus", "7")
rule("nervous", "sciatic_nerve", r"^(Sciatic nerve|Tibial nerve|Common fibular nerve)", "7")
rule("nervous", "sympathetic_trunk", r"sympathetic", "7")

# --- integumentary
rule("integumentary", "hair", r"^Hairs", "9", "C")
rule("integumentary", "nails", r"(Nail plate|Perionyx)", "9")

# Fallbacks per source collection: (system, organ prefix, split into regions?)
FALLBACK = {
    "1": ("skeletal", "bones_other", False),
    "4": ("muscular", "muscles", True),
    "6": ("lymphatic", "lymph_nodes", False),
    "7": ("nervous", "nerves", True),
    "9": ("integumentary", "skin", True),
}
# Named muscles are claimed before the regional muscle groups.
MUSCLES = [
    ("pectoralis_major", r"pectoralis major"), ("deltoid", r"part of deltoid muscle"),
    ("biceps_brachii", r"biceps brachii"), ("triceps_brachii", r"triceps brachii"),
    ("trapezius", r"Trapezius"), ("latissimus_dorsi", r"Latissimus dorsi"),
    ("rectus_abdominis", r"Rectus abdominis"), ("abdominal_obliques", r"(External|Internal) abdominal oblique"),
    ("intercostal_muscles", r"intercostal muscles"), ("serratus_anterior", r"Serratus anterior"),
    ("gluteus_maximus", r"Gluteus maximus"), ("quadriceps", r"(Rectus femoris|Vastus)"),
    ("hamstrings", r"(Biceps femoris|Semitendinosus muscle|Semimembranosus muscle)"),
    ("sartorius", r"Sartorius"), ("gastrocnemius", r"Gastrocnemius"), ("soleus", r"^Soleus"),
    ("tibialis_anterior", r"Tibialis anterior"), ("sternocleidomastoid", r"Sternocleidomastoid muscle"),
    ("masseter", r"(part of masseter|^Masseter)"), ("adductors", r"^\(?Adductor (brevis|longus|magnus|minimus)"),
    ("calcaneal_tendon", r"^Calcaneal tendon"), ("temporalis", r"^Temporalis muscle"),
    ("facial_muscles", r"(Orbicularis|Zygomaticus|Frontal belly|Buccinator|Levator labii|Depressor|Risorius|Mentalis|Nasalis|Procerus)"),
]
for organ, rx in MUSCLES:
    rule("muscular", organ, rx, "4")

REGION_NAMES = ("head", "neck", "trunk", "upper_limb", "lower_limb")

def region_of(c):
    x, z = abs(c.x), c.z
    if z > 1.53: return "head"
    if z > 1.43: return "neck"
    if x > 0.165 and z > 0.70: return "upper_limb"
    if z < 0.86: return "lower_limb"
    return "trunk"

def side_of(name, c):
    m = re.search(r"\.(l|r)(\.\d+)?$", name, re.I)
    if m: return "L" if m.group(1).lower() == "l" else "R"
    if abs(c.x) < 0.012: return "C"
    return "L" if c.x > 0 else "R"          # Z-Anatomy: +X = patient's left

# ----------------------------------------------------------------------------- collect
def coll_prefix(path): return path.split(":")[0]

objects = []   # (name, obj, collection prefix)
seen = set()
def walk(c, prefix):
    for o in c.objects:
        if o.name in seen or o.type not in ("MESH", "CURVE"): continue
        seen.add(o.name)
        objects.append((o.name, o, prefix))
    for ch in c.children: walk(ch, prefix)
for c in bpy.context.scene.collection.children:
    if c.name[:1].isdigit() and not c.name.startswith(SKIP_COLLECTIONS):
        walk(c, coll_prefix(c.name))

dg = bpy.context.evaluated_depsgraph_get()

def world_center(o):
    cs = [o.matrix_world @ Vector(b) for b in o.bound_box]
    return sum(cs, Vector()) / 8.0

groups = {}    # (system, mesh name) -> dict(organ, part, sources[])
skipped = 0
for name, o, prefix in objects:
    if SKIP_NAME.search(name): skipped += 1; continue
    if o.type == "MESH" and len(o.data.vertices) <= 4: skipped += 1; continue
    if SKIP_ANY.search(name) and not KEEP_ANYWAY.search(name): skipped += 1; continue
    if CHILD_SAFE and CHILD_SAFE_SKIP.search(name): skipped += 1; continue
    c = world_center(o)
    hit = None
    for system, organ, part, coll, rx in R:
        if coll is not None and coll != prefix: continue
        if rx.search(name): hit = (system, organ, part); break
    if hit is None:
        fb = FALLBACK.get(prefix)
        if fb is None: skipped += 1; continue
        system, organ, split = fb
        if split: organ = "%s_%s" % (organ, region_of(c))
        hit = (system, organ, None)
    system, organ, part = hit
    if ONLY and system not in ONLY: continue
    if part is None: part = side_of(name, c)
    key = (system, "%s__%s" % (organ, part))
    g = groups.setdefault(key, {"organ": organ, "part": part, "sources": [], "objs": []})
    g["sources"].append(name); g["objs"].append(o)

# ----------------------------------------------------------------------------- build
# Curves (vessels, nerves, airways) are swept tubes: lower their sweep resolution before evaluating
# instead of decimating dense tubes (decimation flattens thin tubes).
for name, o, prefix in objects:
    if o.type == "CURVE":
        o.data.resolution_u = min(o.data.resolution_u, 4)
        o.data.bevel_resolution = min(o.data.bevel_resolution, 1)
        o.data.render_resolution_u = 0
dg = bpy.context.evaluated_depsgraph_get()

def evaluated_bmesh(objs):
    bm = bmesh.new()
    for src in objs:
        ev = src.evaluated_get(dg)
        try: me = ev.to_mesh()
        except RuntimeError: continue
        if me is None or len(me.polygons) == 0:
            ev.to_mesh_clear(); continue
        me = me.copy(); ev.to_mesh_clear()
        me.transform(src.matrix_world)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    return bm

# Pass 1: build raw meshes and count triangles per system.
raw = {}
tris_by_system = {}
for (system, mesh_name), g in sorted(groups.items()):
    bm = evaluated_bmesh(g["objs"])
    if len(bm.faces) == 0: bm.free(); continue
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(mesh_name)
    bm.to_mesh(me); bm.free()
    me.materials.clear()
    raw[(system, mesh_name)] = me
    tris_by_system[system] = tris_by_system.get(system, 0) + len(me.polygons)

manifest = {"source": "Z-Anatomy Startup.blend (CC BY-SA 4.0), derived from BodyParts3D (CC BY-SA 2.1 JP)",
            "frame": "metres; Blender Z-up, +X = patient's left, -Y = anterior (FBX exported -Z forward, Y up)",
            "systems": {}}
os.makedirs(OUT_DIR, exist_ok=True)

for system in sorted(tris_by_system):
    # Allocate the budget proportionally to sqrt(source size): small structures keep their shape,
    # huge ones (vessel trees, ligaments) give up most detail.
    items = [(k, len(me.polygons)) for k, me in raw.items() if k[0] == system]
    budget = BUDGET.get(system, 30000)
    targets = {k: n for k, n in items}
    free = dict(items)
    for _ in range(4):
        fixed = sum(targets[k] for k in targets if k not in free)
        wsum = sum(n ** 0.5 for n in free.values())
        if wsum == 0: break
        nxt = {}
        for k, n in free.items():
            t = max(MIN_TRIS, (budget - fixed) * (n ** 0.5) / wsum)
            if t >= n: targets[k] = n
            else: targets[k] = int(t); nxt[k] = n
        if len(nxt) == len(free): break
        free = nxt
    out_objs = []
    entries = []
    for (sys_id, mesh_name), me in sorted(raw.items()):
        if sys_id != system: continue
        g = groups[(sys_id, mesh_name)]
        ob = bpy.data.objects.new(mesh_name, me)
        bpy.context.scene.collection.objects.link(ob)
        before = len(me.polygons)
        target = targets[(sys_id, mesh_name)]
        if before > target:
            dec = ob.modifiers.new("dec", "DECIMATE")
            dec.ratio = max(0.02, target / float(before))
            dec.use_collapse_triangulate = True
            ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
            newme = bpy.data.meshes.new_from_object(ev)
            ob.modifiers.clear(); old = ob.data; ob.data = newme; bpy.data.meshes.remove(old); newme.name = mesh_name
        me = ob.data
        for p in me.polygons: p.use_smooth = True
        vs = [v.co.copy() for v in me.vertices]
        if g["organ"] == "ribs":
            cy = sum(v.y for v in vs) / len(vs)
            post = [v for v in vs if v.y >= cy] or vs              # +Y is posterior in Z-Anatomy
            piv = min(post, key=lambda v: abs(v.x))
        else:
            mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
            mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
            piv = (mn + mx) * 0.5
        me.transform(Matrix.Translation(-piv))
        ob.location = piv
        out_objs.append(ob)
        entries.append({"mesh": mesh_name, "organ": g["organ"], "part": g["part"],
                        "tris": len(me.polygons), "sourceTris": before, "sources": sorted(g["sources"])})
    bpy.ops.object.select_all(action="DESELECT")
    for ob in out_objs: ob.select_set(True)
    bpy.context.view_layer.objects.active = out_objs[0]
    path = os.path.join(OUT_DIR, "Atlas_%s.fbx" % system.capitalize())
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
        path_mode="STRIP", embed_textures=False)
    total = sum(e["tris"] for e in entries)
    manifest["systems"][system] = {"file": os.path.basename(path), "meshes": entries, "tris": total,
                                   "sourceTris": tris_by_system[system]}
    print("EXPORT|%-14s meshes %4d  tris %7d (source %8d)" % (system, len(entries), total, tris_by_system[system]))
    for ob in out_objs: bpy.data.objects.remove(ob)

with open(os.path.join(OUT_DIR, "atlas_manifest.json"), "w") as f:
    json.dump(manifest, f, indent=1, ensure_ascii=False)
print("EXPORT|skipped objects: %d" % skipped)
print("EXPORT|WROTE " + OUT_DIR)
