using System;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Simulation;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Network face of a player. Clients send intentions; the host validates them in <see cref="SessionServer"/>
    /// and replies with results and inventory snapshots. Never trusts client-provided quantities or results.
    /// </summary>
    public sealed partial class PlayerNetwork : NetworkBehaviour
    {
        public readonly NetworkVariable<FixedString64Bytes> DisplayName = new NetworkVariable<FixedString64Bytes>();

        public PlayerController Controller;

        /// <summary>Owner-side read-only mirror of the authoritative inventory.</summary>
        public InventoryContainer Inventory { get; private set; }
        /// <summary>Owner-side mirror of the inspected entity's containers.</summary>
        public InventoryContainer InspectInput { get; private set; }
        public InventoryContainer InspectOutput { get; private set; }
        public ulong InspectedId { get; private set; }
        public static PlayerNetwork Local { get; private set; }

        public event Action<GatherStatus, ulong, (int item, int count)[], bool> GatherResult;
        public event Action<CraftResult, int> CraftResultReceived;
        public event Action<ActionResult, string> ActionResultReceived;
        public event Action InspectChanged;

        private PlayerRecord _record; // server only
        private GameContext _ctx;
        private ulong _serverInspect;
        private int _serverInspectVersion = -1;
        private float _inspectTimer;

        private SessionServer Server => NetworkSession.Instance != null ? NetworkSession.Instance.Server : null;

        public override void OnNetworkSpawn()
        {
            _ctx = GameContext.Current;
            Inventory = new InventoryContainer(SessionServer.InventorySlots, _ctx.Database.Items);

            if (IsServer)
            {
                _record = Server?.ForClient(OwnerClientId);
                if (_record != null)
                {
                    DisplayName.Value = new FixedString64Bytes(_record.DisplayName.Length > 60 ? _record.DisplayName.Substring(0, 60) : _record.DisplayName);
                    _record.Inventory.Changed += OnServerInventoryChanged;
                    SendInventory();
                    if (_record.HasVitals) RestoreVitalsRpc(_record.Health, _record.Hunger, _record.Thirst, _record.Yaw);
                }
            }

            if (IsOwner) { Local = this; Controller.ActivateLocal(this); }
            else Controller.ActivateRemote(this);
        }

        public override void OnNetworkDespawn()
        {
            if (_record != null)
            {
                _record.Inventory.Changed -= OnServerInventoryChanged;
                _record.LastPosition = transform.position;
                _record.Yaw = transform.eulerAngles.y;
                _record.HasPosition = true;
            }
            if (Local == this) Local = null;
        }

        private void Update()
        {
            if (!IsServer || _record == null) return;
            TickTorchServer(Time.deltaTime);
            _record.LastPosition = transform.position;
            _record.Yaw = transform.eulerAngles.y;
            _record.HasPosition = true;
            if (_serverInspect != 0)
            {
                _inspectTimer += Time.deltaTime;
                if (_inspectTimer >= 0.3f) { _inspectTimer = 0f; SendInspected(false); }
            }
        }

        private void Reply(ActionResult r, string context = "") => ActionResultRpc((byte)r, context ?? "");

        [Rpc(SendTo.Owner)]
        private void ActionResultRpc(byte result, string context) => ActionResultReceived?.Invoke((ActionResult)result, context);

        // ------------------------------------------------------------------ inventory replication

        private void OnServerInventoryChanged(InventoryContainer _) => SendInventory();

        private static void Pack(InventoryContainer inv, out int[] ids, out int[] counts, out int[] dur)
        {
            int n = inv?.SlotCount ?? 0;
            ids = new int[n]; counts = new int[n]; dur = new int[n];
            for (int i = 0; i < n; i++) { var s = inv[i]; ids[i] = s.ItemId; counts[i] = s.Count; dur[i] = s.Durability; }
        }

        private static ItemStack[] Unpack(int[] ids, int[] counts, int[] dur)
        {
            var snap = new ItemStack[ids.Length];
            for (int i = 0; i < ids.Length; i++) snap[i] = new ItemStack(ids[i], counts[i], dur[i]);
            return snap;
        }

        private void SendInventory()
        {
            Pack(_record.Inventory, out var ids, out var counts, out var dur);
            InventoryRpc(ids, counts, dur);
        }

        [Rpc(SendTo.Owner)]
        private void InventoryRpc(int[] ids, int[] counts, int[] durability)
        {
            if (!Inventory.LoadSnapshot(Unpack(ids, counts, durability))) Debug.LogError("Rejected invalid inventory snapshot from host.");
        }

        [Rpc(SendTo.Owner)]
        private void RestoreVitalsRpc(float health, float hunger, float thirst, float yaw)
        {
            Controller.Vitals.Restore(health, hunger, thirst);
            Controller.SetLook(yaw, 0f);
        }

        // ------------------------------------------------------------------ gathering / crafting

        public void RequestGather(ulong nodeId, ChunkCoord chunk, int hotbarSlot) => GatherRpc(nodeId, chunk.X, chunk.Z, hotbarSlot);
        public void RequestMove(int from, int to, int amount) => MoveRpc(from, to, amount);
        public void RequestSplit(int slot) => SplitRpc(slot);
        public void RequestCraft(int recipeIndex) => CraftRpc(recipeIndex);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void GatherRpc(ulong nodeId, int cx, int cz, int hotbarSlot)
        {
            if (_record == null || Server == null) return;
            if (Time.time - _record.LastGatherTime < SessionServer.MinSecondsBetweenHits) return;
            _record.LastGatherTime = Time.time;
            int slot = hotbarSlot >= 0 && hotbarSlot < SessionServer.HotbarSlots ? hotbarSlot : -1;
            var o = Server.Gather(_record, nodeId, new ChunkCoord(cx, cz), transform.position, slot);
            var items = new int[o.Yields.Count]; var counts = new int[o.Yields.Count];
            for (int i = 0; i < items.Length; i++) { items[i] = o.Yields[i].item; counts[i] = o.Yields[i].count; }
            GatherResultRpc((byte)o.Status, nodeId, items, counts, o.ToolBroke);
        }

        [Rpc(SendTo.Owner)]
        private void GatherResultRpc(byte status, ulong nodeId, int[] items, int[] counts, bool toolBroke)
        {
            var yields = new (int, int)[items.Length];
            for (int i = 0; i < items.Length; i++) yields[i] = (items[i], counts[i]);
            GatherResult?.Invoke((GatherStatus)status, nodeId, yields, toolBroke);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void MoveRpc(int from, int to, int amount) => _record?.Inventory.TryMove(from, null, to, amount);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SplitRpc(int slot) => _record?.Inventory.TrySplit(slot);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CraftRpc(int recipeIndex)
        {
            if (_record == null || Server == null) return;
            CraftResultRpc((byte)Server.Craft(_record, recipeIndex, transform.position), recipeIndex);
        }

        [Rpc(SendTo.Owner)]
        private void CraftResultRpc(byte result, int recipeIndex) => CraftResultReceived?.Invoke((CraftResult)result, recipeIndex);

        // ------------------------------------------------------------------ survival

        public void RequestConsume(int slot) => ConsumeRpc(slot);
        public void RequestDrinkFrom(ulong entity) => DrinkRpc(entity);
        public void RequestFish(Vector3 target, int slot) => FishRpc(target, slot);
        public void ReportVitals(float health, float hunger, float thirst) => VitalsRpc(health, hunger, thirst);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ConsumeRpc(int slot)
        {
            if (_record == null || Server == null) return;
            var r = Server.Consume(_record, slot, out float n, out float h);
            if (r == ActionResult.Ok) ConsumedRpc(n, h); else Reply(r);
        }

        [Rpc(SendTo.Owner)]
        private void ConsumedRpc(float nutrition, float hydration) => Controller.Vitals.Eat(nutrition, hydration);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DrinkRpc(ulong entity)
        {
            if (_record == null || Server == null) return;
            var r = Server.DrinkFromEntity(_record, entity, transform.position);
            if (r == ActionResult.Ok) ConsumedRpc(0f, 25f); else Reply(r);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void FishRpc(Vector3 target, int slot)
        {
            if (_record == null || Server == null) return;
            var r = Server.Fish(_record, transform.position, target, slot, out int fish);
            Reply(r, r == ActionResult.Ok ? "fish" : "fishing");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void VitalsRpc(float health, float hunger, float thirst)
        {
            if (_record == null) return;
            // Stored for persistence only; never used for authoritative decisions.
            _record.Health = Mathf.Clamp(health, 0f, 100f); _record.Hunger = Mathf.Clamp(hunger, 0f, 100f); _record.Thirst = Mathf.Clamp(thirst, 0f, 100f);
            _record.HasVitals = true;
        }

        // ------------------------------------------------------------------ building

        public void RequestPlace(int buildIndex, Vector3Int origin, int rot) => PlaceRpc(buildIndex, origin, rot);
        public void RequestRemove(ulong id) => RemoveRpc(id);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceRpc(int buildIndex, Vector3Int origin, int rot)
        {
            if (_record == null || Server == null) return;
            var r = Server.Place(_record, buildIndex, origin, rot, transform.position);
            Reply(r, "place");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RemoveRpc(ulong id)
        {
            if (_record == null || Server == null) return;
            Reply(Server.Remove(_record, id, transform.position), "remove");
        }

        // ------------------------------------------------------------------ machine interaction

        public void RequestInspect(ulong id) { InspectedId = id; InspectInput = InspectOutput = null; InspectRpc(id); }
        public void RequestTake(bool fromOutput, int slot) => TakeRpc(InspectedId, fromOutput, slot);
        public void RequestPut(int playerSlot, int amount) => PutRpc(InspectedId, playerSlot, amount);
        public void RequestSetRecipe(int recipe) => SetRecipeRpc(InspectedId, recipe);
        public void RequestSetEnabled(bool enabled) => SetEnabledRpc(InspectedId, enabled);
        public void RequestSetFilter(int item) => SetFilterRpc(InspectedId, item);
        public void RequestSetRule(ControllerRule r) =>
            SetRuleRpc(InspectedId, r.SourceA, (byte)r.MetricA, (byte)r.CompareA, r.ThresholdA, r.ItemA, (byte)r.Combine,
                r.SourceB, (byte)r.MetricB, (byte)r.CompareB, r.ThresholdB, r.ItemB, (byte)r.Action, r.Targets.ToArray());

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InspectRpc(ulong id)
        {
            _serverInspect = id;
            _serverInspectVersion = -1;
            if (id != 0) SendInspected(true);
        }

        private void SendInspected(bool force)
        {
            var f = Server?.Factory;
            if (f == null || !f.TryGet(_serverInspect, out var e)) { _serverInspect = 0; return; }
            int version = (e.Input?.Version ?? 0) * 7919 + (e.Output?.Version ?? 0);
            if (!force && version == _serverInspectVersion) return;
            _serverInspectVersion = version;
            Pack(e.Input, out var ii, out var ic, out var id);
            Pack(e.Output, out var oi, out var oc, out var od);
            InspectedRpc(e.Id, ii, ic, id, oi, oc, od, e.SelectedRecipe, e.FilterItem);
        }

        [Rpc(SendTo.Owner)]
        private void InspectedRpc(ulong id, int[] ii, int[] ic, int[] idur, int[] oi, int[] oc, int[] odur, int selectedRecipe, int filter)
        {
            if (id != InspectedId) return;
            var db = _ctx.Database.Items;
            if (ii.Length > 0) { InspectInput ??= new InventoryContainer(ii.Length, db); if (InspectInput.SlotCount == ii.Length) InspectInput.LoadSnapshot(Unpack(ii, ic, idur)); }
            if (oi.Length > 0) { InspectOutput ??= new InventoryContainer(oi.Length, db); if (InspectOutput.SlotCount == oi.Length) InspectOutput.LoadSnapshot(Unpack(oi, oc, odur)); }
            if (_ctx.Factory != null && _ctx.Factory.TryGet(id, out var e)) { e.SelectedRecipe = selectedRecipe; e.FilterItem = filter; }
            InspectChanged?.Invoke();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void TakeRpc(ulong id, bool fromOutput, int slot)
        {
            if (_record == null || Server == null) return;
            var r = Server.TakeFromEntity(_record, id, fromOutput, slot, transform.position);
            if (r != ActionResult.Ok) Reply(r); else SendInspected(true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PutRpc(ulong id, int playerSlot, int amount)
        {
            if (_record == null || Server == null) return;
            var r = Server.PutIntoEntity(_record, id, playerSlot, amount, transform.position);
            if (r != ActionResult.Ok) Reply(r, "put"); else SendInspected(true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetRecipeRpc(ulong id, int recipe)
        {
            if (_record == null || Server == null) return;
            var db = _ctx.Database.Items;
            Reply(Server.Configure(_record, id, transform.position, e =>
            {
                var rd = db.GetRecipe(recipe);
                bool valid = recipe < 0 || (rd != null && rd.MachineCategory == e.Def.Machine.RecipeCategory);
                if (!valid) return;
                if (e.SelectedRecipe != recipe) e.Progress = 0f; // switching recipe discards partial progress (inputs untouched)
                e.SelectedRecipe = recipe;
            }), "config");
            SendInspected(true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetEnabledRpc(ulong id, bool enabled)
        {
            if (_record == null || Server == null) return;
            Reply(Server.Configure(_record, id, transform.position, e => e.Enabled = enabled), "config");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetFilterRpc(ulong id, int item)
        {
            if (_record == null || Server == null) return;
            var db = _ctx.Database.Items;
            Reply(Server.Configure(_record, id, transform.position, e => e.FilterItem = item == 0 || db.IsValid(item) ? item : 0), "config");
            SendInspected(true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetRuleRpc(ulong id, ulong srcA, byte mA, byte cA, float tA, int iA, byte combine, ulong srcB, byte mB, byte cB, float tB, int iB, byte action, ulong[] targets)
        {
            if (_record == null || Server == null) return;
            var f = Server.Factory;
            Reply(Server.Configure(_record, id, transform.position, e =>
            {
                if (!e.Def.IsController) return;
                var r = new ControllerRule
                {
                    SourceA = srcA, MetricA = (LogicMetric)Mathf.Clamp(mA, 0, 7), CompareA = (LogicCompare)Mathf.Clamp(cA, 0, 1), ThresholdA = tA, ItemA = iA,
                    Combine = (LogicCombine)Mathf.Clamp(combine, 0, 3),
                    SourceB = srcB, MetricB = (LogicMetric)Mathf.Clamp(mB, 0, 7), CompareB = (LogicCompare)Mathf.Clamp(cB, 0, 1), ThresholdB = tB, ItemB = iB,
                    Action = (LogicAction)Mathf.Clamp(action, 0, 1),
                };
                foreach (var t in targets) if (f.TryGet(t, out _) && r.Targets.Count < 16) r.Targets.Add(t);
                e.Rule = r;
            }), "rule");
        }

        // ------------------------------------------------------------------ cosmetic

        public void BroadcastSwing() => SwingRpc();

        [Rpc(SendTo.NotOwner)]
        private void SwingRpc() => Controller.PlayRemoteSwing();
    }
}
