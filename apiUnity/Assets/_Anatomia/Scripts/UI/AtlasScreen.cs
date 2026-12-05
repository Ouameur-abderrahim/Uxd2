using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Core;
using Anatomia.Education;
using Anatomia.Simulation;
using Anatomia.WebcamXR.HandTracking;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>
    /// Full-body atlas explorer, shared by Mobile AR, Desktop 3D and Webcam XR:
    /// hierarchy (Human body › System › Organ › Structure), search, system filters and opacity,
    /// organ panel (isolate / ghost / hide / focus), camera presets, exploded view, layers, labels,
    /// guided tours, quizzes, educational animations and the webcam / hand-tracking controls.
    /// </summary>
    public class AtlasScreen : UIScreen, ILabelProvider, IToastHost
    {
        public override ScreenId Id => ScreenId.Atlas;
        public override bool Uses3DInteraction => true;

        Label m_Title, m_Mode, m_Hint, m_Toast, m_Path, m_SearchPlaceholder, m_ExplorerSummary;
        Button m_SearchClear;
        readonly Dictionary<OrganData, VisualElement> m_OrganRows = new Dictionary<OrganData, VisualElement>();
        TextField m_Search;
        VisualElement m_Explorer, m_OrganPanel, m_Views, m_AnimPanel, m_AnimBar, m_WebcamPanel, m_TourCard, m_Toolbar, m_OrganDot, m_LayersList, m_AnimSteps;
        ScrollView m_Tree, m_AnimList;
        Label m_OrganName, m_OrganLatin, m_OrganSystem, m_OrganPart, m_OrganDesc, m_OrganFunction, m_OrganFact;
        Button m_BtnIsolate, m_BtnGhost, m_BtnLabels, m_BtnExplode, m_BtnExplorer, m_BtnViews, m_BtnAnim, m_BtnWebcam, m_BtnReposition, m_BtnFocus, m_BtnExitFull;
        Slider m_ExplodeSlider, m_AnimTimeline, m_AnimSpeed;
        Label m_AnimTitle, m_AnimStepTitle, m_AnimStepText, m_AnimSpeedLabel;
        IconElement m_AnimPlayIcon;
        Label m_WebcamStatus, m_WebcamDevice, m_CamToggleLabel, m_HandsLabel, m_HandsStatus, m_BodyLabel, m_BodyStatus;
        Label m_TourStep, m_TourTitle, m_TourBody;
        TrackingBanner m_Banner;
        GestureDebugOverlay m_HandOverlay;
        IVisualElementScheduledItem m_ToastHide;

        OrganData m_Current;
        OrganView m_CurrentPart;
        GuidedTour m_Tour;
        bool m_LabelsOn, m_Fullscreen, m_ExplorerOpen;
        float m_Explode;
        readonly HashSet<AnatomySystemId> m_Expanded = new HashSet<AnatomySystemId>();
        readonly HashSet<OrganData> m_ExpandedOrgans = new HashSet<OrganData>();
        readonly Dictionary<AnatomySystemId, (IconElement eye, VisualElement row)> m_SystemRows = new Dictionary<AnatomySystemId, (IconElement, VisualElement)>();
        readonly Dictionary<AnatomyLayer, (Button eye, VisualElement row)> m_LayerRows = new Dictionary<AnatomyLayer, (Button, VisualElement)>();

        AnatomyModel Model => App.Model;

        // ================================================================== binding
        protected override void OnBind()
        {
            Btn("btn-back", () => App.Back());
            m_Title = Q<Label>("atlas-title");
            m_Mode = Q<Label>("atlas-mode");
            m_Hint = Q<Label>("atlas-hint");
            m_Toast = Q<Label>("toast");
            m_Search = Q<TextField>("search-field");
            m_SearchPlaceholder = Q<Label>("search-placeholder");
            m_Search?.RegisterValueChangedCallback(e => { Show(m_SearchPlaceholder, string.IsNullOrEmpty(e.newValue)); Show(m_SearchClear, !string.IsNullOrEmpty(e.newValue)); OpenExplorer(true); m_Tree.scrollOffset = Vector2.zero; RebuildTree(); });

            m_Explorer = Q("explorer-panel");
            m_Tree = Q<ScrollView>("explorer-tree");
            m_Path = Q<Label>("explorer-path");
            m_ExplorerSummary = Q<Label>("explorer-summary");
            Btn("btn-search-open", FocusSearch);
            m_SearchClear = Btn("btn-search-clear", () => { m_Search.value = ""; m_Search.Focus(); });
            Show(m_SearchClear, false);
            Btn("btn-explorer-collapse", () => { m_Expanded.Clear(); m_ExpandedOrgans.Clear(); RebuildTree(); });
            Btn("btn-explorer-close", () => OpenExplorer(false));
            Btn("btn-explorer-showall", ShowEverything);

            m_OrganPanel = Q("organ-panel");
            m_OrganDot = Q("organ-dot");
            m_OrganName = Q<Label>("organ-name");
            m_OrganLatin = Q<Label>("organ-latin");
            m_OrganSystem = Q<Label>("organ-system");
            m_OrganPart = Q<Label>("organ-part");
            m_OrganDesc = Q<Label>("organ-desc");
            m_OrganFunction = Q<Label>("organ-function");
            m_OrganFact = Q<Label>("organ-fact");
            Btn("btn-organ-close", () => Model.ClearSelection());
            m_BtnIsolate = Btn("btn-isolate", () => { if (m_Current) Model.ToggleIsolate(m_Current); });
            m_BtnGhost = Btn("btn-ghost", () => { if (m_Current) Model.SetGhosted(m_Current, !Model.IsGhosted(m_Current)); });
            Btn("btn-hide", HideCurrent);
            m_BtnFocus = Btn("btn-focus", FocusCurrent);

            m_Views = Q("views-panel");
            Btn("view-front", () => SetView(PreviewCameraController.ViewPreset.Front));
            Btn("view-back", () => SetView(PreviewCameraController.ViewPreset.Back));
            Btn("view-left", () => SetView(PreviewCameraController.ViewPreset.Left));
            Btn("view-right", () => SetView(PreviewCameraController.ViewPreset.Right));
            Btn("view-top", () => SetView(PreviewCameraController.ViewPreset.Top));
            Btn("view-bottom", () => SetView(PreviewCameraController.ViewPreset.Bottom));
            m_ExplodeSlider = Q<Slider>("explode-slider");
            m_ExplodeSlider?.RegisterValueChangedCallback(e => SetExplode(e.newValue));
            m_LayersList = Q("layers-list");

            m_AnimPanel = Q("anim-panel");
            m_AnimList = Q<ScrollView>("anim-list");
            m_AnimBar = Q("anim-bar");
            m_AnimTitle = Q<Label>("anim-title");
            m_AnimStepTitle = Q<Label>("anim-step-title");
            m_AnimStepText = Q<Label>("anim-step-text");
            m_AnimSteps = Q("anim-steps");
            m_AnimTimeline = Q<Slider>("anim-timeline");
            m_AnimTimeline?.RegisterValueChangedCallback(e => { if (m_TimelineDrag) App.Animations.Scrub(e.newValue); });
            m_AnimTimeline?.RegisterCallback<PointerDownEvent>(_ => m_TimelineDrag = true, TrickleDown.TrickleDown);
            m_AnimTimeline?.RegisterCallback<PointerUpEvent>(_ => m_TimelineDrag = false, TrickleDown.TrickleDown);
            m_AnimSpeed = Q<Slider>("anim-speed");
            m_AnimSpeed?.RegisterValueChangedCallback(e => { App.Animations.SetSpeed(e.newValue); UpdateSpeedLabel(); });
            m_AnimSpeedLabel = Q<Label>("anim-speed-label");
            m_AnimPlayIcon = Root.Q<IconElement>("anim-play-icon");
            Btn("btn-anim-play", ToggleAnimPlay);
            Btn("btn-anim-restart", () => App.Animations.Restart());
            Btn("btn-anim-close", StopAnimation);

            m_WebcamPanel = Q("webcam-panel");
            m_WebcamStatus = Q<Label>("webcam-status");
            m_WebcamDevice = Q<Label>("webcam-device");
            m_CamToggleLabel = Q<Label>("cam-toggle-label");
            m_HandsLabel = Q<Label>("hands-toggle-label");
            m_HandsStatus = Q<Label>("hands-status");
            m_BodyLabel = Q<Label>("body-toggle-label");
            m_BodyStatus = Q<Label>("body-status");
            Btn("btn-webcam-close", () => TogglePopover(m_WebcamPanel, false));
            Btn("btn-cam-toggle", () => { if (App.Webcam.IsRunning) { App.SetHandTracking(false); App.SetBodyFollow(false); App.Webcam.StopCamera(); } else App.Webcam.StartCamera(); });
            Btn("btn-cam-next", () => App.Webcam.SelectNext());
            Btn("btn-cam-mirror", () => App.Webcam.Mirror = !App.Webcam.Mirror);
            Btn("btn-place-reset", () => App.WebcamOverlay.ResetPlacement());
            Btn("btn-body", ToggleBodyFollow);
            Btn("btn-hands", () => { if (!App.SetHandTracking(!App.HandTrackingEnabled) && !App.HandTrackingEnabled) ShowToast(Loc.Get(App.HandProvider.StatusKey)); });

            m_TourCard = Q("tour-card");
            m_TourStep = Q<Label>("tour-step");
            m_TourTitle = Q<Label>("tour-title");
            m_TourBody = Q<Label>("tour-body");
            Btn("btn-tour-prev", () => { if (m_Tour != null && m_Tour.Previous()) ShowTourStep(); });
            Btn("btn-tour-next", TourNext);
            Btn("btn-tour-close", EndTour);

            m_Toolbar = Q("atlas-toolbar");
            m_BtnExplorer = Btn("btn-explorer", () => OpenExplorer(!m_ExplorerOpen));
            m_BtnViews = Btn("btn-views", () => TogglePopover(m_Views, !IsOpen(m_Views)));
            m_BtnExplode = Btn("btn-explode", ToggleExplode);
            m_BtnLabels = Btn("btn-labels", ToggleLabels);
            m_BtnAnim = Btn("btn-anim", () => TogglePopover(m_AnimPanel, !IsOpen(m_AnimPanel)));
            Btn("btn-tour", StartTour);
            Btn("btn-quiz", StartQuiz);
            m_BtnWebcam = Btn("btn-webcam", () => TogglePopover(m_WebcamPanel, !IsOpen(m_WebcamPanel)));
            m_BtnReposition = Btn("btn-reposition", () => App.RestartPlacement());
            Btn("btn-reset", ResetAll);
            Btn("btn-fullscreen", () => SetFullscreen(true));
            m_BtnExitFull = Btn("btn-exit-fullscreen", () => SetFullscreen(false));

            m_Banner = new TrackingBanner(Root, App);
            m_HandOverlay = new GestureDebugOverlay();
            Root.Insert(0, m_HandOverlay);

            foreach (var e in new[] { m_Explorer, m_OrganPanel, m_Views, m_AnimPanel, m_AnimBar, m_WebcamPanel, m_TourCard, m_Toast, (VisualElement)m_BtnExitFull })
                Show(e, false);
            BuildLayerRows();
        }

        public override void OnShow(object args)
        {
            EventBus<OrganTappedEvent>.Subscribe(OnOrganTapped);
            EventBus<OrganSelectedEvent>.Subscribe(OnOrganSelected);
            EventBus<AnatomyStateChangedEvent>.Subscribe(OnAnatomyChanged);
            EventBus<WebcamStateEvent>.Subscribe(OnWebcamState);
            App.Animations.StepChanged += OnAnimStep;
            var input = App.DesktopInput;
            input.ViewRequested += SetView;
            input.FocusRequested += FocusCurrent;
            input.ResetRequested += ResetAll;
            input.ExplodeToggled += ToggleExplode;
            input.HideRequested += HideCurrent;
            input.IsolateRequested += IsolateCurrent;
            input.LabelsToggled += ToggleLabels;
            input.SearchRequested += FocusSearch;
            m_Banner.Subscribe();
            m_HandOverlay.Bind(App.HandGestures);

            bool webcam = App.Mode == ViewMode.Webcam, ar = App.Mode == ViewMode.AR, preview = App.Mode == ViewMode.Preview;
            Show(m_BtnWebcam, webcam);
            Show(m_BtnReposition, ar);
            Show(m_BtnFocus, preview);
            Show(m_BtnViews, true);
            Router.Labels.SetShown(m_LabelsOn);
            SetFullscreen(false);
            RefreshHeader();
            RebuildTree();
            BuildAnimList();
            RefreshLayers();
            RefreshToolStates();
            // Desktop / tablet start with the explorer open; phones keep the model visible.
            OpenExplorer(Router.IsTablet && !ar);
            if (webcam) TogglePopover(m_WebcamPanel, true);
            RefreshWebcamPanel();
            if (Model.Selected != null) OnOrganSelected(new OrganSelectedEvent { Organ = Model.Selected });
            else Show(m_OrganPanel, false);
            UpdateLayout();
        }

        public override void OnHide()
        {
            EventBus<OrganTappedEvent>.Unsubscribe(OnOrganTapped);
            EventBus<OrganSelectedEvent>.Unsubscribe(OnOrganSelected);
            EventBus<AnatomyStateChangedEvent>.Unsubscribe(OnAnatomyChanged);
            EventBus<WebcamStateEvent>.Unsubscribe(OnWebcamState);
            App.Animations.StepChanged -= OnAnimStep;
            var input = App.DesktopInput;
            input.ViewRequested -= SetView;
            input.FocusRequested -= FocusCurrent;
            input.ResetRequested -= ResetAll;
            input.ExplodeToggled -= ToggleExplode;
            input.HideRequested -= HideCurrent;
            input.IsolateRequested -= IsolateCurrent;
            input.LabelsToggled -= ToggleLabels;
            input.SearchRequested -= FocusSearch;
            m_Banner.Unsubscribe();
            if (m_Tour != null) EndTour();
            if (App.Animations.Current != null && Router.Current != null && Router.Current.Id != ScreenId.Atlas) StopAnimation();
            m_Search?.Blur();
        }

        public override bool OnBack()
        {
            if (m_Fullscreen) { SetFullscreen(false); return true; }
            if (m_Tour != null) { EndTour(); return true; }
            if (App.Animations.Current != null) { StopAnimation(); return true; }
            foreach (var p in new[] { m_Views, m_AnimPanel, m_WebcamPanel })
                if (IsOpen(p)) { TogglePopover(p, false); return true; }
            if (!string.IsNullOrEmpty(m_Search?.value)) { m_Search.value = ""; return true; }
            if (Model.Selected != null) { Model.ClearSelection(); return true; }
            return false;
        }

        protected override void OnLanguageChanged()
        {
            if (!IsVisible) return;
            RefreshHeader();
            RebuildTree();
            BuildAnimList();
            BuildLayerRows();
            RefreshLayers();
            if (m_Current != null) FillOrganPanel();
            if (m_Tour != null) ShowTourStep();
            if (App.Animations.Current != null) { OnAnimStep(App.Animations.StepIndex); BuildStepMarks(); }
            RefreshWebcamPanel();
            UpdateSpeedLabel();
        }

        public override void Tick()
        {
            if (App.Animations.Current != null && m_AnimTimeline != null && !m_TimelineDrag)
                m_AnimTimeline.SetValueWithoutNotify(App.Animations.Time01);
            if (App.Mode == ViewMode.Webcam)
            {
                m_HandOverlay.Refresh();
                if (Time.frameCount % 15 == 0) RefreshWebcamPanel();
            }
        }

        void RefreshHeader()
        {
            var sys = App.CurrentSystem;
            SetText(m_Title, sys != null ? Loc.Text(sys.displayName) : Loc.Get("atlas.title"));
            string key = App.Mode == ViewMode.AR ? "mode.ar.name" : App.Mode == ViewMode.Webcam ? "mode.webcam.name" : "mode.desktop.name";
            SetText(m_Mode, Loc.Get(key));
        }

        // ================================================================== layout helpers
        static bool IsOpen(VisualElement e) => e != null && e.style.display == DisplayStyle.Flex;

        void TogglePopover(VisualElement panel, bool open)
        {
            foreach (var p in new[] { m_Views, m_AnimPanel, m_WebcamPanel }) Show(p, p == panel && open);
            if (open && panel == m_AnimPanel) BuildAnimList();
            if (open && panel == m_Views) RefreshLayers();
            if (open && panel == m_WebcamPanel) RefreshWebcamPanel();
            RefreshToolStates();
            UpdateLayout();
        }

        void OpenExplorer(bool open)
        {
            m_ExplorerOpen = open;
            Show(m_Explorer, open && !m_Fullscreen);
            RefreshToolStates();
            UpdateLayout();
        }

        void SetFullscreen(bool on)
        {
            m_Fullscreen = on;
            Root.EnableInClassList("atlas--fullscreen", on);
            Show(Root.Q(className: "atlas-toolbar-wrap"), !on);
            Show(Root.Q(className: "topbar"), !on);
            Show(m_BtnExitFull, on);
            if (on) { foreach (var p in new[] { m_Views, m_AnimPanel, m_WebcamPanel }) Show(p, false); Show(m_Explorer, false); Show(m_OrganPanel, false); }
            else { Show(m_Explorer, m_ExplorerOpen); if (m_Current != null && m_Tour == null) Show(m_OrganPanel, true); }
            UpdateLayout();
        }

        void RefreshToolStates()
        {
            m_BtnExplorer?.EnableInClassList("tool--active", m_ExplorerOpen);
            m_BtnViews?.EnableInClassList("tool--active", IsOpen(m_Views));
            m_BtnAnim?.EnableInClassList("tool--active", IsOpen(m_AnimPanel) || App.Animations.Current != null);
            m_BtnWebcam?.EnableInClassList("tool--active", IsOpen(m_WebcamPanel));
            m_BtnLabels?.EnableInClassList("tool--active", m_LabelsOn);
            m_BtnExplode?.EnableInClassList("tool--active", m_Explode > 0.01f);
        }

        /// <summary>Keeps the model in the free part of the screen (3D mode only).</summary>
        void UpdateLayout()
        {
            bool left = IsOpen(m_Explorer);
            bool right = IsOpen(m_OrganPanel) || IsOpen(m_TourCard) || IsOpen(m_AnimBar) || IsOpen(m_WebcamPanel);
            bool popover = IsOpen(m_Views) || IsOpen(m_AnimPanel);
            Root.EnableInClassList("atlas--right-open", right);
            Root.EnableInClassList("atlas--left-open", left);
            bool hint = !left && !right && !popover && !m_Fullscreen && !m_LabelsOn;
            Show(m_Hint, hint);
            SetText(m_Hint, Loc.Get(App.Mode == ViewMode.AR ? "explore.hint_ar" : App.Mode == ViewMode.Webcam ? "atlas.hint_webcam" : "atlas.hint_3d"));
            if (App.Mode != ViewMode.Preview) return;
            if (Router.IsTablet)
            {
                float x = (left ? 0.13f : 0f) - (right ? 0.15f : 0f);
                App.SetViewport(new Vector2(x, 0.03f), 1f);
            }
            else if (left || right || popover) App.SetViewport(new Vector2(0f, 0.22f), 1.35f);
            else App.SetViewport(new Vector2(0f, 0.04f), 1f);
        }

        // ================================================================== explorer tree
        void ShowEverything()
        {
            Model.ShowAll();
            Model.ShowOnlySystems();
            RebuildTree();
        }

        IEnumerable<AnatomySystemData> AtlasSystems()
        {
            foreach (var s in App.Catalog.systems)
                if (s != null && s.available && Model.HasSystem(s.id)) yield return s;
        }

        bool HasParts(OrganData o)
        {
            foreach (var p in Model.Parts) if (p != null && p.Organ == o) return true;
            return false;
        }

        void RebuildTree()
        {
            if (m_Tree == null) return;
            var previousScroll = m_Tree.scrollOffset;
            m_Tree.Clear();
            // Retain the scroll position across visibility and selection updates.
            m_Tree.schedule.Execute(() => m_Tree.scrollOffset = previousScroll);
            m_SystemRows.Clear(); m_OrganRows.Clear();
            RefreshExplorerSummary();
            string q = m_Search != null ? m_Search.value : null;
            if (!string.IsNullOrWhiteSpace(q))
            {
                SetText(m_Path, Loc.Get("atlas.search_results"));
                var organs = new List<OrganData>();
                foreach (var s in AtlasSystems()) foreach (var o in s.organs) if (o != null && !organs.Contains(o) && HasParts(o)) organs.Add(o);
                var results = AnatomySearch.Search(organs, q, 25, o => { var s = App.SystemOf(o); return s != null ? Loc.Text(s.displayName) : null; });
                if (results.Count == 0)
                {
                    var none = new Label(Loc.Get("atlas.no_results"));
                    none.AddToClassList("text-2");
                    m_Tree.Add(none);
                    var clear = new Button(() => m_Search.value = "") { text = Loc.Get("atlas.clear_search") };
                    clear.AddToClassList("explorer-shortcut");
                    m_Tree.Add(clear);
                }
                foreach (var r in results) m_Tree.Add(OrganRow(r.Organ, App.SystemOf(r.Organ), true));
                return;
            }
            UpdatePath();
            var rootRow = new VisualElement();
            rootRow.AddToClassList("tree-root");
            rootRow.Add(new IconElement("body"));
            var rootLabel = new Label(Loc.Get("atlas.body"));
            rootLabel.AddToClassList("tree-root__label");
            rootRow.Add(rootLabel);
            m_Tree.Add(rootRow);
            foreach (var s in AtlasSystems()) m_Tree.Add(SystemNode(s));
        }

        VisualElement SystemNode(AnatomySystemData s)
        {
            var node = new VisualElement();
            node.AddToClassList("tree-system");
            var row = new VisualElement();
            row.AddToClassList("tree-row");
            row.AddToClassList("tree-row--system");
            var eyeBtn = new Button(() => { Model.SetSystemVisible(s.id, !Model.IsSystemVisible(s.id)); });
            eyeBtn.AddToClassList("tree-eye");
            eyeBtn.tooltip = Loc.Get("atlas.toggle_visibility");
            var eye = new IconElement(Model.IsSystemVisible(s.id) ? "eye" : "eye-off");
            eyeBtn.Add(eye);
            row.Add(eyeBtn);
            var badge = new VisualElement();
            badge.AddToClassList("tree-badge");
            badge.style.backgroundColor = s.accentColor;
            badge.Add(new IconElement(s.icon));
            row.Add(badge);
            var expanded = m_Expanded.Contains(s.id);
            var label = new Button(() =>
            {
                bool wasExpanded = m_Expanded.Contains(s.id);
                m_Expanded.Clear();
                if (!wasExpanded) m_Expanded.Add(s.id);
                RebuildTree();
            });
            label.AddToClassList("tree-label");
            var name = new Label(Loc.Text(s.displayName));
            name.AddToClassList("tree-label__name");
            label.Add(name);
            int count = 0;
            foreach (var o in s.organs) if (o != null && HasParts(o)) count++;
            var meta = new Label(Loc.Format("atlas.organ_count", count));
            meta.AddToClassList("tree-label__meta");
            label.Add(meta);
            row.Add(label);
            var chevron = new IconElement("forward");
            chevron.EnableInClassList("tree-chevron--open", expanded);
            chevron.AddToClassList("tree-chevron");
            label.Add(chevron);
            node.Add(row);
            row.EnableInClassList("tree-row--hidden", !Model.IsSystemVisible(s.id));
            m_SystemRows[s.id] = (eye, row);
            if (!expanded) return node;

            var body = new VisualElement();
            body.AddToClassList("tree-children");
            var opRow = new VisualElement();
            opRow.AddToClassList("tree-opacity");
            var opLabel = new Label(Loc.Get("atlas.opacity"));
            opLabel.AddToClassList("tree-label__meta");
            opRow.Add(opLabel);
            var slider = new Slider(0.05f, 1f) { value = Model.GetSystemOpacity(s.id) };
            slider.AddToClassList("slider");
            slider.AddToClassList("fill");
            slider.RegisterValueChangedCallback(e => Model.SetSystemOpacity(s.id, e.newValue));
            opRow.Add(slider);
            var only = new Button(() => { Model.ShowOnlySystems(s.id); App.SetCurrentSystem(s); RefreshHeader(); RebuildTree(); }) { text = Loc.Get("atlas.only") };
            only.AddToClassList("tree-only");
            opRow.Add(only);
            body.Add(opRow);
            foreach (var o in s.organs)
                if (o != null && HasParts(o)) body.Add(OrganRow(o, s, false));
            node.Add(body);
            return node;
        }

        VisualElement OrganRow(OrganData o, AnatomySystemData s, bool showSystem)
        {
            var node = new VisualElement();
            var row = new VisualElement();
            row.AddToClassList("tree-row");
            row.AddToClassList("tree-row--organ");
            m_OrganRows[o] = row;
            if (o == m_Current) row.AddToClassList("tree-row--selected");
            if (!Model.IsOrganVisible(o)) row.AddToClassList("tree-row--hidden");
            var dot = new VisualElement();
            dot.AddToClassList("tree-dot");
            dot.style.backgroundColor = o.color;
            row.Add(dot);
            var label = new Button(() => SelectFromTree(o, null));
            label.AddToClassList("tree-label");
            var name = new Label(Loc.Text(o.displayName));
            name.AddToClassList("tree-label__name");
            label.Add(name);
            if (showSystem && s != null)
            {
                var meta = new Label(Loc.Text(s.displayName));
                meta.AddToClassList("tree-label__meta");
                label.Add(meta);
            }
            row.Add(label);
            var parts = new List<OrganView>(Model.PartsOf(o));
            if (parts.Count > 1)
            {
                bool open = m_ExpandedOrgans.Contains(o);
                var exp = new Button(() => { if (!m_ExpandedOrgans.Remove(o)) m_ExpandedOrgans.Add(o); RebuildTree(); });
                exp.AddToClassList("tree-eye");
                exp.Add(new IconElement(open ? "close" : "tree"));
                row.Add(exp);
                node.Add(row);
                if (open)
                {
                    var list = new VisualElement();
                    list.AddToClassList("tree-children");
                    list.AddToClassList("tree-children--parts");
                    foreach (var p in parts)
                    {
                        var part = p;
                        string pn = Loc.Text(part.PartName);
                        var b = new Button(() => SelectFromTree(o, part)) { text = string.IsNullOrEmpty(pn) ? Loc.Get("atlas.whole") : pn };
                        b.AddToClassList("tree-part");
                        if (part == m_CurrentPart) b.AddToClassList("tree-part--selected");
                        list.Add(b);
                    }
                    node.Add(list);
                }
                return node;
            }
            node.Add(row);
            return node;
        }

        void SelectFromTree(OrganData organ, OrganView part)
        {
            if (organ == null) return;
            // Make sure the organ can be seen before selecting it.
            var view = part;
            if (view == null) foreach (var p in Model.PartsOf(organ)) { view = p; break; }
            if (view != null && !Model.IsSystemVisible(view.System)) Model.SetSystemVisible(view.System, true);
            if (Model.IsHidden(organ)) Model.SetHidden(organ, false);
            if (Model.Isolated != null && Model.Isolated != organ) Model.Isolate(null);
            Model.Select(organ, part);
            if (App.Mode == ViewMode.Preview)
            {
                var b = default(Bounds);
                bool ok = part != null && part.Renderer != null;
                if (ok) b = part.WorldBounds; else ok = Model.TryGetOrganBounds(organ, out b);
                if (ok) { b.Expand(Mathf.Max(0.15f, b.size.magnitude * 0.8f)); App.Preview.Focus(b); }
            }
            if (!Router.IsTablet) OpenExplorer(false);
        }

        void UpdatePath()
        {
            var parts = new List<string> { Loc.Get("atlas.body") };
            var sys = m_Current != null ? App.SystemOf(m_Current) : App.CurrentSystem;
            if (sys != null) parts.Add(Loc.Text(sys.displayName));
            if (m_Current != null) parts.Add(Loc.Text(m_Current.displayName));
            if (m_CurrentPart != null && !string.IsNullOrEmpty(Loc.Text(m_CurrentPart.PartName))) parts.Add(Loc.Text(m_CurrentPart.PartName));
            SetText(m_Path, string.Join("  ›  ", parts));
        }

        void FocusSearch()
        {
            OpenExplorer(true);
            m_Search?.Focus();
        }

        // ================================================================== selection
        void OnOrganTapped(OrganTappedEvent e)
        {
            if (m_Tour != null) return;
            if (e.Organ == null) { Model.ClearSelection(); return; }
            if (e.Organ == Model.Selected && e.Part == m_CurrentPart) return;
            Model.Select(e.Organ, e.Part);
        }

        // ---------- X-ray: every other layer turns see-through while an organ is selected ----------
        readonly Dictionary<AnatomyLayer, float> m_XRaySaved = new Dictionary<AnatomyLayer, float>();
        AnatomyLayer m_XRayLayer;

        void UpdateXRay()
        {
            bool on = m_Current != null && App.Animations.Current == null;
            if (m_XRaySaved.Count > 0 && (!on || m_XRayLayer != m_Current.layer))
            {
                foreach (var kv in m_XRaySaved) Model.SetLayerOpacity(kv.Key, kv.Value);
                m_XRaySaved.Clear();
            }
            if (on && m_XRaySaved.Count == 0)
            {
                m_XRayLayer = m_Current.layer;
                foreach (var l in AnatomyLayers.All)
                {
                    if (l == m_XRayLayer || !Model.HasLayer(l)) continue;
                    m_XRaySaved[l] = Model.GetLayerOpacity(l);
                    if (Model.GetLayerOpacity(l) > 0.15f) Model.SetLayerOpacity(l, 0.1f);
                }
            }
        }

        void OnOrganSelected(OrganSelectedEvent e)
        {
            m_Current = e.Organ;
            m_CurrentPart = e.Part;
            UpdateXRay();
            if (m_Current != null && m_Tour == null && !m_Fullscreen)
            {
                FillOrganPanel();
                Show(m_OrganPanel, true);
                if (IsOpen(m_Views) || IsOpen(m_AnimPanel)) TogglePopover(null, false);
            }
            else Show(m_OrganPanel, false);
            if (m_Current != null)
            {
                var selectedSystem = App.SystemOf(m_Current);
                if (selectedSystem != null) { m_Expanded.Clear(); m_Expanded.Add(selectedSystem.id); }
            }
            if (m_ExplorerOpen) RebuildTree(); else UpdatePath();
            UpdateLayout();
        }

        void FillOrganPanel()
        {
            var o = m_Current;
            SetText(m_OrganName, Loc.Text(o.displayName));
            SetText(m_OrganLatin, o.latinName);
            var sys = App.SystemOf(o);
            SetText(m_OrganSystem, sys != null ? Loc.Text(sys.displayName) : "");
            string part = m_CurrentPart != null ? Loc.Text(m_CurrentPart.PartName) : "";
            SetText(m_OrganPart, part);
            Show(m_OrganPart, !string.IsNullOrEmpty(part));
            SetText(m_OrganDesc, Loc.Text(o.description));
            SetText(m_OrganFunction, Loc.Text(o.function));
            SetText(m_OrganFact, Loc.Text(o.funFact));
            Show(Root.Q("organ-fact-box"), !string.IsNullOrEmpty(Loc.Text(o.funFact)));
            if (m_OrganDot != null) m_OrganDot.style.backgroundColor = o.color;
            RefreshOrganButtons();
        }

        void RefreshOrganButtons()
        {
            if (m_Current == null) return;
            bool isolated = Model.Isolated == m_Current;
            m_BtnIsolate?.EnableInClassList("action--active", isolated);
            m_BtnGhost?.EnableInClassList("action--active", Model.IsGhosted(m_Current));
            SetText(m_BtnIsolate?.Q<Label>(), Loc.Get(isolated ? "organ.show_all" : "organ.isolate"));
        }

        void HideCurrent()
        {
            if (m_Current == null) return;
            Model.SetHidden(m_Current, true);
            Model.ClearSelection();
        }

        void IsolateCurrent() { if (m_Current != null) Model.ToggleIsolate(m_Current); }

        void FocusCurrent()
        {
            if (App.Mode != ViewMode.Preview || m_Current == null) return;
            if (m_CurrentPart != null && m_CurrentPart.Renderer != null) App.Preview.Focus(m_CurrentPart.WorldBounds);
            else if (Model.TryGetOrganBounds(m_Current, out var b)) App.Preview.Focus(b);
        }

        void RefreshExplorerSummary()
        {
            int visible = 0, total = 0;
            foreach (var system in AtlasSystems()) { total++; if (Model.IsSystemVisible(system.id)) visible++; }
            SetText(m_ExplorerSummary, Loc.Format("atlas.visible_count", visible, total));
            if (m_SearchClear != null) m_SearchClear.tooltip = Loc.Get("atlas.clear_search");
            if (m_Search != null) m_Search.tooltip = Loc.Get("atlas.search");
        }

        void OnAnatomyChanged(AnatomyStateChangedEvent e)
        {
            RefreshExplorerSummary();
            foreach (var kv in m_OrganRows) kv.Value.EnableInClassList("tree-row--hidden", !Model.IsOrganVisible(kv.Key));
            RefreshOrganButtons();
            RefreshLayers();
            foreach (var kv in m_SystemRows)
            {
                bool vis = Model.IsSystemVisible(kv.Key);
                kv.Value.eye.icon = vis ? "eye" : "eye-off";
                kv.Value.row.EnableInClassList("tree-row--hidden", !vis);
            }
        }

        // ================================================================== view tools
        void SetView(PreviewCameraController.ViewPreset preset)
        {
            if (App.Mode == ViewMode.Preview) App.Preview.SetView(preset);
            else if (App.Mode == ViewMode.Webcam)
            {
                var a = PreviewCameraController.PresetAngles(preset);
                App.WebcamOverlay.RotateYaw(-App.WebcamOverlay.Yaw - a.x);
            }
        }

        void ToggleExplode()
        {
            SetExplode(m_Explode > 0.01f ? 0f : 0.6f);
            if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
        }

        void SetExplode(float v)
        {
            if (App.Animations.Current != null) StopAnimation();
            m_Explode = Mathf.Clamp01(v);
            Model.SetExplode(m_Explode);
            m_ExplodeSlider?.SetValueWithoutNotify(m_Explode);
            RefreshToolStates();
        }

        void ToggleLabels()
        {
            m_LabelsOn = !m_LabelsOn;
            Router.Labels.SetShown(m_LabelsOn);
            if (m_LabelsOn && VisibleSystemCount() > 2) ShowToast(Loc.Get("atlas.labels_tip"));
            RefreshToolStates();
            UpdateLayout();
        }

        int VisibleSystemCount()
        {
            int n = 0;
            foreach (var s in Model.SystemsPresent) if (Model.IsSystemVisible(s)) n++;
            return n;
        }

        /// <summary>
        /// Labels: every visible organ when one or two systems are shown, otherwise only the selected
        /// organ (dozens of labels would hide the model). Regional catch-all groups are never labelled.
        /// </summary>
        public string LabelFor(OrganData organ)
        {
            if (organ == m_Current) return Loc.Text(organ.displayName);
            if (VisibleSystemCount() > 2) return null;
            if (organ.id.StartsWith("muscles_") || organ.id.StartsWith("nerves_") || organ.id.StartsWith("skin_")) return null;
            return Loc.Text(organ.displayName);
        }

        void ResetAll()
        {
            StopAnimation();
            SetExplode(0f);
            Model.ResetState();
            if (App.CurrentSystem != null) Model.ShowOnlySystems(App.CurrentSystem.id);
            if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
            else if (App.Mode == ViewMode.Webcam) App.WebcamOverlay.ResetPlacement();
            else App.Placement.ResetTransform();
            RebuildTree();
        }

        // ---------- layers (inside the views popover) ----------
        void BuildLayerRows()
        {
            if (m_LayersList == null) return;
            m_LayersList.Clear();
            m_LayerRows.Clear();
            foreach (var layer in AnatomyLayers.All)
            {
                var l = layer;
                var row = new VisualElement();
                row.AddToClassList("layer-chip-row");
                var eye = new Button(() => Model.SetLayerVisible(l, !Model.IsLayerVisible(l)));
                eye.AddToClassList("layer-chip");
                eye.Add(new IconElement("eye"));
                eye.Add(new Label(Loc.Get(AnatomyLayers.LocKey(l))));
                row.Add(eye);
                m_LayersList.Add(row);
                m_LayerRows[l] = (eye, row);
            }
        }

        void RefreshLayers()
        {
            foreach (var kv in m_LayerRows)
            {
                Show(kv.Value.row, Model.HasLayer(kv.Key));
                bool vis = Model.IsLayerVisible(kv.Key);
                var icon = kv.Value.eye.Q<IconElement>();
                if (icon != null) icon.icon = vis ? "eye" : "eye-off";
                kv.Value.eye.EnableInClassList("layer-chip--off", !vis);
            }
        }

        // ================================================================== animations
        bool m_TimelineDrag;

        void BuildAnimList()
        {
            if (m_AnimList == null) return;
            m_AnimList.Clear();
            foreach (var a in App.Catalog.animations)
            {
                if (a == null) continue;
                var module = a;
                var b = new Button(() => PlayAnimation(module));
                b.AddToClassList("anim-item");
                b.Add(new IconElement(a.icon));
                var col = new VisualElement();
                col.AddToClassList("fill");
                var t = new Label(Loc.Text(a.title));
                t.AddToClassList("anim-item__title");
                var d = new Label(Loc.Text(a.description));
                d.AddToClassList("anim-item__desc");
                col.Add(t); col.Add(d);
                b.Add(col);
                if (App.Progress.Data.animationsViewed.Contains(a.id))
                {
                    var check = new IconElement("check");
                    check.AddToClassList("anim-item__check");
                    b.Add(check);
                }
                b.SetEnabled(App.Animations.CanPlay(a));
                m_AnimList.Add(b);
            }
        }

        void PlayAnimation(AnimationModuleData module)
        {
            if (m_Tour != null) EndTour();
            Model.ClearSelection();
            m_Explode = 0f; m_ExplodeSlider?.SetValueWithoutNotify(0f);
            App.PlayAnimation(module);
            TogglePopover(null, false);
            SetText(m_AnimTitle, Loc.Text(module.title));
            m_AnimSpeed?.SetValueWithoutNotify(App.Animations.Speed);
            UpdateSpeedLabel();
            BuildStepMarks();
            Show(m_AnimBar, true);
            UpdatePlayIcon();
            OnAnimStep(App.Animations.StepIndex);
            if (App.Mode == ViewMode.Preview)
            {
                var focus = string.IsNullOrEmpty(module.focusOrgan) ? null : App.Catalog.FindOrgan(module.focusOrgan);
                if (focus != null && Model.TryGetOrganBounds(focus, out var fb)) { fb.Expand(fb.size.magnitude * 1.2f); App.Preview.Focus(fb); }
                else App.Preview.ResetView();
            }
            RebuildTree();
            RefreshToolStates();
            UpdateLayout();
        }

        void BuildStepMarks()
        {
            if (m_AnimSteps == null) return;
            m_AnimSteps.Clear();
            var m = App.Animations.Current;
            if (m == null) return;
            foreach (var s in m.steps)
            {
                var mark = new Label((m.steps.IndexOf(s) + 1).ToString()) { pickingMode = PickingMode.Ignore, tooltip = Loc.Text(s.title) };
                mark.AddToClassList("anim-step-mark");
                mark.style.left = Length.Percent(Mathf.Clamp01(s.time) * 100f);
                m_AnimSteps.Add(mark);
            }
        }

        void OnAnimStep(int index)
        {
            var m = App.Animations.Current;
            if (m == null || index < 0 || index >= m.steps.Count) return;
            SetText(m_AnimStepTitle, Loc.Text(m.steps[index].title));
            SetText(m_AnimStepText, Loc.Text(m.steps[index].text));
        }

        void ToggleAnimPlay()
        {
            var p = App.Animations;
            if (p.Current == null) return;
            if (p.IsPlaying) p.Pause(); else p.Resume();
            UpdatePlayIcon();
        }

        void UpdatePlayIcon() { if (m_AnimPlayIcon != null) m_AnimPlayIcon.icon = App.Animations.IsPlaying ? "pause" : "play"; }

        void UpdateSpeedLabel() => SetText(m_AnimSpeedLabel, Loc.Format("breathing.speed", App.Animations.Speed.ToString("0.##")));

        void StopAnimation()
        {
            if (App.Animations.Current == null) { Show(m_AnimBar, false); return; }
            App.StopAnimations();
            Model.SetForcedVisible(null);
            if (App.CurrentSystem != null) Model.ShowOnlySystems(App.CurrentSystem.id);
            Show(m_AnimBar, false);
            RebuildTree();
            RefreshToolStates();
            UpdateLayout();
        }

        // ================================================================== tour & quiz
        AnatomySystemData TourSystem()
        {
            if (App.CurrentSystem != null) return App.CurrentSystem;
            // In the whole-body view, tour the system of the selected organ, else the skeleton.
            return (m_Current != null ? App.SystemOf(m_Current) : null) ?? App.Catalog.Find(AnatomySystemId.Skeletal);
        }

        void StartTour()
        {
            var sys = TourSystem();
            if (sys == null || sys.learningCards.Count == 0) return;
            StopAnimation();
            App.SetCurrentSystem(sys);
            RefreshHeader();
            Model.ResetState();
            Model.ShowOnlySystems(sys.id);
            m_Tour = new GuidedTour(sys.learningCards);
            TogglePopover(null, false);
            Show(m_OrganPanel, false);
            Show(m_TourCard, true);
            ShowTourStep();
            UpdateLayout();
        }

        void ShowTourStep()
        {
            var card = m_Tour?.Current;
            if (card == null) return;
            SetText(m_TourStep, Loc.Format("tour.step", m_Tour.Index + 1, m_Tour.Count));
            SetText(m_TourTitle, Loc.Text(card.title));
            SetText(m_TourBody, Loc.Text(card.body));
            Root.Q<Button>("btn-tour-prev")?.SetEnabled(!m_Tour.IsFirst);
            var next = Root.Q<Button>("btn-tour-next")?.Q<Label>();
            SetText(next, Loc.Get(m_Tour.IsLast ? "tour.finish" : "tour.next"));
            if (card.organ != null)
            {
                Model.Select(card.organ);
                if (App.Mode == ViewMode.Preview && Model.TryGetOrganBounds(card.organ, out var b)) App.Preview.Focus(b);
            }
            else
            {
                Model.ClearSelection();
                if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
            }
        }

        void TourNext()
        {
            if (m_Tour == null) return;
            if (m_Tour.Next()) { ShowTourStep(); return; }
            App.CompleteTour();
            EndTour();
            ShowToast(Loc.Get("tour.completed"));
        }

        void EndTour()
        {
            m_Tour = null;
            Show(m_TourCard, false);
            Model.ClearSelection();
            UpdateLayout();
        }

        void StartQuiz()
        {
            var sys = TourSystem();
            if (sys == null || sys.quiz == null) return;
            StopAnimation();
            App.SetCurrentSystem(sys);
            App.StartQuiz();
        }

        // ================================================================== webcam
        void OnWebcamState(WebcamStateEvent e) => RefreshWebcamPanel();

        void RefreshWebcamPanel()
        {
            if (App.Mode != ViewMode.Webcam || m_WebcamStatus == null) return;
            var cam = App.Webcam;
            SetText(m_WebcamStatus, Loc.Get("webcam.state." + cam.State.ToString().ToLowerInvariant()));
            m_WebcamStatus.EnableInClassList("webcam-status--ok", cam.State == WebcamState.Running);
            SetText(m_WebcamDevice, cam.SelectedName != null ? Loc.Format("webcam.device", cam.SelectedName, cam.SelectedIndex + 1, cam.Devices.Count) : "");
            SetText(m_CamToggleLabel, Loc.Get(cam.IsRunning ? "webcam.stop" : "webcam.start"));
            Root.Q<Button>("btn-cam-next")?.SetEnabled(cam.Devices.Count > 1);
            var hp = App.HandProvider;
            SetText(m_HandsLabel, Loc.Get(App.HandTrackingEnabled ? "hands.disable" : "hands.enable"));
            string status = Loc.Get(hp.StatusKey);
            if (App.HandTrackingEnabled)
            {
                var g = App.HandGestures;
                status += " · " + Loc.Format("hands.count", hp.Hands.Count) + " · " + Loc.Get("hands.gesture." + g.PrimaryGesture.ToString().ToLowerInvariant())
                        + $" · {hp.LastProcessMs:0} ms";
            }
            SetText(m_HandsStatus, status);
            Root.Q<Button>("btn-hands")?.SetEnabled(cam.IsRunning || App.HandTrackingEnabled);

            bool body = App.BodyFollowEnabled;
            SetText(m_BodyLabel, Loc.Get(body ? "body.disable" : "body.enable"));
            Root.Q<Button>("btn-body")?.SetEnabled(cam.IsRunning || body);
            Root.Q<Button>("btn-body")?.EnableInClassList("body-button--on", body);
            string bodyStatus;
            if (!body) bodyStatus = Loc.Get(App.BodyTracker.Status == HandTrackingStatus.Unavailable || App.BodyTracker.Status == HandTrackingStatus.Error
                                            ? App.BodyTracker.StatusKey : "body.calibrate_hint");
            else bodyStatus = Loc.Get(App.BodyFitter.PersonInView ? "body.found" : "body.searching") + $" · {App.BodyTracker.LastProcessMs:0} ms";
            SetText(m_BodyStatus, bodyStatus);
            m_BodyStatus?.EnableInClassList("body-status--ok", body && App.BodyFitter.PersonInView);
        }

        void ToggleBodyFollow()
        {
            bool want = !App.BodyFollowEnabled;
            bool on = App.SetBodyFollow(want);
            if (on)
            {
                // play with the body: hands become the controllers and the panel gets out of the way
                if (!App.HandTrackingEnabled) App.SetHandTracking(true);
                TogglePopover(m_WebcamPanel, false);
                ShowToast(Loc.Get("body.play_hint"));
            }
            if (want && !on)
                ShowToast(Loc.Get(App.BodyTracker.Status == HandTrackingStatus.Unavailable || App.BodyTracker.Status == HandTrackingStatus.Error
                    ? App.BodyTracker.StatusKey : "body.no_skeleton"));
            RefreshWebcamPanel();
        }

        // ================================================================== toast
        public void ShowToast(string text)
        {
            SetText(m_Toast, text);
            Show(m_Toast, true);
            m_ToastHide?.Pause();
            m_ToastHide = m_Toast.schedule.Execute(() => Show(m_Toast, false)).StartingIn(2400);
        }

        // ================================================================== automation hooks
        public void DebugSetSearch(string q) { if (m_Search != null) m_Search.value = q; }
        public void DebugOpenViews() => TogglePopover(m_Views, true);
        public void DebugOpenAnimations() => TogglePopover(m_AnimPanel, true);
        public void DebugPlayAnimation(string id) { var a = App.Catalog.FindAnimation(id); if (a != null) PlayAnimation(a); }
        public void DebugStopAnimation() => StopAnimation();
        public void DebugExpandSystem(AnatomySystemId id) { m_Expanded.Add(id); OpenExplorer(true); RebuildTree(); }
        public void DebugSelect(string organId) { var o = App.Catalog.FindOrgan(organId); if (o != null) SelectFromTree(o, null); }
        public void DebugSetView(PreviewCameraController.ViewPreset p) => SetView(p);
        public void DebugExplode(float v) { SetExplode(v); if (App.Mode == ViewMode.Preview) App.Preview.ResetView(); }
        public void DebugExplorer(bool open) => OpenExplorer(open);
        public void DebugTour() => StartTour();
        public void DebugEndTour() => EndTour();
        public void DebugClosePopovers() => TogglePopover(null, false);
        public void DebugFullscreen(bool on) => SetFullscreen(on);
        public void DebugLabels(bool on) { if (m_LabelsOn != on) ToggleLabels(); }
    }
}
