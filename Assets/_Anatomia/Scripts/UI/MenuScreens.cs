using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    // ============================ SPLASH ============================
    public class SplashScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Splash;
        VisualElement m_Fill;

        protected override void OnBind() => m_Fill = Q("splash-progress-fill");

        public override void Tick() => SetFill(m_Fill, App.BootProgress);
        public override bool OnBack() => true;
    }

    // ============================ HOME ============================
    public class HomeScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Home;

        Button m_Lang;
        Label m_SystemName, m_ProgressLabel, m_ArStatus;
        VisualElement m_ProgressFill;

        protected override void OnBind()
        {
            m_Lang = Btn("btn-lang", () => App.ToggleLanguage());
            Btn("btn-credits", () => App.ShowCredits());
            Btn("btn-continue", () => App.StartSystem(App.DefaultSystem, App.ARSupported));
            Btn("btn-continue-3d", () => App.StartSystem(App.DefaultSystem, false));
            Btn("btn-systems", () => App.GoSystems());
            Btn("btn-progress", () => App.ShowDashboard());
            Btn("btn-atlas", () => App.OpenModeSelect());
            m_SystemName = Q<Label>("home-system-name");
            m_ProgressLabel = Q<Label>("home-progress-label");
            m_ProgressFill = Q("home-progress-fill");
            m_ArStatus = Q<Label>("home-ar-status");
        }

        public override void OnShow(object args) => Refresh();
        protected override void OnLanguageChanged() { if (IsVisible) Refresh(); }

        void Refresh()
        {
            SetText(m_Lang, Loc.Current == Language.French ? "EN" : "FR");
            var system = App.DefaultSystem;
            if (system != null)
            {
                SetText(m_SystemName, Loc.Text(system.displayName));
                float c = App.Progress.Completion(system.Key, system.organs.Count);
                SetFill(m_ProgressFill, c);
                SetText(m_ProgressLabel, Loc.Format("home.progress_value", Mathf.RoundToInt(c * 100f)));
            }
            SetText(m_ArStatus, Loc.Get(App.ARSupported ? "home.ar_available" : "home.ar_unavailable"));
            var btn = Root.Q<Button>("btn-continue");
            if (btn != null) btn.text = Loc.Get(App.ARSupported ? "home.start_ar" : "home.start_3d");
            Show(Root.Q("btn-continue-3d"), App.ARSupported);
        }
    }

    // ============================ SYSTEMS ============================
    public class SystemsScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Systems;

        VisualElement m_Grid, m_Sheet;
        Label m_SheetTitle, m_SheetDesc, m_SheetStats, m_ArNote;
        Button m_BtnAR;
        AnatomySystemData m_Selected;
        Label m_Toast;
        IVisualElementScheduledItem m_ToastHide;

        protected override void OnBind()
        {
            Btn("btn-back", () => App.GoHome());
            m_Grid = Q("systems-grid");
            m_Sheet = Q("system-sheet");
            m_SheetTitle = Q<Label>("sheet-title");
            m_SheetDesc = Q<Label>("sheet-desc");
            m_SheetStats = Q<Label>("sheet-stats");
            m_ArNote = Q<Label>("sheet-ar-note");
            m_Toast = Q<Label>("systems-toast");
            m_BtnAR = Btn("btn-ar", () => App.StartSystem(m_Selected, true));
            Btn("btn-3d", () => App.StartSystem(m_Selected, false));
            Btn("btn-sheet-close", CloseSheet);
            Btn("btn-quiz", () => { if (m_Selected != null) { App.StartSystem(m_Selected, false); App.StartQuiz(); } });
            Show(m_Sheet, false);
            Show(m_Toast, false);
        }

        public override void OnShow(object args) { BuildCards(); CloseSheet(); }
        protected override void OnLanguageChanged() { if (IsVisible) { BuildCards(); if (m_Selected != null) FillSheet(); } }

        public override bool OnBack()
        {
            if (m_Sheet != null && m_Sheet.style.display == DisplayStyle.Flex) { CloseSheet(); return true; }
            return false;
        }

        void BuildCards()
        {
            if (m_Grid == null || App.Catalog == null) return;
            m_Grid.Clear();
            foreach (var system in App.Catalog.systems)
            {
                if (system == null) continue;
                var s = system;
                var card = new Button(() => OnCard(s));
                card.AddToClassList("system-card");
                if (!s.available) card.AddToClassList("system-card--locked");
                var badge = new VisualElement();
                badge.AddToClassList("system-card__badge");
                badge.style.backgroundColor = s.accentColor;
                badge.Add(new IconElement(s.icon));
                card.Add(badge);
                var name = new Label(Loc.Text(s.displayName));
                name.AddToClassList("system-card__name");
                card.Add(name);
                string status;
                if (s.available)
                {
                    float c = App.Progress.Completion(s.Key, s.organs.Count);
                    status = Loc.Format("systems.status_progress", s.organs.Count, Mathf.RoundToInt(c * 100f));
                }
                else status = Loc.Get("systems.coming_soon");
                var st = new Label(status);
                st.AddToClassList("system-card__status");
                card.Add(st);
                if (!s.available)
                {
                    var lockIcon = new IconElement("lock");
                    lockIcon.AddToClassList("system-card__lock");
                    card.Add(lockIcon);
                }
                m_Grid.Add(card);
            }
        }

        void OnCard(AnatomySystemData s)
        {
            if (!s.available)
            {
                ShowToast(Loc.Format("systems.locked_toast", Loc.Text(s.displayName)));
                return;
            }
            OpenSheet(s);
        }

        public void OpenSheet(AnatomySystemData s)
        {
            if (s == null) return;
            m_Selected = s;
            FillSheet();
            Show(m_Sheet, true);
        }

        void FillSheet()
        {
            SetText(m_SheetTitle, Loc.Text(m_Selected.displayName));
            SetText(m_SheetDesc, Loc.Text(m_Selected.description));
            var p = App.Progress.GetSystem(m_Selected.Key);
            SetText(m_SheetStats, Loc.Format("systems.sheet_stats", p.organsViewed.Count, m_Selected.organs.Count,
                p.bestMax > 0 ? $"{p.bestScore}/{p.bestMax}" : "–"));
            m_BtnAR?.SetEnabled(App.ARSupported);
            Show(m_ArNote, !App.ARSupported);
        }

        void CloseSheet() { Show(m_Sheet, false); }

        void ShowToast(string text)
        {
            SetText(m_Toast, text);
            Show(m_Toast, true);
            m_ToastHide?.Pause();
            m_ToastHide = m_Toast.schedule.Execute(() => Show(m_Toast, false)).StartingIn(2200);
        }
    }

    // ============================ CREDITS ============================
    public class CreditsScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Credits;
        protected override void OnBind() => Btn("btn-back", () => App.GoHome());
    }
}
