using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>
    /// Builds every screen from its UXML asset (serialized references), switches screens with a
    /// short fade, keeps the safe area and the phone/tablet layout classes up to date, and answers
    /// "is this screen point over interactive UI?" for the gesture system.
    /// </summary>
    public class UIRouter : MonoBehaviour
    {
        [SerializeField] UIDocument m_Document;
        [SerializeField] StyleSheet m_Theme;

        [Header("Screens (UXML)")]
        [SerializeField] VisualTreeAsset m_Splash;
        [SerializeField] VisualTreeAsset m_Home;
        [SerializeField] VisualTreeAsset m_Systems;
        [SerializeField] VisualTreeAsset m_ARScan;
        [SerializeField] VisualTreeAsset m_Explore;
        [SerializeField] VisualTreeAsset m_Breathing;
        [SerializeField] VisualTreeAsset m_Quiz;
        [SerializeField] VisualTreeAsset m_Results;
        [SerializeField] VisualTreeAsset m_Credits;
        [SerializeField] VisualTreeAsset m_ModeSelect;
        [SerializeField] VisualTreeAsset m_Atlas;
        [SerializeField] VisualTreeAsset m_Dashboard;

        [Tooltip("Panel width (dp) from which the tablet layout is used.")]
        [SerializeField] float m_TabletMinWidth = 720f;

        public const string TabletClass = "layout-tablet";
        public const string PhoneClass = "layout-phone";
        public const string LandscapeClass = "orientation-landscape";

        readonly Dictionary<ScreenId, UIScreen> m_Screens = new Dictionary<ScreenId, UIScreen>();
        VisualElement m_AppRoot, m_ScreenLayer;
        Rect m_LastSafeArea;
        AppController m_App;

        public UIScreen Current { get; private set; }
        public LabelOverlay Labels { get; private set; }
        public VisualElement AppRoot => m_AppRoot;
        public bool IsTablet { get; private set; }
        public UIDocument Document => m_Document;

        public void Initialize(AppController app)
        {
            m_App = app;
            if (m_Document == null) { Debug.LogError("[Anatomia] UIRouter has no UIDocument.", this); return; }
            var root = m_Document.rootVisualElement;
            root.Clear();
            if (m_Theme != null) root.styleSheets.Add(m_Theme);

            m_AppRoot = new VisualElement { name = "app-root", pickingMode = PickingMode.Ignore };
            m_AppRoot.AddToClassList("app-root");
            root.Add(m_AppRoot);
            root.pickingMode = PickingMode.Ignore;

            Labels = new LabelOverlay();
            m_AppRoot.Add(Labels);

            m_ScreenLayer = new VisualElement { name = "screen-layer", pickingMode = PickingMode.Ignore };
            m_ScreenLayer.AddToClassList("screen-layer");
            m_AppRoot.Add(m_ScreenLayer);

            Register(new SplashScreen(), m_Splash);
            Register(new HomeScreen(), m_Home);
            Register(new SystemsScreen(), m_Systems);
            Register(new ARScanScreen(), m_ARScan);
            Register(new ExploreScreen(), m_Explore);
            Register(new BreathingScreen(), m_Breathing);
            Register(new QuizScreen(), m_Quiz);
            Register(new ResultsScreen(), m_Results);
            Register(new CreditsScreen(), m_Credits);
            Register(new ModeSelectScreen(), m_ModeSelect);
            Register(new AtlasScreen(), m_Atlas);
            Register(new DashboardScreen(), m_Dashboard);

            m_AppRoot.RegisterCallback<GeometryChangedEvent>(_ => UpdateLayoutClasses());
            EventBus<LanguageChangedEvent>.Subscribe(OnLanguageChanged);
        }

        void OnDestroy() => EventBus<LanguageChangedEvent>.Unsubscribe(OnLanguageChanged);

        void Register(UIScreen screen, VisualTreeAsset asset)
        {
            if (asset == null)
            {
                Debug.LogError($"[Anatomia] Missing UXML for screen {screen.Id}.", this);
                return;
            }
            var container = asset.Instantiate();
            container.name = "screen-" + screen.Id.ToString().ToLowerInvariant();
            container.pickingMode = PickingMode.Ignore;
            container.AddToClassList("screen-container");
            container.style.display = DisplayStyle.None;
            m_ScreenLayer.Add(container);
            screen.Attach(container, m_App, this);
            m_Screens[screen.Id] = screen;
        }

        public T Get<T>(ScreenId id) where T : UIScreen => m_Screens.TryGetValue(id, out var s) ? s as T : null;

        public void Show(ScreenId id, object args = null)
        {
            if (!m_Screens.TryGetValue(id, out var next)) { Debug.LogError($"[Anatomia] Unknown screen {id}"); return; }
            if (Current != null && Current != next)
            {
                Current.OnHide();
                Current.SetVisible(false);
                Current.Root.style.display = DisplayStyle.None;
            }
            Current = next;
            var r = next.Root;
            r.style.display = DisplayStyle.Flex;
            r.AddToClassList("screen--hidden");
            r.schedule.Execute(() => r.RemoveFromClassList("screen--hidden")).StartingIn(16);
            next.SetVisible(true);
            next.OnShow(args);
            EventBus<ScreenChangedEvent>.Publish(new ScreenChangedEvent { Screen = id });
        }

        void OnLanguageChanged(LanguageChangedEvent e)
        {
            foreach (var s in m_Screens.Values) s.ApplyLocalization();
        }

        void Update()
        {
            if (m_AppRoot == null) return;
            if (Screen.safeArea != m_LastSafeArea) ApplySafeArea();
            Current?.Tick();
        }

        void ApplySafeArea()
        {
            var panel = m_AppRoot.panel;
            if (panel == null) return;
            m_LastSafeArea = Screen.safeArea;
            var sa = Screen.safeArea;
            // Screen space has its origin bottom-left; panel space top-left.
            var topLeft = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(sa.xMin, Screen.height - sa.yMax));
            var bottomRight = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(sa.xMax, Screen.height - sa.yMin));
            var full = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(Screen.width, Screen.height));
            m_ScreenLayer.style.paddingLeft = Mathf.Max(0f, topLeft.x);
            m_ScreenLayer.style.paddingTop = Mathf.Max(0f, topLeft.y);
            m_ScreenLayer.style.paddingRight = Mathf.Max(0f, full.x - bottomRight.x);
            m_ScreenLayer.style.paddingBottom = Mathf.Max(0f, full.y - bottomRight.y);
        }

        void UpdateLayoutClasses()
        {
            var size = m_AppRoot.layout.size;
            if (size.x <= 0f) return;
            IsTablet = Mathf.Min(size.x, size.y) >= m_TabletMinWidth * 0.75f && Mathf.Max(size.x, size.y) >= m_TabletMinWidth;
            m_AppRoot.EnableInClassList(TabletClass, IsTablet);
            m_AppRoot.EnableInClassList(PhoneClass, !IsTablet);
            m_AppRoot.EnableInClassList(LandscapeClass, size.x > size.y);
        }

        /// <summary>True while a text field (e.g. organ search) has keyboard focus: shortcuts are disabled.</summary>
        public bool IsTextFieldFocused
        {
            get
            {
                var focused = m_AppRoot?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
            }
        }

        /// <summary>True if <paramref name="screenPos"/> (pixels, origin bottom-left) is over pickable UI.</summary>
        public bool IsPointerOverUI(Vector2 screenPos)
        {
            var panel = m_AppRoot?.panel;
            if (panel == null) return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var picked = panel.Pick(panelPos);
            return picked != null && picked != m_Document.rootVisualElement;
        }
    }
}
