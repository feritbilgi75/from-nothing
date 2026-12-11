using System.Collections.Generic;
using UnityEngine;

namespace FromNothing.Items
{
    [CreateAssetMenu(menuName = "From Nothing/Item Database", fileName = "ItemDatabase")]
    public sealed class ItemDatabase : ScriptableObject, IItemCatalog
    {
        [SerializeField] private List<ItemDefinition> _items = new List<ItemDefinition>();
        [SerializeField] private List<RecipeDefinition> _recipes = new List<RecipeDefinition>();
        [SerializeField] private List<BuildableDefinition> _buildables = new List<BuildableDefinition>();
        [SerializeField] private List<TechnologyDefinition> _technologies = new List<TechnologyDefinition>();
        private Dictionary<string, BuildableDefinition> _buildById;
        private Dictionary<string, TechnologyDefinition> _techById;

        private Dictionary<string, int> _byStableId;
        private Dictionary<ItemDefinition, int> _byDef;

        public IReadOnlyList<ItemDefinition> Items => _items;
        public IReadOnlyList<RecipeDefinition> Recipes => _recipes;
        public IReadOnlyList<BuildableDefinition> Buildables => _buildables;
        public IReadOnlyList<TechnologyDefinition> Technologies => _technologies;

        public void SetBuildContent(List<BuildableDefinition> buildables, List<TechnologyDefinition> techs)
        {
            _buildables = buildables; _technologies = techs; _buildById = null; _techById = null;
        }

        public BuildableDefinition GetBuildable(string id)
        {
            if (_buildById == null) { _buildById = new Dictionary<string, BuildableDefinition>(); foreach (var b in _buildables) if (b != null) _buildById[b.Id] = b; }
            return id != null && _buildById.TryGetValue(id, out var d) ? d : null;
        }

        public int GetBuildableIndex(BuildableDefinition b) => _buildables.IndexOf(b);
        public BuildableDefinition GetBuildable(int index) => index >= 0 && index < _buildables.Count ? _buildables[index] : null;

        public TechnologyDefinition GetTech(string id)
        {
            if (_techById == null) { _techById = new Dictionary<string, TechnologyDefinition>(); foreach (var t in _technologies) if (t != null) _techById[t.Id] = t; }
            return id != null && _techById.TryGetValue(id, out var d) ? d : null;
        }

        public IEnumerable<RecipeDefinition> RecipesFor(string machineCategory)
        {
            foreach (var r in _recipes) if (r != null && r.MachineCategory == machineCategory) yield return r;
        }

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

        private void OnEnable() { _byStableId = null; _byDef = null; _buildById = null; _techById = null; }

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
