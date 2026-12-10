using System;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Network face of a player. Clients send intentions (gather node X with hotbar slot Y, move item, craft
    /// recipe Z); the host validates against its authoritative state and replies with results / inventory snapshots.
    /// </summary>
    public sealed class PlayerNetwork : NetworkBehaviour
    {
        public readonly NetworkVariable<FixedString64Bytes> DisplayName = new NetworkVariable<FixedString64Bytes>();

        public PlayerController Controller;

        /// <summary>Owner-side read-only mirror of the authoritative inventory.</summary>
        public InventoryContainer Inventory { get; private set; }
        public static PlayerNetwork Local { get; private set; }

        public event Action<GatherStatus, ulong, (int item, int count)[], bool> GatherResult;
        public event Action<CraftResult, int> CraftResultReceived;

        private PlayerRecord _record; // server only
        private GameContext _ctx;

        public override void OnNetworkSpawn()
        {
            _ctx = GameContext.Current;
            Inventory = new InventoryContainer(SessionServer.InventorySlots, _ctx.Database.Items);

            if (IsServer)
            {
                _record = NetworkSession.Instance.Server.ForClient(OwnerClientId);
                if (_record != null)
                {
                    DisplayName.Value = new FixedString64Bytes(_record.DisplayName.Length > 60 ? _record.DisplayName.Substring(0, 60) : _record.DisplayName);
                    _record.Inventory.Changed += OnServerInventoryChanged;
                    SendInventory();
                }
            }

            if (IsOwner)
            {
                Local = this;
                Controller.ActivateLocal(this);
            }
            else Controller.ActivateRemote(this);
        }

        public override void OnNetworkDespawn()
        {
            if (_record != null)
            {
                _record.Inventory.Changed -= OnServerInventoryChanged;
                _record.LastPosition = transform.position;
                _record.HasPosition = true;
            }
            if (Local == this) Local = null;
        }

        private void Update()
        {
            if (_record != null && IsServer)
            {
                _record.LastPosition = transform.position;
                _record.HasPosition = true;
            }
        }

        // ------------------------------------------------------------------ inventory replication

        private void OnServerInventoryChanged(InventoryContainer _) => SendInventory();

        private void SendInventory()
        {
            var snap = _record.Inventory.Snapshot();
            var ids = new int[snap.Length]; var counts = new int[snap.Length]; var dur = new int[snap.Length];
            for (int i = 0; i < snap.Length; i++) { ids[i] = snap[i].ItemId; counts[i] = snap[i].Count; dur[i] = snap[i].Durability; }
            InventoryRpc(ids, counts, dur);
        }

        [Rpc(SendTo.Owner)]
        private void InventoryRpc(int[] ids, int[] counts, int[] durability)
        {
            var snap = new ItemStack[ids.Length];
            for (int i = 0; i < ids.Length; i++) snap[i] = new ItemStack(ids[i], counts[i], durability[i]);
            if (!Inventory.LoadSnapshot(snap)) Debug.LogError("Rejected invalid inventory snapshot from host.");
        }

        // ------------------------------------------------------------------ intentions (client -> host)

        public void RequestGather(ulong nodeId, ChunkCoord chunk, int hotbarSlot) => GatherRpc(nodeId, chunk.X, chunk.Z, hotbarSlot);
        public void RequestMove(int from, int to, int amount) => MoveRpc(from, to, amount);
        public void RequestSplit(int slot) => SplitRpc(slot);
        public void RequestCraft(int recipeIndex) => CraftRpc(recipeIndex);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void GatherRpc(ulong nodeId, int cx, int cz, int hotbarSlot)
        {
            if (_record == null) return;
            var server = NetworkSession.Instance.Server;
            float now = Time.time;
            if (now - _record.LastGatherTime < SessionServer.MinSecondsBetweenHits) return; // rate limit (silently drop)
            _record.LastGatherTime = now;
            int slot = hotbarSlot >= 0 && hotbarSlot < SessionServer.HotbarSlots ? hotbarSlot : -1;

            var outcome = server.Gathering.TryGather(nodeId, new ChunkCoord(cx, cz), transform.position, _record.Inventory, slot, server.WorldTime);
            var items = new int[outcome.Yields.Count]; var counts = new int[outcome.Yields.Count];
            for (int i = 0; i < items.Length; i++) { items[i] = outcome.Yields[i].item; counts[i] = outcome.Yields[i].count; }
            GatherResultRpc((byte)outcome.Status, nodeId, items, counts, outcome.ToolBroke);
        }

        [Rpc(SendTo.Owner)]
        private void GatherResultRpc(byte status, ulong nodeId, int[] items, int[] counts, bool toolBroke)
        {
            var yields = new (int, int)[items.Length];
            for (int i = 0; i < items.Length; i++) yields[i] = (items[i], counts[i]);
            GatherResult?.Invoke((GatherStatus)status, nodeId, yields, toolBroke);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void MoveRpc(int from, int to, int amount)
        {
            _record?.Inventory.TryMove(from, null, to, amount);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SplitRpc(int slot)
        {
            _record?.Inventory.TrySplit(slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CraftRpc(int recipeIndex)
        {
            if (_record == null) return;
            var db = _ctx.Database.Items;
            var recipe = db.GetRecipe(recipeIndex);
            CraftResult result;
            if (recipe == null || !ResolvedRecipe.TryResolve(recipe, db, out var resolved)) result = CraftResult.UnknownRecipe;
            else result = CraftingService.TryCraft(_record.Inventory, resolved, CraftingStation.Hand);
            CraftResultRpc((byte)result, recipeIndex);
        }

        [Rpc(SendTo.Owner)]
        private void CraftResultRpc(byte result, int recipeIndex) => CraftResultReceived?.Invoke((CraftResult)result, recipeIndex);

        // ------------------------------------------------------------------ cosmetic

        public void BroadcastSwing() => SwingRpc();

        [Rpc(SendTo.NotOwner)]
        private void SwingRpc() => Controller.PlayRemoteSwing();
    }
}
