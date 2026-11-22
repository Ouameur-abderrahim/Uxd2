using System;
using System.Collections.Generic;
using Anatomia.Anatomy;

namespace Anatomia.Education
{
    public struct AnswerResult
    {
        public bool Accepted;      // false if the question was already answered / invalid input
        public bool Correct;
        public int CorrectIndex;   // MultipleChoice
        public OrganData CorrectOrgan; // Identify
    }

    /// <summary>
    /// Pure C# quiz state machine (no Unity dependencies besides data) — fully unit tested.
    /// One attempt per question, 1 point per correct answer.
    /// </summary>
    public class QuizSession
    {
        readonly List<QuizQuestion> m_Questions;
        readonly bool[] m_Answered;
        readonly bool[] m_Correct;

        public int CurrentIndex { get; private set; }
        public int Score { get; private set; }
        public int Count => m_Questions.Count;
        public int MaxScore => m_Questions.Count;
        public QuizQuestion Current => CurrentIndex < m_Questions.Count ? m_Questions[CurrentIndex] : null;
        public bool CurrentAnswered => CurrentIndex < m_Questions.Count && m_Answered[CurrentIndex];
        public bool IsComplete => CurrentIndex >= m_Questions.Count;
        public float Ratio => MaxScore > 0 ? (float)Score / MaxScore : 0f;
        public int Percent => (int)Math.Round(Ratio * 100f);

        public QuizSession(QuizData data, bool shuffle = false, int seed = 0)
            : this(data != null ? data.questions : null, shuffle, seed) { }

        public QuizSession(IList<QuizQuestion> questions, bool shuffle = false, int seed = 0)
        {
            m_Questions = new List<QuizQuestion>();
            if (questions != null)
                foreach (var q in questions)
                    if (q != null && q.IsValid(out _)) m_Questions.Add(q);
            if (shuffle)
            {
                var rng = new Random(seed);
                for (int i = m_Questions.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (m_Questions[i], m_Questions[j]) = (m_Questions[j], m_Questions[i]);
                }
            }
            m_Answered = new bool[m_Questions.Count];
            m_Correct = new bool[m_Questions.Count];
        }

        public AnswerResult AnswerChoice(int optionIndex)
        {
            var q = Current;
            if (q == null || CurrentAnswered || q.type != QuestionType.MultipleChoice) return default;
            if (optionIndex < 0 || optionIndex >= q.options.Count) return default;
            return Register(optionIndex == q.correctIndex, q);
        }

        public AnswerResult AnswerIdentify(OrganData tapped)
        {
            var q = Current;
            if (q == null || CurrentAnswered || q.type != QuestionType.Identify || tapped == null) return default;
            return Register(tapped == q.targetOrgan, q);
        }

        AnswerResult Register(bool correct, QuizQuestion q)
        {
            m_Answered[CurrentIndex] = true;
            m_Correct[CurrentIndex] = correct;
            if (correct) Score++;
            return new AnswerResult { Accepted = true, Correct = correct, CorrectIndex = q.correctIndex, CorrectOrgan = q.targetOrgan };
        }

        /// <summary>Moves to the next question. Returns false when the quiz is complete.</summary>
        public bool Next()
        {
            if (IsComplete) return false;
            CurrentIndex++;
            return !IsComplete;
        }

        public bool WasCorrect(int index) => index >= 0 && index < m_Correct.Length && m_Correct[index];

        /// <summary>0–3 stars: ≥90 % → 3, ≥60 % → 2, ≥30 % → 1.</summary>
        public int Stars => StarsFor(Ratio);

        public static int StarsFor(float ratio) => ratio >= 0.9f ? 3 : ratio >= 0.6f ? 2 : ratio >= 0.3f ? 1 : 0;
    }
}
