using System;
using System.Collections;
using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.WebcamXR
{
    /// <summary>
    /// Desktop webcam acquisition with Unity's WebCamTexture (works on Windows and macOS without
    /// native plugins). Lists devices, asks for camera permission, starts/stops/switches cameras and
    /// detects disconnection (device vanished or no new frame for a few seconds).
    /// This is NOT AR Foundation: a plain webcam gives no depth, planes or camera pose.
    /// </summary>
    public class WebcamManager : MonoBehaviour
    {
        [SerializeField] int m_RequestedWidth = 1280;
        [SerializeField] int m_RequestedHeight = 720;
        [SerializeField] int m_RequestedFps = 30;
        [Tooltip("Seconds without a new frame before the camera is considered disconnected.")]
        [SerializeField] float m_StallTimeout = 3f;
        [SerializeField] float m_DevicePollInterval = 1.5f;

        WebCamTexture m_Texture;
        float m_LastFrameTime, m_NextPoll;
        readonly List<string> m_Devices = new List<string>();

        public WebcamState State { get; private set; } = WebcamState.Stopped;
        public IReadOnlyList<string> Devices => m_Devices;
        public int SelectedIndex { get; private set; }
        public string SelectedName => SelectedIndex >= 0 && SelectedIndex < m_Devices.Count ? m_Devices[SelectedIndex] : null;
        public WebCamTexture Texture => m_Texture;
        public bool IsRunning => State == WebcamState.Running && m_Texture != null && m_Texture.isPlaying;
        /// <summary>True when the texture holds a real frame (WebCamTexture reports 16×16 until the first frame).</summary>
        public bool HasFrame => m_Texture != null && m_Texture.width > 16;
        public int Width => m_Texture != null ? m_Texture.width : 0;
        public int Height => m_Texture != null ? m_Texture.height : 0;
        public int RotationAngle => m_Texture != null ? m_Texture.videoRotationAngle : 0;
        public bool VerticallyMirrored => m_Texture != null && m_Texture.videoVerticallyMirrored;
        /// <summary>Display the image mirrored (selfie view). Default for front-facing / desktop cameras.</summary>
        public bool Mirror { get; set; } = true;
        public int FrameCount { get; private set; }

        public event Action<WebcamState> StateChanged;
        public event Action DevicesChanged;

        void SetState(WebcamState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(s);
            EventBus<WebcamStateEvent>.Publish(new WebcamStateEvent { State = s, DeviceName = SelectedName });
        }

        public void RefreshDevices()
        {
            var before = string.Join("|", m_Devices);
            m_Devices.Clear();
            try
            {
                foreach (var d in WebCamTexture.devices) m_Devices.Add(d.name);
            }
            catch (Exception e) { Debug.LogWarning("[Anatomia] Webcam enumeration failed: " + e.Message); }
            if (SelectedIndex >= m_Devices.Count) SelectedIndex = 0;
            if (before != string.Join("|", m_Devices)) DevicesChanged?.Invoke();
        }

        public void Select(int index)
        {
            if (m_Devices.Count == 0) return;
            index = ((index % m_Devices.Count) + m_Devices.Count) % m_Devices.Count;
            bool wasRunning = State == WebcamState.Running || State == WebcamState.Starting;
            SelectedIndex = index;
            if (wasRunning) { StopCamera(); StartCamera(); }
        }

        public void SelectNext() => Select(SelectedIndex + 1);

        public void StartCamera()
        {
            if (State == WebcamState.Running || State == WebcamState.Starting || State == WebcamState.RequestingPermission) return;
            StartCoroutine(StartRoutine());
        }

        IEnumerator StartRoutine()
        {
            if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            {
                SetState(WebcamState.RequestingPermission);
                yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
                if (!Application.HasUserAuthorization(UserAuthorization.WebCam)) { SetState(WebcamState.PermissionDenied); yield break; }
            }
            RefreshDevices();
            if (m_Devices.Count == 0) { SetState(WebcamState.NoDevice); yield break; }
            SetState(WebcamState.Starting);
            try
            {
                m_Texture = new WebCamTexture(m_Devices[SelectedIndex], m_RequestedWidth, m_RequestedHeight, m_RequestedFps) { name = "Webcam" };
                m_Texture.Play();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Anatomia] Webcam start failed: " + e.Message);
                SetState(WebcamState.Error);
                yield break;
            }
            float t0 = Time.realtimeSinceStartup;
            while (m_Texture != null && !HasFrame && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            if (m_Texture == null) yield break; // stopped meanwhile
            if (!HasFrame || !m_Texture.isPlaying)
            {
                Debug.LogWarning("[Anatomia] Webcam produced no frame (in use by another app, or access denied by the OS).");
                StopCamera();
                SetState(WebcamState.Error);
                yield break;
            }
            m_LastFrameTime = Time.realtimeSinceStartup;
            FrameCount = 0;
            SetState(WebcamState.Running);
            Debug.Log($"[Anatomia] Webcam running: '{SelectedName}' {Width}x{Height}, rotation {RotationAngle}, vflip {VerticallyMirrored}");
        }

        public void StopCamera()
        {
            StopAllCoroutines();
            if (m_Texture != null)
            {
                if (m_Texture.isPlaying) m_Texture.Stop();
                Destroy(m_Texture);
                m_Texture = null;
            }
            SetState(WebcamState.Stopped);
        }

        void Update()
        {
            if (Time.realtimeSinceStartup >= m_NextPoll)
            {
                m_NextPoll = Time.realtimeSinceStartup + m_DevicePollInterval;
                if (State == WebcamState.Running || State == WebcamState.Stopped || State == WebcamState.NoDevice || State == WebcamState.Disconnected)
                    RefreshDevices();
                if (State == WebcamState.Running && SelectedName != null && !m_Devices.Contains(SelectedName)) { Disconnect(); return; }
            }
            if (State != WebcamState.Running || m_Texture == null) return;
            if (m_Texture.didUpdateThisFrame) { m_LastFrameTime = Time.realtimeSinceStartup; FrameCount++; }
            else if (Time.realtimeSinceStartup - m_LastFrameTime > m_StallTimeout) Disconnect();
        }

        void Disconnect()
        {
            Debug.LogWarning("[Anatomia] Webcam disconnected or stalled.");
            if (m_Texture != null) { if (m_Texture.isPlaying) m_Texture.Stop(); Destroy(m_Texture); m_Texture = null; }
            SetState(WebcamState.Disconnected);
        }

        void OnDisable()
        {
            if (m_Texture != null) { if (m_Texture.isPlaying) m_Texture.Stop(); Destroy(m_Texture); m_Texture = null; }
            State = WebcamState.Stopped;
        }
    }
}
