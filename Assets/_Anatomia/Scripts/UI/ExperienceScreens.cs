using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Core;
using Anatomia.Education;
using Anatomia.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>Shared tracking-loss banner logic for AR screens.</summary>
    class TrackingBanner
    {
        readonly VisualElement m_Banner;
        readonly Label m_Text;
        readonly AppController m_App;

        public TrackingBanner(VisualElement root, AppController app)
        {
            m_Banner = root.Q("tracking-banner");
            m_Text = root.Q<Label>("tracking-text");
            m_App = app;
            Hide();
        }

        public void Subscribe() => EventBus<TrackingStatusEvent>.Subscribe(OnTracking);
        public void Unsubscribe() { EventBus<TrackingStatusEvent>.Unsubscribe(OnTracking); Hide(); }

        void Hide() { if (m_Banner != null) m_Banner.style.display = DisplayStyle.None; }

        void OnTracking(TrackingStatusEvent e)
        {
            if (m_Banner == null || m_App.Mode != ViewMode.AR) return;
            bool show = e.Status == TrackingStatus.Lost || e.Status == TrackingStatus.Limited;
            m_Banner.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && m_Text != null)
                m_Text.text = Loc.Get(e.Status == TrackingStatus.Lost ? "ar.tracking_lost" : "ar.tracking_limited") + "\n" + Loc.Get(e.ReasonKey ?? "ar.reason.generic");
        }
    }

    // ============================ AR SCAN ============================
    public class ARScanScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.ARScan;
        public override bool Uses3DInteraction => true;

        Label m_Status, m_Hint;
        Button m_Place;
        VisualElement m_HintIcon;
        TrackingBanner m_Banner;
        bool m_CanPlace;

        protected override void OnBind()
        {
            Btn("btn-back", () => App.GoSystems());
            Btn("btn-3d", () => App.SwitchToPreview());
            Btn("btn-restart", () => { App.ARSession.ResetSession(); App.Placement.BeginScanning(); });
            m_Place = Btn("btn-place", () => App.Placement.TryPlace());
            m_Status = Q<Label>("scan-status");
            m_Hint = Q<Label>("scan-text");
            m_HintIcon = Q("scan-icon");
            m_Banner = new TrackingBanner(Root, App);
        }

        public override void OnShow(object args)
        {
            m_CanPlace = false;
            EventBus<PlacementAvailabilityEvent>.Subscribe(OnAvailability);
            m_Banner.Subscribe();
            Refresh();
        }

        public override void OnHide()
        {
            EventBus<PlacementAvailabilityEvent>.Unsubscribe(OnAvailability);
            m_Banner.Unsubscribe();
        }

        void OnAvailability(PlacementAvailabilityEvent e) { m_CanPlace = e.CanPlace; Refresh(); }
        protected override void OnLanguageChanged() { if (IsVisible) Refresh(); }

        void Refresh()
        {
            m_Place?.SetEnabled(m_CanPlace);
            SetText(m_Hint, Loc.Get(m_CanPlace ? "ar.hint_place" : "ar.hint_scan"));
            m_Status?.EnableInClassList("chip--success", m_CanPlace);
        }

        public override void Tick()
        {
            int planes = App.ARSession != null ? App.ARSession.PlaneCount : 0;
            SetText(m_Status, m_CanPlace ? Loc.Get("ar.status_ready") : planes > 0 ? Loc.Format("ar.status_planes", planes) : Loc.Get("ar.status_searching"));
            if (m_HintIcon != null && !m_CanPlace)
            {
                // Gentle side-to-side "move your phone" animation.
                float x = Mathf.Sin(Time.time * 2.2f) * 18f;
                m_HintIcon.style.translate = new Translate(x, 0);
            }
        }
    }

    // ============================ EXPLORE ============================
    public class ExploreScreen : UIScreen, ILabelProvider, IToastHost
    {
        public override ScreenId Id => ScreenId.Explore;
        public override bool Uses3DInteraction => true;

        Label m_Title, m_Mode, m_Hint, m_Toast;
        VisualElement m_OrganPanel, m_LayersPanel, m_LayersList, m_TourCard, m_OrganDot;
        Label m_OrganName, m_OrganLatin, m_OrganPart, m_OrganLayer, m_OrganDesc, m_OrganFunction, m_OrganFact;
        Button m_BtnIsolate, m_BtnHide, m_BtnGhost, m_BtnFocus, m_BtnLabels, m_BtnReposition;
        Label m_TourStep, m_TourTitle, m_TourBody;
        Button m_TourPrev, m_TourNext;
        TrackingBanner m_Banner;
        IVisualElementScheduledItem m_ToastHide;

        GuidedTour m_Tour;
        OrganData m_Current;
        OrganView m_CurrentPart;

        readonly Dictionary<AnatomyLayer, (Button eye, Slider slider, VisualElement row)> m_LayerRows =
            new Dictionary<AnatomyLayer, (Button, Slider, VisualElement)>();

        protected override void OnBind()
        {
            Btn("btn-back", () => App.Back());
            m_Title = Q<Label>("explore-title");
            m_Mode = Q<Label>("explore-mode");
            m_Hint = Q<Label>("explore-hint");
            m_Toast = Q<Label>("toast");

            Btn("btn-layers", ToggleLayers);
            m_BtnLabels = Btn("btn-labels", ToggleLabels);
            Btn("btn-tour", StartTour);
            Btn("btn-breathing", () => App.StartBreathing());
            Btn("btn-quiz", () => App.StartQuiz());
            Btn("btn-reset", ResetView);
            m_BtnReposition = Btn("btn-reposition", () => App.RestartPlacement());

            m_OrganPanel = Q("organ-panel");
            m_OrganDot = Q("organ-dot");
            m_OrganName = Q<Label>("organ-name");
            m_OrganLatin = Q<Label>("organ-latin");
            m_OrganPart = Q<Label>("organ-part");
            m_OrganLayer = Q<Label>("organ-layer");
            m_OrganDesc = Q<Label>("organ-desc");
            m_OrganFunction = Q<Label>("organ-function");
            m_OrganFact = Q<Label>("organ-fact");
            Btn("btn-organ-close", () => App.Model.ClearSelection());
            m_BtnIsolate = Btn("btn-isolate", () => { if (m_Current) App.Model.ToggleIsolate(m_Current); });
            m_BtnHide = Btn("btn-hide", () => { if (m_Current) { App.Model.SetHidden(m_Current, true); App.Model.ClearSelection(); } });
            m_BtnGhost = Btn("btn-ghost", () => { if (m_Current) App.Model.SetGhosted(m_Current, !App.Model.IsGhosted(m_Current)); });
            m_BtnFocus = Btn("btn-focus", FocusCurrent);

            m_LayersPanel = Q("layers-panel");
            m_LayersList = Q("layers-list");
            Btn("btn-layers-close", () => { Show(m_LayersPanel, false); UpdateHint(); });
            Btn("btn-layers-showall", () => App.Model.ShowAll());
            BuildLayerRows();

            m_TourCard = Q("tour-card");
            m_TourStep = Q<Label>("tour-step");
            m_TourTitle = Q<Label>("tour-title");
            m_TourBody = Q<Label>("tour-body");
            m_TourPrev = Btn("btn-tour-prev", () => { if (m_Tour != null && m_Tour.Previous()) ShowTourStep(); });
            m_TourNext = Btn("btn-tour-next", TourNext);
            Btn("btn-tour-close", EndTour);

            m_Banner = new TrackingBanner(Root, App);
            Show(m_OrganPanel, false);
            Show(m_LayersPanel, false);
            Show(m_TourCard, false);
            Show(m_Toast, false);
        }

        public override void OnShow(object args)
        {
            EventBus<OrganTappedEvent>.Subscribe(OnOrganTapped);
            EventBus<OrganSelectedEvent>.Subscribe(OnOrganSelected);
            EventBus<AnatomyStateChangedEvent>.Subscribe(OnAnatomyChanged);
            m_Banner.Subscribe();
            Show(m_BtnReposition, App.Mode == ViewMode.AR);
            Show(Root.Q("btn-focus"), App.Mode == ViewMode.Preview);
            Router.Labels.SetShown(m_LabelsOn);
            UpdateLabelsButton();
            RefreshHeader();
            RefreshLayers();
            if (App.Model.Selected != null) OnOrganSelected(new OrganSelectedEvent { Organ = App.Model.Selected });
            else Show(m_OrganPanel, false);
            UpdateHint();
        }

        public override void OnHide()
        {
            EventBus<OrganTappedEvent>.Unsubscribe(OnOrganTapped);
            EventBus<OrganSelectedEvent>.Unsubscribe(OnOrganSelected);
            EventBus<AnatomyStateChangedEvent>.Unsubscribe(OnAnatomyChanged);
            m_Banner.Unsubscribe();
            if (m_Tour != null) EndTour();
            Show(m_LayersPanel, false);
        }

        public override bool OnBack()
        {
            if (m_Tour != null) { EndTour(); return true; }
            if (m_LayersPanel.style.display == DisplayStyle.Flex) { Show(m_LayersPanel, false); return true; }
            if (App.Model.Selected != null) { App.Model.ClearSelection(); return true; }
            return false;
        }

        protected override void OnLanguageChanged()
        {
            if (!IsVisible) return;
            RefreshHeader();
            BuildLayerRows();
            RefreshLayers();
            if (m_Current != null) FillOrganPanel();
            if (m_Tour != null) ShowTourStep();
        }

        void RefreshHeader()
        {
            var sys = App.CurrentSystem;
            SetText(m_Title, sys != null ? Loc.Text(sys.displayName) : "");
            SetText(m_Mode, Loc.Get(App.Mode == ViewMode.AR ? "explore.mode_ar" : "explore.mode_3d"));
        }

        // ---------- labels ----------
        bool m_LabelsOn;
        public void ToggleLabels()
        {
            m_LabelsOn = !m_LabelsOn;
            Router.Labels.SetShown(m_LabelsOn);
            UpdateLabelsButton();
        }
        void UpdateLabelsButton() => m_BtnLabels?.EnableInClassList("tool--active", m_LabelsOn);

        public string LabelFor(OrganData organ) => Loc.Text(organ.displayName);

        // ---------- selection ----------
        void OnOrganTapped(OrganTappedEvent e)
        {
            if (m_Tour != null) return; // the tour drives selection
            if (e.Organ == null) { App.Model.ClearSelection(); return; }
            if (e.Organ == App.Model.Selected && e.Part == m_CurrentPart) return;
            App.Model.Select(e.Organ, e.Part);
        }

        void OnOrganSelected(OrganSelectedEvent e)
        {
            m_Current = e.Organ;
            m_CurrentPart = e.Part;
            if (m_Current == null) { Show(m_OrganPanel, false); UpdateHint(); return; }
            Show(m_LayersPanel, false);
            FillOrganPanel();
            Show(m_OrganPanel, m_Tour == null);
            UpdateHint();
        }

        void FillOrganPanel()
        {
            var o = m_Current;
            SetText(m_OrganName, Loc.Text(o.displayName));
            SetText(m_OrganLatin, o.latinName);
            string part = m_CurrentPart != null ? Loc.Text(m_CurrentPart.PartName) : "";
            SetText(m_OrganPart, part);
            Show(m_OrganPart, !string.IsNullOrEmpty(part));
            SetText(m_OrganLayer, Loc.Get(AnatomyLayers.LocKey(o.layer)));
            SetText(m_OrganDesc, Loc.Text(o.description));
            SetText(m_OrganFunction, Loc.Text(o.function));
            SetText(m_OrganFact, Loc.Text(o.funFact));
            Show(m_OrganFact?.parent, !string.IsNullOrEmpty(Loc.Text(o.funFact)));
            if (m_OrganDot != null) m_OrganDot.style.backgroundColor = o.color;
            RefreshOrganButtons();
        }

        void RefreshOrganButtons()
        {
            if (m_Current == null) return;
            bool isolated = App.Model.Isolated == m_Current;
            m_BtnIsolate?.EnableInClassList("action--active", isolated);
            m_BtnGhost?.EnableInClassList("action--active", App.Model.IsGhosted(m_Current));
            SetText(m_BtnIsolate?.Q<Label>(), Loc.Get(isolated ? "organ.show_all" : "organ.isolate"));
        }

        void FocusCurrent()
        {
            if (m_Current != null && App.Mode == ViewMode.Preview && App.Model.TryGetOrganBounds(m_Current, out var b))
                App.Preview.Focus(b);
        }

        void ResetView()
        {
            App.Model.ResetState();
            if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
            else App.Placement.ResetTransform();
        }

        void UpdateHint()
        {
            bool bottomPanel = m_Current != null || m_Tour != null;
            bool layers = m_LayersPanel != null && m_LayersPanel.style.display == DisplayStyle.Flex;
            Show(m_Hint, !bottomPanel && !layers);
            SetText(m_Hint, Loc.Get(App.Mode == ViewMode.AR ? "explore.hint_ar" : "explore.hint_3d"));
            Root.EnableInClassList("explore--panel-open", bottomPanel);
            if (Router.IsTablet) App.SetViewport(bottomPanel || layers ? new Vector2(-0.17f, 0f) : new Vector2(-0.04f, 0f));
            else if (bottomPanel) App.SetViewport(new Vector2(0f, 0.25f), 1.3f);
            else if (layers) App.SetViewport(new Vector2(0f, -0.2f), 1.25f);
            else App.SetViewport(new Vector2(-0.06f, 0f));
        }

        void OnAnatomyChanged(AnatomyStateChangedEvent e)
        {
            RefreshLayers();
            RefreshOrganButtons();
        }

        // ---------- layers ----------
        public void ToggleLayers()
        {
            bool open = m_LayersPanel.style.display != DisplayStyle.Flex;
            Show(m_LayersPanel, open);
            if (open) { App.Model.ClearSelection(); RefreshLayers(); }
            UpdateHint();
        }

        void BuildLayerRows()
        {
            if (m_LayersList == null) return;
            m_LayersList.Clear();
            m_LayerRows.Clear();
            foreach (var layer in AnatomyLayers.All)
            {
                var l = layer;
                var row = new VisualElement();
                row.AddToClassList("layer-row");
                var top = new VisualElement();
                top.AddToClassList("layer-row__top");
                var name = new Label(Loc.Get(AnatomyLayers.LocKey(l)));
                name.AddToClassList("layer-row__name");
                var eye = new Button(() => App.Model.SetLayerVisible(l, !App.Model.IsLayerVisible(l)));
                eye.AddToClassList("icon-button");
                eye.AddToClassList("layer-row__eye");
                eye.Add(new IconElement("eye"));
                top.Add(name);
                top.Add(eye);
                var slider = new Slider(0f, 1f) { value = 1f };
                slider.AddToClassList("layer-row__slider");
                slider.AddToClassList("slider");
                slider.RegisterValueChangedCallback(evt => App.Model.SetLayerOpacity(l, evt.newValue));
                row.Add(top);
                row.Add(slider);
                m_LayersList.Add(row);
                m_LayerRows[l] = (eye, slider, row);
            }
        }

        void RefreshLayers()
        {
            foreach (var kv in m_LayerRows)
            {
                bool has = App.Model.HasLayer(kv.Key);
                Show(kv.Value.row, has);
                bool vis = App.Model.IsLayerVisible(kv.Key);
                var icon = kv.Value.eye.Q<IconElement>();
                if (icon != null) icon.icon = vis ? "eye" : "eye-off";
                kv.Value.row.EnableInClassList("layer-row--hidden", !vis);
                kv.Value.slider.SetValueWithoutNotify(App.Model.GetLayerOpacity(kv.Key));
                kv.Value.slider.SetEnabled(vis);
            }
        }

        // ---------- guided tour ----------
        public void StartTour()
        {
            var sys = App.CurrentSystem;
            if (sys == null || sys.learningCards.Count == 0) return;
            App.Model.ResetState();
            Show(m_LayersPanel, false);
            m_Tour = new GuidedTour(sys.learningCards);
            Show(m_OrganPanel, false);
            Show(m_TourCard, true);
            ShowTourStep();
            UpdateHint();
        }

        void ShowTourStep()
        {
            var card = m_Tour.Current;
            if (card == null) return;
            SetText(m_TourStep, Loc.Format("tour.step", m_Tour.Index + 1, m_Tour.Count));
            SetText(m_TourTitle, Loc.Text(card.title));
            SetText(m_TourBody, Loc.Text(card.body));
            m_TourPrev?.SetEnabled(!m_Tour.IsFirst);
            SetText(m_TourNext?.Q<Label>(), Loc.Get(m_Tour.IsLast ? "tour.finish" : "tour.next"));
            // Inner structures are hidden by the rib cage: make the skeleton see-through for them.
            App.Model.SetLayerOpacity(AnatomyLayer.Skeleton, card.organ != null && card.organ.layer != AnatomyLayer.Skeleton ? 0.2f : 1f);
            if (card.organ != null)
            {
                App.Model.Isolate(null);
                App.Model.Select(card.organ);
                if (App.Mode == ViewMode.Preview && App.Model.TryGetOrganBounds(card.organ, out var b)) App.Preview.Focus(b);
            }
            else
            {
                App.Model.ClearSelection();
                if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
            }
        }

        public void TourNext()
        {
            if (m_Tour == null) return;
            if (m_Tour.Next()) { ShowTourStep(); return; }
            App.CompleteTour();
            EndTour();
            ShowToast(Loc.Get("tour.completed"));
        }

        public void EndTour()
        {
            m_Tour = null;
            Show(m_TourCard, false);
            App.Model.SetLayerOpacity(AnatomyLayer.Skeleton, 1f);
            App.Model.ClearSelection();
            if (App.Mode == ViewMode.Preview) App.Preview.ResetView();
            UpdateHint();
        }

        // ---------- toast ----------
        public void ShowToast(string text)
        {
            if (m_Toast == null) return;
            SetText(m_Toast, text);
            Show(m_Toast, true);
            m_ToastHide?.Pause();
            m_ToastHide = m_Toast.schedule.Execute(() => Show(m_Toast, false)).StartingIn(2600);
        }
    }

    // ============================ BREATHING ============================
    public class BreathingScreen : UIScreen, ILabelProvider
    {
        public override ScreenId Id => ScreenId.Breathing;
        public override bool Uses3DInteraction => true;

        Label m_Phase, m_Bpm, m_Text, m_SpeedLabel;
        VisualElement m_Fill;
        Button m_Play, m_Quiet, m_Deep;
        IconElement m_PlayIcon;
        Slider m_Speed;
        TrackingBanner m_Banner;

        BreathingSimulation Sim => App.Breathing;

        protected override void OnBind()
        {
            Btn("btn-back", () => App.Back());
            m_Phase = Q<Label>("phase-label");
            m_Bpm = Q<Label>("bpm-label");
            m_Text = Q<Label>("breath-text");
            m_Fill = Q("phase-fill");
            m_Play = Btn("btn-play", () => { Sim.TogglePlay(); RefreshControls(); });
            m_PlayIcon = Q<IconElement>("play-icon");
            Btn("btn-breath-reset", () => { Sim.ResetCycle(); RefreshControls(); });
            m_Speed = Q<Slider>("speed-slider");
            m_SpeedLabel = Q<Label>("speed-label");
            m_Speed?.RegisterValueChangedCallback(e => { Sim.SetSpeed(e.newValue); RefreshControls(); });
            m_Quiet = Btn("btn-depth-quiet", () => { Sim.SetDepth(0f); RefreshControls(); });
            m_Deep = Btn("btn-depth-deep", () => { Sim.SetDepth(1f); RefreshControls(); });
            m_Banner = new TrackingBanner(Root, App);
        }

        public override void OnShow(object args)
        {
            EventBus<BreathingPhaseEvent>.Subscribe(OnPhase);
            m_Banner.Subscribe();
            Sim.ResetCycle();
            Sim.SetSpeed(1f);
            m_Speed?.SetValueWithoutNotify(1f);
            Router.Labels.SetShown(true);
            App.SetViewport(Router.IsTablet ? new Vector2(-0.17f, 0f) : new Vector2(0f, 0.1f), 1f);
            Sim.Play();
            RefreshControls();
            RefreshPhase();
        }

        public override void OnHide()
        {
            EventBus<BreathingPhaseEvent>.Unsubscribe(OnPhase);
            m_Banner.Unsubscribe();
            Sim.ResetCycle();
            Router.Labels.SetShown(false);
        }

        protected override void OnLanguageChanged() { if (IsVisible) { RefreshControls(); RefreshPhase(); } }

        void OnPhase(BreathingPhaseEvent e) => RefreshPhase();

        void RefreshPhase()
        {
            var phase = Sim.Phase;
            string key = phase == BreathingPhase.Inspiration ? "inspiration" : phase == BreathingPhase.Expiration ? "expiration" : "rest";
            SetText(m_Phase, Loc.Get("breathing.phase." + key));
            SetText(m_Text, Loc.Get("breathing.text." + key));
            Root.Q("phase-panel")?.EnableInClassList("phase--in", phase == BreathingPhase.Inspiration);
            Root.Q("phase-panel")?.EnableInClassList("phase--out", phase == BreathingPhase.Expiration);
        }

        void RefreshControls()
        {
            if (m_PlayIcon != null) m_PlayIcon.icon = Sim.IsPlaying ? "pause" : "play";
            SetText(m_Play?.Q<Label>(), Loc.Get(Sim.IsPlaying ? "breathing.pause" : "breathing.play"));
            SetText(m_SpeedLabel, Loc.Format("breathing.speed", Sim.Speed.ToString("0.##")));
            m_Quiet?.EnableInClassList("segment--active", Sim.Depth < 0.5f);
            m_Deep?.EnableInClassList("segment--active", Sim.Depth >= 0.5f);
            if (!Sim.IsPlaying && Sim.Phase == BreathingPhase.Rest) RefreshPhase();
        }

        public override void Tick()
        {
            SetFill(m_Fill, Sim.Amount);
            SetText(m_Bpm, Loc.Format("breathing.bpm", Mathf.RoundToInt(Sim.BreathsPerMinute)));
        }

        public string LabelFor(OrganData organ)
        {
            var name = Loc.Text(organ.displayName);
            string role = organ.id switch
            {
                "diaphragm" => "diaphragm",
                "lung_left" => "lungs",
                "lung_right" => "lungs",
                "ribs" => "ribs",
                "trachea" => "trachea",
                _ => null
            };
            if (role == null) return null;
            var phase = Sim.Phase == BreathingPhase.Expiration ? "out" : Sim.Phase == BreathingPhase.Inspiration ? "in" : null;
            return phase == null ? name : name + " · " + Loc.Get($"breathing.label.{role}.{phase}");
        }
    }
}
