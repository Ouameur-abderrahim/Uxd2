using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Simulation;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.BodyTracking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Management;

namespace Anatomia.VR
{
    /// <summary>
    /// Headset VR scene controller. Starts OpenXR on demand (XR is never initialised at app launch,
    /// so mobile AR and desktop modes are unaffected). Without a headset/runtime the scene runs as a
    /// clearly labelled desktop simulation (mouse = right controller, WASD / arrows = move / look).
    /// Builds the world-space menu (system toggles, exploded view, animations, exit) and the organ panel.
    /// </summary>
    public partial class VRExperienceManager : MonoBehaviour
    {
        [SerializeField] AnatomyCatalog m_Catalog;
        [SerializeField] AnatomyModel m_Model;
        [SerializeField] Transform m_ModelRoot;
        [SerializeField] AnatomyAnimationPlayer m_Animations;
        [SerializeField] VRInputController m_Input;
        [SerializeField] VRAnatomyInteraction m_Interaction;
        [SerializeField] Camera m_Head;
        [SerializeField] Transform m_Rig;
        [SerializeField] Transform m_MenuRoot;
        [SerializeField] TextMesh m_InfoText;
        [SerializeField] TextMesh m_BannerText;
        [SerializeField] Material m_ButtonMaterial;
        [Header("Real world")]
        [SerializeField] WebcamManager m_Webcam;
        [SerializeField] WebcamBackground m_WebcamBackground;
        [Header("Real body (desktop simulation)")]
        [SerializeField] WebcamFrameProvider m_WebcamFrames;
        [SerializeField] WebcamAnatomyOverlay m_BodyOverlay;
        [SerializeField] BodyAnatomyFitter m_BodyFitter;
        [SerializeField] VRWebcamHands m_Hands;

        public bool XRRunning { get; private set; }
        public bool SimulationMode { get; private set; }

        Font m_Font;
        float m_Yaw, m_Pitch;
        float m_Explode;
        readonly Dictionary<AnatomySystemId, VRButton> m_SystemButtons = new Dictionary<AnatomySystemId, VRButton>();
        Vector3 m_ModelStartPos; Quaternion m_ModelStartRot; Vector3 m_ModelStartScale;

        IEnumerator Start()
        {
            Loc.EnsureLoaded();
            var progress = new ProgressStore();
            progress.Load();
            Loc.SetLanguage(progress.Data.language == "en" ? Language.English : Language.French);
            m_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_BackgroundColor = m_Head.backgroundColor;
            m_ModelStartPos = m_ModelRoot.position; m_ModelStartRot = m_ModelRoot.rotation; m_ModelStartScale = m_ModelRoot.localScale;
            m_Model.EnsureInit();
            if (m_BodyFitter != null) m_BodyFitter.SetModelGetter(() => m_Model);
            BuildEnvironment();
            m_Model.ShowOnlySystems(AnatomySystemId.Skeletal, AnatomySystemId.Cardiovascular, AnatomySystemId.Respiratory, AnatomySystemId.Nervous);
            m_Interaction.OrganSelected += OnOrganSelected;
            BuildMenu();
            SetInfo(null, null);
            yield return StartXR();
            if (!XRRunning) EnterSimulation();
            else SetBanner("");
            yield return null;
            RecenterWorkspace();
        }

        IEnumerator StartXR()
        {
            var settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null || settings.Manager.activeLoaders == null || settings.Manager.activeLoaders.Count == 0)
            {
                Debug.Log("[Anatomia] VR: no XR loader configured for this platform.");
                yield break;
            }
            yield return settings.Manager.InitializeLoader();
            if (settings.Manager.activeLoader == null)
            {
                Debug.Log("[Anatomia] VR: OpenXR could not start (no runtime or headset).");
                yield break;
            }
            settings.Manager.StartSubsystems();
            XRRunning = true;
            Debug.Log("[Anatomia] VR: XR started with " + settings.Manager.activeLoader.name);
        }

        void StopXR()
        {
            var settings = XRGeneralSettings.Instance;
            if (!XRRunning || settings == null || settings.Manager == null) return;
            settings.Manager.StopSubsystems();
            settings.Manager.DeinitializeLoader();
            XRRunning = false;
        }

        void EnterSimulation()
        {
            SimulationMode = true;
            m_Input.Simulation = true;
            // Seated eye height, looking at the model.
            m_Head.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            m_Head.transform.localRotation = Quaternion.identity;
            SetBanner(Loc.Get("vr.simulation"));
            Debug.Log("[Anatomia] VR: desktop simulation (no headset).");
        }

        Transform m_BannerPill;
        Mesh m_BannerMesh;

        void SetBanner(string text)
        {
            if (m_BannerText == null) return;
            m_BannerText.text = Wrap(text, 66);
            bool show = !string.IsNullOrEmpty(text);
            m_BannerText.gameObject.SetActive(show);
            if (!show || m_ButtonMaterial == null) return;
            m_BannerText.color = Color.white;
            // dark rounded pill behind the banner, sized to the text
            var size = m_BannerText.GetComponent<MeshRenderer>().localBounds.size;
            var pillSize = new Vector2(size.x + 0.05f, size.y + 0.035f);
            if (m_BannerPill == null)
            {
                var go = new GameObject("Banner pill");
                go.transform.SetParent(m_BannerText.transform, false);
                go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m_ButtonMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sortingOrder = -1;
                m_BannerText.GetComponent<MeshRenderer>().sortingOrder = 1;
                Tint(r, new Color(0.11f, 0.08f, 0.22f, 0.82f));
                m_BannerPill = go.transform;
            }
            if (m_BannerMesh != null) Destroy(m_BannerMesh);
            m_BannerMesh = VRButton.RoundedRect(pillSize, Mathf.Min(0.03f, pillSize.y * 0.5f));
            m_BannerPill.GetComponent<MeshFilter>().sharedMesh = m_BannerMesh;
            m_BannerPill.localPosition = new Vector3(m_BannerText.GetComponent<MeshRenderer>().localBounds.center.x, m_BannerText.GetComponent<MeshRenderer>().localBounds.center.y, 0.004f);
        }

        static void Tint(Renderer r, Color c)
        {
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", c);
            props.SetColor("_Color", c);
            r.SetPropertyBlock(props);
        }

        GameObject Flat(Transform parent, string name, Mesh mesh, Vector3 localPos, Color color, int layer = 5, int order = -2)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m_ButtonMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = order;   // explicit layering: transparent distance sorting is unreliable for stacked flats
            Tint(r, color);
            return go;
        }

        /// <summary>Soft platform under the anatomy: a glowing ring and a disc on the floor.</summary>
        void BuildEnvironment()
        {
            if (m_ButtonMaterial == null || m_ModelRoot == null || m_Platform != null) return;
            m_Platform = new GameObject("Platform").transform;
            m_Platform.position = new Vector3(m_ModelRoot.position.x, 0.003f, m_ModelRoot.position.z);
            m_Platform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Flat(m_Platform, "Halo", VRButton.RoundedRect(new Vector2(1.5f, 1.5f), 0.75f, 24), new Vector3(0, 0, 0.002f), new Color(0.44f, 0.27f, 0.77f, 0.18f), 0, 1);
            Flat(m_Platform, "Ring", VRButton.RoundedRect(new Vector2(1.18f, 1.18f), 0.59f, 24), new Vector3(0, 0, 0.001f), new Color(0.62f, 0.48f, 0.95f, 0.85f), 0, 2);
            Flat(m_Platform, "Disc", VRButton.RoundedRect(new Vector2(1.12f, 1.12f), 0.56f, 24), Vector3.zero, new Color(0.10f, 0.15f, 0.27f, 0.92f), 0, 3);
        }

        Transform m_Platform;

        float m_NextBodyBanner;

        void Update()
        {
            UpdateMenus();
            if ((m_BodyOn || HandsOn) && Time.unscaledTime >= m_NextBodyBanner)
            {
                m_NextBodyBanner = Time.unscaledTime + 0.5f;
                string text = m_BodyOn ? Loc.Get(m_BodyFitter != null && m_BodyFitter.PersonInView ? "vr.body_found" : "vr.body_searching") : "";
                if (HandsOn)
                    text += (text.Length > 0 ? "\n" : "") + Loc.Format("vr.hands_status", m_Hands.HandCount,
                        Loc.Get("hands.gesture." + m_Hands.PrimaryGesture.ToString().ToLowerInvariant())) + "\n" + Loc.Get(m_BodyOn ? "vr.body_help" : "vr.hands_help");
                SetBanner(text);
            }
            if (SimulationMode) UpdateSimulationCamera();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ExitVR();
        }

        void UpdateSimulationCamera()
        {
            // touch (iPad via Unity Remote): drag to look, pinch / twist to scale and turn the body
            var look = m_Input.LookDelta;
            if (look != Vector2.zero)
            {
                m_Yaw -= look.x * 0.15f;
                m_Pitch = Mathf.Clamp(m_Pitch + look.y * 0.15f, -60f, 60f);
                m_Head.transform.localRotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            }
            if (!Mathf.Approximately(m_Input.PinchFactor, 1f))
                m_ModelRoot.localScale = Vector3.one * Mathf.Clamp(m_ModelRoot.localScale.x * m_Input.PinchFactor, 0.1f, 2.5f);
            if (Mathf.Abs(m_Input.TwistDegrees) > 0.01f) m_ModelRoot.Rotate(Vector3.up, -m_Input.TwistDegrees, Space.World);
            var kb = Keyboard.current;
            if (kb == null) return;
            float dt = Time.deltaTime;
            if (kb.leftArrowKey.isPressed) m_Yaw -= 70f * dt;
            if (kb.rightArrowKey.isPressed) m_Yaw += 70f * dt;
            if (kb.upArrowKey.isPressed) m_Pitch = Mathf.Clamp(m_Pitch - 50f * dt, -60f, 60f);
            if (kb.downArrowKey.isPressed) m_Pitch = Mathf.Clamp(m_Pitch + 50f * dt, -60f, 60f);
            m_Head.transform.localRotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            var move = Vector3.zero;
            if (kb.wKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed) move += Vector3.back;
            if (kb.aKey.isPressed) move += Vector3.left;
            if (kb.dKey.isPressed) move += Vector3.right;
            if (move != Vector3.zero)
            {
                var flat = Quaternion.Euler(0f, m_Yaw, 0f) * move.normalized;
                m_Rig.position += flat * 1.2f * dt;
            }
        }

        // ------------------------------------------------------------------ stable, world-space explorer
        const int PageSize = 4;
        Transform m_MenuContent, m_InfoRoot;
        TextMesh m_MenuTitle, m_PageText, m_InfoHeading, m_InfoPageText;
        VRButton m_Previous, m_Next, m_InfoPrevious, m_InfoNext, m_IsolateButton, m_HideButton;
        VRButton m_RealWorldButton, m_MenuButton, m_AnimButton, m_ExplodeButton, m_BodyButton, m_HandsButton;
        bool HandsOn => m_Hands != null && m_Hands.Enabled;
        MeshRenderer m_OrganChip;
        bool m_BodyOn;
        AnatomySystemData m_BrowsedSystem;
        OrganData m_SelectedOrgan;
        int m_MenuPage, m_InfoPage;
        bool m_ShowAnimations, m_RealWorld;
        readonly List<string> m_InfoPages = new List<string>();
        readonly List<AnatomySystemData> m_Systems = new List<AnatomySystemData>();
        readonly List<OrganData> m_Organs = new List<OrganData>();
        readonly List<AnimationModuleData> m_Modules = new List<AnimationModuleData>();

        TextMesh MenuText(Transform parent, string name, Vector3 position, string text, float size, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var label = go.AddComponent<TextMesh>();
            label.font = m_Font; label.fontSize = 64; label.characterSize = size;
            label.anchor = anchor; label.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            label.richText = false;
            label.text = text; label.color = new Color(0.19f, 0.15f, 0.29f);
            go.GetComponent<MeshRenderer>().sharedMaterial = m_Font.material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.GetComponent<MeshRenderer>().sortingOrder = 1;
            return label;
        }

        const float HeaderHeight = 0.13f;

        /// <summary>
        /// Rounded card behind a panel: soft outline, warm body and a purple header band holding the
        /// title (same palette as the 2D app). Returns the header's vertical centre.
        /// </summary>
        float Surface(Transform parent, Vector2 size, float centerY = -0.06f)
        {
            var center = new Vector3(0, centerY, 0.018f);
            float top = center.y + size.y * 0.5f;
            var card = new GameObject("Menu surface").transform;
            card.SetParent(parent, false);
            card.gameObject.layer = 5;
            Flat(card, "Outline", VRButton.RoundedRect(size + new Vector2(0.024f, 0.024f), 0.05f), center + new Vector3(0, -0.004f, 0.006f), new Color(0.07f, 0.05f, 0.16f, 0.45f), 5, -3);
            Flat(card, "Body", VRButton.RoundedRect(size, 0.04f), center, new Color(1f, 0.984f, 0.96f, 0.97f));
            float headerY = top - HeaderHeight * 0.5f - 0.012f;
            Flat(card, "Header", VRButton.RoundedRect(new Vector2(size.x - 0.024f, HeaderHeight), 0.03f), new Vector3(0, headerY, center.z - 0.004f), new Color(0.443f, 0.267f, 0.769f, 1f), 5, -1);
            Flat(card, "Divider", VRButton.RoundedRect(new Vector2(size.x - 0.12f, 0.003f), 0.0015f), new Vector3(0, -0.185f, center.z - 0.004f), new Color(0.44f, 0.27f, 0.77f, 0.25f), 5, -1);
            return headerY;
        }

        static float HeadingSize(string text) => 0.0105f * Mathf.Min(1f, 17f / Mathf.Max(1, text != null ? text.Length : 0));

        static void SetHeading(TextMesh heading, string text)
        {
            if (heading == null) return;
            heading.text = text;
            heading.characterSize = HeadingSize(text);
        }

        TextMesh Heading(Transform parent, string name, float y, string text)
        {
            // long titles shrink to stay inside the header band
            var heading = MenuText(parent, name, new Vector3(0, y, 0), text, HeadingSize(text));
            heading.color = Color.white;
            heading.fontStyle = FontStyle.Bold;
            return heading;
        }

        VRButton MenuButton(Transform parent, string key, float x, float y, float width, System.Action action, VRButtonStyle style = VRButtonStyle.Secondary)
            => VRButton.Create(parent, Loc.Get(key), new Vector3(x, y, 0), new Vector2(width, 0.085f), m_Font, m_ButtonMaterial, action, style);

        void BuildMenu()
        {
            if (m_MenuRoot == null || m_Font == null || m_ButtonMaterial == null || m_MenuContent != null) return;
            float header = Surface(m_MenuRoot, CardSize, CardCenterY);
            Heading(m_MenuRoot, "Explorer heading", header, Loc.Get("vr.explorer"));
            m_MenuTitle = MenuText(m_MenuRoot, "Page title", new Vector3(0, 0.355f, 0), "", 0.0075f);
            m_MenuContent = new GameObject("Explorer rows").transform;
            m_MenuContent.SetParent(m_MenuRoot, false);
            m_Previous = MenuButton(m_MenuRoot, "tour.prev", -0.22f, -0.24f, 0.19f, () => { m_MenuPage--; RebuildMenu(); });
            m_Next = MenuButton(m_MenuRoot, "tour.next", 0.22f, -0.24f, 0.19f, () => { m_MenuPage++; RebuildMenu(); });
            m_PageText = MenuText(m_MenuRoot, "Page number", new Vector3(0, -0.24f, 0), "", 0.007f);
            // Same tools and names as the 3D exploration toolbar: Explorer · Animer · Éclater,
            // Visite · Quiz · Réinitialiser, then the real-world tools and Quitter.
            m_MenuButton = MenuButton(m_MenuRoot, "tool.explorer", -0.215f, -0.35f, 0.20f,
                () => { m_ShowAnimations = false; m_BrowsedSystem = null; m_MenuPage = 0; RebuildMenu(); });
            m_AnimButton = MenuButton(m_MenuRoot, "tool.animations", 0, -0.35f, 0.20f,
                () => { m_ShowAnimations = !m_ShowAnimations; m_MenuPage = 0; RebuildMenu(); });
            m_ExplodeButton = MenuButton(m_MenuRoot, "tool.explode", 0.215f, -0.35f, 0.20f, ToggleExplode);
            m_TourButton = MenuButton(m_MenuRoot, "tool.tour", -0.215f, -0.46f, 0.20f, StartTour, VRButtonStyle.Primary);
            m_QuizButton = MenuButton(m_MenuRoot, "tool.quiz", 0, -0.46f, 0.20f, StartQuizOnly, VRButtonStyle.Primary);
            MenuButton(m_MenuRoot, "tool.reset", 0.215f, -0.46f, 0.20f, ResetModel);
            m_RealWorldButton = MenuButton(m_MenuRoot, "vr.real_world", -0.215f, -0.57f, 0.20f, ToggleRealWorld, VRButtonStyle.Accent);
            m_BodyButton = MenuButton(m_MenuRoot, "vr.body", 0f, -0.57f, 0.20f, ToggleBody, VRButtonStyle.Accent);
            m_HandsButton = MenuButton(m_MenuRoot, "vr.hands", 0.215f, -0.57f, 0.20f, ToggleHands, VRButtonStyle.Accent);
            MenuButton(m_MenuRoot, "vr.recenter", -0.11f, -0.68f, 0.20f, RecenterWorkspace);
            MenuButton(m_MenuRoot, "vr.exit", 0.11f, -0.68f, 0.20f, ExitVR, VRButtonStyle.Danger);
            var hint = MenuText(m_MenuRoot, "Controller hint", new Vector3(0, -0.765f, 0), Loc.Get("vr.recenter_hint").Replace('\n', ' '), 0.0048f);
            hint.color = new Color(0.39f, 0.35f, 0.46f);

            // Reuse the scene's serialized panel; no new scene references are required.
            if (m_InfoText != null)
            {
                m_InfoRoot = m_InfoText.transform.parent;
                for (int i = m_InfoRoot.childCount - 1; i >= 0; i--)
                {
                    var child = m_InfoRoot.GetChild(i);
                    if (child == m_InfoText.transform) continue;
                    child.gameObject.SetActive(false);
                }
                float infoHeader = Surface(m_InfoRoot, CardSize, CardCenterY);
                m_InfoHeading = Heading(m_InfoRoot, "Organ heading", infoHeader, Loc.Get("vr.discover"));
                m_OrganChip = Flat(m_InfoRoot, "Organ colour", VRButton.RoundedRect(new Vector2(0.024f, 0.024f), 0.012f), new Vector3(-0.315f, 0.35f, 0.006f), Color.white, 5, -1).GetComponent<MeshRenderer>();
                m_OrganChip.enabled = false;
                m_InfoText.transform.localPosition = new Vector3(-0.29f, 0.365f, -0.008f);
                m_InfoText.fontSize = 64; m_InfoText.characterSize = 0.008f;
                m_InfoText.richText = false;
                m_InfoText.color = new Color(0.19f, 0.15f, 0.29f);
                m_InfoText.GetComponent<MeshRenderer>().sortingOrder = 1;
                m_InfoPrevious = MenuButton(m_InfoRoot, "tour.prev", -0.22f, -0.24f, 0.19f, () => { m_InfoPage--; RefreshInfoPage(); });
                m_InfoNext = MenuButton(m_InfoRoot, "tour.next", 0.22f, -0.24f, 0.19f, () => { m_InfoPage++; RefreshInfoPage(); });
                m_InfoPageText = MenuText(m_InfoRoot, "Info page", new Vector3(0, -0.24f, 0), "", 0.007f);
                m_IsolateButton = MenuButton(m_InfoRoot, "organ.isolate", -0.16f, -0.35f, 0.30f, () =>
                {
                    if (m_SelectedOrgan == null) return;
                    StopAnim(); m_Model.ToggleIsolate(m_SelectedOrgan); RefreshSelectionActions();
                }, VRButtonStyle.Primary);
                m_HideButton = MenuButton(m_InfoRoot, "organ.hide", 0.16f, -0.35f, 0.30f, () =>
                {
                    if (m_SelectedOrgan == null) return;
                    StopAnim(); m_Model.SetHidden(m_SelectedOrgan, true); m_Model.ClearSelection(); SetInfo(null, null); RebuildMenu();
                });
                MenuButton(m_InfoRoot, "vr.turn_left", -0.16f, -0.46f, 0.30f, () => TurnModel(-30f));
                MenuButton(m_InfoRoot, "vr.turn_right", 0.16f, -0.46f, 0.30f, () => TurnModel(30f));
                MenuButton(m_InfoRoot, "organ.show_all", -0.16f, -0.57f, 0.30f, ShowAll);
                MenuButton(m_InfoRoot, "vr.stop_anim", 0.16f, -0.57f, 0.30f, () => { StopAnim(); SetInfo(m_SelectedOrgan, null); RebuildMenu(); });
            }
            BuildLesson();
            RebuildMenu();
            RecenterWorkspace();
        }

        void RebuildMenu()
        {
            if (m_MenuContent == null) return;
            for (int i = m_MenuContent.childCount - 1; i >= 0; i--)
            {
                var go = m_MenuContent.GetChild(i).gameObject;
                go.SetActive(false);
                if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
            }
            m_SystemButtons.Clear(); m_Systems.Clear(); m_Organs.Clear(); m_Modules.Clear();
            if (m_ShowAnimations)
            {
                foreach (var module in m_Catalog.animations)
                    if (module != null && m_Animations != null && m_Animations.CanPlay(module)) m_Modules.Add(module);
            }
            else if (m_BrowsedSystem != null)
            {
                foreach (var organ in m_BrowsedSystem.organs)
                    if (organ != null && m_Model.Organs.Contains(organ) && !m_Organs.Contains(organ)) m_Organs.Add(organ);
            }
            else foreach (var system in m_Catalog.systems)
                if (system != null && system.available && m_Model.HasSystem(system.id)) m_Systems.Add(system);
            int count = m_ShowAnimations ? m_Modules.Count : m_BrowsedSystem != null ? m_Organs.Count : m_Systems.Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)PageSize));
            m_MenuPage = Mathf.Clamp(m_MenuPage, 0, pages - 1);
            m_MenuTitle.text = Wrap(m_ShowAnimations ? Loc.Get("vr.animate") : m_BrowsedSystem != null ? Loc.Text(m_BrowsedSystem.displayName) : Loc.Get("vr.choose_system"), 30);
            m_PageText.text = $"{m_MenuPage + 1} / {pages}";
            m_Previous.SetInteractable(m_MenuPage > 0); m_Next.SetInteractable(m_MenuPage < pages - 1);
            m_MenuButton.On = !m_ShowAnimations; m_AnimButton.On = m_ShowAnimations;
            for (int row = 0; row < PageSize; row++)
            {
                int index = m_MenuPage * PageSize + row;
                if (index >= count) break;
                float y = 0.235f - row * 0.112f;
                if (m_ShowAnimations)
                {
                    var module = m_Modules[index];
                    var button = VRButton.Create(m_MenuContent, Wrap(Loc.Text(module.title), 26), new Vector3(0, y, 0), new Vector2(0.63f, 0.096f), m_Font, m_ButtonMaterial, () => PlayAnim(module.id));
                    button.On = m_Animations.Current == module;
                }
                else if (m_BrowsedSystem != null)
                {
                    var organ = m_Organs[index];
                    var button = VRButton.Create(m_MenuContent, Wrap(Loc.Text(organ.displayName), 26), new Vector3(0, y, 0), new Vector2(0.63f, 0.096f), m_Font, m_ButtonMaterial, () => SelectFromMenu(organ));
                    button.On = organ == m_SelectedOrgan;
                }
                else
                {
                    var system = m_Systems[index];
                    VRButton.Create(m_MenuContent, Wrap(Loc.Text(system.displayName), 22), new Vector3(-0.065f, y, 0), new Vector2(0.50f, 0.096f), m_Font, m_ButtonMaterial,
                        () => { m_BrowsedSystem = system; m_MenuPage = 0; RebuildMenu(); });
                    var toggle = VRButton.Create(m_MenuContent, "", new Vector3(0.26f, y, 0), new Vector2(0.11f, 0.096f), m_Font, m_ButtonMaterial,
                        () => { StopAnim(); m_Model.SetSystemVisible(system.id, !m_Model.IsSystemVisible(system.id)); RefreshSystemButtons(); });
                    m_SystemButtons[system.id] = toggle;
                }
            }
            RefreshSystemButtons();
        }

        void SelectFromMenu(OrganData organ)
        {
            if (InLesson) return; // the tour / quiz drives the selection
            StopAnim();
            // Isolation reveals even internal organs without moving the camera or the user.
            m_Model.SetHidden(organ, false);
            m_Model.Isolate(organ);
            m_Model.Select(organ);
            SetInfo(organ, null);
            RebuildMenu();
        }

        void TurnModel(float degrees)
        {
            if (m_Interaction != null) m_Interaction.ReleaseGrab();
            m_ModelRoot.Rotate(Vector3.up, degrees, Space.World);
        }

        void ShowAll()
        {
            StopAnim(); m_Model.ShowAll(); m_Model.ClearSelection(); SetInfo(null, null); RebuildMenu();
        }

        /// <summary>Place menus once beside the anatomy. They remain still while looking and aiming.</summary>
        public void RecenterWorkspace()
        {
            if (m_Head == null || m_MenuRoot == null) return;
            var forward = Vector3.ProjectOnPlane(m_Head.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            var facing = Quaternion.LookRotation(forward.normalized, Vector3.up);
            var head = m_Head.transform.position;
            // "play with the body": the cards move to the edges of the view and shrink, leaving the
            // centre of the webcam image (the person) free. Virtual-world hands keep the cards within reach.
            bool wide = m_BodyOn;
            float x = wide ? 1.22f : 0.86f, z = wide ? 1.5f : 1.55f, scale = wide ? 0.8f : 1f;
            // the cards are 1.38 m tall: lift them so the bottom row stays above the floor
            m_MenuRoot.position = head + facing * new Vector3(-x, 0.02f, z);
            m_MenuRoot.rotation = Quaternion.LookRotation(m_MenuRoot.position - head, Vector3.up);
            m_MenuRoot.localScale = Vector3.one * scale;
            if (m_InfoRoot != null)
            {
                m_InfoRoot.position = head + facing * new Vector3(x, 0.02f, z);
                m_InfoRoot.rotation = Quaternion.LookRotation(m_InfoRoot.position - head, Vector3.up);
                m_InfoRoot.localScale = Vector3.one * scale;
            }
        }

        void UpdateMenus()
        {
            if (m_Input != null && (m_Input.Left.PrimaryDown || m_Input.Right.PrimaryDown)) RecenterWorkspace();
        }

        /// <summary>
        /// "Monde réel": in the desktop simulation the computer's webcam becomes the background; on a
        /// headset the runtime is asked for alpha-blended passthrough (only honoured by runtimes that
        /// support it).
        /// </summary>
        /// <summary>
        /// The app is for children: while the real world (webcam image or passthrough, where the
        /// anatomy can be laid on a real person) is shown, the reproductive system is not displayed,
        /// selectable or offered in the menu.
        /// </summary>
        void ApplyChildSafety()
        {
            if (m_Model == null) return;
            if (m_RealWorld)
            {
                m_Model.SetRestrictedSystems(AnatomySystemId.Reproductive);
                if (m_SelectedOrgan != null && m_Model.IsRestricted(m_SelectedOrgan)) SetInfo(null, null);
                if (m_BrowsedSystem != null && m_Model.IsSystemRestricted(m_BrowsedSystem.id)) { m_BrowsedSystem = null; m_MenuPage = 0; }
            }
            else m_Model.SetRestrictedSystems();
            RebuildMenu();
        }

        void ToggleRealWorld()
        {
            if (m_RealWorld && m_BodyOn) StopBody();
            m_RealWorld = !m_RealWorld;
            if (m_RealWorldButton != null) m_RealWorldButton.On = m_RealWorld;
            ApplyChildSafety();
            if (XRRunning)
            {
                VRPassthrough.TrySetRealWorld(m_RealWorld);
                m_Head.clearFlags = CameraClearFlags.SolidColor;
                m_Head.backgroundColor = m_RealWorld ? new Color(0f, 0f, 0f, 0f) : m_BackgroundColor;
                SetBanner(m_RealWorld ? Loc.Get("vr.real_world_headset") : "");
                return;
            }
            if (m_Webcam == null || m_WebcamBackground == null) return;
            if (m_RealWorld)
            {
                m_WebcamBackground.gameObject.SetActive(true);
                m_Webcam.StartCamera();
            }
            else
            {
                if (!HandsOn) m_Webcam.StopCamera(); // the virtual-world hands still need the webcam
                m_WebcamBackground.gameObject.SetActive(false);
            }
            SetBanner(Loc.Get("vr.simulation") + (m_RealWorld ? "\n" + Loc.Get("vr.real_world_sim") : ""));
        }

        Color m_BackgroundColor;

        void RefreshSystemButtons()
        {
            foreach (var kv in m_SystemButtons)
            {
                bool visible = m_Model.IsSystemVisible(kv.Key);
                kv.Value.On = visible;
                kv.Value.Label = Loc.Get(visible ? "vr.visible" : "vr.hidden");
            }
        }

        void ToggleExplode()
        {
            StopAnim();
            m_Explode = m_Explode > 0.01f ? 0f : 0.6f;
            m_Model.SetExplode(m_Explode);
            if (m_ExplodeButton != null) m_ExplodeButton.On = m_Explode > 0;
        }

        void PlayAnim(string id)
        {
            var module = m_Catalog.FindAnimation(id);
            if (module == null || m_Animations == null || !m_Animations.CanPlay(module)) return;
            m_Model.SetExplode(0f); m_Explode = 0f;
            m_Model.ShowAll();
            m_Model.ClearSelection();
            m_SelectedOrgan = null;
            RefreshSelectionActions();
            if (m_ExplodeButton != null) m_ExplodeButton.On = false;
            m_Model.ShowOnlySystems(module.systems.ToArray());
            m_Animations.Play(module);
            RebuildMenu();
            SetHeading(m_InfoHeading, Loc.Get("vr.animate"));
            SetInfoText(Loc.Text(module.title) + "\n\n" + Wrap(Loc.Text(module.description), 40) + "\n\n" + Loc.Get("anim.simplified"));
        }

        void StopAnim()
        {
            if (m_Animations != null) m_Animations.Stop();
        }

        void ResetModel()
        {
            EndLesson();
            if (m_BodyOn) StopBody();
            StopAnim();
            m_Interaction?.ReleaseGrab();
            m_Model.ResetState();
            m_Model.SetExplode(0f); m_Explode = 0f;
            m_Model.ShowOnlySystems(AnatomySystemId.Skeletal, AnatomySystemId.Cardiovascular, AnatomySystemId.Respiratory, AnatomySystemId.Nervous);
            m_ModelRoot.SetPositionAndRotation(m_ModelStartPos, m_ModelStartRot);
            m_ModelRoot.localScale = m_ModelStartScale;
            m_BrowsedSystem = null; m_MenuPage = 0; m_ShowAnimations = false;
            if (m_ExplodeButton != null) m_ExplodeButton.On = false;
            SetInfo(null, null);
            RebuildMenu();
        }

        // ------------------------------------------------------------------ real body (simulation)
        /// <summary>
        /// "Corps réel": the webcam faces the user; BlazePose finds their shoulders and hips and the
        /// anatomy is laid on their body in the webcam image (desktop simulation only: a headset's
        /// own cameras are not accessible here).
        /// </summary>
        void ToggleBody()
        {
            if (XRRunning) { SetBanner(Loc.Get("vr.body_headset")); return; }
            if (m_BodyOn) StopBody();
            else StartCoroutine(StartBody());
        }

        IEnumerator StartBody()
        {
            if (m_BodyFitter == null || m_BodyOverlay == null || m_WebcamFrames == null || m_Webcam == null) { SetBanner(Loc.Get("vr.body_failed")); yield break; }
            m_BodyOn = true;
            if (m_BodyButton != null) m_BodyButton.On = true;
            if (!m_RealWorld) ToggleRealWorld();
            SetBanner(Loc.Get("vr.body_on"));
            float t0 = Time.realtimeSinceStartup;
            while (m_BodyOn && !m_Webcam.IsRunning && Time.realtimeSinceStartup - t0 < 8f
                   && m_Webcam.State != WebcamState.PermissionDenied && m_Webcam.State != WebcamState.NoDevice && m_Webcam.State != WebcamState.Error)
                yield return null;
            if (!m_BodyOn) yield break;
            if (!m_Webcam.IsRunning) { StopBody(); SetBanner(Loc.Get("vr.body_failed") + "\n" + Loc.Get("webcam.state." + m_Webcam.State.ToString().ToLowerInvariant())); yield break; }
            StopAnim();
            m_Model.SetExplode(0f); m_Explode = 0f;
            if (m_ExplodeButton != null) m_ExplodeButton.On = false;
            m_Interaction.ReleaseGrab();
            m_Interaction.AllowManipulation = false;
            m_BodyOverlay.ActivateFollowOnly();
            if (!m_BodyFitter.Begin(m_WebcamFrames)) { StopBody(); SetBanner(Loc.Get("vr.body_failed")); yield break; }
            Debug.Log("[Anatomia] VR: real body follow started.");
            // play with the body only: hands become the controllers
            if (!HandsOn) StartHandsNow();
            RecenterWorkspace();
        }

        void StopBody()
        {
            m_BodyOn = false;
            if (m_BodyButton != null) m_BodyButton.On = false;
            m_BodyFitter?.End();
            m_BodyOverlay?.Deactivate();
            if (m_Interaction != null) m_Interaction.AllowManipulation = true;
            m_ModelRoot.SetPositionAndRotation(m_ModelStartPos, m_ModelStartRot);
            m_ModelRoot.localScale = m_ModelStartScale;
            SetBanner(SimulationMode ? Loc.Get("vr.simulation") + (m_RealWorld ? "\n" + Loc.Get("vr.real_world_sim") : "") : "");
            RecenterWorkspace();
        }

        void ToggleHands()
        {
            if (XRRunning) { SetBanner(Loc.Get("vr.hands_headset")); return; }
            if (HandsOn) StopHands();
            else StartCoroutine(StartHands());
        }

        IEnumerator StartHands()
        {
            if (m_Hands == null || m_Webcam == null) { SetBanner(Loc.Get("vr.hands_failed")); yield break; }
            if (m_HandsButton != null) m_HandsButton.On = true;
            // the hands live in the virtual world: the webcam runs without becoming the background
            if (!m_Webcam.IsRunning) m_Webcam.StartCamera();
            float t0 = Time.realtimeSinceStartup;
            while (!m_Webcam.IsRunning && Time.realtimeSinceStartup - t0 < 8f
                   && m_Webcam.State != WebcamState.PermissionDenied && m_Webcam.State != WebcamState.NoDevice && m_Webcam.State != WebcamState.Error)
                yield return null;
            if (!m_Webcam.IsRunning) { if (m_HandsButton != null) m_HandsButton.On = false; SetBanner(Loc.Get("vr.hands_failed")); yield break; }
            StartHandsNow();
            RecenterWorkspace();
        }

        void StartHandsNow()
        {
            bool ok = m_Hands != null && m_Hands.Begin();
            if (m_HandsButton != null) m_HandsButton.On = ok;
            if (!ok) SetBanner(Loc.Get("vr.hands_failed"));
            else Debug.Log("[Anatomia] VR: webcam hands started.");
        }

        void StopHands()
        {
            m_Hands?.End();
            if (m_HandsButton != null) m_HandsButton.On = false;
            if (!m_RealWorld && !m_BodyOn && m_Webcam != null && !XRRunning) m_Webcam.StopCamera();
            if (!m_BodyOn) SetBanner(SimulationMode ? Loc.Get("vr.simulation") + (m_RealWorld ? "\n" + Loc.Get("vr.real_world_sim") : "") : "");
            RecenterWorkspace();
        }

        public void ExitVR()
        {
            EndLesson();
            if (m_BodyOn) StopBody();
            if (HandsOn) StopHands();
            StopAnim();
            StopXR();
            SceneLoader.LoadMain();
        }

        void OnDestroy()
        {
            if (m_Interaction != null) m_Interaction.OrganSelected -= OnOrganSelected;
            if (m_RealWorld && XRRunning) VRPassthrough.TrySetRealWorld(false);
            StopXR();
        }

        // ------------------------------------------------------------------ info panel
        void OnOrganSelected(OrganData organ, OrganView part)
        {
            if (LessonOnOrganSelected(organ)) return; // guided tour / quiz in progress
            SetInfo(organ, part); RebuildMenu();
        }

        void SetInfo(OrganData organ, OrganView part)
        {
            m_SelectedOrgan = organ;
            RefreshSelectionActions();
            SetHeading(m_InfoHeading, Loc.Get("vr.discover"));
            if (m_OrganChip != null)
            {
                m_OrganChip.enabled = organ != null;
                if (organ != null) Tint(m_OrganChip, new Color(organ.color.r, organ.color.g, organ.color.b, 1f));
            }
            if (organ == null) { SetInfoText(Loc.Get("vr.help")); return; }
            var sb = new StringBuilder();
            sb.AppendLine(Loc.Text(organ.displayName).ToUpperInvariant());
            if (part != null && !string.IsNullOrEmpty(Loc.Text(part.PartName))) sb.AppendLine(Loc.Text(part.PartName));
            sb.AppendLine(organ.latinName);
            sb.AppendLine();
            sb.AppendLine(Wrap(Loc.Text(organ.description), 42));
            sb.AppendLine();
            sb.Append(Wrap(Loc.Text(organ.function), 42));
            SetInfoText(sb.ToString());
        }

        void RefreshSelectionActions()
        {
            m_IsolateButton?.SetInteractable(m_SelectedOrgan != null);
            m_HideButton?.SetInteractable(m_SelectedOrgan != null);
            if (m_IsolateButton != null)
            {
                m_IsolateButton.On = m_SelectedOrgan != null && m_Model.Isolated == m_SelectedOrgan;
                m_IsolateButton.Label = Loc.Get(m_IsolateButton.On ? "organ.show_all" : "organ.isolate");
            }
        }

        void SetInfoText(string text)
        {
            m_InfoPages.Clear();
            var lines = Wrap(text, 36).Split('\n');
            for (int i = 0; i < lines.Length; i += 10)
                m_InfoPages.Add(string.Join("\n", lines, i, Mathf.Min(10, lines.Length - i)));
            m_InfoPage = 0;
            RefreshInfoPage();
        }

        void RefreshInfoPage()
        {
            if (m_InfoText == null || m_InfoPages.Count == 0) return;
            m_InfoPage = Mathf.Clamp(m_InfoPage, 0, m_InfoPages.Count - 1);
            m_InfoText.text = m_InfoPages[m_InfoPage];
            m_InfoText.transform.localScale = Vector3.one;
            var size = m_InfoText.GetComponent<MeshRenderer>().localBounds.size;
            float scale = Mathf.Min(1f, 0.60f / Mathf.Max(size.x, 0.001f), 0.49f / Mathf.Max(size.y, 0.001f));
            m_InfoText.transform.localScale = Vector3.one * scale;
            if (m_InfoPageText != null) m_InfoPageText.text = $"{m_InfoPage + 1} / {m_InfoPages.Count}";
            m_InfoPrevious?.SetInteractable(m_InfoPage > 0);
            m_InfoNext?.SetInteractable(m_InfoPage < m_InfoPages.Count - 1);
        }

        /// <summary>Wrap each paragraph separately, including words longer than a line.</summary>
        public static string Wrap(string text, int width)
        {
            if (string.IsNullOrEmpty(text)) return "";
            width = Mathf.Max(1, width);
            var result = new StringBuilder();
            var paragraphs = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0) result.Append('\n');
                int line = 0;
                foreach (var word in paragraphs[p].Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line > 0 && line + word.Length + 1 > width) { result.Append('\n'); line = 0; }
                    else if (line > 0) { result.Append(' '); line++; }
                    for (int i = 0; i < word.Length; i++)
                    {
                        if (line == width) { result.Append('\n'); line = 0; }
                        result.Append(word[i]); line++;
                    }
                }
            }
            return result.ToString();
        }
    }
}
