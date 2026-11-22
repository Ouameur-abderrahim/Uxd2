using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// Turns tracked hands into interaction intents:
    ///   open hand → cursor (index fingertip) · pinch → select · fist → grab and move ·
    ///   two fists → scale (hand separation) and rotate (relative movement) · release → stop.
    /// </summary>
    public class GestureRecognitionManager : MonoBehaviour
    {
        [SerializeField] MonoBehaviour m_ProviderBehaviour; // must implement IHandTrackingProvider
        [SerializeField] WebcamBackground m_Background;
        [SerializeField] WebcamManager m_Webcam;

        public event Action<Vector2> Select;          // viewport position
        public event Action GrabStarted;
        public event Action<Vector2> GrabMoved;        // viewport delta
        public event Action GrabEnded;
        public event Action<float> TwoHandScale;       // factor
        public event Action<float> TwoHandRotate;      // degrees (screen plane)

        readonly HandLandmarkProcessor m_Processor = new HandLandmarkProcessor();
        readonly Dictionary<int, GestureRecognizer> m_Recognizers = new Dictionary<int, GestureRecognizer>();
        readonly List<int> m_Gone = new List<int>();
        int m_LastFrame = -1;
        int m_PrimaryId = -1;
        Vector2 m_LastGrabPos;
        bool m_Grabbing, m_TwoHand;
        float m_LastTwoDist, m_LastTwoAngle;

        public IHandTrackingProvider Provider => m_ProviderBehaviour as IHandTrackingProvider;
        public IReadOnlyList<ProcessedHand> Hands => m_Processor.Hands;
        public bool HasCursor { get; private set; }
        public Vector2 Cursor { get; private set; }
        public HandGesture PrimaryGesture { get; private set; }
        public bool TwoHandActive => m_TwoHand;

        public void Configure(MonoBehaviour provider, WebcamBackground background, WebcamManager webcam)
        {
            m_ProviderBehaviour = provider; m_Background = background; m_Webcam = webcam;
        }

        public HandGesture GestureOf(int trackId) => m_Recognizers.TryGetValue(trackId, out var r) ? r.State : HandGesture.None;

        void Update()
        {
            var provider = Provider;
            if (provider == null || !provider.IsRunning) { ResetAll(); return; }
            if (provider.FrameId == m_LastFrame) return;
            float dt = m_LastFrame < 0 ? 1f / 30f : Mathf.Clamp(Time.unscaledDeltaTime, 1f / 120f, 0.2f);
            m_LastFrame = provider.FrameId;
            if (m_Background != null) m_Processor.ImageToViewport = m_Background.ImageToViewport;
            if (m_Webcam != null && m_Webcam.Height > 0) m_Processor.ImageAspect = (float)m_Webcam.Width / m_Webcam.Height;
            float now = Time.unscaledTime;
            m_Processor.Process(provider.Hands, now, dt);

            // per-hand recognizers
            var seen = new HashSet<int>();
            foreach (var h in m_Processor.Hands)
            {
                seen.Add(h.TrackId);
                if (!m_Recognizers.TryGetValue(h.TrackId, out var r)) m_Recognizers[h.TrackId] = r = new GestureRecognizer();
                r.Update(h.Features, h.Confidence, now);
            }
            m_Gone.Clear();
            foreach (var kv in m_Recognizers)
            {
                if (seen.Contains(kv.Key)) continue;
                kv.Value.Missing(now);
                if (kv.Value.State == HandGesture.None) m_Gone.Add(kv.Key);
            }
            foreach (var id in m_Gone) { m_Recognizers.Remove(id); if (id == m_PrimaryId) m_PrimaryId = -1; }

            // primary hand = first hand still tracked
            if (m_PrimaryId < 0 || !seen.Contains(m_PrimaryId)) m_PrimaryId = m_Processor.Hands.Count > 0 ? m_Processor.Hands[0].TrackId : -1;
            ProcessedHand primary = null, secondary = null;
            foreach (var h in m_Processor.Hands) { if (h.TrackId == m_PrimaryId) primary = h; else if (secondary == null) secondary = h; }

            PrimaryGesture = primary != null ? GestureOf(primary.TrackId) : HandGesture.None;
            HasCursor = primary != null && PrimaryGesture != HandGesture.None;
            if (primary != null) Cursor = PrimaryGesture == HandGesture.Pinch ? primary.PinchPoint : primary.Viewport[HandJoint.IndexTip];

            // two-hand manipulation: both hands closed
            bool two = primary != null && secondary != null && GestureOf(primary.TrackId) == HandGesture.Fist && GestureOf(secondary.TrackId) == HandGesture.Fist;
            if (two)
            {
                var a = primary.PalmCenter; var b = secondary.PalmCenter;
                float dist = Vector2.Distance(a, b);
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                if (!m_TwoHand) { m_TwoHand = true; EndGrab(); }
                else
                {
                    if (m_LastTwoDist > 1e-3f) TwoHandScale?.Invoke(Mathf.Clamp(dist / m_LastTwoDist, 0.8f, 1.25f));
                    TwoHandRotate?.Invoke(Mathf.DeltaAngle(m_LastTwoAngle, ang));
                }
                m_LastTwoDist = dist; m_LastTwoAngle = ang;
                return;
            }
            m_TwoHand = false;

            // single hand
            if (primary == null) { EndGrab(); return; }
            var rec = m_Recognizers[primary.TrackId];
            if (rec.Changed && rec.State == HandGesture.Pinch) Select?.Invoke(primary.PinchPoint);
            if (rec.State == HandGesture.Fist)
            {
                if (!m_Grabbing) { m_Grabbing = true; m_LastGrabPos = primary.PalmCenter; GrabStarted?.Invoke(); }
                else { var d = primary.PalmCenter - m_LastGrabPos; m_LastGrabPos = primary.PalmCenter; if (d.sqrMagnitude > 1e-8f) GrabMoved?.Invoke(d); }
            }
            else EndGrab();
        }

        void EndGrab()
        {
            if (!m_Grabbing) return;
            m_Grabbing = false;
            GrabEnded?.Invoke();
        }

        void ResetAll()
        {
            EndGrab();
            m_TwoHand = false;
            HasCursor = false;
            PrimaryGesture = HandGesture.None;
            m_Recognizers.Clear();
            m_Processor.Process(null, Time.unscaledTime, 0.033f);
            m_LastFrame = -1;
        }
    }
}
