using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.WebcamXR;
using UnityEngine;

namespace Anatomia.AR
{
    /// <summary>
    /// Routes gestures according to the view mode:
    ///   AR      — tap places the model (scanning) or picks an organ; drag moves; twist rotates; pinch scales.
    ///   Preview — tap picks an organ; drag orbits; pinch zooms; twist yaws; two-finger pan pans.
    ///   Webcam  — tap picks an organ; drag rotates the model; pinch scales; twist yaws; pan moves it over the image.
    /// Organ taps are published as OrganTappedEvent; screens decide what a tap means (select, answer...).
    /// </summary>
    public class InteractionController : MonoBehaviour
    {
        [SerializeField] GestureInput m_Gestures;
        [SerializeField] ARPlacementController m_Placement;
        [SerializeField] ARSessionController m_Session;
        [SerializeField] PreviewCameraController m_Preview;
        [SerializeField] AnatomyModel m_Model;
        [SerializeField] WebcamAnatomyOverlay m_Webcam;

        public ViewMode Mode { get; private set; } = ViewMode.None;
        public bool AllowPicking { get; set; } = true;
        public bool AllowManipulation { get; set; } = true;

        bool m_MovingModel;

        public void SetMode(ViewMode mode) => Mode = mode;

        public void SetModel(AnatomyModel model) => m_Model = model;
        public AnatomyModel Model => m_Model;

        void OnEnable()
        {
            if (m_Gestures == null) { Debug.LogError("[Anatomia] InteractionController needs a GestureInput.", this); return; }
            m_Gestures.Tap += OnTap;
            m_Gestures.DragStarted += OnDragStarted;
            m_Gestures.Drag += OnDrag;
            m_Gestures.DragEnded += OnDragEnded;
            m_Gestures.Pinch += OnPinch;
            m_Gestures.Twist += OnTwist;
            m_Gestures.TwoFingerPan += OnPan;
        }

        void OnDisable()
        {
            if (m_Gestures == null) return;
            m_Gestures.Tap -= OnTap;
            m_Gestures.DragStarted -= OnDragStarted;
            m_Gestures.Drag -= OnDrag;
            m_Gestures.DragEnded -= OnDragEnded;
            m_Gestures.Pinch -= OnPinch;
            m_Gestures.Twist -= OnTwist;
            m_Gestures.TwoFingerPan -= OnPan;
        }

        Camera ActiveCamera => Mode == ViewMode.AR ? (m_Session != null ? m_Session.ARCamera : null)
                                                   : (m_Preview != null ? m_Preview.Camera : null); // webcam mode uses the preview camera, fixed

        void OnTap(Vector2 pos)
        {
            if (Mode == ViewMode.None) return;
            if (Mode == ViewMode.AR && m_Placement != null && !m_Placement.IsPlaced)
            {
                m_Placement.TryPlace();
                return;
            }
            if (!AllowPicking || m_Model == null) return;
            var cam = ActiveCamera;
            if (cam == null) return;
            if (m_Model.TryPick(cam.ScreenPointToRay(pos), out var part))
                EventBus<OrganTappedEvent>.Publish(new OrganTappedEvent { Organ = part.Organ, Part = part });
            else
                EventBus<OrganTappedEvent>.Publish(new OrganTappedEvent { Organ = null, Part = null });
        }

        void OnDragStarted(Vector2 pos)
        {
            m_MovingModel = Mode == ViewMode.AR && AllowManipulation && m_Placement != null && m_Placement.IsPlaced;
            if (m_MovingModel) m_Placement.BeginMove();
        }

        void OnDrag(Vector2 pos, Vector2 delta)
        {
            if (!AllowManipulation) return;
            if (Mode == ViewMode.AR) { if (m_MovingModel) m_Placement.MoveTo(pos); }
            else if (Mode == ViewMode.Preview && m_Preview != null) m_Preview.Orbit(delta);
            else if (Mode == ViewMode.Webcam && m_Webcam != null) m_Webcam.Rotate(delta);
        }

        void OnDragEnded()
        {
            if (m_MovingModel && m_Placement != null) m_Placement.EndMove();
            m_MovingModel = false;
        }

        void OnPinch(float factor, Vector2 center)
        {
            if (!AllowManipulation) return;
            if (Mode == ViewMode.AR) m_Placement?.ScaleBy(factor);
            else if (Mode == ViewMode.Preview) m_Preview?.Zoom(factor);
            else if (Mode == ViewMode.Webcam) m_Webcam?.ScaleBy(factor);
        }

        void OnTwist(float degrees)
        {
            if (!AllowManipulation) return;
            if (Mode == ViewMode.AR) m_Placement?.RotateBy(-degrees);
            else if (Mode == ViewMode.Preview) m_Preview?.Yaw(-degrees);
            else if (Mode == ViewMode.Webcam) m_Webcam?.RotateYaw(-degrees);
        }

        void OnPan(Vector2 delta)
        {
            if (!AllowManipulation) return;
            if (Mode == ViewMode.Preview) m_Preview?.Pan(delta);
            else if (Mode == ViewMode.Webcam) m_Webcam?.MoveScreen(delta);
        }
    }
}
