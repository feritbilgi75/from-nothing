using System.Collections.Generic;
using FromNothing.Gameplay;
using FromNothing.World;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Replicates the world definition (seed + generator version) and modifications to clients.
    /// The static base world is regenerated locally from the seed; only changes travel over the network.
    /// </summary>
    public sealed partial class WorldSync : NetworkBehaviour
    {
        private const int SnapshotBatch = 1500;

        public readonly NetworkVariable<ulong> Seed = new NetworkVariable<ulong>();
        public readonly NetworkVariable<int> GeneratorVersion = new NetworkVariable<int>();
        public readonly NetworkVariable<int> WorldSize = new NetworkVariable<int>();
        public readonly NetworkVariable<int> ChunkSize = new NetworkVariable<int>();
        public readonly NetworkVariable<float> Abundance = new NetworkVariable<float>();
        public readonly NetworkVariable<Vector3> SpawnPoint = new NetworkVariable<Vector3>();
        public readonly NetworkVariable<double> WorldTime = new NetworkVariable<double>();

        private GameContext _ctx;
        private WorldGenSettings _serverSettings;
        private Vector3 _serverSpawn;

        /// <summary>Called on the host before Spawn(); values are written in OnNetworkSpawn.</summary>
        public void ConfigureServer(WorldGenSettings s, Vector3 spawn)
        {
            _serverSettings = s;
            _serverSpawn = spawn;
        }

        public override void OnNetworkSpawn()
        {
            _ctx = GameContext.Current;
            if (IsServer)
            {
                Seed.Value = _serverSettings.Seed;
                GeneratorVersion.Value = _serverSettings.GeneratorVersion;
                WorldSize.Value = _serverSettings.WorldSize;
                ChunkSize.Value = _serverSettings.ChunkSize;
                Abundance.Value = _serverSettings.ResourceAbundance;
                SpawnPoint.Value = _serverSpawn;
                _ctx.WorldState.NodeChanged += OnServerNodeChanged;
                NetworkManager.OnClientConnectedCallback += SendSnapshot;
                HookSleepServer(true);
                return;
            }
            var s = WorldGenSettings.Default(Seed.Value);
            s.GeneratorVersion = GeneratorVersion.Value;
            s.WorldSize = WorldSize.Value;
            s.ChunkSize = ChunkSize.Value;
            s.ResourceAbundance = Abundance.Value;
            try
            {
                _ctx.InitializeWorld(s);
                _ctx.SpawnPoint = SpawnPoint.Value;
            }
            catch (System.Exception e)
            {
                Debug.LogError("Cannot generate host world: " + e.Message);
                NetworkManager.Shutdown();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                if (_ctx != null && _ctx.WorldState != null) _ctx.WorldState.NodeChanged -= OnServerNodeChanged;
                if (NetworkManager != null) NetworkManager.OnClientConnectedCallback -= SendSnapshot;
                HookSleepServer(false);
            }
        }

        private void Update()
        {
            if (IsSpawned && IsServer) UpdateSleepServer();
            if (!IsSpawned || IsServer || _ctx == null) return;
            _ctx.WorldTime += Time.deltaTime;
            if (System.Math.Abs(_ctx.WorldTime - WorldTime.Value) > 2.0) _ctx.WorldTime = WorldTime.Value;
        }

        private void OnServerNodeChanged(ulong id, NodeState? state)
        {
            var s = state.GetValueOrDefault();
            NodeStateRpc(id, state.HasValue, s.Health, s.Depleted, (byte)s.Kind, s.ChunkX, s.ChunkZ);
        }

        [Rpc(SendTo.NotServer)]
        private void NodeStateRpc(ulong id, bool present, float health, bool depleted, byte kind, int cx, int cz)
        {
            if (_ctx == null || _ctx.WorldState == null) return;
            if (!present) _ctx.WorldState.Reset(id);
            else _ctx.WorldState.Set(id, new NodeState { Health = health, Depleted = depleted, Kind = (FeatureKind)kind, ChunkX = cx, ChunkZ = cz });
        }

        /// <summary>Late joiners receive every modification made so far, in batches.</summary>
        private void SendSnapshot(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId) return;
            var all = new List<KeyValuePair<ulong, NodeState>>(_ctx.WorldState.All);
            for (int start = 0; start < all.Count || start == 0; start += SnapshotBatch)
            {
                int n = Mathf.Min(SnapshotBatch, all.Count - start);
                var ids = new ulong[n]; var hp = new float[n]; var dep = new bool[n]; var kinds = new byte[n]; var cx = new int[n]; var cz = new int[n];
                for (int i = 0; i < n; i++)
                {
                    var kv = all[start + i];
                    ids[i] = kv.Key; hp[i] = kv.Value.Health; dep[i] = kv.Value.Depleted; kinds[i] = (byte)kv.Value.Kind; cx[i] = kv.Value.ChunkX; cz[i] = kv.Value.ChunkZ;
                }
                SnapshotRpc(ids, hp, dep, kinds, cx, cz, RpcTarget.Single(clientId, RpcTargetUse.Temp));
                if (all.Count == 0) break;
            }
            Debug.Log($"[WorldSync] Sent snapshot of {all.Count} modified nodes to client {clientId}.");
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SnapshotRpc(ulong[] ids, float[] health, bool[] depleted, byte[] kinds, int[] cx, int[] cz, RpcParams rpcParams = default)
        {
            for (int i = 0; i < ids.Length; i++)
                _ctx.WorldState.Set(ids[i], new NodeState { Health = health[i], Depleted = depleted[i], Kind = (FeatureKind)kinds[i], ChunkX = cx[i], ChunkZ = cz[i] });
            Debug.Log($"[WorldSync] Received snapshot batch: {ids.Length} nodes.");
        }
    }
}
