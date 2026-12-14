using System;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Photogrammetry decoration (CC0 Poly Haven scans) placed cosmetically by the world streamer.
    /// Presentation only: never networked, saved or gathered; deterministic per seed so every client sees the same.</summary>
    [CreateAssetMenu(menuName = "From Nothing/Scan Prop Catalog", fileName = "ScanPropCatalog")]
    public sealed class ScanPropCatalog : ScriptableObject
    {
        public enum Category { MossRock = 0, Boulder = 1, SmallRock = 2, Pebble = 3, Stump = 4, Log = 5, Branches = 6, Roots = 7, Fern = 8, Shrub = 9, Herb = 10 }

        [Serializable]
        public sealed class Entry
        {
            public string Id;
            public GameObject Prefab;
            public Category Category;
            public float MinScale = 1f, MaxScale = 1f;
            /// <summary>Fraction of the height pushed into the ground (scans are full objects, not cut at ground level).</summary>
            public float Sink = 0.15f;
            /// <summary>Approximate radius on the ground (m) at scale 1, for spacing and footprint checks.</summary>
            public float Radius = 0.5f;
        }

        public Entry[] Entries = Array.Empty<Entry>();
    }
}
