using System;
using System.Collections.Generic;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Maps generated features to visual prefabs. Pure presentation: no gameplay rules here.</summary>
    [CreateAssetMenu(menuName = "From Nothing/Feature Visual Catalog", fileName = "FeatureVisualCatalog")]
    public sealed class FeatureVisualCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public FeatureKind Kind;
            [Tooltip("Species / sub-type (e.g. tree species, mossy rock). -1 matches any.")]
            public int Species = -1;
            public GameObject[] Prefabs = Array.Empty<GameObject>();
            [Tooltip("Shown when the node is depleted but kept visible (e.g. stump, picked bush).")]
            public GameObject DepletedPrefab;
            [Tooltip("Rendered with GPU instancing; no GameObject, collider or interaction.")]
            public bool InstancedDecor;
            public float BaseScale = 1f;
        }

        public List<Entry> Entries = new List<Entry>();

        public Entry Find(FeatureKind kind, int species)
        {
            Entry fallback = null;
            foreach (var e in Entries)
            {
                if (e.Kind != kind) continue;
                if (e.Species == species) return e;
                if (e.Species < 0) fallback = e;
            }
            return fallback;
        }
    }
}
