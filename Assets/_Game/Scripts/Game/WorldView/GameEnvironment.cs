using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.Simulation;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>World queries for the factory simulation, backed by the generator and the world-modification store.</summary>
    public sealed class GameEnvironment : IPlacementEnvironment
    {
        private readonly GameContext _ctx;
        private readonly Dictionary<ulong, ChunkCoord> _depositChunks = new Dictionary<ulong, ChunkCoord>();

        public GameEnvironment(GameContext ctx) { _ctx = ctx; }

        public float Daylight => _ctx.Daylight;
        public float Wind => _ctx.WindStrength;

        public float GroundHeight(float x, float z) => _ctx.Generator.SurfaceHeight(x, z);

        public bool IsWater(float x, float z) { var s = _ctx.Generator.Sample(x, z); return s.Height < s.WaterSurface - 0.25f; }

        private IEnumerable<FeatureInstance> FeaturesNear(Rect area)
        {
            float cs = _ctx.Generator.Settings.ChunkSize;
            int x0 = Mathf.FloorToInt((area.xMin - 4f) / cs), x1 = Mathf.FloorToInt((area.xMax + 4f) / cs);
            int z0 = Mathf.FloorToInt((area.yMin - 4f) / cs), z1 = Mathf.FloorToInt((area.yMax + 4f) / cs);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
                foreach (var f in _ctx.FeatureLookup.InChunk(new ChunkCoord(cx, cz)))
                    yield return f;
        }

        private bool Depleted(ulong id) => _ctx.WorldState.TryGet(id, out var st) && st.Depleted;

        public bool IsBlockedByFeature(Rect area)
        {
            foreach (var f in FeaturesNear(area))
            {
                float r;
                switch (f.Kind)
                {
                    case FeatureKind.Tree: r = 0.5f; break;
                    case FeatureKind.Rock: r = 0.9f * f.Scale; break;
                    case FeatureKind.OreDeposit: r = 1.1f; break;
                    default: continue;
                }
                if (Depleted(f.Id)) continue;
                var grown = new Rect(area.xMin - r, area.yMin - r, area.width + 2 * r, area.height + 2 * r);
                if (grown.Contains(new Vector2(f.Position.x, f.Position.z))) return true;
            }
            return false;
        }

        public bool TryFindDeposit(Rect area, out ulong depositId, out int oreItemId)
        {
            depositId = 0; oreItemId = 0;
            foreach (var f in FeaturesNear(area))
            {
                if (f.Kind != FeatureKind.OreDeposit || Depleted(f.Id)) continue;
                if (!area.Contains(new Vector2(f.Position.x, f.Position.z))) continue;
                depositId = f.Id;
                _depositChunks[f.Id] = f.Chunk;
                var ores = _ctx.Database.OreItems;
                oreItemId = f.Species < ores.Length ? _ctx.Database.Items.GetId(ores[f.Species]) : 0;
                return oreItemId != 0;
            }
            return false;
        }

        public float ExtractFromDeposit(ulong depositId, float amount)
        {
            var server = NetworkSession.Instance != null ? NetworkSession.Instance.Server : null;
            if (server == null || !_depositChunks.TryGetValue(depositId, out var chunk)) return 0f;
            return server.Gathering.ExtractDeposit(depositId, chunk, amount, server.WorldTime);
        }
    }
}
