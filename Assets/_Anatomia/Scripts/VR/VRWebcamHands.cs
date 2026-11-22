using Anatomia.Anatomy;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.BodyTracking;
using Anatomia.WebcamXR.HandTracking;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anatomia.VR
{
    /// <summary>
    /// Webcam hands in the VR desktop simulation: BlazeHand runs on the webcam frames and the two
    /// hands appear in the virtual world as translucent blue 3D hands ("hologram" hands, built from
    /// the 21 joints and their depth). In the virtual world they sit in front of the user, lower in
    /// the view like one's own hands; while the anatomy follows the body over the webcam image they
    /// are laid over the real hands instead. Gestures drive the experience without controllers:
    ///   pinch → click (world-menu buttons and organs, aimed from the eye through the fingertips) ·
    ///   fist → move the anatomy · two fists → rotate (turn the fists) and scale (apart / together).
    /// While the anatomy follows the body, the person turns to turn it: fists only shift and zoom.
    /// </summary>
    public class VRWebcamHands : MonoBehaviour
    {
        [SerializeField] BlazeHandTrackingProvider m_Provider;
        [SerializeField] GestureRecognitionManager m_Gestures;
        [SerializeField] WebcamFrameProvider m_Frames;
        [SerializeField] Camera m_Head;
        [SerializeField] VRAnatomyInteraction m_Interaction;
        [SerializeField] Transform m_ModelRoot;
        [SerializeField] WebcamAnatomyOverlay m_Overlay;
        [SerializeField] BodyAnatomyFitter m_BodyFitter;
        [SerializeField] Material m_LineMaterial;
        [SerializeField] Material m_HandMaterial;
        [Header("Virtual-world hands (in front of the user)")]
        [SerializeField] float m_HandDistance = 0.45f;
        [Tooltip("Size of the box (m) the webcam image is mapped to, and its vertical centre below the eyes.")]
        [SerializeField] Vector2 m_ReachBox = new Vector2(0.80f, 0.55f);
        [SerializeField] float m_ReachCenterY = -0.17f;
        [SerializeField] float m_DefaultDepth = 1.2f;
        [SerializeField] float m_RotateGain = 1.5f;
        [SerializeField] Vector2 m_ScaleLimits = new Vector2(0.1f, 2.5f);

        const int HoverPointer = 2;
        const float ImageAspect = 16f / 9f; // webcam frames (isotropic hand measurements)
        static readonly Color Open = new Color(0.3f, 0.9f, 1f), PinchColor = new Color(1f, 0.85f, 0.2f), FistColor = new Color(1f, 0.45f, 0.35f);
        static readonly Color HandBase = new Color(0.22f, 0.45f, 1f, 0.28f), HandRim = new Color(0.55f, 0.9f, 1f, 0.95f);

        readonly VRGhostHandMesh[] m_Meshes = new VRGhostHandMesh[2];
        readonly MeshRenderer[] m_HandRenderers = new MeshRenderer[2];
        readonly Vector3[] m_Joints = new Vector3[HandJoint.Count];
        readonly float[] m_HandScale = { 0f, 0f };
        MaterialPropertyBlock m_Props;
        LineRenderer m_Cursor, m_Link;
        Transform m_VisualRoot;
        VRButton m_Hover;

        public bool Enabled { get; private set; }
        public HandTrackingStatus Status => m_Provider != null ? m_Provider.Status : HandTrackingStatus.Unavailable;
        public int HandCount => m_Gestures != null ? m_Gestures.Hands.Count : 0;
        public HandGesture PrimaryGesture => m_Gestures != null ? m_Gestures.PrimaryGesture : HandGesture.None;

        public bool Begin()
        {
            if (m_Provider == null || m_Gestures == null || m_Frames == null) return false;
            if (!m_Provider.StartTracking(m_Frames)) return false;
            EnsureVisuals();
            m_Gestures.enabled = true;
            if (!Enabled)
            {
                m_Gestures.Select += OnSelect;
                m_Gestures.GrabMoved += OnGrabMoved;
                m_Gestures.TwoHandScale += OnScale;
                m_Gestures.TwoHandRotate += OnRotate;
            }
            Enabled = true;
            return true;
        }

        public void End()
        {
            if (Enabled && m_Gestures != null)
            {
                m_Gestures.Select -= OnSelect;
                m_Gestures.GrabMoved -= OnGrabMoved;
                m_Gestures.TwoHandScale -= OnScale;
                m_Gestures.TwoHandRotate -= OnRotate;
                m_Gestures.enabled = false;
            }
            Enabled = false;
            m_Provider?.StopTracking();
            SetHover(null);
            if (m_VisualRoot != null) m_VisualRoot.gameObject.SetActive(false);
        }

        void OnDisable() { if (Enabled) End(); }

        /// <summary>True while the anatomy is laid on the person in the webcam image: hands then overlay the real ones.</summary>
        bool Following => m_Overlay != null && m_Overlay.Following;
        float OverlayDepth => (m_BodyFitter != null && m_BodyFitter.PersonInView ? m_BodyFitter.Depth : m_DefaultDepth) * 0.88f; // hands are in front of the body

        // ------------------------------------------------------------------ hand placement
        /// <summary>World position of a point of a hand given in webcam-viewport coordinates and relative depth.</summary>
        public Vector3 HandPoint(ProcessedHand hand, int slot, Vector2 viewport, float depth)
        {
            var cam = m_Head.transform;
            if (Following)
            {
                // over the real hands in the webcam image: same projection as the background
                float d = OverlayDepth;
                float width = 2f * d * Mathf.Tan(m_Head.fieldOfView * Mathf.Deg2Rad * 0.5f) * m_Head.aspect;
                return m_Head.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, d)) + cam.forward * (depth * width);
            }
            // virtual world: the wrist moves inside a reach box in front of the user; the hand keeps
            // a natural size (scaled from its own palm) and its depth from the joints' relative z
            var wristVp = hand.Viewport[HandJoint.Wrist];
            var wrist = cam.position + cam.forward * m_HandDistance
                        + cam.right * ((wristVp.x - 0.5f) * m_ReachBox.x)
                        + cam.up * (m_ReachCenterY + (wristVp.y - 0.5f) * m_ReachBox.y);
            float k = m_HandScale[slot] > 0f ? m_HandScale[slot] : 1f;
            float dx = (viewport.x - wristVp.x) * ImageAspect, dy = viewport.y - wristVp.y;
            float dz = (depth - hand.Depth[HandJoint.Wrist]) * ImageAspect;
            // closer to the webcam = reaching forward into the scene
            return wrist + (cam.right * dx + cam.up * dy - cam.forward * dz) * k;
        }

        /// <summary>Scale (m per isotropic image unit) giving the hand a natural size, smoothed.</summary>
        public void UpdateScale(ProcessedHand hand, int slot)
        {
            var a = hand.Viewport[HandJoint.Wrist]; var b = hand.Viewport[HandJoint.MiddleMcp];
            float dz = (hand.Depth[HandJoint.MiddleMcp] - hand.Depth[HandJoint.Wrist]) * ImageAspect;
            float len = new Vector3((b.x - a.x) * ImageAspect, b.y - a.y, dz).magnitude;
            if (len < 1e-4f) return;
            float target = VRGhostHandMesh.ReferencePalmLength * 0.95f / len; // a slightly smaller-than-adult hand
            m_HandScale[slot] = m_HandScale[slot] <= 0f ? target : Mathf.Lerp(m_HandScale[slot], target, 0.2f);
        }

        ProcessedHand PrimaryHand(out int slot)
        {
            slot = -1;
            var hands = m_Gestures.Hands;
            float best = float.MaxValue;
            for (int i = 0; i < hands.Count && i < 2; i++)
            {
                float d = (hands[i].PinchPoint - m_Gestures.Cursor).sqrMagnitude;
                if (d < best) { best = d; slot = i; }
            }
            return slot >= 0 ? hands[slot] : null;
        }

        /// <summary>Pointer ray: from the eye through the pinch point of the hand (aim with the fingertips).</summary>
        Ray PointerRay(Vector2 viewport)
        {
            var hand = Following ? null : PrimaryHand(out _);
            if (hand == null) return m_Head.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            PrimaryHand(out int slot);
            float depth = (hand.Depth[HandJoint.ThumbTip] + hand.Depth[HandJoint.IndexTip]) * 0.5f;
            var p = HandPoint(hand, slot, viewport, depth);
            var eye = m_Head.transform.position;
            return new Ray(eye, (p - eye).normalized);
        }

        // ------------------------------------------------------------------ gestures
        void OnSelect(Vector2 viewport)
        {
            if (m_Head == null || m_Interaction == null) return;
            m_Interaction.Click(PointerRay(viewport));
        }

        void OnGrabMoved(Vector2 delta)
        {
            if (Following) { m_Overlay.MoveNormalized(delta); return; }
            if (m_ModelRoot == null || m_Head == null) return;
            var cam = m_Head.transform;
            float dist = Mathf.Max(0.3f, Vector3.Dot(m_ModelRoot.position - cam.position, cam.forward));
            // the hand moves in its reach box: the model follows the same angle at its own distance
            float gain = dist / m_HandDistance;
            m_ModelRoot.position += (cam.right * (delta.x * m_ReachBox.x) + cam.up * (delta.y * m_ReachBox.y)) * gain;
        }

        void OnScale(float factor)
        {
            if (Following) { m_Overlay.ScaleBy(factor); return; }
            if (m_ModelRoot == null) return;
            m_ModelRoot.localScale = Vector3.one * Mathf.Clamp(m_ModelRoot.localScale.x * factor, m_ScaleLimits.x, m_ScaleLimits.y);
        }

        void OnRotate(float degrees)
        {
            if (Following) return; // the real body drives the orientation
            if (m_ModelRoot != null) m_ModelRoot.Rotate(Vector3.up, -degrees * m_RotateGain, Space.World);
        }

        // ------------------------------------------------------------------ visuals
        LineRenderer Line(string name, float width, bool loop)
        {
            var go = new GameObject(name);
            go.layer = 2; // Ignore Raycast
            go.transform.SetParent(m_VisualRoot, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.startWidth = line.endWidth = width;
            line.numCapVertices = 4; line.numCornerVertices = 2;
            line.sharedMaterial = m_LineMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = 10; // over the anatomy's transparent parts
            line.enabled = false;
            return line;
        }

        void EnsureVisuals()
        {
            if (m_VisualRoot != null) { m_VisualRoot.gameObject.SetActive(true); return; }
            m_Props = new MaterialPropertyBlock();
            m_VisualRoot = new GameObject("Webcam hands").transform;
            m_VisualRoot.SetParent(transform, false);
            for (int h = 0; h < 2; h++)
            {
                var go = new GameObject("Hologram hand " + h);
                go.layer = 2; // never hit by the pointer rays
                go.transform.SetParent(m_VisualRoot, false);
                m_Meshes[h] = new VRGhostHandMesh();
                go.AddComponent<MeshFilter>().sharedMesh = m_Meshes[h].Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = m_HandMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sortingOrder = 9;
                mr.enabled = false;
                m_HandRenderers[h] = mr;
            }
            m_Cursor = Line("Hand cursor", 0.004f, true);
            m_Cursor.positionCount = 24;
            m_Link = Line("Two-hand link", 0.006f, false);
            m_Link.positionCount = 2;
        }

        void OnDestroy()
        {
            foreach (var m in m_Meshes) if (m != null) Destroy(m.Mesh);
        }

        static Color ColorOf(HandGesture g) => g == HandGesture.Pinch ? PinchColor : g == HandGesture.Fist ? FistColor : Open;

        void SetHover(VRButton button)
        {
            if (m_Hover == button) return;
            if (m_Hover != null) m_Hover.SetHover(false, HoverPointer);
            m_Hover = button;
            if (m_Hover != null) m_Hover.SetHover(true, HoverPointer);
        }

        void LateUpdate()
        {
            if (!Enabled || m_Gestures == null || m_Head == null || m_VisualRoot == null) return;
            var hands = m_Gestures.Hands;
            for (int h = 0; h < 2; h++)
            {
                bool show = h < hands.Count && m_HandMaterial != null;
                m_HandRenderers[h].enabled = show;
                if (!show) { m_HandScale[h] = 0f; continue; }
                var hand = hands[h];
                UpdateScale(hand, h);
                for (int j = 0; j < HandJoint.Count; j++) m_Joints[j] = HandPoint(hand, h, hand.Viewport[j], hand.Depth[j]);
                m_Meshes[h].Build(m_Joints, m_HandRenderers[h].transform.worldToLocalMatrix);
                // the hologram's rim tints with the gesture (pinch = yellow, fist = coral)
                var g = m_Gestures.GestureOf(hand.TrackId);
                var rim = g == HandGesture.Pinch || g == HandGesture.Fist ? Color.Lerp(HandRim, ColorOf(g), 0.65f) : HandRim;
                m_Props.SetColor("_BaseColor", HandBase);
                m_Props.SetColor("_RimColor", rim);
                m_HandRenderers[h].SetPropertyBlock(m_Props);
            }
            m_Link.enabled = m_Gestures.TwoHandActive && hands.Count >= 2;
            if (m_Link.enabled)
            {
                m_Link.startColor = m_Link.endColor = FistColor;
                m_Link.SetPosition(0, HandPoint(hands[0], 0, hands[0].PalmCenter, hands[0].Depth[HandJoint.MiddleMcp]));
                m_Link.SetPosition(1, HandPoint(hands[1], 1, hands[1].PalmCenter, hands[1].Depth[HandJoint.MiddleMcp]));
            }

            // aiming ring where the eye-through-fingertips ray lands + hover on world-menu buttons
            m_Cursor.enabled = m_Gestures.HasCursor;
            if (!m_Gestures.HasCursor) { SetHover(null); return; }
            var ray = PointerRay(m_Gestures.Cursor);
            VRButton button = null; OrganView part = null;
            bool hit = m_Interaction != null && m_Interaction.Point(ray, out button, out part);
            SetHover(button);
            var forward = m_Head.transform.forward;
            float ringDepth = Following ? OverlayDepth : 1.6f;
            if (hit && Physics.Raycast(ray, out var any, 10f, ~(1 << 2), QueryTriggerInteraction.Collide))
                ringDepth = Mathf.Max(0.1f, Vector3.Dot(any.point - ray.origin, forward) - 0.01f);
            float along = ringDepth / Mathf.Max(0.1f, Vector3.Dot(ray.direction, forward));
            var center = ray.origin + ray.direction * along;
            bool pinch = m_Gestures.PrimaryGesture == HandGesture.Pinch;
            float radius = ringDepth * (pinch ? 0.008f : 0.014f) * (button != null || part != null ? 1.25f : 1f);
            var color = button != null || part != null ? new Color(0.42f, 1f, 0.78f) : ColorOf(m_Gestures.PrimaryGesture);
            m_Cursor.startColor = m_Cursor.endColor = color;
            var right = m_Head.transform.right; var up = m_Head.transform.up;
            for (int i = 0; i < m_Cursor.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / m_Cursor.positionCount;
                m_Cursor.SetPosition(i, center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
            }
        }
    }
}
