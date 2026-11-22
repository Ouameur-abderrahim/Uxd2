using System;
using System.Collections;
using Anatomia.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Anatomia.AR
{
    /// <summary>
    /// Owns the AR Foundation session: device support check, ARCore install prompt, enabling/disabling
    /// AR, plane visual visibility, and tracking loss / recovery notifications (TrackingStatusEvent).
    /// </summary>
    public class ARSessionController : MonoBehaviour
    {
        [SerializeField] ARSession m_Session;
        [SerializeField] XROrigin m_Origin;
        [SerializeField] ARPlaneManager m_PlaneManager;
        [SerializeField] ARRaycastManager m_RaycastManager;
        [SerializeField] ARAnchorManager m_AnchorManager;
        [SerializeField] float m_AvailabilityTimeout = 8f;

        public bool IsSupported { get; private set; }
        public bool HasCheckedSupport { get; private set; }
        public bool IsActive { get; private set; }
        public TrackingStatus Status { get; private set; } = TrackingStatus.Initializing;
        public Camera ARCamera => m_Origin != null ? m_Origin.Camera : null;
        public ARRaycastManager RaycastManager => m_RaycastManager;
        public ARPlaneManager PlaneManager => m_PlaneManager;
        public ARAnchorManager AnchorManager => m_AnchorManager;
        public int PlaneCount => m_PlaneManager != null ? m_PlaneManager.trackables.count : 0;

        bool m_PlaneVisualsVisible = true;

        public IEnumerator CheckSupport(Action<bool> onDone)
        {
            if (m_Session == null) { Finish(false, onDone); yield break; }

#if UNITY_EDITOR || UNITY_STANDALONE
            // The desktop preview mode is used in the Editor and standalone builds (no AR camera).
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.Unsupported)
            {
                Finish(false, onDone);
                yield break;
            }
#endif
            float start = Time.realtimeSinceStartup;
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
            {
                var check = ARSession.CheckAvailability();
                while (check.MoveNext())
                {
                    if (Time.realtimeSinceStartup - start > m_AvailabilityTimeout) break;
                    yield return check.Current;
                }
            }

            if (ARSession.state == ARSessionState.NeedsInstall)
            {
                // Prompts the user to install/update Google Play Services for AR.
                var install = ARSession.Install();
                while (install.MoveNext()) yield return install.Current;
            }

            Finish(ARSession.state >= ARSessionState.Ready, onDone);
        }

        void Finish(bool supported, Action<bool> onDone)
        {
            IsSupported = supported;
            HasCheckedSupport = true;
            if (!supported) Status = TrackingStatus.Unsupported;
            onDone?.Invoke(supported);
        }

        void OnEnable() => ARSession.stateChanged += OnStateChanged;
        void OnDisable() => ARSession.stateChanged -= OnStateChanged;

        public void SetActive(bool active)
        {
            if (active && !IsSupported) active = false;
            IsActive = active;
            if (m_Origin != null) m_Origin.gameObject.SetActive(active);
            if (m_Session != null) m_Session.enabled = active;
            if (m_PlaneManager != null) m_PlaneManager.enabled = active;
            if (active)
            {
                Status = TrackingStatus.Initializing;
                Publish(TrackingStatus.Initializing, "ar.status.initializing");
            }
        }

        /// <summary>Clears tracked planes and anchors (used by "restart scan").</summary>
        public void ResetSession()
        {
            if (m_Session != null && IsActive) m_Session.Reset();
        }

        public void SetPlaneVisualsVisible(bool visible)
        {
            m_PlaneVisualsVisible = visible;
            if (m_PlaneManager == null) return;
            foreach (var plane in m_PlaneManager.trackables) plane.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!IsActive || m_PlaneManager == null || m_PlaneVisualsVisible) return;
            // Newly detected planes must respect the current visibility.
            foreach (var plane in m_PlaneManager.trackables)
                if (plane.gameObject.activeSelf) plane.gameObject.SetActive(false);
        }

        void OnStateChanged(ARSessionStateChangedEventArgs args)
        {
            if (!IsActive) return;
            switch (args.state)
            {
                case ARSessionState.SessionTracking:
                    Publish(TrackingStatus.Tracking, null);
                    break;
                case ARSessionState.SessionInitializing:
                    // Initializing after having tracked = tracking was lost.
                    Publish(Status == TrackingStatus.Tracking || Status == TrackingStatus.Lost ? TrackingStatus.Lost : TrackingStatus.Initializing,
                        ReasonKey(ARSession.notTrackingReason));
                    break;
                case ARSessionState.Unsupported:
                    Publish(TrackingStatus.Unsupported, "ar.status.unsupported");
                    break;
            }
        }

        void LateUpdate()
        {
            if (!IsActive || ARSession.state != ARSessionState.SessionTracking) return;
            // Limited tracking is reported through notTrackingReason while the state stays "tracking".
            var reason = ARSession.notTrackingReason;
            if (reason != NotTrackingReason.None && Status == TrackingStatus.Tracking)
                Publish(TrackingStatus.Limited, ReasonKey(reason));
            else if (reason == NotTrackingReason.None && Status == TrackingStatus.Limited)
                Publish(TrackingStatus.Tracking, null);
        }

        void Publish(TrackingStatus status, string reasonKey)
        {
            Status = status;
            EventBus<TrackingStatusEvent>.Publish(new TrackingStatusEvent { Status = status, ReasonKey = reasonKey });
        }

        public static string ReasonKey(NotTrackingReason reason)
        {
            switch (reason)
            {
                case NotTrackingReason.InsufficientLight: return "ar.reason.light";
                case NotTrackingReason.ExcessiveMotion: return "ar.reason.motion";
                case NotTrackingReason.InsufficientFeatures: return "ar.reason.features";
                case NotTrackingReason.Relocalizing: return "ar.reason.relocalizing";
                case NotTrackingReason.CameraUnavailable: return "ar.reason.camera";
                case NotTrackingReason.Initializing: return "ar.status.initializing";
                default: return "ar.reason.generic";
            }
        }
    }
}
