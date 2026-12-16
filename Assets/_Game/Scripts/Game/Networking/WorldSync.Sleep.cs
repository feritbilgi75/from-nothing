using System.Collections.Generic;
using System.Linq;
using FromNothing.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Replicates host sleep coordination: "x / y asleep" counters, the single wake-up event and cancellations.</summary>
    public sealed partial class WorldSync
    {
        public readonly NetworkVariable<int> SleepersNow = new NetworkVariable<int>();
        public readonly NetworkVariable<int> SleepersNeeded = new NetworkVariable<int>();

        public static WorldSync Instance { get; private set; }
        /// <summary>Client side: (world seconds skipped, day after) — raised for every client, sleeper or not.</summary>
        public static event System.Action<double, int, bool> WokeUp;
        public static event System.Action Cancelled;

        private SessionServer HostServer => NetworkSession.Instance != null ? NetworkSession.Instance.Server : null;

        private void OnEnable() => Instance = this;
        private void OnDisable() { if (Instance == this) Instance = null; }

        private SessionServer _hooked;

        private void HookSleepServer(bool on)
        {
            if (_hooked != null) { _hooked.SleptThrough -= OnSleptThrough; _hooked.SleepCancelled -= OnSleepCancelled; _hooked = null; }
            var s = on ? HostServer : null;
            if (s == null) return;
            s.SleptThrough += OnSleptThrough; s.SleepCancelled += OnSleepCancelled;
            _hooked = s;
        }

        private void UpdateSleepServer()
        {
            var s = HostServer;
            if (s == null) return;
            if (_hooked != s) HookSleepServer(true);
            if (SleepersNow.Value != s.Sleep.SleepingCount) SleepersNow.Value = s.Sleep.SleepingCount;
            if (SleepersNeeded.Value != s.Sleep.Required) SleepersNeeded.Value = s.Sleep.Required;
        }

        private ulong[] ClientsOf(IEnumerable<string> playerIds)
        {
            var s = HostServer;
            var ids = new HashSet<string>(playerIds);
            return s.Players.Where(p => p.ClientId.HasValue && ids.Contains(p.PlayerId)).Select(p => p.ClientId.Value).ToArray();
        }

        private void OnSleptThrough(SessionServer.SleepSkip skip)
        {
            WorldTime.Value = HostServer.WorldTime; // publish the new clock immediately
            SleepersNow.Value = 0;
            WakeRpc(HostServer.WorldTime, skip.Seconds, skip.DayAfter, ClientsOf(skip.Sleepers.Select(k => k.Key)));
        }

        private void OnSleepCancelled(List<string> players) => CancelRpc(ClientsOf(players));

        [Rpc(SendTo.ClientsAndHost)]
        private void WakeRpc(double worldTime, double seconds, int dayAfter, ulong[] sleeperClients)
        {
            if (!IsServer && _ctx != null) _ctx.WorldTime = worldTime;
            bool mine = sleeperClients.Contains(NetworkManager.LocalClientId);
            WokeUp?.Invoke(seconds, dayAfter, mine);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CancelRpc(ulong[] clients)
        {
            if (clients.Contains(NetworkManager.LocalClientId)) Cancelled?.Invoke();
        }
    }
}
