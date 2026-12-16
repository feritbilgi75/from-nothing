using System;
using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Persistence;
using FromNothing.Simulation;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    public sealed class PlayerRecord
    {
        public string PlayerId;
        public string DisplayName;
        public InventoryContainer Inventory;
        public Vector3 LastPosition;
        public float Yaw;
        public bool HasPosition;
        public float LastGatherTime = -10f;
        public float LastFishTime = -10f;
        public ulong? ClientId;
        public float Health = 100f, Hunger = 100f, Thirst = 100f;
        public bool HasVitals;
    }

    public enum ActionResult : byte
    {
        Ok, Locked, CannotAfford, Invalid, NoRoom, NotFound, TooFar, Blocked, SupportsOthers,
        Occupied, NoSupport, TooSteep, Underwater, NeedsWater, NeedsDeposit, BlockedByNature, OutOfWorld, NotEdible, NoWater, Cooldown,
    }

    /// <summary>
    /// Host-only authoritative session: per-player inventories (stable identity), gathering, the industrial
    /// simulation at a fixed tick, technology progression, building, machine interaction and persistence.
    /// Clients never construct this; every method validates its inputs.
    /// </summary>
    public sealed partial class SessionServer
    {
        public const int InventorySlots = 32;
        public const int HotbarSlots = 8;
        public const float MinSecondsBetweenHits = 0.22f;
        public const float InteractRange = 7f;
        public const float AutosaveSeconds = 300f;

        public readonly GameContext Context;
        public readonly GatheringService Gathering;
        public readonly IWorldRepository Repository;
        public double WorldTime { get => Context.WorldTime; set => Context.WorldTime = value; }
        public string WorldId { get; private set; }
        public string WorldName { get; private set; }
        public WorldSettingsSave Settings { get; private set; } = new WorldSettingsSave();
        public double PlaySeconds;

        private readonly Dictionary<string, PlayerRecord> _players = new Dictionary<string, PlayerRecord>();
        private readonly Dictionary<ulong, string> _clientToPlayer = new Dictionary<ulong, string>();
        private readonly FixedStepClock _clock = new FixedStepClock(Factory.DefaultTickRate);
        private float _regrowthTimer, _progressTimer, _autosaveTimer;
        private readonly System.Random _rng;

        public event Action<TechnologyDefinition> TechUnlocked;
        public event Action GoalAchieved;
        public event Action<string> Notice;

        public IEnumerable<PlayerRecord> Players => _players.Values;
        public Factory Factory => Context.Factory;
        public ProgressionService Progression => Context.Progression;
        private ItemDatabase Db => Context.Database.Items;

        public SessionServer(GameContext ctx, string worldId, string worldName, WorldSettingsSave settings, IWorldRepository repo)
        {
            Context = ctx;
            WorldId = worldId;
            WorldName = worldName;
            Settings = settings ?? new WorldSettingsSave();
            Repository = repo;
            Context.Difficulty = Settings.Difficulty;
            Gathering = new GatheringService(ctx.WorldState, ctx.FeatureLookup, ctx.Database.Resources, ctx.Database.Items);
            _rng = new System.Random((int)(ctx.Generator.Settings.Seed & 0x7fffffff));
            Progression.TechUnlocked += t => TechUnlocked?.Invoke(t);
            Factory.CommunicationEstablished += _ =>
            {
                if (Progression.CommunicationEstablished) return;
                Progression.CommunicationEstablished = true;
                Context.GoalAchieved = true;
                GoalAchieved?.Invoke();
            };
            Progression.Evaluate();
        }

        // ------------------------------------------------------------------ players

        /// <summary>
        /// Binds a connection to its persistent player record. If the record is still held by an older connection
        /// (typically a crashed or force-quit client the transport has not timed out yet), the new connection takes it
        /// over and <paramref name="displacedClient"/> names the stale connection the caller must disconnect.
        /// </summary>
        public string RegisterClient(ulong clientId, string requestedId, string name, out ulong? displacedClient)
        {
            displacedClient = null;
            string id = string.IsNullOrWhiteSpace(requestedId) ? "anon-" + clientId : requestedId;
            if (_players.TryGetValue(id, out var existing) && existing.ClientId.HasValue && existing.ClientId != clientId)
            {
                displacedClient = existing.ClientId;
                _clientToPlayer.Remove(existing.ClientId.Value);
                existing.ClientId = null;
            }
            if (!_players.TryGetValue(id, out var rec))
            {
                rec = new PlayerRecord { PlayerId = id, Inventory = new InventoryContainer(InventorySlots, Db) };
                foreach (var start in Context.Database.StartingItems)
                {
                    int itemId = Db.GetId(start.Item);
                    if (itemId != 0) rec.Inventory.TryAdd(itemId, start.Count);
                }
                _players[id] = rec;
            }
            rec.DisplayName = string.IsNullOrWhiteSpace(name) ? "Survivor" : name;
            rec.ClientId = clientId;
            _clientToPlayer[clientId] = id;
            Sleep.Join(id);
            return id;
        }

        public void UnregisterClient(ulong clientId)
        {
            // Guard: after a takeover the record already belongs to the newer connection.
            if (_clientToPlayer.TryGetValue(clientId, out var id) && _players.TryGetValue(id, out var rec) && rec.ClientId == clientId) { rec.ClientId = null; Sleep.Leave(id); }
            _clientToPlayer.Remove(clientId);
        }

        public PlayerRecord ForClient(ulong clientId)
            => _clientToPlayer.TryGetValue(clientId, out var id) && _players.TryGetValue(id, out var r) ? r : null;

        // ------------------------------------------------------------------ tick

        public void Tick(float dt)
        {
            WorldTime += dt;
            PlaySeconds += dt;
            int ticks = _clock.Advance(dt);
            for (int i = 0; i < ticks; i++) Factory.Tick((float)_clock.TickInterval);

            _regrowthTimer += dt;
            if (_regrowthTimer >= 5f) { _regrowthTimer = 0f; Gathering.ProcessRegrowth(WorldTime); }

            _progressTimer += dt;
            if (_progressTimer >= 1f) { _progressTimer = 0f; Progression.Evaluate(); }

            TickSleep(dt);

            _autosaveTimer += dt;
            if (_autosaveTimer >= AutosaveSeconds) { _autosaveTimer = 0f; Save(out _); }
        }

        public void RecordObtained(IEnumerable<(int item, int count)> items)
        {
            foreach (var (item, count) in items) Progression.RecordObtained(item, count);
        }

        // ------------------------------------------------------------------ gathering / survival

        public GatherOutcome Gather(PlayerRecord p, ulong nodeId, ChunkCoord chunk, Vector3 position, int slot)
        {
            var o = Gathering.TryGather(nodeId, chunk, position, p.Inventory, slot, WorldTime);
            if (o.Success) RecordObtained(o.Yields);
            return o;
        }

        public ActionResult Consume(PlayerRecord p, int slot, out float nutrition, out float hydration)
        {
            nutrition = hydration = 0f;
            if (slot < 0 || slot >= p.Inventory.SlotCount || p.Inventory[slot].IsEmpty) return ActionResult.Invalid;
            var def = Db.Get(p.Inventory[slot].ItemId);
            if (def == null || (def.Nutrition <= 0f && def.Hydration <= 0f)) return ActionResult.NotEdible;
            if (!p.Inventory.TryTakeFromSlot(slot, 1, out _)) return ActionResult.Invalid;
            nutrition = def.Nutrition; hydration = def.Hydration;
            return ActionResult.Ok;
        }

        /// <summary>Drinking from a water-holding entity (trough / tank) removes real water from the simulation.</summary>
        public ActionResult DrinkFromEntity(PlayerRecord p, ulong entityId, Vector3 position)
        {
            if (!Factory.TryGet(entityId, out var e)) return ActionResult.NotFound;
            if ((e.VisualPosition - position).sqrMagnitude > InteractRange * InteractRange) return ActionResult.TooFar;
            if (e.FluidInType != "water" || e.FluidIn < 5f) return ActionResult.NoWater;
            e.FluidIn -= 5f;
            return ActionResult.Ok;
        }

        public ActionResult Fish(PlayerRecord p, Vector3 position, Vector3 target, int slot, out int fishItem)
        {
            fishItem = 0;
            if (Time.time - p.LastFishTime < 2.5f) return ActionResult.Cooldown;
            if (slot < 0 || slot >= HotbarSlots || p.Inventory[slot].IsEmpty) return ActionResult.Invalid;
            var rod = Db.Get(p.Inventory[slot].ItemId);
            if (rod == null || !rod.Tool.HasTag("fishing")) return ActionResult.Invalid;
            if ((target - position).sqrMagnitude > 18f * 18f) return ActionResult.TooFar;
            if (Context.Generator.Sample(target.x, target.z).Height > -0.4f) return ActionResult.NoWater;
            fishItem = Db.GetId(Context.Database.FishItem);
            if (fishItem == 0) return ActionResult.Invalid;
            if (!p.Inventory.TryAdd(fishItem, 1)) return ActionResult.NoRoom;
            p.Inventory.TryWearTool(slot, 1, out _);
            p.LastFishTime = Time.time;
            Progression.RecordObtained(fishItem, 1);
            return ActionResult.Ok;
        }

        // ------------------------------------------------------------------ crafting

        /// <summary>How close a player must stand to a placed station to craft with it directly.</summary>
        public const float StationRange = 5f;

        /// <summary>Recipe categories that can be crafted by hand at a placed station (workbench, campfire, kiln, furnace, anvil).</summary>
        public static bool IsStationCategory(ItemDatabase db, string category)
        {
            if (string.IsNullOrEmpty(category)) return false;
            foreach (var b in db.Buildables)
                if (b != null && b.Category == BuildCategory.Station && b.Machine.RecipeCategory == category) return true;
            return false;
        }

        /// <summary>The nearest placed station of the given recipe category within <see cref="StationRange"/>, or null.</summary>
        public static Entity FindStation(Factory factory, string category, Vector3 pos)
        {
            if (factory == null || string.IsNullOrEmpty(category)) return null;
            Entity best = null; float bestD = StationRange * StationRange;
            foreach (var e in factory.Entities.Values)
            {
                if (e.Def.Category != BuildCategory.Station || e.Def.Machine.RecipeCategory != category) continue;
                float d = (e.VisualPosition - pos).sqrMagnitude;
                if (d <= bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public CraftResult Craft(PlayerRecord p, int recipeIndex, Vector3 playerPos)
        {
            var recipe = Db.GetRecipe(recipeIndex);
            if (recipe == null || !ResolvedRecipe.TryResolve(recipe, Db, out var resolved)) return CraftResult.UnknownRecipe;
            if (!Progression.IsUnlocked(recipe.RequiredTech)) return CraftResult.UnknownRecipe;
            if (recipe.Station == CraftingStation.Hand)
            {
                var r = CraftingService.TryCraft(p.Inventory, resolved, CraftingStation.Hand);
                if (r == CraftResult.Success) RecordObtained(resolved.Outputs);
                return r;
            }

            // Station crafting: stand next to a placed station of the recipe's category and craft straight from the
            // pack. Heat stations burn fuel from the pack (enough FuelSeconds to cover the recipe's time).
            if (!recipe.FluidInput.IsEmpty || !recipe.FluidOutput.IsEmpty) return CraftResult.WrongStation;
            var station = FindStation(Factory, recipe.MachineCategory, playerPos);
            if (station == null || recipe.HeatTier > station.Def.Machine.HeatTier) return CraftResult.WrongStation;
            if (!CraftingService.HasInputs(p.Inventory, resolved)) return CraftResult.MissingInputs;

            var fuel = new List<(int item, int count)>();
            if (station.Def.Machine.BurnsFuel && !PlanFuel(p.Inventory, resolved, Mathf.Max(1f, recipe.CraftSeconds), fuel)) return CraftResult.NeedsFuel;
            bool ok = p.Inventory.Transact(s =>
            {
                foreach (var (item, count) in resolved.Inputs) if (!s.TryRemove(item, count)) return false;
                foreach (var (item, count) in fuel) if (!s.TryRemove(item, count)) return false;
                foreach (var (item, count) in resolved.Outputs) if (!s.TryAdd(item, count)) return false;
                return true;
            });
            if (!ok) return CraftResult.OutputFull;
            RecordObtained(resolved.Outputs);
            return CraftResult.Success;
        }

        /// <summary>
        /// Picks fuel from the pack worth at least <paramref name="seconds"/> of burn time, preferring the smallest single
        /// item that covers it (one log rather than a stack of sticks), never touching the recipe's own inputs.
        /// </summary>
        private bool PlanFuel(InventoryContainer inv, in ResolvedRecipe recipe, float seconds, List<(int item, int count)> plan)
        {
            var avail = new Dictionary<int, int>();
            for (int i = 0; i < inv.SlotCount; i++)
            {
                var st = inv[i];
                if (st.IsEmpty) continue;
                var def = Db.Get(st.ItemId);
                if (def == null || def.FuelSeconds <= 0f) continue;
                avail.TryGetValue(st.ItemId, out int n); avail[st.ItemId] = n + st.Count;
            }
            foreach (var (item, count) in recipe.Inputs) if (avail.ContainsKey(item)) avail[item] -= count;
            var fuels = new List<(int item, float fs, int have)>();
            foreach (var kv in avail) if (kv.Value > 0) fuels.Add((kv.Key, Db.Get(kv.Key).FuelSeconds, kv.Value));
            if (fuels.Count == 0) return false;
            fuels.Sort((a, b) => a.fs.CompareTo(b.fs));
            foreach (var f in fuels) if (f.fs >= seconds) { plan.Add((f.item, 1)); return true; }
            // No single item covers it: burn the best fuel, as many as needed, topping up with the next best.
            float need = seconds;
            for (int i = fuels.Count - 1; i >= 0 && need > 0f; i--)
            {
                int n = Mathf.Min(fuels[i].have, Mathf.CeilToInt(need / fuels[i].fs));
                if (n > 0) { plan.Add((fuels[i].item, n)); need -= n * fuels[i].fs; }
            }
            if (need > 0f) { plan.Clear(); return false; }
            return true;
        }

        // ------------------------------------------------------------------ building

        private static ActionResult FromPlace(PlaceResult r)
        {
            switch (r)
            {
                case PlaceResult.Ok: return ActionResult.Ok;
                case PlaceResult.Occupied: return ActionResult.Occupied;
                case PlaceResult.NoSupport: return ActionResult.NoSupport;
                case PlaceResult.TooSteep: return ActionResult.TooSteep;
                case PlaceResult.Underwater: return ActionResult.Underwater;
                case PlaceResult.NeedsWater: return ActionResult.NeedsWater;
                case PlaceResult.NeedsDeposit: return ActionResult.NeedsDeposit;
                case PlaceResult.BlockedByNature: return ActionResult.BlockedByNature;
                case PlaceResult.OutOfWorld: return ActionResult.OutOfWorld;
                default: return ActionResult.Invalid;
            }
        }

        public bool CanAfford(InventoryContainer inv, BuildableDefinition def)
        {
            foreach (var c in def.Cost) if (inv.CountOf(Db.GetId(c.Item)) < c.Count) return false;
            return true;
        }

        public ActionResult Place(PlayerRecord p, int buildIndex, Vector3Int origin, int rot, Vector3 playerPos)
        {
            var def = Db.GetBuildable(buildIndex);
            if (def == null) return ActionResult.Invalid;
            if (!Progression.IsUnlocked(def.RequiredTech)) return ActionResult.Locked;
            var centre = new Vector3(origin.x + 0.5f, origin.y, origin.z + 0.5f);
            if ((centre - playerPos).sqrMagnitude > 20f * 20f) return ActionResult.TooFar;
            if (!CanAfford(p.Inventory, def)) return ActionResult.CannotAfford;
            var v = Factory.Validate(def, origin, rot, out _);
            if (v != PlaceResult.Ok) return FromPlace(v);
            bool paid = p.Inventory.Transact(s => { foreach (var c in def.Cost) if (!s.TryRemove(Db.GetId(c.Item), c.Count)) return false; return true; });
            if (!paid) return ActionResult.CannotAfford;
            var res = Factory.TryPlace(def, origin, rot, out _);
            if (res != PlaceResult.Ok)
            {
                // Should not happen (validated above); refund to stay conservation-safe.
                foreach (var c in def.Cost) p.Inventory.TryAdd(Db.GetId(c.Item), c.Count);
                return FromPlace(res);
            }
            return ActionResult.Ok;
        }

        /// <summary>Deconstructs an entity: refunds its cost and returns its contents, all-or-nothing.</summary>
        public ActionResult Remove(PlayerRecord p, ulong id, Vector3 playerPos)
        {
            if (!Factory.TryGet(id, out var e)) return ActionResult.NotFound;
            if ((e.VisualPosition - playerPos).sqrMagnitude > 20f * 20f) return ActionResult.TooFar;
            var contents = new List<ItemStack>();
            if (e.Input != null) contents.AddRange(e.Input.Snapshot());
            if (e.Output != null) contents.AddRange(e.Output.Snapshot());
            foreach (var b in e.Belt) contents.Add(new ItemStack(b.ItemId, 1, b.Durability));
            var scratch = p.Inventory.Clone();
            foreach (var c in e.Def.Cost) if (!scratch.TryAdd(Db.GetId(c.Item), c.Count)) return ActionResult.NoRoom;
            foreach (var s in contents) if (!s.IsEmpty && !scratch.TryAdd(s.ItemId, s.Count, s.Durability)) return ActionResult.NoRoom;
            var returned = new List<ItemStack>();
            var rr = Factory.TryRemove(id, returned);
            if (rr == RemoveResult.SupportsOthers) return ActionResult.SupportsOthers;
            if (rr != RemoveResult.Ok) return ActionResult.NotFound;
            p.Inventory.Transact(s =>
            {
                foreach (var c in e.Def.Cost) s.TryAdd(Db.GetId(c.Item), c.Count);
                foreach (var st in returned) s.TryAdd(st.ItemId, st.Count, st.Durability);
                return true;
            });
            return ActionResult.Ok;
        }

        // ------------------------------------------------------------------ machine interaction

        private bool Reachable(Entity e, Vector3 pos) => (e.VisualPosition - pos).sqrMagnitude <= InteractRange * InteractRange * 2f;

        public ActionResult TakeFromEntity(PlayerRecord p, ulong id, bool fromOutput, int slot, Vector3 pos)
        {
            if (!Factory.TryGet(id, out var e)) return ActionResult.NotFound;
            if (!Reachable(e, pos)) return ActionResult.TooFar;
            var inv = fromOutput ? e.Output : e.Input;
            if (inv == null || slot < 0 || slot >= inv.SlotCount || inv[slot].IsEmpty) return ActionResult.Invalid;
            var s = inv[slot];
            int n = Mathf.Min(s.Count, p.Inventory.SpaceFor(s.ItemId, s.Durability));
            if (n <= 0) return ActionResult.NoRoom;
            if (!inv.TryTakeFromSlot(slot, n, out var taken)) return ActionResult.Invalid;
            if (!p.Inventory.TryAdd(taken.ItemId, taken.Count, taken.Durability)) { inv.TryAdd(taken.ItemId, taken.Count, taken.Durability); return ActionResult.NoRoom; }
            return ActionResult.Ok;
        }

        public ActionResult PutIntoEntity(PlayerRecord p, ulong id, int playerSlot, int amount, Vector3 pos)
        {
            if (!Factory.TryGet(id, out var e)) return ActionResult.NotFound;
            if (!Reachable(e, pos)) return ActionResult.TooFar;
            if (e.Input == null || playerSlot < 0 || playerSlot >= p.Inventory.SlotCount || p.Inventory[playerSlot].IsEmpty) return ActionResult.Invalid;
            var s = p.Inventory[playerSlot];
            if (e.IsMachine && !Factory.MachineWants(e, s.ItemId)) return ActionResult.Invalid;
            int n = Mathf.Min(Mathf.Clamp(amount, 1, s.Count), e.Input.SpaceFor(s.ItemId, s.Durability));
            if (n <= 0) return ActionResult.NoRoom;
            if (!p.Inventory.TryTakeFromSlot(playerSlot, n, out var taken)) return ActionResult.Invalid;
            if (!e.Input.TryAdd(taken.ItemId, taken.Count, taken.Durability)) { p.Inventory.TryAdd(taken.ItemId, taken.Count, taken.Durability); return ActionResult.NoRoom; }
            return ActionResult.Ok;
        }

        public ActionResult Configure(PlayerRecord p, ulong id, Vector3 pos, Action<Entity> change)
        {
            if (!Factory.TryGet(id, out var e)) return ActionResult.NotFound;
            if (!Reachable(e, pos)) return ActionResult.TooFar;
            change(e);
            Factory.MarkTopologyDirty();
            return ActionResult.Ok;
        }

        // ------------------------------------------------------------------ persistence

        public WorldSave BuildSave()
        {
            var gs = Context.Generator.Settings;
            var save = new WorldSave
            {
                GameVersion = Application.version,
                WorldId = WorldId, Name = WorldName, Seed = WorldSerializer.U(gs.Seed), GeneratorVersion = gs.GeneratorVersion,
                Settings = Settings, WorldTime = WorldTime, SavedAtUtc = DateTime.UtcNow.ToString("o"), PlaySeconds = PlaySeconds,
            };
            WorldSerializer.CaptureNodes(Context.WorldState, save);
            WorldSerializer.CaptureFactory(Factory, save);
            WorldSerializer.CaptureProgression(Progression, Db, save);
            foreach (var p in _players.Values)
            {
                save.Players.Add(new PlayerSave
                {
                    PlayerId = p.PlayerId, Name = p.DisplayName, HasPosition = p.HasPosition,
                    X = p.LastPosition.x, Y = p.LastPosition.y, Z = p.LastPosition.z, Yaw = p.Yaw,
                    Inventory = WorldSerializer.Stacks(p.Inventory, Db), Health = p.Health, Hunger = p.Hunger, Thirst = p.Thirst,
                });
            }
            return save;
        }

        public bool Save(out string error)
        {
            error = null;
            if (Repository == null) { error = "No repository."; return false; }
            var save = BuildSave(); // consistent: built between simulation ticks on the main thread
            var meta = new WorldMeta
            {
                WorldId = WorldId, Name = WorldName, Seed = save.Seed, SavedAtUtc = save.SavedAtUtc, PlaySeconds = PlaySeconds,
                Age = Progression.CurrentAge, Entities = save.Entities.Count, SchemaVersion = save.SchemaVersion,
            };
            bool ok = Repository.Save(save, meta, out error);
            Notice?.Invoke(ok ? "World saved." : "Save failed: " + error);
            if (!ok) Debug.LogError("[Save] " + error);
            return ok;
        }

        /// <summary>Applies a loaded save onto a freshly initialised world (same seed / generator version).</summary>
        public void ApplySave(WorldSave save, List<string> warnings)
        {
            WorldSerializer.RestoreNodes(Context.WorldState, save);
            WorldSerializer.RestoreProgression(Progression, Db, save);
            WorldSerializer.RestoreFactory(Factory, save, warnings);
            WorldTime = save.WorldTime;
            PlaySeconds = save.PlaySeconds;
            Context.GoalAchieved = save.CommunicationEstablished;
            foreach (var ps in save.Players)
            {
                var rec = new PlayerRecord
                {
                    PlayerId = ps.PlayerId, DisplayName = ps.Name, Inventory = new InventoryContainer(InventorySlots, Db),
                    LastPosition = new Vector3(ps.X, ps.Y, ps.Z), Yaw = ps.Yaw, HasPosition = ps.HasPosition,
                    Health = ps.Health, Hunger = ps.Hunger, Thirst = ps.Thirst, HasVitals = true,
                };
                WorldSerializer.LoadStacks(rec.Inventory, ps.Inventory, Db, warnings);
                _players[ps.PlayerId] = rec;
            }
            Progression.Evaluate();
        }
    }
}
