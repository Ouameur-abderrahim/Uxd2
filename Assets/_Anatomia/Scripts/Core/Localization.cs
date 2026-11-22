using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anatomia.Core
{
    public enum Language { French = 0, English = 1 }

    /// <summary>Bilingual text stored directly on content assets (organs, quiz, cards). French is the reference.</summary>
    [Serializable]
    public struct LocalizedText
    {
        [TextArea(1, 6)] public string fr;
        [TextArea(1, 6)] public string en;

        public LocalizedText(string fr, string en) { this.fr = fr; this.en = en; }

        public string Get(Language lang)
        {
            if (lang == Language.English && !string.IsNullOrEmpty(en)) return en;
            return fr ?? string.Empty;
        }

        public bool IsComplete => !string.IsNullOrWhiteSpace(fr) && !string.IsNullOrWhiteSpace(en);

        public override string ToString() => Get(Loc.Current);
    }

    /// <summary>
    /// UI string table loaded from Resources/Localization/ui_strings.txt.
    /// Format, one entry per line:  key | texte français | english text
    /// Lines starting with '#' are comments. "\n" in text becomes a line break.
    /// Adding a language = adding a column + an enum value.
    /// </summary>
    public static class Loc
    {
        public const string ResourcePath = "Localization/ui_strings";

        static Dictionary<string, string[]> s_Table;
        static Language s_Current = Language.French;

        public static Language Current => s_Current;

        public static void SetLanguage(Language lang)
        {
            if (s_Current == lang) return;
            s_Current = lang;
            EventBus<LanguageChangedEvent>.Publish(new LanguageChangedEvent { Language = lang });
        }

        public static void EnsureLoaded()
        {
            if (s_Table != null) return;
            var asset = Resources.Load<TextAsset>(ResourcePath);
            s_Table = asset != null ? Parse(asset.text) : new Dictionary<string, string[]>();
            if (asset == null) Debug.LogWarning("[Anatomia] Localization table not found at Resources/" + ResourcePath);
        }

        /// <summary>For tests / hot reload.</summary>
        public static void LoadFromText(string text) => s_Table = Parse(text);

        public static Dictionary<string, string[]> Parse(string text)
        {
            var table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return table;
            var lines = text.Split('\n');
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.TrimStart().StartsWith("#")) continue;
                var cols = line.Split('|');
                if (cols.Length < 2) continue;
                var key = cols[0].Trim();
                if (key.Length == 0) continue;
                var values = new string[2];
                for (int i = 0; i < 2; i++)
                {
                    var v = i + 1 < cols.Length ? cols[i + 1].Trim() : string.Empty;
                    values[i] = v.Replace("\\n", "\n");
                }
                table[key] = values;
            }
            return table;
        }

        public static bool Has(string key)
        {
            EnsureLoaded();
            return s_Table.ContainsKey(key);
        }

        public static string Get(string key)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (s_Table.TryGetValue(key, out var values))
            {
                var v = values[(int)s_Current];
                if (string.IsNullOrEmpty(v)) v = values[0];
                return v;
            }
            return key; // visible fallback makes missing keys easy to spot
        }

        public static string Format(string key, params object[] args)
        {
            try { return string.Format(Get(key), args); }
            catch (FormatException) { return Get(key); }
        }

        public static string Text(LocalizedText text) => text.Get(s_Current);

        public static IEnumerable<string> Keys
        {
            get { EnsureLoaded(); return s_Table.Keys; }
        }
    }
}
