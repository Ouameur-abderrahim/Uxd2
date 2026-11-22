using System.Collections.Generic;

namespace Anatomia.WebcamXR.HandTracking
{
    public enum HandTrackingStatus { Unavailable, Idle, Loading, Running, NoCamera, Error }

    /// <summary>
    /// Hand landmark source. The app never depends on a concrete runtime: mouse and keyboard stay
    /// the default input, and any provider (Inference Engine BlazeHand, a native MediaPipe plugin,
    /// a simulator) can be plugged in behind this interface.
    /// </summary>
    public interface IHandTrackingProvider
    {
        HandTrackingStatus Status { get; }
        /// <summary>UI string key describing the status (e.g. why tracking is unavailable).</summary>
        string StatusKey { get; }
        bool IsRunning { get; }
        /// <summary>Hands found in the latest processed frame (may be empty).</summary>
        IReadOnlyList<HandData> Hands { get; }
        /// <summary>Incremented each time a new camera frame has been processed.</summary>
        int FrameId { get; }
        /// <summary>Average processing time per frame in milliseconds.</summary>
        float LastProcessMs { get; }
        bool StartTracking(IWebcamFrameSource source);
        void StopTracking();
    }
}
