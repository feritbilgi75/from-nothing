using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.World;

namespace FromNothing.Gameplay
{
    public interface IFeatureLookup
    {
        bool TryGetFeature(ulong id, ChunkCoord chunk, out FeatureInstance feature);
    }

    /// <summary>
    /// Authoritative lookup of generated features by regenerating chunk feature lists from the seed (no meshes).
    /// The host can therefore validate interactions anywhere in the world, not only where it has rendered chunks.
    /// </summary>
    public sealed class GeneratedFeatureLookup : IFeatureLookup
    {
        private readonly IWorldGenerator _gen;
        private readonly Dictionary<ChunkCoord, Dictionary<ulong, FeatureInstance>> _cache = new Dictionary<ChunkCoord, Dictionary<ulong, FeatureInstance>>();
        private readonly LinkedList<ChunkCoord> _lru = new LinkedList<ChunkCoord>();
        private readonly int _capacity;

        public GeneratedFeatureLookup(IWorldGenerator gen, int capacity = 96) { _gen = gen; _capacity = capacity; }
        public IWorldGenerator Generator => _gen;

        public void Prime(ChunkCoord c, FeatureInstance[] features)
        {
            if (_cache.ContainsKey(c)) return;
            var map = new Dictionary<ulong, FeatureInstance>(features.Length);
            foreach (var f in features) if (!f.IsDecor) map[f.Id] = f;
            Insert(c, map);
        }

        private void Insert(ChunkCoord c, Dictionary<ulong, FeatureInstance> map)
        {
            _cache[c] = map;
            _lru.AddFirst(c);
            while (_lru.Count > _capacity) { _cache.Remove(_lru.Last.Value); _lru.RemoveLast(); }
        }

        /// <summary>All non-decor features of a chunk (generated on demand, cached).</summary>
        public IEnumerable<FeatureInstance> InChunk(ChunkCoord chunk)
        {
            if (!_gen.IsChunkInWorld(chunk)) return System.Array.Empty<FeatureInstance>();
            if (!_cache.TryGetValue(chunk, out var map))
            {
                map = new Dictionary<ulong, FeatureInstance>();
                foreach (var f in _gen.GenerateFeatures(chunk)) if (!f.IsDecor) map[f.Id] = f;
                Insert(chunk, map);
            }
            return map.Values;
        }

        public bool TryGetFeature(ulong id, ChunkCoord chunk, out FeatureInstance feature)
        {
            feature = default;
            if (!_gen.IsChunkInWorld(chunk)) return false;
            if (!_cache.TryGetValue(chunk, out var map))
            {
                map = new Dictionary<ulong, FeatureInstance>();
                foreach (var f in _gen.GenerateFeatures(chunk)) if (!f.IsDecor) map[f.Id] = f;
                Insert(chunk, map);
            }
            return map.TryGetValue(id, out feature);
        }
    }
}
