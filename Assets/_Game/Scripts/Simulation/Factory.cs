using System;
using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public enum PlaceResult
    {
        Ok, Occupied, NoSupport, TooSteep, Underwater, NeedsWater, NeedsDeposit, BlockedByNature, OutOfWorld, InvalidDefinition,
    }

    public enum RemoveResult { Ok, NotFound, SupportsOthers }

    /// <summary>
    /// Authoritative, deterministic industrial simulation. Runs only on the host at a fixed tick (default 10 Hz)
    /// and never per-machine Update(). Topology changes mark graphs dirty; networks are rebuilt lazily before the
    /// next tick. All item movement goes through all-or-nothing container operations (conservation).
    /// </summary>
    public sealed partial class Factory
    {
        public const float DefaultTickRate = 10f;
        public const int MaxWorldCell = 4096;
        /// <summary>Items per conveyor tile (deterministic capacity).</summary>
        public const int BeltCapacity = 4;

        private readonly ItemDatabase _db;
        private readonly IPlacementEnvironment _env;
        private readonly SortedDictionary<ulong, Entity> _entities = new SortedDictionary<ulong, Entity>();
        private readonly Dictionary<Vector3Int, Entity> _occupancy = new Dictionary<Vector3Int, Entity>();
        /// <summary>Second occupant of a corner cell where two perpendicular walls meet.</summary>
        private readonly Dictionary<Vector3Int, Entity> _sharedCorner = new Dictionary<Vector3Int, Entity>();

        /// <summary>
        /// Wall-like structure pieces (walls, doorways, windows): one cell thick, at least two high. Their panel sits
        /// on the outer edge of the cell row, so two perpendicular walls may share the corner cell.
        /// </summary>
        public static bool IsWallPiece(BuildableDefinition d)
            => d != null && d.Category == BuildCategory.Structure && !d.IsFoundation && d.Size.z == 1 && d.Size.x >= 2 && d.Size.y >= 2;

        private bool CanShare(Vector3Int cell, BuildableDefinition def, int rot)
        {
            if (!_occupancy.TryGetValue(cell, out var occ)) return true;
            return IsWallPiece(def) && IsWallPiece(occ.Def) && (rot & 1) != (occ.Rotation & 1) && !_sharedCorner.ContainsKey(cell);
        }

        private void Vacate(Entity e)
        {
            foreach (var c in e.Cells)
            {
                if (_occupancy.TryGetValue(c, out var occ) && occ == e)
                {
                    if (_sharedCorner.TryGetValue(c, out var other)) { _occupancy[c] = other; _sharedCorner.Remove(c); }
                    else _occupancy.Remove(c);
                }
                else if (_sharedCorner.TryGetValue(c, out var sh) && sh == e) _sharedCorner.Remove(c);
            }
        }
        private bool _topologyDirty = true;

        public ulong NextId { get; set; } = 1;
        public IReadOnlyDictionary<ulong, Entity> Entities => _entities;
        public ItemDatabase Database => _db;
        public IPlacementEnvironment Environment => _env;
        public FactoryStats Stats { get; } = new FactoryStats();
        public double Time { get; private set; }

        public event Action<Entity> EntityAdded;
        public event Action<Entity> EntityRemoved;
        public event Action<Entity> CommunicationEstablished;

        public Factory(ItemDatabase db, IPlacementEnvironment env)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _env = env ?? throw new ArgumentNullException(nameof(env));
        }

        public bool TryGet(ulong id, out Entity e) => _entities.TryGetValue(id, out e);
        public Entity At(Vector3Int cell) => _occupancy.TryGetValue(cell, out var e) ? e : null;

        /// <summary>Entity at a cell, tolerating ±1 m height differences (inclines on uneven ground).</summary>
        public Entity Near(Vector3Int cell, Entity exclude = null)
        {
            var e = At(cell);
            if (e != null && e != exclude) return e;
            e = At(cell + Vector3Int.down);
            if (e != null && e != exclude) return e;
            e = At(cell + Vector3Int.up);
            return e != null && e != exclude ? e : null;
        }

        // ------------------------------------------------------------------ placement

        public static IEnumerable<Vector3Int> Footprint(Vector3Int origin, BuildableDefinition def, int rot)
        {
            var s = BuildGrid.RotatedSize(def.Size, rot);
            for (int y = 0; y < Mathf.Max(1, s.y); y++)
            for (int z = 0; z < Mathf.Max(1, s.z); z++)
            for (int x = 0; x < Mathf.Max(1, s.x); x++)
                yield return new Vector3Int(origin.x + x, origin.y + y, origin.z + z);
        }

        private static Rect FootRect(Vector3Int origin, BuildableDefinition def, int rot)
        {
            var s = BuildGrid.RotatedSize(def.Size, rot);
            return new Rect(origin.x, origin.z, Mathf.Max(1, s.x), Mathf.Max(1, s.z));
        }

        /// <summary>Average terrain height under a footprint and the slope (max - min).</summary>
        public void GroundUnder(Vector3Int origin, BuildableDefinition def, int rot, out float avg, out float spread)
        {
            var r = FootRect(origin, def, rot);
            float min = float.MaxValue, max = float.MinValue, sum = 0; int n = 0;
            for (float z = r.yMin + 0.5f; z < r.yMax; z += 1f)
            for (float x = r.xMin + 0.5f; x < r.xMax; x += 1f)
            {
                float h = _env.GroundHeight(x, z);
                min = Mathf.Min(min, h); max = Mathf.Max(max, h); sum += h; n++;
            }
            avg = sum / Mathf.Max(1, n);
            spread = max - min;
        }

        /// <summary>Suggested origin y for placing on terrain at (x, z).</summary>
        public int GroundCellY(Vector3Int originXZ, BuildableDefinition def, int rot)
        {
            GroundUnder(originXZ, def, rot, out float avg, out _);
            return def.IsFoundation ? FoundationGroundY(avg) : Mathf.FloorToInt(avg + 0.25f);
        }

        /// <summary>
        /// Foundations are one cell tall with the floor on top; set into the ground so the floor is within half a
        /// metre of the terrain and can be walked onto (player step is 0.45 m) instead of a 1 m ledge.
        /// </summary>
        private static int FoundationGroundY(float avgGround) => Mathf.RoundToInt(avgGround) - 1;

        public PlaceResult Validate(BuildableDefinition def, Vector3Int origin, int rot, out bool onGround)
        {
            onGround = false;
            if (def == null) return PlaceResult.InvalidDefinition;
            rot = BuildGrid.Normalize(rot);
            var r = FootRect(origin, def, rot);
            if (r.xMin < 0 || r.yMin < 0 || r.xMax > MaxWorldCell || r.yMax > MaxWorldCell || origin.y < -40 || origin.y > 400) return PlaceResult.OutOfWorld;

            foreach (var c in Footprint(origin, def, rot))
                if (!CanShare(c, def, rot)) return PlaceResult.Occupied;

            GroundUnder(origin, def, rot, out float avg, out float spread);
            int groundY = def.IsFoundation ? FoundationGroundY(avg) : Mathf.FloorToInt(avg + 0.25f);

            // Supported from below by another piece?
            bool supportedBelow = false;
            foreach (var c in Footprint(origin, def, rot))
            {
                if (c.y != origin.y) continue;
                var below = At(c + Vector3Int.down);
                if (below != null && below.Def.Category != BuildCategory.Logistics) { supportedBelow = true; break; }
            }

            bool sideSupported = false;
            if (!supportedBelow && def.Category == BuildCategory.Structure && !def.IsFoundation)
            {
                foreach (var c in Footprint(origin, def, rot))
                foreach (var d in BuildGrid.Horizontal)
                {
                    var n = At(c + d);
                    if (n != null && n.Def.Category == BuildCategory.Structure) { sideSupported = true; break; }
                }
            }

            // Foundations line up with a neighbouring foundation's height (stilts reach the ground) so floors stay level.
            if (!supportedBelow && def.IsFoundation && origin.y != groundY && origin.y >= groundY - 1 && origin.y <= groundY + 2)
            {
                foreach (var c in Footprint(origin, def, rot))
                foreach (var d in BuildGrid.Horizontal)
                {
                    var n = At(c + d);
                    if (n != null && n.Def.IsFoundation && n.Origin.y == origin.y) { sideSupported = true; break; }
                }
                if (sideSupported && _env.IsBlockedByFeature(r)) return PlaceResult.BlockedByNature;
            }

            onGround = !supportedBelow && Mathf.Abs(origin.y - groundY) <= 0;
            if (def.NeedsSupport && !supportedBelow && !sideSupported && !onGround) return PlaceResult.NoSupport;

            if (onGround)
            {
                float maxSpread = def.IsFoundation ? 3.2f : 1.6f;
                if (spread > maxSpread) return PlaceResult.TooSteep;
                if (!def.NeedsWater && avg < -0.35f) return PlaceResult.Underwater;
                if (_env.IsBlockedByFeature(r)) return PlaceResult.BlockedByNature;
            }

            if (def.NeedsWater && !TouchesWater(r)) return PlaceResult.NeedsWater;
            if (def.NeedsDeposit && !_env.TryFindDeposit(new Rect(r.xMin - 1, r.yMin - 1, r.width + 2, r.height + 2), out _, out _)) return PlaceResult.NeedsDeposit;
            return PlaceResult.Ok;
        }

        private bool TouchesWater(Rect r)
        {
            int water = 0;
            for (float x = r.xMin - 0.5f; x <= r.xMax + 0.5f; x += 1f)
            {
                if (_env.IsWater(x, r.yMin - 0.5f)) water++;
                if (_env.IsWater(x, r.yMax + 0.5f)) water++;
            }
            for (float z = r.yMin + 0.5f; z < r.yMax; z += 1f)
            {
                if (_env.IsWater(r.xMin - 0.5f, z)) water++;
                if (_env.IsWater(r.xMax + 0.5f, z)) water++;
            }
            for (float z = r.yMin + 0.5f; z < r.yMax; z += 1f)
            for (float x = r.xMin + 0.5f; x < r.xMax; x += 1f)
                if (_env.IsWater(x, z)) water++;
            return water > 0;
        }

        private float WaterFraction(Rect r)
        {
            int water = 0, total = 0;
            for (float z = r.yMin - 1.5f; z <= r.yMax + 1.5f; z += 1f)
            for (float x = r.xMin - 1.5f; x <= r.xMax + 1.5f; x += 1f)
            {
                total++;
                if (_env.IsWater(x, z)) water++;
            }
            return total > 0 ? water / (float)total : 0f;
        }

        /// <summary>Places an entity after validation. Cost handling is the caller's responsibility (host session).</summary>
        public PlaceResult TryPlace(BuildableDefinition def, Vector3Int origin, int rot, out Entity entity, ulong forcedId = 0)
        {
            entity = null;
            var res = Validate(def, origin, rot, out bool onGround);
            if (res != PlaceResult.Ok) return res;
            entity = Create(def, origin, BuildGrid.Normalize(rot), onGround, forcedId);
            return PlaceResult.Ok;
        }

        /// <summary>Restores an entity from a save without validation (the save is trusted after checksum).</summary>
        public Entity Restore(BuildableDefinition def, ulong id, Vector3Int origin, int rot, Vector3 visual)
        {
            var e = Create(def, origin, rot, false, id);
            e.VisualPosition = visual;
            return e;
        }

        private Entity Create(BuildableDefinition def, Vector3Int origin, int rot, bool onGround, ulong forcedId)
        {
            ulong id = forcedId != 0 ? forcedId : NextId++;
            if (id >= NextId) NextId = id + 1;
            var e = new Entity { Id = id, Def = def, Origin = origin, Rotation = rot };
            foreach (var c in Footprint(origin, def, rot))
            {
                e.Cells.Add(c);
                if (_occupancy.TryGetValue(c, out var occ) && occ != e && IsWallPiece(def) && IsWallPiece(occ.Def)) _sharedCorner[c] = e;
                else _occupancy[c] = e;
            }
            var s = BuildGrid.RotatedSize(def.Size, rot);
            float y = origin.y;
            if (onGround) { GroundUnder(origin, def, rot, out float avg, out _); y = def.IsFoundation ? origin.y : Mathf.Max(avg, origin.y); }
            e.VisualPosition = new Vector3(origin.x + s.x * 0.5f, y, origin.z + s.z * 0.5f);

            int inSlots = Mathf.Max(def.StorageSlots, def.Machine.InputSlots);
            if (inSlots > 0) e.Input = new InventoryContainer(inSlots, _db);
            if (def.Machine.OutputSlots > 0) e.Output = new InventoryContainer(def.Machine.OutputSlots, _db);
            if (def.Transport == TransportRole.Filter) e.FilterItem = 0;

            var rect = FootRect(origin, def, rot);
            if (def.Source == GeneratorSource.WaterFlow) e.EnvironmentFactor = Mathf.Clamp01(WaterFraction(rect) * 2.5f);
            else if (def.Source == GeneratorSource.Wind) e.EnvironmentFactor = Mathf.Clamp(0.5f + origin.y / 40f, 0.5f, 1.6f);
            else if (def.Machine.RecipeCategory == "crop") e.EnvironmentFactor = WaterFraction(new Rect(rect.xMin - 3, rect.yMin - 3, rect.width + 6, rect.height + 6)) > 0f ? 1f : 0.45f;
            if (def.NeedsDeposit && _env.TryFindDeposit(new Rect(rect.xMin - 1, rect.yMin - 1, rect.width + 2, rect.height + 2), out var dep, out _)) e.DepositId = dep;
            if (def.IsController) e.Rule = new ControllerRule();

            _entities[id] = e;
            _topologyDirty = true;
            Stats.OnPlaced(def);
            EntityAdded?.Invoke(e);
            return e;
        }

        /// <summary>Removes an entity, returning its contents (inventories + belt items) to the caller.</summary>
        public RemoveResult TryRemove(ulong id, List<ItemStack> returned)
        {
            if (!_entities.TryGetValue(id, out var e)) return RemoveResult.NotFound;
            foreach (var c in e.Cells)
            {
                var above = At(c + Vector3Int.up);
                if (above != null && above != e && SupportedOnlyBy(above, e)) return RemoveResult.SupportsOthers;
            }
            if (e.Input != null) foreach (var s in e.Input.Snapshot()) if (!s.IsEmpty) returned.Add(s);
            if (e.Output != null) foreach (var s in e.Output.Snapshot()) if (!s.IsEmpty) returned.Add(s);
            foreach (var b in e.Belt) returned.Add(new ItemStack(b.ItemId, 1, b.Durability));
            Vacate(e);
            _entities.Remove(id);
            _topologyDirty = true;
            Stats.OnRemoved(e.Def);
            EntityRemoved?.Invoke(e);
            return RemoveResult.Ok;
        }

        private bool SupportedOnlyBy(Entity above, Entity support)
        {
            foreach (var c in above.Cells)
            {
                if (c.y != above.Origin.y) continue;
                var b = At(c + Vector3Int.down);
                if (b != null && b != support) return false;
            }
            float avg; GroundUnder(above.Origin, above.Def, above.Rotation, out avg, out _);
            return Mathf.FloorToInt(avg + 0.25f) != above.Origin.y;
        }

        public void MarkTopologyDirty() => _topologyDirty = true;

        /// <summary>Client mirrors: remove without support checks or content return (the host already decided).</summary>
        public void ForceRemove(ulong id)
        {
            if (!_entities.TryGetValue(id, out var e)) return;
            Vacate(e);
            _entities.Remove(id);
            _topologyDirty = true;
            EntityRemoved?.Invoke(e);
        }

        // ------------------------------------------------------------------ tick

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Time += dt;
            if (_topologyDirty) { RebuildNetworks(); _topologyDirty = false; }
            SolveFluids(dt);
            SolveMechanical(dt);
            SolveElectrical(dt);
            TickMachines(dt);
            TickLights(dt);
            TickExtractors(dt);
            TickTransport(dt);
            TickLogic();
            Stats.EndTick(dt, this);
        }

        // ------------------------------------------------------------------ item acceptance

        /// <summary>Would <paramref name="target"/> accept one item arriving from <paramref name="from"/>?</summary>
        public bool CanAccept(Entity target, Entity from, int itemId)
        {
            if (target == null || itemId == 0) return false;
            if (target.Def.Transport == TransportRole.Conveyor || target.Def.Transport == TransportRole.Splitter || target.Def.Transport == TransportRole.Filter)
            {
                // Conveyors never accept from the tile they feed into.
                if (from != null && Near(target.FrontCell, target) == from) return false;
                return target.Belt.Count == 0 || (target.Belt.Count < BeltCapacity && target.Belt[target.Belt.Count - 1].Position >= BeltSpacing);
            }
            if (target.Input == null) return false;
            if (target.IsMachine && !MachineWants(target, itemId)) return false;
            return target.Input.SpaceFor(itemId) > 0;
        }

        public bool Accept(Entity target, Entity from, int itemId, int durability)
        {
            if (!CanAccept(target, from, itemId)) return false;
            if (target.Def.Transport == TransportRole.Conveyor || target.Def.Transport == TransportRole.Splitter || target.Def.Transport == TransportRole.Filter)
            {
                target.Belt.Add(new BeltItem { ItemId = itemId, Durability = durability, Position = 0f });
                return true;
            }
            return target.Input.TryAdd(itemId, 1, durability);
        }
    }
}
