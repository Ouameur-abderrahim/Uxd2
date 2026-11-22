using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Anatomy
{
    /// <summary>Educational and visual metadata for one anatomical structure (may span several meshes).</summary>
    [CreateAssetMenu(menuName = "Anatomia/Organ", fileName = "Organ_")]
    public class OrganData : ScriptableObject
    {
        [Tooltip("Stable identifier used for progress tracking and quiz targets. Never rename once shipped.")]
        public string id;
        public LocalizedText displayName;
        [Tooltip("Terminologia Anatomica (Latin) name.")]
        public string latinName;
        public AnatomySystemId system = AnatomySystemId.Respiratory;
        public AnatomyLayer layer;
        public Color color = Color.white;
        public LocalizedText description;
        public LocalizedText function;
        public LocalizedText funFact;
        [Tooltip("Shown while the breathing simulation runs.")]
        public LocalizedText breathingRole;
        [Tooltip("Extra search terms (synonyms, common names), space or comma separated, any language.")]
        public string keywords;
    }
}
