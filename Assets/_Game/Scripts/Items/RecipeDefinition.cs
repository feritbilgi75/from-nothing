using System;
using UnityEngine;

namespace FromNothing.Items
{
    public enum CraftingStation { Hand = 0, Workbench = 1, Campfire = 2, Furnace = 3 }

    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition Item;
        [Min(1)] public int Count;
        public ItemAmount(ItemDefinition item, int count) { Item = item; Count = count; }
    }

    [CreateAssetMenu(menuName = "From Nothing/Recipe Definition", fileName = "Recipe_")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public CraftingStation Station;
        [Min(0)] public float CraftSeconds = 1f;
        public ItemAmount[] Inputs = Array.Empty<ItemAmount>();
        [Tooltip("Primary outputs followed by byproducts.")]
        public ItemAmount[] Outputs = Array.Empty<ItemAmount>();
    }
}
