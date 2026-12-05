using System.Collections.Generic;
using System.Linq;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Education;
using UnityEngine;

namespace Anatomia.VR
{
    /// <summary>
    /// Guided tour and quiz of the VR / augmented-reality experience, shown on the right-hand card
    /// (same content as the 3D exploration: the system's learning cards, then its quiz).
    /// Flow: Visite → step by step on the model → Quiz → score → back to the Home page.
    /// The Quiz button starts the quiz alone; both end on the same results card.
    /// </summary>
    public partial class VRExperienceManager
    {
        static readonly Vector2 CardSize = new Vector2(0.70f, 1.38f);
        const float CardCenterY = -0.12f;
        const int LessonOptionCount = 4;
        const int BodyWrap = 36, FeedbackWrap = 42; // characters per line on the 0.58 m text column

        enum LessonState { None, Tour, Quiz, Results }

        VRButton m_TourButton, m_QuizButton;
        Transform m_LessonRoot;
        TextMesh m_LessonHeading, m_LessonStep, m_LessonTitle, m_LessonBody, m_LessonFeedback;
        VRButton m_LessonPrev, m_LessonNext, m_LessonStop, m_LessonHome;
        readonly VRButton[] m_LessonOptions = new VRButton[LessonOptionCount];
        readonly List<GameObject> m_InfoHiddenForLesson = new List<GameObject>();
        LessonState m_Lesson;
        AnatomySystemData m_LessonSystem;
        GuidedTour m_Tour;
        QuizSession m_Quiz;
        bool m_QuizAfterTour;

        bool InLesson => m_Lesson != LessonState.None;

        // ------------------------------------------------------------------ building
        void BuildLesson()
        {
            if (m_InfoRoot == null || m_LessonRoot != null) return;
            m_LessonRoot = new GameObject("Lesson").transform;
            m_LessonRoot.SetParent(m_InfoRoot, false);
            float header = 0.57f - HeaderHeight * 0.5f - 0.012f; // same header band as the card surface
            m_LessonHeading = Heading(m_LessonRoot, "Lesson heading", header, "");
            m_LessonStep = MenuText(m_LessonRoot, "Lesson step", new Vector3(0, 0.395f, 0), "", 0.0058f);
            m_LessonStep.color = new Color(0.44f, 0.27f, 0.77f);
            m_LessonStep.fontStyle = FontStyle.Bold;
            m_LessonTitle = MenuText(m_LessonRoot, "Lesson title", new Vector3(0, 0.345f, 0), "", 0.0078f);
            m_LessonTitle.fontStyle = FontStyle.Bold;
            m_LessonBody = MenuText(m_LessonRoot, "Lesson text", new Vector3(-0.29f, 0.30f, -0.008f), "", 0.006f, TextAnchor.UpperLeft);
            m_LessonFeedback = MenuText(m_LessonRoot, "Lesson feedback", new Vector3(-0.29f, -0.295f, -0.008f), "", 0.0052f, TextAnchor.UpperLeft);
            for (int i = 0; i < LessonOptionCount; i++)
            {
                int index = i;
                m_LessonOptions[i] = MenuButton(m_LessonRoot, "tour.next", 0, 0.06f - i * 0.092f, 0.62f, () => AnswerOption(index));
            }
            m_LessonPrev = MenuButton(m_LessonRoot, "tour.prev", -0.16f, -0.46f, 0.30f, TourPrevious);
            m_LessonNext = MenuButton(m_LessonRoot, "tour.next", 0.16f, -0.46f, 0.30f, LessonNext, VRButtonStyle.Primary);
            m_LessonHome = MenuButton(m_LessonRoot, "vr.home", 0f, -0.57f, 0.62f, GoHomeAfterLesson, VRButtonStyle.Primary);
            m_LessonStop = MenuButton(m_LessonRoot, "vr.lesson_stop", 0f, -0.68f, 0.62f, () => EndLesson());
            m_LessonRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ starting
        AnatomySystemData LessonSystem(bool needQuiz)
        {
            bool Usable(AnatomySystemData s) => s != null && s.available && m_Model.HasSystem(s.id)
                && (needQuiz ? s.quiz != null && new QuizSession(s.quiz).Count > 0 : s.learningCards.Count > 0);
            if (Usable(m_BrowsedSystem)) return m_BrowsedSystem;
            if (m_SelectedOrgan != null)
                foreach (var s in m_Catalog.systems)
                    if (s != null && s.organs.Contains(m_SelectedOrgan) && Usable(s)) return s;
            var skeleton = m_Catalog.Find(AnatomySystemId.Skeletal);
            if (Usable(skeleton)) return skeleton;
            foreach (var s in m_Catalog.systems) if (Usable(s)) return s;
            return null;
        }

        void BeginLesson(AnatomySystemData system)
        {
            StopAnim();
            m_Interaction?.ReleaseGrab();
            m_LessonSystem = system;
            m_Model.ResetState();
            m_Model.SetExplode(0f); m_Explode = 0f;
            if (m_ExplodeButton != null) m_ExplodeButton.On = false;
            m_Model.ShowOnlySystems(system.id);
            if (m_Lesson == LessonState.None)
            {
                // the lesson takes the whole info card
                m_InfoHiddenForLesson.Clear();
                for (int i = 0; i < m_InfoRoot.childCount; i++)
                {
                    var child = m_InfoRoot.GetChild(i);
                    if (child == m_LessonRoot || child.name == "Menu surface" || !child.gameObject.activeSelf) continue;
                    child.gameObject.SetActive(false);
                    m_InfoHiddenForLesson.Add(child.gameObject);
                }
                m_LessonRoot.gameObject.SetActive(true);
            }
            m_BrowsedSystem = system; m_ShowAnimations = false; m_MenuPage = 0;
            RebuildMenu();
        }

        void StartTour()
        {
            if (m_LessonRoot == null) return;
            var system = LessonSystem(false);
            if (system == null) { SetBanner(Loc.Get("vr.lesson_unavailable")); return; }
            BeginLesson(system);
            m_Lesson = LessonState.Tour;
            m_Tour = new GuidedTour(system.learningCards);
            m_QuizAfterTour = true;
            ShowTourStep();
        }

        void StartQuizOnly()
        {
            if (m_LessonRoot == null) return;
            var system = LessonSystem(true);
            if (system == null) { SetBanner(Loc.Get("vr.lesson_unavailable")); return; }
            BeginLesson(system);
            StartQuiz();
        }

        void StartQuiz()
        {
            m_Model.ResetState();
            m_Model.ShowOnlySystems(m_LessonSystem.id);
            m_Quiz = new QuizSession(m_LessonSystem.quiz, true, System.Environment.TickCount);
            m_Lesson = LessonState.Quiz;
            ShowQuestion();
        }

        // ------------------------------------------------------------------ tour
        void ShowTourStep()
        {
            var card = m_Tour?.Current;
            if (card == null) return;
            SetHeading(m_LessonHeading, Loc.Get("vr.tour_heading"));
            m_LessonStep.text = Loc.Format("tour.step", m_Tour.Index + 1, m_Tour.Count);
            m_LessonTitle.text = Wrap(Loc.Text(card.title), 28);
            m_LessonBody.text = Clip(Wrap(Loc.Text(card.body), BodyWrap), 12);
            m_LessonFeedback.text = "";
            SetOptions(null);
            m_LessonPrev.gameObject.SetActive(true);
            m_LessonPrev.SetInteractable(!m_Tour.IsFirst);
            m_LessonNext.gameObject.SetActive(true);
            m_LessonNext.Label = Loc.Get(m_Tour.IsLast ? (m_QuizAfterTour && HasQuiz(m_LessonSystem) ? "vr.tour_to_quiz" : "tour.finish") : "tour.next");
            m_LessonHome.gameObject.SetActive(false);
            m_LessonStop.gameObject.SetActive(true);
            if (card.organ != null && m_Model.Organs.Contains(card.organ)) m_Model.Select(card.organ);
            else m_Model.ClearSelection();
        }

        void TourPrevious()
        {
            if (m_Lesson == LessonState.Tour && m_Tour.Previous()) ShowTourStep();
        }

        static bool HasQuiz(AnatomySystemData s) => s != null && s.quiz != null && new QuizSession(s.quiz).Count > 0;

        void FinishTour()
        {
            var progress = LoadProgress();
            progress.MarkTourCompleted(m_LessonSystem.Key);
            progress.AddHistory("tour", m_LessonSystem.Key, "");
            progress.Save();
            if (m_QuizAfterTour && HasQuiz(m_LessonSystem)) { StartQuiz(); return; }
            ShowResults(Loc.Get("tour.completed"));
        }

        // ------------------------------------------------------------------ quiz
        void ShowQuestion()
        {
            var q = m_Quiz?.Current;
            if (q == null) { FinishQuiz(); return; }
            m_Model.SetHint(null);
            m_Model.ClearSelection();
            SetHeading(m_LessonHeading, Loc.Get("tool.quiz"));
            m_LessonStep.text = Loc.Format("quiz.progress", m_Quiz.CurrentIndex + 1, m_Quiz.Count);
            m_LessonTitle.text = Loc.Get(q.type == QuestionType.Identify ? "quiz.type_identify" : "quiz.type_choice");
            m_LessonBody.text = Clip(Wrap(Loc.Text(q.prompt), BodyWrap), q.type == QuestionType.Identify ? 6 : 4);
            m_LessonFeedback.text = q.type == QuestionType.Identify ? Wrap(Loc.Get("quiz.identify_hint"), FeedbackWrap) : "";
            SetOptions(q.type == QuestionType.MultipleChoice ? q : null);
            m_LessonPrev.gameObject.SetActive(false);
            m_LessonNext.gameObject.SetActive(false);
            m_LessonHome.gameObject.SetActive(false);
            m_LessonStop.gameObject.SetActive(true);
        }

        void SetOptions(QuizQuestion q)
        {
            for (int i = 0; i < LessonOptionCount; i++)
            {
                bool show = q != null && i < q.options.Count;
                var button = m_LessonOptions[i];
                button.gameObject.SetActive(show);
                if (!show) continue;
                button.Label = Loc.Text(q.options[i]);
                button.Style = VRButtonStyle.Secondary;
                button.On = false;
                button.SetInteractable(true);
            }
        }

        void AnswerOption(int index)
        {
            if (m_Lesson != LessonState.Quiz) return;
            var result = m_Quiz.AnswerChoice(index);
            if (!result.Accepted) return;
            for (int i = 0; i < LessonOptionCount; i++)
            {
                var button = m_LessonOptions[i];
                if (!button.gameObject.activeSelf) continue;
                // the right answer turns green, a wrong pick red (the session ignores further presses)
                if (i == result.CorrectIndex) button.Style = VRButtonStyle.Accent;
                else if (i == index) button.Style = VRButtonStyle.Danger;
            }
            ShowAnswerFeedback(result.Correct);
        }

        void AnswerIdentify(OrganData tapped)
        {
            var result = m_Quiz.AnswerIdentify(tapped);
            if (!result.Accepted) return;
            if (!result.Correct && result.CorrectOrgan != null)
            {
                m_Model.ClearSelection();
                m_Model.SetHint(result.CorrectOrgan); // the right answer blinks on the model
            }
            string extra = result.Correct ? "" : "\n" + Loc.Format("quiz.was", Loc.Text(tapped.displayName));
            ShowAnswerFeedback(result.Correct, extra);
        }

        void ShowAnswerFeedback(bool correct, string extra = "")
        {
            var q = m_Quiz.Current;
            string explanation = q != null && q.explanation.IsComplete ? "\n" + Loc.Text(q.explanation) : "";
            m_LessonFeedback.text = Clip(Wrap(Loc.Get(correct ? "quiz.correct" : "quiz.wrong") + extra + explanation, FeedbackWrap), 5);
            m_LessonFeedback.color = correct ? new Color(0.13f, 0.55f, 0.36f) : new Color(0.75f, 0.3f, 0.2f);
            m_LessonNext.gameObject.SetActive(true);
            m_LessonNext.SetInteractable(true);
            m_LessonNext.Label = Loc.Get(m_Quiz.CurrentIndex >= m_Quiz.Count - 1 ? "quiz.see_results" : "quiz.next");
        }

        void FinishQuiz()
        {
            var progress = LoadProgress();
            progress.RecordQuiz(m_LessonSystem.Key, m_Quiz.Score, m_Quiz.MaxScore);
            progress.AddHistory("quiz", m_LessonSystem.Key, m_LessonSystem.quiz != null ? m_LessonSystem.quiz.id : "", m_Quiz.Score, m_Quiz.MaxScore);
            progress.Save();
            string stars = new string('★', m_Quiz.Stars) + new string('☆', 3 - m_Quiz.Stars);
            ShowResults(stars + "\n" + Loc.Format("vr.quiz_result", m_Quiz.Score, m_Quiz.MaxScore));
        }

        void ShowResults(string text)
        {
            m_Lesson = LessonState.Results;
            m_Model.SetHint(null);
            m_Model.ClearSelection();
            SetHeading(m_LessonHeading, Loc.Get("vr.lesson_done"));
            m_LessonStep.text = m_LessonSystem != null ? Loc.Text(m_LessonSystem.displayName) : "";
            m_LessonTitle.text = Loc.Get("vr.lesson_bravo");
            m_LessonBody.text = Wrap(text, BodyWrap);
            m_LessonFeedback.text = Wrap(Loc.Get("vr.lesson_home_hint"), FeedbackWrap);
            m_LessonFeedback.color = new Color(0.39f, 0.35f, 0.46f);
            SetOptions(null);
            m_LessonPrev.gameObject.SetActive(false);
            m_LessonNext.gameObject.SetActive(false);
            m_LessonHome.gameObject.SetActive(true);
            m_LessonStop.Label = Loc.Get("vr.keep_exploring");
            m_LessonStop.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ flow
        void LessonNext()
        {
            if (m_Lesson == LessonState.Tour)
            {
                if (m_Tour.Next()) ShowTourStep();
                else FinishTour();
            }
            else if (m_Lesson == LessonState.Quiz && m_Quiz.CurrentAnswered)
            {
                m_LessonFeedback.color = new Color(0.39f, 0.35f, 0.46f);
                if (m_Quiz.Next()) ShowQuestion();
                else FinishQuiz();
            }
        }

        /// <summary>Organ clicks during a lesson: answers "find it" questions, otherwise ignored. Returns true when handled.</summary>
        bool LessonOnOrganSelected(OrganData organ)
        {
            if (!InLesson) return false;
            if (m_Lesson == LessonState.Quiz && organ != null && m_Quiz.Current != null
                && m_Quiz.Current.type == QuestionType.Identify && !m_Quiz.CurrentAnswered)
                AnswerIdentify(organ);
            else if (m_Lesson == LessonState.Tour) ShowTourStep(); // keep the tour's organ highlighted
            return true;
        }

        void EndLesson()
        {
            if (!InLesson) return;
            m_Lesson = LessonState.None;
            m_Tour = null; m_Quiz = null;
            m_LessonStop.Label = Loc.Get("vr.lesson_stop");
            m_LessonRoot.gameObject.SetActive(false);
            foreach (var go in m_InfoHiddenForLesson) if (go != null) go.SetActive(true);
            m_InfoHiddenForLesson.Clear();
            m_Model.SetHint(null);
            m_Model.ClearSelection();
            SetInfo(null, null);
            RebuildMenu();
        }

        void GoHomeAfterLesson()
        {
            EndLesson();
            ExitVR(); // back to the app's Home page (no splash replay)
        }

        static ProgressStore LoadProgress()
        {
            var store = new ProgressStore();
            store.Load();
            return store;
        }

        static string Clip(string text, int maxLines)
        {
            var lines = text.Split('\n');
            if (lines.Length <= maxLines) return text;
            return string.Join("\n", lines, 0, maxLines).TrimEnd() + "…";
        }
    }
}
