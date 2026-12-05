using UnityEngine;

namespace Anatomia.Core
{
    public struct ModeAvailability
    {
        public bool Available;
        /// <summary>UI string key explaining why the mode is unavailable (or a note when available).</summary>
        public string ReasonKey;
        /// <summary>True when the mode only runs as a clearly labelled simulation on this machine.</summary>
        public bool SimulationOnly;
    }

    /// <summary>
    /// Knows which experience modes the current platform supports and remembers the chosen one.
    /// Mobile AR needs ARCore/ARKit; Webcam XR needs a desktop with a camera; Headset VR needs a
    /// desktop OpenXR runtime (otherwise a labelled desktop simulation is offered).
    /// </summary>
    public class ExperienceModeManager : MonoBehaviour
    {
        public ExperienceMode Current { get; private set; } = ExperienceMode.Desktop3D;

        public static bool IsDesktopPlatform =>
            Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.OSXPlayer ||
            Application.platform == RuntimePlatform.LinuxPlayer || Application.isEditor;

        public static bool IsWindows =>
            Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        public ModeAvailability Check(ExperienceMode mode, bool arSupported, int webcamCount)
            => Evaluate(mode, Application.isMobilePlatform, IsDesktopPlatform, IsWindows, arSupported, webcamCount);

        /// <summary>Pure decision table (unit tested).</summary>
        public static ModeAvailability Evaluate(ExperienceMode mode, bool mobile, bool desktop, bool windows, bool arSupported, int webcamCount)
        {
            switch (mode)
            {
                case ExperienceMode.MobileAR:
                    if (!mobile) return new ModeAvailability { Available = false, ReasonKey = "mode.reason.mobile_only" };
                    return arSupported ? new ModeAvailability { Available = true, ReasonKey = "mode.ar.ok" }
                                       : new ModeAvailability { Available = false, ReasonKey = "mode.reason.ar_unsupported" };
                case ExperienceMode.Desktop3D:
                    return new ModeAvailability { Available = true, ReasonKey = mobile ? "mode.desktop.on_mobile" : "mode.desktop.ok" };
                case ExperienceMode.WebcamXR:
                    if (!desktop) return new ModeAvailability { Available = false, ReasonKey = "mode.reason.desktop_only" };
                    return webcamCount > 0 ? new ModeAvailability { Available = true, ReasonKey = "mode.webcam.ok" }
                                           : new ModeAvailability { Available = false, ReasonKey = "mode.reason.no_webcam" };
                case ExperienceMode.HeadsetVR:
                    if (!desktop) return new ModeAvailability { Available = false, ReasonKey = "mode.reason.desktop_only" };
                    // OpenXR desktop runtimes exist on Windows (and Linux); macOS has none.
                    return windows ? new ModeAvailability { Available = true, ReasonKey = "mode.vr.ok" }
                                   : new ModeAvailability { Available = true, SimulationOnly = true, ReasonKey = "mode.vr.simulation" };
            }
            return default;
        }

        public void SetMode(ExperienceMode mode)
        {
            Current = mode;
            EventBus<ExperienceModeChangedEvent>.Publish(new ExperienceModeChangedEvent { Mode = mode });
        }
    }
}
