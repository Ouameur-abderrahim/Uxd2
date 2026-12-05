using System.Collections.Generic;
using Anatomia.Simulation;
using UnityEngine;

namespace Anatomia.Anatomy
{
    /// <summary>
    /// The anatomy database: ordered systems (each with its organs, tour and quiz) and the
    /// educational animation modules. Content is generated from JSON by the AtlasContentImporter.
    /// </summary>
    [CreateAssetMenu(menuName = "Anatomia/System Catalog", fileName = "SystemCatalog")]
    public class AnatomyCatalog : ScriptableObject
    {
        public List<AnatomySystemData> systems = new List<AnatomySystemData>();
        public List<AnimationModuleData> animations = new List<AnimationModuleData>();

        public AnatomySystemData Find(AnatomySystemId id) => systems.Find(s => s != null && s.id == id);

        /// <summary>Every organ of every system, without duplicates (an organ may be listed by two systems).</summary>
        public List<OrganData> AllOrgans()
        {
            var list = new List<OrganData>();
            foreach (var s in systems)
            {
                if (s == null) continue;
                foreach (var o in s.organs) if (o != null && !list.Contains(o)) list.Add(o);
            }
            return list;
        }

        public OrganData FindOrgan(string id)
        {
            foreach (var s in systems)
            {
                if (s == null) continue;
                foreach (var o in s.organs) if (o != null && o.id == id) return o;
            }
            return null;
        }

        public AnimationModuleData FindAnimation(string id) => animations.Find(a => a != null && a.id == id);
    }
}
