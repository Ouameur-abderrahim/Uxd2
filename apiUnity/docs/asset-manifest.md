# 3D asset manifest

| Field | Value |
|---|---|
| Asset | `Assets/_Anatomia/Art/Models/Respiratory/Thorax_Respiratory.fbx` |
| Content | 54 meshes: lung lobes ×5 (R superior/middle/inferior, L superior/inferior), trachea, bronchial tree (28 bronchi merged), diaphragm, sternum (manubrium + body), thoracic vertebrae T1–T12 (merged), ribs ×24, costal cartilages ×20 |
| Source | Z-Anatomy Blender template, `Z-Anatomy.zip → Startup.blend`, <https://github.com/Z-Anatomy/Models-of-human-anatomy> (downloaded 2026‑11‑13) |
| Upstream | BodyParts3D, The Database Center for Life Science (DBCLS), <https://dbarchive.biosciencedbc.jp/en/bodyparts3d/download.html> |
| Authors | Kousaku Okubo (BodyParts3D); Gauthier Kervyn, Marcin Zielinski, Lluis Vinent (Z-Anatomy) |
| License | **CC BY-SA 4.0** (Z-Anatomy), derived from **CC BY-SA 2.1 Japan** (BodyParts3D) |
| Attribution required | Yes, shown in-app (**Accueil ▸ ⓘ Crédits et licences**) and in `README.md`: "Z-Anatomy – The libre 3D atlas of anatomy – CC BY-SA 4.0" and "BodyParts3D – The Database Center for Life Science – CC BY-SA 2.1 Japan" |
| Share-alike | The **modified model files** must stay CC BY-SA 4.0. App source code is a separate work and may use another license; the bundled model data stays CC BY-SA. |
| Modifications | Modifiers applied (subdivision level 1), curves converted to meshes, structures merged (bronchi, vertebrae, sternum), decimated, triangulated, materials removed, pivots moved (ribs → rib head, others → bounds centre), metres, FBX export |
| Import format | FBX 7.4 binary, 1 unit = 1 m, Read/Write enabled (needed by the breathing deformers), no materials, no animation |
| Reproducibility | `Tools/Blender/export_thorax.py` (headless Blender 5.2.3 LTS) |
| Optimization status | ✅ ~200 k triangles in total (lungs ≈7 k/lobe, diaphragm 12 k, bronchi 17.5 k, ribs 2.8 k each); 54 renderers; one shader with no variants; no textures. Further LOD is possible (ribs → 1.5 k) if low-end devices need it. |
| Colliders | MeshCollider per part (rest pose), added by the prefab builder |

## Full-body atlas (12 systems)

| Field | Value |
|---|---|
| Assets | `Assets/_Anatomia/Art/Models/Atlas/Atlas_<System>.fbx` ×12 + `atlas_manifest.json` (every exported mesh → organ id, part, source object names, triangle counts) |
| Content | 264 meshes / 108 organs: skeletal 81, muscular 58, nervous 32, cardiovascular 21, respiratory 14, digestive 13, integumentary 13, sensory 10, lymphatic 7, endocrine 7, urinary 5, reproductive 3. **Child-safe export**: external genitalia, genital skin, penile urethra/vessels/nerves and perineal muscles are excluded (`CHILD_SAFE` in the export script, checked by the validator) |
| Source / license | Same Z-Anatomy `Startup.blend` (re-downloaded 2026-11-14), **CC BY-SA 4.0**, from BodyParts3D **CC BY-SA 2.1 JP** |
| Modifications | Rule-based grouping (`Tools/Blender/export_atlas.py`, first match wins, unmatched structures → regional groups), swept curves re-meshed at lower resolution, triangle budget per system allocated by √(source size), decimation, pivots (ribs → rib head), FBX export in one shared frame (metres) |
| Size | ≈ 740 k triangles total (skeletal 150 k, muscular 170 k, nervous 90 k, cardiovascular 70 k, integumentary 70 k, digestive 50 k, respiratory 45 k, lymphatic 30 k, sensory 30 k, urinary 13 k, endocrine 11 k, reproductive 10 k), 20 MB of FBX. Only visible systems are rendered. |
| Import | Read/Write enabled only for respiratory + skeletal (breathing rig); mesh compression Low; no materials |
| Gaps in the source (not invented) | **No female reproductive organs**; no rectum, caecum, ileum or anal canal; spinal cord shown by its dura; low-detail glands and lymph nodes; muscles not in the named list are grouped by region (head, neck, trunk, upper/lower limb) |

## Hand-tracking models

| Asset | Origin | License |
|---|---|---|
| `ML/HandTracking/hand_detector.onnx`, `hand_landmarks_detector.onnx`, `blazehand_anchors.csv` | Unity Technologies, huggingface.co/unity/inference-engine-blaze-hand (derived from Google MediaPipe Hand Landmarker) — downloaded unmodified 2026-11-14 | Apache-2.0 (`ML/HandTracking/LICENSE-models.md`) |
| `Tests/EditMode/TestData/blazehand_test_hand.jpg` | Same repository (sample image), used only by an automated test | Apache-2.0 |

## Body-tracking models

| Asset | Origin | License |
|---|---|---|
| `ML/BodyTracking/pose_detection.onnx`, `pose_landmarks_detector_full.onnx`, `blazepose_anchors.csv` | Unity Technologies, huggingface.co/unity/inference-engine-blaze-pose (derived from Google MediaPipe Pose Landmarker) — downloaded unmodified 2026-11-15 | Apache-2.0 (`ML/BodyTracking/LICENSE-models.md`) |
| `Tests/EditMode/TestData/blazepose_test_pose.jpg` | Same repository (sample image), used only by an automated test | Apache-2.0 |

## Other assets

| Asset | Origin | License |
|---|---|---|
| UI icons | Vector paths drawn in code (`IconElement.cs`) | Project original |
| Shaders `Anatomia/Organ`, `Anatomia/UnlitTransparent` | Written for this project | Project original |
| Reticle mesh | Generated procedurally (`PlacementReticle.BuildRing`) | Project original |
| Fonts | Unity UI Toolkit default runtime theme font | Unity Editor license |
| Educational texts, quiz | Written for this project (French + English) | Project original |
| Atlas content (`Content/Atlas/*.json`, `Content/Animations/animations.json`) | Written for this project (French + English) | Project original |
| Shader `Anatomia/WebcamBackground` | Written for this project | Project original |

## Adding new models (other systems)

1. In `export_thorax.py`, add entries to `SPEC` (target name → Z-Anatomy object names, vertex budget, pivot mode). Object names are listed by running the inspection snippet in `docs/installation.md`.
2. Export to `Assets/_Anatomia/Art/Models/<System>/`.
3. Add organ ids to `AnatomiaContentSeeder` and the mesh-name mapping to `AnatomiaSceneBuilder.TryMap`.
4. Run **Anatomia ▸ Build ▸ Everything**, then **Anatomia ▸ Validate Project**.
