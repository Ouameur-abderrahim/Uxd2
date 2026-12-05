using UnityEngine;

namespace Anatomia.Anatomy
{
    /// <summary>
    /// Anatomical systems. Values are serialized in assets and progress files: only append new values.
    /// </summary>
    public enum AnatomySystemId
    {
        Skeletal = 0, Muscular = 1, Respiratory = 2, Cardiovascular = 3, Digestive = 4, Nervous = 5,
        Urinary = 6, Reproductive = 7, Endocrine = 8, Lymphatic = 9, Integumentary = 10, Sensory = 11
    }

    /// <summary>Visibility layers. Values are serialized: only append. Use <see cref="AnatomyLayers.All"/> for display order.</summary>
    public enum AnatomyLayer { Skeleton = 0, Muscles = 1, Airways = 2, Lungs = 3, Skin = 4, Vessels = 5, Nerves = 6, Viscera = 7 }

    public static class AnatomyLayers
    {
        /// <summary>Display order, from the outside (skin) to the inside.</summary>
        public static readonly AnatomyLayer[] All =
        {
            AnatomyLayer.Skin, AnatomyLayer.Muscles, AnatomyLayer.Skeleton, AnatomyLayer.Vessels,
            AnatomyLayer.Nerves, AnatomyLayer.Viscera, AnatomyLayer.Airways, AnatomyLayer.Lungs
        };

        public static string LocKey(AnatomyLayer layer) => "layer." + layer.ToString().ToLowerInvariant();
    }

    public static class AnatomySystems
    {
        public static readonly AnatomySystemId[] All = (AnatomySystemId[])System.Enum.GetValues(typeof(AnatomySystemId));

        public static string Key(AnatomySystemId id) => id.ToString().ToLowerInvariant();

        public static bool TryParse(string key, out AnatomySystemId id)
        {
            foreach (var s in All)
                if (string.Equals(Key(s), key, System.StringComparison.OrdinalIgnoreCase)) { id = s; return true; }
            id = default;
            return false;
        }
    }
}
