using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Anatomia.AR
{
    /// <summary>
    /// Horizontal-plane placement with a reticle, then direct manipulation of the placed model:
    /// one-finger drag = move on the surface, twist = rotate around the vertical axis, pinch = scale.
    /// The model is attached to an ARAnchor for stability and re-anchored after each move.
    /// </summary>
    public class ARPlacementController : MonoBehaviour
    {
        public enum State { Idle, Scanning, Placed }

        [SerializeField] ARSessionController m_Session;
        [SerializeField] Transform m_ModelAnchor;
        [SerializeField] PlacementReticle m_Reticle;
        [SerializeField, Range(0.05f, 1f)] float m_MinScale = 0.25f;
        [SerializeField, Range(1f, 5f)] float m_MaxScale = 3f;
        [Tooltip("Initial scale. 1 = life size (the thorax is ~42 cm tall).")]
        [SerializeField] float m_DefaultScale = 1f;

        static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();

        State m_State = State.Idle;
        bool m_HasPose;
        Pose m_ReticlePose;
        Pose m_PlacedPose;
        ARAnchor m_Anchor;
        bool m_CanPlacePublished;

        public State CurrentState => m_State;
        public bool IsPlaced => m_State == State.Placed;
        public bool CanPlace => m_State == State.Scanning && m_HasPose;
        public float MinScale => m_MinScale;
        public float MaxScale => m_MaxScale;

        Camera Cam => m_Session != null ? m_Session.ARCamera : null;

        public void BeginScanning()
        {
            Detach();
            m_State = State.Scanning;
            m_HasPose = false;
            if (m_ModelAnchor != null) m_ModelAnchor.gameObject.SetActive(false);
            if (m_Reticle != null) m_Reticle.gameObject.SetActive(false);
            if (m_Session != null) m_Session.SetPlaneVisualsVisible(true);
            PublishCanPlace(false, true);
        }

        public void Stop()
        {
            Detach();
            m_State = State.Idle;
            if (m_Reticle != null) m_Reticle.gameObject.SetActive(false);
        }

        void Update()
        {
            if (m_State != State.Scanning) return;
            var cam = Cam;
            if (cam == null || m_Session.RaycastManager == null) return;

            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            m_HasPose = TryRaycastHorizontal(center, out var pose);
            if (m_HasPose)
            {
                // Reticle faces the user.
                var toCam = Vector3.ProjectOnPlane(cam.transform.position - pose.position, Vector3.up);
                var rot = toCam.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toCam.normalized, Vector3.up) : pose.rotation;
                m_ReticlePose = new Pose(pose.position, rot);
                if (m_Reticle != null)
                {
                    m_Reticle.gameObject.SetActive(true);
                    m_Reticle.transform.SetPositionAndRotation(m_ReticlePose.position, m_ReticlePose.rotation);
                }
            }
            else if (m_Reticle != null) m_Reticle.gameObject.SetActive(false);
            PublishCanPlace(m_HasPose, false);
        }

        void PublishCanPlace(bool can, bool force)
        {
            if (!force && can == m_CanPlacePublished) return;
            m_CanPlacePublished = can;
            EventBus<PlacementAvailabilityEvent>.Publish(new PlacementAvailabilityEvent { CanPlace = can });
        }

        bool TryRaycastHorizontal(Vector2 screenPos, out Pose pose)
        {
            pose = default;
            var rm = m_Session.RaycastManager;
            if (rm == null || !rm.Raycast(screenPos, s_Hits, TrackableType.PlaneWithinPolygon)) return false;
            foreach (var hit in s_Hits)
            {
                if (hit.trackable is ARPlane plane && plane.alignment != PlaneAlignment.HorizontalUp) continue;
                pose = hit.pose;
                return true;
            }
            return false;
        }

        /// <summary>Places the model at the reticle (facing the user). Returns false if no surface is targeted.</summary>
        public bool TryPlace()
        {
            if (!CanPlace || m_ModelAnchor == null) return false;
            m_PlacedPose = m_ReticlePose;
            m_ModelAnchor.SetPositionAndRotation(m_PlacedPose.position, m_PlacedPose.rotation);
            m_ModelAnchor.localScale = Vector3.one * m_DefaultScale;
            m_ModelAnchor.gameObject.SetActive(true);
            m_State = State.Placed;
            if (m_Reticle != null) m_Reticle.gameObject.SetActive(false);
            m_Session.SetPlaneVisualsVisible(false);
            Attach();
            PublishCanPlace(false, true);
            EventBus<ModelPlacedEvent>.Publish(new ModelPlacedEvent { Pose = m_PlacedPose });
            return true;
        }

        // ---------------- Manipulation ----------------

        public void BeginMove() => Detach();
        public void EndMove() => Attach();

        /// <summary>Moves the model under the finger, on the detected surface or on its current horizontal plane.</summary>
        public void MoveTo(Vector2 screenPos)
        {
            if (!IsPlaced || Cam == null) return;
            if (m_Anchor != null) Detach();
            if (TryRaycastHorizontal(screenPos, out var pose))
            {
                m_ModelAnchor.position = pose.position;
                return;
            }
            var ray = Cam.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, m_ModelAnchor.position);
            if (plane.Raycast(ray, out float enter) && enter < 20f) m_ModelAnchor.position = ray.GetPoint(enter);
        }

        public void RotateBy(float degrees)
        {
            if (!IsPlaced) return;
            m_ModelAnchor.Rotate(Vector3.up, degrees, Space.World);
        }

        public void ScaleBy(float factor)
        {
            if (!IsPlaced) return;
            float s = Mathf.Clamp(m_ModelAnchor.localScale.x * factor, m_MinScale, m_MaxScale);
            m_ModelAnchor.localScale = Vector3.one * s;
        }

        /// <summary>Scale limits for the current model (life-size thorax vs. full-body atlas).</summary>
        public void SetScaleRange(float defaultScale, float min, float max)
        {
            m_MinScale = Mathf.Max(0.01f, min);
            m_MaxScale = Mathf.Max(m_MinScale, max);
            m_DefaultScale = Mathf.Clamp(defaultScale, m_MinScale, m_MaxScale);
        }

        public float DefaultScale => m_DefaultScale;

        public float CurrentScale => m_ModelAnchor != null ? m_ModelAnchor.localScale.x : 1f;

        /// <summary>Back to the original placement pose, facing the user, life size.</summary>
        public void ResetTransform()
        {
            if (!IsPlaced) return;
            Detach();
            var cam = Cam;
            var rot = m_PlacedPose.rotation;
            if (cam != null)
            {
                var toCam = Vector3.ProjectOnPlane(cam.transform.position - m_PlacedPose.position, Vector3.up);
                if (toCam.sqrMagnitude > 1e-4f) rot = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }
            m_ModelAnchor.SetPositionAndRotation(m_PlacedPose.position, rot);
            m_ModelAnchor.localScale = Vector3.one * m_DefaultScale;
            Attach();
        }

        // ---------------- Anchoring ----------------

        async void Attach()
        {
            var manager = m_Session != null ? m_Session.AnchorManager : null;
            if (manager == null || !manager.enabled || m_ModelAnchor == null) return;
            var pose = new Pose(m_ModelAnchor.position, m_ModelAnchor.rotation);
            var result = await manager.TryAddAnchorAsync(pose);
            if (!result.status.IsSuccess() || result.value == null) return;
            if (m_State != State.Placed || m_Anchor != null)
            {
                manager.TryRemoveAnchor(result.value);
                return;
            }
            m_Anchor = result.value;
            m_ModelAnchor.SetParent(m_Anchor.transform, true);
        }

        void Detach()
        {
            if (m_ModelAnchor != null && m_ModelAnchor.parent != null && m_Anchor != null && m_ModelAnchor.parent == m_Anchor.transform)
                m_ModelAnchor.SetParent(null, true);
            if (m_Anchor != null)
            {
                var manager = m_Session != null ? m_Session.AnchorManager : null;
                if (manager != null) manager.TryRemoveAnchor(m_Anchor);
                m_Anchor = null;
            }
        }
    }
}
