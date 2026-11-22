using UnityEngine;
using UnityEngine.InputSystem;

namespace Anatomia.VR
{
    /// <summary>State of one hand/controller for this frame (from OpenXR controllers or the desktop simulator).</summary>
    public struct VRHandState
    {
        public bool Tracked;
        public Pose Pose;            // world space
        public float Trigger, Grip;
        public bool TriggerDown, TriggerUp, GripDown, GripUp, PrimaryDown;
        public Vector2 Stick;
    }

    /// <summary>
    /// Reads XR controllers through the Input System (generic &lt;XRController&gt; bindings, so any
    /// OpenXR interaction profile enabled in the project works: Oculus Touch, Valve Index, HTC Vive,
    /// Windows MR, KHR simple). In desktop simulation, the mouse drives the right hand.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class VRInputController : MonoBehaviour
    {
        [SerializeField] Transform m_LeftController;
        [SerializeField] Transform m_RightController;
        [SerializeField] Camera m_Head;

        InputAction m_LTrigger, m_RTrigger, m_LGrip, m_RGrip, m_LStick, m_RStick, m_LPrimary, m_RPrimary;
        bool m_LTrig, m_RTrig, m_LGr, m_RGr;

        public bool Simulation { get; set; }
        /// <summary>Simulation (touch): one-finger drag delta in pixels, used to look around.</summary>
        public Vector2 LookDelta { get; private set; }
        /// <summary>Simulation (touch): two-finger pinch factor and twist (degrees) this frame.</summary>
        public float PinchFactor { get; private set; } = 1f;
        public float TwistDegrees { get; private set; }

        Vector2 m_TouchStart; float m_TouchStartTime; bool m_TouchDragging, m_TapPending;
        Vector2 m_PrevA, m_PrevB; bool m_HasPair;
        public VRHandState Left { get; private set; }
        public VRHandState Right { get; private set; }
        public Transform LeftController => m_LeftController;
        public Transform RightController => m_RightController;

        public void Configure(Transform left, Transform right, Camera head) { m_LeftController = left; m_RightController = right; m_Head = head; }

        static InputAction Make(string name, InputActionType type, params string[] bindings)
        {
            var a = new InputAction(name, type);
            foreach (var b in bindings) a.AddBinding(b);
            a.Enable();
            return a;
        }

        void OnEnable()
        {
            m_LTrigger = Make("LTrigger", InputActionType.Value, "<XRController>{LeftHand}/trigger");
            m_RTrigger = Make("RTrigger", InputActionType.Value, "<XRController>{RightHand}/trigger");
            m_LGrip = Make("LGrip", InputActionType.Value, "<XRController>{LeftHand}/grip");
            m_RGrip = Make("RGrip", InputActionType.Value, "<XRController>{RightHand}/grip");
            m_LStick = Make("LStick", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis", "<XRController>{LeftHand}/thumbstick");
            m_RStick = Make("RStick", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis", "<XRController>{RightHand}/thumbstick");
            m_LPrimary = Make("LPrimary", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
            m_RPrimary = Make("RPrimary", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
        }

        void OnDisable()
        {
            foreach (var a in new[] { m_LTrigger, m_RTrigger, m_LGrip, m_RGrip, m_LStick, m_RStick, m_LPrimary, m_RPrimary }) a?.Dispose();
        }

        static VRHandState Build(Transform t, float trigger, float grip, Vector2 stick, bool primaryDown, ref bool trigHeld, ref bool gripHeld)
        {
            var s = new VRHandState
            {
                Tracked = t != null && t.gameObject.activeInHierarchy,
                Pose = t != null ? new Pose(t.position, t.rotation) : default,
                Trigger = trigger, Grip = grip, Stick = stick, PrimaryDown = primaryDown
            };
            bool trig = s.Tracked && trigger > (trigHeld ? 0.35f : 0.65f);   // hysteresis
            bool gr = s.Tracked && grip > (gripHeld ? 0.35f : 0.65f);
            s.TriggerDown = trig && !trigHeld; s.TriggerUp = !trig && trigHeld;
            s.GripDown = gr && !gripHeld; s.GripUp = !gr && gripHeld;
            trigHeld = trig; gripHeld = gr;
            return s;
        }

        public static bool IsTracked(UnityEngine.XR.XRNode node)
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out var tracked) && tracked;
        }

        public void Haptic(bool right, float amplitude = 0.25f, float duration = 0.04f)
        {
            if (Simulation) return;
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(right ? UnityEngine.XR.XRNode.RightHand : UnityEngine.XR.XRNode.LeftHand);
            if (device.isValid && device.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                device.SendHapticImpulse(0, amplitude, duration);
        }

        void Update()
        {
            if (Simulation) { UpdateSimulation(); return; }
            Left = Build(IsTracked(UnityEngine.XR.XRNode.LeftHand) ? m_LeftController : null, m_LTrigger.ReadValue<float>(), m_LGrip.ReadValue<float>(), m_LStick.ReadValue<Vector2>(), m_LPrimary.WasPressedThisFrame(), ref m_LTrig, ref m_LGr);
            Right = Build(IsTracked(UnityEngine.XR.XRNode.RightHand) ? m_RightController : null, m_RTrigger.ReadValue<float>(), m_RGrip.ReadValue<float>(), m_RStick.ReadValue<Vector2>(), m_RPrimary.WasPressedThisFrame(), ref m_RTrig, ref m_RGr);
        }

        /// <summary>
        /// Touch simulation (e.g. an iPad through Unity Remote): tap = trigger on what is under the
        /// finger, one-finger drag = look around, two fingers = pinch to scale / twist to rotate.
        /// </summary>
        bool UpdateTouchSimulation()
        {
            var ts = Touchscreen.current;
            LookDelta = Vector2.zero; PinchFactor = 1f; TwistDegrees = 0f;
            if (ts == null) return false;
            int active = 0; Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (active == 0) a = t.position.ReadValue(); else if (active == 1) b = t.position.ReadValue();
                active++;
            }
            bool tap = false;
            if (m_TapPending) { m_TapPending = false; }
            if (active == 1 && !m_HasPair)
            {
                var primary = ts.primaryTouch;
                if (primary.press.wasPressedThisFrame) { m_TouchStart = a; m_TouchStartTime = Time.unscaledTime; m_TouchDragging = false; }
                if (!m_TouchDragging && (a - m_TouchStart).magnitude > 18f) m_TouchDragging = true;
                if (m_TouchDragging) LookDelta = primary.delta.ReadValue();
                AimAt(a);
            }
            else if (active == 0 && ts.primaryTouch.press.wasReleasedThisFrame && !m_TouchDragging && !m_HasPair
                     && Time.unscaledTime - m_TouchStartTime < 0.5f)
            {
                AimAt(ts.primaryTouch.position.ReadValue());
                tap = true;
            }
            if (active >= 2)
            {
                if (m_HasPair)
                {
                    float d0 = Vector2.Distance(m_PrevA, m_PrevB), d1 = Vector2.Distance(a, b);
                    if (d0 > 1f) PinchFactor = d1 / d0;
                    TwistDegrees = Mathf.DeltaAngle(Mathf.Atan2(m_PrevB.y - m_PrevA.y, m_PrevB.x - m_PrevA.x) * Mathf.Rad2Deg,
                                                    Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                }
                m_PrevA = a; m_PrevB = b; m_HasPair = true;
                m_TouchDragging = true;
            }
            else if (active == 0) m_HasPair = false;
            if (active == 0 && !tap && !ts.primaryTouch.press.wasReleasedThisFrame) return m_HasPair;
            // a tap is a press + release of the trigger in consecutive frames
            Right = Build(m_RightController, tap ? 1f : 0f, 0f, Vector2.zero, false, ref m_RTrig, ref m_RGr);
            Left = new VRHandState { Tracked = false };
            return true;
        }

        void AimAt(Vector2 screen)
        {
            if (m_Head == null || m_RightController == null) return;
            var ray = m_Head.ScreenPointToRay(screen);
            m_RightController.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Head.transform.up));
        }

        /// <summary>Desktop simulation: the right "controller" follows the mouse ray from the camera.</summary>
        void UpdateSimulation()
        {
            if (UpdateTouchSimulation()) return;
            var mouse = Mouse.current; var kb = Keyboard.current;
            if (m_Head != null && m_RightController != null && mouse != null)
            {
                var ray = m_Head.ScreenPointToRay(mouse.position.ReadValue());
                m_RightController.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Head.transform.up));
            }
            float trig = mouse != null && mouse.leftButton.isPressed ? 1f : 0f;
            float grip = mouse != null && mouse.rightButton.isPressed ? 1f : 0f;
            var stick = Vector2.zero;
            if (kb != null)
            {
                if (kb.jKey.isPressed) stick.x -= 1f;
                if (kb.lKey.isPressed) stick.x += 1f;
                if (kb.iKey.isPressed) stick.y += 1f;
                if (kb.kKey.isPressed) stick.y -= 1f;
            }
            Right = Build(m_RightController, trig, grip, stick, kb != null && kb.spaceKey.wasPressedThisFrame, ref m_RTrig, ref m_RGr);
            Left = new VRHandState { Tracked = false };
        }
    }
}
