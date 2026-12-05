using Anatomia.Anatomy;
using UnityEngine;

namespace Anatomia.VR
{
    /// <summary>
    /// VR interaction with the atlas: controller rays (line renderers) point at organs and menu
    /// buttons; trigger = select / press; grip = grab the model (moves and turns with the hand);
    /// both grips = scale by hand separation and rotate around the vertical axis; thumbstick =
    /// rotate (x) and scale (y).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class VRAnatomyInteraction : MonoBehaviour
    {
        [SerializeField] VRInputController m_Input;
        [SerializeField] AnatomyModel m_Model;
        [SerializeField] Transform m_ModelRoot;
        [SerializeField] LineRenderer m_LeftRay;
        [SerializeField] LineRenderer m_RightRay;
        [SerializeField] float m_RayLength = 6f;
        [SerializeField] Vector2 m_ScaleLimits = new Vector2(0.1f, 2.5f);

        public event System.Action<OrganData, OrganView> OrganSelected;

        readonly Transform[] m_Reticles = new Transform[2];
        OrganView m_PointedL, m_PointedR;
        bool m_WaitForGripRelease;
        public bool IsManipulating => m_Grabbing || m_TwoHand;
        /// <summary>False while something else drives the model (body follow): rays still select.</summary>
        public bool AllowManipulation { get; set; } = true;
        VRButton m_HoverL, m_HoverR;
        // one-hand grab
        bool m_Grabbing; bool m_GrabRight;
        Vector3 m_GrabLocalPos; Quaternion m_GrabLocalRot;
        // two-hand
        bool m_TwoHand; float m_StartDist, m_StartScale; float m_StartYaw, m_StartModelYaw; Vector3 m_StartMid, m_StartPos;

        public void Configure(VRInputController input, AnatomyModel model, Transform modelRoot, LineRenderer left, LineRenderer right)
        {
            m_Input = input; m_Model = model; m_ModelRoot = modelRoot; m_LeftRay = left; m_RightRay = right;
        }

        void Update()
        {
            if (m_Input == null || m_Model == null || m_ModelRoot == null) return;
            var l = m_Input.Left; var r = m_Input.Right;
            HandleRay(l, m_LeftRay, ref m_HoverL, ref m_PointedL, 0);
            HandleRay(r, m_RightRay, ref m_HoverR, ref m_PointedR, 1);
            if (!AllowManipulation) { m_Grabbing = m_TwoHand = false; return; }
            HandleGrab(l, r);
            // thumbstick: rotate / scale
            var stick = r.Tracked ? r.Stick : Vector2.zero;
            if (l.Tracked && l.Stick.sqrMagnitude > stick.sqrMagnitude) stick = l.Stick;
            if (stick.sqrMagnitude > 0.04f && !IsManipulating && m_HoverL == null && m_HoverR == null)
            {
                m_ModelRoot.Rotate(Vector3.up, -stick.x * 90f * Time.deltaTime, Space.World);
                float s = Mathf.Clamp(m_ModelRoot.localScale.x * (1f + stick.y * 0.8f * Time.deltaTime), m_ScaleLimits.x, m_ScaleLimits.y);
                m_ModelRoot.localScale = Vector3.one * s;
            }
        }

        void HandleRay(VRHandState h, LineRenderer line, ref VRButton hover, ref OrganView pointed, int pointer)
        {
            if (line != null) line.enabled = h.Tracked;
            EnsureReticle(pointer, line);
            var reticle = m_Reticles[pointer];
            pointed = null;
            if (!h.Tracked)
            {
                if (hover != null) hover.SetHover(false, pointer);
                hover = null;
                if (reticle != null) reticle.gameObject.SetActive(false);
                return;
            }
            var origin = h.Pose.position;
            var dir = h.Pose.rotation * Vector3.forward;
            var ray = new Ray(origin, dir);
            float end = m_RayLength;
            VRButton button = null;
            // UI-only query: a dense atlas cannot fill the buffer and make menu buttons unclickable.
            bool surface = Physics.Raycast(ray, out var uiHit, m_RayLength, 1 << 5, QueryTriggerInteraction.Collide);
            if (surface)
            {
                end = uiHit.distance;
                var target = uiHit.collider.GetComponent<VRButtonTarget>();
                if (target != null && target.Button != null && target.Button.Interactable) button = target.Button;
            }
            if (m_Model.TryPick(ray, out var part, m_RayLength))
            {
                float distance = part.Collider != null && part.Collider.Raycast(ray, out var organHit, m_RayLength)
                    ? organHit.distance : Vector3.Distance(origin, part.transform.position);
                if (!surface || distance < end)
                {
                    pointed = part; button = null; surface = false; end = distance;
                }
            }
            if (hover != button)
            {
                if (hover != null) hover.SetHover(false, pointer);
                hover = button;
                if (hover != null) { hover.SetHover(true, pointer); m_Input.Haptic(pointer == 1, 0.10f, 0.015f); }
            }
            bool hit = button != null || pointed != null;
            Color color = hit ? new Color(0.42f, 1f, 0.78f) : new Color(0.83f, 0.76f, 1f, 0.55f);
            if (line != null)
            {
                line.SetPosition(0, origin); line.SetPosition(1, origin + dir * end);
                line.startColor = color; line.endColor = color;
            }
            if (reticle != null)
            {
                reticle.gameObject.SetActive(hit || surface);
                reticle.position = origin + dir * Mathf.Max(0, end - 0.012f);
                float size = Mathf.Clamp(end * 0.009f, 0.008f, 0.025f);
                reticle.localScale = Vector3.one * size;
            }
            if (!h.TriggerDown || IsManipulating) return;
            if (button != null) { m_Input.Haptic(pointer == 1); button.Press(); }
            else if (pointed != null)
            {
                m_Input.Haptic(pointer == 1);
                m_Model.Select(pointed.Organ, pointed); OrganSelected?.Invoke(pointed.Organ, pointed);
            }
            // Empty menu surface consumes the click, preserving the current organ selection.
            else if (!surface) { m_Model.ClearSelection(); OrganSelected?.Invoke(null, null); }
        }

        /// <summary>What a ray points at: a menu button, else the nearest visible organ part.</summary>
        public bool Point(Ray ray, out VRButton button, out OrganView part, float maxDistance = 0f)
        {
            if (maxDistance <= 0f) maxDistance = m_RayLength;
            button = null; part = null;
            float end = maxDistance;
            bool surface = Physics.Raycast(ray, out var uiHit, maxDistance, 1 << 5, QueryTriggerInteraction.Collide);
            if (surface)
            {
                end = uiHit.distance;
                var target = uiHit.collider.GetComponent<VRButtonTarget>();
                if (target != null && target.Button != null && target.Button.Interactable) button = target.Button;
            }
            if (m_Model != null && m_Model.TryPick(ray, out var picked, maxDistance))
            {
                float distance = picked.Collider != null && picked.Collider.Raycast(ray, out var organHit, maxDistance)
                    ? organHit.distance : Vector3.Distance(ray.origin, picked.transform.position);
                if (!surface || distance < end) { part = picked; button = null; surface = false; }
            }
            return button != null || part != null || surface;
        }

        /// <summary>Click along a ray (webcam hand pinch): presses a button or selects an organ.</summary>
        public void Click(Ray ray)
        {
            bool surface = Point(ray, out var button, out var part);
            if (button != null) button.Press();
            else if (part != null) { m_Model.Select(part.Organ, part); OrganSelected?.Invoke(part.Organ, part); }
            else if (!surface) { m_Model.ClearSelection(); OrganSelected?.Invoke(null, null); }
        }

        void EnsureReticle(int pointer, LineRenderer line)
        {
            if (m_Reticles[pointer] != null || line == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = pointer == 0 ? "Left aim point" : "Right aim point";
            go.layer = 2; // Ignore Raycast
            go.transform.SetParent(transform, false);
            go.GetComponent<Collider>().enabled = false;
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = line.sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var color = new MaterialPropertyBlock();
            color.SetColor("_Color", new Color(0.42f, 1f, 0.78f));
            color.SetColor("_BaseColor", new Color(0.42f, 1f, 0.78f));
            renderer.SetPropertyBlock(color);
            go.SetActive(false);
            m_Reticles[pointer] = go.transform;
        }

        public void ReleaseGrab()
        {
            m_Grabbing = false; m_TwoHand = false;
            m_WaitForGripRelease = true;
        }

        void OnDisable()
        {
            if (m_HoverL != null) m_HoverL.SetHover(false, 0);
            if (m_HoverR != null) m_HoverR.SetHover(false, 1);
            m_HoverL = m_HoverR = null;
            m_Grabbing = m_TwoHand = false;
            if (m_LeftRay != null) m_LeftRay.enabled = false;
            if (m_RightRay != null) m_RightRay.enabled = false;
            foreach (var reticle in m_Reticles) if (reticle != null) reticle.gameObject.SetActive(false);
        }

        void HandleGrab(VRHandState l, VRHandState r)
        {
            bool lg = l.Tracked && l.Grip > 0.5f, rg = r.Tracked && r.Grip > 0.5f;
            if (m_WaitForGripRelease)
            {
                if (!lg && !rg) m_WaitForGripRelease = false;
                return;
            }
            // Begin a grab only over the anatomy; gripping while using a menu must not move it.
            if (!IsManipulating && !((lg && m_PointedL != null) || (rg && m_PointedR != null))) return;
            if (lg && rg)
            {
                var mid = (l.Pose.position + r.Pose.position) * 0.5f;
                float dist = Vector3.Distance(l.Pose.position, r.Pose.position);
                var d = r.Pose.position - l.Pose.position;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                if (!m_TwoHand)
                {
                    m_TwoHand = true; m_Grabbing = false;
                    m_StartDist = Mathf.Max(0.01f, dist); m_StartScale = m_ModelRoot.localScale.x;
                    m_StartYaw = yaw; m_StartModelYaw = m_ModelRoot.eulerAngles.y;
                    m_StartMid = mid; m_StartPos = m_ModelRoot.position;
                }
                float s = Mathf.Clamp(m_StartScale * dist / m_StartDist, m_ScaleLimits.x, m_ScaleLimits.y);
                m_ModelRoot.localScale = Vector3.one * s;
                m_ModelRoot.rotation = Quaternion.Euler(0f, m_StartModelYaw + Mathf.DeltaAngle(m_StartYaw, yaw), 0f);
                m_ModelRoot.position = m_StartPos + (mid - m_StartMid);
                return;
            }
            m_TwoHand = false;
            var hand = rg ? r : lg ? l : default;
            bool any = rg || lg;
            if (any && !m_Grabbing)
            {
                m_Grabbing = true; m_GrabRight = rg;
                var inv = Quaternion.Inverse(hand.Pose.rotation);
                m_GrabLocalPos = inv * (m_ModelRoot.position - hand.Pose.position);
                m_GrabLocalRot = inv * m_ModelRoot.rotation;
            }
            else if (any && m_Grabbing && m_GrabRight == rg)
            {
                m_ModelRoot.position = hand.Pose.position + hand.Pose.rotation * m_GrabLocalPos;
                // keep the model upright: only follow the hand's yaw
                var rot = hand.Pose.rotation * m_GrabLocalRot;
                m_ModelRoot.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            }
            else m_Grabbing = false;
        }
    }
}
