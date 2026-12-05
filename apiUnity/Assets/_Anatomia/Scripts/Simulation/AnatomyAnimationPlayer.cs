using System;
using System.Collections.Generic;
using Anatomia.Anatomy;
using UnityEngine;

namespace Anatomia.Simulation
{
    /// <summary>
    /// Plays <see cref="AnimationModuleData"/> on an <see cref="AnatomyModel"/>: highlight waves,
    /// schematic flows, pulses, joint rotations, muscle contraction and (delegated) breathing.
    /// Every transform it changes is restored on Stop. Highlights go through the model's animation
    /// overlay, so selection/visibility state is never touched.
    /// </summary>
    public class AnatomyAnimationPlayer : MonoBehaviour
    {
        [SerializeField] AnatomyModel m_Model;
        [Tooltip("Optional: breathing rig of the same model (used by Breathing tracks).")]
        [SerializeField] BreathingSimulation m_Breathing;
        [SerializeField] Material m_ParticleMaterial;

        public const float MinSpeed = 0.25f, MaxSpeed = 2f;

        struct Rest { public Vector3 pos; public Quaternion rot; public Vector3 scale; }

        class TrackState
        {
            public AnimationTrack track;
            public List<List<OrganView>> groups = new List<List<OrganView>>(); // one group per target
            public Vector3[] pathLocal;           // flow: waypoints in model space
            public List<Transform> particles = new List<Transform>();
            public Vector3 pivotLocal;            // joint: pivot in model space
            public int contractAxis = 1;
        }

        readonly List<TrackState> m_Tracks = new List<TrackState>();
        readonly Dictionary<OrganView, Rest> m_Rest = new Dictionary<OrganView, Rest>();
        readonly Dictionary<OrganView, (float h, Color c)> m_FrameHighlight = new Dictionary<OrganView, (float, Color)>();
        readonly List<Material> m_Materials = new List<Material>();
        float m_Time;
        int m_Step = -1;

        public AnatomyModel Model => m_Model;
        public AnimationModuleData Current { get; private set; }
        public bool IsPlaying { get; private set; }
        public float Speed { get; private set; } = 1f;
        /// <summary>Position in the current cycle, 0..1.</summary>
        public float Time01 => Current != null && Current.UsesBreathing && m_Breathing != null ? m_Breathing.Phase01 : Mathf.Repeat(m_Time, 1f);
        public int StepIndex => m_Step;
        public bool HasBreathing => m_Breathing != null;

        public event Action<int> StepChanged;

        public void Configure(AnatomyModel model, BreathingSimulation breathing, Material particleMaterial)
        {
            m_Model = model; m_Breathing = breathing; m_ParticleMaterial = particleMaterial;
        }

        public bool CanPlay(AnimationModuleData module)
        {
            if (module == null || m_Model == null) return false;
            if (module.UsesBreathing && m_Breathing == null) return false;
            return true;
        }

        public void Play(AnimationModuleData module)
        {
            Stop();
            if (!CanPlay(module)) return;
            Current = module;
            m_Model.SetExplode(0f);
            foreach (var track in module.tracks) m_Tracks.Add(BuildTrack(track));
            m_Time = 0f;
            m_Step = -1;
            IsPlaying = true;
            if (module.UsesBreathing)
            {
                m_Breathing.EnsureInit();
                float depth = 0.6f;
                foreach (var t in module.tracks) if (t.effect == AnimationEffect.Breathing) depth = t.amount;
                m_Breathing.SetDepth(depth);
                m_Breathing.SetSpeed(Speed);
                m_Breathing.Play();
            }
            Evaluate(0f);
        }

        public void Pause()
        {
            IsPlaying = false;
            if (Current != null && Current.UsesBreathing) m_Breathing.Pause();
        }

        public void Resume()
        {
            if (Current == null) return;
            IsPlaying = true;
            if (Current.UsesBreathing) m_Breathing.Play();
        }

        public void Restart()
        {
            if (Current == null) return;
            m_Time = 0f;
            if (Current.UsesBreathing) { m_Breathing.ResetCycle(); m_Breathing.Play(); }
            IsPlaying = true;
            Evaluate(0f);
        }

        public void SetSpeed(float speed)
        {
            Speed = Mathf.Clamp(speed, MinSpeed, MaxSpeed);
            if (Current != null && Current.UsesBreathing) m_Breathing.SetSpeed(Speed);
        }

        /// <summary>Jumps to a position of the cycle (pauses).</summary>
        public void Scrub(float t01)
        {
            if (Current == null) return;
            Pause();
            m_Time = Mathf.Clamp01(t01);
            if (Current.UsesBreathing) m_Breathing.Scrub(m_Time);
            Evaluate(m_Time);
        }

        public void Stop()
        {
            if (Current != null && Current.UsesBreathing && m_Breathing != null) m_Breathing.ResetCycle();
            foreach (var kv in m_Rest)
            {
                if (kv.Key == null) continue;
                var t = kv.Key.transform;
                t.localPosition = kv.Value.pos; t.localRotation = kv.Value.rot; t.localScale = kv.Value.scale;
            }
            m_Rest.Clear();
            foreach (var ts in m_Tracks)
                foreach (var p in ts.particles) if (p != null) DestroySafe(p.gameObject);
            m_Tracks.Clear();
            foreach (var m in m_Materials) DestroySafe(m);
            m_Materials.Clear();
            if (m_Model != null) m_Model.ClearAnimationHighlights();
            Current = null;
            IsPlaying = false;
            m_Step = -1;
        }

        static void DestroySafe(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void OnDisable() => Stop();

        // ------------------------------------------------------------------ setup
        List<OrganView> Resolve(string target)
        {
            var list = new List<OrganView>();
            if (string.IsNullOrEmpty(target)) return list;
            string organ = target, part = null;
            int colon = target.IndexOf(':');
            if (colon >= 0) { organ = target.Substring(0, colon); part = target.Substring(colon + 1); }
            foreach (var p in m_Model.Parts)
            {
                if (p == null || p.Organ == null || p.Organ.id != organ) continue;
                if (part != null && p.PartKey != part) continue;
                list.Add(p);
            }
            return list;
        }

        Vector3 CenterLocal(List<OrganView> parts)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var p in parts)
            {
                if (p.Renderer == null) continue;
                if (!any) { b = p.WorldBounds; any = true; } else b.Encapsulate(p.WorldBounds);
            }
            return m_Model.transform.InverseTransformPoint(any ? b.center : m_Model.transform.position);
        }

        void CaptureRest(OrganView p)
        {
            if (p == null || m_Rest.ContainsKey(p)) return;
            var t = p.transform;
            m_Rest[p] = new Rest { pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
        }

        TrackState BuildTrack(AnimationTrack track)
        {
            var ts = new TrackState { track = track };
            foreach (var target in track.targets) ts.groups.Add(Resolve(target));
            switch (track.effect)
            {
                case AnimationEffect.FlowAlongPath:
                    ts.pathLocal = new Vector3[ts.groups.Count];
                    for (int i = 0; i < ts.groups.Count; i++) ts.pathLocal[i] = CenterLocal(ts.groups[i]);
                    var mat = m_ParticleMaterial != null ? new Material(m_ParticleMaterial) : null;
                    if (mat != null) { mat.SetColor("_BaseColor", track.color); m_Materials.Add(mat); }
                    for (int k = 0; k < Mathf.Max(1, track.count); k++)
                    {
                        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        go.name = "AnimParticle";
                        DestroySafe(go.GetComponent<Collider>());
                        go.transform.SetParent(m_Model.transform, false);
                        go.transform.localScale = Vector3.one * Mathf.Max(0.002f, track.amount * 2f);
                        var r = go.GetComponent<MeshRenderer>();
                        if (mat != null) r.sharedMaterial = mat;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        go.SetActive(false);
                        ts.particles.Add(go.transform);
                    }
                    break;
                case AnimationEffect.JointRotation:
                {
                    var pivotParts = Resolve(track.pivot);
                    var b = new Bounds(); bool any = false;
                    foreach (var p in pivotParts)
                    {
                        // bounds in model space (the model may be rotated/scaled in AR or webcam mode)
                        var wb = p.WorldBounds;
                        var c = m_Model.transform.InverseTransformPoint(wb.center);
                        var e = m_Model.transform.InverseTransformVector(wb.extents);
                        var lb = new Bounds(c, new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) * 2f);
                        if (!any) { b = lb; any = true; } else b.Encapsulate(lb);
                    }
                    bool top = track.pivotEnd == "top";
                    ts.pivotLocal = any ? new Vector3(b.center.x, top ? b.max.y : b.min.y, b.center.z) : Vector3.zero;
                    foreach (var g in ts.groups) foreach (var p in g) CaptureRest(p);
                    break;
                }
                case AnimationEffect.Pulse:
                case AnimationEffect.Contract:
                    foreach (var g in ts.groups) foreach (var p in g)
                    {
                        CaptureRest(p);
                        if (track.effect == AnimationEffect.Contract)
                        {
                            var up = p.transform.InverseTransformDirection(m_Model.transform.up);
                            ts.contractAxis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
                        }
                    }
                    break;
            }
            return ts;
        }

        // ------------------------------------------------------------------ runtime
        void Update()
        {
            if (Current == null || !IsPlaying) return;
            if (!Current.UsesBreathing)
                m_Time += Time.deltaTime * Speed / Mathf.Max(0.05f, Current.cycleSeconds);
            Evaluate(Time01);
        }

        void AddHighlight(OrganView p, float h, Color c)
        {
            if (p == null || h <= 0.001f) return;
            if (m_FrameHighlight.TryGetValue(p, out var cur) && cur.h >= h) return;
            m_FrameHighlight[p] = (h, c);
        }

        void Evaluate(float t01)
        {
            if (Current == null || m_Model == null) return;
            m_FrameHighlight.Clear();
            // Reset transforms touched by several tracks before composing them.
            foreach (var kv in m_Rest)
            {
                var t = kv.Key.transform;
                t.localPosition = kv.Value.pos; t.localRotation = kv.Value.rot; t.localScale = kv.Value.scale;
            }
            var root = m_Model.transform;
            foreach (var ts in m_Tracks)
            {
                var tr = ts.track;
                float u = AnimationMath.Window(t01, tr.phase, tr.duty);
                float env = AnimationMath.Envelope(u, tr.duty);
                switch (tr.effect)
                {
                    case AnimationEffect.HighlightWave:
                        for (int i = 0; i < ts.groups.Count; i++)
                        {
                            float h = tr.amount * AnimationMath.Wave(u, i, ts.groups.Count);
                            foreach (var p in ts.groups[i]) AddHighlight(p, h, tr.color);
                        }
                        break;
                    case AnimationEffect.Pulse:
                        foreach (var g in ts.groups) foreach (var p in g)
                        {
                            p.transform.localScale = m_Rest[p].scale * (1f - tr.amount * env);
                            AddHighlight(p, env * 0.65f, tr.color);
                        }
                        break;
                    case AnimationEffect.Contract:
                        foreach (var g in ts.groups) foreach (var p in g)
                        {
                            var s = m_Rest[p].scale;
                            float shorten = 1f - tr.amount * env, bulge = 1f + tr.amount * 0.6f * env;
                            var k = new Vector3(bulge, bulge, bulge);
                            k[ts.contractAxis] = shorten;
                            p.transform.localScale = Vector3.Scale(s, k);
                            AddHighlight(p, env * 0.7f, tr.color);
                        }
                        break;
                    case AnimationEffect.JointRotation:
                    {
                        var rot = Quaternion.AngleAxis(tr.amount * env, tr.axis.sqrMagnitude > 0f ? tr.axis.normalized : Vector3.right);
                        foreach (var g in ts.groups) foreach (var p in g)
                        {
                            var t = p.transform;
                            var rest = m_Rest[p];
                            var parent = t.parent != null ? t.parent : root;
                            // rest pose in model space
                            var posM = root.InverseTransformPoint(parent.TransformPoint(rest.pos));
                            var rotM = Quaternion.Inverse(root.rotation) * (parent.rotation * rest.rot);
                            var newPosM = ts.pivotLocal + rot * (posM - ts.pivotLocal);
                            t.position = root.TransformPoint(newPosM);
                            t.rotation = root.rotation * (rot * rotM);
                        }
                        break;
                    }
                    case AnimationEffect.FlowAlongPath:
                        for (int k = 0; k < ts.particles.Count; k++)
                        {
                            float p = AnimationMath.ParticleParam(u, k, ts.particles.Count);
                            var pt = ts.particles[k];
                            if (pt == null) continue;
                            bool visible = p >= 0f;
                            if (pt.gameObject.activeSelf != visible) pt.gameObject.SetActive(visible);
                            if (visible) pt.localPosition = AnimationMath.AlongPolyline(ts.pathLocal, p);
                        }
                        break;
                    case AnimationEffect.Breathing:
                        break;
                }
            }
            // Apply this frame's highlights (and clear the ones no longer active).
            foreach (var p in m_Model.Parts)
            {
                if (p == null) continue;
                if (m_FrameHighlight.TryGetValue(p, out var hc)) m_Model.SetAnimationHighlight(p, hc.h, hc.c);
                else m_Model.SetAnimationHighlight(p, 0f, Color.white);
            }
            int step = Current.StepAt(t01);
            if (step != m_Step) { m_Step = step; StepChanged?.Invoke(step); }
        }
    }
}
