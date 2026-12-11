using FromNothing.Gameplay;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Root configuration asset wiring definitions, visuals and audio together.</summary>
    [CreateAssetMenu(menuName = "From Nothing/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        public ItemDatabase Items;
        public ResourceCatalog Resources;
        public FeatureVisualCatalog Visuals;
        public SfxLibrary Sfx;

        [Header("World rendering")]
        public Material TerrainMaterial;
        public Material WaterMaterial;

        [Header("World")]
        [Tooltip("Ore item per OreSpecies index: copper, tin, iron, coal, clay, quartz.")]
        public ItemDefinition[] OreItems = System.Array.Empty<ItemDefinition>();
        public ItemDefinition FishItem;
        public GameObject StatusLightPrefab;
        public Material GhostMaterial;

        [Header("Gameplay")]
        [Tooltip("Items every new player starts with (none by default: 'From Nothing').")]
        public ItemAmount[] StartingItems = System.Array.Empty<ItemAmount>();
    }
}
