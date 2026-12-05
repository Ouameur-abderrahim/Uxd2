using System.Collections.Generic;
using Anatomia.Anatomy;

namespace Anatomia.Education
{
    /// <summary>Step-by-step guided exploration through a system's learning cards.</summary>
    public class GuidedTour
    {
        readonly List<LearningCard> m_Cards;

        public int Index { get; private set; }
        public int Count => m_Cards.Count;
        public LearningCard Current => Count > 0 ? m_Cards[Index] : null;
        public bool IsFirst => Index == 0;
        public bool IsLast => Index >= Count - 1;
        public bool Finished { get; private set; }

        public GuidedTour(IEnumerable<LearningCard> cards)
        {
            m_Cards = new List<LearningCard>();
            if (cards != null)
                foreach (var c in cards) if (c != null) m_Cards.Add(c);
        }

        /// <returns>false when moving past the last card (tour finished).</returns>
        public bool Next()
        {
            if (Count == 0) { Finished = true; return false; }
            if (IsLast) { Finished = true; return false; }
            Index++;
            return true;
        }

        public bool Previous()
        {
            if (Index == 0) return false;
            Index--;
            return true;
        }
    }
}
