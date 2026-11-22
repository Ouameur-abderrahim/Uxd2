using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Education;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    // ============================ QUIZ ============================
    public class QuizScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Quiz;
        public override bool Uses3DInteraction => true;

        Label m_ProgressLabel, m_Score, m_Type, m_Prompt, m_IdentifyHint, m_FeedbackTitle, m_FeedbackText;
        VisualElement m_ProgressFill, m_Card, m_Options, m_Feedback;
        IconElement m_FeedbackIcon;
        Button m_Next;
        readonly List<Button> m_OptionButtons = new List<Button>();

        QuizSession m_Session;

        public QuizSession Session => m_Session;
        /// <summary>Automation hooks (same code paths as the buttons).</summary>
        public void DebugAnswerChoice(int index) => OnChoice(index);
        public void DebugNext() => Next();

        protected override void OnBind()
        {
            Btn("btn-back", () => App.Back());
            m_ProgressLabel = Q<Label>("quiz-progress-label");
            m_Score = Q<Label>("quiz-score");
            m_ProgressFill = Q("quiz-progress-fill");
            m_Card = Q("quiz-card");
            m_Type = Q<Label>("quiz-type");
            m_Prompt = Q<Label>("quiz-prompt");
            m_Options = Q("quiz-options");
            m_IdentifyHint = Q<Label>("quiz-identify-hint");
            m_Feedback = Q("quiz-feedback");
            m_FeedbackIcon = Q<IconElement>("feedback-icon");
            m_FeedbackTitle = Q<Label>("feedback-title");
            m_FeedbackText = Q<Label>("feedback-text");
            m_Next = Btn("btn-next", Next);
        }

        public override void OnShow(object args)
        {
            m_Session = args as QuizSession;
            EventBus<OrganTappedEvent>.Subscribe(OnOrganTapped);
            if (m_Session == null || m_Session.Count == 0) { App.OpenExplore(); return; }
            Render();
        }

        public override void OnHide()
        {
            EventBus<OrganTappedEvent>.Unsubscribe(OnOrganTapped);
            App.Model.SetHint(null);
            App.Model.ClearSelection();
        }

        protected override void OnLanguageChanged() { if (IsVisible && m_Session != null && !m_Session.IsComplete) Render(); }

        void Render()
        {
            var q = m_Session.Current;
            if (q == null) return;
            SetText(m_ProgressLabel, Loc.Format("quiz.progress", m_Session.CurrentIndex + 1, m_Session.Count));
            SetText(m_Score, Loc.Format("quiz.score", m_Session.Score));
            SetFill(m_ProgressFill, (float)m_Session.CurrentIndex / m_Session.Count);
            SetText(m_Prompt, Loc.Text(q.prompt));
            bool identify = q.type == QuestionType.Identify;
            SetText(m_Type, Loc.Get(identify ? "quiz.type_identify" : "quiz.type_choice"));
            m_Card?.EnableInClassList("quiz-card--compact", identify);
            if (Router.IsTablet) App.SetViewport(new Vector2(-0.17f, 0f));
            else App.SetViewport(identify ? new Vector2(0f, -0.14f) : new Vector2(0f, 0.3f), identify ? 1.15f : 1.6f);
            Show(m_IdentifyHint, identify && !m_Session.CurrentAnswered);
            BuildOptions(q, identify);
            if (!m_Session.CurrentAnswered)
            {
                Show(m_Feedback, false);
                App.Model.SetHint(null);
                App.Model.ClearSelection();
            }
        }

        void BuildOptions(QuizQuestion q, bool identify)
        {
            m_Options.Clear();
            m_OptionButtons.Clear();
            Show(m_Options, !identify);
            if (identify) return;
            for (int i = 0; i < q.options.Count; i++)
            {
                int index = i;
                var b = new Button(() => OnChoice(index));
                b.AddToClassList("option");
                var letter = new Label(((char)('A' + i)).ToString());
                letter.AddToClassList("option__letter");
                var text = new Label(Loc.Text(q.options[i]));
                text.AddToClassList("option__text");
                b.Add(letter);
                b.Add(text);
                m_Options.Add(b);
                m_OptionButtons.Add(b);
            }
        }

        void OnChoice(int index)
        {
            var result = m_Session.AnswerChoice(index);
            if (!result.Accepted) return;
            for (int i = 0; i < m_OptionButtons.Count; i++)
            {
                m_OptionButtons[i].SetEnabled(false);
                m_OptionButtons[i].EnableInClassList("option--correct", i == result.CorrectIndex);
                m_OptionButtons[i].EnableInClassList("option--wrong", i == index && !result.Correct);
            }
            ShowFeedback(result.Correct);
        }

        void OnOrganTapped(OrganTappedEvent e)
        {
            var q = m_Session?.Current;
            if (q == null || q.type != QuestionType.Identify || m_Session.CurrentAnswered || e.Organ == null) return;
            var result = m_Session.AnswerIdentify(e.Organ);
            if (!result.Accepted) return;
            App.Model.Select(e.Organ, e.Part);
            if (!result.Correct) App.Model.SetHint(result.CorrectOrgan);
            Show(m_IdentifyHint, false);
            ShowFeedback(result.Correct, result.Correct ? null : Loc.Format("quiz.was", Loc.Text(e.Organ.displayName)));
        }

        void ShowFeedback(bool correct, string extra = null)
        {
            var q = m_Session.Current;
            SetText(m_Score, Loc.Format("quiz.score", m_Session.Score));
            m_Feedback.EnableInClassList("feedback--correct", correct);
            m_Feedback.EnableInClassList("feedback--wrong", !correct);
            if (m_FeedbackIcon != null) m_FeedbackIcon.icon = correct ? "check" : "cross";
            SetText(m_FeedbackTitle, Loc.Get(correct ? "quiz.correct" : "quiz.wrong"));
            string text = Loc.Text(q.explanation);
            if (!string.IsNullOrEmpty(extra)) text = extra + "\n" + text;
            SetText(m_FeedbackText, text);
            SetText(m_Next?.Q<Label>(), Loc.Get(m_Session.CurrentIndex + 1 >= m_Session.Count ? "quiz.see_results" : "quiz.next"));
            Show(m_Feedback, true);
        }

        void Next()
        {
            if (m_Session == null || !m_Session.CurrentAnswered) return;
            if (m_Session.Next()) Render();
            else App.FinishQuiz(m_Session);
        }
    }

    // ============================ RESULTS / PROGRESS ============================
    public class ResultsScreen : UIScreen
    {
        public override ScreenId Id => ScreenId.Results;

        Label m_Title, m_Score, m_Percent, m_Message, m_Organs, m_Best, m_Attempts, m_Tour, m_Completion;
        VisualElement m_Stars, m_Badge, m_ScoreBlock, m_CompletionFill;
        QuizSession m_Session;

        protected override void OnBind()
        {
            Btn("btn-home", () => App.GoHome());
            Btn("btn-retry", () => App.StartQuiz());
            Btn("btn-explore", () => App.StartSystem(App.CurrentSystem ?? App.DefaultSystem, false));
            m_Title = Q<Label>("results-title");
            m_Score = Q<Label>("results-score");
            m_Percent = Q<Label>("results-percent");
            m_Message = Q<Label>("results-message");
            m_Stars = Q("results-stars");
            m_Badge = Q("results-badge");
            m_ScoreBlock = Q("results-score-block");
            m_Organs = Q<Label>("stat-organs");
            m_Best = Q<Label>("stat-best");
            m_Attempts = Q<Label>("stat-attempts");
            m_Tour = Q<Label>("stat-tour");
            m_Completion = Q<Label>("results-completion");
            m_CompletionFill = Q("results-completion-fill");
        }

        public override void OnShow(object args)
        {
            m_Session = args as QuizSession;
            Refresh();
        }

        protected override void OnLanguageChanged() { if (IsVisible) Refresh(); }

        void Refresh()
        {
            var system = App.CurrentSystem ?? App.DefaultSystem;
            if (system == null) return;
            var p = App.Progress.GetSystem(system.Key);
            bool hasSession = m_Session != null;

            Show(m_ScoreBlock, hasSession);
            Show(Root.Q("btn-retry"), true);
            int stars;
            if (hasSession)
            {
                stars = m_Session.Stars;
                SetText(m_Title, Loc.Get(stars >= 2 ? "results.title_great" : "results.title_ok"));
                SetText(m_Score, $"{m_Session.Score}/{m_Session.MaxScore}");
                SetText(m_Percent, $"{m_Session.Percent} %");
                SetText(m_Message, Loc.Get("results.message_" + stars));
            }
            else
            {
                stars = QuizSession.StarsFor(p.BestRatio);
                SetText(m_Title, Loc.Get("results.title_progress"));
            }

            if (m_Stars != null)
            {
                m_Stars.Clear();
                for (int i = 0; i < 3; i++)
                {
                    var star = new IconElement(i < stars ? "star" : "star-empty");
                    star.AddToClassList("result-star");
                    if (i < stars) star.AddToClassList("result-star--on");
                    m_Stars.Add(star);
                }
            }

            SetText(m_Organs, $"{p.organsViewed.Count}/{system.organs.Count}");
            SetText(m_Best, p.bestMax > 0 ? $"{p.bestScore}/{p.bestMax}" : "–");
            SetText(m_Attempts, p.attempts.ToString());
            SetText(m_Tour, Loc.Get(p.tourCompleted ? "results.yes" : "results.no"));
            float c = App.Progress.Completion(system.Key, system.organs.Count);
            SetFill(m_CompletionFill, c);
            SetText(m_Completion, Loc.Format("results.completion", Mathf.RoundToInt(c * 100f)));
            bool complete = p.tourCompleted && p.QuizCompleted && p.BestRatio >= 0.6f && p.organsViewed.Count >= system.organs.Count;
            Show(m_Badge, complete);
        }
    }
}
