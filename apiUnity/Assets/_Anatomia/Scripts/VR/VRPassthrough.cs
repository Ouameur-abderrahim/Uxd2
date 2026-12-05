using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.NativeTypes;

namespace Anatomia.VR
{
    /// <summary>
    /// Asks the OpenXR runtime to blend the rendered image with the real world (alpha blending),
    /// which headsets with video passthrough may honour. Not registered as a project feature: it only
    /// exposes the protected static OpenXR call. Runtimes without alpha-blend support ignore it
    /// (Meta Quest standalone passthrough needs the Meta OpenXR package, not configured here).
    /// </summary>
    public abstract class VRPassthrough : OpenXRFeature
    {
        public static bool TrySetRealWorld(bool on)
        {
            try
            {
                SetEnvironmentBlendMode(on ? XrEnvironmentBlendMode.AlphaBlend : XrEnvironmentBlendMode.Opaque);
                return true;
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[Anatomia] VR passthrough request failed: " + e.Message);
                return false;
            }
        }
    }
}
