using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.Items;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Gameplay
{
    public enum GatherStatus
    {
        Damaged, Depleted, UnknownNode, AlreadyDepleted, OutOfReach, ToolRequired, InventoryFull, NoDefinition,
    }

    public struct GatherOutcome
    {
        public GatherStatus Status;
        public ulong NodeId;
        public FeatureKind Kind;
        public NodeState State;
        public List<(int item, int count)> Yields;
        public bool ToolBroke;
        public bool Success => Status == GatherStatus.Damaged || Status == GatherStatus.Depleted;
    }

    /// <summary>
    /// Host-side authoritative resource gathering. Clients only send the node id and chunk they intend to hit;
    /// position, tool, damage and yields are all decided here.
    /// </summary>
    public sealed class GatheringService
    {
        public const float BaseReach = 4.6f;

        private readonly WorldStateStore _store;
        private readonly IFeatureLookup _lookup;
        private readonly ResourceCatalog _catalog;
        private readonly ItemDatabase _db;

        public GatheringService(WorldStateStore store, IFeatureLookup lookup, ResourceCatalog catalog, ItemDatabase db)
        {
            _store = store; _lookup = lookup; _catalog = catalog; _db = db;
        }

        public static float ReachFor(in FeatureInstance f)
        {
            switch (f.Kind)
            {
                case FeatureKind.Rock: return BaseReach + 1.4f * f.Scale;
                case FeatureKind.Tree: return BaseReach + 0.6f;
                default: return BaseReach;
            }
        }

        public ResourceNodeDefinition DefinitionFor(ulong id, ChunkCoord chunk)
            => _lookup.TryGetFeature(id, chunk, out var f) ? _catalog.ForKind(f.Kind) : null;

        public GatherOutcome TryGather(ulong nodeId, ChunkCoord chunk, Vector3 playerPosition, InventoryContainer inventory, int toolSlot, double now)
        {
            var o = new GatherOutcome { NodeId = nodeId, Yields = new List<(int, int)>() };
            if (!_lookup.TryGetFeature(nodeId, chunk, out var feature)) { o.Status = GatherStatus.UnknownNode; return o; }
            o.Kind = feature.Kind;
            var def = _catalog.ForKind(feature.Kind);
            if (def == null) { o.Status = GatherStatus.NoDefinition; return o; }

            Vector3 d = feature.Position - playerPosition;
            float horizontal = new Vector2(d.x, d.z).magnitude;
            if (horizontal > ReachFor(feature) || Mathf.Abs(d.y) > 4f) { o.Status = GatherStatus.OutOfReach; return o; }

            bool hasState = _store.TryGet(nodeId, out var state);
            if (!hasState) state = new NodeState { Health = def.MaxHealth, Kind = feature.Kind, ChunkX = chunk.X, ChunkZ = chunk.Z };
            if (state.Depleted) { o.Status = GatherStatus.AlreadyDepleted; o.State = state; return o; }

            // Tool resolution (tool must be in the given slot of the gathering player's own inventory).
            ItemDefinition tool = null;
            if (toolSlot >= 0 && toolSlot < inventory.SlotCount && !inventory[toolSlot].IsEmpty)
                tool = _db.Get(inventory[toolSlot].ItemId);

            float damage;
            bool usedTool = false;
            if (def.Interaction == NodeInteraction.Pickup) damage = state.Health;
            else if (!string.IsNullOrEmpty(def.RequiredToolTag) && tool != null && tool.Tool.HasTag(def.RequiredToolTag))
            {
                damage = tool.Tool.Power;
                usedTool = true;
            }
            else if (string.IsNullOrEmpty(def.RequiredToolTag)) damage = Mathf.Max(def.HandDamage, tool != null ? tool.Tool.Power : 0f);
            else damage = def.HandDamage;

            if (damage <= 0f) { o.Status = GatherStatus.ToolRequired; o.State = state; return o; }

            var next = state;
            next.Health = Mathf.Max(0f, state.Health - damage);
            bool depleting = next.Health <= 0.001f;

            foreach (var y in def.PerHitYield) AddYield(o.Yields, y);
            if (depleting) foreach (var y in def.DepletionYield) AddYield(o.Yields, y);

            // Atomic: yields must fit, otherwise the node is untouched.
            var yields = o.Yields;
            bool fits = inventory.Transact(scratch =>
            {
                foreach (var (item, count) in yields) if (!scratch.TryAdd(item, count)) return false;
                return true;
            });
            if (!fits) { o.Status = GatherStatus.InventoryFull; o.State = state; o.Yields.Clear(); return o; }

            if (usedTool && def.ToolWearPerHit > 0)
            {
                inventory.TryWearTool(toolSlot, def.ToolWearPerHit, out bool broke);
                o.ToolBroke = broke;
            }

            if (depleting) { next.Depleted = true; next.DepletedAt = now; }
            _store.Set(nodeId, next);
            o.State = next;
            o.Status = depleting ? GatherStatus.Depleted : GatherStatus.Damaged;
            return o;
        }

        private void AddYield(List<(int, int)> list, ItemAmount a)
        {
            int id = _db.GetId(a.Item);
            if (id != 0 && a.Count > 0) list.Add((id, a.Count));
        }

        /// <summary>Restores regrown nodes. Returns the ids reset.</summary>
        public List<ulong> ProcessRegrowth(double now)
        {
            var ids = _store.CollectRegrowth(now, st =>
            {
                var def = _catalog.ForKind(st.Kind);
                return def != null ? def.RespawnSeconds : 0f;
            });
            foreach (var id in ids) _store.Reset(id);
            return ids;
        }
    }
}
