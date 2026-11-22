using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Anatomia.AR
{
    /// <summary>Pure gesture maths (unit tested).</summary>
    public static class GestureMath
    {
        public static float PinchFactor(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1)
        {
            float d0 = Vector2.Distance(a0, b0);
            float d1 = Vector2.Distance(a1, b1);
            return d0 > 1e-3f ? d1 / d0 : 1f;
        }

        /// <summary>Signed rotation in degrees of the segment a→b between two frames (counter-clockwise positive).</summary>
        public static float TwistDegrees(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1)
        {
            float t0 = Mathf.Atan2(b0.y - a0.y, b0.x - a0.x) * Mathf.Rad2Deg;
            float t1 = Mathf.Atan2(b1.y - a1.y, b1.x - a1.x) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(t0, t1);
        }

        public static Vector2 Midpoint(Vector2 a, Vector2 b) => (a + b) * 0.5f;
    }

    /// <summary>
    /// Unified touch + mouse gesture recogniser (Input System). Emits tap, one-finger drag,
    /// pinch, twist and two-finger pan. Gestures that start over UI are ignored.
    /// Mouse mapping (desktop preview): left = tap/drag, wheel = pinch, right drag = twist, middle drag = pan.
    /// </summary>
    public class GestureInput : MonoBehaviour
    {
        [Tooltip("Movement (in dp) before a touch becomes a drag.")]
        [SerializeField] float m_DragThresholdDp = 10f;
        [SerializeField] float m_TapMaxSeconds = 0.35f;

        public event Action<Vector2> Tap;
        public event Action<Vector2> DragStarted;
        public event Action<Vector2, Vector2> Drag;   // position, delta (pixels)
        public event Action DragEnded;
        public event Action<float, Vector2> Pinch;     // scale factor, centre
        public event Action<float> Twist;              // degrees
        public event Action<Vector2> TwoFingerPan;     // delta (pixels)

        /// <summary>Returns true when a screen position is covered by interactive UI.</summary>
        public Func<Vector2, bool> IsOverUI { get; set; }

        Vector2 m_StartPos, m_LastPos;
        float m_StartTime;
        bool m_Tracking, m_Dragging, m_MultiTouch, m_BlockedByUI;
        Vector2 m_PrevA, m_PrevB;
        bool m_HasPrevPair;

        float DragThresholdPx => m_DragThresholdDp * Mathf.Max(1f, (Screen.dpi > 0 ? Screen.dpi : 160f) / 160f);

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            ResetState();
        }

        void OnDisable()
        {
            if (m_Dragging) DragEnded?.Invoke();
            ResetState();
        }

        void ResetState()
        {
            m_Tracking = m_Dragging = m_MultiTouch = m_BlockedByUI = m_HasPrevPair = false;
        }

        bool OverUI(Vector2 p) => IsOverUI != null && IsOverUI(p);

        void Update()
        {
            var touches = Touch.activeTouches;
            if (touches.Count > 0) { HandleTouches(touches); return; }
            if (m_Tracking && Mouse.current == null) EndPointer(m_LastPos, true);
            HandleMouse();
        }

        // ---------------- Touch ----------------

        void HandleTouches(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            if (touches.Count == 1)
            {
                var t = touches[0];
                m_HasPrevPair = false;
                switch (t.phase)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began:
                        BeginPointer(t.screenPosition);
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Moved:
                    case UnityEngine.InputSystem.TouchPhase.Stationary:
                        if (!m_Tracking && !m_MultiTouch) BeginPointer(t.screenPosition);
                        MovePointer(t.screenPosition);
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Ended:
                        EndPointer(t.screenPosition, false);
                        m_MultiTouch = false;
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Canceled:
                        EndPointer(t.screenPosition, true);
                        m_MultiTouch = false;
                        break;
                }
                return;
            }

            // Two or more fingers: pinch / twist / pan with the first two.
            if (m_Dragging) { DragEnded?.Invoke(); m_Dragging = false; }
            m_Tracking = false;
            m_MultiTouch = true;
            Vector2 a = touches[0].screenPosition, b = touches[1].screenPosition;
            if (!m_HasPrevPair)
            {
                m_BlockedByUI = OverUI(GestureMath.Midpoint(a, b));
                m_PrevA = a; m_PrevB = b; m_HasPrevPair = true;
                return;
            }
            if (!m_BlockedByUI)
            {
                float f = GestureMath.PinchFactor(m_PrevA, m_PrevB, a, b);
                if (Mathf.Abs(f - 1f) > 1e-4f) Pinch?.Invoke(f, GestureMath.Midpoint(a, b));
                float tw = GestureMath.TwistDegrees(m_PrevA, m_PrevB, a, b);
                if (Mathf.Abs(tw) > 0.01f) Twist?.Invoke(tw);
                var pan = GestureMath.Midpoint(a, b) - GestureMath.Midpoint(m_PrevA, m_PrevB);
                if (pan.sqrMagnitude > 0.01f) TwoFingerPan?.Invoke(pan);
            }
            m_PrevA = a; m_PrevB = b;
        }

        // ---------------- Mouse ----------------

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();

            if (mouse.leftButton.wasPressedThisFrame) BeginPointer(pos);
            else if (mouse.leftButton.isPressed && m_Tracking) MovePointer(pos);
            else if (mouse.leftButton.wasReleasedThisFrame && m_Tracking) EndPointer(pos, false);

            if (OverUI(pos)) return;

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                // Normalise platform differences (notch = 120 on Windows, ~1–10 on macOS).
                float steps = Mathf.Clamp(scroll / (Mathf.Abs(scroll) > 20f ? 120f : 10f), -1f, 1f);
                Pinch?.Invoke(1f + steps * 0.12f, pos);
            }
            var delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed && Mathf.Abs(delta.x) > 0.01f) Twist?.Invoke(-delta.x * 0.4f);
            if (mouse.middleButton.isPressed && delta.sqrMagnitude > 0.01f) TwoFingerPan?.Invoke(delta);
        }

        // ---------------- Single pointer state machine ----------------

        void BeginPointer(Vector2 pos)
        {
            m_Tracking = true;
            m_Dragging = false;
            m_BlockedByUI = OverUI(pos);
            m_StartPos = m_LastPos = pos;
            m_StartTime = Time.unscaledTime;
        }

        void MovePointer(Vector2 pos)
        {
            if (!m_Tracking || m_BlockedByUI) { m_LastPos = pos; return; }
            if (!m_Dragging && (pos - m_StartPos).magnitude > DragThresholdPx)
            {
                m_Dragging = true;
                DragStarted?.Invoke(m_StartPos);
            }
            if (m_Dragging)
            {
                var delta = pos - m_LastPos;
                if (delta.sqrMagnitude > 0f) Drag?.Invoke(pos, delta);
            }
            m_LastPos = pos;
        }

        void EndPointer(Vector2 pos, bool cancelled)
        {
            if (!m_Tracking) return;
            m_Tracking = false;
            if (m_Dragging) { m_Dragging = false; DragEnded?.Invoke(); return; }
            if (!cancelled && !m_BlockedByUI && !m_MultiTouch && Time.unscaledTime - m_StartTime <= m_TapMaxSeconds)
                Tap?.Invoke(pos);
        }
    }
}
