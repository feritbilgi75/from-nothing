using System.Collections.Generic;
using UnityEngine;

namespace FromNothing.Items
{
    [CreateAssetMenu(menuName = "From Nothing/Item Database", fileName = "ItemDatabase")]
    public sealed class ItemDatabase : ScriptableObject, IItemCatalog
    {
        [SerializeField] private List<ItemDefinition> _items = new List<ItemDefinition>();
        [SerializeField] private List<RecipeDefinition> _recipes = new List<RecipeDefinition>();

        private Dictionary<string, int> _byStableId;
        private Dictionary<ItemDefinition, int> _byDef;

        public IReadOnlyList<ItemDefinition> Items => _items;
        public IReadOnlyList<RecipeDefinition> Recipes => _recipes;

        public void SetContent(List<ItemDefinition> items, List<RecipeDefinition> recipes)
        {
            _items = items; _recipes = recipes; _byStableId = null; _byDef = null;
        }

        private void EnsureLookup()
        {
            if (_byStableId != null) return;
            _byStableId = new Dictionary<string, int>();
            _byDef = new Dictionary<ItemDefinition, int>();
            for (int i = 0; i < _items.Count; i++)
            {
                var def = _items[i];
                if (def == null) continue;
                if (_byStableId.ContainsKey(def.Id)) { Debug.LogError($"Duplicate item id '{def.Id}'"); continue; }
                _byStableId[def.Id] = i + 1;
                _byDef[def] = i + 1;
            }
        }

        private void OnEnable() { _byStableId = null; _byDef = null; }

        public ItemDefinition Get(int itemId) => itemId > 0 && itemId <= _items.Count ? _items[itemId - 1] : null;
        public int GetId(string stableId) { EnsureLookup(); return stableId != null && _byStableId.TryGetValue(stableId, out var i) ? i : 0; }
        public int GetId(ItemDefinition def) { EnsureLookup(); return def != null && _byDef.TryGetValue(def, out var i) ? i : 0; }

        public RecipeDefinition GetRecipe(int index) => index >= 0 && index < _recipes.Count ? _recipes[index] : null;
        public int GetRecipeIndex(RecipeDefinition r) => _recipes.IndexOf(r);

        public int GetMaxStack(int itemId) => Get(itemId) is ItemDefinition d ? Mathf.Max(1, d.MaxStack) : 0;
        public int GetMaxDurability(int itemId) => Get(itemId) is ItemDefinition d ? d.Tool.MaxDurability : 0;
        public bool IsValid(int itemId) => Get(itemId) != null;
    }
}
