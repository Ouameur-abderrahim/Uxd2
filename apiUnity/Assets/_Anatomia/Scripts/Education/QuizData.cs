using System;
using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Education
{
    public enum QuestionType
    {
        /// <summary>Choose the right answer among options.</summary>
        MultipleChoice,
        /// <summary>Tap the right structure on the 3D/AR model.</summary>
        Identify
    }

    [Serializable]
    public class QuizQuestion
    {
        public QuestionType type;
        public LocalizedText prompt;
        public List<LocalizedText> options = new List<LocalizedText>();
        [Tooltip("Index in options (MultipleChoice only).")]
        public int correctIndex;
        [Tooltip("Organ to tap (Identify only).")]
        public OrganData targetOrgan;
        public LocalizedText explanation;

        public bool IsValid(out string error)
        {
            error = null;
            if (!prompt.IsComplete) error = "prompt not fully localized";
            else if (type == QuestionType.MultipleChoice)
            {
                if (options == null || options.Count < 2) error = "needs at least 2 options";
                else if (correctIndex < 0 || correctIndex >= options.Count) error = "correctIndex out of range";
                else if (options.Exists(o => !o.IsComplete)) error = "option not fully localized";
            }
            else if (targetOrgan == null) error = "identify question without target organ";
            return error == null;
        }
    }

    [CreateAssetMenu(menuName = "Anatomia/Quiz", fileName = "Quiz_")]
    public class QuizData : ScriptableObject
    {
        public string id;
        public LocalizedText title;
        public List<QuizQuestion> questions = new List<QuizQuestion>();
    }
}
