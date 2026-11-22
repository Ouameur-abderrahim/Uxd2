using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Anatomia.Core
{
    [Serializable]
    public class SystemProgress
    {
        public string systemId;
        public int bestScore;
        public int bestMax;
        public int lastScore;
        public int lastMax;
        public int attempts;
        public bool tourCompleted;
        public bool breathingViewed;
        public List<string> organsViewed = new List<string>();
        public long lastPlayedUnix;

        public float BestRatio => bestMax > 0 ? (float)bestScore / bestMax : 0f;
        public bool QuizCompleted => attempts > 0;
    }

    /// <summary>One line of the learning history (most recent first in the dashboard).</summary>
    [Serializable]
    public class HistoryEntry
    {
        /// <summary>organ | quiz | tour | animation | mode</summary>
        public string kind;
        public string systemId;
        public string detail;
        public int score, max;
        public long unix;
    }

    [Serializable]
    public class ProgressData
    {
        public int version = 2;
        public string language = "fr";
        public List<SystemProgress> systems = new List<SystemProgress>();
        public List<HistoryEntry> history = new List<HistoryEntry>();
        public List<string> animationsViewed = new List<string>();
    }

    /// <summary>
    /// Local, offline progress persistence (JSON in Application.persistentDataPath).
    /// Writes are atomic (temp file + replace) and a corrupt file is backed up and reset
    /// rather than crashing the app. No personal data is stored.
    /// </summary>
    public class ProgressStore
    {
        public const string DefaultFileName = "anatomia_progress.json";

        readonly string m_Path;
        public ProgressData Data { get; private set; } = new ProgressData();
        public string FilePath => m_Path;

        public ProgressStore(string path = null)
        {
            m_Path = string.IsNullOrEmpty(path) ? Path.Combine(Application.persistentDataPath, DefaultFileName) : path;
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(m_Path)) { Data = new ProgressData(); return; }
                var json = File.ReadAllText(m_Path);
                var loaded = JsonUtility.FromJson<ProgressData>(json);
                Data = loaded ?? new ProgressData();
                if (Data.systems == null) Data.systems = new List<SystemProgress>();
                foreach (var s in Data.systems)
                    if (s.organsViewed == null) s.organsViewed = new List<string>();
                if (Data.history == null) Data.history = new List<HistoryEntry>();
                if (Data.animationsViewed == null) Data.animationsViewed = new List<string>();
                Data.version = 2;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Anatomia] Progress file unreadable, resetting. {e.Message}");
                try { if (File.Exists(m_Path)) File.Copy(m_Path, m_Path + ".corrupt", true); } catch { /* best effort */ }
                Data = new ProgressData();
            }
        }

        public bool Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(m_Path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var tmp = m_Path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(m_Path)) File.Delete(m_Path);
                File.Move(tmp, m_Path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Anatomia] Could not save progress: {e.Message}");
                return false;
            }
        }

        public SystemProgress GetSystem(string systemId)
        {
            var s = Data.systems.Find(x => x.systemId == systemId);
            if (s == null)
            {
                s = new SystemProgress { systemId = systemId };
                Data.systems.Add(s);
            }
            return s;
        }

        public void RecordQuiz(string systemId, int score, int max)
        {
            var s = GetSystem(systemId);
            s.attempts++;
            s.lastScore = score;
            s.lastMax = max;
            float ratio = max > 0 ? (float)score / max : 0f;
            if (s.bestMax == 0 || ratio > s.BestRatio || (Mathf.Approximately(ratio, s.BestRatio) && score > s.bestScore))
            {
                s.bestScore = score;
                s.bestMax = max;
            }
            s.lastPlayedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        /// <returns>true if the organ was not viewed before.</returns>
        public bool MarkOrganViewed(string systemId, string organId)
        {
            if (string.IsNullOrEmpty(organId)) return false;
            var s = GetSystem(systemId);
            if (s.organsViewed.Contains(organId)) return false;
            s.organsViewed.Add(organId);
            s.lastPlayedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return true;
        }

        public void MarkTourCompleted(string systemId) => GetSystem(systemId).tourCompleted = true;
        public void MarkBreathingViewed(string systemId) => GetSystem(systemId).breathingViewed = true;

        /// <summary>Overall completion in [0,1]: organs explored (40%), tour (20%), breathing (10%), quiz best score (30%).</summary>
        public float Completion(string systemId, int organCount)
        {
            var s = GetSystem(systemId);
            float organs = organCount > 0 ? Mathf.Clamp01((float)s.organsViewed.Count / organCount) : 0f;
            return organs * 0.4f + (s.tourCompleted ? 0.2f : 0f) + (s.breathingViewed ? 0.1f : 0f) + s.BestRatio * 0.3f;
        }

        public const int MaxHistory = 60;

        public void AddHistory(string kind, string systemId, string detail, int score = 0, int max = 0)
        {
            Data.history.Insert(0, new HistoryEntry { kind = kind, systemId = systemId, detail = detail, score = score, max = max, unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
            if (Data.history.Count > MaxHistory) Data.history.RemoveRange(MaxHistory, Data.history.Count - MaxHistory);
        }

        public bool MarkAnimationViewed(string animationId)
        {
            if (string.IsNullOrEmpty(animationId) || Data.animationsViewed.Contains(animationId)) return false;
            Data.animationsViewed.Add(animationId);
            return true;
        }

        /// <summary>Average completion over several systems (dashboard).</summary>
        public float OverallCompletion(IEnumerable<(string id, int organs)> systems)
        {
            float sum = 0f; int n = 0;
            foreach (var s in systems) { sum += Completion(s.id, s.organs); n++; }
            return n > 0 ? sum / n : 0f;
        }

        public void ResetAll() { Data = new ProgressData { language = Data.language }; }
    }
}
