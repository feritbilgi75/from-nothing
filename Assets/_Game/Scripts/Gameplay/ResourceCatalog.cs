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

        public IReadOnlyList<ResourceNodeDefinition> Nodes => _nodes;
        public void SetContent(List<ResourceNodeDefinition> nodes) { _nodes = nodes; _byKind = null; }
        private void OnEnable() => _byKind = null;

        public ResourceNodeDefinition ForKind(FeatureKind kind)
        {
            if (_byKind == null)
            {
                _byKind = new Dictionary<FeatureKind, ResourceNodeDefinition>();
                foreach (var n in _nodes) if (n != null) _byKind[n.Kind] = n;
            }
            return _byKind.TryGetValue(kind, out var d) ? d : null;
        }
    }
}
