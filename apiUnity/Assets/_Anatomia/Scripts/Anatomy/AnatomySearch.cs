using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Anatomia.Core;

namespace Anatomia.Anatomy
{
    /// <summary>
    /// Accent- and case-insensitive organ search over French, English and Latin names, keywords and
    /// the system name. Pure logic (no Unity objects needed beyond OrganData), unit tested.
    /// </summary>
    public static class AnatomySearch
    {
        public struct Result
        {
            public OrganData Organ;
            public int Score;
        }

        /// <summary>Lower-case, accents removed, punctuation turned into spaces.</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var decomposed = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var c in decomposed)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
                else sb.Append(' ');
            }
            return sb.ToString().Replace("œ", "oe").Replace("æ", "ae").Trim();
        }

        static int ScoreField(string field, string query, string[] tokens, int weight)
        {
            if (string.IsNullOrEmpty(field)) return 0;
            if (field == query) return 100 * weight;
            if (field.StartsWith(query, System.StringComparison.Ordinal)) return 60 * weight;
            // every token must appear (prefix of a word scores more than a substring)
            int score = 0;
            foreach (var t in tokens)
            {
                if (t.Length == 0) continue;
                int idx = field.IndexOf(t, System.StringComparison.Ordinal);
                if (idx < 0) return 0;
                bool wordStart = idx == 0 || field[idx - 1] == ' ';
                score += wordStart ? 20 : 8;
            }
            return score * weight;
        }

        public static int Score(OrganData organ, string normalizedQuery, string systemName = null)
        {
            if (organ == null || string.IsNullOrEmpty(normalizedQuery)) return 0;
            var tokens = normalizedQuery.Split(' ');
            int best = 0;
            void Try(string text, int w)
            {
                int s = ScoreField(Normalize(text), normalizedQuery, tokens, w);
                if (s > best) best = s;
            }
            Try(organ.displayName.fr, 3);
            Try(organ.displayName.en, 3);
            Try(organ.latinName, 2);
            Try(organ.keywords, 2);
            Try(organ.id != null ? organ.id.Replace('_', ' ') : null, 1);
            Try(systemName, 1);
            return best;
        }

        /// <summary>Ranked matches (best first). Empty query returns nothing.</summary>
        public static List<Result> Search(IEnumerable<OrganData> organs, string query, int max = 20,
                                          System.Func<OrganData, string> systemNameOf = null)
        {
            var results = new List<Result>();
            var q = Normalize(query);
            if (q.Length == 0 || organs == null) return results;
            foreach (var o in organs)
            {
                int s = Score(o, q, systemNameOf?.Invoke(o));
                if (s > 0) results.Add(new Result { Organ = o, Score = s });
            }
            results.Sort((a, b) =>
            {
                int c = b.Score.CompareTo(a.Score);
                return c != 0 ? c : string.CompareOrdinal(Loc.Text(a.Organ.displayName), Loc.Text(b.Organ.displayName));
            });
            if (results.Count > max) results.RemoveRange(max, results.Count - max);
            return results;
        }
    }
}
