using System;
using UnityEngine;

namespace FromNothing.Items
{
    /// <summary>Hand crafting happens in the player's pack; every other station is a placed machine.</summary>
    public enum CraftingStation { Hand = 0, Workbench = 1, Campfire = 2, Furnace = 3, Machine = 4 }

    [Serializable]
    public struct FluidAmount
    {
        public string Fluid;
        [Min(0)] public float Liters;
        public FluidAmount(string fluid, float liters) { Fluid = fluid; Liters = liters; }
        public bool IsEmpty => string.IsNullOrEmpty(Fluid) || Liters <= 0f;
    }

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
        [Tooltip("Machine category that can run this recipe (e.g. 'furnace', 'sawmill'). Empty for hand recipes.")]
        public string MachineCategory;
        [Tooltip("Technology that unlocks this recipe (empty = always available).")]
        public string RequiredTech;
        public FluidAmount FluidInput;
        public FluidAmount FluidOutput;
        [Tooltip("Minimum machine temperature tier (0 none, 1 campfire, 2 furnace, 3 blast/industrial, 4 electric arc).")]
        [Min(0)] public int HeatTier;
    }
}
