using System;
using Anatomia.AR;
using Anatomia.WebcamXR;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Anatomia.Desktop
{
    /// <summary>
    /// Keyboard shortcuts of the desktop modes (mouse gestures are handled by GestureInput):
    ///   Desktop 3D — arrows/WASD orbit, Q/E or PageUp/PageDown zoom, Shift+arrows pan,
    ///                1–6 views (front, back, left, right, top, bottom), F focus, R reset.
    ///   Webcam XR  — arrows/WASD move the model, Q/E rotate, +/- scale, PageUp/PageDown depth, R reset.
    ///   Both       — X explode, H hide selection, I isolate, L labels, Ctrl+F search, Esc back.
    /// Actions that change app state are raised as events so the screens stay in control.
    /// </summary>
    public class DesktopInputController : MonoBehaviour
    {
        [SerializeField] PreviewCameraController m_Preview;
        [SerializeField] WebcamAnatomyOverlay m_Overlay;
        [SerializeField] float m_OrbitSpeed = 90f;   // degrees per second
        [SerializeField] float m_MoveSpeed = 0.35f;  // fraction of the image per second (webcam)

        public enum Target { None, Orbit, Webcam }
        public Target Mode { get; set; } = Target.None;
        /// <summary>When false (e.g. a text field has focus) shortcuts are ignored.</summary>
        public Func<bool> CanUseKeyboard { get; set; } = () => true;

        public event Action<PreviewCameraController.ViewPreset> ViewRequested;
        public event Action FocusRequested, ResetRequested, ExplodeToggled, HideRequested, IsolateRequested, LabelsToggled, SearchRequested;

        public void Configure(PreviewCameraController preview, WebcamAnatomyOverlay overlay) { m_Preview = preview; m_Overlay = overlay; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || Mode == Target.None || (CanUseKeyboard != null && !CanUseKeyboard())) return;
            float dt = Time.unscaledDeltaTime;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
            var dir = Vector2.zero;
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) dir.x -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) dir.x += 1f;
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed) dir.y += 1f;
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed) dir.y -= 1f;

            if (Mode == Target.Orbit && m_Preview != null)
            {
                if (dir != Vector2.zero)
                {
                    if (shift) m_Preview.Pan(dir * 400f * dt);
                    else { m_Preview.Yaw(-dir.x * m_OrbitSpeed * dt); m_Preview.Pitch(dir.y * m_OrbitSpeed * dt); }
                }
                if (kb.qKey.isPressed || kb.pageUpKey.isPressed || kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) m_Preview.Zoom(1f + 1.5f * dt);
                if (kb.eKey.isPressed || kb.pageDownKey.isPressed || kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) m_Preview.Zoom(1f / (1f + 1.5f * dt));
                if (kb.digit1Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Front);
                if (kb.digit2Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Back);
                if (kb.digit3Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Left);
                if (kb.digit4Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Right);
                if (kb.digit5Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Top);
                if (kb.digit6Key.wasPressedThisFrame) ViewRequested?.Invoke(PreviewCameraController.ViewPreset.Bottom);
                if (kb.fKey.wasPressedThisFrame && !ctrl) FocusRequested?.Invoke();
            }
            else if (Mode == Target.Webcam && m_Overlay != null)
            {
                if (dir != Vector2.zero) m_Overlay.MoveNormalized(dir * m_MoveSpeed * dt);
                if (kb.qKey.isPressed) m_Overlay.RotateYaw(-m_OrbitSpeed * dt);
                if (kb.eKey.isPressed) m_Overlay.RotateYaw(m_OrbitSpeed * dt);
                if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) m_Overlay.ScaleBy(1f + 0.8f * dt);
                if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) m_Overlay.ScaleBy(1f / (1f + 0.8f * dt));
                if (kb.pageUpKey.isPressed) m_Overlay.MoveDepth(-0.8f * dt);
                if (kb.pageDownKey.isPressed) m_Overlay.MoveDepth(0.8f * dt);
            }

            if (kb.rKey.wasPressedThisFrame && !ctrl) ResetRequested?.Invoke();
            if (kb.xKey.wasPressedThisFrame) ExplodeToggled?.Invoke();
            if (kb.hKey.wasPressedThisFrame) HideRequested?.Invoke();
            if (kb.iKey.wasPressedThisFrame) IsolateRequested?.Invoke();
            if (kb.lKey.wasPressedThisFrame) LabelsToggled?.Invoke();
            if (kb.fKey.wasPressedThisFrame && ctrl) SearchRequested?.Invoke();
        }
    }
}
