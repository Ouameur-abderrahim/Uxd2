using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Simulation
{
    /// <summary>
    /// Drives the respiratory animation: diaphragm descent, lung expansion, rib elevation and
    /// sternum displacement, all synchronised on one breathing cycle.
    /// Amplitudes (life size): diaphragm 1.5 cm (quiet) → 6 cm (deep), ribs 2.5° → 9°.
    /// </summary>
    public class BreathingSimulation : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] Transform m_Root;
        [SerializeField] MeshFilter m_SpineReference;
        [SerializeField] MeshFilter m_SternumReference;
        [SerializeField] List<BreathingDeformer> m_Deformers = new List<BreathingDeformer>();
        [SerializeField] RibCageMotion m_RibCage;

        [Header("Cycle")]
        [SerializeField, Range(6f, 30f)] float m_BreathsPerMinute = BreathingCycle.DefaultBreathsPerMinute;
        [SerializeField, Range(0.2f, 0.6f)] float m_InspiratoryFraction = BreathingCycle.DefaultInspiratoryFraction;

        [Header("Amplitudes (quiet → deep), metres / degrees")]
        [SerializeField] Vector2 m_DiaphragmDescent = new Vector2(0.015f, 0.06f);
        [SerializeField] Vector2 m_LungExpansion = new Vector2(0.006f, 0.02f);
        [SerializeField] Vector2 m_RibAngle = new Vector2(2.5f, 9f);
        [SerializeField] Vector2 m_SternumShift = new Vector2(0.004f, 0.015f);

        public const float MinSpeed = 0.25f, MaxSpeed = 2f;

        bool m_Ready;
        float m_Speed = 1f;
        float m_Depth;
        BreathingPhase m_Phase = BreathingPhase.Rest;

        public bool IsPlaying { get; private set; }
        public float Phase01 { get; private set; }
        public float Amount { get; private set; }
        public BreathingPhase Phase => m_Phase;
        public float Speed => m_Speed;
        public float Depth => m_Depth;
        public float BreathsPerMinute => m_BreathsPerMinute * m_Speed;
        public float CycleSeconds => BreathingCycle.CycleSeconds(m_BreathsPerMinute, m_Speed);
        public float InspiratoryFraction => m_InspiratoryFraction;

        public void Configure(Transform root, MeshFilter spine, MeshFilter sternum, List<BreathingDeformer> deformers, RibCageMotion ribCage)
        {
            m_Root = root; m_SpineReference = spine; m_SternumReference = sternum; m_Deformers = deformers; m_RibCage = ribCage;
        }

        void Start() => EnsureInit();

        public void EnsureInit()
        {
            if (m_Ready) return;
            if (m_Root == null) m_Root = transform;
            if (m_SpineReference == null || m_SternumReference == null)
            {
                Debug.LogError("[Anatomia] BreathingSimulation needs spine and sternum references.", this);
                return;
            }
            var frame = ThoraxFrame.Compute(CenterInRoot(m_SpineReference), CenterInRoot(m_SternumReference));

            // Lungs deform as whole organs: lobes of the same side share one region.
            // Other structures use their own bounds.
            var regions = new Dictionary<object, Bounds>();
            foreach (var d in m_Deformers)
            {
                if (d == null || !d.TryGetRootBounds(m_Root, out var b)) continue;
                var key = RegionKey(d);
                if (regions.TryGetValue(key, out var r)) { r.Encapsulate(b); regions[key] = r; }
                else regions[key] = b;
            }
            foreach (var d in m_Deformers)
            {
                if (d != null && regions.TryGetValue(RegionKey(d), out var region)) d.Init(m_Root, frame, region);
            }
            if (m_RibCage != null) m_RibCage.Init(m_Root, frame);
            m_Ready = true;
        }

        static object RegionKey(BreathingDeformer d) => d.Mode == DeformMode.Lung ? (object)d.Side : d;

        Vector3 CenterInRoot(MeshFilter mf)
        {
            var mesh = mf.sharedMesh;
            var local = mesh != null ? mesh.bounds.center : Vector3.zero;
            return m_Root.InverseTransformPoint(mf.transform.TransformPoint(local));
        }

        void Update()
        {
            if (!IsPlaying || !m_Ready) return;
            Phase01 = Mathf.Repeat(Phase01 + Time.deltaTime / CycleSeconds, 1f);
            UpdatePose();
        }

        void UpdatePose()
        {
            Amount = BreathingCycle.Amount(Phase01, m_InspiratoryFraction);
            ApplyPose(Amount);
            var phase = BreathingCycle.Phase(Phase01, m_InspiratoryFraction);
            if (phase != m_Phase) SetPhase(phase);
        }

        void ApplyPose(float a)
        {
            float descent = Mathf.Lerp(m_DiaphragmDescent.x, m_DiaphragmDescent.y, m_Depth) * a;
            float expansion = Mathf.Lerp(m_LungExpansion.x, m_LungExpansion.y, m_Depth) * a;
            foreach (var d in m_Deformers) if (d != null) d.Apply(descent, expansion);
            if (m_RibCage != null)
                m_RibCage.Apply(Mathf.Lerp(m_RibAngle.x, m_RibAngle.y, m_Depth) * a, Mathf.Lerp(m_SternumShift.x, m_SternumShift.y, m_Depth) * a);
        }

        void SetPhase(BreathingPhase phase)
        {
            m_Phase = phase;
            EventBus<BreathingPhaseEvent>.Publish(new BreathingPhaseEvent { Phase = phase });
        }

        public void Play() { EnsureInit(); IsPlaying = true; if (m_Phase == BreathingPhase.Rest) UpdatePose(); }
        public void Pause() => IsPlaying = false;
        public void TogglePlay() { if (IsPlaying) Pause(); else Play(); }

        /// <summary>Stops and returns every structure to its rest (end-expiration) pose.</summary>
        public void ResetCycle()
        {
            IsPlaying = false;
            Phase01 = 0f;
            Amount = 0f;
            if (m_Ready) ApplyPose(0f);
            SetPhase(BreathingPhase.Rest);
        }

        /// <summary>Jumps to a cycle phase in [0,1) and applies the pose (paused scrubbing, tests).</summary>
        public void Scrub(float phase01)
        {
            EnsureInit();
            Phase01 = Mathf.Repeat(phase01, 1f);
            if (m_Ready) UpdatePose();
        }

        public void SetSpeed(float speed) => m_Speed = Mathf.Clamp(speed, MinSpeed, MaxSpeed);

        /// <summary>0 = quiet breathing, 1 = deep (forced) breathing.</summary>
        public void SetDepth(float depth)
        {
            m_Depth = Mathf.Clamp01(depth);
            if (m_Ready && !IsPlaying) ApplyPose(Amount);
        }
    }
}
