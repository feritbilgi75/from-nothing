using System.Collections.Generic;
using FromNothing.Items;
using FromNothing.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Replicates the host's industrial simulation to clients: entity add/remove events, a full snapshot for late
    /// joiners, periodic compact state batches (status/progress/power/fluid) and belt contents. Clients keep a
    /// non-ticking mirror <see cref="Factory"/>; belt motion between batches is reconstructed cosmetically.
    /// Industrial items are never replicated per frame.
    /// </summary>
    public sealed class FactorySync : NetworkBehaviour
    {
        private const float StateInterval = 0.25f;
        private const int Batch = 400;

        private GameContext _ctx;
        private float _timer;
        private bool _subscribed;

        public override void OnNetworkSpawn()
        {
            _ctx = GameContext.Current;
            if (IsServer)
            {
                _ctx.Factory.EntityAdded += OnAdded;
                _ctx.Factory.EntityRemoved += OnRemoved;
                _ctx.Progression.TechUnlocked += OnTech;
                NetworkManager.OnClientConnectedCallback += SendSnapshot;
                if (NetworkSession.Instance.Server != null) NetworkSession.Instance.Server.GoalAchieved += OnGoal;
                _subscribed = true;
            }
        }

        public override void OnNetworkDespawn()
        {
            ClientMilestoneProgress = null;
            if (!_subscribed) return;
            if (_ctx.Factory != null) { _ctx.Factory.EntityAdded -= OnAdded; _ctx.Factory.EntityRemoved -= OnRemoved; }
            if (_ctx.Progression != null) _ctx.Progression.TechUnlocked -= OnTech;
            if (NetworkManager != null) NetworkManager.OnClientConnectedCallback -= SendSnapshot;
            if (NetworkSession.Instance != null && NetworkSession.Instance.Server != null) NetworkSession.Instance.Server.GoalAchieved -= OnGoal;
        }

        // ------------------------------------------------------------------ events (host -> clients)

        private int DefIndex(Entity e) => _ctx.Database.Items.GetBuildableIndex(e.Def);

        private void OnAdded(Entity e) => AddedRpc(e.Id, DefIndex(e), e.Origin, e.Rotation, e.VisualPosition);
        private void OnRemoved(Entity e) => RemovedRpc(e.Id);
        private void OnTech(TechnologyDefinition t)
        {
            var list = _ctx.Database.Items.Technologies;
            for (int i = 0; i < list.Count; i++) if (list[i] == t) { TechRpc(new[] { i }); return; }
        }
        private void OnGoal() => GoalRpc();

        [Rpc(SendTo.NotServer)]
        private void AddedRpc(ulong id, int def, Vector3Int origin, int rot, Vector3 visual)
        {
            var d = _ctx.Database.Items.GetBuildable(def);
            if (d == null || _ctx.Factory == null || _ctx.Factory.TryGet(id, out _)) return;
            _ctx.Factory.Restore(d, id, origin, rot, visual);
            DevLog($"[FactorySync] client added {d.Id} #{id} at {origin} (total {_ctx.Factory.Entities.Count})");
        }

        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD"), System.Diagnostics.Conditional("UNITY_EDITOR")]
        private static void DevLog(string msg) => Debug.Log(msg);

        [Rpc(SendTo.NotServer)]
        private void RemovedRpc(ulong id) { _ctx.Factory?.ForceRemove(id); DevLog($"[FactorySync] client removed #{id}"); }

        [Rpc(SendTo.NotServer)]
        private void TechRpc(int[] techIndices)
        {
            var list = _ctx.Database.Items.Technologies;
            foreach (int i in techIndices) if (i >= 0 && i < list.Count) _ctx.Progression?.ForceUnlock(list[i].Id);
        }

        [Rpc(SendTo.NotServer)]
        private void GoalRpc()
        {
            _ctx.GoalAchieved = true;
            HudController.Instance?.ShowGoal();
        }

        private void SendSnapshot(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId) return;
            var all = new List<Entity>(_ctx.Factory.Entities.Values);
            for (int start = 0; start < all.Count; start += Batch)
            {
                int n = Mathf.Min(Batch, all.Count - start);
                var ids = new ulong[n]; var defs = new int[n]; var origins = new Vector3Int[n]; var rots = new int[n]; var vis = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var e = all[start + i];
                    ids[i] = e.Id; defs[i] = DefIndex(e); origins[i] = e.Origin; rots[i] = e.Rotation; vis[i] = e.VisualPosition;
                }
                SnapshotRpc(ids, defs, origins, rots, vis, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            }
            var techs = new List<int>();
            var tl = _ctx.Database.Items.Technologies;
            for (int i = 0; i < tl.Count; i++) if (tl[i] != null && _ctx.Progression.IsUnlocked(tl[i].Id)) techs.Add(i);
            TechToRpc(techs.ToArray(), _ctx.GoalAchieved, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SnapshotRpc(ulong[] ids, int[] defs, Vector3Int[] origins, int[] rots, Vector3[] visual, RpcParams p = default)
        {
            for (int i = 0; i < ids.Length; i++) AddedRpcLocal(ids[i], defs[i], origins[i], rots[i], visual[i]);
            DevLog($"[FactorySync] snapshot batch: {ids.Length} entities (total {_ctx.Factory?.Entities.Count})");
        }

        private void AddedRpcLocal(ulong id, int def, Vector3Int origin, int rot, Vector3 visual)
        {
            var d = _ctx.Database.Items.GetBuildable(def);
            if (d != null && _ctx.Factory != null && !_ctx.Factory.TryGet(id, out _)) _ctx.Factory.Restore(d, id, origin, rot, visual);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TechToRpc(int[] techs, bool goal, RpcParams p = default)
        {
            TechRpcLocal(techs);
            _ctx.GoalAchieved = goal;
        }

        private void TechRpcLocal(int[] techIndices)
        {
            var list = _ctx.Database.Items.Technologies;
            foreach (int i in techIndices) if (i >= 0 && i < list.Count) _ctx.Progression?.ForceUnlock(list[i].Id);
        }

        // ------------------------------------------------------------------ periodic state (host -> clients)

        /// <summary>
        /// Client-side copy of every milestone's progress (flattened: technology order, then milestone order).
        /// Null on the host, which reads <see cref="ProgressionService.Progress"/> directly.
        /// </summary>
        public static float[] ClientMilestoneProgress;
        private float _progressTimer;

        /// <summary>Milestone progress for display: host-authoritative value on the host, replicated copy on clients.</summary>
        public static float MilestoneProgress(GameContext ctx, TechnologyDefinition t, int milestone)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsServer)
            {
                var arr = ClientMilestoneProgress;
                if (arr == null) return 0f;
                int k = 0;
                foreach (var tech in ctx.Database.Items.Technologies)
                {
                    if (tech == null) continue;
                    if (tech == t) return k + milestone < arr.Length ? arr[k + milestone] : 0f;
                    k += tech.Milestones.Length;
                }
                return 0f;
            }
            return ctx.Progression != null ? ctx.Progression.Progress(t.Milestones[milestone]) : 0f;
        }

        private void SendMilestoneProgress()
        {
            var list = new List<float>();
            foreach (var tech in _ctx.Database.Items.Technologies)
            {
                if (tech == null) continue;
                foreach (var m in tech.Milestones) list.Add(_ctx.Progression.Progress(m));
            }
            ProgressRpc(list.ToArray());
        }

        [Rpc(SendTo.NotServer)]
        private void ProgressRpc(float[] progress) => ClientMilestoneProgress = progress;

        private void Update()
        {
            if (!IsServer || !IsSpawned || _ctx.Factory == null) return;
            if (NetworkManager.ConnectedClientsIds.Count <= 1) return; // singleplayer: nothing to send
            _progressTimer += Time.deltaTime;
            if (_progressTimer >= 1f) { _progressTimer = 0f; SendMilestoneProgress(); }
            _timer += Time.deltaTime;
            if (_timer < StateInterval) return;
            _timer = 0f;
            SendStates();
        }

        private void SendStates()
        {
            var all = new List<Entity>(_ctx.Factory.Entities.Values);
            for (int start = 0; start < all.Count; start += Batch)
            {
                int n = Mathf.Min(Batch, all.Count - start);
                var ids = new ulong[n]; var status = new byte[n]; var progress = new float[n]; var power = new float[n]; var rpm = new float[n];
                var fluid = new float[n]; var battery = new float[n]; var enabled = new bool[n]; var fuel = new float[n]; var lit = new bool[n];
                var beltCounts = new byte[n];
                var beltItems = new List<int>(); var beltPos = new List<float>();
                for (int i = 0; i < n; i++)
                {
                    var e = all[start + i];
                    ids[i] = e.Id; status[i] = (byte)e.Status; progress[i] = e.Progress; power[i] = e.PowerFactor; rpm[i] = e.Rpm;
                    fluid[i] = e.FluidIn + e.FluidOut; battery[i] = e.BatteryCharge; enabled[i] = e.Enabled; fuel[i] = e.FuelRemaining; lit[i] = e.Lit;
                    beltCounts[i] = (byte)e.Belt.Count;
                    foreach (var b in e.Belt) { beltItems.Add(b.ItemId); beltPos.Add(b.Position); }
                }
                StateRpc(ids, status, progress, power, rpm, fluid, battery, enabled, fuel, lit, beltCounts, beltItems.ToArray(), beltPos.ToArray());
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void StateRpc(ulong[] ids, byte[] status, float[] progress, float[] power, float[] rpm, float[] fluid, float[] battery, bool[] enabled,
            float[] fuel, bool[] lit, byte[] beltCounts, int[] beltItems, float[] beltPos)
        {
            var f = _ctx.Factory;
            if (f == null) return;
            int k = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                int count = beltCounts[i];
                if (!f.TryGet(ids[i], out var e)) { k += count; continue; }
                e.Status = (MachineStatus)status[i]; e.Progress = progress[i]; e.PowerFactor = power[i]; e.Rpm = rpm[i];
                e.FluidIn = fluid[i]; e.FluidOut = 0f; e.BatteryCharge = battery[i]; e.Enabled = enabled[i]; e.FuelRemaining = fuel[i]; e.Lit = lit[i];
                e.Belt.Clear();
                for (int j = 0; j < count && k < beltItems.Length; j++, k++)
                    e.Belt.Add(new BeltItem { ItemId = beltItems[k], Position = beltPos[k] });
            }
        }
    }
}
