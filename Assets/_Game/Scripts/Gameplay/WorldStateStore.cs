using System;
using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.World;

namespace FromNothing.Gameplay
{
    [Serializable]
    public struct NodeState
    {
        public float Health;
        public bool Depleted;
        /// <summary>World time (seconds) at which the node was depleted, used for regrowth.</summary>
        public double DepletedAt;
        public FeatureKind Kind;
        public byte Species;
        public int ChunkX, ChunkZ;
        public ChunkCoord Chunk => new ChunkCoord(ChunkX, ChunkZ);
    }

    /// <summary>
    /// Authoritative record of every modification to generated world content. The base world is regenerated from
    /// the seed; only entries in this store are persisted and replicated ("immutable base + modifications").
    /// </summary>
    public sealed class WorldStateStore
    {
        private readonly Dictionary<ulong, NodeState> _nodes = new Dictionary<ulong, NodeState>();

        /// <summary>Raised with (id, state); state is null when the node returned to its pristine generated state.</summary>
        public event Action<ulong, NodeState?> NodeChanged;

        public int Count => _nodes.Count;
        public IEnumerable<KeyValuePair<ulong, NodeState>> All => _nodes;

        public bool TryGet(ulong id, out NodeState state) => _nodes.TryGetValue(id, out state);

        public void Set(ulong id, NodeState state)
        {
            _nodes[id] = state;
            NodeChanged?.Invoke(id, state);
        }

        public void Reset(ulong id)
        {
            if (_nodes.Remove(id)) NodeChanged?.Invoke(id, null);
        }

        public void Clear() => _nodes.Clear();

        /// <summary>Returns ids of depleted nodes whose respawn time has elapsed.</summary>
        public List<ulong> CollectRegrowth(double now, Func<NodeState, float> respawnSecondsFor)
        {
            var result = new List<ulong>();
            foreach (var kv in _nodes)
            {
                if (!kv.Value.Depleted) continue;
                float r = respawnSecondsFor(kv.Value);
                if (r > 0f && now - kv.Value.DepletedAt >= r) result.Add(kv.Key);
            }
            return result;
        }
    }
}
