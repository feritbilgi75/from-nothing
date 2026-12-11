using System;
using UnityEngine;

namespace FromNothing.Items
{
    public enum ItemCategory { Resource, Material, Tool, Food, Placeable, Component }

    [Serializable]
    public struct ToolProperties
    {
        [Tooltip("Gathering tags this tool satisfies, e.g. 'axe', 'pickaxe', 'knife'.")]
        public string[] Tags;
        [Tooltip("Damage dealt to resource nodes per hit.")]
        public float Power;
        [Tooltip("Uses before breaking. 0 = not a durable tool.")]
        public int MaxDurability;

        public bool HasTag(string tag)
        {
            if (Tags == null || string.IsNullOrEmpty(tag)) return false;
            foreach (var t in Tags) if (t == tag) return true;
            return false;
        }
    }

    /// <summary>
    /// Immutable item definition. Never write runtime state into this asset; runtime quantities and durability
    /// live in <see cref="ItemStack"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "From Nothing/Item Definition", fileName = "Item_")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable persistent identifier. Never change after release; saves reference it.")]
        public string Id;
        public string DisplayName;
        [TextArea(2, 5)] public string Description;
        public ItemCategory Category;
        [Min(1)] public int MaxStack = 50;
        [Min(0)] public float Weight = 1f;
        public Sprite Icon;
        [Tooltip("Model used for the first-person held view and world drops.")]
        public GameObject WorldModel;
        public ToolProperties Tool;
        [Tooltip("Hunger restored when eaten (0 = not edible).")]
        public float Nutrition;
        [Tooltip("Thirst restored when consumed.")]
        public float Hydration;
        public string[] Tags = Array.Empty<string>();
        [Tooltip("Seconds of burn time when used as fuel (0 = not fuel).")]
        [Min(0)] public float FuelSeconds;
        [Tooltip("Technology that must be unlocked before this item can be crafted (empty = always).")]
        public string RequiredTech;

        public bool HasTag(string tag)
        {
            if (Tags == null) return false;
            foreach (var t in Tags) if (t == tag) return true;
            return false;
        }

        public bool IsTool => Tool.MaxDurability > 0;
    }
}
