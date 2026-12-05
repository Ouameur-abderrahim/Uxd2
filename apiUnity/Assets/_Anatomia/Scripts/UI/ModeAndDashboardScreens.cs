using System;
using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    // ============================ MODE SELECTION ============================
    /// <summary>The experience modes offered to the user, with the reason when a mode is not available here.
    /// "Dans ma pièce" (mobile AR) is hidden from the choice; the mode itself still exists.</summary>
    public class ModeSelectScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.ModeSelect;

        VisualElement m_Grid;

        static readonly (ExperienceMode mode, string icon, string key)[] Modes =
        {
            (ExperienceMode.Desktop3D, "desktop", "mode.desktop"),
            (ExperienceMode.WebcamXR, "camera", "mode.webcam"),
            (ExperienceMode.HeadsetVR, "vr", "mode.vr"),
        };

        protected override void OnBind()
        {
            Btn("btn-back", () => App.GoHome());
            m_Grid = Q("modes-grid");
        }

        public override void OnShow(object args) => Build();
        protected override void OnLanguageChanged() { if (IsVisible) Build(); }

        void Build()
        {
            if (m_Grid == null) return;
            m_Grid.Clear();
            foreach (var m in Modes)
            {
                var info = m;
                var avail = App.CheckMode(m.mode);
                var card = new Button(() => App.StartExperience(info.mode));
                card.name = "mode-" + m.mode.ToString().ToLowerInvariant();
                card.AddToClassList("mode-card");
                card.EnableInClassList("mode-card--disabled", !avail.Available);
                card.SetEnabled(avail.Available);
                var badge = new VisualElement();
                badge.AddToClassList("mode-card__badge");
                badge.Add(new IconElement(m.icon));
                card.Add(badge);
                var col = new VisualElement();
                col.AddToClassList("fill");
                var title = new Label(Loc.Get(m.key + ".name"));
                title.AddToClassList("mode-card__title");
                var desc = new Label(Loc.Get(m.key + ".desc"));
                desc.AddToClassList("mode-card__desc");
                var status = new Label(Loc.Get(avail.ReasonKey));
                status.AddToClassList("mode-card__status");
                status.EnableInClassList("mode-card__status--off", !avail.Available);
                status.EnableInClassList("mode-card__status--sim", avail.SimulationOnly);
                col.Add(title); col.Add(desc); col.Add(status);
                card.Add(col);
                m_Grid.Add(card);
            }
        }
    }

    // ============================ DASHBOARD ============================
    /// <summary>Progress dashboard: overall completion, per-system progress and learning history.</summary>
    public class DashboardScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Dashboard;

        Label m_Overall, m_Organs, m_Quizzes, m_Tours, m_Anims, m_Empty;
        VisualElement m_OverallFill, m_Systems, m_History;

        protected override void OnBind()
        {
            Btn("btn-back", () => App.GoHome());
            m_Overall = Q<Label>("dash-overall");
            m_OverallFill = Q("dash-overall-fill");
            m_Organs = Q<Label>("dash-organs");
            m_Quizzes = Q<Label>("dash-quizzes");
            m_Tours = Q<Label>("dash-tours");
            m_Anims = Q<Label>("dash-anims");
            m_Systems = Q("dash-systems");
            m_History = Q("dash-history");
            m_Empty = Q<Label>("dash-history-empty");
        }

        public override void OnShow(object args) => Refresh();
        protected override void OnLanguageChanged() { if (IsVisible) Refresh(); }

        void Refresh()
        {
            var p = App.Progress;
            var systems = new List<AnatomySystemData>();
            foreach (var s in App.Catalog.systems) if (s != null && s.available) systems.Add(s);
            int organsViewed = 0, organsTotal = 0, quizzes = 0, tours = 0;
            var ids = new List<(string, int)>();
            foreach (var s in systems)
            {
                var sp = p.GetSystem(s.Key);
                organsViewed += sp.organsViewed.Count;
                organsTotal += s.organs.Count;
                if (sp.QuizCompleted) quizzes++;
                if (sp.tourCompleted) tours++;
                ids.Add((s.Key, s.organs.Count));
            }
            float overall = p.OverallCompletion(ids);
            SetText(m_Overall, Mathf.RoundToInt(overall * 100f) + " %");
            SetFill(m_OverallFill, overall);
            SetText(m_Organs, $"{organsViewed}/{organsTotal}");
            SetText(m_Quizzes, $"{quizzes}/{systems.Count}");
            SetText(m_Tours, $"{tours}/{systems.Count}");
            SetText(m_Anims, $"{p.Data.animationsViewed.Count}/{App.Catalog.animations.Count}");

            m_Systems.Clear();
            foreach (var s in systems)
            {
                var sp = p.GetSystem(s.Key);
                float c = p.Completion(s.Key, s.organs.Count);
                var row = new Button(() => App.StartSystem(s, false));
                row.AddToClassList("dash-row");
                var badge = new VisualElement();
                badge.AddToClassList("dash-row__badge");
                badge.style.backgroundColor = s.accentColor;
                badge.Add(new IconElement(s.icon));
                row.Add(badge);
                var col = new VisualElement();
                col.AddToClassList("fill");
                var name = new Label(Loc.Text(s.displayName));
                name.AddToClassList("dash-row__name");
                var meta = new Label(Loc.Format("dash.system_meta", sp.organsViewed.Count, s.organs.Count,
                    sp.bestMax > 0 ? $"{sp.bestScore}/{sp.bestMax}" : "–"));
                meta.AddToClassList("dash-row__meta");
                var bar = new VisualElement();
                bar.AddToClassList("progress");
                bar.AddToClassList("dash-row__bar");
                var fill = new VisualElement();
                fill.AddToClassList("progress__fill");
                fill.style.backgroundColor = s.accentColor;
                SetFill(fill, c);
                bar.Add(fill);
                col.Add(name); col.Add(meta); col.Add(bar);
                row.Add(col);
                var pct = new Label(Mathf.RoundToInt(c * 100f) + " %");
                pct.AddToClassList("dash-row__pct");
                row.Add(pct);
                m_Systems.Add(row);
            }

            m_History.Clear();
            int shown = 0;
            foreach (var h in p.Data.history)
            {
                if (shown++ >= 20) break;
                m_History.Add(HistoryRow(h));
            }
            Show(m_Empty, p.Data.history.Count == 0);
        }

        VisualElement HistoryRow(HistoryEntry h)
        {
            var row = new VisualElement();
            row.AddToClassList("history-row");
            string icon = h.kind == "quiz" ? "quiz" : h.kind == "tour" ? "tour" : h.kind == "animation" ? "play" : h.kind == "mode" ? "views" : "eye";
            row.Add(new IconElement(icon));
            var text = new Label(Describe(h));
            text.AddToClassList("history-row__text");
            row.Add(text);
            var when = new Label(DateTimeOffset.FromUnixTimeSeconds(h.unix).ToLocalTime().ToString("dd/MM HH:mm"));
            when.AddToClassList("history-row__time");
            row.Add(when);
            return row;
        }

        string SystemName(string key)
        {
            if (AnatomySystems.TryParse(key, out var id)) { var s = App.Catalog.Find(id); if (s != null) return Loc.Text(s.displayName); }
            return key;
        }

        string Describe(HistoryEntry h)
        {
            switch (h.kind)
            {
                case "organ":
                    var o = App.Catalog.FindOrgan(h.detail);
                    return Loc.Format("dash.h.organ", o != null ? Loc.Text(o.displayName) : h.detail);
                case "quiz": return Loc.Format("dash.h.quiz", SystemName(h.systemId), h.score, h.max);
                case "tour": return Loc.Format("dash.h.tour", SystemName(h.systemId));
                case "animation":
                    var a = App.Catalog.FindAnimation(h.detail);
                    return Loc.Format("dash.h.animation", a != null ? Loc.Text(a.title) : h.detail);
                case "mode":
                    return Loc.Format("dash.h.mode", Loc.Get("mode." + ModeKey(h.detail) + ".name"));
            }
            return h.detail;
        }

        static string ModeKey(string mode)
        {
            switch (mode)
            {
                case nameof(ExperienceMode.MobileAR): return "ar";
                case nameof(ExperienceMode.WebcamXR): return "webcam";
                case nameof(ExperienceMode.HeadsetVR): return "vr";
                default: return "desktop";
            }
        }
    }
}
