using Anatomia.Anatomy;
using Anatomia.Simulation;
using Anatomia.VR;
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
using TrackedPoseDriver = UnityEngine.InputSystem.XR.TrackedPoseDriver;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Builds Scenes/VR.unity: XR rig (HMD + two controllers with rays), the full-body atlas, a
    /// world-space menu and organ panel, and the VR controllers (OpenXR started on demand).
    /// </summary>
    public static class VRSceneBuilder
    {
        public const string VRScenePath = AnatomiaSceneBuilder.Root + "/Scenes/VR.unity";
        public const string ButtonMaterialPath = AnatomiaSceneBuilder.Root + "/Art/Materials/M_VRButton.mat";
        public const string RayMaterialPath = AnatomiaSceneBuilder.Root + "/Art/Materials/M_VRRay.mat";
        public const string FloorMaterialPath = AnatomiaSceneBuilder.Root + "/Art/Materials/M_VRFloor.mat";
        public const string HandMaterialPath = AnatomiaSceneBuilder.Root + "/Art/Materials/M_VRHologramHand.mat";

        static Material Mat(string path, string shader, Color color)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new System.Exception($"Field '{field}' not found on {target.GetType().Name}");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Controller(string name, Transform parent, string hand, Material rayMat, out LineRenderer line)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(hand == "LeftHand" ? -0.2f : 0.2f, 1.1f, 0.3f);
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction(name + " Position", InputActionType.Value, $"<XRController>{{{hand}}}/devicePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction(name + " Rotation", InputActionType.Value, $"<XRController>{{{hand}}}/deviceRotation", expectedControlType: "Quaternion"));
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Visual";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = new Vector3(0.035f, 0.06f, 0.035f);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(AnatomiaSceneBuilder.OrganMaterialPath);
            line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.006f; line.endWidth = 0.002f;
            line.sharedMaterial = rayMat;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return go.transform;
        }

        static TextMesh Text(string name, Transform parent, Vector3 localPos, float charSize, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            t.fontSize = 48; t.characterSize = charSize; t.color = color; t.anchor = anchor;
            t.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            return t;
        }

        public static void Build()
        {
            var buttonMat = Mat(ButtonMaterialPath, "Anatomia/UnlitTransparent", new Color(0.95f, 0.93f, 1f, 1f));
            var rayMat = Mat(RayMaterialPath, "Sprites/Default", Color.white);
            var floorMat = Mat(FloorMaterialPath, "Anatomia/UnlitTransparent", new Color(0.16f, 0.22f, 0.36f, 0.6f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.15f; light.color = new Color(1f, 0.97f, 0.93f); light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.52f);
            var sh = new SphericalHarmonicsL2(); sh.AddAmbientLight(RenderSettings.ambientLight); RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;

            // XR rig
            var rigGo = new GameObject("XR Rig");
            var origin = rigGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rigGo.transform, false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.09f, 0.15f);
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 60f; cam.fieldOfView = 60f;
            var hmd = camGo.AddComponent<TrackedPoseDriver>();
            hmd.positionInput = new InputActionProperty(new InputAction("HMD Position", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            hmd.rotationInput = new InputActionProperty(new InputAction("HMD Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            var left = Controller("Left Controller", offset.transform, "LeftHand", rayMat, out var leftLine);
            var right = Controller("Right Controller", offset.transform, "RightHand", rayMat, out var rightLine);
            var banner = Text("Simulation Banner", camGo.transform, new Vector3(0f, 0.32f, 1.2f), 0.0035f, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter);
            banner.gameObject.SetActive(false);

            // Floor
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(6f, 6f, 1f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Model (life size, facing the user standing at the origin)
            var modelRoot = new GameObject("Model Root").transform;
            modelRoot.position = new Vector3(0f, 0f, 1.4f);
            modelRoot.rotation = Quaternion.Euler(0f, 180f, 0f);
            var atlasGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefabBuilder.AtlasPrefabPath), modelRoot);
            var atlas = atlasGo.GetComponent<AnatomyModel>();
            var player = atlasGo.GetComponent<AnatomyAnimationPlayer>();

            // Menu (left) and organ panel (right), facing the user.
            var menu = new GameObject("VR Menu").transform;
            menu.position = new Vector3(-0.86f, 1.35f, 1.55f);   // runtime anchors the explorer to the user once, then keeps it stable
            menu.rotation = Quaternion.LookRotation(new Vector3(-0.86f, -0.10f, 1.55f));
            var panel = new GameObject("Organ Panel").transform;
            panel.position = new Vector3(0.86f, 1.35f, 1.55f);
            panel.rotation = Quaternion.LookRotation(new Vector3(panel.position.x, 0f, panel.position.z));
            var panelBack = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panelBack.name = "Back";
            Object.DestroyImmediate(panelBack.GetComponent<Collider>());
            panelBack.transform.SetParent(panel, false);
            panelBack.transform.localPosition = new Vector3(0f, -0.15f, 0.01f);
            panelBack.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            panelBack.GetComponent<MeshRenderer>().sharedMaterial = buttonMat;
            var info = Text("Info", panel, new Vector3(-0.29f, 0.13f, 0f), 0.0032f, Color.white, TextAnchor.UpperLeft);

            // Controllers
            var vrGo = new GameObject("VR");
            var input = vrGo.AddComponent<VRInputController>();
            SetRef(input, "m_LeftController", left);
            SetRef(input, "m_RightController", right);
            SetRef(input, "m_Head", cam);
            var interaction = vrGo.AddComponent<VRAnatomyInteraction>();
            SetRef(interaction, "m_Input", input);
            SetRef(interaction, "m_Model", atlas);
            SetRef(interaction, "m_ModelRoot", modelRoot);
            SetRef(interaction, "m_LeftRay", leftLine);
            SetRef(interaction, "m_RightRay", rightLine);
            var manager = vrGo.AddComponent<VRExperienceManager>();
            SetRef(manager, "m_Catalog", catalog);
            SetRef(manager, "m_Model", atlas);
            SetRef(manager, "m_ModelRoot", modelRoot);
            SetRef(manager, "m_Animations", player);
            SetRef(manager, "m_Input", input);
            SetRef(manager, "m_Interaction", interaction);
            SetRef(manager, "m_Head", cam);
            SetRef(manager, "m_Rig", rigGo.transform);
            SetRef(manager, "m_MenuRoot", menu);
            SetRef(manager, "m_InfoText", info);
            SetRef(manager, "m_BannerText", banner);
            SetRef(manager, "m_ButtonMaterial", buttonMat);

            // "Monde réel" in the desktop simulation: the webcam image behind the scene.
            var webcam = vrGo.AddComponent<WebcamManager>();
            var bgGo = new GameObject("Webcam Background");
            bgGo.AddComponent<MeshFilter>();
            bgGo.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(AnatomiaSceneBuilder.WebcamMaterialPath);
            var bg = bgGo.AddComponent<WebcamBackground>();
            SetRef(bg, "m_Webcam", webcam);
            SetRef(bg, "m_Camera", cam);
            bgGo.SetActive(false);
            SetRef(manager, "m_Webcam", webcam);
            SetRef(manager, "m_WebcamBackground", bg);

            // "Corps réel" in the desktop simulation: BlazePose on the webcam lays the anatomy on the user.
            var frames = vrGo.AddComponent<WebcamFrameProvider>();
            SetRef(frames, "m_Webcam", webcam);
            var overlay = vrGo.AddComponent<WebcamAnatomyOverlay>();
            SetRef(overlay, "m_Camera", cam);
            SetRef(overlay, "m_ModelAnchor", modelRoot);
            var tracker = vrGo.AddComponent<BodyPoseTracker>();
            SetRef(tracker, "m_DetectorModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.BodyModelDir + "/pose_detection.onnx"));
            SetRef(tracker, "m_LandmarkModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.BodyModelDir + "/pose_landmarks_detector_full.onnx"));
            SetRef(tracker, "m_Anchors", AssetDatabase.LoadAssetAtPath<TextAsset>(AnatomiaSceneBuilder.BodyModelDir + "/blazepose_anchors.csv"));
            var fitter = vrGo.AddComponent<BodyAnatomyFitter>();
            SetRef(fitter, "m_Tracker", tracker);
            SetRef(fitter, "m_Overlay", overlay);
            SetRef(fitter, "m_Background", bg);
            SetRef(fitter, "m_Webcam", webcam);
            SetRef(fitter, "m_Camera", cam);
            SetRef(fitter, "m_ModelAnchor", modelRoot);
            SetRef(manager, "m_WebcamFrames", frames);
            SetRef(manager, "m_BodyOverlay", overlay);
            SetRef(manager, "m_BodyFitter", fitter);

            // Webcam hands: BlazeHand on the same frames; pinch / fist / two fists replace the controllers.
            var handProvider = vrGo.AddComponent<BlazeHandTrackingProvider>();
            SetRef(handProvider, "m_DetectorModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.HandModelDir + "/hand_detector.onnx"));
            SetRef(handProvider, "m_LandmarkModel", AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.HandModelDir + "/hand_landmarks_detector.onnx"));
            SetRef(handProvider, "m_Anchors", AssetDatabase.LoadAssetAtPath<TextAsset>(AnatomiaSceneBuilder.HandModelDir + "/blazehand_anchors.csv"));
            var handGestures = vrGo.AddComponent<GestureRecognitionManager>();
            SetRef(handGestures, "m_ProviderBehaviour", handProvider);
            SetRef(handGestures, "m_Background", bg);
            SetRef(handGestures, "m_Webcam", webcam);
            handGestures.enabled = false;
            var hands = vrGo.AddComponent<VRWebcamHands>();
            SetRef(hands, "m_Provider", handProvider);
            SetRef(hands, "m_Gestures", handGestures);
            SetRef(hands, "m_Frames", frames);
            SetRef(hands, "m_Head", cam);
            SetRef(hands, "m_Interaction", interaction);
            SetRef(hands, "m_ModelRoot", modelRoot);
            SetRef(hands, "m_Overlay", overlay);
            SetRef(hands, "m_BodyFitter", fitter);
            SetRef(hands, "m_LineMaterial", rayMat);
            var handMat = Mat(HandMaterialPath, "Anatomia/GhostHand", new Color(0.22f, 0.45f, 1f, 0.28f));
            handMat.SetColor("_RimColor", new Color(0.55f, 0.9f, 1f, 0.95f));
            SetRef(hands, "m_HandMaterial", handMat);
            SetRef(manager, "m_Hands", hands);

            EditorSceneManager.SaveScene(scene, VRScenePath);
            Debug.Log("[Anatomia] VR scene built: " + VRScenePath);
        }
    }
}
