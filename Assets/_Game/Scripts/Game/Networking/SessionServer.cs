using System.Collections.Generic;
using FromNothing.Gameplay;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Game
{
    public sealed class PlayerRecord
    {
        public string PlayerId;
        public string DisplayName;
        public InventoryContainer Inventory;
        public Vector3 LastPosition;
        public bool HasPosition;
        public float LastGatherTime = -10f;
        public ulong? ClientId;
    }

    /// <summary>
    /// Host-only authoritative session state: per-player inventories keyed by stable identity, gathering rules,
    /// and world time. Clients never construct this.
    /// </summary>
    public sealed class SessionServer
    {
        public const int InventorySlots = 32;
        public const int HotbarSlots = 8;
        public const float MinSecondsBetweenHits = 0.3f;

        public readonly GameContext Context;
        public readonly GatheringService Gathering;
        public double WorldTime;

        private readonly Dictionary<string, PlayerRecord> _players = new Dictionary<string, PlayerRecord>();
        private readonly Dictionary<ulong, string> _clientToPlayer = new Dictionary<ulong, string>();
        private float _regrowthTimer;

        public IEnumerable<PlayerRecord> Players => _players.Values;

        public SessionServer(GameContext ctx)
        {
            Context = ctx;
            var db = ctx.Database;
            Gathering = new GatheringService(ctx.WorldState, ctx.FeatureLookup, db.Resources, db.Items);
        }

        /// <summary>Binds a connecting client to a stable identity. Duplicate live identities get a suffix.</summary>
        public string RegisterClient(ulong clientId, string requestedId, string name)
        {
            string id = string.IsNullOrWhiteSpace(requestedId) ? "anon-" + clientId : requestedId;
            if (_players.TryGetValue(id, out var existing) && existing.ClientId.HasValue && existing.ClientId != clientId)
                id = id + "#" + clientId;
            if (!_players.TryGetValue(id, out var rec))
            {
                rec = new PlayerRecord { PlayerId = id, Inventory = new InventoryContainer(InventorySlots, Context.Database.Items) };
                foreach (var start in Context.Database.StartingItems)
                {
                    int itemId = Context.Database.Items.GetId(start.Item);
                    if (itemId != 0) rec.Inventory.TryAdd(itemId, start.Count);
                }
                _players[id] = rec;
            }
            rec.DisplayName = string.IsNullOrWhiteSpace(name) ? "Survivor" : name;
            rec.ClientId = clientId;
            _clientToPlayer[clientId] = id;
            return id;
        }

        public void UnregisterClient(ulong clientId)
        {
            if (_clientToPlayer.TryGetValue(clientId, out var id) && _players.TryGetValue(id, out var rec)) rec.ClientId = null;
            _clientToPlayer.Remove(clientId);
        }

        public PlayerRecord ForClient(ulong clientId)
            => _clientToPlayer.TryGetValue(clientId, out var id) && _players.TryGetValue(id, out var r) ? r : null;

        public void Tick(float dt)
        {
            WorldTime += dt;
            _regrowthTimer += dt;
            if (_regrowthTimer >= 5f)
            {
                _regrowthTimer = 0f;
                Gathering.ProcessRegrowth(WorldTime);
            }
        }
    }
}
