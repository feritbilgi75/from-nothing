using System.Collections.Generic;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Gameplay
{
    [CreateAssetMenu(menuName = "From Nothing/Resource Catalog", fileName = "ResourceCatalog")]
    public sealed class ResourceCatalog : ScriptableObject
    {
        [SerializeField] private List<ResourceNodeDefinition> _nodes = new List<ResourceNodeDefinition>();
        private Dictionary<FeatureKind, ResourceNodeDefinition> _byKind;
        private Dictionary<(FeatureKind, int), ResourceNodeDefinition> _bySpecies;

        public IReadOnlyList<ResourceNodeDefinition> Nodes => _nodes;
        public void SetContent(List<ResourceNodeDefinition> nodes) { _nodes = nodes; _byKind = null; _bySpecies = null; }

        /// <summary>Species-specific rule if one exists, else the kind's generic rule.</summary>
        public ResourceNodeDefinition For(FeatureKind kind, int species)
        {
            if (_bySpecies == null)
            {
                _bySpecies = new Dictionary<(FeatureKind, int), ResourceNodeDefinition>();
                foreach (var n in _nodes) if (n != null && n.Species >= 0) _bySpecies[(n.Kind, n.Species)] = n;
            }
            return _bySpecies.TryGetValue((kind, species), out var d) ? d : ForKind(kind);
        }
        private void OnEnable() { _byKind = null; _bySpecies = null; }

        public ResourceNodeDefinition ForKind(FeatureKind kind)
        {
            if (_byKind == null)
            {
                _byKind = new Dictionary<FeatureKind, ResourceNodeDefinition>();
                foreach (var n in _nodes) if (n != null && (n.Species < 0 || !_byKind.ContainsKey(n.Kind))) _byKind[n.Kind] = n;
            }
            return _byKind.TryGetValue(kind, out var d) ? d : null;
        }
    }
}
