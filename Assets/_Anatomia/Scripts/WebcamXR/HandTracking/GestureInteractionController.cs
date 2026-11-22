using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// Applies recognised hand gestures to the app: pinch selects the organ under the cursor
    /// (same OrganTappedEvent as a tap or a click), a fist moves the model, two fists scale and
    /// rotate it. Hand input is additive: mouse and keyboard keep working.
    /// </summary>
    public class GestureInteractionController : MonoBehaviour
    {
        [SerializeField] GestureRecognitionManager m_Gestures;
        [SerializeField] WebcamAnatomyOverlay m_Overlay;
        [SerializeField] Camera m_Camera;
        [SerializeField] float m_RotateGain = 1.5f;

        System.Func<AnatomyModel> m_ModelGetter;

        public bool AllowPicking { get; set; } = true;

        public void Configure(GestureRecognitionManager gestures, WebcamAnatomyOverlay overlay, Camera cam)
        {
            m_Gestures = gestures; m_Overlay = overlay; m_Camera = cam;
        }

        public void SetModelGetter(System.Func<AnatomyModel> getter) => m_ModelGetter = getter;

        void OnEnable()
        {
            if (m_Gestures == null) return;
            m_Gestures.Select += OnSelect;
            m_Gestures.GrabMoved += OnGrabMoved;
            m_Gestures.TwoHandScale += OnScale;
            m_Gestures.TwoHandRotate += OnRotate;
        }

        void OnDisable()
        {
            if (m_Gestures == null) return;
            m_Gestures.Select -= OnSelect;
            m_Gestures.GrabMoved -= OnGrabMoved;
            m_Gestures.TwoHandScale -= OnScale;
            m_Gestures.TwoHandRotate -= OnRotate;
        }

        void OnSelect(Vector2 viewport)
        {
            var model = m_ModelGetter?.Invoke();
            if (!AllowPicking || model == null || m_Camera == null) return;
            var ray = m_Camera.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            if (model.TryPick(ray, out var part))
                EventBus<OrganTappedEvent>.Publish(new OrganTappedEvent { Organ = part.Organ, Part = part });
        }

        void OnGrabMoved(Vector2 delta) => m_Overlay?.MoveNormalized(delta);
        void OnScale(float factor) => m_Overlay?.ScaleBy(factor);
        void OnRotate(float degrees) => m_Overlay?.RotateYaw(-degrees * m_RotateGain);
    }
}
