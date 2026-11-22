using System;
using System.Collections.Generic;
using Anatomia.Core;
using Anatomia.Education;
using UnityEngine;

namespace Anatomia.Anatomy
{
    [Serializable]
    public class LearningCard
    {
        public LocalizedText title;
        public LocalizedText body;
        [Tooltip("Organ highlighted and focused when this card is shown (optional).")]
        public OrganData organ;
    }

    /// <summary>One anatomical system (respiratory, skeletal...). Unavailable systems appear as "coming soon".</summary>
    [CreateAssetMenu(menuName = "Anatomia/Anatomy System", fileName = "System_")]
    public class AnatomySystemData : ScriptableObject
    {
        public AnatomySystemId id;
        public LocalizedText displayName;
        public LocalizedText description;
        public Color accentColor = new Color(0.18f, 0.44f, 0.92f);
        [Tooltip("Icon name understood by Anatomia.UI.IconElement.")]
        public string icon = "lungs";
        public bool available;
        [Tooltip("True when the detailed respiratory thorax module (breathing rig) exists for this system.")]
        public bool hasDetailedModule;
        [Tooltip("Layer used by default for organs of this system in the atlas.")]
        public AnatomyLayer defaultLayer = AnatomyLayer.Viscera;
        public List<OrganData> organs = new List<OrganData>();
        public List<LearningCard> learningCards = new List<LearningCard>();
        public QuizData quiz;

        public string Key => id.ToString().ToLowerInvariant();
    }
}
