using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    public enum HandGesture { None, Open, Pinch, Fist }

    /// <summary>
    /// Per-hand gesture state machine with confidence threshold, hysteresis (different enter/exit
    /// thresholds), debouncing (a new gesture must persist before it is accepted) and tracking-loss
    /// timeout. Pure logic, unit tested with synthetic features.
    /// </summary>
    public class GestureRecognizer
    {
        public float MinConfidence = 0.6f;
        public float PinchEnter = 0.28f, PinchExit = 0.42f;
        public float FistEnter = 1.15f, FistExit = 1.35f;
        public float OpenEnter = 1.45f;
        public float DebounceSeconds = 0.12f;
        public float LostTimeout = 0.45f;

        HandGesture m_Candidate = HandGesture.None;
        float m_CandidateSince, m_LastSeen = float.NegativeInfinity;

        public HandGesture State { get; private set; } = HandGesture.None;
        public HandGesture Previous { get; private set; } = HandGesture.None;
        public bool Changed { get; private set; }

        /// <summary>Raw classification of one frame, using hysteresis relative to the current state.</summary>
        public HandGesture Classify(HandFeatures f)
        {
            bool pinchHeld = State == HandGesture.Pinch ? f.Pinch < PinchExit : f.Pinch < PinchEnter;
            bool fistHeld = State == HandGesture.Fist ? f.Extension < FistExit : f.Extension < FistEnter;
            // A fist also brings thumb and index together: the fist test wins when fingers are curled.
            if (fistHeld && f.ExtendedFingers <= 1) return HandGesture.Fist;
            if (pinchHeld) return HandGesture.Pinch;
            if (f.Extension > OpenEnter && f.ExtendedFingers >= 3) return HandGesture.Open;
            return State == HandGesture.None ? HandGesture.Open : State; // ambiguous: keep the current gesture
        }

        /// <summary>Feeds one observation (hand seen). Returns the debounced state.</summary>
        public HandGesture Update(HandFeatures f, float confidence, float now)
        {
            Changed = false;
            if (confidence < MinConfidence) return Missing(now);
            m_LastSeen = now;
            var raw = Classify(f);
            if (raw != m_Candidate) { m_Candidate = raw; m_CandidateSince = now; }
            if (m_Candidate != State && now - m_CandidateSince >= DebounceSeconds) Set(m_Candidate);
            return State;
        }

        /// <summary>Called when the hand is not seen this frame.</summary>
        public HandGesture Missing(float now)
        {
            Changed = false;
            if (State != HandGesture.None && now - m_LastSeen > LostTimeout) { m_Candidate = HandGesture.None; Set(HandGesture.None); }
            return State;
        }

        void Set(HandGesture g)
        {
            Previous = State;
            State = g;
            Changed = true;
        }
    }
}
