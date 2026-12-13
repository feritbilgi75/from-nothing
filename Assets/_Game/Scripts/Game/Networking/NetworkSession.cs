using System;
using System.Text;
using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.Persistence;
using FromNothing.World;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace FromNothing.Game
{
    public enum SessionMode { None, Singleplayer, Host, Client }

    /// <summary>
    /// Starts/stops sessions. Singleplayer is a host bound to localhost, so single- and multiplayer share one
    /// authoritative code path (no internet required). The host owns the world; the session ends when it exits.
    /// </summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        public const ushort DefaultPort = 7777;

        public static NetworkSession Instance { get; private set; }

        public NetworkManager Net;
        public NetworkObject WorldSyncPrefab;
        public GameContext Context;

        public SessionServer Server { get; private set; }
        public SessionMode Mode { get; private set; }
        public string Status { get; private set; } = "Offline";
        public string LastDisconnectReason { get; private set; }
        public event Action<string> StatusChanged;
        public event Action SessionEnded;

        private WorldSync _worldSync;
        private float _timeSyncTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnApplicationQuit()
        {
            if (Server != null) Server.Save(out _);
        }

        private void SetStatus(string s) { Status = s; StatusChanged?.Invoke(s); Debug.Log("[Session] " + s); }

        private UnityTransport Transport => Net.GetComponent<UnityTransport>();

        private void PreparePayload()
        {
            var payload = new ConnectionPayload { PlayerId = PlayerIdentity.Id, DisplayName = PlayerIdentity.DisplayName, Protocol = ConnectionPayload.CurrentProtocol };
            Net.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            Net.NetworkConfig.ConnectionApproval = true;
        }

        private IWorldRepository _repo;
        public IWorldRepository Repository => _repo ??= new FileWorldRepository(FileWorldRepository.DefaultRoot);

        public bool StartSingleplayer(ulong seed) => StartNewWorld("World " + seed, seed, new WorldSettingsSave(), false);
        public bool StartHost(ulong seed, ushort port) => StartNewWorld("World " + seed, seed, new WorldSettingsSave(), true);

        public bool StartNewWorld(string name, ulong seed, WorldSettingsSave worldSettings, bool multiplayer)
        {
            string id = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + (seed % 100000);
            return StartHostInternal(seed, multiplayer ? DefaultPort : DefaultPort, multiplayer ? "0.0.0.0" : "127.0.0.1",
                multiplayer ? SessionMode.Host : SessionMode.Singleplayer, id, string.IsNullOrWhiteSpace(name) ? "New World" : name.Trim(), worldSettings, null);
        }

        public bool LoadWorld(string worldId, bool multiplayer)
        {
            if (!Repository.TryLoad(worldId, out var save, out var error, out bool fromBackup))
            {
                SetStatus("Cannot load world: " + error);
                return false;
            }
            if (fromBackup) Debug.LogWarning("[Save] " + error);
            if (!WorldGenSettings.IsSupported(save.GeneratorVersion))
            {
                SetStatus($"World uses generator v{save.GeneratorVersion}; this build supports v{WorldGenSettings.LegacyGeneratorVersion}–v{WorldGenSettings.CurrentGeneratorVersion}.");
                return false;
            }
            return StartHostInternal(WorldSerializer.U(save.Seed), DefaultPort, multiplayer ? "0.0.0.0" : "127.0.0.1",
                multiplayer ? SessionMode.Host : SessionMode.Singleplayer, save.WorldId, save.Name, save.Settings, save);
        }

        private bool StartHostInternal(ulong seed, ushort port, string listen, SessionMode mode, string worldId, string worldName, WorldSettingsSave worldSettings, WorldSave loaded)
        {
            if (Mode != SessionMode.None) return false;
            // Validate the seed; repair by deterministic derivation if no valid start exists (new worlds only).
            var settings = WorldGenSettings.Default(seed);
            // Saved worlds keep the generator they were created with (v2 legacy / v3 natural geography).
            if (loaded != null) settings.GeneratorVersion = loaded.GeneratorVersion;
            if (worldSettings != null) { settings.ResourceAbundance = worldSettings.ResourceAbundance; settings.WorldSize = worldSettings.WorldSize > 0 ? worldSettings.WorldSize : 4096; }
            SpawnResult spawn = default;
            for (int attempt = 0; attempt < (loaded != null ? 1 : 8); attempt++)
            {
                var gen = WorldGenerators.Create(settings);
                spawn = new SpawnFinder(gen).Find();
                if (spawn.Valid) break;
                Debug.LogWarning($"Seed {settings.Seed} rejected ({spawn.Report}); deriving a repaired seed.");
                settings.Seed = StableHash.Combine(seed, (ulong)attempt + 1);
            }
            if (!spawn.Valid) { SetStatus("Could not find a valid world for this seed."); return false; }
            Debug.Log($"[World] seed={settings.Seed} spawn={spawn.Position} {spawn.Report}");

            Context.InitializeWorld(settings);
            Context.SpawnPoint = spawn.Position;
            Server = new SessionServer(Context, worldId, worldName, worldSettings, Repository);
            if (loaded != null)
            {
                var warnings = new List<string>();
                Server.ApplySave(loaded, warnings);
                foreach (var w in warnings) Debug.LogWarning("[Load] " + w);
                Debug.Log($"[Load] '{worldName}': {loaded.Entities.Count} entities, {loaded.Nodes.Count} world changes, {loaded.Players.Count} players.");
            }
            else Server.Save(out _); // create the slot immediately

            Transport.SetConnectionData("127.0.0.1", port, listen);
            PreparePayload();
            Net.ConnectionApprovalCallback = Approve;
            Net.OnServerStarted += OnServerStarted;
            Net.OnClientDisconnectCallback += OnClientDisconnect;
            Mode = mode;
            if (!Net.StartHost())
            {
                Cleanup();
                SetStatus($"Failed to start host on port {port}.");
                return false;
            }
            SetStatus(mode == SessionMode.Singleplayer ? "Singleplayer" : $"Hosting on port {port}");
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            if (Mode != SessionMode.None) return false;
            Transport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim(), port);
            PreparePayload();
            Net.OnClientDisconnectCallback += OnClientDisconnect;
            Net.OnClientConnectedCallback += OnClientConnected;
            Mode = SessionMode.Client;
            if (!Net.StartClient()) { Cleanup(); SetStatus("Failed to start client."); return false; }
            SetStatus($"Connecting to {address}:{port}…");
            return true;
        }

        public void Leave()
        {
            if (Mode == SessionMode.None) return;
            if (Server != null) Server.Save(out _); // host exit saves the world
            Net.Shutdown();
            Cleanup();
            SetStatus("Offline");
        }

        private void Cleanup()
        {
            Net.OnServerStarted -= OnServerStarted;
            Net.OnClientDisconnectCallback -= OnClientDisconnect;
            Net.OnClientConnectedCallback -= OnClientConnected;
            Net.ConnectionApprovalCallback = null;
            _worldSync = null;
            Server = null;
            Mode = SessionMode.None;
            Context.ShutdownWorld();
            SessionEnded?.Invoke();
        }

        private void OnServerStarted()
        {
            var ws = Instantiate(WorldSyncPrefab);
            _worldSync = ws.GetComponent<WorldSync>();
            _worldSync.ConfigureServer(Context.Generator.Settings, Context.SpawnPoint);
            ws.Spawn();
        }

        private void OnClientConnected(ulong clientId)
        {
            if (clientId == Net.LocalClientId) SetStatus("Connected");
        }

        private void OnClientDisconnect(ulong clientId)
        {
            if (Net.IsServer)
            {
                if (clientId != NetworkManager.ServerClientId) Server?.UnregisterClient(clientId);
                return;
            }
            // We are a client and were disconnected (or failed to connect).
            LastDisconnectReason = string.IsNullOrEmpty(Net.DisconnectReason) ? "Disconnected from host." : Net.DisconnectReason;
            Cleanup();
            SetStatus(LastDisconnectReason);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse resp)
        {
            ConnectionPayload payload = null;
            try { payload = JsonUtility.FromJson<ConnectionPayload>(Encoding.UTF8.GetString(req.Payload ?? Array.Empty<byte>())); }
            catch { /* handled below */ }

            if (payload == null || payload.Protocol != ConnectionPayload.CurrentProtocol)
            {
                resp.Approved = false;
                resp.Reason = "Game version mismatch with host.";
                return;
            }
            string id = Server.RegisterClient(req.ClientNetworkId, payload.PlayerId, payload.DisplayName, out ulong? displaced);
            if (displaced.HasValue && Net.ConnectedClients.ContainsKey(displaced.Value))
            {
                Debug.Log($"[Session] Player '{id}' rejoined; dropping stale connection {displaced.Value}.");
                Net.DisconnectClient(displaced.Value, "Signed in from another session.");
            }
            var rec = Server.ForClient(req.ClientNetworkId);
            Vector3 pos = rec.HasPosition ? rec.LastPosition : Context.SpawnPoint + SpawnOffset(req.ClientNetworkId);
            resp.Approved = true;
            resp.CreatePlayerObject = true;
            resp.Position = pos + Vector3.up * 0.5f;
            resp.Rotation = Quaternion.identity;
            Debug.Log($"[Session] Approved client {req.ClientNetworkId} as player '{id}' ({payload.DisplayName}).");
        }

        private static Vector3 SpawnOffset(ulong clientId)
        {
            if (clientId == 0) return Vector3.zero;
            float a = clientId * 2.39996f; // golden angle spread
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f;
        }

        private void Update()
        {
            if (Server == null) return;
            Server.Tick(Time.deltaTime);
            _timeSyncTimer += Time.deltaTime;
            if (_worldSync != null && _worldSync.IsSpawned && _timeSyncTimer > 0.5f)
            {
                _timeSyncTimer = 0f;
                _worldSync.WorldTime.Value = Server.WorldTime;
            }
        }
    }
}
