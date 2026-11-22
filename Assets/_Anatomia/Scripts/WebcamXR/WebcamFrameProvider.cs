using UnityEngine;

namespace Anatomia.WebcamXR
{
    /// <summary>One CPU frame of the webcam, rows stored top-down (y = 0 is the top of the image).</summary>
    public class HandImage
    {
        public Color32[] Pixels;
        public int Width, Height;
        public float Timestamp;

        public HandImage(int w, int h) { Width = w; Height = h; Pixels = new Color32[w * h]; }
    }

    /// <summary>Source of CPU frames for computer-vision consumers (hand tracking).</summary>
    public interface IWebcamFrameSource
    {
        bool HasNewFrame { get; }
        int FrameWidth { get; }
        int FrameHeight { get; }
        /// <summary>Copies the latest frame (top-down rows). Returns false when no frame is available.</summary>
        bool TryGetFrame(HandImage target);
    }

    /// <summary>
    /// Exposes <see cref="WebcamManager"/> frames to vision code as top-down CPU images, at a capped
    /// rate, and handles the camera's rotation/flip metadata so consumers see an upright image.
    /// </summary>
    public class WebcamFrameProvider : MonoBehaviour, IWebcamFrameSource
    {
        [SerializeField] WebcamManager m_Webcam;
        [Tooltip("Maximum frames per second handed to vision code.")]
        [SerializeField] float m_MaxRate = 30f;

        Color32[] m_Raw;
        float m_LastGrab;
        int m_LastFrameCount = -1;
        // Several consumers (hands, body) may read during the same Unity frame: they share one grab.
        readonly HandImage m_Shared = new HandImage(1, 1);
        int m_SharedUnityFrame = -1;

        public WebcamManager Webcam => m_Webcam;
        public void Configure(WebcamManager webcam) => m_Webcam = webcam;

        public bool HasNewFrame => m_Webcam != null && m_Webcam.IsRunning && m_Webcam.HasFrame
                                   && (m_SharedUnityFrame == Time.frameCount
                                       || (m_Webcam.FrameCount != m_LastFrameCount
                                           && Time.realtimeSinceStartup - m_LastGrab >= 1f / Mathf.Max(1f, m_MaxRate)));
        public int FrameWidth => m_Webcam != null ? m_Webcam.Width : 0;
        public int FrameHeight => m_Webcam != null ? m_Webcam.Height : 0;

        public bool TryGetFrame(HandImage target)
        {
            if (m_Webcam == null || !m_Webcam.HasFrame || target == null) return false;
            if (m_SharedUnityFrame != Time.frameCount || m_Shared.Width != m_Webcam.Width || m_Shared.Height != m_Webcam.Height)
            {
                Grab(m_Shared);
                m_SharedUnityFrame = Time.frameCount;
            }
            if (target.Width != m_Shared.Width || target.Height != m_Shared.Height)
            {
                target.Width = m_Shared.Width; target.Height = m_Shared.Height; target.Pixels = new Color32[m_Shared.Width * m_Shared.Height];
            }
            System.Array.Copy(m_Shared.Pixels, target.Pixels, m_Shared.Pixels.Length);
            target.Timestamp = m_Shared.Timestamp;
            return true;
        }

        void Grab(HandImage target)
        {
            var tex = m_Webcam.Texture;
            int w = tex.width, h = tex.height;
            if (target.Width != w || target.Height != h) { target.Width = w; target.Height = h; target.Pixels = new Color32[w * h]; }
            if (m_Raw == null || m_Raw.Length != w * h) m_Raw = new Color32[w * h];
            tex.GetPixels32(m_Raw);
            bool vflip = m_Webcam.VerticallyMirrored;
            // WebCamTexture rows are bottom-up; convert to top-down (unless the camera already flips).
            for (int y = 0; y < h; y++)
            {
                int src = (vflip ? y : (h - 1 - y)) * w;
                System.Array.Copy(m_Raw, src, target.Pixels, y * w, w);
            }
            target.Timestamp = Time.realtimeSinceStartup;
            m_LastGrab = target.Timestamp;
            m_LastFrameCount = m_Webcam.FrameCount;
        }
    }
}
