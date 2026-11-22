using System.Collections;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Desktop;
using Anatomia.Education;
using Anatomia.Simulation;
using Anatomia.UI;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.BodyTracking;
using Anatomia.WebcamXR.HandTracking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Anatomia.Core
{
    /// <summary>
    /// Composition root and application flow. Every dependency is a serialized reference wired by
    /// the editor scene builder (Anatomia ▸ Build ▸ Main Scene) — no runtime Find calls.
    ///
    /// Flow: Splash → Home → Systems → (AR scan → place) | (3D preview) → Explore      (respiratory thorax module)
    ///       Home → Mode selection → Mobile AR | Desktop 3D | Webcam XR → Atlas         (full-body atlas)
    ///                             → Headset VR (separate scene)
    ///       Explore/Atlas ↔ Breathing / Quiz → Results → Home
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class AppController : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] AnatomyCatalog m_Catalog;

        [Header("Model")]
        [SerializeField] Transform m_ModelAnchor;
        [SerializeField] AnatomyModel m_Model;
        [SerializeField] BreathingSimulation m_Breathing;

        [Header("AR & interaction")]
        [SerializeField] ARSessionController m_ARSession;
        [SerializeField] ARPlacementController m_Placement;
        [SerializeField] InteractionController m_Interaction;
        [SerializeField] GestureInput m_Gestures;
        [SerializeField] PreviewCameraController m_Preview;

        [Header("Full-body atlas")]
        [SerializeField] AnatomyModel m_Atlas;
        [SerializeField] AnatomyAnimationPlayer m_AtlasPlayer;

        [Header("Experience modes")]
        [SerializeField] ExperienceModeManager m_Modes;
        [SerializeField] DesktopInputController m_DesktopInput;
        [SerializeField] WebcamManager m_Webcam;
        [SerializeField] WebcamFrameProvider m_WebcamFrames;
        [SerializeField] WebcamBackground m_WebcamBackground;
        [SerializeField] WebcamAnatomyOverlay m_WebcamOverlay;
        [SerializeField] BlazeHandTrackingProvider m_HandProvider;
        [SerializeField] GestureRecognitionManager m_HandGestures;
        [SerializeField] GestureInteractionController m_HandInteraction;
        [SerializeField] BodyPoseTracker m_BodyTracker;
        [SerializeField] BodyAnatomyFitter m_BodyFitter;

        [Header("UI")]
        [SerializeField] UIRouter m_UI;
        [SerializeField] float m_SplashMinSeconds = 2.2f;

        public AnatomyCatalog Catalog => m_Catalog;
        /// <summary>The active anatomy model (thorax module or full-body atlas).</summary>
        public AnatomyModel Model => m_ActiveModel != null ? m_ActiveModel : m_Model;
        public AnatomyModel Thorax => m_Model;
        public AnatomyModel Atlas => m_Atlas;
        public bool IsAtlasActive => m_Atlas != null && m_ActiveModel == m_Atlas;
        /// <summary>Breathing rig of the active model (null if the model has none).</summary>
        public BreathingSimulation Breathing => IsAtlasActive ? m_AtlasBreathing : m_Breathing;
        public AnatomyAnimationPlayer Animations => m_AtlasPlayer;
        public ExperienceModeManager Modes => m_Modes;
        public DesktopInputController DesktopInput => m_DesktopInput;
        public WebcamManager Webcam => m_Webcam;
        public WebcamBackground WebcamBackground => m_WebcamBackground;
        public WebcamAnatomyOverlay WebcamOverlay => m_WebcamOverlay;
        public BlazeHandTrackingProvider HandProvider => m_HandProvider;
        public GestureRecognitionManager HandGestures => m_HandGestures;
        public bool HandTrackingEnabled { get; private set; }
        public BodyPoseTracker BodyTracker => m_BodyTracker;
        public BodyAnatomyFitter BodyFitter => m_BodyFitter;
        public bool BodyFollowEnabled => m_BodyFitter != null && m_BodyFitter.Enabled;
        public ARPlacementController Placement => m_Placement;
        public ARSessionController ARSession => m_ARSession;
        public PreviewCameraController Preview => m_Preview;
        public UIRouter UI => m_UI;
        public ProgressStore Progress { get; private set; }
        public AnatomySystemData CurrentSystem { get; private set; }
        public ViewMode Mode { get; private set; } = ViewMode.None;
        public bool ARSupported => m_ARSession != null && m_ARSession.IsSupported;
        public bool BootCompleted { get; private set; }
        public float BootProgress { get; private set; }
        public QuizSession LastQuiz { get; private set; }

        AnatomyModel m_ActiveModel;
        BreathingSimulation m_AtlasBreathing;
        float m_PreviewFov = 40f;

        public Camera ActiveCamera => Mode == ViewMode.AR && m_ARSession != null ? m_ARSession.ARCamera
                                    : m_Preview != null ? m_Preview.Camera : Camera.main;

        bool ValidateReferences()
        {
            bool ok = true;
            void Check(Object o, string n) { if (o == null) { Debug.LogError($"[Anatomia] AppController: missing reference '{n}'. Run Anatomia ▸ Build ▸ Main Scene.", this); ok = false; } }
            Check(m_Catalog, nameof(m_Catalog));
            Check(m_ModelAnchor, nameof(m_ModelAnchor));
            Check(m_Model, nameof(m_Model));
            Check(m_Breathing, nameof(m_Breathing));
            Check(m_ARSession, nameof(m_ARSession));
            Check(m_Placement, nameof(m_Placement));
            Check(m_Interaction, nameof(m_Interaction));
            Check(m_Gestures, nameof(m_Gestures));
            Check(m_Preview, nameof(m_Preview));
            Check(m_UI, nameof(m_UI));
            Check(m_Atlas, nameof(m_Atlas));
            Check(m_AtlasPlayer, nameof(m_AtlasPlayer));
            Check(m_Modes, nameof(m_Modes));
            Check(m_DesktopInput, nameof(m_DesktopInput));
            Check(m_Webcam, nameof(m_Webcam));
            Check(m_WebcamFrames, nameof(m_WebcamFrames));
            Check(m_WebcamBackground, nameof(m_WebcamBackground));
            Check(m_WebcamOverlay, nameof(m_WebcamOverlay));
            Check(m_HandProvider, nameof(m_HandProvider));
            Check(m_HandGestures, nameof(m_HandGestures));
            Check(m_HandInteraction, nameof(m_HandInteraction));
            Check(m_BodyTracker, nameof(m_BodyTracker));
            Check(m_BodyFitter, nameof(m_BodyFitter));
            return ok;
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Progress = new ProgressStore();
            Progress.Load();
            Loc.EnsureLoaded();
            Loc.SetLanguage(Progress.Data.language == "en" ? Language.English : Language.French);
        }

        void Start()
        {
            if (!ValidateReferences()) { enabled = false; return; }
            m_Gestures.IsOverUI = m_UI.IsPointerOverUI;
            m_AtlasBreathing = m_Atlas.GetComponent<BreathingSimulation>();
            m_PreviewFov = m_Preview.Camera.fieldOfView;
            m_HandInteraction.SetModelGetter(() => Model);
            m_BodyFitter.SetModelGetter(() => Model);
            m_DesktopInput.CanUseKeyboard = () => !m_UI.IsTextFieldFocused;
            UseAtlas(false);
            m_UI.Initialize(this);
            SetMode(ViewMode.None);
            // Splash animation on launch, then Home. Coming back from VR goes straight to Home.
            bool quick = SceneLoader.ConsumeSkipSplash();
            m_UI.Show(ScreenId.Splash);
            StartCoroutine(Boot(quick ? 0f : m_SplashMinSeconds));
        }

        void OnEnable()
        {
            EventBus<OrganSelectedEvent>.Subscribe(OnOrganSelected);
            EventBus<ModelPlacedEvent>.Subscribe(OnModelPlaced);
            EventBus<ScreenChangedEvent>.Subscribe(OnScreenChanged);
        }

        void OnDisable()
        {
            EventBus<OrganSelectedEvent>.Unsubscribe(OnOrganSelected);
            EventBus<ModelPlacedEvent>.Unsubscribe(OnModelPlaced);
            EventBus<ScreenChangedEvent>.Unsubscribe(OnScreenChanged);
        }

        IEnumerator Boot(float minSeconds)
        {
            float start = Time.realtimeSinceStartup;
            bool arDone = false;
            StartCoroutine(m_ARSession.CheckSupport(_ => arDone = true));
            while (!arDone || Time.realtimeSinceStartup - start < minSeconds)
            {
                BootProgress = (minSeconds > 0f ? Mathf.Clamp01((Time.realtimeSinceStartup - start) / minSeconds) : 1f) * (arDone ? 1f : 0.9f);
                yield return null;
            }
            BootProgress = 1f;
            BootCompleted = true;
            m_Model.EnsureInit();
            m_Breathing.EnsureInit();
            m_Atlas.EnsureInit();
            Debug.Log($"[Anatomia] Boot complete. AR supported: {ARSupported}");
            GoHome();
        }

        void Update()
        {
            var kb = Keyboard.current;
            // Android back button is mapped to Escape by the Input System.
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();
        }

        void LateUpdate()
        {
            if (m_UI != null && m_UI.Labels != null && m_UI.Labels.IsShown && Mode != ViewMode.None)
            {
                var screen = m_UI.Current as ILabelProvider;
                m_UI.Labels.Refresh(ActiveCamera, Model, screen != null ? screen.LabelFor : (System.Func<OrganData, string>)DefaultLabel);
            }
        }

        static string DefaultLabel(OrganData organ) => Loc.Text(organ.displayName);

        // ---------------- View modes ----------------

        /// <summary>Activates the full-body atlas (true) or the respiratory thorax module (false).</summary>
        public void UseAtlas(bool atlas)
        {
            var next = atlas ? m_Atlas : m_Model;
            if (m_AtlasPlayer != null && !atlas) m_AtlasPlayer.Stop();
            m_Model.gameObject.SetActive(!atlas);
            m_Atlas.gameObject.SetActive(atlas);
            bool changed = m_ActiveModel != next;
            m_ActiveModel = next;
            m_Interaction.SetModel(next);
            // Life-size thorax (~42 cm) vs. full body (~1.75 m): the atlas starts at table size in AR.
            if (atlas) m_Placement.SetScaleRange(0.3f, 0.06f, 1.2f);
            else m_Placement.SetScaleRange(1f, 0.25f, 3f);
            if (changed) EventBus<ActiveModelChangedEvent>.Publish(new ActiveModelChangedEvent { Model = next });
        }

        float ModelHeight => Model.TryGetAllBounds(out var b) ? b.size.y / Mathf.Max(0.001f, m_ModelAnchor.lossyScale.y) : 1f;

        public void SetMode(ViewMode mode)
        {
            if (Mode == ViewMode.Webcam && mode != ViewMode.Webcam) LeaveWebcam();
            Mode = mode;
            ApplyChildSafety(mode == ViewMode.Webcam);
            m_Interaction.SetMode(mode);
            m_DesktopInput.Mode = mode == ViewMode.Preview ? DesktopInputController.Target.Orbit
                                : mode == ViewMode.Webcam ? DesktopInputController.Target.Webcam : DesktopInputController.Target.None;
            switch (mode)
            {
                case ViewMode.AR:
                    m_Preview.gameObject.SetActive(false);
                    m_ARSession.SetActive(true);
                    m_ModelAnchor.SetParent(null, false);
                    m_Placement.BeginScanning();
                    break;
                case ViewMode.Preview:
                    m_Placement.Stop();
                    m_ARSession.SetActive(false);
                    m_Preview.gameObject.SetActive(true);
                    m_ModelAnchor.SetParent(null, false);
                    m_ModelAnchor.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    m_ModelAnchor.localScale = Vector3.one;
                    m_ModelAnchor.gameObject.SetActive(true);
                    if (Model.TryGetAllBounds(out var b)) m_Preview.Frame(b, true);
                    break;
                case ViewMode.Webcam:
                    m_Placement.Stop();
                    m_ARSession.SetActive(false);
                    m_Preview.gameObject.SetActive(true);
                    m_Preview.enabled = false;            // the webcam is a fixed viewpoint
                    m_ModelAnchor.SetParent(null, false);
                    m_ModelAnchor.localScale = Vector3.one;
                    m_ModelAnchor.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    m_ModelAnchor.gameObject.SetActive(true);
                    m_WebcamOverlay.Activate(ModelHeight);
                    m_WebcamBackground.gameObject.SetActive(true);
                    m_Webcam.StartCamera();
                    break;
                default:
                    m_Placement.Stop();
                    m_ARSession.SetActive(false);
                    m_Preview.gameObject.SetActive(true);
                    m_ModelAnchor.gameObject.SetActive(false);
                    break;
            }
        }

        void LeaveWebcam()
        {
            SetHandTracking(false);
            SetBodyFollow(false);
            m_Webcam.StopCamera();
            m_WebcamOverlay.Deactivate();
            m_WebcamBackground.gameObject.SetActive(false);
            m_Preview.enabled = true;
            m_Preview.Camera.fieldOfView = m_PreviewFov;
        }

        /// <summary>Starts/stops webcam hand tracking (Webcam XR only). Returns the effective state.</summary>
        public bool SetHandTracking(bool on)
        {
            if (on && Mode == ViewMode.Webcam && m_HandProvider.StartTracking(m_WebcamFrames)) HandTrackingEnabled = true;
            else { m_HandProvider.StopTracking(); HandTrackingEnabled = false; }
            m_HandGestures.enabled = HandTrackingEnabled;
            m_HandInteraction.enabled = HandTrackingEnabled;
            return HandTrackingEnabled;
        }

        /// <summary>
        /// "Corps réel" (Webcam XR only): detects the person facing the camera and lays the anatomy
        /// on their body, live. Returns the effective state.
        /// </summary>
        public bool SetBodyFollow(bool on)
        {
            if (on && Mode == ViewMode.Webcam && m_Webcam.IsRunning) { if (!m_BodyFitter.Enabled) m_BodyFitter.Begin(m_WebcamFrames); }
            else if (m_BodyFitter.Enabled || !on) m_BodyFitter.End();
            return m_BodyFitter.Enabled;
        }

        /// <summary>Keeps the 3D-mode model visible in the screen area not covered by panels.</summary>
        public void SetViewport(Vector2 offset, float zoom = 1f)
        {
            if (m_Preview != null) m_Preview.SetViewport(offset, zoom);
        }

        /// <summary>
        /// The app is for children: in Webcam XR (anatomy over a real person's image) the reproductive
        /// system is not displayed, selectable or listed. Other modes show the full atlas.
        /// </summary>
        void ApplyChildSafety(bool webcam)
        {
            var restricted = webcam ? new[] { AnatomySystemId.Reproductive } : new AnatomySystemId[0];
            m_Atlas.SetRestrictedSystems(restricted);
            m_Model.SetRestrictedSystems(restricted);
            if (webcam && CurrentSystem != null && m_Atlas.IsSystemRestricted(CurrentSystem.id)) CurrentSystem = null;
        }

        // ---------------- Navigation ----------------

        public void GoHome()
        {
            StopBreathing();
            StopAnimations();
            SetMode(ViewMode.None);
            m_UI.Show(ScreenId.Home);
        }

        // ---------------- Experience modes (full-body atlas) ----------------

        /// <summary>True while the user explores the full-body atlas (any mode), false in the thorax module.</summary>
        public bool AtlasContext { get; private set; }

        public void OpenModeSelect()
        {
            StopBreathing();
            StopAnimations();
            SetMode(ViewMode.None);
            m_UI.Show(ScreenId.ModeSelect);
        }

        public ModeAvailability CheckMode(ExperienceMode mode)
        {
            int cams = 0;
            if (mode == ExperienceMode.WebcamXR) { m_Webcam.RefreshDevices(); cams = m_Webcam.Devices.Count; }
            return m_Modes.Check(mode, ARSupported, cams);
        }

        /// <summary>Opens the full-body atlas in the requested mode, optionally showing a single system.</summary>
        public void StartExperience(ExperienceMode mode, AnatomySystemData focus = null)
        {
            var availability = CheckMode(mode);
            if (!availability.Available) { Debug.LogWarning($"[Anatomia] Mode {mode} unavailable: {availability.ReasonKey}"); return; }
            m_Modes.SetMode(mode);
            Progress.AddHistory("mode", focus != null ? focus.Key : "", mode.ToString());
            Progress.Save();
            if (mode == ExperienceMode.HeadsetVR) { SceneLoader.LoadVR(); return; }
            StopBreathing();
            AtlasContext = true;
            UseAtlas(true);
            CurrentSystem = focus;
            m_Atlas.ResetState();
            if (focus != null) m_Atlas.ShowOnlySystems(focus.id);
            else m_Atlas.ShowOnlySystems(AnatomySystemId.Skeletal, AnatomySystemId.Cardiovascular, AnatomySystemId.Respiratory,
                                         AnatomySystemId.Digestive, AnatomySystemId.Nervous, AnatomySystemId.Urinary);
            switch (mode)
            {
                case ExperienceMode.MobileAR:
                    SetMode(ViewMode.AR);
                    m_UI.Show(ScreenId.ARScan);
                    break;
                case ExperienceMode.WebcamXR:
                    SetMode(ViewMode.Webcam);
                    m_UI.Show(ScreenId.Atlas);
                    break;
                default:
                    SetMode(ViewMode.Preview);
                    m_UI.Show(ScreenId.Atlas);
                    break;
            }
        }

        public void OpenAtlas() => m_UI.Show(ScreenId.Atlas);

        /// <summary>Sets the system the atlas focuses on (null = whole body).</summary>
        public void SetCurrentSystem(AnatomySystemData system) => CurrentSystem = system;

        readonly System.Collections.Generic.List<OrganData> m_AnimHidden = new System.Collections.Generic.List<OrganData>();

        public void StopAnimations()
        {
            if (m_AtlasPlayer != null) m_AtlasPlayer.Stop();
            foreach (var o in m_AnimHidden) if (m_Atlas != null) m_Atlas.SetHidden(o, false);
            m_AnimHidden.Clear();
        }

        public void PlayAnimation(AnimationModuleData module)
        {
            if (module == null || !IsAtlasActive) return;
            m_Atlas.ClearSelection();
            m_Atlas.Isolate(null);
            m_Atlas.ShowOnlySystems(module.systems.ToArray());
            var forced = new System.Collections.Generic.List<OrganData>();
            foreach (var id in module.showOrgans) { var o = m_Catalog.FindOrgan(id); if (o != null) forced.Add(o); }
            m_Atlas.SetForcedVisible(forced);
            // Ligaments do not follow the bones in joint animations: hide them meanwhile.
            m_AnimHidden.Clear();
            if (module.tracks.Exists(t => t.effect == AnimationEffect.JointRotation))
            {
                var joints = m_Catalog.FindOrgan("joints");
                if (joints != null && !m_Atlas.IsHidden(joints)) { m_Atlas.SetHidden(joints, true); m_AnimHidden.Add(joints); }
            }
            m_AtlasPlayer.Play(module);
            if (Progress.MarkAnimationViewed(module.id))
            {
                foreach (var sid in module.systems) { var sys = m_Catalog.Find(sid); if (sys != null) Progress.MarkBreathingViewed(sys.Key); }
            }
            Progress.AddHistory("animation", module.systems.Count > 0 ? AnatomySystems.Key(module.systems[0]) : "", module.id);
            Progress.Save();
        }

        /// <summary>System listing this organ: the current system if it does, else the organ's own system.</summary>
        public AnatomySystemData SystemOf(OrganData organ)
        {
            if (organ == null || m_Catalog == null) return null;
            if (CurrentSystem != null && CurrentSystem.organs.Contains(organ)) return CurrentSystem;
            var own = m_Catalog.Find(organ.system);
            if (own != null && own.organs.Contains(organ)) return own;
            foreach (var s in m_Catalog.systems) if (s != null && s.organs.Contains(organ)) return s;
            return null;
        }

        public void GoSystems()
        {
            StopBreathing();
            SetMode(ViewMode.None);
            m_UI.Show(ScreenId.Systems);
        }

        public AnatomySystemData DefaultSystem
        {
            get
            {
                if (m_Catalog == null) return null;
                foreach (var s in m_Catalog.systems) if (s != null && s.available) return s;
                return null;
            }
        }

        /// <summary>Opens a system in AR (if supported and requested) or in the 3D preview.</summary>
        public void StartSystem(AnatomySystemData system, bool useAR)
        {
            if (system == null || !system.available) return;
            if (!system.hasDetailedModule)
            {
                // Every other system is explored in the full-body atlas, filtered on that system.
                var mode = useAR && ARSupported ? ExperienceMode.MobileAR
                         : (m_Modes.Current == ExperienceMode.WebcamXR && CheckMode(ExperienceMode.WebcamXR).Available ? ExperienceMode.WebcamXR : ExperienceMode.Desktop3D);
                StartExperience(mode, system);
                return;
            }
            AtlasContext = false;
            UseAtlas(false);
            CurrentSystem = system;
            m_Model.ResetState();
            m_Breathing.ResetCycle();
            if (useAR && ARSupported)
            {
                SetMode(ViewMode.AR);
                m_UI.Show(ScreenId.ARScan);
            }
            else
            {
                SetMode(ViewMode.Preview);
                m_UI.Show(ScreenId.Explore);
            }
        }

        public void SwitchToPreview()
        {
            SetMode(ViewMode.Preview);
            m_UI.Show(ScreenId.Explore);
        }

        public void RestartPlacement()
        {
            if (Mode != ViewMode.AR) return;
            m_Placement.BeginScanning();
            m_UI.Show(ScreenId.ARScan);
        }

        void OnModelPlaced(ModelPlacedEvent e)
        {
            if (m_UI.Current != null && m_UI.Current.Id == ScreenId.ARScan) m_UI.Show(AtlasContext ? ScreenId.Atlas : ScreenId.Explore);
        }

        /// <summary>Returns to the exploration screen of the current context (thorax Explore or Atlas).</summary>
        public void OpenExplore()
        {
            if (AtlasContext && IsAtlasActive) { m_UI.Show(ScreenId.Atlas); return; }
            m_UI.Show(ScreenId.Explore);
        }

        public void StartBreathing()
        {
            EnsureModelMode();
            StopAnimations();
            Model.ClearSelection();
            m_UI.Show(ScreenId.Breathing);
            if (CurrentSystem != null) { Progress.MarkBreathingViewed(CurrentSystem.Key); Progress.Save(); }
        }

        public void StopBreathing()
        {
            if (m_Breathing != null) m_Breathing.ResetCycle();
        }

        public void StartQuiz()
        {
            if (CurrentSystem == null) CurrentSystem = DefaultSystem;
            if (CurrentSystem == null || CurrentSystem.quiz == null) return;
            EnsureModelMode();
            StopBreathing();
            StopAnimations();
            Model.ResetState();
            if (IsAtlasActive)
            {
                Model.ShowOnlySystems(CurrentSystem.id);
                if (Mode == ViewMode.Preview && Model.TryGetVisibleBounds(out var qb)) m_Preview.Frame(qb, true);
            }
            m_UI.Show(ScreenId.Quiz, new QuizSession(CurrentSystem.quiz, true, System.Environment.TickCount));
        }

        public void FinishQuiz(QuizSession session)
        {
            LastQuiz = session;
            if (CurrentSystem != null && session != null)
            {
                Progress.RecordQuiz(CurrentSystem.Key, session.Score, session.MaxScore);
                Progress.AddHistory("quiz", CurrentSystem.Key, CurrentSystem.quiz != null ? CurrentSystem.quiz.id : "", session.Score, session.MaxScore);
                Progress.Save();
            }
            Model.ResetState();
            m_UI.Show(ScreenId.Results, session);
        }

        public void ShowProgress()
        {
            if (CurrentSystem == null) CurrentSystem = DefaultSystem;
            m_UI.Show(ScreenId.Results, null);
        }

        public void ShowDashboard() => m_UI.Show(ScreenId.Dashboard);

        public void ShowCredits() => m_UI.Show(ScreenId.Credits);

        public void CompleteTour()
        {
            if (CurrentSystem == null) return;
            Progress.MarkTourCompleted(CurrentSystem.Key);
            Progress.AddHistory("tour", CurrentSystem.Key, "");
            Progress.Save();
        }

        void EnsureModelMode()
        {
            if (Mode == ViewMode.None) SetMode(ViewMode.Preview);
        }

        public void Back()
        {
            var current = m_UI.Current;
            if (current == null || current.OnBack()) return;
            switch (current.Id)
            {
                case ScreenId.Systems:
                case ScreenId.Credits:
                case ScreenId.Results:
                case ScreenId.Dashboard:
                case ScreenId.ModeSelect:
                    GoHome(); break;
                case ScreenId.ARScan:
                    if (AtlasContext) OpenModeSelect(); else GoSystems();
                    break;
                case ScreenId.Explore:
                    GoSystems(); break;
                case ScreenId.Atlas:
                    OpenModeSelect(); break;
                case ScreenId.Breathing:
                    StopBreathing(); OpenExplore(); break;
                case ScreenId.Quiz:
                    Model.ResetState(); OpenExplore(); break;
                case ScreenId.Home:
                    break; // stay; Android users leave with the home gesture
            }
        }

        // ---------------- Settings ----------------

        public void ToggleLanguage()
        {
            var next = Loc.Current == Language.French ? Language.English : Language.French;
            Loc.SetLanguage(next);
            Progress.Data.language = next == Language.English ? "en" : "fr";
            Progress.Save();
        }

        // ---------------- Events ----------------

        void OnOrganSelected(OrganSelectedEvent e)
        {
            if (e.Organ == null) return;
            var sys = SystemOf(e.Organ);
            if (sys == null) return;
            if (Progress.MarkOrganViewed(sys.Key, e.Organ.id))
            {
                Progress.AddHistory("organ", sys.Key, e.Organ.id);
                Progress.Save();
                int viewed = Progress.GetSystem(sys.Key).organsViewed.Count;
                (m_UI.Current as IToastHost)?.ShowToast(
                    Loc.Format("explore.discovered", Loc.Text(e.Organ.displayName), viewed, sys.organs.Count));
            }
        }

        void OnScreenChanged(ScreenChangedEvent e)
        {
            var screen = m_UI.Current;
            bool interactive = screen != null && screen.Uses3DInteraction && Mode != ViewMode.None;
            m_Gestures.enabled = interactive;
            bool explore = e.Screen == ScreenId.Explore || e.Screen == ScreenId.Atlas;
            m_Interaction.AllowPicking = explore || e.Screen == ScreenId.Quiz;
            m_Interaction.AllowManipulation = explore || e.Screen == ScreenId.Breathing || e.Screen == ScreenId.Quiz;
            m_HandInteraction.AllowPicking = m_Interaction.AllowPicking;
            if (!explore && e.Screen != ScreenId.Breathing && e.Screen != ScreenId.Quiz)
                m_UI.Labels.SetShown(false);
        }

        void OnDestroy()
        {
            Progress?.Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Progress?.Save();
        }
    }

    /// <summary>Screens able to show a short toast message.</summary>
    public interface IToastHost
    {
        void ShowToast(string text);
    }

    /// <summary>Implemented by screens that customise organ label texts.</summary>
    public interface ILabelProvider
    {
        string LabelFor(OrganData organ);
    }
}
