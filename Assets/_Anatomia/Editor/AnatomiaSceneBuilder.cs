using System.Collections.Generic;
using System.IO;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Core;
using Anatomia.Desktop;
using Anatomia.Simulation;
using Anatomia.UI;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.BodyTracking;
using Anatomia.WebcamXR.HandTracking;
using Unity.InferenceEngine;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TrackedPoseDriver = UnityEngine.InputSystem.XR.TrackedPoseDriver;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Editor automation that (re)builds every generated asset of the MVP:
    /// model import settings, materials, the respiratory thorax prefab (organ views, colliders,
    /// breathing rig), AR prefabs, UI panel settings and the Main scene with all references wired.
    /// Menu: Anatomia ▸ Build ▸ Everything.
    /// </summary>
    public static class AnatomiaSceneBuilder
    {
        public const string Root = "Assets/_Anatomia";
        public const string ModelPath = Root + "/Art/Models/Respiratory/Thorax_Respiratory.fbx";
        public const string ThoraxPrefabPath = Root + "/Prefabs/Thorax_Respiratory.prefab";
        public const string PlanePrefabPath = Root + "/Prefabs/AR_PlaneVisualizer.prefab";
        public const string ReticlePrefabPath = Root + "/Prefabs/AR_Reticle.prefab";
        public const string ScenePath = Root + "/Scenes/Main.unity";
        public const string OrganMaterialPath = Root + "/Art/Materials/M_Organ.mat";
        public const string PlaneMaterialPath = Root + "/Art/Materials/M_ARPlane.mat";
        public const string ReticleMaterialPath = Root + "/Art/Materials/M_Reticle.mat";
        public const string PanelSettingsPath = Root + "/UI/Settings/AnatomiaPanelSettings.asset";
        public const string ThemeTssPath = Root + "/UI/Settings/AnatomiaRuntimeTheme.tss";
        public const string UssPath = Root + "/UI/Uss/Anatomia.uss";
        public const string UxmlRoot = Root + "/UI/Uxml/";

        public static readonly string[] ScreenUxml = { "Splash", "Home", "Systems", "ARScan", "Explore", "Breathing", "Quiz", "Results", "Credits", "ModeSelect", "Atlas", "Dashboard" };
        public const string WebcamMaterialPath = Root + "/Art/Materials/M_WebcamBackground.mat";
        public const string HandModelDir = Root + "/ML/HandTracking";
        public const string BodyModelDir = Root + "/ML/BodyTracking";

        [MenuItem("Anatomia/Build/Everything", priority = 1)]
        public static void BuildEverything()
        {
            ConfigureModelImporter();
            AtlasPrefabBuilder.ConfigureImporters();
            var catalog = AnatomiaContentSeeder.Seed(false);
            var report = AtlasContentImporter.Import();
            foreach (var e in report.errors) Debug.LogError("[Anatomia] Atlas content: " + e);
            Debug.Log("[Anatomia] Atlas content imported: " + report);
            catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);
            CreateMaterials();
            BuildThoraxPrefab(catalog.Find(AnatomySystemId.Respiratory));
            AtlasPrefabBuilder.Build(catalog);
            BuildARPrefabs();
            CreatePanelSettings();
            BuildMainScene(catalog);
            VRSceneBuilder.Build();
            AnatomiaProjectSetup.SetBuildScenes(ScenePath, VRSceneBuilder.VRScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Anatomia] Build ▸ Everything completed.");
        }

        // ------------------------------------------------------------------ model
        public static void ConfigureModelImporter()
        {
            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null) throw new FileNotFoundException("Model not found. Run Tools/Blender/export_thorax.py first (see docs/assets.md).", ModelPath);
            imp.isReadable = true;                    // needed by BreathingDeformer / RibCageMotion at runtime
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importBlendShapes = false;
            imp.addCollider = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.importNormals = ModelImporterNormals.Import;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.SaveAndReimport();
        }

        [MenuItem("Anatomia/Debug/Dump Model Hierarchy", priority = 100)]
        public static void DumpModelHierarchy()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { Debug.LogError("[Anatomia] model missing"); return; }
            var sb = new System.Text.StringBuilder("[Anatomia] Model hierarchy:\n");
            void Walk(Transform t, int depth)
            {
                var mf = t.GetComponent<MeshFilter>();
                sb.Append(new string(' ', depth * 2)).Append(t.name)
                  .Append(mf != null && mf.sharedMesh != null ? $"  [mesh {mf.sharedMesh.name}, {mf.sharedMesh.vertexCount} v, bounds {mf.sharedMesh.bounds.size}]" : "")
                  .Append($" pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}\n");
                foreach (Transform c in t) Walk(c, depth + 1);
            }
            Walk(model.transform, 0);
            Debug.Log(sb.ToString());
        }

        static Material GetOrCreateMaterial(string path, string shaderName, Color color)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("Shader not found: " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static void CreateMaterials()
        {
            AnatomiaContentSeeder.EnsureFolder(Root + "/Art/Materials");
            GetOrCreateMaterial(OrganMaterialPath, OrganShader.ShaderName, Color.white);
            GetOrCreateMaterial(PlaneMaterialPath, "Anatomia/UnlitTransparent", new Color(0.1f, 0.71f, 0.64f, 0.28f));
            GetOrCreateMaterial(ReticleMaterialPath, "Anatomia/UnlitTransparent", new Color(1f, 1f, 1f, 0.92f));
            GetOrCreateMaterial(WebcamMaterialPath, "Anatomia/WebcamBackground", Color.white);
            AtlasPrefabBuilder.GetParticleMaterial();
        }

        // ------------------------------------------------------------------ thorax prefab
        struct PartInfo { public string OrganId; public LocalizedText PartName; public bool Anchor; }

        static string Ordinal(int n, bool fr) => fr ? (n == 1 ? "1re" : n + "e") : n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");

        /// <summary>Strips Blender duplicate suffixes such as ".001".</summary>
        public static string CleanName(string n) => System.Text.RegularExpressions.Regex.Replace(n, @"\.\d{3}$", "");

        static bool TryMap(string meshName, out PartInfo info)
        {
            info = default;
            meshName = CleanName(meshName);
            switch (meshName)
            {
                case "Trachea": info = new PartInfo { OrganId = "trachea", Anchor = true }; return true;
                case "Bronchi": info = new PartInfo { OrganId = "bronchi", Anchor = true }; return true;
                case "Diaphragm": info = new PartInfo { OrganId = "diaphragm", Anchor = true }; return true;
                case "Sternum": info = new PartInfo { OrganId = "sternum", Anchor = true }; return true;
                case "Spine_Thoracic": info = new PartInfo { OrganId = "spine", Anchor = true }; return true;
                case "Lung_R_Superior": info = new PartInfo { OrganId = "lung_right", PartName = new LocalizedText("Lobe supérieur", "Superior lobe") }; return true;
                case "Lung_R_Middle": info = new PartInfo { OrganId = "lung_right", PartName = new LocalizedText("Lobe moyen", "Middle lobe"), Anchor = true }; return true;
                case "Lung_R_Inferior": info = new PartInfo { OrganId = "lung_right", PartName = new LocalizedText("Lobe inférieur", "Inferior lobe") }; return true;
                case "Lung_L_Superior": info = new PartInfo { OrganId = "lung_left", PartName = new LocalizedText("Lobe supérieur", "Superior lobe"), Anchor = true }; return true;
                case "Lung_L_Inferior": info = new PartInfo { OrganId = "lung_left", PartName = new LocalizedText("Lobe inférieur", "Inferior lobe") }; return true;
            }
            if (meshName.StartsWith("Rib_") && meshName.Length == 8 && int.TryParse(meshName.Substring(6, 2), out int ri))
            {
                bool left = meshName[4] == 'L';
                info = new PartInfo
                {
                    OrganId = "ribs",
                    PartName = new LocalizedText($"{Ordinal(ri, true)} côte {(left ? "gauche" : "droite")}", $"{(left ? "Left" : "Right")} {Ordinal(ri, false)} rib"),
                    Anchor = meshName == "Rib_L_08"
                };
                return true;
            }
            if (meshName.StartsWith("CostalCartilage_") && int.TryParse(meshName.Substring(meshName.Length - 2), out int ci))
            {
                bool left = meshName[16] == 'L';
                info = new PartInfo
                {
                    OrganId = "costal_cartilage",
                    PartName = new LocalizedText($"Cartilage de la {Ordinal(ci, true)} côte {(left ? "gauche" : "droite")}", $"Cartilage of the {(left ? "left" : "right")} {Ordinal(ci, false)} rib"),
                    Anchor = meshName == "CostalCartilage_R_07"
                };
                return true;
            }
            return false;
        }

        static Vector3 SnapToAxis(Vector3 v)
        {
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            Vector3 best = Vector3.up; float bestDot = float.MinValue;
            foreach (var a in axes) { float d = Vector3.Dot(v.normalized, a); if (d > bestDot) { bestDot = d; best = a; } }
            return best;
        }

        public static GameObject BuildThoraxPrefab(AnatomySystemData system)
        {
            if (system == null) throw new System.Exception("Respiratory system asset missing — run the content seeder.");
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null) throw new FileNotFoundException("Model asset missing", ModelPath);
            var organMat = AssetDatabase.LoadAssetAtPath<Material>(OrganMaterialPath);
            var organsById = new Dictionary<string, OrganData>();
            foreach (var o in system.organs) if (o != null) organsById[o.id] = o;

            var root = new GameObject("Thorax_Respiratory");
            var geo = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(geo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            geo.name = "Geometry";
            geo.transform.SetParent(root.transform, false);

            var byName = new Dictionary<string, MeshRenderer>();
            foreach (var r in geo.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.name = CleanName(r.name);
                byName[r.name] = r;
            }
            foreach (var req in new[] { "Trachea", "Diaphragm", "Sternum", "Spine_Thoracic" })
                if (!byName.ContainsKey(req)) throw new System.Exception($"Model is missing mesh '{req}'.");

            // Orientation: make the model upright (+Y superior) with its anterior side facing +Z.
            // Axes are snapped because the source atlas is exactly axis-aligned.
            Vector3 C(string n) => byName[n].bounds.center;
            var up = SnapToAxis(C("Trachea") - C("Diaphragm"));
            var ant = SnapToAxis(Vector3.ProjectOnPlane(C("Sternum") - C("Spine_Thoracic"), up));
            geo.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(ant, up)) * geo.transform.rotation;

            // Place the base of the model on the root origin (sits on the detected surface in AR).
            var bounds = new Bounds(C("Sternum"), Vector3.zero);
            foreach (var r in byName.Values) bounds.Encapsulate(r.bounds);
            geo.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            var views = new List<OrganView>();
            var deformers = new List<BreathingDeformer>();
            var unmapped = new List<string>();
            foreach (var kv in byName)
            {
                var r = kv.Value;
                if (!TryMap(kv.Key, out var info) || !organsById.TryGetValue(info.OrganId, out var organ)) { unmapped.Add(kv.Key); continue; }
                r.sharedMaterial = organMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                var mf = r.GetComponent<MeshFilter>();
                var col = r.gameObject.AddComponent<MeshCollider>();
                col.sharedMesh = mf.sharedMesh;
                var view = r.gameObject.AddComponent<OrganView>();
                view.Configure(organ, r, col, info.PartName, info.Anchor);
                views.Add(view);

                if (kv.Key.StartsWith("Lung_"))
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Lung, kv.Key[5] == 'L' ? BodySide.Left : BodySide.Right);
                    deformers.Add(d);
                }
                else if (kv.Key == "Diaphragm")
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Diaphragm, BodySide.Center);
                    deformers.Add(d);
                }
                else if (kv.Key == "Bronchi")
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Airway, BodySide.Center);
                    deformers.Add(d);
                }
            }
            if (unmapped.Count > 0) Debug.LogWarning("[Anatomia] Unmapped meshes: " + string.Join(", ", unmapped));
            views.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var ribs = new List<RibEntry>();
            for (int i = 1; i <= 12; i++)
            {
                foreach (var side in new[] { 'L', 'R' })
                {
                    byName.TryGetValue($"Rib_{side}_{i:00}", out var rib);
                    byName.TryGetValue($"CostalCartilage_{side}_{i:00}", out var cart);
                    if (rib == null) continue;
                    ribs.Add(new RibEntry { index = i, side = side == 'L' ? BodySide.Left : BodySide.Right, rib = rib.transform, cartilage = cart != null ? cart.transform : null });
                }
            }
            var ribCage = root.AddComponent<RibCageMotion>();
            ribCage.Configure(ribs, byName["Sternum"].transform);

            var breathing = root.AddComponent<BreathingSimulation>();
            breathing.Configure(root.transform, byName["Spine_Thoracic"].GetComponent<MeshFilter>(), byName["Sternum"].GetComponent<MeshFilter>(), deformers, ribCage);

            var model = root.AddComponent<AnatomyModel>();
            model.Configure(system, organMat, views);

            AnatomiaContentSeeder.EnsureFolder(Root + "/Prefabs");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ThoraxPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Anatomia] Thorax prefab built: {views.Count} organ parts, {deformers.Count} deformers, {ribs.Count} ribs.");
            return prefab;
        }

        // ------------------------------------------------------------------ AR prefabs
        public static void BuildARPrefabs()
        {
            var plane = new GameObject("AR_PlaneVisualizer");
            plane.AddComponent<ARPlane>();
            plane.AddComponent<MeshFilter>();
            var pr = plane.AddComponent<MeshRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(PlaneMaterialPath);
            pr.shadowCastingMode = ShadowCastingMode.Off;
            plane.AddComponent<ARPlaneMeshVisualizer>();
            PrefabUtility.SaveAsPrefabAsset(plane, PlanePrefabPath);
            Object.DestroyImmediate(plane);

            var reticle = new GameObject("AR_Reticle");
            var mf = reticle.AddComponent<MeshFilter>();
            var rr = reticle.AddComponent<MeshRenderer>();
            rr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ReticleMaterialPath);
            rr.shadowCastingMode = ShadowCastingMode.Off;
            reticle.AddComponent<PlacementReticle>();
            mf.sharedMesh = null; // generated at runtime
            PrefabUtility.SaveAsPrefabAsset(reticle, ReticlePrefabPath);
            Object.DestroyImmediate(reticle);
        }

        // ------------------------------------------------------------------ UI settings
        public static PanelSettings CreatePanelSettings()
        {
            AnatomiaContentSeeder.EnsureFolder(Root + "/UI/Settings");
            if (!File.Exists(ThemeTssPath))
            {
                File.WriteAllText(ThemeTssPath, "@import url(\"unity-theme://default\");\nVisualElement {}\n");
                AssetDatabase.ImportAsset(ThemeTssPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemeTssPath);
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, PanelSettingsPath);
            }
            ps.themeStyleSheet = theme;
            ps.scaleMode = PanelScaleMode.ConstantPhysicalSize;
            ps.referenceDpi = 160f;
            ps.fallbackDpi = 160f;
            ps.clearColor = false;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        // ------------------------------------------------------------------ scene
        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new System.Exception($"Field '{field}' not found on {target.GetType().Name}");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BuildMainScene(AnatomyCatalog catalog)
        {
            AnatomiaContentSeeder.EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene unloads unused assets: reload anything obtained before it.
            catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);

            // Lighting: one soft key light + flat ambient (consumed by SampleSH in the organ shader).
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.97f, 0.93f);
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f); // from front-top-right of the model
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.52f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(RenderSettings.ambientLight);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;

            // AR session (disabled until the user chooses AR).
            var sessionGo = new GameObject("AR Session");
            var session = sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();
            session.enabled = false;

            // XR Origin with AR camera and trackable managers.
            var originGo = new GameObject("XR Origin");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var arCamGo = new GameObject("AR Camera");
            arCamGo.transform.SetParent(offset.transform, false);
            var arCam = arCamGo.AddComponent<Camera>();
            arCam.clearFlags = CameraClearFlags.SolidColor;
            arCam.backgroundColor = Color.black;
            arCam.nearClipPlane = 0.03f;
            arCam.farClipPlane = 30f;
            arCamGo.AddComponent<ARCameraManager>();
            arCamGo.AddComponent<ARCameraBackground>();
            var tpd = arCamGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("AR Position", InputActionType.Value, "<HandheldARInputDevice>/devicePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("AR Rotation", InputActionType.Value, "<HandheldARInputDevice>/deviceRotation", expectedControlType: "Quaternion"));
            origin.Camera = arCam;
            origin.CameraFloorOffsetObject = offset;
            var planeMgr = originGo.AddComponent<ARPlaneManager>();
            planeMgr.planePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlanePrefabPath);
            planeMgr.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var raycastMgr = originGo.AddComponent<ARRaycastManager>();
            var anchorMgr = originGo.AddComponent<ARAnchorManager>();
            originGo.SetActive(false);

            // Orbit camera for the 3D mode / desktop preview.
            var previewGo = new GameObject("Preview Camera");
            previewGo.tag = "MainCamera";
            var previewCam = previewGo.AddComponent<Camera>();
            previewCam.clearFlags = CameraClearFlags.SolidColor;
            previewCam.backgroundColor = new Color(0.075f, 0.13f, 0.2f);
            previewCam.fieldOfView = 40f;
            previewCam.nearClipPlane = 0.02f;
            previewCam.farClipPlane = 50f;
            previewGo.transform.position = new Vector3(0f, 0.25f, 1.3f);
            previewGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var preview = previewGo.AddComponent<PreviewCameraController>();

            // Model.
            var anchorGo = new GameObject("Model Anchor");
            var thoraxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ThoraxPrefabPath);
            var thorax = (GameObject)PrefabUtility.InstantiatePrefab(thoraxPrefab, anchorGo.transform);
            var model = thorax.GetComponent<AnatomyModel>();
            var breathing = thorax.GetComponent<BreathingSimulation>();
            var atlasGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefabBuilder.AtlasPrefabPath), anchorGo.transform);
            atlasGo.SetActive(false);
            var atlas = atlasGo.GetComponent<AnatomyModel>();
            var atlasPlayer = atlasGo.GetComponent<AnatomyAnimationPlayer>();

            // Webcam background (Webcam XR mode only).
            var webcamBgGo = new GameObject("Webcam Background");
            webcamBgGo.AddComponent<MeshFilter>();
            var webcamBgRenderer = webcamBgGo.AddComponent<MeshRenderer>();
            webcamBgRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(WebcamMaterialPath);
            var webcamBg = webcamBgGo.AddComponent<WebcamBackground>();
            webcamBgGo.SetActive(false);

            var reticleGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ReticlePrefabPath));
            reticleGo.SetActive(false);

            // Application root.
            var appGo = new GameObject("App");
            var doc = appGo.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            var router = appGo.AddComponent<UIRouter>();
            SetRef(router, "m_Document", doc);
            SetRef(router, "m_Theme", AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath));
            foreach (var s in ScreenUxml)
                SetRef(router, "m_" + s, AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlRoot + s + ".uxml"));

            var gestures = appGo.AddComponent<GestureInput>();
            var arSession = appGo.AddComponent<ARSessionController>();
            SetRef(arSession, "m_Session", session);
            SetRef(arSession, "m_Origin", origin);
            SetRef(arSession, "m_PlaneManager", planeMgr);
            SetRef(arSession, "m_RaycastManager", raycastMgr);
            SetRef(arSession, "m_AnchorManager", anchorMgr);

            var placement = appGo.AddComponent<ARPlacementController>();
            SetRef(placement, "m_Session", arSession);
            SetRef(placement, "m_ModelAnchor", anchorGo.transform);
            SetRef(placement, "m_Reticle", reticleGo.GetComponent<PlacementReticle>());

            // Experience modes, desktop input, webcam and hand tracking.
            var modes = appGo.AddComponent<ExperienceModeManager>();
            var webcam = appGo.AddComponent<WebcamManager>();
            var frames = appGo.AddComponent<WebcamFrameProvider>();
            SetRef(frames, "m_Webcam", webcam);
            SetRef(webcamBg, "m_Webcam", webcam);
            SetRef(webcamBg, "m_Camera", previewCam);
            var overlay = appGo.AddComponent<WebcamAnatomyOverlay>();
            SetRef(overlay, "m_Camera", previewCam);
            SetRef(overlay, "m_ModelAnchor", anchorGo.transform);
            var desktopInput = appGo.AddComponent<DesktopInputController>();
            SetRef(desktopInput, "m_Preview", preview);
            SetRef(desktopInput, "m_Overlay", overlay);
            var hands = appGo.AddComponent<BlazeHandTrackingProvider>();
            SetRef(hands, "m_DetectorModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(HandModelDir + "/hand_detector.onnx"));
            SetRef(hands, "m_LandmarkModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(HandModelDir + "/hand_landmarks_detector.onnx"));
            SetRef(hands, "m_Anchors", AssetDatabase.LoadAssetAtPath<TextAsset>(HandModelDir + "/blazehand_anchors.csv"));
            var handGestures = appGo.AddComponent<GestureRecognitionManager>();
            SetRef(handGestures, "m_ProviderBehaviour", hands);
            SetRef(handGestures, "m_Background", webcamBg);
            SetRef(handGestures, "m_Webcam", webcam);
            handGestures.enabled = false;
            var handInteraction = appGo.AddComponent<GestureInteractionController>();
            SetRef(handInteraction, "m_Gestures", handGestures);
            SetRef(handInteraction, "m_Overlay", overlay);
            SetRef(handInteraction, "m_Camera", previewCam);
            handInteraction.enabled = false;
            var bodyTracker = appGo.AddComponent<BodyPoseTracker>();
            SetRef(bodyTracker, "m_DetectorModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(BodyModelDir + "/pose_detection.onnx"));
            SetRef(bodyTracker, "m_LandmarkModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(BodyModelDir + "/pose_landmarks_detector_full.onnx"));
            SetRef(bodyTracker, "m_Anchors", AssetDatabase.LoadAssetAtPath<TextAsset>(BodyModelDir + "/blazepose_anchors.csv"));
            var bodyFitter = appGo.AddComponent<BodyAnatomyFitter>();
            SetRef(bodyFitter, "m_Tracker", bodyTracker);
            SetRef(bodyFitter, "m_Overlay", overlay);
            SetRef(bodyFitter, "m_Background", webcamBg);
            SetRef(bodyFitter, "m_Webcam", webcam);
            SetRef(bodyFitter, "m_Camera", previewCam);
            SetRef(bodyFitter, "m_ModelAnchor", anchorGo.transform);

            var interaction = appGo.AddComponent<InteractionController>();
            SetRef(interaction, "m_Webcam", overlay);
            SetRef(interaction, "m_Gestures", gestures);
            SetRef(interaction, "m_Placement", placement);
            SetRef(interaction, "m_Session", arSession);
            SetRef(interaction, "m_Preview", preview);
            SetRef(interaction, "m_Model", model);

            var app = appGo.AddComponent<AppController>();
            SetRef(app, "m_Catalog", catalog);
            SetRef(app, "m_ModelAnchor", anchorGo.transform);
            SetRef(app, "m_Model", model);
            SetRef(app, "m_Breathing", breathing);
            SetRef(app, "m_ARSession", arSession);
            SetRef(app, "m_Placement", placement);
            SetRef(app, "m_Interaction", interaction);
            SetRef(app, "m_Gestures", gestures);
            SetRef(app, "m_Preview", preview);
            SetRef(app, "m_UI", router);
            SetRef(app, "m_Atlas", atlas);
            SetRef(app, "m_AtlasPlayer", atlasPlayer);
            SetRef(app, "m_Modes", modes);
            SetRef(app, "m_DesktopInput", desktopInput);
            SetRef(app, "m_Webcam", webcam);
            SetRef(app, "m_WebcamFrames", frames);
            SetRef(app, "m_WebcamBackground", webcamBg);
            SetRef(app, "m_WebcamOverlay", overlay);
            SetRef(app, "m_HandProvider", hands);
            SetRef(app, "m_HandGestures", handGestures);
            SetRef(app, "m_HandInteraction", handInteraction);
            SetRef(app, "m_BodyTracker", bodyTracker);
            SetRef(app, "m_BodyFitter", bodyFitter);

            var automation = appGo.AddComponent<AutomationRunner>();
            SetRef(automation, "m_App", app);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Anatomia] Main scene built: " + ScenePath);
        }
    }
}
