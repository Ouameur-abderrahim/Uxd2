using System;
using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Simulation
{
    public enum AnimationEffect
    {
        /// <summary>A highlight front travels along the targets, in list order.</summary>
        HighlightWave,
        /// <summary>Small particles travel through the centres of the targets (schematic path).</summary>
        FlowAlongPath,
        /// <summary>Targets shrink (contract) during their active window, around their own centre.</summary>
        Pulse,
        /// <summary>Targets rotate around a joint pivot taken from the end of another structure.</summary>
        JointRotation,
        /// <summary>Targets shorten along their long axis and bulge (muscle contraction).</summary>
        Contract,
        /// <summary>Delegates to the breathing simulation of the model.</summary>
        Breathing
    }

    [Serializable]
    public class AnimationTrack
    {
        public AnimationEffect effect;
        [Tooltip("Targets: 'organId' (all parts) or 'organId:partKey'. Order matters for waves and paths.")]
        public List<string> targets = new List<string>();
        [Range(0f, 1f)] public float phase;
        [Range(0.01f, 1f)] public float duty = 1f;
        [Tooltip("Pulse: relative shrink. JointRotation: degrees. Contract: relative shortening. Flow: particle radius (m). Wave: max highlight.")]
        public float amount = 1f;
        public int count = 1;
        public Color color = Color.white;
        [Tooltip("JointRotation: structure whose end is the joint, e.g. 'humerus:L'.")]
        public string pivot;
        [Tooltip("JointRotation: 'bottom' or 'top' end of the pivot structure.")]
        public string pivotEnd = "bottom";
        public Vector3 axis = Vector3.right;
    }

    [Serializable]
    public class AnimationStep
    {
        [Range(0f, 1f)] public float time;
        public LocalizedText title;
        public LocalizedText text;
    }

    /// <summary>
    /// One educational animation (heartbeat, digestion...). Data only: played by <see cref="AnatomyAnimationPlayer"/>.
    /// Generated from Content/Animations/animations.json.
    /// </summary>
    [CreateAssetMenu(menuName = "Anatomia/Animation Module", fileName = "Anim_")]
    public class AnimationModuleData : ScriptableObject
    {
        public string id;
        public LocalizedText title;
        public LocalizedText description;
        public string icon = "play";
        [Tooltip("Seconds per cycle at speed ×1.")]
        public float cycleSeconds = 4f;
        public List<AnatomySystemId> systems = new List<AnatomySystemId>();
        [Tooltip("Extra organs shown on top of the systems (e.g. two muscles over the skeleton).")]
        public List<string> showOrgans = new List<string>();
        public string focusOrgan;
        public List<AnimationTrack> tracks = new List<AnimationTrack>();
        public List<AnimationStep> steps = new List<AnimationStep>();
        [Tooltip("Optional narration clip (none shipped yet).")]
        public AudioClip narration;

        public bool UsesBreathing => tracks.Exists(t => t.effect == AnimationEffect.Breathing);

        /// <summary>Index of the step active at <paramref name="t01"/> (last step whose time ≤ t).</summary>
        public int StepAt(float t01)
        {
            int idx = -1;
            for (int i = 0; i < steps.Count; i++) if (steps[i].time <= t01 + 1e-5f) idx = i;
            return idx < 0 && steps.Count > 0 ? 0 : idx;
        }
    }
}
